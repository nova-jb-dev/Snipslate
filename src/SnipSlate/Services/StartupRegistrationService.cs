using System.IO;
using Microsoft.Win32;

namespace SnipSlate.Services;

public static class StartupRegistrationService
{
    private const string AppValueName = "SnipSlate";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public static bool IsPackagedExe()
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath)) return false;

        if (!Path.GetFileName(exePath).Equals("SnipSlate.exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Skip automatic startup registration during local `dotnet run` debug sessions
        return !exePath.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) &&
               !exePath.Contains(@"\obj\", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsEnabledInWindowsStartup()
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var cmd = runKey?.GetValue(AppValueName) as string;
            if (string.IsNullOrWhiteSpace(cmd)) return false;

            using var approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedKeyPath, writable: false);
            if (approvedKey?.GetValue(AppValueName) is byte[] bytes && bytes.Length > 0)
            {
                // Even first byte (0x02 / 0x06) = Enabled; odd (0x03 / 0x07) = Disabled by user in Task Manager
                return (bytes[0] & 0x01) == 0;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void SetStartupEnabled(bool enabled)
    {
        try
        {
            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath) ||
                    !Path.GetFileName(exePath).Equals("SnipSlate.exe", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath);
                runKey?.SetValue(AppValueName, $"\"{exePath}\" --startup", RegistryValueKind.String);

                // Ensure Windows Startup Apps shows it as Enabled
                using var approvedKey = Registry.CurrentUser.CreateSubKey(StartupApprovedKeyPath);
                var enabledBytes = new byte[12];
                enabledBytes[0] = 0x02;
                approvedKey?.SetValue(AppValueName, enabledBytes, RegistryValueKind.Binary);
            }
            else
            {
                using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                runKey?.DeleteValue(AppValueName, throwOnMissingValue: false);

                using var approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedKeyPath, writable: true);
                approvedKey?.DeleteValue(AppValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry permission issues
        }
    }

    public static void EnsureStartupOnLaunch(SettingsService settings)
    {
        if (!IsPackagedExe()) return;

        if (!settings.Current.StartupConfigured)
        {
            SetStartupEnabled(true);
            settings.Current.RunAtStartup = true;
            settings.Current.StartupConfigured = true;
            settings.Save();
            return;
        }

        // If enabled and user moved SnipSlate.exe to a new folder, keep the Run path updated
        if (settings.Current.RunAtStartup && IsEnabledInWindowsStartup())
        {
            SetStartupEnabled(true);
        }
    }
}
