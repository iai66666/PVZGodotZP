using System;
using System.Collections.Generic;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>Original GridItemState values used by ScaryPotter (ConstEnums.h). The game stores
/// QUESTION=0, LEAF=1, ZOMBIE=2; the same integer indexes the three Scary_Pot.png cels.</summary>
public enum ScaryPotState
{
    Question = 0,
    Leaf = 1,
    Zombie = 2,
}

/// <summary>One pot produced by Challenge::ScaryPotterPopulate. ContentTypeIndex is the seed
/// index (kind seed) or zombie type index (kind zombie); ContentId is its stable data id.</summary>
public readonly record struct ScaryPotPlacement(
    int Column, int Row, bool IsSeed, int ContentTypeIndex, string ContentId, ScaryPotState State,
    bool IsSun = false, int SunCount = 0);

/// <summary>
/// Pure rules for 4-5 Vasebreaker / Scary Potter (1.0.0.1051 source: Challenge.cpp
/// ScaryPotterDontPlaceInCol 3457, ScaryPotterPlacePot 3482, ScaryPotterChangePotType 3505,
/// ScaryPotterPopulate 3535; PvzpCommon.cpp PvzpPickFromWeightedGridArray 153).
/// No level id, grade or ordinal is consulted: everything comes from the data-resolved
/// ScaryPotterStagePlan and the caller's shared board Mt19937. RNG draw order is exactly
/// one Rand(sum of remaining cell weights) per pot in group order, then one Rand(remaining
/// seed pots) per disguise, in pot creation order.
/// </summary>
public static class VasebreakerRules
{
    public const int Columns = 9;
    /// <summary>MAX_GRID_SIZE_Y - 1: ScaryPotterPopulate never places a pot in y=5 (dirt).</summary>
    public const int PotRows = 5;
    public const int GridCellCount = Columns * PotRows;

    /// <summary>Challenge.cpp 3936 GridInRange(...,1,1): the 3x3 block around the Jack explosion.
    /// Includes the exploded cells own row/column.</summary>
    public static bool InJackExplosionRange(int column, int row, int centerColumn, int centerRow) =>
        Math.Abs(column - centerColumn) <= 1 && Math.Abs(row - centerRow) <= 1;

    /// <summary>PvzpPickFromWeightedGridArray: total = sum(weights), roll = Rand(total), then
    /// walk the array subtracting each weight and return the first index whose prefix exceeds
    /// the roll. A zero-weight cell is still in the array and simply cannot be selected.</summary>
    public static int PickWeightedIndex(IReadOnlyList<int> weights, Mt19937 rng)
    {
        var total = 0;
        for (var i = 0; i < weights.Count; i++)
        {
            if (weights[i] > 0) total += weights[i];
        }
        if (total <= 0)
            return -1;
        var roll = rng.NextBelow(total);
        for (var i = 0; i < weights.Count; i++)
        {
            var weight = Math.Max(0, weights[i]);
            if (roll < weight)
                return i;
            roll -= weight;
        }
        return -1;
    }

    /// <summary>
    /// Challenge::ScaryPotterPopulate for one stage. The grid array is built column-major
    /// (for x 0..8, for y 0..4) with weight 1; disabled columns become weight 0. Each pot group
    /// is placed in declaration order: one weighted pick per pot, then its cell weight becomes
    /// 0. After all groups, leafDisguises seed pots are converted to GRIDITEM_STATE_SCARY_POT_LEAF
    /// by a weighted pick over the live seed pots in creation order (weights 1 / 0).
    /// </summary>
    public static List<ScaryPotPlacement> Populate(ScaryPotterStagePlan stage, Mt19937 rng)
    {
        if (stage is null) throw new ArgumentNullException(nameof(stage));
        if (rng is null) throw new ArgumentNullException(nameof(rng));
        var weights = new int[GridCellCount];
        for (var i = 0; i < weights.Length; i++) weights[i] = 1;
        foreach (var disabled in stage.DisabledColumns)
        {
            if (disabled < 0 || disabled >= Columns) continue;
            for (var y = 0; y < PotRows; y++)
                weights[disabled * PotRows + y] = 0;
        }
        var placements = new List<ScaryPotPlacement>();
        foreach (var group in stage.Pots)
        {
            for (var n = 0; n < group.Count; n++)
            {
                var index = PickWeightedIndex(weights, rng);
                if (index < 0)
                    throw new InvalidOperationException("scaryPotter stage has more pots than enabled cells");
                weights[index] = 0;
                var column = index / PotRows;
                var row = index % PotRows;
                // Challenge::ScaryPotterPlacePot 3496-3500: a SUN pot rolls mSunCount = Rand(3)+1
                // immediately after its cell was picked, before the next pot's weighted pick.
                var sunCount = group.IsSun ? rng.NextBelow(3) + 1 : 0;
                placements.Add(new ScaryPotPlacement(column, row, group.IsSeed,
                    group.IsSeed ? group.SeedIndex : group.ZombieTypeIndex,
                    group.IsSeed ? group.SeedId : group.ZombieId, ScaryPotState.Question,
                    group.IsSun, sunCount));
            }
        }
        var disguise = Math.Min(Math.Max(0, stage.LeafDisguises), placements.Count);
        if (disguise > 0)
        {
            var seedWeights = new int[placements.Count];
            for (var i = 0; i < placements.Count; i++)
                seedWeights[i] = placements[i].IsSeed ? 1 : 0;
            for (var n = 0; n < disguise; n++)
            {
                var pick = PickWeightedIndex(seedWeights, rng);
                if (pick < 0) break;
                seedWeights[pick] = 0;
                placements[pick] = placements[pick] with { State = ScaryPotState.Leaf };
            }
        }
        return placements;
    }

