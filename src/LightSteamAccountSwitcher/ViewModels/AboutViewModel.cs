using System.Reflection;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightSteamAccountSwitcher.Services;

namespace LightSteamAccountSwitcher.ViewModels;

public partial class AboutViewModel : ObservableObject
{
    private readonly IProcessLauncher _processLauncher;

    [ObservableProperty]
    private string _version = "Version Unknown";

    public AboutViewModel(IProcessLauncher processLauncher)
    {
        _processLauncher = processLauncher;

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        if (version != null)
        {
            Version = $"Version {version.Major}.{version.Minor}.{version.Build}";
        }
    }

    [RelayCommand]
    private void CloseWindow(Window window)
    {
        window?.Close();
    }

    [RelayCommand]
    private void OpenUrl(string url)
    {
        _processLauncher.OpenUrl(url);
    }
}