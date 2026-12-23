using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r141 W4 4-2 v3 migration (3-2 v3 template + legacy 4-2 budgets).</summary>
public class World4Level42R141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level42_V3Migration_RoutedFogLeft5_NoDave_20Waves()
    {
        var data = Data;
        var def = data.GetLevel(32).Definition;
        Assert.Equal("4-2", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(def, data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));

        Assert.Equal("fog", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows!.ToArray());
        Assert.Equal(5, def.Fog!.LeftColumn);
        Assert.True(def.Fog.Enabled);
        Assert.Null(def.Fog.RollInTick);
        Assert.Equal(2, def.PoolRise!.Count);
        Assert.Null(def.Dave); // 4-2 has no Dave dialogue (StartLevelIntro 778-789)
        Assert.Equal(20, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        Assert.Equal(1800, def.FirstCountdownReplay);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(20, plan.Waves.Points.Budgets.Count);

        Assert.Equal(50, def.StartingSun);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(6, def.SeedBank.Chooser!.Required);
        Assert.Equal(26, def.SeedBank.Chooser.Pool.Count);
        Assert.Contains("PLANTERN", def.SeedBank.Chooser.Pool);
        Assert.DoesNotContain("CACTUS", def.SeedBank.Chooser.Pool);
        Assert.Equal("CACTUS", def.Reward!.Seeds!.Single());
        Assert.Equal("4-3", def.NextLevel);
    }

    [Fact]
    public void Level42_PresentationAndIntro_BackyardBackground4_StreetTypesAndNoDave()
    {
        var data = Data;
        var def = data.GetLevel(32).Definition;
        Assert.Equal("PLAYERS_BACKYARD", def.Intro!.HouseLabel!.TextKey);
        Assert.Equal("background4.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background4.jpg", def.Presentation!.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_08", "Z_16" }, def.Intro.StreetZombies!.Types!.ToArray());
        Assert.Equal(10, def.Intro.StreetZombies.Capacity);
        Assert.NotNull(def.Lawn);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("fog_rigormormist", def.Music.Track);
        Assert.Equal(2.184127, def.Music.LoopOffsetSeconds, 6);
    }
}
