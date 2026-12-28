using System;
using System.Collections.Generic;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core.ZenGarden;

public readonly record struct ZenCoinSpawn(CoinKind Kind, int X, int Y);

public sealed record ZenWateredOutcome(int TimeSpan, int TimesFed, long LastWatered, PottedPlantNeed Need,
    ZenTutorialState NextTutorialState, string? AdviceKey, IReadOnlyList<ZenCoinSpawn> Coins);

public sealed record ZenFertilizedOutcome(PottedPlantAge PreviousAge, PottedPlantAge NewAge,
    bool ReplayPlacement, int StateCountdown, bool PlayLoadingBarFlower, bool PlayPlantGrowFoley,
    bool PlaySpawnSunFoley, IReadOnlyList<ZenCoinSpawn> Coins);

public sealed record ZenFulfillNeedOutcome(IReadOnlyList<ZenCoinSpawn> Coins);

public sealed record ZenChocolateOutcome(long LastChocolate, int LaunchCounter, int ParticleX, int ParticleY,
    int ParticleRenderOrderOffset);

public sealed record ZenProductionOutcome(int LaunchCounter, float? NewAnimationRate, bool ResetLaunchCounter,
    CoinKind? Coin, bool PlaySpawnSun);

public sealed class ZenPlantVisualTransition
{
    public bool Changed { get; init; }
    public ZenPlantVisualState? PreviousState { get; init; }
    public ZenPlantVisualState NewState { get; init; }
    public bool RemoveHappyEffect { get; init; }
    public bool AddHappyEffect { get; init; }
    /// <summary>null = no pot/no change, true = set Pot_top to dark, false = clear the override.</summary>
    public bool? PotTopDarkOverride { get; init; }
    /// <summary>null = leave sleep flag alone; otherwise set it (false only for a new HAPPY state).</summary>
    public bool? SleepAfter { get; init; }
}

public sealed class ZenPlantTickOutcome
{
    public bool TimersReset { get; init; }
    public bool WasAsleep { get; init; }
    public int StateCountdown { get; init; }
    public bool ResetLaunchCounter { get; init; }
    public float? NewAnimationRate { get; init; }
    public CoinKind? Coin { get; init; }
    public bool PlaySpawnSun { get; init; }
    public ZenPlantVisualState VisualState { get; init; }
    public bool VisualStateChanged { get; init; }
    public ZenPlantVisualTransition? VisualTransition { get; init; }
}

/// <summary>
/// Pure Zen Garden state rules, transcribed from Lawn/ZenGarden.cpp (1051) and
/// PlayerInfo::PottedPlant::InitializePottedPlant. No Godot or wall-clock dependency:
/// every time gate takes an IZenClock and every random draw takes an Mt19937.
/// Coin spawns are board/content PIXEL positions (cell pixel origin + source offsets);
/// persisted Plant.X/Y remain GRID coordinates.
/// </summary>
public static class ZenGardenRules
{
    public const int MaxPottedPlants = 200;
    public const int MainCapacity = ZenGardenGrid.MainCapacity;
    public const int FertilizerTutorialRefill = 5;
    public const string KeepWateringAdviceKey = "ADVICE_ZEN_GARDEN_KEEP_WATERING";
    public const string FoundChocolateAdviceKey = ZenInventoryRules.FoundChocolateAdviceKey;

    public static bool IsNocturnalSeed(string? seed) => !string.IsNullOrWhiteSpace(seed) && SeedChooserAdvisor.IsNocturnalSeed(seed);
    public static bool IsAquaticSeed(string? seed) => !string.IsNullOrWhiteSpace(seed) && SeedChooserAdvisor.IsAquaticSeed(seed);

