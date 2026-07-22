namespace LightSteamAccountSwitcher.Windows;

public interface ISteamRegistryService
{
    string? GetSteamPath();
    string? GetAutoLoginUser();
    void SetAutoLoginUser(string username);
    void SetRememberPassword(bool remember);
}
