using System;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Native NewOptionsDialog for the main-menu Options overlay (r9 font/texture fix).
/// Opens with mFromGameSelector=true, so the +5/+10/+15/+20 offsets apply. The old
/// overlay faked the labels with DwarvenTodcraft24 scaled to 0.70/0.72 and an outlined
/// 24px OK caption; the original EN labels are DwarvenTodcraft18 (RGB 107,109,145, no
/// outline) right-aligned at dialog-local (186,145)/(186,177)/(274,212)/(274,249), the
/// OK caption is DwarvenTodcraft36GreenInset/BrightGreenInset white, and sliders,
/// checkboxes and the big button use the native r6/r9 images at their source rects.
/// CN keeps the project mapping cn15 labels / cn36 OK caption. All pixels are drawn
/// from the original option assets in the shared startup_slice bundle.
/// </summary>
public partial class OptionsOverlay : Control
{
    public MenuAssets Assets = null!;
    public StartupLocalization? Localization;
    public bool Standalone;
    public Action? Closed;
    /// <summary>r106: invoked after this dialog has closed so the host opens the normal MoreSettings page.</summary>
    public Action? MoreSettingsRequested;

    private MenuFont? _labelFont;
    private MenuFont? _okFontEn;
    private MenuFont? _okFontHoverEn;
    private MenuFont? _okFontCn;
    private Texture2D? _panel;
    private Texture2D? _slot;
    private Texture2D? _knob;
    private Texture2D? _checkboxOff;
    private Texture2D? _checkboxOn;
    private Texture2D? _okNormal;
    private Texture2D? _okDownTexture;

    private bool _closed;
    private bool _okDown;
    private bool _moreSettingsDown;
    private int _activeSlider = -1;
    private bool _dragging;
    private float _dragRelX;
    // r108: explicit opt-in — the main-menu Options "tombstone" panel is one of the three
    // dialogs allowed to drag (pause Options and GAME PAUSED are the other two).
    private readonly DialogDrag _dialogDrag = new(DialogDragTarget.MenuOptions);

    /// <summary>r87-dialogs: current translation from the default panel origin.</summary>
    public Vector2 DialogDragOffset => _dialogDrag.Offset;
    public bool DialogDragging => _dialogDrag.IsDragging;

