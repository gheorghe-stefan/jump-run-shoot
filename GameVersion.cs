namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.36";
    public const string BuildTag = "Nature Garden: custom seamlessly looping pastoral OPL2/FM meadow soundtrack (bgm_nature.wav)";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
