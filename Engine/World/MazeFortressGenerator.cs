using System;
using System.Collections.Generic;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.World;

/// <summary>
/// Generates dense, classic multi-floor tech-fortress Maze Stages (Option A: Stage 1, 2, 3...)
/// with compact 15x7 rooms packed with platforms, monsters, gems/powerups, 3-color keycard progression
/// (Red -> Green -> Blue), shootable stacked-crate doors, 1-cell crouch vents, and a 2x3 Boss Hangar.
/// </summary>
public static class MazeFortressGenerator
{
    public const int RoomWidth = 15;
    public const int RoomHeight = 7;

    private const int BossHangarCols = 2;
    private const int BossHangarRows = 3; // 29x20 interior tiles (464x320 px) — roomy for giant Mecha-Titan!

    private enum EdgeKind : byte
    {
        None = 0,
        Open = 1,
        CrateDoor = 2,
        CrouchVent = 3,
        DoorRed = 4,
        DoorGreen = 5,
        DoorBlue = 6
    }

    public static (int RoomCols, int RoomRows) GetStageDimensions(int stageNumber)
    {
        int s = Math.Max(1, stageNumber);
        return s switch
        {
            1 => (8, 7),  // 56 dense rooms (122x51 tiles = 1952x816 px)
            2 => (9, 7),  // 63 dense rooms (137x51 tiles)
            3 => (9, 8),  // 72 dense rooms (137x58 tiles)
            _ => (10, 8)  // 80 dense rooms (152x58 tiles)
        };
    }

