using System.IO;
using System.Text.Json.Serialization;

namespace SnipSlate.Models;

public enum CaptureMode
{
    Photo,
    Video
}

public enum AnnotationToolType
{
    Select,
    Arrow,
    Rectangle,
    Ellipse,
    Line,
    Pen,
    Highlighter,
    Text,
    Blur
}

public class HotkeyBinding
{
    public bool Ctrl { get; set; }
    public bool Shift { get; set; }
    public bool Alt { get; set; }
    public string Key { get; set; } = "Q";

    public override string ToString()
    {
        var parts = new List<string>();
        if (Ctrl) parts.Add("Ctrl");
        if (Shift) parts.Add("Shift");
        if (Alt) parts.Add("Alt");
        parts.Add(Key.ToUpperInvariant());
        return string.Join("+", parts);
    }
}

public class AppSettings
{
    public string ScreenshotsDirectory { get; set; } = GetDefaultScreenshotsDirectory();

    public HotkeyBinding PhotoHotkey { get; set; } = new() { Ctrl = true, Key = "Q" };
    public HotkeyBinding VideoHotkey { get; set; } = new() { Ctrl = true, Shift = true, Key = "Q" };

    /// <summary>
    /// Secondary key pressed while the capture overlay is active to capture all screens immediately.
    /// </summary>
    public string FullScreenCaptureKey { get; set; } = "Q";

    /// <summary>
    /// When enabled, Photo mode shows an action bar after selection (including Scroll Capture).
    /// When disabled, dragging or right-clicking a window captures and opens the editor immediately.
    /// </summary>
    public bool EnableScrollCapture { get; set; } = true;

    // Annotation defaults persisted across restarts
    public string SelectedColorHex { get; set; } = "#FFFF3B30";
    public double StrokeWidth { get; set; } = 3.0;
    public double FontSize { get; set; } = 18.0;
    public AnnotationToolType LastTool { get; set; } = AnnotationToolType.Arrow;
    public bool FillShapes { get; set; } = false;

    // Carousel & editor persistence
    public int CarouselLimit { get; set; } = 20;
    public List<string> RecentFiles { get; set; } = new();
    public string? LastOpenedFile { get; set; }
    public bool CarouselOnSide { get; set; } = false;

    // Windows startup integration
    public bool RunAtStartup { get; set; } = true;
    public bool StartupConfigured { get; set; } = false;

    // Video settings
    public int VideoFps { get; set; } = 30;
    public int VideoCrf { get; set; } = 23;
    public string CustomFfmpegPath { get; set; } = string.Empty;

    public static string GetDefaultScreenshotsDirectory()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (string.IsNullOrWhiteSpace(pictures))
        {
            pictures = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
        return Path.Combine(pictures, "SnipSlate", "screenshots");
    }
}
