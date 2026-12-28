using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Core.ZenGarden;

/// <summary>projects/plants.json ids ordered by SeedIndex 0..48; used by the loot seed picker.</summary>
public static class ZenPlantCatalog
{
    public static readonly IReadOnlyList<string> OrderedSeedIds = new[]
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM", "DOOM_SHROOM",
        "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT",
        "SEA_SHROOM", "PLANTERN", "CACTUS", "BLOVER", "SPLIT_PEA", "STARFRUIT", "PUMPKIN", "MAGNET_SHROOM",
        "CABBAGE_PULT", "FLOWER_POT", "KERNEL_PULT", "COFFEE_BEAN", "GARLIC", "UMBRELLA_LEAF", "MARIGOLD", "MELON_PULT",
        "GATLING_PEA", "TWIN_SUNFLOWER", "GLOOM_SHROOM", "CATTAIL", "WINTER_MELON", "GOLD_MAGNET", "SPIKEROCK", "COB_CANNON", "IMITATER",
    };

    public const int MarigoldSeedIndex = 38;
    public const int FlowerPotSeedIndex = 33;

    public static bool TryGetSeedIndex(string? seedId, out int seedIndex)
    {
        if (!string.IsNullOrWhiteSpace(seedId))
        {
            for (var i = 0; i < OrderedSeedIds.Count; i++)
            {
                if (string.Equals(OrderedSeedIds[i], seedId, StringComparison.OrdinalIgnoreCase))
                {
                    seedIndex = i;
                    return true;
                }
            }
        }
        seedIndex = -1;
        return false;
    }

    public static bool TryCanonicalSeed(string? seedId, out string canonical)
    {
        if (TryGetSeedIndex(seedId, out var index))
        {
            canonical = OrderedSeedIds[index];
            return true;
        }
        canonical = string.Empty;
        return false;
    }

    public static bool IsValidSeed(string? seedId) => TryGetSeedIndex(seedId, out _);
}

public enum ZenLootBackground
{
    Other = 0,
    Day = 1,
    Night = 2,
    Pool = 3,
    Fog = 4,
    Roof = 5,
}

public readonly record struct ZenGardenLootChances(int PresentChance, int ChocolateChance, int ChocolateAdditionalChance)
{
    /// <summary>C: COIN_PRESENT_PLANT cumulative threshold before multiplying by zombie value.</summary>
    public int C => PresentChance;
    /// <summary>D: extra COIN_CHOCOLATE band after the present band, before multiplying by zombie value.</summary>
    public int D => ChocolateAdditionalChance;
    /// <summary>C+D: the cumulative ChocolateChance value expected by existing CoinDropRequest.</summary>
    public int CumulativeChocolate => ChocolateChance;
}

/// <summary>
/// Zen loot probability inputs, gift opening tables and Vasebreaker stage award choice.
/// Existing CoinRules.ResolveDropLootPiece consumes the two cumulative thresholds directly.
/// D-01 is preserved: the main drop gate requires AdventureFinished, not merely level>=45.
/// </summary>
public static class ZenGardenLootRules
{
    public const int PresentAdventureReplay = 24;
    public const int PresentSurvivalEndless = 3;
    public const int PresentOther = 12;
    public const int ChocolateAdventureReplay = 72;
    public const int ChocolateSurvivalEndless = 9;
    public const int ChocolateOther = 36;
    public const int MaxChocolateDropsAtCount = 10;

    public static bool CanDropChocolate(IReadOnlyDictionary<string, int>? purchases)
    {
        if (ZenInventoryView.Read(purchases) is not { HasStinky: true } inv) return false;
        return (long)inv.ChocolateRaw - ZenStoreIds.PurchaseCountOffset < MaxChocolateDropsAtCount;
    }

    public static int CountMainPlants(ZenGardenState? state)
    {
        var count = 0;
        if (state?.Plants == null) return 0;
        foreach (var p in state.Plants) if (p != null && p.Garden == GardenKind.Main) count++;
        return count;
    }

    /// <summary>IsZenGardenFull: only main plants plus, when requested, dropped award/plant presents.</summary>
    public static bool IsZenGardenFull(ZenGardenState? state, bool includeDroppedPresents, int droppedPresentCount = 0)
    {
        long count = CountMainPlants(state);
        if (includeDroppedPresents) count += Math.Max(0, droppedPresentCount);
        return count >= ZenGardenGrid.MainCapacity;
    }

    public static bool CanDropPottedPlantLoot(bool adventureFinished, ZenGardenState? state, int droppedPresentCount = 0) =>
        adventureFinished && !IsZenGardenFull(state, includeDroppedPresents: true, droppedPresentCount);

