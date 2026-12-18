using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Body health is owned by <see cref="ActorInstance"/>; this component marks the actor as damageable.</summary>
public sealed class HealthComponent : IActorComponent
{
    public string Type => "health";
    public void OnSpawn(ActorInstance actor, ActorContext context) { }
    public void Tick(ActorInstance actor, ActorContext context) { }
}
