using System;
using JumpRunShoot.Engine.Audio;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Input;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.World;

namespace JumpRunShoot.Engine.Core;

public sealed partial class GameEngine
{
    public const float SpaceScrollSpeed = 56.0f;
    public const float SpacePlayfieldMinY = 2.0f;
    public const float SpacePlayfieldMaxY = 160.0f; // 184px viewport minus 24px sprite height

    public bool IsSpaceShmupActive { get; private set; }
    public readonly MeteorObstacle[] Meteors = new MeteorObstacle[24];
    public float SpaceStageTimer { get; private set; }
    public float SpaceStageDuration => 42.0f + Math.Min(3, Math.Max(0, CurrentStage - 1)) * 6.0f;
    public float SpaceStageProgress => Math.Clamp(SpaceStageTimer / MathF.Max(1.0f, SpaceStageDuration), 0f, 1f);
    public bool SpaceBossSpawned { get; private set; }

    private DeterministicRandom _spaceRng = new("SPACE");
    private float _spaceWaveCooldown;
    private float _spaceMeteorCooldown;
    private float _spaceSupplyCooldown;
    private int _spaceWaveCounter;

    /// <summary>
    /// Enters or advances a Major Stryker-style horizontal arcade shoot-'em-up stage for Space Invaders.
    /// Pure open deep space (no floor/walls/ladders), 4-way movement inside the viewport facing right,
    /// drifting meteors, 5 distinct alien spaceship types, composable weapon tiers (1..4), and a Stage Boss.
    /// </summary>
    public void EnterSpaceShmupStage(int stageNumber, bool preservePlayerProgress, int? checkpointScore = null)
    {
        int stage = Math.Max(1, stageNumber);
        CurrentStage = stage;
        IsSpaceShmupActive = true;
        ActiveMaze = null;
        IsMinimapOpen = false;
        Grid.ClearFiniteGrid();
        _populatedChunks.Clear();
        _activeMazeMonsterIndices.Clear();
        _activeMazePickupIndices.Clear();
        _crateContents.Clear();

        StageClearTransitionTimer = 0f;
        DeathSequenceTimer = 0f;
        ShockwaveTimer = 0f;
        _lockedDoorNotifyCooldown = 0f;

        for (int i = 0; i < Projectiles.Length; i++) Projectiles[i].IsActive = false;
        for (int i = 0; i < Monsters.Length; i++) Monsters[i].IsActive = false;
        for (int i = 0; i < Pickups.Length; i++) Pickups[i].IsActive = false;
        for (int i = 0; i < DeathEffects.Length; i++) DeathEffects[i].IsActive = false;
        for (int i = 0; i < Meteors.Length; i++) Meteors[i].IsActive = false;

        ActiveBoss.Reset();
        SpaceBossSpawned = false;
        SpaceStageTimer = 0f;
        _spaceRng = new DeterministicRandom($"{CurrentSeed}:SPACE_SHMUP:{stage}");
        _spaceWaveCooldown = 1.0f;
        _spaceMeteorCooldown = 1.4f;
        _spaceSupplyCooldown = 7.5f;
        _spaceWaveCounter = 0;

        Camera.SetPosition(0f, 0f);

        var startPos = new Vector2f(28.0f, 80.0f);
        if (preservePlayerProgress)
        {
            Player.Position = startPos;
            Player.Velocity = Vector2f.Zero;
            Player.Facing = Direction.Right;
            Player.IsGrounded = false;
            Player.IsClimbing = false;
            Player.IsClimbingDown = false;
            Player.IsCrouching = false;
            Player.ClearKeycards();
            Player.Health = Math.Min(PlayerEntity.MaxHealth, Math.Max(1, Player.Health + 2));
        }
        else
        {
            Player.Reset(startPos);
        }

        if (checkpointScore.HasValue)
        {
            Player.Score = Math.Max(0, checkpointScore.Value);
        }

        Player.IsFlying = true;
        Player.IsCompactFlight = true;
        Player.HasHighJumpBoots = false;
        Player.HasItemMagnet = false; // Magnet is dropped in Space Shmup (pickups drift toward player!)
        Player.Facing = Direction.Right;

        SaveCurrentThemeStageCheckpoint(stage, Player.Score);
        MaxDistanceX = Player.Position.X;
        MaxTileColumnReached = 0;

        ShowNotification($"STAGE {stage}: DEEP SPACE ASSAULT!", 2.8f, EgaColorIndex.BrightCyan);
    }

    private void ClearSpaceShmupState()
    {
        IsSpaceShmupActive = false;
        SpaceBossSpawned = false;
        SpaceStageTimer = 0f;
        for (int i = 0; i < Meteors.Length; i++) Meteors[i].IsActive = false;
    }

    private void UpdateSpaceShmup(float dt)
    {
        // 1. Continuous arcade horizontal starfield scroll
        float scrollDelta = SpaceScrollSpeed * dt;
        Camera.SetPosition(Camera.X + scrollDelta, 0f);

        // 2. Major Stryker 4-way player ship movement inside viewport (always facing right!)
        UpdateSpaceShmupPlayer(dt, scrollDelta);

        // 3. Shooting (composable Weapon Tiers 1..4 + Rapid Fire + Piercing Plasma)
        HandleSpaceShmupShooting();

        // 4. Deterministic Wave, Meteor, Supply Pod & Stage Boss Spawner
        UpdateSpaceShmupDirector(dt);

        // 5. Projectiles (Player lasers/spread/mega-orbs & Enemy straight/diagonal plasma)
        UpdateSpaceShmupProjectiles(dt);
        ResolveProjectileVsProjectileCollisions(dt);

        // 6. Drifting Meteors (obstacles & cover)
        UpdateSpaceShmupMeteors(dt);

        // 7. Drifting Powerups (no Magnet / HighJumpBoots / Keycards)
        UpdateSpaceShmupPickups(dt);

        // 8. 5 Enemy Spaceship Archetypes (straight, sine/aimed, twin-45°, fast diver, heavy spread cruiser)
        UpdateSpaceShmupMonsters(dt);

        // 9. Stage Boss (glides on right edge firing multi-way salvos)
        UpdateSpaceShmupBoss(dt);

        // 10. Active death explosion effects
        for (int i = 0; i < DeathEffects.Length; i++)
        {
            if (DeathEffects[i].IsActive)
            {
                DeathEffects[i].Timer += dt;
                if (DeathEffects[i].Timer >= DeathEffects[i].Duration)
                {
                    DeathEffects[i].IsActive = false;
                }
            }
        }
    }

