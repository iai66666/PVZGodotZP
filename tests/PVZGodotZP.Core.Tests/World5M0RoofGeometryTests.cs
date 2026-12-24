using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// W5 M0 roof geometry oracle. Independent transcription of PvZ-Portable:
///  - Board.cpp 1063-1071: mPlantRow[0..4]=PLANTROW_NORMAL, [5]=DIRT on BACKGROUND_5_ROOF;
///  - Board.cpp 1081-1092: GRIDSQUARE_HIGH_GROUND is only assigned for a HIGH_GROUND row;
///    no source board assigns that row type, so roof has no high-ground cell;
///  - Board.cpp 8862-8918 PixelToGridX/Y (roof slope inverse with (4-x)*20, early y<80 reject);
///  - Board.cpp 8943-9002 GridToPixelY (roof = row*85 + (x<5 ? (5-x)*20 : 0) + 70) /
///    GetPosYBasedOnRow (GridToPixelY(8,row)+max(0,(440-x)*0.25));
///  - Zombie.cpp 8006-8030: GetZombiePosY = Board::GetPosYBasedOnRow(mPosX+40,row)-30;
///  - Projectile.cpp 65-92, 741-777, 1075-1096: shadow anchor +67, roof x<480 -12,
///    UpdateMotion's GetPosYBasedOnRow slope hand-off and DrawShadow's high-ground branch.
/// The old roof implementation subtracted HIGH_GROUND_HEIGHT=30 on columns 4..8 and used
/// (5-x)*20 // +30 inverse; both were wrong (scope docs/WORLD5_SCOPE.md §2.0/§3.3/§7).
/// </summary>
public class World5M0RoofGeometryTests
{
    private const int RoofRows = 5;

    /// <summary>Board::GridToPixelY roof branch (lines 8973-9001); the HIGH_GROUND branch is dead for roof.</summary>
    private static int SourceRoofGridToPixelY(int gridX, int gridY)
    {
        var slope = gridX < 5 ? (5 - gridX) * 20 : 0;
        return gridY * 85 + slope + 80 - 10;
    }

    /// <summary>Board::PixelToGridY roof branch (lines 8898-8908), C++ int division semantics.</summary>
    private static int SourceRoofPixelToGridY(int x, int y)
    {
        var gridX = x < 40 ? -1 : Math.Clamp((x - 40) / 80, 0, 8);
        if (gridX == -1 || y < 80) return -1;
        if (gridX < 5) y -= (4 - gridX) * 20;
        return Math.Clamp((y - 80) / 85, 0, 4); // MAX_GRID_SIZE_Y - 2 = 4
    }

    /// <summary>Board::GetPosYBasedOnRow roof branch (lines 8943-8957).</summary>
    private static float SourceBoardRowY(float x, int row)
    {
        var slope = x < 440f ? (440f - x) * 0.25f : 0f;
        return SourceRoofGridToPixelY(8, row) + slope;
    }

    /// <summary>Zombie::GetPosYBasedOnRow (Zombie.cpp 8006-8030): Board::GetPosYBasedOnRow(mPosX+40,row)-30.</summary>
    private static float SourceZombieY(float posX, int row) => SourceBoardRowY(posX + 40f, row) - 30f;

    private static float SourceInitialShadowY(float spawnX, int row)
    {
        var x = (int)spawnX;
        var gridX = Math.Max(0, x < 40 ? -1 : Math.Clamp((x - 40) / 80, 0, 8));
        var y = SourceRoofGridToPixelY(gridX, row) + 67f;
        if (spawnX < 480f) y -= 12f;
        return y;
    }

    [Fact]
    public void Roof_RowsAreAllNormal_NoCellInAnyTerrainIsHighGround()
    {
        Assert.Equal(5, BoardGeometry.RowsFor(TerrainKind.Roof));
        for (var row = 0; row < 5; row++)
            Assert.Equal(PlantRowType.Normal, BoardGeometry.PlantRowFor(TerrainKind.Roof, row));
        Assert.Equal(PlantRowType.Dirt, BoardGeometry.PlantRowFor(TerrainKind.Roof, 5));

        // Board.cpp has no assignment to PLANTROW_HIGH_GROUND; GRIDSQUARE_HIGH_GROUND is
        // therefore never built for roof (or any other terrain in this port).
        foreach (var terrain in Enum.GetValues<TerrainKind>())
        {
            for (var gridX = 0; gridX < BoardGeometry.Columns; gridX++)
            for (var gridY = 0; gridY < BoardGeometry.MaxRows; gridY++)
                Assert.False(BoardGeometry.IsHighGround(terrain, gridX, gridY), $"{terrain} ({gridX},{gridY})");
        }
    }

