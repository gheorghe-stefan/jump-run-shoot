namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.38";
    public const string BuildTag = "Giant 80%-height 100-HP animated Bosses with dragon fire breath & 360-deg back-shooting + Caterpillar V-arch jump";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