    public static MazeStageState Generate(string seed, int stageNumber, bool isZeroGravity = false)
    {
        int stage = Math.Max(1, stageNumber);
        var (roomCols, roomRows) = GetStageDimensions(stage);
        var rng = new DeterministicRandom($"{seed}:MAZE_STAGE:{stage}");

        int widthTiles = roomCols * RoomWidth + 2;
        int heightTiles = roomRows * RoomHeight + 2;
        var tiles = new TileType[widthTiles * heightTiles];

        TileType GetT(int c, int r)
        {
            if ((uint)c >= (uint)widthTiles || (uint)r >= (uint)heightTiles) return TileType.Border;
            return tiles[r * widthTiles + c];
        }
        void SetT(int c, int r, TileType t)
        {
            if ((uint)c >= (uint)widthTiles || (uint)r >= (uint)heightTiles) return;
            tiles[r * widthTiles + c] = t;
        }

        // 1. Outer indestructible border frame + compact room grid divider walls & floor decks
        for (int r = 0; r < heightTiles; r++)
        {
            for (int c = 0; c < widthTiles; c++)
            {
                if (c == 0 || c == widthTiles - 1 || r == 0 || r == heightTiles - 1)
                {
                    SetT(c, r, TileType.Border);
                }
            }
        }

        for (int rr = 0; rr < roomRows; rr++)
        {
            int floorRow = GetRoomFloorRow(rr);
            for (int c = 1; c < widthTiles - 1; c++)
            {
                SetT(c, floorRow, TileType.Solid);
            }
        }
        for (int rc = 0; rc < roomCols - 1; rc++)
        {
            int wallCol = GetRightWallCol(rc);
            for (int r = 1; r < heightTiles - 1; r++)
            {
                SetT(wallCol, r, TileType.Solid);
            }
        }

        // 2. Reserve 2x3 Boss Hangar in a fortress corner & Spawn Room in the opposite corner (rotates per stage)
        int cornerMode = (stage - 1) % 4;
        int bossRc = (cornerMode == 0 || cornerMode == 1) ? roomCols - BossHangarCols : 0;
        int bossRr = (cornerMode == 0 || cornerMode == 2) ? roomRows - BossHangarRows : 0;
        int spawnRc = bossRc == 0 ? roomCols - 1 : 0;
        int spawnRr = bossRr == 0 ? roomRows - 1 : 0;

        bool[,] isBossCell = new bool[roomCols, roomRows];
        for (int dr = 0; dr < BossHangarRows; dr++)
            for (int dc = 0; dc < BossHangarCols; dc++)
                isBossCell[bossRc + dc, bossRr + dr] = true;

        bool entranceOnLeft = bossRc > 0;
        int bossEntryInnerRr = bossRr + BossHangarRows - 1;

        // 3. Randomized DFS spanning tree over all non-boss rooms starting from Spawn
        var horizEdges = new EdgeKind[roomCols - 1, roomRows];
        var vertEdges = new EdgeKind[roomCols, roomRows - 1];
        var visited = new bool[roomCols, roomRows];
        var parentCol = new int[roomCols, roomRows];
        var parentRow = new int[roomCols, roomRows];
        var depth = new int[roomCols, roomRows];
        var children = new List<(int C, int R)>[roomCols, roomRows];

        for (int c = 0; c < roomCols; c++)
        {
            for (int r = 0; r < roomRows; r++)
            {
                parentCol[c, r] = -1;
                parentRow[c, r] = -1;
                children[c, r] = new List<(int C, int R)>();
            }
        }

        var stack = new Stack<(int C, int R)>();
        visited[spawnRc, spawnRr] = true;
        stack.Push((spawnRc, spawnRr));

        var dirs = new (int DC, int DR)[] { (1, 0), (-1, 0), (0, 1), (0, -1) };

        while (stack.Count > 0)
        {
            var (cc, cr) = stack.Peek();
            var unvisitedNeighbors = new List<(int NC, int NR)>();

            // Favor horizontal hallways (2:1) so multi-room corridors feel classic and fast-paced
            for (int i = 0; i < dirs.Length; i++)
            {
                int nc = cc + dirs[i].DC;
                int nr = cr + dirs[i].DR;
                if (nc >= 0 && nc < roomCols && nr >= 0 && nr < roomRows && !isBossCell[nc, nr] && !visited[nc, nr])
                {
                    unvisitedNeighbors.Add((nc, nr));
                    if (dirs[i].DR == 0)
                    {
                        unvisitedNeighbors.Add((nc, nr));
                    }
                }
            }

            if (unvisitedNeighbors.Count == 0)
            {
                stack.Pop();
                continue;
            }

            var (nextC, nextR) = unvisitedNeighbors[rng.NextInt(0, unvisitedNeighbors.Count)];
            visited[nextC, nextR] = true;
            parentCol[nextC, nextR] = cc;
            parentRow[nextC, nextR] = cr;
            depth[nextC, nextR] = depth[cc, cr] + 1;
            children[cc, cr].Add((nextC, nextR));

            if (nextC != cc)
            {
                horizEdges[Math.Min(cc, nextC), cr] = EdgeKind.Open;
            }
            else
            {
                vertEdges[cc, Math.Min(cr, nextR)] = EdgeKind.Open;
            }

            stack.Push((nextC, nextR));
        }

        // 4. Partition non-boss rooms into 3 progressive keycard wings (Red -> Green -> Blue -> Boss Hangar)
        var subtreeSize = new int[roomCols, roomRows];
        int ComputeSubtree(int c, int r)
        {
            int sz = 1;
            foreach (var ch in children[c, r]) sz += ComputeSubtree(ch.C, ch.R);
            subtreeSize[c, r] = sz;
            return sz;
        }
        int totalPlayableRooms = ComputeSubtree(spawnRc, spawnRr);

        var region = new int[roomCols, roomRows];
        void PaintSubtree(int c, int r, int reg)
        {
            region[c, r] = reg;
            foreach (var ch in children[c, r]) PaintSubtree(ch.C, ch.R, reg);
        }

        bool TryPickHorizontalGate(int targetRegion, int minSize, int maxSize, int idealSize, out int gateChildC, out int gateChildR)
        {
            gateChildC = -1;
            gateChildR = -1;
            int bestScore = int.MaxValue;

            for (int c = 0; c < roomCols; c++)
            {
                for (int r = 0; r < roomRows; r++)
                {
                    if (isBossCell[c, r] || (c == spawnRc && r == spawnRr)) continue;
                    if (region[c, r] != targetRegion) continue;
                    int pc = parentCol[c, r];
                    int pr = parentRow[c, r];
                    if (pc < 0 || pr != r) continue;
                    if (region[pc, pr] != targetRegion) continue;

                    int sz = subtreeSize[c, r];
                    if (sz < minSize || sz > maxSize) continue;

                    int score = Math.Abs(sz - idealSize) * 10 - depth[c, r];
                    if (score < bestScore)
                    {
                        bestScore = score;
                        gateChildC = c;
                        gateChildR = r;
                    }
                }
            }
            return gateChildC >= 0;
        }

        int redGateC = -1, redGateR = -1;
        if (!TryPickHorizontalGate(0, 6, totalPlayableRooms - 6, totalPlayableRooms / 2, out redGateC, out redGateR))
        {
            TryPickHorizontalGate(0, 2, totalPlayableRooms - 2, totalPlayableRooms / 2, out redGateC, out redGateR);
        }
        if (redGateC < 0)
        {
            TryPickHorizontalGate(0, 1, totalPlayableRooms - 1, totalPlayableRooms / 3, out redGateC, out redGateR);
        }
        if (redGateC >= 0)
        {
            PaintSubtree(redGateC, redGateR, 1);
            int wallIdx = Math.Min(redGateC, parentCol[redGateC, redGateR]);
            horizEdges[wallIdx, redGateR] = EdgeKind.DoorRed;
        }

        int greenGateC = -1, greenGateR = -1;
        int reg1Size = redGateC >= 0 ? subtreeSize[redGateC, redGateR] : 0;
        if (reg1Size >= 4)
        {
            TryPickHorizontalGate(1, 3, reg1Size - 2, Math.Max(3, reg1Size / 2), out greenGateC, out greenGateR);
            if (greenGateC < 0) TryPickHorizontalGate(1, 1, reg1Size - 1, 2, out greenGateC, out greenGateR);
        }
        if (greenGateC < 0)
        {
            TryPickHorizontalGate(0, 1, Math.Max(1, totalPlayableRooms - reg1Size - 2), 4, out greenGateC, out greenGateR);
        }
        if (greenGateC >= 0)
        {
            PaintSubtree(greenGateC, greenGateR, 2);
            int wallIdx = Math.Min(greenGateC, parentCol[greenGateC, greenGateR]);
            horizEdges[wallIdx, greenGateR] = EdgeKind.DoorGreen;
        }

        // 5. Intra-region loops, crouch shortcuts & abundant stacked-box shootable doors
        for (int r = 0; r < roomRows; r++)
        {
            for (int c = 0; c < roomCols - 1; c++)
            {
                if (isBossCell[c, r] || isBossCell[c + 1, r]) continue;
                if (horizEdges[c, r] != EdgeKind.None) continue;
                if (region[c, r] != region[c + 1, r]) continue;

                if (rng.NextBool(0.36f))
                {
                    float roll = rng.NextFloat();
                    if (roll < 0.50f) horizEdges[c, r] = EdgeKind.CrateDoor;
                    else if (roll < 0.74f) horizEdges[c, r] = EdgeKind.CrouchVent;
                    else horizEdges[c, r] = EdgeKind.Open;
                }
            }
        }
        for (int r = 0; r < roomRows - 1; r++)
        {
            for (int c = 0; c < roomCols; c++)
            {
                if (isBossCell[c, r] || isBossCell[c, r + 1]) continue;
                if (vertEdges[c, r] != EdgeKind.None) continue;
                if (region[c, r] != region[c, r + 1]) continue;

                if (rng.NextBool(0.28f))
                {
                    vertEdges[c, r] = EdgeKind.Open;
                }
            }
        }

        int shootableCrateDoorCount = 0;
        for (int r = 0; r < roomRows; r++)
        {
            for (int c = 0; c < roomCols - 1; c++)
            {
                if (horizEdges[c, r] == EdgeKind.CrateDoor)
                {
                    shootableCrateDoorCount++;
                    continue;
                }
                if (horizEdges[c, r] != EdgeKind.Open) continue;
                if ((c == spawnRc && r == spawnRr) || (c + 1 == spawnRc && r == spawnRr)) continue;

                if (rng.NextBool(0.36f))
                {
                    horizEdges[c, r] = EdgeKind.CrateDoor;
                    shootableCrateDoorCount++;
                }
            }
        }

        int bossDoorWallIdx = entranceOnLeft ? bossRc - 1 : bossRc + BossHangarCols - 1;
        horizEdges[bossDoorWallIdx, bossEntryInnerRr] = EdgeKind.DoorBlue;

        // 6. Choose deep rooms in each wing for Red, Green, and Blue Keycards
        (int C, int R) FindFarthestRoomInRegion(int targetRegion, (int C, int R) avoidA, (int C, int R) avoidB)
        {
            int bestC = -1, bestR = -1, bestScore = -1;
            for (int c = 0; c < roomCols; c++)
            {
                for (int r = 0; r < roomRows; r++)
                {
                    if (isBossCell[c, r] || region[c, r] != targetRegion) continue;
                    if ((c == avoidA.C && r == avoidA.R) || (c == avoidB.C && r == avoidB.R)) continue;
                    int score = depth[c, r] * 4 + (children[c, r].Count == 0 ? 6 : 0);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestC = c;
                        bestR = r;
                    }
                }
            }
            if (bestC >= 0) return (bestC, bestR);
            for (int c = 0; c < roomCols; c++)
                for (int r = 0; r < roomRows; r++)
                    if (!isBossCell[c, r] && region[c, r] == targetRegion)
                        return (c, r);
            return (spawnRc, spawnRr);
        }

