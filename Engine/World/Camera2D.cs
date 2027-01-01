using System;
using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.World;

public sealed class Camera2D
{
    public float X { get; private set; }
    public float Y { get; private set; }
    public int ViewportWidth { get; }
    public int ViewportHeight { get; }

    public Camera2D(int viewportWidth = 320, int viewportHeight = 184)
    {
        ViewportWidth = viewportWidth;
        ViewportHeight = viewportHeight;
        X = 0;
        Y = 0;
    }

    public void Reset()
    {
        X = 0;
        Y = 0;
    }

    public void SetPosition(float x, float y)
    {
        X = x;
        Y = y;
    }

    public void SnapTo(Vector2f target)
    {
        X = target.X + (PhysicsConstants.PlayerWidth * 0.5f) - (ViewportWidth * 0.5f);
        Y = target.Y + (PhysicsConstants.PlayerHeight * 0.5f) - (ViewportHeight * 0.5f);
    }

    public void Follow(Vector2f target, float dt)
    {
        // Camera keeps player centered in both X and Y
        float desiredX = target.X + (PhysicsConstants.PlayerWidth * 0.5f) - (ViewportWidth * 0.5f);
        float desiredY = target.Y + (PhysicsConstants.PlayerHeight * 0.5f) - (ViewportHeight * 0.5f);

        float factor = Math.Clamp(dt * 10.0f, 0.0f, 1.0f);
        X += (desiredX - X) * factor;
        Y += (desiredY - Y) * factor;
    }

    public void FollowX(Vector2f target, float dt)
    {
        float desiredX = target.X + (PhysicsConstants.PlayerWidth * 0.5f) - (ViewportWidth * 0.5f);
        float factor = Math.Clamp(dt * 10.0f, 0.0f, 1.0f);
        X += (desiredX - X) * factor;
    }

    /// <summary>
    /// Prevents rightward camera scrolling past <paramref name="maxX"/> (e.g. while an active stage boss
    /// blocks rightward progression), while leaving leftward scrolling completely unlocked so the player
    /// can retreat to gather health or powerups.
    /// </summary>
    public void ClampMaxX(float maxX)
    {
        if (X > maxX)
        {
            X = maxX;
        }
    }

    public void ClampToWorldBounds(float worldWidthPx, float worldHeightPx)
    {
        float maxX = MathF.Max(0f, worldWidthPx - ViewportWidth);
        float maxY = MathF.Max(0f, worldHeightPx - ViewportHeight);
        X = Math.Clamp(X, 0f, maxX);
        Y = Math.Clamp(Y, 0f, maxY);
    }

    /// <summary>
    /// Smoothly elevates the camera inside a Boss Arena so the flat floor sits cleanly above
    /// the bottom Boss HP bar (screenY ~ 180), showing the entire screen-tall boss head-to-toe.
    /// Still tracks upward if the player jumps or flies high near the top of the screen.
    /// </summary>
    public void FollowBossArenaY(float arenaFloorY, float playerY, float dt)
    {
        float desiredY = arenaFloorY - 180.0f;
        if (playerY < desiredY + 24.0f)
        {
            desiredY = playerY - 24.0f;
        }
        float factor = Math.Clamp(dt * 8.0f, 0.0f, 1.0f);
        Y += (desiredY - Y) * factor;
    }

    public int WorldToScreenX(float worldX) => (int)MathF.Round(worldX - X);
    public int WorldToScreenY(float worldY) => (int)MathF.Round(worldY - Y);
}
