using System.Net.Http;
using System.Windows;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Services;
using LightSteamAccountSwitcher.Steam;
using LightSteamAccountSwitcher.ViewModels;
using LightSteamAccountSwitcher.Windows;

namespace LightSteamAccountSwitcher;

public partial class App : Application
{
    private static HttpClient? _httpClient;
    private readonly CancellationTokenSource _appCts = new();

    public CancellationToken AppShutdownToken => _appCts.Token;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Composition Root Setup
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "LightSteamAccountSwitcher");

        IAppDataService appDataService = new AppDataService();
        ISettingsService settingsService = new SettingsService(appDataService);
        settingsService.Load();

        ISteamRegistryHelper registryHelper = new SteamRegistryHelper();
        ISteamProcessHelper processHelper = new SteamProcessHelper(registryHelper, settingsService);
        IIconHelper iconHelper = new IconHelper();
        IShortcutHelper shortcutHelper = new ShortcutHelper();

        IImageCache imageCache = new ImageCache(_httpClient, appDataService);
        IVacStatusCache vacCache = new VacStatusCache(appDataService);

        ISteamService steamService = new SteamService(_httpClient, imageCache, vacCache, registryHelper, processHelper);
        IUpdateService updateService = new UpdateService(_httpClient);

        IDialogService dialogService = new DialogService(
            () => new AboutViewModel(),
            () => new SettingsViewModel(steamService, settingsService, appDataService)
        );

        // Argument parsing for silent mode
        for (var i = 0; i < e.Args.Length; i++)
        {
            if (e.Args[i] == "--switch" && i + 1 < e.Args.Length)
            {
                var steamId = e.Args[i + 1];

                var state = -1;
                // Scan for state arg
                for (var j = 0; j < e.Args.Length; j++)
                {
                    if (e.Args[j] == "--state" && j + 1 < e.Args.Length)
                    {
                        int.TryParse(e.Args[j + 1], out state);
                    }
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var accounts = await steamService.GetSteamUsers(_appCts.Token);
                        var account = accounts.FirstOrDefault(x => x.SteamId64 == steamId);

                        if (account != null)
                        {
                            await steamService.SwitchAccount(account, state, _appCts.Token);
                        }
                    }
                    catch (Exception ex)
                    {
                        LightSteamAccountSwitcher.Core.Logger.Error($"Error in silent switch: {ex}");
                    }
                    finally
                    {
                        Dispatcher.Invoke(Shutdown);
                    }
                });

                return;
            }
        }

        // Normal startup
        var mainWindowViewModel = new MainWindowViewModel(
            steamService,
            dialogService,
            updateService,
            registryHelper,
            appDataService,
            iconHelper,
            shortcutHelper,
            settingsService,
            imageCache
        );

        var mainWindow = new MainWindow { DataContext = mainWindowViewModel };
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _appCts.Cancel();
        _appCts.Dispose();
        _httpClient?.Dispose();
        base.OnExit(e);
    }
}