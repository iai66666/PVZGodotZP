using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// r48 / R47A-01: one sparse, replayable pre-guard release directive recorded by a
/// normal runtime (original 0x515020 -> 0x514f70 ReleaseFinishedInstances before the
/// guard at 0x514fe0). It is keyed by the Foley type and the 0-based ordinal of a
/// request to that type on one FoleyBank, so a silent resume replay can apply exactly
/// the same slot releases at the same request without consulting wall-clock audio.
/// </summary>
public sealed class FoleyReleaseEvent
{
    public int FoleyType { get; set; }
    public int TypeRequestIndex { get; set; }
    /// <summary>Bits 0..7 = the 8 Foley voice slots released before this request's Plan.</summary>
    public int SlotMask { get; set; }

    public FoleyReleaseEvent Clone() => new()
    {
        FoleyType = FoleyType,
        TypeRequestIndex = TypeRequestIndex,
        SlotMask = SlotMask,
    };
}

/// <summary>
/// r48: a voice that really finished during an in-game pause but has not yet been
/// consumed by the next same-type request at snapshot time (0x514f70 runs lazily at
/// the next PlayFoleyPitch). A silent replay that reaches the same tick restores this
/// pending mask so its next request frees the same slots before the guard.
/// </summary>
public sealed class FoleyPendingRelease
{
    public int FoleyType { get; set; }
    public int SlotMask { get; set; }

    public FoleyPendingRelease Clone() => new()
    {
        FoleyType = FoleyType,
        SlotMask = SlotMask,
    };
}

/// <summary>
/// r49 / R48A-01: one still tick-live, originally audible ("Sounded") Foley voice at
/// snapshot time. r48 only replayed pause-ended release directives, so a fresh replay
/// bank left every surviving voice as a Sounded=false silent body; a later real pause
/// could never nominate it as PauseCandidate and never produced PendingRelease.
/// This record carries the audible origin plus the remaining 100 Hz life and the real
/// Playing observation at capture so FinishFoleyReplay can turn the replayed survivor
/// back into an audible playback body (Sounded=true, real stream restarted at the
/// remaining clip position) and the next pause resolves it exactly like the normal run.
/// </summary>
public sealed class FoleyLiveVoice
{
    public int FoleyType { get; set; }
    /// <summary>0..7 voice slot inside the per-type Foley pool.</summary>
    public int SlotIndex { get; set; }
    /// <summary>Remaining 100 Hz update life at the snapshot tick (ExpiresAt - tick); -1 for a loop.</summary>
    public int RemainingUpdates { get; set; }
    public bool Looping { get; set; }
    /// <summary>Real AudioStreamPlayer.Playing when captured (false when the clip had already ended early, was pending release, or was saved mid-pause after ending).</summary>
    public bool PlayingAtCapture { get; set; }

    // r50 / R49A-01: the 100 Hz tick freezes while the tree is paused, but AudioStreamPlayer
    // (ProcessMode.Always) keeps playing. RemainingUpdates alone therefore cannot tell where
    // the real stream is. New-format records also persist the measured progress at capture;
    // legacy r49 JSON without these fields keeps the default -1 / 0 values and falls back to
    // the tick-implied estimate only on that migration path.

    /// <summary>r50: real AudioStreamPlayer.GetPlaybackPosition() in stream seconds at capture; -1 = legacy/unknown or not playing.</summary>
    public float PlaybackPositionSeconds { get; set; } = -1f;
    /// <summary>r50: real Stream.GetLength() in seconds at capture; -1 = unknown.</summary>
    public float StreamLengthSeconds { get; set; } = -1f;
    /// <summary>r50: real AudioStreamPlayer.PitchScale at capture; 0 = legacy/unknown.</summary>
    public float PitchScale { get; set; } = 0f;
    /// <summary>r50: wall-clock seconds the voice had really played at capture (PlaybackPositionSeconds / PitchScale); -1 = unknown/not playing.</summary>
    public float PlayedWallSeconds { get; set; } = -1f;
    /// <summary>r50: GetTree().Paused when this voice was captured.</summary>
    public bool PausedAtCapture { get; set; }
    /// <summary>r50: the slot was a PauseCandidate (really Playing when the current pause began) at capture; meaningful only while PausedAtCapture.</summary>
    public bool PauseCandidateAtCapture { get; set; }

