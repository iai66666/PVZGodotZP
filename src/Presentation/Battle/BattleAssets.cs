using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Locates the local (git-ignored) 1-1 presentation assets and loads textures/fonts
/// directly from disk. No exported/imported resources are required, so the assets can
/// live outside the repository and the same code can point at any extracted EN tree.
///
/// Root layout:
///   &lt;root&gt;/images/*.png|jpg
///   &lt;root&gt;/fonts/*.fnt + *_page.png
///   &lt;root&gt;/reanim/{manifest.json,json/*.json,textures/reanim/*.png}
/// </summary>
public sealed class BattleAssets
{
    public const string DefaultRoot = "res://assets_local/generated/battle_1_1";
    public const string DefaultAllRoot = "res://assets_local/generated/battle_all";
    public const string AssetRootEnvironmentVariable = "PVZ_BATTLE_ASSET_ROOT";
    public const string AllRootEnvironmentVariable = "PVZ_BATTLE_ALL_ROOT";

    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BitmapFont?> _fonts = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _warned = new(StringComparer.OrdinalIgnoreCase);

    public BattleAssets(string? explicitRoot = null)
    {
        RootPath = ResolveRoot(explicitRoot);
        FallbackRootPath = ResolveFallbackRoot(RootPath);
        if (!Directory.Exists(RootPath))
        {
            Warnings.Add($"asset root does not exist: {RootPath}");
            return;
        }

        var classicRoot = Directory.Exists(ToAbsolutePath(DefaultRoot)) ? ToAbsolutePath(DefaultRoot) : RootPath;
        var reanimRoot = Path.Combine(classicRoot, "reanim");
        if (Directory.Exists(reanimRoot))
        {
            try
            {
                Reanim = new ReanimAssetLibrary(reanimRoot);
            }
            catch (Exception ex)
            {
                Warnings.Add($"reanim library failed: {ex.Message}");
            }
        }
        else
        {
            Warnings.Add($"reanim root missing: {reanimRoot}");
        }

        var bundleRoot = ResolveBundleRoot(RootPath);
        Manifest = BattleAssetManifest.TryLoad(bundleRoot);
        if (Manifest != null)
        {
            try
            {
                BundleReanim = new ReanimAssetLibrary(bundleRoot);
            }
            catch (Exception ex)
            {
                Warnings.Add($"battle_all reanim library failed: {ex.Message}");
            }
        }
    }

    public string RootPath { get; }
    public string? FallbackRootPath { get; }
    public ReanimAssetLibrary? Reanim { get; }
    public BattleAssetManifest? Manifest { get; }
    public ReanimAssetLibrary? BundleReanim { get; }
    public List<string> Warnings { get; } = new();
    public int CachedTextureCount => _textures.Count;

    /// <summary>Loads a texture under the root. Missing files are reported once and return null.</summary>
    public Texture2D? Texture(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return null;
        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        if (_textures.TryGetValue(normalized, out var cached))
            return cached;
        var relative = normalized.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(RootPath, relative);
        Texture2D? texture = null;
        if (File.Exists(fullPath))
            texture = TextureAbsolute(fullPath);
        else if (FallbackRootPath != null)
        {
            var fallbackPath = Path.Combine(FallbackRootPath, relative);
            if (File.Exists(fallbackPath))
                texture = TextureAbsolute(fallbackPath);
        }
        if (texture == null)
            WarnOnce($"missing file: {fullPath}");
        _textures[normalized] = texture;
        return texture;
    }

    public Texture2D? Image(string fileName) => Texture("images/" + fileName);

    public Texture2D? TextureAbsolute(string fullPath)
    {
        if (!File.Exists(fullPath))
        {
            WarnOnce($"missing file: {fullPath}");
            return null;
        }
        try
        {
            var image = Godot.Image.LoadFromFile(fullPath);
            if (image == null || image.IsEmpty())
            {
                WarnOnce($"empty image: {fullPath}");
                return null;
            }
            return ImageTexture.CreateFromImage(image);
        }
        catch (Exception ex)
        {
            WarnOnce($"image load failed: {fullPath}: {ex.Message}");
            return null;
        }
    }

    public BitmapFont? Font(string name)
    {
        if (_fonts.TryGetValue(name, out var cached))
            return cached;
        var fntPath = Path.Combine(RootPath, "fonts", name + ".fnt");
        BitmapFont? font = null;
        if (!File.Exists(fntPath))
        {
            if (FallbackRootPath == null || !File.Exists(Path.Combine(FallbackRootPath, "fonts", name + ".fnt")))
                WarnOnce($"missing font: {fntPath}");
            else
                fntPath = Path.Combine(FallbackRootPath, "fonts", name + ".fnt");
        }
        if (File.Exists(fntPath))
        {
            try
            {
                font = BitmapFont.Load(fntPath, this);
            }
            catch (Exception ex)
            {
                WarnOnce($"font load failed: {fntPath}: {ex.Message}");
            }
        }
        _fonts[name] = font;
        return font;
    }

    private void WarnOnce(string message)
    {
        if (_warned.Add(message))
            Warnings.Add(message);
    }

    public static string ResolveRoot(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
            return ToAbsolutePath(explicitRoot);
        var environmentRoot = System.Environment.GetEnvironmentVariable(AllRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(environmentRoot))
            return ToAbsolutePath(environmentRoot);
        environmentRoot = OS.GetEnvironment(AssetRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(environmentRoot))
            return ToAbsolutePath(environmentRoot);
        var allRoot = ToAbsolutePath(DefaultAllRoot);
        if (Directory.Exists(allRoot))
            return allRoot;
        return ToAbsolutePath(DefaultRoot);
    }

    private static string? ResolveFallbackRoot(string primaryRoot)
    {
        var classic = ToAbsolutePath(DefaultRoot);
        var all = ToAbsolutePath(DefaultAllRoot);
        if (!PathEquals(primaryRoot, classic) && Directory.Exists(classic))
            return classic;
        if (!PathEquals(primaryRoot, all) && Directory.Exists(all))
            return all;
        return null;
    }

    private static string ResolveBundleRoot(string primaryRoot)
    {
        var environmentRoot = System.Environment.GetEnvironmentVariable(AllRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(environmentRoot))
            return ToAbsolutePath(environmentRoot);
        if (string.Equals(Path.GetFileName(primaryRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                "battle_all", StringComparison.OrdinalIgnoreCase))
            return primaryRoot;
        var parent = Path.GetDirectoryName(primaryRoot);
        return Path.Combine(parent ?? primaryRoot, "battle_all");
    }

    private static bool PathEquals(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);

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
