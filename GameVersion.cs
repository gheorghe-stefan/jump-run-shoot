namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.11.0";
    public const string BuildTag = "Native Bluetooth/USB 8BitDo Arcade Stick support in parallel with keyboard + double-tap Left/Right Sprint";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
