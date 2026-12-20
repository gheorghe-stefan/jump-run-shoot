using System;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.World;

namespace JumpRunShoot.Engine.Entities;

public enum MonsterType : byte
{
    PatrolDroid = 0,
    HoverDrone = 1,
    CeilingTurret = 2,
    MechaHound = 3,
    HeavyGuard = 4
}

public sealed class MonsterEntity
{
    public int Id;
    public MonsterType Type;
    public Vector2f Position;
    public Vector2f Velocity;
    public Direction Facing = Direction.Left;
    public int Health;
    public int MaxHealth;
    public bool IsActive;
    public float ActionTimer;
    public float AnimTimer;
    public float HitFlashTimer;
    public float Width;
    public float Height;
    public float PlatformY;
    public int ScoreReward;
    public int TouchDamage;
    public bool IsAlerted;
    public float TurnCooldown;
    public int MazeSpawnIndex = -1;

    public AABB BoundingBox => new(Position.X, Position.Y, Width, Height);

    /// <summary>
    /// Full logical grid-cell shooting hitbox (1x1 = 16x16, 2x1 wide = 32x16, 1x2 tall = 16x32).
    /// Any player bullet pixel overlapping this cell footprint deals damage—so shooting a 2-cell-tall
    /// monster from either its floor level or a 1-cell-higher platform registers cleanly.
    /// </summary>
    public AABB ShootingHitbox
    {
        get
        {
            const float ts = PhysicsConstants.TileSize;
            float cellW = Type == MonsterType.MechaHound ? ts * 2.0f : ts;
            float cellH = Type == MonsterType.HeavyGuard ? ts * 2.0f : ts;
            float boxX = Position.X + (Width - cellW) * 0.5f;
            float boxY = Type switch
            {
                MonsterType.CeilingTurret => Position.Y,
                MonsterType.HoverDrone => Position.Y + (Height - cellH) * 0.5f,
                _ => Position.Y + Height - cellH
            };
            return new AABB(boxX, boxY, cellW, cellH);
        }
    }

    /// <summary>
    /// Calculates the defeat score reward quadratically based on the monster's maximum health.
    /// Formula: 50 * MaxHealth^2 (e.g. 2 HP -> 200, 3 HP -> 450, 6 HP -> 1800).
    /// </summary>
    public static int CalculateScoreReward(int maxHealth) => 50 * maxHealth * maxHealth;

    public void Spawn(int id, MonsterType type, Vector2f pos, float platformY = 0, int mazeSpawnIndex = -1)
    {
        Id = id;
        Type = type;
        PlatformY = platformY;
        MazeSpawnIndex = mazeSpawnIndex;
        IsActive = true;
        IsAlerted = false;
        TurnCooldown = 0.0f;
        AnimTimer = 0.0f;
        HitFlashTimer = 0.0f;
        Facing = Direction.Left;

        switch (type)
        {
            case MonsterType.PatrolDroid:
                Width = 14.0f;
                Height = 14.0f;
                Health = MaxHealth = 2;
                Velocity = new Vector2f(-35.0f, 0);
                ScoreReward = CalculateScoreReward(MaxHealth);
                TouchDamage = 1;
                ActionTimer = 1.1f;
                break;

            case MonsterType.HoverDrone:
                Width = 14.0f;
                Height = 12.0f;
                Health = MaxHealth = 2;
                Velocity = new Vector2f(-40.0f, 0);
                ScoreReward = CalculateScoreReward(MaxHealth);
                TouchDamage = 1;
                ActionTimer = 1.25f;
                break;

            case MonsterType.CeilingTurret:
                Width = 14.0f;
                Height = 12.0f;
                Health = MaxHealth = 3;
                Velocity = Vector2f.Zero;
                ScoreReward = CalculateScoreReward(MaxHealth);
                TouchDamage = 1;
                ActionTimer = 1.15f;
                break;

            case MonsterType.MechaHound:
                Width = 24.0f;
                Height = 14.0f;
                Health = MaxHealth = 3;
                Velocity = new Vector2f(-70.0f, 0);
                ScoreReward = CalculateScoreReward(MaxHealth);
                TouchDamage = 1;
                ActionTimer = 0.0f;
                break;

            case MonsterType.HeavyGuard:
                Width = 14.0f;
                Height = 26.0f;
                Health = MaxHealth = 6;
                Velocity = new Vector2f(-22.0f, 0);
                ScoreReward = CalculateScoreReward(MaxHealth);
                TouchDamage = 2;
                ActionTimer = 2.5f;
                break;
        }

        Position = pos;
        if (PlatformY > 0 && Type is MonsterType.PatrolDroid or MonsterType.MechaHound or MonsterType.HeavyGuard)
        {
            Position.Y = PlatformY - Height;
        }
    }