    public FoleyLiveVoice Clone() => new()
    {
        FoleyType = FoleyType,
        SlotIndex = SlotIndex,
        RemainingUpdates = RemainingUpdates,
        Looping = Looping,
        PlayingAtCapture = PlayingAtCapture,
        PlaybackPositionSeconds = PlaybackPositionSeconds,
        StreamLengthSeconds = StreamLengthSeconds,
        PitchScale = PitchScale,
        PlayedWallSeconds = PlayedWallSeconds,
        PausedAtCapture = PausedAtCapture,
        PauseCandidateAtCapture = PauseCandidateAtCapture,
    };
}

/// <summary>
/// r48 deterministic Foley lifecycle policy shared by AudioDirector and pure tests.
///
/// Normal unpaused play is tick-only: a voice is live while updateCount &lt; ExpiresAt
/// (the r46 100 Hz schedule derived from clip length/pitch). Real AudioStreamPlayer.Playing
/// is NEVER allowed to move the guard or the RNG while the game is running, because it
/// can stop a few milliseconds before or after the tick boundary (R47A-02).
///
/// The pause path keeps the original 0x514f70 result without that wall-clock leak:
/// when the tree pauses, only voices that are really Playing at that moment become
/// pause candidates; when the tree resumes, a candidate that is no longer Playing is
/// marked PendingRelease. The next same-type request releases those pending slots before
/// the guard (in the normal run, and from the recorded journal in a silent replay).
/// Slots that are still playing at resume stay purely tick scheduled, so subsequent
/// unpaused requests are deterministic again.
/// </summary>
public static class FoleyPausePolicy
{
    public const int VoiceSlotMask = (1 << FoleyRules.VoiceLimit) - 1;

    public static bool IsValidSlotMask(int mask) => mask >= 0 && (mask & ~VoiceSlotMask) == 0;

    /// <summary>0x514f70 equivalence restricted to the pause boundary.</summary>
    public static bool ShouldScheduleRelease(bool playingAtPauseStart, bool playingAtUnpause,
        bool stillCurrentAudibleSlot) =>
        playingAtPauseStart && stillCurrentAudibleSlot && !playingAtUnpause;

    /// <summary>Aggregate the recorded release mask for one (FoleyType, type request ordinal).</summary>
    public static int SlotsToReleaseAtRequest(int foleyType, int typeRequestIndex,
        IReadOnlyList<FoleyReleaseEvent>? journal)
    {
        if (journal == null) return 0;
        var mask = 0;
        for (var i = 0; i < journal.Count; i++)
        {
            var e = journal[i];
            if (e == null) continue;
            if (e.FoleyType != foleyType || e.TypeRequestIndex != typeRequestIndex) continue;
            mask |= e.SlotMask & VoiceSlotMask;
        }
        return mask;
    }

    public static int PendingSlotMask(IReadOnlyList<bool> pending, int slotCount = FoleyRules.VoiceLimit)
    {
        var mask = 0;
        if (pending == null) return 0;
        var count = Math.Min(Math.Min(pending.Count, slotCount), FoleyRules.VoiceLimit);
        for (var i = 0; i < count; i++)
            if (pending[i]) mask |= 1 << i;
        return mask;
    }

    /// <summary>r49: remaining tick-scheduled life of a still-live voice at the snapshot tick; -1 marks an open-ended loop.</summary>
    public static int RemainingUpdatesAt(int updateCount, long expiresAtTick, bool looping)
    {
        if (looping) return -1;
        var remaining = expiresAtTick - updateCount;
        if (remaining <= 0) return 0;
        if (remaining > int.MaxValue) return int.MaxValue;
        return (int)remaining;
    }

