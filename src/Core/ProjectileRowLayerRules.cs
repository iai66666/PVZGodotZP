using System;

namespace PVZGodotZP.Core;

/// <summary>
/// r134: per-row render order for the main projectile body (LevelProjectileLayer cels +
/// FIRE_PEA's REANIM_FIRE_PEA ReanimPlayer). The r131 hit particles stay at the same visual
/// slot row*10+2 but are drawn earlier in the tree (EntityLayer child), so the projectile
/// body paints above the impact splat, matching the source order (zombie-attached splat
/// 303000+row*10000 &lt; projectile 305000+row*10000).
///
/// Original source (PvZ-Portable, work/pvz_research/_src/PvZ-Portable):
///   * ConstEnums.h RenderLayer: RENDER_LAYER_ROW_OFFSET 10000, PLANT 302000 &lt; ZOMBIE 303000
///     &lt; PROJECTILE 305000 &lt; LAWN_MOWER 306000 &lt; PARTICLE 307000. One row's projectile is
///     above that row's plants/zombies, below that row's mower/particles and below every item
///     of the next row (row stride 10000).
///   * Lawn/Projectile.cpp: ProjectileInitialize / UpdateTorchwood give a projectile
///     mRenderOrder = MakeRenderOrder(RENDER_LAYER_PROJECTILE, mRow, 0); ConvertToFireball
///     attaches REANIM_FIRE_PEA to the same projectile render order; Projectile::Draw draws
///     the pea/snow/puff cel at that order and FIRE_PEA has no static cel (aImage=nullptr).
///   * Lawn/Board.cpp board particle/planting layers are above every projectile; UI top is 700000.
///
/// Port layout (LevelLayerZ / ActorRenderOrderRules): Godot ZIndex is limited to [-4096,4096], so
/// each source row band is compressed to 10 indices under EntityRoot (z=5):
///     row*10+0 plant
///     row*10+1 zombie body / ice / butter
///     row*10+2 mower / armor-drop &amp; limb particles / zamboni smoke / splashes / r131 hit particles /
///              r134 projectile body (this rule)
///     row*10+3 grave-rise particles / rising Squash (r124)
///     row*10+4 dust / stage particles ... row*10+8 fire impact / fwoosh
/// Before r134 the LevelScene used ONE global "ProjectileLayer" at EntityRoot-relative Z=44
/// (effective 49): above row0..4 actors but BELOW row5's plant (50 / eff55) and zombie (51/eff56)
/// - the reported "sixth row bullet layer seems below the plants". FIRE_PEA's ReanimPlayer had
/// the same global Z=44. The legacy global layer was also above row0..3's NEXT row actors
/// (eff16..46), i.e. it cross-row overpainted them. Raising the single global layer under the
/// HUD would keep that cross-row bug, so r134 uses one layer per row.
///
/// r134 rule: relative (EntityRoot) ZIndex = row*10 + ProjectileSlot(2), i.e. effective
/// 7,17,27,37,47,57 for rows 0..5 (same band as r131 hit particles, painted just after them).
///   * strictly above same-row plant (+0) and zombie body (+1);
///   * strictly below the next row's first board slot ((row+1)*10-3), next-row plant (+10) and
///     next-row zombie (+11) - never covers the next row;
///   * row5 (52 rel / 57 eff) stays below HighestBoardZ 63, CursorPreview 64 and TopUi/Hud 65;
///   * below same-row +3 grave-rise/rising Squash, +4 dust, +8 fire impact/fwoosh;
///   * below the mower: Mower{row} is a child of _mowerLayer (a root sibling added after
///     EntityRoot) with the SAME effective z - later in tree order, so the mower stays on top;
///   * PoolSplash / mower splash RenderPlayers are appended to EntityRoot after the row layers
///     -> same z but later tree order -> on top;
///   * the row layers live inside the legacy "ProjectileLayer" controller (a child of EntityRoot
///     added right after EntityLayer). At equal z the whole EntityLayer subtree (zombies,
///     armor-drop / limb particles, r131 hit particles) comes FIRST, so the projectile paints
///     above those; the later EntityRoot siblings (mower layer is a root sibling) paint above.
/// No level-id / terrain / plant / projectile-id branch: all six rows use the same rule.
/// </summary>
public static class ProjectileRowLayerRules
{
    public const int RowStride = 10;
    public const int PlantSlot = 0;
    public const int ZombieSlot = 1;
    /// <summary>row*10+2: first integer slot above the zombie body; shared with mower, zombie sublayers and r131 hit particles (tree order decides the ties, this layer is after the hit layers and before mower/splash).</summary>
    public const int ProjectileSlot = 2;
    public const int HighestRowOffset = 8;
    public const int RowCount = BoardGeometry.MaxRows;
    /// <summary>Legacy global LevelProjectileLayer ZIndex under EntityRoot. r134 keeps the controller node at this value for old probes/API, but it no longer draws; its row children carry negative relative z that sums to row*10+2.</summary>
    public const int LegacyGlobalZ = 44;
    public const string RowLayerPrefix = "ProjectileLayerRow_";

    public static bool IsBattleRow(int row) => row >= 0 && row < RowCount;

    /// <summary>EntityRoot-relative ZIndex of the projectile layer that draws this row's projectiles. Add LevelLayerZ.EntityRoot(5) for the effective value.</summary>
    public static int RowLayerZ(int row) => row * RowStride + ProjectileSlot;

    /// <summary>ZIndex of the row layer child relative to the legacy controller at Z=LegacyGlobalZ(44): row0..5 = -42,-32,-22,-12,-2,+8; 44+that = RowLayerZ(row).</summary>
    public static int ChildZRelativeToLegacyController(int row) => RowLayerZ(row) - LegacyGlobalZ;

    /// <summary>Effective (absolute CanvasItem) ZIndex for a row layer: EntityRoot(5) + row*10+2.</summary>
    public static int EffectiveRowLayerZ(int row) => 5 + RowLayerZ(row);

    /// <summary>A row layer only draws projectiles whose Row equals its own row (no cross-row bleed; out-of-band rows are drawn by no layer).</summary>
    public static bool Draws(int layerRow, int projectileRow) => layerRow == projectileRow;

    /// <summary>True when the projectile layer is strictly above every same-row plant and zombie body node.</summary>
    public static bool AboveSameRowActors(int row) => RowLayerZ(row) > row * RowStride + ZombieSlot;

    /// <summary>First slot of the next row's band ((row+1)*10-3 = ice/crater/grave); row5 = last row has no next row.</summary>
    public static int NextRowFirstZ(int row) => (row + 1) * RowStride - 3;

    /// <summary>True when the row layer stays inside its own row band: above its zombie, below the next row's first board slot.</summary>
    public static bool StaysInsideOwnRowBand(int row) => AboveSameRowActors(row) && RowLayerZ(row) < NextRowFirstZ(row);

    /// <summary>r134: FIRE_PEA's REANIM_FIRE_PEA ReanimPlayer is a direct child of EntityRoot and uses RowLayerZ(row) directly as its ZIndex (same effective z as the row cel layer; appended later so it paints above the cels).</summary>
    public static int FireReanimZ(int row) => RowLayerZ(row);
}
