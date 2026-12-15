using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r40-chooser: original SeedChooserScreen 8-column layout / 25-tick flight math gate.</summary>
public class SeedChooserLayoutTests
{
    [Fact]
    public void Panel_And_Clickable_Widget_Rects_Match_Retail_Ctor_0x483380()
    {
        Assert.Equal((87, 465, 513), (SeedChooserLayout.PanelTop, SeedChooserLayout.PanelWidth, SeedChooserLayout.PanelHeight));
        Assert.Equal(516, SeedChooserLayout.SlideOffsetY);
        Assert.Equal(new ChooserRect(154, 545, 156, 42), SeedChooserLayout.StartButton);
        Assert.Equal(new ChooserRect(681, -10, 117, 46), SeedChooserLayout.MenuButton);
        Assert.Equal(new ChooserRect(560, 572, 111, 26), SeedChooserLayout.AlmanacButton);
        Assert.Equal(new ChooserRect(680, 572, 111, 26), SeedChooserLayout.StoreButton);
        Assert.Equal(new ChooserRect(464, 515, 50, 70), SeedChooserLayout.ImitaterButton);
        Assert.Equal(new ChooserRect(459, 503, 66, 93), SeedChooserLayout.ImitaterAddOnRect);
        Assert.Equal((25, 25, 15), (SeedChooserLayout.SlideTicks, SeedChooserLayout.FlightTicks, SeedChooserLayout.BankShiftTicks));
    }

