using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>One user action replayed from the beginning of the level on resume.</summary>
public sealed class LevelResumeAction
{
    public int AtTick { get; set; }
    public string Kind { get; set; } = string.Empty;
    public int A { get; set; }
    public int B { get; set; }
    public int C { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public List<string> Items { get; set; } = new();

    public LevelResumeAction Clone() => new()
    {
        AtTick = AtTick, Kind = Kind, A = A, B = B, C = C, X = X, Y = Y,
        Items = new List<string>(Items ?? new List<string>()),
    };
}

/// <summary>
/// The information kept in the profile's single mid-level resume slot. The original
/// 1.0.0.1051 saved the whole Board; this runtime is deterministic for a seed plus the
/// player's click stream, so the snapshot stores that click stream and the matching
/// summary fields (which also validate a replay before it is shown as resumed).
/// </summary>
public sealed class LevelMidlevelSnapshot
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public string LevelId { get; set; } = string.Empty;
    public uint Seed { get; set; }
    public int TargetTick { get; set; }
    public int TimelineTick { get; set; }
    public int BattleTick { get; set; }
    public string Phase { get; set; } = string.Empty;
    public int Sun { get; set; }
    public int PlantsPlaced { get; set; }
    public int WaveIndex { get; set; }
    public int SelectedCard { get; set; } = -1;
    public int SunCollectedCount { get; set; }
    // r66: per-battle coin counters re-derived by deterministic replay. WalletCoinsAtCapture is
    // informational only (the persisted wallet is never credited by replay). Older snapshots
    // without these fields default to zero and still validate when no coin events happened.
    public int CoinsCollected { get; set; }
    public int LevelCoinsCollected { get; set; }
    public int DiamondsCollected { get; set; }
    public int CoinDropMoneyCount { get; set; }
    public int CoinDropSunBurstCount { get; set; }
    public bool DroppedFirstCoin { get; set; }
    public int WalletCoinsAtCapture { get; set; }
    public List<LevelResumeAction> Actions { get; set; } = new();
    /// <summary>r48: sparse replayable pre-guard (0x514f70) release directives from paused
    /// audible Foley play. Older snapshots without these fields stay valid and empty.</summary>
    public List<FoleyReleaseEvent> FoleyReleases { get; set; } = new();
    /// <summary>r48: pause-ended voices not yet consumed by a same-type request at capture.</summary>
    public List<FoleyPendingRelease> FoleyPending { get; set; } = new();
    /// <summary>r49 / R48A-01: still tick-live, originally audible voices at capture
    /// (Sounded + remaining 100 Hz life + real Playing observation). Replay restores them
    /// as audible playback bodies so a later real pause sees the same candidates/releases
    /// as the uninterrupted run. Older snapshots without this field stay valid and empty.</summary>
    public List<FoleyLiveVoice> FoleyLiveVoices { get; set; } = new();
    /// <summary>r50 / R49A-01: UTC Unix ms when FoleyLiveVoices measured real player progress.
    /// 0 for legacy snapshots (r47/r48/r49); FinishFoleyReplay then uses the tick-implied
    /// migration estimate with no elapsed wall-time advance.</summary>
    public long FoleyCapturedUnixMsec { get; set; }
}

public sealed partial class LevelRuntime
{
    private static readonly JsonSerializerOptions ResumeJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    private readonly List<LevelResumeAction> _resumeActions = new();
    private bool _resumeRecording = true;
    private bool _replayingResume;
    private bool _deferResumeAudio;

    /// <summary>Audio requests stay silent from resume construction through the replay.</summary>
    private bool ResumeAudioSilent => _replayingResume || _deferResumeAudio;

    /// <summary>Number of recorded user actions (diagnostics/self-test).</summary>
    public int ResumeActionCount => _resumeActions.Count;

    /// <summary>True only while a saved game is fast-forwarding through the deterministic stream.</summary>
    public bool IsReplayingResume => _replayingResume;

