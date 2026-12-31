using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Animated GameSelector / main menu built from the original SelectorScreen
/// reanim plus separate cloud, grass/leaf, flower and zombie-hand reanims.
///
/// Evidence: PvZ-Portable GameSelector.cpp (anim_open 30fps, anim_sign 30fps,
/// clouds 0.5fps, flowers 24fps on click, Adventure 450 ticks + hand + flash +
/// evillaugh/losemusic/dirt_rise) and ref/pvz-remake/docs/UI.md.
///
/// The startup_slice root is mandatory: any missing asset shows an explicit error
/// screen and logs; there is no static placeholder path.
/// </summary>
public partial class SelectorMenuScreen : Control
{
    private const float ReanimFps = 20f;
    private const float MenuAnimFps = 30f;
    private const float CloudFps = 0.5f;
    private const float FlowerFps = 24f;
    private const int MenuStartTicks = 450;
    private const int MenuEvilLaughTick = 125;
    private const string ProfileNameSignTrack = "woodsign1";
    private const string ProfileNameSignAnimation = "anim_sign";
    private static readonly string[] MinigameUnlockTokens =
        { "MINIGAMES", "MINIGAME", "MODE_MINIGAMES", "HAS_UNLOCKED_MINIGAMES" };
    private static readonly string[] PuzzleUnlockTokens =
        { "PUZZLE", "PUZZLE_MODE", "MODE_PUZZLE", "HAS_UNLOCKED_PUZZLE_MODE" };
    private static readonly string[] SurvivalUnlockTokens =
        { "SURVIVAL", "SURVIVAL_MODE", "MODE_SURVIVAL", "HAS_UNLOCKED_SURVIVAL_MODE" };
    private static readonly string[] MenuButtonTrackNames =
    {
        "SelectorScreen_Adventure_button",
        "SelectorScreen_StartAdventure_button",
        "SelectorScreen_Survival_button",
        "SelectorScreen_Challenges_button",
        "SelectorScreen_Vasebreaker_button",
        "SelectorScreen_ZenGarden_button",
    };

    // GameSelector.cpp:86-151 — the four stone buttons are NewLawnButton with
    // mUsePolygonShape=true (mPolygonShape[4], button-local coordinates). WidgetContainer
    // additionally clips them to the Resize() rectangle: (width, 125/130/121/124).
    // The PNGs are 330x120, 313x133, 286x122 and 266x123, so using only the texture rect
    // (the old Godot behavior) over-hit the empty bbox corners on all four stones.
    private static readonly Vector2[] AdventureHitPolygon =
    {
        new(7f, 1f), new(328f, 30f), new(314f, 125f), new(1f, 78f),
    };
    private static readonly Vector2[] MiniGameHitPolygon =
    {
        new(4f, 2f), new(312f, 51f), new(296f, 130f), new(7f, 77f),
    };
    private static readonly Vector2[] PuzzleHitPolygon =
    {
        new(2f, 0f), new(281f, 55f), new(268f, 121f), new(3f, 60f),
    };
    private static readonly Vector2[] SurvivalHitPolygon =
    {
        new(7f, 1f), new(267f, 62f), new(257f, 124f), new(7f, 57f),
    };
    // Original Resize() dimensions (GameSelector.cpp:86,105,124,143), including the
    // StartAdventure image which swaps onto the Adventure button without resizing it.
    private static readonly Vector2 AdventureHitSize = new(330f, 125f);
    private static readonly Vector2 MiniGameHitSize = new(313f, 130f);
    private static readonly Vector2 PuzzleHitSize = new(286f, 121f);
    private static readonly Vector2 SurvivalHitSize = new(266f, 124f);


    private static readonly Vector2[] FlowerCenters =
    {
        new(765f, 483f),
        new(663f, 455f),
        new(701f, 439f),
    };
    // GameSelector.cpp:923-925 TrackButton offsets. The bag labels ride the live
    // SelectorScreen_BG_Right transform from the first Opening frame (Draw lines 555-577).
    private static readonly Vector2 OptionsBagOffset = new(494f, 434f);
    private static readonly Vector2 HelpBagOffset = new(576f, 458f);
    private static readonly Vector2 QuitBagOffset = new(644f, 469f);
    // Original GameSelector::DrawOverlay runs after all selector widgets (buttons = 40 here):
    // raised zombie hand (GameSelector.cpp:669-675), rock* tracks, then leaf + three flowers
    // (GameSelector.cpp:676-678). Text/level numbers (50) stay below the hand; modal overlays
    // (2500+) stay above everything.
    private const int HandBodyZIndex = 60;
    private const int HandRocksZIndex = 61;
    private const int LeavesZIndex = 62;
    private const int FlowersZIndex = 63;

    private enum Phase
    {
        Opening,
        /// <summary>v1.1.7: 1051 GameSelector SELECTOR_NEW_USER — anim_open finished, no local profile,
        /// the original NewUserDialog is open; anim_sign waits until a profile has been named.</summary>
        NewUser,
        Sign,
        Idle,
        Starting,
        Error,
    }

    private sealed class CloudState
    {
        public ReanimPlayer Player = null!;
        public string Animation = string.Empty;
        public float WaitTicks;
        public bool Started;
    }

    private StartupAssets _assets = null!;
    private StartupLocalization? _localization;
    private ReanimDefinition _selector = null!;
    private ReanimPlayer _menu = null!;
    private ReanimPlayer? _lockedPreview;
    private ReanimPlayer _background = null!;
    private MenuFont? _font12;
    private MenuFont? _font16;
    private MenuFont? _font24;
    private readonly List<CloudState> _clouds = new();
    private readonly List<ReanimPlayer> _flowers = new();
    private readonly List<bool> _flowerPlaying = new();
    private readonly List<MenuButton> _buttons = new();
    private MenuButton? _adventureButton;
    private readonly List<MenuButton> _labelButtons = new();
    private readonly List<Vector2> _labelOffsets = new();
    private readonly List<Vector2> _labelSizes = new();
    private readonly RandomNumberGenerator _rng = new();
    private ReanimPlayer? _grass;
    private ReanimPlayer? _hand;
    private ReanimPlayer? _handRocks;
    private SubViewport? _handViewport;
    private SubViewportContainer? _handContainer;
    private MenuText? _profileName;
    private MenuText? _welcome;
    private MenuText? _levelLabel;
    private MenuLevelNumbers? _levelDigits;
    private MenuToast? _toast;
    private OptionsOverlay? _options;
    private HelpNoteOverlay? _helpOverlay;
    private ChallengeMenuScreen? _challengeMenu;
    private ModeLockedDialog? _modeLockedDialog;
    private string _lockedDialogArg = string.Empty;
    private string _challengePageArg = string.Empty;
    private bool _challengeSelfTest;
    private bool _trophyModalSelfTest;
    private ProfileDialogOverlay? _profileDialog;
    private WoodSignHotspot? _changeUserHotspot;
    private bool _pressSymbolRegistered;
    private bool _changeUserPressShown;
    private const string ChangeUserPressSymbol = "IMAGE_REANIM_SELECTORSCREEN_WOODSIGN2_PRESS_LOCAL";
    private string _profileMode = "new";
    private string _levelText = "1-1";
    private string _playerName = "Player";
    private bool _modesUnlocked;
    private bool _minigamesLocked = true;
    private bool _puzzleLocked = true;
    private bool _survivalLocked = true;
    private UserProfile? _userProfile;
    private bool _forceNewProfile;
    private string? _nameOverride;
    // v1.1.7 first-run: no local profile on a real launch -> original SELECTOR_NEW_USER flow.
    private bool _firstRunNaming;
    private bool _firstRunProfileReady;
    private bool _menuButtonsCreated;
    private bool _profileModeExplicit;
    private bool _levelExplicit;
    private bool _modesExplicit;
    private bool _autoAdventure;
    private float _autoAdventureDelay = 0.6f;
    private bool _autoAdventureTriggered;
    private float _idleElapsed;
    private Phase _phase = Phase.Opening;
    private float _startElapsed;
    private int _lastStartTick = -1;
    private bool _evilLaughPlayed;
    private float _leafCounter = 50f;
    private bool _leafStarted;
    private AudioStream? _bleep;
    private AudioStream? _grave;
    private AudioStream? _tap;
    private AudioStream? _evilLaugh;
    private AudioStream? _dirtRise;
    private AudioStream? _loseMusic;
    private AudioStream? _limbsPop;
    private AudioStream? _paper;
    private AudioStream? _buttonClick;
    private AudioStream? _rollIn;
    private bool _transitioning;
    private ulong _readyMsec;

