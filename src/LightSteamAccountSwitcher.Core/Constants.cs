namespace LightSteamAccountSwitcher.Core;

public static class Constants
{
    public const string AppDataFolderName = "LightSteamAccountSwitcher";
    public const string CacheFolderName = "Cache";
    public const string AvatarsFolderName = "Avatars";
    public const string VacCacheFileName = "vac_cache.json";
    public const string SettingsFileName = "settings.json";
    public const string LogFileName = "app.log";

    public const string GitHubRepoOwner = "comachrome";
    public const string GitHubRepoName = "lsas";
    public const string GitHubApiLatestReleaseUrl = "https://api.github.com/repos/{0}/{1}/releases/latest";

    public const string SteamRegistryPath = @"Software\Valve\Steam";
    public const string SteamCommunityProfileXmlUrl = "https://steamcommunity.com/profiles/{0}?xml=1";
    // Built-in fallback avatar from Resources
    public const string FallbackAvatarResource = "pack://application:,,,/Assets/fallback_avatar.jpg";
}