    private void UpdateSpaceShmupPlayer(float dt, float scrollDelta)
    {
        var input = Input;
        Player.Facing = Direction.Right;
        Player.IsFlying = true;
        Player.IsCompactFlight = true;
        Player.IsGrounded = false;
        Player.IsClimbing = false;
        Player.IsClimbingDown = false;
        Player.IsCrouching = false;
        Player.HasItemMagnet = false;
        Player.HasHighJumpBoots = false;

        Player.AnimTimer += dt;
        if (Player.InvulnerabilityTimer > 0f)
        {
            Player.InvulnerabilityTimer = MathF.Max(0f, Player.InvulnerabilityTimer - dt);
        }
        if (Player.InvulnerabilityPowerupTimer > 0f)
        {
            Player.InvulnerabilityPowerupTimer = MathF.Max(0f, Player.InvulnerabilityPowerupTimer - dt);
        }
        if (Player.ShootCooldown > 0f)
        {
            Player.ShootCooldown = MathF.Max(0f, Player.ShootCooldown - dt);
        }
        if (Player.ShootAnimTimer > 0f)
        {
            Player.ShootAnimTimer = MathF.Max(0f, Player.ShootAnimTimer - dt);
        }

        float moveX = 0f;
        float moveY = 0f;
        if (input.IsDown(GameAction.MoveLeft)) moveX -= 1f;
        if (input.IsDown(GameAction.MoveRight)) moveX += 1f;
        if (input.IsDown(GameAction.MoveUp)) moveY -= 1f;
        if (input.IsDown(GameAction.MoveDown)) moveY += 1f;

        // Normalize diagonals so diagonal dodging isn't 1.41x faster
        if (moveX != 0f && moveY != 0f)
        {
            moveX *= 0.70710678f;
            moveY *= 0.70710678f;
        }

        bool isBoosting = input.IsDown(GameAction.Run);
        float shipSpeed = isBoosting ? 205.0f : 150.0f;

        Player.Velocity = new Vector2f(moveX * shipSpeed, moveY * shipSpeed);
        Player.Position.X += scrollDelta + Player.Velocity.X * dt;
        Player.Position.Y += Player.Velocity.Y * dt;

        // Clamp strictly inside the 320x184 visible space viewport (Major Stryker free 4-way dodging!)
        float minX = Camera.X + 4.0f;
        float maxX = Camera.X + Camera.ViewportWidth - 26.0f;
        Player.Position.X = Math.Clamp(Player.Position.X, minX, maxX);
        Player.Position.Y = Math.Clamp(Player.Position.Y, SpacePlayfieldMinY, SpacePlayfieldMaxY);

        bool moving = moveX != 0f || moveY != 0f;
        Player.State = moving ? PlayerState.Walking : PlayerState.Jumping;
        Player.WalkAnimPhase += dt * (isBoosting ? 12.0f : 8.5f);

        // Shoot request (hold autofire with RapidFire, tap or hold with steady cadence otherwise)
        bool wantsShoot = Player.HasRapidFire ? input.IsDown(GameAction.Shoot) : (input.JustPressed(GameAction.Shoot) || input.IsDown(GameAction.Shoot));
        if (wantsShoot && Player.ShootCooldown <= 0f)
        {
            Player.PendingShoot = true;
            Player.ShootCooldown = Player.HasRapidFire ? 0.115f : 0.21f;
            Player.ShootAnimTimer = PlayerEntity.ShootAnimDuration;
            TriggerAudio(AudioEvent.PlayerShoot);
        }
    }

    private void HandleSpaceShmupShooting()
    {
        if (!Player.PendingShoot) return;
        Player.PendingShoot = false;

        // Effective tier composes SpreadShot / SpaceWeaponTier cleanly (1..4)
        int tier = Math.Clamp(Player.SpaceWeaponTier, 1, PlayerEntity.MaxSpaceWeaponTier);
        if (Player.HasSpreadShot && tier < 3)
        {
            tier = 3;
        }

        bool piercing = Player.HasPiercingPlasma;
        int baseDmg = piercing ? 2 : 1;

        var box = Player.BoundingBox;
        float muzzleX = box.X + box.Width + 2.0f;
        float muzzleY = box.Y + box.Height * 0.5f - 2.0f;
        const float boltSpeed = 285.0f;

        switch (tier)
        {
            case 1:
                // Tier 1: Single crisp forward photon laser
                SpawnProjectile(new Vector2f(muzzleX, muzzleY), new Vector2f(boltSpeed, 0f), baseDmg, fromPlayer: true, piercing: piercing);
                break;

            case 2:
                // Tier 2: Twin parallel forward cannons
                SpawnProjectile(new Vector2f(muzzleX, muzzleY - 4.0f), new Vector2f(boltSpeed, 0f), baseDmg, fromPlayer: true, piercing: piercing);
                SpawnProjectile(new Vector2f(muzzleX, muzzleY + 4.0f), new Vector2f(boltSpeed, 0f), baseDmg, fromPlayer: true, piercing: piercing);
                break;

            case 3:
                // Tier 3: Triple Spread (0°, -25° up, +25° down)
                SpawnProjectile(new Vector2f(muzzleX, muzzleY), new Vector2f(boltSpeed, 0f), baseDmg, fromPlayer: true, piercing: piercing);
                SpawnProjectile(new Vector2f(muzzleX, muzzleY - 2.0f), new Vector2f(boltSpeed * 0.9063f, -boltSpeed * 0.4226f), baseDmg, fromPlayer: true, piercing: piercing);
                SpawnProjectile(new Vector2f(muzzleX, muzzleY + 2.0f), new Vector2f(boltSpeed * 0.9063f, boltSpeed * 0.4226f), baseDmg, fromPlayer: true, piercing: piercing);
                break;

            default:
                // Tier 4 (MAX): Big piercing Mega Plasma Orb down the center + twin parallel lasers + 32° diagonal wing bolts!
                int megaDmg = piercing ? 3 : 2;
                SpawnProjectile(new Vector2f(muzzleX + 2.0f, muzzleY - 1.0f), new Vector2f(boltSpeed + 15.0f, 0f), megaDmg, fromPlayer: true, piercing: true, isBossShot: false, isMegaShot: true);
                SpawnProjectile(new Vector2f(muzzleX, muzzleY - 6.0f), new Vector2f(boltSpeed, 0f), baseDmg, fromPlayer: true, piercing: piercing);
                SpawnProjectile(new Vector2f(muzzleX, muzzleY + 6.0f), new Vector2f(boltSpeed, 0f), baseDmg, fromPlayer: true, piercing: piercing);
                SpawnProjectile(new Vector2f(muzzleX, muzzleY - 3.0f), new Vector2f(boltSpeed * 0.848f, -boltSpeed * 0.530f), baseDmg, fromPlayer: true, piercing: piercing);
                SpawnProjectile(new Vector2f(muzzleX, muzzleY + 3.0f), new Vector2f(boltSpeed * 0.848f, boltSpeed * 0.530f), baseDmg, fromPlayer: true, piercing: piercing);
                break;
        }
    }

