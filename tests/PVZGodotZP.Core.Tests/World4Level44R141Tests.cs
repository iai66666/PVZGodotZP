using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r141 W4 4-4 v3 migration; Taco reward carries kind=taco (no seeds) and 4-4→4-5 chain.</summary>
public class World4Level44R141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level44_V3Migration_RoutedFogLeft5_20Waves_TacoReward()
    {
        var data = Data;
        var def = data.GetLevel(34).Definition;
        Assert.Equal("4-4", def.Id);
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
        Assert.Equal(20, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(20, plan.Waves.Points.Budgets.Count);

        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "DOLPHIN_RIDER_ZOMBIE", "BALLOON_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(28, def.SeedBank.Chooser!.Pool.Count);
        Assert.Contains("BLOVER", def.SeedBank.Chooser.Pool);
        Assert.Equal("4-5", def.NextLevel);

        var reward = def.Reward!;
        Assert.Equal("taco", reward.Kind);
        Assert.Empty(reward.Seeds);
        Assert.Equal("openStore", reward.EffectiveAwardAction);
        Assert.Equal(601, reward.EffectiveAwardStoreIntro);
        Assert.Equal("FOUND_TACO", reward.EffectiveAwardTitleKey);
        Assert.Equal("Taco.png", reward.EffectiveAwardArt);
        Assert.Equal(160f, reward.EffectiveAwardArtY);
        Assert.Equal("CONTINUE_BUTTON", reward.EffectiveAwardButtonLabelKey);
    }

    [Fact]
    public void Level44_Presentation_BackyardBackground4_StreetBalloonAndDolphin_NoDave()
    {
        var data = Data;
        var def = data.GetLevel(34).Definition;
        Assert.Equal("PLAYERS_BACKYARD", def.Intro!.HouseLabel!.TextKey);
        Assert.Equal("background4.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background4.jpg", def.Presentation!.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_15", "Z_17" }, def.Intro.StreetZombies!.Types!.ToArray());
        Assert.Equal(10, def.Intro.StreetZombies.Capacity);
        Assert.NotNull(def.Lawn);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("fog_rigormormist", def.Music.Track);
        Assert.Equal(2.184127, def.Music.LoopOffsetSeconds, 6);
    }
}
