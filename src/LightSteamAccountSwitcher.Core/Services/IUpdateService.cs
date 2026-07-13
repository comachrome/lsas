using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.Core.Services;

public interface IUpdateService
{
    Task<UpdateInfo> CheckForUpdate(string currentVersion, CancellationToken cancellationToken);
}
