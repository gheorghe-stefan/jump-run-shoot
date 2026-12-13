namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.33";
    public const string BuildTag = "New Nature Garden theme: 1x2 Caterpillar shooting leaves, full-health 4-color flying Butterfly with metamorphosis animation, garden bugs, bird, and melee Stag Beetle";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
