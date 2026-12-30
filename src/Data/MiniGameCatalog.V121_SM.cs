using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>v1.0.21 S/S-M MiniGames (owner r165-minigame): Wall-nut Bowling 2, Pogo Party,
/// Bobsled Bonanza, Zombies on Speed, Column Like You See 'Em and Dr. Zomboss's Revenge.
/// Every builder clones an adventure level and overrides only the original 1051 Challenge
/// differences; Final Boss keeps the exact 5-10 Boss/conveyor/wave implementation.
/// </summary>
public static partial class MiniGameCatalog
{
    public const string WallnutBowling2LevelId = "MG-WALL_NUT_BOWLING_EXTREME";
    public const string PogoPartyLevelId = "MG-POGO_PARTY";
    public const string BobsledBonanzaLevelId = "MG-BOBSLED_BONANZA";
    public const string ZombiesOnSpeedLevelId = "MG-ZOMBIES_ON_SPEED";
    public const string ColumnAsYouSeeEmLevelId = "MG-COLUMN_AS_YOU_SEE_EM";
    public const string FinalBossLevelId = "MG-FINAL_BOSS";

    private static void AddMiniGameYeti(LevelDefinition d, bool canSpawnYetis)
    {
        // Challenge::InitZombieWaves 2489-2490: every challenge except Whack and LittleTrouble
        // adds YETI to the allowed pool when LawnApp::CanSpawnYetis is true.
        if (canSpawnYetis && !d.AllowedZombies.Contains("ZOMBIE_YETI"))
            d.AllowedZombies.Add("ZOMBIE_YETI");
    }

    private static List<LevelConveyorIntervalRuleDefinition> MiniConveyorIntervals() => new()
    {
        new() { Max = 4, Ticks = 400 },
        new() { Max = 6, Ticks = 425 },
        new() { Max = 8, Ticks = 500 },
        new() { Max = 10, Ticks = 1000 },
    };

    /// <summary>v1.1.0 M36: 1051 ChooseSeedsOnCurrentLevel (Board.cpp 1666-1681) returns true for
    /// every non-adventure banked mode (no first-run mLevel gate). The chooser therefore always
    /// opens and picks min(6+purchases, GetSeedsAvailable()) seeds from the live unlocked pool.
    /// Clearing SeedBank.Chooser drops the adventure level's stale static pool exactly like
    /// War and Peas (MiniGameCatalog.WAR_AND_PEAS.cs); policy=first-time routes through
    /// SeedChooserPolicy's retail non-adventure branch.</summary>
    private static void ApplyRetailNonAdventureChooser(LevelDefinition d)
    {
        if (d.SeedBank is null) return;
        d.SeedBank.Mode = "chooser";
        d.SeedBank.Seeds = new List<string>();
        d.SeedBank.Chooser = null;
        d.Chooser = new LevelChooserFlowDefinition
        {
            Policy = "first-time",
            Required = 0,
            Pool = new List<string>(),
            Music = string.Empty,
        };
    }

