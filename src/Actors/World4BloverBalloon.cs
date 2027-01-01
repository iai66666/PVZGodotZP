using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// W4 P_28 BLOVER (Plant.cpp 77/202-218/1613-1621/2519-2590/4259-4277/4300-4307;
/// Zombie.cpp 7065-7089/4267-4275). Blover is a NORMAL plant with no ordinary attack: its
/// only action is the 50-tick mDoSpecialCountdown -> DoSpecial -> BlowAwayFliers. The state
/// machine is data-driven from ActorDefinition.Blover and never reads an actor/legacy/level id.
/// </summary>
public sealed class BloverComponent : IActorComponent, IOnEatAttemptActorComponent
{
    // PlantState: STATE_NOTREADY = 0, STATE_DOINGSPECIAL = 2. The Blover switch in
    // PlantInitialize 202-218 does not change mState, so a fresh in-play plant is 0.
    public const int StateNotReady = 0;
    public const int StateDoingSpecial = 2;

    private readonly BloverDefinition _spec;
    private bool _specialDone;

    public BloverComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.Blover ?? throw new InvalidOperationException(
            $"{actor.Id} blover component has no blover data block");
    }

    public string Type => "blover";
    public BloverDefinition Spec => _spec;
    public bool SpecialDone => _specialDone;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _specialDone = false;
        actor.State = StateNotReady;
        // PlantInitialize 204: mDoSpecialCountdown = 50 (also for off-board plants; they never
        // run Plant::Update so the value is inert).
        actor.StateTimer = Math.Max(0, _spec.CountdownTicks);
        // PlantInitialize 149: mDisappearCountdown = 200 (shared with the generic squish timer).
        if (!actor.IsPreview)
            actor.SquishDisappearCountdown = Math.Max(0, _spec.DisappearTicks);
    }

    /// <summary>R71 REVIEW11-MECH-02: Plant.cpp 2519-2527 runs BEFORE the 2542-2543 sleep/squish/
    /// OnBungeeState gate. DOINGSPECIAL still decrements mDisappearCountdown (and dies below 0)
    /// while the plant is grabbed/lifted; ActorSimulation calls this pre-gate even when held.</summary>
    public void TickPreGate(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled) return;
        // Plant::UpdateAbilities 2519-2527: DOINGSPECIAL / mSquished decrements
        // mDisappearCountdown and Die()s below zero. The generic squish path in
        // ActorSimulation.Step already owns mSquished plants before component ticks.
        if (actor.State == StateDoingSpecial)
        {
            if (actor.Squished) return;
            actor.SquishDisappearCountdown--;
            if (actor.SquishDisappearCountdown < 0)
            {
                actor.RequestRemove();
                context.Report(ActorEventType.Died, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y);
                return;
            }
        }
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled) return;
        TickPreGate(actor, context);
        // 2542-2543: all UpdateAbilities after the pre-gate disappear countdown stop when
        // asleep/squished/OnBungeeState!=NOT_ON_BUNGEE. In particular mDoSpecialCountdown
        // (StateTimer -> UpdateBlover) must not run while held; the pre-gate above still does.
        if (actor.OnBungeeState != 0) return;
        // 2536-2538: the sleep/squish/on-bungee guards precede UpdateBlover and the timer tail.
        if (actor.Sleeping || actor.Squished) return;
        if (actor.StateTimer > 0)
        {
            actor.StateTimer--;
            if (actor.StateTimer == 0) DoSpecial(actor, context);
        }
    }

    /// <summary>Zombie::EatPlant 7065-7089: an eating zombie calls DoSpecial on every EatPlant
    /// attempt for a living Blover and returns before any bite damage. DoSpecial itself is
    /// gated by mState != DOINGSPECIAL (Plant.cpp 4302-4305).</summary>
    public void OnEatAttempt(ActorInstance plant, ActorInstance zombie, ActorContext context)
    {
        _ = zombie;
        DoSpecial(plant, context);
    }

    /// <summary>Plant::DoSpecial 4300-4307. First call sets STATE_DOINGSPECIAL and runs
    /// BlowAwayFliers exactly once. Repeat calls (timer reaches zero after an eat-trigger) are
    /// no-ops because the state is already DOINGSPECIAL.</summary>
    public void DoSpecial(ActorInstance actor, ActorContext context)
    {
        if (actor.State == StateDoingSpecial) return;
        actor.State = StateDoingSpecial;
        _specialDone = true;
        // Plant::BlowAwayFliers 4259-4277: walk the board zombie list in board order. Only a
        // living zombie in PHASE_BALLOON_FLYING is marked; popping balloons are excluded and
        // no other zombie type is affected. This is a state change, not damage or a kill.
        var zombies = context.Host.ZombieInstances;
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            if (zombie is null || !zombie.IsZombie || !zombie.IsAlive) continue;
            if (zombie.Flying && zombie.Phase != ActorPhase.BalloonPopping)
                zombie.BlowingAway = true;
        }
        // 4275 PlaySample(SOUND_BLOVER) - an AudioDirector direct sample cue (no Foley RNG).
        if (!string.IsNullOrEmpty(_spec.SoundCue)) context.Cue(_spec.SoundCue);
        // 4276 mBoard->mFogBlownCountDown = 4000, unconditionally (also on 4-10 without fog).
        context.Host.BloverBlowRequest(actor);
    }
}

