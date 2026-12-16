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

    public FoleyLiveVoice Clone() => new()
    {
        FoleyType = FoleyType,
        SlotIndex = SlotIndex,
        RemainingUpdates = RemainingUpdates,
        Looping = Looping,
        PlayingAtCapture = PlayingAtCapture,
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
        return voice.Looping ? voice.RemainingUpdates == -1 : voice.RemainingUpdates >= 0;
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
}
