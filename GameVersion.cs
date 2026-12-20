namespace JumpRunShoot;

/// <summary>
/// Centralized version information displayed in the frontend and bumped with commits.
/// </summary>
public static class GameVersion
{
    public const string Version = "0.8.2";
    public const string BuildTag = "Gameplay-meaningful themed pickups across all 6 themes: Charge-to-Heal cells, 1-Hit Armor shields, and EMP/Upgrade Shockwave relics";

    public static string DisplayVersion => $"v{Version}";
    public static string FullDisplay => $"v{Version}";
}
