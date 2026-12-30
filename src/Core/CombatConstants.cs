namespace PVZGodotZP.Core;

/// <summary>
/// Shared combat constants for the 1.0.0.1051 baseline. The old Simulation/CombatTypes
/// type was deleted; these constants are pure data used by the data pipeline and new
/// actor/LevelScene runtimes. Every value below carries its 1.0.0.1051 source anchor
/// (the v110 audit V110-21 TODO/approximation marker is resolved). The legacy numeric
/// seeds/zombie/projectile ids are only an index vocabulary; gameplay reads actor data,
/// not these ids.
/// </summary>
public static class SimCombat
{
    // 1051 ConstEnums.h SeedType 1010-1020: SEED_PEASHOOTER=0 ... SEED_PUFFSHROOM=8.
    public const int SeedPeashooter = 0;
    public const int SeedSunflower = 1;
    public const int SeedCherryBomb = 2;
    public const int SeedWallNut = 3;
    public const int SeedPotatoMine = 4;
    public const int SeedSnowPea = 5;
    public const int SeedChomper = 6;
    public const int SeedRepeater = 7;
    public const int SeedPuffShroom = 8;

    // 1051 ConstEnums.h ZombieType 1315-1320: ZOMBIE_INVALID=-1, then NORMAL=0, FLAG=1,
    // TRAFFIC_CONE=2, POLEVAULTER=3, PAIL=4, NEWSPAPER=5.
    public const int ZombieNormal = 0;
    public const int ZombieFlag = 1;
    public const int ZombieCone = 2;
    public const int ZombiePoleVaulter = 3;
    public const int ZombieBucket = 4;
    public const int ZombieNewspaper = 5;

    public const int PeaDamage = 20;
    public const float PeaSpeed = 3.33f;
    // 1051 Projectile.cpp gProjectileDefinition 14-28: PEA=0 damage20, SNOWPEA=1 damage20.
    // 1051 ConstEnums.h ProjectileType 775-786: PUFF is the FIFTH projectile (id 4), not 2
    // (id 2 is CABBAGE). Port data lookup is by projectile id ("PUFF"), never this legacy
    // constant, so no runtime branch is affected by the corrected number.
    public const int ProjectilePea = 0;
    public const int ProjectileSnowPea = 1;
    public const int ProjectilePuff = 4;

    public const int ChilledTicks = 1000;
    public const float ChilledSpeedFactor = 0.4f;
    // EN 1.0.0.1051 Zombie::DrawReanim FUN_0052bf60 @0x52c23b..0x52c25c: chilled /
    // ice-trapped zombies draw a Color(75,75,255,alpha) normal pass followed by the
    // same RGB as an additive pass. The countdown is decremented at 100 Hz and
    // tint is removed at 0 by the presentation state sync.
    public const int ChilledTintR = 75;
    public const int ChilledTintG = 75;
    public const int ChilledTintB = 255;

    // 1051 Zombie.h 30-33: TICKS_BETWEEN_EATS=4, DAMAGE_PER_EAT=TICKS_BETWEEN_EATS=4.
    public const int TicksBetweenEats = 4;
    public const int DamagePerEat = 4;

    // 1051 Coin.cpp 1292-1295 GetSunValue: COIN_SUN=25 (small 15, large 50).
    public const int SunValue = 25;
    // 1051 Coin.cpp 1498-1518 GetDisappearTime: default 750 ticks (sun); special coins 1500.
    public const int SunLifeTicks = 750;
    // 1051 Board.cpp 1420 mSunCountDown = RandRangeInt(425, 700).
    public const int SkySunFirstMin = 425;
    public const int SkySunFirstMax = 700;
    // 1051 GameConstants.h 46-48: SUN_COUNTDOWN=425, RANGE=275, MAX=950; Board.cpp 5343
    // adds mNumSunsFallen * 10. Coin.cpp 294 mVelY = 0.67f.
    public const int SkySunBase = 425;
    public const int SkySunMax = 950;
    public const int SkySunGrowth = 10;
    public const int SkySunRange = 275;
    public const float SkySunVelocity = 0.67f;

