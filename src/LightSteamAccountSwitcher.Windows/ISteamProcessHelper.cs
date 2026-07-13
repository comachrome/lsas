namespace LightSteamAccountSwitcher.Windows;

public interface ISteamProcessHelper
{
    Task CloseSteam(CancellationToken cancellationToken);
    void StartSteam(string args = "");
}
