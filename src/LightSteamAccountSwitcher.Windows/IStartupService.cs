namespace LightSteamAccountSwitcher.Windows;

public interface IStartupService
{
    bool SetStartup(bool enable);
    bool IsStartupEnabled();
    bool InstallAndRestart();
    bool UninstallAndRestart(string targetExePath);
    bool IsInstalledToAppData();
    void ScheduleDeleteOnReboot(string filePath);
}
