using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure 100 Hz idle-blink scheduler for the original nut-family blink.
/// Evidence: Plant::UpdateBlink (GOTY Plant.cpp:3067-3089), Plant::DoBlink (GOTY :3015-3050;
/// EN 1.0.0.1051 0x464230 / ghidra_s1314_plant2.txt:228-269), Plant::AttachBlinkAnim
/// (EN FUN_00463f30 / ghidra_s1314_plants.txt:4045-4158):
///  - initial countdown = 1000 + Rand(1000) ticks (Wall-nut PlantInitialize; 10..19.99 s);
///  - every tick: active blink advances; countdown-- until 0 → DoBlink;
///  - DoBlink draws 400 + Rand(400) into the countdown, then (nut family) overrides it with
///    1000 + Rand(1000), then rolls hit = Rand(10): hit 0 → anim_blink_twitch (if the clip
///    exists in the body reanim), 1..6 → anim_blink_twice, 7..9 → anim_blink_thrice;
///  - the blink clip plays once at 15 fps with the full last frame
///    (PLAY_ONCE_FULL_LAST_FRAME_AND_HOLD → ceil(frames*100/15) ticks) and then ends.
/// The local Mt19937 stream is seeded by the actor handle so presentation never perturbs the
/// shared wave RNG. No actor, legacy or level id is consulted: the data block drives all.
/// </summary>
public sealed class PlantBlinkState
{
    private sealed class Clip
    {
        public string Animation = string.Empty;
        public int Frames;
        public int Weight;
    }

    private readonly BlinkDefinition _definition;
    private readonly Mt19937 _rng;
    private readonly List<Clip> _clips = new();
    private readonly int _totalWeight;

    /// <param name="definition">Blink data from actors.json.</param>
    /// <param name="seed">Local deterministic seed (actor handle derived).</param>
    /// <param name="clipFrameCounts">Frame counts of the clips resolved from the body reanim definition
    /// (null = accept every declared clip with 1 frame; used by data-only tests).</param>
    public PlantBlinkState(BlinkDefinition definition, uint seed,
        IReadOnlyDictionary<string, int>? clipFrameCounts = null)
    {
        _definition = definition ?? throw new ArgumentNullException(nameof(definition));
        _rng = new Mt19937(seed);
        foreach (var clip in definition.Clips)
        {
            if (string.IsNullOrWhiteSpace(clip.Animation) || clip.Weight <= 0)
                continue;
            int frames;
            if (clipFrameCounts is not null)
            {
                // Original: TrackExists(anim_blink_twitch) / TrackExists(aTrackToPlay).
                if (!clipFrameCounts.TryGetValue(clip.Animation, out frames) || frames <= 0)
                    continue;
            }
            else
            {
                frames = 1;
            }
            _clips.Add(new Clip { Animation = clip.Animation, Frames = frames, Weight = clip.Weight });
            _totalWeight += clip.Weight;
        }
        Countdown = DrawDelay(definition.InitialDelayMinTicks, definition.InitialDelayJitterTicks);
    }

    /// <summary>Ticks until the next blink (100 Hz).</summary>
    public int Countdown { get; private set; }
    public bool Active { get; private set; }
    public string ActiveAnimation { get; private set; } = string.Empty;
    public int ActiveFrames { get; private set; }
    /// <summary>0 on the tick DoBlink fires; +1 per following Step while the clip is shown.</summary>
    public int ActiveElapsedTicks { get; private set; }
    public int ActiveDurationTicks { get; private set; }
    public int StartedBlinks { get; private set; }
    public int CompletedBlinks { get; private set; }
    public BlinkDefinition Definition => _definition;
    public IReadOnlyList<string> AvailableAnimations
    {
        get
        {
            var names = new List<string>(_clips.Count);
            foreach (var clip in _clips) names.Add(clip.Animation);
            return names;
        }
    }

    /// <summary>Reanimation::GetFrameTime for FULL_LAST_FRAME_AND_HOLD: elapsedTicks * rate / 100.</summary>
    public float ActiveLocalFrame => ActiveElapsedTicks * _definition.RateFps / 100f;

    private int DrawDelay(int minTicks, int jitterTicks)
    {
        var min = Math.Max(0, minTicks);
        return jitterTicks > 0 ? min + _rng.NextBelow(jitterTicks) : min;
    }

    /// <summary>One 100 Hz tick of Plant::UpdateBlink plus the blink reanim's own one-shot progress.</summary>
    public void Step()
    {
        if (Active)
        {
            ActiveElapsedTicks++;
            if (ActiveElapsedTicks >= ActiveDurationTicks)
                EndBlink();
        }
        if (Countdown > 0)
        {
            Countdown--;
            if (Countdown == 0)
                DoBlink();
        }
    }

    /// <summary>
    /// Plant::DoBlink for a Wall-nut-class plant. Returns true when a blink clip started.
    /// </summary>
    public bool DoBlink()
    {
        // DoBlink line 3017: mBlinkCountdown = 400 + Rand(400) for every plant.
        Countdown = DrawDelay(_definition.PreRollMinTicks, _definition.PreRollJitterTicks);
        if (_clips.Count == 0 || _totalWeight <= 0)
            return false;
        // DoBlink line 3041 (nut family): mBlinkCountdown = 1000 + Rand(1000).
        Countdown = DrawDelay(_definition.RepeatDelayMinTicks, _definition.RepeatDelayJitterTicks);
        // AttachBlinkAnim: hit = Rand(10); hit < 1 && twitch exists → twitch; hit < 7 → twice; else thrice.
        var hit = _rng.NextBelow(10);
        Clip? chosen = null;
        var cumulative = 0;
        foreach (var clip in _clips)
        {
            cumulative += clip.Weight;
            if (hit < cumulative)
            {
                chosen = clip;
                break;
            }
        }
        chosen ??= _clips[^1];
        Active = true;
        ActiveAnimation = chosen.Animation;
        ActiveFrames = chosen.Frames;
        ActiveElapsedTicks = 0;
        ActiveDurationTicks = DurationTicksFor(chosen.Frames);
        StartedBlinks++;
        return true;
    }

    /// <summary>PLAY_ONCE_FULL_LAST_FRAME_AND_HOLD duration at RateFps in 100 Hz ticks.</summary>
    public int DurationTicksFor(int frames) =>
        Math.Max(1, (int)MathF.Ceiling(frames * 100f / MathF.Max(0.001f, _definition.RateFps)));

    public void EndBlink()
    {
        if (!Active)
            return;
        Active = false;
        ActiveElapsedTicks = 0;
        CompletedBlinks++;
    }
}
