using System;
using System.Collections.Generic;
using JumpRunShoot.Engine.Audio;
using JumpRunShoot.Engine.Entities;
using JumpRunShoot.Engine.Input;
using JumpRunShoot.Engine.Physics;
using JumpRunShoot.Engine.Themes;
using JumpRunShoot.Engine.World;

namespace JumpRunShoot.Engine.Core;

public sealed partial class GameEngine
{
    public FrameBuffer FrameBuffer { get; } = new();
    public InputManager Input { get; } = new();
    public WorldGenerator Generator { get; private set; }
    public TileGrid Grid { get; private set; }
    public Camera2D Camera { get; } = new(viewportWidth: 320, viewportHeight: 184);
    public PlayerEntity Player { get; private set; }
    public IGameTheme CurrentTheme { get; set; }
    public int CurrentThemeIndex { get; private set; } = 0;
    public bool IsFlightCheatActive { get; set; } = false;
    public bool IsDemoMode { get; set; } = false;
    public JumpRunShoot.Engine.AI.AutoPilotController AutoPilot { get; } = new();
    public float DemoGameOverTimer { get; set; } = 0f;

    public MazeStageState? ActiveMaze { get; private set; }
    public bool IsMazeModeActive => ActiveMaze != null;
    public bool IsMinimapOpen { get; private set; }
    public float MinimapPulseTimer { get; private set; }
    public bool ForceHorizontalEndlessMode { get; private set; }
    public float StageClearTransitionTimer { get; private set; }
    public float DeathSequenceTimer { get; private set; }
    public float ShockwaveTimer { get; private set; }
    public const float ShockwaveDuration = 0.45f;
    public Vector2f ShockwaveOrigin { get; private set; }
    private float _lockedDoorNotifyCooldown;
    private readonly HashSet<int> _activeMazeMonsterIndices = new();
    private readonly HashSet<int> _activeMazePickupIndices = new();
    private readonly Dictionary<(int Col, int Row), PickupType> _crateContents = new();

    public bool TryGetCrateLoot(int col, int row, out PickupType lootType) =>
        _crateContents.TryGetValue((col, row), out lootType);

    public void SetCrateLoot(int col, int row, PickupType lootType) =>
        _crateContents[(col, row)] = lootType;

    public readonly record struct StageCheckpoint(int Stage, int Score);
    private readonly Dictionary<int, StageCheckpoint> _stageCheckpoints = new();
    public int StageCheckpointVersion { get; private set; }

    public StageCheckpoint GetThemeCheckpoint(int themeIndex) =>
        _stageCheckpoints.TryGetValue(themeIndex, out var cp) ? cp : new StageCheckpoint(1, 0);

    public void LoadThemeCheckpoint(int themeIndex, int stage, int score)
    {
        if (themeIndex < 0 || themeIndex >= ThemeRegistry.AllThemes.Length) return;
        if (!ThemeRegistry.AllThemes[themeIndex].HasStageCheckpoints) return;
        _stageCheckpoints[themeIndex] = new StageCheckpoint(Math.Max(1, stage), Math.Max(0, score));
    }

    public void ApplySavedCheckpointForCurrentTheme()
    {
        if (!CurrentTheme.HasStageCheckpoints || IsDemoMode || ForceHorizontalEndlessMode) return;
        var cp = GetThemeCheckpoint(CurrentThemeIndex);
        IsGameOver = false;
        IsPaused = false;
        IsMinimapOpen = false;
        if (CurrentTheme.IsArcadeShmup)
        {
            EnterSpaceShmupStage(cp.Stage, preservePlayerProgress: false, checkpointScore: cp.Score);
        }
        else
        {
            EnterMazeStage(cp.Stage, preservePlayerProgress: false, checkpointScore: cp.Score);
        }
    }

    public void ResetCurrentThemeProgress()
    {
        _stageCheckpoints.Remove(CurrentThemeIndex);
        StageCheckpointVersion++;
        IsMinimapOpen = false;
        IsPaused = false;
        IsGameOver = false;
        DeathMessage = string.Empty;
        Restart(CurrentSeed);
        if (IsMazeModeActive || IsSpaceShmupActive)
        {
            ShowNotification("PROGRESS RESET: STAGE 1", 2.4f, EgaColorIndex.BrightCyan);
        }
    }

    private void SaveCurrentThemeStageCheckpoint(int stage, int score)
    {
        if (!CurrentTheme.HasStageCheckpoints || IsDemoMode || ForceHorizontalEndlessMode) return;
        var next = new StageCheckpoint(Math.Max(1, stage), Math.Max(0, score));
        if (!_stageCheckpoints.TryGetValue(CurrentThemeIndex, out var existing) || existing != next)
        {
            _stageCheckpoints[CurrentThemeIndex] = next;
            StageCheckpointVersion++;
        }
    }

    /// <summary>
    /// Switches the engine into classic endless horizontal WorldGenerator chunk streaming mode
    /// (used by DEMO AutoPilot mode and horizontal streaming unit tests).
    /// </summary>
    public void SetHorizontalEndlessMode()
    {
        ForceHorizontalEndlessMode = true;
        if (IsMazeModeActive || IsSpaceShmupActive)
        {
            ClearSpaceShmupState();
            ExitMazeModeToHorizontal(preservePlayerProgress: false);
        }
    }

    public void StartDemoMode()
    {
        IsDemoMode = true;
        DemoGameOverTimer = 0f;
        if (IsMazeModeActive || IsSpaceShmupActive)
        {
            ClearSpaceShmupState();
            ExitMazeModeToHorizontal(preservePlayerProgress: false);
        }
        AutoPilot.StartDemoMode();
    }

    public void StopDemoMode()
    {
        IsDemoMode = false;
        DemoGameOverTimer = 0f;
        AutoPilot.StopDemoMode();
        Restart(CurrentSeed);
    }

    public static string ResolveDemoTargetSeed(string? inputCommand, string? currentEngineSeed, string? lastSavedSeed)
    {
        string trimmed = (inputCommand ?? string.Empty).Trim();
        if (trimmed.StartsWith("DEMO ", StringComparison.OrdinalIgnoreCase))
        {
            string custom = trimmed.Substring(5).Trim();
            if (!string.IsNullOrWhiteSpace(custom)) return custom;
        }

        if (!string.IsNullOrWhiteSpace(currentEngineSeed) && !string.Equals(currentEngineSeed.Trim(), "DEMO", StringComparison.OrdinalIgnoreCase))
        {
            return currentEngineSeed.Trim();
        }

        if (!string.IsNullOrWhiteSpace(lastSavedSeed) && !string.Equals(lastSavedSeed.Trim(), "DEMO", StringComparison.OrdinalIgnoreCase))
        {
            return lastSavedSeed.Trim();
        }

        return DefaultSeed;
    }

    public void SetTheme(int themeIndex)
    {
        if (themeIndex < 0 || themeIndex >= ThemeRegistry.AllThemes.Length) return;
        int prevThemeIndex = CurrentThemeIndex;
        CurrentThemeIndex = themeIndex;
        CurrentTheme = ThemeRegistry.AllThemes[CurrentThemeIndex];
        IsMinimapOpen = false;
        if (CurrentTheme.ZeroGravity)
        {
            Player.IsFlying = true;
            Player.IsCompactFlight = true;
            Player.IsCrouching = false;
            Player.CrouchTimer = 0.0f;
            Player.HasHighJumpBoots = false;
            for (int i = 0; i < Pickups.Length; i++)
            {
                if (Pickups[i].IsActive && Pickups[i].Type == PickupType.HighJumpBoots)
                {
                    Pickups[i].Type = PickupType.ItemMagnet;
                }
            }
        }
        else
        {
            IsFlightCheatActive = false;
            Player.IsFlying = false;
            Player.IsCompactFlight = false;
            Player.Velocity.Y = 0;
            Player.HasItemMagnet = false;
            for (int i = 0; i < Pickups.Length; i++)
            {
                if (Pickups[i].IsActive && Pickups[i].Type == PickupType.ItemMagnet)
                {
                    Pickups[i].Type = PickupType.HighJumpBoots;
                }
            }
        }
        SyncThemeMetamorphosis(triggerTransitionAnimation: false);
        SyncBossToCurrentTheme();

        bool wantsMaze = CurrentTheme.UsesMazeStages && !IsDemoMode && !ForceHorizontalEndlessMode;
        bool wantsSpaceShmup = CurrentTheme.IsArcadeShmup && !IsDemoMode && !ForceHorizontalEndlessMode;
        if (wantsSpaceShmup)
        {
            if (!IsSpaceShmupActive || prevThemeIndex != themeIndex)
            {
                var cp = GetThemeCheckpoint(themeIndex);
                IsPaused = false;
                IsGameOver = false;
                EnterSpaceShmupStage(cp.Stage, preservePlayerProgress: false, checkpointScore: cp.Score);
            }
        }
        else if (wantsMaze)
        {
            ClearSpaceShmupState();
            if (!IsMazeModeActive || prevThemeIndex != themeIndex)
            {
                var cp = GetThemeCheckpoint(themeIndex);
                IsPaused = false;
                IsGameOver = false;
                EnterMazeStage(cp.Stage, preservePlayerProgress: false, checkpointScore: cp.Score);
            }
        }
        else if (IsMazeModeActive || IsSpaceShmupActive)
        {
            ClearSpaceShmupState();
            ExitMazeModeToHorizontal(preservePlayerProgress: false);
        }

        ShowNotification($"THEME: {CurrentTheme.Name.ToUpperInvariant()}", 2.0f, EgaColorIndex.BrightCyan);
    }

    private void SyncThemeMetamorphosis(bool triggerTransitionAnimation)
    {
        if (!CurrentTheme.FullHealthFlightMetamorphosis)
        {
            Player.IsButterflyForm = false;
            Player.IsLowProfile = CurrentTheme.LowProfileGroundPlayer;
            Player.MetamorphosisTimer = 0.0f;
            return;
        }

        bool shouldBeButterfly = Player.Health >= PlayerEntity.ButterflyMinHealth;
        Player.IsLowProfile = CurrentTheme.LowProfileGroundPlayer && !shouldBeButterfly;

        if (shouldBeButterfly != Player.IsButterflyForm)
        {
            Player.IsButterflyForm = shouldBeButterfly;
            Player.IsFlying = shouldBeButterfly || (CheatsEnabled && IsFlightCheatActive);

            if (shouldBeButterfly)
            {
                Player.IsCrouching = false;
                Player.IsClimbing = false;
                Player.IsClimbingDown = false;
                Player.CrouchTimer = 0.0f;
                Player.CrouchWalkAnimTimer = 0.0f;
                if (triggerTransitionAnimation)
                {
                    // Align compact Butterfly hitbox (Y+5..Y+16) with previous Caterpillar body (Y+14..Y+24)
                    // so morphing inside a 1-cell tunnel never clips into the ceiling!
                    Player.Position.Y += 8.0f;
                    Player.MetamorphosisTimer = PlayerEntity.MetamorphosisDuration;
                    Player.MetamorphosisToButterfly = true;
                    Player.Velocity.Y = -65.0f;
                    ShowNotification("METAMORPHOSIS! BUTTERFLY FLIGHT!", 2.5f, EgaColorIndex.BrightGreen);
                    TriggerAudio(AudioEvent.DoorUnlock);
                }
            }
            else
            {
                Player.IsSqueezingInTunnel = false;
                if (!Player.IsFlying)
                {
                    Player.Velocity.Y = 0.0f;
                }
                if (triggerTransitionAnimation)
                {
                    // Align Caterpillar feet (Y+24) with previous compact Butterfly bottom (Y+16)
                    // so morphing inside a 1-cell tunnel never embeds into the floor below!
                    Player.Position.Y = MathF.Max(-PlayerEntity.LowProfileBoxOffsetY, Player.Position.Y - 8.0f);
                    Player.MetamorphosisTimer = PlayerEntity.MetamorphosisDuration;
                    Player.MetamorphosisToButterfly = false;
                    ShowNotification("WINGS FOLDED! CATERPILLAR MODE", 2.2f, EgaColorIndex.Yellow);
                }
            }
        }
        else
        {
            Player.IsFlying = shouldBeButterfly || (CheatsEnabled && IsFlightCheatActive);
        }
    }

    public void CycleTheme()
    {
        SetTheme((CurrentThemeIndex + 1) % ThemeRegistry.AllThemes.Length);
    }

    // Pre-allocated combat pools (Zero heap allocation during gameplay)
    public readonly Projectile[] Projectiles = new Projectile[128];
    public readonly MonsterEntity[] Monsters = new MonsterEntity[64];
    public readonly PickupItem[] Pickups = new PickupItem[160];
    public readonly DeathEffect[] DeathEffects = new DeathEffect[32];
    public BossEntity ActiveBoss { get; } = new();
    public int CurrentStage { get; private set; } = 1;
    private readonly HashSet<int> _populatedChunks = new();

    public float GetBossTriggerX(int stage) =>
        WorldGenerator.GetBossArenaStartChunk(stage) * TileChunk.ChunkWidth * PhysicsConstants.TileSize + 88.0f;

    private void SyncBossToCurrentTheme()
    {
        if (!ActiveBoss.IsActive) return;
        if (!CurrentTheme.HasBossEncounters)
        {
            ActiveBoss.Reset();
            return;
        }
        var spr = CurrentTheme.Assets.BossSprites![0];
        ActiveBoss.AdaptToTheme(
            spr.Width,
            spr.Height,
            CurrentTheme.ZeroGravity,
            CurrentTheme.Assets.BossMuzzleOffsetX,
            CurrentTheme.Assets.BossMuzzleOffsetY);
    }

    public const string DefaultSeed = "FOO";
    public string CurrentSeed { get; private set; } = DefaultSeed;
    public bool IsPaused { get; set; } = false;
    public void ResumeFromPause() => IsPaused = false;
    public bool IsGameOver { get; private set; } = false;
    public bool CheatsEnabled { get; set; } = false;
    public bool IsCheatPopupOpen { get; set; } = false;

    public void ActivateCheats(bool showPopup = true)
    {
        CheatsEnabled = true;
        IsCheatPopupOpen = showPopup;
        ShowNotification("CHEAT MODE ENABLED! [G] [F] [N] [U] [H] [K]", 3.5f, EgaColorIndex.Yellow);
    }
    public string PlayerName { get; set; } = "Unknown";
    public string DeathMessage { get; private set; } = string.Empty;
    public int Fps { get; set; } = 60;
    public bool IsSoundEnabled { get; set; } = true;
    public int PendingAudioFlags;

    public float MaxDistanceX { get; private set; }
    public int MaxTileColumnReached { get; private set; }

    public void TriggerAudio(AudioEvent evt)
    {
        if (!IsSoundEnabled) return;
        PendingAudioFlags |= (int)evt;
    }

    public int ConsumeAudioFlags()
    {
        int flags = PendingAudioFlags;
        PendingAudioFlags = 0;
        return flags;
    }

    private void EnterGameOver(string message)
    {
        if (IsGameOver) return;
        IsGameOver = true;
        IsMinimapOpen = false;
        DeathMessage = message;
        ActiveNotification.Timer = 0f;
        if (!IsDemoMode && CurrentTheme.Assets.PlayerDie is { Length: > 0 })
        {
            Player.IsDying = true;
            Player.DeathAnimTimer = 0f;
            DeathSequenceTimer = PlayerEntity.DeathAnimDuration;
        }
        else
        {
            DeathSequenceTimer = 0f;
        }
        TriggerAudio(AudioEvent.PlayerDie);
    }

    public struct GameNotification
    {
        public string Text;
        public float Timer;
        public EgaColorIndex Color;
    }

    public GameNotification ActiveNotification;

