namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.35";
    public const string BuildTag = "Nature Garden: taller 2-cell-high 4-color Butterfly and matching metamorphosis chrysalis sprites";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
