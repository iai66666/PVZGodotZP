using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>LawnStrings inline colour tags (PvZ-Portable PvzpStringFile.cpp gLawnStringFormats).</summary>
public enum LawnTextTone
{
    Normal = 0,
    Flavor = 1,
    Keyword = 2,
    Nocturnal = 3,
    Aquatic = 4,
    Stat = 5,
}

/// <summary>A single character (or line break) with the LawnStrings format state in effect.</summary>
public readonly record struct LawnTextToken(string Text, LawnTextTone Tone, int LineSpacingOffset, bool IsLineBreak);

/// <summary>A run of characters sharing one tone (drawn together).</summary>
public readonly record struct LawnTextRun(string Text, LawnTextTone Tone);

/// <summary>One wrapped output line.</summary>
public sealed class LawnTextLine
{
    public List<LawnTextRun> Runs { get; } = new();
    public int LineSpacingOffset { get; set; }
    public float Width { get; set; }
    public string Text => string.Concat(Runs.Select(run => run.Text));
}

/// <summary>
/// LawnStrings inline format parser (PvZ-Portable PvzpStringFile.cpp:36-49,207-223,337-402).
///  * {NORMAL/FLAVOR/KEYWORD/NOCTURNAL/AQUATIC/STAT/METAL/KEYMETAL} switch the text tone and
///    reset the per-line spacing offset to 0.
///  * {SHORTLINE} = lineSpacingOffset -9; {EXTRASHORTLINE} = -14; {CREDITS1} = +3, {CREDITS2} = +2.
///  * Unknown codes such as the Charmed {270} annotation are consumed with NO visible output and
///    leave the current format unchanged (prefix match fails).
///  * "\r" is skipped; "\n" produces a line break token carrying the current format state.
/// </summary>
public static class LawnTextMarkup
{
    private static readonly (string Name, LawnTextTone? Tone, int Offset)[] Formats =
    {
        ("NORMAL", LawnTextTone.Normal, 0),
        ("FLAVOR", LawnTextTone.Flavor, 0),
        ("KEYWORD", LawnTextTone.Keyword, 0),
        ("NOCTURNAL", LawnTextTone.Nocturnal, 0),
        ("AQUATIC", LawnTextTone.Aquatic, 0),
        ("STAT", LawnTextTone.Stat, 0),
        ("METAL", LawnTextTone.Stat, 0),
        ("KEYMETAL", LawnTextTone.Keyword, 0),
        ("SHORTLINE", null, -9),
        ("EXTRASHORTLINE", null, -14),
        ("CREDITS1", null, 3),
        ("CREDITS2", null, 2),
    };

    public static List<LawnTextToken> Tokenize(string? text)
    {
        var tokens = new List<LawnTextToken>();
        if (string.IsNullOrEmpty(text))
            return tokens;
        var tone = LawnTextTone.Normal;
        var offset = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '{')
            {
                var end = text.IndexOf('}', i + 1);
                if (end > i + 1)
                {
                    var name = text.Substring(i + 1, end - i - 1);
                    ApplyFormat(name, ref tone, ref offset);
                    i = end;
                    continue;
                }
            }
            if (c == '\r')
                continue;
            if (c == '\n')
            {
                tokens.Add(new LawnTextToken("\n", tone, offset, true));
                continue;
            }
            tokens.Add(new LawnTextToken(c.ToString(), tone, offset, false));
        }
        return tokens;
    }

    private static void ApplyFormat(string name, ref LawnTextTone tone, ref int offset)
    {
        foreach (var (formatName, newTone, newOffset) in Formats)
        {
            // Original uses strncmp(format, formatName, strlen(formatName)): the code starts with
            // the known name. Case-sensitive in the original; our LawnStrings are upper-case.
            if (!name.StartsWith(formatName, StringComparison.Ordinal))
                continue;
            if (newTone.HasValue)
                tone = newTone.Value;
            offset = newOffset;
            return;
        }
        // Unknown {...}: consumed, format state unchanged.
    }

    public static bool IsAutoBreakChar(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length != 1)
            return false;
        var c = token[0];
        if (c < 0x2E80)
            return false;
        return !"\u3000，。！？；：、）］｝〉》」』】〕〗〙〛〜…—".Contains(c);
    }

    private static bool IsClosingPunctuation(char c) => "，。！？；：、）］｝〉》」』】〕〗〙〛".Contains(c);
    private static bool IsOpeningPunctuation(char c) => "（［｛〈《「『【〔〖〘〚".Contains(c);
}

