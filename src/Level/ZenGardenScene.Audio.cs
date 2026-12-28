using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.11 Zen audio audit. 1051 ZenGarden.cpp/Board.cpp/Coin.cpp call PlayFoley for real
/// Foley rows. Those rows carry a pitch range, a per-Foley-type 8-voice pool and the
/// 10-update (100 Hz) same-type guard; a raw AudioDirector.PlaySfx(file, -x dB) call skips
/// all of them. This partial routes every Zen Foley through the existing production
/// AudioDirector.PlayCueWithBoardRandom path with a scene-private FoleyBank, the scene's
/// shared Mt19937 and its 100 Hz _sessionTick. Non-Foley PlaySample calls remain PlaySfx
/// (0 dB default: original PlaySample has no per-call attenuation).
/// </summary>
public partial class ZenGardenScene
{
    private AudioDirector.FoleyBank? _zenFoleyBank;

    internal sealed class ZenAudioEvent
    {
        public int Serial;
        public int Tick;
        public string Kind = "foley";
        public string Cue = string.Empty;
        public int FoleyType = -1;
        public string File = string.Empty;
        public bool Accepted;
        public bool Reused;
        public bool Started;
        public bool PitchDrawn;
        public float PitchSemitones;
        public float PitchScale = 1f;
        public float VolumeDb;
        public string Source = string.Empty;
    }

    private readonly List<ZenAudioEvent> _zenAudioLog = new();
    internal int ProbeAudioLogCount => _zenAudioLog.Count;
    internal IReadOnlyList<ZenAudioEvent> ProbeAudioLog => _zenAudioLog;
    internal int ProbeZenTick => _sessionTick;
    internal void ProbeClearAudioLog() => _zenAudioLog.Clear();

    /// <summary>Original PlayFoley wrapper + core through the project's production Foley path.</summary>
    internal bool PlayZenFoley(string cue, string source = "")
    {
        var tick = _sessionTick;
        var director = AudioDirector.Instance;
        if (director == null || !FoleyCueTable.TryGet(cue, out var spec))
        {
            _zenAudioLog.Add(new ZenAudioEvent { Serial = _zenAudioLog.Count + 1, Tick = tick, Kind = "foley-missing", Cue = cue, Source = source });
            GD.PushWarning($"ZEN audio cue unavailable cue={cue} director={director != null} source={source}");
            return false;
        }
        _zenFoleyBank ??= director.NewFoleyBank();
        director.PlayCueWithBoardRandom(cue, _rng, tick, audible: true, bank: _zenFoleyBank);
        var started = director.LastFoleyStarted;
        var reused = director.LastFoleyReused;
        var file = director.LastFoleyFile ?? string.Empty;
        var ev = new ZenAudioEvent
        {
            Serial = _zenAudioLog.Count + 1,
            Tick = tick,
            Kind = "foley",
            Cue = cue,
            FoleyType = spec.FoleyType,
            File = file,
            Accepted = started || reused,
            Reused = reused,
            Started = started,
            PitchDrawn = director.LastFoleyPitchDrawn,
            PitchSemitones = director.LastFoleyPitchSemitones,
            PitchScale = director.LastFoleyPitchDrawn ? FoleyRules.PitchScale(director.LastFoleyPitchSemitones) : 1f,
            VolumeDb = director.LastFoleyVolumeDb,
            Source = source,
        };
        _zenAudioLog.Add(ev);
        if (started && file.Length > 0)
        {
            _lastSfx = file;
            _sfxCount++;
            _sfxHistory.Add(file);
        }
        GD.Print($"[ZENAUDIO] foley cue={cue} type={spec.FoleyType} tick={tick} file={(file.Length == 0 ? "<blocked>" : file)} " +
                 $"variant={director.LastFoleyVariant} pitchDrawn={director.LastFoleyPitchDrawn} pitchSemis={director.LastFoleyPitchSemitones:0.###} " +
                 $"pitchScale={(director.LastFoleyPitchDrawn ? FoleyRules.PitchScale(director.LastFoleyPitchSemitones) : 1f):0.###} volDb={director.LastFoleyVolumeDb:0.#} " +
                 $"started={started} reused={reused} lifeTicks={director.LastFoleyLifetimeUpdates} source={source}");
        return ev.Accepted;
    }

    /// <summary>Release the scene-owned voice bank on _ExitTree (mirrors LevelAudioBridge).</summary>
    internal void ReleaseZenFoleyBank()
    {
        if (_zenFoleyBank == null) return;
        AudioDirector.Instance?.ReleaseFoleyBank(_zenFoleyBank);
        _zenFoleyBank = null;
    }

    /// <summary>Record a non-Foley PlaySample request in the same audit journal.</summary>
    private void RecordZenSample(string file, float volumeDb, bool started)
    {
        _zenAudioLog.Add(new ZenAudioEvent
        {
            Serial = _zenAudioLog.Count + 1,
            Tick = _sessionTick,
            Kind = "sample",
            File = file,
            Accepted = started,
            Started = started,
            PitchScale = 1f,
            VolumeDb = volumeDb,
        });
        GD.Print($"[ZENAUDIO] sample file={file} tick={_sessionTick} volDb={volumeDb:0.#} started={started}");
    }

    /// <summary>Board::DoPlantingEffects(background): greenhouse ceramic, zombiquarium water, other ground plant.</summary>
    private void PlayZenPlantingEffects()
    {
        switch (_garden)
        {
            case GardenKind.Main: PlayZenFoley("ceramic", "DoPlantingEffects:greenhouse"); break;
            case GardenKind.Aquarium: PlayZenFoley("plant_water", "DoPlantingEffects:zombiquarium"); break;
            default: PlayZenFoley("plant_placed", "DoPlantingEffects:ground"); break;
        }
    }
}
