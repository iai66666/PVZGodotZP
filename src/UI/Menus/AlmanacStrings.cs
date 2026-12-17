using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Suburban Almanac strings. Reads the full 1.0.0.1051 LawnStrings:
///   EN: &lt;root&gt;/text/LawnStrings_almanac_en.json (installed by work/r67-almanac/install_almanac_assets.ps1
///       from asset-pipeline/en/properties/LawnStrings.txt; the stock startup_slice excerpt only carries 113 keys);
///   CN: &lt;root&gt;/locale/cn_shared/strings/LawnStrings.json (already shipped, 872 keys),
///       with the EN table merged underneath as fallback. r86: the CN community table is only
///       used for localized UI chrome and entry names/titles; its `*_DESCRIPTION` overrides are
///       skipped so all 75 descriptions are the official EN LawnStrings content (user request
///       "use the English version assets"). This also removes the CN community placeholders.
/// Titles/buttons have small built-in English fallbacks so a missing text file never crashes the dialog.
/// </summary>
public sealed class AlmanacStrings
{
    /// <summary>r86: descriptions are official EN copy regardless of UI locale.</summary>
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

    private readonly Dictionary<string, string> _values;

    private AlmanacStrings(bool chinese, Dictionary<string, string> values)
    {
        IsChinese = chinese;
        _values = values;
    }

    public bool IsChinese { get; }
    public List<string> Warnings { get; } = new();
    public int Count => _values.Count;
    /// <summary>Number of CN community *_DESCRIPTION overrides ignored in favour of the EN table.</summary>
    public int LocalizedDescriptionKeysSkipped { get; private set; }

    public static AlmanacStrings Load(string rootPath, bool chinese)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in BuiltinEnglish)
            values[pair.Key] = pair.Value;
        var strings = new AlmanacStrings(chinese, values);
        strings.LoadJson(Path.Combine(rootPath, "text", "LawnStrings_almanac_en.json"), values, required: false);
        strings.LoadJson(Path.Combine(rootPath, "text", "LawnStrings_en.json"), values, required: false);
        if (chinese)
            strings.LoadJson(Path.Combine(rootPath, "locale", "cn_shared", "strings", "LawnStrings.json"), values,
                required: false, skipDescriptions: true);
        return strings;
    }

    private void LoadJson(string path, Dictionary<string, string> values, bool required, bool skipDescriptions = false)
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
                // r86: CN keeps chrome/names only; never let its community-supported *_DESCRIPTION
                // text replace the official EN description (some CN stats were pure --- placeholders).
                if (skipDescriptions && property.Name.EndsWith(DescriptionSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    LocalizedDescriptionKeysSkipped++;
                    continue;
                }
                if (property.Value.ValueKind != JsonValueKind.String)
                    continue;
                var value = property.Value.GetString();
                if (!string.IsNullOrEmpty(value))
                    values[property.Name] = value;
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
