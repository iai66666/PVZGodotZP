using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-4 P_20 TANGLE_KELP one-shot aquatic grappler (PvZ-Portable Plant.cpp:1198-1266
/// UpdateTanglekelp, 4771-4906 FindTargetZombie, 4932-4941 Die; Zombie.cpp:3077-3082
/// DragUnder, 1802-1815 IsTangleKelpTarget, 6927-6967 CheckForPool, 8088-8181
/// EffectedByDamage, 8431-8447 IsTangleKelpTarget).
///
/// State machine (100 Hz ticks, all numbers from the actor's tangleKelp component):
///   state 0: FindTargetZombie(mRow, PRIMARY). On a hit: cue floop, pool splash on the
///            zombie, attach anim_grab to it (offset -13,15; Snorkel -43,55), lock the
///            handle and set StateTimer=100 (grabTicks).
///   state 1: StateTimer was decremented by the same top-of-UpdateAbilities rule as Squash.
///            ==50  DragUnder (StopEating, HEIGHT_DRAGGED_UNDER, altitude-=1 per zombie
///                  tick) + PoolSplash(false); both only while the target still exists.
///            ==20  plant-anchored splash reanim + PLANTING_POOL particle +
///                  FOLEY_ZOMBIE_ENTERING_WATER.
///            ==0   Die() then target.DieWithLoot().
/// Any other damage death of the plant runs Plant::Die's TangleKelp branch too
/// (ActorSimulation.ApplyDamage -> ReleaseTangleKelpTargetOnPlantDeath). TangleKelp is
/// invisible to FindPlantTarget (CanTargetPlant 6355), so zombies never eat/vault it.
///</summary>
public sealed class TangleKelpComponent : IActorComponent
{
    public const int StateIdle = 0;
    public const int StateGrabbing = 1;

    private readonly int _grabTicks;
    private readonly int _dragUnderAtTimer;
    private readonly int _splashAtTimer;
    private readonly int _attackOffsetX;
    private readonly int _plantWidth;
    private readonly DamageRangeFlags _rangeFlags;
    private readonly string _grabCue;
    private readonly string _splashCue;
    private readonly string _deathCue;
    private readonly string _splashParticle;
    private readonly float _splashOffsetX;
    private readonly float _splashOffsetY;
    private readonly int _splashZOffset;
    private readonly string _plantingParticle;
    private readonly float _plantingOffsetX;
    private readonly float _plantingOffsetY;
    private readonly int _plantingZOffset;
    private readonly string _deathSplashParticle;
    private readonly float _deathSplashOffsetX;
    private readonly float _deathSplashOffsetY;
    private readonly int _deathSplashZOffset;
    private readonly string _deathParticle;
    private readonly float _deathParticleOffsetX;
    private readonly float _deathParticleOffsetY;
    private readonly int _deathParticleZOffset;
    private readonly string _grabReanim;
    private readonly string _grabAnimation;
    private readonly float _grabRateFps;
    private readonly int _grabFrames;
    private readonly float _grabOffsetX;
    private readonly float _grabOffsetY;
    private readonly float _snorkelGrabOffsetX;
    private readonly float _snorkelGrabOffsetY;
    // r118 residual-b B-01: REANIM_SPLASH OverrideScale (PoolSplash .8 / death splash 1.3).
    private readonly float _splashScaleX;
    private readonly float _splashScaleY;
    private readonly float _deathSplashScaleX;
    private readonly float _deathSplashScaleY;
    // r118 residual-b B-09: Plant.cpp 1217-1221 PHASE_DOLPHIN_RIDING vines offset.
    private readonly float _dolphinRidingGrabOffsetX;
    private readonly float _dolphinRidingGrabOffsetY;

    public TangleKelpComponent(ComponentDefinition definition)
    {
        _grabTicks = Math.Max(1, definition.GetInt("grabTicks", 100));
        _dragUnderAtTimer = Math.Max(0, definition.GetInt("dragUnderAtTimer", 50));
        _splashAtTimer = Math.Max(0, definition.GetInt("splashAtTimer", 20));
        _attackOffsetX = definition.GetInt("attackOffsetX", 0);
        _plantWidth = Math.Max(1, definition.GetInt("plantWidth", 80));
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", 5);
        _grabCue = definition.GetString("grabCue", "floop");
        _splashCue = definition.GetString("splashCue", "plant_water");
        _deathCue = definition.GetString("deathCue", "zombie_entering_water");
        _splashParticle = definition.GetString("splashParticle", "pool_splash");
        _splashOffsetX = definition.GetFloat("splashOffsetX", 23f);
        _splashOffsetY = definition.GetFloat("splashOffsetY", 78f);
        _splashZOffset = definition.GetInt("splashZOffset", 1);
        _plantingParticle = definition.GetString("plantingParticle", "planting_pool");
        _plantingOffsetX = definition.GetFloat("plantingOffsetX", 60f);
        _plantingOffsetY = definition.GetFloat("plantingOffsetY", 120f);
        _plantingZOffset = definition.GetInt("plantingZOffset", 1);
        _deathSplashParticle = definition.GetString("deathSplashParticle", "pool_splash");
        _deathSplashOffsetX = definition.GetFloat("deathSplashOffsetX", -23f);
        _deathSplashOffsetY = definition.GetFloat("deathSplashOffsetY", 7f);
        _deathSplashZOffset = definition.GetInt("deathSplashZOffset", 1);
        _deathParticle = definition.GetString("deathParticle", "planting_pool");
        _deathParticleOffsetX = definition.GetFloat("deathParticleOffsetX", 31f);
        _deathParticleOffsetY = definition.GetFloat("deathParticleOffsetY", 64f);
        _deathParticleZOffset = definition.GetInt("deathParticleZOffset", 1);
        _grabReanim = definition.GetString("grabReanim", "Tanglekelp");
        _grabAnimation = definition.GetString("grabAnimation", "anim_grab");
        _grabRateFps = MathF.Max(0.01f, definition.GetFloat("grabRateFps", 24f));
        _grabFrames = Math.Max(1, definition.GetInt("grabFrames", 5));
        _grabOffsetX = definition.GetFloat("grabOffsetX", -13f);
        _grabOffsetY = definition.GetFloat("grabOffsetY", 15f);
        _snorkelGrabOffsetX = definition.GetFloat("snorkelGrabOffsetX", -43f);
        _snorkelGrabOffsetY = definition.GetFloat("snorkelGrabOffsetY", 55f);
        _splashScaleX = definition.GetFloat("splashScaleX", 0.8f);
        _splashScaleY = definition.GetFloat("splashScaleY", 0.8f);
        _deathSplashScaleX = definition.GetFloat("deathSplashScaleX", 1.3f);
        _deathSplashScaleY = definition.GetFloat("deathSplashScaleY", 1.3f);
        _dolphinRidingGrabOffsetX = definition.GetFloat("dolphinGrabOffsetX", -20f);
        _dolphinRidingGrabOffsetY = definition.GetFloat("dolphinGrabOffsetY", 37f);
    }

    public string Type => "tangleKelp";
    public int GrabTicks => _grabTicks;
    public int DragUnderAtTimer => _dragUnderAtTimer;
    public int SplashAtTimer => _splashAtTimer;
    public int PlantWidth => _plantWidth;
    public int AttackOffsetX => _attackOffsetX;
    public DamageRangeFlags RangeFlags => _rangeFlags;
    public string GrabReanim => _grabReanim;
    public string GrabAnimation => _grabAnimation;
    public float GrabRateFps => _grabRateFps;
    public int GrabFrames => _grabFrames;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateIdle;
        actor.StateTimer = 0;
        actor.TargetHandle = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.Sleeping)
            return;
        // Plant::UpdateAbilities 2547-2548 decrements mStateCountdown before UpdateTanglekelp.
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        if (actor.State != StateGrabbing)
        {
            var found = TangleKelpTargetRules.FindTarget(actor, context.Host.ZombieInstances,
                context.Host, _rangeFlags, _attackOffsetX, _plantWidth);
            if (found is null)
                return;
            BeginGrab(actor, found, context);
            return;
        }

        // Plant.cpp 1235-1243: countdown 50 -> DragUnder + PoolSplash(false) while target exists.
        if (actor.StateTimer == _dragUnderAtTimer)
        {
            var target = context.Host.FindActor(actor.TargetHandle);
            if (target is not null && target.IsZombie && target.IsAlive)
            {
                DragUnder(target, context.Host);
                SplashOnZombie(target, context);
            }
        }
        // Plant.cpp 1245-1253: countdown 20 -> plant-anchored REANIM_SPLASH (the installed
        // pool_splash particle is the data-driven stand-in, as in 3-1..3-3) + planting pool
        // particle at (mX+31,mY+64) + FOLEY_ZOMBIE_ENTERING_WATER.
        if (actor.StateTimer == _splashAtTimer)
        {
            // r118 residual-b B-01: Plant.cpp 1248-1249 REANIM_SPLASH at (mX-23,mY+7), 1.3x1.3.
            context.Splash(actor.X + _deathSplashOffsetX, actor.Y + _deathSplashOffsetY,
                RowBandZ.Particle(actor.Row), _deathSplashScaleX, _deathSplashScaleY);
            if (_deathParticle.Length > 0)
                context.ReportParticle(_deathParticle, actor.X + _deathParticleOffsetX,
                    actor.Y + _deathParticleOffsetY, RowBandZ.Particle(actor.Row));
            if (_deathCue.Length > 0)
                context.Cue(_deathCue);
        }
        // Plant.cpp 1255-1264: countdown 0 -> Die(); target.DieWithLoot().
        if (actor.StateTimer <= 0)
            DieAndKillTarget(actor, context);
    }

    private void BeginGrab(ActorInstance actor, ActorInstance target, ActorContext context)
    {
        // Plant.cpp 1205-1230: PlayFoley(FLOOP); state=GRABBING; countdown=100; PoolSplash(false);
        // attached grab reanim; mTargetZombieID = target.
        if (_grabCue.Length > 0)
            context.Cue(_grabCue);
        actor.State = StateGrabbing;
        actor.StateTimer = _grabTicks;
        actor.TargetHandle = target.Handle;
        target.TangleKelpGrabberHandle = actor.Handle;
        target.TangleKelpDraggedUnder = false;
        target.TangleKelpGrabTicks = 0;
        target.TangleKelpGrabReanim = _grabReanim;
        target.TangleKelpGrabAnimation = _grabAnimation;
        target.TangleKelpGrabRateFps = _grabRateFps;
        target.TangleKelpGrabFrames = _grabFrames;
        var snorkel = target.Definition.HasComponent("snorkel");
        target.TangleKelpGrabOffsetX = snorkel ? _snorkelGrabOffsetX : _grabOffsetX;
        target.TangleKelpGrabOffsetY = snorkel ? _snorkelGrabOffsetY : _grabOffsetY;
        // r118 residual-b B-09: Plant.cpp 1217-1221 PHASE_DOLPHIN_RIDING uses (-20, 37).
        if (target.Definition.HasComponent("dolphinrider") && target.DolphinPhase == DolphinRiderPhase.Riding)
        {
            target.TangleKelpGrabOffsetX = _dolphinRidingGrabOffsetX;
            target.TangleKelpGrabOffsetY = _dolphinRidingGrabOffsetY;
        }
        SplashOnZombie(target, context);
    }

    /// <summary>Zombie::PoolSplash(false) 6904-6925: REANIM_SPLASH at zombie+(23,78) (stand-in
    /// pool_splash particle), PLANTING_POOL particle at zombie+(60,120), FOLEY_PLANT_WATER.</summary>
    private void SplashOnZombie(ActorInstance target, ActorContext context)
    {
        // r122: Zombie::PoolSplash 6904-6912 tests the TARGET's phase:
        //   if (mZombiePhase == PHASE_SNORKEL_WALKING_IN_POOL) { aOffsetX -= 37; aOffsetY -= -8; }
        // Both the REANIM_SPLASH origin and PLANTING_POOL (aOffset + (37,42)) shift by (-37,+8)
        // when a TangleKelp grabs a Snorkel that is still swimming in the pool.
        var dx = 0f;
        var dy = 0f;
        if (target.Definition.HasComponent("snorkel") && target.SnorkelPhase == SnorkelPhase.WalkingInPool)
        {
            dx = -37f;
            dy = 8f;
        }
        // r118 residual-b B-01: Zombie::PoolSplash(false) 6914 REANIM_SPLASH, OverrideScale(.8,.8).
        context.Splash(target.X + _splashOffsetX + dx, target.Y + _splashOffsetY + dy,
            ActorRenderOrderRules.ZombieEffectZ(target), _splashScaleX, _splashScaleY);
        if (_plantingParticle.Length > 0)
            context.ReportParticle(_plantingParticle, target.X + _plantingOffsetX + dx,
                target.Y + _plantingOffsetY + dy, ActorRenderOrderRules.ZombieEffectZ(target));
        if (_splashCue.Length > 0)
            context.Cue(_splashCue);
    }

    /// <summary>Zombie::DragUnder 3077-3082 + Zombie::StopEating 6800-6822. The grabbed
    /// zombie stops eating (walkers resume walking with the StartWalkAnim(20) reroll; a
    /// Snorkel clears mIsEating and next tick plays anim_uptoeat backwards). It keeps
    /// walking while grabbed exactly like the source (IsTangleKelpTarget only blocks
    /// CheckIfPreyCaught and CanBeFrozen).</summary>
    private static void DragUnder(ActorInstance target, IActorHost host)
    {
        target.TangleKelpDraggedUnder = true;
        // Zombie::DragUnder 3077-3082 assigns mZombieHeight = HEIGHT_DRAGGED_UNDER, which
        // replaces an in-progress IN_TO_POOL/OUT_OF_POOL height. Without clearing our parallel
        // pool-height enum both UpdateZombiePool (IN/OUT) and the DragUnder branch sink altitude.
        target.PoolHeight = PoolHeight.Normal;
        var snorkel = target.GetComponent<SnorkelComponent>();
        if (snorkel is not null && snorkel.ForceStopEating(target))
            return;
        if (target.Phase == ActorPhase.Attacking)
        {
            var walker = target.GetComponent<WalkerComponent>();
            walker?.RollStopEatingForDeath(target, host);
            target.Phase = ActorPhase.Walking;
            target.AttackCooldown = 0;
            target.EatAnimTime = 0f;
            target.EatAnimLastTime = -1f;
            target.WalkDeltaX = 0f;
        }
    }

    private static void DieAndKillTarget(ActorInstance actor, ActorContext context)
    {
        var target = context.Host.FindActor(actor.TargetHandle);
        actor.TargetHandle = 0;
        actor.RequestRemove();
        if (target is null || !target.IsZombie || !target.IsAlive)
            return;
        if (target.TangleKelpGrabberHandle == actor.Handle)
            target.TangleKelpGrabberHandle = 0;
        ActorSimulation.DieWithLoot(target, context.Host);
    }
}
