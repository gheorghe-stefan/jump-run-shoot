using System;
using JumpRunShoot.Engine.Core;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.Themes;
using JumpRunShoot.Engine.World;
using Xunit;

namespace JumpRunShoot.Tests;

public class NatureGardenThemeTests
{
    [Fact]
    public void NatureGardenTheme_IsRegisteredAtIndex5_WithFullAssetPackAndSlug()
    {
        Assert.Equal(6, ThemeRegistry.AllThemes.Length);
        Assert.IsType<NatureGardenTheme>(ThemeRegistry.AllThemes[5]);
        Assert.Equal("nature", ThemeRegistry.GetSlug(5));

        Assert.True(ThemeRegistry.TryResolveThemeIndex("nature", out int idx));
        Assert.Equal(5, idx);

        var theme = ThemeRegistry.AllThemes[5];
        Assert.False(theme.ZeroGravity);
        Assert.True(theme.FullHealthFlightMetamorphosis);
        Assert.True(theme.HeavyGuardMeleeOnly);
        Assert.True(theme.LowProfileGroundPlayer);

        var assets = theme.Assets;
        Assert.Equal(32, assets.PlayerIdle.Width);
        Assert.Equal(24, assets.PlayerIdle.Height);
        Assert.Equal(4, assets.PlayerWalk.Length);
        Assert.Equal(2, assets.PlayerClimb.Length);
        Assert.NotNull(assets.PlayerShoot);
        Assert.NotNull(assets.PlayerCrouch);
        Assert.Equal(3, assets.PlayerCrouch!.Length);
        Assert.NotNull(assets.PlayerButterfly);
        Assert.Equal(4, assets.PlayerButterfly!.Length);
        Assert.NotNull(assets.PlayerMetamorphosis);
        Assert.Equal(2, assets.PlayerMetamorphosis!.Length);
        Assert.NotNull(assets.CeilingProjectile);
        Assert.NotNull(assets.PiercingPlasmaBadge);
    }

    [Fact]
    public void NatureGarden_FullHealthIsFlyingButterfly_DamagedMetamorphosesIntoGravityCaterpillar_AndHealingBackRestoresButterfly()
    {
        var engine = new GameEngine("NATURE_MORPH_TEST");
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;

        // Switching to Nature at full health starts directly as a flying Butterfly (gravity OFF)
        engine.SetTheme(5);
        Assert.Equal(PlayerEntity.MaxHealth, engine.Player.Health);
        Assert.True(engine.Player.IsButterflyForm, "Nature theme at full health must start in Butterfly form");
        Assert.True(engine.Player.IsFlying, "Butterfly form at full health must have flight enabled (gravity OFF)");
        Assert.False(engine.Player.IsLowProfile);

        // Butterfly can shoot leaves while flying!
        engine.Player.PendingShoot = true;
        engine.Update(0.016f);
        bool hasLeafShot = false;
        for (int i = 0; i < engine.Projectiles.Length; i++)
        {
            if (engine.Projectiles[i].IsActive && engine.Projectiles[i].FromPlayer)
            {
                hasLeafShot = true;
                break;
            }
        }
        Assert.True(hasLeafShot, "Flying Butterfly must be able to shoot leaf projectiles");

        // Taking 1 damage (MaxHealth -> MaxHealth - 1) triggers Butterfly -> Caterpillar metamorphosis & turns gravity ON!
        engine.Player.TakeDamage(1);
        Assert.Equal(PlayerEntity.MaxHealth - 1, engine.Player.Health);
        engine.Update(0.016f);

        Assert.False(engine.Player.IsButterflyForm, "Damaged player in Nature theme must revert to Caterpillar form");
        Assert.False(engine.Player.IsFlying, "Caterpillar form must turn gravity ON (flight OFF)");
        Assert.True(engine.Player.IsLowProfile, "Caterpillar form must use 1-cell-high low-profile hitbox");
        Assert.Equal(PlayerEntity.LowProfileBoxHeight, engine.Player.BoundingBox.Height);
        Assert.True(engine.Player.MetamorphosisTimer > 0.0f, "Transition from Butterfly to Caterpillar must trigger metamorphosis animation");
        Assert.False(engine.Player.MetamorphosisToButterfly);

        // Wait for metamorphosis animation to finish
        for (int f = 0; f < 50; f++) engine.Update(0.016f);
        Assert.Equal(0.0f, engine.Player.MetamorphosisTimer);

        // Collect a MedKit resting at floor level (platformTop - 14 = Position.Y + 10) to heal from (MaxHealth - 1) -> MaxHealth
        engine.Pickups[0].Spawn(PickupType.MedKit, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 10));
        engine.Update(0.016f);

