using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// ZenGarden strings. StartupLocalization only carries a handful of LawnStrings keys;
/// the complete English/Chinese tables live in the startup_slice JSON files and are
/// loaded once here for every Zen scene/dialog lookup (14 Zen ADVICE keys, the five
/// CRAZY_DAVE_2100..2104 tutorial lines, sell dialog text, tooltips, ...).
/// </summary>
public sealed class ZenStrings
{
    private readonly Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
    public bool Chinese { get; }
    public string Language { get; }

    public static ZenStrings Load(UI.Startup.StartupAssets assets, UI.Startup.StartupLocalization? localization)
    {
        var requested = localization?.Language ?? assets.Localization?.Language ?? "en";
        return Load(assets.RootPath, requested);
    }

    public static ZenStrings Load(string startupRoot, string? requestedLanguage)
    {
        var chinese = (requestedLanguage ?? "en").StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        var result = new ZenStrings(chinese ? "zh" : "en");
        var loaded = false;
        if (chinese)
        {
            var cn = Path.Combine(startupRoot, "locale", "cn_shared", "strings", "LawnStrings.json");
            loaded = result.LoadFile(cn);
        }
        if (!loaded)
        {
            var en = Path.Combine(startupRoot, "text", "LawnStrings_almanac_en.json");
            loaded = result.LoadFile(en);
            if (!loaded)
            {
                var cnFallback = Path.Combine(startupRoot, "locale", "cn_shared", "strings", "LawnStrings.json");
                loaded = result.LoadFile(cnFallback);
            }
        }
        // v1.1.0 V110-71/72: tracked CN_V2 overrides on the CN table (Zen menu was removed, kept
        // consistent for any future consumer of ZenStrings).
        if (chinese && loaded)
            CnV2StringOverrides.Apply(result.Strings);
        if (!loaded)
            GD.PushWarning("ZEN string table missing in startup_slice text/locale; using built-in fallbacks");
        return result;
    }

    private ZenStrings(string language) { Language = language; Chinese = language == "zh"; }

    public int Count => _strings.Count;
    internal Dictionary<string, string> Strings => _strings;

    private bool LoadFile(string path)
    {
        try
        {
            if (!File.Exists(path))
                return false;
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return false;
            foreach (var property in document.RootElement.EnumerateObject())
                if (property.Value.ValueKind == JsonValueKind.String)
                    _strings[property.Name] = property.Value.GetString() ?? string.Empty;
            return _strings.Count > 0;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"ZEN string table load failed: {path}: {exception.Message}");
            return false;
        }
    }

    public bool TryGet(string key, out string value)
    {
        if (_strings.TryGetValue(key, out var found) && !string.IsNullOrEmpty(found))
        {
            value = found;
            return true;
        }
        value = Fallback(key);
        return value.Length > 0;
    }

    public string Get(string key, string? fallback = null)
    {
        if (_strings.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
            return value;
        if (!string.IsNullOrEmpty(fallback))
            return fallback!;
        var built = Fallback(key);
        return built.Length > 0 ? built : key;
    }

    private static string Fallback(string key) => key switch
    {
        "CONTINUE_BUTTON" => "Continue",
        "MAIN_MENU_BUTTON" => "Main Menu",
        "STORE_BACK_TO_GAME" => "GO BACK",
        "WATERING_CAN" => "Watering Can",
        "FERTILIZER" => "Fertilizer",
        "BUG_SPRAY" => "Bug Spray",
        "PHONOGRAPH" => "Phonograph",
        "CHOCOLATE" => "Chocolate",
        "GARDENING_GLOVE" => "Gardening Glove",
        "MONEY_SIGN" => "Money Sign",
        "WHEELBARROW" => "Wheelbarrow",
        "NEXT_GARDEN_TOOLTIP" => "visit other garden",
        "WATERING_CAN_TOOLTIP" => "water a plant",
        "FERTILIZER_TOOLTIP" => "fertilize a plant",
        "BUG_SPRAY_TOOLTIP" => "bug spray",
        "PHONOGRAPH_TOOLTIP" => "play music for a plant",
        "CHOCOLATE_TOOLTIP" => "chocolate",
        "GLOVE_TOOLTIP" => "move a plant",
        "MONEY_SIGN_TOOLTIP" => "sell a plant",
        "WHEELBARROW_TOOLTIP" => "holds plant for transporting",
        "DIALOG_ZEN_GARDEN_FULL" => "Oh no! Your garden is too full!",
        "ADVICE_FOUND_PLANT" => "You found a plant for your Zen Garden!",
        "ADVICE_NEED_WHEELBARROW" => "To move your plants between gardens, purchase a wheelbarrow from the shop!",
        "ZEN_ONLY_AQUATIC_PLANTS" => "You can only keep aquatic plants here. It's under water!",
        _ => string.Empty,
    };

    /// <summary>PvzpDrawStringWrapped equivalent: manual newlines, EN on spaces, CN on chars.</summary>
    public static List<string> Wrap(MenuFont font, string text, float maxWidth, float scale = 1f)
    {
        var lines = new List<string>();
        var limit = scale > 0.0001f ? maxWidth / scale : maxWidth;
        foreach (var paragraph in text.Replace("\r", string.Empty).Split('\n'))
        {
            if (paragraph.Length == 0 || font.Measure(paragraph, 1f) <= limit)
            {
                lines.Add(paragraph);
                continue;
            }
            var current = string.Empty;
            var words = paragraph.Split(' ');
            if (words.Length > 1 && !ContainsCjk(paragraph))
            {
                foreach (var word in words)
                {
                    var candidate = current.Length == 0 ? word : current + " " + word;
                    if (current.Length > 0 && font.Measure(candidate, 1f) > limit)
                    {
                        lines.Add(current);
                        current = word;
                    }
                    else current = candidate;
                }
                if (current.Length > 0) lines.Add(current);
                continue;
            }
            foreach (var ch in paragraph)
            {
                var candidate = current + ch;
                if (current.Length > 0 && font.Measure(candidate, 1f) > limit)
                {
                    lines.Add(current);
                    current = ch.ToString();
                }
                else current = candidate;
            }
            if (current.Length > 0) lines.Add(current);
        }
        return lines;
    }

    public static bool ContainsCjk(string text)
    {
        foreach (var ch in text)
            if (ch >= 0x2E80) return true;
        return false;
    }
}
