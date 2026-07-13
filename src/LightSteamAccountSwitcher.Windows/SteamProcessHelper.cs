using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using LightSteamAccountSwitcher.Core;

using LightSteamAccountSwitcher.Core.Services;

namespace LightSteamAccountSwitcher.Windows;

public class SteamProcessHelper : ISteamProcessHelper
{
    private readonly ISteamRegistryHelper _registryHelper;
    private readonly ISettingsService _settingsService;

    public SteamProcessHelper(ISteamRegistryHelper registryHelper, ISettingsService settingsService)
    {
        _registryHelper = registryHelper;
        _settingsService = settingsService;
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
        var steamPath = _registryHelper.GetSteamPath();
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
        var steamPath = _registryHelper.GetSteamPath();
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