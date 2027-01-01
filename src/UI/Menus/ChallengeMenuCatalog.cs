using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

public enum ChallengeMenuPage
{
    Minigames,
    Puzzle,
    Survival,
    /// <summary>Original ChallengePage.CHALLENGE_PAGE_LIMBO: every cell is a locked R165 placeholder.</summary>
    Limbo,
}

/// <summary>1051 ChallengeScreen::DrawButton state driven by AccomplishmentsNeeded().</summary>
public enum ChallengeGate
{
    /// <summary>AccomplishmentsNeeded &lt;= 0: real icon + name, enterable.</summary>
    Unlocked,
    /// <summary>AccomplishmentsNeeded == 1: grey icon, '?', lock.png and the original unlock tooltip; not enterable.</summary>
    NeedsOneTrophy,
    /// <summary>AccomplishmentsNeeded &gt;= 2: Challenge_Blank only; no frame/name/lock/tooltip and not enterable.</summary>
    Hidden,
}

/// <summary>One visible cell of the original ChallengeScreen page (ChallengeScreen.cpp).</summary>
public sealed class ChallengeMenuEntry
{
    public ChallengeMenuPage Page { get; init; }
    public int Row { get; init; }
    public int Col { get; init; }
    public int IconIndex { get; init; }
    public string NameKey { get; init; } = string.Empty;
    /// <summary>Stable LevelScene levelId (also the ChallengeRecords key). Empty for a placeholder.</summary>
    public string LevelId { get; init; } = string.Empty;
    /// <summary>R165: true only for an implemented, enterable mode.</summary>
    public bool Playable { get; init; }
    public bool IsEndless { get; init; }
    public int PageIndex => Row * 5 + Col;
    public bool IsPlaceholder => !Playable || string.IsNullOrEmpty(LevelId);
}

/// <summary>
/// R165 menu-side view of the three original ChallengeScreen pages. Layout (row/col/icon) is
/// copied from gChallengeDefs in PvZ-Portable ChallengeScreen.cpp (1.0.0.1051).
///  - MiniGames: 20 original cells, 3 R165-playable (in-memory MiniGameCatalog table).
///  - Puzzle: the 10 Scary Potter cells (row0/1) + the 10 I, Zombie cells (row2/3), all 20
///    playable (v1.0.28: I, Zombie 1..9 + Endless added from gChallengeDefs 76-85).
///  - Survival: the 11 cells the original page actually shows (5 normal + 5 hard + Pool Endless at r2c2).
/// Trophy counts follow LaunchApp::HasBeatenChallenge/GetNumTrophies: survival normal needs 5 flags,
/// hard 10; endless never earns a trophy; the page totals stay the original 20 / 18 / 10.
/// </summary>
public static class ChallengeMenuCatalog
{
    public const string PageMinigames = "minigames";
    public const string PagePuzzle = "puzzle";
    public const string PageSurvival = "survival";
    public const string PageLimbo = "limbo";

    public static readonly IReadOnlyList<string> PageIds = new[] { PageMinigames, PagePuzzle, PageSurvival, PageLimbo };

    /// <summary>Original enum order (ConstEnums.h ChallengePage): SURVIVAL=0, CHALLENGE=1,
    /// LIMBO=2, PUZZLE=3. ChallengeScreen.cpp 138-153 builds mPageButton in this order at
    /// (200+100*index, 540, 100, 75); the label is [PAGE_X] with the enum index, except LIMBO
    /// which uses GetString("LIMBO_PAGE_BUTTON", "Limbo Page") (the key has no LawnStrings row,
    /// so the source fallback "Limbo Page" is what the original renders).</summary>
    public static readonly IReadOnlyList<string> PageTabOrder = new[] { PageSurvival, PageMinigames, PageLimbo, PagePuzzle };
    public const int PageTabCount = 4;
    public const string LimboPageLabel = "Limbo Page";

    public static Rect2 PageTabRect(int index) => new(200f + 100f * index, 540f, 100f, 75f);

    public static string PageTabLabel(int index, bool chinese)
    {
        if (index == 2) return LimboPageLabel;
        var template = ChallengeMenuStrings.Get("PAGE_X", chinese, "PAGE {PAGE}");
        return template.Replace("{PAGE}", index.ToString(), StringComparison.Ordinal);
    }

    public static bool IsPageTabCurrent(int index, string page) =>
        index >= 0 && index < PageTabOrder.Count &&
        string.Equals(PageTabOrder[index], NormalizePage(page), StringComparison.Ordinal);