    private void UpdateSpaceShmupDirector(float dt)
    {
        float stagePace = MathF.Min(0.45f, (CurrentStage - 1) * 0.10f);

        if (!SpaceBossSpawned)
        {
            SpaceStageTimer += dt;

            // 1. Enemy Ship Waves (all 5 space alien archetypes!)
            _spaceWaveCooldown -= dt;
            if (_spaceWaveCooldown <= 0f)
            {
                SpawnSpaceEnemyWave();
                float minCd = MathF.Max(1.05f, 1.85f - stagePace);
                float maxCd = MathF.Max(1.55f, 2.55f - stagePace);
                _spaceWaveCooldown = minCd + _spaceRng.NextFloat() * (maxCd - minCd);
            }

            // 2. Incoming Meteor / Asteroid Obstacles (always leaves a wide safe dodge corridor!)
            _spaceMeteorCooldown -= dt;
            if (_spaceMeteorCooldown <= 0f)
            {
                SpawnSpaceMeteorCluster();
                float minM = MathF.Max(1.15f, 1.95f - stagePace * 0.7f);
                float maxM = MathF.Max(1.80f, 2.95f - stagePace * 0.7f);
                _spaceMeteorCooldown = minM + _spaceRng.NextFloat() * (maxM - minM);
            }

            // 3. Periodic Drifting Supply Pod (guarantees steady weapon upgrades & tactical pickups)
            _spaceSupplyCooldown -= dt;
            if (_spaceSupplyCooldown <= 0f)
            {
                float sy = 22.0f + _spaceRng.NextFloat() * 136.0f;
                SpawnSpacePowerup(new Vector2f(Camera.X + 324.0f, sy), preferWeaponUpgrade: true);
                _spaceSupplyCooldown = 8.5f;
            }

            // 4. Trigger Stage Boss when stage wave timer completes!
            if (SpaceStageTimer >= SpaceStageDuration)
            {
                SpaceBossSpawned = true;
                var bossSpr = CurrentTheme.Assets.BossSprites![0];
                ActiveBoss.SpawnInSpaceShmup(
                    CurrentStage,
                    Camera.X,
                    bossSpr.Width,
                    bossSpr.Height,
                    CurrentTheme.Assets.BossMuzzleOffsetX,
                    CurrentTheme.Assets.BossMuzzleOffsetY);

                ShowNotification($"WARNING! STAGE {CurrentStage} MOTHERSHIP!", 3.2f, EgaColorIndex.Yellow);
                TriggerAudio(AudioEvent.BossAppear);
            }
        }
        else if (ActiveBoss.IsActive)
        {
            // Keep boss fight exciting: occasional single meteor + periodic supply drop if player lost upgrades
            _spaceMeteorCooldown -= dt;
            if (_spaceMeteorCooldown <= 0f)
            {
                float my = 16.0f + _spaceRng.NextFloat() * 140.0f;
                SpawnSpaceMeteor(new Vector2f(Camera.X + 326.0f, my), isLarge: false, dropsPowerup: false);
                _spaceMeteorCooldown = 3.8f;
            }

            _spaceSupplyCooldown -= dt;
            if (_spaceSupplyCooldown <= 0f)
            {
                float sy = 24.0f + _spaceRng.NextFloat() * 132.0f;
                SpawnSpacePowerup(new Vector2f(Camera.X + 324.0f, sy), preferWeaponUpgrade: Player.SpaceWeaponTier < 3);
                _spaceSupplyCooldown = 13.5f;
            }
        }
    }

    private void SpawnSpaceEnemyWave()
    {
        _spaceWaveCounter++;
        int bonusHp = Math.Max(0, CurrentStage - 1);
        float spawnX = Camera.X + 324.0f;

        // Cycle/weight through all 5 distinct alien spaceship types so every stage showcases the full fleet!
        int pattern = _spaceWaveCounter <= 5
            ? (_spaceWaveCounter - 1) // First 5 waves introduce all 5 alien ship classes cleanly!
            : _spaceRng.NextInt(0, 5);

        switch (pattern)
        {
            case 0:
            {
                // 1. Scout Saucer Squadron (PatrolDroid): 2-3 staggered saucers flying straight left, firing straight bolts
                int count = 2 + (_spaceRng.NextBool(0.45f) ? 1 : 0);
                float baseY = 20.0f + _spaceRng.NextFloat() * 116.0f;
                float stepY = baseY > 92.0f ? -20.0f : 20.0f;
                for (int k = 0; k < count; k++)
                {
                    float y = Math.Clamp(baseY + k * stepY, 10.0f, 160.0f);
                    SpawnSpaceShip(MonsterType.PatrolDroid, new Vector2f(spawnX + k * 24.0f, y), bonusHp);
                }
                break;
            }
            case 1:
            {
                // 2. Flying UFO Sine-Wave Pair (HoverDrone): weaves smoothly up/down, firing aimed diagonal shots
                int count = 2;
                float baseY = 34.0f + _spaceRng.NextFloat() * 100.0f;
                for (int k = 0; k < count; k++)
                {
                    float y = Math.Clamp(baseY + (k == 1 ? (baseY > 86f ? -36f : 36f) : 0f), 20.0f, 154.0f);
                    SpawnSpaceShip(MonsterType.HoverDrone, new Vector2f(spawnX + k * 32.0f, y), bonusHp);
                }
                break;
            }
            case 2:
            {
                // 3. Orbital Defense Satellites (CeilingTurret): upper/lower lane cruisers firing twin 45° diagonals
                bool topLane = _spaceRng.NextBool(0.5f);
                float y1 = topLane ? (14.0f + _spaceRng.NextFloat() * 24.0f) : (136.0f + _spaceRng.NextFloat() * 24.0f);
                SpawnSpaceShip(MonsterType.CeilingTurret, new Vector2f(spawnX, y1), bonusHp);
                if (CurrentStage >= 2 || _spaceRng.NextBool(0.45f))
                {
                    float y2 = topLane ? (138.0f + _spaceRng.NextFloat() * 20.0f) : (16.0f + _spaceRng.NextFloat() * 22.0f);
                    SpawnSpaceShip(MonsterType.CeilingTurret, new Vector2f(spawnX + 26.0f, y2), bonusHp);
                }
                break;
            }
            case 3:
            {
                // 4. Fast Attack Interceptors (MechaHound): high-speed diagonal divers with rapid double bursts
                int count = CurrentStage >= 2 ? 2 : 1;
                for (int k = 0; k < count; k++)
                {
                    float y = 18.0f + _spaceRng.NextFloat() * 138.0f;
                    SpawnSpaceShip(MonsterType.MechaHound, new Vector2f(spawnX + k * 36.0f, y), bonusHp);
                }
                break;
            }
            default:
            {
                // 5. Armored Alien Dreadnought (HeavyGuard): tough mini-cruiser firing 3-way spread, guaranteed loot drop!
                float y = 26.0f + _spaceRng.NextFloat() * 110.0f;
                SpawnSpaceShip(MonsterType.HeavyGuard, new Vector2f(spawnX, y), bonusHp + 1);
                break;
            }
        }
    }