    // NewOptionsDialog: panel at (188,51); widget rects local (199,116)/(199,143)/(283,175)/
    // (284,206)/(30,381) plus mFromGameSelector offsets +5,+10,+15,+20 (source r9-assets §2).
    private static readonly Vector2 PanelPosition = new(188f, 51f);
    private static readonly Vector2 PanelSize = new(423f, 498f);
    private static readonly Rect2 MusicSliderRect = new(387f, 51f + 116f + 5f, 135f, 40f);
    private static readonly Rect2 SfxSliderRect = new(387f, 51f + 143f + 10f, 135f, 40f);
    private static readonly Rect2 AccelCheckboxRect = new(188f + 283f, 51f + 175f + 15f, 46f, 45f);
    private static readonly Rect2 FullCheckboxRect = new(188f + 284f, 51f + 206f + 20f, 46f, 45f);
    private static readonly Rect2 OkButtonRect = new(188f + 30f, 51f + 381f, 360f, 100f);
    // r106: same 209x46 original stone button as the pause menu's Restart Level / Main Menu.
    // Placed directly above (8px gap) the original bottom OK slab, in the blank lower panel area.
    public static readonly Rect2 MoreSettingsButtonRect = new(295f, 378f, 209f, 46f);
    private const float SliderTrackWidth = 135f;
    private const float SliderKnobWidth = 22f;
    private const float SliderKnobTravel = SliderTrackWidth - SliderKnobWidth;
    private static readonly Color LabelColor = new(107f / 255f, 109f / 255f, 145f / 255f, 1f);
    // CN 1.0 gdi42 effective label fill from cn_12 pixel fit: (107,109,144), one blue
    // level below the exe's requested (107,109,145) (source-r10: 144 is ~2x lower MAE).
    private static readonly Color CnLabelColor = new(107f / 255f, 109f / 255f, 144f / 255f, 1f);
    // CN 1.0 gdi42 normal stone/button fill sampled from cn_12 (not 46/230/46).
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    // Bright/hover: original CN reference has no hover frame; (0,255,0) is the EN Inset
    // normal->Bright green ramp (196->233) applied to the measured normal G=214.
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);

    public override void _Ready()
    {
        MenuSettings.EnsureLoaded();
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Nearest;
        ZIndex = 3000;

        var chinese = Localization?.IsChinese == true;
        // EN labels: FONT_DWARVENTODCRAFT18 (NOT the 24px dialog header). CN uses the
        // gdi42 bitmap font6 (exported as cn19, NOT OptionsFont/cn15): native screenshot
        // cn_12 matches font6 at 1:1 with cell_w advances.
        _labelFont = chinese
            ? Localization?.Font ?? Localization?.OptionsFont
            : Assets.Font("DwarvenTodcraft18");
        _okFontEn = Assets.Font("DwarvenTodcraft36GreenInset");
        _okFontHoverEn = Assets.Font("DwarvenTodcraft36BrightGreenInset") ?? _okFontEn;
        _okFontCn = chinese ? Localization?.BigFont ?? Localization?.Font : null;

        _panel = Localization?.OptionsPanel() ?? Assets.Texture("options_panel.png");
        _slot = Assets.Texture("options_sliderslot.png") ?? Assets.Texture("options_slider_slot.png");
        _knob = Assets.Texture("options_sliderknob2.png") ?? Assets.Texture("options_slider_knob.png");
        _checkboxOff = Assets.Texture("options_checkbox0.png") ?? Assets.Texture("options_checkbox_off.png");
        _checkboxOn = Assets.Texture("options_checkbox1.png") ?? Assets.Texture("options_checkbox_on.png");
        _okNormal = Assets.Texture("options_backtogamebutton0.png") ?? Assets.Texture("options_button.png");
        _okDownTexture = Assets.Texture("options_backtogamebutton2.png") ?? Assets.Texture("options_button_down.png");
        if (_labelFont == null)
            GD.PushWarning("MENU options: no label font available");

        GD.Print($"MENU options open music={MenuSettings.MusicVolume:F2} sfx={MenuSettings.SfxVolume:F2} " +
                 $"3d={MenuSettings.Acceleration3D} fullscreen={MenuSettings.FullScreen} " +
                 $"widescreen16x9={MenuSettings.Widescreen16x9} " +
                 $"labels={_labelFont?.Name ?? "none"} okFont={(_okFontCn ?? _okFontEn)?.Name ?? "none"} " +
                 "fromGameSelector=true (native text metrics)");
    }

    private string L(string key, string fallback) => Localization?.Get(key, fallback) ?? fallback;

    private static float SettingValue(int slider) =>
        Mathf.Clamp(slider == 0 ? MenuSettings.MusicVolume : MenuSettings.SfxVolume, 0f, 1f);

    private static void ApplySlider(int slider, float value)
    {
        value = Mathf.Clamp(value, 0f, 1f);
        if (slider == 0)
            MenuAudio.SetMusicVolume(value);
        else
            MenuAudio.SetSfxVolume(value);
    }

    private static void SaveSettings()
    {
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"MENU options save failed: {exception.Message}"); }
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

    private static void DrawBaselineCentered(CanvasItem canvas, MenuFont? font, string text,
        float centerX, float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawBaseline(canvas, font, text, centerX - font.Measure(text, scale) * 0.5f, baselineY, scale, color);
    }

    // ---------------------------------------------------------------------
    // CN 1.0 bitmap-font drawing (source-r10 matrix match against cn_12):
    // - Options labels/stone buttons use font6 (cn19), the big button uses font3 (cn36);
    // - the original gdi42 renderer advances by the glyph cell width (cell_w), while the
    //   project's BMFont exporter stores xadvance = cell_w + 1 (so subtract one per glyph);
    // - CN glyphs are not fully outlined: labels use a black copy of the glyph alpha
    //   shifted (+1,+1); green Inset-style buttons use it shifted (-2,-1). The black copy
    //   is painted first, then the coloured glyph is blended over it. Reconstructed cn_12
    //   pixels match at MAE 0.12-0.17/255 with the real button backgrounds.
    // All coordinates below are the top-left of the native glyph cell, measured from cn_12.
    // ---------------------------------------------------------------------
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
                // MenuFont.Draw places the ink-box top-left. Passing the native cell top
                // reproduces the gdi42 cell origin (the old baseline helpers placed cn19
                // 2px too low because the exported base=18 is not the native ascent 20).
                font.Draw(canvas, one, new Vector2(pen + bounds.Left, cellTop), 1f, color);
            }
            // Original advance is cell_w; MenuFont.Measure returns the exported xadvance
            // (cell_w + 1) for every glyph, including the 5px space.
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
        // r87-dialogs: move the whole NewOptionsDialog panel and every child widget by
        // the shared drag offset; hit tests below use the same logical coordinates.
        DrawSetTransform(_dialogDrag.Offset);
        if (_panel != null)
        {
            // The native composite panels are already 423x498; draw them 1:1 at the
            // dialog origin. (options_panel.png is the old EN composite of the same
            // bytes as options_panel_en.png; CN comes from Localization.OptionsPanel().)
            DrawTextureRect(_panel, new Rect2(PanelPosition, PanelSize), false);
        }
        else
        {
            DrawRect(new Rect2(PanelPosition, PanelSize), new Color(0.16f, 0.17f, 0.24f, 1f));
            DrawRect(new Rect2(PanelPosition, PanelSize), new Color(0.38f, 0.39f, 0.52f, 1f), false, 3f);
        }

        // NewOptionsDialog::Draw labels: right-aligned, baseline local 145/177/212/249
        // (+5/+10/+15/+20 from mFromGameSelector); exe colour RGB(107,109,145): EN draws
        // 145, CN uses the effective gdi42 fill RGB(107,109,144) (see CnLabelColor).
        if (Localization?.IsChinese == true)
        {
            // CN exe literals 0x268378/0x268380/0x26838c/0x26839c are padded with trailing
            // spaces ('音乐 ', '音效    ', '3D 加速        ', '全屏       '); gdi42's
            // StringWidth is not a plain sum of cell widths, so use the pen/cell anchors
            // measured from the original CN options screen (same x, +5/+10/+15/+20 y).
            // cell top = original DrawString baseline y - native font6 ascent 20.
            DrawCnGlyphText(this, _labelFont, "音乐", 330f, PanelPosition.Y + 140f + 5f - 20f, CnLabelColor);
            DrawCnGlyphText(this, _labelFont, "音效", 303f, PanelPosition.Y + 167f + 10f - 20f, CnLabelColor);
            DrawCnGlyphText(this, _labelFont, "3D 加速", 328f, PanelPosition.Y + 197f + 15f - 20f, CnLabelColor);
            DrawCnGlyphText(this, _labelFont, "全屏", 364f, PanelPosition.Y + 229f + 20f - 20f, CnLabelColor);
        }
        else
        {
            DrawBaselineRight(this, _labelFont, L("OPTIONS_MUSIC", "Music"),
                PanelPosition.X + 186f, PanelPosition.Y + 140f + 5f, LabelColor);
            DrawBaselineRight(this, _labelFont, L("OPTIONS_SFX", "Sound FX"),
                PanelPosition.X + 186f, PanelPosition.Y + 167f + 10f, LabelColor);
            DrawBaselineRight(this, _labelFont, L("OPTIONS_3D", "3D Acceleration"),
                PanelPosition.X + 274f, PanelPosition.Y + 197f + 15f, LabelColor);
            DrawBaselineRight(this, _labelFont, L("OPTIONS_FULLSCREEN", "Full Screen"),
                PanelPosition.X + 274f, PanelPosition.Y + 229f + 20f, LabelColor);
        }

        DrawSlider(0, MusicSliderRect);
        DrawSlider(1, SfxSliderRect);
        DrawCheckbox(AccelCheckboxRect, MenuSettings.Acceleration3D);
        DrawCheckbox(FullCheckboxRect, MenuSettings.FullScreen);
        DrawMoreSettingsButton();
        DrawOkButton();
    }

    private void DrawSlider(int slider, Rect2 rect)
    {
        if (_slot != null)
            DrawTextureRectRegion(_slot, new Rect2(rect.Position.X, rect.Position.Y + 15f, SliderTrackWidth, 10f),
                new Rect2(0f, 0f, SliderTrackWidth, 10f));
        else
            DrawRect(new Rect2(rect.Position.X, rect.Position.Y + 15f, SliderTrackWidth, 10f), new Color(0.2f, 0.2f, 0.3f));
        var value = SettingValue(slider);
        var knobX = Mathf.FloorToInt(Mathf.Clamp(value, 0f, 1f) * SliderKnobTravel);
        if (_knob != null)
            DrawTextureRect(_knob, new Rect2(rect.Position.X + knobX, rect.Position.Y + 5f, _knob.GetWidth(), _knob.GetHeight()), false);
        else
            DrawRect(new Rect2(rect.Position.X + knobX, rect.Position.Y + 5f, SliderKnobWidth, 29f), new Color(0.55f, 0.56f, 0.7f));
    }

    private void DrawCheckbox(Rect2 rect, bool on)
    {
        var image = on ? _checkboxOn : _checkboxOff;
        if (image != null)
            DrawTextureRect(image, new Rect2(rect.Position, image.GetSize()), false);
        else
            DrawRect(new Rect2(rect.Position, new Vector2(42f, 39f)), on ? new Color(0.25f, 0.8f, 0.25f) : new Color(0.2f, 0.25f, 0.3f));
    }

    private void DrawMoreSettingsButton()
    {
        var hover = MoreSettingsButtonRect.HasPoint(PointerLocal - _dialogDrag.Offset);
        var down = _moreSettingsDown && hover;
        var chinese = Localization?.IsChinese == true;
        var label = L("MORE_SETTINGS", chinese ? "更多设置" : "More Settings");
        // r106: exact same original stone 3-slice helper + green caption convention as the
        // battle pause menu's '重新开始' / '主菜单' buttons (size 209x46, cn19 / Dwarven18GreenInset).
        // MenuAssets.Texture keys are relative to startup_slice ("images/..."); LevelAssets
        // already prefixes images/ for the same files, so do the same lookup here explicitly.
        StoneButtonArt.Draw(this, MoreSettingsButtonRect, label, down, hover, chinese,
            name => Assets.Texture("images/" + name) ?? Assets.Texture(name), Assets.Font, CnGreen, CnGreenHover);
    }

    private void ActivateMoreSettings()
    {
        if (_closed)
            return;
        _closed = true;
        _moreSettingsDown = false;
        _okDown = false;
        _activeSlider = -1;
        _dragging = false;
        _dialogDrag.Reset();
        MenuAudio.PlayClick();
        var requested = MoreSettingsRequested;
        Closed?.Invoke();
        requested?.Invoke();
        QueueFree();
    }

    private void DrawOkButton()
    {
        var hover = OkButtonRect.HasPoint(PointerLocal - _dialogDrag.Offset);
        var down = _okDown && hover;
        var texture = down && _okDownTexture != null ? _okDownTexture : _okNormal;
        if (texture != null)
            DrawTextureRect(texture, OkButtonRect, false);
        else
            DrawRect(OkButtonRect, new Color(0.3f, 0.31f, 0.4f));

        var label = L("OPTIONS_OK", "OK");
        // NewLawnButton: normal/hover caption offset (-2,-5); pressed button image ...2
        // with text at (-2,-4) (mTranslateY=0 + down +1). Font -> BrightGreenInset on
        // hover/down; normal -> DwarvenTodcraft36GreenInset, white #FFFFFF.
        var offsetX = -2f;
        var offsetY = down ? -4f : -5f;
        if (Localization?.IsChinese == true)
        {
            var cnFont = _okFontCn;
            if (cnFont == null)
                return;
            // Normal CN buttons are pure RGB(0,214,0) (green pixels of cn_12); font3/cn36
            // uses the same black (-2,-1) Inset glyph-alpha shadow as the stone buttons.
            var fill = hover || down ? OptionsOverlay.CnGreenHover : OptionsOverlay.CnGreen;
            // cn_12 '返回游戏' block centre is x=397 (button centre 398 - 1); native
            // cell_w advances put the '确定' normal/hover pen at 361, cell top 461 =
            // rect.y 432 + normal offsetY(-5) + 34 (source-r10 §3.3). Pressed uses the
            // original NewLawnButton down offsets (0,1) instead of normal (-2,-5):
            // pen (363,467). EN path below keeps its pre-existing offsets untouched.
            var penX = OkButtonRect.Position.X + OkButtonRect.Size.X * 0.5f - 1f -
                       CnNativeWidth(cnFont, label) * 0.5f + (down ? 2f : 0f);
            var cellTop = OkButtonRect.Position.Y + (down ? 1f : -5f) + 34f;
            DrawCnGlyphText(this, cnFont, label, penX, cellTop, fill, -2f, -1f);
            return;
        }
        var font = hover || down ? _okFontHoverEn : _okFontEn;
        if (font == null)
            return;
        var baseline = OkButtonRect.Position.Y + offsetY +
                       (OkButtonRect.Size.Y - font.Base / 6f - 1f + font.Base) / 2f;
        DrawBaselineCentered(this, font, label,
            OkButtonRect.Position.X + offsetX + OkButtonRect.Size.X * 0.5f, baseline, 1f, Colors.White);
    }

    /// <summary>r107: pointer picking covers the whole real visible span (content-local
    /// (-133,0,1066,600) at 16:9), so a dialog dragged toward the wide side bands still
    /// receives hover/press/release there and its shifted buttons remain clickable.
    /// At 4:3 the span is exactly the original (0,0,800,600) control rectangle.</summary>
    public override bool _HasPoint(Vector2 point) => WidescreenLayout.VisibleSpanInContent(this).HasPoint(point);

    private Vector2 PointerLocal => _pointerFromEvent ? _pointerLocal : GetLocalMousePosition();
    private Vector2 _pointerLocal;
    private bool _pointerFromEvent;

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            _pointerLocal = motion.Position;
            _pointerFromEvent = true;
            if (_dialogDrag.IsDragging)
            {
                // r107: clamp to the real visible span (16:9 1066x600 / 4:3 original 800x600).
                if (_dialogDrag.Move(motion.Position, new Rect2(PanelPosition, PanelSize),
                        DialogDrag.VisibleSpan(this)))
                    QueueRedraw();
                AcceptEvent();
                return;
            }
            if (_activeSlider >= 0 && _dragging)
            {
                var rect = _activeSlider == 0 ? MusicSliderRect : SfxSliderRect;
                var xLocal = motion.Position.X - _dialogDrag.Offset.X - rect.Position.X;
                ApplySlider(_activeSlider, (xLocal - _dragRelX) / SliderKnobTravel);
            }
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        _pointerLocal = mouse.Position;
        _pointerFromEvent = true;
        if (_dialogDrag.IsDragging)
        {
            // r87-dialogs: pointer-up ends the dialog drag and never clicks a widget it lands on.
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
            var slider = MusicSliderRect.HasPoint(position) ? 0 : SfxSliderRect.HasPoint(position) ? 1 : -1;
            if (slider >= 0)
            {
                var rect = slider == 0 ? MusicSliderRect : SfxSliderRect;
                var xLocal = position.X - rect.Position.X;
                var knobX = Mathf.FloorToInt(SettingValue(slider) * SliderKnobTravel);
                _activeSlider = slider;
                if (xLocal >= knobX && xLocal < knobX + SliderKnobWidth)
                {
                    // Slider::MouseDown on the thumb: start dragging, value changes on drag.
                    _dragging = true;
                    _dragRelX = xLocal - knobX;
                }
                else
                {
                    // Slider::MouseDown on the bar: SetValue(x / mWidth), mWidth = 135.
                    _dragging = false;
                    ApplySlider(slider, xLocal / SliderTrackWidth);
                }
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (AccelCheckboxRect.HasPoint(position))
            {
                MenuSettings.Acceleration3D = !MenuSettings.Acceleration3D;
                SaveSettings();
                MenuAudio.PlayClick();
                GD.Print($"MENU 3D acceleration toggled: {MenuSettings.Acceleration3D} (placeholder, renderer stays gl_compatibility)");
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (FullCheckboxRect.HasPoint(position))
            {
                MenuSettings.FullScreen = !MenuSettings.FullScreen;
                SaveSettings();
                MenuAudio.PlayClick();
                ApplyFullScreen(MenuSettings.FullScreen);
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (MoreSettingsButtonRect.HasPoint(position))
            {
                _moreSettingsDown = true;
                _okDown = false;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (OkButtonRect.HasPoint(position))
            {
                _okDown = true;
                QueueRedraw();
                AcceptEvent();
                return;
            }
            // r87-dialogs: empty/title/background of the dialog (everything that is not a
            // slider, checkbox or the OK button) starts the source Dialog drag.
            if (!mouse.DoubleClick && _dialogDrag.Begin(mouse.Position, new Rect2(PanelPosition, PanelSize)))
            {
                _activeSlider = -1;
                _dragging = false;
                _okDown = false;
                _moreSettingsDown = false;
                QueueRedraw();
                AcceptEvent();
            }
            return;
        }

        // Mouse-up.
        if (_activeSlider >= 0)
        {
            var slider = _activeSlider;
            _activeSlider = -1;
            _dragging = false;
            // Slider::MouseUp -> SliderVal(final); Sound FX slider also plays buttonclick.
            ApplySlider(slider, SettingValue(slider));
            SaveSettings();
            if (slider == 1)
                MenuAudio.PlayClick();
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (_moreSettingsDown)
        {
            _moreSettingsDown = false;
            var insideMore = MoreSettingsButtonRect.HasPoint(mouse.Position - _dialogDrag.Offset);
            QueueRedraw();
            if (insideMore)
            {
                ActivateMoreSettings();
                return;
            }
            AcceptEvent();
            return;
        }
        if (_okDown)
        {
            _okDown = false;
            var inside = OkButtonRect.HasPoint(mouse.Position - _dialogDrag.Offset);
            QueueRedraw();
            if (inside)
                CloseDialog();
            AcceptEvent();
        }
    }

    private void ApplyFullScreen(bool enabled)
    {
        if (MenuCapture.Requested)
        {
            GD.Print($"MENU fullscreen toggled to {enabled} (suppressed for screenshot capture)");
            return;
        }
        // r108: centralized toggle restores/normalises the 16:9 windowed client and stretch state.
        WidescreenLayout.SetFullscreen(enabled, "menu-options");
        GD.Print($"MENU fullscreen={enabled} mode={DisplayServer.WindowGetMode()} {WidescreenLayout.DescribeState()}");
    }

    private void CloseDialog()
    {
        if (_closed)
            return;
        _closed = true;
        _dialogDrag.Reset();
        MenuAudio.PlayClick();
        MenuSettings.Save();
        if (Standalone)
        {
            GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
            return;
        }
        Closed?.Invoke();
        QueueFree();
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (key.Keycode == Key.Escape)
        {
            CloseDialog();
            GetViewport().SetInputAsHandled();
        }
    }
}
