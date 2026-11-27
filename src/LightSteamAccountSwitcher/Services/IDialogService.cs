namespace LightSteamAccountSwitcher.Services;

public interface IDialogService
{
    void ShowAboutDialog();
    void ShowSettingsDialog();
    /// <summary>Shows a Yes/No warning prompt; returns true when the user picks Yes.</summary>
    bool Confirm(string message, string title);
}
