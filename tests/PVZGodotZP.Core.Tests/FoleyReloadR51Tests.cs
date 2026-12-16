using System;
using System.Text.Json;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r51 / R50A-01 + R50A-02: a snapshot captured while the tree was paused belongs to that
/// logical pause even when it is reloaded by another process (or after the original pause ended).
/// The new AudioDirector only observes the resume-prompt pause after the capture UTC, so the
/// recorded PauseCandidateAtCapture must stay authoritative; otherwise an elapsed-downtime
/// tail end loses the candidate and the next same-type request never releases the slot
/// (PendingRelease / variant / shared-RNG / journal divergence). These pure contracts also pin
/// the legacy r48 migration boundary: a slot already queued in FoleyPending stays silent.
/// </summary>
public class FoleyReloadR51Tests
{
    // Values from critic-r50-a's saved mid-pause snapshot (headless Dummy run).
    private const long CapturedUnix = 1_797_413_078_409L;
    private const long OriginalPauseStart = CapturedUnix - 18_000L;
    private const long FreshProcessPauseStart = CapturedUnix + 4_685L;

    private static FoleyLiveVoice PausedCandidate(float pos = 0.189f, float len = 0.743f, float pitch = 1f,
        int remaining = 75, bool looping = false, bool playing = true, bool candidate = true) => new()
    {
        FoleyType = 7,
        SlotIndex = 0,
        RemainingUpdates = looping ? -1 : remaining,
        Looping = looping,
        PlayingAtCapture = playing,
        PlaybackPositionSeconds = playing ? pos : -1f,
        StreamLengthSeconds = len,
        PitchScale = pitch,
        PlayedWallSeconds = playing ? pos / pitch : -1f,
        PausedAtCapture = true,
        PauseCandidateAtCapture = candidate,
    };

    private static FoleyLiveVoice RunningVoice(float pos = 0.398f, float len = 0.743f, float pitch = 1f,
        int remaining = 72, bool looping = false, bool playing = true) => new()
    {
        FoleyType = 7,
        SlotIndex = 0,
        RemainingUpdates = looping ? -1 : remaining,
        Looping = looping,
        PlayingAtCapture = playing,
        PlaybackPositionSeconds = playing ? pos : -1f,
        StreamLengthSeconds = len,
        PitchScale = pitch,
        PlayedWallSeconds = playing ? pos / pitch : -1f,
        PausedAtCapture = false,
        PauseCandidateAtCapture = false,
    };

