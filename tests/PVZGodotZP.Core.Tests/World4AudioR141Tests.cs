using System;
using System.Linq;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r141 W4 audio: Fog Rigor Mormist channel split / loop window and Stormy Night Foley rows.</summary>
public class World4AudioR141Tests
{
    private const double FogOrderSamples = 192640d;
    private const double FogLoopStartSamples = 96320d;
    private const double FogTotalSamples = 4912320d;
    private const double FogLoopSamples = 4816000d;

    [Fact]
    public void FogMusicCatalog_IsSchemeOne_WithOriginalChannelSplitAndMeasuredMarks()
    {
        // A: local 1.0.0.1051 SetupVolumeForTune @0x45A6C0 Fog (tune 4): main 0..15, drums 16..22,
        // hihats 23, 24..29 always 0. S: PvZ-Portable Music.cpp:122-126,282-287,382-539.
        var tune = MusicSchemeCatalog.FindByTrack("fog_rigormormist");
        Assert.NotNull(tune);
        Assert.Same(tune, MusicSchemeCatalog.FindByTrack("fog_rigormormist_layers"));
        Assert.Equal("fog_rigormormist", tune!.Tune);
        Assert.Equal(1, tune.Scheme);
        Assert.Equal("bgm_layers_fog", tune.LayerDirectory);
        Assert.Equal("melody.ogg", tune.MainFile);
        Assert.Equal("melody", tune.MainLayer);
        Assert.Equal(new[] { "drums", "hihats" }, tune.Stems.Select(s => s.Name).ToArray());
        Assert.Equal(new[] { "drums.ogg", "hihats.ogg" }, tune.Stems.Select(s => s.File).ToArray());
        Assert.All(tune.Stems, s => Assert.Null(s.OrderJump));
        Assert.Null(tune.Burst);

        // mptrender --subsong 6 --start-order 125 frame scan: order126 at frame 96320; each 32-row
        // mark is 96320 samples = 2.184126984 s; order150 ends / loop wraps at 4912320 frames.
        var interval = FogLoopStartSamples / 44100d;
        Assert.Equal(2.184126984, tune.LoopOffsetSeconds!.Value, 9);
        Assert.Equal(interval, tune.LoopOffsetSeconds!.Value, 9);
        Assert.Equal(111.390476190, FogTotalSamples / 44100d, 9);
        Assert.Equal(109.206349206, FogLoopSamples / 44100d, 9);
        Assert.Equal(25d, FogLoopSamples / FogOrderSamples);
        var marks = tune.BurstMarksSeconds;
        Assert.NotNull(marks);
        Assert.Equal(52, marks!.Length); // 0 + one mark per 32 rows incl. the loop end
        Assert.Equal(0d, marks[0]);
        for (var i = 0; i < marks.Length; i++) Assert.InRange(Math.Abs(i * interval - marks[i]), 0d, 1e-10d);
        Assert.InRange(Math.Abs(24.025396825 - marks[11]), 0d, 1e-8d);
        Assert.InRange(Math.Abs(54.603174603 - marks[25]), 0d, 1e-8d);
        Assert.InRange(Math.Abs(111.390476190 - marks[^1]), 0d, 1e-8d);
    }

    [Fact]
    public void FogCatalog_DoesNotDisturbTheExistingThreeLayerSchemes()
    {
        var day = MusicSchemeCatalog.FindByTrack("mainmusic")!;
        Assert.Equal(1, day.Scheme);
        Assert.Equal("day_grasswalk", day.Tune);
        Assert.Null(day.LoopOffsetSeconds);
        Assert.Null(day.BurstMarksSeconds);
        Assert.Equal(new[] { "drums", "hihats" }, day.Stems.Select(s => s.Name).ToArray());
        var pool = MusicSchemeCatalog.FindByTrack("waterygraves_pool")!;
        Assert.Equal(1, pool.Scheme);
        Assert.Null(pool.LoopOffsetSeconds);
        Assert.Equal(46, pool.BurstMarksSeconds!.Length);
        var night = MusicSchemeCatalog.FindByTrack("nightmusic")!;
        Assert.Equal(2, night.Scheme);
        Assert.Null(night.LoopOffsetSeconds);
        Assert.Null(MusicSchemeCatalog.FindByTrack("cerebrawl")); // single full-mix tune, no burst scheme
    }

