using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r107 optional HD texture layer. Local-only mirror of the user-provided "高清修复" replacement
/// PAK (PopCap PAK v0): 1492 mapped textures live in
/// assets_local/generated/hd_texture_pack/ and are looked up by the EXACT original
/// startup_slice relative path of the texture they replace.
///
/// Resolution priority (highest first; enforced by where the lookups happen):
///   1. 16:9-only widescreen art — WidescreenArt's three main-menu images. It builds its own
///      variant AFTER the original textures are resolved and force-overrides
///      IMAGE_REANIM_SELECTORSCREEN_BG / _BG_LEFT / _BG_RIGHT with the wide files, so HD can
///      never replace a 16:9-exclusive picture. (Other 16:9 code has no exclusive bitmaps.)
///   2. locale-specific overrides — locale/cn_shared/** (baked Chinese text art). Localized
///      files are loaded through paths that this class excludes (locale/ prefix).
///   3. HD texture mirror — this class, only when MenuSettings.HdTextures is ON and the local
///      mirror manifest exists.
///   4. original startup_slice texture.
///
/// Only textures are overridden. Font pages in the HD PAK are pixel-identical to the already
/// converted bundle pages (the underscore pages are raw black-on-white converter sources), the
/// PAK's common audio files are byte-identical to the bundle and are not part of this feature;
/// both are excluded here.
///
/// Snapshots: MenuAssets and ReanimAssetLibrary capture <see cref="Active"/> (or an explicit
/// enabled flag) when they are constructed / load a definition. Changing the setting therefore
/// never mixes old and new art inside one live level; a new screen / level picks the new mode
/// up. The main-menu MoreSettings flow additionally re-creates its StartupAssets when the page
/// closes so the HD choice applies when returning to Options.
/// </summary>
public static class HdTexturePack
{
    public const string DefaultRoot = "res://assets_local/generated/hd_texture_pack";
    public const string AssetRootEnvironmentVariable = "PVZ_HD_TEXTURE_ROOT";
    public const string FolderName = "hd_texture_pack";
    public const string ManifestFileName = "manifest.json";

    private static readonly object Gate = new();
    private static readonly string[] ExcludedPrefixes =
    {
        "locale/", "fonts/", "previews/", "reference/", "sounds/", "text/", "reanim/json/",
    };

    private static string? _root;
    private static string? _indexRoot;
    private static Dictionary<string, string>? _index;
    private static bool _missingNoted;
    private static int _hits;
    private static int _misses;
    private static int _generation = 1;

    /// <summary>True when video/hd_textures is persisted ON (default false), independent of whether the local mirror exists.</summary>
    public static bool Requested
    {
        get
        {
            MenuSettings.EnsureLoaded();
            return MenuSettings.HdTextures;
        }
    }

    /// <summary>Local mirror directory: env override, else sibling "hd_texture_pack" of the resolved startup_slice root.</summary>
    public static string RootPath
    {
        get
        {
            if (_root != null)
                return _root;
            var env = OS.GetEnvironment(AssetRootEnvironmentVariable);
            string resolved;
            if (!string.IsNullOrWhiteSpace(env))
            {
                resolved = MenuAssets.ToAbsolutePath(env);
            }
            else
            {
                var startup = MenuAssets.ResolveDefaultRoot();
                var trimmed = startup.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var parent = string.IsNullOrWhiteSpace(trimmed) ? null : Path.GetDirectoryName(trimmed);
                resolved = string.IsNullOrWhiteSpace(parent)
                    ? ProjectSettings.GlobalizePath(DefaultRoot)
                    : Path.Combine(parent, FolderName);
            }
            _root = Path.GetFullPath(resolved);
            return _root;
        }
    }

    /// <summary>The local mirror is present (manifest written by tools/prepare_hd_texture_pack.py).</summary>
    public static bool IsInstalled => File.Exists(Path.Combine(RootPath, ManifestFileName));

    /// <summary>HD is requested by the user AND the local mirror is installed.</summary>
    public static bool Active => Requested && IsInstalled;

    /// <summary>Incremented by <see cref="InvalidateCaches"/> when the setting is toggled (diagnostics).</summary>
    public static int Generation => _generation;
    public static int HitCount => _hits;
    public static int MissCount => _misses;

    /// <summary>Forget the cached root/index and counters (tests, or after rebuilding the mirror).</summary>
    public static void ResetResolutionCache()
    {
        lock (Gate)
        {
            _root = null;
            _indexRoot = null;
            _index = null;
            _missingNoted = false;
            _hits = 0;
            _misses = 0;
        }
    }

