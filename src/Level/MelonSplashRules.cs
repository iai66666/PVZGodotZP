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
        // R162 B09: Board::GetRectOverlap (Board.cpp 9019-9023) is HORIZONTAL ONLY:
        // min(rect.x+width) - max(rect.x). IsZombieHitBySplash (Projectile.cpp 428-460) calls
        // exactly that helper, so the source splash has NO Y-band. The previous extra Y test
        // silently dropped the row BELOW the impact (row+1) and every cross-row BOSS
        // (its source rect is the absolute Rect(700,80,90,430); a boss spawned on a lower row
        // gets that row's Y in this port, which made the Y test reject it).
        var pLeft = lob.X + 20f; var pRight = pLeft + 60f;
        var zLeft = zombie.X + zombie.Body.Left; var zRight = zLeft + zombie.Body.Width;
        return MathF.Min(pRight, zRight) - MathF.Max(pLeft, zLeft) >= 0f;
    }
    public static bool IsHit(in ActorSnapshot zombie, in LobbedProjectile lob) =>
        // R162 B09: Projectile::IsZombieHitBySplash 443-446 forces the row deviation to 0 for
        // ZOMBIE_BOSS (aZombie->mZombieType == ZOMBIE_BOSS -> aRowDeviation = 0); the rect test
        // still decides the actual overlap.
        zombie.IsZombie && zombie.IsAlive && (zombie.IsBoss || Math.Abs(zombie.Row - lob.Row) <= 1) &&
        zombie.EffectedByDamage(lob.RangeFlags) && InSplashRect(zombie, lob);
    public static int SplashForOthers(in LobbedProjectile lob, int others) =>
        FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, others);
}
