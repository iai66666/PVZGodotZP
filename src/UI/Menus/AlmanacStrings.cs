using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Suburban Almanac strings. Reads the full 1.0.0.1051 LawnStrings:
///   EN: &lt;root&gt;/text/LawnStrings_almanac_en.json (installed by work/r67-almanac/install_almanac_assets.ps1
///       from asset-pipeline/en/properties/LawnStrings.txt; the stock startup_slice excerpt only carries 113 keys);
///   CN: &lt;root&gt;/locale/cn_shared/strings/LawnStrings.json (already shipped, 872 keys),
///       with the EN table merged underneath as fallback. Its `*_DESCRIPTION` overrides are skipped
///       (they carried CN community placeholders such as pure "---" stats); it only supplies
///       localized UI chrome and entry names/titles.
///   zh-Hans descriptions (r91): &lt;root&gt;/text/LawnStrings_almanac_zh_Hans.json, extracted verbatim from
///       the user's new CN V2 properties/LawnStrings.txt (GBK): 49 plant + 26 zombie *_DESCRIPTION.
///       Only the Chinese table reads it; EN stays on the official EN copy.
/// Titles/buttons have small built-in English fallbacks so a missing text file never crashes the dialog.
/// </summary>
public sealed class AlmanacStrings
{
    /// <summary>LawnStrings suffix for almanac entry descriptions.</summary>
    public const string DescriptionSuffix = "_DESCRIPTION";

