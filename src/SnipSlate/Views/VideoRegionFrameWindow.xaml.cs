using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SnipSlate.Helpers;
using SnipSlate.Native;

namespace SnipSlate.Views;

public partial class VideoRegionFrameWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private readonly Rectangle _pixelRegion;

    public VideoRegionFrameWindow(Rectangle pixelRegion)
    {
        InitializeComponent();
        _pixelRegion = pixelRegion;
        FrameBorder.BorderBrush = ImageHelpers.CreateCheckerboardBorderBrush(4);
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Native.SetWindowDisplayAffinity(hwnd, Win32Native.WDA_EXCLUDEFROMCAPTURE);

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);

        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        // Place 2px frame around the outside of the capture region
        Left = (_pixelRegion.Left / scaleX) - 2;
        Top = (_pixelRegion.Top / scaleY) - 2;
        Width = (_pixelRegion.Width / scaleX) + 4;
        Height = (_pixelRegion.Height / scaleY) + 4;
    }

    public void SetRecordingVisual(bool isRecording)
    {
        FrameBorder.BorderBrush = isRecording
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(239, 68, 68))
            : ImageHelpers.CreateCheckerboardBorderBrush(4);
    }
}
