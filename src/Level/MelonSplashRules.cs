using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>W5 M9 P_40 MELON: Projectile.cpp 392-509. MELON uses
/// DAMAGE_HITS_SHIELD_AND_BODY for direct and splash shots. GetProjectileRect
/// for MELON is (mX+20, mY, 60, mHeight=40); IsZombieHitBySplash accepts
/// row deviation -1..1, EffectedByDamage(range flags) and rectangle overlap >=0.
/// Direct target gets projectile damage80; other splash targets get 80/3=26.
/// max splash amount = originalDamage*7=560; if 26*others exceeds it,
/// 80*560/(amount*3), at least1 (FirePeaProjectile.ComputeSplashDamage).</summary>
public static class MelonSplashRules
{
    public static bool InSplashRect(in ActorSnapshot zombie, in LobbedProjectile lob)
    {
        var pLeft = lob.X + 20f; var pRight = pLeft + 60f;
        var pTop = (float)lob.CollisionY; var pBottom = pTop + 40f;
        var zLeft = zombie.X + zombie.Body.Left; var zRight = zLeft + zombie.Body.Width;
        var zTop = zombie.Y - zombie.Altitude + zombie.BodyTopOffset; var zBottom = zTop + zombie.BodyHeight; // R152 F-09 live GetZombieRect height
        return MathF.Min(pRight, zRight) - MathF.Max(pLeft, zLeft) >= 0f &&
               MathF.Min(pBottom, zBottom) - MathF.Max(pTop, zTop) >= 0f;
    }
    public static bool IsHit(in ActorSnapshot zombie, in LobbedProjectile lob) =>
        zombie.IsZombie && zombie.IsAlive && Math.Abs(zombie.Row - lob.Row) <= 1 &&
        zombie.EffectedByDamage(lob.RangeFlags) && InSplashRect(zombie, lob);
    public static int SplashForOthers(in LobbedProjectile lob, int others) =>
        FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, others);
}
