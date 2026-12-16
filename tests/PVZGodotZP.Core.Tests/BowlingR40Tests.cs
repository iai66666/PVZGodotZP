using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r40 source-r40-ui §3: Wall-nut Bowling data contract. Nothing here reads a level id at
/// runtime: the runtime consults mode id + these generic data fields.
/// </summary>
public class BowlingR40Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level15_MusicStripeReadyAndMode_AreR40SourceTruth()
    {
        var level = Data.GetLevel(5).Definition;
        Assert.True(level.IsMinigame);
        Assert.Equal("wallnut_bowling", level.MinigameMode);
        // Battle tune = MUSIC_TUNE_MINIGAME_LOONBOON (tune 10, mainmusic order 0xA6) rendered
        // as a loop-only OGG "loonboon" (loop offset 0).
        Assert.Equal("loonboon", level.Music.Track);
        Assert.Equal(0d, level.Music.LoopOffsetSeconds);
        // Product r52: teaching is omitted globally, so 1-5 no longer selects the retaught
        // Dave theme (tune 7) for its preview. It uses the ordinary chooseyourseeds preview
        // (from start, loop 3.598844) while the Loonboon battle tune above stays unchanged.
        // ReadySetPlant=true and the 6550/150 preview fade data are also retained.
        Assert.Equal("chooseyourseeds", level.Intro!.Music!.Track);
        Assert.True(level.Intro.Music.FromStart);
        Assert.Equal(3.598844, level.Intro.Music.LoopOffsetSeconds, 6);
        Assert.Equal(6550, level.Intro.Music.FadeOutStartTick);
        Assert.Equal(150, level.Intro.Music.FadeOutTicks);
        Assert.True(level.ReadySetPlant is { Enabled: true, DurationTicks: 1830 });
        var bowling = Assert.IsType<LevelWallnutBowlingDefinition>(level.WallnutBowling);
        Assert.True(bowling.ShowStripe);
        // mShowBowlingLine is set by CutScene::StartLevelIntro for this adventure entry.
        Assert.True(bowling.ShowStripeFromIntro);
        Assert.Equal(("Wallnut", "_ground"), (bowling.RollReanim, bowling.RollLayer));
        Assert.Equal((12f, 18f), (bowling.MinAnimRate, bowling.MaxAnimRate));
        Assert.Equal(("plantshadow.png", -3f, 51f),
            (bowling.ShadowTexture, bowling.ShadowOffsetX, bowling.ShadowOffsetY));
    }

    [Fact]
    public void OtherLevels_KeepTheirOwnMusicAndReadyData()
    {
        foreach (var index in new[] { 1, 2, 3, 4, 6, 7, 8, 9 })
        {
            var level = Data.GetLevel(index).Definition;
            Assert.True(level.ReadySetPlant is { Enabled: true });
            Assert.Equal("mainmusic", level.Music.Track);
            Assert.Equal("chooseyourseeds", level.Intro!.Music!.Track);
        }

        // 1-10 is the mainline conveyor level: tune11 CONVEYER = mainmusic order 0xD4 (212)
        // rendered as conveyer.ogg; its intro (order 212) plays once and loops from order 213
        // (loopOffset 15.998549 s, measured by loop analysis). Its own Ready/intro data stays.
        var l10 = Data.GetLevel(10).Definition;
        Assert.False(l10.IsMinigame);
        Assert.Equal("conveyor", l10.SeedBank.Mode);
        Assert.Equal("conveyer", l10.Music.Track);
        Assert.Equal(15.998549, l10.Music.LoopOffsetSeconds, 6);
        Assert.True(l10.ReadySetPlant is { Enabled: true });
        Assert.Equal("chooseyourseeds", l10.Intro!.Music!.Track);
    }

    [Fact]
    public void WallnutBowlingDefaults_AreGenericAndIntroStripeIsOptIn()
    {
        var defaults = new LevelWallnutBowlingDefinition();
        Assert.True(defaults.Enabled);
        Assert.True(defaults.ShowStripe);
        Assert.False(defaults.ShowStripeFromIntro);
        Assert.Equal((268, 77), (defaults.StripeX, defaults.StripeY));
        Assert.Equal("Wallnut_bowlingstripe.png", defaults.StripeTexture);
        Assert.Equal(new[] { 0, 1, 2 }, defaults.AllowedColumns);
        Assert.Equal(("Wallnut", "_ground"), (defaults.RollReanim, defaults.RollLayer));
        Assert.Equal((12f, 18f), (defaults.MinAnimRate, defaults.MaxAnimRate));
        Assert.Equal(("plantshadow.png", -3f, 51f),
            (defaults.ShadowTexture, defaults.ShadowOffsetX, defaults.ShadowOffsetY));
    }
}
