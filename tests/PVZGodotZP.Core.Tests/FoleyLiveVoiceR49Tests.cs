using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r49 / R48A-01: a replay bank used to keep its surviving voices as Sounded=false,
/// Playing=false bodies. The snapshot now exports those live audible voices (origin +
/// remaining 100 Hz life + the real Playing observation) and FinishFoleyReplay restores
/// them; a later real pause must nominate them again and end the original clip tail,
/// not lose the pending release or restart the full clip. These are the pure contracts.
/// </summary>
public class FoleyLiveVoiceR49Tests
{
    [Fact]
    public void RemainingUpdatesAt_IsExpiryMinusSnapshotTick_LoopIsOpenEnded()
    {
        // plant_placed accepted at tick1 has ExpiresAt=76 -> 75 updates still to play at tick1.
        Assert.Equal(75, FoleyPausePolicy.RemainingUpdatesAt(1, 76, looping: false));
        // Mid-voice: tick26 of a 75-update voice still has 50 updates left.
        Assert.Equal(50, FoleyPausePolicy.RemainingUpdatesAt(26, 76, looping: false));
        Assert.Equal(1, FoleyPausePolicy.RemainingUpdatesAt(75, 76, looping: false));
        Assert.Equal(0, FoleyPausePolicy.RemainingUpdatesAt(76, 76, looping: false));
        Assert.Equal(0, FoleyPausePolicy.RemainingUpdatesAt(100, 76, looping: false));
        // FOLEY_DIGGER and other LOOP rows stay live until StopFoley, never by tick expiry.
        Assert.Equal(-1, FoleyPausePolicy.RemainingUpdatesAt(1, long.MaxValue, looping: true));
        Assert.Equal(-1, FoleyPausePolicy.RemainingUpdatesAt(9000, 0, looping: true));
        // Saturates instead of overflowing for absurd snapshot ticks.
        Assert.Equal(int.MaxValue, FoleyPausePolicy.RemainingUpdatesAt(int.MinValue, 1, looping: false));
    }

