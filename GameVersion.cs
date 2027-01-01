namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "1.1.0";
    public const string BuildTag = "Space Invaders Major Stryker Horizontal Arcade Shmup: 4-way flight, meteors, 5 enemy ship types, 4-tier composable weapons & stage boss";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
