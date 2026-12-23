using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// r153 P_31 PUMPKIN presentation ordering. Plant::CalcRenderOrder (Plant.cpp 505-531) assigns
/// MakeRenderOrder(RENDER_LAYER_PLANT, mRow, anOrder*5 - mX + 800): lilypad 0, normal 1,
/// pumpkin 2, flyer 3. The port draws every same-row plant actor with the same CanvasItem
/// ZIndex (row*10), so the original order inside that slot is the sibling child order. Before
/// this helper the order was the spawn order: planting a pumpkin before its inner plant (or
/// simply two different columns) then drew the outer shell / right column on the wrong side.
/// Every non-preview plant spawn re-sorts only the plant actor children and leaves all other
/// children at their original indices (their ZIndex layers are untouched).
/// </summary>
public sealed partial class ActorSceneBridge
{
    private void SortPlantActorsBySourceRenderOrder()
    {
        if (_entityLayer is null || !GodotObject.IsInstanceValid(_entityLayer))
            return;
        var children = _entityLayer.GetChildren();
        var byRow = new Dictionary<int, List<(int Index, Actor Actor, int Key)>>();
        for (var i = 0; i < children.Count; i++)
        {
            if (children[i] is not Actor actor || !GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (state is null || !state.IsPlant || state.IsPreview || !state.IsAlive)
                continue;
            if (!byRow.TryGetValue(state.Row, out var rowList))
            {
                rowList = new List<(int, Actor, int)>();
                byRow[state.Row] = rowList;
            }
            rowList.Add((i, actor, PlantStackRules.RenderOrderOffset(state.Definition, state.X)));
        }
        foreach (var rowList in byRow.Values)
        {
            if (rowList.Count < 2)
                continue;
            var sorted = new List<(int Index, Actor Actor, int Key)>(rowList);
            sorted.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Index.CompareTo(b.Index));
            var changed = false;
            for (var k = 0; k < rowList.Count; k++)
                if (!ReferenceEquals(sorted[k].Actor, rowList[k].Actor))
                {
                    changed = true;
                    break;
                }
            if (!changed)
                continue;
            // The row's plant children occupy one fixed set of sibling indices. Re-assign the
            // sorted actors to those same slots in ascending index order (MoveChild keeps all
            // non-plant children at their original indices).
            for (var k = 0; k < rowList.Count; k++)
                _entityLayer.MoveChild(sorted[k].Actor, rowList[k].Index);
        }
    }
}
