using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Combat;

/// <summary>One ground shadow's source draw-parameter point in world space (X,Y).</summary>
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
    /// Zombie::DrawShadow: PvzpDrawImageCenterScaledF(cel, aShadowOffsetX, aShadowOffsetY+92,
    /// aScale) with aScale=mScaleZombie. X/Y are the world draw parameter: state.X/Y stays
    /// logical raw mPos; + visualRootOffset (r42 base +15,-8; r60 Z_05 (9,-19), Z_08 (15,-24))
    /// + actor-local spec offset (Z_01..04 (8,100), Z_06 (14,104), Z_07 (8,100), Z_08 (26,116),
    /// Z_05 (21,111), dancers (4,100) at scale .8). Scale 1: parameter is the drawn top-left.
    /// Other scales: the unscaled 86x36 cel centre stays at parameter+(43,18) and the drawn
    /// top-left is parameter + (43,18)*(1-scale). The ground layer draws below every actor
    /// and is never parented to the moving Sprite.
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
                    DrawZombieShadow(zombieShadow, item);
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
    /// Zombie::DrawShadow FUN_005340C0 calls PvzpDrawImageCenterScaledF (PvzpCommon.cpp:799-824):
    /// for scale 1 the early DrawImageF path makes (X,Y) the top-left; for any other scale the
    /// matrix translation is the unscaled cel centre (pos+43,18) and the vertices are scaled
    /// ±cel/2, so the drawn top-left is pos + (43,18)*(1-scale). Same root as ActorShadow's
    /// PvzpDrawImageCelCenterScaledF (r60 F11): keeps Z_09/Z_10 (scale .8) centres fixed.
    /// Projectile shadows are drawn by the separate PvzpDrawImageCelScaledF top-left helper.
    /// </summary>
    private void DrawZombieShadow(Texture2D texture, in GroundShadowItem item)
    {
        var cel = new Vector2(texture.GetWidth(), texture.GetHeight());
        var scale = new Vector2(item.ScaleX, item.ScaleY);
        DrawTextureRect(texture, new Rect2(ZombieShadowTopLeft(new Vector2(item.X, item.Y), cel, scale), cel * scale), false);
    }

    /// <summary>PvzpDrawImageCenterScaledF drawn top-left for a source parameter point and cel scale.</summary>
    public static Vector2 ZombieShadowTopLeft(Vector2 param, Vector2 celSize, Vector2 scale)
    {
        var topLeft = ShadowGeometry.CenterScaledTopLeft(param.X, param.Y, celSize.X, celSize.Y, scale.X, scale.Y);
        return new Vector2(topLeft.X, topLeft.Y);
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
