using System;
using System.IO;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Windows;

namespace LightSteamAccountSwitcher.Services;

public class DataWipeService : IDataWipeService
{
    private readonly IAppDataService _appDataService;
    private readonly ISettingsService _settingsService;
    private readonly IStartupService _startupService;

    public DataWipeService(IAppDataService appDataService, ISettingsService settingsService, IStartupService startupService)
    {
        _appDataService = appDataService;
        _settingsService = settingsService;
        _startupService = startupService;
    }

    public DataWipeResult WipeAll()
    {
        // Autostart must go first: otherwise a leftover Run entry keeps launching a half-deleted install.
        _startupService.SetStartup(false);

        var appDataPath = _appDataService.GetAppDataPath();

        if (!_startupService.IsInstalledToAppData())
        {
            // Portable mode: the executable lives elsewhere, the whole folder can go.
            return DeleteContents(appDataPath, keepFile: null)
                ? new DataWipeResult(DataWipeOutcome.Completed)
                : new DataWipeResult(DataWipeOutcome.Partial);
        }

        // Background mode: the running exe sits inside the data folder and is locked.
        var currentExePath = Environment.ProcessPath;
        var originalExePath = _settingsService.Settings.OriginalExePath;

        var dataDeleted = DeleteContents(appDataPath, keepFile: currentExePath);

        if (!string.IsNullOrEmpty(originalExePath) &&
            _startupService.RestoreExecutable(originalExePath) &&
            _startupService.StartAppDataCleanup(originalExePath))
        {
            return new DataWipeResult(
                dataDeleted ? DataWipeOutcome.RestoredToOriginalLocation : DataWipeOutcome.Partial,
                originalExePath);
        }

        return new DataWipeResult(
            dataDeleted ? DataWipeOutcome.ExecutableKept : DataWipeOutcome.Partial,
            currentExePath);
    }

    /// <summary>
    /// Deletes everything inside <paramref name="directory"/> except <paramref name="keepFile"/>.
    /// When nothing is kept, the directory itself is removed as well.
    /// </summary>
    private static bool DeleteContents(string directory, string? keepFile)
    {
        if (!Directory.Exists(directory))
        {
            return true;
        }

        var success = true;

        foreach (var subDir in Directory.GetDirectories(directory))
        {
            success &= TryDelete(() => Directory.Delete(subDir, recursive: true), subDir);
        }

        foreach (var file in Directory.GetFiles(directory))
        {
            if (keepFile != null && string.Equals(file, keepFile, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            success &= TryDelete(() => File.Delete(file), file);
        }

        if (keepFile == null && success)
        {
            success &= TryDelete(() => Directory.Delete(directory, recursive: true), directory);
        }

        return success;
    }

    private static bool TryDelete(Action delete, string path)
    {
        try
        {
            delete();
            return true;
        }
        catch (Exception ex)
        {
            Logger.Warn($"Wipe: could not delete {path}: {ex.Message}");
            return false;
        }
    }
}