    /// <summary>PottedPlant::InitializePottedPlant: facing draw first, then FeedingsPerGrow 3..5 inclusive.</summary>
    public static ZenPottedPlant CreatePotted(string seed, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (!ZenPlantCatalog.TryCanonicalSeed(seed, out var canonical))
            throw new ArgumentException($"Unknown plant seed id '{seed}'.", nameof(seed));
        var plant = new ZenPottedPlant
        {
            Seed = canonical,
            Garden = GardenKind.Main,
            X = 0,
            Y = 0,
            DrawVariation = DrawVariation.Normal,
            Age = PottedPlantAge.Sprout,
            TimesFed = 0,
            Need = PottedPlantNeed.None,
            LastWatered = 0,
            LastNeedFulfilled = 0,
            LastFertilized = 0,
            LastChocolate = 0,
        };
        // Original: RandRangeInt(FACING_RIGHT, FACING_LEFT), then RandRangeInt(3, 5).
        plant.FacingLeft = rng.NextBelow(2) == (int)ZenFacing.Left;
        plant.FeedingsPerGrow = rng.NextBelow(3) + 3;
        return plant;
    }

    public static bool WasPlantNeedFulfilledToday(ZenPottedPlant plant, IZenClock clock)
    {
        var now = clock.UnixNow;
        if (now - plant.LastNeedFulfilled < 3600) return true;
        var nowLocal = clock.LocalNow;
        var lastLocal = UnixToLocal(plant.LastNeedFulfilled);
        return nowLocal.Year <= lastLocal.Year && nowLocal.DayOfYear <= lastLocal.DayOfYear;
    }

    public static bool PlantShouldRefreshNeed(ZenPottedPlant plant, IZenClock clock)
    {
        var now = clock.UnixNow;
        if (now - plant.LastWatered < 3600) return false;
        var nowLocal = clock.LocalNow;
        var lastLocal = UnixToLocal(plant.LastWatered);
        return nowLocal.Year > lastLocal.Year || nowLocal.DayOfYear > lastLocal.DayOfYear;
    }

    public static bool WasPlantFertilizedInLastHour(ZenPottedPlant plant, IZenClock clock) =>
        clock.UnixNow - plant.LastFertilized < 3600;

    public static bool PlantHighOnChocolate(ZenPottedPlant plant, IZenClock clock) =>
        clock.UnixNow - plant.LastChocolate < 300;

    public static bool PlantCanHaveChocolate(ZenPottedPlant plant, IZenClock clock) =>
        plant.Age == PottedPlantAge.Full && WasPlantNeedFulfilledToday(plant, clock) && !PlantHighOnChocolate(plant, clock);

    /// <summary>GetPlantsNeed in the exact source early-return order (Z:812-877).</summary>
    public static PottedPlantNeed GetPlantsNeed(ZenPottedPlant plant, IZenClock clock)
    {
        if (plant.Age != PottedPlantAge.Sprout && IsNocturnalSeed(plant.Seed) && plant.Garden == GardenKind.Main)
            return PottedPlantNeed.None;
        if (plant.Garden == GardenKind.Wheelbarrow)
            return PottedPlantNeed.None;

        var now = clock.UnixNow;
        var sinceWatered = now - plant.LastWatered;
        var tooLongSinceWatering = sinceWatered > 15;
        var tooShortSinceWatering = sinceWatered < 3;
        if (WasPlantFertilizedInLastHour(plant, clock) || WasPlantNeedFulfilledToday(plant, clock))
            return PottedPlantNeed.None;

        if (IsAquaticSeed(plant.Seed) && plant.Age != PottedPlantAge.Sprout)
        {
            if (plant.Age == PottedPlantAge.Full)
                return PlantShouldRefreshNeed(plant, clock) ? PottedPlantNeed.None : plant.Need;
            return plant.Garden == GardenKind.Aquarium ? PottedPlantNeed.Fertilizer : PottedPlantNeed.None;
        }
        if (!tooLongSinceWatering) return PottedPlantNeed.None;
        if (plant.TimesFed < plant.FeedingsPerGrow) return PottedPlantNeed.Water;
        if (tooShortSinceWatering) return PottedPlantNeed.None;
        if (plant.Age != PottedPlantAge.Full) return PottedPlantNeed.Fertilizer;
        if (PlantShouldRefreshNeed(plant, clock)) return PottedPlantNeed.None;
        if (plant.Need != PottedPlantNeed.None) return plant.Need;
        return PottedPlantNeed.Water;
    }

