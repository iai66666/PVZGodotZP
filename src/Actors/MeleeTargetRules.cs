using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure horizontal geometry of the original Plant::FindTargetZombie candidate test used
/// by the melee-consume plant (local 1.0.0.1051 0x4675c0; Plant::GetPlantAttackRect
/// 0x467f90 + Plant::GetRectOverlap 0x41c820 vs Zombie::GetZombieRect 0x5320b0).
/// Zombie::GetZombieRect's horizontal body interval is mPosX + 36, width 42. The original
/// test is GetRectOverlap(...) &gt;= -aExtraRange: 0 for the ordinary ready search, 60 for
/// a zombie already in its eating pose or while the Chomper itself is in state 0xA.
/// </summary>
public static class MeleeTargetRules
{
    /// <summary>Signed horizontal overlap of the plant attack rect and zombie body rect.</summary>
    public static float HorizontalOverlap(float attackLeft, float attackRight, float zombieX)
    {
        var zombieLeft = zombieX + ExplosionGeometry.ZombieBodyLeft;
        var zombieRight = zombieLeft + ExplosionGeometry.ZombieBodyWidth;
        return MathF.Min(attackRight, zombieRight) - MathF.Max(attackLeft, zombieLeft);
    }

    /// <summary>True when the signed overlap is at least -extraRange.</summary>
    public static bool IsInRange(float attackLeft, float attackRight, float zombieX, float extraRange) =>
        HorizontalOverlap(attackLeft, attackRight, zombieX) >= -MathF.Max(0f, extraRange);
}