    public void Update(float dt, ITileMap grid, Vector2f playerPos, out bool wantsShoot, out Vector2f shootPos, out Vector2f shootVel, out int shootDamage, bool isGravityMode = true, bool heavyGuardMeleeOnly = false, bool aggressiveShooters = true)
    {
        wantsShoot = false;
        shootPos = Vector2f.Zero;
        shootVel = Vector2f.Zero;
        shootDamage = 1;

        if (!IsActive) return;

        AnimTimer += dt;
        if (HitFlashTimer > 0) HitFlashTimer -= dt;
        if (TurnCooldown > 0) TurnCooldown -= dt;

        int ts = PhysicsConstants.TileSize;

        switch (Type)
        {
            case MonsterType.PatrolDroid:
            case MonsterType.MechaHound:
            case MonsterType.HeavyGuard:
            {
                // Ensure feet strictly sit on top of the platform (never sink into or clip the platform)
                if (PlatformY > 0)
                {
                    Position.Y = PlatformY - Height;
                }

                // Edge and wall detection (sensor placed just in front of leading edge across full monster height)
                float checkX = Facing == Direction.Right ? Position.X + Width + 2.0f : Position.X - 2.0f;
                int checkCol = (int)MathF.Floor(checkX / ts);
                int topRow = (int)MathF.Floor((Position.Y + 1.0f) / ts);
                int bottomRow = (int)MathF.Floor((Position.Y + Height - 1.0f) / ts);
                int footRow = (int)MathF.Floor((Position.Y + Height + 2.0f) / ts);

                bool hitWall = false;
                for (int r = topRow; r <= bottomRow; r++)
                {
                    if (AabbCollisionResolver.IsSolid(grid.GetTile(checkCol, r)))
                    {
                        hitWall = true;
                        break;
                    }
                }

                TileType groundTile = grid.GetTile(checkCol, footRow);
                bool hitLedge = groundTile is TileType.Empty or TileType.Hazard or TileType.Ladder;

                float baseSpeed = Type switch
                {
                    MonsterType.MechaHound => IsAlerted ? 125.0f : 70.0f,
                    MonsterType.HeavyGuard => heavyGuardMeleeOnly ? (IsAlerted ? 74.0f : 34.0f) : 22.0f,
                    _ => 35.0f
                };

                if ((hitWall || hitLedge) && TurnCooldown <= 0f)
                {
                    Facing = Facing == Direction.Right ? Direction.Left : Direction.Right;
                    TurnCooldown = 0.25f;
                    Velocity.X = Facing == Direction.Right ? baseSpeed : -baseSpeed;
                }

                // Melee-only HeavyGuard (Nature Stag Beetle): charges aggressively at player with snapping claws instead of shooting!
                if (Type == MonsterType.HeavyGuard && heavyGuardMeleeOnly)
                {
                    float dx = playerPos.X - Position.X;
                    float dy = MathF.Abs(playerPos.Y - Position.Y);
                    if (MathF.Abs(dx) < 180.0f && dy < 56.0f)
                    {
                        IsAlerted = true;
                        Direction desiredFacing = dx >= 0 ? Direction.Right : Direction.Left;
                        if (desiredFacing != Facing && TurnCooldown <= 0f && MathF.Abs(dx) > 6.0f)
                        {
                            // Verify turning toward player won't immediately walk into a wall or off a ledge
                            float desiredCheckX = desiredFacing == Direction.Right ? Position.X + Width + 2.0f : Position.X - 2.0f;
                            int desiredCheckCol = (int)MathF.Floor(desiredCheckX / ts);
                            TileType desiredGround = grid.GetTile(desiredCheckCol, footRow);
                            bool desiredBlocked = desiredGround is TileType.Empty or TileType.Hazard or TileType.Ladder;
                            if (!desiredBlocked)
                            {
                                for (int r = topRow; r <= bottomRow; r++)
                                {
                                    if (grid.GetTile(desiredCheckCol, r) is TileType.Solid or TileType.Border or TileType.Crate)
                                    {
                                        desiredBlocked = true;
                                        break;
                                    }
                                }
                            }
                            if (!desiredBlocked)
                            {
                                Facing = desiredFacing;
                                TurnCooldown = 0.20f;
                            }
                        }
                        Velocity.X = Facing == Direction.Right ? 74.0f : -74.0f;
                        AnimTimer += dt * 1.1f; // Fast aggressive pincer-snapping cadence while charging at player!
                    }
                    else if (IsAlerted)
                    {
                        Velocity.X = Facing == Direction.Right ? 74.0f : -74.0f;
                    }
                }

                // MechaHound alert / vision trigger: if player is ahead on the same plane, alert and sprint
                if (Type == MonsterType.MechaHound && !IsAlerted)
                {
                    float dx = playerPos.X - Position.X;
                    float dy = MathF.Abs(playerPos.Y - Position.Y);
                    if (dy < 36.0f && ((Facing == Direction.Right && dx > 0 && dx < 120.0f) || (Facing == Direction.Left && dx < 0 && dx > -120.0f)))
                    {
                        IsAlerted = true;
                        Velocity.X = Facing == Direction.Right ? 125.0f : -125.0f;
                    }
                }

                // Rescue if monster somehow starts overlapping a solid block (e.g. adjacent wall/crate)
                if (TryFindBlockingWallCol(grid, Position.X, Position.Y + 1.0f, Width, Height - 2.0f, Velocity.X, ts, out int stuckCol))
                {
                    float pushLeftX = stuckCol * ts - Width - 0.5f;
                    float pushRightX = (stuckCol + 1) * ts + 0.5f;
                    bool leftFree = !TryFindBlockingWallCol(grid, pushLeftX, Position.Y + 1.0f, Width, Height - 2.0f, -1f, ts, out _);
                    bool rightFree = !TryFindBlockingWallCol(grid, pushRightX, Position.Y + 1.0f, Width, Height - 2.0f, 1f, ts, out _);
                    if (leftFree && (!rightFree || MathF.Abs(pushLeftX - Position.X) <= MathF.Abs(pushRightX - Position.X)))
                    {
                        Position.X = pushLeftX;
                        Facing = Direction.Left;
                        Velocity.X = -baseSpeed;
                    }
                    else if (rightFree)
                    {
                        Position.X = pushRightX;
                        Facing = Direction.Right;
                        Velocity.X = baseSpeed;
                    }
                }

                // Hard solid-wall collision clamping (never ignored during TurnCooldown!)
                float nextGroundX = Position.X + Velocity.X * dt;
                if (TryFindBlockingWallCol(grid, nextGroundX, Position.Y + 1.0f, Width, Height - 2.0f, Velocity.X, ts, out int wallCol))
                {
                    float clampedX = Velocity.X > 0
                        ? wallCol * ts - Width - 0.5f
                        : (wallCol + 1) * ts + 0.5f;
                    if (!TryFindBlockingWallCol(grid, clampedX, Position.Y + 1.0f, Width, Height - 2.0f, -Velocity.X, ts, out _))
                    {
                        Position.X = clampedX;
                    }
                    Facing = Facing == Direction.Right ? Direction.Left : Direction.Right;
                    Velocity.X = Facing == Direction.Right ? baseSpeed : -baseSpeed;
                    TurnCooldown = 0.20f;
                }
                else
                {
                    Position.X = nextGroundX;
                }

                // Aggressive ground shooting:
                // - HeavyGuard spots player, faces them, and fires fast heavy bolts every 1.45s (disabled for melee-only Nature Stag Beetle!)
                // - PatrolDroid spots player on same horizontal tier and fires rapid blaster bolts every 1.85s!
                if (Type == MonsterType.HeavyGuard && !heavyGuardMeleeOnly)
                {
                    float dxP = (playerPos.X + 8.0f) - (Position.X + Width * 0.5f);
                    float dyP = (playerPos.Y + 12.0f) - (Position.Y + Height * 0.5f);
                    if (aggressiveShooters && MathF.Abs(dxP) < 220.0f && MathF.Abs(dyP) < 52.0f)
                    {
                        Facing = dxP >= 0 ? Direction.Right : Direction.Left;
                    }

                    ActionTimer -= dt;
                    if (ActionTimer <= 0)
                    {
                        ActionTimer = aggressiveShooters ? 1.45f : 2.5f;
                        wantsShoot = true;
                        shootDamage = 2;
                        // In gravity mode, align bullet Y (Position.Y + 12 = platformTop - 14) with a grounded player's shot (platformTop - 14) so head-on shots cancel out
                        float shootOffsetY = isGravityMode ? 12.0f : 6.0f;
                        shootPos = new Vector2f(Facing == Direction.Right ? Position.X + Width + 2 : Position.X - 8, Position.Y + shootOffsetY);
                        float hgSpeed = aggressiveShooters ? 210.0f : 180.0f;
                        shootVel = new Vector2f(Facing == Direction.Right ? hgSpeed : -hgSpeed, 0);
                    }
                }
                else if (Type == MonsterType.PatrolDroid && aggressiveShooters)
                {
                    float dxP = (playerPos.X + 8.0f) - (Position.X + Width * 0.5f);
                    float dyP = (playerPos.Y + 12.0f) - (Position.Y + Height * 0.5f);
                    if (MathF.Abs(dxP) < 175.0f && MathF.Abs(dyP) < 24.0f)
                    {
                        Facing = dxP >= 0 ? Direction.Right : Direction.Left;
                        ActionTimer -= dt;
                        if (ActionTimer <= 0)
                        {
                            ActionTimer = 1.85f;
                            wantsShoot = true;
                            shootDamage = 1;
                            shootPos = new Vector2f(Facing == Direction.Right ? Position.X + Width + 2 : Position.X - 6, Position.Y + 4.0f);
                            shootVel = new Vector2f(Facing == Direction.Right ? 175.0f : -175.0f, 0);
                        }
                    }
                }
                break;
            }

            case MonsterType.HoverDrone:
            {
                // Horizontal flight with full-height solid-wall collision clamping (never clips into solid blocks)
                float speed = IsAlerted ? 55.0f : 40.0f;
                float checkX = Facing == Direction.Right ? Position.X + Width + 2.0f : Position.X - 2.0f;
                int checkCol = (int)MathF.Floor(checkX / ts);
                int topCheckRow = (int)MathF.Floor((Position.Y + 0.5f) / ts);
                int bottomCheckRow = (int)MathF.Floor((Position.Y + Height - 0.5f) / ts);

                bool wallAhead = false;
                for (int r = topCheckRow; r <= bottomCheckRow; r++)
                {
                    if (AabbCollisionResolver.IsSolid(grid.GetTile(checkCol, r)))
                    {
                        wallAhead = true;
                        break;
                    }
                }

                if (wallAhead)
                {
                    Facing = Facing == Direction.Right ? Direction.Left : Direction.Right;
                    Velocity.X = Facing == Direction.Right ? speed : -speed;
                }

                float nextHoverX = Position.X + Velocity.X * dt;
                if (TryFindBlockingWallCol(grid, nextHoverX, Position.Y + 0.5f, Width, Height - 1.0f, Velocity.X, ts, out int hoverWallCol))
                {
                    Position.X = Velocity.X > 0
                        ? hoverWallCol * ts - Width - 0.5f
                        : (hoverWallCol + 1) * ts + 0.5f;
                    Facing = Facing == Direction.Right ? Direction.Left : Direction.Right;
                    Velocity.X = Facing == Direction.Right ? speed : -speed;
                }
                else
                {
                    Position.X = nextHoverX;
                }

                // Frame-rate-independent hover oscillation + diagonal vertical tracking in zero-G/flight modes
                // so flying players (Underwater, Space, Butterfly, Fly) are actively pursued onto their Y lane!
                float verticalTrackVel = 0.0f;
                if (!isGravityMode)
                {
                    float distPlayerX = MathF.Abs((playerPos.X + 8.0f) - (Position.X + Width * 0.5f));
                    float dyPlayer = (playerPos.Y + 8.0f) - (Position.Y + Height * 0.5f);
                    if (distPlayerX < 145.0f && MathF.Abs(dyPlayer) < 120.0f)
                    {
                        IsAlerted = true;
                        if (MathF.Abs(dyPlayer) > 6.0f)
                        {
                            verticalTrackVel = MathF.Sign(dyPlayer) * 30.0f;
                        }
                    }
                }

                float nextY = Position.Y + (verticalTrackVel - MathF.Sin(AnimTimer * 3.5f) * 14.0f) * dt;
                int bodyMinCol = (int)MathF.Floor((Position.X + 0.5f) / ts);
                int bodyMaxCol = (int)MathF.Floor((Position.X + Width - 0.5f) / ts);

                float minSafeY = ts;
                float maxSafeY = (grid.HeightTiles - 2) * ts;
                int feetRow = (int)MathF.Floor((nextY + Height + 1.0f) / ts);
                int headRow = (int)MathF.Floor((nextY - 1.0f) / ts);
                for (int c = bodyMinCol; c <= bodyMaxCol; c++)
                {
                    TileType belowTile = grid.GetTile(c, feetRow);
                    if (belowTile is TileType.Solid or TileType.Border or TileType.Crate or TileType.OneWayPlatform)
                    {
                        maxSafeY = MathF.Min(maxSafeY, feetRow * ts - Height - 2.0f);
                    }

                    TileType aboveTile = grid.GetTile(c, headRow);
                    if (aboveTile is TileType.Solid or TileType.Border or TileType.Crate)
                    {
                        minSafeY = MathF.Max(minSafeY, (headRow + 1) * ts + 1.0f);
                    }
                }

                if (minSafeY <= maxSafeY)
                {
                    Position.Y = Math.Clamp(nextY, minSafeY, maxSafeY);
                }

                ActionTimer -= dt;
                if (ActionTimer <= 0)
                {
                    float dxP = (playerPos.X + 8.0f) - (Position.X + Width * 0.5f);
                    float dyP = (playerPos.Y + 12.0f) - (Position.Y + Height * 0.5f);
                    bool playerInRange = aggressiveShooters && MathF.Abs(dxP) < 210.0f && MathF.Abs(dyP) < 120.0f;
                    if (playerInRange)
                    {
                        Facing = dxP >= 0 ? Direction.Right : Direction.Left;
                    }

                    ActionTimer = aggressiveShooters ? (playerInRange ? 1.55f : 2.35f) : 3.0f;
                    wantsShoot = true;
                    shootDamage = 1;
                    shootPos = new Vector2f(Facing == Direction.Right ? Position.X + Width + 2 : Position.X - 6, Position.Y + 4);

                    if (playerInRange && MathF.Abs(dyP) > 14.0f)
                    {
                        // Aimed diagonal bolt straight toward the player!
                        float dist = MathF.Sqrt(dxP * dxP + dyP * dyP);
                        float aimSpeed = 215.0f;
                        shootVel = new Vector2f((dxP / dist) * aimSpeed, (dyP / dist) * aimSpeed);
                    }
                    else
                    {
                        float hSpeed = aggressiveShooters ? 215.0f : 200.0f;
                        shootVel = new Vector2f(Facing == Direction.Right ? hSpeed : -hSpeed, 0);
                    }
                }
                break;
            }

            case MonsterType.CeilingTurret:
            {
                // Stationary ceiling turret: faces toward player X and fires aggressively downward (angled toward nearby players!)
                float dxP = (playerPos.X + 8.0f) - (Position.X + Width * 0.5f);
                float dyP = (playerPos.Y + 10.0f) - (Position.Y + Height);
                Facing = dxP >= 0 ? Direction.Right : Direction.Left;

                ActionTimer -= dt;
                if (ActionTimer <= 0)
                {
                    ActionTimer = aggressiveShooters ? 1.35f : 2.2f;
                    wantsShoot = true;
                    shootDamage = 1;
                    shootPos = new Vector2f(Position.X + Width * 0.5f - 2.0f, Position.Y + Height + 2.0f);

                    if (aggressiveShooters && dyP > 16.0f && MathF.Abs(dxP) < 130.0f)
                    {
                        // Aim downward cone (up to +-35 degrees) toward the player below!
                        float angle = Math.Clamp(MathF.Atan2(dxP, dyP), -0.61f, 0.61f);
                        float turretSpeed = 190.0f;
                        shootVel = new Vector2f(MathF.Sin(angle) * turretSpeed, MathF.Cos(angle) * turretSpeed);
                    }
                    else
                    {
                        shootVel = new Vector2f(0, aggressiveShooters ? 185.0f : 160.0f);
                    }
                }
                break;
            }
        }
    }

