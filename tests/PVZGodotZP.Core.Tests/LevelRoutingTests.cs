using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class LevelRoutingTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Baseline_FirstTwentyAndFinal510Route_LegacyV2StaysPending()
    {
        var data = Data;
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(1).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(2).Definition, data));
        Assert.False(LevelSceneRoute.IsPendingMigration("1-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("1-2", data));
        Assert.True(LevelSceneRoute.IsImplemented("1-3", data));
        Assert.True(LevelSceneRoute.IsImplemented("1-4", data));
        Assert.False(LevelSceneRoute.IsPendingMigration("1-3", data));
        Assert.False(LevelSceneRoute.IsPendingMigration("1-4", data));
        for (var index = 5; index <= 10; index++)
        {
            var migrated = data.GetLevel(index).Definition;
            Assert.Equal(3, migrated.SchemaVersion);
            Assert.True(LevelSceneRoute.IsImplemented(migrated, data), $"v3 level {migrated.Id} must route");
            Assert.False(LevelSceneRoute.IsPendingMigration(migrated, data));
        }

        for (var index = 11; index <= 20; index++)
        {
            var level = data.GetLevel(index);
            Assert.Equal(3, level.Definition.SchemaVersion);
            Assert.True(LevelSceneRoute.IsImplemented(level.Definition, data), $"v3 level {level.Id} must route");
            Assert.False(LevelSceneRoute.IsPendingMigration(level.Definition, data));
        }

        for (var index = 21; index <= 49; index++)
        {
            var level = data.GetLevel(index);
            Assert.Equal(2, level.Definition.SchemaVersion);
            Assert.False(LevelSceneRoute.IsImplemented(level.Definition, data), $"v2 level {level.Id} must stay pending");
            Assert.True(LevelSceneRoute.IsPendingMigration(level.Definition, data));
            var reason = LevelSceneRoute.GetUnsupportedReason(level.Definition, data);
            Assert.NotNull(reason);
            Assert.Contains("schemaVersion 2", reason, StringComparison.Ordinal);
        }

        // 5-10 (ordinal 50) is bumped to v3 only to carry completion.finishesAdventure;
        // the other legacy levels above stay v2 and unrouted.
        var final = data.GetLevel(50);
        Assert.Equal("5-10", final.Id);
        Assert.Equal(3, final.Definition.SchemaVersion);
        Assert.True(LevelSceneRoute.IsImplemented(final.Definition, data), "v3 final level 5-10 must route");
        Assert.False(LevelSceneRoute.IsPendingMigration(final.Definition, data));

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
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(level.Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented(level.Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("synthetic-v3-route", data));
        Assert.False(LevelSceneRoute.IsPendingMigration(level.Definition, data));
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
