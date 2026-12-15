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
    /// <summary>
    /// Optional button-local convex hit polygon in the original GameSelector winding
    /// (left-normal positive inside). Null keeps the historical full-rectangle target.
    /// </summary>
    public Vector2[]? HitPolygon;
    // Float viewport coordinates can round-trip a point mathematically on an inclusive
    // polygon edge a few ulps outside. This is 0.001 px of signed distance, not a visual
    // enlargement of the source shape (the original used integer mouse/widget coords).
    private const float PolygonEdgeTolerance = 1e-3f;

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

    /// <summary>
    /// Source hit test: WidgetContainer first requires the strict widget rectangle
    /// ([0,width) x [0,height), from GameSelector Resize), then NewLawnButton::IsPointVisible
    /// runs PvzpIsPointInPolygon: for every edge cur->next, Perp(next-cur)=(-dy,dx),
    /// and Dot(Perp, point-cur) must be &gt;= 0. The edge itself is inclusive inside the rect.
    /// </summary>
    public bool HitTest(Vector2 point)
    {
        if (point.X < 0f || point.Y < 0f || point.X >= Size.X || point.Y >= Size.Y)
            return false;
        var polygon = HitPolygon;
        if (polygon == null || polygon.Length < 3)
            return true;
        for (var i = 0; i < polygon.Length; i++)
        {
            var cur = polygon[i];
            var next = polygon[(i + 1) % polygon.Length];
            var edge = next - cur;
            var perp = new Vector2(-edge.Y, edge.X);
            if (perp.Dot(point - cur) < -PolygonEdgeTolerance * perp.Length())
                return false;
        }
        return true;
    }

    // Godot asks the control itself for pointer hit testing (hover, enter/exit, clicks),
    // so routing it through HitTest keeps all mouse visual state on the same geometry.
    public override bool _HasPoint(Vector2 point) => HitTest(point);

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        if (mouse.Pressed)
        {
            if (!HitTest(mouse.Position))
                return;
            _pressed = true;
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (!_pressed)
            return;
        _pressed = false;
        QueueRedraw();
        if (HitTest(mouse.Position))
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
