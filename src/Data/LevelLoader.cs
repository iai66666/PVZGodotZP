using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Data;

/// <summary>一条可定位的关卡数据问题（来源文件 + JSON 路径 + 描述）。</summary>
public sealed record LevelProblem(string Source, string Path, string Message)
{
    public override string ToString() =>
        string.IsNullOrEmpty(Path) ? $"{Source}: {Message}" : $"{Source}#{Path}: {Message}";
}

/// <summary>关卡文件加载失败（一次汇总全部问题，便于 --validate-levels 一次列全）。</summary>
public sealed class LevelLoadException : Exception
{
    public LevelLoadException(IReadOnlyList<LevelProblem> problems)
        : base(BuildMessage(problems))
    {
        Problems = problems;
    }

    public IReadOnlyList<LevelProblem> Problems { get; }

    private static string BuildMessage(IReadOnlyList<LevelProblem> problems)
    {
        var builder = new System.Text.StringBuilder();
        builder.Append("Level data validation failed:");
        foreach (var problem in problems)
        {
            builder.Append(Environment.NewLine).Append("  ").Append(problem);
        }

        return builder.ToString();
    }
}

/// <summary>关卡来源描述。默认加载嵌入资源；可叠加目录与单文件覆盖（后加载覆盖先加载，键为 index）。</summary>
public sealed class LevelLoadOptions
{
    /// <summary>是否加载程序集内嵌的 50 关基线。</summary>
    public bool IncludeEmbedded { get; init; } = true;

    /// <summary>覆盖目录：其中的 *.json 每关一个文件。</summary>
    public string? DirectoryPath { get; init; }

    /// <summary>覆盖单个关卡文件（最后加载，优先级最高）。</summary>
    public string? FilePath { get; init; }

    /// <summary>额外覆盖文件，按顺序加载（后面的覆盖前面的）。</summary>
    public IReadOnlyList<string> ExtraFiles { get; init; } = Array.Empty<string>();
}

/// <summary>一次加载得到的关卡集合（已合并、已按 index 排序）。</summary>
public sealed class LevelCatalog
{
    public LevelCatalog(
        IReadOnlyList<LevelDefinition> levels,
        IReadOnlyDictionary<int, string> sources)
    {
        Levels = levels;
        Sources = sources;
        IndexById = levels.ToDictionary(level => level.Id, level => level.Index, StringComparer.Ordinal);
    }

    public IReadOnlyList<LevelDefinition> Levels { get; }

    /// <summary>index -> 来源（res://… 或绝对路径）。</summary>
    public IReadOnlyDictionary<int, string> Sources { get; }

    /// <summary>id -> index。</summary>
    public IReadOnlyDictionary<string, int> IndexById { get; }

    public LevelDefinition? Find(string id) =>
        IndexById.TryGetValue(id, out var index) ? Levels.FirstOrDefault(level => level.Index == index) : null;
}

/// <summary>
/// 每关一文件的关卡加载器。
/// 嵌入资源命名：<c>PVZGodotZP.Data.Levels.{file}.json</c>（由 Core 项目通配嵌入）。
/// 未知字段 / 缺失必需字段 / 非法取值都会给出「文件#JSON路径」形式的错误。
/// </summary>
public static class LevelLoader
{
    public const string EmbeddedResourcePrefix = "PVZGodotZP.Data.Levels.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>命令行/启动器设置的外部覆盖（进程级，只在 Boot 中设置）。</summary>
    public static string? OverrideFilePath { get; private set; }

    public static string? OverrideDirectoryPath { get; private set; }

    public static void ConfigureExternalOverrides(string? filePath, string? directoryPath)
    {
        OverrideFilePath = string.IsNullOrWhiteSpace(filePath) ? null : filePath;
        OverrideDirectoryPath = string.IsNullOrWhiteSpace(directoryPath) ? null : directoryPath;
    }

    public static void ClearExternalOverrides()
    {
        OverrideFilePath = null;
        OverrideDirectoryPath = null;
    }

    /// <summary>默认来源：嵌入基线 + Boot 配置的外部覆盖。</summary>
    public static LevelLoadOptions CreateDefaultOptions() => new()
    {
        IncludeEmbedded = true,
        FilePath = OverrideFilePath,
        DirectoryPath = OverrideDirectoryPath,
    };

    public static LevelCatalog Load(LevelLoadOptions? options = null)
    {
        if (!TryLoad(options, out var catalog, out var problems))
        {
            throw new LevelLoadException(problems);
        }

        return catalog;
    }

    public static bool TryLoad(
        LevelLoadOptions? options,
        out LevelCatalog catalog,
        out IReadOnlyList<LevelProblem> problems)
    {
        options ??= CreateDefaultOptions();
        var problemList = new List<LevelProblem>();
        var entries = new List<(LevelDefinition Definition, string Source)>();

        if (options.IncludeEmbedded)
        {
            ReadEmbedded(entries, problemList);
        }

        if (!string.IsNullOrWhiteSpace(options.DirectoryPath))
        {
            ReadDirectory(options.DirectoryPath!, entries, problemList);
        }

        if (!string.IsNullOrWhiteSpace(options.FilePath))
        {
            ReadFile(options.FilePath!, entries, problemList);
        }

        foreach (var extra in options.ExtraFiles)
        {
            ReadFile(extra, entries, problemList);
        }

        var merged = Merge(entries, problemList);
        catalog = new LevelCatalog(
            merged.Values.Select(pair => pair.Definition).OrderBy(definition => definition.Index).ToList(),
            merged.ToDictionary(pair => pair.Key, pair => pair.Value.Source));

        foreach (var level in catalog.Levels)
        {
            LevelValidator.ValidateStructure(level, catalog.Sources[level.Index], problemList);
        }

        LevelValidator.ValidateCatalog(catalog, problemList);

        problems = problemList;
        return problemList.Count == 0;
    }

