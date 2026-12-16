using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Plant body-reanimation rate rolls that consume the shared board RNG (O-01 / r56).
/// Local EN 1.0.0.1051 (A) and GOTY Plant.cpp (C) agree on the call sites:
///   PlantInitialize 0x45db60 (GOTY 168): every plant body mAnimRate = RandRangeFloat(10,15),
///     before the launch-counter and switch/PlayFoley draws;
///   UpdateSunShroom 0x45fb70 (GOTY 1095): grow loop completes -> RandRangeFloat(12,15) anim_bigidle;
///   UpdatePotato 0x45fc70 (GOTY 1164): rise loop completes -> RandRangeFloat(12,15) anim_armed
///     (anim_glow at rate-2);
///   UpdateScaredyShroom 0x460060 (GOTY 1357/1367): SCARED -> RAISING draws RandRangeFloat(7,12)
///     for anim_grow, RAISING -> READY draws RandRangeFloat(10,15) for idle;
///   AnimateNuts 0x464480 (GOTY 3151-3154): mRecentlyEatenCountdown > 0 pins 0.1 fps; when the
///     countdown is zero and the rate is still &lt; 1.0, RandRangeFloat(10,15).
/// The draws live in the simulation (spawn / state-transition ticks) and are stored on
/// ActorInstance; PlantActor only reads them. Replays, snapshots and silent Foley replays
/// therefore consume the same tokens. Ranges come from data (StateAnimations ranges or the
/// component's params); there is no plant-id or level-id branch.
/// </summary>
public static class PlantAnimationRates
{
    public static bool UsesStateRange(StateAnimationDefinition? entry) =>
        entry is not null && !entry.Freeze && entry.RateMinFps > 0f && entry.RateMaxFps >= entry.RateMinFps;

    public static StateAnimationDefinition? FindStateEntry(ActorInstance actor, int state)
    {
        if (actor.Definition.StateAnimations is not { } entries)
            return null;
        foreach (var entry in entries)
        {
            if (entry.State == state)
                return entry;
        }
        return null;
    }

    /// <summary>
    /// If the entered state's data declares a randomized rate range, consume one shared
    /// RandRangeFloat(min,max) draw and store it for PlantActor. Returns the rolled fps, or
    /// null when this state does not roll (fixed rate / freeze / no state animation entry).
    /// </summary>
    public static float? RollStateRangeOnEnter(ActorInstance actor, int state, Mt19937 rng)
    {
        var entry = FindStateEntry(actor, state);
        if (!UsesStateRange(entry))
            return null;
        var min = entry!.RateMinFps;
        var max = entry.RateMaxFps;
        var fps = min + (float)rng.NextFloatRange(max - min);
        actor.StateAnimationRateState = state;
        actor.StateAnimationRateFps = fps;
        return fps;
    }

    /// <summary>Store a rate rolled by a component (Scaredy raising 7..12) for the current state clip.</summary>
    public static void StoreStateRate(ActorInstance actor, int state, float fps)
    {
        actor.StateAnimationRateState = state;
        actor.StateAnimationRateFps = fps;
    }

    /// <summary>
    /// Original Plant::PlayIdleAnim(definition FPS) after the Scaredy-shroom shooting clip ends
    /// (GOTY UpdateShooting 3411-3414): no RNG roll, the idle body uses the reanim's own fps.
    /// StateAnimationRateFps = -1 is the "definition fps" sentinel read by PlantActor.
    /// </summary>
    public static void OnShootingClipCompleted(ActorInstance actor)
    {
        var entry = FindStateEntry(actor, actor.State);
        if (!UsesStateRange(entry))
            return;
        actor.StateAnimationRateState = actor.State;
        actor.StateAnimationRateFps = -1f;
    }

    /// <summary>
    /// Plant::Animate -> AnimateNuts (GOTY Plant.cpp 3091-3155, local 0x464480) body rate:
    /// while mRecentlyEatenCountdown > 0 the body is pinned to 0.1 fps; on the tick the
    /// countdown is zero and the stored rate is still &lt; 1.0 the shared RNG rolls
    /// RandRangeFloat(10,15). Only plants whose HealthStages data declares an eaten rate
    /// take part (Wall-nut family). Called once per 100 Hz tick after the actor components.
    /// </summary>
    public static void TickAnimateNuts(ActorInstance actor, IActorHost host)
    {
        if (!actor.IsPlant || actor.Definition.HealthStages is not { EatenAnimationRateFps: > 0f } stages)
            return;
        if (actor.RecentlyEatenCountdown > 0)
        {
            actor.PlantIdleRateFps = stages.EatenAnimationRateFps;
            return;
        }
        // -1 = never eaten (original mAnimRate came from PlantInitialize >= 10); >= 1 = resumed.
        if (actor.PlantIdleRateFps < 0f || actor.PlantIdleRateFps >= 1f)
            return;
        var min = stages.ResumeAnimationRateMin;
        var max = Math.Max(min, stages.ResumeAnimationRateMax);
        actor.PlantIdleRateFps = max > min ? min + (float)host.Rng.NextFloatRange(max - min) : min;
    }
}
