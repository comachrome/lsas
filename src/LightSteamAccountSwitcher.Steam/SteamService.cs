using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using LightSteamAccountSwitcher.Core;
using LightSteamAccountSwitcher.Core.Models;
using LightSteamAccountSwitcher.Core.Utils;
using LightSteamAccountSwitcher.Windows;
using VdfSerializer;
using VdfSerializer.Linq;

namespace LightSteamAccountSwitcher.Steam;

public class SteamService : ISteamService
{
    private readonly HttpClient _httpClient;
    private readonly IImageCache _imageCache;
    private readonly IVacStatusCache _vacCache;
    private readonly ISteamRegistryService _registryService;
    private readonly ISteamProcessService _processService;

    public SteamService(
        HttpClient httpClient, 
        IImageCache imageCache, 
        IVacStatusCache vacCache,
        ISteamRegistryService registryService,
        ISteamProcessService processService)
    {
        _httpClient = httpClient;
        _imageCache = imageCache;
        _vacCache = vacCache;
        _registryService = registryService;
        _processService = processService;
    }

    private string? GetLoginUsersPath()
    {
        var steamPath = _registryService.GetSteamPath();
        return string.IsNullOrEmpty(steamPath) ? null : Path.Combine(steamPath, "config", "loginusers.vdf");
    }

    public async Task<List<SteamAccount>> GetSteamUsers(CancellationToken cancellationToken)
    {
        var path = GetLoginUsersPath();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return [];
        }

