using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-8 Z_15 DOLPHIN_RIDER_ZOMBIE state machine. Source: PvZ-Portable Zombie.cpp
/// UpdateZombieDolphinRider 1817-1936, Initialize 402-412, UpdateZombiePool 3267-3283,
/// UpdateZombieWalking 4120-4154, PickRandomSpeed 1213-1217, UpdateZombiePosition 4258-4289,
/// CheckIfPreyCaught 6824-6864 (all dolphin phases except WALKING_IN_POOL return immediately),
/// GetDrawPos 6028-6093, EffectedByDamage 8142-8156, PlayDeathAnim 8918-8922.
///
/// Component order: this component is listed BEFORE the walker so its Tick runs first.
///   OnSpawn: WalkerComponent.OnSpawn then performs the two generic .23..37 PickRandomSpeed
///            draws + Rand(2), as original LoadReanim/StartWalkAnim before the type branch.
///   AfterSpawn: the Dolphin type branch (Zombie.cpp 402-414) sets the .89..91 overrides,
///            anim_walkdolphin, and performs the THIRD PickRandomSpeed draw.
///   Walking (with dolphin): component owns the anim_walkdolphin _ground gait; cannot eat.
///   IntoPool / Riding / InJump: component owns motion + cursor; walker returns early.
///   WalkingInPool: component releases ownership (ComponentOwnsWalk=false) to the ordinary
///            walker with WalkOverride=null (Definition.Walk = anim_swim _ground), ChewBlocked=false;
///            the walker's TryGetPlantTarget sees the landed attack rect override (30,30).
///   WalkingWithoutDolphin: walker owns the anim_walk gait with WalkOverride=WalkWithout and
///            ChewBlocked=true; the component still runs the OUT_OF_POOL altitude rise.
/// No actor / legacy / level id is inspected; every number comes from actors.json's
/// dolphinRider definition and component parameters.
/// </summary>
public sealed class DolphinRiderComponent : IPostSpawnActorComponent
{
    private readonly DolphinRiderDefinition _spec;

