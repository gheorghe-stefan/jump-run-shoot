using System;
using System.Collections.Generic;
using JumpRunShoot.Engine.Core;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;
using Xunit;

namespace JumpRunShoot.Tests;

public class SpaceShmupModeTests
{
    [Fact]
    public void SpaceInvadersTheme_EntersMajorStrykerHorizontalShmup_With4WayViewportMovement()
    {
        var engine = new GameEngine("SPACE_SHMUP_MOVE");
        engine.SetTheme(3); // Space Invaders

        Assert.True(engine.IsSpaceShmupActive);
        Assert.False(engine.IsMazeModeActive);
        Assert.Equal(Direction.Right, engine.Player.Facing);
        Assert.Equal(1, engine.Player.SpaceWeaponTier);

        float startScreenX = engine.Player.Position.X - engine.Camera.X;
        float startY = engine.Player.Position.Y;

        // Move Up + Right
        engine.Input.HandleKeyDown("ArrowUp");
        engine.Input.HandleKeyDown("ArrowRight");
        for (int f = 0; f < 15; f++) engine.Update(1f / 60f);
        engine.Input.HandleKeyUp("ArrowUp");
        engine.Input.HandleKeyUp("ArrowRight");

        float afterUpRightScreenX = engine.Player.Position.X - engine.Camera.X;
        Assert.True(engine.Camera.X > 0f, "Deep-space starfield must continuously scroll right.");
        Assert.True(afterUpRightScreenX > startScreenX + 10f, "Ship must move right within viewport.");
        Assert.True(engine.Player.Position.Y < startY - 10f, "Ship must move up within viewport.");
        Assert.Equal(Direction.Right, engine.Player.Facing);

        // Move Down + Left: stays clamped strictly inside viewport and keeps facing Right!
        engine.Input.HandleKeyDown("ArrowDown");
        engine.Input.HandleKeyDown("ArrowLeft");
        for (int f = 0; f < 120; f++) engine.Update(1f / 60f);
        engine.Input.HandleKeyUp("ArrowDown");
        engine.Input.HandleKeyUp("ArrowLeft");

        float clampedScreenX = engine.Player.Position.X - engine.Camera.X;
        Assert.True(clampedScreenX >= 3.5f && clampedScreenX <= 295f);
        Assert.True(engine.Player.Position.Y >= GameEngine.SpacePlayfieldMinY - 0.1f);
        Assert.True(engine.Player.Position.Y <= GameEngine.SpacePlayfieldMaxY + 0.1f);
        Assert.Equal(Direction.Right, engine.Player.Facing);
    }

