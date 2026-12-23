using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r141 W4 4-3 v3 migration; includes the source-corrected BALLOON introduction at wave index 6.</summary>
public class World4Level43R141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level43_V3Migration_RoutedFogLeft5_10Waves_BalloonIntroIndex6()
    {
        var data = Data;
        var def = data.GetLevel(33).Definition;
        Assert.Equal("4-3", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(def, data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));

        Assert.Equal("fog", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(5, def.Fog!.LeftColumn);
        Assert.True(def.Fog.Enabled);
        Assert.Equal(3, def.PoolRise!.Count);
        Assert.Null(def.Dave);
        Assert.Equal(10, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(new[] { 9 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(10, plan.Waves.Points.Budgets.Count);
        var w5 = plan.Waves.Points.Budgets[5];
        Assert.Equal(-1, w5.IntroZombieTypeIndex);
        Assert.Empty(w5.ForcedZombieTypeIndices);
        Assert.Equal(2, w5.SpendBudget);
        Assert.Equal(2, w5.PointsAfterMissing);
        var w6 = plan.Waves.Points.Budgets[6];
        Assert.Equal("BALLOON_ZOMBIE", data.GetZombie(w6.IntroZombieTypeIndex).Id);
        Assert.Single(w6.ForcedZombieTypeIndices);
        Assert.Equal(1, w6.SpendBudget);
        Assert.Equal(1, w6.PointsAfterMissing);
        Assert.Empty(w6.MissingZombieTypeIndices);

        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BALLOON_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(27, def.SeedBank.Chooser!.Pool.Count);
        Assert.Contains("CACTUS", def.SeedBank.Chooser.Pool);
        Assert.DoesNotContain("BLOVER", def.SeedBank.Chooser.Pool);
        Assert.Equal("BLOVER", def.Reward!.Seeds!.Single());
        Assert.Equal("4-4", def.NextLevel);
    }

    [Fact]
    public void Level43_PresentationAndIntro_BackyardBackground4_StreetBalloonNoDave()
    {
        var data = Data;
        var def = data.GetLevel(33).Definition;
        Assert.Equal("PLAYERS_BACKYARD", def.Intro!.HouseLabel!.TextKey);
        Assert.Equal("background4.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background4.jpg", def.Presentation!.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_17" }, def.Intro.StreetZombies!.Types!.ToArray());
        Assert.Equal(10, def.Intro.StreetZombies.Capacity);
        Assert.NotNull(def.Lawn);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("fog_rigormormist", def.Music.Track);
        Assert.Equal(2.184127, def.Music.LoopOffsetSeconds, 6);
    }
}
