using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Texture-driven menu hit target. It draws the original button/label art (with
/// an optional highlight replacement) and falls back to a simple slate plate
/// with a bitmap-font caption when the local asset is missing.
/// </summary>
public partial class MenuButton : Control
{
    public Texture2D? Normal;
    public Texture2D? Hover;
    public Texture2D? Down;
    public Vector2 TextureOffset = Vector2.Zero;
    public bool Locked;
    public Color LockedTint = new(0.58f, 0.58f, 0.58f, 0.96f);
    public string FallbackText = string.Empty;
    public MenuFont? Font;
    public string OverlayText = string.Empty;
    public MenuFont? OverlayFont;
    public Color OverlayColor = new(0.36f, 0.93f, 0.27f);
    public Color OverlayOutline = Colors.Black;
    public int OverlayOutlinePixels = 2;
    public float OverlayScale = 1f;
    public Vector2 OverlayCenter;

    private bool _hovered;
    private bool _pressed;

    /// <summary>True only while the left button is held with the pointer over the button.</summary>
    public bool IsPressedAndHovered => _pressed && _hovered;

    public event Action? Pressed;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Linear;
        MouseEntered += () =>
        {
            _hovered = true;
            QueueRedraw();
        };
        MouseExited += () =>
        {
            _hovered = false;
            QueueRedraw();
        };
        if (OverlayCenter == Vector2.Zero)
            OverlayCenter = Size * 0.5f;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        if (mouse.Pressed)
        {
            _pressed = true;
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (!_pressed)
            return;
        _pressed = false;
        QueueRedraw();
        if (new Rect2(Vector2.Zero, Size).HasPoint(mouse.Position))
            Pressed?.Invoke();
        AcceptEvent();
    }

    public override void _Draw()
    {
        var texture = _pressed && Down != null
            ? Down
            : _hovered && Hover != null && !Locked
                ? Hover
                : Normal;
        if (texture != null)
        {
            var tint = Locked ? LockedTint : Colors.White;
            DrawTextureRect(texture, new Rect2(TextureOffset, texture.GetSize()), false, tint);
        }
        else
        {
            var rect = new Rect2(Vector2.Zero, Size);
            DrawRect(rect, new Color(0.16f, 0.17f, 0.23f, 0.95f), true);
            DrawRect(rect, Locked ? new Color(0.35f, 0.35f, 0.42f) : new Color(0.55f, 0.56f, 0.7f), false, 2f);
            if (Font != null && !string.IsNullOrEmpty(FallbackText))
                Font.DrawCenteredWithOutline(this, FallbackText, Size * 0.5f, 0.85f,
                    new Color(0.95f, 0.93f, 0.82f), Colors.Black, 1);
        }

        if (OverlayFont != null && !string.IsNullOrEmpty(OverlayText))
            OverlayFont.DrawCenteredWithOutline(this, OverlayText, OverlayCenter, OverlayScale,
                OverlayColor, OverlayOutline, OverlayOutlinePixels);
    }
}
