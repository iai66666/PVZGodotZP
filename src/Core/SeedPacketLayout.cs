using System;
using System.Globalization;

namespace PVZGodotZP.Core;

/// <summary>
/// Original <c>DrawSeedPacket</c> / <c>SeedPacket::Draw</c> layout and state math
/// (SeedPacket.cpp L214-687, 1.0.0.1051). Everything here is pure math so the runtime
/// compositor and tests share one definition of where the plant, price and darkening go.
/// The baked 50x70 CN packet PNGs are not part of this math.
/// </summary>
public static class SeedPacketLayout
{
    public const int Width = 50;
    public const int Height = 70;

    // seeds.png: 9 cels of 50x70; cel 2 is the normal day packet (green field, sun badge).
    public const int NormalDayPacketCel = 2;
    public const int UpgradePacketCel = 1;
    public const int ImitaterPacketCel = 0;
    public const int SeedsCelCount = 9;
    public const int SeedsCelWidth = 50;
    public const int SeedsCelHeight = 70;

    /// <summary>SeedPacket.cpp:308-316 packet background cel (IMAGE_SEEDS): Imitater 0,
    /// Plant::IsUpgrade ? 1 : 2. The per-plant answer lives in plants.json's packetBackgroundCel</summary>
    public static int PacketBackgroundCel(bool isImitater, bool isUpgrade) =>
        isImitater ? ImitaterPacketCel : isUpgrade ? UpgradePacketCel : NormalDayPacketCel;

    // ReanimatorCache cached plant frame: 120x120, reanim origin at (20,20).
    public const int CachedFrameSize = 120;
    public const float CachedFramePadding = 20f;

    // SeedPacket::DrawSeed: aScale=0.5, aOffsetX=5, aOffsetY=8 → g.scale*(aOffsetY+1).
    public const float PlantScale = 0.5f;
    public const float PlantOffsetX = 5f;
    public const float PlantOffsetY = 9f;

    // SeedPacketDrawSeed: cached frame top-left in card-local pixels (x-5, y-1).
    public const float PlantFrameOriginX = PlantOffsetX - CachedFramePadding * PlantScale;
    public const float PlantFrameOriginY = PlantOffsetY - CachedFramePadding * PlantScale;
    public const float PlantFrameScreenWidth = CachedFrameSize * PlantScale;
    public const float PlantFrameScreenHeight = CachedFrameSize * PlantScale;

    // Pico129 price: aTextOffsetX = 32 - StringWidth(cost); aTextOffsetY = ascent + 54.
    // The original descriptor's ascent is 10 (lineHeight 12 is not the ascent), so the
    // packet-local price baseline is 10 + 54 = 64 px below the card top (y=8 -> 72).
    public const float CostAscent = 10f;
    public const float CostRight = 32f;
    public const float CostBaselineOffset = 54f;
    // v1.1.8 v118-fonts: CN_V2 (汉化第二版) replaces the 1051 PICO129 packet price with the
    // gdi42 font1 face (cn12 glyphs, cell_w = xadvance-1 advance steps) and the CN_V2
    // data/Pico129.txt LayerSetAscent 12 baseline. Local CN_V2 references: Almanac grid
    // "100" ink y=150..157 for card y=92 => baseline 158 = y + (12 + 54); bank "200" ink
    // y=66..73 for card y=8 => 74; right anchor stays 32 with cell_w widths (origin 40 for
    // card x=26, 14 for card x=88). EN keeps PICO129 ascent 10 (CostAscent above).
    public const float CnCostAscent = 12f;

    // Darkening pass: FloatRoundToInt(68 * percentDark) + 2, clipped to the packet.
    public const float DarkScanlineSlope = 68f;
    public const float DarkScanlineBias = 2f;
    public const int DarkRGB = 64;
    public const int UnaffordableGrayness = 128;
    public const int FullGrayness = 255;
    // DrawSeedPacket base colorize before the dark clip: when the packet is not already
    // grayed (grayness == 255) but percentDark > 0, the original sets Color(128, 128, 128)
    // for the whole packet (background + cached plant) before the RGB 64 clipped redraw.
    public const int CooldownBaseGrayness = 128;

    public static string CostText(int cost) => cost.ToString(CultureInfo.InvariantCulture);

