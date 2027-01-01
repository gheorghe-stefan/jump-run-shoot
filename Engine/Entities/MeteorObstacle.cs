using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.Entities;

public enum MeteorSize : byte
{
    Small = 0,  // 16x16 jagged rock
    Medium = 1, // 26x24 lava asteroid
    Large = 2   // 36x34 massive cratered iron asteroid
}

/// <summary>
/// Drifting multi-size space asteroid / meteor obstacle for the Space Invaders horizontal arcade shmup mode.
/// Small meteors (16x16, 2 HP) shatter easily; Medium lava asteroids (26x24, 5 HP) & Large cratered asteroids
/// (36x34, 9 HP) act as heavy cover/hazards that can be dodged or blasted apart for bonus loot.
/// </summary>
public struct MeteorObstacle
{
    public bool IsActive;
    public MeteorSize Size;
    public bool IsLarge => Size == MeteorSize.Large;
    public Vector2f Position;
    public Vector2f Velocity;
    public int Health;
    public int MaxHealth;
    public float AnimTimer;
    public float HitFlashTimer;
    public bool DropsPowerup;

    public float Width => Size switch
    {
        MeteorSize.Large => 36.0f,
        MeteorSize.Medium => 26.0f,
        _ => 16.0f
    };

    public float Height => Size switch
    {
        MeteorSize.Large => 34.0f,
        MeteorSize.Medium => 24.0f,
        _ => 16.0f
    };

    /// <summary>Full silhouette hitbox for player shots (generous so shooting meteors feels crisp).</summary>
    public AABB ShootingHitbox => new(Position.X, Position.Y, Width, Height);

    /// <summary>Slightly inset core hitbox for player ship collision so near-miss dodging feels arcade-fair.</summary>
    public AABB TouchHitbox => Size switch
    {
        MeteorSize.Large => new(Position.X + 5.0f, Position.Y + 5.0f, Width - 10.0f, Height - 10.0f),
        MeteorSize.Medium => new(Position.X + 3.0f, Position.Y + 3.0f, Width - 6.0f, Height - 6.0f),
        _ => new(Position.X + 2.0f, Position.Y + 2.0f, Width - 4.0f, Height - 4.0f)
    };

    public void Spawn(Vector2f pos, Vector2f vel, MeteorSize size, int stage, bool dropsPowerup)
    {
        IsActive = true;
        Size = size;
        Position = pos;
        Velocity = vel;
        MaxHealth = size switch
        {
            MeteorSize.Large => 8 + stage,
            MeteorSize.Medium => 4 + (stage >= 2 ? 1 : 0),
            _ => 2 + (stage >= 3 ? 1 : 0)
        };
        Health = MaxHealth;
        AnimTimer = 0f;
        HitFlashTimer = 0f;
        DropsPowerup = dropsPowerup;
    }

    public void Spawn(Vector2f pos, Vector2f vel, bool isLarge, int stage, bool dropsPowerup) =>
        Spawn(pos, vel, isLarge ? MeteorSize.Large : MeteorSize.Small, stage, dropsPowerup);

    public void Update(float dt)
    {
        if (!IsActive) return;
        Position.X += Velocity.X * dt;
        Position.Y += Velocity.Y * dt;
        AnimTimer += dt;
        if (HitFlashTimer > 0f)
        {
            HitFlashTimer -= dt;
            if (HitFlashTimer < 0f) HitFlashTimer = 0f;
        }
    }
}
