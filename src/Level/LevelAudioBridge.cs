using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Level;

/// <summary>
/// 新 LevelScene 对全局 AudioDirector 的薄桥。音频所有权在 autoload（跨场景），
/// 场景内不再 new AudioStreamPlayer。AudioDirector 尚未落地时记录请求并告警，
/// 落地后无需改 LevelScene 调用点（只替换桥内部为强类型）。
/// </summary>
public sealed class LevelAudioBridge
{
    // Original Music.cpp MUSIC_TUNE_ZEN_GARDEN (8) -> mainmusic.mo3 order 0xDD (221).
    public const string AwardMusicTrack = "zen_garden";

    private Node? _director;
    private bool _warnedMissing;
    // r46: banks created through this bridge; freed when the owning scene leaves the tree.
    private readonly List<AudioDirector.FoleyBank> _ownedBanks = new();
    private readonly Node? _sceneOwner;

    // The level's intro.music may ask for a preview fade before READY SET PLANT.
    // When readySetPlant.enabled=true, hold that stop and flush it on the level's
    // configured ready cue (or the battle theme). No timer, no SFX-pool change.
    private bool _previewHeld;
    private bool _previewStopPending;
    private float _previewStopFade = 0.2f;
    private ulong _previewStartMsec;
    // Set from level data by PlayPreviewMusic: hold only when readySetPlant is enabled,
    // and release on the exact cue named in that data block (not a hardcoded file name).
    private bool _holdPreviewStopUntilReady;
    private string _readyCue = string.Empty;
    // r80: the director MusicState created by this bridge's preview PlayMusic call. On scene
    // exit only that exact state is stopped; a tune another scene already started (another
    // MusicState instance) is left untouched.
    private MusicState? _previewOwnedState;
    // r44: shared board random stream + 100 Hz update count for Foley cues. Bound by
    // LevelRuntime (its _rng and Tick); a bridge without a board (pure menu/legacy use)
    // leaves these null and falls back to AudioDirector.PlayCue(string).
    private Mt19937? _boardRng;
    private Func<int>? _boardUpdateCount;
    // r45: each runtime owns its own Foley voice bank (8 slots per original FoleyType).
    private AudioDirector.FoleyBank? _foleyBank;
    // r45: true while the runtime is a silent resume replay (deferStartupAudio or
    // _replayingResume). Foley cues still execute their RNG/pool plan but are muted and not
    // recorded in CueLog; non-Foley samples/music are simply skipped as before.
    private bool _silentOutput;

    public LevelAudioBridge(Node sceneOwner)
    {
        _sceneOwner = sceneOwner;
        _director = sceneOwner.GetNodeOrNull<Node>("/root/AudioDirector");
        if (_director == null)
            GD.PushWarning("LEVEL audio: /root/AudioDirector not found; music/sfx calls are recorded but silent");
        // r46: LevelScene is replaced on restart/exit; release this bridge's per-board Foley
        // players then instead of leaving a dead bank attached to the autoload forever.
        sceneOwner.TreeExiting += OnSceneOwnerTreeExiting;
    }

    private void OnSceneOwnerTreeExiting()
    {
        // r80: the Ready cue can no longer arrive once this scene leaves the tree. Deliver a
        // held preview stop straight to the director (the in-level Ready hold is unchanged).
        AbortHeldPreviewForExit(0.3f);
        ReleaseFoleyBank();
    }

