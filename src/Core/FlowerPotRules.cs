namespace PVZGodotZP.Core;

/// <summary>Original PlantingReason (ConstEnums.h 749-765), in source numeric order.</summary>
public enum PlantingReason
{
    Ok = 0,
    NotHere = 1,
    OnlyOnGraves = 2,
    OnlyInPool = 3,
    OnlyOnGround = 4,
    NeedsPot = 5,
    NotOnArt = 6,
    NotPassedLine = 7,
    NeedsUpgrade = 8,
    NotOnGrave = 9,
    NotOnCrater = 10,
    NotOnWater = 11,
    NeedsGround = 12,
    NeedsSleeping = 13,
}

/// <summary>Board::GetPlantsOnLawn slot kind for the W5 FlowerPot rules (Board.cpp 2213-2232).</summary>
public enum FlowerPotLayer
{
    Normal = 0,
    Pumpkin = 1,
    Under = 2,
    Flying = 3,
}

/// <summary>
/// Pure cell state for the W5 M0 FlowerPot slot / planting checks. Only the pieces
/// relevant to the roof + flower-pot rules are modelled: the caller handles graves,
/// craters, Scary Pot / ice occupancy and challenge-specific CanPlantAt results first
/// (Board.cpp 2723-2794). `Field` names mirror the four GetPlantsOnLawn slots.
/// </summary>
public readonly record struct FlowerPotCellState
{
    public bool IsRoof { get; init; }
    public bool IsPool { get; init; }
    public bool IsDirt { get; init; }
    public bool HasNormalPlant { get; init; }
    public bool HasPumpkinPlant { get; init; }
    public bool HasUnderPlant { get; init; }
    public bool HasFlyingPlant { get; init; }
    public bool UnderIsFlowerPot { get; init; }
    public bool UnderIsLilyPad { get; init; }
    /// <summary>mOnBungeeState == GETTING_GRABBED_BY_BUNGEE on the under plant.</summary>
    public bool UnderGrabbedByBungee { get; init; }
    public bool NormalIsAsleep { get; init; }
    /// <summary>Normal plant mWakeUpCounter &gt; 0.</summary>
    public bool NormalIsWaking { get; init; }
    public bool NormalGrabbedByBungee { get; init; }
    /// <summary>R146 P0: the existing normal plant's legacy id matches seed.upgradeFrom.</summary>
    public bool NormalIsUpgradeBase { get; init; }

    /// <summary>Board.cpp 2776-2786: a bungee-grabbed under plant is not a live pot/lily.</summary>
    public bool HasLiveFlowerPot => HasUnderPlant && UnderIsFlowerPot && !UnderGrabbedByBungee;
    public bool HasLiveLilyPad => HasUnderPlant && UnderIsLilyPad && !UnderGrabbedByBungee;
}

/// <summary>
/// Seed traits needed by the M0 FlowerPot rules. `IsFlying` is Plant::IsFlying
/// (Plant.cpp 5120-5123: SEED_INSTANT_COFFEE only) — a flying seed bypasses the roof
/// pot requirement and occupies the flying slot, and needs an asleep normal plant
/// (Board.cpp 2755-2769). Upgrade seeds, Cattail, Cob Cannon, Wall-nut first aid and
/// other seeds outside the W5 M0 pot slice are intentionally not modelled.
/// </summary>
public readonly record struct FlowerPotSeedTraits
{
    public bool IsFlowerPot { get; init; }
    public bool IsFlying { get; init; }
    /// <summary>LilyPad / TangleKelp / SeaShroom: pool only and an empty cell (Board.cpp 2801-2809).</summary>
    public bool IsAquaticOnly { get; init; }
    /// <summary>Spikeweed / Spikerock: needs solid ground and no under plant (2814-2820).</summary>
    public bool IsSpikeweed { get; init; }
    public bool IsPumpkin { get; init; }
    /// <summary>R146 P0: this seed replaces an existing normal plant (placement.upgradeFrom).</summary>
    public bool IsUpgrade { get; init; }
}

