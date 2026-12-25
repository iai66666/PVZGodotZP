using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>W5 M3 LADDER_ZOMBIE: source Zombie.cpp 291-302/4074-4109/4404-4433. Carrying
/// ladderwalk until a ladder-suitable plant is in the source ladder attack rect; placing
/// anim_placeladder 12 frames @24fps; on completion AddALadder at the plant cell, set
/// mUseLadderCol, detach shield and climb the placed ladder. While climbing every zombie
/// uses the shared height logic: +0.8 altitude/tick, -0.5 px/tick when speed<0.5, exit at90
/// to HEIGHT_FALLING; missing ladder also starts falling. Diggers ignore ladders.</summary>
public static class LadderClimbRules
{
    private static readonly LadderDefinition DefaultLadderSpec = new();
    public static void BeginClimb(ActorInstance actor, int column)
    {
        actor.LadderClimbActive = true;
        actor.ComponentOwnsWalk = true;
        actor.LadderUseCol = column;
        actor.Falling = false;
        actor.EatingActive = false;
        actor.EatRestartPending = false; // R121: climb interruption invalidates pending eat restart
        actor.Phase = ActorPhase.Walking;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
    }

    /// <summary>Source Zombie::EatPlant 7044-7055 ladder branch. Called from Walker on an
    /// eat beat (after the !mHasHead early return) and from the walking frame event when
    /// the target cell already has a ladder. True mIsEating (not the Attacking pose) decides
    /// whether StopEating runs: already ate >=1 beat => StartWalkAnim(20) (normal .23..37 +
    /// Rand2; carrying .79..81 no Rand2), blend20; first-entry walker IsEating=false =>
    /// StopEating returns immediately, ZERO RNG and speed/walk stay unchanged. Only normal-
    /// height not-yet-used column starts climbing. Headless never reaches this branch.</summary>
    public static bool TryStopForLadder(ActorInstance actor, ActorTarget food, IActorHost host)
    {
        if (!actor.IsZombie || actor.Definition.Digger is not null || actor.HeadDropped) return false;
        var column = PlantStackRules.CellColumn(food.X);
        if (!host.HasLadderAt(column, food.Row)) return false;
        // R110 mIsEating is the true flag (set only after an eat beat actually passes the
        // ladder gate into StartEating), never merely Phase==Attacking from a walk frame event.
        var wasEating = actor.EatingActive;
        var hadAttackingPose = actor.Phase == ActorPhase.Attacking;
        if (wasEating)
        {
            // R109 StopEating -> StartWalkAnim(20), one speed draw + (normal only) Rand(2).
            // StartWalkAnim chooses the carrying branch when installed; blend20 must not be
            // turned into a hard cut. Not eating: no RNG reroll (existing ladder walk-by).
            actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, host, blendTicks: 20);
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
        }
        if (!wasEating && hadAttackingPose)
        {
            // R112 pre-beat ladder arrives: source was still walking and never entered the
            // eat clip. Keep the preserved walk frame/cursor; force the pose->walk switch
            // to hard cut (no StartWalkAnim(20) blend20 from an anim_eat source state).
            actor.WalkHardCutPending = true;
            actor.ClearWalkBlendPending = true;
        }
        actor.EatingActive = false;
        actor.EatRestartPending = false; // R121: ladder interruption invalidates pending eat restart
        actor.Phase = ActorPhase.Walking;
        actor.EatAnimTime = 0f; actor.EatAnimLastTime = -1f;
        if (!actor.LadderClimbActive && !actor.Falling && actor.Altitude <= 0.001f &&
            actor.LadderUseCol != column)
            BeginClimb(actor, column);
        return true;
    }

    /// <summary>UpdateClimbingLadder 4404-4433. Runs once per awake Battle tick before the
    /// phase components; ComponentOwnsWalk keeps Walker from adding ordinary movement/eat.</summary>
    public static void StepClimb(ActorInstance actor, IActorHost host)
    {
        if (!actor.IsZombie || !actor.IsAlive || !actor.LadderClimbActive || actor.Immobilized) return;
        // Z22 supplies data overrides; every other Walker uses the source defaults (0.8/0.5/90/0.5).
        var spec = actor.Definition.Ladder ?? DefaultLadderSpec;
        var ladderOriginX = BoardGeometry.PixelToGridXKeepOnBoard((int)(actor.X + 5f + actor.Altitude * 0.5f));
        if (!host.HasLadderAt(ladderOriginX, actor.Row))
        {
            actor.LadderClimbActive = false;
            actor.ComponentOwnsWalk = false;
            actor.Falling = true; // HEIGHT_FALLING from current altitude
            return;
        }
        actor.Altitude += spec.ClimbStep;
        if (actor.Speed < spec.ClimbSlowSpeedThreshold) actor.X -= spec.ClimbSlowStepX;
        if (actor.Altitude >= spec.ClimbExitAltitude)
        {
            actor.LadderClimbActive = false;
            actor.ComponentOwnsWalk = false;
            actor.Falling = true; // next awake tick StepFalling decrements altitude1/tick
        }
    }
}

