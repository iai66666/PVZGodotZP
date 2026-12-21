using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r44 / R43A-02b,c — pure local 1.0.0.1051 PvzpFoley request semantics shared by
/// AudioDirector and the headless tests/oracle (no Godot types so Core.Tests can run it).
///
/// Local evidence (r10_cn.exe):
///   * PlayFoley wrapper 0x515240 (and PlayZombieAppearSound 0x530640, which inlines the
///     same sequence): when the row's pitchRange != 0 it calls RandFloat(pitchRange) at
///     0x515262 / 0x530684 / 0x5306e6 / 0x530744 BEFORE entering core 0x515020. That
///     shared-RNG token is consumed even when the core later drops the request.
///   * PlayFoleyPitch core 0x515020: ReleaseFinishedInstances → HasFoleyPlayedTooRecently
///     (0x514fe0) → if a non-loop row was played too recently return; → take first free
///     voice out of 8 (all live → return) → build candidate variants → call 0x5af400
///     = global shared Rand(candidate count) at 0x515188. The selected variant is one
///     31-bit shared token for every accepted request; blocked requests draw nothing.
///   * HasFoleyPlayedTooRecently 0x514fe0 scans all 8 voice slots of the SAME Foley
///     type: if any slot is active and (mUpdateCount - slot.startTime) &lt; 10 (signed
///     100 Hz update-count difference; both are App+0x484 mUpdateCount) it returns true.
///     So delta 0..9 is blocked and delta 10 is the first accepted boundary tick. It is
///     not a wall-clock millisecond timer, and a finished voice no longer blocks even
///     inside the 10-tick window.
///   * PlayFoleyPitch never sets a per-type gain for flags=0 rows: only the global SFX
///     volume applies (USES_MUSIC_VOLUME is not set for these six rows).
///   * r47 / R46A-01: core 0x515020 calls ReleaseFinishedInstances (0x514f70) BEFORE
///     HasFoleyPlayedTooRecently (0x514fe0). Every slot with mRefCount != 0 whose real
///     instance returns IsPlaying() == false is released there and can neither block the
///     guard nor occupy a voice. This matters after an in-game pause: LevelRuntime's
///     100 Hz update count is frozen while non-loop SFX players (ProcessMode=Always) play
///     to their natural end. Silent replay never starts a stream, so it has no wall-clock
///     end and remains governed by the r46 tick schedule only.
 ///   * r48 / R47A-01, R47A-02: AudioDirector applies that real-Playing release only at
 ///     the pause boundary (a candidate that was Playing when the tree paused and is
 ///     !Playing when it resumes becomes PendingRelease; the next same-type request
 ///     releases it before Plan). During unpaused play liveness is tick-only, so real
 ///     player jitter before tick expiry cannot move guard/RNG. Silence replay consumes
 ///     the normal run's recorded FoleyReleaseEvent journal/pending directives instead of
 ///     wall-clock state; see FoleyReplayState.cs. ShouldReleaseFinished below is the
 ///     original r47 pure predicate retained for explicit state inputs/tests.
///
/// The original DONT_REPEAT flag is 0 for all six r44 zombie rows (FOLEY 0xB GROAN,
/// 0xC BRAINS, 0x46 LOW_GROAN, 0x10 ZAMBONI, 0x33 DOLPHIN_APPEARS, 0x3C BALLOONINFLATE),
/// so every listed file is always a candidate.
/// </summary>
/// <param name="Active">Tick-scheduled liveness before the per-request release-finished pass (mRefCount != 0 in the r46 100 Hz model).</param>
/// <param name="StartUpdate">mUpdateCount stored when that voice started (voice slot +0xC).</param>
/// <param name="Sounded">r47: true only when this slot was really started by an audible request (Play()); silent replay slots never start a stream.</param>
/// <param name="Playing">Current AudioStreamPlayer.Playing for a really sounded slot.</param>
public readonly record struct FoleyVoiceState(bool Active, int StartUpdate, bool Sounded = false, bool Playing = false)
{
    /// <summary>
    /// r47: effective mRefCount after core 0x515020's pre-guard ReleaseFinishedInstances.
    /// A tick-live slot is released when its real stream has actually ended; silent replay
    /// slots (Sounded=false) remain governed by the r46 tick expiry only.
    /// </summary>
    public bool RemainsActive => Active && !(Sounded && !Playing);
}

/// <summary>Outcome of one FoleyRules.Plan call (all RNG draws already applied to the rng).</summary>
public readonly record struct FoleyAttempt(
    bool PitchDrawn,
    float PitchSemitones,
    bool VariantDrawn,
    int VariantIndex,
    int SlotIndex,
    bool Accepted,
    // r45: FOLEYFLAGS_ONE_AT_A_TIME found a live instance of this type. Original only
    // bumps its refcount and refreshes startTime (0x5150ad..0x5150c6): no Rand(N) draw,
    // no new stream. Pitch (if the wrapper drew one) was already consumed before core.
    bool Reused = false);