    private static LevelDefinition BuildWallnutBowling2(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        var d = BaseClone("1-5", entry, data);
        d.IsMinigame = true; // B04: standalone challenge, never an adventure replay/chooser
        // Challenge::InitZombieWaves 2454-2473: WALLNUT_BOWLING_2 pool (7 types).
        d.AllowedZombies = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE",
            "NEWSPAPER_ZOMBIE", "DANCING_ZOMBIE", "SCREEN_DOOR_ZOMBIE",
        };
        AddMiniGameYeti(d, canSpawnYetis);
        // Board::PickZombieWaves 630-633 (30 waves), 698-700 (IsWallnutBowlingLevel x4 points).
        ApplyMiniPointWaves(d, data, 30, 4.0);
        // CutScene: IsWallnutBowlingLevel is a non-scrolling mode with no Dave -> CancelIntro.
        d.Intro = null;
        d.Lawn = null;
        d.FirstCountdownReplay = 200;
        d.Waves.FirstCountdown = 200; // Challenge::StartLevel 217-224
        d.CoinDropEnabled = true;
        if (d.WallnutBowling is not null)
            d.WallnutBowling.ShowStripeFromIntro = false;
        if (d.Conveyor is null)
            throw new InvalidOperationException("MiniGame WALL_NUT_BOWLING_EXTREME: base 1-5 has no conveyor");
        // Challenge::UpdateConveyorBelt 1507-1516: 3-card pool, WALL_NUT 85 / EXPLODE_O_NUT 15 /
        // GIANT_WALLNUT 15. Challenge::StartLevel 217-224: initial WALL_NUT + 400-tick counter.
        d.Conveyor.InitialCards = new List<string> { "WALL_NUT" };
        d.Conveyor.StartCountdownTicks = 400;
        d.Conveyor.SpeedMultiplier = 1.0;
        d.Conveyor.Pool = new List<LevelConveyorPoolEntryDefinition>
        {
            new() { CardId = "WALL_NUT", Weight = 85 },
            new() { CardId = "EXPLODE_O_NUT", Weight = 15 },
            new() { CardId = "GIANT_WALLNUT", Weight = 15 },
        };
        // Pool count > 2: Challenge.cpp 1661-1675 crowd rule (in-bank >=3 -> 5, >=4 -> 1)
        // and last-card half weight; first-boss/column only flower pot special rules do not apply.
        d.Conveyor.CrowdWeightRule = new LevelConveyorCrowdRuleDefinition { MinCountFor5 = 3, MinCountFor1 = 4 };
        d.Conveyor.LastCardHalfWeight = true;
        d.Conveyor.SpawnIntervalTicks = new LevelConveyorSpawnIntervalsDefinition { ByOnBeltCount = MiniConveyorIntervals() };
        d.Conveyor.SlotCapacity = 10;
        return d;
    }

    private static LevelDefinition BuildPogoParty(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        var d = BaseClone("5-4", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "challenge"; // B04: challenge (non-adventure), no special board mode
        // v1.1.0 M36: non-adventure ChooseSeedsOnCurrentLevel is always true for a banked mode
        // (1051 Board.cpp 1666-1681). BaseClone dropped the chooser flow, so without this the
        // product's unlock-count default skipped the chooser on low-unlock profiles.
        ApplyRetailNonAdventureChooser(d);
        // Board::PickBackground 984-989: BACKGROUND_5_ROOF; 5-4 is the roof level with POGO_ZOMBIE.
        // Challenge::InitZombieWaves 2320-2323: POGO only.
        d.AllowedZombies = new List<string> { "POGO_ZOMBIE" };
        AddMiniGameYeti(d, canSpawnYetis);
        // Board::PickZombieWaves 630-633: 30 waves; 643-795: no point multiplier for Pogo Party.
        ApplyMiniPointWaves(d, data, 30, 1.0);
        // 1051 Board.cpp:2446: Pogo Party skips PickZombieType's FirstAllowedWave/value gate;
        // wave 0 has spendBudget 1 and must still spawn its only allowed POGO (value 4).
        d.Waves.Points!.IgnoreValueAndFirstAllowedGate = true;
        // Challenge::StartLevel 303-306: first wave countdown 5500 (default 1800 otherwise).
        d.Waves.FirstCountdown = 5500;
        // B15: StartLevel overrides only mZombieCountDown (5500); mZombieCountDownStart stays 1800.
        d.FirstCountdownReplay = 1800;
        d.Waves.FirstCountdownStart = 1800;
        // B16: the street preview scans the composed 30-wave table (POGO + flag-wave NORMAL).
        if (d.Intro?.StreetZombies is not null)
            d.Intro.StreetZombies.Types = new List<string> { "Z_19", "Z_01" };
        // B19: a rolling challenge intro shows the challenge name, not PLAYERS_ROOF/HOUSE.
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = entry.NameKey;
        d.CoinDropEnabled = true;
        // CutScene::ShowShovel 1307-1323: Pogo Party is not excluded -> shovel available.
        d.Presentation!.ShowShovel = true;
        d.Presentation.ShovelAccess = "always";
        return d;
    }

    private static LevelDefinition BuildBobsledBonanza(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        var d = BaseClone("3-6", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "challenge";
        ApplyRetailNonAdventureChooser(d); // v1.1.0 M36: chooser always shown (1051 Board.cpp 1666-1681)
        // Board::PickBackground 958-969: BACKGROUND_3_POOL; 3-6 is the pool level with bobsleds.
        // Challenge::InitZombieWaves 2388-2392: ZOMBIE_BOBSLED + ZOMBIE_ZAMBONI only.
        d.AllowedZombies = new List<string> { "ZOMBIE_BOBSLED_TEAM", "ZOMBONI" };
        AddMiniGameYeti(d, canSpawnYetis);
        // Board::PickZombieWaves 634-635: 40 waves (else branch); no point multiplier.
        ApplyMiniPointWaves(d, data, 40, 1.0);
        // 1051 Board.cpp:2446: Bobsled Bonanza skips the FirstAllowedWave/value gate.
        d.Waves.Points!.IgnoreValueAndFirstAllowedGate = true;
        // Challenge::StartLevel 299-302: first wave countdown 4500.
        d.Waves.FirstCountdown = 4500;
        d.FirstCountdownReplay = 1800;
        d.Waves.FirstCountdownStart = 1800;
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = entry.NameKey;
        d.CoinDropEnabled = true;
        // Challenge::StartLevel 206-216: every non-pool row mIceMinX=400, mIceTimer=0x7FFFFFFF.
        d.BobsledBonanza = new LevelBobsledBonanzaDefinition
        {
            Enabled = true, IceMinX = 400f, IceTicks = int.MaxValue, ExcludePoolRows = true,
        };
        d.Presentation!.ShowShovel = true;
        d.Presentation.ShovelAccess = "always";
        return d;
    }

    private static LevelDefinition BuildZombiesOnSpeed(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        var d = BaseClone("3-8", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "challenge";
        ApplyRetailNonAdventureChooser(d); // v1.1.0 M36: chooser always shown (1051 Board.cpp 1666-1681)
        // Board::PickBackground 958-969: BACKGROUND_3_POOL; 3-8 is the pool level used for this mode.
        // Challenge::InitZombieWaves 2313-2319: NORMAL, CONE, DOLPHIN_RIDER, POLEVAULTER.
        d.AllowedZombies = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "DOLPHIN_RIDER_ZOMBIE", "POLE_VAULTING_ZOMBIE",
        };
        AddMiniGameYeti(d, canSpawnYetis);
        // Board::PickZombieWaves 634-635: 40 waves; no point multiplier.
        ApplyMiniPointWaves(d, data, 40, 1.0);
        // Board::InitZombieWaves 1234-1236: non-adventure default first countdown = 1800.
        d.Waves.FirstCountdown = 1800;
        d.FirstCountdownReplay = 1800;
        d.Waves.FirstCountdownStart = 1800;
        // B18: 1051 street preview scans the composed 40-wave table; add Pole Vaulting (Z_05;
        // base 3-8 types only list Normal/Cone/Dolphin). Yeti only when CanSpawnYetis allows it.
        if (d.Intro?.StreetZombies is not null)
        {
            d.Intro.StreetZombies.Types = new List<string> { "Z_01", "Z_02", "Z_15", "Z_05" };
            if (canSpawnYetis) d.Intro.StreetZombies.Types.Add("Z_20");
        }
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = entry.NameKey;
        // B21 1051 Music.cpp 685-695: GAMEMODE_CHALLENGE_SPEED plays MUSIC_TUNE_MINIGAME_LOONBOON.
        d.Music = new LevelMusicDefinition { Track = "loonboon", LoopOffsetSeconds = 0.0, VolumeDb = d.Music?.VolumeDb ?? -6.0 };
        d.CoinDropEnabled = true;
        // Challenge::Update 1949-1952: Board::UpdateGame runs twice in SCENE_PLAYING.
        d.SpeedChallenge = new LevelSpeedChallengeDefinition { Enabled = true };
        d.Presentation!.ShowShovel = true;
        d.Presentation.ShovelAccess = "always";
        return d;
    }

    private static void ApplyColumnPointWaves(LevelDefinition d, GameData data)
    {
        // Board::PickZombieWaves 630-633: 30 waves; 675: base wave/3+1; 678-691 flag handling;
        // 694-697 Column multiplies points by 6; 754-786 forced zombies. StartLevel 294-298
        // starts at mCurrentWave=9 with a 2400-tick countdown (waves 0..8 are skipped).
        ApplyMiniPointWaves(d, data, 30, 6.0);
        var budgets = d.Waves.Points!.Budgets;
        // B14 / 1051 Board::PutZombieInWave 549-560: every forced COLUMN zombie is charged to
        // the same wave point balance before the random spend loop (LADDER 4 / JACK 3 /
        // GARGANTUAR 10 from zombies.json, never hard-coded). A negative source balance simply
        // ends the while(points>0) loop, so the composer's non-negative SpendBudget clamps to 0.
        var ladderValue = data.Zombies.First(z => z.Id == "LADDER_ZOMBIE").Value;
        var jackValue = data.Zombies.First(z => z.Id == "JACK_IN_THE_BOX_ZOMBIE").Value;
        var gargValue = data.Zombies.First(z => z.Id == "GARGANTUAR").Value;
        foreach (var budget in budgets)
        {
            var wave = budget.Index;
            var forcedCost = 0;
            if (wave % 10 == 5)
                for (var i = 0; i < 10; i++) { budget.ForcedZombies.Add("LADDER_ZOMBIE"); forcedCost += ladderValue; }
            if (wave % 10 == 8)
                for (var i = 0; i < 10; i++) { budget.ForcedZombies.Add("JACK_IN_THE_BOX_ZOMBIE"); forcedCost += jackValue; }
            if (wave == 19)
                for (var i = 0; i < 3; i++) { budget.ForcedZombies.Add("GARGANTUAR"); forcedCost += gargValue; }
            if (wave == 29)
                for (var i = 0; i < 5; i++) { budget.ForcedZombies.Add("GARGANTUAR"); forcedCost += gargValue; }
            budget.SpendBudget = Math.Max(0, budget.PointsAfterMultiplier - forcedCost);
        }
        d.Waves.FirstCountdown = 2400;
        d.Waves.StartIndex = 9;
        // B15: StartLevel overrides only mZombieCountDown (2400); the first-wave start stays 1800.
        d.FirstCountdownReplay = 1800;
        d.Waves.FirstCountdownStart = 1800;
    }

    private static LevelDefinition BuildColumnAsYouSeeEm(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        var d = BaseClone("5-1", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "challenge";
        // Board::PickBackground 981-989: BACKGROUND_5_ROOF; 5-1 supplies roof terrain geometry.
        // Challenge::InitZombieWaves 2419-2425: NORMAL, CONE, PAIL, FOOTBALL.
        d.AllowedZombies = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "FOOTBALL_ZOMBIE",
        };
        AddMiniGameYeti(d, canSpawnYetis);
        ApplyColumnPointWaves(d, data);
        // B17: street preview uses every candidate in the composed 30-wave Column table: allowed
        // NORMAL/CONE/PAIL/FOOTBALL plus forced LADDER/JACK/GARGANTUAR (+Yeti when allowed).
        if (d.Intro?.StreetZombies is not null)
        {
            d.Intro.StreetZombies.Types = new List<string> { "Z_01", "Z_02", "Z_03", "Z_08", "Z_22", "Z_16", "Z_24" };
            if (canSpawnYetis) d.Intro.StreetZombies.Types.Add("Z_20");
        }
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = entry.NameKey;
        // B22 1051 Music.cpp 696-698: GAMEMODE_CHALLENGE_COLUMN plays MUSIC_TUNE_CONVEYER.
        d.Music = new LevelMusicDefinition { Track = "conveyer", LoopOffsetSeconds = 15.998549, VolumeDb = d.Music?.VolumeDb ?? -6.0 };
        // Board::CanPlantAt/Planting 3892-3918: one seed fills the whole column.
        d.ColumnLike = new LevelColumnLikeDefinition { Enabled = true, InterWaveCountdownTicks = 750 };
        // Challenge::InitLevel 143-152: initial cards + mConveyorBeltCounter=1000;
        // UpdateConveyorBelt 1579-1594: six-card pool; 1392-1402: speed multiplier 3.0;
        // 1635-1637: FLOWER_POT ramp (Column max 45).
        d.ConveyorMode = "weighted_pool";
        d.SeedBank = new LevelSeedBankDefinition { Mode = "conveyor", Capacity = 10 };
        d.Conveyor = new LevelConveyorDefinition
        {
            Enabled = true, Free = true, SlotCapacity = 10,
            InitialCards = new List<string>
            {
                "POTATO_MINE", "TALL_NUT", "MELON_PULT", "MAGNET_SHROOM", "COFFEE_BEAN", "MELON_PULT",
            },
            StartCountdownTicks = 1000,
            SpeedMultiplier = 3.0,
            SpawnIntervalTicks = new LevelConveyorSpawnIntervalsDefinition { ByOnBeltCount = MiniConveyorIntervals() },
            Pool = new List<LevelConveyorPoolEntryDefinition>
            {
                new() { CardId = "FLOWER_POT", Weight = 155,
                    CountWeightRamp = new LevelConveyorCountWeightRampDefinition { MinCount = 0, MaxCount = 45, EndWeight = 1 } },
                new() { CardId = "MELON_PULT", Weight = 5 },
                new() { CardId = "CHOMPER", Weight = 5 },
                new() { CardId = "PUMPKIN", Weight = 15 },
                new() { CardId = "JALAPENO", Weight = 10 },
                new() { CardId = "SQUASH", Weight = 10 },
            },
            CrowdWeightRule = new LevelConveyorCrowdRuleDefinition { MinCountFor5 = 3, MinCountFor1 = 4 },
            LastCardHalfWeight = true,
            EntryOffsetX = 515, SpacingPx = 51, SlideTicksPerPixel = 4,
        };
        d.CoinDropEnabled = true;
        d.Presentation!.ShowShovel = true;
        d.Presentation.ShovelAccess = "always";
        return d;
    }

    private static LevelDefinition BuildFinalBoss(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        // 1051 FINAL_BOSS reuses the exact adventure 5-10 definition/board/runtime: BossComponent,
        // conveyor, intro boss enter, summon/fire-ice attacks, waves and award plumbing. Only the
        // original challenge differences are applied here (no separate Boss implementation).
        var d = BaseClone("5-10", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "challenge";
        if (d.Boss is null)
            throw new InvalidOperationException("MiniGame FINAL_BOSS: base 5-10 has no Boss block");
        // Zombie.cpp 697: mBodyHealth = IsAdventureMode() ? 40000 : 60000. The mini-game is a
        // non-adventure mode, so the SAME Z_26 starts with 60000 (and the boss bar reads max/health).
        d.Boss.BodyHealth = 60000;
        // Zombie::TrySpawnLevelAward 7193-7261: non-adventure goes to the challenge reward branch
        // (trophy / gold sunflower / money bag) with COIN_MOTION_FROM_BOSS; never the adventure
        // 5-10 silver sunflower or credits note.
        d.Boss.ReplayReward = null;
        d.Boss.FirstClearDiamonds = 0;
        // Challenge::InitZombieWaves has no FINAL_BOSS branch: the generic non-adventure pool is
        // NORMAL/CONE/PAIL (normal spawning is suppressed by IsFinalBossLevel in UpdateZombieSpawning;
        // the boss summons its own zombies).
        d.AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" };
        AddMiniGameYeti(d, canSpawnYetis);
        // B20 / 1051 Board::PickZombieWaves 616-636: a non-adventure FINAL_BOSS has 40 waves,
        // wave/3+1 points, flags 9/19/29/39 and no introduction/missing/GARGANTUAR adds (the
        // mLevel==50 GARGANTUAR branch is adventure-only, mLevel=0 in challenge). The composed
        // table is still produced at InitLevel so the shared RNG draws match the source; wave
        // spawning remains suppressed by Boss.SuppressNormalWaves.
        ApplyMiniPointWaves(d, data, 40, 1.0);
        d.Waves.FirstCountdown = 1800;
        d.FirstCountdownReplay = 1800;
        d.Waves.FirstCountdownStart = 1800;
        // B25: CutScene::StartLevelIntro 918-941 stops all music for a no-Dave FINAL_BOSS; the
        // brainiac theme starts at aTimeSeedBankOnStart (10000) in R165BossIntro.
        if (d.Intro is not null) d.Intro.Music = null;
        if (d.Intro?.HouseLabel is not null) d.Intro.HouseLabel.TextKey = entry.NameKey;
        // CutScene::ShowShovel excludes neither Final Boss (adventure nor challenge).
        d.Presentation!.ShowShovel = true;
        d.Presentation.ShovelAccess = "always";
        // Keep the 5-10 conveyor exactly: initial 4 cards, counter 1000, speed 0.875, six-card
        // pool and crowd/last-card rules; also keep the 5-10 intro boss-entry timeline.
        return d;
    }
}
