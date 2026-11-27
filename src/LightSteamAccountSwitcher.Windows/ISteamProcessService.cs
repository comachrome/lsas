using System.Threading;
using System.Threading.Tasks;

namespace LightSteamAccountSwitcher.Windows;

public interface ISteamProcessService
{
    bool IsSteamRunning();
    Task CloseSteam(CancellationToken cancellationToken);
    void StartSteam(string args = "");
}
