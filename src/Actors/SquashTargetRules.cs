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
/// is consulted: football threshold/shift and the vault/dolphin shift are data/component values.
/// r124: the facing gate now carries the full Plant.cpp:1458-1463 aPlantX -= 60 list:
///   POLEVAULTER_POST_VAULT (Vaulted), POLEVAULTER_PRE_VAULT (InPreVaultPhase),
///   DOLPHIN_WALKING_IN_POOL (DolphinPhase==WalkingInPool), ZOMBIE_IMP, ZOMBIE_FOOTBALL
///   (Melee.squashTargetShift) and IsScaryPotterLevel(); plus the IsWalkingBackwards() OR.
///   Z_15 WalkingInPool was the missing branch: a dolphin rider that has jumped over the
///   Squash sits to its LEFT with body [X+20,X+62]; the 60 px inset lets the Squash lock it
///   and choose anim_lookleft. The inset is NOT an extended scan range: overlap/range stays
///   the source -GetRectOverlap &lt;= 70/110 on the unchanged [mX+20,mX+65] attack rect.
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
        if (IsWalkingBackwards(zombie))
            speed = -speed;
        if (zombie.IsEating || zombie.IceTrapTicks > 0 || zombie.WalkBlocked || StarTargetRules.IsNotWalking(zombie))
            speed = 0f;
        var body = ZombieBodySpan.From(zombie);
        var currentCenter = ZombieIntegerX(zombie) + (int)MathF.Truncate(body.Left) +
                           ((int)MathF.Truncate(body.Width) / 2);
        return currentCenter - speed * timeTicks;
    }

    /// <summary>
    /// Zombie::IsWalkingBackwards (Zombie.cpp:5081-5109) for the modelled zombies: all
    /// mind-controlled actors plus DIGGER RISING/STUNNED/WALKING (Z_18 implemented since r150).
    /// Shared with ZombieBodySpan.From so the facing OR clause and mirror agree. The
    /// HEIGHT_ZOMBIQUARIUM branch (Zombie.cpp 4985-4991) lives on the dedicated Zombiquarium
    /// zombie (ZombiquariumZombie.IsWalkingBackwards, velZ &lt; pi/2 or &gt; 3pi/2); shared
    /// board actors never carry that height. Z_20 YETI is implemented in
    /// ZombieAttackRules.IsWalkingBackwards (Definition.Yeti &amp;&amp; !HasObject; World4Yeti). NOTE: IsWalkingBackwards does
    /// NOT by itself make a zombie a Squash target: FindSquashTarget first calls
    /// EffectedByDamage(13) and flags 13 has no DAMAGES_ONLY_MINDCONTROLLED bit.
    /// </summary>
    public static bool IsWalkingBackwards(ActorInstance zombie) => ZombieAttackRules.IsWalkingBackwards(zombie);

    /// <summary>
    /// Plant.cpp:1457-1463: aPlantX = attackRect.mX; then -= 60 when mZombiePhase is
    /// PHASE_POLEVAULTER_POST_VAULT, PHASE_POLEVAULTER_PRE_VAULT or
    /// PHASE_DOLPHIN_WALKING_IN_POOL, or mZombieType is ZOMBIE_IMP / ZOMBIE_FOOTBALL, or
    /// mApp-&gt;IsScaryPotterLevel(). The port keeps FOOTBALL's value in Melee.squashTargetShift
    /// (Z_08=60); the vault phases and DOLPHIN_WALKING_IN_POOL use the Squash component's
    /// vaultTargetShift data value (60). Z_25 IMP and the vasebreaker/Scary Potter mode are
    /// V128-51: Z_25 IMP (LegacyId IMP) also takes the 60px shift, which this pure rule used to
    /// omit (port actors.json Z_25 has melee=null so no Melee.SquashTargetShift). Scary Potter
    /// is passed in by the caller; both are 60px in Plant.cpp:1454-1461.
    /// PRE_VAULT and POST_VAULT are InPreVaultPhase and Vaulted respectively (IN_VAULT is
    /// already excluded by rangeFlags=13 before this gate).
    /// </summary>
    public static int FacingPlantX(int attackLeft, ActorInstance zombie, bool preVault, int specialTargetShift,
        bool scaryPotterLevel = false)
    {
        if (zombie.Definition.Melee is { } melee && melee.SquashTargetShift != 0f)
            return attackLeft - (int)MathF.Truncate(melee.SquashTargetShift);
        var isImp = string.Equals(zombie.Definition.LegacyId, "IMP", StringComparison.OrdinalIgnoreCase);
        var shifted = scaryPotterLevel || isImp
            || (zombie.Definition.Vault is not null && (preVault || zombie.Vaulted))
            || (zombie.Definition.DolphinRider is not null && zombie.DolphinPhase == DolphinRiderPhase.WalkingInPool);
        return shifted ? attackLeft - specialTargetShift : attackLeft;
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
        float vaultTargetShift, bool scaryPotterLevel = false)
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
            // R162 B follow-up: Plant.cpp 1414/1437-1438 admit ZOMBIE_BOSS from any row.
            if (!ZombieAttackRules.TargetRowMatches(zombie.Row, zombie.IsBossZombie, plant.Row) || zombie.HeadDropped)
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
            // Source facing gate (Plant.cpp:1457-1465): aPlantX = attackRect.mX minus 60
            // for the listed phases/types (r124 adds DOLPHIN_WALKING_IN_POOL); a zombie is
            // acceptable when IsWalkingBackwards() or its right edge reaches aPlantX.
            var facingPlantX = FacingPlantX(attackLeft, zombie, preVault,
                (int)MathF.Truncate(vaultTargetShift), scaryPotterLevel);
            if (!IsWalkingBackwards(zombie) && zombieRight < facingPlantX)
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
        // R162 B follow-up: Plant.cpp 1414 DoSquashDamage accepts || ZOMBIE_BOSS.
        if (!zombie.IsZombie || !zombie.IsAlive ||
            !ZombieAttackRules.TargetRowMatches(zombie.Row, zombie.IsBossZombie, spec.Row) || spec.Damage <= 0)
            return false;
        if (!CombatEligibility.EffectedByDamage(zombie, spec.RangeFlags))
            return false;
        var overlap = HorizontalOverlap((int)spec.AttackLeft, (int)spec.AttackRight, zombie);
        var threshold = zombie.Definition.Melee?.SquashOverlapThreshold ?? 0f;
        return overlap > threshold;
    }
}