/// <summary>W5 M3 Z_22 LadderZombie data-driven component (Zombie.cpp 291-302, 4074-4109).</summary>
public sealed class LadderComponent : IActorComponent
{
    private readonly LadderDefinition _spec;
    private readonly WalkDefinition? _carryWalk;
    private readonly int _placementTicks;

    public LadderComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _spec = actor.Ladder ?? new LadderDefinition();
        _placementTicks = _spec.PlaceTicks;
        if (actor.Walk is { } walk)
        {
            // Keep the same ground samples (both clips are47 frames) under the carrying clip.
            _carryWalk = new WalkDefinition
            {
                Animation = _spec.CarryWalkAnimation, AlternativeAnimation = string.Empty,
                StartFrame = walk.StartFrame, EndFrame = walk.EndFrame, FrameCount = walk.FrameCount,
                Distance = walk.Distance, GroundX = walk.GroundX, AlternativeGroundX = new(),
                PlantedRanges = walk.PlantedRanges, Scale = walk.Scale, PixelsPerUnit = walk.PixelsPerUnit,
                FixedRateFps = walk.FixedRateFps,
            };
        }
    }

    public string Type => "ladder";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.LadderPlacing = false;
        actor.LadderPlacementTicks = 0;
        actor.LadderPlacingAnimTicks = 0;
        actor.LadderPlacingAnimTime = 0f;
        actor.LadderPlacingLoopReached = false;
        actor.LadderClimbActive = false;
        actor.LadderUseCol = -1;
        actor.ComponentOwnsWalk = false;
        // R108 source order: ZombieInitialize's generic LoadReanim StartWalkAnim(0) runs
        // BEFORE the LADDER switch sets PHASE_LADDER_CARRYING. Off-board previews keep the
        // legacy idle/carry override setup; on-board actors are switched to carrying by
        // WalkerComponent.OnSpawn after the two generic speed rolls + Rand(2), then a final
        // carrying StartWalkAnim(0) rolls .79..81 without Rand(2).
        if (actor.IsPreview) BeginCarrying(actor);
        else { actor.LadderCarrying = false; actor.WalkOverride = null; }
    }

    /// <summary>R108 switch LADDER 291-302: enter PHASE_LADDER_CARRYING (install the carry walk
    /// override/states). On-board this is called by Walker.OnSpawn after LoadReanim generic
    /// rolls; Walker.StartWalkAnim(0) then performs the carrying PickRandomSpeed .79..81.</summary>
    public void BeginCarrying(ActorInstance actor)
    {
        actor.LadderCarrying = true;
        if (_carryWalk is not null) actor.WalkOverride = _carryWalk;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.LadderPlacing)
        {
            if (!actor.IsAlive || actor.Immobilized) return;
            if (actor.HeadDropped || actor.MindControlled)
            {
                // R115/R116 R10/R11: source UpdateLadder 4076-4077 returns for !mHasHead /
                // mind-controlled (never AddALadder/DetachShield/BeginClimb), but the same
                // tick's unconditional UpdateReanim still advances anim_placeladder at the
                // current source rate (24 warm / 12 chilled) to its float32 loop final hold.
                // Keep the placement completion state frozen; only the animation clock moves.
                AdvancePlacingAnim(actor, decrementPlacementCountdown: false);
                return;
            }
            actor.ComponentOwnsWalk = true;
            if (!actor.LadderPlacingLoopReached)
            {
                // R116: source UpdateLadder runs BEFORE this tick's UpdateReanim. While
                // mLoopCount is still 0 it cannot AddALadder; advance the float32 animation
                // clock (rate halves while ChilledTicks>0) for this tick's end-of-Update
                // Reanimation::Update. Completion is checked on the following tick.
                AdvancePlacingAnim(actor, decrementPlacementCountdown: true);
                return;
            }
            if (context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Ladder, out var target))
            {
                var column = PlantStackRules.CellColumn(target.X);
                if (context.Host.AddLadderAt(column, actor.Row))
                {
                    // Source order: AddALadder -> PlaySample(SOUND_LADDER_ZOMBIE) -> set
                    // height/useCol -> DetachShield -> StartWalkAnim(0). Direct sample cue
                    // (AudioDirector non-Foley Cues row), no shared board RNG draw.
                    context.Host.PlayCue("ladder_zombie");
                    // mUseLadderCol + DetachShield -> StartWalkAnim(0) and climb.
                    actor.LadderPlacing = false;
                    actor.LadderPlacingAnimTicks = 0;
                    actor.LadderPlacingAnimTime = 0f;
                    actor.LadderPlacingLoopReached = false;
                    actor.LadderCarrying = false;
                    actor.ComponentOwnsWalk = false;
                    actor.WalkOverride = null;
                    actor.ShieldHealth = 0; actor.ShieldMaxHealth = 0; actor.ShieldType = 0;
                    actor.WalkHardCutPending = true;
                    actor.Phase = ActorPhase.Walking;
                    // DetachShield 8859-8877 StartWalkAnim(0): speed reroll + Rand(2) anim_walk.
                    actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host);
                    LadderClimbRules.BeginClimb(actor, column);
                    return;
                }
            }
            // R107 source UpdateLadder 4098-4102: target disappeared before placement
            // completed -> PHASE_LADDER_CARRYING + StartWalkAnim(0). Our StartWalkAnim
            // carrying branch consumes PickRandomSpeed (.79..81) and selects anim_ladderwalk
            // WITHOUT Rand(2); restore the carry override first.
            actor.LadderPlacing = false;
            actor.LadderPlacingAnimTicks = 0;
            actor.LadderPlacingAnimTime = 0f;
            actor.LadderPlacingLoopReached = false;
            actor.ComponentOwnsWalk = false;
            actor.LadderCarrying = true;
            if (_carryWalk is not null) actor.WalkOverride = _carryWalk;
            actor.WalkHardCutPending = true;
            actor.Phase = ActorPhase.Walking;
            actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host);
            return;
        }
        // Zombie::UpdateLadder 4076-4077: dead/no-head/mind-controlled zombies never start placing.
        if (!actor.IsAlive || actor.Immobilized || actor.HeadDropped || actor.MindControlled) return;
        if (actor.LadderCarrying && actor.ShieldType == ArmorFoley.ShieldLadder && actor.ShieldHealth > 0 &&
            !actor.LadderClimbActive && !actor.Falling &&
            actor.Altitude <= 0.001f && actor.Phase is not (ActorPhase.Dying or ActorPhase.Dead))
        {
            if (context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Ladder, out _))
            {
                // R108 StopEating -> StartWalkAnim(20) before entering PLACING: UpdateLadder runs
                // before Walker.Tick, so when the phase was Attacking (food became ladder-suitable
                // externally) the carrying branch still consumes its one PickRandomSpeed draw
                // (.79..81), plays ladderwalk and never Rand(2). Then PLACING overrides clip.
                if (actor.EatingActive)
                {
                    actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host, blendTicks: 20);
                    actor.EatAnimTime = 0f; actor.EatAnimLastTime = -1f;
                }
                actor.EatingActive = false;
                actor.EatRestartPending = false; // R121: entering ladder placing interrupts the meal
                // StopEating (if any) -> PLACING: PlayZombieReanim(anim_placeladder,
                // PLAY_ONCE_AND_HOLD, blend10, 24fps) then UpdateAnimSpeed->ApplyAnimRate.
                // The same tick ends with UpdateReanim #1 (chilled entry first update is .11,
                // warm .22). Completion is gated by float32 mAnimTime>=1 / mLoopCount>0 on
                // the NEXT tick, never by the legacy nominal PlaceTicks countdown below.
                actor.LadderPlacing = true;
                actor.LadderPlacementTicks = _placementTicks; // displayed nominal countdown only (not completion)
                actor.LadderPlacingAnimTime = 0f;
                actor.LadderPlacingLoopReached = false;
                actor.LadderPlacingAnimTicks = 0;
                actor.ComponentOwnsWalk = true;
                actor.Phase = ActorPhase.Walking;
                actor.EatAnimTime = 0f; actor.EatAnimLastTime = -1f;
                actor.WalkHardCutPending = true;
                AdvancePlacingAnim(actor, decrementPlacementCountdown: false); // transition tick's UpdateReanim #1
            }
        }
    }

    /// <summary>R116 source anim_placeladder clock. Each UpdateReanim does the float32 add
    /// mAnimTime += (double)0.01f * mAnimRate / mFrameCount, where ApplyAnimRate halves the
    /// original PlaceRateFps (24→12) while ChilledTicks>0. Warm: #50=.99999958<1, #51 clamps
    /// to 1 and mLoopCount=1; chilled: #100=.99999934<1, #101 loops. LadderPlacementTicks is
    /// a legacy displayed countdown only and is never the completion oracle.</summary>
    private void AdvancePlacingAnim(ActorInstance actor, bool decrementPlacementCountdown)
    {
        if (decrementPlacementCountdown && actor.LadderPlacementTicks > 0) actor.LadderPlacementTicks--;
        if (actor.LadderPlacingLoopReached) return;
        var animRate = _spec.PlaceRateFps * (actor.ChilledTicks > 0 ? 0.5f : 1f);
        var frames = Math.Max(1, _spec.PlaceFrameCount);
        var next = (float)((double)actor.LadderPlacingAnimTime + (double)0.01f * (double)animRate / (double)frames);
        actor.LadderPlacingAnimTicks++;
        if (next >= 1.0f)
        {
            actor.LadderPlacingLoopReached = true;
            actor.LadderPlacingAnimTime = 1.0f; // REANIM_PLAY_ONCE_AND_HOLD clamp
        }
        else actor.LadderPlacingAnimTime = next;
    }
}
