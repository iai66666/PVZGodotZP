using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r105 "More settings" page, opened from the selector main menu's More Settings button.
/// It is the new home of the migrated 16:9 option:
///   * ON + real 16:9: the whole visible window is the wide 1066x600 blank-paper
///     challenge_background (same stone title strip and paper as the original challenge /
///     almanac pages); the heading and single setting row stay centered with the original
///     800x600 content (+133 screen).
///   * 4:3 OFF (or a non-16:9 / missing-wide-asset fallback): the original 800x600
///     challenge background is drawn at 1:1. The original 800 file is preferred when the
///     local startup_slice has it; the original almanac paper is the visible last fallback.
/// The widget row uses the original options_checkbox0/1 art and the original options label
/// font; the Back button is the original options back-to-game 360x100 button artwork with the
/// original green caption convention. Toggling writes video/widescreen16x9 via MenuSettings.Save
/// and calls WidescreenLayout.ApplyDisplayMode immediately (no reload), so the root binder moves
/// to (133,0), the page background switches, and the checkbox keeps hit-testing in local coords.
/// The rows are data-driven (id / rect / label key / getter / toggle) so a second option can be
/// added later without touching the drawing or hit-test code.
/// </summary>
public partial class MoreSettingsOverlay : Control
{
    public static readonly Rect2 WidescreenCheckboxRect = new(471f, 241f, 46f, 45f);
    public static readonly Rect2 BackButtonRect = new(218f, 432f, 360f, 100f);
    private static readonly Rect2 SurfaceRect = new(0f, 0f, 800f, 600f);

