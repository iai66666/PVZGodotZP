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
    private int _activeSlider = -1;
    private bool _dragging;
    private float _dragRelX;

    // NewOptionsDialog: panel at (188,51); widget rects local (199,116)/(199,143)/(283,175)/
    // (284,206)/(30,381) plus mFromGameSelector offsets +5,+10,+15,+20 (source r9-assets §2).
    private static readonly Vector2 PanelPosition = new(188f, 51f);
    private static readonly Vector2 PanelSize = new(423f, 498f);
    private static readonly Rect2 MusicSliderRect = new(387f, 51f + 116f + 5f, 135f, 40f);
    private static readonly Rect2 SfxSliderRect = new(387f, 51f + 143f + 10f, 135f, 40f);
    private static readonly Rect2 AccelCheckboxRect = new(188f + 283f, 51f + 175f + 15f, 46f, 45f);
    private static readonly Rect2 FullCheckboxRect = new(188f + 284f, 51f + 206f + 20f, 46f, 45f);
    private static readonly Rect2 OkButtonRect = new(188f + 30f, 51f + 381f, 360f, 100f);
    private const float SliderTrackWidth = 135f;
    private const float SliderKnobWidth = 22f;
    private const float SliderKnobTravel = SliderTrackWidth - SliderKnobWidth;
    private static readonly Color LabelColor = new(107f / 255f, 109f / 255f, 145f / 255f, 1f);

    public override void _Ready()
    {
        MenuSettings.EnsureLoaded();
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Nearest;
        ZIndex = 3000;

        var chinese = Localization?.IsChinese == true;
        // EN labels: FONT_DWARVENTODCRAFT18 (NOT the 24px dialog header). CN mapping: cn15.
        _labelFont = chinese
            ? Localization?.OptionsFont ?? Localization?.Font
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

    public override void _Draw()
    {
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
        // (+5/+10/+15/+20 from mFromGameSelector), colour RGB(107,109,145), no outline.
        DrawBaselineRight(this, _labelFont, L("OPTIONS_MUSIC", "Music"),
            PanelPosition.X + 186f, PanelPosition.Y + 140f + 5f, LabelColor);
        DrawBaselineRight(this, _labelFont, L("OPTIONS_SFX", "Sound FX"),
            PanelPosition.X + 186f, PanelPosition.Y + 167f + 10f, LabelColor);
        DrawBaselineRight(this, _labelFont, L("OPTIONS_3D", "3D Acceleration"),
            PanelPosition.X + 274f, PanelPosition.Y + 197f + 15f, LabelColor);
        DrawBaselineRight(this, _labelFont, L("OPTIONS_FULLSCREEN", "Full Screen"),
            PanelPosition.X + 274f, PanelPosition.Y + 229f + 20f, LabelColor);

        DrawSlider(0, MusicSliderRect);
        DrawSlider(1, SfxSliderRect);
        DrawCheckbox(AccelCheckboxRect, MenuSettings.Acceleration3D);
        DrawCheckbox(FullCheckboxRect, MenuSettings.FullScreen);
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

    private void DrawOkButton()
    {
        var hover = OkButtonRect.HasPoint(GetLocalMousePosition());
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
            var fill = hover || down ? new Color(0.36f, 1f, 0.24f) : new Color(0.2f, 0.9f, 0.2f);
            var cnBaseline = OkButtonRect.Position.Y + offsetY +
                             (OkButtonRect.Size.Y - cnFont.Base / 6f - 1f + cnFont.Base) / 2f;
            DrawBaselineCenteredWithOutline(this, cnFont, label,
                OkButtonRect.Position.X + OkButtonRect.Size.X * 0.5f + offsetX, cnBaseline, 1f,
                fill, Colors.Black, 2);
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

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            if (_activeSlider >= 0 && _dragging)
            {
                var rect = _activeSlider == 0 ? MusicSliderRect : SfxSliderRect;
                var xLocal = motion.Position.X - rect.Position.X;
                ApplySlider(_activeSlider, (xLocal - _dragRelX) / SliderKnobTravel);
            }
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        if (mouse.Pressed)
        {
            var position = mouse.Position;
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
            if (OkButtonRect.HasPoint(position))
            {
                _okDown = true;
                QueueRedraw();
                AcceptEvent();
                return;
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
        if (_okDown)
        {
            _okDown = false;
            var inside = OkButtonRect.HasPoint(mouse.Position);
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
        DisplayServer.WindowSetMode(enabled ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        GD.Print($"MENU fullscreen={enabled} mode={DisplayServer.WindowGetMode()}");
    }

    private void CloseDialog()
    {
        if (_closed)
            return;
        _closed = true;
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
