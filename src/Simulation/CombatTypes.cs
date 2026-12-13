namespace PVZGodotZP.Simulation;

public enum GamePhase
{
    Playing,
    Won,
    Lost,
}

public enum ZombiePhase
{
    Walking,
    Eating,
    Vaulting,
    Dying,
}

/// <summary>Breakable shield state (newspaper: Reading -> Mad when the shield breaks).</summary>
public enum ZombieShieldState
{
    None,
    Reading,
    Mad,
}

public enum CoinMoveKind
{
    Sky,
    Plant,
}

public enum CoinState
{
    Falling,
    Idle,
}

/// <summary>Presentation-facing event kinds. Payload semantics are documented in SimCombat.</summary>
public enum SimEventType
{
    SunSpawned = 1,
    SunCollected = 2,
    PlantPlaced = 3,
    PlantRemoved = 4,
    ZombieSpawned = 5,
    Shoot = 6,
    Hit = 7,
    ZombieDied = 8,
    MowerTriggered = 9,
    WaveStarted = 10,
    HugeWave = 11,
    LevelWon = 12,
    LevelLost = 13,
    Explosion = 14,
    Chomp = 15,

    /// <summary>Shield destroyed. Source=zombie, A=zombie type index, B=row.</summary>
    ShieldBroken = 16,
}

/// <summary>
/// Shared combat constants for the 1.0.0.1051 baseline. Values marked TODO are approximations
/// that still need original-binary verification.
/// </summary>
public static class SimCombat
{
    // SeedType indices (stable, see plants.json).
    public const int SeedPeashooter = 0;
    public const int SeedSunflower = 1;
    public const int SeedCherryBomb = 2;
    public const int SeedWallNut = 3;
    public const int SeedPotatoMine = 4;
    public const int SeedSnowPea = 5;
    public const int SeedChomper = 6;
    public const int SeedRepeater = 7;
    public const int SeedPuffShroom = 8;

    // ZombieType indices (stable, see zombies.json).
    public const int ZombieNormal = 0;
    public const int ZombieFlag = 1;
    public const int ZombieCone = 2;
    public const int ZombiePoleVaulter = 3;
    public const int ZombieBucket = 4;
    public const int ZombieNewspaper = 5;

    public const int PeaDamage = 20;
    public const float PeaSpeed = 3.33f;
    public const int ProjectilePea = 0;
    public const int ProjectileSnowPea = 1;
    public const int ProjectilePuff = 2;

    public const int ChilledTicks = 1000;
    public const float ChilledSpeedFactor = 0.4f;

    public const int TicksBetweenEats = 4;
    public const int DamagePerEat = 4;

    public const int SunValue = 25;
    public const int SunLifeTicks = 750;
    public const int SkySunFirstMin = 425;
    public const int SkySunFirstMax = 700;
    public const int SkySunBase = 425;
    public const int SkySunMax = 950;
    public const int SkySunGrowth = 10;
    public const int SkySunRange = 275;
    public const float SkySunVelocity = 0.67f;

    public const int SunflowerMin = 2350;
    public const int SunflowerMax = 2500;

    public const int CherryFuseTicks = 1200;
    public const int PotatoArmTicks = 1500;
    public const int ExplosionDamage = 1800;
    public const int ChomperBiteTicks = 30;
    public const int ChomperDigestTicks = 4200;
    public const int RepeaterBurstDelayTicks = 15;

    public const int MowerTriggerX = 40;
    public const int HouseX = -40;
    public const float MowerSpeed = 3.33f;
    public const float MowerReadyX = -21f;

    public const int PoleVaultTicks = 60;
    public const int PoleVaultLandOffset = 100;

    public const int WaveCountdownFirst = 1800;
    public const int WaveCountdownNormal = 2500;
    public const int WaveCountdownRange = 600;
    public const int WaveCountdownAfterFlag = 4500;
    public const int HugeWaveCountdown = 750;
}
