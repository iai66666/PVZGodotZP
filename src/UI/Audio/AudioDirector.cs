using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Audio;

/// <summary>One optional music stem, played in sync with the main music (levels).</summary>
public sealed class MusicLayerState
{
    public string Track { get; init; } = "";
    public string? Path { get; init; }
    public double LoopOffsetSeconds { get; init; }
    public float VolumeDb { get; init; }
    public bool Loop { get; init; } = true;
}

/// <summary>Scene-independent music request. LoopOffsetSeconds is applied to the stream, StartAtSeconds only on the first Play.</summary>
public sealed class MusicState
{
    public string Track { get; init; } = "";
    public string? Path { get; init; }
    public AudioStream? Stream { get; init; }
    public double LoopOffsetSeconds { get; init; }
    public double StartAtSeconds { get; init; }
    public float VolumeDb { get; init; } = -6f;
    /// <summary>Fade-out duration for the outgoing tune when this request replaces it (crossfade tail).</summary>
    public float FadeSeconds { get; init; } = 1f;
    /// <summary>
    /// Optional fade-in for the NEW tune. Default 0: 1051 BGM start is immediate full volume
    /// (Music::PlayFromOffset -> PlayMusic + SetSongVolume(...1.0)/SetupVolumeForTune); no fade-in.
    /// Only explicit UI/store/preview fades set this.
    /// </summary>
    public float FadeInSeconds { get; init; }
    public bool Loop { get; init; } = true;
    public bool RestartIfSame { get; init; }
    public IReadOnlyList<MusicLayerState> Layers { get; init; } = Array.Empty<MusicLayerState>();
}

/// <summary>
/// Global autoload audio owner: music with crossfade across scenes, persistent SFX,
/// UI clicks and level music layers/burst. Lives in the root so freeing a scene never
/// cuts a sound that is still playing.
/// </summary>
public partial class AudioDirector : Node
{
    public const string MusicBus = "Music";
    public const string SfxBus = "Sfx";
    private const float SilentDb = -80f;
    private const int SfxVoices = 16;
    private const int ClickVoices = 4;

    private static readonly string[] Roots =
    {
        // Level tracks first: "mainmusic" resolves to the 44.1 kHz battle_1_1 copy rather
        // than the 48 kHz startup_slice full mix. Startup-only tracks fall through.
        "res://assets_local/generated/battle_1_1",
        "res://assets_local/generated/battle_all",
        "res://assets_local/generated/startup_slice",
    };

    private static readonly string[] MusicTracks =
    {
        "menu", "title", "waterygraves", "waterygraves_pool", "chooseyourseeds", "chooseyourseeds_loop",
        "mainmusic", "nightmusic",
        // r40: original mainmusic.mo3 order segments rendered as loop-only OGGs.
        // loonboon = tune10 order 0xA6 (Wall-nut Bowling battle); conveyer = tune11
        // order 0xD4 (mainline conveyor tune); crazy_dave = tune7 order 0x98 (Dave leitmotif;
        // registered/resolvable, but shipped 1-5 intro uses ordinary chooseyourseeds since r52).
        "loonboon", "conveyer", "crazy_dave",
        // r141 W4: Fog Rigor Mormist (A: Music.cpp FOG tune4 order 0x7D) and Scary Potter Cerebrawl (order 0xB1).
        "fog_rigormormist", "cerebrawl",
        // W5 M0: Graze the Roof (Music.cpp ROOF tune order 0xB8, subsong 11); assets +
        // scheme are prepared but no level data references this track yet.
        "grazetheroof",
        // R165: Brainiac Maniac (Music.cpp FINAL_BOSS order 0x9E=158, subsong 8); 5-10 battle theme.
        "brainiac",
    };

    // Local PvzpFoley (0x515020 / 0x514fe0 / 0x514f70): every Foley type owns 8 instance
    // slots (FoleyTypeData stride 0xA4 = 8 * 0x14) and a non-looping Foley is suppressed
    // while ANY still-active slot of the same type has (mUpdateCount - startTime) < 10
    // in the 100 Hz update count (not wall-clock milliseconds). See FoleyRules.cs.

    // r45: Foley voice state lives in per-board banks. Each LevelRuntime creates its own
    // bank (LevelAudioBridge.BindBoardRandom -> NewFoleyBank), so a resumed replay neither
    // sees the still-active voices of the interrupted run nor mutates them: both runtimes
    // start from empty 8-slot tables and execute the exact same per-type guard/slot rules.
    // Direct AudioDirector.PlayCue/PlayCueWithBoardRandom calls (probes/tools) use the
    // process-wide DefaultBank, which is also what the legacy CueDef reflection exposes.
    public sealed class FoleyPool
    {
        public List<AudioStreamPlayer> Voices { get; } = new();
        /// <summary>Per-slot 100 Hz update count captured when that voice started (+0xC in local).</summary>
        public List<int> Starts { get; } = new();
        // r46: deterministic 100 Hz slot lifetime. Liveness is decoded ONLY from Starts and
        // these lists (never from AudioStreamPlayer.Playing): a non-loop slot is live while
        // updateCount < ExpiresAt[slot]; a loop slot stays live until StopFoley marks it done.
        public List<long> ExpiresAt { get; } = new();
        public List<int> Lifetimes { get; } = new();
        public List<bool> Looping { get; } = new();
        public List<bool> MusicVolume { get; } = new();
        public List<string> Files { get; } = new();
        public List<float> Pitches { get; } = new();
        /// <summary>
        /// r47: true iff this slot's current instance was really started (audible=true ->
        /// AudioStreamPlayer.Play()). Silent replay (audible=false) slots never start a
        /// stream and stay false, so their tick schedule is never mistaken for a wall-clock end.
        /// </summary>
        public List<bool> Sounded { get; } = new();
        /// <summary>r48: transient pause-boundary bookkeeping (was this audible slot really
        /// Playing when the tree paused?). Cleared on release, stop, or reuse.</summary>
        public List<bool> PauseCandidate { get; } = new();
        /// <summary>r48: an audible candidate that was found !Playing at unpause; the next
        /// same-type request performs 0x514f70 release on it before the guard.</summary>
        public List<bool> PendingRelease { get; } = new();
        /// <summary>r141 F-05: audible slot stopped on pause entry because its FoleyType has
        /// FOLEYFLAGS_MUTE_ON_PAUSE; PvzpFoley::GamePause restarts it on unpause.</summary>
        public List<bool> PausedForGamePause { get; } = new();

        /// <summary>Slots present in both legacy lists (external probes may clear Voices+Starts together).</summary>
        public int SlotCount => Math.Min(Voices.Count, Starts.Count);

        public void EnsureMetadata(int slot)
        {
            while (ExpiresAt.Count <= slot)
            {
                ExpiresAt.Add(0L); Lifetimes.Add(0); Looping.Add(false); MusicVolume.Add(false);
                Files.Add(string.Empty); Pitches.Add(1f); Sounded.Add(false);
                PauseCandidate.Add(false); PendingRelease.Add(false);
                PausedForGamePause.Add(false);
            }
        }

        /// <summary>r46/r48: tick-scheduled liveness; wall-clock audio .Playing is never consulted here. A real voice that ended during pause becomes PendingRelease at the pause boundary and is released by the next same-type request's 0x514f70 pass.</summary>
        public bool IsActive(int slot, int updateCount)
        {
            if (slot < 0 || slot >= SlotCount || slot >= FoleyRules.VoiceLimit) return false;
            if (Starts[slot] == int.MinValue) return false;
            return slot < ExpiresAt.Count &&
                   FoleyRules.IsSlotLive(updateCount, ExpiresAt[slot], slot < Looping.Count && Looping[slot]);
        }

        /// <summary>r47: whether this slot's current instance was started as real audio (not silent replay).</summary>
        public bool IsSounded(int slot) => slot >= 0 && slot < Sounded.Count && Sounded[slot];
        public bool IsPauseCandidate(int slot) => slot >= 0 && slot < PauseCandidate.Count && PauseCandidate[slot];
        public bool IsPendingRelease(int slot) => slot >= 0 && slot < PendingRelease.Count && PendingRelease[slot];

        /// <summary>
        /// r47 / R46A-01: original 0x514f70 clears mInstance/mRefCount for a finished
        /// instance. Drop the slot out of the tick schedule at <paramref name="updateCount"/>
        /// (same inactive representation as StopFoley), leaving its AudioStreamPlayer node
        /// allocated for the next free-slot reuse.
        /// </summary>
        public void ReleaseSlot(int slot, int updateCount)
        {
            if (slot < 0 || slot >= SlotCount || slot >= FoleyRules.VoiceLimit) return;
            EnsureMetadata(slot);
            Starts[slot] = int.MinValue;
            ExpiresAt[slot] = updateCount;
            Looping[slot] = false;
            Sounded[slot] = false;
            MusicVolume[slot] = false;
            PauseCandidate[slot] = false;
            PendingRelease[slot] = false;
            PausedForGamePause[slot] = false;
        }

        public int ActiveCount(int updateCount)
        {
            var count = 0;
            for (var i = 0; i < Math.Min(SlotCount, FoleyRules.VoiceLimit); i++)
                if (IsActive(i, updateCount)) count++;
            return count;
        }
    }

    public sealed class FoleyBank
    {
        private readonly Dictionary<int, FoleyPool> _pools = new();
        private readonly Dictionary<int, int> _typeRequestCounts = new();
        private Dictionary<(int FoleyType, int TypeRequestIndex), int>? _replayReleaseMasks;
        private bool _replayingReleaseJournal;
        /// <summary>r48: sparse per-(FoleyType, type-request ordinal) release directives produced
        /// by paused audible play. MidlevelSnapshot captures this journal; a fresh silent
        /// replay bank consumes the identical directives before its guards.</summary>
        public List<FoleyReleaseEvent> ReleaseJournal { get; } = new();
        public bool IsReplayingReleaseJournal => _replayingReleaseJournal;
        public FoleyPool GetPool(int foleyType)
        {
            if (!_pools.TryGetValue(foleyType, out var pool))
                _pools[foleyType] = pool = new FoleyPool();
            return pool;
        }
        public bool TryGetPool(int foleyType, out FoleyPool pool) => _pools.TryGetValue(foleyType, out pool!);
        public IEnumerable<FoleyPool> Pools => _pools.Values;
        public IEnumerable<KeyValuePair<int, FoleyPool>> PoolsByType => _pools;

        internal int NextTypeRequestIndex(int foleyType)
        {
            _typeRequestCounts.TryGetValue(foleyType, out var index);
            _typeRequestCounts[foleyType] = index + 1;
            return index;
        }

        internal int SlotsToReleaseForReplay(int foleyType, int typeRequestIndex)
        {
            if (!_replayingReleaseJournal || _replayReleaseMasks == null) return 0;
            return _replayReleaseMasks.TryGetValue((foleyType, typeRequestIndex), out var mask) ? mask : 0;
        }

        internal void RecordLiveRelease(int foleyType, int typeRequestIndex, int slotMask)
        {
            if (_replayingReleaseJournal || slotMask == 0) return;
            ReleaseJournal.Add(new FoleyReleaseEvent
            {
                FoleyType = foleyType,
                TypeRequestIndex = typeRequestIndex,
                SlotMask = slotMask & FoleyPausePolicy.VoiceSlotMask,
            });
        }

        internal void BeginReplayJournal(IEnumerable<FoleyReleaseEvent>? events)
        {
            ReleaseJournal.Clear();
            _typeRequestCounts.Clear();
            _replayReleaseMasks = new Dictionary<(int FoleyType, int TypeRequestIndex), int>();
            _replayingReleaseJournal = true;
            if (events == null) return;
            foreach (var item in events)
            {
                if (item == null) continue;
                var clone = item.Clone();
                clone.SlotMask &= FoleyPausePolicy.VoiceSlotMask;
                ReleaseJournal.Add(clone);
                var key = (clone.FoleyType, clone.TypeRequestIndex);
                _replayReleaseMasks.TryGetValue(key, out var existing);
                _replayReleaseMasks[key] = existing | clone.SlotMask;
            }
        }

        internal void EndReplayJournal()
        {
            _replayingReleaseJournal = false;
            _replayReleaseMasks = null;
        }

        public List<FoleyReleaseEvent> ExportReleaseJournal()
        {
            var copy = new List<FoleyReleaseEvent>(ReleaseJournal.Count);
            for (var i = 0; i < ReleaseJournal.Count; i++)
            {
                if (ReleaseJournal[i] != null) copy.Add(ReleaseJournal[i].Clone());
            }
            return copy;
        }

        /// <summary>r48: PendingRelease flags plus, when a snapshot is captured while the tree
        /// is still paused (real Leave Game save path), pause candidates already !Playing.
        /// Those are exactly the slots normal unpause would resolve to PendingRelease.</summary>
        public List<FoleyPendingRelease> ExportPendingReleases(bool includeEndedPauseCandidates = false)
        {
            var copy = new List<FoleyPendingRelease>();
            foreach (var pair in _pools)
            {
                var pool = pair.Value;
                var mask = FoleyPausePolicy.PendingSlotMask(pool.PendingRelease, pool.SlotCount);
                if (includeEndedPauseCandidates)
                {
                    var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
                    for (var i = 0; i < count; i++)
                    {
                        if (!pool.IsPauseCandidate(i)) continue;
                        if (!IsPlayerPlaying(pool.Voices[i])) mask |= 1 << i;
                    }
                }
                if (mask != 0) copy.Add(new FoleyPendingRelease { FoleyType = pair.Key, SlotMask = mask });
            }
            return copy;
        }

        internal void RestorePendingReleases(IEnumerable<FoleyPendingRelease>? pending)
        {
            if (pending == null) return;
            foreach (var item in pending)
            {
                if (item == null) continue;
                var mask = item.SlotMask & FoleyPausePolicy.VoiceSlotMask;
                for (var i = 0; i < FoleyRules.VoiceLimit; i++)
                {
                    if ((mask & (1 << i)) == 0) continue;
                    var pool = GetPool(item.FoleyType);
                    pool.EnsureMetadata(i);
                    pool.PendingRelease[i] = true;
                }
            }
        }

        /// <summary>r49 / R48A-01: still tick-live voices whose current instance was started
        /// audibly (Sounded). r48 only exported past releases, so replay left these as silent
        /// Sounded=false bodies that a later pause could never nominate. Ordered by type and
        /// slot for a stable snapshot payload; loop rows carry RemainingUpdates=-1 and every
        /// non-loop voice carries ExpiresAt-tick (its remaining 100 Hz life).
        /// r50: also records the measured real progress (playback position / clip length / pitch /
        /// already-played wall time), the tree pause state and the pause-candidate flag at capture.</summary>
        public List<FoleyLiveVoice> ExportLiveAudibleVoices(int updateCount, bool pausedAtCapture = false)
        {
            var copy = new List<FoleyLiveVoice>();
            var types = new List<int>(_pools.Keys);
            types.Sort();
            for (var t = 0; t < types.Count; t++)
            {
                var foleyType = types[t];
                var pool = _pools[foleyType];
                var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
                for (var i = 0; i < count; i++)
                {
                    if (!pool.IsSounded(i) || !pool.IsActive(i, updateCount)) continue;
                    var looping = i < pool.Looping.Count && pool.Looping[i];
                    var expiresAt = i < pool.ExpiresAt.Count ? pool.ExpiresAt[i] : 0L;
                    var player = i < pool.Voices.Count ? pool.Voices[i] : null;
                    var playing = IsPlayerPlaying(player);
                    var length = -1f;
                    var pitch = 1f;
                    var position = -1f;
                    var playedWall = -1f;
                    if (player is not null && GodotObject.IsInstanceValid(player))
                    {
                        if (player.PitchScale > 0f) pitch = player.PitchScale;
                        if (player.Stream is not null) length = (float)player.Stream.GetLength();
                        if (playing)
                        {
                            var raw = (double)player.GetPlaybackPosition();
                            if (raw < 0d) raw = 0d;
                            if (length > 0f && raw > length) raw = length;
                            position = (float)raw;
                            playedWall = (float)(raw / pitch);
                        }
                    }
                    copy.Add(new FoleyLiveVoice
                    {
                        FoleyType = foleyType,
                        SlotIndex = i,
                        RemainingUpdates = FoleyPausePolicy.RemainingUpdatesAt(updateCount, expiresAt, looping),
                        Looping = looping,
                        PlayingAtCapture = playing,
                        PlaybackPositionSeconds = position,
                        StreamLengthSeconds = length,
                        PitchScale = pitch,
                        PlayedWallSeconds = playedWall,
                        PausedAtCapture = pausedAtCapture,
                        PauseCandidateAtCapture = pausedAtCapture && pool.IsPauseCandidate(i),
                    });
                }
            }
            return copy;
        }

