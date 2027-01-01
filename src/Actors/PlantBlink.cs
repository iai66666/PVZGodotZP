using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Simulation-owned 100 Hz idle-blink clock and countdown (r24-blink, moved to the shared board
/// RNG in r57 / R56-A02). The state is created in ActorSimulation.Spawn for every in-play
/// plant with a body reanim (never for previews) and advanced in ActorSimulation.Step after
/// AnimateNuts, so headless, replayed and visual-bound runs consume the same tokens. PlantActor
/// only reads Active/ActiveAnimation/ActiveFrames/ActiveElapsedTicks to draw the overlay.
///
/// Original call points (EN 1.0.0.1051 / GOTY Plant.cpp):
///  - PlantInitialize (0x45db60; ghidra_r21_plantall.txt:865-866, GOTY :184): every body-reanim
///    plant mBlinkCountdown = 400 + Rand(400), before the launch-counter roll;
///  - the PlantInitialize switch re-rolls 1000 + Rand(1000) for the nut family (WALLNUT,
///    TALLNUT, EXPLODE_O_NUT, GIANT_WALLNUT; local 1164-1165, GOTY :289-305); the data field
///    InitialOverride* selects it;
///  - UpdateBlink (0x464410, GOTY :3067-3089): an active clip advances/ends first; sleeping
///    freezes the countdown; awake countdown--; at zero DoBlink/0x464230 (GOTY :3015-3050):
///    mBlinkCountdown = 400 + Rand(400) UNCONDITIONALLY, then the shooting / armed-mine guards
///    may return; EndBlink; nut-family second roll 1000 + Rand(1000); AttachBlinkAnim's
///    weighted Rand(10) clip pick (twitch 1, twice 6, thrice 3);
///  - UpdatePotato rise-complete (0x45fc70, GOTY :1178): armed sets 400 + Rand(4000).
///
/// The old handle-hash local Mt19937 stream is gone: every draw uses the host's shared board RNG
/// at the step tick. No actor, legacy or level id is consulted: the data block drives all.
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
    private readonly List<Clip> _clips = new();
    private readonly int _totalWeight;

    /// <param name="definition">Blink data from actors.json (countdown contract, optional clips).</param>
    public PlantBlinkState(BlinkDefinition definition)
    {
        _definition = definition ?? throw new ArgumentNullException(nameof(definition));
        foreach (var clip in definition.Clips)
        {
            if (string.IsNullOrWhiteSpace(clip.Animation) || clip.Weight <= 0)
                continue;
            _clips.Add(new Clip
            {
                Animation = clip.Animation,
                Frames = Math.Max(1, clip.Frames),
                Weight = clip.Weight,
            });
            _totalWeight += clip.Weight;
        }
    }

    /// <summary>Ticks until the next blink (100 Hz). Rolled from the shared board RNG by PlantBlinkRules.</summary>
    public int Countdown { get; set; }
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

    /// <summary>One 100 Hz tick of Plant::UpdateBlink plus the blink reanim's own one-shot progress.</summary>
    /// <param name="rng">The shared board RNG (never a private stream).</param>
    /// <param name="asleep">Plant::UpdateBlink returns before countdown-- while asleep.</param>
    /// <param name="blinkBlocked">DoBlink guards after its unconditional 400 + Rand(400) pre-roll:
    /// mShootingCounter != 0, or Potato Mine not in the armed state.</param>
    public void Step(Mt19937 rng, bool asleep = false, bool blinkBlocked = false)
    {
        if (rng is null)
            throw new ArgumentNullException(nameof(rng));
        if (Active)
        {
            ActiveElapsedTicks++;
            if (ActiveElapsedTicks >= ActiveDurationTicks)
                EndBlink();
        }
        if (asleep)
            return;
        if (Countdown > 0)
        {
            Countdown--;
            if (Countdown == 0)
                DoBlink(rng, blinkBlocked);
        }
    }

    /// <summary>
    /// Plant::DoBlink: the generic 400 + Rand(400) pre-roll always runs first, then the guards,
    /// then (nut family) 1000 + Rand(1000) and the weighted clip pick. Returns true when a blink
    /// clip started.
    /// </summary>
    private bool DoBlink(Mt19937 rng, bool blinkBlocked)
    {
        Countdown = DrawDelay(_definition.PreRollMinTicks, _definition.PreRollJitterTicks, rng);
        if (blinkBlocked)
            return false;
        EndBlink();
        // DoBlink 0x464230 / GOTY :3041 (nut family): mBlinkCountdown = 1000 + Rand(1000).
        if (_definition.RepeatDelayJitterTicks > 0 || _definition.RepeatDelayMinTicks > 0)
            Countdown = DrawDelay(_definition.RepeatDelayMinTicks, _definition.RepeatDelayJitterTicks, rng);
        if (_clips.Count == 0 || _totalWeight <= 0)
            return false;
        // r58: original AttachBlinkAnim 0x463f30. The default branch plays the single
        // anim_blink track WITHOUT a clip-selection random draw; pea-family attaches it to the
        // head reanim; only a declared ClipRoll consumes one shared bucket draw (nut family
        // Rand(10): twitch 1, twice 6, thrice 3; Three-peater Rand(3) heads).
        var rollRange = _definition.ClipRoll;
        var hit = 0;
        if (rollRange > 0)
            hit = rng.NextBelow(rollRange);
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
        chosen ??= rollRange > 0 ? _clips[^1] : _clips[0];
        Active = true;
        ActiveAnimation = chosen.Animation;
        ActiveFrames = chosen.Frames;
        ActiveElapsedTicks = 0;
        ActiveDurationTicks = DurationTicksFor(chosen.Frames);
        StartedBlinks++;
        return true;
    }

    private static int DrawDelay(int minTicks, int jitterTicks, Mt19937 rng)
    {
        var min = Math.Max(0, minTicks);
        return jitterTicks > 0 ? min + rng.NextBelow(jitterTicks) : min;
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

/// <summary>
/// Shared-RNG blink rules called by ActorSimulation (spawn / tick) and ProximityMineComponent
/// (armed). Keeps the original PlantInitialize / DoBlink / UpdateBlink token order in one place.
/// </summary>
public static class PlantBlinkRules
{
    /// <summary>Every in-play plant with a body reanim has a blink countdown (original PlantInitialize).</summary>
    public static bool Applies(ActorInstance actor) =>
        actor.IsPlant && PlantAnimationRates.HasBodyReanim(actor.Definition) && actor.Definition.Blink is not null;

    /// <summary>
    /// PlantInitialize 0x45db60 inside the body-reanim branch: the generic 400 + Rand(400)
    /// countdown. Runs right after the generic body-rate draw and BEFORE component OnSpawn
    /// (launch counters, fuse Foley). Previews never call this.
    /// </summary>
    public static void BeginPlantInitialize(ActorInstance actor, Mt19937 rng)
    {
        if (!Applies(actor) || actor.PlantBlink is not null)
            return;
        var definition = actor.Definition.Blink!;
        var state = new PlantBlinkState(definition)
        {
            Countdown = DrawDelay(definition.InitialDelayMinTicks, definition.InitialDelayJitterTicks, rng),
        };
        actor.PlantBlink = state;
    }

    /// <summary>
    /// PlantInitialize switch tail: data-declared initial countdown override (Wall-nut family
    /// 1000 + Rand(1000)). This is a second shared draw after the generic 400 + Rand(400).
    /// </summary>
    public static void CompletePlantInitialize(ActorInstance actor, Mt19937 rng)
    {
        if (actor.PlantBlink is not { } state)
            return;
        var definition = state.Definition;
        if (definition.InitialOverrideJitterTicks > 0 || definition.InitialOverrideMinTicks > 0)
            state.Countdown = DrawDelay(definition.InitialOverrideMinTicks, definition.InitialOverrideJitterTicks, rng);
    }

    /// <summary>UpdatePotato rise-complete (state ARMED): data-declared 400 + Rand(4000).</summary>
    public static void OnMineArmed(ActorInstance actor, Mt19937 rng)
    {
        if (actor.PlantBlink is not { } state)
            return;
        var definition = state.Definition;
        if (definition.ArmedDelayJitterTicks > 0 || definition.ArmedDelayMinTicks > 0)
            state.Countdown = DrawDelay(definition.ArmedDelayMinTicks, definition.ArmedDelayJitterTicks, rng);
    }

    /// <summary>
    /// One awake simulation tick: Plant::Animate calls AnimateNuts then UpdateBlink. The generic
    /// countdown + DoBlink draws happen here on the shared host RNG, exactly once per live
    /// non-preview plant per 100 Hz tick (headless and bound alike).
    /// </summary>
    public static void Tick(ActorInstance actor, IActorHost host)
    {
        if (actor.PlantBlink is not { } state)
            return;
        // v1.1.10 I,Zombie: Challenge::IZombieSetupPlant 4457 sets mBlinkCountdown=0 once.
        // Plant::UpdateBlink 3110-3116 only decrements/DoBlink while it is > 0, so the normal
        // Step below naturally does nothing for IZ plants (no blink, no RNG draw). The old
        // IZ early-return is gone: IZ is not a global animation freeze, and a future source
        // path that legitimately re-arms the countdown must still work.
        var blocked = actor.ShotActive ||
            (actor.GetComponent<ProximityMineComponent>() is not null && actor.State != ProximityMineComponent.StateArmed) ||
            // r116 3-2 Plant::DoBlink: NotOnGround() returns true for Squash RISING/FALLING/
            // DONE_FALLING. The unconditional 400+Rand(400) pre-roll still happens before
            // the guard in PlantBlinkState.Step, so only clip attachment is blocked.
            (actor.GetComponent<SquashComponent>() is not null && SquashComponent.IsNotOnGround(actor.State)) ||
            // r116 3-9 TallNut DoBlink 3034-3036: after the unconditional 400+Rand(400) pre-roll,
            // DoBlink returns early while anim_idle shows the most-damaged stage override
            // (CRACKED2): skip the 1000+Rand(1000) repeat re-roll and the weighted clip draw.
            BlinkBlockedByLastHealthStage(actor) ||
            // r144 Cactus: Plant::DoBlink 3025-3027 returns while mState is CACTUS_RISING/HIGH/
            // LOWERING. The unconditional 400+Rand(400) pre-roll has already run inside Step.
            (actor.Definition.HasComponent("cactus") && CactusComponent.IsBlinkBlockedState(actor.State)) ||
        // W4 P_32 MAGNET_SHROOM: Plant::DoBlink 3025-3027 returns for SUCKING / CHARGING.
        (actor.Definition.HasComponent("magnetShroom") && MagnetShroomComponent.IsBlinkBlockedState(actor.State)) ||
        // 1051 Plant.cpp 3052-3054 blocks those same shared mState values for GOLD_MAGNET.
        // (The original guard tests the state, not the seed type.)
        (actor.Definition.HasComponent("goldMagnet") && GoldMagnetComponent.IsBlinkBlockedState(actor.State)) ||
        // Plant::CobCannonFire 4510 sets mShootingCounter=206; DoBlink 3046 checks that
        // counter for every plant. Cob's firing state does not use Actor.ShotActive, so it
        // must be named explicitly here (existing active blink clips still finish normally).
        (actor.Definition.HasComponent("cobCannon") && actor.State == CobCannonComponent.StateFiring);
        state.Step(host.Rng, actor.Sleeping, blocked);
    }

    private static bool BlinkBlockedByLastHealthStage(ActorInstance actor)
    {
        if (actor.Definition.HealthStages is not { BlockBlinkInLastStage: true, Stages.Count: > 0 } stages)
            return false;
        // Stages are validated most-damaged first: Stages[0] is the last (CRACKED2) stage.
        return ReferenceEquals(stages.StageFor(actor.Health, actor.MaxHealth), stages.Stages[0]);
    }

    private static int DrawDelay(int minTicks, int jitterTicks, Mt19937 rng)
    {
        var min = Math.Max(0, minTicks);
        return jitterTicks > 0 ? min + rng.NextBelow(jitterTicks) : min;
    }
}
