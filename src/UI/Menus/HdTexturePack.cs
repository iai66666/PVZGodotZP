using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Optional HD texture layer (r107, root resolution + live refresh fixed in r108). Local-only
/// mirror of the user-provided "高清修复" replacement PAK (PopCap PAK v0): 1492 mapped textures
/// live in assets_local/generated/hd_texture_pack/ and are looked up by the EXACT original
/// startup_slice relative path of the texture they replace.
///
/// Resolution priority (highest first; enforced by where the lookups happen):
///   1. 16:9-only widescreen art — WidescreenArt's three main-menu images. It builds its own
///      variant AFTER the original textures are resolved and force-overrides
///      IMAGE_REANIM_SELECTORSCREEN_BG / _BG_LEFT / _BG_RIGHT with the wide files, so HD can
///      never replace a 16:9-exclusive picture. (Other 16:9 code has no exclusive bitmaps.)
///   2. locale-specific overrides — locale/cn_shared/** (baked Chinese text art). Localized
///      files are loaded through paths that this class excludes (locale/ prefix).
///   3. HD texture mirror — this class, only when MenuSettings.HdTextures is ON and a candidate
///      mirror directory holds a valid hd_texture_pack manifest.
///   4. original startup_slice texture.
///
/// Only textures are overridden. Font pages in the HD PAK are pixel-identical to the already
/// converted bundle pages (the underscore pages are raw black-on-white converter sources), the
/// PAK's common audio files are byte-identical to the bundle and are not part of this feature;
/// both are excluded here.
///
/// r108 root lookup: the mirror is no longer assumed to sit next to MenuAssets.ResolveDefaultRoot().
/// Candidate directories (PVZ_HD_TEXTURE_ROOT override, sibling of the ACTUAL startup root incl.
/// PVZ_STARTUP_ASSET_ROOT, the generated res:// default, and locations beside the executable)
/// are probed in order and the first one carrying a real hd_texture_pack manifest wins. This
/// covers the dev tree as well as release packages that keep startup_slice in assets/ and the
/// generated local layers in assets_local/generated/ (or a copied assets/hd_texture_pack).
///
/// r108 live toggle: MenuAssets / ReanimAssetLibrary / particles / shadows / coin loads register
/// every ImageTexture created from an original startup_slice file. Toggling re-uploads the SAME
/// texture objects in place (ImageTexture.Update), so existing level actors, reanim definitions
/// and draw layers switch without reloading the level or touching simulation state. Derived
/// caches are invalidated by their owners (RuntimeSeedPacketRenderer.InvalidateCache).
/// </summary>
public static class HdTexturePack
{
    public const string DefaultRoot = "res://assets_local/generated/hd_texture_pack";
    public const string AssetRootEnvironmentVariable = "PVZ_HD_TEXTURE_ROOT";
    public const string FolderName = "hd_texture_pack";
    public const string ManifestFileName = "manifest.json";
    public const string ManifestKind = "hd_texture_pack";

    private static readonly object Gate = new();
    private static readonly string[] ExcludedPrefixes =
    {
        "locale/", "fonts/", "previews/", "reference/", "sounds/", "text/", "reanim/json/",
    };

    private sealed class HotTextureEntry
    {
        public WeakReference<ImageTexture> Texture = null!;
        public string OriginalPath = string.Empty;
        public string AssetRoot = string.Empty;
        public string LastPath = string.Empty;
        public Image.Format Format;
        public int Width;
        public int Height;
        public Action<Image>? Prepare;
    }

    private static readonly Dictionary<ulong, HotTextureEntry> HotTextures = new();

    private static bool _resolutionDone;
    private static string _root = string.Empty;
    private static bool _installed;
    private static string? _indexRoot;
    private static Dictionary<string, string>? _index;
    private static bool _missingNoted;
    private static int _hits;
    private static int _misses;
    private static int _generation = 1;

    /// <summary>True when video/hd_textures is persisted ON (default false), independent of whether a mirror exists.</summary>
    public static bool Requested
    {
        get
        {
            MenuSettings.EnsureLoaded();
            return MenuSettings.HdTextures;
        }
    }