/// <summary>
/// W4 Z_17 BALLOON_ZOMBIE. Phase machine (Zombie.cpp):
///   PHASE_BALLOON_FLYING  = 73 : mAltitude 25, IsFlying true, moves at mVelX (chilled x0.4),
///                               no eating (CheckIfPreyCaught 6861 IsFlying early return),
///                               only DAMAGES_FLYING reaches it (EffectedByDamage 8175-8180).
///   PHASE_BALLOON_POPPING = 74 : off-ground damage class only (8142-8155); no movement;
///                               the 28-frame anim_pop @24fps play-once-hold completes after 117
///                               ticks, then StartWalkAnim(0) -> PHASE_BALLOON_WALKING.
///   PHASE_BALLOON_WALKING = 75 : ordinary walker (anim_walk/_ground), can eat again.
///   PHASE_ZOMBIE_BURNED    = 2 : IsFlying charred branch: frozen 300 ticks, then DieWithLoot.
/// </summary>
public sealed class BalloonComponent : IActorComponent, IPreTickActorComponent, IPostIdleChoiceActorComponent
{
    public const int StateNormal = 0;    // PHASE_ZOMBIE_NORMAL (off-board preview keeps this)
    public const int StateBurned = 2;    // PHASE_ZOMBIE_BURNED
    public const int StateFlying = 73;   // PHASE_BALLOON_FLYING
    public const int StatePopping = 74;  // PHASE_BALLOON_POPPING
    public const int StateWalking = 75;  // PHASE_BALLOON_WALKING

    private readonly BalloonDefinition _spec;
    private float _xBeforeTick;

