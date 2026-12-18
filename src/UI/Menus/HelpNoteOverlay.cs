using System;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Original AWARD_HELP_ZOMBIENOTE (PvZ-Portable AwardScreen.cpp):
///   ctor 95-100,197-202,243-248: Background1 + ZombieNote + ZombieNoteHelp resources,
///     label [MAIN_MENU_BUTTON], paper-note y += 20 on the 156x42 SeedChooser_Button,
///     stop all music and play the paper foley.
///   Draw 306-311,418-420: Background1 drawn at (-700,-300,2800,1200), ZombieNote at
///     (80,80), ZombieNoteHelp at (131,132), then a black fade with alpha 255->0 over
///     180 100 Hz updates.
///   KeyDown 450-486: Space / Return / Escape (Escape falls through to StartButtonPressed
///     because the extra Menu button is disabled) return to the selector, like the
///     primary Main Menu button.
/// The 1.0.0.1051 help ink sheets (EN and CN) are opaque white-on-black mattes rather
/// than alpha ink like ZombieNote1..4; <see cref="ToBlackInkTexture"/> turns that matte
/// luminance into black ink coverage so the paper/background underneath stays intact.
/// </summary>
public partial class HelpNoteOverlay : Control
{
    public MenuAssets Assets = null!;
    public StartupLocalization? Localization;
    public Action? Closed;
    public Action<string>? PlayCue;

    private const int FadeTicks = 180;
    private const float FadeRatePerSecond = 100f;
    private static readonly Rect2 BackgroundRect = new(-700f, -300f, 2800f, 1200f);
    private static readonly Vector2 PaperPosition = new(80f, 80f);
    private static readonly Vector2 InkPosition = new(131f, 132f);
    private static readonly Rect2 ButtonRect = new(324f, 520f, 156f, 42f);
    private static readonly Color LabelGold = new(213f / 255f, 159f / 255f, 43f / 255f, 1f);
    private static readonly Color InkColor = new(0.06f, 0.055f, 0.04f, 1f);

    private Texture2D? _background;
    private Texture2D? _paper;
    private Texture2D? _ink;
    private Texture2D? _button;
    private Texture2D? _buttonGlow;
    private MenuFont? _labelFont;
    private string _buttonLabel = "Main Menu";
    private float _fadeCounter = FadeTicks;
    private bool _buttonDown;
    private bool _buttonHovered;
    private bool _closed;
    private readonly DialogDrag _dialogDrag = new();

    /// <summary>r87-dialogs: current translation of the paper/ink/button from the default rect.</summary>
    public Vector2 DialogDragOffset => _dialogDrag.Offset;
    public bool DialogDragging => _dialogDrag.IsDragging;

    /// <summary>Black fade alpha for the first 180 ticks (1 = fully black on the opening frame).</summary>
    public float FadeAlpha => Mathf.Clamp(_fadeCounter / FadeTicks, 0f, 1f);
    public int FadeTicksRemaining => Mathf.CeilToInt(Mathf.Max(0f, _fadeCounter));
    public Rect2 MainButtonRect => ButtonRect;
    public Texture2D? InkTexture => _ink;
    public bool InkConvertedFromMatte { get; private set; }
    public string MainButtonLabel => _buttonLabel;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3000;