        var redKeyRoom = FindFarthestRoomInRegion(0, (spawnRc, spawnRr), (-1, -1));
        var greenKeyRoom = FindFarthestRoomInRegion(1, (spawnRc, spawnRr), redKeyRoom);
        var blueKeyRoom = FindFarthestRoomInRegion(2, redKeyRoom, greenKeyRoom);

        // 7. Carve 2x3 Boss Hangar (29x20 open interior = 464x320 px!)
        int hangarLeftCol = GetRoomInteriorLeft(bossRc);
        int hangarRightCol = GetRoomInteriorRight(bossRc + BossHangarCols - 1);
        int hangarTopRow = GetRoomInteriorTop(bossRr);
        int hangarFloorRow = GetRoomFloorRow(bossRr + BossHangarRows - 1);

        for (int r = hangarTopRow; r < hangarFloorRow; r++)
        {
            for (int c = hangarLeftCol; c <= hangarRightCol; c++)
            {
                SetT(c, r, TileType.Empty);
            }
        }
        for (int c = hangarLeftCol; c <= hangarRightCol; c++)
        {
            SetT(c, hangarFloorRow, TileType.Solid);
        }
        // Two tiered tactical catwalk balconies on the entry side for dodging boss volleys
        int catStart = entranceOnLeft ? hangarLeftCol + 2 : hangarRightCol - 5;
        for (int c = catStart; c < catStart + 4; c++)
        {
            SetT(c, hangarFloorRow - 4, TileType.OneWayPlatform);
            SetT(c, hangarFloorRow - 8, TileType.OneWayPlatform);
        }

        // 8. Carve all Horizontal Doorways
        for (int r = 0; r < roomRows; r++)
        {
            int floorRow = GetRoomFloorRow(r);
            for (int c = 0; c < roomCols - 1; c++)
            {
                EdgeKind kind = horizEdges[c, r];
                if (kind == EdgeKind.None) continue;

                int wallCol = GetRightWallCol(c);
                switch (kind)
                {
                    case EdgeKind.Open:
                        SetT(wallCol, floorRow - 1, TileType.Empty);
                        SetT(wallCol, floorRow - 2, TileType.Empty);
                        SetT(wallCol, floorRow - 3, TileType.Empty);
                        break;

                    case EdgeKind.CrateDoor:
                        SetT(wallCol, floorRow - 1, TileType.Crate);
                        SetT(wallCol, floorRow - 2, TileType.Crate);
                        SetT(wallCol, floorRow - 3, TileType.Crate);
                        break;

                    case EdgeKind.CrouchVent:
                        SetT(wallCol, floorRow - 1, TileType.Empty);
                        SetT(wallCol, floorRow - 2, TileType.Solid);
                        SetT(wallCol, floorRow - 3, TileType.Solid);
                        break;

                    case EdgeKind.DoorRed:
                        SetT(wallCol, floorRow - 1, TileType.DoorRed);
                        SetT(wallCol, floorRow - 2, TileType.DoorRed);
                        SetT(wallCol, floorRow - 3, TileType.DoorRed);
                        break;

                    case EdgeKind.DoorGreen:
                        SetT(wallCol, floorRow - 1, TileType.DoorGreen);
                        SetT(wallCol, floorRow - 2, TileType.DoorGreen);
                        SetT(wallCol, floorRow - 3, TileType.DoorGreen);
                        break;

                    case EdgeKind.DoorBlue:
                        SetT(wallCol, floorRow - 1, TileType.DoorBlue);
                        SetT(wallCol, floorRow - 2, TileType.DoorBlue);
                        SetT(wallCol, floorRow - 3, TileType.DoorBlue);
                        break;
                }
            }
        }

        // 9. Carve Vertical Ladder Shafts & Drop-Hatches
        var shaftCols = new HashSet<(int RC, int RR, int Col)>();

        for (int r = 0; r < roomRows - 1; r++)
        {
            int upperFloorRow = GetRoomFloorRow(r);
            int lowerFloorRow = GetRoomFloorRow(r + 1);
            for (int c = 0; c < roomCols; c++)
            {
                if (vertEdges[c, r] == EdgeKind.None) continue;

                int x0 = GetRoomInteriorLeft(c);
                int shaftCol = x0 + rng.NextInt(3, RoomWidth - 5);

                SetT(shaftCol, upperFloorRow, TileType.Ladder);
                SetT(shaftCol + 1, upperFloorRow, TileType.OneWayPlatform);

                for (int lr = upperFloorRow; lr < lowerFloorRow; lr++)
                {
                    SetT(shaftCol, lr, TileType.Ladder);
                }

                shaftCols.Add((c, r, shaftCol));
                shaftCols.Add((c, r, shaftCol + 1));
                shaftCols.Add((c, r + 1, shaftCol));
                shaftCols.Add((c, r + 1, shaftCol + 1));
            }
        }