    public BalloonComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.Balloon ?? throw new InvalidOperationException(
            $"{actor.Id} balloon component has no balloon data block");
    }

    public string Type => "balloon";
    public BalloonDefinition Spec => _spec;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        // Zombie.cpp 647: the Balloon Initialize branch clears mVariant after the variant roll.
        actor.Variant = false;
        // 646: mFlyingHealth = 20 (set for on-board and off-board alike).
        actor.FlyingHealth = Math.Max(0, _spec.FlyingHealth);
        actor.FlyingMaxHealth = Math.Max(0, _spec.FlyingHealth);
        if (actor.IsPreview)
        {
            // IsOnBoard()==false: the branch sets only the flying health/rects; mZombiePhase
            // stays PHASE_ZOMBIE_NORMAL and mAltitude stays 0. The 8..10 fps rate draw happens
            // in AfterIdleChoice after LoadReanim's three idle rolls (Zombie.cpp 634-637).
            actor.State = StateNormal;
            return;
        }
        // 627-633: on-board branch: altitude 25, PHASE_BALLOON_FLYING, play anim_idle at the
        // mAnimRate that LoadReanim->StartWalkAnim(0)/PickRandomSpeed just computed.
        actor.State = StateFlying;
        actor.StateTimer = 0;
        actor.Altitude = _spec.Altitude;
        actor.Flying = true;
        actor.ComponentOwnsWalk = true;
        actor.ShadowAddsAltitude = true;
        actor.BalloonFlyingRateFps = actor.WalkRateFps;
        // Zombie::GetPosYBasedOnRow 7965-7969: ZOMBIE_BALLOON mPosY = ordinary row anchor - 30.
        // POGO has the same two-part contract (persistent RowYOffset for UpdateZombiePosition,
        // pre-applied once here after Initialize). Previews returned above and keep their slot Y.
        actor.RowYOffset = _spec.RowYOffset;
        actor.Y += _spec.RowYOffset;
    }

    /// <summary>ZombieInitialize 636: !IsOnBoard() --> aAnimRate = RandRangeFloat(8,10);
    /// SetAnimRate(aAnimRate). The draw must follow the three LoadReanim idle rolls.
    /// </summary>
    public void AfterIdleChoice(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsPreview) return;
        var span = MathF.Max(0f, _spec.OffBoardRateMax - _spec.OffBoardRateMin);
        var rate = _spec.OffBoardRateMin + (span > 0f ? (float)context.Rng.NextFloatRange(span) : 0f);
        actor.IdleRateFps = rate;
        actor.BalloonFlyingRateFps = rate;
    }

    /// <summary>Captures the logical X before this tick's movement. Zombie::Update writes
    /// mX=(int)mPosX at the END of the tick; UpdateZombiePosition 4271 tests that stale
    /// integer mX against 850 after adding 10 to mPosX, so the check uses the previous tick's X.</summary>
    public void PreTick(ActorInstance actor, ActorContext context)
    {
        _ = context;
        _xBeforeTick = actor.X;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        switch (actor.State)
        {
            case StateBurned:
                // 4302-4309 UpdateBurn: mPhaseCounter--; 0 -> DieWithLoot. ApplyBurn already
                // requested the one loot roll; DieWithLoot's RequestZombieLoot is sticky.
                if (actor.StateTimer > 0) actor.StateTimer--;
                if (actor.StateTimer <= 0) ActorSimulation.DieWithLoot(actor, context.Host);
                return;

            case StateFlying:
                if (actor.IceTrapTicks > 0) return; // IsImmobilizied skips UpdateActions
                MoveFlying(actor);
                ApplyBlowingAway(actor, context);
                break;

            case StatePopping:
                if (actor.IceTrapTicks > 0) return;
                // UpdateZombieFlyer 1677-1685 tests the anim_pop loopCount after the
                // Reanimation::Update at the end of the previous tick. PopTicks=117 is that
                // ceil(28*100/24) boundary; the completion tick switches to walking and then
                // UpdateZombiePosition walks/bleeds the blow-away in the SAME source tick.
                if (actor.StateTimer > 0) actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    EnterWalking(actor, context);
                    return;
                }
                // Popping: UpdateZombieWalking's _ground branch; the anim_pop frame range
                // 31..58 has a constant _ground transform (velocity 0) so X only changes by
                // the Blover push, if any.
                ApplyBlowingAway(actor, context);
                break;

            case StateWalking:
                ApplyBlowingAway(actor, context);
                break;
        }
        // Zombie::DrawShadow 9533/9545-9556: the shadow parameter gains mAltitude while
        // IsFlying() or HEIGHT_FALLING. StepFalling clears Falling once altitude reaches 0.
        actor.ShadowAddsAltitude = actor.Flying || actor.Falling;
    }

    /// <summary>Zombie::UpdateZombieWalking 4116-4130: PHASE_BALLOON_FLYING uses aSpeed=mVelX
    /// (x CHILLED_SPEED_FACTOR 0.4 when chilled) and mPosX -= aSpeed; mind control reverses.
    /// </summary>
    private static void MoveFlying(ActorInstance actor)
    {
        var speed = actor.Speed;
        if (actor.ChilledTicks > 0) speed *= actor.ChillSpeedFactor;
        var direction = ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f;
        actor.X -= speed * direction;
        actor.WalkDeltaX = -speed * direction;
    }

    /// <summary>Zombie::UpdateZombiePosition 4267-4275: after the walking update, mBlowingAway
    /// adds +10 to mPosX and DieWithLoot()s when the stale integer mX &gt; 850.</summary>
    private void ApplyBlowingAway(ActorInstance actor, ActorContext context)
    {
        if (!actor.BlowingAway) return;
        actor.X += _spec.BlowStepX;
        if (MathF.Truncate(_xBeforeTick) > _spec.BlowExitX)
            ActorSimulation.DieWithLoot(actor, context.Host);
    }

    /// <summary>Zombie::UpdateZombieFlyer 1679-1685: phase=PHASE_BALLOON_WALKING;
    /// StartWalkAnim(0) = PickRandomSpeed + Rand(2) + anim_walk with the _ground rate.
    /// The walker is released for the remainder of this tick (UpdateZombiePosition runs after
    /// UpdateActions in the source), so the first walking step and chew query happen now.</summary>
    private static void EnterWalking(ActorInstance actor, ActorContext context)
    {
        actor.State = StateWalking;
        actor.StateTimer = 0;
        actor.Flying = false;
        actor.Phase = ActorPhase.Walking;
        actor.ComponentOwnsWalk = false;
        actor.WalkHardCutPending = true; // StartWalkAnim(0): StartBlend is not called
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
        actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host);
        actor.ReleaseWalkPending = true;
    }
}
