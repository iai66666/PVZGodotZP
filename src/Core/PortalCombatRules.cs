using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core;

public enum PortalKind
{
    Circle = 0,
    Square = 1,
}

/// <summary>1051 GridItem portal state (Challenge::PortalStart/UpdatePortal/UpdatePortalCombat,
/// MoveAPortal, GridItem::OpenPortal/ClosePortal/UpdatePortal). One instance per grid item:
/// a closed portal remains in the list and animates anim_dissapear until its loop finishes
/// (GridItemDie), exactly like the source ArrayAlloc/ClosePortal lifetime.</summary>
public sealed class PortalCombatPortal
{
    public int Serial { get; init; }
    public PortalKind Kind { get; init; }
    public int Column { get; set; }
    public int Row { get; set; }
    public bool Closed { get; set; }
    public string AnimName { get; private set; } = "anim_appear";
    public float AnimTime { get; private set; }
    public int AnimFrames { get; private set; }
    public bool Looping { get; private set; }
    public int LoopCount { get; private set; }
    public bool ParticleSpawned { get; set; }

    public bool IsOpen => !Closed;
    public bool AnimationFinished => !Looping && LoopCount > 0;

    public static PortalCombatPortal Open(int serial, PortalKind kind, int column, int row)
    {
        var portal = new PortalCombatPortal { Serial = serial, Kind = kind, Column = column, Row = row };
        portal.BeginAppear();
        return portal;
    }

    /// <summary>GridItem::OpenPortal → PlayReanim("anim_appear", PLAY_ONCE_AND_HOLD, rate 12).</summary>
    public void BeginAppear()
    {
        AnimName = "anim_appear";
        AnimFrames = PortalCombatRules.AnimationFrames(Kind, AnimName);
        AnimTime = 0f;
        Looping = false;
        LoopCount = 0;
    }

    /// <summary>GridItem::UpdatePortal once anim_appear reaches its end: PlayReanim("anim_pulse", LOOP).</summary>
    public void SwitchToPulse()
    {
        AnimName = "anim_pulse";
        AnimFrames = PortalCombatRules.AnimationFrames(Kind, AnimName);
        AnimTime = 0f;
        Looping = true;
        LoopCount = 0;
    }

    /// <summary>GridItem::ClosePortal → PlayReanim("anim_dissapear", PLAY_ONCE_AND_HOLD).
    /// (The source 1051 code spells 'anim_disappear' but the shipped reanim data only has
    /// 'anim_dissapear'; PvZ-Portable uses that actual name. State CLOSED blocks teleports.)</summary>
    public void BeginClose()
    {
        Closed = true;
        AnimName = "anim_dissapear";
        AnimFrames = PortalCombatRules.AnimationFrames(Kind, AnimName);
        AnimTime = 0f;
        Looping = false;
        LoopCount = 0;
        ParticleSpawned = false;
    }

    /// <summary>Reanimation::Update with SECONDS_PER_UPDATE=.01 and mAnimRate=12 (source 401-438).</summary>
    public void TickAnimation()
    {
        if (AnimFrames <= 0)
            return;
        AnimTime += 0.01f * 12f / AnimFrames;
        if (Looping)
        {
            while (AnimTime >= 1f)
            {
                LoopCount++;
                AnimTime -= 1f;
            }
        }
        else if (AnimTime >= 1f)
        {
            LoopCount = 1;
            AnimTime = 1f;
        }
    }

    /// <summary>Absolute frame index in the reanim timeline for the current cursor.
    /// Reanimation::GetFrameTime: int(mAnimTime * mFrameCount) clamped to the last frame.</summary>
    public int AbsoluteFrame()
    {
        var start = PortalCombatRules.AnimationStartFrame(Kind, AnimName);
        var frame = Math.Min(AnimFrames - 1, (int)(AnimTime * AnimFrames));
        return start + Math.Max(0, frame);
    }
}

/// <summary>Pure 1051 Portal Combat helpers used by runtime, scene and probes.</summary>
public static class PortalCombatRules
{
    public const float PortalRate = 12f;
    public const int MaxPortalHops = 3;

    // Decoded EN 1.0.0.1051 Portal_Circle/Portal_Square.reanim.compiled animation spans.
    public static int AnimationFrames(PortalKind kind, string animation) => (kind, animation) switch
    {
        (PortalKind.Circle, "anim_appear") => 17,
        (PortalKind.Circle, "anim_pulse") => 14,
        (PortalKind.Circle, "anim_dissapear") => 16,
        (PortalKind.Square, "anim_appear") => 13,
        (PortalKind.Square, "anim_pulse") => 18,
        (PortalKind.Square, "anim_dissapear") => 13,
        _ => 1,
    };