    public override void _Ready()
    {
        MenuCapture.Parse();
        MenuCapture.PrepareWindow();
        StartupFrameCapture.Parse();
        StartupFrameCapture.PrepareWindow();
        StartupFrameCapture.Mark("open");
        // r102: centered 800x600 content root + widescreen side stage (no scene reload).
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        // r105: the root is still the centered 800x600 content root. allowOverflow lets the native
        // 1066-wide selector art and the right-band More Settings entry draw in the side bands while
        // a real 16:9 viewport is active; at 4:3 (offset 0) the binder still clips to 800x600.
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);
        WidescreenBackdrop.Begin(this);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        _readyMsec = Time.GetTicksMsec();
        ParseStartupArgs();
        var languageOverride = StartupLanguage.GetCommandLineOverride();
        var sessionLanguage = string.IsNullOrWhiteSpace(languageOverride) ? null : languageOverride;
        if (HasAutomationStartupHook())
        {
            // Explicit automation/selftest hooks keep the pre-v1.1.7 auto-create behaviour
            // (--startup-new-profile / --startup-player-name / probes / selftests).
            _userProfile = UserProfileStore.LoadOrCreate(_forceNewProfile, _nameOverride, sessionLanguage);
        }
        else if (UserProfileStore.TryLoadCurrent(out var loadedProfile, sessionLanguage))
        {
            _userProfile = loadedProfile;
        }
        else
        {
            // v1.1.7 first-run: no local profile and a real launch. Nothing is created or
            // saved here: the selector is built against an unsaved in-memory placeholder and
            // the original naming dialog runs first (LawnApp.cpp 1245-1260 / 831-890,
            // GameSelector.cpp 769-777 / 801-806, NewUserDialog.cpp). TryCreateProfile is the
            // only writer, after the player confirms a name.
            _firstRunNaming = true;
            _userProfile = new UserProfile
            {
                Name = "Player",
                Language = UserProfileStore.ResolveStartupLanguage(sessionLanguage),
            };
        }
        _playerName = SafeDisplayName(_userProfile.Name);
        if (!_profileModeExplicit)
            _profileMode = ProfileUsesAdvancedLayout(_userProfile) ? "advanced" : "new";
        if (!_levelExplicit)
        {
            // UserProfile.Level is the 1..50 Adventure ordinal; the plate shows stage-sub
            // (11 -> 2-1, 21 -> 3-1, ...), which is also the form the digit atlas parses.
            var levelOrdinal = Mathf.Clamp(_userProfile.Level, 1, 50);
            _levelText = $"{(levelOrdinal - 1) / 10 + 1}-{(levelOrdinal - 1) % 10 + 1}";
        }
        if (!_modesExplicit)
            ApplyProfileModeLocks(_userProfile);
        _rng.Seed = 20261213;

        _assets = new StartupAssets();
        if (!_assets.Validate())
        {
            _phase = Phase.Error;
            GD.PrintErr("STARTUP selector: startup_slice validation failed");
            foreach (var error in _assets.Errors)
                GD.PrintErr("STARTUP selector asset: " + error);
            QueueRedraw();
            return;
        }

        _assets.LoadLocalization(_userProfile.Language);
        _localization = _assets.Localization;
        _font12 = _localization?.SmallFont ?? _assets.Font("BrianneTod12");
        _font16 = _localization?.Font ?? _assets.Font("BrianneTod16");
        _font24 = _localization?.Font ?? _assets.Font("DwarvenTodcraft24");
        _bleep = _assets.Sound("bleep.ogg");
        _grave = _assets.Sound("gravebutton.ogg");
        _tap = _assets.Sound("tap.ogg");
        _evilLaugh = _assets.Sound("evillaugh.ogg");
        _dirtRise = _assets.Sound("dirt_rise.ogg");
        _loseMusic = _assets.Sound("losemusic.ogg");
        _limbsPop = _assets.Sound("limbs_pop.ogg");
        // AWARD_HELP_ZOMBIENOTE is a paper note: AwardScreen ctor plays FOLEY_PAPER.
        // Optional so bundles without the foley still validate and open the note.
        if (_assets.HasFile("sounds/paper.ogg"))
            _paper = _assets.Sound("paper.ogg");
        _buttonClick = _assets.Sound("buttonclick.ogg");
        _rollIn = _assets.Sound("roll_in.ogg");

        _originalSelector = _localization?.SelectorScreen
                            ?? _assets.Reanim("SelectorScreen")
                            ?? throw new InvalidOperationException("SelectorScreen reanim missing after validation");
        // r105 S1: only when the optional wide layer is complete and the real viewport is 16:9
        // does the menu use the variant; otherwise it keeps the original definition unchanged.
        // Lazy: at 4:3/off no wide image is even read. The variant is built on the first real
        // 16:9+ON frame (or right here when launched at 1280x720 / 1920x1080 with the flag on).
        _wideSelector = SelectorWideArtWanted() ? WidescreenArt.TryBuildWideSelector(_originalSelector) : null;
        _selectorArtWide = _wideSelector != null;
        _selector = _selectorArtWide ? _wideSelector! : _originalSelector;
        RegisterChangeUserPressTexture();
        StartupTransition.Instance?.PreloadIntro(_assets);
        MenuAudio.Initialize(this, _assets.MenuLayer!);
        MenuSettings.ApplySavedFullScreen();
        StartupTransition.Instance?.EnsureMenuMusic(_assets.Sound("menu_bgm.ogg"));
        PlaySound(_rollIn);

        BuildSky();
        // v1.0.1: the wide selector is a complete native illustration; without it the original
        // 800 selector is centered on the solid-black WidescreenBackdrop (no blur/feather).
        BuildClouds();
        BuildMenuReanim();
        // GameSelector::DrawOverlay draws the level plate whenever the Adventure
        // layout is active (!mShowStartButton), including during anim_open. It uses
        // BG_Right's live transform, so the numerals rise with the tombstone.
        EnsureLevelPlate();
        BuildGrass();
        BuildFlowers();
        // The bag labels are widgets from the start; during Opening the original keeps
        // them non-interactive while painting them at BG_Right's live offset.
        EnsureLabelButtons();
        // Original GameSelector constructs mStoreButton/mAlmanacButton in its ctor and
        // tracks them every Update: the entries exist (eligible ones visible) while the
        // tombstone is still rising, but are non-interactive until anim_open completes.
        EnsureMenuEntryButtons();
        UpdateMenuEntryButtons(0.0);
        BuildToast();
        InitializeTrophy();

        GD.Print($"STARTUP selector ready profile={_profileMode} level={_levelText} modesUnlocked={_modesUnlocked} warnings={_assets.Warnings.Count}");
        foreach (var warning in _assets.Warnings)
            GD.Print("STARTUP selector warning: " + warning);
        MenuCapture.Schedule(this);

        if (_challengeSelfTest)
        {
            GetTree().Quit(ChallengeMenuSelfTest.Run());
            return;
        }
        if (_trophyModalSelfTest)
        {
            // v1.0.29 modal-trophy self-test (independent of the 268/0 Challenge selftest).
            _ = RunTrophyModalSelfTest();
            return;
        }

        // R165: a mode runtime returned to its select page (ChallengeMenuRoute.Remember... set by
        // the tile click / ReturnToSelectPage). Reopen the same ChallengeScreen page on this load,
        // mirroring the original DoBackToMain -> GameSelector/ChallengeScreen round trip.
        var pendingChallengePage = ChallengeMenuRoute.ConsumePendingPage();
        if (!string.IsNullOrEmpty(pendingChallengePage))
            OpenChallengeMenu(pendingChallengePage);
        else if (!string.IsNullOrEmpty(_challengePageArg))
            OpenChallengeMenu(_challengePageArg);

