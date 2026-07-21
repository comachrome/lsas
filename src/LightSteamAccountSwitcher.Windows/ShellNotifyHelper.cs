using System;
using System.IO;
using System.Runtime.InteropServices;

namespace LightSteamAccountSwitcher.Windows;

public static class ShellNotifyHelper
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, string dwItem1, IntPtr dwItem2);

    private const int SHCNE_DELETE = 0x00000004;
    private const int SHCNE_UPDATEDIR = 0x00001000;
    private const uint SHCNF_PATHW = 0x0005;

    public static void NotifyFileDeleted(string filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath)) return;

            SHChangeNotify(SHCNE_DELETE, SHCNF_PATHW, filePath, IntPtr.Zero);
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW, dir, IntPtr.Zero);
            }
        }
        catch { }
    }
}
