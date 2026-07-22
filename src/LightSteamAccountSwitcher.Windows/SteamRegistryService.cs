using System.IO;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace LightSteamAccountSwitcher.Windows;

[SupportedOSPlatform("windows")]
public class SteamRegistryService : ISteamRegistryService
{
    private const string SteamRegistryPath = @"Software\Valve\Steam";

    public string? GetSteamPath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SteamRegistryPath);
        var path = key?.GetValue("SteamPath") as string;
        return path?.Replace('/', Path.DirectorySeparatorChar);
    }

    public string? GetAutoLoginUser()
    {
        using var key = Registry.CurrentUser.OpenSubKey(SteamRegistryPath);
        return key?.GetValue("AutoLoginUser") as string;
    }

    public void SetAutoLoginUser(string username)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SteamRegistryPath);
        key.SetValue("AutoLoginUser", username);
    }

    public void SetRememberPassword(bool remember)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SteamRegistryPath);
        key.SetValue("RememberPassword", remember ? 1 : 0);
    }
}
