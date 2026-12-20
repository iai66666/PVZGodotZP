namespace PVZGodotZP.Core;

/// <summary>
/// r125 USER-REQUESTED LAYER ORDER for projectile ground shadows (IMAGE_PEA_SHADOWS drawn by
/// every projectile that owns a ground shadow: PEA / ZOMBIE_PEA, SNOW_PEA and the converted
/// FIRE_PEA / fireball).
///
/// Source evidence: PvZ-Portable Board.cpp:6232 adds RENDER_ITEM_PROJECTILE_SHADOW with
/// RENDER_LAYER_GROUND,row,3 = row*10000+200000+3, i.e. below RENDER_LAYER_PLANT (302000) and
/// therefore below LilyPad. The user explicitly rejects that visible result in this port: the
/// projectile shadow must be visible ON the LilyPad it crosses. This is a deliberate deviation
/// in the same spirit as the r92 zombie-shadow-over-gravestone rule; do not silently restore
/// the reference order from the source.
///
/// Port row band (LevelLayerZ, EntityRoot(5), ten slots per row):
///   row*10-3 ice, -2 crater, -1 grave, +0 plant (LilyPad, a top plant and every ordinary
///   plant share this one slot), +1 zombie, +2 mower / armor drop / limb particle / mower
///   splash, +3 raised Squash (r124) / grave-rise particles, +4 land dust, +8 fire impact /
///   fwoosh; the next row starts at (row+1)*10-3 = row*10+7.
///
/// The dedicated projectile-shadow row proxy is a child of EntityLayer at row*10+1:
///   * strictly ABOVE every plant slot of its own row (row*10), on both pool rows and land
///     rows alike - LilyPad is uncovered, and so are a top plant and ordinary plants because
///     they share the same +0 slot;
///   * it ties the zombie slot (+1). The proxy is installed by ActorSceneBridge.Initialize
///     before any actor exists and zombies / the +1 PoolSplash nodes are added later, so the
///     equal-z tree order still paints zombies, their children and those splashes AFTER the
///     shadow (they keep covering it, as before);
///   * +2 (mower, mower splash, armor drop/limb particle) and +3 (raised Squash, grave-rise
///     particles) stay above it, so r124's rising Squash is never covered by a projectile
///     shadow.
/// +2 was considered (the lead's first suggestion, above the zombie slot) and rejected: it
/// would paint the shadow over same-row zombie legs and over walker / Dolphin / water-landing
/// PoolSplash nodes at +1. +1 is the nearest same-row slot above plants that keeps the standing
/// bodies and water effects on top. Only the row number is an input: no terrain, plant kind,
/// projectile id or level id branch.
/// </summary>
public static class ProjectileShadowLayerRules
{
    public const int RowStride = 10;
    public const int PlantSlot = 0;
    public const int ZombieSlot = 1;
    public const int MowerSlot = 2;
    public const int RaisedSquashSlot = 3;
    public const int HighestRowOffset = 8;

    /// <summary>EntityRoot-relative CanvasItem ZIndex of a dedicated projectile shadow row layer.</summary>
    public const int ProjectileShadowSlot = ZombieSlot;

    /// <summary>Row-relative (EntityRoot child) ZIndex of ProjectileShadowRow_{row}.</summary>
    public static int RowLayerZ(int row) => row * RowStride + ProjectileShadowSlot;

    /// <summary>True when the layer is strictly above the row's plant slot (LilyPad + top plant + ordinary plants).</summary>
    public static bool DrawsAboveRowPlants(int row) => RowLayerZ(row) > row * RowStride + PlantSlot;

    /// <summary>True while the layer stays inside its own row band: above its grave/crater/ice and below the next row's first (-3 ice) slot.</summary>
    public static bool StaysInsideOwnRowBand(int row) =>
        RowLayerZ(row) > row * RowStride - 1 && RowLayerZ(row) < (row + 1) * RowStride - 3;
}
