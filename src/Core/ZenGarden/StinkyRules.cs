using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Core.ZenGarden;

public enum StinkyActivity
{
    None = 0,
    Sleeping,
    FallingAsleep,
    WakingUp,
    WalkingLeft,
    WalkingRight,
    TurningLeft,
    TurningRight,
}

public readonly record struct StinkyCoinCandidate(float PosX, float PosY, float GroundY,
    bool IsBeingCollected, CoinKind Kind, int DisappearCounter);

public readonly record struct StinkySpot(int PixelX, int PixelY, bool HasPlant)
{
    public int TargetX => PixelX + 15;
    public int TargetY => PixelY + 80;
}

/// <summary>Runtime-only Stinky motion state. None of these fields belong in the profile save.</summary>
public sealed class StinkyRuntimeState
{
    public float PosX { get; set; }
    public float PosY { get; set; }
    public float GoalX { get; set; }
    public float GoalY { get; set; }
    public int GoalCounter { get; set; } // mGridItemCounter
    public StinkyActivity State { get; set; } = StinkyActivity.None;
    public int MotionTrailCount { get; set; }
    public float AnimTime { get; set; }
}

public sealed class StinkyPickGoalOutcome
{
    public bool ReassignedGoal { get; init; }
    public bool IsCoinTarget { get; init; }
    public int CoinIndex { get; init; } = -1;
    public bool StartedTurn { get; init; }
    public bool IsSpotTarget { get; init; }
}

/// <summary>
/// Stinky rules. Time comparisons intentionally use the source's unix-second int32
/// arithmetic (well-defined before 2038); only the persisted chocolate timestamp is long.
/// The movement/reanimation loop stays in the scene; goal choice, awake gates, reset and
/// collection predicates are pure and table-testable here.
/// </summary>
public static class StinkyRules
{
    public const int SleepPositionY = 461;
    public const int SleepGoalY = 471;
    public const int AwakeAfterPurchaseSeconds = 180;
    public const int HighOnChocolateSeconds = 3600;
    public const float CollectRadius = 20f;
    public const int MotionTrailFrames = 30;

    public static bool HasPurchasedStinky(IReadOnlyDictionary<string, int>? purchases) =>
        ZenStoreIds.GetRaw(purchases, ZenStoreIds.StinkyTheSnail) != 0;

    public static bool ShouldAddStinky(IReadOnlyDictionary<string, int>? purchases, GardenKind currentGarden) =>
        currentGarden == GardenKind.Main && HasPurchasedStinky(purchases);

    public static bool IsStinkySleeping(StinkyRuntimeState? stinky) => stinky?.State == StinkyActivity.Sleeping;

    public static int Now32(IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return clock.UnixNow > int.MaxValue ? int.MaxValue : clock.UnixNow < int.MinValue ? int.MinValue : (int)clock.UnixNow;
    }

    public static bool IsStinkyHighOnChocolate(ZenGardenState state, IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(state);
        var diff = unchecked(Now32(clock) - unchecked((int)state.LastStinkyChocolateTime));
        return diff < HighOnChocolateSeconds;
    }

    /// <summary>ShouldStinkyBeAwake: high_on_chocolate OR now32 - purchases[STINKY] &lt; 180.</summary>
    public static bool ShouldBeAwake(ZenGardenState state, IReadOnlyDictionary<string, int>? purchases, IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (IsStinkyHighOnChocolate(state, clock)) return true;
        var boughtAt = ZenStoreIds.GetRaw(purchases, ZenStoreIds.StinkyTheSnail);
        var diff = unchecked(Now32(clock) - boughtAt);
        return diff < AwakeAfterPurchaseSeconds;
    }

