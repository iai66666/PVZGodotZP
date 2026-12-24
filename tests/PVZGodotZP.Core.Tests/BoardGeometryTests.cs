using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class BoardGeometryTests
{
    [Theory]
    [InlineData(0, 40)]
    [InlineData(1, 120)]
    [InlineData(8, 680)]
    public void ColumnX_IsFortyPlusEightyPerColumn(int gridX, int expected)
        => Assert.Equal(expected, BoardGeometry.GridToPixelX(gridX));

    [Theory]
    [InlineData(0, 80)]
    [InlineData(1, 180)]
    [InlineData(4, 480)]
    public void DayRows_AreOneHundredPixelsTall(int row, int expected)
        => Assert.Equal(expected, BoardGeometry.GridToPixelY(0, row, TerrainKind.Day));

    [Fact]
    public void Pool_HasSixRowsAndEightyFivePixelRows()
    {
        Assert.Equal(6, BoardGeometry.RowsFor(TerrainKind.Pool));
        Assert.Equal(505, BoardGeometry.GridToPixelY(0, 5, TerrainKind.Pool));
    }

    [Theory]
    [InlineData(40, 80, 0)]
    [InlineData(40, 164, 0)]
    [InlineData(40, 165, 1)]
    [InlineData(40, 249, 1)]
    [InlineData(40, 250, 2)]
    [InlineData(40, 334, 2)]
    [InlineData(40, 335, 3)]
    [InlineData(40, 419, 3)]
    [InlineData(40, 420, 4)]
    [InlineData(40, 504, 4)]
    [InlineData(40, 505, 5)]
    [InlineData(40, 589, 5)]
    public void PoolPixelToGrid_UsesEightyFivePixelRowsForWholeCell(int x, int y, int expectedRow)
        => Assert.Equal(expectedRow, BoardGeometry.PixelToGridY(x, y, TerrainKind.Pool, 6));

    [Theory]
    [InlineData(0, 0, 170)]
    [InlineData(4, 0, 90)]
    [InlineData(5, 0, 70)]
    [InlineData(8, 0, 70)]
    [InlineData(0, 4, 510)]
    [InlineData(8, 4, 410)]
    public void Roof_AppliesSlopeWithNoHighGroundLift(int gridX, int gridY, int expected)
        => Assert.Equal(expected, BoardGeometry.GridToPixelY(gridX, gridY, TerrainKind.Roof));

    [Fact]
    public void RoofPixelToGrid_AtCellTops_FollowsSourceAsymmetry()
    {
        for (var gridX = 0; gridX < BoardGeometry.Columns; gridX++)
        {
            for (var gridY = 0; gridY < BoardGeometry.RowsFor(TerrainKind.Roof); gridY++)
            {
                var x = BoardGeometry.GridToPixelX(gridX) + 10;
                var y = BoardGeometry.GridToPixelY(gridX, gridY, TerrainKind.Roof);

                Assert.Equal(gridX, BoardGeometry.PixelToGridX(x));
                // Source Board::PixelToGridY is NOT a round-trip inverse (Board.cpp 8898-8908):
                // y<80 is rejected before the slope subtraction; for columns 5..8 the -10
                // GridToPixelY baseline shifts a cell top one row up (row0 top y=70 -> -1;
                // row1 top y=155 -> row0). Columns 0..4 round-trip at their cell tops.
                var expected = y < BoardGeometry.LawnYMin ? -1 : gridX < 5 ? gridY : Math.Max(gridY - 1, 0);
                Assert.Equal(expected, BoardGeometry.PixelToGridY(x, y, TerrainKind.Roof, 5));
            }
        }
    }

    [Theory]
    [InlineData(39, -1)]
    [InlineData(40, 0)]
    [InlineData(119, 0)]
    [InlineData(120, 1)]
    [InlineData(680, 8)]
    [InlineData(1000, 8)]
    public void PixelToGridX_ClampsToLawn(int x, int expected)
        => Assert.Equal(expected, BoardGeometry.PixelToGridX(x));

    [Theory]
    [InlineData(80, 0)]
    [InlineData(179, 0)]
    [InlineData(180, 1)]
    [InlineData(480, 4)]
    [InlineData(999, 4)]
    public void PixelToGridY_DayClampsToFiveRows(int y, int expected)
        => Assert.Equal(expected, BoardGeometry.PixelToGridY(40, y, TerrainKind.Day, 5));

    [Fact]
    public void ZombieRoofY_FollowsSlopeUpToX440()
    {
        var atLeft = BoardGeometry.GetPosYBasedOnRow(0, 1, TerrainKind.Roof);
        var atMid = BoardGeometry.GetPosYBasedOnRow(440, 1, TerrainKind.Roof);

        Assert.Equal(BoardGeometry.GridToPixelY(8, 1, TerrainKind.Roof) + 110f, atLeft);
        Assert.Equal(BoardGeometry.GridToPixelY(8, 1, TerrainKind.Roof), atMid);
    }

    [Fact]
    public void BoardLayout_ExposesTerrainRowsAndConversions()
    {
        var layout = new BoardLayout(TerrainKind.Fog);

        Assert.Equal(6, layout.Rows);
        Assert.True(layout.InBounds(8, 5));
        Assert.False(layout.InBounds(9, 0));
        Assert.Equal(680, layout.GridToPixelX(8));
        Assert.Equal(505, layout.GridToPixelY(0, 5));
    }

    [Theory]
    [InlineData(TerrainKind.Day, 0, 160f)]
    [InlineData(TerrainKind.Day, 1, 260f)]
    [InlineData(TerrainKind.Day, 2, 360f)]
    [InlineData(TerrainKind.Day, 3, 460f)]
    [InlineData(TerrainKind.Day, 4, 560f)]
    [InlineData(TerrainKind.Night, 2, 360f)]
    public void ZombieRowY_IsBoardRowYMinus30_AndRiseParticleIsPlus110(TerrainKind terrain, int row, float expectedParticleY)
    {
        // r87 Zombie::GetPosYBasedOnRow (Zombie.cpp:8006-8030) and RiseFromGrave (8252-8257).
        // The raw Board helper stays untouched for mower/projectile-shadow callers.
        Assert.Equal(expectedParticleY - 110f, BoardGeometry.GetZombiePosYBasedOnRow(495f, row, terrain));
        Assert.Equal(expectedParticleY, BoardGeometry.GetZombieRiseParticleY(495f, row, terrain));
        // Old buggy particle origin was the raw board row Y +110 (30 px too low).
        Assert.Equal(expectedParticleY + 30f, BoardGeometry.GetPosYBasedOnRow(495f, row, terrain) + 110f);
    }

    [Fact]
    public void ZombieRowY_OnRoof_SamplesBoardAtBodyCentre_WithNoHighGroundLift()
    {
        // Zombie::GetPosYBasedOnRow -> Board::GetPosYBasedOnRow(mPosX + 40, row) - 30.
        const float leftLowX = 100f;
        Assert.Equal(BoardGeometry.GetPosYBasedOnRow(leftLowX + 40f, 1, TerrainKind.Roof) - 30f,
            BoardGeometry.GetZombiePosYBasedOnRow(leftLowX, 1, TerrainKind.Roof));
        Assert.False(BoardGeometry.IsZombieOnHighGround(leftLowX, 1, TerrainKind.Roof));
        Assert.Equal(BoardGeometry.GetZombiePosYBasedOnRow(leftLowX, 1, TerrainKind.Roof) + 110f,
            BoardGeometry.GetZombieRiseParticleY(leftLowX, 1, TerrainKind.Roof));

        // Roof rows 0..4 are PLANTROW_NORMAL: no roof cell is GRIDSQUARE_HIGH_GROUND, so
        // neither mPosY nor RiseFromGrave subtracts HIGH_GROUND_HEIGHT a second time.
        const float highX = 400f;
        Assert.False(BoardGeometry.IsZombieOnHighGround(highX, 1, TerrainKind.Roof));
        Assert.Equal(BoardGeometry.GetZombiePosYBasedOnRow(highX, 1, TerrainKind.Roof) + 110f,
            BoardGeometry.GetZombieRiseParticleY(highX, 1, TerrainKind.Roof));
        // Board.cpp 8959-9002: row1 col8 = 85 + 70 = 155; zombie = 155 - 30 = 125;
        // rise particle = 125 + 110 = 235 (old high-ground bug: 95 / 175).
        Assert.Equal(125f, BoardGeometry.GetZombiePosYBasedOnRow(highX, 1, TerrainKind.Roof));
        Assert.Equal(235f, BoardGeometry.GetZombieRiseParticleY(highX, 1, TerrainKind.Roof));
        Assert.Equal(200f, BoardGeometry.GetZombiePosYBasedOnRow(leftLowX, 1, TerrainKind.Roof));
        Assert.Equal(310f, BoardGeometry.GetZombieRiseParticleY(leftLowX, 1, TerrainKind.Roof));
    }
}
