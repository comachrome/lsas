using System.IO;
using System.Text.Json;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Models;
using LightSteamAccountSwitcher.Core.Services;
using LightSteamAccountSwitcher.Core.Utils;

namespace LightSteamAccountSwitcher.Steam;

public class VacStatusCache : IVacStatusCache
{
    private readonly IAppDataService _appDataService;
    private readonly string _cacheFileName;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private List<SteamProfile> _cache = [];
    private bool _isLoaded;

    public VacStatusCache(IAppDataService appDataService)
    {
        _appDataService = appDataService;
        _cacheFileName = Path.Combine(_appDataService.GetCachePath(), Constants.VacCacheFileName);
    }

    private async Task EnsureLoaded(CancellationToken cancellationToken)
    {
        if (_isLoaded)
        {
            return;
        }

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            if (_isLoaded) return;
            await LoadCache(cancellationToken);
            _isLoaded = true;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task LoadCache(CancellationToken cancellationToken)
    {
        if (!File.Exists(_cacheFileName))
        {
            return;
        }

        try
        {
            var json = await File.ReadAllTextAsync(_cacheFileName, cancellationToken);
            _cache = JsonSerializer.Deserialize(json, AppJsonContext.Default.ListSteamProfile) ?? [];
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to load vac cache: {ex.Message}");
        }
    }

    private async Task Save(IEnumerable<SteamProfile> profiles, CancellationToken cancellationToken)
    {
        try
        {
            var json = JsonSerializer.Serialize(profiles.ToList(), AppJsonContext.Default.ListSteamProfile);
            await File.WriteAllTextAsync(_cacheFileName, json, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to save vac cache: {ex.Message}");
        }
    }

    public async Task Update(string steamId, bool vac, bool limited, CancellationToken cancellationToken)
    {
        await EnsureLoaded(cancellationToken);

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            var existing = _cache.FirstOrDefault(x => x.SteamId64 == steamId);

            if (existing != null)
            {
                existing.VacBanned = vac;
                existing.IsLimitedAccount = limited;
                existing.LastUpdated = DateTime.Now;
            }
            else
            {
                _cache.Add(new SteamProfile
                {
                    SteamId64 = steamId,
                    VacBanned = vac,
                    IsLimitedAccount = limited,
                    LastUpdated = DateTime.Now
                });
            }

            await Save(_cache, cancellationToken);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<SteamProfile?> Get(string steamId64, CancellationToken cancellationToken)
    {
        await EnsureLoaded(cancellationToken);
        
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            return _cache.FirstOrDefault(x => x.SteamId64 == steamId64);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<bool> IsCacheValid(string steamId, CancellationToken cancellationToken)
    {
        await EnsureLoaded(cancellationToken);
        
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            var profile = _cache.FirstOrDefault(x => x.SteamId64 == steamId);
            return profile != null && DateTime.Now - profile.LastUpdated < TimeSpan.FromDays(1);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task ClearCache(CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(_cacheFileName))
            {
                File.Delete(_cacheFileName);
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Error deleting vac cache file: {ex.Message}");
        }
        finally
        {
            _cache.Clear();
            _isLoaded = true;
            _semaphore.Release();
        }
    }
}