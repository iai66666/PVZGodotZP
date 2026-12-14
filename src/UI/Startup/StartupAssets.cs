using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Strict loader for the asset-pipeline startup_slice root.
///
/// Unlike the old menu prototype there is no fallback root and no procedural art:
/// a missing file/definition is recorded in <see cref="Errors"/> and the startup
/// audit exits non-zero. The root is selected by PVZ_STARTUP_ASSET_ROOT, then
/// res://assets_local/generated/startup_slice.
/// </summary>
public sealed class StartupAssets
{
    public const string DefaultRoot = "res://assets_local/generated/startup_slice";
    public const string AssetRootEnvironmentVariable = "PVZ_STARTUP_ASSET_ROOT";

    public static readonly string[] RequiredReanim =
    {
        "SelectorScreen",
        "LoadBar_sprout",
        "LoadBar_Zombiehead",
        "Zombie_hand",
        "SodRoll",
        "Zombie",
    };

    public static readonly string[] RequiredFonts =
    {
        "BrianneTod16",
        "BrianneTod32",
        "DwarvenTodcraft24",
        "HouseofTerror28",
    };

    public static readonly string[] RequiredMenuImages =
    {
        "images/SelectorScreen_Adventure_highlight.png",
        "images/SelectorScreen_StartAdventure_Highlight.png",
        "images/SelectorScreen_Survival_highlight.png",
        "images/SelectorScreen_Challenges_highlight.png",
        "images/SelectorScreen_vasebreaker_highlight.png",
        "menu_label_options.png",
        "menu_label_options_hl.png",
        "menu_label_help.png",
        "menu_label_help_hl.png",
        "menu_label_quit.png",
        "menu_label_quit_hl.png",
        "menu_level_numbers.png",
        "options_panel.png",
        "options_slider_slot.png",
        "options_slider_knob.png",
        "options_checkbox_off.png",
        "options_checkbox_on.png",
        "options_button.png",
        "options_button_down.png",
        "images/background3.jpg",
        "images/background1unsodded.jpg",
        "images/background1.jpg",
        "images/sod1row_masked.png",
        "images/PvZ_Logo_.png",
        "images/PvZ_Logo.jpg",
        "images/pool.jpg",
    };

    public static readonly string[] RequiredSounds =
    {
        "buttonclick.ogg",
        "gravebutton.ogg",
        "bleep.ogg",
        "roll_in.ogg",
        "evillaugh.ogg",
        "dirt_rise.ogg",
        "loadingbar_flower.ogg",
        "loadingbar_zombie.ogg",
        "tap.ogg",
        "limbs_pop.ogg",
        "losemusic.ogg",
        "menu_bgm.ogg",
        "hugewave.ogg",
        "siren.ogg",
        "bgm/waterygraves.ogg",
    };

    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MenuFont?> _fonts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AudioStream?> _sounds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReanimDefinition?> _reanims = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _layout = new(StringComparer.OrdinalIgnoreCase);
    private MenuAssets? _menuAssets;
    private bool _validated;

    public StartupAssets()
    {
        RootPath = ResolveRoot();
        AudioDirector.Instance?.RegisterAssetRoot(RootPath);
        if (!Directory.Exists(RootPath))
        {
            Errors.Add($"startup_slice root does not exist: {RootPath}");
            return;
        }
        _menuAssets = new MenuAssets(RootPath);
        LoadManifest();
    }

    public string RootPath { get; }
    public ReanimAssetLibrary? ReanimLibrary { get; private set; }
    public MenuAssets? MenuLayer => _menuAssets;
    public StartupStrings? Strings { get; private set; }
    public StartupLocalization? Localization { get; private set; }
    public IntroBoardData? IntroBoard { get; private set; }
    public IntroCutsceneData? IntroCutscene { get; private set; }
    public List<string> Errors { get; } = new();
    public List<string> Warnings { get; } = new();
    public bool IsValid => Errors.Count == 0;

    public void LoadLocalization(string requestedLanguage)
    {
        if (Localization != null)
            return;
        Localization = StartupLocalization.Load(this, requestedLanguage);
        foreach (var warning in Localization.Warnings)
            Warnings.Add(warning);
        GD.Print($"LOCALE requested={Localization.RequestedLanguage} resolved={Localization.Language} " +
                 $"fallbackEn={Localization.FallbackToEnglish} font={Localization.Font?.Name ?? "<base>"} " +
                 $"artOverrides={Localization.LocalizedReanimTextureCount}");
        foreach (var warning in Localization.Warnings)
            GD.PushWarning("LOCALE " + warning);
    }

