namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "1.0.1";
    public const string BuildTag = "Bind Nova / Screen-Nuke activation to [Z] key (closer to Jump/Shoot)";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
