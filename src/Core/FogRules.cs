using System;

namespace PVZGodotZP.Core;

/// <summary>
/// r141: original Board fog rules (PvZ-Portable Lawn/Board.cpp, 1.0.0.1051 structure):
///   Board ctor 127-132/147      mGridCelFog[9][7]=0, mFogOffset=0, mFogBlownCountDown=0
///   Board::InitLevel 1547-1551  if StageHasFog: countdown=200; offset=1065-LeftFogColumn()*80
///   Board::UpdateGame 5662-5677 fog offset curves (intro 200..0, battle 2000..0, blower linear growth)
///   Board::UpdateGame 5699-5702 countdown-- once per playing 100 Hz update
///   Board::UpdateFog 7356-7398  fade-in +3/+1/+20, cap 200 on the left column else 255, then
///                                Plantern(size 4) / Torchwood(size 1) ClearFogAroundPlant
///   Board::ClearFogAroundPlant 7304-7354 fade-out -6/-2/-40; offsetX=(int)((offset+50)/100);
///                                dx<=3 &amp;&amp; dy<=2 &amp;&amp; dx+dy!=5 for size 4 (31 cells; not 35);
///                                dx+dy<=size for size 1 (5-cell cross); rows include y=6.
///   Board::DrawFog 7400-7446    900/500 two-sine drift modulo 4500; cel look row y%6; x=8 +80 duplicate;
///                                3D image 8 cols, software image 3 cols with (+10,+3) and white tint.
///   Plant::BlowAwayFliers 4259-4277 sets mFogBlownCountDown=4000 (the fog setter is reserved here;
///                                the Blover plant itself is a later task and is NOT implemented).
/// Every value is a source constant; only LeftColumn comes from level data.
/// </summary>
public static class FogRules
{
    public const int Columns = BoardGeometry.Columns;            // MAX_GRID_SIZE_X = 9
    public const int GridLookRows = BoardGeometry.MaxRows;       // mGridCelLook rows 0..5
    public const int FogRows = BoardGeometry.MaxRows + 1;        // mGridCelFog y 0..6 (9x7)

    public const int LeftCapOpacity = 200;
    public const int MaxOpacity = 255;
    public const int InitialCountdown = 200;                    // Board::InitLevel
    public const int SlowReturnBand = 2000;                     // FOG_BLOW_RETURN_TIME
    public const int BloverCountdown = 4000;                    // Plant::BlowAwayFliers
    public const int IntroRollInTick = 5950;                    // CutScene.cpp TimeFogRollIn
    public const int ReadySetPlantStartTick = 6000;             // CutScene.cpp TimeReadySetPlantStart
    public const int RollInCapCountdown = 200;                  // CutScene::Update clamp

    public const int FadeInDefault = 3;
    public const int FadeInSlow = 1;
    public const int FadeInFast = 20;
    public const int FadeOutDefault = 6;
    public const int FadeOutSlow = 2;
    public const int FadeOutFast = 40;

    public const int AnimPeriod = 4500;                         // lcm(900, 500)
    public const int MotionBase = 13;
    public const int MotionSinA = 4;
    public const int MotionPeriodA = 900;
    public const int MotionSinB = 8;
    public const int MotionPeriodB = 500;
    public const int LookCount = 20;                            // Board ctor Rand(20)

    public const int FogOffsetBase = 1065;
    public const int FogOffsetPerColumn = 80;
    public const int ColumnWidth = 80;
    public const int RowHeight = 85;
    public const int DrawOffsetX = -15;
    public const int DrawOffsetY = 20;
    public const int ExtraRightCopyOffset = 80;
    public const int SoftwareShiftX = 10;
    public const int SoftwareShiftY = 3;

    public const int HardwareColumns = 8;
    public const int SoftwareColumns = 3;
    public const int HardwareCelWidth = 210;                    // fog.jpg 1680x190 / 8 cols
    public const int HardwareCelHeight = 190;
    public const int SoftwareCelWidth = 189;                    // fog_software.png 567x144 / 3 cols
    public const int SoftwareCelHeight = 144;

    /// <summary>Board::LeftFogColumn is data in this port (LevelDefinition.Fog.LeftColumn).</summary>
    public static int MaxFogOffset(int leftColumn) => FogOffsetBase - leftColumn * FogOffsetPerColumn;

