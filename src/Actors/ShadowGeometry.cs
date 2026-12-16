using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure geometry of the original source shadow helpers (PvzpCommon.cpp).
/// PvzpDrawImageCelCenterScaledF (:710-739) and PvzpDrawImageCenterScaledF (:799-824) keep
/// the UNSCALED cel centre fixed at parameter + cel/2 for every scale: at scale 1 the
/// early DrawImageF path draws from the parameter as top-left; otherwise the matrix
/// translation is param+cel/2 and vertices are ±cel/2*scale, so top-left is
/// param + cel/2*(1-scale). Used by Plant::DrawShadow (ActorSprite/ActorShadow) and
/// Zombie::DrawShadow (GroundShadowLayer).
/// Contrast PvzpDrawImageCelScaledF (:741-770) used by projectile pea shadows: its
/// translation is param + cel/2*scale, so there the parameter is the scaled top-left.
/// </summary>
public static class ShadowGeometry
{
    public static (float X, float Y) CenterScaledTopLeft(
        float paramX, float paramY, float celWidth, float celHeight, float scaleX, float scaleY)
    {
        return (paramX + celWidth * 0.5f * (1f - scaleX),
            paramY + celHeight * 0.5f * (1f - scaleY));
    }

    public static (float X, float Y) CenterScaledTopLeft(
        float paramX, float paramY, float celWidth, float celHeight, float scale)
        => CenterScaledTopLeft(paramX, paramY, celWidth, celHeight, scale, scale);
}