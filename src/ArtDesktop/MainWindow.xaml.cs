using System.ComponentModel;
using System.Windows;
using System.Windows.Media.Imaging;
using ArtDesktop.Data;
using ArtDesktop.Services;

namespace ArtDesktop;

public partial class MainWindow : Window
{
    private readonly App _app = (App)Application.Current;

    public MainWindow()
    {
        InitializeComponent();
        if (_app.AppIcon != null) Icon = _app.AppIcon;
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;

        _app.Scheduler.WallpaperChanged += Scheduler_WallpaperChanged;
        _app.Scheduler.Error += Scheduler_Error;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        AutoStartCheck.IsChecked = _app.Settings.IsAutoStartActuallyEnabled();
        PerMonitorCheck.IsChecked = _app.Settings.Current.PerMonitorWallpaper;

        RefreshCurrentArtwork();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        // Closing window only hides it — tray stays alive
        e.Cancel = true;
        Hide();
    }

    private void RefreshCurrentArtwork()
    {
        int idx = _app.Settings.Current.CurrentIndex;
        if (idx < 0 || idx >= _app.Assets.ArtworkCount)
        {
            UpdateMetaUI(null);
            return;
        }

        var meta = _app.Assets.GetMeta(idx);
        UpdateMetaUI(meta);

        Task.Run(async () =>
        {
            try
            {
                var preview = await _app.Assets.GetRawPreviewAsync(idx);
                Dispatcher.Invoke(() => UpdatePreviewImage(preview.LocalPath));
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => StatusText.Text = $"加载图片失败：{ex.Message}");
            }
        });
    }

    private void UpdateMetaUI(Artwork? meta)
    {
        if (meta == null)
        {
            TitleText.Text = "尚未加载画作";
            CreatorText.Text = "—";
            AttributionText.Text = "—";
            return;
        }
        TitleText.Text = meta.Title;
        CreatorText.Text = meta.Creator;
        AttributionText.Text = meta.Attribution;
    }

    private void UpdatePreviewImage(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        PreviewImage.Source = bmp;
        LoadingHint.Visibility = Visibility.Collapsed;
    }

    private void Scheduler_WallpaperChanged(object? sender, CachedArtwork e)
    {
        // Load lightweight raw preview for the UI; e.LocalPath is the screen-sized composed wallpaper.
        Task.Run(async () =>
        {
            try
            {
                int idx = _app.Settings.Current.CurrentIndex;
                var preview = await _app.Assets.GetRawPreviewAsync(idx);
                Dispatcher.Invoke(() =>
                {
                    UpdateMetaUI(e.Meta);
                    UpdatePreviewImage(preview.LocalPath);
                    StatusBannerTitle.Text = $"✓ 已设为桌面壁纸 · {DateTime.Now:HH:mm:ss}";
                    StatusBannerDetail.Text = $"《{e.Meta.Title}》— {e.Meta.Creator}";
                    StatusText.Text = $"已合成屏幕分辨率版本 · 详细：{e.LocalPath}";
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => StatusText.Text = $"预览加载失败：{ex.Message}");
            }
        });
    }

    private void Scheduler_Error(object? sender, Exception ex)
    {
        Dispatcher.Invoke(() =>
        {
            StatusBanner.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x3A, 0x1F, 0x1F));
            StatusBanner.BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x7A, 0x3D, 0x3D));
            StatusBannerTitle.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xE0, 0xA0, 0xA0));
            StatusBannerDetail.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xC0, 0x80, 0x80));
            StatusBannerTitle.Text = "✗ 出错";
            StatusBannerDetail.Text = ex.Message;
            StatusText.Text = ex.ToString();
        });
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        NextButton.IsEnabled = false;
        LoadingHint.Visibility = Visibility.Visible;
        try
        {
            await _app.Scheduler.ManualNextAsync();
        }
        finally
        {
            NextButton.IsEnabled = true;
        }
    }

    private void AutoStartCheck_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _app.Settings.SetAutoStart(AutoStartCheck.IsChecked == true);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"设置自启失败：{ex.Message}";
            AutoStartCheck.IsChecked = _app.Settings.IsAutoStartActuallyEnabled();
        }
    }

    private void PerMonitorCheck_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.Current.PerMonitorWallpaper = PerMonitorCheck.IsChecked == true;
        _app.Settings.Save();
    }
}
