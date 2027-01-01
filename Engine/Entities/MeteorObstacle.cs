using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.Entities;

/// <summary>
/// Drifting space asteroid / meteor obstacle for the Space Invaders horizontal arcade shmup mode.
/// Small meteors (16x16, 2 HP) shatter easily; large iron asteroids (28x28, 7 HP) act as heavy cover/hazards
/// that can be dodged or blasted through with upgraded weapons for bonus loot.
/// </summary>
public struct MeteorObstacle
{
    public bool IsActive;
    public bool IsLarge;
    public Vector2f Position;
    public Vector2f Velocity;
    public int Health;
    public int MaxHealth;
    public float AnimTimer;
    public float HitFlashTimer;
    public bool DropsPowerup;

    public float Width => IsLarge ? 28.0f : 16.0f;
    public float Height => IsLarge ? 28.0f : 16.0f;

    /// <summary>Full silhouette hitbox for player shots (generous so shooting meteors feels crisp).</summary>
    public AABB ShootingHitbox => new(Position.X, Position.Y, Width, Height);

    /// <summary>Slightly inset core hitbox for player ship collision so near-miss dodging feels arcade-fair.</summary>
    public AABB TouchHitbox => IsLarge
        ? new(Position.X + 4.0f, Position.Y + 4.0f, Width - 8.0f, Height - 8.0f)
        : new(Position.X + 2.0f, Position.Y + 2.0f, Width - 4.0f, Height - 4.0f);

    public void Spawn(Vector2f pos, Vector2f vel, bool isLarge, int stage, bool dropsPowerup)
    {
        IsActive = true;
        IsLarge = isLarge;
        Position = pos;
        Velocity = vel;
        MaxHealth = isLarge ? (6 + stage) : (2 + (stage >= 3 ? 1 : 0));
        Health = MaxHealth;
        AnimTimer = 0f;
        HitFlashTimer = 0f;
        DropsPowerup = dropsPowerup;
    }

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
