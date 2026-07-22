using System.Net.Http.Headers;
using System.Text.Json;
using LightSteamAccountSwitcher.Core.Models;

namespace LightSteamAccountSwitcher.Core.Services;

public class UpdateService : IUpdateService
{
    private readonly HttpClient _httpClient;

    public UpdateService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<UpdateInfo> CheckForUpdate(string currentVersion, CancellationToken cancellationToken)
    {
        try
        {
            var apiUrl = string.Format(Constants.GitHubApiLatestReleaseUrl, Constants.GitHubRepoOwner, Constants.GitHubRepoName);

            using var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("LightSteamAccountSwitcher", currentVersion));

            var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateInfo { IsAvailable = false };
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var release = JsonSerializer.Deserialize<GitHubRelease>(json);

            if (release == null || string.IsNullOrEmpty(release.TagName))
            {
                return new UpdateInfo { IsAvailable = false };
            }

            var latestTag = release.TagName.TrimStart('v');
            var currentTag = currentVersion.TrimStart('v');

            if (Version.TryParse(latestTag, out var latest) &&
                Version.TryParse(currentTag, out var current) &&
                latest > current)
            {
                return new UpdateInfo
                {
                    IsAvailable = true,
                    ReleaseUrl = $"https://github.com/{Constants.GitHubRepoOwner}/{Constants.GitHubRepoName}/releases/latest"
                };
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to check for updates: {ex.Message}");
        }

        return new UpdateInfo { IsAvailable = false };
    }
}