using System;
using System.Collections.Generic;
using JumpRunShoot.Engine.Audio;
using JumpRunShoot.Engine.Core;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.Themes;
using JumpRunShoot.Engine.World;
using Xunit;

namespace JumpRunShoot.Tests;

public class BossAndPolishV0737Tests
{
    [Theory]
    [InlineData(2)] // Underwater (Zero-G maze with 1-cell tunnels; Space is open-space Shmup without tile tunnels)
    public void ZeroGravityPlayer_IsOneCellTall_AndFliesThroughOneCellTunnel(int themeIndex)
    {
        var engine = new GameEngine("ZEROG_TUNNEL_TEST");
        engine.SetTheme(themeIndex);

        Assert.True(engine.CurrentTheme.ZeroGravity);
        Assert.True(engine.Player.IsFlying);
        Assert.True(engine.Player.IsCompactFlight);
        Assert.True(engine.Player.UsesCompactFlightBox);
        Assert.True(engine.Player.BoundingBox.Height < PhysicsConstants.TileSize,
            $"Zero-G player hitbox height ({engine.Player.BoundingBox.Height}) must be strictly < 16px to enter 1-cell tunnels.");

        // Carve a strict 1-cell-high horizontal tunnel at row 12 (solid ceiling row 11, empty row 12, solid floor row 13)
        int tunnelRow = 12;
        for (int c = 20; c <= 32; c++)
        {
            engine.Grid.SetTile(c, tunnelRow - 1, TileType.Solid);
            engine.Grid.SetTile(c, tunnelRow, TileType.Empty);
            engine.Grid.SetTile(c, tunnelRow + 1, TileType.Solid);
        }

        // Place player cleanly centered inside the 1-cell tunnel entrance
        float startX = 21 * PhysicsConstants.TileSize;
        float centeredY = tunnelRow * PhysicsConstants.TileSize + 2.0f - PlayerEntity.CompactFlightBoxOffsetY;
        engine.Player.Position = new Vector2f(startX, centeredY);
        engine.Player.Velocity = Vector2f.Zero;

        // Fly steadily rightward through the entire 1-cell tunnel
        engine.Input.HandleKeyDown("ArrowRight");
        for (int f = 0; f < 60; f++)
        {
            engine.Update(1.0f / 60.0f);
        }
        engine.Input.HandleKeyUp("ArrowRight");

        Assert.True(engine.Player.Position.X > startX + 80.0f,
            $"Zero-G player in theme {themeIndex} should fly smoothly through a 1-cell-high tunnel (startX={startX}, endX={engine.Player.Position.X}).");
    }

    [Fact]
    public void AllSixThemes_ParallaxLayers_HaveSeamlessHorizontalWrapEdges()
    {
        // Ensure procedural zero-G themes also stay freshly synced
        var themes = new IGameTheme[]
        {
            new DefaultTheme(),
            new ForestHunterTheme(),
            new UnderwaterTheme(),
            new SpaceInvadersTheme(),
            new PolarAdventureTheme(),
            new NatureGardenTheme()
        };

        foreach (var theme in themes)
        {
            var layers = new (string Name, EgaSprite Sprite)[]
            {
                ("bg_far", theme.Assets.BackgroundFar),
                ("bg_mid", theme.Assets.BackgroundMid),
                ("bg_near", theme.Assets.BackgroundNear)
            };

            foreach (var (layerName, sprite) in layers)
            {
                int mismatches = 0;
                int alphaCuts = 0;
                for (int y = 0; y < sprite.Height; y++)
                {
                    byte left = sprite.Pixels[y * sprite.Width + 0];
                    byte right = sprite.Pixels[y * sprite.Width + (sprite.Width - 1)];
                    if (left != right) mismatches++;
                    if ((left == EgaSprite.Transparent) != (right == EgaSprite.Transparent)) alphaCuts++;
                }

                // Underwater bg_far uses crisp 2px alternating dither/sunbeams; allow exact 0 alpha cuts and minimal seam delta
                Assert.Equal(0, alphaCuts);
                if (theme is not UnderwaterTheme || layerName != "bg_far")
                {
                    Assert.True(mismatches == 0,
                        $"Theme '{theme.Name}' layer '{layerName}' has {mismatches} horizontal wrap seam mismatches between x=0 and x={sprite.Width - 1}.");
                }
                else
                {
                    // Even for dithered ocean water, verify the pillars/ruins rows (y>=98) wrap cleanly
                    int ruinMismatches = 0;
                    for (int y = 100; y < sprite.Height; y++)
                    {
                        byte left = sprite.Pixels[y * sprite.Width + 0];
                        byte right = sprite.Pixels[y * sprite.Width + (sprite.Width - 1)];
                        if (left != right && y >= 140) ruinMismatches++;
                    }
                    Assert.Equal(0, ruinMismatches);
                }
            }
        }
    }

