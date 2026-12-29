using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// r45 - one original Foley table row (local r10_cn.exe 1.0.0.1051 table at 0x69fad0, stride
/// 0x34: int FoleyType, float PitchRange, 10 candidate SfxIDs, flags at +0x30) used by a
/// project cue. Candidates are the original mSfxID array in order, including duplicates:
/// FOLEY_THROW has four candidates [throw, throw, throw, throw2], so a shared Rand(4)
/// returns file throw.ogg with probability 3/4 (not a uniform 2-file pool).
/// </summary>
public sealed class FoleyCueSpec
{
    public FoleyCueSpec(int foleyType, string[] candidates, float pitchRange,
        bool pitchBeforeCore = true, bool loop = false, bool oneAtATime = false,
        bool usesMusicVolume = false, bool muteOnPause = false)
    {
        FoleyType = foleyType;
        Candidates = candidates;
        PitchRange = pitchRange;
        PitchBeforeCore = pitchBeforeCore;
        Loop = loop;
        OneAtATime = oneAtATime;
        UsesMusicVolume = usesMusicVolume;
        MuteOnPause = muteOnPause;
    }

    /// <summary>Local FoleyType id (= table index). Voice pools and the 10-update guard are per type.</summary>
    public int FoleyType { get; }
    /// <summary>Original mSfxID candidate list in index order (may contain repeated files).</summary>
    public string[] Candidates { get; }
    /// <summary>Original mPitchRange: RandFloat(range) semitones upward; negative rows pitch down.</summary>
    public float PitchRange { get; }
    /// <summary>PlayFoley wrapper / inline caller draws RandFloat before core guard/slot checks.</summary>
    public bool PitchBeforeCore { get; }
    /// <summary>FOLEYFLAGS_LOOP (bit 0): never suppressed by the 10-update guard.</summary>
    public bool Loop { get; }
    /// <summary>FOLEYFLAGS_ONE_AT_A_TIME (bit 1): an existing live instance only refreshes start time, no Rand(N).</summary>
    public bool OneAtATime { get; }
    /// <summary>FOLEYFLAGS_USES_MUSIC_VOLUME (bit 3, 0x08): sample gain follows MusicVolume/SfxVolume (0x515460).</summary>
    public bool UsesMusicVolume { get; }
    /// <summary>FOLEYFLAGS_MUTE_ON_PAUSE (bit 2, 0x04): PvzpFoley::GamePause 320-351 stops the voice on
    /// pause entry and restarts it on exit. Local 1.0.0.1051 rows 14/33/49/54/100 carry it.</summary>
    public bool MuteOnPause { get; }
    public int VariantCount => Candidates.Length;
}