        // R166 screenshot probe only: --locked-dialog=<minigames|puzzle|survival> shows the same
        // ModeLockedDialog that a real locked stone press opens. Normal play never passes this.
        if (!string.IsNullOrEmpty(_lockedDialogArg) && !IsChallengeMenuOpen())
            ShowLocked(_lockedDialogArg);
    }

    private void ParseStartupArgs()
    {
        var arguments = OS.GetCmdlineUserArgs();
        foreach (var raw in arguments)
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            var key = (equals >= 0 ? text[..equals] : text).ToLowerInvariant();
            var value = equals >= 0 ? text[(equals + 1)..] : "true";
            switch (key)
            {
                case "startup-profile":
                    _profileMode = value.Equals("advanced", StringComparison.OrdinalIgnoreCase) ? "advanced" : "new";
                    _profileModeExplicit = true;
                    break;
                case "startup-level":
                    _levelText = string.IsNullOrWhiteSpace(value) ? "1-1" : value;
                    _levelExplicit = true;
                    break;
                case "startup-player-name":
                    _nameOverride = string.IsNullOrWhiteSpace(value) ? null : value;
                    break;
                case "startup-new-profile":
                    _forceNewProfile = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "startup-modes":
                    SetAllModesUnlocked(value.Equals("unlocked", StringComparison.OrdinalIgnoreCase));
                    _modesExplicit = true;
                    break;
                case "startup-auto-adventure":
                    _autoAdventure = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "startup-auto-adventure-delay":
                    if (float.TryParse(value, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var delay))
                        _autoAdventureDelay = Mathf.Clamp(delay, 0f, 120f);
                    break;
                case "challenge-page":
                    _challengePageArg = ChallengeMenuCatalog.NormalizePage(value);
                    break;
                case "challenge-selftest":
                    _challengeSelfTest = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "trophy-modal-selftest":
                    _trophyModalSelfTest = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "locked-dialog":
                    _lockedDialogArg = value;
                    break;
            }
        }
        ParseStorePreviewArgs();
    }

    private bool IsAdvancedProfile => _profileMode.Equals("advanced", StringComparison.OrdinalIgnoreCase);

    private static bool ProfileUsesAdvancedLayout(UserProfile? profile) =>
        profile != null && (profile.Level > 1 || profile.AdventureFinished);

    private static bool ProfileHasUnlock(UserProfile profile, string[] tokens)
    {
        foreach (var unlock in profile.Unlocks)
            foreach (var token in tokens)
                if (string.Equals(unlock, token, StringComparison.OrdinalIgnoreCase))
                    return true;
        return false;
    }

    /// <summary>
    /// GameSelector::SyncProfile locks all three modes by default. They unlock from
    /// PlayerInfo's three dedicated flags or HasFinishedAdventure() (mFinishedAdventure > 0);
    /// the Adventure ordinal and reward-seed unlocks have no effect. Without separate roster
    /// columns, Selector recognises explicit mode tokens (MINIGAMES/PUZZLE/SURVIVAL) in
    /// Unlocks for those dedicated flags; ordinary seed IDs (SUNFLOWER, ...) must never
    /// unlock a mode. AdventureFinished maps to HasFinishedAdventure().
    /// </summary>
    private void ApplyProfileModeLocks(UserProfile? profile)
    {
        // R166: restore the original 1.0.0.1051 rules (R165's "all directly selectable" scope
        // exception ends here). GameSelector::SyncProfile 508-521: HasFinishedAdventure() opens
        // all three; otherwise PlayerInfo's mHasUnlockedMinigames / mHasUnlockedPuzzleMode /
        // mHasUnlockedSurvivalMode open their own stone. Legacy R165 Unlocks tokens are honoured
        // by ModeUnlockRules.IsModeUnlocked. A fresh profile has all three locked.
        if (profile == null)
        {
            SetAllModesUnlocked(false);
            return;
        }
        _minigamesLocked = !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Minigames);
        _puzzleLocked = !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Puzzle);
        _survivalLocked = !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Survival);
        _modesUnlocked = !_minigamesLocked && !_puzzleLocked && !_survivalLocked;
    }

    private void SetAllModesUnlocked(bool unlocked)
    {
        _minigamesLocked = !unlocked;
        _puzzleLocked = !unlocked;
        _survivalLocked = !unlocked;
        _modesUnlocked = unlocked;
    }

    private List<string> LockedModeTracks()
    {
        var tracks = new List<string>();
        if (_minigamesLocked) tracks.Add("SelectorScreen_Survival_button");
        if (_puzzleLocked) tracks.Add("SelectorScreen_Challenges_button");
        if (_survivalLocked) tracks.Add("SelectorScreen_ZenGarden_button");
        return tracks;
    }

    private void BuildSky()
    {
        var texture = _selector.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.Texture;
        if (texture == null)
        {
            GD.PrintErr("STARTUP selector: SelectorScreen_BG texture missing");
            return;
        }
        // r104 wrote a fixed 800x600 StretchMode.Scale rect. That would squeeze the native
        // 1066x600 wide sky; the wide variant is drawn at its native size at content x=-133
        // (same offset as the SelectorScreen_BG track), while 4:3 keeps 800x600 at (0,0).
        var wide = _selectorArtWide;
        AddChild(new TextureRect
        {
            Name = "Sky",
            Texture = texture,
            Position = wide ? new Vector2(WidescreenArt.SelectorWideOffsetX, 0f) : Vector2.Zero,
            Size = wide ? texture.GetSize() : new Vector2(800f, 600f),
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear,
        });
        if (wide)
            GD.Print($"WIDESCREEN selector sky: native {texture.GetWidth()}x{texture.GetHeight()} at content x={WidescreenArt.SelectorWideOffsetX}");
    }

    private void BuildClouds()
    {
        var anims = new[] { "anim_cloud1", "anim_cloud2", "anim_cloud4", "anim_cloud5", "anim_cloud6", "anim_cloud7" };
        var tracks = new[] { "Cloud1", "Cloud2", "Cloud4", "Cloud5", "Cloud6", "Cloud7" };
        for (var i = 0; i < anims.Length; i++)
        {
            var player = new ReanimPlayer { Name = "Cloud" + (i + 1) };
            HideAllExcept(player, tracks[i]);
            AddChild(player);
            var wait = (float)_rng.RandiRange(-6000, 2000);
            var started = wait < 0f;
            if (started)
            {
                player.Configure(_selector, anims[i], loop: false, speed: CloudFps / ReanimFps);
                player.SeekNormalized(Mathf.Clamp((-wait) / 6000f, 0f, 0.999f));
            }
            else
            {
                player.Configure(_selector, anims[i], loop: false, speed: 0f);
            }
            _clouds.Add(new CloudState
            {
                Player = player,
                Animation = anims[i],
                WaitTicks = wait,
                Started = started,
            });
        }
    }

    private void BuildMenuReanim()
    {
        // GameSelector.cpp draw order: background -> tombstone/foreground -> zombie hand
        // -> leaves/flowers -> buttons. Split the single selector reanim into background-only
        // and foreground-only synchronized players so the hand can sit above the tombstone.
        _background = new ReanimPlayer { Name = "SelectorBackground", ZIndex = 0 };
        foreach (var track in _selector.Tracks)
        {
            if (!track.Name.Equals("SelectorScreen_BG_Left", StringComparison.OrdinalIgnoreCase) &&
                !track.Name.Equals("SelectorScreen_BG_Center", StringComparison.OrdinalIgnoreCase))
                _background.HiddenTracks.Add(track.Name);
        }
        AddChild(_background);
        // v1.0.27: advance the REAL BG_Left/BG_Center player before _menu (-10) and before
        // this parent's _Process (0), so every reader of BG_Left (trophy, sparkles, hover) sees
        // the same frame cursor that is drawn. With the default priority 0 the background lagged
        // one frame behind the foreground after the anim_open -> anim_sign switch.
        _background.ProcessPriority = -20;
        _background.Configure(_selector, "anim_open", loop: false, speed: MenuAnimFps / ReanimFps);

        CreateMenuForeground();
    }

    private void CreateMenuForeground()
    {
        _menu = new ReanimPlayer { Name = "SelectorForeground", ZIndex = 30 };
        HideTrack(_menu, "SelectorScreen_BG");
        HideTrack(_menu, "SelectorScreen_BG_Left");
        HideTrack(_menu, "SelectorScreen_BG_Center");
        if (IsAdvancedProfile)
        {
            HideTrack(_menu, "SelectorScreen_StartAdventure_button");
            HideTrack(_menu, "SelectorScreen_StartAdventure_shadow");
        }
        else
        {
            HideTrack(_menu, "SelectorScreen_Adventure_button");
            HideTrack(_menu, "SelectorScreen_Adventure_shadow");
        }
        foreach (var track in _selector.Tracks)
        {
            if (track.Name.StartsWith("Cloud", StringComparison.OrdinalIgnoreCase) ||
                track.Name.StartsWith("flower", StringComparison.OrdinalIgnoreCase) ||
                track.Name.StartsWith("leaf", StringComparison.OrdinalIgnoreCase))
                _menu.HiddenTracks.Add(track.Name);
        }
        AddChild(_menu);
        // The player name samples woodsign1 every frame. Advance this child before
        // SelectorMenuScreen._Process (lower priority runs first) so the name is placed
        // from the same cursor pose that SelectorForeground draws in this rendered frame.
        // Without it the parent would read the previous frame's board pose (1-frame lag).
        _menu.ProcessPriority = -10;
        _menu.Configure(_selector, "anim_open", loop: false, speed: MenuAnimFps / ReanimFps);

        // Locked mode stones are already dark while the tombstone is still rising.
        // The original selector reanim draws those three tracks; hide them from the
        // normal menu and draw only those tracks in a constant 128-grey preview.
        var lockedTracks = LockedModeTracks();
        if (lockedTracks.Count > 0)
        {
            var lockedSet = new HashSet<string>(lockedTracks, StringComparer.OrdinalIgnoreCase);
            foreach (var lockedTrack in lockedTracks)
                HideTrack(_menu, lockedTrack);

            _lockedPreview = new ReanimPlayer
            {
                Name = "LockedModePreview",
                ZIndex = 30,
                Tint = new Color(128f / 255f, 128f / 255f, 128f / 255f, 1f),
                Modulate = Colors.White,
            };
            foreach (var track in _selector.Tracks)
            {
                if (!lockedSet.Contains(track.Name))
                    _lockedPreview.HiddenTracks.Add(track.Name);
            }
            AddChild(_lockedPreview);
            _lockedPreview.Configure(_selector, "anim_open", loop: false, speed: MenuAnimFps / ReanimFps);
        }
    }

    private void BuildGrass()
    {
        // GameSelector::DrawOverlay draws the hand first and the leaf reanim after it
        // (hand -> leaves -> flowers), so the grass/leaf foreground must cover the
        // hand's rock/dirt particles (ZIndex 35 body, 36 rocks) and the selector
        // widgets (buttons/labels ZIndex 40).
        var player = new ReanimPlayer { Name = "Leaves", ZIndex = LeavesZIndex };
        foreach (var track in _selector.Tracks)
        {
            if (!track.Name.StartsWith("leaf", StringComparison.OrdinalIgnoreCase))
                player.HiddenTracks.Add(track.Name);
        }
        AddChild(player);
        player.Configure(_selector, "anim_grass", loop: true, speed: 0f);
        _grass = player;
    }

    private void BuildFlowers()
    {
        for (var i = 0; i < 3; i++)
        {
            // Each anim_flowerN is authored on a different flower track: anim_flower1
            // shows flower3 (right bag), anim_flower2 shows flower2 (middle-low) and
            // anim_flower3 shows flower1 (middle-high). Keeping only flowerN by name
            // erased the first and third blooms and left only Help's flower visible.
            // Keep the flower* family and let each animation's own hidden/visible
            // frames pick its single bloom, exactly like the source reanim drawing.
            var player = new ReanimPlayer { Name = "Flower" + (i + 1), ZIndex = FlowersZIndex };
            foreach (var track in _selector.Tracks)
            {
                if (!track.Name.StartsWith("flower", StringComparison.OrdinalIgnoreCase))
                    player.HiddenTracks.Add(track.Name);
            }
            AddChild(player);
            player.Configure(_selector, "anim_flower" + (i + 1), loop: false, speed: 0f);
            _flowers.Add(player);
            _flowerPlaying.Add(false);
        }
    }

    private void BuildToast()
    {
        _toast = new MenuToast { Name = "Toast", Font = _font12 };
        AddChild(_toast);
    }

    private static void HideTrack(ReanimPlayer player, string name)
    {
        player.HiddenTracks.Add(name);
    }

    private void HideTrackedButtonsFromReanim()
    {
        foreach (var name in MenuButtonTrackNames)
            _menu.HiddenTracks.Add(name);
    }

    private void HideAllExcept(ReanimPlayer player, string keep)
    {
        foreach (var track in _selector.Tracks)
        {
            if (!track.Name.Equals(keep, StringComparison.OrdinalIgnoreCase))
                player.HiddenTracks.Add(track.Name);
        }
    }

    public override void _Process(double delta)
    {
        if (!_transitioning)
            StartupFrameCapture.Tick(this, delta);
        if (_phase == Phase.Error)
        {
            QueueRedraw();
            return;
        }

        ApplySelectorArtModeIfNeeded();
        UpdateClouds(delta);
        UpdateGrass(delta);
        UpdateFlowers();
        UpdateProfileNamePosition();
        UpdateLevelPlatePosition();
        UpdateLabelButtonPositions();
        UpdateChangeUserHotspot();
        UpdateMenuEntryButtons(delta);

        if (_phase == Phase.Opening && _menu.IsFinished)
        {
            if (_firstRunNaming && !_firstRunProfileReady)
                EnterNewUserState();
            else
                BeginSignPhase();
        }
        else if (_phase == Phase.NewUser)
        {
            // 1051 GameSelector.cpp 801-806: SELECTOR_NEW_USER waits until DIALOG_CREATEUSER is
            // gone, then plays anim_sign and enters SHOW_SIGN -> IDLE.
            if (_firstRunProfileReady && !HasOpenDialog())
                BeginSignPhase();
        }
        else if (_phase == Phase.Sign && _menu.IsFinished)
        {
            _phase = Phase.Idle;
            if (_levelLabel != null)
                _levelLabel.Visible = true;
            if (_levelDigits != null)
                _levelDigits.Visible = true;
            StartupFrameCapture.Mark("idle");
            LogEvent("selector_idle");
            _idleElapsed = 0f;
        }
        else if (_phase == Phase.Starting)
        {
            UpdateStartAnimation((float)delta);
        }
        else if (_phase == Phase.Idle && _autoAdventure && !_autoAdventureTriggered)
        {
            _idleElapsed += (float)delta;
            if (_idleElapsed >= _autoAdventureDelay)
            {
                _autoAdventureTriggered = true;
                LogEvent("auto_adventure_press");
                OnAdventurePressed();
            }
        }

        UpdateTrophy(delta);
        QueueRedraw();
    }

    private void BeginSignPhase()
    {
        _phase = Phase.Sign;
        HideTrackedButtonsFromReanim();
        _menu.Play("anim_sign", loop: false, speed: MenuAnimFps / ReanimFps);
        _background.Play("anim_sign", loop: false, speed: MenuAnimFps / ReanimFps);
        if (_lockedPreview != null)
            _lockedPreview.Visible = false;
        if (!_menuButtonsCreated)
        {
            CreateMenuButtons();
            _menuButtonsCreated = true;
        }
        else
        {
            // v1.1.7: SELECTOR_NEW_USER already created the stone buttons right after
            // anim_open (1051 GameSelector.cpp 744-767); anim_sign only raises the sign.
            EnsureLabelButtons();
            SetLabelButtonsInteractive(true);
        }
        if (_profileName != null)
        {
            _profileName.Visible = true;
            UpdateProfileNamePosition();
        }
        if (_welcome != null)
        {
            _welcome.Visible = true;
            UpdateProfileNamePosition();
        }
        StartupFrameCapture.Mark("sign");
        LogEvent("selector_open_done_sign");
    }

    /// <summary>
    /// Rest-pose matrix of the upper wood sign: the last frame of anim_sign.
    /// Original GameSelector sets mFrameBasePose to that frame, so the original
    /// GetAttachmentOverlayMatrix("woodsign1") is current * rest^-1: identity at rest and
    /// the sign's live translation/scale delta while it drops in and settles.
    /// </summary>
    private Transform2D ProfileNameSignRestTransform()
    {
        var definition = _menu.Definition;
        var track = definition?.FindTrack(ProfileNameSignTrack);
        if (definition == null || track == null || track.Frames.Length == 0)
            return Transform2D.Identity;
        var animation = definition.FindAnimation(ProfileNameSignAnimation);
        var frameIndex = animation?.EndFrame ?? _menu.CurrentGlobalFrame;
        var frame = track.Frames[Mathf.Clamp(frameIndex, 0, track.Frames.Length - 1)];
        return ReanimPlayer.BuildMatrix(frame.X, frame.Y, frame.Kx, frame.Ky, frame.Sx, frame.Sy);
    }

    private void UpdateProfileNamePosition()
    {
        // Upper board is SelectorScreen_WoodSign1 (the welcome sign), not WoodSign2.
        // SelectorForeground has already advanced this frame (see BuildMenuReanim).
        var sign = _menu.GetTrackTransform(ProfileNameSignTrack);
        if (_profileName != null && _profileName.Visible && _profileName.Font != null)
        {
            // GameSelector.cpp:579-591: FONT_BRIANNETOD16, RGB(255,245,200), no outline,
            // string = playerName + '!', x = 170.5 - int(StringWidth/2), y = 102.5, drawn as
            // PvzpDrawStringMatrix(GetAttachmentOverlayMatrix(woodsign1) * Translate(pen)).
            // The pen below is that original rest-pose offset; the overlay carries the whole
            // text with the board (font-r9 had replaced it with a fixed screen position).
            var font = _profileName.Font;
            var text = _profileName.Text;
            var scale = _profileName.TextScale;
            var measured = font.Measure(text, scale);
            var anchor = _localization?.IsChinese == true ? 161f : 170.5f;
            var pen = new Vector2(anchor - (int)(measured * 0.5f), 102.5f);
            // MenuFont.Draw positions the *ink box* top-left. Convert the original pen top-left
            // (glyph bearings included) so the visible pixels land on the original baseline.
            var bounds = font.InkBounds(text, scale);
            var restInkTopLeft = pen + new Vector2(bounds.Left, bounds.Top);
            var overlay = sign * ProfileNameSignRestTransform().AffineInverse();
            _profileName.Position = overlay * restInkTopLeft;
            // The sign only translates and scales vertically here (kx=ky=0, sx=1); the
            // original glyph quads receive the same matrix, so the name squashes with the
            // board during its settle bounce and is exactly 1:1 again at the rest pose.
            var basisX = overlay.X;
            var basisY = overlay.Y;
            _profileName.Rotation = basisX.Angle();
            _profileName.Scale = new Vector2(basisX.Length(), basisY.Length() * Mathf.Sign(basisX.Cross(basisY)));
        }
        if (_welcome != null)
            _welcome.Position = sign.Origin + new Vector2(41.5f, 72f);
    }

    private void CreateMenuButtons()
    {
        var startTexture = ReanimTexture("IMAGE_REANIM_SELECTORSCREEN_STARTADVENTURE_BUTTON1");
        var adventureTexture = ReanimTexture("IMAGE_REANIM_SELECTORSCREEN_ADVENTURE_BUTTON");
        var miniTexture = ReanimTexture("IMAGE_REANIM_SELECTORSCREEN_SURVIVAL_BUTTON");
        var puzzleTexture = ReanimTexture("IMAGE_REANIM_SELECTORSCREEN_CHALLENGES_BUTTON");
        var survivalTexture = ReanimTexture("IMAGE_REANIM_SELECTORSCREEN_VASEBREAKER_BUTTON");

        if (!IsAdvancedProfile && startTexture != null)
        {
            var start = MakeButton("StartAdventure", startTexture,
                _localization?.Texture("images/SelectorScreen_StartAdventure_Highlight.png")
                    ?? _assets.Texture("images/SelectorScreen_StartAdventure_Highlight.png"),
                _menu.GetTrackTransform("SelectorScreen_StartAdventure_button").Origin, false,
                AdventureHitPolygon, AdventureHitSize);
            start.Pressed += OnAdventurePressed;
            _buttons.Add(start);
            _adventureButton = start;
        }
        else if (IsAdvancedProfile && adventureTexture != null)
        {
            var adventure = MakeButton("Adventure", adventureTexture,
                _localization?.Texture("images/SelectorScreen_Adventure_highlight.png")
                    ?? _assets.Texture("images/SelectorScreen_Adventure_highlight.png"),
                _menu.GetTrackTransform("SelectorScreen_Adventure_button").Origin, false,
                AdventureHitPolygon, AdventureHitSize);
            adventure.Pressed += OnAdventurePressed;
            _buttons.Add(adventure);
            _adventureButton = adventure;
        }

        if (miniTexture != null)
        {
            var mini = MakeButton("MiniGames", miniTexture,
                _localization?.Texture("images/SelectorScreen_Survival_highlight.png")
                    ?? _assets.Texture("images/SelectorScreen_Survival_highlight.png"),
                _menu.GetTrackTransform("SelectorScreen_Survival_button").Origin, _minigamesLocked,
                MiniGameHitPolygon, MiniGameHitSize);
            mini.Pressed += () => { if (_minigamesLocked) ShowLocked("Mini-Games"); else OpenChallengeMenu(ChallengeMenuCatalog.PageMinigames); };
            _buttons.Add(mini);
        }
        if (puzzleTexture != null)
        {
            var puzzle = MakeButton("Puzzle", puzzleTexture,
                _localization?.Texture("images/SelectorScreen_Challenges_highlight.png")
                    ?? _assets.Texture("images/SelectorScreen_Challenges_highlight.png"),
                _menu.GetTrackTransform("SelectorScreen_Challenges_button").Origin, _puzzleLocked,
                PuzzleHitPolygon, PuzzleHitSize);
            puzzle.Pressed += () => { if (_puzzleLocked) ShowLocked("Puzzle"); else OpenChallengeMenu(ChallengeMenuCatalog.PagePuzzle); };
            _buttons.Add(puzzle);
        }
        if (survivalTexture != null)
        {
            var survival = MakeButton("Survival", survivalTexture,
                _localization?.Texture("images/SelectorScreen_vasebreaker_highlight.png")
                    ?? _assets.Texture("images/SelectorScreen_vasebreaker_highlight.png"),
                _menu.GetTrackTransform("SelectorScreen_ZenGarden_button").Origin, _survivalLocked,
                SurvivalHitPolygon, SurvivalHitSize);
            survival.Pressed += () => { if (_survivalLocked) ShowLocked("Survival"); else OpenChallengeMenu(ChallengeMenuCatalog.PageSurvival); };
            _buttons.Add(survival);
        }

        // Labels were created in _Ready so they could ride the rising tombstone; after
        // anim_open they become interactive in the same frame the stone buttons appear.
        EnsureLabelButtons();
        SetLabelButtonsInteractive(true);
        EnsureMenuEntryButtons();
        UpdateMenuEntryButtons(0.0);

        if (_localization?.IsChinese == true && _localization.UsesCleanWelcomeSign && _font16 != null)
        {
            var welcomeText = _localization.Get("MENU_WELCOME_BACK");
            var measured = _font16.Measure(welcomeText, 1f);
            var welcomeScale = measured > 200f ? Math.Max(0.6f, 200f / measured) : 1f;
            _welcome = new MenuText
            {
                Name = "WelcomeText",
                Font = _font16,
                Text = welcomeText,
                TextScale = welcomeScale,
                Fill = new Color(0.33f, 0.66f, 0.10f),
                Outline = new Color(0.06f, 0.10f, 0.03f),
                OutlinePixels = 1,
                Alignment = HorizontalAlignment.Center,
                Position = new Vector2(64f, 64f),
                Size = new Vector2(210f, 24f),
                Visible = false,
                ZIndex = 50,
            };
            AddChild(_welcome);
        }

        // GameSelector.cpp:579-591 — player name + '!' in FONT_BRIANNETOD16, RGB(255,245,200),
        // scale 1:1 and no outline. (The old 1.2x centred/outlined label was neither face nor size.)
        _profileName = new MenuText
        {
            Name = "ProfileName",
            Font = _assets.Font("BrianneTod16") ?? _font16,
            Text = _playerName + "!",
            TextScale = 1f,
            Fill = new Color(1f, 245f / 255f, 200f / 255f),
            OutlinePixels = 0,
            Alignment = HorizontalAlignment.Left,
            Position = new Vector2(150f, 89f),
            Size = new Vector2(1f, 1f),
            Visible = false,
            ZIndex = 50,
        };
        AddChild(_profileName);

        EnsureLevelPlate();
        CreateChangeUserHotspot();
    }

    /// <summary>
    /// Options/Help/Quit bag labels. Original GameSelector::Update calls
    /// TrackButton(..., "SelectorScreen_BG_Right", 494/434, 576/458, 644/469) every frame;
    /// the label art and hit rectangles therefore follow the live tombstone transform.
    /// GameSelector::Draw also paints the three label images during SELECTOR_OPEN before
    /// the buttons become mouse-visible, so they exist from _Ready and only become
    /// interactive when the opening animation hands over to the real menu buttons.
    /// </summary>
    private void EnsureLabelButtons()
    {
        if (_labelButtons.Count > 0)
            return;
        var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var options = MakeLabelButton("OptionsBag", "menu_label_options.png", "menu_label_options_hl.png",
            bgRight + OptionsBagOffset, new Vector2(81f, 54f), new Vector2(0f, 15f));
        options.Pressed += OpenOptions;
        _labelButtons.Add(options);
        _labelOffsets.Add(OptionsBagOffset);
        _labelSizes.Add(new Vector2(81f, 54f));

        var help = MakeLabelButton("HelpBag", "menu_label_help.png", "menu_label_help_hl.png",
            bgRight + HelpBagOffset, new Vector2(48f, 55f), new Vector2(0f, 30f));
        help.Pressed += OpenHelp;
        _labelButtons.Add(help);
        _labelOffsets.Add(HelpBagOffset);
        _labelSizes.Add(new Vector2(48f, 55f));

        var quit = MakeLabelButton("QuitBag", "menu_label_quit.png", "menu_label_quit_hl.png",
            bgRight + QuitBagOffset, new Vector2(57f, 37f), new Vector2(5f, 5f));
        // 1051 GameSelector_Quit -> LawnApp::ConfirmQuit (DIALOG_QUIT, green stone buttons).
        quit.Pressed += OpenQuitConfirm;
        _labelButtons.Add(quit);
        _labelOffsets.Add(QuitBagOffset);
        _labelSizes.Add(new Vector2(57f, 37f));
        if (_phase == Phase.Opening)
            SetLabelButtonsInteractive(false);
        UpdateLabelButtonPositions();
    }

    private void UpdateLabelButtonPositions()
    {
        if (_menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        for (var i = 0; i < _labelButtons.Count && i < _labelOffsets.Count && i < _labelSizes.Count; i++)
        {
            var button = _labelButtons[i];
            if (!GodotObject.IsInstanceValid(button))
                continue;
            var target = bgRight + _labelOffsets[i];
            if (button.Position != target)
                button.Position = target;
            // Control stores position/size as float offsets relative to its parent; during
            // the off-screen part of the rise (y>1000) the Position setter alone leaves a
            // sub-ULP drift in Size (53.999878). Re-assert the source Resize size only when
            // it drifted, so at rest this update is a true no-op (no needless layout churn).
            if (button.Size != _labelSizes[i])
                button.Size = _labelSizes[i];
        }
    }

    private void SetLabelButtonsInteractive(bool interactive)
    {
        foreach (var button in _labelButtons)
        {
            if (GodotObject.IsInstanceValid(button))
                button.MouseFilter = interactive ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        }
    }

    /// <summary>
    /// LEVEL x-y is the SelectorScreen_LevelNumbers art strip, not a text font.
    /// "LEVEL" and the tiny tick are already baked into the CN/EN Adventure stone.
    /// The plate exists from the first Opening frame for an Adventure-layout profile:
    /// GameSelector::DrawOverlay gates it only on !mShowStartButton/mPlayerInfo, never
    /// on SELECTOR_IDLE or the sign animation. It also moves with BG_Right (see
    /// UpdateLevelPlatePosition), instead of popping in after the tombstone lands.
    /// </summary>
    private void EnsureLevelPlate()
    {
        if (!IsAdvancedProfile || _levelDigits != null || _levelLabel != null)
            return;
        var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var levelNumbers = _localization?.Texture("images/SelectorScreen_LevelNumbers.png")
                           ?? _assets.Texture("SelectorScreen_LevelNumbers.png");
        if (levelNumbers != null && TryParseLevelPlate(_levelText, out var stage, out var sub))
        {
            _levelDigits = new MenuLevelNumbers
            {
                Name = "LevelNumbers",
                Digits = levelNumbers,
                Stage = stage,
                Sub = sub,
                Tint = Colors.White,
                Position = bgRight,
                Visible = true,
                ZIndex = 50,
            };
            AddChild(_levelDigits);
        }
        else if (_font24 != null)
        {
            // Only for non "stage-sub" command-line overrides or a missing digit strip.
            _levelLabel = new MenuText
            {
                Name = "LevelLabelFallback",
                Font = _font24,
                Text = _levelText,
                TextScale = _localization?.IsChinese == true ? 0.8f : 0.55f,
                Fill = new Color(0.98f, 0.98f, 0.95f),
                Outline = Colors.Black,
                OutlinePixels = 1,
                Position = bgRight + new Vector2(488f, 127f),
                Size = new Vector2(50f, 16f),
                Visible = true,
                ZIndex = 50,
            };
            AddChild(_levelLabel);
        }
        UpdateLevelPlatePosition();
    }

    private void UpdateLevelPlatePosition()
    {
        if (_menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        // Same live BG_Right sample the original uses for aTransArea/aTransSub: during
        // anim_open y runs 600 -> 41, so the numerals stay attached to the rising stone.
        var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        // GameSelector::DrawOverlay adds (+1,+1) while the Adventure button is held down
        // with the pointer over it (a down/hover visual nudge for the numerals only).
        var pressOffset = _adventureButton != null && GodotObject.IsInstanceValid(_adventureButton) &&
                          _adventureButton.IsPressedAndHovered
            ? Vector2.One
            : Vector2.Zero;
        if (_levelDigits != null && GodotObject.IsInstanceValid(_levelDigits))
            _levelDigits.Position = bgRight + pressOffset;
        if (_levelLabel != null && GodotObject.IsInstanceValid(_levelLabel))
            _levelLabel.Position = bgRight + pressOffset + new Vector2(488f, 127f);
    }

    private static bool TryParseLevelPlate(string text, out int stage, out int sub)
    {
        stage = 1;
        sub = 1;
        var parts = text.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
            return false;
        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var stageValue) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var subValue))
            return false;
        if (stageValue < 1 || stageValue > 6 || subValue < 1 || subValue > 10)
            return false;
        stage = stageValue;
        sub = subValue;
        return true;
    }

    private MenuButton MakeButton(string name, Texture2D normal, Texture2D? hover, Vector2 position, bool locked,
        Vector2[]? hitPolygon = null, Vector2? hitSize = null)
    {
        var button = new MenuButton
        {
            Name = name,
            Normal = normal,
            Hover = hover,
            Position = position,
            Size = hitSize ?? normal.GetSize(),
            HitPolygon = hitPolygon,
            Locked = locked,
            LockedTint = locked
                ? new Color(128f / 255f, 128f / 255f, 128f / 255f, 1f)
                : Colors.White,
            Font = _font24,
            ZIndex = 40,
        };
        button.MouseEntered += () =>
        {
            if (!button.Locked)
                PlaySound(_bleep);
        };
        button.Pressed += () => PlaySound(_grave);
        AddChild(button);
        return button;
    }

    private MenuButton MakeLabelButton(string name, string normalFile, string hoverFile, Vector2 position,
        Vector2 size, Vector2 textureOffset)
    {
        var button = new MenuButton
        {
            Name = name,
            Normal = LocalizedLabelTexture(normalFile) ?? _assets.Texture(normalFile),
            Hover = LocalizedLabelTexture(hoverFile) ?? _assets.Texture(hoverFile),
            Position = position,
            Size = size,
            TextureOffset = textureOffset,
            Font = _font12,
            ZIndex = 40,
        };
        button.MouseEntered += () => PlaySound(_bleep);
        button.Pressed += () => PlaySound(_tap);
        AddChild(button);
        return button;
    }

    private Texture2D? LocalizedLabelTexture(string baseFile)
    {
        if (_localization == null || !_localization.IsChinese)
            return null;
        var localized = baseFile switch
        {
            "menu_label_options.png" => "SelectorScreen_Options1.png",
            "menu_label_options_hl.png" => "SelectorScreen_Options2.png",
            "menu_label_help.png" => "SelectorScreen_Help1.png",
            "menu_label_help_hl.png" => "SelectorScreen_Help2.png",
            "menu_label_quit.png" => "SelectorScreen_Quit1.png",
            "menu_label_quit_hl.png" => "SelectorScreen_Quit2.png",
            _ => baseFile,
        };
        return _localization.Texture(localized);
    }

    private string SafeDisplayName(string name)
    {
        if (_localization == null)
            return name;
        if (_localization.IsChinese && _localization.Font != null && _localization.Font.Covers(name))
            return name;
        if (!_localization.IsChinese && name.All(character => character < 128))
            return name;
        GD.PushWarning($"LOCALE display name '{name}' has no usable font; showing Player");
        return "Player";
    }

    private Texture2D? ReanimTexture(string symbol) => _selector.GetTexture(symbol)?.Texture;

    private void UpdateClouds(double delta)
    {
        foreach (var cloud in _clouds)
        {
            if (!cloud.Started)
            {
                if (cloud.WaitTicks > 0f)
                    cloud.WaitTicks -= (float)delta * 100f;
                if (cloud.WaitTicks <= 0f)
                {
                    cloud.Started = true;
                    cloud.Player.Play(cloud.Animation, loop: false, speed: CloudFps / ReanimFps);
                }
            }
            else if (cloud.Player.IsFinished)
            {
                cloud.Started = false;
                cloud.WaitTicks = (float)_rng.RandiRange(2000, 4000);
            }
        }
    }

    private void UpdateGrass(double delta)
    {
        if (_grass == null)
            return;
        var bg = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        _grass.Position = bg - new Vector2(71f, 41f);
        if (!_leafStarted)
        {
            _leafCounter -= (float)delta * 100f;
            if (_leafCounter <= 0f)
            {
                _leafStarted = true;
                var rate = _rng.RandfRange(3f, 12f);
                _grass.Play("anim_grass", loop: true, speed: rate / ReanimFps);
            }
        }
    }

    private void UpdateFlowers()
    {
        var bg = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        for (var i = 0; i < _flowers.Count; i++)
        {
            _flowers[i].Position = bg - new Vector2(71f, 41f);
        }
        // Original MouseDown only starts a flower while mAnimRate <= 0; once popped the
        // held animation keeps its rate, so each of the three blooms is a one-shot click.
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (HasOpenDialog())
            return;
        // GameSelector::MouseDown is not state-gated: the blooms can also be plucked
        // while the tombstone/sign is settling, before Phase.Idle.
        if (_phase is not (Phase.Opening or Phase.Sign or Phase.Idle) ||
            @event is not InputEventMouseButton mouse ||
            mouse.ButtonIndex != MouseButton.Left || !mouse.Pressed)
            return;
        for (var i = 0; i < FlowerCenters.Length; i++)
        {
            if (_flowerPlaying[i])
                continue;
            if (mouse.Position.DistanceTo(FlowerCenters[i]) < 20f)
            {
                _flowers[i].Play("anim_flower" + (i + 1), loop: false, speed: FlowerFps / ReanimFps);
                _flowerPlaying[i] = true;
                PlaySound(_limbsPop);
                AcceptEvent();
                return;
            }
        }
    }

    private void OnAdventurePressed()
    {
        if (_phase != Phase.Idle || HasOpenDialog())
            return;
        _phase = Phase.Starting;
        if (StartupTransition.Instance != null)
            StartupTransition.Instance.PlayerName = _playerName;
        _startElapsed = 0f;
        _lastStartTick = -1;
        _evilLaughPlayed = false;
        StartupTransition.Instance?.StopMenuMusic();
        PlayMusic(_loseMusic);
        PlaySound(_dirtRise);
        foreach (var button in _buttons)
            button.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var button in _labelButtons)
            button.MouseFilter = MouseFilterEnum.Ignore;
        // StoreButton is no longer in _buttons for locked profiles; both original menu
        // entries go non-interactive with the stone buttons while Adventure starts.
        UpdateMenuEntryButtons(0.0);

        var definition = _assets.Reanim("Zombie_hand");
        if (definition != null && definition.Animations.Count > 0)
        {
            var animation = definition.Animations[0].Name;
            // GameSelector.cpp: SetClipRect(0,0,800,560) clips the hand body/fingers;
            // rock* tracks set mIgnoreClipRect=true and draw outside the clip. Use a
            // transparent fragment discard (no SubViewport, no gray rectangle) for the
            // body layer, and a separate unclipped rock-only layer above it.
            // Transparent SubViewport: original Reanim colors are untouched (no custom
            // ShaderMaterial). The 800x560 viewport clips the body/fingers at y=560;
            // TransparentBg + ClearMode.Always avoids a gray rectangle.
            _handContainer = new SubViewportContainer
            {
                Name = "ZombieHandClip",
                Position = Vector2.Zero,
                Size = new Vector2(800f, 560f),
                Stretch = true,
                MouseFilter = MouseFilterEnum.Ignore,
                ZIndex = HandBodyZIndex,
            };
            AddChild(_handContainer);
            _handViewport = new SubViewport
            {
                Name = "ZombieHandViewport",
                Size = new Vector2I(800, 560),
                TransparentBg = true,
                RenderTargetClearMode = SubViewport.ClearMode.Always,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                Disable3D = true,
            };
            _handContainer.AddChild(_handViewport);
            _hand = new ReanimPlayer
            {
                Name = "ZombieHandBody",
                Position = new Vector2(-70f, 10f),
            };
            _handViewport.AddChild(_hand);
            foreach (var track in definition.Tracks)
            {
                if (track.Name.StartsWith("rock", StringComparison.OrdinalIgnoreCase))
                    _hand.HiddenTracks.Add(track.Name);
            }
            _hand.Configure(definition, animation, loop: false, speed: 1f);

            _handRocks = new ReanimPlayer
            {
                Name = "ZombieHandRocks",
                Position = new Vector2(-70f, 10f),
                ZIndex = HandRocksZIndex,
            };
            AddChild(_handRocks);
            foreach (var track in definition.Tracks)
            {
                if (!track.Name.StartsWith("rock", StringComparison.OrdinalIgnoreCase))
                    _handRocks.HiddenTracks.Add(track.Name);
            }
            _handRocks.Configure(definition, animation, loop: false, speed: 1f);
        }
        StartupFrameCapture.Mark("adventure_start");
        LogEvent("adventure_start_animation (450 ticks; dynamic 1-0 follows)");
    }


    private void UpdateStartAnimation(float delta)
    {
        _startElapsed += delta;
        var tick = Mathf.FloorToInt(_startElapsed * 100f);
        if (tick == _lastStartTick)
            return;
        _lastStartTick = tick;
        // The original ticks mStartingGameCounter at 100 Hz, so ==125 always lands.
        // _Process only visits render-frame ticks (30 fps is 123 -> 126 and skipped
        // equality); cross the threshold and fire exactly once for every Adventure entry,
        // regardless of profile, save file, requested level or whether 1-0 follows.
        if (!_evilLaughPlayed && tick >= MenuEvilLaughTick)
        {
            _evilLaughPlayed = true;
            LogEvent($"adventure_evillaugh tick={tick}");
            PlaySound(_evilLaugh);
        }
        if (tick > MenuStartTicks)
        {
            _evilLaughPlayed = true;
            if (_adventureButton != null)
                _adventureButton.Modulate = Colors.White;
            if (_levelDigits != null && GodotObject.IsInstanceValid(_levelDigits))
            {
                _levelDigits.Tint = Colors.White;
                _levelDigits.QueueRedraw();
            }
            if (_levelLabel != null && GodotObject.IsInstanceValid(_levelLabel))
                _levelLabel.Modulate = Colors.White;
            _transitioning = true;
            StartupFrameCapture.Mark("adventure_done");
            var requestedLevelId = ResolveAdventureLevelId();
            // v1.0.28: the 5-4 Zen tutorial detour is removed with the Zen Garden entry; the
            // original adventure start always proceeds to the resolved level.
            // r141 4-4 taco: after the 450-tick start animation, a pending magic taco reward for
            // this level opens the store intro 601 first (GameSelector.cpp:775-782). Its Closed
            // callback then calls RequestBattle for the same resolved level; no immediate route.
            if (TryOpenMagicTacoStoreIntro(requestedLevelId))
            {
                LogEvent($"adventure_start_done -> magic_taco_store_intro level={requestedLevelId}");
                _phase = Phase.Idle;
                return;
            }
            LogEvent($"adventure_start_done -> RequestBattle({requestedLevelId}); dynamic 1-0 overlay");
            if (StartupTransition.Instance != null)
                StartupTransition.Instance.RequestBattle(requestedLevelId);
            else
                GD.PrintErr("STARTUP selector: StartupTransition autoload missing");
            _phase = Phase.Idle;
            return;
        }
        // GameSelector.cpp: mStartingGameCounter % 20 < 10, updated at 100 Hz.
        // 0.1 s dark / 0.1 s white (5 Hz); only Adventure flashes.
        {
            var dark = tick % 20 < 10;
            var tint = dark ? new Color(80f / 255f, 80f / 255f, 80f / 255f) : Colors.White;
            if (_adventureButton != null)
                _adventureButton.Modulate = tint;
            // GameSelector::DrawOverlay colorizes the level cels with the Adventure
            // button's mBkg color, so the progress plate flashes in step with the stone.
            if (_levelDigits != null && GodotObject.IsInstanceValid(_levelDigits))
            {
                _levelDigits.Tint = tint;
                _levelDigits.QueueRedraw();
            }
            if (_levelLabel != null && GodotObject.IsInstanceValid(_levelLabel))
                _levelLabel.Modulate = tint;
        }
    }

    /// <summary>
    /// R166: original GameSelector::ButtonDepress locked branches (1180-1196) show the modal
    /// LawnMessageBox(DIALOG_MESSAGE, [MODE_LOCKED], [MINIGAME/PUZZLE/SURVIVAL_LOCKED_MESSAGE],
    /// [DIALOG_BUTTON_OK], "", BUTTONS_FOOTER) and return. No toast; the button's own Pressed
    /// handler already played the single SOUND_GRAVEBUTTON (ButtonPress 1058-1070); the dialog's
    /// OK press plays the same grave button, never MenuAudio.PlayClick.
    /// </summary>
    private void ShowLocked(string mode)
    {
        var kind = mode switch
        {
            "Mini-Games" or "MiniGames" or "minigames" or "Minigames" => ModeUnlockKind.Minigames,
            "Puzzle" or "puzzle" => ModeUnlockKind.Puzzle,
            "Survival" or "survival" => ModeUnlockKind.Survival,
            _ => ModeUnlockKind.None,
        };
        if (kind == ModeUnlockKind.None) return;
        if (IsLockedDialogOpen() || IsChallengeMenuOpen() || _transitioning) return;
        var dialog = new ModeLockedDialog
        {
            Name = "ModeLockedDialog",
            Assets = _assets,
            Localization = _localization,
            Mode = kind,
            PlayGraveButton = () => PlaySound(_grave),
        };
        dialog.Closed = () =>
        {
            _modeLockedDialog = null;
            UpdateChangeUserHotspot();
            UpdateChangeUserVisual();
            QueueRedraw();
        };
        AddChild(dialog);
        _modeLockedDialog = dialog;
        MoveChild(dialog, GetChildCount() - 1);
        UpdateChangeUserHotspot();
        GD.Print($"STARTUP selector locked mode dialog: {mode} kind={kind}");
    }

    public bool IsLockedDialogOpen() =>
        _modeLockedDialog != null && GodotObject.IsInstanceValid(_modeLockedDialog) && _modeLockedDialog.IsOpen;

    public ModeLockedDialog? ActiveLockedDialog => IsLockedDialogOpen() ? _modeLockedDialog : null;

    private void OpenOptions()
    {
        if (IsMoreSettingsOpen())
            return;
        if (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay))
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        var menuAssets = _assets.MenuLayer;
        if (menuAssets == null)
        {
            GD.PrintErr("STARTUP selector: menu asset layer missing");
            return;
        }
        var overlay = new OptionsOverlay
        {
            Name = "OptionsOverlay",
            Assets = menuAssets,
            Localization = _localization,
        };
        overlay.Closed = () => _options = null;
        // r106: the normal More Settings page is reached from the stone button inside Options
        // (not a standalone menu button). Back/Escape from the page returns to Options.
        overlay.MoreSettingsRequested = () => OpenMoreSettingsPage(returnToOptions: true);
        AddChild(overlay);
        _options = overlay;
    }

    /// <summary>
    /// GameSelector Help button: KillGameSelector + ShowAwardScreen(AWARD_HELP_ZOMBIENOTE).
    /// The selector stays underneath while the generic note overlay supplies the full
    /// original page (background1, ZombieNote paper, localized help ink, Main Menu button,
    /// 180-tick black fade). Closing returns to the same selector state.
    /// </summary>
    private void OpenHelp()
    {
        if (_phase is not (Phase.Sign or Phase.Idle) || _transitioning || HasOpenDialog())
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        var menuAssets = _assets.MenuLayer;
        if (menuAssets == null)
        {
            GD.PrintErr("STARTUP selector: menu asset layer missing");
            return;
        }
        var overlay = new HelpNoteOverlay
        {
            Name = "HelpNoteOverlay",
            Assets = menuAssets,
            Localization = _localization,
            PlayCue = cue =>
            {
                if (cue == "tap") PlaySound(_tap);
            },
        };
        overlay.Closed = () =>
        {
            _helpOverlay = null;
            // The paper-note ctor stops all music; returning to the selector restores the
            // title theme (GameSelector ctor MakeSureMusicIsPlaying).
            StartupTransition.Instance?.EnsureMenuMusic(_assets.Sound("menu_bgm.ogg"));
            UpdateChangeUserHotspot();
            LogEvent("help_closed");
        };
        AddChild(overlay);
        _helpOverlay = overlay;
        StartupTransition.Instance?.StopMenuMusic();
        PlaySound(_paper);
        UpdateChangeUserHotspot();
        LogEvent("help_open");
    }

    // ------------------------------------------------------------------ change user / save management (source-r14)

    private void RegisterChangeUserPressTexture()
    {
        if (_pressSymbolRegistered)
            return;
        _pressSymbolRegistered = true;
        Texture2D? press = null;
        if (_localization?.IsChinese == true && _localization.SelectorScreen != null)
            press = _localization.Texture("SelectorScreen_WoodSign2_press.png");
        press ??= _assets.Texture("images/SelectorScreen_WoodSign2_press.png");
        if (press == null)
        {
            GD.PushWarning("STARTUP selector: woodsign2 press texture missing");
            return;
        }
        RegisterSelectorTexture(ChangeUserPressSymbol, press, "localized woodsign2 press");
        GD.Print($"STARTUP selector change-user press texture={press.GetWidth()}x{press.GetHeight()} symbol={ChangeUserPressSymbol}");
    }

    /// <summary>r105: every dynamically registered original/localized symbol (change-user press,
    /// almanac/key shadow) must exist on both the original and the S1 wide variant so a runtime
    /// 4:3 <-> 16:9 switch never loses a localized texture.</summary>
    private void RegisterSelectorTexture(string symbol, Texture2D texture, string source)
    {
        var info = new ReanimTextureInfo(texture, 1, 1, source);
        _originalSelector?.SetTexture(symbol, info);
        _wideSelector?.SetTexture(symbol, info);
        _selector?.SetTexture(symbol, info);
    }

    private void CreateChangeUserHotspot()
    {
        _changeUserPressShown = false;
        if (_menu == null || !_menu.HasTrack("woodsign2"))
        {
            GD.PushWarning("STARTUP selector: woodsign2 track missing; change-user hotspot not created");
            return;
        }
        var hotspot = new WoodSignHotspot
        {
            Name = "ChangeUserHotspot",
            Position = ChangeUserHotspotPosition(),
            Size = new Vector2(250f, 30f),
            ZIndex = 45,
        };
        hotspot.Pressed += OnChangeUserPressed;
        hotspot.VisualChanged += UpdateChangeUserVisual;
        AddChild(hotspot);
        _changeUserHotspot = hotspot;
        hotspot.SetInteractive(false);
    }

    private Vector2 ChangeUserHotspotPosition()
    {
        if (_menu == null || !_menu.HasTrack("woodsign2"))
            return Vector2.Zero;
        // GameSelector.cpp:928 TrackButton(mChangeUserButton, "woodsign2", 24, 10).
        var origin = _menu.GetTrackTransform("woodsign2").Origin;
        return new Vector2(Mathf.FloorToInt(origin.X + 24f), Mathf.FloorToInt(origin.Y + 10f));
    }

    private void UpdateChangeUserHotspot()
    {
        if (_changeUserHotspot == null || !GodotObject.IsInstanceValid(_changeUserHotspot))
            return;
        var active = _phase == Phase.Idle && !HasOpenDialog() && !_transitioning;
        if (!active)
        {
            _changeUserHotspot.SetInteractive(false);
            UpdateChangeUserVisual();
            return;
        }
        _changeUserHotspot.Position = ChangeUserHotspotPosition();
        _changeUserHotspot.SetInteractive(true);
        UpdateChangeUserVisual();
    }

    private void UpdateChangeUserVisual()
    {
        if (_menu == null || !GodotObject.IsInstanceValid(_menu) || !_menu.HasTrack("woodsign2"))
            return;
        var pressed = _phase == Phase.Idle && !HasOpenDialog() && !_transitioning &&
                      _changeUserHotspot != null && GodotObject.IsInstanceValid(_changeUserHotspot) &&
                      _changeUserHotspot.PressedVisual;
        if (pressed == _changeUserPressShown)
            return;
        _changeUserPressShown = pressed;
        if (pressed && _pressSymbolRegistered)
            _menu.SetTrackImageOverride("woodsign2", ChangeUserPressSymbol);
        else
            _menu.TrackImageOverrides.Remove("woodsign2");
        _menu.QueueRedraw();
    }

    private bool HasOpenDialog() =>
        (_profileDialog != null && GodotObject.IsInstanceValid(_profileDialog)) ||
        (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay)) ||
        IsLockedDialogOpen() ||
        IsChallengeMenuOpen() ||
        IsMoreSettingsOpen() ||
        IsAlmanacOverlayOpen() ||
        IsStoreOverlayOpen() ||
        IsTrophyCreditsOpen() ||
        IsLawnConfirmOpen();

    /// <summary>R165: the ChallengeScreen-style select page currently covering the selector.</summary>
    public bool IsChallengeMenuOpen() =>
        _challengeMenu != null && GodotObject.IsInstanceValid(_challengeMenu) && _challengeMenu.IsOpen;

    public ChallengeMenuScreen? ActiveChallengeMenu => IsChallengeMenuOpen() ? _challengeMenu : null;

    /// <summary>
    /// R165: Mini-Games / Puzzle / Survival stone buttons open the original ChallengeScreen page
    /// as a full 800x600 overlay above the selector (the original hides the selector while the
    /// challenge screen is up). Back/Escape frees the overlay and returns to the same selector.
    /// </summary>
    private void OpenChallengeMenu(string page)
    {
        if (IsChallengeMenuOpen() || _phase == Phase.Error || _transitioning)
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options)) return;
        if (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay)) return;
        if (_profileDialog != null && GodotObject.IsInstanceValid(_profileDialog)) return;
        if (IsMoreSettingsOpen() || IsAlmanacOverlayOpen() || IsStoreOverlayOpen()) return;
        var canonical = ChallengeMenuCatalog.NormalizePage(page);
        if (canonical.Length == 0)
            return;
        var overlay = new ChallengeMenuScreen
        {
            Name = "ChallengeMenuScreen",
            Assets = _assets,
            Localization = _localization,
            Profile = _userProfile,
            Page = canonical,
        };
        overlay.Closed = () =>
        {
            _challengeMenu = null;
            UpdateChangeUserHotspot();
            UpdateChangeUserVisual();
            QueueRedraw();
            LogEvent("challenge_menu_close");
        };
        AddChild(overlay);
        _challengeMenu = overlay;
        MoveChild(overlay, GetChildCount() - 1);
        UpdateChangeUserHotspot();
        LogEvent($"challenge_menu_open page={canonical}");
    }

    private void OnChangeUserPressed()
    {
        if (_phase != Phase.Idle || _transitioning || HasOpenDialog())
            return;
        PlaySound(_tap);
        OpenProfileDialog();
    }

    private void OpenProfileDialog()
    {
        if (_phase != Phase.Idle || HasOpenDialog())
            return;
        var overlay = new ProfileDialogOverlay
        {
            Name = "ProfileDialog",
            Assets = _assets,
            Localization = _localization,
            PlayCue = cue =>
            {
                switch (cue)
                {
                    case "tap": PlaySound(_tap); break;
                    case "bleep": PlaySound(_bleep); break;
                    case "grave": PlaySound(_grave); break;
                    default: PlaySound(_buttonClick); break;
                }
            },
        };
        overlay.Closed = () =>
        {
            _profileDialog = null;
            UpdateChangeUserHotspot();
            UpdateChangeUserVisual();
        };
        overlay.CurrentChanged = ApplyProfile;
        AddChild(overlay);
        _profileDialog = overlay;
        _changeUserHotspot?.ResetState();
        UpdateChangeUserVisual();
        LogEvent("profile_dialog_open");
    }

    /// <summary>GameSelector::SyncProfile: after a user switch/create/delete the plate, lock
    /// states, buttons and the remembered user all come from the selected profile.</summary>
    private void ApplyProfile(UserProfile? profile)
    {
        if (profile == null)
            return;
        _userProfile = profile;
        _playerName = SafeDisplayName(profile.Name);
        var levelOrdinal = Mathf.Clamp(profile.Level, 1, 50);
        _levelText = $"{(levelOrdinal - 1) / 10 + 1}-{(levelOrdinal - 1) % 10 + 1}";
        _levelExplicit = false;
        _modesExplicit = false;
        _profileModeExplicit = false;
        _profileMode = ProfileUsesAdvancedLayout(profile) ? "advanced" : "new";
        ApplyProfileModeLocks(profile);
        if (StartupTransition.Instance != null)
            StartupTransition.Instance.PlayerName = _playerName;
        if (_phase == Phase.Idle)
            RebuildForeground();
        OnTrophyProfileChanged();
        LogEvent($"profile_applied name={_playerName} level={_levelText} advanced={IsAdvancedProfile} modesUnlocked={_modesUnlocked}");
    }

    private string ResolveAdventureLevelId()
    {
        var ordinal = Mathf.Clamp(_userProfile?.Level ?? 1, 1, 50);
        return $"{(ordinal - 1) / 10 + 1}-{(ordinal - 1) % 10 + 1}";
    }

    private void RebuildForeground()
    {
        DestroyDynamicMenuNodes();
        CreateMenuForeground();
        // Same hand-off as BeginSignPhase: after this point the real MenuButtons own all
        // six button visuals. Without this, switching to an AdventureFinished/partially
        // unlocked profile leaves the newly-unlocked reanim tracks under the real buttons.
        HideTrackedButtonsFromReanim();
        _menu.Play("anim_sign", loop: false, speed: MenuAnimFps / ReanimFps);
        CreateMenuButtons();
        BuildToast();
        _menu.SeekFramePosition(_menu.CurrentAnimation!.FrameCount);
        _menu.Advance(1f);
        UpdateLevelPlatePosition();
        if (_lockedPreview != null)
            _lockedPreview.Visible = false;
        if (_profileName != null)
            _profileName.Visible = true;
        if (_welcome != null)
            _welcome.Visible = true;
        if (_levelDigits != null)
            _levelDigits.Visible = true;
        if (_levelLabel != null)
            _levelLabel.Visible = true;
        UpdateProfileNamePosition();
        if (_profileDialog != null && GodotObject.IsInstanceValid(_profileDialog))
            MoveChild(_profileDialog, GetChildCount() - 1);
        if (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay))
            MoveChild(_helpOverlay, GetChildCount() - 1);
        if (_options != null && GodotObject.IsInstanceValid(_options))
            MoveChild(_options, GetChildCount() - 1);
        if (IsMoreSettingsOpen())
            MoveChild(_moreSettingsPage!, GetChildCount() - 1);
        if (IsChallengeMenuOpen())
            MoveChild(_challengeMenu!, GetChildCount() - 1);
        if (IsLockedDialogOpen())
            MoveChild(_modeLockedDialog!, GetChildCount() - 1);
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        QueueRedraw();
    }

    private void DestroyDynamicMenuNodes()
    {
        void Discard(Node? node)
        {
            if (node == null || !GodotObject.IsInstanceValid(node))
                return;
            if (node.GetParent() == this)
                RemoveChild(node);
            node.QueueFree();
        }
        Discard(_menu);
        Discard(_lockedPreview);
        _menu = null!;
        _lockedPreview = null;
        var storeWasInButtons = _storeButton != null && _buttons.Contains(_storeButton);
        foreach (var button in _buttons) Discard(button);
        _buttons.Clear();
        _adventureButton = null;
        // r67-almanac: the Almanac book button is intentionally not in _buttons (r18 probe
        // counts the 7 original buttons); free it here and CreateMenuButtons recreates it.
        Discard(_almanacButton); _almanacButton = null;
        // StoreButton keeps its pre-r80 membership (only eligible profiles add it to
        // _buttons); the newly-created hidden StoreButton for locked profiles is freed here
        // too. A fresh menu always resets the four-state almanac_key_shadow decision below.
        if (!storeWasInButtons) Discard(_storeButton);
        _storeButton = null;
        _almanacShadowState = -1;
        foreach (var button in _labelButtons) Discard(button);
        _labelButtons.Clear();
        _labelOffsets.Clear();
        _labelSizes.Clear();
        Discard(_profileName); _profileName = null;
        Discard(_welcome); _welcome = null;
        Discard(_levelDigits); _levelDigits = null;
        Discard(_levelLabel); _levelLabel = null;
        Discard(_toast); _toast = null;
        Discard(_changeUserHotspot); _changeUserHotspot = null;
        // v1.0.28: the Zen Garden menu button/badges were removed entirely.
        _changeUserPressShown = false;
    }

    private void LogEvent(string message) =>
        GD.Print($"STARTUP time_ms={Time.GetTicksMsec() - _readyMsec} event={message}");

    private void PlayMusic(AudioStream? stream)
    {
        if (stream == null)
            return;
        var player = new AudioStreamPlayer { Stream = stream, Bus = new StringName("Music") };
        player.AddToGroup("startup_music");
        AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    private void PlaySound(AudioStream? stream)
    {
        if (stream == null)
            return;
        // Global SFX pool: the selector's one-shots survive the RequestBattle scene change.
        if (AudioDirector.Instance != null)
        {
            AudioDirector.Instance.PlaySfx(stream);
            return;
        }
        var player = new AudioStreamPlayer { Stream = stream, Bus = new StringName("Sfx") };
        AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    public override void _Draw()
    {
        if (_phase != Phase.Error)
            return;
        DrawRect(new Rect2(0f, 0f, 800f, 600f), Colors.Black);
        var font = GetThemeDefaultFont();
        DrawString(font, new Vector2(24f, 36f), "startup_slice validation failed", HorizontalAlignment.Left, -1, 18, Colors.White);
        var y = 64f;
        foreach (var error in _assets.Errors)
        {
            DrawString(font, new Vector2(24f, y), error, HorizontalAlignment.Left, 760f, 12, new Color(1f, 0.55f, 0.55f));
            y += 18f;
            if (y > 580f)
                break;
        }
    }

    public override void _Input(InputEvent @event)
    {
        // v1.0.26: the trophy lives in the 16:9 left overflow band, outside this Control's
        // 800x600 rect, so its click is read here (before GUI dispatch) from the raw mouse event.
        if (@event is InputEventMouseMotion motion)
        {
            TrackTrophyPointer(motion.Position);
            return;
        }
        if (@event is InputEventMouseButton mouseButton)
        {
            HandleTrophyMouseButton(mouseButton);
            return;
        }
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay))
        {
            // r113: this modal swallows every key; give the global fullscreen hotkey first
            // refusal so it still works while the AwardScreen help note is open.
            if (FullscreenHotkey.TryHandle(key))
                return;
            // AwardScreen::KeyDown: Space / Return / Escape all dismiss the help note.
            if (key.Keycode is Key.Escape or Key.Enter or Key.KpEnter or Key.Space)
                _helpOverlay.CloseFromKeyboard();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode != Key.Escape)
            return;
        if (_phase == Phase.Error)
        {
            GetTree().Quit(1);
            return;
        }
        if (HasOpenDialog())
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        OpenOptions();
        GetViewport().SetInputAsHandled();
    }
}
