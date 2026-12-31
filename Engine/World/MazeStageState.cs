using System.Collections.Generic;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.World;

public struct MazeMonsterSpawn
{
    public MonsterType Type;
    public Vector2f Position;
    public float PlatformY;
    public int BonusHealth;
    public int RoomCol;
    public int RoomRow;
    public bool Defeated;
}

public struct MazePickupSpawn
{
    public PickupType Type;
    public Vector2f Position;
    public int RoomCol;
    public int RoomRow;
    public bool Collected;
}

public readonly struct MazeBossChamber
{
    public int LeftCol { get; init; }
    public int RightCol { get; init; }
    public int TopRow { get; init; }
    public int FloorRow { get; init; }
    public int DoorCol { get; init; }
    public int DoorRowBottom { get; init; }
    public bool EntranceOnLeft { get; init; }

    public float LeftPx => LeftCol * PhysicsConstants.TileSize;
    public float RightPx => (RightCol + 1) * PhysicsConstants.TileSize;
    public float TopPx => TopRow * PhysicsConstants.TileSize;
    public float FloorPx => FloorRow * PhysicsConstants.TileSize;
}

/// <summary>
/// Holds the complete persistent state of a generated multi-floor Maze Fortress stage,
/// including its finite tile array, Boss Hangar bounds, and persistent room spawns so
/// collected keycards/pickups and defeated monsters stay permanently recorded as you backtrack.
/// </summary>
public sealed class MazeStageState
{
    public int StageNumber { get; }
    public int RoomCols { get; }
    public int RoomRows { get; }
    public int WidthTiles { get; }
    public int HeightTiles { get; }
    public TileType[] Tiles { get; }
    public Vector2f SpawnPosition { get; }
    public (int Col, int Row) SpawnRoom { get; }
    public MazeBossChamber BossChamber { get; }

    public Vector2f RedKeyPosition { get; }
    public Vector2f GreenKeyPosition { get; }
    public Vector2f BlueKeyPosition { get; }

    public List<MazeMonsterSpawn> MonsterSpawns { get; }
    public List<MazePickupSpawn> PickupSpawns { get; }
    public Dictionary<(int Col, int Row), PickupType> CrateLoot { get; }

    public bool BossSpawned { get; set; }
    public bool BossDefeated { get; set; }
    public int ShootableCrateDoorCount { get; }

    public MazeStageState(
        int stageNumber,
        int roomCols,
        int roomRows,
        int widthTiles,
        int heightTiles,
        TileType[] tiles,
        Vector2f spawnPosition,
        (int Col, int Row) spawnRoom,
        MazeBossChamber bossChamber,
        Vector2f redKeyPosition,
        Vector2f greenKeyPosition,
        Vector2f blueKeyPosition,
        List<MazeMonsterSpawn> monsterSpawns,
        List<MazePickupSpawn> pickupSpawns,
        int shootableCrateDoorCount,
        Dictionary<(int Col, int Row), PickupType>? crateLoot = null)
    {
        StageNumber = stageNumber;
        RoomCols = roomCols;
        RoomRows = roomRows;
        WidthTiles = widthTiles;
        HeightTiles = heightTiles;
        Tiles = tiles;
        SpawnPosition = spawnPosition;
        SpawnRoom = spawnRoom;
        BossChamber = bossChamber;
        RedKeyPosition = redKeyPosition;
        GreenKeyPosition = greenKeyPosition;
        BlueKeyPosition = blueKeyPosition;
        MonsterSpawns = monsterSpawns;
        PickupSpawns = pickupSpawns;
        ShootableCrateDoorCount = shootableCrateDoorCount;
        CrateLoot = crateLoot ?? new Dictionary<(int Col, int Row), PickupType>();
    }

    public bool IsInsideBossChamber(Vector2f worldPos)
    {
        return worldPos.X >= BossChamber.LeftPx - 4f &&
               worldPos.X <= BossChamber.RightPx + 4f &&
               worldPos.Y >= BossChamber.TopPx - 8f &&
               worldPos.Y <= BossChamber.FloorPx + 8f;
    }
}
