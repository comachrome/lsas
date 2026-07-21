using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Windows;

namespace LightSteamAccountSwitcher.Services;

public class BackgroundModeService : IBackgroundModeService
{
    private readonly ISettingsService _settingsService;
    private readonly IStartupHelper _startupHelper;

    public BackgroundModeService(ISettingsService settingsService, IStartupHelper startupHelper)
    {
        _settingsService = settingsService;
        _startupHelper = startupHelper;
    }

    public async Task<bool> ToggleBackgroundMode(bool enable)
    {
        if (enable)
        {
            if (!_startupHelper.IsInstalledToAppData())
            {
                var result = MessageBox.Show(
                    "To enable Background Mode reliably, the app will move itself to your AppData folder, create a shortcut here, and restart in the background.\n\nProceed?",
                    "Install Background Mode",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (result == MessageBoxResult.Yes)
                {
                    _settingsService.Settings.BackgroundMode = true;
                    _settingsService.Settings.OriginalExePath = Environment.ProcessPath ?? string.Empty;
                    await _settingsService.Save(CancellationToken.None);

                    if (_startupHelper.InstallAndRestart())
                    {
                        ((App)Application.Current).ExitCompletely();
                        return true;
                    }
                }
                return false;
            }
            else
            {
                _settingsService.Settings.BackgroundMode = true;
                await _settingsService.Save(CancellationToken.None);
                _startupHelper.SetStartup(true);
                Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                UpdateTrayIconStateOnMainWindow();
                return true;
            }
        }
        else
        {
            _settingsService.Settings.BackgroundMode = false;
            await _settingsService.Save(CancellationToken.None);

            if (_startupHelper.IsInstalledToAppData() && !string.IsNullOrEmpty(_settingsService.Settings.OriginalExePath))
            {
                var targetPath = _settingsService.Settings.OriginalExePath;
                _settingsService.Settings.OriginalExePath = string.Empty;
                await _settingsService.Save(CancellationToken.None);

                if (_startupHelper.UninstallAndRestart(targetPath))
                {
                    ((App)Application.Current).ExitCompletely();
                    return true;
                }
            }

            _startupHelper.SetStartup(false);
            Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;
            UpdateTrayIconStateOnMainWindow();
            return true;
        }
    }

    private static void UpdateTrayIconStateOnMainWindow()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (Application.Current.MainWindow is MainWindow mainWin)
            {
                mainWin.UpdateTrayIconState();
            }
        });
    }
}
