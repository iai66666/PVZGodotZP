using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// W4 Z_20 ZOMBIE_YETI contract (PvZ-Portable Zombie.cpp).
///   ZombieInitialize 284-289 : mBodyHealth=1350, mPhaseCounter=RandRangeInt(1500,2000),
///                             mHasObject=true, mZombieAttackRect=Rect(20,0,50,115);
///                             the default mZombieRect stays Rect(36,0,42,115), mWidth=120.
///   UpdateYeti 4061-4072     : NORMAL && mPhaseCounter==0 -> PHASE_YETI_RUNNING(91),
///                             mHasObject=false, PickRandomSpeed() -> 0.8; early return for
///                             mind-controlled / no head / dead-or-dying.
///   PickRandomSpeed 1191-1198: PHASE_YETI_RUNNING 0.8, otherwise ZOMBIE_YETI 0.4 (no draw).
///   IsWalkingBackwards 5108  : ZOMBIE_YETI && !mHasObject.
///   GetDrawPos 5974-5975     : mImageOffsetY -= 20 (VisualRootOffset 15,-28 in actor data).
///   UpdateAnimSpeed 6670-6680: eating rate 20 fps (handled by LegacyIndex 0x13 in
///                             ActorDefinition.EatAnimationRateFps); walking _ground rate from speed.
///   PlayDeathAnim 8999-9002  : death animation rate 14 fps (DeathDefinition min=max=14).
///   UpdateDeath 9179-9181    : falling sound timed event 0.68.
///   DrawShadow 9488-9493     : Y +20, X +3 (forward) / +20 (IsWalkingBackwards).
///   DropLoot 7290-7320       : mKilledYeti=true; 4 diamond coins at centerX-20/-30/-40/-50.
/// The component reads only this data block; no actor/legacy/level id is consulted.
/// </summary>
public sealed class YetiDefinition
{
    /// <summary>PickRandomSpeed 1195-1197: ZOMBIE_YETI before running is mVelX=0.4f (fixed).</summary>
    public float WalkSpeed { get; set; } = 0.4f;
    /// <summary>PickRandomSpeed 1191-1193: PHASE_YETI_RUNNING is mVelX=0.8f (fixed).</summary>
    public float RunningSpeed { get; set; } = 0.8f;
    /// <summary>ZombieInitialize 286: mPhaseCounter=RandRangeInt(1500,2000), inclusive.</summary>
    public int PhaseCounterMin { get; set; } = 1500;
    public int PhaseCounterMax { get; set; } = 2000;
    /// <summary>Original ZombiePhase enum value for PHASE_YETI_RUNNING (91).</summary>
    public int RunningState { get; set; } = 91;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Z_20 ZOMBIE_YETI timer/phase machine. The shared WalkerComponent owns the anim_walk/_ground
/// gait, eating, health/death timeline, damage-state drop presentation and drop loot; this
/// component reproduces the Yeti-only part: mPhaseCounter countdown and the NORMAL -> RUNNING
/// transition (PHASE_YETI_RUNNING=91, mHasObject=false, WalkReverse=true, speed 0.8).
/// Monotonic timer decrement runs before the walker in the same 100 Hz tick (source Zombie::Update
/// 4347-4353 decrements mPhaseCounter before UpdateActions -> UpdateYeti). The spawn phase roll
/// is taken AFTER LoadReanim's idle rolls for an off-board preview (source LoadReanim 1046-1060
/// runs before the type switch at 284-289): on board it follows the walker's StartWalkAnim
/// Rand(2) draw; for a preview it is deferred to AfterIdleChoice (after ChooseIdle).
/// </summary>
public sealed class YetiComponent : IActorComponent, IPreTickActorComponent, IPostIdleChoiceActorComponent
{
    public const int StateNormal = 0;
    public const int StateRunning = 91;

    private readonly YetiDefinition _spec;

    public YetiComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.Yeti ?? throw new InvalidOperationException($"{actor.Id} yeti component has no yeti data block");
    }

    public string Type => "yeti";
    public YetiDefinition Spec => _spec;

    public int RollPhaseCounter(Mt19937 rng)
    {
        var span = Math.Max(0, _spec.PhaseCounterMax - _spec.PhaseCounterMin + 1);
        return _spec.PhaseCounterMin + (span > 0 ? (int)rng.NextBelow(span) : 0);
    }

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // The ZombieInitialize type switch runs for previews too: mPhaseCounter roll, mHasObject,
        // attack rect all happen off-board. mZombieAttackRect=Rect(20,0,50,115) is actor data.
        actor.State = StateNormal;
        actor.HasObject = true;
        actor.WalkReverse = false;
        if (actor.IsPreview)
            return;
        actor.StateTimer = RollPhaseCounter(context.Rng);
    }

    /// <summary>Off-board LoadReanim's Rand(4)/rate/start-time draws (ChooseIdle) precede the
    /// ZombieInitialize YETI switch's mPhaseCounter roll; draw it after them.</summary>
    public void AfterIdleChoice(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsPreview)
            return;
        actor.StateTimer = RollPhaseCounter(context.Rng);
    }

    public void PreTick(ActorInstance actor, ActorContext context)
    {
        _ = context;
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive)
            return;
        // Zombie::Update 4347-4350/IsImmobilizied: no mPhaseCounter decrement while frozen.
        if (actor.IceTrapTicks > 0)
            return;
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        UpdateYeti(actor);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        _ = actor;
        _ = context;
    }

    /// <summary>Zombie::UpdateYeti 4061-4072.</summary>
    private void UpdateYeti(ActorInstance actor)
    {
        if (actor.MindControlled || actor.HeadDropped || !actor.IsAlive)
            return;
        if (actor.State != StateNormal || actor.StateTimer != 0)
            return;
        actor.State = _spec.RunningState;
        actor.HasObject = false;
        // IsWalkingBackwards true for ZOMBIE_YETI && !mHasObject: the walker's shared gait sign
        // flips (mPosX += aSpeed, see WalkerComponent direction) and the shadow/rect mirror
        // predicates read the same HasObject flag.
        actor.WalkReverse = true;
        // PickRandomSpeed: PHASE_YETI_RUNNING branch, fixed 0.8f, no shared-RNG draw.
        actor.Speed = _spec.RunningSpeed;
    }

    /// <summary>Data predicate: source IsWalkingBackwards tail (5108). Mind control is handled
    /// by the existing DiggerComponent.IsWalkingBackwards head; this tail is Yeti-only.</summary>
    public static bool IsWalkingBackwardsTail(ActorInstance zombie) =>
        zombie.Definition.Yeti is not null && !zombie.HasObject;
}
