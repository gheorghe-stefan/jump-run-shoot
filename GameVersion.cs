namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "1.0.0";
    public const string BuildTag = "v1.0.0 Milestone: Full visual, animation, and SFX revamp across Duke, Forest, Space & Underwater";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
