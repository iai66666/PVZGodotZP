using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    /// <summary>R150: route a projectile/impact/cob particle through the owning actor's existing
    /// ActorEventType.Particle handler (same ParticleCatalog/ParticleEffectNode path as
    /// component particles; owner may be dead? then no event consumer).</summary>
    /// <summary>R151 M5/F-07 Board.cpp9404-9417: kill ladders in the (2*range+1)^2 grid
    /// square centered on PixelToGridKeepOnBoard(impact cx,cy). GridItemDie removes ladder only.</summary>
    private int KillLaddersInCobSquare(float worldX, float worldY, int range) =>
        ClearLaddersInGridSquare(worldX, worldY, range);

    /// <summary>R163 Board::KillAllZombiesInRadius 9402-9417: kill every GRIDITEM_LADDER in the
    /// (2*range+1)^2 grid square centered on PixelToGridXKeepOnBoard(theX) /
    /// PixelToGridYKeepOnBoard(theX, theY). Shared by the radial ExplosionSpec path and the
    /// R151 Cob Cannon square (same source function/cell conversion). GridItemDie removes only
    /// the ladder, never a plant.</summary>
    public int ClearLaddersInGridSquare(float worldX, float worldY, int range)
    {
        var gx = BoardGeometry.PixelToGridXKeepOnBoard((int)worldX);
        var gy = BoardGeometry.PixelToGridYKeepOnBoard((int)worldX, (int)worldY, Plan.Terrain, Plan.Rows);
        var removed = 0;
        for (var i = _ladders.Count - 1; i >= 0; i--)
        {
            var ladder = _ladders[i];
            if (!ladder.IsAlive || Math.Abs(ladder.Column - gx) > range || Math.Abs(ladder.Row - gy) > range) continue;
            ladder.IsAlive = false;
            _ladders.RemoveAt(i);
            removed++;
        }
        return removed;
    }

    private void ReportOwnerParticle(long ownerHandle, string particle, float worldX, float worldY, int zIndex)
    {
        if (ownerHandle == 0 || Bridge is not ActorSceneBridge scene) return;
        var owner = scene.TryGetActorState((int)ownerHandle);
        if (owner is null) return;
        scene.ReportActorEvent(new ActorEvent(ActorEventType.Particle, owner.Handle, owner.ActorId, 0,
            zIndex, 0, 0, worldX, worldY, 0, particle));
    }
}
