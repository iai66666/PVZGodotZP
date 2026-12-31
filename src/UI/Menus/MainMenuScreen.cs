using System;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Main selector screen (en_03 new profile): stone Adventure/Mini-Games/Puzzle/
/// Survival buttons, the WELCOME BACK sign, LEVEL x-y plate and the
/// Options/Help/Quit bags. Adventure enters the unified LevelScene (1-1 by default).
/// Locked modes are visible, remain clickable and explain the lock.
/// </summary>
public partial class MainMenuScreen : Control
{
    private MenuAssets _assets = null!;
    private MenuFont? _font12;
    private MenuFont? _font24;
    private MenuToast _toast = null!;
    private OptionsOverlay? _options;
    private MoreSettingsPage? _moreSettingsPage;
    private ChallengeMenuScreen? _challengeMenu;
    private ModeLockedDialog? _modeLockedDialog;
    private StartupAssets? _lockedDialogStartup;
    private AudioStream? _graveCue;
    private AudioStreamPlayer? _gravePlayer;
    private bool _navigating;

    /// <summary>R165: legacy MainMenuScreen also opens the original ChallengeScreen pages.</summary>
    public bool IsChallengeMenuOpen() =>
        _challengeMenu != null && GodotObject.IsInstanceValid(_challengeMenu) && _challengeMenu.IsOpen;

    /// <summary>R166: legacy MainMenuScreen also shows the original locked-mode LawnMessageBox.</summary>
    public bool IsLockedDialogOpen() =>
        _modeLockedDialog != null && GodotObject.IsInstanceValid(_modeLockedDialog) && _modeLockedDialog.IsOpen;

    public bool IsMoreSettingsOpen() =>
        _moreSettingsPage != null && GodotObject.IsInstanceValid(_moreSettingsPage);
    public MoreSettingsPage? ActiveMoreSettings => IsMoreSettingsOpen() ? _moreSettingsPage : null;

    public override void _Ready()
    {
        MenuCapture.Parse();
        MenuCapture.PrepareWindow();
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;

        _assets = new MenuAssets();
        _font12 = _assets.Font("DwarvenTodcraft12");
        _font24 = _assets.Font("DwarvenTodcraft24");
        MenuAudio.Initialize(this, _assets);
        MenuSettings.ApplySavedFullScreen();

        BuildBackground();
        BuildSigns();
        BuildButtons();
        BuildLevelLabel();
        BuildToast();

        if (MenuCapture.UnlockedProfile)
            GD.Print("MENU profile=unlocked requested, but Almanac/Shop/Zen are not implemented yet; using the new-profile layout");

        if (MenuCapture.OpenOptionsOnStart)
            OpenOptions(playClick: false);

        GD.Print($"MENU main-menu layout=new level=1-1 warnings={_assets.Warnings.Count}");
        foreach (var warning in _assets.Warnings)
            GD.Print("MENU asset warning: " + warning);
        MenuCapture.Schedule(this);

        // Automation hook used by the verification run: press Adventure without a mouse.
        if (MenuCapture.AutoAdventure)
        {
            var timer = GetTree().CreateTimer(0.6);
            timer.Timeout += OnAdventure;
        }
    }

