using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r46 - pure oracle for the 100 Hz tick-scheduled Foley slot lifetime (R45A-01) and the
/// FOLEYFLAGS_USES_MUSIC_VOLUME gain (local 0x515460). Wall-clock playback is never part of
/// liveness: a slot expires at startUpdate + ceil(clipSeconds / pitchScale * 100).
/// </summary>
public class FoleyTickR46Tests
{
    [Theory]
    [InlineData(0.5224716663360596, 1.0, 53)] // splat.ogg decoded length: 52.247 updates -> expires at +53
    [InlineData(0.14439909160137177, 1.0, 15)] // throw.ogg
    [InlineData(0.3375510275363922, 1.0, 34)]  // throw2.ogg
    [InlineData(1.0, 2.0, 50)]                  // pitch up halves the duration
    [InlineData(1.0, 0.5, 200)]                 // pitch down doubles the duration
    [InlineData(0.29, 1.0, 29)]                 // floating-point boundary stays 29, not 30
    [InlineData(0.5, 1.0, 50)]                  // exact boundary is not bumped by epsilon
    [InlineData(0.0001, 1.0, 1)]                // always at least one update
    [InlineData(0.0, 1.0, 1)]
    [InlineData(-1.0, 1.0, 1)]
    [InlineData(1.0, 0.0, 1)]
    public void VoiceLifeUpdates_Ceil100Hz_FromClipLengthAndPitch(double seconds, double pitch, int expected)
    {
        Assert.Equal(expected, FoleyRules.VoiceLifeUpdates(seconds, (float)pitch));
    }

    [Fact]
    public void VoiceLifeUpdates_HigherPitchExponent_ShortensDuration()
    {
        // hit uses RandFloat(10) semitones; the actual decoded clip and pitch select the lifetime.
        const double splat = 0.5224716663360596;
        var slow = FoleyRules.VoiceLifeUpdates(splat, FoleyRules.PitchScale(0f));
        var fast = FoleyRules.VoiceLifeUpdates(splat, FoleyRules.PitchScale(9.82462f));
        Assert.Equal(53, slow);
        Assert.True(fast < slow && fast >= 1, $"slow={slow} fast={fast}");
    }

    [Fact]
    public void SlotLifetime_ExpiryIsExclusive_AndLoopStaysLiveUntilStopped()
    {
        const int start = 1000;
        const int life = 53;
        var expiry = FoleyRules.SlotExpiresAt(start, life, loop: false);
        Assert.Equal(1053L, expiry);
        Assert.True(FoleyRules.IsSlotLive(1000, expiry, false));
        Assert.True(FoleyRules.IsSlotLive(1052, expiry, false));
        Assert.False(FoleyRules.IsSlotLive(1053, expiry, false)); // first tick at/after playback end is free
        Assert.False(FoleyRules.IsSlotLive(2000, expiry, false));

        var loopExpiry = FoleyRules.SlotExpiresAt(start, life, loop: true);
        Assert.Equal(long.MaxValue, loopExpiry);
        Assert.True(FoleyRules.IsSlotLive(1500, loopExpiry, true));
        Assert.True(FoleyRules.IsSlotLive(999_999, loopExpiry, true));
        // StopFoley at SodEndTick marks the slot expired at that update (no wall-clock wait).
        Assert.False(FoleyRules.IsSlotLive(8000, 8000, false));
        Assert.True(FoleyRules.IsSlotLive(7999, 8000, false));
    }

    [Fact]
    public void Plan_WithTickExpiredSlots_AcceptsEverySpacedHit_LikeRealTime()
    {
        // Same tick sequence as CriticR45VoiceLifeProbe B: hits at 1000,1010,...,1110.
        // Every clip is kept live for 30 updates; all 12 requests must be accepted even in a
        // synchronous loop because slots expire on the 100 Hz schedule, not wall clock.
        const int life = 30;
        var starts = new int?[FoleyRules.VoiceLimit];
        var expiries = new long[FoleyRules.VoiceLimit];
        var rng = new Mt19937(0xB0B1u);
        var reference = new Mt19937(0xB0B1u);
        var accepted = 0;
        for (var i = 0; i < 12; i++)
        {
            var tick = 1000 + i * 10;
            var states = new FoleyVoiceState[FoleyRules.VoiceLimit];
            for (var s = 0; s < FoleyRules.VoiceLimit; s++)
                states[s] = new FoleyVoiceState(starts[s].HasValue && FoleyRules.IsSlotLive(tick, expiries[s], false), starts[s] ?? 0);
            var expectedPitch = (float)reference.NextFloatRange(10.0);
            var expectedVariant = reference.NextBelow(3);
            var attempt = FoleyRules.Plan(rng, tick, states, 3, 10f, true);
            Assert.True(attempt.Accepted, $"tick {tick} should find an expired slot");
            Assert.True(attempt.PitchDrawn);
            Assert.Equal(expectedPitch, attempt.PitchSemitones);
            Assert.True(attempt.VariantDrawn);
            Assert.Equal(expectedVariant, attempt.VariantIndex);
            starts[attempt.SlotIndex] = tick;
            expiries[attempt.SlotIndex] = FoleyRules.SlotExpiresAt(tick, life, loop: false);
            accepted++;
        }
        Assert.Equal(12, accepted);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Theory]
    [InlineData(0.55f, 0.7f)]
    [InlineData(0.85f, 0.5525f)]
    [InlineData(0.2f, 0.9f)]
    [InlineData(1f, 0.5f)]
    public void UsesMusicVolumeDb_CompensatesSfxBus_SoEffectiveGainIsMusic(float music, float sfx)
    {
        var db = FoleyRules.UsesMusicVolumeDb(music, sfx);
        Assert.Equal(20f * MathF.Log10(music / sfx), db, 3);
        // The Godot Sfx bus then adds 20log10(sfx): net gain is exactly the Music volume.
        Assert.Equal(20f * MathF.Log10(music), db + 20f * MathF.Log10(sfx), 3);
    }

    [Fact]
    public void UsesMusicVolumeDb_ZeroOrTooQuietSfxOrMusic_IsSilent()
    {
        Assert.Equal(-80f, FoleyRules.UsesMusicVolumeDb(0.55f, 0f));
        Assert.Equal(-80f, FoleyRules.UsesMusicVolumeDb(0.55f, 0.0000005f)); // mSfxVolume < 1e-6
        Assert.Equal(-80f, FoleyRules.UsesMusicVolumeDb(0f, 0.7f));
        Assert.Equal(-80f, FoleyRules.UsesMusicVolumeDb(0.000001f, 0.7f)); // < -80 dB is clamped to Godot's floor
    }

    [Fact]
    public void Catalog_WinIsOnlyUsesMusicVolumeRow_WithFlag8Metadata()
    {
        var win = FoleyCueTable.Get("win");
        Assert.Equal(0x3B, win.FoleyType);
        Assert.True(win.UsesMusicVolume);
        Assert.False(win.Loop);
        Assert.False(win.OneAtATime);
        Assert.Equal(new[] { "win" },
            FoleyCueTable.All.Where(pair => pair.Value.UsesMusicVolume).Select(pair => pair.Key).ToArray());
        Assert.All(FoleyCueTable.All.Where(pair => pair.Key != "win"), pair => Assert.False(pair.Value.UsesMusicVolume, pair.Key));
    }
}
