using System.IO;

namespace SnipSlate.Services;

public static class CrashLogger
{
    public static string LogDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnipSlate", "logs");

    public static string LogFilePath => Path.Combine(LogDirectory, "snipslate.log");

    public static void Log(string context, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var entry =
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{context}] {ex.GetType().FullName}: {ex.Message}\n" +
                $"{ex.StackTrace}\n" +
                (ex.InnerException is not null ? $"Inner: {ex.InnerException}\n" : string.Empty) +
                new string('-', 70) + "\n";

            File.AppendAllText(LogFilePath, entry);
            Console.Error.WriteLine(entry);
        }
        catch
        {
            // Never throw from logger
        }
    }
}
