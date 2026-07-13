using System.Windows;
using LightSteamAccountSwitcher.ViewModels;

namespace LightSteamAccountSwitcher;

public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}