    /// <summary>Original fade-in speed: 0&lt;count&lt;2000 -&gt; 1, count&gt;=2000 -&gt; 20, else 3.</summary>
    public static int FadeInSpeed(int countdown)
    {
        if (countdown > 0 && countdown < SlowReturnBand) return FadeInSlow;
        if (countdown > 0) return FadeInFast;
        return FadeInDefault;
    }

    /// <summary>Original fade-out speed: 0&lt;count&lt;2000 -&gt; 2, count&gt;=2000 -&gt; 40, else 6.</summary>
    public static int FadeOutSpeed(int countdown)
    {
        if (countdown > 0 && countdown < SlowReturnBand) return FadeOutSlow;
        if (countdown > 0) return FadeOutFast;
        return FadeOutDefault;
    }

    /// <summary>Original fade-in cap: the left fog column is 200, every other column 255.</summary>
    public static int MaxOpacityForColumn(int column, int leftColumn) =>
        column == leftColumn ? LeftCapOpacity : MaxOpacity;

    // ---- exact PvzpAnimateCurveFloat for the two curves used by the fog block ----
    private static float EaseOut(float t) => 2f * t - t * t;

    /// <summary>
    /// PvzpAnimateCurveFloat(theTimeStart, theTimeEnd, theTimeAge, posStart, posEnd, curve):
    /// warped=(age-start)/(end-start); &lt;=0 -> posStart; &gt;=1 -> posEnd; EASE_OUT 2t-t^2; LINEAR t.
    /// </summary>
    public static float Curve(float timeStart, float timeEnd, float age, float posStart, float posEnd, bool easeOut)
    {
        // Float overload resolution: the first two calls pass ints -> int overload; the linear
        // third call passes (-5, float aMax, float offset*1.1f) -> the float-time overload.
        var warped = (age - timeStart) / (timeEnd - timeStart);
        if (warped <= 0f) return posStart;
        if (warped >= 1f) return posEnd;
        var cur = easeOut ? EaseOut(warped) : warped;
        return (posEnd - posStart) * cur + posStart;
    }

    /// <summary>
    /// Board::UpdateGame 5662-5677 fog offset block. Returns the previous offset unchanged when
    /// countdown &lt;= 0: the whole block is gated by (StageHasFog &amp;&amp; mFogBlownCountDown &gt; 0).
    /// isIntro = original mApp-&gt;mGameScene == SCENE_LEVEL_INTRO (project Intro/Chooser/LawnLay/Ready).
    /// </summary>
    public static float UpdateFogOffset(float offset, int countdown, int leftColumn, bool isIntro)
    {
        if (countdown <= 0) return offset;
        var max = (float)MaxFogOffset(leftColumn);
        if (isIntro)
            return Curve(InitialCountdown, 0, countdown, max, 0f, easeOut: true);
        if (countdown < SlowReturnBand)
            return Curve(SlowReturnBand, 0, countdown, max, 0f, easeOut: true);
        if (offset < max)
            return Curve(-5f, max, offset * 1.1f, 0f, max, easeOut: false);
        return offset;
    }

    /// <summary>CutScene.cpp 1251: TimeFogRollIn + mSodTime + mGraveStoneTime + mCrazyDaveTime.</summary>
    public static int FogRollInTick(int sodTicks, int graveStoneTicks, int crazyDaveTicks) =>
        IntroRollInTick + sodTicks + graveStoneTicks + crazyDaveTicks;

    /// <summary>
    /// CutScene.cpp 837-844: when StageHasFog, mFogTime = TimeFogRollIn - mSodTime - mLawnMowerTime
    /// - TimeReadySetPlantStart + 2000 (0 without fog). It is added to aTimeReadySetPlant (1286),
    /// aTimeStart (1419) and the fast-forward end (985), but NOT to aTimeFogRollIn (1251).
    /// For a fog level mSodTime is 0 (mSodTime only exists for first-time adventure levels 1/2/4,
    /// StartLevelIntro 679-688) and mLawnMowerTime is 550, so mFogTime = 1400 and ReadySetPlantStart
    /// = 6000+550+1400 = 7950 = TimeFogRollIn+2000.
    /// </summary>
    public static int FogTimeTicks(int sodTicks, int lawnMowerTicks) =>
        IntroRollInTick - sodTicks - lawnMowerTicks - ReadySetPlantStartTick + 2000;

