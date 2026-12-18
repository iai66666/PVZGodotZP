using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r109: same-wave spawn stagger data defaults and snapshot-format compatibility.</summary>
public class WaveStaggerR109Tests
{
    [Fact]
    public void WavesDefinition_DefaultStagger_IsTwentyTicks_AndInterpreterCarriesIt()
    {
        Assert.Equal(20, LevelWavesDefinition.DefaultSpawnStaggerTicks);
        Assert.Equal(20, new LevelWavesDefinition().SpawnStaggerTicks);
        var data = GameDataLoader.LoadEmbedded();
        var plan = LevelInterpreter.Interpret(data.Levels.First(l => l.Id == "1-2"), data);
        Assert.Equal(20, plan.Waves.SpawnStaggerTicks);
        var schedule = new LevelWaveSchedule();
        Assert.Equal(20, schedule.SpawnStaggerTicks);
    }

    [Fact]
    public void WavesDefinition_ZeroStagger_IsAllowed_AndFlowsIntoPlan()
    {
        var data = GameDataLoader.LoadEmbedded();
        var definition = data.Levels.First(l => l.Id == "1-2").Definition;
        var saved = definition.Waves.SpawnStaggerTicks;
        try
        {
            definition.Waves.SpawnStaggerTicks = 0;
            Assert.Equal(0, LevelInterpreter.Interpret(definition, data).Waves.SpawnStaggerTicks);
            definition.Waves.SpawnStaggerTicks = 7;
            Assert.Equal(7, LevelInterpreter.Interpret(definition, data).Waves.SpawnStaggerTicks);
        }
        finally
        {
            definition.Waves.SpawnStaggerTicks = saved;
        }
    }

    [Fact]
    public void Snapshot_WithoutWaveStaggerField_DefaultsToZero_AndZeroIsOmittedFromJson()
    {
        var snapshot = new LevelMidlevelSnapshot
        {
            LevelId = "1-2", Phase = "Battle", TargetTick = 10, Actions = new(),
        };
        Assert.Equal(0, snapshot.WaveSpawnStaggerTicks);
        var legacyJson = LevelMidlevelCodec.Serialize(snapshot);
        Assert.DoesNotContain("WaveSpawnStaggerTicks", legacyJson);
        Assert.True(LevelMidlevelCodec.TryParse(legacyJson, out var parsed, out var error), error);
        Assert.Equal(0, parsed.WaveSpawnStaggerTicks);
    }

    [Fact]
    public void Snapshot_PositiveWaveStagger_RoundTrips_AndNegativeIsInvalid()
    {
        var snapshot = new LevelMidlevelSnapshot
        {
            LevelId = "1-2", Phase = "Battle", TargetTick = 10, Actions = new(),
            WaveSpawnStaggerTicks = 20,
        };
        var json = LevelMidlevelCodec.Serialize(snapshot);
        Assert.Contains("\"WaveSpawnStaggerTicks\":20", json);
        Assert.True(LevelMidlevelCodec.TryParse(json, out var parsed, out var error), error);
        Assert.Equal(20, parsed.WaveSpawnStaggerTicks);
        Assert.True(LevelMidlevelCodec.Validate(parsed, out error), error);
        snapshot.WaveSpawnStaggerTicks = -1;
        Assert.False(LevelMidlevelCodec.Validate(snapshot, out _));
    }
}
