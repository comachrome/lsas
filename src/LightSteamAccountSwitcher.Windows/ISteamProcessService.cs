using System.Threading;
using System.Threading.Tasks;

namespace LightSteamAccountSwitcher.Windows;

public interface ISteamProcessService
{
    Task CloseSteam(CancellationToken cancellationToken);
    void StartSteam(string args = "");
}