    public void ShowNotification(string text, float duration = 2.0f, EgaColorIndex color = EgaColorIndex.Yellow)
    {
        ActiveNotification = new GameNotification
        {
            Text = text,
            Timer = duration,
            Color = color
        };
    }

    public Vector2f FindRandomSpawnPosition(string seed)
    {
        // Search first 1-2 screens (cols 2..36) across elevation tiers (rows 4..28)
        var candidates = new List<(int Col, int Row)>();
        for (int c = 2; c <= 36; c++)
        {
            for (int r = 4; r <= 28; r++)
            {
                TileType floor = Grid.GetTile(c, r);
                if (floor == TileType.Solid || floor == TileType.OneWayPlatform || floor == TileType.Crate)
                {
                    // Check clearance above floor: 2 empty tiles, not hazard
                    if (Grid.GetTile(c, r - 1) == TileType.Empty &&
                        Grid.GetTile(c, r - 2) == TileType.Empty &&
                        Grid.GetTile(c, r) != TileType.Hazard &&
                        Grid.GetTile(c, r - 1) != TileType.Hazard)
                    {
                        candidates.Add((c, r));
                    }
                }
            }
        }

        if (candidates.Count > 0)
        {
            var rng = new DeterministicRandom(seed + "_PLAYER_SPAWN");
            var chosen = candidates[rng.NextInt(0, candidates.Count)];
            return new Vector2f(chosen.Col * PhysicsConstants.TileSize + 2, chosen.Row * PhysicsConstants.TileSize - 24);
        }

        return new Vector2f(32, 416);
    }

    public GameEngine(string seed = DefaultSeed)
    {
        for (int i = 0; i < Monsters.Length; i++)
        {
            Monsters[i] = new MonsterEntity();
        }

        CurrentSeed = string.IsNullOrWhiteSpace(seed) ? DefaultSeed : seed.Trim();
        Generator = new WorldGenerator(CurrentSeed);
        Grid = new TileGrid(Generator);
        Vector2f spawnPos = FindRandomSpawnPosition(CurrentSeed);
        Player = new PlayerEntity(spawnPos);
        Camera.SnapTo(Player.Position);
        CurrentTheme = new DefaultTheme();
        if (CurrentTheme.ZeroGravity)
        {
            Player.IsFlying = true;
            Player.IsCompactFlight = true;
        }
        CurrentStage = 1;
        ActiveBoss.Reset();
        if (CurrentTheme.UsesMazeStages && !IsDemoMode && !ForceHorizontalEndlessMode)
        {
            EnterMazeStage(1, preservePlayerProgress: false);
        }
        else
        {
            MaxDistanceX = Player.Position.X;
            MaxTileColumnReached = (int)MathF.Floor(Player.Position.X / PhysicsConstants.TileSize);
            PopulateInitialArea();
        }
    }

    public void Restart(string? newSeed = null)
    {
        if (!string.IsNullOrWhiteSpace(newSeed))
        {
            CurrentSeed = newSeed.Trim();
        }

        Generator.SetSeed(CurrentSeed);
        Grid.ClearFiniteGrid();
        ActiveMaze = null;
        _populatedChunks.Clear();
        _activeMazeMonsterIndices.Clear();
        _activeMazePickupIndices.Clear();
        _crateContents.Clear();
        StageClearTransitionTimer = 0f;
        DeathSequenceTimer = 0f;
        ShockwaveTimer = 0f;
        _lockedDoorNotifyCooldown = 0f;

        for (int i = 0; i < Projectiles.Length; i++) Projectiles[i].IsActive = false;
        for (int i = 0; i < Monsters.Length; i++) Monsters[i].IsActive = false;
        for (int i = 0; i < Pickups.Length; i++) Pickups[i].IsActive = false;
        for (int i = 0; i < DeathEffects.Length; i++) DeathEffects[i].IsActive = false;

        CurrentStage = 1;
        ActiveBoss.Reset();
        IsPaused = false;
        IsMinimapOpen = false;
        IsGameOver = false;
        DeathMessage = string.Empty;
        PendingAudioFlags = 0;

        if (CurrentTheme.IsArcadeShmup && !IsDemoMode && !ForceHorizontalEndlessMode)
        {
            var cp = GetThemeCheckpoint(CurrentThemeIndex);
            EnterSpaceShmupStage(cp.Stage, preservePlayerProgress: false, checkpointScore: cp.Score);
            return;
        }

        if (CurrentTheme.UsesMazeStages && !IsDemoMode && !ForceHorizontalEndlessMode)
        {
            var cp = GetThemeCheckpoint(CurrentThemeIndex);
            EnterMazeStage(cp.Stage, preservePlayerProgress: false, checkpointScore: cp.Score);
            return;
        }

        ClearSpaceShmupState();

        Vector2f spawnPos = FindRandomSpawnPosition(CurrentSeed);
        Player.Reset(spawnPos);
        Player.IsFlying = CurrentTheme.ZeroGravity || (CheatsEnabled && IsFlightCheatActive);
        Player.IsCompactFlight = CurrentTheme.ZeroGravity;
        SyncThemeMetamorphosis(triggerTransitionAnimation: false);
        if (!Player.IsFlying)
        {
            Player.Velocity.Y = 0;
        }
        Camera.SnapTo(Player.Position);
        MaxDistanceX = Player.Position.X;
        MaxTileColumnReached = (int)MathF.Floor(Player.Position.X / PhysicsConstants.TileSize);

        PopulateInitialArea();
    }

    /// <summary>
    /// Generates and loads a bounded multi-floor Tech-Fortress Maze Stage (Stage 1, 2, 3...)
    /// with 3-color Keycards, stacked shootable crate doors, and a 2x3 Boss Hangar.
    /// Automatically records the stage-start checkpoint (Stage + Score) for the current theme.
    /// </summary>
    public void EnterMazeStage(int stageNumber, bool preservePlayerProgress, int? checkpointScore = null)
    {
        int stage = Math.Max(1, stageNumber);
        CurrentStage = stage;
        IsMinimapOpen = false;
        ActiveMaze = MazeFortressGenerator.Generate(CurrentSeed, stage, isZeroGravity: CurrentTheme.ZeroGravity);
        Grid.LoadFiniteGrid(ActiveMaze.WidthTiles, ActiveMaze.HeightTiles, ActiveMaze.Tiles);

        _populatedChunks.Clear();
        _activeMazeMonsterIndices.Clear();
        _activeMazePickupIndices.Clear();
        _crateContents.Clear();
        foreach (var kv in ActiveMaze.CrateLoot)
        {
            _crateContents[kv.Key] = kv.Value;
        }
        StageClearTransitionTimer = 0f;
        DeathSequenceTimer = 0f;
        ShockwaveTimer = 0f;
        _lockedDoorNotifyCooldown = 0f;

        for (int i = 0; i < Projectiles.Length; i++) Projectiles[i].IsActive = false;
        for (int i = 0; i < Monsters.Length; i++) Monsters[i].IsActive = false;
        for (int i = 0; i < Pickups.Length; i++) Pickups[i].IsActive = false;
        for (int i = 0; i < DeathEffects.Length; i++) DeathEffects[i].IsActive = false;

        if (preservePlayerProgress)
        {
            Player.Position = ActiveMaze.SpawnPosition;
            Player.Velocity = Vector2f.Zero;
            Player.IsGrounded = false;
            Player.IsClimbing = false;
            Player.IsClimbingDown = false;
            Player.IsCrouching = false;
            Player.ClearKeycards();
            Player.Health = Math.Min(PlayerEntity.MaxHealth, Math.Max(1, Player.Health + 2));
        }
        else
        {
            Player.Reset(ActiveMaze.SpawnPosition);
        }

        if (checkpointScore.HasValue)
        {
            Player.Score = Math.Max(0, checkpointScore.Value);
        }

        SaveCurrentThemeStageCheckpoint(stage, Player.Score);

        Player.IsFlying = CurrentTheme.ZeroGravity || (CheatsEnabled && IsFlightCheatActive);
        Player.IsCompactFlight = CurrentTheme.ZeroGravity;
        SyncThemeMetamorphosis(triggerTransitionAnimation: false);
        if (!Player.IsFlying) Player.Velocity.Y = 0f;

        ActiveBoss.Reset();
        Camera.SnapTo(Player.Position);
        MaxDistanceX = Player.Position.X;
        MaxTileColumnReached = (int)MathF.Floor(Player.Position.X / PhysicsConstants.TileSize);

        StreamMazeRoomNeighborhood();
        ShowNotification($"STAGE {stage}: FIND 3 KEYCARDS & BOSS!", 3.2f, EgaColorIndex.Yellow);
    }

    private void ExitMazeModeToHorizontal(bool preservePlayerProgress)
    {
        ActiveMaze = null;
        IsMinimapOpen = false;
        Grid.ClearFiniteGrid();
        _populatedChunks.Clear();
        _activeMazeMonsterIndices.Clear();
        _activeMazePickupIndices.Clear();
        StageClearTransitionTimer = 0f;
        ActiveBoss.Reset();
        if (!preservePlayerProgress)
        {
            CurrentStage = 1;
            IsPaused = false;
            IsGameOver = false;
        }

        for (int i = 0; i < Projectiles.Length; i++) Projectiles[i].IsActive = false;
        for (int i = 0; i < Monsters.Length; i++) Monsters[i].IsActive = false;
        for (int i = 0; i < Pickups.Length; i++) Pickups[i].IsActive = false;
        for (int i = 0; i < DeathEffects.Length; i++) DeathEffects[i].IsActive = false;

        Vector2f spawnPos = FindRandomSpawnPosition(CurrentSeed);
        if (preservePlayerProgress)
        {
            Player.Position = spawnPos;
            Player.Velocity = Vector2f.Zero;
            Player.IsClimbing = false;
            Player.IsClimbingDown = false;
            Player.IsCrouching = false;
            Player.ClearKeycards();
        }
        else
        {
            Player.Reset(spawnPos);
        }
        Player.IsFlying = CurrentTheme.ZeroGravity || (CheatsEnabled && IsFlightCheatActive);
        Player.IsCompactFlight = CurrentTheme.ZeroGravity;
        SyncThemeMetamorphosis(triggerTransitionAnimation: false);
        Camera.SnapTo(Player.Position);
        MaxDistanceX = Player.Position.X;
        MaxTileColumnReached = (int)MathF.Floor(Player.Position.X / PhysicsConstants.TileSize);
        PopulateInitialArea();
    }

    public void StreamMazeRoomNeighborhood()
    {
        if (ActiveMaze == null) return;

        int ts = PhysicsConstants.TileSize;
        int playerRc = Math.Clamp((int)MathF.Floor((Player.Position.X / ts - 1) / MazeFortressGenerator.RoomWidth), 0, ActiveMaze.RoomCols - 1);
        int playerRr = Math.Clamp((int)MathF.Floor((Player.Position.Y / ts - 1) / MazeFortressGenerator.RoomHeight), 0, ActiveMaze.RoomRows - 1);
        const int activeRoomRadiusX = 1;
        const int activeRoomRadiusY = 2;

        // 1. Despawn distant maze monsters outside 3x5 room window (preserving Defeated state)
        for (int i = 0; i < Monsters.Length; i++)
        {
            if (!Monsters[i].IsActive || Monsters[i].MazeSpawnIndex < 0) continue;
            int idx = Monsters[i].MazeSpawnIndex;
            var sp = ActiveMaze.MonsterSpawns[idx];
            if (Math.Abs(sp.RoomCol - playerRc) > activeRoomRadiusX || Math.Abs(sp.RoomRow - playerRr) > activeRoomRadiusY)
            {
                Monsters[i].IsActive = false;
                _activeMazeMonsterIndices.Remove(idx);
            }
        }

        // 2. Despawn distant maze pickups outside 3x5 room window (preserving Collected state)
        for (int i = 0; i < Pickups.Length; i++)
        {
            if (!Pickups[i].IsActive || Pickups[i].MazeSpawnIndex < 0) continue;
            int idx = Pickups[i].MazeSpawnIndex;
            var sp = ActiveMaze.PickupSpawns[idx];
            if (Math.Abs(sp.RoomCol - playerRc) > activeRoomRadiusX || Math.Abs(sp.RoomRow - playerRr) > activeRoomRadiusY)
            {
                Pickups[i].IsActive = false;
                _activeMazePickupIndices.Remove(idx);
            }
        }

        // 3. Materialize undefeated monsters inside the active 3x5 room neighborhood
        for (int idx = 0; idx < ActiveMaze.MonsterSpawns.Count; idx++)
        {
            var sp = ActiveMaze.MonsterSpawns[idx];
            if (sp.Defeated || _activeMazeMonsterIndices.Contains(idx)) continue;
            if (Math.Abs(sp.RoomCol - playerRc) > activeRoomRadiusX || Math.Abs(sp.RoomRow - playerRr) > activeRoomRadiusY) continue;

            int freeSlot = -1;
            for (int m = 0; m < Monsters.Length; m++)
            {
                if (!Monsters[m].IsActive) { freeSlot = m; break; }
            }
            if (freeSlot < 0) break;

            Monsters[freeSlot].Spawn(freeSlot, sp.Type, sp.Position, sp.PlatformY, mazeSpawnIndex: idx);
            if (sp.BonusHealth > 0)
            {
                Monsters[freeSlot].Health += sp.BonusHealth;
                Monsters[freeSlot].MaxHealth += sp.BonusHealth;
                Monsters[freeSlot].ScoreReward = MonsterEntity.CalculateScoreReward(Monsters[freeSlot].MaxHealth);
            }
            _activeMazeMonsterIndices.Add(idx);
        }

        // 4. Materialize uncollected pickups inside active neighborhood (Keycards ALWAYS prioritized first!)
        for (int pass = 0; pass < 2; pass++)
        {
            bool keycardsOnly = pass == 0;
            for (int idx = 0; idx < ActiveMaze.PickupSpawns.Count; idx++)
            {
                var sp = ActiveMaze.PickupSpawns[idx];
                bool isKey = sp.Type is PickupType.KeycardRed or PickupType.KeycardGreen or PickupType.KeycardBlue;
                if (isKey != keycardsOnly) continue;
                if (sp.Collected || _activeMazePickupIndices.Contains(idx)) continue;
                if (Math.Abs(sp.RoomCol - playerRc) > activeRoomRadiusX || Math.Abs(sp.RoomRow - playerRr) > activeRoomRadiusY) continue;

                int freeSlot = -1;
                for (int p = 0; p < Pickups.Length; p++)
                {
                    if (!Pickups[p].IsActive) { freeSlot = p; break; }
                }
                if (freeSlot < 0) break;

                Pickups[freeSlot].Spawn(sp.Type, sp.Position, mazeSpawnIndex: idx);
                _activeMazePickupIndices.Add(idx);
            }
        }
    }

