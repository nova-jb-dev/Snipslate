using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;

namespace SnipSlate.Services;

public static class FfmpegLocatorService
{
    private const string EmbeddedResourceName = "SnipSlate.Assets.ffmpeg.exe";
    private static readonly string[] DownloadMirrorUrls =
    {
        "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip",
        "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip"
    };

    public static string LocalBinDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnipSlate", "bin");

    public static string LocalFfmpegPath => Path.Combine(LocalBinDirectory, "ffmpeg.exe");

    public static string? ResolveFfmpegPath(string? customPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customPath) && File.Exists(customPath))
        {
            return customPath;
        }

        var nextToExe = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(nextToExe))
        {
            return nextToExe;
        }

        if (File.Exists(LocalFfmpegPath))
        {
            return LocalFfmpegPath;
        }

        if (TryExtractEmbeddedFfmpeg(out var extracted))
        {
            return extracted;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "ffmpeg.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
                // Ignore malformed PATH entries
            }
        }

        var wingetLink = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WinGet", "Links", "ffmpeg.exe");
        if (File.Exists(wingetLink))
        {
            return wingetLink;
        }

        var programFilesCandidate = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "ffmpeg", "bin", "ffmpeg.exe");
        if (File.Exists(programFilesCandidate))
        {
            return programFilesCandidate;
        }

        return null;
    }

    private static bool TryExtractEmbeddedFfmpeg(out string path)
    {
        path = LocalFfmpegPath;
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream(EmbeddedResourceName);
            if (stream is null) return false;

            Directory.CreateDirectory(LocalBinDirectory);
            using var fs = new FileStream(LocalFfmpegPath, FileMode.Create, FileAccess.Write, FileShare.None);
            stream.CopyTo(fs);
            return File.Exists(LocalFfmpegPath);
        }
        catch
        {
            return false;
        }
    }

    public static async Task<string> DownloadFfmpegAsync(IProgress<string>? status = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(LocalBinDirectory);
        var tempZip = Path.Combine(Path.GetTempPath(), $"snipslate_ffmpeg_{Guid.NewGuid():N}.zip");

        try
        {
            status?.Report("Downloading FFmpeg...");
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SnipSlate/1.0");

            Exception? lastError = null;
            bool downloaded = false;

            foreach (var url in DownloadMirrorUrls)
            {
                try
                {
                    using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                    response.EnsureSuccessStatusCode();
                    await using var netStream = await response.Content.ReadAsStreamAsync(ct);
                    await using var fileStream = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None);
                    await netStream.CopyToAsync(fileStream, ct);
                    downloaded = true;
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lastError = ex;
                }
            }

            if (!downloaded)
            {
                throw lastError ?? new HttpRequestException("All FFmpeg download mirrors failed.");
            }

            status?.Report("Extracting ffmpeg.exe...");
            using var archive = ZipFile.OpenRead(tempZip);
            var entry = archive.Entries.FirstOrDefault(e =>
                e.FullName.EndsWith("/ffmpeg.exe", StringComparison.OrdinalIgnoreCase) ||
                e.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase));

            if (entry is null)
            {
                throw new InvalidOperationException("ffmpeg.exe was not found inside the downloaded archive.");
            }

            entry.ExtractToFile(LocalFfmpegPath, overwrite: true);
            status?.Report("FFmpeg ready.");
            return LocalFfmpegPath;
        }
        finally
        {
            try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
        }
    }
}