    public static bool PlantsNeedWater(ZenGardenState? state, IZenClock clock)
    {
        if (state?.Plants == null) return false;
        foreach (var plant in state.Plants)
            if (plant != null && GetPlantsNeed(plant, clock) == PottedPlantNeed.Water) return true;
        return false;
    }

    public static int CountPlantsNeedingFertilizer(ZenGardenState? state, IZenClock clock)
    {
        var count = 0;
        if (state?.Plants == null) return 0;
        foreach (var plant in state.Plants)
            if (plant != null && GetPlantsNeed(plant, clock) == PottedPlantNeed.Fertilizer) count++;
        return count;
    }

    /// <summary>AllPlantsHaveBeenFertilized: any remaining sprout anywhere makes it false.</summary>
    public static bool AllPlantsHaveBeenFertilized(ZenGardenState? state) =>
        state?.Plants == null || state.Plants.TrueForAll(plant => plant == null || plant.Age != PottedPlantAge.Sprout);

    /// <summary>Watered state mutation (Z:615-638). Always consumes the span draw, even in tutorial states 23/24.</summary>
    public static ZenWateredOutcome Watered(ZenPottedPlant plant, IZenClock clock, Mt19937 rng, ZenTutorialState tutorialState = ZenTutorialState.Off)
    {
        ArgumentNullException.ThrowIfNull(plant);
        ArgumentNullException.ThrowIfNull(rng);
        plant.TimesFed++;
        var span = rng.NextBelow(9); // RandRangeInt(0,8)
        if (tutorialState is ZenTutorialState.WaterPlant or ZenTutorialState.KeepWatering) span = 9;
        plant.LastWatered = clock.UnixNow - span;
        if (plant.Age == PottedPlantAge.Full && plant.Need == PottedPlantNeed.None)
            plant.Need = (PottedPlantNeed)((int)PottedPlantNeed.BugSpray + rng.NextBelow(2)); // BugSpray..Phonograph

        var origin = GetPlantPixelOrigin(plant);
        var coins = new[] { new ZenCoinSpawn(CoinKind.Silver, origin.X + 40, origin.Y) };
        var nextTutorial = tutorialState;
        string? advice = null;
        if (tutorialState == ZenTutorialState.WaterPlant)
        {
            nextTutorial = ZenTutorialState.KeepWatering;
            advice = KeepWateringAdviceKey;
        }
        return new ZenWateredOutcome(span, plant.TimesFed, plant.LastWatered, plant.Need, nextTutorial, advice, coins);
    }

    /// <summary>PlantFertilized (Z:497-539). Resulting age selects the re-place branch and the coin fan.</summary>
    public static ZenFertilizedOutcome Fertilized(ZenPottedPlant plant, IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(plant);
        var previous = plant.Age;
        plant.LastFertilized = clock.UnixNow;
        plant.Age = (PottedPlantAge)((int)plant.Age + 1);
        plant.Need = PottedPlantNeed.None;
        plant.TimesFed = 0;

        var replay = plant.Age == PottedPlantAge.Small;
        var countdown = replay ? 0 : 100;
        var origin = GetPlantPixelOrigin(plant);
        var coins = new List<ZenCoinSpawn>();
        if (plant.Age == PottedPlantAge.Small)
            coins.Add(new(CoinKind.Gold, origin.X + 40, origin.Y));
        else if (plant.Age == PottedPlantAge.Medium)
        {
            coins.Add(new(CoinKind.Gold, origin.X + 30, origin.Y));
            coins.Add(new(CoinKind.Gold, origin.X + 50, origin.Y));
        }
        else if (plant.Age == PottedPlantAge.Full)
        {
            if (string.Equals(plant.Seed, "MARIGOLD", StringComparison.OrdinalIgnoreCase))
                coins.Add(new(CoinKind.Diamond, origin.X + 40, origin.Y));
            else
            {
                coins.Add(new(CoinKind.Diamond, origin.X + 10, origin.Y));
                coins.Add(new(CoinKind.Diamond, origin.X + 70, origin.Y));
            }
        }
        return new ZenFertilizedOutcome(previous, plant.Age, replay, countdown, replay, !replay, true, coins);
    }

