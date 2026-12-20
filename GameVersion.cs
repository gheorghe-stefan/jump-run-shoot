namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.9.0";
    public const string BuildTag = "All 6 themes upgraded to Procedural Maze Stages with Stage Bosses (new Polar Behemoth Bear & Giant Caterpillar bosses!)";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
