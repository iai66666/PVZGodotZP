using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Tools.Capabilities;

/// <summary>Rendered capability report: both files are produced from one computation run.</summary>
public sealed class CapabilityReport
{
    public required string Json { get; init; }
    public required string Markdown { get; init; }
}

/// <summary>Hand-curated feature status ledger (src/Data/GameData/capabilities.json).</summary>
public sealed class CapabilityRegistryDocument
{
    public int SchemaVersion { get; set; }
    public string ScopeNote { get; set; } = string.Empty;
    public List<CapabilityRegistryFeature> Features { get; set; } = new();
}

public sealed class CapabilityRegistryFeature
{
    public string Id { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<string> Evidence { get; set; } = new();
    public List<string> Tests { get; set; } = new();
}

/// <summary>
/// Builds the single what-exists-today report. Level routes, actor counts and browser-visible facts are
/// recomputed from the loaded data + real LevelSceneRoute/ActorCatalog every run; only feature prose lives in
/// the hand-curated registry. Never reads git or the clock, so the output is deterministic.
/// </summary>
public static class CapabilityReportBuilder
{
    public const string RegistryRelativePath = "src/Data/GameData/capabilities.json";
    public const string MarkdownRelativePath = "docs/CURRENT_CAPABILITIES.md";
    public const string SnapshotRelativePath = "docs/CURRENT_CAPABILITIES.json";
    public const string WriteCommand = "dotnet run --project tools/capabilities/CapabilityReport.csproj -- --write";
    public const string CheckCommand = "dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check";

    private static readonly string[] ValidStatuses = { "implemented", "partial", "pending", "outOfScope" };

    private static readonly JsonSerializerOptions RegistryJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record LevelRow(
        int Index,
        string Id,
        int Area,
        string Terrain,
        int SchemaVersion,
        string Handler,
        bool? DeclaresLevelScene,
        string MinigameMode,
        string ConveyorMode,
        bool FinishesAdventure,
        bool Routable,
        string? UnsupportedReason);

    public static CapabilityReport Build(GameData data, ActorCatalog actors, string registryJson, string repoRoot)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(actors);
        ArgumentException.ThrowIfNullOrWhiteSpace(registryJson);
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);

        CapabilityRegistryDocument registry;
        try
        {
            registry = JsonSerializer.Deserialize<CapabilityRegistryDocument>(registryJson, RegistryJsonOptions)
                       ?? throw new InvalidDataException("capability registry is empty");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("capability registry is not valid JSON: " + exception.Message, exception);
        }

        ValidateRegistry(registry, repoRoot);

        var rows = data.Levels
            .Select(level => level.Definition)
            .OrderBy(definition => definition.Index)
            .ThenBy(definition => definition.Id, StringComparer.Ordinal)
            .Select(definition => new LevelRow(
                Index: definition.Index,
                Id: definition.Id,
                Area: definition.Area,
                Terrain: definition.Terrain?.Kind ?? string.Empty,
                SchemaVersion: definition.SchemaVersion,
                Handler: definition.HandlerId,
                DeclaresLevelScene: definition.Capabilities?.LevelScene,
                MinigameMode: definition.MinigameMode ?? string.Empty,
                ConveyorMode: definition.ConveyorMode ?? string.Empty,
                FinishesAdventure: definition.Completion?.FinishesAdventure == true,
                Routable: LevelSceneRoute.IsImplemented(definition, data),
                UnsupportedReason: LevelSceneRoute.GetUnsupportedReason(definition, data)))
            .ToList();

