namespace Schemventory.App;

internal static class Constants
{
    // Publisher
    internal const string Publisher = "PIN0L33KZ GbR";
    internal const string PublisherUrl = "https://www.pinoleekz.de";
    internal const string PublisherContactUrl = "https://pinoleekz.de/contact";
    internal static string Copyright => $"© {Publisher}, {DateTime.Now.Year}";

    // Application
    internal const string AppName = "Schemventory";
    internal const string AppUrl = "https://www.pinoleekz.de/schemventory";
    internal const string AppStoreProductId = "9N9B0K19G3S7";
    internal const string AppStoreUrl = "https://www.microsoft.com/store/productId/" + AppStoreProductId + "?ocid=pdpshare";
    internal const string AppStoreReviewUrl = "ms-windows-store://pdp/?productid=" + AppStoreProductId;

    // Directories
    internal static readonly string AppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Publisher, AppName);
    internal static readonly string AppCacheDir = Path.Combine(AppDir, "cache");
    internal static readonly string AppLogDir = Path.Combine(AppDir, "logs");
    internal static readonly string AppDatabasePath = Path.Combine(AppDir, "Schemventory.db");

    // Logging
    internal const string LogFilePattern = "log-.txt";
    internal const int MaxLogFiles = 10;
    internal const int LogFlushIntervalSeconds = 2;

    // Discord Rich Presence
    internal const bool DiscordEnabled = true;
    internal const string DiscordApplicationId = "1576500382497251378";
    internal const string DiscordRecentProjectsDetails = "🔍 Browsing...";
    internal const string DiscordProjectDetailsPrefix = "📦 ";
    internal const string DiscordDefaultState = "© " + Publisher;
    internal const string DiscordLargeImageKey = "app_icon_512px";
    internal const string DiscordWebsiteButtonLabel = "Project Website";
    internal const string DiscordStoreButtonLabel = "Microsoft Store";
}