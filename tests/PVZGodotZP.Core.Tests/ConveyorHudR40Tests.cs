using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r40 conveyor HUD contracts (source-r40-ui §4; retail 1.0.0.1051 SeedBank::Draw,
/// SeedPacket::Draw/MouseDown, SeedBank::AddSeed/RemoveSeed/UpdateConveyorBelt).
/// </summary>
public class ConveyorHudR40Tests
{
    [Fact]
    public void Layout_MatchesRetailConveyorBank()
    {
        Assert.Equal((83, 0, 516, 86), (ConveyorHudLayout.BackdropX, ConveyorHudLayout.BackdropY,
            ConveyorHudLayout.BackdropWidth, ConveyorHudLayout.BackdropHeight));
        Assert.Equal((90, 63, 502, 16, 6, 4), (ConveyorHudLayout.BeltX, ConveyorHudLayout.BeltY,
            ConveyorHudLayout.BeltWidth, ConveyorHudLayout.BeltCelHeight,
            ConveyorHudLayout.BeltCelCount, ConveyorHudLayout.BeltTicksPerFrame));
        Assert.Equal(new ConveyorHudRect(90f, 0f, 501f, 600f), ConveyorHudLayout.ClipRect);
        Assert.Equal(new ConveyorHudRect(91f, 8f, 50f, 70f), ConveyorHudLayout.PacketRect(0, 0f, 0f));
        Assert.Equal(new ConveyorHudRect(141f, 8f, 50f, 70f), ConveyorHudLayout.PacketRect(1, 0f, 0f));
        Assert.Equal(new ConveyorHudRect(541f, 8f, 50f, 70f), ConveyorHudLayout.PacketRect(9, 0f, 0f));
        Assert.Equal(new ConveyorHudRect(91f + 50f * 3 + 123f, 8f - 12f, 50f, 70f),
            ConveyorHudLayout.PacketRect(3, 123f, -12f));
    }

    [Fact]
    public void BeltFrame_CyclesSixRowsAtFourTicksEach()
    {
        for (var counter = 0; counter < 100; counter++)
            Assert.Equal((counter / 4) % 6, ConveyorHudLayout.BeltFrameFor(counter));
        Assert.Equal(0, ConveyorHudLayout.BeltFrameFor(0));
        Assert.Equal(0, ConveyorHudLayout.BeltFrameFor(3));
        Assert.Equal(1, ConveyorHudLayout.BeltFrameFor(4));
        Assert.Equal(5, ConveyorHudLayout.BeltFrameFor(23));
        Assert.Equal(0, ConveyorHudLayout.BeltFrameFor(24));
        Assert.Equal(6, Enumerable.Range(0, 24).Select(ConveyorHudLayout.BeltFrameFor).Distinct().Count());
    }

    [Fact]
    public void EnteringPacket_IsPixelClippedAtRightEdge_NotSkipped()
    {
        // packet left = 91 + offset; clip right edge = 90 + 501 = 591.
        (float Offset, float VisibleWidth)[] cases =
        {
            (515f, 0f),  // x=606, still entirely outside
            (500f, 0f),  // x=591, right at the clipped edge
            (499f, 1f),  // x=590, first pixel appears
            (490f, 10f),
            (480f, 20f),
            (465f, 35f),
            (451f, 49f), // one pixel still clipped (old code hid this whole packet)
            (450f, 50f), // x=541 → right=591, fully inside
            (0f, 50f),
        };
        foreach (var (offset, width) in cases)
        {
            var visible = ConveyorHudLayout.VisiblePart(0, offset, 0f);
            Assert.Equal(width, visible.Width);
            Assert.Equal(width, MathF.Min(50f, MathF.Max(0f, 591f - (91f + offset))));
            if (width > 0f)
            {
                // Only packets crossing x=591 have their right edge clipped; a packet fully
                // inside keeps its own 50 px right edge (e.g. slot 0 at rest: 91..141).
                Assert.Equal(offset > 450f ? 591f : 91f + offset + 50f, visible.Right);
                Assert.Equal(8f, visible.Y);
                Assert.Equal(70f, visible.Height);
            }
            else
            {
                Assert.True(visible.IsEmpty);
            }
        }
        Assert.Equal(50f, ConveyorHudLayout.VisiblePart(0, 0f, 0f).Width);
        Assert.Equal(50f, ConveyorHudLayout.VisiblePart(9, 0f, 0f).Width);
        Assert.Equal(591f, ConveyorHudLayout.VisiblePart(9, 0f, 0f).Right);
    }

    [Fact]
    public void ClipRect_CropsLeftAndVerticalBoundsToo()
    {
        var clipped = ConveyorHudRect.Intersect(new ConveyorHudRect(-20f, -80f, 150f, 200f), ConveyorHudLayout.ClipRect);
        Assert.Equal(new ConveyorHudRect(90f, 0f, 40f, 120f), clipped);
        // Bank slide-in: packets carry bankOffsetY in screen space; the screen clip y=0..600 crops the top.
        Assert.Equal(28f, ConveyorHudLayout.VisiblePart(0, 0f, -50f).Height);
        Assert.Equal(0f, ConveyorHudLayout.VisiblePart(0, 0f, -50f).Y);
        Assert.Equal(0f, ConveyorHudLayout.VisiblePart(0, 0f, -78f).Height);
        Assert.True(ConveyorHudLayout.VisiblePart(0, 0f, -78f).IsEmpty);
        Assert.Equal(70f, ConveyorHudLayout.VisiblePart(0, 0f, 0f).Height);
    }

    [Fact]
    public void SelectedConveyorPacket_IsFullyDarkenedAt70RowsRgb64()
    {
        var bright = ConveyorHudLayout.PacketStyle(selected: false);
        Assert.False(bright.DrawCost);
        Assert.Equal(0f, bright.PercentDark);
        Assert.Equal(SeedPacketLayout.FullGrayness, bright.Grayness);
        Assert.Equal(0f, SeedPacketLayout.DarkHeight(bright.PercentDark));
        Assert.Equal(SeedPacketLayout.FullGrayness, bright.BaseGrayness);

        var dark = ConveyorHudLayout.PacketStyle(selected: true);
        Assert.False(dark.DrawCost); // conveyor never draws a price
        Assert.Equal(1f, dark.PercentDark); // Deactivate() + mRefreshTime=0
        Assert.Equal(SeedPacketLayout.FullGrayness, dark.Grayness); // no sun/recharge graying
        Assert.Equal(70f, SeedPacketLayout.DarkHeight(dark.PercentDark)); // FloatRoundToInt(68*1)+2
        Assert.Equal(SeedPacketLayout.Width + 20, SeedPacketLayout.DarkHeight(dark.PercentDark));
        Assert.Equal(128, dark.BaseGrayness); // base colorize before the clipped RGB64 redraw
        Assert.Equal(64, SeedPacketLayout.DarkRGB);
    }

    [Fact]
    public void SelectedConveyorPacket_SharesStandardBankFullDarkPass()
    {
        var conveyorDark = ConveyorHudLayout.PacketStyle(selected: true);
        var standardDark = SeedPacketLayout.ResolveStyle(inBattle: true, sun: 25, cost: 100, selected: true,
            remainingCooldownTicks: 0, rechargeTicks: 750, drawCost: true);
        Assert.Equal(1f, standardDark.PercentDark);
        Assert.Equal(SeedPacketLayout.BaseGrayness(standardDark.Grayness, standardDark.PercentDark),
            conveyorDark.BaseGrayness);
        Assert.Equal(SeedPacketLayout.DarkHeight(standardDark.PercentDark),
            SeedPacketLayout.DarkHeight(conveyorDark.PercentDark));
        Assert.Equal(SeedPacketLayout.DarkHeight(1f), SeedPacketLayout.DarkHeight(conveyorDark.PercentDark));
    }

    [Fact]
    public void Cancel_IsImmediateBrightAgain_NoTweenState()
    {
        var selected = ConveyorHudLayout.PacketStyle(selected: true);
        var cancelled = ConveyorHudLayout.PacketStyle(selected: false);
        Assert.Equal(1f, selected.PercentDark);
        Assert.Equal(0f, cancelled.PercentDark);
        Assert.Equal(0f, SeedPacketLayout.DarkHeight(cancelled.PercentDark));
        Assert.Equal(SeedPacketLayout.FullGrayness, cancelled.BaseGrayness);
        // The style is a pure function of the selection flag: the very next draw is bright.
        Assert.Equal(selected, ConveyorHudLayout.PacketStyle(true));
        Assert.Equal(cancelled, ConveyorHudLayout.PacketStyle(false));
        Assert.Equal(new SeedPacketStyle(0f, 255, false), cancelled);
        Assert.Equal(new SeedPacketStyle(1f, 255, false), selected);
    }

    [Fact]
    public void RemoveSeed_Adds51OffsetAtDecrementedIndex_ThenSlidesLeft()
    {
        Assert.Equal(51f, ConveyorHudLayout.RemovalOffsetX);
        Assert.Equal(51f, ConveyorHudLayout.OffsetAfterRemoval(0f));
        Assert.Equal(77f, ConveyorHudLayout.OffsetAfterRemoval(26f));

        // Use slot 1 while all cards rest at offset 0. The packet that was at slot 2 moves to
        // index 1 with offset 51: no jump left, +1 px as in retail (slots 50 apart, +51 offset).
        var before = ConveyorHudLayout.PacketLeft(2, 0f);
        Assert.Equal(191f, before);
        var after = ConveyorHudLayout.ShiftedPacketLeftAfterRemoval(2, 0f);
        Assert.Equal(before + 1f, after);
        Assert.Equal(192f, after);
        // The independent per-packet slide (offset-1 every 4 ticks) brings it to the new rest slot.
        var slid = after;
        for (var px = 0; px < 51; px++)
            slid = ConveyorHudLayout.PacketLeft(1, ConveyorHudLayout.OffsetAfterRemoval(0f) - (px + 1));
        Assert.Equal(141f, slid);
        Assert.Equal(ConveyorHudLayout.PacketLeft(1, 0f), slid);
        Assert.Equal(ConveyorHudLayout.PacketLeft(2, 0f) - 50f, slid);
    }

    [Fact]
    public void AddSeedEntryOffsets_Are515Minus51N_AndEmbeddedLevelsUseSameSpacing()
    {
        for (var n = 0; n < 10; n++)
            Assert.Equal(515f - 51f * n, ConveyorHudLayout.EntryOffsetX - ConveyorHudLayout.RemovalOffsetX * n);
        Assert.Equal(56f, 515f - 51f * 9);

        var data = GameDataLoader.LoadEmbedded();
        foreach (var index in new[] { 5, 10 })
        {
            var conveyor = data.GetLevel(index).Definition.Conveyor;
            Assert.NotNull(conveyor);
            Assert.True(conveyor!.Enabled);
            Assert.True(conveyor.Free);
            Assert.Equal(10, conveyor.SlotCapacity);
            Assert.Equal((double)ConveyorHudLayout.EntryOffsetX, conveyor.EntryOffsetX);
            Assert.Equal((double)ConveyorHudLayout.RemovalOffsetX, conveyor.SpacingPx);
            Assert.Equal(ConveyorHudLayout.SlideTicksPerPixel, conveyor.SlideTicksPerPixel);
        }
    }
}