    /// <summary>PlantFulfillNeed (Z:542-557), used only for BugSpray/Phonograph.</summary>
    public static ZenFulfillNeedOutcome FulfillNeed(ZenPottedPlant plant, IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(plant);
        plant.LastNeedFulfilled = clock.UnixNow;
        plant.Need = PottedPlantNeed.None;
        plant.TimesFed = 0;
        var origin = GetPlantPixelOrigin(plant);
        var coins = new List<ZenCoinSpawn> { new(CoinKind.Gold, origin.X + 40, origin.Y) };
        if (IsNocturnalSeed(plant.Seed) || IsAquaticSeed(plant.Seed))
        {
            coins.Add(new(CoinKind.Gold, origin.X + 10, origin.Y));
            coins.Add(new(CoinKind.Gold, origin.X + 70, origin.Y));
        }
        return new ZenFulfillNeedOutcome(coins);
    }

    public static ZenChocolateOutcome FeedChocolate(ZenPottedPlant plant, IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(plant);
        plant.LastChocolate = clock.UnixNow;
        var origin = GetPlantPixelOrigin(plant);
        return new ZenChocolateOutcome(clock.UnixNow, 60, origin.X + 40, origin.Y + 40, 1);
    }

    /// <summary>RefreshPlantNeeds (Z:772-789). Returns true only on the full + calendar/hour gate path.</summary>
    public static bool RefreshPlantNeeds(ZenPottedPlant plant, IZenClock clock, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(plant);
        ArgumentNullException.ThrowIfNull(rng);
        if (plant.Age != PottedPlantAge.Full || !PlantShouldRefreshNeed(plant, clock)) return false;
        if (IsAquaticSeed(plant.Seed))
        {
            plant.LastWatered = clock.UnixNow;
            plant.Need = (PottedPlantNeed)((int)PottedPlantNeed.BugSpray + rng.NextBelow(2));
        }
        else
        {
            plant.TimesFed = 0;
            plant.Need = PottedPlantNeed.None;
        }
        return true;
    }

    public static int UpdatePlantNeeds(ZenGardenState? state, IZenClock clock, Mt19937 rng)
    {
        if (state?.Plants == null) return 0;
        var updated = 0;
        foreach (var plant in state.Plants)
            if (plant != null && RefreshPlantNeeds(plant, clock, rng)) updated++;
        return updated;
    }

    public static bool IsAnyPlantTimerInFuture(ZenPottedPlant plant, long now) =>
        plant.LastWatered > now || plant.LastNeedFulfilled > now || plant.LastFertilized > now || plant.LastChocolate > now;

    public static void ResetPlantTimers(ZenPottedPlant plant)
    {
        ArgumentNullException.ThrowIfNull(plant);
        plant.LastWatered = 0;
        plant.LastNeedFulfilled = 0;
        plant.LastFertilized = 0;
        plant.LastChocolate = 0;
    }

    /// <summary>Reset all four timers (never clamp) when any is ahead of now. Returns true when it reset.</summary>
    public static bool NormalizePlantTimers(ZenPottedPlant plant, IZenClock clock)
    {
        if (!IsAnyPlantTimerInFuture(plant, clock.UnixNow)) return false;
        ResetPlantTimers(plant);
        return true;
    }

    public static int GetMinutesSinceHappy(ZenPottedPlant plant, IZenClock clock) =>
        GetMinutesSinceHappy(plant, clock, PlantHighOnChocolate(plant, clock));

    private static int GetMinutesSinceHappy(ZenPottedPlant plant, IZenClock clock, bool highOnChocolate)
    {
        if (highOnChocolate) return 0;
        return (int)((clock.UnixNow - plant.LastNeedFulfilled) / 60);
    }

