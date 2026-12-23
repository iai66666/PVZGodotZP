using System;

namespace PVZGodotZP.Core;

/// <summary>
/// r131: per-row render order for projectile impact particles (PEA / SNOW_PEA / PUFF / SCAREDY_PUFF
/// splats: <see cref="PVZGodotZP.Actors.ProjectileParticleSystem.RenderItems"/>).
///
/// Original source (PvZ-Portable, work/pvz_research/_src/PvZ-Portable):
///   * Projectile::DoImpact (Lawn/Projectile.cpp:825-940) attaches the splat to the hit zombie
///     (theZombie-&gt;AddAttachedParticle, line 931). A zombie-attached particle is drawn by
///     Zombie::Draw through AttachmentDraw (Lawn/Zombie.cpp:6344) AFTER that zombie's body, and
///     therefore inside that zombie's row band. A splat without a zombie is added with
///     mRenderOrder + 1 (Projectile.cpp:935) - still that projectile's row.
///   * Board::MakeRenderOrder(layer,row,offset) = row*10000 + layer + offset; ConstEnums.h:
///     RENDER_LAYER_PLANT 302000 &lt; RENDER_LAYER_ZOMBIE 303000 &lt; RENDER_LAYER_PROJECTILE 305000
///     &lt; RENDER_LAYER_LAWN_MOWER 306000 &lt; RENDER_LAYER_PARTICLE 307000. One row's splat is
///     always above THAT row's zombie and always below every item of the next row
///     (row stride 10000).
///
/// Port layout (LevelLayerZ / ActorRenderOrderRules): Godot ZIndex is limited to [-4096,4096], so
/// each source row band is compressed to 10 indices under EntityRoot (z=5):
///     row*10+0 plant            (LilyPad / top plant / ordinary plant)
///     row*10+1 zombie body      (Zombie::Draw body, ice trap, butter; PoolSplash row+1)
///     row*10+2 mower / armor-drop &amp; limb particle / zamboni smoke / mower splash / hit particles
///     row*10+3 grave-rise particles / rising Squash (r124)
///     row*10+4 dust / stage particles ... row*10+8 fire impact / fwoosh
/// The legacy single "ProjectileParticles" layer was relative ZIndex 45 (effective 50): that is
/// above row0..4 zombies but BELOW row5's plant (50 / eff 55) and zombie (51 / eff 56), which is
/// exactly the reported missing-fx bug on the 6th row (row5, bottom lane). Raising that global
/// layer under the HUD was rejected: it would paint every row's splat above later rows' actors.
///
/// r131 rule: ONE draw layer per row, relative ZIndex = row*10 + HitParticleSlot (2), i.e.
/// effective 7,17,27,37,47,57 for rows 0..5. It is strictly above the same row's plant (+0)
/// and zombie (+1), and strictly below the next row's very first board slot ((row+1)*10-3) and
/// next-row plant/zombie ((row+1)*10/+1). Row5 (52 relative / 57 effective) stays below
/// CursorPreview (64) and TopUi/Hud (65); LevelLayerZ.HighestBoardZ stays 63, so the board/UI
/// seam is untouched. Every row (land, pool rows 2/3, any level) uses the same rule: there is
/// no level-id, terrain, plant or projectile-type branch.
///
/// Same-z tie (+2) with items that must stay above the splat:
///   * Mower ReanimPlayers are children of _mowerLayer (a root sibling of EntityRoot that is
///     added AFTER EntityRoot), effective z = 5 + row*10+2 too -&gt; later in tree order -&gt; above.
///   * Mower / dolphin PoolSplash &lt;ReanimPlayer&gt; nodes are appended to EntityRoot at runtime
///     (SyncSplashNodes) after the row layers were installed -&gt; later -&gt; above.
///   * ArmorDropParticle_* / zombie limb particles / zamboni smoke / other zombie +1 emits are
///     appended to EntityLayer after these layers are installed (LevelScene.EnsureLayers adds
///     the six ProjectileParticlesRow_{row} layers to EntityLayer before RebuildActorsAndRuntime
///     creates any actor) -&gt; later sibling at equal z -&gt; above. Godot draws equal effective
///     z in tree order (earlier first).
/// The node placement and the tie are asserted by R131HitFxLayerProbe (z table + indices) and
/// by the real-window pixel oracle for every row.
/// </summary>
public static class ProjectileParticleLayerRules
{
    public const int RowStride = RowBandZ.Stride;
    public const int PlantSlot = RowBandZ.PlantSlot;
    public const int ZombieSlot = RowBandZ.ZombieBodySlot;
    /// <summary>R14-V01 round30: hit-particle layer slot65, above all same-row actors and mower,
    /// below particle70/dust75/health; never shares Dancer head/body/arm slots.</summary>
    public const int HitParticleSlot = RowBandZ.HitParticleSlot;
    /// <summary>Highest per-row offset used by any board node (fire impact / fwoosh).</summary>
    public const int HighestRowOffset = RowBandZ.HighestRowOffset;
    public const int RowCount = BoardGeometry.MaxRows;
    /// <summary>First slot of the next row's band: next-row ice; strictly above +85 of this row.</summary>
    public const int NextRowFirstOffset = RowBandZ.Stride + RowBandZ.IceOffset;

    /// <summary>Battle-row layers are indexed by the zombie-lane row (ProjectileParticleSprite.Row = projectile.Row).</summary>
    public static bool IsBattleRow(int row) => row >= 0 && row < RowCount;

    /// <summary>EntityRoot-relative ZIndex of the hit-particle layer that draws sprites of this row. Add LevelLayerZ.EntityRoot(5) for the effective value.</summary>
    public static int RowLayerZ(int row) => RowBandZ.HitParticle(row);

    /// <summary>A row layer only ever draws sprites whose Row equals its own row (no cross-row bleed; an out-of-range row is drawn by no layer).</summary>
    public static bool Draws(int layerRow, int spriteRow) => layerRow == spriteRow;

    /// <summary>Effective (absolute CanvasItem) ZIndex for a row layer: EntityRoot(5) + RowBandZ.HitParticle(row).</summary>
    public static int EffectiveRowLayerZ(int row) => 5 + RowLayerZ(row);

    /// <summary>Relative ZIndex of the first possible item of the next row. Row5 has no next row.</summary>
    public static int NextRowFirstZ(int row) => RowBandZ.Ice(row + 1);

    /// <summary>True when the hit-particle layer is strictly above every same-row actor incl Dancer arm.</summary>
    public static bool AboveSameRowZombie(int row) => RowBandZ.HitParticleSlot > RowBandZ.HighestActorSlot;

    /// <summary>True when the row layer stays inside its own row band: above its zombie, below the next row's first board slot (always true for row5 = last row).</summary>
    public static bool StaysInsideOwnRowBand(int row) => AboveSameRowZombie(row) && RowLayerZ(row) < NextRowFirstZ(row);
}