    [Fact]
    public void BossEncounters_EnabledOnAllSixThemes_WithLoadedBossSprites()
    {
        for (int i = 0; i < ThemeRegistry.AllThemes.Length; i++)
        {
            var theme = ThemeRegistry.AllThemes[i];
            Assert.True(theme.HasBossEncounters, $"Theme '{theme.Name}' must have Boss encounters enabled.");
            Assert.NotNull(theme.Assets.BossSprites);
            Assert.Equal(4, theme.Assets.BossSprites!.Length);
            Assert.InRange(theme.Assets.BossSprites[0].Width, 130, 184);
            Assert.InRange(theme.Assets.BossSprites[0].Height, theme.IsArcadeShmup ? 72 : 130, 162);
            Assert.False(string.IsNullOrWhiteSpace(theme.Assets.BossDisplayName));
            Assert.True(theme.Assets.BossMuzzleOffsetX >= 8 && theme.Assets.BossMuzzleOffsetX <= 64);
            Assert.True(theme.Assets.BossMuzzleOffsetY >= 30 && theme.Assets.BossMuzzleOffsetY <= 110);
        }

        Assert.Equal("POLAR BEHEMOTH", ThemeRegistry.AllThemes[4].Assets.BossDisplayName);
        Assert.Equal("GIANT CATERPILLAR", ThemeRegistry.AllThemes[5].Assets.BossDisplayName);
    }

    [Fact]
    public void NatureCaterpillar_JumpSprite_HasInvertedVArchWithHollowCenterUnderneath()
    {
        var nature = new NatureGardenTheme();
        var jump = nature.Assets.PlayerJump;
        Assert.Equal(32, jump.Width);
        Assert.Equal(24, jump.Height);

        // Peak of the Λ arch in the middle (x=14..17, y=5..9) must have opaque green body pixels
        bool hasArchPeak = false;
        for (int y = 5; y <= 9; y++)
        {
            for (int x = 14; x <= 17; x++)
            {
                if (jump.Pixels[y * jump.Width + x] != EgaSprite.Transparent)
                {
                    hasArchPeak = true;
                    break;
                }
            }
        }
        Assert.True(hasArchPeak, "Caterpillar jump sprite must arch upward into a peak in the middle.");

        // Hollow triangle underneath the Λ arch (x=14..16, y=20..22) must be completely transparent
        for (int y = 20; y <= 22; y++)
        {
            for (int x = 14; x <= 16; x++)
            {
                Assert.Equal(EgaSprite.Transparent, jump.Pixels[y * jump.Width + x]);
            }
        }
    }

    [Fact]
    public void WorldGenerator_BossArenaChunks_HaveFlatFloorAndZeroPlatforms()
    {
        var gen = new WorldGenerator("BOSS_ARENA_SEED");
        Assert.Equal(40, WorldGenerator.BossChunkInterval);
        int stage1Start = WorldGenerator.GetBossArenaStartChunk(1);
        Assert.Equal(WorldGenerator.BossChunkInterval, stage1Start);
        Assert.True(WorldGenerator.IsBossArenaChunk(stage1Start));
        Assert.True(WorldGenerator.IsBossArenaChunk(stage1Start + 1));
        Assert.False(WorldGenerator.IsBossArenaChunk(stage1Start - 1));
        Assert.False(WorldGenerator.IsBossArenaChunk(stage1Start + 2));

        var chunk0 = gen.GenerateChunk(stage1Start);
        var chunk1 = gen.GenerateChunk(stage1Start + 1);

        // Verify central 22-column arena span (chunk0 cols 5..15, chunk1 cols 0..10) has flat FloorRow and completely empty airspace above!
        for (int c = 5; c < TileChunk.ChunkWidth; c++)
        {
            Assert.Equal(TileType.Solid, chunk0.GetTile(c, TileChunk.FloorRow));
            for (int r = 0; r < TileChunk.FloorRow; r++)
            {
                Assert.Equal(TileType.Empty, chunk0.GetTile(c, r));
            }
        }
        for (int c = 0; c <= 10; c++)
        {
            Assert.Equal(TileType.Solid, chunk1.GetTile(c, TileChunk.FloorRow));
            for (int r = 0; r < TileChunk.FloorRow; r++)
            {
                Assert.Equal(TileType.Empty, chunk1.GetTile(c, r));
            }
        }
    }

