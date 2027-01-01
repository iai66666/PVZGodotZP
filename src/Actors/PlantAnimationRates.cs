using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Plant body-reanimation rate rolls that consume the shared board RNG (O-01 / r56, completed
/// in r57 / R56-A01). Local EN 1.0.0.1051 (A) and GOTY Plant.cpp (C) agree on the call sites:
///   PlantInitialize 0x45db60 (GOTY Plant.cpp:162-168): EVERY plant with a body reanim first
///     draws RandRangeFloat(10,15) =&gt; ActorInstance.PlantInitializeRateFps / BodyAnimationRateFps;
///     before the generic blink countdown (400+Rand(400)), the launch-counter roll and the
///     switch/PlayFoley draws. The switch may then overwrite mAnimRate without another draw
///     (POTATO_MINE fixed 12.0f) or draw a pea-family override RandRangeFloat(15,20) for
///     PEASHOOTER/SNOW_PEA/REPEATER/THREEPEATER. All three shapes are data in ActorDefinition.BodyRate.
///   UpdateSunShroom 0x45fb70 (GOTY 1095): grow loop completes -> RandRangeFloat(12,15) anim_bigidle;
///   UpdatePotato 0x45fc70 (GOTY 1164): rise loop completes -> RandRangeFloat(12,15) anim_armed
///     (anim_glow at rate-2);
///   UpdateScaredyShroom 0x460060 (GOTY 1357/1367): SCARED -> RAISING draws RandRangeFloat(7,12)
///     for anim_grow, RAISING -> READY draws RandRangeFloat(10,15) for idle;
///   AnimateNuts 0x464480 (GOTY 3151-3154): mRecentlyEatenCountdown &gt; 0 pins 0.1 fps; when the
///     countdown is zero and the rate is still &lt; 1.0, RandRangeFloat(10,15).
/// The draws live in the simulation (spawn / state-transition ticks) and are stored on
/// ActorInstance; PlantActor only reads them. Replays, snapshots and silent Foley replays
/// therefore consume the same tokens. Ranges come from data (BodyRate / StateAnimations ranges
/// or component params); there is no plant-id or level-id branch.
/// </summary>
public static class PlantAnimationRates
{
    /// <summary>R84 REVIEW20-VIS-01: presentation idle rate (before Blover-preview/HealthStages
    /// overrides). A non-preview FlowerPot with BodyAnimationRateFps==0 is the source covered
    /// freeze state (Plant.cpp 495-500 mAnimRate=0); it must play at Speed0 without resetting
    /// cursor. For every other plant 0 is the "unset" sentinel and keeps baseFps fallback.</summary>
    public static float PresentationIdleFps(ActorDefinition definition, bool isPreview,
        float bodyAnimationRateFps, float baseFps)
    {
        if (!isPreview && definition.HasComponent("flowerpot") && bodyAnimationRateFps <= 0f)
            return 0f;
        return bodyAnimationRateFps > 0f ? bodyAnimationRateFps : baseFps;
    }

    /// <summary>True when the plant definition owns a body reanim (PlantInitialize's rate branch).</summary>
    public static bool HasBodyReanim(ActorDefinition? definition) =>
        definition is { Kind: ActorKind.Plant, Reanim.Body.Length: > 0 };

    /// <summary>
    /// PlantInitialize prologue (EN 0x45db60 lines 837-844 / GOTY Plant.cpp:162-168): every
    /// in-play plant with a body reanim draws the generic RandRangeFloat(10,15) first. Stores
    /// the raw first token in PlantInitializeRateFps and the provisional final body rate in
    /// BodyAnimationRateFps; CompletePlantInitialize applies the switch override/fixed value.
    /// Previews are seed packets, not Plant objects: the caller must skip them.
    /// </summary>
    public static void BeginPlantInitialize(ActorInstance actor, Mt19937 rng)
    {
        if (actor is null)
            throw new ArgumentNullException(nameof(actor));
        if (!actor.IsPlant || !HasBodyReanim(actor.Definition) || actor.Definition.BodyRate is not { } rate)
            return;
        var min = MathF.Max(0f, rate.InitialMinFps);
        var max = MathF.Max(min, rate.InitialMaxFps);
        var fps = max > min ? min + (float)rng.NextFloatRange(max - min) : min;
        actor.PlantInitializeRateFps = fps;
        actor.BodyAnimationRateFps = fps;
    }

    /// <summary>
    /// PlantInitialize switch tail, after the component OnSpawn rolls (mLaunchCounter, Foley
    /// cue draws) like the original: the data-declared pea-family override draws
    /// RandRangeFloat(15,20), or a constant FixedFps overwrites the body rate (Potato Mine 12).
    /// No generic draw happens here. Mirrors the final rate into FuseAnimationRateFps (fuse clip
    /// samples the same mAnimRate) and into a state-0 randomized entry (Sun-shroom/Scaredy idle)
    /// without consuming another token.
    /// </summary>
    public static void CompletePlantInitialize(ActorInstance actor, Mt19937 rng)
    {
        if (actor is null)
            throw new ArgumentNullException(nameof(actor));
        if (!actor.IsPlant || !HasBodyReanim(actor.Definition) || actor.Definition.BodyRate is not { } rate)
            return;
        if (rate.OverrideMinFps is { } overrideMin && rate.OverrideMaxFps is { } overrideMax)
        {
            var min = MathF.Max(0f, overrideMin);
            var max = MathF.Max(min, overrideMax);
            actor.BodyAnimationRateFps = max > min ? min + (float)rng.NextFloatRange(max - min) : min;
        }
        else if (rate.FixedFps > 0f)
        {
            actor.BodyAnimationRateFps = rate.FixedFps;
        }

        var finalRate = actor.BodyAnimationRateFps;
        // State-0 randomized idle entries (P_10 SUN_SHROOM, P_14 SCAREDY_SHROOM) describe the
        // same body mAnimRate that PlantInitialize just rolled. Store it, do not draw again.
        var entry = FindStateEntry(actor, actor.State);
        if (UsesStateRange(entry))
        {
            actor.StateAnimationRateState = actor.State;
            actor.StateAnimationRateFps = finalRate;
        }
        if (actor.Definition.HasComponent("fuseExplosion"))
            actor.FuseAnimationRateFps = finalRate;
    }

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
    /// Used for state transitions only; PlantInitialize's generic roll never calls this.
    /// </summary>
    public static float? RollStateRangeOnEnter(ActorInstance actor, int state, Mt19937 rng)
    {
        var entry = FindStateEntry(actor, state);
        if (!UsesStateRange(entry))
            return null;
        var min = entry!.RateMinFps;
        var max = entry.RateMaxFps;
        var fps = max > min ? min + (float)rng.NextFloatRange(max - min) : min;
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
    /// GOTY Plant.cpp UpdateShooting 3411-3414: a plant whose shooting clip lives on the body
    /// reanim (Puff-shroom, Fume-shroom; no head reanim) ends with PlayIdleAnim(mDefinition->mFPS),
    /// which assigns the reanim definition FPS with NO RNG draw. Clear the PlantInitialize
    /// roll (0 = definition-fps sentinel read by PlantActor.PlayPlantIdle) when that clip ends.
    /// Head-layer shooters keep their rolled body rate; Scaredy keeps its state-0 sentinel path.
    /// </summary>
    public static void OnBodyShootingClipCompleted(ActorInstance actor)
    {
        if (!actor.IsPlant)
            return;
        if (actor.Definition.Shoot is { Layer: "body" } && actor.Definition.StateAnimations is null)
            actor.BodyAnimationRateFps = 0f;
    }

    /// <summary>
    /// Plant::Animate -> AnimateNuts (GOTY Plant.cpp 3091-3155, local 0x464480) body rate:
    /// while mRecentlyEatenCountdown &gt; 0 the body is pinned to 0.1 fps; on the tick the
    /// countdown is zero and the stored rate is still &lt; 1.0 the shared RNG rolls
    /// RandRangeFloat(10,15). Only plants whose HealthStages data declares an eaten rate
    /// take part (Wall-nut family). Called once per 100 Hz tick after the actor components.
    /// </summary>
    public static void TickAnimateNuts(ActorInstance actor, IActorHost host)
    {
        if (!actor.IsPlant || actor.Definition.HealthStages is not { EatenAnimationRateFps: > 0f } stages)
            return;
        // v1.1.10 I,Zombie: 1051 Plant::AnimateNuts 3168-3189 wraps this whole block in
        // `if (IsInPlay() && !mApp->IsIZombieLevel())`. In IZ the body mAnimRate stays 0 even
        // while RecentlyEatenCountdown>0 (no 0.1 fps pin) and no RandRangeFloat(10,15) resume
        // draw is made (the shared board RNG sequence must not shift). Presentation's
        // PlayPlantIdle already forces IZ idle speed 0; keep the stored value at 0 as well.
        if (actor.IZombieFrozenAnimation)
        {
            actor.PlantIdleRateFps = 0f;
            return;
        }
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