    private void SpawnSpaceShip(MonsterType type, Vector2f pos, int bonusHealth)
    {
        for (int i = 0; i < Monsters.Length; i++)
        {
            if (Monsters[i].IsActive) continue;
            Monsters[i].Spawn(i, type, pos, platformY: 0f);
            // Match exact multi-size Space Shmup alien vessel dimensions (no tile-grid constraint!)
            (Monsters[i].Width, Monsters[i].Height) = type switch
            {
                MonsterType.PatrolDroid => (20.0f, 14.0f),   // Agile Scout Fighter
                MonsterType.HoverDrone => (24.0f, 16.0f),    // Plasma UFO Saucer
                MonsterType.CeilingTurret => (24.0f, 24.0f), // Orbital Defense Ring Satellite
                MonsterType.MechaHound => (32.0f, 22.0f),    // Swept-Wing Fast Interceptor
                MonsterType.HeavyGuard => (42.0f, 30.0f),    // Massive Armored Dreadnought Cruiser
                _ => (20.0f, 14.0f)
            };
            // Store initial lane Y in PlatformY so sine-wave / lane-tracking AI stays centered cleanly
            Monsters[i].PlatformY = pos.Y;
            Monsters[i].Facing = Direction.Left;
            if (bonusHealth > 0)
            {
                Monsters[i].Health += bonusHealth;
                Monsters[i].MaxHealth += bonusHealth;
                Monsters[i].ScoreReward = MonsterEntity.CalculateScoreReward(Monsters[i].MaxHealth);
            }
            Monsters[i].ActionTimer = type switch
            {
                MonsterType.PatrolDroid => 0.75f + _spaceRng.NextFloat() * 0.45f,
                MonsterType.HoverDrone => 0.85f + _spaceRng.NextFloat() * 0.45f,
                MonsterType.CeilingTurret => 0.90f + _spaceRng.NextFloat() * 0.40f,
                MonsterType.MechaHound => 0.55f + _spaceRng.NextFloat() * 0.35f,
                MonsterType.HeavyGuard => 1.05f + _spaceRng.NextFloat() * 0.35f,
                _ => 1.0f
            };
            break;
        }
    }

    private void SpawnSpaceMeteorCluster()
    {
        // Reserve a guaranteed 56px vertical safe corridor so meteors are ALWAYS dodgeable!
        float safeLaneY = 20.0f + _spaceRng.NextFloat() * 108.0f;
        int count = _spaceRng.NextBool(0.45f) ? 2 : 1;

        for (int k = 0; k < count; k++)
        {
            float sizeRoll = _spaceRng.NextFloat();
            MeteorSize size = sizeRoll < 0.42f ? MeteorSize.Small : (sizeRoll < 0.78f ? MeteorSize.Medium : MeteorSize.Large);
            float h = size == MeteorSize.Large ? 34.0f : (size == MeteorSize.Medium ? 24.0f : 16.0f);
            float y = 8.0f + _spaceRng.NextFloat() * (174.0f - h);
            if (y + h > safeLaneY && y < safeLaneY + 56.0f)
            {
                // Push outside the reserved safe lane
                y = safeLaneY > 74.0f
                    ? Math.Clamp(safeLaneY - h - 8.0f, 6.0f, 174.0f - h)
                    : Math.Clamp(safeLaneY + 58.0f, 6.0f, 174.0f - h);
            }
            bool dropsPowerup = size == MeteorSize.Large || (size == MeteorSize.Medium && _spaceRng.NextBool(0.45f)) || _spaceRng.NextBool(0.25f);
            SpawnSpaceMeteor(new Vector2f(Camera.X + 324.0f + k * 34.0f, y), size, dropsPowerup);
        }
    }

    public void SpawnSpaceMeteor(Vector2f pos, MeteorSize size, bool dropsPowerup)
    {
        for (int i = 0; i < Meteors.Length; i++)
        {
            if (Meteors[i].IsActive) continue;
            // Relative to scrolling camera (+56 px/s): large asteroids lumber steadily, small rocks zip faster
            float screenVx = size switch
            {
                MeteorSize.Large => -(38.0f + _spaceRng.NextFloat() * 16.0f),
                MeteorSize.Medium => -(50.0f + _spaceRng.NextFloat() * 22.0f),
                _ => -(62.0f + _spaceRng.NextFloat() * 30.0f)
            };
            float vy = (_spaceRng.NextFloat() - 0.5f) * 18.0f;
            Meteors[i].Spawn(pos, new Vector2f(SpaceScrollSpeed + screenVx, vy), size, CurrentStage, dropsPowerup);
            break;
        }
    }