    /// <summary>Original ChallengeScreen::ShowPageButtons() (retail 1.0.0.1051: mTodCheatKeys &amp;&amp;
    /// page != SURVIVAL &amp;&amp; page != PUZZLE; same as mCheatKeys in the portable reference).
    /// With cheat keys off — normal play — NO page button is ever visible.</summary>
    public static bool ShowPageButtons(bool cheatKeys, string page)
    {
        var normalized = NormalizePage(page);
        return cheatKeys && (normalized == PageMinigames || normalized == PageLimbo);
    }

    /// <summary>Original UpdateButtons SetVisible for one mPageButton (portable 360-378):
    /// CHALLENGE button iff cheat paging is enabled; LIMBO button iff cheat paging is enabled
    /// or the 5-click limbo unlock is set. SURVIVAL and PUZZLE buttons are never shown in retail.</summary>
    public static bool IsPageTabVisible(int index, string page, bool cheatKeys, bool limboUnlocked = false)
    {
        var cheatPaging = ShowPageButtons(cheatKeys, page);
        return (index == 1 && cheatPaging) || (index == 2 && (cheatPaging || limboUnlocked));
    }

    // Declaration order matters: C# runs static field initializers in textual order.
    private static readonly string[] SurvivalLevelIds =
    {
        "survival-day", "survival-night", "survival-pool", "survival-fog", "survival-roof",
        "survival-day-hard", "survival-night-hard", "survival-pool-hard", "survival-fog-hard", "survival-roof-hard",
    };

    private static readonly string[] SurvivalNameKeys =
    {
        "SURVIVAL_DAY_NORMAL", "SURVIVAL_NIGHT_NORMAL", "SURVIVAL_POOL_NORMAL", "SURVIVAL_FOG_NORMAL", "SURVIVAL_ROOF_NORMAL",
        "SURVIVAL_DAY_HARD", "SURVIVAL_NIGHT_HARD", "SURVIVAL_POOL_HARD", "SURVIVAL_FOG_HARD", "SURVIVAL_ROOF_HARD",
    };

    // Original gChallengeDefs CHALLENGE_PAGE_LIMBO cells, row-major. Source lines in the
    // portable ChallengeScreen.cpp: 75-89, 110-111. R2C3 holds both SQUIRREL and INTRO in the
    // original table (same icon 10, both would be a locked "?" placeholder here), so the 20
    // unique cells use SQUIRREL. None of these is implemented in the R165 scope -> all locked.
    private static readonly int[] LimboIcons =
    {
        0, 1, 2, 3, 4,
        5, 6, 7, 8, 11,
        10, 13, 9, 10, 10,
        10, 10, 10, 10, 10,
    };

    private static readonly string[] LimboNameKeys =
    {
        "ART_CHALLENGE_WALL_NUT", "SUNNY_DAY", "UNSODDED", "BIG_TIME", "ART_CHALLENGE_SUNFLOWER",
        "AIR_RAID", "ICE_LEVEL", "ZEN_GARDEN", "HIGH_GRAVITY", "GRAVE_DANGER",
        "CAN_YOU_DIG_IT", "DARK_STORMY_NIGHT", "BUNGEE_BLITZ", "Squirrel", "Tree of Wisdom",
        "SURVIVAL_DAY_ENDLESS", "SURVIVAL_NIGHT_ENDLESS", "SURVIVAL_FOG_ENDLESS", "SURVIVAL_ROOF_ENDLESS", "Upsell",
    };

    private static readonly ChallengeMenuEntry[] MinigamesEntries = BuildMinigames();
    private static readonly ChallengeMenuEntry[] PuzzleEntries = BuildPuzzle();
    private static readonly ChallengeMenuEntry[] SurvivalEntries = BuildSurvival();
    private static readonly ChallengeMenuEntry[] LimboEntries = BuildLimbo();