    /// <summary>CutScene.cpp 1252-1258: only after the roll-in tick; clamp to 200 then decrement.</summary>
    public static int AdvanceCutsceneCountdown(int countdown, int timelineTick, int rollInTick)
    {
        if (countdown <= 0) return countdown;
        if (timelineTick <= rollInTick) return countdown;
        if (countdown > RollInCapCountdown) countdown = RollInCapCountdown;
        return countdown - 1;
    }

    /// <summary>Board::UpdateFog 7372-7380: refill every y=0..6 for x=left..8 (in place).</summary>
    public static void Refill(int[,] grid, int leftColumn, int countdown)
    {
        var speed = FadeInSpeed(countdown);
        for (var x = leftColumn; x < Columns; x++)
        {
            var max = MaxOpacityForColumn(x, leftColumn);
            for (var y = 0; y < FogRows; y++)
            {
                var value = grid[x, y] + speed;
                grid[x, y] = value < max ? value : max;
            }
        }
    }

    /// <summary>
    /// Size-4 (Plantern) mask: |dx|&lt;=3 &amp;&amp; |dy|&lt;=2 with the four (3,2)/(2,3) style corners removed
    /// by dx+dy==5. Standing offset gives 31 cells, not 35. Size 1 (Torchwood): |dx|+|dy|&lt;=1.
    /// </summary>
    public static bool InClearMask(int size, int dx, int dy)
    {
        dx = Math.Abs(dx);
        dy = Math.Abs(dy);
        if (size == 4)
        {
            if (dx > 3 || dy > 2) return false;
            if (dx + dy == 5) return false;
            return true;
        }
        return dx + dy <= size;
    }

    /// <summary>
    /// Board::ClearFogAroundPlant 7304-7354. fogOffset is the live mFogOffset; the source does
    /// int aFogOffsetX = (mFogOffset + 50) / 100 (float division then C++ truncation).
    /// </summary>
    public static void ClearFogAroundPlant(int[,] grid, int leftColumn, int plantColumn, int plantRow,
        int size, float fogOffset, int countdown)
    {
        var speed = FadeOutSpeed(countdown);
        var fogOffsetX = (int)((fogOffset + 50f) / 100f);
        var startX = Math.Max(plantColumn - size - fogOffsetX, leftColumn);
        var endX = Math.Min(plantColumn + size - fogOffsetX, Columns - 1);
        var startY = Math.Max(plantRow - size, 0);
        var endY = Math.Min(plantRow + size, FogRows - 1);
        for (var x = startX; x <= endX; x++)
        {
            for (var y = startY; y <= endY; y++)
            {
                var dx = x + fogOffsetX - plantColumn;
                var dy = y - plantRow;
                if (!InClearMask(size, dx, dy)) continue;
                var value = grid[x, y] - speed;
                grid[x, y] = value > 0 ? value : 0;
            }
        }
    }

    /// <summary>Number of cells ClearFogAroundPlant visits for a plant (31 for size 4, 5 for size 1 at offset 0).</summary>
    public static int ClearCellCount(int size, int plantColumn, int plantRow, int leftColumn, float fogOffset)
    {
        var fogOffsetX = (int)((fogOffset + 50f) / 100f);
        var count = 0;
        for (var x = 0; x < Columns; x++)
        {
            if (x < leftColumn) continue;
            for (var y = 0; y < FogRows; y++)
            {
                if (InClearMask(size, x + fogOffsetX - plantColumn, y - plantRow)) count++;
            }
        }
        return count;
    }

    /// <summary>Board::DrawFog 7421-7423 motion for the current mMainCounter (mod 4500 inside).</summary>
    public static float Motion(int mainCounter, int column, int row)
    {
        var wrapped = mainCounter % AnimPeriod;
        if (wrapped < 0) wrapped += AnimPeriod;
        var aTime = wrapped * MathF.PI * 2f;
        var phaseX = 6f * MathF.PI * column / Columns;
        var phaseY = 6f * MathF.PI * row / FogRows;
        return MotionBase
            + MotionSinA * MathF.Sin(aTime / MotionPeriodA + phaseY)
            + MotionSinB * MathF.Sin(aTime / MotionPeriodB + phaseX);
    }

