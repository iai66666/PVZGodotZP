using Godot;

namespace PVZGodotZP.Level;

/// <summary>
/// 新 LevelScene 对全局 AudioDirector 的薄桥。音频所有权在 autoload（跨场景），
/// 场景内不再 new AudioStreamPlayer。AudioDirector 尚未落地时记录请求并告警，
/// 落地后无需改 LevelScene 调用点（只替换桥内部为强类型）。
/// </summary>
public sealed class LevelAudioBridge
{
    private Node? _director;
    private bool _warnedMissing;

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
    public int PersistentSfxCount { get; private set; }
    public int BurstTicks { get; private set; }
    public string LastBurstState { get; private set; } = string.Empty;

    /// <summary>预览音乐：从曲首（startAt=0），循环点由数据提供。</summary>
    public void PlayPreviewMusic(string track, double loopOffsetSeconds, float volumeDb, float fadeSeconds,
        double startAtSeconds = 0)
    {
        track = NormalizeTrack(track);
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

    public void StopMusic(float fadeSeconds)
    {
        StopMusicCount++;
        if (_director == null)
        {
            WarnMissing("StopMusic");
            return;
        }
        _director.Call("StopMusic", fadeSeconds);
    }

    /// <summary>hugewave/siren 等 cutscene 音效：autoload 持久槽，跨阶段不截断。</summary>
    public void PlayCue(string cue)
    {
        CueLog.Add(cue);
        if (_director == null)
        {
            WarnMissing("PlayCue " + cue);
            return;
        }
        _director.Call("PlayCue", cue);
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