    private void BuildBackground()
    {
        var texture = _assets.Texture("menu_background.png");
        if (texture != null)
        {
            var background = new TextureRect
            {
                Name = "Background",
                Texture = texture,
                Position = Vector2.Zero,
                Size = new Vector2(800f, 600f),
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = MouseFilterEnum.Ignore,
                TextureFilter = TextureFilterEnum.Linear,
            };
            AddChild(background);
            return;
        }

        AddChild(new ColorRect
        {
            Name = "BackgroundFallbackSky",
            Color = new Color(0.16f, 0.38f, 0.62f),
            Position = Vector2.Zero,
            Size = new Vector2(800f, 300f),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        AddChild(new ColorRect
        {
            Name = "BackgroundFallbackGround",
            Color = new Color(0.13f, 0.3f, 0.09f),
            Position = new Vector2(0f, 300f),
            Size = new Vector2(800f, 300f),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        AddChild(new ColorRect
        {
            Name = "BackgroundFallbackStone",
            Color = new Color(0.29f, 0.3f, 0.38f),
            Position = new Vector2(390f, 35f),
            Size = new Vector2(385f, 430f),
            MouseFilter = MouseFilterEnum.Ignore,
        });
    }

    private void BuildSigns()
    {
        AddTexture("WelcomeSign", "menu_sign_welcome.png", new Vector2(22f, 0f));
        AddTexture("ProfileSign", "menu_sign_profile.png", new Vector2(25f, 126f));

        // WoodSign1 bakes "WELCOME BACK," only; the profile name is drawn at
        // runtime (a fresh profile is named "!!!" in the original game).
        var profileName = new MenuText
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
        };
        AddChild(profileName);
    }

    private void AddTexture(string name, string fileName, Vector2 position)
    {
        var texture = _assets.Texture(fileName);
        if (texture == null)
            return;
        var node = new TextureRect
        {
            Name = name,
            Texture = texture,
            Position = position,
            Size = texture.GetSize(),
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear,
        };
        AddChild(node);
    }

    private void BuildButtons()
    {
        var adventure = CreateButton("AdventureButton", "menu_btn_adventure.png", "menu_btn_adventure_hl.png",
            new Vector2(405f, 79f), new Vector2(330f, 120f), "ADVENTURE", locked: false);
        adventure.Pressed += OnAdventure;

        // R166: restore original per-profile mode locks (fresh profile: all three locked).
        // v1.1.7 first-run: legacy scene must not create a save; no profile = a fresh in-memory
        // profile (all modes locked) until the real NewUserDialog naming path writes one.
        var profile = UserProfileStore.GetCurrentProfile() ?? new UserProfile
        {
            Name = "Player",
            Language = UserProfileStore.ResolveStartupLanguage(),
        };
        var minigamesLocked = !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Minigames);
        var puzzleLocked = !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Puzzle);
        var survivalLocked = !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Survival);
        var minigames = CreateButton("MiniGamesButton", "menu_btn_minigames.png", "menu_btn_minigames_hl.png",
            new Vector2(406f, 173f), new Vector2(326f, 133f), "MINI-GAMES", locked: minigamesLocked);
        minigames.Pressed += () => { if (minigamesLocked) ShowLocked("Mini-Games"); else OpenChallengeMenu(ChallengeMenuCatalog.PageMinigames); };

        var puzzle = CreateButton("PuzzleButton", "menu_btn_puzzle.png", "menu_btn_puzzle_hl.png",
            new Vector2(410f, 257f), new Vector2(286f, 122f), "PUZZLE", locked: puzzleLocked);
        puzzle.Pressed += () => { if (puzzleLocked) ShowLocked("Puzzle"); else OpenChallengeMenu(ChallengeMenuCatalog.PagePuzzle); };

        var survival = CreateButton("SurvivalButton", "menu_btn_survival.png", "menu_btn_survival_hl.png",
            new Vector2(413f, 328f), new Vector2(266f, 123f), "SURVIVAL", locked: survivalLocked);
        survival.Pressed += () => { if (survivalLocked) ShowLocked("Survival"); else OpenChallengeMenu(ChallengeMenuCatalog.PageSurvival); };

        var options = CreateLabelButton("OptionsBag", "menu_label_options.png", "menu_label_options_hl.png",
            new Vector2(548f, 440f), new Vector2(90f, 100f), new Vector2(16f, 50f), "OPTIONS");
        options.Pressed += () => OpenOptions();

        var help = CreateLabelButton("HelpBag", "menu_label_help.png", "menu_label_help_hl.png",
            new Vector2(636f, 460f), new Vector2(80f, 96f), new Vector2(10f, 69f), "HELP");
        help.Pressed += () =>
        {
            MenuAudio.PlayClick();
            _toast.ShowMessage("Help is a placeholder in this build.");
            GD.Print("MENU help placeholder");
        };

        var quit = CreateLabelButton("QuitBag", "menu_label_quit.png", "menu_label_quit_hl.png",
            new Vector2(714f, 440f), new Vector2(80f, 100f), new Vector2(6f, 75f), "QUIT");
        quit.Pressed += () =>
        {
            MenuAudio.PlayClick();
            GD.Print("MENU quit");
            GetTree().Quit();
        };
    }

    private MenuButton CreateButton(string name, string normalFile, string hoverFile, Vector2 position,
        Vector2 size, string fallback, bool locked)
    {
        var button = new MenuButton
        {
            Name = name,
            Normal = _assets.Texture(normalFile),
            Hover = _assets.Texture(hoverFile),
            Position = position,
            Size = size,
            Locked = locked,
            FallbackText = fallback,
            Font = _font24,
        };
        AddChild(button);
        return button;
    }

    private MenuButton CreateLabelButton(string name, string normalFile, string hoverFile, Vector2 position,
        Vector2 size, Vector2 textureOffset, string fallback)
    {
        var button = new MenuButton
        {
            Name = name,
            Normal = _assets.Texture(normalFile),
            Hover = _assets.Texture(hoverFile),
            Position = position,
            Size = size,
            TextureOffset = textureOffset,
            FallbackText = fallback,
            Font = _font12,
        };
        AddChild(button);
        return button;
    }

    private void BuildLevelLabel()
    {
        // The Adventure plate bakes "LEVEL"; only the x-y digits are dynamic.
        // DwarvenTodcraft12 reproduces the 25x12px reference numerals (en_03).
        var label = new MenuText
        {
            Name = "LevelLabel",
            Font = _font24,
            Text = "1-1",
            TextScale = 0.55f,
            Fill = new Color(0.98f, 0.98f, 0.95f),
            Outline = Colors.Black,
            OutlinePixels = 1,
            Position = new Vector2(559f, 168f),
            Size = new Vector2(50f, 16f),
        };
        AddChild(label);
    }

    private void BuildToast()
    {
        _toast = new MenuToast
        {
            Name = "Toast",
            Font = _font12,
        };
        AddChild(_toast);
    }

