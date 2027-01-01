using System;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.World;

namespace JumpRunShoot.Engine.Entities;

/// <summary>
/// Giant stage-end Boss Monster blocking rightward progression until defeated.
/// Grounded bosses (Duke Mecha-Robot, Forest Dragon) patrol the flat arena floor;
/// zero-gravity bosses (Underwater Leviathan Whale, Space Mothership Dreadnought)
/// glide in open water/space while firing periodic multi-directional volleys.
/// </summary>
public sealed class BossEntity
{
    public const int BaseHealth = 150;
    public const int HealthPerStageStep = 40;

    public bool IsActive;
    public int Stage = 1;
    public int ArenaStartChunk;
    public float ArenaLeftX;
    public float ArenaRightX;
    public float MaxCameraX;
    public float RightBarrierX;
    public float FloorY;

    public Vector2f Position;
    public Vector2f Velocity;
    public Direction Facing = Direction.Left;
    public float Width = 140.0f;
    public float Height = 156.0f;
    public float MuzzleOffsetX = 14.0f;
    public float MuzzleOffsetY = 76.0f;
    public bool IsFloating;
    public int Health;
    public int MaxHealth;
    public float AnimTimer;
    public float HitFlashTimer;
    public float ShootCooldown;
    public float TelegraphTimer;
    public float AttackAnimTimer;
    public float LastFireX;
    public float LastFireY;
    public int VolleyCounter;
    public bool IsEngagedOnScreen;

    /// <summary>Full screen-sized boss silhouette hitbox for player shots.</summary>
    public AABB BoundingBox => new(Position.X, Position.Y, Width, Height);

    /// <summary>Inset core body hitbox so dodging past outstretched wing/tail/cannon tips feels fair.</summary>
    public AABB TouchHitbox => new(
        Position.X + Width * 0.16f,
        Position.Y + Height * 0.12f,
        Width * 0.68f,
        Height * 0.80f);

    /// <summary>Exact world coordinate of the boss's weapon barrel or roaring mouth, mirrored cleanly when facing right.</summary>
    public Vector2f GetCurrentMuzzlePosition() => new(
        Facing == Direction.Right ? (Position.X + Width - MuzzleOffsetX) : (Position.X + MuzzleOffsetX),
        Position.Y + MuzzleOffsetY);

    public static int CalculateMaxHealth(int stage) => BaseHealth + Math.Max(0, stage - 1) * HealthPerStageStep;

    public void Reset()
    {
        IsActive = false;
        Stage = 1;
        ArenaStartChunk = 0;
        ArenaLeftX = 0f;
        ArenaRightX = 0f;
        MaxCameraX = 0f;
        RightBarrierX = 0f;
        FloorY = 0f;
        Position = Vector2f.Zero;
        Velocity = Vector2f.Zero;
        Facing = Direction.Left;
        Health = 0;
        MaxHealth = BaseHealth;
        AnimTimer = 0f;
        HitFlashTimer = 0f;
        ShootCooldown = 1.5f;
        TelegraphTimer = 0f;
        AttackAnimTimer = 0f;
        VolleyCounter = 0;
        IsEngagedOnScreen = false;
        IsSpaceShmupBoss = false;
    }