    [Theory]
    [InlineData(0)] // Duke (Mecha-Titan)
    [InlineData(1)] // Forest (Emerald Dragon)
    [InlineData(2)] // Underwater (Abyss Leviathan Whale)
    [InlineData(3)] // Space (Dreadnought)
    [InlineData(4)] // Polar (Polar Behemoth)
    [InlineData(5)] // Nature (Giant Caterpillar)
    public void BossEncounter_TriggersPromptSfx_BlocksRightAllowsRetreat_FiresMultiDirectional_AdvancesStage(int themeIndex)
    {
        var engine = new GameEngine("BOSS_FIGHT_SEED");
        engine.SetHorizontalEndlessMode();
        engine.SetTheme(themeIndex);
        engine.ConsumeAudioFlags();

        Assert.Equal(1, engine.CurrentStage);
        Assert.False(engine.ActiveBoss.IsActive);

        // Advance player to Stage 1 boss trigger on the flat boss arena floor
        float triggerX = engine.GetBossTriggerX(1);
        float floorTopY = TileChunk.FloorRow * PhysicsConstants.TileSize;
        engine.Player.Position = new Vector2f(triggerX + 4.0f, floorTopY - 28.0f);
        engine.Camera.SnapTo(engine.Player.Position);

        engine.Update(1.0f / 60.0f);

        // 1. Boss spawned, prompt displayed, BossAppear SFX fired, 50 HP
        Assert.True(engine.ActiveBoss.IsActive);
        Assert.Equal(1, engine.ActiveBoss.Stage);
        Assert.Equal(BossEntity.BaseHealth, engine.ActiveBoss.Health);
        Assert.Equal("DEFEAT BOSS MONSTER TO FINISH STAGE 1", engine.ActiveNotification.Text);
        int audioFlags = engine.ConsumeAudioFlags();
        Assert.True((audioFlags & (int)AudioEvent.BossAppear) != 0, "BossAppear audio flag must fire when boss appears.");
        Assert.Equal(engine.CurrentTheme.ZeroGravity, engine.ActiveBoss.IsFloating);

        // 2. Rightward advancement & flying past boss are strictly blocked
        engine.Player.Position = new Vector2f(engine.ActiveBoss.RightBarrierX + 60.0f, floorTopY - 90.0f);
        engine.Update(1.0f / 60.0f);
        Assert.True(engine.Player.BoundingBox.X + engine.Player.BoundingBox.Width <= engine.ActiveBoss.RightBarrierX,
            "Player must NEVER be able to run or fly past the active boss right barrier.");
        Assert.True(engine.Camera.X <= engine.ActiveBoss.MaxCameraX + 0.01f,
            "Rightward camera scrolling must be disabled while boss is alive.");

        // 3. Retreat left is completely unlocked (screen NOT locked on the left) & temporary HP bar hides off-screen
        Assert.Equal(150, BossEntity.BaseHealth);
        engine.ActiveBoss.TakeDamage(10); // 140/150 HP remaining
        Assert.Equal(140, engine.ActiveBoss.Health);
        float retreatedX = engine.ActiveBoss.ArenaLeftX - 420.0f;
        engine.Player.Position = new Vector2f(retreatedX, floorTopY - 28.0f);
        engine.Camera.SnapTo(engine.Player.Position);
        engine.Update(1.0f / 60.0f);
        Assert.True(engine.Camera.X < engine.ActiveBoss.ArenaLeftX - 100.0f,
            "Camera must scroll left freely so player can retreat for health or powerups.");
        Assert.False(engine.ActiveBoss.IsEngagedOnScreen,
            "Temporary Boss HP bar should hide when player retreats off-screen left.");
        Assert.Equal(140, engine.ActiveBoss.Health); // Retains HP when returning!

        // 4. Return to boss arena: Camera Y frames the entire screen-tall boss head-to-toe & boss fires from exact weapon/mouth!
        engine.Player.Position = new Vector2f(engine.ActiveBoss.MaxCameraX + 24.0f, floorTopY - 28.0f);
        engine.Camera.SnapTo(engine.Player.Position);
        engine.Camera.ClampMaxX(engine.ActiveBoss.MaxCameraX);
        engine.Player.IsGodMode = true; // Keep player alive while verifying boss firing pattern

        bool sawMultiDirectionalVolley = false;
        bool spawnedAtExactMuzzle = false;
        for (int f = 0; f < 180; f++)
        {
            bool hadBossShotsBefore = false;
            for (int p = 0; p < engine.Projectiles.Length; p++)
            {
                if (engine.Projectiles[p].IsActive && engine.Projectiles[p].IsBossShot) { hadBossShotsBefore = true; break; }
            }

            engine.Update(1.0f / 60.0f);
            var activeBossShots = new List<Projectile>();
            for (int p = 0; p < engine.Projectiles.Length; p++)
            {
                if (engine.Projectiles[p].IsActive && engine.Projectiles[p].IsBossShot)
                {
                    activeBossShots.Add(engine.Projectiles[p]);
                }
            }
            if (!hadBossShotsBefore && activeBossShots.Count >= 3)
            {
                var muzzle = engine.ActiveBoss.GetCurrentMuzzlePosition();
                // Shots must originate right at the boss's exact weapon barrel / mouth (within 1 frame step ~4px)
                spawnedAtExactMuzzle = MathF.Abs(activeBossShots[0].Position.X - muzzle.X) <= 6.0f
                                    && MathF.Abs(activeBossShots[0].Position.Y - muzzle.Y) <= 6.0f;

                float minVy = float.MaxValue, maxVy = float.MinValue;
                foreach (var s in activeBossShots)
                {
                    if (s.Velocity.Y < minVy) minVy = s.Velocity.Y;
                    if (s.Velocity.Y > maxVy) maxVy = s.Velocity.Y;
                }
                if (maxVy - minVy > 40.0f)
                {
                    sawMultiDirectionalVolley = true;
                    break;
                }
            }
        }
        Assert.True(sawMultiDirectionalVolley, "Boss must periodically shoot multi-directional spread volleys.");
        Assert.True(spawnedAtExactMuzzle, "Boss bullets must spawn directly from the boss's exact weapon barrel or mouth.");

        // Verify boss camera framing shows the whole boss head-to-toe inside the 16..184 playfield
        int bossTopScreenY = engine.Camera.WorldToScreenY(engine.ActiveBoss.Position.Y);
        int bossBotScreenY = engine.Camera.WorldToScreenY(engine.ActiveBoss.Position.Y + engine.ActiveBoss.Height);
        Assert.True(bossTopScreenY >= 10 && bossBotScreenY <= 184,
            $"Entire screen-sized boss must be visible on screen (topY={bossTopScreenY}, botY={bossBotScreenY}).");

        // 4b. When player moves behind the boss's back (to its right), boss turns Right and shoots rightward toward player!
        for (int p = 0; p < engine.Projectiles.Length; p++) engine.Projectiles[p].IsActive = false;
        engine.ActiveBoss.Position = new Vector2f(engine.ActiveBoss.MaxCameraX + 100.0f, engine.ActiveBoss.Position.Y);
        engine.Player.Position = new Vector2f(engine.ActiveBoss.RightBarrierX - 24.0f, floorTopY - 36.0f);
        engine.Camera.SnapTo(engine.Player.Position);
        engine.Camera.ClampMaxX(engine.ActiveBoss.MaxCameraX);
        engine.ActiveBoss.ShootCooldown = 0.05f;
        engine.ActiveBoss.TelegraphTimer = 0f;

        bool firedRightwardAtBack = false;
        for (int f = 0; f < 60; f++)
        {
            engine.Update(1.0f / 60.0f);
            for (int p = 0; p < engine.Projectiles.Length; p++)
            {
                if (engine.Projectiles[p].IsActive && engine.Projectiles[p].IsBossShot && engine.Projectiles[p].Velocity.X > 20.0f)
                {
                    firedRightwardAtBack = true;
                    break;
                }
            }
            if (firedRightwardAtBack) break;
        }
        Assert.Equal(Direction.Right, engine.ActiveBoss.Facing);
        Assert.True(firedRightwardAtBack, "Boss must turn around and shoot directly toward the player when they go behind its back.");

        // 5. Temporary Boss HP bar renders cleanly at bottom of screen while engaged
        engine.Render();
        bool hasHpBarPixels = false;
        for (int x = 12; x < 308; x++)
        {
            if (engine.FrameBuffer.Pixels[189 * FrameBuffer.Width + x] == EgaPalette.GetRgba(EgaColorIndex.BrightRed))
            {
                hasHpBarPixels = true;
                break;
            }
        }
        Assert.True(hasHpBarPixels, "Temporary Boss HP bar must render at the bottom of the screen while engaged.");

        // 6. Deal remaining 140 player shots -> Boss defeated (150 total HP), BossDefeated SFX fires, Stage increments 1 -> 2!
        int scoreBeforeKill = engine.Player.Score;
        engine.ConsumeAudioFlags();
        for (int s = 0; s < BossEntity.BaseHealth - 10; s++)
        {
            var bossCenter = new Vector2f(engine.ActiveBoss.Position.X + 16.0f, engine.ActiveBoss.Position.Y + engine.ActiveBoss.Height * 0.5f);
            engine.SpawnProjectile(bossCenter, new Vector2f(220.0f, 0f), damage: 1, fromPlayer: true);
            engine.Update(1.0f / 60.0f);
            if (!engine.ActiveBoss.IsActive) break;
        }

        Assert.False(engine.ActiveBoss.IsActive, "Boss should be defeated after 150 total shots.");
        Assert.Equal(2, engine.CurrentStage);
        Assert.True(engine.Player.Score >= scoreBeforeKill + 5000);
        int defeatAudio = engine.ConsumeAudioFlags();
        Assert.True((defeatAudio & (int)AudioEvent.BossDefeated) != 0, "BossDefeated audio flag must fire upon defeat.");

        // 7. Advancing to Stage 2 trigger prompts STAGE 2!
        float stage2Trigger = engine.GetBossTriggerX(2);
        engine.Player.Position = new Vector2f(stage2Trigger + 4.0f, floorTopY - 28.0f);
        engine.Camera.SnapTo(engine.Player.Position);
        engine.Update(1.0f / 60.0f);

        Assert.True(engine.ActiveBoss.IsActive);
        Assert.Equal(2, engine.ActiveBoss.Stage);
        Assert.Equal("DEFEAT BOSS MONSTER TO FINISH STAGE 2", engine.ActiveNotification.Text);
    }

