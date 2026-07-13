namespace LightSteamAccountSwitcher.Steam;

public interface IImageCache
{
    string? GetCachedAvatarPath(string steamId);
    string? GetCachedIconPath(string steamId);
    bool IsCacheValid(string steamId);
    Task<string?> DownloadAndCacheAvatar(string steamId, string url, CancellationToken cancellationToken);
    Task ClearCache(CancellationToken cancellationToken);
}