    [Fact]
    public void StormyNightFoleyRows_MatchLocal1051Table()
    {
        // Local 1.0.0.1051 Foley table 0x69fad0, stride 0x34: row 17 THUNDER pitch 10 flags 0;
        // row 49 RAIN pitch 0 flags 5 (LOOP|MUTE_ON_PAUSE). Candidates: SOUND_THUNDER / SOUND_RAIN.
        var thunder = FoleyCueTable.Get("thunder");
        Assert.Equal(17, thunder.FoleyType);
        Assert.Equal(10f, thunder.PitchRange);
        Assert.Equal(new[] { "thunder.ogg" }, thunder.Candidates);
        Assert.True(thunder.PitchBeforeCore);
        Assert.False(thunder.Loop);
        Assert.False(thunder.OneAtATime);
        Assert.False(thunder.UsesMusicVolume);

        var rain = FoleyCueTable.Get("rain");
        Assert.Equal(49, rain.FoleyType);
        Assert.Equal(0f, rain.PitchRange);
        Assert.Equal(new[] { "rain.ogg" }, rain.Candidates);
        Assert.True(rain.PitchBeforeCore);
        Assert.True(rain.Loop);
        Assert.False(rain.OneAtATime);
        Assert.False(rain.UsesMusicVolume);
        Assert.Equal(17, FoleyCueTable.Thunder);
        Assert.Equal(49, FoleyCueTable.Rain);
        // rain_circle / rain_splash are reanimations (Reanimator.cpp:165-166), not Foley rows.
        Assert.False(FoleyCueTable.TryGet("rain_circle", out _));
        Assert.False(FoleyCueTable.TryGet("rain_splash", out _));
    }

    [Fact]
    public void StormyFoleyPlan_UsesTheOriginalRngOrder_AndRainLoopBypassesTheGuard()
    {
        // FOLEY_THUNDER: wrapper RandFloat(10) before core, then Rand(candidateCount=1).
        var thunder = FoleyCueTable.Get("thunder");
        var rng = new Mt19937(0x141A0D10u);
        var refRng = new Mt19937(0x141A0D10u);
        var pitch = (float)refRng.NextFloatRange(10.0);
        var variant = refRng.NextBelow(1);
        var t = FoleyRules.Plan(rng, 1000, new List<FoleyVoiceState>(), thunder.Candidates.Length,
            thunder.PitchRange, thunder.PitchBeforeCore, thunder.Loop, thunder.OneAtATime);
        Assert.True(t.Accepted);
        Assert.True(t.PitchDrawn);
        Assert.Equal(pitch, t.PitchSemitones);
        Assert.Equal(variant, t.VariantIndex);
        Assert.Equal(0, t.SlotIndex);
        Assert.Equal(refRng.StateHash(), rng.StateHash());

        // FOLEY_RAIN: pitchRange 0 => no wrapper draw; LOOP flag skips the 10-update same-type guard
        // and still takes the next free slot (0x514fe0 / 0x515057) then Rand(candidateCount=1).
        var active = new List<FoleyVoiceState> { new(true, 1000, Sounded: true, Playing: true) };
        var blocked = FoleyRules.Plan(new Mt19937(1u), 1005, active, 1, 10f, pitchBeforeCore: true, loop: false);
        Assert.False(blocked.Accepted);
        var rngRain = new Mt19937(0x49u);
        var refRain = new Mt19937(0x49u);
        var rainVariant = refRain.NextBelow(1);
        var r = FoleyRules.Plan(rngRain, 1005, active, 1, 0f, pitchBeforeCore: true, loop: true);
        Assert.True(r.Accepted);
        Assert.False(r.PitchDrawn);
        Assert.Equal(0f, r.PitchSemitones);
        Assert.Equal(rainVariant, r.VariantIndex);
        Assert.Equal(1, r.SlotIndex);
        Assert.Equal(refRain.StateHash(), rngRain.StateHash());
    }
}
