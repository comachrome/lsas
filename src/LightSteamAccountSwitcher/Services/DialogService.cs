using System.Windows;
using LightSteamAccountSwitcher.ViewModels;

namespace LightSteamAccountSwitcher.Services;

public class DialogService : IDialogService
{
    private readonly Func<AboutViewModel> _aboutViewModelFactory;
    private readonly Func<SettingsViewModel> _settingsViewModelFactory;

    public DialogService(
        Func<AboutViewModel> aboutViewModelFactory,
        Func<SettingsViewModel> settingsViewModelFactory)
    {
        _aboutViewModelFactory = aboutViewModelFactory;
        _settingsViewModelFactory = settingsViewModelFactory;
    }

    public void ShowAboutDialog()
    {
        var aboutWindow = new AboutWindow(_aboutViewModelFactory());
        aboutWindow.Owner = Application.Current.MainWindow;
        aboutWindow.ShowDialog();
    }

    public void ShowSettingsDialog()
    {
        var settingsWindow = new SettingsWindow(_settingsViewModelFactory());
        settingsWindow.Owner = Application.Current.MainWindow;
        settingsWindow.ShowDialog();
    }
}
