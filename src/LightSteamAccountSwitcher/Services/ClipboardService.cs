using System.Windows;

namespace LightSteamAccountSwitcher.Services;

public class ClipboardService : IClipboardService
{
    public void SetText(string text)
    {
        if (text != null)
        {
            Clipboard.SetText(text);
        }
    }
}
