using Godot;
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
    // r44: shared board random stream + 100 Hz update count for Foley cues. Bound by
    // LevelRuntime (its _rng and Tick); a bridge without a board (pure menu/legacy use)
    // leaves these null and falls back to AudioDirector.PlayCue(string).
    private Mt19937? _boardRng;
    private Func<int>? _boardUpdateCount;

    public LevelAudioBridge(Node sceneOwner)
    {
        _director = sceneOwner.GetNodeOrNull<Node>("/root/AudioDirector");
        if (_director == null)
            GD.PushWarning("LEVEL audio: /root/AudioDirector not found; music/sfx calls are recorded but silent");
    }

    public bool Available => _director != null;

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
    public int DeferredPreviewStops { get; private set; }

    /// <summary>预览音乐：从曲首（startAt=0），循环点由数据提供。</summary>
    public void PlayPreviewMusic(string track, double loopOffsetSeconds, float volumeDb, float fadeSeconds,
        double startAtSeconds = 0, bool holdStopUntilReady = false, string readyCue = "")
    {
        track = NormalizeTrack(track);
        _previewHeld = true;
        _previewStopPending = false;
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
        _director.Call("PlayMusic", track, loopOffsetSeconds, volumeDb, fadeSeconds, startAtSeconds);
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
        _director.Call("PlayMusic", track, 0.0, volumeDb, fadeSeconds, 0.0);
        GD.Print($"[AUDIO] award music start track={track} vol={volumeDb:F1}dB fade={fadeSeconds:F2}s loopOffset=0");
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
            GD.Print($"[AUDIO] preview stop immediate track={LastMusicTrack} " +
                     $"fade={Math.Max(0f, fadeSeconds):F2}s at {PreviewElapsedSeconds:F2}s (no READY cue)");
        }
        _director.Call("StopMusic", fadeSeconds);
    }

    /// <summary>hugewave/siren 等 cutscene 音效：autoload 持久槽，跨阶段不截断。</summary>
    public void PlayCue(string cue)
    {
        CueLog.Add(cue);
        if (IsReadyCue(cue)) FlushPreviewStop("ready cue");
        if (_director == null)
        {
            WarnMissing("PlayCue " + cue);
            return;
        }
        // r44: Foley rows (groan/brains/low_groan/appear) consume variant/pitch tokens from
        // the shared board Mt19937 and time the <10 update guard in the board's 100 Hz Tick.
        // Other cues are delegated unchanged to AudioDirector.PlayCue (private RNG).
        if (_boardRng is not null && _director is AudioDirector audio)
            audio.PlayCueWithBoardRandom(cue, _boardRng, _boardUpdateCount?.Invoke() ?? 0);
        else
            _director.Call("PlayCue", cue);
    }

    /// <summary>
    /// r44: bind Foley randomization to the same shared board generator and monotonic 100 Hz
    /// update counter the level uses for spawn/groan/ammo draws (original global Sexy RNG +
    /// App::mUpdateCount). Must be called before the first cue; LevelRuntime does this.
    /// </summary>
    public void BindBoardRandom(Mt19937 rng, Func<int> updateCount)
    {
        _boardRng = rng ?? throw new ArgumentNullException(nameof(rng));
        _boardUpdateCount = updateCount ?? throw new ArgumentNullException(nameof(updateCount));
    }

    public void PlaySfxPersistent(string id, float volumeDb)
    {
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
