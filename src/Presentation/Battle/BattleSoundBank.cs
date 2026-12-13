using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Loads the EN Ogg sound effects directly from the local asset root and plays them
/// through a small pool of AudioStreamPlayers. The original level music is a .mo3
/// module (mainmusic.mo3), which Godot cannot load as an AudioStream; BGM is therefore
/// intentionally out of scope for this pass.
/// </summary>
public sealed partial class BattleSoundBank : Node
{
    private sealed class CueDefinition
    {
        public CueDefinition(string[] files, float volumeDb, float pitchJitter = 0f)
        {
            Files = files;
            VolumeDb = volumeDb;
            PitchJitter = pitchJitter;
        }

        public string[] Files { get; }
        public float VolumeDb { get; }
        public float PitchJitter { get; }
    }

    private const int VoiceCount = 16;

    private readonly Dictionary<string, CueDefinition> _cues = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AudioStream> _streams = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AudioStreamPlayer> _voices = new();
    private readonly RandomNumberGenerator _rng = new();
    private readonly string? _fallbackRoot;

    public BattleSoundBank(string soundRoot, string? fallbackRoot = null)
    {
        Name = "BattleSoundBank";
        _rng.Seed = 0x51EE5;
        SoundRoot = soundRoot;
        _fallbackRoot = fallbackRoot;

        _cues["ready"] = new CueDefinition(new[] { "readysetplant.ogg" }, -5f);
        _cues["plant_placed"] = new CueDefinition(new[] { "plant.ogg", "plant2.ogg" }, -6f, 0.02f);
        _cues["shoot"] = new CueDefinition(new[] { "puff.ogg" }, -13f, 0.03f);
        _cues["hit"] = new CueDefinition(new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, -15f, 0.08f);
        _cues["zombie_spawned"] = new CueDefinition(new[] { "groan.ogg", "groan2.ogg", "groan3.ogg" }, -11f, 0.06f);
        _cues["zombie_died"] = new CueDefinition(new[] { "limbs_pop.ogg" }, -8f, 0.04f);
        _cues["sun_collected"] = new CueDefinition(new[] { "chime.ogg", "coin.ogg" }, -9f, 0.03f);
        _cues["mower"] = new CueDefinition(new[] { "lawnmower.ogg" }, -4f);
        _cues["wave_started"] = new CueDefinition(new[] { "siren.ogg" }, -13f);
        _cues["huge_wave"] = new CueDefinition(new[] { "hugewave.ogg" }, -8f);
        _cues["win"] = new CueDefinition(new[] { "winmusic.ogg" }, -3f);
        _cues["lose"] = new CueDefinition(new[] { "losemusic.ogg" }, -4f);
        _cues["card"] = new CueDefinition(new[] { "seedlift.ogg" }, -8f);
        _cues["shovel"] = new CueDefinition(new[] { "shovel.ogg" }, -6f);
        _cues["pause"] = new CueDefinition(new[] { "pause.ogg" }, -7f);
        _cues["button"] = new CueDefinition(new[] { "buttonclick.ogg" }, -8f);
        _cues["finalfanfare"] = new CueDefinition(new[] { "finalfanfare.ogg" }, -3f);

        if (!Directory.Exists(soundRoot) &&
            (string.IsNullOrWhiteSpace(fallbackRoot) || !Directory.Exists(fallbackRoot)))
        {
            Warnings.Add($"sound root does not exist: {soundRoot}");
            return;
        }

        foreach (var definition in _cues.Values)
        {
            foreach (var file in definition.Files)
            {
                if (_streams.ContainsKey(file))
                    continue;
                var fullPath = Path.Combine(soundRoot, file);
                if (!File.Exists(fullPath) && !string.IsNullOrWhiteSpace(_fallbackRoot))
                {
                    var fallbackPath = Path.Combine(_fallbackRoot, file);
                    if (File.Exists(fallbackPath))
                        fullPath = fallbackPath;
                }
                if (!File.Exists(fullPath))
                {
                    Warnings.Add($"missing sound: {fullPath}");
                    continue;
                }
                try
                {
                    var stream = AudioStreamOggVorbis.LoadFromFile(fullPath);
                    if (stream == null)
                    {
                        Warnings.Add($"empty ogg: {fullPath}");
                        continue;
                    }
                    _streams[file] = stream;
                }
                catch (Exception ex)
                {
                    Warnings.Add($"sound load failed: {file}: {ex.Message}");
                }
            }
        }
    }

    public string SoundRoot { get; }
    public List<string> Warnings { get; } = new();
    public int LoadedStreamCount => _streams.Count;
    public int PlayingVoiceCount => _voices.Count(voice => voice.Playing);
    public bool Enabled { get; set; } = true;

    public override void _Ready()
    {
        for (var i = 0; i < VoiceCount; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"Voice{i}",
                Bus = "Master",
                VolumeDb = -6f,
            };
            AddChild(player);
            _voices.Add(player);
        }
    }

    public void Play(string cue)
    {
        if (!Enabled || _voices.Count == 0)
            return;
        if (!_cues.TryGetValue(cue, out var definition))
            return;
        if (definition.Files.Length == 0)
            return;
        var file = definition.Files[_rng.RandiRange(0, definition.Files.Length - 1)];
        if (!_streams.TryGetValue(file, out var stream))
            return;
        AudioStreamPlayer? voice = null;
        foreach (var candidate in _voices)
        {
            if (!candidate.Playing)
            {
                voice = candidate;
                break;
            }
        }
        if (voice == null)
            return;
        voice.Stream = stream;
        voice.VolumeDb = definition.VolumeDb;
        voice.PitchScale = 1f + (definition.PitchJitter > 0f
            ? _rng.RandfRange(-definition.PitchJitter, definition.PitchJitter)
            : 0f);
        voice.Play();
    }
}
