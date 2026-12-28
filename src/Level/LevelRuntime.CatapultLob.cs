using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    /// <summary>Projectile::FindCollisionTargetPlant (Projectile.cpp 159-196) for BASKETBALL.</summary>
    internal static ActorInstance? FindBasketballCollisionTargetPlant(IReadOnlyList<ActorInstance> plants, LobbedProjectile lob)
    {
        // Projectile::UpdateMotion updates the integer mX only AFTER UpdateLobMotion returns,
        // so FindCollisionTargetPlant sees last tick's integer mX (LastX is the previous float X).
        // GetRectOverlap is horizontal-only; mY does not participate.
        var left = (float)(int)lob.LastX;
        var right = left + 40f; // GetProjectileRect default mX,mWidth=40 (1193-1196)
        for (var i = 0; i < plants.Count; i++)
        {
            var p = plants[i];
            if (p is null || !p.IsPlant || !p.IsAlive || p.RemoveRequested || p.Row != lob.Row) continue;
            var (rectLeft, rectWidth) = PlantStackRules.RectSpan(p.Definition);
            // Board::GetRectOverlap 9017-9021 is horizontal-only: min(right)-max(left).
            var overlap = MathF.Min(right, p.X + rectLeft + rectWidth) - MathF.Max(left, p.X + rectLeft);
            if (overlap <= 8f) continue;
            var top = PlantStackRules.GetTopPlantAt(plants, PlantStackRules.CellColumn(p), p.Row, PlantPriority.CatapultOrder);
            if (top is { IsPlant: true, IsAlive: true }) return top;
        }
        return null;
    }
}
