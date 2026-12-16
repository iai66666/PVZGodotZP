using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure horizontal geometry of the original Plant::FindTargetZombie candidate test used
/// by the melee-consume plant (local 1.0.0.1051 0x4675c0; Plant::GetPlantAttackRect
/// 0x467f90 + Plant::GetRectOverlap 0x41c820 vs Zombie::GetZombieRect 0x5320b0).
/// Zombie::GetZombieRect's horizontal body interval is the actor data ZombieBodySpan
/// (ordinary mPosX + 36, width 42; Football mPosX + 50, width 57). The original
/// test is GetRectOverlap(...) &gt;= -aExtraRange: 0 for the ordinary ready search, 60 for
/// a zombie already in its eating pose or while the Chomper itself is in state 0xA.
/// </summary>
public static class MeleeTargetRules
{
    /// <summary>Signed horizontal overlap of the plant attack rect and zombie body rect.</summary>
    public static float HorizontalOverlap(float attackLeft, float attackRight, float zombieX) =>
        HorizontalOverlap(attackLeft, attackRight, zombieX, ZombieBodySpan.Default);

    public static float HorizontalOverlap(float attackLeft, float attackRight, float zombieX, ZombieBodySpan body)
    {
        var zombieLeft = zombieX + body.Left;
        var zombieRight = zombieLeft + body.Width;
        return MathF.Min(attackRight, zombieRight) - MathF.Max(attackLeft, zombieLeft);
    }

    /// <summary>True when the signed overlap is at least -extraRange.</summary>
    public static bool IsInRange(float attackLeft, float attackRight, float zombieX, float extraRange) =>
        IsInRange(attackLeft, attackRight, zombieX, extraRange, ZombieBodySpan.Default);

    public static bool IsInRange(float attackLeft, float attackRight, float zombieX, float extraRange,
        ZombieBodySpan body) =>
        HorizontalOverlap(attackLeft, attackRight, zombieX, body) >= -MathF.Max(0f, extraRange);
}
