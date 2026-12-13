using System;
using JumpRunShoot.Engine.Audio;
using JumpRunShoot.Engine.Input;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.World;

namespace JumpRunShoot.Engine.Entities;

public sealed class PlayerEntity
{
    public Vector2f Position;
    public Vector2f Velocity;
    public Direction Facing = Direction.Right;
    public PlayerState State = PlayerState.Idle;
    public bool IsGrounded;

    public const float BoxWidth = PhysicsConstants.PlayerWidth;
    public const float BoxHeight = PhysicsConstants.PlayerHeight;
    public static readonly Vector2f BoxOffset = new(2.0f, 2.0f);
    public const float CrouchBoxHeight = 9.0f;
    public const float CrouchBoxOffsetY = 15.0f; // Feet stay at Position.Y + 24; head sits at platformTop - 9 (ducks under 2x1 bear shots at -14..-10 and fits 1-cell 16px tunnels!)
    public const float LowProfileBoxHeight = 12.0f;
    public const float LowProfileBoxOffsetY = 12.0f; // 1-cell-high grounded Caterpillar hitbox (feet stay at Position.Y + 24)
    public const float CrouchTransitionDuration = 0.12f;
    public const float ShootAnimDuration = 0.16f;
    public const float MetamorphosisDuration = 0.65f;

    public int Health = 8;
    public const int MaxHealth = 8;
    public int Score = 0;
    public const float PostHitInvulnerabilityDuration = 2.0f; // Increased temporary i-frames after taking damage
    public const float InvulnerabilityPowerupDuration = 10.0f; // 10s temporary invulnerability powerup per pickup
    public float InvulnerabilityTimer = 0.0f;
    public float InvulnerabilityPowerupTimer = 0.0f; // Cumulative invulnerability powerup duration
    public bool HasInvulnerabilityPowerup => InvulnerabilityPowerupTimer > 0.0f;
    public float AnimTimer = 0.0f;
    public float ClimbAnimTimer = 0.0f;
    public float ShootAnimTimer = 0.0f;
    public bool IsCrouching = false;
    public float CrouchTimer = 0.0f;
    public float CrouchWalkAnimTimer = 0.0f;
    public bool IsLowProfile = false;
    public bool IsButterflyForm = false;
    public float MetamorphosisTimer = 0.0f;
    public bool MetamorphosisToButterfly = false;
    public bool IsGodMode = false;
    public bool IsFlying = false;
    public bool IsNoClip = false;

    // Powerups (Retained indefinitely until damage is taken)
    public bool HasRapidFire = false;
    public bool HasHighJumpBoots = false;
    public bool HasItemMagnet = false;
    public bool HasPiercingPlasma = false;
    public float ShootCooldown = 0.0f;
    public bool PendingShoot = false;
    public bool IsClimbing = false;
    public float StepTimer = 0.0f;
    public float DropThroughTimer = 0.0f;
    public AudioEvent PendingAudioEvents = AudioEvent.None;

    public AABB BoundingBox
    {
        get
        {
            if (IsCrouching)
                return new(Position.X + BoxOffset.X, Position.Y + CrouchBoxOffsetY, BoxWidth, CrouchBoxHeight);
            if (IsLowProfile && !IsFlying && !IsClimbing)
                return new(Position.X + BoxOffset.X, Position.Y + LowProfileBoxOffsetY, BoxWidth, LowProfileBoxHeight);
            return new(Position.X + BoxOffset.X, Position.Y + BoxOffset.Y, BoxWidth, BoxHeight);
        }
    }

    public PlayerEntity(Vector2f startPosition)
    {
        Reset(startPosition);
    }

    public void Reset(Vector2f startPosition)
    {
        Position = startPosition;
        Velocity = Vector2f.Zero;
        Facing = Direction.Right;
        State = PlayerState.Idle;
        IsGrounded = false;
        Health = MaxHealth;
        Score = 0;
        IsFlying = false;
        InvulnerabilityTimer = 0.0f;
        DropThroughTimer = 0.0f;
        InvulnerabilityPowerupTimer = 0.0f;
        AnimTimer = 0.0f;
        ClimbAnimTimer = 0.0f;
        ShootAnimTimer = 0.0f;
        IsCrouching = false;
        CrouchTimer = 0.0f;
        CrouchWalkAnimTimer = 0.0f;
        IsLowProfile = false;
        IsButterflyForm = false;
        MetamorphosisTimer = 0.0f;
        MetamorphosisToButterfly = false;
        HasRapidFire = false;
        HasHighJumpBoots = false;
        HasItemMagnet = false;
        HasPiercingPlasma = false;
        ShootCooldown = 0.0f;
        PendingShoot = false;
        IsClimbing = false;
        StepTimer = 0.0f;
        PendingAudioEvents = AudioEvent.None;
    }

