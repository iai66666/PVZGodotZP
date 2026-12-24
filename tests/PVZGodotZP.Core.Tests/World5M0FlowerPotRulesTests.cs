using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// W5 M0 pure FlowerPot rules oracle (not wired into any level route). Source:
/// PvZ-Portable Board.cpp 1015-1092 (plant rows / grid square types), 2139-2275
/// (GetFlowerPotAt / GetPlantsOnLawn / GetTopPlantAt slots), 2745-2928 (CanPlantAt);
/// CutScene.cpp 1036-1070 (AddFlowerPots 5/4/3 / 8 / 3 columns); Plant.cpp 5120-5123
/// (IsFlying == SEED_INSTANT_COFFEE). Scope docs/WORLD5_SCOPE.md §2.0, §3.3, §6 M0.
/// </summary>
public class World5M0FlowerPotRulesTests
{
    private static FlowerPotCellState EmptyRoof => new() { IsRoof = true };
    private static FlowerPotCellState PottedRoof => new() { IsRoof = true, HasUnderPlant = true, UnderIsFlowerPot = true };
    private static FlowerPotSeedTraits Ordinary => new();
    private static FlowerPotSeedTraits PotSeed => new() { IsFlowerPot = true };
    private static FlowerPotSeedTraits PumpkinSeed => new() { IsPumpkin = true };
    private static FlowerPotSeedTraits CoffeeSeed => new() { IsFlying = true };
    private static FlowerPotSeedTraits SpikeweedSeed => new() { IsSpikeweed = true };
    private static FlowerPotSeedTraits AquaticSeed => new() { IsAquaticOnly = true };

    [Fact]
    public void PreplacedColumns_AreFiveFourThree_ForAdventureRoofLevels41To50()
    {
        // CutScene::AddFlowerPots 1039-1049. mLevel 41 = 5-1, 42 = 5-2, 43..50 = 5-3..5-10.
        Assert.Equal(5, FlowerPotRules.PreplacedColumns(41));
        Assert.Equal(4, FlowerPotRules.PreplacedColumns(42));
        for (var level = 43; level <= 50; level++)
            Assert.Equal(3, FlowerPotRules.PreplacedColumns(level));
        Assert.Equal(0, FlowerPotRules.PreplacedColumns(40));
        Assert.Equal(0, FlowerPotRules.PreplacedColumns(51));
    }

    [Fact]
    public void PreplacedColumns_FollowSourceBranchOrder_ColumnChallengeAndRoofFallback()
    {
        // 1051-1058: the mLevel branches win before the Column challenge and StageHasRoof fallbacks.
        Assert.Equal(8, FlowerPotRules.PreplacedColumns(0, columnChallenge: true));
        Assert.Equal(3, FlowerPotRules.PreplacedColumns(0, stageHasRoof: true));
        Assert.Equal(0, FlowerPotRules.PreplacedColumns(0));
        Assert.Equal(5, FlowerPotRules.PreplacedColumns(41, columnChallenge: true, stageHasRoof: true));
        Assert.Equal(4, FlowerPotRules.PreplacedColumns(42, columnChallenge: true, stageHasRoof: true));
        Assert.Equal(3, FlowerPotRules.PreplacedColumns(43, columnChallenge: true, stageHasRoof: true));
        Assert.Equal(3, FlowerPotRules.PreplacedColumns(50, columnChallenge: true, stageHasRoof: true));
    }

    [Fact]
    public void PreplacedRoofCells_Are25_20_15_FullFiveRows_OnlyForTheirColumns()
    {
        foreach (var (level, columns) in new[] { (41, 5), (42, 4), (43, 3), (49, 3), (50, 3) })
        {
            var cells = FlowerPotRules.PreplacedRoofCells(level);
            Assert.Equal(columns * 5, cells.Length);
            Assert.Equal(cells.Length, cells.Distinct().Count());
            Assert.All(cells, c =>
            {
                Assert.InRange(c.X, 0, columns - 1);
                Assert.InRange(c.Y, 0, 4);
            });
            var expected = (from x in Enumerable.Range(0, columns)
                            from y in Enumerable.Range(0, 5)
                            select (x, y)).ToArray();
            Assert.Equal(expected, cells);
        }
        // Column challenge and non-mLevel roof fallback (source 1051-1058), and no non-roof prep.
        Assert.Equal(8 * 5, FlowerPotRules.PreplacedRoofCells(0, columnChallenge: true).Length);
        Assert.Equal(3 * 5, FlowerPotRules.PreplacedRoofCells(0).Length);
        Assert.Empty(FlowerPotRules.PreplacedRoofCells(0, stageHasRoof: false));
    }