    private void TryUnlockNearbySecurityDoors()
    {
        if (!IsMazeModeActive) return;

        int ts = PhysicsConstants.TileSize;
        var box = Player.BoundingBox;
        int minCol = (int)MathF.Floor((box.X - 6f) / ts);
        int maxCol = (int)MathF.Floor((box.X + box.Width + 6f) / ts);
        int minRow = (int)MathF.Floor((box.Y + 1f) / ts);
        int maxRow = (int)MathF.Floor((box.Y + box.Height - 1f) / ts);

        for (int c = minCol; c <= maxCol; c++)
        {
            for (int r = minRow; r <= maxRow; r++)
            {
                TileType t = Grid.GetTile(c, r);
                if (!AabbCollisionResolver.IsLockedDoor(t)) continue;

                if (Player.HasKeycardForDoor(t))
                {
                    // Open entire vertical door stack in this column
                    int rUp = r;
                    while (rUp >= 0 && Grid.GetTile(c, rUp) == t)
                    {
                        Grid.SetTile(c, rUp, TileType.Empty);
                        SpawnCrateBreakEffect(c, rUp);
                        rUp--;
                    }
                    int rDown = r + 1;
                    while (rDown < Grid.HeightTiles && Grid.GetTile(c, rDown) == t)
                    {
                        Grid.SetTile(c, rDown, TileType.Empty);
                        SpawnCrateBreakEffect(c, rDown);
                        rDown++;
                    }

                    TriggerAudio(AudioEvent.DoorUnlock);
                    var (doorName, doorColor) = t switch
                    {
                        TileType.DoorRed => ("RED", EgaColorIndex.BrightRed),
                        TileType.DoorGreen => ("GREEN", EgaColorIndex.BrightGreen),
                        _ => ("BLUE", EgaColorIndex.BrightCyan)
                    };
                    ShowNotification($"{doorName} SECURITY DOOR UNLOCKED!", 2.2f, doorColor);
                }
                else if (_lockedDoorNotifyCooldown <= 0f)
                {
                    _lockedDoorNotifyCooldown = 1.6f;
                    var (doorName, doorColor) = t switch
                    {
                        TileType.DoorRed => ("RED", EgaColorIndex.BrightRed),
                        TileType.DoorGreen => ("GREEN", EgaColorIndex.BrightGreen),
                        _ => ("BLUE", EgaColorIndex.BrightCyan)
                    };
                    ShowNotification($"LOCKED! NEEDS {doorName} KEYCARD", 2.0f, doorColor);
                }
            }
        }
    }

    private void PopulateInitialArea()
    {
        int currentChunk = (int)MathF.Floor(Player.Position.X / (TileChunk.ChunkWidth * PhysicsConstants.TileSize));
        StreamChunkNeighborhood(currentChunk);
    }

    public void StreamChunkNeighborhood(int currentChunk)
    {
        int minActiveChunk = Math.Max(0, currentChunk - 2);
        int maxActiveChunk = currentChunk + 3;
        int ts = PhysicsConstants.TileSize;
        float minActiveX = (minActiveChunk - 1) * TileChunk.ChunkWidth * ts;
        float maxActiveX = (maxActiveChunk + 2) * TileChunk.ChunkWidth * ts;

        // 1. Recycle distant monsters outside the active streaming window
        for (int i = 0; i < Monsters.Length; i++)
        {
            if (Monsters[i].IsActive && (Monsters[i].Position.X < minActiveX || Monsters[i].Position.X > maxActiveX))
            {
                Monsters[i].IsActive = false;
            }
        }

        // 2. Recycle distant pickups outside the active streaming window
        for (int i = 0; i < Pickups.Length; i++)
        {
            if (Pickups[i].IsActive && (Pickups[i].Position.X < minActiveX || Pickups[i].Position.X > maxActiveX))
            {
                Pickups[i].IsActive = false;
            }
        }

        // 3. Recycle distant projectiles outside the active streaming window
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (Projectiles[i].IsActive && (Projectiles[i].Position.X < minActiveX || Projectiles[i].Position.X > maxActiveX))
            {
                Projectiles[i].IsActive = false;
            }
        }

        // 4. Evict distant chunk indices from population tracker so chunks can re-stream if visited again
        _populatedChunks.RemoveWhere(c => c < minActiveChunk || c > maxActiveChunk);

        // 5. Evict distant procedural tile chunks from TileGrid (bidirectional memory capping)
        Grid.CullDistantChunks(currentChunk, 6);