    private static ChallengeMenuEntry[] BuildMinigames()
    {
        var list = new List<ChallengeMenuEntry>();
        foreach (var source in MiniGameCatalog.AllEntries)
        {
            // Original mChallengeName key is [WALL_NUT_BOWLING] (with that extra underscore);
            // MiniGameCatalog's Key/NameKey for the playable Wall-nut Bowling is WALLNUT_BOWLING.
            var nameKey = string.Equals(source.NameKey, "WALLNUT_BOWLING", StringComparison.Ordinal)
                ? "WALL_NUT_BOWLING"
                : source.NameKey;
            list.Add(new ChallengeMenuEntry
            {
                Page = ChallengeMenuPage.Minigames,
                Row = source.Row,
                Col = source.Col,
                IconIndex = source.IconIndex,
                NameKey = nameKey,
                // v1.0.21: every one of the 20 original cells owns its persisted record key
                // (MG-<original gChallengeDefs suffix>); r165-minigame uses the same convention.
                // Playable only says whether the port can enter the mode, never whether a record
                // or trophy exists, so gating/trophy counts work while the remaining modes land.
                LevelId = !string.IsNullOrEmpty(source.LevelId) ? source.LevelId : "MG-" + source.Key,
                Playable = source.Playable,
                IsEndless = false,
            });
        }
        return list.ToArray();
    }

    private static ChallengeMenuEntry[] BuildPuzzle()
    {
        // ChallengeScreen.cpp gChallengeDefs: SCARY_POTTER_1..9 at row0 col0..4 / row1 col0..3,
        // SCARY_POTTER_ENDLESS at row1 col4. Icon cel 10 for all ten. Page suffix order is row-major.
        var list = new List<ChallengeMenuEntry>();
        for (var i = 0; i < 10; i++)
        {
            var endless = i == 9;
            list.Add(new ChallengeMenuEntry
            {
                Page = ChallengeMenuPage.Puzzle,
                Row = i / 5,
                Col = i % 5,
                IconIndex = 10,
                NameKey = endless ? "SCARY_POTTER_ENDLESS" : $"SCARY_POTTER_{i + 1}",
                LevelId = endless ? "P-SP-ENDLESS" : $"P-SP-{i + 1}",
                Playable = true,
                IsEndless = endless,
            });
        }
        // v1.0.28: gChallengeDefs 76-85 — I, Zombie 1..9 + I, Zombie Endless on the Puzzle
        // page, rows 2/3 cols 0..4 (page-index 10..19), icon cel 11 for all ten. LevelIds are
        // the documented runtime convention izombie-1..9 / izombie-endless (r165-vasebreaker).
        for (var i = 0; i < 10; i++)
        {
            var endless = i == 9;
            list.Add(new ChallengeMenuEntry
            {
                Page = ChallengeMenuPage.Puzzle,
                Row = 2 + i / 5,
                Col = i % 5,
                IconIndex = 11,
                NameKey = endless ? "I_ZOMBIE_ENDLESS" : $"I_ZOMBIE_{i + 1}",
                LevelId = endless ? "izombie-endless" : $"izombie-{i + 1}",
                Playable = true,
                IsEndless = endless,
            });
        }
        return list.ToArray();
    }

    private static ChallengeMenuEntry[] BuildSurvival()
    {
        var list = new List<ChallengeMenuEntry>();
        for (var i = 0; i < 10; i++)
        {
            list.Add(new ChallengeMenuEntry
            {
                Page = ChallengeMenuPage.Survival,
                Row = i / 5,
                Col = i % 5,
                IconIndex = i,
                NameKey = SurvivalNameKeys[i],
                LevelId = SurvivalLevelIds[i],
                Playable = true,
                IsEndless = false,
            });
        }
        // GAMEMODE_SURVIVAL_ENDLESS_STAGE_3 (Pool Endless) is the only endless cell on the original
        // Survival page: row 2, col 2 (x=38+310, y=125+290). The other four endless ids live on the
        // hidden LIMBO page and are intentionally not shown here.
        list.Add(new ChallengeMenuEntry
        {
            Page = ChallengeMenuPage.Survival,
            Row = 2,
            Col = 2,
            IconIndex = 10,
            NameKey = "SURVIVAL_POOL_ENDLESS",
            LevelId = "survival-endless",
            Playable = true,
            IsEndless = true,
        });
        return list.ToArray();
    }

    private static ChallengeMenuEntry[] BuildLimbo()
    {
        var list = new List<ChallengeMenuEntry>();
        for (var i = 0; i < 20; i++)
        {
            list.Add(new ChallengeMenuEntry
            {
                Page = ChallengeMenuPage.Limbo,
                Row = i / 5,
                Col = i % 5,
                IconIndex = LimboIcons[i],
                NameKey = LimboNameKeys[i],
                LevelId = string.Empty,
                Playable = false,
                IsEndless = false,
            });
        }
        return list.ToArray();
    }