    public void Spawn(
        int stage,
        int arenaStartChunk,
        float spriteWidth,
        float spriteHeight,
        bool isFloating,
        float muzzleOffsetX = 14.0f,
        float muzzleOffsetY = 76.0f)
    {
        int ts = PhysicsConstants.TileSize;
        int chunkPx = TileChunk.ChunkWidth * ts; // 256px

        IsActive = true;
        Stage = Math.Max(1, stage);
        ArenaStartChunk = arenaStartChunk;
        ArenaLeftX = arenaStartChunk * chunkPx;
        ArenaRightX = (arenaStartChunk + WorldGenerator.BossArenaChunkCount) * chunkPx;

        // 2-chunk (512px) flat Boss Arena (flat FloorRow=28 across ArenaLeftX+80..ArenaLeftX+432):
        // Left side stays completely open for retreating to gather health/powerups;
        // rightward scrolling & movement stop at the right energy barrier until defeated.
        MaxCameraX = ArenaLeftX + 104.0f;
        RightBarrierX = MaxCameraX + 312.0f;
        FloorY = TileChunk.FloorRow * ts;

        Width = spriteWidth;
        Height = spriteHeight;
        MuzzleOffsetX = muzzleOffsetX;
        MuzzleOffsetY = muzzleOffsetY;
        IsFloating = isFloating;
        Facing = Direction.Left;

        MaxHealth = CalculateMaxHealth(Stage);
        Health = MaxHealth;
        AnimTimer = 0f;
        HitFlashTimer = 0f;
        ShootCooldown = 1.4f;
        TelegraphTimer = 0f;
        AttackAnimTimer = 0f;
        VolleyCounter = 0;
        IsEngagedOnScreen = true;

        float startX = RightBarrierX - Width - 14.0f;
        float startY = isFloating
            ? FloorY - Height - 18.0f
            : FloorY - Height;

        Position = new Vector2f(startX, startY);
        var muzzle = GetCurrentMuzzlePosition();
        LastFireX = muzzle.X;
        LastFireY = muzzle.Y;
        Velocity = new Vector2f(-20.0f, 0f);
    }

    /// <summary>
    /// Spawns a Stage Boss inside a bounded 2x2 Maze Boss Hangar chamber.
    /// </summary>
    public void SpawnInMazeChamber(
        int stage,
        float chamberLeftX,
        float chamberRightX,
        float floorY,
        float spriteWidth,
        float spriteHeight,
        bool isFloating,
        float muzzleOffsetX = 14.0f,
        float muzzleOffsetY = 76.0f,
        bool spawnOnRightSide = true)
    {
        IsActive = true;
        Stage = Math.Max(1, stage);
        ArenaStartChunk = -1;
        SpawnedOnRightSide = spawnOnRightSide;
        ArenaLeftX = chamberLeftX;
        ArenaRightX = chamberRightX;
        MaxCameraX = MathF.Max(chamberLeftX, chamberRightX - 320.0f);
        RightBarrierX = chamberRightX - 4.0f;
        FloorY = floorY;

        Width = spriteWidth;
        Height = spriteHeight;
        MuzzleOffsetX = muzzleOffsetX;
        MuzzleOffsetY = muzzleOffsetY;
        IsFloating = isFloating;
        Facing = spawnOnRightSide ? Direction.Left : Direction.Right;

        MaxHealth = CalculateMaxHealth(Stage);
        Health = MaxHealth;
        AnimTimer = 0f;
        HitFlashTimer = 0f;
        ShootCooldown = 1.4f;
        TelegraphTimer = 0f;
        AttackAnimTimer = 0f;
        VolleyCounter = 0;
        IsEngagedOnScreen = true;

        float startX = spawnOnRightSide
            ? MathF.Max(chamberLeftX + 12.0f, chamberRightX - Width - 20.0f)
            : chamberLeftX + 20.0f;
        float startY = isFloating
            ? FloorY - Height - 18.0f
            : FloorY - Height;

        Position = new Vector2f(startX, startY);
        var muzzle = GetCurrentMuzzlePosition();
        LastFireX = muzzle.X;
        LastFireY = muzzle.Y;
        Velocity = new Vector2f(spawnOnRightSide ? -20.0f : 20.0f, 0f);
    }

