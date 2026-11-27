using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.Steam;

public interface ISteamService
{
    Task<List<SteamAccount>> GetSteamUsers(CancellationToken cancellationToken);
    Task EnrichAccountInfo(SteamAccount? account, CancellationToken cancellationToken);
    Task SwitchAccount(SteamAccount? account, SteamPersonaState personaState, CancellationToken cancellationToken);
    Task StartSteamLogin(CancellationToken cancellationToken);
    bool IsSteamRunning();
    /// <summary>
    /// Removes the account from loginusers.vdf. A running Steam is closed first (it rewrites the file on exit,
    /// which would bring the account back) and started again afterwards. Returns true if the account was removed.
    /// </summary>
    Task<bool> ForgetAccount(string steamId, CancellationToken cancellationToken);
    Task ClearCache(CancellationToken cancellationToken);
}
