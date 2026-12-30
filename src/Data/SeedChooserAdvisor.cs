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
    SeeingStars,
    PuffShroom,
    Sun,
    NightSun,
    Lily,
    Pool,
    Roof,
    ArtWallnut,
    ArtSunflower,
    Flyer,
    Upgrade,
}

/// <summary>SeedChooserScreen::OnStartButton result. MessageKey is the source [LawnStrings] key;
/// UpgradeTo/From are only populated for the eight CheckSeedUpgrade pairs (placeholder values
/// for SEED_CHOOSER_UPGRADE_WARNING). Callers localize via the real string table.</summary>
public sealed class SeedChooserStartDecision
{
    public SeedChooserStartWarning Warning { get; init; }
    public string MessageKey { get; init; } = string.Empty;
    public string UpgradeTo { get; init; } = string.Empty;
    public string UpgradeFrom { get; init; } = string.Empty;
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
    public static bool StageIsNight(LevelDefinition definition) =>
        BoardGeometry.StageIsNight(TerrainOf(definition)) || definition.Background?.Night == true;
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

    // SeedChooserScreen.cpp:688-695 exact CheckSeedUpgrade(to,from) pairs.
    private static readonly (string UpgradeTo, string UpgradeFrom)[] UpgradePairs =
    {
        ("GATLING_PEA", "REPEATER"), ("WINTER_MELON", "MELON_PULT"), ("TWIN_SUNFLOWER", "SUNFLOWER"),
        ("SPIKEROCK", "SPIKEWEED"), ("COB_CANNON", "KERNEL_PULT"), ("GOLD_MAGNET", "MAGNET_SHROOM"),
        ("GLOOM_SHROOM", "FUME_SHROOM"), ("CATTAIL", "LILY_PAD"),
    };

    // SeedChooserScreen.cpp:620-655 first-time tutorial level indexes (source mLevel).
    public const int NightSunTutorialLevelIndex = 11;
    public const int LilyTutorialLevelIndex = 21;

    private static SeedChooserStartDecision Warn(SeedChooserStartWarning warning) => new() { Warning = warning, MessageKey = StartWarningTextKey(warning) };

    /// <summary>SeedChooserScreen::CheckSeedUpgrade (599-608): returns the first picked upgrade
    /// whose base seed is not picked, in OnStartButton source pair order; null = all pass.</summary>
    public static (string UpgradeTo, string UpgradeFrom)? FirstMissingUpgradeBase(IEnumerable<string> picked)
    {
        var chosen = picked.ToList();
        foreach (var pair in UpgradePairs)
        {
            if (Picked(chosen, pair.UpgradeTo) && !Picked(chosen, pair.UpgradeFrom))
                return pair;
        }
        return null;
    }

    /// <summary>All SeedChooserScreen::OnStartButton (610-696) warnings in source check order.
    /// Each YES only permits continuing to the next entry; Repick returns to the chooser.
    /// Pure advisor only; it never blocks a plant or purchase. availableSeedIds is the ACTUAL
    /// current HasSeedType tree/chooser pool (e.g. finished5-1 replay pool49 includes FLOWER_POT).</summary>
    public static List<SeedChooserStartDecision> EvaluateStartButtonWarnings(LevelDefinition definition, IEnumerable<string> picked,
        bool firstTimeAdventure = true, IEnumerable<string>? waveZombieIds = null, IEnumerable<string>? plantedSeedIds = null,
        string? gameMode = null, IEnumerable<string>? availableSeedIds = null, bool survivalRepick = false)
    {
        var chosen = picked.ToList(); var planted = (plantedSeedIds ?? Array.Empty<string>()).ToList();
        var available = availableSeedIds is null ? null : new HashSet<string>(availableSeedIds, StringComparer.OrdinalIgnoreCase);
        var mode = string.IsNullOrEmpty(gameMode) ? definition.MinigameMode : gameMode;
        var decisions = new List<SeedChooserStartDecision>();
        if (string.Equals(mode, "seeing_stars", StringComparison.OrdinalIgnoreCase) && !Picked(chosen, "STARFRUIT")) decisions.Add(Warn(SeedChooserStartWarning.SeeingStars));
        if (firstTimeAdventure && definition.Index == NightSunTutorialLevelIndex && !Picked(chosen, "PUFF_SHROOM")) decisions.Add(Warn(SeedChooserStartWarning.PuffShroom));
        // v1.0.28 SeedChooserScreen::OnStartButton 630-657: the SUN and POOL warnings are skipped
        // during a Survival repick (mCutScene->IsSurvivalRepick()) because the previous stage's
        // plants remain on the lawn. The flyer warning (683) has no such skip; it consults the
        // currently planted Cattail/Cactus via plantedSeedIds.
        if (!survivalRepick && !SunProducerSeeds.Any(id => Picked(chosen, id)) && !string.Equals(mode, "last_stand", StringComparison.OrdinalIgnoreCase))
            decisions.Add(Warn(firstTimeAdventure && definition.Index == NightSunTutorialLevelIndex ? SeedChooserStartWarning.NightSun : SeedChooserStartWarning.Sun));
        if (!survivalRepick && StageHasPool(definition) && !new[] { "LILY_PAD", "SEA_SHROOM", "TANGLE_KELP" }.Any(id => Picked(chosen, id)))
            decisions.Add(Warn(firstTimeAdventure && definition.Index == LilyTutorialLevelIndex ? SeedChooserStartWarning.Lily : SeedChooserStartWarning.Pool));
        if (StageHasRoof(definition) && !Picked(chosen, FlowerPot) && UnlockedForAutoPick(definition, FlowerPot, available)) decisions.Add(Warn(SeedChooserStartWarning.Roof));
        if (string.Equals(mode, "art_challenge_wallnut", StringComparison.OrdinalIgnoreCase) && !Picked(chosen, "WALL_NUT")) decisions.Add(Warn(SeedChooserStartWarning.ArtWallnut));
        if (string.Equals(mode, "art_challenge_sunflower", StringComparison.OrdinalIgnoreCase) &&
            (!Picked(chosen, "STARFRUIT") || !Picked(chosen, Umbrella) || !Picked(chosen, "WALL_NUT"))) decisions.Add(Warn(SeedChooserStartWarning.ArtSunflower));
        // SeedChooserScreen::FlyersAreComming (568-583) scans the actual wave table, NOT allowedZombies.
        var flyersAreComing = (waveZombieIds ?? Array.Empty<string>()).Any(id => string.Equals(id, "BALLOON_ZOMBIE", StringComparison.OrdinalIgnoreCase));
        // FlyProtectionCurrentlyPlanted (585-596) checks only living CATTAIL/CACTUS; BLOVER is allowed only in the picked branch (680).
        var flyProtectionPlanted = planted.Any(id => string.Equals(id, "CATTAIL", StringComparison.OrdinalIgnoreCase) || string.Equals(id, "CACTUS", StringComparison.OrdinalIgnoreCase));
        if (flyersAreComing && !flyProtectionPlanted && !new[] { "CATTAIL", "CACTUS", Blover }.Any(id => Picked(chosen, id))) decisions.Add(Warn(SeedChooserStartWarning.Flyer));
        // v1.0.28 SeedChooserScreen::CheckSeedUpgrade 599-608: in Survival mode the upgrade
        // check returns true immediately, so picking an upgrade without its base never raises
        // SEED_CHOOSER_UPGRADE_WARNING. Other modes keep the warning.
        var survivalMode = definition.Survival is { Enabled: true };
        if (!survivalMode)
        {
            foreach (var pair in UpgradePairs)
            {
                if (Picked(chosen, pair.UpgradeTo) && !Picked(chosen, pair.UpgradeFrom))
                    decisions.Add(new SeedChooserStartDecision { Warning = SeedChooserStartWarning.Upgrade, MessageKey = "SEED_CHOOSER_UPGRADE_WARNING", UpgradeTo = pair.UpgradeTo, UpgradeFrom = pair.UpgradeFrom });
            }
        }
        return decisions;
    }

