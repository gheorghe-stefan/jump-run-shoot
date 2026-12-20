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
        Assert.Equal(30, assets.PlayerButterfly[0].Height);
        Assert.NotNull(assets.PlayerMetamorphosis);
        Assert.Equal(2, assets.PlayerMetamorphosis!.Length);
        Assert.Equal(30, assets.PlayerMetamorphosis[0].Height);
        Assert.NotNull(assets.CeilingProjectile);
        Assert.NotNull(assets.PiercingPlasmaBadge);
    }

    [Fact]
    public void NatureGarden_ButterflyAtFiveToEightHealth_CaterpillarAtOneToFourHealth_WithMetamorphosisTransitions()
    {
        var engine = new GameEngine("NATURE_MORPH_TEST");
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;

        // Switching to Nature at full health (8) starts directly as a flying Butterfly (gravity OFF)
        engine.SetTheme(5);
        Assert.Equal(PlayerEntity.MaxHealth, engine.Player.Health);
        Assert.True(engine.Player.IsButterflyForm, "Nature theme at 8 lives must start in Butterfly form");
        Assert.True(engine.Player.IsFlying, "Butterfly form must have flight enabled (gravity OFF)");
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

        // Taking damage across 8 -> 7 -> 6 -> 5 must KEEP Butterfly form (5..8 lives under Butterfly!)
        for (int expectedHp = 7; expectedHp >= 5; expectedHp--)
        {
            engine.Player.InvulnerabilityTimer = 0.0f;
            engine.Player.TakeDamage(1);
            Assert.Equal(expectedHp, engine.Player.Health);
            engine.Update(0.016f);

            Assert.True(engine.Player.IsButterflyForm, $"Player with {expectedHp} lives must remain in Butterfly form");
            Assert.True(engine.Player.IsFlying, $"Butterfly form with {expectedHp} lives must keep flight enabled");
            Assert.False(engine.Player.IsLowProfile);
            Assert.Equal(0.0f, engine.Player.MetamorphosisTimer);
        }

        // Taking the 5th life (5 -> 4) triggers Butterfly -> Caterpillar metamorphosis & turns gravity ON!
        engine.Player.InvulnerabilityTimer = 0.0f;
        engine.Player.TakeDamage(1);
        Assert.Equal(4, engine.Player.Health);
        engine.Update(0.016f);

        Assert.False(engine.Player.IsButterflyForm, "Dropping to 4 lives in Nature theme must morph to Caterpillar form");
        Assert.False(engine.Player.IsFlying, "Caterpillar form must turn gravity ON (flight OFF)");
        Assert.True(engine.Player.IsLowProfile, "Caterpillar form must use 1-cell-high low-profile hitbox");
        Assert.Equal(PlayerEntity.LowProfileBoxHeight, engine.Player.BoundingBox.Height);
        Assert.True(engine.Player.MetamorphosisTimer > 0.0f, "Transition from Butterfly to Caterpillar must trigger metamorphosis animation");
        Assert.False(engine.Player.MetamorphosisToButterfly);

        // Wait for metamorphosis animation to finish
        for (int f = 0; f < 50; f++) engine.Update(0.016f);
        Assert.Equal(0.0f, engine.Player.MetamorphosisTimer);

        // Collect a MedKit resting at floor level (platformTop - 14 = Position.Y + 10) to heal from 4 -> 5 lives!
        engine.Pickups[0].Spawn(PickupType.MedKit, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 10));
        engine.Update(0.016f);

        Assert.Equal(5, engine.Player.Health);
        Assert.True(engine.Player.IsButterflyForm, "Healing from 4 -> 5 lives must transform Caterpillar back into Butterfly");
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

        // Put player in Caterpillar mode (4 lives) on the left, Stag Beetle (HeavyGuard) on the right facing away initially
        engine.Player.TakeDamage(4);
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

    [Fact]
    public void NatureGarden_TwoWideCaterpillar_BridgesAcrossOneCellGapBetweenBoxes_WithoutFallingIn()
    {
        var engine = new GameEngine("CATERPILLAR_BRIDGE_1CELL");
        engine.SetHorizontalEndlessMode();
        engine.SetTheme(5);
        int ts = PhysicsConstants.TileSize;

        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;
        for (int i = 0; i < engine.Pickups.Length; i++) engine.Pickups[i].IsActive = false;

        // Build elevated box deck at row 22 with a 1-cell hole at col 7 (boxes at cols 3..6 and 8..10),
        // followed by a 2-cell gap at cols 11..12, above solid floor at row 26
        for (int c = 2; c <= 16; c++)
        {
            for (int r = 16; r < 26; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 26, TileType.Solid);
            engine.Grid.SetTile(c, 27, TileType.Solid);
        }
        for (int c = 3; c <= 6; c++) engine.Grid.SetTile(c, 22, TileType.Crate);
        // col 7 row 22 = Empty (1-cell hole between crates!)
        for (int c = 8; c <= 10; c++) engine.Grid.SetTile(c, 22, TileType.Crate);

        // Switch to Caterpillar mode (4 lives, gravity ON) standing on col 5 crate (feet at row 22 * 16 = 352)
        engine.Player.TakeDamage(4);
        engine.Player.InvulnerabilityTimer = 0.0f;
        engine.Player.Position = new Vector2f(5 * ts, 22 * ts - 24f);
        engine.Player.IsGrounded = true;
        engine.Update(0.016f);

        // Walk right across the 1-cell hole at col 7 onto col 9!
        engine.Input.HandleKeyDown("ArrowRight");
        bool crossedHole = false;
        for (int f = 0; f < 65; f++)
        {
            engine.Update(0.016f);
            float feetY = engine.Player.BoundingBox.Y + engine.Player.BoundingBox.Height;
            if (engine.Player.Position.X <= 9 * ts)
            {
                Assert.True(feetY <= 22 * ts + 0.5f,
                    $"2-wide Caterpillar fell into 1-cell hole at X={engine.Player.Position.X:F1}, feetY={feetY:F1} (crate top={22 * ts})!");
            }
            if (engine.Player.Position.X >= 8.5f * ts)
            {
                crossedHole = true;
                break;
            }
        }
        Assert.True(crossedHole, $"Caterpillar should walk smoothly right across 1-cell hole (reached X={engine.Player.Position.X:F1})");

        // Continue walking into the 2-cell wide drop-off (cols 11..12) -> MUST fall down with gravity!
        for (int f = 0; f < 60; f++) engine.Update(0.016f);
        float finalFeetY = engine.Player.BoundingBox.Y + engine.Player.BoundingBox.Height;
        Assert.True(finalFeetY > 23 * ts, $"Caterpillar should still fall into >= 2-cell gaps (feetY={finalFeetY:F1})");
    }

    [Fact]
    public void NatureGarden_CaterpillarJumpSprite_FormsInvertedVArch_WhileIdleSitsFlat()
    {
        var theme = new NatureGardenTheme();
        var jump = theme.Assets.PlayerJump;
        var idle = theme.Assets.PlayerIdle;

        static int TopOpaqueY(EgaSprite sp, int xMin, int xMax)
        {
            int minY = sp.Height;
            for (int y = 0; y < sp.Height; y++)
                for (int x = xMin; x <= xMax; x++)
                    if (sp.Pixels[y * sp.Width + x] != EgaSprite.Transparent)
                        minY = Math.Min(minY, y);
            return minY;
        }

        // In jump sprite (Λ / A-without-crossbar shape), the middle columns arch strictly higher than the left/right ends!
        int jumpMidTop = TopOpaqueY(jump, 12, 19);
        int jumpLeftTop = TopOpaqueY(jump, 4, 9);
        int jumpRightTop = TopOpaqueY(jump, 22, 27);
        int idleMidTop = TopOpaqueY(idle, 12, 19);

        Assert.True(jumpMidTop <= jumpLeftTop - 3, $"Jump arch middle (y={jumpMidTop}) should bend sharply higher than tail end (y={jumpLeftTop})");
        Assert.True(jumpMidTop <= jumpRightTop - 2, $"Jump arch middle (y={jumpMidTop}) should bend higher than front end (y={jumpRightTop})");
        Assert.True(jumpMidTop <= idleMidTop - 3, $"Jump arch middle (y={jumpMidTop}) should peak noticeably higher than flat idle middle (y={idleMidTop})");
    }

    [Fact]
    public void NatureGarden_HasDedicatedSeamlessLoopingBgmWavOnDisk()
    {
        var theme = new NatureGardenTheme();
        Assert.Equal("audio/bgm_nature.wav", theme.BgmTrack);

        string repoRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string wavPath = System.IO.Path.Combine(repoRoot, "wwwroot", "audio", "bgm_nature.wav");
        Assert.True(System.IO.File.Exists(wavPath), $"Expected Nature BGM track at {wavPath}");

        byte[] bytes = System.IO.File.ReadAllBytes(wavPath);
        Assert.True(bytes.Length > 44);
        Assert.Equal((byte)'R', bytes[0]);
        Assert.Equal((byte)'I', bytes[1]);
        Assert.Equal((byte)'F', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);

        short channels = BitConverter.ToInt16(bytes, 22);
        int sampleRate = BitConverter.ToInt32(bytes, 24);
        short bitsPerSample = BitConverter.ToInt16(bytes, 34);
        Assert.Equal(2, channels);
        Assert.Equal(44100, sampleRate);
        Assert.Equal(16, bitsPerSample);

        // Verify seamless loop seam: first stereo frame vs last stereo frame have near-zero amplitude jump
        short firstL = BitConverter.ToInt16(bytes, 44);
        short firstR = BitConverter.ToInt16(bytes, 46);
        short lastL = BitConverter.ToInt16(bytes, bytes.Length - 4);
        short lastR = BitConverter.ToInt16(bytes, bytes.Length - 2);
        Assert.True(Math.Abs(firstL - lastL) <= 32, $"Loop seam left channel click detected: first={firstL}, last={lastL}");
        Assert.True(Math.Abs(firstR - lastR) <= 32, $"Loop seam right channel click detected: first={firstR}, last={lastR}");
    }

    [Fact]
    public void NatureGarden_TwoWideCaterpillar_DescendsOneCellStairShaft_WithCrawlingAnimation()
    {
        var engine = new GameEngine("CATERPILLAR_STAIR_DESCENT");
        engine.SetTheme(5);
        int ts = PhysicsConstants.TileSize;

        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;
        for (int i = 0; i < engine.Pickups.Length; i++) engine.Pickups[i].IsActive = false;

        // Build solid elevated floor at row 20 (cols 2..12) with a 1-cell ladder shaft at col 6 (rows 20..24)
        // leading down to a solid lower floor at row 25!
        for (int c = 2; c <= 12; c++)
        {
            for (int r = 15; r < 25; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 20, TileType.Solid);
            engine.Grid.SetTile(c, 25, TileType.Solid);
            engine.Grid.SetTile(c, 26, TileType.Solid);
        }
        for (int r = 20; r <= 24; r++)
        {
            engine.Grid.SetTile(6, r, TileType.Ladder);
        }

        // Enter Caterpillar mode (4 lives, 2-wide grounded hitbox) standing directly over the 1-cell ladder at col 6
        engine.Player.TakeDamage(4);
        engine.Player.InvulnerabilityTimer = 0.0f;
        engine.Player.Position = new Vector2f(6 * ts, 20 * ts - 24f);
        engine.Player.IsGrounded = true;
        engine.Update(0.016f);

        Assert.False(engine.Player.IsButterflyForm);
        Assert.True(engine.Player.UsesWideCaterpillarBox, "Standing Caterpillar must keep 2-wide hitbox");

        // Pressing Down over the 1-cell stair shaft lets the 2-wide Caterpillar curl onto the stair and crawl down!
        engine.Input.HandleKeyDown("ArrowDown");
        bool enteredClimb = false;
        bool advancedClimbAnim = false;
        FrameBuffer? climbDownFb = null;

        for (int f = 0; f < 65; f++)
        {
            engine.Update(0.016f);
            if (engine.Player.IsClimbing && engine.Player.State == PlayerState.Climbing)
            {
                enteredClimb = true;
                if (engine.Player.ClimbAnimTimer > 0.1f)
                {
                    advancedClimbAnim = true;
                    if (climbDownFb == null)
                    {
                        climbDownFb = new FrameBuffer();
                        engine.CurrentTheme.DrawPlayer(climbDownFb, engine.Player, 40, 40);
                    }
                }
            }
            if (engine.Player.Position.Y + 24f >= 25 * ts - 0.5f) break;
        }
        engine.Input.HandleKeyUp("ArrowDown");

        Assert.True(enteredClimb, "Pressing Down on a 1-cell stair must switch Caterpillar into Climbing state.");
        Assert.True(advancedClimbAnim, "Descending the 1-cell stair must animate ClimbAnimTimer.");
        float finalFeetY = engine.Player.Position.Y + 24f;
        Assert.True(finalFeetY >= 24.8f * ts,
            $"Caterpillar must descend all the way down the 1-cell stair to row 25 (reached feetY={finalFeetY:F1}, target={25 * ts}).");

        // Verify descending crawl visual differs from ascending crawl visual (head-down vs head-up crawl on stair)
        Assert.NotNull(climbDownFb);
        var climbUpPlayer = new PlayerEntity(new Vector2f(40, 40))
        {
            IsLowProfile = true,
            IsClimbing = true,
            State = PlayerState.Climbing,
            ClimbAnimTimer = 0.15f
        };
        var climbUpFb = new FrameBuffer();
        engine.CurrentTheme.DrawPlayer(climbUpFb, climbUpPlayer, 40, 40);
        Assert.NotEqual(climbUpFb.Pixels, climbDownFb!.Pixels);
    }

    [Fact]
    public void NatureGarden_Butterfly_SqueezesThroughOneCellHorizontalTunnel_TucksWings_AndMorphsSafelyInsideTunnel()
    {
        var engine = new GameEngine("BUTTERFLY_1CELL_TUNNEL");
        engine.SetTheme(5);
        int ts = PhysicsConstants.TileSize;

        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;
        for (int i = 0; i < engine.Pickups.Length; i++) engine.Pickups[i].IsActive = false;

        // Build a 1-cell-high horizontal tunnel at row 21 across cols 6..10
        // (Solid ceiling at row 20, Empty tunnel at row 21 with a shootable Crate at col 8, Solid floor at row 22)
        for (int c = 2; c <= 14; c++)
        {
            for (int r = 16; r <= 24; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 22, TileType.Solid);
            engine.Grid.SetTile(c, 23, TileType.Solid);
        }
        for (int c = 6; c <= 10; c++)
        {
            engine.Grid.SetTile(c, 20, TileType.Solid);
        }
        engine.Grid.SetTile(8, 21, TileType.Crate);

        // Butterfly at full health (8 lives), aligned vertically with the 1-cell tunnel at row 21
        Assert.True(engine.Player.IsButterflyForm);
        Assert.True(engine.Player.IsFlying);
        Assert.True(engine.Player.UsesCompactFlightBox, "Flying Butterfly must use 1-cell compact flight hitbox.");
        Assert.Equal(PlayerEntity.CompactFlightBoxHeight, engine.Player.BoundingBox.Height);

        engine.Player.Position = new Vector2f(4 * ts, 21 * ts - 3f);

        // Fly right and shoot the crate inside the 1-cell tunnel!
        engine.Input.HandleKeyDown("ArrowRight");
        engine.Input.HandleKeyDown("AltLeft");
        bool squeezedInsideTunnel = false;
        bool reachedExit = false;

        for (int f = 0; f < 90; f++)
        {
            engine.Update(0.016f);
            if (engine.Player.Position.X >= 6.5f * ts && engine.Player.Position.X <= 9.5f * ts && engine.Player.IsSqueezingInTunnel)
            {
                squeezedInsideTunnel = true;
            }
            if (engine.Player.Position.X >= 11 * ts)
            {
                reachedExit = true;
                break;
            }
        }
        engine.Input.HandleKeyUp("ArrowRight");
        engine.Input.HandleKeyUp("AltLeft");

        Assert.Equal(TileType.Empty, engine.Grid.GetTile(8, 21));
        Assert.True(squeezedInsideTunnel, "Butterfly should detect squeezing inside a 1-cell tunnel and tuck its wings.");
        Assert.True(reachedExit, $"Butterfly must fly cleanly all the way through the 1-cell tunnel (reached X={engine.Player.Position.X:F1}).");

        // Morphing Butterfly -> Caterpillar while inside the 1-cell tunnel must keep Caterpillar cleanly inside row 21!
        engine.Player.Position = new Vector2f(8 * ts, 21 * ts - 3f);
        engine.Player.TakeDamage(4); // 8 -> 4 lives -> morphs into Caterpillar!
        engine.Update(0.016f);

        Assert.False(engine.Player.IsButterflyForm);
        Assert.True(engine.Player.IsLowProfile);
        var catBox = engine.Player.BoundingBox;
        Assert.True(catBox.Y >= 21 * ts - 0.5f, $"Morphed Caterpillar head clipped into ceiling (top={catBox.Y:F1}, tunnelTop={21 * ts}).");
        Assert.True(catBox.Y + catBox.Height <= 22 * ts + 0.5f, $"Morphed Caterpillar feet clipped into floor (bot={catBox.Y + catBox.Height:F1}, floor={22 * ts}).");
    }

    [Fact]
    public void NatureGarden_CaterpillarIdleWalkAndJumpSprites_AreAllTwoCellsWide()
    {
        var assets = new NatureGardenTheme().Assets;

        static int OpaqueSpanWidth(EgaSprite sp)
        {
            int minX = sp.Width, maxX = -1;
            for (int y = 0; y < sp.Height; y++)
                for (int x = 0; x < sp.Width; x++)
                    if (sp.Pixels[y * sp.Width + x] != EgaSprite.Transparent)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                    }
            return maxX >= minX ? (maxX - minX + 1) : 0;
        }

        Assert.True(OpaqueSpanWidth(assets.PlayerIdle) >= 22, $"Caterpillar idle must span 2 cells wide (was {OpaqueSpanWidth(assets.PlayerIdle)}px).");
        for (int i = 0; i < assets.PlayerWalk.Length; i++)
        {
            Assert.True(OpaqueSpanWidth(assets.PlayerWalk[i]) >= 22, $"Caterpillar walk_{i} must span 2 cells wide (was {OpaqueSpanWidth(assets.PlayerWalk[i])}px).");
        }
        Assert.True(OpaqueSpanWidth(assets.PlayerJump) >= 22, $"Caterpillar jump must span 2 cells wide (was {OpaqueSpanWidth(assets.PlayerJump)}px).");
    }
}
