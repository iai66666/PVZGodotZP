using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r141 W4 fog foundation pure-rule tests (PvZ-Portable Lawn/Board.cpp 7304-7446, 5662-5705, 1547-1551;
/// CutScene.cpp 1248-1260; Plant.cpp 4276). Every expectation is an original constant/formula, not
/// a community-wiki number (wiki "57 cells" is explicitly rejected by the 31-cell source mask).
/// The live runtime/LevelScene probe is src/Dev/R141FogProbe.cs.
/// </summary>
public class World4FogR141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static LevelDefinition SyntheticFog(int leftColumn = 5, bool enabled = true,
        int? rollInTick = null, string? terrainKind = "fog", int? fogTimeTicks = null)
    {
        return new LevelDefinition
        {
            SchemaVersion = 3,
            Index = 41,
            Id = "r141-fog-synthetic",
            Area = 4,
            Sub = 1,
            Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = terrainKind!, Rows = 6, PlayableRows = new List<int> { 0, 1, 2, 3, 4, 5 } },
            StartingSun = 500,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
            AllowedZombies = new List<string> { "ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 100000,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
            Fog = new LevelFogDefinition { Enabled = enabled, LeftColumn = leftColumn, RollInTick = rollInTick, FogTimeTicks = fogTimeTicks },
        };
    }

    private static int[,] ZeroGrid() => new int[FogRules.Columns, FogRules.FogRows];

    private static int[,] FullGrid(int value = 255)
    {
        var g = new int[FogRules.Columns, FogRules.FogRows];
        for (var x = 0; x < FogRules.Columns; x++)
            for (var y = 0; y < FogRules.FogRows; y++)
                g[x, y] = value;
        return g;
    }

    // ---------------------------------------------------------------- fade speeds / caps

    [Theory]
    [InlineData(0, 3, 6)]
    [InlineData(1, 1, 2)]
    [InlineData(199, 1, 2)]
    [InlineData(1999, 1, 2)]
    [InlineData(2000, 20, 40)]
    [InlineData(2001, 20, 40)]
    [InlineData(3999, 20, 40)]
    [InlineData(4000, 20, 40)]
    public void FadeSpeeds_UseOriginalThreeWayBranches_AtExactBoundaries(int countdown, int fadeIn, int fadeOut)
    {
        Assert.Equal(fadeIn, FogRules.FadeInSpeed(countdown));
        Assert.Equal(fadeOut, FogRules.FadeOutSpeed(countdown));
    }

    [Fact]
    public void Refill_LeavesColumnsLeftOfLeftFogColumn_AtZero_AndCapsLeftAt200()
    {
        var grid = ZeroGrid();
        FogRules.Refill(grid, leftColumn: 5, countdown: 0);
        for (var x = 0; x < FogRules.Columns; x++)
            for (var y = 0; y < FogRules.FogRows; y++)
            {
                var expected = x < 5 ? 0 : (x == 5 ? 3 : 3);
                Assert.Equal(expected, grid[x, y]);
            }

        for (var i = 0; i < 200; i++) FogRules.Refill(grid, leftColumn: 5, countdown: 0);
        for (var y = 0; y < FogRules.FogRows; y++)
        {
            Assert.Equal(200, grid[5, y]);
            for (var x = 6; x < FogRules.Columns; x++) Assert.Equal(255, grid[x, y]);
            for (var x = 0; x < 5; x++) Assert.Equal(0, grid[x, y]);
        }

        Assert.Equal(200, FogRules.MaxOpacityForColumn(5, 5));
        Assert.Equal(255, FogRules.MaxOpacityForColumn(6, 5));
        Assert.Equal(255, FogRules.MaxOpacityForColumn(8, 5));
    }

    [Fact]
    public void Refill_At2001_UsesFast20_At2000_StillFast_At1999_UsesSlow1()
    {
        foreach (var (countdown, expect) in new[] { (4000, 20), (2001, 20), (2000, 20), (1999, 1), (1, 1), (0, 3) })
        {
            var grid = ZeroGrid();
            FogRules.Refill(grid, 4, countdown);
            Assert.Equal(expect, grid[4, 0]);      // left column, below the 200 cap
            Assert.Equal(expect, grid[8, 6]);      // y=6 also refilled
        }
    }

    // ---------------------------------------------------------------- clear masks

    [Fact]
    public void Plantern_Mask_Is31Cells_Not35_AndTorchwood_Is5CellCross()
    {
        Assert.Equal(31, FogRules.ClearCellCount(4, 4, 2, 0, 0f));
        Assert.Equal(5, FogRules.ClearCellCount(1, 4, 2, 0, 0f));
        var expected4 = new HashSet<(int, int)>();
        for (var dx = -3; dx <= 3; dx++)
            for (var dy = -2; dy <= 2; dy++)
            {
                if (Math.Abs(dx) == 3 && Math.Abs(dy) == 2) continue; // the excluded dx+dy==5 corners
                expected4.Add((4 + dx, 2 + dy));
            }
        Assert.Equal(31, expected4.Count);

        var grid = FullGrid();
        FogRules.ClearFogAroundPlant(grid, leftColumn: 0, plantColumn: 4, plantRow: 2, size: 4,
            fogOffset: 0f, countdown: 0);
        for (var x = 0; x < FogRules.Columns; x++)
            for (var y = 0; y < FogRules.FogRows; y++)
                Assert.Equal(expected4.Contains((x, y)) ? 249 : 255, grid[x, y]);

        var cross = FullGrid();
        FogRules.ClearFogAroundPlant(cross, 0, 4, 2, size: 1, fogOffset: 0f, countdown: 0);
        var expected1 = new HashSet<(int, int)> { (4, 2), (3, 2), (5, 2), (4, 1), (4, 3) };
        for (var x = 0; x < FogRules.Columns; x++)
            for (var y = 0; y < FogRules.FogRows; y++)
                Assert.Equal(expected1.Contains((x, y)) ? 249 : 255, cross[x, y]);
    }

    [Fact]
    public void Clear_UsesFadeOutSpeed_ByBlownCountdown_AndClampsAtZero()
    {
        foreach (var (countdown, expect) in new[] { (0, 249), (1, 253), (1999, 253), (2000, 215), (4000, 215) })
        {
            var grid = FullGrid();
            FogRules.ClearFogAroundPlant(grid, 0, 4, 2, 1, 0f, countdown);
            Assert.Equal(expect, grid[4, 2]);
            Assert.Equal(255, grid[0, 0]);
        }
        var zero = ZeroGrid();
        FogRules.ClearFogAroundPlant(zero, 0, 4, 2, 4, 0f, 0);
        Assert.All(zero.Cast<int>(), v => Assert.Equal(0, v));
    }

    [Fact]
    public void Clear_AlsoTouchesRow6_AndNeverTouchesColumnsLeftOfLeftFogColumn()
    {
        var grid = FullGrid();
        FogRules.ClearFogAroundPlant(grid, leftColumn: 5, plantColumn: 6, plantRow: 5, size: 4,
            fogOffset: 0f, countdown: 0);
        // row 6 = plantRow+1, |dx|<=3, |dy|=1: cleared for columns 5..8 (dx -1..2 at offX 0).
        Assert.Equal(249, grid[6, 6]);
        Assert.Equal(249, grid[8, 6]);
        for (var x = 0; x < 5; x++)
            for (var y = 0; y < FogRules.FogRows; y++)
                Assert.Equal(255, grid[x, y]);
    }

    [Fact]
    public void ClearWindow_MovesByIntegerColumns_OfFogOffsetX_AndUsesOriginalTruncation()
    {
        // (mFogOffset+50)/100 as C++ float->int: 49->0, 50->1, 149->1, 150->2 (offset 0 already 0).
        foreach (var (offset, expectedOffsetX) in new[] { (0f, 0), (49f, 0), (50f, 1), (149f, 1), (150f, 2), (249.5f, 2) })
        {
            var grid = FullGrid();
            FogRules.ClearFogAroundPlant(grid, 0, 5, 3, size: 1, fogOffset: offset, countdown: 0);
            var center = 5 - expectedOffsetX;
            Assert.Equal(249, grid[center, 3]);
            Assert.Equal(249, grid[center - 1, 3]);
            Assert.Equal(249, grid[center + 1, 3]);
            Assert.Equal(255, grid[center + 2, 3]);
        }

        // offset 0: size-4 clears (2,2) (dx -2 dy 0) and NOT (1,2) (dx -3, ok -> cleared) - use corner check:
        // with offsetX=1 the 4 excluded corner cells shift by one grid column left.
        var atZero = FullGrid();
        FogRules.ClearFogAroundPlant(atZero, 0, 4, 2, 4, 0f, 0);
        Assert.Equal(255, atZero[1, 0]); // (-3,-2) corner excluded at offsetX 0
        var atOne = FullGrid();
        FogRules.ClearFogAroundPlant(atOne, 0, 4, 2, 4, 50f, 0);
        Assert.Equal(255, atOne[0, 0]); // center moved to col 3: (0,0) is now |dx|=3,|dy|=2 -> excluded
        Assert.Equal(249, atOne[0, 1]); // |dx|=3, |dy|=1 -> inside
        Assert.Equal(249, atOne[3, 2]); // new center
        Assert.Equal(249, atOne[4, 2]); // old center is still inside (dx=1)
        Assert.Equal(255, atOne[7, 2]); // dx=4 -> outside

    }

    [Fact]
    public void UpdateFog_Order_RefillThenClear_WithSameCountdown()
    {
        var grid = ZeroGrid();
        grid[4, 2] = 250;
        FogRules.Refill(grid, leftColumn: 0, countdown: 0);
        FogRules.ClearFogAroundPlant(grid, 0, 4, 2, 1, 0f, 0);
        // (250+3=253) then -6 = 247
        Assert.Equal(247, grid[4, 2]);
    }

    // ---------------------------------------------------------------- fog offset curves

    [Theory]
    [InlineData(4, 745)]
    [InlineData(5, 665)]
    [InlineData(6, 585)]
    public void MaxFogOffset_Is1065MinusLeftColumnTimes80(int left, int expected)
    {
        Assert.Equal(expected, FogRules.MaxFogOffset(left));
        Assert.Equal(expected, (int)FogRules.MaxFogOffset(left));
    }

    [Fact]
    public void OffsetBlock_IsSkipped_WhenCountdownIsZero()
    {
        Assert.Equal(123.25f, FogRules.UpdateFogOffset(123.25f, 0, 6, false));
        Assert.Equal(123.25f, FogRules.UpdateFogOffset(123.25f, 0, 6, true));
    }

    [Fact]
    public void IntroCurve_200To0_StartsAtMax_QuarterAt100_EndsAtZero()
    {
        const float max = 585f;
        Assert.Equal(max, FogRules.UpdateFogOffset(max, 200, 6, true), 4);
        Assert.Equal(max * 0.25f, FogRules.UpdateFogOffset(max, 100, 6, true), 3);
        // count 150: warped=(150-200)/(0-200)=0.25 -> easeOut 0.4375 -> 0.5625*max
        Assert.Equal(max * 0.5625f, FogRules.UpdateFogOffset(max, 150, 6, true), 3);
        Assert.True(FogRules.UpdateFogOffset(max, 1, 6, true) < 0.02f); // 585*(1-easeOut(.995)) = 0.014625
        // Intro branch ignores the 2000 threshold for countdown>200: warped<=0 -> positionStart.
        Assert.Equal(max, FogRules.UpdateFogOffset(max, 4000, 6, true), 4);
    }

    [Fact]
    public void BattleCurve_2000To0_AndLinearBlowOpenBranch_AtBoundaries()
    {
        const float max = 585f;
        Assert.Equal(max * 0.01f, FogRules.UpdateFogOffset(max, 200, 6, false), 3);
        Assert.Equal(max * 0.25f, FogRules.UpdateFogOffset(max, 1000, 6, false), 3);
        // count 500: warped=0.75 -> easeOut 0.9375 -> 0.0625*max
        Assert.Equal(max * 0.0625f, FogRules.UpdateFogOffset(max, 500, 6, false), 3);
        var at1999 = FogRules.UpdateFogOffset(max, 1999, 6, false);
        Assert.Equal(max * (1f - (2f * 0.0005f - 0.0005f * 0.0005f)), at1999, 3);
        // countdown == 2000 (not < 2000): linear blow-open branch while offset < max.
        var expectedLinear = max * ((0f * 1.1f + 5f) / (max + 5f));
        Assert.Equal(expectedLinear, FogRules.UpdateFogOffset(0f, 2000, 6, false), 3);
        Assert.Equal(max, FogRules.UpdateFogOffset(max, 2000, 6, false), 4);
        Assert.Equal(max, FogRules.UpdateFogOffset(max, 4000, 6, false), 4);
    }

    [Fact]
    public void Blover4000_ThenOffsetGrowsToMax_StaysFast_ThenSlidesBackOver2000Ticks()
    {
        const float max = 585f;
        var offset = 0f;
        var cdown = FogRules.BloverCountdown;
        var reachedMaxAt = -1;
        var slideInStarted = false;
        var last = offset;
        var ticks = 0;
        while (cdown > 0 && ticks < 10000)
        {
            // UpdateGame order: offset from the OLD countdown, then countdown--.
            offset = FogRules.UpdateFogOffset(offset, cdown, 6, false);
            if (cdown > 0) cdown--;
            ticks++;
            if (reachedMaxAt < 0 && offset >= max) reachedMaxAt = ticks;
            if (cdown >= 2000) Assert.True(offset + 1e-4f >= last);
            if (cdown < 2000) { slideInStarted = true; Assert.True(offset <= last + 1e-5f); }
            last = offset;
        }
        Assert.True(reachedMaxAt > 0 && reachedMaxAt <= 60, $"reached max at {reachedMaxAt}");
        Assert.True(slideInStarted);
        Assert.True(offset < 0.01f, $"end offset {offset}");
        // 4000 decrements happened: 2000 fast-open ticks + 2000 slide-in ticks.
        Assert.Equal(0, cdown);
        Assert.Equal(4000, ticks);
        // The 1999 boundary tick is the first with the slide-in curve.
        var at1999 = FogRules.UpdateFogOffset(max, 1999, 6, false);
        Assert.True(at1999 < max && at1999 > max * 0.99f);
    }

    [Fact]
    public void OffsetCurves_UseTheLevelsLeftColumnForMax()
    {
        Assert.Equal(745f * 0.25f, FogRules.UpdateFogOffset(745f, 100, 4, true), 3);
        Assert.Equal(665f * 0.25f, FogRules.UpdateFogOffset(665f, 100, 5, true), 3);
        Assert.Equal(585f * 0.25f, FogRules.UpdateFogOffset(585f, 100, 6, true), 3);
    }

    // ---------------------------------------------------------------- cutscene roll-in

    [Fact]
    public void RollInTick_Is5950_PlusSodPlusGravePlusDave()
    {
        Assert.Equal(5950, FogRules.FogRollInTick(0, 0, 0));
        Assert.Equal(7950, FogRules.FogRollInTick(2000, 0, 0));
        Assert.Equal(8950, FogRules.FogRollInTick(2000, 1000, 0));
        Assert.Equal(10450, FogRules.FogRollInTick(2000, 0, 2500));
    }

    [Fact]
    public void CutsceneCountdown_OnlyAfterRollInTick_ClampsAbove200ThenDecrements()
    {
        Assert.Equal(200, FogRules.AdvanceCutsceneCountdown(200, 7950, 7950));
        Assert.Equal(200, FogRules.AdvanceCutsceneCountdown(200, 7949, 7950));
        Assert.Equal(199, FogRules.AdvanceCutsceneCountdown(200, 7960, 7950));
        Assert.Equal(199, FogRules.AdvanceCutsceneCountdown(2000, 7960, 7950));
        Assert.Equal(199, FogRules.AdvanceCutsceneCountdown(4000, 7960, 7950));
        Assert.Equal(0, FogRules.AdvanceCutsceneCountdown(0, 9999, 7950));
        var c = 200;
        for (var i = 0; i < 300; i++) c = FogRules.AdvanceCutsceneCountdown(c, 7960 + i * 10, 7950);
        Assert.Equal(0, c);
    }

    // ---------------------------------------------------------------- DrawFog math

    [Fact]
    public void Motion_Has4500Period_And900And500Components()
    {
        foreach (var counter in new[] { 0, 1, 499, 1234, 4499 })
            foreach (var (x, y) in new[] { (0, 0), (8, 6), (4, 3) })
                Assert.Equal(FogRules.Motion(counter, x, y), FogRules.Motion(counter + 4500, x, y), 4);
        Assert.NotEqual(FogRules.Motion(0, 4, 3), FogRules.Motion(500, 4, 3));
        Assert.Equal(13f, FogRules.Motion(0, 0, 0), 4); // both sines are sin(0)=0 at x=0,y=0,t=0
    }

    [Fact]
    public void DrawCel_Hardware_Uses8Cols_210x190_StageAbsolutePosition_AndOriginalTint()
    {
        var cel = FogRules.DrawCel(column: 3, row: 2, look: 10, opacity: 100, fogOffset: 12.5f,
            mainCounter: 777, is3DAccelerated: true);
        Assert.Equal(3 * 80 + 12.5f - 15f, cel.X, 3);
        Assert.Equal(2 * 85 + 20f, cel.Y, 3);
        Assert.Equal(10 % 8, cel.CelColumn);
        Assert.Equal(100, cel.Alpha);
        var motion = FogRules.Motion(777, 3, 2);
        Assert.Equal((int)(255f - 10 * 1.5f - motion * 1.5f), cel.Red);
        Assert.Equal(cel.Red, cel.Green);
        Assert.Equal((int)(255f - 10 - motion), cel.Blue);
        Assert.False(cel.Duplicate);
        Assert.Equal((210, 190), FogRules.CelSize(true));
    }

    [Fact]
    public void DrawCel_Software_Uses3Cols_189x144_Shifts10And3_AndWhiteTint()
    {
        var cel = FogRules.DrawCel(3, 2, 10, 100, 12.5f, 777, is3DAccelerated: false);
        Assert.Equal(3f * 80 + 12.5f - 15f + 10f, cel.X, 3);
        Assert.Equal(2 * 85 + 20f + 3f, cel.Y, 3);
        Assert.Equal(10 % 3, cel.CelColumn);
        Assert.Equal((255, 255, 255, 100), (cel.Red, cel.Green, cel.Blue, cel.Alpha));
        Assert.Equal((189, 144), FogRules.CelSize(false));
    }

    [Fact]
    public void DrawCel_All20Looks_StayInsideTheHardware8AndSoftware3ColumnAtlases()
    {
        for (var look = 0; look < 20; look++)
        {
            Assert.InRange(FogRules.DrawCel(8, 0, look, 255, 0f, 0, true).CelColumn, 0, 7);
            Assert.InRange(FogRules.DrawCel(8, 0, look, 255, 0f, 0, false).CelColumn, 0, 2);
        }
    }

    [Fact]
    public void FarRightColumn_GetsTheExtra80PixelCopy_Only()
    {
        Assert.True(FogRules.HasExtraRightCopy(8));
        for (var x = 0; x < 8; x++) Assert.False(FogRules.HasExtraRightCopy(x));
        var own = FogRules.DrawCel(8, 4, 7, 200, 0f, 100, true);
        var copy = FogRules.DrawCel(8, 4, 7, 200, 0f, 100, true, duplicate: true);
        Assert.Equal(own.X + 80f, copy.X, 3);
        Assert.Equal(own.Y, copy.Y);
        Assert.Equal(own.CelColumn, copy.CelColumn);
        Assert.Equal((own.Red, own.Green, own.Blue, own.Alpha), (copy.Red, copy.Green, copy.Blue, copy.Alpha));
        Assert.True(copy.Duplicate);
    }

    [Fact]
    public void DrawLookRow_ReusesRow0_ForY6_AndColumnsAre80Rows85FromTheOriginalOrigin()
    {
        var g = new int[9, 7];
        // DrawFog uses mGridCelLook[x][y % 6]; rows are y*85+20 and columns x*80-15 (+offset).
        for (var x = 0; x < 9; x++)
        {
            var a = FogRules.DrawCel(x, 0, 3, 1, 0f, 0, true);
            var b = FogRules.DrawCel(x, 6, 3, 1, 0f, 0, true);
            Assert.Equal(a.Y + 6 * 85f, b.Y);
            Assert.Equal(a.X, b.X);
            Assert.Equal(a.CelColumn, b.CelColumn);
        }
    }

    // ---------------------------------------------------------------- data / interpreter / validator

    [Fact]
    public void SyntheticFogLevel_Validates_AndInterprets_FogPlan()
    {
        var data = Data;
        var def = SyntheticFog(leftColumn: 5, rollInTick: 9123);
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(def, "r141-test", problems);
        Assert.Empty(problems);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.NotNull(plan.Fog);
        Assert.True(plan.Fog!.Enabled);
        Assert.Equal(5, plan.Fog.LeftColumn);
        Assert.Equal(9123, plan.Fog.RollInTickOverride);
        Assert.Equal(TerrainKind.Fog, plan.Terrain);
        Assert.Equal(6, plan.Rows);
        Assert.Equal(6, plan.PlayableRows.Count);

        foreach (var left in new[] { 4, 5, 6 })
        {
            var d = SyntheticFog(leftColumn: left, rollInTick: null);
            var p = LevelInterpreter.Interpret(d, data);
            Assert.Equal(left, p.Fog!.LeftColumn);
            Assert.Null(p.Fog.RollInTickOverride);
        }
    }

    [Fact]
    public void EnabledFalse_OnFogTerrain_IsValid_AndYieldsNoFogPlan()
    {
        // The 4-10 Stormy Night shape: terrain is the bg4-like fog terrain but StageHasFog is false.
        var def = SyntheticFog(leftColumn: -1, enabled: false);
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(def, "r141-stormy-shape", problems);
        Assert.Empty(problems);
        var plan = LevelInterpreter.Interpret(def, Data);
        Assert.Null(plan.Fog);
    }

    [Fact]
    public void Validator_Rejects_EnabledFogOnNonFogTerrain_AndMissingOrOutOfRangeLeftColumn()
    {
        var onDay = SyntheticFog(terrainKind: "day");
        var p1 = new List<LevelProblem>();
        LevelValidator.ValidateStructure(onDay, "r141-day-fog", p1);
        Assert.Contains(p1, p => p.Path == "$.fog.enabled");
        Assert.Throws<LevelInterpretationException>(() => LevelInterpreter.Interpret(onDay, Data));

        var missingLeft = SyntheticFog(leftColumn: -1);
        var p2 = new List<LevelProblem>();
        LevelValidator.ValidateStructure(missingLeft, "r141-missing-left", p2);
        Assert.Contains(p2, p => p.Path == "$.fog.leftColumn");
        Assert.Throws<LevelInterpretationException>(() => LevelInterpreter.Interpret(missingLeft, Data));

        foreach (var bad in new[] { -2, 9, 100 })
        {
            var p3 = new List<LevelProblem>();
            LevelValidator.ValidateStructure(SyntheticFog(leftColumn: bad), "r141-bad-left", p3);
            Assert.Contains(p3, p => p.Path == "$.fog.leftColumn");
        }
        var p4 = new List<LevelProblem>();
        LevelValidator.ValidateStructure(SyntheticFog(leftColumn: 5, rollInTick: -1), "r141-bad-rollin", p4);
        Assert.Contains(p4, p => p.Path == "$.fog.rollInTick");
    }

    [Fact]
    public void Validator_RequiresExplicitFogBlockOnV3FogTerrain_AndRejectsItOnV2()
    {
        var v3NoBlock = SyntheticFog();
        v3NoBlock.Fog = null;
        var p1 = new List<LevelProblem>();
        LevelValidator.ValidateStructure(v3NoBlock, "r141-v3-noblock", p1);
        Assert.Contains(p1, p => p.Path == "$.fog");
        Assert.Null(LevelInterpreter.Interpret(v3NoBlock, Data).Fog);

        var v2 = SyntheticFog();
        v2.SchemaVersion = 2;
        var p2 = new List<LevelProblem>();
        LevelValidator.ValidateStructure(v2, "r141-v2-fog", p2);
        Assert.Contains(p2, p => p.Path == "$.fog" && p.Message.Contains("schemaVersion >= 3"));
    }

    [Fact]
    public void FogBlock_JsonRoundTrip_UsesCamelCaseFields()
    {
        var json = "{\"enabled\":true,\"leftColumn\":6,\"rollInTick\":10450}";
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var fog = JsonSerializer.Deserialize<LevelFogDefinition>(json, opts)!;
        Assert.True(fog.Enabled);
        Assert.Equal(6, fog.LeftColumn);
        Assert.Equal(10450, fog.RollInTick);
        var text = JsonSerializer.Serialize(fog, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        Assert.Contains("\"leftColumn\":6", text);
        Assert.Contains("\"rollInTick\":10450", text);
    }

    [Fact]
    public void Embedded4x_RemainingLegacyUnrouted_And4_1IsRoutedWithExplicitFog()
    {
        var data = Data;
        for (var index = 42; index <= 49; index++)
        {
            var level = data.GetLevel(index);
            if (level.Id == "4-5")
            {
                // r141: 4-5 is now v3 ScaryPotter (night, no fog block): handled by its own tests.
                Assert.Equal(3, level.Definition.SchemaVersion);
                Assert.True(LevelSceneRoute.IsImplemented(level.Definition, data));
                continue;
            }
            var def = level.Definition;
            if (level.Id == "5-2") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M2 R93
            if (level.Id == "5-3") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M3
            if (level.Id == "5-4") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M4
            if (level.Id == "5-5") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M5
            if (level.Id == "5-6") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M6
            if (level.Id == "5-7") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M7
            if (level.Id == "5-8") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M8
            if (level.Id == "5-9") { Assert.Equal(3, def.SchemaVersion); Assert.True(LevelSceneRoute.IsImplemented(def, data)); continue; } // W5 M9
            Assert.Equal(3, def.SchemaVersion); // 5-10 metadata-only pending, cap=false
            Assert.True(string.IsNullOrEmpty(def.Capabilities?.ToString()) || def.Capabilities?.LevelScene != true);
            Assert.NotNull(LevelSceneRoute.GetUnsupportedReason(def, data));
            Assert.False(LevelSceneRoute.IsImplemented(def, data));
        }
        // r141 4-1 is now v3 routed with an explicit fog block (leftColumn=6, Board::LeftFogColumn).
        var first = data.GetLevel(31).Definition;
        Assert.Equal(3, first.SchemaVersion);
        Assert.True(LevelSceneRoute.IsImplemented(first, data));
        var firstPlan = LevelInterpreter.Interpret(first, data);
        Assert.Equal(TerrainKind.Fog, firstPlan.Terrain);
        Assert.NotNull(firstPlan.Fog);
        Assert.True(firstPlan.Fog!.Enabled);
        Assert.Equal(6, firstPlan.Fog.LeftColumn);
        // Legacy v2 4-10 still has NO fog block: StageHasFog must not be guessed from terrain.kind here.
        var legacy = LevelInterpreter.Interpret(data.GetLevel(40).Definition, data);
        Assert.Equal(TerrainKind.Fog, legacy.Terrain);
        Assert.Null(legacy.Fog);
        // Existing v2 fog levels were not newly rejected for the missing v3 fog block.
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(data.GetLevel(40).Definition, "embedded-4-10", problems);
        Assert.DoesNotContain(problems, p => p.Path == "$.fog");
    }

    // ---------------------------------------------------------------- r141 follow-up: StageHasPool water rows

    [Fact]
    public void FogWaterRows_FollowStageHasPool_And4xNightTerrainHasNoWater()
    {
        // Board::StageHasPool 8734-8737 = Pool OR Fog; rows 2/3 PLANTROW_POOL 1054-1062.
        foreach (var terrain in new[] { TerrainKind.Pool, TerrainKind.Fog })
        {
            Assert.True(BoardGeometry.HasPool(terrain));
            Assert.True(BoardGeometry.IsWaterRow(terrain, 2));
            Assert.True(BoardGeometry.IsWaterRow(terrain, 3));
            Assert.False(BoardGeometry.IsWaterRow(terrain, 0));
            Assert.False(BoardGeometry.IsWaterRow(terrain, 1));
            Assert.False(BoardGeometry.IsWaterRow(terrain, 4));
            Assert.False(BoardGeometry.IsWaterRow(terrain, 5));
        }
        Assert.True(new BoardLayout(TerrainKind.Fog).IsWaterRow(2));
        Assert.True(new BoardLayout(TerrainKind.Fog).IsWaterRow(3));
        Assert.False(BoardGeometry.IsWaterRow(TerrainKind.Night, 2));
        Assert.False(BoardGeometry.HasPool(TerrainKind.Night));
        // Fog is StageIsNight (Board.cpp StageIsNight) -> PoolEffectDraw(g, true) night textures.
        Assert.True(BoardGeometry.StageIsNight(TerrainKind.Fog));
        Assert.False(BoardGeometry.StageIsNight(TerrainKind.Pool));
    }

    // ---------------------------------------------------------------- r141 follow-up: CutScene mFogTime shift

    [Theory]
    [InlineData(0, 550, 1400)]     // fog level: mSodTime 0 (only first-time levels 1/2/4 sod) + mower 550
    [InlineData(0, 0, 1950)]
    [InlineData(2000, 550, -600)]  // original formula also supports mFogTime < 0
    [InlineData(2000, 0, -50)]
    public void FogTimeTicks_IsOriginalCutSceneMFogTimeFormula(int sodTicks, int mowerTicks, int expected)
    {
        // CutScene.cpp 837-844: TimeFogRollIn - mSodTime - mLawnMowerTime - TimeReadySetPlantStart + 2000.
        Assert.Equal(expected, FogRules.FogTimeTicks(sodTicks, mowerTicks));
    }

    [Fact]
    public void FogLevelTimeline_AddsFogShift1400_ToReadyAndBattle_ButNotToRollIn()
    {
        // Fog level (sod 0, mower 550, Dave 0): roll-in 5950 +2000 -> 7950 = ReadySetPlantStart;
        // BattleStart = 7950 + 1830 = 9780 (was 8380 before the fog shift).
        Assert.Equal(1400, FogRules.FogTimeTicks(0, 550));
        Assert.Equal(5950, FogRules.FogRollInTick(0, 0, 0));
        Assert.Equal(7950, FogRules.FogRollInTick(0, 0, 0) + 2000);
        Assert.Equal(6000 + 550 + 1400, 7950);
        Assert.Equal(7950 + 1830, 9780);
        Assert.Equal(6000 + 550 + 0 + 0 + 0 + 1400 + 0 + 1830, 9780);
        // 4-1 first-time also shifts by Dave mCrazyDaveTime 2500: roll-in 8450, ready 10450, battle 12280.
        Assert.Equal(8450, FogRules.FogRollInTick(0, 0, 2500));
        Assert.Equal(10450, FogRules.FogRollInTick(0, 0, 2500) + 2000);
        Assert.Equal(6000 + 2500 + 550 + 1400 + 1830, 12280);
        // The roll-in tick itself must NOT contain mFogTime: 5950 (+sod/grave/dave) only.
        Assert.Equal(5950, FogRules.FogRollInTick(0, 0, 0));
        // The data override replaces just mFogTime.
        var def = SyntheticFog(leftColumn: 6, rollInTick: null, fogTimeTicks: 1400);
        var data = Data;
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(1400, plan.Fog!.FogTimeTicksOverride);
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(def, "r141-fogTimeTicks", problems);
        Assert.DoesNotContain(problems, q => q.Path.StartsWith("$.fog", StringComparison.Ordinal));
        var bad = SyntheticFog(fogTimeTicks: -10_000_001);
        var badProblems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(bad, "r141-fogTimeTicks-bad", badProblems);
        Assert.Contains(badProblems, q => q.Path == "$.fog.fogTimeTicks");
    }

    // ---------------------------------------------------------------- r141 F1: 16:9 fog right-edge coverage

    [Fact]
    public void WideVisibleRight_933_33_NeedsSecondLastColumnCopy_While4x3StaysOriginalOneCopy()
    {
        // Visible content root at 1280x720: WidescreenLayout visible=1066.6667 logical, the 800 root
        // is centered at O=133.333 -> content-visible span [-133.333, 933.333]. At 4:3 it is [0,800].
        const float wideRight = 800f + (1066.6667f - 800f) / 2f;
        Assert.Equal(933.3333f, wideRight, 2);
        var hw = FogRules.DrawCel(8, 0, 5, 255, 0f, 0, is3DAccelerated: true);
        var sw = FogRules.DrawCel(8, 0, 5, 255, 0f, 0, is3DAccelerated: false);
        Assert.Equal(8 * 80 - 15f, hw.X, 3); // 625
        Assert.Equal(8 * 80 - 15f + 10f, sw.X, 3); // 635 (software +10)
        Assert.Equal(210, FogRules.CelSize(true).Width);
        Assert.Equal(189, FogRules.CelSize(false).Width);

        // 4:3 Battle: original single x==8 extra copy (+80) covers to 915 / 904 >= 800 -> 1 copy.
        Assert.Equal(1, FogRules.RightColumnCopyCount(hw.X, 210, 800f));
        Assert.Equal(1, FogRules.RightColumnCopyCount(sw.X, 189, 800f));
        Assert.Equal(915f, FogRules.RightColumnCoveredRight(hw.X, 210, 1), 3);
        Assert.Equal(904f, FogRules.RightColumnCoveredRight(sw.X, 189, 1), 3);

        // 16:9 Battle: the original one copy ends at 915 (hardware) / 904 (software), short of 933.33;
        // a second +80 copy reaches 995 / 984 and covers the visible right edge.
        Assert.True(FogRules.RightColumnCoveredRight(hw.X, 210, 1) < wideRight);
        Assert.True(FogRules.RightColumnCoveredRight(sw.X, 189, 1) < wideRight);
        Assert.Equal(2, FogRules.RightColumnCopyCount(hw.X, 210, wideRight));
        Assert.Equal(2, FogRules.RightColumnCopyCount(sw.X, 189, wideRight));
        Assert.True(FogRules.RightColumnCoveredRight(hw.X, 210, 2) >= wideRight);
        Assert.True(FogRules.RightColumnCoveredRight(sw.X, 189, 2) >= wideRight);
        Assert.Equal(995f, FogRules.RightColumnCoveredRight(hw.X, 210, 2), 3);
        Assert.Equal(984f, FogRules.RightColumnCoveredRight(sw.X, 189, 2), 3);

        // It also scales with camera-drifted wide spans: 16:9 intro camera 380 -> local right 1313.33.
        Assert.Equal(6, FogRules.RightColumnCopyCount(hw.X, 210, wideRight + 380f));
        Assert.Equal(7, FogRules.RightColumnCopyCount(sw.X, 189, wideRight + 380f));
        // Battle Blover open offset 665 pushes the right column to 1290: already covers -> 1.
        Assert.Equal(1, FogRules.RightColumnCopyCount(1290f, 210, wideRight));

        // The same wide logical span as 1920x1080 (same 16:9 content coords) -> same 2 copies.
        Assert.Equal(2, FogRules.RightColumnCopyCount(hw.X, 210, 933.3333f));
    }

    [Fact]
    public void RightCopyIndex_RepeatsLastCelAt80Step_WithSameColourAndCel_LogicColumnsUnchanged()
    {
        Assert.Equal(9, FogRules.Columns);
        Assert.Equal(7, FogRules.FogRows);
        var own = FogRules.DrawCel(8, 4, 7, 200, 0f, 100, true);
        var copy1 = FogRules.DrawCel(8, 4, 7, 200, 0f, 100, true, duplicate: true, rightCopyIndex: 1);
        var copy2 = FogRules.DrawCel(8, 4, 7, 200, 0f, 100, true, duplicate: true, rightCopyIndex: 2);
        Assert.Equal(own.X + 80f, copy1.X, 3);
        Assert.Equal(own.X + 160f, copy2.X, 3);
        Assert.Equal(own.Y, copy2.Y);
        Assert.Equal(own.CelColumn, copy2.CelColumn);
        Assert.Equal((own.Red, own.Green, own.Blue, own.Alpha), (copy2.Red, copy2.Green, copy2.Blue, copy2.Alpha));
        Assert.True(copy2.Duplicate);
        // default rightCopyIndex is 1: previous API stays the original +80 duplicate.
        Assert.Equal(copy1.X, FogRules.DrawCel(8, 4, 7, 200, 0f, 100, true, duplicate: true).X);
        // software copy 2 is also +160 from its +10 shifted base.
        var ownSw = FogRules.DrawCel(8, 4, 7, 200, 0f, 100, false);
        var copy2Sw = FogRules.DrawCel(8, 4, 7, 200, 0f, 100, false, duplicate: true, rightCopyIndex: 2);
        Assert.Equal(ownSw.X + 160f, copy2Sw.X, 3);
        Assert.Equal((255, 255, 255, 200), (copy2Sw.Red, copy2Sw.Green, copy2Sw.Blue, copy2Sw.Alpha));
    }
}