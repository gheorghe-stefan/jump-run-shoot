namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "2.0.0";
    public const string BuildTag = "Space Invaders 2.0 Major Stryker Revamp: multi-size pure flying enemy fleet, 3 rugged meteor sizes, deep-space parallax & Mothership Flagship";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
