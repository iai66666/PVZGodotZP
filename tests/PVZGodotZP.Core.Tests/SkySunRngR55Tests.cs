using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r55 F-02: Board::Initialize's initial sky-sun countdown RNG draw is gated by the
/// original StageIsNight background set (night/fog), independently of whether the
/// runtime may actually spawn sky suns (UsesSkySun / Plan.SkySunEnabled + board mode).
/// Pure data/interpreter tests; real LevelScene/LevelRuntime evidence is produced by
/// src/Dev/SkySunRngR55Probe.cs and NightTerrainR54Probe.cs.
/// </summary>
public class SkySunRngR55Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Theory]
    [InlineData(1, "1-1")]   // day
    [InlineData(11, "2-1")]  // night
    [InlineData(21, "3-1")]  // pool
    [InlineData(31, "4-1")]  // fog
    [InlineData(41, "5-1")]  // roof
    public void TerrainDefaults_MatchOriginalStageIsNightSkipTable(int index, string expectedId)
    {
        var data = Data;
        var definition = data.GetLevel(index).Definition;
        Assert.Equal(expectedId, definition.Id);
        Assert.Null(definition.RollInitialSkySun);

        var plan = LevelInterpreter.Interpret(definition, data);
        // Local binary 0x40B184..0x40B1BB skips exactly the StageIsNight backgrounds
        // {night, fog, boss, mushroom garden, zombiquarium}; project terrain has night/fog.
        var nightLike = definition.Terrain.Kind is "night" or "fog";
        Assert.Equal(!nightLike, plan.SkySunEnabled);
        Assert.Equal(!nightLike, plan.RollsInitialSkySun);
    }

    [Fact]
    public void EmbeddedDayBowlingAndConveyor_KeepInitialCountdownRoll()
    {
        var data = Data;

        var bowling = LevelInterpreter.Interpret(data.GetLevel(5).Definition, data); // 1-5
        Assert.Equal("1-5", bowling.Id);
        Assert.Equal(TerrainKind.Day, bowling.Terrain);
        Assert.Equal("wallnut_bowling", bowling.MinigameMode);
        Assert.True(bowling.RollsInitialSkySun);
        Assert.True(bowling.SkySunEnabled); // mode (not this generic flag) suppresses actual spawns

        var conveyor = LevelInterpreter.Interpret(data.GetLevel(10).Definition, data); // 1-10
        Assert.Equal("1-10", conveyor.Id);
        Assert.Equal(TerrainKind.Day, conveyor.Terrain);
        Assert.Equal(CardSelectionMode.Conveyor, conveyor.CardSelection);
        Assert.True(conveyor.RollsInitialSkySun);
        Assert.True(conveyor.SkySunEnabled); // conveyor suppresses actual spawns at runtime
    }

    [Fact]
    public void EmbeddedNightLevels_DoNotRollInitialSkySunCountdown()
    {
        var data = Data;
        for (var index = 11; index <= 20; index++)
        {
            var definition = data.GetLevel(index).Definition;
            Assert.Equal("night", definition.Terrain.Kind);
            var plan = LevelInterpreter.Interpret(definition, data);
            Assert.False(plan.RollsInitialSkySun, $"{plan.Id} must not draw initial sky sun RNG");
            Assert.False(plan.SkySunEnabled, $"{plan.Id} must not spawn sky suns");
        }
    }

    [Fact]
    public void InitialRoll_AndActualSpawn_AreIndependentGenericDataOverrides()
    {
        var data = Data;
        var day = data.GetLevel(1).Definition;
        day.RollInitialSkySun = null;
        day.SkySunEnabled = false;
        var plan = LevelInterpreter.Interpret(day, data);
        Assert.False(plan.SkySunEnabled);
        Assert.True(plan.RollsInitialSkySun); // disabling spawn on a day stage must not delete the draw

        day.SkySunEnabled = true;
        day.RollInitialSkySun = false;
        plan = LevelInterpreter.Interpret(day, data);
        Assert.True(plan.SkySunEnabled);
        Assert.False(plan.RollsInitialSkySun); // explicit independent RNG opt-out

        var night = data.GetLevel(11).Definition;
        night.SkySunEnabled = null;
        night.RollInitialSkySun = null;
        plan = LevelInterpreter.Interpret(night, data);
        Assert.False(plan.SkySunEnabled);
        Assert.False(plan.RollsInitialSkySun);

        night.RollInitialSkySun = true; // RNG-only override on night: draw but never generate
        plan = LevelInterpreter.Interpret(night, data);
        Assert.False(plan.SkySunEnabled);
        Assert.True(plan.RollsInitialSkySun);

        night.RollInitialSkySun = null;
        night.SkySunEnabled = true; // explicit night spawn override also gets a valid initial countdown
        plan = LevelInterpreter.Interpret(night, data);
        Assert.True(plan.SkySunEnabled);
        Assert.True(plan.RollsInitialSkySun);
    }

    [Fact]
    public void AllEmbeddedLevels_DefaultInitialRollFollowsTerrainOnly()
    {
        var data = Data;
        foreach (var level in data.Levels)
        {
            var plan = LevelInterpreter.Interpret(level.Definition, data);
            var nightLike = level.Definition.Terrain.Kind is "night" or "fog";
            Assert.Equal(!nightLike, plan.RollsInitialSkySun);
            Assert.Equal(!nightLike, plan.SkySunEnabled);
        }
    }
}
