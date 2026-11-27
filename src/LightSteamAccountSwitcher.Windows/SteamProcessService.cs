using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Services;

namespace LightSteamAccountSwitcher.Windows;

public class SteamProcessService : ISteamProcessService
{
    private readonly ISteamRegistryService _registryService;
    private readonly ISettingsService _settingsService;

    public SteamProcessService(ISteamRegistryService registryService, ISettingsService settingsService)
    {
        _registryService = registryService;
        _settingsService = settingsService;
    }

    public bool IsSteamRunning()
    {
        var processes = Process.GetProcessesByName("steam");
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }

    public async Task CloseSteam(CancellationToken cancellationToken)
    {
        var processes = Process.GetProcessesByName("steam");
        if (processes.Length == 0)
        {
            return; // Already closed
        }

        if (_settingsService.Settings.ForceKillSteam)
        {
            foreach (var process in processes)
            {
                try
                {
                    process.Kill();
                    process.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.Error($"Error force killing Steam process: {ex.Message}");
                }
            }

            // Allow a tiny delay for OS to clean up handles before we overwrite VDF files
            await Task.Delay(200, cancellationToken);
            return;
        }

        // Send graceful shutdown command instead of CloseMainWindow (which just minimizes to tray)
        var steamPath = _registryService.GetSteamPath();
        if (!string.IsNullOrEmpty(steamPath))
        {
            var exePath = Path.Combine(steamPath, "steam.exe");
            if (File.Exists(exePath))
            {
                Process.Start(new ProcessStartInfo(exePath, "-shutdown") { UseShellExecute = true });
            }
        }

        // Wait for all steam processes to exit naturally, force kill after 5 seconds if hanging
        var tasks = processes.Select(async process =>
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(5));

                try
                {
                    await process.WaitForExitAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error closing Steam process: {ex.Message}");
            }
            finally
            {
                process.Dispose();
            }
        });

        await Task.WhenAll(tasks);
    }

    [SupportedOSPlatform("windows")]
    public void StartSteam(string args = "")
    {
        var steamPath = _registryService.GetSteamPath();
        if (string.IsNullOrEmpty(steamPath))
        {
            return;
        }

        var exePath = Path.Combine(steamPath, "steam.exe");
        if (File.Exists(exePath))
        {
            Process.Start(new ProcessStartInfo(exePath, args) { UseShellExecute = true });
        }
    }
}