/// <summary>
/// W5 M0 pure FlowerPot slot rules transcribed from PvZ-Portable Board.cpp:
///  - AddFlowerPots 1036-1070: preplaced pot columns (mLevel 41=5, 42=4, 43..50=3,
///    Column challenge 8, any other roof 3), each over rows 0..MAX-1 that accept a pot;
///  - GetPlantsOnLawn 2167-2234: flying first, then FlowerPot/LilyPad under, then
///    pumpkin, then normal (SlotOf);
///  - CanPlantAt 2745-2928: roof needs pot, FlowerPot on an empty cell, IsFlying exempt
///    (Coffee Bean asleep-target checks), Spikeweed needs ground, pumpkin stacking.
/// It is intentionally not wired into LevelRuntime/LevelInterpreter/routing in M0; the
/// existing 40 levels' planting paths are untouched. No actor id, seed index or level id
/// string is read: the few numeric source branches are the original mLevel arithmetic
/// inside CutScene::AddFlowerPots, and traits/cell state come from caller data.
/// </summary>
public static class FlowerPotRules
{
    /// <summary>CutScene::AddFlowerPots 1036-1058 branch values (mLevel is the source mLevel).</summary>
    public const int FirstRoofLevel = 41;
    public const int SecondRoofLevel = 42;
    public const int LastAdventureRoofLevel = 50;
    public const int FirstRoofPotColumns = 5;
    public const int SecondRoofPotColumns = 4;
    public const int LaterRoofPotColumns = 3;
    public const int ColumnChallengePotColumns = 8;

    /// <summary>
    /// CutScene::AddFlowerPots 1038-1058 exact evaluation order. `level` is mBoard->mLevel
    /// (41..50 for adventure 5-1..5-10); the first matching branch wins, so e.g. mLevel 41
    /// in Column challenge still uses 5. 5-10 (mLevel 50) gets 3 columns in source, but
    /// 5-10 remains unrouted/pending in this milestone and no level data is read here.
    /// </summary>
    public static int PreplacedColumns(int level, bool columnChallenge = false, bool stageHasRoof = false)
    {
        if (level == FirstRoofLevel) return FirstRoofPotColumns;
        if (level == SecondRoofLevel) return SecondRoofPotColumns;
        if (level >= FirstRoofLevel + 2 && level <= LastAdventureRoofLevel) return LaterRoofPotColumns;
        if (columnChallenge) return ColumnChallengePotColumns;
        if (stageHasRoof) return LaterRoofPotColumns;
        return 0;
    }

    /// <summary>
    /// Cells the original AddFlowerPots loop would plant: x in [0,columns), y over the
    /// roof board, keeping only rows where CanPlantAt(SEED_FLOWERPOT) is OK. On the roof
    /// rows 0..4 are NORMAL and row 5 is DIRT, so this yields columns*5 cells (25/20/15).
    /// </summary>
    public static (int X, int Y)[] PreplacedRoofCells(int level, bool columnChallenge = false, bool stageHasRoof = true)
    {
        var columns = PreplacedColumns(level, columnChallenge, stageHasRoof);
        var cells = new List<(int X, int Y)>(columns * BoardGeometry.RowsFor(TerrainKind.Roof));
        for (var x = 0; x < columns; x++)
        {
            for (var y = 0; y < BoardGeometry.RowsFor(TerrainKind.Roof); y++)
            {
                if (BoardGeometry.PlantRowFor(TerrainKind.Roof, y) == PlantRowType.Normal)
                {
                    cells.Add((x, y));
                }
            }
        }
        return cells.ToArray();
    }

    /// <summary>
    /// Board::GetPlantsOnLawn classification order (Board.cpp 2213-2232): flying, then
    /// FlowerPot or LilyPad as the under plant, then pumpkin, otherwise normal. Callers
    /// filter dead / NotOnGround plants before classifying, exactly like the source loop.
    /// </summary>
    public static FlowerPotLayer LayerOf(bool isFlying, bool isFlowerPot, bool isLilyPad, bool isPumpkin)
    {
        if (isFlying) return FlowerPotLayer.Flying;
        if (isFlowerPot || isLilyPad) return FlowerPotLayer.Under;
        if (isPumpkin) return FlowerPotLayer.Pumpkin;
        return FlowerPotLayer.Normal;
    }

