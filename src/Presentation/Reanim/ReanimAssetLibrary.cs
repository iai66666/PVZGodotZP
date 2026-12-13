using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// Resolves reanim JSON + PNG files under a configurable asset root and loads
/// textures directly from disk (no .import step required, and never committed).
/// Root layout is the EN pak layout: &lt;root&gt;/reanim/*.png plus JSONs at
/// &lt;root&gt;/*.json (alternate subdirectories are searched too).
/// </summary>
public sealed class ReanimAssetLibrary
{
    private readonly Dictionary<string, string> _fileIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _basenameIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _texturesByPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReanimDefinition> _definitions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _manifestDefinitionPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _celColumns = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _warnings = new();
    private string? _imagePathTemplate;
    private string? _manifestAssetRoot;

    public ReanimAssetLibrary(string rootPath)
    {
        RootPath = ReanimAssetLocator.ToAbsolutePath(rootPath);
        if (!Directory.Exists(RootPath))
            throw new DirectoryNotFoundException($"asset root does not exist: {RootPath}");
        BuildFileIndex();
        LoadBundleManifest();
        LoadCelColumns();
    }

    public string RootPath { get; }
    public IReadOnlyList<string> Warnings => _warnings;
    public int CachedTextureCount => _texturesByPath.Count;

    public ReanimDefinition LoadDefinition(string name)
    {
        if (_definitions.TryGetValue(name, out var cached))
            return cached;

        var path = FindDefinitionFile(name)
                   ?? throw new FileNotFoundException(
                       $"reanim definition '{name}.json' not found under {RootPath}");
        var definition = ReanimDefinitionLoader.LoadFile(path, name);
        AttachImages(definition);
        _definitions[name] = definition;
        GD.Print($"REANIM loaded {definition} from {path}");
        return definition;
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

    /// <summary>Resolve the PNG for a reanim image symbol or symbol path.</summary>
    public string? ResolveImagePath(string relativeOrName)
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

            var path = ResolveImagePath(relative);
            if (path == null)
            {
                definition.MarkMissingImage(symbol);
                _warnings.Add($"image file not found: {symbol} -> {relative}");
                GD.PushWarning($"REANIM image not found: {symbol} -> {relative}");
                continue;
            }

            try
            {
                if (!_texturesByPath.TryGetValue(path, out var texture))
                {
                    var image = Image.LoadFromFile(path);
                    if (image == null || image.IsEmpty())
                        throw new InvalidDataException("Image.LoadFromFile returned an empty image");
                    texture = ImageTexture.CreateFromImage(image);
                    _texturesByPath[path] = texture;
                }

                definition.SetTexture(symbol,
                    new ReanimTextureInfo(texture, ResolveColumns(symbol, relative), 1, path));
            }
            catch (Exception ex)
            {
                definition.MarkMissingImage(symbol);
                _warnings.Add($"image load failed: {symbol}: {ex.Message}");
                GD.PushWarning($"REANIM image load failed: {symbol}: {ex}");
            }
        }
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
