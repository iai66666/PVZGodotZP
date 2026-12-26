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
/// pea: the volley shrank to two peas. With the compensation ON that head is still a real,
/// firing head: its projectile is mapped onto the shooter's own row and spawned through the
/// ordinary straight pea request (same origin / speed / damage / hit rect as the centre-lane
/// pea). The volley then always has three independent projectiles: two straight peas on the
/// shooter's row plus one MOTION_THREEPEATER pea on the remaining in-bounds neighbouring row
/// (or the three original lanes in the interior).
///
/// Because the outward head really fires, it also plays its anim_shootingN clip in step
/// with the other heads (see Actor.MultiHeadRowAllowed). Targeting is unchanged:
/// ShooterComponent.HasMultiRowTarget still only tests the in-bounds served lanes.
/// Everything is driven by the actor's data offsets plus the live RowCount (5 or 6 rows).
///
/// r160: every compensation branch is gated by ExtraBalanceOptions.ThreepeaterEdgeLaneCompensation
/// (the "Extra Balance Adjustments" option; default ON). With the option OFF this class returns
/// exactly the pre-r127 original behaviour: out-of-bounds heads are skipped (no shot, no Shot
/// event/cue, no shooting clip) while in-bounds rows are untouched. Interior rows are identical
/// in both modes.
/// </summary>
public static class MultiRowFireRules
{
    /// <summary>Sentinel returned when no projectile can be fired for a head.</summary>
    public const int NoRow = -1;

    public static bool IsRowOnBoard(int row, int rowCount) => row >= 0 && row < rowCount;

    /// <summary>
    /// The board row one head's projectile is fired on. An in-bounds served lane is kept;
    /// an out-of-bounds served lane is compensated on the shooter's own row (a second straight
    /// pea) only while the Extra Balance Adjustments option is ON. OFF returns NoRow, which is
    /// the original game's skip of that head. NoRow also when the shooter's own row is invalid.
    /// </summary>
    public static int ProjectileRow(int actorRow, int rowOffset, int rowCount)
    {
        if (!IsRowOnBoard(actorRow, rowCount))
            return NoRow;
        var row = actorRow + rowOffset;
        if (IsRowOnBoard(row, rowCount))
            return row;
        return ExtraBalanceOptions.ThreepeaterEdgeLaneCompensation ? actorRow : NoRow;
    }

    /// <summary>
    /// True when this attached head fires in the current volley. An in-bounds served lane is
    /// always a real firing head. An out-of-bounds served lane fires only when the Extra
    /// Balance Adjustments option is ON (compensated onto the shooter's row); with the option
    /// OFF it stays silent, exactly like the original game. False also when the shooter row
    /// itself is invalid (then no head fires).
    /// </summary>
    public static bool HeadFires(int actorRow, int rowOffset, int rowCount) =>
        ProjectileRow(actorRow, rowOffset, rowCount) != NoRow;

    /// <summary>
    /// True for the port-only edge-lane compensation pea: the head's own served lane is off
    /// the board and its projectile is mapped onto the shooter's own row, while the Extra
    /// Balance Adjustments option is ON. r135 fires this pea on the normal release tick from the
    /// corresponding head's mouth; the flag is what the shooter uses to pick that mouth origin.
    /// With the option OFF no lane is compensated (false for every offset).
    /// </summary>
    public static bool IsCompensatedLane(int actorRow, int rowOffset, int rowCount) =>
        ExtraBalanceOptions.ThreepeaterEdgeLaneCompensation &&
        IsRowOnBoard(actorRow, rowCount) && !IsRowOnBoard(actorRow + rowOffset, rowCount);

    /// <summary>One planned projectile of a multi-row volley: its board row, whether it is the
    /// compensated same-row straight pea, and which attached head layer (index into the data
    /// headRowOffsets / Reanim.AttachmentLayers order) serves it. HeadIndex = -1 for the
    /// rowSpan fallback which has no attached head layers (and therefore no head mouth).</summary>
    public readonly record struct MultiRowShot(int HeadIndex, int Row, bool Compensated);

    /// <summary>
    /// Resolve the volley in head fire order: one shot per firing head. The default interface
    /// fallback (no attached head layers, only rowSpan) is the symmetric -span..+span list.
    /// Returns an empty list when the shooter row itself is invalid. Interior rows keep the
    /// original in-bounds rows with Compensated=false; with the Extra Balance Adjustments
    /// option ON an off-board head maps to actorRow and is flagged Compensated=true; with the
    /// option OFF that head is omitted entirely (the original LaunchThreepeater/UpdateShooting
    /// skip). In-bounds entries keep their HeadIndex so mouth/pose lookups stay valid.
    /// </summary>
    public static MultiRowShot[] PlanVolley(int actorRow, IReadOnlyList<int>? headRowOffsets, int rowSpan, int rowCount)
    {
        if (!IsRowOnBoard(actorRow, rowCount))
            return Array.Empty<MultiRowShot>();
        if (headRowOffsets is { Count: > 0 })
        {
            var shots = new List<MultiRowShot>(headRowOffsets.Count);
            for (var i = 0; i < headRowOffsets.Count; i++)
            {
                var offset = headRowOffsets[i];
                var row = ProjectileRow(actorRow, offset, rowCount);
                if (row == NoRow)
                    continue;
                shots.Add(new MultiRowShot(i, row, IsCompensatedLane(actorRow, offset, rowCount)));
            }
            return shots.ToArray();
        }
        var span = Math.Max(0, rowSpan);
        var fallback = new List<MultiRowShot>(span * 2 + 1);
        for (var offset = -span; offset <= span; offset++)
        {
            var row = ProjectileRow(actorRow, offset, rowCount);
            if (row == NoRow)
                continue;
            fallback.Add(new MultiRowShot(-1, row, IsCompensatedLane(actorRow, offset, rowCount)));
        }
        return fallback.ToArray();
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
