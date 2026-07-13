using System.Text.Json;
using LightSteamAccountSwitcher.Core.Models;
using LightSteamAccountSwitcher.Core.Utils;

namespace LightSteamAccountSwitcher.Core.Services;

public class SettingsService : ISettingsService
{
    private const int CurrentVersion = 1;
    private readonly IAppDataService _appDataService;
    private readonly string _settingsPath;

    public AppSettings Settings { get; private set; } = new();

    public SettingsService(IAppDataService appDataService)
    {
        _appDataService = appDataService;
        _settingsPath = Path.Combine(_appDataService.GetAppDataPath(), Constants.SettingsFileName);
    }

    public void Load()
    {
        if (!File.Exists(_settingsPath))
        {
            Save();
            return;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            Settings = JsonSerializer.Deserialize(json, AppJsonContext.Default.AppSettings) ?? new AppSettings();

            if (Settings.Version < CurrentVersion)
            {
                Settings.Version = CurrentVersion;
                Save();
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to load settings: {ex.Message}");
            Settings = new AppSettings();
            Save();
        }
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(Settings, AppJsonContext.Default.AppSettings);
            File.WriteAllText(_settingsPath, json);
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to save settings: {ex.Message}");
        }
    }

    public async Task Save(CancellationToken cancellationToken)
    {
        try
        {
            var json = JsonSerializer.Serialize(Settings, AppJsonContext.Default.AppSettings);
            await File.WriteAllTextAsync(_settingsPath, json, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to save settings: {ex.Message}");
        }
    }
}