    [Fact]
    public void Roof_GridToPixelY_All45Cells_MatchSource_AndRejectOldHighGroundValues()
    {
        for (var gridX = 0; gridX < BoardGeometry.Columns; gridX++)
        {
            for (var gridY = 0; gridY < RoofRows; gridY++)
            {
                var expected = SourceRoofGridToPixelY(gridX, gridY);
                Assert.Equal(expected, BoardGeometry.GridToPixelY(gridX, gridY, TerrainKind.Roof));
            }
        }

        // Explicit source anchors: row0 col4=90, col5..8=70, row4 col8=410. Old bug: 60/40/380.
        Assert.Equal(90, BoardGeometry.GridToPixelY(4, 0, TerrainKind.Roof));
        Assert.Equal(70, BoardGeometry.GridToPixelY(5, 0, TerrainKind.Roof));
        Assert.Equal(70, BoardGeometry.GridToPixelY(8, 0, TerrainKind.Roof));
        Assert.Equal(410, BoardGeometry.GridToPixelY(8, 4, TerrainKind.Roof));
        Assert.NotEqual(60, BoardGeometry.GridToPixelY(4, 0, TerrainKind.Roof));
        Assert.NotEqual(40, BoardGeometry.GridToPixelY(5, 0, TerrainKind.Roof));
        Assert.NotEqual(380, BoardGeometry.GridToPixelY(8, 4, TerrainKind.Roof));
    }

    [Fact]
    public void Roof_PixelToGridY_DenseSweep_MatchesOriginalSourceExactly()
    {
        // Every pixel of the 800x600 stage, including off-board x<40 and y<80, against
        // an independent transcription of Board.cpp 8898-8908. This captures the original
        // asymmetric behavior (not a mathematical inverse of GridToPixelY).
        for (var x = 0; x < 800; x++)
        {
            for (var y = 0; y < 600; y++)
            {
                var expected = SourceRoofPixelToGridY(x, y);
                var actual = BoardGeometry.PixelToGridY(x, y, TerrainKind.Roof, RoofRows);
                Assert.True(expected == actual, $"PixelToGridY({x},{y}) expected={expected} actual={actual}");
            }
        }
    }

    [Theory]
    [InlineData(40, 79, -1)]
    [InlineData(40, 80, 0)] // Slope inverse makes the pre-cell strip clamp to row 0 in source.
    [InlineData(40, 244, 0)]
    [InlineData(40, 245, 1)]
    [InlineData(40, 254, 1)]
    [InlineData(40, 255, 1)]
    [InlineData(360, 60, -1)] // Old buggy +30 inverse returned row 0 here; source rejects y<80.
    [InlineData(360, 80, 0)]
    [InlineData(440, 69, -1)]
    [InlineData(440, 70, -1)] // GridToPixelY(5,0)=70, but source PixelToGridY rejects y<80.
    [InlineData(440, 79, -1)]
    [InlineData(440, 80, 0)]
    [InlineData(440, 174, 1)]
    [InlineData(440, 175, 1)]
    [InlineData(719, 599, 4)]
    [InlineData(800, 599, 4)]
    [InlineData(39, 300, -1)]
    public void Roof_PixelToGridY_SourceAnchors_IncludeNonRoundTripTopStrip(int x, int y, int expected)
        => Assert.Equal(expected, BoardGeometry.PixelToGridY(x, y, TerrainKind.Roof, RoofRows));

    [Fact]
    public void Roof_GetPosYBasedOnRow_AllRows_MatchesSource_AcrossSlopeBreakpoint()
    {
        var xs = new[] { 0f, 39.75f, 40f, 100f, 250.5f, 399.25f, 439.9f, 440f, 440.1f, 500f, 780f };
        foreach (var x in xs)
        {
            for (var row = 0; row < RoofRows; row++)
            {
                Assert.Equal(SourceBoardRowY(x, row), BoardGeometry.GetPosYBasedOnRow(x, row, TerrainKind.Roof), 4);
                Assert.Equal(SourceZombieY(x, row), BoardGeometry.GetZombiePosYBasedOnRow(x, row, TerrainKind.Roof), 4);
                Assert.Equal(SourceZombieY(x, row) + 110f, BoardGeometry.GetZombieRiseParticleY(x, row, TerrainKind.Roof), 4);
                Assert.False(BoardGeometry.IsZombieOnHighGround(x, row, TerrainKind.Roof));
            }
        }

        // Source row2 at x=140: 2*85 + (5-... col8 slope 0) + 70 = 240; + (440-140)*.25=75 -> 315.
        Assert.Equal(315f, BoardGeometry.GetPosYBasedOnRow(140f, 2, TerrainKind.Roof));
        Assert.Equal(285f, BoardGeometry.GetZombiePosYBasedOnRow(100f, 2, TerrainKind.Roof));
        Assert.Equal(240f, BoardGeometry.GetPosYBasedOnRow(440f, 2, TerrainKind.Roof));
        Assert.Equal(210f, BoardGeometry.GetZombiePosYBasedOnRow(400f, 2, TerrainKind.Roof));
        Assert.Equal(210f, BoardGeometry.GetZombiePosYBasedOnRow(600f, 2, TerrainKind.Roof));
        // Old high-ground bug was 30 px higher (255/180 at x=100/600 row2).
        Assert.NotEqual(255f, BoardGeometry.GetZombiePosYBasedOnRow(100f, 2, TerrainKind.Roof));
        Assert.NotEqual(180f, BoardGeometry.GetZombiePosYBasedOnRow(600f, 2, TerrainKind.Roof));
    }

