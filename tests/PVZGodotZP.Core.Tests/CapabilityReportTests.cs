using System.Text.Json;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Tools.Capabilities;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// Guards the single generated "current capabilities" entry point. The committed JSON + Markdown must be
/// byte-for-byte what the builder renders from the loaded game data, the real router and the hand-curated
/// feature registry. If a level/actor status changes, regenerate; do not edit the generated files by hand.
/// </summary>
public class CapabilityReportTests
{
    [Fact]
    public void CommittedCapabilityReport_IsGeneratedFromCurrentDataAndRouter()
    {
        var root = FindRepoRoot();
        var report = BuildReport(root);

        var markdown = File.ReadAllText(Path.Combine(root, CapabilityReportBuilder.MarkdownRelativePath))
            .Replace("\r\n", "\n");
        var json = File.ReadAllText(Path.Combine(root, CapabilityReportBuilder.SnapshotRelativePath))
            .Replace("\r\n", "\n");

        Assert.Equal(markdown, report.Markdown);
        Assert.Equal(json, report.Json);
    }

    [Fact]
    public void CommittedRouteRows_AreExactlyWhatLevelSceneRouteReports()
    {
        var data = GameDataLoader.LoadEmbedded();
        using var document = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(FindRepoRoot(), CapabilityReportBuilder.SnapshotRelativePath)));
        var levels = document.RootElement.GetProperty("levels");

        var expectedRouted = data.Levels
            .OrderBy(level => level.Index)
            .Where(level => LevelSceneRoute.IsImplemented(level.Definition, data))
            .Select(level => level.Id)
            .ToArray();
        var committedRouted = levels.GetProperty("routedIds").EnumerateArray()
            .Select(value => value.GetString()!).ToArray();

        Assert.Equal(expectedRouted, committedRouted);
        Assert.Equal(data.Levels.Count, levels.GetProperty("total").GetInt32());
        Assert.Equal(expectedRouted.Length, levels.GetProperty("routedCount").GetInt32());
        Assert.Equal(data.Levels.Count - expectedRouted.Length, levels.GetProperty("pendingCount").GetInt32());

        var rows = levels.GetProperty("levels").EnumerateArray().ToList();
        Assert.Equal(data.Levels.Count, rows.Count);
        foreach (var row in rows)
        {
            var definition = data.GetLevel(row.GetProperty("index").GetInt32()).Definition;
            Assert.Equal(definition.Id, row.GetProperty("id").GetString());
            Assert.Equal(definition.SchemaVersion, row.GetProperty("schemaVersion").GetInt32());
            Assert.Equal(definition.Area, row.GetProperty("area").GetInt32());
            Assert.Equal(definition.Terrain.Kind, row.GetProperty("terrain").GetString());
            Assert.Equal(definition.MinigameMode, row.GetProperty("minigameMode").GetString());
            Assert.Equal(definition.ConveyorMode, row.GetProperty("conveyorMode").GetString());
            Assert.Equal(definition.HandlerId, row.GetProperty("handler").GetString());
            Assert.Equal(LevelSceneRoute.IsImplemented(definition, data), row.GetProperty("routable").GetBoolean());

            var capability = row.GetProperty("declaresLevelScene");
            var expectedCapability = definition.Capabilities?.LevelScene;
            Assert.Equal(expectedCapability, capability.ValueKind == JsonValueKind.Null ? (bool?)null : capability.GetBoolean());

            var expectedReason = LevelSceneRoute.GetUnsupportedReason(definition, data);
            var reason = row.GetProperty("unsupportedReason");
            Assert.Equal(expectedReason, reason.ValueKind == JsonValueKind.Null ? null : reason.GetString());
        }

        // Known baseline at r99 (already pinned by LevelRoutingTests): the report must not hide it.
        // r141: 4-1..4-10 all routed; W5 M1 5-1 + M2 5-2 + W5 M3 5-3 routed; 5-4..5-9 pending, 5-10 metadata-only.
        Assert.Equal(49, expectedRouted.Length);
        Assert.Equal("1-1", expectedRouted[0]);
        Assert.Equal("5-9", expectedRouted[^1]);
        Assert.Contains("3-1", expectedRouted);
        Assert.Contains("3-2", expectedRouted);
        Assert.Contains("3-3", expectedRouted);
        Assert.Contains("3-4", expectedRouted);
        Assert.Contains("3-5", expectedRouted);
        Assert.Contains("3-6", expectedRouted);
        Assert.Contains("3-7", expectedRouted);
        Assert.Contains("3-8", expectedRouted);
        Assert.Contains("3-9", expectedRouted);
        Assert.Contains("3-10", expectedRouted);
        Assert.Contains("4-1", expectedRouted);
        Assert.Contains("4-2", expectedRouted);
        Assert.Contains("4-3", expectedRouted);
        Assert.Contains("4-4", expectedRouted);
        Assert.Contains("4-5", expectedRouted);
        Assert.Contains("4-6", expectedRouted);
        Assert.Contains("4-7", expectedRouted);
        Assert.Contains("4-8", expectedRouted);
        Assert.Contains("4-9", expectedRouted);
        Assert.Contains("4-10", expectedRouted);
        Assert.Contains("5-1", expectedRouted);
        Assert.Contains("5-2", expectedRouted);
        Assert.Contains("5-3", expectedRouted);
        Assert.Contains("5-4", expectedRouted);
        Assert.Contains("5-5", expectedRouted);
        Assert.Contains("5-6", expectedRouted);
        Assert.Contains("5-7", expectedRouted);
        Assert.Contains("5-8", expectedRouted);
        Assert.Contains("5-9", expectedRouted);
        Assert.DoesNotContain("5-10", expectedRouted);
        Assert.DoesNotContain("5-10", expectedRouted);

        var final = rows.Single(row => row.GetProperty("id").GetString() == "5-10");
        Assert.Equal(3, final.GetProperty("schemaVersion").GetInt32());
        Assert.False(final.GetProperty("declaresLevelScene").GetBoolean());
        Assert.False(final.GetProperty("routable").GetBoolean());
        Assert.True(final.GetProperty("finishesAdventure").GetBoolean());
        Assert.Contains("capabilities.levelScene", final.GetProperty("unsupportedReason").GetString(), StringComparison.Ordinal);

        var bowl = rows.Single(row => row.GetProperty("id").GetString() == "1-5");
        Assert.Equal("wallnut_bowling", bowl.GetProperty("minigameMode").GetString());
        Assert.Equal("weighted_pool", bowl.GetProperty("conveyorMode").GetString());
        var whack = rows.Single(row => row.GetProperty("id").GetString() == "2-5");
        Assert.Equal("whack_a_zombie", whack.GetProperty("minigameMode").GetString());
    }

    [Fact]
    public void CommittedActorCounts_FollowActorCatalogStatuses()
    {
        var actors = ActorCatalog.LoadEmbedded();
        using var document = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(FindRepoRoot(), CapabilityReportBuilder.SnapshotRelativePath)));
        var committed = document.RootElement.GetProperty("actors");

        AssertActorSet(actors.Plants, committed.GetProperty("plants"), expectedImplemented: 40, expectedTotal: 49); // W5 M9: + P_40 MELON_PULT
        AssertActorSet(actors.Zombies, committed.GetProperty("zombies"), expectedImplemented: 24, expectedTotal: 33); // W5 M8: + Z_24 GARGANTUAR + Z_25 IMP
    }

    [Fact]
    public void FeatureRegistry_IsWellFormed_AndKeepsTheAuditedFeatureIds()
    {
        var root = FindRepoRoot();
        var registryPath = Path.Combine(root, CapabilityReportBuilder.RegistryRelativePath);
        using var document = JsonDocument.Parse(File.ReadAllText(registryPath));
        var features = document.RootElement.GetProperty("features").EnumerateArray().ToList();
        Assert.NotEmpty(features);

        var ids = features.Select(feature => feature.GetProperty("id").GetString()!).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());

        var validStatuses = new[] { "implemented", "partial", "pending", "outOfScope" };
        foreach (var feature in features)
        {
            var id = feature.GetProperty("id").GetString()!;
            var status = feature.GetProperty("status").GetString()!;
            Assert.Contains(status, validStatuses);
            Assert.False(string.IsNullOrWhiteSpace(feature.GetProperty("name").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(feature.GetProperty("summary").GetString()));

            var evidence = feature.GetProperty("evidence").EnumerateArray().Select(value => value.GetString()!).ToList();
            var tests = feature.GetProperty("tests").EnumerateArray().Select(value => value.GetString()!).ToList();
            Assert.NotEmpty(evidence);
            if (status == "implemented")
                Assert.NotEmpty(tests);

            foreach (var relative in evidence.Concat(tests))
            {
                Assert.False(Path.IsPathRooted(relative), $"{id}: registry paths must be repo-relative: {relative}");
                var fullPath = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(fullPath), $"{id} references missing file: {relative}");
            }
        }

        foreach (var required in new[] { "almanac", "store", "wallnut_bowling", "whack_a_zombie", "coins", "cn_v2" })
            Assert.Contains(required, ids);
    }

    private static void AssertActorSet(
        IReadOnlyList<ActorDefinition> source, JsonElement committed, int expectedImplemented, int expectedTotal)
    {
        var implemented = source.Where(actor => actor.Status == ActorImplementationStatus.Implemented).Select(actor => actor.Id).ToArray();
        var dataOnly = source.Where(actor => actor.Status == ActorImplementationStatus.DataOnly).Select(actor => actor.Id).ToArray();
        var committedImplemented = committed.GetProperty("implementedIds").EnumerateArray().Select(value => value.GetString()!).ToArray();
        var committedDataOnly = committed.GetProperty("dataOnlyIds").EnumerateArray().Select(value => value.GetString()!).ToArray();

        Assert.Equal(source.Count, committed.GetProperty("total").GetInt32());
        Assert.Equal(implemented.Length, committed.GetProperty("implemented").GetInt32());
        Assert.Equal(dataOnly.Length, committed.GetProperty("dataOnly").GetInt32());
        Assert.Equal(expectedTotal, source.Count);
        Assert.Equal(expectedImplemented, implemented.Length);
        Assert.Equal(source.Count, implemented.Length + dataOnly.Length);
        Assert.Equal(implemented, committedImplemented);
        Assert.Equal(dataOnly, committedDataOnly);
    }

    private static CapabilityReport BuildReport(string root)
    {
        var data = GameDataLoader.LoadEmbedded();
        var actors = ActorCatalog.LoadEmbedded();
        var registryJson = File.ReadAllText(Path.Combine(root, CapabilityReportBuilder.RegistryRelativePath));
        return CapabilityReportBuilder.Build(data, actors, registryJson, root);
    }

    private static string FindRepoRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "PVZGodotZP.sln")) &&
                    Directory.Exists(Path.Combine(directory.FullName, "src", "Data", "Levels")))
                    return directory.FullName;
            }
        }
        throw new InvalidOperationException("cannot find the PVZGodotZP repository root for CapabilityReportTests.");
    }
}
