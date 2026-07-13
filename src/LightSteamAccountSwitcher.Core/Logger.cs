using System.Diagnostics;

namespace LightSteamAccountSwitcher.Core;

public static class Logger
{
    private static readonly string LogPath;
    private static readonly Lock Lock = new();

    static Logger()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(localAppData, Constants.AppDataFolderName);
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        LogPath = Path.Combine(dir, Constants.LogFileName);
    }

    public static void Info(string message)
    {
        Write("INFO", message);
    }

    public static void Warn(string message)
    {
        Write("WARN", message);
    }

    public static void Error(string message, Exception? ex = null)
    {
        var msg = message;
        if (ex != null)
        {
            msg += $"\nException: {ex}";
        }

        Write("ERROR", msg);
    }

    private static void Write(string level, string message)
    {
        var logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}";

        // IDE Output
        Debug.WriteLine(logEntry);

        // File Output
        try
        {
            lock (Lock)
            {
                if (File.Exists(LogPath))
                {
                    var fileInfo = new FileInfo(LogPath);
                    if (fileInfo.Length > 1024 * 1024) // 1 MB limit
                    {
                        var backupPath = LogPath + ".old";
                        File.Copy(LogPath, backupPath, true);
                        File.WriteAllText(LogPath, ""); // Clear current log
                    }
                }

                File.AppendAllText(LogPath, logEntry + Environment.NewLine);
            }
        }
        catch (Exception ex)
        {
            // Fallback if file is locked or inaccessible
            Debug.WriteLine($"[Log Failure] Could not write to log file: {message}. Error: {ex}");
        }
    }
}