    /// <summary>
    /// Spawns a Space Invaders horizontal arcade shmup Stage Boss on the right edge of the scrolling viewport.
    /// Glides smoothly into position and tracks camera scroll while sweeping vertically and firing multi-way salvos.
    /// </summary>
    public void SpawnInSpaceShmup(
        int stage,
        float cameraX,
        float spriteWidth,
        float spriteHeight,
        float muzzleOffsetX = 14.0f,
        float muzzleOffsetY = 76.0f)
    {
        IsActive = true;
        IsSpaceShmupBoss = true;
        Stage = Math.Max(1, stage);
        ArenaStartChunk = -2; // Suppresses horizontal energy barrier; open space arena
        SpawnedOnRightSide = true;
        ArenaLeftX = cameraX;
        ArenaRightX = cameraX + 320.0f;
        MaxCameraX = cameraX;
        RightBarrierX = cameraX + 320.0f;
        FloorY = 184.0f;

        Width = spriteWidth;
        Height = spriteHeight;
        MuzzleOffsetX = muzzleOffsetX;
        MuzzleOffsetY = muzzleOffsetY;
        IsFloating = true;
        Facing = Direction.Left;

        MaxHealth = CalculateMaxHealth(Stage);
        Health = MaxHealth;
        AnimTimer = 0f;
        HitFlashTimer = 0f;
        ShootCooldown = 1.6f;
        TelegraphTimer = 0f;
        AttackAnimTimer = 0f;
        VolleyCounter = 0;
        IsEngagedOnScreen = true;

        Position = new Vector2f(cameraX + 324.0f, MathF.Max(2.0f, (184.0f - Height) * 0.5f));
        var muzzle = GetCurrentMuzzlePosition();
        LastFireX = muzzle.X;
        LastFireY = muzzle.Y;
        Velocity = Vector2f.Zero;
    }

    public void AdaptToTheme(float spriteWidth, float spriteHeight, bool isFloating, float muzzleOffsetX = 14.0f, float muzzleOffsetY = 76.0f)
    {
        if (!IsActive) return;
        Width = spriteWidth;
        Height = spriteHeight;
        MuzzleOffsetX = muzzleOffsetX;
        MuzzleOffsetY = muzzleOffsetY;
        IsFloating = isFloating;
        if (!IsFloating)
        {
            Position.Y = FloorY - Height;
        }
        else
        {
            Position.Y = Math.Clamp(Position.Y, FloorY - 164.0f, FloorY - Height - 6.0f);
        }
        float maxBossX = RightBarrierX - Width - 10.0f;
        if (Position.X > maxBossX) Position.X = maxBossX;
    }

    public void TakeDamage(int damage)
    {
        if (!IsActive || damage <= 0) return;
        Health = Math.Max(0, Health - damage);
        HitFlashTimer = 0.08f;
        if (Health <= 0)
        {
            IsActive = false;
        }
    }

    /// <summary>
    /// Updates boss patrol/gliding motion, tracks the player's side (turning around if the player
    /// slips behind its back!), and emits periodic 360-degree multi-directional attack volleys.
    /// </summary>
    public bool SpawnedOnRightSide = true;
    public bool IsSpaceShmupBoss = false;
    public bool IsInMazeChamber => ArenaStartChunk < 0;

