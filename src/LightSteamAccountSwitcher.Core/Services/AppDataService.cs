namespace LightSteamAccountSwitcher.Core.Services;

public class AppDataService : IAppDataService
{
    private string? _appDataPath;

    public string GetAppDataPath()
    {
        if (_appDataPath != null)
        {
            return _appDataPath;
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _appDataPath = Path.Combine(localAppData, Constants.AppDataFolderName);

        if (!Directory.Exists(_appDataPath))
        {
            Directory.CreateDirectory(_appDataPath);
        }

        return _appDataPath;
    }

    public string GetCachePath(string subFolder = "")
    {
        var path = Path.Combine(GetAppDataPath(), Constants.CacheFolderName, subFolder);
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }

        return path;
    }
}