        var accounts = new List<SteamAccount>();
        try
        {
            var vdfText = await File.ReadAllTextAsync(path, cancellationToken);
            var rootNode = VdfConvert.Deserialize(vdfText);

            if (rootNode is not { Key: "users", Value: VObject usersNode })
            {
                return [];
            }

            foreach (var userNode in usersNode)
            {
                var account = await CreateSteamAccountFromVdf(userNode, cancellationToken);
                if (account != null)
                {
                    accounts.Add(account);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Error parsing loginusers.vdf: {ex.Message}");
        }

        return accounts;
    }

    private async Task<SteamAccount?> CreateSteamAccountFromVdf(KeyValuePair<string, VToken> userNode, CancellationToken cancellationToken)
    {
        var steamId64 = userNode.Key;
        if (userNode.Value is not VObject userDetails)
        {
            return null;
        }

        var accountName = userDetails.TryGetValue("AccountName", out var accNameNode) ? accNameNode.Value<string>() : null;
        var personaName = userDetails.TryGetValue("PersonaName", out var persNameNode) ? persNameNode.Value<string>() : null;
        var timestamp = userDetails.TryGetValue("Timestamp", out var tsNode) ? tsNode.Value<string>() : "0";
        var wantsOffline = userDetails.TryGetValue("WantsOfflineMode", out var offNode) ? offNode.Value<string>() : "0";
        var mostRecent = userDetails.TryGetValue("MostRec", out var recNode) ? recNode.Value<string>() : "0";
        var remember = userDetails.TryGetValue("RememberPassword", out var remNode) ? remNode.Value<string>() : "0";

        if (string.IsNullOrEmpty(accountName))
        {
            return null;
        }

        if (!long.TryParse(timestamp, out var ts))
        {
            ts = 0;
        }
        var lastLogin = ts > 0 ? DateTimeOffset.FromUnixTimeSeconds(ts).LocalDateTime : DateTime.MinValue;

        // Cache lookup
        var cachedProfile = await _vacCache.Get(steamId64, cancellationToken);
        var cachedAvatar = _imageCache.GetCachedAvatarPath(steamId64);

        var account = new SteamAccount
        {
            SteamId64 = steamId64,
            AccountName = accountName,
            PersonaName = personaName ?? accountName,
            LastLogin = lastLogin,
            WantsOfflineMode = wantsOffline == "1",
            MostRecent = mostRecent == "1",
            RememberPassword = remember == "1",
            AvatarUrl = cachedAvatar ?? Constants.FallbackAvatarResource
        };

        if (cachedProfile == null)
        {
            return account;
        }

        account.IsVacBanned = cachedProfile.VacBanned;
        account.IsLimited = cachedProfile.IsLimitedAccount;

        return account;
    }

    public async Task EnrichAccountInfo(SteamAccount? account, CancellationToken cancellationToken)
    {
        if (account == null || string.IsNullOrEmpty(account.SteamId64))
        {
            return;
        }

        var vacCacheValid = await _vacCache.IsCacheValid(account.SteamId64, cancellationToken);
        var imageCacheValid = _imageCache.IsCacheValid(account.SteamId64);

        if (vacCacheValid && imageCacheValid)
        {
            account.IsProfileLoaded = true;
            return;
        }

        try
        {
            var xmlUrl = string.Format(Constants.SteamCommunityProfileXmlUrl, account.SteamId64);
            var xmlContent = await _httpClient.GetStringAsync(xmlUrl, cancellationToken);

            var doc = XDocument.Parse(xmlContent);
            var root = doc.Root;
            if (root == null)
            {
                return;
            }

            var avatarFull = root.Element("avatarFull")?.Value;
            var vacBanned = root.Element("vacBanned")?.Value;
            var isLimited = root.Element("isLimitedAccount")?.Value;

            // Update Image Cache if needed
            if (!string.IsNullOrEmpty(avatarFull) && !imageCacheValid)
            {
                var localPath = await _imageCache.DownloadAndCacheAvatar(account.SteamId64, avatarFull, cancellationToken);
                account.AvatarUrl = localPath ?? avatarFull;
            }

            var isVac = vacBanned == "1";
            var isLimit = isLimited == "1";

            // Update VAC Cache (this also sets LastUpdated)
            await _vacCache.Update(account.SteamId64, isVac, isLimit, cancellationToken);

            account.IsVacBanned = isVac;
            account.IsLimited = isLimit;
            account.IsProfileLoaded = true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Network errors and HttpClient timeouts are logged; a caller cancellation propagates.
            Logger.Error($"Error fetching profile for {account.AccountName}: {ex.Message}");
        }
    }

    public async Task SwitchAccount(SteamAccount? account, SteamPersonaState personaState, CancellationToken cancellationToken)
    {
        if (account == null)
        {
            return;
        }

        await _processService.CloseSteam(cancellationToken);
        
        await PatchLoginUsers(account.SteamId64, personaState, cancellationToken);

        if (personaState != SteamPersonaState.Unchanged)
        {
            await SetPersonaState(account.SteamId64, personaState, cancellationToken);
        }

        _registryService.SetAutoLoginUser(account.AccountName);
        _registryService.SetRememberPassword(true);
        _processService.StartSteam();
    }

    public async Task StartSteamLogin(CancellationToken cancellationToken)
    {
        await _processService.CloseSteam(cancellationToken);
        _registryService.SetAutoLoginUser(""); // Clear auto login
        _registryService.SetRememberPassword(false);
        _processService.StartSteam();
    }

    public bool IsSteamRunning() => _processService.IsSteamRunning();

    public async Task<bool> ForgetAccount(string steamId, CancellationToken cancellationToken)
    {
        var path = GetLoginUsersPath();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return false;
        }

        // Steam rewrites loginusers.vdf from memory on exit, so editing it while Steam runs is undone.
        var restartSteam = _processService.IsSteamRunning();
        if (restartSteam)
        {
            await _processService.CloseSteam(cancellationToken);
        }

        var removed = false;
        try
        {
            var vdfText = await File.ReadAllTextAsync(path, cancellationToken);
            var root = VdfConvert.Deserialize(vdfText);

            if (root.Value is VObject usersObj &&
                usersObj.TryGetValue(steamId, out var userNode))
            {
                var accountName = userNode is VObject details && details.TryGetValue("AccountName", out var nameNode)
                    ? nameNode.Value<string>()
                    : null;

                usersObj.Remove(steamId);
                await WriteVdf(path, root, cancellationToken);
                removed = true;

                // Don't leave Steam trying to auto-login into an account it no longer remembers.
                if (!string.IsNullOrEmpty(accountName) &&
                    string.Equals(_registryService.GetAutoLoginUser(), accountName, StringComparison.OrdinalIgnoreCase))
                {
                    _registryService.SetAutoLoginUser("");
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logger.Error($"Error forgetting account: {ex}");
        }
        finally
        {
            if (restartSteam)
            {
                _processService.StartSteam();
            }
        }

        return removed;
    }

    private async Task PatchLoginUsers(string targetSteamId, SteamPersonaState personaState, CancellationToken cancellationToken)
    {
        var path = GetLoginUsersPath();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            var vdfText = await File.ReadAllTextAsync(path, cancellationToken);
            var root = VdfConvert.Deserialize(vdfText);

            if (root.Value is not VObject usersObj)
            {
                return;
            }

            foreach (var userProp in usersObj)
            {
                if (userProp.Value is not VObject userDetails)
                {
                    continue;
                }

                if (userDetails.ContainsKey("MostRec"))
                {
                    userDetails["MostRec"] = new VValue("0");
                }

                if (userProp.Key != targetSteamId)
                {
                    continue;
                }

                userDetails["MostRec"] = new VValue("1");
                userDetails["RememberPassword"] = new VValue("1");

                if (personaState == SteamPersonaState.Unchanged)
                {
                    continue;
                }

                var wantsOffline = personaState == SteamPersonaState.Offline ? "1" : "0";
                userDetails["WantsOfflineMode"] = new VValue(wantsOffline);
                userDetails["SkipOfflineModeWarning"] = new VValue(wantsOffline);
            }

            await WriteVdf(path, root, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.Error($"Error patching vdf: {ex}");
        }
    }

    private async Task SetPersonaState(string steamId64, SteamPersonaState state, CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(steamId64))
            {
                return;
            }

            var id32 = new SteamId(steamId64).Id32;
            var steamPath = _registryService.GetSteamPath();
            if (string.IsNullOrEmpty(steamPath))
            {
                return;
            }

            steamPath = steamPath.Replace('/', Path.DirectorySeparatorChar);
            var localConfigPath = Path.Combine(steamPath, "userdata", id32, "config", "localconfig.vdf");
            if (!File.Exists(localConfigPath))
            {
                return;
            }

            var localConfigText = await File.ReadAllTextAsync(localConfigPath, cancellationToken);
            var root = VdfConvert.Deserialize(localConfigText);

            if (root.Value is not VObject rootObj ||
                !rootObj.ContainsKey("friends") ||
                rootObj["friends"] is not VObject friendsObj)
            {
                return;
            }

            friendsObj["ePersonaState"] = new VValue(((int)state).ToString());
            await WriteVdf(localConfigPath, root, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.Error($"Error setting persona state: {ex}");
        }
    }

    /// <summary>
    /// Writes a Steam-owned VDF file safely: the serialized text is re-parsed and checked
    /// against the source tree before anything touches the disk, the write is atomic,
    /// and the previous version is kept as a <c>.lsas.bak</c> backup next to the file.
    /// </summary>
    private static async Task WriteVdf(string path, VProperty root, CancellationToken cancellationToken)
    {
        var text = VdfConvert.Serialize(root);

        var reparsed = VdfConvert.Deserialize(text);
        if (reparsed.Key != root.Key || CountChildren(reparsed.Value) != CountChildren(root.Value))
        {
            throw new InvalidDataException($"Serialized VDF for '{path}' failed round-trip validation; file left untouched.");
        }

        await SafeFile.WriteAllText(path, text, keepBackup: true, cancellationToken);
    }

    private static int CountChildren(VToken token) => token is VObject obj ? obj.Count : 0;

    public async Task ClearCache(CancellationToken cancellationToken)
    {
        await _imageCache.ClearCache(cancellationToken);
        await _vacCache.ClearCache(cancellationToken);
    }
}