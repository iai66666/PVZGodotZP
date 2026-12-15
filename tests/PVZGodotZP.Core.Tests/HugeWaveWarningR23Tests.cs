using System.Text.Json.Nodes;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r23: flag/huge-wave warning text key is generic wave data, not a tutorial or level-id branch.</summary>
public class HugeWaveWarningR23Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void EmbeddedHugeWaveWarningKey_DefaultsToOriginalAdviceHugeWave()
    {
        Assert.Equal("ADVICE_HUGE_WAVE", new LevelHugeWaveDefinition().WarningTextKey);
        var data = Data;
        foreach (var level in data.Levels.Where(level => level.Index <= 10))
        {
            Assert.Equal("ADVICE_HUGE_WAVE", level.Definition.Waves.HugeWave.WarningTextKey);
            var plan = LevelInterpreter.Interpret(level.Definition, data);
            Assert.Equal("ADVICE_HUGE_WAVE", plan.Waves.HugeWaveWarningTextKey);
            Assert.Equal(750, plan.Waves.HugeWaveWarningTicks);
            Assert.Equal(5, plan.Waves.HugeWaveTriggerCountdown);
        }
        Assert.Contains("ADVICE_HUGE_WAVE", data.GetLevel(1).Definition.Waves.HugeWave.WarningTextKey);
        Assert.Contains("ADVICE_HUGE_WAVE", data.GetLevel(2).Definition.Waves.HugeWave.WarningTextKey);
    }

    [Fact]
    public void PointsModeWarningKey_FlowsFromDataThroughInterpreterAndCanBeDisabled()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        var huge = new JsonObject { ["warningTicks"] = 750, ["triggerAtCountdown"] = 5, ["warningTextKey"] = "ADVICE_CUSTOM_WAVE" };
        ((JsonObject)level["waves"]!)["hugeWave"] = huge;
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var definition = data.GetLevel(51).Definition;
        Assert.Equal("ADVICE_CUSTOM_WAVE", definition.Waves.HugeWave.WarningTextKey);
        Assert.Equal("ADVICE_CUSTOM_WAVE", LevelInterpreter.Interpret(definition, data).Waves.HugeWaveWarningTextKey);

        huge["warningTextKey"] = string.Empty;
        File.WriteAllText(path, level.ToJsonString());
        var disabledData = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var disabled = disabledData.GetLevel(51).Definition;
        Assert.Equal(string.Empty, disabled.Waves.HugeWave.WarningTextKey);
        Assert.Equal(string.Empty, LevelInterpreter.Interpret(disabled, disabledData).Waves.HugeWaveWarningTextKey);
    }

    [Fact]
    public void ScriptModeWarningKey_FlowsThroughInterpreter()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["waves"] = new JsonObject
        {
            ["mode"] = "script",
            ["count"] = 1,
            ["firstCountdown"] = 10,
            ["hugeWave"] = new JsonObject
            {
                ["warningTicks"] = 750,
                ["triggerAtCountdown"] = 5,
                ["warningTextKey"] = "ADVICE_HUGE_WAVE",
            },
            ["script"] = new JsonArray(new JsonObject
            {
                ["countdown"] = 10,
                ["flag"] = true,
                ["zombies"] = new JsonArray("ZOMBIE"),
            }),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var definition = data.GetLevel(51).Definition;
        var plan = LevelInterpreter.Interpret(definition, data);
        Assert.Equal("ADVICE_HUGE_WAVE", plan.Waves.HugeWaveWarningTextKey);
        Assert.True(plan.Waves.IsFlagWave(0));
        Assert.True(plan.Waves.IsHugeWave(0));
    }

    [Theory]
    [InlineData("advice_huge_wave")]
    [InlineData("ADVICE HUGE")]
    [InlineData("1BAD_KEY")]
    [InlineData("[ADVICE_HUGE_WAVE]")]
    [InlineData(" ADVICE_HUGE_WAVE")]
    public void InvalidWarningTextKey_IsRejected(string key)
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        ((JsonObject)level["waves"]!)["hugeWave"] = new JsonObject
        {
            ["warningTicks"] = 750,
            ["triggerAtCountdown"] = 5,
            ["warningTextKey"] = key,
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.waves.hugeWave.warningTextKey");
    }

    [Fact]
    public void TooLongWarningTextKey_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        ((JsonObject)level["waves"]!)["hugeWave"] = new JsonObject
        {
            ["warningTicks"] = 750,
            ["triggerAtCountdown"] = 5,
            ["warningTextKey"] = "A" + new string('B', 64),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.waves.hugeWave.warningTextKey");
    }
}
