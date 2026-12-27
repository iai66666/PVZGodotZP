using Godot;
using PVZGodotZP.UI;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Standalone options page for command-line capture and for a future in-game
/// pause hook. It draws the selector background behind the same OptionsOverlay
/// used by the main menu, matching final/en_04_options.png.
///
/// The LevelScene can later host this as an in-battle pause overlay; a pause integration can add this
/// scene (or just an OptionsOverlay child) without changing the menu code.
/// </summary>
public partial class OptionsMenuScreen : Control
{
    private MenuAssets _assets = null!;
    private MenuFont? _font12;
    private OptionsOverlay? _options;
    private MoreSettingsPage? _moreSettingsPage;

    public bool IsMoreSettingsOpen() =>
        _moreSettingsPage != null && GodotObject.IsInstanceValid(_moreSettingsPage);
    public MoreSettingsPage? ActiveMoreSettings => IsMoreSettingsOpen() ? _moreSettingsPage : null;

    public override void _Ready()
    {
        MenuCapture.Parse();
        MenuCapture.PrepareWindow();
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        WidescreenLayout.AttachContentRoot(this);
        WidescreenBackdrop.Begin(this);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;

        _assets = new MenuAssets();
        _font12 = _assets.Font("DwarvenTodcraft12");
        MenuAudio.Initialize(this, _assets);
        MenuSettings.ApplySavedFullScreen();

        BuildBackdrop();

        OpenOptions();

        GD.Print($"MENU options scene warnings={_assets.Warnings.Count}");
        foreach (var warning in _assets.Warnings)
            GD.Print("MENU asset warning: " + warning);
        MenuCapture.Schedule(this);
    }

    /// <summary>r106: Options now hosts the More Settings entry; OK still behaves as Standalone.</summary>
    private void OpenOptions()
    {
        if (IsMoreSettingsOpen())
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        var overlay = new OptionsOverlay
        {
            Name = "OptionsOverlay",
            Assets = _assets,
            Standalone = true,
        };
        overlay.Closed = () => _options = null;
        overlay.MoreSettingsRequested = OpenMoreSettingsPage;
        AddChild(overlay);
        _options = overlay;
    }

    private void OpenMoreSettingsPage()
    {
        if (IsMoreSettingsOpen())
            return;
        var page = new MoreSettingsPage
        {
            Name = "MoreSettingsPage",
            Assets = _assets,
        };
        page.Closed = () =>
        {
            _moreSettingsPage = null;
            OpenOptions();
        };
        _moreSettingsPage = page;
        AddChild(page);
    }

    private void BuildBackdrop()
    {
        var background = _assets.Texture("menu_background.png");
        // v1.0.1: no blurred extension. The original 800x600 background stays centered and
        // every side band is the solid-black WidescreenBackdrop.
        if (background != null)
        {
            AddChild(new TextureRect
            {
                Name = "Background",
                Texture = background,
                Position = Vector2.Zero,
                Size = new Vector2(800f, 600f),
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = TextureFilterEnum.Linear,
            });
        }
        else
        {
            AddChild(new ColorRect
            {
                Name = "BackgroundFallback",
                Color = new Color(0.13f, 0.18f, 0.19f),
                Position = Vector2.Zero,
                Size = new Vector2(800f, 600f),
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }

        AddTexture("WelcomeSign", "menu_sign_welcome.png", new Vector2(22f, 0f));
        AddTexture("ProfileSign", "menu_sign_profile.png", new Vector2(25f, 126f));
        if (_font12 != null)
        {
            AddChild(new MenuText
            {
                Name = "ProfileName",
                Font = _font12,
                Text = "!!!",
                TextScale = 1.2f,
                Fill = new Color(0.96f, 0.91f, 0.78f),
                Outline = new Color(0.12f, 0.08f, 0.04f),
                OutlinePixels = 1,
                Alignment = HorizontalAlignment.Center,
                Position = new Vector2(138f, 86f),
                Size = new Vector2(60f, 20f),
            });
        }
        AddTexture("AdventureBackdrop", "menu_btn_adventure.png", new Vector2(405f, 79f));
        AddTexture("MiniGamesBackdrop", "menu_btn_minigames.png", new Vector2(406f, 173f), 0.58f);
        AddTexture("PuzzleBackdrop", "menu_btn_puzzle.png", new Vector2(410f, 257f), 0.58f);
        AddTexture("SurvivalBackdrop", "menu_btn_survival.png", new Vector2(413f, 328f), 0.58f);
        AddTexture("OptionsLabel", "menu_label_options.png", new Vector2(564f, 490f));
        AddTexture("HelpLabel", "menu_label_help.png", new Vector2(646f, 529f));
        AddTexture("QuitLabel", "menu_label_quit.png", new Vector2(720f, 515f));
    }

    private void AddTexture(string name, string fileName, Vector2 position, float tint = 1f)
    {
        var texture = _assets.Texture(fileName);
        if (texture == null)
            return;
        AddChild(new TextureRect
        {
            Name = name,
            Texture = texture,
            Position = position,
            Size = texture.GetSize(),
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear,
            Modulate = new Color(tint, tint, tint, 1f),
        });
    }
}
