namespace LightSteamAccountSwitcher.Windows;

public interface IShortcutHelper
{
    void CreateShortcut(string shortcutPath, string targetPath, string arguments = "", string description = "", string iconPath = "");
}