    public static void ResetStinkyTimers(ZenGardenState state, IDictionary<string, int> purchases, int resetPurchaseValue)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(purchases);
        ZenStoreIds.SetRaw(purchases, ZenStoreIds.StinkyTheSnail, resetPurchaseValue);
        state.LastStinkyChocolateTime = 0;
    }

    /// <summary>
    /// StinkyUpdate's future timestamp protection. If either timestamp is ahead of now,
    /// set purchases[STINKY]=2 and lastStinkyChocolateTime=0 (never clamp the original value).
    /// </summary>
    public static bool NormalizeStinkyTimestamps(ZenGardenState state, IDictionary<string, int> purchases, IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(purchases);
        var now = Now32(clock);
        var bought = 0;
        foreach (var pair in purchases)
            if (string.Equals(pair.Key, ZenStoreIds.StinkyTheSnail, StringComparison.OrdinalIgnoreCase)) { bought = pair.Value; break; }
        if (state.LastStinkyChocolateTime > now || bought > now)
        {
            ResetStinkyTimers(state, purchases, 2);
            return true;
        }
        return false;
    }

    public static void WakeStinky(ZenGardenState state, IDictionary<string, int> purchases, IZenClock clock)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(purchases);
        ZenStoreIds.SetRaw(purchases, ZenStoreIds.StinkyTheSnail, Now32(clock));
        state.HasWokenStinky = true;
    }

    /// <summary>Exact strict radius gate: !isBeingCollected and Distance2D(coin.X, coin.Y+30, stinky.X, stinky.Y) &lt; 20.</summary>
    public static bool ShouldCollectCoin(StinkyCoinCandidate coin, float stinkyX, float stinkyY)
    {
        if (coin.IsBeingCollected) return false;
        return Distance2D(coin.PosX, coin.PosY + 30f, stinkyX, stinkyY) < CollectRadius;
    }

    public static float Distance2D(float ax, float ay, float bx, float by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// StinkyPickGoal (Z:1313-1409), including weighted coin preferences and the nearest
    /// spot fallback. Mutates only GoalX/Y, GoalCounter (100) and turn state/trail reset.
    /// </summary>
    public static StinkyPickGoalOutcome PickGoal(StinkyRuntimeState stinky, IReadOnlyList<StinkyCoinCandidate>? coins,
        IReadOnlyList<StinkySpot>? spots, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(stinky);
        ArgumentNullException.ThrowIfNull(rng);
        var curDistToGoal = Distance2D(stinky.GoalX, stinky.GoalY, stinky.PosX, stinky.PosY);
        var bestCoin = -1;
        var bestWeight = 0f;
        if (coins != null)
        {
            for (var i = 0; i < coins.Count; i++)
            {
                var coin = coins[i];
                if (coin.IsBeingCollected || coin.PosY != coin.GroundY) continue;
                var weight = Distance2D(coin.PosX, coin.PosY + 30f, stinky.PosX, stinky.PosY);
                if (coin.Kind == CoinKind.Gold) weight -= 40f;
                else if (coin.Kind == CoinKind.Diamond) weight -= 80f;
                var distFromLastGoal = Distance2D(coin.PosX, coin.PosY + 30f, stinky.GoalX, stinky.GoalY);
                if (distFromLastGoal < 5f)
                {
                    weight -= 20f;
                    weight += ZenGardenRules.AnimateCurveInt(3000, 6000, coin.DisappearCounter, 0, -40);
                }
                if (bestCoin < 0 || weight < bestWeight)
                {
                    bestCoin = i;
                    bestWeight = weight;
                }
            }
        }

        var selectedCoin = bestCoin >= 0;
        var selectedSpot = false;
        if (selectedCoin)
        {
            var coin = coins![bestCoin];
            stinky.GoalX = coin.PosX;
            stinky.GoalY = coin.PosY + 30f;
        }
        else
        {
            if (curDistToGoal > 10f) return new StinkyPickGoalOutcome();
            if (spots == null || spots.Count == 0) return new StinkyPickGoalOutcome();
            var weights = new int[spots.Count];
            var totalWeight = 0L;
            for (var i = 0; i < spots.Count; i++)
            {
                var spotY = spots[i].TargetY;
                var weight = spots[i].HasPlant
                    ? (int)(2000f - MathF.Abs(spotY - stinky.PosY))
                    : 1;
                weights[i] = weight;
                totalWeight += weight;
            }
            if (totalWeight <= 0 || totalWeight > int.MaxValue) return new StinkyPickGoalOutcome();
            var roll = rng.NextBelow((int)totalWeight);
            var target = spots.Count - 1;
            for (var i = 0; i < spots.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0) { target = i; break; }
            }
            stinky.GoalX = spots[target].TargetX;
            stinky.GoalY = spots[target].TargetY;
            selectedSpot = true;
        }

        stinky.GoalCounter = 100;
        var startedTurn = false;
        if (stinky.GoalX < stinky.PosX && stinky.State == StinkyActivity.WalkingRight)
        {
            stinky.State = StinkyActivity.TurningLeft;
            stinky.MotionTrailCount = 0;
            startedTurn = true;
        }
        else if (stinky.GoalX > stinky.PosX && stinky.State == StinkyActivity.WalkingLeft)
        {
            stinky.State = StinkyActivity.TurningRight;
            stinky.MotionTrailCount = 0;
            startedTurn = true;
        }
        return new StinkyPickGoalOutcome
        {
            ReassignedGoal = true,
            IsCoinTarget = selectedCoin,
            IsSpotTarget = selectedSpot,
            CoinIndex = bestCoin,
            StartedTurn = startedTurn,
        };
    }
}