    [Fact]
    public void LayerOf_MatchesGetPlantsOnLawnOrder_FlyingUnderPumpkinNormal()
    {
        // Board.cpp 2213-2232: flying first, then FlowerPot or LilyPad under, then pumpkin.
        Assert.Equal(FlowerPotLayer.Flying, FlowerPotRules.LayerOf(true, true, true, true));
        Assert.Equal(FlowerPotLayer.Under, FlowerPotRules.LayerOf(false, true, false, true));
        Assert.Equal(FlowerPotLayer.Under, FlowerPotRules.LayerOf(false, false, true, true));
        Assert.Equal(FlowerPotLayer.Under, FlowerPotRules.LayerOf(false, true, false, false));
        Assert.Equal(FlowerPotLayer.Under, FlowerPotRules.LayerOf(false, false, true, false));
        Assert.Equal(FlowerPotLayer.Pumpkin, FlowerPotRules.LayerOf(false, false, false, true));
        Assert.Equal(FlowerPotLayer.Normal, FlowerPotRules.LayerOf(false, false, false, false));
    }

    [Fact]
    public void FlowerPotSeed_RequiresEmptyNonPoolCell_NoSecondPotOnTop()
    {
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(EmptyRoof, PotSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(EmptyRoof with { HasNormalPlant = true }, PotSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(PottedRoof, PotSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(EmptyRoof with
            { HasUnderPlant = true, UnderIsLilyPad = true }, PotSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(EmptyRoof with { HasPumpkinPlant = true }, PotSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(EmptyRoof with { IsDirt = true }, PotSeed));
        // Pool: the 2823 no-lily gate returns NOT_ON_WATER before the FlowerPot branch;
        // with a LilyPad under it the 2830 FlowerPot branch returns NOT_HERE.
        Assert.Equal(PlantingReason.NotOnWater, FlowerPotRules.CanPlant(new FlowerPotCellState { IsPool = true }, PotSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(new FlowerPotCellState
            { IsPool = true, HasUnderPlant = true, UnderIsLilyPad = true }, PotSeed));
    }

    [Fact]
    public void OrdinaryRoofPlant_NeedsLiveFlowerPot_AndOnlyOneNormalSlot()
    {
        // Board.cpp 2834-2837: StageHasRoof && !aHasFlowerPot -> PLANTING_NEEDS_POT.
        Assert.Equal(PlantingReason.NeedsPot, FlowerPotRules.CanPlant(EmptyRoof, Ordinary));
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(PottedRoof, Ordinary));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(PottedRoof with { HasNormalPlant = true }, Ordinary));
        // 2776-2786: a grabbed under plant is not a live pot; 2834 then returns NEEDS_POT.
        Assert.Equal(PlantingReason.NeedsPot, FlowerPotRules.CanPlant(
            PottedRoof with { UnderGrabbedByBungee = true }, Ordinary));
        // A LilyPad alone is an under slot but not a roof FlowerPot -> still needs a pot.
        Assert.Equal(PlantingReason.NeedsPot, FlowerPotRules.CanPlant(
            EmptyRoof with { HasUnderPlant = true, UnderIsLilyPad = true }, Ordinary));
        // The flying slot does not block ordinary plants (GetPlantsOnLawn keeps four slots;
        // CanPlantAt's normal-plant branch only tests mNormalPlant).
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(PottedRoof with { HasFlyingPlant = true }, Ordinary));
    }

    [Fact]
    public void FlyingCoffee_IsExemptFromRoofPot_ButNeedsValidAsleepNormalTarget()
    {
        // 2755-2769: Coffee Bean returns before the 2834 roof pot gate. Bare roof with no
        // asleep normal target is NEEDS_SLEEPING, not NEEDS_POT.
        Assert.Equal(PlantingReason.NeedsSleeping, FlowerPotRules.CanPlant(EmptyRoof, CoffeeSeed));
        Assert.Equal(PlantingReason.NeedsSleeping, FlowerPotRules.CanPlant(
            EmptyRoof with { HasNormalPlant = true }, CoffeeSeed));
        Assert.Equal(PlantingReason.NeedsSleeping, FlowerPotRules.CanPlant(
            EmptyRoof with { HasNormalPlant = true, NormalIsAsleep = true, NormalIsWaking = true }, CoffeeSeed));
        Assert.Equal(PlantingReason.NeedsSleeping, FlowerPotRules.CanPlant(
            EmptyRoof with { HasNormalPlant = true, NormalIsAsleep = true, NormalGrabbedByBungee = true }, CoffeeSeed));

        // Sleeping normal target on a potless roof: OK, no flower pot needed (IsFlying).
        var asleepNoPot = EmptyRoof with { HasNormalPlant = true, NormalIsAsleep = true };
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(asleepNoPot, CoffeeSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(asleepNoPot with { HasFlyingPlant = true }, CoffeeSeed));
        // The same early branch returns before the pool gate: a sleeping pool target is okay.
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(
            new FlowerPotCellState { IsPool = true, HasNormalPlant = true, NormalIsAsleep = true }, CoffeeSeed));
        // Branch order check: a second flying seed is NOT_HERE even when no asleep target exists.
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(EmptyRoof with { HasFlyingPlant = true }, CoffeeSeed));
    }

