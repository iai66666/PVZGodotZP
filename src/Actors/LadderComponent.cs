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
    public static void BeginClimb(ActorInstance actor, int column)
    {
        actor.LadderClimbActive = true;
        actor.ComponentOwnsWalk = true;
        actor.LadderUseCol = column;
        actor.Falling = false;
        actor.Phase = ActorPhase.Walking;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
    }

    /// <summary>Called from Walker's Attacking branch right after FindPlantTarget. Source
    /// Zombie::EatPlant 7044-7055: a live ladder in the food's cell makes every non-Digger
    /// zombie StopEating; only normal-height not-yet-used column starts HEIGHT_UP_LADDER.</summary>
    public static bool TryStopForLadder(ActorInstance actor, ActorTarget food, IActorHost host)
    {
        if (!actor.IsZombie || actor.Definition.Digger is not null) return false;
        var column = PlantStackRules.CellColumn(food.X);
        if (!host.HasLadderAt(column, food.Row)) return false;
        // StopEating: clear Attacking to Walking; no extra RNG when not actually eating.
        var wasEating = actor.Phase == ActorPhase.Attacking;
        actor.Phase = ActorPhase.Walking;
        actor.EatAnimTime = 0f; actor.EatAnimLastTime = -1f;
        if (!actor.LadderClimbActive && !actor.Falling && actor.Altitude <= 0.001f &&
            actor.LadderUseCol != column)
            BeginClimb(actor, column);
        _ = wasEating;
        return true;
    }

    /// <summary>UpdateClimbingLadder 4404-4433. Runs once per awake Battle tick before the
    /// phase components; ComponentOwnsWalk keeps Walker from adding ordinary movement/eat.</summary>
    public static void StepClimb(ActorInstance actor, IActorHost host)
    {
        if (!actor.IsZombie || !actor.IsAlive || !actor.LadderClimbActive || actor.Immobilized) return;
        var ladderOriginX = BoardGeometry.PixelToGridXKeepOnBoard((int)(actor.X + 5f + actor.Altitude * 0.5f));
        if (!host.HasLadderAt(ladderOriginX, actor.Row))
        {
            actor.LadderClimbActive = false;
            actor.ComponentOwnsWalk = false;
            actor.Falling = true; // HEIGHT_FALLING from current altitude
            return;
        }
        actor.Altitude += 0.8f;
        if (actor.Speed < 0.5f) actor.X -= 0.5f;
        if (actor.Altitude >= 90f)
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
        actor.LadderCarrying = true;
        actor.LadderPlacing = false;
        actor.LadderPlacementTicks = 0;
        actor.LadderClimbActive = false;
        actor.LadderUseCol = -1;
        actor.ComponentOwnsWalk = false;
        if (_carryWalk is not null) actor.WalkOverride = _carryWalk;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.Immobilized) return;
        if (actor.LadderPlacing)
        {
            actor.ComponentOwnsWalk = true;
            actor.LadderPlacementTicks--;
            if (actor.LadderPlacementTicks > 0) return;
            if (context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Ladder, out var target))
            {
                var column = PlantStackRules.CellColumn(target.X);
                if (context.Host.AddLadderAt(column, actor.Row))
                {
                    // AddALadder + mUseLadderCol + DetachShield -> StartWalkAnim(0) and climb.
                    actor.LadderPlacing = false;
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
            // Target disappeared before placement completed -> back to carrying with ladderwalk.
            actor.LadderPlacing = false;
            actor.ComponentOwnsWalk = false;
            if (_carryWalk is not null) actor.WalkOverride = _carryWalk;
            actor.WalkHardCutPending = true;
            actor.Phase = ActorPhase.Walking;
            return;
        }
        if (actor.LadderCarrying && !actor.LadderClimbActive && !actor.Falling &&
            actor.Altitude <= 0.001f && actor.Phase is not (ActorPhase.Dying or ActorPhase.Dead))
        {
            if (context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Ladder, out _))
            {
                // StopEating (if any) -> PLACING, anim_placeladder PLAY_ONCE_AND_HOLD @24fps.
                actor.LadderPlacing = true;
                actor.LadderPlacementTicks = _placementTicks;
                actor.ComponentOwnsWalk = true;
                actor.Phase = ActorPhase.Walking;
                actor.EatAnimTime = 0f; actor.EatAnimLastTime = -1f;
                actor.WalkHardCutPending = true;
            }
        }
    }
}
