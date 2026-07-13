using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Steam;

namespace LightSteamAccountSwitcher.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISteamService _steamService;
    private readonly ISettingsService _settingsService;
    private readonly IAppDataService _appDataService;

    [ObservableProperty]
    private bool _autoClose;

    [ObservableProperty]
    private bool _forceKillSteam;

    public SettingsViewModel(
        ISteamService steamService,
        ISettingsService settingsService,
        IAppDataService appDataService)
    {
        _steamService = steamService;
        _settingsService = settingsService;
        _appDataService = appDataService;

        _settingsService.Load();
        AutoClose = _settingsService.Settings.AutoClose;
        ForceKillSteam = _settingsService.Settings.ForceKillSteam;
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
            "Are you sure you want to delete ALL application data and exit? This cannot be undone.",
            "Wipe Data",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            var appData = _appDataService.GetAppDataPath();
            if (Directory.Exists(appData))
            {
                Directory.Delete(appData, true);
            }

            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error wiping data: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}