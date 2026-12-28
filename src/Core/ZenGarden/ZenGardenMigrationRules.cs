using System;
using System.Collections.Generic;
using System.Globalization;

namespace PVZGodotZP.Core.ZenGarden;

public sealed class ZenGardenMigrationResult
{
    public ZenGardenState? State { get; init; }
    public bool Migrated { get; init; }
    public bool StateCreated { get; init; }
    public bool ClearLegacyCounters { get; init; }
    public bool StorePurchasesChanged { get; init; }
    public int LegacyPlantsRequested { get; init; }
    public int LegacyPlantsMinted { get; init; }
    public int LegacyPlantsPlaced { get; init; }
    public int LegacyOverflowCount { get; init; }
    public int LegacyChocolateCount { get; init; }
    public int ChocolateRawBefore { get; init; }
    public int ChocolateRawAfter { get; init; }
    public int LegacySlotsCompensated { get; init; }
    public int LegacySlotsSkippedCapacity { get; init; }
    public List<string> Diagnostics { get; init; } = new();
    public int TotalLivePlants => (State?.Plants?.Count ?? 0) + (State?.PendingLegacyPlants?.Count ?? 0);
}

/// <summary>
/// Pure legacy-save migration (D-03 / C08-C10). Called only while UserProfile.ZenGarden
/// is null; a non-null state is the one-time sentinel and this function then changes
/// nothing. Legacy Vasebreaker plants are minted with a deterministic FNV-1a seed derived
/// from profileId and the requested plant count; minted MARIGOLD day-slot compensation
/// uses the same stream afterwards. Main-garden overflow is kept in PendingLegacyPlants
/// (already owned plants, not re-minted) and promoted as slots open.
///
/// CHOCOLATE merges by max(existing stock, 1000+clamp(old,0..10)) and never overwrites a
/// higher purchased count. Other store keys/unknown keys are untouched.
/// </summary>
public static class ZenGardenMigrationRules
{
    public const int LegacyPlantCap = ZenGardenRules.MaxPottedPlants;

    public static uint ComputeMigrationSeed(int profileId, int legacyPottedPlantCount)
    {
        var text = $"pvz-zen-legacy-v1:{profileId.ToString(CultureInfo.InvariantCulture)}:{legacyPottedPlantCount.ToString(CultureInfo.InvariantCulture)}";
        var hash = 2166136261u;
        foreach (var ch in text)
        {
            hash ^= (byte)ch;
            hash *= 16777619u;
        }
        return hash;
    }