    [Fact]
    public void IsSavedPauseCandidate_OnlyForMeasuredPausedCandidates()
    {
        Assert.True(FoleyPausePolicy.IsSavedPauseCandidate(PausedCandidate()));
        // An ended pause candidate saved while paused no longer carries measured progress
        // (position=-1, PlayingAtCapture=false) but is still a saved pause candidate.
        var ended = PausedCandidate(playing: false);
        Assert.False(FoleyPausePolicy.HasRecordedProgress(ended));
        Assert.True(FoleyPausePolicy.IsSavedPauseCandidate(ended));
        Assert.False(FoleyPausePolicy.IsSavedPauseCandidate(PausedCandidate(candidate: false)));
        Assert.False(FoleyPausePolicy.IsSavedPauseCandidate(RunningVoice()));
        var legacy = new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 75, PlayingAtCapture = true };
        Assert.False(FoleyPausePolicy.IsSavedPauseCandidate(legacy));
        Assert.False(FoleyPausePolicy.IsSavedPauseCandidate(null));
    }

    [Fact]
    public void SavedPauseCandidateQueuesPendingReleaseOnlyWhenItsStreamIsNoLongerPlayingAtRestore()
    {
        var saved = PausedCandidate();
        // Still Playing after a short restore gap: remains only a candidate (no release yet).
        Assert.False(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(saved, pendingRelease: false, isPlayingNow: true));
        // Downtime crossed the tail (or the voice had already ended while paused): queue PendingRelease.
        Assert.True(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(saved, pendingRelease: false, isPlayingNow: false));
        Assert.True(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(saved, pendingRelease: true, isPlayingNow: false));
        Assert.True(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(PausedCandidate(playing: false), pendingRelease: false, isPlayingNow: false));
        // A non-candidate paused voice and an unpaused-capture run are not promoted by this path.
        Assert.False(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(PausedCandidate(candidate: false), pendingRelease: false, isPlayingNow: false));
        Assert.False(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(RunningVoice(), pendingRelease: false, isPlayingNow: false));
        Assert.False(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(null, pendingRelease: false, isPlayingNow: false));
    }

    [Fact]
    public void FreshProcessLaterPauseStart_KeepsSavedPauseCandidate_EvenAfterDowntimePassedTheTail()
    {
        // R50A-01 precondition: 4.685 s of downtime after capture (critic-r50-a windowed age).
        var voice = PausedCandidate();
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(voice));
        const double clip = 0.743;
        const double pos = 0.189;
        // A new process only starts its resume-prompt pause after the capture UTC. Feeding that
        // later pause-start to the r50 WouldBePlayingAt reconstruction says 'not a candidate'...
        var laterPauseDelay = (FreshProcessPauseStart - CapturedUnix) / 1000d;
        Assert.False(FoleyPausePolicy.WouldBePlayingAt(clip, 1f, pos, laterPauseDelay, false));
        // ...but the snapshot already says this voice was a candidate when its own pause began.
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(voice, clip, 1f, pos, CapturedUnix,
            FreshProcessPauseStart, pausedNow: true, isPlayingNow: false, looping: false));
        // The saved flag is authoritative: a non-candidate paused voice is not promoted.
        Assert.False(FoleyPausePolicy.WouldRestorePauseCandidate(PausedCandidate(candidate: false), clip, 1f, pos,
            CapturedUnix, FreshProcessPauseStart, pausedNow: true, isPlayingNow: true, looping: false));
    }

    [Fact]
    public void SameProcessContinuingPause_UsesSavedCandidate_NotCurrentStreamState()
    {
        var voice = PausedCandidate();
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(voice, 0.743, 1f, 0.189, CapturedUnix,
            OriginalPauseStart, pausedNow: true, isPlayingNow: true, looping: false));
        // r50 same-pause behaviour is preserved: even a still-Playing voice that was not a
        // candidate at capture stays a non-candidate.
        Assert.False(FoleyPausePolicy.WouldRestorePauseCandidate(PausedCandidate(candidate: false), 0.743, 1f, 0.189,
            CapturedUnix, OriginalPauseStart, pausedNow: true, isPlayingNow: true, looping: false));
    }

    [Fact]
    public void UnpausedCapture_RebuildsCandidateFromRealProgressAtTheLaterPauseStart()
    {
        // r50 M3 unchanged: captured while running, pause begins 251 ms later (still playing)
        // vs 400 ms later (the 0.398 s + 0.400 s stream already ended before that pause).
        var voice = RunningVoice();
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(voice, 0.743, 1f, 0.398, CapturedUnix,
            CapturedUnix + 251, pausedNow: true, isPlayingNow: false, looping: false));
        Assert.False(FoleyPausePolicy.WouldRestorePauseCandidate(voice, 0.743, 1f, 0.398, CapturedUnix,
            CapturedUnix + 400, pausedNow: true, isPlayingNow: false, looping: false));
        // A voice that was not PlayingAtCapture is never a candidate.
        Assert.False(FoleyPausePolicy.WouldRestorePauseCandidate(RunningVoice(playing: false), 0.743, 1f, 0.398,
            CapturedUnix, CapturedUnix + 251, pausedNow: true, isPlayingNow: false, looping: false));
        // A loop never ends by itself, so a later pause still finds it playing.
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(RunningVoice(pos: 0.3f, len: 2.12f, remaining: -1, looping: true),
            2.12, 1f, 0.3, CapturedUnix, CapturedUnix + 60_000, pausedNow: true, isPlayingNow: false, looping: true));
    }

    [Fact]
    public void WouldRestorePauseCandidate_RequiresPausedNow_AndLegacyRowsFallBackToRealPlaying()
    {
        Assert.False(FoleyPausePolicy.WouldRestorePauseCandidate(PausedCandidate(), 0.743, 1f, 0.189, CapturedUnix,
            FreshProcessPauseStart, pausedNow: false, isPlayingNow: true, looping: false));
        // pre-r50 live rows carry no capture timestamp: legacy best-effort real state only.
        var legacy = new FoleyLiveVoice { FoleyType = 7, SlotIndex = 0, RemainingUpdates = 75, PlayingAtCapture = true };
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(legacy, 0.743, 1f, 0d, 0, 1234,
            pausedNow: true, isPlayingNow: true, looping: false));
        Assert.False(FoleyPausePolicy.WouldRestorePauseCandidate(legacy, 0.743, 1f, 0d, 0, 1234,
            pausedNow: true, isPlayingNow: false, looping: false));
        Assert.False(FoleyPausePolicy.WouldRestorePauseCandidate(null, 0.743, 1f, 0d, CapturedUnix,
            FreshProcessPauseStart, pausedNow: true, isPlayingNow: true, looping: false));
    }

    [Fact]
    public void FreshProcessReload_LongDowntime_EndsTailButSavedCandidateStillResolvesToPendingRelease()
    {
        var voice = PausedCandidate();
        var elapsed = FoleyPausePolicy.ElapsedSinceCaptureSeconds(CapturedUnix, CapturedUnix + 18_155);
        // The tail is already over after the downtime: the stream is not restarted...
        var advanced = FoleyPausePolicy.AdvancePlaybackPositionSeconds(voice.StreamLengthSeconds, voice.PitchScale,
            voice.PlaybackPositionSeconds, elapsed, voice.Looping);
        Assert.Equal(voice.StreamLengthSeconds, advanced, 4);
        Assert.True(voice.StreamLengthSeconds - advanced < 0.0001f);
        // ...but the saved pause candidate is carried into the resume-prompt pause.
        Assert.True(FoleyPausePolicy.IsSavedPauseCandidate(voice));
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(voice, voice.StreamLengthSeconds, voice.PitchScale,
            voice.PlaybackPositionSeconds, CapturedUnix, FreshProcessPauseStart, pausedNow: true,
            isPlayingNow: false, looping: false));
        // At unpause the restored candidate is not Playing -> PendingRelease (normal truth table).
        Assert.True(FoleyPausePolicy.ShouldScheduleRelease(voice.PauseCandidateAtCapture, playingAtUnpause: false,
            stillCurrentAudibleSlot: true));
        // r51 restore queues that release immediately for the ended saved candidate.
        Assert.True(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(voice, pendingRelease: false, isPlayingNow: false));
        Assert.Equal(0x01, FoleyPausePolicy.PendingSlotMask(new[] { true, false, false, false, false, false, false, false }));
        // Losing the candidate is exactly the R50A-01 divergence: nothing becomes pending and the
        // next same-type request cannot release the finished slot.
        Assert.False(FoleyPausePolicy.ShouldScheduleRelease(false, playingAtUnpause: false, stillCurrentAudibleSlot: true));
    }

    [Fact]
    public void FreshProcessReload_ShortDowntime_RestoresPlaybackFromRealProgressAndKeepsCandidate()
    {
        // If the reload happens before the saved tail would have ended, the logical pause is still
        // audibly continuing: restart at the measured position advanced by the real elapsed time.
        var voice = PausedCandidate();
        var elapsed = 0.05d;
        var advanced = FoleyPausePolicy.AdvancePlaybackPositionSeconds(voice.StreamLengthSeconds, voice.PitchScale,
            voice.PlaybackPositionSeconds, elapsed, voice.Looping);
        Assert.Equal(0.239f, advanced, 4);
        Assert.True(advanced < voice.StreamLengthSeconds - 0.0001f); // has tail -> Play(advanced)
        Assert.True(FoleyPausePolicy.ShouldRestorePlayback(voice));
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(voice, voice.StreamLengthSeconds, voice.PitchScale,
            voice.PlaybackPositionSeconds, CapturedUnix, FreshProcessPauseStart, pausedNow: true,
            isPlayingNow: true, looping: false));
        // Short prompt unpause: still Playing -> candidate clears without PendingRelease (r50 M1/C).
        Assert.False(FoleyPausePolicy.ShouldScheduleRelease(voice.PauseCandidateAtCapture, playingAtUnpause: true,
            stillCurrentAudibleSlot: true));
        Assert.False(FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(voice, pendingRelease: false, isPlayingNow: true));
        // Loops wrap inside the clip and are still playing after any downtime.
        var loop = PausedCandidate(pos: 0.3f, len: 2.12f, remaining: -1, looping: true);
        var loopAdvanced = FoleyPausePolicy.AdvancePlaybackPositionSeconds(2.12, 1f, 0.3, 5.0, true);
        Assert.InRange(loopAdvanced, 0f, 2.12f);
        Assert.Equal(1.06f, loopAdvanced, 4);
        Assert.True(FoleyPausePolicy.ShouldRestorePlayback(loop));
    }

    [Fact]
    public void LegacyR48Synthesis_SkipsSlotsAlreadyQueuedInPendingRelease()
    {
        // Plain legacy survivor without a pending entry still migrates to an audible body.
        Assert.True(FoleyPausePolicy.ShouldSynthesizeLegacyPlayback(alreadySounded: false, tickLive: true, pendingRelease: false));
        // R50A-02: a tick-live slot whose ended pause candidate is in FoleyPending must stay silent
        // until the next same-type request consumes that release.
        Assert.False(FoleyPausePolicy.ShouldSynthesizeLegacyPlayback(alreadySounded: false, tickLive: true, pendingRelease: true));
        // Explicit live restoration and non-live slots are never overwritten by the legacy pass.
        Assert.False(FoleyPausePolicy.ShouldSynthesizeLegacyPlayback(alreadySounded: true, tickLive: true, pendingRelease: false));
        Assert.False(FoleyPausePolicy.ShouldSynthesizeLegacyPlayback(alreadySounded: true, tickLive: true, pendingRelease: true));
        Assert.False(FoleyPausePolicy.ShouldSynthesizeLegacyPlayback(alreadySounded: false, tickLive: false, pendingRelease: false));
        Assert.False(FoleyPausePolicy.ShouldSynthesizeLegacyPlayback(alreadySounded: false, tickLive: false, pendingRelease: true));
    }

    [Fact]
    public void PausedEndedCandidate_IsValidLegacyProgressRow_StaysCandidateButIsNeverReplayedAsPlaying()
    {
        // ExportLiveAudibleVoices stores no measured position for a paused candidate whose clip
        // already ended (position=-1, PlayedWallSeconds=-1) but still records PausedAtCapture and
        // PauseCandidateAtCapture. That row is valid and its saved candidate still matters.
        var ended = PausedCandidate(playing: false);
        Assert.False(FoleyPausePolicy.HasRecordedProgress(ended));
        Assert.True(FoleyPausePolicy.IsValidLiveVoice(ended));
        Assert.True(FoleyPausePolicy.IsSavedPauseCandidate(ended));
        Assert.False(FoleyPausePolicy.ShouldRestorePlayback(ended));
        Assert.True(FoleyPausePolicy.WouldRestorePauseCandidate(ended, 0.743, 1f,
            (double)FoleyPausePolicy.ResumePositionSeconds(0.743, 1f, 75, false), CapturedUnix,
            FreshProcessPauseStart, pausedNow: true, isPlayingNow: false, looping: false));
        // Same bridge into the r48 normal truth-table: candidate + not Playing at unpause => pending.
        Assert.True(FoleyPausePolicy.ShouldScheduleRelease(ended.PauseCandidateAtCapture, playingAtUnpause: false,
            stillCurrentAudibleSlot: true));
        // JSON round-trip keeps the saved pause fields and the -1 progress sentinel.
        var read = JsonSerializer.Deserialize<FoleyLiveVoice>(JsonSerializer.Serialize(ended))!;
        Assert.True(read.PausedAtCapture);
        Assert.True(read.PauseCandidateAtCapture);
        Assert.Equal(-1f, read.PlaybackPositionSeconds);
        Assert.False(FoleyPausePolicy.HasRecordedProgress(read));
        Assert.True(FoleyPausePolicy.IsSavedPauseCandidate(read));
    }
}
