namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.34";
    public const string BuildTag = "Nature polish: 2-wide caterpillar bridges 1-cell box gaps, Λ-arch jump pose, tidier caterpillar size & smoother garden art";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