/// <summary>
/// Greedy word-wrapping equivalent of PvzpDrawStringWrappedHelper (PvzpStringFile.cpp:314-490)
/// for the Almanac description boxes. measure() returns the advance of a string at font scale 1.
/// Breaks on spaces and between CJK characters; explicit newlines flush the line with the
/// current per-line spacing offset ({SHORTLINE} shrinks an otherwise empty separator line).
/// </summary>
public static class LawnTextLayout
{
    public static List<LawnTextLine> Wrap(IReadOnlyList<LawnTextToken> tokens, float maxWidth,
        Func<string, float> measure)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(measure);
        var lines = new List<LawnTextLine>();
        var current = new List<LawnTextToken>();
        var widths = new List<float>();
        var width = 0f;
        var breakIndex = -1;
        var breakSkipSpace = false;
        var breakOffset = 0;

        void Emit(int count, int lineOffset)
        {
            // Trim trailing spaces so they do not contribute to alignment.
            while (count > 0 && !current[count - 1].IsLineBreak && current[count - 1].Text == " ")
                count--;
            var line = new LawnTextLine { LineSpacingOffset = lineOffset };
            for (var i = 0; i < count; i++)
            {
                var token = current[i];
                if (line.Runs.Count > 0 && line.Runs[^1].Tone == token.Tone)
                {
                    var last = line.Runs[^1];
                    line.Runs[^1] = new LawnTextRun(last.Text + token.Text, last.Tone);
                }
                else
                {
                    line.Runs.Add(new LawnTextRun(token.Text, token.Tone));
                }
                line.Width += widths[i];
            }
            lines.Add(line);
        }

        void RecomputeBreak()
        {
            breakIndex = -1;
            breakSkipSpace = false;
            for (var i = 0; i < current.Count; i++)
            {
                if (current[i].Text == " ")
                {
                    breakIndex = i + 1;
                    breakSkipSpace = true;
                    breakOffset = current[i].LineSpacingOffset;
                }
                else if (LawnTextMarkup.IsAutoBreakChar(current[i].Text) && i > 0)
                {
                    breakIndex = i;
                    breakSkipSpace = false;
                    breakOffset = current[i].LineSpacingOffset;
                }
            }
        }

