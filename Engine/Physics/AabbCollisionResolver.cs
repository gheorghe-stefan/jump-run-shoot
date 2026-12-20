using System;
using JumpRunShoot.Engine.World;

namespace JumpRunShoot.Engine.Physics;

public struct CollisionResult
{
    public bool CollidedLeft;
    public bool CollidedRight;
    public bool CollidedCeiling;
    public bool IsGrounded;
    public bool HitHazard;
}

public static class AabbCollisionResolver
{
    private const float Epsilon = 0.001f;

    public static bool IsSolid(TileType type) =>
        type is TileType.Solid or TileType.Border or TileType.Crate or TileType.DoorRed or TileType.DoorGreen or TileType.DoorBlue;

    public static bool IsLockedDoor(TileType type) =>
        type is TileType.DoorRed or TileType.DoorGreen or TileType.DoorBlue;

    private static bool HasAdjacentHazard(ITileMap grid, int col, int row)
    {
        if (row < 0 || row >= grid.HeightTiles) return false;
        return grid.GetTile(col - 1, row) == TileType.Hazard ||
               grid.GetTile(col + 1, row) == TileType.Hazard;
    }

    private static bool BlocksHorizontal(ITileMap grid, int col, int row, bool noClip, int floorRow)
    {
        TileType tile = grid.GetTile(col, row);
        if (!IsSolid(tile)) return false;
        if (!noClip) return true;

        // Even with NoClip active, world borders, underground bedrock (r >= floorRow),
        // and solid pit walls directly bordering Hazard spikes must remain impassable.
        return tile == TileType.Border ||
               row >= floorRow ||
               HasAdjacentHazard(grid, col, row) ||
               HasAdjacentHazard(grid, col, row + 1);
    }

