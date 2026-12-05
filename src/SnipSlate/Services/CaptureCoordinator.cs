using System.Drawing;
using System.Drawing.Imaging;
using System.Windows;
using System.Windows.Interop;
using SnipSlate.Models;
using SnipSlate.Native;
using SnipSlate.Views;
using MessageBox = System.Windows.MessageBox;

namespace SnipSlate.Services;

public sealed class CaptureCoordinator : IDisposable
{
    private readonly SettingsService _settings;
    private readonly CaptureStorageService _storage;
    private readonly GlobalHotkeyService _hotkeys;
    private readonly ScrollCaptureService _scrollCapture;

    private EditorWindow? _editorWindow;
    private bool _isCapturing;

    public CaptureCoordinator()
    {
        _settings = new SettingsService();
        _storage = new CaptureStorageService(_settings);
        _hotkeys = new GlobalHotkeyService();
        _scrollCapture = new ScrollCaptureService();

        _hotkeys.PhotoHotkeyPressed += () => System.Windows.Application.Current.Dispatcher.InvokeAsync(StartPhotoCaptureAsync);
        _hotkeys.VideoHotkeyPressed += () => System.Windows.Application.Current.Dispatcher.InvokeAsync(StartVideoCaptureAsync);
    }

    public SettingsService Settings => _settings;
    public CaptureStorageService Storage => _storage;

    public void Initialize(bool startMinimizedToTray = false)
    {
        EnsureEditorWindow();
        RegisterHotkeysWithFeedback();
        if (!startMinimizedToTray)
        {
            _editorWindow!.Show();
        }
    }

    public void ShowEditor()
    {
        EnsureEditorWindow();
        var hwnd = new WindowInteropHelper(_editorWindow!).Handle;
        Win32Native.SetWindowTransitionsDisabled(hwnd, false);
        Win32Native.SetWindowDisplayAffinity(hwnd, Win32Native.WDA_NONE);
        Win32Native.SetWindowClickThrough(hwnd, false);
        _editorWindow!.Opacity = 1.0;

        if (!_editorWindow.IsVisible)
        {
            _editorWindow.Show();
        }
        if (_editorWindow.WindowState == WindowState.Minimized)
        {
            _editorWindow.WindowState = WindowState.Normal;
        }
        _editorWindow.Activate();
    }

    private sealed record HiddenWindowState(Window Window, bool UsedHide);

    private async Task<List<HiddenWindowState>> HideAllAppWindowsForCaptureAsync()
    {
        _editorWindow?.PersistCurrentImageState();

        var hidden = new List<HiddenWindowState>();
        var visibleWindows = System.Windows.Application.Current.Windows
            .OfType<Window>()
            .Where(w => w.IsVisible)
            .ToList();

        if (visibleWindows.Count == 0) return hidden;

        foreach (var win in visibleWindows)
        {
            var hwnd = new WindowInteropHelper(win).Handle;
            Win32Native.SetWindowTransitionsDisabled(hwnd, true);
            Win32Native.SetWindowDisplayAffinity(hwnd, Win32Native.WDA_EXCLUDEFROMCAPTURE);
            Win32Native.SetWindowClickThrough(hwnd, true);
            win.Opacity = 0.0;

            // Hide non-modal EditorWindow directly when it has no open modal children;
            // keep modal dialogs (Settings, Library) alive via Opacity=0 + WDA_EXCLUDEFROMCAPTURE + click-through
            // so ShowDialog() is not prematurely cancelled.
            bool canHideDirectly = ReferenceEquals(win, _editorWindow) && win.OwnedWindows.Count == 0;
            if (canHideDirectly)
            {
                win.Hide();
            }

            hidden.Add(new HiddenWindowState(win, canHideDirectly));
        }

        Win32Native.DwmFlush();
        await Task.Delay(140);
        Win32Native.DwmFlush();
        return hidden;
    }

    private static void RestoreAppWindows(List<HiddenWindowState> hidden)
    {
        foreach (var state in hidden)
        {
            var win = state.Window;
            if (!win.IsLoaded) continue;

            var hwnd = new WindowInteropHelper(win).Handle;
            Win32Native.SetWindowTransitionsDisabled(hwnd, false);
            Win32Native.SetWindowDisplayAffinity(hwnd, Win32Native.WDA_NONE);
            Win32Native.SetWindowClickThrough(hwnd, false);
            win.Opacity = 1.0;

            if (state.UsedHide && !win.IsVisible)
            {
                win.Show();
            }
        }
    }

    public void OpenSettings()
    {
        ShowEditor();
        var dlg = new SettingsWindow(_settings) { Owner = _editorWindow };
        if (dlg.ShowDialog() == true)
        {
            RegisterHotkeysWithFeedback();
            _editorWindow?.RefreshHotkeyLabels();
            _editorWindow?.RefreshCarousel();
        }
    }