    [Fact]
    public void Roof_IsZombieOnHighGround_FalseForEveryXAndRow()
    {
        for (var x = -40f; x <= 860f; x += 7.5f)
        {
            for (var row = 0; row < RoofRows; row++)
            {
                Assert.False(BoardGeometry.IsZombieOnHighGround(x, row, TerrainKind.Roof), $"x={x} row={row}");
                Assert.Equal(BoardGeometry.GetZombiePosYBasedOnRow(x, row, TerrainKind.Roof) + 110f,
                    BoardGeometry.GetZombieRiseParticleY(x, row, TerrainKind.Roof), 4);
            }
        }
    }

    [Fact]
    public void ProjectileShadow_Roof_FollowsSourceGridAndSlope_WithoutHighGroundHandoff()
    {
        var spawnXs = new[] { 0f, 39f, 40f, 80f, 119f, 120f, 200f, 360f, 399f, 400f, 439f, 440f, 479f, 480f, 500f, 680f, 719f };
        foreach (var spawnX in spawnXs)
        {
            for (var row = 0; row < RoofRows; row++)
            {
                var expected = SourceInitialShadowY(spawnX, row);
                var actual = ProjectileShadow.InitialShadowY(spawnX, row, TerrainKind.Roof);
                Assert.True(MathF.Abs(expected - actual) < 0.001f, $"shadow spawnX={spawnX} row={row} expected={expected} actual={actual}");
                Assert.False(ProjectileShadow.IsHighGround(TerrainKind.Roof, spawnX, row));
            }
        }

        // Roof row2 spawn x120: GridToPixelY(1,2)=320, +67-12=375; x400: 260+67-12=315.
        Assert.Equal(375f, ProjectileShadow.InitialShadowY(120f, 2, TerrainKind.Roof));
        Assert.Equal(315f, ProjectileShadow.InitialShadowY(400f, 2, TerrainKind.Roof));
        Assert.Equal(307f, ProjectileShadow.InitialShadowY(500f, 2, TerrainKind.Roof));

        var moves = new[] { (200f, 203.33f), (370f, 373.33f), (439f, 442f), (440f, 437f), (500f, 496f), (100f, 99.77f) };
        foreach (var (oldX, newX) in moves)
        {
            for (var row = 0; row < RoofRows; row++)
            {
                var shadowY = ProjectileShadow.InitialShadowY(oldX, row, TerrainKind.Roof);
                var stepped = ProjectileShadow.StepShadowY(shadowY, oldX, newX, row, TerrainKind.Roof);
                var expected = shadowY + SourceBoardRowY(newX, row) - SourceBoardRowY(oldX, row);
                Assert.Equal(expected, stepped, 3);
            }
        }

        // TryAnchor never applies the 30 px high-ground transition when the spawn flag is
        // computed from the live grid (always false); all roof cells use the day cel.
        foreach (var x in new[] { 100f, 200f, 370f, 400f, 440f, 500f, 600f })
        {
            for (var row = 0; row < RoofRows; row++)
            {
                var shadowY = ProjectileShadow.InitialShadowY(x, row, TerrainKind.Roof);
                Assert.True(ProjectileShadow.TryAnchor("PEA", x, shadowY, row, TerrainKind.Roof,
                    ProjectileShadow.IsHighGround(TerrainKind.Roof, x, row), out var anchor));
                Assert.Equal(x + 3f, anchor.X, 3);
                Assert.Equal(shadowY, anchor.Y, 3);
                Assert.Equal(0, anchor.CelCol);
            }
        }
    }

    [Fact]
    public void OtherTerrains_KeepTheirOriginalFlatRowGeometry()
    {
        // Guard for the old 40 routed levels: Day/Night row*100+80, Pool/Fog row*85+80 unchanged.
        for (var row = 0; row < 5; row++)
        {
            Assert.Equal(row * 100 + 80, BoardGeometry.GridToPixelY(3, row, TerrainKind.Day));
            Assert.Equal(row * 100 + 80, BoardGeometry.GridToPixelY(7, row, TerrainKind.Night));
            Assert.Equal(row * 100 + 50f, BoardGeometry.GetZombiePosYBasedOnRow(500f, row, TerrainKind.Day));
            Assert.Equal(row * 100 + 80, BoardGeometry.GridToPixelY(3, row, TerrainKind.Night));
        }
        for (var row = 0; row < 6; row++)
        {
            Assert.Equal(row * 85 + 80, BoardGeometry.GridToPixelY(3, row, TerrainKind.Pool));
            Assert.Equal(row * 85 + 80, BoardGeometry.GridToPixelY(7, row, TerrainKind.Fog));
            Assert.Equal(row * 85 + 50f, BoardGeometry.GetZombiePosYBasedOnRow(500f, row, TerrainKind.Pool));
        }
    }
}