    public void SpawnSpaceMeteor(Vector2f pos, bool isLarge, bool dropsPowerup) =>
        SpawnSpaceMeteor(pos, isLarge ? MeteorSize.Large : MeteorSize.Small, dropsPowerup);

    private void SpawnSpacePowerup(Vector2f pos, bool preferWeaponUpgrade)
    {
        // Space Shmup pool: NO HighJumpBoots, NO ItemMagnet, NO Keycards!
        PickupType type;
        float roll = _spaceRng.NextFloat();
        if (preferWeaponUpgrade && roll < 0.55f)
        {
            // Alternate cleanly between Weapon Tier Up (SpreadShot) and Piercing Plasma (which also stacks +1 Tier!)
            type = (!Player.HasPiercingPlasma && Player.SpaceWeaponTier >= 2 && _spaceRng.NextBool(0.55f))
                ? PickupType.PiercingPlasma
                : PickupType.SpreadShot;
        }
        else if (roll < 0.68f)
        {
            type = PickupType.RapidFire;
        }
        else if (roll < 0.78f)
        {
            type = PickupType.RedRuby; // Armor Deflector Pip (protects HP + weapon upgrades!)
        }
        else if (roll < 0.87f)
        {
            type = Player.Health < PlayerEntity.MaxHealth ? PickupType.MedKit : PickupType.RedRuby;
        }
        else if (roll < 0.94f)
        {
            type = PickupType.GoldCartridge; // EMP Nova Screen-Nuke [Z] / Gamepad [X]
        }
        else
        {
            type = PickupType.Invulnerability; // 10s Force Field Shield
        }

        ForceSpawnPickup(type, pos);
    }

    private void UpdateSpaceShmupMonsters(float dt)
    {
        var pBox = Player.BoundingBox;
        float playerCx = pBox.X + pBox.Width * 0.5f;
        float playerCy = pBox.Y + pBox.Height * 0.5f;
        float stageSpeedScale = 1.0f + MathF.Min(0.45f, (CurrentStage - 1) * 0.10f);

        for (int i = 0; i < Monsters.Length; i++)
        {
            if (!Monsters[i].IsActive) continue;
            var m = Monsters[i];
            m.AnimTimer += dt;
            if (m.HitFlashTimer > 0f) m.HitFlashTimer = MathF.Max(0f, m.HitFlashTimer - dt);
            m.Facing = Direction.Left;

            float screenVx;
            float vy = 0f;

            switch (m.Type)
            {
                case MonsterType.PatrolDroid:
                    // 1. Scout Saucer: steady horizontal cruise, fires straight left
                    screenVx = -72.0f * stageSpeedScale;
                    break;

                case MonsterType.HoverDrone:
                    // 2. Flying UFO: graceful Gradius-style sine-wave weave starting cleanly at its spawn lane, fires aimed diagonal shots
                    if (m.PlatformY <= 0.1f) m.PlatformY = m.Position.Y;
                    screenVx = -54.0f * stageSpeedScale;
                    float waveDir = (m.Id % 2 == 0) ? 1.0f : -1.0f;
                    float targetY = m.PlatformY + MathF.Sin(m.AnimTimer * 2.0f) * 24.0f * waveDir;
                    targetY = Math.Clamp(targetY, 10.0f, 162.0f);
                    vy = (targetY - m.Position.Y) * 4.0f;
                    break;

                case MonsterType.CeilingTurret:
                    // 3. Orbital Satellite: glides slowly along upper/lower lane, fires twin 45° diagonals
                    screenVx = -38.0f * stageSpeedScale;
                    vy = MathF.Sin(m.AnimTimer * 2.0f + m.Id) * 14.0f;
                    break;

                case MonsterType.MechaHound:
                    // 4. Fast Attack Interceptor: darts diagonally toward player altitude & fires quick straight burst
                    screenVx = -104.0f * stageSpeedScale;
                    float dy = playerCy - (m.Position.Y + m.Height * 0.5f);
                    vy = Math.Clamp(dy * 1.45f, -58.0f, 58.0f);
                    break;

                default:
                    // 5. Heavy Alien Dreadnought: slow armored cruiser firing 3-way spread salvos
                    screenVx = -26.0f * stageSpeedScale;
                    vy = MathF.Sin(m.AnimTimer * 1.5f + m.Id) * 18.0f;
                    break;
            }

            m.Velocity = new Vector2f(SpaceScrollSpeed + screenVx, vy);
            m.Position.X += m.Velocity.X * dt;
            m.Position.Y = Math.Clamp(m.Position.Y + m.Velocity.Y * dt, 4.0f, 180.0f - m.Height);

            // Despawn once scrolled off left edge of screen
            if (m.Position.X < Camera.X - 48.0f)
            {
                m.IsActive = false;
                continue;
            }

            // Firing cadence while on screen and to the right of (or near) the player
            bool onScreen = m.Position.X < Camera.X + Camera.ViewportWidth - 6.0f && m.Position.X > Camera.X + 12.0f;
            m.ActionTimer -= dt;
            if (onScreen && m.ActionTimer <= 0f)
            {
                FireSpaceEnemyWeapon(m, playerCx, playerCy);
            }

            // Enemy ship touch vs Player ship
            if (m.BoundingBox.Overlaps(pBox) && Player.InvulnerabilityTimer <= 0f && !Player.HasInvulnerabilityPowerup)
            {
                Player.TakeDamage(m.TouchDamage);
                if (Player.LastHitAbsorbedByArmor)
                {
                    Player.LastHitAbsorbedByArmor = false;
                    ShowNotification("ARMOR DEFLECTED HIT! WEAPONS SAVED", 1.8f, EgaColorIndex.BrightCyan);
                }
                else
                {
                    ShowNotification("HULL HIT! WEAPONS RESET TO LVL 1", 2.0f, EgaColorIndex.BrightRed);
                }
                if (Player.Health <= 0)
                {
                    EnterGameOver("STARFIGHTER DESTROYED!");
                    return;
                }
            }
            else if (m.BoundingBox.Overlaps(pBox) && Player.HasInvulnerabilityPowerup)
            {
                // Force Field ramming destroys regular ships on contact!
                m.IsActive = false;
                OnSpaceShipDestroyed(m);
            }
        }
    }

