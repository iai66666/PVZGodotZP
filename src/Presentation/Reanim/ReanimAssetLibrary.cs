using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// Resolves reanim JSON + PNG files under a configurable asset root and loads
/// textures directly from disk (no .import step required, and never committed).
/// Root layout is the EN pak layout: &lt;root&gt;/reanim/*.png plus JSONs at
/// &lt;root&gt;/*.json (alternate subdirectories are searched too).
/// </summary>
public sealed class ReanimAssetLibrary
{
    private sealed class SharedIndex
    {
        public Dictionary<string, string> FileIndex { get; init; } = null!;
        public Dictionary<string, string> BasenameIndex { get; init; } = null!;
        public Dictionary<string, string> ManifestDefinitionPaths { get; init; } = null!;
        public Dictionary<string, int> CelColumns { get; init; } = null!;
        public string? ImagePathTemplate { get; init; }
        public string? ManifestAssetRoot { get; init; }
        public List<string> Warnings { get; init; } = null!;
    }

    /// <summary>CPU-side reanim texture ready to be uploaded by the main thread.</summary>
    public sealed class PreparedReanimTexture
    {
        public Image Image { get; init; } = null!;
        public string OriginalPath { get; init; } = "";
        public string LoadPath { get; init; } = "";
    }

    // R167: indexing ~2650 files and parsing the reanim manifest/cel metadata is pure static
    // bundle information. Share it between the preloader, menus and LevelScene instances.
    private static readonly Dictionary<string, SharedIndex> SharedIndexes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, ReanimDefinition> TemplateCache = new(StringComparer.OrdinalIgnoreCase);
    private static long _templateHits;
    private static long _templateMisses;
    private readonly Dictionary<string, string> _fileIndex;
    private readonly Dictionary<string, string> _basenameIndex;
    private readonly Dictionary<string, Texture2D> _texturesByPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReanimDefinition> _definitions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _manifestDefinitionPaths;
    private readonly Dictionary<string, int> _celColumns;
    private readonly List<string> _warnings = new();
    private string? _imagePathTemplate;
    private string? _manifestAssetRoot;
    // r108: the HD setting is live. Existing ImageTextures are re-uploaded in place by
    // HdTexturePack.RefreshRegisteredTextures (TryAttachImage registers them below); new
    // ResolveImagePath lookups use the current setting immediately.
    private readonly string _assetRootPath;

    public ReanimAssetLibrary(string rootPath)
    {
        RootPath = ReanimAssetLocator.ToAbsolutePath(rootPath);
        _assetRootPath = Path.GetFullPath(Path.Combine(RootPath, ".."));
        if (!Directory.Exists(RootPath))
            throw new DirectoryNotFoundException($"asset root does not exist: {RootPath}");
        lock (SharedIndexes)
        {
            if (SharedIndexes.TryGetValue(RootPath, out var shared))
            {
                _fileIndex = shared.FileIndex;
                _basenameIndex = shared.BasenameIndex;
                _manifestDefinitionPaths = shared.ManifestDefinitionPaths;
                _celColumns = shared.CelColumns;
                _imagePathTemplate = shared.ImagePathTemplate;
                _manifestAssetRoot = shared.ManifestAssetRoot;
                _warnings.AddRange(shared.Warnings);
            }
            else
            {
                _fileIndex = new(StringComparer.OrdinalIgnoreCase);
                _basenameIndex = new(StringComparer.OrdinalIgnoreCase);
                _manifestDefinitionPaths = new(StringComparer.OrdinalIgnoreCase);
                _celColumns = new(StringComparer.OrdinalIgnoreCase);
                BuildFileIndex();
                LoadBundleManifest();
                LoadCelColumns();
                SharedIndexes[RootPath] = new SharedIndex
                {
                    FileIndex = _fileIndex,
                    BasenameIndex = _basenameIndex,
                    ManifestDefinitionPaths = _manifestDefinitionPaths,
                    CelColumns = _celColumns,
                    ImagePathTemplate = _imagePathTemplate,
                    ManifestAssetRoot = _manifestAssetRoot,
                    Warnings = new List<string>(_warnings),
                };
            }
        }
    }

