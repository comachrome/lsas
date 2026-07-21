namespace LightSteamAccountSwitcher.Core.Models;

public class AppSettings
{
    public int Version { get; set; } = -1;

    public bool AutoClose { get; set; }

    public bool ForceKillSteam { get; set; }

    public bool BackgroundMode { get; set; }

    public string OriginalExePath { get; set; } = string.Empty;

    public bool HasShownTrayNotification { get; set; }
}