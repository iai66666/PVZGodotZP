namespace PVZGodotZP.Core;

public enum TerrainKind
{
    Day,
    Night,
    Pool,
    Fog,
    Roof,
}

/// <summary>Original PlantRowType (ConstEnums.h 766-772).</summary>
public enum PlantRowType
{
    Dirt = 0,
    Normal = 1,
    Pool = 2,
    HighGround = 3,
}

/// <summary>
/// Lawn geometry of the original 800x600 board (1.0.0.1051).
/// Columns are 80 px wide starting at x=40; rows are 100 px (day/night) or 85 px
/// (pool/fog) starting at y=80. The roof adds a 20 px per-column slope for columns 0..4
/// and a -10 px baseline (Board.cpp 8959-9002). It does NOT add the 30 px
/// GRIDSQUARE_HIGH_GROUND lift: BACKGROUND_5_ROOF's mPlantRow[0..4] are all NORMAL (Board.cpp
/// 1063-1071) and the only HIGH_GROUND assignment (1089-1092) requires a
/// PLANTROW_HIGH_GROUND row, which no source board sets.
/// Sources: Board::GridToPixelX/Y, PixelToGridX/Y, GetPosYBasedOnRow in
/// PvZ-Portable src/Lawn/Board.cpp 8862-9002, cross-checked against background art.
/// </summary>
public static class BoardGeometry
{
    public const int Columns = 9;
    public const int MaxRows = 6;
    public const int LawnXMin = 40;
    public const int LawnYMin = 80;
    public const int ColumnWidth = 80;
    public const int RowHeightNormal = 100;
    public const int RowHeightPool = 85;
    public const int RoofSlopeStep = 20;
    public const int HighGroundHeight = 30;

    public static int RowsFor(TerrainKind terrain) => terrain is TerrainKind.Pool or TerrainKind.Fog ? 6 : 5;

    public static bool HasPool(TerrainKind terrain) => terrain is TerrainKind.Pool or TerrainKind.Fog;

    /// <summary>
    /// r141: original Board::StageHasPool() (Board.cpp 8734-8737) is BACKGROUND_3_POOL OR
    /// BACKGROUND_4_FOG, and PickBackground gives rows 2/3 PLANTROW_POOL for both
    /// (Board.cpp 1054-1062: BACKGROUND_3_POOL || ZOMBIQUARIUM || BACKGROUND_4_FOG).
    /// IsWaterRow is therefore the shared StageHasPool predicate (HasPool), not Pool-only:
    /// fog rows 2/3 are water exactly like pool rows 2/3 (LilyPad/SeaShroom/water planting,
    /// pool water render, waves, mowers). 4-5 is Scary Potter on BACKGROUND_2_NIGHT, so its
    /// migrated data is Night terrain and has no water rows (left to that migration).
    /// </summary>
    public static bool IsWaterRow(TerrainKind terrain, int gridY) =>
        HasPool(terrain) && gridY is 2 or 3;

    /// <summary>
    /// Original Board::StageIsNight() for the terrains that carry night intrinsically
    /// (Night and Fog). BACKGROUND_6_BOSS reuses Roof with a night palette, so runtime
    /// and visual callers must use the resolved LevelPlan.IsStageNight instead of this
    /// terrain-only fallback (which cannot distinguish day Roof from boss Roof).
    /// </summary>
    public static bool StageIsNight(TerrainKind terrain) => terrain is TerrainKind.Night or TerrainKind.Fog;

    public static int GridToPixelX(int gridX) => gridX * ColumnWidth + LawnXMin;

    /// <summary>
    /// Original mPlantRow base table after PickBackground (Board.cpp 1015-1071).
    /// 1-1..1-3 first-time adventure dirt overrides and non-adventure modes are outside
    /// this base table. Crucially no terrain here is PLANTROW_HIGH_GROUND: source
    /// Board.cpp has no assignment to that enum at all, so GRIDSQUARE_HIGH_GROUND is never
    /// built (1081-1092). Roof rows 0..4 are NORMAL and row 5 is DIRT.
    /// </summary>
    public static PlantRowType PlantRowFor(TerrainKind terrain, int gridY)
    {
        if (gridY < 0 || gridY >= MaxRows) return PlantRowType.Dirt;
        return terrain switch
        {
            TerrainKind.Pool or TerrainKind.Fog => gridY is 2 or 3 ? PlantRowType.Pool : PlantRowType.Normal,
            _ => gridY <= 4 ? PlantRowType.Normal : PlantRowType.Dirt,
        };
    }

