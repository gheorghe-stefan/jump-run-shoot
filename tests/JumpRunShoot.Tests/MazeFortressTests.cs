using System;
using JumpRunShoot.Engine.Core;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.Themes;
using JumpRunShoot.Engine.World;
using Xunit;

namespace JumpRunShoot.Tests;

public class MazeFortressTests
{
    [Fact]
    public void StagedAndEndlessThemes_UseCorrectModes_WithThemeSpecificBossesAndStageProgression()
    {
        var engine = new GameEngine("ALL_THEMES_MAZE_ALPHA");

        // Themes 0..2 (Duke, Forest, Underwater) use multi-floor Maze Stages with keycards & Boss Hangars;
        // Theme 3 (Space Invaders) uses Major Stryker-style Horizontal Arcade Space Shmup stages with Stage Boss;
        // Themes 4..5 (Polar, Nature) use classic endless horizontal scrolling with periodic Stage Bosses!
        for (int themeIdx = 0; themeIdx < ThemeRegistry.AllThemes.Length; themeIdx++)
        {
            var theme = ThemeRegistry.AllThemes[themeIdx];
            bool expectedMaze = themeIdx <= 2;
            bool expectedShmup = themeIdx == 3;
            Assert.Equal(expectedMaze, theme.UsesMazeStages);
            Assert.Equal(expectedShmup, theme.IsArcadeShmup);
            Assert.Equal(expectedMaze || expectedShmup, theme.HasStageCheckpoints);
            Assert.True(theme.HasBossEncounters, $"Theme {themeIdx} ({theme.Name}) must have a Stage Boss.");
            Assert.NotNull(theme.Assets.BossSprites);
            Assert.Equal(4, theme.Assets.BossSprites!.Length);

            engine.SetTheme(themeIdx);
            Assert.Equal(expectedMaze, engine.IsMazeModeActive);
            Assert.Equal(expectedShmup, engine.IsSpaceShmupActive);
            Assert.Equal(expectedMaze, engine.Grid.IsFiniteMaze);
        }

        // Switch back to Duke (staged theme 0) to verify Stage 1 maze density & 20% reduced monster population
        engine.SetTheme(0);
        Assert.Equal(8, engine.ActiveMaze!.RoomCols);
        Assert.Equal(7, engine.ActiveMaze.RoomRows);
        Assert.Equal(122, engine.ActiveMaze.WidthTiles);
        Assert.Equal(51, engine.ActiveMaze.HeightTiles);
        Assert.True(engine.ActiveMaze.ShootableCrateDoorCount >= 4,
            "Fortress must include abundant shootable stacked-box doors.");

        int platformTileCount = 0;
        for (int i = 0; i < engine.ActiveMaze.Tiles.Length; i++)
            if (engine.ActiveMaze.Tiles[i] == TileType.OneWayPlatform) platformTileCount++;
        Assert.True(platformTileCount >= 180, $"Dense rooms should pack abundant catwalk platforms (found {platformTileCount}).");
        Assert.True(engine.ActiveMaze.MonsterSpawns.Count >= 70 && engine.ActiveMaze.MonsterSpawns.Count <= 145,
            $"Reduced (-20%) maze monster count should stay balanced (found {engine.ActiveMaze.MonsterSpawns.Count}).");
        Assert.True(engine.ActiveMaze.PickupSpawns.Count >= 120, $"Dense rooms should pack abundant goodies (found {engine.ActiveMaze.PickupSpawns.Count}).");

        // Polar (4) & Nature (5) run classic horizontal endless scrolling with periodic Stage Bosses,
        // and after defeating the boss you continue scrolling right (no Stage Clear maze reset)!
        foreach (int endlessThemeIdx in new[] { 4, 5 })
        {
            var e = new GameEngine($"ENDLESS_BOSS_THEME_{endlessThemeIdx}");
            e.SetTheme(endlessThemeIdx);
            Assert.False(e.IsMazeModeActive);
            Assert.False(e.Grid.IsFiniteMaze);

            float triggerX = e.GetBossTriggerX(1);
            float floorTopY = TileChunk.FloorRow * PhysicsConstants.TileSize;
            e.Player.Position = new Vector2f(triggerX + 8f, floorTopY - 28f);
            e.Camera.SnapTo(e.Player.Position);
            e.Update(0.016f);

            Assert.True(e.ActiveBoss.IsActive, $"Theme {endlessThemeIdx}: Periodic horizontal Boss must spawn.");
            Assert.False(e.ActiveBoss.IsInMazeChamber);

            e.ActiveBoss.Health = 1;
            e.Projectiles[0].Spawn(
                new Vector2f(e.ActiveBoss.Position.X + 20f, e.ActiveBoss.Position.Y + 40f),
                new Vector2f(200f, 0f), damage: 2, fromPlayer: true);
            e.Update(0.016f);

            Assert.False(e.ActiveBoss.IsActive);
            Assert.Equal(2, e.CurrentStage);
            Assert.Equal(0f, e.StageClearTransitionTimer); // Continues scrolling right seamlessly!
            Assert.False(e.IsMazeModeActive);
        }
    }

