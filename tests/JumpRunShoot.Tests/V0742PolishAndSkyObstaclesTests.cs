using System;
using System.IO;
using JumpRunShoot.Engine.Core;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Input;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.Themes;
using JumpRunShoot.Engine.World;
using Xunit;

namespace JumpRunShoot.Tests;

public class V0742PolishAndSkyObstaclesTests
{
    [Fact]
    public void InputManager_UnifiedControls_BindsOnlyArrowsCtrlAltShiftP()
    {
        var input = new InputManager();

        // Unified active bindings must work
        Assert.True(input.HandleKeyDown("ArrowLeft"));
        Assert.True(input.HandleKeyDown("ArrowRight"));
        Assert.True(input.HandleKeyDown("ArrowUp"));
        Assert.True(input.HandleKeyDown("ArrowDown"));
        Assert.True(input.HandleKeyDown("ControlLeft"));
        Assert.True(input.HandleKeyDown("ControlRight"));
        Assert.True(input.HandleKeyDown("AltLeft"));
        Assert.True(input.HandleKeyDown("AltRight"));
        Assert.True(input.HandleKeyDown("ShiftLeft"));
        Assert.True(input.HandleKeyDown("ShiftRight"));
        Assert.True(input.HandleKeyDown("KeyP"));

        // Legacy/removed bindings must NOT trigger gameplay actions
        Assert.False(input.HandleKeyDown("KeyW"));
        Assert.False(input.HandleKeyDown("KeyA"));
        Assert.False(input.HandleKeyDown("KeyS"));
        Assert.False(input.HandleKeyDown("KeyD"));
        Assert.False(input.HandleKeyDown("Space"));
        Assert.False(input.HandleKeyDown("KeyZ"));
        Assert.False(input.HandleKeyDown("KeyX"));
        Assert.False(input.HandleKeyDown("KeyJ"));
        Assert.False(input.HandleKeyDown("KeyK"));

        input.Reset();
        input.HandleKeyDown("KeyW");
        input.HandleKeyDown("Space");
        input.HandleKeyDown("KeyX");
        input.AdvanceFrame();

        Assert.False(input.IsDown(GameAction.MoveUp));
        Assert.False(input.IsDown(GameAction.Jump));
        Assert.False(input.IsDown(GameAction.Shoot));
    }

    [Fact]
    public void CheatPopup_OpensOnActivateCheats_PausesSimulation_RendersAndDismissesOnEnter()
    {
        var engine = new GameEngine("DUKE");
        int ts = PhysicsConstants.TileSize;
        for (int c = 2; c <= 12; c++)
        {
            for (int r = 18; r < 24; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 24, TileType.Solid);
        }
        engine.ActiveMaze?.MonsterSpawns.Clear();
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;
        engine.Player.Position = new Vector2f(4 * ts, 24 * ts - 24f);
        engine.Player.IsGrounded = true;

        engine.ActivateCheats(showPopup: true);

        Assert.True(engine.CheatsEnabled);
        Assert.True(engine.IsCheatPopupOpen);

        float startX = engine.Player.Position.X;

        // While cheat popup is open, movement inputs must not advance the player
        engine.Input.HandleKeyDown("ArrowRight");
        for (int f = 0; f < 10; f++) engine.Update(0.016f);
        Assert.Equal(startX, engine.Player.Position.X);

        // Rendering draws the cheat overlay box cleanly
        engine.Render();
        uint centerOverlayPixel = engine.FrameBuffer.Pixels[100 * FrameBuffer.Width + 160];
        Assert.NotEqual(0u, centerOverlayPixel);

        // Pressing Enter dismisses the cheat popup and resumes simulation
        engine.Input.HandleKeyDown("Enter");
        engine.Update(0.016f);
        engine.Input.HandleKeyUp("Enter");

        Assert.False(engine.IsCheatPopupOpen);
        for (int f = 0; f < 15; f++) engine.Update(0.016f);
        Assert.True(engine.Player.Position.X > startX, "Player should resume moving once Enter closes the cheat popup.");
    }

    [Fact]
    public void WorldGenerator_GeneratesSkyBulkheadsAndCrateGates_BlockingCeilingCheese()
    {
        var gen = new WorldGenerator("ANTI_SKY_CHEESE_2026");

        int bulkheadSolidTilesInTopSky = 0;
        int partitionCrateColumns = 0;

        for (int chunkIdx = 2; chunkIdx <= 20; chunkIdx++)
        {
            var chunk = gen.GenerateChunk(chunkIdx);

            // Count solid ceiling bulkhead tiles spanning rows 1..7 (blocking top-ceiling flight)
            for (int c = 2; c < TileChunk.ChunkWidth - 2; c++)
            {
                if (chunk.GetTile(c, 1) == TileType.Solid &&
                    chunk.GetTile(c, 4) == TileType.Solid &&
                    chunk.GetTile(c, 7) == TileType.Solid)
                {
                    bulkheadSolidTilesInTopSky++;
                }
            }

            // Every 4th chunk (chunkIdx % 4 == 3) should have a vertical partition gate with shootable crates
            if (chunkIdx % 4 == 3)
            {
                for (int c = 4; c < TileChunk.ChunkWidth - 4; c++)
                {
                    int solidAbove = 0;
                    int cratesInCol = 0;
                    for (int r = 1; r < TileChunk.ChunkHeight - 4; r++)
                    {
                        var t = chunk.GetTile(c, r);
                        if (t == TileType.Solid) solidAbove++;
                        if (t == TileType.Crate) cratesInCol++;
                    }
                    if (solidAbove >= 6 && cratesInCol >= 2)
                    {
                        partitionCrateColumns++;
                    }
                }
            }
        }

        Assert.True(bulkheadSolidTilesInTopSky >= 8,
            $"Expected overhead sky bulkheads descending through rows 1..10 across chunks 2..20, found only {bulkheadSolidTilesInTopSky}.");
        Assert.True(partitionCrateColumns >= 3,
            $"Expected vertical partition crate gates on every 4th chunk, found only {partitionCrateColumns}.");
    }

