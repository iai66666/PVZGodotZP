using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r105 "More Settings" entry on the selector main menu. It reuses ONLY original user-owned UI
/// art: in real 16:9 it is the original 3-slice stone button at content-local (808,546)
/// [screen 941,546,117x46 at 1066], sitting in the free right band; in 4:3 (and any non-16:9
/// fallback) it moves to the original SeedChooser_Button at content-local (622,556,156x42),
/// clear of the bags/flowers/Help and inside the 800x600 hit area. The caption is drawn with
/// the original bitmap face; the Chinese glyphs are tinted the original stone-button green.
/// This control is intentionally NOT added to SelectorMenuScreen._buttons or _labelButtons so
/// the existing original-button inventory/hit probes keep their exact counts.
/// </summary>
public partial class MoreSettingsButton : Control
{
    public static readonly Rect2 RightBandRect = new(808f, 546f, 117f, 46f);
    public static readonly Rect2 Inset800Rect = new(622f, 556f, 156f, 42f);

    public Texture2D? StoneLeft;
    public Texture2D? StoneMiddle;
    public Texture2D? StoneRight;
    public Texture2D? StoneDownLeft;
    public Texture2D? StoneDownMiddle;
    public Texture2D? StoneDownRight;
    public Texture2D? SeedButton;
    public Texture2D? SeedGlow;
    public MenuFont? Font;
    public string Label = "More Settings";
    public Color NormalColor = new(0f, 214f / 255f, 0f, 1f);
    public Color HoverColor = new(0f, 1f, 0f, 1f);
    public Color OutlineColor = Colors.Black;
    public int OutlinePixels = 1;
    public float LabelScale = 1f;
    public bool UseRightBand { get; private set; }
    public bool Interactive { get; private set; }
    public bool Hovered => _hovered;
    public bool PressedVisual => _pressed;
    public event Action? Pressed;

    private bool _hovered;
    private bool _pressed;
    private bool _hooked;

    public override void _Ready()
    {
        HookSignals();
        ApplyInteractive();
        ApplyLayout(UseRightBand);
    }

    private void HookSignals()
    {
        if (_hooked)
            return;
        _hooked = true;
        MouseEntered += () => { _hovered = true; QueueRedraw(); };
        MouseExited += () => { _hovered = false; _pressed = false; QueueRedraw(); };
    }

    /// <summary>Moves the widget between the wide right-band and the in-800 4:3 candidate.</summary>
    public void ApplyLayout(bool rightBand)
    {
        UseRightBand = rightBand;
        var rect = rightBand ? RightBandRect : Inset800Rect;
        Position = rect.Position;
        Size = rect.Size;
        QueueRedraw();
    }

    public void SetInteractive(bool interactive)
    {
        if (Interactive == interactive)
            return;
        Interactive = interactive;
        if (!interactive)
        {
            _hovered = false;
            _pressed = false;
        }
        ApplyInteractive();
        QueueRedraw();
    }

    private void ApplyInteractive()
    {
        MouseFilter = Interactive ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        MouseDefaultCursorShape = Interactive ? CursorShape.PointingHand : CursorShape.Arrow;
    }

    public override bool _HasPoint(Vector2 point) =>
        point.X >= 0f && point.Y >= 0f && point.X < Size.X && point.Y < Size.Y;

    public override void _GuiInput(InputEvent @event)
    {
        if (!Interactive)
            return;
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        if (mouse.Pressed)
        {
            if (!_HasPoint(mouse.Position))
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
        if (_HasPoint(mouse.Position))
            Pressed?.Invoke();
        AcceptEvent();
    }

    public override void _Draw()
    {
        if (UseRightBand)
            DrawStoneSlice();
        else
            DrawInsetButton();
        DrawCaption();
    }

    private void DrawStoneSlice()
    {
        var left = _pressed ? StoneDownLeft ?? StoneLeft : StoneLeft;
        var middle = _pressed ? StoneDownMiddle ?? StoneMiddle : StoneMiddle;
        var right = _pressed ? StoneDownRight ?? StoneRight : StoneRight;
        if (left == null || middle == null || right == null)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), _pressed ? new Color(0.43f, 0.44f, 0.52f) : new Color(0.55f, 0.56f, 0.62f));
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.22f, 0.23f, 0.29f), false, 2f);
            return;
        }
        var height = Size.Y;
        var leftW = left.GetWidth();
        var middleW = middle.GetWidth();
        var rightW = right.GetWidth();
        var x = 0f;
        DrawTextureRect(left, new Rect2(x, 0f, leftW, height), false, Colors.White);
        x += leftW;
        var repeat = (int)Math.Floor((Size.X - leftW - rightW) / middleW);
        while (repeat-- > 0)
        {
            DrawTextureRect(middle, new Rect2(x, 0f, middleW, height), false, Colors.White);
            x += middleW;
        }
        DrawTextureRect(right, new Rect2(x, 0f, rightW, height), false, Colors.White);
    }

    private void DrawInsetButton()
    {
        var tint = _pressed ? new Color(0.82f, 0.82f, 0.82f, 1f) : Colors.White;
        if (SeedButton != null)
            DrawTextureRect(SeedButton, new Rect2(Vector2.Zero, Size), false, tint);
        else
            DrawRect(new Rect2(Vector2.Zero, Size), _pressed ? new Color(0.42f, 0.28f, 0.13f) : new Color(0.56f, 0.36f, 0.15f));
        if (_hovered && SeedGlow != null)
            DrawTextureRect(SeedGlow, new Rect2(Vector2.Zero, Size), false, Colors.White);
    }

    private void DrawCaption()
    {
        if (Font == null || string.IsNullOrEmpty(Label))
            return;
        var available = Mathf.Max(20f, Size.X - 12f);
        var measured = Font.Measure(Label, 1f);
        var scale = measured > 0.01f && measured * LabelScale > available ? available / measured : LabelScale;
        var color = _hovered || _pressed ? HoverColor : NormalColor;
        Font.DrawCenteredWithOutline(this, Label, Size * 0.5f + new Vector2(0f, -1f), scale, color, OutlineColor, OutlinePixels);
    }
}