    private void FireSpaceEnemyWeapon(MonsterEntity m, float playerCx, float playerCy)
    {
        float mx = m.Position.X - 4.0f;
        float my = m.Position.Y + m.Height * 0.5f - 2.0f;
        float stageShotBoost = 1.0f + MathF.Min(0.35f, (CurrentStage - 1) * 0.08f);

        switch (m.Type)
        {
            case MonsterType.PatrolDroid:
                // Straight left laser bolt
                SpawnProjectile(new Vector2f(mx, my), new Vector2f(SpaceScrollSpeed - 125.0f * stageShotBoost, 0f), 1, fromPlayer: false);
                m.ActionTimer = 1.55f;
                break;

            case MonsterType.HoverDrone:
            {
                // Aimed diagonal plasma shot toward the player's position
                float dx = playerCx - mx;
                float dy = playerCy - my;
                if (dx > -16.0f) dx = -80.0f; // Always fire generally leftward
                float len = MathF.Sqrt(dx * dx + dy * dy);
                float spd = 115.0f * stageShotBoost;
                SpawnProjectile(new Vector2f(mx, my), new Vector2f(SpaceScrollSpeed + (dx / len) * spd, (dy / len) * spd), 1, fromPlayer: false);
                m.ActionTimer = 1.65f;
                break;
            }

            case MonsterType.CeilingTurret:
            {
                // Twin 45° diagonal shots (up-left & down-left)
                float spd = 108.0f * stageShotBoost;
                float diag = spd * 0.70710678f;
                SpawnProjectile(new Vector2f(mx, my), new Vector2f(SpaceScrollSpeed - diag, -diag), 1, fromPlayer: false);
                SpawnProjectile(new Vector2f(mx, my), new Vector2f(SpaceScrollSpeed - diag, diag), 1, fromPlayer: false);
                m.ActionTimer = 1.85f;
                break;
            }

            case MonsterType.MechaHound:
            {
                // Fast straight double-bolt burst
                float spd = 152.0f * stageShotBoost;
                SpawnProjectile(new Vector2f(mx, my - 3.0f), new Vector2f(SpaceScrollSpeed - spd, 0f), 1, fromPlayer: false);
                SpawnProjectile(new Vector2f(mx - 8.0f, my + 3.0f), new Vector2f(SpaceScrollSpeed - spd, 0f), 1, fromPlayer: false);
                m.ActionTimer = 1.35f;
                break;
            }

            default:
            {
                // Heavy Dreadnought: 3-way spread volley (straight left + ±28° diagonals)
                float spd = 112.0f * stageShotBoost;
                SpawnProjectile(new Vector2f(mx, my), new Vector2f(SpaceScrollSpeed - spd, 0f), 1, fromPlayer: false);
                SpawnProjectile(new Vector2f(mx, my - 4.0f), new Vector2f(SpaceScrollSpeed - spd * 0.8829f, -spd * 0.4695f), 1, fromPlayer: false);
                SpawnProjectile(new Vector2f(mx, my + 4.0f), new Vector2f(SpaceScrollSpeed - spd * 0.8829f, spd * 0.4695f), 1, fromPlayer: false);
                m.ActionTimer = 1.75f;
                break;
            }
        }

        TriggerAudio(AudioEvent.MonsterShoot);
    }

    private void OnSpaceShipDestroyed(MonsterEntity m)
    {
        OnMonsterKilled(m);

        // Heavy Dreadnought always drops a powerup; other ships drop ~22% powerup or Energy Crystal
        var dropPos = new Vector2f(m.Position.X + m.Width * 0.5f - 6.0f, m.Position.Y + m.Height * 0.5f - 6.0f);
        if (m.Type == MonsterType.HeavyGuard)
        {
            SpawnSpacePowerup(dropPos, preferWeaponUpgrade: true);
        }
        else if (_spaceRng.NextBool(0.22f))
        {
            SpawnSpacePowerup(dropPos, preferWeaponUpgrade: _spaceRng.NextBool(0.55f));
        }
        else if (_spaceRng.NextBool(0.30f))
        {
            ForceSpawnPickup(PickupType.BlueGem, dropPos);
        }
    }

    private void UpdateSpaceShmupMeteors(float dt)
    {
        var pBox = Player.BoundingBox;
        for (int i = 0; i < Meteors.Length; i++)
        {
            if (!Meteors[i].IsActive) continue;
            Meteors[i].Update(dt);

            // Keep inside vertical playfield with gentle bounce
            if (Meteors[i].Position.Y < 2.0f)
            {
                Meteors[i].Position.Y = 2.0f;
                Meteors[i].Velocity.Y = MathF.Abs(Meteors[i].Velocity.Y);
            }
            else if (Meteors[i].Position.Y + Meteors[i].Height > 182.0f)
            {
                Meteors[i].Position.Y = 182.0f - Meteors[i].Height;
                Meteors[i].Velocity.Y = -MathF.Abs(Meteors[i].Velocity.Y);
            }

            if (Meteors[i].Position.X < Camera.X - 40.0f)
            {
                Meteors[i].IsActive = false;
                continue;
            }

            if (Meteors[i].TouchHitbox.Overlaps(pBox))
            {
                if (Player.HasInvulnerabilityPowerup)
                {
                    // Force field smashes straight through meteors!
                    ShatterMeteor(i);
                }
                else if (Player.InvulnerabilityTimer <= 0f)
                {
                    Player.TakeDamage(1);
                    if (Player.LastHitAbsorbedByArmor)
                    {
                        Player.LastHitAbsorbedByArmor = false;
                        ShowNotification("ARMOR DEFLECTED METEOR! WEAPONS SAVED", 1.8f, EgaColorIndex.BrightCyan);
                    }
                    else
                    {
                        ShowNotification("METEOR IMPACT! WEAPONS RESET TO LVL 1", 2.0f, EgaColorIndex.BrightRed);
                    }
                    if (!Meteors[i].IsLarge)
                    {
                        ShatterMeteor(i);
                    }
                    if (Player.Health <= 0)
                    {
                        EnterGameOver("SHATTERED BY A METEOR!");
                        return;
                    }
                }
            }
        }
    }

