using JumpRunShoot.Engine.Core;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.Themes;
using JumpRunShoot.Engine.World;
using Xunit;

namespace JumpRunShoot.Tests;

public class PickupOverhaulTests
{
    [Fact]
    public void Tier1ChargePickup_TenCellsHealDamagedPlayer_AndTriggerShieldBurstAtFullHealth()
    {
        var engine = new GameEngine("CHARGE_HEAL_TEST");
        engine.SetTheme(5); // Nature theme (verify 4->5 HP heals back into Butterfly!)
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;

        // Drop to 4 HP (Caterpillar mode)
        engine.Player.TakeDamage(4);
        engine.Player.InvulnerabilityTimer = 0f;
        engine.Update(0.016f);
        Assert.Equal(4, engine.Player.Health);
        Assert.False(engine.Player.IsButterflyForm);

        // Collect 9 Tier-1 charge cells -> Charge reaches 9/10, still 4 HP
        for (int k = 0; k < 9; k++)
        {
            engine.Pickups[0].Spawn(PickupType.BlueGem, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 14));
            engine.Update(0.016f);
        }
        Assert.Equal(9, engine.Player.EnergyCharge);
        Assert.Equal(4, engine.Player.Health);

        // 10th cell fills charge -> resets to 0, restores +1 HP (4 -> 5), and triggers Butterfly metamorphosis!
        engine.Pickups[0].Spawn(PickupType.BlueGem, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 14));
        engine.Update(0.016f);
        Assert.Equal(0, engine.Player.EnergyCharge);
        Assert.Equal(5, engine.Player.Health);
        Assert.True(engine.Player.IsButterflyForm, "Charge-to-Heal from 4->5 in Nature must restore Butterfly flight!");

        // At MaxHealth (8), filling 10/10 triggers a 5-second Overcharge Shield Burst!
        engine.Player.Health = PlayerEntity.MaxHealth;
        engine.Player.InvulnerabilityPowerupTimer = 0f;
        for (int k = 0; k < 10; k++)
        {
            engine.Pickups[0].Spawn(PickupType.BlueGem, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 8));
            engine.Update(0.016f);
        }
        Assert.Equal(0, engine.Player.EnergyCharge);
        Assert.True(engine.Player.InvulnerabilityPowerupTimer >= 4.5f, "Full-health Overcharge must grant +5s Shield Burst.");
    }

    [Fact]
    public void Tier2ArmorPickup_ProtectsHealthAndAllPowerupsOnHit_CapsAtTwoWithChargeOverflow()
    {
        var engine = new GameEngine("ARMOR_PIP_TEST");
        engine.SetTheme(1); // Forest
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;

        engine.Player.HasSpreadShot = true;
        engine.Player.HasPiercingPlasma = true;
        engine.Player.HasRapidFire = true;
        engine.Player.HasHighJumpBoots = true;
        int startHp = engine.Player.Health;

        // Collect 2 Armor Pips -> reaches MaxArmorPips (2)
        engine.Pickups[0].Spawn(PickupType.RedRuby, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 10));
        engine.Update(0.016f);
        Assert.Equal(1, engine.Player.ArmorPips);

        engine.Pickups[0].Spawn(PickupType.RedRuby, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 10));
        engine.Update(0.016f);
        Assert.Equal(2, engine.Player.ArmorPips);

        // 3rd Armor Pip at cap (2/2) converts into +2 EnergyCharge instead of going to waste
        engine.Pickups[0].Spawn(PickupType.RedRuby, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 10));
        engine.Update(0.016f);
        Assert.Equal(2, engine.Player.ArmorPips);
        Assert.Equal(2, engine.Player.EnergyCharge);

        // Taking a hit consumes 1 Armor Pip and preserves Health + ALL active powerups!
        engine.Player.InvulnerabilityTimer = 0f;
        engine.Player.TakeDamage(2);
        Assert.Equal(1, engine.Player.ArmorPips);
        Assert.Equal(startHp, engine.Player.Health);
        Assert.True(engine.Player.LastHitAbsorbedByArmor);
        Assert.True(engine.Player.HasSpreadShot);
        Assert.True(engine.Player.HasPiercingPlasma);
        Assert.True(engine.Player.HasRapidFire);
        Assert.True(engine.Player.HasHighJumpBoots);

        // Second hit consumes last Armor Pip and STILL saves Health + Powerups!
        engine.Player.InvulnerabilityTimer = 0f;
        engine.Player.TakeDamage(2);
        Assert.Equal(0, engine.Player.ArmorPips);
        Assert.Equal(startHp, engine.Player.Health);
        Assert.True(engine.Player.HasSpreadShot);

        // Third hit with 0 Armor Pips deals normal damage and clears powerups
        engine.Player.InvulnerabilityTimer = 0f;
        engine.Player.TakeDamage(1);
        Assert.Equal(startHp - 1, engine.Player.Health);
        Assert.False(engine.Player.HasSpreadShot);
    }

    [Fact]
    public void Tier3RelicPickup_IsCollectableAndActivatedByKeyZ_KillingScreenFoesAndCrates_OrGrantsUpgradeWhenQuiet()
    {
        var engine = new GameEngine("RELIC_SHOCKWAVE_TEST");
        engine.SetTheme(1); // Forest
        int ts = PhysicsConstants.TileSize;
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;
        for (int i = 0; i < engine.Pickups.Length; i++) engine.Pickups[i].IsActive = false;

        for (int c = 2; c <= 18; c++)
        {
            for (int r = 16; r < 24; r++) engine.Grid.SetTile(c, r, TileType.Empty);
            engine.Grid.SetTile(c, 24, TileType.Solid);
        }

        engine.Player.Position = new Vector2f(8 * ts, 24 * ts - 24f);
        engine.Player.IsGrounded = true;

        // Place nearby monster (60px away), on-screen monster (180px away), distant monster (340px away), and nearby crate (32px away)
        engine.Monsters[0].Spawn(0, MonsterType.HeavyGuard, new Vector2f(8 * ts + 60f, 24 * ts - 26f), platformY: 24 * ts);
        engine.Monsters[1].Spawn(1, MonsterType.PatrolDroid, new Vector2f(8 * ts + 340f, 24 * ts - 14f), platformY: 24 * ts);
        engine.Grid.SetTile(10, 23, TileType.Crate);

        // 1. Grab Tier-3 Relic -> collected into ScreenNukeCharges (does NOT fire automatically!)
        engine.Pickups[0].Spawn(PickupType.GoldCartridge, new Vector2f(engine.Player.Position.X + 2, engine.Player.Position.Y + 10));
        engine.Update(0.016f);

        Assert.Equal(1, engine.Player.ScreenNukeCharges);
        Assert.Equal(0f, engine.ShockwaveTimer);
        Assert.True(engine.Monsters[0].IsActive, "Collected relic must wait for player to press [Z].");
        Assert.Equal(TileType.Crate, engine.Grid.GetTile(10, 23));

        // 2. Press [Z] -> triggers shockwave, blasts nearby HeavyGuard & Crate, spares distant PatrolDroid!
        engine.Input.HandleKeyDown("KeyZ");
        engine.Update(0.016f);
        engine.Input.HandleKeyUp("KeyZ");

        Assert.Equal(0, engine.Player.ScreenNukeCharges);
        Assert.True(engine.ShockwaveTimer > 0f, "Pressing [Z] must trigger expanding shockwave ring FX.");
        Assert.False(engine.Monsters[0].IsActive, "On-screen monster must be blasted by Relic shockwave.");
        Assert.True(engine.Monsters[1].IsActive, "Distant monster beyond blast radius should remain untouched.");
        Assert.Equal(TileType.Empty, engine.Grid.GetTile(10, 23));

        // Render shockwave ring & HUD with armor pips + energy charge cleanly
        engine.Player.ArmorPips = 2;
        engine.Player.EnergyCharge = 5;
        engine.Player.ScreenNukeCharges = 1;
        engine.Render();

        // 3. Collect and activate with [Z] in a quiet area (no nearby foes) -> grants a missing powerup upgrade!
        engine.Monsters[1].IsActive = false;
        engine.Player.HasSpreadShot = false;
        engine.Input.HandleKeyDown("KeyZ");
        engine.Update(0.016f);
        engine.Input.HandleKeyUp("KeyZ");

        Assert.True(engine.Player.HasSpreadShot, "Relic activated with no enemies nearby must grant a missing powerup upgrade.");
    }

    [Fact]
    public void ShootableCrate_WithHiddenPowerup_RendersVisibleLootAndReleasesPickupWhenShot()
    {
        var engine = new GameEngine("CRATE_LOOT_TEST");
        engine.SetTheme(4); // Polar Adventure
        int ts = PhysicsConstants.TileSize;
        for (int i = 0; i < engine.Monsters.Length; i++) engine.Monsters[i].IsActive = false;
        for (int i = 0; i < engine.Pickups.Length; i++) engine.Pickups[i].IsActive = false;

        engine.Grid.SetTile(12, 23, TileType.Crate);
        engine.Grid.SetTile(12, 24, TileType.Solid);
        engine.SetCrateLoot(12, 23, PickupType.SpreadShot);
        Assert.True(engine.TryGetCrateLoot(12, 23, out var peek) && peek == PickupType.SpreadShot);

        engine.Camera.SnapTo(new Vector2f(12 * ts, 23 * ts));
        engine.Render(); // Must draw visible powerup overlay inside crate without error

        engine.DestroyCrate(12, 23);
        Assert.Equal(TileType.Empty, engine.Grid.GetTile(12, 23));
        Assert.False(engine.TryGetCrateLoot(12, 23, out _));

        bool foundSpreadPickup = false;
        for (int i = 0; i < engine.Pickups.Length; i++)
        {
            if (engine.Pickups[i].IsActive && engine.Pickups[i].Type == PickupType.SpreadShot)
            {
                foundSpreadPickup = true;
                break;
            }
        }
        Assert.True(foundSpreadPickup, "Shooting a loot crate must release its visible powerup as a grabbable pickup.");
    }

    [Fact]
    public void InvulnerabilityHud_DrawsCleanFrameWithoutCornerRedRectArtifact_AndStageBannerFitsCleanly()
    {
        var engine = new GameEngine("POLAR_CORNER_TEST");
        engine.SetTheme(4); // Polar Adventure
        engine.EnterMazeStage(2, preservePlayerProgress: true);
        Assert.True(engine.ActiveNotification.Text.Length * 8 + 16 <= 310,
            $"Stage banner '{engine.ActiveNotification.Text}' overflows 310px banner width!");

        // Draw HUD onto a bright-cyan playfield with invulnerability shield active
        var fb = new FrameBuffer();
        fb.Clear(EgaColorIndex.BrightCyan);
        engine.Player.InvulnerabilityPowerupTimer = 4.0f;

        GameRenderer.DrawHud(fb, engine.CurrentTheme.Assets, engine.Player, "VICTORAS", 60);

        // Interior lower corners (inside the 2px viewport frame) must remain unobstructed (no 16x8 red/black corner rect!)
        uint brightCyan = EgaPalette.GetRgba(EgaColorIndex.BrightCyan);
        Assert.Equal(brightCyan, fb.Pixels[195 * FrameBuffer.Width + 6]);
        Assert.Equal(brightCyan, fb.Pixels[195 * FrameBuffer.Width + 312]);
        Assert.Equal(brightCyan, fb.Pixels[20 * FrameBuffer.Width + 6]);
    }
}