        foreach (var token in tokens)
        {
            if (token.IsLineBreak)
            {
                Emit(current.Count, token.LineSpacingOffset);
                current.Clear();
                widths.Clear();
                width = 0f;
                breakIndex = -1;
                breakSkipSpace = false;
                continue;
            }
            // PvzpDrawStringWrappedHelper adds CharWidthKern(char, prevChar): glyph advance plus
            // the kerning pair with the previous character of the same line. With the real BMFont
            // Measure this lets lines such as "...brains, day in and" (257px) fit a 258px box.
            float AdvanceFor(LawnTextToken candidate, List<LawnTextToken> line)
            {
                if (line.Count == 0) return measure(candidate.Text);
                var prev = line[^1].Text;
                return measure(prev + candidate.Text) - measure(prev);
            }
            if (token.Text == " ")
            {
                // Original: a space is itself a break point (aBreakDrawLen = before this space,
                // aBreakResumePos = after it). If the space would overflow, the whole current
                // line is emitted and the space is consumed (aBreakSkipSpaces skips it).
                if (current.Count == 0) continue;
                var spaceAdvance = AdvanceFor(token, current);
                if (width + spaceAdvance > maxWidth + 0.001f)
                {
                    Emit(current.Count, token.LineSpacingOffset);
                    current.Clear();
                    widths.Clear();
                    width = 0f;
                    breakIndex = -1;
                    breakSkipSpace = false;
                    continue;
                }
                current.Add(token);
                widths.Add(spaceAdvance);
                width += spaceAdvance;
                breakIndex = current.Count;
                breakSkipSpace = true;
                breakOffset = token.LineSpacingOffset;
                continue;
            }
            var advance = AdvanceFor(token, current);
            if (LawnTextMarkup.IsAutoBreakChar(token.Text) && current.Count > 0)
            {
                // CJK break opportunity BEFORE this character (original records the candidate
                // on seeing the char, before measuring whether it overflows).
                breakIndex = current.Count;
                breakSkipSpace = false;
                breakOffset = token.LineSpacingOffset;
            }
            while (current.Count > 0 && width + advance > maxWidth + 0.001f)
            {
                if (breakIndex > 0)
                {
                    Emit(Math.Min(breakIndex, current.Count), breakOffset);
                    var carried = current.GetRange(breakIndex, current.Count - breakIndex);
                    var carriedWidths = widths.GetRange(breakIndex, widths.Count - breakIndex);
                    if (breakSkipSpace)
                    {
                        while (carried.Count > 0 && carried[0].Text == " ")
                        {
                            carried.RemoveAt(0);
                            carriedWidths.RemoveAt(0);
                        }
                    }
                    current = carried;
                    widths = carriedWidths;
                    width = widths.Sum();
                    RecomputeBreak();
                }
                else
                {
                    Emit(current.Count, current[^1].LineSpacingOffset);
                    current.Clear();
                    widths.Clear();
                    width = 0f;
                    breakIndex = -1;
                }
                advance = AdvanceFor(token, current);
            }
            current.Add(token);
            widths.Add(advance);
            width += advance;
        }
        if (current.Count > 0)
            Emit(current.Count, current[^1].LineSpacingOffset);
        return lines;
    }
}

/// <summary>
/// Pure Suburban Almanac unlock / visibility rules. Mirrors PvZ-Portable AlmanacDialog.cpp:
///   HasSeedType (plants 0..48 unlocked through the profile's seed list),
///   ZombieIsShown (559-583), ZombieHasDescription (585-605), ZombieHasSilhouette (549-557),
///   CanSpawnYetis (LawnApp.cpp:2423-2427) and the 2-4 -&gt; Almanac first-run popup trigger.
/// Per-entry details (startingLevel, spawnOnly, silhouetteOnly) are read from almanac.json.
/// </summary>
public static class AlmanacRules
{
    public static bool CanShowAlmanac(AlmanacCatalog catalog, int level, bool adventureFinished) =>
        (catalog.Unlock.FinishedAdventureAlso && adventureFinished) || level >= catalog.Unlock.Level;

    /// <summary>Original AwardScreen: completing the level that crosses the threshold opens the
    /// Almanac for the first time. Caller persists AlmanacPopupPending when this is true; the main
    /// menu then opens the dialog once and clears the flag.</summary>
    public static bool ShouldQueuePopup(AlmanacCatalog catalog, int previousLevel, bool previousFinished,
        int newLevel, bool newFinished) =>
        !CanShowAlmanac(catalog, previousLevel, previousFinished) &&
        CanShowAlmanac(catalog, newLevel, newFinished);