    /// <summary>
    /// Ordered mirror-directory candidates. Optional arguments override OS/env probing for
    /// diagnostics/tests. The first candidate with a valid hd_texture_pack manifest is the
    /// effective RootPath (see EnsureRootResolved); if none is valid the first candidate is
    /// reported as RootPath and IsInstalled is false.
    /// </summary>
    public static IReadOnlyList<string> CandidateRoots(string? startupRoot = null, string? executableDirectory = null)
    {
        var candidates = new List<string>();
        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;
            try
            {
                var full = Path.GetFullPath(MenuAssets.ToAbsolutePath(path));
                if (!candidates.Contains(full, StringComparer.OrdinalIgnoreCase))
                    candidates.Add(full);
            }
            catch
            {
                // An invalid env value must never prevent other candidates from being probed.
            }
        }
        string? Sibling(string? startup)
        {
            if (string.IsNullOrWhiteSpace(startup))
                return null;
            var trimmed = startup!.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (trimmed.Length == 0)
                return null;
            var parent = Path.GetDirectoryName(trimmed);
            return string.IsNullOrWhiteSpace(parent) ? null : Path.Combine(parent, FolderName);
        }

        // 1. Explicit HD override (highest priority, but it must still hold a valid manifest).
        Add(OS.GetEnvironment(AssetRootEnvironmentVariable));

        // 2. Sibling of the startup root actually used by the game (env PVZ_STARTUP_ASSET_ROOT wins
        //    inside MenuAssets.ResolveRoot; in a dev tree that resolves to the generated bundle).
        var actualStartup = startupRoot;
        if (actualStartup == null)
        {
            try { actualStartup = MenuAssets.ResolveRoot(null); } catch { actualStartup = null; }
        }
        Add(Sibling(actualStartup));
        Add(string.IsNullOrWhiteSpace(actualStartup) ? null : Path.Combine(actualStartup, FolderName));

        // 3. Default/source layout: res://assets_local/generated/hd_texture_pack. In an exported
        //    build res:// is the executable directory, which is exactly where r107 packages
        //    kept their generated layer while startup_slice was loaded from assets/startup_slice.
        if (startupRoot == null)
        {
            string? defaultStartup = null;
            try { defaultStartup = MenuAssets.ResolveDefaultRoot(); } catch { defaultStartup = null; }
            Add(Sibling(defaultStartup));
        }
        Add(DefaultRoot);

