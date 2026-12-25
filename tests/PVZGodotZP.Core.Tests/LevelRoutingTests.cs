using System.Text.Json.Nodes;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class LevelRoutingTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Baseline_FirstTwentyRoute_Final510AndLegacyStayPending()
    {
        var data = Data;

        // r116: playable range 1-1..2-10 + 3-1..3-10 (ordinals 1..30). Each v3 level must explicitly
        // declare the generic capabilities.levelScene=true; schemaVersion alone is not enough.
        for (var index = 1; index <= 30; index++)
        {
            var level = data.GetLevel(index);
            Assert.Equal(3, level.Definition.SchemaVersion);
            Assert.True(level.Definition.Capabilities?.LevelScene == true,
                $"{level.Id} must explicitly declare capabilities.levelScene=true");
            Assert.True(LevelSceneRoute.IsImplemented(level.Definition, data),
                $"v3 level {level.Id} with LevelScene capability must route");
            Assert.False(LevelSceneRoute.IsPendingMigration(level.Definition, data));
            Assert.Null(LevelSceneRoute.GetUnsupportedReason(level.Definition, data));
        }

        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(1).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(2).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("1-2", data));
        Assert.True(LevelSceneRoute.IsImplemented("1-3", data));
        Assert.False(LevelSceneRoute.IsPendingMigration("1-1", data));
        Assert.False(LevelSceneRoute.IsPendingMigration("1-3", data));
        Assert.False(LevelSceneRoute.IsPendingMigration("1-4", data));
        Assert.True(LevelSceneRoute.IsImplemented("2-10", data));
        Assert.Equal(47, data.Levels.Count(level => LevelSceneRoute.IsImplemented(level.Definition, data))); // W5 M7: 5-7 newly routed

        // R93 W5 M2: 4-10, 5-1 and 5-2 are v3 routed; 5-3..5-9 are still legacy v2 pending, and
        // 5-10 has v3 metadata but no executable capability.
        var pool = data.GetLevel(21);
        Assert.Equal("3-1", pool.Id);
        Assert.True(pool.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-1", data));
        var squash = data.GetLevel(22);
        Assert.Equal("3-2", squash.Id);
        Assert.Equal(3, squash.Definition.SchemaVersion);
        Assert.True(squash.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-2", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(squash.Definition, data));
        var three = data.GetLevel(23);
        Assert.Equal("3-3", three.Id);
        Assert.Equal(3, three.Definition.SchemaVersion);
        Assert.True(three.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-3", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(three.Definition, data));
        var tangle = data.GetLevel(24);
        Assert.Equal("3-4", tangle.Id);
        Assert.Equal(3, tangle.Definition.SchemaVersion);
        Assert.True(tangle.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-4", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(tangle.Definition, data));
        var jalapeno = data.GetLevel(25);
        Assert.Equal("3-5", jalapeno.Id);
        Assert.Equal(3, jalapeno.Definition.SchemaVersion);
        Assert.True(jalapeno.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-5", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(jalapeno.Definition, data));
        var vehicle = data.GetLevel(26);
        Assert.Equal("3-6", vehicle.Id);
        Assert.Equal(3, vehicle.Definition.SchemaVersion);
        Assert.True(vehicle.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-6", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(vehicle.Definition, data));
        var spikeweed = data.GetLevel(27);
        Assert.Equal("3-7", spikeweed.Id);
        Assert.Equal(3, spikeweed.Definition.SchemaVersion);
        Assert.True(spikeweed.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-7", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(spikeweed.Definition, data));
        var dolphin = data.GetLevel(28);
        Assert.Equal("3-8", dolphin.Id);
        Assert.Equal(3, dolphin.Definition.SchemaVersion);
        Assert.True(dolphin.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(dolphin.Definition, data));
        var tallnut = data.GetLevel(29);
        Assert.Equal("3-9", tallnut.Id);
        Assert.Equal(3, tallnut.Definition.SchemaVersion);
        Assert.True(tallnut.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(tallnut.Definition, data));
        var seashroomLevel = data.GetLevel(30);
        Assert.Equal("3-10", seashroomLevel.Id);
        Assert.Equal(3, seashroomLevel.Definition.SchemaVersion);
        Assert.True(seashroomLevel.Definition.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(seashroomLevel.Definition, data));
        for (var index = 48; index <= 49; index++)
        {
            if (index == 35) continue; // v2 pending after M3 starts at 5-4 (index 44); 5-3 is now v3 routed.
            var level = data.GetLevel(index);
            Assert.Equal(2, level.Definition.SchemaVersion);
            Assert.False(LevelSceneRoute.IsImplemented(level.Definition, data), $"v2 level {level.Id} must stay pending");
            Assert.True(LevelSceneRoute.IsPendingMigration(level.Definition, data));
            var reason = LevelSceneRoute.GetUnsupportedReason(level.Definition, data);
            Assert.NotNull(reason);
            Assert.Contains("schemaVersion 2", reason, StringComparison.Ordinal);
        }
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-2", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-3", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-4", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-5", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-6", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-7", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-8", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-9", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-10", data));
        Assert.True(LevelSceneRoute.IsImplemented("5-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("5-2", data)); // R93
        Assert.True(LevelSceneRoute.IsImplemented("5-3", data)); // W5 M3 opened
        Assert.True(LevelSceneRoute.IsImplemented("5-4", data)); // W5 M4 opened
        Assert.True(LevelSceneRoute.IsImplemented("5-5", data)); // W5 M5 opened
        Assert.True(LevelSceneRoute.IsImplemented("5-6", data)); // W5 M6 opened
        Assert.True(LevelSceneRoute.IsImplemented("5-7", data)); // W5 M7 opened
        Assert.False(LevelSceneRoute.IsImplemented("5-8", data));
        Assert.False(LevelSceneRoute.IsImplemented("5-9", data));

        // 5-10 carries v3 completion.finishesAdventure metadata but NOT the LevelScene runtime
        // capability (M7 Roof/Boss is unfinished). schemaVersion and capability are separate:
        // the data still loads/interprets for validation and settlement, but real startup is pending.
        var final = data.GetLevel(50);
        Assert.Equal("5-10", final.Id);
        Assert.Equal(3, final.Definition.SchemaVersion);
        Assert.True(final.Definition.Capabilities is { LevelScene: false });
        Assert.True(final.Definition.Completion?.FinishesAdventure == true);
        Assert.False(LevelSceneRoute.IsImplemented(final.Definition, data));
        Assert.True(LevelSceneRoute.IsPendingMigration(final.Definition, data));
        Assert.False(LevelSceneRoute.IsImplemented("5-10", data));
        var finalReason = LevelSceneRoute.GetUnsupportedReason(final.Definition, data);
        Assert.NotNull(finalReason);
        Assert.Contains("capabilities.levelScene", finalReason, StringComparison.Ordinal);
        Assert.DoesNotContain("cannot be interpreted", finalReason, StringComparison.OrdinalIgnoreCase);
        var finalPlan = LevelInterpreter.Interpret(final.Definition, data);
        Assert.Equal(50, finalPlan.Index);
        Assert.Equal("5-10", finalPlan.Id);

        Assert.False(LevelSceneRoute.IsImplemented("no-such-level", data));
        Assert.False(LevelSceneRoute.IsImplemented((LevelDefinition?)null, data));
    }

    [Fact]
    public void SyntheticV3Level_WithNewIdAndIndex_RoutesWithoutAnyAllowlistEdit()
    {
        using var temp = new TempDirectory();
        var json = LevelJsonTestHelper.DefaultV3Level(index: 137, id: "synthetic-v3-route", area: 9, sub: 1);
        var path = LevelJsonTestHelper.WriteFile(json, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var level = Assert.Single(data.Levels, candidate => candidate.Id == "synthetic-v3-route");

        Assert.Equal(137, level.Index);
        Assert.Equal(3, level.Definition.SchemaVersion);
        Assert.True(level.Definition.Capabilities?.LevelScene == true);
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(level.Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented(level.Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("synthetic-v3-route", data));
        Assert.False(LevelSceneRoute.IsPendingMigration(level.Definition, data));
    }

    [Fact]
    public void SyntheticV3Level_WithoutCapability_StaysPendingWhileMetadataAndInterpreterWork()
    {
        using var temp = new TempDirectory();
        var json = LevelJsonTestHelper.DefaultV3Level(index: 140, id: "synthetic-v3-metadata-only", area: 9, sub: 4);
        Assert.True(json.Remove("capabilities"));
        json["completion"] = new JsonObject { ["finishesAdventure"] = true };
        var path = LevelJsonTestHelper.WriteFile(json, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var level = Assert.Single(data.Levels, candidate => candidate.Id == "synthetic-v3-metadata-only");

        Assert.Equal(3, level.Definition.SchemaVersion);
        Assert.Null(level.Definition.Capabilities);
        Assert.True(level.Definition.Completion?.FinishesAdventure == true);
        var plan = LevelInterpreter.Interpret(level.Definition, data);
        Assert.Equal(140, plan.Index);
        Assert.False(LevelSceneRoute.IsImplemented(level.Definition, data));
        Assert.True(LevelSceneRoute.IsPendingMigration("synthetic-v3-metadata-only", data));
        var reason = LevelSceneRoute.GetUnsupportedReason(level.Definition, data);
        Assert.NotNull(reason);
        Assert.Contains("capabilities.levelScene", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void SyntheticV3Level_WithCapabilityExplicitlyFalse_StaysPending()
    {
        using var temp = new TempDirectory();
        var json = LevelJsonTestHelper.DefaultV3Level(index: 141, id: "synthetic-v3-disabled", area: 9, sub: 5);
        json["capabilities"] = new JsonObject { ["levelScene"] = false };
        var path = LevelJsonTestHelper.WriteFile(json, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var level = Assert.Single(data.Levels, candidate => candidate.Id == "synthetic-v3-disabled");

        Assert.True(level.Definition.Capabilities is { LevelScene: false });
        Assert.False(LevelSceneRoute.IsImplemented(level.Definition, data));
        var reason = LevelSceneRoute.GetUnsupportedReason(level.Definition, data);
        Assert.NotNull(reason);
        Assert.Contains("capabilities.levelScene", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void SyntheticV2Level_WithNewId_LoadsButNeverRoutes()
    {
        using var temp = new TempDirectory();
        var json = LevelJsonTestHelper.DefaultLevel(index: 138, id: "synthetic-v2-pending", area: 9, sub: 2);
        var path = LevelJsonTestHelper.WriteFile(json, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var level = Assert.Single(data.Levels, candidate => candidate.Id == "synthetic-v2-pending");

        Assert.Equal(2, level.Definition.SchemaVersion);
        Assert.False(LevelSceneRoute.IsImplemented(level.Definition, data));
        Assert.True(LevelSceneRoute.IsPendingMigration("synthetic-v2-pending", data));
        var reason = LevelSceneRoute.GetUnsupportedReason(level.Definition, data);
        Assert.NotNull(reason);
        Assert.Contains("schemaVersion 2", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Capabilities_RequireSchemaV3()
    {
        using var temp = new TempDirectory();
        var json = LevelJsonTestHelper.DefaultLevel(index: 143, id: "synthetic-v2-capability", area: 9, sub: 7);
        json["capabilities"] = new JsonObject { ["levelScene"] = true };
        var path = LevelJsonTestHelper.WriteFile(json, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));
        Assert.Contains(exception.Problems, problem =>
            problem.Path == "$.capabilities" &&
            problem.Message.Contains("requires schemaVersion >= 3", StringComparison.Ordinal));
    }

    [Fact]
    public void SyntheticV3Level_WithUnimplementedHandler_IsPending()
    {
        using var temp = new TempDirectory();
        var json = LevelJsonTestHelper.DefaultV3Level(index: 139, id: "synthetic-tutorial-v3", area: 9, sub: 3);
        json["handler"] = "tutorial"; // declared in LevelVocab, but LevelScene implements no tutorial runtime
        var path = LevelJsonTestHelper.WriteFile(json, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var level = Assert.Single(data.Levels, candidate => candidate.Id == "synthetic-tutorial-v3");

        Assert.Equal("tutorial", level.Definition.HandlerId);
        Assert.False(LevelSceneRoute.IsImplemented(level.Definition, data));
        var reason = LevelSceneRoute.GetUnsupportedReason(level.Definition, data);
        Assert.NotNull(reason);
        Assert.Contains("handler 'tutorial'", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void V3Level_ThatInterpreterCannotCompile_IsNotRouted()
    {
        var data = Data;
        var definition = data.GetLevel(1).Definition;
        definition.SeedBank.Seeds.Add("NO_SUCH_PLANT_R22");

        Assert.False(LevelSceneRoute.IsImplemented(definition, data));
        var reason = LevelSceneRoute.GetUnsupportedReason(definition, data);
        Assert.NotNull(reason);
        Assert.Contains("interpret", reason, StringComparison.OrdinalIgnoreCase);
    }
}
