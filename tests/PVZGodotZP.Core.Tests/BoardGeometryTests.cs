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
    [InlineData(0, 0, 170)]
    [InlineData(4, 0, 60)]
    [InlineData(5, 0, 40)]
    [InlineData(8, 0, 40)]
    [InlineData(0, 4, 510)]
    [InlineData(8, 4, 380)]
    public void Roof_AppliesSlopeAndHighGround(int gridX, int gridY, int expected)
        => Assert.Equal(expected, BoardGeometry.GridToPixelY(gridX, gridY, TerrainKind.Roof));

    [Fact]
    public void RoofPixelToGrid_RoundTripsEveryCell()
    {
        for (var gridX = 0; gridX < BoardGeometry.Columns; gridX++)
        {
            for (var gridY = 0; gridY < BoardGeometry.RowsFor(TerrainKind.Roof); gridY++)
            {
                var x = BoardGeometry.GridToPixelX(gridX) + 10;
                var y = BoardGeometry.GridToPixelY(gridX, gridY, TerrainKind.Roof);

                Assert.Equal(gridX, BoardGeometry.PixelToGridX(x));
                Assert.Equal(gridY, BoardGeometry.PixelToGridY(x, y, TerrainKind.Roof, 5));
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
}
