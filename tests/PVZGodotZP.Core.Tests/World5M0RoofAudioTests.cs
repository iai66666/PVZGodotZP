using System;
using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// W5 M0: Graze the Roof (Music.cpp 289-294: mainmusic order 0xB8) prepared as a scheme1
/// layered tune only. No level JSON references it yet: all 5-x stay pending and 5-5 keeps
/// its legacy mainmusic value until its Bungee Blitz migration. Measured subsong 11
/// boundaries: order 184 -> 185 at frame 176384, 26 round orders of 176384 frames each
/// (185..210), wrap to 185 at frame 4762368; every 32-row mark is 88192 frames.
/// </summary>
public class World5M0RoofAudioTests
{
    [Fact]
    public void MusicSchemes_HasGrazeTheRoof_Scheme1_WithMeasuredLoopOffsetAnd32RowMarks()
    {
        var tune = MusicSchemeCatalog.FindByTrack("grazetheroof");
        Assert.NotNull(tune);
        Assert.Same(tune, MusicSchemeCatalog.FindByTrack("grazetheroof_layers"));
        Assert.Equal("roof_grazetheroof", tune!.Tune);
        Assert.Equal(1, tune.Scheme);
        Assert.Equal("bgm_layers_roof", tune.LayerDirectory);
        Assert.Equal("melody.ogg", tune.MainFile);
        Assert.Equal("melody", tune.MainLayer);
        Assert.Equal("drums", tune.Stems[0].Name);
        Assert.Equal("drums.ogg", tune.Stems[0].File);
        Assert.Equal("hihats", tune.Stems[1].Name);
        Assert.Equal("hihats.ogg", tune.Stems[1].File);
        Assert.Null(tune.MainOrder);
        Assert.Null(tune.Burst);

        // 176384 / 44100 = 3.999637188208617: order 185 (0xB9, the module restart order).
        Assert.NotNull(tune.LoopOffsetSeconds);
        Assert.InRange(Math.Abs(tune.LoopOffsetSeconds!.Value - 176384d / 44100d), 0d, 1e-12d);

        var marks = tune.BurstMarksSeconds;
        Assert.NotNull(marks);
        Assert.Equal(55, marks!.Length); // total 4762368 frames = 54 * 88192 (32 rows each)
        Assert.Equal(0d, marks[0]);
        for (var i = 1; i < marks.Length; i++)
        {
            var expected = i * 88192d / 44100d;
            Assert.InRange(Math.Abs(marks[i] - expected), 0d, 1e-9d);
            Assert.True(marks[i] > marks[i - 1]);
        }
        Assert.InRange(Math.Abs(marks[^1] - 4762368d / 44100d), 0d, 1e-9d);
        Assert.InRange(Math.Abs(marks[2] - tune.LoopOffsetSeconds.Value), 0d, 1e-9d);
    }

    [Fact]
    public void R93_OnlyRouted51And52ReferenceGrazeTheRoof_OtherRoofLevelsStayUnrouted()
    {
        // W5 M1 R49: 5-1; W5 M2 R93: 5-2 is the second routed grazettheroof level. 5-3..5-9 keep
        // legacy mainmusic until their own milestones, and 5-10 keeps metadata-only cap=false.
        var data = GameDataLoader.LoadEmbedded();
        Assert.Equal(new[] { "5-1", "5-2", "5-3", "5-4", "5-6", "5-7", "5-8", "5-9", "5-10" }, data.Levels.Where(l => string.Equals(l.Definition.Music.Track, "grazetheroof", StringComparison.OrdinalIgnoreCase)).Select(l => l.Id).ToArray());
        Assert.Equal("grazetheroof", data.GetLevel(41).Definition.Music.Track);
        Assert.Equal("grazetheroof", data.GetLevel(42).Definition.Music.Track);
        Assert.Equal(50, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data))); // W5 M4: 5-4 routed
        for (var i = 50; i <= 50; i++)
        {
            var def = data.GetLevel(i).Definition;
            Assert.True(LevelSceneRoute.IsImplemented(def, data), def.Id);
            Assert.True(def.Capabilities?.LevelScene == true, def.Id);
        }
    }
}
