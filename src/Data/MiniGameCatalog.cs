using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>One original MiniGames-page cell (ChallengeScreen.cpp gChallengeDefs, CHALLENGE_PAGE_CHALLENGE).</summary>
public sealed class MiniGameMenuEntry
{
    /// <summary>Original gChallengeDefs.mChallengeMode suffix, e.g. WALLNUT_BOWLING.</summary>
    public string Key { get; init; } = string.Empty;
    /// <summary>Stable R165 route/record id; empty for a non-playable placeholder.</summary>
    public string LevelId { get; init; } = string.Empty;
    /// <summary>LawnStrings key from the original mChallengeName (brackets stripped).</summary>
    public string NameKey { get; init; } = string.Empty;
    /// <summary>English fallback shown in the original menu.</summary>
    public string DisplayName { get; init; } = string.Empty;
    public int Row { get; init; }
    public int Col { get; init; }
    public int IconIndex { get; init; }
    /// <summary>True only for the three modes implemented by R165 (the other 17 are visible placeholders).</summary>
    public bool Playable { get; init; }
    /// <summary>0-based original Challenge page index = Row*5+Col (used by MoreTrophiesNeeded).</summary>
    public int PageIndex => Row * 5 + Col;
}

/// <summary>
/// R165 MiniGames catalogue + data variants. The 20 entries mirror the original MiniGames page
/// (ChallengeScreen.cpp 39-111, page CHALLENGE_PAGE_CHALLENGE). Only the three modes whose board
/// rules already exist in the adventure port are executable here: Wall-nut Bowling (adventure 1-5),
/// Big Trouble Little Zombie (3-5) and Whack a Zombie (2-5). The 17 other entries are placeholders.
/// Scary Potter is NOT here: ChallengeScreen.cpp 90-99 puts it on CHALLENGE_PAGE_PUZZLE.
///
/// The executable definitions are built from the adventure definition and then override every
/// original MiniGame-vs-Adventure difference (Board::PickZombieWaves / Challenge::InitZombieWaves /
/// Challenge::InitLevel / StartLevel / UpdateConveyorBelt and the menu/clear rewards). The 50
/// adventure JSON files remain untouched.
/// </summary>
public static partial class MiniGameCatalog
{
    public const string PageId = "minigames";
    public const string WallnutBowlingLevelId = "MG-WALLNUT_BOWLING";
    public const string LittleTroubleLevelId = "MG-LITTLE_TROUBLE";
    public const string WhackAZombieLevelId = "MG-WHACK_A_ZOMBIE";
    public const string RecordKeyPrefix = "MG-";

    private static readonly MiniGameMenuEntry[] Entries =
    {
        Playable(0, "WAR_AND_PEAS", WarAndPeasLevelId, "ZomBotany", 0),
        Playable(1, "WALLNUT_BOWLING", WallnutBowlingLevelId, "Wall-nut Bowling", 6, "WALL_NUT_BOWLING"),
        Playable(2, "SLOT_MACHINE", SlotMachineLevelId, "Slot Machine", 2),
        Playable(3, "ITS_RAINING_SEEDS", RainingSeedsLevelId, "It's Raining Seeds", 3),
        Playable(4, "BEGHOULED", BeghouledLevelId, "Beghouled", 1),
        Playable(5, "INVISIGHOUL", InvisiGhoulLevelId, "Invisi-ghoul", 8),
        Playable(6, "SEEING_STARS", SeeingStarsLevelId, "Seeing Stars", 5),
        Playable(7, "ZOMBIQUARIUM", ZombiquariumLevelId, "Zombiquarium", 7),
        Playable(8, "BEGHOULED_TWIST", BeghouledTwistLevelId, "Beghouled Twist", 20),
        Playable(9, "LITTLE_TROUBLE", LittleTroubleLevelId, "Big Trouble Little Zombie", 12),
        Playable(10, "PORTAL_COMBAT", PortalCombatLevelId, "Portal Combat", 15),
        Playable(11, "COLUMN_AS_YOU_SEE_EM", ColumnAsYouSeeEmLevelId, "Column Like You See 'Em", 4),
        Playable(12, "BOBSLED_BONANZA", BobsledBonanzaLevelId, "Bobsled Bonanza", 17),
        Playable(13, "ZOMBIES_ON_SPEED", ZombiesOnSpeedLevelId, "Zombies on Speed", 18),
        Playable(14, "WHACK_A_ZOMBIE", WhackAZombieLevelId, "Whack a Zombie", 16),
        Playable(15, "LAST_STAND", LastStandLevelId, "Last Stand", 21),
        Playable(16, "WAR_AND_PEAS_2", WarAndPeas2LevelId, "ZomBotany 2", 0),
        Playable(17, "WALL_NUT_BOWLING_EXTREME", WallnutBowling2LevelId, "Wall-nut Bowling Extreme", 6),
        Playable(18, "POGO_PARTY", PogoPartyLevelId, "Pogo Party", 14),
        Playable(19, "FINAL_BOSS", FinalBossLevelId, "Dr. Zomboss's Revenge", 19),
    };