    private static readonly Color LabelColor = new(107f / 255f, 109f / 255f, 145f / 255f, 1f);
    private static readonly Color CnLabelColor = new(107f / 255f, 109f / 255f, 144f / 255f, 1f);
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);
    private static readonly Color TitleGrey = new(220f / 255f, 220f / 255f, 220f / 255f, 1f);
    private static readonly Color PaperFallback = new(0.96f, 0.83f, 0.56f, 1f);

    public MenuAssets Assets = null!;
    public StartupLocalization? Localization;
    public Action? Closed;

    /// <summary>True while this page is alive (also read by SelectorMenuScreen dialog guards).</summary>
    public bool IsOpen => !_closed && GodotObject.IsInstanceValid(this);
    public int SettingRowCount => _rows.Count;
    public string FirstSettingRowId => _rows.Count > 0 ? _rows[0].Id : string.Empty;
    public Vector2 DialogDragOffset => _dialogDrag.Offset;
    public bool DialogDragging => _dialogDrag.IsDragging;
    public Rect2 SurfaceLocalRect => SurfaceRect;

    /// <summary>Which background the page is currently drawing ("widescreen_challenge_1066",
    /// "original_800" or "fallback_color"). Read by the real-window probe.</summary>
    public string BackgroundKind
    {
        get
        {
            if (WidescreenArt.IsActive(this))
            {
                var wide = WidescreenArt.SharedPageBackground();
                if (wide != null)
                    return "widescreen_challenge_1066";
            }
            return _originalBackground != null ? "original_800" : "fallback_color";
        }
    }

    private readonly List<SettingRow> _rows = new();
    private readonly DialogDrag _dialogDrag = new();
    private MenuFont? _titleFont;
    private MenuFont? _labelFont;
    private MenuFont? _backFontEn;
    private MenuFont? _backFontHoverEn;
    private MenuFont? _backFontCn;
    private Texture2D? _checkboxOff;
    private Texture2D? _checkboxOn;
    private Texture2D? _backNormal;
    private Texture2D? _backDownTexture;
    private Texture2D? _originalBackground;
    private bool _closed;
    private bool _backDown;

    private sealed class SettingRow
    {
        public string Id = string.Empty;
        public Rect2 Rect;
        public string LabelKey = string.Empty;
        public string LabelFallback = string.Empty;
        public Func<bool> Read = () => false;
        public Action Toggle = () => { };
    }

    public override void _Ready()
    {
        MenuSettings.EnsureLoaded();
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3000;

        var chinese = Localization?.IsChinese == true;
        _titleFont = chinese
            ? Localization?.BigFont ?? Localization?.Font ?? Assets.Font("cn24b")
            : Assets.Font("HouseofTerror28") ?? Assets.Font("DwarvenTodcraft24");
        // Same face/roles as the r104 main-menu Options panel labels: cn19 (font6) for CN,
        // DwarvenTodcraft18 for EN; both are original bitmap faces from startup_slice.
        _labelFont = chinese
            ? Localization?.Font ?? Localization?.OptionsFont
            : Assets.Font("DwarvenTodcraft18");
        _backFontEn = Assets.Font("DwarvenTodcraft36GreenInset");
        _backFontHoverEn = Assets.Font("DwarvenTodcraft36BrightGreenInset") ?? _backFontEn;
        _backFontCn = chinese ? Localization?.BigFont ?? Localization?.Font : null;

        _checkboxOff = Assets.Texture("options_checkbox0.png") ?? Assets.Texture("options_checkbox_off.png");
        _checkboxOn = Assets.Texture("options_checkbox1.png") ?? Assets.Texture("options_checkbox_on.png");
        _backNormal = Assets.Texture("options_backtogamebutton0.png") ?? Assets.Texture("options_button.png");
        _backDownTexture = Assets.Texture("options_backtogamebutton2.png") ?? Assets.Texture("options_button_down.png");

        // 4:3 uses the original 800x600 challenge page when the local user-owned asset is
        // present. The original almanac paper is only a last-resort visual fallback; the wide
        // 1066 PNG in the wide root is NEVER cropped or scaled down into 4:3.
        _originalBackground = Localization?.Texture("images/Challenge_Background.jpg")
                              ?? Assets.Texture("images/Challenge_Background.jpg")
                              ?? Assets.Texture("Challenge_Background.jpg")
                              ?? Assets.Texture("images/Almanac_IndexBack.jpg");

        _rows.Add(new SettingRow
        {
            Id = "widescreen16x9",
            Rect = WidescreenCheckboxRect,
            LabelKey = "OPTIONS_WIDESCREEN",
            LabelFallback = chinese ? "16:9 屏幕" : "16:9 Widescreen",
            Read = () => MenuSettings.Widescreen16x9,
            Toggle = ToggleWidescreen,
        });

        var viewport = GetViewport();
        if (viewport != null)
            viewport.SizeChanged += OnViewportSizeChanged;
        GD.Print($"MORE SETTINGS open rows={_rows.Count} background={BackgroundKind} {WidescreenLayout.DescribeState()} " +
                 $"fourThreeBackground={(GodotObject.IsInstanceValid(_originalBackground) ? _originalBackground!.GetWidth() + "x" + _originalBackground!.GetHeight() : "missing")}");
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        var viewport = GetViewport();
        if (viewport != null && GodotObject.IsInstanceValid(viewport))
            viewport.SizeChanged -= OnViewportSizeChanged;
    }

    private void OnViewportSizeChanged() => QueueRedraw();

    private string L(string key, string fallback) => Localization?.Get(key, fallback) ?? fallback;

    /// <summary>r105: migrated 16:9 option — immediate apply + persistence, no scene reload.</summary>
    private void ToggleWidescreen()
    {
        MenuSettings.Widescreen16x9 = !MenuSettings.Widescreen16x9;
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"MORE SETTINGS save failed: {exception.Message}"); }
        MenuAudio.PlayClick();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9, resizeWindow: true);
        GD.Print($"MORE SETTINGS widescreen16x9 toggled: {MenuSettings.Widescreen16x9} {WidescreenLayout.DescribeState()} " +
                 $"background={BackgroundKind}");
        QueueRedraw();
    }

    private static void DrawBaseline(CanvasItem canvas, MenuFont? font, string text, float originX,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top), scale, color);
    }

    private static void DrawBaselineRight(CanvasItem canvas, MenuFont? font, string text, float rightX,
        float baselineY, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawBaseline(canvas, font, text, rightX - font.Measure(text, 1f), baselineY, 1f, color);
    }

    private static void DrawBaselineCentered(CanvasItem canvas, MenuFont? font, string text, float centerX,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawBaseline(canvas, font, text, centerX - font.Measure(text, scale) * 0.5f, baselineY, scale, color);
    }

    private static void DrawBaselineCenteredWithOutline(CanvasItem canvas, MenuFont? font, string text,
        float centerX, float baselineY, float scale, Color color, Color outline, int pixels)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.DrawWithOutline(canvas, text,
            new Vector2(centerX - font.Measure(text, scale) * 0.5f + bounds.Left, baselineY + bounds.Top),
            scale, color, outline, pixels);
    }

    private static void DrawCnGlyphPass(CanvasItem canvas, MenuFont font, string text, float penX,
        float cellTop, Color color)
    {
        var pen = penX;
        foreach (var character in text)
        {
            var one = character.ToString();
            if (character != ' ' && character != '\t' && character != '\n' && character != '\r')
            {
                var bounds = font.InkBounds(one, 1f);
                font.Draw(canvas, one, new Vector2(pen + bounds.Left, cellTop), 1f, color);
            }
            pen += Math.Max(1f, font.Measure(one, 1f) - 1f);
        }
    }

    private static void DrawCnGlyphText(CanvasItem canvas, MenuFont? font, string text, float penX,
        float cellTop, Color fill, float shadowDx = 1f, float shadowDy = 1f)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawCnGlyphPass(canvas, font, text, penX + shadowDx, cellTop + shadowDy, Colors.Black);
        DrawCnGlyphPass(canvas, font, text, penX, cellTop, fill);
    }

    private static float CnNativeWidth(MenuFont font, string text)
    {
        var width = 0f;
        foreach (var character in text)
            width += Math.Max(1f, font.Measure(character.ToString(), 1f) - 1f);
        return width;
    }

    public override void _Draw()
    {
        DrawPageBackground();
        DrawSetTransform(_dialogDrag.Offset);

        var title = L("MORE_SETTINGS", "More Settings");
        DrawBaselineCentered(this, _titleFont, title, 400f, 60f, 1f, TitleGrey);

        foreach (var row in _rows)
        {
            // Chinese labels are supplied by the row's localized fallback: the shared
            // StartupLocalization._strings map always contains the English base table, so
            // Get("OPTIONS_WIDESCREEN") would otherwise return the English caption in CN.
            var label = Localization?.IsChinese == true ? row.LabelFallback : L(row.LabelKey, row.LabelFallback);
            var checkbox = row.Rect;
            if (Localization?.IsChinese == true && _labelFont != null)
            {
                DrawCnGlyphText(this, _labelFont, label,
                    checkbox.Position.X - 9f - CnNativeWidth(_labelFont, label),
                    checkbox.Position.Y + 2f, CnLabelColor);
            }
            else
            {
                DrawBaselineRight(this, _labelFont, label, checkbox.Position.X - 9f,
                    checkbox.Position.Y + 22f, LabelColor);
            }
            var image = row.Read() ? _checkboxOn : _checkboxOff;
            if (image != null)
                DrawTextureRect(image, new Rect2(checkbox.Position, image.GetSize()), false, Colors.White);
            else
                DrawRect(new Rect2(checkbox.Position, new Vector2(42f, 39f)),
                    row.Read() ? new Color(0.25f, 0.8f, 0.25f) : new Color(0.2f, 0.25f, 0.3f));
        }

        DrawBackButton();
    }

    private void DrawPageBackground()
    {
        if (WidescreenArt.IsActive(this))
        {
            var wide = WidescreenArt.SharedPageBackground();
            if (wide != null)
            {
                var origin = WidescreenArt.Origin1066(this);
                DrawTextureRect(wide, new Rect2(origin.X, origin.Y, 1066f, 600f), false, Colors.White);
                return;
            }
        }
        if (_originalBackground != null)
        {
            DrawTextureRect(_originalBackground, SurfaceRect, false, Colors.White);
            return;
        }
        DrawRect(SurfaceRect, PaperFallback);
    }

    private void DrawBackButton()
    {
        var hover = BackButtonRect.HasPoint(GetLocalMousePosition() - _dialogDrag.Offset);
        var down = _backDown && hover;
        var texture = down && _backDownTexture != null ? _backDownTexture : _backNormal;
        if (texture != null)
            DrawTextureRect(texture, BackButtonRect, false, Colors.White);
        else
            DrawRect(BackButtonRect, new Color(0.3f, 0.31f, 0.4f));

        var label = L("MORE_SETTINGS_BACK", "Back");
        if (Localization?.IsChinese == true)
        {
            var cnFont = _backFontCn;
            if (cnFont == null)
                return;
            var fill = hover || down ? CnGreenHover : CnGreen;
            var penX = BackButtonRect.Position.X + BackButtonRect.Size.X * 0.5f - 1f -
                       CnNativeWidth(cnFont, label) * 0.5f + (down ? 2f : 0f);
            var cellTop = BackButtonRect.Position.Y + (down ? 1f : -5f) + 34f;
            DrawCnGlyphText(this, cnFont, label, penX, cellTop, fill, -2f, -1f);
            return;
        }
        var font = hover || down ? _backFontHoverEn : _backFontEn;
        if (font == null)
            return;
        var offsetY = down ? -4f : -5f;
        var baseline = BackButtonRect.Position.Y + offsetY +
                       (BackButtonRect.Size.Y - font.Base / 6f - 1f + font.Base) / 2f;
        DrawBaselineCenteredWithOutline(this, font, label,
            BackButtonRect.Position.X - 2f + BackButtonRect.Size.X * 0.5f, baseline, 1f, Colors.White,
            new Color(0f, 0f, 0f, 0f), 0);
    }

    public override bool _HasPoint(Vector2 point)
    {
        var half = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
        if (half <= 0.01f)
            return point.X >= 0f && point.Y >= 0f && point.X < 800f && point.Y < 600f;
        return point.X >= -half - 0.01f && point.X <= 800f + half + 0.01f &&
               point.Y >= -0.01f && point.Y <= 600f + 0.01f;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_closed)
            return;
        if (@event is InputEventMouseMotion motion)
        {
            if (_dialogDrag.IsDragging)
            {
                _dialogDrag.Move(motion.Position, SurfaceRect, SurfaceRect.Size);
                QueueRedraw();
            }
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        if (_dialogDrag.IsDragging)
        {
            if (!mouse.Pressed)
            {
                _dialogDrag.End();
                QueueRedraw();
            }
            AcceptEvent();
            return;
        }
        if (mouse.Pressed)
        {
            var position = mouse.Position - _dialogDrag.Offset;
            foreach (var row in _rows)
            {
                if (!row.Rect.HasPoint(position))
                    continue;
                row.Toggle();
                AcceptEvent();
                return;
            }
            if (BackButtonRect.HasPoint(position))
            {
                _backDown = true;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (!mouse.DoubleClick && _dialogDrag.Begin(mouse.Position, SurfaceRect))
            {
                _backDown = false;
                QueueRedraw();
                AcceptEvent();
            }
            return;
        }
        if (_backDown)
        {
            _backDown = false;
            var inside = BackButtonRect.HasPoint(mouse.Position - _dialogDrag.Offset);
            QueueRedraw();
            if (inside)
                ClosePage();
            AcceptEvent();
        }
    }

    private void ClosePage()
    {
        if (_closed)
            return;
        _closed = true;
        _dialogDrag.Reset();
        MenuAudio.PlayClick();
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"MORE SETTINGS close save failed: {exception.Message}"); }
        Closed?.Invoke();
        QueueFree();
    }

    public override void _Input(InputEvent @event)
    {
        if (_closed)
            return;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (key.Keycode == Key.Escape)
        {
            ClosePage();
            GetViewport().SetInputAsHandled();
        }
    }
}
