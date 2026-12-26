namespace PVZGodotZP.Core;

/// <summary>R155 source-shaped PurchasePlant cost rule (PvZ-Portable Board.cpp):
/// PlantUsesAcceleratedPricing = Plant::IsUpgrade(seed) &amp;&amp; IsSurvivalEndless(mode).
/// Adventure/ordinary levels never add this inertia. In Endless only upgrade plants pay
/// +50 per already-planted same seed; the caller supplies explicit mode/upgrade facts.</summary>
public static class SurvivalEndlessPricing
{
    public const int EndlessUpgradeIncrement = 50;
    public static bool UsesAcceleratedPricing(bool isUpgradePlant, bool isSurvivalEndless) => isUpgradePlant && isSurvivalEndless;
    public static int GetCurrentPlantCost(int baseCost, bool isUpgradePlant, bool isSurvivalEndless, int alreadyPlantedSameType)
    {
        if (baseCost < 0) throw new ArgumentOutOfRangeException(nameof(baseCost));
        if (alreadyPlantedSameType < 0) throw new ArgumentOutOfRangeException(nameof(alreadyPlantedSameType));
        return UsesAcceleratedPricing(isUpgradePlant, isSurvivalEndless)
            ? baseCost + alreadyPlantedSameType * EndlessUpgradeIncrement
            : baseCost;
    }
}
