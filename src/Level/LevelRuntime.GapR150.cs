using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    /// <summary>R150: route a projectile/impact/cob particle through the owning actor's existing
    /// ActorEventType.Particle handler (same ParticleCatalog/ParticleEffectNode path as
    /// component particles; owner may be dead? then no event consumer).</summary>
    private void ReportOwnerParticle(long ownerHandle, string particle, float worldX, float worldY, int zIndex)
    {
        if (ownerHandle == 0 || Bridge is not ActorSceneBridge scene) return;
        var owner = scene.TryGetActorState((int)ownerHandle);
        if (owner is null) return;
        scene.ReportActorEvent(new ActorEvent(ActorEventType.Particle, owner.Handle, owner.ActorId, 0,
            zIndex, 0, 0, worldX, worldY, 0, particle));
    }
}
