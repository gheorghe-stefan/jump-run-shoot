using System.Collections.Generic;
using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.World;

public sealed class TileGrid : ITileMap
{
    private readonly Dictionary<int, TileChunk> _chunks = new();
    private readonly WorldGenerator _generator;

    // Optional finite 2D multi-floor fortress grid (used by Maze Stage themes like Duke)
    private TileType[]? _mazeTiles;
    public bool IsFiniteMaze => _mazeTiles != null;
    public int WidthTiles { get; private set; }
    public int HeightTiles => _mazeTiles != null ? _mazeHeight : TileChunk.ChunkHeight;
    public int FloorRow => _mazeTiles != null ? _mazeHeight - 1 : TileChunk.FloorRow;
    private int _mazeHeight;

    public WorldGenerator Generator => _generator;

    public TileGrid(WorldGenerator generator)
    {
        _generator = generator;
    }

    public void LoadFiniteGrid(int widthTiles, int heightTiles, TileType[] tiles)
    {
        _chunks.Clear();
        WidthTiles = widthTiles;
        _mazeHeight = heightTiles;
        _mazeTiles = tiles;
    }

    public void ClearFiniteGrid()
    {
        _mazeTiles = null;
        WidthTiles = 0;
        _mazeHeight = 0;
        _chunks.Clear();
    }

    public void Reset()
    {
        _chunks.Clear();
    }

    public TileChunk GetOrCreateChunk(int chunkIndex)
    {
        if (!_chunks.TryGetValue(chunkIndex, out var chunk))
        {
            chunk = _generator.GenerateChunk(chunkIndex);
            _chunks[chunkIndex] = chunk;
            CullDistantChunks(chunkIndex, 8);
        }
        return chunk;
    }

    public void CullDistantChunks(int currentChunk, int radius = 6)
    {
        if (_mazeTiles != null) return;
        int minKeep = Math.Max(0, currentChunk - radius);
        int maxKeep = currentChunk + radius;

        List<int>? toRemove = null;
        foreach (var k in _chunks.Keys)
        {
            if (k < minKeep || k > maxKeep)
            {
                toRemove ??= new List<int>();
                toRemove.Add(k);
            }
        }
        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
            {
                _chunks.Remove(toRemove[i]);
            }
        }
    }

    public TileType GetTile(int col, int row)
    {
        if (_mazeTiles != null)
        {
            if (col < 0 || col >= WidthTiles || row < 0 || row >= _mazeHeight)
            {
                return TileType.Border;
            }
            return _mazeTiles[row * WidthTiles + col];
        }

        if (row < 0 || row >= TileChunk.ChunkHeight || col < 0) return TileType.Border;

        int chunkIndex = MathDiv(col, TileChunk.ChunkWidth);
        int localCol = MathMod(col, TileChunk.ChunkWidth);

        var chunk = GetOrCreateChunk(chunkIndex);
        return chunk.GetTile(localCol, row);
    }

    public void SetTile(int col, int row, TileType type)
    {
        if (_mazeTiles != null)
        {
            if (col < 0 || col >= WidthTiles || row < 0 || row >= _mazeHeight) return;
            _mazeTiles[row * WidthTiles + col] = type;
            return;
        }

        if (row < 0 || row >= TileChunk.ChunkHeight) return;

        int chunkIndex = MathDiv(col, TileChunk.ChunkWidth);
        int localCol = MathMod(col, TileChunk.ChunkWidth);

        var chunk = GetOrCreateChunk(chunkIndex);
        chunk.SetTile(localCol, row, type);
    }

    private static int MathDiv(int a, int b)
    {
        int rem = a % b;
        int div = a / b;
        return (rem != 0 && (a < 0 ^ b < 0)) ? div - 1 : div;
    }

    private static int MathMod(int a, int b)
    {
        int rem = a % b;
        return rem < 0 ? rem + b : rem;
    }
}
