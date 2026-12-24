using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class ProjectileShadowTests
{
    // 1.0.0.1051: Projectile::ProjectileInitialize FUN_0046c730 stores
    // mShadowY (+0x4C) = Board::GridToPixelY(aGridX, row) + 67.0 (VA 0x679958).
    [Fact]
    public void PeaShadowUsesOriginalGroundRowAnchor_NotFlightY()
    {
        const int row = 2;
        var rowY = BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
        Assert.Equal(280f, rowY);

        var shadowY = ProjectileShadow.InitialShadowY(181.6f, row, TerrainKind.Day);
        Assert.Equal(347f, shadowY);
        Assert.Equal(rowY + 67f, shadowY);

        // Old rowY+40 anchor: 320 => 27 px too high and touching the 28x28 pea image
        // (image top-left = mPosX/mPosY at the muzzle, y=292.7 on 1-1 row 2).
        Assert.Equal(27f, shadowY - (rowY + 40f));
        Assert.True(shadowY > 292.7f + 28f);

        Assert.True(ProjectileShadow.TryAnchor("PEA", 344.77f, shadowY, row, TerrainKind.Day,
            spawnedOnHighGround: false, out var anchor));
        // DrawShadow FUN_0046e8c0 PEA branch: x = mPosX + 3.0, y = mShadowY, scale 1, day cel 0.
        Assert.Equal(347.77f, anchor.X, 3);
        Assert.Equal(347f, anchor.Y, 3);
        Assert.Equal(1f, anchor.ScaleX, 3);
        Assert.Equal(1f, anchor.ScaleY, 3);
        Assert.Equal(0, anchor.CelCol);
    }

    [Fact]
    public void SnowPeaShadowUsesMinusOneAndScaleOnePointThree()
    {
        var shadowY = ProjectileShadow.InitialShadowY(181.6f, 2, TerrainKind.Day);
        Assert.True(ProjectileShadow.TryAnchor("SNOW_PEA", 344.77f, shadowY, 2, TerrainKind.Day,
            spawnedOnHighGround: false, out var anchor));
        Assert.Equal(343.77f, anchor.X, 3);
        Assert.Equal(347f, anchor.Y, 3);
        Assert.Equal(1.3f, anchor.ScaleX, 3);
        Assert.Equal(1.3f, anchor.ScaleY, 3);
        Assert.Equal(0, anchor.CelCol);
    }

    [Fact]
    public void NightAndFogUseSecondPeaShadowCel()
    {
        Assert.Equal(1, ProjectileShadow.CelCol(TerrainKind.Night));
        Assert.Equal(1, ProjectileShadow.CelCol(TerrainKind.Fog));
        Assert.Equal(0, ProjectileShadow.CelCol(TerrainKind.Day));
        Assert.Equal(0, ProjectileShadow.CelCol(TerrainKind.Pool));
        Assert.Equal(0, ProjectileShadow.CelCol(TerrainKind.Roof));

        ProjectileShadow.TryAnchor("PEA", 300f, 347f, 2, TerrainKind.Night, false, out var night);
        Assert.Equal(1, night.CelCol);
        Assert.Equal(3f, night.X - 300f, 3);
    }

    [Fact]
    public void PuffAndUnsupportedProjectilesDrawNoPeaShadow()
    {
        Assert.False(ProjectileShadow.HasShadow("PUFF"));
        Assert.False(ProjectileShadow.HasShadow("CABBAGE"));
        Assert.False(ProjectileShadow.TryAnchor("PUFF", 300f, 347f, 2, TerrainKind.Day, false, out _));
    }

    [Fact]
    public void FlatRowsDoNotFollowSlopeOrApplyHighGroundOnDay()
    {
        var shadowY = ProjectileShadow.InitialShadowY(120f, 2, TerrainKind.Day);
        // Same y after the pea advances across multiple columns on a flat day row.
        var moved = ProjectileShadow.StepShadowY(shadowY, 200f, 203.33f, 2, TerrainKind.Day);
        Assert.Equal(shadowY, moved);
        // Day board cols >=4 are ordinary grass: no roof high-ground -30 adjustment.
        Assert.False(ProjectileShadow.IsHighGround(TerrainKind.Day, 400f, 2));
        ProjectileShadow.TryAnchor("PEA", 400f, shadowY, 2, TerrainKind.Day, false, out var anchor);
        Assert.Equal(347f, anchor.Y, 3);
        Assert.Equal(403f, anchor.X, 3);
    }

    [Fact]
    public void RoofShadowStartsAtGridPlus67Minus12_FollowsSlope_WithNoHighGroundStep()
    {
        // Board.cpp 8959-9002 roof row2 col1 = 2*85 + (5-1)*20 + 80 - 10 = 320;
        // ProjectileInitialize adds 67 and the x<480 roof lift -12 -> 375.
        Assert.Equal(375f, ProjectileShadow.InitialShadowY(120f, 2, TerrainKind.Roof));
        // GetPosYBasedOnRow on the roof follows the 0.25 px/px slope under roof x<440.
        var y0 = ProjectileShadow.InitialShadowY(200f, 2, TerrainKind.Roof);
        var y1 = ProjectileShadow.StepShadowY(y0, 200f, 203.33f, 2, TerrainKind.Roof);
        var expectedDelta = 0.25f * (200f - 203.33f);
        Assert.InRange(y1 - y0, expectedDelta - 0.001f, expectedDelta + 0.001f);
        Assert.InRange(y1 - y0, -0.834f, -0.831f);

        // Roof rows are all PLANTROW_NORMAL (Board.cpp 1063-1071): there is no
        // GRIDSQUARE_HIGH_GROUND cell, so no -30 DrawShadow hand-off at cols 4..8.
        Assert.False(ProjectileShadow.IsHighGround(TerrainKind.Roof, 370f, 2));
        ProjectileShadow.TryAnchor("PEA", 370f, y0, 2, TerrainKind.Roof, spawnedOnHighGround: false, out var crossing);
        Assert.Equal(y0, crossing.Y, 3);
        Assert.Equal(373f, crossing.X, 3);
        // Source InitialShadowY at x=400 (gridX4, row2): GridToPixelY=260; +67-12=315.
        var highY = ProjectileShadow.InitialShadowY(400f, 2, TerrainKind.Roof);
        Assert.Equal(315f, highY, 3);
        Assert.False(ProjectileShadow.IsHighGround(TerrainKind.Roof, 400f, 2));
        ProjectileShadow.TryAnchor("PEA", 500f, highY, 2, TerrainKind.Roof, spawnedOnHighGround: false, out var staying);
        Assert.Equal(highY, staying.Y, 3);
        Assert.Equal(503f, staying.X, 3);
        // DrawShadow's +-30 transition branch is kept verbatim (Projectile.cpp 1089-1096);
        // with no high-ground cell live roof spawns never set the flag true. A synthetic
        // stale mOnHighGround=true would still add +30 exactly as source does.
        ProjectileShadow.TryAnchor("PEA", 500f, highY, 2, TerrainKind.Roof, spawnedOnHighGround: true, out var staleFlag);
        Assert.Equal(highY + 30f, staleFlag.Y, 3);
    }
}
