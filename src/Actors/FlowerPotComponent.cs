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
            // Plant::Die 4962: aPotReanim->mAnimRate = RandRangeFloat(10.0f, 15.0f).
            actor.BodyAnimationRateFps = 10f + (float)context.Rng.NextFloatRange(5f);
            _covered = false;
        }
    }
}
