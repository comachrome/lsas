namespace LightSteamAccountSwitcher.Windows;

public interface IShortcutService
{
    void CreateShortcut(string shortcutPath, string targetPath, string arguments = "", string description = "", string iconPath = "");
}