    private void ShatterMeteor(int index)
    {
        var meteor = Meteors[index];
        Meteors[index].IsActive = false;
        Player.Score += meteor.Size switch
        {
            MeteorSize.Large => 450,
            MeteorSize.Medium => 250,
            _ => 150
        };
        TriggerAudio(AudioEvent.CrateBreak);
        SpawnDeathEffect(
            meteor.IsLarge ? MonsterType.HeavyGuard : MonsterType.PatrolDroid,
            meteor.Position,
            meteor.Width,
            meteor.Height,
            Direction.Left);

        if (meteor.DropsPowerup)
        {
            var dropPos = new Vector2f(meteor.Position.X + meteor.Width * 0.5f - 6.0f, meteor.Position.Y + meteor.Height * 0.5f - 6.0f);
            if (meteor.IsLarge || _spaceRng.NextBool(0.55f))
            {
                SpawnSpacePowerup(dropPos, preferWeaponUpgrade: true);
            }
            else
            {
                ForceSpawnPickup(PickupType.BlueGem, dropPos);
            }
        }
    }

    private void UpdateSpaceShmupPickups(float dt)
    {
        var pBox = Player.BoundingBox;
        for (int i = 0; i < Pickups.Length; i++)
        {
            if (!Pickups[i].IsActive) continue;
            Pickups[i].Update(dt);

            // Drift smoothly right-to-left across the screen toward the player!
            Pickups[i].Position.X += (SpaceScrollSpeed - 42.0f) * dt;
            if (Pickups[i].Position.X < Camera.X - 24.0f)
            {
                Pickups[i].IsActive = false;
                continue;
            }

            if (Pickups[i].BoundingBox.Overlaps(pBox))
            {
                var pType = Pickups[i].Type;
                Pickups[i].IsActive = false;
                TriggerAudio(AudioEvent.Pickup);
                ApplySpaceShmupPickup(pType);
            }
        }
    }

    private void ApplySpaceShmupPickup(PickupType type)
    {
        switch (type)
        {
            case PickupType.BlueGem:
                Player.Score += 100;
                AddEnergyCharge(1, GetChargeItemName());
                break;

            case PickupType.RedRuby:
                Player.Score += 250;
                if (Player.ArmorPips < PlayerEntity.MaxArmorPips)
                {
                    Player.ArmorPips++;
                    ShowNotification($"{GetArmorItemName()}! ({Player.ArmorPips}/{PlayerEntity.MaxArmorPips} ARMOR)", 2.2f, EgaColorIndex.BrightCyan);
                }
                else
                {
                    Player.Score += 250;
                    ShowNotification("ARMOR FULL! +500 PTS", 1.8f, EgaColorIndex.Yellow);
                }
                break;

            case PickupType.GoldCartridge:
                Player.Score += 500;
                Player.ScreenNukeCharges = Math.Min(PlayerEntity.MaxScreenNukeCharges, Player.ScreenNukeCharges + 1);
                ShowNotification($"EMP NOVA! PRESS [Z]/X ({Player.ScreenNukeCharges} READY)", 2.5f, EgaColorIndex.Yellow);
                break;

            case PickupType.MedKit:
                Player.Health = Math.Min(PlayerEntity.MaxHealth, Player.Health + 1);
                ShowNotification("HULL REPAIRED! +1 HEALTH", 2.0f, EgaColorIndex.BrightWhite);
                break;

            case PickupType.RapidFire:
                Player.HasRapidFire = true;
                ShowNotification("RAPID FIRE! COMPOSES WITH ALL WEAPONS", 2.4f, EgaColorIndex.BrightRed);
                break;

            case PickupType.SpreadShot:
                UpgradeSpaceWeaponTier(alsoGrantPiercing: false);
                break;

            case PickupType.PiercingPlasma:
            case PickupType.SpeedDash:
                UpgradeSpaceWeaponTier(alsoGrantPiercing: true);
                break;

            case PickupType.Invulnerability:
            {
                bool wasActive = Player.InvulnerabilityPowerupTimer > 0f;
                Player.InvulnerabilityPowerupTimer += PlayerEntity.InvulnerabilityPowerupDuration;
                int totalSecs = (int)MathF.Ceiling(Player.InvulnerabilityPowerupTimer);
                ShowNotification(wasActive ? $"FORCE FIELD EXTENDED! {totalSecs}s" : $"FORCE FIELD! {totalSecs}s SHIELD", 2.4f, EgaColorIndex.BrightRed);
                break;
            }
        }
    }

    private void UpgradeSpaceWeaponTier(bool alsoGrantPiercing)
    {
        if (alsoGrantPiercing)
        {
            Player.HasPiercingPlasma = true;
        }

        if (Player.SpaceWeaponTier < PlayerEntity.MaxSpaceWeaponTier)
        {
            Player.SpaceWeaponTier++;
            if (Player.SpaceWeaponTier >= 3)
            {
                Player.HasSpreadShot = true;
            }
            if (Player.SpaceWeaponTier >= 4)
            {
                Player.HasPiercingPlasma = true;
            }

            string tierName = Player.SpaceWeaponTier switch
            {
                2 => "DUAL LASER CANNON! [WPN 2]",
                3 => "TRIPLE SPREAD FAN! [WPN 3]",
                _ => "MEGA PLASMA CANNON! [MAX WPN 4]"
            };
            string prefix = alsoGrantPiercing ? "PIERCING PLASMA + " : "";
            ShowNotification($"{prefix}{tierName}", 2.6f, alsoGrantPiercing ? EgaColorIndex.BrightCyan : EgaColorIndex.Yellow);
        }
        else
        {
            Player.Score += 500;
            if (Player.ArmorPips < PlayerEntity.MaxArmorPips)
            {
                Player.ArmorPips++;
                ShowNotification(alsoGrantPiercing ? "PIERCING PLASMA MAX! +1 ARMOR & +500" : "MAX WEAPON! +1 ARMOR & +500 PTS", 2.2f, EgaColorIndex.BrightCyan);
            }
            else
            {
                ShowNotification(alsoGrantPiercing ? "PIERCING PLASMA MAX! +500 PTS" : "MAX WEAPON POWER! +500 PTS", 2.0f, EgaColorIndex.Yellow);
            }
        }
    }