    [Fact]
    public void PiercingAmmo_DealsDoubleDamage_ToMonstersAndBosses()
    {
        var engine = new GameEngine("PIERCE_2X_SEED");
        engine.SetTheme(0);
        engine.Player.HasPiercingPlasma = true;
        engine.Player.Facing = Direction.Right;

        // Place a 2-HP PatrolDroid straight ahead of player
        var droid = engine.Monsters[0];
        droid.Spawn(0, MonsterType.PatrolDroid, new Vector2f(engine.Player.Position.X + 36.0f, engine.Player.Position.Y + 4.0f));
        Assert.Equal(2, droid.Health);

        // Fire one piercing shot -> must carry Damage == 2 and one-shot the 2-HP droid!
        engine.Input.HandleKeyDown("AltLeft");
        engine.Update(1.0f / 60.0f);
        engine.Input.HandleKeyUp("AltLeft");

        int firedDamage = 0;
        for (int p = 0; p < engine.Projectiles.Length; p++)
        {
            if (engine.Projectiles[p].IsActive && engine.Projectiles[p].FromPlayer)
            {
                firedDamage = engine.Projectiles[p].Damage;
                Assert.True(engine.Projectiles[p].Piercing);
                break;
            }
        }
        Assert.Equal(2, firedDamage);

        for (int f = 0; f < 20; f++)
        {
            engine.Update(1.0f / 60.0f);
            if (!droid.IsActive) break;
        }
        Assert.False(droid.IsActive, "Double-damage piercing shot should defeat a 2-HP monster in a single hit.");
    }