    // 1051 Plant.cpp 26 gPlantDefs sunflower mLaunchRate=2500; Plant.cpp 1024
    // mLaunchCounter = RandRangeInt(mLaunchRate - 150, mLaunchRate) = 2350..2500.
    public const int SunflowerMin = 2350;
    public const int SunflowerMax = 2500;

    // 1051 Plant.cpp 298-313 PlantInitialize: CHERRYBOMB/JALAPENO in play set
    // mDoSpecialCountdown=100; Plant.cpp 2601-2608 decrements once per tick and calls
    // DoSpecial() exactly when it reaches 0. (The old 1200 had no 1051 basis.)
    public const int CherryFuseTicks = 100;
    // 1051 Plant.cpp 315-325: in-play POTATOMINE mStateCountdown=1500 before arming.
    public const int PotatoArmTicks = 1500;
    // 1051 Plant.cpp 681 aDamage=1800 (row/area explosion damage).
    public const int ExplosionDamage = 1800;
    // 1051 Plant.cpp 1763-1773 UpdateChomper: READY -> anim_bite + STATE_CHOMPER_BITING
    // with mStateCountdown=70 before the bite resolves.
    public const int ChomperBiteTicks = 70;
    // 1051 Plant.cpp 1822-1834: after anim_chew loopCount>0 -> STATE_CHOMPER_DIGESTING
    // with mStateCountdown=4000 (the old 4200 was a port approximation).
    public const int ChomperDigestTicks = 4000;
    // Local 1.0.0.1051 Repeater (seed 7): FindTargetAndFire sets mShootingCounter=26 and
    // anim rate 45fps; UpdateShooting fires when the decremented counter hits 1 (25 ticks).
    // UpdateShooter triggers an extra FindTargetAndFire when mLaunchCounter==25.
    public const int RepeaterShootingCounter = 26;
    public const int RepeaterSecondaryLaunchCounter = 25;

    public const float MowerSpeed = 3.33f;
    public const float MowerReadyX = -21f;

    public const int MowerInitialX = -160;
    public const int MowerAttackRectWidth = 50;
    public const int MowerAttackRectHeight = 80;
    // 1051 LawnMower.cpp 125-135,212: a ready mower triggers MowZombie on overlap of its
    // Rect(mPosX, mPosY, 50, 80) with a live zombie rect; there is no fixed X threshold.
    // The old MowerTriggerX=40 was not a 1051 rule and is no longer exported.

    // 1051 Zombie.cpp 4434-4466 CheckForBoardEdge: aEdgeX starts at BOARD_EDGE = -100
    // (GameConstants.h 14); Gargantuar/Redeye/PoleVaulter use -150, Catapult/Football/
    // Zamboni -175, Backup Dancer/Dancer/Snorkel -130. mX <= aEdgeX && mHasHead wins.
    public const int HouseX = -100;
    public const int HouseEdgeXGargantuar = -150;
    public const int HouseEdgeXCatapult = -175;
    public const int HouseEdgeXSupport = -130;

    // 1051 Zombie.cpp 1652-1731 UpdateZombiePolevaulter: jump offset = mX - plant.mX - 80,
    // mPosX -= 150 at reanim loopCount>0, and Tall-nut block at animTime (0.6,0.7] sets
    // mPosX = plant.mX, mPosY -= 30 into HEIGHT_FALLING. There is no 60/100 timer.
    public const int PoleVaultJumpDistanceBiasX = 80;
    public const int PoleVaultJumpEndShiftX = 150;
    public const float PoleVaultTallNutBlockTimeMin = 0.6f;
    public const float PoleVaultTallNutBlockTimeMax = 0.7f;
    public const float PoleVaultTallNutBonkDropY = 30f;

    // 1051 GameConstants.h 39-43: ZOMBIE_COUNTDOWN_FIRST_WAVE=1800, ZOMBIE_COUNTDOWN=2500,
    // ZOMBIE_COUNTDOWN_RANGE=600, ZOMBIE_COUNTDOWN_BEFORE_FLAG=4500; Board.cpp 5481
    // mHugeWaveCountDown=750.
    public const int WaveCountdownFirst = 1800;
    public const int WaveCountdownNormal = 2500;
    public const int WaveCountdownRange = 600;
    public const int WaveCountdownAfterFlag = 4500;
    public const int HugeWaveCountdown = 750;
}