/// <summary>
/// r45 - project cue name -> original Foley row. Every cue listed here is played by the
/// original through PvzpFoley::PlayFoley (wrapper 0x515240), PlayFoleyPitch (core 0x515020)
/// or PlayZombieAppearSound (0x530640) and therefore consumes the shared board Mt19937 as
/// implemented by FoleyRules.Plan. Cues not listed here are PlaySample/UI/music paths and
/// keep the historical private Godot RNG approximation.
///
/// Evidence: local table dump at 0x69fad0 (work/rv-r44-a2/tools/foley_table_all_a2.py),
/// local call sites 0x46dd30 Projectile::PlayImpactSound / 0x46df9a..0x46dfe5 FOLEY_SPLAT
/// default, 0x461427 FOLEY_BIGCHOMP, 0x4614d7 FOLEY_SPLAT, 0x411ce5 FOLEY_SHOVEL,
/// 0x530950 FOLEY_FROZEN, 0x530640 appear, and the matching GOTY PvzpFoley.cpp table used
/// only as a name map (local pitch/count/flags values are taken from the local exe).
/// </summary>
public static class FoleyCueTable
{
    // Local FoleyType ids actually modelled (see FoleyType enum).
    public const int Sun = 0;
    public const int Splat = 1;
    public const int LawnMower = 2;
    public const int Throw = 3;
    public const int SpawnSun = 4;
    public const int Chomp = 5;
    public const int ChompSoft = 6;
    public const int Plant = 7;
    public const int UseShovel = 8;
    public const int Drop = 9;
    public const int Groan = 11;
    public const int Brains = 12;
    public const int Zamboni = 16;
    public const int Frozen = 18;
    public const int BowlingImpact = 20;
    public const int LimbsPop = 25;
    // W4 Z_19: PvzpFoley.cpp 59 FOLEY_POGO_ZOMBIE pitch 4.0, one candidate pogo_zombie.ogg.
    public const int PogoZombie = 26;
    public const int SnowPeaSparkles = 27;
    // W4 P_32: PvzpFoley.cpp 75 FOLEY_MAGNETSHROOM pitch 2.0, one candidate magnetshroom.ogg.
    public const int MagnetShroom = 42;
    /// <summary>R150: PvzpFoley.h FOLEY_COB_LAUNCH=76, PvzpFoley.cpp:109 pitchRange10,
    /// single candidate SOUND_COBLAUNCH=coblaunch.ogg flags0.</summary>
    public const int CobLaunch = 76;
    // W5 Z_21 BungeeLanding: local/PvZ-Portable FoleyType 44 FOLEY_BUNGEE_SCREAM,
    // pitchRange 2.0, three candidates bungee_scream/bungee_scream2/bungee_scream3 (flags 0).
    public const int BungeeScream = 44;
    // v1.0.14 1051 bosses: TodFoley.h enum ids (local 1.0.0.1051: 45,89,90,93); PvzpFoley rows
    // give pitch/candidates below. BossExplosionSmall is the 1/10 HP threshold cue (pitch2 explosion).
    public const int BossExplosionSmall = 45;
    public const int HydraulicShort = 89;
    public const int Hydraulic = 90;
    public const int BossBoulderAttack = 93;
    public const int ZombieFalling = 28;
    public const int Puff = 29;
    public const int Fume = 30;
    public const int Coin = 31;
    // R167 unlock present rows from local 1.0.0.1051 Foley table (PvzpFoley.h enum order,
    // PvzpFoley.cpp 48/104/127): 15 FOLEY_ART_CHALLENGE(SOUND_DIAMOND), 71 FOLEY_PRIZE
    // (SOUND_PRIZE=prize.ogg), 94 FOLEY_CHIME(SOUND_CHIME=chime.ogg); all pitchRange 0, flags 0.
    public const int ArtChallenge = 15;
    public const int Prize = 71;
    public const int Chime = 94;
    // v1.0.11 Zen audit: local FoleyTable rows (same enum order as PvzpFoley.cpp; PvzpFoley.cpp
    // 110/114/117/132/120/125). All have pitchRange except WATERING; all flags 0.
    public const int Watering = 77;       // 0x4D, pitch 10, watering.ogg
    public const int Fertilizer = 81;     // 0x51, pitch 0, fertilizer.ogg
    // v1.0.21 Portal Combat GridItem::OpenPortal PlayFoley(FOLEY_PORTAL): 1051 TodFoley.h
    // enum id 82 (between FERTILIZER 81 and WAKEUP 83); TodFoley.cpp 92 pitchRange 0.0f,
    // single candidate portal.ogg, flags 0U.
    public const int Portal = 82;
    public const int BugSpray = 84;       // 0x54, pitch 0, bugspray.ogg
    public const int MoneyFalls = 87;     // 0x57, pitch 0, moneyfalls.ogg
    public const int Ceramic = 92;        // 0x5C, pitch 0, ceramic.ogg
    public const int Phonograph = 99;     // 0x63, pitch 0, phonograph.ogg
    // W5 M3 R108 Projectile::PlayImpactSound 783-793: local/GOTY table row 32
    // FOLEY_KERNEL_SPLAT pitch10 candidates kernelpult/kernelpult2; row 43 FOLEY_BUTTER
    // pitch2 candidate butter.ogg (PvzpFoley.cpp 65/76; same enum order as local table).
    public const int KernelSplat = 32;
    public const int Digger = 33;
    public const int Butter = 43;
    // R167: local TodFoley.h FOLEY_MELONIMPACT = 62 (between BIGCHOMP 61 and PLANTGROW 63);
    // TodFoley.cpp row pitch -5.0, candidates SOUND_MELONIMPACT/MELONIMPACT2, flags 0.
    public const int MelonImpact = 62;
    /// <summary>W4 Z_18: local 1.0.0.1051 FoleyType 0x53 (83) FOLEY_WAKEUP, pitch 0, one candidate wakeup.ogg.</summary>
    public const int Wakeup = 83;
    /// <summary>W5 M4: FOLEY_COFFEE row PvzpFoley.cpp:102 pitchRange0 one coffee.ogg (W5 startup slice).</summary>
    public const int Coffee = 45;
    /// <summary>W5 M6 FOLEY_BASKETBALL PvzpFoley.cpp:70 pitchRange10 one basketball.ogg.</summary>
    public const int Basketball = 102;
    public const int ShieldHit = 46;
    // r118 pool/world3 rows from the local 1.0.0.1051 table 0x69fad0 (same enum order as
    // PvZ-Portable PvzpFoley.h; pitchRange/flags/candidate counts verified row-by-row):
    // 19 ZOMBIESPLASH (pitch 10, plant_water + zombie_entering_water), 36 POOL_CLEANER (2),
    // 38 IGNITE (5, ignite x3 + ignite2), 39 FIREPEA (10), 50 DOLPHIN_BEFORE_JUMPING (0),
    // 52 PLANT_WATER (0), 53 ZOMBIE_ENTERING_WATER (0), 64 SHOOP (-5), 86 PAPER (0).
    public const int ZombieSplash = 19;
    public const int PoolCleaner = 36;
    public const int Ignite = 38;
    public const int FirePea = 39;
    public const int DolphinBeforeJumping = 50;
    public const int PlantWater = 52;
    public const int ZombieEnteringWater = 53;
    public const int Shoop = 64;
    public const int Paper = 86;
    // W4 4-1 Z_16: local 1.0.0.1051 Foley rows 0x0E (flags 7) and 0x22 (pitch 1.0).
    public const int JackInTheBox = 14;
    public const int JackSurprise = 34;
    // W4 4-10 Stormy Night: local 1.0.0.1051 Foley table 0x69fad0 rows 0x11 THUNDER (pitch 10, flags 0)
    // and 0x31 RAIN (pitch 0, flags 0x05 = LOOP | MUTE_ON_PAUSE). Challenge.cpp 128/1730 PlayFoley.
    public const int Thunder = 17;
    public const int Rain = 49;
    // r54 whack_a_zombie hammer: GOTY PvzpFoley.cpp rows SWING/BONK = pitchRange 2, one candidate.
    public const int Swing = 47;
    public const int Bonk = 48;
    public const int DolphinAppears = 51;
    public const int VaseBreaking = 35; // FOLEY_VASE_BREAKING (PvzpFoley.cpp 68: pitch -5, 1 candidate)
    public const int CherryBomb = 55;
    public const int ReverseExplosion = 57;
    public const int GraveBusterChomp = 54;
    public const int Floop = 68;
    public const int PlasticHit = 58;
    public const int WinMusic = 59;
    public const int BalloonInflate = 60;
    public const int BigChomp = 61;
    public const int PlantGrow = 63;
    public const int Juicy = 65;
    // r54 newspaper/newspaper rarrgh + dancer: local FoleyTable row 66/100 (GOTY PvzpFoley.cpp
    // rows 99/133 cross-check, same enum order; FinalFanfare=101 already confirms the tail).
    public const int NewspaperRarrgh = 66;
    public const int NewspaperRip = 67;
    public const int LowGroan = 70;
    // R164 v1.0.6 garlic: GOTY PvzpFoley.cpp:105 FOLEY_YUCK = enum 72, pitchRange 1.0,
    // candidates {SOUND_YUCK, SOUND_YUCK, SOUND_YUCK2} (yuck.ogg twice then yuck2.ogg), flags 0.
    // Played by Zombie::UpdateYuckyFace 4750/4754 (70) and 4772/4776 (no-face 21 jump).
    public const int Yuck = 72;
    // v1.0.16 1051 TodFoley.cpp:83 FOLEY_UMBRELLA (enum 73, between YUCK=72/GRASSSTEP=74):
    // pitchRange 2.0, one candidate SOUND_THROW2 = throw2.ogg, flags 0.
    public const int Umbrella = 73;
    public const int Grassstep = 74;
    public const int Shovel = 75;
    public const int PoleVault = 78;
    // r65 Zombie::RiseFromGrave normal path: FOLEY_GRAVESTONE_RUMBLE (GOTY enum 79, the row
    // immediately before FOLEY_DIRT_RISE 80; local PvzpFoley row pitchRange 10, one file).
    public const int GravestoneRumble = 79;
    public const int DirtRise = 80;
    public const int Scream = 85;
    // v1.0.12 Gargantuar 1051: PvzpFoley.cpp rows 121/124, enum FOLEY_IMP=88 and
    // FOLEY_GARGANTUDEATH=91. Both are PlayFoley wrappers: RandFloat(pitch) before core.
    public const int Imp = 88;
    public const int GargantuarDeath = 91;
    public const int Dancer = 100;
    public const int FinalFanfare = 101;
    // r116 3-2 Squash: original table rows 40/41 (PvzpFoley.cpp:73-74); 0 dB, pitch range 2.
    public const int Thump = 40;
    public const int SquashHmm = 41;
    // r116 3-6: original PvzpFoley.h enum order ids 21/22/23/56. FOLEY_SQUISH uses the
    // chomp.ogg/chomp2.ogg pool; TIRE_POP balloon_pop.ogg; EXPLOSION explosion.ogg;
    // JALAPENO_IGNITE jalapeno.ogg. All pitchRange 0.
    public const int Squish = 21;
    public const int TirePop = 22;
    public const int Explosion = 23;
    public const int JalapenoIgnite = 56;