    public static string NormalizePage(string? page)
    {
        var key = (page ?? string.Empty).Trim().ToLowerInvariant();
        return key switch
        {
            "minigame" or "mini-games" or "minigames" or "challenge" or "challenges" => PageMinigames,
            "puzzle" or "puzzles" or "vasebreaker" or "scary_potter" or "scary-potter" => PagePuzzle,
            "survival" => PageSurvival,
            "limbo" or "limbo_page" or "limbo-page" or "limbo page" => PageLimbo,
            _ => string.Empty,
        };
    }

    public static ChallengeMenuPage ToPageEnum(string? page) => NormalizePage(page) switch
    {
        PagePuzzle => ChallengeMenuPage.Puzzle,
        PageSurvival => ChallengeMenuPage.Survival,
        PageLimbo => ChallengeMenuPage.Limbo,
        _ => ChallengeMenuPage.Minigames,
    };

    public static IReadOnlyList<ChallengeMenuEntry> EntriesFor(string page) => NormalizePage(page) switch
    {
        PagePuzzle => PuzzleEntries,
        PageSurvival => SurvivalEntries,
        PageMinigames => MinigamesEntries,
        PageLimbo => LimboEntries,
        _ => Array.Empty<ChallengeMenuEntry>(),
    };

    public static string TitleKeyFor(string page) => NormalizePage(page) switch
    {
        PageSurvival => "PICK_AREA",
        PagePuzzle => "SCARY_POTTER",
        _ => "PICK_CHALLENGE",
    };

    /// <summary>Original ChallengeScreen::Draw trophy denominator: 20 / 18 / 10.</summary>
    public static int TrophyTotalFor(string page) => NormalizePage(page) switch
    {
        PageSurvival => 10,
        PagePuzzle => 18,
        PageMinigames => 20,
        _ => 0,
    };

    /// <summary>Original ChallengeScreen startup tile rectangle (page-local, 800x600).</summary>
    public static Rect2 TileRect(ChallengeMenuEntry entry)
    {
        var x = 38f + entry.Col * 155f;
        var y = entry.Page == ChallengeMenuPage.Survival ? 125f + entry.Row * 145f : 93f + entry.Row * 119f;
        return new Rect2(x, y, 104f, 115f);
    }

    /// <summary>ChallengeScreen.cpp DrawButton: icon at tile+(13,4), frame at tile+(-6,-2).</summary>
    public static bool TryGetRecord(IReadOnlyDictionary<string, int>? records, string? levelId, out int value)
    {
        value = 0;
        if (records == null || string.IsNullOrEmpty(levelId))
            return false;
        if (records.TryGetValue(levelId!, out value))
            return true;
        foreach (var pair in records)
        {
            if (string.Equals(pair.Key, levelId, StringComparison.OrdinalIgnoreCase))
            {
                value = pair.Value;
                return true;
            }
        }
        value = 0;
        return false;
    }

    /// <summary>LaunchApp::HasBeatenChallenge for the R165 record keys.
    /// Survival normal needs 5 flags, hard 10; any endless cell never counts as beaten.</summary>
    public static bool IsBeaten(ChallengeMenuEntry entry, int record)
    {
        // v1.0.21: HasBeatenChallenge depends on the persisted record only, never on whether
        // the port can currently enter the mode (Playable is a scope flag, not a save fact).
        if (entry.Page == ChallengeMenuPage.Limbo || entry.IsEndless || record <= 0)
            return false;
        if (entry.Page == ChallengeMenuPage.Survival)
            return record >= (entry.Row == 0 ? 5 : 10);
        return true;
    }

    public static int TrophiesGot(string page, IReadOnlyDictionary<string, int>? records)
    {
        var count = 0;
        foreach (var entry in EntriesFor(page))
        {
            if (entry.Page == ChallengeMenuPage.Limbo) continue;
            if (TryGetRecord(records, entry.LevelId, out var record) && IsBeaten(entry, record))
                count++;
        }
        return count;
    }

    /// <summary>LawnApp::TrophiesNeedForGoldSunflower 3273-3277: the page totals of SURVIVAL,
    /// CHALLENGE and PUZZLE. ChallengeRecords also holds non-trophy values (partial survival
    /// flags, endless streaks, TREE_OF_WISDOM); TrophiesGot applies HasBeatenChallenge, so none
    /// of those count. v1.0.28: Puzzle includes I, Zombie (9 trophies; Endless never counts).</summary>
    public static int TrophiesAllPages(IReadOnlyDictionary<string, int>? records) =>
        TrophiesGot(PageMinigames, records) + TrophiesGot(PageSurvival, records) + TrophiesGot(PagePuzzle, records);