    [Fact]
    public void Grid_Is_Eight_Columns_With_Source_Row_Spacing()
    {
        // GetSeedPositionInChooser: x = col*53+22, y = row*73+128 (5 rows) / row*70+123 (6 rows).
        Assert.Equal((22, 128), SeedChooserLayout.GridPosition(0, false));
        Assert.Equal((75, 128), SeedChooserLayout.GridPosition(1, false));
        Assert.Equal((393, 128), SeedChooserLayout.GridPosition(7, false));
        Assert.Equal((22, 201), SeedChooserLayout.GridPosition(8, false));
        Assert.Equal((393, 420), SeedChooserLayout.GridPosition(39, false));
        Assert.Equal((22, 123), SeedChooserLayout.GridPosition(0, true));
        Assert.Equal((22, 193), SeedChooserLayout.GridPosition(8, true));
        Assert.Equal((393, 473), SeedChooserLayout.GridPosition(47, true));
        Assert.Equal((464, 515), SeedChooserLayout.ChooserPosition(SeedChooserLayout.ImitaterSeedIndex, true));
        Assert.Equal(40, SeedChooserLayout.GridSlotCount(false));
        Assert.Equal(48, SeedChooserLayout.GridSlotCount(true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void All_Grid_Slots_Stay_Inside_Panel_And_Never_Overlap(bool sevenRows)
    {
        var count = SeedChooserLayout.GridSlotCount(sevenRows);
        var rects = new List<ChooserRect>();
        for (var i = 0; i < count; i++)
        {
            var rect = SeedChooserLayout.ChooserRectFor(i, sevenRows);
            Assert.True(rect.X >= 0 && rect.Y >= SeedChooserLayout.PanelTop);
            Assert.True(rect.Right <= SeedChooserLayout.PanelWidth && rect.Bottom <= 600);
            foreach (var other in rects)
                Assert.False(rect.Intersects(other), $"seed {i} overlaps {other}");
            rects.Add(rect);
        }
        // Start button never covers the last packet row: 5 rows end at 490, 6 rows at 543.
        var last = rects[^1];
        Assert.True(last.Bottom <= SeedChooserLayout.StartButton.Y);
    }

    [Fact]
    public void Has7Rows_Follows_Retail_Seed_Types_And_All49_Fits_Uniquely()
    {
        Assert.False(SeedChooserLayout.Has7Rows(new[] { 0, 1, 2, 3, 4, 5, 6 }));
        Assert.False(SeedChooserLayout.Has7Rows(new[] { 48 }));
        Assert.True(SeedChooserLayout.Has7Rows(new[] { 0, 40 }));
        Assert.True(SeedChooserLayout.Has7Rows(new[] { 47 }));

        var data = GameDataLoader.LoadEmbedded();
        var all = data.Plants.OrderBy(p => p.SeedIndex).Select(p => p.SeedIndex).ToArray();
        Assert.Equal(49, all.Length);
        Assert.True(SeedChooserLayout.Has7Rows(all));
        var seen = new HashSet<(int, int)>();
        foreach (var index in all)
        {
            var (x, y) = SeedChooserLayout.ChooserPosition(index, true);
            Assert.True(x >= 0 && x < 800 && y >= 0 && y < 600);
            Assert.True(seen.Add((x, y)), $"seed index {index} shares ({x},{y})");
        }
    }

    [Theory]
    [InlineData(6, 0, 85)]
    [InlineData(6, 5, 380)]
    [InlineData(7, 6, 439)]
    [InlineData(8, 0, 81)]
    [InlineData(8, 7, 459)]
    [InlineData(9, 8, 496)]
    [InlineData(10, 0, 79)]
    [InlineData(10, 9, 538)]
    public void Bank_Packet_X_Matches_GetSeedPacketPositionX(int count, int index, int expectedX)
    {
        Assert.Equal(expectedX, SeedChooserLayout.BankPacketX(index, count));
        Assert.Equal((expectedX, 8), SeedChooserLayout.BankPosition(index, count));
    }

    [Theory]
    [InlineData(1, 0)] [InlineData(6, 0)] [InlineData(7, 60)] [InlineData(8, 76)]
    [InlineData(9, 112)] [InlineData(10, 153)]
    public void Bank_Extra_Width_Matches_Board(int count, int extra) =>
        Assert.Equal(extra, SeedChooserLayout.BankExtraWidth(count));

    [Fact]
    public void Animate_Curve_Is_Double_Smoothstep_And_Integer_Variant_Rounds_Away_From_Zero()
    {
        Assert.Equal(0f, SeedChooserLayout.AnimateCurve(0, 25, 0, 0, 516));
        Assert.Equal(516f, SeedChooserLayout.AnimateCurve(0, 25, 25, 0, 516));
        Assert.Equal(516f, SeedChooserLayout.AnimateCurve(0, 25, 40, 0, 516));
        // t=.25 -> S(.25)=.15625 -> S(.15625)=.0656128 (NOT the single smoothstep .15625).
        Assert.Equal(0.0656128f, SeedChooserLayout.AnimateCurve(0, 25, 6.25f, 0, 1), 5);
        Assert.Equal(0.5f, SeedChooserLayout.AnimateCurve(0, 25, 12.5f, 0, 1), 6);
        // Symmetric t=.75 -> S(.75)=.84375 -> S(.84375)=.9343872.
        Assert.Equal(0.9343872f, SeedChooserLayout.AnimateCurve(0, 25, 18.75f, 0, 1), 5);
        Assert.Equal(2, SeedChooserLayout.RoundToInt(1.5f));
        Assert.Equal(3, SeedChooserLayout.RoundToInt(2.5f));
        Assert.Equal(-2, SeedChooserLayout.RoundToInt(-1.5f));
    }

    [Fact]
    public void Seed_Flight_Interpolates_Between_Two_Positions_Over_25_Ticks()
    {
        // ClickedSeedInChooser: start=(22,128) end=bank slot 0 (85,8), 25 ticks.
        Assert.Equal((22, 128), (SeedChooserLayout.AnimateCurveInt(100, 125, 100, 22, 85),
            SeedChooserLayout.AnimateCurveInt(100, 125, 100, 128, 8)));
        Assert.Equal((85, 8), (SeedChooserLayout.AnimateCurveInt(100, 125, 125, 22, 85),
            SeedChooserLayout.AnimateCurveInt(100, 125, 125, 128, 8)));
        var mid = (SeedChooserLayout.AnimateCurveInt(100, 125, 112, 22, 85),
            SeedChooserLayout.AnimateCurveInt(100, 125, 112, 128, 8));
        // age 112 -> t=.48 -> S(S(.48))=.455079: x=22+63*.455079=50.67, y=128-120*.455079=73.39.
        Assert.Equal((51, 73), mid);
    }

    [Fact]
    public void Rect_Contains_Is_Half_Open_And_Center_Is_Inside()
    {
        var rect = new ChooserRect(10, 20, 50, 70);
        Assert.True(rect.Contains(10, 20));
        Assert.True(rect.Contains(59.9f, 89.9f));
        Assert.False(rect.Contains(60, 20));
        Assert.False(rect.Contains(10, 90));
        Assert.True(rect.Contains(rect.Center.X, rect.Center.Y));
    }
}