        /// <summary>r48: StopAllSfx immediately frees every Foley slot. Record the same
        /// effect as release directives for the next request of each affected type so a
        /// later snapshot replay does not keep stale tick-live voices.</summary>
        internal void RecordStopAllReleaseDirectives()
        {
            if (_replayingReleaseJournal) return;
            foreach (var pair in _pools)
            {
                var pool = pair.Value;
                var mask = 0;
                var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
                for (var i = 0; i < count; i++)
                {
                    if (pool.Starts[i] == int.MinValue) continue;
                    mask |= 1 << i;
                }
                if (mask == 0) continue;
                _typeRequestCounts.TryGetValue(pair.Key, out var index);
                ReleaseJournal.Add(new FoleyReleaseEvent
                {
                    FoleyType = pair.Key,
                    TypeRequestIndex = index,
                    SlotMask = mask,
                });
            }
        }
    }

    private static readonly FoleyBank DefaultBank = new();
    private readonly List<FoleyBank> _banks = new();

    /// <summary>Creates an isolated per-board Foley voice table (called once per LevelRuntime).</summary>
    public FoleyBank NewFoleyBank()
    {
        var bank = new FoleyBank();
        _banks.Add(bank);
        return bank;
    }

    /// <summary>r48: start feeding a fresh runtime bank the normal run's recorded 0x514f70
    /// release directives (from LevelMidlevelSnapshot). It becomes a live recording bank
    /// again after FinishFoleyReplay.</summary>
    public void ConfigureFoleyReplay(FoleyBank bank, IEnumerable<FoleyReleaseEvent>? releases)
    {
        ArgumentNullException.ThrowIfNull(bank);
        bank.BeginReplayJournal(releases);
    }

    /// <summary>r48: replay reached the snapshot tick; restore not-yet-consumed pause-ended
    /// slots and resume normal live journal recording for any later snapshot. (No live-voice
    /// restoration: retained for direct-bank probes that only feed the release journal.)</summary>
    public void FinishFoleyReplay(FoleyBank bank, IEnumerable<FoleyPendingRelease>? pending)
    {
        FinishFoleyReplay(bank, pending, null, 0);
    }

    /// <summary>r49 / r50: after replay reaches the snapshot tick, restore the surviving
    /// originally-audible voices (Sounded + real playback at the measured progress advanced
    /// by the wall time since capture), then the pending pause-ended slots, and turn the
    /// bank back into a live recording bank. Snapshots without r50 progress records take the
    /// explicit legacy migration path (tick-implied position, see SynthesizeLegacyLiveVoices).</summary>
    public void FinishFoleyReplay(FoleyBank bank, IEnumerable<FoleyPendingRelease>? pending,
        IEnumerable<FoleyLiveVoice>? liveVoices, int updateCount, long capturedUnixMsec = 0)
    {
        ArgumentNullException.ThrowIfNull(bank);
        var inside = IsInsideTree();
        if (inside) SyncFoleyPauseState(GetTree().Paused);
        var pausedNow = inside && GetTree().Paused;
        var nowUnixMsec = NowUnixMsec();
        var elapsedSeconds = FoleyPausePolicy.ElapsedSinceCaptureSeconds(capturedUnixMsec, nowUnixMsec);
        if (liveVoices != null)
        {
            // r51: the pending pause-ended releases are restored FIRST so that neither the live
            // restore nor legacy synthesis can start a stream for a slot the snapshot already
            // knew was finished and waiting for its next same-type request's 0x514f70 release.
            bank.RestorePendingReleases(pending);
            RestoreFoleyLiveVoices(bank, liveVoices, updateCount, elapsedSeconds, capturedUnixMsec, pausedNow);
            SynthesizeLegacyLiveVoices(bank, updateCount, elapsedSeconds, capturedUnixMsec, pausedNow);
        }
        else
        {
            bank.RestorePendingReleases(pending);
        }
        bank.EndReplayJournal();
    }

    private static long NowUnixMsec() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>r50: turn each replayed surviving voice back into an audible playback body.
    /// Sounded is restored for every recorded tick-live voice. A stream is restarted only when
    /// it was really Playing at capture and its tail has not ended in the wall time elapsed
    /// between capture and this restore: r50 uses the measured playback position/length/pitch
    /// (advanced by elapsed * pitch), legacy r49 rows fall back to the tick-implied position.
    /// The pause-candidate flag is rebuilt from the saved pause semantics: a voice captured
    /// while paused keeps its recorded candidate (the reloaded resume prompt is the same logical
    /// pause, even though this process only observes the pause after the capture UTC); a voice
    /// captured while running rebuilds whether it would still be playing when the later pause
    /// began. A reloaded paused candidate whose tail already ended stays Sounded but not Playing,
    /// keeps its saved candidate flag and is queued as PendingRelease at restore (r51), so both
    /// the resume-prompt unpause and the next same-type request resolve it like the normal run.</summary>
    private void RestoreFoleyLiveVoices(FoleyBank bank, IEnumerable<FoleyLiveVoice> liveVoices, int updateCount,
        double elapsedSeconds, long capturedUnixMsec, bool pausedNow)
    {
        foreach (var item in liveVoices)
        {
            if (item == null || item.FoleyType < 0) continue;
            if (item.SlotIndex < 0 || item.SlotIndex >= FoleyRules.VoiceLimit) continue;
            if (!bank.TryGetPool(item.FoleyType, out var pool)) continue;
            var slot = item.SlotIndex;
            if (slot >= pool.SlotCount) continue;
            pool.EnsureMetadata(slot);
            if (!pool.IsActive(slot, updateCount)) continue; // the replay did not leave this survivor tick-live
            pool.Sounded[slot] = true;
            pool.PauseCandidate[slot] = false;
            var looping = slot < pool.Looping.Count && pool.Looping[slot];
            var voice = slot < pool.Voices.Count ? pool.Voices[slot] : null;
            if (voice is null || !GodotObject.IsInstanceValid(voice) || voice.Stream is null) continue;
            var clipSeconds = voice.Stream.GetLength();
            var actualPitch = voice.PitchScale > 0f ? voice.PitchScale : 1f;
            var recorded = FoleyPausePolicy.HasRecordedProgress(item);
            var advancePitch = recorded && item.PitchScale > 0f ? item.PitchScale : actualPitch;
            double basePosition;
            if (recorded)
                basePosition = clipSeconds > 0d ? Math.Min(item.PlaybackPositionSeconds, clipSeconds) : item.PlaybackPositionSeconds;
            else
                basePosition = FoleyPausePolicy.ResumePositionSeconds(clipSeconds, actualPitch, item.RemainingUpdates, looping);
            var advanced = FoleyPausePolicy.AdvancePlaybackPositionSeconds(clipSeconds, advancePitch, basePosition, elapsedSeconds, looping);
            var hasTail = looping || advanced < clipSeconds - 0.0001f;
            if (FoleyPausePolicy.ShouldRestorePlayback(item) && !pool.IsPendingRelease(slot) && clipSeconds > 0d && hasTail && !voice.Playing)
            {
                voice.VolumeDb = pool.MusicVolume[slot] ? FoleyMusicVolumeDb() : 0f;
                voice.Play(advanced);
            }
            var playingNow = IsPlayerPlaying(voice);
            if (pausedNow)
                pool.PauseCandidate[slot] = FoleyPausePolicy.WouldRestorePauseCandidate(item, clipSeconds, advancePitch,
                    basePosition, capturedUnixMsec, _foleyPauseStartedUnixMsec, pausedNow: true, playingNow, looping);
            else if (FoleyPausePolicy.IsSavedPauseCandidate(item))
                // r51: production replays while the tree is still unpaused and only then sets the
                // resume-prompt pause (LevelScene.TryRestorePendingResume). Carry the saved
                // candidate into that logically-same pause; MarkPauseCandidates preserves it.
                pool.PauseCandidate[slot] = true;
            // r51: the saved candidate's tail already crossed during the capture-to-restore gap (or
            // it ended at capture). This is what the next unpause would queue as PendingRelease;
            // do it now so the pre-guard release/reward RNG/journal do not depend on observing the
            // resume-prompt pause boundary. A still-Playing restored voice stays only a candidate.
            if (FoleyPausePolicy.ShouldQueuePendingReleaseForRestoredPauseCandidate(item, pool.IsPendingRelease(slot), playingNow))
                pool.PendingRelease[slot] = true;
        }
    }

    /// <summary>r50 legacy migration (R49A-02): r47/r48 snapshots have no FoleyLiveVoices list at all
    /// and r49 rows may lack measured progress. Once the explicit records are restored, any still
    /// tick-live slot that the silent replay left Sounded=false is deterministically upgraded to an
    /// audible playback body at the tick-implied position (clip - remaining * 0.01 * pitch), advanced
    /// by elapsed wall time when the snapshot carries a capture timestamp. This repairs the silent-
    /// survivor PendingRelease/RNG divergence for old saves; the next capture stores measured r50
    /// progress, so the approximation is used once and the snapshot self-heals. Old snapshots have no
    /// record of pause wall time consumed before capture, so that one-time tick-implied estimate cannot
    /// be exact; all new captures do carry the real measurement.</summary>
    private void SynthesizeLegacyLiveVoices(FoleyBank bank, int updateCount, double elapsedSeconds,
        long capturedUnixMsec, bool pausedNow)
    {
        foreach (var pool in bank.Pools)
        {
            var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
            for (var slot = 0; slot < count; slot++)
            {
                var wasSounded = pool.IsSounded(slot);
                var tickLive = pool.IsActive(slot, updateCount);
                if (!FoleyPausePolicy.ShouldSynthesizeLegacyPlayback(wasSounded, tickLive, pool.IsPendingRelease(slot)))
                {
                    // r51 / R50A-02: this legacy slot is already queued in FoleyPending (an ended
                    // pause candidate waiting for the next same-type request's release). Give it
                    // the audible-origin metadata the normal run has, but leave the stream silent.
                    if (!wasSounded && tickLive)
                    {
                        pool.EnsureMetadata(slot);
                        pool.Sounded[slot] = true;
                        pool.PauseCandidate[slot] = false;
                    }
                    continue;
                }
                pool.EnsureMetadata(slot);
                pool.Sounded[slot] = true;
                pool.PauseCandidate[slot] = false;
                var looping = slot < pool.Looping.Count && pool.Looping[slot];
                var voice = slot < pool.Voices.Count ? pool.Voices[slot] : null;
                if (voice is null || !GodotObject.IsInstanceValid(voice) || voice.Stream is null) continue;
                var clipSeconds = voice.Stream.GetLength();
                var pitch = voice.PitchScale > 0f ? voice.PitchScale : 1f;
                var expiresAt = slot < pool.ExpiresAt.Count ? pool.ExpiresAt[slot] : 0L;
                var remaining = FoleyPausePolicy.RemainingUpdatesAt(updateCount, expiresAt, looping);
                var basePosition = (double)FoleyPausePolicy.ResumePositionSeconds(clipSeconds, pitch, remaining, looping);
                var advanced = FoleyPausePolicy.AdvancePlaybackPositionSeconds(clipSeconds, pitch, basePosition, elapsedSeconds, looping);
                var hasTail = looping || advanced < clipSeconds - 0.0001f;
                if (clipSeconds > 0d && hasTail && !voice.Playing)
                {
                    voice.VolumeDb = pool.MusicVolume[slot] ? FoleyMusicVolumeDb() : 0f;
                    voice.Play(advanced);
                }
                if (!pausedNow) continue;
                if (capturedUnixMsec <= 0)
                {
                    pool.PauseCandidate[slot] = IsPlayerPlaying(voice);
                }
                else
                {
                    var toPauseStart = _foleyPauseStartedUnixMsec > capturedUnixMsec
                        ? (_foleyPauseStartedUnixMsec - capturedUnixMsec) / 1000d : 0d;
                    pool.PauseCandidate[slot] = FoleyPausePolicy.WouldBePlayingAt(clipSeconds, pitch, basePosition, toPauseStart, looping);
                }
            }
        }
    }

    /// <summary>r48: snapshot-time export. Syncs the pause boundary first; if the save is
    /// taken while the tree is still paused, already-ended pause candidates are included as
    /// pending so a resumed replay releases them at the next same-type request.</summary>
    public List<FoleyPendingRelease> ExportFoleyPendingReleases(FoleyBank bank)
    {
        ArgumentNullException.ThrowIfNull(bank);
        var inside = IsInsideTree();
        if (inside) SyncFoleyPauseState(GetTree().Paused);
        return bank.ExportPendingReleases(inside && GetTree().Paused && _foleyPauseObserved);
    }

    /// <summary>r49/r50: snapshot-time export of still tick-live, originally audible voices.
    /// Syncs the pause boundary first so a mid-pause save exports the same candidate truth
    /// as ExportFoleyPendingReleases (ended candidates carry PlayingAtCapture=false) and records
    /// the real playback progress / pause state of every audible slot at capture.</summary>
    public List<FoleyLiveVoice> ExportFoleyLiveVoices(FoleyBank bank, int updateCount)
    {
        ArgumentNullException.ThrowIfNull(bank);
        var inside = IsInsideTree();
        var paused = inside && GetTree().Paused;
        if (inside) SyncFoleyPauseState(paused);
        return bank.ExportLiveAudibleVoices(updateCount, paused);
    }

    private sealed class CueDef
    {
        public CueDef(string[] files, float volumeDb, float pitchJitter = 0f, float pitchSemitonesUp = 0f,
            bool foley = false, bool foleyPitchBeforeCore = false, int foleyType = -1)
        {
            Files = files;
            VolumeDb = volumeDb;
            PitchJitter = pitchJitter;
            PitchSemitonesUp = pitchSemitonesUp;
            Foley = foley;
            FoleyPitchBeforeCore = foleyPitchBeforeCore;
            FoleyType = foleyType;
        }
        public string[] Files { get; }
        public float VolumeDb { get; }
        public float PitchJitter { get; }
        /// <summary>Original PlayFoley: Rand(0..pitchRange) semitones upward; pitch ratio = 2^(steps/12).</summary>
        public float PitchSemitonesUp { get; }
        /// <summary>Original Foley pool semantics: 8 voices + 10-update same-type replay guard (0x514fe0).</summary>
        public bool Foley { get; }
        /// <summary>
        /// r44: PlayFoley wrapper 0x515240 / PlayZombieAppearSound inline path consumes
        /// RandFloat(pitchRange) in the caller BEFORE core 0x515020 guard/slot checks.
        /// PlayFoleyPitch(GROAN/BRAINS, pitch=0) passes an explicit pitch and never draws.
        /// </summary>
        public bool FoleyPitchBeforeCore { get; }
        /// <summary>r45: original FoleyType id (table index); pools/guard are keyed by this, not cue name.</summary>
        public int FoleyType { get; }
        // Legacy diagnostics surface (ZombieAudioR43Probe reflection): maps to the shared
        // per-type pool of the DefaultBank, so cue aliases of one type see the same slots.
        public List<AudioStreamPlayer> FoleyVoices => DefaultBank.GetPool(FoleyType).Voices;
        public List<int> FoleyStartUpdates => DefaultBank.GetPool(FoleyType).Starts;
    }

    private sealed class Fade
    {
        public float From;
        public float To;
        public float Elapsed;
        public float Duration = 1f;
        public bool StopWhenDone;
    }

    /// <summary>
    /// Day-tune burst state machine (PvZ-Portable Music::UpdateMusicBurst, scheme 1).
    /// Melody always plays; hi-hats fade in over 400 ticks; drums are queued after
    /// 100 ticks and hard-switch on the next 32-row tracker mark; ON lasts at least
    /// 800 ticks; with fewer than 4 zombies hi-hats fade out over 800 ticks and the
    /// drums fade out 50 ticks after the next mark. The mark index mirrors the
    /// original "tracker order changed" check, so a burst started at any song
    /// position enters on the same beat as the original.
    /// </summary>
    private sealed class Burst
    {
        public const int StartTicks = 400;
        public const int DrumsQueueTicks = 100;
        public const int OnMinTicks = 800;
        public const int FinishTicks = 800;
        public const int DrumsFadeTicks = 50;
        public const int HugeTicks = 400;

        public int State; // 0 off, 1 starting, 2 on, 3 finishing
        public int Counter;
        public float DrumsVolume;
        public float HihatVolume;
        private int _drumsQueuedMark = -1;
        private int _drumsOffQueuedMark = -1;
        private int _drumsFadeTicks;
        private int _hugeTicks;

        public void Reset()
        {
            State = 0; Counter = 0; DrumsVolume = 0; HihatVolume = 0;
            _drumsQueuedMark = -1; _drumsOffQueuedMark = -1;
            _drumsFadeTicks = 0; _hugeTicks = 0;
        }

        public void TriggerHuge() => _hugeTicks = HugeTicks;

