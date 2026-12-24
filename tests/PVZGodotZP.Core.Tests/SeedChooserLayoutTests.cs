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
        // r123 bottom bar from the user's 706x104 reference: Almanac moved to the left of
        // Let's Rock, the new reselect button mirrors it; StoreButton stays at its retail rect.
        Assert.Equal(new ChooserRect(22, 553, 111, 26), SeedChooserLayout.AlmanacButton);
        Assert.Equal(new ChooserRect(331, 553, 111, 26), SeedChooserLayout.ReselectLastButton);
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

    [Fact]
    public void Bank_Starts_At_X0_In_Chooser_And_Animates_To_X10_After_The_Slide_Off()
    {
        // CutScene: chooser bank mX=0 (packets 85..), battle bank mX=10 (packets 95..).
        Assert.Equal(0, SeedChooserLayout.SeedBankOffsetX);
        Assert.Equal(10, SeedChooserLayout.SeedBankOffsetXEnd);
        Assert.Equal((85, 8), SeedChooserLayout.BankPosition(0, 6));
        Assert.Equal(new ChooserRect(85, 8, 50, 70), SeedChooserLayout.BankRectFor(0, 6));
        // CutScene constants: slide-on 4000..4250, freeze 4250, slide-off 4500..4750,
        // bank right-shift + darken 4750..6000 (125 ticks, CURVE_EASE_OUT).
        Assert.Equal(4250, SeedChooserLayout.ChooserSlideOnCutsceneEndTick);
        Assert.Equal(4750, SeedChooserLayout.BankRightCutsceneStartTick);
        Assert.Equal(6000, SeedChooserLayout.BankRightCutsceneEndTick);
        Assert.Equal(0f, SeedChooserLayout.BankOffsetXAtCutsceneTick(4250));
        Assert.Equal(0f, SeedChooserLayout.BankOffsetXAtCutsceneTick(4750));
        Assert.Equal(7.5f, SeedChooserLayout.BankOffsetXAtCutsceneTick(5375), 4); // t=.5 EaseOut=.75
        Assert.Equal(10f, SeedChooserLayout.BankOffsetXAtCutsceneTick(6000));
        Assert.Equal(10f, SeedChooserLayout.BankOffsetXAtCutsceneTick(9000));
        // The r40 bug was no transition at handoff. Adjacent 100 Hz ticks move <0.4 px;
        // there is never a 10 px snap.
        var previous = -1f;
        for (var tick = 4700; tick <= 6050; tick += 10)
        {
            var x = SeedChooserLayout.BankOffsetXAtCutsceneTick(tick);
            Assert.InRange(x, 0f, 10f);
            if (previous >= 0f) Assert.True(MathF.Abs(x - previous) < 0.4f);
            previous = x;
        }
        // Elapsed-tick fallback (no camera track) mirrors 4750..6000 from the 4250 checkpoint.
        Assert.Equal(SeedChooserLayout.BankOffsetXAtCutsceneTick(5375),
            SeedChooserLayout.BankOffsetXForExit(112.5f), 4);
        Assert.Equal(10f, SeedChooserLayout.BankOffsetXForExit(175));
    }

    [Fact]
    public void Bank_CutSceneDarken_Animates_From_255_To_128_With_The_Same_EaseOut_Window()
    {
        Assert.Equal(255, SeedChooserLayout.BankDarkenAtCutsceneTick(4250));
        Assert.Equal(255, SeedChooserLayout.BankDarkenAtCutsceneTick(4750));
        Assert.Equal(160, SeedChooserLayout.BankDarkenAtCutsceneTick(5375)); // half of 4750..6000
        Assert.Equal(128, SeedChooserLayout.BankDarkenAtCutsceneTick(6000));
        Assert.Equal(128, SeedChooserLayout.BankDarkenAtCutsceneTick(9000));
        Assert.Equal(128, SeedChooserLayout.BankDarkenForExit(175));
        Assert.True(SeedChooserLayout.BankDarkenAtCutsceneTick(5000) < 255 &&
            SeedChooserLayout.BankDarkenAtCutsceneTick(5000) > 128);
    }


    [Fact]
    public void Tooltip_Wrap_Width_Comes_From_Title_Only_Not_The_Unwrapped_Body()
    {
        // ToolTipWidget::CalculateSize: aMaxWidth starts as max(titleWidth, warningWidth);
        // mGetsLinesWidth = max(aMaxWidth - 30, 100). A long body cannot widen the wrap column.
        Assert.Equal(100f, SeedChooserLayout.TooltipWrapWidth(0f));
        Assert.Equal(100f, SeedChooserLayout.TooltipWrapWidth(80f));
        Assert.Equal(100f, SeedChooserLayout.TooltipWrapWidth(129f));
        Assert.Equal(150f, SeedChooserLayout.TooltipWrapWidth(180f));
        Assert.Equal(150f, SeedChooserLayout.TooltipWrapWidth(40f, 180f));
    }

    [Fact]
    public void Tooltip_Box_Matches_Reference_Fonts_Pix118Bold_Title_And_Pico129_Body()
    {
        // Measured advances: title Pix118Bold (ascent 9), body Pico129 (ascent 10).
        // Peashooter: title 69, wrapped lines 111 + 35 -> width 121, height 9+8+2*10+2=39.
        Assert.Equal(121f, SeedChooserLayout.TooltipBoxWidth(69f, new[] { 111f, 35f }));
        Assert.Equal(39f, SeedChooserLayout.TooltipBoxHeight(9f, 10f, true, 2));
        // Sunflower title 61, lines 115 + 21 -> 125 x 39.
        Assert.Equal(125f, SeedChooserLayout.TooltipBoxWidth(61f, new[] { 115f, 21f }));
        // Chomper title 52, lines 100 + 136 + 75 -> 146 x (9+8+3*10+6-2=51).
        Assert.Equal(146f, SeedChooserLayout.TooltipBoxWidth(52f, new[] { 100f, 136f, 75f }));
        Assert.Equal(51f, SeedChooserLayout.TooltipBoxHeight(9f, 10f, true, 3));
        // Split Pea reference capture: title 54, lines 122 + 87 -> 132 x 39.
        Assert.Equal(132f, SeedChooserLayout.TooltipBoxWidth(54f, new[] { 122f, 87f }));
        Assert.Equal(39f, SeedChooserLayout.TooltipBoxHeight(9f, 10f, true, 2));
        // Title-only tooltip (preview zombie): Pix118Bold ascent 9 + 8 = 17 px.
        Assert.Equal(15f, SeedChooserLayout.TooltipBoxHeight(9f, 10f, true, 0)); // 9+8-2, title-only
        Assert.Equal(4f, SeedChooserLayout.TooltipBoxHeight(9f, 10f, false, 0)); // 6 - 2 like original
        // The old BrianneTod16 title ascent 19 would give 49 px for Split Pea, not 39.
        Assert.NotEqual(39f, SeedChooserLayout.TooltipBoxHeight(19f, 10f, true, 2));
        // R94 MECH-01: warning reserves FONT_TINYBOLD ascent (titleAscent9)+2, while draw pen advances PICO10.
        // EN PUFF_SHROOM: titleAsc9, bodyAsc10, 2 label lines, hasWarning =>17+11+22=50 (not51).
        Assert.Equal(50f, SeedChooserLayout.TooltipBoxHeight(9f, 10f, true, 2, true));
    }

    [Fact]
    public void Tooltip_Wrap_Breaks_At_First_Space_After_Reaching_Threshold_Like_GetLines()
    {
        // Unit-width glyphs: wrap 10. 'abcd efgh ijkl' -> 'abcd efgh' is 9, then adding
        // ' ' reaches 10 and breaks there, so the overflowing word stays on the line.
        var lines = SeedChooserLayout.WrapTooltipLines("abcd efgh ijkl", 10f, _ => 1f);
        Assert.Equal(new[] { "abcd efgh", "ijkl" }, lines);
        // Newline forces a break; spaces right after the break are dropped.
        var forced = SeedChooserLayout.WrapTooltipLines("ab\ncd  efgh ij", 5f, _ => 1f);
        Assert.Equal(new[] { "ab", "cd  efgh", "ij" }, forced);
        // Title-dependent thresholds: 100 -> Peashooter 121, Chomper 146, never body-driven growth.
        Assert.True(SeedChooserLayout.TooltipWrapWidth(69f) == 100f);
        Assert.True(SeedChooserLayout.TooltipWrapWidth(52f) == 100f);
    }

    [Fact]
    public void Chooser_Start_Rule_Is_Any_NonEmpty_Subset_Of_Capacity()
    {
        // r97 user rule: fewer than the chooser capacity may start; zero still cannot.
        Assert.False(SeedChooserLayout.CanStartChooser(0, 6));
        Assert.False(SeedChooserLayout.CanStartChooser(0, 0));
        Assert.False(SeedChooserLayout.CanStartChooser(2, 0));
        Assert.True(SeedChooserLayout.CanStartChooser(1, 6));
        Assert.True(SeedChooserLayout.CanStartChooser(3, 6));
        Assert.True(SeedChooserLayout.CanStartChooser(6, 6));
        Assert.True(SeedChooserLayout.CanStartChooser(7, 7));
    }

    [Fact]
    public void Cnv2_Tooltip_Wrap_Breaks_Only_At_Space_Or_Newline_Like_Cn45A530()
    {
        float W(char ch) => ch == ' ' ? 4f : ch == ',' ? 7f : 13f; // cn12 advances: 13 CJK, 7 comma
        // CN V2 user screenshot: CHERRY_BOMB_TOOLTIP has no spaces => one line, box width 12*13+10=166.
        // The old UTF-8/PvZ-Portable CJK auto-break cut it after ~8 chars; CN V2 never does.
        var cherry = SeedChooserLayout.WrapTooltipLinesCnv2("炸掉一定区域内的所有僵尸", 100f, W);
        Assert.Equal(new[] { "炸掉一定区域内的所有僵尸" }, cherry);
        Assert.Equal(166f, SeedChooserLayout.TooltipBoxWidth(56f, new[] { 156f }));
        // CN V2 breaks at the ASCII space after the comma once the preceding text reached 100.
        var chomper = SeedChooserLayout.WrapTooltipLinesCnv2("能一口气吞下一只僵尸, 但处于咀嚼状态中十分脆弱", 100f, W);
        Assert.Equal(new[] { "能一口气吞下一只僵尸,", "但处于咀嚼状态中十分脆弱" }, chomper);
        // Same description with a threshold above the width before the comma-space: one line.
        var whole = SeedChooserLayout.WrapTooltipLinesCnv2("能一口气吞下一只僵尸, 但处于咀嚼状态中十分脆弱", 200f, W);
        Assert.Equal(new[] { "能一口气吞下一只僵尸, 但处于咀嚼状态中十分脆弱" }, whole);
        // Forced newline always breaks; following spaces are dropped (CN V2 skips them).
        Assert.Equal(new[] { "ab", "cdef" }, SeedChooserLayout.WrapTooltipLinesCnv2("ab\n  cdef", 100f, _ => 1f));
        // CN V2 compares the width BEFORE adding the space (jge), so unit-width text breaks after
        // 'abcd efgh' at threshold 9; at threshold 10 the space is added and no break occurs.
        Assert.Equal(new[] { "abcd efgh", "ijkl" }, SeedChooserLayout.WrapTooltipLinesCnv2("abcd efgh ijkl", 9f, _ => 1f));
        Assert.Equal(new[] { "abcd efgh ijkl" }, SeedChooserLayout.WrapTooltipLinesCnv2("abcd efgh ijkl", 10f, _ => 1f));
        // No spaces at all: even text wider than the threshold stays on one line.
        Assert.Equal(new[] { "123456789012" }, SeedChooserLayout.WrapTooltipLinesCnv2("123456789012", 10f, _ => 1f));
        // Empty label => no lines.
        Assert.Empty(SeedChooserLayout.WrapTooltipLinesCnv2(string.Empty, 100f, _ => 1f));
    }

    [Fact]
    public void Preview_Zombie_Hit_Rect_Converts_Actor_Origin_And_Camera_To_Screen()
    {
        // Actor.State.X/Y is the raw PlaceAZombie mPosX/mPosY (Actor.Bind Position=State,
        // zombie reanim offset 0,0); GetZombieRect relative to mPos is +36,+0, 42x115.
        var (x, y, width, height) = SeedChooserLayout.PreviewZombieScreenRect(1010f, 378f, 380f);
        Assert.Equal((666f, 378f, 42f, 115f), (x, y, width, height));
        var (x2, y2, width2, height2) = SeedChooserLayout.PreviewZombieScreenRect(1010f, 378f, 0f);
        Assert.Equal((1046f, 378f, 42f, 115f), (x2, y2, width2, height2));
        // The preview camera (380) brings several 890..1068 world zombies into the right strip.
        Assert.True(x >= 0 && x + width <= 800 && y >= 0 && y + height <= 600);
    }

    [Fact]
    public void R100_PreviewZombie_BungeeRectAltitude_MaxYPrecedence_AndTooltipAnchor()
    {
        // R10-DATA-01: source Zombie.cpp:204 default rect(36,0,42x115); BUNGEE :338 rect(-20,22,110x94),
        // GetDrawPos mBodyY=-altitude (Zombie.cpp:6148-6158); CUTSCENE PvzpAnimateCurve sin full range 0..80 at :1389-1396.
        Assert.Equal(20, SeedChooserLayout.PreviewZombieBungeeLegacyIndex);
        Assert.Equal((550f, 72f, 110f, 94f), SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 380f, isBungee: true, altitude: 0f));
        Assert.Equal((550f, 32f, 110f, 94f), SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 380f, isBungee: true, altitude: 40f));
        Assert.Equal((930f, 72f, 110f, 94f), SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 0f, isBungee: true));
        // R101 correction: source sin curve spans 0..80 (counter150=0,50=80), not 0..40.
        Assert.Equal((550f, 62f, 110f, 94f), SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 380f, isBungee: true, altitude: 10f));
        Assert.Equal((550f, -8f, 110f, 94f), SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 380f, isBungee: true, altitude: 80f));
        // At alt0/alt40 world(940,95) is inside the real Bungee rect and outside the old uniform
        // rect (606..648,50..165). The full 0..80 cycle has no permanent y95 clickable band.
        var b0 = SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 380f, true, 0f);
        var b40 = SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 380f, true, 40f);
        Assert.True(560f >= b0.X && 560f < b0.X + b0.Width && 95f >= b0.Y && 95f < b0.Y + b0.Height);
        Assert.True(560f >= b40.X && 560f < b40.X + b40.Width && 95f >= b40.Y && 95f < b40.Y + b40.Height);
        var legacy = SeedChooserLayout.PreviewZombieScreenRect(950f, 50f, 380f);
        Assert.False(560f >= legacy.X && 560f < legacy.X + legacy.Width && 95f >= legacy.Y && 95f < legacy.Y + legacy.Height);
        // Non-Bungee zombies subtract altitude from the top too and keep the source 42x115 rect.
        Assert.Equal((666f, 353f, 42f, 115f), SeedChooserLayout.PreviewZombieScreenRect(1010f, 378f, 380f, false, 25f));
        // Board.cpp:3043-3064 max mY, strict >. Buckethead y62 beats Bungee y50 in either order;
        // equal y keeps the earlier preview spawn. This is independent of child/draw order.
        Assert.True(SeedChooserLayout.PreviewZombieHitIsBetter(62f, 50f, true));
        Assert.False(SeedChooserLayout.PreviewZombieHitIsBetter(50f, 62f, true));
        Assert.False(SeedChooserLayout.PreviewZombieHitIsBetter(50f, 50f, true));
        Assert.True(SeedChooserLayout.PreviewZombieHitIsBetter(50f, 0f, false));
        // R10-DATA-02 Board.cpp:3270-3276 + ToolTipWidget::Draw: center.x=rect.x+width/2+5,
        // BUNGEE top=zombie.mY(50), not rect.bottom-10(156); 100px box => left560@800 / 693@1280.
        var a800 = SeedChooserLayout.PreviewZombieTooltipAnchor(950f, 50f, 380f, true, 0f);
        Assert.Equal((610f, 50f), a800);
        Assert.Equal(560f, a800.CenterX - 100f * 0.5f);
        Assert.Equal((743f, 50f), SeedChooserLayout.PreviewZombieTooltipAnchor(950f, 50f, 247f, true, 40f));
        Assert.Equal(693f, SeedChooserLayout.PreviewZombieTooltipAnchor(950f, 50f, 247f, true, 40f).CenterX - 100f * 0.5f);
        // Ordinary preview tooltip keeps middle.x+5 / bottom-10 with altitude-applied rect.
        Assert.Equal((692f, 483f), SeedChooserLayout.PreviewZombieTooltipAnchor(1010f, 378f, 380f));
        Assert.Equal((692f, 458f), SeedChooserLayout.PreviewZombieTooltipAnchor(1010f, 378f, 380f, false, 25f));
    }

    [Fact]
    public void Chooser_Preview_Camera_Comes_From_Second_Last_Keyframe_And_Pans_After_Confirm()
    {
        var track = new LevelSceneMath.CameraTrack(new[]
        {
            (0, -220f), (1500, -220f), (3500, 380f), (4500, 380f), (6000, 0f),
        }, "easeInOut");
        Assert.Equal(4500, track.ChooserPreviewTick);
        Assert.Equal(380f, track.ChooserPreviewX);
        Assert.Equal(150, track.ChooserPanTicks);
        // Pan-left uses CalcPosition CURVE_EASE_IN_OUT (double smoothstep), 4500..6000.
        Assert.Equal(380f, LevelSceneMath.ChooserPanX(380f, 0f, 0, 150));
        Assert.Equal(190f, LevelSceneMath.ChooserPanX(380f, 0f, 75, 150), 4);
        Assert.Equal(380f - 380f * SeedChooserLayout.EaseInOut(37f / 150f),
            LevelSceneMath.ChooserPanX(380f, 0f, 37, 150), 4);
        Assert.Equal(0f, LevelSceneMath.ChooserPanX(380f, 0f, 150, 150));
        Assert.Equal(0f, LevelSceneMath.ChooserPanX(380f, 0f, 999, 150));
        // Tracks without a hold/pan still report their only keyframe.
        var flat = new LevelSceneMath.CameraTrack(new[] { (0, 0f) }, "easeInOut");
        Assert.Equal((0, 0f, 0), (flat.ChooserPreviewTick, flat.ChooserPreviewX, flat.ChooserPanTicks));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(133f)]
    [InlineData(133.33333f)]
    public void R123_Bottom_Bar_Is_Symmetric_Around_Lets_Rock_And_Never_Overlaps(float half)
    {
        var start = SeedChooserLayout.StartButton;
        var almanac = SeedChooserLayout.AlmanacButton;
        var reselect = SeedChooserLayout.ReselectLastButton;
        var store = SeedChooserLayout.StoreButton;
        // Start keeps its exact retail rect: center (232, 566).
        Assert.Equal(new ChooserRect(154, 545, 156, 42), start);
        Assert.Equal((111, 26), (almanac.Width, almanac.Height));
        Assert.Equal((111, 26), (reselect.Width, reselect.Height));
        // Side buttons sit on Start's row, mirrored around its centre, equal 21 px gaps.
        Assert.True(MathF.Abs(almanac.Center.Y - start.Center.Y) < 0.001f);
        Assert.True(MathF.Abs(reselect.Center.Y - start.Center.Y) < 0.001f);
        Assert.True(MathF.Abs((almanac.Center.X + reselect.Center.X) * 0.5f - start.Center.X) < 0.001f);
        Assert.Equal(21, start.X - almanac.Right);
        Assert.Equal(21, reselect.X - start.Right);
        // The StoreButton stays at its untouched retail rect; it is not shifted with the bar.
        Assert.Equal(new ChooserRect(680, 572, 111, 26), store);
        // Reselect uses the original 25-tick flight and a 10-tick (100 ms) stagger.
        Assert.Equal(25, SeedChooserLayout.FlightTicks);
        Assert.Equal(10, SeedChooserLayout.ReselectStaggerTicks);
        // 4:3 (half=0) and 16:9 (half=133.33 in the 1066.67x600 logical span): the whole
        // bottom bar is inside the visible span and its buttons never intersect each other,
        // the Imitater or its add-on. They also clear the 6-row grid's last row (bottom 543).
        (string Name, float X, float Y, float W, float H) Shift(string name, ChooserRect r) =>
            (name, r.X - half, r.Y, r.Width, r.Height);
        var rects = new[]
        {
            Shift("start", start), Shift("almanac", almanac), Shift("reselect", reselect),
            Shift("store", store), Shift("imitater", SeedChooserLayout.ImitaterButton),
        };
        for (var i = 0; i < rects.Length; i++)
        {
            var r = rects[i];
            Assert.True(r.X >= -half - 0.01f && r.X + r.W <= 800f + half + 0.01f &&
                        r.Y >= 0f && r.Y + r.H <= 600f + 0.01f, $"{r.Name} outside visible span half={half}");
            for (var j = i + 1; j < rects.Length; j++)
            {
                var o = rects[j];
                var intersects = r.X < o.X + o.W && o.X < r.X + r.W && r.Y < o.Y + o.H && o.Y < r.Y + r.H;
                Assert.False(intersects, $"{r.Name} overlaps {o.Name} at half={half}");
            }
        }
        Assert.True(543f < almanac.Y && 543f < reselect.Y, "bottom bar must clear the 6-row grid bottom");
        // Mouse hit boxes are the drawn rects: half-open Contains (centre inside, top/left
        // edge inside, right/bottom edge and 1px outside excluded).
        foreach (var r in new[] { start, almanac, reselect, store })
        {
            Assert.True(r.Contains(r.Center.X, r.Center.Y));
            Assert.True(r.Contains(r.X, r.Y));
            Assert.False(r.Contains(r.X - 0.01f, r.Center.Y));
            Assert.False(r.Contains(r.Right, r.Center.Y));
            Assert.False(r.Contains(r.Center.X, r.Bottom));
            Assert.True(r.Contains(r.Right - 0.01f, r.Bottom - 0.01f));
        }
    }
}
