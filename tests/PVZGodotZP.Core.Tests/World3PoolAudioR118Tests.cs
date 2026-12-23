using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r118 pool audio: ordinary 3-x use the Watery Graves (pool daytime) tune, 3-5 uses
/// the original LittleTrouble loonboon and r140 restores 3-10 to the MiniBoss conveyer tune;
/// new pool Foley rows match the local 1.0.0.1051 table.</summary>
public class World3PoolAudioR118Tests
{
    [Fact]
    public void AllTenPoolLevels_RequestWateryGravesPoolMusic_FromLoopStart_WithOriginalIntroAndAwards()
    {
        var data = GameDataLoader.LoadEmbedded();
        for (var i = 21; i <= 30; i++)
        {
            var def = data.GetLevel(i).Definition;
            Assert.Equal($"3-{i - 20}", def.Id);
            // r132: adventure 3-5 is the original LittleTrouble level; its battle tune is the
            // mini-game Loonboon (Music::StartGameMusic 578-580), not Watery Graves.
            // r140: original Music.cpp 581-583: mLevel 10/20/30 (MiniBoss) => MUSIC_TUNE_CONVEYER.
            Assert.Equal(i == 25 ? "loonboon" : i == 30 ? "conveyer" : "waterygraves_pool", def.Music.Track);
            Assert.Equal(i == 30 ? 15.998549d : 0d, def.Music.LoopOffsetSeconds, 6);
            Assert.Equal("chooseyourseeds", def.Intro!.Music!.Track);
            Assert.Equal(3.598844d, def.Intro.Music.LoopOffsetSeconds, 6);
            Assert.Equal(150, def.Intro.Music.FadeOutTicks);
        }
        Assert.Equal("zen_garden", data.GetLevel(30).Definition.Reward!.EffectiveAwardMusic);
        Assert.Equal("note", data.GetLevel(29).Definition.Reward!.EffectiveKind);
        Assert.Equal(string.Empty, data.GetLevel(29).Definition.Reward!.EffectiveAwardMusic);
    }

    [Fact]
    public void PoolMusicCatalog_IsSchemeOne_WithPoolChannelSplit_AndMeasuredMarks()
    {
        var tune = MusicSchemeCatalog.FindByTrack("waterygraves_pool");
        Assert.NotNull(tune);
        Assert.Same(tune, MusicSchemeCatalog.FindByTrack("waterygraves_pool_layers"));
        Assert.Equal("pool_waterygraves", tune!.Tune);
        Assert.Equal(1, tune.Scheme);
        Assert.Equal("bgm_layers_pool", tune.LayerDirectory);
        Assert.Equal("melody.ogg", tune.MainFile);
        Assert.Equal(new[] { "drums", "hihats", "shared" }, tune.Stems.Select(s => s.Name).ToArray());
        Assert.Equal(new[] { "drums.ogg", "hihats.ogg", "shared.ogg" }, tune.Stems.Select(s => s.File).ToArray());
        Assert.All(tune.Stems, s => Assert.Null(s.OrderJump));
        var marks = tune.BurstMarksSeconds;
        Assert.NotNull(marks);
        Assert.Equal(46, marks!.Length);
        Assert.Equal(0d, marks[0]);
        Assert.Equal(101.355102d, marks[^1], 6);
        for (var i = 1; i < marks.Length; i++) Assert.True(marks[i] > marks[i - 1]);
        Assert.InRange(marks[1], 2.25233d, 2.25234d);
        // The day land tune keeps its own scheme and has no pool mark table.
        Assert.Null(MusicSchemeCatalog.FindByTrack("mainmusic")!.BurstMarksSeconds);
        Assert.Equal(2, MusicSchemeCatalog.FindByTrack("nightmusic")!.Scheme);
    }