    [Fact]
    public void PumpkinRoof_NeedsPot_OneShellPerCell_OrdinaryInsideEmptyShellAllowed()
    {
        Assert.Equal(PlantingReason.NeedsPot, FlowerPotRules.CanPlant(EmptyRoof, PumpkinSeed));
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(PottedRoof, PumpkinSeed));
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(PottedRoof with { HasNormalPlant = true }, PumpkinSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(PottedRoof with { HasPumpkinPlant = true }, PumpkinSeed));
        // Source 2839-2856 accepts an empty shell, then 2889-2911 checks only mNormalPlant:
        // an ordinary plant can still be placed inside an empty pumpkin shell on a pot.
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(PottedRoof with { HasPumpkinPlant = true }, Ordinary));
        // A potless shell cannot accept an ordinary plant: the roof pot gate is checked first.
        Assert.Equal(PlantingReason.NeedsPot, FlowerPotRules.CanPlant(
            new FlowerPotCellState { IsRoof = true, HasPumpkinPlant = true }, Ordinary));
    }

    [Fact]
    public void Spikeweed_AndAquaticOnly_BranchesRunBeforeRoofPotGate()
    {
        // 2814-2820 before 2834: roof Spikeweed reports NEEDS_GROUND, not NEEDS_POT.
        Assert.Equal(PlantingReason.NeedsGround, FlowerPotRules.CanPlant(EmptyRoof, SpikeweedSeed));
        Assert.Equal(PlantingReason.NeedsGround, FlowerPotRules.CanPlant(PottedRoof, SpikeweedSeed));
        Assert.Equal(PlantingReason.NeedsGround, FlowerPotRules.CanPlant(
            new FlowerPotCellState { IsPool = true, HasUnderPlant = true, UnderIsLilyPad = true }, SpikeweedSeed));
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(new FlowerPotCellState(), SpikeweedSeed));

        // 2801-2809 before 2834: LilyPad/TangleKelp/SeaShroom on roof -> ONLY_IN_POOL.
        Assert.Equal(PlantingReason.OnlyInPool, FlowerPotRules.CanPlant(EmptyRoof, AquaticSeed));
        Assert.Equal(PlantingReason.OnlyInPool, FlowerPotRules.CanPlant(PottedRoof, AquaticSeed));
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(new FlowerPotCellState { IsPool = true }, AquaticSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(
            new FlowerPotCellState { IsPool = true, HasNormalPlant = true }, AquaticSeed));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(
            new FlowerPotCellState { IsPool = true, HasUnderPlant = true, UnderIsLilyPad = true }, AquaticSeed));
    }

    [Fact]
    public void FlatLandAndPool_OrdinaryRulesRemainUnchanged_ForOldFortyLevels()
    {
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(new FlowerPotCellState(), Ordinary));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(new FlowerPotCellState { HasNormalPlant = true }, Ordinary));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(new FlowerPotCellState { IsDirt = true }, Ordinary));
        // Pool square: no LilyPad -> NOT_ON_WATER; live LilyPad -> OK; occupied normal -> NOT_HERE.
        Assert.Equal(PlantingReason.NotOnWater, FlowerPotRules.CanPlant(new FlowerPotCellState { IsPool = true }, Ordinary));
        var lilyPool = new FlowerPotCellState { IsPool = true, HasUnderPlant = true, UnderIsLilyPad = true };
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(lilyPool, Ordinary));
        Assert.Equal(PlantingReason.NotHere, FlowerPotRules.CanPlant(lilyPool with { HasNormalPlant = true }, Ordinary));
        // A grabbed LilyPad is not live (2776-2786), so the pool gate again rejects ordinary seeds.
        Assert.Equal(PlantingReason.NotOnWater, FlowerPotRules.CanPlant(lilyPool with { UnderGrabbedByBungee = true }, Ordinary));
        // The roof pot gate must never leak to flat boards; empty land accepts a pot seed too.
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(new FlowerPotCellState(), PotSeed));
    }
}
