using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Runtime localization for title/menu/profile/options. English is the base.
/// zh-Hans uses locale/zh-Hans strings+fonts and CN overlay images/reanim textures
/// from locale/cn_shared. Missing Chinese strings or fonts fall back to English
/// with an explicit warning; no Chinese text is drawn through a Latin-only font.
/// </summary>
public sealed class StartupLocalization
{
    public static readonly string[] RequiredKeys =
    {
        "TITLE_LOADING",
        "TITLE_CLICK_START",
        "MENU_HELP_PLACEHOLDER",
        "MENU_MODE_LOCKED",
        "MODE_MINIGAMES",
        "MODE_PUZZLE",
        "MODE_SURVIVAL",
        "OPTIONS_MUSIC",
        "OPTIONS_SFX",
        "OPTIONS_3D",
        "OPTIONS_FULLSCREEN",
        "OPTIONS_OK",
    };

    private static readonly Dictionary<string, string> English = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TITLE_LOADING"] = "LOADING...",
        ["TITLE_CLICK_START"] = "CLICK TO START!",
        ["MENU_HELP_PLACEHOLDER"] = "Help is a placeholder in this build.",
        ["MENU_MODE_LOCKED"] = "{MODE} locked — progress further in Adventure.",
        ["MODE_MINIGAMES"] = "Mini-Games",
        ["MODE_PUZZLE"] = "Puzzle",
        ["MODE_SURVIVAL"] = "Survival",
        ["OPTIONS_MUSIC"] = "Music",
        ["OPTIONS_SFX"] = "Sound FX",
        ["OPTIONS_3D"] = "3D Acceleration",
        ["OPTIONS_FULLSCREEN"] = "Full Screen",
        ["OPTIONS_WIDESCREEN"] = "16:9 Widescreen",
        ["OPTIONS_OK"] = "OK",
        ["MAIN_MENU_BUTTON"] = "Main Menu",
        ["INTRO_PRESENTS"] = "PopCap Games Presents",
        ["PLAYERS_HOUSE"] = "{PLAYER}'s House",
        ["MENU_WELCOME_BACK"] = "Welcome back, neighbor!",
        ["MENU_START_ADVENTURE"] = "Let's Go!",
        ["MENU_IF_NOT_YOU"] = "If this is not you, click me!",
        // v1.0.26 GameSelector sunflower trophy tooltips: the EN text lives in the almanac
        // LawnStrings table (not the base EN table the menu loads), so the menu defaults carry it.
        ["SILVER_SUNFLOWER_TOOLTIP"] = "Collect all the trophies in mini-games, puzzle, & survival to get the Gold Sunflower Trophy!",
        ["GOLD_SUNFLOWER_TOOLTIP"] = "You've finished \nadventure 1 time!",
        ["GOLD_SUNFLOWER_TOOLTIP_PLURAL"] = "You've finished \nadventure {COUNT} times!",
        // v1.0.27 LawnDialog confirmations: trophy credits rewatch (port extension) + 1051 ConfirmQuit.
        ["CREDITS_REWATCH_HEADER"] = "Credits",
        ["CREDITS_REWATCH_BODY"] = "Watch the credits again?",
        ["DIALOG_BUTTON_YES"] = "YES",
        ["DIALOG_BUTTON_NO"] = "NO",
        ["DIALOG_BUTTON_OK"] = "OK",
        ["DIALOG_BUTTON_CANCEL"] = "CANCEL",
        ["QUIT_HEADER"] = "Quit",
        ["QUIT_MESSAGE"] = "Are you sure you wish to \nquit the game?",
        ["QUIT_BUTTON"] = "Quit",
    };

    // Code-only keys whose text is not present in LawnStrings (options/help/locked/title).
    private static readonly Dictionary<string, string> ChineseDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TITLE_LOADING"] = "加载中...",
        ["TITLE_CLICK_START"] = "点击开始",
        ["MENU_WELCOME_BACK"] = "欢迎回来，我的朋友！",
        ["MENU_START_ADVENTURE"] = "开始冒险吧",
        ["MENU_IF_NOT_YOU"] = "如果这不是你的存档，请点我！",
        ["MENU_HELP_PLACEHOLDER"] = "帮助功能暂未实现。",
        ["MENU_MODE_LOCKED"] = "{MODE}未解锁，请先在冒险模式中推进。",
        ["MODE_MINIGAMES"] = "迷你游戏",
        ["MODE_PUZZLE"] = "解密",
        ["MODE_SURVIVAL"] = "生存",
        ["OPTIONS_MUSIC"] = "音乐",
        ["OPTIONS_SFX"] = "音效",
        ["OPTIONS_3D"] = "3D加速",
        ["OPTIONS_FULLSCREEN"] = "全屏",
        ["OPTIONS_WIDESCREEN"] = "16:9 屏幕",
        ["OPTIONS_OK"] = "确定",
        ["MORE_SETTINGS"] = "更多设置",
        ["MORE_SETTINGS_BACK"] = "返回",
        ["MAIN_MENU_BUTTON"] = "主菜单",
        ["INTRO_PRESENTS"] = "PopCap Games 出品",
        ["PLAYERS_HOUSE"] = "{PLAYER}的房子",
        // v1.0.27 LawnDialog confirmations (QUIT_* also come from the CN LawnStrings whitelist).
        ["CREDITS_REWATCH_HEADER"] = "制作人员名单",
        ["CREDITS_REWATCH_BODY"] = "再看一次制作人员名单？",
        ["DIALOG_BUTTON_YES"] = "是",
        ["DIALOG_BUTTON_NO"] = "否",
        ["DIALOG_BUTTON_OK"] = "确定",
        ["DIALOG_BUTTON_CANCEL"] = "取消",
        ["QUIT_HEADER"] = "退出",
        ["QUIT_MESSAGE"] = "确定要退出游戏吗？",
        ["QUIT_BUTTON"] = "退出游戏",
    };

    private readonly Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _warnings = new();
    private readonly MenuAssets _menuAssets;
    private string _localeRoot = string.Empty;
    private string _sharedRoot = string.Empty;
    private readonly string _assetsRoot;

    private StartupLocalization(StartupAssets assets, string requested, MenuAssets menuAssets)
    {
        _menuAssets = menuAssets;
        _assetsRoot = assets.RootPath;
        RequestedLanguage = StartupLanguage.Normalize(requested);
        Language = StartupLanguage.English;
        _strings = new Dictionary<string, string>(English, StringComparer.OrdinalIgnoreCase);
        if (assets.Strings != null)
        {
            foreach (var key in RequiredKeys.Concat(new[] { "INTRO_PRESENTS", "PLAYERS_HOUSE" }))
            {
                var value = assets.Strings.Get(key);
                if (!string.IsNullOrEmpty(value))
                    _strings[key] = value;
            }
        }
    }

    public string RequestedLanguage { get; }
    public string Language { get; private set; }
    public bool FallbackToEnglish { get; private set; }
    public bool IsChinese => Language.StartsWith("zh", StringComparison.Ordinal);
    public MenuFont? Font { get; private set; }
    public MenuFont? SmallFont { get; private set; }
    public MenuFont? OptionsFont { get; private set; }
    public MenuFont? BigFont { get; private set; }
    public MenuFont? HintFont { get; private set; }
    public ReanimDefinition? SelectorScreen { get; private set; }
    public int LocalizedReanimTextureCount { get; private set; }
    public List<string> LocalizedReanimSymbols { get; } = new();
    public bool UsesCleanWelcomeSign { get; private set; }
    public IReadOnlyList<string> Warnings => _warnings;

    public static StartupLocalization Load(StartupAssets assets, string requested)
    {
        var menuAssets = assets.MenuLayer ?? throw new InvalidOperationException("MenuAssets missing");
        var localization = new StartupLocalization(assets, requested, menuAssets);
        var requestedLanguage = localization.RequestedLanguage;
        if (!StartupLanguage.IsChinese(requestedLanguage))
            return localization;

        var candidates = new List<string> { requestedLanguage };
        if (requestedLanguage == StartupLanguage.TraditionalChinese)
            candidates.Add(StartupLanguage.SimplifiedChinese);
        if (!candidates.Contains("zh", StringComparer.OrdinalIgnoreCase))
            candidates.Add("zh");

        foreach (var language in candidates)
        {
            var localeRoot = Path.Combine(assets.RootPath, "locale", language);
            if (!Directory.Exists(localeRoot))
                continue;
            var fonts = LoadFonts(localeRoot, menuAssets, localization._warnings);
            var loaded = LoadStrings(localeRoot, localization._warnings);
            if (loaded.Count == 0)
            {
                localization._warnings.Add($"locale {language}: no strings resources; falling back to en");
                continue;
            }
            if (fonts.Count == 0)
            {
                localization._warnings.Add($"locale {language}: no Chinese .fnt font; falling back to en to avoid tofu");
                continue;
            }

            localization.Language = language == "zh" ? StartupLanguage.SimplifiedChinese : language;
            localization._localeRoot = localeRoot;
            localization._sharedRoot = FindSharedRoot(localeRoot);
            localization.Font = PickFont(fonts, "cn19");
            localization.SmallFont = PickFont(fonts, "cn12");
            localization.OptionsFont = PickFont(fonts, "cn15");
            localization.BigFont = PickFont(fonts, "cn36");
            localization.HintFont = PickFont(fonts, "cn24b");
            localization.FallbackToEnglish = false;
            foreach (var pair in loaded)
                localization._strings[pair.Key] = pair.Value;
            // v1.0.27: code-only CN defaults (no LawnStrings entry) must override the English
            // seed copies in _strings, otherwise Get() returns the English seed first. These two
            // are the port's rewatch-credits confirmation header/body shown by LawnConfirmDialog.
            foreach (var key in new[] { "CREDITS_REWATCH_HEADER", "CREDITS_REWATCH_BODY" })
                if (ChineseDefaults.TryGetValue(key, out var cnDefault))
                    localization._strings[key] = cnDefault;
            if (localization.Language != requestedLanguage)
                localization._warnings.Add($"locale {requestedLanguage} missing; using {localization.Language}");
            foreach (var key in RequiredKeys)
            {
                if (!loaded.ContainsKey(key))
                    localization._warnings.Add($"locale {localization.Language}: missing text key {key}; using en");
            }
            TryLoadLocalizedArt(assets, localeRoot, localization);
            return localization;
        }

        localization.Language = StartupLanguage.English;
        localization.FallbackToEnglish = true;
        localization._warnings.Add($"locale {requestedLanguage} resources unavailable; falling back to en");
        return localization;
    }

    public string Get(string key, string? fallback = null)
    {
        if (_strings.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
        {
            if (Font == null || Font.Covers(value))
                return value;
            _warnings.Add($"font {Font.Name} missing glyphs for {key}; using en");
        }
        if (IsChinese && ChineseDefaults.TryGetValue(key, out var chinese) &&
            (Font == null || Font.Covers(chinese)))
            return chinese;
        if (!string.IsNullOrEmpty(fallback))
            return fallback;
        if (English.TryGetValue(key, out var english))
            return english;
        _warnings.Add($"missing localization key: {key}");
        return key;
    }

    public string Format(string key, string token, string value, string? fallback = null) =>
        Get(key, fallback).Replace(token, value, StringComparison.Ordinal);

    public string PlayerHouse(string playerName)
    {
        var houseName = playerName.TrimEnd('!');
        return Get("PLAYERS_HOUSE").Replace("{PLAYER}", houseName, StringComparison.Ordinal);
    }

    /// <summary>CN options tombstone: color JPEG + base alpha mask, no black JPEG box.</summary>
    public Texture2D? OptionsPanel()
    {
        if (!IsChinese || string.IsNullOrEmpty(_sharedRoot))
            return null;
        var colorPath = Path.Combine(_sharedRoot, "images", "options_menuback.jpg");
        var maskPath = Path.Combine(_assetsRoot, "options_panel.png");
        if (!File.Exists(colorPath) || !File.Exists(maskPath))
        {
            _warnings.Add("CN options panel image or base alpha mask missing; using en panel");
            return null;
        }
        try
        {
            var color = Godot.Image.LoadFromFile(colorPath);
            var mask = Godot.Image.LoadFromFile(maskPath);
            if (color == null || mask == null || color.GetWidth() != mask.GetWidth() || color.GetHeight() != mask.GetHeight())
                return null;
            color.Convert(Godot.Image.Format.Rgba8);
            mask.Convert(Godot.Image.Format.Rgba8);
            for (var y = 0; y < color.GetHeight(); y++)
            {
                for (var x = 0; x < color.GetWidth(); x++)
                {
                    var pixel = color.GetPixel(x, y);
                    pixel.A = mask.GetPixel(x, y).A;
                    color.SetPixel(x, y, pixel);
                }
            }
            return ImageTexture.CreateFromImage(color);
        }
        catch (Exception exception)
        {
            _warnings.Add($"CN options panel composite failed: {exception.Message}");
            return null;
        }
    }

    /// <summary>CN title logo: color JPEG + CN alpha mask, composited without a black box.</summary>
    public Texture2D? TitleLogo()
    {
        if (!IsChinese || string.IsNullOrEmpty(_sharedRoot))
            return null;
        var colorPath = Path.Combine(_sharedRoot, "images", "PvZ_Logo.jpg");
        var maskPath = Path.Combine(_sharedRoot, "images", "PvZ_Logo_.png");
        if (!File.Exists(colorPath) || !File.Exists(maskPath))
        {
            _warnings.Add("CN title logo image or mask missing; using en logo");
            return null;
        }
        try
        {
            var color = Godot.Image.LoadFromFile(colorPath);
            var mask = Godot.Image.LoadFromFile(maskPath);
            if (color == null || mask == null || color.GetWidth() != mask.GetWidth() || color.GetHeight() != mask.GetHeight())
                return null;
            color.Convert(Godot.Image.Format.Rgba8);
            mask.Convert(Godot.Image.Format.Rgba8);
            for (var y = 0; y < color.GetHeight(); y++)
            {
                for (var x = 0; x < color.GetWidth(); x++)
                {
                    var pixel = color.GetPixel(x, y);
                    var maskPixel = mask.GetPixel(x, y);
                    pixel.A = Math.Max(maskPixel.R, Math.Max(maskPixel.G, maskPixel.B));
                    color.SetPixel(x, y, pixel);
                }
            }
            return ImageTexture.CreateFromImage(color);
        }
        catch (Exception exception)
        {
            _warnings.Add($"CN title logo composite failed: {exception.Message}");
            return null;
        }
    }

    /// <summary>Localized baked UI image, if the locale/manifest supplies one; otherwise null.</summary>
    public Texture2D? Texture(string relative)
    {
        if (!IsChinese)
            return null;
        var normalized = relative.Replace('\\', '/').TrimStart('/');
        var fileName = Path.GetFileName(normalized);
        var candidates = new List<string>();
        if (!string.IsNullOrEmpty(_localeRoot))
        {
            candidates.Add(Path.Combine(_localeRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
            candidates.Add(Path.Combine(_localeRoot, "images", fileName));
        }
        if (!string.IsNullOrEmpty(_sharedRoot))
        {
            candidates.Add(Path.Combine(_sharedRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
            candidates.Add(Path.Combine(_sharedRoot, "images", fileName));
            candidates.Add(Path.Combine(_sharedRoot, "reanim", fileName));
        }
        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(candidate))
                continue;
            var texture = _menuAssets.TextureAbsolute(candidate);
            if (texture != null)
                return texture;
        }
        return null;
    }

    private static string FindSharedRoot(string localeRoot)
    {
        var shared = Path.GetFullPath(Path.Combine(localeRoot, "..", "cn_shared"));
        return Directory.Exists(shared) ? shared : string.Empty;
    }

    private static Dictionary<string, MenuFont> LoadFonts(string localeRoot, MenuAssets menuAssets, List<string> warnings)
    {
        var result = new Dictionary<string, MenuFont>(StringComparer.OrdinalIgnoreCase);
        var directory = Path.Combine(localeRoot, "fonts");
        if (!Directory.Exists(directory))
            return result;
        foreach (var file in Directory.GetFiles(directory, "*.fnt", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var font = MenuFont.Load(file, menuAssets);
                result[Path.GetFileNameWithoutExtension(file)] = font;
            }
            catch (Exception exception)
            {
                warnings.Add($"locale font load failed {file}: {exception.Message}");
            }
        }
        return result;
    }

    private static MenuFont? PickFont(Dictionary<string, MenuFont> fonts, string name)
    {
        if (fonts.TryGetValue(name, out var font))
            return font;
        return fonts.Values.FirstOrDefault();
    }

    private static Dictionary<string, string> LoadStrings(string localeRoot, List<string> warnings)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sharedRoot = FindSharedRoot(localeRoot);
        if (!string.IsNullOrEmpty(sharedRoot))
        {
            var startupText = Path.Combine(sharedRoot, "strings", "startup_text.json");
            LoadStartupText(startupText, result, warnings);
            var lawn = Path.Combine(sharedRoot, "strings", "LawnStrings.json");
            LoadLawnStrings(lawn, result, warnings);
            // v1.1.0 V110-71/72: the generated cn_shared table is gitignored; apply the tracked
            // CN_V2 overrides here in the startup path (locale-specific strings.json below still win).
            CnV2StringOverrides.Apply(result);
        }

        var candidates = new[]
        {
            Path.Combine(localeRoot, "strings.json"),
            Path.Combine(localeRoot, "startup_strings.json"),
            Path.Combine(localeRoot, "menu_strings.json"),
            Path.Combine(localeRoot, "text", "startup_strings.json"),
            Path.Combine(localeRoot, "text", "menu_strings.json"),
        };
        foreach (var path in candidates)
        {
            if (!File.Exists(path))
                continue;
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.String)
                        result[property.Name] = property.Value.GetString() ?? string.Empty;
                }
            }
            catch (Exception exception)
            {
                warnings.Add($"locale strings load failed {path}: {exception.Message}");
            }
        }
        if (!result.ContainsKey("TITLE_CLICK_START") && result.TryGetValue("CLICK_TO_START", out var click))
            result["TITLE_CLICK_START"] = click;
        return result;
    }

    private static void LoadStartupText(string path, Dictionary<string, string> result, List<string> warnings)
    {
        if (!File.Exists(path))
            return;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (!document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return;
            foreach (var item in items.EnumerateArray())
            {
                if (!item.TryGetProperty("key", out var keyElement) ||
                    !item.TryGetProperty("cn", out var cnElement) ||
                    cnElement.ValueKind != JsonValueKind.String)
                    continue;
                var key = keyElement.GetString();
                var cn = cnElement.GetString();
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(cn))
                    continue;
                result[key] = cn;
                if (key == "CLICK_TO_START")
                    result["TITLE_CLICK_START"] = cn;
                if (key == "LEVEL_NUMBER")
                    result["LEVEL_NUMBER"] = cn;
            }
        }
        catch (Exception exception)
        {
            warnings.Add($"locale startup_text load failed {path}: {exception.Message}");
        }
    }

    private static void LoadLawnStrings(string path, Dictionary<string, string> result, List<string> warnings)
    {
        if (!File.Exists(path))
            return;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String)
                    continue;
                // 1051 CN table ships a few keys with stray trailing spaces (e.g.
                // "ITS_RAINING_SEEDS "); the source lookup uses the canonical key, so trim.
                var key = property.Name.Trim();
                var value = property.Value.GetString() ?? string.Empty;
                if (string.IsNullOrEmpty(value))
                    continue;
                switch (key)
                {
                    case "INTRO_PRESENTS":
                    case "PLAYERS_HOUSE":
                    case "CLICK_TO_START":
                    case "MAIN_MENU_BUTTON":
                        result[key] = value;
                        if (key == "CLICK_TO_START")
                            result["TITLE_CLICK_START"] = value;
                        break;
                    case "MINIGAME_LOCKED_MESSAGE":
                        result["LOCKED_MINIGAMES"] = value;
                        break;
                    case "PUZZLE_LOCKED_MESSAGE":
                        result["LOCKED_PUZZLE"] = value;
                        break;
                    case "SURVIVAL_LOCKED_MESSAGE":
                        result["LOCKED_SURVIVAL"] = value;
                        break;
                    // v1.0.26 GameSelector::UpdateTooltip 663-673: the CN LawnStrings table
                    // ships these three keys; keep them in the loaded menu strings.
                    case "SILVER_SUNFLOWER_TOOLTIP":
                    case "GOLD_SUNFLOWER_TOOLTIP":
                    case "GOLD_SUNFLOWER_TOOLTIP_PLURAL":
                    // v1.0.27 LawnDialog confirmations (1051 ConfirmQuit + shared button captions).
                    case "QUIT_HEADER":
                    case "QUIT_MESSAGE":
                    case "QUIT_BUTTON":
                    case "DIALOG_BUTTON_OK":
                    case "DIALOG_BUTTON_CANCEL":
                    case "DIALOG_BUTTON_YES":
                    case "DIALOG_BUTTON_NO":
                        result[key] = value;
                        break;
                }
            }
        }
        catch (Exception exception)
        {
            warnings.Add($"locale LawnStrings load failed {path}: {exception.Message}");
        }
    }

    private static void TryLoadLocalizedArt(StartupAssets assets, string localeRoot, StartupLocalization localization)
    {
        var sharedRoot = localization._sharedRoot;
        var definition = assets.Reanim("SelectorScreen");
        if (definition == null)
        {
            localization._warnings.Add("SelectorScreen definition missing; cannot apply CN baked art");
            return;
        }

        if (!string.IsNullOrEmpty(sharedRoot))
        {
            var reanimRoot = Path.Combine(sharedRoot, "reanim");
            if (Directory.Exists(reanimRoot))
            {
                // Opaque CN background/cloud/tree JPEGs must never replace the EN
                // selector background (that produced the large black center). Only
                // alpha-bearing buttons and wood signs may be overlaid.
                var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "SelectorScreen_Adventure_button",
                    "SelectorScreen_Challenges_button",
                    "SelectorScreen_StartAdventure_Button1",
                    "SelectorScreen_Survival_button",
                    "SelectorScreen_Vasebreaker_button",
                    "SelectorScreen_WoodSign1",
                    "SelectorScreen_WoodSign2",
                };
                // CN 原版 WoodSign1.png already bakes the localized green welcome line
                // ("欢迎回来，我的朋友！") in its native face/size.  The generated clean
                // plate is only a fallback for bundles that lack that original CN art;
                // preferring it made SelectorMenuScreen paint cn19 over the wood sign.
                var bakedWelcome = Path.Combine(reanimRoot, "SelectorScreen_WoodSign1.png");
                var cleanWelcome = Path.Combine(reanimRoot, "SelectorScreen_WoodSign1_clean.png");
                var useCleanWelcome = localization.IsChinese && !File.Exists(bakedWelcome) && File.Exists(cleanWelcome);
                foreach (var file in Directory.GetFiles(reanimRoot, "*.*", SearchOption.TopDirectoryOnly))
                {
                    var extension = Path.GetExtension(file).ToLowerInvariant();
                    if (extension != ".png" && extension != ".jpg" && extension != ".jpeg")
                        continue;
                    var fileStem = Path.GetFileNameWithoutExtension(file);
                    if (!allowed.Contains(fileStem))
                        continue;
                    if (fileStem.Equals("SelectorScreen_WoodSign1", StringComparison.OrdinalIgnoreCase) && useCleanWelcome)
                        continue;
                    var symbol = definition.ImageFiles
                        .Where(pair => string.Equals(
                            Path.GetFileNameWithoutExtension(pair.Value.Replace('\\', '/')),
                            fileStem,
                            StringComparison.OrdinalIgnoreCase))
                        .Select(pair => pair.Key)
                        .FirstOrDefault();
                    if (symbol == null)
                        continue;
                    var texture = localization._menuAssets.TextureAbsolute(file);
                    if (texture == null)
                        continue;
                    if (definition.OverrideTexture(symbol, texture))
                    {
                        localization.LocalizedReanimTextureCount++;
                        localization.LocalizedReanimSymbols.Add(symbol);
                    }
                }
                if (useCleanWelcome)
                {
                    var symbol = definition.ImageFiles
                        .FirstOrDefault(pair => string.Equals(
                            Path.GetFileNameWithoutExtension(pair.Value.Replace('\\', '/')),
                            "SelectorScreen_WoodSign1",
                            StringComparison.OrdinalIgnoreCase))
                        .Key;
                    var texture = localization._menuAssets.TextureAbsolute(cleanWelcome);
                    if (!string.IsNullOrEmpty(symbol) && texture != null && definition.OverrideTexture(symbol, texture))
                    {
                        localization.LocalizedReanimTextureCount++;
                        localization.LocalizedReanimSymbols.Add(symbol);
                        localization.UsesCleanWelcomeSign = true;
                    }
                }
            }
        }

        localization.SelectorScreen = definition;
        if (localization.LocalizedReanimTextureCount == 0)
            localization._warnings.Add("localized baked SelectorScreen art missing; using en baked art (dynamic text/font are localized)");
    }
}
