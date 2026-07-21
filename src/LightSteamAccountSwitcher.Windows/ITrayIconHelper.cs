using System;

namespace LightSteamAccountSwitcher.Windows;

public interface ITrayIconHelper : IDisposable
{
    void Initialize(IntPtr windowHandle, string tooltipText);
    void Show();
    void Hide();
    void ShowBalloon(string title, string text);
    event EventHandler? TrayIconClicked;
    event EventHandler? TrayIconRightClicked;
}
