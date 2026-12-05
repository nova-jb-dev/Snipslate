using System.Drawing;
using System.Windows;
using SnipSlate.Services;
using Application = System.Windows.Application;

namespace SnipSlate;

public partial class App : Application
{
    private CaptureCoordinator? _coordinator;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            CrashLogger.Log("UI", args.Exception);
            System.Windows.MessageBox.Show(
                $"SnipSlate encountered an unexpected error:\n{args.Exception.Message}\n\nLog saved to:\n{CrashLogger.LogFilePath}",
                "SnipSlate Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                CrashLogger.Log("AppDomain", ex);
            }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            CrashLogger.Log("Task", args.Exception);
            args.SetObserved();
        };

        _singleInstanceMutex = new Mutex(true, "SnipSlate_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "SnipSlate is already running in your system tray.",
                "SnipSlate",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        bool startMinimizedToTray = e.Args.Any(a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase));

        _coordinator = new CaptureCoordinator();
        StartupRegistrationService.EnsureStartupOnLaunch(_coordinator.Settings);
        SetupTrayIcon();
        _coordinator.Initialize(startMinimizedToTray);
    }

    private void SetupTrayIcon()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Open SnipSlate Editor", null, (_, _) => _coordinator?.ShowEditor());
        menu.Items.Add("Photo Capture", null, (_, _) => _ = _coordinator?.StartPhotoCaptureAsync());
        menu.Items.Add("Video Capture", null, (_, _) => _ = _coordinator?.StartVideoCaptureAsync());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Open Screenshots Folder", null, (_, _) => _coordinator?.Storage.OpenScreenshotsFolderInExplorer());
        menu.Items.Add("Settings", null, (_, _) => _coordinator?.OpenSettings());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Exit SnipSlate", null, (_, _) => ShutdownApp());

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = "SnipSlate — Screen & Video Capture",
            Icon = LoadTrayIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) => _coordinator?.ShowEditor();
    }

    private static Icon LoadTrayIcon()
    {
        try
        {
            var info = GetResourceStream(new Uri("pack://application:,,,/Assets/SnipSlate.ico"));
            if (info is not null)
            {
                using var stream = info.Stream;
                return new Icon(stream);
            }
        }
        catch
        {
            // Fallback to default system icon
        }
        return SystemIcons.Application;
    }

    private void ShutdownApp()
    {
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _coordinator?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _coordinator?.Dispose();
        base.OnExit(e);
    }
}