    /// <summary>v1.3.0 v130-price-display: 1051 SeedPacket.cpp 537-554 DrawSeedPacket cost text.
    /// withPlusSuffix=true appends the literal "+" of the accelerated-pricing non-current-cost
    /// form ("250+"): used by theUseCurrentCost=false callers (chooser/imitater dialog/award/
    /// almanac with a board) when PlantUsesAcceleratedPricing(aSeedType) holds. The battle seed
    /// bank (theUseCurrentCost=true) always shows the current numeric cost without a suffix.</summary>
    public static string CostText(int cost, bool withPlusSuffix) =>
        withPlusSuffix ? cost.ToString(CultureInfo.InvariantCulture) + "+" : cost.ToString(CultureInfo.InvariantCulture);

    /// <summary>Pico129 draw origin x = x + 32 - StringWidth(cost) at the given graphics scale.</summary>
    public static float CostOriginX(float packetX, float stringWidth, float scale = 1f) =>
        packetX + (CostRight - stringWidth) * scale;

    /// <summary>Pico129 baseline y = y + (ascent + 54) * scale; the runtime passes the native CostAscent.</summary>
    public static float CostBaselineY(float packetY, float ascent, float scale = 1f) =>
        packetY + (ascent + CostBaselineOffset) * scale;

    /// <summary>Remaining cooldown / recharge → percentDark of SeedPacket::Draw.</summary>
    public static float CooldownPercentDark(int remainingCooldownTicks, int rechargeTicks)
    {
        if (remainingCooldownTicks <= 0 || rechargeTicks <= 0)
            return 0f;
        return Math.Clamp(remainingCooldownTicks / (float)rechargeTicks, 0f, 1f);
    }

    /// <summary>
    /// SeedPacket::Draw: a selected packet is Deactivate()d (mRefreshTime = 0) so the
    /// whole packet is darkened (percentDark = 1.0). Otherwise cooldown/recharge.
    /// </summary>
    public static float PercentDark(bool selected, int remainingCooldownTicks, int rechargeTicks) =>
        selected ? 1f : CooldownPercentDark(remainingCooldownTicks, rechargeTicks);

    /// <summary>
    /// Height of the dark overlay in 1x packet pixels: FloatRoundToInt(68*percentDark)+2,
    /// clamped to 70. percentDark &lt;= 0 means no darkening pass at all (0 px).
    /// </summary>
    public static float DarkHeight(float percentDark)
    {
        if (percentDark <= 0f)
            return 0f;
        var clamped = Math.Min(percentDark, 1f);
        var rounded = (float)Math.Floor(DarkScanlineSlope * clamped + 0.5f);
        return Math.Clamp(rounded + DarkScanlineBias, 0f, Height);
    }

    /// <summary>SeedPacket::Draw grayscale: 128 when the sun cannot pay for a visible cost.</summary>
    public static int Grayness(bool canAfford, bool drawCost) =>
        !canAfford && drawCost ? UnaffordableGrayness : FullGrayness;

    /// <summary>
    /// DrawSeedPacket L274-283 colorize before the top dark clip. A non-255 grayness wins
    /// (unaffordable / planting requirements = 128, cutscene = mCutSceneDarken); otherwise
    /// any positive percentDark (cooldown, selected Deactivate) colorizes the whole packet
    /// base to RGB 128. The clipped pass afterwards always uses DarkRGB (64).
    /// </summary>
    public static int BaseGrayness(int grayness, float percentDark) =>
        grayness != FullGrayness ? grayness : percentDark > 0f ? CooldownBaseGrayness : FullGrayness;

    /// <summary>
    /// SeedPacket::Draw style inputs for one packet. Before battle (seed bank sliding in)
    /// affordability is not applied, matching the previous runtime HUD behaviour.
    /// </summary>
    public static SeedPacketStyle ResolveStyle(bool inBattle, int sun, int cost, bool selected,
        int remainingCooldownTicks, int rechargeTicks, bool drawCost = true)
    {
        var affordable = !inBattle || cost <= 0 || sun >= cost;
        return new SeedPacketStyle(
            PercentDark(selected, remainingCooldownTicks, rechargeTicks),
            Grayness(affordable, drawCost),
            drawCost);
    }
}

/// <summary>Inputs to the runtime DrawSeedPacket composition (mirrors the source arguments).</summary>
public readonly record struct SeedPacketStyle(float PercentDark, int Grayness, bool DrawCost)
{
    /// <summary>Whole-packet colorize before the clipped RGB-64 cooldown pass.</summary>
    public int BaseGrayness => SeedPacketLayout.BaseGrayness(Grayness, PercentDark);
    public static SeedPacketStyle Normal => new(0f, SeedPacketLayout.FullGrayness, true);
}