    public void TakeDamage(int amount)
    {
        Health -= amount;
        HitFlashTimer = 0.2f;
        if (Health <= 0)
        {
            IsActive = false;
        }
    }

    public void TakeDamage(int amount, Vector2f playerPos)
    {
        TakeDamage(amount);
        if (!IsActive) return;

        // Turn towards the player when shot
        Facing = playerPos.X > Position.X ? Direction.Right : Direction.Left;

        if (Type == MonsterType.MechaHound)
        {
            IsAlerted = true;
            const float sprintSpeed = 125.0f;
            Velocity.X = Facing == Direction.Right ? sprintSpeed : -sprintSpeed;
        }
        else if (Type is MonsterType.PatrolDroid or MonsterType.HeavyGuard)
        {
            float speed = Type == MonsterType.HeavyGuard ? 26.0f : 45.0f;
            Velocity.X = Facing == Direction.Right ? speed : -speed;
            if (Type == MonsterType.HeavyGuard)
            {
                // Immediate retaliation: ready blaster to return fire
                ActionTimer = MathF.Min(ActionTimer, 0.4f);
            }
        }
        else if (Type == MonsterType.HoverDrone)
        {
            IsAlerted = true;
            Velocity.X = Facing == Direction.Right ? 55.0f : -55.0f;
            ActionTimer = MathF.Min(ActionTimer, 0.5f);
        }
    }

    private static bool TryFindBlockingWallCol(
        ITileMap grid,
        float x,
        float y,
        float width,
        float height,
        float vx,
        int ts,
        out int blockingCol)
    {
        blockingCol = 0;
        int minCol = (int)MathF.Floor((x + 0.25f) / ts);
        int maxCol = (int)MathF.Floor((x + width - 0.25f) / ts);
        int minRow = (int)MathF.Floor(y / ts);
        int maxRow = (int)MathF.Floor((y + height) / ts);

        if (vx >= 0)
        {
            for (int c = minCol; c <= maxCol; c++)
            {
                for (int r = minRow; r <= maxRow; r++)
                {
                    if (AabbCollisionResolver.IsSolid(grid.GetTile(c, r)))
                    {
                        blockingCol = c;
                        return true;
                    }
                }
            }
        }
        else
        {
            for (int c = maxCol; c >= minCol; c--)
            {
                for (int r = minRow; r <= maxRow; r++)
                {
                    if (AabbCollisionResolver.IsSolid(grid.GetTile(c, r)))
                    {
                        blockingCol = c;
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