        // 4. Beside the executable: assets/hd_texture_pack (new package layout), <exe>/hd_texture_pack
        //    (portable copy) and <exe>/assets_local/generated/hd_texture_pack (legacy r107 layout).
        var exeDir = executableDirectory ?? Path.GetDirectoryName(OS.GetExecutablePath());
        if (!string.IsNullOrWhiteSpace(exeDir))
        {
            Add(Path.Combine(exeDir, "assets", FolderName));
            Add(Path.Combine(exeDir, FolderName));
            Add(Path.Combine(exeDir, "assets_local", "generated", FolderName));
        }
        return candidates;
    }

    /// <summary>Parse a candidate manifest and accept only a real hd_texture_pack mapping.</summary>
    public static bool IsValidManifestRoot(string? root, out int mappedFiles)
    {
        mappedFiles = 0;
        if (string.IsNullOrWhiteSpace(root))
            return false;
        try
        {
            var manifestPath = Path.Combine(root, ManifestFileName);
            var info = new FileInfo(manifestPath);
            if (!info.Exists || info.Length <= 0)
                return false;
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var element = document.RootElement;
            if (element.ValueKind != JsonValueKind.Object)
                return false;
            if (!element.TryGetProperty("kind", out var kind) || kind.ValueKind != JsonValueKind.String ||
                !string.Equals(kind.GetString(), ManifestKind, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!element.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Object)
                return false;
            var mirrors = 0;
            foreach (var property in files.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object)
                    continue;
                if (!property.Value.TryGetProperty("mirror", out var mirror) || mirror.ValueKind != JsonValueKind.String)
                    continue;
                if (string.IsNullOrWhiteSpace(mirror.GetString()))
                    continue;
                mirrors++;
            }
            mappedFiles = mirrors;
            return mirrors > 0 && Directory.Exists(Path.Combine(root, "files"));
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureRootResolved()
    {
        if (_resolutionDone)
            return;
        lock (Gate)
        {
            if (_resolutionDone)
                return;
            var candidates = CandidateRoots();
            string? chosen = null;
            foreach (var candidate in candidates)
            {
                if (IsValidManifestRoot(candidate, out _))
                {
                    chosen = candidate;
                    break;
                }
            }
            _installed = chosen != null;
            _root = chosen ?? (candidates.Count > 0
                ? candidates[0]
                : Path.GetFullPath(ProjectSettings.GlobalizePath(DefaultRoot)));
            _resolutionDone = true;
            if (_installed)
                GD.Print($"HD texture mirror root={_root} (validated manifest)");
            else
                GD.Print($"HD texture mirror not installed: probed {candidates.Count} candidate roots, first={_root}");
        }
    }

    /// <summary>Effective local mirror directory (first candidate with a valid manifest; else the primary candidate for diagnostics).</summary>
    public static string RootPath
    {
        get
        {
            EnsureRootResolved();
            return _root;
        }
    }

    /// <summary>The chosen candidate holds a valid hd_texture_pack manifest (kind/files/mirrors + files/).</summary>
    public static bool IsInstalled
    {
        get
        {
            EnsureRootResolved();
            return _installed;
        }
    }

    /// <summary>HD is requested by the user AND a valid local mirror is installed.</summary>
    public static bool Active => Requested && IsInstalled;

    /// <summary>Incremented by <see cref="InvalidateCaches"/> when the setting is toggled (diagnostics).</summary>
    public static int Generation => _generation;
    public static int HitCount => _hits;
    public static int MissCount => _misses;
    public static int TrackedTextureCount
    {
        get
        {
            lock (Gate)
            {
                PruneHotTextures();
                return HotTextures.Count;
            }
        }
    }

    /// <summary>Forget cached root/index/counters (tests, or after changing the mirror on disk).</summary>
    public static void ResetResolutionCache()
    {
        lock (Gate)
        {
            _resolutionDone = false;
            _root = string.Empty;
            _installed = false;
            _indexRoot = null;
            _index = null;
            _missingNoted = false;
            _hits = 0;
            _misses = 0;
        }
    }

    /// <summary>Called when the MoreSettings checkbox flips: re-resolve the mirror root and drop the key index.</summary>
    public static void InvalidateCaches()
    {
        lock (Gate)
        {
            _generation++;
            _resolutionDone = false;
            _root = string.Empty;
            _installed = false;
            _index = null;
            _indexRoot = null;
            _missingNoted = false;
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

    /// <summary>Resolver used by asset containers created while HD was ON (kept for compatibility/tests).</summary>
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

    // ------------------------------------------------------------------ r108 in-place live refresh

    /// <summary>
    /// Remember an ImageTexture created from an original startup_slice file. Only weak references
    /// are kept; paths outside the asset root and excluded prefixes (locale/fonts/...) are ignored.
    /// <paramref name="prepare"/> is the extra pixel pipeline used at first load (reanim alpha-edge
    /// sanding) and is re-applied to the replacement image before ImageTexture.Update.
    /// </summary>
    public static void RegisterHotSwap(Texture2D? texture, Image? loadedImage, string? originalPath, string? assetRoot,
        Action<Image>? prepare = null)
    {
        if (texture is not ImageTexture imageTexture || loadedImage == null || loadedImage.IsEmpty())
            return;
        if (string.IsNullOrWhiteSpace(originalPath) || string.IsNullOrWhiteSpace(assetRoot))
            return;
        try
        {
            var fullOriginal = Path.GetFullPath(originalPath!);
            var fullRoot = Path.GetFullPath(assetRoot!);
            var prefix = fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!fullOriginal.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return;
            var relative = fullOriginal[prefix.Length..].Replace('\\', '/');
            if (IsExcluded(relative) || !File.Exists(fullOriginal))
                return;
            if (loadedImage.IsCompressed())
                return;
            var currentTarget = ResolveUnderIfEnabled(Requested && IsInstalled, fullRoot, fullOriginal) ?? fullOriginal;
            lock (Gate)
            {
                HotTextures[texture.GetInstanceId()] = new HotTextureEntry
                {
                    Texture = new WeakReference<ImageTexture>(imageTexture),
                    OriginalPath = fullOriginal,
                    AssetRoot = fullRoot,
                    LastPath = currentTarget,
                    Format = loadedImage.GetFormat(),
                    Width = loadedImage.GetWidth(),
                    Height = loadedImage.GetHeight(),
                    Prepare = prepare,
                };
            }
        }
        catch
        {
            // Hot swap is best-effort diagnostics; never let tracking break a normal texture load.
        }
    }

    /// <summary>
    /// Re-upload every live tracked texture from its HD mirror/original source for the current
    /// setting. Same Texture2D instances are updated in place, so reanim definitions and actor
    /// nodes keep their state; callers clear derived caches (seed packet frames etc.) themselves.
    /// </summary>
    public static string RefreshRegisteredTextures()
    {
        var stopwatch = Stopwatch.StartNew();
        int total = 0, updated = 0, unchanged = 0, failed = 0, removed = 0;
        lock (Gate)
        {
            List<ulong>? dead = null;
            foreach (var pair in HotTextures.ToArray())
            {
                total++;
                var entry = pair.Value;
                if (!entry.Texture.TryGetTarget(out var texture) || !GodotObject.IsInstanceValid(texture))
                {
                    (dead ??= new List<ulong>()).Add(pair.Key);
                    continue;
                }
                string target;
                try
                {
                    target = ResolveUnderIfEnabled(Requested && IsInstalled, entry.AssetRoot, entry.OriginalPath) ?? entry.OriginalPath;
                }
                catch
                {
                    target = entry.OriginalPath;
                }
                if (string.Equals(target, entry.LastPath, StringComparison.OrdinalIgnoreCase))
                {
                    unchanged++;
                    continue;
                }
                try
                {
                    var image = Image.LoadFromFile(target);
                    if (image == null || image.IsEmpty())
                    {
                        failed++;
                        continue;
                    }
                    entry.Prepare?.Invoke(image);
                    if (image.GetWidth() != entry.Width || image.GetHeight() != entry.Height)
                    {
                        failed++;
                        GD.PushWarning($"HD hot swap size mismatch for {entry.OriginalPath}: {image.GetWidth()}x{image.GetHeight()} vs {entry.Width}x{entry.Height}");
                        continue;
                    }
                    if (image.GetFormat() != entry.Format)
                        image.Convert(entry.Format);
                    texture.Update(image);
                    entry.LastPath = target;
                    updated++;
                }
                catch (Exception exception)
                {
                    failed++;
                    GD.PushWarning($"HD hot swap failed for {entry.OriginalPath}: {exception.Message}");
                }
            }
            if (dead != null)
            {
                foreach (var id in dead)
                    HotTextures.Remove(id);
                removed = dead.Count;
            }
        }
        QueueRedrawAllCanvasItems();
        stopwatch.Stop();
        var summary = $"total={total} updated={updated} unchanged={unchanged} failed={failed} removed={removed} ms={stopwatch.ElapsedMilliseconds}";
        GD.Print($"HD TEXTURE REFRESH hotSwap {summary}");
        return summary;
    }

    private static void PruneHotTextures()
    {
        List<ulong>? dead = null;
        foreach (var pair in HotTextures)
        {
            if (!pair.Value.Texture.TryGetTarget(out var texture) || !GodotObject.IsInstanceValid(texture))
                (dead ??= new List<ulong>()).Add(pair.Key);
        }
        if (dead != null)
            foreach (var id in dead)
                HotTextures.Remove(id);
    }

    private static void QueueRedrawAllCanvasItems()
    {
        try
        {
            if (Engine.GetMainLoop() is not SceneTree tree || tree.Root == null)
                return;
            var stack = new Stack<Node>();
            stack.Push(tree.Root);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                if (!GodotObject.IsInstanceValid(node))
                    continue;
                if (node is CanvasItem canvasItem)
                    canvasItem.QueueRedraw();
                foreach (var child in node.GetChildren())
                    stack.Push(child);
            }
        }
        catch
        {
            // Redraw is an optimization only; the next _Process redraw already picks up the new texels.
        }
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
        int tracked;
        lock (Gate)
        {
            files = _index?.Count ?? -1;
            tracked = HotTextures.Count;
        }
        return $"root={RootPath} requested={Requested} installed={IsInstalled} active={Active} " +
               $"generation={_generation} files={files} hits={_hits} misses={_misses} tracked={tracked}";
    }
}
