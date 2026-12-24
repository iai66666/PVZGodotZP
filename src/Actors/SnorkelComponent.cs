using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-3 Z_12 SNORKEL_ZOMBIE data-driven state machine. Source: PvZ-Portable Zombie.cpp
/// 1938-2034 UpdateZombieSnorkel, 490-497 initialization, 4111-4223 UpdateZombieWalking
/// (WALKING_IN_POOL / INTO_POOL speed branches), 6649-6700 UpdateAnimSpeed (Snorkel eating 20fps,
/// up/down 24fps, swim loop 12fps), 6824-6902 CheckIfPreyCaught, 8907-8994 PlayDeathAnim,
/// 6095-6113 GetDrawPos and 8142-8180 EffectedByDamage. All numbers below are data parameters
/// from the actor "snorkel" component; the component never reads an actor, seed or level id.
/// WalkerComponent is suspended while ComponentOwnsWalk is true: only Walking (land) uses it.
/// </summary>
public sealed class SnorkelComponent : IActorComponent
{
    private readonly float _enterPoolMinX;
    private readonly float _enterPoolMaxX;
    private readonly float _enterPoolSpeed;
    private readonly float _intoPoolAltitude;
    private readonly float _splashTime;
    private readonly string _splashParticle;
    private readonly float _enterSplashOffsetX;
    private readonly float _enterSplashOffsetY;
    private readonly int _enterSplashZOffset;
    private readonly float _enterSplashReanimOffsetX;
    private readonly float _enterSplashReanimOffsetY;
    private readonly float _enterSplashReanimScaleX;
    private readonly float _enterSplashReanimScaleY;
    private readonly string _enterCue;
    private readonly float _exitMinX;
    private readonly float _exitShiftX;
    private readonly float _backwardsExitX;
    private readonly float _exitAltitude;
    private readonly float _outOfPoolStep;
    private readonly string _exitSplashParticle;
    private readonly float _exitSplashOffsetX;
    private readonly float _exitSplashOffsetY;
    private readonly int _exitSplashZOffset;
    private readonly float _exitPlantingOffsetX;
    private readonly float _exitPlantingOffsetY;
    private readonly float _exitSplashScaleX;
    private readonly float _exitSplashScaleY;
    private readonly string _exitCue;
    private readonly float _swimSpeed;
    private readonly string _walkAnimation;
    private readonly float _walkSpeedMin;
    private readonly float _walkSpeedMax;
    private readonly string _jumpInPoolAnimation;
    private readonly int _jumpInPoolFrames;
    private readonly float _jumpInPoolRateFps;
    private readonly string _swimAnimation;
    private readonly int _swimFrames;
    private readonly float _swimRateFps;
    private readonly string _upToEatAnimation;
    private readonly int _upToEatFrames;
    private readonly float _upToEatRateFps;
    private readonly string _eatAnimation;
    private readonly int _eatFrames;
    private readonly float _eatRateFps;
    private readonly int _eatDamage;
    private readonly int _eatIntervalTicks;
    private readonly float _chilledEatIntervalFactor;
    private readonly float _chillAnimationRateFactor;