    /// <summary>TodAnimateCurve(..., CURVE_LINEAR) with the original float clamp and round-half-away truncation.</summary>
    public static int AnimateCurveInt(int timeStart, int timeEnd, int timeAge, int positionStart, int positionEnd)
    {
        if (timeAge <= timeStart) return positionStart;
        if (timeAge >= timeEnd) return positionEnd;
        var warped = (timeAge - timeStart) / (float)(timeEnd - timeStart);
        var value = (positionEnd - positionStart) * warped + positionStart;
        return value > 0f ? (int)(value + 0.5f) : (int)(value - 0.5f);
    }

    /// <summary>PlantSetLaunchCounter: linear 3000..15000 for happy minutes 5..30, then 1800..counterMax inclusive.</summary>
    public static int SetLaunchCounter(int minutesSinceHappy, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var counterMax = AnimateCurveInt(5, 30, minutesSinceHappy, 3000, 15000);
        return 1800 + rng.NextBelow(counterMax - 1800 + 1);
    }

    /// <summary>SetPlantAnimSpeed decision; null means the current rate already has the right high/normal class (no draw).</summary>
    public static float? ResolveAnimationRate(ZenPottedPlant plant, bool highOnChocolate, bool alreadyAtHighRate, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(plant);
        ArgumentNullException.ThrowIfNull(rng);
        if (alreadyAtHighRate == highOnChocolate) return null;
        var key = (plant.Seed ?? string.Empty).Replace("_", string.Empty).ToUpperInvariant();
        float target;
        switch (key)
        {
            case "PEASHOOTER": case "SNOWPEA": case "REPEATER": case "LEFTPEATER":
            case "GATLINGPEA": case "SPLITPEA": case "THREEPEATER": case "MARIGOLD":
                target = 15f + (float)rng.NextFloatRange(5.0);
                break;
            case "POTATOMINE":
                target = 12f;
                break;
            default:
                target = 10f + (float)rng.NextFloatRange(5.0);
                break;
        }
        if (highOnChocolate) target = MathF.Max(25f, target * 2f);
        return target;
    }

    /// <summary>PlantUpdateProduction (Z:2241-2265), including the SetPlantAnimSpeed RNG draw before the choc second decrement.</summary>
    public static ZenProductionOutcome UpdateProduction(ZenPottedPlant plant, int launchCounter, bool alreadyAtHighRate,
        IZenClock clock, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(plant);
        ArgumentNullException.ThrowIfNull(rng);
        var high = PlantHighOnChocolate(plant, clock);
        var newRate = ResolveAnimationRate(plant, high, alreadyAtHighRate, rng);
        launchCounter--;
        if (high) launchCounter--;
        if (launchCounter > 0)
            return new ZenProductionOutcome(launchCounter, newRate, false, null, false);

        var minutes = GetMinutesSinceHappy(plant, clock, high);
        launchCounter = SetLaunchCounter(minutes, rng);
        var roll = rng.NextBelow(1000);
        var coin = ResolveProductionCoinKind(roll, minutes);
        return new ZenProductionOutcome(launchCounter, newRate, true, coin, true);
    }

    /// <summary>E10 boundary helper: Rand(1000) roll + linear happy curve, Gold when total &lt; 100 else Silver.</summary>
    public static CoinKind ResolveProductionCoinKind(int roll, int minutesSinceHappy)
    {
        var hit = roll + AnimateCurveInt(5, 30, minutesSinceHappy, 0, 80);
        return hit < 100 ? CoinKind.Gold : CoinKind.Silver;
    }

    public static ZenPlantVisualState ResolveVisualState(ZenPottedPlant plant, bool isAsleep, IZenClock clock)
    {
        var need = GetPlantsNeed(plant, clock);
        if (need == PottedPlantNeed.Water) return ZenPlantVisualState.NotReady;
        if (need == PottedPlantNeed.None)
        {
            if (WasPlantNeedFulfilledToday(plant, clock)) return ZenPlantVisualState.Happy;
            if (isAsleep) return ZenPlantVisualState.NotReady;
            return ZenPlantVisualState.Watered;
        }
        return ZenPlantVisualState.Needy;
    }

