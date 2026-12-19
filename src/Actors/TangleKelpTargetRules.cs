using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-4 P_20 TANGLE_KELP target rules. Source: PvZ-Portable Plant.cpp:4771-4906
/// FindTargetZombie + Zombie.cpp:8088-8181 EffectedByDamage + Zombie.cpp:6927-6967
/// CheckForPool + Zombie.cpp:8431-8447 IsTangleKelpTarget.
/// The caller passes every value from the actor's tangleKelp component; nothing here
/// inspects a level id or a seed/actor id. Every pool-capable family owns mInPool: ordinary
/// walkers set it in CheckForPool, Snorkel/Dolphin in their phase machines.
/// </summary>
public static class TangleKelpTargetRules
{
    /// <summary>Zombie::CheckForPool's aIsPoolSquare predicate (6927-6967): both forward
    /// points land on a pool square and mX &lt; 680. On a pool row every column 0..8 is a pool
    /// square, so the two PixelToGridX checks reduce to the left lawn edge. This predicate is
    /// only the transition trigger; all live consumers read the stored mInPool flag.</summary>
    public const float PoolEntryMaxX = 680f;
    public const float PoolLeftMinX = -5f; // mX + 45 >= LawnXMin(40)

    public static bool IsPoolSquareForCheck(ActorInstance zombie, IActorHost host)
    {
        if (!host.IsWaterRow(zombie.Row))
            return false;
        return zombie.X < PoolEntryMaxX && zombie.X >= PoolLeftMinX;
    }

    /// <summary>Original mInPool flag (Zombie.cpp CheckForPool/UpdateZombiePool and the
    /// Snorkel/Dolphin pools). No positional substitute: a zombie frozen at the water edge has
    /// not entered (InPool=false), a rising OUT_OF_POOL zombie remains in pool until altitude 0.</summary>
    public static bool IsInPool(ActorInstance zombie, IActorHost host)
    {
        _ = host;
        return zombie.InPool;
    }

    /// <summary>Zombie::IsTangleKelpTarget (8431-8447): HEIGHT_DRAGGED_UNDER or a live
    /// TangleKelp whose mTargetZombieID is this zombie. Both are stored on the zombie when
    /// the plant locks/releases it (TangleKelpGrabberHandle / TangleKelpDraggedUnder).</summary>
    public static bool IsTangleKelpTarget(ActorInstance zombie) =>
        zombie.TangleKelpDraggedUnder || zombie.TangleKelpGrabberHandle != 0;

    /// <summary>Plant::FindTargetZombie 4771-4794: only POTATOMINE, CHOMPER and TANGLEKELP
    /// skip candidates that are already a TangleKelp target. Shooters/fume/squash keep the
    /// original rules (Squash has its own unconditional Plant.cpp 1438 exclusion).</summary>
    public static bool PlantSkipsTangleKelpTarget(ActorInstance plant) =>
        plant.Definition.HasComponent("proximityMine") ||
        plant.Definition.HasComponent("meleeConsume") ||
        plant.Definition.HasComponent("tangleKelp");

    /// <summary>Plant::FindTargetZombie(mRow, WEAPON_PRIMARY) for SEED_TANGLEKELP:
    /// GetDamageRangeFlags = 5 (Ground|Submerged); GetPlantAttackRect = [mX, mX+mWidth].
    /// Source skip order: dead -&gt; same row -&gt; !mHasHead || IsTangleKelpTarget() -&gt;
    /// EffectedByDamage -&gt; TANGLEKELP &amp;&amp; !mInPool -&gt; signed horizontal overlap &lt; 0 -&gt;
    /// highest weight -aZombieRect.mX (leftmost zombie rect wins; earliest in board order on
    /// a tie because the source only replaces on a strictly greater weight).</summary>
    public static ActorInstance? FindTarget(
        ActorInstance plant, IReadOnlyList<ActorInstance> zombies, IActorHost host,
        DamageRangeFlags rangeFlags, float attackOffsetX, float attackWidth)
    {
        var attackLeft = plant.X + attackOffsetX;
        var attackRight = attackLeft + attackWidth;
        ActorInstance? best = null;
        var bestWeight = float.NegativeInfinity;
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            if (zombie is null || ReferenceEquals(zombie, plant) || !zombie.IsZombie || !zombie.IsAlive)
                continue;
            if (zombie.Row != plant.Row)
                continue;
            // aZombie->mDead + !aZombie->mHasHead; TangleKelpTarget is skipped for TANGLEKELP.
            if (zombie.HeadDropped || IsTangleKelpTarget(zombie))
                continue;
            if (!CombatEligibility.EffectedByDamage(zombie, rangeFlags))
                continue;
            // Source 4876: (mSeedType == SEED_TANGLEKELP && !aZombie->mInPool) continue.
            if (!IsInPool(zombie, host))
                continue;
            var body = ZombieBodySpan.From(zombie);
            if (RangedAttackTargetRules.Overlap(attackLeft, attackRight, zombie.X, body) < 0f)
                continue;
            var weight = -(zombie.X + body.Left); // -aZombieRect.mX
            if (best is null || weight > bestWeight)
            {
                best = zombie;
                bestWeight = weight;
            }
        }
        return best;
    }
}