    [Fact]
    public void MazeFortressGenerator_IsMathematicallySolvableAcrossSeedsAndStages()
    {
        var seeds = new[]
        {
            "FOO", "DUKE1991", "APOGEE", "REACTOR_01", "FORTRESS_X", "RETRO_EGA",
            "SECTOR_7G", "CYBER_BASE", "BOSS_RUSH", "ALPHA_9", "OMEGA_42", "LABYRINTH"
        };

        int totalCrateDoors = 0;

        foreach (string seed in seeds)
        {
            for (int stage = 1; stage <= 4; stage++)
            {
                var maze = MazeFortressGenerator.Generate(seed, stage);
                bool ok = MazeFortressGenerator.VerifySolvability(maze, out string reason);
                Assert.True(ok, $"Seed '{seed}' Stage {stage} failed solvability: {reason}");

                // Determinism check: regenerating same seed+stage produces identical layout
                if (stage == 1)
                {
                    var clone = MazeFortressGenerator.Generate(seed, stage);
                    Assert.Equal(maze.Tiles, clone.Tiles);
                    Assert.Equal(maze.SpawnPosition, clone.SpawnPosition);
                    Assert.Equal(maze.RedKeyPosition, clone.RedKeyPosition);
                    Assert.Equal(maze.GreenKeyPosition, clone.GreenKeyPosition);
                    Assert.Equal(maze.BlueKeyPosition, clone.BlueKeyPosition);
                }

                totalCrateDoors += maze.ShootableCrateDoorCount;
            }
        }

        Assert.True(totalCrateDoors >= 100,
            $"Expected abundant shootable stacked-box doors across 48 fortresses (found {totalCrateDoors}).");
    }

    [Fact]
    public void MazeFortress_KeycardsUnlockMatchingSecurityDoors_AndPersistThroughDamage()
    {
        var engine = new GameEngine("KEYCARD_DOOR_TEST");
        Assert.True(engine.IsMazeModeActive);
        int ts = PhysicsConstants.TileSize;

        // Build a clean test corridor with a 3-tile-tall Red Security Door at col 10, rows 6..8
        for (int c = 4; c <= 14; c++)
        {
            for (int r = 4; r <= 8; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 9, TileType.Solid);
        }
        engine.Grid.SetTile(10, 6, TileType.DoorRed);
        engine.Grid.SetTile(10, 7, TileType.DoorRed);
        engine.Grid.SetTile(10, 8, TileType.DoorRed);
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;

        // Place player just left of the locked Red Door without keycard
        engine.Player.Position = new Vector2f(8 * ts + 8, 9 * ts - 24f);
        engine.Player.IsGrounded = true;
        engine.Player.ClearKeycards();

        // Walk right into locked Red Door -> must remain solid and notify player
        engine.Input.HandleKeyDown("ArrowRight");
        for (int f = 0; f < 25; f++) engine.Update(0.016f);
        engine.Input.HandleKeyUp("ArrowRight");

        Assert.Equal(TileType.DoorRed, engine.Grid.GetTile(10, 8));
        Assert.True(engine.Player.BoundingBox.X + engine.Player.BoundingBox.Width <= 10 * ts + 0.5f,
            "Locked Red Door must physically block player without Red Keycard.");
        Assert.Contains("RED KEYCARD", engine.ActiveNotification.Text);

        // Collect Red Keycard pickup
        engine.Pickups[0].Spawn(PickupType.KeycardRed, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 10));
        engine.Update(0.016f);
        Assert.True(engine.Player.HasRedKeycard);

