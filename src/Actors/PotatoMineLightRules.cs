using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// r60-layers: original Plant::UpdatePotato STATE_POTATO_ARMED light reanim:
///   aLightReanim-&gt;mFrameCount = PvzpAnimateCurve(200, 50, DistanceToClosestZombie(), 10, 3, CURVE_LINEAR);
/// and Plant::DistanceToClosestZombie (GOTY Plant.cpp:4908-4930):
///   for every same-row zombie that is not mDead and EffectedByDamage(GetDamageRangeFlags(PRIMARY)=77):
///     nearest = min(nearest, max(0, -GetRectOverlap(GetPlantAttackRect(PRIMARY), GetZombieRect())))
///   with the mine's primary attack rect [mX, mX+55] and zombie body rect [zX+36, zX+78];
///   1000 when no zombie is eligible.
/// The light is created with mFrameCount=10; the ARMED tick only refreshes this window when
/// FindTargetZombie returns nothing (a target makes the mine DoSpecial instead).
/// Pure, data-free rules shared by the simulation component and unit tests.
/// </summary>
public static class PotatoMineLightRules
{
    public const int InitialFrameCount = 10;
    public const int NearFrameCount = 3;
    public const int FarFrameCount = 10;
    public const float NearDistance = 50f;
    public const float FarDistance = 200f;
    public const int NoZombieDistance = 1000;
    /// <summary>Plant::GetDamageRangeFlags(POTATOMINE) = 77 (Ground|Submerged|Dog|Underground; no OffGround/Dying/OnlyMindControlled).</summary>
    private const DamageRangeFlags PrimaryRangeFlags = DamageRangeFlags.Ground | DamageRangeFlags.Submerged |
        DamageRangeFlags.Dog | DamageRangeFlags.Underground;

    /// <summary>
    /// PvzpAnimateCurve(200,50,distance,10,3,CURVE_LINEAR) with FloatRoundToInt.
    /// 200→10, 50→3, linear between; clamped outside; round half away from zero.
    /// </summary>
    public static int FrameCountForDistance(float distance)
    {
        var warped = (distance - FarDistance) / (NearDistance - FarDistance);
        float value;
        if (warped <= 0f)
            value = FarFrameCount;
        else if (warped >= 1f)
            value = NearFrameCount;
        else
            value = FarFrameCount + (NearFrameCount - FarFrameCount) * warped;
        return (int)(value + 0.5f); // FloatRoundToInt for a positive value
    }

    /// <summary>
    /// DistanceToClosestZombie: horizontal -GetRectOverlap of the mine's primary attack rect
    /// [trunc(plantX) + attackOffsetX, + attackWidth] against every eligible zombie's data
    /// GetZombieRect span (ZombieAttackRules.GetWorldBodySpan: default [zX+36, zX+78],
    /// Football [zX+50, zX+107]; integer mX as in the original), clamped to ≥0. Eligible =
    /// same row, alive (mDead / DAMAGES_DYING not in flags 77) and EffectedByDamage(77):
    /// not mind-controlled (no ONLY_MINDCONTROLLED bit) and on the ground (no OFF_GROUND bit:
    /// pole-vaulter IN_VAULT is out).
    /// </summary>
    public static float DistanceToClosestZombie(ActorInstance plant, float attackOffsetX, float attackWidth,
        IReadOnlyList<ActorInstance>? zombies)
    {
        var left = MathF.Truncate(plant.X) + attackOffsetX;
        var right = left + attackWidth;
        var nearest = (float)NoZombieDistance;
        if (zombies is null)
            return nearest;
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            if (zombie is null || !zombie.IsZombie || !zombie.IsAlive)
                continue;
            // R162 B follow-up audit: Plant::DistanceToClosestZombie (Plant.cpp 4908-4930)
            // is intentionally same-row only (mRow == mRow; it has NO ZOMBIE_BOSS exemption).
            // Whenever a cross-row boss IS a valid target, UpdatePotato 1183 takes the
            // FindTargetZombie (boss row waiver 4783-4786) -> DoSpecial branch and never
            // reaches this glow calculation. Keep this strict row to match the source.
            if (zombie.Row != plant.Row ||
                !CombatEligibility.EffectedByDamage(zombie, PrimaryRangeFlags))
                continue;
            var (zombieLeft, zombieRight) = ZombieAttackRules.GetWorldBodySpan(zombie);
            var overlap = MathF.Min(right, zombieRight) - MathF.Max(left, zombieLeft);
            var distance = MathF.Max(0f, -overlap);
            if (distance < nearest)
                nearest = distance;
        }
        return nearest;
    }
}