    public bool Validate()
    {
        if (_validated)
            return IsValid;
        _validated = true;
        Errors.Clear();
        Warnings.Clear();

        if (!Directory.Exists(RootPath))
        {
            Errors.Add($"startup_slice root does not exist: {RootPath}");
            return false;
        }

        RequireFile("manifest.json");
        foreach (var (key, fallback) in RequiredImagePaths())
            RequireImage(key, fallback);

        foreach (var image in RequiredMenuImages)
            RequireImage("menuUi", image);

        Strings = StartupStrings.Load(RootPath, Errors);
        IntroBoard = IntroBoardData.Load(RootPath, Errors);
        IntroCutscene = IntroCutsceneData.Load(RootPath, Errors);

        foreach (var fontName in RequiredFonts)
            RequireFont(fontName);

        foreach (var soundName in RequiredSounds)
            RequireSound(soundName);

        ReanimLibrary = null;
        var reanimRoot = Path.Combine(RootPath, "reanim");
        if (!Directory.Exists(reanimRoot))
        {
            Errors.Add($"reanim root does not exist: {reanimRoot}");
        }
        else
        {
            try
            {
                ReanimLibrary = new ReanimAssetLibrary(reanimRoot);
                foreach (var name in RequiredReanim)
                    RequireReanim(name);
                if (IntroBoard != null)
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var plant in IntroBoard.Plants)
                    {
                        if (seen.Add(plant.Reanim))
                            RequireReanim(plant.Reanim);
                    }
                    foreach (var zombie in IntroBoard.Zombies)
                    {
                        if (seen.Add(zombie.Reanim))
                            RequireReanim(zombie.Reanim);
                    }
                }
            }
            catch (Exception exception)
            {
                Errors.Add($"reanim library failed: {exception.Message}");
            }
        }

        foreach (var warning in Warnings)
            GD.Print("STARTUP asset warning: " + warning);
        foreach (var error in Errors)
            GD.PrintErr("STARTUP asset ERROR: " + error);
        GD.Print($"STARTUP assets root={RootPath} valid={IsValid} errors={Errors.Count} warnings={Warnings.Count}");
        return IsValid;
    }

    public Texture2D? Texture(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return null;
        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        if (_textures.TryGetValue(normalized, out var cached))
            return cached;
        var texture = _menuAssets?.Texture(normalized);
        _textures[normalized] = texture;
        if (texture == null)
            Errors.Add($"missing texture: {normalized}");
        return texture;
    }

    public MenuFont? Font(string name)
    {
        if (_fonts.TryGetValue(name, out var cached))
            return cached;
        var font = _menuAssets?.Font(name);
        _fonts[name] = font;
        if (font == null)
            Errors.Add($"missing font: fonts/{name}.fnt");
        return font;
    }

    public AudioStream? Sound(string fileName)
    {
        if (_sounds.TryGetValue(fileName, out var cached))
            return cached;
        var path = Path.Combine(RootPath, "sounds", fileName);
        AudioStream? stream = null;
        if (!File.Exists(path))
        {
            Errors.Add($"missing sound: sounds/{fileName}");
        }
        else
        {
            try
            {
                stream = AudioStreamOggVorbis.LoadFromFile(path);
            }
            catch (Exception exception)
            {
                Errors.Add($"sound load failed: sounds/{fileName}: {exception.Message}");
            }
        }
        _sounds[fileName] = stream;
        return stream;
    }

    public ReanimDefinition? Reanim(string name)
    {
        if (_reanims.TryGetValue(name, out var cached))
            return cached;
        ReanimDefinition? definition = null;
        try
        {
            definition = ReanimLibrary?.LoadDefinition(name);
        }
        catch (Exception exception)
        {
            Errors.Add($"reanim '{name}' failed: {exception.Message}");
        }
        if (definition == null)
            Errors.Add($"missing reanim definition: {name}");
        else if (definition.MissingImageSymbols.Count > 0)
            Errors.Add($"reanim '{name}' missing images: {string.Join(",", definition.MissingImageSymbols)}");
        _reanims[name] = definition;
        return definition;
    }

    public bool HasFile(string relativePath) =>
        File.Exists(Path.Combine(RootPath, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    public string Report()
    {
        var lines = new List<string>
        {
            $"startup_slice={RootPath}",
            $"valid={IsValid} errors={Errors.Count} warnings={Warnings.Count}",
        };
        lines.AddRange(Errors.ConvertAll(error => "ERROR " + error));
        lines.AddRange(Warnings.ConvertAll(warning => "WARN " + warning));
        return string.Join("\n", lines);
    }

    private void LoadManifest()
    {
        var manifestPath = Path.Combine(RootPath, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            Errors.Add($"missing manifest: {manifestPath}");
            return;
        }
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = document.RootElement;
            if (root.TryGetProperty("schemaVersion", out var schema) && schema.ValueKind == JsonValueKind.Number)
                Warnings.Add($"manifest schemaVersion={schema.GetInt32()}");
            if (root.TryGetProperty("singleRoot", out var singleRoot) &&
                singleRoot.ValueKind == JsonValueKind.False)
                Errors.Add("manifest is not a singleRoot bundle");
            if (root.TryGetProperty("rootPolicy", out var policy) &&
                policy.TryGetProperty("fallbacksAllowed", out var fallbacks) &&
                fallbacks.ValueKind == JsonValueKind.True)
                Errors.Add("manifest allows fallback roots; startup requires single-root only");

            if (root.TryGetProperty("layout", out var layout) && layout.TryGetProperty("startup", out var layoutStartup))
                CopyStringFields(layoutStartup);
            if (root.TryGetProperty("startup", out var startup))
                CopyStringFields(startup);
            if (root.TryGetProperty("startup", out var startupForLoading) && startupForLoading.TryGetProperty("loading", out var loading))
            {
                if (loading.TryGetProperty("dirt", out var dirt) && dirt.ValueKind == JsonValueKind.String)
                    _layout["loadBarDirt"] = dirt.GetString()!;
                if (loading.TryGetProperty("grass", out var grass) && grass.ValueKind == JsonValueKind.String)
                    _layout["loadBarGrass"] = grass.GetString()!;
            }
            foreach (var (key, value) in _layout)
                Warnings.Add($"manifest layout {key}={value}");
        }
        catch (Exception exception)
        {
            Errors.Add($"manifest parse failed: {exception.Message}");
        }
    }

    private void CopyStringFields(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return;
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
                _layout[property.Name] = property.Value.GetString()!;
        }
    }

    private IEnumerable<KeyValuePair<string, string>> RequiredImagePaths()
    {
        yield return Pair("bootLogo", "images/PopCap_Logo.jpg");
        yield return Pair("titleBackground", "title_background.jpg");
        yield return Pair("titleLogo", "title_logo.png");
        yield return Pair("loadBarDirt", "images/LoadBar_dirt.png");
        yield return Pair("loadBarGrass", "images/LoadBar_grass.png");
        yield return Pair("sodRollCap", "images/SodRollCap.png");
    }

    private KeyValuePair<string, string> Pair(string key, string fallback) =>
        new(key, _layout.TryGetValue(key, out var path) && !string.IsNullOrWhiteSpace(path) ? path : fallback);

    private void RequireFile(string relativePath)
    {
        if (!HasFile(relativePath))
            Errors.Add($"missing file: {relativePath}");
    }

    private void RequireImage(string key, string path)
    {
        if (!HasFile(path))
        {
            Errors.Add($"missing startup image ({key}): {path}");
            return;
        }
        Texture(path);
    }

    private void RequireFont(string name)
    {
        var fnt = $"fonts/{name}.fnt";
        if (!HasFile(fnt))
        {
            Errors.Add($"missing font: {fnt}");
            return;
        }
        Font(name);
    }

    private void RequireSound(string name)
    {
        Sound(name);
    }

    private void RequireReanim(string name)
    {
        if (ReanimLibrary?.FindDefinitionFile(name) == null)
        {
            Errors.Add($"missing reanim definition: {name}");
            return;
        }
        Reanim(name);
    }

    public static string ResolveRoot(string? explicitRoot = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
            return ToAbsolutePath(explicitRoot);
        var environmentRoot = OS.GetEnvironment(AssetRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(environmentRoot))
            return ToAbsolutePath(environmentRoot);
        return ToAbsolutePath(DefaultRoot);
    }

    public static string ToAbsolutePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            path = DefaultRoot;
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }
}