using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Original Plant::UpdateBowling impact branches (local 0x462CE0; GOTY Plant.cpp:2424-2452).
/// </summary>
public enum BowlingImpactRoute
{
    /// <summary>Zombie::TakeDamage(1800, 0): shield/helmet absorb in order, overflow reaches body.</summary>
    FullDamage,
    /// <summary>Zombie::TakeHelmDamage(900, 0): helmet only, overflow discarded.</summary>
    HelmetOnly,
    /// <summary>Zombie::TakeShieldDamage(400, 0): shield only, overflow discarded, body untouched.</summary>
    ShieldOnly,
}

/// <summary>
/// Pure rules of the original Wall-nut Bowling tick (Plant::UpdateBowling):
///  - the target query only runs once the nut's Y is within ±2 of GridToPixelY(mRow);
///    while the nut interpolates between rows it neither hits nor advances its row;
///  - FindTargetZombie(mRow) only accepts the nut's own Row, ground-damage-eligible
///    living non-mind-controlled zombies, and GetRectOverlap is X-only and inclusive
///    (attack rect [mX, mX+60), zombie data body rect ZombieBodySpan: ordinary [zX+36, zX+78],
///    Football [zX+50, zX+107]); Y never takes part;
///  - hit reversal uses the PRE-HIT state and row (before the post-hit row±1 write);
///  - Sexy::Rand(2) is NextBelow(2): 0 chooses DOWN(+1), 1 chooses UP(-1).
/// No level id, actor id or plant id is consulted here.
/// </summary>
public static class BowlingRules
{
    public const int FullDamage = 1800;
    public const int HelmetDamage = 900;
    public const int ShieldDamage = 400;
    /// <summary>Original GetPlantAttackRect in a bowling level: Rect(mX, mY, mWidth-20, mHeight) = 60x80.</summary>
    public const float AttackWidth = 60f;
    public const float RowAlignmentTolerance = 2f;

    /// <summary>Original Plant::UpdateBowling hard-coded off-board cull (`mX > 800`); the 4:3 contract.</summary>
    public const float LegacyDespawnRight = 800f;

    /// <summary>
    /// r113: horizontal radius of the rolling Wall-nut's visible body, measured from the shipped
    /// Wallnut.reanim: Wallnut_body.png is 100x100 (opaque alpha bbox x=8..93, y=0..99), and the
    /// anim_face frames 43..55 scale it ~0.70x0.718 while rotating 0..360 deg. Across the whole
    /// interpolated roll cycle the root-relative body envelope spans x in [-4.91, +93.21]
    /// (98.12 px wide), so the radius is ceil(98.12 / 2) = 50 px.
    /// </summary>
    public const float NutRadius = 50f;

    /// <summary>
    /// r113 right-edge cull for a rolling nut. With the original 4:3 view (or no host sync at
    /// all) this is the historical 800 exactly. When the host reports the real visible stage
    /// right edge farther right, the nut is only removed after visibleWorldRight + NutRadius:
    /// 16:9 at 1280x720 / 1920x1080 is 933 + 50 = 983 (its screen-space root X is then
    /// 1066 + 50, i.e. the real screen right edge + the nut radius), so the body has
    /// already left the screen. Only the despawn gate reads this; hit/score/RNG rules do not.
    /// </summary>
    public static float DespawnRight(float visibleWorldRight) =>
        visibleWorldRight > LegacyDespawnRight ? visibleWorldRight + NutRadius : LegacyDespawnRight;

    /// <summary>Plant::UpdateBowling early-return gate: |GridToPixelY(mRow) - mY| &lt;= 2.</summary>
    public static bool IsRowAligned(float rowY, float nutY)
    {
        var distance = rowY - nutY;
        return distance >= -RowAlignmentTolerance && distance <= RowAlignmentTolerance;
    }

    /// <summary>
    /// GetRectOverlap(attackRect, zombieBodyRect) for the bowling branch: only X is
    /// compared and touching edges (overlap == 0) count as a hit. Y is deliberately
    /// absent: the alignment gate already decided the row, and the original helper
    /// never looks at the rectangles' Y fields.
    /// r141 user-reported horizontal forgiveness: the original 1.0.0.1051 values are
    /// 32-bit ints — Plant::mX (GameObject.h:42, updated via static_cast at 0x462d43)
    /// and Zombie::mX = static_cast<int>(mPosX) (Zombie.cpp:896 etc.) — and GetRectOverlap
    /// takes Rect ints. Keeping float coordinates shrank the effective contact window by
    /// up to 1px per side (e.g. zombie at z+124.01 was not hit although original mX=124
    /// makes edge overlap 0 count). Truncation here is deliberate source equivalence, not
    /// a fudge factor: the attack rectangle is still the source [mX,mX+60).
    /// </summary>
    public static bool OverlapsAttackX(float nutX, float zombieX) =>
        OverlapsAttackX(nutX, zombieX, ZombieBodySpan.Default);

