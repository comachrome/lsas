using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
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
    private Mutex? _mutex;
    private const string MutexName = "Global\\LightSteamAccountSwitcher_Mutex";
    private const string PipeName = "LightSteamAccountSwitcher_Pipe";
    private ISteamService? _steamService;

    public CancellationToken AppShutdownToken => _appCts.Token;
    public bool IsShuttingDown { get; private set; }
    public ISettingsService SettingsService { get; private set; } = null!;

    public void ExitCompletely()
    {
        IsShuttingDown = true;
        Shutdown();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        SessionEnding += (s, ev) =>
        {
            IsShuttingDown = true;
        };

        if (e.Args.Length >= 2 && e.Args[0] == "--delete-old")
        {
            var oldPath = e.Args[1];
            _ = Task.Run(() => 
            {
                bool deleted = false;
                for (int i = 0; i < 50; i++) // Try for 5 seconds
                {
                    try
                    {
                        if (File.Exists(oldPath))
                        {
                            File.Delete(oldPath);
                            ShellNotifyHelper.NotifyFileDeleted(oldPath);
                        }
                        deleted = true;
                        break;
                    }
                    catch { Thread.Sleep(100); }
                }

                if (!deleted && File.Exists(oldPath))
                {
                    new StartupHelper().ScheduleDeleteOnReboot(oldPath);
                }
            });
        }

        if (!AcquireMutex())
        {
            if (!SendArgsToPrimaryInstance(e.Args))
            {
                Shutdown();
                return;
            }
        }

        base.OnStartup(e);

        // Composition Root Setup
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "LightSteamAccountSwitcher");

        IAppDataService appDataService = new AppDataService();
        ISettingsService settingsService = new SettingsService(appDataService);
        settingsService.Load();

        IStartupHelper startupHelper = new StartupHelper();

        // Automatic Update Installation Logic
        if (settingsService.Settings.BackgroundMode && !startupHelper.IsInstalledToAppData())
        {
            if (startupHelper.InstallAndRestart())
            {
                Shutdown();
                return;
            }
        }

        SettingsService = settingsService;
        ISteamRegistryHelper registryHelper = new SteamRegistryHelper();
        ISteamProcessHelper processHelper = new SteamProcessHelper(registryHelper, settingsService);
        IIconHelper iconHelper = new IconHelper();
        IShortcutHelper shortcutHelper = new ShortcutHelper();

        IImageCache imageCache = new ImageCache(_httpClient, appDataService);
        IVacStatusCache vacCache = new VacStatusCache(appDataService);

        _steamService = new SteamService(_httpClient, imageCache, vacCache, registryHelper, processHelper);
        IUpdateService updateService = new UpdateService(_httpClient);

        IClipboardService clipboardService = new ClipboardService();
        IProcessLauncher processLauncher = new ProcessLauncher();
        IAccountShortcutService accountShortcutService = new AccountShortcutService(settingsService, appDataService, imageCache, iconHelper, shortcutHelper);
        IBackgroundModeService backgroundModeService = new BackgroundModeService(settingsService, startupHelper);

        IDialogService dialogService = new DialogService(
            () => new AboutViewModel(processLauncher),
            () => new SettingsViewModel(_steamService, settingsService, appDataService, backgroundModeService)
        );

        StartPipeServer();

        if (settingsService.Settings.BackgroundMode)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }

        var mainWindowViewModel = new MainWindowViewModel(
            _steamService,
            dialogService,
            updateService,
            registryHelper,
            settingsService,
            clipboardService,
            processLauncher,
            accountShortcutService
        );

        var mainWindow = new MainWindow { DataContext = mainWindowViewModel };

        if (HandleArgs(e.Args))
        {
            return;
        }

        if (!e.Args.Contains("--background"))
        {
            mainWindow.Show();
        }
    }

    private bool AcquireMutex()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (createdNew) return true;

        try
        {
            return _mutex.WaitOne(0, false);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private bool HandleArgs(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--switch" && i + 1 < args.Length)
            {
                var steamId = args[i + 1];
                var state = -1;
                
                for (var j = 0; j < args.Length; j++)
                {
                    if (args[j] == "--state" && j + 1 < args.Length)
                    {
                        int.TryParse(args[j + 1], out state);
                    }
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        if (_steamService != null)
                        {
                            var accounts = await _steamService.GetSteamUsers(_appCts.Token);
                            var account = accounts.FirstOrDefault(x => x.SteamId64 == steamId);

                            if (account != null)
                            {
                                await _steamService.SwitchAccount(account, state, _appCts.Token);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LightSteamAccountSwitcher.Core.Logger.Error($"Error in silent switch: {ex}");
                    }
                    finally
                    {
                        if (ShutdownMode != ShutdownMode.OnExplicitShutdown)
                        {
                            Dispatcher.Invoke(Shutdown);
                        }
                    }
                });

                return true;
            }
        }
        return false;
    }

    private bool SendArgsToPrimaryInstance(string[] args)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut);
            client.Connect(1000);
            
            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0.0";
            var msg = args.Length > 0 ? string.Join(" ", args) : "SHOW";
            
            using var writer = new StreamWriter(client) { AutoFlush = true };
            using var reader = new StreamReader(client);
            
            writer.WriteLine($"VERSION {version} {msg}");
            
            var response = reader.ReadLine();
            if (response == "UPGRADE")
            {
                while (!_appCts.IsCancellationRequested)
                {
                    try
                    {
                        if (_mutex != null && _mutex.WaitOne(500, false))
                        {
                            return true;
                        }
                    }
                    catch (AbandonedMutexException)
                    {
                        return true;
                    }
                }
            }
        }
        catch { }
        return false;
    }

    private void StartPipeServer()
    {
        _ = Task.Run(async () =>
        {
            while (!_appCts.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Message, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(_appCts.Token);
                    using var reader = new StreamReader(server);
                    using var writer = new StreamWriter(server) { AutoFlush = true };
                    
                    var line = await reader.ReadLineAsync();

                    if (!string.IsNullOrEmpty(line))
                    {
                        var parts = line.Split(' ', 3);
                        if (parts[0] == "VERSION" && parts.Length >= 2)
                        {
                            var incomingVersionStr = parts[1];
                            var currentVersionStr = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0.0";
                            
                            if (Version.TryParse(incomingVersionStr, out var incV) && Version.TryParse(currentVersionStr, out var curV))
                            {
                                if (incV > curV)
                                {
                                    await writer.WriteLineAsync("UPGRADE");
                                    Dispatcher.Invoke(ExitCompletely);
                                    continue;
                                }
                            }
                            
                            await writer.WriteLineAsync("OK");
                            line = parts.Length > 2 ? parts[2] : "SHOW";
                        }

                        Dispatcher.Invoke(() =>
                        {
                            if (line == "SHOW")
                            {
                                MainWindow?.Show();
                                MainWindow?.Activate();
                            }
                            else
                            {
                                HandleArgs(line.Split(' '));
                            }
                        });
                    }
                }
                catch (OperationCanceledException) { break; }
                catch { }
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _appCts.Cancel();
        _appCts.Dispose();
        _httpClient?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}