    /// <summary>
    /// Original mGridSquareType[x][y] == GRIDSQUARE_HIGH_GROUND predicate (Board.cpp
    /// 1089-1092): only PLANTROW_HIGH_GROUND sets it. No source board has such a row, so
    /// this is false for every cell in this port; the HIGH_GROUND_HEIGHT correction in
    /// GridToPixelY stays for source fidelity and is unreachable.
    /// </summary>
    public static bool IsHighGround(TerrainKind terrain, int gridX, int gridY) =>
        gridX is >= 4 and <= 8 && PlantRowFor(terrain, gridY) == PlantRowType.HighGround;

    public static int GridToPixelY(int gridX, int gridY, TerrainKind terrain)
    {
        var y = terrain switch
        {
            TerrainKind.Roof => gridY * RowHeightPool + (gridX < 5 ? (5 - gridX) * RoofSlopeStep : 0) + LawnYMin - 10,
            TerrainKind.Pool or TerrainKind.Fog => gridY * RowHeightPool + LawnYMin,
            _ => gridY * RowHeightNormal + LawnYMin,
        };

        // Board.cpp 8996-8999: only a real GRIDSQUARE_HIGH_GROUND cell subtracts 30.
        if (gridX != -1 && IsHighGround(terrain, gridX, gridY))
        {
            y -= HighGroundHeight;
        }

        return y;
    }

    public static int PixelToGridX(int x) =>
        x < LawnXMin ? -1 : Math.Clamp((x - LawnXMin) / ColumnWidth, 0, Columns - 1);

    /// <summary>Original Board::PixelToGridXKeepOnBoard: PixelToGridX clamped to column 0 minimum.</summary>
    public static int PixelToGridXKeepOnBoard(int x) => System.Math.Max(PixelToGridX(x), 0);

    /// <summary>Original Board::PixelToGridYKeepOnBoard 8920-8924: PixelToGridY(max(x,80),y) clamped to &gt;= 0.</summary>
    public static int PixelToGridYKeepOnBoard(int x, int y, TerrainKind terrain, int rows) =>
        System.Math.Max(PixelToGridY(System.Math.Max(x, 80), y, terrain, rows), 0);

    public static int PixelToGridY(int x, int y, TerrainKind terrain, int rows)
    {
        var gridX = PixelToGridX(x);
        // Board.cpp 8898-8900: off-board X and y < LAWN_YMIN are rejected before
        // any roof slope adjustment. This is intentionally not a round-trip inverse.
        if (gridX < 0 || y < LawnYMin)
        {
            return -1;
        }

        var maxRow = Math.Min(rows, RowsFor(terrain)) - 1;
        if (terrain == TerrainKind.Roof)
        {
            // Board.cpp 8902-8908: if (aGridX < 5) theY -= (4 - aGridX) * 20; then
            // clamp((theY - LAWN_YMIN) / 85, 0, MAX_GRID_SIZE_Y - 2 == 4).
            // The -10 GridToPixelY baseline and the (4-x) vs (5-x) slope offset make this
            // source function asymmetric (the top of roof row 0 on columns 5..8 is at y=70,
            // but PixelToGridY rejects everything < 80). Do not "fix" that.
            if (gridX < 5)
            {
                y -= (4 - gridX) * RoofSlopeStep;
            }

            return Math.Clamp((y - LawnYMin) / RowHeightPool, 0, maxRow);
        }

        if (HasPool(terrain))
        {
            return Math.Clamp((y - LawnYMin) / RowHeightPool, 0, maxRow);
        }

        return Math.Clamp((y - LawnYMin) / RowHeightNormal, 0, maxRow);
    }

    /// <summary>Zombie Y position for a row; on the roof the Y follows the slope by X.</summary>
    public static float GetPosYBasedOnRow(float x, int row, TerrainKind terrain)
    {
        if (terrain == TerrainKind.Roof)
        {
            var slope = x < 440.0f ? (440.0f - x) * 0.25f : 0.0f;
            return GridToPixelY(8, row, TerrainKind.Roof) + slope;
        }

        return GridToPixelY(0, row, terrain);
    }

    /// <summary>Zombie::GetPosYBasedOnRow's fixed mPosY offset from Board::GetPosYBasedOnRow.</summary>
    public const float ZombiePosYOffset = -30f;

    /// <summary>UpdateZombiePosition moves a normal-height zombie by at most one pixel per tick.</summary>
    public const float ZombiePosYMaxStep = 1f;

