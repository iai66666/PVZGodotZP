using System;
using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r141 W4 4-1 v3 migration. Source references: docs/WORLD4_SCOPE.md §4.1 and
/// docs/WORLD4_EVIDENCE_RESOLUTION.md (I/J/K); all changed fields are sourced from legacy
/// 4-1 budgets plus original Board/CutScene facts, not inferred from another level.
/// </summary>
public class World4Level41R141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level41_V3Migration_IsExplicitRoutedFogWithSourceFields()
    {
        var data = Data;
        var def = data.GetLevel(31).Definition;
        Assert.Equal("4-1", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(def, data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));

        Assert.Equal("fog", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows!.ToArray());
        Assert.NotNull(def.Fog);
        Assert.True(def.Fog!.Enabled);
        Assert.Equal(6, def.Fog.LeftColumn);
        Assert.Null(def.Fog.RollInTick);
        Assert.Null(def.Fog.FogTimeTicks);
        Assert.Equal(2, def.PoolRise!.Count);

        Assert.Equal(50, def.StartingSun);
        Assert.True(def.CoinDropEnabled);
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(6, def.SeedBank.Chooser!.Required);
        Assert.Equal(25, def.SeedBank.Chooser.Pool.Count);
        Assert.Contains("SEA_SHROOM", def.SeedBank.Chooser.Pool);
        Assert.DoesNotContain("PLANTERN", def.SeedBank.Chooser.Pool);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE" }, def.AllowedZombies.ToArray());

        Assert.Equal(10, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        Assert.Equal(1800, def.FirstCountdownReplay);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(new[] { 9 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(10, plan.Waves.Points.Budgets.Count);
        Assert.Equal(0, plan.Waves.Points.Budgets[5].SpendBudget);
        Assert.Single(plan.Waves.Points.Budgets[5].ForcedZombieTypeIndices);
        Assert.Equal(6, plan.Waves.Points.Budgets[9].ForcedZombieTypeIndices.Count);
        Assert.Single(plan.Waves.Points.Budgets[9].MissingZombieTypeIndices);
    }

    [Fact]
    public void Level41_PresentationAndIntro_MatchOldBackyardFogSource()
    {
        var data = Data;
        var def = data.GetLevel(31).Definition;
        Assert.Equal("PLAYERS_BACKYARD", def.Intro!.HouseLabel!.TextKey);
        Assert.Equal("background4.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal("background4.jpg", def.Presentation!.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.True(def.Presentation.ShowShovel);
        Assert.NotNull(def.Intro.Camera);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_16" }, def.Intro.StreetZombies!.Types!.ToArray());
        Assert.Equal(10, def.Intro.StreetZombies.Capacity);
        Assert.NotNull(def.Lawn);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.NotNull(def.ReadySetPlant);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.NotNull(def.Intro.StreetZombies.HideTracks);
        Assert.Equal(0, def.Background.CameraX);

        Assert.Equal("PLANTERN", def.Reward!.EffectiveSeedId);
        Assert.Equal("PLANTERN", def.Reward.Seeds!.Single());
        Assert.Equal("4-2", def.NextLevel);
    }

    [Fact]
    public void Level41_FirstTimeDave801_IsOnlyFirstAdventureVariant_NoOtherVariant()
    {
        var data = Data;
        var def = data.GetLevel(31).Definition;
        var v = Assert.Single(def.Dave!.Variants);
        Assert.Equal(801, v.StartKey);
        Assert.Equal("first-801", v.Id);
        Assert.True(v.When?.FirstAdventure == true);
        Assert.Empty(v.Hooks);
    }

    [Fact]
    public void Level41_MusicIsFogRigormormist_WithSourceOrder125LoopOffset()
    {
        var data = Data;
        var def = data.GetLevel(31).Definition;
        Assert.Equal("fog_rigormormist", def.Music.Track);
        Assert.Equal(2.184127, def.Music.LoopOffsetSeconds, 6);
    }
}
