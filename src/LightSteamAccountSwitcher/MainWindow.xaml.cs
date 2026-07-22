using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using LightSteamAccountSwitcher.ViewModels;
using LightSteamAccountSwitcher.Windows;

namespace LightSteamAccountSwitcher;

public partial class MainWindow : Window
{
    private TrayIconHelper? _trayIconHelper;

    public MainWindow()
    {
        InitializeComponent();
    }

    public void UpdateTrayIconState()
    {
        var app = (App)Application.Current;
        var isBackgroundMode = app.SettingsService?.Settings.BackgroundMode ?? false;

        if (isBackgroundMode)
        {
            if (_trayIconHelper == null)
            {
                InitializeTrayIcon();
            }
        }
        else
        {
            if (_trayIconHelper != null)
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    var hwndSource = HwndSource.FromHwnd(hwnd);
                    hwndSource?.RemoveHook(_trayIconHelper.ProcessWindowMessage);
                }
                _trayIconHelper.Dispose();
                _trayIconHelper = null;
            }
        }
    }

    private void InitializeTrayIcon()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).EnsureHandle();
            if (hwnd == IntPtr.Zero) return;

            var hwndSource = HwndSource.FromHwnd(hwnd);
            _trayIconHelper = new TrayIconHelper();

            hwndSource?.AddHook(_trayIconHelper.ProcessWindowMessage);
            _trayIconHelper.Initialize(hwnd, "Light Steam Account Switcher");

            _trayIconHelper.TrayIconClicked += (s, e) =>
            {
                RestoreWindow();
            };

            _trayIconHelper.TrayIconRightClicked += (s, e) =>
            {
                ShowTrayContextMenu();
            };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to initialize Tray Icon: {ex.Message}");
        }
    }

    public void RestoreWindow()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        else if (WindowState != WindowState.Normal)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        Focus();
    }

    private void ShowTrayContextMenu()
    {
        var menu = new ContextMenu();

        var openItem = new MenuItem { Header = "Show Window", FontWeight = FontWeights.Bold };
        openItem.Click += (s, e) => RestoreWindow();
        menu.Items.Add(openItem);

        var settingsItem = new MenuItem { Header = "Settings" };
        settingsItem.Click += (s, e) =>
        {
            RestoreWindow();
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.OpenSettingsCommand.Execute(null);
            }
        };
        menu.Items.Add(settingsItem);

        menu.Items.Add(new Separator());

        var exitItem = new MenuItem { Header = "Exit Completely" };
        exitItem.Click += (s, e) =>
        {
            ((App)Application.Current).ExitCompletely();
        };
        menu.Items.Add(exitItem);

        menu.IsOpen = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        var app = (App)Application.Current;
        if (app.ShutdownMode == ShutdownMode.OnExplicitShutdown && !app.IsShuttingDown)
        {
            e.Cancel = true;
            Hide();

            if (DataContext is MainWindowViewModel vm && _trayIconHelper != null)
            {
                _ = vm.CheckAndShowTrayNotification(() =>
                {
                    _trayIconHelper.ShowBalloon("Light Steam Account Switcher", "App is running in the background tray.");
                });
            }

            // Memory Optimization on Hide
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        else
        {
            _trayIconHelper?.Dispose();
        }

        base.OnClosing(e);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }
}