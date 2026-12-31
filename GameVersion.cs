namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "1.0.5";
    public const string BuildTag = "Poll all connected gamepad slots (fixes 2.4GHz USB dongle in slot 1+) & auto-focus canvas on tap";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