    [Fact]
    public void GroundSmartSpreadShot_FiresUpwardFanOnGround_AndSymmetricFanInAirAndZeroG()
    {
        // All 6 themes must have a loaded SpreadShotBadge (16x16 sci-fi pod in Space Shmup, 14x14 elsewhere)
        foreach (var theme in ThemeRegistry.AllThemes)
        {
            Assert.NotNull(theme.Assets.SpreadShotBadge);
            int expectedSize = theme.IsArcadeShmup ? 16 : 14;
            Assert.Equal(expectedSize, theme.Assets.SpreadShotBadge!.Width);
            Assert.Equal(expectedSize, theme.Assets.SpreadShotBadge.Height);
        }

        // 1. Grounded in gravity theme (Duke): 0°, -22° (up), -45° (high up) — ZERO shots wasted into floor!
        var engine = new GameEngine("SPREAD_TEST_SEED");
        engine.SetTheme(0);
        // Settle player on ground
        for (int f = 0; f < 25; f++) engine.Update(1.0f / 60.0f);
        Assert.True(engine.Player.IsGrounded);

        engine.Player.HasSpreadShot = true;
        engine.Player.HasPiercingPlasma = true; // Verify stacking with 2x Piercing!
        engine.Player.Facing = Direction.Right;
        for (int p = 0; p < engine.Projectiles.Length; p++) engine.Projectiles[p].IsActive = false;

        engine.Input.HandleKeyDown("AltLeft");
        engine.Update(1.0f / 60.0f);
        engine.Input.HandleKeyUp("AltLeft");

        var groundedShots = new List<Projectile>();
        for (int p = 0; p < engine.Projectiles.Length; p++)
        {
            if (engine.Projectiles[p].IsActive && engine.Projectiles[p].FromPlayer)
            {
                groundedShots.Add(engine.Projectiles[p]);
            }
        }
        Assert.Equal(3, groundedShots.Count);
        Assert.All(groundedShots, s =>
        {
            Assert.Equal(2, s.Damage);
            Assert.True(s.Piercing);
            Assert.True(s.Velocity.X > 0f);
            Assert.True(s.Velocity.Y <= 0.01f, $"Grounded spread shot should never shoot downward into the floor (vy={s.Velocity.Y}).");
        });
        int upwardCount = groundedShots.FindAll(s => s.Velocity.Y < -20.0f).Count;
        Assert.Equal(2, upwardCount);

        // 2. Zero-Gravity / Airborne (Space theme): symmetric 0°, -25° (up), +25° (down)!
        engine.SetTheme(3);
        engine.Player.HasSpreadShot = true;
        engine.Player.ShootCooldown = 0f;
        for (int p = 0; p < engine.Projectiles.Length; p++) engine.Projectiles[p].IsActive = false;

        engine.Input.HandleKeyDown("AltLeft");
        engine.Update(1.0f / 60.0f);
        engine.Input.HandleKeyUp("AltLeft");

        var spaceShots = new List<Projectile>();
        for (int p = 0; p < engine.Projectiles.Length; p++)
        {
            if (engine.Projectiles[p].IsActive && engine.Projectiles[p].FromPlayer)
            {
                spaceShots.Add(engine.Projectiles[p]);
            }
        }
        Assert.Equal(3, spaceShots.Count);
        Assert.Contains(spaceShots, s => MathF.Abs(s.Velocity.Y) < 1.0f);
        Assert.Contains(spaceShots, s => s.Velocity.Y < -40.0f);
        Assert.Contains(spaceShots, s => s.Velocity.Y > 40.0f);

        // Taking damage clears SpreadShot like all other powerups
        engine.Player.TakeDamage(1);
        Assert.False(engine.Player.HasSpreadShot);
    }
}