    public int Update(
        float dt,
        Vector2f playerPos,
        float cameraX,
        int viewportWidth,
        Span<Vector2f> outPositions,
        Span<Vector2f> outVelocities,
        float cameraY = 0f,
        int viewportHeight = 184)
    {
        if (!IsActive) return 0;

        AnimTimer += dt;
        if (HitFlashTimer > 0f) HitFlashTimer = MathF.Max(0f, HitFlashTimer - dt);
        if (AttackAnimTimer > 0f) AttackAnimTimer = MathF.Max(0f, AttackAnimTimer - dt);

        // Temporary HP bar & active shooting engage while the boss arena is on/near screen.
        // In multi-floor mazes, also verify vertical overlap so the boss never fires through ceilings from other floors.
        if (IsSpaceShmupBoss)
        {
            ArenaLeftX = cameraX;
            ArenaRightX = cameraX + viewportWidth;
            MaxCameraX = cameraX;
            RightBarrierX = cameraX + viewportWidth;
            IsEngagedOnScreen = true;
            Facing = Direction.Left;

            float stageSpeedBoostShmup = 1.0f + MathF.Min(0.55f, (Stage - 1) * 0.14f);
            float targetRightX = cameraX + viewportWidth - Width - 8.0f;
            float entryProgress = Math.Clamp(AnimTimer / 1.4f, 0f, 1f);
            float easedEntry = 1f - (1f - entryProgress) * (1f - entryProgress);
            float hoverOffsetX = entryProgress >= 1f
                ? MathF.Sin((AnimTimer - 1.4f) * 0.9f * stageSpeedBoostShmup) * 14.0f
                : 0f;
            Position.X = (cameraX + viewportWidth + 4.0f) * (1f - easedEntry) + (targetRightX - 10.0f + hoverOffsetX) * easedEntry;

            float minYShmup = 2.0f;
            float maxYShmup = MathF.Max(minYShmup + 4.0f, viewportHeight - Height - 2.0f);
            float midYShmup = (minYShmup + maxYShmup) * 0.5f;
            float ampYShmup = MathF.Max(4.0f, (maxYShmup - minYShmup) * 0.5f);
            Position.Y = midYShmup + MathF.Sin(AnimTimer * 1.15f * stageSpeedBoostShmup) * ampYShmup;

            if (entryProgress < 0.85f)
            {
                return 0;
            }

            if (TelegraphTimer > 0f)
            {
                TelegraphTimer -= dt;
                if (TelegraphTimer <= 0f)
                {
                    TelegraphTimer = 0f;
                    AttackAnimTimer = 0.45f;
                    return EmitMultiDirectionalVolley(playerPos, outPositions, outVelocities);
                }
                return 0;
            }

            ShootCooldown -= dt;
            if (ShootCooldown <= 0f)
            {
                ShootCooldown = MathF.Max(0.85f, 1.45f - (Stage - 1) * 0.12f);
                TelegraphTimer = 0.25f;
            }
            return 0;
        }

        bool onScreenX = (cameraX + viewportWidth >= Position.X - 48.0f) && (cameraX <= RightBarrierX + 32.0f);
        bool onScreenY = !IsInMazeChamber || (cameraY + viewportHeight >= FloorY - 320.0f && cameraY <= FloorY + 32.0f);
        IsEngagedOnScreen = onScreenX && onScreenY;

        // Turn to face the player whenever they cross behind the boss's back (with 12px hysteresis deadzone)
        float bossCenterX = Position.X + Width * 0.5f;
        float playerCenterX = playerPos.X + PlayerEntity.BoxOffset.X + PlayerEntity.BoxWidth * 0.5f;
        if (playerCenterX > bossCenterX + 12.0f)
        {
            Facing = Direction.Right;
        }
        else if (playerCenterX < bossCenterX - 12.0f)
        {
            Facing = Direction.Left;
        }

        float patrolMinX;
        float patrolMaxX;
        if (IsInMazeChamber && !SpawnedOnRightSide)
        {
            patrolMinX = ArenaLeftX + 12.0f;
            patrolMaxX = MathF.Min(ArenaLeftX + 170.0f, RightBarrierX - Width - 12.0f);
        }
        else
        {
            patrolMinX = MaxCameraX + 108.0f;
            patrolMaxX = RightBarrierX - Width - 12.0f;
        }
        if (patrolMinX > patrolMaxX)
        {
            patrolMinX = patrolMaxX;
        }

        float stageSpeedBoost = 1.0f + MathF.Min(0.45f, (Stage - 1) * 0.12f);

        if (IsFloating)
        {
            // Zero-gravity screen-sized boss (Whale / Dreadnought): smooth hover inside the full visible screen
            float midX = (patrolMinX + patrolMaxX) * 0.5f;
            float ampX = MathF.Max(8.0f, (patrolMaxX - patrolMinX) * 0.5f);
            float minY = FloorY - 164.0f;
            float maxY = MathF.Max(minY + 4.0f, FloorY - Height - 6.0f);
            float midY = (minY + maxY) * 0.5f;
            float ampY = MathF.Max(6.0f, (maxY - minY) * 0.5f);

            Position.X = midX + MathF.Sin(AnimTimer * 0.85f * stageSpeedBoost) * ampX;
            Position.Y = midY + MathF.Sin(AnimTimer * 1.25f * stageSpeedBoost) * ampY;
        }
        else
        {
            // Grounded giant boss (Mecha-Robot / Forest Dragon): steady stomp patrol along flat floor
            float moveSpeed = 20.0f * stageSpeedBoost;
            if (MathF.Abs(Velocity.X) < 1.0f) Velocity.X = -moveSpeed;
            Position.X += Velocity.X * dt;
            if (Position.X <= patrolMinX)
            {
                Position.X = patrolMinX;
                Velocity.X = moveSpeed;
            }
            else if (Position.X >= patrolMaxX)
            {
                Position.X = patrolMaxX;
                Velocity.X = -moveSpeed;
            }
            Position.Y = FloorY - Height;
        }

        if (!IsEngagedOnScreen)
        {
            TelegraphTimer = 0f;
            return 0;
        }

        // Periodic multi-directional attack cadence
        if (TelegraphTimer > 0f)
        {
            TelegraphTimer -= dt;
            if (TelegraphTimer <= 0f)
            {
                TelegraphTimer = 0f;
                AttackAnimTimer = 0.45f;
                return EmitMultiDirectionalVolley(playerPos, outPositions, outVelocities);
            }
            return 0;
        }

        ShootCooldown -= dt;
        if (ShootCooldown <= 0f)
        {
            float baseInterval = MathF.Max(0.90f, 1.55f - (Stage - 1) * 0.14f);
            ShootCooldown = baseInterval;
            TelegraphTimer = 0.28f;
        }

        return 0;
    }