    public static bool ContainsToken(IEnumerable<string>? values, string? token)
    {
        if (values == null || string.IsNullOrWhiteSpace(token))
            return false;
        foreach (var value in values)
            if (string.Equals(value?.Trim(), token.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    /// <summary>v1.1.0: the nine store-bought plants are keyed by PlayerInfo::mPurchases in 1051,
    /// not by the level/seen seed list. LawnApp.cpp 2329-2373 (HasSeedType) checks
    /// mPurchases[STORE_ITEM_PLANT_TWINSUNFLOWER/GLOOMSHROOM/CATTAIL/WINTERMELON/GOLD_MAGNET/
    /// SPIKEROCK/COBCANNON/IMITATER] &gt; 0; 2375-2379 (SeedTypeAvailable) special-cases
    /// GATLINGPEA with mPurchases[STORE_ITEM_PLANT_GATLINGPEA] &gt; 0. The Almanac (282/534) and
    /// ImitaterDialog use SeedTypeAvailable, so all nine are purchases-only. The other 40 seeds
    /// stay on the port's GetSeedsAvailable equivalent (Unlocks/SeenPlants; lead-confirmed).
    /// Store item ids are the store.json ids written into UserProfile.StorePurchases.</summary>
    private static readonly Dictionary<string, string> StorePlantPurchaseIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GATLING_PEA"] = "PLANT_GATLINGPEA", ["TWIN_SUNFLOWER"] = "PLANT_TWINSUNFLOWER",
        ["GLOOM_SHROOM"] = "PLANT_GLOOMSHROOM", ["CATTAIL"] = "PLANT_CATTAIL",
        ["WINTER_MELON"] = "PLANT_WINTERMELON", ["GOLD_MAGNET"] = "PLANT_GOLD_MAGNET",
        ["SPIKEROCK"] = "PLANT_SPIKEROCK", ["COB_CANNON"] = "PLANT_COBCANNON",
        ["IMITATER"] = "PLANT_IMITATER",
    };

    /// <summary>store.json id for one of the nine store plants, or null for an adventure seed.</summary>
    public static string? StoreItemIdForPlant(string? plantId) =>
        plantId != null && StorePlantPurchaseIds.TryGetValue(plantId, out var itemId) ? itemId : null;

    /// <summary>1051 HasSeedType (adventure seeds only; store plants are handled by
    /// SeedTypeAvailable below, which mirrors LawnApp::SeedTypeAvailable exactly).</summary>
    public static bool HasSeedType(AlmanacCatalog catalog, int seedIndex, IEnumerable<string>? unlocks,
        IEnumerable<string>? seenPlants = null)
    {
        var plant = catalog.GetPlant(seedIndex);
        if (plant == null)
            return false;
        if (StorePlantPurchaseIds.ContainsKey(plant.Id))
            return false; // store-bought plants are never unlocked by level/seen; see SeedTypeAvailable
        if (string.Equals(plant.Id, catalog.StarterSeedId, StringComparison.OrdinalIgnoreCase))
            return true;
        return ContainsToken(unlocks, plant.Id) || ContainsToken(seenPlants, plant.Id);
    }

    /// <summary>1051 LawnApp::SeedTypeAvailable: GATLINGPEA and the other eight store plants
    /// require mPurchases[STORE_ITEM_PLANT_*] &gt; 0; everything else is HasSeedType.</summary>
    public static bool SeedTypeAvailable(AlmanacCatalog catalog, int seedIndex, IEnumerable<string>? unlocks,
        IEnumerable<string>? seenPlants = null, IReadOnlyDictionary<string, int>? storePurchases = null)
    {
        var plant = catalog.GetPlant(seedIndex);
        if (plant == null)
            return false;
        if (StorePlantPurchaseIds.TryGetValue(plant.Id, out var storeItemId))
            return storePurchases != null && storePurchases.TryGetValue(storeItemId, out var owned) && owned > 0;
        return HasSeedType(catalog, seedIndex, unlocks, seenPlants);
    }

    /// <summary>v1.1.0: 1051 Zombie.cpp 234/250-251. Bungee in ZOMBIE_WAVE_UI/off-board keeps
    /// PHASE_BUNGEE_CUTSCENE and draws mPhaseCounter = RandRangeInt(0, 200), i.e. 0..200
    /// inclusive (RandRangeInt(a,b) = Rand(b-a+1)+a; PvZ Rand(n) = NextBelow(n)). One draw.
    /// Replaces the old fixed 150 initial phase so the starting bob phase is original-random.</summary>
    public static int RollBungeeInitialPhase(Mt19937 rng) => rng.NextBelow(201);

    /// <summary>v1.1.0: 1051 Zombie.cpp 527-530. Pogo off-board initialises
    /// mPhaseCounter = Rand(POGO_BOUNCE_TIME) + 1 = 1..80 (POGO_BOUNCE_TIME = 80). One draw.
    /// Replaces the old fixed 80 initial phase.</summary>
    public static int RollPogoInitialPhase(Mt19937 rng) => rng.NextBelow(80) + 1;

    public static List<int> VisibleSeedIndexes(AlmanacCatalog catalog, IEnumerable<string>? unlocks,
        IEnumerable<string>? seenPlants = null, IReadOnlyDictionary<string, int>? storePurchases = null)
    {
        var visible = new List<int>();
        foreach (var plant in catalog.Plants.OrderBy(p => p.SeedIndex))
            if (SeedTypeAvailable(catalog, plant.SeedIndex, unlocks, seenPlants, storePurchases))
                visible.Add(plant.SeedIndex);
        return visible;
    }

    /// <summary>LawnApp::CanSpawnYetis = HasFinishedAdventure &amp;&amp; (mFinishedAdventure &gt;= 2 || mLevel &gt;= 40).
    /// The profile keeps a single AdventureFinished flag, so the second-playthrough term is the
    /// same bool; a finished save still shows the Yeti silhouette until its debut level.</summary>
    public static bool CanSpawnYetiLike(int level, bool adventureFinished, AlmanacZombieDef def) =>
        adventureFinished && level >= def.StartingLevel;

    public static bool ZombieHasSilhouette(AlmanacZombieDef def, int level, bool adventureFinished)
    {
        if (!def.SilhouetteOnly || CanSpawnYetiLike(level, adventureFinished, def))
            return false;
        return adventureFinished || level > def.StartingLevel;
    }

    public static bool IsZombieShown(AlmanacZombieDef def, int level, bool adventureFinished,
        IEnumerable<string>? seenZombies)
    {
        if (def.SilhouetteOnly)
            return CanSpawnYetiLike(level, adventureFinished, def) || ZombieHasSilhouette(def, level, adventureFinished);
        if (adventureFinished)
            return true;
        // Must have reached the zombie's debut level; spawn-only zombies at exactly their debut
        // level also require having defeated that zombie once (persisted SeenZombies).
        return def.StartingLevel <= level &&
               (def.StartingLevel != level || !def.SpawnOnly || ContainsToken(seenZombies, def.Id));
    }

    public static bool ZombieHasDescription(AlmanacZombieDef def, int level, bool adventureFinished,
        IEnumerable<string>? seenZombies)
    {
        if (def.SilhouetteOnly)
        {
            if (!CanSpawnYetiLike(level, adventureFinished, def))
                return false;
        }
        else if (adventureFinished)
        {
            return true;
        }
        return def.StartingLevel <= level &&
               (def.StartingLevel != level || ContainsToken(seenZombies, def.Id));
    }

    public static List<int> VisibleZombieTypes(AlmanacCatalog catalog, int level, bool adventureFinished,
        IEnumerable<string>? seenZombies)
    {
        var visible = new List<int>();
        foreach (var def in catalog.Zombies.OrderBy(z => z.TypeIndex))
            if (IsZombieShown(def, level, adventureFinished, seenZombies))
                visible.Add(def.TypeIndex);
        return visible;
    }

    public static string RechargeKey(int rechargeTicks) =>
        rechargeTicks == 750 ? "WAIT_TIME_SHORT" :
        rechargeTicks == 3000 ? "WAIT_TIME_LONG" : "WAIT_TIME_VERY_LONG";
}