        // 10. Pack EVERY compact 15x7 room with rich platforms, multiple monsters, and abundant goodies!
        var monsterSpawns = new List<MazeMonsterSpawn>();
        var pickupSpawns = new List<MazePickupSpawn>();
        int ts = PhysicsConstants.TileSize;
        int bonusHealth = Math.Max(0, (stage - 1) / 2);

        bool IsColumnProtected(int rc, int rr, int col)
        {
            int x0 = GetRoomInteriorLeft(rc);
            int x1 = GetRoomInteriorRight(rc);
            // Keep 1 column immediately inside left/right walls clear for doorway entry
            if (col <= x0 || col >= x1) return true;
            for (int dc = -1; dc <= 1; dc++)
            {
                if (shaftCols.Contains((rc, rr, col + dc))) return true;
            }
            return false;
        }

        void AddPickup(PickupType type, int col, int row, int rc, int rr)
        {
            if (GetT(col, row) != TileType.Empty) return;
            pickupSpawns.Add(new MazePickupSpawn
            {
                Type = type,
                Position = new Vector2f(col * ts + 2, row * ts + 2),
                RoomCol = rc,
                RoomRow = rr
            });
        }

        void AddGroundMonster(MonsterType type, int col, int supportRow, int rc, int rr)
        {
            float h = type == MonsterType.HeavyGuard ? 26f : 14f;
            monsterSpawns.Add(new MazeMonsterSpawn
            {
                Type = type,
                Position = new Vector2f(col * ts, supportRow * ts - h),
                PlatformY = supportRow * ts,
                BonusHealth = bonusHealth,
                RoomCol = rc,
                RoomRow = rr
            });
        }

        void AddAirMonster(MonsterType type, int col, int row, int rc, int rr)
        {
            monsterSpawns.Add(new MazeMonsterSpawn
            {
                Type = type,
                Position = new Vector2f(col * ts + 1, row * ts),
                PlatformY = 0,
                BonusHealth = bonusHealth,
                RoomCol = rc,
                RoomRow = rr
            });
        }

        var powerupCycle = new[]
        {
            PickupType.RapidFire,
            PickupType.SpreadShot,
            PickupType.PiercingPlasma,
            isZeroGravity ? PickupType.ItemMagnet : PickupType.HighJumpBoots,
            PickupType.Invulnerability
        };
        int powerupCursor = 0;
        PickupType NextPowerup() => powerupCycle[(powerupCursor++) % powerupCycle.Length];

