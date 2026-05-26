using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using ArtDesktop.Services;
using Hardcodet.Wpf.TaskbarNotification;

namespace ArtDesktop;

public partial class App : Application
{
    public SettingsService Settings { get; private set; } = null!;
    public AssetService Assets { get; private set; } = null!;
    public WallpaperService Wallpaper { get; private set; } = null!;
    public SchedulerService Scheduler { get; private set; } = null!;

    private TaskbarIcon? _trayIcon;
    private MainWindow? _mainWindow;
    public BitmapImage? AppIcon { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            Logger.Info("=== App.OnStartup BEGIN ===");
            Settings = new SettingsService();
            Logger.Info("SettingsService created");
            Assets = new AssetService();
            Logger.Info("AssetService created");
            Wallpaper = new WallpaperService();
            Logger.Info("WallpaperService created");
            Scheduler = new SchedulerService(Settings, Assets, Wallpaper);
            Logger.Info("SchedulerService created");

            _trayIcon = (TaskbarIcon)FindResource("AppTrayIcon");

            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ArtDesktop");
            string iconPath = IconFactory.EnsureAppIcon(appDataDir);
            AppIcon = new BitmapImage();
            AppIcon.BeginInit();
            AppIcon.CacheOption = BitmapCacheOption.OnLoad;
            AppIcon.UriSource = new Uri(iconPath, UriKind.Absolute);
            AppIcon.EndInit();
            AppIcon.Freeze();
            _trayIcon.IconSource = AppIcon;
            Logger.Info($"Tray icon resolved with custom icon at {iconPath}");

            bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            if (!startMinimized)
            {
                ShowMainWindow();
                Logger.Info("MainWindow shown");
            }

            Scheduler.Start();
            Logger.Info("Scheduler started");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"启动失败：{ex.Message}\n\n{ex.StackTrace}", "ArtDesktop", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Scheduler?.Stop();
        Scheduler?.Dispose();
        _trayIcon?.Dispose();
        base.OnExit(e);
    }

    public void ShowMainWindow()
    {
        if (_mainWindow == null || !_mainWindow.IsLoaded)
        {
            _mainWindow = new MainWindow();
        }
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void TrayShowClicked(object sender, RoutedEventArgs e) => ShowMainWindow();
    public async void TrayNextClicked(object sender, RoutedEventArgs e) => await Scheduler.ManualNextAsync();
    public void TrayExitClicked(object sender, RoutedEventArgs e) => Shutdown();
}
