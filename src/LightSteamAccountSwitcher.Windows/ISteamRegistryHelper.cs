namespace LightSteamAccountSwitcher.Windows;

public interface ISteamRegistryHelper
{
    string? GetSteamPath();
    string? GetAutoLoginUser();
    void SetAutoLoginUser(string username);
    void SetRememberPassword(bool remember);
}
