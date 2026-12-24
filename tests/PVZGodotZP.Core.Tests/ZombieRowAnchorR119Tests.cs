using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r119 global zombie row-Y regression: source PvZ-Portable Zombie::GetPosYBasedOnRow
/// samples Board::GetPosYBasedOnRow(mPosX+40,row)-30. Every on-board zombie uses that logical
/// mPosY (ActorInstance.Y); flat day/night rows are 100px, pool/fog rows 85px and the roof
/// follows its X slope. These tests intentionally use an independent source formula.</summary>
public class ZombieRowAnchorR119Tests
{
    private static readonly string[] All14 =
    {
        "Z_01","Z_02","Z_03","Z_04","Z_05","Z_06","Z_07","Z_08","Z_09","Z_10",
        "Z_12","Z_13","Z_14","Z_15",
    };

    /// <summary>Independent PvZ-Portable transcription (Zombie.cpp 8006-8030; Board.cpp 8943-9001).</summary>
    private static float SourceZombieY(TerrainKind terrain, float posX, int row)
    {
        var sampleX = posX + 40f;
        float boardY;
        if (terrain == TerrainKind.Roof)
        {
            // Board.cpp 1063-1071/1089-1092: roof plant rows are all NORMAL (no high-ground
            // lift). GridToPixelY(8,row) = row*85 + 80 - 10; the board slope samples x+40.
            boardY = row * 85f + 80f - 10f + (sampleX < 440f ? (440f - sampleX) * 0.25f : 0f);
        }
        else if (terrain is TerrainKind.Pool or TerrainKind.Fog)
        {
            boardY = row * 85f + 80f;
        }
        else
        {
            boardY = row * 100f + 80f;
        }
        return boardY - 30f;
    }

    public static IEnumerable<object[]> Terrains()
    {
        yield return new object[] { TerrainKind.Day, 5 };
        yield return new object[] { TerrainKind.Night, 5 };
        yield return new object[] { TerrainKind.Pool, 6 };
        yield return new object[] { TerrainKind.Fog, 6 };
        yield return new object[] { TerrainKind.Roof, 5 };
    }

    [Fact]
    public void SourceRowHeights_DayNight100_PoolFog85_RoofSlope85()
    {
        Assert.Equal(5, BoardGeometry.RowsFor(TerrainKind.Day));
        Assert.Equal(5, BoardGeometry.RowsFor(TerrainKind.Night));
        Assert.Equal(6, BoardGeometry.RowsFor(TerrainKind.Pool));
        // PvZ-Portable Board.cpp:8734-8742 StageHasPool/StageHas6Rows include BACKGROUND_4_FOG.
        Assert.Equal(6, BoardGeometry.RowsFor(TerrainKind.Fog));
        Assert.Equal(5, BoardGeometry.RowsFor(TerrainKind.Roof));
        for (var row = 0; row < 5; row++)
        {
            Assert.Equal(50f + row * 100f, SourceZombieY(TerrainKind.Day, 500f, row));
            Assert.Equal(50f + row * 100f, SourceZombieY(TerrainKind.Night, 500f, row));
            Assert.Equal(40f + row * 85f, SourceZombieY(TerrainKind.Roof, 600f, row));
        }
        for (var row = 0; row < 6; row++)
        {
            Assert.Equal(50f + row * 85f, SourceZombieY(TerrainKind.Pool, 500f, row));
            Assert.Equal(50f + row * 85f, SourceZombieY(TerrainKind.Fog, 500f, row));
        }
    }