public static class FoleyRules
{
    /// <summary>Original MAX_FOLEY_INSTANCES: 8 voices per Foley type (stride 0xA4 = 4 + 8*0x14).</summary>
    public const int VoiceLimit = 8;

    /// <summary>Original 10 cs guard: (mUpdateCount - startTime) &lt; 10 blocks (0x515004..0x515007).</summary>
    public const int SameTypeGuardUpdates = 10;

    /// <summary>r46: wall-clock independent Foley lifetime clock (original update count is 100 Hz).</summary>
    public const int UpdatesPerSecond = 100;

    /// <summary>
    /// r46: deterministic lifetime of one accepted Foley instance in 100 Hz updates.
    /// Original SDLSoundInstance is released on its own playback end (refcount -> 0).
    /// Godot's AudioStreamPlayer.Playing follows wall clock, while a synchronous resume
    /// replay fast-forwards thousands of updates in milliseconds, so slot release must be
    /// scheduled from clip length and pitch in the SAME 100 Hz update count as the guard.
    /// Lifetime = ceil(clipSeconds / pitchScale * 100): the first update at/after real
    /// playback end. Always at least one update. Loop rows never expire by this value;
    /// they stay active until the original StopFoley point (FOLEY_DIGGER -> SodEndTick).
    /// </summary>
    public static int VoiceLifeUpdates(double clipSeconds, float pitchScale)
    {
        if (!(clipSeconds > 0d) || !(pitchScale > 0f)) return 1;
        var updates = Math.Ceiling(clipSeconds / pitchScale * UpdatesPerSecond - 1e-9);
        if (double.IsNaN(updates) || updates < 1d) return 1;
        if (updates >= int.MaxValue) return int.MaxValue;
        return (int)updates;
    }

    /// <summary>r46: expiry in the same update count; loop rows stay live until StopFoley.</summary>
    public static long SlotExpiresAt(int startUpdate, int lifetimeUpdates, bool loop) =>
        loop ? long.MaxValue : (long)startUpdate + Math.Max(1, lifetimeUpdates);

    /// <summary>r46: tick-scheduled slot liveness (Active means updateCount &lt; expiry for non-loop; loop until stopped).</summary>
    public static bool IsSlotLive(int updateCount, long expiresAtTick, bool looping) =>
        looping || updateCount < expiresAtTick;

    /// <summary>
    /// r47: pure predicate for original core 0x515020's ReleaseFinishedInstances (0x514f70)
    /// before HasFoleyPlayedTooRecently (0x514fe0): a tick-live slot that was really started
    /// and whose stream has actually stopped is released. r48 AudioDirector no longer feeds
    /// raw unpaused wall-clock state here; it only turns pause-ended candidates into
    /// PendingRelease (or applies the recorded replay journal) before Plan, so during normal
    /// play Plan receives truthful post-release tick-active voices. The predicate is kept
    /// unchanged for the r47 oracle truth table and explicit tests.
    /// </summary>
    public static bool ShouldReleaseFinished(bool tickActive, bool reallySounded, bool playing) =>
        tickActive && reallySounded && !playing;

    /// <summary>
    /// r46: local PvzpFoley::ApplyMusicVolume (0x515460) for FOLEYFLAGS_USES_MUSIC_VOLUME
    /// rows (only FOLEY_WINMUSIC 0x3B flags 0x08 in the modelled catalog). The original
    /// sets the sample volume to mMusicVolume / mSfxVolume because the SFX channel then
    /// applies mSfxVolume, so the audible result equals the Music volume. It checks
    /// mSfxVolume against 1e-6 and uses volume 0 below that. Godot's Sfx bus is already
    /// scaled by SfxVolume, so this per-voice dB gives the same effective gain.
    /// </summary>
    public static float UsesMusicVolumeDb(float musicVolume, float sfxVolume)
    {
        if (!(sfxVolume >= 1e-6f) || !(musicVolume > 0f)) return -80f;
        return MathF.Max(-80f, 20f * MathF.Log10(musicVolume / sfxVolume));
    }

