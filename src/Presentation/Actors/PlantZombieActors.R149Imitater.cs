using System;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Actors;

// R149 P49: Imitater initial anim_explode tick-driven at26fps while State==42; after morph the
// new target actor has State.IsImitaterCopy=true and gets the washed-out filter on its body.
public sealed partial class PlantActor
{
    private bool _imitaterAnimInitialized;
    private bool _imitaterFilterApplied;

    private bool ApplyImitaterVisual()
    {
        if (State.GetComponent<ImitaterComponent>() is not { } comp) return false;
        if (State.IsPreview) return false;
        if (Sprite?.Body is not { } body || Sprite.BodyDefinition is not { } def) return false;
        if (State.State == ImitaterComponent.StateMorphing)
        {
            var baseFps = MathF.Max(0.001f, def.Fps);
            if (!_imitaterAnimInitialized ||
                !string.Equals(body.CurrentAnimation?.Name, comp.ExplodeAnimation, StringComparison.OrdinalIgnoreCase))
            {
                Sprite.PlayBody(comp.ExplodeAnimation, false, comp.ExplodeRateFps / baseFps, force: true);
                body.SeekFramePosition(0f);
                _imitaterAnimInitialized = true;
            }
            body.AutoAdvance = false;
            return true;
        }
        _imitaterAnimInitialized = false;
        return false;
    }

    private void AdvanceImitaterVisualTick()
    {
        if (State.IsPreview || !State.AiEnabled || !State.IsAlive) return;
        if (State.State != ImitaterComponent.StateMorphing) return;
        if (Sprite?.Body is { } body && !body.AutoAdvance) body.Advance(0.01f);
    }

    private void ApplyImitaterCopyFilter()
    {
        if (!State.IsImitaterCopy || State.IsPreview) return;
        if (Sprite?.Body is { } body) body.ApplyImitaterWashedOutFilter(State.ImitaterLessWashed);
        // Head/extra reanims inherit the same per-player filter when they exist.
        if (Sprite is not null)
        {
            // ExtraHeads is a presentation-only list of attached ReanimPlayer heads.
            if (Sprite.ExtraHeads is { Count: > 0 } heads)
                for (var i = 0; i < heads.Count; i++)
                    heads[i]?.ApplyImitaterWashedOutFilter(State.ImitaterLessWashed);
            if (Sprite.Head is { } head) head.ApplyImitaterWashedOutFilter(State.ImitaterLessWashed);
        }
    }
}
