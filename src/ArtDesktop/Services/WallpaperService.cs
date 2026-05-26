using System.Runtime.InteropServices;

namespace ArtDesktop.Services;

public enum WallpaperPosition
{
    Center = 0,
    Tile = 1,
    Stretch = 2,
    Fit = 3,
    Fill = 4,
    Span = 5,
}

public record MonitorInfo(string Id, int Width, int Height);

public class WallpaperService
{
    private readonly IDesktopWallpaper _wallpaper;

    public WallpaperService()
    {
        var type = Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))
            ?? throw new InvalidOperationException("DesktopWallpaper COM class not registered");
        _wallpaper = (IDesktopWallpaper)Activator.CreateInstance(type)!;
    }

    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        uint count = _wallpaper.GetMonitorDevicePathCount();
        var list = new List<MonitorInfo>((int)count);
        for (uint i = 0; i < count; i++)
        {
            string id;
            try { id = _wallpaper.GetMonitorDevicePathAt(i); }
            catch { continue; }
            if (string.IsNullOrEmpty(id)) continue;

            try
            {
                _wallpaper.GetMonitorRECT(id, out RECT rect);
                int w = rect.Right - rect.Left;
                int h = rect.Bottom - rect.Top;
                if (w <= 0 || h <= 0) continue;
                list.Add(new MonitorInfo(id, w, h));
            }
            catch
            {
                // Monitor in DevicePathCount but currently disconnected — skip.
            }
        }
        return list;
    }

    public void SetAllMonitors(string imagePath)
    {
        _wallpaper.SetWallpaper(null!, imagePath);
    }

    public void SetMonitor(string monitorId, string imagePath)
    {
        _wallpaper.SetWallpaper(monitorId, imagePath);
    }

    public void SetPosition(WallpaperPosition position)
    {
        _wallpaper.SetPosition((int)position);
    }

    public string? GetCurrentWallpaper(string? monitorId = null)
    {
        return _wallpaper.GetWallpaper(monitorId!);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [ComImport]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID,
                          [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint monitorIndex);

        uint GetMonitorDevicePathCount();

        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorID, out RECT displayRect);

        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();

        void SetPosition(int position);
        int GetPosition();

        void SetSlideshow(IntPtr items);
        IntPtr GetSlideshow();

        void SetSlideshowOptions(int options, uint slideshowTick);
        void GetSlideshowOptions(out int options, out uint slideshowTick);

        void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string monitorID, int direction);

        int GetStatus();

        void Enable([MarshalAs(UnmanagedType.Bool)] bool enable);
    }
}
