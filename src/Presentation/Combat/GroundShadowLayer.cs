using System;
using System.Collections.Generic;
using Godot;

namespace PVZGodotZP.Presentation.Combat;

/// <summary>One ground shadow's source top-left point in world space.</summary>
public readonly record struct GroundShadowItem(
    float X,
    float Y,
    float ScaleX,
    float ScaleY,
    GroundShadowKind Kind,
    int CelCol = 0);

public enum GroundShadowKind
{
    /// <summary>
    /// Zombie::DrawShadow normal branch: world top-left (mPosX+23, mPosY+92) for scale 1. The
    /// bridge supplies world anchors: state.X/Y stays logical raw mPos and the actor data's
    /// visualRootOffset (r42: +15,-8 = Zombie::UpdateReanim FUN_0052C310 body overlay origin)
    /// plus actor-local shadow offset (+8,+100 for Z_01..Z_04) gives mPos+(23,92). The ground
    /// layer draws below every actor and is never parented to the moving Sprite.
    /// </summary>
    Zombie,
    /// <summary>
    /// Projectile::DrawShadow FUN_0046e8c0: IMAGE_PEA_SHADOWS top-left at (mPosX+3, mShadowY).
    /// mShadowY = GridToPixelY(row)+67 on flat day rows (rowY+67), never the flight Y.
    /// </summary>
    Pea,
    /// <summary>Snow pea: (mPosX-1, mShadowY), scale 1.3 on both axes.</summary>
    SnowPea,
}

/// <summary>
/// Board::Draw's RENDER_LAYER_GROUND+3 items: zombie and projectile shadows are drawn
/// before every plant/zombie, not as children of the moving actor. The scene bridge
/// installs this node under EntityRoot (z below EntityLayer) and feeds it world-space
/// anchors; it never uses the projectile's flight height.
/// </summary>
public partial class GroundShadowLayer : Node2D
{
    /// <summary>IMAGE_PLANTSHADOW for zombie ground shadows on ordinary daytime boards.</summary>
    public Texture2D? PlantShadow { get; set; }
    /// <summary>IMAGE_PLANTSHADOW2 selected for zombie shadows when StageIsNight is true.</summary>
    public Texture2D? NightPlantShadow { get; set; }
    /// <summary>Original Board::StageIsNight (project terrain: Night/Fog), supplied by the bridge.</summary>
    public bool StageIsNight { get; set; }
    /// <summary>Active zombie-shadow cel; nights use NightPlantShadow, with day as a missing-asset fallback.</summary>
    public Texture2D? ActiveZombieShadow => StageIsNight && NightPlantShadow is not null ? NightPlantShadow : PlantShadow;
    public Texture2D? PeaShadow { get; set; }
    public Func<IReadOnlyList<GroundShadowItem>>? Source { get; set; }

    public override void _Process(double delta)
    {
        _ = delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Source is null)
            return;
        var zombieShadow = ActiveZombieShadow;
        foreach (var item in Source())
        {
            switch (item.Kind)
            {
                case GroundShadowKind.Zombie:
                    if (zombieShadow is null)
                        continue;
                    DrawTopLeft(zombieShadow, item);
                    break;
                case GroundShadowKind.Pea:
                case GroundShadowKind.SnowPea:
                    if (PeaShadow is null)
                        continue;
                    DrawPeaCel(item);
                    break;
            }
        }
    }

    /// <summary>
    /// FUN_005127C0 builds a scale matrix with m02/m12 = the passed point, so the image is
    /// anchored by its top-left, not its center. plantshadow.png already bakes the ellipse
    /// inside an 86x36 canvas (alpha bbox x=12..75,y=4..31); centering would shift every
    /// shadow 43 px left and 18 px up.
    /// </summary>
    private void DrawTopLeft(Texture2D texture, in GroundShadowItem item)
    {
        var size = new Vector2(texture.GetWidth(), texture.GetHeight())
                   * new Vector2(item.ScaleX, item.ScaleY);
        DrawTextureRect(texture, new Rect2(new Vector2(item.X, item.Y), size), false);
    }

    private void DrawPeaCel(in GroundShadowItem item)
    {
        // IMAGE_PEA_SHADOWS is a 2-cel strip (0 day, 1 night), 21x9 per cel.
        var celWidth = PeaShadow!.GetWidth() / 2f;
        var celHeight = PeaShadow.GetHeight();
        var celCol = Mathf.Clamp(item.CelCol, 0, 1);
        var size = new Vector2(celWidth, celHeight) * new Vector2(item.ScaleX, item.ScaleY);
        DrawTextureRectRegion(PeaShadow, new Rect2(new Vector2(item.X, item.Y), size),
            new Rect2(celWidth * celCol, 0f, celWidth, celHeight));
    }
}
