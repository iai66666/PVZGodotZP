using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r47 / R46A-01 — pure oracle for the pre-guard ReleaseFinishedInstances pass (0x514f70):
/// core 0x515020 releases a tick-live voice whose real stream has already ended BEFORE
/// HasFoleyPlayedTooRecently (0x514fe0). Only really sounded slots (audible=true) carry
/// wall-clock end state; silent replay slots (Sounded=false) stay on the r46 tick schedule.
/// </summary>
public class FoleyPauseR47Tests
{
    [Theory]
    [InlineData(true, true, false, true)]   // real voice finished during pause -> released before guard
    [InlineData(true, true, true, false)]   // real voice still playing -> stays live
    [InlineData(true, false, false, false)] // audible:false / silent replay -> tick schedule only
    [InlineData(true, false, true, false)]
    [InlineData(false, true, false, false)] // tick expiry already freed it -> no extra release
    [InlineData(false, false, false, false)]
    public void ShouldReleaseFinished_OnlyTickLiveReallySoundedStoppedVoice(bool tickActive, bool sounded, bool playing, bool expected)
    {
        Assert.Equal(expected, FoleyRules.ShouldReleaseFinished(tickActive, sounded, playing));
        var voice = new FoleyVoiceState(tickActive, 1000, sounded, playing);
        Assert.Equal(tickActive && !expected, voice.RemainsActive);
    }

