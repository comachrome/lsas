namespace LightSteamAccountSwitcher.Core.Models;

public enum AccountSortMode
{
    ActiveFirst,
    NameAscending,
    WarningsFirst
}

public static class AccountSortModeExtensions
{
    public const string ActiveFirstLabel = "Active First";
    public const string NameAscendingLabel = "Name (A-Z)";
    public const string WarningsFirstLabel = "Warnings First";

    public static string ToLabel(this AccountSortMode mode) => mode switch
    {
        AccountSortMode.NameAscending => NameAscendingLabel,
        AccountSortMode.WarningsFirst => WarningsFirstLabel,
        _ => ActiveFirstLabel
    };

    public static AccountSortMode FromLabel(string label) => label switch
    {
        NameAscendingLabel => AccountSortMode.NameAscending,
        WarningsFirstLabel => AccountSortMode.WarningsFirst,
        _ => AccountSortMode.ActiveFirst
    };
}
