using System;
using System.Diagnostics;

namespace LightSteamAccountSwitcher.Services;

public class ProcessLauncher : IProcessLauncher
{
    public bool OpenUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return false;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            Core.Logger.Error($"Failed to open URL '{url}': {ex.Message}");
            return false;
        }
    }

    public bool OpenFolder(string folderPath)
    {
        if (string.IsNullOrEmpty(folderPath)) return false;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folderPath}\"") { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            Core.Logger.Error($"Failed to open folder '{folderPath}': {ex.Message}");
            return false;
        }
    }
}