        for (int rr = 0; rr < roomRows; rr++)
        {
            int topRow = GetRoomInteriorTop(rr);
            int floorRow = GetRoomFloorRow(rr);

            for (int rc = 0; rc < roomCols; rc++)
            {
                if (isBossCell[rc, rr]) continue;

                int x0 = GetRoomInteriorLeft(rc);
                int x1 = GetRoomInteriorRight(rc);
                bool isSpawn = (rc == spawnRc && rr == spawnRr);
                bool isKeyRoom = (rc == redKeyRoom.C && rr == redKeyRoom.R) ||
                                 (rc == greenKeyRoom.C && rr == greenKeyRoom.R) ||
                                 (rc == blueKeyRoom.C && rr == blueKeyRoom.R);
                bool isDeadEnd = !isSpawn && children[rc, rr].Count == 0;

                if (isSpawn)
                {
                    // Welcoming starter room with overhead catwalk & gleaming starter gems
                    for (int c = x0 + 4; c <= x0 + 9; c++)
                        if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);
                    AddPickup(PickupType.BlueGem, x0 + 5, floorRow - 4, rc, rr);
                    AddPickup(PickupType.RedRuby, x0 + 7, floorRow - 4, rc, rr);
                    AddPickup(PickupType.BlueGem, x0 + 9, floorRow - 4, rc, rr);
                    continue;
                }

                int archetype = isDeadEnd ? 5 : rng.NextInt(0, 6);
                switch (archetype)
                {
                    case 0: // Dual-Deck Security Corridor (Twin Catwalks + Turret + Patrol + Goodie Row)
                    {
                        for (int c = x0 + 2; c <= x0 + 6; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);
                        for (int c = x0 + 8; c <= x1 - 2; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);
                        if (!IsColumnProtected(rc, rr, x0 + 7))
                            SetT(x0 + 7, floorRow - 1, TileType.Crate);

                        int turretCol = x0 + rng.NextInt(3, 7);
                        if (!IsColumnProtected(rc, rr, turretCol))
                            AddAirMonster(MonsterType.CeilingTurret, turretCol, topRow, rc, rr);
                        int turretCol2 = x0 + rng.NextInt(8, RoomWidth - 3);
                        if (!IsColumnProtected(rc, rr, turretCol2))
                            AddAirMonster(MonsterType.CeilingTurret, turretCol2, topRow, rc, rr);

                        AddGroundMonster(MonsterType.PatrolDroid, x0 + 4, floorRow, rc, rr);
                        AddGroundMonster(MonsterType.PatrolDroid, x0 + 9, floorRow - 3, rc, rr);
                        if (rng.NextBool(0.65f))
                            AddAirMonster(MonsterType.HoverDrone, x0 + 7, floorRow - 5, rc, rr);

                        AddPickup(PickupType.BlueGem, x0 + 3, floorRow - 4, rc, rr);
                        AddPickup(PickupType.RedRuby, x0 + 5, floorRow - 4, rc, rr);
                        AddPickup(PickupType.BlueGem, x0 + 10, floorRow - 4, rc, rr);
                        if (rng.NextBool(0.30f))
                            AddPickup(PickupType.MedKit, x0 + 11, floorRow - 1, rc, rr);
                        break;
                    }

                    case 1: // Crouch Ventilation Duct + Upper Catwalk + Crate Stash
                    {
                        int ductStart = x0 + 4;
                        int ductLen = 4;
                        bool canDuct = true;
                        for (int c = ductStart - 1; c <= ductStart + ductLen; c++)
                            if (IsColumnProtected(rc, rr, c)) { canDuct = false; break; }

                        if (canDuct)
                        {
                            for (int c = ductStart; c < ductStart + ductLen; c++)
                                SetT(c, floorRow - 2, TileType.Solid);
                            SetT(ductStart, floorRow - 1, TileType.Crate);

                            // Hidden stash inside the 1-cell crouch tunnel!
                            AddPickup(rng.NextBool(0.5f) ? PickupType.MedKit : PickupType.GoldCartridge, ductStart + 1, floorRow - 1, rc, rr);
                            AddPickup(PickupType.RedRuby, ductStart + 2, floorRow - 1, rc, rr);
                            AddPickup(PickupType.BlueGem, ductStart + 3, floorRow - 1, rc, rr);

                            // Guard on top of the duct roof + hover drone
                            AddGroundMonster(MonsterType.PatrolDroid, ductStart + 1, floorRow - 2, rc, rr);
                        }
                        else
                        {
                            for (int c = x0 + 3; c <= x1 - 3; c++)
                                if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);
                            AddPickup(PickupType.GoldCartridge, x0 + 6, floorRow - 4, rc, rr);
                            AddPickup(PickupType.BlueGem, x0 + 8, floorRow - 4, rc, rr);
                        }

                        // Overhead high shelf on right
                        for (int c = x0 + 9; c <= x1 - 2; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 4, TileType.OneWayPlatform);
                        AddPickup(rng.NextBool(0.28f) ? NextPowerup() : PickupType.RedRuby, x0 + 10, floorRow - 5, rc, rr);
                        AddAirMonster(MonsterType.HoverDrone, x0 + 9, floorRow - 3, rc, rr);
                        AddAirMonster(MonsterType.CeilingTurret, x0 + 3, topRow, rc, rr);
                        AddGroundMonster(MonsterType.HeavyGuard, x0 + 10, floorRow, rc, rr);
                        break;
                    }

                    case 2: // Staggered Multi-Tier Platform Gallery (3 Shelves + Hound & Drone + Gem Trail)
                    {
                        for (int c = x0 + 2; c <= x0 + 5; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 2, TileType.OneWayPlatform);
                        for (int c = x0 + 6; c <= x0 + 10; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 4, TileType.OneWayPlatform);
                        for (int c = x0 + 10; c <= x1 - 1; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 2, TileType.OneWayPlatform);

                        AddAirMonster(MonsterType.HoverDrone, x0 + 6, floorRow - 3, rc, rr);
                        AddAirMonster(MonsterType.HoverDrone, x0 + 11, floorRow - 5, rc, rr);
                        AddGroundMonster(MonsterType.MechaHound, x0 + 5, floorRow, rc, rr);
                        AddAirMonster(MonsterType.CeilingTurret, x0 + 10, topRow, rc, rr);

                        AddPickup(PickupType.BlueGem, x0 + 3, floorRow - 3, rc, rr);
                        AddPickup(PickupType.RedRuby, x0 + 7, floorRow - 5, rc, rr);
                        AddPickup(PickupType.GoldCartridge, x0 + 9, floorRow - 5, rc, rr);
                        AddPickup(PickupType.BlueGem, x0 + 11, floorRow - 3, rc, rr);
                        break;
                    }

                    case 3: // Hazard Spike Pit + Elevated Overpass + Crate Pile
                    {
                        int pitCol = x0 + 6;
                        bool canPit = true;
                        for (int c = pitCol - 1; c <= pitCol + 2; c++)
                            if (IsColumnProtected(rc, rr, c)) { canPit = false; break; }

                        if (canPit)
                        {
                            SetT(pitCol, floorRow - 1, TileType.Hazard);
                            SetT(pitCol + 1, floorRow - 1, TileType.Hazard);
                            for (int c = pitCol - 2; c <= pitCol + 3; c++)
                                if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);

                            AddPickup(PickupType.RedRuby, pitCol - 1, floorRow - 4, rc, rr);
                            AddPickup(PickupType.GoldCartridge, pitCol, floorRow - 4, rc, rr);
                            AddPickup(PickupType.RedRuby, pitCol + 1, floorRow - 4, rc, rr);
                        }
                        else
                        {
                            for (int c = x0 + 3; c <= x1 - 3; c++)
                                if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);
                            AddPickup(PickupType.GoldCartridge, x0 + 6, floorRow - 4, rc, rr);
                        }