    public bool TryConsumeShoot(out Vector2f spawnPos, out Vector2f vel)
    {
        if (PendingShoot)
        {
            PendingShoot = false;
            ShootAnimTimer = ShootAnimDuration;
            float bulletX = Facing == Direction.Right ? Position.X + BoxWidth + 2.0f : Position.X - 6.0f;
            float bulletY = IsCrouching
                ? Position.Y + 17.0f
                : (IsLowProfile && !IsFlying && !IsClimbing ? Position.Y + 15.0f : Position.Y + 10.0f);
            spawnPos = new Vector2f(bulletX, bulletY);
            float speed = PhysicsConstants.ProjectileSpeed;
            vel = new Vector2f(Facing == Direction.Right ? speed : -speed, 0);
            return true;
        }
        spawnPos = Vector2f.Zero;
        vel = Vector2f.Zero;
        return false;
    }

    /// <summary>
    /// Checks whether the upper standing head region above a crouched player is clear of Solid, Border, or Crate tiles.
    /// </summary>
    public bool CanStandUp(ITileMap grid)
    {
        if (IsNoClip) return true;
        int ts = PhysicsConstants.TileSize;
        float standingTopY = (IsLowProfile && !IsFlying && !IsClimbing)
            ? Position.Y + LowProfileBoxOffsetY
            : Position.Y + BoxOffset.Y;
        int minCol = (int)MathF.Floor((Position.X + BoxOffset.X + 0.01f) / ts);
        int maxCol = (int)MathF.Floor((Position.X + BoxOffset.X + BoxWidth - 0.01f) / ts);
        int minRow = (int)MathF.Floor((standingTopY + 0.01f) / ts);
        int maxRow = (int)MathF.Floor((Position.Y + CrouchBoxOffsetY - 0.01f) / ts);

        for (int r = minRow; r <= maxRow; r++)
        {
            for (int c = minCol; c <= maxCol; c++)
            {
                if (grid.GetTile(c, r) is TileType.Solid or TileType.Border or TileType.Crate)
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Returns true if the player is standing purely on a OneWayPlatform (and not on Solid/Border/Crate ground),
    /// so Down + Jump drops through one-way platforms while Down + Jump on solid ground performs a crouch-jump.
    /// </summary>
    private bool IsStandingOnOneWayPlatform(ITileMap grid)
    {
        int ts = PhysicsConstants.TileSize;
        int minCol = (int)MathF.Floor((Position.X + BoxOffset.X + 0.01f) / ts);
        int maxCol = (int)MathF.Floor((Position.X + BoxOffset.X + BoxWidth - 0.01f) / ts);
        int belowRow = (int)MathF.Floor((Position.Y + BoxOffset.Y + BoxHeight + 1.0f) / ts);
        bool hasOneWay = false;
        for (int c = minCol; c <= maxCol; c++)
        {
            TileType t = grid.GetTile(c, belowRow);
            if (AabbCollisionResolver.IsSolid(t)) return false;
            if (t == TileType.OneWayPlatform) hasOneWay = true;
        }
        return hasOneWay;
    }

    public void Update(float dt, IInputSource input, ITileMap grid, bool allowCrouch = true)
    {
        AnimTimer += dt;
        if (ShootAnimTimer > 0) ShootAnimTimer = MathF.Max(0.0f, ShootAnimTimer - dt);
        if (MetamorphosisTimer > 0) MetamorphosisTimer = MathF.Max(0.0f, MetamorphosisTimer - dt);
        if (InvulnerabilityTimer > 0)
        {
            InvulnerabilityTimer = MathF.Max(0.0f, InvulnerabilityTimer - dt);
        }
        if (InvulnerabilityPowerupTimer > 0)
        {
            InvulnerabilityPowerupTimer = MathF.Max(0.0f, InvulnerabilityPowerupTimer - dt);
            if (InvulnerabilityPowerupTimer == 0.0f)
            {
                // Brief fade-out grace i-frames so player isn't killed on the exact tick the shield expires
                InvulnerabilityTimer = MathF.Max(InvulnerabilityTimer, 0.75f);
            }
        }
        if (ShootCooldown > 0) ShootCooldown -= dt;

        bool moveLeft = input.IsDown(GameAction.MoveLeft);
        bool moveRight = input.IsDown(GameAction.MoveRight);
        bool isRunning = input.IsDown(GameAction.Run);
        bool moveDown = input.IsDown(GameAction.MoveDown);
        bool moveUp = input.IsDown(GameAction.MoveUp);
        bool jumpPressed = input.JustPressed(GameAction.Jump);
        bool jumpReleased = input.JustReleased(GameAction.Jump);
        bool shootPressed = input.JustPressed(GameAction.Shoot) || (HasRapidFire && input.IsDown(GameAction.Shoot));

        // Shooting Trigger
        if (shootPressed && ShootCooldown <= 0)
        {
            PendingShoot = true;
            ShootCooldown = HasRapidFire ? 0.12f : 0.24f;
        }

        // Ladder Climbing Detection
        int ts = PhysicsConstants.TileSize;
        int ladderMinCol = (int)MathF.Floor((Position.X + BoxOffset.X) / ts);
        int ladderMaxCol = (int)MathF.Floor((Position.X + BoxOffset.X + BoxWidth - 0.001f) / ts);
        int ladderMinRow = (int)MathF.Floor((Position.Y + BoxOffset.Y) / ts);
        int ladderMaxRow = (int)MathF.Floor((Position.Y + BoxOffset.Y + BoxHeight - 0.001f) / ts);

        bool touchesLadder = false;
        int ladderCol = ladderMinCol;
        for (int r = ladderMinRow; r <= ladderMaxRow; r++)
        {
            for (int c = ladderMinCol; c <= ladderMaxCol; c++)
            {
                if (grid.GetTile(c, r) == TileType.Ladder)
                {
                    touchesLadder = true;
                    ladderCol = c;
                    break;
                }
            }
            if (touchesLadder) break;
        }

        // If standing above a ladder and pressing down, grab the ladder
        if (!touchesLadder && moveDown && IsGrounded)
        {
            int belowRow = (int)MathF.Floor((Position.Y + BoxOffset.Y + BoxHeight + 2.0f) / ts);
            for (int c = ladderMinCol; c <= ladderMaxCol; c++)
            {
                if (grid.GetTile(c, belowRow) == TileType.Ladder)
                {
                    touchesLadder = true;
                    ladderCol = c;
                    Position.X = ladderCol * ts;
                    Position.Y += 4.0f;
                    break;
                }
            }
        }

        bool dropThrough = false;
        if (DropThroughTimer > 0.0f)
        {
            DropThroughTimer -= dt;
            dropThrough = true;
        }

        if (IsFlying)
        {
            IsClimbing = false;
            IsCrouching = false;
            CrouchTimer = 0.0f;
            float flightSpeed = isRunning ? PhysicsConstants.RunSpeed * 1.25f : PhysicsConstants.WalkSpeed * 1.25f;

            // 1. Flight Horizontal Locomotion (WASD: A / D or Arrow Keys)
            if (moveLeft && !moveRight)
            {
                Facing = Direction.Left;
                Velocity.X = -flightSpeed;
            }
            else if (moveRight && !moveLeft)
            {
                Facing = Direction.Right;
                Velocity.X = flightSpeed;
            }
            else
            {
                Velocity.X = 0;
            }

            // 2. Flight Vertical Locomotion (WASD: W / S, Arrow Keys, or Jump Key)
            bool up = moveUp || input.IsDown(GameAction.Jump);
            if (up && !moveDown)
            {
                Velocity.Y = -flightSpeed;
            }
            else if (moveDown && !up)
            {
                Velocity.Y = flightSpeed;
                dropThrough = true;
            }
            else
            {
                Velocity.Y = 0; // Hover in place: zero vertical movement, no gravity
            }
        }
        else if (touchesLadder && !IsCrouching && (moveUp || (moveDown && !IsGrounded) || (IsClimbing && !IsGrounded)))
        {
            if (jumpPressed)
            {
                // Leap off ladder
                Velocity.Y = HasHighJumpBoots ? PhysicsConstants.HighJumpSpeed : PhysicsConstants.JumpSpeed;
                IsClimbing = false;
                IsGrounded = false;
                PendingAudioEvents |= AudioEvent.PlayerJump;
            }
            else
            {
                IsClimbing = true;
                IsGrounded = false;
                IsCrouching = false;
                CrouchTimer = 0.0f;
                dropThrough = moveDown;

                if (moveUp)
                {
                    Velocity.Y = -PhysicsConstants.ClimbSpeed;
                    ClimbAnimTimer += dt;
                }
                else if (moveDown)
                {
                    Velocity.Y = PhysicsConstants.ClimbSpeed;
                    ClimbAnimTimer += dt;
                }
                else
                {
                    Velocity.Y = 0; // Hold position on ladder (paws stay frozen!)
                }

                if (moveLeft && !moveRight)
                {
                    Facing = Direction.Left;
                    Velocity.X = -PhysicsConstants.WalkSpeed * 0.6f;
                }
                else if (moveRight && !moveLeft)
                {
                    Facing = Direction.Right;
                    Velocity.X = PhysicsConstants.WalkSpeed * 0.6f;
                }
                else
                {
                    Velocity.X = 0;
                    if (moveUp || moveDown)
                    {
                        Position.X = ladderCol * ts;
                    }
                }
            }
        }
        else
        {
            IsClimbing = false;

            // Crouch state (gravity levels only):
            // - Holding Down on ground OR mid-air (when not dropping through a one-way platform) tucks into 1-cell crouch,
            //   allowing players to jump/tuck directly into elevated 1-cell tunnels.
            // - Stays crouched under low 1-cell ceilings even after releasing Down until standing headroom is clear.
            if (!allowCrouch)
            {
                IsCrouching = false;
                CrouchTimer = 0.0f;
                CrouchWalkAnimTimer = 0.0f;
            }
            else if (moveDown && DropThroughTimer <= 0.0f && !(IsGrounded && jumpPressed && IsStandingOnOneWayPlatform(grid)))
            {
                if (!IsCrouching)
                {
                    IsCrouching = true;
                    // Mid-air tuck skips straight to the tucked pose so jumping into 1-cell tunnels looks crisp immediately
                    CrouchTimer = IsGrounded ? 0.0f : CrouchTransitionDuration;
                    CrouchWalkAnimTimer = 0.0f;
                }
                else
                {
                    CrouchTimer += dt;
                }
            }
            else if (IsCrouching)
            {
                if (CanStandUp(grid) && !moveDown)
                {
                    IsCrouching = false;
                    CrouchTimer = 0.0f;
                    CrouchWalkAnimTimer = 0.0f;
                }
                else
                {
                    CrouchTimer += dt;
                }
            }

            // 1. Horizontal Locomotion (Walk / Run / Crouch-Crawl / Air-Crouch / Friction)
            float targetSpeed = IsCrouching
                ? (IsGrounded ? 60.0f : PhysicsConstants.WalkSpeed)
                : (isRunning ? PhysicsConstants.RunSpeed : PhysicsConstants.WalkSpeed);
            float accel = PhysicsConstants.Acceleration;
            float friction = IsGrounded ? PhysicsConstants.Friction : PhysicsConstants.AirFriction;

            if (moveLeft && !moveRight)
            {
                Facing = Direction.Left;
                Velocity.X = MathF.Max(Velocity.X - accel * dt, -targetSpeed);
            }
            else if (moveRight && !moveLeft)
            {
                Facing = Direction.Right;
                Velocity.X = MathF.Min(Velocity.X + accel * dt, targetSpeed);
            }
            else
            {
                if (Velocity.X > 0)
                {
                    Velocity.X = MathF.Max(0, Velocity.X - friction * dt);
                }
                else if (Velocity.X < 0)
                {
                    Velocity.X = MathF.Min(0, Velocity.X + friction * dt);
                }
            }

            // 2. Vertical Locomotion & Variable Jumping
            if (jumpPressed && IsGrounded)
            {
                if (moveDown && IsStandingOnOneWayPlatform(grid))
                {
                    if (CanStandUp(grid))
                    {
                        IsCrouching = false;
                        CrouchTimer = 0.0f;
                        CrouchWalkAnimTimer = 0.0f;
                    }
                    DropThroughTimer = 0.20f;
                    dropThrough = true;
                    Velocity.Y = 60.0f; // slight push down
                    IsGrounded = false;
                }
                else if (moveDown && allowCrouch)
                {
                    // Crouch-jump from solid ground: leap upward while staying tucked so player can hop directly into elevated 1-cell tunnels!
                    IsCrouching = true;
                    CrouchTimer = CrouchTransitionDuration;
                    CrouchWalkAnimTimer = 0.0f;
                    Velocity.Y = HasHighJumpBoots ? PhysicsConstants.HighJumpSpeed : PhysicsConstants.JumpSpeed;
                    IsGrounded = false;
                    PendingAudioEvents |= AudioEvent.PlayerJump;
                }
                else if (!IsCrouching || CanStandUp(grid))
                {
                    IsCrouching = false;
                    CrouchTimer = 0.0f;
                    CrouchWalkAnimTimer = 0.0f;
                    Velocity.Y = HasHighJumpBoots ? PhysicsConstants.HighJumpSpeed : PhysicsConstants.JumpSpeed;
                    IsGrounded = false;
                    PendingAudioEvents |= AudioEvent.PlayerJump;
                }
            }
            else if (jumpReleased && Velocity.Y < PhysicsConstants.VariableJumpCutSpeed)
            {
                // Variable jump height: releasing jump key cuts upward momentum in half
                Velocity.Y = PhysicsConstants.VariableJumpCutSpeed;
            }

            // Gravity (only when not climbing)
            Velocity.Y = MathF.Min(Velocity.Y + PhysicsConstants.Gravity * dt, PhysicsConstants.MaxFallSpeed);
        }

        // 3. AABB Collision Resolution against Tile Grid (1-cell crouch box, or 1-cell low-profile Caterpillar box)
        float activeBoxHeight = IsCrouching
            ? CrouchBoxHeight
            : (IsLowProfile && !IsFlying && !IsClimbing ? LowProfileBoxHeight : BoxHeight);
        Vector2f activeBoxOffset = IsCrouching
            ? new Vector2f(BoxOffset.X, CrouchBoxOffsetY)
            : (IsLowProfile && !IsFlying && !IsClimbing ? new Vector2f(BoxOffset.X, LowProfileBoxOffsetY) : BoxOffset);
        var collision = AabbCollisionResolver.MoveAndCollide(
            ref Position,
            ref Velocity,
            BoxWidth,
            activeBoxHeight,
            activeBoxOffset,
            grid,
            dt,
            dropThroughOneWay: dropThrough,
            noClip: IsNoClip);

        IsGrounded = collision.IsGrounded;
        if (IsGrounded) IsClimbing = false;

        // Hazard collision (Spikes deal 2 damage pips + knockback)
        if (collision.HitHazard && InvulnerabilityTimer <= 0 && !HasInvulnerabilityPowerup)
        {
            TakeDamage(2);
            Velocity.Y = -150.0f;
            IsClimbing = false;
            PendingAudioEvents |= AudioEvent.PlayerDamage;
        }

        // 4. Update Animation State & Footstep Audio
        if (IsClimbing)
        {
            State = PlayerState.Climbing;
            StepTimer = 0.0f;
        }
        else if (IsFlying)
        {
            State = (Velocity.X != 0 || Velocity.Y != 0)
                ? PlayerState.Walking
                : (IsGrounded ? PlayerState.Idle : PlayerState.Jumping);
            StepTimer = 0.0f;
        }
        else if (IsCrouching)
        {
            State = PlayerState.Crouching;
            if (IsGrounded && MathF.Abs(Velocity.X) > 5.0f)
            {
                CrouchWalkAnimTimer += dt;
                StepTimer += dt;
                if (StepTimer >= 0.26f)
                {
                    StepTimer = 0.0f;
                    PendingAudioEvents |= AudioEvent.PlayerStep;
                }
            }
            else
            {
                CrouchWalkAnimTimer = 0.0f;
                StepTimer = 0.0f;
            }
        }
        else if (!IsGrounded)
        {
            State = Velocity.Y < 0 ? PlayerState.Jumping : PlayerState.Falling;
            StepTimer = 0.0f;
        }
        else if (MathF.Abs(Velocity.X) > 10.0f)
        {
            State = isRunning ? PlayerState.Running : PlayerState.Walking;

            // Footstep audio: running accelerates cadence by ~50% (0.18s vs 0.28s)
            float stepInterval = isRunning ? 0.18f : 0.28f;
            StepTimer += dt;
            if (StepTimer >= stepInterval)
            {
                StepTimer = 0.0f;
                PendingAudioEvents |= isRunning ? AudioEvent.PlayerRunStep : AudioEvent.PlayerStep;
            }
        }
        else
        {
            State = PlayerState.Idle;
            StepTimer = 0.0f;
        }
    }

    public void TakeDamage(int amount)
    {
        if (IsGodMode || HasInvulnerabilityPowerup || InvulnerabilityTimer > 0) return;
        Health = Math.Max(0, Health - amount);
        InvulnerabilityTimer = PostHitInvulnerabilityDuration; // 2.0s temp i-frames after taking damage
        PendingAudioEvents |= AudioEvent.PlayerDamage;

        // Lost on Damage: taking damage immediately clears all active powerups
        HasRapidFire = false;
        HasHighJumpBoots = false;
        HasItemMagnet = false;
        HasPiercingPlasma = false;
    }
}