    private void UpdateSpaceShmupProjectiles(float dt)
    {
        var pBox = Player.BoundingBox;
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (!Projectiles[i].IsActive) continue;
            Projectiles[i].Update(dt);
            if (!Projectiles[i].IsActive) continue;

            // Despawn once outside visible space viewport
            if (Projectiles[i].Position.X < Camera.X - 24.0f ||
                Projectiles[i].Position.X > Camera.X + Camera.ViewportWidth + 24.0f ||
                Projectiles[i].Position.Y < -20.0f ||
                Projectiles[i].Position.Y > Camera.ViewportHeight + 20.0f)
            {
                Projectiles[i].IsActive = false;
                continue;
            }

            if (Projectiles[i].FromPlayer)
            {
                var projBox = Projectiles[i].BoundingBox;

                // 1. Player shot vs Enemy Ships
                for (int m = 0; m < Monsters.Length; m++)
                {
                    if (!Monsters[m].IsActive) continue;
                    ulong mask = 1UL << (m & 63);
                    if (Projectiles[i].Piercing && (Projectiles[i].HitMonstersMask & mask) != 0) continue;

                    if (projBox.Overlaps(Monsters[m].ShootingHitbox))
                    {
                        Monsters[m].TakeDamage(Projectiles[i].Damage);
                        if (Projectiles[i].Piercing)
                        {
                            Projectiles[i].HitMonstersMask |= mask;
                        }
                        else
                        {
                            Projectiles[i].IsActive = false;
                        }

                        if (!Monsters[m].IsActive)
                        {
                            OnSpaceShipDestroyed(Monsters[m]);
                        }

                        if (!Projectiles[i].IsActive) break;
                    }
                }

                // 2. Player shot vs Meteors
                if (Projectiles[i].IsActive)
                {
                    for (int k = 0; k < Meteors.Length; k++)
                    {
                        if (!Meteors[k].IsActive) continue;
                        ulong mask = 1UL << (k & 63);
                        if (Projectiles[i].Piercing && (Projectiles[i].HitMeteorsMask & mask) != 0) continue;

                        if (projBox.Overlaps(Meteors[k].ShootingHitbox))
                        {
                            Meteors[k].Health -= Projectiles[i].Damage;
                            Meteors[k].HitFlashTimer = 0.08f;
                            if (Projectiles[i].Piercing)
                            {
                                Projectiles[i].HitMeteorsMask |= mask;
                            }
                            else
                            {
                                Projectiles[i].IsActive = false;
                            }

                            if (Meteors[k].Health <= 0)
                            {
                                ShatterMeteor(k);
                            }

                            if (!Projectiles[i].IsActive) break;
                        }
                    }
                }

                // 3. Player shot vs Stage Boss
                if (Projectiles[i].IsActive && ActiveBoss.IsActive && !Projectiles[i].HitBoss && projBox.Overlaps(ActiveBoss.BoundingBox))
                {
                    ActiveBoss.TakeDamage(Projectiles[i].Damage);
                    if (Projectiles[i].Piercing)
                    {
                        Projectiles[i].HitBoss = true;
                    }
                    else
                    {
                        Projectiles[i].IsActive = false;
                    }

                    if (!ActiveBoss.IsActive)
                    {
                        OnBossDefeated();
                    }
                }
            }
            else
            {
                // Enemy / Boss shot vs Player Ship
                if (Projectiles[i].BoundingBox.Overlaps(pBox) && Player.InvulnerabilityTimer <= 0f && !Player.HasInvulnerabilityPowerup)
                {
                    Projectiles[i].IsActive = false;
                    Player.TakeDamage(Projectiles[i].Damage);
                    if (Player.LastHitAbsorbedByArmor)
                    {
                        Player.LastHitAbsorbedByArmor = false;
                        ShowNotification("ARMOR DEFLECTED SHOT! WEAPONS SAVED", 1.8f, EgaColorIndex.BrightCyan);
                    }
                    else
                    {
                        ShowNotification("HULL HIT! WEAPONS RESET TO LVL 1", 2.0f, EgaColorIndex.BrightRed);
                    }
                    if (Player.Health <= 0)
                    {
                        EnterGameOver("SHOT DOWN IN DEEP SPACE!");
                        return;
                    }
                }
            }
        }
    }

    private void UpdateSpaceShmupBoss(float dt)
    {
        if (!ActiveBoss.IsActive) return;

        Span<Vector2f> bossShotPositions = stackalloc Vector2f[5];
        Span<Vector2f> bossShotVelocities = stackalloc Vector2f[5];
        int shotsFired = ActiveBoss.Update(
            dt,
            Player.Position,
            Camera.X,
            Camera.ViewportWidth,
            bossShotPositions,
            bossShotVelocities,
            Camera.Y,
            Camera.ViewportHeight);

        if (shotsFired > 0)
        {
            for (int s = 0; s < shotsFired; s++)
            {
                // Add camera scroll speed to horizontal boss shots so they traverse the scrolling screen crisply
                var vel = new Vector2f(bossShotVelocities[s].X + SpaceScrollSpeed, bossShotVelocities[s].Y);
                SpawnProjectile(bossShotPositions[s], vel, damage: 1, fromPlayer: false, piercing: false, isBossShot: true);
            }
            TriggerAudio(AudioEvent.MonsterShoot);
        }

        if (ActiveBoss.TouchHitbox.Overlaps(Player.BoundingBox) && Player.InvulnerabilityTimer <= 0f && !Player.HasInvulnerabilityPowerup)
        {
            Player.TakeDamage(2);
            if (Player.LastHitAbsorbedByArmor)
            {
                Player.LastHitAbsorbedByArmor = false;
                ShowNotification("ARMOR DEFLECTED BOSS HIT!", 1.8f, EgaColorIndex.BrightCyan);
            }
            else
            {
                ShowNotification("BOSS COLLISION! WEAPONS RESET", 2.0f, EgaColorIndex.BrightRed);
            }
            if (Player.Health <= 0)
            {
                EnterGameOver("CRUSHED BY MOTHERSHIP!");
            }
        }
    }

    /// <summary>
    /// Space Shmup EMP Nova smart-bomb bonus: shatters all active meteors and clears every enemy bullet on screen!
    /// </summary>
    private int TriggerSpaceShmupNovaExtras()
    {
        int destroyed = 0;
        for (int i = 0; i < Meteors.Length; i++)
        {
            if (Meteors[i].IsActive)
            {
                ShatterMeteor(i);
                destroyed++;
            }
        }
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (Projectiles[i].IsActive && !Projectiles[i].FromPlayer)
            {
                Projectiles[i].IsActive = false;
            }
        }
        return destroyed;
    }
}
