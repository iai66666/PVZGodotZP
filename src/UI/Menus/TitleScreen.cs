using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Title screen (en_01): the original titlescreen.jpg, the PvZ_Logo alpha
/// composite, and the CLICK TO START sign. Clicking or pressing Enter/Space
/// opens MainMenu. The logo/sign fall back to drawn placeholders if the local
/// bundle is absent.
/// </summary>
public partial class TitleScreen : Control
{
    private MenuAssets _assets = null!;
    private Texture2D? _background;
    private Texture2D? _logo;
    private Texture2D? _sign;
    private MenuFont? _font24;
    private bool _transitioning;

    public override void _Ready()
    {
        MenuCapture.Parse();
        MenuCapture.PrepareWindow();
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;

        _assets = new MenuAssets();
        _background = _assets.Texture("title_background.jpg");
        _logo = _assets.Texture("title_logo.png");
        _sign = _assets.Texture("title_sign.png");
        _font24 = _assets.Font("DwarvenTodcraft24");
        MenuAudio.Initialize(this, _assets);
        MenuSettings.ApplySavedFullScreen();

        GD.Print($"MENU title background={_background != null} logo={_logo != null} " +
                 $"sign={_sign != null} warnings={_assets.Warnings.Count}");
        foreach (var warning in _assets.Warnings)
            GD.Print("MENU asset warning: " + warning);
        QueueRedraw();
        MenuCapture.Schedule(this);
    }

    public override void _Draw()
    {
        if (_background != null)
            DrawTextureRect(_background, new Rect2(0f, 0f, 800f, 600f), false);
        else
            DrawFallbackBackground();

        if (_logo != null)
            DrawTextureRect(_logo, new Rect2(50f, 10f, 700f, 116f), false);
        else if (_font24 != null)
            _font24.DrawCenteredWithOutline(this, "PLANTS vs. ZOMBIES", new Vector2(400f, 68f),
                1.6f, new Color(0.45f, 0.85f, 0.15f), Colors.Black, 2);

        if (_sign != null)
            DrawTextureRect(_sign, new Rect2(245f, 455f, 320f, 145f), false);
        else
            DrawFallbackStartSign();
    }

    private void DrawFallbackBackground()
    {
        DrawRect(new Rect2(0f, 0f, 800f, 600f), new Color(0.11f, 0.13f, 0.1f));
        DrawRect(new Rect2(0f, 380f, 800f, 220f), new Color(0.13f, 0.31f, 0.1f));
        if (_font24 != null)
            _font24.DrawCenteredWithOutline(this, "titlescreen.jpg missing", new Vector2(400f, 320f),
                0.8f, new Color(0.95f, 0.92f, 0.8f), Colors.Black, 1);
    }

    private void DrawFallbackStartSign()
    {
        DrawRect(new Rect2(252f, 500f, 296f, 52f), new Color(0.34f, 0.19f, 0.08f));
        DrawRect(new Rect2(252f, 500f, 296f, 52f), new Color(0.1f, 0.06f, 0.03f), false, 3f);
        DrawRect(new Rect2(252f, 496f, 296f, 10f), new Color(0.23f, 0.51f, 0.09f));
        if (_font24 != null)
            _font24.DrawCenteredWithOutline(this, "CLICK TO START!", new Vector2(400f, 526f),
                0.7f, new Color(0.96f, 0.75f, 0.15f), Colors.Black, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left && mouse.Pressed)
        {
            StartGame();
            AcceptEvent();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (key.Keycode == Key.Escape)
        {
            GetTree().Quit();
            return;
        }
        if (key.Keycode == Key.Enter || key.Keycode == Key.Space || key.Keycode == Key.KpEnter)
            StartGame();
    }

    private void StartGame()
    {
        if (_transitioning)
            return;
        _transitioning = true;
        MenuAudio.PlayClick();
        GD.Print("MENU title -> MainMenu");
        GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
    }
}