        // Taking damage must NOT strip collected keycards (only powerups are lost on damage!)
        engine.Player.TakeDamage(1);
        Assert.True(engine.Player.HasRedKeycard, "Keycards must never be lost when taking damage in a big maze.");

        // Walk into the Red Door now -> all 3 vertical door tiles blast open cleanly!
        engine.Input.HandleKeyDown("ArrowRight");
        for (int f = 0; f < 25; f++) engine.Update(0.016f);
        engine.Input.HandleKeyUp("ArrowRight");

        Assert.Equal(TileType.Empty, engine.Grid.GetTile(10, 6));
        Assert.Equal(TileType.Empty, engine.Grid.GetTile(10, 7));
        Assert.Equal(TileType.Empty, engine.Grid.GetTile(10, 8));
        Assert.True(engine.Player.Position.X > 10 * ts, "Player should walk cleanly through unlocked Red Door.");
    }

    [Fact]
    public void MazeFortress_StackedCrateDoor_BreaksBoxByBoxUnderFire()
    {
        var engine = new GameEngine("CRATE_DOOR_TEST");
        int ts = PhysicsConstants.TileSize;

        for (int c = 4; c <= 14; c++)
        {
            for (int r = 4; r <= 8; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 9, TileType.Solid);
        }
        // 3-stacked shootable box door at col 10
        engine.Grid.SetTile(10, 6, TileType.Crate);
        engine.Grid.SetTile(10, 7, TileType.Crate);
        engine.Grid.SetTile(10, 8, TileType.Crate);
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;

        engine.Player.Position = new Vector2f(7 * ts, 9 * ts - 24f);
        engine.Player.Facing = Direction.Right;
        engine.Player.IsGrounded = true;

        // Shoot 3 times: each shot destroys bottom box and gravity drops the remaining boxes down into line of fire!
        for (int shot = 0; shot < 3; shot++)
        {
            engine.Player.ShootCooldown = 0f;
            engine.Input.HandleKeyDown("AltLeft");
            engine.Update(0.016f);
            engine.Input.HandleKeyUp("AltLeft");
            for (int f = 0; f < 14; f++) engine.Update(0.016f);
        }

        Assert.Equal(TileType.Empty, engine.Grid.GetTile(10, 6));
        Assert.Equal(TileType.Empty, engine.Grid.GetTile(10, 7));
        Assert.Equal(TileType.Empty, engine.Grid.GetTile(10, 8));
    }

    [Fact]
    public void MazeFortress_DefeatingStageBoss_TriggersStageClearAndGeneratesLargerStage2()
    {
        var engine = new GameEngine("BOSS_STAGE_FLOW");
        Assert.True(engine.IsMazeModeActive);
        Assert.Equal(1, engine.CurrentStage);

        var stage1Maze = engine.ActiveMaze!;
        engine.Player.HasSpreadShot = true;
        engine.Player.HasRedKeycard = true;
        engine.Player.HasGreenKeycard = true;
        engine.Player.HasBlueKeycard = true;
        engine.Player.Score = 1200;

        // Step inside the 2x2 Boss Hangar -> Mecha-Titan spawns!
        var ch = stage1Maze.BossChamber;
        float entryX = ch.EntranceOnLeft ? ch.LeftPx + 32f : ch.RightPx - 48f;
        engine.Player.Position = new Vector2f(entryX, ch.FloorPx - 24f);
        engine.Update(0.016f);

        Assert.True(engine.ActiveBoss.IsActive, "Entering Maze Boss Hangar must spawn the Stage Boss.");
        Assert.Equal(1, engine.ActiveBoss.Stage);

        // Defeat the Stage 1 Boss (via final lethal shot)
        engine.ActiveBoss.Health = 1;
        engine.Projectiles[0].Spawn(
            new Vector2f(engine.ActiveBoss.Position.X + 20f, engine.ActiveBoss.Position.Y + 40f),
            new Vector2f(200f, 0f),
            damage: 2,
            fromPlayer: true);
        engine.Update(0.016f);

        Assert.False(engine.ActiveBoss.IsActive);
        Assert.Equal(2, engine.CurrentStage);
        Assert.True(engine.StageClearTransitionTimer > 0f, "Defeating Maze Boss must open Stage Clear transition.");
        Assert.True(engine.Player.Score >= 1200 + 5000);

        // Render Stage Clear overlay without error
        engine.Render();

        // Pressing Enter advances immediately into freshly generated Stage 2 (7x5 = 35 rooms!)
        engine.Input.HandleKeyDown("Enter");
        engine.Update(0.016f);
        engine.Input.HandleKeyUp("Enter");

        Assert.Equal(0f, engine.StageClearTransitionTimer);
        Assert.NotNull(engine.ActiveMaze);
        Assert.Equal(2, engine.ActiveMaze!.StageNumber);
        Assert.Equal(9, engine.ActiveMaze.RoomCols);
        Assert.Equal(7, engine.ActiveMaze.RoomRows);
        Assert.Equal(137, engine.ActiveMaze.WidthTiles);
        Assert.True(engine.Player.HasSpreadShot, "Active powerups must carry over into Stage 2.");
        Assert.False(engine.Player.HasRedKeycard, "Keycards must reset for Stage 2's fresh fortress.");
        Assert.False(engine.Player.HasGreenKeycard);
        Assert.False(engine.Player.HasBlueKeycard);
    }

    [Fact]
    public void MazeFortress_RendersBlastDoorsKeycardsAndStageHudCleanly()
    {
        var theme = new DefaultTheme();
        var fb = new FrameBuffer();

        theme.DrawTile(fb, TileType.DoorRed, 16, 40, 1, 2);
        theme.DrawTile(fb, TileType.DoorGreen, 40, 40, 2, 2);
        theme.DrawTile(fb, TileType.DoorBlue, 64, 40, 3, 2);

        var kRed = new PickupItem(); kRed.Spawn(PickupType.KeycardRed, new Vector2f(16, 72));
        var kGrn = new PickupItem(); kGrn.Spawn(PickupType.KeycardGreen, new Vector2f(40, 72));
        var kBlu = new PickupItem(); kBlu.Spawn(PickupType.KeycardBlue, new Vector2f(64, 72));
        theme.DrawPickup(fb, in kRed, 16, 72);
        theme.DrawPickup(fb, in kGrn, 40, 72);
        theme.DrawPickup(fb, in kBlu, 64, 72);

        var player = new PlayerEntity(new Vector2f(100, 100)) { HasRedKeycard = true, HasBlueKeycard = true };
        GameRenderer.DrawMazeStageHud(fb, player, stageNumber: 2, hasActiveNotification: false);

        // Verify colored pixels rendered on blast door & keycard regions
        Assert.NotEqual(0u, fb.Pixels[48 * FrameBuffer.Width + 24]);
        Assert.NotEqual(0u, fb.Pixels[78 * FrameBuffer.Width + 22]);
        Assert.NotEqual(0u, fb.Pixels[24 * FrameBuffer.Width + 10]);
    }

    [Fact]
    public void MazeFortress_AllMonstersAndPickups_SpawnInClearSpaceWithoutOverlap()
    {
        var seeds = new[] { "FOO", "DUKE_CLEAN_1", "FORTRESS_99", "APOGEE_BASE" };
        int ts = PhysicsConstants.TileSize;

        foreach (string seed in seeds)
        {
            var maze = MazeFortressGenerator.Generate(seed, stageNumber: 1);

            TileType At(int c, int r) =>
                (uint)c < (uint)maze.WidthTiles && (uint)r < (uint)maze.HeightTiles
                    ? maze.Tiles[r * maze.WidthTiles + c]
                    : TileType.Border;

            foreach (var p in maze.PickupSpawns)
            {
                int pc = (int)MathF.Floor((p.Position.X + PickupItem.Width * 0.5f) / ts);
                int pr = (int)MathF.Floor((p.Position.Y + PickupItem.Height * 0.5f) / ts);
                Assert.False(AabbCollisionResolver.IsSolid(At(pc, pr)),
                    $"Seed '{seed}': Maze pickup {p.Type} spawned inside solid tile at ({pc},{pr}).");
            }

            foreach (var m in maze.MonsterSpawns)
            {
                float mh = m.Type == MonsterType.HeavyGuard ? 26f : (m.Type is MonsterType.HoverDrone or MonsterType.CeilingTurret ? 12f : 14f);
                float mw = m.Type == MonsterType.MechaHound ? 24f : (m.Type == MonsterType.HeavyGuard ? 16f : 14f);
                int minC = (int)MathF.Floor((m.Position.X + 1f) / ts);
                int maxC = (int)MathF.Floor((m.Position.X + mw - 1f) / ts);
                int minR = (int)MathF.Floor((m.Position.Y + 1f) / ts);
                int maxR = (int)MathF.Floor((m.Position.Y + mh - 1f) / ts);

                for (int c = minC; c <= maxC; c++)
                {
                    for (int r = minR; r <= maxR; r++)
                    {
                        Assert.False(AabbCollisionResolver.IsSolid(At(c, r)),
                            $"Seed '{seed}': Maze monster {m.Type} overlapped solid tile at ({c},{r}).");
                    }
                }
            }
        }
    }

    [Fact]
    public void AggressiveShooters_PatrolDroidHoverDroneTurretAndHeavyGuard_AimAndFireAtPlayer()
    {
        var grid = new TileGrid(new WorldGenerator("AGGRESSIVE_SHOOT_TEST"));
        for (int c = 1; c <= 20; c++)
        {
            for (int r = 1; r < 18; r++) grid.SetTile(c, r, TileType.Empty);
            grid.SetTile(c, 18, TileType.Solid);
        }

        // 1. PatrolDroid spots same-tier player and fires toward them
        var droid = new MonsterEntity();
        droid.Spawn(0, MonsterType.PatrolDroid, new Vector2f(10 * 16f, 18 * 16f - 14f), platformY: 18 * 16f);
        droid.ActionTimer = 0.01f;
        droid.Update(0.02f, grid, new Vector2f(14 * 16f, 18 * 16f - 24f), out bool droidShot, out _, out var droidVel, out _);
        Assert.True(droidShot, "PatrolDroid must shoot aggressively when player is nearby on same tier.");
        Assert.True(droidVel.X > 150f);

        // 2. HoverDrone fires strictly horizontally (NO diagonal monster shots)
        var drone = new MonsterEntity();
        drone.Spawn(1, MonsterType.HoverDrone, new Vector2f(10 * 16f, 8 * 16f));
        drone.ActionTimer = 0.01f;
        drone.Update(0.02f, grid, new Vector2f(14 * 16f, 12 * 16f), out bool droneShot, out _, out var droneVel, out _);
        Assert.True(droneShot, "HoverDrone must shoot aggressively toward nearby player.");
        Assert.True(droneVel.X > 150f);
        Assert.Equal(0f, droneVel.Y);

        // 3. CeilingTurret fires strictly straight downward (NO diagonal monster shots)
        var turret = new MonsterEntity();
        turret.Spawn(2, MonsterType.CeilingTurret, new Vector2f(10 * 16f, 2 * 16f));
        turret.ActionTimer = 0.01f;
        turret.Update(0.02f, grid, new Vector2f(13 * 16f, 8 * 16f), out bool turretShot, out _, out var turretVel, out _);
        Assert.True(turretShot);
        Assert.Equal(0f, turretVel.X);
        Assert.True(turretVel.Y > 150f);

        // 4. Boss HP is 50% larger (150 base, +40 per stage)
        Assert.Equal(150, BossEntity.CalculateMaxHealth(1));
        Assert.Equal(190, BossEntity.CalculateMaxHealth(2));
    }

    [Fact]
    public void MazeBossRoom_DoesNotRenderHorizontalEnergyFireWallBarrier()
    {
        var fb = new FrameBuffer();
        uint bgColor = EgaPalette.GetRgba(EgaColorIndex.Blue);
        var camera = new Camera2D();

        for (int themeIdx = 0; themeIdx < ThemeRegistry.AllThemes.Length; themeIdx++)
        {
            var assets = ThemeRegistry.AllThemes[themeIdx].Assets;
            var boss = new BossEntity();
            boss.SpawnInMazeChamber(
                stage: 1,
                chamberLeftX: 0f,
                chamberRightX: 300f,
                floorY: 180f,
                spriteWidth: assets.BossSprites![0].Width,
                spriteHeight: assets.BossSprites[0].Height,
                isFloating: assets.ZeroGravity,
                spawnOnRightSide: true);
            Assert.True(boss.IsInMazeChamber);

            fb.Clear(EgaColorIndex.Blue);

            GameRenderer.DrawBoss(fb, assets, boss, camera);

            // Boss sprite sits at x <= chamberRightX - 20; RightBarrierX is at x=296.
            // In Maze Boss Rooms (enclosed by solid walls), no vertical fire/energy barrier may be drawn at x=296.
            int barrierX = camera.WorldToScreenX(boss.RightBarrierX);
            for (int y = 24; y <= 160; y += 8)
            {
                Assert.Equal(bgColor, fb.Pixels[y * FrameBuffer.Width + barrierX]);
            }
        }
    }

    [Fact]
    public void TabMinimap_IsLiveDoomStyle_AllowsMovementAndShoot_AndWallsOverrideMarkers()
    {
        var engine = new GameEngine("MINIMAP_TEST_SEED");
        Assert.True(engine.IsMazeModeActive);
        Assert.False(engine.IsMinimapOpen);
        Assert.False(engine.IsPaused);

        // Press TAB -> opens live minimap WITHOUT pausing gameplay!
        engine.Input.HandleKeyDown("Tab");
        engine.Update(0.016f);
        engine.Input.HandleKeyUp("Tab");
        Assert.True(engine.IsMinimapOpen);
        Assert.False(engine.IsPaused);

        // While minimap is open, BOTH movement and shooting work live (Doom-style!)
        var startPos = engine.Player.Position;
        engine.Input.HandleKeyDown("ArrowRight");
        engine.Input.HandleKeyDown("AltLeft");
        engine.Update(0.10f);
        engine.Input.HandleKeyUp("ArrowRight");
        engine.Input.HandleKeyUp("AltLeft");
        Assert.True(engine.Player.Position.X > startPos.X, "Player must be able to move while live minimap is open.");
        Assert.True(engine.Player.WalkAnimPhase > 0f, "Continuous WalkAnimPhase must advance smoothly while moving.");
        bool firedProjectile = false;
        for (int p = 0; p < engine.Projectiles.Length; p++)
        {
            if (engine.Projectiles[p].IsActive && engine.Projectiles[p].FromPlayer) { firedProjectile = true; break; }
        }
        Assert.True(firedProjectile, "Player must be able to shoot while live minimap is open.");

        // Render minimap and verify solid floors underneath every uncollected keycard stay DarkGray (never erased!)
        engine.Render();
        Assert.Equal(EgaPalette.GetRgba(EgaColorIndex.BrightCyan), engine.FrameBuffer.Pixels[18 * FrameBuffer.Width + 10]);

        var maze = engine.ActiveMaze!;
        int scale = Math.Max(1, Math.Min(304 / Math.Max(1, maze.WidthTiles), 128 / Math.Max(1, maze.HeightTiles)));
        int originX = 8 + (304 - maze.WidthTiles * scale) / 2;
        int originY = 33 + (128 - maze.HeightTiles * scale) / 2;
        int ts = PhysicsConstants.TileSize;
        uint darkGray = EgaPalette.GetRgba(EgaColorIndex.DarkGray);
        foreach (var sp in maze.PickupSpawns)
        {
            if (sp.Collected) continue;
            if (sp.Type is not (PickupType.KeycardRed or PickupType.KeycardGreen or PickupType.KeycardBlue)) continue;
            int kc = (int)MathF.Floor((sp.Position.X + PickupItem.Width * 0.5f) / ts);
            int kr = (int)MathF.Floor((sp.Position.Y + PickupItem.Height * 0.5f) / ts);
            if (engine.Grid.GetTile(kc, kr + 1) is TileType.Solid or TileType.Border)
            {
                int floorPx = originX + kc * scale;
                int floorPy = originY + (kr + 1) * scale;
                uint pixel = engine.FrameBuffer.Pixels[floorPy * FrameBuffer.Width + floorPx];
                Assert.True(pixel == darkGray || (pixel != EgaPalette.GetRgba(EgaColorIndex.BrightRed)
                    && pixel != EgaPalette.GetRgba(EgaColorIndex.BrightGreen)
                    && pixel != EgaPalette.GetRgba(EgaColorIndex.BrightCyan)),
                    "Keycard marker on minimap must never overwrite the solid floor beneath it.");
            }
        }

        Assert.True(GameRenderer.IsMinimapPowerup(PickupType.RapidFire));
        Assert.True(GameRenderer.IsMinimapPowerup(PickupType.SpreadShot));
        Assert.True(GameRenderer.IsMinimapPowerup(PickupType.Invulnerability));
        Assert.False(GameRenderer.IsMinimapPowerup(PickupType.BlueGem));
        Assert.False(GameRenderer.IsMinimapPowerup(PickupType.RedRuby));
        Assert.False(GameRenderer.IsMinimapPowerup(PickupType.GoldCartridge));
        Assert.False(GameRenderer.IsMinimapPowerup(PickupType.MedKit));

        // Verify maze generates shootable crates containing visible powerup loot
        Assert.True(maze.CrateLoot.Count > 0, "Maze stages should hide visible powerups inside shootable crates.");

        // Press TAB again -> closes minimap
        engine.Input.HandleKeyDown("Tab");
        engine.Update(0.016f);
        engine.Input.HandleKeyUp("Tab");
        Assert.False(engine.IsMinimapOpen);
        Assert.False(engine.IsPaused);

        // On non-staged themes (Polar & Nature), TAB does NOT open minimap or pause
        foreach (int nonStaged in new[] { 4, 5 })
        {
            engine.SetTheme(nonStaged);
            Assert.False(engine.IsMazeModeActive);
            engine.Input.HandleKeyDown("Tab");
            engine.Update(0.016f);
            engine.Input.HandleKeyUp("Tab");
            Assert.False(engine.IsMinimapOpen);
            Assert.False(engine.IsPaused);
        }
    }

    [Fact]
    public void StagedThemeCheckpoint_SavesAtStageStart_RestoresAfterDeathOrReload_AndResetsViaResetProgress()
    {
        var engine = new GameEngine("CHECKPOINT_SEED");
        engine.SetTheme(0); // Duke (staged)

        // Simulate reaching Stage 4 with stage-start score 32,000
        engine.EnterMazeStage(4, preservePlayerProgress: false, checkpointScore: 32000);
        Assert.Equal(4, engine.CurrentStage);
        Assert.Equal(32000, engine.Player.Score);
        var cp = engine.GetThemeCheckpoint(0);
        Assert.Equal(4, cp.Stage);
        Assert.Equal(32000, cp.Score);

        // Player earns +2500 pts during Stage 4, then DIES -> respawn returns to Stage 4 with saved stage-start score 32,000!
        engine.Player.Score += 2500;
        Assert.Equal(34500, engine.Player.Score);
        engine.Player.Health = 0;
        engine.Update(0.016f);
        Assert.True(engine.IsGameOver);

        engine.Input.HandleKeyDown("Enter");
        engine.Update(0.016f);
        engine.Input.HandleKeyUp("Enter");
        Assert.False(engine.IsGameOver);
        Assert.Equal(4, engine.CurrentStage);
        Assert.Equal(4, engine.ActiveMaze!.StageNumber);
        Assert.Equal(32000, engine.Player.Score);

        // Switching to Polar (endless) and back to Duke restores Duke Stage 4 / 32,000!
        engine.SetTheme(4);
        Assert.False(engine.IsMazeModeActive);
        Assert.Equal(0, engine.Player.Score);
        engine.SetTheme(0);
        Assert.True(engine.IsMazeModeActive);
        Assert.Equal(4, engine.CurrentStage);
        Assert.Equal(32000, engine.Player.Score);

        // Simulating fresh browser session reload restores Duke Stage 4 / 32,000 via LoadThemeCheckpoint!
        var reloaded = new GameEngine("CHECKPOINT_SEED");
        reloaded.LoadThemeCheckpoint(0, cp.Stage, cp.Score);
        reloaded.ApplySavedCheckpointForCurrentTheme();
        Assert.Equal(4, reloaded.CurrentStage);
        Assert.Equal(32000, reloaded.Player.Score);

        // Clicking Reset clears saved progress back to Stage 1 / Score 0!
        reloaded.ResetCurrentThemeProgress();
        Assert.Equal(1, reloaded.CurrentStage);
        Assert.Equal(0, reloaded.Player.Score);
        Assert.Equal(1, reloaded.GetThemeCheckpoint(0).Stage);
        Assert.Equal(0, reloaded.GetThemeCheckpoint(0).Score);
    }
}
