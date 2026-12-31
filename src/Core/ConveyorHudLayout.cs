using System;

namespace PVZGodotZP.Core;

/// <summary>
/// Conveyor seed bank HUD geometry / state math (retail 1.0.0.1051 SeedBank::Draw conveyor
/// branch, SeedPacket.cpp L932-996, AddSeed/RemoveSeed L1021-1083, UpdateConveyorBelt
/// L1150-1166; cross-checked against PvZ-Portable). Pure data shared by the Godot HUD and
/// the Core tests; nothing here depends on a level id.
///   - backdrop IMAGE_CONVEYORBELT_BACKDROP (516x86) at (83, 0);
///   - belt cel IMAGE_CONVEYORBELT (502x16, 6 rows) at (90, 63), cel = counter/4 % 6;
///   - SetClipRect(90, 0, 501, BOARD_HEIGHT=600) before drawing ALL packets, so a packet is
///     clipped pixel-by-pixel at x=591 instead of being skipped until fully inside;
///   - packet i is the standard 50x70 SeedPacket at (91 + 50*i + offsetX, 8 + bankY);
///   - GetSeedPacketPositionX(i)=91+50*i and RemoveSeed gives a following packet
///     offsetX = nextOffsetX + SEED_PACKET_WIDTH + 1 (51) at index-1. Because slots are
///     50 px apart, the on-screen result is oldX+1 at the instant of removal (no removal
///     tween); the next UpdateConveyorBelt ticks then slide it left 1 px every 4 ticks.
/// </summary>
public static class ConveyorHudLayout
{
    // SeedBank::Draw conveyor branch (L949-953).
    public const int BackdropX = 83;
    public const int BackdropY = 0;
    public const int BackdropWidth = 516;
    public const int BackdropHeight = 86;
    public const int BeltX = 90;
    public const int BeltY = 63;
    public const int BeltWidth = 502;
    public const int BeltCelHeight = 16;
    public const int BeltCelCount = 6;
    public const int BeltTicksPerFrame = 4;
    public const int BoardHeight = 600;

    // g->SetClipRect(90, 0, 501, BOARD_HEIGHT); ClearClipRect() after the packet loop.
    public const float ClipX = 90f;
    public const float ClipY = 0f;
    public const float ClipWidth = 501f;
    public const float ClipHeight = BoardHeight;
    public static readonly ConveyorHudRect ClipRect = new(ClipX, ClipY, ClipWidth, ClipHeight);

    // Board::GetSeedPacketPositionX(i) for a conveyor bank: i*50+91; packet mY = 8.
    public const float PacketOriginX = 91f;
    public const float PacketOriginY = 8f;
    public const float PacketSpacingX = 50f;
    public const float PacketWidth = SeedPacketLayout.Width;
    public const float PacketHeight = SeedPacketLayout.Height;

    // SeedBank::AddSeed / RemoveSeed: entry 515-51*n; removal nextOffset+SEED_PACKET_WIDTH+1.
    public const float EntryOffsetX = 515f;
    public const float RemovalOffsetX = SeedPacketLayout.Width + 1f;
    /// <summary>AddSeed: a late packet is forced to prev.offset + 40 when 515-51n is behind it.</summary>
    public const float CrowdedEntrySpacingX = 40f;
    /// <summary>UpdateConveyorBelt: CONVEYOR_SPEED=4 ticks per pixel (25 px/s).</summary>
    public const int SlideTicksPerPixel = 4;

    /// <summary>SeedBank::UpdateConveyorBelt: mConveyorBeltCounter++ then /4 % 6 drives the cel.</summary>
    public static int BeltFrameFor(int beltCounter) =>
        beltCounter <= 0 ? 0 : (beltCounter / BeltTicksPerFrame) % BeltCelCount;

    /// <summary>Screen-space top-left of conveyor packet <paramref name="slot"/>.</summary>
    public static float PacketLeft(int slot, float offsetX) => PacketOriginX + PacketSpacingX * slot + offsetX;
    public static float PacketTop(float bankOffsetY) => PacketOriginY + bankOffsetY;

    public static ConveyorHudRect PacketRect(int slot, float offsetX, float bankOffsetY) =>
        new(PacketLeft(slot, offsetX), PacketTop(bankOffsetY), PacketWidth, PacketHeight);

    /// <summary>Intersection with ClipRect(90,0,501,600): the exact visible part of a packet.</summary>
    public static ConveyorHudRect VisiblePart(ConveyorHudRect packet) =>
        ConveyorHudRect.Intersect(packet, ClipRect);

    public static ConveyorHudRect VisiblePart(int slot, float offsetX, float bankOffsetY) =>
        VisiblePart(PacketRect(slot, offsetX, bankOffsetY));

    /// <summary>
    /// SeedPacket::Draw inputs for a conveyor packet (SeedPacket.cpp L642-685): aDrawCost=false,
    /// aGrayness=255 while playing (free, never refreshing), and Deactivate() on pick-up sets
    /// mActive=false / mRefreshTime=0 so percentDark=1.0. DarkHeight(1.0)=70 rows recoloured
    /// RGB(64,64,64) over a base colorized at 128; cancel simply passes selected=false again
    /// (instant Activate, no tween).
    /// </summary>
    public static SeedPacketStyle PacketStyle(bool selected) =>
        SeedPacketPresentation.BattleStyle(inBattle: true, sun: 0, displayCost: 0, selected: selected,
            remainingCooldownTicks: 0, rechargeTicks: 0, drawCost: false);

    /// <summary>RemoveSeed: the packet copied from the next slot gets offsetX = next + 51.</summary>
    public static float OffsetAfterRemoval(float nextPacketOffsetX) =>
        nextPacketOffsetX + RemovalOffsetX;

    /// <summary>
    /// Screen-space left edge of a surviving packet at old slot <paramref name="oldSlot"/>
    /// (oldSlot &gt; removedSlot) immediately after RemoveSeed: new index oldSlot-1 and
    /// offset nextOffset+51. (Equals PacketLeft(oldSlot, nextOffset) + 1 for the source constants.)
    /// </summary>
    public static float ShiftedPacketLeftAfterRemoval(int oldSlot, float nextOffsetX) =>
        PacketLeft(oldSlot - 1, OffsetAfterRemoval(nextOffsetX));
}

/// <summary>Godot-independent float pixel rectangle for the conveyor HUD (clip math).</summary>
public readonly record struct ConveyorHudRect(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public bool IsEmpty => !(Width > 0f) || !(Height > 0f);
    public bool Contains(float px, float py) => !IsEmpty && px >= X && px < Right && py >= Y && py < Bottom;

    public static ConveyorHudRect Intersect(ConveyorHudRect a, ConveyorHudRect b)
    {
        var left = MathF.Max(a.X, b.X);
        var top = MathF.Max(a.Y, b.Y);
        var right = MathF.Min(a.Right, b.Right);
        var bottom = MathF.Min(a.Bottom, b.Bottom);
        return right > left && bottom > top ? new ConveyorHudRect(left, top, right - left, bottom - top) : default;
    }
}
