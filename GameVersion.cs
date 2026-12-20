namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.8.0";
    public const string BuildTag = "Duke Mode Procedural Multi-Floor Tech-Fortress Maze Stages with 3-Color Keycards, Shootable Crate Doors & Boss Hangars";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
