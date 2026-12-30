using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// v1.1.0 S22: Zombie::TrySpawnLevelAward (1051 Zombie.cpp 7104-7106) award-drop centre,
/// computed from Zombie::GetZombieRect (8258-8275):
///   rect = mZombieRect mirrored when IsWalkingBackwards(), offset by (mX, mY + mBodyY) where
///          mBodyY = -mAltitude (GetDrawPos) and mZombieRect.mY is BodyTopOffset (0 normal,
///          17 PogoBreak); height = definition BodyHeight (115 default); ClipHeight is 0 for
///          live board zombies (draw-time value only).
///   aCenterX = rect.mX + rect.mWidth / 2   (source int arithmetic, truncating)
///   aCenterY = rect.mY + rect.mHeight / 2
/// The mirrored body span is the existing ZombieBodySpan.From(zombie).
/// </summary>
public static class ZombieAwardGeometry
{
    public const float DefaultBodyHeight = 115f;

    public static (int X, int Y) RectCenter(ActorInstance zombie)
    {
        var span = ZombieBodySpan.From(zombie);
        var bodyHeight = zombie.Definition.Melee?.BodyHeight ?? DefaultBodyHeight;
        return (
            (int)zombie.X + (int)span.Left + (int)span.Width / 2,
            (int)zombie.Y - (int)zombie.Altitude + (int)zombie.BodyTopOffset + (int)bodyHeight / 2);
    }
}