    private static MiniGameMenuEntry Row(int pageIndex, string key, string displayName, int icon)
    {
        return new MiniGameMenuEntry
        {
            Key = key, NameKey = key, DisplayName = displayName, Row = pageIndex / 5, Col = pageIndex % 5,
            IconIndex = icon, Playable = false, LevelId = string.Empty,
        };
    }

    private static MiniGameMenuEntry Playable(int pageIndex, string key, string levelId, string displayName, int icon, string? nameKey = null)
    {
        return new MiniGameMenuEntry
        {
            Key = key, NameKey = nameKey ?? key, DisplayName = displayName, Row = pageIndex / 5, Col = pageIndex % 5,
            IconIndex = icon, Playable = true, LevelId = levelId,
        };
    }

    /// <summary>All 20 original MiniGames-page cells in row-major order.</summary>
    public static IReadOnlyList<MiniGameMenuEntry> AllEntries => Entries;
    /// <summary>Only the three implemented, playable entries (Wall-nut Bowling, Little Trouble, Whack a Zombie).</summary>
    public static IReadOnlyList<MiniGameMenuEntry> PlayableEntries => Entries.Where(entry => entry.Playable).ToArray();

    public static bool IsMiniGameLevelId(string? levelId) =>
        FindPlayable(levelId) is not null;

    public static MiniGameMenuEntry? FindPlayable(string? levelId)
    {
        var id = levelId?.Trim() ?? string.Empty;
        return Entries.FirstOrDefault(entry => entry.Playable &&
            string.Equals(entry.LevelId, id, StringComparison.OrdinalIgnoreCase));
    }

