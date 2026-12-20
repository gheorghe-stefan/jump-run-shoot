namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.8.1";
    public const string BuildTag = "Tighter 15x7 Duke Maze rooms (56-80 rooms/stage) packed with more platforms, monsters, and goodies";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
