namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.45";
    public const string BuildTag = "Nature Butterfly 1-cell tunnel squeeze with tucked wings & safe metamorphosis alignment";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