    /// <summary>
    /// The W5 M0 subset of Board::CanPlantAt 2745-2928, in source order, for a cell with
    /// no grave/crater/Scary Pot/ice and no upgrades or wall-nut first-aid. `IsFlying`
    /// covers the INSTANT_COFFEE branch (2755-2769), so it returns before the roof pot
    /// gate and only needs an asleep, not-waking, not-grabbed normal target. The generic
    /// IsFlying branch at 2810 is unreachable for that seed in source.
    /// </summary>
    public static PlantingReason CanPlant(FlowerPotCellState cell, FlowerPotSeedTraits seed)
    {
        // 2755-2769: SEED_INSTANT_COFFEE (Plant::IsFlying). A flying slot already occupied
        // rejects; otherwise a normal asleep target is required. This early return is why
        // Coffee Bean needs no flower pot on the roof (IsFlying exemption at 2810-2813).
        if (seed.IsFlying)
        {
            if (cell.HasFlyingPlant) return PlantingReason.NotHere;
            if (!cell.HasNormalPlant || !cell.NormalIsAsleep || cell.NormalIsWaking || cell.NormalGrabbedByBungee)
                return PlantingReason.NeedsSleeping;
            return PlantingReason.Ok;
        }

        // 2795-2799: GRIDSQUARE_DIRT or NONE is not plantable. (2775-2786 already computed
        // aHasLilypad/aHasFlowerPot, treating a bungee-grabbed under plant as absent.)
        if (cell.IsDirt) return PlantingReason.NotHere;

        // 2801-2809: LilyPad/TangleKelp/SeaShroom are pool-only and need no normal/under.
        if (seed.IsAquaticOnly)
        {
            if (!cell.IsPool) return PlantingReason.OnlyInPool;
            return cell.HasNormalPlant || cell.HasUnderPlant ? PlantingReason.NotHere : PlantingReason.Ok;
        }

        // 2814-2820: Spikeweed/Spikerock need solid ground: pool, roof, or any under plant
        // (FlowerPot/LilyPad) returns the ground hint even when a pot is absent on the roof.
        if (seed.IsSpikeweed && (cell.IsPool || cell.IsRoof || cell.HasUnderPlant))
            return PlantingReason.NeedsGround;

        // 2823-2829: non-aquatic seeds need a live LilyPad on pool squares. The one source
        // exception is a pumpkin on a Cattail normal plant; Cattail is outside this M0 slice.
        if (cell.IsPool && !cell.HasLiveLilyPad) return PlantingReason.NotOnWater;

        // 2830-2833: a FlowerPot seed needs an empty cell (no normal, under or pumpkin).
        // It returns before the roof pot gate, so a pot can be planted on bare roof.
        if (seed.IsFlowerPot)
            return cell.HasNormalPlant || cell.HasUnderPlant || cell.HasPumpkinPlant
                ? PlantingReason.NotHere : PlantingReason.Ok;

        // 2834-2837: ordinary roof planting needs a live (not grabbed) FlowerPot under it.
        if (cell.IsRoof && !cell.HasLiveFlowerPot) return PlantingReason.NeedsPot;

        // 2839-2856: one pumpkin per cell. Cob Cannon's block and first-aid refill are not
        // part of the M0 pot slice; a pumpkin shell can sit on a pot, and an ordinary plant
        // may later be placed inside an empty shell (outside source 2889-2911 rejects only
        // an existing normal plant, so an empty shell/pot-only cell accepts it).
        if (seed.IsPumpkin) return cell.HasPumpkinPlant ? PlantingReason.NotHere : PlantingReason.Ok;

        // 2889-2911: normal plant occupied -> only a matching upgrade is accepted; an
        // upgrade on an empty cell needs its base (R146 P0; legacy callers IsUpgrade=false keep NotHere).
        if (cell.HasNormalPlant)
            return seed.IsUpgrade ? (cell.NormalIsUpgradeBase ? PlantingReason.Ok : PlantingReason.NeedsUpgrade)
                                  : PlantingReason.NotHere;
        if (seed.IsUpgrade) return PlantingReason.NeedsUpgrade;
        return PlantingReason.Ok;
    }

    /// <summary>R75 REVIEW13-VIS-01: shared pure part of PlantDrawHeightOffset(board, seed, gridX,
    /// gridY) (Plant.cpp 3576-3580 / CursorObject.cpp 323): a live pot under a non-FLOWERPOT
    /// seed adds PlantFlowerPotHeightOffset(seed,1); the pot itself never adds its own offset.
    /// Used by the live planting-cell ghost; the held cursor keeps the board=null static value.</summary>
    public static float PlantDrawHeightOffsetWithPot(float staticOffset, bool hasLiveFlowerPot,
        bool seedIsFlowerPot, float flowerPotHeightOffset)
        => hasLiveFlowerPot && !seedIsFlowerPot ? staticOffset + flowerPotHeightOffset : staticOffset;
}