    /// <summary>
    /// C/D window values. The caller passes PresentChance=C and ChocolateChance=C+D to the
    /// existing CoinDropRequest; D alone is exposed for direct probability tables/probes.
    /// </summary>
    public static ZenGardenLootChances GetDropChances(bool adventureReplay, bool survivalEndless, bool canPotted, bool canChocolate)
    {
        var c = canPotted ? (adventureReplay ? PresentAdventureReplay : survivalEndless ? PresentSurvivalEndless : PresentOther) : 0;
        var d = canChocolate ? (adventureReplay ? ChocolateAdventureReplay : survivalEndless ? ChocolateSurvivalEndless : ChocolateOther) : 0;
        return new ZenGardenLootChances(c, c + d, d);
    }

    /// <summary>PickRandomSeedType: i=0..39 excluding MARIGOLD(38) and FLOWER_POT(33), in source order.</summary>
    public static string PickRandomSeedType(Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var pick = rng.NextBelow(38);
        // 0..32 -> same; 33..36 -> 34..37 (skip FLOWER_POT=33); 37 -> 39 (skip MARIGOLD=38).
        var seedIndex = pick < ZenPlantCatalog.FlowerPotSeedIndex
            ? pick
            : pick < ZenPlantCatalog.MarigoldSeedIndex - 1
                ? pick + 1
                : ZenPlantCatalog.MarigoldSeedIndex + 1;
        return ZenPlantCatalog.OrderedSeedIds[seedIndex];
    }

    /// <summary>Challenge::PuzzlePhaseComplete stage award: Rand(100) bands 15/15/70.</summary>
    public static CoinKind ResolvePuzzleAward(int roll, bool canPresent, bool canChocolate)
    {
        if (roll < 15) return canPresent ? CoinKind.AwardPresent : CoinKind.AwardMoneyBag;
        if (roll < 30) return canChocolate ? CoinKind.AwardChocolate : CoinKind.AwardMoneyBag;
        return CoinKind.AwardBagDiamond;
    }
}

/// <summary>Coin::Initialize present seed list (Coin.cpp:176-270). Each list order is significant to RNG.</summary>
public static class GiftPlantPicker
{
    public static readonly IReadOnlyList<string> DaySeeds = new[]
    { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "REPEATER", "POTATO_MINE", "SNOW_PEA", "CHOMPER" };
    public static readonly IReadOnlyList<string> NightSeeds = new[]
    { "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM", "DOOM_SHROOM" };
    public static readonly IReadOnlyList<string> PoolSeeds = new[]
    { "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT" };
    public static readonly IReadOnlyList<string> FogSeeds = new[]
    { "SEA_SHROOM", "PLANTERN", "CACTUS", "BLOVER", "SPLIT_PEA", "STARFRUIT", "PUMPKIN", "MAGNET_SHROOM" };
    public static readonly IReadOnlyList<string> RoofSeeds = new[]
    { "CABBAGE_PULT", "KERNEL_PULT", "COFFEE_BEAN", "GARLIC", "UMBRELLA_LEAF", "MELON_PULT" };

    public static IReadOnlyList<string> GetSeeds(ZenLootBackground background) => background switch
    {
        ZenLootBackground.Day => DaySeeds,
        ZenLootBackground.Night => NightSeeds,
        ZenLootBackground.Pool => PoolSeeds,
        ZenLootBackground.Fog => FogSeeds,
        ZenLootBackground.Roof => RoofSeeds,
        _ => Array.Empty<string>(),
    };

    public static string PickSeed(Mt19937 rng, ZenLootBackground background, bool survivalEndless = false,
        bool endlessIZombie = false, bool endlessScaryPotter = false)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var endless = survivalEndless || endlessIZombie || endlessScaryPotter;
        var table = GetSeeds(background);
        if (endless || table.Count == 0) return ZenGardenLootRules.PickRandomSeedType(rng);
        return table[rng.NextBelow(table.Count)];
    }

    /// <summary>CoinInitialize's spec: pick the background seed, then facing, feedings (same rng, source order).</summary>
    public static ZenPottedPlant CreateGiftSpec(Mt19937 rng, ZenLootBackground background, bool survivalEndless = false,
        bool endlessIZombie = false, bool endlessScaryPotter = false)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var seed = PickSeed(rng, background, survivalEndless, endlessIZombie, endlessScaryPotter);
        return ZenGardenRules.CreatePotted(seed, rng);
    }

    public static ZenPottedPlant CreateGiftPotted(Mt19937 rng, ZenLootBackground background, bool survivalEndless = false,
        bool endlessIZombie = false, bool endlessScaryPotter = false) =>
        CreateGiftSpec(rng, background, survivalEndless, endlessIZombie, endlessScaryPotter);
}
