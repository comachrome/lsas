using System;
using System.IO;
using Microsoft.Win32;

namespace LightSteamAccountSwitcher.Windows;

public class StartupService : IStartupService
{
    private const string AppName = "LightSteamAccountSwitcher";
    private const string RegistryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    public bool SetStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKey, true);
            if (key == null) return false;

            if (enable)
            {
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var appDataExePath = Path.Combine(localAppData, AppName, $"{AppName}.exe");

                // Prefer AppData path if file exists there, or fallback to current process path
                var targetExePath = File.Exists(appDataExePath) ? appDataExePath : (Environment.ProcessPath ?? appDataExePath);

                if (!string.IsNullOrEmpty(targetExePath))
                {
                    key.SetValue(AppName, $"\"{targetExePath}\" --background");
                    return true;
                }
            }
            else
            {
                key.DeleteValue(AppName, false);
                return true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to set startup: {ex.Message}");
        }
        return false;
    }

    public bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKey, false);
            if (key == null) return false;

            var value = key.GetValue(AppName) as string;
            return !string.IsNullOrEmpty(value);
        }
        catch
        {
            return false;
        }
    }

    public bool IsInstalledToAppData()
    {
        var currentExePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(currentExePath)) return false;

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appDataExePath = Path.Combine(localAppData, AppName, $"{AppName}.exe");

        return currentExePath.Equals(appDataExePath, StringComparison.OrdinalIgnoreCase);
    }

    public bool InstallAndRestart()
    {
        try
        {
            var currentExePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(currentExePath)) return false;

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var appFolder = Path.Combine(localAppData, AppName);
            var appDataExePath = Path.Combine(appFolder, $"{AppName}.exe");

            if (!Directory.Exists(appFolder))
            {
                Directory.CreateDirectory(appFolder);
            }

            File.Copy(currentExePath, appDataExePath, true);

            try
            {
                var originalDir = Path.GetDirectoryName(currentExePath);
                if (!string.IsNullOrEmpty(originalDir))
                {
                    var shortcutPath = Path.Combine(originalDir, $"{AppName}.lnk");
                    var shortcutService = new ShortcutService();
                    shortcutService.CreateShortcut(shortcutPath, appDataExePath, "", $"Launch {AppName}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to create shortcut: {ex.Message}");
            }

            // Register AppData exe path in Windows Registry startup
            using (var key = Registry.CurrentUser.OpenSubKey(RegistryKey, true))
            {
                key?.SetValue(AppName, $"\"{appDataExePath}\" --background");
            }

            // Restart app in AppData (unhidden, so user sees app open)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = appDataExePath,
                Arguments = $"--delete-old \"{currentExePath}\"",
                UseShellExecute = true
            });

            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to install and restart: {ex.Message}");
            return false;
        }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string lpExistingFileName, string? lpNewFileName, int dwFlags);
    private const int MOVEFILE_DELAY_UNTIL_REBOOT = 0x4;

    public static void ScheduleDeleteOnReboot(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                MoveFileEx(filePath, null, MOVEFILE_DELAY_UNTIL_REBOOT);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to schedule delete on reboot: {ex.Message}");
        }
    }

    void IStartupService.ScheduleDeleteOnReboot(string filePath) => ScheduleDeleteOnReboot(filePath);

    public bool UninstallAndRestart(string targetExePath)
    {
        try
        {
            var currentExePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(currentExePath)) return false;

            SetStartup(false);

            if (string.IsNullOrEmpty(targetExePath))
            {
                return false;
            }

            var targetDir = Path.GetDirectoryName(targetExePath);
            if (!string.IsNullOrEmpty(targetDir) && Directory.Exists(targetDir))
            {
                // Delete shortcut if present
                var shortcutPath = Path.Combine(targetDir, $"{AppName}.lnk");
                if (File.Exists(shortcutPath))
                {
                    try
                    {
                        File.Delete(shortcutPath);
                        ShellNotifyHelper.NotifyFileDeleted(shortcutPath);
                    }
                    catch { }
                }

                // Copy AppData exe back to targetExePath
                File.Copy(currentExePath, targetExePath, true);

                // Start restored exe with --delete-old "currentExePath"
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = targetExePath,
                    Arguments = $"--delete-old \"{currentExePath}\"",
                    UseShellExecute = true
                });

                return true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to uninstall and restart: {ex.Message}");
        }

        return false;
    }
}