        // 6. Ensure all chunks in the active neighborhood are populated
        for (int c = minActiveChunk; c <= maxActiveChunk; c++)
        {
            PopulateChunkEntities(c);
        }
    }

    public void PopulateChunkEntities(int chunkIndex)
    {
        if (IsMazeModeActive) return;
        if (!_populatedChunks.Add(chunkIndex)) return;

        // Keep Boss Arena chunks completely clear of regular monsters and clutter for clean 1-on-1 stage boss fights
        if (CurrentTheme.HasBossEncounters && WorldGenerator.IsBossArenaChunk(chunkIndex))
        {
            return;
        }

        var chunk = Grid.GetOrCreateChunk(chunkIndex);
        var rng = new DeterministicRandom(Generator.Seed + "_ENTITIES_" + chunkIndex);
        int ts = PhysicsConstants.TileSize;
        float chunkWorldX = chunkIndex * TileChunk.ChunkWidth * ts;

        // Scan chunk platforms to find valid standing surfaces and measure contiguous width
        var platformSpots = new List<(int LocalCol, int PlatformRow, int Width)>();
        var ceilingSpots = new List<(int LocalCol, int CeilingRow)>();

        static bool HasValidStandClearance(TileChunk tileChunk, int col, int row)
        {
            if (row < 2) return false;
            TileType surface = tileChunk.GetTile(col, row);
            if (surface != TileType.Solid && surface != TileType.OneWayPlatform) return false;
            if (tileChunk.GetTile(col, row - 1) != TileType.Empty) return false;

            TileType headroom = tileChunk.GetTile(col, row - 2);
            return headroom != TileType.Solid && headroom != TileType.Border && headroom != TileType.Crate;
        }

        for (int r = 2; r < TileChunk.ChunkHeight - 1; r++)
        {
            for (int c = 1; c < TileChunk.ChunkWidth - 1; c++)
            {
                TileType surface = chunk.GetTile(c, r);
                TileType below = chunk.GetTile(c, r + 1);

                // Floor platform spot with >=2 vertical tiles clearance (avoids pinched 1-tile alcoves)
                if (HasValidStandClearance(chunk, c, r))
                {
                    // Reject spots trapped between two side walls unless open overhead for vertical entry
                    bool leftBlocked = chunk.GetTile(c - 1, r - 1) is TileType.Solid or TileType.Border;
                    bool rightBlocked = chunk.GetTile(c + 1, r - 1) is TileType.Solid or TileType.Border;
                    bool roofBlocked = r < 3 || chunk.GetTile(c, r - 3) is TileType.Solid or TileType.Border;
                    if (!(leftBlocked && rightBlocked && roofBlocked))
                    {
                        int w = 1;
                        int left = c - 1;
                        while (left >= 0 && HasValidStandClearance(chunk, left, r))
                        {
                            w++;
                            left--;
                        }
                        int right = c + 1;
                        while (right < TileChunk.ChunkWidth && HasValidStandClearance(chunk, right, r))
                        {
                            w++;
                            right++;
                        }
                        platformSpots.Add((c, r, w));
                    }
                }

                // Ceiling spot for mounted turrets (Solid block overhead with Empty below it)
                if (surface == TileType.Solid && below == TileType.Empty)
                {
                    ceilingSpots.Add((c, r));
                }
            }
        }

        if (platformSpots.Count == 0) return;

        if (chunkIndex == 0)
        {
            // Starter area: distribute items & monsters on validated wide platforms
            var widePlatforms = platformSpots.FindAll(s => s.Width >= 2);
            if (widePlatforms.Count > 0)
            {
                var s1 = widePlatforms[0];
                SpawnMonster(MonsterType.PatrolDroid, new Vector2f(chunkWorldX + s1.LocalCol * ts, s1.PlatformRow * ts - 14), platformY: s1.PlatformRow * ts);
            }
            var houndPlatforms = platformSpots.FindAll(s => s.Width >= 3);
            if (houndPlatforms.Count > 1)
            {
                var s2 = houndPlatforms[houndPlatforms.Count - 1];
                int spawnCol = s2.LocalCol;
                if (TryAlignWideMonsterCol(chunk, spawnCol, s2.PlatformRow, out int alignedCol))
                {
                    SpawnMonster(MonsterType.MechaHound, new Vector2f(chunkWorldX + alignedCol * ts, s2.PlatformRow * ts - 14), platformY: s2.PlatformRow * ts);
                }
            }

            var starterTypes = new[] { PickupType.BlueGem, PickupType.RedRuby, PickupType.GoldCartridge, PickupType.RapidFire, PickupType.MedKit };
            int pCount = 0;
            for (int i = 0; i < platformSpots.Count && pCount < starterTypes.Length; i++)
            {
                var spot = platformSpots[i];
                Vector2f pPos = new Vector2f(chunkWorldX + spot.LocalCol * ts + 2, spot.PlatformRow * ts - 14);
                SpawnPickup(starterTypes[pCount++], pPos);
            }
            return;
        }

        // Shuffle platform spots deterministically
        for (int i = 0; i < platformSpots.Count; i++)
        {
            int swapIdx = rng.NextInt(0, platformSpots.Count);
            (platformSpots[i], platformSpots[swapIdx]) = (platformSpots[swapIdx], platformSpots[i]);
        }

        // Shuffle ceiling spots using an independent deterministic stream so existing seed entity layouts remain stable
        var ceilingRng = new DeterministicRandom($"{CurrentSeed}:CEIL:{chunkIndex}");
        for (int i = 0; i < ceilingSpots.Count; i++)
        {
            int swapIdx = ceilingRng.NextInt(0, ceilingSpots.Count);
            (ceilingSpots[i], ceilingSpots[swapIdx]) = (ceilingSpots[swapIdx], ceilingSpots[i]);
        }

        int spotIndex = 0;
        int ceilingSpotIndex = 0;
        var usedCeilingCols = new System.Collections.Generic.List<(int Col, int Row)>();

        // 1. Deterministic Monsters with linear horizontal difficulty scaling (20% reduced density;
        // Nature & Polar modes keep full ground/turret action and only gently reduce flying birds/drones)
        bool isKidFriendlyEndless = !CurrentTheme.UsesMazeStages;
        int minMonsters = Math.Clamp(1 + chunkIndex / 3, 1, 8);
        int maxMonsters = Math.Clamp(2 + (chunkIndex * 2) / 3, 2, 14);
        int rawMonsterCount = rng.NextInt(minMonsters, maxMonsters + 1);
        int monsterCount = Math.Max(1, (int)MathF.Round(rawMonsterCount * 0.80f));

        float turretChance = Math.Clamp(0.20f + chunkIndex * 0.025f, 0.20f, 0.50f);
        float heavyGuardThreshold = Math.Clamp(0.05f + chunkIndex * 0.035f, 0.05f, 0.40f);
        float houndThreshold = Math.Clamp(0.20f + chunkIndex * 0.030f, 0.20f, 0.45f);
        int bonusHealth = chunkIndex >= 14 ? 2 : (chunkIndex >= 8 ? 1 : 0);

        for (int m = 0; m < monsterCount; m++)
        {
            // Ceiling Turret (Seal) candidate: pick without replacement and enforce >= 2-tile spacing so seals never stack!
            if (ceilingSpots.Count > 0 && rng.NextBool(turretChance))
            {
                while (ceilingSpotIndex < ceilingSpots.Count)
                {
                    var cSpot = ceilingSpots[ceilingSpotIndex++];
                    bool tooClose = false;
                    for (int u = 0; u < usedCeilingCols.Count; u++)
                    {
                        if (Math.Abs(usedCeilingCols[u].Col - cSpot.LocalCol) < 2 &&
                            Math.Abs(usedCeilingCols[u].Row - cSpot.CeilingRow) <= 1)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    usedCeilingCols.Add((cSpot.LocalCol, cSpot.CeilingRow));
                    float cmx = chunkWorldX + cSpot.LocalCol * ts;
                    float ceilingBottom = (cSpot.CeilingRow + 1) * ts;
                    SpawnMonster(MonsterType.CeilingTurret, new Vector2f(cmx, ceilingBottom), platformY: 0, bonusHealth: bonusHealth);
                    break;
                }
                continue;
            }

            if (spotIndex >= platformSpots.Count)
            {
                // Airspace monster (HoverDrone) when platform spots are exhausted: validate Empty airspace before spawning
                // In Nature/Polar themes, gently trim extra flying bird/drone spawns by ~30%
                if (isKidFriendlyEndless && !rng.NextBool(0.70f))
                {
                    continue;
                }
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    int localCol = rng.NextInt(2, TileChunk.ChunkWidth - 2);
                    int airRow = rng.NextInt(4, 18);
                    if (chunk.GetTile(localCol, airRow) == TileType.Empty &&
                        chunk.GetTile(localCol, airRow - 1) != TileType.Solid &&
                        chunk.GetTile(localCol, airRow + 1) != TileType.Solid)
                    {
                        float hx = chunkWorldX + localCol * ts;
                        float hy = airRow * ts;
                        SpawnMonster(MonsterType.HoverDrone, new Vector2f(hx, hy), platformY: 0, bonusHealth: bonusHealth);
                        break;
                    }
                }
                continue;
            }

            var spot = platformSpots[spotIndex++];
            float mx = chunkWorldX + spot.LocalCol * ts;
            float platformTop = spot.PlatformRow * ts;

            // Pick monster type based on vertical height, platform width, and horizontal difficulty
            MonsterType mType;
            if (spot.PlatformRow <= 6)
            {
                if (isKidFriendlyEndless && !rng.NextBool(0.70f)) continue;
                mType = MonsterType.HoverDrone;
            }
            else if (spot.PlatformRow <= 16)
            {
                float midRoll = rng.NextFloat();
                float hoverChance = isKidFriendlyEndless ? 0.24f : 0.35f;
                if (midRoll < hoverChance || (spot.Width < 2 && !isKidFriendlyEndless)) mType = MonsterType.HoverDrone;
                else if (midRoll < hoverChance + houndThreshold && spot.Width >= 3) mType = MonsterType.MechaHound;
                else mType = MonsterType.PatrolDroid;
            }
            else
            {
                if (spot.Width < 2)
                {
                    mType = MonsterType.HoverDrone;
                }
                else
                {
                    float roll = rng.NextFloat();
                    if (roll < heavyGuardThreshold)
                    {
                        mType = MonsterType.HeavyGuard;
                    }
                    else if (roll < heavyGuardThreshold + houndThreshold && spot.Width >= 3)
                    {
                        mType = MonsterType.MechaHound;
                    }
                    else
                    {
                        mType = MonsterType.PatrolDroid;
                    }
                }
            }

            // Validate wide 24px MechaHound (Elk) never spawns overlapping an adjacent Solid/Border/Crate cell
            if (mType == MonsterType.MechaHound)
            {
                if (TryAlignWideMonsterCol(chunk, spot.LocalCol, spot.PlatformRow, out int alignedCol))
                {
                    mx = chunkWorldX + alignedCol * ts;
                }
                else
                {
                    mType = MonsterType.PatrolDroid;
                }
            }

            float monsterHeight = mType switch
            {
                MonsterType.HeavyGuard => 26.0f,
                MonsterType.HoverDrone => 12.0f,
                _ => 14.0f
            };

            float my = mType == MonsterType.HoverDrone ? platformTop - 26.0f : platformTop - monsterHeight;
            float pY = mType == MonsterType.HoverDrone ? 0 : platformTop;

            if (mType == MonsterType.HoverDrone)
            {
                int myTopRow = (int)MathF.Floor(my / ts);
                int myBotRow = (int)MathF.Floor((my + monsterHeight - 0.1f) / ts);
                if (chunk.GetTile(spot.LocalCol, myTopRow) is TileType.Solid or TileType.Border or TileType.Crate ||
                    chunk.GetTile(spot.LocalCol, myBotRow) is TileType.Solid or TileType.Border or TileType.Crate)
                {
                    my = platformTop - monsterHeight - 2.0f;
                }
            }

            SpawnMonster(mType, new Vector2f(mx, my), platformY: pY, bonusHealth: bonusHealth);
        }

        // 1b. High-altitude sky patrols (rows 2..6) using an independent salted RNG stream
        // so flyers cruising along the top of the screen still face airborne threats!
        if (chunkIndex >= 2)
        {
            var skyRng = new DeterministicRandom($"{CurrentSeed}:SKY_DRONES:{chunkIndex}");
            float skyDroneChance = isKidFriendlyEndless ? 0.18f : 0.52f;
            if (skyRng.NextBool(skyDroneChance))
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    int localCol = skyRng.NextInt(2, TileChunk.ChunkWidth - 2);
                    int skyRow = skyRng.NextInt(2, 6);
                    if (chunk.GetTile(localCol, skyRow) == TileType.Empty &&
                        chunk.GetTile(localCol, skyRow + 1) == TileType.Empty)
                    {
                        SpawnMonster(MonsterType.HoverDrone, new Vector2f(chunkWorldX + localCol * ts, skyRow * ts), platformY: 0, bonusHealth: bonusHealth);
                        break;
                    }
                }
            }
        }

        // 1c. Seed visible powerup loot inside ~35% of shootable crates in this chunk
        var chunkLootRng = new DeterministicRandom($"{CurrentSeed}:CRATE_LOOT:{chunkIndex}");
        var lootChoices = new[]
        {
            PickupType.RapidFire,
            PickupType.SpreadShot,
            PickupType.PiercingPlasma,
            CurrentTheme.ZeroGravity ? PickupType.ItemMagnet : PickupType.HighJumpBoots,
            PickupType.Invulnerability,
            PickupType.GoldCartridge,
            PickupType.MedKit
        };
        int startCol = chunkIndex * TileChunk.ChunkWidth;
        for (int lr = 1; lr < TileChunk.ChunkHeight - 1; lr++)
        {
            for (int lc = 0; lc < TileChunk.ChunkWidth; lc++)
            {
                if (chunk.GetTile(lc, lr) == TileType.Crate && chunkLootRng.NextBool(0.35f))
                {
                    _crateContents[(startCol + lc, lr)] = lootChoices[chunkLootRng.NextInt(0, lootChoices.Length)];
                }
            }
        }

        // 2. Deterministic Pickups: scale frequency and supply with chunkIndex as monster density and difficulty escalate
        int minPickups = Math.Clamp(2 + chunkIndex / 2, 2, 8);
        int maxPickups = Math.Clamp(4 + (chunkIndex * 2) / 3, 4, 12);
        int pickupCount = rng.NextInt(minPickups, maxPickups + 1);

        // Health and Powerup probabilities increase with distance
        float medKitChance = Math.Clamp(0.15f + (chunkIndex * 0.035f), 0.15f, 0.35f);
        float powerupChance = Math.Clamp(0.15f + (chunkIndex * 0.035f), 0.15f, 0.35f);

        for (int p = 0; p < pickupCount && spotIndex < platformSpots.Count; p++)
        {
            var spot = platformSpots[spotIndex++];
            float platformTop = spot.PlatformRow * ts;
            float px = chunkWorldX + spot.LocalCol * ts + 2;
            float py = platformTop - 14; // Rest cleanly on top of the platform

            float roll = rng.NextFloat();
            PickupType pType;
            if (roll < medKitChance)
            {
                pType = PickupType.MedKit;
            }
            else if (roll < medKitChance + powerupChance)
            {
                float powerRoll = rng.NextFloat();
                if (powerRoll < 0.20f) pType = PickupType.RapidFire;
                else if (powerRoll < 0.40f) pType = CurrentTheme.ZeroGravity ? PickupType.ItemMagnet : PickupType.HighJumpBoots;
                else if (powerRoll < 0.60f) pType = PickupType.PiercingPlasma;
                else if (powerRoll < 0.80f) pType = PickupType.SpreadShot;
                else pType = PickupType.Invulnerability;
            }
            else
            {
                float gemRoll = rng.NextFloat();
                if (gemRoll < 0.50f) pType = PickupType.BlueGem;
                else if (gemRoll < 0.80f) pType = PickupType.RedRuby;
                else pType = PickupType.GoldCartridge;
            }

            SpawnPickup(pType, new Vector2f(px, py));
        }
    }

    /// <summary>
    /// Ensures a 24px-wide monster (MechaHound / Elk) has 2 full clear columns (col and col+1)
    /// above solid/one-way ground so it never spawns embedded inside an adjacent solid wall or crate.
    /// </summary>
    private static bool TryAlignWideMonsterCol(TileChunk chunk, int col, int platformRow, out int alignedCol)
    {
        static bool IsColumnClearForWideBody(TileChunk c, int x, int row)
        {
            if (x < 1 || x >= TileChunk.ChunkWidth - 1) return false;
            TileType floor = c.GetTile(x, row);
            if (floor is not (TileType.Solid or TileType.OneWayPlatform)) return false;
            TileType body = c.GetTile(x, row - 1);
            return body == TileType.Empty;
        }

        if (IsColumnClearForWideBody(chunk, col, platformRow) &&
            IsColumnClearForWideBody(chunk, col + 1, platformRow))
        {
            alignedCol = col;
            return true;
        }

        if (IsColumnClearForWideBody(chunk, col - 1, platformRow) &&
            IsColumnClearForWideBody(chunk, col, platformRow))
        {
            alignedCol = col - 1;
            return true;
        }

        alignedCol = col;
        return false;
    }

    private void SpawnMonster(MonsterType type, Vector2f pos, float platformY = 0, int bonusHealth = 0)
    {
        if (Player != null && MathF.Abs(pos.X - Player.Position.X) < 48 && MathF.Abs(pos.Y - Player.Position.Y) < 48)
        {
            return;
        }

        // Avoid spawning directly on top of an active pickup
        for (int p = 0; p < Pickups.Length; p++)
        {
            if (Pickups[p].IsActive && MathF.Abs(pos.X - Pickups[p].Position.X) < 32 && MathF.Abs(pos.Y - Pickups[p].Position.Y) < 20)
            {
                return;
            }
        }

        // Prevent stacking monsters (especially stationary CeilingTurret / Seals) on top of the same coordinate
        for (int m = 0; m < Monsters.Length; m++)
        {
            if (!Monsters[m].IsActive) continue;
            float minGapX = (type == MonsterType.CeilingTurret && Monsters[m].Type == MonsterType.CeilingTurret) ? 24.0f : 12.0f;
            float minGapY = (type == MonsterType.CeilingTurret && Monsters[m].Type == MonsterType.CeilingTurret) ? 20.0f : 12.0f;
            if (MathF.Abs(pos.X - Monsters[m].Position.X) < minGapX && MathF.Abs(pos.Y - Monsters[m].Position.Y) < minGapY)
            {
                return;
            }
        }

        int targetIndex = -1;
        for (int i = 0; i < Monsters.Length; i++)
        {
            if (!Monsters[i].IsActive)
            {
                targetIndex = i;
                break;
            }
        }

        // Fallback eviction: if pool is full, recycle the monster furthest away from the player
        if (targetIndex < 0 && Player != null)
        {
            float maxDistSq = -1f;
            for (int i = 0; i < Monsters.Length; i++)
            {
                float dx = Monsters[i].Position.X - Player.Position.X;
                float dy = Monsters[i].Position.Y - Player.Position.Y;
                float distSq = dx * dx + dy * dy;
                if (distSq > maxDistSq)
                {
                    maxDistSq = distSq;
                    targetIndex = i;
                }
            }
        }

        if (targetIndex >= 0)
        {
            Monsters[targetIndex].Spawn(targetIndex, type, pos, platformY);
            if (bonusHealth > 0)
            {
                Monsters[targetIndex].Health += bonusHealth;
                Monsters[targetIndex].MaxHealth += bonusHealth;
                Monsters[targetIndex].ScoreReward = MonsterEntity.CalculateScoreReward(Monsters[targetIndex].MaxHealth);
            }
        }
    }

    private void SpawnPickup(PickupType type, Vector2f pos)
    {
        // Legacy SpeedDash is replaced universally across all themes by multi-monster Piercing shots
        if (type == PickupType.SpeedDash)
        {
            type = PickupType.PiercingPlasma;
        }

        // HighJumpBoots (gravity-only) and ItemMagnet (zero-gravity-only) swap cleanly per gravity mode
        if (CurrentTheme.ZeroGravity && type == PickupType.HighJumpBoots)
        {
            type = PickupType.ItemMagnet;
        }
        else if (!CurrentTheme.ZeroGravity && type == PickupType.ItemMagnet)
        {
            type = PickupType.HighJumpBoots;
        }

        if (Player != null && MathF.Abs(pos.X - Player.Position.X) < 24 && MathF.Abs(pos.Y - Player.Position.Y) < 24)
        {
            return;
        }

        // Avoid spawning directly on top of an active monster
        for (int m = 0; m < Monsters.Length; m++)
        {
            if (Monsters[m].IsActive && MathF.Abs(pos.X - Monsters[m].Position.X) < 32 && MathF.Abs(pos.Y - Monsters[m].Position.Y) < 20)
            {
                return;
            }
        }

        int targetIndex = -1;
        for (int i = 0; i < Pickups.Length; i++)
        {
            if (!Pickups[i].IsActive)
            {
                targetIndex = i;
                break;
            }
        }

        if (targetIndex < 0 && Player != null)
        {
            float maxDistSq = -1f;
            for (int i = 0; i < Pickups.Length; i++)
            {
                float dx = Pickups[i].Position.X - Player.Position.X;
                float dy = Pickups[i].Position.Y - Player.Position.Y;
                float distSq = dx * dx + dy * dy;
                if (distSq > maxDistSq)
                {
                    maxDistSq = distSq;
                    targetIndex = i;
                }
            }
        }

        if (targetIndex >= 0)
        {
            Pickups[targetIndex].Spawn(type, pos);
        }
    }

    public void SpawnProjectile(Vector2f pos, Vector2f vel, int damage, bool fromPlayer, bool piercing = false, bool isBossShot = false, bool isMegaShot = false)
    {
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (!Projectiles[i].IsActive)
            {
                Projectiles[i].Spawn(pos, vel, damage, fromPlayer, piercing, isBossShot, isMegaShot);
                return;
            }
        }
    }

    public void SpawnDeathEffect(MonsterType type, Vector2f pos, float width, float height, Direction facing)
    {
        for (int i = 0; i < DeathEffects.Length; i++)
        {
            if (!DeathEffects[i].IsActive)
            {
                DeathEffects[i].IsActive = true;
                DeathEffects[i].IsCrateBreak = false;
                DeathEffects[i].MonsterType = type;
                DeathEffects[i].Position = pos;
                DeathEffects[i].Width = width;
                DeathEffects[i].Height = height;
                DeathEffects[i].Facing = facing;
                DeathEffects[i].Timer = 0.0f;
                DeathEffects[i].Duration = type == MonsterType.HeavyGuard ? 0.60f : 0.45f;
                return;
            }
        }
    }

    private void SpawnCrateBreakEffect(int col, int row)
    {
        int ts = PhysicsConstants.TileSize;
        for (int i = 0; i < DeathEffects.Length; i++)
        {
            if (!DeathEffects[i].IsActive)
            {
                DeathEffects[i].IsActive = true;
                DeathEffects[i].IsCrateBreak = true;
                DeathEffects[i].MonsterType = MonsterType.PatrolDroid;
                DeathEffects[i].Position = new Vector2f(col * ts, row * ts);
                DeathEffects[i].Width = ts;
                DeathEffects[i].Height = ts;
                DeathEffects[i].Facing = Direction.Right;
                DeathEffects[i].Timer = 0.0f;
                DeathEffects[i].Duration = 0.36f;
                return;
            }
        }
    }

    /// <summary>
    /// Destroys a <see cref="TileType.Crate"/> with a shatter animation.
    /// In gravity themes, stacked crates, powerups/pickups, and foot monsters directly above drop 1 cell down.
    /// In zero-gravity themes, objects above remain floating in place.
    /// </summary>
    public void DestroyCrate(int col, int row)
    {
        if (Grid.GetTile(col, row) != TileType.Crate) return;

        int ts = PhysicsConstants.TileSize;
        Grid.SetTile(col, row, TileType.Empty);
        SpawnCrateBreakEffect(col, row);
        TriggerAudio(AudioEvent.CrateBreak);

        // Release any visible powerup hidden inside this shootable crate!
        if (_crateContents.Remove((col, row), out var lootType))
        {
            ForceSpawnPickup(lootType, new Vector2f(col * ts + 2, row * ts + 2));
        }

        if (CurrentTheme.ZeroGravity)
        {
            return;
        }

        // Drop any contiguous stack of Crates directly above (col, row) by 1 cell downward
        int topSupportRow = row;
        for (int r = row - 1; r >= 0; r--)
        {
            if (Grid.GetTile(col, r) == TileType.Crate)
            {
                Grid.SetTile(col, r + 1, TileType.Crate);
                Grid.SetTile(col, r, TileType.Empty);
                if (_crateContents.Remove((col, r), out var shiftedLoot))
                {
                    _crateContents[(col, r + 1)] = shiftedLoot;
                }
                topSupportRow = r;
            }
            else
            {
                break;
            }
        }

        float prevTopY = topSupportRow * ts;

        // Drop any active pickups / powerups resting on top of the shifted crate column by 1 cell
        for (int p = 0; p < Pickups.Length; p++)
        {
            if (!Pickups[p].IsActive) continue;
            int pCol = (int)MathF.Floor((Pickups[p].Position.X + PickupItem.Width * 0.5f) / ts);
            if (pCol == col && MathF.Abs((Pickups[p].Position.Y + 14.0f) - prevTopY) <= 6.0f)
            {
                Pickups[p].Position.Y += ts;
            }
        }

        // Drop any ground/foot monsters (PatrolDroid, MechaHound, HeavyGuard) that stood on the vanished top crate
        for (int m = 0; m < Monsters.Length; m++)
        {
            var monster = Monsters[m];
            if (!monster.IsActive) continue;
            if (monster.Type is not (MonsterType.PatrolDroid or MonsterType.MechaHound or MonsterType.HeavyGuard)) continue;

            float feetY = monster.Position.Y + monster.Height;
            bool onShiftedRow = MathF.Abs(feetY - prevTopY) <= 4.0f || MathF.Abs(monster.PlatformY - prevTopY) <= 4.0f;
            if (!onShiftedRow) continue;

            int minCol = (int)MathF.Floor((monster.Position.X + 2.0f) / ts);
            int maxCol = (int)MathF.Floor((monster.Position.X + monster.Width - 2.0f) / ts);
            if (col < minCol || col > maxCol) continue;

            // Check if any remaining support tile still holds up the monster at topSupportRow
            bool stillSupported = false;
            for (int c = minCol; c <= maxCol; c++)
            {
                if (Grid.GetTile(c, topSupportRow) is TileType.Solid or TileType.OneWayPlatform or TileType.Crate)
                {
                    stillSupported = true;
                    break;
                }
            }

            if (!stillSupported)
            {
                monster.Position.Y += ts;
                if (monster.PlatformY > 0)
                {
                    monster.PlatformY = (topSupportRow + 1) * ts;
                }
            }
        }
    }

    public void OnMonsterKilled(MonsterEntity monster)
    {
        Player.Score += monster.ScoreReward;

        if (ActiveMaze != null && monster.MazeSpawnIndex >= 0 && monster.MazeSpawnIndex < ActiveMaze.MonsterSpawns.Count)
        {
            var sp = ActiveMaze.MonsterSpawns[monster.MazeSpawnIndex];
            sp.Defeated = true;
            ActiveMaze.MonsterSpawns[monster.MazeSpawnIndex] = sp;
            _activeMazeMonsterIndices.Remove(monster.MazeSpawnIndex);
        }

        AudioEvent specificDie = monster.Type switch
        {
            MonsterType.PatrolDroid => AudioEvent.MonsterDiePatrolDroid,
            MonsterType.HoverDrone => AudioEvent.MonsterDieHoverDrone,
            MonsterType.CeilingTurret => AudioEvent.MonsterDieCeilingTurret,
            MonsterType.MechaHound => AudioEvent.MonsterDieMechaHound,
            MonsterType.HeavyGuard => AudioEvent.MonsterDieHeavyGuard,
            _ => AudioEvent.MonsterDie
        };
        TriggerAudio(AudioEvent.MonsterDie | specificDie);

        SpawnDeathEffect(monster.Type, monster.Position, monster.Width, monster.Height, monster.Facing);
    }

    public void Update(float dt)
    {
        Input.AdvanceFrame();

        // Cheat Mode Guide Popup: pauses gameplay safely until user presses Enter
        if (IsCheatPopupOpen)
        {
            if (Input.IsKeyJustPressed("Enter") || Input.IsKeyJustPressed("NumpadEnter") || Input.IsKeyJustPressed("Escape"))
            {
                IsCheatPopupOpen = false;
            }
            return;
        }

        if (IsGameOver)
        {
            if (DeathSequenceTimer > 0f)
            {
                DeathSequenceTimer = MathF.Max(0f, DeathSequenceTimer - dt);
                Player.DeathAnimTimer += dt;
            }
            if (IsDemoMode)
            {
                DemoGameOverTimer += dt;
                if (DemoGameOverTimer >= 2.0f)
                {
                    DemoGameOverTimer = 0f;
                    Restart(CurrentSeed);
                }
            }
            else if (Input.AnyKeyJustPressed)
            {
                Restart(CurrentSeed);
            }
            return;
        }

        if (IsDemoMode)
        {
            if (AutoPilot.IsConfirmationOpen)
            {
                if (Input.IsKeyJustPressed("KeyY") || Input.IsKeyJustPressed("Enter") || Input.IsKeyJustPressed("NumpadEnter"))
                {
                    StopDemoMode();
                    ShowNotification("DEMO MODE DISABLED", 2.0f, EgaColorIndex.Yellow);
                    return;
                }
                if (Input.IsKeyJustPressed("KeyN") || Input.IsKeyJustPressed("Escape"))
                {
                    AutoPilot.IsConfirmationOpen = false;
                    return;
                }
                return;
            }
            else if (Input.AnyKeyJustPressed)
            {
                AutoPilot.IsConfirmationOpen = true;
                return;
            }

            AutoPilot.Update(dt, this);
            if (AutoPilot.CountdownTimer > 0f)
            {
                return;
            }
        }

        // Doom-style Live Mini-Map: TAB toggles full-stage map ON/OFF WITHOUT pausing gameplay!
        // Moving, climbing, jumping & collecting items all work live while shooting is disabled.
        if (IsMazeModeActive && !IsDemoMode && StageClearTransitionTimer <= 0f && Input.IsKeyJustPressed("Tab"))
        {
            IsMinimapOpen = !IsMinimapOpen;
        }

        if (IsMinimapOpen)
        {
            MinimapPulseTimer += dt;
        }

        // Generic Pause: KeyP exclusively toggles pause state
        // When paused, game freezes and only pressing P again can unpause it
        if (Input.IsKeyJustPressed("KeyP"))
        {
            IsPaused = !IsPaused;
        }

        if (IsPaused) return;

        // [Z] Activate a collected Screen-Nuke / EMP Relic on demand (works even while live minimap is open)
        if (Input.IsKeyJustPressed("KeyZ") && Player.ScreenNukeCharges > 0)
        {
            Player.ScreenNukeCharges--;
            var pBoxNuke = Player.BoundingBox;
            TriggerRelicShockwave(new Vector2f(pBoxNuke.X + pBoxNuke.Width * 0.5f, pBoxNuke.Y + pBoxNuke.Height * 0.5f));
        }

        if (CheatsEnabled)
        {
            if (Input.IsKeyJustPressed("KeyG"))
            {
                Player.IsGodMode = !Player.IsGodMode;
                ShowNotification(Player.IsGodMode ? "CHEAT: GOD MODE ON!" : "CHEAT: GOD MODE OFF!", 2.0f,
                    Player.IsGodMode ? EgaColorIndex.Yellow : EgaColorIndex.LightGray);
            }
            if (Input.IsKeyJustPressed("KeyF"))
            {
                if (CurrentTheme.ZeroGravity)
                {
                    ShowNotification("ZERO GRAVITY THEME: FLIGHT ALWAYS ACTIVE!", 2.0f, EgaColorIndex.BrightCyan);
                }
                else
                {
                    IsFlightCheatActive = !IsFlightCheatActive;
                    Player.IsFlying = IsFlightCheatActive;
                    if (!Player.IsFlying)
                    {
                        Player.Velocity.Y = 0;
                    }
                    ShowNotification(Player.IsFlying ? "CHEAT: FLY MODE ON! [WASD / ARROWS]" : "CHEAT: FLY MODE OFF!", 2.0f,
                        Player.IsFlying ? EgaColorIndex.BrightCyan : EgaColorIndex.LightGray);
                }
            }
            if (Input.IsKeyJustPressed("KeyN"))
            {
                Player.IsNoClip = !Player.IsNoClip;
                ShowNotification(Player.IsNoClip ? "CHEAT: NOCLIP ON! (PASS WALLS)" : "CHEAT: NOCLIP OFF!", 2.0f,
                    Player.IsNoClip ? EgaColorIndex.BrightMagenta : EgaColorIndex.LightGray);
            }
            if (Input.IsKeyJustPressed("KeyU"))
            {
                Player.HasRapidFire = true;
                Player.HasPiercingPlasma = true;
                Player.HasSpreadShot = true;
                if (IsSpaceShmupActive)
                {
                    Player.SpaceWeaponTier = PlayerEntity.MaxSpaceWeaponTier;
                    Player.HasHighJumpBoots = false;
                    Player.HasItemMagnet = false;
                }
                else if (CurrentTheme.ZeroGravity)
                {
                    Player.HasHighJumpBoots = false;
                    Player.HasItemMagnet = true;
                }
                else
                {
                    Player.HasHighJumpBoots = true;
                    Player.HasItemMagnet = false;
                }
                ShowNotification("CHEAT: ALL POWERUPS ACTIVE!", 2.0f, EgaColorIndex.BrightGreen);
                TriggerAudio(AudioEvent.Pickup);
            }
            if (Input.IsKeyJustPressed("KeyH"))
            {
                Player.Health = PlayerEntity.MaxHealth;
                ShowNotification("CHEAT: FULL HEALTH RESTORED!", 2.0f, EgaColorIndex.BrightRed);
                TriggerAudio(AudioEvent.Pickup);
            }
            if (Input.IsKeyJustPressed("KeyK"))
            {
                int count = 0;
                for (int i = 0; i < Monsters.Length; i++)
                {
                    if (Monsters[i].IsActive)
                    {
                        Monsters[i].IsActive = false;
                        OnMonsterKilled(Monsters[i]);
                        count++;
                    }
                }
                if (ActiveBoss.IsActive)
                {
                    ActiveBoss.IsActive = false;
                    OnBossDefeated();
                    count++;
                }
                ShowNotification($"CHEAT: SCREEN NUKE! ({count} FOES)", 2.0f, EgaColorIndex.BrightMagenta);
            }
        }

        // In non-zero-gravity themes without cheats enabled (except full-health Butterfly flight), flight is strictly prohibited
        if (!CurrentTheme.ZeroGravity && !CurrentTheme.FullHealthFlightMetamorphosis && !CheatsEnabled)
        {
            if (Player.IsFlying)
            {
                Player.IsFlying = false;
                Player.Velocity.Y = 0;
            }
        }

        SyncThemeMetamorphosis(triggerTransitionAnimation: true);

        // Stage Clear transition overlay (Maze Mode & Space Shmup: celebrates Stage X clear, then launches Stage X+1!)
        if (StageClearTransitionTimer > 0f)
        {
            for (int i = 0; i < DeathEffects.Length; i++)
            {
                if (DeathEffects[i].IsActive)
                {
                    DeathEffects[i].Timer += dt;
                    if (DeathEffects[i].Timer >= DeathEffects[i].Duration) DeathEffects[i].IsActive = false;
                }
            }
            StageClearTransitionTimer -= dt;
            if (StageClearTransitionTimer <= 0f || Input.IsKeyJustPressed("Enter") || Input.IsKeyJustPressed("NumpadEnter"))
            {
                if (IsSpaceShmupActive)
                {
                    EnterSpaceShmupStage(CurrentStage, preservePlayerProgress: true);
                }
                else
                {
                    EnterMazeStage(CurrentStage, preservePlayerProgress: true);
                }
            }
            return;
        }

        if (_lockedDoorNotifyCooldown > 0f)
        {
            _lockedDoorNotifyCooldown = MathF.Max(0f, _lockedDoorNotifyCooldown - dt);
        }

        if (ShockwaveTimer > 0f)
        {
            ShockwaveTimer = MathF.Max(0f, ShockwaveTimer - dt);
        }

        if (ActiveNotification.Timer > 0f)
        {
            ActiveNotification.Timer -= dt;
        }

        if (Player.Health <= 0)
        {
            EnterGameOver("OUT OF HEALTH!");
            return;
        }

        if (IsSpaceShmupActive)
        {
            UpdateSpaceShmup(dt);
            return;
        }

        // Check if player fell below the world or ran out of health prior to frame update
        if (Player.Position.Y > Grid.HeightTiles * PhysicsConstants.TileSize)
        {
            if (Player.IsGodMode || Player.IsFlying || Player.HasInvulnerabilityPowerup)
            {
                Player.Position = new Vector2f(Player.Position.X, FindSafeAbyssBounceY(Player.Position.X));
                Player.Velocity = new Vector2f(Player.Velocity.X, Player.IsFlying ? 0 : -220f);
                string abyssMsg = Player.IsFlying
                    ? "FLY MODE: ABYSS HOVER!"
                    : (Player.IsGodMode ? "GOD MODE: ABYSS BOUNCE!" : "SHIELD: ABYSS BOUNCE!");
                ShowNotification(abyssMsg, 1.5f,
                    Player.IsFlying ? EgaColorIndex.BrightCyan : (Player.IsGodMode ? EgaColorIndex.Yellow : EgaColorIndex.BrightRed));
            }
            else
            {
                EnterGameOver("FELL INTO THE ABYSS!");
                return;
            }
        }
        if (Player.Health <= 0)
        {
            EnterGameOver("OUT OF HEALTH!");
            return;
        }

        // 1. Update Player Locomotion & Physics (crouch enabled in gravity modes; all controls including shooting work live with Mini-Map open!)
        Player.Update(
            dt,
            IsDemoMode && AutoPilot.IsActive ? AutoPilot : Input,
            Grid,
            allowCrouch: !CurrentTheme.ZeroGravity && !Player.IsFlying,
            allowShoot: true);
        TryUnlockNearbySecurityDoors();
        if (Player.LastHitAbsorbedByArmor)
        {
            Player.LastHitAbsorbedByArmor = false;
            ShowNotification("ARMOR DEFLECTED HIT! POWERUPS SAVED", 1.8f, EgaColorIndex.BrightCyan);
        }
        SyncThemeMetamorphosis(triggerTransitionAnimation: true);
        if (Player.PendingAudioEvents != AudioEvent.None)
        {
            TriggerAudio(Player.PendingAudioEvents);
            Player.PendingAudioEvents = AudioEvent.None;
        }

        // Distance scoring: advancing right into new tile columns awards score (horizontal streaming mode)
        int currentTileCol = (int)MathF.Floor(Player.Position.X / PhysicsConstants.TileSize);
        if (!IsMazeModeActive && currentTileCol > MaxTileColumnReached)
        {
            for (int c = MaxTileColumnReached + 1; c <= currentTileCol; c++)
            {
                int chunk = c / TileChunk.ChunkWidth;
                int stepScore = 1 + (chunk / 4);
                Player.Score += stepScore;
            }
            MaxTileColumnReached = currentTileCol;
            MaxDistanceX = Player.Position.X;
        }

        if (Player.Position.Y > Grid.HeightTiles * PhysicsConstants.TileSize)
        {
            if (Player.IsGodMode || Player.IsFlying || Player.HasInvulnerabilityPowerup)
            {
                Player.Position = new Vector2f(Player.Position.X, FindSafeAbyssBounceY(Player.Position.X));
                Player.Velocity = new Vector2f(Player.Velocity.X, Player.IsFlying ? 0 : -220f);
                string abyssMsg = Player.IsFlying
                    ? "FLY MODE: ABYSS HOVER!"
                    : (Player.IsGodMode ? "GOD MODE: ABYSS BOUNCE!" : "SHIELD: ABYSS BOUNCE!");
                ShowNotification(abyssMsg, 1.5f,
                    Player.IsFlying ? EgaColorIndex.BrightCyan : (Player.IsGodMode ? EgaColorIndex.Yellow : EgaColorIndex.BrightRed));
            }
            else
            {
                EnterGameOver("FELL INTO THE ABYSS!");
                return;
            }
        }
        if (Player.Health <= 0)
        {
            EnterGameOver("IMPALED BY HAZARDS!");
            return;
        }

        // 1b. Stage Boss Trigger & Right-Only Arena Barrier (horizontal mode; Maze Boss Hangars have solid fortress walls)
        CheckAndTriggerStageBoss();
        if (ActiveBoss.IsActive && !IsMazeModeActive)
        {
            float activeRightOffset = Player.UsesWideCaterpillarBox
                ? (PlayerEntity.LowProfileBoxOffsetX + PlayerEntity.LowProfileBoxWidth)
                : (PlayerEntity.BoxOffset.X + PlayerEntity.BoxWidth);
            float maxPlayerX = ActiveBoss.RightBarrierX - activeRightOffset - 2.0f;
            if (Player.Position.X > maxPlayerX)
            {
                Player.Position.X = maxPlayerX;
                if (Player.Velocity.X > 0f) Player.Velocity.X = 0f;
            }
        }

        // Player shooting trigger (Piercing = 2x damage; Ground-Smart 3-Way Spread: 0°/-22°/-45° on ground, 0°/±25° mid-air or zero-G!)
        if (Player.TryConsumeShoot(out var bulletPos, out var bulletVel))
        {
            int shotDamage = Player.HasPiercingPlasma ? 2 : 1;
            if (!Player.HasSpreadShot)
            {
                SpawnProjectile(bulletPos, bulletVel, damage: shotDamage, fromPlayer: true, piercing: Player.HasPiercingPlasma);
            }
            else
            {
                float speed = PhysicsConstants.ProjectileSpeed;
                float dir = Player.Facing == Direction.Right ? 1.0f : -1.0f;
                bool groundedSpread = !Player.IsFlying && Player.IsGrounded;
                ReadOnlySpan<float> pitchDegrees = groundedSpread
                    ? stackalloc float[] { 0.0f, -22.0f, -45.0f }
                    : stackalloc float[] { 0.0f, -25.0f, 25.0f };

                for (int s = 0; s < pitchDegrees.Length; s++)
                {
                    float rad = pitchDegrees[s] * (MathF.PI / 180.0f);
                    var vel = new Vector2f(dir * MathF.Cos(rad) * speed, MathF.Sin(rad) * speed);
                    SpawnProjectile(bulletPos, vel, damage: shotDamage, fromPlayer: true, piercing: Player.HasPiercingPlasma);
                }
            }
            TriggerAudio(AudioEvent.PlayerShoot);
        }

        // 2. Camera Tracking & Entity Streaming Neighborhood
        if (IsMazeModeActive)
        {
            if (ActiveBoss.IsActive && ActiveBoss.IsEngagedOnScreen && ActiveMaze!.IsInsideBossChamber(Player.Position))
            {
                Camera.FollowX(Player.Position, dt);
                Camera.FollowBossArenaY(ActiveBoss.FloorY, Player.Position.Y, dt);
            }
            else
            {
                Camera.Follow(Player.Position, dt);
            }
            StreamMazeRoomNeighborhood();
        }
        else
        {
            if (ActiveBoss.IsActive && ActiveBoss.IsEngagedOnScreen && Player.Position.X >= ActiveBoss.ArenaLeftX)
            {
                // Inside Boss Arena: track X (clamped at MaxCameraX, open to the left!) and elevate Y cleanly
                // without vertical tug-of-war so the entire screen-tall boss is visible head-to-toe!
                Camera.FollowX(Player.Position, dt);
                Camera.ClampMaxX(ActiveBoss.MaxCameraX);
                Camera.FollowBossArenaY(ActiveBoss.FloorY, Player.Position.Y, dt);
            }
            else
            {
                Camera.Follow(Player.Position, dt);
                if (ActiveBoss.IsActive)
                {
                    // Disable rightward scrolling while boss is alive, leaving leftward scrolling open for retreating
                    Camera.ClampMaxX(ActiveBoss.MaxCameraX);
                }
            }
            int currentChunk = (int)MathF.Floor(Player.Position.X / (TileChunk.ChunkWidth * PhysicsConstants.TileSize));
            StreamChunkNeighborhood(currentChunk);
        }

        // 2b. Collect Pickups before combat checks so grabbing Invulnerability/MedKit on the same tick protects the player
        UpdatePickups(dt);

        // 3. Update Projectiles & Check Collisions (Tiles -> Bullet-vs-Bullet -> Monsters/Player)
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (!Projectiles[i].IsActive) continue;
            Projectiles[i].Update(dt);
            if (!Projectiles[i].IsActive) continue;

            // Check tile collision: bullets stop against solid walls, borders, and crates.
            // Downward bullets (e.g. from ceiling turrets) also stop at the first floor/platform (OneWayPlatform or Hazard).
            int col = (int)MathF.Floor((Projectiles[i].Position.X + 4.0f) / PhysicsConstants.TileSize);
            bool hitTile = false;
            int hitCrateRow = -1;

            if (Projectiles[i].Velocity.Y > 0)
            {
                float currLeadY = Projectiles[i].Position.Y + Projectile.Height;
                float prevLeadY = currLeadY - Projectiles[i].Velocity.Y * dt;
                int startRow = Math.Max(0, (int)MathF.Floor(prevLeadY / PhysicsConstants.TileSize));
                int endRow = (int)MathF.Floor(currLeadY / PhysicsConstants.TileSize);

                for (int r = startRow; r <= endRow; r++)
                {
                    TileType t = Grid.GetTile(col, r);
                    bool stopOnPlatform = !Projectiles[i].FromPlayer && (t is TileType.OneWayPlatform or TileType.Hazard);
                    if (AabbCollisionResolver.IsSolid(t) || stopOnPlatform)
                    {
                        hitTile = true;
                        if (t == TileType.Crate && Projectiles[i].FromPlayer)
                        {
                            hitCrateRow = r;
                        }
                        break;
                    }
                }
            }
            else
            {
                int row = (int)MathF.Floor((Projectiles[i].Position.Y + 2.0f) / PhysicsConstants.TileSize);
                TileType t = Grid.GetTile(col, row);
                if (AabbCollisionResolver.IsSolid(t))
                {
                    hitTile = true;
                    if (t == TileType.Crate && Projectiles[i].FromPlayer)
                    {
                        hitCrateRow = row;
                    }
                }
            }

            if (hitTile)
            {
                Projectiles[i].IsActive = false;
                if (hitCrateRow >= 0)
                {
                    DestroyCrate(col, hitCrateRow);
                }
            }
        }

        // 3b. Bullet-vs-Bullet collision (all themes): colliding projectiles cancel each other out
        ResolveProjectileVsProjectileCollisions(dt);

        // 3c. Surviving projectiles vs Monsters / Player
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (!Projectiles[i].IsActive) continue;

            if (Projectiles[i].FromPlayer)
            {
                var pBox = Projectiles[i].BoundingBox;
                for (int m = 0; m < Monsters.Length; m++)
                {
                    if (Monsters[m].IsActive && pBox.Overlaps(Monsters[m].ShootingHitbox))
                    {
                        ulong monsterBit = 1UL << (m % 64);
                        if ((Projectiles[i].HitMonstersMask & monsterBit) == 0)
                        {
                            Projectiles[i].HitMonstersMask |= monsterBit;
                            Monsters[m].TakeDamage(Projectiles[i].Damage, Player.Position);
                            if (!Monsters[m].IsActive)
                            {
                                OnMonsterKilled(Monsters[m]);
                            }

                            if (!Projectiles[i].Piercing)
                            {
                                Projectiles[i].IsActive = false;
                                break;
                            }
                        }
                    }
                }

                // Player projectile vs Active Stage Boss
                if (Projectiles[i].IsActive && ActiveBoss.IsActive && !Projectiles[i].HitBoss && pBox.Overlaps(ActiveBoss.BoundingBox))
                {
                    Projectiles[i].HitBoss = true;
                    ActiveBoss.TakeDamage(Projectiles[i].Damage);
                    if (!Projectiles[i].Piercing)
                    {
                        Projectiles[i].IsActive = false;
                    }
                    if (!ActiveBoss.IsActive)
                    {
                        OnBossDefeated();
                    }
                }
            }
            else
            {
                // Enemy projectile vs Player
                if (Projectiles[i].BoundingBox.Overlaps(Player.BoundingBox))
                {
                    if (Player.HasInvulnerabilityPowerup || Player.IsGodMode)
                    {
                        // Active shield/god mode absorbs enemy fire safely
                        Projectiles[i].IsActive = false;
                    }
                    else if (Player.InvulnerabilityTimer <= 0)
                    {
                        Player.TakeDamage(Projectiles[i].Damage);
                        Projectiles[i].IsActive = false;
                        if (Player.LastHitAbsorbedByArmor)
                        {
                            Player.LastHitAbsorbedByArmor = false;
                            ShowNotification("ARMOR DEFLECTED HIT! POWERUPS SAVED", 1.8f, EgaColorIndex.BrightCyan);
                        }
                        if (Player.Health <= 0)
                        {
                            EnterGameOver("BLASTED BY ENEMY FIRE!");
                            return;
                        }
                    }
                }
            }
        }

        // 4. Update Monsters & Check Overlaps
        for (int i = 0; i < Monsters.Length; i++)
        {
            if (!Monsters[i].IsActive) continue;

            Monsters[i].Update(
                dt,
                Grid,
                Player.Position,
                out bool wantsShoot,
                out var shootPos,
                out var shootVel,
                out int shootDmg,
                isGravityMode: !CurrentTheme.ZeroGravity && !Player.IsFlying,
                heavyGuardMeleeOnly: CurrentTheme.HeavyGuardMeleeOnly,
                aggressiveShooters: !IsDemoMode);
            if (wantsShoot)
            {
                SpawnProjectile(shootPos, shootVel, shootDmg, fromPlayer: false);
                TriggerAudio(AudioEvent.MonsterShoot);
            }

            // Monster touch vs Player
            if (Monsters[i].BoundingBox.Overlaps(Player.BoundingBox) && Player.InvulnerabilityTimer <= 0 && !Player.HasInvulnerabilityPowerup)
            {
                Player.TakeDamage(Monsters[i].TouchDamage);
                if (Player.LastHitAbsorbedByArmor)
                {
                    Player.LastHitAbsorbedByArmor = false;
                    ShowNotification("ARMOR DEFLECTED HIT! POWERUPS SAVED", 1.8f, EgaColorIndex.BrightCyan);
                }
                // Recoil knockback
                Player.Velocity.X = (Player.Position.X < Monsters[i].Position.X) ? -130.0f : 130.0f;
                Player.Velocity.Y = -140.0f;
                if (Player.Health <= 0)
                {
                    EnterGameOver("DEFEATED BY A MONSTER!");
                    return;
                }
            }
        }

        // 4b. Update Active Stage Boss & Multi-Directional Attacks
        if (ActiveBoss.IsActive)
        {
            Span<Vector2f> bossShotPositions = stackalloc Vector2f[5];
            Span<Vector2f> bossShotVelocities = stackalloc Vector2f[5];
            int shotsFired = ActiveBoss.Update(
                dt,
                Player.Position,
                Camera.X,
                Camera.ViewportWidth,
                bossShotPositions,
                bossShotVelocities,
                Camera.Y,
                Camera.ViewportHeight);

            if (shotsFired > 0)
            {
                for (int s = 0; s < shotsFired; s++)
                {
                    SpawnProjectile(bossShotPositions[s], bossShotVelocities[s], damage: 1, fromPlayer: false, piercing: false, isBossShot: true);
                }
                TriggerAudio(AudioEvent.MonsterShoot);
            }

            if (ActiveBoss.TouchHitbox.Overlaps(Player.BoundingBox) && Player.InvulnerabilityTimer <= 0 && !Player.HasInvulnerabilityPowerup)
            {
                Player.TakeDamage(2);
                if (Player.LastHitAbsorbedByArmor)
                {
                    Player.LastHitAbsorbedByArmor = false;
                    ShowNotification("ARMOR DEFLECTED BOSS HIT!", 1.8f, EgaColorIndex.BrightCyan);
                }
                float bossMidX = ActiveBoss.Position.X + ActiveBoss.Width * 0.5f;
                Player.Velocity.X = (Player.Position.X < bossMidX) ? -170.0f : 140.0f;
                Player.Velocity.Y = -120.0f;
                if (Player.Health <= 0)
                {
                    EnterGameOver("CRUSHED BY BOSS MONSTER!");
                    return;
                }
            }
        }

        // 5. Update active monster death animation effects
        for (int i = 0; i < DeathEffects.Length; i++)
        {
            if (DeathEffects[i].IsActive)
            {
                DeathEffects[i].Timer += dt;
                if (DeathEffects[i].Timer >= DeathEffects[i].Duration)
                {
                    DeathEffects[i].IsActive = false;
                }
            }
        }

        // Sync metamorphosis immediately after combat/pickup health changes (e.g., damage 8->7 or MedKit heal 7->8)
        SyncThemeMetamorphosis(triggerTransitionAnimation: true);
    }

    public const float MagnetPullRadius = 104.0f;

    private string GetPiercingNotification() => CurrentThemeIndex switch
    {
        1 => "PIERCING ARROWS! 2X DMG & PIERCES ALL",
        2 => "SONIC TORPEDO! 2X DMG & PIERCES ALL",
        3 => "PIERCING PLASMA! 2X DMG & PIERCES ALL",
        4 => "PIERCING ICICLES! 2X DMG & PIERCES ALL",
        5 => "PIERCING THORN-LEAF! 2X DMG & PIERCES",
        _ => "PIERCING LASER! 2X DMG & PIERCES ALL"
    };

    private string GetSpreadNotification() => CurrentThemeIndex switch
    {
        1 => "TRIPLE BOW SPREAD! 3-WAY ARROWS",
        2 => "TRIDENT SPREAD! 3-WAY HARPOONS",
        3 => "TRIPLE PLASMA FAN! 3-WAY LASERS",
        4 => "FROST SPREAD! 3-WAY SNOWBALL FAN",
        5 => "LEAF CYCLONE! 3-WAY LEAF SPREAD",
        _ => "SPREAD BLASTER! 3-WAY SMART FAN"
    };

    private string GetMagnetNotification() => CurrentThemeIndex == 2
        ? "CURRENT MAGNET! PULLS NEARBY LOOT"
        : "TRACTOR BEAM! PULLS NEARBY LOOT";

    private string GetChargeItemName() => CurrentThemeIndex switch
    {
        1 => "GOLDEN ACORN",
        2 => "GLOWING PEARL",
        3 => "PLASMA CELL",
        4 => "ICE CRYSTAL",
        5 => "NECTAR DROP",
        _ => "ATOMIC CELL"
    };

    private string GetArmorItemName() => CurrentThemeIndex switch
    {
        1 => "OAK SHIELD",
        2 => "NAUTILUS SHELL",
        3 => "DEFLECTOR RING",
        4 => "FROST CLOAK",
        5 => "CARAPACE SHIELD",
        _ => "KEVLAR ARMOR"
    };

    private string GetRelicItemName() => CurrentThemeIndex switch
    {
        1 => "SUNBURST RELIC",
        2 => "SHOCKWAVE URCHIN",
        3 => "NOVA BOMB",
        4 => "AURORA STAR",
        5 => "POLLEN NOVA",
        _ => "EMP CORE"
    };

    private void AddEnergyCharge(int delta, string itemName)
    {
        Player.EnergyCharge += delta;
        if (Player.EnergyCharge >= PlayerEntity.EnergyChargeTarget)
        {
            Player.EnergyCharge -= PlayerEntity.EnergyChargeTarget;
            if (Player.Health < PlayerEntity.MaxHealth)
            {
                Player.Health = Math.Min(PlayerEntity.MaxHealth, Player.Health + 1);
                ShowNotification($"{itemName} FULL! +1 HP RESTORED", 2.2f, EgaColorIndex.BrightGreen);
            }
            else
            {
                Player.InvulnerabilityPowerupTimer += 5.0f;
                ShowNotification($"{itemName} OVERCHARGE! +5s SHIELD", 2.4f, EgaColorIndex.Yellow);
            }
        }
        else
        {
            ShowNotification($"{itemName} ({Player.EnergyCharge}/{PlayerEntity.EnergyChargeTarget})", 1.3f, EgaColorIndex.BrightCyan);
        }
    }

    private void TriggerRelicShockwave(Vector2f center)
    {
        ShockwaveOrigin = center;
        ShockwaveTimer = ShockwaveDuration;
        TriggerAudio(AudioEvent.NovaBlast);

        const float monsterBlastRadius = 260.0f; // Full visible 320x184 viewport wipe
        const float bossBlastRadius = 220.0f;
        const int crateBlastTileRadius = 6;
        int ts = PhysicsConstants.TileSize;

        // 1. Blast all nearby shootable crates
        int centerCol = (int)MathF.Floor(center.X / ts);
        int centerRow = (int)MathF.Floor(center.Y / ts);
        for (int r = centerRow - crateBlastTileRadius; r <= centerRow + crateBlastTileRadius; r++)
        {
            for (int c = centerCol - crateBlastTileRadius; c <= centerCol + crateBlastTileRadius; c++)
            {
                if (Grid.GetTile(c, r) == TileType.Crate)
                {
                    float dx = (c * ts + 8f) - center.X;
                    float dy = (r * ts + 8f) - center.Y;
                    if (dx * dx + dy * dy <= 96f * 96f)
                    {
                        DestroyCrate(c, r);
                    }
                }
            }
        }

        // 2. Wipe all regular monsters within 160px radius
        int kills = 0;
        for (int m = 0; m < Monsters.Length; m++)
        {
            if (!Monsters[m].IsActive) continue;
            float mx = Monsters[m].Position.X + Monsters[m].Width * 0.5f;
            float my = Monsters[m].Position.Y + Monsters[m].Height * 0.5f;
            float dx = mx - center.X;
            float dy = my - center.Y;
            if (dx * dx + dy * dy <= monsterBlastRadius * monsterBlastRadius)
            {
                Monsters[m].IsActive = false;
                OnMonsterKilled(Monsters[m]);
                kills++;
            }
        }

        // 2b. Space Shmup Nova smart-bomb bonus: shatter meteors & wipe enemy bullets!
        if (IsSpaceShmupActive)
        {
            kills += TriggerSpaceShmupNovaExtras();
        }

        // 3. Deal heavy shockwave damage to an active nearby Stage Boss
        bool hitBoss = false;
        if (ActiveBoss.IsActive)
        {
            float bx = ActiveBoss.Position.X + ActiveBoss.Width * 0.5f;
            float by = ActiveBoss.Position.Y + ActiveBoss.Height * 0.5f;
            float dx = bx - center.X;
            float dy = by - center.Y;
            if (dx * dx + dy * dy <= bossBlastRadius * bossBlastRadius)
            {
                hitBoss = true;
                ActiveBoss.TakeDamage(8);
                if (!ActiveBoss.IsActive)
                {
                    OnBossDefeated();
                }
            }
        }

        string relicName = GetRelicItemName();
        if (kills > 0 || hitBoss)
        {
            TriggerAudio(AudioEvent.MonsterDie);
            string detail = hitBoss
                ? (kills > 0 ? $"BOSS -8 HP & {kills} FOES!" : "BOSS HIT -8 HP!")
                : $"{kills} FOES BLASTED!";
            ShowNotification($"{relicName}! {detail}", 2.4f, EgaColorIndex.Yellow);
            return;
        }

        // 4. Quiet vault fallback: grant a missing powerup upgrade so a rare relic is NEVER wasted!
        if (!Player.HasSpreadShot)
        {
            Player.HasSpreadShot = true;
            ShowNotification($"{relicName}: SPREAD SHOT!", 2.5f, EgaColorIndex.Yellow);
        }
        else if (!Player.HasPiercingPlasma)
        {
            Player.HasPiercingPlasma = true;
            ShowNotification($"{relicName}: 2X PIERCING!", 2.5f, EgaColorIndex.BrightCyan);
        }
        else if (!Player.HasRapidFire)
        {
            Player.HasRapidFire = true;
            ShowNotification($"{relicName}: RAPID FIRE!", 2.5f, EgaColorIndex.BrightRed);
        }
        else if (!CurrentTheme.ZeroGravity && !Player.HasHighJumpBoots)
        {
            Player.HasHighJumpBoots = true;
            ShowNotification($"{relicName}: HIGH JUMP BOOTS!", 2.5f, EgaColorIndex.BrightCyan);
        }
        else if (CurrentTheme.ZeroGravity && !Player.HasItemMagnet)
        {
            Player.HasItemMagnet = true;
            ShowNotification($"{relicName}: {GetMagnetNotification()}", 2.5f, EgaColorIndex.BrightCyan);
        }
        else if (Player.ArmorPips < PlayerEntity.MaxArmorPips)
        {
            Player.ArmorPips++;
            ShowNotification($"{relicName}: +1 ARMOR PIP!", 2.2f, EgaColorIndex.BrightCyan);
        }
        else
        {
            Player.InvulnerabilityPowerupTimer += 5.0f;
            ShowNotification($"{relicName}: +5s SHIELD SURGE!", 2.4f, EgaColorIndex.Yellow);
        }
    }

    private void CheckAndTriggerStageBoss()
    {
        if (!CurrentTheme.HasBossEncounters || ActiveBoss.IsActive) return;

        if (ActiveMaze != null)
        {
            if (ActiveMaze.BossSpawned || ActiveMaze.BossDefeated) return;
            if (!ActiveMaze.IsInsideBossChamber(Player.Position)) return;

            ActiveMaze.BossSpawned = true;
            var ch = ActiveMaze.BossChamber;
            var mazeBossSpr = CurrentTheme.Assets.BossSprites![0];
            ActiveBoss.SpawnInMazeChamber(
                CurrentStage,
                ch.LeftPx,
                ch.RightPx,
                ch.FloorPx,
                mazeBossSpr.Width,
                mazeBossSpr.Height,
                isFloating: CurrentTheme.ZeroGravity,
                muzzleOffsetX: CurrentTheme.Assets.BossMuzzleOffsetX,
                muzzleOffsetY: CurrentTheme.Assets.BossMuzzleOffsetY,
                spawnOnRightSide: ch.EntranceOnLeft);

            ShowNotification($"DEFEAT BOSS MONSTER TO FINISH STAGE {CurrentStage}", 3.2f, EgaColorIndex.Yellow);
            TriggerAudio(AudioEvent.BossAppear);
            return;
        }

        float triggerX = GetBossTriggerX(CurrentStage);
        if (Player.Position.X < triggerX) return;

        int arenaChunk = WorldGenerator.GetBossArenaStartChunk(CurrentStage);
        var bossSpr = CurrentTheme.Assets.BossSprites![0];
        ActiveBoss.Spawn(
            CurrentStage,
            arenaChunk,
            bossSpr.Width,
            bossSpr.Height,
            isFloating: CurrentTheme.ZeroGravity,
            muzzleOffsetX: CurrentTheme.Assets.BossMuzzleOffsetX,
            muzzleOffsetY: CurrentTheme.Assets.BossMuzzleOffsetY);

        // Clear any stray regular enemies inside the boss arena bounds
        for (int i = 0; i < Monsters.Length; i++)
        {
            if (Monsters[i].IsActive && Monsters[i].Position.X >= ActiveBoss.ArenaLeftX && Monsters[i].Position.X <= ActiveBoss.ArenaRightX)
            {
                Monsters[i].IsActive = false;
            }
        }

        ShowNotification($"DEFEAT BOSS MONSTER TO FINISH STAGE {CurrentStage}", 3.2f, EgaColorIndex.Yellow);
        TriggerAudio(AudioEvent.BossAppear);
    }

    private void OnBossDefeated()
    {
        int clearedStage = CurrentStage;
        int reward = 5000 * clearedStage;
        Player.Score += reward;
        CurrentStage++;

        TriggerAudio(AudioEvent.BossDefeated | AudioEvent.MonsterDie);

        // Dramatic multi-burst explosion across the defeated giant (~80% screen height) boss body
        for (int k = 0; k < 9; k++)
        {
            float ox = (k % 3) * (ActiveBoss.Width * 0.36f);
            float oy = (k / 3) * (ActiveBoss.Height * 0.34f);
            SpawnDeathEffect(MonsterType.HeavyGuard,
                new Vector2f(ActiveBoss.Position.X + ox, ActiveBoss.Position.Y + oy),
                28.0f, 28.0f, ActiveBoss.Facing);
        }

        // Guaranteed victory reward drops (MedKit + bonus combat powerup)
        float dropY = IsSpaceShmupActive ? 84.0f : (ActiveBoss.FloorY - 14.0f);
        float dropX = ActiveBoss.Position.X + ActiveBoss.Width * 0.3f;
        ForceSpawnPickup(PickupType.MedKit, new Vector2f(dropX, dropY));
        PickupType bonusType = !Player.HasSpreadShot
            ? PickupType.SpreadShot
            : (!Player.HasRapidFire ? PickupType.RapidFire : PickupType.PiercingPlasma);
        ForceSpawnPickup(bonusType, new Vector2f(dropX + 20.0f, dropY));

        ShowNotification($"STAGE {clearedStage} COMPLETE! +{reward} PTS", 3.2f, EgaColorIndex.BrightGreen);

        if (ActiveMaze != null)
        {
            ActiveMaze.BossDefeated = true;
            // Persist next stage checkpoint immediately so closing the tab during celebration still resumes on the new stage!
            SaveCurrentThemeStageCheckpoint(CurrentStage, Player.Score);
            StageClearTransitionTimer = 3.5f;
        }
        else if (IsSpaceShmupActive)
        {
            SaveCurrentThemeStageCheckpoint(CurrentStage, Player.Score);
            StageClearTransitionTimer = 3.2f;
        }
    }

    private void ForceSpawnPickup(PickupType type, Vector2f pos)
    {
        int targetIndex = -1;
        for (int i = 0; i < Pickups.Length; i++)
        {
            if (!Pickups[i].IsActive)
            {
                targetIndex = i;
                break;
            }
        }
        if (targetIndex < 0) targetIndex = 0;
        Pickups[targetIndex].Spawn(type, pos);
    }

    private void UpdatePickups(float dt)
    {
        bool magnetActive = Player.HasItemMagnet && CurrentTheme.ZeroGravity;
        var pBox = Player.BoundingBox;
        float playerCx = pBox.X + pBox.Width * 0.5f;
        float playerCy = pBox.Y + pBox.Height * 0.5f;

        for (int i = 0; i < Pickups.Length; i++)
        {
            if (!Pickups[i].IsActive) continue;
            Pickups[i].Update(dt);

            // Zero-G Item Magnet / Tractor Beam: smoothly pull nearby gems, medkits & powerups straight toward the player
            if (magnetActive)
            {
                float itemCx = Pickups[i].Position.X + PickupItem.Width * 0.5f;
                float itemCy = Pickups[i].Position.Y + PickupItem.Height * 0.5f;
                float dx = playerCx - itemCx;
                float dy = playerCy - itemCy;
                float distSq = dx * dx + dy * dy;
                if (distSq > 0.01f && distSq <= MagnetPullRadius * MagnetPullRadius)
                {
                    float dist = MathF.Sqrt(distSq);
                    float pullSpeed = 160.0f + (1.0f - dist / MagnetPullRadius) * 140.0f;
                    float step = MathF.Min(dist, pullSpeed * dt);
                    Pickups[i].Position.X += (dx / dist) * step;
                    Pickups[i].Position.Y += (dy / dist) * step;
                }
            }

            if (Pickups[i].BoundingBox.Overlaps(Player.BoundingBox))
            {
                Pickups[i].IsActive = false;
                if (ActiveMaze != null && Pickups[i].MazeSpawnIndex >= 0 && Pickups[i].MazeSpawnIndex < ActiveMaze.PickupSpawns.Count)
                {
                    var sp = ActiveMaze.PickupSpawns[Pickups[i].MazeSpawnIndex];
                    sp.Collected = true;
                    ActiveMaze.PickupSpawns[Pickups[i].MazeSpawnIndex] = sp;
                    _activeMazePickupIndices.Remove(Pickups[i].MazeSpawnIndex);
                }
                TriggerAudio(AudioEvent.Pickup);
                switch (Pickups[i].Type)
                {
                    case PickupType.BlueGem:
                        Player.Score += 100;
                        AddEnergyCharge(1, GetChargeItemName());
                        break;
                    case PickupType.RedRuby:
                        Player.Score += 250;
                        if (Player.ArmorPips < PlayerEntity.MaxArmorPips)
                        {
                            Player.ArmorPips++;
                            ShowNotification($"{GetArmorItemName()}! ARMOR {Player.ArmorPips}/{PlayerEntity.MaxArmorPips}", 2.2f, EgaColorIndex.BrightCyan);
                        }
                        else
                        {
                            AddEnergyCharge(2, GetArmorItemName());
                        }
                        break;
                    case PickupType.GoldCartridge:
                        Player.Score += 500;
                        Player.ScreenNukeCharges = Math.Min(PlayerEntity.MaxScreenNukeCharges, Player.ScreenNukeCharges + 1);
                        ShowNotification($"{GetRelicItemName()}! PRESS [Z] ({Player.ScreenNukeCharges} READY)", 2.5f, EgaColorIndex.Yellow);
                        break;
                    case PickupType.MedKit:
                        Player.Health = Math.Min(PlayerEntity.MaxHealth, Player.Health + 1);
                        ShowNotification("FIRST AID! +1 HEALTH RESTORED", 2.0f, EgaColorIndex.BrightWhite);
                        break;
                    case PickupType.RapidFire:
                        Player.HasRapidFire = true;
                        ShowNotification("RAPID FIRE! HOLD SHOOT BUTTON", 2.5f, EgaColorIndex.BrightRed);
                        break;
                    case PickupType.HighJumpBoots:
                        if (CurrentTheme.ZeroGravity)
                        {
                            Player.HasItemMagnet = true;
                            ShowNotification(GetMagnetNotification(), 2.5f, EgaColorIndex.BrightCyan);
                        }
                        else
                        {
                            Player.HasHighJumpBoots = true;
                            ShowNotification("HIGH JUMP BOOTS! LEAP HIGHER", 2.5f, EgaColorIndex.BrightCyan);
                        }
                        break;
                    case PickupType.ItemMagnet:
                        if (CurrentTheme.ZeroGravity)
                        {
                            Player.HasItemMagnet = true;
                            ShowNotification(GetMagnetNotification(), 2.5f, EgaColorIndex.BrightCyan);
                        }
                        else
                        {
                            Player.HasHighJumpBoots = true;
                            ShowNotification("HIGH JUMP BOOTS! LEAP HIGHER", 2.5f, EgaColorIndex.BrightCyan);
                        }
                        break;
                    case PickupType.PiercingPlasma:
                    case PickupType.SpeedDash:
                        Player.HasPiercingPlasma = true;
                        ShowNotification(GetPiercingNotification(), 2.5f, EgaColorIndex.BrightCyan);
                        break;
                    case PickupType.SpreadShot:
                        Player.HasSpreadShot = true;
                        ShowNotification(GetSpreadNotification(), 2.5f, EgaColorIndex.Yellow);
                        break;
                    case PickupType.KeycardRed:
                        Player.HasRedKeycard = true;
                        Player.Score += 500;
                        ShowNotification("RED KEYCARD ACQUIRED!", 2.5f, EgaColorIndex.BrightRed);
                        break;
                    case PickupType.KeycardGreen:
                        Player.HasGreenKeycard = true;
                        Player.Score += 750;
                        ShowNotification("GREEN KEYCARD ACQUIRED!", 2.5f, EgaColorIndex.BrightGreen);
                        break;
                    case PickupType.KeycardBlue:
                        Player.HasBlueKeycard = true;
                        Player.Score += 1000;
                        ShowNotification("BLUE KEYCARD! BOSS HANGAR UNLOCKED", 2.8f, EgaColorIndex.BrightCyan);
                        break;
                    case PickupType.Invulnerability:
                        bool wasAlreadyActive = Player.InvulnerabilityPowerupTimer > 0.0f;
                        Player.InvulnerabilityPowerupTimer += PlayerEntity.InvulnerabilityPowerupDuration;
                        int totalSecs = (int)MathF.Ceiling(Player.InvulnerabilityPowerupTimer);
                        if (wasAlreadyActive)
                        {
                            ShowNotification($"INVULNERABILITY! +10S FORCEFIELD ({totalSecs}S TOTAL)", 2.5f, EgaColorIndex.BrightRed);
                        }
                        else
                        {
                            ShowNotification("INVULNERABILITY! 10S FORCEFIELD SHIELD", 2.5f, EgaColorIndex.BrightRed);
                        }
                        break;
                }
            }
        }
    }

    private void ResolveProjectileVsProjectileCollisions(float dt)
    {
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (!Projectiles[i].IsActive || Projectiles[i].IsBossShot) continue;
            AABB boxA = GetSweptProjectileBox(in Projectiles[i], dt);

            for (int j = i + 1; j < Projectiles.Length; j++)
            {
                if (!Projectiles[j].IsActive || Projectiles[j].IsBossShot) continue;
                // Player's own bullets (e.g. 3-way Spread Shot fan) never cancel each other out
                if (Projectiles[i].FromPlayer && Projectiles[j].FromPlayer) continue;

                bool opposingTeams = Projectiles[i].FromPlayer != Projectiles[j].FromPlayer;
                bool differingTrajectories =
                    MathF.Abs(Projectiles[i].Velocity.X - Projectiles[j].Velocity.X) > 1.0f ||
                    MathF.Abs(Projectiles[i].Velocity.Y - Projectiles[j].Velocity.Y) > 1.0f;

                if (!opposingTeams && !differingTrajectories) continue;

                AABB boxB = GetSweptProjectileBox(in Projectiles[j], dt);
                if (boxA.Overlaps(boxB))
                {
                    Projectiles[i].IsActive = false;
                    Projectiles[j].IsActive = false;
                    break;
                }
            }
        }
    }

    private static AABB GetSweptProjectileBox(in Projectile p, float dt)
    {
        float prevX = p.Position.X - p.Velocity.X * dt;
        float prevY = p.Position.Y - p.Velocity.Y * dt;
        float minX = MathF.Min(prevX, p.Position.X);
        float maxX = MathF.Max(prevX, p.Position.X) + Projectile.Width;
        float minY = MathF.Min(prevY, p.Position.Y);
        float maxY = MathF.Max(prevY, p.Position.Y) + Projectile.Height;
        return new AABB(minX, minY, maxX - minX, maxY - minY);
    }

    public void Render()
    {
        // 1. Theme Background
        CurrentTheme.DrawBackground(FrameBuffer, Camera);

        // 2. Visible Tiles inside 320x184 viewport (skipped in Space Shmup open-space mode)
        if (!IsSpaceShmupActive)
        {
            int minCol = (int)MathF.Floor(Camera.X / PhysicsConstants.TileSize);
            int maxCol = (int)MathF.Ceiling((Camera.X + Camera.ViewportWidth) / PhysicsConstants.TileSize);
            int minRow = (int)MathF.Floor(Camera.Y / PhysicsConstants.TileSize);
            int maxRow = (int)MathF.Ceiling((Camera.Y + Camera.ViewportHeight) / PhysicsConstants.TileSize);

            for (int r = minRow; r <= maxRow; r++)
            {
                for (int c = minCol; c <= maxCol; c++)
                {
                    TileType type = Grid.GetTile(c, r);
                    if (type != TileType.Empty)
                    {
                        int screenX = Camera.WorldToScreenX(c * PhysicsConstants.TileSize);
                        int screenY = Camera.WorldToScreenY(r * PhysicsConstants.TileSize);
                        CurrentTheme.DrawTile(FrameBuffer, type, screenX, screenY, c, r);
                        if (type == TileType.Crate && _crateContents.TryGetValue((c, r), out var crateLootType))
                        {
                            GameRenderer.DrawCrateLootOverlay(FrameBuffer, CurrentTheme.Assets, crateLootType, screenX, screenY, Player.AnimTimer);
                        }
                    }
                }
            }
        }
        else
        {
            // 2b. Space Shmup Drifting Meteors & Asteroids
            for (int i = 0; i < Meteors.Length; i++)
            {
                if (Meteors[i].IsActive)
                {
                    int mx = Camera.WorldToScreenX(Meteors[i].Position.X);
                    int my = Camera.WorldToScreenY(Meteors[i].Position.Y);
                    GameRenderer.DrawMeteor(FrameBuffer, CurrentTheme.Assets, in Meteors[i], mx, my);
                }
            }
        }

        // 3. Collectible Pickups
        for (int i = 0; i < Pickups.Length; i++)
        {
            if (Pickups[i].IsActive)
            {
                int sx = Camera.WorldToScreenX(Pickups[i].Position.X);
                int sy = Camera.WorldToScreenY(Pickups[i].Position.Y);
                CurrentTheme.DrawPickup(FrameBuffer, in Pickups[i], sx, sy);
            }
        }

        // 4. Monsters & Active Stage Boss
        for (int i = 0; i < Monsters.Length; i++)
        {
            if (Monsters[i].IsActive)
            {
                int sx = Camera.WorldToScreenX(Monsters[i].Position.X);
                int sy = Camera.WorldToScreenY(Monsters[i].Position.Y);
                CurrentTheme.DrawMonster(FrameBuffer, Monsters[i], sx, sy);
            }
        }
        if (ActiveBoss.IsActive)
        {
            GameRenderer.DrawBoss(FrameBuffer, CurrentTheme.Assets, ActiveBoss, Camera);
        }

        // 4b. Monster Death Animations
        for (int i = 0; i < DeathEffects.Length; i++)
        {
            if (DeathEffects[i].IsActive)
            {
                int sx = Camera.WorldToScreenX(DeathEffects[i].Position.X);
                int sy = Camera.WorldToScreenY(DeathEffects[i].Position.Y);
                CurrentTheme.DrawDeathEffect(FrameBuffer, DeathEffects[i], sx, sy);
            }
        }

        // 5. Player Sprite
        int playerSx = Camera.WorldToScreenX(Player.Position.X);
        int playerSy = Camera.WorldToScreenY(Player.Position.Y);
        CurrentTheme.DrawPlayer(FrameBuffer, Player, playerSx, playerSy);

        // 6. Projectiles & Expanding Shockwave Ring FX
        for (int i = 0; i < Projectiles.Length; i++)
        {
            if (Projectiles[i].IsActive)
            {
                int sx = Camera.WorldToScreenX(Projectiles[i].Position.X);
                int sy = Camera.WorldToScreenY(Projectiles[i].Position.Y);
                CurrentTheme.DrawProjectile(FrameBuffer, in Projectiles[i], sx, sy);
            }
        }
        if (ShockwaveTimer > 0f)
        {
            GameRenderer.DrawShockwave(FrameBuffer, Camera, ShockwaveOrigin, ShockwaveTimer, ShockwaveDuration);
        }

        // 7. Top HUD (minimize invincibility counter to right side whenever a notification banner is active)
        bool hasActiveNotification = ActiveNotification.Timer > 0f && !string.IsNullOrEmpty(ActiveNotification.Text);
        int notificationBannerW = hasActiveNotification ? Math.Min(310, ActiveNotification.Text.Length * 8 + 16) : 0;
        int notificationBannerX = hasActiveNotification ? (320 - notificationBannerW) / 2 : 0;
        int notificationRightEdge = hasActiveNotification ? (notificationBannerX + notificationBannerW) : 0;
        GameRenderer.DrawHud(FrameBuffer, CurrentTheme.Assets, Player, CurrentSeed, Fps, hasActiveNotification, notificationRightEdge);
        if (IsMazeModeActive)
        {
            GameRenderer.DrawMazeStageHud(FrameBuffer, Player, CurrentStage, hasActiveNotification);
        }
        else if (IsSpaceShmupActive)
        {
            GameRenderer.DrawSpaceShmupHud(FrameBuffer, Player, CurrentStage, SpaceStageProgress, SpaceBossSpawned, hasActiveNotification);
        }

        if (IsDemoMode)
        {
            // Draw [DEMO] badge on top status bar
            FrameBuffer.FillRect(280, 2, 36, 12, EgaColorIndex.Black);
            FrameBuffer.DrawRect(280, 2, 36, 12, EgaColorIndex.BrightGreen);
            FrameBuffer.DrawText(284, 4, "DEMO", EgaColorIndex.BrightGreen);

            if (AutoPilot.IsConfirmationOpen)
            {
                FrameBuffer.DrawBeveledBox(54, 60, 212, 60, EgaPalette.GetRgba(EgaColorIndex.Black),
                    EgaPalette.GetRgba(EgaColorIndex.Yellow), EgaPalette.GetRgba(EgaColorIndex.Brown));
                const string promptTitle = "EXIT DEMO MODE?";
                FrameBuffer.DrawText((320 - promptTitle.Length * 8) / 2, 72, promptTitle, EgaColorIndex.Yellow);
                const string optionsLine = "[Y] EXIT   [N] CONTINUE";
                FrameBuffer.DrawText((320 - optionsLine.Length * 8) / 2, 94, optionsLine, EgaColorIndex.BrightCyan);
            }
            else if (AutoPilot.CountdownTimer > 0f)
            {
                int secondsLeft = (int)MathF.Ceiling(AutoPilot.CountdownTimer);
                FrameBuffer.DrawBeveledBox(40, 52, 240, 68, EgaPalette.GetRgba(EgaColorIndex.Black),
                    EgaPalette.GetRgba(EgaColorIndex.BrightCyan), EgaPalette.GetRgba(EgaColorIndex.Cyan));
                string levelText = $"DEMO MODE: LEVEL {CurrentSeed.ToUpperInvariant()}";
                FrameBuffer.DrawText((320 - levelText.Length * 8) / 2, 60, levelText, EgaColorIndex.BrightGreen);
                string countText = $"STARTING IN {secondsLeft}...";
                FrameBuffer.DrawText((320 - countText.Length * 8) / 2, 78, countText, EgaColorIndex.BrightCyan);
                const string cancelHint = "PRESS ANY KEY TO CANCEL";
                FrameBuffer.DrawText((320 - cancelHint.Length * 8) / 2, 96, cancelHint, EgaColorIndex.Yellow);
            }
        }

        // 8. On-Screen Powerup / Pickup Notification Banner
        if (ActiveNotification.Timer > 0f && !string.IsNullOrEmpty(ActiveNotification.Text))
        {
            int textLen = ActiveNotification.Text.Length;
            int bannerW = Math.Min(310, textLen * 8 + 16);
            int bannerX = (320 - bannerW) / 2;
            int bannerY = 20; // Below top status bar
            FrameBuffer.FillRect(bannerX, bannerY, bannerW, 14, EgaColorIndex.Black);
            FrameBuffer.DrawRect(bannerX, bannerY, bannerW, 14, ActiveNotification.Color);
            FrameBuffer.DrawText(bannerX + 8, bannerY + 3, ActiveNotification.Text, ActiveNotification.Color);
        }

        // 8b. Temporary Stage Boss HP Bar (shown only while actively engaged with boss on screen)
        if (ActiveBoss.IsActive && ActiveBoss.IsEngagedOnScreen)
        {
            GameRenderer.DrawBossHealthBar(FrameBuffer, CurrentTheme.Assets, ActiveBoss);
        }

        // 9. Game Over / Stage Clear / Cheat Guide / Pause Overlays
        // Wait for Duke's 4-frame dying sequence to finish before popping the Game Over dialog!
        if (IsGameOver && DeathSequenceTimer <= 0f)
        {
            FrameBuffer.DrawBeveledBox(44, 48, 232, 104, EgaPalette.GetRgba(EgaColorIndex.Black),
                EgaPalette.GetRgba(EgaColorIndex.BrightRed), EgaPalette.GetRgba(EgaColorIndex.Red));

            const string title = "* GAME OVER - YOU DIED *";
            FrameBuffer.DrawText((320 - title.Length * 8) / 2, 56, title, EgaColorIndex.BrightRed);

            string playerLine = $"PLAYER: {(IsDemoMode ? "DEMO-BOT" : PlayerName.ToUpperInvariant())}";
            FrameBuffer.DrawText((320 - playerLine.Length * 8) / 2, 72, playerLine, EgaColorIndex.BrightWhite);

            string cause = string.IsNullOrEmpty(DeathMessage) ? "OUT OF HEALTH!" : DeathMessage;
            FrameBuffer.DrawText((320 - cause.Length * 8) / 2, 88, cause, EgaColorIndex.Yellow);

            string scoreLine = $"FINAL SCORE: {Player.Score:D6}";
            FrameBuffer.DrawText((320 - scoreLine.Length * 8) / 2, 104, scoreLine, EgaColorIndex.BrightGreen);

            string prompt = (IsMazeModeActive || IsSpaceShmupActive) && CurrentStage > 1
                ? $"PRESS ANY KEY TO RETRY STAGE {CurrentStage}"
                : "PRESS ANY KEY TO RESPAWN";
            FrameBuffer.DrawText((320 - prompt.Length * 8) / 2, 126, prompt, EgaColorIndex.BrightCyan);
        }
        else if (StageClearTransitionTimer > 0f)
        {
            FrameBuffer.DrawBeveledBox(36, 54, 248, 86, EgaPalette.GetRgba(EgaColorIndex.Black),
                EgaPalette.GetRgba(EgaColorIndex.BrightGreen), EgaPalette.GetRgba(EgaColorIndex.Green));
            string clearTitle = $"* STAGE {Math.Max(1, CurrentStage - 1)} CLEARED! *";
            FrameBuffer.DrawText((320 - clearTitle.Length * 8) / 2, 66, clearTitle, EgaColorIndex.BrightGreen);
            string nextStageLine = IsSpaceShmupActive
                ? $"LAUNCHING STAGE {CurrentStage} SECTOR..."
                : $"GENERATING STAGE {CurrentStage} FORTRESS...";
            FrameBuffer.DrawText((320 - nextStageLine.Length * 8) / 2, 86, nextStageLine, EgaColorIndex.Yellow);
            string scoreLine = $"SCORE: {Player.Score:D6}   +2 HP BONUS";
            FrameBuffer.DrawText((320 - scoreLine.Length * 8) / 2, 102, scoreLine, EgaColorIndex.BrightWhite);
            const string continueLine = "PRESS [ENTER] TO CONTINUE";
            FrameBuffer.DrawText((320 - continueLine.Length * 8) / 2, 120, continueLine, EgaColorIndex.BrightCyan);
        }
        else if (IsCheatPopupOpen)
        {
            FrameBuffer.DrawBeveledBox(28, 28, 264, 144, EgaPalette.GetRgba(EgaColorIndex.Black),
                EgaPalette.GetRgba(EgaColorIndex.Yellow), EgaPalette.GetRgba(EgaColorIndex.Brown));

            const string cTitle = "* CHEAT MODE UNLOCKED *";
            FrameBuffer.DrawText((320 - cTitle.Length * 8) / 2, 36, cTitle, EgaColorIndex.Yellow);
            FrameBuffer.DrawText(40, 54, "[G] GOD MODE (INVULNERABLE)", EgaColorIndex.BrightCyan);
            FrameBuffer.DrawText(40, 68, "[F] FLY MODE (4-WAY FLIGHT)", EgaColorIndex.BrightCyan);
            FrameBuffer.DrawText(40, 82, "[N] NOCLIP (PASS WALLS)", EgaColorIndex.BrightCyan);
            FrameBuffer.DrawText(40, 96, "[U] ALL POWERUPS ACTIVE", EgaColorIndex.BrightGreen);
            FrameBuffer.DrawText(40, 110, "[H] FULL HEALTH RESTORE", EgaColorIndex.BrightRed);
            FrameBuffer.DrawText(40, 124, "[K] SCREEN NUKE (CLEAR FOES)", EgaColorIndex.BrightMagenta);

            const string cClose = "PRESS [ENTER] TO CONTINUE";
            FrameBuffer.DrawText((320 - cClose.Length * 8) / 2, 150, cClose, EgaColorIndex.BrightWhite);
        }
        else if (IsMinimapOpen && ActiveMaze != null)
        {
            GameRenderer.DrawMazeMinimap(FrameBuffer, ActiveMaze, Grid, Player, MinimapPulseTimer);
        }
        else if (IsPaused)
        {
            FrameBuffer.DrawBeveledBox(44, 71, 232, 40, EgaPalette.GetRgba(EgaColorIndex.Black),
                EgaPalette.GetRgba(EgaColorIndex.BrightWhite), EgaPalette.GetRgba(EgaColorIndex.DarkGray));
            const string pauseText = "* PAUSED *";
            FrameBuffer.DrawText((320 - pauseText.Length * 8) / 2, 80, pauseText, EgaColorIndex.Yellow);
            const string resumePrompt = "PRESS [P] OR TAP TO RESUME";
            FrameBuffer.DrawText((320 - resumePrompt.Length * 8) / 2, 94, resumePrompt, EgaColorIndex.BrightCyan);
        }
    }

    private float FindSafeAbyssBounceY(float playerX)
    {
        int ts = PhysicsConstants.TileSize;
        int minCol = (int)MathF.Floor((playerX + PlayerEntity.BoxOffset.X + 0.1f) / ts);
        int maxCol = (int)MathF.Floor((playerX + PlayerEntity.BoxOffset.X + PlayerEntity.BoxWidth - 0.1f) / ts);

        // Scan upward from row 19 toward open sky for 2 consecutive non-solid rows
        for (int feetRow = 19; feetRow >= 3; feetRow--)
        {
            bool clear = true;
            for (int c = minCol; c <= maxCol; c++)
            {
                if (AabbCollisionResolver.IsSolid(Grid.GetTile(c, feetRow)) ||
                    AabbCollisionResolver.IsSolid(Grid.GetTile(c, feetRow - 1)))
                {
                    clear = false;
                    break;
                }
            }
            if (clear)
            {
                return (feetRow + 1) * ts - PlayerEntity.BoxHeight - PlayerEntity.BoxOffset.Y - 1.0f;
            }
        }

        return 2 * ts;
    }
}
