namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.46";
    public const string BuildTag = "Restore cohesive 2-cell-wide Nature caterpillar sprites across idle, walk, jump, crouch, shoot, and stair climb";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
