namespace LightSteamAccountSwitcher.Services;

public interface IProcessLauncher
{
    bool OpenUrl(string url);
    bool OpenFolder(string folderPath);
}