    [Theory]
    [MemberData(nameof(Terrains))]
    public void EveryImplementedZombie_SpawnsAtOriginalMPosY(TerrainKind terrain, int rows)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x119u) { Terrain = terrain };
        long handle = 100;
        foreach (var id in All14)
        {
            var definition = catalog.Get(id);
            Assert.Equal(ActorImplementationStatus.Implemented, definition.Status);
            // Pass a deliberately stale y (rowTop-40) exactly like old callers/probes did.
            var row = terrain == TerrainKind.Pool ? 2 : 2;
            var x = 520f;
            var staleY = BoardGeometry.GridToPixelY(0, row, terrain) - 40f;
            var zombie = ActorSimulation.Spawn(catalog, definition, handle++, x, staleY, row, 0, true, host);
            var expected = SourceZombieY(terrain, x, row);
            Assert.True(expected == zombie.Y, $"{id}/{terrain}: actor.Y={zombie.Y}, source mPosY={expected}");
            Assert.Equal(expected, host.GetZombieRowY(x, row));
        }
    }

    [Fact]
    public void Spawn_AfterRolledX_UsesActualRolledX_ForRoofSlope()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x119A) { Terrain = TerrainKind.Roof };
        var zombie = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 1199, 0f, 0f, 2, 0, true, host,
            rollInitializeSpawnX: true);
        Assert.InRange(zombie.X, 780f, 819f);
        Assert.Equal(SourceZombieY(TerrainKind.Roof, zombie.X, 2), zombie.Y);
        Assert.Equal(210f, zombie.Y); // x+40 >= 440, mPosY=row*85+40
    }

    [Fact]
    public void FlatRows_KeepZombieY_AfterWalkingTicks_AndOld40OffsetIsRejected()
    {
        foreach (var (terrain, rows) in new[] { (TerrainKind.Day, 5), (TerrainKind.Night, 5), (TerrainKind.Pool, 6), (TerrainKind.Fog, 6) })
        {
            var host = new NullActorHost(0x119B) { Terrain = terrain };
            var catalog = ActorCatalog.LoadEmbedded();
            for (var row = 0; row < rows; row++)
            {
                var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 5000 + row, 520f, 0f, row, 0, true, host);
                var expected = SourceZombieY(terrain, z.X, row);
                Assert.Equal(expected, z.Y);
                Assert.NotEqual(BoardGeometry.GridToPixelY(0, row, terrain) - 40f, z.Y);
                for (var t = 0; t < 12; t++) ActorSimulation.Step(z, host);
                Assert.Equal(expected, z.Y);
            }
        }
    }

    [Fact]
    public void RoofWalk_UsesOriginalSlopeSample_AndMaxOnePixelStep_NoSnap()
    {
        var host = new NullActorHost(0x119C) { Terrain = TerrainKind.Roof };
        var catalog = ActorCatalog.LoadEmbedded();
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 7001, 600f, 0f, 2, 0, true, host);
        Assert.Equal(210f, z.Y);
        // Force a target-Y gap without changing Y (same effect as a large sudden roof slope delta).
        z.X = 100f;
        var y0 = z.Y;
        ActorSimulation.Step(z, host);
        var desired = SourceZombieY(TerrainKind.Roof, z.X, 2);
        Assert.True(desired - y0 > 1f, $"desired={desired}, y0={y0}");
        Assert.Equal(y0 + 1f, z.Y, 3); // exactly the source max step; no snap to desired
        for (var i = 0; i < 120; i++) ActorSimulation.Step(z, host);
        Assert.True(MathF.Abs(z.Y - SourceZombieY(TerrainKind.Roof, z.X, 2)) <= 1.0f,
            $"roof mPosY should track continuous slope: y={z.Y}, desired={SourceZombieY(TerrainKind.Roof, z.X, 2)}");
        // Crossing the 440 boundary from the right makes desiredY increase at <= .25 px per .23-.37 X px.
        var host2 = new NullActorHost(0x119D) { Terrain = TerrainKind.Roof };
        var z2 = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 7002, 420f, 0f, 2, 0, true, host2);
        var expected = z2.Y;
        for (var t = 0; t < 200; t++)
        {
            ActorSimulation.Step(z2, host2);
            var d = SourceZombieY(TerrainKind.Roof, z2.X, 2);
            var before = expected;
            expected = BoardGeometry.StepZombiePosY(before, d);
            Assert.Equal(expected, z2.Y, 3);
        }
        Assert.True(z2.X >= 340f, $"test sanity x={z2.X}");
        Assert.True(z2.X < 400f, $"test should cross x<400 slope entry: x={z2.X}");
        Assert.True(z2.Y > 180f); // real slope response after crossing, not flat row constant
    }

    [Theory]
    [InlineData(0f, 5f, 1f)]
    [InlineData(5f, 0f, 4f)]
    [InlineData(3f, 3.25f, 3.25f)]
    [InlineData(3.25f, 3f, 3.0f)]
    public void StepZombiePosY_IsAtMostOnePixel(float current, float desired, float expected)
        => Assert.Equal(expected, BoardGeometry.StepZombiePosY(current, desired), 4);

    [Fact]
    public void RoofZombieY_SourceTable_AllRowsAtSamples()
    {
        foreach (var x in new[] { 0f, 100f, 250f, 399f, 400f, 500f, 780f })
        {
            for (var row = 0; row < 5; row++)
            {
                var expected = SourceZombieY(TerrainKind.Roof, x, row);
                Assert.Equal(expected, BoardGeometry.GetZombiePosYBasedOnRow(x, row, TerrainKind.Roof));
            }
        }
        // E.g. row2 at mX100 (sample 140): 170+70+75-30 = 285; x600: 170+70-30 = 210.
        // Roof has no high-ground lift: the old 255/180 were 30 px too high.
        Assert.Equal(285f, SourceZombieY(TerrainKind.Roof, 100f, 2));
        Assert.Equal(210f, SourceZombieY(TerrainKind.Roof, 600f, 2));
    }

    [Fact]
    public void ExplosionBodyRect_UsesMPosYAndAltitude_NotOldPlus40()
    {
        // Day row2: mPosY=250. Ground top is State.Y=250; in-pool altitude -40 moves body top
        // to 290 (GetDrawPos bodyY=-mAltitude). Old code used State.Y+40 with State.Y=240 =>280.
        const float cx = 350f, cy = 250f, radius = 10f; // inside zX+36..zX+78
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, radius, 300f, 250f));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, radius, 300f, 250f, ZombieBodySpan.Default, 0f));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx - 200f, cy, radius, 300f, 250f));
        // Raise the zombie 40 px via negative pool altitude: its visible rect top is Y - (-40)=290.
        // At world Y380 the ground body [250..365] is too high; the risen body [290..405] hits.
        var spec = new AreaDamageSpec(350f, 380f, 1f, 2, 0, 10);
        Assert.True(AreaDamageFilter.Hits(in spec, 300f, 250f, 2, ZombieBodySpan.Default, -40f));
        Assert.False(AreaDamageFilter.Hits(in spec, 300f, 250f, 2, ZombieBodySpan.Default, 0f));
        // The altitude overload is what keeps this from regressing to a constant Y+40 surrogate.
        Assert.True(ExplosionGeometry.OverlapsZombieBody(350f, 380f, 1f, 300f, 250f, ZombieBodySpan.Default, -40f));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(350f, 380f, 1f, 300f, 250f, ZombieBodySpan.Default, 0f));
    }
}
