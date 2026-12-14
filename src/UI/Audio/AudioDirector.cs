using System;
using System.Collections.Generic;
using System.IO;
using Godot;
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
    public float FadeSeconds { get; init; } = 1f;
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
        "menu", "title", "waterygraves", "chooseyourseeds", "chooseyourseeds_loop",
        "mainmusic", "nightmusic",
    };

    private sealed class CueDef
    {
        public CueDef(string[] files, float volumeDb, float pitchJitter = 0f)
        {
            Files = files;
            VolumeDb = volumeDb;
            PitchJitter = pitchJitter;
        }
        public string[] Files { get; }
        public float VolumeDb { get; }
        public float PitchJitter { get; }
    }

    private sealed class Fade
    {
        public float From;
        public float To;
        public float Elapsed;
        public float Duration = 1f;
        public bool StopWhenDone;
    }

    private sealed class Burst
    {
        public const int StartTicks = 400;
        public const int DrumsQueueTicks = 100;
        public const int OnMinTicks = 800;
        public const int FinishTicks = 800;
        public const int DrumsFadeTicks = 50;
        public const int HugeTicks = 400;
        public const double MarkSeconds = 2.084;

        public int State; // 0 off, 1 starting, 2 on, 3 finishing
        public int Counter;
        public float DrumsVolume;
        public float HihatVolume;
        private int _drumsEnterAt;
        private int _drumsQueuedAt = -1;
        private int _finishDrumsAt;
        private int _hugeTicks;

        public void Reset()
        {
            State = 0; Counter = 0; DrumsVolume = 0; HihatVolume = 0;
            _drumsEnterAt = 0; _drumsQueuedAt = -1; _finishDrumsAt = 0; _hugeTicks = 0;
        }

        public void TriggerHuge() => _hugeTicks = HugeTicks;

        public void Tick(int zombies, int ticks)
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
                    if (_drumsQueuedAt < 0 && Counter >= DrumsQueueTicks)
                    {
                        _drumsQueuedAt = Counter;
                        _drumsEnterAt = NextMark(Counter);
                    }
                    if (_drumsQueuedAt >= 0 && Counter >= _drumsEnterAt) DrumsVolume = 1f;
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
                        State = 3; Counter = 0; _finishDrumsAt = NextMark(0) + DrumsFadeTicks;
                    }
                    break;
                case 3:
                    Counter += ticks;
                    HihatVolume = Math.Max(0f, 1f - Counter / (float)FinishTicks);
                    if (Counter >= _finishDrumsAt) DrumsVolume = 0f;
                    if (Counter >= FinishTicks) State = 0;
                    break;
            }
            if (State == 3 && trigger) Begin();
        }

        private void Begin()
        {
            State = 1; Counter = 0; HihatVolume = 0; DrumsVolume = 0;
            _drumsQueuedAt = -1; _drumsEnterAt = 0; _finishDrumsAt = 0;
        }

        private static int NextMark(int counter) =>
            (int)Math.Ceiling((counter + 1) / (MarkSeconds * 100.0)) * (int)(MarkSeconds * 100.0);
    }

    private static readonly Dictionary<string, CueDef> Cues = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ready"] = new(new[] { "readysetplant.ogg" }, -5f),
        ["plant_placed"] = new(new[] { "plant.ogg", "plant2.ogg" }, -6f, 0.02f),
        ["shoot"] = new(new[] { "throw.ogg", "throw2.ogg" }, -13f, 0.03f),
        ["hit"] = new(new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, -15f, 0.08f),
        ["zombie_spawned"] = new(new[] { "groan.ogg", "groan2.ogg", "groan3.ogg" }, -11f, 0.06f),
        ["zombie_died"] = new(new[] { "limbs_pop.ogg" }, -8f, 0.04f),
        ["sun_collected"] = new(new[] { "points.ogg" }, -9f, 0.03f),
        ["coin_collected"] = new(new[] { "coin.ogg" }, -9f, 0.03f),
        ["puff"] = new(new[] { "puff.ogg" }, -12f, 0.03f),
        ["chomp"] = new(new[] { "chomp.ogg", "chomp2.ogg" }, -7f, 0.03f),
        ["scream"] = new(new[] { "scream.ogg" }, -3f),
        ["newspaper_rip"] = new(new[] { "newspaper_rip.ogg" }, -7f),
        ["mower"] = new(new[] { "lawnmower.ogg" }, -4f),
        ["wave_started"] = new(new[] { "siren.ogg" }, -13f),
        ["huge_wave"] = new(new[] { "hugewave.ogg" }, -8f),
        ["win"] = new(new[] { "winmusic.ogg" }, -3f),
        ["lose"] = new(new[] { "losemusic.ogg" }, -4f),
        ["card"] = new(new[] { "seedlift.ogg" }, -8f),
        ["shovel"] = new(new[] { "shovel.ogg" }, -6f),
        ["pause"] = new(new[] { "pause.ogg" }, -7f),
        ["button"] = new(new[] { "buttonclick.ogg" }, -8f),
        ["finalfanfare"] = new(new[] { "finalfanfare.ogg" }, -3f),
    };

    public static AudioDirector? Instance { get; private set; }

    public MusicState? CurrentMusic => _state;
    public bool IsMusicPlaying => _music is { Playing: true };
    public double MusicPositionSeconds => _music?.GetPlaybackPosition() ?? 0d;
    public int LoadedCueCount => Cues.Count;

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
    private readonly Burst _burst = new();
    private readonly RandomNumberGenerator _rng = new();
    private int _sfxCursor;
    private int _clickCursor;
    private AudioStream? _clickStream;
    private bool _uiClickWarned;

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

        GD.Print($"[AUDIO] AudioDirector ready busMusic={AudioServer.GetBusIndex(new StringName(MusicBus))} " +
                 $"busSfx={AudioServer.GetBusIndex(new StringName(SfxBus))} click={_clickStream != null}");
    }

    public override void _Process(double delta)
    {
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
        if (state.Stream == null && state.Path == null && state.Layers.Count == 0 &&
            (state.Track.Equals("mainmusic", StringComparison.OrdinalIgnoreCase) ||
             state.Track.Equals("nightmusic", StringComparison.OrdinalIgnoreCase)))
        {
            PlayLevelMusicTrack(state.Track, state.LoopOffsetSeconds, state.VolumeDb, state.FadeSeconds);
            return;
        }

        var stream = state.Stream ?? LoadMusicStream(state.Track, state.Path);
        if (stream == null)
        {
            GD.PushWarning($"[AUDIO] missing music: track={state.Track} path={state.Path}");
            return;
        }
        ApplyLoop(stream, state);

        if (_state != null && !state.RestartIfSame && _music is { Playing: true } &&
            string.Equals(_state.Track, state.Track, StringComparison.OrdinalIgnoreCase) &&
            Math.Abs(_state.LoopOffsetSeconds - state.LoopOffsetSeconds) < 0.0001)
        {
            _state = state;
            FadeTo(_music, Mathf.DbToLinear(state.VolumeDb), state.FadeSeconds);
            return;
        }

        var next = ReferenceEquals(_music, _musicA) ? _musicB : _musicA;
        if (_fades.ContainsKey(next))
        {
            next.Stop();
            _fades.Remove(next);
        }
        if (_music != null && _music != next)
            FadeTo(_music, 0f, state.FadeSeconds, stopWhenDone: true);

        _music = next;
        _music.Stream = stream;
        _music.VolumeDb = SilentDb;
        _music.Play((float)state.StartAtSeconds);
        FadeTo(_music, Mathf.DbToLinear(state.VolumeDb), state.FadeSeconds);
        _state = state;
        StartLayers(state);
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

    public void StopMusic(float fadeSeconds = 0.8f)
    {
        if (_music != null)
        {
            FadeTo(_music, 0f, fadeSeconds, stopWhenDone: true);
            _music = null;
        }
        foreach (var layer in _layers.Values)
            FadeTo(layer, 0f, fadeSeconds, stopWhenDone: true);
        _layers.Clear();
        _state = null;
        _burst.Reset();
    }

    public void PauseMusic(bool paused)
    {
        if (_music != null) _music.StreamPaused = paused;
        foreach (var layer in _layers.Values) layer.StreamPaused = paused;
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
        if (hugeWave) _burst.TriggerHuge();
        _burst.Tick(zombiesOnScreen, ticks);
        SetLayerVolume("drums", _burst.DrumsVolume, 0f);
        SetLayerVolume("hihats", _burst.HihatVolume, 0f);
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
    /// melody (base) + drums/hihats layers from battle_all; burst volumes start silent.
    /// </summary>
    public void PlayLevelMusicTrack(string track, double loopOffsetSeconds, float volumeDb,
                                    float fadeSeconds, string? assetRoot = null, bool layered = true)
    {
        if (layered)
        {
            var night = track.Contains("night", StringComparison.OrdinalIgnoreCase);
            var layerDir = Path.Combine(Globalize("res://assets_local/generated/battle_all"),
                "sounds", night ? "bgm_layers_night" : "bgm_layers");
            var basePath = Path.Combine(layerDir, "melody.ogg");
            var baseStream = File.Exists(basePath) ? LoadStream(basePath) : null;
            if (baseStream != null)
            {
                var layers = new List<MusicLayerState>();
                foreach (var name in night ? new[] { "drums" } : new[] { "drums", "hihats" })
                {
                    var layerPath = Path.Combine(layerDir, name + ".ogg");
                    if (!File.Exists(layerPath)) continue;
                    layers.Add(new MusicLayerState
                    {
                        Track = name,
                        Path = layerPath,
                        LoopOffsetSeconds = loopOffsetSeconds,
                        VolumeDb = SilentDb,
                    });
                }
                PlayMusic(new MusicState
                {
                    Track = track + "_layers",
                    Stream = baseStream,
                    LoopOffsetSeconds = loopOffsetSeconds,
                    VolumeDb = volumeDb,
                    FadeSeconds = fadeSeconds,
                    Layers = layers,
                });
                foreach (var layer in layers) SetLayerVolume(layer.Track, 0f, 0f);
                return;
            }
        }
        PlayLevelMusic(track, loopOffsetSeconds, volumeDb, fadeSeconds, assetRoot);
    }

    /// <summary>Plays the level BGM (base + optional layers) for a LevelScene. assetRoot is searched before the defaults.</summary>
    public void PlayLevelMusic(string track, double loopOffsetSeconds, float volumeDb = -6f,
                               float fadeSeconds = 1f, string? assetRoot = null,
                               IReadOnlyList<MusicLayerState>? layers = null)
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
            Layers = layers ?? Array.Empty<MusicLayerState>(),
        });
    }

    private void StartLayers(MusicState state)
    {
        foreach (var old in _layers.Values)
        {
            FadeTo(old, 0f, 0.25f, stopWhenDone: true);
        }
        _layers.Clear();
        if (state.Layers == null || state.Layers.Count == 0) return;
        foreach (var layer in state.Layers)
        {
            var stream = layer.Path != null ? LoadMusicStream(layer.Track, layer.Path) : LoadMusicStream(layer.Track, null);
            if (stream == null)
            {
                GD.PushWarning($"[AUDIO] missing layer: {layer.Track}");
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
            player.Play();
            if (_music != null) player.StreamPaused = _music.StreamPaused;
            _layers[layer.Track] = player;
            FadeTo(player, Mathf.DbToLinear(layer.VolumeDb), state.FadeSeconds);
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
        PlaySfx(LoadSfxStream(id), volumeDb, pitch);
    }

    public void PlaySfxPersistent(string id, float volumeDb = 0f)
    {
        PlaySfxPersistent(LoadSfxStream(id), id, volumeDb);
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
        if (!Cues.TryGetValue(cue, out var def) || def.Files.Length == 0) return;
        var file = def.Files[_rng.RandiRange(0, def.Files.Length - 1)];
        var stream = LoadSfxStream(file);
        if (stream == null) return;
        var pitch = def.PitchJitter > 0f ? 1f + _rng.RandfRange(-def.PitchJitter, def.PitchJitter) : 1f;
        if (cue is "huge_wave" or "win" or "lose" or "finalfanfare")
            PlaySfxPersistent(stream, cue, def.VolumeDb);
        else
            PlaySfx(stream, def.VolumeDb, pitch);
    }

    public void PlayUiClick()
    {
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
    }

    public void StopSfx(string key)
    {
        if (_persistent.TryGetValue(key, out var player) && GodotObject.IsInstanceValid(player))
            player.Stop();
    }

    public void StopAllSfx(float fadeSeconds = 0)
    {
        foreach (var player in _sfx) player.Stop();
        foreach (var player in _clicks) player.Stop();
        foreach (var player in _persistent.Values) player.Stop();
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

    private static string Globalize(string resPath) => ProjectSettings.GlobalizePath(resPath);

    public static string? ResolveMusicPath(string track, string? preferredRoot = null)
    {
        foreach (var root in EnumerateRoots(preferredRoot))
        {
            foreach (var sub in new[] { "bgm", "bgm_layers", "bgm_layers_night" })
            {
                var path = Path.Combine(Globalize(root), "sounds", sub, track + ".ogg");
                if (File.Exists(path)) return path;
            }
        }
        return null;
    }

    public static string? ResolveSfxPath(string id)
    {
        var file = id.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? id : id + ".ogg";
        foreach (var root in Roots)
        {
            foreach (var sub in new[] { "sounds", Path.Combine("sounds", "menu"), Path.Combine("sounds", "bgm") })
            {
                var path = Path.Combine(Globalize(root), sub, file);
                if (File.Exists(path)) return path;
            }
        }
        return null;
    }

    private static IEnumerable<string> EnumerateRoots(string? preferredRoot)
    {
        if (!string.IsNullOrWhiteSpace(preferredRoot)) yield return preferredRoot!;
        foreach (var root in Roots) yield return root;
    }

    private AudioStream? LoadMusicStream(string track, string? path)
    {
        var full = path;
        if (string.IsNullOrWhiteSpace(full))
            full = ResolveMusicPath(track);
        if (string.IsNullOrWhiteSpace(full)) return null;
        return LoadStream(full);
    }

    private AudioStream? LoadSfxStream(string id)
    {
        var path = ResolveSfxPath(id);
        return path == null ? null : LoadStream(path);
    }

    private AudioStream? LoadStream(string path)
    {
        var key = path;
        if (_streams.TryGetValue(key, out var cached) && GodotObject.IsInstanceValid(cached)) return cached;
        try
        {
            var full = path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ? Globalize(path) : path;
            var stream = AudioStreamOggVorbis.LoadFromFile(full);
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