    /// <summary>
    /// Local 0x514fe0 HasFoleyPlayedTooRecently: any Active slot of this Foley type whose
    /// signed (updateCount - StartUpdate) is &lt; 10 blocks non-loop playback.
    /// r47: a real voice that already finished (Sounded &amp;&amp; !Playing) is released first
    /// by 0x514f70, so RemainsActive is false and it never blocks the guard.
    /// </summary>
    public static bool IsBlockedByGuard(int updateCount, IReadOnlyList<FoleyVoiceState> voices)
    {
        ArgumentNullException.ThrowIfNull(voices);
        var count = Math.Min(voices.Count, VoiceLimit);
        for (var i = 0; i < count; i++)
        {
            var voice = voices[i];
            if (!voice.RemainsActive)
                continue;
            // 0x514ffc mov esi,[app+0x484]; 0x515002 sub esi,[eax]; 0x515004 cmp esi,0xa; 0x515007 jl
            var delta = unchecked(updateCount - voice.StartUpdate);
            if (delta < SameTypeGuardUpdates)
                return true;
        }
        return false;
    }

    /// <summary>
    /// One PlayFoley/PlayFoleyPitch request with the exact local RNG order: optional
    /// wrapper pitch draw first, then guard, then free-slot lookup, then the shared
    /// Rand(candidateCount) variant draw. The caller supplies the already-masked active
    /// slice and applies Accepted/SlotIndex/VariantIndex/PitchSemitones to its voices.
    /// r45: loop rows skip the 10-update guard (0x515057 test byte [ebx+0x30],1), and
    /// one-at-a-time rows (FOLEY_DIGGER flags 0x07) reuse a live instance without a draw.
    /// </summary>
    public static FoleyAttempt Plan(
        Mt19937 rng,
        int updateCount,
        IReadOnlyList<FoleyVoiceState> voices,
        int variantCount,
        float pitchRange,
        bool pitchBeforeCore,
        bool loop = false,
        bool oneAtATime = false,
        float explicitPitchSemitones = 0f)
    {
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentNullException.ThrowIfNull(voices);

        var pitchDrawn = false;
        var pitch = 0f;
        // PlayFoley wrapper 0x515240 / PlayZombieAppearSound 0x530640: caller-side pitch draw.
        // Local RandFloat(range): float(rand31 / 2147483647.0 * range). Negative pitchRange rows
        // (BIGCHOMP -2, MELONIMPACT -5, BOWLINGIMPACT -3, ...) return a negative semitone offset
        // and still consume exactly one 31-bit draw before core.
        if (pitchBeforeCore && pitchRange != 0f)
        {
            pitch = (float)(rng.NextUInt31() / 2147483647.0 * pitchRange);
            pitchDrawn = true;
        }
        // r132: original PlayFoleyPitch(foley, thePitch) passes an explicit caller pitch
        // (LittleTrouble groans: RandRangeFloat(40,50) already drawn by Zombie::UpdatePlaying).
        // No extra RNG draw here; the caller pitch is the semitone value used by the voice.
        if (explicitPitchSemitones != 0f)
        {
            pitch += explicitPitchSemitones;
            pitchDrawn = true;
        }

        // Core 0x515020: ReleaseFinishedInstances (0x514f70) then guard (0x514fe0).
        // RemainsActive already applies that pre-guard release to finished real voices.
        // A guard-blocked request returns before the candidate loop / Rand(N) at 0x515188.
        // FOLEYFLAGS_LOOP rows bypass the guard entirely (0x515057 test byte [ebx+0x30],1).
        if (!loop && IsBlockedByGuard(updateCount, voices))
            return new FoleyAttempt(pitchDrawn, pitch, false, -1, -1, false);

        // FOLEYFLAGS_ONE_AT_A_TIME (0x515061..0x5150c6): a live instance of this type is
        // refreshed in place (refcount++ / startTime = updateCount) with no Rand(N) draw.
        var existing = Math.Min(voices.Count, VoiceLimit);
        if (oneAtATime)
        {
            for (var i = 0; i < existing; i++)
            {
                if (voices[i].RemainsActive)
                    return new FoleyAttempt(pitchDrawn, pitch, false, -1, i, true, true);
            }
        }

        // 0x515086..0x5150c7: first free slot out of 8; all live returns without Rand(N).
        var slot = -1;
        for (var i = 0; i < existing; i++)
        {
            if (!voices[i].RemainsActive)
            {
                slot = i;
                break;
            }
        }
        if (slot < 0 && existing < VoiceLimit)
            slot = existing;
        if (slot < 0 || variantCount <= 0)
            return new FoleyAttempt(pitchDrawn, pitch, false, -1, -1, false);

        // 0x515188 call 0x5af400: global shared Rand(candidate count).
        var variant = rng.NextBelow(variantCount);
        return new FoleyAttempt(pitchDrawn, pitch, true, variant, slot, true);
    }

    /// <summary>SDLSoundInstance::AdjustPitch(theNumSteps) = powf(1.0594630943592953, steps).</summary>
    public static float PitchScale(float semitones) =>
        semitones == 0f ? 1f : MathF.Pow(1.0594630943592953f, semitones);
}