    [Fact]
    public void SpaceShmup_WeaponUpgradesComposeFromTier1ToTier4_AndResetOnTakingHpDamage()
    {
        var engine = new GameEngine("SPACE_SHMUP_WEAPONS");
        engine.SetTheme(3);

        List<Projectile> FireAndCollect()
        {
            for (int i = 0; i < engine.Projectiles.Length; i++) engine.Projectiles[i].IsActive = false;
            engine.Player.ShootCooldown = 0f;
            engine.Input.HandleKeyDown("AltLeft");
            engine.Update(1f / 60f);
            engine.Input.HandleKeyUp("AltLeft");

            var list = new List<Projectile>();
            for (int i = 0; i < engine.Projectiles.Length; i++)
            {
                if (engine.Projectiles[i].IsActive && engine.Projectiles[i].FromPlayer)
                    list.Add(engine.Projectiles[i]);
            }
            return list;
        }

        // Tier 1: Single forward laser
        var t1 = FireAndCollect();
        Assert.Single(t1);
        Assert.True(t1[0].Velocity.X > 200f && MathF.Abs(t1[0].Velocity.Y) < 1f);

        // Collect 1st weapon upgrade -> Tier 2 (Dual Parallel Lasers)
        engine.Pickups[0].Spawn(PickupType.SpreadShot, engine.Player.Position);
        engine.Update(1f / 60f);
        Assert.Equal(2, engine.Player.SpaceWeaponTier);
        var t2 = FireAndCollect();
        Assert.Equal(2, t2.Count);
        Assert.All(t2, p => Assert.True(MathF.Abs(p.Velocity.Y) < 1f));

        // Collect 2nd weapon upgrade -> Tier 3 (Triple Spread: straight + up/down diagonals)
        engine.Pickups[0].Spawn(PickupType.SpreadShot, engine.Player.Position);
        engine.Update(1f / 60f);
        Assert.Equal(3, engine.Player.SpaceWeaponTier);
        var t3 = FireAndCollect();
        Assert.Equal(3, t3.Count);
        Assert.Contains(t3, p => p.Velocity.Y < -40f);
        Assert.Contains(t3, p => p.Velocity.Y > 40f);

        // Collect 3rd weapon upgrade -> Tier 4 (Mega Piercing Plasma Orb + Dual + Diagonals = 5 shots!)
        engine.Pickups[0].Spawn(PickupType.SpreadShot, engine.Player.Position);
        engine.Update(1f / 60f);
        Assert.Equal(4, engine.Player.SpaceWeaponTier);
        var t4 = FireAndCollect();
        Assert.Equal(5, t4.Count);
        Assert.Contains(t4, p => p.IsMegaShot && p.Piercing && p.Damage >= 2);

        // RapidFire composes cleanly on top of Tier 4
        engine.Pickups[0].Spawn(PickupType.RapidFire, engine.Player.Position);
        engine.Update(1f / 60f);
        Assert.True(engine.Player.HasRapidFire);
        Assert.Equal(4, engine.Player.SpaceWeaponTier);

        // Armor pip absorbs a hit and PROTECTS all weapon upgrades!
        engine.Player.ArmorPips = 1;
        engine.Player.TakeDamage(1);
        Assert.True(engine.Player.LastHitAbsorbedByArmor);
        Assert.Equal(4, engine.Player.SpaceWeaponTier);
        Assert.True(engine.Player.HasRapidFire);

        // Losing actual HP (when no armor remains) resets ALL weapon upgrades back to Tier 1!
        engine.Player.InvulnerabilityTimer = 0f;
        engine.Player.TakeDamage(1);
        Assert.Equal(1, engine.Player.SpaceWeaponTier);
        Assert.False(engine.Player.HasRapidFire);
        Assert.False(engine.Player.HasSpreadShot);
        Assert.False(engine.Player.HasPiercingPlasma);
    }

