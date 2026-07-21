using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.Services;

public interface IAccountShortcutService
{
    void CreateAccountDesktopShortcut(SteamAccount account);
}