        public void Tick(int zombies, int ticks, int markIndex)
        {
            if (ticks <= 0) return;
            if (_hugeTicks > 0) _hugeTicks = Math.Max(0, _hugeTicks - ticks);
            var trigger = zombies >= 10 || _hugeTicks > 0;
            switch (State)
            {
                case 0:
                    if (trigger) Begin();
                    break;
                case 1:
                    Counter += ticks;
                    HihatVolume = Math.Min(1f, Counter / (float)StartTicks);
                    if (_drumsQueuedMark < 0 && Counter >= DrumsQueueTicks)
                        _drumsQueuedMark = markIndex;
                    if (_drumsQueuedMark >= 0 && markIndex != _drumsQueuedMark)
                        DrumsVolume = 1f;
                    if (Counter >= StartTicks)
                    {
                        State = 2; Counter = 0; HihatVolume = 1f; DrumsVolume = 1f;
                    }
                    break;
                case 2:
                    Counter += ticks;
                    HihatVolume = 1f; DrumsVolume = 1f;
                    if (Counter >= OnMinTicks && zombies < 4 && _hugeTicks == 0)
                    {
                        State = 3; Counter = 0;
                        _drumsOffQueuedMark = markIndex;
                        _drumsFadeTicks = 0;
                    }
                    break;
                case 3:
                    Counter += ticks;
                    HihatVolume = Math.Max(0f, 1f - Counter / (float)FinishTicks);
                    if (_drumsOffQueuedMark >= 0 && markIndex != _drumsOffQueuedMark)
                    {
                        // Original UpdateMusicBurst (scheme1 OFF_QUEUED -> FADING): this tick already
                        // set aDrumsVolume=1.0 before the switch changed state and mDrumsStateCounter=50.
                        // The counter is only decremented on the NEXT UpdateMusicBurst, so the linear
                        // 50-step fade starts one tick later (r141 probe measured the old code one
                        // tick early: 49/50 on the order-change tick).
                        _drumsOffQueuedMark = -1;
                        _drumsFadeTicks = DrumsFadeTicks;
                    }
                    else if (_drumsFadeTicks > 0)
                    {
                        _drumsFadeTicks = Math.Max(0, _drumsFadeTicks - ticks);
                        DrumsVolume = _drumsFadeTicks / (float)DrumsFadeTicks;
                    }
                    // Fallback if the stream stopped changing marks: still end the
                    // burst and return the drums to silence instead of leaving them on.
                    if (Counter >= FinishTicks && _drumsFadeTicks == 0 && DrumsVolume > 0f)
                    {
                        _drumsOffQueuedMark = -1;
                        _drumsFadeTicks = DrumsFadeTicks;
                        DrumsVolume = 1f;
                    }
                    if (Counter >= FinishTicks && _drumsFadeTicks == 0)
                    {
                        State = 0; DrumsVolume = 0; HihatVolume = 0;
                    }
                    break;
            }
        }

        private void Begin()
        {
            State = 1; Counter = 0; HihatVolume = 0; DrumsVolume = 0;
            _drumsQueuedMark = -1; _drumsOffQueuedMark = -1; _drumsFadeTicks = 0;
        }
    }

    // Maps a Foley cue name to the original table row in FoleyCueTable (single source of
    // truth for candidates/pitchRange/flags). Volume is 0 dB: original PlayFoleyPitch has
    // no per-type gain for these rows; only the global SFX bus volume applies.
    private static CueDef Foley(string cue, float volumeDb = 0f)
    {
        var spec = FoleyCueTable.Get(cue);
        return new CueDef(spec.Candidates, volumeDb, 0f, spec.PitchRange, foley: true,
            foleyPitchBeforeCore: spec.PitchBeforeCore, foleyType: spec.FoleyType);
    }

    private static readonly Dictionary<string, CueDef> Cues = new(StringComparer.OrdinalIgnoreCase)
    {
        // ---- Non-Foley rows: original PlaySample / UI / music, unchanged private RNG. ----
        // ready      = PlaySample(SOUND_READYSETPLANT) (CutScene.cpp:1290)
        // gulp       = PlaySample(SOUND_GULP) (Zombie.cpp)
        // potato_mine= PlaySample(SOUND_POTATO_MINE) (Plant.cpp)
        // bowling    = PlaySample(SOUND_BOWLING); bowlingimpact2 = PlaySample(SOUND_BOWLINGIMPACT2)
        // wave_started/siren/awooga/finalwave/lose/lightfill/seedlift/tap2@award = PlaySample
        // card       = PlaySample(SOUND_SEEDLIFT); pause/button = PlaySample UI
        ["ready"] = new(new[] { "readysetplant.ogg" }, -5f),
        ["gulp"] = new(new[] { "gulp.ogg" }, -7f),
        ["potato_mine"] = new(new[] { "potato_mine.ogg" }, -3f),
        // r54 PlaySample rows (not Foley): Doom-shroom SOUND_DOOMSHROOM, Hypno SOUND_MINDCONTROLLED.
        ["doomshroom"] = new(new[] { "doomshroom.ogg" }, -3f),
        ["mindcontrolled"] = new(new[] { "mindcontrolled.ogg" }, -4f),
        // r116 3-7 SpikeweedAttack: Plant.cpp PlaySample(SOUND_THROW) is a PlaySample row, not a
        // PlayFoley(FOLEY_THROW): no shared board RNG draw, single throw.ogg sample.
        ["spikeweed_throw"] = new(new[] { "throw.ogg" }, -3f),
        // W4 4-1 PlaySample rows (not Foley): SOUND_PLANTERN (Plant.cpp 423) and SOUND_BOING
        // (Zombie.cpp 2046). Both are default-volume samples and consume no shared board RNG.
        ["plantern"] = new(new[] { "plantern.ogg" }, 0f),
        ["boing"] = new(new[] { "boing.ogg" }, 0f),
        // W5 M3 Z_22 UpdateLadder 4097 PlaySample(SOUND_LADDER_ZOMBIE) direct sample row
        // (not Foley): precise original ladder_zombie.ogg asset copied byte-identical.
        ["ladder_zombie"] = new(new[] { "ladder_zombie.ogg" }, 0f),
        // W4 P_28 Blover: Plant::BlowAwayFliers 4275 mApp->PlaySample(SOUND_BLOVER) is a
        // PlaySample row (not PlayFoley) -> direct sample, no shared board RNG draw.
        // blover.ogg copied byte-identical from the EN asset pipeline (44971 bytes).
        ["blover"] = new(new[] { "blover.ogg" }, 0f),
        // W4 Z_17 Balloon: Zombie::LandFlyer 1651 mApp->PlaySample(SOUND_BALLOON_POP) -
        // PlaySample row (not FOLEY_TIRE_POP, which shares the same ogg file but consumes
        // the shared Foley RNG/pitch path). Direct sample cue, no RNG draw.
        ["balloon_pop"] = new(new[] { "balloon_pop.ogg" }, 0f),
        // r116 3-2 Plant::UpdateSquash water landing: PlayFoley(FOLEY_SPLAT) is the shared-RNG
        // `splat` row above; PlaySample(SOUND_ZOMBIESPLASH) stays on the non-Foley sample path.
        // R145 feedback: the old -4dB made this the quietest part of the splash, heard as
        // missing next to FOLEY_SPLAT. Original PlaySample -> SexyAppBase::PlaySample ->
        // SoundInstance::Play(false,true) applies no extra attenuation; this is a default
        // full-volume sample like plantern/boing/blover/balloon_pop. Use 0 dB.
        ["zombiesplash"] = new(new[] { "zombiesplash.ogg" }, 0f),
        // r118: "zombiesplash" is only Plant::UpdateSquash's PlaySample(SOUND_ZOMBIESSPLASH)
        // (Plant.cpp:1558; a plain sample, not a Foley row).  The five r116 water/jump/torchwood
        // names below it used to live here as non-Foley samples; they are original PlayFoley
        // rows (50/52/53/38/39) and now live in FoleyCueTable so they share the board RNG,
        // per-type 8-slot pool and 10-update guard (see the Foley section below).
        ["bowling"] = new(new[] { "bowling.ogg" }, -7f),
        ["bowlingimpact2"] = new(new[] { "bowlingimpact2.ogg" }, -4f),
        ["wave_started"] = new(new[] { "siren.ogg" }, -13f),
        ["huge_wave"] = new(new[] { "hugewave.ogg" }, -8f),
        ["lose"] = new(new[] { "losemusic.ogg" }, -4f),
        ["card"] = new(new[] { "seedlift.ogg" }, -8f),
        ["pause"] = new(new[] { "pause.ogg" }, -7f),
        ["button"] = new(new[] { "buttonclick.ogg" }, -8f),

        // ---- r45: every cue played by original PvzpFoley::PlayFoley/PlayFoleyPitch or the
        // PlayZombieAppearSound inline sequence. All consume the shared board Mt19937:
        //   wrapper rows: RandFloat(pitchRange) BEFORE core, then guard/free-slot, then
        //                 Rand(candidate count) only when accepted;
        //   0 dB, per-type 8-slot pool and 10-update guard (FoleyRules.Plan).
        // Local evidence: table 0x69fad0; Projectile::PlayImpactSound 0x46dd30..0x46dfee
        // (FOLEY_SPLAT default at 0x46df9a..0x46dfe5 pitchRange 10, 3 candidates),
        // Plant armor 0x46df2b/0x46df93, Chomper 0x461427/0x4614d7, Plant hit/shovel/mower,
        // 0x530640 appear rows, 0x52b340 groan, CutScene FOLEY_DIGGER 0x21 (flags 0x07).
        ["plant_placed"] = Foley("plant_placed"),
        ["shoot"] = Foley("shoot"),
        ["hit"] = Foley("hit"),
        ["splat"] = Foley("splat"),
        ["mower_splat"] = Foley("mower_splat"),
        ["plastichit"] = Foley("plastichit"),
        ["shield_hit"] = Foley("shield_hit"),
        // W5 M3 R108: KERNEL/BUTTER PlayImpactSound Foley rows (hit and targetless ground).
        ["kernel_splat"] = Foley("kernel_splat"),
        ["butter"] = Foley("butter"),
        // R167 Projectile::PlayImpactSound 785-789: FOLEY_MELONIMPACT (TodFoley row 62, pitch -5).
        ["melonimpact"] = Foley("melonimpact"),
        // r54 whack_a_zombie hammer: PlayFoley(FOLEY_SWING)/PlayFoley(FOLEY_BONK)/FOLEY_DIRT_RISE.
        ["swing"] = Foley("swing"),
        ["bonk"] = Foley("bonk"),
        ["dirt_rise"] = Foley("dirt_rise"),
        ["gravestone_rumble"] = Foley("gravestone_rumble"),
        ["bowlingimpact"] = Foley("bowlingimpact"),
        ["cherrybomb"] = Foley("cherrybomb"),
        ["drop"] = Foley("drop"),
        ["spawn_sun"] = Foley("spawn_sun"),
        // W4 4-10 Stormy Night Foley rows: THUNDER = 17 (pitch 10, flags 0), RAIN = 49 (pitch 0, flags 5 LOOP|MUTE_ON_PAUSE).
        ["thunder"] = Foley("thunder"),
        ["rain"] = Foley("rain"),
        ["shovel"] = Foley("shovel"),
        ["use_shovel"] = Foley("use_shovel"),
        ["foley_digger"] = Foley("foley_digger"),
        ["wakeup"] = Foley("wakeup"),
        // v1.0.21 Portal Combat GridItem::OpenPortal PlayFoley(FOLEY_PORTAL): full Foley row.
        ["portal"] = Foley("portal"),
        ["coffee"] = Foley("coffee"), // W5 M4 P_36 FOLEY_COFFEE (source coffee.ogg extracted to startup_slice/sounds)
        ["basketball"] = Foley("basketball"), // W5 M6 Z_23 FOLEY_BASKETBALL
        ["jackinthebox"] = Foley("jackinthebox"),
        ["jack_surprise"] = Foley("jack_surprise"),
        ["grassstep"] = Foley("grassstep"),
        ["polevault"] = Foley("polevault"),
        ["zombie_groan"] = Foley("zombie_groan"),
        ["zombie_brains"] = Foley("zombie_brains"),
        ["zombie_low_groan"] = Foley("zombie_low_groan"),
        ["zombie_imp"] = Foley("zombie_imp"),
        ["gargantuadeath"] = Foley("gargantuadeath"),
        ["zombie_appear_zamboni"] = Foley("zombie_appear_zamboni"),
        ["zombie_appear_dolphin"] = Foley("zombie_appear_dolphin"),
        ["zombie_appear_balloon"] = Foley("zombie_appear_balloon"),
        ["zombie_died"] = Foley("zombie_died"),
        ["zombie_falling"] = Foley("zombie_falling"),
        ["chomp"] = Foley("chomp"),
        ["chomp_soft"] = Foley("chomp_soft"),
        // R164 v1.0.6 garlic yuck face: original FOLEY_YUCK (GOTY row 72, pitch 1.0,
        // candidates yuck/yuck/yuck2). Sounds copied from the EN asset pipeline en/sounds.
        ["yuck"] = Foley("yuck"),
        ["bigchomp"] = Foley("bigchomp"),
        ["scream"] = Foley("scream"),
        ["reverse_explosion"] = Foley("reverse_explosion"),
        ["gravebusterchomp"] = Foley("gravebusterchomp"),
        ["floop"] = Foley("floop"),
        ["juicy"] = Foley("juicy"),
        ["dirt_rise"] = Foley("dirt_rise"),
        ["frozen"] = Foley("frozen"),
        ["puff"] = Foley("puff"),
        ["fume"] = Foley("fume"),
        ["plantgrow"] = Foley("plantgrow"),
        // r116 3-2 P18 SQUASH original shared-RNG Foley rows 40 and 41.
        ["squash_hmm"] = Foley("squash_hmm"),
        ["thump"] = Foley("thump"),
        ["snow_pea_sparkles"] = Foley("snow_pea_sparkles"),
        ["sun_collected"] = Foley("sun_collected"),
        ["coin_collected"] = Foley("coin_collected"),
        ["art_challenge"] = Foley("art_challenge"), // R167 FOLEY_ART_CHALLENGE (15): unlock present drop
        ["prize"] = Foley("prize"),                 // R167 FOLEY_PRIZE (71): unlock present pickup
        ["chime"] = Foley("chime"),                 // R167 FOLEY_CHIME (94): unlock present Coin::PlayLaunchSound
        ["newspaper_rip"] = Foley("newspaper_rip"),
        ["newspaper_rarrgh"] = Foley("newspaper_rarrgh"),
        ["dancer"] = Foley("dancer"),
        ["mower"] = Foley("mower"),
        ["win"] = Foley("win"),
        ["finalfanfare"] = Foley("finalfanfare"),
        // r118 pool / world3 audio: rows 3, 19, 36, 38, 39, 50, 52, 53, 64, 86 from the local
        // 1.0.0.1051 Foley table (see FoleyCueTable).  Foley(...) keeps all of them at 0 dB with
        // the original pitchRange/candidate list; PlayCue routes them through the shared board RNG.
        ["throw"] = Foley("throw"),
        ["pool_cleaner"] = Foley("pool_cleaner"),
        ["ignite"] = Foley("ignite"),
        ["firepea"] = Foley("firepea"),
        ["dolphin_before_jumping"] = Foley("dolphin_before_jumping"),
        ["plant_water"] = Foley("plant_water"),
        ["zombie_entering_water"] = Foley("zombie_entering_water"),
        ["shoop"] = Foley("shoop"),
        ["cob_launch"] = Foley("cob_launch"),
        ["foley_zombiesplash"] = Foley("foley_zombiesplash"),
        ["paper"] = Foley("paper"),
        // r118 audit: these four r116 FoleyCueTable rows were playable through PlayCue's direct
        // FoleyCueTable lookup but were missing from the legacy Cues diagnostics map, which
        // AudioRngR45Probe checks exhaustively.  Register them like every other Foley row.
        ["jalapeno"] = Foley("jalapeno"),
        ["explosion"] = Foley("explosion"),
        ["tire_pop"] = Foley("tire_pop"),
        ["squish"] = Foley("squish"),
        // r16 round16 directory closure: these three W4 Foley rows already existed in
        // FoleyCueTable and in the asset directory (vase_breaking.ogg / pogo_zombie.ogg /
        // magnetshroom.ogg) but were missing from the legacy AudioDirector.Cues diagnostics
        // map checked exhaustively by AudioRngR45Probe.  Foley(...) copies their exact
        // candidates/pitchRange/preCore/type from FoleyCueTable (type 35 pitch -5,
        // type 26 pitch 4, type 42 pitch 2; all 0 dB) so both the exhaustive table check and
        // the actual shared-RNG PlayCue path see identical metadata.
        ["vase_breaking"] = Foley("vase_breaking"),
        ["pogo_zombie"] = Foley("pogo_zombie"),
        ["magnetshroom"] = Foley("magnetshroom"),
    };

    public static AudioDirector? Instance { get; private set; }

    public MusicState? CurrentMusic => _state;
    public bool IsMusicPlaying => _music is { Playing: true };
    public bool IsMusicPaused => _musicPaused;
    public double MusicPositionSeconds => _music?.GetPlaybackPosition() ?? 0d;
    public int LoadedCueCount => Cues.Count;