    public string RootPath { get; }
    /// <summary>Original startup_slice root (the parent of RootPath; HD paths are relative to this).</summary>
    public string AssetRootPath => _assetRootPath;
    /// <summary>r107/r108: whether this library currently resolves HD mirror textures (live setting).</summary>
    public bool HdTexturesEnabled => HdTexturePack.Active;
    public IReadOnlyList<string> Warnings => _warnings;
    public int CachedTextureCount => _texturesByPath.Count;
    public static int CachedTemplateCount { get { lock (TemplateCache) return TemplateCache.Count; } }
    public static long TemplateCacheHits { get { lock (TemplateCache) return _templateHits; } }
    public static long TemplateCacheMisses { get { lock (TemplateCache) return _templateMisses; } }

    public ReanimDefinition LoadDefinition(string name, bool logLoaded = true)
    {
        if (_definitions.TryGetValue(name, out var cached))
            return cached;
        var template = PrepareDefinitionTemplate(name);
        return AttachPreparedDefinition(name, template, logLoaded);
    }

    /// <summary>
    /// v1.0.3: thread-safe first half of LoadDefinition. Parses/expands JSON into the immutable
    /// process-wide template cache but never touches this library's attached views or textures.
    /// StartupPreloader runs this on background workers. TemplateCache is keyed by definition
    /// path, so alias names (Repeater -> PeaShooter.json) share one expensive parse.
    /// </summary>
    public ReanimDefinition PrepareDefinitionTemplate(string name, List<string>? warnings = null)
    {
        var path = FindDefinitionFile(name)
                   ?? throw new FileNotFoundException(
                       $"reanim definition '{name}.json' not found under {RootPath}");
        ReanimDefinition canonical;
        lock (TemplateCache)
        {
            if (TemplateCache.TryGetValue(path, out var found))
            {
                _templateHits++;
                return TemplateForName(found, name);
            }
        }
        // Never hold the cache lock over JSON deserialization/expansion: the definition
        // workers and any main-thread lookup can then parse different files concurrently.
        var parsed = ReanimDefinitionLoader.LoadFile(path, Path.GetFileNameWithoutExtension(path), warnings);
        lock (TemplateCache)
        {
            if (TemplateCache.TryGetValue(path, out var winner))
            {
                _templateHits++;
                canonical = winner;
            }
            else
            {
                _templateMisses++;
                TemplateCache[path] = parsed;
                canonical = parsed;
            }
        }
        return TemplateForName(canonical, name);
    }

    private static ReanimDefinition TemplateForName(ReanimDefinition template, string requestedName)
    {
        if (string.Equals(template.Name, requestedName, StringComparison.Ordinal))
            return template;
        // Alias view only: the resolved tracks/animations are immutable and shared.
        return new ReanimDefinition(requestedName, template.SourcePath, template.Fps,
            template.TimelineFrames, template.Tracks, template.Animations, template.ImageFiles);
    }

    /// <summary>Main-thread second half: attach already-cached textures to a lightweight view.</summary>
    public ReanimDefinition AttachPreparedDefinition(string name, ReanimDefinition template, bool logLoaded = false)
    {
        if (_definitions.TryGetValue(name, out var cached))
            return cached;
        // R164: R163 BossReanimRepair was retired. The original sparse Zombie_boss timeline
        // intentionally shows only legs/lowerbody upright and reveals the head/torso in the
        // authored head-enter/idle/attack clips; compositing frame382 into upright clips was a
        // non-original presentation deviation. Keep the original frames and fix the real alpha
        // data in ApplySourceAlphaFix instead.
        var definition = new ReanimDefinition(template.Name, template.SourcePath, template.Fps,
            template.TimelineFrames, template.Tracks, template.Animations, template.ImageFiles);
        AttachImages(definition);
        _definitions[name] = definition;
        if (logLoaded)
            GD.Print($"REANIM loaded {definition} from {template.SourcePath}");
        return definition;
    }

