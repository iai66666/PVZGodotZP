using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>W5 P_34 FLOWER_POT component. Source Plant.cpp 467-472: in-play FlowerPot starts
/// STATE_FLOWERPOT_INVULNERABLE (enum 47) with mStateCountdown=100. UpdateAbilities 2547-2548
/// decrements mStateCountdown before UpdateFlowerPot 1623-1627 clears the state at zero.
/// EatPlant 7057-7072 still enters the eating pose but does not bite while that state is active
/// (ported by CanBeEaten=false, which only gates the bite/flash and never target selection).
/// Also owns the covered-pot animation rate: 0 while another live plant stands on it
/// (Plant.cpp 495-500), re-rolled RandRangeFloat(10,15) when uncovered (Plant::Die 4955-4963).</summary>
public sealed class FlowerPotComponent : IActorComponent
{
    public const int NotReadyState = 0; // STATE_NOTREADY
    public const int InvulnerableState = 47; // STATE_FLOWERPOT_INVULNERABLE (Plant.h 106)
    public const int InvulnerableTicks = 100;
    private bool _covered;

    public string Type => "flowerpot";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _covered = false;
        if (actor.IsPreview)
            return;
        actor.State = InvulnerableState;
        actor.StateTimer = InvulnerableTicks;
        actor.CanBeEaten = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview)
            return;
        if (actor.State == InvulnerableState)
        {
            if (actor.StateTimer > 0)
                actor.StateTimer--;
            if (actor.StateTimer == 0)
            {
                actor.State = NotReadyState;
                actor.CanBeEaten = true;
            }
        }
        var column = BoardGeometry.PixelToGridX((int)MathF.Floor(actor.X));
        var covered = context.Host.HasPlantAbovePotAt(column, actor.Row);
        if (covered)
        {
            if (!_covered || actor.BodyAnimationRateFps > 0f)
                actor.BodyAnimationRateFps = 0f;
            _covered = true;
        }
        else if (_covered)
        {
            // R83 REVIEW19-MECH-01: the 10..15 re-roll was moved to Plant::Die equivalent
            // (ActorInstance.RequestRemove -> RerollForUncoveredPotAfterPlantDeath) so it happens
            // synchronously on death, not one 100Hz tick later inside this component. Only keep
            // the visual covered flag in sync here; never draw RNG on this delayed transition.
            _covered = false;
        }
    }

    /// <summary>R83 / Plant.cpp 4955-4963 Plant::Die: after mDead() removes dying from the
    /// live plant set, if the Bungee-order top plant of this cell is a live FlowerPot (a pot
    /// that was just uncovered), set its rate to RandRangeFloat(10,15) on the shared board RNG
    /// at this exact death point. Called from ActorInstance.RequestRemove after its alive flags
    /// are cleared, covering every plant death path.</summary>
    public static bool RerollForUncoveredPotAfterPlantDeath(ActorInstance dying, IActorHost host)
    {
        if (dying is null || host is null || !dying.IsPlant || dying.IsPreview || dying.Row < 0)
            return false;
        // R84 REVIEW20-MECH-01: Plant::Die uses the invariant mPlantCol, NOT dying.X. Squash
        // jumps from its planted column to the landing column while mPlantCol stays fixed;
        // GetTopPlantAt must look up the original pot column (landing-column pot must not roll).
        var column = PlantStackRules.CellColumn(dying);
        var top = PlantStackRules.GetTopPlantAt(host.PlantInstances, column, dying.Row, PlantPriority.BungeeOrder);
        if (top is null || ReferenceEquals(top, dying) || !top.IsAlive || top.IsPreview ||
            !top.Definition.HasComponent("flowerpot"))
            return false;
        var component = top.GetComponent<FlowerPotComponent>();
        if (component is null)
            return false;
        // Source: aPotReanim->mAnimRate = RandRangeFloat(10.0f, 15.0f).
        top.BodyAnimationRateFps = 10f + (float)host.Rng.NextFloatRange(5f);
        component._covered = false;
        return true;
    }
}
