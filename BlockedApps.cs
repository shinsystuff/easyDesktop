namespace easyDesktop;

// Blocked/sensitive apps list. This is intentionally SOURCE-ONLY:
// it is not stored in settings.json and cannot be edited from the app UI.
// To change the list, edit Keywords here and rebuild the app.
public static class BlockedApps
{
    public static readonly string[] Keywords =
    [
        "teams", "steam", "epic", "battlenet", "origin", "uplay", "riot",
        "minecraft", "roblox", "fortnite", "gta", "valorant", "apex", "warzone", "cod", "league", "pinkbike"
    ];

    public static string KeywordsText => string.Join(", ", Keywords);

    // Websites (matched against browser tab titles). These are closed by
    // closing ONLY the matching tab -- the browser itself is never killed.
    // Add domain / URL fragments here, e.g. "youtube.com/shorts".
    public static readonly string[] WebsiteKeywords =
    [
        "watchdocumentaries", "msn", "youtube.com/shorts"
    ];

    public static string WebsiteKeywordsText => string.Join(", ", WebsiteKeywords);
}
