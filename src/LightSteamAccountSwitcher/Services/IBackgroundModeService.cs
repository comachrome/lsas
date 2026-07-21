using System.Threading.Tasks;

namespace LightSteamAccountSwitcher.Services;

public interface IBackgroundModeService
{
    Task<bool> ToggleBackgroundMode(bool enable);
}
