using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace SnipSlate.Services;

public enum RecordingState
{
    Ready,
    Recording,
    Paused,
    Stopped
}

/// <summary>
/// Captures a screen region and streams raw BGRA frames into FFmpeg to produce a compressed MP4 (H.264).
/// Pausing simply pauses frame emission so paused gaps are cleanly omitted from the single output file.
/// </summary>
public sealed class VideoRecorderService : IDisposable
{
    private readonly string _ffmpegPath;
    private readonly Rectangle _captureRegion;
    private readonly int _fps;
    private readonly int _crf;

    private Process? _ffmpegProcess;
    private Stream? _stdinStream;
    private CancellationTokenSource? _loopCts;
    private Task? _captureTask;
    private volatile bool _isPaused;
    private string? _tempOutputPath;
    private readonly Stopwatch _activeRecordingWatch = new();

    public RecordingState State { get; private set; } = RecordingState.Ready;
    public TimeSpan RecordedDuration => _activeRecordingWatch.Elapsed;

    public VideoRecorderService(string ffmpegPath, Rectangle rawRegion, int fps = 30, int crf = 23)
    {
        _ffmpegPath = ffmpegPath;
        _fps = Math.Clamp(fps, 10, 60);
        _crf = Math.Clamp(crf, 16, 32);

        // H.264 yuv420p requires even dimensions
        int evenW = Math.Max(16, rawRegion.Width & ~1);
        int evenH = Math.Max(16, rawRegion.Height & ~1);
        _captureRegion = new Rectangle(rawRegion.Left, rawRegion.Top, evenW, evenH);
    }

    public void Start()
    {
        if (State != RecordingState.Ready) return;

        _tempOutputPath = Path.Combine(Path.GetTempPath(), $"snipslate_rec_{Guid.NewGuid():N}.mp4");

        var args =
            $"-y -f rawvideo -pixel_format bgra -video_size {_captureRegion.Width}x{_captureRegion.Height} " +
            $"-framerate {_fps} -i - -an -c:v libx264 -preset veryfast -crf {_crf} " +
            $"-pix_fmt yuv420p -movflags +faststart \"{_tempOutputPath}\"";

        var psi = new ProcessStartInfo
        {
            FileName = _ffmpegPath,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };

        _ffmpegProcess = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start FFmpeg process.");

        // Drain stderr asynchronously to prevent pipe deadlock
        _ffmpegProcess.BeginErrorReadLine();
        _stdinStream = _ffmpegProcess.StandardInput.BaseStream;

        _isPaused = false;
        _activeRecordingWatch.Restart();
        State = RecordingState.Recording;

        _loopCts = new CancellationTokenSource();
        _captureTask = Task.Run(() => CaptureLoop(_loopCts.Token));
    }

    public void Pause()
    {
        if (State != RecordingState.Recording) return;
        _isPaused = true;
        _activeRecordingWatch.Stop();
        State = RecordingState.Paused;
    }

    public void Resume()
    {
        if (State != RecordingState.Paused) return;
        _isPaused = false;
        _activeRecordingWatch.Start();
        State = RecordingState.Recording;
    }

    public async Task StopAsync()
    {
        if (State != RecordingState.Recording && State != RecordingState.Paused) return;

        _activeRecordingWatch.Stop();
        State = RecordingState.Stopped;
        _loopCts?.Cancel();

        if (_captureTask is not null)
        {
            try { await _captureTask; } catch { }
        }

        await FinalizeFfmpegProcessAsync();
    }

    public async Task<string> SaveToAsync(string destinationMp4Path)
    {
        if (State == RecordingState.Recording || State == RecordingState.Paused)
        {
            await StopAsync();
        }

        if (string.IsNullOrWhiteSpace(_tempOutputPath) || !File.Exists(_tempOutputPath))
        {
            throw new FileNotFoundException("Temporary recording file is missing.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationMp4Path)!);
        File.Move(_tempOutputPath, destinationMp4Path, overwrite: true);
        _tempOutputPath = null;
        return destinationMp4Path;
    }

    public async Task DiscardAsync()
    {
        _activeRecordingWatch.Stop();
        _loopCts?.Cancel();

        if (_captureTask is not null)
        {
            try { await _captureTask; } catch { }
        }

        KillFfmpegProcess();
        DeleteTempFile();
        State = RecordingState.Ready;
        _activeRecordingWatch.Reset();
    }

    public async Task RestartAsync()
    {
        await DiscardAsync();
        Start();
    }

    private void CaptureLoop(CancellationToken ct)
    {
        int width = _captureRegion.Width;
        int height = _captureRegion.Height;
        int byteCount = width * height * 4;
        var frameBuffer = new byte[byteCount];
        var frameIntervalMs = 1000.0 / _fps;
        var frameTimer = Stopwatch.StartNew();

        using var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);

        double nextFrameDueMs = 0;

        while (!ct.IsCancellationRequested)
        {
            if (_isPaused)
            {
                Thread.Sleep(25);
                nextFrameDueMs = frameTimer.Elapsed.TotalMilliseconds;
                continue;
            }

            try
            {
                g.CopyFromScreen(_captureRegion.Left, _captureRegion.Top, 0, 0, _captureRegion.Size, CopyPixelOperation.SourceCopy);

                var data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    if (data.Stride == width * 4)
                    {
                        Marshal.Copy(data.Scan0, frameBuffer, 0, byteCount);
                    }
                    else
                    {
                        for (int y = 0; y < height; y++)
                        {
                            Marshal.Copy(data.Scan0 + y * data.Stride, frameBuffer, y * width * 4, width * 4);
                        }
                    }
                }
                finally
                {
                    bmp.UnlockBits(data);
                }

                _stdinStream?.Write(frameBuffer, 0, byteCount);
            }
            catch
            {
                break;
            }

            nextFrameDueMs += frameIntervalMs;
            double waitMs = nextFrameDueMs - frameTimer.Elapsed.TotalMilliseconds;
            if (waitMs > 2)
            {
                Thread.Sleep((int)waitMs);
            }
            else if (waitMs < -frameIntervalMs * 2)
            {
                nextFrameDueMs = frameTimer.Elapsed.TotalMilliseconds;
            }
        }
    }

    private async Task FinalizeFfmpegProcessAsync()
    {
        try
        {
            if (_stdinStream is not null)
            {
                await _stdinStream.FlushAsync();
                _stdinStream.Close();
                _stdinStream = null;
            }

            if (_ffmpegProcess is not null)
            {
                using var waitCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                await _ffmpegProcess.WaitForExitAsync(waitCts.Token);
                _ffmpegProcess.Dispose();
                _ffmpegProcess = null;
            }
        }
        catch
        {
            KillFfmpegProcess();
        }
    }

    private void KillFfmpegProcess()
    {
        try { _stdinStream?.Close(); } catch { }
        _stdinStream = null;

        try
        {
            if (_ffmpegProcess is not null && !_ffmpegProcess.HasExited)
            {
                _ffmpegProcess.Kill(entireProcessTree: true);
            }
            _ffmpegProcess?.Dispose();
        }
        catch { }
        _ffmpegProcess = null;
    }

    private void DeleteTempFile()
    {
        if (string.IsNullOrWhiteSpace(_tempOutputPath)) return;
        try
        {
            if (File.Exists(_tempOutputPath)) File.Delete(_tempOutputPath);
        }
        catch { }
        _tempOutputPath = null;
    }

    public void Dispose()
    {
        _loopCts?.Cancel();
        KillFfmpegProcess();
        DeleteTempFile();
        _loopCts?.Dispose();
    }
}
