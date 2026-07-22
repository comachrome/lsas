using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.Steam;

public interface ISteamService
{
    Task<List<SteamAccount>> GetSteamUsers(CancellationToken cancellationToken);
    Task EnrichAccountInfo(SteamAccount? account, CancellationToken cancellationToken);
    Task SwitchAccount(SteamAccount? account, SteamPersonaState personaState, CancellationToken cancellationToken);
    Task StartSteamLogin(CancellationToken cancellationToken);
    Task ForgetAccount(string steamId, CancellationToken cancellationToken);
    Task ClearCache(CancellationToken cancellationToken);
}
