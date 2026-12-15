using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Transparent hit target tracked onto the reanim "woodsign2" track ("If this isn't you,
/// click here!"). GameSelector.cpp: mChangeUserButton is 250x30 at track origin + (24,10);
/// the board uses SelectorScreen_WoodSign2_press while the mouse is over/down on it.
/// </summary>
public partial class WoodSignHotspot : Control
{
    public event Action? Pressed;
    public event Action? VisualChanged;
    public bool Hovered { get; private set; }
    public bool Down { get; private set; }
    public bool PressedVisual => Hovered || Down;
    private bool _pressedInside;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
    }

    private void OnMouseEntered()
    {
        if (Hovered)
            return;
        Hovered = true;
        VisualChanged?.Invoke();
    }

    private void OnMouseExited()
    {
        if (!Hovered && !Down && !_pressedInside)
            return;
        Hovered = false;
        Down = false;
        _pressedInside = false;
        VisualChanged?.Invoke();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        if (mouse.Pressed)
        {
            if (!Down)
            {
                Down = true;
                VisualChanged?.Invoke();
            }
            _pressedInside = true;
            AcceptEvent();
            return;
        }
        if (!_pressedInside)
            return;
        _pressedInside = false;
        var inside = new Rect2(Vector2.Zero, Size).HasPoint(mouse.Position);
        var wasDown = Down;
        Down = false;
        if (wasDown)
            VisualChanged?.Invoke();
        if (inside)
            Pressed?.Invoke();
        AcceptEvent();
    }

    public void ResetState()
    {
        if (!Hovered && !Down && !_pressedInside)
            return;
        Hovered = false;
        Down = false;
        _pressedInside = false;
        VisualChanged?.Invoke();
    }

    public void SetInteractive(bool interactive)
    {
        var filter = interactive ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (MouseFilter != filter)
            MouseFilter = filter;
        if (!interactive)
            ResetState();
    }
}