    /// <summary>Called when the MoreSettings checkbox flips; already-created scenes keep their snapshot.</summary>
    public static void InvalidateCaches()
    {
        lock (Gate)
        {
            _generation++;
            _index = null;
            _indexRoot = null;
            _hits = 0;
            _misses = 0;
        }
    }

    /// <summary>Resolve against the current setting. Returns null when off / no mirror / excluded / missing.</summary>
    public static string? Resolve(string relative)
    {
        if (!Requested || !IsInstalled)
            return null;
        return ResolveIfEnabled(true, relative);
    }

    /// <summary>Snapshot-friendly resolver used by asset containers created while HD was ON.</summary>
    public static string? ResolveIfEnabled(bool enabled, string relative)
    {
        if (!enabled)
            return null;
        var normalized = NormalizeRelative(relative);
        if (normalized.Length == 0 || IsExcluded(normalized))
            return null;
        if (!IsInstalled)
        {
            NoteMissingOnce();
            return null;
        }
        var index = EnsureIndex();
        if (index != null && index.TryGetValue(normalized, out var full))
        {
            _hits++;
            return full;
        }
        _misses++;
        return null;
    }

    /// <summary>
    /// Map an absolute path that lives inside the original asset root to its HD mirror entry.
    /// Returns null for paths outside the root and for excluded prefixes (e.g. locale/**, fonts/**).
    /// </summary>
    public static string? ResolveUnderIfEnabled(bool enabled, string assetRoot, string fullPath)
    {
        if (!enabled || string.IsNullOrWhiteSpace(assetRoot) || string.IsNullOrWhiteSpace(fullPath))
            return null;
        try
        {
            var rootFull = Path.GetFullPath(assetRoot);
            var full = Path.GetFullPath(fullPath);
            var prefix = rootFull.EndsWith(Path.DirectorySeparatorChar) ? rootFull : rootFull + Path.DirectorySeparatorChar;
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return null;
            var relative = full[prefix.Length..].Replace('\\', '/');
            return ResolveIfEnabled(true, relative);
        }
        catch
        {
            return null;
        }
    }

    public static string? ResolveUnder(string assetRoot, string fullPath) =>
        ResolveUnderIfEnabled(Active, assetRoot, fullPath);

    public static bool IsExcluded(string normalized)
    {
        foreach (var prefix in ExcludedPrefixes)
            if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public static string NormalizeRelative(string? relative)
    {
        if (string.IsNullOrWhiteSpace(relative))
            return string.Empty;
        var normalized = relative.Replace('\\', '/').TrimStart('/');
        if (normalized.Length == 0)
            return string.Empty;
        // never allow a mapping lookup to escape the mirror
        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var clean = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            if (part == ".")
                continue;
            if (part == "..")
                return string.Empty;
            clean.Add(part);
        }
        return string.Join('/', clean);
    }

    private static Dictionary<string, string>? EnsureIndex()
    {
        var root = RootPath;
        lock (Gate)
        {
            if (_index != null && string.Equals(_indexRoot, root, StringComparison.OrdinalIgnoreCase))
                return _index;
            var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                // builder manifest: files{ "<original startup_slice relative path>": { "mirror": "files/<key>.png", ... } }
                // The lookup key is the original relative path (extension included); the mirror
                // file always contains PNG bytes (HD JPG -> PNG conversions keep a separate key).
                var manifestPath = Path.Combine(root, ManifestFileName);
                if (File.Exists(manifestPath))
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    if (document.RootElement.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var property in files.EnumerateObject())
                        {
                            if (property.Value.ValueKind != JsonValueKind.Object ||
                                !property.Value.TryGetProperty("mirror", out var mirrorElement) ||
                                mirrorElement.ValueKind != JsonValueKind.String)
                                continue;
                            var rel = NormalizeRelative(property.Name);
                            var mirror = NormalizeRelative(mirrorElement.GetString());
                            if (rel.Length == 0 || mirror.Length == 0 || IsExcluded(rel))
                                continue;
                            var full = Path.Combine(root, mirror.Replace('/', Path.DirectorySeparatorChar));
                            if (File.Exists(full))
                                index[rel] = full;
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                GD.PushWarning($"HD texture manifest failed: {exception.Message}");
            }
            _index = index;
            _indexRoot = root;
            return index;
        }
    }

    private static void NoteMissingOnce()
    {
        if (_missingNoted)
            return;
        _missingNoted = true;
        GD.PushWarning($"HD textures ON but local mirror missing ({RootPath}); using original startup_slice textures");
    }

    public static string Describe()
    {
        int files;
        lock (Gate)
            files = _index?.Count ?? -1;
        return $"root={RootPath} requested={Requested} installed={IsInstalled} active={Active} " +
               $"generation={_generation} files={files} hits={_hits} misses={_misses}";
    }
}