    public SnorkelComponent(ComponentDefinition definition)
    {
        _enterPoolMinX = definition.GetFloat("enterPoolMinX", 700f);
        _enterPoolMaxX = definition.GetFloat("enterPoolMaxX", 720f);
        _enterPoolSpeed = definition.GetFloat("enterPoolSpeed", 0.2f);
        _intoPoolAltitude = definition.GetFloat("intoPoolAltitude", 10f);
        _splashTime = definition.GetFloat("splashTime", 0.83f);
        _splashParticle = definition.GetString("splashParticle", "pool_splash");
        _enterSplashOffsetX = definition.GetFloat("enterSplashOffsetX", -10f);
        _enterSplashOffsetY = definition.GetFloat("enterSplashOffsetY", 115f);
        _enterSplashZOffset = definition.GetInt("enterSplashZOffset", 1);
        // r118 residual-b B-01: Zombie.cpp 1957 REANIM_SPLASH at (mX-47, mY+73), OverrideScale(1.2, 0.8).
        _enterSplashReanimOffsetX = definition.GetFloat("enterSplashReanimOffsetX", -47f);
        _enterSplashReanimOffsetY = definition.GetFloat("enterSplashReanimOffsetY", 73f);
        _enterSplashReanimScaleX = definition.GetFloat("enterSplashReanimScaleX", 1.2f);
        _enterSplashReanimScaleY = definition.GetFloat("enterSplashReanimScaleY", 0.8f);
        _enterCue = definition.GetString("enterCue", "zombie_entering_water");
        _exitMinX = definition.GetFloat("exitMinX", 25f);
        _exitShiftX = definition.GetFloat("exitShiftX", 15f);
        _backwardsExitX = definition.GetFloat("backwardsExitX", 640f);
        _exitAltitude = definition.GetFloat("exitAltitude", -90f);
        _outOfPoolStep = Math.Max(0.01f, definition.GetFloat("outOfPoolAltitudeStep", 2f));
        _exitSplashParticle = definition.GetString("exitSplashParticle", "pool_splash");
        _exitSplashOffsetX = definition.GetFloat("exitSplashOffsetX", 23f);
        _exitSplashOffsetY = definition.GetFloat("exitSplashOffsetY", 78f);
        _exitSplashZOffset = definition.GetInt("exitSplashZOffset", 1);
        // r118 residual-b B-01: PoolSplash(false) 6904-6925 at exit: REANIM_SPLASH (mX+23,mY+78)
        // OverrideScale(.8,.8), PLANTING_POOL at (mX+60,mY+120), FOLEY_PLANT_WATER.
        _exitPlantingOffsetX = definition.GetFloat("exitPlantingOffsetX", 60f);
        _exitPlantingOffsetY = definition.GetFloat("exitPlantingOffsetY", 120f);
        _exitSplashScaleX = definition.GetFloat("exitSplashScaleX", 0.8f);
        _exitSplashScaleY = definition.GetFloat("exitSplashScaleY", 0.8f);
        _exitCue = definition.GetString("exitCue", "plant_water");
        _swimSpeed = definition.GetFloat("swimSpeed", 0.3f);
        _walkAnimation = definition.GetString("walkAnimation", "anim_walk");
        _walkSpeedMin = definition.GetFloat("walkSpeedMin", 0.66f);
        _walkSpeedMax = definition.GetFloat("walkSpeedMax", 0.68f);
        _jumpInPoolAnimation = definition.GetString("jumpInPoolAnimation", "anim_jumpinpool");
        _jumpInPoolFrames = Math.Max(1, definition.GetInt("jumpInPoolFrames", 19));
        _jumpInPoolRateFps = definition.GetFloat("jumpInPoolRateFps", 16f);
        _swimAnimation = definition.GetString("swimAnimation", "anim_swim");
        _swimFrames = Math.Max(1, definition.GetInt("swimFrames", 7));
        _swimRateFps = definition.GetFloat("swimRateFps", 12f);
        _upToEatAnimation = definition.GetString("upToEatAnimation", "anim_uptoeat");
        _upToEatFrames = Math.Max(1, definition.GetInt("upToEatFrames", 12));
        _upToEatRateFps = definition.GetFloat("upToEatRateFps", 24f);
        _eatAnimation = definition.GetString("eatAnimation", "anim_eat");
        _eatFrames = Math.Max(1, definition.GetInt("eatFrames", 25));
        _eatRateFps = definition.GetFloat("eatRateFps", 20f);
        _eatDamage = Math.Max(1, definition.GetInt("eatDamage", 4));
        _eatIntervalTicks = Math.Max(1, definition.GetInt("eatIntervalTicks", 4));
        _chilledEatIntervalFactor = definition.GetFloat("chilledEatIntervalFactor", 2f);
        _chillAnimationRateFactor = definition.GetFloat("chillAnimationRateFactor", 0.5f);
    }

