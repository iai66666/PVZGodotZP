using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-4 P_20 TANGLE_KELP target rules. Source: PvZ-Portable Plant.cpp:4771-4906
/// FindTargetZombie + Zombie.cpp:8088-8181 EffectedByDamage + Zombie.cpp:6927-6967
/// CheckForPool + Zombie.cpp:8431-8447 IsTangleKelpTarget.
/// The caller passes every value from the actor's tangleKelp component; nothing here
/// inspects a level id or a seed/actor id. The single capability check
/// HasComponent("snorkel") selects the source's mInPool state machine rather than the
/// positional CheckForPool approximation used for ordinary zombies (the Snorkel owns
/// mInPool itself from INTO_POOL completion until OUT_OF_POOL finishes).
/// </summary>
public static class TangleKelpTargetRules
{
    /// <summary>Zombie::CheckForPool (6927-6967): both forward points on a pool square and
    /// mX &lt; 680. On a pool row every column 0..8 is a pool square, so the two
    /// PixelToGridX checks reduce to the left lawn edge. Ordinary zombies do not keep an
    /// mInPool flag in this runtime; their positional predicate matches the source value
    /// whenever CheckForPool has run (the same X&lt;680 boundary already drives the 3-1
    /// waterline clip).</summary>
    public const float PoolEntryMaxX = 680f;
    public const float PoolLeftMinX = -5f; // mX + 45 >= LawnXMin(40)

    public static bool IsInPool(ActorInstance zombie, IActorHost host)
    {
        if (!host.IsWaterRow(zombie.Row))
            return false;
        // r116 3-8: the dolphin rider owns mInPool from the end of INTO_POOL until OUT_OF_POOL
        // finishes (Zombie.cpp 1846/1931, UpdateZombiePool 3277-3281): same as Snorkel.
        if (zombie.Definition.HasComponent("snorkel") || zombie.Definition.HasComponent("dolphinrider"))
            return zombie.InPool;
        return zombie.X < PoolEntryMaxX && zombie.X >= PoolLeftMinX;
    }

    /// <summary>Zombie::IsTangleKelpTarget (8431-8447): HEIGHT_DRAGGED_UNDER or a live
    /// TangleKelp whose mTargetZombieID is this zombie. Both are stored on the zombie when
    /// the plant locks/releases it (TangleKelpGrabberHandle / TangleKelpDraggedUnder).</summary>
    public static bool IsTangleKelpTarget(ActorInstance zombie) =>
        zombie.TangleKelpDraggedUnder || zombie.TangleKelpGrabberHandle != 0;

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
            if (!CombatEligibility.EffectedByDamage(zombie.Phase, zombie.MindControlled, rangeFlags))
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
