using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r141 W4 4-9 v3 migration (fog left4, 20 waves flags 9/19, BALLOON+POGO, note4 reward).</summary>
public class World4Level49R141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level49_V3Migration_RoutedFogLeft4_20Waves_ZombieNote4Reward()
    {
        var data = Data;
        var def = data.GetLevel(39).Definition;
        Assert.Equal("4-9", def.Id);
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
        Assert.Equal(20, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(20, plan.Waves.Points.Budgets.Count);

        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "BALLOON_ZOMBIE", "POGO_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(32, def.SeedBank.Chooser!.Pool.Count);
        Assert.Contains("STARFRUIT", def.SeedBank.Chooser.Pool);
        Assert.Contains("PUMPKIN", def.SeedBank.Chooser.Pool);
        Assert.Contains("MAGNET_SHROOM", def.SeedBank.Chooser.Pool);
        Assert.Equal("note", def.Reward!.EffectiveKind);
        Assert.Equal("note4", def.Reward.NoteId);
        Assert.Equal("ZombieNote4.png", def.Reward.NoteTextTexture);
        Assert.Equal("4-10", def.NextLevel);
    }

    [Fact]
    public void Level49_PresentationAndIntro_BackyardBackground4_StreetBalloonPogo()
    {
        var data = Data;
        var def = data.GetLevel(39).Definition;
        Assert.Equal("PLAYERS_BACKYARD", def.Intro!.HouseLabel!.TextKey);
        Assert.Equal("background4.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background4.jpg", def.Presentation!.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_03", "Z_17", "Z_19" }, def.Intro.StreetZombies!.Types!.ToArray());
        Assert.Equal(10, def.Intro.StreetZombies.Capacity);
        Assert.NotNull(def.Lawn);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("fog_rigormormist", def.Music.Track);
        Assert.Equal(2.184127, def.Music.LoopOffsetSeconds, 6);
    }
}