    public static int AnimationStartFrame(PortalKind kind, string animation) => (kind, animation) switch
    {
        (PortalKind.Circle, "anim_appear") => 0,
        (PortalKind.Circle, "anim_pulse") => 17,
        (PortalKind.Circle, "anim_dissapear") => 45,
        (PortalKind.Square, "anim_appear") => 0,
        (PortalKind.Square, "anim_pulse") => 13,
        (PortalKind.Square, "anim_dissapear") => 47,
        _ => 0,
    };

    public static string ReanimName(PortalKind kind) =>
        kind == PortalKind.Square ? "Portal_Square" : "Portal_Circle";

    public static string ParticleKey(PortalKind kind) =>
        kind == PortalKind.Square ? "portal_square" : "portal_circle";

    /// <summary>GridItem::OpenPortal draw origin: circle (gridX*80-6, GridToPixelY(0,row)-65);
    /// square adds (-4,+25).</summary>
    public static (float X, float Y) OpenPosition(PortalKind kind, int column, int row, float gridColumnZeroRowY)
    {
        var x = column * 80f - 6f;
        var y = gridColumnZeroRowY - 65f;
        if (kind == PortalKind.Square)
        {
            x -= 4f;
            y += 25f;
        }
        return (x, y);
    }

    /// <summary>GridItem::UpdatePortal particle origin: circle (gridX*80+13, GridToPixelY(0,row)-39);
    /// square adds (-8,+15).</summary>
    public static (float X, float Y) ParticlePosition(PortalKind kind, int column, int row, float gridColumnZeroRowY)
    {
        var x = column * 80f + 13f;
        var y = gridColumnZeroRowY - 39f;
        if (kind == PortalKind.Square)
        {
            x -= 8f;
            y += 15f;
        }
        return (x, y);
    }

    /// <summary>Challenge::GetOtherPortal 3258-3269: first grid item of the same type that is
    /// not thePortal; the source does NOT require IsOpenPortal here.</summary>
    public static PortalCombatPortal? GetOtherPortal(IReadOnlyList<PortalCombatPortal> portals, PortalCombatPortal portal)
    {
        for (var i = 0; i < portals.Count; i++)
        {
            var item = portals[i];
            if (!ReferenceEquals(item, portal) && item.Kind == portal.Kind)
                return item;
        }
        return null;
    }

    public static PortalCombatPortal? GetPortalAt(IReadOnlyList<PortalCombatPortal> portals, int col, int row)
    {
        for (var i = 0; i < portals.Count; i++)
        {
            var item = portals[i];
            if (item.IsOpen && item.Column == col && item.Row == row)
                return item;
        }
        return null;
    }

    /// <summary>Challenge::GetPortalToRight 3429-3446: open portal right of gridX in same row, minimum column.</summary>
    public static PortalCombatPortal? GetPortalToRight(IReadOnlyList<PortalCombatPortal> portals, int gridX, int gridY)
    {
        PortalCombatPortal? best = null;
        for (var i = 0; i < portals.Count; i++)
        {
            var item = portals[i];
            if (item.IsOpen && item.Column > gridX && item.Row == gridY &&
                (best is null || best.Column > item.Column))
                best = item;
        }
        return best;
    }

    public static PortalCombatPortal? GetPortalToLeft(IReadOnlyList<PortalCombatPortal> portals, int gridX, int gridY)
    {
        PortalCombatPortal? best = null;
        for (var i = 0; i < portals.Count; i++)
        {
            var item = portals[i];
            if (item.IsOpen && item.Column < gridX && item.Row == gridY &&
                (best is null || best.Column < item.Column))
                best = item;
        }
        return best;
    }

    /// <summary>Challenge::GetPortalDistanceToMower 3402-3426.</summary>
    public static int GetPortalDistanceToMower(IReadOnlyList<PortalCombatPortal> portals, int row)
    {
        var gridX = 10;
        var gridY = row;
        var distance = 0;
        var guard = 0;
        while (distance < 40 && guard++ < 64)
        {
            var portal = GetPortalToLeft(portals, gridX, gridY);
            if (portal is null)
            {
                distance += gridX;
                break;
            }
            var other = GetOtherPortal(portals, portal);
            if (other is null)
                break;
            distance += gridX - portal.Column;
            gridX = other.Column;
            gridY = other.Row;
        }
        return distance;
    }