    /// <summary>Pure effect-state transition (Z:641-703); previous == new yields Changed=false with no side effects.</summary>
    public static ZenPlantVisualTransition ResolveStateTransition(ZenPlantVisualState? previousState,
        ZenPlantVisualState newState, string seed, bool hasPot, bool isAquatic, bool stageIsNight = false)
    {
        if (previousState == newState) return new ZenPlantVisualTransition { PreviousState = previousState, NewState = newState };
        var isHappy = newState == ZenPlantVisualState.Happy;
        var dark = hasPot && !isAquatic
            ? newState is ZenPlantVisualState.Watered or ZenPlantVisualState.Needy or ZenPlantVisualState.Happy
            : (bool?)null;
        var sleep = isHappy ? false : IsNocturnalSeed(seed) && !stageIsNight ? true : (bool?)null;
        return new ZenPlantVisualTransition
        {
            Changed = true,
            PreviousState = previousState,
            NewState = newState,
            RemoveHappyEffect = previousState == ZenPlantVisualState.Happy,
            AddHappyEffect = isHappy,
            PotTopDarkOverride = dark,
            SleepAfter = sleep,
        };
    }

    /// <summary>
    /// Complete awake/asleep PottedPlantUpdate order. The two countdown decrements mirror
    /// the source's PottedPlantUpdate and Plant::UpdateAbilities pair, both skipped while asleep.
    /// Callers should use this instead of decrementing the view countdown again.
    /// </summary>
    public static ZenPlantTickOutcome TickPottedPlant(ZenPottedPlant plant, ZenPlantRuntimeState runtime, IZenClock clock,
        Mt19937 rng, bool hasPot = true, bool stageIsNight = false, bool includeSecondCountdownDecrement = true)
    {
        ArgumentNullException.ThrowIfNull(plant);
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(rng);
        var timersReset = NormalizePlantTimers(plant, clock);
        if (runtime.IsAsleep)
        {
            var current = runtime.VisualState ?? ResolveVisualState(plant, runtime.IsAsleep, clock);
            runtime.VisualState = current;
            return new ZenPlantTickOutcome
            {
                TimersReset = timersReset,
                WasAsleep = true,
                StateCountdown = runtime.StateCountdown,
                VisualState = current,
            };
        }

        if (runtime.StateCountdown > 0) runtime.StateCountdown--;
        if (includeSecondCountdownDecrement && runtime.StateCountdown > 0) runtime.StateCountdown--;

        ZenProductionOutcome? production = null;
        if (plant.Age == PottedPlantAge.Full && WasPlantNeedFulfilledToday(plant, clock))
        {
            production = UpdateProduction(plant, runtime.LaunchCounter, runtime.BodyAnimRate >= 25f, clock, rng);
            runtime.LaunchCounter = production.LaunchCounter;
            if (production.NewAnimationRate.HasValue) runtime.BodyAnimRate = production.NewAnimationRate.Value;
        }

        var previous = runtime.VisualState;
        var next = ResolveVisualState(plant, runtime.IsAsleep, clock);
        var transition = ResolveStateTransition(previous, next, plant.Seed, hasPot, IsAquaticSeed(plant.Seed), stageIsNight);
        runtime.VisualState = next;
        if (transition.SleepAfter.HasValue) runtime.IsAsleep = transition.SleepAfter.Value;
        return new ZenPlantTickOutcome
        {
            TimersReset = timersReset,
            WasAsleep = false,
            StateCountdown = runtime.StateCountdown,
            ResetLaunchCounter = production?.ResetLaunchCounter ?? false,
            NewAnimationRate = production?.NewAnimationRate,
            Coin = production?.Coin,
            PlaySpawnSun = production?.PlaySpawnSun ?? false,
            VisualState = next,
            VisualStateChanged = transition.Changed,
            VisualTransition = transition,
        };
    }