    // r60 observability for the data-selected layered burst (AudioDirector log + independent probes).
    /// <summary>0 = single-stream track, 1 = day scheme1 (melody+drums+hihats), 2 = night MOONGRAINS scheme2.</summary>
    public int ActiveMusicScheme => _activeTune?.Scheme ?? 0;
    public int BurstStateCode => _activeTune?.Scheme == 2 && _nightBurst != null ? _nightBurst.State : _burst.State;
    public int BurstCounter => _activeTune?.Scheme == 2 && _nightBurst != null ? _nightBurst.Counter : _burst.Counter;
    public int DrumsStateCode => _nightBurst?.DrumsState ?? -1;
    public int DrumsCounter => _nightBurst?.DrumsCounter ?? 0;
    public int DrumsJumpOrder => _nightBurst?.DrumsJumpOrder ?? -1;
    public int BurstMainOrder => _lastNightMainOrder;
    public int BurstQueuedOrder => _nightBurst?.QueuedMainOrder ?? -1;
    /// <summary>Last JumpToOrder issued by scheme2 (persists across ticks so frame-sampled probes can observe it).</summary>
    public int LastDrumsJumpOrder => _lastDrumsJumpOrder;
    public int LastDrumsJumpMainOrder => _lastDrumsJumpMainOrder;
    public int BurstHugeTicks => _nightBurst?.HugeTicks ?? 0;
    /// <summary>Scheme2 melody multiplier (1 -> 0). Scheme1 melody stays at 1.</summary>
    public float BurstMainGain => _activeTune?.Scheme == 2 ? _lastMainGain : 1f;
    /// <summary>Scheme2 drums multiplier (0 -> 1 -> 0); scheme1 keeps the existing day drums volume.</summary>
    public float BurstDrumsGain => _activeTune?.Scheme == 2 ? _lastDrumsGain : _burst.DrumsVolume;
    public float MusicPlayerVolumeDb => _music?.VolumeDb ?? SilentDb;
    public float MusicLayerVolumeDb(string layer) =>
        _layers.TryGetValue(layer, out var player) && GodotObject.IsInstanceValid(player) ? player.VolumeDb : SilentDb;
    public double MusicLayerPositionSeconds(string layer) =>
        _layers.TryGetValue(layer, out var player) && GodotObject.IsInstanceValid(player) ? player.GetPlaybackPosition() : 0d;

    // r44 observability: the outcome of the most recent Foley request (diagnostics/probe).
    public string LastFoleyCue { get; private set; } = string.Empty;
    public string LastFoleyFile { get; private set; } = string.Empty;
    public bool LastFoleyPitchDrawn { get; private set; }
    public float LastFoleyPitchSemitones { get; private set; }
    public bool LastFoleyVariantDrawn { get; private set; }
    public int LastFoleyVariant { get; private set; } = -1;
    public bool LastFoleyStarted { get; private set; }
    public int LastFoleyUpdateCount { get; private set; }
    /// <summary>r45: FOLEYFLAGS_ONE_AT_A_TIME reused an existing live instance (no Rand(N)).</summary>
    public bool LastFoleyReused { get; private set; }
    /// <summary>r45: board Mt19937 StateHash immediately before/after the Plan draws (diagnostics).</summary>
    public ulong LastFoleyRngHashBefore { get; private set; }
    public ulong LastFoleyRngHashAfter { get; private set; }
    // r46 observability: deterministic 100 Hz slot lifetime of the last request.
    public long LastFoleyExpiresAt { get; private set; }
    public int LastFoleyLifetimeUpdates { get; private set; }
    public bool LastFoleyLoop { get; private set; }
    public bool LastFoleyAudible { get; private set; }
    /// <summary>r48: tick-live slots released before the guard of the last Foley request (normal pending pause-ended slots or replay journal directives).</summary>
    public int LastFoleyReleasedFinished { get; private set; }
    public float LastFoleyVolumeDb { get; private set; }
    // R145: diagnostics for original PlaySample (non-Foley) rows; used to verify that Squash's
    // SOUND_ZOMBIESPLASH reaches the real Sfx voice at full/default gain.
    public string LastNonFoleyCue { get; private set; } = string.Empty;
    public string LastNonFoleyFile { get; private set; } = string.Empty;
    public float LastNonFoleyVolumeDb { get; private set; }
    public bool LastNonFoleyStarted { get; private set; }

    private AudioStreamPlayer _musicA = null!;
    private AudioStreamPlayer _musicB = null!;
    private AudioStreamPlayer? _music;
    private MusicState? _state;
    private readonly Dictionary<AudioStreamPlayer, Fade> _fades = new();
    private readonly Dictionary<string, AudioStreamPlayer> _layers = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AudioStreamPlayer> _sfx = new();
    private readonly List<AudioStreamPlayer> _clicks = new();
    private readonly Dictionary<string, AudioStreamPlayer> _persistent = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AudioStream> _streams = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _assetRoots = new();
    private readonly HashSet<string> _missingSfxWarned = new(StringComparer.OrdinalIgnoreCase);
    private static readonly bool AudioVerbose = OS.GetEnvironment("PVZ_AUDIO_DEBUG") == "1";
    private static readonly bool AllowFullMixFallback = OS.GetEnvironment("PVZ_ALLOW_FULLMIX_FALLBACK") == "1";
    // 32-row marks of the original mainmusic day tune, measured from the MO3
    // (work/pvz_research/audio-music-layers/bgm_layers.json). The original
    // Music::UpdateMusicBurst switches the drums on a tracker order change; these
    // are those order changes mapped onto the rendered 44.1 kHz stems.
    private static readonly double[] DayMarkSeconds =
    {
        0, 2.083991, 4.167982, 6.251973, 8.341769, 10.42576, 12.509751, 14.593741,
        16.683537, 18.767528, 20.851519, 22.93551, 25.025306, 27.109297, 29.193288,
        31.277279, 33.367075, 35.451066, 37.535057, 39.619048, 41.708844, 43.792834,
        45.876825, 47.960816, 50.050612, 52.134603, 54.218594, 56.302585, 58.392381,
        60.476372, 62.560363, 64.644354, 66.73415, 68.818141, 70.902132, 72.986122,
        75.075918, 77.159909, 79.2439, 81.327891, 83.417687, 85.501678, 87.585669,
        89.66966, 91.759456, 93.843447, 95.927438, 98.011429, 100.101224, 102.185215,
        104.269206, 106.353197, 108.442993, 110.526984, 112.610975, 114.694966,
        116.784762, 118.868753, 120.952744, 123.036735, 125.126531, 127.210522,
        129.294512, 131.378503, 133.468299, 135.55229, 137.636281, 139.720272,
        141.810068, 143.894059, 145.97805, 148.062041, 150.151837, 152.235828,
        154.319819, 156.40381, 158.493605, 160.577596, 162.661587, 164.745578,
        166.835374, 168.919365, 171.003356, 173.087347, 175.177143, 177.261134,
        179.345125, 181.429116, 183.518912, 185.602902, 187.686893,
    };
    private readonly Burst _burst = new();
    // r60: selected per-tune scheme + scheme2 (night MOONGRAINS) state. Scheme selection comes
    // only from embedded music_schemes.json (MusicSchemeCatalog); no level-id special cases.
    private PVZGodotZP.Data.MusicTuneScheme? _activeTune;
    private MusicBurstScheme2? _nightBurst;
    private bool _nightVolumesEngaged;
    private int _lastNightMainOrder = -1;
    private int _lastDrumsJumpOrder = -1;
    private int _lastDrumsJumpMainOrder = -1;
    private float _lastMainGain = 1f;
    private float _lastDrumsGain;
    // Non-Foley cue approximations keep the historical private Godot RNG (other cues stay
    // untouched by r44). Foley rows NEVER use this generator: they consume the shared
    // board Mt19937 through PlayCueWithBoardRandom.
    private readonly RandomNumberGenerator _rng = new();
    // Only for direct AudioDirector.PlayCue(...) Foley calls outside any level board (e.g.
    // standalone tools). The production LevelRuntime path binds its shared board RNG and
    // 100 Hz Tick through LevelAudioBridge, so this detached generator is never used there.
    private readonly Mt19937 _detachedFoleyRng = new(0x51EE5u);
    private int _detachedFoleyUpdateCount;
    private int _sfxCursor;
    private int _clickCursor;
    private AudioStream? _clickStream;
    private bool _uiClickWarned;
    // In-level pause (GetTree().Paused) freezes only the music streams. SFX
    // voices are intentionally left alone so the pause click and any menu
    // feedback keep playing. StreamPaused preserves the song clock, so
    // unpausing resumes at the exact position instead of restarting/muting.
    private bool _musicPaused;
    // r92: an in-level Suburban Almanac pauses the board (GetTree().Paused) but must not
    // silence the music that was already playing (seed chooser preview / AwardScreen Zen Garden).
    // While this guard is set, SyncTreePause does not mirror the tree pause to StreamPaused.
    // PauseMusic(paused) for the pause menu is unchanged; Foley pause state still follows the tree.
    // v1.0.29 (B36): modal-dialog music latch (Credits ESC PauseCredits 1051 1651-1677).
    // The credits pause does NOT pause the scene tree, so SyncTreePause's tree-pause rule
    // would clear a manual PauseMusic(true) on the very next _Process frame. While this latch
    // is set the Music bus (and its layers/fade tails) stays StreamPaused regardless of the
    // tree state; SetDialogMusicPause(false) re-runs SyncTreePause so an actual tree pause
    // still keeps the music paused and an unpaused tree resumes from the exact position.
    // Other PauseMusic callers (Zombiquarium / in-level pause / Almanac guard) are untouched.
    private bool _dialogMusicPause;
    private bool _musicKeepsPlayingInTreePause;
    // r141 review6 N-02: source Board::Pause 4687-4691 skips BOTH GamePause and GameMusicPause
    // when pausing inside SCENE_LEVEL_INTRO. LevelScene.SetPaused holds this bypass only for
    // an Intro pause (4-10 DaveCanPause window), so music and MUTE_ON_PAUSE foley keep playing.
    private bool _treePauseAudioBypass;
    private bool _foleyPauseObserved;
    // r50: UTC ms at which the current tree pause was first observed (0 = not paused).
    // Used to reconstruct PauseCandidate for a pause that began after a snapshot was captured.
    private long _foleyPauseStartedUnixMsec;

    public override void _Ready()
    {
        Instance = this;
        Name = "AudioDirector";
        ProcessMode = ProcessModeEnum.Always;
        _rng.Seed = 0x51EE5;
        EnsureBuses();
        ApplyMenuVolumes();

        _musicA = MakePlayer("MusicA", MusicBus);
        _musicB = MakePlayer("MusicB", MusicBus);
        for (var i = 0; i < SfxVoices; i++) _sfx.Add(MakePlayer("SfxVoice" + i, SfxBus));
        for (var i = 0; i < ClickVoices; i++) _clicks.Add(MakePlayer("UiClick" + i, SfxBus));
        _clickStream = LoadSfxStream("buttonclick.ogg");

        var musicIndex = AudioServer.GetBusIndex(new StringName(MusicBus));
        var sfxIndex = AudioServer.GetBusIndex(new StringName(SfxBus));
        GD.Print($"[AUDIO] AudioDirector ready busMusic={musicIndex}({AudioServer.GetBusVolumeDb(musicIndex):F1}dB) " +
                 $"busSfx={sfxIndex}({AudioServer.GetBusVolumeDb(sfxIndex):F1}dB) click={_clickStream != null}");
    }

    public override void _Process(double delta)
    {
        SyncTreePause();
        if (_fades.Count == 0) return;
        List<AudioStreamPlayer>? done = null;
        foreach (var pair in _fades)
        {
            var player = pair.Key;
            var fade = pair.Value;
            if (!GodotObject.IsInstanceValid(player))
            {
                (done ??= new List<AudioStreamPlayer>()).Add(player);
                continue;
            }
            fade.Elapsed += (float)delta;
            var t = fade.Duration <= 0.0001f ? 1f : Mathf.Min(1f, fade.Elapsed / fade.Duration);
            var linear = Mathf.Lerp(fade.From, fade.To, t);
            player.VolumeDb = LinearToDb(linear);
            if (t >= 1f)
            {
                if (fade.StopWhenDone) player.Stop();
                (done ??= new List<AudioStreamPlayer>()).Add(player);
            }
        }
        if (done == null) return;
        foreach (var player in done) _fades.Remove(player);
    }

    // ---------------------------------------------------------------- music

    public void PlayMusic(MusicState state)
    {
        // Level tracks carry burst layers; route the generic entry (used by the
        // LevelAudioBridge) through the layered setup unless the caller supplied a stream.
        // r60: routing comes from the music_schemes.json catalog (no hard-coded track list).
        var routeTune = state.Stream == null && state.Path == null && state.Layers.Count == 0 &&
                        !state.Track.EndsWith("_layers", StringComparison.OrdinalIgnoreCase)
            ? MusicSchemeCatalog.FindByTrack(state.Track)
            : null;
        if (routeTune != null)
        {
            PlayLevelMusicTrack(routeTune.Track, state.LoopOffsetSeconds, state.VolumeDb, state.FadeSeconds,
                null, true, state.FadeInSeconds);
            return;
        }

        var stream = state.Stream ?? LoadMusicStream(state.Track, state.Path);
        if (stream == null)
        {
            GD.PushWarning($"[AUDIO] missing music: track={state.Track} path={state.Path} " +
                           $"roots={string.Join(" | ", _assetRoots)}");
            return;
        }
        ApplyLoop(stream, state);

        if (_state != null && !state.RestartIfSame && _music != null &&
            (_music.Playing || _music.StreamPaused) &&
            string.Equals(_state.Track, state.Track, StringComparison.OrdinalIgnoreCase) &&
            Math.Abs(_state.LoopOffsetSeconds - state.LoopOffsetSeconds) < 0.0001)
        {
            _state = state;
            FadeTo(_music, Mathf.DbToLinear(state.VolumeDb), state.FadeSeconds);
            return;
        }

        // r141: preload every layer stream and build its player BEFORE starting the main
        // stream. Loading/creating after _music.Play used to shift drums/hihats by one
        // AudioServer mix block (4096 frames = 92.9 ms at 44.1 kHz) or let one stem drop behind.
        var preparedLayers = PrepareLayers(state);

        var next = ReferenceEquals(_music, _musicA) ? _musicB : _musicA;
        if (_fades.ContainsKey(next))
        {
            next.Stop();
            _fades.Remove(next);
        }
        if (_music != null && _music != next)
            FadeTo(_music, 0f, state.FadeSeconds, stopWhenDone: true);
        foreach (var old in _layers.Values)
            FadeTo(old, 0f, 0.25f, stopWhenDone: true);
        _layers.Clear();

        GD.Print($"[AUDIO] music start track={state.Track} loopOffset={state.LoopOffsetSeconds:F6} " +
                 $"startAt={state.StartAtSeconds:F2} vol={state.VolumeDb:F1}dB fade={state.FadeSeconds:F2}s " +
                 $"fadeIn={state.FadeInSeconds:F2}s layers={state.Layers.Count}");
        var targetLinear = Mathf.DbToLinear(state.VolumeDb);
        var fadeIn = state.FadeInSeconds;
        _music = next;
        _music.Stream = stream;
        // v1.0.14: a new BGM starts at its full target volume on the first sample. 1051
        // PlayFromOffset sets SetSongVolume(...1.0)+SetupVolumeForTune immediately and only
        // FadeOut() ramps down; the old SilentDb start swallowed the first note.
        _music.VolumeDb = fadeIn > 0.0001f ? SilentDb : LinearToDb(targetLinear);

        // r141 synchronous start: hold the audio driver's mixer lock while registering the main
        // playback and every layer, then release. The mixer cannot take a block in between, so
        // main + layers start on the same mix block at the same from_position and share the
        // main playback clock; no stem can be one 4096-frame block late.
        AudioServer.Lock();
        try
        {
            _music.Play((float)state.StartAtSeconds);
            // Prefer the main player's just-started position (normally the requested from_position)
            // so all layers are aligned to the same main playback clock. Never move backwards.
            var mainNow = _music.GetPlaybackPosition();
            var layerStartAt = mainNow >= state.StartAtSeconds && mainNow <= state.StartAtSeconds + 0.5d
                ? mainNow
                : state.StartAtSeconds;
            StartPreparedLayers(preparedLayers, state, layerStartAt);
        }
        finally
        {
            AudioServer.Unlock();
        }
        _music.StreamPaused = _musicPaused;
        if (fadeIn > 0.0001f)
        {
            FadeTo(_music, targetLinear, fadeIn);
        }
        else
        {
            // Ensure no stale fade entry from a reused voice rewrites the initial volume.
            _fades.Remove(_music);
            _music.VolumeDb = LinearToDb(targetLinear);
        }
        _state = state;
        // Only AudioDirector's own layered state id (<tune>_layers) owns a burst machine; a
        // single-stream/full-mix fallback (no layers) must keep its historical no-burst behavior.
        _activeTune = state.Track.EndsWith("_layers", StringComparison.OrdinalIgnoreCase)
            ? MusicSchemeCatalog.FindByTrack(state.Track) : null;
        _nightBurst = _activeTune is { Scheme: 2, Burst: not null } nightTune
            ? new MusicBurstScheme2(nightTune.Burst) : null;
        _nightVolumesEngaged = false;
        _lastNightMainOrder = -1;
        _lastDrumsJumpOrder = -1;
        _lastDrumsJumpMainOrder = -1;
        _lastMainGain = 1f;
        _lastDrumsGain = 0f;
        _burst.Reset();
    }

