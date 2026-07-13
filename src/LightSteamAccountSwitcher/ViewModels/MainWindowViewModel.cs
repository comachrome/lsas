using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Services;
using LightSteamAccountSwitcher.Steam;
using LightSteamAccountSwitcher.Windows;

namespace LightSteamAccountSwitcher.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly ISteamService _steamService;
    private readonly IDialogService _dialogService;
    private readonly IUpdateService _updateService;
    private readonly ISteamRegistryHelper _registryHelper;
    private readonly IAppDataService _appDataService;
    private readonly IIconHelper _iconHelper;
    private readonly IShortcutHelper _shortcutHelper;
    private readonly ISettingsService _settingsService;
    private readonly IImageCache _imageCache;

    [ObservableProperty]
    private ObservableCollection<SteamAccountViewModel> _accounts = [];

    [ObservableProperty]
    private SteamAccountViewModel? _selectedAccount;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private bool _isUpdateAvailable;

    [ObservableProperty]
    private string _updateUrl = string.Empty;

    public MainWindowViewModel(
        ISteamService steamService,
        IDialogService dialogService,
        IUpdateService updateService,
        ISteamRegistryHelper registryHelper,
        IAppDataService appDataService,
        IIconHelper iconHelper,
        IShortcutHelper shortcutHelper,
        ISettingsService settingsService,
        IImageCache imageCache)
    {
        _steamService = steamService;
        _dialogService = dialogService;
        _updateService = updateService;
        _registryHelper = registryHelper;
        _appDataService = appDataService;
        _iconHelper = iconHelper;
        _shortcutHelper = shortcutHelper;
        _settingsService = settingsService;
        _imageCache = imageCache;
    }

    [RelayCommand]
    public async Task LoadAccounts(CancellationToken cancellationToken)
    {
        IsLoading = true;
        StatusMessage = "Loading accounts...";
        Accounts.Clear();

        _ = CheckForUpdates(cancellationToken);

        try
        {
            var (activeUser, accounts) = await Task.Run(async () =>
            {
                var user = _registryHelper.GetAutoLoginUser();
                var accs = await _steamService.GetSteamUsers(cancellationToken);
                return (user, accs);
            }, cancellationToken);

            foreach (var acc in accounts)
            {
                var vm = new SteamAccountViewModel(acc);
                if (!string.IsNullOrEmpty(activeUser) && acc.AccountName == activeUser)
                {
                    vm.IsActive = true;
                }

                Accounts.Add(vm);
            }

            StatusMessage = $"Loaded {Accounts.Count} accounts.";

            _ = Task.Run(async () =>
            {
                foreach (var accVm in Accounts)
                {
                    await _steamService.EnrichAccountInfo(accVm.Model, CancellationToken.None);
                    Application.Current.Dispatcher.Invoke(() => 
                    {
                        accVm.RefreshFromModel();
                        accVm.IsLoading = false;
                    });
                }
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void OpenAbout()
    {
        _dialogService.ShowAboutDialog();
    }

    [RelayCommand]
    private void OpenSettings()
    {
        _dialogService.ShowSettingsDialog();
    }

    [RelayCommand]
    private async Task SwitchAccount(SteamAccountViewModel accountVm, CancellationToken cancellationToken)
    {
        await SwitchWithState(accountVm, 1, cancellationToken);
    }

    [RelayCommand]
    private async Task SwitchOnline(SteamAccountViewModel accountVm, CancellationToken cancellationToken)
    {
        await SwitchWithState(accountVm, 1, cancellationToken);
    }

    [RelayCommand]
    private async Task SwitchInvisible(SteamAccountViewModel accountVm, CancellationToken cancellationToken)
    {
        await SwitchWithState(accountVm, 7, cancellationToken);
    }

    [RelayCommand]
    private async Task SwitchOffline(SteamAccountViewModel accountVm, CancellationToken cancellationToken)
    {
        await SwitchWithState(accountVm, 0, cancellationToken);
    }

    private async Task SwitchWithState(SteamAccountViewModel? accountVm, int state, CancellationToken cancellationToken)
    {
        if (accountVm == null)
        {
            return;
        }

        IsLoading = true;
        StatusMessage = $"Switching to {accountVm.AccountName}...";

        try
        {
            await _steamService.SwitchAccount(accountVm.Model, state, cancellationToken);
            StatusMessage = $"Switched to {accountVm.AccountName}.";
            Accounts.FirstOrDefault(acc => acc.IsActive)?.IsActive = false;
            accountVm.IsActive = true;

            if (_settingsService.Settings.AutoClose)
            {
                Application.Current.Shutdown();
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error switching: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task AddAccount(CancellationToken cancellationToken)
    {
        IsLoading = true;
        StatusMessage = "Starting Steam for new login...";
        try
        {
            await _steamService.StartSteamLogin(cancellationToken);
            StatusMessage = "Steam started. Please log in.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ForgetAccount(SteamAccountViewModel? accountVm, CancellationToken cancellationToken)
    {
        if (accountVm == null)
        {
            return;
        }

        await _steamService.ForgetAccount(accountVm.Model.SteamId64, cancellationToken);
        Accounts.Remove(accountVm);
        StatusMessage = $"Forgot {accountVm.AccountName}";
    }

    [RelayCommand]
    private void OpenGameData(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null)
        {
            return;
        }

        try
        {
            var steamPath = _registryHelper.GetSteamPath();

            if (string.IsNullOrEmpty(steamPath))
            {
                StatusMessage = "Steam path not found.";
                return;
            }

            // Normalize path (SteamPath in registry often uses forward slashes)
            steamPath = steamPath.Replace('/', Path.DirectorySeparatorChar);

            var id32 = new SteamId(accountVm.Model.SteamId64).Id32;
            var path = Path.Combine(steamPath, "userdata", id32);

            if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            }
            else
            {
                StatusMessage = $"Userdata folder not found: {path}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error opening folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CreateShortcut(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null)
        {
            return;
        }

        try
        {
            var exePath = Environment.ProcessPath;
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var shortcutPath = Path.Combine(desktop, $"Switch to {accountVm.AccountName}.lnk");

            var iconPath = _imageCache.GetCachedIconPath(accountVm.Model.SteamId64);
            if (iconPath == null)
            {
                var avatarPath = Path.Combine(_appDataService.GetCachePath(Constants.AvatarsFolderName),
                    $"{accountVm.Model.SteamId64}.jpg");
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
                $"--switch {accountVm.Model.SteamId64}",
                $"Switch to {accountVm.AccountName}",
                iconPath ?? "");

            StatusMessage = "Shortcut created on Desktop.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error creating shortcut: {ex.Message}";
        }
    }

    [RelayCommand]
    private void CopySteamId64(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null)
        {
            return;
        }

        Clipboard.SetText(accountVm.Model.SteamId64);
        StatusMessage = "Copied SteamID64";
    }

    [RelayCommand]
    private void CopySteamId3(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null)
        {
            return;
        }

        var conv = new SteamId(accountVm.Model.SteamId64);
        Clipboard.SetText(conv.Id3);
        StatusMessage = "Copied SteamID3";
    }

    [RelayCommand]
    private void CopySteamIdLegacy(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null)
        {
            return;
        }

        var conv = new SteamId(accountVm.Model.SteamId64);
        Clipboard.SetText(conv.Id);
        StatusMessage = "Copied SteamID";
    }

    [RelayCommand]
    private void CopyProfileLink(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null)
        {
            return;
        }

        Clipboard.SetText($"https://steamcommunity.com/profiles/{accountVm.Model.SteamId64}");
        StatusMessage = "Copied profile link";
    }

    [RelayCommand]
    private void OpenUpdateUrl()
    {
        if (!string.IsNullOrEmpty(UpdateUrl))
        {
            try
            {
                Process.Start(new ProcessStartInfo(UpdateUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error opening URL: {ex.Message}";
            }
        }
    }

    private async Task CheckForUpdates(CancellationToken cancellationToken)
    {
        await Task.Yield();

        try
        {
            var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString();
            if (version == null)
            {
                return;
            }

            var info = await _updateService.CheckForUpdate(version, cancellationToken);
            if (info.IsAvailable)
            {
                UpdateUrl = info.ReleaseUrl;
                IsUpdateAvailable = true;
            }
        }
        catch
        {
            // Fail silently
        }
    }
}