        Assert.Equal(PlayerEntity.MaxHealth, engine.Player.Health);
        Assert.True(engine.Player.IsButterflyForm, "Healing back to full health must transform Caterpillar into Butterfly");
        Assert.True(engine.Player.IsFlying, "Emerging Butterfly must disable gravity and start flying");
        Assert.True(engine.Player.MetamorphosisTimer > 0.0f, "Emerging into Butterfly must play metamorphosis animation");
        Assert.True(engine.Player.MetamorphosisToButterfly);
    }

    [Fact]
    public void NatureGarden_StagBeetle_NeverShoots_AndChargesAggressivelyTowardPlayerWithClaws()
    {
        var engine = new GameEngine("STAG_BEETLE_MELEE");
        engine.SetTheme(5);
        int ts = PhysicsConstants.TileSize;

        // Clear flat arena at row 24 across cols 2..16
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;
        for (int i = 0; i < engine.Projectiles.Length; i++) engine.Projectiles[i].IsActive = false;
        for (int c = 2; c <= 16; c++)
        {
            for (int r = 16; r < 24; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 24, TileType.Solid);
        }

        // Put player in Caterpillar mode on the left, Stag Beetle (HeavyGuard) on the right facing away initially
        engine.Player.TakeDamage(1);
        engine.Player.InvulnerabilityTimer = 0.0f;
        engine.Player.Position = new Vector2f(4 * ts, 24 * ts - 24f);
        engine.Monsters[0].Spawn(77, MonsterType.HeavyGuard, new Vector2f(10 * ts, 24 * ts - 26f), platformY: 24 * ts);
        engine.Monsters[0].Facing = Direction.Right; // Initially facing away from player!
        engine.Monsters[0].ActionTimer = 0.05f;      // Would normally shoot almost immediately in other themes!

        float startX = engine.Monsters[0].Position.X;

        // Simulate 45 frames (~0.72s): Stag Beetle must turn toward player, charge left, and NEVER fire any projectile!
        for (int f = 0; f < 45; f++)
        {
            engine.Update(0.016f);
            for (int p = 0; p < engine.Projectiles.Length; p++)
            {
                Assert.False(engine.Projectiles[p].IsActive && !engine.Projectiles[p].FromPlayer,
                    "Nature Stag Beetle must NEVER fire projectiles!");
            }
        }

        Assert.Equal(Direction.Left, engine.Monsters[0].Facing);
        Assert.True(engine.Monsters[0].Position.X < startX - 20.0f,
            $"Stag Beetle should actively charge toward player with its claws (startX={startX:F1}, endX={engine.Monsters[0].Position.X:F1})");
    }

    [Fact]
    public void NatureGarden_RendersCaterpillarButterflyAndMetamorphosisFramesCleanly()
    {
        var theme = new NatureGardenTheme();
        var player = new PlayerEntity(new Vector2f(80, 100));

        // 1. Caterpillar idle
        var fbCat = new FrameBuffer();
        player.IsButterflyForm = false;
        player.IsLowProfile = true;
        theme.DrawPlayer(fbCat, player, 80, 100);

        // 2. Butterfly flying
        var fbFly = new FrameBuffer();
        player.IsButterflyForm = true;
        player.IsFlying = true;
        theme.DrawPlayer(fbFly, player, 80, 100);

        // 3. Mid-metamorphosis (chrysalis & emerging wings)
        var fbMorph = new FrameBuffer();
        player.MetamorphosisTimer = PlayerEntity.MetamorphosisDuration * 0.5f;
        player.MetamorphosisToButterfly = true;
        theme.DrawPlayer(fbMorph, player, 80, 100);

        Assert.NotEqual(fbCat.Pixels, fbFly.Pixels);
        Assert.NotEqual(fbFly.Pixels, fbMorph.Pixels);
        Assert.NotEqual(fbCat.Pixels, fbMorph.Pixels);
    }
}