    /// <summary>
    /// Apply once. Mutates storePurchases only for the CHOCOLATE merge (and diagnostics).
    /// The UI adapter is responsible for assigning result.State to UserProfile.ZenGarden and
    /// nulling the two legacy profile counters when ClearLegacyCounters is true.
    /// </summary>
    public static ZenGardenMigrationResult Apply(int profileId, ZenGardenState? existingState,
        Dictionary<string, int> storePurchases, int? legacyPottedPlants, int? legacyChocolateCount)
    {
        ArgumentNullException.ThrowIfNull(storePurchases);
        var diagnostics = new List<string>();
        if (existingState != null)
        {
            return new ZenGardenMigrationResult
            {
                State = existingState,
                Migrated = false,
                ClearLegacyCounters = false,
                Diagnostics = diagnostics,
            };
        }

        var requested = Math.Clamp(legacyPottedPlants ?? 0, 0, LegacyPlantCap);
        var legacyChocolate = Math.Clamp(legacyChocolateCount ?? 0, 0, 10);
        var hasSlotSignal = false;
        foreach (var key in new[] { ZenStoreIds.PottedMarigold1, ZenStoreIds.PottedMarigold2, ZenStoreIds.PottedMarigold3 })
            if (ZenStoreIds.GetRaw(storePurchases, key) > 0) { hasSlotSignal = true; break; }
        var hadLegacyCounterFields = legacyPottedPlants.HasValue || legacyChocolateCount.HasValue;
        var hasSignal = requested > 0 || legacyChocolate > 0 || hasSlotSignal;
        if (!hasSignal)
        {
            diagnostics.Add("no non-zero legacy Zen inputs; state stays null");
            return new ZenGardenMigrationResult
            {
                State = null,
                Migrated = false,
                StateCreated = false,
                ClearLegacyCounters = hadLegacyCounterFields,
                Diagnostics = diagnostics,
            };
        }

        var state = new ZenGardenState { Schema = ZenGardenState.CurrentSchema };
        var rng = new Mt19937(ComputeMigrationSeed(profileId, requested));
        var placed = 0;
        var overflow = 0;
        var minted = 0;
        for (var i = 0; i < requested; i++)
        {
            var seed = ZenGardenLootRules.PickRandomSeedType(rng);
            var plant = ZenGardenRules.CreatePotted(seed, rng);
            var index = ZenGardenRules.AddPottedPlantToMain(state, plant, rng);
            if (index >= 0) placed++;
            else
            {
                plant.Garden = GardenKind.Main;
                plant.X = -1;
                plant.Y = -1;
                state.PendingLegacyPlants ??= new List<ZenPottedPlant>();
                state.PendingLegacyPlants.Add(plant);
                overflow++;
            }
            minted++;
        }
        diagnostics.Add($"legacyVasebreakerPlants requested={requested} minted={minted} placed={placed} overflow={overflow}");

        var slotsCompensated = 0;
        var slotsSkipped = 0;
        foreach (var key in new[] { ZenStoreIds.PottedMarigold1, ZenStoreIds.PottedMarigold2, ZenStoreIds.PottedMarigold3 })
        {
            if (ZenStoreIds.GetRaw(storePurchases, key) <= 0) continue;
            var live = state.Plants.Count + (state.PendingLegacyPlants?.Count ?? 0);
            if (live >= LegacyPlantCap)
            {
                slotsSkipped++;
                diagnostics.Add($"legacySlotCompensation skippedCapacity key={key} globalCap={LegacyPlantCap}");
                continue;
            }
            var marigold = ZenGardenRules.CreatePotted("MARIGOLD", rng);
            marigold.DrawVariation = (DrawVariation)((int)DrawVariation.MarigoldWhite + rng.NextBelow(11));
            marigold.FeedingsPerGrow = 3;
            var index = ZenGardenRules.AddPottedPlantToMain(state, marigold, rng);
            if (index < 0)
            {
                marigold.Garden = GardenKind.Main;
                marigold.X = -1;
                marigold.Y = -1;
                state.PendingLegacyPlants ??= new List<ZenPottedPlant>();
                state.PendingLegacyPlants.Add(marigold);
            }
            slotsCompensated++;
            diagnostics.Add($"legacySlotCompensated key={key} marigold=MARIGOLD age=SPROUT feedings=3");
        }

        var chocolateBefore = ZenStoreIds.GetRaw(storePurchases, ZenStoreIds.Chocolate);
        var chocolateAfter = chocolateBefore;
        var storeChanged = false;
        if (legacyChocolateCount.HasValue && legacyChocolate > 0)
        {
            var existingStock = chocolateBefore >= ZenStoreIds.PurchaseCountOffset
                ? chocolateBefore - ZenStoreIds.PurchaseCountOffset
                : 0;
            var stock = Math.Max(existingStock, legacyChocolate);
            chocolateAfter = ZenStoreIds.PurchaseCountOffset + stock;
            if (chocolateAfter != chocolateBefore)
            {
                ZenStoreIds.SetRaw(storePurchases, ZenStoreIds.Chocolate, chocolateAfter);
                storeChanged = true;
            }
            diagnostics.Add($"legacyChocolate old={legacyChocolateCount.Value} rawBefore={chocolateBefore} rawAfter={chocolateAfter} existingStock={existingStock}");
        }

        diagnostics.Add($"legacyMigrationSummary plantsMinted={minted} inGarden={state.Plants.Count} pending={state.PendingLegacyPlants?.Count ?? 0} slotsCompensated={slotsCompensated} slotsSkipped={slotsSkipped}");
        return new ZenGardenMigrationResult
        {
            State = state,
            Migrated = true,
            StateCreated = true,
            ClearLegacyCounters = true,
            StorePurchasesChanged = storeChanged,
            LegacyPlantsRequested = requested,
            LegacyPlantsMinted = minted,
            LegacyPlantsPlaced = placed,
            LegacyOverflowCount = overflow,
            LegacyChocolateCount = legacyChocolate,
            ChocolateRawBefore = chocolateBefore,
            ChocolateRawAfter = chocolateAfter,
            LegacySlotsCompensated = slotsCompensated,
            LegacySlotsSkippedCapacity = slotsSkipped,
            Diagnostics = diagnostics,
        };
    }
}