    public string Type => "snorkel";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.SnorkelPhase = SnorkelPhase.Walking;
        actor.InPool = false;
        actor.ComponentOwnsWalk = false;
        actor.SnorkelAnimTime = 0f;
        actor.SnorkelAnimLastTime = -1f;
        actor.SnorkelAnimRateFps = 0f;
        actor.SnorkelBaseAnimRateFps = 0f;
        actor.SnorkelAnimFrameCount = 0;
        actor.SnorkelAnimLoop = false;
        actor.SnorkelAnimFinished = false;
        actor.SnorkelLoopCount = 0;
        actor.SnorkelSplashTriggered = false;
        actor.Altitude = 0f;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead || !actor.IsAlive)
            return;
        // Zombie::UpdatePlaying skips UpdateActions while immobilized (Ice-shroom).
        if (actor.IceTrapTicks > 0)
            return;
        // Zombie::UpdateAnimSpeed/ApplyAnimRate 6640-6646: IsMovingAtChilledSpeed() halves
        // the active clip rate (including negative DOWN_FROM_EAT and eating 20fps). The
        // counter was already decremented in ActorSimulation.Step, like UpdatePlaying 4626.
        actor.SnorkelAnimRateFps = actor.ChilledTicks > 0
            ? actor.SnorkelBaseAnimRateFps * _chillAnimationRateFactor
            : actor.SnorkelBaseAnimRateFps;
        switch (actor.SnorkelPhase)
        {
            case SnorkelPhase.Walking: TickWalking(actor, context); break;
            case SnorkelPhase.IntoPool: TickIntoPool(actor, context); break;
            case SnorkelPhase.WalkingInPool: TickWalkingInPool(actor, context); break;
            case SnorkelPhase.UpToEat: TickUpToEat(actor, context); break;
            case SnorkelPhase.EatingInPool: TickEatingInPool(actor, context); break;
            case SnorkelPhase.DownFromEat: TickDownFromEat(actor, context); break;
        }
    }

    private void TickWalking(ActorInstance actor, ActorContext context)
    {
        // UpdateZombiePool HEIGHT_OUT_OF_POOL (3269-3282): altitude++ (twice for Snorkel)
        // until >= 0 then HEIGHT_ZOMBIE_NORMAL, mInPool=false. While rising the walker owns
        // the walk (phase WALKING / anim_walk) and the draw still clips with the in-pool formula.
        if (actor.InPool)
        {
            actor.Altitude += _outOfPoolStep;
            if (actor.Altitude >= 0f)
            {
                actor.Altitude = 0f;
                actor.InPool = false;
            }
            return;
        }
        // UpdateZombieSnorkel 1941-1949: PHASE_SNORKEL_WALKING, !IsWalkingBackwards,
        // 700 < mX <= 720 → mVelX=0.2, PHASE_SNORKEL_INTO_POOL, anim_jumpinpool @16fps.
        if (!actor.MindControlled && actor.X > _enterPoolMinX && actor.X <= _enterPoolMaxX)
        {
            actor.Speed = _enterPoolSpeed;
            actor.SnorkelPhase = SnorkelPhase.IntoPool;
            actor.Phase = ActorPhase.EnteringPool;
            actor.ComponentOwnsWalk = true;
            actor.InPool = false;
            actor.WalkDeltaX = 0f;
            actor.Altitude = 0f;
            actor.AttackCooldown = 0;
            actor.EatAnimTime = 0f;
            actor.EatAnimLastTime = -1f;
            actor.SnorkelSplashTriggered = false;
            BeginClip(actor, _jumpInPoolAnimation, _jumpInPoolFrames, _jumpInPoolRateFps, false);
            Advance(actor);
        }
    }

    private void TickIntoPool(ActorInstance actor, ActorContext context)
    {
        if (actor.SnorkelAnimFinished)
        {
            // 1963-1968: loopCount>0 → PHASE_SNORKEL_WALKING_IN_POOL, mInPool=true, anim_swim
            // REANIM_LOOP_FULL_LAST_FRAME @12fps (PickRandomSpeed: in pool mVelX=0.3).
            actor.SnorkelPhase = SnorkelPhase.WalkingInPool;
            actor.InPool = true;
            actor.Phase = ActorPhase.Submerged;
            actor.Speed = _swimSpeed;
            BeginClip(actor, _swimAnimation, _swimFrames, _swimRateFps, true);
            Advance(actor);
            return;
        }
        // 1953: mAltitude = PvzpAnimateCurveFloat(0,1000, mAnimTime*1000, 0, 10, LINEAR).
        actor.Altitude = _intoPoolAltitude * Math.Clamp(actor.SnorkelAnimTime, 0f, 1f);
        // 1955-1961: ShouldTriggerTimedEvent(0.83): splash particle + FOLEY_ZOMBIE_ENTERING_WATER.
        if (!actor.SnorkelSplashTriggered && actor.SnorkelAnimLastTime >= 0f &&
            _splashTime >= actor.SnorkelAnimLastTime && _splashTime < actor.SnorkelAnimTime)
        {
            actor.SnorkelSplashTriggered = true;
            context.Splash(actor.X + _enterSplashReanimOffsetX, actor.Y + _enterSplashReanimOffsetY,
                ActorRenderOrderRules.ZombieEffectZ(actor), _enterSplashReanimScaleX, _enterSplashReanimScaleY);
            if (_splashParticle.Length > 0)
                context.ReportParticle(_splashParticle, actor.X + _enterSplashOffsetX,
                    actor.Y + _enterSplashOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
            if (_enterCue.Length > 0)
                context.Cue(_enterCue);
        }
        Advance(actor);
    }

    private void TickWalkingInPool(ActorInstance actor, ActorContext context)
    {
        // 1972-1975: a swimming Snorkel without a head takes TakeDamage(1800, 9) — DieNoLoot.
        if (actor.HeadDropped)
        {
            ActorSimulation.DieWithLoot(actor, context.Host);
            return;
        }
        var backwards = actor.MindControlled; // IsWalkingBackwards()
        if (!backwards && actor.X <= _exitMinX)
        {
            // 1976-1985: altitude=-90, mPosX-=15, PHASE_SNORKEL_WALKING, HEIGHT_OUT_OF_POOL,
            // PoolSplash(false) (phase is already WALKING → offsets 23,78), StartWalkAnim(0).
            BeginExit(actor, context, -_exitShiftX);
            return;
        }
        if (backwards && actor.X > _backwardsExitX)
        {
            BeginExit(actor, context, _exitShiftX);
            return;
        }
        // 1996-2000: mIsEating (prey in reach) → PHASE_SNORKEL_UP_TO_EAT, anim_uptoeat @24fps.
        // r116 3-4: CheckIfPreyCaught is skipped while IsTangleKelpTarget() (Zombie.cpp:6860),
        // so a grabbed swimming Snorkel never starts rising to eat.
        // r122: CheckIfPreyCaught 6876-6891 evaluates FindZombieTarget() BEFORE the plant query.
        // A charmed Snorkel with an opposing zombie in melee reach sets mIsEating and rises too.
        if (!actor.IsTangleKelpTarget &&
            (context.Host.TryGetZombieFoodTarget(actor, out _) ||
             (!actor.MindControlled && context.Host.TryGetPlantTarget(actor, out _))))
        {
            actor.SnorkelPhase = SnorkelPhase.UpToEat;
            actor.Phase = ActorPhase.Attacking;
            BeginClip(actor, _upToEatAnimation, _upToEatFrames, _upToEatRateFps, false);
            Advance(actor);
            return;
        }
        // UpdateZombieWalking 4120-4128: WALKING_IN_POOL uses aSpeed=mVelX (chill *0.4),
        // backwards → += else -=. mVelX is the PickRandomSpeed in-pool constant 0.3.
        var speed = actor.Speed * (actor.ChilledTicks > 0 ? actor.ChillSpeedFactor : 1f);
        actor.X += backwards ? speed : -speed;
        actor.WalkDeltaX = backwards ? speed : -speed;
        Advance(actor);
    }

    private void BeginExit(ActorInstance actor, ActorContext context, float shiftX)
    {
        actor.Altitude = _exitAltitude;
        actor.X += shiftX;
        actor.SnorkelPhase = SnorkelPhase.Walking;
        actor.Phase = ActorPhase.Walking;
        actor.ComponentOwnsWalk = false;
        actor.InPool = true; // stays true (and submerged-drawn) until OUT_OF_POOL completes
        actor.WalkDeltaX = 0f;
        context.Splash(actor.X + _exitSplashOffsetX, actor.Y + _exitSplashOffsetY,
            ActorRenderOrderRules.ZombieEffectZ(actor), _exitSplashScaleX, _exitSplashScaleY);
        if (_exitSplashParticle.Length > 0)
            context.ReportParticle(_exitSplashParticle, actor.X + _exitPlantingOffsetX,
                actor.Y + _exitPlantingOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
        if (_exitCue.Length > 0)
            context.Cue(_exitCue);
        // StartWalkAnim(0): PickRandomSpeed (.66..68) then the unconditional Rand(2) roll,
        // anim_walk restarts at frame 0 for the OUT_OF_POOL rise and the walk to the house.
        var range = _walkSpeedMax - _walkSpeedMin;
        actor.Speed = range > 0f ? _walkSpeedMin + (float)context.Rng.NextFloatRange(range) : _walkSpeedMin;
        _ = context.Rng.NextBelow(2);
        actor.WalkAnimation = _walkAnimation;
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
    }

    private void TickUpToEat(ActorInstance actor, ActorContext context)
    {
        // 2002-2015: !mIsEating → DOWN_FROM_EAT (-24fps reversed anim_uptoeat); loopCount>0 →
        // EATING_IN_POOL anim_eat REANIM_LOOP. CheckIfPreyCaught keeps eating during the rise.
        if (!TryGetChewTarget(actor, context, out var rival, out var food))
        {
            BeginDownFromEat(actor);
            Advance(actor);
            return;
        }
        if (rival) EatZombie(actor, context, food);
        else Eat(actor, context, food);
        if (actor.SnorkelAnimFinished)
        {
            actor.SnorkelPhase = SnorkelPhase.EatingInPool;
            BeginClip(actor, _eatAnimation, _eatFrames, _eatRateFps, true);
        }
        Advance(actor);
    }

    private void TickEatingInPool(ActorInstance actor, ActorContext context)
    {
        if (!TryGetChewTarget(actor, context, out var rival, out var food))
        {
            BeginDownFromEat(actor);
            Advance(actor);
            return;
        }
        if (rival) EatZombie(actor, context, food);
        else Eat(actor, context, food);
        EmitEatChew(actor, context);
        Advance(actor);
    }

    /// <summary>r122 Zombie::CheckIfPreyCaught 6876-6891 target order for a pool-eating
    /// Snorkel: FindZombieTarget() first (any opposite mind-control state; returns false for
    /// an ordinary Snorkel), then FindPlantTarget only while !mMindControlled.</summary>
    private bool TryGetChewTarget(ActorInstance actor, ActorContext context, out bool rival, out ActorTarget food)
    {
        rival = context.Host.TryGetZombieFoodTarget(actor, out food);
        if (rival) return true;
        return !actor.MindControlled && context.Host.TryGetPlantTarget(actor, out food);
    }

    /// <summary>r122 Zombie::EatZombie 7134-7142: same 4-tick / chilled-8 tick beat as Eat,
    /// 4 damage BypassShield|DoesntCauseFlash — identical to WalkerComponent.ChewZombieTarget.
    /// Without this, a Hypno-charmed Snorkel in the pool could never bite an opposing zombie
    /// (CheckIfPreyCaught 6876-6881 runs FindZombieTarget before the plant query).</summary>
    private void EatZombie(ActorInstance actor, ActorContext context, ActorTarget rival)
    {
        if (actor.IsTangleKelpTarget)
            return;
        var period = _eatIntervalTicks;
        if (actor.ChilledTicks > 0)
            period = Math.Max(1, (int)MathF.Ceiling(_eatIntervalTicks * _chilledEatIntervalFactor));
        if (actor.AgeTicks <= 0 || actor.AgeTicks % period != 0)
            return;
        var rivalState = context.Host.FindActor(rival.Handle);
        if (rivalState is not null)
            ActorSimulation.ApplyDamage(rivalState, _eatDamage, DamageKind.Normal, context.Host,
                DamageFlags.BypassShield | DamageFlags.DoesntCauseFlash);
    }

    private void TickDownFromEat(ActorInstance actor, ActorContext context)
    {
        // 2024-2032: loopCount>0 (the reverse clip reached time 0) → WALKING_IN_POOL, anim_swim.
        if (actor.SnorkelAnimFinished)
        {
            actor.SnorkelPhase = SnorkelPhase.WalkingInPool;
            actor.Phase = ActorPhase.Submerged;
            actor.Speed = _swimSpeed;
            BeginClip(actor, _swimAnimation, _swimFrames, _swimRateFps, true);
            Advance(actor);
            return;
        }
        Advance(actor);
    }

    /// <summary>r116 3-4: Zombie::StopEating for a pool-eating Snorkel (Zombie.cpp:6800-6822):
    /// clears mIsEating; the next UpdateZombieSnorkel sees !mIsEating and plays anim_uptoeat
    /// backwards. Our IsEating is derived from the phase, so DragUnder calls this directly
    /// to reach the same state in the same tick (mIsEating=false → DOWN_FROM_EAT).</summary>
    public bool ForceStopEating(ActorInstance actor)
    {
        if (actor.SnorkelPhase is SnorkelPhase.UpToEat or SnorkelPhase.EatingInPool)
        {
            BeginDownFromEat(actor);
            return true;
        }
        return false;
    }

    private void BeginDownFromEat(ActorInstance actor)
    {
        actor.SnorkelPhase = SnorkelPhase.DownFromEat;
        actor.Phase = ActorPhase.Submerged;
        // PlayZombieReanim(anim_uptoeat, PLAY_ONCE_AND_HOLD, 0, -24): negative rate →
        // SetFramesForLayer starts at mAnimTime=0.9999999 (walks the clip backwards to 0).
        BeginClip(actor, _upToEatAnimation, _upToEatFrames, -_upToEatRateFps, false);
    }

    /// <summary>CheckIfPreyCaught chew beat (6866-6891): period 4 ticks warm / 8 chilled,
    /// aligned to mZombieAge; EatPlant bite damage 4 with the walker Eaten feedback.</summary>
    private void Eat(ActorInstance actor, ActorContext context, ActorTarget food)
    {
        // r116 3-4: Zombie::CheckIfPreyCaught early-returns for IsTangleKelpTarget (6860).
        if (actor.IsTangleKelpTarget)
            return;
        var period = _eatIntervalTicks;
        if (actor.ChilledTicks > 0)
            period = Math.Max(1, (int)MathF.Ceiling(_eatIntervalTicks * _chilledEatIntervalFactor));
        if (actor.AgeTicks <= 0 || actor.AgeTicks % period != 0)
            return;
        if (!food.CanBeEaten)
            return;
        // Zombie::EatPlant awake-only guard (Hypno/Cherry/Jalapeno/Doom/Ice and friends).
        var awakeChewImmune = food.Definition?.AwakeChewImmune == true && !food.Sleeping;
        if (awakeChewImmune)
            return;
        context.Host.DamageRequest(actor, food, _eatDamage, DamageKind.Eaten);
        context.Report(ActorEventType.Damaged, food.Handle, _eatDamage, 0, 0, food.X, food.Y);
    }

    /// <summary>AnimateChewSound at the eat clip timed events .14/.68 (half-open [last,current)).
    /// Snorkel anim_eat uses the shared Walker AnimateChewSound+AnimateChewEffect path: awake
    /// Hypno charm/FLOOP, target ChewFeedback cue (soft chomp) and ChewEffect/particle. UpToEat
    /// never calls this (source AnimateChewSound 4832 early return).</summary>
    private void EmitEatChew(ActorInstance actor, ActorContext context)
    {
        if (actor.IsTangleKelpTarget)
            return;
        var last = actor.SnorkelAnimLastTime;
        var current = actor.SnorkelAnimTime;
        if (last < 0f)
            return;
        var fired = false;
        if (current >= last)
        {
            fired = (0.14f >= last && 0.14f < current) || (0.68f >= last && 0.68f < current);
        }
        else
        {
            fired = 0.14f >= last || 0.14f < current || 0.68f >= last || 0.68f < current;
        }
        if (fired)
            WalkerComponent.EmitChewFeedback(actor, context);
    }

    /// <summary>Reanimation::Update (0x471bc0): mLastFrameTime=mAnimTime; mAnimTime += rate*.01/frameCount.
    /// Positive loops wrap at 1 and bump mLoopCount; one-shots clamp and set loopCount=1;
    /// negative one-shots clamp at 0 and set loopCount=1.</summary>
    private void Advance(ActorInstance actor)
    {
        if (actor.SnorkelAnimFrameCount <= 0 || actor.SnorkelAnimRateFps == 0f)
            return;
        actor.SnorkelAnimLastTime = actor.SnorkelAnimTime;
        var t = actor.SnorkelAnimTime + actor.SnorkelAnimRateFps * 0.01f / actor.SnorkelAnimFrameCount;
        if (actor.SnorkelAnimLoop)
        {
            while (t >= 1f) { t -= 1f; actor.SnorkelLoopCount++; }
            while (t < 0f) { t += 1f; actor.SnorkelLoopCount++; }
            actor.SnorkelAnimTime = t;
            return;
        }
        if (t >= 1f)
        {
            actor.SnorkelAnimTime = 1f;
            actor.SnorkelAnimFinished = true;
        }
        else if (t <= 0f)
        {
            actor.SnorkelAnimTime = 0f;
            actor.SnorkelAnimFinished = true;
        }
        else
        {
            actor.SnorkelAnimTime = t;
        }
    }

    private void BeginClip(ActorInstance actor, string animation, int frames, float rateFps, bool loop)
    {
        _ = animation;
        actor.SnorkelBaseAnimRateFps = rateFps;
        actor.SnorkelAnimRateFps = actor.ChilledTicks > 0 ? rateFps * _chillAnimationRateFactor : rateFps;
        actor.SnorkelAnimFrameCount = frames;
        actor.SnorkelAnimLoop = loop;
        actor.SnorkelAnimTime = rateFps < 0f ? 0.9999999f : 0f;
        actor.SnorkelAnimLastTime = -1f;
        actor.SnorkelAnimFinished = false;
        actor.SnorkelLoopCount = 0;
    }
}