        var json = BuildSnapshotJson(rows, actors, registry).ToJsonString(SnapshotJsonOptions).Replace("\r\n", "\n").TrimEnd() + "\n";
        var markdown = BuildMarkdown(rows, actors, registry).Replace("\r\n", "\n").TrimEnd() + "\n";
        return new CapabilityReport { Json = json, Markdown = markdown };
    }

    private static void ValidateRegistry(CapabilityRegistryDocument registry, string repoRoot)
    {
        if (registry.SchemaVersion != 1)
            throw new InvalidDataException($"capability registry schemaVersion must be 1 (got {registry.SchemaVersion}).");
        if (registry.Features.Count == 0)
            throw new InvalidDataException("capability registry has no features.");

        var root = Path.GetFullPath(repoRoot);
        var rootPrefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        var pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var feature in registry.Features)
        {
            if (string.IsNullOrWhiteSpace(feature.Id))
                throw new InvalidDataException("capability registry has a feature without id.");
            if (!seenIds.Add(feature.Id))
                throw new InvalidDataException($"capability registry has duplicate feature id '{feature.Id}'.");
            if (string.IsNullOrWhiteSpace(feature.Group) || string.IsNullOrWhiteSpace(feature.Name) ||
                string.IsNullOrWhiteSpace(feature.Summary))
                throw new InvalidDataException($"feature '{feature.Id}' must define group, name and summary.");
            if (!ValidStatuses.Contains(feature.Status, StringComparer.Ordinal))
                throw new InvalidDataException(
                    $"feature '{feature.Id}' has status '{feature.Status}'; expected one of {string.Join(", ", ValidStatuses)}.");
            if (feature.Evidence.Count == 0)
                throw new InvalidDataException($"feature '{feature.Id}' must list at least one evidence file.");
            if (feature.Status == "implemented" && feature.Tests.Count == 0)
                throw new InvalidDataException($"implemented feature '{feature.Id}' must list at least one test/probe file.");

            foreach (var relativePath in feature.Evidence.Concat(feature.Tests))
            {
                if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
                    throw new InvalidDataException($"feature '{feature.Id}' references invalid relative path '{relativePath}'.");
                var fullPath = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
                if (!fullPath.StartsWith(rootPrefix, pathComparison))
                    throw new InvalidDataException($"feature '{feature.Id}' references a path outside the repository: '{relativePath}'.");
                if (!File.Exists(fullPath))
                    throw new InvalidDataException($"feature '{feature.Id}' references missing file '{relativePath}'.");
            }
        }
    }

    private static JsonObject BuildSnapshotJson(
        IReadOnlyList<LevelRow> rows, ActorCatalog actors, CapabilityRegistryDocument registry)
    {
        var rooted = rows.Where(row => row.Routable).Select(row => row.Id).ToList();
        var pending = rows.Where(row => !row.Routable).Select(row => row.Id).ToList();

        var levels = new JsonObject
        {
            ["total"] = rows.Count,
            ["routedCount"] = rooted.Count,
            ["pendingCount"] = pending.Count,
            ["routedIds"] = StringArray(rooted),
            ["pendingIds"] = StringArray(pending),
            ["schemaVersionCounts"] = CountInts(rows.Select(row => row.SchemaVersion)),
            ["levelSceneDeclarations"] = CountDeclarations(rows),
        };

        var byArea = new JsonArray();
        foreach (var areaGroup in rows.GroupBy(row => row.Area).OrderBy(group => group.Key))
        {
            var area = areaGroup.ToList();
            var areaObject = new JsonObject
            {
                ["area"] = areaGroup.Key,
                ["terrainKinds"] = StringArray(area.Select(row => row.Terrain).Distinct().OrderBy(value => value, StringComparer.Ordinal)),
                ["total"] = area.Count,
                ["routed"] = area.Count(row => row.Routable),
                ["schemaVersionCounts"] = CountInts(area.Select(row => row.SchemaVersion)),
                ["levelSceneDeclarations"] = CountDeclarations(area),
            };
            var reasons = new JsonObject();
            foreach (var reasonGroup in area.Where(row => row.UnsupportedReason is not null)
                         .GroupBy(row => row.UnsupportedReason!)
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                reasons[reasonGroup.Key] = reasonGroup.Count();
            }
            areaObject["unsupportedReasons"] = reasons;
            byArea.Add(areaObject);
        }
        levels["byArea"] = byArea;

        var levelRows = new JsonArray();
        foreach (var row in rows)
        {
            var rowObject = new JsonObject
            {
                ["index"] = row.Index,
                ["id"] = row.Id,
                ["area"] = row.Area,
                ["terrain"] = row.Terrain,
                ["schemaVersion"] = row.SchemaVersion,
                ["handler"] = row.Handler,
                ["minigameMode"] = row.MinigameMode,
                ["conveyorMode"] = row.ConveyorMode,
                ["declaresLevelScene"] = row.DeclaresLevelScene is null ? null : JsonValue.Create(row.DeclaresLevelScene.Value),
                ["finishesAdventure"] = row.FinishesAdventure,
                ["routable"] = row.Routable,
                ["unsupportedReason"] = row.UnsupportedReason,
            };
            levelRows.Add(rowObject);
        }
        levels["levels"] = levelRows;

        var actorsObject = new JsonObject
        {
            ["plants"] = BuildActorStats(actors.Plants),
            ["zombies"] = BuildActorStats(actors.Zombies),
        };

        var features = new JsonArray();
        var statusCounts = new JsonObject();
        foreach (var status in ValidStatuses)
            statusCounts[status] = registry.Features.Count(feature => feature.Status == status);
        foreach (var feature in registry.Features)
        {
            var featureObject = new JsonObject
            {
                ["id"] = feature.Id,
                ["group"] = feature.Group,
                ["name"] = feature.Name,
                ["status"] = feature.Status,
                ["summary"] = feature.Summary,
                ["evidence"] = StringArray(feature.Evidence),
                ["tests"] = StringArray(feature.Tests),
            };
            features.Add(featureObject);
        }

        return new JsonObject
        {
            ["schemaVersion"] = 1,
            ["notice"] = "GENERATED FILE — do not edit by hand. Regenerate with: " + WriteCommand,
            ["generator"] = "tools/capabilities/CapabilityReport.csproj",
            ["sources"] = new JsonObject
            {
                ["levels"] = "src/Data/Levels/*.json via GameDataLoader.LoadEmbedded()",
                ["router"] = "src/Level/LevelSceneRoute.cs via LevelSceneRoute.IsImplemented/GetUnsupportedReason (evaluated in-process)",
                ["actors"] = "src/Data/GameData/actors.json via ActorCatalog.LoadEmbedded()",
                ["featureRegistry"] = RegistryRelativePath,
            },
            ["levels"] = levels,
            ["actors"] = actorsObject,
            ["featureStatusCounts"] = statusCounts,
            ["features"] = features,
        };
    }

    private static JsonObject BuildActorStats(IReadOnlyList<ActorDefinition> list)
    {
        var implemented = list.Where(actor => actor.Status == ActorImplementationStatus.Implemented).Select(actor => actor.Id).ToList();
        var dataOnly = list.Where(actor => actor.Status == ActorImplementationStatus.DataOnly).Select(actor => actor.Id).ToList();
        return new JsonObject
        {
            ["total"] = list.Count,
            ["implemented"] = implemented.Count,
            ["dataOnly"] = dataOnly.Count,
            ["implementedIds"] = StringArray(implemented),
            ["dataOnlyIds"] = StringArray(dataOnly),
        };
    }

    private static JsonArray StringArray(IEnumerable<string> values)
    {
        var array = new JsonArray();
        foreach (var value in values)
            array.Add(value);
        return array;
    }

    private static JsonObject CountInts(IEnumerable<int> values)
    {
        var result = new JsonObject();
        foreach (var group in values.GroupBy(value => value).OrderBy(group => group.Key))
            result[group.Key.ToString(CultureInfo.InvariantCulture)] = group.Count();
        return result;
    }

    private static JsonObject CountDeclarations(IEnumerable<LevelRow> rows)
    {
        var list = rows.ToList();
        return new JsonObject
        {
            ["true"] = list.Count(row => row.DeclaresLevelScene == true),
            ["false"] = list.Count(row => row.DeclaresLevelScene == false),
            ["unspecified"] = list.Count(row => row.DeclaresLevelScene is null),
        };
    }

    private static string BuildMarkdown(
        IReadOnlyList<LevelRow> rows, ActorCatalog actors, CapabilityRegistryDocument registry)
    {
        var builder = new StringBuilder();
        void Add(string line = "") => builder.Append(line).Append('\n');

        var routed = rows.Where(row => row.Routable).ToList();
        var pending = rows.Where(row => !row.Routable).ToList();

        Add("# 当前能力表");
        Add();
        Add("> **本文件由生成器自动生成，请勿手工编辑。** 它是仓库文档中“现在做到哪里”的唯一入口，取代 README 与专题文档里的旧手工进度清单。");
        Add(">");
        Add($"> 重新生成：`{WriteCommand}`");
        Add($"> 只校验不写文件：`{CheckCommand}`");
        Add(">");
        Add("> 机器可读快照：`docs/CURRENT_CAPABILITIES.json`。`CapabilityReportTests` 会在 `dotnet test` 时用当前数据和路由重新计算，逐字比对这两个产物。");
        Add();
        Add("## 口径与数据来源");
        Add();
        Add("- **关卡路由**：`GameDataLoader.LoadEmbedded()` 载入的 `src/Data/Levels/*.json`，逐关调用 `LevelSceneRoute.GetUnsupportedReason()`。判定必须同时满足：`schemaVersion >= v3`、handler 已实现（当前仅 `adventure`）、`capabilities.levelScene == true`、`LevelInterpreter` 可编译；没有关卡 ID 白名单，schema v3 本身不授予可玩资格。");
        Add("- **角色**：`ActorCatalog.LoadEmbedded()` 读取 `actors.json` 的 `status`（`implemented` / `dataOnly`）；数据条目总数不是可玩角色数。");
        Add($"- **功能**：唯一手工登记表是 `{RegistryRelativePath}`，只登记功能状态/范围/证据，不登记关卡或角色数量（这些数字在此实时计算）。");
        Add("- 状态口径：`implemented` = 当前源码有实现并登记了测试或探针证据（**不等于完整原版逐像素验收**）；`partial` = 只有部分；`pending` = 在范围内尚未完成；`outOfScope` = 按范围决定不做。未列入的子系统请看对应专题文档/测试，本表不是“全部已实现”的声明。");
        Add();
        Add("## 1. 关卡路由（实测）");
        Add();
        Add($"- 总计 **{rows.Count}** 关；**可路由 {routed.Count}**，待迁移 {pending.Count}。");
        Add($"- 可路由：{DescribeRanges(routed)}。");
        Add($"- 待迁移：{DescribeRanges(pending)}。");
        Add($"- schema 分布：{FormatSchemaCounts(rows.Select(row => row.SchemaVersion))}。");
        Add($"- `capabilities.levelScene` 声明：true × {rows.Count(row => row.DeclaresLevelScene == true)}、false × {rows.Count(row => row.DeclaresLevelScene == false)}、缺省 × {rows.Count(row => row.DeclaresLevelScene is null)}。");

        var metadataOnly = rows
            .Where(row => !row.Routable && row.SchemaVersion >= LevelSceneRoute.FirstExecutableSchemaVersion && row.FinishesAdventure)
            .ToList();
        if (metadataOnly.Count > 0)
        {
            Add($"- 特别说明：{JoinCode(metadataOnly.Select(row => row.Id))} 是 v3 且带 `completion.finishesAdventure` 元数据，但未通过路由（原因见逐关表）；元数据不等于可执行。");
        }
        Add();
        Add("### 分区路由概览");
        Add();
        Add("| 区域 | 地形 | 关卡数 | 可路由 | schema | `levelScene` 声明 | 未路由原因（计数） |");
        Add("| --- | --- | ---: | ---: | --- | --- | --- |");
        foreach (var areaGroup in rows.GroupBy(row => row.Area).OrderBy(group => group.Key))
        {
            var area = areaGroup.ToList();
            var terrain = string.Join("/", area.Select(row => row.Terrain).Distinct().OrderBy(value => value, StringComparer.Ordinal));
            var schemaText = FormatSchemaCounts(area.Select(row => row.SchemaVersion));
            var declarationText = FormatDeclarationCounts(area);
            var reasonText = FormatReasonCounts(area);
            Add($"| {areaGroup.Key} | {terrain} | {area.Count} | {area.Count(row => row.Routable)} | {schemaText} | {declarationText} | {reasonText} |");
        }
        Add();
        Add($"<details><summary>逐关路由明细（{rows.Count} 行，点击展开）</summary>");
        Add();
        Add("| # | 关卡 | 地形 | schema | handler | 特殊模式 | `levelScene` | 可路由 | 未路由原因 |");
        Add("| ---: | --- | --- | ---: | --- | --- | --- | --- | --- |");
        foreach (var row in rows)
        {
            var declaration = row.DeclaresLevelScene is true ? "true" : row.DeclaresLevelScene is false ? "false" : "—";
            var reason = row.UnsupportedReason is null ? "—" : $"`{EscapeCell(row.UnsupportedReason)}`";
            var modes = new List<string>();
            if (!string.IsNullOrWhiteSpace(row.MinigameMode)) modes.Add(row.MinigameMode);
            if (!string.IsNullOrWhiteSpace(row.ConveyorMode)) modes.Add("conveyor:" + row.ConveyorMode);
            var modeText = modes.Count == 0 ? "—" : $"`{EscapeCell(string.Join(" + ", modes))}`";
            Add($"| {row.Index} | `{row.Id}` | {EscapeCell(row.Terrain)} | v{row.SchemaVersion} | `{EscapeCell(row.Handler)}` | {modeText} | {declaration} | {(row.Routable ? "是" : "否")} | {reason} |");
        }
        Add();
        Add("</details>");
        Add();
        Add("## 2. 角色（ActorCatalog.LoadEmbedded / actors.json）");
        Add();
        var implementedPlants = actors.Plants.Where(actor => actor.Status == ActorImplementationStatus.Implemented).ToList();
        var dataOnlyPlants = actors.Plants.Where(actor => actor.Status == ActorImplementationStatus.DataOnly).ToList();
        var implementedZombies = actors.Zombies.Where(actor => actor.Status == ActorImplementationStatus.Implemented).ToList();
        var dataOnlyZombies = actors.Zombies.Where(actor => actor.Status == ActorImplementationStatus.DataOnly).ToList();
        Add("| 类别 | 定义总数 | implemented | dataOnly |");
        Add("| --- | ---: | ---: | ---: |");
        Add($"| 植物 | {actors.Plants.Count} | {implementedPlants.Count} | {dataOnlyPlants.Count} |");
        Add($"| 僵尸 | {actors.Zombies.Count} | {implementedZombies.Count} | {dataOnlyZombies.Count} |");
        Add();
        Add($"**植物 implemented（{implementedPlants.Count}）**：{string.Join("、", implementedPlants.Select(actor => $"`{actor.Id}` {actor.LegacyId}"))}");
        Add();
        Add($"**僵尸 implemented（{implementedZombies.Count}）**：{string.Join("、", implementedZombies.Select(actor => $"`{actor.Id}` {actor.LegacyId}"))}");
        Add();
        Add($"**dataOnly（不是可玩）**：植物 {dataOnlyPlants.Count} 个：{JoinCode(dataOnlyPlants.Select(actor => actor.Id))}；僵尸 {dataOnlyZombies.Count} 个：{JoinCode(dataOnlyZombies.Select(actor => actor.Id))}。");
        Add();
        Add("> `implemented` 是角色数据的实现状态，表示有数值/视觉/行为证据；不等于“已路由关卡的逐帧验收”，也不代表 `dataOnly` 可用。本表不推导每个已路由关卡实际出现哪些角色。");
        Add();
        Add("## 3. 功能与范围（登记表：`src/Data/GameData/capabilities.json`）");
        Add();
        var statusSummary = string.Join("、", ValidStatuses.Select(status => $"{status} × {registry.Features.Count(feature => feature.Status == status)}"));
        Add($"登记表当前共 {registry.Features.Count} 项：{statusSummary}。");
        Add();
        foreach (var group in registry.Features.GroupBy(feature => feature.Group))
        {
            Add($"### {group.Key}");
            Add();
            Add("| 功能 | 状态 | 说明 | 证据（源码/数据 → 测试/探针） |");
            Add("| --- | --- | --- | --- |");
            foreach (var feature in group)
            {
                var evidence = string.Join("<br>", feature.Evidence.Select(LinkPath));
                var tests = feature.Tests.Count == 0 ? "—" : string.Join("<br>", feature.Tests.Select(LinkPath));
                Add($"| **{EscapeCell(feature.Name)}**<br>`{feature.Id}` | `{feature.Status}` | {EscapeCell(feature.Summary)} | 源码/数据：{evidence}<br>测试/探针：{tests} |");
            }
            Add();
        }
        Add("---");
        Add();
        Add($"生成器不读系统时间或 git 状态；相同工作树总是得到相同字节。改了关卡 JSON、`actors.json`、`LevelSceneRoute` 或功能登记表之后，都要运行 `{WriteCommand}`；否则 `dotnet test` 的 `CapabilityReportTests` 会失败。");
        Add();
        return builder.ToString().Replace("§", "`");
    }

    private static string LinkPath(string repoRelativePath)
    {
        var target = repoRelativePath.StartsWith("docs/", StringComparison.Ordinal)
            ? repoRelativePath.Substring("docs/".Length)
            : "../" + repoRelativePath;
        return $"[`{repoRelativePath}`]({target})";
    }

    private static string EscapeCell(string value) =>
        value.Replace("|", "\\|").Replace("\r", string.Empty).Replace("\n", " ");

    private static string JoinCode(IEnumerable<string> values) => string.Join("、", values.Select(value => $"`{value}`"));

    private static string DescribeRanges(IReadOnlyList<LevelRow> rows)
    {
        var ordered = rows.OrderBy(row => row.Index).ToList();
        if (ordered.Count == 0)
            return "（无）";
        var parts = new List<string>();
        var start = 0;
        for (var index = 1; index <= ordered.Count; index++)
        {
            if (index < ordered.Count && ordered[index].Index == ordered[index - 1].Index + 1)
                continue;
            var count = index - start;
            parts.Add(count == 1
                ? $"`{ordered[start].Id}`"
                : $"`{ordered[start].Id}`–`{ordered[index - 1].Id}`（{count} 关）");
            start = index;
        }
        return string.Join("、", parts);
    }

    private static string FormatSchemaCounts(IEnumerable<int> values) =>
        string.Join("、", values.GroupBy(value => value).OrderBy(group => group.Key).Select(group => $"v{group.Key} × {group.Count()}"));

    private static string FormatDeclarationCounts(IReadOnlyList<LevelRow> area)
    {
        var parts = new List<string>();
        if (area.Any(row => row.DeclaresLevelScene == true))
            parts.Add("true × " + area.Count(row => row.DeclaresLevelScene == true));
        if (area.Any(row => row.DeclaresLevelScene == false))
            parts.Add("false × " + area.Count(row => row.DeclaresLevelScene == false));
        if (area.Any(row => row.DeclaresLevelScene is null))
            parts.Add("缺省 × " + area.Count(row => row.DeclaresLevelScene is null));
        return string.Join("、", parts);
    }

    private static string FormatReasonCounts(IReadOnlyList<LevelRow> area)
    {
        var groups = area.Where(row => row.UnsupportedReason is not null)
            .GroupBy(row => row.UnsupportedReason!)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"`{EscapeCell(group.Key)}` × {group.Count()}")
            .ToList();
        return groups.Count == 0 ? "—" : string.Join("<br>", groups);
    }
}