    private static readonly Dictionary<string, string> BuiltinEnglish = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SUBURBAN_ALMANAC_INDEX"] = "Suburban Almanac - Index",
        ["SUBURBAN_ALMANAC_PLANTS"] = "Suburban Almanac - Plants",
        ["SUBURBAN_ALMANAC_ZOMBIES"] = "Suburban Almanac - Zombies",
        ["VIEW_PLANTS"] = "View Plants",
        ["VIEW_ZOMBIES"] = "View Zombies",
        ["ALMANAC_INDEX"] = "ALMANAC INDEX",
        ["CLOSE_BUTTON"] = "CLOSE",
        ["NOT_ENCOUNTERED_YET"] = "(not encountered yet)",
        ["COST"] = "Cost",
        ["WAIT_TIME"] = "Recharge",
        ["WAIT_TIME_SHORT"] = "fast",
        ["WAIT_TIME_LONG"] = "slow",
        ["WAIT_TIME_VERY_LONG"] = "very slow",
    };

    /// <summary>v1.1.0 CN_V2 text audit: the shipped cn_shared LawnStrings.json is an older
    /// community translation that still differs from the original CN_V2 1.0.0.1051
    /// properties/LawnStrings.txt (read directly, GBK) on these almanac-visible entries:
    /// WALL_NUT 坚果→坚果墙, CHOMPER 食人花→大嘴花, PUMPKIN 南瓜壳→南瓜头,
    /// GIANT_WALLNUT 巨大坚果→巨大坚果墙, CATAPULT_ZOMBIE 投手僵尸→投石车僵尸,
    /// WAIT_TIME_SHORT 7.5s→短, WAIT_TIME_LONG 30s→长, WAIT_TIME_VERY_LONG 50s→非常长
    /// (1051 AlmanacDialog.cpp 334/345 draws [WALL_NUT]/[WAIT_TIME_SHORT] etc. verbatim;
    /// the *_DESCRIPTION keys already come from the CN_V2 extract). CN_V2 also has
    /// leading/trailing padding spaces on some raw values (e.g. ' 图鉴——植物'); content is
    /// identical and the padded forms are not applied here. Names/chrome only; EN unchanged.
    /// </summary>
    private static readonly Dictionary<string, string> ChineseV2Overrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WALL_NUT"] = "坚果墙",
        ["CHOMPER"] = "大嘴花",
        ["PUMPKIN"] = "南瓜头",
        ["GIANT_WALLNUT"] = "巨大坚果墙",
        ["CATAPULT_ZOMBIE"] = "投石车僵尸",
        ["WAIT_TIME_SHORT"] = "短",
        ["WAIT_TIME_LONG"] = "长",
        ["WAIT_TIME_VERY_LONG"] = "非常长",
    };
    private readonly Dictionary<string, string> _values;

    private AlmanacStrings(bool chinese, Dictionary<string, string> values)
    {
        IsChinese = chinese;
        _values = values;
    }

    public bool IsChinese { get; }
    public List<string> Warnings { get; } = new();
    public int Count => _values.Count;
    /// <summary>Number of old CN community *_DESCRIPTION overrides ignored (they carried placeholders).</summary>
    public int LocalizedDescriptionKeysSkipped { get; private set; }
    /// <summary>r91: number of zh-Hans descriptions loaded from the CN V2 table (49 plants + 26 zombies = 75).</summary>
    public int LocalizedDescriptionKeysLoaded { get; private set; }

    public static AlmanacStrings Load(string rootPath, bool chinese)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in BuiltinEnglish)
            values[pair.Key] = pair.Value;
        var strings = new AlmanacStrings(chinese, values);
        strings.LoadJson(Path.Combine(rootPath, "text", "LawnStrings_almanac_en.json"), values, required: false);
        strings.LoadJson(Path.Combine(rootPath, "text", "LawnStrings_en.json"), values, required: false);
        if (chinese)
        {
            strings.LoadJson(Path.Combine(rootPath, "locale", "cn_shared", "strings", "LawnStrings.json"), values,
                required: false, skipDescriptions: true);
            // r91: the old CN community table above only supplies chrome/names. zh-Hans descriptions
            // come from the new CN V2 LawnStrings.txt export (49 plants + 26 zombies), loaded after
            // the EN fallback so every catalog DescriptionKey resolves to the CN V2 Chinese copy.
            // EN (chinese=false) never reads this table and stays on the official EN strings.
            strings.LoadJson(Path.Combine(rootPath, "text", "LawnStrings_almanac_zh_Hans.json"), values,
                required: true, countDescriptions: true);
            foreach (var pair in ChineseV2Overrides)
                values[pair.Key] = pair.Value;
            // v1.1.0 V110-71/72: tracked CN_V2 overrides for all 203 differing keys (names, chrome,
            // 75 descriptions, padding) so a clean/regenerated cn_shared table + extract still shows
            // CN_V2 text. Applied last: CN_V2 wins over the generated tables.
            CnV2StringOverrides.Apply(values);
        }
        return strings;
    }

    private void LoadJson(string path, Dictionary<string, string> values, bool required, bool skipDescriptions = false,
        bool countDescriptions = false)
    {
        if (!File.Exists(path))
        {
            if (required)
                Warnings.Add("missing almanac strings: " + path);
            return;
        }
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                var isDescription = property.Name.EndsWith(DescriptionSuffix, StringComparison.OrdinalIgnoreCase);
                // r86: the old CN community table keeps chrome/names only; its community-supported
                // *_DESCRIPTION text (some CN stats were pure --- placeholders) never overrides here.
                if (skipDescriptions && isDescription)
                {
                    LocalizedDescriptionKeysSkipped++;
                    continue;
                }
                if (property.Value.ValueKind != JsonValueKind.String)
                    continue;
                var value = property.Value.GetString();
                if (!string.IsNullOrEmpty(value))
                {
                    values[property.Name] = value;
                    if (countDescriptions && isDescription)
                        LocalizedDescriptionKeysLoaded++;
                }
            }
        }
        catch (Exception exception)
        {
            Warnings.Add($"almanac strings load failed {Path.GetFileName(path)}: {exception.Message}");
        }
    }

    public bool Has(string key) => _values.ContainsKey(key);

    public string Get(string key, string? fallback = null)
    {
        if (_values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            return value;
        return fallback ?? key;
    }

    /// <summary>Original DrawPlants Cost line: "{KEYWORD}{COST}:{STAT} {cost}".</summary>
    public string CostMarkup(int cost) => $"{{KEYWORD}}{Get("COST", "Cost")}:{{STAT}} {cost}";

    /// <summary>Original DrawPlants Recharge line: "{KEYWORD}{WAIT_TIME}: {STAT}{WAIT_TIME_LENGTH}".</summary>
    public string RechargeMarkup(int rechargeTicks)
    {
        var key = Core.AlmanacRules.RechargeKey(rechargeTicks);
        return $"{{KEYWORD}}{Get("WAIT_TIME", "Recharge")}: {{STAT}}{Get(key, "fast")}";
    }
}