    /// <summary>1051 LawnApp::TrophiesNeedForGoldSunflower threshold (48) = 20 Mini-Games +
    /// 10 Survival + 18 Puzzle (9 Scary Potter + 9 I, Zombie; both Endless modes award none).
    /// v1.0.28: all 48 are now catalogued and awardable, so TrophiesAvailable() == 48.</summary>
    public const int OriginalGoldSunflowerTrophyTotal = 48;

    /// <summary>Number of trophy cells the current page catalog can actually award: every
    /// non-Limbo, non-endless entry (records are what make a cell beaten, so this is also the
    /// maximum TrophiesGot can reach). Survival / Challenge / Puzzle only.</summary>
    public static int TrophiesAvailable(string page)
    {
        var count = 0;
        foreach (var entry in EntriesFor(page))
        {
            if (entry.Page == ChallengeMenuPage.Limbo || entry.IsEndless)
                continue;
            count++;
        }
        return count;
    }

    /// <summary>Sum of the three original trophy pages: 20 + 10 + 18 = 48 (v1.0.28, with
    /// I, Zombie 1..9 added; both endless cells never award a trophy). Matches 1051.</summary>
    public static int TrophiesAvailable() =>
        TrophiesAvailable(PageMinigames) + TrophiesAvailable(PageSurvival) + TrophiesAvailable(PagePuzzle);

    /// <summary>Port-adapted TrophiesNeedForGoldSunflower: how many currently awardable
    /// trophies are still missing from the real profile records.</summary>
    public static int TrophiesNeedForGoldSunflower(IReadOnlyDictionary<string, int>? records) =>
        Math.Max(0, TrophiesAvailable() - TrophiesAllPages(records));

    /// <summary>Original 1051 formula (48 - three-page total); reference/tests only.</summary>
    public static int TrophiesNeedForGoldSunflowerOriginal(IReadOnlyDictionary<string, int>? records) =>
        Math.Max(0, OriginalGoldSunflowerTrophyTotal - TrophiesAllPages(records));

    /// <summary>1051 LawnApp::EarnedGoldTrophy port rule: AdventureFinished and every
    /// currently awardable trophy (real ChallengeRecords) has been earned.</summary>
    public static bool EarnedGoldTrophy(bool adventureFinished, IReadOnlyDictionary<string, int>? records) =>
        adventureFinished && TrophiesAvailable() > 0 && TrophiesAllPages(records) >= TrophiesAvailable();

    /// <summary>True for the 10 I, Zombie cells (row2/3).</summary>
    public static bool IsIZombieEntry(ChallengeMenuEntry entry) =>
        entry.Page == ChallengeMenuPage.Puzzle && entry.Row >= 2;

    /// <summary>LawnApp::HasBeatenChallenge count over the ten Scary Potter cells (SP_ENDLESS never beaten).</summary>
    public static int ScaryPotterBeatenCount(IReadOnlyDictionary<string, int>? records)
    {
        var count = 0;
        foreach (var entry in PuzzleEntries)
        {
            if (IsIZombieEntry(entry) || entry.IsEndless) continue;
            if (TryGetRecord(records, entry.LevelId, out var record) && IsBeaten(entry, record))
                count++;
        }
        return count;
    }

    /// <summary>1051 MoreTrophiesNeeded I, Zombie counter: beaten I_ZOMBIE_1..9 (Endless never beaten).</summary>
    public static int IZombieBeatenCount(IReadOnlyDictionary<string, int>? records)
    {
        var count = 0;
        foreach (var entry in PuzzleEntries)
        {
            if (!IsIZombieEntry(entry) || entry.IsEndless) continue;
            if (TryGetRecord(records, entry.LevelId, out var record) && IsBeaten(entry, record))
                count++;
        }
        return count;
    }

