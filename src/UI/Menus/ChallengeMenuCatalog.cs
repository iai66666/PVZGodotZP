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
///  - Puzzle: the 10 original Scary Potter cells (5x2), all playable; I, Zombie not listed (lead scope).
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
                LevelId = source.Playable ? source.LevelId : string.Empty,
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
        if (!entry.Playable || entry.IsEndless || record <= 0)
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
            if (!entry.Playable) continue;
            if (TryGetRecord(records, entry.LevelId, out var record) && IsBeaten(entry, record))
                count++;
        }
        return count;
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
}
