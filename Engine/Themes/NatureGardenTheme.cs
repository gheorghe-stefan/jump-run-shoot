using System;

namespace JumpRunShoot.Engine.Themes;

/// <summary>
/// Nature Garden theme: sunny meadow with flowers and hanging leaves, 1-cell-high x 2-cells-long
/// inchworm Caterpillar that shoots leaves and climbs vine ladders, dynamically metamorphosing
/// into a vibrant 4-color flying Butterfly (green, red, blue, orange) whenever at full health
/// (and back into gravity Caterpillar when damaged), battling garden bugs, a small flying bird,
/// a ceiling spider, and a tall melee-charging Stag Beetle with snapping claws.
/// </summary>
public sealed class NatureGardenTheme : SpriteThemeBase
{
    public const string ThemeIdentifier = "nature";
    public override string BgmTrack => "audio/bgm_nature.wav";
    public override bool UsesMazeStages => false;

    private static readonly Lazy<ThemeAssetPack> _assets = new(LoadAssets);
    public override ThemeAssetPack Assets => _assets.Value;

    private static ThemeAssetPack LoadAssets() =>
        EgaPngCodec.LoadThemePack(
            ThemeIdentifier,
            "Nature Garden",
            zeroGravity: false,
            fullHealthFlightMetamorphosis: true,
            heavyGuardMeleeOnly: true,
            lowProfileGroundPlayer: true,
            playerOffsetX: -9);
}
