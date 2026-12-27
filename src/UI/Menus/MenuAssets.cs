using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Presentation;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Locates and loads menu assets from the unified startup_slice root.
/// The bundle is produced by tools/prepare_menu_assets.py from the user's own
/// extracted Plants vs. Zombies assets; it is never committed to the repository.
///
/// Missing files are logged once and return null so every screen can fall back to
/// procedural drawing instead of failing to start.
/// </summary>
public sealed class MenuAssets
{
    public const string DefaultRoot = "res://assets_local/generated/startup_slice";
    public const string AssetRootEnvironmentVariable = "PVZ_STARTUP_ASSET_ROOT";
    public const string ExecutableAssetRelativePath = "assets/startup_slice";

    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MenuFont?> _fonts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _warned = new(StringComparer.OrdinalIgnoreCase);
    // r108: the HD mode is LIVE for this instance. Already loaded ImageTextures are re-uploaded
    // in place by HdTexturePack.RefreshRegisteredTextures() when the checkbox flips, and any
    // later Texture()/TextureAbsolute() lookup resolves against the same current setting.
    // See HdTexturePack for the priority list and the in-place refresh mechanism.

    public MenuAssets(string? explicitRoot = null)
    {
        RootPath = ResolveRoot(explicitRoot);
        AudioDirector.Instance?.RegisterAssetRoot(RootPath);
        if (!Directory.Exists(RootPath))
        {
            Warn($"asset root does not exist: {RootPath}");
            return;
        }
        var entries = Directory.GetFiles(RootPath, "*", SearchOption.TopDirectoryOnly).Length;
        GD.Print($"MENU assetRoot={RootPath} files={entries}");
    }

    public string RootPath { get; }
    public List<string> Warnings { get; } = new();
    public int LoadedTextureCount => _textures.Count;
    /// <summary>r107/r108: whether this asset layer currently resolves HD mirror files (live setting).</summary>
    public bool HdTexturesEnabled => HdTexturePack.Active;

    /// <summary>Loads a PNG/JPG straight from disk (no Godot import step required).</summary>
    public Texture2D? Texture(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return null;
        var normalized = fileName.Replace('\\', '/').TrimStart('/');
        if (_textures.TryGetValue(normalized, out var cached))
            return cached;
        // r107: TextureAbsolute applies the HD mirror for paths inside RootPath (except the
        // locale/fonts/... exclusions in HdTexturePack), e.g. images/background1.jpg ->
        // <hd_texture_pack>/files/images/background1.jpg.png (manifest files{key}.mirror).
        // Wide-16:9 art never passes through here (WidescreenArt owns its three files and
        // overrides the selector symbols afterwards).
        var texture = TextureAbsolute(Path.Combine(RootPath, normalized.Replace('/', Path.DirectorySeparatorChar)));
        _textures[normalized] = texture;
        return texture;
    }

    public Texture2D? TextureAbsolute(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
            return null;
        // r107: exact-original-relative-path lookup in the local HD mirror. Paths outside
        // RootPath and excluded prefixes (locale/**, fonts/**, previews/**, ...) never map.
        var hdPath = HdTexturePack.ResolveUnderIfEnabled(HdTexturesEnabled, RootPath, fullPath);
        var loadPath = hdPath ?? fullPath;
        // R167: title preloading populates this process-wide cache; later menus/levels reuse
        // the exact same Texture2D instead of decoding the PNG/JPG again on the main thread.
        if (AssetCache.TryGetTexture(loadPath, out var sharedTexture))
            return sharedTexture;
        if (!File.Exists(loadPath))
        {
            Warn($"missing texture: {loadPath}");
            return null;
        }
        try
        {
            var image = Godot.Image.LoadFromFile(loadPath);
            if (image == null || image.IsEmpty())
            {
                Warn($"empty image: {loadPath}");
                return null;
            }
            var texture = ImageTexture.CreateFromImage(image);
            AssetCache.StoreTexture(loadPath, texture);
            // r108: let a later HD toggle re-upload THIS texture object in place (same pixels as
            // opening the screen after the toggle). Excluded prefixes / outside-root paths are ignored.
            HdTexturePack.RegisterHotSwap(texture, image, fullPath, RootPath);
            return texture;
        }
        catch (Exception exception)
        {
            Warn($"image load failed: {loadPath}: {exception.Message}");
            return null;
        }
    }

    /// <summary>Loads a BMFont (.fnt + page PNG) shipped next to the menu assets.</summary>
    public MenuFont? Font(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        if (_fonts.TryGetValue(name, out var cached))
            return cached;
        var fntPath = Path.Combine(RootPath, "fonts", name + ".fnt");
        MenuFont? font = null;
        if (!File.Exists(fntPath))
        {
            Warn($"missing font: {fntPath}");
        }
        else
        {
            try
            {
                font = MenuFont.Load(fntPath, this);
            }
            catch (Exception exception)
            {
                Warn($"font load failed: {fntPath}: {exception.Message}");
            }
        }
        _fonts[name] = font;
        return font;
    }

    public AudioStream? Sound(string fileName)
    {
        var path = Path.Combine(RootPath, fileName.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            Warn($"missing sound: {path}");
            return null;
        }
        try
        {
            return AssetCache.LoadAudioCached(path);
        }
        catch (Exception exception)
        {
            Warn($"sound load failed: {path}: {exception.Message}");
            return null;
        }
    }

    private void Warn(string message)
    {
        if (!_warned.Add(message))
            return;
        Warnings.Add(message);
        GD.PushWarning("[menu] " + message);
    }

    public static string ResolveRoot(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
            return ToAbsolutePath(explicitRoot);
        var environmentRoot = OS.GetEnvironment(AssetRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(environmentRoot))
            return ToAbsolutePath(environmentRoot);
        return ResolveDefaultRoot();
    }

    /// <summary>
    /// Default bundle lookup: an exported package keeps its assets beside the executable,
    /// while editor/source runs use the generated assets_local bundle. An explicit root or
    /// PVZ_STARTUP_ASSET_ROOT still takes precedence in <see cref="ResolveRoot"/>.
    /// </summary>
    public static string ResolveDefaultRoot()
    {
        if (AndroidAssetBootstrap.IsAndroid)
            return AndroidAssetBootstrap.EnsureExtracted();
        var sourceRoot = ToAbsolutePath(DefaultRoot);
        if (OS.HasFeature("editor"))
            return sourceRoot;
        var executableRoot = GetExecutableBundleRoot();
        return Directory.Exists(executableRoot) || !Directory.Exists(sourceRoot)
            ? executableRoot
            : sourceRoot;
    }

    public static string GetExecutableBundleRoot()
    {
        var executableDirectory = Path.GetDirectoryName(OS.GetExecutablePath());
        if (string.IsNullOrWhiteSpace(executableDirectory))
            return ToAbsolutePath(DefaultRoot);
        return Path.GetFullPath(Path.Combine(executableDirectory,
            ExecutableAssetRelativePath.Replace('/', Path.DirectorySeparatorChar)));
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