    /// <summary>
    /// R167: preloads one reanim PNG/JPG through the exact same alpha-companion + sanding
    /// pipeline used by TryAttachImage, storing the finished Texture2D in the process-wide
    /// reanim cache. TitleScreen calls this once per file as an individually budgeted task so
    /// a boss-sized definition no longer attaches dozens of images in one main-thread frame.
    /// </summary>
    public bool PreloadTextureFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;
        path = Path.GetFullPath(path);
        if (AssetCache.TryGetReanimTexture(path, out _))
            return true;
        var prepared = PrepareTexturePayload(path, path);
        return prepared != null && CommitTexturePayload(prepared);
    }

    /// <summary>Directory/enumeration-time HD target for a reanim texture (main thread only).</summary>
    public string ResolveTextureLoadPath(string originalPath)
    {
        var full = Path.GetFullPath(originalPath);
        return HdTexturePack.ResolveUnderIfEnabled(HdTexturesEnabled, _assetRootPath, full) ?? full;
    }

    /// <summary>
    /// v1.0.3 worker half: decode + source-alpha repair + edge sanding without creating any
    /// RenderingServer resource. Runs on distinct Image instances off the main thread. The
    /// caller supplies the load path resolved at plan time so HD routing stays on the main thread.
    /// </summary>
    public PreparedReanimTexture? PrepareTexturePayload(string originalPath, string loadPath)
    {
        originalPath = Path.GetFullPath(originalPath);
        loadPath = Path.GetFullPath(loadPath);
        if (!File.Exists(loadPath))
            return null;
        var image = Image.LoadFromFile(loadPath);
        if (image == null || image.IsEmpty())
            return null;
        var name = Path.GetFileName(originalPath);
        var symbol = name.Equals("Zombie_boss_innerjaw.png", StringComparison.OrdinalIgnoreCase)
            ? "IMAGE_REANIM_ZOMBIE_BOSS_INNERJAW"
            : Path.GetFileNameWithoutExtension(originalPath);
        ApplySourceAlphaFix(image, loadPath, symbol);
        SandAlphaEdges(image);
        return new PreparedReanimTexture { Image = image, OriginalPath = originalPath, LoadPath = loadPath };
    }

    /// <summary>Main-thread half: upload once, register the live HD swap, then publish to AssetCache.</summary>
    public bool CommitTexturePayload(PreparedReanimTexture prepared)
    {
        if (AssetCache.TryGetReanimTexture(prepared.LoadPath, out _))
            return true;
        var texture = ImageTexture.CreateFromImage(prepared.Image);
        HdTexturePack.RegisterHotSwap(texture, prepared.Image, prepared.OriginalPath, _assetRootPath, SandAlphaEdges);
        AssetCache.StoreReanimTexture(prepared.LoadPath, texture);
        return true;
    }

    public string? FindDefinitionFile(string name)
    {
        // AssetForge bundles publish name -> json path in manifest.json (PeaShooter
        // is PeaShooterSingle.json in the real game; no PeaShooter.json exists).
        if (_manifestDefinitionPaths.TryGetValue(name, out var manifestPath))
            return manifestPath;

        var candidates = new[]
        {
            $"{name}.json",
            $"reanim/{name}.json",
            $"json/{name}.json",
            $"definitions/{name}.json",
        };
        foreach (var candidate in candidates)
        {
            var normalized = candidate.Replace('\\', '/');
            if (_fileIndex.TryGetValue(normalized, out var known))
                return known;
        }

        var basename = (name + ".json").ToLowerInvariant();
        if (_basenameIndex.TryGetValue(basename, out var byBase))
            return byBase;

        foreach (var (rel, path) in _fileIndex)
        {
            if (!rel.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(Path.GetFileNameWithoutExtension(rel), name, StringComparison.OrdinalIgnoreCase))
                return path;
        }

        if (string.Equals(name, "PeaShooter", StringComparison.OrdinalIgnoreCase))
        {
            var single = FindDefinitionFile("PeaShooterSingle");
            if (single != null)
            {
                GD.Print("REANIM alias: PeaShooter -> PeaShooterSingle (PeaShooter.reanim is the Repeater)");
                return single;
            }
        }
        return null;
    }

    /// <summary>
    /// Resolve the PNG for a reanim image symbol or symbol path. r107: when HD textures are
    /// enabled, the HD mirror file for the resolved original path wins (e.g. the bundle's
    /// reanim/textures/reanim/HypnoShroom_head.png ->
    /// hd_texture_pack/files/reanim/textures/reanim/HypnoShroom_head.png.png via manifest).
    /// Callers that load the returned path directly (coin glow, limb particles) therefore get
    /// the HD file too.
    /// </summary>
    public string? ResolveImagePath(string relativeOrName)
    {
        var originalPath = ResolveOriginalImagePath(relativeOrName);
        if (originalPath == null)
            return null;
        var hdPath = HdTexturePack.ResolveUnderIfEnabled(HdTexturesEnabled, _assetRootPath, originalPath);
        return hdPath ?? originalPath;
    }

    public string? ResolveOriginalImagePath(string relativeOrName)
    {
        if (string.IsNullOrWhiteSpace(relativeOrName))
            return null;
        var normalized = relativeOrName.Replace('\\', '/').TrimStart('/');
        if (_fileIndex.TryGetValue(normalized, out var direct))
            return direct;

        // AssetForge bundle layout: textures/{rel} (manifest imagePathTemplate).
        if (!string.IsNullOrEmpty(_imagePathTemplate))
        {
            var templated = _imagePathTemplate.Replace("{rel}", normalized).Replace('\\', '/');
            if (_fileIndex.TryGetValue(templated, out var byTemplate))
                return byTemplate;
        }
        if (!string.IsNullOrEmpty(_manifestAssetRoot))
        {
            var rooted = (_manifestAssetRoot.TrimEnd('/') + "/" + normalized).Replace('\\', '/');
            if (_fileIndex.TryGetValue(rooted, out var byAssetRoot))
                return byAssetRoot;
        }

        var baseName = Path.GetFileName(normalized);
        if (_basenameIndex.TryGetValue(baseName, out var byBase))
            return byBase;

        var lowerBase = baseName.ToLowerInvariant();
        foreach (var (rel, path) in _fileIndex)
        {
            var file = Path.GetFileName(rel);
            if (string.Equals(file, lowerBase, StringComparison.OrdinalIgnoreCase))
                return path;
        }
        return null;
    }

    /// <summary>
    /// Registers an additional original image symbol on an already loaded definition.
    /// Used by data-driven image swaps (FLAG_ZOMBIE DropArm:
    /// IMAGE_REANIM_ZOMBIE_FLAG3 = reanim/Zombie_flag3.png) that are not referenced by
    /// any track in the stock JSON and therefore absent from its images map.
    /// </summary>
    public bool RegisterImageAlias(ReanimDefinition definition, string symbol, string relativeOrName)
    {
        if (definition.GetTexture(symbol) != null)
            return true;
        var relative = string.IsNullOrWhiteSpace(relativeOrName)
            ? (definition.ImageFiles.TryGetValue(symbol, out var mapped) ? mapped : string.Empty)
            : relativeOrName;
        if (string.IsNullOrWhiteSpace(relative))
            return false;
        return TryAttachImage(definition, symbol, relative);
    }

    private void AttachImages(ReanimDefinition definition)
    {
        var symbols = new HashSet<string>(definition.ImageFiles.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var track in definition.Tracks)
            foreach (var frame in track.Frames)
                if (!string.IsNullOrEmpty(frame.Image))
                    symbols.Add(frame.Image);

        foreach (var symbol in symbols)
        {
            if (definition.GetTexture(symbol) != null)
                continue;
            if (!definition.ImageFiles.TryGetValue(symbol, out var relative) ||
                string.IsNullOrWhiteSpace(relative))
            {
                definition.MarkMissingImage(symbol);
                _warnings.Add($"missing image mapping: {symbol}");
                continue;
            }
            TryAttachImage(definition, symbol, relative);
        }
    }

    private bool TryAttachImage(ReanimDefinition definition, string symbol, string relative)
    {
        var originalPath = ResolveOriginalImagePath(relative);
        var path = ResolveImagePath(relative);
        if (path == null)
        {
            definition.MarkMissingImage(symbol);
            _warnings.Add($"image file not found: {symbol} -> {relative}");
            GD.PushWarning($"REANIM image not found: {symbol} -> {relative}");
            return false;
        }

        try
        {
            if (!_texturesByPath.TryGetValue(path, out var texture))
            {
                Image? image = null;
                if (AssetCache.TryGetReanimTexture(path, out var sharedTexture))
                {
                    texture = sharedTexture;
                }
                else
                {
                    image = Image.LoadFromFile(path);
                    if (image == null || image.IsEmpty())
                        throw new InvalidDataException("Image.LoadFromFile returned an empty image");
                    ApplySourceAlphaFix(image, path, symbol);
                    SandAlphaEdges(image);
                    texture = ImageTexture.CreateFromImage(image);
                    AssetCache.StoreReanimTexture(path, texture);
                }
                _texturesByPath[path] = texture;
                // r108: same Texture2D instance is re-uploaded in place on a live HD toggle;
                // re-apply the alpha-edge sanding pipeline to the replacement image.
                if (image != null)
                    HdTexturePack.RegisterHotSwap(texture, image, originalPath ?? path, _assetRootPath, SandAlphaEdges);
            }

            definition.SetTexture(symbol,
                new ReanimTextureInfo(texture, ResolveColumns(symbol, relative), 1, path));
            return true;
        }
        catch (Exception ex)
        {
            definition.MarkMissingImage(symbol);
            _warnings.Add($"image load failed: {symbol}: {ex.Message}");
            GD.PushWarning($"REANIM image load failed: {symbol}: {ex}");
            return false;
        }
    }

    /// <summary>R164: original Sexy ImageLib::GetImage composes an alpha companion for opaque
    /// JPEG/PNG images (ImageLib.cpp 1233-1263). The asset slice copied Zombie_boss_upperbody.jpg
    /// and Zombie_boss_neck.jpg without their original "Zombie_boss_*_.png" alpha masks, so the
    /// robot torso/neck rendered as opaque black rectangles. Compose the mask here when present.
    /// Zombie_boss_innerjaw.png has no companion and stores its interior-jaw sliver on pure
    /// black; apply a black-key alpha so its unused palette field cannot paint black blocks.
    /// All other images already carry real PNG alpha and are left untouched.</summary>
    private static void ApplySourceAlphaFix(Image image, string path, string symbol)
    {
        if (string.Equals(symbol, "IMAGE_REANIM_ZOMBIE_BOSS_INNERJAW", StringComparison.OrdinalIgnoreCase))
        {
            if (image.DetectAlpha() != Image.AlphaMode.None) return;
            ChromaKeyBlack(image);
            return;
        }
        // v1.0.3: PNG alpha companions only apply to JPEG sources, and a decoded JPEG never
        // has alpha. Avoid a full DetectAlpha scan for every one of the 1309 RGBA PNGs; the
        // special innerjaw case above still probes actual alpha exactly as before.
        if (!path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) &&
            !path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)) return;
        var dir = Path.GetDirectoryName(path);
        var stem = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(stem)) return;
        var candidates = new[]
        {
            Path.Combine(dir, stem + "_.png"),
            Path.Combine(dir, "_" + Path.GetFileName(path) + ".png"),
            Path.Combine(dir, "_" + stem + ".png"),
        };
        foreach (var maskPath in candidates)
        {
            if (!File.Exists(maskPath)) continue;
            var mask = Image.LoadFromFile(maskPath);
            if (mask == null || mask.IsEmpty() ||
                mask.GetWidth() != image.GetWidth() || mask.GetHeight() != image.GetHeight())
                continue;
            var w = image.GetWidth(); var h = image.GetHeight();
            image.Convert(Image.Format.Rgba8);
            mask.Convert(Image.Format.Rgba8);
            var pixels = image.GetData();
            var maskPixels = mask.GetData();
            var count = w * h;
            for (var i = 0; i < count; i++)
            {
                var o = i * 4;
                var a = Math.Max(maskPixels[o], Math.Max(maskPixels[o + 1], maskPixels[o + 2]));
                pixels[o + 3] = a;
            }
            image.SetData(w, h, false, Image.Format.Rgba8, pixels);
            return;
        }
    }

    private static void ChromaKeyBlack(Image image)
    {
        var w = image.GetWidth(); var h = image.GetHeight();
        image.Convert(Image.Format.Rgba8);
        var pixels = image.GetData();
        for (var i = 0; i < w * h; i++)
        {
            var o = i * 4;
            pixels[o + 3] = Math.Max(pixels[o], Math.Max(pixels[o + 1], pixels[o + 2]));
        }
        image.SetData(w, h, false, Image.Format.Rgba8, pixels);
    }

    private int ResolveColumns(string symbol, string relative)
    {
        if (_celColumns.TryGetValue(symbol, out var columns))
            return Math.Max(1, columns);
        if (_celColumns.TryGetValue(relative, out columns))
            return Math.Max(1, columns);
        var baseName = Path.GetFileName(relative);
        if (_celColumns.TryGetValue(baseName, out columns))
            return Math.Max(1, columns);
        return 1;
    }

    private void BuildFileIndex()
    {
        foreach (var file in Directory.EnumerateFiles(RootPath, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(RootPath, file).Replace('\\', '/');
            _fileIndex[relative] = file;
            var baseName = Path.GetFileName(file);
            _basenameIndex.TryAdd(baseName, file);
        }
    }

    private void LoadBundleManifest()
    {
        var manifestPath = Path.Combine(RootPath, "manifest.json");
        if (!File.Exists(manifestPath))
            return;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = document.RootElement;
            if (root.TryGetProperty("imagePathTemplate", out var template) &&
                template.ValueKind == JsonValueKind.String)
                _imagePathTemplate = template.GetString();
            if (root.TryGetProperty("assetRoot", out var assetRoot) &&
                assetRoot.ValueKind == JsonValueKind.String)
                _manifestAssetRoot = assetRoot.GetString();
            if (root.TryGetProperty("characters", out var characters) &&
                characters.ValueKind == JsonValueKind.Array)
            {
                foreach (var character in characters.EnumerateArray())
                {
                    if (!character.TryGetProperty("name", out var nameElement) ||
                        nameElement.ValueKind != JsonValueKind.String ||
                        !character.TryGetProperty("json", out var jsonElement) ||
                        jsonElement.ValueKind != JsonValueKind.String)
                        continue;
                    var name = nameElement.GetString();
                    var jsonPath = jsonElement.GetString();
                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(jsonPath))
                        continue;
                    var normalized = jsonPath.Replace('\\', '/');
                    if (_fileIndex.TryGetValue(normalized, out var resolved))
                        _manifestDefinitionPaths[name] = resolved;
                }
            }
            GD.Print($"REANIM bundle manifest: {_manifestDefinitionPaths.Count} characters, template={_imagePathTemplate ?? "-"}");
        }
        catch (Exception ex)
        {
            _warnings.Add($"failed to read manifest.json: {ex.Message}");
            GD.PushWarning($"REANIM failed to read {manifestPath}: {ex}");
        }
    }

    private void LoadCelColumns()
    {
        foreach (var fileName in new[] { "cels.json", "cel_columns.json", "atlas_cels.json" })
        {
            var path = Path.Combine(RootPath, fileName);
            if (!File.Exists(path))
                continue;
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    continue;
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.Number)
                        _celColumns[property.Name] = Math.Max(1, property.Value.GetInt32());
                    else if (property.Value.ValueKind == JsonValueKind.Object &&
                             property.Value.TryGetProperty("columns", out var columnsElement) &&
                             columnsElement.ValueKind == JsonValueKind.Number)
                        _celColumns[property.Name] = Math.Max(1, columnsElement.GetInt32());
                }
                GD.Print($"REANIM cel columns: {_celColumns.Count} entries from {path}");
            }
            catch (Exception ex)
            {
                _warnings.Add($"failed to read {fileName}: {ex.Message}");
                GD.PushWarning($"REANIM failed to read {path}: {ex}");
            }
            break;
        }
    }

    /// <summary>
    /// Original alpha-edge sanding: Reanimation::ReanimBltMatrix (0x472190) calls
    /// 0x512C60 when an image has RENDERIMAGEFLAG_SANDING (0x1000); per alpha==0 pixel it
    /// calls 0x512AC0 (AverageNearByPixels). PvZ PNGs store white/unrelated RGB in fully
    /// transparent pixels; reanim tracks are scaled (zombie 0.8) and sampled bilinearly,
    /// so those stray RGB values bleed into outlines as light seams between limbs.
    /// 0x512AC0 averages ONLY the two neighbouring rows (dy = -1 and +1, dx = -1..1;
    /// same-row neighbours are skipped), only neighbours with alpha != 0; if none exist
    /// it returns 0. Only RGB changes, alpha stays 0. One pass.
    /// </summary>
    public static unsafe void SandAlphaEdges(Image image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.IsCompressed())
            image.Decompress();
        if (image.GetFormat() != Image.Format.Rgba8)
            image.Convert(Image.Format.Rgba8);
        var width = image.GetWidth();
        var height = image.GetHeight();
        if (width <= 0 || height <= 0)
            return;
        var pixels = image.GetData();
        var stride = width * 4;
        // v1.0.3: row pointers remove the per-pixel managed bounds checks that dominated
        // this 1315-image pass. Neighbour order and integer truncation match the original:
        // the row above is summed left-to-right, then the row below. Only RGB changes.
        fixed (byte* origin = pixels)
        {
            for (var y = 0; y < height; y++)
            {
                var row = origin + y * stride;
                var above = y > 0 ? row - stride : null;
                var below = y + 1 < height ? row + stride : null;
                for (var x = 0; x < width; x++)
                {
                    var pixel = row + x * 4;
                    if (pixel[3] != 0)
                        continue;
                    var red = 0;
                    var green = 0;
                    var blue = 0;
                    var count = 0;
                    var left = x > 0 ? -4 : 0;
                    var right = x + 1 < width ? 4 : 0;
                    if (above != null)
                    {
                        var rowStart = above + x * 4;
                        for (var dx = left; dx <= right; dx += 4)
                        {
                            var neighbour = rowStart + dx;
                            if (neighbour[3] == 0) continue;
                            red += neighbour[0]; green += neighbour[1]; blue += neighbour[2];
                            count++;
                        }
                    }
                    if (below != null)
                    {
                        var rowStart = below + x * 4;
                        for (var dx = left; dx <= right; dx += 4)
                        {
                            var neighbour = rowStart + dx;
                            if (neighbour[3] == 0) continue;
                            red += neighbour[0]; green += neighbour[1]; blue += neighbour[2];
                            count++;
                        }
                    }
                    if (count == 0)
                    {
                        pixel[0] = 0; pixel[1] = 0; pixel[2] = 0;
                    }
                    else
                    {
                        pixel[0] = (byte)(red / count);
                        pixel[1] = (byte)(green / count);
                        pixel[2] = (byte)(blue / count);
                    }
                }
            }
        }
        image.SetData(width, height, false, Image.Format.Rgba8, pixels);
    }
}

