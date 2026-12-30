using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r59 / R57-A04: Plant::SetSleeping (GOTY Plant.cpp:533-603; local EN FUN_0045e860,
/// ghidra_r21_plantall.txt:1222-1316) and the day-only nocturnal initialization call at
/// PlantInitialize (local 0x45db60 lines 868-876; GOTY Plant.cpp:187-188).
///
/// PlantInitialize order for an in-play plant:
///   body rate 10..15 -> generic blink 400 + Rand(400) -> [nocturnal AND day]
///   SetSleeping(true): sleep reanim animRate = RandRangeFloat(6,8), mAnimTime =
///   RandRangeFloat(0,0.9) -> component OnSpawn launch/first-sun counters -> switch tail
///   (rate/blink overrides, Puff/Sun position jitter). Both sleeps draws therefore sit
///   BEFORE the launch counter and before the jitter, on the same shared board RNG.
/// Night boards never call SetSleeping at PlantInitialize: no draw, no sleep state.
///
/// SetSleeping(true) creates the REANIM_SLEEPING (reanim/Z.reanim) instance at
/// (mX+50, mY+40) with data offsets (+12 X for Fume-shroom, -20 Y for Scaredy-shroom,
/// -12 Y for Gloom-shroom), captures the absolute origin then available (before the
/// Puff/Sun switch-tail position jitter), sets Sleeping and switches the body to
/// anim_sleep (preserving its rolled mAnimRate) or pins mAnimRate=1 when the body has
/// no sleep track. The sleep anim rate/start rolls and render origin are stored on
/// ActorInstance; presentation only reads them. SetSleeping(false) removes the sleep
/// animation and restores the idle clip; when the body rate is &lt; 2.0 fps (the
/// no-sleep-track fallback) it re-rolls RandRangeFloat(10,15) on the shared RNG.
/// A sleeping plant remains damageable/eatable; hits and eating do not call
/// SetSleeping. Sleeping Hypno-shroom is eaten normally (no charm); sleeping
/// Ice-shroom/Doom-shroom do not trigger. Die/RemoveEffects drops the sleep anim
/// without a draw; shoveling is a plain removal. StageIsNight is a board property:
/// the runtime stage never toggles on a tick, so nothing wakes automatically.
/// Coffee Bean (dataOnly, not in this build's playable pool) is the source wake input:
/// it would set mWakeUpCounter=100 and call SetSleeping(false) when it reaches zero;
/// WakeUp/SetSleeping below are the generic terminal operation for that path.
/// No actor, legacy or level id is consulted: everything comes from ActorDefinition.Nocturnal
/// and ActorDefinition.PlantSleep data.
/// </summary>
public static class PlantSleepRules
{
    /// <summary>Original Plant::IsNocturnal is data now: the flag on the plant definition.</summary>
    public static bool IsNocturnal(ActorDefinition? definition) =>
        definition is { Kind: ActorKind.Plant, Nocturnal: true };

    /// <summary>
    /// PlantInitialize's day check (GOTY 187-188): called after the body-rate and generic
    /// blink draws and before component OnSpawn. Previews are seed packets, not Plant
    /// objects, and night boards never enter SetSleeping. In-play only.
    /// </summary>
    public static void BeginPlantInitialize(ActorInstance actor, IActorHost host)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(host);
        if (actor.IsPreview || !IsNocturnal(actor.Definition) || host.IsNight)
            return;
        SetSleeping(actor, true, host.Rng, inPlay: true);
    }

    /// <summary>Terminal SetSleeping(false) with the shared host RNG (wake roll when applicable).</summary>
    public static bool WakeUp(ActorInstance actor, IActorHost host) =>
        SetSleeping(actor, false, host);

    /// <summary>
    /// v1.1.0 S19: Board::FreezeEffectsForCutscene (1051 Board.cpp 1252-1274) REANIM_SLEEPING
    /// branch. freeze: mAnimRate = 0 (the Zzz overlay stays visible at its current frame,
    /// SleepReanimFrozen); unfreeze: mAnimRate = RandRangeFloat(6,8) — one shared-RNG draw
    /// equivalent to 6 + NextFloatRange(2) — for every live sleeping reanimation. Returns true
    /// when the actor owns such a reanimation (matching the source only when Sleeping, rate > 0
    /// and a data SleepReanim exist; otherwise no RNG is consumed).
    /// </summary>
    public static bool SetSleepReanimFrozen(ActorInstance actor, bool frozen, Mt19937? rng = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (!actor.IsPlant || actor.IsPreview || !actor.IsAlive || !actor.Sleeping)
            return false;
        if (actor.SleepAnimationRateFps <= 0f ||
            string.IsNullOrWhiteSpace(actor.Definition.PlantSleep?.SleepReanim))
            return false;
        if (frozen)
        {
            actor.SleepReanimFrozen = true;
            return true;
        }
        if (rng is null)
            return false;
        actor.SleepAnimationRateFps = 6f + (float)rng.NextFloatRange(2.0);
        actor.SleepReanimFrozen = false;
        return true;
    }

    /// <summary>Plant::SetSleeping(bool) using the host's shared board RNG.</summary>
    public static bool SetSleeping(ActorInstance actor, bool asleep, IActorHost host)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(host);
        return SetSleeping(actor, asleep, host.Rng, inPlay: !actor.IsPreview);
    }

    /// <summary>
    /// Plant::SetSleeping(bool). Returns false when the state already matches or the
    /// plant is dead (original guard mIsAsleep == target || NotOnGround()), so repeated
    /// calls never draw. Sleeping always consumes two floats: sleep reanim rate then
    /// start time. Waking consumes RandRangeFloat(10,15) only when the body was pinned
    /// below 2.0 fps by the no-sleep-track fallback and the plant is in play.
    /// </summary>
    public static bool SetSleeping(ActorInstance actor, bool asleep, Mt19937 rng, bool inPlay = true)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(rng);
        if (actor.Sleeping == asleep || !actor.IsAlive || !IsNocturnal(actor.Definition) ||
            actor.Definition.PlantSleep is not { } sleep)
            return false;

        actor.Sleeping = asleep;
        if (asleep)
        {
            var rateMin = MathF.Max(0f, sleep.ReanimRateMinFps);
            var rateMax = MathF.Max(rateMin, sleep.ReanimRateMaxFps);
            var startMin = sleep.ReanimStartTimeMin;
            var startMax = MathF.Max(startMin, sleep.ReanimStartTimeMax);
            actor.SleepAnimationRateFps = rateMin + (float)rng.NextFloatRange(rateMax - rateMin);
            actor.SleepAnimationStartTime = startMin + (float)rng.NextFloatRange(startMax - startMin);
            // AddReanimation(mX + offsetX, mY + offsetY, mRenderOrder + 2) happens before the
            // PlantInitialize switch tail (Puff/Sun jitter) changes mX/mY. Capture the
            // absolute position now; PlantActor converts it relative to the final State.X/Y.
            actor.SleepReanimX = actor.X + sleep.ReanimOffsetX;
            actor.SleepReanimY = actor.Y + sleep.ReanimOffsetY;
            if (PlantAnimationRates.HasBodyReanim(actor.Definition) && !sleep.HasSleepTrack)
            {
                // SetSleeping else branch: the body has no anim_sleep, so mAnimRate = 1.0.
                actor.BodyAnimationRateFps = sleep.NoSleepTrackRateFps;
            }
            // SetSleeping(true) calls EndBlink: drop an active blink clip. UpdateBlink's
            // asleep early return keeps mBlinkCountdown frozen during the sleep.
            actor.PlantBlink?.EndBlink();
        }
        else
        {
            actor.SleepAnimationRateFps = 0f;
            actor.SleepAnimationStartTime = 0f;
            actor.SleepReanimX = 0f;
            actor.SleepReanimY = 0f;
            if (PlantAnimationRates.HasBodyReanim(actor.Definition) && inPlay &&
                actor.BodyAnimationRateFps < sleep.WakeRateThresholdFps)
            {
                // GOTY Plant.cpp:600-601: if (mAnimRate < 2.0f && IsInPlay()) mAnimRate = RandRangeFloat(10,15).
                var min = MathF.Max(0f, sleep.WakeRateMinFps);
                var max = MathF.Max(min, sleep.WakeRateMaxFps);
                var fps = min + (float)rng.NextFloatRange(max - min);
                actor.BodyAnimationRateFps = fps;
                var entry = PlantAnimationRates.FindStateEntry(actor, actor.State);
                if (PlantAnimationRates.UsesStateRange(entry))
                {
                    actor.StateAnimationRateState = actor.State;
                    actor.StateAnimationRateFps = fps;
                }
            }
        }
        return true;
    }

    // ------------------------------------------------------------ v1.0.6 wake-up bounce
    // Plant::UpdateReanim (PvZ-Portable Lawn/Plant.cpp 2784-2789; GOTY/1.0.0.1051
    // Plant::UpdateReanim) after the draw offsets and before aBodyReanim->Update():
    //   if (mWakeUpCounter > 0) {
    //       aScaleFactor = AnimateCurveFloat(70, 0, mWakeUpCounter, 1.0f, 0.8f,
    //                                        CURVE_EASE_SIN_WAVE);
    //       aScaleY *= aScaleFactor;
    //       aOffsetY += 80.0f - 80.0f * aScaleFactor;
    //   }
    // ... aBodyReanim->SetPosition(aOffsetX, aOffsetY); aBodyReanim->OverrideScale(aScaleX, aScaleY).
    // PvzpCurveEvaluate(CURVE_EASE_SIN_WAVE) = sin(2*PI*PvzpCurveS(t)), PvzpCurveS(t)=3t^2-2t^3,
    // t=(counter-70)/(0-70). Counter 100..71 (t<=0) is clamped to 1.0, so Coffee Bean's
    // DoSpecial WakeUpCounter=100 has 30 quiet ticks before the bounce: 70..1 runs
    // 1.0 -> 0.8 (counter ~47) -> 1.0 (35) -> 1.2 (~23) -> 1.0, with the origin pushed
    // down by 80-80*factor so the point 80 px below the reanim origin stays anchored.
    // The plant is still mIsAsleep for the whole bounce: SetSleeping(false) only happens
    // when the decremented counter reaches 0 (same tick the bounce disappears).
    // Pure presentation math: it never draws RNG and never changes the logical position.

    /// <summary>First mWakeUpCounter value at which AnimateCurveFloat no longer clamps to 1.0.</summary>
    public const int WakeUpBounceStartCounter = 70;

    /// <summary>Original aScaleY multiplier for this mWakeUpCounter (1.0 outside 70..1).</summary>
    public static float WakeUpBounceScaleFactor(int wakeUpCounter)
    {
        if (wakeUpCounter <= 0 || wakeUpCounter >= WakeUpBounceStartCounter)
            return 1f;
        var t = (wakeUpCounter - (float)WakeUpBounceStartCounter) / -WakeUpBounceStartCounter;
        var s = 3f * t * t - 2f * t * t * t;
        var warped = MathF.Sin(2f * MathF.PI * s);
        return (0.8f - 1f) * warped + 1f;
    }

    /// <summary>Original aOffsetY delta 80 - 80*aScaleFactor for this mWakeUpCounter.</summary>
    public static float WakeUpBounceOffsetY(int wakeUpCounter) =>
        80f - 80f * WakeUpBounceScaleFactor(wakeUpCounter);
}
