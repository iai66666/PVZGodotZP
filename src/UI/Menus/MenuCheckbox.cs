using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>Original options checkbox (options_checkbox0/1.png) with a drawn fallback.</summary>
public partial class MenuCheckbox : Control
{
    public Texture2D? Off;
    public Texture2D? On;
    public bool Checked { get; private set; }

    public event Action<bool>? Changed;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Linear;
        if (Size == Vector2.Zero)
            Size = new Vector2(42f, 39f);
    }

    public void SetChecked(bool value, bool notify = false)
    {
        Checked = value;
        QueueRedraw();
        if (notify)
            Changed?.Invoke(Checked);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left || !mouse.Pressed)
            return;
        SetChecked(!Checked, notify: true);
        AcceptEvent();
    }

    public override void _Draw()
    {
        var texture = Checked ? On : Off;
        if (texture != null)
        {
            DrawTextureRect(texture, new Rect2(Vector2.Zero, texture.GetSize()), false);
            return;
        }
        var rect = new Rect2(4f, 4f, 30f, 30f);
        DrawRect(rect, new Color(0.14f, 0.14f, 0.19f), true);
        DrawRect(rect, new Color(0.45f, 0.46f, 0.6f), false, 2f);
        if (Checked)
        {
            DrawLine(new Vector2(10f, 19f), new Vector2(16f, 27f), new Color(0.2f, 0.85f, 0.12f), 4f);
            DrawLine(new Vector2(16f, 27f), new Vector2(30f, 10f), new Color(0.2f, 0.85f, 0.12f), 4f);
        }
    }
}