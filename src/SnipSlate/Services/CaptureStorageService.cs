using System.Diagnostics;
using System.IO;
using SnipSlate.Models;

namespace SnipSlate.Services;

public enum MediaKind
{
    Image,
    Video
}

public class MediaItem
{
    public required string FilePath { get; init; }
    public required string FileName { get; init; }
    public required MediaKind Kind { get; init; }
    public required DateTime CreationTimeUtc { get; init; }
    public required DateTime LastWriteTime { get; init; }
    public long FileSizeBytes { get; init; }
}

public class CaptureStorageService
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".webp"
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".avi", ".mov", ".webm"
    };

    private readonly SettingsService _settings;

    public CaptureStorageService(SettingsService settings)
    {
        _settings = settings;
    }

    public string ScreenshotsDirectory
    {
        get
        {
            var dir = _settings.Current.ScreenshotsDirectory;
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>
    /// Generates paths following img_DD_MM_YY_HH_MM.png or vid_DD_MM_YY_HH_MM.mp4
    /// (with _01, _02 suffix if a capture happens within the same minute).
    /// </summary>
    public string GenerateCaptureFilePath(MediaKind kind, DateTime? timestamp = null)
    {
        var now = timestamp ?? DateTime.Now;
        var prefix = kind == MediaKind.Image ? "img" : "vid";
        var ext = kind == MediaKind.Image ? ".png" : ".mp4";
        var baseName = $"{prefix}_{now:dd_MM_yy_HH_mm}";
        var dir = ScreenshotsDirectory;

        var candidate = Path.Combine(dir, baseName + ext);
        if (!File.Exists(candidate))
        {
            return candidate;
        }

        for (int index = 1; index < 1000; index++)
        {
            var suffixed = Path.Combine(dir, $"{baseName}_{index:D2}{ext}");
            if (!File.Exists(suffixed))
            {
                return suffixed;
            }
        }

        return Path.Combine(dir, $"{baseName}_{Guid.NewGuid():N}" + ext);
    }

    public List<MediaItem> GetRecentItems(int? maxCount = null)
    {
        int limit = maxCount ?? _settings.Current.CarouselLimit;
        var all = GetAllLibraryItems();
        var merged = new List<MediaItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in _settings.Current.RecentFiles)
        {
            if (File.Exists(path) && seen.Add(path))
            {
                var item = CreateMediaItem(path);
                if (item is not null) merged.Add(item);
            }
        }

        foreach (var item in all)
        {
            if (merged.Count >= limit) break;
            if (seen.Add(item.FilePath))
            {
                merged.Add(item);
            }
        }

        return merged
            .OrderByDescending(i => i.CreationTimeUtc)
            .ThenByDescending(i => i.FileName, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }

    public List<MediaItem> GetAllLibraryItems()
    {
        var dir = ScreenshotsDirectory;
        if (!Directory.Exists(dir)) return new List<MediaItem>();

        return Directory.EnumerateFiles(dir)
            .Select(CreateMediaItem)
            .Where(item => item is not null)
            .Cast<MediaItem>()
            .OrderByDescending(i => i.CreationTimeUtc)
            .ThenByDescending(i => i.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static MediaItem? CreateMediaItem(string filePath)
    {
        try
        {
            if (!File.Exists(filePath)) return null;
            var ext = Path.GetExtension(filePath);
            MediaKind kind;
            if (ImageExtensions.Contains(ext)) kind = MediaKind.Image;
            else if (VideoExtensions.Contains(ext)) kind = MediaKind.Video;
            else return null;

            var info = new FileInfo(filePath);
            return new MediaItem
            {
                FilePath = info.FullName,
                FileName = info.Name,
                Kind = kind,
                CreationTimeUtc = info.CreationTimeUtc,
                LastWriteTime = info.LastWriteTime,
                FileSizeBytes = info.Length
            };
        }
        catch
        {
            return null;
        }
    }

    public void OpenScreenshotsFolderInExplorer()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{ScreenshotsDirectory}\"",
            UseShellExecute = true
        });
    }

    public void OpenFileSelectedInExplorer(string filePath)
    {
        if (File.Exists(filePath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = true
            });
        }
        else
        {
            OpenScreenshotsFolderInExplorer();
        }
    }
}
