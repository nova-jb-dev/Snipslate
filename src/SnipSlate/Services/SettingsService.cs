using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SnipSlate.Models;

namespace SnipSlate.Services;

public class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsFilePath;

    public AppSettings Current { get; private set; } = new();

    public SettingsService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var configDir = Path.Combine(appData, "SnipSlate");
        Directory.CreateDirectory(configDir);
        _settingsFilePath = Path.Combine(configDir, "settings.json");
        Load();
    }

    public void Load()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                var json = File.ReadAllText(_settingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    Current = loaded;
                }
            }
        }
        catch
        {
            Current = new AppSettings();
        }

        if (string.IsNullOrWhiteSpace(Current.ScreenshotsDirectory))
        {
            Current.ScreenshotsDirectory = AppSettings.GetDefaultScreenshotsDirectory();
        }

        Directory.CreateDirectory(Current.ScreenshotsDirectory);
        PruneMissingRecentFiles();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsFilePath)!);
            var json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(_settingsFilePath, json);
        }
        catch
        {
            // Avoid crashing UI on transient file locks
        }
    }

    public void RecordRecentFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;

        Current.RecentFiles.RemoveAll(p => string.Equals(p, filePath, StringComparison.OrdinalIgnoreCase));
        Current.RecentFiles.Insert(0, filePath);

        int limit = Math.Max(5, Current.CarouselLimit);
        if (Current.RecentFiles.Count > limit)
        {
            Current.RecentFiles.RemoveRange(limit, Current.RecentFiles.Count - limit);
        }

        Current.LastOpenedFile = filePath;
        Save();
    }

    public void RemoveRecentFile(string filePath)
    {
        Current.RecentFiles.RemoveAll(p => string.Equals(p, filePath, StringComparison.OrdinalIgnoreCase));
        if (string.Equals(Current.LastOpenedFile, filePath, StringComparison.OrdinalIgnoreCase))
        {
            Current.LastOpenedFile = Current.RecentFiles.FirstOrDefault();
        }
        Save();
    }

    private void PruneMissingRecentFiles()
    {
        Current.RecentFiles.RemoveAll(p => string.IsNullOrWhiteSpace(p) || !File.Exists(p));
        if (!string.IsNullOrWhiteSpace(Current.LastOpenedFile) && !File.Exists(Current.LastOpenedFile))
        {
            Current.LastOpenedFile = Current.RecentFiles.FirstOrDefault();
        }
    }
}
