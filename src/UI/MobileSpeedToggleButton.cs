using System;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI;

/// <summary>
/// v1.0.0 mobile-only battle speed button. Draws the exact original 117x46 stone button of
/// the battle screen's top-right Menu button through the shared StoneButtonArt painter
/// (button_left/middle/right slices, button_down_* + 1px shift while pressed, cn19 green
/// glyphs with their native (-2,-1) black inset shadow, bright green hover fill and
/// DwarvenTodcraft18BrightGreenInset EN face - here the caption is Chinese in every
/// locale and fixed to 切换流速). No custom art, font, size or colours are introduced.
///
/// The control lives in the PerformanceDisplay overlay in physical window pixels directly
/// above the bottom-left FPS/TPS readout. The stone art is drawn in its original logical
/// 800x600 units with DrawSetTransform(UiScale) so the result is pixel-identical to the
/// in-battle Menu button at the same canvas_items stretch factor. It is only made visible
/// by PerformanceDisplay after the MobilePlatform OS check; this class itself has no
/// platform or game-state policy. Pointer input is the ordinary Control mouse path the
/// whole game already uses (Android/iOS Godot turns touch into that same mouse input).
/// </summary>
public partial class MobileSpeedToggleButton : Control
{
    public const string Caption = "切换流速";
    public const float LogicalWidth = 117f;
    public const float LogicalHeight = 46f;
    public static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    public static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);

    /// <summary>Logical-pixel -> window-pixel factor, the same LayoutScale as the FPS readout.</summary>
    public float UiScale { get; private set; } = 1f;
    public bool Hovered { get; private set; }
    public bool PointerHeld { get; private set; }
    /// <summary>Original stone down art only while the held pointer stays inside the button.</summary>
    public bool Down => PointerHeld && Hovered;
    /// <summary>Number of completed in-rect clicks (probe/read-only).</summary>
    public int ActivatedCount { get; private set; }
    public string CaptionFontName => CaptionFont?.Name ?? "missing";

    public event Action? Activated;

    private MenuAssets? _assets;
    private MenuFont? CaptionFont;
    private bool _configured;

    public void Configure(MenuAssets assets)
    {
        _assets = assets;
        CaptionFont = assets.Font("cn19");
        if (CaptionFont == null)
            GD.PushWarning("MOBILE_UI cn19 font missing for the speed toggle caption");
        if (!_configured)
        {
            _configured = true;
            MouseFilter = MouseFilterEnum.Stop;
            FocusMode = FocusModeEnum.None;
            ProcessMode = ProcessModeEnum.Always;
            // The in-battle HUD layer (which paints the top-right Menu stone button) uses
            // nearest sampling; use the same here for identical slice pixels when scaled.
            TextureFilter = TextureFilterEnum.Nearest;
            ClipContents = false;
            SetAnchorsPreset(LayoutPreset.TopLeft);
            MouseEntered += OnMouseEntered;
            MouseExited += OnMouseExited;
        }
    }

    /// <summary>Physical window-pixel rect (parent overlay coordinates) + logical draw scale.</summary>
    public void ApplyLayout(Rect2 physicalRect, float uiScale)
    {
        if (uiScale <= 0f || !float.IsFinite(uiScale))
            uiScale = 1f;
        var changed = Position != physicalRect.Position || Size != physicalRect.Size ||
                      MathF.Abs(UiScale - uiScale) > 0.0001f;
        Position = physicalRect.Position;
        Size = physicalRect.Size;
        UiScale = uiScale;
        if (changed)
            QueueRedraw();
    }

    public void ResetPointerState()
    {
        var changed = PointerHeld || Hovered;
        PointerHeld = false;
        Hovered = false;
        if (changed)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_assets == null || CaptionFont == null)
            return;
        DrawSetTransform(Vector2.Zero, 0f, new Vector2(UiScale, UiScale));
        StoneButtonArt.Draw(this, new Rect2(0f, 0f, LogicalWidth, LogicalHeight), Caption, Down, Hovered,
            chinese: true,
            name => _assets.Texture("images/" + name),
            name => _assets.Font(name),
            CnGreen, CnGreenHover);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            SetHovered(Inside(motion.Position));
            return;
        }
        if (@event is not InputEventMouseButton button || button.ButtonIndex != MouseButton.Left)
            return;
        var inside = Inside(button.Position);
        if (button.Pressed)
        {
            PointerHeld = true;
            SetHovered(inside);
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (!PointerHeld)
            return;
        PointerHeld = false;
        SetHovered(inside);
        QueueRedraw();
        if (inside)
        {
            ActivatedCount++;
            Activated?.Invoke();
        }
        AcceptEvent();
    }

    private void OnMouseEntered() => SetHovered(true);

    private void OnMouseExited() => SetHovered(false);

    private bool Inside(Vector2 localPosition) => new Rect2(Vector2.Zero, Size).HasPoint(localPosition);

    private void SetHovered(bool value)
    {
        if (Hovered == value)
            return;
        Hovered = value;
        QueueRedraw();
    }
}