    /// <summary>
    /// r119 — the single production source for a zombie's logical mPosY / ActorInstance.Y.
    /// PvZ-Portable Zombie.cpp:8006-8030: GetPosYBasedOnRow(row) samples
    /// Board::GetPosYBasedOnRow(mPosX + 40, row) - 30. The +40 is the zombie body centre;
    /// on the roof it makes mPosY follow the slope (slope = (440-(mPosX+40))*0.25 for mPosX+40 &lt; 440).
    /// On flat Day/Night rows this is row*100+50; on Pool/Fog rows row*85+50. All zombie
    /// consumers (spawn, walk, shadow, ice, body/attack rects, deaths, squash, pool clip,
    /// particles and drops) use this mPosY, never Board::GridToPixelY directly.
    /// <paramref name="zombiePosX"/> is the zombie mPosX / ActorInstance.X.
    /// </summary>
    public static float GetZombiePosYBasedOnRow(float zombiePosX, int row, TerrainKind terrain) =>
        GetPosYBasedOnRow(zombiePosX + 40f, row, terrain) + ZombiePosYOffset;

    /// <summary>
    /// PvZ-Portable Zombie::UpdateZombiePosition (Zombie.cpp:4277-4287): after movement an
    /// ordinary-height zombie moves mPosY toward GetPosYBasedOnRow by at most 1 px per 100 Hz
    /// tick. Flat rows do not move; the roof slope is followed without a per-tick snap.
    /// </summary>
    public static float StepZombiePosY(float currentY, float desiredY) =>
        currentY + Math.Clamp(desiredY - currentY, -ZombiePosYMaxStep, ZombiePosYMaxStep);

    /// <summary>Zombie::IsOnHighGround grid predicate (Zombie.cpp 6969-6973): square at
    /// (int(mX)+75, row) is GRIDSQUARE_HIGH_GROUND. False for every cell here (no board
    /// creates a high-ground row), including the roof; kept for source call-site parity.</summary>
    public static bool IsZombieOnHighGround(float zombiePosX, int row, TerrainKind terrain) =>
        IsHighGround(terrain, PixelToGridX((int)zombiePosX + 75), row);

    /// <summary>
    /// Zombie::RiseFromGrave non-pool particle Y (Zombie.cpp:8252-8257): mPosY + 110 with
    /// mPosY = GetZombiePosYBasedOnRow, and an extra -HIGH_GROUND_HEIGHT when IsOnHighGround().
    /// For ordinary day/night rows this is GridY + 80 (e.g. row 2: 360), not GridY + 110.
    /// On the roof IsOnHighGround() is always false (all plant rows NORMAL), so the roof
    /// particle is GetZombiePosYBasedOnRow + 110 with no second 30 px lift.
    /// </summary>
    public static float GetZombieRiseParticleY(float zombiePosX, int row, TerrainKind terrain)
    {
        var y = GetZombiePosYBasedOnRow(zombiePosX, row, terrain) + 110f;
        if (IsZombieOnHighGround(zombiePosX, row, terrain))
            y -= HighGroundHeight;
        return y;
    }
}

/// <summary>A concrete board layout (terrain + valid row count).</summary>
public readonly struct BoardLayout : IEquatable<BoardLayout>
{
    public BoardLayout(TerrainKind terrain)
        : this(terrain, BoardGeometry.RowsFor(terrain))
    {
    }

    /// <summary>Explicit row count (level data may override the per-terrain default).</summary>
    public BoardLayout(TerrainKind terrain, int rows)
    {
        Terrain = terrain;
        Rows = Math.Clamp(rows, 1, BoardGeometry.MaxRows);
    }

    public TerrainKind Terrain { get; }
    public int Rows { get; }

    public bool InBounds(int gridX, int gridY) =>
        gridX >= 0 && gridX < BoardGeometry.Columns && gridY >= 0 && gridY < Rows;
    public bool IsWaterRow(int gridY) => BoardGeometry.IsWaterRow(Terrain, gridY);

    public int GridToPixelX(int gridX) => BoardGeometry.GridToPixelX(gridX);

    public int GridToPixelY(int gridX, int gridY) => BoardGeometry.GridToPixelY(gridX, gridY, Terrain);

    public (int X, int Y) GridToPixel(int gridX, int gridY) =>
        (GridToPixelX(gridX), GridToPixelY(gridX, gridY));

    public int PixelToGridX(int x) => BoardGeometry.PixelToGridX(x);

    public int PixelToGridY(int x, int y) => BoardGeometry.PixelToGridY(x, y, Terrain, Rows);

    public bool Equals(BoardLayout other) => Terrain == other.Terrain && Rows == other.Rows;
    public override bool Equals(object? obj) => obj is BoardLayout other && Equals(other);
    public override int GetHashCode() => HashCode.Combine((int)Terrain, Rows);
}
