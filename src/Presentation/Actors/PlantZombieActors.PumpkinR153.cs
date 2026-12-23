using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r153 P_31 PUMPKIN presentation. Original Plant::Draw 3965-4023:
///  - a normal-position plant inside a pumpkin draws the pumpkin reanim's render group 1
///    (Pumpkin_back) before its own body;
///  - the pumpkin itself assigns Pumpkin_back to group 1 (Plant.cpp 407) and draws its own
///    body (group 0: Pumpkin_front) only; it additionally draws the back group when there is
///    no normal-position plant in the cell (empty shell).
/// The port draws the inner overlay as one extra ReanimPlayer before Body, mirroring the
/// pumpkin body player's cursor, speed and additive colour each visual sync. The pumpkin's
/// own Body hides Pumpkin_back whenever a normal-position plant is alive in its cell.
/// </summary>
public sealed partial class PlantActor
{
    private ActorInstance? FindSameCellSlot(PlantStackSlot slot)
    {
        var plants = Host?.PlantInstances;
        if (plants is null || plants.Count == 0)
            return null;
        var column = PlantStackRules.CellColumn(State);
        for (var i = 0; i < plants.Count; i++)
        {
            var other = plants[i];
            if (other is null || ReferenceEquals(other, State) || !other.IsPlant || !other.IsAlive)
                continue;
            if (other.Row != State.Row || PlantStackRules.CellColumn(other) != column)
                continue;
            if (PlantStackRules.SlotOf(other.Definition) != slot)
                continue;
            return other;
        }
        return null;
    }

    private PlantActor? FindSiblingPlantActor(long handle)
    {
        var parent = GetParent();
        if (parent is null)
            return null;
        foreach (var child in parent.GetChildren())
        {
            if (child is PlantActor other && other.State is not null && other.State.Handle == handle)
                return other;
        }
        return null;
    }

    private void ApplyPumpkinShellVisual()
    {
        if (Sprite is null)
            return;
        if (State.IsPreview || !State.IsAlive || State.RemoveRequested)
        {
            if (Sprite.PumpkinBack is { } hidden)
                hidden.Visible = false;
            return;
        }

        if (State.Definition.Pumpkin is { } shellSpec)
        {
            // The shell's own body draws only group 0 (Pumpkin_front) while the normal plant
            // inside is alive: that plant's Draw paints group 1 (Pumpkin_back) first.
            var inner = FindSameCellSlot(PlantStackSlot.Normal);
            if (Sprite.Body is { } shellBody)
            {
                if (inner is not null)
                    shellBody.HiddenTracks.Add(shellSpec.BackTrack);
                else if (shellBody.HiddenTracks.Remove(shellSpec.BackTrack))
                    shellBody.QueueRedraw();
            }
            return;
        }

        if (PlantStackRules.SlotOf(State.Definition) != PlantStackSlot.Normal)
            return;

        var overlay = Sprite.PumpkinBack;
        var pumpkinState = FindSameCellSlot(PlantStackSlot.Pumpkin);
        if (pumpkinState is null || pumpkinState.Definition.Pumpkin is not { } pumpkinSpec ||
            pumpkinState.Definition.Reanim is not { } pumpkinVisual)
        {
            if (overlay is not null)
                overlay.Visible = false;
            return;
        }
        overlay ??= Sprite.EnsurePumpkinBack(Assets, pumpkinVisual.Body, pumpkinVisual.BodyIdle,
            pumpkinSpec.BackTrack);
        if (overlay is null)
            return;
        var pumpkinActor = FindSiblingPlantActor(pumpkinState.Handle);
        if (pumpkinActor?.Sprite is not { } pumpkinSprite || pumpkinSprite.Body is not { } sourceBody)
        {
            overlay.Visible = false;
            return;
        }
        overlay.Visible = true;
        // Plant::Draw 4016-4023: DrawRenderGroup uses the pumpkin reanim's current anim time
        // and its own colour state, translated by (pumpkin.mX-mX, pumpkin.mY-mY).
        overlay.Speed = sourceBody.Speed;
        overlay.SeekFramePosition(sourceBody.Cursor);
        overlay.SetExtraAdditiveColor(sourceBody.ExtraAdditiveColor);
        overlay.Position = new Vector2(pumpkinState.X - State.X, pumpkinState.Y - State.Y) +
                            pumpkinSprite.Position - Sprite.Position;
    }
}
