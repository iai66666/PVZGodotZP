using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>World-space top-left anchor of the IMAGE_PEA_SHADOWS cel and its source scale/cel.</summary>
public readonly record struct ProjectileShadowAnchor(float X, float Y, float ScaleX, float ScaleY, int CelCol);

/// <summary>
/// Original 1.0.0.1051 projectile ground-shadow geometry, used by PEA / SNOW_PEA (and ZOMBIE_PEA).
///
/// Projectile::ProjectileInitialize (FUN_0046c730, r13_dis_proj_ctor.txt 0x46c79b..0x46c7d1)
/// stores mShadowY (+0x4C) = Board::GridToPixelY(aGridX, theRow) + 67.0 (double at VA 0x679958),
/// with a -12.0 (VA 0x6794c0) roof offset when the spawn X is left of 480. It is a ground-row
/// value, not the projectile flight height mPosY (+0x34).
///
/// Projectile::UpdateMotion (r12-award PvZ-Portable Projectile.cpp:741-776) keeps mShadowY
/// fixed on flat rows and adds the roof slope height change each tick. UpdateNormalMotion
/// advances a straight pea by 3.33 px on X only, so its mPosY / image top-left stay at the
/// muzzle height while the 28x28 image is drawn top-left at (mPosX, mPosY).
///
/// Projectile::DrawShadow (FUN_0046e8c0, r13_dis_projectile.txt 0x46e8c0..0x46eb1b) draws
/// IMAGE_PEA_SHADOWS (42x9 strip; two cels, 21x9 each) with its top-left at:
///   PEA / ZOMBIE_PEA: x = mPosX + 3.0 (VA 0x679330), y = mShadowY, scale 1.0
///   SNOW_PEA:         x = mPosX - 1.0, y = mShadowY, scale 1.3 (0x3fa66666)
/// plus the high-ground hand-off (HIGH_GROUND_HEIGHT=30) and the night cel (col 1).
/// The old rowY+40 anchor was 27 px too high on day rows and overlapped the pea image.
/// </summary>
public static class ProjectileShadow
{
    /// <summary>_DAT_00679958 = 67.0 added to GridToPixelY in ProjectileInitialize.</summary>
    public const float GroundOffsetY = 67f;
    /// <summary>_DAT_006794c0 = 12.0 roof shadow lift for spawn X &lt; 480 (_DAT_00679950).</summary>
    public const float RoofLiftY = 12f;
    public const float RoofLiftMaxX = 480f;
    public const int NightCelCol = 1;

    public readonly record struct Style(float OffsetX, float ScaleX, float ScaleY);

    /// <summary>DrawShadow switch: PEA/ZOMBIE_PEA +3 x scale 1; SNOW_PEA -1 x scale 1.3.</summary>
    public static bool TryStyle(string? projectileId, out Style style)
    {
        switch (projectileId?.ToUpperInvariant())
        {
            case "PEA":
            case "ZOMBIE_PEA":
                style = new Style(3f, 1f, 1f);
                return true;
            case "SNOW_PEA":
                style = new Style(-1f, 1.3f, 1.3f);
                return true;
            default:
                style = default;
                return false;
        }
    }

    public static bool HasShadow(string? projectileId) => TryStyle(projectileId, out _);

    /// <summary>Night / fog boards use IMAGE_PEA_SHADOWS cel column 1 (DrawShadow 0x46e95a).</summary>
    public static int CelCol(TerrainKind terrain) =>
        BoardGeometry.StageIsNight(terrain) ? NightCelCol : 0;

    /// <summary>
    /// Board::mGridSquareType[x][row] == GRIDSQUARE_HIGH_GROUND (Board.cpp 1089-1092).
    /// The grid type is set only from a PLANTROW_HIGH_GROUND row; no source board assigns
    /// such a row. Roof rows 0..4 are all PLANTROW_NORMAL (Board.cpp 1063-1071), so this is
    /// false for every roof cell (and every other terrain in this port). The old roof
    /// columns 4..8 assumption was a 30 px error. Uses DrawShadow's PixelToGridXKeepOnBoard
    /// position (Projectile.cpp 1083).
    /// </summary>
    public static bool IsHighGround(TerrainKind terrain, float x, int row)
    {
        var gridX = Math.Max(0, BoardGeometry.PixelToGridX((int)x));
        return BoardGeometry.IsHighGround(terrain, gridX, row);
    }

    /// <summary>
    /// ProjectileInitialize mShadowY: GridToPixelY(PixelToGridXKeepOnBoard(spawnX), row) + 67,
    /// minus 12 on roof when spawnX &lt; 480. For day/night flat rows this is rowY + 67.
    /// </summary>
    public static float InitialShadowY(float spawnX, int row, TerrainKind terrain)
    {
        var gridX = Math.Max(0, BoardGeometry.PixelToGridX((int)spawnX));
        var y = BoardGeometry.GridToPixelY(gridX, row, terrain) + GroundOffsetY;
        if (terrain == TerrainKind.Roof && spawnX < RoofLiftMaxX)
            y -= RoofLiftY;
        return y;
    }

    /// <summary>
    /// UpdateMotion slope hand-off: mShadowY += GetPosYBasedOnRow(newX,row) - GetPosYBasedOnRow(oldX,row).
    /// Only the roof has a slope in the original board; every other terrain is a no-op.
    /// </summary>
    public static float StepShadowY(float shadowY, float oldX, float newX, int row, TerrainKind terrain)
    {
        if (terrain != TerrainKind.Roof)
            return shadowY;
        return shadowY + BoardGeometry.GetPosYBasedOnRow(newX, row, terrain)
                       - BoardGeometry.GetPosYBasedOnRow(oldX, row, terrain);
    }

    /// <summary>
    /// Resolve the DrawShadow top-left in world space from the projectile's mPosX, tracked
    /// mShadowY, row and spawn high-ground flag. Returns false for types not drawing
    /// IMAGE_PEA_SHADOWS in this slice (PUFF returns early in the original too). Source
    /// DrawShadow 1089-1096 still has the +-30 hand-off for mOnHighGround transitions; it is
    /// kept verbatim below, but no board in this port creates a high-ground cell, so live
    /// roof projectiles always spawn with the flag false and never take that branch.
    /// </summary>
    public static bool TryAnchor(string? projectileId, float x, float shadowY, int row, TerrainKind terrain,
        bool spawnedOnHighGround, out ProjectileShadowAnchor anchor)
    {
        if (!TryStyle(projectileId, out var style))
        {
            anchor = default;
            return false;
        }

        return TryAnchor(style, x, shadowY, row, terrain, spawnedOnHighGround, out anchor);
    }

    /// <summary>r60 class-based entry: the BattleProjectile subclass supplies its own style (pea / snow).</summary>
    public static bool TryAnchor(Style style, float x, float shadowY, int row, TerrainKind terrain,
        bool spawnedOnHighGround, out ProjectileShadowAnchor anchor)
    {

        var nowOnHighGround = IsHighGround(terrain, x, row);
        var y = shadowY;
        if (spawnedOnHighGround && !nowOnHighGround)
            y += BoardGeometry.HighGroundHeight;
        else if (!spawnedOnHighGround && nowOnHighGround)
            y -= BoardGeometry.HighGroundHeight;

        anchor = new ProjectileShadowAnchor(x + style.OffsetX, y, style.ScaleX, style.ScaleY, CelCol(terrain));
        return true;
    }
}
