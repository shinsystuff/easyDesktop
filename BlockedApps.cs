namespace easyDesktop;

// Blocked/sensitive apps list. This is intentionally SOURCE-ONLY:
// it is not stored in settings.json and cannot be edited from the app UI.
// To change the list, edit Keywords here and rebuild the app.
public static class BlockedApps
{
    public static readonly string[] Keywords =
    [
        "teams", "watchdocumentaries", "steam", "epic", "battlenet", "origin", "uplay", "riot",
        "minecraft", "roblox", "fortnite", "gta", "valorant", "apex", "warzone", "cod", "league", "pinkbike", "msn"
    ];

    public static string KeywordsText => string.Join(", ", Keywords);
}
