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
    public const float LowProfileBoxWidth = 22.0f;   // Strictly > 16px (1 tile) so 2-wide Caterpillar bridges 1-cell gaps between boxes!
    public const float LowProfileBoxOffsetX = -3.0f; // Centered at Position.X + 8 (same axis as standard BoxOffset.X=2, BoxWidth=12)
    public const float LowProfileBoxHeight = 10.0f;
    public const float LowProfileBoxOffsetY = 14.0f; // Tidier 1-cell-high grounded Caterpillar hitbox (feet stay at Position.Y + 24)
    public const float CompactFlightBoxHeight = 11.0f;
    public const float CompactFlightBoxOffsetY = 5.0f; // 1-cell-tall hitbox (Y+5..Y+16) for zero-G Underwater diver & Space starfighter to fly through 1-cell tunnels!
    public const float CrouchTransitionDuration = 0.12f;
    public const float ShootAnimDuration = 0.16f;
    public const float MetamorphosisDuration = 0.65f;
    public const float DeathAnimDuration = 0.85f;

    public int Health = 8;
    public const int MaxHealth = 8;
    public const int ButterflyMinHealth = 5; // Nature theme: 5..8 lives = Butterfly (flight), 1..4 lives = Caterpillar (gravity)
    public const int EnergyChargeTarget = 10; // Collecting 10 Tier-1 cells restores +1 HP (or triggers 5s Shield Burst at full HP)
    public const int MaxArmorPips = 2;        // Tier-2 armor pickups grant up to 2 1-hit deflectors protecting HP & powerups
    public int EnergyCharge = 0;
    public int ArmorPips = 0;
    public bool LastHitAbsorbedByArmor = false;
    public int ScreenNukeCharges = 0;
    public const int MaxScreenNukeCharges = 9;
    public int Score = 0;
    public const float PostHitInvulnerabilityDuration = 2.0f; // Increased temporary i-frames after taking damage
    public const float InvulnerabilityPowerupDuration = 10.0f; // 10s temporary invulnerability powerup per pickup
    public float InvulnerabilityTimer = 0.0f;
    public float InvulnerabilityPowerupTimer = 0.0f; // Cumulative invulnerability powerup duration
    public bool HasInvulnerabilityPowerup => InvulnerabilityPowerupTimer > 0.0f;
    public float AnimTimer = 0.0f;
    public float WalkAnimPhase = 0.0f;
    public float ClimbAnimTimer = 0.0f;
    public float ShootAnimTimer = 0.0f;
    public bool IsCrouching = false;
    public float CrouchTimer = 0.0f;
    public float CrouchWalkAnimTimer = 0.0f;
    public bool IsLowProfile = false;
    public bool IsCompactFlight = false;
    public bool IsButterflyForm = false;
    public bool IsSqueezingInTunnel = false;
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
    public bool HasSpreadShot = false;
    /// <summary>
    /// Space Invaders Arcade Shmup composable weapon upgrade tier (1 = Single, 2 = Dual Parallel,
    /// 3 = Triple Spread, 4 = Mega Piercing Cannon + Spread). Resets to 1 when taking HP damage!
    /// </summary>
    public const int MaxSpaceWeaponTier = 4;
    public int SpaceWeaponTier = 1;
    public bool HasRedKeycard = false;
    public bool HasGreenKeycard = false;
    public bool HasBlueKeycard = false;
    public float ShootCooldown = 0.0f;
    public bool PendingShoot = false;
    public bool IsClimbing = false;
    public bool IsClimbingDown = false;
    public bool IsDying = false;
    public float DeathAnimTimer = 0.0f;
    public float StepTimer = 0.0f;
    public float LadderStepTimer = 0.0f;
    public float DropThroughTimer = 0.0f;
    public AudioEvent PendingAudioEvents = AudioEvent.None;

    // Arcade double-tap sprint (flick Left-Left or Right-Right & hold within 280ms to sprint)
    public const float DoubleTapSprintWindow = 0.28f;
    public bool IsDoubleTapSprinting { get; private set; }
    private float _doubleTapWindowTimer = 0.0f;
    private int _lastTapDir = 0; // -1 = Left, +1 = Right, 0 = None
    private bool _prevMoveLeft = false;
    private bool _prevMoveRight = false;

    public bool UsesWideCaterpillarBox => IsLowProfile && !IsFlying && !IsClimbing;
    public bool UsesCompactFlightBox => (IsCompactFlight || IsButterflyForm) && IsFlying;

    public AABB BoundingBox
    {
        get
        {
            float w = UsesWideCaterpillarBox ? LowProfileBoxWidth : BoxWidth;
            float ox = UsesWideCaterpillarBox ? LowProfileBoxOffsetX : BoxOffset.X;
            if (UsesCompactFlightBox)
                return new(Position.X + ox, Position.Y + CompactFlightBoxOffsetY, w, CompactFlightBoxHeight);
            if (IsCrouching)
                return new(Position.X + ox, Position.Y + CrouchBoxOffsetY, w, CrouchBoxHeight);
            if (UsesWideCaterpillarBox)
                return new(Position.X + ox, Position.Y + LowProfileBoxOffsetY, w, LowProfileBoxHeight);
            return new(Position.X + ox, Position.Y + BoxOffset.Y, w, BoxHeight);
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
        EnergyCharge = 0;
        ArmorPips = 0;
        LastHitAbsorbedByArmor = false;
        ScreenNukeCharges = 0;
        Score = 0;
        IsFlying = false;
        InvulnerabilityTimer = 0.0f;
        DropThroughTimer = 0.0f;
        InvulnerabilityPowerupTimer = 0.0f;
        AnimTimer = 0.0f;
        WalkAnimPhase = 0.0f;
        ClimbAnimTimer = 0.0f;
        ShootAnimTimer = 0.0f;
        IsCrouching = false;
        CrouchTimer = 0.0f;
        CrouchWalkAnimTimer = 0.0f;
        IsLowProfile = false;
        IsCompactFlight = false;
        IsButterflyForm = false;
        IsSqueezingInTunnel = false;
        MetamorphosisTimer = 0.0f;
        MetamorphosisToButterfly = false;
        HasRapidFire = false;
        HasHighJumpBoots = false;
        HasItemMagnet = false;
        HasPiercingPlasma = false;
        HasSpreadShot = false;
        SpaceWeaponTier = 1;
        ClearKeycards();
        ShootCooldown = 0.0f;
        PendingShoot = false;
        IsClimbing = false;
        IsClimbingDown = false;
        IsDying = false;
        DeathAnimTimer = 0.0f;
        StepTimer = 0.0f;
        LadderStepTimer = 0.0f;
        PendingAudioEvents = AudioEvent.None;
        IsDoubleTapSprinting = false;
        _doubleTapWindowTimer = 0.0f;
        _lastTapDir = 0;
        _prevMoveLeft = false;
        _prevMoveRight = false;
    }

    public void ClearKeycards()
    {
        HasRedKeycard = false;
        HasGreenKeycard = false;
        HasBlueKeycard = false;
    }

    public bool HasKeycardForDoor(TileType doorTile) => doorTile switch
    {
        TileType.DoorRed => HasRedKeycard,
        TileType.DoorGreen => HasGreenKeycard,
        TileType.DoorBlue => HasBlueKeycard,
        _ => true
    };

    public bool TryConsumeShoot(out Vector2f spawnPos, out Vector2f vel)
    {
        if (PendingShoot)
        {
            PendingShoot = false;
            ShootAnimTimer = ShootAnimDuration;
            float activeW = UsesWideCaterpillarBox ? LowProfileBoxWidth : BoxWidth;
            float activeOx = UsesWideCaterpillarBox ? LowProfileBoxOffsetX : BoxOffset.X;
            float bulletX = Facing == Direction.Right
                ? Position.X + activeOx + activeW + 1.0f
                : Position.X + activeOx - 7.0f;
            float bulletY = UsesCompactFlightBox
                ? Position.Y + 9.0f
                : (IsCrouching
                    ? Position.Y + 17.0f
                    : (UsesWideCaterpillarBox ? Position.Y + 16.0f : Position.Y + 10.0f));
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
        float w = UsesWideCaterpillarBox ? LowProfileBoxWidth : BoxWidth;
        float ox = UsesWideCaterpillarBox ? LowProfileBoxOffsetX : BoxOffset.X;
        float standingTopY = UsesWideCaterpillarBox
            ? Position.Y + LowProfileBoxOffsetY
            : Position.Y + BoxOffset.Y;
        int minCol = (int)MathF.Floor((Position.X + ox + 0.01f) / ts);
        int maxCol = (int)MathF.Floor((Position.X + ox + w - 0.01f) / ts);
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
        float w = UsesWideCaterpillarBox ? LowProfileBoxWidth : BoxWidth;
        float ox = UsesWideCaterpillarBox ? LowProfileBoxOffsetX : BoxOffset.X;
        int minCol = (int)MathF.Floor((Position.X + ox + 0.01f) / ts);
        int maxCol = (int)MathF.Floor((Position.X + ox + w - 0.01f) / ts);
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

    public void Update(float dt, IInputSource input, ITileMap grid, bool allowCrouch = true, bool allowShoot = true)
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

        // Double-tap Left/Right & hold to Sprint (works for both Arcade Joystick & Keyboard Arrows!)
        // Requires a true rising edge (released -> pressed again within 280ms) so continuous holds never false-trigger.
        if (_doubleTapWindowTimer > 0.0f)
        {
            _doubleTapWindowTimer = MathF.Max(0.0f, _doubleTapWindowTimer - dt);
        }

        bool rightRisingEdge = moveRight && !_prevMoveRight && !moveLeft;
        bool leftRisingEdge = moveLeft && !_prevMoveLeft && !moveRight;

        if (rightRisingEdge)
        {
            if (_lastTapDir == 1 && _doubleTapWindowTimer > 0.0f)
            {
                IsDoubleTapSprinting = true;
            }
            else
            {
                _lastTapDir = 1;
                _doubleTapWindowTimer = DoubleTapSprintWindow;
            }
        }
        else if (leftRisingEdge)
        {
            if (_lastTapDir == -1 && _doubleTapWindowTimer > 0.0f)
            {
                IsDoubleTapSprinting = true;
            }
            else
            {
                _lastTapDir = -1;
                _doubleTapWindowTimer = DoubleTapSprintWindow;
            }
        }

        if (IsDoubleTapSprinting)
        {
            if ((_lastTapDir == 1 && !moveRight) || (_lastTapDir == -1 && !moveLeft) || (moveLeft && moveRight))
            {
                IsDoubleTapSprinting = false;
                _lastTapDir = 0;
                _doubleTapWindowTimer = 0.0f;
            }
        }

        _prevMoveLeft = moveLeft;
        _prevMoveRight = moveRight;

        bool isRunning = input.IsDown(GameAction.Run) || IsDoubleTapSprinting;
        bool moveDown = input.IsDown(GameAction.MoveDown);
        bool moveUp = input.IsDown(GameAction.MoveUp);
        bool jumpPressed = input.JustPressed(GameAction.Jump);
        bool jumpReleased = input.JustReleased(GameAction.Jump);
        bool shootPressed = allowShoot && (input.JustPressed(GameAction.Shoot) || (HasRapidFire && input.IsDown(GameAction.Shoot)));

        // Shooting Trigger
        if (shootPressed && ShootCooldown <= 0)
        {
            PendingShoot = true;
            ShootCooldown = HasRapidFire ? 0.12f : 0.24f;
        }

        // Ladder Climbing Detection (supports 2-wide Caterpillar grabbing & descending 1-cell stair shafts)
        int ts = PhysicsConstants.TileSize;
        float detectOx = UsesWideCaterpillarBox ? LowProfileBoxOffsetX : BoxOffset.X;
        float detectW = UsesWideCaterpillarBox ? LowProfileBoxWidth : BoxWidth;
        float playerCenterX = Position.X + BoxOffset.X + BoxWidth * 0.5f;
        int ladderMinCol = (int)MathF.Floor((Position.X + detectOx + 0.01f) / ts);
        int ladderMaxCol = (int)MathF.Floor((Position.X + detectOx + detectW - 0.01f) / ts);
        int ladderMinRow = (int)MathF.Floor((Position.Y + BoxOffset.Y) / ts);
        int ladderMaxRow = (int)MathF.Floor((Position.Y + BoxOffset.Y + BoxHeight - 0.001f) / ts);

        bool touchesLadder = false;
        int ladderCol = ladderMinCol;
        float bestTouchDist = float.MaxValue;
        for (int r = ladderMinRow; r <= ladderMaxRow; r++)
        {
            for (int c = ladderMinCol; c <= ladderMaxCol; c++)
            {
                if (grid.GetTile(c, r) == TileType.Ladder)
                {
                    float colCenter = c * ts + ts * 0.5f;
                    float dist = MathF.Abs(colCenter - playerCenterX);
                    if (dist < bestTouchDist)
                    {
                        bestTouchDist = dist;
                        touchesLadder = true;
                        ladderCol = c;
                    }
                }
            }
        }

        // Detect a climbable 1-cell stair/ladder directly beneath the player's feet (including through a OneWayPlatform top)
        bool hasLadderBelow = false;
        int belowLadderCol = ladderCol;
        if (!IsFlying)
        {
            int belowRow = (int)MathF.Floor((Position.Y + BoxOffset.Y + BoxHeight + 2.0f) / ts);
            float bestBelowDist = float.MaxValue;
            for (int c = ladderMinCol; c <= ladderMaxCol; c++)
            {
                TileType tBelow = grid.GetTile(c, belowRow);
                bool colHasLadder = tBelow == TileType.Ladder ||
                    ((tBelow is TileType.OneWayPlatform or TileType.Empty) && grid.GetTile(c, belowRow + 1) == TileType.Ladder);
                if (colHasLadder)
                {
                    float colCenter = c * ts + ts * 0.5f;
                    float dist = MathF.Abs(colCenter - playerCenterX);
                    if (dist < bestBelowDist)
                    {
                        bestBelowDist = dist;
                        hasLadderBelow = true;
                        belowLadderCol = c;
                    }
                }
            }
        }

        // If standing above a ladder and pressing down, grab the ladder and curl into the 1-cell stair shaft
        if (!IsFlying && moveDown && IsGrounded && hasLadderBelow)
        {
            touchesLadder = true;
            ladderCol = belowLadderCol;
            Position.X = ladderCol * ts;
            Position.Y += 4.0f;
        }

        bool dropThrough = false;
        if (DropThroughTimer > 0.0f)
        {
            DropThroughTimer -= dt;
            dropThrough = true;
        }

        bool wantsDescendLadder = moveDown && (!IsGrounded || hasLadderBelow);

        if (IsFlying)
        {
            IsClimbing = false;
            IsClimbingDown = false;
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
        else if (touchesLadder && (wantsDescendLadder || (!IsCrouching && (moveUp || (IsClimbing && !IsGrounded)))))
        {
            if (jumpPressed)
            {
                // Leap off ladder
                Velocity.Y = HasHighJumpBoots ? PhysicsConstants.HighJumpSpeed : PhysicsConstants.JumpSpeed;
                IsClimbing = false;
                IsClimbingDown = false;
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
                    IsClimbingDown = false;
                    Velocity.Y = -PhysicsConstants.ClimbSpeed;
                    ClimbAnimTimer += dt;
                    LadderStepTimer += dt;
                    if (LadderStepTimer >= 0.22f)
                    {
                        LadderStepTimer = 0.0f;
                        PendingAudioEvents |= AudioEvent.LadderStep;
                    }
                }
                else if (moveDown)
                {
                    IsClimbingDown = true;
                    Velocity.Y = PhysicsConstants.ClimbSpeed;
                    ClimbAnimTimer += dt;
                    LadderStepTimer += dt;
                    if (LadderStepTimer >= 0.20f)
                    {
                        LadderStepTimer = 0.0f;
                        PendingAudioEvents |= AudioEvent.LadderStep;
                    }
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
            IsClimbingDown = false;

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

        // 3. AABB Collision Resolution against Tile Grid (1-cell compact zero-G flight, 1-cell crouch, or 2-wide x 1-high Caterpillar)
        float activeBoxWidth = UsesWideCaterpillarBox ? LowProfileBoxWidth : BoxWidth;
        float activeBoxOffsetX = UsesWideCaterpillarBox ? LowProfileBoxOffsetX : BoxOffset.X;
        float activeBoxHeight = UsesCompactFlightBox
            ? CompactFlightBoxHeight
            : (IsCrouching
                ? CrouchBoxHeight
                : (UsesWideCaterpillarBox ? LowProfileBoxHeight : BoxHeight));
        Vector2f activeBoxOffset = UsesCompactFlightBox
            ? new Vector2f(activeBoxOffsetX, CompactFlightBoxOffsetY)
            : (IsCrouching
                ? new Vector2f(activeBoxOffsetX, CrouchBoxOffsetY)
                : (UsesWideCaterpillarBox ? new Vector2f(activeBoxOffsetX, LowProfileBoxOffsetY) : BoxOffset));

        // When widening into 2-cell Caterpillar box (e.g., after Butterfly morph or exiting a vine ladder next to a wall),
        // nudge horizontally out of any immediate single-sided solid overlap so the body never embeds in a wall/crate.
        if (UsesWideCaterpillarBox && !IsNoClip)
        {
            int minR = (int)MathF.Floor((Position.Y + activeBoxOffset.Y + 0.01f) / ts);
            int maxR = (int)MathF.Floor((Position.Y + activeBoxOffset.Y + activeBoxHeight - 0.01f) / ts);
            int leftC = (int)MathF.Floor((Position.X + activeBoxOffset.X) / ts);
            int rightC = (int)MathF.Floor((Position.X + activeBoxOffset.X + activeBoxWidth - 0.001f) / ts);

            bool leftBlocked = false;
            bool rightBlocked = false;
            for (int r = minR; r <= maxR; r++)
            {
                if (AabbCollisionResolver.IsSolid(grid.GetTile(leftC, r))) leftBlocked = true;
                if (AabbCollisionResolver.IsSolid(grid.GetTile(rightC, r))) rightBlocked = true;
            }
            if (leftBlocked && !rightBlocked)
            {
                Position.X = (leftC + 1) * ts - activeBoxOffset.X;
            }
            else if (rightBlocked && !leftBlocked)
            {
                Position.X = rightC * ts - activeBoxWidth - activeBoxOffset.X;
            }
        }

        var collision = AabbCollisionResolver.MoveAndCollide(
            ref Position,
            ref Velocity,
            activeBoxWidth,
            activeBoxHeight,
            activeBoxOffset,
            grid,
            dt,
            dropThroughOneWay: dropThrough,
            noClip: IsNoClip);

        IsGrounded = collision.IsGrounded;
        if (IsGrounded)
        {
            IsClimbing = false;
            IsClimbingDown = false;
        }

        // Detect when flying Butterfly squeezes inside a 1-cell-high horizontal tunnel so its wings tuck neatly
        IsSqueezingInTunnel = false;
        if (IsButterflyForm && IsFlying && !IsNoClip)
        {
            var box = BoundingBox;
            int minC = (int)MathF.Floor((box.X + 0.5f) / ts);
            int maxC = (int)MathF.Floor((box.X + box.Width - 0.5f) / ts);
            int centerRow = (int)MathF.Floor((box.Y + box.Height * 0.5f) / ts);
            bool solidAbove = false;
            bool solidBelow = false;
            for (int c = minC; c <= maxC; c++)
            {
                if (AabbCollisionResolver.IsSolid(grid.GetTile(c, centerRow - 1))) solidAbove = true;
                if (AabbCollisionResolver.IsSolid(grid.GetTile(c, centerRow + 1))) solidBelow = true;
            }
            IsSqueezingInTunnel = solidAbove && solidBelow;
        }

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
            bool movingInAir = Velocity.X != 0 || Velocity.Y != 0;
            State = movingInAir
                ? PlayerState.Walking
                : (IsGrounded ? PlayerState.Idle : PlayerState.Jumping);
            if (movingInAir)
            {
                WalkAnimPhase += dt * (isRunning ? 10.5f : 7.5f);
            }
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
            WalkAnimPhase += dt * (isRunning ? 10.5f : 7.5f);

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
            WalkAnimPhase = 0.0f;
            StepTimer = 0.0f;
        }
    }

    public void TakeDamage(int amount)
    {
        LastHitAbsorbedByArmor = false;
        if (IsGodMode || HasInvulnerabilityPowerup || InvulnerabilityTimer > 0) return;

        // 1-Hit Armor Deflector absorbs the hit completely, saving both Health and all active Powerups!
        if (ArmorPips > 0)
        {
            ArmorPips--;
            LastHitAbsorbedByArmor = true;
            InvulnerabilityTimer = PostHitInvulnerabilityDuration;
            PendingAudioEvents |= AudioEvent.PlayerDamage;
            return;
        }

        Health = Math.Max(0, Health - amount);
        InvulnerabilityTimer = PostHitInvulnerabilityDuration; // 2.0s temp i-frames after taking damage
        PendingAudioEvents |= AudioEvent.PlayerDamage;

        // Lost on Damage: taking damage immediately clears all active powerups
        HasRapidFire = false;
        HasHighJumpBoots = false;
        HasItemMagnet = false;
        HasPiercingPlasma = false;
        HasSpreadShot = false;
        SpaceWeaponTier = 1;
    }
}
