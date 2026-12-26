using System;

namespace PVZGodotZP.Core;

/// <summary>
/// r153 P_31 PUMPKIN planting contract: the PvZ-Portable Board::CanPlantAt (2780-2928)
/// branches that depend on the four Board::GetPlantsOnLawn slots (flying / under / pumpkin /
/// normal). Data-driven booleans only: callers pass ActorPlacementDefinition flags and
/// whether the cell already has an under plant (FlowerPot/Lily Pad), a pumpkin shell,
/// a normal plant (Cob Cannon blocks a shared shell: 2841-2844) and, for the Cattail
/// special case (2823-2829), whether the normal plant hosts a pumpkin without a Lily Pad.
/// Branches for content outside the current port scope (upgrades, Imitater, Coffee Bean,
/// FlowerPot on the roof, Wall-nut first aid) are intentionally not modelled; every W4
/// plant takes its seed flags from data, never from an actor/seed/level id.
/// </summary>
public static class PlantPlacementRules
{
    public static bool CanPlant(bool waterCell, bool requiresWater, bool isAquaticBase,
        bool onlyOnGround, bool isPumpkinSeed, bool hasUnder, bool hasPumpkin, bool hasNormal,
        bool pumpkinBlockedByNormal = false, bool pumpkinHostWithoutLilypad = false,
        string upgradeFrom = "", string normalPlantLegacyId = "",
        bool upgradesUnderPlant = false, string underPlantLegacyId = "")
    {
        var isUpgrade = !string.IsNullOrWhiteSpace(upgradeFrom);
        var upgradeMatchesNormal = isUpgrade && hasNormal &&
            string.Equals(upgradeFrom, normalPlantLegacyId, StringComparison.OrdinalIgnoreCase);
        // R147 P44 CATTAIL: the target slot is the water under-plant (LilyPad), not the normal
        // slot. Data placement.upgradesUnderPlant + upgradeFrom="LILYPAD" selects this source
        // special; it still consumes the LilyPad and leaves only the normal Cattail.
        if (upgradesUnderPlant)
            return isUpgrade && waterCell && !hasNormal && hasUnder &&
                   string.Equals(upgradeFrom, underPlantLegacyId, StringComparison.OrdinalIgnoreCase);
        // 2801-2809: LilyPad / TangleKelp / SeaShroom: pool square, no normal and no under
        // plant (a pumpkin alone does not block these: source checks aNormalPlant||aUnderPlant).
        if (isAquaticBase || requiresWater)
            return waterCell && !hasNormal && !hasUnder;
        // 2814-2820: Spikeweed family on pool/roof/under-plant; 2858-2861: Potato Mine on a
        // Lily Pad -> ONLY_ON_GROUND. Both are onlyOnGround in data; a water cell without a
        // Lily Pad is already rejected by the 2823 NOT_ON_WATER branch below.
        if (onlyOnGround && (waterCell || hasUnder))
            return false;
        // 2823-2829: non-aquatic plants need a Lily Pad on water; the one source exception is
        // a pumpkin shell on a normal Cattail (cattail has no Lily Pad).
        if (waterCell && !hasUnder && !(isPumpkinSeed && hasNormal && pumpkinHostWithoutLilypad))
            return false;
        if (isPumpkinSeed)
        {
            // 2841-2844: a normal Cob Cannon rejects the pumpkin (PLANTING_NOT_HERE).
            if (pumpkinBlockedByNormal)
                return false;
            // 2845-2856: one shell per cell; the wall-nut first-aid replace path is a store
            // purchase not present in this port (aAidPurchased is always false here).
            return !hasPumpkin;
        }
        // 2889-2911: an existing normal plant accepts ONLY an upgrade of its own kind
        // (Plant::IsUpgradableTo). R146 P0 generic relation comes from placement.upgradeFrom;
        // a wrong base and an empty-cell upgrade are rejected (NeedsUpgrade in CanPlantSeedAt).
        if (hasNormal) return isUpgrade && upgradeMatchesNormal;
        if (isUpgrade) return false;
        // A cell that only has a pumpkin shell accepts an ordinary plant inside it (338-340).
        return true;
    }
}
