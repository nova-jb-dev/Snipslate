using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using SnipSlate.Native;
using SnipSlate.Services;
using MessageBox = System.Windows.MessageBox;

namespace SnipSlate.Views;

public partial class VideoControlBarWindow : Window
{
    private readonly Rectangle _pixelRegion;
    private readonly VideoRecorderService _recorder;
    private readonly CaptureStorageService _storage;
    private readonly VideoRegionFrameWindow _frameWindow;
    private readonly DispatcherTimer _uiTimer;

    public string? SavedVideoPath { get; private set; }

    public VideoControlBarWindow(
        Rectangle pixelRegion,
        string ffmpegPath,
        CaptureStorageService storage,
        int fps,
        int crf)
    {
        InitializeComponent();

        _pixelRegion = pixelRegion;
        _storage = storage;
        _recorder = new VideoRecorderService(ffmpegPath, pixelRegion, fps, crf);
        _frameWindow = new VideoRegionFrameWindow(pixelRegion);

        int evenW = Math.Max(16, pixelRegion.Width & ~1);
        int evenH = Math.Max(16, pixelRegion.Height & ~1);
        RegionSizeText.Text = $"{evenW}×{evenH}";

        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _uiTimer.Tick += (_, _) =>
        {
            TimerText.Text = _recorder.RecordedDuration.ToString(@"mm\:ss");
        };

        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Native.SetWindowDisplayAffinity(hwnd, Win32Native.WDA_EXCLUDEFROMCAPTURE);

        _frameWindow.Show();

        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        double regLeft = _pixelRegion.Left / scaleX;
        double regBottom = _pixelRegion.Bottom / scaleY;
        double regTop = _pixelRegion.Top / scaleY;

        Left = Math.Max(8, regLeft);
        double candidateTop = regBottom + 10;
        if (candidateTop + ActualHeight > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 8)
        {
            candidateTop = Math.Max(8, regTop - ActualHeight - 10);
        }
        Top = candidateTop;

        UpdateButtonsForState();
    }

    private void DragHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void UpdateButtonsForState()
    {
        var state = _recorder.State;
        RecordBtn.Visibility = state == RecordingState.Ready ? Visibility.Visible : Visibility.Collapsed;
        PauseResumeBtn.Visibility = (state == RecordingState.Recording || state == RecordingState.Paused)
            ? Visibility.Visible : Visibility.Collapsed;
        StopBtn.Visibility = (state == RecordingState.Recording || state == RecordingState.Paused)
            ? Visibility.Visible : Visibility.Collapsed;
        RestartBtn.Visibility = (state == RecordingState.Paused || state == RecordingState.Stopped)
            ? Visibility.Visible : Visibility.Collapsed;
        SaveBtn.Visibility = (state == RecordingState.Paused || state == RecordingState.Stopped)
            ? Visibility.Visible : Visibility.Collapsed;

        PauseResumeBtn.Content = state == RecordingState.Paused ? "Resume" : "Pause";
        RecDot.Opacity = state == RecordingState.Recording ? 1.0 : 0.35;
        _frameWindow.SetRecordingVisual(state == RecordingState.Recording);
    }

    private void RecordBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _recorder.Start();
            _uiTimer.Start();
            UpdateButtonsForState();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not start recording:\n{ex.Message}", "SnipSlate", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void PauseResumeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_recorder.State == RecordingState.Recording)
        {
            _recorder.Pause();
        }
        else if (_recorder.State == RecordingState.Paused)
        {
            _recorder.Resume();
        }
        UpdateButtonsForState();
    }

    private async void StopBtn_Click(object sender, RoutedEventArgs e)
    {
        StopBtn.IsEnabled = false;
        await _recorder.StopAsync();
        _uiTimer.Stop();
        StopBtn.IsEnabled = true;
        UpdateButtonsForState();
    }

    private async void RestartBtn_Click(object sender, RoutedEventArgs e)
    {
        RestartBtn.IsEnabled = false;
        await _recorder.RestartAsync();
        _uiTimer.Start();
        RestartBtn.IsEnabled = true;
        UpdateButtonsForState();
    }

    private async void SaveBtn_Click(object sender, RoutedEventArgs e)
    {
        SaveBtn.IsEnabled = false;
        try
        {
            var dest = _storage.GenerateCaptureFilePath(MediaKind.Video);
            SavedVideoPath = await _recorder.SaveToAsync(dest);
            _uiTimer.Stop();
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save video:\n{ex.Message}", "SnipSlate", MessageBoxButton.OK, MessageBoxImage.Error);
            SaveBtn.IsEnabled = true;
        }
    }

    private async void DiscardBtn_Click(object sender, RoutedEventArgs e)
    {
        _uiTimer.Stop();
        await _recorder.DiscardAsync();
        SavedVideoPath = null;
        DialogResult = false;
        Close();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _uiTimer.Stop();
        _frameWindow.Close();
        _recorder.Dispose();
    }
}
