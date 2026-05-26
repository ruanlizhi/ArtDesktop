using System.IO;

namespace ArtDesktop.Services;

public static class Logger
{
    private static readonly object _lock = new();
    private static readonly string _logPath;

    static Logger()
    {
        string appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ArtDesktop");
        Directory.CreateDirectory(appData);
        _logPath = Path.Combine(appData, "diagnostic.log");
    }

    public static void Info(string message) => Write("INFO", message);
    public static void Error(string message, Exception? ex = null)
    {
        if (ex != null) message += $"\n{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}";
        Write("ERROR", message);
    }

    private static void Write(string level, string message)
    {
        try
        {
            lock (_lock)
            {
                File.AppendAllText(_logPath,
                    $"[{DateTime.Now:HH:mm:ss.fff}] [{level}] {message}\n");
            }
        }
        catch { /* nothing we can do */ }
    }
}
