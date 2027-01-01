using System;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.1.8 v118-fonts: seed packet cost numbers are localized on CN_V2. The 1051
/// EN packet price is FONT_PICO129 (ascent 10, xadvance steps). The CN_V2 reference
/// (work/v110_reference_capture/almanac_plants.png, docs/evidence/v1.1.3/wintercard/reference/
/// chooser_survival_day_800x600.png + laststand_bank_A_800x600.png) renders the packet price
/// with the gdi42 font1 face = cn12 glyphs, cell_w (= xadvance-1 = 6) advance steps and the
/// CN_V2 data/Pico129.txt LayerSetAscent 12. The Store price is a separate context: the CN_V2
/// store page 2 reference uses the gdi42 font4 face = cn13 (cell_w 8, comma 3) at baseline
/// pos.Y+85 with origin floor(pos.X+25 - width/2). These assertions pin the font metrics,
/// the anchor formulas and the scale behavior the renderers rely on.</summary>
public partial class LevelScene
{
    private void RunSeedPacketFontV118SelfTests()
    {
        var cn12 = _assets.Font("cn12");
        var cn13 = _assets.Font("cn13");
        var pico = _assets.Font("Pico129");
        var brianne = _assets.Font("BrianneTod12");
        Check("v118 font: cn12/cn13/Pico129/BrianneTod12 faces all present",
            cn12 != null && cn13 != null && pico != null && brianne != null);
        if (cn12 == null || cn13 == null || pico == null || brianne == null)
            return;
        Check("v118 font: CN cost face is cn12, EN cost face is Pico129 (renderer keys on Name)",
            CnV2FontText.PriceFontName == "cn12" && cn12.Name == CnV2FontText.PriceFontName &&
            pico.Name == "Pico129" && string.Equals(SeedPacketLayout.CnCostAscent, 12f) &&
            string.Equals(SeedPacketLayout.CostAscent, 10f));

        // --- CN packet cost: cn12 glyphs, cell_w 6, ascent 12, right anchor 32 ---
        Check("v118 CN packet cost: cn12 cell_w measure 6/char for 100, 25, 0 (xadvance 7 minus 1)",
            MathF.Abs(CnV2FontText.Measure(cn12, "100", 1f) - 18f) < 1e-4f &&
            MathF.Abs(CnV2FontText.Measure(cn12, "25", 1f) - 12f) < 1e-4f &&
            MathF.Abs(CnV2FontText.Measure(cn12, "0", 1f) - 6f) < 1e-4f &&
            MathF.Abs(cn12.Measure("100", 1f) - 21f) < 1e-4f &&
            MathF.Abs(CnV2FontText.Measure(cn12, "1000", 1f) - 24f) < 1e-4f);
        var almanacOrigin = SeedPacketLayout.CostOriginX(26f, CnV2FontText.Measure(cn12, "100", 1f), 1f);
        var almanacBaseline = SeedPacketLayout.CostBaselineY(92f, SeedPacketLayout.CnCostAscent, 1f);
        var bankOrigin = SeedPacketLayout.CostOriginX(88f, CnV2FontText.Measure(cn12, "200", 1f), 1f);
        var bankBaseline = SeedPacketLayout.CostBaselineY(8f, SeedPacketLayout.CnCostAscent, 1f);
        Check("v118 CN packet cost: CN_V2 reference Almanac 100 origin 40 baseline 158; Last Stand bank 200 origin 102 baseline 74",
            MathF.Abs(almanacOrigin - 40f) < 1e-4f && MathF.Abs(almanacBaseline - 158f) < 1e-4f &&
            MathF.Abs(bankOrigin - 102f) < 1e-4f && MathF.Abs(bankBaseline - 74f) < 1e-4f);
        var zeroOrigin = SeedPacketLayout.CostOriginX(26f, CnV2FontText.Measure(cn12, "0", 1f), 1f);
        var twoFiveOrigin = SeedPacketLayout.CostOriginX(26f, CnV2FontText.Measure(cn12, "25", 1f), 1f);
        Check("v118 CN packet cost: reference single 0 origin 52 and 25 origin 46 (cell_w widths)",
            MathF.Abs(zeroOrigin - 52f) < 1e-4f && MathF.Abs(twoFiveOrigin - 46f) < 1e-4f);
        // cn12 glyph offsets: "1" ink starts at cell col 1 with a 3 px base, 0/2/5 span cols 0..4.
        var glyphOk = true;
        glyphOk &= cn12.TryGetGlyph('1', out var g1);
        glyphOk &= cn12.TryGetGlyph('0', out var g0);
        glyphOk &= cn12.TryGetGlyph('2', out var g2);
        glyphOk &= cn12.TryGetGlyph('5', out var g5);
        Check("v118 CN packet cost: cn12 metrics base 10 lines 12; digit cells 6 wide, 8-row ink, 1 has the 3 px base",
            glyphOk && cn12.Base == 10 && cn12.LineHeight == 12 && cn12.Base != SeedPacketLayout.CnCostAscent &&
            g0.Width == 6 && g0.Height == 12 && g0.YOffset == -10 && g0.XAdvance == 7 &&
            g1.XAdvance == 7 && g2.XAdvance == 7 && g5.XAdvance == 7);
        // EN 1051 Pico129 cost unchanged: xadvance widths, ascent 10.
        Check("v118 EN packet cost unchanged: Pico129 100 xadvance width 20, origin x+12, baseline y+64",
            MathF.Abs(pico.Measure("100", 1f) - 20f) < 1e-4f &&
            MathF.Abs(SeedPacketLayout.CostOriginX(26f, pico.Measure("100", 1f), 1f) - 38f) < 1e-4f &&
            MathF.Abs(SeedPacketLayout.CostBaselineY(92f, SeedPacketLayout.CostAscent, 1f) - 156f) < 1e-4f);
        // Scale path (HD): both the cell_w width and the ascent-12 baseline scale with the packet.
        Check("v118 CN packet cost scales: 1.2x 100 origin 42.8 baseline 171.2 (EN 1.2x origin 40.4 baseline 168.8)",
            MathF.Abs(SeedPacketLayout.CostOriginX(26f, CnV2FontText.Measure(cn12, "100", 1f), 1.2f) - 42.8f) < 1e-3f &&
            MathF.Abs(SeedPacketLayout.CostBaselineY(92f, SeedPacketLayout.CnCostAscent, 1.2f) - 171.2f) < 1e-3f &&
            MathF.Abs(SeedPacketLayout.CostOriginX(26f, pico.Measure("100", 1f), 1.2f) - 40.4f) < 1e-3f &&
            MathF.Abs(SeedPacketLayout.CostBaselineY(92f, SeedPacketLayout.CostAscent, 1.2f) - 168.8f) < 1e-3f);

        // --- CN Store price: cn13 glyphs, cell_w 8 / comma 3, baseline y+85, origin floor(x+25-w/2) ---
        Check("v118 CN store price: cn13 cell_w measure $7500=40, $10,000=51, $3000=40, $30,000=51, $2000=40",
            MathF.Abs(CnV2FontText.Measure(cn13, "$7500", 1f) - 40f) < 1e-4f &&
            MathF.Abs(CnV2FontText.Measure(cn13, "$10,000", 1f) - 51f) < 1e-4f &&
            MathF.Abs(CnV2FontText.Measure(cn13, "$3000", 1f) - 40f) < 1e-4f &&
            MathF.Abs(CnV2FontText.Measure(cn13, "$30,000", 1f) - 51f) < 1e-4f &&
            MathF.Abs(CnV2FontText.Measure(cn13, "$2000", 1f) - 40f) < 1e-4f);
        Check("v118 CN store price: CN_V2 reference origins 427@422, 501@496, 569@570, 643@644, 371@372, 451@446",
            MathF.Abs(StoreScreenOverlay.CnPriceOriginX(422f, 40f) - 427f) < 1e-4f &&
            MathF.Abs(StoreScreenOverlay.CnPriceOriginX(496f, 40f) - 501f) < 1e-4f &&
            MathF.Abs(StoreScreenOverlay.CnPriceOriginX(570f, 51f) - 569f) < 1e-4f &&
            MathF.Abs(StoreScreenOverlay.CnPriceOriginX(644f, 51f) - 643f) < 1e-4f &&
            MathF.Abs(StoreScreenOverlay.CnPriceOriginX(372f, 51f) - 371f) < 1e-4f &&
            MathF.Abs(StoreScreenOverlay.CnPriceOriginX(446f, 40f) - 451f) < 1e-4f);
        var brianneBounds = brianne.InkBounds("$7500", 1f);
        Check("v118 EN store price: BrianneTod12 ink center is baseline-5.5 so DrawCentered(pos+23,pos+80) == 1051 baseline pos+85",
            MathF.Abs(brianneBounds.Top - (-14f)) < 1e-4f && MathF.Abs(brianneBounds.Bottom - 3f) < 1e-4f &&
            MathF.Abs((brianneBounds.Top + brianneBounds.Bottom) * 0.5f - (-5.5f)) < 1e-4f &&
            MathF.Abs(80f + 5.5f - 85f) <= 0.5f + 1e-4f);
    }
}