    private void OnAdventure()
    {
        if (_navigating)
            return;
        _navigating = true;
        MenuAudio.PlayClick();
        var transition = StartupTransition.Instance;
        if (transition == null)
        {
            GD.PrintErr("MENU adventure: StartupTransition autoload is missing");
            return;
        }
        GD.Print("MENU adventure -> StartupTransition.RequestBattle(\"1-1\")");
        transition.RequestBattle("1-1");
    }

    /// <summary>R166: legacy MainMenuScreen locked-mode feedback is the same original modal
    /// LawnMessageBox as the animated Selector: [MODE_LOCKED] + mode message + [DIALOG_BUTTON_OK].
    /// One SOUND_GRAVEBUTTON (gravebutton.ogg) for the button press; never MenuAudio.PlayClick.</summary>
    private void ShowLocked(string mode)
    {
        var kind = mode switch
        {
            "Mini-Games" or "MiniGames" or "minigames" => ModeUnlockKind.Minigames,
            "Puzzle" or "puzzle" => ModeUnlockKind.Puzzle,
            "Survival" or "survival" => ModeUnlockKind.Survival,
            _ => ModeUnlockKind.None,
        };
        if (kind == ModeUnlockKind.None || IsLockedDialogOpen() || IsChallengeMenuOpen()) return;
        var startup = _lockedDialogStartup ??= new StartupAssets();
        if (!startup.Validate())
        {
            GD.PrintErr("MENU legacy locked dialog: startup assets invalid");
            return;
        }
        // Legacy screen text is hard-coded English, but follow the current profile's language for
        // the original localized LawnMessageBox (same strings as the animated Selector).
        var profile = UserProfileStore.GetCurrentProfile();
        if (!string.IsNullOrWhiteSpace(profile?.Language))
            startup.LoadLocalization(profile.Language);
        else
            startup.LoadLocalization(StartupLanguage.DetectOsLanguage());
        var dialog = new ModeLockedDialog
        {
            Name = "ModeLockedDialog",
            Assets = startup,
            Localization = startup.Localization,
            Mode = kind,
            PlayGraveButton = () => PlayLegacyGrave(startup),
        };
        dialog.Closed = () => { _modeLockedDialog = null; };
        AddChild(dialog);
        _modeLockedDialog = dialog;
        PlayLegacyGrave(startup);
        GD.Print($"MENU locked mode dialog: {mode} kind={kind}");
    }

    private void PlayLegacyGrave(StartupAssets startup)
    {
        if (_gravePlayer == null || !GodotObject.IsInstanceValid(_gravePlayer))
        {
            _gravePlayer = new AudioStreamPlayer { Name = "LegacyGraveSfx" };
            AddChild(_gravePlayer);
        }
        _graveCue ??= startup.Sound("gravebutton.ogg");
        if (_graveCue == null) return;
        GD.Print("MENU locked gravebutton cue");
        _gravePlayer.Stop();
        _gravePlayer.Stream = _graveCue;
        _gravePlayer.Play();
    }

    /// <summary>R165: Mini-Games / Puzzle / Survival open the same original ChallengeScreen pages
    /// the animated selector uses. This legacy MainMenuScreen is not the boot path but must not
    /// keep its old locked placeholders.</summary>
    private void OpenChallengeMenu(string page)
    {
        if (IsChallengeMenuOpen()) return;
        if (_options != null && GodotObject.IsInstanceValid(_options)) return;
        if (IsMoreSettingsOpen()) return;
        var startup = new StartupAssets();
        if (!startup.Validate())
        {
            GD.PrintErr("MENU legacy challenge menu: startup assets invalid");
            return;
        }
        startup.LoadLocalization(StartupLanguage.DetectOsLanguage());
        var overlay = new ChallengeMenuScreen
        {
            Name = "ChallengeMenuScreen",
            Assets = startup,
            Localization = startup.Localization,
            Profile = UserProfileStore.GetCurrentProfile(),
            Page = ChallengeMenuCatalog.NormalizePage(page),
        };
        overlay.Closed = () => _challengeMenu = null;
        AddChild(overlay);
        _challengeMenu = overlay;
    }

    private void OpenOptions(bool playClick = true)
    {
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        // r107 audio: the bag button open and Esc-open play one click; returning from
        // MoreSettingsPage via Back passes playClick:false because the page's ClosePage
        // already played its single click.
        if (playClick)
            MenuAudio.PlayClick();
        var overlay = new OptionsOverlay
        {
            Name = "OptionsOverlay",
            Assets = _assets,
        };
        overlay.Closed = () => _options = null;
        overlay.MoreSettingsRequested = OpenMoreSettingsPage;
        AddChild(overlay);
        _options = overlay;
    }

    /// <summary>r106: legacy MainMenuScreen uses the same normal MoreSettings page via Options.</summary>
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
            OpenOptions(playClick: false);
        };
        _moreSettingsPage = page;
        AddChild(page);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (key.Keycode != Key.Escape)
            return;
        if (IsChallengeMenuOpen() || IsLockedDialogOpen())
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        OpenOptions();
        GetViewport().SetInputAsHandled();
    }
}