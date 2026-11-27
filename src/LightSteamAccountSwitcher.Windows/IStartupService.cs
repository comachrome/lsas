namespace LightSteamAccountSwitcher.Windows;

public interface IStartupService
{
    bool SetStartup(bool enable);
    bool IsStartupEnabled();
    bool InstallAndRestart();
    bool UninstallAndRestart(string targetExePath);
    /// <summary>Copies the running exe back to <paramref name="targetExePath"/> and removes the launcher shortcut there.</summary>
    bool RestoreExecutable(string targetExePath);
    /// <summary>Starts <paramref name="helperExePath"/> in cleanup mode: it waits for this process to exit, then deletes the AppData folder.</summary>
    bool StartAppDataCleanup(string helperExePath);
    bool IsInstalledToAppData();
    void ScheduleDeleteOnReboot(string filePath);
}
