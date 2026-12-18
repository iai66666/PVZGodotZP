using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

public sealed class VaultComponent : IActorComponent
{
    public VaultComponent(ComponentDefinition definition, ActorDefinition actorDefinition)
    {
        Spec = actorDefinition.Vault;
        DurationTicks = Spec?.JumpDurationTicks ?? Math.Max(1, definition.GetInt("durationTicks", 60));
        LandOffsetX = Math.Max(1, definition.GetInt("landOffsetX", 100));
    }

    /// <summary>Typed top-level actorDefinition.Vault; null keeps the legacy params fallback.</summary>
    public VaultDefinition? Spec { get; }
    public int DurationTicks { get; }
    public int LandOffsetX { get; }
    public string Type => "vault";
    public void OnSpawn(ActorInstance actor, ActorContext context) { }
    public void Tick(ActorInstance actor, ActorContext context) { }
}