    /// <summary>Same X-only inclusive test against the zombie's data body span, using the
    /// original integer rectangle arithmetic (truncate both mX operands toward zero).</summary>
    public static bool OverlapsAttackX(float nutX, float zombieX, ZombieBodySpan body)
    {
        var n = (int)MathF.Truncate(nutX);
        var zombieLeft = (int)MathF.Truncate(zombieX) + body.Left;
        var overlap = MathF.Min(n + AttackWidth, zombieLeft + body.Width) -
                      MathF.Max(n, zombieLeft);
        return overlap >= 0f;
    }

    /// <summary>Plant::UpdateBowling 0x462d3c-0x462d4d / GOTY mX -= aSpeed with int mX:
    /// the float subtraction is converted back to int (toward-zero truncation) every tick.
    /// The _ground track X decreases, so the passed aSpeed is negative and mX -= aSpeed adds its
    /// magnitude before truncating (a 2.27 px/tick sample steps mX by 2, not 2.27). The old float
    /// accumulator was faster and changed alignment/row-transition timings and the bounce phase.</summary>
    public static int AdvanceNutMx(int mX, float aSpeed) => (int)MathF.Truncate(mX - aSpeed);

    /// <summary>Original Plant::CalcRenderOrder (Plant.cpp:504-530) in a wallnut-bowling level:
    /// RenderLayer RENDER_LAYER_PROJECTILE (305000) + row*10000 + (PLANT_ORDER_NORMAL(1)*5 - mX + 800).
    /// Sorting by this int puts every higher row above the previous row; inside a row the smaller
    /// x/higher positive offset draws later (on top). This is a separate ordering value from the
    /// collision Row/X.</summary>
    public const int RenderLayerProjectile = 305000;
    public const int RenderLayerRowOffset = 10000;
    public const int PlantOrderNormal = 1;
    public static int CalcRenderOrder(int row, int mX) =>
        row * RenderLayerRowOffset + RenderLayerProjectile + (PlantOrderNormal * 5 - mX + 800);
    public static int RenderRowFromOrder(int renderOrder) =>
        (renderOrder - RenderLayerProjectile) / RenderLayerRowOffset;

    /// <summary>
    /// Candidate gate shared by Plant::FindTargetZombie's row filter and
    /// Zombie::EffectedByDamage(DAMAGES_GROUND): same row, alive, not mind-controlled.
    /// A dropped head is still hittable (the original headless skip only applies to
    /// Potato Mine / Chomper / Tangle Kelp, never to Wall-nut Bowling).
    /// </summary>
    public static bool IsTargetEligible(bool isZombie, bool isAlive, bool mindControlled, int zombieRow, int plantRow) =>
        isZombie && isAlive && !mindControlled && zombieRow == plantRow;

    /// <summary>
    /// Original branch order for one regular hit. giantWallnut covers the SEED_GIANT_WALLNUT
    /// first branch (no giant card exists in the current catalog; kept as a pure rule).
    /// plantState is the PRE-HIT mState: 0 NOTREADY (straight launch), -1 UP, +1 DOWN.
    /// A DOOR only takes the full 1800 hit once plantState is no longer NOTREADY; a fresh
    /// straight nut therefore strips 400 from the door shield, just like any other shield.
    /// </summary>
    public static BowlingImpactRoute SelectImpact(bool giantWallnut, int plantState, int shieldType, int helmetType)
    {
        if (giantWallnut || (shieldType == ArmorFoley.ShieldDoor && plantState != 0))
            return BowlingImpactRoute.FullDamage;
        if (shieldType != ArmorFoley.ShieldNone)
            return BowlingImpactRoute.ShieldOnly;
        return helmetType != ArmorFoley.HelmetNone ? BowlingImpactRoute.HelmetOnly : BowlingImpactRoute.FullDamage;
    }

    /// <summary>Boundary flip of UpdateBowling lines 2390-2398 using pre-hit state and row.</summary>
    public static int DirectionAfterBoundary(int plantState, int row, int rowCount)
    {
        if (plantState < 0 && row <= 0) return 1;
        if (plantState > 0 && row >= rowCount - 1) return -1;
        return plantState;
    }

    /// <summary>
    /// Reversal after a hit (UpdateBowling lines 2483-2497): row==bottom or state DOWN
    /// → UP; else row==0 or state UP → DOWN; else Rand(2) ? UP : DOWN. rand2 is the
    /// value returned by Sexy::Rand(2) / NextBelow(2): 0 → DOWN(+1), 1 → UP(-1).
    /// </summary>
    public static int DirectionAfterHit(int plantState, int row, int rowCount, int rand2)
    {
        if (row >= rowCount - 1 || plantState > 0) return -1;
        if (row <= 0 || plantState < 0) return 1;
        return rand2 == 0 ? 1 : -1;
    }
}
