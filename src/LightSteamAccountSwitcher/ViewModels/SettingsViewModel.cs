using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Services;
using LightSteamAccountSwitcher.Steam;

namespace LightSteamAccountSwitcher.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISteamService _steamService;
    private readonly ISettingsService _settingsService;
    private readonly IBackgroundModeService _backgroundModeService;
    private readonly IDataWipeService _dataWipeService;

    [ObservableProperty]
    private bool _autoClose;

    [ObservableProperty]
    private bool _forceKillSteam;

    private bool _backgroundMode;
    private bool _isUpdatingBackgroundMode;

    public bool BackgroundMode
    {
        get => _backgroundMode;
        set
        {
            if (SetProperty(ref _backgroundMode, value))
            {
                if (!_isUpdatingBackgroundMode && value != _settingsService.Settings.BackgroundMode)
                {
                    _ = ToggleBackgroundModeInternal(value);
                }
            }
        }
    }

    [ObservableProperty]
    private string _autoCloseLabelText = "Auto-close after switch";

    public SettingsViewModel(
        ISteamService steamService,
        ISettingsService settingsService,
        IBackgroundModeService backgroundModeService,
        IDataWipeService dataWipeService)
    {
        _steamService = steamService;
        _settingsService = settingsService;
        _backgroundModeService = backgroundModeService;
        _dataWipeService = dataWipeService;

        _settingsService.Load();
        AutoClose = _settingsService.Settings.AutoClose;
        ForceKillSteam = _settingsService.Settings.ForceKillSteam;
        _backgroundMode = _settingsService.Settings.BackgroundMode;
        UpdateAutoCloseLabel();
    }

    private void UpdateAutoCloseLabel()
    {
        AutoCloseLabelText = BackgroundMode ? "Auto-hide after switch" : "Auto-close after switch";
    }

    private async Task ToggleBackgroundModeInternal(bool newValue)
    {
        await _backgroundModeService.ToggleBackgroundMode(newValue);
        _isUpdatingBackgroundMode = true;
        BackgroundMode = _settingsService.Settings.BackgroundMode;
        _isUpdatingBackgroundMode = false;
        UpdateAutoCloseLabel();
    }

    [RelayCommand]
    private async Task Save(CancellationToken cancellationToken)
    {
        _settingsService.Settings.AutoClose = AutoClose;
        _settingsService.Settings.ForceKillSteam = ForceKillSteam;
        await _settingsService.Save(cancellationToken);
    }

    [RelayCommand]
    private async Task ClearCache(CancellationToken cancellationToken)
    {
        if (MessageBox.Show("Are you sure you want to clear all cached images and data?",
                "Clear Cache",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) ==
            MessageBoxResult.Yes)
        {
            await _steamService.ClearCache(cancellationToken);
            MessageBox.Show("Cache cleared.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    [RelayCommand]
    private void WipeData()
    {
        var result = MessageBox.Show(
            "Are you sure you want to delete ALL application data (settings, cache, logs), " +
            "disable autostart and exit? This cannot be undone.",
            "Wipe Data",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        var wipe = _dataWipeService.WipeAll();

        var (message, icon) = wipe.Outcome switch
        {
            DataWipeOutcome.RestoredToOriginalLocation =>
                ($"All data has been deleted. The app was moved back to:\n{wipe.ExecutablePath}", MessageBoxImage.Information),
            DataWipeOutcome.ExecutableKept =>
                ($"All data has been deleted. The original app location is unknown, so the executable was kept at:\n{wipe.ExecutablePath}\n\nYou can delete it manually after exit.", MessageBoxImage.Information),
            DataWipeOutcome.Partial =>
                ("Some files could not be deleted (they may be in use). The rest of the data has been removed.", MessageBoxImage.Warning),
            _ => ("All data has been deleted.", MessageBoxImage.Information)
        };

        MessageBox.Show(message, "Wipe Data", MessageBoxButton.OK, icon);
        ((App)Application.Current).ExitCompletely();
    }

    [RelayCommand]
    private void ExitCompletely()
    {
        ((App)Application.Current).ExitCompletely();
    }
}