    /// <summary>First source-order warning convenience (null-equivalent None when all pass).</summary>
    public static SeedChooserStartDecision EvaluateStartButton(LevelDefinition definition, IEnumerable<string> picked,
        bool firstTimeAdventure = true, IEnumerable<string>? waveZombieIds = null, IEnumerable<string>? plantedSeedIds = null,
        string? gameMode = null, IEnumerable<string>? availableSeedIds = null, bool survivalRepick = false)
    {
        var all = EvaluateStartButtonWarnings(definition, picked, firstTimeAdventure, waveZombieIds, plantedSeedIds, gameMode, availableSeedIds, survivalRepick);
        return all.Count > 0 ? all[0] : new SeedChooserStartDecision { Warning = SeedChooserStartWarning.None, MessageKey = string.Empty };
    }

    /// <summary>Convenience predicate returning only the first warning enum; full UI must use
    /// EvaluateStartButtonWarnings so every YES advances to the next source warning.</summary>
    public static SeedChooserStartWarning CheckStartButton(LevelDefinition definition, IEnumerable<string> picked,
        bool firstTimeAdventure = true, IEnumerable<string>? waveZombieIds = null, IEnumerable<string>? plantedSeedIds = null,
        string? gameMode = null, IEnumerable<string>? availableSeedIds = null, bool survivalRepick = false) =>
        EvaluateStartButton(definition, picked, firstTimeAdventure, waveZombieIds, plantedSeedIds, gameMode, availableSeedIds, survivalRepick).Warning;

    public static string StartWarningTextKey(SeedChooserStartWarning warning) => warning switch
    {
        SeedChooserStartWarning.SeeingStars => "SEED_CHOOSER_SEEING_STARS_WARNING",
        SeedChooserStartWarning.PuffShroom => "SEED_CHOOSER_PUFFSHROOM_WARNING",
        SeedChooserStartWarning.Sun => "SEED_CHOOSER_SUN_WARNING",
        SeedChooserStartWarning.NightSun => "SEED_CHOOSER_NIGHT_SUN_WARNING",
        SeedChooserStartWarning.Lily => "SEED_CHOOSER_LILY_WARNING",
        SeedChooserStartWarning.Pool => "SEED_CHOOSER_POOL_WARNING",
        SeedChooserStartWarning.Roof => "SEED_CHOOSER_ROOF_WARNING",
        SeedChooserStartWarning.ArtWallnut => "SEED_CHOOSER_ART_WALLNUT_WARNING",
        SeedChooserStartWarning.ArtSunflower => "SEED_CHOOSER_ART_2_WARNING",
        SeedChooserStartWarning.Flyer => "SEED_CHOOSER_FLYER_WARNING",
        SeedChooserStartWarning.Upgrade => "SEED_CHOOSER_UPGRADE_WARNING",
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
        var levelSeed = GravePlacementRules.LevelRandSeed(boardSeed, definition.Index, playerId, finishedAdventure);
        if (levelSeed == 0u) levelSeed = 4357u; // MTRand::SRand(0) -> 4357 (MTRand.cpp:115-119)
        var rng = new Mt19937(levelSeed);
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