    /// <summary>r49: strict 8-slot / remaining-life validation for snapshot live-voice records.</summary>
    public static bool IsValidLiveVoice(FoleyLiveVoice? voice)
    {
        if (voice == null) return false;
        if (voice.FoleyType < 0 || voice.SlotIndex < 0 || voice.SlotIndex >= FoleyRules.VoiceLimit) return false;
        if (voice.Looping ? voice.RemainingUpdates != -1 : voice.RemainingUpdates < 0) return false;
        if (!float.IsFinite(voice.PlaybackPositionSeconds) || !float.IsFinite(voice.StreamLengthSeconds) ||
            !float.IsFinite(voice.PitchScale) || !float.IsFinite(voice.PlayedWallSeconds)) return false;
        if (voice.PlaybackPositionSeconds < 0f) return voice.PlaybackPositionSeconds == -1f; // r49 tick-only sentinel: measured progress unknown
        // r50 measured progress: position/length/pitch/played time must all be present and physical.
        if (!(voice.StreamLengthSeconds > 0f) || !(voice.PitchScale > 0f) || !(voice.PlayedWallSeconds >= 0f)) return false;
        return voice.PlaybackPositionSeconds <= voice.StreamLengthSeconds + 0.01f;
    }

    /// <summary>r49: only a voice whose real stream was still Playing at capture is restarted as audible playback.</summary>
    public static bool ShouldRestorePlayback(FoleyLiveVoice? voice) =>
        voice != null && voice.PlayingAtCapture && (voice.Looping || voice.RemainingUpdates > 0);

    /// <summary>
    /// r49: stream position (seconds) from which a replayed surviving voice must resume so
    /// its remaining audible wall time follows the original clip length: a voice with
    /// RemainingUpdates 75 at pitch 1 starts at the beginning of a 0.75 s clip; 40 left
    /// starts 0.35 s into it; the pitch-scaled path uses clip - remaining * pitch.
    /// </summary>
    public static float ResumePositionSeconds(double clipSeconds, float pitchScale, int remainingUpdates, bool looping)
    {
        if (looping) return 0f;
        if (!(clipSeconds > 0d)) return 0f;
        if (!(pitchScale > 0f)) pitchScale = 1f;
        var remainingSeconds = remainingUpdates / (double)FoleyRules.UpdatesPerSecond;
        var position = clipSeconds - remainingSeconds * pitchScale;
        if (!(position > 0d)) return 0f;
        if (position >= clipSeconds) return (float)clipSeconds;
        return (float)position;
    }

    /// <summary>r50: true when this record carries measured player progress (r50 format), not the r49 tick-implied estimate.</summary>
    public static bool HasRecordedProgress(FoleyLiveVoice? voice) =>
        voice != null && voice.PlaybackPositionSeconds >= 0f && voice.StreamLengthSeconds > 0f && voice.PitchScale > 0f;

    /// <summary>r50: wall-clock seconds between the snapshot capture timestamp and a later observation.
    /// Missing timestamps (legacy snapshots / direct-bank probes) and backwards clocks give 0.</summary>
    public static double ElapsedSinceCaptureSeconds(long capturedUnixMsec, long nowUnixMsec)
    {
        if (capturedUnixMsec <= 0 || nowUnixMsec <= capturedUnixMsec) return 0d;
        var seconds = (nowUnixMsec - capturedUnixMsec) / 1000d;
        // Clips are a few seconds at most; clamp absurd clock jumps for numeric sanity only.
        return seconds > 86400d ? 86400d : seconds;
    }

    /// <summary>r50: stream position after the real wall time elapsed since capture (advance = seconds * pitch).
    /// AudioStreamPlayer keeps playing while the tree is paused (ProcessMode.Always), so this is where the
    /// uninterrupted voice really is now. A non-loop result &gt;= clipSeconds means the tail already ended; a loop
    /// wraps inside [0, clipSeconds).</summary>
    public static float AdvancePlaybackPositionSeconds(double clipSeconds, float pitchScale, double positionSeconds,
        double elapsedSeconds, bool looping)
    {
        if (!(clipSeconds > 0d)) return 0f;
        if (!(pitchScale > 0f)) pitchScale = 1f;
        if (!(positionSeconds > 0d)) positionSeconds = 0d;
        var advanced = positionSeconds + (elapsedSeconds > 0d ? elapsedSeconds : 0d) * pitchScale;
        if (looping)
        {
            var wrapped = advanced % clipSeconds;
            if (wrapped < 0d) wrapped += clipSeconds;
            return wrapped >= clipSeconds ? 0f : (float)wrapped;
        }
        if (advanced >= clipSeconds) return (float)clipSeconds;
        return (float)advanced;
    }