                        if (!IsColumnProtected(rc, rr, x0 + 2))
                            SetT(x0 + 2, floorRow - 1, TileType.Crate);
                        AddAirMonster(MonsterType.HoverDrone, x0 + 8, floorRow - 5, rc, rr);
                        AddAirMonster(MonsterType.CeilingTurret, x0 + 4, topRow, rc, rr);
                        AddAirMonster(MonsterType.CeilingTurret, x0 + 10, topRow, rc, rr);
                        AddGroundMonster(MonsterType.PatrolDroid, x0 + 10, floorRow, rc, rr);
                        break;
                    }

                    case 4: // Heavy Mech Bunker (Crate Barricade + Upper Deck + HeavyGuard + Support)
                    {
                        if (!IsColumnProtected(rc, rr, x0 + 4))
                        {
                            SetT(x0 + 4, floorRow - 1, TileType.Crate);
                            SetT(x0 + 4, floorRow - 2, TileType.Crate);
                        }
                        for (int c = x0 + 3; c <= x1 - 2; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);

                        AddGroundMonster(MonsterType.HeavyGuard, x0 + 8, floorRow, rc, rr);
                        AddGroundMonster(MonsterType.PatrolDroid, x0 + 6, floorRow - 3, rc, rr);
                        AddAirMonster(MonsterType.CeilingTurret, x0 + 10, topRow, rc, rr);
                        AddAirMonster(MonsterType.HoverDrone, x0 + 3, floorRow - 5, rc, rr);

                        AddPickup(PickupType.MedKit, x0 + 10, floorRow - 4, rc, rr);
                        AddPickup(PickupType.RedRuby, x0 + 8, floorRow - 4, rc, rr);
                        AddPickup(rng.NextBool(0.35f) ? NextPowerup() : PickupType.GoldCartridge, x0 + 4, floorRow - 4, rc, rr);
                        break;
                    }

                    default: // Case 5: Packed Armory Vault / Treasure Chamber (Powerup + MedKit + Gems + Guard!)
                    {
                        if (!IsColumnProtected(rc, rr, x0 + 5))
                        {
                            SetT(x0 + 5, floorRow - 1, TileType.Crate);
                            SetT(x0 + 5, floorRow - 2, TileType.Crate);
                        }
                        for (int c = x0 + 2; c <= x1 - 2; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);

                        // Guaranteed juicy Powerup Badge + MedKit + Gem cluster!
                        AddPickup(NextPowerup(), x0 + 7, floorRow - 4, rc, rr);
                        AddPickup(PickupType.MedKit, x0 + 9, floorRow - 4, rc, rr);
                        AddPickup(PickupType.GoldCartridge, x0 + 5, floorRow - 4, rc, rr);
                        AddPickup(PickupType.RedRuby, x0 + 3, floorRow - 4, rc, rr);
                        AddPickup(PickupType.BlueGem, x0 + 11, floorRow - 4, rc, rr);

                        if (!isKeyRoom)
                        {
                            AddGroundMonster(MonsterType.HeavyGuard, x0 + 8, floorRow, rc, rr);
                            AddAirMonster(MonsterType.HoverDrone, x0 + 4, floorRow - 5, rc, rr);
                            AddAirMonster(MonsterType.CeilingTurret, x0 + 10, topRow, rc, rr);
                        }
                        else
                        {
                            // Guard keycard rooms fiercely with a Heavy Guard + Drone + Turret!
                            AddGroundMonster(MonsterType.HeavyGuard, x0 + 4, floorRow, rc, rr);
                            AddAirMonster(MonsterType.HoverDrone, x0 + 9, floorRow - 5, rc, rr);
                            AddAirMonster(MonsterType.CeilingTurret, x0 + 3, topRow, rc, rr);
                        }
                        break;
                    }
                }

                // Ambient bonus goodie along floor so every corridor feels lively & rewarding
                if (rng.NextBool(0.85f))
                {
                    int bonusCol = x0 + rng.NextInt(2, RoomWidth - 3);
                    PickupType bonusType = rng.NextBool(0.18f)
                        ? PickupType.MedKit
                        : (rng.NextBool(0.45f) ? PickupType.RedRuby : PickupType.BlueGem);
                    AddPickup(bonusType, bonusCol, floorRow - 1, rc, rr);
                }
            }
        }

        // 11. Place the 3 Color-Coded Keycards cleanly on floor pedestals in their target rooms
        Vector2f PlaceKeycard(PickupType keyType, (int C, int R) room)
        {
            int x0 = GetRoomInteriorLeft(room.C);
            int floorRow = GetRoomFloorRow(room.R);
            int keyCol = x0 + RoomWidth / 2;

            for (int c = keyCol - 1; c <= keyCol + 1; c++)
            {
                if (GetT(c, floorRow - 1) is TileType.Crate or TileType.Hazard or TileType.Solid)
                    SetT(c, floorRow - 1, TileType.Empty);
                if (GetT(c, floorRow - 2) is TileType.Crate or TileType.Hazard or TileType.Solid)
                    SetT(c, floorRow - 2, TileType.Empty);
            }

            var pos = new Vector2f(keyCol * ts + 2, (floorRow - 1) * ts + 2);
            // Clear any non-keycard pickup right on top of the keycard pedestal
            for (int i = pickupSpawns.Count - 1; i >= 0; i--)
            {
                if (MathF.Abs(pickupSpawns[i].Position.X - pos.X) < 14f &&
                    MathF.Abs(pickupSpawns[i].Position.Y - pos.Y) < 14f)
                {
                    pickupSpawns.RemoveAt(i);
                }
            }

            pickupSpawns.Add(new MazePickupSpawn
            {
                Type = keyType,
                Position = pos,
                RoomCol = room.C,
                RoomRow = room.R
            });
            return pos;
        }

        Vector2f redKeyPos = PlaceKeycard(PickupType.KeycardRed, redKeyRoom);
        Vector2f greenKeyPos = PlaceKeycard(PickupType.KeycardGreen, greenKeyRoom);
        Vector2f blueKeyPos = PlaceKeycard(PickupType.KeycardBlue, blueKeyRoom);

        // 12. Spawn hygiene pass: deduplicate close pickups, snap monster heights, prune solid-clipped/overlapping monsters
        for (int i = pickupSpawns.Count - 1; i >= 0; i--)
        {
            var p = pickupSpawns[i];
            if (p.Type is PickupType.KeycardRed or PickupType.KeycardGreen or PickupType.KeycardBlue) continue;
            int pc = (int)MathF.Floor((p.Position.X + PickupItem.Width * 0.5f) / ts);
            int pr = (int)MathF.Floor((p.Position.Y + PickupItem.Height * 0.5f) / ts);
            if (AabbCollisionResolver.IsSolid(GetT(pc, pr)) || GetT(pc, pr) == TileType.Hazard)
            {
                pickupSpawns.RemoveAt(i);
                continue;
            }
            bool dup = false;
            for (int j = 0; j < i; j++)
            {
                if (MathF.Abs(pickupSpawns[j].Position.X - p.Position.X) < 12f &&
                    MathF.Abs(pickupSpawns[j].Position.Y - p.Position.Y) < 12f)
                {
                    dup = true;
                    break;
                }
            }
            if (dup) pickupSpawns.RemoveAt(i);
        }

        for (int i = monsterSpawns.Count - 1; i >= 0; i--)
        {
            var ms = monsterSpawns[i];
            float mh = ms.Type == MonsterType.HeavyGuard ? 26f : (ms.Type is MonsterType.HoverDrone or MonsterType.CeilingTurret ? 12f : 14f);
            float mw = ms.Type == MonsterType.MechaHound ? 24f : (ms.Type == MonsterType.HeavyGuard ? 16f : 14f);
            if (ms.PlatformY > 0)
            {
                ms.Position = new Vector2f(ms.Position.X, ms.PlatformY - mh);
                monsterSpawns[i] = ms;
            }

            int minC = (int)MathF.Floor((ms.Position.X + 1f) / ts);
            int maxC = (int)MathF.Floor((ms.Position.X + mw - 1f) / ts);
            int minR = (int)MathF.Floor((ms.Position.Y + 1f) / ts);
            int maxR = (int)MathF.Floor((ms.Position.Y + mh - 1f) / ts);
            bool clipped = false;
            for (int c = minC; c <= maxC && !clipped; c++)
            {
                for (int r = minR; r <= maxR; r++)
                {
                    TileType tt = GetT(c, r);
                    if (AabbCollisionResolver.IsSolid(tt) || tt == TileType.Hazard) { clipped = true; break; }
                }
            }

            // For ground monsters, verify they actually have walkable support under them
            if (!clipped && ms.PlatformY > 0)
            {
                int footRow = (int)MathF.Floor((ms.PlatformY + 1f) / ts);
                int midC = (int)MathF.Floor((ms.Position.X + mw * 0.5f) / ts);
                TileType support = GetT(midC, footRow);
                if (!AabbCollisionResolver.IsSolid(support) && support != TileType.OneWayPlatform)
                {
                    clipped = true;
                }
            }

            bool overlapsPickup = false;
            for (int p = 0; p < pickupSpawns.Count && !clipped; p++)
            {
                if (MathF.Abs(ms.Position.X - pickupSpawns[p].Position.X) < 18f &&
                    MathF.Abs(ms.Position.Y - pickupSpawns[p].Position.Y) < 14f)
                {
                    overlapsPickup = true;
                    break;
                }
            }

            if (clipped || overlapsPickup)
            {
                monsterSpawns.RemoveAt(i);
            }
        }

        // 12b. Reduce overall maze monster population by ~20% deterministically (keep 80% of valid spawns)
        for (int i = monsterSpawns.Count - 1; i >= 0; i--)
        {
            if (rng.NextFloat() < 0.20f)
            {
                monsterSpawns.RemoveAt(i);
            }
        }

        // 12c. Add extra shootable boxes inside rooms & seed visible powerup loot inside boxes!
        var crateLoot = new Dictionary<(int Col, int Row), PickupType>();
        var crateLootPool = new[]
        {
            PickupType.RapidFire,
            PickupType.SpreadShot,
            PickupType.PiercingPlasma,
            isZeroGravity ? PickupType.ItemMagnet : PickupType.HighJumpBoots,
            PickupType.Invulnerability,
            PickupType.GoldCartridge,
            PickupType.MedKit
        };
        int crateLootCursor = 0;

        for (int rr = 0; rr < roomRows; rr++)
        {
            int topRow = GetRoomInteriorTop(rr);
            int floorRow = GetRoomFloorRow(rr);
            for (int rc = 0; rc < roomCols; rc++)
            {
                if (isBossCell[rc, rr]) continue;
                int x0 = GetRoomInteriorLeft(rc);
                int x1 = GetRoomInteriorRight(rc);

                // Add 1 extra shootable crate in most non-spawn rooms (strictly clear of doors/shafts/keys/pickups/monsters!)
                if (rng.NextBool(0.65f) && !(rc == spawnRc && rr == spawnRr))
                {
                    int extraCol = x0 + rng.NextInt(2, RoomWidth - 3);
                    if (!IsColumnProtected(rc, rr, extraCol) &&
                        GetT(extraCol, floorRow - 1) == TileType.Empty &&
                        GetT(extraCol, floorRow) is TileType.Solid or TileType.OneWayPlatform)
                    {
                        float crateMinX = extraCol * ts - 2f;
                        float crateMaxX = (extraCol + 1) * ts + 2f;
                        float crateMinY = (floorRow - 1) * ts - 2f;
                        float crateMaxY = floorRow * ts + 2f;

                        bool occupied = false;
                        for (int p = 0; p < pickupSpawns.Count; p++)
                        {
                            var ps = pickupSpawns[p];
                            if (ps.Position.X + PickupItem.Width > crateMinX && ps.Position.X < crateMaxX &&
                                ps.Position.Y + PickupItem.Height > crateMinY && ps.Position.Y < crateMaxY)
                            {
                                occupied = true;
                                break;
                            }
                        }
                        for (int m = 0; m < monsterSpawns.Count && !occupied; m++)
                        {
                            var ms = monsterSpawns[m];
                            float mw = ms.Type == MonsterType.MechaHound ? 24f : (ms.Type == MonsterType.HeavyGuard ? 16f : 14f);
                            float mh = ms.Type == MonsterType.HeavyGuard ? 26f : 14f;
                            if (ms.Position.X + mw > crateMinX && ms.Position.X < crateMaxX &&
                                ms.Position.Y + mh > crateMinY && ms.Position.Y < crateMaxY)
                            {
                                occupied = true;
                                break;
                            }
                        }

                        if (!occupied)
                        {
                            SetT(extraCol, floorRow - 1, TileType.Crate);
                        }
                    }
                }

                // Assign visible powerup loot inside ~30% of shootable crates in this room
                for (int r = topRow; r < floorRow; r++)
                {
                    for (int c = x0; c <= x1; c++)
                    {
                        if (GetT(c, r) == TileType.Crate && !crateLoot.ContainsKey((c, r)) && rng.NextBool(0.32f))
                        {
                            crateLoot[(c, r)] = crateLootPool[(crateLootCursor++) % crateLootPool.Length];
                        }
                    }
                }
            }
        }

        // 13. Compute Spawn Position & Boss Chamber descriptor
        int spawnCol = GetRoomInteriorLeft(spawnRc) + 2;
        int spawnFloorRow = GetRoomFloorRow(spawnRr);
        SetT(spawnCol, spawnFloorRow - 1, TileType.Empty);
        SetT(spawnCol, spawnFloorRow - 2, TileType.Empty);
        var spawnPos = new Vector2f(spawnCol * ts + 2, spawnFloorRow * ts - 24f);

        var bossChamber = new MazeBossChamber
        {
            LeftCol = hangarLeftCol,
            RightCol = hangarRightCol,
            TopRow = hangarTopRow,
            FloorRow = hangarFloorRow,
            DoorCol = GetRightWallCol(bossDoorWallIdx),
            DoorRowBottom = hangarFloorRow - 1,
            EntranceOnLeft = entranceOnLeft
        };

        return new MazeStageState(
            stage,
            roomCols,
            roomRows,
            widthTiles,
            heightTiles,
            tiles,
            spawnPos,
            (spawnRc, spawnRr),
            bossChamber,
            redKeyPos,
            greenKeyPos,
            blueKeyPos,
            monsterSpawns,
            pickupSpawns,
            shootableCrateDoorCount,
            crateLoot);
    }

    public static int GetRoomInteriorLeft(int rc) => 1 + rc * RoomWidth;
    public static int GetRoomInteriorRight(int rc) => 1 + (rc + 1) * RoomWidth - 2;
    public static int GetRightWallCol(int rc) => 1 + (rc + 1) * RoomWidth - 1;
    public static int GetRoomInteriorTop(int rr) => 1 + rr * RoomHeight;
    public static int GetRoomFloorRow(int rr) => 1 + (rr + 1) * RoomHeight - 1;

    /// <summary>
    /// Tile-level progression BFS verifier: proves that starting from Spawn with zero keycards,
    /// the player can physically reach Red Key -> Green Key -> Blue Key -> Boss Hangar interior.
    /// </summary>
    public static bool VerifySolvability(MazeStageState maze, out string failureReason)
    {
        int w = maze.WidthTiles;
        int h = maze.HeightTiles;
        int ts = PhysicsConstants.TileSize;

        TileType At(int c, int r) =>
            (uint)c < (uint)w && (uint)r < (uint)h ? maze.Tiles[r * w + c] : TileType.Border;

        bool CanPass(int c, int r, bool hasRed, bool hasGreen, bool hasBlue)
        {
            TileType t = At(c, r);
            return t switch
            {
                TileType.Empty => true,
                TileType.OneWayPlatform => true,
                TileType.Ladder => true,
                TileType.Crate => true,
                TileType.Hazard => true,
                TileType.DoorRed => hasRed,
                TileType.DoorGreen => hasGreen,
                TileType.DoorBlue => hasBlue,
                _ => false
            };
        }

        int startC = (int)MathF.Floor((maze.SpawnPosition.X + 6) / ts);
        int startR = (int)MathF.Floor((maze.SpawnPosition.Y + 18) / ts);

        int redC = (int)MathF.Floor(maze.RedKeyPosition.X / ts);
        int redR = (int)MathF.Floor(maze.RedKeyPosition.Y / ts);
        int greenC = (int)MathF.Floor(maze.GreenKeyPosition.X / ts);
        int greenR = (int)MathF.Floor(maze.GreenKeyPosition.Y / ts);
        int blueC = (int)MathF.Floor(maze.BlueKeyPosition.X / ts);
        int blueR = (int)MathF.Floor(maze.BlueKeyPosition.Y / ts);

        int bossC = (maze.BossChamber.LeftCol + maze.BossChamber.RightCol) / 2;
        int bossR = maze.BossChamber.FloorRow - 2;

        bool Reachable(int targetC, int targetR, bool hasRed, bool hasGreen, bool hasBlue)
        {
            var seen = new bool[w * h];
            var q = new Queue<(int C, int R)>();
            q.Enqueue((startC, startR));
            seen[startR * w + startC] = true;

            ReadOnlySpan<(int DC, int DR)> steps = stackalloc (int, int)[] { (1, 0), (-1, 0), (0, 1), (0, -1) };

            while (q.Count > 0)
            {
                var (c, r) = q.Dequeue();
                if (c == targetC && r == targetR) return true;

                for (int i = 0; i < steps.Length; i++)
                {
                    int nc = c + steps[i].DC;
                    int nr = r + steps[i].DR;
                    if ((uint)nc >= (uint)w || (uint)nr >= (uint)h) continue;
                    int idx = nr * w + nc;
                    if (seen[idx]) continue;
                    if (!CanPass(nc, nr, hasRed, hasGreen, hasBlue)) continue;
                    seen[idx] = true;
                    q.Enqueue((nc, nr));
                }
            }
            return false;
        }

        if (!Reachable(redC, redR, false, false, false))
        {
            failureReason = $"Stage {maze.StageNumber}: Red Keycard at ({redC},{redR}) is unreachable from Spawn ({startC},{startR})!";
            return false;
        }
        if (!Reachable(greenC, greenR, true, false, false))
        {
            failureReason = $"Stage {maze.StageNumber}: Green Keycard at ({greenC},{greenR}) is unreachable with Red Keycard!";
            return false;
        }
        if (!Reachable(blueC, blueR, true, true, false))
        {
            failureReason = $"Stage {maze.StageNumber}: Blue Keycard at ({blueC},{blueR}) is unreachable with Red+Green Keycards!";
            return false;
        }
        if (Reachable(bossC, bossR, true, true, false))
        {
            failureReason = $"Stage {maze.StageNumber}: Boss Hangar ({bossC},{bossR}) was reachable WITHOUT the Blue Keycard!";
            return false;
        }
        if (!Reachable(bossC, bossR, true, true, true))
        {
            failureReason = $"Stage {maze.StageNumber}: Boss Hangar ({bossC},{bossR}) is unreachable even with all 3 Keycards!";
            return false;
        }

        failureReason = string.Empty;
        return true;
    }
}