    [Fact]
    public void PoolFoleyRows_MatchLocal1051Table_TypePitchCandidatesAndZeroPerTypeGain()
    {
        AssertRow("pool_cleaner", 36, 2f, 1, "pool_cleaner.ogg");
        AssertRow("ignite", 38, 5f, 4, "ignite.ogg", "ignite.ogg", "ignite.ogg", "ignite2.ogg");
        AssertRow("firepea", 39, 10f, 1, "firepea.ogg");
        AssertRow("dolphin_before_jumping", 50, 0f, 1, "dolphin_before_jumping.ogg");
        AssertRow("plant_water", 52, 0f, 1, "plant_water.ogg");
        AssertRow("zombie_entering_water", 53, 0f, 1, "zombie_entering_water.ogg");
        AssertRow("shoop", 64, -5f, 1, "shoop.ogg");
        AssertRow("foley_zombiesplash", 19, 10f, 2, "plant_water.ogg", "zombie_entering_water.ogg");
        AssertRow("paper", 86, 0f, 1, "paper.ogg");
        AssertRow("throw", 3, 10f, 4, "throw.ogg", "throw.ogg", "throw.ogg", "throw2.ogg");
        Assert.Equal(FoleyCueTable.Get("shoot").Candidates, FoleyCueTable.Get("throw").Candidates);
        Assert.Equal(FoleyCueTable.Throw, FoleyCueTable.Get("throw").FoleyType);
        Assert.True(FoleyCueTable.Get("plant_water").PitchBeforeCore);
        Assert.All(new[] { "pool_cleaner", "ignite", "firepea", "dolphin_before_jumping", "plant_water", "zombie_entering_water", "shoop", "foley_zombiesplash", "paper" },
            cue => Assert.False(FoleyCueTable.Get(cue).UsesMusicVolume));
        // SOUND_ZOMBIESPLASH (Plant::UpdateSquash) is a plain PlaySample row, NOT FOLEY_ZOMBIESPLASH.
        Assert.False(FoleyCueTable.TryGet("zombiesplash", out _));
    }

    [Fact]
    public void ActorData_UsesZombieEnteringWaterForSnorkelDiveAndKelpSplash20_WhileSquashKeepsSampleSplash()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var snorkel = catalog.Get("Z_12").Components.Single(c => c.Type == "snorkel");
        Assert.Equal("zombie_entering_water", snorkel.GetString("enterCue", ""));
        Assert.Equal("plant_water", snorkel.GetString("exitCue", ""));
        var kelp = catalog.Get("P_20").Components.Single(c => c.Type == "tangleKelp");
        Assert.Equal("floop", kelp.GetString("grabCue", ""));
        Assert.Equal("plant_water", kelp.GetString("splashCue", ""));
        Assert.Equal("zombie_entering_water", kelp.GetString("deathCue", ""));
        var squash = catalog.Get("P_18").Components.Single(c => c.Type == "squash");
        Assert.Equal("splat", squash.GetString("waterLandCue", ""));
        Assert.Equal("zombiesplash", squash.GetString("waterSplashCue", ""));
        var dolphin = catalog.Get("Z_15").DolphinRider!;
        Assert.Equal("dolphin_before_jumping", dolphin.JumpCue);
        Assert.Equal("zombie_entering_water", dolphin.JumpInPoolSplashCue);
        Assert.Equal("zombie_entering_water", dolphin.JumpSplashCue);
        Assert.Equal("plant_water", dolphin.ExitCue);
        Assert.Equal("firepea", catalog.Get("P_23").Components.Single(c => c.Type == "torchwood").GetString("convertCue", ""));
        Assert.Equal("ignite", catalog.GetProjectile("FIRE_PEA").ImpactCue);
    }

    private static void AssertRow(string cue, int foleyType, float pitchRange, int count, params string[] files)
    {
        var spec = FoleyCueTable.Get(cue);
        Assert.Equal(foleyType, spec.FoleyType);
        Assert.Equal(pitchRange, spec.PitchRange);
        Assert.Equal(count, spec.VariantCount);
        Assert.Equal(files, spec.Candidates);
        Assert.True(spec.PitchBeforeCore);
        Assert.False(spec.Loop);
        Assert.False(spec.OneAtATime);
        Assert.False(spec.UsesMusicVolume);
    }
}
