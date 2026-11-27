using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Http;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Models;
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
    private bool _ownsMutex;

    // Per-session mutex and per-user pipe: other Windows users on the same machine run their own instance.
    private const string MutexName = "Local\\LightSteamAccountSwitcher_Mutex";
    private static readonly string PipeName =
        "LightSteamAccountSwitcher_" + (WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName);

    // Names used by v2.0.1 and older; only used to hand over from a still-running old instance.
    private const string LegacyMutexName = "Global\\LightSteamAccountSwitcher_Mutex";
    private const string LegacyPipeName = "LightSteamAccountSwitcher_Pipe";

    private static string CurrentVersion =>
        System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0.0";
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
        base.OnStartup(e);

        SessionEnding += (s, ev) => IsShuttingDown = true;

        // Helper mode spawned by "Wipe Data": no UI, no mutex, no services (Logger would recreate the folder).
        if (e.Args.Length >= 2 && e.Args[0] == StartupService.CleanupArgument)
        {
            RunAppDataCleanup(e.Args[1]);
            return;
        }

        HandleOldVersionCleanup(e.Args);

        if (!AcquireMutex())
        {
            if (!SendArgsToPrimaryInstance(e.Args))
            {
                Shutdown();
            }
            return;
        }

        RetireLegacyInstance();

        var switchRequest = SwitchRequest.Parse(e.Args);

        IStartupService startupService = new StartupService();
        var viewModel = CreateMainWindowViewModel(startupService);

        if (SettingsService.Settings.BackgroundMode)
        {
            if (!startupService.IsInstalledToAppData())
            {
                if (startupService.InstallAndRestart())
                {
                    Shutdown();
                    return;
                }
            }

            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            startupService.SetStartup(true);
        }

        if (switchRequest != null && ShutdownMode != ShutdownMode.OnExplicitShutdown)
        {
            // One-shot switch from a desktop shortcut: never create or show the main window.
            _ = ExecuteSilentAccountSwitch(switchRequest);
            return;
        }

        StartPipeServer();

        var mainWindow = new MainWindow { DataContext = viewModel };
        // A shortcut switch in background mode keeps the app in the tray instead of flashing the window.
        var isBackground = e.Args.Contains("--background") || switchRequest != null;

        PrewarmAndDisplayMainWindow(mainWindow, viewModel, isBackground);

        if (switchRequest != null)
        {
            _ = ExecuteSilentAccountSwitch(switchRequest);
        }
    }

    private static void HandleOldVersionCleanup(string[] args)
    {
        if (args.Length < 2 || args[0] != "--delete-old") return;

        var oldPath = args[1];
        _ = Task.Run(() =>
        {
            for (int i = 0; i < 50; i++)
            {
                try
                {
                    if (File.Exists(oldPath))
                    {
                        File.Delete(oldPath);
                        ShellNotifyHelper.NotifyFileDeleted(oldPath);
                    }
                    return;
                }
                catch
                {
                    Thread.Sleep(100);
                }
            }

            if (File.Exists(oldPath))
            {
                StartupService.ScheduleDeleteOnReboot(oldPath);
            }
        });
    }

    /// <summary>
    /// Waits for the wiped (AppData-installed) instance to exit, then removes its AppData folder.
    /// The folder path is computed here rather than taken from the command line, so this mode
    /// can never be pointed at an arbitrary directory.
    /// </summary>
    private void RunAppDataCleanup(string parentPidArg)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _ = Task.Run(() =>
        {
            try
            {
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var appDataPath = Path.Combine(localAppData, Constants.AppDataFolderName);

                // Never delete the folder this helper itself runs from.
                var selfDir = Path.GetDirectoryName(Environment.ProcessPath) ?? string.Empty;
                if (string.Equals(Path.GetFullPath(selfDir).TrimEnd('\\'), Path.GetFullPath(appDataPath).TrimEnd('\\'),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (int.TryParse(parentPidArg, out var parentPid))
                {
                    try
                    {
                        using var parent = System.Diagnostics.Process.GetProcessById(parentPid);
                        parent.WaitForExit(TimeSpan.FromSeconds(30));
                    }
                    catch (ArgumentException)
                    {
                        // Parent already exited
                    }
                }

                for (var attempt = 0; attempt < 50 && Directory.Exists(appDataPath); attempt++)
                {
                    try
                    {
                        Directory.Delete(appDataPath, recursive: true);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Thread.Sleep(200);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"AppData cleanup failed: {ex}");
            }
            finally
            {
                Dispatcher.Invoke(Shutdown);
            }
        });
    }

    private MainWindowViewModel CreateMainWindowViewModel(IStartupService startupService)
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "LightSteamAccountSwitcher");

        IAppDataService appDataService = new AppDataService();
        ISettingsService settingsService = new SettingsService(appDataService);
        settingsService.Load();
        SettingsService = settingsService;

        ISteamRegistryService registryService = new SteamRegistryService();
        ISteamProcessService processService = new SteamProcessService(registryService, settingsService);
        IIconService iconService = new IconService();
        IShortcutService shortcutService = new ShortcutService();

        IImageCache imageCache = new ImageCache(_httpClient, appDataService);
        IVacStatusCache vacCache = new VacStatusCache(appDataService);

        _steamService = new SteamService(_httpClient, imageCache, vacCache, registryService, processService);
        IUpdateService updateService = new UpdateService(_httpClient);

        IClipboardService clipboardService = new ClipboardService();
        IProcessLauncher processLauncher = new ProcessLauncher();
        IAccountShortcutService accountShortcutService = new AccountShortcutService(settingsService, appDataService, imageCache, iconService, shortcutService, startupService);
        IBackgroundModeService backgroundModeService = new BackgroundModeService(settingsService, startupService);
        IDataWipeService dataWipeService = new DataWipeService(appDataService, settingsService, startupService);

        IDialogService dialogService = new DialogService(
            () => new AboutViewModel(processLauncher),
            () => new SettingsViewModel(_steamService, settingsService, backgroundModeService, dataWipeService)
        );

        return new MainWindowViewModel(
            _steamService,
            dialogService,
            updateService,
            registryService,
            settingsService,
            clipboardService,
            processLauncher,
            accountShortcutService
        );
    }

    private void PrewarmAndDisplayMainWindow(MainWindow mainWindow, MainWindowViewModel viewModel, bool isBackground)
    {
        // Pre-measure and warm up WPF Visual Tree layout in background
        mainWindow.Measure(new Size(850, 540));
        mainWindow.Arrange(new Rect(0, 0, 850, 540));
        mainWindow.UpdateLayout();

        // Ensure Tray Icon is initialized even when launched with --background flag
        mainWindow.UpdateTrayIconState();

        // Pre-load account data in RAM so window opening is instant
        _ = viewModel.LoadAccounts(_appCts.Token);

        if (isBackground)
        {
            // Pre-create DWM DirectX composition surface offscreen once during background boot
            mainWindow.Opacity = 0;
            mainWindow.Show();
            mainWindow.Hide();
            mainWindow.Opacity = 1;
        }
        else
        {
            mainWindow.Show();
        }
    }

    private bool AcquireMutex()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (createdNew)
        {
            _ownsMutex = true;
            return true;
        }

        try
        {
            _ownsMutex = _mutex.WaitOne(0, false);
        }
        catch (AbandonedMutexException)
        {
            _ownsMutex = true;
        }

        return _ownsMutex;
    }

    /// <summary>
    /// v2.0.1 and older used a machine-wide mutex/pipe that this version no longer sees.
    /// If such an instance is running, ask it to exit via its own upgrade handshake and wait briefly,
    /// so the old and new versions never run side by side.
    /// </summary>
    private static void RetireLegacyInstance()
    {
        Mutex? legacyMutex = null;
        try
        {
            if (!Mutex.TryOpenExisting(LegacyMutexName, out legacyMutex))
            {
                return;
            }

            using (var client = new NamedPipeClientStream(".", LegacyPipeName, PipeDirection.InOut))
            {
                client.Connect(1000);
                // leaveOpen: the pipe is owned by "client"; otherwise disposing the reader closes it under the writer
                using var writer = new StreamWriter(client, leaveOpen: true) { AutoFlush = true };
                using var reader = new StreamReader(client, leaveOpen: true);

                writer.WriteLine($"VERSION {CurrentVersion} SHOW");
                if (reader.ReadLine() != "UPGRADE")
                {
                    Logger.Warn("A legacy instance with the same or newer version is running; it was not closed.");
                    return;
                }
            }

            try
            {
                if (legacyMutex.WaitOne(TimeSpan.FromSeconds(5)))
                {
                    legacyMutex.ReleaseMutex();
                }
            }
            catch (AbandonedMutexException)
            {
                legacyMutex.ReleaseMutex();
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException
                                       or ObjectDisposedException or WaitHandleCannotBeOpenedException)
        {
            // Not reachable (e.g. it belongs to another Windows user): nothing to hand over.
            Logger.Warn($"Legacy instance hand-over skipped: {ex.Message}");
        }
        finally
        {
            legacyMutex?.Dispose();
        }
    }

    private void HandleArgs(string[] args)
    {
        var request = SwitchRequest.Parse(args);
        if (request != null)
        {
            _ = ExecuteSilentAccountSwitch(request);
        }
    }

    private async Task ExecuteSilentAccountSwitch(SwitchRequest request)
    {
        var (steamId, state) = request;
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
            Logger.Error($"Error in silent switch: {ex}");
        }
        finally
        {
            if (ShutdownMode != ShutdownMode.OnExplicitShutdown)
            {
                Dispatcher.Invoke(Shutdown);
            }
        }
    }

    private bool SendArgsToPrimaryInstance(string[] args)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            client.Connect(1000);

            var version = CurrentVersion;
            var msg = args.Length > 0 ? string.Join(" ", args) : "SHOW";

            // leaveOpen: the pipe is owned by "client"; otherwise disposing the reader closes it under the writer
            using var writer = new StreamWriter(client, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, leaveOpen: true);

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
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SendArgsToPrimaryInstance exception: {ex.Message}");
        }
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
                    using var server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Message,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(_appCts.Token);
                    using var reader = new StreamReader(server);
                    using var writer = new StreamWriter(server) { AutoFlush = true };

                    var line = await reader.ReadLineAsync();
                    if (string.IsNullOrEmpty(line)) continue;

                    line = await ProcessIncomingPipeMessage(line, writer);
                    if (string.IsNullOrEmpty(line)) continue;

                    Dispatcher.Invoke(() => DispatchPipeCommand(line));
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"NamedPipe server exception: {ex.Message}");
                }
            }
        });
    }

    private async Task<string> ProcessIncomingPipeMessage(string rawLine, StreamWriter writer)
    {
        var parts = rawLine.Split(' ', 3);
        if (parts[0] != "VERSION" || parts.Length < 2) return rawLine;

        var incomingVersionStr = parts[1];
        var currentVersionStr = CurrentVersion;

        if (Version.TryParse(incomingVersionStr, out var incV) &&
            Version.TryParse(currentVersionStr, out var curV) &&
            incV > curV)
        {
            await writer.WriteLineAsync("UPGRADE");
            Dispatcher.Invoke(ExitCompletely);
            return string.Empty;
        }

        await writer.WriteLineAsync("OK");
        return parts.Length > 2 ? parts[2] : "SHOW";
    }

    private void DispatchPipeCommand(string command)
    {
        if (command == "SHOW")
        {
            if (MainWindow is MainWindow mainWin)
            {
                mainWin.RestoreWindow();
            }
            else
            {
                MainWindow?.Show();
                MainWindow?.Activate();
            }
        }
        else
        {
            HandleArgs(command.Split(' '));
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _appCts.Cancel();
        _appCts.Dispose();
        _httpClient?.Dispose();
        if (_ownsMutex)
        {
            _mutex?.ReleaseMutex();
        }

        _mutex?.Dispose();
        base.OnExit(e);
    }

    /// <summary>A <c>--switch &lt;steamId64&gt; [--state &lt;n&gt;]</c> request from a shortcut or a second instance.</summary>
    private sealed record SwitchRequest(string SteamId, SteamPersonaState State)
    {
        public static SwitchRequest? Parse(string[] args)
        {
            var switchIndex = Array.IndexOf(args, "--switch");
            if (switchIndex == -1 || switchIndex + 1 >= args.Length)
            {
                return null;
            }

            // Missing, non-numeric or unknown state keeps the current persona state.
            var state = SteamPersonaState.Unchanged;
            var stateIndex = Array.IndexOf(args, "--state");
            if (stateIndex != -1 && stateIndex + 1 < args.Length &&
                int.TryParse(args[stateIndex + 1], out var raw) &&
                Enum.IsDefined(typeof(SteamPersonaState), raw))
            {
                state = (SteamPersonaState)raw;
            }

            return new SwitchRequest(args[switchIndex + 1], state);
        }
    }
}
