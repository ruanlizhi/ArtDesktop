using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace ArtDesktop.Services;

public class AppSettings
{
    public bool AutoStart { get; set; } = false;
    public bool PerMonitorWallpaper { get; set; } = false;
    public string? LastChangeDate { get; set; }  // yyyy-MM-dd
    public int CurrentIndex { get; set; } = -1;  // -1 = never set
}

public class SettingsService
{
    private const string AutoStartRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AutoStartValueName = "ArtDesktop";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _settingsPath;
    public AppSettings Current { get; private set; }

    public SettingsService()
    {
        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ArtDesktop");
        Directory.CreateDirectory(appDataDir);
        _settingsPath = Path.Combine(appDataDir, "settings.json");

        Current = Load();
    }

    private AppSettings Load()
    {
        if (!File.Exists(_settingsPath)) return new AppSettings();
        try
        {
            string json = File.ReadAllText(_settingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOpts) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        string tempPath = _settingsPath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(Current, JsonOpts));
        File.Move(tempPath, _settingsPath, overwrite: true);
    }

    public void SetAutoStart(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(AutoStartRegistryKey, writable: true)
            ?? throw new InvalidOperationException("Cannot open Run registry key");

        if (enabled)
        {
            string exePath = Environment.ProcessPath
                ?? throw new InvalidOperationException("Cannot determine process path");
            key.SetValue(AutoStartValueName, $"\"{exePath}\" --minimized");
        }
        else
        {
            if (key.GetValue(AutoStartValueName) != null)
            {
                key.DeleteValue(AutoStartValueName, throwOnMissingValue: false);
            }
        }
        Current.AutoStart = enabled;
        Save();
    }

    public bool IsAutoStartActuallyEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(AutoStartRegistryKey, writable: false);
        return key?.GetValue(AutoStartValueName) != null;
    }
}