    public static CollisionResult MoveAndCollide(
        ref Vector2f position,
        ref Vector2f velocity,
        float boxWidth,
        float boxHeight,
        Vector2f boxOffset,
        ITileMap grid,
        float dt,
        bool dropThroughOneWay = false,
        bool noClip = false,
        int floorRow = -1)
    {
        if (floorRow < 0) floorRow = grid.FloorRow;
        var result = new CollisionResult();
        int tileSize = PhysicsConstants.TileSize;

        // 1. Horizontal Movement & Resolution
        float newX = position.X + velocity.X * dt;
        {
            float currentBoxTop = position.Y + boxOffset.Y;
            float currentBoxBottom = currentBoxTop + boxHeight;

            float testBoxLeft = newX + boxOffset.X;
            float testBoxRight = testBoxLeft + boxWidth;

            int minRow = (int)MathF.Floor(currentBoxTop / tileSize);
            int maxRow = (int)MathF.Floor((currentBoxBottom - Epsilon) / tileSize);

            if (velocity.X > 0)
            {
                int checkCol = (int)MathF.Floor((testBoxRight - Epsilon) / tileSize);
                int startCol = (int)MathF.Floor((position.X + boxOffset.X + boxWidth - Epsilon) / tileSize);

                for (int c = startCol; c <= checkCol; c++)
                {
                    for (int r = minRow; r <= maxRow; r++)
                    {
                        if (BlocksHorizontal(grid, c, r, noClip, floorRow))
                        {
                            newX = c * tileSize - boxWidth - boxOffset.X;
                            velocity.X = 0;
                            result.CollidedRight = true;
                            goto ResolvedX;
                        }
                    }
                }
            }
            else if (velocity.X < 0)
            {
                int checkCol = (int)MathF.Floor(testBoxLeft / tileSize);
                int startCol = (int)MathF.Floor((position.X + boxOffset.X) / tileSize);

                for (int c = startCol; c >= checkCol; c--)
                {
                    for (int r = minRow; r <= maxRow; r++)
                    {
                        if (BlocksHorizontal(grid, c, r, noClip, floorRow))
                        {
                            newX = (c + 1) * tileSize - boxOffset.X;
                            velocity.X = 0;
                            result.CollidedLeft = true;
                            goto ResolvedX;
                        }
                    }
                }
            }
        }

    ResolvedX:
        position.X = newX;

        // 2. Vertical Movement & Resolution
        float newY = position.Y + velocity.Y * dt;
        float finalBoxLeft = position.X + boxOffset.X;
        float finalBoxRight = finalBoxLeft + boxWidth;

        int minCol = (int)MathF.Floor(finalBoxLeft / tileSize);
        int maxCol = (int)MathF.Floor((finalBoxRight - Epsilon) / tileSize);

        float oldFeetY = position.Y + boxOffset.Y + boxHeight;
        float newFeetY = newY + boxOffset.Y + boxHeight;
        float newHeadY = newY + boxOffset.Y;

        if (velocity.Y >= 0)
        {
            int startRow = (int)MathF.Floor((oldFeetY - Epsilon) / tileSize);
            int checkRow = (int)MathF.Floor((newFeetY - Epsilon) / tileSize);

            for (int r = startRow; r <= checkRow; r++)
            {
                // Falling past the bottom of the world (row >= HeightTiles) is the abyss, not a walkable surface.
                if (r >= grid.HeightTiles)
                {
                    continue;
                }

                // When NoClip is active, bricks and platforms in the middle of the map (r < floorRow) are go-through.
                // Ground floor foundation (r >= floorRow) and solid bedrock directly beneath a Hazard spike pit still support the player.
                if (noClip && r < floorRow)
                {
                    bool isHazardPitFloor = false;
                    for (int c = minCol; c <= maxCol; c++)
                    {
                        if (IsSolid(grid.GetTile(c, r)) && r > 0 && grid.GetTile(c, r - 1) == TileType.Hazard)
                        {
                            isHazardPitFloor = true;
                            break;
                        }
                    }
                    if (!isHazardPitFloor)
                    {
                        continue;
                    }
                }

                float platformTop = r * tileSize;

                for (int c = minCol; c <= maxCol; c++)
                {
                    TileType tile = grid.GetTile(c, r);

                    if (IsSolid(tile))
                    {
                        // Solid tiles NEVER have a 4px one-way bypass — always clamp feet cleanly onto platformTop!
                        newY = platformTop - boxHeight - boxOffset.Y;
                        velocity.Y = 0;
                        result.IsGrounded = true;
                        goto ResolvedY;
                    }
                    else if (tile == TileType.OneWayPlatform && !dropThroughOneWay && !noClip)
                    {
                        if (oldFeetY <= platformTop + 4.0f)
                        {
                            newY = platformTop - boxHeight - boxOffset.Y;
                            velocity.Y = 0;
                            result.IsGrounded = true;
                            goto ResolvedY;
                        }
                    }
                }
            }
        }
        else if (velocity.Y < 0)
        {
            int startRow = (int)MathF.Floor((position.Y + boxOffset.Y) / tileSize);
            int checkRow = (int)MathF.Floor(newHeadY / tileSize);

            for (int r = startRow; r >= checkRow; r--)
            {
                // When NoClip is active, bricks in the middle of the map (r > 0) are go-through.
                // Only the ceiling (r <= 0) blocks upward movement.
                if (noClip && r > 0)
                {
                    continue;
                }

                for (int c = minCol; c <= maxCol; c++)
                {
                    if (IsSolid(grid.GetTile(c, r)))
                    {
                        newY = (r + 1) * tileSize - boxOffset.Y;
                        velocity.Y = 0;
                        result.CollidedCeiling = true;
                        goto ResolvedY;
                    }
                }
            }
        }

    ResolvedY:
        // Prevent exceeding the world upper ceiling boundary (Row 0 / Y = 0)
        if (newY + boxOffset.Y < 0)
        {
            newY = -boxOffset.Y;
            velocity.Y = 0;
            result.CollidedCeiling = true;
        }

        position.Y = newY;

        // 3. Hazard checks (Spikes and hazards are checked regardless of NoClip)
        int hazardMinCol = (int)MathF.Floor((position.X + boxOffset.X) / tileSize);
        int hazardMaxCol = (int)MathF.Floor((position.X + boxOffset.X + boxWidth - Epsilon) / tileSize);
        int hazardMinRow = (int)MathF.Floor((position.Y + boxOffset.Y) / tileSize);
        int hazardMaxRow = (int)MathF.Floor((position.Y + boxOffset.Y + boxHeight - Epsilon) / tileSize);

        for (int r = hazardMinRow; r <= hazardMaxRow; r++)
        {
            for (int c = hazardMinCol; c <= hazardMaxCol; c++)
            {
                if (grid.GetTile(c, r) == TileType.Hazard)
                {
                    result.HitHazard = true;
                    return result;
                }
            }
        }

        return result;
    }
}
