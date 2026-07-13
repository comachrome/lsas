namespace LightSteamAccountSwitcher.Core.Services;

public interface IAppDataService
{
    string GetAppDataPath();
    string GetCachePath(string subFolder = "");
}
