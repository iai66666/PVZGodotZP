using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-2 P18 SQUASH target/geometry rules (PvZ-Portable Plant.cpp:1405-1582,
/// Zombie.cpp:8305-8323, 3939-4028; GOTY layout identical):
///   Squash attack rect = [mX+20, mX+65] x [mY, mY+80] (mWidth=80, mHeight=80);
///   target scan uses signed horizontal overlap against the data ZombieBodySpan;
///   closest = smallest -overlap; trigger distance 70 px, or 110 px when mIsEating;
///   a headed, damageable same-row zombie is eligible; target-lock handle wins if it
///   still passes every condition; damage rect accepts overlap &gt; 0, or &gt; -20 for
///   the data-declared football body (Melee.squashOverlapThreshold).
/// All coordinates mirror the source integer Rect arithmetic. No actor, seed or level id
/// is consulted: football threshold/shift and the vault shift are data/component values.
/// </summary>
public static class SquashTargetRules
{
    public static int ZombieIntegerX(ActorInstance zombie) => (int)MathF.Truncate(zombie.X);

    public static int ZombieRectLeft(ActorInstance zombie)
    {
        var body = ZombieBodySpan.From(zombie);
        return ZombieIntegerX(zombie) + (int)MathF.Truncate(body.Left);
    }

    public static int ZombieRectRight(ActorInstance zombie)
    {
        var body = ZombieBodySpan.From(zombie);
        return ZombieIntegerX(zombie) + (int)MathF.Truncate(body.Left + body.Width);
    }

    /// <summary>GetRectOverlap(attackRect, zombieRect), horizontal-only source formula.</summary>
    public static int HorizontalOverlap(int attackLeft, int attackRight, ActorInstance zombie) =>
        Math.Min(attackRight, ZombieRectRight(zombie)) - Math.Max(attackLeft, ZombieRectLeft(zombie));

    /// <summary>
    /// Zombie::ZombieTargetLeadX(theTime) for the cases represented by this runtime:
    /// body-rect centre - chilled/movement-adjusted mVelX * time. ZombieNotWalking
    /// (eating, ice-immobilized, or the phase components that set WalkBlocked) zeroes
    /// the velocity; backward walking negates it. The centre uses source integer /2.
    /// </summary>
    public static float ZombieTargetLeadX(ActorInstance zombie, float timeTicks)
    {
        var speed = zombie.Speed;
        if (zombie.ChilledTicks > 0)
            speed *= zombie.ChillSpeedFactor;
        if (zombie.MindControlled)
            speed = -speed;
        if (zombie.IsEating || zombie.IceTrapTicks > 0 || zombie.WalkBlocked)
            speed = 0f;
        var body = ZombieBodySpan.From(zombie);
        var currentCenter = ZombieIntegerX(zombie) + (int)MathF.Truncate(body.Left) +
                           ((int)MathF.Truncate(body.Width) / 2);
        return currentCenter - speed * timeTicks;
    }

    /// <summary>
    /// Plant::FindSquashTarget (Plant.cpp:1425-1482), including target-handle persistence.
    /// Excludes TangleKelp-held zombies and every still-sledding Bobsled team member
    /// (Plant.cpp 1438/1451); Snorkel/Dolphin pool states use their live phases.
    /// Vaulting is already excluded by DamageRangeFlags=13 (no OffGround bit).
    /// </summary>
    public static ActorInstance? FindTarget(
        ActorInstance plant, IReadOnlyList<ActorInstance> zombies, DamageRangeFlags rangeFlags,
        float attackOffsetX, float attackWidth, float nonEatingRange, float eatingRange,
        float vaultTargetShift)
    {
        var plantX = (int)MathF.Truncate(plant.X);
        var attackLeft = plantX + (int)MathF.Truncate(attackOffsetX);
        var attackRight = attackLeft + (int)MathF.Truncate(attackWidth);
        ActorInstance? closest = null;
        var closestRange = 0;
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            if (zombie is null || ReferenceEquals(zombie, plant) || !zombie.IsZombie || !zombie.IsAlive)
                continue;
            if (zombie.Row != plant.Row || zombie.HeadDropped)
                continue;
            // Plant.cpp 1438/1451: !IsTangleKelpTarget() and !IsBobsledTeamWithSled().
            // These apply before the cached TargetHandle priority, so a target grabbed after
            // lock is no longer kept.
            if (TangleKelpTargetRules.IsTangleKelpTarget(zombie) || zombie.IsBobsledTeamWithSled)
                continue;
            // r116 3-3 Plant.cpp:1447 explicit SNORKEL_INTO_POOL exclusion (off-ground dive is
            // not a squash target). Once submerged (WALKING_IN_POOL) the source uses
            // EffectedByDamage(13) whose SUBMERGED bit DOES include the Snorkel; the damage
            // pass below repeats that same test (Plant.cpp:1414).
            // r116 3-8 Plant.cpp:1447-1450 also excludes SNORKEL_INTO_POOL, DOLPHIN_INTO_POOL,
            // DOLPHIN_RIDING and DOLPHIN_IN_JUMP from the squash target scan.
            if (zombie.Phase is ActorPhase.EnteringPool or ActorPhase.DolphinIntoPool
                or ActorPhase.DolphinRiding or ActorPhase.DolphinInJump)
                continue;
            if (!CombatEligibility.EffectedByDamage(zombie, rangeFlags))
                continue;
            var zombieLeft = ZombieRectLeft(zombie);
            var zombieRight = ZombieRectRight(zombie);
            // Source clause: PHASE_POLEVAULTER_PRE_VAULT is only targetable before it
            // reaches the squash attack rect's left edge; the general clause excludes
            // PRE_VAULT, IN_VAULT and not-yet-landed vaulters.
            var preVault = zombie.InPreVaultPhase && !zombie.Vaulted;
            if (preVault && zombieLeft >= attackLeft)
                continue;
            var overlap = Math.Min(attackRight, zombieRight) - Math.Max(attackLeft, zombieLeft);
            var range = -overlap;
            var maxRange = zombie.IsEating ? eatingRange : nonEatingRange;
            if (range > maxRange)
                continue;
            // Source facing gate: walking backwards (mind-controlled, already excluded by
            // rangeFlags=13) or the zombie's right edge touching its plant-side anchor.
            var facingPlantX = attackLeft;
            var zombieData = zombie.Definition.Melee;
            if (zombieData is not null && zombieData.SquashTargetShift != 0f)
                facingPlantX -= (int)MathF.Truncate(zombieData.SquashTargetShift);
            else if (zombie.Definition.Vault is not null && (preVault || zombie.Vaulted))
                facingPlantX -= (int)MathF.Truncate(vaultTargetShift);
            if (!zombie.MindControlled && zombieRight < facingPlantX)
                continue;
            if (zombie.Handle == plant.TargetHandle)
                return zombie;
            if (closest is null || range < closestRange)
            {
                closest = zombie;
                closestRange = range;
            }
        }
        return closest;
    }

    /// <summary>
    /// Plant::DoSquashDamage per-zombie geometry: GetRectOverlap(attackRect,zombieRect) &gt;
    /// threshold. Threshold is 0 normally and -20 for the actor whose data declares
    /// Melee.squashOverlapThreshold=-20 (original ZOMBIE_FOOTBALL test in Plant.cpp:1417).
    /// </summary>
    public static bool HitsForDamage(in SquashDamageSpec spec, ActorInstance zombie)
    {
        if (!zombie.IsZombie || !zombie.IsAlive || zombie.Row != spec.Row || spec.Damage <= 0)
            return false;
        if (!CombatEligibility.EffectedByDamage(zombie, spec.RangeFlags))
            return false;
        var overlap = HorizontalOverlap((int)spec.AttackLeft, (int)spec.AttackRight, zombie);
        var threshold = zombie.Definition.Melee?.SquashOverlapThreshold ?? 0f;
        return overlap > threshold;
    }
}
