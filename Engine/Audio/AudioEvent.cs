using System;

namespace JumpRunShoot.Engine.Audio;

/// <summary>
/// Bitmask flags representing sound effects to play in the current animation frame.
/// Enables zero-allocation C# to JS sound dispatch via a single integer.
/// </summary>
[Flags]
public enum AudioEvent : int
{
    None = 0,
    PlayerShoot = 1 << 0,     // 1: Snappy retro blaster zap/chirp
    PlayerStep = 1 << 1,      // 2: Walking footstep tap
    PlayerRunStep = 1 << 2,   // 4: Running footstep tap (accelerated cadence & higher pitch)
    PlayerJump = 1 << 3,      // 8: Springy ascending retro tone sweep
    MonsterShoot = 1 << 4,    // 16: Robotic enemy weapon discharge
    MonsterDie = 1 << 5,      // 32: Crunchy retro explosion / metallic disintegrator burst
    Pickup = 1 << 6,          // 64: High-frequency reward chime
    PlayerDamage = 1 << 7,    // 128: Harsh low-frequency damage buzz
    PlayerDie = 1 << 8,       // 256: Sad descending retro game-over melody

    // Specific monster death events for unique themed sound synthesis
    MonsterDiePatrolDroid = 1 << 9,   // 512: Patrol techbot / wild boar / sea urchin
    MonsterDieHoverDrone = 1 << 10,   // 1024: Hover drone / giant hornet / jellyfish
    MonsterDieCeilingTurret = 1 << 11, // 2048: Ceiling turret / canopy spider / barnacle
    MonsterDieMechaHound = 1 << 12,   // 4096: Mecha-hound / timber wolf / electric eel
    MonsterDieHeavyGuard = 1 << 13,   // 8192: Heavy guard / grizzly bear / megalodon

    // Stage Boss audio events
    BossAppear = 1 << 14,             // 16384: Dramatic boss entrance alarm/roar
    BossDefeated = 1 << 15,           // 32768: Epic stage-clear boss destruction fanfare

    // Revamped interactive environment & special weapon audio events
    LadderStep = 1 << 16,             // 65536: Metallic ladder rung climb/descend clank
    CrateBreak = 1 << 17,             // 131072: Wood/steel crate shatter crunch
    DoorUnlock = 1 << 18,             // 262144: Pneumatic security blast-door unlock hiss
    NovaBlast = 1 << 19               // 524288: Deep EMP/Nova screen-nuke shockwave
}
