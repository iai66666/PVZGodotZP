using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r139: per-frame non-overlap pass for visible health blocks. Actors request an above-head block;
/// the pass reads those rectangles in actor preorder and nudges a later block DOWN just enough to
/// clear any earlier block with more than 3 logical px of horizontal and 1 px of vertical overlap.
/// Adjacent same-row peashooter labels (82 px wide, 80 px cell centres -> 2 px edge contact) are
/// deliberately NOT considered a collision. Position-only: z/parent/tree order never change, so a
/// nudged block remains in the same effective-Z slot directly above its own actor.
/// </summary>
public sealed partial class HealthOverlayLayoutPass : Node
{
    public override void _Process(double delta)
    {
        _ = delta;
        var parent = GetParent();
        if (parent == null) return;
        var nodes = parent.FindChildren(HealthOverlayRules.NodeName, string.Empty, true, false);
        if (nodes.Count == 0) return;
        var placed = new List<Rect2>(nodes.Count);
        foreach (var node in nodes)
        {
            if (node is not HealthOverlayLabel label || !label.IsVisibleInTree())
                continue;
            var rect = label.DesiredContentRect;
            if (rect.Size.X <= 0f || rect.Size.Y <= 0f)
                continue;
            for (var attempt = 0; attempt < 32; attempt++)
            {
                var conflict = false;
                var pushTo = rect.Position.Y;
                for (var i = 0; i < placed.Count; i++)
                {
                    var other = placed[i];
                    var horizontal = MathF.Min(rect.End.X, other.End.X) - MathF.Max(rect.Position.X, other.Position.X);
                    var vertical = MathF.Min(rect.End.Y, other.End.Y) - MathF.Max(rect.Position.Y, other.Position.Y);
                    if (horizontal > 3f && vertical > 1f)
                    {
                        conflict = true;
                        pushTo = MathF.Max(pushTo, other.End.Y + 1f);
                    }
                }
                if (!conflict) break;
                rect.Position = new Vector2(rect.Position.X, pushTo);
                if (rect.End.Y > HealthOverlayRules.SafeBottomLogical)
                {
                    rect.Position = new Vector2(rect.Position.X, HealthOverlayRules.SafeBottomLogical - rect.Size.Y);
                    break;
                }
            }
            if (label.GetParent() is Actor actor)
            {
                var centerLocal = rect.Position.X + rect.Size.X * 0.5f - actor.Position.X;
                var topLocal = rect.Position.Y - actor.Position.Y;
                label.PlaceTopCentered(centerLocal, topLocal);
            }
            placed.Add(rect);
        }
    }
}
