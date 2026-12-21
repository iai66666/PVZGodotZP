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
    /// True for the port-only edge-lane compensation pea: the head's own served lane is off
    /// the board and its projectile is mapped onto the shooter's own row. r135 fires this pea
    /// on the normal release tick from the corresponding head's mouth; the flag is what the
    /// shooter uses to pick that mouth origin.
    /// </summary>
    public static bool IsCompensatedLane(int actorRow, int rowOffset, int rowCount) =>
        IsRowOnBoard(actorRow, rowCount) && !IsRowOnBoard(actorRow + rowOffset, rowCount);

    /// <summary>One planned projectile of a multi-row volley: its board row, whether it is the
    /// compensated same-row straight pea, and which attached head layer (index into the data
    /// headRowOffsets / Reanim.AttachmentLayers order) serves it. HeadIndex = -1 for the
    /// rowSpan fallback which has no attached head layers (and therefore no head mouth).</summary>
    public readonly record struct MultiRowShot(int HeadIndex, int Row, bool Compensated);

    /// <summary>
    /// Resolve the volley in head fire order: one shot per head offset. The default interface
    /// fallback (no attached head layers, only rowSpan) is the symmetric -span..+span list.
    /// Returns an empty list when the shooter row itself is invalid. Interior rows keep the
    /// original in-bounds rows with Compensated=false; an off-board head maps to actorRow and
    /// is flagged Compensated=true.
    /// </summary>
    public static MultiRowShot[] PlanVolley(int actorRow, IReadOnlyList<int>? headRowOffsets, int rowSpan, int rowCount)
    {
        if (!IsRowOnBoard(actorRow, rowCount))
            return Array.Empty<MultiRowShot>();
        if (headRowOffsets is { Count: > 0 })
        {
            var shots = new MultiRowShot[headRowOffsets.Count];
            for (var i = 0; i < shots.Length; i++)
            {
                var offset = headRowOffsets[i];
                shots[i] = new MultiRowShot(i, ProjectileRow(actorRow, offset, rowCount),
                    IsCompensatedLane(actorRow, offset, rowCount));
            }
            return shots;
        }
        var span = Math.Max(0, rowSpan);
        var fallback = new MultiRowShot[span * 2 + 1];
        for (var offset = -span; offset <= span; offset++)
            fallback[offset + span] = new MultiRowShot(-1, ProjectileRow(actorRow, offset, rowCount),
                IsCompensatedLane(actorRow, offset, rowCount));
        return fallback;
    }

    /// <summary>Row-only projection of <see cref="PlanVolley"/> (kept for callers/tests that
    /// only need the resolved board rows).</summary>
    public static int[] ProjectileRows(int actorRow, IReadOnlyList<int>? headRowOffsets, int rowSpan, int rowCount)
    {
        var plan = PlanVolley(actorRow, headRowOffsets, rowSpan, rowCount);
        if (plan.Length == 0)
            return Array.Empty<int>();
        var rows = new int[plan.Length];
        for (var i = 0; i < rows.Length; i++)
            rows[i] = plan[i].Row;
        return rows;
    }
}