    private static readonly string[] GroanFiles =
        { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg" };
    private static readonly string[] SplatFiles = { "splat.ogg", "splat2.ogg", "splat3.ogg" };

    // Original rows shared by several project cue spellings (same type, same 8-voice pool).
    public static readonly FoleyCueSpec SplatSpec = new(Splat, SplatFiles, 10f);
    public static readonly FoleyCueSpec PlasticHitSpec = new(PlasticHit, new[] { "plastichit.ogg", "plastichit2.ogg" }, 5f);
    public static readonly FoleyCueSpec ShieldHitSpec = new(ShieldHit, new[] { "shieldhit.ogg", "shieldhit2.ogg" }, 10f);
    public static readonly FoleyCueSpec SwingSpec = new(Swing, new[] { "swing.ogg" }, 2f);
    public static readonly FoleyCueSpec BonkSpec = new(Bonk, new[] { "bonk.ogg" }, 2f);
    public static readonly FoleyCueSpec CherryBombSpec = new(CherryBomb, new[] { "cherrybomb.ogg" }, 0f);
    public static readonly FoleyCueSpec VaseBreakingSpec = new(VaseBreaking, new[] { "vase_breaking.ogg" }, -5f);
    public static readonly FoleyCueSpec BowlingImpactSpec = new(BowlingImpact, new[] { "bowlingimpact.ogg" }, -3f);
    public static readonly FoleyCueSpec KernelSplatSpec = new(KernelSplat, new[] { "kernelpult.ogg", "kernelpult2.ogg" }, 10f);
    public static readonly FoleyCueSpec ButterSpec = new(Butter, new[] { "butter.ogg" }, 2f);
    public static readonly FoleyCueSpec MelonImpactSpec = new(MelonImpact, new[] { "melonimpact.ogg", "melonimpact2.ogg" }, -5f);

    private static readonly Dictionary<string, FoleyCueSpec> ByCue = new(StringComparer.OrdinalIgnoreCase)
    {
        // --- impact Foley (Projectile::PlayImpactSound, TakeShieldDamage, bowling, Chomper) ---
        ["hit"] = SplatSpec,                              // 0x01 FOLEY_SPLAT: RandFloat(10) then Rand(3)
        ["splat"] = SplatSpec,                            // same type 0x01 (Chomper resistant bite)
        ["mower_splat"] = SplatSpec,                      // same type 0x01 (LawnMower::MowZombie)
        ["plastichit"] = PlasticHitSpec,                  // 0x3A FOLEY_PLASTIC_HIT: RandFloat(5) then Rand(2)
        // R108 Projectile::PlayImpactSound 783-793: KERNEL/BUTTER impact + targetless ground.
        ["kernel_splat"] = KernelSplatSpec,                // 0x20 FOLEY_KERNEL_SPLAT: RandFloat(10) then Rand(2)
        ["butter"] = ButterSpec,                          // 0x2B FOLEY_BUTTER: RandFloat(2) then Rand(1)
        ["melonimpact"] = MelonImpactSpec,                 // 0x3E FOLEY_MELONIMPACT: pitch -5, 2 candidates (R167)
        ["shield_hit"] = ShieldHitSpec,                   // 0x2E FOLEY_SHIELD_HIT: RandFloat(10) then Rand(2)
        ["bowlingimpact"] = BowlingImpactSpec,            // 0x14 FOLEY_BOWLINGIMPACT: RandFloat(-3) then Rand(1)
        ["cherrybomb"] = CherryBombSpec,                  // 0x37 FOLEY_CHERRYBOMB: no pitch draw, Rand(1)
        // r54 whack_a_zombie hammer (Challenge::MouseDownWhackAZombie): PlayFoley(SWING/BONK).
        ["swing"] = SwingSpec,                            // 0x2F FOLEY_SWING: RandFloat(2) then Rand(1)
        ["bonk"] = BonkSpec,                              // 0x30 FOLEY_BONK: RandFloat(2) then Rand(1)
        // r141 4-5 Challenge::ScaryPotterOpenPot 3919 PlayFoley(FOLEY_VASE_BREAKING):
        // PvzpFoley.cpp 68 row pitch -5, SOUND_VASE_BREAKING only.
        ["vase_breaking"] = VaseBreakingSpec,

        // --- plant / shovel / cursor / drop Foley ---
        ["plant_placed"] = new(Plant, new[] { "plant.ogg", "plant2.ogg" }, 0f),          // 0x07 FOLEY_PLANT
        ["shoot"] = new(Throw, new[] { "throw.ogg", "throw.ogg", "throw.ogg", "throw2.ogg" }, 10f), // 0x03 FOLEY_THROW (4 candidates)
        // r118: Projectile::ConvertToPea (Projectile.cpp:1231) calls PlayFoley(FOLEY_THROW).
        // Torchwood's data names this conversion cue "throw"; keep it as a first-class Foley row.
        ["throw"] = new(Throw, new[] { "throw.ogg", "throw.ogg", "throw.ogg", "throw2.ogg" }, 10f),
        ["spawn_sun"] = new(SpawnSun, new[] { "throw.ogg" }, 10f),                      // 0x04 FOLEY_SPAWN_SUN (drop/throw.ogg)
        ["drop"] = new(Drop, new[] { "tap2.ogg" }, 0f),                                 // 0x09 FOLEY_DROP (tap2.ogg)
        ["shovel"] = new(Shovel, new[] { "shovel.ogg" }, 5f),                           // 0x4B FOLEY_SHOVEL
        ["use_shovel"] = new(UseShovel, new[] { "plant2.ogg" }, 0f),                    // 0x08 FOLEY_USE_SHOVEL
        ["foley_digger"] = new(Digger, new[] { "digger_zombie.ogg" }, 0f, loop: true, oneAtATime: true, muteOnPause: true), // 0x21 FOLEY_DIGGER flags 0x07
    ["wakeup"] = new(Wakeup, new[] { "wakeup.ogg" }, 0f),
        ["coffee"] = new(Coffee, new[] { "coffee.ogg" }, 0f), // W5 M4 FOLEY_COFFEE PvzpFoley.cpp:102 pitch0 one candidate
        ["basketball"] = new(Basketball, new[] { "basketball.ogg" }, 10f), // W5 M6 FOLEY_BASKETBALL PvzpFoley.cpp:70
        // r46 / R45A-02: pole-vaulter anim_jump timed-event Foley (local 0x526086/0x5260f3).
        // Table rows 74/78: pitchRange 2.0/5.0, flags 0, one candidate each. Both call
        // PlayFoleyPitch after a caller RandFloat(pitchRange) and consume Rand(1) when accepted.
        ["grassstep"] = new(Grassstep, new[] { "grassstep.ogg" }, 2f),                  // 0x4A FOLEY_GRASSSTEP
        ["polevault"] = new(PoleVault, new[] { "polevault.ogg" }, 5f),                  // 0x4E FOLEY_POLEVAULT

        // --- r118 pool / water / Torchwood Foley rows (all PlayFoley in the original) ---
        // These five names were r116 non-Foley PlaySample stand-ins.  They are Foley rows in
        // the local 1.0.0.1051 table: shared board RNG candidate draw, per-type 8-slot pool and
        // 10-update guard now apply exactly as in PvZ-Portable / the local exe.
        ["pool_cleaner"] = new(PoolCleaner, new[] { "pool_cleaner.ogg" }, 2f),           // 0x24 LawnMower::StartMower (pool)
        ["ignite"] = new(Ignite, new[] { "ignite.ogg", "ignite.ogg", "ignite.ogg", "ignite2.ogg" }, 5f), // 0x26 Projectile::PlayImpactSound FIREBALL
        ["firepea"] = new(FirePea, new[] { "firepea.ogg" }, 10f),                       // 0x27 Projectile::ConvertToFireball
        ["dolphin_before_jumping"] = new(DolphinBeforeJumping, new[] { "dolphin_before_jumping.ogg" }, 0f), // 0x32 Zombie::UpdateZombieDolphinRider 1870
        ["plant_water"] = new(PlantWater, new[] { "plant_water.ogg" }, 0f),             // 0x34 PoolSplash(false) / DoPlantingEffects(pool) / LawnMower exit
        // v1.0.11 Zen Garden: ZenGarden.cpp MouseDownWithFeedingTool plays these four at tool
        // start; DoPlantingEffects(greenhouse) uses FOLEY_CERAMIC. PvzpFoley.cpp rows 77/81/84/99/92.
        ["watering"] = new(Watering, new[] { "watering.ogg" }, 10f),                    // 0x4D FOLEY_WATERING pitch 10
        ["fertilizer"] = new(Fertilizer, new[] { "fertilizer.ogg" }, 0f),                // 0x51 FOLEY_FERTILIZER
        ["bugspray"] = new(BugSpray, new[] { "bugspray.ogg" }, 0f),                    // 0x54 FOLEY_BUGSPRAY
        ["phonograph"] = new(Phonograph, new[] { "phonograph.ogg" }, 0f),              // 0x63 FOLEY_PHONOGRAPH
        ["ceramic"] = new(Ceramic, new[] { "ceramic.ogg" }, 0f),                       // 0x5C FOLEY_CERAMIC (DoPlantingEffects greenhouse)
        ["moneyfalls"] = new(MoneyFalls, new[] { "moneyfalls.ogg" }, 0f),              // 0x57 FOLEY_MONEYFALLS (Coin::PlayGroundSound gold)
        ["zombie_entering_water"] = new(ZombieEnteringWater, new[] { "zombie_entering_water.ogg" }, 0f), // 0x35 Snorkel/Dolphin into water
        ["shoop"] = new(Shoop, new[] { "shoop.ogg" }, -5f),                             // 0x40 LawnMower::MowZombie pool cleaner suction
        // R150 P48: original Plant::UpdateCobCannon FIRING timed0.48 FOLEY_COB_LAUNCH row76.
        ["cob_launch"] = new(CobLaunch, new[] { "coblaunch.ogg" }, 10f),
        ["foley_zombiesplash"] = new(ZombieSplash, new[] { "plant_water.ogg", "zombie_entering_water.ogg" }, 10f), // 0x13 PoolSplash(true) / pool cleaner entering water
        ["paper"] = new(Paper, new[] { "paper.ogg" }, 0f),                             // 0x56 AwardScreen paper note
        // W4 4-1 Z_16 Jack: PvzpFoley.cpp 47/67; rows 14 (loop+one-at-a-time+mute-on-pause) and 34.
        ["jackinthebox"] = new(JackInTheBox, new[] { "jackinthebox.ogg" }, 0f, loop: true, oneAtATime: true, muteOnPause: true),
        ["jack_surprise"] = new(JackSurprise, new[] { "jack_surprise.ogg", "jack_surprise.ogg", "jack_surprise2.ogg" }, 1f),
        // W4 4-10 Stormy Night (Challenge.cpp:128 / 1730): FOLEY_RAIN and FOLEY_THUNDER.
        // Local 1.0.0.1051 table 0x69fad0: RAIN row 49 pitchRange 0 flags 0x05 (LOOP|MUTE_ON_PAUSE),
        // THUNDER row 17 pitchRange 10 flags 0; single SOUND_RAIN / SOUND_THUNDER candidates
        // (PvZ-Portable PvzpFoley.cpp:50,82). Loop is modelled by FoleyCueSpec.Loop; the MUTE_ON_PAUSE
        // flag (also on rows 14/33/54/100) is applied in AudioDirector.SyncFoleyPauseState (r141 review F-05).
        ["rain"] = new(Rain, new[] { "rain.ogg" }, 0f, loop: true, muteOnPause: true),
        ["thunder"] = new(Thunder, new[] { "thunder.ogg" }, 10f),

        // --- zombie ambience / appear / death Foley ---
        ["zombie_groan"] = new(Groan, GroanFiles, 0f, pitchBeforeCore: false),           // 0x0B PlayFoleyPitch(GROAN,0)
        ["zombie_brains"] = new(Brains, new[] { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg", "sukhbir4.ogg", "sukhbir5.ogg", "sukhbir6.ogg" }, 0f, pitchBeforeCore: false), // 0x0C
        ["zombie_low_groan"] = new(LowGroan, new[] { "lowgroan.ogg", "lowgroan2.ogg" }, 2f), // 0x46
        // v1.0.12 1051 Zombie.cpp 2196 FOLEY_IMP (pitch 5, imp/imp2); 8959 FOLEY_GARGANTUDEATH
        // (pitch 3, gargantuadeath.ogg). Assets restored from en/sounds in startup_slice.
        ["zombie_imp"] = new(Imp, new[] { "imp.ogg", "imp2.ogg" }, 5f), // 0x58
        ["gargantuadeath"] = new(GargantuarDeath, new[] { "gargantudeath.ogg" }, 3f), // 0x5B
        ["zombie_appear_zamboni"] = new(Zamboni, new[] { "zamboni.ogg" }, 5f),           // 0x10
        ["zombie_appear_dolphin"] = new(DolphinAppears, new[] { "dolphin_appears.ogg" }, 0f), // 0x33
        ["zombie_appear_balloon"] = new(BalloonInflate, new[] { "ballooninflate.ogg" }, 10f), // 0x3C
        ["zombie_died"] = new(LimbsPop, new[] { "limbs_pop.ogg" }, 10f),                 // 0x19 FOLEY_LIMBS_POP
        ["zombie_falling"] = new(ZombieFalling, new[] { "zombie_falling_1.ogg", "zombie_falling_2.ogg" }, 10f), // 0x1C

        // --- plant actions / explosions / collectibles Foley ---
        ["chomp"] = new(Chomp, new[] { "chomp.ogg", "chomp2.ogg" }, 0f),               // 0x05 FOLEY_CHOMP
        ["chomp_soft"] = new(ChompSoft, new[] { "chompsoft.ogg" }, 4f),                 // 0x06 FOLEY_CHOMP_SOFT
        // R164 v1.0.6 garlic yuck face (GOTY PvzpFoley.cpp:105; local table row 72): pitch 1.0,
        // candidate array { yuck.ogg, yuck.ogg, yuck2.ogg } in that original order.
        ["yuck"] = new(Yuck, new[] { "yuck.ogg", "yuck.ogg", "yuck2.ogg" }, 1f),     // 0x48 FOLEY_YUCK
        // v1.0.16 1051 BungeeLanding 1236-1237 + Projectile.cpp:599: FOLEY_UMBRELLA row 73
        // pitchRange2.0, one candidate SOUND_THROW2=throw2.ogg (TodFoley.cpp:83), flags0.
        ["umbrella"] = new(Umbrella, new[] { "throw2.ogg" }, 2f),                    // 0x49 FOLEY_UMBRELLA
        ["bigchomp"] = new(BigChomp, new[] { "bigchomp.ogg" }, -2f),                    // 0x3D FOLEY_BIGCHOMP
        ["scream"] = new(Scream, new[] { "scream.ogg" }, 0f),                           // 0x55 FOLEY_SCREAM
        ["reverse_explosion"] = new(ReverseExplosion, new[] { "reverse_explosion.ogg" }, 0f), // 0x39
        // r54 Grave Buster PlantInitialize seed11: FOLEY_GRAVEBUSTERCHOMP 0x36 pitchRange 0,
        // one candidate (local table row 54; GOTY PvzpFoley.cpp:87). Hypno bite: FOLEY_FLOOP
        // 0x44 pitchRange 0, one candidate (row 68; GOTY PvzpFoley.cpp:101).
        ["gravebusterchomp"] = new(GraveBusterChomp, new[] { "gravebusterchomp.ogg" }, 0f, muteOnPause: true),
        ["floop"] = new(Floop, new[] { "floop.ogg" }, 0f),
        ["juicy"] = new(Juicy, new[] { "juicy.ogg" }, 2f),                              // 0x41 FOLEY_JUICY
        // r116 3-6 JALAPENO DoSpecial / Plant::Squish / Zamboni explosion + tire pop.
        ["jalapeno"] = new(JalapenoIgnite, new[] { "jalapeno.ogg" }, 0f),              // 0x38 FOLEY_JALAPENO_IGNITE
        ["explosion"] = new(Explosion, new[] { "explosion.ogg" }, 0f),                  // 0x17 FOLEY_EXPLOSION
        ["tire_pop"] = new(TirePop, new[] { "balloon_pop.ogg" }, 0f),                  // 0x16 FOLEY_TIRE_POP
        ["squish"] = new(Squish, new[] { "chomp.ogg", "chomp2.ogg" }, 0f),             // 0x15 FOLEY_SQUISH
        ["dirt_rise"] = new(DirtRise, new[] { "dirt_rise.ogg" }, 5f),                   // 0x50 FOLEY_DIRT_RISE
        ["gravestone_rumble"] = new(GravestoneRumble, new[] { "gravestone_rumble.ogg" }, 10f), // 0x4F FOLEY_GRAVESTONE_RUMBLE
        ["frozen"] = new(Frozen, new[] { "frozen.ogg" }, 0f),                           // 0x12 FOLEY_FROZEN
        ["puff"] = new(Puff, new[] { "puff.ogg" }, 10f),                                // 0x1D FOLEY_PUFF
        // Local table 0x6a7814 row 30: pitchRange 10, one candidate (fume.ogg); row 63 0x6a74ac:
        // pitchRange -2, one candidate (plantgrow.ogg). Plant::Fire seed10 -> FOLEY_FUME,
        // UpdateSunShroom -> FOLEY_PLANTGROW (both 0 flags, normal 8-voice pool).
        ["fume"] = new(Fume, new[] { "fume.ogg" }, 10f),                                // 0x1E FOLEY_FUME
        ["plantgrow"] = new(PlantGrow, new[] { "plantgrow.ogg" }, -2f),                 // 0x3F FOLEY_PLANTGROW
        // r116 3-2 P18 SQUASH: UpdateSquash FOLEY_SQUASH_HMM on target acquire; FOLEY_THUMP on land.
        // SquashHmm keeps the duplicate first candidate: original [hmm, hmm, hmm2] => 2/3 hmm.
        ["squash_hmm"] = new(SquashHmm, new[] { "squash_hmm.ogg", "squash_hmm.ogg", "squash_hmm2.ogg" }, 2f),
        ["thump"] = new(Thump, new[] { "gargantuar_thump.ogg" }, 2f),                       // 0x28 FOLEY_THUMP
        ["snow_pea_sparkles"] = new(SnowPeaSparkles, new[] { "snow_pea_sparkles.ogg" }, 10f), // 0x1B
        ["sun_collected"] = new(Sun, new[] { "points.ogg" }, 10f),                      // 0x00 FOLEY_SUN
        ["coin_collected"] = new(Coin, new[] { "coin.ogg" }, 10f),                      // 0x1F FOLEY_COIN
        ["newspaper_rip"] = new(NewspaperRip, new[] { "newspaper_rip.ogg" }, -2f),      // 0x43 FOLEY_NEWSPAPER_RIP
        // r54 Dancer SummonBackupDancers: FOLEY_NEWSPAPER_RARRGH / FOLEY_DANCER; original
        // candidates keep duplicate rarrgh2 rows (shared Rand(3) picks 1/3 rarrgh, 2/3 rarrgh2).
        ["newspaper_rarrgh"] = new(NewspaperRarrgh, new[] { "newspaper_rarrgh.ogg", "newspaper_rarrgh2.ogg", "newspaper_rarrgh2.ogg" }, -2f),
        ["dancer"] = new(Dancer, new[] { "dancer.ogg" }, 0f, oneAtATime: true, muteOnPause: true), // flags 0x06 (ONE_AT_A_TIME + bit2)
        ["mower"] = new(LawnMower, new[] { "lawnmower.ogg" }, 10f),                     // 0x02 FOLEY_LAWNMOWER
        ["win"] = new(WinMusic, new[] { "winmusic.ogg" }, 0f, usesMusicVolume: true),  // 0x3B FOLEY_WINMUSIC flags 0x08 USES_MUSIC_VOLUME
        ["finalfanfare"] = new(FinalFanfare, new[] { "finalfanfare.ogg" }, 0f),         // 0x65 FOLEY_FINAL_FANFARE
        // W4 Z_19 POGO: UpdateZombiePogo pc==5 PlayFoley(FOLEY_POGO_ZOMBIE) (id 26, pitch 4.0).
        ["pogo_zombie"] = new(PogoZombie, new[] { "pogo_zombie.ogg" }, 4f),
        // W4 P_32 MAGNET_SHROOM: MagnetShroomAttactItem PlayFoley(FOLEY_MAGNETSHROOM) (id 42, pitch 2.0).
        ["magnetshroom"] = new(MagnetShroom, new[] { "magnetshroom.ogg" }, 2f),
        // W5 Z_21 Zombie::BungeeLanding 1296 PlayFoley(FOLEY_BUNGEE_SCREAM): pitchRange 2.0,
        // three candidates bungee_scream.ogg / bungee_scream2.ogg / bungee_scream3.ogg.
        ["bungee_scream"] = new(BungeeScream, new[] { "bungee_scream.ogg", "bungee_scream2.ogg", "bungee_scream3.ogg" }, 2f),
        // v1.0.14 1051 Zombie::UpdateBoss / Boss attacks. All are ordinary PlayFoley rows
        // (PvzpFoley.cpp rows 73/122/123/126): pitch3 hydraulic_short, 0 hydraulic,
        // 0 bossboulderattack; BossExplosionSmall below is pitch2 explosion.ogg.
        ["boss_explosion_small"] = new(BossExplosionSmall, new[] { "explosion.ogg" }, 2f),
        ["hydraulic_short"] = new(HydraulicShort, new[] { "hydraulic_short.ogg" }, 3f),
        ["hydraulic"] = new(Hydraulic, new[] { "hydraulic.ogg" }, 0f),
        ["boss_boulder_attack"] = new(BossBoulderAttack, new[] { "bossboulderattack.ogg" }, 0f),
        // R167 Board::DropLootPiece 9122/9128 PlayFoley(FOLEY_ART_CHALLENGE) → Coin::PlayLaunchSound
        // 1310-1321 PlayFoley(FOLEY_CHIME) → Coin::PlayCollectSound 1358-1366 FOLEY_PRIZE.
        // v1.0.21 1051 FOLEY_PORTAL row (id 82; TodFoley.cpp 92): pitchRange 0, one portal.ogg,
        // flags 0. Uses the standard wrapper/core RNG + 8-slot + 10-update guard path.
        ["portal"] = new(Portal, new[] { "portal.ogg" }, 0f),
        ["art_challenge"] = new(ArtChallenge, new[] { "diamond.ogg" }, 0f),
        ["prize"] = new(Prize, new[] { "prize.ogg" }, 0f),
        ["chime"] = new(Chime, new[] { "chime.ogg" }, 0f),
    };

    public static IReadOnlyDictionary<string, FoleyCueSpec> All => ByCue;

    public static bool TryGet(string cue, out FoleyCueSpec spec)
    {
        if (!string.IsNullOrEmpty(cue) && ByCue.TryGetValue(cue, out var found))
        {
            spec = found;
            return true;
        }
        spec = null!;
        return false;
    }

    public static FoleyCueSpec Get(string cue) =>
        TryGet(cue, out var spec) ? spec : throw new KeyNotFoundException("not a Foley cue: " + cue);

    /// <summary>True when any cue row for this original FoleyType has FOLEYFLAGS_MUTE_ON_PAUSE (0x04).</summary>
    public static bool IsMuteOnPauseType(int foleyType)
    {
        foreach (var spec in ByCue.Values)
            if (spec.MuteOnPause && spec.FoleyType == foleyType) return true;
        return false;
    }
}
