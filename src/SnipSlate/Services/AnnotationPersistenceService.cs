using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SnipSlate.Models;

namespace SnipSlate.Services;

public sealed class AnnotationPersistenceService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _annotationsDir;
    private readonly string _originalsDir;

    public AnnotationPersistenceService()
    {
        var baseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SnipSlate");
        _annotationsDir = Path.Combine(baseDir, "annotations");
        _originalsDir = Path.Combine(baseDir, "originals");
        Directory.CreateDirectory(_annotationsDir);
        Directory.CreateDirectory(_originalsDir);
    }

    public string GetAnnotationJsonPath(string imageFilePath)
        => Path.Combine(_annotationsDir, ComputeKey(imageFilePath) + ".json");

    public string GetOriginalBackupPath(string imageFilePath)
    {
        var ext = Path.GetExtension(imageFilePath);
        if (string.IsNullOrWhiteSpace(ext)) ext = ".png";
        return Path.Combine(_originalsDir, ComputeKey(imageFilePath) + ext);
    }

    public string ResolveCleanBaseImagePath(string imageFilePath)
    {
        var doc = LoadValidDocument(imageFilePath);
        var backupPath = GetOriginalBackupPath(imageFilePath);
        if (doc is not null && File.Exists(backupPath))
        {
            return backupPath;
        }
        return imageFilePath;
    }

    public AnnotationDocument? LoadAnnotations(string imageFilePath) => LoadValidDocument(imageFilePath);

    private AnnotationDocument? LoadValidDocument(string imageFilePath)
    {
        try
        {
            var jsonPath = GetAnnotationJsonPath(imageFilePath);
            if (!File.Exists(jsonPath) || !File.Exists(imageFilePath)) return null;

            var json = File.ReadAllText(jsonPath);
            var doc = JsonSerializer.Deserialize<AnnotationDocument>(json, JsonOptions);
            if (doc is null) return null;

            // If the file on disk was deleted and recreated (or replaced externally), its size won't match
            if (doc.ExpectedFileSizeBytes > 0)
            {
                long actualLength = new FileInfo(imageFilePath).Length;
                if (actualLength != doc.ExpectedFileSizeBytes)
                {
                    DeleteSidecarFiles(imageFilePath);
                    return null;
                }
            }

            return doc;
        }
        catch
        {
            return null;
        }
    }

    public void EnsureOriginalBackupExists(string imageFilePath)
    {
        var backupPath = GetOriginalBackupPath(imageFilePath);
        if (!File.Exists(backupPath) && File.Exists(imageFilePath))
        {
            File.Copy(imageFilePath, backupPath, overwrite: false);
        }
    }

    public void SaveOriginalBackup(string imageFilePath, System.Windows.Media.Imaging.BitmapSource bitmap)
    {
        var backupPath = GetOriginalBackupPath(imageFilePath);
        Helpers.ImageHelpers.SaveBitmapSourceAsPng(bitmap, backupPath);
    }

    public void SaveAnnotations(string imageFilePath, List<AnnotationItemDto> items, long renderedFileSizeBytes)
    {
        foreach (var item in items)
        {
            SanitizeItem(item);
        }

        var jsonPath = GetAnnotationJsonPath(imageFilePath);
        var doc = new AnnotationDocument
        {
            SourceFilePath = imageFilePath,
            ExpectedFileSizeBytes = renderedFileSizeBytes,
            Items = items
        };
        var json = JsonSerializer.Serialize(doc, JsonOptions);
        File.WriteAllText(jsonPath, json);
    }

    private static void SanitizeItem(AnnotationItemDto item)
    {
        if (!double.IsFinite(item.StrokeWidth)) item.StrokeWidth = 3.0;
        if (!double.IsFinite(item.FontSize)) item.FontSize = 18.0;
        if (!double.IsFinite(item.X1)) item.X1 = 0;
        if (!double.IsFinite(item.Y1)) item.Y1 = 0;
        if (!double.IsFinite(item.X2)) item.X2 = 0;
        if (!double.IsFinite(item.Y2)) item.Y2 = 0;
        if (!double.IsFinite(item.Left)) item.Left = 0;
        if (!double.IsFinite(item.Top)) item.Top = 0;
        if (!double.IsFinite(item.Width)) item.Width = 0;
        if (!double.IsFinite(item.Height)) item.Height = 0;
        if (!double.IsFinite(item.TranslateX)) item.TranslateX = 0;
        if (!double.IsFinite(item.TranslateY)) item.TranslateY = 0;

        foreach (var pt in item.Points)
        {
            if (!double.IsFinite(pt.X)) pt.X = 0;
            if (!double.IsFinite(pt.Y)) pt.Y = 0;
        }
    }

    public void ClearAnnotationsAndRestoreOriginal(string imageFilePath)
    {
        var jsonPath = GetAnnotationJsonPath(imageFilePath);
        var backupPath = GetOriginalBackupPath(imageFilePath);

        if (File.Exists(backupPath))
        {
            try { File.Copy(backupPath, imageFilePath, overwrite: true); } catch { }
            try { File.Delete(backupPath); } catch { }
        }

        if (File.Exists(jsonPath))
        {
            try { File.Delete(jsonPath); } catch { }
        }
    }

    public void DeleteSidecarFiles(string imageFilePath)
    {
        var jsonPath = GetAnnotationJsonPath(imageFilePath);
        var backupPath = GetOriginalBackupPath(imageFilePath);
        try { if (File.Exists(jsonPath)) File.Delete(jsonPath); } catch { }
        try { if (File.Exists(backupPath)) File.Delete(backupPath); } catch { }
    }

    private static string ComputeKey(string filePath)
    {
        var normalized = Path.GetFullPath(filePath).ToLowerInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash)[..24];
    }
}
