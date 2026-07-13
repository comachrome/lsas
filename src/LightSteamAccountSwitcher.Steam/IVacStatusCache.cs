using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.Steam;

public interface IVacStatusCache
{
    Task Update(string steamId, bool vac, bool limited, CancellationToken cancellationToken);
    Task<SteamProfile?> Get(string steamId64, CancellationToken cancellationToken);
    Task<bool> IsCacheValid(string steamId, CancellationToken cancellationToken);
    Task ClearCache(CancellationToken cancellationToken);
}
