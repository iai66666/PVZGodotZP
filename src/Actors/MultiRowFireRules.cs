using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// r127 edge-lane compensation (port-only rule; the original game drops a Threepeater head
/// whose served row is outside the board).
///
/// A multi-row shooter serves one lane per attached head (RowOffset: +1 below, 0 same row,
/// -1 above). On the top/bottom board row the outward head's lane is outside [0, RowCount),
/// so the original LaunchThreepeater/UpdateShooting skipped that head and Fire dropped its
/// pea: the volley shrank to two peas. Here that head is still a real, firing head: its
/// projectile is mapped onto the shooter's own row and spawned through the ordinary straight
/// pea request (same origin / speed / damage / hit rect as the centre-lane pea). The volley
/// always has three independent projectiles: two straight peas on the shooter's row plus one
/// MOTION_THREEPEATER pea on the remaining in-bounds neighbouring row (or the three original
/// lanes in the interior).
///
/// Because the outward head really fires, it also plays its anim_shootingN clip in step
/// with the other heads (see Actor.MultiHeadRowAllowed). Targeting is unchanged:
/// ShooterComponent.HasMultiRowTarget still only tests the in-bounds served lanes.
/// Everything is driven by the actor's data offsets plus the live RowCount (5 or 6 rows).
/// </summary>
public static class MultiRowFireRules
{
    /// <summary>Sentinel returned when the shooter itself is not on a valid row.</summary>
    public const int NoRow = -1;

    public static bool IsRowOnBoard(int row, int rowCount) => row >= 0 && row < rowCount;

    /// <summary>
    /// The board row one head's projectile is fired on. An in-bounds served lane is kept;
    /// an out-of-bounds served lane is compensated on the shooter's own row (a second straight
    /// pea). NoRow only when the shooter's own row is invalid (nothing can fire).
    /// </summary>
    public static int ProjectileRow(int actorRow, int rowOffset, int rowCount)
    {
        if (!IsRowOnBoard(actorRow, rowCount))
            return NoRow;
        var row = actorRow + rowOffset;
        return IsRowOnBoard(row, rowCount) ? row : actorRow;
    }

    /// <summary>
    /// True when this attached head is a real firing head on the current board row: either
    /// its own lane is in bounds, or its lane is compensated onto the shooter's row. It is
    /// false only when the shooter row itself is invalid (then no head fires).
    /// </summary>
    public static bool HeadFires(int actorRow, int rowOffset, int rowCount) =>
        ProjectileRow(actorRow, rowOffset, rowCount) != NoRow;

    /// <summary>
    /// Resolve one projectile row per head offset in fire order. The default interface
    /// fallback (no attached head layers, only rowSpan) is the symmetric -span..+span list.
    /// Returns an empty list when the shooter row itself is invalid.
    /// </summary>
    public static int[] ProjectileRows(int actorRow, IReadOnlyList<int>? headRowOffsets, int rowSpan, int rowCount)
    {
        if (!IsRowOnBoard(actorRow, rowCount))
            return Array.Empty<int>();
        if (headRowOffsets is { Count: > 0 })
        {
            var rows = new int[headRowOffsets.Count];
            for (var i = 0; i < rows.Length; i++)
                rows[i] = ProjectileRow(actorRow, headRowOffsets[i], rowCount);
            return rows;
        }
        var span = Math.Max(0, rowSpan);
        var fallback = new int[span * 2 + 1];
        for (var offset = -span; offset <= span; offset++)
            fallback[offset + span] = ProjectileRow(actorRow, offset, rowCount);
        return fallback;
    }
}
