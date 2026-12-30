using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// v1.0.29 Extra Balance Adjustments: Cactus piercing. Only a straight Cactus
/// SpikeProjectile (never CATTAIL's HomingSpikeProjectile) is eligible, and only while
/// ExtraBalanceOptions.CactusPiercing is ON. The option is a port-only balance change;
/// every branch is inert when OFF and the original first-hit-disappears path remains.
/// </summary>
public static class CactusPiercingRules
{
    public const int MaxTargets = 3;

    /// <summary>True only for an enabled straight Cactus spike; HomingSpike is excluded by type.</summary>
    public static bool IsActive(BattleProjectile projectile) =>
        ExtraBalanceOptions.CactusPiercing && projectile is SpikeProjectile &&
        projectile is not HomingSpikeProjectile;

    /// <summary>
    /// Extra-balance hit eligibility: the Cactus low/high postures normally separate Ground (1)
    /// and Flying (2) targets. While piercing is active the same shot must be able to pass
    /// through a mixed ground/balloon sequence, so both reach bits are added while preserving
    /// every other range-flag bit (submerged/off-ground/dying/underground/mind-controlled).
    /// </summary>
    public static DamageRangeFlags EffectiveHitFlags(DamageRangeFlags flags) =>
        flags | DamageRangeFlags.Ground | DamageRangeFlags.Flying;

    /// <summary>ON: widened collision mask; OFF: the projectile's exact original mask.</summary>
    public static DamageRangeFlags HitFlags(BattleProjectile projectile) =>
        IsActive(projectile) ? EffectiveHitFlags(projectile.RangeFlags) : projectile.RangeFlags;

    public static bool IsThirdHit(int hitCount) => hitCount >= MaxTargets;
}
