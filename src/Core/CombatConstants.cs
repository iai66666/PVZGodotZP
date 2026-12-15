namespace PVZGodotZP.Core;

/// <summary>
/// Shared combat constants for the 1.0.0.1051 baseline. The old Simulation/CombatTypes
/// type was deleted; these constants are pure data used by the data pipeline and new
/// actor/LevelScene runtimes. Values marked TODO are approximations pending evidence.
/// </summary>
public static class SimCombat
{
    public const int SeedPeashooter = 0;
    public const int SeedSunflower = 1;
    public const int SeedCherryBomb = 2;
    public const int SeedWallNut = 3;
    public const int SeedPotatoMine = 4;
    public const int SeedSnowPea = 5;
    public const int SeedChomper = 6;
    public const int SeedRepeater = 7;
    public const int SeedPuffShroom = 8;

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
    // EN 1.0.0.1051 Zombie::DrawReanim FUN_0052bf60 @0x52c23b..0x52c25c: chilled /
    // ice-trapped zombies draw a Color(75,75,255,alpha) normal pass followed by the
    // same RGB as an additive pass. The countdown is decremented at 100 Hz and
    // tint is removed at 0 by the presentation state sync.
    public const int ChilledTintR = 75;
    public const int ChilledTintG = 75;
    public const int ChilledTintB = 255;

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
    // Local 1.0.0.1051 Repeater (seed 7): FindTargetAndFire sets mShootingCounter=26 and
    // anim rate 45fps; UpdateShooting fires when the decremented counter hits 1 (25 ticks).
    // UpdateShooter triggers an extra FindTargetAndFire when mLaunchCounter==25.
    public const int RepeaterShootingCounter = 26;
    public const int RepeaterSecondaryLaunchCounter = 25;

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