    public void PlayMusic(string track, double loopOffsetSeconds = 0, float volumeDb = -6f,
                         float fadeSeconds = 1f, double startAtSeconds = 0)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
            StartAtSeconds = startAtSeconds,
        });
    }

    public void PlayMusicStream(AudioStream stream, string track, double loopOffsetSeconds,
                                float volumeDb, float fadeSeconds, double startAtSeconds = 0)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            Stream = stream,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
            StartAtSeconds = startAtSeconds,
        });
    }

    /// <summary>
    /// Explicit fade-in variant for intentional UI/store/award transitions (GodotObject.Call-friendly,
    /// unique name). Ordinary BGM starts use PlayMusic and get the 1051 immediate full volume.
    /// </summary>
    public void PlayMusicWithFadeIn(string track, double loopOffsetSeconds, float volumeDb,
                                    float fadeOutSeconds, float fadeInSeconds, double startAtSeconds = 0)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeOutSeconds,
            FadeInSeconds = fadeInSeconds,
            StartAtSeconds = startAtSeconds,
        });
    }

    public void PlayMusicStreamWithFadeIn(AudioStream stream, string track, double loopOffsetSeconds,
                                          float volumeDb, float fadeOutSeconds, float fadeInSeconds,
                                          double startAtSeconds = 0)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            Stream = stream,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeOutSeconds,
            FadeInSeconds = fadeInSeconds,
            StartAtSeconds = startAtSeconds,
        });
    }

    public void StopMusic(float fadeSeconds = 0.8f)
    {
        if (_music != null)
        {
            // One line so GUI/log runs can tell when the preview tune really ended
            // (position = how far the stream played before the fade).
            GD.Print($"[AUDIO] music stop track={_state?.Track ?? "-"} " +
                     $"pos={MusicPositionSeconds:F2}s fade={fadeSeconds:F2}s");
            FadeTo(_music, 0f, fadeSeconds, stopWhenDone: true);
            _music = null;
        }
        foreach (var layer in _layers.Values)
            FadeTo(layer, 0f, fadeSeconds, stopWhenDone: true);
        _layers.Clear();
        _state = null;
        _burst.Reset();
        _activeTune = null;
        _nightBurst = null;
        _nightVolumesEngaged = false;
    }

    /// <summary>
    /// Freezes/resumes only the BGM and its layers via StreamPaused: the song
    /// clock and volume are preserved (no restart, no mute), and SFX voices are
    /// never touched. Idempotent; called by the tree-pause watcher below.
    /// </summary>
    public void PauseMusic(bool paused)
    {
        if (_musicPaused == paused) return;
        _musicPaused = paused;
        if (_music != null && GodotObject.IsInstanceValid(_music)) _music.StreamPaused = paused;
        foreach (var layer in _layers.Values)
            if (GodotObject.IsInstanceValid(layer)) layer.StreamPaused = paused;
        // Crossfade/stop tails still sound after _music/_layers move on; freeze
        // them too so the whole Music bus goes quiet on the pause frame.
        foreach (var fading in _fades.Keys)
            if (GodotObject.IsInstanceValid(fading)) fading.StreamPaused = paused;
        GD.Print($"[AUDIO] music {(paused ? "paused" : "resumed")} " +
                 $"track={_state?.Track ?? "-"} pos={MusicPositionSeconds:F2}s sfx=live");
    }

    /// <summary>r92: true while an in-level overlay (Suburban Almanac) has paused the board but
    /// the current music must keep playing. Read by probes / LevelAudioBridge.</summary>
    public bool MusicKeepsPlayingInTreePause => _musicKeepsPlayingInTreePause;
    /// <summary>v1.0.29: true while a modal dialog (CreditScreen PauseCredits) holds the music
    /// paused independently of the scene tree. Probe / selftest readable.</summary>
    public bool DialogMusicPause => _dialogMusicPause;

    /// <summary>v1.0.29: dialog/manual music pause latch. Set true when a modal dialog that does
    /// not pause the scene tree freezes the BGM (1051 CreditScreen::PauseCredits →
    /// GameMusicPause(true)); set false when the dialog closes / the screen is destroyed.
    /// Idempotent. Applies immediately through SyncTreePause (same StreamPaused machinery as
    /// the in-level pause: song clock/volume preserved, SFX voices untouched).</summary>
    public void SetDialogMusicPause(bool paused)
    {
        if (_dialogMusicPause == paused) return;
        _dialogMusicPause = paused;
        SyncTreePause();
        GD.Print($"[AUDIO] dialog music pause={(paused ? "on" : "off")} " +
                 $"track={_state?.Track ?? "-"} treePaused={GetTree().Paused} musicPaused={_musicPaused} pos={MusicPositionSeconds:F2}s");
    }
    public bool TreePauseAudioBypass => _treePauseAudioBypass;

    /// <summary>r141 review6 N-02: bypass the tree pause for audio (Board::Pause SCENE_LEVEL_INTRO).</summary>
    public void SetTreePauseAudioBypass(bool bypass)
    {
        if (_treePauseAudioBypass == bypass) return;
        _treePauseAudioBypass = bypass;
        SyncTreePause();
        GD.Print($"[AUDIO] tree-pause audio bypass={(bypass ? "on" : "off")} treePaused={GetTree().Paused} musicPaused={_musicPaused}");
    }

    /// <summary>r92: let the Music bus keep playing while GetTree().Paused is true. The
    /// in-level Almanac sets this only for the pause it owns and clears it right after
    /// releasing the tree pause (so pause-menu StreamPaused behavior is unchanged).
    /// Setting re-syncs immediately: enabling while paused never pauses the music; clearing
    /// after the tree is unpaused never pauses it either.</summary>
    public void KeepMusicPlayingInTreePause(bool keep)
    {
        if (_musicKeepsPlayingInTreePause == keep) return;
        _musicKeepsPlayingInTreePause = keep;
        SyncTreePause();
        GD.Print($"[AUDIO] tree-pause music guard={(keep ? "on" : "off")} " +
                 $"track={_state?.Track ?? "-"} treePaused={GetTree().Paused} musicPaused={_musicPaused}");
    }

    /// <summary>v1.0.29 (B36): pure rule used by SyncTreePause and by the selftest. A dialog
    /// latch (Credits ESC PauseCredits) forces the Music bus paused regardless of the scene
    /// tree / Almanac music guard / Intro bypass; without the latch the pre-existing tree-pause
    /// rule (PauseAudioRules.ShouldPauseMusic) is unchanged.</summary>
    public static bool ResolveMusicPause(bool dialogMusicPause, bool treePaused, bool musicKeepsPlayingInTreePause, bool introPauseBypass) =>
        dialogMusicPause || PauseAudioRules.ShouldPauseMusic(treePaused, musicKeepsPlayingInTreePause, introPauseBypass);

    /// <summary>v1.0.29 (B36): pure-logic assertion helper for LevelScene's clean selftest
    /// (RunSelfTests). Verifies the dialog latch dominates every tree/guard combination and
    /// that clearing it falls back to the exact pre-existing tree-pause rule.</summary>
    public static bool SelfTestDialogMusicPauseLatch()
    {
        var ok = true;
        foreach (var treePaused in new[] { false, true })
        foreach (var keeps in new[] { false, true })
        foreach (var bypass in new[] { false, true })
        {
            var baseRule = PauseAudioRules.ShouldPauseMusic(treePaused, keeps, bypass);
            ok &= ResolveMusicPause(false, treePaused, keeps, bypass) == baseRule;
            ok &= ResolveMusicPause(true, treePaused, keeps, bypass);
        }
        // the specific credits case: dialog latch on an unpaused tree keeps music paused
        ok &= ResolveMusicPause(true, false, false, false);
        // after resume the unpaused tree resumes, a real tree pause still pauses unless guarded
        ok &= !ResolveMusicPause(false, false, false, false) && ResolveMusicPause(false, true, false, false) &&
              !ResolveMusicPause(false, true, true, false) && !ResolveMusicPause(false, true, false, true);
        return ok;
    }

    /// <summary>
    /// Mirrors the scene-tree pause (in-level ESC menu / GAME PAUSED) onto the
    /// music streams only. The Director is ProcessMode.Always, so this runs
    /// while the tree is paused; SFX players never enter this path.
    /// r92: the in-level Almanac holds _musicKeepsPlayingInTreePause so its board pause
    /// leaves the Music bus (and the playing song clock) running.
    /// </summary>
    private void SyncTreePause()
    {
        var paused = GetTree().Paused;
        var pausedForAudio = PauseAudioRules.ShouldApplyPauseAudio(paused, _treePauseAudioBypass);
        var musicPaused = ResolveMusicPause(_dialogMusicPause, paused, _musicKeepsPlayingInTreePause, _treePauseAudioBypass);
        if (_musicPaused != musicPaused) PauseMusic(musicPaused);
        SyncFoleyPauseState(pausedForAudio);
    }

    public void DuckMusic(float targetDb, float fadeSeconds = 0.25f)
    {
        if (_music != null) FadeTo(_music, Mathf.DbToLinear(targetDb), fadeSeconds);
    }

    public void SetLayerVolume(string track, float linear, float fadeSeconds = 0f)
    {
        if (!_layers.TryGetValue(track, out var player) || !GodotObject.IsInstanceValid(player)) return;
        if (fadeSeconds <= 0f)
        {
            _fades.Remove(player);
            player.VolumeDb = LinearToDb(linear);
            return;
        }
        FadeTo(player, linear, fadeSeconds);
    }

    public void TickMusicBurst(int zombiesOnScreen, int ticks, bool paused, bool hugeWave = false)
    {
        if (paused || ticks <= 0) return;
        // Only tunes listed in music_schemes.json own a burst state machine. Single-stream
        // tracks (loonboon, conveyer, crazy_dave, menu, ...) resolve to no tune and never tick here.
        if (_state == null || _activeTune == null) return;
        if (_activeTune.Scheme == 2)
        {
            TickNightMusicBurst(_activeTune, zombiesOnScreen, ticks, hugeWave);
            return;
        }
        if (_activeTune.Scheme != 1) return;
        if (hugeWave) _burst.TriggerHuge();
        var position = _music is { Playing: true } ? _music.GetPlaybackPosition() : 0d;
        var markIndex = BurstMarkIndex(_state?.Track, position);
        var previous = _burst.State;
        var previousDrums = _burst.DrumsVolume;
        _burst.Tick(zombiesOnScreen, ticks, markIndex);
        if (AudioVerbose && (previous != _burst.State || previousDrums != _burst.DrumsVolume))
            GD.Print($"[AUDIO] burst {previous}->{_burst.State} z={zombiesOnScreen} " +
                     $"pos={position:F2} mark={markIndex} drums={_burst.DrumsVolume:F2} hihats={_burst.HihatVolume:F2}");
        // r141: Music::SetupVolumeForTune writes CHANNEL volume (the 0..1 burst gains) on top
        // of the song volume. state.VolumeDb is this project's song volume (the melody player's
        // volume), so scheme1 layers must be scaled by the same base linear amplitude, exactly
        // as scheme2 ApplyNightBurstVolumes does. Before this fix burst drums/hihats played at
        // absolute 0 dB while the melody sat at state.VolumeDb (-6 dB), i.e. 6 dB too loud.
        var baseLinear = _state != null ? Mathf.DbToLinear(_state.VolumeDb) : 1f;
        SetLayerVolume("drums", baseLinear * _burst.DrumsVolume, 0f);
        SetLayerVolume("hihats", baseLinear * _burst.HihatVolume, 0f);
        // Pool Watery Graves channel split (Music::SetupVolumeForTune 117-121): channels 18-24
        // belong to BOTH drums (18-28) and hi-hats (18-24,29), and their gain is
        // max(drumsVolume, hihatsVolume).  The optional catalogued "shared" stem carries only
        // those overlap channels: drums.ogg=25-28, hihats.ogg=29, melody.ogg=0-17.
        if (_layers.ContainsKey("shared"))
            SetLayerVolume("shared", baseLinear * Math.Max(_burst.DrumsVolume, _burst.HihatVolume), 0f);
    }

    /// <summary>
    /// r60 scheme2 (night MOONGRAINS): drives the pure MusicBurstScheme2 state machine from
    /// the catalogued timings, derives the main instance's tracker order from the real
    /// playback clock, applies the two linear song-volume multipliers and issues the
    /// JumpToOrder seek on the drums instance. Day scheme1 never enters this method.
    /// </summary>
    private void TickNightMusicBurst(MusicTuneScheme tune, int zombiesOnScreen, int ticks, bool hugeWave)
    {
        if (_nightBurst == null || tune.MainOrder == null) return;
        if (hugeWave) _nightBurst.TriggerHuge();
        var position = _music is { Playing: true } ? _music.GetPlaybackPosition() : 0d;
        var mainOrder = tune.MainOrder.ResolveOrder(position);
        _lastNightMainOrder = mainOrder;
        var prevState = _nightBurst.State;
        var prevDrumsState = _nightBurst.DrumsState;
        var prevQueued = _nightBurst.QueuedMainOrder;
        var jumpOrder = -1;
        for (var i = 0; i < ticks; i++)
        {
            _nightBurst.Tick(zombiesOnScreen, mainOrder);
            if (_nightBurst.DrumsJumpOrder >= 0) jumpOrder = _nightBurst.DrumsJumpOrder;
        }
        if (jumpOrder >= 0)
        {
            _lastDrumsJumpOrder = jumpOrder;
            _lastDrumsJumpMainOrder = mainOrder;
        }
        var idle = prevState == MusicBurstScheme2.BurstOff && _nightBurst.State == MusicBurstScheme2.BurstOff && !_nightVolumesEngaged;
        if (!idle)
        {
            ApplyNightBurstVolumes(tune, jumpOrder);
            // After FINISHING both multipliers are already at their idle values (main 1, drums 0).
            // Drop control so ordinary fades/ducking work again until the next burst trigger.
            if (_nightBurst.State == MusicBurstScheme2.BurstOff) _nightVolumesEngaged = false;
        }
        else
        {
            _lastMainGain = 1f;
            _lastDrumsGain = 0f;
        }
        if (AudioVerbose && (prevState != _nightBurst.State || prevDrumsState != _nightBurst.DrumsState ||
            prevQueued != _nightBurst.QueuedMainOrder || jumpOrder >= 0))
        {
            GD.Print($"[AUDIO] burst scheme=2 {prevState}->{_nightBurst.State} drums:{prevDrumsState}->{_nightBurst.DrumsState} " +
                     $"z={zombiesOnScreen} mainOrder={mainOrder} pos={position:F3} counter={_nightBurst.Counter} drumsCounter={_nightBurst.DrumsCounter} " +
                     $"queued={_nightBurst.QueuedMainOrder} jumpOrder={(jumpOrder >= 0 ? jumpOrder : _nightBurst.DrumsJumpOrder)} " +
                     $"mainGain={_lastMainGain:F4} drumsGain={_lastDrumsGain:F4} " +
                     $"mainDb={MusicPlayerVolumeDb:F2} drumsDb={MusicLayerVolumeDb("drums"):F2}");
        }
    }

    private void ApplyNightBurstVolumes(MusicTuneScheme tune, int jumpOrder)
    {
        if (_state == null || _nightBurst == null) return;
        var baseLinear = Mathf.DbToLinear(_state.VolumeDb);
        if (!_nightVolumesEngaged)
        {
            // The burst owns both song volumes; cancel the incoming 0.5s start fade for melody only here.
            if (_music != null) _fades.Remove(_music);
            _nightVolumesEngaged = true;
        }
        var mainGain = Math.Clamp(_nightBurst.MainVolume, 0f, 1f);
        var drumsGain = Math.Clamp(_nightBurst.DrumsVolume, 0f, 1f);
        _lastMainGain = mainGain;
        _lastDrumsGain = drumsGain;
        if (_music != null && GodotObject.IsInstanceValid(_music))
            _music.VolumeDb = LinearToDb(baseLinear * mainGain);
        var drumsStem = tune.Stems.FirstOrDefault(s => s.OrderJump != null);
        if (drumsStem == null || !_layers.TryGetValue(drumsStem.Name, out var drums) || !GodotObject.IsInstanceValid(drums))
            return;
        _fades.Remove(drums);
        if (jumpOrder >= 0 && drumsStem.OrderJump != null)
        {
            var offset = drumsStem.OrderJump.OffsetOfOrderSeconds(jumpOrder);
            if (offset >= 0d)
            {
                var before = drums.GetPlaybackPosition();
                drums.Seek((float)offset);
                if (AudioVerbose)
                    GD.Print($"[AUDIO] night drums JumpToOrder {jumpOrder} seek={offset:F3}s " +
                             $"posAfter={drums.GetPlaybackPosition():F3}s was={before:F3}s loopOffset={drumsStem.OrderJump.LoopOffsetSeconds:F3}s");
            }
        }
        drums.VolumeDb = LinearToDb(baseLinear * drumsGain);
    }

    /// <summary>GodotObject.Call-friendly bridge for one-shot music requests (LevelAudioBridge).</summary>
    public void PlayMusicTrack(string track, double loopOffsetSeconds, double startAtSeconds,
                               float volumeDb, float fadeSeconds)
    {
        PlayMusic(new MusicState
        {
            Track = track,
            LoopOffsetSeconds = loopOffsetSeconds,
            StartAtSeconds = startAtSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
        });
    }

    /// <summary>
    /// GodotObject.Call-friendly level BGM entry: mainmusic/nightmusic expand to their
    /// melody (base) + drums/hihats layers found under any registered asset root. The
    /// burst layers always start silent. If the stems are not shipped we refuse the
    /// full-mix fallback: mainmusic.ogg already contains drums, which is exactly the
    /// "drums at 0:00" defect. Set PVZ_ALLOW_FULLMIX_FALLBACK=1 only for diagnostics.
    /// </summary>
    public void PlayLevelMusicTrack(string track, double loopOffsetSeconds, float volumeDb,
                                    float fadeSeconds, string? assetRoot = null, bool layered = true,
                                    float fadeInSeconds = 0f)
    {
        var tune = MusicSchemeCatalog.FindByTrack(track);
        if (layered && tune != null)
        {
            var layerDir = FindLayerDirectory(tune.LayerDirectory, tune.MainFile, assetRoot);
            var missing = new List<string>();
            AudioStream? baseStream = null;
            if (layerDir == null)
            {
                missing.Add("sounds/" + tune.LayerDirectory);
            }
            else
            {
                var basePath = Path.Combine(layerDir, tune.MainFile);
                baseStream = File.Exists(basePath) ? LoadStream(basePath) : null;
                if (baseStream == null) missing.Add(tune.MainFile);
                foreach (var stem in tune.Stems)
                    if (!File.Exists(Path.Combine(layerDir, stem.File))) missing.Add(stem.File);
            }
            if (missing.Count > 0 || baseStream == null)
            {
                var roots = string.Join(" | ", LayerRoots(assetRoot));
                GD.PushError($"[AUDIO] layered level music missing: track={tune.Track} scheme={tune.Scheme} " +
                             $"missing=[{string.Join(",", missing)}] roots=[{roots}]; refusing full-mix fallback");
                if (AllowFullMixFallback)
                {
                    GD.PushWarning($"[AUDIO] PVZ_ALLOW_FULLMIX_FALLBACK=1: explicit full-mix fallback for {tune.Track}");
                    PlayLevelMusic(tune.Track, loopOffsetSeconds, volumeDb, fadeSeconds, assetRoot, null, fadeInSeconds);
                }
                return;
            }

            if (tune.Scheme == 2 && tune.MainOrder != null &&
                Math.Abs(loopOffsetSeconds - tune.MainOrder.LoopOffsetSeconds) > 0.001d)
            {
                GD.PushWarning($"[AUDIO] scheme2 main loopOffset={loopOffsetSeconds:F6} differs from catalog main loop start " +
                               $"{tune.MainOrder.LoopOffsetSeconds:F6} (order {tune.MainOrder.LoopOrder})");
            }
            if (tune.LoopOffsetSeconds is double catalogLoop &&
                Math.Abs(loopOffsetSeconds - catalogLoop) > 0.001d)
            {
                GD.PushWarning($"[AUDIO] scheme{tune.Scheme} loopOffset={loopOffsetSeconds:F6} differs from catalog loop start " +
                               $"{catalogLoop:F6} (track {tune.Track})");
            }
            var layers = new List<MusicLayerState>();
            foreach (var stem in tune.Stems)
            {
                layers.Add(new MusicLayerState
                {
                    Track = stem.Name,
                    Path = Path.Combine(layerDir!, stem.File),
                    // Order-region stems loop inside themselves (night drums: order78 at 8s of the 64s order76..91 stem).
                    LoopOffsetSeconds = stem.OrderJump?.LoopOffsetSeconds ?? loopOffsetSeconds,
                    VolumeDb = SilentDb,
                });
            }
            PlayMusic(new MusicState
            {
                Track = tune.Track + "_layers",
                Stream = baseStream,
                LoopOffsetSeconds = loopOffsetSeconds,
                VolumeDb = volumeDb,
                FadeSeconds = fadeSeconds,
                FadeInSeconds = fadeInSeconds,
                RestartIfSame = true,
                Layers = layers,
            });
            foreach (var layer in layers) SetLayerVolume(layer.Track, 0f, 0f);
            GD.Print($"[AUDIO] level layers track={tune.Track} tune={tune.Tune} scheme={tune.Scheme} dir={layerDir} " +
                     $"stems={layers.Count + 1} drums=0 hihats={(tune.FindStem("hihats") != null ? "0" : "none")} " +
                     $"layerLoopOffsets=[{string.Join(",", layers.Select(l => l.Track + ":" + l.LoopOffsetSeconds.ToString("F3")))}]");
            return;
        }
        PlayLevelMusic(track, loopOffsetSeconds, volumeDb, fadeSeconds, assetRoot, null, fadeInSeconds);
    }

    /// <summary>Plays the level BGM (base + optional layers) for a LevelScene. assetRoot is searched before the defaults.</summary>
    public void PlayLevelMusic(string track, double loopOffsetSeconds, float volumeDb = -6f,
                               float fadeSeconds = 1f, string? assetRoot = null,
                               IReadOnlyList<MusicLayerState>? layers = null, float fadeInSeconds = 0f)
    {
        var path = ResolveMusicPath(track, assetRoot);
        var stream = path == null ? null : LoadMusicStream(track, path);
        if (stream == null)
        {
            GD.PushWarning($"[AUDIO] missing level music: {track}");
            return;
        }
        PlayMusic(new MusicState
        {
            Track = track,
            Stream = stream,
            LoopOffsetSeconds = loopOffsetSeconds,
            VolumeDb = volumeDb,
            FadeSeconds = fadeSeconds,
            FadeInSeconds = fadeInSeconds,
            Layers = layers ?? Array.Empty<MusicLayerState>(),
        });
    }

    private sealed class PreparedLayer
    {
        public string Track = string.Empty;
        public AudioStreamPlayer Player = null!;
        public MusicLayerState Layer = null!;
    }

    /// <summary>
    /// r141: load every layer stream and build every layer player BEFORE the main stream starts.
    /// The old StartLayers loaded Ogg files and created nodes after _music.Play, so drums/hihats
    /// could begin one AudioServer mix block (4096 frames = 92.9 ms @44.1 kHz) later; long loads
    /// could even leave only one of them on time. This method performs no playback.
    /// </summary>
    private List<PreparedLayer> PrepareLayers(MusicState state)
    {
        var prepared = new List<PreparedLayer>();
        if (state.Layers == null || state.Layers.Count == 0) return prepared;
        foreach (var layer in state.Layers)
        {
            var stream = layer.Path != null ? LoadMusicStream(layer.Track, layer.Path) : LoadMusicStream(layer.Track, null);
            if (stream == null)
            {
                GD.PushError($"[AUDIO] missing layer: {layer.Track} path={layer.Path}");
                continue;
            }
            if (stream is AudioStreamOggVorbis ogg)
            {
                ogg.Loop = layer.Loop;
                ogg.LoopOffset = (float)layer.LoopOffsetSeconds;
            }
            var player = MakePlayer("Layer_" + layer.Track, MusicBus);
            player.Stream = stream;
            player.VolumeDb = layer.VolumeDb;
            prepared.Add(new PreparedLayer { Track = layer.Track, Player = player, Layer = layer });
        }
        return prepared;
    }

    /// <summary>r141: called inside AudioServer.Lock() right after the main player's Play(), so
    /// all prepared layers register on the same mixer block and share the main start position.</summary>
    private void StartPreparedLayers(List<PreparedLayer> prepared, MusicState state, double layerStartAt)
    {
        foreach (var item in prepared)
        {
            var layer = item.Layer;
            var player = item.Player;
            player.Play((float)layerStartAt);
            player.StreamPaused = _musicPaused;
            _layers[item.Track] = player;
            FadeTo(player, Mathf.DbToLinear(layer.VolumeDb), state.FadeSeconds);
            if (AudioVerbose)
                GD.Print($"[AUDIO] layer start track={item.Track} path={layer.Path} " +
                         $"vol={layer.VolumeDb:F1}dB startAt={layerStartAt:F2} " +
                         $"loopOffset={layer.LoopOffsetSeconds:F6}");
        }
    }

    // ---------------------------------------------------------------- sfx

    public void PlaySfx(AudioStream? stream, float volumeDb = 0f, float pitch = 1f)
    {
        if (stream == null) return;
        var player = NextSfxVoice();
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.PitchScale = pitch;
        player.Play();
    }

    public void PlaySfx(string id, float volumeDb = 0f, float pitch = 1f)
    {
        var stream = LoadSfxStream(id);
        if (AudioVerbose)
            GD.Print($"[AUDIO] sfx id={id} path={ResolveSfxPath(id)} stream={stream != null} " +
                     $"vol={volumeDb:F1}dB pitch={pitch:F2}");
        PlaySfx(stream, volumeDb, pitch);
    }

    /// <summary>
    /// GodotObject.Call-friendly alias. Godot binds one method per name and the
    /// AudioStream/string PlaySfx overloads are ambiguous through Call; the
    /// LevelAudioBridge must use this unique name so Ready/foley cues are audible.
    /// </summary>
    public void PlaySfxById(string id, float volumeDb = 0f, float pitch = 1f) =>
        PlaySfx(id, volumeDb, pitch);

    /// <summary>GodotObject.Call-friendly alias for the persistent slot (no overload ambiguity).</summary>
    public void PlaySfxPersistentById(string id, float volumeDb = 0f) =>
        PlaySfxPersistent(id, volumeDb);

    public void PlaySfxPersistent(string id, float volumeDb = 0f)
    {
        var stream = LoadSfxStream(id);
        if (AudioVerbose)
            GD.Print($"[AUDIO] persistent id={id} path={ResolveSfxPath(id)} stream={stream != null} vol={volumeDb:F1}dB");
        PlaySfxPersistent(stream, id, volumeDb);
    }

    public void PlaySfxPersistent(AudioStream? stream, string key, float volumeDb = 0f)
    {
        if (stream == null) return;
        if (!_persistent.TryGetValue(key, out var player) || !GodotObject.IsInstanceValid(player))
        {
            player = MakePlayer("Persistent_" + key, SfxBus);
            _persistent[key] = player;
        }
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.PitchScale = 1f;
        player.Play();
    }

    public void PlayCue(string cue)
    {
        if (FoleyCueTable.TryGet(cue, out var spec))
        {
            // Direct callers outside a board: isolated deterministic fallback with a
            // one-update-per-call detached clock. Board playback never comes here.
            PlayFoleyCue(cue, spec, _detachedFoleyRng, _detachedFoleyUpdateCount++, audible: true, DefaultBank);
            return;
        }
        if (!Cues.TryGetValue(cue, out var def) || def.Files.Length == 0) return;
        PlayNonFoleyCue(cue, def);
    }

    /// <summary>
    /// r44/r45 production LevelRuntime path. Every original Foley row (FoleyCueTable) draws
    /// its optional wrapper pitch and its candidate variant from the SAME shared board
    /// Mt19937 (<paramref name="boardRng"/>) used by zombie spawn, groan chance/reset and all
    /// other gameplay rolls; the 10-update guard uses the board's 100 Hz update count
    /// (<paramref name="updateCount"/>, LevelRuntime.Tick) and per-type 8-voice pools.
    /// <paramref name="audible"/> = false is the resume replay path: the request still runs
    /// through the full plan/RNG/pool state (so a silent fast-forward consumes exactly the
    /// same tokens and keeps the same guard decisions when the bank is fed the snapshot's
    /// Foley release journal) but the started voice is muted (-80 dB) and, in the bridge,
    /// no CueLog entry is recorded. Non-Foley approximations are dropped
    /// silently on replay and still use the historical private RNG during normal play.
    /// <paramref name="bank"/> is the runtime's isolated Foley voice table (r45); null keeps
    /// the process-wide DefaultBank for direct probe/tool calls.
    /// </summary>
    public void PlayCueWithBoardRandom(string cue, Mt19937 boardRng, int updateCount,
        bool audible = true, FoleyBank? bank = null, float explicitPitchSemitones = 0f)
    {
        ArgumentNullException.ThrowIfNull(boardRng);
        if (FoleyCueTable.TryGet(cue, out var spec))
        {
            PlayFoleyCue(cue, spec, boardRng, updateCount, audible, bank ?? DefaultBank, explicitPitchSemitones);
            return;
        }
        if (!Cues.TryGetValue(cue, out var def) || def.Files.Length == 0) return;
        if (!audible) return;
        PlayNonFoleyCue(cue, def);
    }

    private void PlayNonFoleyCue(string cue, CueDef def)
    {
        var file = def.Files[_rng.RandiRange(0, def.Files.Length - 1)];
        var stream = LoadSfxStream(file);
        if (stream == null) return;
        var pitch = def.PitchJitter > 0f ? 1f + _rng.RandfRange(-def.PitchJitter, def.PitchJitter) : 1f;
        LastNonFoleyCue = cue;
        LastNonFoleyFile = file;
        LastNonFoleyVolumeDb = def.VolumeDb;
        LastNonFoleyStarted = true;
        if (AudioVerbose)
            GD.Print($"[AUDIO] cue={cue} file={file} stream={stream != null} vol={def.VolumeDb:F1}dB");
        if (cue is "huge_wave" or "lose")
            PlaySfxPersistent(stream, cue, def.VolumeDb);
        else
            PlaySfx(stream, def.VolumeDb, pitch);
    }

    /// <summary>
    /// Original PvzpFoley::PlayFoley / PlayFoleyPitch (local 0x515240 / 0x515020 / 0x514fe0 /
    /// 0x514f70), implemented through the pure FoleyRules.Plan oracle and FoleyCueTable row:
    ///  1. caller-side pitch (PlayFoley wrapper / appear inline / impact callsite): when
    ///     pitchRange != 0, RandFloat(pitchRange) is consumed BEFORE core, even if the core
    ///     then rejects the request. Negative ranges (BIGCHOMP/BOWLINGIMPACT/...) pitch down.
    ///  2. core releases finished instances, then HasFoleyPlayedTooRecently scans all 8 slots
    ///     of this Foley TYPE (not cue name): any active slot with (updateCount - startTime)
    ///     &lt; 10 blocks non-loop playback. hit/splat/mower_splat share FOLEY_SPLAT type 1;
    ///     plastichit type 0x3A; shield_hit type 0x2E; every row has its own type id.
    ///  3. loop rows skip the guard; one-at-a-time rows (FOLEY_DIGGER, flags 0x07) refresh a
    ///     live instance's start time without drawing Rand(N).
    ///  4. first free slot out of 8; all live -> drop without touching the RNG.
    ///  5. one shared Rand(candidate count) at 0x515188 selects the file from the original
    ///     candidate array (THROW = [throw, throw, throw, throw2], BRAINS = 9, SPLAT = 3...).
    ///     DONT_REPEAT is not set for any modelled row.
    ///  6. pitch ratio = powf(1.0594630943592953, semitones) (SDLSoundInstance.AdjustPitch).
    /// Volume: original Foley has no per-type gain; modelled rows are 0 dB on the global Sfx
    /// bus, except flags 0x08 USES_MUSIC_VOLUME (win) which applies mMusicVolume/mSfxVolume
    /// (local 0x515460) so the Sfx bus scaling leaves the Music volume. During silent replay
    /// the request still mutates the RNG and 100 Hz slot schedule, but no Godot stream is
    /// started (the voice is prepared at SilentDb); no audible tail leaks after resume.
    /// r46: slot liveness comes from the deterministic 100 Hz schedule, never from Godot's
    /// wall-clock AudioStreamPlayer.Playing, so a synchronous fast-forward expires voices
    /// exactly like real-time play. Lifetime = ceil(stream length / pitchScale * 100) ticks;
    /// loop rows stay live until StopFoleyCue (FOLEY_DIGGER -> SodEndTick).
    /// r48 / R47A-01/02: unpaused liveness is purely the r46 tick schedule; a real
    /// AudioStreamPlayer.Playing=false before tick expiry never moves guard/RNG (no jitter).
    /// Only at the pause boundary are real Playing states observed: candidates Playing at
    /// pause start that are !Playing at unpause become PendingRelease and are released
    /// before the next same-type request's guard (original 0x514f70 effect). Silent replay
    /// rows still expire by tick. Silent replay (audible=false) consumes the normal run's
    /// recorded FoleyReleaseEvent journal / pending mask, never wall-clock audio.
    /// </summary>
    private void PlayFoleyCue(string cue, FoleyCueSpec spec, Mt19937 rng, int updateCount,
        bool audible, FoleyBank bank, float explicitPitchSemitones = 0f)
    {
        // r48: catch pause/unpause even when a probe (or UI) requests audio in the same
        // frame it clears the tree pause, before the next _Process runs.
        if (IsInsideTree()) SyncFoleyPauseState(GetTree().Paused);
        var pool = bank.GetPool(spec.FoleyType);
        var voices = pool.Voices;
        var starts = pool.Starts;
        var slotCount = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
        var typeRequestIndex = bank.NextTypeRequestIndex(spec.FoleyType);
        int releasedFinished;
        if (bank.IsReplayingReleaseJournal)
        {
            // r48 silent resume replay: consume the same pause-ended release directives
            // the normal run recorded, at the same (Foley type, request ordinal).
            var releaseMask = bank.SlotsToReleaseForReplay(spec.FoleyType, typeRequestIndex);
            releasedFinished = ReleaseSlotsByMask(pool, releaseMask, updateCount);
        }
        else
        {
            // r48 normal play: only voices verified as really finished at the unpause
            // boundary are pending. Unpaused liveness is the deterministic r46 tick
            // schedule; real AudioStreamPlayer.Playing is never consulted here.
            releasedFinished = ReleasePendingFinished(pool, updateCount, out var releasedMask);
            bank.RecordLiveRelease(spec.FoleyType, typeRequestIndex, releasedMask);
        }
        var states = new List<FoleyVoiceState>(slotCount);
        for (var i = 0; i < slotCount; i++)
        {
            // Every pre-guard release (0x514f70) was already applied to the real pool
            // above, so Plan sees truthful post-release tick-active states.
            states.Add(new FoleyVoiceState(pool.IsActive(i, updateCount), starts[i]));
        }

        var rngHashBefore = rng.StateHash();
        var attempt = FoleyRules.Plan(rng, updateCount, states, spec.Candidates.Length, spec.PitchRange,
            spec.PitchBeforeCore, spec.Loop, spec.OneAtATime, explicitPitchSemitones);
        LastFoleyRngHashBefore = rngHashBefore;
        LastFoleyRngHashAfter = rng.StateHash();
        LastFoleyCue = cue;
        LastFoleyUpdateCount = updateCount;
        LastFoleyReleasedFinished = releasedFinished;
        LastFoleyPitchDrawn = attempt.PitchDrawn;
        LastFoleyPitchSemitones = attempt.PitchDrawn ? attempt.PitchSemitones : 0f;
        LastFoleyVariantDrawn = attempt.VariantDrawn;
        LastFoleyVariant = attempt.VariantIndex;
        LastFoleyFile = string.Empty;
        LastFoleyStarted = false;
        LastFoleyReused = attempt.Reused;
        LastFoleyExpiresAt = 0;
        LastFoleyLifetimeUpdates = 0;
        LastFoleyLoop = spec.Loop;
        LastFoleyAudible = audible;
        LastFoleyVolumeDb = SilentDb;
        if (!attempt.Accepted)
            return;

        var slot = attempt.SlotIndex;
        pool.EnsureMetadata(slot);
        if (attempt.Reused)
        {
            // 0x5150ad..0x5150c6: live one-at-a-time instance, refcount++ and startTime refresh.
            while (starts.Count <= slot)
                starts.Add(int.MinValue);
            starts[slot] = updateCount;
            pool.PendingRelease[slot] = false;
            pool.PauseCandidate[slot] = false;
            pool.PausedForGamePause[slot] = false;
            LastFoleyExpiresAt = pool.ExpiresAt[slot];
            LastFoleyLifetimeUpdates = pool.Lifetimes[slot];
            LastFoleyLoop = pool.Looping[slot];
            LastFoleyVolumeDb = pool.MusicVolume[slot] ? FoleyMusicVolumeDb() : 0f;
            return;
        }
        AudioStreamPlayer? voice = null;
        if (slot < voices.Count && GodotObject.IsInstanceValid(voices[slot]))
            voice = voices[slot];
        if (voice is null)
        {
            voice = MakePlayer($"Foley_{cue}_{slot}", SfxBus);
            if (slot < voices.Count) voices[slot] = voice;
            else voices.Add(voice);
        }
        while (starts.Count <= slot)
            starts.Add(int.MinValue);

        var file = spec.Candidates[attempt.VariantIndex];
        LastFoleyFile = file;
        var stream = LoadSfxStream(file);
        if (stream is null)
            return; // original consumed Rand(N) before GetSoundInstance returned null

        var pitch = attempt.PitchDrawn ? FoleyRules.PitchScale(attempt.PitchSemitones) : 1f;
        // r46: 100 Hz lifetime schedule from the selected clip's decoded length and pitch.
        var loop = spec.Loop;
        var lifetimeUpdates = FoleyRules.VoiceLifeUpdates(stream.GetLength(), pitch);
        var expiresAt = FoleyRules.SlotExpiresAt(updateCount, lifetimeUpdates, loop);
        var volumeDb = !audible ? SilentDb : spec.UsesMusicVolume ? FoleyMusicVolumeDb() : 0f;
        if (stream is AudioStreamOggVorbis ogg)
        {
            // Original Play(aIsLooping) keeps FOLEY_DIGGER looping until StopFoley(0x21).
            ogg.Loop = loop;
            if (loop) ogg.LoopOffset = 0d;
        }
        if (AudioVerbose)
            GD.Print($"[AUDIO] foley cue={cue} type={spec.FoleyType} variant={attempt.VariantIndex} file={file} pitch={pitch:F3} vol={volumeDb:F1}dB update={updateCount} life={lifetimeUpdates} expire={expiresAt} loop={loop} audible={audible}");
        voice.Stream = stream;
        voice.VolumeDb = volumeDb;
        voice.PitchScale = pitch;
        if (audible)
            voice.Play();
        else if (voice.Playing)
            voice.Stop(); // silent replay: plan/slot state only, no wall-clock stream
        starts[slot] = updateCount;
        pool.ExpiresAt[slot] = expiresAt;
        pool.Lifetimes[slot] = lifetimeUpdates;
        pool.Looping[slot] = loop;
        pool.MusicVolume[slot] = spec.UsesMusicVolume;
        pool.Sounded[slot] = audible;
        pool.PendingRelease[slot] = false;
        pool.PauseCandidate[slot] = false;
        pool.PausedForGamePause[slot] = false;
        pool.Files[slot] = file;
        pool.Pitches[slot] = attempt.PitchDrawn ? attempt.PitchSemitones : 0f;
        LastFoleyExpiresAt = expiresAt;
        LastFoleyLifetimeUpdates = lifetimeUpdates;
        LastFoleyLoop = loop;
        LastFoleyVolumeDb = volumeDb;
        LastFoleyStarted = true;
    }

    /// <summary>
    /// r48 / R46A-01 + R47A-01/02: original PvzpFoley::ReleaseFinishedInstances (0x514f70)
    /// effect before the 10-update guard. Wall-clock end is only evaluated at the pause
    /// boundary (BeginFoleyPause/EndFoleyPause -> PendingRelease); normal unpaused play
    /// stays on the deterministic tick schedule. Silent replay never starts a stream and
    /// applies the normal run's recorded journal instead. Returns freed slot count and mask.
    /// </summary>
    private static int ReleasePendingFinished(FoleyPool pool, int updateCount, out int releasedMask)
    {
        releasedMask = 0;
        var released = 0;
        var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
        for (var i = 0; i < count; i++)
        {
            if (!pool.IsPendingRelease(i)) continue;
            pool.PendingRelease[i] = false;
            if (!pool.IsActive(i, updateCount)) continue;
            pool.ReleaseSlot(i, updateCount);
            releasedMask |= 1 << i;
            released++;
        }
        return released;
    }

    /// <summary>r48 replay side of 0x514f70: release exactly the recorded slots before Plan.</summary>
    private static int ReleaseSlotsByMask(FoleyPool pool, int releaseMask, int updateCount)
    {
        if (releaseMask == 0) return 0;
        var released = 0;
        var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
        for (var i = 0; i < count; i++)
        {
            if ((releaseMask & (1 << i)) == 0) continue;
            if (i < pool.PendingRelease.Count) pool.PendingRelease[i] = false;
            if (!pool.IsActive(i, updateCount)) continue;
            pool.ReleaseSlot(i, updateCount);
            released++;
        }
        return released;
    }

    private static bool IsPlayerPlaying(AudioStreamPlayer? player) =>
        player is not null && GodotObject.IsInstanceValid(player) && player.Playing;

    /// <summary>r48: mirror GetTree().Paused transitions into the pause-boundary Foley lifecycle.</summary>
    private void SyncFoleyPauseState(bool paused)
    {
        if (_foleyPauseObserved == paused) return;
        _foleyPauseObserved = paused;
        if (paused)
        {
            _foleyPauseStartedUnixMsec = NowUnixMsec();
            MarkPauseCandidates(DefaultBank);
            for (var b = 0; b < _banks.Count; b++) MarkPauseCandidates(_banks[b]);
            MuteOnPauseFoley(DefaultBank);
            for (var b = 0; b < _banks.Count; b++) MuteOnPauseFoley(_banks[b]);
        }
        else
        {
            _foleyPauseStartedUnixMsec = 0;
            ResumeOnPauseFoley(DefaultBank);
            for (var b = 0; b < _banks.Count; b++) ResumeOnPauseFoley(_banks[b]);
            ResolvePauseCandidates(DefaultBank);
            for (var b = 0; b < _banks.Count; b++) ResolvePauseCandidates(_banks[b]);
        }
    }

    /// <summary>
    /// r141 review F-05: PvzpFoley::GamePause 320-351. On pause entry every audible instance of
    /// a FoleyType carrying FOLEYFLAGS_MUTE_ON_PAUSE (local rows 14/33/49/54/100: jackinthebox,
    /// foley_digger, rain, gravebusterchomp, dancer) is stopped. These slots clear PauseCandidate
    /// so the normal PendingRelease logic cannot synthesize an ended voice from the deliberate
    /// Stop. On unpause the same still-live slot replays its stream (Play()); non-muted FoleyTypes
    /// keep the pre-existing r48 pause candidate behaviour.
    /// </summary>
    private static void MuteOnPauseFoley(FoleyBank bank)
    {
        foreach (var pair in bank.PoolsByType)
        {
            if (!FoleyCueTable.IsMuteOnPauseType(pair.Key)) continue;
            var pool = pair.Value;
            var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
            if (count > 0) pool.EnsureMetadata(count - 1);
            for (var i = 0; i < count; i++)
            {
                if (!pool.IsSounded(i) || !pool.IsPauseCandidate(i)) continue;
                pool.PausedForGamePause[i] = true;
                pool.PauseCandidate[i] = false;
                if (i < pool.Voices.Count && GodotObject.IsInstanceValid(pool.Voices[i]))
                    pool.Voices[i].Stop();
                else
                    pool.PausedForGamePause[i] = false;
            }
        }
    }

    private static void ResumeOnPauseFoley(FoleyBank bank)
    {
        foreach (var pair in bank.PoolsByType)
        {
            if (!FoleyCueTable.IsMuteOnPauseType(pair.Key)) continue;
            var pool = pair.Value;
            for (var i = 0; i < pool.PausedForGamePause.Count; i++)
            {
                if (!pool.PausedForGamePause[i]) continue;
                pool.PausedForGamePause[i] = false;
                if (!pool.IsSounded(i) || i >= pool.Voices.Count) continue;
                var voice = pool.Voices[i];
                if (GodotObject.IsInstanceValid(voice)) voice.Play();
            }
        }
    }

    /// <summary>
    /// v1.1.0 S19: PvzpFoley::GamePause (TodFoley.cpp 315-356). Board::InitSurvivalStage 1280
    /// calls GamePause(true) and Board::StartLevel 1694 calls GamePause(false) for the repick
    /// cutscene. Every live (refCount != 0) instance of a FOLEYFLAGS_MUTE_ON_PAUSE foley type
    /// is stopped and remembered on entry, then replayed on exit; non-muted foley types are
    /// not touched (unlike the tree-pause MarkPauseCandidates path, which is left unchanged).
    /// </summary>
    public void GamePauseFoley(bool enteringPause)
    {
        if (enteringPause)
        {
            PauseMuteOnPauseFoley(DefaultBank);
            for (var b = 0; b < _banks.Count; b++) PauseMuteOnPauseFoley(_banks[b]);
        }
        else
        {
            ResumeOnPauseFoley(DefaultBank);
            for (var b = 0; b < _banks.Count; b++) ResumeOnPauseFoley(_banks[b]);
        }
    }

    private static void PauseMuteOnPauseFoley(FoleyBank bank)
    {
        foreach (var pair in bank.PoolsByType)
        {
            if (!FoleyCueTable.IsMuteOnPauseType(pair.Key)) continue;
            var pool = pair.Value;
            var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
            if (count > 0) pool.EnsureMetadata(count - 1);
            for (var i = 0; i < Math.Min(count, pool.PausedForGamePause.Count); i++)
            {
                if (!pool.IsSounded(i))
                {
                    pool.PausedForGamePause[i] = false;
                    continue;
                }
                pool.PausedForGamePause[i] = true;
                if (i < pool.Voices.Count && GodotObject.IsInstanceValid(pool.Voices[i]))
                    pool.Voices[i].Stop();
            }
        }
    }

    /// <summary>Only audible slots whose real stream is Playing at pause start are candidates.</summary>
    private static void MarkPauseCandidates(FoleyBank bank)
    {
        foreach (var pool in bank.Pools)
        {
            var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
            if (count > 0) pool.EnsureMetadata(count - 1);
            for (var i = 0; i < pool.PauseCandidate.Count; i++)
            {
                if (i >= count) { pool.PauseCandidate[i] = false; continue; }
                // r51: a saved pause candidate restored by FinishFoleyReplay is already a candidate
                // of the logical pause that is being continued here (resume prompt after a reload
                // or a fresh-process replay); keep it. All other slots are recomputed from the
                // real stream state exactly as before (ResolvePauseCandidates clears every candidate
                // at unpause, so no stale candidate survives a normal pause cycle).
                pool.PauseCandidate[i] = pool.IsSounded(i) &&
                    (pool.PauseCandidate[i] || IsPlayerPlaying(pool.Voices[i]));
            }
        }
    }

    /// <summary>At unpause, a candidate that is no longer Playing becomes PendingRelease (0x514f70 next request).</summary>
    private static void ResolvePauseCandidates(FoleyBank bank)
    {
        foreach (var pool in bank.Pools)
        {
            var count = Math.Min(pool.SlotCount, FoleyRules.VoiceLimit);
            for (var i = 0; i < count; i++)
            {
                if (!pool.IsPauseCandidate(i)) continue;
                pool.PauseCandidate[i] = false;
                var playing = IsPlayerPlaying(pool.Voices[i]);
                if (FoleyPausePolicy.ShouldScheduleRelease(true, playing, pool.IsSounded(i)))
                    pool.PendingRelease[i] = true;
            }
        }
    }

    /// <summary>r46: effective per-voice gain for FOLEYFLAGS_USES_MUSIC_VOLUME (local 0x515460).</summary>
    private static float FoleyMusicVolumeDb()
    {
        try
        {
            MenuSettings.EnsureLoaded();
            return FoleyRules.UsesMusicVolumeDb(MenuSettings.MusicVolume, MenuSettings.SfxVolume);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AUDIO] foley music volume read failed: {ex.Message}");
            return SilentDb;
        }
    }

    public void PlayUiClick()
    {
        // The real asset root is registered after autoload _Ready (MenuAssets/LevelAssets);
        // retry lazily so the first click after a scene switch is audible.
        _clickStream ??= LoadSfxStream("buttonclick.ogg");
        if (_clickStream == null)
        {
            if (!_uiClickWarned)
            {
                _uiClickWarned = true;
                GD.PushWarning("[AUDIO] buttonclick.ogg not found; UI clicks silent");
            }
            return;
        }
        var player = _clicks[_clickCursor];
        _clickCursor = (_clickCursor + 1) % _clicks.Count;
        player.Stream = _clickStream;
        player.VolumeDb = 0f;
        player.PitchScale = 1f;
        player.Play();
        GD.Print("[AUDIO] ui click");
    }

    public void StopSfx(string key)
    {
        if (_persistent.TryGetValue(key, out var player) && GodotObject.IsInstanceValid(player))
            player.Stop();
        // r45: win is FOLEY_WINMUSIC (Foley type 59) now; LevelScene calls StopSfx("win") when
        // leaving the award screen. Stop that type in the default bank and every runtime bank.
        if (FoleyCueTable.TryGet(key, out var spec))
            StopFoleyType(spec.FoleyType);
    }

    private void StopFoleyType(int foleyType)
    {
        if (DefaultBank.TryGetPool(foleyType, out var defaultPool))
            StopFoleyPool(defaultPool, long.MinValue);
        foreach (var bank in _banks)
            if (bank.TryGetPool(foleyType, out var pool))
                StopFoleyPool(pool, long.MinValue);
    }

    /// <summary>
    /// r46: bank-aware StopFoley for a tick-scheduled cue (FOLEY_DIGGER at SodEndTick).
    /// Marks every slot of that type inactive at <paramref name="updateCount"/> so the
    /// deterministic schedule matches the stopped audio (0x515020 StopFoley semantics).
    /// </summary>
    public void StopFoleyCue(string cue, FoleyBank? bank, int updateCount)
    {
        if (!FoleyCueTable.TryGet(cue, out var spec)) return;
        var target = bank ?? DefaultBank;
        if (target.TryGetPool(spec.FoleyType, out var pool))
            StopFoleyPool(pool, updateCount);
    }

    private static void StopFoleyPool(FoleyPool pool, long expiresAtTick)
    {
        pool.EnsureMetadata(Math.Max(0, pool.Voices.Count - 1));
        for (var i = 0; i < pool.Voices.Count; i++)
        {
            if (i < pool.Looping.Count) pool.Looping[i] = false;
            if (i < pool.ExpiresAt.Count) pool.ExpiresAt[i] = expiresAtTick;
            if (i < pool.Sounded.Count) pool.Sounded[i] = false;
            if (i < pool.PauseCandidate.Count) pool.PauseCandidate[i] = false;
            if (i < pool.PendingRelease.Count) pool.PendingRelease[i] = false;
            if (i < pool.PausedForGamePause.Count) pool.PausedForGamePause[i] = false;
            var voice = pool.Voices[i];
            if (GodotObject.IsInstanceValid(voice))
                voice.Stop();
        }
    }

    // ------------------------------------------------------------ r46: bank lifetime / music-volume foley

    /// <summary>
    /// r46: drop a per-board Foley bank and free its AudioStreamPlayer nodes. Called from
    /// LevelAudioBridge when its scene owner leaves the tree, so reopening/restarting
    /// levels no longer leaves every old bank attached to the autoload forever.
    /// Idempotent; the process-wide DefaultBank is never released here.
    /// </summary>
    public void ReleaseFoleyBank(FoleyBank? bank)
    {
        if (bank == null || !_banks.Remove(bank)) return;
        foreach (var pool in bank.Pools)
        {
            foreach (var voice in pool.Voices)
            {
                if (!GodotObject.IsInstanceValid(voice)) continue;
                voice.Stop();
                voice.QueueFree();
            }
            pool.Voices.Clear();
            pool.Starts.Clear();
            pool.ExpiresAt.Clear();
            pool.Lifetimes.Clear();
            pool.Looping.Clear();
            pool.MusicVolume.Clear();
            pool.Files.Clear();
            pool.Pitches.Clear();
            pool.Sounded.Clear();
            pool.PauseCandidate.Clear();
            pool.PendingRelease.Clear();
            pool.PausedForGamePause.Clear();
        }
    }

    /// <summary>r46: current count of live per-board banks (diagnostics/leak probe).</summary>
    public int RuntimeFoleyBankCount => _banks.Count;

    /// <summary>r46: original PvzpFoley::RehookupSoundWithMusicVolume for USES_MUSIC_VOLUME rows.</summary>
    public void RefreshMusicVolumeFoleys()
    {
        try
        {
            MenuSettings.EnsureLoaded();
            RefreshMusicVolumeFoleys(MenuSettings.MusicVolume, MenuSettings.SfxVolume);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AUDIO] foley music volume refresh failed: {ex.Message}");
        }
    }

    public void RefreshMusicVolumeFoleys(float musicLinear, float sfxLinear)
    {
        var db = FoleyRules.UsesMusicVolumeDb(musicLinear, sfxLinear);
        ApplyMusicVolumeFoleys(DefaultBank, db);
        foreach (var bank in _banks) ApplyMusicVolumeFoleys(bank, db);
    }

    private static void ApplyMusicVolumeFoleys(FoleyBank bank, float volumeDb)
    {
        foreach (var pool in bank.Pools)
        {
            var count = Math.Min(pool.SlotCount, Math.Min(pool.MusicVolume.Count, pool.Voices.Count));
            for (var i = 0; i < count; i++)
            {
                if (!pool.MusicVolume[i] || !GodotObject.IsInstanceValid(pool.Voices[i])) continue;
                pool.Voices[i].VolumeDb = volumeDb;
            }
        }
    }

    public void StopAllSfx(float fadeSeconds = 0)
    {
        foreach (var player in _sfx) player.Stop();
        foreach (var player in _clicks) player.Stop();
        foreach (var player in _persistent.Values) player.Stop();
        // r48 / R47A P3: Foley voices live in per-type bank pools with ProcessMode.Always;
        // stopping only the generic voice arrays left them sounding and tick-active.
        StopAllFoleyVoices(DefaultBank);
        for (var b = 0; b < _banks.Count; b++) StopAllFoleyVoices(_banks[b]);
    }

    private static void StopAllFoleyVoices(FoleyBank bank)
    {
        bank.RecordStopAllReleaseDirectives();
        foreach (var pool in bank.Pools) StopFoleyPool(pool, long.MinValue);
    }

    /// <summary>
    /// v1.1.3 V113-cleanup: stop every transient gameplay sound owned by the finished round /
    /// old board: all Foley voices of the board bank (dancer / jack-in-the-box / digger loops,
    /// one-shot foley), DefaultBank foley loops (win music foley, menu foley), the autoload SFX
    /// one-shots and the persistent sample slots (hugewave etc.). Music states and the UI click
    /// pool are untouched — the caller's normal music switch (FadeOut(500)+preview / StopMusic
    /// on restart) keeps ownership of BGM and new UI clicks keep working. Returns stopped voices.
    /// </summary>
    public int StopTransientGameplayAudio(FoleyBank? boardBank, string reason)
    {
        var stopped = 0;
        var bankFoley = 0;
        if (boardBank != null && _banks.Contains(boardBank))
        {
            foreach (var pool in boardBank.Pools) bankFoley += pool.Voices.Count;
            StopAllFoleyVoices(boardBank);
        }
        var defaultFoley = 0;
        foreach (var pool in DefaultBank.Pools) defaultFoley += pool.Voices.Count;
        StopAllFoleyVoices(DefaultBank);
        var sfx = 0;
        foreach (var player in _sfx)
        {
            if (!GodotObject.IsInstanceValid(player)) continue;
            if (player.Playing) stopped++;
            player.Stop();
            sfx++;
        }
        var persistent = 0;
        foreach (var player in _persistent.Values)
        {
            if (!GodotObject.IsInstanceValid(player)) continue;
            if (player.Playing) stopped++;
            player.Stop();
            persistent++;
        }
        GD.Print($"[AUDIO] transient cleanup reason={reason} boardBank={(boardBank != null)} " +
                 $"bankFoleyVoices={bankFoley} defaultFoleyVoices={defaultFoley} sfxPlayers={sfx} persistentSlots={persistent} stoppedPlaying={stopped}");
        return stopped;
    }

    // ---------------------------------------------------------------- volumes/buses

    public static void EnsureBuses()
    {
        EnsureBus(MusicBus);
        EnsureBus(SfxBus);
    }

    private static void EnsureBus(string bus)
    {
        if (AudioServer.GetBusIndex(new StringName(bus)) >= 0) return;
        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, new StringName(bus));
    }

    public void ApplyMenuVolumes()
    {
        try
        {
            MenuSettings.EnsureLoaded();
            ApplyBusVolumes(MenuSettings.MusicVolume, MenuSettings.SfxVolume);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AUDIO] menu volume read failed: {ex.Message}");
        }
    }

    public void ApplyBusVolumes(float musicLinear, float sfxLinear)
    {
        SetBusVolume(MusicBus, musicLinear);
        SetBusVolume(SfxBus, sfxLinear);
        // r46: flags 0x08 Foley (win) follows MusicVolume at fixed Sfx bus gain (0x515460).
        RefreshMusicVolumeFoleys(musicLinear, sfxLinear);
    }

    public static void SetBusVolume(string bus, float linear)
    {
        var index = AudioServer.GetBusIndex(new StringName(bus));
        if (index < 0) return;
        var silence = linear <= 0.0001f;
        AudioServer.SetBusMute(index, silence);
        AudioServer.SetBusVolumeDb(index, silence ? SilentDb : 20f * MathF.Log10(linear));
    }

    // ---------------------------------------------------------------- helpers

    private AudioStreamPlayer MakePlayer(string name, string bus)
    {
        var player = new AudioStreamPlayer
        {
            Name = name,
            Bus = new StringName(bus),
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(player);
        return player;
    }

    private AudioStreamPlayer NextSfxVoice()
    {
        foreach (var player in _sfx)
            if (!player.Playing) return player;
        var fallback = _sfx[_sfxCursor];
        _sfxCursor = (_sfxCursor + 1) % _sfx.Count;
        return fallback;
    }

    private void FadeTo(AudioStreamPlayer player, float toLinear, float seconds, bool stopWhenDone = false)
    {
        if (!GodotObject.IsInstanceValid(player)) return;
        if (seconds <= 0.0001f)
        {
            _fades.Remove(player);
            player.VolumeDb = LinearToDb(toLinear);
            if (stopWhenDone) player.Stop();
            return;
        }
        var from = player.VolumeDb <= SilentDb + 0.01f ? 0f : Mathf.DbToLinear(player.VolumeDb);
        _fades[player] = new Fade
        {
            From = from,
            To = Mathf.Max(0f, toLinear),
            Duration = seconds,
            StopWhenDone = stopWhenDone,
        };
        player.VolumeDb = LinearToDb(from);
    }

    private static float LinearToDb(float linear) =>
        linear <= 0.0001f ? SilentDb : Mathf.LinearToDb(linear);

    private static void ApplyLoop(AudioStream stream, MusicState state)
    {
        if (stream is not AudioStreamOggVorbis ogg) return;
        ogg.Loop = state.Loop;
        ogg.LoopOffset = (float)state.LoopOffsetSeconds;
    }

    private static string ToAbsolute(string path)
    {
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        if (Path.IsPathRooted(path)) return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    /// <summary>
    /// Registers the runtime asset root used by MenuAssets/StartupAssets/LevelAssets.
    /// The exported r12 build keeps every sound under a single startup_slice root, so
    /// hard-coded res://assets_local paths miss it entirely. Also adds existing sibling
    /// roots (battle_1_1 / battle_all) for the editor layout.
    /// </summary>
    public void RegisterAssetRoot(string? root)
    {
        if (string.IsNullOrWhiteSpace(root)) return;
        var full = ToAbsolute(root!);
        if (!Directory.Exists(full))
        {
            GD.PushWarning($"[AUDIO] asset root missing: {full}");
            return;
        }
        var changed = AddRoot(full);
        var parent = Path.GetDirectoryName(full);
        if (parent != null)
        {
            foreach (var sibling in new[] { "battle_1_1", "battle_all", "startup_slice" })
            {
                var path = Path.Combine(parent, sibling);
                if (Directory.Exists(path)) changed |= AddRoot(path);
            }
        }
        if (changed)
            GD.Print($"[AUDIO] asset roots: {string.Join(" | ", _assetRoots)}");
    }

    private bool AddRoot(string root)
    {
        if (_assetRoots.Contains(root, StringComparer.OrdinalIgnoreCase)) return false;
        _assetRoots.Add(root);
        return true;
    }

    /// <summary>
    /// Finds the tune's catalogued stem directory (day: bgm_layers, night: bgm_layers_night)
    /// under any registered root, not just a root literally named battle_all. Release builds
    /// keep everything in startup_slice, so the old suffix check silently fell back
    /// to the full mainmusic mix (which has drums from 0:00).
    /// </summary>
    private string? FindLayerDirectory(string subdirectory, string mainFile, string? preferredRoot)
    {
        foreach (var root in LayerRoots(preferredRoot))
        {
            var dir = Path.Combine(root, "sounds", subdirectory);
            if (Directory.Exists(dir) && File.Exists(Path.Combine(dir, mainFile))) return dir;
        }
        return null;
    }

    private List<string> LayerRoots(string? preferredRoot)
    {
        var roots = new List<string>();
        AddCandidate(roots, preferredRoot);
        foreach (var root in RootList()) AddCandidate(roots, root);
        roots.Sort((a, b) => LayerRootRank(a).CompareTo(LayerRootRank(b)));
        return roots;
    }

    private static int LayerRootRank(string root)
    {
        if (root.EndsWith("battle_all", StringComparison.OrdinalIgnoreCase)) return 0;
        if (root.EndsWith("startup_slice", StringComparison.OrdinalIgnoreCase)) return 1;
        if (root.EndsWith("battle_1_1", StringComparison.OrdinalIgnoreCase)) return 2;
        return 3;
    }

    private static int BurstMarkIndex(string? track, double position)
    {
        // r118: the pool Watery Graves tune has its own measured 32-row / order-change mark
        // table (catalog data, seconds from the 44.1 kHz order-94 render, last entry = loop
        // length).  Playback positions past the loop are folded back exactly like mainmusic.
        var tune = MusicSchemeCatalog.FindByTrack(track);
        if (tune?.BurstMarksSeconds is { Length: > 0 } marks)
        {
            var seconds = double.IsFinite(position) && position > 0d ? position : 0d;
            var loopLength = marks[^1];
            if (loopLength > 0d && seconds >= loopLength) seconds %= loopLength;
            var low = 0;
            var high = marks.Length - 1;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                if (marks[mid] <= seconds) low = mid;
                else high = mid - 1;
            }
            return low;
        }
        // Scheme1 (day mainmusic) only; scheme2 uses MusicOrderMap.ResolveOrder for the tracker order.
        if (track != null && track.StartsWith("mainmusic", StringComparison.OrdinalIgnoreCase))
        {
            // Some Godot builds keep counting past the stream end instead of
            // reporting the looped position; map back onto the 50.05..189.775 loop.
            if (position > 189.775261d)
                position = 50.050635d + (position - 50.050635d) % 139.724626d;
            return DayMarkIndex(position);
        }
        return (int)Math.Floor(Math.Max(0d, position) / 2.084d);
    }

    private static int DayMarkIndex(double seconds)
    {
        if (seconds <= DayMarkSeconds[0]) return 0;
        var low = 0;
        var high = DayMarkSeconds.Length - 1;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (DayMarkSeconds[mid] <= seconds) low = mid;
            else high = mid - 1;
        }
        return low;
    }

    public string? ResolveMusicPath(string track, string? preferredRoot = null)
    {
        if (!string.IsNullOrWhiteSpace(preferredRoot))
        {
            var found = TryMusicUnder(ToAbsolute(preferredRoot!), track);
            if (found != null) return found;
        }
        var roots = RootList();
        if (track.StartsWith("mainmusic", StringComparison.OrdinalIgnoreCase))
            roots.Sort((a, b) => RootRank(a).CompareTo(RootRank(b)));
        foreach (var root in roots)
        {
            var found = TryMusicUnder(root, track);
            if (found != null) return found;
        }
        return null;
    }

    private static string? TryMusicUnder(string root, string track)
    {
        foreach (var sub in new[] { "bgm", "bgm_layers", "bgm_layers_night" })
        {
            var path = Path.Combine(root, "sounds", sub, track + ".ogg");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private static void AddCandidate(List<string> roots, string? root)
    {
        if (string.IsNullOrWhiteSpace(root)) return;
        var abs = ToAbsolute(root!);
        if (!roots.Contains(abs, StringComparer.OrdinalIgnoreCase)) roots.Add(abs);
    }

    private static int RootRank(string root)
    {
        if (root.EndsWith("battle_1_1", StringComparison.OrdinalIgnoreCase)) return 0;
        if (root.EndsWith("battle_all", StringComparison.OrdinalIgnoreCase)) return 1;
        if (root.EndsWith("startup_slice", StringComparison.OrdinalIgnoreCase)) return 2;
        return 3;
    }

    private List<string> RootList()
    {
        var roots = new List<string>();
        foreach (var root in _assetRoots) AddCandidate(roots, root);
        // A registered runtime root is authoritative (export builds keep all sounds in
        // startup_slice and do not ship res://assets_local defaults).
        if (roots.Count == 0)
            foreach (var root in Roots) AddCandidate(roots, root);
        return roots;
    }

    public string? ResolveSfxPath(string id)
    {
        var file = id.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? id : id + ".ogg";
        var roots = RootList();
        foreach (var root in roots)
        {
            foreach (var sub in new[] { "sounds", Path.Combine("sounds", "menu"), Path.Combine("sounds", "bgm") })
            {
                var path = Path.Combine(root, sub, file);
                if (File.Exists(path)) return path;
            }
        }
        return null;
    }

    private AudioStream? LoadMusicStream(string track, string? path)
    {
        var full = path;
        if (string.IsNullOrWhiteSpace(full))
            full = ResolveMusicPath(track);
        if (string.IsNullOrWhiteSpace(full)) return null;
        var stream = LoadStream(full);
        if (stream != null)
            GD.Print($"[AUDIO] music file track={track} path={full}");
        return stream;
    }

    private AudioStream? LoadSfxStream(string id)
    {
        var path = ResolveSfxPath(id);
        if (path == null)
        {
            if (_missingSfxWarned.Add(id))
                GD.PushWarning($"[AUDIO] missing sfx: {id} roots={string.Join(" | ", _assetRoots)}");
            return null;
        }
        return LoadStream(path);
    }

    private AudioStream? LoadStream(string path)
    {
        var key = path;
        if (_streams.TryGetValue(key, out var cached) && GodotObject.IsInstanceValid(cached)) return cached;
        try
        {
            var full = ToAbsolute(path);
            // R167: streams decoded by title preloading are shared process-wide.
            var stream = AssetCache.LoadAudioCached(full);
            if (stream == null) return null;
            _streams[key] = stream;
            return stream;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AUDIO] load failed {path}: {ex.Message}");
            return null;
        }
    }
}
