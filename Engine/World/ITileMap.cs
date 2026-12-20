namespace JumpRunShoot.Engine.World;

public interface ITileMap
{
    TileType GetTile(int col, int row);
    int HeightTiles => TileChunk.ChunkHeight;
    int FloorRow => TileChunk.FloorRow;
}