    public static bool TryParseMidlevelSnapshot(string? payload, out LevelMidlevelSnapshot snapshot, out string error)
    {
        snapshot = null!;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(payload))
        {
            error = "empty resume payload";
            return false;
        }
        try
        {
            var parsed = JsonSerializer.Deserialize<LevelMidlevelSnapshot>(payload, ResumeJsonOptions);
            if (parsed == null)
            {
                error = "resume payload is null";
                return false;
            }
            parsed.Actions ??= new List<LevelResumeAction>();
            foreach (var action in parsed.Actions)
            {
                action.Kind ??= string.Empty;
                action.Items ??= new List<string>();
            }
            parsed.FoleyReleases ??= new List<FoleyReleaseEvent>();
            parsed.FoleyPending ??= new List<FoleyPendingRelease>();
            parsed.FoleyLiveVoices ??= new List<FoleyLiveVoice>();
            if (!ValidateSnapshot(parsed, out error))
                return false;
            snapshot = parsed;
            return true;
        }
        catch (Exception exception)
        {
            error = "resume payload parse failed: " + exception.Message;
            return false;
        }
    }

    public static string SerializeMidlevelSnapshot(LevelMidlevelSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, ResumeJsonOptions);

    private static bool ValidateSnapshot(LevelMidlevelSnapshot snapshot, out string error)
    {
        error = string.Empty;
        if (snapshot.Version != LevelMidlevelSnapshot.CurrentVersion)
        {
            error = $"unsupported resume version {snapshot.Version}";
            return false;
        }
        if (string.IsNullOrWhiteSpace(snapshot.LevelId))
        {
            error = "resume has no level id";
            return false;
        }
        if (snapshot.TargetTick < 0 || snapshot.TargetTick > 5_000_000)
        {
            error = $"resume target tick {snapshot.TargetTick} out of range";
            return false;
        }
        if (snapshot.Actions == null)
        {
            error = "resume has no actions";
            return false;
        }
        snapshot.FoleyReleases ??= new List<FoleyReleaseEvent>();
        snapshot.FoleyPending ??= new List<FoleyPendingRelease>();
        snapshot.FoleyLiveVoices ??= new List<FoleyLiveVoice>();
        var lastTick = -1;
        if (snapshot.FoleyCapturedUnixMsec < 0)
        {
            error = $"invalid foley capture timestamp {snapshot.FoleyCapturedUnixMsec}";
            return false;
        }
        foreach (var action in snapshot.Actions)
        {
            if (action.AtTick < 0 || action.AtTick > snapshot.TargetTick)
            {
                error = $"resume action '{action.Kind}' tick {action.AtTick} is outside 0..{snapshot.TargetTick}";
                return false;
            }
            if (action.AtTick < lastTick)
            {
                error = "resume actions are not in chronological order";
                return false;
            }
            lastTick = action.AtTick;
            switch (action.Kind)
            {
                case "select":
                case "cancel":
                case "plant":
                case "sun":
                case "coin":
                case "award":
                case "shovel":
                case "dig":
                case "chooser":
                case "skipintro":
                    break;
                case "hammer":
                    // r55: a whack_a_zombie hammer swing is a generic recorded input. X/Y are
                    // the raw pointer position passed to HammerAt; AtTick + list order are the
                    // execution time and order. Reject corrupt coordinates before replay.
                    if (!float.IsFinite(action.X) || !float.IsFinite(action.Y))
                    {
                        error = $"resume hammer action has a non-finite position ({action.X},{action.Y})";
                        return false;
                    }
                    break;
                default:
                    error = $"unknown resume action '{action.Kind}'";
                    return false;
            }
        }
        foreach (var release in snapshot.FoleyReleases)
        {
            if (release == null)
            {
                error = "resume has a null foley release record";
                return false;
            }
            if (release.FoleyType < 0 || release.TypeRequestIndex < 0 ||
                !FoleyPausePolicy.IsValidSlotMask(release.SlotMask))
            {
                error = $"invalid foley release record type={release.FoleyType} request={release.TypeRequestIndex} mask={release.SlotMask}";
                return false;
            }
        }
        foreach (var pending in snapshot.FoleyPending)
        {
            if (pending == null)
            {
                error = "resume has a null foley pending record";
                return false;
            }
            if (pending.FoleyType < 0 || !FoleyPausePolicy.IsValidSlotMask(pending.SlotMask))
            {
                error = $"invalid foley pending record type={pending.FoleyType} mask={pending.SlotMask}";
                return false;
            }
        }
        foreach (var live in snapshot.FoleyLiveVoices)
        {
            if (live == null)
            {
                error = "resume has a null foley live voice record";
                return false;
            }
            if (!FoleyPausePolicy.IsValidLiveVoice(live))
            {
                error = $"invalid foley live voice record type={live.FoleyType} slot={live.SlotIndex} remaining={live.RemainingUpdates} loop={live.Looping} pos={live.PlaybackPositionSeconds} len={live.StreamLengthSeconds} pitch={live.PitchScale}";
                return false;
            }
        }
        return true;
    }

    /// <summary>Captures the current battle state (only mid-level, SCENE_PLAYING equivalent).</summary>
    public bool TryCaptureMidlevelSnapshot(out LevelMidlevelSnapshot snapshot, out string error)
    {
        snapshot = null!;
        error = string.Empty;
        if (Phase != LevelPhase.Battle)
        {
            error = $"cannot save mid-level resume in phase {Phase}";
            return false;
        }
        var captured = new LevelMidlevelSnapshot
        {
            Version = LevelMidlevelSnapshot.CurrentVersion,
            LevelId = Plan.Id,
            Seed = _seed,
            TargetTick = Tick,
            TimelineTick = TimelineTick,
            BattleTick = BattleTick,
            Phase = Phase.ToString(),
            Sun = _battleSun,
            PlantsPlaced = _plantsPlaced,
            WaveIndex = _waveIndex,
            SelectedCard = _selectedCard,
            SunCollectedCount = SunCollectedCount,
            CoinsCollected = _coinsCollected,
            LevelCoinsCollected = _levelCoinsCollected,
            DiamondsCollected = _diamondsCollected,
            CoinDropMoneyCount = _coinDropMoneyCount,
            CoinDropSunBurstCount = _coinDropSunBurstCount,
            DroppedFirstCoin = _droppedFirstCoin,
            WalletCoinsAtCapture = _walletCoins,
            Actions = _resumeActions.Select(action => action.Clone()).ToList(),
            FoleyReleases = Audio.ExportFoleyReleases(),
            FoleyPending = Audio.ExportFoleyPendingReleases(),
        };
        // r50: stamp the capture moment immediately before measuring real player progress.
        captured.FoleyCapturedUnixMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        captured.FoleyLiveVoices = Audio.ExportFoleyLiveVoices();
        snapshot = captured;
        return true;
    }

    /// <summary>
    /// Restores a mid-level snapshot on a freshly constructed runtime by replaying the
    /// same tick stream and recorded user actions. No audio cues or recording happen
    /// while replaying; the result is verified against the saved summary fields.
    /// </summary>
    public bool ReplayMidlevelSnapshot(LevelMidlevelSnapshot snapshot, out string error)
    {
        error = string.Empty;
        if (_replayingResume)
        {
            error = "already replaying a resume";
            return false;
        }
        if (!ValidateSnapshot(snapshot, out error))
            return false;
        if (!string.Equals(snapshot.LevelId, Plan.Id, StringComparison.Ordinal))
        {
            error = $"resume level mismatch: payload={snapshot.LevelId} requested={Plan.Id}";
            return false;
        }
        if (snapshot.Seed != _seed)
        {
            error = $"resume seed mismatch: payload={snapshot.Seed} runtime={_seed}";
            return false;
        }
        if (Tick != 0 || _battleMusicStarted || _previewRemoved)
        {
            error = "resume replay requires a freshly constructed runtime";
            return false;
        }
        if (snapshot.Actions.Count > 0 && snapshot.Actions[0].AtTick < 0)
        {
            error = "resume action tick out of range";
            return false;
        }

        var buckets = new Dictionary<int, Queue<LevelResumeAction>>();
        foreach (var action in snapshot.Actions)
        {
            if (!buckets.TryGetValue(action.AtTick, out var queue))
            {
                queue = new Queue<LevelResumeAction>();
                buckets[action.AtTick] = queue;
            }
            queue.Enqueue(action);
        }

        var recordedSoFar = _resumeActions.ToList();
        _resumeActions.Clear();
        _resumeRecording = false;
        _replayingResume = true;
        // r48: the silent replay bank consumes the normal run's pause-boundary release
        // journal before it re-executes actions, so pre-guard releases/guard/RNG agree.
        Audio.PrepareFoleyReplay(snapshot.FoleyReleases);
        var foleyReplayCompleted = false;
        // r45: keep the replay muted, but let Foley requests still execute their shared-RNG
        // pitch/guard/slot/variant plan (muted voice bank) so the resumed stream stays identical.
        Audio.SetOutputSilent(true);
        string? failure = null;
        try
        {
            if (!ApplyResumeActions(buckets, Tick, out failure))
            {
                error = failure ?? "resume action failed before the first tick";
                return false;
            }
            var guard = 0;
            var maxSteps = snapshot.TargetTick + 8;
            while (Tick < snapshot.TargetTick)
            {
                Step();
                if (!ApplyResumeActions(buckets, Tick, out failure))
                {
                    error = $"resume action failed at tick {Tick}: {failure}";
                    return false;
                }
                if (++guard > maxSteps)
                {
                    error = $"resume replay did not reach tick {snapshot.TargetTick} (now {Tick})";
                    return false;
                }
            }
            if (buckets.Count > 0)
            {
                var leftover = buckets.Keys.OrderBy(key => key).First();
                error = $"resume replay ended at tick {Tick} with actions still pending at tick {leftover}";
                return false;
            }
            if (!string.Equals(Phase.ToString(), snapshot.Phase, StringComparison.Ordinal) ||
                TimelineTick != snapshot.TimelineTick || BattleTick != snapshot.BattleTick ||
                _battleSun != snapshot.Sun || _plantsPlaced != snapshot.PlantsPlaced ||
                _waveIndex != snapshot.WaveIndex || _selectedCard != snapshot.SelectedCard ||
                SunCollectedCount != snapshot.SunCollectedCount ||
                _coinsCollected != snapshot.CoinsCollected ||
                _levelCoinsCollected != snapshot.LevelCoinsCollected ||
                _diamondsCollected != snapshot.DiamondsCollected ||
                _coinDropMoneyCount != snapshot.CoinDropMoneyCount ||
                _coinDropSunBurstCount != snapshot.CoinDropSunBurstCount ||
                _droppedFirstCoin != snapshot.DroppedFirstCoin)
            {
                error = "resume replay state mismatch: " +
                        $"phase={Phase}/{snapshot.Phase} timeline={TimelineTick}/{snapshot.TimelineTick} " +
                        $"battle={BattleTick}/{snapshot.BattleTick} sun={_battleSun}/{snapshot.Sun} " +
                        $"plants={_plantsPlaced}/{snapshot.PlantsPlaced} wave={_waveIndex}/{snapshot.WaveIndex} " +
                        $"selected={_selectedCard}/{snapshot.SelectedCard} suns={SunCollectedCount}/{snapshot.SunCollectedCount} " +
                        $"coins={_coinsCollected}/{snapshot.CoinsCollected} levelCoins={_levelCoinsCollected}/{snapshot.LevelCoinsCollected} " +
                        $"diamonds={_diamondsCollected}/{snapshot.DiamondsCollected} drops={_coinDropMoneyCount}/{snapshot.CoinDropMoneyCount} " +
                        $"sunBursts={_coinDropSunBurstCount}/{snapshot.CoinDropSunBurstCount} firstCoin={_droppedFirstCoin}/{snapshot.DroppedFirstCoin}";
                return false;
            }
            // r51 / R50A-01: pass the saved pause-boundary semantics and capture timestamp through.
            // AudioDirector.FinishFoleyReplay keeps the recorded PauseCandidateAtCapture when the
            // snapshot was captured while paused (a reload, a return to the menu or a new process all
            // start observing the resume-prompt pause after the capture UTC), restores real playback
            // from the measured progress when the saved tail remains, and queues PendingRelease for a
            // saved candidate whose voice already ended during the capture-to-restore gap. The
            // resume-prompt pause that LevelScene.TryRestorePendingResume sets after this call is the
            // logical continuation of that captured pause; its unpause and the next same-type request
            // then follow the normal release / RNG / journal path.
            Audio.CompleteFoleyReplay(snapshot.FoleyPending, snapshot.FoleyLiveVoices, snapshot.FoleyCapturedUnixMsec);
            foleyReplayCompleted = true;
        }
        catch (Exception exception)
        {
            error = "resume replay threw: " + exception;
            return false;
        }
        finally
        {
            if (!foleyReplayCompleted)
                Audio.CompleteFoleyReplay(Array.Empty<FoleyPendingRelease>());
            _replayingResume = false;
            _resumeRecording = true;
            if (error.Length == 0)
            {
                _resumeActions.Clear();
                foreach (var action in snapshot.Actions)
                    _resumeActions.Add(action.Clone());
            }
            else
            {
                _resumeActions.Clear();
                _resumeActions.AddRange(recordedSoFar);
            }
        }
        _deferResumeAudio = false;
        Audio.SetOutputSilent(false);
        if (_battleMusicStarted)
        {
            var music = Definition.Music;
            Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
        }
        GD.Print($"LEVEL resume replay ok tick={Tick} timeline={TimelineTick} battle={BattleTick} " +
                 $"sun={_battleSun} plants={_plantsPlaced} wave={_waveIndex} selected={_selectedCard} " +
                 $"actions={snapshot.Actions.Count} phase={Phase}");
        return true;
    }

    private bool ApplyResumeActions(Dictionary<int, Queue<LevelResumeAction>> buckets, int tick, out string error)
    {
        error = string.Empty;
        if (!buckets.TryGetValue(tick, out var queue))
            return true;
        while (queue.Count > 0)
        {
            var action = queue.Dequeue();
            bool ok;
            switch (action.Kind)
            {
                case "select":
                    ok = SelectBattleCard(action.A) && _selectedCard == action.A;
                    break;
                case "cancel":
                    ok = _selectedCard >= 0 || _shovelSelected;
                    if (ok) CancelBattleSelection();
                    ok = ok && _selectedCard < 0 && !_shovelSelected;
                    break;
                case "plant":
                    ok = TryPlant(action.A, action.B, action.C);
                    break;
                case "shovel":
                    ok = _shovelSelected || SelectShovel();
                    break;
                case "dig":
                    ok = _shovelSelected && TryUseShovelAt(new Vector2(action.X, action.Y));
                    break;
                case "sun":
                    ok = CollectSunAt(new Vector2(action.X, action.Y));
                    break;
                case "coin":
                    ok = CollectCoinAt(new Vector2(action.X, action.Y));
                    break;
                case "award":
                    ok = CollectLevelAward();
                    break;
                case "chooser":
                    ok = Phase == LevelPhase.Chooser && action.Items.Count > 0;
                    if (ok) ConfirmChooser(action.Items);
                    ok = ok && Phase != LevelPhase.Chooser;
                    break;
                case "skipintro":
                    ok = Phase == LevelPhase.Intro;
                    if (ok) SkipIntro();
                    break;
                case "hammer":
                {
                    // r55: MouseDownWhackAZombie is an input like any other: re-run the exact
                    // same HammerAt path (hit test, helmet/kill, DieWithLoot, DropLootPiece RNG,
                    // loot suns, cues/events, cursor clear) at this tick in recorded order.
                    // HammerAt returns false for a miss as well as for a refused click, so
                    // require the accepted-swing counter to advance: misses are valid replays
                    // (they consumed the swing clock/cue), refused clicks are not.
                    var swingsBefore = _whackSwingCount;
                    HammerAt(new Vector2(action.X, action.Y));
                    ok = _whackSwingCount == swingsBefore + 1;
                    break;
                }
                default:
                    ok = false;
                    break;
            }
            if (!ok)
            {
                error = $"'{action.Kind}' rejected at tick {tick} " +
                        $"(a={action.A},b={action.B},c={action.C},x={action.X:F3},y={action.Y:F3})";
                return false;
            }
        }
        buckets.Remove(tick);
        return true;
    }

    private void LogResumeAction(string kind, int a = 0, int b = 0, int c = 0, float x = 0f, float y = 0f,
        IEnumerable<string>? items = null)
    {
        if (!_resumeRecording || _replayingResume)
            return;
        _resumeActions.Add(new LevelResumeAction
        {
            AtTick = Tick,
            Kind = kind,
            A = a,
            B = b,
            C = c,
            X = x,
            Y = y,
            Items = items == null ? new List<string>() : new List<string>(items),
        });
    }
}
