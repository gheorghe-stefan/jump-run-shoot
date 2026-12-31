namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "1.0.6";
    public const string BuildTag = "Restore full ground/turret monster density in Nature & Polar while gently reducing only flying birds/owls";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
