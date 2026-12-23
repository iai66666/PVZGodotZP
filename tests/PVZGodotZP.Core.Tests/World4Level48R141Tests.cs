using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r141 W4 4-8 v3 migration (fog left4, 10 waves flag9, POGO first intro, MAGNET_SHROOM reward).</summary>
public class World4Level48R141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level48_V3Migration_RoutedFogLeft4_10Waves_PogoFirst_MagnetReward()
    {
        var data = Data;
        var def = data.GetLevel(38).Definition;
        Assert.Equal("4-8", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(def, data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));

        Assert.Equal("fog", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(4, def.Fog!.LeftColumn);
        Assert.True(def.Fog.Enabled);
        Assert.Equal(3, def.PoolRise!.Count);
        Assert.Null(def.Dave);
        Assert.Equal(10, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(new[] { 9 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(10, plan.Waves.Points.Budgets.Count);

        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POGO_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("POGO_ZOMBIE", def.Waves.Points.Budgets[5].IntroZombie);
        Assert.Contains("POGO_ZOMBIE", def.Waves.Points.Budgets[5].ForcedZombies);
        Assert.All(def.Waves.Points.Budgets.Take(5), b => Assert.Null(b.IntroZombie));

        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(31, def.SeedBank.Chooser!.Pool.Count);
        Assert.Contains("STARFRUIT", def.SeedBank.Chooser.Pool);
        Assert.Contains("PUMPKIN", def.SeedBank.Chooser.Pool);
        Assert.DoesNotContain("MAGNET_SHROOM", def.SeedBank.Chooser.Pool);
        Assert.Equal("MAGNET_SHROOM", def.Reward!.Seeds!.Single());
        Assert.Equal("4-9", def.NextLevel);
    }

    [Fact]
    public void Level48_PresentationAndIntro_BackyardBackground4_StreetIncludesPogo()
    {
        var data = Data;
        var def = data.GetLevel(38).Definition;
        Assert.Equal("PLAYERS_BACKYARD", def.Intro!.HouseLabel!.TextKey);
        Assert.Equal("background4.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background4.jpg", def.Presentation!.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_19" }, def.Intro.StreetZombies!.Types!.ToArray());
        Assert.Equal(10, def.Intro.StreetZombies.Capacity);
        Assert.NotNull(def.Lawn);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("fog_rigormormist", def.Music.Track);
        Assert.Equal(2.184127, def.Music.LoopOffsetSeconds, 6);
    }
}