    /// <summary>GetPlantSellPrice (Z:384-428); invalid age returns 0.</summary>
    public static int GetPlantSellPrice(string? seed, PottedPlantAge age)
    {
        var marigold = string.Equals(seed, "MARIGOLD", StringComparison.OrdinalIgnoreCase);
        if (marigold)
        {
            return age switch
            {
                PottedPlantAge.Sprout => 150,
                PottedPlantAge.Small => 200,
                PottedPlantAge.Medium => 250,
                PottedPlantAge.Full => 300,
                _ => 0,
            };
        }
        return age switch
        {
            PottedPlantAge.Sprout => 150,
            PottedPlantAge.Small => 300,
            PottedPlantAge.Medium => 500,
            PottedPlantAge.Full => IsNocturnalSeed(seed) || IsAquaticSeed(seed) ? 1000 : 800,
            _ => 0,
        };
    }

    public static ZenGridPoint GetPlantPixelOrigin(ZenPottedPlant plant)
    {
        ArgumentNullException.ThrowIfNull(plant);
        return ZenGardenGrid.TryGridToPixel(plant.Garden, plant.X, plant.Y, out var x, out var y)
            ? new ZenGridPoint(x, y)
            : new ZenGridPoint(0, 0);
    }

    /// <summary>IsPlantInGoldWateringCanRange center test (Board.cpp:3122-3143); caller still enforces top-plant.</summary>
    public static bool IsInGoldWateringCanRange(int mouseX, int mouseY, int plantPixelX, int plantPixelY)
    {
        var centerX = plantPixelX + 40;
        var centerY = plantPixelY + 40;
        return centerX >= mouseX - 70 && centerX < mouseX + 90 && centerY >= mouseY - 80 && centerY < mouseY + 80;
    }

    /// <summary>Aquarium accepts only aquatic seeds; wheelbarrow is not a planting surface.</summary>
    public static bool CanPlantInGarden(string? seed, GardenKind garden)
    {
        if (!Enum.IsDefined(garden) || garden == GardenKind.Wheelbarrow) return false;
        return garden != GardenKind.Aquarium || IsAquaticSeed(seed);
    }

    public static int FindPottedPlantAt(ZenGardenState? state, GardenKind garden, int x, int y)
    {
        if (state?.Plants == null) return -1;
        for (var i = 0; i < state.Plants.Count; i++)
        {
            var p = state.Plants[i];
            if (p != null && p.Garden == garden && p.X == x && p.Y == y) return i;
        }
        return -1;
    }

    public static int GetPottedPlantInWheelbarrow(ZenGardenState? state)
    {
        if (state?.Plants == null) return -1;
        for (var i = 0; i < state.Plants.Count; i++)
            if (state.Plants[i]?.Garden == GardenKind.Wheelbarrow) return i;
        return -1;
    }

