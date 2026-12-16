using System;
using System.Text.Json;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r50 / R49A-01: FoleyLiveVoice now carries the measured playback progress at capture
/// (position / clip length / pitch / already-played wall time), the pause state and the
/// pause-candidate flag. These pure contracts cover what FinishFoleyReplay relies on:
/// legacy r49 rows stay readable, new rows validate, real elapsed wall time advances the
/// stream position (pause does not freeze AudioStreamPlayer), loops wrap, and the
/// real-time tail end differs from the old tick-only estimate that caused M1/M2.
/// </summary>
public class FoleyLiveProgressR50Tests
{
    private static FoleyLiveVoice Measured(float pos = 0.398f, float len = 0.743f, float pitch = 1f,
        int remaining = 72, bool looping = false, bool playing = true) => new()
    {
        FoleyType = 7,
        SlotIndex = 0,
        RemainingUpdates = looping ? -1 : remaining,
        Looping = looping,
        PlayingAtCapture = playing,
        PlaybackPositionSeconds = pos,
        StreamLengthSeconds = len,
        PitchScale = pitch,
        PlayedWallSeconds = playing && pitch > 0f ? pos / pitch : -1f,
        PausedAtCapture = false,
        PauseCandidateAtCapture = false,
    };

    [Fact]
    public void LegacyR49Record_DefaultsToUnknownProgress_AndStaysValid()
    {
        var legacy = new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 75, PlayingAtCapture = true };
        Assert.Equal(-1f, legacy.PlaybackPositionSeconds);
        Assert.Equal(-1f, legacy.StreamLengthSeconds);
        Assert.Equal(0f, legacy.PitchScale);
        Assert.Equal(-1f, legacy.PlayedWallSeconds);
        Assert.False(legacy.PausedAtCapture);
        Assert.False(legacy.PauseCandidateAtCapture);
        Assert.False(FoleyPausePolicy.HasRecordedProgress(legacy));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(legacy));
    }

    [Fact]
    public void OldR49JsonWithoutProgressFields_DeserializesAsLegacyMeasuredUnknown()
    {
        const string json = "{\"FoleyType\":7,\"SlotIndex\":0,\"RemainingUpdates\":75,\"Looping\":false,\"PlayingAtCapture\":true}";
        var legacy = JsonSerializer.Deserialize<FoleyLiveVoice>(json)!;
        Assert.Equal(7, legacy.FoleyType);
        Assert.Equal(75, legacy.RemainingUpdates);
        Assert.True(legacy.PlayingAtCapture);
        Assert.Equal(-1f, legacy.PlaybackPositionSeconds);
        Assert.False(FoleyPausePolicy.HasRecordedProgress(legacy));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(legacy));
    }

    [Fact]
    public void NewR50Record_RoundTripsAllProgressAndPauseFieldsThroughJson()
    {
        var original = Measured();
        original.PausedAtCapture = true;
        original.PauseCandidateAtCapture = true;
        var json = JsonSerializer.Serialize(original);
        var read = JsonSerializer.Deserialize<FoleyLiveVoice>(json)!;
        Assert.True(FoleyPausePolicy.HasRecordedProgress(read));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(read));
        Assert.Equal(original.PlaybackPositionSeconds, read.PlaybackPositionSeconds);
        Assert.Equal(original.StreamLengthSeconds, read.StreamLengthSeconds);
        Assert.Equal(original.PitchScale, read.PitchScale);
        Assert.Equal(original.PlayedWallSeconds, read.PlayedWallSeconds);
        Assert.True(read.PausedAtCapture);
        Assert.True(read.PauseCandidateAtCapture);
        Assert.Equal(original.RemainingUpdates, read.RemainingUpdates);
        Assert.True(read.PlayingAtCapture);
    }

    [Fact]
    public void IsValidLiveVoice_RejectsInconsistentOrNonFiniteMeasuredProgress()
    {
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(Measured()));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(Measured(pos: 0f)));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(Measured(pos: 0.743f)));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(Measured(pos: 0.80f))); // past the clip end
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(Measured(len: 0f)));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(Measured(pitch: 0f)));
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(Measured(pos: -0.5f))); // only the exact -1 sentinel means legacy
        // the legacy sentinel still requires the remaining progress fields to be finite
        var bad = Measured(); bad.PlaybackPositionSeconds = float.NaN;
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(bad));
        bad = Measured(); bad.StreamLengthSeconds = float.PositiveInfinity;
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(bad));
        bad = Measured(); bad.PitchScale = float.NaN;
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(bad));
        bad = Measured(); bad.PlayedWallSeconds = -1f;
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(bad));
        var legacy = new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 5, PlayedWallSeconds = float.NaN };
        Assert.False(FoleyPausePolicy.IsValidLiveVoice(legacy));
    }

    [Fact]
    public void Clone_CopiesMeasuredProgressAndPauseState()
    {
        var original = Measured();
        original.PausedAtCapture = true;
        original.PauseCandidateAtCapture = true;
        var clone = original.Clone();
        Assert.NotSame(original, clone);
        Assert.Equal(original.PlaybackPositionSeconds, clone.PlaybackPositionSeconds);
        Assert.Equal(original.StreamLengthSeconds, clone.StreamLengthSeconds);
        Assert.Equal(original.PitchScale, clone.PitchScale);
        Assert.Equal(original.PlayedWallSeconds, clone.PlayedWallSeconds);
        Assert.True(clone.PausedAtCapture);
        Assert.True(clone.PauseCandidateAtCapture);
        Assert.Equal(original.PlayingAtCapture, clone.PlayingAtCapture);
        clone.PlaybackPositionSeconds = 0.9f;
        Assert.Equal(0.398f, original.PlaybackPositionSeconds);
    }

    [Fact]
    public void ElapsedSinceCaptureSeconds_IsWallClockDelta_ZeroForLegacyOrBackwardsClock()
    {
        Assert.Equal(0d, FoleyPausePolicy.ElapsedSinceCaptureSeconds(0, 123456), 9);
        Assert.Equal(0d, FoleyPausePolicy.ElapsedSinceCaptureSeconds(-5, 123456), 9);
        Assert.Equal(0d, FoleyPausePolicy.ElapsedSinceCaptureSeconds(1000, 1000), 9);
        Assert.Equal(0d, FoleyPausePolicy.ElapsedSinceCaptureSeconds(2000, 1000), 9);
        Assert.Equal(0.251d, FoleyPausePolicy.ElapsedSinceCaptureSeconds(1000, 1251), 9);
        Assert.Equal(1.5d, FoleyPausePolicy.ElapsedSinceCaptureSeconds(1_700_000_000_000, 1_700_000_001_500), 9);
        Assert.Equal(86400d, FoleyPausePolicy.ElapsedSinceCaptureSeconds(1, long.MaxValue), 9);
    }

    [Fact]
    public void AdvancePlaybackPosition_NonLoopAddsElapsedTimesPitch_AndClampsToClipLengthWhenTailEnded()
    {
        // M2 measured snapshot: plant_placed at 0.398 s of a 0.743 s clip, 251 ms of replay wall time.
        Assert.Equal(0.649f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 1f, 0.398, 0.251, false), 4);
        Assert.Equal(0.398f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 1f, 0.398, 0d, false), 4);
        // Negative / missing elapsed contributes nothing; a negative captured position means the start.
        Assert.Equal(0.398f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 1f, 0.398, -2d, false), 4);
        Assert.Equal(0.1f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 1f, -1d, 0.1, false), 4);
        // pitch 2 consumes two stream seconds per wall second.
        Assert.Equal(0.5f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 2f, 0.1, 0.2, false), 4);
        // A non-loop voice whose tail ended returns exactly clipSeconds as the "already ended" sentinel.
        Assert.Equal(0.743f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 1f, 0.70, 0.1, false), 4);
        Assert.Equal(0.743f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 1f, 0.80, 0d, false), 4);
        Assert.Equal(0f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0d, 1f, 0.2, 0.1, false), 4);
    }

    [Fact]
    public void AdvancePlaybackPosition_LoopWrapsInsideClip()
    {
        Assert.Equal(0.25f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.75, 1f, 0.5, 0.5, true), 4);
        Assert.Equal(0.125f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.75, 1f, 0.5, 0.375, true), 4);
        // pitch 2 doubles the stream advance before wrapping.
        Assert.Equal(0.25f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.75, 2f, 0.5, 0.25, true), 4);
        var wrapped = FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.75, 1f, 0.5, 10d, true);
        Assert.InRange(wrapped, 0f, 0.75f);
        Assert.Equal(0f, wrapped, 4); // 0.5 + 10 = 10.5 = 14*0.75 -> wraps exactly to 0
        Assert.Equal(0f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0d, 1f, 0.5, 10d, true), 4);
    }

    [Fact]
    public void WouldBePlayingAt_FollowsRealEndTime_ForPauseStartedAfterCapture()
    {
        // M2: at capture pos 0.398 / clip 0.743; a pause beginning 0.251 s later finds the voice still playing.
        Assert.True(FoleyPausePolicy.WouldBePlayingAt(0.743, 1f, 0.398, 0.251, false));
        Assert.True(FoleyPausePolicy.WouldBePlayingAt(0.743, 1f, 0.398, 0.344, false));
        // ...but 0.345 s later the real stream has just ended, so it would not be a pause candidate.
        Assert.False(FoleyPausePolicy.WouldBePlayingAt(0.743, 1f, 0.398, 0.345, false));
        Assert.False(FoleyPausePolicy.WouldBePlayingAt(0.743, 1f, 0.398, 0.4, false));
        // pitch 2: 0.1 + 0.3*2 = 0.7 still playing; 0.322*2 + 0.1 = 0.744 ended.
        Assert.True(FoleyPausePolicy.WouldBePlayingAt(0.743, 2f, 0.1, 0.3, false));
        Assert.False(FoleyPausePolicy.WouldBePlayingAt(0.743, 2f, 0.1, 0.322, false));
        // loops never end by themselves; invalid clips do not play.
        Assert.True(FoleyPausePolicy.WouldBePlayingAt(0.743, 1f, 0.5, 9999d, true));
        Assert.False(FoleyPausePolicy.WouldBePlayingAt(0d, 1f, 0.5, 0d, false));
    }

    [Fact]
    public void M2_ShortPauseThenUnpausedCapture_RealProgressMakesTheNextPauseEndBothLikeNormal()
    {
        // Captured after the 0.242 s short pause: tick life says 72 updates left (0.72 s),
        // the measured stream position is 0.398 s of a 0.743 s clip. The fresh replay takes 0.251 s.
        const int remainingTicks = 72;
        const double clip = 0.743;
        var legacyFrom = FoleyPausePolicy.ResumePositionSeconds(clip, 1f, remainingTicks, false);
        Assert.Equal(0.023f, legacyFrom, 4); // the old tick-only start (reproduced R49A-01 / M2)

        var advanced = FoleyPausePolicy.AdvancePlaybackPositionSeconds(clip, 1f, 0.398, 0.251, false);
        Assert.Equal(0.649f, advanced, 4);
        // The old tick-only replay restarts at 0.023 and would still be Playing after the next 0.300 s pause.
        var legacyAfterPause = FoleyPausePolicy.AdvancePlaybackPositionSeconds(clip, 1f, legacyFrom, 0.251 + 0.300, false);
        Assert.Equal(0.574f, legacyAfterPause, 4);
        Assert.True(legacyAfterPause < clip);
        // The measured replay is at 0.649 at the same moment; 0.300 s later its tail has ended.
        Assert.True(FoleyPausePolicy.WouldBePlayingAt(clip, 1f, 0.398, 0.251, false));
        Assert.False(FoleyPausePolicy.WouldBePlayingAt(clip, 1f, 0.398, 0.251 + 0.300, false));
        Assert.Equal((float)clip, FoleyPausePolicy.AdvancePlaybackPositionSeconds(clip, 1f, 0.398, 0.251 + 0.300, false), 4);
    }

    [Fact]
    public void M1_PausedCapture_KeepsMeasuredPositionAndCapturedPauseCandidate_EvenIfTailEndsBeforeRestore()
    {
        // Captured 0.386 s into the clip while the tree was paused (tick frozen, audio keeps playing).
        var pausedCapture = Measured(pos: 0.386f, len: 0.743f, pitch: 1f, remaining: 75);
        pausedCapture.PausedAtCapture = true;
        pausedCapture.PauseCandidateAtCapture = true;
        Assert.True(FoleyPausePolicy.HasRecordedProgress(pausedCapture));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(pausedCapture));
        // The snapshot tick still says 75 updates (0.75 s) remain, but the real stream only has 0.357 s.
        Assert.Equal(75, pausedCapture.RemainingUpdates);
        Assert.True(FoleyPausePolicy.WouldBePlayingAt(0.743, 1f, pausedCapture.PlaybackPositionSeconds, 0.30, false));
        // By the time a paused replay finishes 0.40 s after capture, the tail has ended.
        Assert.False(FoleyPausePolicy.WouldBePlayingAt(0.743, 1f, pausedCapture.PlaybackPositionSeconds, 0.40, false));
        Assert.Equal(0.743f, FoleyPausePolicy.AdvancePlaybackPositionSeconds(0.743, 1f, pausedCapture.PlaybackPositionSeconds, 0.40, false), 4);
        // The captured pause candidate stays true for this same pause, so the next unpause still marks PendingRelease.
        Assert.True(pausedCapture.PauseCandidateAtCapture);
        Assert.True(pausedCapture.PausedAtCapture);
        // A legacy r49 row of this name has no measured progress and no pause state.
        var legacy = new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 75, PlayingAtCapture = true };
        Assert.False(FoleyPausePolicy.HasRecordedProgress(legacy));
        Assert.False(legacy.PauseCandidateAtCapture);
    }
}

