using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.Entities;

public struct Projectile
{
    public bool IsActive;
    public bool FromPlayer;
    public bool Piercing;
    public bool IsBossShot;
    public bool IsMegaShot;
    public bool HitBoss;
    public ulong HitMonstersMask;
    public ulong HitMeteorsMask;
    public Vector2f Position;
    public Vector2f Velocity;
    public int Damage;
    public float Lifetime;

    public const float MaxLifetime = 2.0f;
    public const float Width = 8.0f;
    public const float Height = 4.0f;

    public AABB BoundingBox => IsBossShot
        ? new(Position.X - 1.0f, Position.Y - 1.0f, 8.0f, 8.0f)
        : (IsMegaShot
            ? new(Position.X - 2.0f, Position.Y - 3.0f, 12.0f, 10.0f)
            : new(Position.X, Position.Y, Width, Height));

    public void Spawn(Vector2f pos, Vector2f vel, int damage, bool fromPlayer, bool piercing = false, bool isBossShot = false, bool isMegaShot = false)
    {
        Position = pos;
        Velocity = vel;
        Damage = damage;
        FromPlayer = fromPlayer;
        Piercing = piercing;
        IsBossShot = isBossShot;
        IsMegaShot = isMegaShot;
        HitBoss = false;
        HitMonstersMask = 0;
        HitMeteorsMask = 0;
        Lifetime = 0.0f;
        IsActive = true;
    }

    public void Update(float dt)
    {
        if (!IsActive) return;
        Position.X += Velocity.X * dt;
        Position.Y += Velocity.Y * dt;
        Lifetime += dt;
        if (Lifetime >= MaxLifetime)
        {
            IsActive = false;
        }
    }
}
