using System;

namespace PVZGodotZP.Actors;

/// <summary>W5 M8 Z_25 IMP thrown flight (Zombie.cpp 2293-2320): PHASE_IMP_GETTING_THROWN71:
/// velZ-=.05; altitude+=velZ; X-=velX; altitude<=0 -> LANDING72 anim_land@24fps; loop done ->
/// normal0 + StartWalkAnim0. Normal on-board Imp remains ordinary walker/eater. Thrown/LANDING
/// damage immune via ActorInstance.ApplyDamage and snapshot EffectedByDamage gate.</summary>
public sealed class ImpComponent : IActorComponent, IPreTickActorComponent
{
    public const int StateNormal = 0;
    public const int StateThrown = 71;
    public const int StateLanding = 72;
    private readonly float _gravity; private readonly float _landRate; private readonly float _landFrames;
    public ImpComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = actor; _gravity = definition.GetFloat("gravity", 0.05f);
        _landRate = definition.GetFloat("landRateFps", 24f); _landFrames = definition.GetFloat("landFrames", 6f);
    }
    public string Type => "imp";
    public void OnSpawn(ActorInstance actor, ActorContext context)
    { _ = context; actor.State = StateNormal; actor.ImpVelocityX = 0f; actor.ImpVelocityZ = 0f; actor.ImpLandingAnimationTime = 0f; actor.ComponentOwnsWalk = false; }
    public void PreTick(ActorInstance actor, ActorContext context)
    { _ = context; actor.ComponentOwnsWalk = actor.State is StateThrown or StateLanding; }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead) return;
        if (actor.State == StateThrown)
        {
            actor.ImpVelocityZ -= _gravity;
            actor.Altitude += actor.ImpVelocityZ;
            actor.X -= actor.ImpVelocityX;
            if (actor.Altitude <= 0f)
            { actor.Altitude = 0f; actor.State = StateLanding; actor.ImpLandingAnimationTime = 0f; actor.ComponentOwnsWalk = true; }
            return;
        }
        if (actor.State == StateLanding)
        {
            actor.ImpLandingAnimationTime = Math.Min(1f, actor.ImpLandingAnimationTime + _landRate / (_landFrames * 100f));
            if (actor.ImpLandingAnimationTime >= 1f)
            { actor.State = StateNormal; actor.ImpLandingAnimationTime = 0f; actor.ComponentOwnsWalk = false; actor.Phase = ActorPhase.Walking; actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host, 0); }
        }
    }
}