    /// <summary>只加载一个目录（每关一个文件），不叠加嵌入基线。</summary>
    public static LevelCatalog LoadDirectory(string directory) =>
        Load(new LevelLoadOptions { IncludeEmbedded = false, DirectoryPath = directory });

    /// <summary>只加载一个关卡文件，不叠加嵌入基线。</summary>
    public static LevelCatalog LoadFile(string filePath) =>
        Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = filePath });

    private static void ReadEmbedded(
        List<(LevelDefinition Definition, string Source)> entries,
        List<LevelProblem> problems)
    {
        var assembly = typeof(LevelLoader).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(EmbeddedResourcePrefix, StringComparison.Ordinal) &&
                           name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        if (names.Length == 0)
        {
            problems.Add(new LevelProblem(
                EmbeddedResourcePrefix + "*.json",
                "$",
                "no embedded level resources found; check the EmbeddedResource wildcard in src/Core/PVZGodotZP.Core.csproj"));
            return;
        }

        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null)
            {
                problems.Add(new LevelProblem(name, "$", "embedded resource stream is null"));
                continue;
            }

            using var reader = new StreamReader(stream);
            var json = reader.ReadToEnd();
            var source = "res://src/Data/Levels/" + name[EmbeddedResourcePrefix.Length..];
            Parse(json, source, entries, problems);
        }
    }

    private static void ReadDirectory(
        string directory,
        List<(LevelDefinition Definition, string Source)> entries,
        List<LevelProblem> problems)
    {
        if (!Directory.Exists(directory))
        {
            problems.Add(new LevelProblem(directory, "$", "level directory not found"));
            return;
        }

        var files = Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (files.Length == 0)
        {
            problems.Add(new LevelProblem(directory, "$", "no *.json level files found in directory"));
            return;
        }

        foreach (var file in files)
        {
            ReadFile(file, entries, problems);
        }
    }

    private static void ReadFile(
        string filePath,
        List<(LevelDefinition Definition, string Source)> entries,
        List<LevelProblem> problems)
    {
        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            problems.Add(new LevelProblem(fullPath, "$", "level file not found"));
            return;
        }

        string json;
        try
        {
            json = File.ReadAllText(fullPath);
        }
        catch (IOException exception)
        {
            problems.Add(new LevelProblem(fullPath, "$", "cannot read level file: " + exception.Message));
            return;
        }

        Parse(json, fullPath, entries, problems);
    }

    private static void Parse(
        string json,
        string source,
        List<(LevelDefinition Definition, string Source)> entries,
        List<LevelProblem> problems)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });

            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                !document.RootElement.TryGetProperty("id", out _) &&
                document.RootElement.TryGetProperty("levels", out _))
            {
                problems.Add(new LevelProblem(source, "$",
                    "this looks like a legacy aggregate levels.json; point --level-dir at a directory of per-level files " +
                    "(src/Data/Levels) or migrate with tools/levelmigrate/migrate_levels.py"));
                return;
            }

            var definition = JsonSerializer.Deserialize<LevelDefinition>(json, JsonOptions);
            if (definition is null)
            {
                problems.Add(new LevelProblem(source, "$", "deserialized level is null"));
                return;
            }

            entries.Add((definition, source));
        }
        catch (JsonException exception)
        {
            var path = string.IsNullOrEmpty(exception.Path) ? "$" : exception.Path!;
            var location = exception.LineNumber is { } line
                ? $" (line {line + 1}, byte {exception.BytePositionInLine + 1})"
                : string.Empty;
            problems.Add(new LevelProblem(source, path, exception.Message + location));
        }
        catch (NotSupportedException exception)
        {
            problems.Add(new LevelProblem(source, "$", exception.Message));
        }
    }

    private static SortedDictionary<int, (LevelDefinition Definition, string Source)> Merge(
        List<(LevelDefinition Definition, string Source)> entries,
        List<LevelProblem> problems)
    {
        var merged = new SortedDictionary<int, (LevelDefinition Definition, string Source)>();
        foreach (var entry in entries)
        {
            merged[entry.Definition.Index] = entry;
        }

        var idToIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var pair in merged)
        {
            var definition = pair.Value.Definition;
            if (string.IsNullOrEmpty(definition.Id))
            {
                continue;
            }

            if (idToIndex.TryGetValue(definition.Id, out var otherIndex) && otherIndex != pair.Key)
            {
                problems.Add(new LevelProblem(pair.Value.Source, "$.id",
                    $"duplicate level id '{definition.Id}' also used by index {otherIndex}"));
                continue;
            }

            idToIndex[definition.Id] = pair.Key;
        }

        return merged;
    }
}
