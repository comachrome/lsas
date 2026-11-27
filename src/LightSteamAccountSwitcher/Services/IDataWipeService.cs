namespace LightSteamAccountSwitcher.Services;

public enum DataWipeOutcome
{
    /// <summary>All application data was deleted.</summary>
    Completed,

    /// <summary>
    /// The app was installed to AppData (background mode). Data was deleted, the executable was
    /// copied back to its original location, and the AppData folder is removed once the app exits.
    /// </summary>
    RestoredToOriginalLocation,

    /// <summary>
    /// The app runs from AppData and its original location is unknown, so the executable
    /// was kept in place to avoid deleting the app itself. All other data was deleted.
    /// </summary>
    ExecutableKept,

    /// <summary>Some files could not be deleted; see the log.</summary>
    Partial
}

public sealed record DataWipeResult(DataWipeOutcome Outcome, string? ExecutablePath = null);

public interface IDataWipeService
{
    /// <summary>
    /// Deletes all application data and removes autostart. Never deletes the running
    /// executable out from under the user: in background mode it is restored to its original location.
    /// </summary>
    DataWipeResult WipeAll();
}