    /// <summary>
    /// Compatibility-only overflow promotion: pending legacy plants are already minted owned
    /// plants. They occupy the first free main spot in canonical grid order when one exists.
    /// Normal adds/sells call this automatically; the returned count is useful for probes.
    /// </summary>
    public static int PromotePendingLegacyPlants(ZenGardenState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.PendingLegacyPlants == null || state.PendingLegacyPlants.Count == 0) return 0;
        state.Plants ??= new List<ZenPottedPlant>();
        var promoted = 0;
        while (state.PendingLegacyPlants.Count > 0 && state.Plants.Count < MaxPottedPlants)
        {
            if (!ZenGardenGrid.TryFindFirstOpenMainSpot(state, out var spot)) break;
            var pending = state.PendingLegacyPlants[0];
            state.PendingLegacyPlants.RemoveAt(0);
            if (pending == null) continue;
            pending.Garden = GardenKind.Main;
            pending.X = spot.X;
            pending.Y = spot.Y;
            state.Plants.Add(pending);
            promoted++;
        }
        if (state.PendingLegacyPlants.Count == 0) state.PendingLegacyPlants = null;
        return promoted;
    }

    /// <summary>
    /// ZenGarden::AddPottedPlant: copy the spec, force MAIN, clear LastWatered, pick a uniform
    /// open main spot, append (index = old count). Returns -1 without mutating when global 200
    /// or main 32 capacity is exhausted. Dave-covered spots are excluded while he is speaking.
    /// </summary>
    public static int AddPottedPlantToMain(ZenGardenState state, ZenPottedPlant source, Mt19937 rng, bool daveSpeaking = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rng);
        state.Plants ??= new List<ZenPottedPlant>();
        PromotePendingLegacyPlants(state);
        if (state.Plants.Count >= MaxPottedPlants) return -1;
        if (!ZenPlantCatalog.TryCanonicalSeed(source.Seed, out var canonical)) return -1;
        if (!Enum.IsDefined(source.Age) || !Enum.IsDefined(source.Need) || !Enum.IsDefined(source.DrawVariation)) return -1;
        if (source.FeedingsPerGrow is < 1 or > 5 || source.TimesFed < 0) return -1;
        var mainCount = 0;
        foreach (var p in state.Plants) if (p != null && p.Garden == GardenKind.Main) mainCount++;
        if (mainCount >= MainCapacity) return -1;
        if (!ZenGardenGrid.TryFindOpenMainSpot(state, daveSpeaking, rng, out var spot)) return -1;
        var copy = source.Clone();
        copy.Seed = canonical;
        copy.Garden = GardenKind.Main;
        copy.X = spot.X;
        copy.Y = spot.Y;
        copy.LastWatered = 0;
        state.Plants.Add(copy);
        return state.Plants.Count - 1;
    }

    /// <summary>
    /// Remove at the saved index: every later index shifts left by one (mPottedPlant memmove).
    /// Pending legacy overflow is promoted only after the removal, so one sale frees one slot.
    /// </summary>
    public static bool RemovePlantAt(ZenGardenState state, int index, out ZenPottedPlant? removed)
    {
        ArgumentNullException.ThrowIfNull(state);
        removed = null;
        if (state.Plants == null || index < 0 || index >= state.Plants.Count) return false;
        removed = state.Plants[index];
        state.Plants.RemoveAt(index);
        PromotePendingLegacyPlants(state);
        return true;
    }

    public static bool TryMovePlanted(ZenGardenState state, int index, int gridX, int gridY)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Plants == null || index < 0 || index >= state.Plants.Count) return false;
        var plant = state.Plants[index];
        if (plant == null || plant.Garden == GardenKind.Wheelbarrow || !Enum.IsDefined(plant.Garden)) return false;
        if (!ZenGardenGrid.IsValidGrid(plant.Garden, gridX, gridY)) return false;
        var occupied = FindPottedPlantAt(state, plant.Garden, gridX, gridY);
        if (occupied >= 0 && occupied != index) return false;
        plant.X = gridX;
        plant.Y = gridY;
        return true;
    }

    public static bool TryPutInWheelbarrow(ZenGardenState state, int index)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Plants == null || index < 0 || index >= state.Plants.Count) return false;
        if (GetPottedPlantInWheelbarrow(state) >= 0) return false;
        var plant = state.Plants[index];
        if (plant == null || plant.Garden == GardenKind.Wheelbarrow) return false;
        plant.Garden = GardenKind.Wheelbarrow;
        plant.X = 0;
        plant.Y = 0;
        return true;
    }

    /// <summary>Place the first wheelbarrow plant into the current garden, returning its index or -1.</summary>
    public static int TryTakeFromWheelbarrow(ZenGardenState state, GardenKind garden, int gridX, int gridY)
    {
        ArgumentNullException.ThrowIfNull(state);
        var wheelIndex = GetPottedPlantInWheelbarrow(state);
        if (wheelIndex < 0) return -1;
        var plant = state.Plants![wheelIndex];
        if (!CanPlantInGarden(plant.Seed, garden)) return -1;
        if (!ZenGardenGrid.IsValidGrid(garden, gridX, gridY)) return -1;
        if (FindPottedPlantAt(state, garden, gridX, gridY) >= 0) return -1;
        plant.Garden = garden;
        plant.X = gridX;
        plant.Y = gridY;
        return wheelIndex;
    }

    private static DateTime UnixToLocal(long unixSeconds)
    {
        if (unixSeconds >= 253402300799L) return DateTime.MaxValue;
        if (unixSeconds <= -62135596800L) return DateTime.MinValue;
        return DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToLocalTime().DateTime;
    }
}
