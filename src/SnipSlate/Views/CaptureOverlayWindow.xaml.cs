using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SnipSlate.Helpers;
using SnipSlate.Models;
using SnipSlate.Native;
using CaptureMode = SnipSlate.Models.CaptureMode;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;
using Rectangle = System.Drawing.Rectangle;

namespace SnipSlate.Views;

public enum OverlayOutcome
{
    Cancelled,
    PhotoCaptured,
    ScrollCaptureRequested,
    VideoRegionSelected
}

public partial class CaptureOverlayWindow : Window
{
    private readonly CaptureMode _mode;
    private readonly string _fullScreenKeyName;
    private readonly bool _enableScrollCapture;
    private readonly Rectangle _virtualPixelBounds;
    private readonly Bitmap _frozenDesktopBitmap;
    private readonly List<WindowRectInfo> _visibleWindows;

    private bool _isDragging;
    private bool _hasSelection;
    private Point _dragStartDip;
    private Rect _selectionDip;

    public OverlayOutcome Outcome { get; private set; } = OverlayOutcome.Cancelled;
    public Rectangle SelectedPixelRegion { get; private set; }
    public Bitmap? CapturedPhotoBitmap { get; private set; }

    public CaptureOverlayWindow(CaptureMode mode, string fullScreenKeyName, bool enableScrollCapture = true)
    {
        InitializeComponent();

        _mode = mode;
        _fullScreenKeyName = string.IsNullOrWhiteSpace(fullScreenKeyName) ? "Q" : fullScreenKeyName.ToUpperInvariant();
        _enableScrollCapture = enableScrollCapture;
        _virtualPixelBounds = Win32Native.GetVirtualScreenBounds();
        _visibleWindows = Win32Native.EnumerateVisibleWindows();
        _frozenDesktopBitmap = Win32Native.CaptureScreenRegion(_virtualPixelBounds);

        FrozenScreenImage.Source = ImageHelpers.ToBitmapSource(_frozenDesktopBitmap);
        SelectionBorderRect.Stroke = ImageHelpers.CreateCheckerboardBorderBrush(4);

        if (_mode == CaptureMode.Video)
        {
            HintText.Text = $"Video Mode • Drag to select • Right-click window to snap • Press {_fullScreenKeyName} for all screens • Esc to cancel";
            ConfirmCaptureBtn.Content = "Use Area for Video (Enter)";
            ConfirmCaptureBtn.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 38, 38));
            ScrollCaptureBtn.Visibility = Visibility.Collapsed;
        }
        else if (!_enableScrollCapture)
        {
            HintText.Text = $"Photo Mode • Drag to capture • Right-click window to snap & capture • Press {_fullScreenKeyName} for all screens • Esc to cancel";
            ScrollCaptureBtn.Visibility = Visibility.Collapsed;
        }
        else
        {
            HintText.Text = $"Photo Mode • Drag to select • Right-click window to snap • Press {_fullScreenKeyName} for all screens • Esc to cancel";
        }

        Loaded += OnLoaded;
        KeyDown += OnKeyDown;
        Closed += (_, _) => _frozenDesktopBitmap.Dispose();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var source = PresentationSource.FromVisual(this);
        double dpiScaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiScaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

        Left = _virtualPixelBounds.Left / dpiScaleX;
        Top = _virtualPixelBounds.Top / dpiScaleY;
        Width = _virtualPixelBounds.Width / dpiScaleX;
        Height = _virtualPixelBounds.Height / dpiScaleY;

        UpdateMaskAndVisuals(Rect.Empty);

        // Center hint banner on primary screen horizontal center
        double primaryCenterDip = (SystemParameters.PrimaryScreenWidth / 2.0) - Left;
        HintBanner.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(HintBanner, Math.Max(20, primaryCenterDip - HintBanner.DesiredSize.Width / 2.0));

        Activate();
        Focus();
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Outcome = OverlayOutcome.Cancelled;
            DialogResult = false;
            Close();
            return;
        }

        if (e.Key == Key.Enter && _hasSelection)
        {
            ConfirmSelection();
            return;
        }

        if (Enum.TryParse<Key>(_fullScreenKeyName, true, out var fullKey) && e.Key == fullKey)
        {
            SelectFullVirtualScreen();
        }
    }

    private void SelectFullVirtualScreen()
    {
        _hasSelection = true;
        _selectionDip = new Rect(0, 0, OverlayCanvas.ActualWidth, OverlayCanvas.ActualHeight);
        SelectedPixelRegion = _virtualPixelBounds;

        if (_mode == CaptureMode.Photo)
        {
            CapturedPhotoBitmap = (Bitmap)_frozenDesktopBitmap.Clone();
            Outcome = OverlayOutcome.PhotoCaptured;
            DialogResult = true;
            Close();
        }
        else
        {
            UpdateMaskAndVisuals(_selectionDip);
            ShowSelectionActionBar();
        }
    }

    private void OverlayCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _hasSelection = false;
        SelectionActionBar.Visibility = Visibility.Collapsed;
        HoverWindowRect.Visibility = Visibility.Collapsed;

        _isDragging = true;
        _dragStartDip = e.GetPosition(OverlayCanvas);
        _selectionDip = new Rect(_dragStartDip, new System.Windows.Size(0, 0));
        OverlayCanvas.CaptureMouse();
        UpdateMaskAndVisuals(_selectionDip);
    }

    private void OverlayCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        var current = e.GetPosition(OverlayCanvas);

        if (_isDragging)
        {
            double x = Math.Min(_dragStartDip.X, current.X);
            double y = Math.Min(_dragStartDip.Y, current.Y);
            double w = Math.Abs(current.X - _dragStartDip.X);
            double h = Math.Abs(current.Y - _dragStartDip.Y);
            _selectionDip = new Rect(x, y, w, h);
            UpdateMaskAndVisuals(_selectionDip);
            return;
        }

        if (!_hasSelection)
        {
            UpdateWindowHoverPreview(current);
        }
    }

    private void OverlayCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        OverlayCanvas.ReleaseMouseCapture();

        if (_selectionDip.Width < 8 || _selectionDip.Height < 8)
        {
            _selectionDip = Rect.Empty;
            _hasSelection = false;
            UpdateMaskAndVisuals(Rect.Empty);
            return;
        }

        _hasSelection = true;
        SelectedPixelRegion = DipRectToPixelRect(_selectionDip);
        if (_mode == CaptureMode.Photo && !_enableScrollCapture)
        {
            ConfirmSelection();
            return;
        }
        ShowSelectionActionBar();
    }

    private void OverlayCanvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var dipPt = e.GetPosition(OverlayCanvas);
        var window = FindWindowUnderDipPoint(dipPt);
        if (window is null) return;

        var clamped = Rectangle.Intersect(_virtualPixelBounds, window.Bounds);
        if (clamped.Width < 10 || clamped.Height < 10) return;

        HoverWindowRect.Visibility = Visibility.Collapsed;
        _hasSelection = true;
        SelectedPixelRegion = clamped;
        if (_mode == CaptureMode.Photo && !_enableScrollCapture)
        {
            ConfirmSelection();
            return;
        }
        _selectionDip = PixelRectToDipRect(clamped);
        UpdateMaskAndVisuals(_selectionDip);
        ShowSelectionActionBar();
    }

    private void UpdateWindowHoverPreview(Point dipPt)
    {
        var win = FindWindowUnderDipPoint(dipPt);
        if (win is null)
        {
            HoverWindowRect.Visibility = Visibility.Collapsed;
            return;
        }

        var clamped = Rectangle.Intersect(_virtualPixelBounds, win.Bounds);
        if (clamped.Width < 10 || clamped.Height < 10)
        {
            HoverWindowRect.Visibility = Visibility.Collapsed;
            return;
        }

        var dipRect = PixelRectToDipRect(clamped);
        Canvas.SetLeft(HoverWindowRect, dipRect.Left);
        Canvas.SetTop(HoverWindowRect, dipRect.Top);
        HoverWindowRect.Width = dipRect.Width;
        HoverWindowRect.Height = dipRect.Height;
        HoverWindowRect.Visibility = Visibility.Visible;
    }

    private WindowRectInfo? FindWindowUnderDipPoint(Point dipPt)
    {
        var px = DipPointToPixelPoint(dipPt);
        return _visibleWindows.FirstOrDefault(w => w.Bounds.Contains(px.X, px.Y));
    }

    private void UpdateMaskAndVisuals(Rect sel)
    {
        var full = new RectangleGeometry(new Rect(0, 0, OverlayCanvas.ActualWidth, OverlayCanvas.ActualHeight));
        if (sel.IsEmpty || sel.Width < 1 || sel.Height < 1)
        {
            DimMaskPath.Data = full;
            SelectionBorderRect.Visibility = Visibility.Collapsed;
            DimensionBadge.Visibility = Visibility.Collapsed;
            return;
        }

        var hole = new RectangleGeometry(sel);
        DimMaskPath.Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, hole);

        Canvas.SetLeft(SelectionBorderRect, sel.Left);
        Canvas.SetTop(SelectionBorderRect, sel.Top);
        SelectionBorderRect.Width = sel.Width;
        SelectionBorderRect.Height = sel.Height;
        SelectionBorderRect.Visibility = Visibility.Visible;

        var pxRect = DipRectToPixelRect(sel);
        DimensionText.Text = $"{pxRect.Width} × {pxRect.Height} px";
        DimensionBadge.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        double badgeX = Math.Clamp(sel.Left, 6, Math.Max(6, OverlayCanvas.ActualWidth - DimensionBadge.DesiredSize.Width - 6));
        double badgeY = sel.Top - DimensionBadge.DesiredSize.Height - 6;
        if (badgeY < 6) badgeY = sel.Top + 6;

        Canvas.SetLeft(DimensionBadge, badgeX);
        Canvas.SetTop(DimensionBadge, badgeY);
        DimensionBadge.Visibility = Visibility.Visible;
    }

    private void ShowSelectionActionBar()
    {
        SelectionActionBar.Visibility = Visibility.Visible;
        SelectionActionBar.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));

        double barW = SelectionActionBar.DesiredSize.Width;
        double barH = SelectionActionBar.DesiredSize.Height;

        double barX = Math.Clamp(_selectionDip.Left, 8, Math.Max(8, OverlayCanvas.ActualWidth - barW - 8));
        double barY = _selectionDip.Bottom + 10;
        if (barY + barH > OverlayCanvas.ActualHeight - 8)
        {
            barY = Math.Max(8, _selectionDip.Top - barH - 10);
        }

        Canvas.SetLeft(SelectionActionBar, barX);
        Canvas.SetTop(SelectionActionBar, barY);
    }

    private void ConfirmSelection()
    {
        if (!_hasSelection || SelectedPixelRegion.Width < 4 || SelectedPixelRegion.Height < 4) return;

        if (_mode == CaptureMode.Photo)
        {
            int relX = SelectedPixelRegion.Left - _virtualPixelBounds.Left;
            int relY = SelectedPixelRegion.Top - _virtualPixelBounds.Top;
            var cropRect = new Rectangle(
                Math.Max(0, relX),
                Math.Max(0, relY),
                Math.Min(SelectedPixelRegion.Width, _frozenDesktopBitmap.Width - Math.Max(0, relX)),
                Math.Min(SelectedPixelRegion.Height, _frozenDesktopBitmap.Height - Math.Max(0, relY)));

            CapturedPhotoBitmap = _frozenDesktopBitmap.Clone(cropRect, _frozenDesktopBitmap.PixelFormat);
            Outcome = OverlayOutcome.PhotoCaptured;
        }
        else
        {
            Outcome = OverlayOutcome.VideoRegionSelected;
        }

        DialogResult = true;
        Close();
    }

    private void ConfirmCaptureBtn_Click(object sender, RoutedEventArgs e) => ConfirmSelection();

    private void ScrollCaptureBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_hasSelection || SelectedPixelRegion.Width < 20 || SelectedPixelRegion.Height < 20) return;
        Outcome = OverlayOutcome.ScrollCaptureRequested;
        DialogResult = true;
        Close();
    }

    private void ReselectBtn_Click(object sender, RoutedEventArgs e)
    {
        _hasSelection = false;
        _selectionDip = Rect.Empty;
        SelectionActionBar.Visibility = Visibility.Collapsed;
        UpdateMaskAndVisuals(Rect.Empty);
    }

    private void CancelBtn_Click(object sender, RoutedEventArgs e)
    {
        Outcome = OverlayOutcome.Cancelled;
        DialogResult = false;
        Close();
    }

    private System.Drawing.Point DipPointToPixelPoint(Point dip)
    {
        double cw = Math.Max(1, OverlayCanvas.ActualWidth);
        double ch = Math.Max(1, OverlayCanvas.ActualHeight);
        int px = _virtualPixelBounds.Left + (int)Math.Round((dip.X / cw) * _virtualPixelBounds.Width);
        int py = _virtualPixelBounds.Top + (int)Math.Round((dip.Y / ch) * _virtualPixelBounds.Height);
        return new System.Drawing.Point(px, py);
    }

    private Rectangle DipRectToPixelRect(Rect dip)
    {
        double cw = Math.Max(1, OverlayCanvas.ActualWidth);
        double ch = Math.Max(1, OverlayCanvas.ActualHeight);
        int x = _virtualPixelBounds.Left + (int)Math.Round((dip.Left / cw) * _virtualPixelBounds.Width);
        int y = _virtualPixelBounds.Top + (int)Math.Round((dip.Top / ch) * _virtualPixelBounds.Height);
        int w = Math.Max(1, (int)Math.Round((dip.Width / cw) * _virtualPixelBounds.Width));
        int h = Math.Max(1, (int)Math.Round((dip.Height / ch) * _virtualPixelBounds.Height));
        return Rectangle.Intersect(_virtualPixelBounds, new Rectangle(x, y, w, h));
    }

    private Rect PixelRectToDipRect(Rectangle px)
    {
        double cw = Math.Max(1, OverlayCanvas.ActualWidth);
        double ch = Math.Max(1, OverlayCanvas.ActualHeight);
        double x = ((px.Left - _virtualPixelBounds.Left) / (double)_virtualPixelBounds.Width) * cw;
        double y = ((px.Top - _virtualPixelBounds.Top) / (double)_virtualPixelBounds.Height) * ch;
        double w = (px.Width / (double)_virtualPixelBounds.Width) * cw;
        double h = (px.Height / (double)_virtualPixelBounds.Height) * ch;
        return new Rect(x, y, w, h);
    }
}