        _background = Localization?.Texture("images/background1.jpg") ?? Assets.Texture("images/background1.jpg");
        _paper = Localization?.Texture("images/ZombieNote.png") ?? Assets.Texture("images/ZombieNote.png");
        var rawInk = Localization?.Texture("images/ZombieNoteHelp.png") ?? Assets.Texture("images/ZombieNoteHelp.png");
        _ink = ToBlackInkTexture(rawInk, out var converted);
        InkConvertedFromMatte = converted;
        _button = Assets.Texture("SeedChooser_Button.png");
        _buttonGlow = Assets.Texture("SeedChooser_Button_Glow.png");
        var chinese = Localization?.IsChinese == true;
        _labelFont = chinese
            ? Assets.Font("cn15") ?? Localization?.OptionsFont ?? Localization?.Font
            : Assets.Font("DwarvenTodcraft15") ?? Localization?.SmallFont;
        _buttonLabel = Localization?.Get("MAIN_MENU_BUTTON", "Main Menu") ?? "Main Menu";
        if (_ink == null)
            GD.PushWarning("MENU help: ZombieNoteHelp ink texture missing; drawing generic fallback help text");
        GD.Print($"MENU help open layout=background1@(-700,-300,2800,1200) paper=ZombieNote@(80,80) " +
                 $"ink=ZombieNoteHelp@(131,132) inkMode={(converted ? "matte->alpha" : "alpha")} " +
                 $"button=SeedChooser_Button@(324,520,156,42) label={_buttonLabel} " +
                 $"font={_labelFont?.Name ?? "none"} fadeTicks={FadeTicks}");
    }

    public override void _Process(double delta)
    {
        if (_fadeCounter > 0f)
            _fadeCounter = Mathf.Max(0f, _fadeCounter - (float)delta * FadeRatePerSecond);
        // Hover glow follows the pointer; the fade also needs a repaint every tick.
        QueueRedraw();
    }

    public override void _Draw()
    {
        // r107: the opening black fade is a full-screen overlay of the REAL visible span
        // (content-local (-133,0,1066,600) at 16:9 = the whole 1280x720/1920x1080 window).
        // Before this it was only the centred 800x600 rect, leaving the wide side bands bright
        // for the whole 180-tick fade. At 4:3 the span is exactly the original (0,0,800,600).
        var screen = WidescreenLayout.VisibleSpanInContent(this);
        if (_background != null)
            DrawTextureRect(_background, BackgroundRect, false, Colors.White);
        else
            DrawRect(screen, new Color(0.07f, 0.10f, 0.05f, 1f));

        // r87-dialogs: the paper popup (paper, ink and Main Menu button) follows the drag;
        // the full-screen background and the opening fade stay fixed to the viewport.
        DrawSetTransform(_dialogDrag.Offset);
        if (_paper != null)
            DrawTextureRect(_paper, new Rect2(PaperPosition, _paper.GetSize()), false, Colors.White);
        else
            DrawRect(new Rect2(PaperPosition, new Vector2(654f, 427f)), new Color(0.98f, 0.92f, 0.68f, 1f));

        if (_ink != null)
            DrawTextureRect(_ink, new Rect2(InkPosition, _ink.GetSize()), false, Colors.White);
        else
            DrawFallbackInkBody();

        DrawMainButton();
        DrawSetTransform(Vector2.Zero);

        var fade = FadeAlpha;
        if (fade > 0.001f)
            DrawRect(screen, new Color(0f, 0f, 0f, fade));
    }

    private void DrawMainButton()
    {
        if (_button != null)
            DrawTextureRect(_button, ButtonRect, false, Colors.White);
        else
            DrawRect(ButtonRect, new Color(0.37f, 0.30f, 0.15f, 1f));
        // Real-window hover is read from the pointer; _buttonHovered mirrors the same
        // state from GUI mouse motion so viewport-injected window probes see the glow too.
        var hovered = _buttonHovered || ButtonRect.HasPoint(GetLocalMousePosition() - _dialogDrag.Offset);
        if (hovered && _buttonGlow != null)
            DrawTextureRect(_buttonGlow, ButtonRect, false, Colors.White);
        if (_labelFont == null || string.IsNullOrEmpty(_buttonLabel))
            return;
        // GameButton primary: centered, mTextOffsetY = -1 => baseline y+27; gold 213,159,43.
        var measured = _labelFont.Measure(_buttonLabel, 1f);
        var bounds = _labelFont.InkBounds(_buttonLabel, 1f);
        var x = ButtonRect.Position.X + ButtonRect.Size.X * 0.5f - measured * 0.5f;
        var baseline = ButtonRect.Position.Y + 27f;
        _labelFont.Draw(this, _buttonLabel, new Vector2(x + bounds.Left, baseline + bounds.Top), 1f, LabelGold);
    }

    /// <summary>Only used if a bundle lacks the ZombieNoteHelp ink sheet: the original EN/CN help wording on the paper.</summary>
    private void DrawFallbackInkBody()
    {
        var chinese = Localization?.IsChinese == true;
        var font = chinese
            ? Assets.Font("cn19") ?? Localization?.Font
            : Assets.Font("BrianneTod16") ?? Localization?.SmallFont;
        if (font == null)
            return;
        var lines = chinese
            ? new[]
            {
                "《植物与僵尸》游戏帮助",
                "当僵尸出现的时候，只需要",
                "坐在那然后什么也不用做。当",
                "僵尸走进你家时你就赢了。",
                "——这部分帮助是僵尸送给你的",
            }
            : new[]
            {
                "Help for Plants and Zombies Game",
                "When the Zombies show up, just sit",
                "there and don't do anything. You",
                "win the game when the Zombies get",
                "to your houze.",
                "- this help section brought to you by the Zombies",
            };
        var y = chinese ? 178f : 180f;
        var step = chinese ? 34f : 31f;
        foreach (var line in lines)
        {
            font.DrawCentered(this, line, new Vector2(400f, y), 1f, InkColor);
            y += step;
        }
    }

    /// <summary>r107: pointer picking covers the whole real visible span (content-local
    /// (-133,0,1066,600) at 16:9), so a dialog dragged toward the wide side bands still
    /// receives hover/press/release there and its shifted buttons remain clickable.
    /// At 4:3 the span is exactly the original (0,0,800,600) control rectangle.</summary>
    public override bool _HasPoint(Vector2 point) => WidescreenLayout.VisibleSpanInContent(this).HasPoint(point);

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            if (_dialogDrag.IsDragging)
            {
                // r107: clamp to the real visible span (content-local (-133,0,1066,600) at 16:9,
                // the original (0,0,800,600) at 4:3) through the shared DialogDrag helper.
                if (_dialogDrag.Move(motion.Position, new Rect2(0f, 0f, 800f, 600f),
                        DialogDrag.VisibleSpan(this)))
                    QueueRedraw();
                AcceptEvent();
                return;
            }
            var hover = ButtonRect.HasPoint(motion.Position - _dialogDrag.Offset);
            if (hover != _buttonHovered)
            {
                _buttonHovered = hover;
                QueueRedraw();
            }
            return;
        }
        if (@event is not InputEventMouseButton mouse || mouse.ButtonIndex != MouseButton.Left)
            return;
        if (_dialogDrag.IsDragging)
        {
            if (!mouse.Pressed)
            {
                _dialogDrag.End();
                _buttonHovered = ButtonRect.HasPoint(mouse.Position - _dialogDrag.Offset);
                QueueRedraw();
            }
            AcceptEvent();
            return;
        }
        if (mouse.Pressed)
        {
            var position = mouse.Position - _dialogDrag.Offset;
            if (!ButtonRect.HasPoint(position))
            {
                // r87-dialogs: non-control area starts the generic dialog drag; the button's
                // own press/hover/click path below is unchanged when the click hits it.
                if (!mouse.DoubleClick && _dialogDrag.Begin(mouse.Position, new Rect2(0f, 0f, 800f, 600f)))
                {
                    _buttonDown = false;
                    _buttonHovered = false;
                    QueueRedraw();
                    AcceptEvent();
                }
                return;
            }
            _buttonDown = true;
            _buttonHovered = true;
            PlayCue?.Invoke("tap");
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (!_buttonDown)
            return;
        _buttonDown = false;
        var inside = ButtonRect.HasPoint(mouse.Position - _dialogDrag.Offset);
        _buttonHovered = inside;
        QueueRedraw();
        if (inside)
            Close();
        AcceptEvent();
    }

    /// <summary>AwardScreen::KeyDown -> StartButtonPressed: closes without the mouse-down tap cue.</summary>
    public void CloseFromKeyboard() => Close();

    public void Close()
    {
        if (_closed)
            return;
        _closed = true;
        _dialogDrag.Reset();
        Closed?.Invoke();
        QueueFree();
    }

    /// <summary>
    /// Converts an opaque white-on-black ink matte to black ink with alpha = luminance.
    /// Textures that already carry alpha (e.g. prepared ZombieNote ink) are returned as is.
    /// Done channel-wise on RGBA8 bytes: coverage = max(R,G,B), RGB becomes black.
    /// </summary>
    private static Texture2D? ToBlackInkTexture(Texture2D? source, out bool converted)
    {
        converted = false;
        if (source == null)
            return null;
        var image = source.GetImage();
        if (image == null || image.IsEmpty())
            return source;
        image.Convert(Image.Format.Rgba8);
        var data = image.GetData();
        if (data.Length < 4)
            return source;
        var hasTransparency = false;
        for (var i = 3; i < data.Length; i += 4)
        {
            if (data[i] >= 255)
                continue;
            hasTransparency = true;
            break;
        }
        if (hasTransparency)
            return source;
        for (var i = 0; i + 3 < data.Length; i += 4)
        {
            var coverage = Math.Max(data[i], Math.Max(data[i + 1], data[i + 2]));
            data[i] = 0;
            data[i + 1] = 0;
            data[i + 2] = 0;
            data[i + 3] = coverage;
        }
        var inkImage = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data);
        converted = true;
        return ImageTexture.CreateFromImage(inkImage);
    }
}
