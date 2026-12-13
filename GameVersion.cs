namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.37";
    public const string BuildTag = "Stage Bosses (Robot/Dragon/Whale/Dreadnought), 1-cell zero-G diver/ship, Nature art overhaul & seamless parallax";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
