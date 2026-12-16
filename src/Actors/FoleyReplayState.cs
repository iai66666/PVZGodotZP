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
}