    /// <summary>r46: free every Foley bank created by this bridge (idempotent).</summary>
    public void ReleaseFoleyBank()
    {
        if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio))
        {
            foreach (var bank in _ownedBanks)
                audio.ReleaseFoleyBank(bank);
        }
        _ownedBanks.Clear();
        _foleyBank = null;
        if (_sceneOwner is not null && GodotObject.IsInstanceValid(_sceneOwner))
            _sceneOwner.TreeExiting -= OnSceneOwnerTreeExiting;
    }

    public bool Available => _director != null;
    /// <summary>r45: this runtime's isolated Foley voice bank (null before BindBoardRandom).</summary>
    public AudioDirector.FoleyBank? FoleyBank => _foleyBank;

    /// <summary>
    /// v1.1.0 S19: PvzpFoley::GamePause (TodFoley.cpp 315-356) wrapper. Board::InitSurvivalStage
    /// 1280 pauses mute-on-pause foley for the repick cutscene and Board::StartLevel 1694
    /// resumes it at the stage battle start. Silent resume replay never touches live audio.
    /// </summary>
    public void GamePause(bool enteringPause)
    {
        if (_silentOutput) return;
        if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio))
            audio.GamePauseFoley(enteringPause);
    }

    /// <summary>r48: midlevel snapshot capture of the 0x514f70 release directives recorded
    /// by this runtime's normal audible Foley play (empty for old snapshots/no pauses).</summary>
    public List<FoleyReleaseEvent> ExportFoleyReleases() =>
        _foleyBank?.ExportReleaseJournal() ?? new List<FoleyReleaseEvent>();

    public List<FoleyPendingRelease> ExportFoleyPendingReleases() =>
        _foleyBank != null && _director is AudioDirector pendingAudio && GodotObject.IsInstanceValid(pendingAudio)
            ? pendingAudio.ExportFoleyPendingReleases(_foleyBank) : new List<FoleyPendingRelease>();

    /// <summary>r49/r50: still tick-live originally audible voices at the saved tick
    /// (Sounded + remaining 100 Hz life + real Playing observation + measured r50 progress).</summary>
    public List<FoleyLiveVoice> ExportFoleyLiveVoices() =>
        _foleyBank != null && _director is AudioDirector liveAudio && GodotObject.IsInstanceValid(liveAudio)
            ? liveAudio.ExportFoleyLiveVoices(_foleyBank, _boardUpdateCount?.Invoke() ?? 0) : new List<FoleyLiveVoice>();

    /// <summary>r48: before ReplayMidlevelSnapshot replays actions, feed the fresh bank the
    /// normal run's recorded release journal so silent guards free the same slots.</summary>
    public void PrepareFoleyReplay(IEnumerable<FoleyReleaseEvent>? releases)
    {
        if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio) && _foleyBank != null)
            audio.ConfigureFoleyReplay(_foleyBank, releases);
    }

    /// <summary>r48/r49/r50: after the replay reached the saved tick, restore surviving live
    /// audible voices (r50: measured progress advanced by elapsed wall time; legacy: tick-implied)
    /// plus pending pause-ended releases and turn the bank back into a live journal-recording bank.</summary>
    public void CompleteFoleyReplay(IEnumerable<FoleyPendingRelease>? pending, IEnumerable<FoleyLiveVoice>? liveVoices = null, long capturedUnixMsec = 0)
    {
        if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio) && _foleyBank != null)
            audio.FinishFoleyReplay(_foleyBank, pending, liveVoices, _boardUpdateCount?.Invoke() ?? 0, capturedUnixMsec);
    }

    public List<string> CueLog { get; } = new();
    public string LastMusicTrack { get; private set; } = string.Empty;
    public double LastMusicStartAt { get; private set; }
    public double LastMusicLoopOffset { get; private set; }
    public int MusicPlayCount { get; private set; }
    public int StopMusicCount { get; private set; }
    public int AwardMusicPlayCount { get; private set; }
    public int PersistentSfxCount { get; private set; }
    public int BurstTicks { get; private set; }
    public string LastBurstState { get; private set; } = string.Empty;
    public bool PreviewMusicHeld => _previewHeld;
    public bool PreviewStopPending => _previewStopPending;
    /// <summary>r92: in-level Almanac pauses the board but keeps the current tune playing.
    /// Forwarded to AudioDirector.KeepMusicPlayingInTreePause (no-op without a director).</summary>
    public bool MusicKeepsPlayingInTreePause
    {
        get => _director is AudioDirector audio && GodotObject.IsInstanceValid(audio) &&
               audio.MusicKeepsPlayingInTreePause;
        set
        {
            if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio))
                audio.KeepMusicPlayingInTreePause(value);
        }
    }
    public int DeferredPreviewStops { get; private set; }
    /// <summary>r141 review6 N-02: Source Board::Pause 4687-4691 skips GamePause/GameMusicPause
    /// for an Intro pause. Forwarded to AudioDirector.SetTreePauseAudioBypass.</summary>
    public bool TreePauseAudioBypass
    {
        get => _director is AudioDirector audio && GodotObject.IsInstanceValid(audio) && audio.TreePauseAudioBypass;
        set
        {
            if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio))
                audio.SetTreePauseAudioBypass(value);
        }
    }

    /// <summary>预览音乐：从曲首（startAt=0），循环点由数据提供。</summary>
    public void PlayPreviewMusic(string track, double loopOffsetSeconds, float volumeDb, float fadeSeconds,
        double startAtSeconds = 0, bool holdStopUntilReady = false, string readyCue = "")
    {
        track = NormalizeTrack(track);
        _previewHeld = true;
        _previewStopPending = false;
        _previewOwnedState = null;
        _holdPreviewStopUntilReady = holdStopUntilReady;
        _readyCue = holdStopUntilReady ? NormalizeTrack(readyCue) : string.Empty;
        _previewStartMsec = Time.GetTicksMsec();
        LastMusicTrack = track;
        LastMusicStartAt = startAtSeconds;
        LastMusicLoopOffset = loopOffsetSeconds;
        MusicPlayCount++;
        if (_director == null)
        {
            WarnMissing("PlayMusic(preview)");
            return;
        }
        // Capture the MusicState this PlayMusic call created (null when the director rejected
        // the request, e.g. missing stream, so an old preview can never claim another tune).
        var audio = _director as AudioDirector;
        var stateBefore = audio?.CurrentMusic;
        // v1.0.14: preview fadeInTicks stays an explicit fade-in; ordinary BGM starts do not fade in.
        _director.Call("PlayMusicWithFadeIn", track, loopOffsetSeconds, volumeDb, fadeSeconds, fadeSeconds, startAtSeconds);
        if (audio != null && !ReferenceEquals(stateBefore, audio.CurrentMusic))
            _previewOwnedState = audio.CurrentMusic;
    }

    /// <summary>战斗音乐：同一 AudioDirector，同曲不重启，换曲交叉淡化。</summary>
    public void PlayLevelMusic(string track, double loopOffsetSeconds, float volumeDb, float fadeSeconds)
    {
        FlushPreviewStop("battle music");
        // Battle music owns the Music bus from here on (the director crossfades
        // any preview tail). Drop the preview state even when the data never
        // requested an early fade, or a later win/lose StopMusic would be held.
        _previewHeld = false;
        _previewStopPending = false;
        _previewOwnedState = null;
        track = NormalizeTrack(track);
        LastMusicTrack = track;
        LastMusicLoopOffset = loopOffsetSeconds;
        MusicPlayCount++;
        if (_director == null)
        {
            WarnMissing("PlayMusic(level)");
            return;
        }
        _director.Call("PlayMusic", track, loopOffsetSeconds, volumeDb, fadeSeconds, 0.0);
    }

    /// <summary>
    /// AwardScreen ctor (source-r18; GOTY 0x405780): a normal plant award calls
    /// MakeSureMusicIsPlaying(MUSIC_TUNE_ZEN_GARDEN). The original tune is mainmusic.mo3
    /// from order 0xDD at full volume, restarted from the loop point (not a win jingle).
    /// The rendered OGG is loop-only, so LoopOffset is 0 and AudioDirector loops it.
    /// </summary>
    public void PlayAwardMusic(string track, float volumeDb = 0f, float fadeSeconds = 0f)
    {
        _previewHeld = false;
        _previewStopPending = false;
        _previewOwnedState = null;
        track = NormalizeTrack(track);
        LastMusicTrack = track;
        LastMusicStartAt = 0.0;
        LastMusicLoopOffset = 0.0;
        MusicPlayCount++;
        AwardMusicPlayCount++;
        if (_director == null)
        {
            WarnMissing("PlayMusic(award)");
            return;
        }
        _director.Call("PlayMusicWithFadeIn", track, 0.0, volumeDb, fadeSeconds, fadeSeconds, 0.0);
        GD.Print($"[AUDIO] award music start track={track} vol={volumeDb:F1}dB fade={fadeSeconds:F2}s loopOffset=0");
    }

    /// <summary>r142 SeedChooserScreen_Store -> StoreScreen ctor: MakeSureMusicIsPlaying(
    /// MUSIC_TUNE_TITLE_CRAZY_DAVE_MAIN_THEME) = tune7 order 0x98, rendered crazy_dave loop.
    /// StoreScreenOverlay only performs this for its Award IntroDialogue path, so the chooser
    /// entry asks the shared audio bridge for the same tune; closing restores chooseyourseeds.</summary>
    public const string StoreMusicTrack = "crazy_dave";
    public void PlayStoreMusic(float volumeDb = 0f, float fadeSeconds = 0.15f)
    {
        var current = (_director as AudioDirector)?.CurrentMusic?.Track ?? string.Empty;
        if (string.Equals(current, StoreMusicTrack, StringComparison.OrdinalIgnoreCase))
        {
            // Another entry (e.g. a future StoreScreenOverlay change) may already have started
            // the same tune directly on the director; only mirror the bookkeeping, never restart.
            LastMusicTrack = StoreMusicTrack;
            _previewHeld = false;
            _previewStopPending = false;
            _previewOwnedState = null;
            return;
        }
        _previewHeld = false;
        _previewStopPending = false;
        _previewOwnedState = null;
        LastMusicTrack = StoreMusicTrack;
        LastMusicStartAt = 0.0;
        LastMusicLoopOffset = 0.0;
        MusicPlayCount++;
        if (_director == null)
        {
            WarnMissing("PlayMusic(store)");
            return;
        }
        _director.Call("PlayMusicWithFadeIn", StoreMusicTrack, 0.0, volumeDb, fadeSeconds, fadeSeconds, 0.0);
        GD.Print($"[AUDIO] store music start track={StoreMusicTrack} previous='{current}' " +
                 $"vol={volumeDb:F1}dB fade={fadeSeconds:F2}s loopOffset=0");
    }

    /// <summary>v1.0.14: force current music fade even while preview holds its configured
    /// stop until Ready. Used by final-boss Dave anim_grab (CutScene.cpp 1610 FadeOut(50)).</summary>
    public void StopMusicNow(float fadeSeconds)
    {
        StopMusicCount++;
        _previewHeld = false;
        _previewStopPending = false;
        _previewOwnedState = null;
        if (_director == null)
        {
            WarnMissing("StopMusicNow");
            return;
        }
        _director.Call("StopMusic", fadeSeconds);
    }

    public void StopMusic(float fadeSeconds)
    {
        StopMusicCount++;
        if (_director == null)
        {
            WarnMissing("StopMusic");
            return;
        }
        if (_previewHeld && _holdPreviewStopUntilReady)
        {
            // Keep the preview tune alive; the level's ready cue or the battle
            // theme will release this request on the original timeline.
            var fade = Math.Max(0f, fadeSeconds);
            if (!_previewStopPending)
            {
                DeferredPreviewStops++;
                GD.Print($"[AUDIO] preview stop held track={LastMusicTrack} " +
                         $"fade={fade:F2}s t={PreviewElapsedSeconds:F2}s " +
                         "until Ready/battle");
            }
            _previewStopPending = true;
            _previewStopFade = fade;
            return;
        }
        if (_previewHeld)
        {
            // No READY cue exists in this level's data: the intro.music fade is the real stop request.
            _previewHeld = false;
            _previewStopPending = false;
            _previewOwnedState = null;
            GD.Print($"[AUDIO] preview stop immediate track={LastMusicTrack} " +
                     $"fade={Math.Max(0f, fadeSeconds):F2}s at {PreviewElapsedSeconds:F2}s (no READY cue)");
        }
        _director.Call("StopMusic", fadeSeconds);
    }

    /// <summary>
    /// r80: deliver a still-held preview stop when the owning scene leaves the tree (main menu,
    /// title, next level/restart, window close). StopMusic's Ready-hold is intentionally kept
    /// for in-level use; this exit-only path never waits for a cue that can no longer fire.
    /// Clears every held flag and only stops the exact director MusicState this bridge's preview
    /// created, so an old scene's exit can never stop a tune the new scene already started.
    /// </summary>
    public void AbortHeldPreviewForExit(float fadeSeconds)
    {
        if (!_previewHeld)
            return;
        var wasPending = _previewStopPending;
        var fade = wasPending ? _previewStopFade : Math.Max(0f, fadeSeconds);
        var ownedState = _previewOwnedState;
        _previewHeld = false;
        _previewStopPending = false;
        _holdPreviewStopUntilReady = false;
        _readyCue = string.Empty;
        _previewOwnedState = null;
        _previewStopFade = 0f;
        if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio) &&
            ownedState != null && ReferenceEquals(audio.CurrentMusic, ownedState))
        {
            GD.Print($"[AUDIO] preview abort on exit track={LastMusicTrack} fade={fade:F2}s " +
                     $"pending={wasPending} t={PreviewElapsedSeconds:F2}s");
            audio.StopMusic(fade);
            return;
        }
        GD.Print($"[AUDIO] preview abort on exit skipped (director no longer owns preview " +
                 $"track={LastMusicTrack})");
    }

    /// <summary>hugewave/siren 等 cutscene 音效：autoload 持久槽，跨阶段不截断。</summary>
    public void PlayCue(string cue) => PlayCue(cue, 0f);

    /// <summary>r132: PlayFoleyPitch-style explicit semitone pitch (LittleTrouble groans).
    /// The caller has already consumed the original shared-RNG pitch draw; this only forwards
    /// the pitch to the audio voice/lifetime. Ordinary callers pass 0 = unchanged.</summary>
    public void PlayCue(string cue, float pitchSemitones)
    {
        // r45: during silent resume replay every cue request still reaches the AudioDirector.
        // Foley rows run the original pitch/guard/slot/Rand(candidate count) plan on the
        // shared board RNG against this runtime's own voice bank, but muted; non-Foley cues
        // are dropped without sound, CueLog entry or private RNG draw. CueLog keeps the
        // historical behaviour of containing no entries recorded during a silent replay.
        if (!_silentOutput)
        {
            CueLog.Add(cue);
            if (IsReadyCue(cue)) FlushPreviewStop("ready cue");
        }
        if (_director == null)
        {
            if (!_silentOutput) WarnMissing("PlayCue " + cue);
            return;
        }
        if (_boardRng is not null && _director is AudioDirector audio)
        {
            audio.PlayCueWithBoardRandom(cue, _boardRng, _boardUpdateCount?.Invoke() ?? 0,
                audible: !_silentOutput, bank: _foleyBank, explicitPitchSemitones: pitchSemitones);
            return;
        }
        if (!_silentOutput)
            _director.Call("PlayCue", cue);
    }

    /// <summary>
    /// r44/r45: bind Foley randomization to the same shared board generator and monotonic
    /// 100 Hz update counter the level uses for spawn/groan/ammo draws (original global Sexy
    /// RNG + App::mUpdateCount), and allocate this runtime's isolated per-type Foley bank.
    /// Must be called before the first cue; LevelRuntime does this in its constructor.
    /// </summary>
    public void BindBoardRandom(Mt19937 rng, Func<int> updateCount)
    {
        _boardRng = rng ?? throw new ArgumentNullException(nameof(rng));
        _boardUpdateCount = updateCount ?? throw new ArgumentNullException(nameof(updateCount));
        _foleyBank = (_director as AudioDirector)?.NewFoleyBank();
        if (_foleyBank != null) _ownedBanks.Add(_foleyBank);
    }

    /// <summary>
    /// r45/r46: resume replay silent-output switch. LevelRuntime sets true for the deferred
    /// startup/replay window and false once the resumed runtime is live again. Muted Foley
    /// requests still occupy their tick-scheduled bank slots (no Godot stream is started),
    /// so guard/slot state continues seamlessly without depending on wall-clock playback.
    /// </summary>
    public void SetOutputSilent(bool silent) => _silentOutput = silent;

    /// <summary>
    /// r46: tick-scheduled StopFoley for this runtime's bank (FOLEY_DIGGER at SodEndTick).
    /// Called in both audible play and silent replay so the slot schedule ends identically.
    /// </summary>
    public void StopFoleyCue(string cue)
    {
        if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio))
            audio.StopFoleyCue(cue, _foleyBank, _boardUpdateCount?.Invoke() ?? 0);
    }

    /// <summary>
    /// v1.1.3 V113-cleanup: stop every transient gameplay sound of the finished round/old board
    /// (board foley loops such as FOLEY_DANCER, DefaultBank foley, SFX one-shots, persistent
    /// sample slots) through the autoload AudioDirector. Music states and UI clicks untouched.
    /// Silent resume replay has no live audio to stop.
    /// </summary>
    public int ClearTransientGameplayAudio(string reason)
    {
        if (_silentOutput) return 0;
        if (_director is AudioDirector audio && GodotObject.IsInstanceValid(audio))
            return audio.StopTransientGameplayAudio(_foleyBank, reason);
        return 0;
    }

    public void PlaySfxPersistent(string id, float volumeDb)
    {
        if (_silentOutput) return; // non-Foley persistent sample: never audible during replay
        CueLog.Add("persistent:" + id);
        PersistentSfxCount++;
        if (_director == null)
        {
            WarnMissing("PlaySfxPersistent " + id);
            return;
        }
        _director.Call("PlaySfxPersistentById", id, volumeDb);
    }

    public void PlaySfx(string id, float volumeDb = 0f, float pitch = 1f)
    {
        // r45: PlaySfx is reserved for original PlaySample/UI rows (non-Foley, private RNG).
        // Foley-origin files (tap2@drop, throw@spawn_sun, cherrybomb, bowlingimpact, ...)
        // are requested through PlayCue so they share the board RNG. During silent replay
        // these non-Foley samples are dropped completely (no sound, CueLog or board draw).
        if (_silentOutput) return;
        CueLog.Add("sfx:" + id);
        // LevelRuntime plays readySetPlant.cue on the first ReadySetPlant tick;
        // that is the original "Ready" moment the preview tune must end on.
        if (IsReadyCue(id)) FlushPreviewStop("ready cue");
        if (_director == null)
        {
            WarnMissing("PlaySfx " + id);
            return;
        }
        _director.Call("PlaySfxById", id, volumeDb, pitch);
    }

    public void TickMusicBurst(int zombiesOnScreen, int ticks, bool paused, bool hugeWave)
    {
        BurstTicks++;
        LastBurstState = $"z={zombiesOnScreen},t={ticks},paused={paused},huge={hugeWave}";
        _director?.Call("TickMusicBurst", zombiesOnScreen, ticks, paused, hugeWave);
    }

    private void WarnMissing(string call)
    {
        if (_warnedMissing)
            return;
        _warnedMissing = true;
        GD.PushWarning($"LEVEL audio: AudioDirector missing; '{call}' recorded but silent (audio-bgm contract pending)");
    }

    private double PreviewElapsedSeconds =>
        (Time.GetTicksMsec() - _previewStartMsec) / 1000d;

    /// <summary>Stops a held preview request now (ready cue / battle music).</summary>
    private void FlushPreviewStop(string reason)
    {
        if (!_previewHeld) return;
        _previewOwnedState = null;
        if (!_previewStopPending)
        {
            // Ready/battle ends the preview window even when the data never asked
            // for a fade; a later stop must not be held beyond this point.
            _previewHeld = false;
            return;
        }
        _previewHeld = false;
        _previewStopPending = false;
        var fade = _previewStopFade;
        GD.Print($"[AUDIO] preview stopped at {reason} track={LastMusicTrack} " +
                 $"fade={fade:F2}s t={PreviewElapsedSeconds:F2}s");
        _director?.Call("StopMusic", fade);
    }

    private bool IsReadyCue(string id) =>
        !string.IsNullOrWhiteSpace(_readyCue) &&
        NormalizeTrack(id).Equals(_readyCue, StringComparison.OrdinalIgnoreCase);

    /// <summary>AudioDirector 用 track id（chooseyourseeds / mainmusic），兼容旧 JSON 的 bgm/x.ogg。</summary>
    private static string NormalizeTrack(string track)
    {
        if (string.IsNullOrWhiteSpace(track))
            return track;
        var normalized = track.Replace('\\', '/');
        var slash = normalized.LastIndexOf('/');
        if (slash >= 0)
            normalized = normalized[(slash + 1)..];
        if (normalized.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[..^4];
        return normalized;
    }
}
