using Godot;
using PVZGodotZP.Presentation;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// 新 LevelScene 的唯一素材入口。复用已验收的 startup_slice 根（菜单/1-0 资源），
/// 通过 MenuAssets/ReanimAssetLibrary 直接读盘；不依赖已删除的旧 Battle 资产类。
/// </summary>
public sealed class LevelAssets
{
    public const string DefaultRoot = MenuAssets.DefaultRoot;

    private readonly Dictionary<string, ReanimDefinition?> _reanims = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AudioStream?> _sounds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _soundRoots = new();
    private ReanimAssetLibrary? _reanim;

    public LevelAssets(string? explicitRoot = null)
    {
        AssetRoot = MenuAssets.ResolveRoot(explicitRoot);
        AudioDirector.Instance?.RegisterAssetRoot(AssetRoot);
        Menu = new MenuAssets(AssetRoot);
        var reanimRoot = Path.Combine(AssetRoot, "reanim");
        if (Directory.Exists(reanimRoot))
        {
            try
            {
                _reanim = new ReanimAssetLibrary(reanimRoot);
            }
            catch (Exception exception)
            {
                Warnings.Add($"reanim library failed: {exception.Message}");
            }
        }
        else
        {
            Warnings.Add($"reanim root missing: {reanimRoot}");
        }

        _soundRoots.Add(AssetRoot);
        foreach (var sibling in new[] { "battle_all", "battle_1_1" })
        {
            var path = Path.GetFullPath(Path.Combine(AssetRoot, "..", sibling));
            if (Directory.Exists(path) && !_soundRoots.Contains(path, StringComparer.OrdinalIgnoreCase))
                _soundRoots.Add(path);
        }

        var stringErrors = new List<string>();
        Strings = StartupStrings.Load(AssetRoot, stringErrors);
        foreach (var error in stringErrors)
            Warnings.Add("strings: " + error);

        // Source SeedBank::Draw uses FONT_CONTINUUMBOLD14 centered at (34,78).
        SunFont = Menu.Font("ContinuumBold14") ?? Menu.Font("DwarvenTodcraft24") ?? Menu.Font("HouseofTerror28");
        HintFont = Menu.Font("BrianneTod32") ?? Menu.Font("HouseofTerror28");
        // Original MessageWidget::GetFont: MESSAGE_STYLE_HINT_STAY / TUTORIAL_LATER* use FONT_HOUSEOFTERROR28.
        // Advice keeps its own font so the other _fontHint HUD/tutorial labels are not changed.
        AdviceFont = Menu.Font("HouseofTerror28") ?? HintFont;
        SmallFont = Menu.Font("DwarvenTodcraft18") ?? Menu.Font("DwarvenTodcraft24") ?? Menu.Font("BrianneTod16");
        // HouseofTerror28 renders as black boxes with this BMFont page; use the validated
        // BrianneTod32 hint font for the PLAYERS_HOUSE label until the font page is fixed.
        HouseFont = HintFont ?? Menu.Font("HouseofTerror28");
        foreach (var warning in Menu.Warnings)
            Warnings.Add(warning);
        Localization = new LevelLocalization(this);
        GD.Print($"LEVEL assets root={AssetRoot} textureCache={Menu.LoadedTextureCount} " +
                 $"reanim={(_reanim != null ? "ok" : "missing")} warnings={Warnings.Count}");
    }

    public string AssetRoot { get; }
    public MenuAssets Menu { get; }

    /// <summary>唯一 reanim 运行时（Presentation/Reanim，D 类保留）。</summary>
    public ReanimAssetLibrary? ReanimLibrary => _reanim;
    public StartupStrings? Strings { get; }
    public MenuFont? SunFont { get; }
    public MenuFont? HintFont { get; }
    public MenuFont? AdviceFont { get; }
    public MenuFont? SmallFont { get; }
    public MenuFont? HouseFont { get; }
    public List<string> Warnings { get; } = new();
    public LevelLocalization Localization { get; }

    public Texture2D? Texture(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative))
            return null;
        var normalized = relative.Replace('\\', '/').TrimStart('/');
        // R52 VIS-01: ProjectileDefinition.Image may be a genuine reanim texture path
        // (CABBAGE -> reanim/textures/reanim/Cabbagepult_cabbage.png). Route those through the
        // reanim root loader instead of prepending images/ and falling back to a green pea.
        if (normalized.StartsWith("reanim/", StringComparison.OrdinalIgnoreCase))
            return Presentation.Actors.ActorShadow.LoadTexture(_reanim?.RootPath ?? Path.Combine(AssetRoot, "reanim"), normalized);
        if (!normalized.StartsWith("images/", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("menu/", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("locale/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = "images/" + normalized;
        }

        return Menu.Texture(normalized);
    }

    /// <summary>优先本地化 overlay（locale/cn_shared/images/&lt;basename&gt;），缺失回退基准图。</summary>
    public Texture2D? TextureLocalized(string relative)
    {
        if (Localization.IsChinese && !string.IsNullOrWhiteSpace(relative))
        {
            var basename = Path.GetFileName(relative.Replace('\\', '/'));
            var localized = Path.Combine(AssetRoot, "locale", "cn_shared", "images", basename);
            if (File.Exists(localized))
            {
                var texture = Menu.TextureAbsolute(localized);
                if (texture != null)
                    return texture;
            }
        }
        return Texture(relative);
    }

    public MenuFont? Font(string name) => Menu.Font(name);

    public ReanimDefinition? Reanim(string name)
    {
        if (_reanims.TryGetValue(name, out var cached))
            return cached;
        ReanimDefinition? definition = null;
        try
        {
            definition = _reanim?.LoadDefinition(name);
        }
        catch (Exception exception)
        {
            Warnings.Add($"reanim '{name}' failed: {exception.Message}");
        }

        if (definition == null)
            Warnings.Add($"missing reanim definition: {name}");
        _reanims[name] = definition;
        return definition;
    }

    /// <summary>按 startup_slice → battle_all → battle_1_1 的顺序查找 sounds/ 下的 ogg。</summary>
    public AudioStream? Sound(string relative, bool warn = true)
    {
        if (string.IsNullOrWhiteSpace(relative))
            return null;
        var normalized = relative.Replace('\\', '/').TrimStart('/');
        if (_sounds.TryGetValue(normalized, out var cached))
            return cached;
        var relativeUnderSounds = normalized.StartsWith("sounds/", StringComparison.OrdinalIgnoreCase)
            ? normalized["sounds/".Length..]
            : normalized;
        foreach (var root in _soundRoots)
        {
            var fullPath = Path.Combine(root, "sounds", relativeUnderSounds.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
                continue;
            try
            {
                var stream = AssetCache.LoadAudioCached(fullPath);
                if (stream != null)
                {
                    _sounds[normalized] = stream;
                    return stream;
                }
            }
            catch (Exception exception)
            {
                Warnings.Add($"sound '{normalized}' failed: {exception.Message}");
            }
        }

        if (warn)
            Warnings.Add($"missing sound: {normalized}");
        _sounds[normalized] = null;
        return null;
    }

    public string PlayerHouse(string playerName)
    {
        var name = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;
        return Localization.PlayerHouse(name);
    }
}