    /// <summary>r50: would a voice at this captured position still be really playing at a pause that began
    /// elapsedSeconds after capture? A loop never ends by itself, so it stays playing while not stopped.</summary>
    public static bool WouldBePlayingAt(double clipSeconds, float pitchScale, double positionSeconds, double elapsedSeconds, bool looping)
    {
        if (looping) return true;
        if (!(clipSeconds > 0d)) return false;
        if (!(pitchScale > 0f)) pitchScale = 1f;
        if (!(positionSeconds > 0d)) positionSeconds = 0d;
        return positionSeconds + (elapsedSeconds > 0d ? elapsedSeconds : 0d) * pitchScale < clipSeconds;
    }

    /// <summary>r51 / R50A-01: a saved pause candidate (captured while the tree was paused and
    /// already marked as a candidate at capture). The flag belongs to the logical pause that was
    /// active at capture; it stays authoritative when that snapshot is reloaded after the pause
    /// ended (fresh process, return to menu, reopened window).</summary>
    public static bool IsSavedPauseCandidate(FoleyLiveVoice? voice) =>
        voice != null && voice.PausedAtCapture && voice.PauseCandidateAtCapture;

    /// <summary>r51 / R50A-01: a saved pause candidate whose stream is no longer really Playing at
    /// restore (the non-loop tail crossed during the capture-to-restore gap, or the voice had
    /// already ended while paused) is queued as PendingRelease immediately. The reloaded resume
    /// prompt is the logical continuation of the captured pause, so unpausing would resolve the
    /// candidate into exactly this release; queueing it up-front keeps the next same-type
    /// request's pre-guard release / RNG / journal identical without depending on a later
    /// pause-boundary observation and never revives an ended voice as audible playback.</summary>
    public static bool ShouldQueuePendingReleaseForRestoredPauseCandidate(FoleyLiveVoice? voice, bool pendingRelease,
        bool isPlayingNow) => IsSavedPauseCandidate(voice) && (pendingRelease || !isPlayingNow);

    /// <summary>r51 / R50A-01: the pause-candidate value restored for a live voice when
    /// FinishFoleyReplay runs while the tree is paused. The replay pause is the same logical pause
    /// as the one captured: a fresh process only starts observing it after the capture UTC, so its
    /// pause-start timestamp must not be used to recompute the candidate a second time.
    ///   - pre-r50 snapshots (no capture timestamp): legacy best-effort real Playing observation;
    ///   - captured while paused: the recorded PauseCandidateAtCapture is authoritative (r50 M1
    ///     same-process continuing pause, r51 reloaded snapshot / resume prompt);
    ///   - captured while running: rebuild from measured progress - would the real stream have been
    ///     Playing when the pause that began after capture started (r50 M3).</summary>
    public static bool WouldRestorePauseCandidate(FoleyLiveVoice? voice, double clipSeconds, float pitchScale,
        double basePosition, long capturedUnixMsec, long pauseStartedUnixMsec, bool pausedNow,
        bool isPlayingNow, bool looping)
    {
        if (!pausedNow || voice == null) return false;
        if (capturedUnixMsec <= 0) return isPlayingNow;
        if (voice.PausedAtCapture) return voice.PauseCandidateAtCapture;
        if (!voice.PlayingAtCapture) return false;
        var toPauseStart = pauseStartedUnixMsec > capturedUnixMsec
            ? (pauseStartedUnixMsec - capturedUnixMsec) / 1000d : 0d;
        return WouldBePlayingAt(clipSeconds, pitchScale, basePosition, toPauseStart, looping);
    }

    /// <summary>r51 / R50A-02: legacy r47/r48 migration synthesizes an audible body only for
    /// tick-live silent-replay slots that are not already queued as PendingRelease. A slot whose
    /// ended pause candidate is in FoleyPending must stay silent until the next same-type request
    /// consumes that release; starting a stream would resurrect a ghost voice.</summary>
    public static bool ShouldSynthesizeLegacyPlayback(bool alreadySounded, bool tickLive, bool pendingRelease) =>
        !alreadySounded && tickLive && !pendingRelease;
}