    [Fact]
    public void SpaceShmup_SpawnsAll5EnemyShipTypes_Meteors_NoIrrelevantPickups_AndStageBoss()
    {
        var engine = new GameEngine("SPACE_SHMUP_WAVES");
        engine.SetTheme(3);
        engine.Player.IsGodMode = true;

        var seenShipTypes = new HashSet<MonsterType>();
        bool sawMeteor = false;
        bool sawDiagonalEnemyShot = false;
        bool sawStraightEnemyShot = false;

        // Simulate full Stage 1 duration (~44s) until Boss spawns
        for (int frame = 0; frame < 45 * 60; frame++)
        {
            engine.Update(1f / 60f);

            for (int i = 0; i < engine.Monsters.Length; i++)
            {
                if (engine.Monsters[i].IsActive)
                {
                    seenShipTypes.Add(engine.Monsters[i].Type);
                }
            }

            for (int i = 0; i < engine.Meteors.Length; i++)
            {
                if (engine.Meteors[i].IsActive) sawMeteor = true;
            }

            for (int i = 0; i < engine.Projectiles.Length; i++)
            {
                if (engine.Projectiles[i].IsActive && !engine.Projectiles[i].FromPlayer)
                {
                    if (MathF.Abs(engine.Projectiles[i].Velocity.Y) > 10f) sawDiagonalEnemyShot = true;
                    else sawStraightEnemyShot = true;
                }
            }

            // Irrelevant pickups (HighJumpBoots, ItemMagnet, Keycards) must NEVER spawn in Space Shmup
            for (int i = 0; i < engine.Pickups.Length; i++)
            {
                if (!engine.Pickups[i].IsActive) continue;
                Assert.NotEqual(PickupType.HighJumpBoots, engine.Pickups[i].Type);
                Assert.NotEqual(PickupType.ItemMagnet, engine.Pickups[i].Type);
                Assert.NotEqual(PickupType.KeycardRed, engine.Pickups[i].Type);
                Assert.NotEqual(PickupType.KeycardGreen, engine.Pickups[i].Type);
                Assert.NotEqual(PickupType.KeycardBlue, engine.Pickups[i].Type);
            }

            if (engine.SpaceBossSpawned && engine.ActiveBoss.IsActive)
            {
                break;
            }
        }

        Assert.Equal(5, seenShipTypes.Count);
        Assert.True(sawMeteor, "Space Shmup must spawn incoming meteor obstacles.");
        Assert.True(sawStraightEnemyShot, "Enemy spaceships must fire straight laser shots.");
        Assert.True(sawDiagonalEnemyShot, "Enemy spaceships must fire diagonal/aimed plasma shots.");
        Assert.True(engine.SpaceBossSpawned && engine.ActiveBoss.IsActive, "Stage Boss must arrive after wave sequence.");
        Assert.True(engine.ActiveBoss.IsSpaceShmupBoss);

        // Render frame cleanly (verifies meteor, ship, boss, and Space Shmup HUD rendering)
        engine.Render();

        // Defeating the Stage Boss advances to Stage 2 and persists stage checkpoint!
        for (int i = 0; i < engine.Projectiles.Length; i++) engine.Projectiles[i].IsActive = false;
        engine.ActiveBoss.SpawnInSpaceShmup(1, engine.Camera.X, 148f, 78f);
        engine.ActiveBoss.Position = new Vector2f(engine.Camera.X + 160f, 52f);
        engine.ActiveBoss.Health = 1;
        engine.SpawnProjectile(
            new Vector2f(engine.ActiveBoss.Position.X + 8f, engine.ActiveBoss.Position.Y + 36f),
            new Vector2f(280f, 0f),
            damage: 2,
            fromPlayer: true);
        engine.Update(1f / 60f);

        Assert.False(engine.ActiveBoss.IsActive);
        Assert.Equal(2, engine.CurrentStage);
        Assert.True(engine.StageClearTransitionTimer > 0f);
        Assert.Equal(2, engine.GetThemeCheckpoint(3).Stage);
    }

    [Fact]
    public void SpaceShmup_RevampedMultiSizeAssets_LoadedCleanlyFromDisk()
    {
        var assets = JumpRunShoot.Engine.Themes.SpaceInvadersTheme.StaticAssets;
        Assert.True(assets.MonstersFaceLeftNatively);

        // Multi-size pure flying enemy ships (escalating dimensions)
        Assert.Equal(20, assets.PatrolDroid[0].Width);
        Assert.Equal(14, assets.PatrolDroid[0].Height);
        Assert.Equal(24, assets.HoverDrone[0].Width);
        Assert.Equal(16, assets.HoverDrone[0].Height);
        Assert.Equal(24, assets.CeilingTurret[0].Width);
        Assert.Equal(24, assets.CeilingTurret[0].Height);
        Assert.Equal(32, assets.MechaHound[0].Width);
        Assert.Equal(22, assets.MechaHound[0].Height);
        Assert.Equal(42, assets.HeavyGuard[0].Width);
        Assert.Equal(30, assets.HeavyGuard[0].Height);

        // 3 multi-size rugged asteroid/meteor pairs
        Assert.NotNull(assets.MeteorSmall);
        Assert.NotNull(assets.MeteorMedium);
        Assert.NotNull(assets.MeteorLarge);
        Assert.Equal(16, assets.MeteorSmall![0].Width);
        Assert.Equal(26, assets.MeteorMedium![0].Width);
        Assert.Equal(36, assets.MeteorLarge![0].Width);

        // Giant Mothership Flagship Boss (148x78)
        Assert.NotNull(assets.BossSprites);
        Assert.Equal(4, assets.BossSprites!.Length);
        Assert.Equal(148, assets.BossSprites[0].Width);
        Assert.Equal(78, assets.BossSprites[0].Height);
    }
}
