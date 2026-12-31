namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.12.0";
    public const string BuildTag = "Easier Nature/Polar skies, live Doom-style minimap with wall priority, [O]-activated Nova Nuke, and visible powerup crates";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