    [Fact]
    public void IsValidLiveVoice_AcceptsOnlyEightSlotsAndConsistentRemainingLife()
    {
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 75 }));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = 0x21, SlotIndex = 7, RemainingUpdates = -1, Looping = true }));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = 1, SlotIndex = 0, RemainingUpdates = 0, PlayingAtCapture = false }));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(null));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = -1, SlotIndex = 0, RemainingUpdates = 5 }));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = 7, SlotIndex = -1, RemainingUpdates = 5 }));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = 7, SlotIndex = FoleyRules.VoiceLimit, RemainingUpdates = 5 }));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = 7, SlotIndex = 1, RemainingUpdates = -1, Looping = false }));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(new FoleyLiveVoice { FoleyType = 7, SlotIndex = 1, RemainingUpdates = 12, Looping = true }));
    }

    [Fact]
    public void ResumePositionSeconds_ResumesTheRemainingTail_NotTheWholeClip_AndHonoursPitch()
    {
        // plant_placed: 0.75 s clip at pitch 1, lifetime ceil(75)=75 updates.
        Assert.Equal(0f, FoleyPausePolicy.ResumePositionSeconds(0.75, 1f, 75, looping: false), 4);
        Assert.Equal(0.25f, FoleyPausePolicy.ResumePositionSeconds(0.75, 1f, 50, looping: false), 4);
        Assert.Equal(0.35f, FoleyPausePolicy.ResumePositionSeconds(0.75, 1f, 40, looping: false), 4);
        Assert.Equal(0.74f, FoleyPausePolicy.ResumePositionSeconds(0.75, 1f, 1, looping: false), 4);
        Assert.Equal(0.75f, FoleyPausePolicy.ResumePositionSeconds(0.75, 1f, 0, looping: false), 4);
        // pitch 2: lifetime ceil(0.75/2*100)=38; position advances at 2x stream seconds per wall second.
        Assert.Equal(38, FoleyRules.VoiceLifeUpdates(0.75, 2f));
        Assert.Equal(0f, FoleyPausePolicy.ResumePositionSeconds(0.75, 2f, 38, looping: false), 4);
        Assert.Equal(0.19f, FoleyPausePolicy.ResumePositionSeconds(0.75, 2f, 28, looping: false), 4);
        // Remaining updates beyond the lifetime (old/loose snapshot) clamp to the clip start.
        Assert.Equal(0f, FoleyPausePolicy.ResumePositionSeconds(0.75, 1f, 750, looping: false), 4);
        // Loops always restart at 0 with stream.Loop=true; the playback never expires by tick.
        Assert.Equal(0f, FoleyPausePolicy.ResumePositionSeconds(0.75, 1f, -1, looping: true), 4);
        Assert.Equal(0f, FoleyPausePolicy.ResumePositionSeconds(0d, 1f, 50, looping: false), 4);
    }

    [Fact]
    public void ShouldRestorePlayback_OnlyForSurvivorsWhoseRealPlayerWasPlayingAtCapture()
    {
        Assert.True(FoleyPausePolicy.ShouldRestorePlayback(new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 75, PlayingAtCapture = true }));
        Assert.True(FoleyPausePolicy.ShouldRestorePlayback(new FoleyLiveVoice { FoleyType = 0x21, SlotIndex = 0, RemainingUpdates = -1, Looping = true, PlayingAtCapture = true }));
        // Already ended early / pending release / saved mid-pause after ending: Sounded is restored, audio is not restarted.
        Assert.False(FoleyPausePolicy.ShouldRestorePlayback(new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 75, PlayingAtCapture = false }));
        Assert.False(FoleyPausePolicy.ShouldRestorePlayback(new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 0, PlayingAtCapture = true }));
        Assert.False(FoleyPausePolicy.ShouldRestorePlayback(new FoleyLiveVoice { FoleyType = 0x21, SlotIndex = 0, RemainingUpdates = -1, Looping = true, PlayingAtCapture = false }));
        Assert.False(FoleyPausePolicy.ShouldRestorePlayback(null));
    }

    [Fact]
    public void LiveVoice_CloneRoundTripsEveryField()
    {
        var original = new FoleyLiveVoice { FoleyType = 11, SlotIndex = 6, RemainingUpdates = 50, Looping = false, PlayingAtCapture = true };
        var clone = original.Clone();
        Assert.NotSame(original, clone);
        Assert.Equal(original.FoleyType, clone.FoleyType);
        Assert.Equal(original.SlotIndex, clone.SlotIndex);
        Assert.Equal(original.RemainingUpdates, clone.RemainingUpdates);
        Assert.Equal(original.Looping, clone.Looping);
        Assert.Equal(original.PlayingAtCapture, clone.PlayingAtCapture);
        clone.RemainingUpdates = 1;
        Assert.Equal(50, original.RemainingUpdates);
    }

    [Fact]
    public void RestoredSurvivor_ShortPauseStillPlayingHasNoPending_LongPauseEndsTailAndReleases()
    {
        // Normal run: hit (type1, 3 candidates, pitchRange10) accepted at tick1000.
        var normalRngA = new Mt19937(0x463AU);
        var first = FoleyRules.Plan(normalRngA, 1000, new List<FoleyVoiceState>(), 3, 10f, pitchBeforeCore: true);
        Assert.True(first.Accepted);
        Assert.Equal(0, first.SlotIndex);

        // Replay snapshot right at start: the surviving slot records Sounded origin, 75-ish remaining life and Playing=true.
        var live = new FoleyLiveVoice { FoleyType = 1, SlotIndex = first.SlotIndex, RemainingUpdates = 75, Looping = false, PlayingAtCapture = true };
        Assert.True(FoleyPausePolicy.ShouldRestorePlayback(live));
        // FinishFoleyReplay restores both predicates: Sounded=true and a real Playing stream.
        var restoredState = new FoleyVoiceState(true, 1000, Sounded: true, Playing: true);
        Assert.True(restoredState.RemainsActive); // tick-live and still audible before any pause

        // A 200 ms pause ends while the voice is still Playing: no pending release, guard still blocks.
        Assert.False(FoleyPausePolicy.ShouldScheduleRelease(playingAtPauseStart: true, playingAtUnpause: true, stillCurrentAudibleSlot: restoredState.Sounded));
        var rngShort = new Mt19937(0x463BU);
        var refShort = new Mt19937(0x463BU);
        var pitchShort = (float)refShort.NextFloatRange(10.0);
        var blocked = FoleyRules.Plan(rngShort, 1001, new List<FoleyVoiceState> { restoredState }, 3, 10f, pitchBeforeCore: true);
        Assert.False(blocked.Accepted);
        Assert.True(blocked.PitchDrawn);
        Assert.False(blocked.VariantDrawn);
        Assert.Equal(pitchShort, blocked.PitchSemitones);
        Assert.Equal(refShort.StateHash(), rngShort.StateHash()); // only the wrapper pitch token

        // A later long (or accumulated) pause ends it: candidate -> PendingRelease; next same-type request frees slot0 before the guard.
        Assert.True(FoleyPausePolicy.ShouldScheduleRelease(playingAtPauseStart: true, playingAtUnpause: false, stillCurrentAudibleSlot: restoredState.Sounded));
        Assert.True(FoleyRules.IsSlotLive(1002, 1000 + 75, false)); // tick still inside the original lifetime, exactly the r48 hole
        var rngAfter = new Mt19937(0x463CU);
        var refAfter = new Mt19937(0x463CU);
        var pitchAfter = (float)refAfter.NextFloatRange(10.0);
        var variantAfter = refAfter.NextBelow(3);
        var released = FoleyRules.Plan(rngAfter, 1002, new List<FoleyVoiceState>(), 3, 10f, pitchBeforeCore: true);
        Assert.True(released.Accepted);
        Assert.Equal(0, released.SlotIndex);
        Assert.Equal(pitchAfter, released.PitchSemitones);
        Assert.Equal(variantAfter, released.VariantIndex);
        Assert.Equal(refAfter.StateHash(), rngAfter.StateHash());
    }

    [Fact]
    public void MidVoiceRemainingLife_ShortensThePauseNeededToEndTheTail()
    {
        // Snapshot at tick26 of a 75-update plant_placed voice: 50 updates = 500 ms remain, not the full 750 ms.
        const int remaining = 50;
        const double clip = 0.75;
        var position = FoleyPausePolicy.ResumePositionSeconds(clip, 1f, remaining, looping: false);
        Assert.Equal(0.25f, position, 4);
        var remainingWallSeconds = (clip - position) / 1.0;
        Assert.Equal(remaining / 100.0, remainingWallSeconds, 4);
        // A 650 ms pause ends the restored tail (500 ms) while a buggy full-clip restart (750 ms) would still be Playing.
        Assert.True(remainingWallSeconds < 0.65);
        Assert.True(clip > 0.65);
        // The same arithmetic with a full-life record starts at position 0 (full 750 ms).
        Assert.Equal(0f, FoleyPausePolicy.ResumePositionSeconds(clip, 1f, 75, looping: false), 4);
    }
}
