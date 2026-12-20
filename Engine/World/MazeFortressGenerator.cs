using System;
using System.Collections.Generic;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Physics;

namespace JumpRunShoot.Engine.World;

/// <summary>
/// Generates big, classic multi-floor tech-fortress Maze Stages (Option A: Stage 1, 2, 3...)
/// featuring 3-color security keycard progression (Red -> Green -> Blue), shootable stacked-crate doors,
/// 1-cell crouch ventilation ducts, vertical ladder shafts, hazard galleries, armory vaults,
/// and a dedicated 2x2 Boss Hangar in the opposite corner.
/// </summary>
public static class MazeFortressGenerator
{
    public const int RoomWidth = 20;
    public const int RoomHeight = 10;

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
            1 => (6, 5), // 30 big rooms (122x52 tiles = 1952x832 px)
            2 => (7, 5), // 35 big rooms (142x52 tiles)
            3 => (7, 6), // 42 big rooms (142x62 tiles)
            _ => (8, 6)  // 48 big rooms (162x62 tiles)
        };
    }

    public static MazeStageState Generate(string seed, int stageNumber)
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

        // 1. Fill outer indestructible border frame + room grid divider walls & floor decks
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

        // 2. Choose Boss Hangar (2x2 corner) and opposite Spawn Room (varies per stage!)
        int cornerMode = (stage - 1) % 4;
        int bossRc = (cornerMode == 0 || cornerMode == 1) ? roomCols - 2 : 0;
        int bossRr = (cornerMode == 0 || cornerMode == 2) ? roomRows - 2 : 0;
        int spawnRc = bossRc == 0 ? roomCols - 1 : 0;
        int spawnRr = bossRr == 0 ? roomRows - 1 : 0;

        bool[,] isBossCell = new bool[roomCols, roomRows];
        for (int dr = 0; dr < 2; dr++)
            for (int dc = 0; dc < 2; dc++)
                isBossCell[bossRc + dc, bossRr + dr] = true;

        // Boss Hangar entrance connects horizontally on its bottom floor (bossRr + 1)
        bool entranceOnLeft = bossRc > 0;
        int bossEntryInnerRc = entranceOnLeft ? bossRc : bossRc + 1;
        int bossEntryInnerRr = bossRr + 1;
        int bossGateRc = entranceOnLeft ? bossRc - 1 : bossRc + 2;
        int bossGateRr = bossRr + 1;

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

            // Bias slightly toward horizontal hallways (2:1) so corridors feel long and classic like Duke 1!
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

        // 4. Compute subtree sizes & partition non-boss rooms into 3 progressive keycard wings:
        //    Region 0 (Open start -> contains Red Key)
        //    Region 1 (Behind DoorRed -> contains Green Key)
        //    Region 2 (Behind DoorGreen -> contains Blue Key)
        //    Boss Hangar (Behind DoorBlue!)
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

        // Helper: find best horizontal tree edge inside a target region whose subtree size is close to idealSize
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
                    if (pc < 0 || pr != r) continue; // Must be a horizontal tree edge!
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

        // Pick Red Gate (Region 0 -> Region 1)
        int redGateC = -1, redGateR = -1;
        if (!TryPickHorizontalGate(0, 4, totalPlayableRooms - 4, totalPlayableRooms / 2, out redGateC, out redGateR))
        {
            TryPickHorizontalGate(0, 2, totalPlayableRooms - 2, totalPlayableRooms / 2, out redGateC, out redGateR);
        }
        if (redGateC < 0)
        {
            // Ultimate fallback: pick any horizontal tree edge
            TryPickHorizontalGate(0, 1, totalPlayableRooms - 1, totalPlayableRooms / 3, out redGateC, out redGateR);
        }
        if (redGateC >= 0)
        {
            PaintSubtree(redGateC, redGateR, 1);
            int wallIdx = Math.Min(redGateC, parentCol[redGateC, redGateR]);
            horizEdges[wallIdx, redGateR] = EdgeKind.DoorRed;
        }

        // Pick Green Gate (Region 1 -> Region 2, or fallback Region 0 -> Region 2 if Region 1 had no nested horizontal branch)
        int greenGateC = -1, greenGateR = -1;
        int reg1Size = redGateC >= 0 ? subtreeSize[redGateC, redGateR] : 0;
        if (reg1Size >= 3)
        {
            TryPickHorizontalGate(1, 2, reg1Size - 1, Math.Max(2, reg1Size / 2), out greenGateC, out greenGateR);
            if (greenGateC < 0) TryPickHorizontalGate(1, 1, reg1Size - 1, 1, out greenGateC, out greenGateR);
        }
        if (greenGateC < 0)
        {
            // Place Green Wing branching off Region 0 (still locked by DoorGreen, whose key is inside Region 1!)
            TryPickHorizontalGate(0, 1, Math.Max(1, totalPlayableRooms - reg1Size - 2), 3, out greenGateC, out greenGateR);
        }
        if (greenGateC >= 0)
        {
            PaintSubtree(greenGateC, greenGateR, 2);
            int wallIdx = Math.Min(greenGateC, parentCol[greenGateC, greenGateR]);
            horizEdges[wallIdx, greenGateR] = EdgeKind.DoorGreen;
        }

        // 5. Add intra-region loops & shortcuts (NEVER crossing between different keycard regions!)
        for (int r = 0; r < roomRows; r++)
        {
            for (int c = 0; c < roomCols - 1; c++)
            {
                if (isBossCell[c, r] || isBossCell[c + 1, r]) continue;
                if (horizEdges[c, r] != EdgeKind.None) continue;
                if (region[c, r] != region[c + 1, r]) continue;

                if (rng.NextBool(0.30f))
                {
                    float roll = rng.NextFloat();
                    if (roll < 0.48f) horizEdges[c, r] = EdgeKind.CrateDoor;
                    else if (roll < 0.72f) horizEdges[c, r] = EdgeKind.CrouchVent;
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

                if (rng.NextBool(0.24f))
                {
                    vertEdges[c, r] = EdgeKind.Open;
                }
            }
        }

        // Upgrade ~35% of normal open horizontal tree passages into Shootable Stacked-Box Doors!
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
                // Keep Spawn Room's immediate doorway unobstructed for crisp opening sightlines
                if ((c == spawnRc && r == spawnRr) || (c + 1 == spawnRc && r == spawnRr)) continue;

                if (rng.NextBool(0.35f))
                {
                    horizEdges[c, r] = EdgeKind.CrateDoor;
                    shootableCrateDoorCount++;
                }
            }
        }

        // Connect Boss Hangar entrance via Blue Security Door!
        int bossDoorWallIdx = entranceOnLeft ? bossRc - 1 : bossRc + 1;
        horizEdges[bossDoorWallIdx, bossEntryInnerRr] = EdgeKind.DoorBlue;

        // 6. Pick keycard rooms (farthest room within each wing so exploration feels genuinely rewarding!)
        (int C, int R) FindFarthestRoomInRegion(int targetRegion, (int C, int R) avoidA, (int C, int R) avoidB)
        {
            int bestC = -1, bestR = -1, bestDepth = -1;
            for (int c = 0; c < roomCols; c++)
            {
                for (int r = 0; r < roomRows; r++)
                {
                    if (isBossCell[c, r] || region[c, r] != targetRegion) continue;
                    if ((c == avoidA.C && r == avoidA.R) || (c == avoidB.C && r == avoidB.R)) continue;
                    int score = depth[c, r] * 4 + (children[c, r].Count == 0 ? 5 : 0);
                    if (score > bestDepth)
                    {
                        bestDepth = score;
                        bestC = c;
                        bestR = r;
                    }
                }
            }
            if (bestC >= 0) return (bestC, bestR);
            // Fallback: any room in targetRegion
            for (int c = 0; c < roomCols; c++)
                for (int r = 0; r < roomRows; r++)
                    if (!isBossCell[c, r] && region[c, r] == targetRegion)
                        return (c, r);
            return (spawnRc, spawnRr);
        }

        var redKeyRoom = FindFarthestRoomInRegion(0, (spawnRc, spawnRr), (-1, -1));
        var greenKeyRoom = FindFarthestRoomInRegion(1, (spawnRc, spawnRr), redKeyRoom);
        var blueKeyRoom = FindFarthestRoomInRegion(2, redKeyRoom, greenKeyRoom);

        // 7. Carve Boss Hangar (2x2 completely open interior!)
        int hangarLeftCol = GetRoomInteriorLeft(bossRc);
        int hangarRightCol = GetRoomInteriorRight(bossRc + 1);
        int hangarTopRow = GetRoomInteriorTop(bossRr);
        int hangarFloorRow = GetRoomFloorRow(bossRr + 1);

        for (int r = hangarTopRow; r < hangarFloorRow; r++)
        {
            for (int c = hangarLeftCol; c <= hangarRightCol; c++)
            {
                SetT(c, r, TileType.Empty);
            }
        }
        // Reinforce Boss Hangar floor & ceiling cleanly
        for (int c = hangarLeftCol; c <= hangarRightCol; c++)
        {
            SetT(c, hangarFloorRow, TileType.Solid);
        }
        // Short tactical catwalk balcony near entry side for dodging low volleys
        int catwalkStart = entranceOnLeft ? hangarLeftCol + 2 : hangarRightCol - 6;
        int catwalkRow = hangarFloorRow - 4;
        for (int c = catwalkStart; c < catwalkStart + 5; c++)
        {
            SetT(c, catwalkRow, TileType.OneWayPlatform);
        }

        // 8. Carve all Horizontal Doorways (Open, CrateDoor, CrouchVent, DoorRed, DoorGreen, DoorBlue)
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
                        // 1-cell crouch crawlway at floor level (optional shortcut!)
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

        // 9. Track vertical shaft columns per room so interior furniture never collides with ladders
        var shaftCols = new HashSet<(int RC, int RR, int Col)>();
        var shaftColumnPerEdge = new int[roomCols, roomRows - 1];

        for (int r = 0; r < roomRows - 1; r++)
        {
            int upperFloorRow = GetRoomFloorRow(r);
            int lowerFloorRow = GetRoomFloorRow(r + 1);
            for (int c = 0; c < roomCols; c++)
            {
                if (vertEdges[c, r] == EdgeKind.None) continue;

                int x0 = GetRoomInteriorLeft(c);
                // Place shaft cleanly away from side walls (offset 4..14)
                int shaftCol = x0 + rng.NextInt(4, RoomWidth - 6);
                shaftColumnPerEdge[c, r] = shaftCol;

                // Carve 2-tile opening through floor deck: ladder column + open drop-hatch column
                SetT(shaftCol, upperFloorRow, TileType.Ladder);
                SetT(shaftCol + 1, upperFloorRow, TileType.OneWayPlatform);

                // Run continuous ladder from lower room's floor straight up into upper room's floor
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

        // 10. Decorate every playable room with rich industrial Duke-fortress architecture + monsters + loot!
        var monsterSpawns = new List<MazeMonsterSpawn>();
        var pickupSpawns = new List<MazePickupSpawn>();
        int ts = PhysicsConstants.TileSize;
        int bonusHealth = Math.Max(0, (stage - 1) / 2);

        bool IsColumnProtected(int rc, int rr, int col)
        {
            int x0 = GetRoomInteriorLeft(rc);
            int x1 = GetRoomInteriorRight(rc);
            // Keep 2 columns clear inside left/right walls for doorway clearance
            if (col <= x0 + 1 || col >= x1 - 1) return true;
            for (int dc = -1; dc <= 1; dc++)
            {
                if (shaftCols.Contains((rc, rr, col + dc))) return true;
            }
            return false;
        }

        // Collect all side dead-ends to pack extra powerup badges & medkits into rewarding vaults!
        var powerupDeck = new Queue<PickupType>(new[]
        {
            PickupType.RapidFire,
            PickupType.SpreadShot,
            PickupType.PiercingPlasma,
            PickupType.HighJumpBoots,
            PickupType.Invulnerability,
            PickupType.SpreadShot,
            PickupType.PiercingPlasma,
            PickupType.RapidFire
        });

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
                    // Clean, welcoming starter bay with an upper observation platform & starter gems
                    int platCol = x0 + 6;
                    for (int c = platCol; c < platCol + 6; c++)
                    {
                        if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);
                    }
                    pickupSpawns.Add(new MazePickupSpawn
                    {
                        Type = PickupType.BlueGem,
                        Position = new Vector2f((platCol + 2) * ts + 2, (floorRow - 4) * ts + 2),
                        RoomCol = rc,
                        RoomRow = rr
                    });
                    pickupSpawns.Add(new MazePickupSpawn
                    {
                        Type = PickupType.RedRuby,
                        Position = new Vector2f((platCol + 4) * ts + 2, (floorRow - 4) * ts + 2),
                        RoomCol = rc,
                        RoomRow = rr
                    });
                    continue;
                }

                // Pick one of 6 industrial room archetypes
                int archetype = isDeadEnd ? 5 : rng.NextInt(0, 6);
                switch (archetype)
                {
                    case 0: // Upper Security Catwalk + Turret Corridor
                    {
                        int catStart = x0 + 3;
                        int catEnd = x1 - 3;
                        int catRow = floorRow - 3;
                        for (int c = catStart; c <= catEnd; c++)
                        {
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, catRow, TileType.OneWayPlatform);
                        }
                        int midCol = (catStart + catEnd) / 2;
                        if (!IsColumnProtected(rc, rr, midCol))
                        {
                            // Mid-deck jump step crate
                            SetT(catStart + 1, floorRow - 1, TileType.Crate);
                        }
                        // Ceiling turret overhead
                        int turretCol = x0 + rng.NextInt(5, RoomWidth - 6);
                        if (!IsColumnProtected(rc, rr, turretCol))
                        {
                            monsterSpawns.Add(new MazeMonsterSpawn
                            {
                                Type = MonsterType.CeilingTurret,
                                Position = new Vector2f(turretCol * ts + 1, topRow * ts),
                                PlatformY = 0,
                                BonusHealth = bonusHealth,
                                RoomCol = rc,
                                RoomRow = rr
                            });
                        }
                        // Patrol droid on upper catwalk or main floor
                        monsterSpawns.Add(new MazeMonsterSpawn
                        {
                            Type = MonsterType.PatrolDroid,
                            Position = new Vector2f((x0 + 8) * ts, floorRow * ts - 14f),
                            PlatformY = floorRow * ts,
                            BonusHealth = bonusHealth,
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        break;
                    }

                    case 1: // Ventilation Crouch Duct + Stacked Crate Cache
                    {
                        int ductStart = x0 + 5;
                        int ductLen = 5;
                        bool canPlaceDuct = true;
                        for (int c = ductStart - 1; c <= ductStart + ductLen; c++)
                        {
                            if (IsColumnProtected(rc, rr, c)) { canPlaceDuct = false; break; }
                        }
                        if (canPlaceDuct)
                        {
                            // Low 1-cell crouch tunnel at floor level with open upper deck above!
                            for (int c = ductStart; c < ductStart + ductLen; c++)
                            {
                                SetT(c, floorRow - 2, TileType.Solid);
                            }
                            SetT(ductStart, floorRow - 1, TileType.Crate);
                            // Reward hidden inside crouch duct
                            pickupSpawns.Add(new MazePickupSpawn
                            {
                                Type = rng.NextBool(0.45f) ? PickupType.MedKit : PickupType.GoldCartridge,
                                Position = new Vector2f((ductStart + 2) * ts + 2, (floorRow - 1) * ts + 2),
                                RoomCol = rc,
                                RoomRow = rr
                            });
                            // Guard patrolling on top of the duct roof
                            monsterSpawns.Add(new MazeMonsterSpawn
                            {
                                Type = MonsterType.PatrolDroid,
                                Position = new Vector2f((ductStart + 2) * ts, (floorRow - 2) * ts - 14f),
                                PlatformY = (floorRow - 2) * ts,
                                BonusHealth = bonusHealth,
                                RoomCol = rc,
                                RoomRow = rr
                            });
                        }
                        break;
                    }

                    case 2: // Multi-Tier Reactor Gallery (Staggered Catwalks + Hover Drone)
                    {
                        for (int c = x0 + 3; c <= x0 + 8; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);
                        for (int c = x0 + 10; c <= x1 - 3; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 5, TileType.OneWayPlatform);

                        monsterSpawns.Add(new MazeMonsterSpawn
                        {
                            Type = MonsterType.HoverDrone,
                            Position = new Vector2f((x0 + 9) * ts, (floorRow - 5) * ts),
                            PlatformY = 0,
                            BonusHealth = bonusHealth,
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        if (rng.NextBool(0.65f))
                        {
                            monsterSpawns.Add(new MazeMonsterSpawn
                            {
                                Type = MonsterType.MechaHound,
                                Position = new Vector2f((x0 + 7) * ts, floorRow * ts - 14f),
                                PlatformY = floorRow * ts,
                                BonusHealth = bonusHealth,
                                RoomCol = rc,
                                RoomRow = rr
                            });
                        }
                        pickupSpawns.Add(new MazePickupSpawn
                        {
                            Type = PickupType.RedRuby,
                            Position = new Vector2f((x0 + 12) * ts + 2, (floorRow - 6) * ts + 2),
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        break;
                    }

                    case 3: // Hazard Spike Pit + Overhead Catwalk Bridge
                    {
                        int pitCol = x0 + 7;
                        bool canPlacePit = true;
                        for (int c = pitCol - 1; c <= pitCol + 3; c++)
                            if (IsColumnProtected(rc, rr, c)) { canPlacePit = false; break; }

                        if (canPlacePit && rr < roomRows - 1)
                        {
                            // Put spikes sitting safely on floor (only 2 tiles wide so easily jumpable) + catwalk bridge above!
                            SetT(pitCol, floorRow - 1, TileType.Hazard);
                            SetT(pitCol + 1, floorRow - 1, TileType.Hazard);
                            for (int c = pitCol - 1; c <= pitCol + 2; c++)
                                SetT(c, floorRow - 3, TileType.OneWayPlatform);

                            pickupSpawns.Add(new MazePickupSpawn
                            {
                                Type = PickupType.GoldCartridge,
                                Position = new Vector2f(pitCol * ts + 2, (floorRow - 4) * ts + 2),
                                RoomCol = rc,
                                RoomRow = rr
                            });
                        }
                        monsterSpawns.Add(new MazeMonsterSpawn
                        {
                            Type = MonsterType.HoverDrone,
                            Position = new Vector2f((x0 + 11) * ts, (floorRow - 4) * ts),
                            PlatformY = 0,
                            BonusHealth = bonusHealth,
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        break;
                    }

                    case 4: // Heavy Guard Mech Bunker + Destructible Crate Cover
                    {
                        int crateCol = x0 + 5;
                        if (!IsColumnProtected(rc, rr, crateCol))
                        {
                            SetT(crateCol, floorRow - 1, TileType.Crate);
                            SetT(crateCol, floorRow - 2, TileType.Crate);
                        }
                        for (int c = x0 + 11; c <= x1 - 3; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 4, TileType.OneWayPlatform);

                        monsterSpawns.Add(new MazeMonsterSpawn
                        {
                            Type = MonsterType.HeavyGuard,
                            Position = new Vector2f((x0 + 11) * ts, floorRow * ts - 26f),
                            PlatformY = floorRow * ts,
                            BonusHealth = bonusHealth,
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        pickupSpawns.Add(new MazePickupSpawn
                        {
                            Type = PickupType.MedKit,
                            Position = new Vector2f((x1 - 4) * ts + 2, (floorRow - 5) * ts + 2),
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        break;
                    }

                    default: // Case 5: Armory Supply Vault / Dead-End Loot Chamber (Protected by Crates & Guard!)
                    {
                        int vaultCol = x0 + 7;
                        if (!IsColumnProtected(rc, rr, vaultCol))
                        {
                            SetT(vaultCol, floorRow - 1, TileType.Crate);
                            SetT(vaultCol, floorRow - 2, TileType.Crate);
                        }
                        for (int c = x0 + 4; c <= x1 - 4; c++)
                            if (!IsColumnProtected(rc, rr, c)) SetT(c, floorRow - 3, TileType.OneWayPlatform);

                        // Rewarding powerup badge or MedKit inside dead-end vaults!
                        PickupType vaultLoot = powerupDeck.Count > 0
                            ? powerupDeck.Dequeue()
                            : (rng.NextBool(0.5f) ? PickupType.MedKit : PickupType.GoldCartridge);
                        pickupSpawns.Add(new MazePickupSpawn
                        {
                            Type = vaultLoot,
                            Position = new Vector2f((x0 + 10) * ts + 2, (floorRow - 4) * ts + 2),
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        pickupSpawns.Add(new MazePickupSpawn
                        {
                            Type = PickupType.BlueGem,
                            Position = new Vector2f((x0 + 8) * ts + 2, (floorRow - 4) * ts + 2),
                            RoomCol = rc,
                            RoomRow = rr
                        });
                        if (!isKeyRoom)
                        {
                            monsterSpawns.Add(new MazeMonsterSpawn
                            {
                                Type = rng.NextBool(0.5f) ? MonsterType.HeavyGuard : MonsterType.MechaHound,
                                Position = new Vector2f((x0 + 11) * ts, floorRow * ts - (rng.NextBool(0.5f) ? 26f : 14f)),
                                PlatformY = floorRow * ts,
                                BonusHealth = bonusHealth,
                                RoomCol = rc,
                                RoomRow = rr
                            });
                        }
                        break;
                    }
                }

                // Sprinkle ambient collectibles so every hallway feels alive & rewarding
                if (rng.NextBool(0.75f))
                {
                    int gemCol = x0 + rng.NextInt(4, RoomWidth - 5);
                    if (GetT(gemCol, floorRow - 1) == TileType.Empty)
                    {
                        pickupSpawns.Add(new MazePickupSpawn
                        {
                            Type = rng.NextBool(0.25f) ? PickupType.MedKit : (rng.NextBool(0.5f) ? PickupType.RedRuby : PickupType.BlueGem),
                            Position = new Vector2f(gemCol * ts + 2, (floorRow - 1) * ts + 2),
                            RoomCol = rc,
                            RoomRow = rr
                        });
                    }
                }
            }
        }

        // 11. Place the 3 Color-Coded Keycards cleanly on solid floor pedestals in their target rooms
        Vector2f PlaceKeycard(PickupType keyType, (int C, int R) room)
        {
            int x0 = GetRoomInteriorLeft(room.C);
            int floorRow = GetRoomFloorRow(room.R);
            int keyCol = x0 + RoomWidth / 2;

            // Ensure clear standing tiles around keycard pedestal
            for (int c = keyCol - 1; c <= keyCol + 1; c++)
            {
                if (GetT(c, floorRow - 1) is TileType.Crate or TileType.Hazard or TileType.Solid)
                    SetT(c, floorRow - 1, TileType.Empty);
                if (GetT(c, floorRow - 2) is TileType.Crate or TileType.Hazard or TileType.Solid)
                    SetT(c, floorRow - 2, TileType.Empty);
            }

            var pos = new Vector2f(keyCol * ts + 2, (floorRow - 1) * ts + 2);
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

        // Fix any monster spawn whose Y didn't match its final type height & prune any overlapping/solid-clipped spawns
        for (int i = pickupSpawns.Count - 1; i >= 0; i--)
        {
            var p = pickupSpawns[i];
            if (p.Type is PickupType.KeycardRed or PickupType.KeycardGreen or PickupType.KeycardBlue) continue;
            int pc = (int)MathF.Floor((p.Position.X + PickupItem.Width * 0.5f) / ts);
            int pr = (int)MathF.Floor((p.Position.Y + PickupItem.Height * 0.5f) / ts);
            if (AabbCollisionResolver.IsSolid(GetT(pc, pr)))
            {
                pickupSpawns.RemoveAt(i);
            }
        }

        for (int i = monsterSpawns.Count - 1; i >= 0; i--)
        {
            var ms = monsterSpawns[i];
            float mh = ms.Type == MonsterType.HeavyGuard ? 26f : (ms.Type == MonsterType.HoverDrone || ms.Type == MonsterType.CeilingTurret ? 12f : 14f);
            float mw = ms.Type == MonsterType.MechaHound ? 24f : (ms.Type == MonsterType.HeavyGuard ? 16f : 14f);
            if (ms.PlatformY > 0)
            {
                ms.Position = new Vector2f(ms.Position.X, ms.PlatformY - mh);
                monsterSpawns[i] = ms;
            }

            // Ensure monster never spawns embedded in a solid/crate/door tile
            int minC = (int)MathF.Floor((ms.Position.X + 1f) / ts);
            int maxC = (int)MathF.Floor((ms.Position.X + mw - 1f) / ts);
            int minR = (int)MathF.Floor((ms.Position.Y + 1f) / ts);
            int maxR = (int)MathF.Floor((ms.Position.Y + mh - 1f) / ts);
            bool clippedSolid = false;
            for (int c = minC; c <= maxC && !clippedSolid; c++)
            {
                for (int r = minR; r <= maxR; r++)
                {
                    if (AabbCollisionResolver.IsSolid(GetT(c, r))) { clippedSolid = true; break; }
                }
            }

            // Ensure monster never spawns overlapping a pickup
            bool overlapsPickup = false;
            for (int p = 0; p < pickupSpawns.Count && !clippedSolid; p++)
            {
                if (MathF.Abs(ms.Position.X - pickupSpawns[p].Position.X) < 28f &&
                    MathF.Abs(ms.Position.Y - pickupSpawns[p].Position.Y) < 20f)
                {
                    overlapsPickup = true;
                    break;
                }
            }

            if (clippedSolid || overlapsPickup)
            {
                monsterSpawns.RemoveAt(i);
            }
        }

        // 12. Compute Spawn Position & Boss Chamber descriptor
        int spawnCol = GetRoomInteriorLeft(spawnRc) + 3;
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
            shootableCrateDoorCount);
    }

    public static int GetRoomInteriorLeft(int rc) => 1 + rc * RoomWidth;
    public static int GetRoomInteriorRight(int rc) => 1 + (rc + 1) * RoomWidth - 2;
    public static int GetRightWallCol(int rc) => 1 + (rc + 1) * RoomWidth - 1;
    public static int GetRoomInteriorTop(int rr) => 1 + rr * RoomHeight;
    public static int GetRoomFloorRow(int rr) => 1 + (rr + 1) * RoomHeight - 1;

    /// <summary>
    /// Tile-level progression BFS verifier: proves that starting from Spawn with zero keycards,
    /// the player can physically reach Red Key -> Green Key -> Blue Key -> Boss Hangar interior
    /// (shooting crates and climbing ladders, never passing through a locked door without its keycard).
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
                TileType.Crate => true, // Shootable!
                TileType.Hazard => true, // Jumpable 2-tile pit with catwalk above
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
