using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Models;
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
    private readonly ISteamRegistryService _registryService;
    private readonly ISettingsService _settingsService;
    private readonly IClipboardService _clipboardService;
    private readonly IProcessLauncher _processLauncher;
    private readonly IAccountShortcutService _accountShortcutService;

    // GitHub allows 60 unauthenticated API calls per hour; refreshes must not spend them.
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(6);
    private DateTime _lastUpdateCheckUtc = DateTime.MinValue;

    // Profile enrichment of the latest load; a new load cancels the previous one.
    private CancellationTokenSource? _enrichCts;

    [ObservableProperty]
    private ObservableCollection<SteamAccountViewModel> _accounts = [];

    public ICollectionView AccountsView { get; }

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

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _selectedSortMode = AccountSortModeExtensions.ActiveFirstLabel;

    [ObservableProperty]
    private bool _hasNoMatchingAccounts;

    public ObservableCollection<string> SortModes { get; } = new()
    {
        AccountSortModeExtensions.ActiveFirstLabel,
        AccountSortModeExtensions.NameAscendingLabel,
        AccountSortModeExtensions.WarningsFirstLabel
    };

    public MainWindowViewModel(
        ISteamService steamService,
        IDialogService dialogService,
        IUpdateService updateService,
        ISteamRegistryService registryService,
        ISettingsService settingsService,
        IClipboardService clipboardService,
        IProcessLauncher processLauncher,
        IAccountShortcutService accountShortcutService)
    {
        _steamService = steamService;
        _dialogService = dialogService;
        _updateService = updateService;
        _registryService = registryService;
        _settingsService = settingsService;
        _clipboardService = clipboardService;
        _processLauncher = processLauncher;
        _accountShortcutService = accountShortcutService;

        AccountsView = CollectionViewSource.GetDefaultView(Accounts);
        AccountsView.Filter = FilterAccounts;
        ApplySorting();
    }

    partial void OnSearchTextChanged(string value)
    {
        AccountsView.Refresh();
        UpdateHasNoMatchingAccounts();
    }

    partial void OnSelectedSortModeChanged(string value)
    {
        ApplySorting();
    }

    private bool FilterAccounts(object item)
    {
        if (item is not SteamAccountViewModel acc) return false;
        if (string.IsNullOrWhiteSpace(SearchText)) return true;

        var query = SearchText.Trim();
        return acc.PersonaName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               acc.AccountName.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    public void ApplySorting()
    {
        AccountsView.SortDescriptions.Clear();

        var sortMode = AccountSortModeExtensions.FromLabel(SelectedSortMode);
        switch (sortMode)
        {
            case AccountSortMode.NameAscending:
                AccountsView.SortDescriptions.Add(new SortDescription(nameof(SteamAccountViewModel.PersonaName), ListSortDirection.Ascending));
                break;
            case AccountSortMode.WarningsFirst:
                AccountsView.SortDescriptions.Add(new SortDescription(nameof(SteamAccountViewModel.IsVacBanned), ListSortDirection.Descending));
                AccountsView.SortDescriptions.Add(new SortDescription(nameof(SteamAccountViewModel.IsLimited), ListSortDirection.Descending));
                AccountsView.SortDescriptions.Add(new SortDescription(nameof(SteamAccountViewModel.PersonaName), ListSortDirection.Ascending));
                break;
            case AccountSortMode.ActiveFirst:
            default:
                AccountsView.SortDescriptions.Add(new SortDescription(nameof(SteamAccountViewModel.IsActive), ListSortDirection.Descending));
                AccountsView.SortDescriptions.Add(new SortDescription(nameof(SteamAccountViewModel.PersonaName), ListSortDirection.Ascending));
                break;
        }

        UpdateHasNoMatchingAccounts();
    }

    private void UpdateHasNoMatchingAccounts()
    {
        HasNoMatchingAccounts = AccountsView.IsEmpty;
    }

    public async Task CheckAndShowTrayNotification(Action showNotificationAction)
    {
        if (!_settingsService.Settings.HasShownTrayNotification)
        {
            _settingsService.Settings.HasShownTrayNotification = true;
            await _settingsService.Save(CancellationToken.None);
            showNotificationAction();
        }
    }

    [RelayCommand]
    public async Task LoadAccounts(CancellationToken cancellationToken)
    {
        CancelEnrichment();
        var enrichCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _enrichCts = enrichCts;

        IsLoading = true;
        StatusMessage = "Loading accounts...";
        Accounts.Clear();

        if (DateTime.UtcNow - _lastUpdateCheckUtc >= UpdateCheckInterval)
        {
            _lastUpdateCheckUtc = DateTime.UtcNow;
            _ = CheckForUpdates(cancellationToken);
        }

        try
        {
            var activeUser = _registryService.GetAutoLoginUser();
            var accounts = await _steamService.GetSteamUsers(cancellationToken);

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
            ApplySorting();

            _ = EnrichAccounts(Accounts.ToList(), enrichCts);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
            UpdateHasNoMatchingAccounts();
        }
    }

    private void CancelEnrichment()
    {
        try
        {
            _enrichCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Previous enrichment already finished and disposed its source
        }
    }

    private async Task EnrichAccounts(IReadOnlyList<SteamAccountViewModel> accounts, CancellationTokenSource enrichCts)
    {
        var cancellationToken = enrichCts.Token;
        try
        {
            foreach (var accVm in accounts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _steamService.EnrichAccountInfo(accVm.Model, cancellationToken);

                // A newer load may have replaced these view models while the request was in flight.
                cancellationToken.ThrowIfCancellationRequested();
                Application.Current.Dispatcher.Invoke(() =>
                {
                    accVm.RefreshFromModel();
                    accVm.IsLoading = false;
                    ApplySorting();
                });
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer refresh, or the app is shutting down
        }
        finally
        {
            if (ReferenceEquals(_enrichCts, enrichCts))
            {
                _enrichCts = null;
            }

            enrichCts.Dispose();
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
        await SwitchWithState(accountVm, SteamPersonaState.Online, cancellationToken);
    }

    [RelayCommand]
    private async Task SwitchOnline(SteamAccountViewModel accountVm, CancellationToken cancellationToken)
    {
        await SwitchWithState(accountVm, SteamPersonaState.Online, cancellationToken);
    }

    [RelayCommand]
    private async Task SwitchInvisible(SteamAccountViewModel accountVm, CancellationToken cancellationToken)
    {
        await SwitchWithState(accountVm, SteamPersonaState.Invisible, cancellationToken);
    }

    [RelayCommand]
    private async Task SwitchOffline(SteamAccountViewModel accountVm, CancellationToken cancellationToken)
    {
        await SwitchWithState(accountVm, SteamPersonaState.Offline, cancellationToken);
    }

    private async Task SwitchWithState(SteamAccountViewModel? accountVm, SteamPersonaState state, CancellationToken cancellationToken)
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
            ApplySorting();

            if (_settingsService.Settings.AutoClose)
            {
                if (_settingsService.Settings.BackgroundMode)
                {
                    Application.Current.MainWindow?.Hide();
                }
                else
                {
                    Application.Current.Shutdown();
                }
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

        var steamRunning = _steamService.IsSteamRunning();
        var message =
            $"Remove \"{accountVm.AccountName}\" from Steam's saved accounts?\n\n" +
            "Signing in to it again will require the password and Steam Guard code." +
            (steamRunning ? "\n\nSteam is running and will be restarted." : "");

        if (!_dialogService.Confirm(message, "Forget Account"))
        {
            return;
        }

        IsLoading = true;
        StatusMessage = $"Forgetting {accountVm.AccountName}...";
        try
        {
            if (await _steamService.ForgetAccount(accountVm.Model.SteamId64, cancellationToken))
            {
                Accounts.Remove(accountVm);
                StatusMessage = $"Forgot {accountVm.AccountName}";
            }
            else
            {
                StatusMessage = $"Could not forget {accountVm.AccountName} (see log).";
            }
        }
        finally
        {
            IsLoading = false;
            UpdateHasNoMatchingAccounts();
        }
    }

    [RelayCommand]
    private void OpenGameData(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null) return;

        try
        {
            var steamPath = _registryService.GetSteamPath();
            if (string.IsNullOrEmpty(steamPath))
            {
                StatusMessage = "Steam path not found.";
                return;
            }

            steamPath = steamPath.Replace('/', Path.DirectorySeparatorChar);
            var id32 = new SteamId(accountVm.Model.SteamId64).Id32;
            var path = Path.Combine(steamPath, "userdata", id32);

            if (Directory.Exists(path))
            {
                _processLauncher.OpenFolder(path);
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
        if (accountVm == null) return;

        try
        {
            _accountShortcutService.CreateAccountDesktopShortcut(accountVm.Model);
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
        if (accountVm == null) return;

        _clipboardService.SetText(accountVm.Model.SteamId64);
        StatusMessage = "Copied SteamID64";
    }

    [RelayCommand]
    private void CopySteamId3(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null) return;

        var conv = new SteamId(accountVm.Model.SteamId64);
        _clipboardService.SetText(conv.Id3);
        StatusMessage = "Copied SteamID3";
    }

    [RelayCommand]
    private void CopySteamIdLegacy(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null) return;

        var conv = new SteamId(accountVm.Model.SteamId64);
        _clipboardService.SetText(conv.Id);
        StatusMessage = "Copied SteamID";
    }

    [RelayCommand]
    private void CopyProfileLink(SteamAccountViewModel? accountVm)
    {
        if (accountVm == null) return;

        _clipboardService.SetText($"https://steamcommunity.com/profiles/{accountVm.Model.SteamId64}");
        StatusMessage = "Copied profile link";
    }

    [RelayCommand]
    private void OpenUpdateUrl()
    {
        if (!string.IsNullOrEmpty(UpdateUrl))
        {
            _processLauncher.OpenUrl(UpdateUrl);
        }
    }

    private async Task CheckForUpdates(CancellationToken cancellationToken)
    {
        await Task.Yield();

        try
        {
            var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString();
            if (version == null) return;

            var info = await _updateService.CheckForUpdate(version, cancellationToken);
            if (info.IsAvailable)
            {
                UpdateUrl = info.ReleaseUrl;
                IsUpdateAvailable = true;
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Error checking for updates: {ex.Message}");
        }
    }
}