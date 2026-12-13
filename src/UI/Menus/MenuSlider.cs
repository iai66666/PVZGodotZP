using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>Original options slider (slot + stone-droplet knob), 0..1.</summary>
public partial class MenuSlider : Control
{
    public Texture2D? Slot;
    public Texture2D? Knob;
    public Vector2 SlotOffset = new(0f, 11f);
    public Vector2 KnobOffset = Vector2.Zero;
    public float SlotWidth = 135f;
    public float Value { get; private set; } = 0.5f;

    private bool _dragging;

    public event Action<float>? Changed;
    public event Action? DragEnded;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Linear;
        if (Size == Vector2.Zero)
            Size = new Vector2(SlotWidth, 29f);
    }

    public void SetValue(float value, bool notify = false)
    {
        Value = Mathf.Clamp(value, 0f, 1f);
        QueueRedraw();
        if (notify)
            Changed?.Invoke(Value);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            if (mouse.Pressed)
            {
                _dragging = true;
                SetFromX(mouse.Position.X);
                AcceptEvent();
            }
            else if (_dragging)
            {
                _dragging = false;
                DragEnded?.Invoke();
                AcceptEvent();
            }
            return;
        }
        if (@event is InputEventMouseMotion motion && _dragging)
        {
            SetFromX(motion.Position.X);
            AcceptEvent();
        }
    }

    private void SetFromX(float localX)
    {
        var knobWidth = Knob?.GetWidth() ?? 14f;
        var travel = Math.Max(1f, SlotWidth - knobWidth);
        var value = Mathf.Clamp((localX - SlotOffset.X - knobWidth * 0.5f) / travel, 0f, 1f);
        SetValue(value, notify: true);
    }

    public override void _Draw()
    {
        if (Slot != null)
        {
            DrawTextureRect(Slot, new Rect2(SlotOffset, Slot.GetSize()), false);
        }
        else
        {
            DrawRect(new Rect2(SlotOffset.X, SlotOffset.Y + 3f, SlotWidth, 4f), new Color(0.1f, 0.1f, 0.14f));
            DrawRect(new Rect2(SlotOffset.X, SlotOffset.Y + 3f, SlotWidth, 1f), new Color(0.4f, 0.41f, 0.52f));
        }

        var width = Knob?.GetWidth() ?? 14f;
        var travel = Math.Max(1f, SlotWidth - width);
        var x = Mathf.Round(SlotOffset.X + Value * travel);
        var y = KnobOffset.Y;
        if (Knob != null)
        {
            DrawTextureRect(Knob, new Rect2(new Vector2(x, y), Knob.GetSize()), false);
        }
        else
        {
            DrawRect(new Rect2(x, y + 4f, width, 20f), new Color(0.45f, 0.46f, 0.62f));
            DrawRect(new Rect2(x + 2f, y + 6f, width - 4f, 16f), new Color(0.6f, 0.61f, 0.75f));
        }
    }
}