using System;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 LAST_STAND UI: the original board "store button" is reused as an onslaught button.
/// Challenge::LastStandUpdate 5224-5242 shows it (state NORMAL, mNextSurvivalStageCounter==0) with
/// label START_ONSLAUGHT + rect (300,559,210,46) at stage0 or CONTINUE_ONSLAUGHT + rect
/// (270,559,257,46) afterwards; clicking sets the onslaught state (Board.cpp 4742-4749).
/// </summary>
public sealed partial class LevelScene
{
    // Probe-visible snapshot of the last drawn/clickable button.
    internal Rect2 LastStandDrawnButtonRect { get; private set; }
    internal string LastStandDrawnButtonLabel { get; private set; } = string.Empty;

    private void DrawLastStandOnslaughtButton(CanvasItem canvas)
    {
        if (_runtime == null || !_runtime.LastStandButtonAvailable)
            return;
        var rect = _runtime.LastStandButtonRect;
        var key = _runtime.LastStandButtonLabelKey;
        var fallback = key == "START_ONSLAUGHT" ? "Start Onslaught" : "Continue Onslaught";
        var label = _loc.Text(key, fallback);
        var hover = rect.HasPoint(GetLocalMousePosition());
        DrawStoneButton(canvas, rect, label, false, hover);
        LastStandDrawnButtonRect = rect;
        LastStandDrawnButtonLabel = label;
    }

    private bool TryHandleLastStandButtonClick(Vector2 position)
    {
        if (_runtime == null || !_runtime.LastStandButtonAvailable)
            return false;
        if (!_runtime.LastStandButtonRect.HasPoint(position))
            return false;
        return _runtime.TryStartLastStandOnslaught();
    }
}