    /// <summary>A per-cell DrawFog draw command: device/absolute stage coordinates, cel, tint, alpha.</summary>
    public readonly record struct FogCelDraw(float X, float Y, int CelColumn, int Red, int Green, int Blue,
        int Alpha, bool Duplicate);

    /// <summary>
    /// Board::DrawFog 7408-7443 for one cell (x,y). look is the grid's mGridCelLook (0..19).
    /// The source truncates the float color variants to int; alpha is the raw mGridCelFog value.
    /// duplicate=true keeps the original x==8 extra copy at +80 (rightCopyIndex=1 default);
    /// rightCopyIndex &gt; 1 is the r141 F1 wide-screen presentation continuation (same cel/tint,
    /// +80 each) used only to cover the visible content-right edge past the 4:3 board edge.
    /// </summary>
    public static FogCelDraw DrawCel(int column, int row, int look, int opacity, float fogOffset,
        int mainCounter, bool is3DAccelerated, bool duplicate = false, int rightCopyIndex = 1)
    {
        var celCol = look % HardwareColumns;
        var posX = column * ColumnWidth + fogOffset + DrawOffsetX;
        var posY = row * RowHeight + DrawOffsetY;
        var motion = Motion(mainCounter, column, row);
        var colorVariant = (int)(255f - look * 1.5f - motion * 1.5f);
        var lightnessVariant = (int)(255f - look - motion);
        if (!is3DAccelerated)
        {
            posX += SoftwareShiftX;
            posY += SoftwareShiftY;
            celCol = look % SoftwareColumns;
            colorVariant = 255;
            lightnessVariant = 255;
        }
        if (duplicate) posX += ExtraRightCopyOffset * rightCopyIndex;
        return new FogCelDraw(posX, posY, celCol, colorVariant, colorVariant, lightnessVariant, opacity, duplicate);
    }

    /// <summary>Fog is drawn for every non-zero cell; the duplicate copy exists only on column 8.</summary>
    public static bool HasExtraRightCopy(int column) => column == Columns - 1;

    /// <summary>
    /// r141 F1: number of right-column copies (including the original Board::DrawFog x==8 +80 copy
    /// as copy index 1) needed so the last fog cel reaches the visible content-right edge.
    /// lastColumnBaseX is the non-duplicate x of the rightmost fog cell (DrawCel(8,...).X: stage
    /// x*80+mFogOffset-15, +10 for the software image). Pure presentation coverage math: the fog
    /// grid, look table, opacity, offset, timing and all gameplay columns stay the original 0..8
    /// (FogRules.Columns=9) - nothing here feeds a coordinate used by simulation.
    ///
    /// Original 4:3: visible right=800 and one copy already reaches 915 (3D) / 904 (software), so
    /// the result stays 1 and the 4:3 draw list is unchanged. 1280x720 wide: the 800 content root
    /// is centered in a 1066.67 logical span, so content-right=933.33; one copy (915) leaves the
    /// reported 18.33px uncovered column, a second copy (+160) reaches 995 (3D) / 984 (software).
    /// </summary>
    public static int RightColumnCopyCount(float lastColumnBaseX, int celWidth, float visibleRightEdge)
    {
        var copies = 1; // Board::DrawFog 7439-7442 always draws the x==8 extra copy (+80).
        const int maxCopies = 64; // sanity bound; 933.33/r1280 needs 2, 1920x1080 same logical span.
        while (copies < maxCopies &&
               lastColumnBaseX + copies * ExtraRightCopyOffset + celWidth < visibleRightEdge)
        {
            copies++;
        }
        return copies;
    }

    /// <summary>Rightmost content pixel covered by the copies returned by RightColumnCopyCount.</summary>
    public static float RightColumnCoveredRight(float lastColumnBaseX, int celWidth, int copyCount) =>
        lastColumnBaseX + copyCount * ExtraRightCopyOffset + celWidth;

    /// <summary>Cel size of the two original images (fog.jpg 8 cols; fog_software.png 3 cols).</summary>
    public static (int Width, int Height) CelSize(bool is3DAccelerated) => is3DAccelerated
        ? (HardwareCelWidth, HardwareCelHeight)
        : (SoftwareCelWidth, SoftwareCelHeight);
}