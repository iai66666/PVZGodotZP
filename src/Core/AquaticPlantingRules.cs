namespace PVZGodotZP.Core;

/// <summary>
/// r116: pure planting/cell-occupancy rule for the two-layer water cell (Board::CanPlantAt).
/// Data-driven only: the caller passes BoardGeometry.IsWaterRow and the actor's
/// ActorPlacementDefinition flags (requiresWater / isAquaticBase). No seed/actor/level ids.
///  - isAquaticBase (LilyPad) / requiresWater (TangleKelp, SeaShroom): water only, empty cell;
///  - every other plant: single top layer; a water cell also needs a live base plant
///    (LilyPad) underneath; a land cell behaves exactly like the pre-r116 rule.
/// </summary>
public static class AquaticPlantingRules
{
    public static bool CanOccupy(bool waterCell, bool requiresWater, bool isAquaticBase,
        bool hasBasePlant, bool hasTopPlant, bool onlyOnGround = false)
    {
        if (isAquaticBase || requiresWater)
            return waterCell && !hasBasePlant && !hasTopPlant;
        // original Board::CanPlantAt: aHasLilypad && SEED_POTATOMINE -> PLANTING_ONLY_ON_GROUND.
        if (onlyOnGround && waterCell)
            return false;
        if (hasTopPlant)
            return false;
        return waterCell ? hasBasePlant : !hasBasePlant;
    }
}
