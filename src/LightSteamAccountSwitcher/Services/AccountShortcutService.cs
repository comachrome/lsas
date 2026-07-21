using System;
using System.IO;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Models;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Steam;
using LightSteamAccountSwitcher.Windows;

namespace LightSteamAccountSwitcher.Services;

public class AccountShortcutService : IAccountShortcutService
{
    private readonly ISettingsService _settingsService;
    private readonly IAppDataService _appDataService;
    private readonly IImageCache _imageCache;
    private readonly IIconHelper _iconHelper;
    private readonly IShortcutHelper _shortcutHelper;

    public AccountShortcutService(
        ISettingsService settingsService,
        IAppDataService appDataService,
        IImageCache imageCache,
        IIconHelper iconHelper,
        IShortcutHelper shortcutHelper)
    {
        _settingsService = settingsService;
        _appDataService = appDataService;
        _imageCache = imageCache;
        _iconHelper = iconHelper;
        _shortcutHelper = shortcutHelper;
    }

    public void CreateAccountDesktopShortcut(SteamAccount account)
    {
        if (account == null) return;

        var exePath = Environment.ProcessPath;
        var startupHelper = new StartupHelper();
        if (_settingsService.Settings.BackgroundMode || startupHelper.IsInstalledToAppData())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            exePath = Path.Combine(localAppData, "LightSteamAccountSwitcher", "LightSteamAccountSwitcher.exe");
        }

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        var shortcutPath = Path.Combine(desktop, $"Switch to {account.AccountName}.lnk");

        var iconPath = _imageCache.GetCachedIconPath(account.SteamId64);
        if (iconPath == null)
        {
            var avatarPath = Path.Combine(_appDataService.GetCachePath(Constants.AvatarsFolderName), $"{account.SteamId64}.jpg");
            if (File.Exists(avatarPath))
            {
                var newIconPath = Path.ChangeExtension(avatarPath, ".ico");
                _iconHelper.CreateIconFromImage(avatarPath, newIconPath);
                if (File.Exists(newIconPath))
                {
                    iconPath = newIconPath;
                }
            }
        }

        _shortcutHelper.CreateShortcut(
            shortcutPath,
            exePath!,
            $"--switch {account.SteamId64}",
            $"Switch to {account.AccountName}",
            iconPath ?? "");
    }
}