    public static MiniGameMenuEntry? FindByKey(string? key)
    {
        var id = key?.Trim() ?? string.Empty;
        return Entries.FirstOrDefault(entry => string.Equals(entry.Key, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// R165 scope decision (lead confirmed A+C): the three implemented modes are all directly
    /// enterable, because the 17 non-playable placeholders cannot supply the original sequential
    /// trophy unlocks. The UI still shows the original 20-cell page and locks the 17 placeholders.
    /// This method is the single place where the scope exception is expressed.
    /// </summary>
    public static bool IsUnlockedForR165(string? levelId) => FindPlayable(levelId) is not null;

    /// <summary>Original ChallengeScreen::MoreTrophiesNeeded for a Challenge-page cell. Kept for
    /// parity/tests and for the future when all 20 entries are playable: before AdventureFinished
    /// cells 0..2 are free; after it the unlocked prefix is 3 + GetNumTrophies(page).</summary>
    public static int MoreTrophiesNeededOriginal(int pageIndex, bool adventureFinished, int pageTrophies)
    {
        if (!adventureFinished)
            return pageIndex < 3 ? 0 : pageIndex == 3 ? 1 : 2;
        var unlockedPrefix = 3 + Math.Max(0, pageTrophies);
        return pageIndex >= unlockedPrefix ? pageIndex - unlockedPrefix + 1 : 0;
    }

    /// <summary>
    /// Constructs the standalone MiniGame variant for one of the three ids. Returns null when the
    /// id is not a playable entry. The base definition is loaded live from the current GameData, so
    /// the variant inherits any external data override, then applies the source-exact MiniGame diffs.
    /// </summary>
    public static LevelDefinition? ResolveDefinition(string? levelId, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(data);
        var entry = FindPlayable(levelId);
        if (entry is null)
            return null;
        return entry.LevelId switch
        {
            WallnutBowlingLevelId => BuildWallnutBowling(entry, data, canSpawnYetis),
            LittleTroubleLevelId => BuildLittleTrouble(entry, data),
            WhackAZombieLevelId => BuildWhackAZombie(entry, data),
            RainingSeedsLevelId => BuildRainingSeeds(entry, data, canSpawnYetis),
            SeeingStarsLevelId => BuildSeeingStars(entry, data, canSpawnYetis),
            ColumnAsYouSeeEmLevelId => BuildColumnAsYouSeeEm(entry, data, canSpawnYetis),
            BobsledBonanzaLevelId => BuildBobsledBonanza(entry, data, canSpawnYetis),
            ZombiesOnSpeedLevelId => BuildZombiesOnSpeed(entry, data, canSpawnYetis),
            WallnutBowling2LevelId => BuildWallnutBowling2(entry, data, canSpawnYetis),
            PogoPartyLevelId => BuildPogoParty(entry, data, canSpawnYetis),
            FinalBossLevelId => BuildFinalBoss(entry, data, canSpawnYetis),
            LastStandLevelId => BuildLastStand(entry, data),
            BeghouledLevelId => BuildBeghouled(entry, data, canSpawnYetis),
            BeghouledTwistLevelId => BuildBeghouledTwist(entry, data, canSpawnYetis),
            ZombiquariumLevelId => BuildZombiquarium(entry, data, canSpawnYetis),
            SlotMachineLevelId => BuildSlotMachine(entry, data, canSpawnYetis),
            InvisiGhoulLevelId => BuildInvisiGhoul(entry, data, canSpawnYetis),
            PortalCombatLevelId => BuildPortalCombat(entry, data, canSpawnYetis),
            WarAndPeasLevelId => BuildWarAndPeas(entry, data, canSpawnYetis),
            WarAndPeas2LevelId => BuildWarAndPeas2(entry, data, canSpawnYetis),
            _ => null,
        };
    }

    private static LevelDefinition BaseClone(string baseId, MiniGameMenuEntry entry, GameData data)
    {
        var source = data.Levels.FirstOrDefault(level =>
            string.Equals(level.Id, baseId, StringComparison.Ordinal))?.Definition
            ?? throw new InvalidOperationException($"MiniGame {entry.Key}: base adventure level {baseId} is missing");
        var clone = CloneDefinition(source);
        // Keep the base Index: LevelPlan.Index is only used for presentation hooks; a new index would
        // collide with the 1..50 adventure catalog. Id + ChallengeModeId are the variant identity.
        clone.Id = entry.LevelId;
        clone.DisplayName = entry.DisplayName;
        clone.ChallengeModeId = entry.LevelId;
        clone.Reward = null;
        clone.NextLevel = string.Empty;
        clone.Completion = null;
        clone.Tutorial = null;
        clone.Chooser = null;
        clone.Dave = null;             // no adventure tutorial dialogue, no 1-5 preseed
        clone.SpecialEvents = new List<LevelSpecialEventDefinition>();
        clone.FinishedAdventureReplaySchedule = false;
        clone.FirstCountdownReplay = 0;
        if (clone.Ui is not null)
        {
            clone.Ui.Label = entry.DisplayName;
            clone.Ui.LabelArt = string.Empty;
            clone.Ui.LabelArtMeter = string.Empty;
        }
        if (clone.Presentation is not null)
        {
            clone.Presentation.ShowShovel = false;
            clone.Presentation.ShowShovelInIntro = false;
            clone.Presentation.ShovelAccess = ShovelPolicy.AccessUnlock;
            clone.Presentation.ShovelTutorial = null;
        }
        return clone;
    }

    private static LevelDefinition BuildWallnutBowling(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        var d = BaseClone("1-5", entry, data);
        // Challenge::InitZombieWaves 2454-2463: the standalone pool is all five types. Adventure
        // first-run uses InitZombieWavesForLevel(5) -> only NORMAL+CONE, so this is a real diff.
        d.AllowedZombies = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE",
        };
        // Challenge::InitZombieWaves 2489-2490: CanSpawnYetis adds YETI to mZombieAllowed for
        // Wall-nut Bowling (excluded only for Whack and Little Trouble). PickZombieType's normal
        // weighted spend then includes YETI pickWeight=1 / value4; non-adventure has no intro
        // forced Yeti (GetIntroducedZombieType 2381 returns INVALID).
        if (canSpawnYetis)
            d.AllowedZombies.Add("ZOMBIE_YETI");
        // Board::PickZombieWaves 625-629/698-700: 20 waves, x4 points, flags at 9/19; no final
        // PutInMissingZombies (749-753 is AdventureMode-only).
        ApplyMiniPointWaves(d, data, 20, 4.0);
        // CutScene: Wallnut Bowling is a non-scrolling minigame; with no Dave dialog StartLevelIntro
        // takes CancelIntro 859-863, i.e. straight into battle. Adventure first-run instead has Dave
        // 2400 (and Challenge::InitLevel 167-172 preseeded three Peashooters on first-time 1-5).
        d.Intro = null;
        d.Lawn = null;
        d.FirstCountdownReplay = 200;  // Challenge::StartLevel 217-224 always resets to 200
        // Board::CanDropLoot 9232-9235 is true in non-adventure modes; first-time 1-5 has
        // CoinDropEnabled=false only because IsFirstTimeAdventureMode&&mLevel<11. Standalone
        // bowling still blocks MONEY via CoinRules(WallnutBowling), but can drop suns.
        d.CoinDropEnabled = true;
        if (d.WallnutBowling is not null)
        {
            d.WallnutBowling.ShowStripeFromIntro = false; // Challenge only sets mShowBowlingLine at StartLevel
        }
        if (d.Waves is not null)
        {
            d.Waves.FirstCountdown = 200; // Challenge::StartLevel 217-224
        }
        return d;
    }

    private static LevelDefinition BuildLittleTrouble(MiniGameMenuEntry entry, GameData data)
    {
        var d = BaseClone("3-5", entry, data);
        // Challenge::InitZombieWaves 2347-2353 -> same four allowed types as adventure 3-5.
        // Board::PickZombieWaves 630-633/698-700: standalone Little Trouble = 30 waves, x4, flags
        // every 10; no Adventure-only PutInMissingZombies on the final wave.
        ApplyMiniPointWaves(d, data, 30, 4.0);
        d.FirstCountdownReplay = 200;  // Challenge::StartLevel 233-238
        if (d.Waves is not null)
        {
            d.Waves.FirstCountdown = 200;
        }
        // Little Trouble is not in CutScene::IsNonScrollingCutscene(619-633): the standalone
        // mode still plays the pool intro/ReadySetPlant, but with no Dave (mCrazyDaveTime=0) and
        // only 550-tick mower entry. Its house message is the challenge title (897-900), not
        // PLAYERS_HOUSE. Base 3-5 has Dave startKey 701, which the BaseClone above removes.
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = "LITTLE_TROUBLE";
        // ShowShovel() excludes Wall-nut/Whack but not Little Trouble; in Challenge mode
        // IsFirstTimeAdventureMode() is false, so its '!first-time or level>4' branch always
        // exposes the shovel even on a fresh profile. Force access=always for this standalone
        // variant (3-5's JSON relies on the default unlock token, which direct R165 entry skips).
        d.Presentation!.ShowShovel = true;
        d.Presentation.ShovelAccess = "always";
        return d;
    }

    private static LevelDefinition BuildWhackAZombie(MiniGameMenuEntry entry, GameData data)
    {
        var d = BaseClone("2-5", entry, data);
        d.IsMinigame = true;
        // Board::InitLevel 1521-1526: adventure 2-5's third seed is CHERRY_BOMB, standalone mode
        // gets ICE_SHROOM. Same fixed three-slot bank otherwise (POTATO_MINE, GRAVE_BUSTER, ICE_SHROOM).
        if (d.SeedBank is not null && d.SeedBank.Seeds.Count > 2)
            d.SeedBank.Seeds[2] = "ICE_SHROOM";
        else if (d.SeedBank is not null)
        {
            d.SeedBank.Mode = "locked";
            d.SeedBank.Capacity = 3;
            d.SeedBank.Seeds = new List<string> { "POTATO_MINE", "GRAVE_BUSTER", "ICE_SHROOM" };
        }
        // Board::PickZombieWaves 623-624: standalone Whack a Zombie = 12 waves (adventure 2-5 is 8,
        // Board.cpp 603-605). Challenge::WhackAZombieSpawning uses the 1..12 curve for phases.
        // B29: 1051 Board::InitZombieWaves 1223 still calls PickZombieWaves for Whack (12 waves,
        // Challenge::InitZombieWaves 2382-2387 NORMAL/CONE/PAIL, 2489 excludes Yeti from Whack,
        // wave/3+1, no multiplier, flags at 9). The table is never used for Whack spawning, but
        // its weighted picks are drawn on the shared board RNG and must exist.
        d.AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" };
        ApplyMiniPointWaves(d, data, 12, 1.0);
        if (d.WhackAZombie is not null)
            d.WhackAZombie.WaveCount = 12;
        d.FirstCountdownReplay = 200;
        // Non-scrolling cutscene with no Dave => CancelIntro immediately, straight into Battle.
        d.Intro = null;
        d.Lawn = null;
        return d;
    }

    /// <summary>
    /// Board::PickZombieWaves for a standalone Challenge page mode (IsAdventureMode()==false):
    /// mLevel=0, base points=wave/3+1, flags every 10, flag plain=min(points,8) then *2.5,
    /// then the mode multiplier. Critically, PutInMissingZombies is ONLY called in adventure
    /// (Board.cpp 749-753), so the final-wave spend is not reduced by the zombie pool.
    /// </summary>
    private static void ApplyMiniPointWaves(LevelDefinition d, GameData data, int waveCount, double multiplier)
    {
        if (d.Waves?.Points is null)
            throw new InvalidOperationException($"MiniGame {d.Id}: base definition has no points waves");
        var points = d.Waves.Points;
        var flags = Enumerable.Range(0, waveCount).Where(i => i % 10 == 9).ToList();
        var zombies = data.Zombies.ToDictionary(z => z.Id, StringComparer.Ordinal);
        if (!zombies.TryGetValue(points.FlagPlainZombie, out var plainDef) ||
            !zombies.TryGetValue(points.FlagZombie, out var flagDef))
            throw new InvalidOperationException($"MiniGame {d.Id}: flag zombie ids do not resolve");
        var budgets = new List<LevelWaveBudgetDefinition>(waveCount);
        for (var wave = 0; wave < waveCount; wave++)
        {
            var isFlag = flags.Contains(wave);
            var basePoints = wave / 3 + 1;
            var plainNormals = 0;
            var spent = basePoints;
            var forced = new List<string>();
            if (isFlag)
            {
                plainNormals = Math.Min(spent, Math.Max(0, points.FlagPlainZombieCap));
                spent = (int)(spent * points.FlagPointMultiplier); // Board.cpp 681: integer truncation
                for (var n = 0; n < plainNormals; n++)
                {
                    forced.Add(points.FlagPlainZombie);
                    spent -= plainDef.Value;
                }
                forced.Add(points.FlagZombie);
                spent -= flagDef.Value;
            }
            var afterFlag = spent;
            var afterMultiply = (int)(spent * multiplier);
            budgets.Add(new LevelWaveBudgetDefinition
            {
                Index = wave,
                IsFlag = isFlag,
                BasePoints = basePoints,
                PlainNormals = plainNormals,
                PointsAfterFlag = afterFlag,
                PointMultiplier = multiplier,
                PointsAfterMultiplier = afterMultiply,
                IntroZombie = null, // GetIntroducedZombieType is AdventureMode-only (Board.cpp 2381)
                ForcedZombies = forced,
                MissingZombies = new List<string>(), // Board.cpp 749-753: AdventureMode-only
                PointsAfterMissing = afterMultiply,
                SpendBudget = afterMultiply,
            });
        }
        d.Waves.Count = waveCount;
        d.Waves.FirstCountdown = 200;
        if (d.Waves.Script is not null)
            d.Waves.Script.Clear();
        points.BasePoints = 1;
        points.PointsEveryWaves = 3;
        points.PointsStep = 1;
        points.FlagWaves = flags;
        points.FlagWaveEvery = 10;
        points.FinalWaveAddAllAllowed = false;
        points.PointMultiplier = multiplier;
        points.Budgets = budgets;
        points.Introduction = new LevelIntroductionDefinition { Zombie = string.Empty, AddAtHalf = false, AddAtFinal = false };
    }

    private static readonly JsonSerializerOptions CloneOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Deep copy of a LevelDefinition through its public JSON shape (types stay identical to loader data).</summary>
    public static LevelDefinition CloneDefinition(LevelDefinition source)
    {
        var json = JsonSerializer.Serialize(source);
        return JsonSerializer.Deserialize<LevelDefinition>(json, CloneOptions)
               ?? throw new InvalidOperationException("MiniGame clone failed");
    }
}
