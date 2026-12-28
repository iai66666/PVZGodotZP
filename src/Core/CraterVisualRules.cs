using System;

namespace PVZGodotZP.Core;

/// <summary>Resolved GridItem::DrawCrater image selection + draw rectangle origin (top-left of the cel).</summary>
public readonly record struct CraterVisual(string Texture, int CelColumn, float X, float Y, float Alpha);

/// <summary>
/// v1.0.10: exact 1.0.0.1051 GridItem::DrawCrater (Lawn/GridItem.cpp 225-295).
///   x = GridToPixelX(col) - 8; y = GridToPixelY(col,row) + 40;
///   fading = counter &lt; 9000; counter &lt; 25 -&gt; linear alpha counter/25;
///   IsPoolSquare -&gt; crater_water_day.png / crater_water_night.png (StageIsNight), cel col 1 while
///       fading, y += sin(row*PI + col*PI*0.25 + mainCounter*PI*2/200) * 2;
///   else StageHasRoof -&gt; col &lt; 5: crater_roof_left.png  x+=16 y-=16;
///                        col &gt;= 5: crater_roof_center.png x+=18 y-=9; cel col 1 while fading;
///   else StageIsNight -&gt; cel col 1, crater_fading.png while fading else crater.png;
///   else crater_fading.png while fading else crater.png.
/// The source draws TodDrawImageCelF(g, image, x, y, celCol, 0) unscaled: the cel is 90x61
/// (crater/crater_fading, 180 wide = 2 cols), 85x53 (water, 170 wide) or 75x87 / 75x77
/// (roof left / centre, 150 wide). No image is a reanim for GRIDITEM_CRATER.
/// </summary>
public static class CraterVisualRules
{
    public const int FadingBelowCounter = 9000;
    public const int AlphaFadeBelowCounter = 25;
    public const int SwayPeriodTicks = 200;
    public const float SwayPixels = 2f;

    public static CraterVisual Resolve(TerrainKind terrain, int column, int row, int counter, int mainCounter)
    {
        var x = (float)BoardGeometry.GridToPixelX(column) - 8f;
        var y = (float)BoardGeometry.GridToPixelY(column, row, terrain) + 40f;
        var fading = counter < FadingBelowCounter;
        var alpha = counter < AlphaFadeBelowCounter
            ? Math.Clamp(counter / (float)AlphaFadeBelowCounter, 0f, 1f)
            : 1f;
        string texture;
        var celColumn = 0;
        if (BoardGeometry.IsWaterRow(terrain, row))
        {
            texture = BoardGeometry.StageIsNight(terrain) ? "crater_water_night.png" : "crater_water_day.png";
            if (fading)
                celColumn = 1;
            var pos = row * MathF.PI + column * MathF.PI * 0.25f;
            var time = mainCounter * (MathF.PI * 2f / SwayPeriodTicks);
            y += MathF.Sin(pos + time) * SwayPixels;
        }
        else if (terrain == TerrainKind.Roof)
        {
            if (column < 5)
            {
                texture = "crater_roof_left.png";
                x += 16f;
                y -= 16f;
            }
            else
            {
                texture = "crater_roof_center.png";
                x += 18f;
                y -= 9f;
            }
            if (fading)
                celColumn = 1;
        }
        else if (BoardGeometry.StageIsNight(terrain))
        {
            celColumn = 1;
            texture = fading ? "crater_fading.png" : "crater.png";
        }
        else
        {
            texture = fading ? "crater_fading.png" : "crater.png";
        }
        return new CraterVisual(texture, celColumn, x, y, alpha);
    }

    /// <summary>Number of authored image columns for a crater texture (all six images have two cels).</summary>
    public static int CelColumns(string texture) => 2;
}