    /// <summary>Challenge::PortalCombatRowSpawnWeight 3368-3379.</summary>
    public static float RowSpawnWeight(IReadOnlyList<PortalCombatPortal> portals, int row,
        float nearMower = 0.01f, float withPortal = 1f, float withoutPortal = 0.2f)
    {
        if (GetPortalDistanceToMower(portals, row) < 5)
            return nearMower;
        for (var i = 0; i < portals.Count; i++)
            if (portals[i].IsOpen && portals[i].Row == row)
                return withPortal;
        return withoutPortal;
    }

    /// <summary>Challenge::CanTargetZombieWithPortals 3478-3507. Up to 3 hops starting at the
    /// plant cell; each segment checks zombie row == segment row and gridX*80 &lt; zombieX &lt; right*80
    /// (right=800 when no portal to the right).</summary>
    public static bool CanTargetZombieWithPortals(IReadOnlyList<PortalCombatPortal> portals,
        int plantColumn, int plantRow, int zombieRow, float zombieX)
    {
        var gridX = plantColumn;
        var gridY = plantRow;
        for (var i = 0; i < MaxPortalHops; i++)
        {
            var portal = GetPortalToRight(portals, gridX, gridY);
            if (gridY == zombieRow)
            {
                var rangeLeft = gridX * 80;
                var rangeRight = portal is not null ? portal.Column * 80 : 800;
                if (zombieX > rangeLeft && zombieX < rangeRight)
                    return true;
            }
            if (portal is not null)
            {
                var other = GetOtherPortal(portals, portal);
                if (other is not null)
                {
                    gridX = other.Column;
                    gridY = other.Row;
                    continue;
                }
            }
            break;
        }
        return false;
    }

    /// <summary>Challenge::UpdatePortal zombie branch: center = GetZombieRect().mX + width/2,
    /// trigger |center - (gridX*80+25)| &lt;= 45; new raw X = otherGridX*80 - (center - mX);
    /// row = otherGridY. Backwards zombies shift the offset by -60 (not present in this pool).</summary>
    public static bool TryZombieTeleport(int portalColumn, int portalRow, int otherColumn, int otherRow,
        float zombieX, float bodyLeft, float bodyWidth, bool walkingBackwards,
        out float newX, out int newRow)
    {
       newX = zombieX;
       newRow = portalRow;
       var rectLeft = (int)zombieX + (int)bodyLeft;
        var center = rectLeft + (int)bodyWidth / 2;
        var portalX = portalColumn * 80 + 25;
        if (Math.Abs(center - portalX) > 45)
            return false;
        var diffX = center - (int)zombieX;
        if (walkingBackwards)
            diffX -= 60;
        newX = otherColumn * 80f - diffX;
        newRow = otherRow;
        return true;
    }

    /// <summary>Challenge::UpdatePortal projectile branch for Motion==Straight: center of
    /// GetProjectileRect; trigger |center - (gridX*80+55)| &lt;= 40; X += otherGridX*80 - center + 60;
    /// Row=otherRow; Y += (otherRow-row)*100; ShadowY += same delta.</summary>
    public static bool TryProjectileTeleport(int portalColumn, int portalRow, int otherColumn, int otherRow,
        float x, float y, float shadowY, int collisionLeftExtend, int collisionRightExtend,
        out float newX, out float newY, out float newShadowY, out int newRow)
    {
        newX = x; newY = y; newShadowY = shadowY; newRow = portalRow;
        var left = (int)x - collisionLeftExtend;
        var width = collisionLeftExtend + collisionRightExtend;
        var center = left + width / 2;
        var portalX = portalColumn * 80 + 55;
        if (Math.Abs(center - portalX) > 40)
            return false;
        var deltaY = (otherRow - portalRow) * 100;
        newX = x + otherColumn * 80 - center + 60;
        newRow = otherRow;
        newY = y + deltaY;
        newShadowY = shadowY + deltaY;
        return true;
    }

    /// <summary>Challenge::UpdatePortal mower branch: mMowerState==MOWER_TRIGGERED,
    /// mowerX = posX+45, portalX = gridX*80+25, |diff| &lt;= 20 → posX=otherGridX*80+25,
    /// row=otherRow, posY += (otherRow-row)*100.</summary>
    public static bool TryMowerTeleport(int portalColumn, int portalRow, int otherColumn, int otherRow,
        float mowerX, out float newX, out float newY, out int newRow)
    {
        newX = mowerX; newY = 0f; newRow = portalRow;
        if (Math.Abs((int)mowerX + 45 - (portalColumn * 80 + 25)) > 20)
            return false;
        newX = otherColumn * 80f + 25f;
        newRow = otherRow;
        newY = (otherRow - portalRow) * 100f;
        return true;
    }
}
