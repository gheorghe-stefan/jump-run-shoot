namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.9.10";
    public const string BuildTag = "High-contrast Duke bronze/amber walls, yellow/brown ladder, and clean dark-blue night parallax backdrop";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
