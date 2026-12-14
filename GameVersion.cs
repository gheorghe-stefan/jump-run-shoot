namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.7.40";
    public const string BuildTag = "Screen-sized bosses with arena Y-framing & exact weapon/mouth muzzles, 2x Piercing damage, and Ground-Smart 3-Way Spread powerup";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