    private int EmitMultiDirectionalVolley(Vector2f playerPos, Span<Vector2f> outPositions, Span<Vector2f> outVelocities)
    {
        VolleyCounter++;

        float bossCenterX = Position.X + Width * 0.5f;
        float playerCenterX = playerPos.X + PlayerEntity.BoxOffset.X + PlayerEntity.BoxWidth * 0.5f;
        float playerCenterY = playerPos.Y + 12.0f;

        // Immediately orient toward player even if they just slipped behind the boss's back
        if (playerCenterX > bossCenterX) Facing = Direction.Right;
        else if (playerCenterX < bossCenterX) Facing = Direction.Left;

        // Spawn directly from the exact pixel anchor of this boss's weapon barrel / roaring mouth!
        var muzzle = GetCurrentMuzzlePosition();
        float muzzleX = muzzle.X;
        float muzzleY = muzzle.Y;
        LastFireX = muzzleX;
        LastFireY = muzzleY;

        // Full 360-degree tracking aim directly toward the player (front, above, below, OR behind!)
        float dx = playerCenterX - muzzleX;
        float dy = playerCenterY - muzzleY;
        if (MathF.Abs(dx) < 1.0f && MathF.Abs(dy) < 1.0f)
        {
            dx = Facing == Direction.Right ? 1.0f : -1.0f;
            dy = 0.0f;
        }
        float centerAngle = MathF.Atan2(dy, dx);

        // Alternate between symmetric 4-way and 5-way multi-directional fans (±0.72 rad) so volleys ALWAYS sweep both skyward and groundward in any 360° direction
        bool wideFan = (VolleyCounter % 2 == 0);
        ReadOnlySpan<float> offsets = wideFan
            ? stackalloc float[] { -0.76f, -0.38f, 0.0f, 0.38f, 0.76f }
            : stackalloc float[] { -0.72f, -0.24f, 0.24f, 0.72f };

        float speed = 138.0f + MathF.Min(36.0f, (Stage - 1) * 8.0f);
        int count = Math.Min(offsets.Length, Math.Min(outPositions.Length, outVelocities.Length));
        for (int i = 0; i < count; i++)
        {
            float angle = centerAngle + offsets[i];
            outPositions[i] = new Vector2f(muzzleX, muzzleY);
            outVelocities[i] = new Vector2f(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed);
        }

        return count;
    }
}