    [Fact]
    public void HoverDrone_TracksPlayerVerticallyWhenAlerted_AndStagBeetleChargesAtEagerSpeed()
    {
        var grid = new TileGrid(new WorldGenerator("MONSTER_AI_V0742"));
        // Clear open arena
        for (int c = 2; c <= 18; c++)
        {
            for (int r = 2; r < 24; r++) grid.SetTile(c, r, TileType.Empty);
            grid.SetTile(c, 24, TileType.Solid);
        }

        // 1. Alerted HoverDrone drifts vertically toward a higher flying player
        var drone = new MonsterEntity();
        drone.Spawn(10, MonsterType.HoverDrone, new Vector2f(10 * 16f, 12 * 16f));
        float initialY = drone.Position.Y;
        var highPlayerPos = new Vector2f(10 * 16f - 48f, 5 * 16f);

        for (int f = 0; f < 30; f++)
        {
            drone.Update(0.016f, grid, highPlayerPos, out _, out _, out _, out _, isGravityMode: false, heavyGuardMeleeOnly: false);
        }

        Assert.True(drone.Position.Y < initialY - 6f,
            $"Expected alerted HoverDrone to track player vertically upward (startY={initialY:F1}, endY={drone.Position.Y:F1}).");

        // 2. Nature Stag Beetle charges melee-only at eager 74 px/s when player is on the same level
        var stag = new MonsterEntity();
        stag.Spawn(11, MonsterType.HeavyGuard, new Vector2f(14 * 16f, 24 * 16f - 26f), platformY: 24 * 16f);
        var groundPlayerPos = new Vector2f(8 * 16f, 24 * 16f - 24f);

        bool fired = false;
        for (int f = 0; f < 10; f++)
        {
            stag.Update(0.016f, grid, groundPlayerPos, out bool wantsToShoot, out _, out _, out _, isGravityMode: true, heavyGuardMeleeOnly: true);
            if (wantsToShoot) fired = true;
        }

        Assert.False(fired, "Nature Stag Beetle must stay melee-only and never shoot projectiles.");
        Assert.Equal(-74.0f, stag.Velocity.X, precision: 2);
    }

    [Fact]
    public void AllOverhauledThemes_HaveSculptedArtAndNatureDeathEffectRenders()
    {
        // Forest now has a bow-release player_shoot frame loaded cleanly
        var forest = new ForestHunterTheme();
        Assert.NotNull(forest.Assets.PlayerShoot);
        Assert.Equal(24, forest.Assets.PlayerShoot!.Width);
        Assert.Equal(24, forest.Assets.PlayerShoot.Height);

        // Underwater zero-gravity swimmer stays compact (1-cell-tall inside 24x24 for 1-cell tunnels);
        // Space Shmup starfighter uses its dedicated multi-size 30x22 sprite in open deep space
        var underwaterIdle = ThemeRegistry.AllThemes[2].Assets.PlayerIdle;
        Assert.Equal(24, underwaterIdle.Width);
        Assert.Equal(24, underwaterIdle.Height);
        for (int x = 0; x < 24; x++)
        {
            Assert.Equal(EgaSprite.Transparent, underwaterIdle.Pixels[0 * 24 + x]);
        }
        var spaceIdle = ThemeRegistry.AllThemes[3].Assets.PlayerIdle;
        Assert.Equal(30, spaceIdle.Width);
        Assert.Equal(22, spaceIdle.Height);

        // Nature Garden themed leaf/petal death FX renders visibly
        var nature = new NatureGardenTheme();
        var fb = new FrameBuffer();
        var deathFx = new DeathEffect
        {
            IsActive = true,
            MonsterType = MonsterType.HeavyGuard,
            Position = new Vector2f(100, 80),
            Width = 24,
            Height = 26,
            Facing = Direction.Right,
            Timer = 0.25f,
            Duration = 0.45f
        };
        nature.DrawDeathEffect(fb, in deathFx, 100, 80);

        int nonZeroPixels = 0;
        for (int i = 0; i < fb.Pixels.Length; i++)
        {
            if (fb.Pixels[i] != 0u) nonZeroPixels++;
        }
        Assert.True(nonZeroPixels >= 20, $"Nature death effect should render visible petals/leaves (found {nonZeroPixels} pixels).");
    }
}