    [Fact]
    public void PausedFinishedHit_NextRequestAt1001_AcceptedAndConsumesPitchPlusRand3()
    {
        // CriticR46PauseProbe A: hit started at tick 1000 (clip 0.682s, pitch 1.0145, life 68).
        // The 1.2s pause froze the tick at 1000 while the Always ProcessMode player ended.
        var finished = new List<FoleyVoiceState>
        {
            new(true, 1000, Sounded: true, Playing: false),
        };
        var rng = new Mt19937(0x463Bu);
        var reference = new Mt19937(0x463Bu);
        var expectedPitch = (float)reference.NextFloatRange(10.0);
        var expectedVariant = reference.NextBelow(3);
        var attempt = FoleyRules.Plan(rng, 1001, finished, 3, 10f, pitchBeforeCore: true);
        Assert.True(attempt.Accepted);
        Assert.True(attempt.PitchDrawn);
        Assert.Equal(expectedPitch, attempt.PitchSemitones);
        Assert.True(attempt.VariantDrawn);
        Assert.Equal(expectedVariant, attempt.VariantIndex);
        Assert.Equal(0, attempt.SlotIndex); // freed slot0 is reused
        Assert.False(attempt.Reused);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32()); // exactly pitch + Rand(3), no more
    }

    [Fact]
    public void SamePausedTick_StillPlayingBlocked_AndSilentReplayStillBlocked()
    {
        // Only a real voice that has actually stopped is released. A still-playing real voice
        // keeps the delta=1 guard; audible:false replay is tick-scheduled and also blocks.
        var stillPlaying = new List<FoleyVoiceState> { new(true, 1000, Sounded: true, Playing: true) };
        var rngPlaying = new Mt19937(0x463Bu);
        var refPlaying = new Mt19937(0x463Bu);
        var pitchPlaying = (float)refPlaying.NextFloatRange(10.0);
        var blockedPlaying = FoleyRules.Plan(rngPlaying, 1001, stillPlaying, 3, 10f, true);
        Assert.False(blockedPlaying.Accepted);
        Assert.True(blockedPlaying.PitchDrawn);
        Assert.Equal(pitchPlaying, blockedPlaying.PitchSemitones);
        Assert.False(blockedPlaying.VariantDrawn);
        Assert.Equal(-1, blockedPlaying.SlotIndex);
        Assert.Equal(refPlaying.NextUInt32(), rngPlaying.NextUInt32()); // wrapper pitch only

        var silentReplay = new List<FoleyVoiceState> { new(true, 1000, Sounded: false, Playing: false) };
        var rngSilent = new Mt19937(0x463Bu);
        var refSilent = new Mt19937(0x463Bu);
        var pitchSilent = (float)refSilent.NextFloatRange(10.0);
        var blockedSilent = FoleyRules.Plan(rngSilent, 1001, silentReplay, 3, 10f, true);
        Assert.False(blockedSilent.Accepted);
        Assert.True(blockedSilent.PitchDrawn);
        Assert.Equal(pitchSilent, blockedSilent.PitchSemitones);
        Assert.False(blockedSilent.VariantDrawn);
        Assert.Equal(-1, blockedSilent.SlotIndex);
        Assert.Equal(refSilent.NextUInt32(), rngSilent.NextUInt32());
    }

    [Fact]
    public void PausedEightFinishedGroans_NextRequestAt9080_ReleasesAllEightAndDrawsRand6()
    {
        // CriticR46PauseProbe B: 8 real zombie_groans at ticks 9000..9070 (spacing 10), then
        // a 4s pause freezes the tick at 9070 while every groan player ends naturally.
        var rng = new Mt19937(0x6A46u);
        var states = new List<FoleyVoiceState>();
        for (var i = 0; i < 8; i++)
        {
            var tick = 9000 + 10 * i;
            var attempt = FoleyRules.Plan(rng, tick, states, 6, 0f, pitchBeforeCore: false);
            Assert.True(attempt.Accepted, $"initial groan {i} at tick {tick} should be accepted");
            Assert.True(attempt.VariantDrawn);
            Assert.Equal(i, attempt.SlotIndex);
            Assert.False(attempt.PitchDrawn); // PlayFoleyPitch(GROAN, 0) draws no pitch
            states.Add(new FoleyVoiceState(true, tick, Sounded: true, Playing: true));
        }

        // Pause wall time ends all 8 real clips; the tick clock is still frozen before 9080.
        var paused = states.Select(v => v with { Playing = false }).ToList();
        Assert.All(paused, v => Assert.False(v.RemainsActive));
        Assert.False(FoleyRules.IsBlockedByGuard(9080, paused)); // deltas are all >= 10

        var reference = rng.Clone();
        var expectedVariant = reference.NextBelow(6);
        var ninth = FoleyRules.Plan(rng, 9080, paused, 6, 0f, pitchBeforeCore: false);
        Assert.True(ninth.Accepted);
        Assert.True(ninth.VariantDrawn);
        Assert.Equal(expectedVariant, ninth.VariantIndex);
        Assert.Equal(0, ninth.SlotIndex); // first released slot is free again
        Assert.False(ninth.PitchDrawn);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32()); // exactly Rand(6), no extra token
    }

    [Fact]
    public void FullPool_StillPlayingOrSilentReplay_StillRejectsBeforeRand6()
    {
        var starts = Enumerable.Range(0, 8).Select(i => 9000 + 10 * i).ToArray();
        foreach (var state in new[]
        {
            starts.Select(s => new FoleyVoiceState(true, s, Sounded: true, Playing: true)).ToList(),  // genuinely still playing
            starts.Select(s => new FoleyVoiceState(true, s, Sounded: false, Playing: false)).ToList(), // silent replay: tick only
        })
        {
            var rng = new Mt19937(0x6A46u);
            var reference = new Mt19937(0x6A46u);
            var attempt = FoleyRules.Plan(rng, 9080, state, 6, 0f, pitchBeforeCore: false);
            Assert.False(attempt.Accepted); // all 8 RemainsActive → full pool before candidate draw
            Assert.False(attempt.PitchDrawn);
            Assert.False(attempt.VariantDrawn);
            Assert.Equal(-1, attempt.VariantIndex);
            Assert.Equal(-1, attempt.SlotIndex);
            Assert.Equal(reference.NextUInt32(), rng.NextUInt32()); // RNG completely untouched
        }
    }

    [Fact]
    public void ReleaseFinished_FreesOnlyEndedSlots_AndFreedSlotIsChosenBeforeFreshSlots()
    {
        // slot0 (real) ended at tick 1000; slot1 (real) is still playing since 1005.
        var voices = new List<FoleyVoiceState>
        {
            new(true, 1000, Sounded: true, Playing: false),
            new(true, 1005, Sounded: true, Playing: true),
        };
        // Tick 1009: slot1 delta=4 still blocks (slot0 was released, but guard is OR over live slots).
        var rngBlocked = new Mt19937(0x515020u);
        var blocked = FoleyRules.Plan(rngBlocked, 1009, voices, 3, 0f, false);
        Assert.False(blocked.Accepted);
        // Tick 1015: slot1 delta=10 admits; the finished slot0 is the first free slot, not a new slot2.
        var rng = new Mt19937(0x515020u);
        var reference = new Mt19937(0x515020u);
        var expectedVariant = reference.NextBelow(3);
        var attempt = FoleyRules.Plan(rng, 1015, voices, 3, 0f, false);
        Assert.True(attempt.Accepted);
        Assert.Equal(0, attempt.SlotIndex);
        Assert.Equal(expectedVariant, attempt.VariantIndex);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void LoopOneAtATime_StillPlayingDiggerStillReused_EndedLoopIsReleasedFirst()
    {
        var playing = new List<FoleyVoiceState> { new(true, 2000, Sounded: true, Playing: true) };
        var rngPlaying = new Mt19937(0xD166E1u);
        var referencePlaying = new Mt19937(0xD166E1u);
        var reused = FoleyRules.Plan(rngPlaying, 2500, playing, 1, 0f, false, loop: true, oneAtATime: true);
        Assert.True(reused.Accepted);
        Assert.True(reused.Reused);
        Assert.Equal(0, reused.SlotIndex);
        Assert.False(reused.VariantDrawn);
        Assert.Equal(referencePlaying.NextUInt32(), rngPlaying.NextUInt32()); // no draw on reuse

        // A loop that really stopped while tick metadata still calls it active is released
        // by 0x514f70 first, so ONE_AT_A_TIME finds no instance and starts anew (Rand(1)).
        var ended = new List<FoleyVoiceState> { new(true, 2000, Sounded: true, Playing: false) };
        var rngEnded = new Mt19937(0xD166E1u);
        var referenceEnded = new Mt19937(0xD166E1u);
        var expected = referenceEnded.NextBelow(1);
        var fresh = FoleyRules.Plan(rngEnded, 2500, ended, 1, 0f, false, loop: true, oneAtATime: true);
        Assert.True(fresh.Accepted);
        Assert.False(fresh.Reused);
        Assert.True(fresh.VariantDrawn);
        Assert.Equal(expected, fresh.VariantIndex);
        Assert.Equal(0, fresh.SlotIndex);
        Assert.Equal(referenceEnded.NextUInt32(), rngEnded.NextUInt32());
    }
}
