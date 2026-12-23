namespace PVZGodotZP.Core;

public enum TerrainKind
{
    Day,
    Night,
    Pool,
    Fog,
    Roof,
}

/// <summary>
/// Lawn geometry of the original 800x600 board (1.0.0.1051).
/// Columns are 80 px wide starting at x=40; rows are 100 px (85 in pool/fog)
/// starting at y=80. The roof adds a 20 px per-column slope for columns 0..4.
/// Sources: Board::GridToPixelX/Y and PixelToGridX/Y in the reference reimplementation,
/// cross-checked against the original background art dimensions.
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
    /// Original Board::StageIsNight() background set. The project models the two
    /// ordinary StageIsNight terrains (Night and Fog) that occur in its level slice;
    /// the remaining source backgrounds (Boss, Mushroom Garden, Zombiquarium) have
    /// no TerrainKind yet. Shadow code consumes this one shared board predicate.
    /// </summary>
    public static bool StageIsNight(TerrainKind terrain) => terrain is TerrainKind.Night or TerrainKind.Fog;

    public static int GridToPixelX(int gridX) => gridX * ColumnWidth + LawnXMin;

    /// <summary>High ground is roof columns 4..8 on the five lawn rows.</summary>
    public static bool IsHighGround(int gridX, int gridY) =>
        gridX is >= 4 and <= 8 && gridY is >= 0 and <= 4;

    public static int GridToPixelY(int gridX, int gridY, TerrainKind terrain)
    {
        var y = terrain switch
        {
            TerrainKind.Roof => gridY * RowHeightPool + (gridX < 5 ? (5 - gridX) * RoofSlopeStep : 0) + LawnYMin - 10,
            TerrainKind.Pool or TerrainKind.Fog => gridY * RowHeightPool + LawnYMin,
            _ => gridY * RowHeightNormal + LawnYMin,
        };

        if (terrain == TerrainKind.Roof && IsHighGround(gridX, gridY))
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
        if (gridX < 0)
        {
            return -1;
        }

        if (terrain == TerrainKind.Roof)
        {
            // Exact inverse of GridToPixelY (including the -10 baseline and the high-ground
            // lift). The reference reimplementation uses an asymmetric inverse here; we prefer
            // a round-tripping inverse so planting hit-tests stay consistent. Pending
            // confirmation against the original binary.
            if (gridX < 5)
            {
                y -= (5 - gridX) * RoofSlopeStep;
            }

            // Roof always has 5 valid rows, so columns 4..8 are always high ground.
            if (gridX >= 4)
            {
                y += HighGroundHeight;
            }

            // Roof row 0 on the high ground is drawn at y=40, above LAWN_YMIN.
            if (y < LawnYMin - 10)
            {
                return -1;
            }

            return Math.Clamp((y - (LawnYMin - 10)) / RowHeightPool, 0, rows - 1);
        }

        if (y < LawnYMin)
        {
            return -1;
        }

        if (HasPool(terrain))
        {
            return Math.Clamp((y - LawnYMin) / RowHeightPool, 0, rows - 1);
        }

        return Math.Clamp((y - LawnYMin) / RowHeightNormal, 0, rows - 1);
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

    /// <summary>Zombie::IsOnHighGround grid predicate: roof square at (int(mX)+75, row).</summary>
    public static bool IsZombieOnHighGround(float zombiePosX, int row, TerrainKind terrain) =>
        terrain == TerrainKind.Roof && IsHighGround(PixelToGridX((int)zombiePosX + 75), row);

    /// <summary>
    /// Zombie::RiseFromGrave non-pool particle Y (Zombie.cpp:8252-8257): mPosY + 110 with
    /// mPosY = GetZombiePosYBasedOnRow, and an extra -HIGH_GROUND_HEIGHT when IsOnHighGround().
    /// For ordinary day/night rows this is GridY + 80 (e.g. row 2: 360), not GridY + 110.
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
