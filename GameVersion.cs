namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.43";
    public const string BuildTag = "Nature theme: 5..8 Butterfly / 1..4 Caterpillar metamorphosis threshold & 2-wide Caterpillar 1-cell stair descent";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