    /// <summary>
    /// 1051 ChallengeScreen::MoreTrophiesNeeded (ChallengeScreen.cpp 236-333).
    ///  - Mini-Games / Survival (non-endless): before AdventureFinished only page indexes 0..2 are
    ///    free, index 3 needs 1 trophy and 4+ are blank; after it the unlocked prefix is
    ///    3 + GetNumTrophies(page) and every later cell needs an increasing number of trophies.
    ///  - Survival endless (Pool Endless at page index 12): after AdventureFinished it needs
    ///    10 - pageTrophies; before that the pre-adventure prefix rule applies (idx 12 -&gt; 2).
    ///  - Puzzle (Scary Potter only on this port's page): count completed SP cells. While
    ///    !adventureFinished and fewer than 3 SP are beaten the unlocked prefix is completed+1;
    ///    with 3+ beaten SP4 needs FINISH_ADVENTURE (need 1) and SP5+ are blank. After
    ///    AdventureFinished the normal clamp(index - completed, 0, 9) applies to all ten cells.
    /// </summary>
    public static int MoreTrophiesNeeded(ChallengeMenuEntry entry, bool adventureFinished,
        IReadOnlyDictionary<string, int>? records, bool trialStageLocked = false)
    {
        if (entry.Page == ChallengeMenuPage.Limbo)
            return 0; // 1051 313-316: LIMBO cells need no trophies
        var index = entry.PageIndex;
        var pageTrophies = TrophiesGot(entry.Page switch
        {
            ChallengeMenuPage.Puzzle => PagePuzzle,
            ChallengeMenuPage.Survival => PageSurvival,
            _ => PageMinigames,
        }, records);
        // 1051 244-258 trial-stage-locked branches: SP4 / Raining Seeds / Survival normal stage 4
        // are index 3 of their pages (1 needed), everything after is blank. Full port passes false.
        if (trialStageLocked && index >= 3)
            return index == 3 ? 1 : 2;
        if (entry.Page == ChallengeMenuPage.Puzzle)
        {
            if (IsIZombieEntry(entry))
            {
                // ChallengeScreen.cpp 282-300: completed = beaten I, Zombie cells; index is
                // mode - I_ZOMBIE_1 (page index 10..19 -> 0..9). Before I_ZOMBIE_4, after
                // AdventureFinished, or while <3 IZ are beaten the normal sequential clamp
                // applies; otherwise I_ZOMBIE_4 shows the single-trophy lock and the rest are
                // hidden (the pre-adventure IZ4 tooltip is FINISH_ADVENTURE_TOOLTIP).
                var modeIndex = index - 10;
                var izCompleted = IZombieBeatenCount(records);
                if (modeIndex < 3 || adventureFinished || izCompleted < 3)
                    return Math.Clamp(modeIndex - izCompleted, 0, 9);
                return modeIndex == 3 ? 1 : 2;
            }
            var completed = ScaryPotterBeatenCount(records);
            if (index < 3 || adventureFinished || completed < 3)
                return Math.Clamp(index - completed, 0, 9);
            return index == 3 ? 1 : 2;
        }
        if (!adventureFinished)
            return index < 3 ? 0 : index == 3 ? 1 : 2;
        if (entry.IsEndless && entry.Page == ChallengeMenuPage.Survival)
            return Math.Max(0, 10 - pageTrophies);
        var unlockedPrefix = pageTrophies + 3;
        return index >= unlockedPrefix ? index - unlockedPrefix + 1 : 0;
    }

    /// <summary>1051 ChallengeScreen::AccomplishmentsNeeded (363-370), normal play (no cheat keys).
    /// The only difference from MoreTrophiesNeeded: a finished-adventure Survival endless cell
    /// that is 1..3 trophies away shows the one-trophy lock instead of a blank. When 10 survival
    /// trophies are reached MoreTrophiesNeeded is already 0 so it unlocks.</summary>
    public static int AccomplishmentsNeeded(ChallengeMenuEntry entry, bool adventureFinished,
        IReadOnlyDictionary<string, int>? records, bool trialStageLocked = false)
    {
        var needed = MoreTrophiesNeeded(entry, adventureFinished, records, trialStageLocked);
        if (entry.IsEndless && entry.Page == ChallengeMenuPage.Survival && needed <= 3 &&
            adventureFinished && !trialStageLocked &&
            TrophiesGot(PageSurvival, records) < 10)
            needed = 1;
        return needed;
    }

    /// <summary>True when the cell is enterable under the 1051 rules (AccomplishmentsNeeded &lt;= 0).</summary>
    public static bool IsUnlocked(ChallengeMenuEntry entry, bool adventureFinished,
        IReadOnlyDictionary<string, int>? records, bool trialStageLocked = false) =>
        AccomplishmentsNeeded(entry, adventureFinished, records, trialStageLocked) <= 0;

