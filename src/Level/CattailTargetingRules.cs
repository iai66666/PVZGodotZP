using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.29: single source of truth for Cattail target selection. Mirrors 1051
/// Plant::FindTargetZombie CATTAIL special 4771-4906 / ActorSceneBridge.TryGetCattailTarget:
/// all rows; IsZombie + IsAlive + EffectedByDamage(flags); weight =
/// -Distance2D(anchor, zombieRect centre) + 10000 when Flying; strict &gt; keeps the first
/// actor in board order on ties. Used by fresh firing (anchor = Cattail plant centre) and by
/// in-flight HomingSpike retargeting (anchor = live owner Cattail centre, else projectile pos).
/// </summary>
public static class CattailTargetingRules
{
    public const float PlantCenterOffset = 40f;
    public const float FlyingWeightBonus = 10000f;
    public const float TargetVerticalCenter = 57.5f;

    public static ActorSnapshot? Select(IReadOnlyList<ActorSnapshot> snapshots,
        float anchorX, float anchorY, DamageRangeFlags flags)
    {
        ActorSnapshot? best = null;
        var bestWeight = float.NegativeInfinity;
        for (var i = 0; i < snapshots.Count; i++)
        {
            var snapshot = snapshots[i];
            if (!snapshot.IsZombie || !snapshot.IsAlive || !snapshot.EffectedByDamage(flags))
                continue;
            var cx = snapshot.X + snapshot.Body.Left + snapshot.Body.Width / 2f;
            var cy = snapshot.Y - snapshot.Altitude + snapshot.BodyTopOffset + TargetVerticalCenter;
            var dx = anchorX - cx;
            var dy = anchorY - cy;
            var weight = -MathF.Sqrt(dx * dx + dy * dy) +
                         (snapshot.Flying ? FlyingWeightBonus : 0f);
            if (best is null || weight > bestWeight)
            {
                best = snapshot;
                bestWeight = weight;
            }
        }
        return best;
    }

    public static (float X, float Y) TargetCenter(ActorSnapshot snapshot) =>
        (snapshot.X + snapshot.Body.Left + snapshot.Body.Width / 2f,
         snapshot.Y - snapshot.Altitude + snapshot.BodyTopOffset + TargetVerticalCenter);
}
