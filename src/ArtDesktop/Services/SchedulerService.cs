using ArtDesktop.Data;

namespace ArtDesktop.Services;

public class SchedulerService : IDisposable
{
    private const int ChangeHour = 6;        // 06:00 local time
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);

    private readonly SettingsService _settings;
    private readonly AssetService _assets;
    private readonly WallpaperService _wallpaper;
    private readonly Timer _checkTimer;

    public event EventHandler<CachedArtwork>? WallpaperChanged;
    public event EventHandler<Exception>? Error;

    public SchedulerService(SettingsService settings, AssetService assets, WallpaperService wallpaper)
    {
        _settings = settings;
        _assets = assets;
        _wallpaper = wallpaper;
        _checkTimer = new Timer(_ => CheckAndApplyIfDue(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        _checkTimer.Change(TimeSpan.Zero, CheckInterval);
    }

    public void Stop()
    {
        _checkTimer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    public Artwork GetCurrentArtwork()
    {
        int idx = _settings.Current.CurrentIndex;
        if (idx < 0 || idx >= Artworks.All.Length) idx = 0;
        return _assets.GetMeta(idx);
    }

    public async Task ManualNextAsync()
    {
        int nextIdx = NextIndex(_settings.Current.CurrentIndex);
        await ApplyAsync(nextIdx).ConfigureAwait(false);
    }

    private void CheckAndApplyIfDue()
    {
        try
        {
            DateTime now = DateTime.Now;
            DateTime today = now.Date;
            string todayStr = today.ToString("yyyy-MM-dd");

            string? lastStr = _settings.Current.LastChangeDate;
            DateTime? last = TryParseDate(lastStr);

            bool firstRun = last == null;
            bool dueByDate = last != null && today > last.Value && now.Hour >= ChangeHour;

            Logger.Info($"CheckAndApplyIfDue: now={now:HH:mm:ss}, today={todayStr}, lastStr={lastStr ?? "<null>"}, firstRun={firstRun}, dueByDate={dueByDate}");

            if (firstRun || dueByDate)
            {
                int nextIdx = firstRun
                    ? 0
                    : NextIndex(_settings.Current.CurrentIndex);
                Logger.Info($"Triggering ApplyAsync({nextIdx})");
                _ = ApplyAsync(nextIdx);
            }
        }
        catch (Exception ex)
        {
            Logger.Error("CheckAndApplyIfDue failed", ex);
            Error?.Invoke(this, ex);
        }
    }

    private async Task ApplyAsync(int index)
    {
        try
        {
            Logger.Info($"ApplyAsync(index={index}) starting");
            var monitors = _wallpaper.GetMonitors();
            Logger.Info($"Got {monitors.Count} monitor(s)");
            for (int i = 0; i < monitors.Count; i++)
                Logger.Info($"  Monitor[{i}]: {monitors[i].Width}x{monitors[i].Height} id={monitors[i].Id}");
            var primary = monitors.Count > 0 ? monitors[0] : new MonitorInfo("primary", 1920, 1080);

            CachedArtwork cached;

            if (_settings.Current.PerMonitorWallpaper && monitors.Count > 1)
            {
                CachedArtwork? lastForUi = null;
                for (int i = 0; i < monitors.Count; i++)
                {
                    int perMonIdx = (index + i) % _assets.ArtworkCount;
                    var mon = monitors[i];
                    var monArt = await _assets
                        .GetAsync(perMonIdx, mon.Width, mon.Height)
                        .ConfigureAwait(false);
                    _wallpaper.SetMonitor(mon.Id, monArt.LocalPath);
                    if (i == 0) lastForUi = monArt;
                }
                cached = lastForUi!;
            }
            else
            {
                Logger.Info($"Calling GetAsync(index={index}, {primary.Width}x{primary.Height})");
                cached = await _assets
                    .GetAsync(index, primary.Width, primary.Height)
                    .ConfigureAwait(false);
                Logger.Info($"GetAsync returned: {cached.LocalPath}");
                _wallpaper.SetAllMonitors(cached.LocalPath);
                Logger.Info("SetAllMonitors completed");
            }

            // Composed image already matches screen size pixel-for-pixel.
            // Fill = no scaling needed, no cropping happens.
            _wallpaper.SetPosition(WallpaperPosition.Fill);

            _settings.Current.CurrentIndex = index;
            _settings.Current.LastChangeDate = DateTime.Now.Date.ToString("yyyy-MM-dd");
            _settings.Save();

            WallpaperChanged?.Invoke(this, cached);
        }
        catch (Exception ex)
        {
            Logger.Error("ApplyAsync failed", ex);
            Error?.Invoke(this, ex);
        }
    }

    private int NextIndex(int current)
    {
        int n = _assets.ArtworkCount;
        if (n <= 0) return 0;
        return ((current + 1) % n + n) % n;  // handle -1 safely
    }

    private static DateTime? TryParseDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        return DateTime.TryParse(s, out var d) ? d.Date : null;
    }

    public void Dispose() => _checkTimer.Dispose();
}