    /// <summary>1051 UpdatePlayerProfileForFinishingLevel 1403-1418: a newly beaten Scary Potter
    /// stage sets mHasNewScaryPotter for the next page open, except the third stage before
    /// AdventureFinished (the source clears aUnlockedNewChallenge for GAMEMODE_SCARY_POTTER_3
    /// and GAMEMODE_PUZZLE_I_ZOMBIE_3, so no unlock animation plays for an already free cell).</summary>
    public static bool MarksNewScaryPotter(string? levelId, bool adventureFinished, int recordBefore)
    {
        if (recordBefore > 0)
            return false;
        if (adventureFinished)
            return true;
        // 1051 1408: both the third Scary Potter and the third I, Zombie stage are excluded
        // before AdventureFinished; each flag helper keeps the full source condition.
        var key = levelId?.Trim();
        return !string.Equals(key, "P-SP-3", StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(key, "izombie-3", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>v1.2.1: 1051 LawnApp.cpp 1403-1422 I, Zombie branch. A first-time non-endless
    /// clear (recordBefore == 0) sets mHasNewIZombie for the next Puzzle-page open, except
    /// I_ZOMBIE_3 before AdventureFinished (its cell is already free). Replays never re-set it;
    /// I, Zombie Endless never reaches this helper (the callers' non-endless branch).</summary>
    public static bool MarksNewIZombie(string? levelId, bool adventureFinished, int recordBefore)
    {
        if (recordBefore > 0)
            return false;
        if (adventureFinished)
            return true;
        return !string.Equals(levelId?.Trim(), "izombie-3", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>DrawButton branch selection for one cell (Hidden / NeedsOneTrophy / Unlocked).</summary>
    public static ChallengeGate GateFor(ChallengeMenuEntry entry, bool adventureFinished,
        IReadOnlyDictionary<string, int>? records, bool trialStageLocked = false)
    {
        var needed = AccomplishmentsNeeded(entry, adventureFinished, records, trialStageLocked);
        return needed <= 0 ? ChallengeGate.Unlocked : needed == 1 ? ChallengeGate.NeedsOneTrophy : ChallengeGate.Hidden;
    }

    /// <summary>1051 ChallengeScreen::UpdateToolTip 643-691: the exact label key for a NeedsOneTrophy cell.
    /// Empty when the cell does not show the one-trophy lock.</summary>
    public static string UnlockTooltipKey(ChallengeMenuEntry entry, bool adventureFinished,
        IReadOnlyDictionary<string, int>? records, bool trialStageLocked = false)
    {
        if (GateFor(entry, adventureFinished, records, trialStageLocked) != ChallengeGate.NeedsOneTrophy)
            return string.Empty;
        if (entry.Page == ChallengeMenuPage.Puzzle)
        {
            if (IsIZombieEntry(entry))
            {
                if (entry.PageIndex == 13 && !adventureFinished)
                    return "FINISH_ADVENTURE_TOOLTIP";
                return "ONE_MORE_IZOMBIE_TOOLTIP";
            }
            if (entry.PageIndex == 3 && !adventureFinished)
                return "FINISH_ADVENTURE_TOOLTIP";
            return "ONE_MORE_SCARY_POTTER_TOOLTIP";
        }
        if (!adventureFinished || trialStageLocked)
            return "FINISH_ADVENTURE_TOOLTIP";
        if (entry.IsEndless && entry.Page == ChallengeMenuPage.Survival)
            return "10_SURVIVAL_TOOLTIP";
        if (entry.Page == ChallengeMenuPage.Survival)
            return "ONE_MORE_SURVIVAL_TOOLTIP";
        if (entry.Page == ChallengeMenuPage.Minigames)
            return "ONE_MORE_CHALLENGE_TOOLTIP";
        return string.Empty;
    }

    /// <summary>1051 ChallengeScreen::SetUnlockChallengeIndex 214-233: the highest page cell
    /// whose AccomplishmentsNeeded is already 0 (the freshly earned trophy's next lock). Returns
    /// the index into EntriesFor(page), or -1 when none qualifies.</summary>
    public static int HighestUnlockedEntryIndex(string page, bool adventureFinished,
        IReadOnlyDictionary<string, int>? records)
    {
        var entries = EntriesFor(page);
        var result = -1;
        for (var i = 0; i < entries.Count; i++)
        {
            if (AccomplishmentsNeeded(entries[i], adventureFinished, records) <= 0)
                result = i;
        }
        return result;
    }

    /// <summary>v1.2.1: 1051 ChallengeScreen::SetUnlockChallengeIndex 214-233 for the Puzzle page.
    /// The source only accepts Scary Potter modes when theIsIZombie=false and I, Zombie modes
    /// when true, then keeps the last (highest) mode whose AccomplishmentsNeeded is already 0.
    /// Returns the page index: Scary Potter 0..9, I, Zombie 10..19; -1 when no cell of the
    /// requested subpage is unlocked (a flag is only persisted when a new trophy unlocked one).</summary>
    public static int HighestUnlockedPuzzleIndex(bool isIZombie, bool adventureFinished,
        IReadOnlyDictionary<string, int>? records)
    {
        var entries = PuzzleEntries;
        var result = -1;
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            if (IsIZombieEntry(entry) != isIZombie)
                continue;
            if (AccomplishmentsNeeded(entry, adventureFinished, records) <= 0)
                result = i;
        }
        return result;
    }

    /// <summary>Original ChallengeScreen record caption: 'N flags' / '1 flag' for endless SP,
    /// 'Longest\nStreak: N' for survival endless. Returns empty when the original draws nothing.</summary>
    public static string RecordText(ChallengeMenuEntry entry, int record, bool chinese)
    {
        if (record <= 0) return string.Empty;
        if (entry.IsEndless && entry.Page == ChallengeMenuPage.Survival)
            return ChallengeMenuStrings.Get("LONGEST_STREAK", chinese).Replace("{STREAK}", record.ToString(), StringComparison.Ordinal);
        if (entry.IsEndless && entry.Page == ChallengeMenuPage.Puzzle)
        {
            var template = ChallengeMenuStrings.Get(record == 1 ? "ONE_FLAG" : "COUNT_FLAGS", chinese);
            return template.Replace("{COUNT}", record.ToString(), StringComparison.Ordinal);
        }
        return string.Empty;
    }

    /// <summary>
    /// v1.1.0 V128-48: 1051 ChallengeScreen.cpp 437-467 name split, as a pure rule. The original
    /// builds count std::string bytes, not glyphs: the EN 1.0.0.1051 build is ASCII (1 byte = 1
    /// char) while CN_V2 is the GBK/MBCS build where each CJK glyph is 2 bytes. This is why the
    /// CN_V2 reference wraps "你看， 他们像柱子一样" (21 bytes) into two lines and puts the
    /// 14-byte no-space "宝石迷阵转转看" on the long-name baseline y+88 (docs/evidence/v1.0.28/
    /// reference/shots/mg_list.png, sv_list.png; measured in v1.1.0/menu). The old port
    /// `Measure() > 100px` wrapping and mid-glyph breaking were invented and are removed.
    /// </summary>
    public static int NameUnitLength(string name)
    {
        var units = 0;
        foreach (var c in name) units += c < 128 ? 1 : 2; // ASCII 1 byte, GBK double-byte otherwise
        return units;
    }

    /// <summary>1051 ChallengeScreen.cpp 437-467: only the 13-unit threshold and ASCII spaces
    /// matter. `halfPos` is 7 for an enabled Survival entry, otherwise units/2 - 1, measured in
    /// the same byte units; the first space at or after halfPos wins, else the first space
    /// anywhere, else the whole name stays on one line (Line2 empty, at the long baseline
    /// y+88). Callers draw Line1 at y+88 and Line2 at y+102; names under 13 units are one line
    /// at y+96. No measured-width or CJK character breaking exists in the original.</summary>
    public static (string Line1, string Line2) NameLines(string name, bool survivalEnabledEntry)
    {
        if (string.IsNullOrEmpty(name)) return (string.Empty, string.Empty);
        var units = NameUnitLength(name);
        var halfPos = survivalEnabledEntry ? 7 : units / 2 - 1;
        var split = -1;
        var fallback = -1;
        var pos = 0;
        for (var i = 0; i < name.Length; i++)
        {
            if (name[i] == ' ')
            {
                if (pos >= halfPos) { split = i; break; }
                if (fallback < 0) fallback = i;
            }
            pos += name[i] < 128 ? 1 : 2;
        }
        if (split < 0) split = fallback;
        if (split < 0) return (name, string.Empty);
        return (name.Substring(0, split), name.Substring(split + 1));
    }
}