    public DolphinRiderComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.DolphinRider ?? throw new InvalidOperationException($"{actor.Id} has a dolphinrider component but no dolphinRider contract");
    }

    public string Type => "dolphinrider";
    public DolphinRiderDefinition Spec => _spec;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.DolphinPhase = DolphinRiderPhase.Walking;
        actor.InPool = false;
        actor.ComponentOwnsWalk = true;
        actor.Altitude = 0f;
        actor.DolphinJumpCounter = 0;
        actor.DolphinAnimTime = 0f;
        actor.DolphinAnimLastTime = -1f;
        actor.DolphinAnimRateFps = 0f;
        actor.DolphinAnimFrameCount = 0;
        actor.DolphinAnimLoop = false;
        actor.DolphinAnimFinished = false;
        actor.DolphinLoopCount = 0;
        actor.HasAttackRectOverride = false;
        actor.AttackLeftOverride = 0f;
        actor.AttackWidthOverride = 0f;
        actor.ChewBlocked = true;
        // Zombie::Initialize ZOMBIE_DOLPHIN_RIDER 402-412: mVariant = false.
        actor.Variant = false;
        // r139: DO NOT set the .89..91 overrides here. WalkerComponent.OnSpawn still has to run
        // the generic Initialize sequence: first + LoadReanim/StartWalkAnim second PickRandomSpeed
        // in the ordinary .23..37 range and its Rand(2). The Dolphin type branch (anim_walkdolphin
        // + third PickRandomSpeed .89..91) is completed in AfterSpawn below.
    }

    void IPostSpawnActorComponent.AfterSpawn(ActorInstance actor, ActorContext context)
    {
        // Zombie.cpp 402-414: type branch runs after LoadReanim's generic StartWalkAnim.
        // Previews/off-board skip PlayZombieReanim and the third PickRandomSpeed.
        if (actor.IsPreview)
            return;
        actor.WalkSpeedMinOverride = _spec.WalkSpeedMin;
        actor.WalkSpeedMaxOverride = _spec.WalkSpeedMax;
        actor.WalkVariantRollDisabled = true;
        actor.WalkOverride = _spec.WalkDolphin;
        actor.WalkAnimation = _spec.WalkDolphin.Animation;
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkHardCutPending = true;
        if (actor.GetComponent<WalkerComponent>() is { } walker)
            walker.RerollSpeed(actor, context.Host); // the third PickRandomSpeed (.89..91)
        else
            actor.Speed = _spec.WalkSpeedMin + (float)context.Rng.NextFloatRange(_spec.WalkSpeedMax - _spec.WalkSpeedMin);
        actor.WalkRateFps = _spec.WalkDolphin.AnimRateFps(actor.Speed, actor.WalkAnimation);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;
        if (actor.IceTrapTicks > 0)
            return; // IsImmobilizied: UpdatePlaying skips UpdateActions/UpdateZombiePosition
        var phase = actor.DolphinPhase;
        // UpdateActions -> UpdateZombiePool 3267-3283: OUT_OF_POOL altitude +1 per tick
        // (Snorkel is the only +2 type).  It runs before UpdateZombieDolphinRider.
        if (actor.InPool && phase is DolphinRiderPhase.Walking or DolphinRiderPhase.WalkingInPool or DolphinRiderPhase.WalkingWithoutDolphin)
        {
            if (actor.Altitude < 0f)
            {
                actor.Altitude += _spec.OutOfPoolAltitudeStep;
                if (actor.Altitude >= 0f)
                {
                    actor.Altitude = 0f;
                    actor.InPool = false;
                }
            }
        }

        // r118 residual-b B-09 / r122: Zombie.cpp 1819-1820 UpdateZombieDolphinRider returns at
        // once while IsTangleKelpTarget(). That early return skips only the DOLPHIN phase logic
        // (exit/jump transitions). Source UpdateZombiePosition -> UpdateZombieWalking and the
        // unconditional UpdateReanim run in the same tick, so the grabbed dolphin keeps its
        // current clipping/movement: RIDING uses aSpeed=mVelX (chill-scaled), WALKING (with
        // dolphin, e.g. grabbed during OUT_OF_POOL rise) advances the anim_walkdolphin _ground
        // gait. WalkingInPool/WalkingWithoutDolphin are moved by the generic WalkerComponent.
        if (actor.IsTangleKelpTarget)
        {
            if (phase == DolphinRiderPhase.Riding)
            {
                AdvanceClip(actor);
                MoveRiding(actor);
            }
            else if (phase == DolphinRiderPhase.Walking)
            {
                AdvanceGait(actor, _spec.WalkDolphin);
            }
            return;
        }

        switch (phase)
        {
            case DolphinRiderPhase.Walking:
                TickWalking(actor, context);
                break;
            case DolphinRiderPhase.IntoPool:
                TickIntoPool(actor, context);
                break;
            case DolphinRiderPhase.Riding:
                TickRiding(actor, context);
                break;
            case DolphinRiderPhase.InJump:
                TickInJump(actor, context);
                break;
            case DolphinRiderPhase.WalkingInPool:
                TickWalkingInPool(actor, context);
                break;
            case DolphinRiderPhase.WalkingWithoutDolphin:
                // The ordinary walker moves/eats nothing (ChewBlocked); OUT_OF_POOL already rose.
                break;
        }
    }

    /// <summary>PHASE_DOLPHIN_WALKING (with dolphin, on land or rising OUT_OF_POOL).</summary>
    private void TickWalking(ActorInstance actor, ActorContext context)
    {
        // The first Tick happens after WalkerComponent.OnSpawn set WalkAnimation=Definition.Walk;
        // Initialize played anim_walkdolphin instead -> switch the shared walker contract over.
        if (!ReferenceEquals(actor.WalkOverride, _spec.WalkDolphin) ||
            !string.Equals(actor.WalkAnimation, _spec.WalkDolphin.Animation, StringComparison.OrdinalIgnoreCase))
        {
            actor.WalkOverride = _spec.WalkDolphin;
            actor.WalkAnimation = _spec.WalkDolphin.Animation;
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkHardCutPending = true;
            actor.WalkDeltaX = 0f;
            actor.WalkRateFps = _spec.WalkDolphin.AnimRateFps(actor.Speed, actor.WalkAnimation);
        }

        // 1823-1830: PHASE_DOLPHIN_WALKING && !IsWalkingBackwards() && mX > 700 && mX <= 720.
        var ix = (int)MathF.Truncate(actor.X);
        if (!actor.MindControlled && ix > _spec.EnterPoolMinX && ix <= _spec.EnterPoolMaxX)
        {
            actor.DolphinPhase = DolphinRiderPhase.IntoPool;
            actor.Phase = ActorPhase.DolphinIntoPool;
            actor.ComponentOwnsWalk = true;
            actor.WalkDeltaX = 0f;
            BeginClip(actor, _spec.JumpInPoolAnimation, _spec.JumpInPoolFrames, _spec.JumpInPoolRateFps, false);
            // r139: INTO_POOL is NOT an mVelX branch. UpdateZombieWalking uses anim_jumpinpool's
            // _ground track, whose decoded x is constant (1.5 across frames 93..137) -> 0 px/tick.
            // The old MoveConstant here and in TickIntoPool slid the actor ~250 px during the
            // 2.8-second dive. Keep WalkDeltaX 0; only the one-shot -70 mount shift at completion.
            actor.WalkDeltaX = 0f;
            AdvanceClip(actor);
            return;
        }

        // UpdateZombieWalking: WALKING is not one of the mVelX branches; the body reanim has a
        // _ground track -> ground-driven gait (4134-4145).
        AdvanceGait(actor, _spec.WalkDolphin);
    }

    private void TickIntoPool(ActorInstance actor, ActorContext context)
    {
        // 1833-1849: timed event 0.56 -> REANIM_SPLASH stand-in (pool_splash particle) +
        // PLANTING_POOL particle at (mX-46, mY+115) + FOLEY_ZOMBIE_ENTERING_WATER.
        if (ShouldTrigger(actor, _spec.JumpInPoolSplashTime))
        {
            // r118 residual-b B-01: Zombie.cpp 1836 REANIM_SPLASH at (mX-83, mY+73), scale 1.2x0.8.
            context.Splash(actor.X + _spec.JumpInPoolSplashOffsetX, actor.Y + _spec.JumpInPoolSplashOffsetY,
                ActorRenderOrderRules.ZombieEffectZ(actor), _spec.JumpInPoolSplashScaleX, _spec.JumpInPoolSplashScaleY);
            if (_spec.JumpInPoolSplashParticle.Length > 0)
                context.ReportParticle(_spec.JumpInPoolSplashParticle, actor.X + _spec.JumpInPoolParticleOffsetX,
                    actor.Y + _spec.JumpInPoolParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
            if (_spec.JumpInPoolSplashCue.Length > 0)
                context.Cue(_spec.JumpInPoolSplashCue);
        }

        if (actor.DolphinAnimFinished)
        {
            // loopCount > 0: mPosX -= 70; RIDING; mInPool=true; attack rect (-29,0,70,115); anim_ride.
            actor.X += _spec.MountShiftX;
            actor.DolphinPhase = DolphinRiderPhase.Riding;
            actor.Phase = ActorPhase.DolphinRiding;
            actor.InPool = true;
            actor.Altitude = 0f;
            actor.SetAttackRectOverride(_spec.RideAttackLeft, _spec.RideAttackWidth);
            BeginClip(actor, _spec.RideAnimation, _spec.RideFrames, _spec.RideRateFps, true);
            AdvanceClip(actor);
            // Same tick UpdateZombieWalking: RIDING uses mVelX * chill (4120-4128).
            MoveRiding(actor);
            return;
        }

        // Still INTO_POOL: _ground track velocity is zero (source UpdateZombieWalking falls
        // into the _ground branch, not the mVelX branch). No horizontal motion during the dive.
        actor.WalkDeltaX = 0f;
        AdvanceClip(actor);
    }

    private void TickRiding(ActorInstance actor, ActorContext context)
    {
        // 1853-1863: mX <= 10 -> altitude=-40, OUT_OF_POOL, WALKING, PoolSplash(false),
        // anim_walkdolphin, PickRandomSpeed (.89..91).
        var ix = (int)MathF.Truncate(actor.X);
        if (ix <= _spec.RideExitMaxX)
        {
            actor.Altitude = _spec.ExitAltitude;
            actor.InPool = true;
            actor.DolphinPhase = DolphinRiderPhase.Walking;
            actor.Phase = ActorPhase.Walking;
            PoolSplash(actor, context, false);
            RollSpeed(actor, context, _spec.WalkSpeedMin, _spec.WalkSpeedMax);
            actor.WalkOverride = _spec.WalkDolphin;
            actor.WalkAnimation = _spec.WalkDolphin.Animation;
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
            actor.WalkHardCutPending = true;
            actor.WalkRateFps = _spec.WalkDolphin.AnimRateFps(actor.Speed, actor.WalkAnimation);
            AdvanceGait(actor, _spec.WalkDolphin);
            return;
        }

        // 1865-1878: mHasHead && !IsTanglekelpTarget() && FindPlantTarget(ATTACKTYPE_VAULT).
        if (!actor.HeadDropped && !actor.IsTangleKelpTarget &&
            context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Vault, out _))
        {
            if (_spec.JumpCue.Length > 0) context.Cue(_spec.JumpCue);
            if (_spec.JumpSplashCue.Length > 0) context.Cue("plant_water");
            actor.Speed = _spec.JumpSpeed;
            actor.DolphinPhase = DolphinRiderPhase.InJump;
            actor.Phase = ActorPhase.DolphinInJump;
            actor.DolphinJumpCounter = _spec.JumpTicks;
            BeginClip(actor, _spec.JumpAnimation, _spec.JumpFrames, _spec.JumpRateFps, false);
            // Same tick UpdateZombieWalking: IN_JUMP uses aSpeed=mVelX (no chill) 4129-4133.
            MoveConstant(actor, actor.Speed);
            AdvanceClip(actor);
            return;
        }

        AdvanceClip(actor);
        MoveRiding(actor);
    }

    private void TickInJump(ActorInstance actor, ActorContext context)
    {
        // 4347-4350 mPhaseCounter-- happens before UpdateActions; 1883 altitude curve.
        if (actor.DolphinJumpCounter > 0)
            actor.DolphinJumpCounter--;
        var t = _spec.JumpTicks <= 0 ? 1f : (float)(_spec.JumpTicks - actor.DolphinJumpCounter) / _spec.JumpTicks;
        actor.Altitude = Math.Clamp(t, 0f, 1f) * _spec.JumpAltitudeMax;

        var hit049 = false;
        var jumpEnds = false;
        // r116 3-9: Zombie.cpp 1886-1899. At ShouldTriggerTimedEvent(0.30) the vault target is
        // re-found: a TallNut ends the jump with FOLEY_BONK + PARTICLE_TALL_NUT_BLOCK at
        // plant+(60,-20) z+1, mPosX = plant.mX + 25, mAltitude = 30 and HEIGHT_FALLING; the
        // common aJumpEnds tail is the ordinary landing rects + WALKING_IN_POOL +
        // StartWalkAnim(0) (speed .23...37, Rand(2), anim_swim). Falling is cleared by the
        // simulation's UpdateZombieFalling step after 30 ticks; the walker cannot eat while it runs.
        if (context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Vault, out var blockTarget) &&
            TallNutComponent.From(blockTarget.Definition) is { } blocker &&
            ShouldTrigger(actor, blocker.DolphinBlockTime))
        {
            if (blocker.BonkCue.Length > 0)
                context.Cue(blocker.BonkCue);
            if (blocker.BlockParticle.Length > 0)
                context.ReportParticle(blocker.BlockParticle, blockTarget.X + blocker.BlockParticleOffsetX,
                    blockTarget.Y + blocker.BlockParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
            Land(actor, context);
            actor.X = blockTarget.X + blocker.DolphinBlockOffsetX;
            actor.Altitude = blocker.DolphinBlockAltitude;
            actor.Falling = true;
            return;
        }
        else if (ShouldTrigger(actor, _spec.JumpSplashTime))
        {
            hit049 = true;
            // 1900-1907: REANIM_SPLASH stand-in + PLANTING_POOL at (mX-26,mY+115) +
            // FOLEY_ZOMBIE_ENTERING_WATER; mVelX=0.
            context.Splash(actor.X + _spec.JumpSplashOffsetX, actor.Y + _spec.JumpSplashOffsetY,
                ActorRenderOrderRules.ZombieEffectZ(actor), _spec.JumpSplashScaleX, _spec.JumpSplashScaleY);
            if (_spec.JumpSplashParticle.Length > 0)
                context.ReportParticle(_spec.JumpSplashParticle, actor.X + _spec.JumpParticleOffsetX,
                    actor.Y + _spec.JumpParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
            if (_spec.JumpSplashCue.Length > 0)
                context.Cue(_spec.JumpSplashCue);
            actor.Speed = 0f;
        }
        else if (actor.DolphinAnimFinished)
        {
            jumpEnds = true;
            actor.X -= _spec.LandShiftX;
            actor.Altitude = 0f;
        }

        if (jumpEnds)
        {
            Land(actor, context);
            return;
        }

        _ = hit049;
        // IN_JUMP movement: UpdateZombieWalking branch 4129-4133 aSpeed=mVelX, no chill.
        MoveConstant(actor, actor.Speed);
        AdvanceClip(actor);
    }

    /// <summary>1915-1921: attack (30,0,30,115), body (20,0,42,115), WALKING_IN_POOL, StartWalkAnim(0).</summary>
    private void Land(ActorInstance actor, ActorContext context)
    {
        actor.SetAttackRectOverride(_spec.LandAttackLeft, _spec.LandAttackWidth);
        actor.SetBodySpanOverride(_spec.LandBodyLeft, _spec.LandBodyWidth);
        actor.DolphinPhase = DolphinRiderPhase.WalkingInPool;
        actor.Phase = ActorPhase.Walking;
        actor.ComponentOwnsWalk = false;
        actor.ChewBlocked = false;
        actor.WalkOverride = null; // Definition.Walk = anim_swim _ground definition
        // StartWalkAnim(0): PickRandomSpeed (WALKING_IN_POOL falls to the ordinary .23..37
        // default range); PlayZombieReanim sees mInPool && TrackExists(anim_swim) -> anim_swim.
        // That branch returns before the generic Rand(2); r139 removed the bogus extra draw.
        actor.WalkSpeedMinOverride = null;
        actor.WalkSpeedMaxOverride = null;
        RollSpeed(actor, context, _spec.PoolWalkSpeedMin, _spec.PoolWalkSpeedMax);
        actor.WalkAnimation = _spec.LandWalkAnimation;
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
        actor.WalkRateFps = actor.ActiveWalk?.AnimRateFps(actor.Speed, actor.WalkAnimation) ?? 0f;
        actor.WalkHardCutPending = true;
        actor.AttackCooldown = 0;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
        _ = context;
    }

    /// <summary>PHASE_DOLPHIN_WALKING_IN_POOL: walker owns movement/eating; component only checks the exit.</summary>
    private void TickWalkingInPool(ActorInstance actor, ActorContext context)
    {
        var ix = (int)MathF.Truncate(actor.X);
        var backwards = actor.MindControlled;
        if ((!backwards && ix <= _spec.WalkExitMaxX) || (backwards && ix > _spec.WalkExitBackwardsMinX))
        {
            // 1925-1934: altitude=-40, OUT_OF_POOL, WALKING_WITHOUT_DOLPHIN, PoolSplash(false),
            // anim_walk, PickRandomSpeed (.89..91).
            actor.Altitude = _spec.ExitAltitude;
            actor.InPool = true;
            actor.DolphinPhase = DolphinRiderPhase.WalkingWithoutDolphin;
            actor.Phase = ActorPhase.Walking;
            actor.ComponentOwnsWalk = false;
            actor.ChewBlocked = true;
            PoolSplash(actor, context, false);
            RollSpeed(actor, context, _spec.WalkSpeedMin, _spec.WalkSpeedMax);
            actor.WalkSpeedMinOverride = _spec.WalkSpeedMin;
            actor.WalkSpeedMaxOverride = _spec.WalkSpeedMax;
            actor.WalkOverride = _spec.WalkWithout;
            actor.WalkAnimation = _spec.WalkWithout.Animation;
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
            actor.WalkRateFps = _spec.WalkWithout.AnimRateFps(actor.Speed, actor.WalkAnimation);
            actor.WalkHardCutPending = true;
            actor.AttackCooldown = 0;
            actor.EatAnimTime = 0f;
            actor.EatAnimLastTime = -1f;
        }
    }

    /// <summary>PoolSplash(false) 6904-6925: REANIM_SPLASH at (mX+23,mY+78) (pool_splash particle
    /// stand-in, the installed Splash asset is absent) + PLANTING_POOL at (mX+60,mY+120) + FOLEY_PLANT_WATER.
    /// Note the phase tested at 6908 (SNORKEL_WALKING_IN_POOL) can never be true for Z_15.</summary>
    private void PoolSplash(ActorInstance actor, ActorContext context, bool intoPool)
    {
        _ = intoPool;
        // r118 residual-b B-01: Zombie.cpp 6914-6915 AddReanimation(REANIM_SPLASH) at (mX+23,mY+78)
        // OverrideScale(.8,.8) + PLANTING_POOL at (mX+60,mY+120) + FOLEY_PLANT_WATER.
        context.Splash(actor.X + _spec.ExitSplashOffsetX, actor.Y + _spec.ExitSplashOffsetY,
            ActorRenderOrderRules.ZombieEffectZ(actor), _spec.ExitSplashScaleX, _spec.ExitSplashScaleY);
        if (_spec.ExitSplashParticle.Length > 0)
            context.ReportParticle(_spec.ExitSplashParticle, actor.X + _spec.ExitSplashParticleOffsetX,
                actor.Y + _spec.ExitSplashParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
        if (_spec.ExitCue.Length > 0)
            context.Cue(_spec.ExitCue);
    }

    private static void RollSpeed(ActorInstance actor, ActorContext context, float min, float max)
    {
        actor.Speed = max > min ? min + (float)context.Rng.NextFloatRange(max - min) : min;
    }

    /// <summary>UpdateZombieWalking mVelX branches for the component-owned phases.</summary>
    private static void MoveConstant(ActorInstance actor, float speed)
    {
        var delta = actor.MindControlled ? speed : -speed;
        actor.X += delta;
        actor.WalkDeltaX = delta;
    }

    /// <summary>RIDING: aSpeed=mVelX (chilled * CHILLED_SPEED_FACTOR .4 via actor.ChillSpeedFactor).</summary>
    private static void MoveRiding(ActorInstance actor)
    {
        var speed = actor.ChilledTicks > 0 ? actor.Speed * actor.ChillSpeedFactor : actor.Speed;
        var delta = actor.MindControlled ? speed : -speed;
        actor.X += delta;
        actor.WalkDeltaX = delta;
    }

    /// <summary>WalkerComponent.AdvanceGait clone for the anim_walkdolphin _ground track:
    /// UpdateAnimSpeed mVelX*(frameCount/distance)*47/scale, chilled halves the anim rate;
    /// each tick moves by -(ground[after]-ground[before])*rate*.01 and the loop cursor
    /// advances rate*.01*(span/frameCount) over span=FrameCount-1 intervals (REANIM_LOOP).</summary>
    private static void AdvanceGait(ActorInstance actor, WalkDefinition walk)
    {
        var chilled = actor.ChilledTicks > 0;
        var rate = walk.AnimRateFps(actor.Speed, actor.WalkAnimation) * (chilled ? 0.5f : 1f);
        actor.WalkRateFps = rate;
        var ground = walk.GroundFor(actor.WalkAnimation);
        var span = walk.FrameCount - 1f;
        if (rate > 0f && span > 0f && ground.Count >= walk.FrameCount)
        {
            var frame = Math.Clamp(actor.WalkFrame, 0, walk.FrameCount - 2);
            var deltaX = -(ground[frame + 1] - ground[frame]) * walk.PixelsPerUnit * (rate / 100f);
            var direction = actor.MindControlled ? -1f : 1f;
            actor.X += deltaX * direction;
            actor.WalkDeltaX = deltaX * direction;
            var position = actor.WalkLocalFrame + rate / 100f * (span / walk.FrameCount);
            while (position >= span)
                position -= span;
            while (position < 0f)
                position += span;
            var before = Math.Clamp((int)MathF.Floor(position), 0, walk.FrameCount - 2);
            actor.WalkFrame = before;
            actor.WalkFrameCursor = position - before;
        }
        else
        {
            actor.WalkDeltaX = 0f;
        }
    }

    private static void BeginClip(ActorInstance actor, string animation, int frames, float rateFps, bool loop)
    {
        _ = animation;
        actor.DolphinAnimRateFps = rateFps;
        actor.DolphinAnimFrameCount = Math.Max(1, frames);
        actor.DolphinAnimLoop = loop;
        actor.DolphinAnimTime = 0f;
        actor.DolphinAnimLastTime = -1f;
        actor.DolphinAnimFinished = false;
        actor.DolphinLoopCount = 0;
    }

    /// <summary>Reanimation::Update mAnimTime += rate*.01/frameCount; loop wraps and bumps
    /// mLoopCount; a one-shot clamps at 1.0 and sets loopCount=1 (PLAY_ONCE_AND_HOLD).</summary>
    private static void AdvanceClip(ActorInstance actor)
    {
        if (actor.DolphinAnimFrameCount <= 0 || actor.DolphinAnimRateFps == 0f)
            return;
        actor.DolphinAnimLastTime = actor.DolphinAnimTime;
        // Zombie::UpdateAnimSpeed 6645: only RIDING uses ApplyAnimRate(mOriginalAnimRate=12),
        // so only its loop halves under chill (6 fps). INTO_POOL@16 / IN_JUMP@10 hit the
        // zero-distance _ground path and keep their mOriginalAnimRate unhalved (source).
        var rate = actor.DolphinAnimRateFps;
        if (actor.DolphinPhase == DolphinRiderPhase.Riding && actor.ChilledTicks > 0)
            rate *= 0.5f;
        var t = actor.DolphinAnimTime + rate * 0.01f / actor.DolphinAnimFrameCount;
        if (actor.DolphinAnimLoop)
        {
            while (t >= 1f) { t -= 1f; actor.DolphinLoopCount++; }
            while (t < 0f) { t += 1f; actor.DolphinLoopCount++; }
            actor.DolphinAnimTime = t;
            return;
        }
        if (t >= 1f)
        {
            actor.DolphinAnimTime = 1f;
            actor.DolphinAnimFinished = true;
        }
        else
        {
            actor.DolphinAnimTime = t;
        }
    }

    /// <summary>Reanimation::ShouldTriggerTimedEvent: mLastFrameTime > 0 (our -1 sentinel is the
    /// first-advance guard) and the half-open interval [last, current) contains the threshold.</summary>
    private static bool ShouldTrigger(ActorInstance actor, float threshold)
    {
        if (actor.DolphinAnimLastTime <= 0f || actor.DolphinAnimRateFps <= 0f)
            return false;
        return threshold >= actor.DolphinAnimLastTime && threshold < actor.DolphinAnimTime;
    }
}