    /// <summary>Coin::GetDisappearTime 1498-1518: scary-potter COIN_USABLE_SEED_PACKET lasts 1500.
    /// Coin::UpdateFall FROM_PLANT: velY=-1.7-RandRangeFloat(0,1.7), velX=-0.4+RandRangeFloat(0,0.8),
    /// groundY=posY+15+Rand(20), mScale starts 0.4 and grows +0.02/tick to 1 (Coin.cpp 330-335,
    /// 594-605). Kept here so the runtime and Core tests share the exact constants.</summary>
    public const int UsableSeedDisappearTicks = 1500;
    public const int UsableSeedDropCounterCap = 1200;
    public const int UsableSeedFadeTicks = 15;
    public const float UsableSeedStartScale = 0.4f;
    public static float UsableSeedGroundY(float posY, int rand20) => posY + 15f + rand20;

    /// <summary>R165: resolves one stage plan. Adventure 4-5 keeps its three literal stages;
    /// a Puzzle challenge uses its single stage; Vasebreaker ENDLESS reuses the base stage and
    /// turns one ordinary zombie into a Gargantuar per full ExtraGargantuarsEveryStages group
    /// (Challenge.cpp 3724-3742: extra=clamp(stage/10,0,8), NORMAL=8-extra, GARGANTUAR=1+extra).
    /// The base stage is never mutated.</summary>
    public static ScaryPotterStagePlan ResolveStage(ScaryPotterPlan plan, int stageIndex)
    {
        if (plan.Stages.Count == 0) throw new ArgumentException("scary potter plan has no stages", nameof(plan));
        if (plan.Endless is not { Enabled: true } endless)
            return plan.Stages[Math.Clamp(stageIndex, 0, plan.Stages.Count - 1)];
        var baseStage = plan.Stages[0];
        var extra = endless.ExtraGargantuarsEveryStages > 0
            ? Math.Clamp(stageIndex / endless.ExtraGargantuarsEveryStages, 0, Math.Max(0, endless.MaxExtraGargantuars)) : 0;
        if (extra == 0) return baseStage;
        var pots = new List<ScaryPotterPotGroupPlan>(baseStage.Pots.Count);
        foreach (var group in baseStage.Pots)
        {
            var count = group.Count;
            if (!group.IsSeed && !group.IsSun && string.Equals(group.ZombieId, endless.DiminishingZombieId, StringComparison.OrdinalIgnoreCase))
                count = Math.Max(0, count - extra);
            else if (!group.IsSeed && !group.IsSun && string.Equals(group.ZombieId, endless.GrowingZombieId, StringComparison.OrdinalIgnoreCase))
                count = count + extra;
            pots.Add(count == group.Count ? group : new ScaryPotterPotGroupPlan
            {
                IsSeed = group.IsSeed, SeedIndex = group.SeedIndex, SeedId = group.SeedId,
                ZombieTypeIndex = group.ZombieTypeIndex, ZombieId = group.ZombieId, IsSun = group.IsSun, Count = count,
            });
        }
        return new ScaryPotterStagePlan { DisabledColumns = baseStage.DisabledColumns, Pots = pots, LeafDisguises = baseStage.LeafDisguises };
    }

    /// <summary>R165: true when a zero-based ENDLESS stage is an award stage (Challenge::
    /// PuzzleIsAwardStage 3836: mSurvivalStage % 10 == 0 for GAMEMODE_SCARY_POTTER_ENDLESS).</summary>
    public static bool IsEndlessAwardStage(ScaryPotterPlan plan, int zeroBasedStage) =>
        plan.Endless is { Enabled: true } endless && endless.AwardEveryStages > 0 && zeroBasedStage % endless.AwardEveryStages == 0;

    /// <summary>R165 Challenge::PuzzlePhaseComplete 3843-3856: one Rand(100) chooses the
    /// ENDLESS item coin. &lt;15: present when available else money bag; &lt;30: chocolate when
    /// available else money bag; otherwise bag-diamond. Availability mirrors ZenGarden
    /// CanDropPottedPlantLoot/CanDropChocolate (AdventureFinished + garden not full; Stinky
    /// purchased + chocolate count below 10 above the purchase offset).</summary>
    public static CoinKind EndlessAwardKindFor(int roll, bool canPresent, bool canChocolate)
    {
        if (roll < 15) return canPresent ? CoinKind.AwardPresent : CoinKind.AwardMoneyBag;
        if (roll < 30) return canChocolate ? CoinKind.AwardChocolate : CoinKind.AwardMoneyBag;
        return CoinKind.AwardBagDiamond;
    }
}
