namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.13.0";
    public const string BuildTag = "Full Duke theme visual, hero animation (shoot, crawl-shoot, descend, dying), and Sound Effects revamp";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
