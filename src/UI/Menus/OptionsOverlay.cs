using System;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// en_04 Options page: the original MENU gravestone (423x498 at 188,51) with
/// Music/Sound FX sliders, 3D Acceleration / Full Screen checkboxes and OK.
/// Reused by the main menu overlay and by the standalone OptionsMenu scene, so
/// a future pause-menu hook can open the same node over BattleScene.
/// </summary>
public partial class OptionsOverlay : Control
{
    public MenuAssets Assets = null!;
    public StartupLocalization? Localization;
    public bool Standalone;
    public Action? Closed;

    private MenuFont? _font24;
    private bool _closed;

    private static readonly Vector2 PanelPosition = new(188f, 51f);
    private static readonly Vector2 PanelSize = new(423f, 498f);
    private static readonly Color LabelColor = new(0.44f, 0.44f, 0.59f);
    private static readonly Color LabelOutline = new(0.055f, 0.06f, 0.09f);
    private static readonly Color OkGreen = new(0.03f, 0.73f, 0.04f);

    public override void _Ready()
    {
        MenuSettings.EnsureLoaded();
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3000;

        _font24 = Localization?.OptionsFont ?? Localization?.Font ?? Assets.Font("DwarvenTodcraft24");

        BuildPanel();
        BuildLabels();
        BuildSliders();
        BuildCheckboxes();
        BuildOk();

        GD.Print($"MENU options open music={MenuSettings.MusicVolume:F2} sfx={MenuSettings.SfxVolume:F2} " +
                 $"3d={MenuSettings.Acceleration3D} fullscreen={MenuSettings.FullScreen}");
    }

    private void BuildPanel()
    {
        var texture = Localization?.OptionsPanel() ?? Assets.Texture("options_panel.png");
        if (texture != null)
        {
            var panel = new TextureRect
            {
                Name = "OptionsPanel",
                Texture = texture,
                Position = PanelPosition,
                Size = PanelSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = TextureFilterEnum.Linear,
            };
            AddChild(panel);
            return;
        }
        var fallback = new ColorRect
        {
            Name = "OptionsPanelFallback",
            Color = new Color(0.16f, 0.17f, 0.24f, 1f),
            Position = PanelPosition,
            Size = PanelSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(fallback);
        var border = new ColorRect
        {
            Name = "OptionsPanelBorder",
            Color = new Color(0.38f, 0.39f, 0.52f, 1f),
            Position = PanelPosition,
            Size = new Vector2(PanelSize.X, 3f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(border);
    }

    private void BuildLabels()
    {
        if (_font24 == null)
            return;
        // DwarvenTodcraft24 at 0.7/0.72 reproduces the reference ink widths
        // (Music 58px, Sound FX 98px, 3D Acceleration 165px, Full Screen 117px).
        AddLabel(L("OPTIONS_MUSIC", "Music"), new Vector2(272f, 178f), new Vector2(100f, 24f), HorizontalAlignment.Right, 0.7f);
        AddLabel(L("OPTIONS_SFX", "Sound FX"), new Vector2(272f, 210f), new Vector2(100f, 24f), HorizontalAlignment.Right, 0.7f);
        AddLabel(L("OPTIONS_3D", "3D Acceleration"), new Vector2(286f, 250f), new Vector2(172f, 22f), HorizontalAlignment.Right, 0.72f);
        AddLabel(L("OPTIONS_FULLSCREEN", "Full Screen"), new Vector2(334f, 287f), new Vector2(124f, 22f), HorizontalAlignment.Right, 0.72f);
    }

    private string L(string key, string fallback) => Localization?.Get(key, fallback) ?? fallback;

    private void AddLabel(string text, Vector2 position, Vector2 size, HorizontalAlignment alignment, float scale)
    {
        var label = new MenuText
        {
            Name = "Label_" + text.Replace(' ', '_'),
            Font = _font24,
            Text = text,
            TextScale = Localization?.IsChinese == true ? 1.0f : scale,
            Fill = LabelColor,
            Outline = LabelOutline,
            OutlinePixels = 1,
            Alignment = alignment,
            Position = position,
            Size = size,
        };
        AddChild(label);
    }

    private void BuildSliders()
    {
        var slot = Assets.Texture("options_slider_slot.png");
        var knob = Assets.Texture("options_slider_knob.png");

        var music = new MenuSlider
        {
            Name = "MusicSlider",
            Slot = slot,
            Knob = knob,
            Position = new Vector2(387f, 177f),
            Size = new Vector2(135f, 29f),
            SlotOffset = new Vector2(0f, 11f),
            KnobOffset = Vector2.Zero,
            SlotWidth = 135f,
        };
        music.SetValue(MenuSettings.MusicVolume);
        music.Changed += value => MenuAudio.SetMusicVolume(value);
        music.DragEnded += MenuSettings.Save;
        AddChild(music);

        var sfx = new MenuSlider
        {
            Name = "SfxSlider",
            Slot = slot,
            Knob = knob,
            Position = new Vector2(386f, 209f),
            Size = new Vector2(135f, 29f),
            SlotOffset = new Vector2(0f, 11f),
            KnobOffset = Vector2.Zero,
            SlotWidth = 135f,
        };
        sfx.SetValue(MenuSettings.SfxVolume);
        sfx.Changed += value => MenuAudio.SetSfxVolume(value);
        sfx.DragEnded += MenuSettings.Save;
        AddChild(sfx);
    }

    private void BuildCheckboxes()
    {
        var off = Assets.Texture("options_checkbox_off.png");
        var on = Assets.Texture("options_checkbox_on.png");

        var acceleration = new MenuCheckbox
        {
            Name = "Acceleration3DCheckbox",
            Off = off,
            On = on,
            Position = new Vector2(471f, 241f),
            Size = new Vector2(42f, 39f),
        };
        acceleration.SetChecked(MenuSettings.Acceleration3D);
        acceleration.Changed += value =>
        {
            MenuSettings.Acceleration3D = value;
            MenuSettings.Save();
            MenuAudio.PlayClick();
            GD.Print($"MENU 3D acceleration toggled: {value} (placeholder, renderer stays gl_compatibility)");
        };
        AddChild(acceleration);

        var fullscreen = new MenuCheckbox
        {
            Name = "FullScreenCheckbox",
            Off = off,
            On = on,
            Position = new Vector2(472f, 277f),
            Size = new Vector2(42f, 39f),
        };
        fullscreen.SetChecked(MenuSettings.FullScreen);
        fullscreen.Changed += value =>
        {
            MenuSettings.FullScreen = value;
            MenuSettings.Save();
            MenuAudio.PlayClick();
            ApplyFullScreen(value);
        };
        AddChild(fullscreen);
    }

    private void BuildOk()
    {
        var normal = Assets.Texture("options_button.png");
        var down = Assets.Texture("options_button_down.png");
        var ok = new MenuButton
        {
            Name = "OkButton",
            Normal = normal,
            Down = down,
            Position = new Vector2(218f, 432f),
            Size = new Vector2(360f, 100f),
            OverlayText = L("OPTIONS_OK", "OK"),
            OverlayFont = _font24,
            OverlayColor = OkGreen,
            OverlayOutline = Colors.Black,
            OverlayOutlinePixels = 2,
            OverlayScale = Localization?.IsChinese == true ? 1.2f : 1.4f,
            OverlayCenter = new Vector2(177f, 48f),
        };
        ok.Pressed += CloseDialog;
        AddChild(ok);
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