public static class ReanimAssetLocator
{
    public const string GeneratedTestRoot = "res://assets_local/generated/reanim_test";
    public const string GeneratedRuntimeRoot = "res://assets_local/generated/reanim_runtime";
    public const string AssetRootEnvironmentVariable = "PVZ_REANIM_ASSET_ROOT";

    /// <summary>
    /// Prefer an explicit --asset-root, then the env var, then the asset-pipeline
    /// output (reanim_test), then our local minimal fallback (reanim_runtime).
    /// </summary>
    public static string ResolveRoot(string? explicitRoot, params string[] requiredDefinitions)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
            return ToAbsolutePath(explicitRoot);

        var environmentRoot = OS.GetEnvironment(AssetRootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(environmentRoot))
            return ToAbsolutePath(environmentRoot);

        foreach (var candidate in new[] { GeneratedTestRoot, GeneratedRuntimeRoot })
        {
            if (ContainsDefinitions(candidate, requiredDefinitions))
                return ToAbsolutePath(candidate);
        }
        return ToAbsolutePath(GeneratedRuntimeRoot);
    }

    public static string ToAbsolutePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            path = GeneratedRuntimeRoot;
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    public static bool ContainsDefinitions(string root, params string[] requiredDefinitions)
    {
        if (requiredDefinitions.Length == 0)
            return true;
        try
        {
            var absolute = ToAbsolutePath(root);
            if (!Directory.Exists(absolute))
                return false;
            var stems = Directory.EnumerateFiles(absolute, "*.json", SearchOption.AllDirectories)
                .Select(Path.GetFileNameWithoutExtension)
                .Where(name => !string.IsNullOrEmpty(name))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var manifestPath = Path.Combine(absolute, "manifest.json");
            var manifestJson = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(manifestPath))
            {
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    if (document.RootElement.TryGetProperty("characters", out var characters) &&
                        characters.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var character in characters.EnumerateArray())
                        {
                            if (character.TryGetProperty("name", out var nameElement) &&
                                nameElement.ValueKind == JsonValueKind.String &&
                                character.TryGetProperty("json", out var jsonElement) &&
                                jsonElement.ValueKind == JsonValueKind.String &&
                                nameElement.GetString() is { } name)
                            {
                                stems.Add(name);
                                manifestJson[name] = jsonElement.GetString()!;
                            }
                        }
                    }
                }
                catch
                {
                    // Fall back to JSON file stems.
                }
            }
            foreach (var name in requiredDefinitions)
            {
                if (!manifestJson.TryGetValue(name, out var relativeJson))
                    continue;
                var definitionPath = Path.Combine(absolute,
                    relativeJson.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(definitionPath))
                    return false;
            }
            return requiredDefinitions.All(name =>
                stems.Contains(name) ||
                (string.Equals(name, "PeaShooter", StringComparison.OrdinalIgnoreCase) &&
                 stems.Contains("PeaShooterSingle")));
        }
        catch
        {
            return false;
        }
    }
}
