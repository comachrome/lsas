using System.IO;
using System.Net.Http;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Services;

namespace LightSteamAccountSwitcher.Steam;

public class ImageCache : IImageCache
{
    private readonly HttpClient _httpClient;
    private readonly IAppDataService _appDataService;

    public ImageCache(HttpClient httpClient, IAppDataService appDataService)
    {
        _httpClient = httpClient;
        _appDataService = appDataService;
    }

    public string? GetCachedAvatarPath(string steamId)
    {
        var cacheDir = _appDataService.GetCachePath(Constants.AvatarsFolderName);
        var path = Path.Combine(cacheDir, $"{steamId}.jpg");
        if (File.Exists(path))
        {
            return path;
        }

        return null;
    }

    public string? GetCachedIconPath(string steamId)
    {
        var cacheDir = _appDataService.GetCachePath(Constants.AvatarsFolderName);
        var path = Path.Combine(cacheDir, $"{steamId}.ico");

        return File.Exists(path) ? path : null;
    }

    public bool IsCacheValid(string steamId)
    {
        var path = GetCachedAvatarPath(steamId);
        if (path == null)
        {
            return false;
        }

        try
        {
            var info = new FileInfo(path);
            return DateTime.Now - info.LastWriteTime < TimeSpan.FromDays(1);
        }
        catch
        {
            return false;
        }
    }

    public async Task<string?> DownloadAndCacheAvatar(string steamId, string url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        var cacheDir = _appDataService.GetCachePath(Constants.AvatarsFolderName);
        var path = Path.Combine(cacheDir, $"{steamId}.jpg");

        try
        {
            var bytes = await _httpClient.GetByteArrayAsync(url, cancellationToken);
            await File.WriteAllBytesAsync(path, bytes, cancellationToken);

            return path;
        }
        catch (IOException)
        {
            return File.Exists(path) ? path : null;
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to download avatar for {steamId}: {ex.Message}");
            return null;
        }
    }

    public Task ClearCache(CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            var cacheDir = _appDataService.GetCachePath(Constants.AvatarsFolderName);
            if (!Directory.Exists(cacheDir))
            {
                return;
            }

            foreach (var file in Directory.GetFiles(cacheDir))
            {
                try
                {
                    File.Delete(file);
                }
                catch (IOException)
                {
                    // Ignore locked files (currently displayed in UI)
                }
                catch (Exception ex)
                {
                    Logger.Error($"Error clearing image cache file {file}: {ex.Message}");
                }
            }
        });
    }
}