    public async Task StartPhotoCaptureAsync()
    {
        if (_isCapturing) return;
        _isCapturing = true;

        var hiddenWindows = new List<HiddenWindowState>();
        try
        {
            hiddenWindows = await HideAllAppWindowsForCaptureAsync();

            var overlay = new CaptureOverlayWindow(
                CaptureMode.Photo,
                _settings.Current.FullScreenCaptureKey,
                _settings.Current.EnableScrollCapture);
            bool? result = overlay.ShowDialog();

            if (result != true || overlay.Outcome == OverlayOutcome.Cancelled)
            {
                RestoreAppWindows(hiddenWindows);
                return;
            }

            if (overlay.Outcome == OverlayOutcome.PhotoCaptured && overlay.CapturedPhotoBitmap is not null)
            {
                using var bmp = overlay.CapturedPhotoBitmap;
                var filePath = _storage.GenerateCaptureFilePath(MediaKind.Image);
                bmp.Save(filePath, ImageFormat.Png);
                RestoreAppWindows(hiddenWindows);
                OpenInEditor(filePath, isBrandNewCapture: true);
            }
            else if (overlay.Outcome == OverlayOutcome.ScrollCaptureRequested)
            {
                await RunScrollCaptureAsync(overlay.SelectedPixelRegion, hiddenWindows);
            }
        }
        catch (Exception ex)
        {
            RestoreAppWindows(hiddenWindows);
            ShowEditor();
            MessageBox.Show($"Photo capture failed:\n{ex.Message}", "SnipSlate", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isCapturing = false;
        }
    }

    private async Task RunScrollCaptureAsync(Rectangle region, List<HiddenWindowState> hiddenWindows)
    {
        using var cts = new CancellationTokenSource();
        var statusWin = new ScrollCaptureStatusWindow(cts);
        statusWin.Left = Math.Max(12, region.Left);
        statusWin.Top = Math.Max(12, region.Top - 54);
        statusWin.Show();

        var progress = new Progress<int>(count => statusWin.UpdateFrameCount(count));
        Bitmap? stitched = null;

        try
        {
            stitched = await _scrollCapture.CaptureScrollingRegionAsync(region, cts.Token, progress);
        }
        catch (OperationCanceledException)
        {
            // User cancelled early; stitched result handled below if partial not returned
        }
        finally
        {
            statusWin.Close();
        }

        RestoreAppWindows(hiddenWindows);

        if (stitched is not null)
        {
            using (stitched)
            {
                var filePath = _storage.GenerateCaptureFilePath(MediaKind.Image);
                stitched.Save(filePath, ImageFormat.Png);
                OpenInEditor(filePath, isBrandNewCapture: true);
            }
        }
        else if (hiddenWindows.Count > 0)
        {
            ShowEditor();
        }
    }

    public async Task StartVideoCaptureAsync()
    {
        if (_isCapturing) return;
        _isCapturing = true;

        var hiddenWindows = new List<HiddenWindowState>();
        try
        {
            var ffmpegPath = await EnsureFfmpegAvailableAsync();
            if (string.IsNullOrWhiteSpace(ffmpegPath))
            {
                return;
            }

            hiddenWindows = await HideAllAppWindowsForCaptureAsync();

            var overlay = new CaptureOverlayWindow(CaptureMode.Video, _settings.Current.FullScreenCaptureKey);
            bool? result = overlay.ShowDialog();

            if (result != true || overlay.Outcome != OverlayOutcome.VideoRegionSelected)
            {
                RestoreAppWindows(hiddenWindows);
                return;
            }

            var controlBar = new VideoControlBarWindow(
                overlay.SelectedPixelRegion,
                ffmpegPath,
                _storage,
                _settings.Current.VideoFps,
                _settings.Current.VideoCrf);

            bool? saved = controlBar.ShowDialog();
            RestoreAppWindows(hiddenWindows);

            if (saved == true && !string.IsNullOrWhiteSpace(controlBar.SavedVideoPath))
            {
                OpenInEditor(controlBar.SavedVideoPath);
            }
        }
        catch (Exception ex)
        {
            RestoreAppWindows(hiddenWindows);
            ShowEditor();
            MessageBox.Show($"Video capture failed:\n{ex.Message}", "SnipSlate", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isCapturing = false;
        }
    }

    private async Task<string?> EnsureFfmpegAvailableAsync()
    {
        var existing = FfmpegLocatorService.ResolveFfmpegPath(_settings.Current.CustomFfmpegPath);
        if (existing is not null) return existing;

        var answer = MessageBox.Show(
            "Video recording requires FFmpeg (for compressed MP4 encoding).\n\nWould you like SnipSlate to automatically download FFmpeg into your local SnipSlate folder now?",
            "SnipSlate — FFmpeg Required",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (answer != MessageBoxResult.Yes) return null;

        try
        {
            return await FfmpegLocatorService.DownloadFfmpegAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to download FFmpeg:\n{ex.Message}\n\nYou can also set a custom ffmpeg.exe path in Settings.",
                "SnipSlate", MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }
    }

    private void OpenInEditor(string filePath, bool isBrandNewCapture = false)
    {
        if (isBrandNewCapture)
        {
            new AnnotationPersistenceService().DeleteSidecarFiles(filePath);
        }
        ShowEditor();
        _editorWindow!.LoadFile(filePath);
    }

    private void EnsureEditorWindow()
    {
        if (_editorWindow is not null) return;
        _editorWindow = new EditorWindow(
            _settings,
            _storage,
            () => _ = StartPhotoCaptureAsync(),
            () => _ = StartVideoCaptureAsync(),
            OpenSettings);
    }

    private void RegisterHotkeysWithFeedback()
    {
        var (photoOk, videoOk) = _hotkeys.RegisterBindings(
            _settings.Current.PhotoHotkey,
            _settings.Current.VideoHotkey);

        if (!photoOk || !videoOk)
        {
            var failed = new List<string>();
            if (!photoOk) failed.Add($"Photo ({_settings.Current.PhotoHotkey})");
            if (!videoOk) failed.Add($"Video ({_settings.Current.VideoHotkey})");
            MessageBox.Show(
                $"Could not register global hotkey(s): {string.Join(", ", failed)}.\nAnother app may already be using them. You can change them in Settings.",
                "SnipSlate Hotkeys",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    public void Dispose()
    {
        _editorWindow?.PersistCurrentImageState();
        _hotkeys.Dispose();
    }
}
