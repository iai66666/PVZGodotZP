using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>Board::SeedNotRecommendedForLevel / SeedNotRecommendedToPick flags (Board.cpp:9048-9080;
/// SeedChooserScreen.cpp:317-323). Bit order mirrors source NotRecommend enum.</summary>
[Flags]
public enum SeedRecommendationFlags
{
    None = 0,
    Nocturnal = 1 << 0,
    NeedsPool = 1 << 1,
    NeedsGraves = 1 << 2,
    NeedsFog = 1 << 3,
    NeedsRoof = 1 << 4,
    OnRoof = 1 << 5,
    ForChallenge = 1 << 6,
    AtNight = 1 << 7,
}

/// <summary>SeedChooserScreen::OnStartButton warning results, in source check order.</summary>
public enum SeedChooserStartWarning
{
    None,
    Sun,
    NightSun,
    Pool,
    Roof,
    Flyer,
}

/// <summary>
/// Roof chooser advice (W5 M2, source PvZ-Portable SeedChooserScreen.cpp 208-274, 317-323,
/// 556-566, 610-662, 854-945; Board.cpp 9048-9080; Plant.cpp 5081-5136). This is pure data
/// advice only: it never changes what the player may pick, plant or buy. The source uses the
/// SeedType enum for these sets; this project's legacy seed ids are the same names.
/// </summary>
public static class SeedChooserAdvisor
{
    public const string Peashooter = "PEASHOOTER";
    public const string Torchwood = "TORCHWOOD";
    public const string FlowerPot = "FLOWER_POT";
    public const string Umbrella = "UMBRELLA_LEAF";
    public const string Blover = "BLOVER";
    public const string Imitater = "IMITATER";
    public const string CoffeeBean = "COFFEE_BEAN";

    // Plant.cpp:5081-5094 IsNocturnal.
    private static readonly HashSet<string> NocturnalSeeds = new(StringComparer.OrdinalIgnoreCase)
    {
        "PUFF_SHROOM", "SEA_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "HYPNO_SHROOM",
        "DOOM_SHROOM", "ICE_SHROOM", "MAGNET_SHROOM", "SCAREDY_SHROOM", "GLOOM_SHROOM",
    };

    // Plant.cpp:5111-5118 IsAquatic.
    private static readonly HashSet<string> AquaticSeeds = new(StringComparer.OrdinalIgnoreCase)
    { "LILY_PAD", "TANGLE_KELP", "SEA_SHROOM", "CATTAIL" };

    // Plant.cpp:5125-5136 IsUpgrade: Dave never auto-picks upgrades.
    private static readonly HashSet<string> UpgradeSeeds = new(StringComparer.OrdinalIgnoreCase)
    { "GATLING_PEA", "WINTER_MELON", "TWIN_SUNFLOWER", "SPIKEROCK", "COB_CANNON", "GOLD_MAGNET", "GLOOM_SHROOM", "CATTAIL" };

    // SeedChooserScreen.cpp:627-641 sun producers checked by OnStartButton.
    private static readonly HashSet<string> SunProducerSeeds = new(StringComparer.OrdinalIgnoreCase)
    { "SUNFLOWER", "TWIN_SUNFLOWER", "SUN_SHROOM" };

    private static TerrainKind TerrainOf(LevelDefinition definition) => definition.Terrain.Kind.ToLowerInvariant() switch
    {
        "night" => TerrainKind.Night, "fog" => TerrainKind.Fog, "pool" => TerrainKind.Pool, "roof" => TerrainKind.Roof, _ => TerrainKind.Day,
    };
    public static bool StageIsNight(LevelDefinition definition) => BoardGeometry.StageIsNight(TerrainOf(definition));
    public static bool StageHasRoof(LevelDefinition definition) => TerrainOf(definition) == TerrainKind.Roof;
    public static bool StageHasPool(LevelDefinition definition) => BoardGeometry.HasPool(TerrainOf(definition));
    public static bool StageHasFog(LevelDefinition definition) => definition.Fog?.Enabled == true;
    public static bool StageHasGraveStones(LevelDefinition definition) => definition.Graves is { Columns.Count: > 0 };

    public static bool IsNocturnalSeed(string seedId) => NocturnalSeeds.Contains(seedId);
    public static bool IsAquaticSeed(string seedId) => AquaticSeeds.Contains(seedId);
    public static bool IsUpgradeSeed(string seedId) => UpgradeSeeds.Contains(seedId);

    private static bool Picked(IEnumerable<string> picked, string seedId) =>
        picked.Any(id => string.Equals(id, seedId, StringComparison.OrdinalIgnoreCase));

    private static bool UnlockedForAutoPick(LevelDefinition definition, string seedId, IReadOnlyCollection<string>? availableSeedIds = null)
    {
        if (availableSeedIds is { Count: > 0 })
            return availableSeedIds.Contains(seedId, StringComparer.OrdinalIgnoreCase);
        if (definition.SeedBank.Chooser is { Pool.Count: > 0 } chooser)
            return chooser.Pool.Contains(seedId, StringComparer.OrdinalIgnoreCase);
        return true;
    }

    /// <summary>Board::SeedNotRecommendedForLevel (Board.cpp:9048-9080).</summary>
    public static SeedRecommendationFlags NotRecommendedForLevel(LevelDefinition definition, string seedId)
    {
        var flags = SeedRecommendationFlags.None;
        var night = StageIsNight(definition);
        var roof = StageHasRoof(definition);
        if (IsNocturnalSeed(seedId) && !night) flags |= SeedRecommendationFlags.Nocturnal;
        if (string.Equals(seedId, CoffeeBean, StringComparison.OrdinalIgnoreCase) && night) flags |= SeedRecommendationFlags.AtNight;
        if (string.Equals(seedId, "GRAVE_BUSTER", StringComparison.OrdinalIgnoreCase) && !StageHasGraveStones(definition)) flags |= SeedRecommendationFlags.NeedsGraves;
        if (string.Equals(seedId, "PLANTERN", StringComparison.OrdinalIgnoreCase) && !StageHasFog(definition)) flags |= SeedRecommendationFlags.NeedsFog;
        if (string.Equals(seedId, FlowerPot, StringComparison.OrdinalIgnoreCase) && !roof) flags |= SeedRecommendationFlags.NeedsRoof;
        if (roof && (string.Equals(seedId, "SPIKEWEED", StringComparison.OrdinalIgnoreCase) || string.Equals(seedId, "SPIKEROCK", StringComparison.OrdinalIgnoreCase))) flags |= SeedRecommendationFlags.OnRoof;
        if (!StageHasPool(definition) && IsAquaticSeed(seedId)) flags |= SeedRecommendationFlags.NeedsPool;
        return flags;
    }

    /// <summary>SeedChooserScreen::SeedNotRecommendedToPick: Instant Coffee clears ONLY the
    /// nocturnal flag after it is picked (all other flags stay).</summary>
    public static SeedRecommendationFlags NotRecommendedToPick(LevelDefinition definition, string seedId, IEnumerable<string> picked)
    {
        var flags = NotRecommendedForLevel(definition, seedId);
        if ((flags & SeedRecommendationFlags.Nocturnal) != 0 && Picked(picked, CoffeeBean))
            flags &= ~SeedRecommendationFlags.Nocturnal;
        return flags;
    }

    /// <summary>SeedChooserScreen::ShowToolTip warning priority; returns the source string key or empty.</summary>
    public static string TooltipWarningKey(SeedRecommendationFlags flags, bool crazyDavePicked)
    {
        if (crazyDavePicked) return "CRAZY_DAVE_WANTS";
        if ((flags & SeedRecommendationFlags.Nocturnal) != 0) return "NOCTURNAL_WARNING";
        return flags != SeedRecommendationFlags.None ? "NOT_RECOMMENDED_FOR_LEVEL" : string.Empty;
    }

    /// <summary>SeedChooserScreen::OnStartButton (610-662) for the ordinary adventure levels.
    /// HasSeedType(FLOWER_POT) is equivalent to the current chooser pool containing it here.</summary>
    public static SeedChooserStartWarning CheckStartButton(LevelDefinition definition, IEnumerable<string> picked)
    {
        var chosen = picked.ToList();
        if (!SunProducerSeeds.Any(id => Picked(chosen, id)))
            return StageIsNight(definition) ? SeedChooserStartWarning.NightSun : SeedChooserStartWarning.Sun;
        if (StageHasPool(definition) && !new[] { "LILY_PAD", "SEA_SHROOM", "TANGLE_KELP" }.Any(id => Picked(chosen, id)))
            return SeedChooserStartWarning.Pool;
        if (StageHasRoof(definition) && !Picked(chosen, FlowerPot) && UnlockedForAutoPick(definition, FlowerPot))
            return SeedChooserStartWarning.Roof;
        if (definition.AllowedZombies.Any(id => string.Equals(id, "BALLOON_ZOMBIE", StringComparison.OrdinalIgnoreCase)) &&
            !new[] { "CATTAIL", "CACTUS", "BLOVER" }.Any(id => Picked(chosen, id)))
            return SeedChooserStartWarning.Flyer;
        return SeedChooserStartWarning.None;
    }

    public static string StartWarningTextKey(SeedChooserStartWarning warning) => warning switch
    {
        SeedChooserStartWarning.Sun => "SEED_CHOOSER_SUN_WARNING",
        SeedChooserStartWarning.NightSun => "SEED_CHOOSER_NIGHT_SUN_WARNING",
        SeedChooserStartWarning.Pool => "SEED_CHOOSER_POOL_WARNING",
        SeedChooserStartWarning.Roof => "SEED_CHOOSER_ROOF_WARNING",
        SeedChooserStartWarning.Flyer => "SEED_CHOOSER_FLYER_WARNING",
        _ => string.Empty,
    };

    /// <summary>SeedChooserScreen::CrazyDavePickSeeds weights (208-274). Used only by the
    /// finished-adventure replay auto-pick; roof zeroes TORCHWOOD and BUNGEE/CATAPULT enables
    /// UMBRELLA_LEAF, BALLOON/fog enables BLOVER. All weights are in seed-index order.</summary>
    public static Dictionary<string, int> CrazyDaveSeedWeights(LevelDefinition definition, GameData data, IEnumerable<string>? availableSeedIds = null)
    {
        HashSet<string>? available = availableSeedIds is null ? null : new HashSet<string>(availableSeedIds, StringComparer.OrdinalIgnoreCase);
        var weights = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var plant in data.Plants.OrderBy(p => p.SeedIndex))
        {
            var id = plant.Id;
            var weight = 0;
            var excluded = !UnlockedForAutoPick(definition, id, available) ||
                NotRecommendedToPick(definition, id, Array.Empty<string>()) != SeedRecommendationFlags.None ||
                IsUpgradeSeed(id) || string.Equals(id, Imitater, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(id, Umbrella, StringComparison.OrdinalIgnoreCase) || string.Equals(id, Blover, StringComparison.OrdinalIgnoreCase);
            if (!excluded) weight = 1;
            weights[id] = weight;
        }
        if (definition.AllowedZombies.Any(id => string.Equals(id, "BUNGEE_ZOMBIE", StringComparison.OrdinalIgnoreCase) || string.Equals(id, "CATAPULT_ZOMBIE", StringComparison.OrdinalIgnoreCase)) && weights.ContainsKey(Umbrella) && UnlockedForAutoPick(definition, Umbrella, available)) weights[Umbrella] = 1;
        if ((definition.AllowedZombies.Any(id => string.Equals(id, "BALLOON_ZOMBIE", StringComparison.OrdinalIgnoreCase)) || StageHasFog(definition)) && weights.ContainsKey(Blover) && UnlockedForAutoPick(definition, Blover, available)) weights[Blover] = 1;
        if (StageHasRoof(definition) && weights.ContainsKey(Torchwood)) weights[Torchwood] = 0;
        return weights;
    }

    /// <summary>SeedChooserScreen::CrazyDavePickSeeds: three weighted draws without replacement
    /// from a level-RNG seeded MTRand (GetLevelRandSeed via GravePlacementRules).</summary>
    public static List<string> CrazyDavePickSeeds(LevelDefinition definition, GameData data, uint boardSeed, int playerId = 0, int finishedAdventure = 1, IEnumerable<string>? availableSeedIds = null)
    {
        var weights = CrazyDaveSeedWeights(definition, data, availableSeedIds);
        var order = data.Plants.OrderBy(p => p.SeedIndex).Select(p => p.Id).ToList();
        var rng = new Mt19937(GravePlacementRules.LevelRandSeed(boardSeed, definition.Index, playerId, finishedAdventure));
        var picks = new List<string>(3);
        for (var i = 0; i < 3; i++)
        {
            var total = order.Sum(id => weights[id]);
            if (total <= 0) break;
            var roll = rng.NextBelow(total);
            var cumulative = 0;
            foreach (var id in order)
            {
                cumulative += weights[id];
                if (cumulative > roll) { picks.Add(id); weights[id] = 0; break; }
            }
        }
        return picks;
    }
}
