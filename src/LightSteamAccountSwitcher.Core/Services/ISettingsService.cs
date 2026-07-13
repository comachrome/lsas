using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.Core.Services;

public interface ISettingsService
{
    AppSettings Settings { get; }
    void Load();
    void Save();
    Task Save(CancellationToken cancellationToken);
}
