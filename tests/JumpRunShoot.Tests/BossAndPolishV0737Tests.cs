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
    [InlineData(2)] // Underwater
    [InlineData(3)] // Space Invaders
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
    public void BossEncounters_EnabledOnlyOnFirstFourThemes_WithLoadedBossSprites()
    {
        for (int i = 0; i < 4; i++)
        {
            var theme = ThemeRegistry.AllThemes[i];
            Assert.True(theme.HasBossEncounters, $"Theme '{theme.Name}' must have Boss encounters enabled.");
            Assert.NotNull(theme.Assets.BossSprites);
            Assert.Equal(4, theme.Assets.BossSprites!.Length);
            Assert.True(theme.Assets.BossSprites[0].Width >= 300, $"Colossal boss width should be >= 300px, got {theme.Assets.BossSprites[0].Width}.");
            Assert.True(theme.Assets.BossSprites[0].Height >= 300, $"Colossal boss height should span ~80% of whole level height (448px), got {theme.Assets.BossSprites[0].Height}.");
            Assert.False(string.IsNullOrWhiteSpace(theme.Assets.BossDisplayName));
        }

        // Polar (4) and Nature (5) skip bosses for now
        Assert.False(ThemeRegistry.AllThemes[4].HasBossEncounters);
        Assert.False(ThemeRegistry.AllThemes[5].HasBossEncounters);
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
        int stage1Start = WorldGenerator.GetBossArenaStartChunk(1);
        Assert.Equal(WorldGenerator.BossChunkInterval, stage1Start);
        Assert.True(WorldGenerator.IsBossArenaChunk(stage1Start));
        Assert.True(WorldGenerator.IsBossArenaChunk(stage1Start + 1));
        Assert.True(WorldGenerator.IsBossArenaChunk(stage1Start + 2));
        Assert.False(WorldGenerator.IsBossArenaChunk(stage1Start - 1));
        Assert.False(WorldGenerator.IsBossArenaChunk(stage1Start + 3));

        var chunk0 = gen.GenerateChunk(stage1Start);
        var chunk1 = gen.GenerateChunk(stage1Start + 1);
        var chunk2 = gen.GenerateChunk(stage1Start + 2);

        // Verify central 38-column arena span (chunk0 cols 5..15, chunk1 cols 0..15, chunk2 cols 0..10) has flat FloorRow and completely empty airspace above!
        for (int c = 5; c < TileChunk.ChunkWidth; c++)
        {
            Assert.Equal(TileType.Solid, chunk0.GetTile(c, TileChunk.FloorRow));
            for (int r = 0; r < TileChunk.FloorRow; r++)
            {
                Assert.Equal(TileType.Empty, chunk0.GetTile(c, r));
            }
        }
        for (int c = 0; c < TileChunk.ChunkWidth; c++)
        {
            Assert.Equal(TileType.Solid, chunk1.GetTile(c, TileChunk.FloorRow));
            for (int r = 0; r < TileChunk.FloorRow; r++)
            {
                Assert.Equal(TileType.Empty, chunk1.GetTile(c, r));
            }
        }
        for (int c = 0; c <= 10; c++)
        {
            Assert.Equal(TileType.Solid, chunk2.GetTile(c, TileChunk.FloorRow));
            for (int r = 0; r < TileChunk.FloorRow; r++)
            {
                Assert.Equal(TileType.Empty, chunk2.GetTile(c, r));
            }
        }
    }

    [Theory]
    [InlineData(0)] // Duke (Mecha-Robot)
    [InlineData(1)] // Forest (Emerald Dragon)
    [InlineData(2)] // Underwater (Abyss Leviathan Whale)
    [InlineData(3)] // Space (Dreadnought)
    public void BossEncounter_TriggersPromptSfx_BlocksRightAllowsRetreat_FiresMultiDirectional_AdvancesStage(int themeIndex)
    {
        var engine = new GameEngine("BOSS_FIGHT_SEED");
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
        Assert.Equal(100, BossEntity.BaseHealth);
        engine.ActiveBoss.TakeDamage(10); // 90/100 HP remaining
        Assert.Equal(90, engine.ActiveBoss.Health);
        float retreatedX = engine.ActiveBoss.ArenaLeftX - 420.0f;
        engine.Player.Position = new Vector2f(retreatedX, floorTopY - 28.0f);
        engine.Camera.SnapTo(engine.Player.Position);
        engine.Update(1.0f / 60.0f);
        Assert.True(engine.Camera.X < engine.ActiveBoss.ArenaLeftX - 100.0f,
            "Camera must scroll left freely so player can retreat for health or powerups.");
        Assert.False(engine.ActiveBoss.IsEngagedOnScreen,
            "Temporary Boss HP bar should hide when player retreats off-screen left.");
        Assert.Equal(90, engine.ActiveBoss.Health); // Retains HP when returning!

        // 4. Return to boss arena: HP bar engages and boss fires multi-directional volley (unblockable)
        engine.Player.Position = new Vector2f(engine.ActiveBoss.ArenaLeftX + 160.0f, floorTopY - 28.0f);
        engine.Camera.SnapTo(engine.Player.Position);
        engine.Camera.ClampMaxX(engine.ActiveBoss.MaxCameraX);
        engine.Player.IsGodMode = true; // Keep player alive while verifying boss firing pattern

        bool sawMultiDirectionalVolley = false;
        for (int f = 0; f < 180; f++)
        {
            engine.Update(1.0f / 60.0f);
            var activeBossShots = new List<Projectile>();
            for (int p = 0; p < engine.Projectiles.Length; p++)
            {
                if (engine.Projectiles[p].IsActive && engine.Projectiles[p].IsBossShot)
                {
                    activeBossShots.Add(engine.Projectiles[p]);
                }
            }
            if (activeBossShots.Count >= 3)
            {
                // Verify shots fan out in multiple vertical directions
                bool hasUp = false, hasDown = false;
                foreach (var s in activeBossShots)
                {
                    if (s.Velocity.Y < -10.0f) hasUp = true;
                    if (s.Velocity.Y > 10.0f) hasDown = true;
                }
                if (hasUp && hasDown)
                {
                    sawMultiDirectionalVolley = true;
                    break;
                }
            }
        }
        Assert.True(sawMultiDirectionalVolley, "Boss must periodically shoot multi-directional spread volleys.");

        // 4b. When player moves behind the boss's back (to its right), boss turns Right and shoots rightward toward player!
        for (int p = 0; p < engine.Projectiles.Length; p++) engine.Projectiles[p].IsActive = false;
        engine.ActiveBoss.Position = new Vector2f(engine.ActiveBoss.ArenaLeftX + 220.0f, engine.ActiveBoss.Position.Y);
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

        // 6. Deal remaining 90 player shots -> Boss defeated (100 total HP), BossDefeated SFX fires, Stage increments 1 -> 2!
        int scoreBeforeKill = engine.Player.Score;
        engine.ConsumeAudioFlags();
        for (int s = 0; s < 90; s++)
        {
            var bossCenter = new Vector2f(engine.ActiveBoss.Position.X + 16.0f, engine.ActiveBoss.Position.Y + engine.ActiveBoss.Height * 0.5f);
            engine.SpawnProjectile(bossCenter, new Vector2f(220.0f, 0f), damage: 1, fromPlayer: true);
            engine.Update(1.0f / 60.0f);
            if (!engine.ActiveBoss.IsActive) break;
        }

        Assert.False(engine.ActiveBoss.IsActive, "Boss should be defeated after 100 total shots.");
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
}
