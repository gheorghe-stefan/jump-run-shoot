namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.10.0";
    public const string BuildTag = "Non-diagonal monsters (-20% density), classic endless Polar/Nature, TAB Mini-Map & per-theme Stage Checkpoints with Reset";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
