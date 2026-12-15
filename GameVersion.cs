namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.42";
    public const string BuildTag = "Unified controls, Cheat Guide popup, S/M audio hotkeys, sky bulkheads & vertical-tracking drones, full art & animation overhaul";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
