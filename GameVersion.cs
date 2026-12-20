namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.9.1";
    public const string BuildTag = "+50% Boss HP (150 base, +40/stage), more shooter monsters per Maze room, and aggressive aimed enemy fire";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
