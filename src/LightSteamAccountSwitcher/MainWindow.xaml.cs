using System.Windows;
using LightSteamAccountSwitcher.ViewModels;

namespace LightSteamAccountSwitcher;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (s, e) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                var token = ((App)Application.Current).AppShutdownToken;
                await vm.LoadAccounts(token);
            }
        };
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }
}