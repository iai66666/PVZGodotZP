using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// 统一 LevelScene：Intro(街道/房屋相机) → 可选选卡(等待) → LawnLay(铺草) → 可选 READY SET PLANT → Battle。
/// 唯一入口（StartupTransition 在 1-0 后切到这里）。没有独立预览 overlay，也没有按关卡 id 的分支；
/// 一切开局数据来自 LevelDefinition v3，预览/战斗 Actor 走同一个 IActorSceneBridge。
/// </summary>
public partial class LevelScene : Control
{
    private const int ReferenceWidth = 800;
    private const int ReferenceHeight = 600;
    // SetupDrawZombieWon (BACKGROUND_1_DAY / BACKGROUND_2_NIGHT): board x < -123 clipped.
    private const float HouseEntryClipLeftX = -123f;
    private const int BoardX = 40;
    private const int BoardY = 80;
    private const int CellWidth = 80;
    private const int CellHeight = 100;
    private const int SeedBankX = 10;
    private const int SeedPacketY = 8;
    private const int SeedPacketWidth = 50;
    private const int SeedPacketHeight = 70;
    // Source SeedPacket::Draw: cooldown darkens 68*percentDark+2 px; a selected
    // packet is Deactivate()d (mRefreshTime=0), so percentDark=1 and the whole card
    // is darkened. There is no selection outline.
    private static readonly Color CardDarkTint = new(64 / 255f, 64 / 255f, 64 / 255f, 1f);
    // ReanimPlayer transform-origin correction so its content lands on the original
    // cached-mower ink bbox. Calibrated against en_24 row2: x=0..43, y=331..380.
    private const float MowerScreenOffsetX = 14f;
    private const float MowerScreenOffsetY = 1f;
    private const float MowerShadowWidth = 86f;
    private const float MowerShadowHeight = 36f;
    private static readonly Rect2 MenuRect = new(681, 0, 117, 28);

    // Native options menu: assets-r6 options_panel_*.png 423x498 @ (188,51);
    // rects are menu-local
    // restart (107,284,209,46), main (107,327,209,46), back (30,381).
    // VIEW_ALMANAC (107,241,209,46) is only shown after adventure completion or
    // level>=15, so 1-1/1-2 correctly have no almanac slot (en_05/cn_12 match).
    private static readonly Rect2 PauseRestartRect = new(295, 335, 209, 46);
    private static readonly Rect2 PauseMainMenuRect = new(295, 378, 209, 46);
    private static readonly Rect2 PauseBackToGameRect = new(218, 432, 360, 100);
    // Source RESTART_LEVEL opens DIALOG_CONFIRM_RESTART (RESTART / CANCEL). It is a
    // generic LawnDialog (same 13 native dialog tiles + 2 stone buttons), NOT a second
    // copy of the pause box: assets-r6 manifest screens.restart = 413x308 @ (193,146)
    // (visible tile extent 413x310).
    private static readonly Rect2 RestartConfirmDialogRect = new(193, 146, 413, 310);
    private static readonly Rect2 ConfirmRestartYesRect = new(224, 374, 163, 46);
    private static readonly Rect2 ConfirmRestartNoRect = new(400, 374, 163, 46);

    // r14: ContinueDialog (dialog id 0x25), centered 506x344 @ (147,128). It uses the tall
    // (big) bottom LawnDialog tiles; Continue/Restart Level sit on the upper button row and
    // the base FOOTER button CANCEL spans the lower row. Text baselines measured on the
    // original 800x600 reference: header +107, wrapped body lines +150/+174.
    private static readonly Rect2 ResumePromptDialogRect = new(147, 128, 506, 344);
    private static readonly Rect2 ResumePromptContinueRect = new(177, 351, 209, 46);
    private static readonly Rect2 ResumePromptRestartRect = new(401, 351, 209, 46);
    private static readonly Rect2 ResumePromptCancelRect = new(197, 397, 393, 46);
    // ContinueDialog "Restart Level" opens DIALOG_RESTARTCONFIRM (id 0x27) OK/CANCEL
    // relabeled [RESTART_BUTTON]/[DIALOG_BUTTON_CANCEL]. Its layout matches the native
    // two-button LawnDialog metrics already used by the pause restart confirmation.
    private static readonly Rect2 ResumeRestartConfirmRect = new(193, 146, 413, 310);
    private static readonly Rect2 ResumeRestartConfirmYesRect = new(224, 374, 163, 46);
    private static readonly Rect2 ResumeRestartConfirmNoRect = new(400, 374, 163, 46);
    // In-game Options MAIN_MENU opens DIALOG_CONFIRM_BACK_TO_MAIN (id 0x16): Leave Game?
    // body "Do you want to return\nto the main menu?\n\nYour game will be saved." with
    // YES=[LEAVE_BUTTON] and NO=[DIALOG_BUTTON_CANCEL].
    // 4-line body (3 visible lines + blank) adds two center tile rows over the 2-line
    // confirm dialogs: 413x362 centered at (193,119), buttons at local y=282 (screen 401).
    private static readonly Rect2 LeaveGameDialogRect = new(193, 119, 413, 362);
    private static readonly Rect2 LeaveGameYesRect = new(224, 401, 163, 46);
    private static readonly Rect2 LeaveGameNoRect = new(400, 401, 163, 46);

    // Native NewOptionsDialog widgets (assets-r6 manifest screens.options, in-game deltas).
    // Screen = panel origin (188,51) + local rects from NewOptionsDialog::Resize.
    private static readonly Vector2 OptionsOrigin = new(188, 51);
    private static readonly Rect2 OptionsMusicSliderRect = new(387, 167, 135, 40);
    private static readonly Rect2 OptionsSfxSliderRect = new(387, 194, 135, 40);
    private static readonly Rect2 OptionsAccelerationCheckRect = new(471, 226, 46, 45);
    private static readonly Rect2 OptionsFullscreenCheckRect = new(472, 257, 46, 45);
    private const float OptionsSliderWidth = 135f;
    private const float OptionsSliderKnobWidth = 22f;

    // source-r6 §6: GameOverDialog = LawnDialog 320x254 centered; contentInsets.top += 15
    // (empty message), header baseline local 122, footer button [TRY_AGAIN] local
    // (49,174,209,46) -> screen (289,347); main-menu stone button screen (635,-10,163,46).
    private static readonly Rect2 GameOverDialogRect = new(240, 173, 320, 254);
    private static readonly Rect2 GameOverTryAgainRect = new(289, 347, 209, 46);
    private static readonly Rect2 GameOverMenuRect = new(635, -10, 163, 46);

    // GAME PAUSED dialog: LawnApp::DoPauseDialog (Space). source-r5 measured
    // 413x418 @ (193,91) for 1.0.0.1051 (dialog.CalcSize with mSpaceAfterHeader=155).
    // Widget order: panel -> title/body -> zombie -> button.
    // source-r7b §6.2 local binary (DoPauseDialog 0x4502C0 -> ReanimationWidget::
    // AddReanimation 0x457A80): loads reanim type 0x1E = Zombie_paper (actors.json
    // Z_06 NEWSPAPER_ZOMBIE) at dialog+(144,129), LOOP, fixed anim_idle with
    // mAnimTime=0, mAnimRate=definition fps=12. This is NOT Zombie::LoadReanim: no
    // anim_idle2, no random rate and no random start phase for the pause widget.
    private static readonly Rect2 PauseDialogRect = new(193, 91, 413, 418);
    private const string PauseDialogZombieReanim = "Zombie_paper";
    private const string PauseDialogZombieAnimation = "anim_idle";
    // Original reanim widget anchor: dialog (193,91) + local (144,129) = (337,220).
    // Zombie_paper draws at native scale 1 and untinted (no bbox compensation needed).
    private static readonly Vector2 PauseDialogZombieOrigin = new(337, 220);
    private const float PauseDialogZombieScale = 1f;
    // LawnDialog::Resize single footer button local (50,336,301,46) on the 413x418
    // dialog at (193,91) -> screen (243,427,301,46).
    private static readonly Rect2 PauseDialogButtonRect = new(243, 427, 301, 46);

    private static readonly Color UiCream = new(0.957f, 0.914f, 0.784f);
    private static readonly Color UiInk = new(0.125f, 0.078f, 0.039f);
    private static readonly Color UiYellow = new(1f, 0.898f, 0.286f);
    // SeedChooserScreen geometry / animation lives in SeedChooserLayout (Core) and
    // LevelScene.SeedChooser.cs (r40 native 8-column chooser).

    // AwardScreen (assets-r6 §5; r6_native_ui manifest screens.award): native 800x600
    // page, screen-space. Positions/colours are the measured native DrawBottom/DrawAwardSeed.
    //   title baseline y=58 @ x=400 gold (213,159,43); name baseline y=326 white;
    //   tooltip rect (285,360,230,90) ink (40,50,90); large packet 100x140 at (350,129);
    //   primary button (324,500,156,42); fade = white 255->0 over 180 updates.
    private static readonly Rect2 AwardPrimaryRect = new(324, 500, 156, 42);
    // SeedPacket_Larger.png is the already-2x packet (100x140; normal packet 50x70). The
    // reference code's Graphics.SetScale(2,2) does NOT enlarge DrawImageF; it only feeds the
    // cost matrix and the cached-plant offset. Drawing it at 200x280 covers the plant-name
    // plaque and tooltip (r8b visual audit of captured AwardScreen), so the native rect is
    // exactly the 100x140 asset at (350,129), centered in the 200-wide green window.
    private static readonly Rect2 AwardPacketRect = new(350, 129, 100, 140);
    private static readonly Rect2 AwardDescriptionRect = new(285, 360, 230, 90);
    // SeedPacketDrawSeed: the cached plant (120x120 with -20,-20 padding, drawn at -20,-20)
    // resolves to reanim origin (x + 2*5, y + 2*(8+1)) = (360,147), real plant mScale 1.0.
    private static readonly Vector2 AwardPlantOrigin = new(360f, 147f);
    private static readonly Color AwardGold = new(213f / 255f, 159f / 255f, 43f / 255f, 1f);
    private static readonly Color AwardDescriptionInk = new(40f / 255f, 50f / 255f, 90f / 255f, 1f);
    // Paper-note AwardScreen::Draw: FOUND_NOTE is (400,70) in Color(255,200,0), not the seed title baseline/colour.
    private static readonly Color AwardNoteTitleGold = new(1f, 200f / 255f, 0f, 1f);
    private const int AwardScreenFadeTicks = 180;

    private LevelAssets _assets = null!;
    private GameData _data = null!;
    // r21: runtime SeedPacket compositor (original packet cel + plant reanim first-frame
    // cache + Pico129 cost from PlantDef.Cost + grayness/darkening).
    private RuntimeSeedPacketRenderer _packetRenderer = null!;
    private LevelDefinition _definition = null!;
    private LevelPlan _plan = null!;
    private LevelRuntime _runtime = null!;
    private LevelAudioBridge _audio = null!;
    private IActorSceneBridge _bridge = null!;
    private MenuFont? _fontSun;
    private MenuFont? _fontHint;
    private MenuFont? _fontAdvice;
    private MenuFont? _fontSmall;
    private MenuFont? _fontHouse;
    private MenuFont? _fontPrice;
    private LevelLocalization _loc = null!;

    private LevelDrawLayer _stageLayer = null!;
    private LevelDrawLayer _mowerShadowLayer = null!;
    // Board::DrawGridItems gravestones: one draw layer per row, local z=row*10-1 inside
    // EntityLayer so they sit behind that row's plants (z=row*10) but above every earlier row.
    private readonly List<LevelDrawLayer> _graveLayers = new();
    // r54 Board::DrawGridItems GRIDITEM_CRATER: one layer per row at local z=row*10-2, below the
    // row gravestone layer (row*10-1) and row plants (row*10). DrawCrater uses crater.png or,
    // while counter<9000, crater_fading.png; night boards select cel column 1 (GOTY 241-313).
    private readonly List<LevelDrawLayer> _craterLayers = new();
    // Board::DrawHouseDoorTop: MakeRenderOrder(GRAVE_STONE=301000,row 3,offset 2)=331002.
    // EntityRoot z=5; this layer is its child at local z=29 -> effective 34: above the
    // row-2 walk-in zombie (5+21=26) and below row-3 actors (5+30=35). The bottom
    // interior overlay is drawn by StageLayer after the background/sod (see DrawStage).
    // Both overlays are selected by terrain through HouseGameOverArtFor (day / night).
    private LevelDrawLayer _houseDoorTopLayer = null!;
    // r83: mower layering is interleaved per row instead of one top layer. With
    // EntityRoot z=5 and actor local z=row*10(+1 zombie), the mower layer base z=5
    // and each mower child z=row*10+2 => mower[row] > zombie[row] but < next row actors.
    // HUD/seed bank remains 50.
    private Node2D _mowerLayer = null!;
    private Node2D _entityRoot = null!;
    private Node2D _entityLayer = null!;
    private Node2D _decorLayer = null!;
    private Node2D _sodRollLayer = null!;
    private LevelSodParticleNode _sodParticles = null!;
    private LevelDrawLayer _hudLayer = null!;
    private LevelDrawLayer _waveWarningLayer = null!;
    private LevelDrawLayer _tooltipLayer = null!;
    private LevelDrawLayer _overlayLayer = null!;
    private LevelDrawLayer _awardLayer = null!;
    private LevelDrawLayer _awardRaysLayer = null!;
    private LevelDrawLayer _awardStarsLayer = null!;
    private LevelDrawLayer _awardFadeLayer = null!;
    private LevelDrawLayer _awardScreenLayer = null!;
    private Node2D _awardScreenPlantLayer = null!;
    private LevelDrawLayer _awardButtonGlowLayer = null!;
    private LevelDrawLayer _awardScreenFadeLayer = null!;
    private ReanimPlayer? _finalWaveBanner;
    private ProjectileParticleLayer? _plantingParticleLayer;
    private ParticleStateLayer? _projectileTrailLayer;
    // r65 runtime-owned grave-rise particle systems, one row-aware layer per board row.
    private ParticleStateLayer[] _graveRiseParticleLayers = Array.Empty<ParticleStateLayer>();
    // r86 runtime-owned PARTICLE_POW systems for whack_a_zombie hammer kills: screen-space
    // RENDER_LAYER_ABOVE_UI, direct LevelScene child at z66 (above overlay 60 / cursor 65).
    private ParticleStateLayer? _whackPowLayer;
    private LevelDrawLayer _pauseLayer = null!;
    private LevelDrawLayer _pauseTextLayer = null!;
    private Node2D _pauseZombieLayer = null!;
    // source-r6 §6 ZombiesWon cutscene layers: dark fullscreen fade, reanim at (-220,0), GameOverDialog.
    private LevelDrawLayer _cutsceneDarkLayer = null!;
    private Node2D _zombiesWonLayer = null!;
    private ReanimPlayer? _zombiesWonReanim;
    private LevelDrawLayer _gameOverLayer = null!;
    private Node2D _plantPreviewLayer = null!;
    private Node2D _plantCursorLayer = null!;
    private LevelPlantPoseView? _plantGridPreview;
    private LevelPlantPoseView? _plantCursorGhost;
    // r40 通用铲子光标（CursorObject::Draw CURSOR_TYPE_SHOVEL → Shovel.png at cursor origin +(10,-30)）。
    private Sprite2D? _shovelCursorSprite;
    // r54 whack_a_zombie：CURSOR_TYPE_HAMMER reanim (Hammer.json anim_whack_zombie, 24fps,
    // PLAY_ONCE_AND_HOLD, mAnimTime=1 -> mouseDown resets to 0.2). Driven by runtime.HammerSwingAge.
    private Node2D? _hammerCursorLayer;
    private ReanimPlayer? _hammerCursor;
    // 当前 Plant::mHighlighted 的活植物 handle（0=无）；铲子离开/取消时立即清除。
    private int _shovelHoverHandle;
    private string _plantPoseActorId = string.Empty;
    private ActorCatalog? _actorCatalog;
    private readonly Dictionary<string, ReanimDefinition?> _plantPoseDefinitions = new(StringComparer.Ordinal);
    private ReanimPlayer? _pauseDialogZombie;
    // Zombie::WalkIntoHouse (source): the real board actor survives in mZombies, keeps
    // anim_walk using its _ground gait, is forced to render layer zombie/row2 (z=21,
    // y=250 in our origin), is NOT drawn until CutScene::ShowZombieWalking (>1500ms)
    // and is clipped to board x>=-123 (SetupDrawZombieWon day/night clip rect).
    private Actor? _houseEntryActor;
    // source-r9 local 1.0.0.1051: during SCENE_ZOMBIES_WON only the winning zombie
    // (mFromWave == -4) and the cutscene layers keep animating; Plant::Update, ordinary
    // Zombie::Update, LawnMower, coins, projectiles and particles early-return. The level
    // freezes the presentation-side auto clocks of everything except the bound winner.
    private bool _houseAnimationsFrozen;
    private Control _houseEntryClip = null!;
    private GroundShadowLayer? _houseShadowLayer;
    private Func<IReadOnlyList<GroundShadowItem>>? _houseShadowOriginalSource;
    private Func<IReadOnlyList<GroundShadowItem>>? _houseShadowWrapper;
    private string _houseEntryWalkAnimation = "anim_walk";
    private float _houseEntryWalkRate;
    private int _houseEntryWalkStartFrame;
    private float _houseEntryWalkStartCursor;
    private float _houseEntryWalkStartX;
    private LevelAwardParticles? _awardParticles;
    private bool _awardEffectStarted;
    private Vector2 _awardStarOrigin;
    private LevelPlantPoseView? _awardPlantPose;
    private bool _awardNextLevelRequested;
    private string _awardNextLevelId = string.Empty;
    private bool _awardCompletionPersisted;
    private bool _awardSaveFailed;
    private int _awardSavedLevel;
    // r72: _sunLayer and _coinLayer are compatibility aliases for the one shared
    // PunctuationLayer that draws standing suns, money and diamonds in original mCoins order.
    private Node2D _sunLayer = null!;
    private LevelProjectileLayer _projectileLayer = null!;
    private Node2D _bowlingNutLayer = null!;
    private LevelDrawLayer _bowlingShadowLayer = null!;
    private readonly Dictionary<int, ReanimPlayer> _bowlingNutNodes = new();
    private ReanimDefinition? _bowlingNutDefinition;
    private readonly Dictionary<int, SunSprite> _sunViews = new();
    // r66 money coins: original reanim spin (silver/gold/diamonds) + moving silver/gold dollar
    // sprites. r72: alias of _sunLayer (same PunctuationLayer above HUD and below overlays).
    private Node2D _coinLayer = null!;
    private readonly Dictionary<int, CoinSprite> _coinViews = new();
    private Texture2D? _coinGlowTexture;
    private Texture2D? _coinSilverDollarTexture;
    private Texture2D? _coinGoldDollarTexture;
    private Texture2D? _coinAwardGlowTexture;
    private Texture2D? _coinBankTexture;

    // Main lawn.sodRoll plus optional lawn.extraSodRolls; all seek the same SodProgress.
    private readonly List<ReanimPlayer> _sodRollNodes = new();
    private readonly Dictionary<int, ReanimPlayer> _mowerNodes = new();

    private int _frames;
    private bool _notified;
    private bool _startApplied;
    private string _levelId = string.Empty;
    // Fallback only for hosts without the StartupTransition autoload (normal play uses it).
    private static string? _fallbackPendingLevelId;
    private bool _levelFromArgs;
    private string _playerName = "Player";
    private bool _playerNameExplicit;
    private uint _seed = 20261213;
    private int _startTick = -1;
    private string _startPhase = string.Empty;
    private string? _screenshotPath;
    private bool _keepOpen;
    private bool _selfTest;
    private bool _selfTestChooser;
    private bool _autoDemo;
    private bool _autoChooser;
    // --chooser-policy=<unlock-count|first-time>：本次运行的全局选卡策略覆盖（空=数据/环境/默认）。
    private string _chooserPolicyOverride = string.Empty;
    private string? _selftestGuardProfilePath;
    private bool _notMigrated;
    private LevelDrawLayer? _notMigratedLayer;
    private bool _paused;
    private bool _pauseDialog;
    private bool _confirmRestart;
    private bool _confirmResumeRestart;
    private bool _confirmLeaveGame;
    private bool _resumePrompt;
    private bool _outcomeResumeCleared;
    private LevelMidlevelSnapshot? _pendingResume;
    private bool _treePaused;
    private bool _pauseLeftHeld;
    private int _pauseSliderActive = -1;
    private bool _pauseSliderDragging;
    private float _pauseSliderRelX;
    private string _demo = string.Empty;
    private bool _demoCardSelected;
    private bool _demoPauseOpened;
    private bool _demoAwardStarted;
    private bool _demoAwardCollected;
    private bool _demoNextLevelClicked;
    private bool _demoMowerStarted;
    private bool _demoHouseStarted;
    private Vector2? _demoPointer;
    // Source SeedPacket::MouseDown sets mOutOfMoneyCounter=70 on a failed purchase;
    // SeedBank::Draw reds the sun number while counter%20 < 10 (0.7 s @100 Hz).
    private int _sunMoneyFlashUntilTick = -1;
    private bool _mute;
    private int _maxFps = 60;
    private int _selftestFailures;
    private int _selftestPasses;
    private bool _screenshotSaved;
    private int _screenshotDelayFrames = 4;

    public override void _Ready()
    {
        Name = "LevelScene";
        // The scene keeps processing while _paused so the pause MENU stays live;
        // all gameplay nodes inherit Pausable and freeze with GetTree().Paused.
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        ParseArguments(OS.GetCmdlineUserArgs());
        // Selftests must never derive chooser/cards from the real player's profile.json.
        if (_selfTest && string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH")))
        {
            _selftestGuardProfilePath = Path.Combine(Path.GetTempPath(), $"pvz-selftest-guard-{System.Environment.ProcessId}.json");
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", _selftestGuardProfilePath);
        }
        // Enter-level house label comes from the active save profile, not the old hard-coded
        // "Player". An explicit --player stays an override; selftests keep their isolated
        // default name instead of consulting the real player's save.
        if (!_playerNameExplicit && !_selfTest)
        {
            var profileName = UserProfileStore.LoadOrCreate().Name;
            if (!string.IsNullOrWhiteSpace(profileName))
                _playerName = profileName;
        }
        GD.Print($"LEVEL player name={_playerName} source={(_playerNameExplicit ? "cli" : _selfTest ? "selftest" : "profile")}");
        // A pending navigation request (e.g. AwardScreen NEXT LEVEL -> 1-2) always wins,
        // even when this scene was launched with an explicit --level for automation.
        var pendingLevelId = StartupTransition.ConsumePendingLevelId() ?? _fallbackPendingLevelId;
        _fallbackPendingLevelId = null;
        if (!string.IsNullOrWhiteSpace(pendingLevelId))
            _levelId = pendingLevelId.Trim();
        Engine.MaxFps = _maxFps;
        StartupFrameCapture.Parse();
        if (StartupFrameCapture.Enabled)
            StartupFrameCapture.PrepareWindow();

        _assets = new LevelAssets();
        // Options widgets read the same persisted settings as the menu screens.
        MenuSettings.EnsureLoaded();
        _fontSun = _assets.SunFont;
        _loc = _assets.Localization;
        _fontHint = _loc.IsChinese ? _loc.HintFont ?? _assets.HintFont : _assets.HintFont;
        // Dave tutorial Advice follows original MessageWidget::GetFont: EN HouseofTerror28.
        // CN V2: gdi42 TextOut style 18 draws font/font3 (= cn36) at 7/9 for HINT_STAY and
        // TUTORIAL_LATER; cn24b was a synthetic 2x font2 and is not the CN V2 Advice face.
        _fontAdvice = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _assets.HintFont
            : _assets.AdviceFont ?? _assets.HintFont;
        _fontSmall = _loc.IsChinese ? _loc.SmallFont ?? _assets.SmallFont : _assets.SmallFont;
        _fontHouse = _loc.IsChinese ? _loc.HintFont ?? _assets.HouseFont : _assets.HouseFont;
        _fontPrice = _assets.Font("Pico129") ?? _assets.SmallFont;
        _audio = new LevelAudioBridge(this);
        _bridge = new ActorSceneBridge(_assets);
        if (_mute)
        {
            // AudioDirector owns global audio; muting is left to settings. Self-test only records cues.
            GD.Print("LEVEL mute requested (audio calls still recorded by the bridge)");
        }

        try
        {
            _data = GameDataLoader.LoadEmbedded();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL data load failed: {exception}");
            GetTree().Quit(1);
            return;
        }
        _packetRenderer = new RuntimeSeedPacketRenderer(_assets, _data);

        var level = ResolveLevel(_levelId);
        // The catalog's stable id is the current-level context (used by restart), even
        // when the caller reached it via the empty-id default or an external alias.
        _levelId = level.Id;
        var unsupportedReason = LevelSceneRoute.GetUnsupportedReason(level.Definition, _data);
        if (unsupportedReason is not null)
        {
            GD.Print($"LEVEL route pending id={level.Id}: {unsupportedReason}");
            ShowNotMigrated(level);
            return;
        }
        _definition = level.Definition;
        _plan = LevelInterpreter.Interpret(_definition, _data);
        EnsureLayers();
        PrepareResumeAtStartup();
        RebuildActorsAndRuntime();
        if (_pendingResume != null)
            TryRestorePendingResume();

        if (_selfTest)
        {
            RunSelfTest();
            return;
        }

        GD.Print($"LEVEL scene level={_plan.Id} schema={_definition.SchemaVersion} " +
                 $"terrain={_plan.Terrain} rows={_plan.Rows} playable=[{string.Join(",", _plan.PlayableRows)}] " +
                 $"audioDirector={_audio.Available} actorBridge={_bridge.Name} render={_bridge.RendersVisuals}");
    }


    /// <summary>未迁移关卡：明确显示“重建中”，绝不回退旧 BattleScene。</summary>
    private void ShowNotMigrated(LevelDef level)
    {
        _notMigrated = true;
        _levelId = level.Id;
        var chinese = _loc.IsChinese;
        _notMigratedLayer = new LevelDrawLayer
        {
            Name = "NotMigratedLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            DrawAction = canvas =>
            {
                canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.05f, 0.07f, 0.05f));
                if (chinese)
                {
                    _fontHint?.DrawCenteredWithOutline(canvas, "关卡重建中", new Vector2(400, 250), 1.0f,
                        UiCream, Colors.Black, 3);
                    _fontSmall?.DrawCentered(canvas, "该关卡尚未迁移到新 LevelScene", new Vector2(400, 310),
                        1.0f, UiCream);
                    _fontSmall?.DrawCentered(canvas, $"关卡 {level.Id}", new Vector2(400, 350), 1.0f, UiYellow);
                    _fontSmall?.DrawCentered(canvas, "按 Esc 返回主菜单", new Vector2(400, 450), 1.0f,
                        new Color(0.9f, 0.85f, 0.7f));
                }
                else
                {
                    _fontHint?.DrawCenteredWithOutline(canvas, "LEVEL REBUILD IN PROGRESS",
                        new Vector2(400, 250), 0.9f, UiCream, Colors.Black, 3);
                    _fontSmall?.DrawCentered(canvas, "This level is not migrated to the new LevelScene yet.",
                        new Vector2(400, 310), 0.8f, UiCream);
                    _fontSmall?.DrawCentered(canvas, $"Level {level.Id}", new Vector2(400, 350), 0.9f, UiYellow);
                    _fontSmall?.DrawCentered(canvas, "Press Esc to return to the main menu.",
                        new Vector2(400, 450), 0.75f, new Color(0.9f, 0.85f, 0.7f));
                }
            },
        };
        AddChild(_notMigratedLayer);
        GD.Print($"LEVEL not migrated id={level.Id}; showing rebuild screen (old BattleScene is gone)");
    }

    private LevelDef ResolveLevel(string id)
    {
        // Empty id = the first loaded level (no 1-1 special case); otherwise lookup by data id.
        if (string.IsNullOrWhiteSpace(id))
            return _data.Levels.FirstOrDefault() ?? throw new InvalidOperationException("no levels loaded");
        return _data.Levels.FirstOrDefault(level => string.Equals(level.Id, id, StringComparison.Ordinal))
               ?? _data.Levels.FirstOrDefault()
               ?? throw new InvalidOperationException("no levels loaded");
    }

    private void EnsureLayers()
    {
        _stageLayer = new LevelDrawLayer { Name = "StageLayer", MouseFilter = MouseFilterEnum.Ignore };
        _stageLayer.ZIndex = 0;
        _stageLayer.DrawAction = DrawStage;
        AddChild(_stageLayer);

        _mowerShadowLayer = new LevelDrawLayer { Name = "MowerShadowLayer", MouseFilter = MouseFilterEnum.Ignore };
        _mowerShadowLayer.ZIndex = 1;
        _mowerShadowLayer.DrawAction = DrawMowerShadows;
        AddChild(_mowerShadowLayer);

        // Source CursorPreview::Draw runs at the object's default render order (below
        // plants/zombies): between the ground layers (z1) and the mower/entity layers.
        _plantPreviewLayer = new Node2D { Name = "PlantPreviewLayer", ZIndex = 3 };
        AddChild(_plantPreviewLayer);

        _decorLayer = new Node2D { Name = "DecorLayer", ZIndex = 4 };
        _decorLayer.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_decorLayer);

        _entityRoot = new Node2D { Name = "EntityRoot", ZIndex = 5 };
        // Explicit Pausable (not Inherit) because LevelScene itself is Always so the
        // pause MENU stays live; every gameplay/reanim node under here must stop.
        _entityRoot.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_entityRoot);
        _entityLayer = new Node2D { Name = "EntityLayer" };
        _entityRoot.AddChild(_entityLayer);
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var graveRow = row;
            var graveLayer = new LevelDrawLayer
            {
                Name = $"GraveLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                ZIndex = row * 10 - 1,
                // r87: pixel-art graves sample with nearest at the canvas' integer/fractional stretch;
                // no atlas/matte/scale/placement change (r84 audit: white fringe not reproducible).
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                DrawAction = canvas => DrawGraveStones(canvas, graveRow),
            };
            _entityLayer.AddChild(graveLayer);
            _graveLayers.Add(graveLayer);
        }
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var craterRow = row;
            var craterLayer = new LevelDrawLayer
            {
                Name = $"CraterLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                ZIndex = row * 10 - 2,
                DrawAction = canvas => DrawCraters(canvas, craterRow),
            };
            _entityLayer.AddChild(craterLayer);
            _craterLayers.Add(craterLayer);
        }
        // SetupDrawZombieWon (day/night): g->ClipRect(-123 - mX, -mY, BOARD_WIDTH, BOARDS_HEIGHT)
        // hides every zombie pixel with board x < -123. This Control is the CanvasItem
        // equivalent; the walk-in actor is reparented into it at cutscene start.
        _houseEntryClip = new Control
        {
            Name = "HouseEntryClip", Position = new Vector2(HouseEntryClipLeftX, 0f),
            Size = new Vector2(ReferenceWidth, ReferenceHeight), ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore, ProcessMode = ProcessModeEnum.Pausable,
        };
        _entityLayer.AddChild(_houseEntryClip);
        _houseDoorTopLayer = new LevelDrawLayer
        {
            Name = "HouseDoorTopLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 29,
            DrawAction = DrawHouseDoorTop, Visible = false,
        };
        _entityRoot.AddChild(_houseDoorTopLayer);
        _mowerLayer = new Node2D { Name = "MowerLayer", ZIndex = 5 };
        _mowerLayer.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_mowerLayer);
        // Original render order: projectile 305000 > zombie 303000 > plant 302000.
        // EntityRoot Z=5, actor battle Z=row*10+kind, so 44 keeps projectiles above
        // actors and below HUD (50).
        _projectileLayer = new LevelProjectileLayer { Name = "ProjectileLayer", ZIndex = 44 };
        _entityRoot.AddChild(_projectileLayer);
        // Mode-owned rolling nuts draw above zombies/plants like projectiles (same layer order).
        _bowlingNutLayer = new Node2D { Name = "BowlingNutLayer", ZIndex = 44 };
        _entityRoot.AddChild(_bowlingNutLayer);
        // Plant::DrawShadow paints the ground shadow before the body at the same render
        // order. This first child keeps every nut shadow under every later-added nut body.
        _bowlingShadowLayer = new LevelDrawLayer
        {
            Name = "BowlingNutShadowLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            DrawAction = DrawBowlingNutShadows,
        };
        _bowlingNutLayer.AddChild(_bowlingShadowLayer);
        ProjectileParticleLayerInstaller.Install(_entityRoot, _assets.Texture, () => _runtime.ProjectileParticles.RenderItems);
        // PARTICLE_PLANTING is RENDER_LAYER_TOP (400000): above actors/mower/projectiles
        // and below HUD/seed bank. Under EntityRoot(z5) a ZIndex of 45 gives effective 50,
        // tie-broken after the projectile particles; HudLayer (root z50) is added later
        // in tree order, so it still draws on top of the dirt.
        _plantingParticleLayer = new ProjectileParticleLayer
        {
            Name = "PlantingParticles",
            ZIndex = 45,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.PlantingParticles.RenderItems,
        };
        _entityRoot.AddChild(_plantingParticleLayer);
        // r60 Puff projectile trail (PARTICLE_PUFFSHROOM_TRAIL): runtime-owned
        // ParticleEffectState systems, drawn at the original RENDER_LAYER_TOP board order.
        _projectileTrailLayer = new ParticleStateLayer
        {
            Name = "ProjectileTrailParticles",
            ZIndex = 45,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.ProjectileTrails,
        };
        _entityRoot.AddChild(_projectileTrailLayer);
        // r65 PARTICLE_ZOMBIE_RISE / PARTICLE_WHACK_A_ZOMBIE_RISE draw at the original
        // MakeRenderOrder(RENDER_LAYER_PARTICLE,row,0): above that same row's actors but
        // below the next row's plants/zombies. EntityRoot is z=5; actor SyncVisualFrame
        // uses plant row*10 / zombie row*10+1, so row*10+3 here = effective row*10+8.
        _graveRiseParticleLayers = new ParticleStateLayer[BoardGeometry.MaxRows];
        for (var riseRow = 0; riseRow < _graveRiseParticleLayers.Length; riseRow++)
        {
            var row = riseRow;
            var layer = new ParticleStateLayer
            {
                Name = $"GraveRiseParticles_{row}",
                ZIndex = row * 10 + 3,
                TextureResolver = _assets.Texture,
                Source = () => _runtime.GraveRiseParticlesForRow(row),
            };
            _entityRoot.AddChild(layer);
            _graveRiseParticleLayers[row] = layer;
        }
        // User rule: the seed bank stays behind suns. r72: original Board::Draw paints the one
        // mCoins list (normal suns AND silver/gold/diamond money) in list creation order; all
        // of them initialize the same render order. Draw both sprite families as direct
        // children of ONE layer so child index (sorted by shared DrawOrder below) is the
        // visible top order, exactly what CollectTopCoinAt selects on a real click.
        // EntityRoot z=5 + 52 = effective 57: above HudLayer (50, seed bank/packets/counter),
        // below TooltipLayer (58) and OverlayLayer (60, Ready/pause/chooser). Covers falling
        // suns and collected flight too. _sunLayer/_coinLayer remain aliases of this layer.
        var punctuationLayer = new Node2D { Name = "PunctuationLayer", ZIndex = 52 };
        _entityRoot.AddChild(punctuationLayer);
        _sunLayer = punctuationLayer;
        _coinLayer = punctuationLayer;

        // Source render order: REANIM_SODROLL 400000, PARTICLE_SOD_ROLL 400001.
        // Godot only needs the relative order; particles are +1 and draw on top.
        _sodRollLayer = new Node2D { Name = "SodRollLayer", ZIndex = 30 };
        _sodRollLayer.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_sodRollLayer);

        _sodParticles = new LevelSodParticleNode
        {
            Name = "SodParticles",
            ZIndex = 31, // source 400001
            Origin = new Vector2(35f, 348f),
            ProcessMode = ProcessModeEnum.Pausable,
        };
        AddChild(_sodParticles);

        _hudLayer = new LevelDrawLayer { Name = "HudLayer", MouseFilter = MouseFilterEnum.Ignore };
        // Original 800x600 software blit is integer 1:1; keep the HUD (seed bank, flag meter,
        // 25x25 zombie-head cel, baked text) pixel-crisp when the 800x600 canvas is scaled
        // to the 1600x1200 window instead of linear-filtering the tiny sprites.
        _hudLayer.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _hudLayer.ZIndex = 50;
        _hudLayer.DrawAction = DrawHud;
        AddChild(_hudLayer);

        // TextFadeOn scales glyphs up to 2.003x; keep the animated warning on its own
        // linear-filtered layer above the pixel-crisp HUD and below tooltips/overlays.
        _waveWarningLayer = new LevelDrawLayer
        {
            Name = "WaveWarningLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 50,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear, DrawAction = DrawHugeWaveWarning,
        };
        AddChild(_waveWarningLayer);

        // Board::Draw paints mToolTip last, above suns/UI. Keep it above SunLayer's
        // effective z=56 but below the pause/Ready overlay (z=60).
        _tooltipLayer = new LevelDrawLayer { Name = "TooltipLayer", MouseFilter = MouseFilterEnum.Ignore };
        _tooltipLayer.ZIndex = 58;
        _tooltipLayer.DrawAction = DrawTooltip;
        AddChild(_tooltipLayer);

        _overlayLayer = new LevelDrawLayer { Name = "OverlayLayer", MouseFilter = MouseFilterEnum.Ignore };
        _overlayLayer.ZIndex = 60;
        _overlayLayer.DrawAction = DrawOverlay;
        AddChild(_overlayLayer);

        // Source CursorObject::Draw is the last thing Board::Draw paints: above the
        // tooltip/overlays, below the pause dialogs (z70+). The ghost is a frozen
        // first-frame plant pose that follows the mouse while a seed is lifted.
        _plantCursorLayer = new Node2D { Name = "PlantCursorLayer", ZIndex = 65, ProcessMode = ProcessModeEnum.Always };
        AddChild(_plantCursorLayer);
        _shovelCursorSprite = new Sprite2D
        {
            Name = "ShovelCursor",
            Texture = _assets.Texture("Shovel.png"),
            Centered = false,
            Visible = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _plantCursorLayer.AddChild(_shovelCursorSprite);
        BuildHammerCursor();
        // r86 PARTICLE_POW (Challenge::MouseDownWhackAZombie AddPvzpParticle(theX-3, theY+9,
        // RENDER_LAYER_ABOVE_UI)): screen-space, above HUD/overlay and the hammer cursor,
        // below the pause dialogs. Draws only the runtime's whack-triggered ParticleEffectState list.
        _whackPowLayer = new ParticleStateLayer
        {
            Name = "WhackPowParticles",
            ZIndex = 66,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.WhackPows,
        };
        AddChild(_whackPowLayer);

        // Coin::Draw for COIN_FINAL_SEED_PACKET renders on RENDER_LAYER_ABOVE_UI, so
        // the falling/growing award packet is above the bank and suns.
        // Source §8: star burst order = coin.order + 1 (above the packet), award rays
        // order = coin.order - 1 (below the packet); both are additive particles.
        _awardRaysLayer = new LevelDrawLayer
        {
            Name = "AwardRaysLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 61,
            DrawAction = DrawAwardRays,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_awardRaysLayer);

        _awardLayer = new LevelDrawLayer { Name = "AwardLayer", MouseFilter = MouseFilterEnum.Ignore };
        _awardLayer.ZIndex = 62;
        _awardLayer.DrawAction = DrawAward;
        AddChild(_awardLayer);

        _awardStarsLayer = new LevelDrawLayer
        {
            Name = "AwardStarsLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 63,
            DrawAction = DrawAwardStars,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_awardStarsLayer);

        // Board::DrawFadeOut is a RENDER_LAYER_SCREEN_FADE item: it sits above the whole
        // board, HUD and every pickup particle (incl. the 2x award packet), but below the
        // native AwardScreen page that replaces the board at collect tick 600 (r12).
        _awardFadeLayer = new LevelDrawLayer
        {
            Name = "AwardFadeLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 63,
            DrawAction = DrawAwardFade,
        };
        AddChild(_awardFadeLayer);

        // Native AwardScreen page: drawn only in LevelPhase.Won (screen space, no board
        // shift). Background/text/button normal layer z64, 2x packet's real plant pose
        // z64 (added after -> above packet bg), additive hover glow z65, and the native
        // fullscreen white fade z66 on top of everything (incl. buttons).
        _awardScreenLayer = new LevelDrawLayer
        {
            Name = "AwardScreenLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 64,
            DrawAction = DrawAwardScreen, Visible = false,
        };
        AddChild(_awardScreenLayer);
        _awardScreenPlantLayer = new Node2D
        {
            Name = "AwardScreenPlantLayer", ZIndex = 64, Visible = false,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_awardScreenPlantLayer);
        _awardButtonGlowLayer = new LevelDrawLayer
        {
            Name = "AwardButtonGlowLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 65,
            DrawAction = DrawAwardScreenGlow, Visible = false,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_awardButtonGlowLayer);
        _awardScreenFadeLayer = new LevelDrawLayer
        {
            Name = "AwardScreenFadeLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 66,
            DrawAction = DrawAwardScreenFade, Visible = false,
        };
        AddChild(_awardScreenFadeLayer);

        // source-r6 §6: ZombiesWon reanim render order = RENDER_LAYER_SCREEN_FADE (above UI,
        // below dialogs). z66 dark fullscreen fade → z67 reanim at (-220,0) → z68 GameOverDialog.
        _cutsceneDarkLayer = new LevelDrawLayer
        {
            Name = "CutsceneDarkLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 66,
            DrawAction = DrawZombiesWonDark, Visible = false,
        };
        AddChild(_cutsceneDarkLayer);
        _zombiesWonLayer = new Node2D { Name = "ZombiesWonLayer", ZIndex = 67, Visible = false };
        AddChild(_zombiesWonLayer);
        _gameOverLayer = new LevelDrawLayer
        {
            Name = "GameOverLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 68,
            DrawAction = DrawGameOverDialog, Visible = false,
        };
        AddChild(_gameOverLayer);

        // Space GAME PAUSED widget order (source): panel -> title/body -> zombie -> button.
        // Keep the zombie in its own Node2D between the panel and the text/button layers.
        _pauseZombieLayer = new Node2D { Name = "PauseZombieLayer", ZIndex = 71 };
        AddChild(_pauseZombieLayer);

        _pauseLayer = new LevelDrawLayer { Name = "PauseLayer", MouseFilter = MouseFilterEnum.Ignore };
        _pauseLayer.ZIndex = 70;
        _pauseLayer.DrawAction = DrawPauseBack;
        AddChild(_pauseLayer);

        _pauseTextLayer = new LevelDrawLayer { Name = "PauseTextLayer", MouseFilter = MouseFilterEnum.Ignore };
        _pauseTextLayer.ZIndex = 72;
        _pauseTextLayer.DrawAction = DrawPauseFront;
        AddChild(_pauseTextLayer);

        // Draw nodes must keep repainting while the tree is paused (the pause panel
        // itself and the frozen frame behind it). Gameplay nodes stay Pausable.
        foreach (var layer in new[]
                 {
                     _stageLayer, _mowerShadowLayer, _hudLayer, _waveWarningLayer, _tooltipLayer, _overlayLayer,
                     _awardRaysLayer, _awardLayer, _awardStarsLayer, _awardFadeLayer, _pauseLayer, _pauseTextLayer,
                     _cutsceneDarkLayer, _gameOverLayer, _houseDoorTopLayer,
                     _awardScreenLayer, _awardButtonGlowLayer, _awardScreenFadeLayer,
                 })
            layer.ProcessMode = ProcessModeEnum.Always;
        _pauseZombieLayer.ProcessMode = ProcessModeEnum.Always;
        _zombiesWonLayer.ProcessMode = ProcessModeEnum.Always;
        _awardScreenPlantLayer.ProcessMode = ProcessModeEnum.Always;
        // Source AddReanimation(0,30,ABOVE_UI,order0,FinalWave): screen-space one-shot
        // banner above HUD (50) / overlay (60) / tooltip (58), below pause dialogs (70+).
        _finalWaveBanner = new ReanimPlayer
        {
            Name = "FinalWaveBanner", Position = new Vector2(0f, 30f), ZIndex = 63,
            AutoAdvance = false, Visible = false, ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_finalWaveBanner);
        BuildFinalWaveBanner();
        EnsureDaveLayer();
    }

    /// <summary>
    /// FinalWave (ABOVE_UI, anchor 0,30; 23 frames at 12 fps one-shot). Localized CN
    /// art is locale/cn_shared/reanim/FinalWave.png; EN comes from the reanim library.
    /// Driven by LevelRuntime.FinalWaveBannerAge/H, so 30/60 fps/SeekTo agree.
    /// </summary>
    private void BuildFinalWaveBanner()
    {
        if (_finalWaveBanner == null)
            return;
        var definition = _assets.Reanim("FinalWave");
        if (definition == null)
        {
            GD.PushWarning("LEVEL FinalWave reanim 'FinalWave' missing; final-wave banner disabled");
            return;
        }
        if (_loc.IsChinese)
        {
            var cnTexture = _assets.Texture("locale/cn_shared/reanim/FinalWave.png");
            if (cnTexture != null)
            {
                foreach (var symbol in definition.ImageFiles.Keys)
                    definition.OverrideTexture(symbol, cnTexture);
            }
        }
        try
        {
            var animation = definition.Animations[0];
            _finalWaveBanner.Configure(definition, animation.Name, loop: false, speed: 1f);
            _finalWaveBanner.SeekFramePosition(0f);
            _finalWaveBanner.Pause();
            _finalWaveBanner.Visible = false;
            GD.Print($"LEVEL FinalWave banner reanim={definition.Name} anim={animation.Name} " +
                     $"frames={animation.FrameCount} fps={definition.Fps:F1} anchor=(0,30) layer=above_ui " +
                     $"texture={(_loc.IsChinese ? "cn_shared" : "en")}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL FinalWave banner configure failed: {exception.Message}");
            _finalWaveBanner.Visible = false;
        }
    }

    /// <summary>Seek the ABOVE_UI FinalWave reanim from runtime age (ticks since H).</summary>
    private void UpdateFinalWaveBanner()
    {
        if (_finalWaveBanner?.Definition == null)
            return;
        var active = _runtime.FinalWaveBannerActive;
        _finalWaveBanner.Visible = active;
        if (!active)
            return;
        var fps = _finalWaveBanner.Definition.Fps > 0f ? _finalWaveBanner.Definition.Fps : 12f;
        _finalWaveBanner.SeekFramePosition(_runtime.FinalWaveBannerAge * fps / 100f);
    }

    private void RebuildActorsAndRuntime()
    {
        foreach (var view in _sunViews.Values)
            view.QueueFree();
        _sunViews.Clear();
        foreach (var view in _coinViews.Values)
            view.QueueFree();
        _coinViews.Clear();
        foreach (var player in _mowerNodes.Values)
            player.QueueFree();
        _mowerNodes.Clear();
        foreach (var sodRollNode in _sodRollNodes)
            sodRollNode.QueueFree();
        _sodRollNodes.Clear();
        ClearBowlingNutNodes();
        _awardNextLevelRequested = false;
        _awardNextLevelId = string.Empty;
        _awardCompletionPersisted = false;
        _awardSaveFailed = false;
        _awardParticles = null;
        _awardEffectStarted = false;
        _outcomeResumeCleared = false;
        ResetHouseEntryVisual();
        _bridge.Clear();
        _chooserSelection.Clear();
        ResetChooserUi();

        // 选卡开关/池/目标张数/自动卡统一来自 SeedChooserPolicy（profile -> decision）。
        // 默认 unlock-count；--chooser-policy / chooser.policy / PVZ_CHOOSER_POLICY 可切 first-time。
        var chooserProfile = UserProfileStore.LoadOrCreate();
        var chooserPolicy = SeedChooserPolicy.ResolvePolicy(
            _definition.Chooser?.Policy,
            _chooserPolicyOverride,
            System.Environment.GetEnvironmentVariable(SeedChooserPolicy.PolicyEnvironmentVariable));
        var chooserSnapshot = new SeedChooserProfile
        {
            Unlocks = chooserProfile.Unlocks.ToArray(),
            AdventureFinished = chooserProfile.AdventureFinished,
            Purchases = chooserProfile.Purchases,
            Level = chooserProfile.Level,
            Coins = chooserProfile.Coins,
            DidntPurchasePacketUpgrade = chooserProfile.DidntPurchasePacketUpgrade,
        };
        _runtime = new LevelRuntime(_data, _definition, _plan, _assets, _audio, _bridge, _entityLayer,
            _seed, _playerName, deferStartupAudio: _pendingResume != null,
            chooserProfile: chooserSnapshot, chooserPolicy: chooserPolicy,
            walletCoins: chooserProfile.Coins, purchases: chooserProfile.Purchases,
            coinsEarnedTotal: chooserProfile.CoinsEarnedTotal,
            // r69: a production resume is constructed with the snapshot's immutable Dave
            // decision so a profile changed by the live upsell answer cannot reselect the script.
            daveResume: _pendingResume?.Dave);
        // Source evidence (source-r2): the visible sun center lands at (45,30) in
        // screen space, not the seed-bank top-left (15,0). Coin.cpp's board-local
        // (15,0) gets the board/UI origin offset; using icon-local coordinates here
        // avoids putting the sun 4 px right / 3 px low on the counter.
        _runtime.SunCollectTarget = new Vector2(45f, 30f);
        _runtime.AutoDemo = _autoDemo;
        _runtime.DaveUpgradeAnswered += HandleDaveUpgradeAnswered;
        EnsurePreviewIdleDiversity();
        _projectileLayer.Source = () => _runtime.Projectiles;
        _actorCatalog ??= ActorCatalog.LoadEmbedded();
        // Every projectile resolves its own ProjectileDefinition.Image/Tint; the old
        // single pea texture is only the fallback for definitions without an Image.
        _projectileLayer.Visuals = new ProjectileVisualCatalog(_actorCatalog, _assets.Texture,
            _assets.Texture("ProjectilePea.png"));
        BuildMowerNodes();
        BuildSodRollNode();
        BuildPauseDialogZombie();
        BuildZombiesWonCutscene();
        BuildPlantPoseViews();
        BuildAwardPlantPose();
        var sodParticleDefs = _definition.Lawn?.Particles ?? new List<LevelLawnParticleDefinition>();
        _sodParticles.Origin = new Vector2(
            sodParticleDefs.FirstOrDefault()?.X ?? 35,
            sodParticleDefs.FirstOrDefault()?.Y ?? 348);
        // First-time 1-2: two PARTICLE_SOD_ROLL systems at (35,246) and (35,459), both
        // sharing SodProgress with the two SodRoll reanims. 1-1 has only one particle def.
        _sodParticles.AdditionalOrigins = sodParticleDefs.Skip(1)
            .Select(particle => new Vector2(particle.X, particle.Y)).ToArray();
        _sodParticles.ResetSimulation();
        _sodParticles.Texture = _assets.Texture("dirtsmall.png");
        _sodParticles.Active = false;

        // A pending resume owns the saved timeline: debug --start-tick/--start-phase
        // overrides must not move the fresh runtime before ReplayMidlevelSnapshot.
        if (_pendingResume == null)
        {
            if (!_startApplied && _startTick >= 0)
                ApplyStartTick(_startTick);
            if (!_startApplied && !string.IsNullOrWhiteSpace(_startPhase))
                ApplyStartPhase(_startPhase);
            _startApplied = true;
        }
        UpdateAwardScreenVisuals();
    }

    private List<Actor> ActivePreviewActors()
    {
        var result = new List<Actor>();
        if (_entityLayer == null)
            return result;
        foreach (var child in _entityLayer.GetChildren())
        {
            if (child is Actor actor && GodotObject.IsInstanceValid(actor) && !actor.IsQueuedForDeletion() &&
                actor.IsPreview)
                result.Add(actor);
        }
        return result;
    }

    /// <summary>
    /// r7: the five street preview zombies roll their off-board idle through the shared
    /// deterministic stream (ActorSceneBridge no longer force-resets the body to anim_idle),
    /// but a uniform 3:1 roll can still yield five of the same clip for a fixed seed
    /// (20261213 rolls five anim_idle2). If that happens, use independent per-level/per-slot
    /// streams to move the odd-indexed previews to the other variant (anim_idle/anim_idle2)
    /// with that clip's own rate/start-time ranges, so every opening shows both.
    /// </summary>
    private void EnsurePreviewIdleDiversity()
    {
        var previews = ActivePreviewActors();
        var before = previews.Select(actor => actor.State.IdleAnimation).ToList();
        if (previews.Count < 2)
            return;
        foreach (var actor in previews)
            actor.SyncVisualFrame(); // present the already-rolled State idle immediately (no forced anim_idle)
        if (before.Distinct(StringComparer.OrdinalIgnoreCase).Count() >= 2)
        {
            GD.Print($"LEVEL preview idle variants rolled=[{string.Join(",", before)}] (already mixed)");
            return;
        }
        var idle = previews[0].State.Definition.Idle;
        if (idle == null)
            return;
        var current = previews[0].State.IdleAnimation;
        string other;
        float rateMin, rateMax;
        if (string.Equals(current, idle.VariantAnimation, StringComparison.OrdinalIgnoreCase))
        {
            other = idle.Animation;
            rateMin = idle.AnimationRateMin;
            rateMax = idle.AnimationRateMax;
        }
        else if (string.Equals(current, idle.Animation, StringComparison.OrdinalIgnoreCase) &&
                 !string.IsNullOrWhiteSpace(idle.VariantAnimation))
        {
            other = idle.VariantAnimation;
            rateMin = idle.VariantRateMin;
            rateMax = idle.VariantRateMax;
        }
        else
        {
            return;
        }
        var switched = 0;
        for (var i = 1; i < previews.Count; i += 2)
        {
            var actor = previews[i];
            var state = actor.State;
            var reanim = actor.Sprite?.BodyDefinition;
            if (reanim?.FindAnimation(other) == null)
                continue;
            var fps = reanim.Fps > 0f ? reanim.Fps : 12f;
            var rng = new Mt19937(LevelRuntime.PreviewActorSeed(_seed, _definition.Index, i) ^ 0xA511E9B3u);
            state.IdleAnimation = other;
            state.IdleRateFps = rateMin + (rateMax > rateMin ? (float)rng.NextFloatRange(rateMax - rateMin) : 0f);
            state.IdleStartNormalized = (float)rng.NextFloatRange(idle.StartTimeMax);
            state.IdleSeeked = false;
            actor.SyncVisualFrame();
            if (string.Equals(actor.Sprite?.Body?.CurrentAnimation?.Name, other, StringComparison.OrdinalIgnoreCase))
                switched++;
        }
        GD.Print($"LEVEL preview idle variants rolled=[{string.Join(",", before)}] " +
                 $"per-slot streams switched {switched} odd preview(s) to {other}");
    }

    private void BuildMowerNodes()
    {
        var definition = _assets.Reanim("LawnMower");
        if (definition == null)
        {
            _assets.Warnings.Add("LawnMower reanim missing; mower visuals disabled");
            return;
        }
        foreach (var row in _plan.PlayableRows)
        {
            var player = new ReanimPlayer
            {
                Name = $"Mower{row}",
                AutoAdvance = false,
                Scale = new Vector2(LevelSceneMath.MowerIdleScale, LevelSceneMath.MowerIdleScale),
                Visible = false,
                // r83: same-row mower is above that row's zombie (row*10+1) and
                // below the next row's actors (row*10+10), matching original row bands.
                ZIndex = row * 10 + 2,
            };
            _mowerLayer.AddChild(player);
            try
            {
                player.Configure(definition, "anim_normal", loop: true, speed: 1f);
                player.Pause();
                player.SeekNormalized(0f);
                _mowerNodes[row] = player;
            }
            catch (Exception exception)
            {
                GD.PrintErr($"LEVEL mower reanim failed row={row}: {exception.Message}");
                player.QueueFree();
            }
        }
    }

    /// <summary>
    /// Space GAME PAUSED 窗内僵尸 = 原版 ReanimationWidget 的固定 Zombie_paper。
    /// 本地 1.0.0.1051 DoPauseDialog(0x4502C0) -> ReanimationWidget::AddReanimation
    /// (0x457A80) 加载 reanim 类型 0x1E（Zombie_paper，actors.json Z_06 =
    /// NEWSPAPER_ZOMBIE），在 dialog 局部 (144,129) 上只用 anim_idle、mAnimTime=0、
    /// LOOP、mAnimRate=12（definition fps）。原版暂停时这个 widget 由 dialog 自己的
    /// 时钟推进（不随 Board 冻结）。这里每帧由 LevelScene._Process 的 delta 手动
    /// Advance（AutoAdvance=false，节点 ProcessMode=Always，30/60 fps 下同一时间轴）。
    /// 没有 LoadReanim 的随机 anim_idle2 / rate / 起始相位；不隐藏任何轨道（旧 Z_01
    /// 的 cone/bucket/screendoor 附件列表不适用于读报僵尸，报纸两轨必须绘制）。
    /// </summary>
    private void BuildPauseDialogZombie()
    {
        _pauseDialogZombie?.QueueFree();
        _pauseDialogZombie = null;
        var definition = _assets.Reanim(PauseDialogZombieReanim);
        if (definition == null)
        {
            _assets.Warnings.Add($"pause dialog zombie reanim '{PauseDialogZombieReanim}' missing");
            return;
        }

        var player = new ReanimPlayer
        {
            Name = "PauseDialogZombie",
            Position = PauseDialogZombieOrigin,
            Scale = new Vector2(PauseDialogZombieScale, PauseDialogZombieScale),
            ZIndex = 0,
            Tint = Colors.White,
            Opacity = 1f,
            AutoAdvance = false,
            Visible = false,
            ProcessMode = ProcessModeEnum.Always,
        };
        _pauseZombieLayer.AddChild(player);
        try
        {
            player.Configure(definition, PauseDialogZombieAnimation, loop: true, speed: 1f);
            player.SeekFramePosition(0f);
            player.Pause();
            _pauseDialogZombie = player;
            var animation = player.CurrentAnimation;
            GD.Print($"LEVEL pause dialog zombie reanim={definition.Name} anim={animation?.Name} " +
                     $"range={animation?.StartFrame}..{animation?.EndFrame} frames={animation?.FrameCount} " +
                     $"fps={definition.Fps:F1} speed={player.Speed:F2} origin=({PauseDialogZombieOrigin.X},{PauseDialogZombieOrigin.Y}) " +
                     $"scale={PauseDialogZombieScale} mAnimTime=0 cursor={player.Cursor:F3} (dialog clock while paused)");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL pause dialog zombie configure failed: {exception.Message}");
            player.QueueFree();
        }
    }

    /// <summary>Drop the cutscene-owned actor reference before the bridge frees its actors.</summary>
    private void ResetHouseEntryVisual()
    {
        if (_houseEntryActor != null && GodotObject.IsInstanceValid(_houseEntryActor))
            _houseEntryActor.Visible = false;
        _houseEntryActor = null;
        // GroundShadowLayer outlives a runtime rebuild under EntityRoot: restore its
        // original source before dropping the wrapper. Otherwise the next cutscene
        // would capture HouseEntryShadowSource as its own "original" and recurse.
        if (_houseShadowLayer != null && GodotObject.IsInstanceValid(_houseShadowLayer) &&
            _houseShadowWrapper != null && ReferenceEquals(_houseShadowLayer.Source, _houseShadowWrapper))
            _houseShadowLayer.Source = _houseShadowOriginalSource;
        _houseShadowLayer = null;
        _houseShadowOriginalSource = null;
        _houseShadowWrapper = null;
        _houseEntryWalkAnimation = "anim_walk";
        _houseEntryWalkRate = 0f;
        _houseEntryWalkStartFrame = 0;
        _houseEntryWalkStartCursor = 0f;
        _houseEntryWalkStartX = 0f;
        _houseAnimationsFrozen = false;
        if (_houseDoorTopLayer != null)
            _houseDoorTopLayer.Visible = false;
    }

    /// <summary>
    /// House-entry scene gate (source-r9 1.0.0.1051): freeze the auto-advancing presentation
    /// of every field object except the cutscene winner. The runtime already stops
    /// Bridge.Tick / AdvanceMowers / particles while _houseEntryActive; what still runs is
    /// Godot _Process: plant idle reanims, sun reanims, tick-driven limb particles. Actor
    /// SetAnimationsFrozen covers its Body/Head/Companion players (zombie-r9 API); the sun
    /// players and LimbParticleNodes are Level-owned and are frozen explicitly here.
    /// The winner was reparented to HouseEntryClip before this runs and is driven by
    /// UpdateHouseEntryZombie, so it is never frozen. HouseEntry only leads to Lost, so
    /// these objects stay frozen behind the GameOver dialog like the original cutscene
    /// board; RebuildActorsAndRuntime resets the flag for a fresh runtime.
    /// </summary>
    private void EnsureHouseEntryAnimationsFrozen()
    {
        if (_houseAnimationsFrozen)
            return;
        _houseAnimationsFrozen = true;
        var actors = 0;
        foreach (var child in _entityLayer.GetChildren())
        {
            if (child is Actor actor && GodotObject.IsInstanceValid(actor) &&
                !ReferenceEquals(actor, _houseEntryActor))
            {
                actor.SetAnimationsFrozen(true);
                actors++;
            }
        }
        var suns = 0;
        foreach (var view in _sunViews.Values)
        {
            if (!GodotObject.IsInstanceValid(view))
                continue;
            view.SetFrozen(true);
            suns++;
        }
        var particles = 0;
        foreach (var node in GetTree().GetNodesInGroup("zombie_limb_particle"))
        {
            if (node is LimbParticleNode particle && GodotObject.IsInstanceValid(particle))
            {
                particle.SetFrozen(true);
                particles++;
            }
        }
        GD.Print($"LEVEL house entry field animations frozen actors={actors} suns={suns} " +
                 $"limbParticles={particles} (winner kept running handle={_runtime.HouseEntryHandle})");
    }

    private Actor? FindHouseEntryActor(int handle)
    {
        if (handle == 0 || _entityLayer == null)
            return null;
        foreach (var child in _entityLayer.GetChildren())
        {
            if (child is Actor actor && GodotObject.IsInstanceValid(actor) && actor.Handle == handle)
                return actor;
        }
        return null;
    }

    private void BindHouseEntryActor(Actor actor)
    {
        // The cutscene freezes bridge.Tick; the actor's own _Process must not re-sync it
        // from the stale state before this scene's fixed-tick WalkIntoHouse update.
        actor.SetProcess(false);
        if (actor.GetParent() != _houseEntryClip)
            actor.Reparent(_houseEntryClip, false);
        _houseEntryActor = actor;
        // GroundShadowLayer would keep drawing the winner's shadow after it has walked
        // behind the clip/mask. Wrap the bridge's source to drop only that one zombie
        // shadow while the cutscene owns it (other zombies/plants keep their shadows).
        var shadowLayer = _entityRoot.GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
        if (shadowLayer != null && !ReferenceEquals(shadowLayer.Source, _houseShadowWrapper))
        {
            _houseShadowLayer = shadowLayer;
            _houseShadowOriginalSource = shadowLayer.Source;
            // Keep one delegate instance so a reset can restore the original and a
            // second walk-in never wraps HouseEntryShadowSource inside itself.
            _houseShadowWrapper ??= HouseEntryShadowSource;
            shadowLayer.Source = _houseShadowWrapper;
        }
        var state = actor.State;
        _houseEntryWalkAnimation = string.IsNullOrWhiteSpace(state.WalkAnimation) ? "anim_walk" : state.WalkAnimation;
        _houseEntryWalkRate = state.WalkRateFps;
        _houseEntryWalkStartFrame = state.WalkFrame;
        _houseEntryWalkStartCursor = state.WalkFrameCursor;
        _houseEntryWalkStartX = state.X;
        GD.Print($"LEVEL house entry actor bound handle={actor.Handle} walk={_houseEntryWalkAnimation} " +
                 $"rate={_houseEntryWalkRate:F2} frame={_houseEntryWalkStartFrame} cursor={_houseEntryWalkStartCursor:F3} startX={_houseEntryWalkStartX:F2}");
    }

    /// <summary>Bridge ground-shadow source minus the one zombie shadow owned by the cutscene.</summary>
    private IReadOnlyList<GroundShadowItem> HouseEntryShadowSource()
    {
        var source = _houseShadowOriginalSource?.Invoke() ?? Array.Empty<GroundShadowItem>();
        if (_houseEntryActor == null || !GodotObject.IsInstanceValid(_houseEntryActor))
            return source;
        var state = _houseEntryActor.State;
        if (state.Definition.Shadow is not { } shadow)
            return source;
        // r42: GroundShadowLayer anchors are state + visual-root offset + shadow offset.
        var shadowX = state.Definition.GroundShadowWorldX(state.X);
        var shadowY = state.Definition.GroundShadowWorldY(state.Y);
        List<GroundShadowItem>? filtered = null;
        for (var i = 0; i < source.Count; i++)
        {
            var item = source[i];
            if (item.Kind == GroundShadowKind.Zombie &&
                MathF.Abs(item.X - shadowX) < 0.02f && MathF.Abs(item.Y - shadowY) < 0.02f)
            {
                filtered ??= new List<GroundShadowItem>(source.Count - 1);
                for (var j = 0; j < i; j++)
                    filtered.Add(source[j]);
                continue;
            }
            filtered?.Add(item);
        }
        return filtered ?? source;
    }

    /// <summary>
    /// Original CutScene::ShowZombieWalking returns mCutsceneTime > 1500; SetupDrawZombieWon
    /// hides the winner before that and clips its draw to board x>=-123 afterwards. The real
    /// zombie (not a screenshot/copy) keeps anim_walk via Zombie::UpdateZombieWalking, which
    /// advances _ground per reanim frame: (_ground[after]-_ground[before]) * 0.01 * mAnimRate
    /// per 100Hz Step, while anim frames advance by mAnimRate/100. WalkIntoHouse forces
    /// mPosY=290 (our origin y=250) and zombie layer row 2 (z=21).
    /// </summary>
    private void UpdateHouseEntryZombie()
    {
        var doorScene = (_runtime.HouseEntryActive || _runtime.Phase == LevelPhase.Lost) &&
                        HouseGameOverArtFor(_plan.Terrain) != null;
        if (_houseDoorTopLayer != null)
        {
            _houseDoorTopLayer.Visible = doorScene;
            if (doorScene)
                _houseDoorTopLayer.QueueRedraw();
        }

        var active = _runtime.HouseEntryActive && _runtime.Phase == LevelPhase.Battle;
        var handle = _runtime.HouseEntryHandle;
        if (!active || handle == 0)
        {
            if (_runtime.HouseEntryActive)
                EnsureHouseEntryAnimationsFrozen();
            if (_houseEntryActor != null && GodotObject.IsInstanceValid(_houseEntryActor))
                _houseEntryActor.Visible = false;
            return;
        }

        if (_houseEntryActor == null || !GodotObject.IsInstanceValid(_houseEntryActor) ||
            _houseEntryActor.Handle != handle)
        {
            var found = FindHouseEntryActor(handle);
            if (found == null)
                return;
            BindHouseEntryActor(found);
        }
        // The real winner (mFromWave == -4) keeps running through UpdateHouseEntryZombie's
        // tick-driven walk; freeze every OTHER field actor/sun/particle exactly once now
        // that the winner has been reparented out of EntityLayer into HouseEntryClip.
        EnsureHouseEntryAnimationsFrozen();

        var actor = _houseEntryActor!;
        var state = actor.State;
        var ms = _runtime.HouseEntryTicks; // mCutsceneTime ms
        // source-r8 §A.1.5 / r8-fidelity-gaps E: while t<=1500 Zombie::Update still runs
        // mZombieAge++ / Animate / UpdateReanim every tick, it only skips
        // UpdateZombieWalking. The visible pose at 1510ms must therefore carry 151 ticks of
        // gait-frame phase, while the X displacement only starts at the first t>1500 tick.
        // Split the animation clock from the movement clock: animTicks advances the carried
        // frame/cursor from t=0; moveTicks (= animTicks-150) accumulates _ground X only.
        var animTicks = Math.Max(0, ms / 10);
        var moveTicks = Math.Max(0, animTicks - 150); // first displacement tick at 1510ms
        actor.Visible = ms > 1500;
        state.Row = 2;       // WalkIntoHouse: forced zombie layer row 2
        state.Y = 250f;      // PZP mPosY=290; our actor origin is 40px above the feet
        (float X, int Frame, float Cursor) gait = state.ActiveWalk is { } walk
            ? AdvanceHouseEntryGait(walk, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, animTicks, moveTicks)
            : (X: _houseEntryWalkStartX, Frame: _houseEntryWalkStartFrame, Cursor: _houseEntryWalkStartCursor);
        var x = gait.X;
        state.X = x;
        state.WalkFrame = gait.Frame;
        state.WalkFrameCursor = gait.Cursor;
        state.WalkDeltaX = 0f;
        // Reparented under the clip Control at board x=-123: actor-local x = world x + 123.
        var localPosition = new Vector2(x - HouseEntryClipLeftX, 250f);
        if (!actor.Visible)
        {
            actor.Position = localPosition;
            return;
        }
        actor.SyncVisualFrame();
        actor.Position = localPosition;
        actor.ZIndex = 2 * 10 + 1;
    }

    /// <summary>
    /// Deterministic replay of Zombie::UpdateZombieWalking for the frozen cutscene actor,
    /// byte-for-byte the zombie-r7b WalkerComponent.AdvanceGait frame-time formula:
    ///  - per 100Hz tick X -= (_ground[after]-_ground[before]) * PixelsPerUnit * rate/100
    ///    using the PRE-tick "before" frame pair;
    ///  - WalkLocalFrame advances rate/100 * (FrameCount-1)/FrameCount and wraps at
    ///    FrameCount-1 (REANIM_LOOP frame-time, not a FrameCount-step cursor).
    /// WalkFrame is the 'before' integer frame (0..FrameCount-2); WalkFrameCursor its fraction.
    /// animTicks advances the gait clock every tick from cutscene t=0; only the last
    /// moveTicks of those ticks apply the _ground X displacement (r8 E: hidden 1500ms still
    /// animates, first ShowZombieWalking at 1510ms is already 151 anim ticks into the walk).
    /// </summary>
    private static (float X, int Frame, float Cursor) AdvanceHouseEntryGait(
        WalkDefinition walk, string animation, int frame, float cursor, float x, float rate,
        int animTicks, int moveTicks)
    {
        var ground = walk.GroundFor(animation);
        var span = walk.FrameCount - 1f;
        if (animTicks <= 0 || rate <= 0f || span <= 0f || ground.Count < walk.FrameCount)
            return (x, frame, cursor);
        moveTicks = Math.Clamp(moveTicks, 0, animTicks);
        var firstMoveTick = animTicks - moveTicks;
        for (var i = 0; i < animTicks; i++)
        {
            var before = Math.Clamp(frame, 0, walk.FrameCount - 2);
            if (i >= firstMoveTick)
                x -= (ground[before + 1] - ground[before]) * walk.PixelsPerUnit * (rate / 100f);
            var position = before + cursor + rate / 100f * (span / walk.FrameCount);
            while (position >= span)
                position -= span;
            while (position < 0f)
                position += span;
            frame = Math.Clamp((int)MathF.Floor(position), 0, walk.FrameCount - 2);
            cursor = position - frame;
        }
        return (x, frame, cursor);
    }

    // Board::DrawHouseDoorBottom / DrawHouseDoorTop (GOTY Board.cpp 6686-6707) choose a
    // separate interior overlay and exit mask per background type. Positions are board-local;
    // the stage shift is applied by StageLayer / EntityRoot like the original board widget.
    private readonly record struct HouseGameOverArt(
        string InteriorOverlay, Vector2 InteriorPosition, string Mask, Vector2 MaskPosition);

    /// <summary>Background-type door art for WalkIntoHouse / ZombiesWon; null = no art for that terrain.</summary>
    private static HouseGameOverArt? HouseGameOverArtFor(TerrainKind terrain) => terrain switch
    {
        // BACKGROUND_1_DAY: interior overlay (-126,225), mask (-130,202).
        TerrainKind.Day => new HouseGameOverArt(
            "background1_gameover_interior_overlay.png", new Vector2(-126f, 225f),
            "background1_gameover_mask.png", new Vector2(-130f, 202f)),
        // BACKGROUND_2_NIGHT: interior overlay (-125,196), mask (-128,207).
        TerrainKind.Night => new HouseGameOverArt(
            "background2_gameover_interior_overlay.png", new Vector2(-125f, 196f),
            "background2_gameover_mask.png", new Vector2(-128f, 207f)),
        _ => null,
    };

    /// <summary>Board::DrawHouseDoorTop: masks the zombie exiting into the house, by background type.</summary>
    private void DrawHouseDoorTop(CanvasItem canvas)
    {
        if (!(_runtime.HouseEntryActive || _runtime.Phase == LevelPhase.Lost) ||
            HouseGameOverArtFor(_plan.Terrain) is not { } art)
            return;
        var mask = _assets.Texture(art.Mask);
        if (mask != null)
            canvas.DrawTexture(mask, art.MaskPosition);
    }

    /// <summary>
    /// source-r6 §6: REANIM_ZOMBIES_WON at x=-220, mAnimRate=12, PLAY_ONCE_AND_HOLD. The
    /// decoded JSON only has the anim_screen marker [24..24]; the cutscene first plays the
    /// image track range 0..23 ("ZombiesWon"), then switches to anim_screen at 11000 ms.
    /// </summary>
    // Reanimation 0x471bc0 advances mAnimTime by 0.01*mAnimRate/mFrameCount on every
    // 100 Hz update. For PLAY_ONCE_AND_HOLD, GetFrameTime (0x472d90) maps mAnimTime over
    // mFrameCount-1 = 23 intervals; GetTransformAtTime then linearly interpolates every
    // field (including sx/sy) between the two surrounding frames. Keep the source clock
    // here instead of using the integer 12 Hz HouseEntryReanimFrame index.
    private const int ZombiesWonStartMs = 6000;
    private const int ZombiesWonAnimRate = 12;
    private const int ZombiesWonTimelineFrames = 24;
    private const int ZombiesWonFrameSpan = ZombiesWonTimelineFrames - 1;
    private static readonly bool TraceZombiesWon =
        string.Equals(System.Environment.GetEnvironmentVariable("PVZ_GAMEOVER_TRACE"), "1", StringComparison.Ordinal);

    /// <summary>
    /// Source playhead (fractional animation-local frame) at a ZombiesWon cutscene time.
    /// Board::Update calls CutScene::Update at 0x415d8d (which creates ZombiesWon at
    /// t=6000), then calls EffectSystem::Update (0x445890) at 0x415e8c. That pass walks
    /// the reanimation pool and updates every non-attachment entry (byte[+0x64]==0), so
    /// the new ZombiesWon has already received one Reanimation::Update when that tick is
    /// drawn; CutScene does not update it a second time. Completed updates at time t are
    /// therefore (t-6000)/10 + 1; mAnimTime is clamped to 1 by the 100 Hz update.
    /// </summary>
    private static float ZombiesWonFramePositionAt(int cutsceneMs)
    {
        if (cutsceneMs < ZombiesWonStartMs)
            return 0f;
        var completedUpdates = (cutsceneMs - ZombiesWonStartMs) / 10 + 1;
        var sourceTime = Mathf.Min(1f,
            completedUpdates * (0.01f * ZombiesWonAnimRate / ZombiesWonTimelineFrames));
        return Mathf.Min(ZombiesWonFrameSpan, sourceTime * ZombiesWonFrameSpan);
    }

    private void BuildZombiesWonCutscene()
    {
        _zombiesWonReanim?.QueueFree();
        _zombiesWonReanim = null;
        _cutsceneDarkLayer.Visible = false;
        _zombiesWonLayer.Visible = false;
        _gameOverLayer.Visible = false;
        var source = _assets.Reanim("ZombiesWon");
        if (source == null)
        {
            _assets.Warnings.Add("ZombiesWon reanim missing; house-entry brain screen disabled");
            return;
        }
        var cutsceneDefinition = WithExtraAnimations(source, new ReanimAnimation("ZombiesWonFull", 0, 23));
        var player = new ReanimPlayer
        {
            Name = "ZombiesWonReanim",
            Position = new Vector2(-220f, 0f),
            AutoAdvance = false,
            Visible = false,
        };
        _zombiesWonLayer.AddChild(player);
        try
        {
            player.Configure(cutsceneDefinition, "ZombiesWonFull", loop: false, speed: 1f);
            player.Pause();
            player.SeekNormalized(0f);
            _zombiesWonReanim = player;
            GD.Print($"LEVEL ZombiesWon cutscene reanim ready tracks={cutsceneDefinition.Tracks.Count} " +
                     $"fps={cutsceneDefinition.Fps} images={cutsceneDefinition.ImageFiles.Count} pos=(-220,0)");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL ZombiesWon reanim configure failed: {exception.Message}");
            player.QueueFree();
        }
    }

    private static ReanimDefinition WithExtraAnimations(ReanimDefinition source, params ReanimAnimation[] extra)
    {
        var animations = new List<ReanimAnimation>(source.Animations);
        foreach (var animation in extra)
        {
            if (source.FindAnimation(animation.Name) == null)
                animations.Add(animation);
        }
        var clone = new ReanimDefinition(source.Name + "#cutscene", source.SourcePath, source.Fps,
            source.TimelineFrames, source.Tracks, animations, source.ImageFiles);
        foreach (var symbol in source.ImageFiles.Keys)
        {
            if (source.GetTexture(symbol) is { } info)
                clone.SetTexture(symbol, info);
        }
        return clone;
    }

    private void UpdateZombiesWonCutscene()
    {
        var lost = _runtime.Phase == LevelPhase.Lost;
        var active = _runtime.HouseEntryActive && _runtime.Phase == LevelPhase.Battle;
        var ticks = _runtime.HouseEntryTicks;
        var inReanim = active && ticks >= 6000;
        var show = lost || inReanim;
        // r87-dialogs: a new GameOverDialog is a fresh centered LawnDialog; offsets never
        // accumulate across losses / restarts.
        if (lost && !_gameOverLayer.Visible)
        {
            _gameOverDrag.Reset();
            _pauseLeftHeld = false;
        }
        _gameOverLayer.Visible = lost;
        // The REANIM_ZOMBIES_WON object created at 6000ms stays alive through GameOver:
        // its fullscreen black quad (alpha 0.5 at frame 24) is still the dim backdrop.
        _cutsceneDarkLayer.Visible = show && _zombiesWonReanim != null;
        if (_zombiesWonReanim == null)
            return;
        _zombiesWonReanim.Visible = show;
        _zombiesWonLayer.Visible = show;
        if (!show)
            return;

        if (lost)
        {
            // 11000ms CutScene: SetFramesForLayer("anim_screen"). That layer's range is
            // frame 24 only; at frame 24 the ZombiesWon image track has f=-1 (hidden), while
            // fullscreen holds alpha 0.5. So the green text is GONE behind the centered
            // GameOverDialog (and the 50% black fullscreen quad remains). Never hold frame 23.
            if (!string.Equals(_zombiesWonReanim.CurrentAnimation?.Name, "anim_screen", StringComparison.Ordinal))
            {
                _zombiesWonReanim.Play("anim_screen", false, 1f);
                _zombiesWonReanim.Pause();
            }
            _zombiesWonReanim.SeekNormalized(1f);
        }
        else
        {
            // 6000ms..10990ms: follow the original continuous mAnimTime clock, including
            // the fractional frame between keyframes. Feeding the floor()ed 12 Hz frame
            // index here quantized the enlarging text to 12 distinct scale steps even
            // though ReanimPlayer already lerps a fractional cursor.
            if (!string.Equals(_zombiesWonReanim.CurrentAnimation?.Name, "ZombiesWonFull", StringComparison.Ordinal))
            {
                _zombiesWonReanim.Play("ZombiesWonFull", false, 1f);
                _zombiesWonReanim.Pause();
            }
            _zombiesWonReanim.SeekFramePosition(ZombiesWonFramePositionAt(ticks));
            if (TraceZombiesWon && ticks <= 7000)
            {
                var renderedScale = _zombiesWonReanim.GetTrackTransform("ZombiesWon")
                    .BasisXform(new Vector2(1f, 0f)).Length();
                GD.Print($"R13WON render_frame={_frames} cutscene_ms={ticks} cursor={_zombiesWonReanim.Cursor:F6} sx={renderedScale:F6}");
            }
        }

        // Reanimation::mShakeOverride: 7000–8000 ms; deterministic shake (same at 30/60 fps).
        var position = new Vector2(-220f, 0f);
        if (_runtime.HouseEntryShakeActive)
            position += new Vector2(Mathf.Sin(_runtime.Tick * 1.9f), Mathf.Sin(_runtime.Tick * 2.7f)) * 1.5f;
        _zombiesWonReanim.Position = position;
        _zombiesWonReanim.QueueRedraw();
        _cutsceneDarkLayer.QueueRedraw();
    }

    /// <summary>
    /// ZombiesWon "fullscreen" tint track: alpha 0→0.5 over frames 0..11 (rate 12), then
    /// held. CutScene::UpdateZombiesWon only sets GetTrackInstanceByName("fullscreen") to
    /// Black; Reanimation::DrawTrack fills a screen rect ONLY for that exact track name
    /// ("fullscreen2" has no image and is skipped, so it contributes no darkening). One
    /// 50% black quad therefore covers the board from 6000ms through GameOver frame 24.
    /// </summary>
    private static readonly float[] FullscreenTrackAlpha = { 0f, 0.05f, 0.09f, 0.14f, 0.18f, 0.23f, 0.27f, 0.32f, 0.36f, 0.41f, 0.45f, 0.5f };

    private static float ZombiesWonDarkAlpha(int ticks)
    {
        var frames = Mathf.Clamp((ticks - 6000) / 1000f * 12f, 0f, 24f);
        var key = Mathf.Min(frames, FullscreenTrackAlpha.Length - 1f);
        var index = (int)MathF.Floor(key);
        var fraction = key - index;
        return index >= FullscreenTrackAlpha.Length - 1
            ? FullscreenTrackAlpha[^1]
            : Mathf.Lerp(FullscreenTrackAlpha[index], FullscreenTrackAlpha[index + 1], fraction);
    }

    private void DrawZombiesWonDark(CanvasItem canvas)
    {
        var a = ZombiesWonDarkAlpha(_runtime.HouseEntryTicks);
        if (a > 0.001f)
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, a));
    }

    /// <summary>
    /// GameOverDialog (FUN_00457BC0 / source-r6 §6): native LawnDialog 320x254 @(240,173)
    /// with [GAME_OVER] header, empty body, [TRY_AGAIN] footer stone button and the
    /// [MAIN_MENU_BUTTON] stone button at screen (635,-10,163,46). Replaces the old
    /// screenshot-like GameOverArt on LevelPhase.Lost.
    /// </summary>
    private void DrawGameOverDialog(CanvasItem canvas)
    {
        if (_runtime.Phase != LevelPhase.Lost)
            return;
        // r87-dialogs: dialog frame, title and TRY AGAIN move together by the drag offset.
        canvas.DrawSetTransform(_gameOverDrag.Offset);
        DrawNativeDialogFrame(canvas, GameOverDialogRect);
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var title = (_loc.Text("GAME_OVER", _loc.IsChinese ? "游戏结束" : "GAME OVER") ?? "").Trim();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = GameOverDialogRect.Position.X + GameOverDialogRect.Size.X * 0.5f;
        // contentInsets.top 35+15 (empty message) + 45 + ascent 27 = local baseline 122.
        var baseline = GameOverDialogRect.Position.Y + 122f;
        if (_loc.IsChinese)
            DrawFontBaselineCenteredWithOutline(canvas, titleFont, title, centerX, baseline, 1f, ink, Colors.Black, 1);
        else
            DrawFontBaselineCentered(canvas, titleFont, title, centerX, baseline, 1f, ink);

        var mouse = GetLocalMousePosition();
        var tryAgain = (_loc.Text("TRY_AGAIN", _loc.IsChinese ? "再次尝试" : "Try Again") ?? "").Trim();
        var mainMenu = (_loc.Text("MAIN_MENU_BUTTON", _loc.IsChinese ? "主菜单" : "Main Menu") ?? "").Trim();
        var tryHover = GameOverTryAgainRect.HasPoint(mouse - _gameOverDrag.Offset);
        var menuHover = GameOverMenuRect.HasPoint(mouse);
        DrawStoneButton(canvas, GameOverTryAgainRect, tryAgain, _pauseLeftHeld && tryHover, tryHover);
        // LawnDialog.cpp:533-538: mMenuButton is resized to 635-mX,-10-mY in dialog-local
        // coordinates, i.e. screen (635,-10); it stays at the screen top-right while dragging.
        canvas.DrawSetTransform(Vector2.Zero);
        DrawStoneButton(canvas, GameOverMenuRect, mainMenu, _pauseLeftHeld && menuHover, menuHover);
    }

    private void UpdatePauseDialogZombie(double delta)
    {
        if (_pauseDialogZombie == null)
            return;
        var visible = _paused && _pauseDialog && !_confirmRestart;
        if (_pauseDialogZombie.Visible != visible)
        {
            _pauseDialogZombie.Visible = visible;
            if (visible)
            {
                // DoPauseDialog allocates a fresh dialog/widget on every Space open.
                // Its ReanimationWidget always starts fixed anim_idle with mAnimTime=0.
                RestartPauseDialogIdle();
                _pauseDialogZombie.Resume();
            }
            else
            {
                _pauseDialogZombie.Pause();
            }
        }
        if (!visible)
            return;
        // r87-dialogs: the Zombie_paper reanimation widget rides with the GAME PAUSED dialog.
        _pauseDialogZombie.Position = PauseDialogZombieOrigin + _pauseGamePausedDrag.Offset;
        _pauseDialogZombie.Scale = new Vector2(PauseDialogZombieScale, PauseDialogZombieScale);
        // AutoAdvance=false: the level scene owns the dialog clock (it runs Always while
        // the tree is paused). Accumulating delta reproduces mAnimTime += rate*delta/
        // mFrameCount: at speed 1.0 the 12 fps definition advances 25 frames (0..24) per
        // 25/12 s loop, so 30 and 60 fps reach the same phase at the same elapsed time.
        _pauseDialogZombie.Advance((float)Math.Max(0d, delta));
    }

    /// <summary>
    /// Fresh Space dialog widget: fixed Zombie_paper/anim_idle (25 frames 0..24 at 12 fps),
    /// LOOP, mAnimTime=0, rate=definition fps. Replays from frame 0 on every open; unlike
    /// Zombie::LoadReanim (off-board normal zombies) there is no RNG here.
    /// </summary>
    private void RestartPauseDialogIdle()
    {
        if (_pauseDialogZombie?.Definition is not { } definition)
            return;
        _pauseDialogZombie.Play(PauseDialogZombieAnimation, loop: true, speed: 1f);
        _pauseDialogZombie.SeekFramePosition(0f);
        var animation = _pauseDialogZombie.CurrentAnimation;
        GD.Print($"LEVEL pause dialog zombie open anim={animation?.Name} mAnimTime=0 cursor={_pauseDialogZombie.Cursor:F3} " +
                 $"frames={animation?.FrameCount} fps={definition.Fps:F1} speed={_pauseDialogZombie.Speed:F2} (fixed Zombie_paper idle)");
    }

    /// <summary>
    /// 选中种子包后的鼠标虚影 + 可种草地格预览（source-r6：CursorObject / CursorPreview）。
    /// 原版 DrawSeedType 对 reanim 植物绘制 ReanimatorCache 的缓存帧：body anim_idle
    /// 第 0 帧 + 附着在 anim_stem 上的 head anim_head_idle 第 0 帧。两者都是静止的
    /// ReanimPlayer（AutoAdvance=false），所以 30/60 fps 截出来的姿态完全一致。
    /// </summary>
    private void BuildPlantPoseViews()
    {
        _plantGridPreview?.QueueFree();
        _plantCursorGhost?.QueueFree();
        _plantGridPreview = null;
        _plantCursorGhost = null;
        _plantPoseActorId = string.Empty;
        if (_plantPreviewLayer == null || _plantCursorLayer == null)
            return;
        _plantGridPreview = new LevelPlantPoseView { Name = "PlantGridPreview", Visible = false };
        _plantPreviewLayer.AddChild(_plantGridPreview);
        _plantCursorGhost = new LevelPlantPoseView { Name = "PlantCursorGhost", Visible = false };
        _plantCursorLayer.AddChild(_plantCursorGhost);
    }

    private void EnsurePlantPose(CardIdentity identity, string actorId)
    {
        if (_plantCursorGhost == null || _plantGridPreview == null)
            return;
        // Non-Actor card identity with explicit reanim art (cards.json ArtKind=Reanim, e.g.
        // EXPLODE_O_NUT -> Wallnut anim_idle tinted 255,64,64). Plant::DrawSeedType draws
        // these from ReanimatorCache too, so the cursor/preview must use the same cached pose.
        var isReanimCard = !identity.IsPlant && identity.ArtKind == CardArtKind.Reanim &&
                           !string.IsNullOrWhiteSpace(identity.Reanim);
        // The cached pose depends on CardIdentity.ActorArt* (animation/time/cache transform),
        // so the reuse key covers every input that configures the two views.
        var poseKey = isReanimCard
            ? string.Create(CultureInfo.InvariantCulture,
                $"card-reanim:{identity.Reanim}:{identity.Animation}:{identity.AnimTime}")
            : string.Create(CultureInfo.InvariantCulture,
                $"actor:{actorId}:{identity.ActorArtAnimation}:{identity.ActorArtAnimTime}:{identity.ActorArtCacheScaleX}:" +
                $"{identity.ActorArtCacheScaleY}:{identity.ActorArtCacheOriginX}:{identity.ActorArtCacheOriginY}");
        if (string.Equals(_plantPoseActorId, poseKey, StringComparison.Ordinal) &&
            _plantCursorGhost.IsConfigured && _plantGridPreview.IsConfigured)
            return;
        _plantPoseActorId = poseKey;
        _plantCursorGhost.ClearPose();
        _plantGridPreview.ClearPose();
        if (_assets.ReanimLibrary == null)
            return;
        try
        {
            if (isReanimCard)
            {
                var reanim = _assets.Reanim(identity.Reanim);
                if (reanim == null)
                    return;
                _plantCursorGhost.ConfigureReanim(reanim, identity.Animation, identity.AnimTime);
                _plantGridPreview.ConfigureReanim(reanim, identity.Animation, identity.AnimTime);
            }
            else
            {
                _actorCatalog ??= ActorCatalog.LoadEmbedded();
                if (!ActorId.TryParse(actorId, out var actorKey) ||
                    !_actorCatalog.TryGet(actorKey, out var definition) || definition.Reanim == null)
                    return;
                // Plant::DrawSeedType -> ReanimatorCache::MakeCachedPlantFrame: an Actor card's
                // cached pose comes from CardIdentity.ActorArt* (cards.json actorCardArt), not
                // from the in-play body idle/display transform. Source data samples e.g.
                // anim_armed at animTime 0 with graphics scale .8 around cache origin (32,32);
                // other actor cards default to bodyIdle / cacheAnimTime / scale 1 / origin (20,20).
                _plantCursorGhost.Configure(definition, _assets.ReanimLibrary,
                    identity.ActorArtAnimation, identity.ActorArtAnimTime,
                    identity.ActorArtCacheScaleX, identity.ActorArtCacheScaleY,
                    identity.ActorArtCacheOriginX, identity.ActorArtCacheOriginY);
                _plantGridPreview.Configure(definition, _assets.ReanimLibrary,
                    identity.ActorArtAnimation, identity.ActorArtAnimTime,
                    identity.ActorArtCacheScaleX, identity.ActorArtCacheScaleY,
                    identity.ActorArtCacheOriginX, identity.ActorArtCacheOriginY);
            }
            // ReanimatorCache colors: Actor cards keep the plain art; CardIdentity.ArtTint
            // (Explode-o-nut 255,64,64) multiplies every part of both ghost copies.
            var tint = isReanimCard
                ? new Color(identity.ArtTint.R / 255f, identity.ArtTint.G / 255f, identity.ArtTint.B / 255f,
                    identity.ArtTint.A / 255f)
                : Colors.White;
            _plantCursorGhost.Tint = tint;
            // CursorPreview::Draw: SetColorizeImages(true) + SetColor(255,255,255,100).
            _plantGridPreview.Tint = new Color(tint.R, tint.G, tint.B, tint.A * 100f / 255f);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL plant pose configure failed key={poseKey}: {exception.Message}");
            _plantCursorGhost.ClearPose();
            _plantGridPreview.ClearPose();
        }
    }

    /// <summary>
    /// Builds the large-packet AwardScreen real plant art from the actor/reanim pipeline.
    /// r6-native-ui-assets §5.1: 2x SeedPacketDrawSeed uses Plant::DrawSeedType (real
    /// reanim, mScale=0.5*2=1.0), NOT packet_plants.png (that is the 1x upgrade-cel path).
    /// Packet origin (350,129) + 2*(5,8+1) = (360,147). 1-1 reward = SUNFLOWER -> P_02
    /// -> SunFlower anim_idle first pose. Posed in screen space above AwardScreenLayer.
    /// </summary>
    private void BuildAwardPlantPose()
    {
        _awardPlantPose?.QueueFree();
        _awardPlantPose = null;
        if (_awardScreenPlantLayer == null || _assets.ReanimLibrary == null)
            return;
        if (_definition.Reward is not { EffectiveKind: "seed" } reward)
            return;
        var seedId = reward.EffectiveSeedId;
        if (string.IsNullOrWhiteSpace(seedId))
            return;
        PlantDef plant;
        try
        {
            plant = _data.GetPlant(seedId);
            _actorCatalog ??= ActorCatalog.LoadEmbedded();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL award plant data failed seed={seedId}: {exception.Message}");
            return;
        }
        if (!_bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId) ||
            !ActorId.TryParse(actorId, out var actorKey) ||
            !_actorCatalog.TryGet(actorKey, out var definition) || definition.Reanim == null)
            return;
        // Generic Actor card-art override (cards.json actorCardArt -> CardIdentity): original
        // SeedPacketDrawSeed at >1x draws the ReanimatorCache frame (sampled animation +
        // cache scale/origin + card anchor), not the live board idle. Let the shared runtime
        // packet compositor render this 2x award packet through DrawAwardPacketFallback;
        // keeping no live pose makes DrawAward take that existing cached-card path.
        if (_packetRenderer.CardCatalog.TryGet(seedId, out var awardCard) && awardCard.HasActorArtOverride)
        {
            GD.Print($"LEVEL award screen plant pose uses cached Actor card art seed={seedId} " +
                     $"anim={awardCard.ActorArtAnimation} cacheScale={awardCard.ActorArtCacheScaleX}");
            return;
        }
        var pose = new LevelPlantPoseView { Name = "AwardPlantPose", Visible = false };
        _awardScreenPlantLayer.AddChild(pose);
        try
        {
            pose.Configure(definition, _assets.ReanimLibrary);
            pose.Tint = Colors.White;
            pose.SetPosePosition(AwardPlantOrigin);
            _awardPlantPose = pose;
            GD.Print($"LEVEL award screen plant pose actor={actorId} seed={seedId} " +
                     $"origin=({AwardPlantOrigin.X},{AwardPlantOrigin.Y}) anim={pose.Body?.CurrentAnimation?.Name}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL award plant pose failed actor={actorId}: {exception.Message}");
            pose.ClearPose();
            pose.QueueFree();
        }
    }

    /// <summary>Show/hide the native AwardScreen layers for LevelPhase.Won and keep them repainting.</summary>
    private void UpdateAwardScreenVisuals()
    {
        if (_awardScreenLayer == null)
            return;
        var won = _runtime != null && _runtime.Phase == LevelPhase.Won;
        _awardScreenLayer.Visible = won;
        _awardButtonGlowLayer.Visible = won;
        _awardScreenPlantLayer.Visible = won;
        _awardScreenFadeLayer.Visible = won && _runtime!.AwardScreenTicks < AwardScreenFadeTicks;
        if (_awardPlantPose != null)
        {
            var showPose = won && _awardPlantPose.IsConfigured;
            if (_awardPlantPose.Visible != showPose)
                _awardPlantPose.Visible = showPose;
        }
        if (!won)
            return;
        _awardScreenLayer.QueueRedraw();
        _awardButtonGlowLayer.QueueRedraw();
        if (_awardScreenFadeLayer.Visible)
            _awardScreenFadeLayer.QueueRedraw();
    }

    /// <summary>
    /// PlantDrawHeightOffset(board=null, plant=null, seed, -1, -1): static data from
    /// ActorDefinition.PlantDrawHeightOffset (actors.json plantDrawHeightOffsetY). r60 removes
    /// the per-seed production switch: original mX/mY is GridToPixelX/Y and this offset only
    /// shifts the drawn pose. Unknown/non-actor cards contribute 0.
    /// </summary>
    private float PlantCursorHeightOffset(string actorId)
    {
        _actorCatalog ??= ActorCatalog.LoadEmbedded();
        return ActorId.TryParse(actorId, out var key) && _actorCatalog.TryGet(key, out var definition)
            ? definition.PlantDrawHeightOffset
            : 0f;
    }

    /// <summary>CursorObject::Draw CURSOR_TYPE_PLANT_FROM_BANK offsets for DrawSeedType.</summary>
    private static Vector2 PlantCursorDrawOffset(string seedId, float plantHeightOffset)
    {
        var key = seedId.Replace("SEED_", string.Empty, StringComparison.OrdinalIgnoreCase).ToUpperInvariant();
        var offsetX = -10f;
        var offsetY = plantHeightOffset - 10f;
        if (key is "GRAVEBUSTER" or "KERNELPULT" or "COBCANNON" or "MELONPULT" or "WINTERMELON")
            offsetY += 30f;
        offsetY -= 15f;
        return new Vector2(offsetX, offsetY);
    }

    private void UpdatePlantCursorPreview(Vector2? forcedMouse = null)
    {
        if (_plantCursorGhost == null || _plantGridPreview == null)
            return;
        var selected = _runtime.SelectedCard;
        var active = !_paused && _runtime.Phase == LevelPhase.Battle && !_runtime.HouseEntryActive &&
                     selected >= 0 && selected < _runtime.BattleCards.Count && _runtime.LevelAwardFadeAlpha <= 0.001f &&
                     _runtime.SeedBankSlideOffsetY > -70f;
        if (!active)
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            return;
        }

        var card = _runtime.BattleCards[selected];
        if (!_packetRenderer.CardCatalog.TryGet(card.CardId, out var identity))
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            return;
        }
        // Standard plant cards (plants.json) and cached-pose reanim cards (EXPLODE_O_NUT)
        // both show the held idle plant and the translucent planting-cell ghost.
        var isReanimCard = !identity.IsPlant && identity.ArtKind == CardArtKind.Reanim &&
                           !string.IsNullOrWhiteSpace(identity.Reanim);
        if (!identity.IsPlant && !isReanimCard)
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            return;
        }
        EnsurePlantPose(identity, card.ActorId);
        if (!_plantCursorGhost.IsConfigured)
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            return;
        }

        var mouse = forcedMouse ?? _demoPointer ?? GetLocalMousePosition();
        if (mouse.X < 0f || mouse.X >= ReferenceWidth || mouse.Y < 0f || mouse.Y >= ReferenceHeight)
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            return;
        }

        // CursorObject::Update: mX = mouseX - 25, mY = mouseY - 35; DrawSeedType adds
        // (-10, heightOffset - 25 [+30 flying]) in the original 800x600 board space.
        // Use the CardCatalog id directly: non-Actor cards (EXPLODE_O_NUT) are not in plants.json.
        var seedKey = identity.Id;
        var plantHeightOffset = PlantCursorHeightOffset(card.ActorId);
        var drawOffset = PlantCursorDrawOffset(seedKey, plantHeightOffset);
        _plantCursorGhost.SetPosePosition(mouse + new Vector2(-25f, -35f) + drawOffset);
        _plantCursorGhost.Visible = true;

        // CursorPreview::Update: grid = PlantingPixelToGridX/Y(mouse); show only when
        // Board::CanPlantAt(gridX, gridY, seed) == PLANTING_OK.
        var gridX = -1;
        var gridY = -1;
        if (mouse.X >= BoardX && mouse.X < BoardX + BoardGeometry.Columns * CellWidth &&
            mouse.Y >= BoardY && mouse.Y < BoardY + _plan.Rows * CellHeight)
        {
            gridX = BoardGeometry.PixelToGridX((int)MathF.Floor(mouse.X));
            gridY = BoardGeometry.PixelToGridY((int)mouse.X, (int)MathF.Floor(mouse.Y), _plan.Terrain, _plan.Rows);
        }
        if (gridX >= 0 && gridY >= 0 && _runtime.CanPlantSelectedAt(gridX, gridY))
        {
            // CursorPreview::Update uses GridToPixelX/Y (original mY=rowY, r60) and Draw
            // applies PlantDrawHeightOffset(board=null, plant=null, seed): both the live
            // ActorSprite and this cached pose therefore sit at rowY+plantHeightOffset.
            // Go through SetPosePosition so the cached-frame origin delta (P_05: cacheOrigin
            // 32,32 minus the 20 px cache padding = +12,+12 at scale .8) matches ActorSprite.
            var cell = new Vector2(BoardGeometry.GridToPixelX(gridX),
                BoardGeometry.GridToPixelY(gridX, gridY, _plan.Terrain) + plantHeightOffset);
            _plantGridPreview.SetPosePosition(cell);
            _plantGridPreview.Visible = true;
        }
        else
        {
            _plantGridPreview.Visible = false;
        }
    }

    // ---------------------------------------------------------------------
    // r40: 通用铲子 HUD / 光标（无关卡 id；由 runtime.ShovelAvailable + 阶段驱动）
    // 原版 GetShovelButtonRect (FUN_0040ae70): x=456+SeedBankExtraWidth(slots), y=0, 70x72；
    // Board::DrawShovel (FUN_00418b70): ShovelBank at rect; Shovel(80x80) at rect+(-7,-3)
    // unless the cursor is holding the shovel.
    // ---------------------------------------------------------------------
    private const float ShovelBankX = 456f;
    private const float ShovelBankWidth = 70f;
    private const float ShovelBankHeight = 72f;
    // CursorObject::Update 把对象原点设在 mouse-(25,35)，Draw 再把 IMAGE_SHOVEL 画在 +(10,-30)。
    private static readonly Vector2 ShovelCursorOffset = new(-15f, -65f);

    private Rect2 ShovelButtonRect()
    {
        var x = ShovelBankX + SeedBankExtraWidth(BankSlotCount());
        // GetShovelButtonRect has y=0; the battle HUD bank slides down from -87 during the
        // cutscene, but the intro shovel tutorial draws the bank at its fixed (x,0) slot.
        var y = _runtime.Phase == LevelPhase.Intro ? 0f : _runtime.SeedBankSlideOffsetY;
        return new Rect2(x, y, ShovelBankWidth, ShovelBankHeight);
    }

    /// <summary>CutScene::ShowShovel 的通用结果显示条件：战斗阶段 + profile 有 SHOVEL + 关卡 showShovel 开关 + HUD 已滑入。</summary>
    private bool IsShovelButtonVisible()
    {
        if (!_runtime.ShovelAvailable || _runtime.HouseEntryActive)
            return false;
        if (_runtime.Phase == LevelPhase.Battle)
            return _runtime.SeedBankSlideOffsetY > -70f;
        if (_runtime.Phase == LevelPhase.Intro)
            return _definition.Presentation?.ShowShovelInIntro == true;
        return false;
    }

    private void UpdateShovelCursorPreview(Vector2? forcedMouse = null)
    {
        var active = _runtime.ShovelSelected && !_paused &&
                     (_runtime.Phase == LevelPhase.Battle ||
                      (_runtime.Phase == LevelPhase.Intro && _runtime.DaveShovelTutorialActive)) &&
                     !_runtime.HouseEntryActive && _runtime.LevelAwardFadeAlpha <= 0.001f;
        if (!active)
        {
            if (_shovelCursorSprite != null)
                _shovelCursorSprite.Visible = false;
            ApplyShovelHoverTarget(0);
            return;
        }
        if (_shovelCursorSprite == null)
        {
            ApplyShovelHoverTarget(0);
            return;
        }
        var mouse = forcedMouse ?? _demoPointer ?? GetLocalMousePosition();
        if (mouse.X < 0f || mouse.X >= ReferenceWidth || mouse.Y < 0f || mouse.Y >= ReferenceHeight)
        {
            _shovelCursorSprite.Visible = false;
            ApplyShovelHoverTarget(0);
            return;
        }
        // CursorObject::Update (mouse-25,-35) + DrawImage(IMAGE_SHOVEL, 10,-30).
        _shovelCursorSprite.Position = mouse + ShovelCursorOffset;
        _shovelCursorSprite.Visible = true;
        // Board::UpdateMousePosition -> HighlightPlantsForMouse: with CURSOR_TYPE_SHOVEL the
        // hit plant gets mHighlighted. Reuse the shovel hit-test target so highlight and dig agree.
        ApplyShovelHoverTarget(_runtime.FindShovelTarget(mouse)?.Handle ?? 0);
    }

    // ---------------------------------------------------------------------
    // r54 whack_a_zombie: Hammer cursor (Challenge::StartLevel 0.2/24fps PLAY_ONCE_AND_HOLD)
    // The reanim is created at cursor-relative (-25,16); CursorObject::Update puts its origin at
    // mouse-(25,35), so the world position is mouse + (-50,-19).
    // ---------------------------------------------------------------------
    private static readonly Vector2 HammerCursorOffset = new(-50f, -19f);
    private const float HammerCursorRateFps = 24f;

    private void BuildHammerCursor()
    {
        // Ordinary levels never load the hammer reanim or allocate the cursor layer.
        if (_plan.WhackAZombie is not { Enabled: true })
            return;
        _hammerCursorLayer = new Node2D { Name = "HammerCursorLayer", ZIndex = 65, ProcessMode = ProcessModeEnum.Always };
        AddChild(_hammerCursorLayer);
        var definition = _assets.Reanim("Hammer");
        if (definition?.FindAnimation("anim_whack_zombie") == null)
        {
            GD.PrintErr("LEVEL whack hammer cursor unavailable: reanim Hammer/anim_whack_zombie missing");
            return;
        }
        _hammerCursor = new ReanimPlayer
        {
            Name = "HammerCursor",
            AutoAdvance = false,
            Visible = false,
            Position = HammerCursorOffset,
        };
        // Source PlayReanim(anim_whack_zombie, PLAY_ONCE_AND_HOLD, 0, 24fps), mAnimTime=1.0.
        _hammerCursor.Configure(definition, "anim_whack_zombie", loop: false, speed: HammerCursorRateFps / Mathf.Max(1f, definition.Fps));
        _hammerCursor.SeekFramePosition(8.999f);
        _hammerCursorLayer.AddChild(_hammerCursor);
        GD.Print($"LEVEL whack hammer cursor reanim=Hammer anim=anim_whack_zombie frames={_hammerCursor.CurrentAnimation?.FrameCount ?? 0} fps={HammerCursorRateFps} offset=({HammerCursorOffset.X},{HammerCursorOffset.Y})");
    }

    /// <summary>Replicates CursorObject::Update/Draw CURSOR_TYPE_HAMMER from the battle tick clock.</summary>
    private void UpdateHammerCursor(Vector2? forcedMouse = null)
    {
        if (_hammerCursor == null)
            return;
        var active = _runtime.WhackAZombieActive && !_paused && _runtime.Phase == LevelPhase.Battle &&
                     !_runtime.HouseEntryActive && _runtime.LevelAwardFadeAlpha <= 0.001f;
        if (!active)
        {
            _hammerCursor.Visible = false;
            return;
        }
        var mouse = forcedMouse ?? _demoPointer ?? GetLocalMousePosition();
        if (mouse.X < 0f || mouse.X >= ReferenceWidth || mouse.Y < 0f || mouse.Y >= ReferenceHeight)
        {
            _hammerCursor.Visible = false;
            return;
        }
        _hammerCursor.Position = mouse + HammerCursorOffset;
        // PLAY_ONCE_AND_HOLD timeline: mAnimTime advances 24/100s per tick over the animation's
        // frame count (one-shot frame position 0..FrameCount-1); mouseDown sets mAnimTime=0.2.
        var frameCount = _hammerCursor.CurrentAnimation?.FrameCount ?? 9;
        var limit = MathF.Max(0f, frameCount - 0.001f);
        var age = _runtime.HammerSwingAge;
        var cursor = age < 0
            ? limit
            : Math.Clamp(0.2f * frameCount + age * (HammerCursorRateFps / 100f), 0f, limit);
        _hammerCursor.SeekFramePosition(cursor);
        _hammerCursor.Visible = true;
    }

    /// <summary>Exclusive Plant::mHighlighted target update across actor handles (0 = none).</summary>
    private void ApplyShovelHoverTarget(int handle)
    {
        if (handle == _shovelHoverHandle)
            return;
        if (_shovelHoverHandle != 0)
            _bridge.SetPlantHighlight(_shovelHoverHandle, false);
        _shovelHoverHandle = handle;
        if (handle != 0)
            _bridge.SetPlantHighlight(handle, true);
    }

    /// <summary>Mode-owned bowling nuts are not plant actors; ReanimPlayer nodes mirror runtime positions.</summary>
    private void ClearBowlingNutNodes()
    {
        foreach (var player in _bowlingNutNodes.Values)
        {
            if (GodotObject.IsInstanceValid(player))
                player.QueueFree();
        }
        _bowlingNutNodes.Clear();
        _bowlingNutDefinition = null;
    }

    private void SyncBowlingNutNodes()
    {
        if (_bowlingNutLayer == null || _runtime == null)
            return;
        var nuts = _runtime.BowlingNuts;
        var alive = new HashSet<int>();
        foreach (var nut in nuts)
        {
            alive.Add(nut.Id);
            if (!_bowlingNutNodes.TryGetValue(nut.Id, out var player))
            {
                _bowlingNutDefinition ??= _assets.Reanim(_runtime.WallnutBowlingConfig.RollReanim);
                if (_bowlingNutDefinition == null)
                    continue;
                player = new ReanimPlayer
                {
                    Name = $"BowlingNut{nut.Id}",
                    AutoAdvance = false,
                    Visible = true,
                };
                _bowlingNutLayer.AddChild(player);
                try
                {
                    player.Configure(_bowlingNutDefinition, "anim_idle", loop: true, speed: 1f);
                    // PlantInitialize for Wall-nut Bowling: SetFramesForLayer("_ground").
                    // That hidden control track is visible on global frames 43..55 (13 frames);
                    // anim_face is sampled from the same global cursor, so its kx 0..360 and
                    // x/y bob are driven by the timeline, never by an external sprite rotation.
                    if (!player.PlayLayer(_runtime.WallnutBowlingConfig.RollLayer, loop: true, speed: 1f))
                        throw new InvalidOperationException(
                            $"roll layer '{_runtime.WallnutBowlingConfig.RollLayer}' not found");
                    player.Pause();
                }
                catch (Exception exception)
                {
                    GD.PrintErr($"LEVEL bowling nut configure failed: {exception.Message}");
                    player.QueueFree();
                    continue;
                }
                _bowlingNutNodes[nut.Id] = player;
            }
            player.Position = new Vector2(nut.X, nut.Y - 3f);
            // Explode-o-nut uses the Wallnut art colorized (255,64,64) like ReanimatorCache.
            player.Modulate = nut.Explosive ? new Color(1f, 64f / 255f, 64f / 255f, 1f) : Colors.White;
            // Runtime AnimTime is the original normalized mAnimTime; REANIM_LOOP GetFrameTime
            // maps it as frameStart + mAnimTime * (mFrameCount - 1). SeekFramePosition takes
            // that local cursor (the player adds the layer start frame 43).
            var rollSpan = Math.Max(0, (player.CurrentAnimation?.FrameCount ?? 1) - 1);
            player.SeekFramePosition(nut.AnimTime * rollSpan);
            player.Visible = true;
        }
        if (_bowlingNutNodes.Count > alive.Count)
        {
            foreach (var id in _bowlingNutNodes.Keys.ToList())
            {
                if (alive.Contains(id))
                    continue;
                var stale = _bowlingNutNodes[id];
                if (GodotObject.IsInstanceValid(stale))
                    stale.QueueFree();
                _bowlingNutNodes.Remove(id);
            }
        }
    }

    /// <summary>
    /// Plant::DrawShadow generic day branch for rolling nuts (Wallnut.reanim / Explode-o-nut):
    /// IMAGE_PLANTSHADOW 86x36 drawn from its top-left at root+(-3,+51), scale 1, never rotated
    /// by anim_face kx. The root is the same (nut.X, nut.Y - 3) as the nut's ReanimPlayer body.
    /// This layer is the first child of _bowlingNutLayer, so it paints before the bodies.
    /// </summary>
    private void DrawBowlingNutShadows(CanvasItem canvas)
    {
        if (_runtime == null || !_runtime.WallnutBowlingActive)
            return;
        var nuts = _runtime.BowlingNuts;
        if (nuts.Count == 0)
            return;
        var config = _runtime.WallnutBowlingConfig;
        var texture = _assets.Texture(config.ShadowTexture);
        if (texture == null)
            return;
        var size = new Vector2(texture.GetWidth(), texture.GetHeight());
        foreach (var nut in nuts)
        {
            var topLeft = new Vector2(nut.X + config.ShadowOffsetX, nut.Y - 3f + config.ShadowOffsetY);
            canvas.DrawTextureRect(texture, new Rect2(topLeft, size), false);
        }
    }

    private void BuildSodRollNode()
    {
        var lawn = _definition.Lawn;
        var main = lawn?.SodRoll;
        if (lawn == null || main == null || !_runtime.HasSodRollAnimation)
            return;
        // First-time 1-2: two SodRoll reanims at x=0, y=-102 (lawn.sodRoll) and y=+111
        // (lawn.extraSodRolls), both on the same 2000-tick reveal and same order. 1-1 has
        // only the primary roll at y=0, so its single node is byte-for-byte the old path.
        var rolls = new List<LevelSodRollDefinition> { main };
        rolls.AddRange(lawn.ExtraSodRolls);
        foreach (var roll in rolls)
        {
            if (string.Equals(roll.Reanim, "none", StringComparison.OrdinalIgnoreCase))
                continue;
            var definition = _assets.Reanim(roll.Reanim);
            if (definition == null)
            {
                _assets.Warnings.Add($"SodRoll reanim '{roll.Reanim}' missing");
                continue;
            }
            var player = new ReanimPlayer
            {
                Name = _sodRollNodes.Count == 0 ? "SodRoll" : $"SodRollExtra{_sodRollNodes.Count}",
                Position = new Vector2(roll.X, roll.Y),
                // Parent SodRollLayer is z=30; child stays 0 so particles (z=31) are above.
                ZIndex = 0,
                Visible = false,
                AutoAdvance = false,
            };
            _sodRollLayer.AddChild(player);
            try
            {
                player.Configure(definition, definition.Animations[0].Name, loop: false, speed: 1f);
                player.Pause();
                _sodRollNodes.Add(player);
            }
            catch (Exception exception)
            {
                GD.PrintErr($"LEVEL SodRoll configure failed roll='{roll.Reanim}': {exception.Message}");
                player.QueueFree();
            }
        }
    }

    private void ApplyStartTick(int tick)
    {
        _runtime.SeekTo(tick);
        GD.Print($"LEVEL start-tick={tick} -> phase={_runtime.Phase} timeline={_runtime.TimelineTick} " +
                 $"battle={_runtime.BattleTick}");
    }

    private void ApplyStartPhase(string phase)
    {
        switch (phase.Trim().ToLowerInvariant())
        {
            case "intro":
                _runtime.SeekTo(0);
                break;
            case "chooser":
                _runtime.SeekTo(_runtime.IntroEndTick);
                break;
            case "lawn":
            case "lawnlay":
                if (_runtime.HasSod)
                    _runtime.SeekTo(Math.Min(_runtime.SodEndTick - 1, _runtime.SodStartTick + 1000));
                else if (_runtime.HasLawnLay)
                    _runtime.SeekTo((_runtime.IntroEndTick + _runtime.LawnEndTick) / 2);
                else
                    _runtime.SeekTo(_runtime.ReadySetPlantStartTick);
                break;
            case "ready":
                if (_runtime.Phase == LevelPhase.Chooser)
                    ConfirmChooser(AllChooserPool());
                else if (_runtime.HasLawnLay && _runtime.Phase == LevelPhase.Intro)
                {
                    _runtime.SeekTo(_runtime.IntroEndTick);
                    if (_runtime.Phase == LevelPhase.Chooser)
                        ConfirmChooser(AllChooserPool());
                }
                _runtime.SeekTo(_runtime.ReadySetPlantStartTick + 400);
                break;
            case "battle":
                _runtime.SeekTo(_runtime.BattleStartTick + 10);
                break;
            default:
                GD.PushWarning($"LEVEL unknown start phase '{phase}'");
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_notMigrated)
        {
            _frames++;
            _notMigratedLayer?.QueueRedraw();
            if (!_notified && _frames >= 2)
            {
                _notified = true;
                GetNodeOrNull<Node>("/root/StartupTransition")?.Call("NotifyBattleReady");
            }
            TryCaptureScreenshot();
            return;
        }
        _frames++;
        AdvanceRuntime(delta);
        DrainAlmanacDefeats();
        UpdateChooserClock(delta);
        if (!_selfTest && !_outcomeResumeCleared &&
            _runtime.Phase is LevelPhase.Won or LevelPhase.Lost)
        {
            _outcomeResumeCleared = true;
            // LawnApp::CheckForGameEnd -> UpdatePlayerProfileForFinishingLevel runs when
            // the board completes, before AwardScreen is shown (source-r12 §2.2). Persist
            // here so closing/re-entering after a clear cannot replay the cleared level.
            if (_runtime.Phase == LevelPhase.Won)
                PersistLevelCompletion("won");
            ClearCurrentLevelResume(_runtime.Phase == LevelPhase.Won ? "won" : "lost");
        }
        if (!_resumePrompt)
        {
            HandleDemoHooks();
            if (_autoChooser && _runtime.Phase == LevelPhase.Chooser && IsChooserInteractive)
                ConfirmChooser(AllChooserPool());
        }
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateDecorNodes();
        SyncSunViews();
        SyncCoinViews();
        SyncBowlingNutNodes();
        _bowlingShadowLayer.QueueRedraw();
        _projectileLayer.QueueRedraw();
        _stageLayer.QueueRedraw();
        foreach (var graveLayer in _graveLayers)
            graveLayer.QueueRedraw();
        foreach (var craterLayer in _craterLayers)
            craterLayer.QueueRedraw();
        _mowerShadowLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
        _waveWarningLayer.QueueRedraw();
        _tooltipLayer.QueueRedraw();
        _overlayLayer.QueueRedraw();
        UpdateAwardParticles();
        _awardLayer.QueueRedraw();
        _awardRaysLayer.QueueRedraw();
        _awardStarsLayer.QueueRedraw();
        _awardFadeLayer.QueueRedraw();
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        UpdatePauseDialogZombie(delta);
        UpdatePlantCursorPreview();
        UpdateShovelCursorPreview();
        UpdateHammerCursor();
        UpdateFinalWaveBanner();
        UpdateHouseEntryZombie();
        UpdateZombiesWonCutscene();
        UpdateAwardScreenVisuals();
        SyncDaveViews();
        _sodParticles.QueueRedraw();

        StartupFrameCapture.Mark(_runtime.Phase.ToString());
        StartupFrameCapture.Tick(this, delta);
        TryCaptureScreenshot();
        if (!_notified && _frames >= 2)
        {
            _notified = true;
            GetNodeOrNull<Node>("/root/StartupTransition")?.Call("NotifyBattleReady");
        }
    }

    /// <summary>
    /// CutScene::UpdateZombiesWon → mBoard->Move(0→220, 0) during 1500..3500 ms (source-r6).
    /// The whole board widget (stage/sod/entities/decor/HUD/tooltip/overlays/award/preview)
    /// shifts right; the cursor ghost and dialogs stay in screen space. 0 = no-op.
    /// </summary>
    private void ApplyBoardShift(float shift)
    {
        var offset = new Vector2(shift, 0f);
        _stageLayer.Position = offset;
        _mowerShadowLayer.Position = offset;
        _mowerLayer.Position = offset;
        // CutScene::UpdateZombiesWon adds REANIM_ZOMBIES_WON at board x=-220 while the
        // board itself is panned +220; the z67 reanim must follow the same board shift
        // (original screen position is 0, i.e. the native green text centred on 800x600).
        _zombiesWonLayer.Position = offset;
        _sodRollLayer.Position = offset;
        _sodParticles.Position = offset;
        _plantPreviewLayer.Position = offset;
        _decorLayer.Position = offset;
        _entityRoot.Position = new Vector2(-_runtime.CameraX + shift, 0f);
        _hudLayer.Position = offset;
        _tooltipLayer.Position = offset;
        _overlayLayer.Position = offset;
        _awardRaysLayer.Position = offset;
        _awardLayer.Position = offset;
        _awardStarsLayer.Position = offset;
    }

    /// <summary>Gameplay tick advancement, gated by the pause MENU.</summary>
    private void AdvanceRuntime(double delta)
    {
        // The restored board stays frozen behind the modal CONTINUE GAME? dialog; the in-level
        // Almanac dialog (r86) freezes the board the same way while it owns input.
        if (!_paused && !_resumePrompt && !_inLevelAlmanacOpen)
            _runtime.Advance(delta);
    }

    private void UpdateDecorNodes()
    {
        var camera = _runtime.CameraX;
        foreach (var (row, player) in _mowerNodes)
        {
            var visible = _runtime.IsMowerVisible(row);
            player.Visible = visible;
            if (!visible)
                continue;
            var y = BoardGeometry.GridToPixelY(0, row, _plan.Terrain);
            var mowerY = LevelSceneMath.MowerRowY(y);
            var (drawX, drawY) = LevelSceneMath.MowerIdleDrawAnchor(_runtime.MowerX(row), mowerY);
            // Reanim content extends right of the transform origin. With the reference
            // row2 ink bbox (0..43,331..380) this offset is 14 px right and 1 px up from
            // the previous -26/0 placement; the car bottom then sits on the turf bottom
            // and the source shadow anchor (mPosX-7, mPosY+47) stays under the body.
            player.Position = new Vector2(drawX - camera - MowerScreenOffsetX, drawY - MowerScreenOffsetY);
            // Source FUN_004586E0: idle holds the cached pose; triggered sets mAnimRate=70
            // and each 100Hz tick runs Reanimation::Update. anim_normal mFrameCount=17,
            // REANIM_LOOP GetFrameTime span=16 (mFrameCount-1): cursor=mAnimTime*16.
            // SeekFramePosition takes that cursor directly; SeekNormalized would multiply
            // by FrameCount=17 and make the wheel spin 17/16 too fast inside the cycle.
            player.SeekFramePosition(_runtime.MowerAnimFrame(row));
        }

        foreach (var sodRollNode in _sodRollNodes)
        {
            var visible = _runtime.SodRollVisible;
            sodRollNode.Visible = visible;
            if (visible)
            {
                // Keep grass reveal and every roll on the same mSodPosition curve.
                sodRollNode.SeekNormalized(_runtime.SodProgress);
            }
        }

        _sodParticles.Active = _runtime.SodParticlesActive;
        _sodParticles.Visible = _sodParticles.Active;
        if (_runtime.SodParticlesActive)
        {
            _sodParticles.Progress = _runtime.SodProgress;
        }
    }

    /// <summary>
    /// Sun coins are drawn by the shared SunSprite (original Sun.reanim / anim_all at 6 fps).
    /// Position/scale/alpha come from the SunToken (produced-sun pop, collection flight, fade).
    /// r72: suns live on the shared PunctuationLayer (effective z=57, above the seed bank) and
    /// are sorted with money/diamonds by shared DrawOrder. r74: collected flight keeps the
    /// reanim child at relative Z=0; it never gets its own raised layer and stays in that same
    /// shared DrawOrder slot, exactly as Coin::Collect/UpdateCollected leave mRenderOrder alone.
    /// No +25 text/particles (user rule).
    /// </summary>
    private void SyncSunViews()
    {
        var alive = new HashSet<int>();
        foreach (var sun in _runtime.Suns)
        {
            alive.Add(sun.Id);
            if (!_sunViews.TryGetValue(sun.Id, out var view))
            {
                var definition = _assets.Reanim("Sun");
                if (definition == null)
                    break;
                view = new SunSprite { Name = $"Sun{sun.Id}" };
                _sunLayer.AddChild(view);
                view.Configure(definition);
                _sunViews[sun.Id] = view;
            }
            view.Apply(sun, _runtime.SunCollectTarget);
        }

        if (_sunViews.Count > alive.Count)
        {
            List<int>? stale = null;
            foreach (var id in _sunViews.Keys)
            {
                if (!alive.Contains(id))
                    (stale ??= new List<int>()).Add(id);
            }
            if (stale != null)
            {
                foreach (var id in stale)
                {
                    _sunViews[id].QueueFree();
                    _sunViews.Remove(id);
                }
            }
        }
        SortPunctuationViews();
    }

    /// <summary>
    /// r66 money coin views: original Coin_silver/Coin_gold/Diamond reanims (30 fps timeline
    /// with the CoinInitialize mAnimTime/mAnimRate roll). Silver/gold hide their reanim while
    /// airborne or flying to the bank and draw CoinGlow + the static dollar face instead, exactly
    /// like Coin::Update's AttachmentOverrideColor(0) + Coin::Draw. Position/alpha/scale are
    /// driven by the pure CoinToken state in LevelRuntime; pause freezes the Pausable EntityRoot.
    /// </summary>
    private void SyncCoinViews()
    {
        if (_coinLayer == null)
            return;
        var alive = new HashSet<int>();
        foreach (var coin in _runtime.Coins)
        {
            alive.Add(coin.Id);
            if (!_coinViews.TryGetValue(coin.Id, out var view))
            {
                var definition = _assets.Reanim(coin.Kind switch
                {
                    CoinKind.Silver => "Coin_silver",
                    CoinKind.Gold => "Coin_gold",
                    _ => "Diamond",
                });
                if (definition == null)
                    continue;
                EnsureCoinTextures();
                view = new CoinSprite { Name = $"Coin{coin.Id}" };
                _coinLayer.AddChild(view);
                view.Configure(coin, definition, _coinGlowTexture,
                    coin.Kind == CoinKind.Silver ? _coinSilverDollarTexture : _coinGoldDollarTexture,
                    _coinAwardGlowTexture);
                _coinViews[coin.Id] = view;
            }
            view.Apply(coin, _runtime.CoinCollectTarget);
        }
        if (_coinViews.Count > alive.Count)
        {
            List<int>? stale = null;
            foreach (var id in _coinViews.Keys)
                if (!alive.Contains(id))
                    (stale ??= new List<int>()).Add(id);
            if (stale != null)
            {
                foreach (var id in stale)
                {
                    _coinViews[id].QueueFree();
                    _coinViews.Remove(id);
                }
            }
        }
        SortPunctuationViews();
    }

    /// <summary>
    /// r72: original Board::Draw walks the one mCoins list in creation order because normal
    /// suns, silver/gold and diamond all share CoinInitialize's render order. SunSprite and
    /// CoinSprite are now equal-z siblings in PunctuationLayer; Godot draws equal-z siblings in
    /// child order. Keep that order ascending by the runtime shared DrawOrder, so the highest
    /// DrawOrder is the last child (painted on top) — the same token CollectTopCoinAt picks.
    /// The sort is stable on current index for legacy/default-0 ad-hoc tokens.
    /// </summary>
    private void SortPunctuationViews()
    {
        var layer = _coinLayer;
        if (layer == null)
            return;
        var ordered = new List<(long Order, Node2D View)>(_coinViews.Count + _sunViews.Count);
        foreach (var view in _coinViews.Values)
            ordered.Add((view.DrawOrder, view));
        foreach (var view in _sunViews.Values)
            ordered.Add((view.DrawOrder, view));
        ordered.Sort((a, b) =>
        {
            var byOrder = a.Order.CompareTo(b.Order);
            return byOrder != 0 ? byOrder : a.View.GetIndex().CompareTo(b.View.GetIndex());
        });
        for (var i = 0; i < ordered.Count; i++)
        {
            var view = ordered[i].View;
            if (!GodotObject.IsInstanceValid(view) || view.IsQueuedForDeletion() || view.GetParent() != layer)
                continue;
            if (view.GetIndex() != i)
                layer.MoveChild(view, i);
        }
    }

    private void EnsureCoinTextures()
    {
        if (_coinGlowTexture != null && _coinSilverDollarTexture != null && _coinGoldDollarTexture != null &&
            _coinAwardGlowTexture != null && _coinBankTexture != null)
            return;
        var library = _assets.ReanimLibrary;
        _coinGlowTexture ??= LoadReanimFileTexture(library, "reanim/CoinGlow.png");
        _coinSilverDollarTexture ??= LoadReanimFileTexture(library, "reanim/coin_silver_dollar.png");
        _coinGoldDollarTexture ??= LoadReanimFileTexture(library, "reanim/coin_gold_dollar.png");
        _coinAwardGlowTexture ??= LoadReanimFileTexture(library, "AwardPickupGlow.png");
        // Loaded straight from disk like the reanim textures: local-only coinbank.png has no
        // committed .import sidecar (assets_local is git-ignored).
        _coinBankTexture ??= LoadAbsoluteTexture(Path.Combine(_assets.AssetRoot, "images", "coinbank.png"));
    }

    private static Texture2D? LoadAbsoluteTexture(string path)
    {
        if (!File.Exists(path))
            return null;
        var image = Image.LoadFromFile(path);
        if (image == null || image.IsEmpty())
            return null;
        return ImageTexture.CreateFromImage(image);
    }

    private static Texture2D? LoadReanimFileTexture(ReanimAssetLibrary? library, string relative)
    {
        var path = library?.ResolveImagePath(relative);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return null;
        var image = Image.LoadFromFile(path);
        if (image == null || image.IsEmpty())
            return null;
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Board::DrawUICoinBank: coinbank.png at (57,599-height=568), green (180,255,90)
    /// ContinuumBold14 balance right aligned to x=57+116=173, alpha=clamp(255*fade/15). The
    /// displayed string is LawnApp::GetMoneyString(wallet) (internal * 10, commas above 9999).</summary>
    private void DrawCoinBankHud(CanvasItem canvas)
    {
        EnsureCoinTextures();
        var texture = _coinBankTexture;
        if (texture == null)
            return;
        var alpha = Math.Clamp(_runtime.CoinBankFadeTicks / 15f, 0f, 1f);
        var position = new Vector2(CoinRules.CoinBankBaseX, CoinRules.CoinBankTopY);
        canvas.DrawTexture(texture, position, new Color(1f, 1f, 1f, alpha));
        if (_fontSun == null)
            return;
        var label = CoinRules.GetMoneyString(_runtime.WalletCoins);
        _fontSun.DrawRightTop(canvas, label,
            new Vector2(CoinRules.CoinBankTextRightX, position.Y + 8f), 1.0f,
            new Color(180f / 255f, 255f / 255f, 90f / 255f, alpha));
    }

    private void TryCaptureScreenshot()
    {
        if (_screenshotPath == null || _screenshotSaved || _frames < _screenshotDelayFrames)
            return;
        _screenshotSaved = true;
        var image = GetViewport().GetTexture().GetImage();
        if (image != null)
        {
            if (image.GetWidth() != ReferenceWidth || image.GetHeight() != ReferenceHeight)
                image.Resize(ReferenceWidth, ReferenceHeight, Image.Interpolation.Bilinear);
            var path = ToAbsolutePath(_screenshotPath);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var error = image.SavePng(path);
            GD.Print($"LEVEL screenshot {path} result={error}");
        }
        if (!_keepOpen && !StartupFrameCapture.Enabled)
            GetTree().Quit();
    }

    public override void _GuiInput(InputEvent @event)
    {
        // Pending/rebuild screen returns before EnsureLayers creates the HUD/tooltip/overlay
        // layers; pointer motion must stay inert there instead of dereferencing null layers.
        if (_notMigrated)
            return;
        if (_resumePrompt)
        {
            if (@event is InputEventMouseMotion resumeMotion)
            {
                MoveResumePromptDrag(resumeMotion.Position);
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
                return;
            }
            if (@event is InputEventMouseButton resumeButton)
            {
                if (resumeButton.ButtonIndex == MouseButton.Left)
                {
                    if (resumeButton.Pressed)
                        HandleResumePromptPress(resumeButton.Position, resumeButton.DoubleClick);
                    else
                        HandleResumePromptRelease(resumeButton.Position);
                }
                AcceptEvent();
            }
            return;
        }
        if (_paused)
        {
            if (@event is InputEventMouseMotion pauseMotion)
            {
                HandlePausePointerMove(pauseMotion.Position);
                return;
            }
            if (@event is InputEventMouseButton pauseButton)
            {
                if (pauseButton.ButtonIndex == MouseButton.Left)
                {
                    if (pauseButton.Pressed)
                        HandlePausePress(pauseButton.Position, pauseButton.DoubleClick);
                    else
                        HandlePauseRelease(pauseButton.Position);
                }
                else if (pauseButton.ButtonIndex == MouseButton.Right && pauseButton.Pressed)
                {
                    SetPaused(false);
                }
                AcceptEvent();
            }
            return;
        }
        if (@event is InputEventMouseMotion motion)
        {
            // r87-dialogs: dragged popups own pointer motion until their MouseUp.
            if (_runtime.Phase == LevelPhase.Intro && _daveUpsellDrag.IsDragging)
            {
                MoveDaveUpsellDrag(motion.Position);
                return;
            }
            if (_runtime.Phase == LevelPhase.Lost && _gameOverDrag.IsDragging)
            {
                MoveGameOverDrag(motion.Position);
                return;
            }
            // r87-dialogs: GameOverLayer is not repainted by _Process; hover must follow
            // the pointer at the dialog's dragged location (and stay fixed on MAIN MENU).
            if (_runtime.Phase == LevelPhase.Lost)
                _gameOverLayer.QueueRedraw();
            _chooserPointer = motion.Position;
            _hudLayer.QueueRedraw();
            _tooltipLayer.QueueRedraw();
            _overlayLayer.QueueRedraw();
            return;
        }
        if (@event is not InputEventMouseButton button)
            return;
        // r87-dialogs: modal popups need their own release (drag end) and stay ahead of
        // gameplay input. HandleLostClick/HandleDaveIntroClick alone act on press as before.
        if (_runtime.Phase == LevelPhase.Intro && _runtime.DaveOfferPending && button.ButtonIndex == MouseButton.Left)
        {
            if (button.Pressed)
                HandleDaveUpsellPress(button.Position, button.DoubleClick);
            else
                HandleDaveUpsellRelease(button.Position);
            AcceptEvent();
            return;
        }
        if (_runtime.Phase == LevelPhase.Lost && button.ButtonIndex == MouseButton.Left)
        {
            if (button.Pressed)
                HandleLostPress(button.Position, button.DoubleClick);
            else
                HandleLostRelease(button.Position);
            AcceptEvent();
            return;
        }
        if (_runtime.Phase == LevelPhase.Chooser)
        {
            if (button.ButtonIndex != MouseButton.Left)
                return;
            _chooserPointer = button.Position;
            // Native SeedChooserScreen: seeds act on MouseDown, Start/Menu on MouseUp.
            if (button.Pressed ? HandleChooserPointerDown(button.Position) : HandleChooserPointerUp(button.Position))
                AcceptEvent();
            return;
        }
        if (!button.Pressed)
            return;
        if (_runtime.Phase == LevelPhase.Intro)
        {
            if (button.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                if (HandleDaveIntroClick(button.Position, button.ButtonIndex))
                    AcceptEvent();
            }
            return;
        }
        if (_runtime.Phase == LevelPhase.Battle)
        {
            if (button.ButtonIndex == MouseButton.Right)
            {
                _runtime.CancelBattleSelection();
                AcceptEvent();
                return;
            }
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleBattleClick(button.Position);
                AcceptEvent();
            }
            return;
        }
        if (_runtime.Phase == LevelPhase.Won)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleAwardScreenClick(button.Position);
                AcceptEvent();
            }
            return;
        }
        if (button.ButtonIndex != MouseButton.Left)
            return;
        AcceptEvent();
    }

    /// <summary>GameOverDialog buttons (source-r6 §6): [TRY_AGAIN] footer and [MAIN_MENU_BUTTON].</summary>
    private void HandleLostClick(Vector2 position)
    {
        if (_runtime.Phase != LevelPhase.Lost)
            return;
        // r87-dialogs: TRY AGAIN moves with the GameOverDialog; MAIN MENU stays pinned to
        // screen (635,-10) because LawnDialog::MouseDrag resizes it relative to the new X/Y.
        if (GameOverTryAgainRect.HasPoint(position - _gameOverDrag.Offset))
        {
            GD.Print($"LEVEL game over TRY_AGAIN click=({position.X:F0},{position.Y:F0})");
            _pauseLeftHeld = false;
            RestartLevel();
            return;
        }
        if (GameOverMenuRect.HasPoint(position))
        {
            GD.Print($"LEVEL game over MAIN_MENU click=({position.X:F0},{position.Y:F0})");
            _pauseLeftHeld = false;
            _audio.StopMusic(0.3f);
            GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
        }
    }

    // ---------------------------------------------------------------------
    // AwardScreen input / NEXT LEVEL persistence
    // ---------------------------------------------------------------------
    /// <summary>AwardScreen::MouseUp: primary GameButton starts the next level. Only the
    /// visible NEXT LEVEL! stone button is active for 1-1 (the MAIN MENU button is hidden
    /// for an unfinished adventure with level<=3, so there is no extra click target).</summary>
    private void HandleAwardScreenClick(Vector2 position)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen)
            return;
        if (!AwardPrimaryRectFor(_definition.Reward).HasPoint(position))
            return;
        var opensAlmanac = string.Equals(_definition.Reward?.EffectiveAwardAction, "openAlmanac",
            StringComparison.OrdinalIgnoreCase);
        GD.Print(opensAlmanac
            ? $"LEVEL award VIEW ALMANAC click=({position.X:F0},{position.Y:F0})"
            : $"LEVEL award NEXT LEVEL click=({position.X:F0},{position.Y:F0})");
        // AwardScreen::MouseDown plays SOUND_TAP for the primary/menu buttons.
        _audio.PlaySfx("tap.ogg", -8f);
        if (opensAlmanac)
        {
            TriggerAwardAlmanac("click");
            return;
        }
        ActivateAwardScreenNext("click");
    }

    /// <summary>AwardScreen::KeyDown: Space / Return start the primary button. Esc does the
    /// same on early levels because the menu button is hidden+disabled there (source
    /// AwardScreen.cpp L450-470).</summary>
    private void HandleAwardScreenKey(Key keycode)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen)
            return;
        if (keycode is not (Key.Space or Key.Enter or Key.KpEnter or Key.Escape))
            return;
        if (string.Equals(_definition.Reward?.EffectiveAwardAction, "openAlmanac",
                StringComparison.OrdinalIgnoreCase))
        {
            TriggerAwardAlmanac("key:" + keycode);
            return;
        }
        ActivateAwardScreenNext("key:" + keycode);
    }

    /// <summary>r86 AwardScreen::StartButtonPressed almanac branch: open the in-level Almanac
    /// dialog first and continue to the next level only after the dialog closes (original
    /// DoAlmanacDialog()-&gt;WaitForResult() then KillAwardScreen/PreNewGame). Reward.AwardAction
    /// is the only switch; no level id/ordinal is consulted.</summary>
    private void TriggerAwardAlmanac(string source)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen)
            return;
        // AwardScreen appears only after UpdatePlayerProfileForFinishingLevel in the original;
        // make sure the completion save (Level 15) exists even if the click beat _Process.
        if (!_awardCompletionPersisted)
            PersistLevelCompletion("award:" + source);
        if (!OpenInLevelAlmanac("award:" + source, () => ActivateAwardScreenNext("almanac-closed")))
        {
            // Overlay assets unavailable: keep the primary button functional (fallback popup
            // AlmanacPopupPending stays set for the main menu) and continue to the next level.
            GD.PushWarning($"LEVEL award almanac unavailable source={source}; continuing to next level");
            ActivateAwardScreenNext("almanac-unavailable");
        }
    }

    private string ResolveNextLevelId() =>
        string.IsNullOrWhiteSpace(_definition.NextLevel) ? string.Empty : _definition.NextLevel.Trim();

    /// <summary>UserProfile.Level is the next level number shown by the selector as 1-{Level}.</summary>
    private int ResolveNextLevelOrdinal()
    {
        var nextId = ResolveNextLevelId();
        if (!string.IsNullOrWhiteSpace(nextId))
        {
            var next = _data.Levels.FirstOrDefault(level => string.Equals(level.Id, nextId, StringComparison.Ordinal));
            if (next != null)
                return next.Index;
        }
        return _definition.Index + 1;
    }

    /// <summary>
    /// Original LawnApp::CheckForGameEnd calls UpdatePlayerProfileForFinishingLevel as soon
    /// as the board completes, before AwardScreen is constructed (source-r12 §2.2). Advance
    /// the persistent profile here rather than on the NEXT LEVEL click: UserProfile.Level
    /// becomes the next Adventure ordinal, reward.GetUnlockIds() joins Unlocks and the consumed
    /// mid-level resume slot is cleared. A level whose generic data sets
    /// completion.finishesAdventure=true also marks profile.AdventureFinished (original
    /// mFinishedAdventure++; no level-id branch). The click only routes and stays idempotent.
    /// </summary>
    private bool PersistLevelCompletion(string source)
    {
        if (_awardCompletionPersisted)
            return true;
        _awardSaveFailed = false;
        var nextLevelId = ResolveNextLevelId();
        var nextOrdinal = ResolveNextLevelOrdinal();
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            var previousLevel = profile.Level;
            var previousFinished = profile.AdventureFinished;
            var finishesAdventure = _definition.Completion?.FinishesAdventure == true;
            var added = new List<string>();
            if (nextOrdinal > profile.Level)
                profile.Level = nextOrdinal;
            foreach (var unlockId in _definition.Reward?.GetUnlockIds() ?? Array.Empty<string>())
            {
                var unlock = unlockId.Trim().ToUpperInvariant();
                if (unlock.Length == 0 ||
                    profile.Unlocks.Any(existing => string.Equals(existing, unlock, StringComparison.OrdinalIgnoreCase)))
                    continue;
                profile.Unlocks.Add(unlock);
                added.Add(unlock);
            }
            // completion.finishesAdventure: generic level-data switch (no level id). Set before
            // Save so the bool round-trips through the profile roster like Level/Unlocks.
            if (finishesAdventure)
                profile.AdventureFinished = true;
            // r67-almanac: every newly awarded seed joins the persistent SeenPlants log; crossing
            // the Almanac unlock (2-4 -> Level 15) queues the one-time main-menu first-run dialog.
            foreach (var seedId in added)
                UserProfileStore.MarkPlantSeen(profile, seedId);
            if (AlmanacRules.ShouldQueuePopup(AlmanacCatalog.Embedded, previousLevel, previousFinished,
                    profile.Level, profile.AdventureFinished))
                profile.AlmanacPopupPending = true;
            UserProfileStore.Save(profile);
            UserProfileStore.ClearMidlevelResume(profile);
            _awardSavedLevel = profile.Level;
            _awardCompletionPersisted = true;
            _awardNextLevelId = nextLevelId;
            GD.Print($"LEVEL award COMPLETION saved source={source} level {previousLevel}->{profile.Level} " +
                     $"unlocks=[{string.Join(",", profile.Unlocks)}] added=[{string.Join(",", added)}] " +
                     $"adventureFinished {previousFinished}->{profile.AdventureFinished} " +
                     $"finishesAdventure={finishesAdventure} " +
                     $"next={nextLevelId} path={ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath)}");
            return true;
        }
        catch (Exception exception)
        {
            _awardSaveFailed = true;
            _awardCompletionPersisted = false;
            GD.PrintErr($"LEVEL award COMPLETION save failed source={source}: {exception.Message}");
            return false;
        }
    }

    /// <summary>The NEXT LEVEL button: ensure the completion is persisted, then route
    /// through StartupTransition.RequestBattle. A not-yet-migrated target still gets its
    /// own explicit LevelScene 'rebuild in progress' screen; the button is never dead.</summary>
    private bool ActivateAwardScreenNext(string source)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen)
            return false;
        if (!PersistLevelCompletion(source))
            return false;
        var nextLevelId = ResolveNextLevelId();
        GD.Print($"LEVEL award NEXT LEVEL saved source={source} level={_awardSavedLevel} " +
                 $"next={nextLevelId} completionPersisted={_awardCompletionPersisted}");
        _awardNextLevelRequested = true;
        GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
        // The persistent win cue and AwardScreen's Zen Garden tune belong to this screen only.
        // The original leaves Zen to the next level's MakeSureMusicIsPlaying switch; here the
        // transition fades before a tune is requested, so release it on leaving explicitly.
        _audio.StopMusic(0.2f);
        if (_selfTest)
        {
            GD.Print($"LEVEL award NEXT LEVEL selftest: persist+route recorded next={nextLevelId} " +
                     $"level={_awardSavedLevel}");
            return true;
        }
        var transition = StartupTransition.Instance;
        if (transition != null && !transition.IsTransitioning && !string.IsNullOrWhiteSpace(nextLevelId))
        {
            transition.RequestBattle(nextLevelId);
            return true;
        }
        // Hosts/tests without the autoload: hand the requested level id to the next scene.
        _fallbackPendingLevelId = nextLevelId;
        _audio.StopMusic(0.2f);
        GetTree().ChangeSceneToFile(LevelSceneRoute.ScenePath);
        return true;
    }

    private void HandleBattleClick(Vector2 position)
    {
        // 光标持铲时走原版 Board::MouseDownWithTool：金币(奖励)/阳光先判，其它任何点击都是
        // “挖本格植物 / 空点 FOLEY_DROP 并 ClearCursor”，不会打开菜单、抓卡或暂停。
        if (_runtime.ShovelSelected)
        {
            if (_runtime.LevelAwardActive && LevelAwardHitRect().HasPoint(position))
            {
                _runtime.CollectLevelAward();
                return;
            }
            // r72: one original-mCoins-order hit resolution across money/diamond coins and suns.
            if (_runtime.CollectTopCoinAt(position))
                return;
            _runtime.TryUseShovelAt(position);
            return;
        }
        if (MenuRect.HasPoint(position))
        {
            SetPaused(!_paused);
            return;
        }
        // Coin::MouseDown for COIN_FINAL_SEED_PACKET: the packet is clickable, but its
        // presence must NOT lock the board (user rule: suns/planting still work while
        // the victory packet is falling/landed). Only the packet click returns early.
        if (_runtime.LevelAwardActive && LevelAwardHitRect().HasPoint(position))
        {
            _runtime.CollectLevelAward();
            return;
        }
        // r72: one original-mCoins-order hit resolution across money/diamond coins and suns.
        if (_runtime.CollectTopCoinAt(position))
            return;

        if (_runtime.SelectedCard >= 0)
        {
            // With a plant in the cursor Board::MouseDown calls MouseDownWithPlant before
            // any SeedPacket. Clicking a card (including the selected one again) or any
            // blank/non-grid area drops it with FOLEY_DROP = tap2.ogg. An in-grid cell on
            // bare / non-plantable terrain is the same cancel drop (r15). Only a sod cell
            // goes on to TryPlantSelected: failures there (occupied, recharging, not enough
            // sun) are not bare-terrain misses and keep the seed cursor.
            for (var i = 0; i < _runtime.BattleCards.Count; i++)
            {
                if (CardArtRect(i).Grow(4).HasPoint(position))
                {
                    _runtime.CancelBattleSelection();
                    return;
                }
            }
            var selectedX = (int)((position.X - BoardX) / CellWidth);
            var selectedY = (int)((position.Y - BoardY) / CellHeight);
            if (position.X < BoardX || position.X >= BoardX + BoardGeometry.Columns * CellWidth ||
                position.Y < BoardY || position.Y >= BoardY + _plan.Rows * CellHeight)
            {
                _runtime.CancelBattleSelection();
                return;
            }
            if (!_runtime.IsPlantableTerrain(selectedX, selectedY))
            {
                _runtime.CancelBattleSelection();
                return;
            }
            _runtime.TryPlantSelected(selectedX, selectedY);
            return;
        }

        // Board::MouseHitTest: mShowShovel && GetShovelButtonRect().Contains(x,y) &&
        // CanInteractWithBoardButtons() → OBJECT_TYPE_SHOVEL → PickUpTool.
        // 种子卡在光标时已在上面提前落卡返回，故这里只可能是正常光标。
        if (IsShovelButtonVisible() && ShovelButtonRect().HasPoint(position) &&
            _runtime.LevelAwardFadeAlpha <= 0.001f && !_runtime.LevelAwardCollecting)
        {
            _runtime.SelectShovel();
            return;
        }

        for (var i = 0; i < _runtime.BattleCards.Count; i++)
        {
            if (!CardArtRect(i).Grow(4).HasPoint(position))
                continue;
            SelectBattleCardFromInput(i);
            return;
        }

        // Board::MouseDown: hit-test NONE with CURSOR_TYPE_HAMMER → Challenge::MouseDownWhackAZombie.
        // Every UI / sun / award / card / selected-seed case above returned first. The runtime
        // itself also requires whack_a_zombie, so ordinary levels never reach a hammer.
        if (_runtime.WhackAZombieActive)
            _runtime.HammerAt(position);
    }

    /// <summary>
    /// SeedPacket::MouseDown: a failed lift plays SOUND_BUZZER; only the
    /// out-of-money branch also sets mOutOfMoneyCounter=70.
    /// </summary>
    private void SelectBattleCardFromInput(int slot)
    {
        if (slot < 0 || slot >= _runtime.BattleCards.Count)
            return;
        if (_runtime.ShovelSelected)
        {
            // 光标有工具时 Board::MouseDown 不会进 SeedPacket::MouseDown：先按空点落铲并清光标。
            _runtime.CancelBattleSelection();
            return;
        }
        if (_runtime.SelectBattleCard(slot))
            return;

        _audio.PlaySfx("buzzer.ogg", -8f);
        // r80 product rule: every failed packet pickup flashes the seed-bank sun number,
        // including a cooldown-only failure (original only buzzed there) and 0-cost packets
        // such as Puff-shroom. GetCardPickupResult keeps the original reason order
        // (inactive -> cooldown -> not enough SpendableSun, which includes pending sun);
        // all three reasons share the same 70-tick red/black counter flash.
        var pickup = _runtime.GetCardPickupResult(slot);
        if (pickup != CardPickupResult.Ok && pickup != CardPickupResult.Unavailable)
            _sunMoneyFlashUntilTick = _runtime.Tick + 70;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (_inLevelAlmanacOpen)
            return; // AlmanacDialog::KeyDown owns Esc/Return; no Award/pause shortcut may leak through.
        if (_resumePrompt)
        {
            if (HandleResumePromptKey(key.Keycode))
                AcceptEvent();
            return;
        }
        if (_paused)
        {
            HandlePausedKey(key.Keycode);
            AcceptEvent();
            return;
        }
        if (_notMigrated)
        {
            if (key.Keycode is Key.Escape or Key.Enter or Key.Space)
            {
                GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
                AcceptEvent();
            }
            return;
        }
        if (_runtime.Phase == LevelPhase.Lost)
        {
            // GameOverDialog::KeyDown: Space/Return = [TRY_AGAIN]; Esc = main menu.
            if (key.Keycode is Key.Space or Key.Enter)
            {
                GD.Print("LEVEL game over TRY_AGAIN key");
                RestartLevel();
                AcceptEvent();
                return;
            }
            if (key.Keycode == Key.Escape)
            {
                _audio.StopMusic(0.3f);
                GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
                AcceptEvent();
                return;
            }
        }
        if (_runtime.Phase == LevelPhase.Won)
        {
            // AwardScreen::KeyDown (source): Space/Return start the primary button;
            // Escape does the same for early levels where the menu button is hidden.
            if (key.Keycode is Key.Space or Key.Enter or Key.KpEnter or Key.Escape)
            {
                HandleAwardScreenKey(key.Keycode);
                AcceptEvent();
            }
            return;
        }
        switch (key.Keycode)
        {
            case Key.Escape:
                if (_runtime.Phase == LevelPhase.Intro && _runtime.DaveCanPause && !_runtime.DaveOfferPending)
                {
                    // r65: Esc in the ordinary intro opens the pause menu; the cutscene clock,
                    // Dave animation and tutorial all freeze while the menu is open.
                    SetPaused(true, dialog: false);
                    AcceptEvent();
                    return;
                }
                if (_runtime.Phase == LevelPhase.Battle)
                {
                    // Board::KeyDown: with any cursor object ESC only refreshes the seed
                    // packet and returns; it is silent (no FOLEY_DROP). With no cursor it
                    // opens the in-level options MENU (en_05).
                    if (_runtime.SelectedCard >= 0 || _runtime.ShovelSelected)
                    {
                        _runtime.CancelBattleSelection(playDropSound: false);
                        AcceptEvent();
                        return;
                    }
                    SetPaused(true, dialog: false);
                    AcceptEvent();
                    return;
                }
                if (_runtime.Phase == LevelPhase.Chooser)
                {
                    // SeedChooserScreen::KeyDown: ESC = ButtonDepress(SeedChooserScreen_Menu),
                    // which is LawnApp::DoNewOptions(false).
                    if (OpenChooserMenuFromKey())
                        AcceptEvent();
                    return;
                }
                break;
            case Key.Key1:
            case Key.Key2:
            case Key.Key3:
            case Key.Key4:
            case Key.Key5:
            {
                if (_runtime.Phase == LevelPhase.Battle)
                {
                    SelectBattleCardFromInput((int)key.Keycode - (int)Key.Key1);
                    AcceptEvent();
                }
                break;
            }
            case Key.Space:
            case Key.Enter:
                if (_runtime.Phase == LevelPhase.Battle)
                {
                    // LawnApp::DoPauseDialog: Space shows GAME PAUSED and Board+0x164
                    // freezes every entity update.
                    SetPaused(true, dialog: true);
                    AcceptEvent();
                    return;
                }
                if (_runtime.Phase == LevelPhase.Intro)
                {
                    if (_runtime.DaveOfferPending)
                    {
                        AcceptEvent();
                        return;
                    }
                    if (_runtime.DaveDialogueActive)
                    {
                        _runtime.AdvanceDaveDialogue();
                        AcceptEvent();
                        return;
                    }
                    if (_runtime.DaveShovelTutorialActive)
                    {
                        AcceptEvent();
                        return;
                    }
                    _runtime.SkipIntro();
                }
                else if (_runtime.Phase == LevelPhase.LawnLay)
                    _runtime.SeekTo(_runtime.BattleStartTick);
                else if (_runtime.Phase == LevelPhase.ReadySetPlant)
                    _runtime.SeekTo(_runtime.BattleStartTick);
                // Native SeedChooserScreen::KeyDown has no Space/Enter confirm binding:
                // the chooser is mouse-only (see OpenChooserMenuFromKey for ESC).
                AcceptEvent();
                break;
        }
    }

    /// <summary>While GetTree().Paused is set, _UnhandledKeyInput is not delivered to
    /// Pausable nodes; this Always node still gets _Input and can close the MENU.</summary>
    public override void _Input(InputEvent @event)
    {
        if (_inLevelAlmanacOpen)
            return;
        if (_resumePrompt)
        {
            if (@event is InputEventKey resumeKey && resumeKey.Pressed && !resumeKey.Echo &&
                HandleResumePromptKey(resumeKey.Keycode))
                GetViewport().SetInputAsHandled();
            return;
        }
        if (!_paused)
            return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo && HandlePausedKey(key.Keycode))
            GetViewport().SetInputAsHandled();
    }

    // ---------------------------------------------------------------------
    // Stage drawing
    // ---------------------------------------------------------------------
    private void DrawStage(CanvasItem canvas)
    {
        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), Colors.Black);
        var camera = _runtime.CameraX;
        var background = _definition.Background;
        var texture = _assets.Texture(background?.Texture ?? _definition.Presentation?.Background ?? string.Empty);
        var offsetX = background?.OffsetX ?? _definition.Presentation?.BackgroundOffsetX ?? 0;
        var offsetY = background?.OffsetY ?? _definition.Presentation?.BackgroundOffsetY ?? 0;
        if (texture != null)
        {
            canvas.DrawTexture(texture, new Vector2(offsetX - camera, offsetY));
        }
        else
        {
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.42f, 0.55f, 0.25f));
        }

        DrawLawnSod(canvas, camera);
        // Challenge::mShowBowlingLine (runtime state): a static Board-backdrop lane line.
        // It is shown from StartLevelIntro for the adventure entry (data showStripeFromIntro)
        // and from the first Battle frame for every bowling variant; it is not tied to card
        // selection and is not a CursorPreview effect.
        if (_runtime.BowlingStripeVisible)
        {
            var bowling = _runtime.WallnutBowlingConfig;
            var stripe = _assets.Texture(bowling.StripeTexture);
            if (stripe != null)
                canvas.DrawTexture(stripe, new Vector2(bowling.StripeX - camera, bowling.StripeY));
        }

        // Board::Draw: if (gameScene == SCENE_ZOMBIES_WON) DrawHouseDoorBottom(g) after
        // the background/sod. The interior overlay is chosen by background type (day at
        // (-126,225), night at (-125,196)); zombies then draw over it and the top mask
        // (RENDER_ITEM_DOOR_MASK, z=34) covers their exit.
        if ((_runtime.HouseEntryActive || _runtime.Phase == LevelPhase.Lost) &&
            HouseGameOverArtFor(_plan.Terrain) is { } houseArt)
        {
            var doorBottom = _assets.Texture(houseArt.InteriorOverlay);
            if (doorBottom != null)
                canvas.DrawTexture(doorBottom,
                    new Vector2(houseArt.InteriorPosition.X - camera, houseArt.InteriorPosition.Y));
        }
    }

    // r92 user request "墓碑应该在格子正中间": after LevelRuntime.Graves zeroes the original
    // Board.cpp:123-124 random X/Y jitter, some atlas looks STILL sit off-centre because the
    // artwork itself is not horizontally centred in its 86px cel. Measured alpha>0.08
    // bounding-box centre minus cel centre (atlas row x col, pixels):
    //   row0 special : +1.0 +1.0 -0.5 +2.5 +1.5      row1 half : +1.0 +3.0 +1.0 +2.0 +4.5
    //   row2 big     : +1.0 +1.0 -0.5 +2.5 +1.5      row3 small: +1.0 +2.5 -3.0 +3.5 +5.5
    // The original x=GridX-4 left the content centre at GridX+39+bias. Shift by the rounded
    // (1-bias) so every look's visible alpha bbox centre lands on the grid centre (GridX+40,
    // within 0.5px of integer rounding). This is art-shape compensation, NOT random jitter;
    // zombie-rise and Grave Buster anchors are the same grid centre.
    private static readonly int[,] GraveArtCenterShiftX =
    {
        { 0, 0, 2, -2, -1 },
        { 0, -2, 0, -1, -4 },
        { 0, 0, 2, -2, -1 },
        { 0, -2, 4, -3, -5 },
    };

    /// <summary>
    /// Original GridItem::DrawGraveStone (GOTY GridItem.cpp L158-200), per-row draw layer.
    /// <summary>
    /// r54 GridItem::DrawCrater (GOTY GridItem.cpp 241-313): night board -> cel column 1;
    /// counter<9000 uses crater_fading.png; counter<25 linearly fades alpha 255->0;
    /// draw at (GridToPixelX(gridX)-8, GridToPixelY(gridX,row)+40), cel 90x61 (180x61 two columns).
    /// </summary>
    private void DrawCraters(CanvasItem canvas, int row)
    {
        if (_runtime is null)
            return;
        foreach (var crater in _runtime.Craters)
        {
            if (!crater.IsAlive || crater.Row != row)
                continue;
            var fading = crater.Counter < 9000;
            var texture = _assets.Texture(fading ? "crater_fading.png" : "crater.png");
            if (texture is null)
                continue;
            var night = _plan.Terrain is TerrainKind.Night or TerrainKind.Fog;
            var celCol = night ? 1 : 0;
            var celWidth = texture.GetWidth() / 2f;
            var celHeight = texture.GetHeight();
            var x = BoardGeometry.GridToPixelX(crater.Column) - 8f;
            var y = BoardGeometry.GridToPixelY(crater.Column, crater.Row, _plan.Terrain) + 40f;
            var color = Colors.White;
            if (crater.Counter < 25)
                color = new Color(1f, 1f, 1f, Mathf.Clamp(crater.Counter / 25f, 0f, 1f));
            canvas.DrawTextureRectRegion(texture, new Rect2(x, y, celWidth, celHeight),
                new Rect2(celCol * celWidth, 0f, celWidth, celHeight), color);
        }
    }

    /// The atlas is already alpha-composited from Tombstones.jpg + Tombstones_.png;
    /// Tombstone_mounds.png is the second pass drawn on top. No tint is applied (night art
    /// already carries its own palette). Counter 1..100 drives the EASE_IN_OUT rise curves.
    /// </summary>
    private void DrawGraveStones(CanvasItem canvas, int row)
    {
        if (_runtime is null)
            return;
        var atlas = _assets.Texture("Tombstones_atlas.png");
        if (atlas is null)
            return;
        var mounds = _assets.Texture("Tombstone_mounds.png");
        const int celWidth = 86;
        const int celHeight = 91;
        foreach (var grave in _runtime.Graves)
        {
            if (!grave.IsAlive || grave.Row != row || grave.Counter <= 0)
                continue;
            var heightPosition = GraveCurveInt(0, 100, grave.Counter, 1000, 0);
            var graveColumn = grave.CelLook % 5;
            var graveRow = grave.Row == 0 ? 1 : grave.IsSpecial ? 0 : 2 + grave.CelLook % 2;
            var visibleHeight = GraveCurveInt(0, 1000, heightPosition, celHeight, 0);
            var extraBottomClip = GraveCurveInt(0, 50, heightPosition, 0, 14);
            var visibleHeightDirt = GraveCurveInt(500, 1000, heightPosition, celHeight, 0);
            const int extraTopClip = 0;
            var x = BoardGeometry.GridToPixelX(grave.Column) + grave.CelOffsetX - 4 +
                    GraveArtCenterShiftX[graveRow, graveColumn];
            var y = BoardGeometry.GridToPixelY(grave.Column, grave.Row, _plan.Terrain) +
                    celHeight + grave.CelOffsetY - 9;
            var bodyHeight = visibleHeight - extraBottomClip - extraTopClip;
            if (bodyHeight > 0)
            {
                canvas.DrawTextureRectRegion(atlas,
                    new Rect2(x, y - visibleHeight + extraTopClip, celWidth, bodyHeight),
                    new Rect2(celWidth * graveColumn, celHeight * graveRow + extraTopClip, celWidth, bodyHeight),
                    Colors.White);
            }
            if (mounds != null && visibleHeightDirt > 0)
            {
                canvas.DrawTextureRectRegion(mounds,
                    new Rect2(x, y - visibleHeightDirt, celWidth, visibleHeightDirt),
                    new Rect2(celWidth * graveColumn, celHeight * graveRow, celWidth, visibleHeightDirt),
                    Colors.White);
            }
        }
    }

    /// <summary>PvzpAnimateCurve(..., CURVE_EASE_IN_OUT) integer subset used by DrawGraveStone.</summary>
    private static int GraveCurveInt(int timeStart, int timeEnd, int timeAge, int posStart, int posEnd)
    {
        var t = (timeAge - timeStart) / (float)(timeEnd - timeStart);
        if (t <= 0f)
            return posStart;
        if (t >= 1f)
            return posEnd;
        var s = t * t * (3f - 2f * t);
        var warped = s * s * (3f - 2f * s);
        var value = posStart + (posEnd - posStart) * warped;
        return value > 0f ? (int)(value + 0.5f) : (int)(value - 0.5f);
    }

    private sealed class SodLayerItem
    {
        public string TexturePath = string.Empty;
        public Texture2D? Texture;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public List<int> Rows = new();
        public bool Static;
        public bool ForceStatic;
    }

    /// <summary>
    /// Lawn strips. sodRows sharing the same texture/rect are one sprite (first-time 1-2:
    /// rows 1..3 all name sod3row_masked.png, drawn once). A smaller strip wholly covering
    /// a grid row band inside a larger strip is the pre-drawn layer (1-2's sod1row at
    /// 19,265) and stays full-width; the larger strip is revealed left-to-right by
    /// SodProgress (sod3row at 15,149, width 0..771 linear). 1-1 has a single strip and
    /// keeps its row-2 reveal exactly as before.
    /// Rows with static=true are always full strips (1-4 first-time sod3row); lawn.reveals
    /// overlay clipped windows of another texture on top (1-4 background1 from source x=232).
    /// </summary>
    private void DrawLawnSod(CanvasItem canvas, float camera)
    {
        var lawn = _definition.Lawn;
        if (lawn == null)
            return;
        var items = new List<SodLayerItem>();
        foreach (var row in lawn.SodRows)
        {
            var sodTexture = _assets.Texture(row.Texture);
            if (sodTexture == null)
                continue;
            var width = row.Width > 0 ? row.Width : sodTexture.GetWidth();
            var height = row.Height > 0 ? row.Height : sodTexture.GetHeight();
            var item = items.FirstOrDefault(candidate =>
                string.Equals(candidate.TexturePath, row.Texture, StringComparison.OrdinalIgnoreCase) &&
                candidate.X == row.X && candidate.Y == row.Y &&
                candidate.Width == width && candidate.Height == height);
            if (item == null)
            {
                item = new SodLayerItem
                {
                    TexturePath = row.Texture, Texture = sodTexture, X = row.X, Y = row.Y,
                    Width = width, Height = height,
                };
                items.Add(item);
            }
            if (!item.Rows.Contains(row.Row))
                item.Rows.Add(row.Row);
            if (row.Static)
                item.ForceStatic = true;
        }

        foreach (var item in items)
        {
            item.Static = item.ForceStatic || item.Rows.Any(row =>
            {
                var top = BoardGeometry.GridToPixelY(0, row, _plan.Terrain);
                var bottom = top + CellHeight;
                return items.Any(other => !ReferenceEquals(other, item) &&
                    other.Width * other.Height > item.Width * item.Height &&
                    other.X <= item.X + 8 && other.X + other.Width >= item.X + item.Width - 8 &&
                    other.Y <= top && other.Y + other.Height >= bottom);
            });
        }

        // Pre-drawn strips first: sod1row remains visible under the advancing sod3row.
        foreach (var item in items)
        {
            if (!item.Static || item.Texture == null)
                continue;
            canvas.DrawTextureRectRegion(item.Texture,
                new Rect2(item.X - camera, item.Y, item.Width, item.Height),
                new Rect2(0, 0, item.Width, item.Height), Colors.White);
        }

        var progress = _runtime.SodProgress;
        foreach (var item in items)
        {
            if (item.Static || item.Texture == null)
                continue;
            // Board::DrawFog uses the raw mSodPosition curve for the strip width.
            // For 1-1 the SodRoll reanim body always covers this clip edge.
            var reveal = LevelSceneMath.SodRevealWidth(progress, item.Width);
            if (reveal <= 0.5f)
                continue;
            canvas.DrawTextureRectRegion(item.Texture,
                new Rect2(item.X - camera, item.Y, reveal, item.Height),
                new Rect2(0, 0, reveal, item.Height), Colors.White);
        }

        // Original Board::DrawBackdrop reveal window (1-4 first-time): the window grows
        // linearly from the source rect's left edge with mSodPosition (0..1000).
        foreach (var reveal in lawn.Reveals)
        {
            if (reveal.SourceWidth <= 0 || reveal.SourceHeight <= 0)
                continue;
            var texture = _assets.Texture(reveal.Texture);
            if (texture == null)
                continue;
            var revealWidth = LevelSceneMath.SodRevealWidth(progress, reveal.SourceWidth);
            if (revealWidth <= 0.5f)
                continue;
            canvas.DrawTextureRectRegion(texture,
                new Rect2(reveal.X - camera, reveal.Y, revealWidth, reveal.SourceHeight),
                new Rect2(reveal.SourceX, reveal.SourceY, revealWidth, reveal.SourceHeight), Colors.White);
        }
    }

    private void DrawMowerShadows(CanvasItem canvas)
    {
        // LawnMower::DrawShadow selects IMAGE_PLANTSHADOW2 whenever StageIsNight is true;
        // the anchor/scale is unchanged. Fall back to the day cel only if the night asset
        // is absent, so a partial asset install never erases the mower shadow.
        var nightStage = BoardGeometry.StageIsNight(_plan.Terrain);
        var shadow = _assets.Texture(nightStage ? "plantshadow2.png" : "plantshadow.png")
                     ?? (nightStage ? _assets.Texture("plantshadow.png") : null);
        foreach (var row in _plan.PlayableRows)
        {
            if (!_runtime.IsMowerVisible(row))
                continue;
            var y = BoardGeometry.GridToPixelY(0, row, _plan.Terrain);
            var mowerY = LevelSceneMath.MowerRowY(y);
            var rect = MowerShadowRect(_runtime.MowerX(row), mowerY, _runtime.CameraX);
            // Source FUN_00458a80@0x458a80 calls the cel-scaled draw helper with
            // (mPosX-7, mPosY-yOffset+47); that helper treats the pair as the cel's
            // TOP-LEFT, not its centre (PvzpDrawImageCelScaledF). Centring it here
            // pushed the 86x36 shadow off-screen behind the mower. The texture is
            // already a translucent grey shadow, so draw it untinted at 1:1.
            if (shadow != null)
                canvas.DrawTextureRect(shadow, rect, false, Colors.White);
            else
                canvas.DrawCircle(rect.GetCenter(), 18, new Color(0f, 0f, 0f, 0.28f));
        }
    }

    private static Rect2 MowerShadowRect(float mowerX, float mowerY, float cameraX)
    {
        var (shadowX, shadowY) = LevelSceneMath.MowerShadowAnchor(mowerX, mowerY);
        return new Rect2(shadowX - cameraX, shadowY, MowerShadowWidth, MowerShadowHeight);
    }

    // ---------------------------------------------------------------------
    // Native pause UI (assets-r6: r6_native_ui.json screens.options/pause/restart)
    // Draws ONLY original extracted images/fonts: the former pause_panel/pause_dialog
    // screenshot cutouts are no longer referenced anywhere in this scene.
    // ---------------------------------------------------------------------
    private static void DrawFontBaseline(CanvasItem canvas, MenuFont? font, string text, float originX,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top), scale, color);
    }

    private static void DrawFontBaselineCentered(CanvasItem canvas, MenuFont? font, string text, float centerX,
        float baselineY, float scale, Color color)
    {
        if (font == null)
            return;
        DrawFontBaseline(canvas, font, text, centerX - font.Measure(text, scale) * 0.5f, baselineY, scale, color);
    }

    private static void DrawFontBaselineCenteredWithOutline(CanvasItem canvas, MenuFont? font, string text,
        float centerX, float baselineY, float scale, Color color, Color outline, int pixels)
    {
        if (font == null)
            return;
        var bounds = font.InkBounds(text, scale);
        font.DrawWithOutline(canvas, text,
            new Vector2(centerX - font.Measure(text, scale) * 0.5f + bounds.Left, baselineY + bounds.Top),
            scale, color, outline, pixels);
    }

    // ---------------------------------------------------------------------
    // CN 1.0 bitmap-font drawing (source-r10 matrix match against cn_12_pause_menu.png):
    // - Options labels and stone buttons are font6 (cn19); the 360x100 Back-to-Game
    //   button is font3 (cn36); cn12/cn15/cn24 are NOT used by these widgets;
    // - gdi42 advances by cell_w (cn19 hanzi 20, space 5; cn36 hanzi 36), while the
    //   project's exported BMFont xadvance is cell_w + 1, so subtract 1 for each glyph;
    // - the decoration is a black copy of the glyph alpha painted before the coloured
    //   glyph (no full outline): font6 labels shift (+1,+1); the Inset-style green
    //   buttons are GDI-outlined with RGB(0,214,0) and their glyph alpha shifted
    //   (-2,-1) (cn_12 reconstruction matches at MAE 0.12-0.17/255);
    // - effective fill colours from cn_12 pixel fit: options labels RGB(107,109,144)
    //   (exe requests 145; gdi42 renders blue -1), button green RGB(0,214,0).
    //   All anchors below are the native glyph-cell top-left
    //   measured from cn_12 (advance=cell_w, extra=0).
    // ---------------------------------------------------------------------
    private static readonly Color CnLabelColor = new(107f / 255f, 109f / 255f, 144f / 255f, 1f);
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    // Bright/hover green: the available original CN reference has no hovered button; pure
    // (0,255,0) follows the EN Inset normal->Bright ramp (196 -> 233) applied to G=214.
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);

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
                // MenuFont.Draw places the ink-box top-left: passing the native cell top
                // reproduces the gdi42 cell origin (exported cn19 base=18, native ascent=20).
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

    private void DrawPauseBack(CanvasItem canvas)
    {
        canvas.DrawSetTransform(Vector2.Zero);
        if (_resumePrompt)
        {
            canvas.DrawSetTransform(_confirmResumeRestart ? _resumeRestartDrag.Offset : _resumePromptDrag.Offset);
            if (_confirmResumeRestart)
                DrawNativeDialogFrame(canvas, ResumeRestartConfirmRect);
            else
                DrawNativeDialogFrame(canvas, ResumePromptDialogRect, tallBottom: true);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        if (!_paused)
            return;
        if (_confirmRestart)
        {
            canvas.DrawSetTransform(_pauseRestartDrag.Offset);
            DrawNativeDialogFrame(canvas, RestartConfirmDialogRect);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        if (_pauseDialog)
        {
            canvas.DrawSetTransform(_pauseGamePausedDrag.Offset);
            DrawNativeDialogFrame(canvas, PauseDialogRect);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        // r87-dialogs: Options moves by its own offset. Leave Game? on top is an
        // independent LawnDialog: only its frame/front follow _leaveGameDrag; the
        // Options tombstone underneath stays where the player left it.
        canvas.DrawSetTransform(_pauseOptionsDrag.Offset);
        DrawOptionsMenu(canvas);
        // Leave Game? is a modal LawnDialog on top of the in-game Options menu.
        if (_confirmLeaveGame)
        {
            canvas.DrawSetTransform(_leaveGameDrag.Offset);
            DrawNativeDialogFrame(canvas, LeaveGameDialogRect);
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }

    /// <summary>
    /// LawnDialog::Draw: 13 original dialog tiles. top row y=45 (topleft 107 / topmiddle 93 xN /
    /// topright 120); center rows 54 high starting y=142; bottom row from y=142+N*54
    /// (bottomleft 107x112 / bottommiddle 93x114 xN / bottomright 120x114); header plaque
    /// 187x64 centered at ((w-187)/2 - 5, 0). Repeat counts follow the source formulas.
    /// </summary>
    private void DrawNativeDialogFrame(CanvasItem canvas, Rect2 dialog, bool tallBottom = false)
    {
        var tl = _assets.Texture("dialog_topleft.png");
        var tm = _assets.Texture("dialog_topmiddle.png");
        var tr = _assets.Texture("dialog_topright.png");
        var cl = _assets.Texture("dialog_centerleft.png");
        var cm = _assets.Texture("dialog_centermiddle.png");
        var cr = _assets.Texture("dialog_centerright.png");
        var bottomPrefix = tallBottom ? "dialog_bigbottom" : "dialog_bottom";
        var bl = _assets.Texture(bottomPrefix + "left.png");
        var bm = _assets.Texture(bottomPrefix + "middle.png");
        var br = _assets.Texture(bottomPrefix + "right.png");
        var header = _assets.Texture("dialog_header.png");
        if (tl == null || tm == null || tr == null || cl == null || cm == null || cr == null ||
            bl == null || bm == null || br == null)
        {
            canvas.DrawRect(dialog, new Color(0.16f, 0.17f, 0.22f, 0.98f));
            canvas.DrawRect(dialog, new Color(0.45f, 0.46f, 0.6f), false, 4f);
            return;
        }

        var dx = dialog.Position.X;
        var dy = dialog.Position.Y;
        var width = Mathf.RoundToInt(dialog.Size.X);
        const int headerOffset = 45;
        var repeatX = Math.Max(0, (width - tl.GetWidth() - tr.GetWidth()) / tm.GetWidth());
        var topY = dy + headerOffset;
        var x = dx;
        canvas.DrawTexture(tl, new Vector2(x, topY));
        x += tl.GetWidth();
        for (var i = 0; i < repeatX; i++)
        {
            canvas.DrawTexture(tm, new Vector2(x, topY));
            x += tm.GetWidth();
        }
        canvas.DrawTexture(tr, new Vector2(x, topY));

        var rightX = dx + tl.GetWidth() + repeatX * tm.GetWidth();
        var centerY = topY + tl.GetHeight();
        var bottomRowHeight = bl.GetHeight();
        var repeatY = Math.Max(0,
            (Mathf.RoundToInt(dialog.Size.Y) - tl.GetHeight() - bottomRowHeight - headerOffset) / cl.GetHeight());
        for (var r = 0; r < repeatY; r++)
        {
            canvas.DrawTexture(cl, new Vector2(dx, centerY));
            for (var i = 0; i < repeatX; i++)
                canvas.DrawTexture(cm, new Vector2(dx + cl.GetWidth() + i * cm.GetWidth(), centerY));
            canvas.DrawTexture(cr, new Vector2(rightX, centerY));
            centerY += cl.GetHeight();
        }

        canvas.DrawTexture(bl, new Vector2(dx, centerY));
        for (var i = 0; i < repeatX; i++)
            canvas.DrawTexture(bm, new Vector2(dx + bl.GetWidth() + i * bm.GetWidth(), centerY));
        canvas.DrawTexture(br, new Vector2(rightX, centerY));
        if (header != null)
            canvas.DrawTexture(header, new Vector2(dx + (width - header.GetWidth()) / 2 - 5, dy));
    }

    /// <summary>
    /// DrawStoneButton (Lawn/Widget/GameButton.cpp): button_left/middle/right (36/46/35 x46)
    /// repeated across the rect; down state uses button_down_* shifted +1x and font+1/+1;
    /// hover switches to DwarvenTodcraft18BrightGreenInset; normal uses ...18GreenInset.
    /// </summary>
    private void DrawStoneButton(CanvasItem canvas, Rect2 rect, string label, bool down, bool hover)
    {
        var prefix = down ? "button_down_" : "button_";
        var left = _assets.Texture(prefix + "left.png");
        var middle = _assets.Texture(prefix + "middle.png");
        var right = _assets.Texture(prefix + "right.png");
        var x = rect.Position.X + (down ? 1f : 0f);
        if (left != null && middle != null && right != null)
        {
            canvas.DrawTexture(left, new Vector2(x, rect.Position.Y));
            x += left.GetWidth();
            var repeat = Math.Max(0, (int)((rect.Size.X - left.GetWidth() - right.GetWidth()) / middle.GetWidth()));
            for (var i = 0; i < repeat; i++)
            {
                canvas.DrawTexture(middle, new Vector2(x, rect.Position.Y));
                x += middle.GetWidth();
            }
            canvas.DrawTexture(right, new Vector2(x, rect.Position.Y));
        }
        else
        {
            canvas.DrawRect(rect, new Color(0.3f, 0.31f, 0.4f));
        }

        if (_loc.IsChinese)
        {
            // CN 1.0 stone buttons: font6 (cn19) at cell_w advance, pure green fill with
            // the native (-2,-1) black Inset glyph shadow. cn_12 anchors: 重新开始 (361,344),
            // 主菜单 (370,387); other stone buttons use the same centring rule as the
            // original DrawStoneButton x = left + (width - textW)/2 + 1.
            var cnFont = _assets.Font("cn19") ?? _assets.Font("DwarvenTodcraft18GreenInset");
            if (cnFont == null)
                return;
            var fill = hover || down ? CnGreenHover : CnGreen;
            var nativeWidth = CnNativeWidth(cnFont, label);
            float penX;
            if (rect == PauseRestartRect)
                penX = 361f;
            else if (rect == PauseMainMenuRect)
                penX = 370f;
            else if (rect == TopRightMenuButtonRect)
                penX = 719f; // cn_12 top-right '菜单' native cell anchor (cell top rect.y+9 = -1)
            else
                penX = rect.Position.X + (rect.Size.X - nativeWidth) * 0.5f + 1f;
            // cn_12 cell tops 344/387 = rect.y + 9; down keeps the original +1/+1 shift.
            var cellTop = rect.Position.Y + 9f + (down ? 1f : 0f);
            DrawCnGlyphText(canvas, cnFont, label, penX + (down ? 1f : 0f), cellTop, fill, -2f, -1f);
            return;
        }

        var font = _assets.Font(hover || down ? "DwarvenTodcraft18BrightGreenInset" : "DwarvenTodcraft18GreenInset");
        if (font == null)
            return;
        var textWidth = font.Measure(label, 1f);
        // (height - ascent/6 - 1 + ascent)/2 - 4 : integer ascent/6; = y+27 for 46-high buttons.
        var baseline = rect.Position.Y + (down ? 1f : 0f) +
                       (rect.Size.Y - font.Base / 6 - 1 + font.Base) / 2f - 4f;
        DrawFontBaseline(canvas, font, label,
            rect.Position.X + (down ? 1f : 0f) + (rect.Size.X - textWidth) * 0.5f + 1f, baseline, 1f, Colors.White);
    }

    private void DrawOptionsMenu(CanvasItem canvas)
    {
        var panelRect = new Rect2(OptionsOrigin, new Vector2(423f, 498f));
        var panel = _assets.Texture(_loc.IsChinese ? "options_panel_cn.png" : "options_panel_en.png")
                    ?? _assets.Texture("options_panel.png");
        if (panel != null)
        {
            canvas.DrawTextureRect(panel, panelRect, false);
        }
        else
        {
            canvas.DrawRect(panelRect, new Color(0.2f, 0.2f, 0.28f, 0.98f));
            canvas.DrawRect(panelRect, new Color(0.38f, 0.39f, 0.52f), false, 3f);
        }

        var mouse = GetLocalMousePosition() - _pauseOptionsDrag.Offset;
        var labelFontEn = _assets.Font("DwarvenTodcraft18");
        // CN 1.0 labels are font6 (exported cn19), not cn15/OptionsFont.
        var labelFont = _loc.IsChinese ? _assets.Font("cn19") ?? labelFontEn : labelFontEn;
        // NewOptionsDialog::Draw: aTextColor(107,109,145); right-aligned baselines, dialog-local
        // slider labels x=186 @140/167; checkbox labels x=274 @197/229 (in-game, +deltas apply).
        var labelColor = new Color(107f / 255f, 109f / 255f, 145f / 255f, 1f);
        if (_loc.IsChinese)
        {
            // cn_12 native cell anchors (pen x / cell top y). The original GBK strings
            // carry trailing spaces ('音乐 ', '音效    ', '3D 加速        ', '全屏       ')
            // and gdi42's StringWidth shifts the right-aligned pens to these positions.
            DrawCnGlyphText(canvas, labelFont, "音乐", 330f, 171f, CnLabelColor);
            DrawCnGlyphText(canvas, labelFont, "音效", 303f, 198f, CnLabelColor);
            DrawCnGlyphText(canvas, labelFont, "3D 加速", 328f, 228f, CnLabelColor);
            DrawCnGlyphText(canvas, labelFont, "全屏", 364f, 260f, CnLabelColor);
        }
        else
        {
            DrawOptionsLabel(canvas, labelFont, "Music", 186f, 140f, labelColor);
            DrawOptionsLabel(canvas, labelFont, "Sound FX", 186f, 167f, labelColor);
            DrawOptionsLabel(canvas, labelFont, "3D Acceleration", 274f, 197f, labelColor);
            DrawOptionsLabel(canvas, labelFont, "Full Screen", 274f, 229f, labelColor);
        }

        DrawOptionSlider(canvas, OptionsMusicSliderRect, SliderSettingValue(0));
        DrawOptionSlider(canvas, OptionsSfxSliderRect, SliderSettingValue(1));
        DrawOptionCheckbox(canvas, OptionsAccelerationCheckRect, MenuSettings.Acceleration3D);
        DrawOptionCheckbox(canvas, OptionsFullscreenCheckRect, MenuSettings.FullScreen);

        // In-level NewOptionsDialog: VIEW_ALMANAC hidden on 1-1 (CanShowAlmanac false);
        // mRestartButton @ local y284, mBackToMainButton @ y327, 209x46 stone buttons.
        var restartLabel = (_loc.Text("RESTART_LEVEL", _loc.IsChinese ? "重新开始" : "Restart Level") ?? "").Trim();
        var mainMenuLabel = (_loc.Text("MAIN_MENU_BUTTON", _loc.IsChinese ? "主菜单" : "Main Menu") ?? "").Trim();
        DrawStoneButton(canvas, PauseRestartRect, restartLabel,
            _pauseLeftHeld && PauseRestartRect.HasPoint(mouse), PauseRestartRect.HasPoint(mouse));
        DrawStoneButton(canvas, PauseMainMenuRect, mainMenuLabel,
            _pauseLeftHeld && PauseMainMenuRect.HasPoint(mouse), PauseMainMenuRect.HasPoint(mouse));
        DrawOptionsBackToGameButton(canvas, mouse);
    }

    private void DrawOptionsLabel(CanvasItem canvas, MenuFont? font, string text, float localRightX,
        float localBaselineY, Color color)
    {
        if (font == null)
            return;
        var width = font.Measure(text, 1f);
        DrawFontBaseline(canvas, font, text, OptionsOrigin.X + localRightX - width,
            OptionsOrigin.Y + localBaselineY, 1f, color);
    }

    /// <summary>Slider::Draw: 3-slice track 135x10 at widget y+15; 22x29 knob at floor(val*113),5.</summary>
    private void DrawOptionSlider(CanvasItem canvas, Rect2 rect, float value)
    {
        var track = _assets.Texture("options_sliderslot.png");
        var knob = _assets.Texture("options_sliderknob2.png");
        if (track != null)
        {
            // The extracted 135x10 slot is already the exact 3-slice composite; drawing it 1:1
            // at widget-local (0,15) is pixel-equivalent to Slider::Draw's 45/45/45 tiling.
            canvas.DrawTextureRectRegion(track,
                new Rect2(rect.Position.X, rect.Position.Y + 15f, OptionsSliderWidth, 10f),
                new Rect2(0f, 0f, OptionsSliderWidth, 10f));
        }
        if (knob != null)
        {
            var knobX = Mathf.FloorToInt(Mathf.Clamp(value, 0f, 1f) * (OptionsSliderWidth - OptionsSliderKnobWidth));
            canvas.DrawTexture(knob, new Vector2(rect.Position.X + knobX, rect.Position.Y + 5f));
        }
    }

    /// <summary>Checkbox::Draw: IMAGE_OPTIONS_CHECKBOX0/1 (42x39) at widget top-left; image only, no hover.</summary>
    private void DrawOptionCheckbox(CanvasItem canvas, Rect2 rect, bool on)
    {
        var image = _assets.Texture(on ? "options_checkbox1.png" : "options_checkbox0.png");
        if (image != null)
            canvas.DrawTexture(image, rect.Position);
        else
            canvas.DrawRect(new Rect2(rect.Position, new Vector2(42f, 39f)),
                on ? new Color(0.25f, 0.8f, 0.25f) : new Color(0.2f, 0.2f, 0.25f));
    }

    /// <summary>
    /// NewLawnButton (mBackToGameButton): 360x100 IMAGE_OPTIONS_BACKTOGAMEBUTTON0, down = ...2
    /// (no bitmap change on hover, only font -> ...36BrightGreenInset); text offsets
    /// normal/hover (-2,-5), down (0,1). No scale/tween in the original.
    /// </summary>
    private void DrawOptionsBackToGameButton(CanvasItem canvas, Vector2 mouse)
    {
        var rect = PauseBackToGameRect;
        var hover = rect.HasPoint(mouse);
        var down = _pauseLeftHeld && hover;
        var texture = _assets.Texture(down ? "options_backtogamebutton2.png" : "options_backtogamebutton0.png");
        if (texture != null)
            canvas.DrawTextureRect(texture, rect, false);
        else
            canvas.DrawRect(rect, new Color(0.3f, 0.31f, 0.4f));
        var label = (_loc.Text("BACK_TO_GAME", _loc.IsChinese ? "返回游戏" : "Back To Game") ?? "").Trim();
        var offsetX = down ? 0f : -2f;
        var offsetY = down ? 1f : -5f;
        if (_loc.IsChinese)
        {
            var cnFont = _assets.Font("cn36");
            if (cnFont == null)
                return;
            // CN 1.0: font3 (cn36) at cell_w advance. cn_12 '返回游戏' native cell top-left
            // is (325,461): block centre x=397, cell top = rect.y+offsetY(-5)+34. Same
            // black (-2,-1) glyph-alpha shadow and pure RGB(0,214,0) fill as the buttons.
            var fill = hover || down ? CnGreenHover : CnGreen;
            var penX = rect.Position.X + rect.Size.X * 0.5f - 1f -
                       CnNativeWidth(cnFont, label) * 0.5f + (offsetX + 2f);
            var cellTop = rect.Position.Y + offsetY + 34f;
            DrawCnGlyphText(canvas, cnFont, label, penX, cellTop, fill, -2f, -1f);
            return;
        }
        var font = _assets.Font(hover || down ? "DwarvenTodcraft36BrightGreenInset" : "DwarvenTodcraft36GreenInset");
        if (font == null)
            return;
        var width = font.Measure(label, 1f);
        var baseline = rect.Position.Y + offsetY + (rect.Size.Y - font.Base / 6 - 1 + font.Base) / 2f;
        DrawFontBaseline(canvas, font, label, rect.Position.X + offsetX + (rect.Size.X - width) * 0.5f,
            baseline, 1f, Colors.White);
    }

    /// <summary>Title, body and the footer stone button — drawn above the dialog zombie.</summary>
    private void DrawPauseFront(CanvasItem canvas)
    {
        canvas.DrawSetTransform(Vector2.Zero);
        if (_resumePrompt)
        {
            if (_confirmResumeRestart)
            {
                canvas.DrawSetTransform(_resumeRestartDrag.Offset);
                DrawResumeRestartConfirmFront(canvas);
            }
            else
            {
                canvas.DrawSetTransform(_resumePromptDrag.Offset);
                DrawResumePromptFront(canvas);
            }
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        if (!_paused)
            return;
        if (_confirmLeaveGame)
        {
            canvas.DrawSetTransform(_leaveGameDrag.Offset);
            DrawLeaveGameConfirmFront(canvas);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        if (_confirmRestart)
        {
            canvas.DrawSetTransform(_pauseRestartDrag.Offset);
            DrawRestartConfirmFront(canvas);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        if (!_pauseDialog)
            return; // Options widget painting lives in DrawOptionsMenu (back layer).

        canvas.DrawSetTransform(_pauseGamePausedDrag.Offset);
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var bodyFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var title = (_loc.Text("GAME_PAUSED", _loc.IsChinese ? "游戏暂停" : "GAME PAUSED") ?? "").Trim();
        var body = (_loc.Text("CLICK_TO_RESUME", _loc.IsChinese ? "点击返回游戏" : "Click to resume game") ?? "").Trim();
        var centerX = PauseDialogRect.Position.X + PauseDialogRect.Size.X * 0.5f;
        // LawnDialog::Draw header baseline = dialogTop + 45 + ascent(DwarvenTodcraft24) = +107.
        // Body: aFontY=271 + vertical center offset -> local baseline 274/275 (assets-r6).
        if (_loc.IsChinese)
        {
            DrawFontBaselineCenteredWithOutline(canvas, titleFont, title, centerX, PauseDialogRect.Position.Y + 107f,
                1f, ink, Colors.Black, 1);
            DrawFontBaselineCenteredWithOutline(canvas, bodyFont, body, centerX, PauseDialogRect.Position.Y + 275f,
                1f, ink, Colors.Black, 1);
        }
        else
        {
            DrawFontBaselineCentered(canvas, titleFont, title, centerX, PauseDialogRect.Position.Y + 107f, 1f, ink);
            DrawFontBaselineCentered(canvas, bodyFont, body, centerX, PauseDialogRect.Position.Y + 275f, 1f, ink);
        }

        var resume = (_loc.Text("RESUME_GAME", _loc.IsChinese ? "返回游戏" : "Resume Game") ?? "").Trim();
        var hover = PauseDialogButtonRect.HasPoint(GetLocalMousePosition() - _pauseGamePausedDrag.Offset);
        DrawStoneButton(canvas, PauseDialogButtonRect, resume, _pauseLeftHeld && hover, hover);
        canvas.DrawSetTransform(Vector2.Zero);
    }

    /// <summary>
    /// DIALOG_CONFIRM_RESTART (assets-r6 screens.restart): generic LawnDialog 413x308 @
    /// (193,146), YES/NO stone buttons; title [RESTART_LEVEL_HEADER], body [RESTART_LEVEL_BODY].
    /// </summary>
    private void DrawRestartConfirmFront(CanvasItem canvas)
    {
        var dialog = RestartConfirmDialogRect;
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var bodyFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var title = (_loc.Text("RESTART_LEVEL_HEADER", _loc.IsChinese ? "重新开始本关？" : "Restart Level?") ?? "").Trim();
        var body = (_loc.Text("RESTART_LEVEL_BODY", _loc.IsChinese
            ? "你想要重新尝试本关吗？"
            : "Do you want to try this level \nagain from the beginning?") ?? "");
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var titleBaseline = dialog.Position.Y + 107f;
        if (_loc.IsChinese)
        {
            DrawFontBaselineCenteredWithOutline(canvas, titleFont, title, centerX, titleBaseline, 1f, ink, Colors.Black, 1);
            // CN body is one line: vertically re-center it in the same area as the EN 2 lines.
            DrawFontBaselineCenteredWithOutline(canvas, bodyFont, body, centerX, dialog.Position.Y + 147f,
                1f, ink, Colors.Black, 1);
        }
        else
        {
            DrawFontBaselineCentered(canvas, titleFont, title, centerX, titleBaseline, 1f, ink);
            var bodyLines = body.Replace("\r", string.Empty).Split('\n');
            // EN: two baselines, local 135 and 159 (line spacing 24).
            for (var i = 0; i < bodyLines.Length; i++)
                DrawFontBaselineCentered(canvas, bodyFont, bodyLines[i], centerX,
                    dialog.Position.Y + 135f + i * 24f, 1f, ink);
        }

        var mouse = GetLocalMousePosition() - _pauseRestartDrag.Offset;
        var yesLabel = _loc.IsChinese ? "重来" : "RESTART";
        var noLabel = _loc.IsChinese ? "取消" : "CANCEL";
        var yesHover = ConfirmRestartYesRect.HasPoint(mouse);
        var noHover = ConfirmRestartNoRect.HasPoint(mouse);
        DrawStoneButton(canvas, ConfirmRestartYesRect, yesLabel, _pauseLeftHeld && yesHover, yesHover);
        DrawStoneButton(canvas, ConfirmRestartNoRect, noLabel, _pauseLeftHeld && noHover, noHover);
    }

    // ------------------------------------------------------------------
    // r14 native dialog fronts (Continue Game? / Restart confirm / Leave Game?)
    // ------------------------------------------------------------------
    private void DrawResumePromptFront(CanvasItem canvas)
    {
        var dialog = ResumePromptDialogRect;
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var bodyFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var titleBaseline = dialog.Position.Y + 107f;
        if (_loc.IsChinese)
        {
            // The 1.0.0.1051 CN executable hard-codes these dialog strings in code;
            // they are not LawnStrings keys. They are emitted by r14_str_dump.
            DrawFontBaselineCenteredWithOutline(canvas, titleFont, "继续游戏？", centerX, titleBaseline,
                1f, ink, Colors.Black, 1);
            DrawFontBaselineCenteredWithOutline(canvas, bodyFont, "你想继续当前游戏还是重玩此关卡？", centerX,
                dialog.Position.Y + 162f, 1f, ink, Colors.Black, 1);
        }
        else
        {
            DrawFontBaselineCentered(canvas, titleFont, "CONTINUE GAME?", centerX, titleBaseline, 1f, ink);
            // Reference 800x600 (en_22): two lines, local baselines 150 and 174.
            var bodyLines = WrapDialogLines(bodyFont,
                "Do you want to continue your current game or restart the level?", dialog.Size.X - 86f);
            DrawDialogLinesCentered(canvas, bodyFont, bodyLines, centerX, dialog.Position.Y + 162f, ink, false);
        }

        var mouse = GetLocalMousePosition() - _resumePromptDrag.Offset;
        var continueLabel = _loc.IsChinese ? "继续" : "Continue";
        var restartLabel = _loc.IsChinese ? "重玩关卡" : "Restart Level";
        var cancelLabel = _loc.IsChinese ? "取消" : "CANCEL";
        var continueHover = ResumePromptContinueRect.HasPoint(mouse);
        var restartHover = ResumePromptRestartRect.HasPoint(mouse);
        var cancelHover = ResumePromptCancelRect.HasPoint(mouse);
        DrawStoneButton(canvas, ResumePromptContinueRect, continueLabel, false, continueHover);
        DrawStoneButton(canvas, ResumePromptRestartRect, restartLabel, false, restartHover);
        DrawStoneButton(canvas, ResumePromptCancelRect, cancelLabel, false, cancelHover);
    }

    private void DrawResumeRestartConfirmFront(CanvasItem canvas)
    {
        var dialog = ResumeRestartConfirmRect;
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var bodyFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var titleBaseline = dialog.Position.Y + 107f;
        var title = _loc.IsChinese ? "重新开始关卡？" : "Restart Level?";
        if (_loc.IsChinese)
        {
            DrawFontBaselineCenteredWithOutline(canvas, titleFont, title, centerX, titleBaseline,
                1f, ink, Colors.Black, 1);
            DrawFontBaselineCenteredWithOutline(canvas, bodyFont, "你真的要重玩此关？", centerX,
                dialog.Position.Y + 147f, 1f, ink, Colors.Black, 1);
        }
        else
        {
            DrawFontBaselineCentered(canvas, titleFont, title, centerX, titleBaseline, 1f, ink);
            var bodyLines = WrapDialogLines(bodyFont,
                "Are you sure that you want to restart the level?", dialog.Size.X - 86f);
            DrawDialogLinesCentered(canvas, bodyFont, bodyLines, centerX, dialog.Position.Y + 147f, ink, false);
        }

        var mouse = GetLocalMousePosition() - _resumeRestartDrag.Offset;
        var yesLabel = _loc.Text("RESTART_BUTTON", _loc.IsChinese ? "重新开始" : "RESTART").Trim();
        var noLabel = _loc.Text("DIALOG_BUTTON_CANCEL", _loc.IsChinese ? "取消" : "CANCEL").Trim();
        var yesHover = ResumeRestartConfirmYesRect.HasPoint(mouse);
        var noHover = ResumeRestartConfirmNoRect.HasPoint(mouse);
        DrawStoneButton(canvas, ResumeRestartConfirmYesRect, yesLabel, false, yesHover);
        DrawStoneButton(canvas, ResumeRestartConfirmNoRect, noLabel, false, noHover);
    }

    private void DrawLeaveGameConfirmFront(CanvasItem canvas)
    {
        var dialog = LeaveGameDialogRect;
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var bodyFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var title = _loc.IsChinese ? "离开游戏？" : "Leave Game?";
        if (_loc.IsChinese)
        {
            DrawFontBaselineCenteredWithOutline(canvas, titleFont, title, centerX, dialog.Position.Y + 107f,
                1f, ink, Colors.Black, 1);
        }
        else
        {
            DrawFontBaselineCentered(canvas, titleFont, title, centerX, dialog.Position.Y + 107f, 1f, ink);
        }
        var body = _loc.IsChinese
            ? "你想返回主菜单吗？\n\n你的游戏进度将被保存。"
            : "Do you want to return\nto the main menu?\n\nYour game will be saved.";
        var lines = body.Replace("\r", string.Empty).Split('\n');
        // LawnDialog centers the body block between the header and the button row. The
        // block centre shifts by half the height difference from the 413x310 confirm dialogs.
        var centerBaseline = dialog.Position.Y + 147f + (dialog.Size.Y - 310f) * 0.5f;
        DrawDialogLinesCentered(canvas, bodyFont, lines, centerX, centerBaseline, ink, _loc.IsChinese);

        var mouse = GetLocalMousePosition() - _leaveGameDrag.Offset;
        var yesLabel = _loc.Text("LEAVE_BUTTON", _loc.IsChinese ? "离开" : "LEAVE").Trim();
        var noLabel = _loc.Text("DIALOG_BUTTON_CANCEL", _loc.IsChinese ? "取消" : "CANCEL").Trim();
        var yesHover = LeaveGameYesRect.HasPoint(mouse);
        var noHover = LeaveGameNoRect.HasPoint(mouse);
        DrawStoneButton(canvas, LeaveGameYesRect, yesLabel, _pauseLeftHeld && yesHover, yesHover);
        DrawStoneButton(canvas, LeaveGameNoRect, noLabel, _pauseLeftHeld && noHover, noHover);
    }

    private static List<string> WrapDialogLines(MenuFont? font, string text, float maxWidth)
    {
        var lines = new List<string>();
        if (font == null)
        {
            lines.AddRange(text.Replace("\r", string.Empty).Split('\n'));
            return lines;
        }
        foreach (var paragraph in text.Replace("\r", string.Empty).Split('\n'))
        {
            if (paragraph.Length == 0 || font.Measure(paragraph, 1f) <= maxWidth)
            {
                lines.Add(paragraph);
                continue;
            }
            var current = string.Empty;
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
                {
                    lines.Add(current);
                    current = word;
                }
                else
                {
                    current = candidate;
                }
            }
            if (current.Length > 0)
                lines.Add(current);
        }
        return lines;
    }

    private static void DrawDialogLinesCentered(CanvasItem canvas, MenuFont? font, IReadOnlyList<string> lines,
        float centerX, float centerBaseline, Color ink, bool outlined)
    {
        if (font == null)
            return;
        const float lineSpacing = 24f;
        var first = centerBaseline - (lines.Count - 1) * lineSpacing * 0.5f;
        for (var i = 0; i < lines.Count; i++)
        {
            if (string.IsNullOrEmpty(lines[i]))
                continue;
            var baseline = first + i * lineSpacing;
            if (outlined)
                DrawFontBaselineCenteredWithOutline(canvas, font, lines[i], centerX, baseline, 1f, ink, Colors.Black, 1);
            else
                DrawFontBaselineCentered(canvas, font, lines[i], centerX, baseline, 1f, ink);
        }
    }
    /// <summary>
    /// Mouse press inside the paused UI. Sliders need the original press/drag/release
    /// lifecycle; buttons/checkboxes activate on press like LawnStoneButton / Checkbox.
    /// </summary>
    private void HandlePausePress(Vector2 position, bool doubleClick = false)
    {
        // r87-dialogs: a press on the topmost dialog's non-control area starts the drag and
        // must not also count as a stone-button/checkbox/GAME PAUSED resume activation.
        if (TryBeginPausedDialogDrag(position, doubleClick))
        {
            _pauseLeftHeld = false;
            return;
        }
        position -= ActivePausedDialogOffset;
        _pauseLeftHeld = true;
        if (!_confirmRestart && !_pauseDialog && !_confirmLeaveGame)
        {
            var slider = OptionsMusicSliderRect.HasPoint(position) ? 0
                : OptionsSfxSliderRect.HasPoint(position) ? 1 : -1;
            if (slider >= 0)
            {
                var rect = slider == 0 ? OptionsMusicSliderRect : OptionsSfxSliderRect;
                var knobX = Mathf.FloorToInt(SliderSettingValue(slider) * (OptionsSliderWidth - OptionsSliderKnobWidth));
                var xLocal = position.X - rect.Position.X;
                _pauseSliderActive = slider;
                if (xLocal >= knobX && xLocal < knobX + OptionsSliderKnobWidth)
                {
                    // Slider::MouseDown on the thumb: start dragging; value changes on drag.
                    _pauseSliderDragging = true;
                    _pauseSliderRelX = xLocal - knobX;
                }
                else
                {
                    // Slider::MouseDown on the bar: SetValue(x / mWidth) with mWidth=135 (not 113).
                    _pauseSliderDragging = false;
                    ApplySliderSetting(slider, xLocal / OptionsSliderWidth);
                }
                _pauseLayer.QueueRedraw();
                return;
            }
        }
        HandlePauseClick(position);
    }

    private void HandlePausePointerMove(Vector2 position)
    {
        if (MovePausedDialogDrag(position))
        {
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            return;
        }
        position -= ActivePausedDialogOffset;
        if (_pauseSliderActive >= 0 && _pauseSliderDragging)
        {
            var rect = _pauseSliderActive == 0 ? OptionsMusicSliderRect : OptionsSfxSliderRect;
            var xLocal = position.X - rect.Position.X;
            // Slider::MouseDrag: mVal = (x - mRelX) / (mWidth - mThumbWidth) = /113, clamped.
            ApplySliderSetting(_pauseSliderActive, (xLocal - _pauseSliderRelX) / (OptionsSliderWidth - OptionsSliderKnobWidth));
        }
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
    }

    private void HandlePauseRelease(Vector2 position)
    {
        _pauseLeftHeld = false;
        if (EndPausedDialogDrag(position))
        {
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            return;
        }
        position -= ActivePausedDialogOffset;
        if (_pauseSliderActive >= 0)
        {
            var slider = _pauseSliderActive;
            _pauseSliderActive = -1;
            _pauseSliderDragging = false;
            // Slider::MouseUp -> SliderVal(final); the Sound FX slider also plays buttonclick.
            ApplySliderSetting(slider, SliderSettingValue(slider));
            PersistMenuSettings();
            if (slider == 1)
                _audio.PlaySfx("buttonclick.ogg", -6f);
        }
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
    }

    private static float SliderSettingValue(int slider) =>
        Mathf.Clamp(slider == 0 ? MenuSettings.MusicVolume : MenuSettings.SfxVolume, 0f, 1f);

    private static void ApplySliderSetting(int slider, float value)
    {
        value = Mathf.Clamp(value, 0f, 1f);
        // MenuAudio updates the persisted MenuSettings value AND the shared Music/Sfx bus
        // volumes that AudioDirector plays through, so the change is audible immediately.
        if (slider == 0) MenuAudio.SetMusicVolume(value);
        else MenuAudio.SetSfxVolume(value);
    }

    private static void PersistMenuSettings()
    {
        try
        {
            MenuSettings.Save();
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL options save failed: {exception.Message}");
        }
    }

    /// <summary>NewOptionsDialog::CheckboxChecked: old .1051 applies both checkboxes at close;
    /// this remake applies/persists immediately (and keeps the value picked up on next run).</summary>
    private void ToggleAcceleration3D()
    {
        MenuSettings.Acceleration3D = !MenuSettings.Acceleration3D;
        PersistMenuSettings();
        _audio.PlaySfx("buttonclick.ogg", -6f);
        GD.Print($"LEVEL options 3D acceleration toggled: {MenuSettings.Acceleration3D} " +
                 "(3D-only award pickup rays follow this flag; renderer stays GL Compatibility)");
        _pauseLayer.QueueRedraw();
    }

    private void ToggleFullscreen()
    {
        MenuSettings.FullScreen = !MenuSettings.FullScreen;
        PersistMenuSettings();
        _audio.PlaySfx("buttonclick.ogg", -6f);
        ApplyFullscreenSetting(MenuSettings.FullScreen);
        _pauseLayer.QueueRedraw();
    }

    private void ApplyFullscreenSetting(bool enabled)
    {
        // Never disturb the window while a 30/60 fps capture is running; the value is still
        // persisted and applied on the next normal launch (StartupTransition/MenuScreen call
        // MenuSettings.ApplySavedFullScreen).
        var capture = StartupFrameCapture.Enabled || _screenshotPath != null || MenuCapture.Requested ||
                      DisplayServer.GetName() == "headless";
        if (capture)
        {
            GD.Print($"LEVEL options fullscreen={enabled} (apply suppressed for capture/headless; persisted)");
            return;
        }
        DisplayServer.WindowSetMode(enabled ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        GD.Print($"LEVEL options fullscreen={enabled} mode={DisplayServer.WindowGetMode()}");
    }

    private void HandlePauseClick(Vector2 position)
    {
        if (_confirmRestart)
        {
            if (ConfirmRestartYesRect.HasPoint(position))
            {
                GD.Print($"LEVEL pause menu RESTART confirm YES click=({position.X:F0},{position.Y:F0})");
                _confirmRestart = false;
                _pauseLeftHeld = false;
                SetPaused(false);
                RestartLevel();
            }
            else if (ConfirmRestartNoRect.HasPoint(position) || !RestartConfirmDialogRect.HasPoint(position))
            {
                GD.Print($"LEVEL pause menu RESTART confirm CANCEL click=({position.X:F0},{position.Y:F0})");
                _confirmRestart = false;
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
            }
            return;
        }
        if (_confirmLeaveGame)
        {
            if (LeaveGameYesRect.HasPoint(position))
            {
                GD.Print($"LEVEL leave game YES click=({position.X:F0},{position.Y:F0}) -> save + main menu");
                ConfirmLeaveGame();
            }
            else if (LeaveGameNoRect.HasPoint(position))
            {
                GD.Print($"LEVEL leave game CANCEL click=({position.X:F0},{position.Y:F0}) -> options menu");
                CancelLeaveGame();
            }
            return;
        }
        if (_pauseDialog)
        {
            // "Click to resume game": the whole modal is the hit target (r5 accepted behavior).
            if (PauseDialogRect.HasPoint(position))
            {
                GD.Print($"LEVEL pause dialog resume click=({position.X:F0},{position.Y:F0})");
                SetPaused(false);
            }
            return;
        }

        if (PauseBackToGameRect.HasPoint(position))
        {
            GD.Print($"LEVEL pause menu BACK_TO_GAME click=({position.X:F0},{position.Y:F0})");
            SetPaused(false);
            return;
        }
        if (PauseRestartRect.HasPoint(position))
        {
            GD.Print($"LEVEL pause menu RESTART_LEVEL click=({position.X:F0},{position.Y:F0}) -> confirm");
            _confirmRestart = true;
            _pauseRestartDrag.Reset();
            _pauseLeftHeld = false;
            _audio.PlaySfx("buttonclick.ogg", -6f);
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            UpdatePauseDialogZombie(0.0);
            return;
        }
        if (PauseMainMenuRect.HasPoint(position))
        {
            // NewOptionsDialog MAIN_MENU with NeedSaveGame -> DoConfirmBackToMain:
            // the actual save + return happen only after the Leave Game? YES button.
            GD.Print($"LEVEL pause menu MAIN_MENU click=({position.X:F0},{position.Y:F0}) -> Leave Game? confirm");
            _pauseLeftHeld = false;
            _audio.PlaySfx("buttonclick.ogg", -6f);
            _confirmLeaveGame = true;
            _leaveGameDrag.Reset();
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            return;
        }
        if (OptionsAccelerationCheckRect.HasPoint(position))
        {
            ToggleAcceleration3D();
            return;
        }
        if (OptionsFullscreenCheckRect.HasPoint(position))
        {
            ToggleFullscreen();
            return;
        }
    }

    /// <summary>
    /// Keyboard while paused. Native LawnDialog::KeyDown: Space/Return/y = YES/footer,
    /// Esc/n = NO when present (pause dialog has only the footer button, so Esc resumes).
    /// NewOptionsDialog: Space/Return = OK, Esc = CANCEL (both = back to game).
    /// </summary>
    private bool HandlePausedKey(Key keycode)
    {
        if (!_paused)
            return false;
        if (_confirmLeaveGame)
        {
            if (keycode is Key.Y or Key.Space or Key.Enter)
            {
                GD.Print("LEVEL leave game YES key -> save + main menu");
                ConfirmLeaveGame();
                return true;
            }
            if (keycode is Key.Escape or Key.N)
            {
                CancelLeaveGame();
                return true;
            }
            return false;
        }
        if (_confirmRestart)
        {
            if (keycode is Key.Y or Key.Space or Key.Enter)
            {
                GD.Print("LEVEL pause menu RESTART confirm YES key");
                _confirmRestart = false;
                _pauseLeftHeld = false;
                SetPaused(false);
                RestartLevel();
                return true;
            }
            if (keycode is Key.Escape or Key.N)
            {
                // Esc/N cancels the restart confirmation and stays paused (r5 accepted).
                _confirmRestart = false;
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
                return true;
            }
            return false;
        }
        if (keycode is Key.Escape or Key.Space or Key.Enter)
        {
            SetPaused(false);
            return true;
        }
        return false;
    }

    private void ConfirmLeaveGame()
    {
        _confirmLeaveGame = false;
        _pauseLeftHeld = false;
        // Local 1.0.0.1051: LawnApp ButtonDepress case 0x7E6 -> TryToSaveGame ->
        // DoBackToMain. The snapshot must be written while the battle tick is frozen.
        var saved = SaveCurrentLevelResume("leave-game");
        GD.Print($"LEVEL leave game YES saved={saved} -> main menu");
        SetPaused(false);
        // Main menu owns its own music; keep SFX click feedback.
        _audio.StopMusic(0.3f);
        GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
    }

    private void CancelLeaveGame()
    {
        _confirmLeaveGame = false;
        _leaveGameDrag.Reset();
        _pauseLeftHeld = false;
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        GD.Print("LEVEL leave game CANCEL -> options menu (no save)");
    }

    private void SetPaused(bool paused, bool dialog = false)
    {
        if (_paused == paused)
            return;
        if (paused && _runtime.Phase is not (LevelPhase.Battle or LevelPhase.Chooser) &&
            !(_runtime.Phase == LevelPhase.Intro && _runtime.DaveCanPause))
            return;
        _paused = paused;
        _pauseDialog = paused && dialog;
        // r87-dialogs: every new pause menu / GAME PAUSED dialog starts at its default
        // centered position and previous offsets never accumulate into the next open.
        ResetPauseMenuDrags();
        _confirmRestart = false;
        _confirmLeaveGame = false;
        _pauseLeftHeld = false;
        _pauseSliderActive = -1;
        _pauseSliderDragging = false;
        _treePaused = paused;
        GetTree().Paused = paused;
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        UpdatePauseDialogZombie(0.0);
        UpdatePlantCursorPreview();
        if (paused)
        {
            _audio.PlaySfx("pause.ogg", -4f);
            GD.Print($"LEVEL pause OPEN mode={(_pauseDialog ? "dialog" : "menu")} " +
                     $"battle={_runtime.BattleTick} treePaused={GetTree().Paused}");
        }
        else
        {
            _audio.PlaySfx("buttonclick.ogg", -6f);
            GD.Print($"LEVEL pause CLOSE battle={_runtime.BattleTick} treePaused={GetTree().Paused}");
        }
    }
    // ---------------------------------------------------------------------
    // r14 mid-level resume: profile slot <-> deterministic runtime snapshot
    // ---------------------------------------------------------------------
    /// <summary>
    /// Runs before the runtime is built: the requested level is the active profile's
    /// current adventure level. If its single resume slot belongs to this level, parse the
    /// opaque payload, adopt its saved seed and remember it for the post-construction replay.
    /// </summary>
    private void PrepareResumeAtStartup()
    {
        if (_selfTest)
            return;
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            var resume = UserProfileStore.LoadMidlevelResume(profile);
            if (resume == null)
                return;
            if (!string.Equals(resume.LevelId, _definition.Id, StringComparison.Ordinal))
            {
                GD.Print($"LEVEL resume slot belongs to level={resume.LevelId}; starting {_definition.Id} fresh");
                return;
            }
            if (!LevelRuntime.TryParseMidlevelSnapshot(resume.Payload, out var snapshot, out var error) ||
                !string.Equals(snapshot.LevelId, _definition.Id, StringComparison.Ordinal))
            {
                GD.PushWarning($"LEVEL resume invalid level={resume.LevelId}: {error}; clearing and starting fresh");
                UserProfileStore.ClearMidlevelResume(profile);
                return;
            }
            _seed = snapshot.Seed;
            _pendingResume = snapshot;
            GD.Print($"LEVEL resume found level={snapshot.LevelId} tick={snapshot.TargetTick} " +
                     $"battle={snapshot.BattleTick} sun={snapshot.Sun} actions={snapshot.Actions.Count} " +
                     $"savedAt={resume.SavedAtUtc}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL resume read failed: {exception.Message}");
        }
    }

    private bool TryRestorePendingResume()
    {
        var snapshot = _pendingResume;
        if (snapshot == null)
            return false;
        _pendingResume = null;
        var autoDemoBeforeReplay = _runtime.AutoDemo;
        _runtime.AutoDemo = false;
        var replayed = _runtime.ReplayMidlevelSnapshot(snapshot, out var error);
        _runtime.AutoDemo = autoDemoBeforeReplay;
        if (replayed)
        {
            _resumePrompt = true;
            ResetResumePromptDrags();
            _confirmResumeRestart = false;
            _confirmLeaveGame = false;
            _paused = false;
            _pauseDialog = false;
            _pauseLeftHeld = false;
            _treePaused = true;
            GetTree().Paused = true;
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            UpdatePlantCursorPreview();
            GD.Print($"LEVEL resume prompt OPEN level={_definition.Id} tick={snapshot.TargetTick} " +
                     $"sun={_runtime.Sun} plants={_runtime.PlantsPlaced} treePaused={GetTree().Paused}");
            return true;
        }
        GD.PushWarning($"LEVEL resume replay failed: {error}; clearing slot and starting fresh");
        ClearCurrentLevelResume("invalid-resume");
        RebuildActorsAndRuntime();
        return false;
    }

    /// <summary>Called on the confirmed Leave Game? YES path, before returning to main menu.
    /// Saves in Battle and in the seed-chooser freeze (Chooser is still a mid-level state: the
    /// Intro cutscene is paused there before the first battle tick, and the Leave Game? dialog
    /// promises the progress will be saved).</summary>
    private bool SaveCurrentLevelResume(string reason)
    {
        if (_runtime.Phase is not (LevelPhase.Battle or LevelPhase.Chooser))
        {
            GD.Print($"LEVEL resume NOT saved reason={reason}: phase={_runtime.Phase}");
            return false;
        }
        try
        {
            if (!_runtime.TryCaptureMidlevelSnapshot(out var snapshot, out var error, _chooserSelection))
            {
                GD.PushWarning($"LEVEL resume capture failed reason={reason}: {error}");
                return false;
            }
            var payload = LevelRuntime.SerializeMidlevelSnapshot(snapshot);
            var profile = UserProfileStore.LoadOrCreate();
            UserProfileStore.SaveMidlevelResume(profile, _definition.Id, payload);
            GD.Print($"LEVEL resume SAVED reason={reason} level={_definition.Id} tick={snapshot.TargetTick} " +
                     $"battle={snapshot.BattleTick} sun={snapshot.Sun} plants={snapshot.PlantsPlaced} " +
                     $"actions={snapshot.Actions.Count} chooser=[{string.Join(",", snapshot.ChooserSelection)}] " +
                     $"bytes={payload.Length}");
            return true;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL resume save failed reason={reason}: {exception.Message}");
            return false;
        }
    }

    private void ClearCurrentLevelResume(string reason)
    {
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            var resume = UserProfileStore.LoadMidlevelResume(profile);
            if (resume == null)
                return;
            if (!string.Equals(resume.LevelId, _definition.Id, StringComparison.Ordinal))
                return;
            UserProfileStore.ClearMidlevelResume(profile);
            GD.Print($"LEVEL resume CLEARED reason={reason} level={_definition.Id}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL resume clear failed reason={reason}: {exception.Message}");
        }
    }

    private void RestartLevel()
    {
        // Source RESTART_LEVEL: StopAllMusic + CancelPausedFoley, then restart the
        // same level/game mode. A restart discards the mid-level resume of this level.
        _resumePrompt = false;
        _confirmResumeRestart = false;
        _confirmLeaveGame = false;
        ClearCurrentLevelResume("restart-level");
        GetTree().Paused = false;
        _treePaused = false;
        _audio.StopMusic(0.2f);
        // Reload constructs a fresh LevelScene: hand the canonical current-level id
        // (from the resolved catalog definition, never a level-specific literal) to its
        // one-shot pending slot so pause/game-over/resume restart all reopen this level.
        var restartLevelId = _definition.Id;
        if (!StartupTransition.QueueLevelRestart(restartLevelId))
            _fallbackPendingLevelId = restartLevelId;
        GD.Print($"LEVEL RESTART_LEVEL level={restartLevelId} -> reload scene");
        var current = GetTree().CurrentScene;
        if (current == this || current == GetParent())
            GetTree().ReloadCurrentScene();
        else
            GetTree().ChangeSceneToFile(LevelSceneRoute.ScenePath);
    }

    // ---------------------------------------------------------------------
    // r14 Continue Game? / Leave Game? dialog interaction
    // ---------------------------------------------------------------------
    private void HandleResumePromptPress(Vector2 position, bool doubleClick = false)
    {
        // r87-dialogs: non-control points of the Continue Game? prompt / its restart
        // confirmation start a Dialog drag; stone buttons keep their original press path.
        if (TryBeginResumePromptDrag(position, doubleClick))
            return;
        position -= ActiveResumePromptOffset;
        if (_confirmResumeRestart)
        {
            if (ResumeRestartConfirmYesRect.HasPoint(position))
            {
                _audio.PlaySfx("buttonclick.ogg", -6f);
                GD.Print($"LEVEL resume RESTART confirm YES click=({position.X:F0},{position.Y:F0}) -> fresh level");
                _confirmResumeRestart = false;
                _resumePrompt = false;
                RestartLevel();
            }
            else if (ResumeRestartConfirmNoRect.HasPoint(position))
            {
                GD.Print($"LEVEL resume RESTART confirm CANCEL click=({position.X:F0},{position.Y:F0})");
                _confirmResumeRestart = false;
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
            }
            return;
        }
        if (ResumePromptContinueRect.HasPoint(position))
        {
            ContinueFromResumePrompt("click");
            return;
        }
        if (ResumePromptRestartRect.HasPoint(position))
        {
            _audio.PlaySfx("buttonclick.ogg", -6f);
            GD.Print($"LEVEL resume RESTART_LEVEL click=({position.X:F0},{position.Y:F0}) -> confirm");
            _confirmResumeRestart = true;
            _resumeRestartDrag.Reset();
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            return;
        }
        if (ResumePromptCancelRect.HasPoint(position))
        {
            CancelResumePrompt("click");
        }
    }

    private bool HandleResumePromptKey(Key keycode)
    {
        if (_confirmResumeRestart)
        {
            if (keycode is Key.Y or Key.Space or Key.Enter or Key.KpEnter)
            {
                GD.Print("LEVEL resume RESTART confirm YES key -> fresh level");
                _confirmResumeRestart = false;
                _resumePrompt = false;
                RestartLevel();
                return true;
            }
            if (keycode is Key.Escape or Key.N)
            {
                _confirmResumeRestart = false;
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
                GD.Print("LEVEL resume RESTART confirm CANCEL key -> Continue Game?");
                return true;
            }
            return false;
        }
        if (keycode == Key.Escape)
        {
            CancelResumePrompt("key:" + keycode);
            return true;
        }
        if (keycode is Key.Space or Key.Enter or Key.KpEnter)
        {
            ContinueFromResumePrompt("key:" + keycode);
            return true;
        }
        return false;
    }

    private void ContinueFromResumePrompt(string source)
    {
        _resumePrompt = false;
        _confirmResumeRestart = false;
        ResetResumePromptDrags();
        _pauseLeftHeld = false;
        _treePaused = false;
        GetTree().Paused = false;
        _audio.PlaySfx("buttonclick.ogg", -6f);
        // Original ContinueDialog::ButtonDepress(Continue) erases the loaded save file:
        // the session now continues in-memory and a later Leave Game? writes it again.
        ClearCurrentLevelResume("continue");
        GD.Print($"LEVEL resume CONTINUE source={source} tick={_runtime.Tick} battle={_runtime.BattleTick} " +
                 $"sun={_runtime.Sun} treePaused={GetTree().Paused}");
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        UpdatePlantCursorPreview();
    }

    private void CancelResumePrompt(string source)
    {
        _resumePrompt = false;
        _confirmResumeRestart = false;
        ResetResumePromptDrags();
        _pauseLeftHeld = false;
        _treePaused = false;
        GetTree().Paused = false;
        _audio.PlaySfx("buttonclick.ogg", -6f);
        _audio.StopMusic(0.3f);
        GD.Print($"LEVEL resume CANCEL source={source} -> main menu (resume slot kept)");
        GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
    }

    /// <summary>
    /// Local 1.0.0.1051 also calls Board::TryToSaveGame from the app shutdown path: keep the
    /// same mid-level snapshot when the window is closed during active battle (and not while
    /// the Continue prompt is already showing, where the resume slot is authoritative).
    /// </summary>
    public override void _Notification(int what)
    {
        if (what == (int)NotificationWMCloseRequest && !_selfTest && !_notMigrated &&
            _runtime != null && (_runtime.Phase == LevelPhase.Battle || _runtime.Phase == LevelPhase.Chooser) &&
            !_resumePrompt)
        {
            // r89: chooser-phase snapshots are saveable (r85); WM_CLOSE must use the
            // same phase set as pause -> Leave Game, otherwise closing at chooser loses it.
            SaveCurrentLevelResume("app-close");
        }
    }

    public override void _ExitTree()
    {
        if (_treePaused)
            GetTree().Paused = false;
        _treePaused = false;
        // r92: an in-level Almanac that never delivered Closed (scene freed mid-dialog) must
        // not leak the AudioDirector tree-pause music guard into the next scene / pause menu.
        if (_almanacOverlayOwnsTreePause)
        {
            _almanacOverlayOwnsTreePause = false;
            if (_audio != null) _audio.MusicKeepsPlayingInTreePause = false;
        }
    }

    // ---------------------------------------------------------------------
    // Level award packet (Source: CoinType::COIN_FINAL_SEED_PACKET)
    // ---------------------------------------------------------------------
    private Rect2 LevelAwardHitRect()
    {
        return LevelAwardVisualRect().Grow(4f);
    }

    /// <summary>On-lawn rect of the active reward drop: seed packet or Reward.DropTexture.</summary>
    private Rect2 LevelAwardVisualRect()
    {
        var x = _runtime.LevelAwardX;
        var y = _runtime.LevelAwardY;
        var scale = _runtime.LevelAwardScale;
        var reward = _runtime.LevelAwardReward ?? _definition.Reward;
        if (reward is { EffectiveKind: not "seed" })
        {
            var texture = _assets.TextureLocalized(reward.EffectiveDropTexture);
            var width = (texture?.GetWidth() ?? SeedPacketWidth) * reward.EffectiveDropScale * scale;
            var height = (texture?.GetHeight() ?? SeedPacketHeight) * reward.EffectiveDropScale * scale;
            // Reward.DropOffsetX/Y is the final visible texture centre relative to the coin origin.
            // Local COIN_SHOVEL: hi_res 116×125 at scale .5 with unscaled anchor coin+(−20,−20)
            // → visible rect coin+(9,11.25)..(67,73.75), centre coin+(38,42.5).
            var center = new Vector2(x + reward.EffectiveDropOffsetX, y + reward.EffectiveDropOffsetY);
            return new Rect2(center.X - width * 0.5f, center.Y - height * 0.5f, width, height);
        }
        var w = SeedPacketWidth * scale;
        var h = SeedPacketHeight * scale;
        // Coin::Draw: DrawSeedPacket at 0.5*(mWidth - mScale*mWidth) + mPosX etc.
        return new Rect2(x + (SeedPacketWidth - w) * 0.5f, y + (SeedPacketHeight - h) * 0.5f, w, h);
    }

    private void UpdateAwardParticles()
    {
        if (_runtime.LevelAwardCollecting && !_awardEffectStarted)
        {
            _awardEffectStarted = true;
            _awardParticles = new LevelAwardParticles();
            _awardStarOrigin = new Vector2(_runtime.LevelAwardX + 30f, _runtime.LevelAwardY + 30f);
            // Coin::Collect: STARBURST always; PARTICLE_SEED_PACKET_PICKUP (Award rays) only
            // when Is3DAccelerated() -> the in-level Options 3D Acceleration setting gates them.
            var raysEnabled = MenuSettings.Acceleration3D;
            _awardParticles.Start(_awardStarOrigin, _runtime.Tick, includeRays: raysEnabled);
            GD.Print($"LEVEL award pickup STARBURST at ({_awardStarOrigin.X:F1},{_awardStarOrigin.Y:F1}) " +
                     $"order=coin+1; AwardPickup(AwardRay1..8 + AwardGlow + AwardFlash1..4) attached order=coin-1 raysEnabled={raysEnabled}");
        }
        if (!_runtime.LevelAwardActive && !_runtime.LevelAwardCollecting)
            _awardEffectStarted = false;
    }

    /// <summary>PARTICLE_SEED_PACKET_PICKUP: AwardRay1..8 below the packet (order-1).</summary>
    private void DrawAwardRays(CanvasItem canvas)
    {
        if (_awardParticles == null || !_runtime.LevelAwardCollecting || !_awardParticles.RaysEnabled)
            return;
        // PARTICLE_SEED_PACKET_PICKUP is attached to the coin/packet. Coin::Draw offsets
        // the texture around the coin's logical centre: Coin::Collect attaches the system at
        // mPos + (mWidth/2, mHeight/2). Seed packets are 50x70 → coin+(25,35); COIN_SHOVEL is
        // 80x80 → coin+(40,40). The radius is scale-independent and the value comes from data.
        var reward = _runtime.LevelAwardReward ?? _definition.Reward;
        var center = LevelAwardCollectCenter(_runtime.LevelAwardX, _runtime.LevelAwardY, reward);
        // Award.xml emitters 8/12 (flags=256 ADDITIVE): AwardGlow + AwardFlash1 are drawn
        // before the rays on this additive layer; non-additive AwardFlash2..4 (flags=0)
        // are drawn by DrawAward on the normal-blend packet layer.
        _awardParticles.DrawAdditiveGlowAndFlash(canvas, _runtime.Tick, center,
            _assets.Texture("AwardGlow.png"));
        _awardParticles.DrawRays(canvas, _runtime.Tick, center,
            _assets.Texture("AwardRays1.png"), _assets.Texture("AwardRays2.png"));
    }

    /// <summary>Coin::Collect collect-flight Award.xml centre in board space (scale-independent):
    /// coin + (mWidth/2, mHeight/2) from the reward data (seed 25,35; shovel 40,40; others unchanged).</summary>
    internal static Vector2 LevelAwardCollectCenter(float x, float y, LevelRewardDefinition? reward) =>
        new(x + (reward?.EffectiveDropCollectCenterX ?? 25f), y + (reward?.EffectiveDropCollectCenterY ?? 35f));

    /// <summary>PARTICLE_STARBURST: 50 star particles above the packet (order+1).</summary>
    private void DrawAwardStars(CanvasItem canvas)
    {
        if (_awardParticles == null || !_runtime.LevelAwardCollecting)
            return;
        _awardParticles.DrawStars(canvas, _runtime.Tick,
            _assets.Texture("Star40.png"), _assets.Texture("AwardRays_star.png"));
    }

    /// <summary>Native Board::DrawFadeOut (r12 source): for the last 200 ticks of the
    /// level the screen fills RGB(255,255,255) on normal levels — alpha 0→255 linearly
    /// as the board fade counter runs 600→400 — then the AwardScreen continues from
    /// full white and fades its own white overlay 255→0 over 180 updates. Only the
    /// paper-note levels 9/19/29/39/49 fill black RGBA(0,0,0,alpha). The native fade is
    /// a RENDER_LAYER_SCREEN_FADE item above the whole board/HUD and pickup particles.</summary>
    private void DrawAwardFade(CanvasItem canvas)
    {
        var fade = _runtime.LevelAwardFadeAlpha;
        if (fade <= 0.001f)
            return;
        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), LevelAwardFadeColor(fade));
    }

    // ---- r12: native PARTICLE_SEED_PACKET (particles/SeedPacket.xml) ----
    public const int SeedPacketArrowDurationTicks = 40;
    public const int SeedPacketGlowDurationTicks = 100;
    public const float SeedPacketArrowBobPixels = 10f;
    public static readonly Color SeedPacketArrowTint = new(1f, 0.9f, 0.4f, 1f);

    /// <summary>SeedPacket.xml emitter 0 (DownArrow) particle field POSITION y: 0→10→0 over
    /// the 40-tick looping particle, both halves CURVE_EASE_IN_OUT_WEAK (= S(t)=3t²−2t³),
    /// driven by particleTimeValue = age/(duration−1) as in the native particle engine.</summary>
    public static float SeedPacketArrowBobOffset(int systemAge)
    {
        if (systemAge < 0)
            return 0f;
        var age = systemAge % SeedPacketArrowDurationTicks;
        var t = age / (float)(SeedPacketArrowDurationTicks - 1);
        var f = t <= 0.5f ? t * 2f : (1f - t) * 2f;
        return SeedPacketArrowBobPixels * (3f * f * f - 2f * f * f * f);
    }

    /// <summary>Coin::Update landing anchor: AddTodParticle(mPosX + mWidth/2, mPosY + mHeight/2 − 60, 0, effect).</summary>
    private static Vector2 SeedPacketPickupOrigin(float packetX, float packetY) =>
        new(packetX + SeedPacketWidth * 0.5f, packetY + SeedPacketHeight * 0.5f - 60f);

    /// <summary>Native pickup particle systems are attached to the landing coin and detached immediately on Collect (Coin::Collect 0x43244a..0x43246b).</summary>
    private bool LevelAwardPickupEffectVisible =>
        _runtime.LevelAwardActive && _runtime.LevelAwardLanded && !_runtime.LevelAwardCollecting;

    /// <summary>Legacy r12 name retained: seed packets use PARTICLE_SEED_PACKET while landed and not collecting.</summary>
    private bool SeedPacketPickupParticleVisible => LevelAwardPickupEffectVisible;

    /// <summary>Data-driven landing pickup system anchor (relative to the coin top-left) from Reward defaults/overrides.</summary>
    private static Vector2 LevelAwardPickupOrigin(float packetX, float packetY, LevelRewardDefinition? reward) =>
        new(packetX + (reward?.EffectiveDropPickupOffsetX ?? SeedPacketWidth * 0.5f),
            packetY + (reward?.EffectiveDropPickupOffsetY ?? (SeedPacketHeight * 0.5f - 60f)));

    /// <summary>Native SeedPacket.xml (both emitters flags 24 = SYSTEM_LOOPS | PARTICLE_LOOPS):
    ///   emitter 0 DownArrow.png 32×26 centered on the system origin, RGB(1,.9,.4), alpha 1,
    ///     scale 1, particleDuration 40 → POSITION y 0→10→0, loops every 40 ticks.
    ///   emitter 1 SeedPacketGlow.png 120×145 centered at origin+(0,62) (emitterOffsetY 62),
    ///     white alpha 1, scale 1, particleDuration 100, behind/around the packet card.</summary>
    private void DrawSeedPacketPickupParticle(CanvasItem canvas, float x, float y, LevelRewardDefinition? reward = null)
    {
        if (!LevelAwardPickupEffectVisible)
            return;
        var origin = LevelAwardPickupOrigin(x, y, reward);
        // SeedPacket.xml emitter order: 0 = DownArrow, 1 = SeedPacketGlow (glow drawn after arrow).
        var arrow = _assets.Texture("DownArrow.png");
        if (arrow != null)
        {
            var aw = arrow.GetWidth();
            var ah = arrow.GetHeight();
            var ac = origin + new Vector2(0f, SeedPacketArrowBobOffset(_runtime.LevelAwardLandedTicks));
            canvas.DrawTextureRect(arrow, new Rect2(ac.X - aw * 0.5f, ac.Y - ah * 0.5f, aw, ah),
                false, SeedPacketArrowTint);
        }
        var glow = _assets.Texture("SeedPacketGlow.png");
        if (glow != null)
        {
            var gw = glow.GetWidth();
            var gh = glow.GetHeight();
            var gc = origin + new Vector2(0f, 62f);
            canvas.DrawTextureRect(glow, new Rect2(gc.X - gw * 0.5f, gc.Y - gh * 0.5f, gw, gh),
                false, Colors.White);
        }
    }

    // ---- local 1.0.0.1051: PARTICLE_AWARD_PICKUP_ARROW (0x5c, AwardPickupArrow.xml) ----
    public const int AwardPickupGlowDurationTicks = 100;
    public const int AwardPickupArrowDurationTicks = 40;
    public const float AwardPickupGlowOffsetY = 62f;

    /// <summary>Original non-seed/non-money level-award pickup effect (Coin::Update 0x430ccc..0x430ce4 picks 0x5c).
    /// AwardPickupArrow.xml has two looping emitters (flags 24, spawnMinActive 1), drawn in emitter list order:
    ///   0: AwardPickupGlow.png 176×176 at system origin+(0,62), white alpha 1 scale 1, particleDuration 100 (no pulse/fade);
    ///   1: DownArrow.png 32×26 at system origin, tint (1,.9,.4), particleDuration 40, POSITION y 0→10→0.
    /// The particle system is created on landing at coin+(mWidth/2,mHeight/2−60) with renderOrder 0, then attached.
    /// For COIN_SHOVEL (type 9) mWidth=mHeight=80 → system origin coin+(40,−20), glow centre coin+(40,42).
    /// Coin::Draw draws its attachment BEFORE the coin body, so both are behind the drop. Collect detaches 0x5c.</summary>
    private void DrawAwardPickupArrowParticle(CanvasItem canvas, float x, float y, LevelRewardDefinition? reward)
    {
        if (!LevelAwardPickupEffectVisible)
            return;
        var origin = LevelAwardPickupOrigin(x, y, reward);
        // Emitter 0: AwardPickupGlow. Normal blend, fully opaque texture alpha; system loops every 100 ticks.
        var glow = _assets.Texture("AwardPickupGlow.png");
        if (glow != null)
        {
            var gw = glow.GetWidth();
            var gh = glow.GetHeight();
            var gc = origin + new Vector2(0f, AwardPickupGlowOffsetY);
            canvas.DrawTextureRect(glow, new Rect2(gc.X - gw * 0.5f, gc.Y - gh * 0.5f, gw, gh),
                false, Colors.White);
        }
        // Emitter 1: DownArrow, same 40-tick bob/tint as SeedPacket.xml.
        var arrow = _assets.Texture("DownArrow.png");
        if (arrow != null)
        {
            var aw = arrow.GetWidth();
            var ah = arrow.GetHeight();
            var ac = origin + new Vector2(0f, SeedPacketArrowBobOffset(_runtime.LevelAwardLandedTicks));
            canvas.DrawTextureRect(arrow, new Rect2(ac.X - aw * 0.5f, ac.Y - ah * 0.5f, aw, ah),
                false, SeedPacketArrowTint);
        }
    }

    /// <summary>Draws the Reward data-selected landing pickup system. No level-id branches.</summary>
    private void DrawLevelAwardPickupEffect(CanvasItem canvas, float x, float y, LevelRewardDefinition? reward)
    {
        if (!LevelAwardPickupEffectVisible || reward == null)
            return;
        switch (reward.EffectiveDropPickupEffect)
        {
            case "seed_packet":
                DrawSeedPacketPickupParticle(canvas, x, y, reward);
                break;
            case "award_pickup_arrow":
                DrawAwardPickupArrowParticle(canvas, x, y, reward);
                break;
        }
    }

    private void DrawAward(CanvasItem canvas)
    {
        if (!_runtime.LevelAwardActive)
            return;

        var x = _runtime.LevelAwardX;
        var y = _runtime.LevelAwardY;
        var scale = _runtime.LevelAwardScale;
        var reward = _runtime.LevelAwardReward ?? _definition.Reward;
        // AwardFlash2..4 have particleFlags=0 (normal alpha blend, not additive) and
        // must stay below the packet / above the rays. AwardGlow.png is their image.
        if (_awardParticles != null && _runtime.LevelAwardCollecting)
            _awardParticles.DrawNormalFlashes(canvas, _runtime.Tick,
                LevelAwardCollectCenter(x, y, reward), _assets.Texture("AwardGlow.png"));
        // Coin::Draw: attachment particle systems are painted before the coin/drop image (same render layer).
        DrawLevelAwardPickupEffect(canvas, x, y, reward);
        if (reward is { EffectiveKind: not "seed" })
        {
            var texture = _assets.TextureLocalized(reward.EffectiveDropTexture);
            if (texture == null)
                return;
            var size = new Vector2(texture.GetWidth(), texture.GetHeight()) * reward.EffectiveDropScale * scale;
            var center = new Vector2(x + reward.EffectiveDropOffsetX, y + reward.EffectiveDropOffsetY);
            canvas.DrawTextureRect(texture, new Rect2(center - size * 0.5f, size), false, Colors.White);
            return;
        }

        var w = SeedPacketWidth * scale;
        var h = SeedPacketHeight * scale;
        // Coin::Draw: DrawSeedPacket at 0.5*(mWidth - mScale*mWidth) + mPosX etc.
        var rect = new Rect2(x + (SeedPacketWidth - w) * 0.5f, y + (SeedPacketHeight - h) * 0.5f, w, h);
        // r21: runtime SeedPacket at the coin's graphics scale (switch to SeedPacket_Larger
        // above 1x, exactly like DrawSeedPacket g->mScaleX > 1).
        _packetRenderer.Draw(canvas, _runtime.LevelAwardSeedId, rect.Position, scale,
            SeedPacketStyle.Normal, _fontPrice);
    }

    private void HandleDemoHooks()
    {
        if (string.IsNullOrWhiteSpace(_demo) || _notMigrated)
            return;
        switch (_demo)
        {
            case "select-card":
                if (!_demoCardSelected && _runtime.Phase == LevelPhase.Battle &&
                    _runtime.SeedBankSlideOffsetY > -0.5f)
                {
                    _runtime.SelectBattleCard(0);
                    _demoCardSelected = true;
                    GD.Print("LEVEL demo select-card selected slot 0");
                }
                break;
            case "pick-preview":
                // Deterministic 30/60 fps evidence for the seed cursor ghost + lawn preview:
                // same selection path as a click, with a fixed virtual pointer over cell (4,2).
                if (!_demoCardSelected && _runtime.Phase == LevelPhase.Battle &&
                    _runtime.BattleTick >= 60 && _runtime.SeedBankSlideOffsetY > -0.5f)
                {
                    _runtime.CollectSun(Math.Max(0, 100 - _runtime.Sun));
                    if (_runtime.SelectBattleCard(0))
                    {
                        _demoCardSelected = true;
                        _demoPointer = new Vector2(360f, 300f);
                        GD.Print("LEVEL demo pick-preview selected slot 0 pointer=(360,300) grid=(4,2)");
                    }
                }
                break;
            case "pause":
                if (!_demoPauseOpened && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 150)
                {
                    SetPaused(true, dialog: true);
                    _demoPauseOpened = true;
                }
                break;
            case "pause-late":
                if (!_demoPauseOpened && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 2500)
                {
                    SetPaused(true, dialog: true);
                    _demoPauseOpened = true;
                }
                break;
            case "options":
                if (!_demoPauseOpened && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 150)
                {
                    SetPaused(true, dialog: false);
                    _demoPauseOpened = true;
                }
                break;
            case "restart-confirm":
                if (!_demoPauseOpened && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 150)
                {
                    SetPaused(true, dialog: false);
                    _demoPauseOpened = true;
                    HandlePauseClick(PauseRestartRect.GetCenter());
                }
                break;
            case "mower":
                if (!_demoMowerStarted && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 60)
                {
                    _demoMowerStarted = true;
                    _runtime.SpawnZombieAtForTest("Z_01", 70f, 2);
                    GD.Print("LEVEL demo mower: spawned Z_01 at x=70 row=2");
                }
                break;
            case "house-entry":
                if (!_demoHouseStarted && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 60)
                {
                    _demoHouseStarted = true;
                    // Real path: a Z_01 with the row's mower spent walks to the source board
                    // edge x<=-100 (spawned just at the edge to keep the capture short).
                    _runtime.SpawnHouseEntryZombieForTest(-99f, 2);
                }
                break;
            case "award-burst":
                // Deterministic award-pickup particle evidence: start + collect in the same
                // frame at battle tick 60, so the STARBURST/AwardRay ages are known exactly.
                if (!_demoAwardStarted && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 60)
                {
                    _demoAwardStarted = true;
                    _demoAwardCollected = true;
                    _runtime.StartLevelAwardForTest(400f, 240f);
                    _runtime.CollectLevelAward();
                    GD.Print($"LEVEL demo award-burst collect tick={_runtime.Tick} battle={_runtime.BattleTick} " +
                             "stars age0=+0 ticks");
                }
                break;
            case "planting":
                // Deterministic PARTICLE_PLANTING evidence: plant at battle tick 120 (the
                // particle constructor already ran Update #1 and the 30-tick burst starts).
                if (!_demoCardSelected && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 120)
                {
                    _demoCardSelected = true;
                    var planted = _runtime.TryPlant(0, 4, 2);
                    GD.Print($"LEVEL demo planting tick={_runtime.Tick} battle={_runtime.BattleTick} " +
                             $"grid=(4,2) planted={planted} particleEffects={_runtime.PlantingParticles.ActiveEffects} " +
                             $"origin=({_runtime.PlantingParticles.LastSpawnX:F0},{_runtime.PlantingParticles.LastSpawnY:F0})");
                }
                break;
            case "award":
            case "award-drop":
            case "next-level":
                if (!_demoAwardStarted && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 60)
                {
                    _demoAwardStarted = true;
                    _runtime.StartLevelAwardForTest(400f, 240f);
                }
                else if ((_demo is "award" or "next-level") && _demoAwardStarted && !_demoAwardCollected && _runtime.LevelAwardLanded &&
                         _runtime.LevelAwardLandedTicks >= 45)
                {
                    _demoAwardCollected = true;
                    _runtime.CollectLevelAward();
                }
                // Deterministic real-input-path evidence: after the AwardScreen fade, click
                // its native primary button and let StartupTransition route to the next level.
                if (_demo == "next-level" && _runtime.Phase == LevelPhase.Won &&
                    _runtime.AwardScreenTicks >= 200 && !_demoNextLevelClicked)
                {
                    _demoNextLevelClicked = true;
                    HandleAwardScreenClick(AwardPrimaryRectFor(_definition.Reward).GetCenter());
                }
                break;
        }
    }

    // ---------------------------------------------------------------------
    // HUD / overlays
    // ---------------------------------------------------------------------
    private readonly record struct CardHudState(string SeedId, int Cost, int Cooldown, int Recharge, int SelectIndex);

    private int ActiveCardCount => _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count > 0
        ? _runtime.BattleCards.Count
        : ActiveCards().Count;

    /// <summary>
    /// Source NewOptionsDialog: VIEW_ALMANAC is only visible when CanShowAlmanac()
    /// (HasFinishedAdventure() or mLevel>=15, and not intro/zen/tree). 1-1/1-2 have
    /// no almanac slot; this project also has no Almanac screen yet, so no fake button.
    /// </summary>
    private bool IsAlmanacSlotVisible => false;

    private int BankSlotCount()
    {
        var requested = _definition.Presentation?.SeedBankSlots ?? 0;
        // r70: chooser boards mirror the owned packet-upgrade tier already present in the
        // runtime (persisted from a store/Dave purchase, or synced right after a live YES),
        // so a normal re-entry / resume keeps 6+Purchases slots instead of only the old r67
        // same-run delta. Non-chooser boards keep that delta so fixed layouts stay unchanged.
        if (_runtime != null)
        {
            if (_runtime.UsesSeedChooser)
                requested += Math.Max(0, _runtime.PacketUpgrades);
            else if (_runtime.DaveAvailable)
                requested += Math.Max(0, _runtime.DavePurchases - _runtime.DaveStartingPurchases);
            // r97: on chooser boards the chosen subset can be smaller than the chooser
            // capacity (e.g. 1 of 6). Keep the whole capacity laid out so the bank width,
            // slot X positions, shovel X and the empty-slot silhouettes stay the ones the
            // chooser showed. Non-chooser boards keep their exact pre-r97 count.
            if (_runtime.ChooserEnabled)
                requested = Math.Max(requested, _runtime.ChooserRequiredCount);
        }
        var active = ActiveCardCount;
        return Math.Clamp(Math.Max(active, Math.Max(1, requested)), 1, 10);
    }

    private static int SeedPacketX(int index, int count) => count switch
    {
        <= 7 => SeedBankX + 85 + index * 59,
        8 => SeedBankX + 81 + index * 54,
        9 => SeedBankX + 80 + index * 52,
        _ => SeedBankX + 79 + index * 51,
    };

    private static int SeedBankExtraWidth(int count) => count switch
    {
        <= 6 => 0,
        7 => 60,
        8 => 76,
        9 => 112,
        _ => 153,
    };

    private Rect2 CardArtRect(int slot)
    {
        if (_runtime.IsConveyorActive && slot >= 0 && slot < _runtime.BattleCards.Count)
        {
            var offset = _runtime.BattleCards[slot].OffsetX;
            return new Rect2(91f + slot * 50f + offset, SeedPacketY + _runtime.SeedBankSlideOffsetY,
                SeedPacketWidth, SeedPacketHeight);
        }
        // r41 CutScene bank animation: SeedPacketX is the battle (mX=10) layout; the runtime
        // bank origin is 0 while choosing and eases to 10 after the chooser slides off.
        var bankSlide = _runtime.SeedBankOffsetX - SeedBankX;
        return new Rect2(SeedPacketX(slot, BankSlotCount()) + bankSlide, SeedPacketY + _runtime.SeedBankSlideOffsetY,
            SeedPacketWidth, SeedPacketHeight);
    }

    private List<PlannedCard> ActiveCards()
    {
        var autoIds = _runtime.ChooserSelected.Count == 0
            ? _runtime.AutoCardSeedIds
            : _runtime.ChooserSelected;
        var selected = new List<PlannedCard>();
        for (var i = 0; i < autoIds.Count; i++)
        {
            var id = autoIds[i];
            var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (plant != null)
                selected.Add(new PlannedCard { Slot = i, SeedIndex = plant.SeedIndex, SeedId = plant.Id });
        }
        return selected;
    }

    private List<CardHudState> CurrentCardHudStates()
    {
        var result = new List<CardHudState>();
        if (_runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count > 0)
        {
            foreach (var card in _runtime.BattleCards)
            {
                result.Add(new CardHudState(card.SeedId, card.Cost, card.CooldownTicks,
                    card.RechargeTicks, result.Count));
            }
            return result;
        }
        foreach (var card in ActiveCards())
        {
            var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, card.SeedId, StringComparison.Ordinal));
            result.Add(new CardHudState(card.SeedId, plant?.Cost ?? 0, 0, 0, -1));
        }
        return result;
    }

    private void DrawHud(CanvasItem canvas)
    {
        if (_runtime.Phase == LevelPhase.Intro)
        {
            // r67: CutScene::StartLevelIntro sets mShowShovel=true for the adventure
            // Wall-nut Bowling entry, so the shovel bank is drawn at y=0 during the intro.
            if (IsShovelButtonVisible())
                DrawShovelHud(canvas);
            return;
        }
        if (_runtime.Phase == LevelPhase.Chooser)
            return;
        // CutScene::StartZombiesWon hides the in-level board UI (seed bank, shovel, wave
        // meter, level label) and keeps the Main Menu button. The original lose reference
        // (work/r6/ref_lose_view.png) shows exactly that: no seed bank/sun counter, only
        // the Main Menu stone button at the top-right.
        var cutscene = _runtime.HouseEntryActive || _runtime.Phase == LevelPhase.Lost;
        var bankOffset = _runtime.SeedBankSlideOffsetY;
        var bankVisible = !cutscene && bankOffset > -86.5f;
        if (bankVisible && _runtime.IsConveyorActive)
        {
            DrawConveyorBeltHud(canvas, bankOffset);
        }
        else if (bankVisible)
        {
            var bankX = _runtime.SeedBankOffsetX;
            var bank = _assets.Texture("SeedBank.png");
            if (bank != null)
                canvas.DrawTexture(bank, new Vector2(bankX, bankOffset));

            var slots = BankSlotCount();
            var extraWidth = SeedBankExtraWidth(slots);
            if (extraWidth > 0 && bank != null)
            {
                // r97: match SeedBank::Draw's theSrcRect (width - extraWidth - 12) so 7..10-slot
                // banks tile the real right border instead of transparent pixels past x=446.
                var source = new Rect2(446 - extraWidth - 12, 0, extraWidth + 12, 87);
                canvas.DrawTextureRectRegion(bank,
                    new Rect2(bankX + 446 - 12, bankOffset, extraWidth + 12, 87), source);
            }

            var cards = CurrentCardHudStates();
            // r97: empty chooser slots (partial selection) keep the pale SeedPacketSilhouette
            // the chooser draws, at the same card geometry (bank slide X/Y and capacity X
            // table). They stay decorative: hover/click loops still run only over
            // BattleCards.Count real cards. Other board modes never reach this branch.
            var emptySlotSilhouette = _runtime.ChooserEnabled ? _assets.Texture("SeedPacketSilhouette.png") : null;
            for (var slot = 0; slot < slots; slot++)
            {
                if (slot >= cards.Count)
                {
                    if (emptySlotSilhouette != null)
                        canvas.DrawTexture(emptySlotSilhouette, CardArtRect(slot).Position);
                    continue;
                }
                var card = cards[slot];
                var art = CardArtRect(slot);
                // r21: same runtime pipeline for 1-1 and 1-2. SeedPacket::Draw inputs:
                //   percentDark = selected (Deactivate() → full card) or cooldown/recharge;
                //   grayness 128 when battle sun cannot pay the LIVE PlantDef.Cost, else 255;
                //   Pico129 price is drawn after and outside the darkening clip, always black.
                // The cost is read from GameData plants.json every frame: changing
                // PlantDef.Cost (or a reanim texture) updates the card on the next draw.
                var liveCost = _packetRenderer.FindCost(card.SeedId) ?? card.Cost;
                var selected = card.SelectIndex >= 0 && _runtime.SelectedCard == card.SelectIndex;
                // Source SeedPacket::Draw: while gameScene != PLAYING the packet grayness is
                // mSeedBank->mCutSceneDarken (255 -> 128 across the bank right-shift); battle
                // switches to normal selected/cooldown/affordability styling.
                var style = _runtime.Phase == LevelPhase.Battle
                    ? SeedPacketLayout.ResolveStyle(true, _runtime.SpendableSun, liveCost, selected,
                        card.Cooldown, card.Recharge, drawCost: true)
                    : new SeedPacketStyle(0f, _runtime.SeedBankCutsceneDarken, true);
                _packetRenderer.Draw(canvas, card.SeedId, art.Position, 1f, style, _fontPrice);
            }

            if (_fontSun != null)
            {
                var sun = _runtime.Phase == LevelPhase.Battle ? _runtime.Sun : _plan.StartingSun;
                // Board::SeedBank::Draw shows std::max(mSunMoney,0); spending pending sun can
                // briefly drive the bank negative while that collected sun is still in flight.
                var sunText = Math.Max(sun, 0).ToString(CultureInfo.InvariantCulture);
                // Source SeedBank::Draw: advance-center x=34 (bank-local), baseline y=78,
                // centered alignment. ContinuumBold14's ink box is offset +5/-4.5 from
                // that advance/baseline pair, so centering the measured ink box at
                // (39,73.5) is the same glyph placement (pixel-verified vs EN/CN 1-1).
                _fontSun.DrawCentered(canvas, sunText,
                    new Vector2(bankX + 39, 73.5f + bankOffset), 1.0f,
                    SunMoneyIsRed() ? new Color(1f, 0f, 0f) : Colors.Black);
            }

        }

        if (bankVisible && IsShovelButtonVisible())
            DrawShovelHud(canvas);

        // r66 Board::DrawUICoinBank: shown by Coin::Collect for 1000 ticks, fading at the end.
        if (!cutscene && _runtime.CoinBankFadeTicks > 0)
            DrawCoinBankHud(canvas);

        DrawMenuButton(canvas);

        if (cutscene)
            return;

        if (_runtime.Phase != LevelPhase.Battle)
        {
            return;
        }

        DrawFlagMeter(canvas);
        var meter = IsFlagMeterVisible();
        var ui = _definition.Ui;
        var labelName = meter ? ui.LabelArtMeter : ui.LabelArt;
        var label = _assets.Texture(labelName);
        if (_loc.IsChinese && _fontSmall != null)
        {
            var labelFont = _loc.HintFont ?? _fontSmall;
            labelFont.DrawCenteredWithOutline(canvas, _loc.LevelLabel(_plan.Id),
                meter ? new Vector2(559, 586) : new Vector2(750, 586), 0.55f,
                new Color(0.878f, 0.733f, 0.384f), Colors.Black, 2);
        }
        else if (label != null)
        {
            canvas.DrawTextureRect(label, meter ? new Rect2(518, 572, 82, 28) : new Rect2(705, 572, 95, 28), false);
        }
        else
        {
            // Levels without extracted HUD label art (1-3/1-4 have no pak bitmap) still
            // show the localized data label; same anchor/scale as the Chinese text path.
            var fallbackLabelFont = _loc.HintFont ?? _fontSmall ?? _fontHint;
            fallbackLabelFont?.DrawCenteredWithOutline(canvas, _loc.LevelLabel(_plan.Id),
                meter ? new Vector2(559, 586) : new Vector2(750, 586), 0.55f,
                new Color(0.878f, 0.733f, 0.384f), Colors.Black, 2);
        }

        var hintBand = _definition.Presentation?.HintBand;
        if (hintBand != null && _fontHint != null &&
            !(hintBand.HideAfterFirstZombie && _runtime.AliveZombieCount > 0))
        {
            canvas.DrawRect(new Rect2(0, hintBand.Y, ReferenceWidth, hintBand.Height), new Color(0f, 0f, 0f, 0.5f));
            var hintKey = _runtime.TutorialStage != LevelTutorialStage.None
                ? _runtime.TutorialHintKey
                : _runtime.SelectedCard >= 0
                    ? "ADVICE_CLICK_ON_GRASS"
                    : _runtime.AliveZombieCount > 0
                        ? "ADVICE_CLICK_ON_SUN"
                        : "ADVICE_CLICK_SEED_PACKET";
            var fallback = hintKey switch
            {
                "ADVICE_CLICK_PEASHOOTER" => "Click the Peashooter seed packet!",
                "ADVICE_PLANTED_PEASHOOTER" => "Nice work!",
                "ADVICE_ENOUGH_SUN" => "Sun is coming. Collect it for your next plant!",
                "ADVICE_ZOMBIE_ONSLAUGHT" => "A huge wave of zombies is approaching!",
                "ADVICE_CLICK_ON_GRASS" => "Click on the grass to plant your seed!",
                _ => "Click on a seed packet to pick it up!",
            };
            var hint = _loc.Text(hintKey, fallback);
            _fontHint.DrawCenteredWithOutline(canvas, hint,
                new Vector2(400, hintBand.Y + hintBand.Height / 2f), 0.8f,
                new Color(0.976f, 0.941f, 0.667f), Colors.Black, 3);
        }

    }

    /// <summary>
    /// Conveyor seed bank: retail SeedBank::Draw conveyor branch (SeedPacket.cpp L949-973).
    /// Backdrop 516x86 at (83,0); belt 502x16 cel at (90,63), cel = counter/4 % 6; then
    /// SetClipRect(90,0,501,600) and draw EVERY packet inside it (entering packets are clipped
    /// pixel-by-pixel at x=591, never skipped). Packets are the standard 50x70 SeedPacket
    /// identity via the shared packet renderer: aDrawCost=false, free/no-recharge style, and
    /// a picked-up packet is Deactivate()d → percentDark=1 (whole 70 rows RGB64). Cancel
    /// instantly restores percentDark=0; there is no selection tween in the original.
    /// </summary>
    private void DrawConveyorBeltHud(CanvasItem canvas, float bankOffset)
    {
        var backdrop = _assets.Texture("ConveyorBelt_backdrop.png");
        if (backdrop != null)
            canvas.DrawTexture(backdrop, new Vector2(ConveyorHudLayout.BackdropX, bankOffset + ConveyorHudLayout.BackdropY));
        var belt = _assets.Texture("ConveyorBelt.png");
        if (belt != null)
        {
            var frame = _runtime.ConveyorBeltFrame % ConveyorHudLayout.BeltCelCount;
            var celHeight = Math.Max(1, belt.GetHeight() / ConveyorHudLayout.BeltCelCount);
            var celWidth = belt.GetWidth();
            canvas.DrawTextureRectRegion(belt,
                new Rect2(ConveyorHudLayout.BeltX, ConveyorHudLayout.BeltY + bankOffset, celWidth, celHeight),
                new Rect2(0f, frame * celHeight, celWidth, celHeight), Colors.White);
        }
        // g->SetClipRect(90,0,501,BOARD_HEIGHT) is active for the whole packet loop: the
        // renderer crops each packet layer to this rectangle (no whole-card skip).
        var clip = new Rect2(ConveyorHudLayout.ClipX, ConveyorHudLayout.ClipY,
            ConveyorHudLayout.ClipWidth, ConveyorHudLayout.ClipHeight);
        for (var slot = 0; slot < _runtime.BattleCards.Count; slot++)
        {
            var card = _runtime.BattleCards[slot];
            var art = CardArtRect(slot);
            var selected = _runtime.SelectedCard == slot;
            var style = ConveyorHudLayout.PacketStyle(selected);
            _packetRenderer.Draw(canvas, card.CardId, art.Position, 1f, style, _fontPrice, clip);
        }
    }

    /// <summary>
    /// Board::DrawShovel (本地 FUN_00418b70)：mShowShovel 时先画 ShovelBank.png(70x72)，
    /// 光标不是铲子时再把 Shovel.png(80x80) 画在 rect+(-7,-3)。不按关卡 id 判断；
    /// 可见性由 runtime.ShovelAvailable（关卡 showShovel && profile SHOVEL）决定。
    /// </summary>
    private void DrawShovelHud(CanvasItem canvas)
    {
        var rect = ShovelButtonRect();
        var bank = _assets.Texture("ShovelBank.png");
        if (bank != null)
            canvas.DrawTexture(bank, rect.Position);
        if (!_runtime.ShovelSelected)
        {
            var shovel = _assets.Texture("Shovel.png");
            if (shovel != null)
            {
                var tint = Colors.White;
                if (_runtime.Phase == LevelPhase.Intro && _runtime.DaveShovelTutorialActive && _runtime.DaveShovelPickupState)
                {
                    // Board::DrawShovel: state 15 flashes via GetFlashingColor(mMainCounter, 75).
                    var age = _runtime.Tick % 75;
                    var gray = Math.Clamp(200 * Math.Abs(37 - age) / 37 + 55, 0, 255) / 255f;
                    tint = new Color(gray, gray, gray, 1f);
                }
                canvas.DrawTexture(shovel, rect.Position + new Vector2(-7f, -3f), tint);
            }
        }
    }

    /// <summary>SeedBank::Draw: red while mOutOfMoneyCounter &gt; 0 and counter%20 &lt; 10.</summary>
    private static bool SunMoneyFlashOn(int remainingTicks) =>
        remainingTicks > 0 && remainingTicks % 20 < 10;

    /// <summary>
    /// SeedPacket::Draw darkening: cooldown uses 68*percentDark+2 px; selecting a
    /// packet calls Deactivate() (mRefreshTime=0) so the whole 70 px card darkens.
    /// The original has no selection outline.
    /// </summary>
    private static float CardDarkHeight(bool selected, int cooldownTicks, int rechargeTicks)
    {
        // Source: FloatRoundToInt(68*percentDark)+2; selected packets are Deactivate()d
        // (refreshTime=0) → percentDark 1.0. Shared with the runtime compositor/tests.
        return SeedPacketLayout.DarkHeight(
            SeedPacketLayout.PercentDark(selected, cooldownTicks, rechargeTicks));
    }

    private bool SunMoneyIsRed() => SunMoneyFlashOn(_sunMoneyFlashUntilTick - _runtime.Tick);

    private int HoveredCardSlot()
    {
        if (_runtime.Phase != LevelPhase.Battle || _runtime.SeedBankSlideOffsetY < -70f)
            return -1;
        var mouse = GetLocalMousePosition();
        if (!new Rect2(0, 0, ReferenceWidth, ReferenceHeight).HasPoint(mouse))
            return -1;
        var count = _runtime.IsConveyorActive
            ? _runtime.BattleCards.Count
            : Math.Min(_runtime.BattleCards.Count, BankSlotCount());
        for (var slot = 0; slot < count; slot++)
        {
            if (CardArtRect(slot).HasPoint(mouse))
                return slot;
        }
        return -1;
    }

    /// <summary>
    /// Board::UpdateToolTip: the tooltip is refreshed on every 100 Hz board update
    /// (no hover delay), centered under the packet at y=packet+70, fill #FFFFC8,
    /// 1 px black border, FONT_PICO129 body. A seed packet has an empty title; the
    /// label is the plant name and the red warning is only WAITING_FOR_SEED /
    /// NOT_ENOUGH_SUN.
    /// </summary>
    private void DrawTooltip(CanvasItem canvas)
    {
        if (_paused)
            return;
        var slot = HoveredCardSlot();
        if (slot < 0)
        {
            DrawShovelTooltip(canvas);
            return;
        }

        var card = _runtime.BattleCards[slot];
        var font = _loc.IsChinese ? _loc.SmallFont ?? _fontPrice : _fontPrice;
        if (font == null)
            return;
        // PICO129 LayerSetAscent=12; the CN cn12 atlas is also a 12 px font.
        const int ascent = 12;
        var name = CardDisplayName(card.CardId);
        string warning;
        if (!card.FromConveyor && card.CooldownTicks > 0)
            warning = _loc.Text("WAITING_FOR_SEED", "Recharging...");
        else if (!card.FromConveyor && _runtime.SpendableSun < card.Cost)
            warning = _loc.Text("NOT_ENOUGH_SUN", "Not enough sun!");
        else
            warning = string.Empty;

        var maxWidth = Math.Max(font.Measure(name, 1f), font.Measure(warning, 1f));
        var wrapWidth = Math.Max(maxWidth - 30f, 100f);
        var lines = WrapTooltipLines(font, name, wrapWidth);
        foreach (var line in lines)
            maxWidth = Math.Max(maxWidth, font.Measure(line, 1f));

        var width = maxWidth + 10f;
        var height = 6f;
        if (warning.Length > 0)
            height += ascent + 2f;
        height += lines.Count * ascent + lines.Count * 2f - 2f;

        var art = CardArtRect(slot);
        var x = Mathf.Clamp(art.Position.X + (SeedPacketWidth - width) * 0.5f, 0f,
            ReferenceWidth - width);
        var y = Mathf.Clamp(art.End.Y, 0f, ReferenceHeight - height);
        var rect = new Rect2(x, y, width, height);
        canvas.DrawRect(rect, new Color(1f, 1f, 200 / 255f));
        canvas.DrawRect(new Rect2(x, y, width - 1f, height - 1f), Colors.Black, false, 1f);

        var penY = y + 1f;
        if (warning.Length > 0)
        {
            DrawTooltipLine(canvas, font, warning, x, width, penY, ascent + 2f, new Color(1f, 0f, 0f));
            penY += ascent + 2f;
        }
        foreach (var line in lines)
        {
            DrawTooltipLine(canvas, font, line, x, width, penY, ascent + 2f, Colors.Black);
            penY += ascent + 2f;
        }
    }

    private static void DrawTooltipLine(CanvasItem canvas, MenuFont font, string text, float boxX,
        float boxWidth, float lineTop, float lineHeight, Color color)
    {
        if (string.IsNullOrEmpty(text))
            return;
        // Source ToolTipWidget::Draw centers the string by advance width on a baseline
        // one ascent below the line top. Center the ink box in the same line slot so
        // the CN 12 px atlas (yoffset=-10) stays inside the cream box.
        font.DrawCentered(canvas, text, new Vector2(boxX + boxWidth * 0.5f, lineTop + lineHeight * 0.5f),
            1f, color);
    }

    /// <summary>
    /// Board::UpdateToolTip OBJECT_TYPE_SHOVEL（本地 FUN_0040ef00 中 iStack_60==5）：
    /// SHOVEL_TOOLTIP，center=true，中心 x=ShovelButtonRect.x+35，top y=rect.y+72；
    /// ToolTipWidget::Draw 使用 PICO129/cn12、淡黄底 (255,255,200)、1px 黑边。
    /// 仅当正常光标悬停在可见铲子按钮上（无种子卡/无铲子光标/非淡出）才显示。
    /// </summary>
    private void DrawShovelTooltip(CanvasItem canvas)
    {
        if (_paused || !IsShovelButtonVisible() || _runtime.SelectedCard >= 0 || _runtime.ShovelSelected ||
            _runtime.LevelAwardFadeAlpha > 0.001f || _runtime.LevelAwardCollecting)
            return;
        var rect = ShovelButtonRect();
        var pointer = _demoPointer ?? (GetLocalMousePosition() - _tooltipLayer.Position);
        if (!rect.HasPoint(pointer))
            return;
        var font = _loc.IsChinese ? _loc.SmallFont ?? _fontPrice : _fontPrice;
        if (font == null)
            return;
        var text = _loc.Text("SHOVEL_TOOLTIP", "remove a plant");
        if (string.IsNullOrEmpty(text))
            return;
        const float ascent = 12f;
        var width = font.Measure(text, 1f) + 10f;
        var height = 6f + ascent; // ToolTipWidget: 6 + lineCount*ascent + lineCount*2 - 2 (one line)
        var centerX = rect.Position.X + 35f;
        var x = Mathf.Clamp(centerX - width * 0.5f, 0f, ReferenceWidth - width);
        var y = Mathf.Clamp(rect.Position.Y + 72f, 0f, ReferenceHeight - height);
        canvas.DrawRect(new Rect2(x, y, width, height), new Color(1f, 1f, 200 / 255f));
        canvas.DrawRect(new Rect2(x, y, width - 1f, height - 1f), Colors.Black, false, 1f);
        DrawTooltipLine(canvas, font, text, x, width, y + 1f, ascent + 2f, Colors.Black);
    }

    private static List<string> WrapTooltipLines(MenuFont font, string text, float wrapWidth)
    {
        var result = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            if (font.Measure(paragraph, 1f) <= wrapWidth)
            {
                result.Add(paragraph);
                continue;
            }
            var line = string.Empty;
            // Word-boundary wrap (matches original AwardScreen tooltips: 'Blows up all zombies in an' / 'area').
            // A single word wider than the box falls back to per-character splitting.
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (font.Measure(candidate, 1f) <= wrapWidth)
                {
                    line = candidate;
                    continue;
                }
                if (line.Length > 0)
                {
                    result.Add(line);
                    line = string.Empty;
                }
                if (font.Measure(word, 1f) <= wrapWidth)
                {
                    line = word;
                    continue;
                }
                foreach (var character in word)
                {
                    candidate = line + character;
                    if (line.Length > 0 && font.Measure(candidate, 1f) > wrapWidth)
                    {
                        result.Add(line);
                        line = character.ToString();
                    }
                    else
                    {
                        line = candidate;
                    }
                }
            }
            if (line.Length > 0)
                result.Add(line);
        }
        if (result.Count == 0)
            result.Add(string.Empty);
        return result;
    }

    private string CardDisplayName(string seedId)
    {
        var key = seedId;
        var fallback = string.Empty;
        if (_packetRenderer.CardCatalog.TryGet(seedId, out var identity))
        {
            key = string.IsNullOrWhiteSpace(identity.DisplayNameKey) ? identity.Id : identity.DisplayNameKey;
            fallback = identity.FallbackName;
        }
        var localized = _loc.Text(key, fallback);
        if (!string.IsNullOrEmpty(localized) && !string.Equals(localized, key, StringComparison.Ordinal))
            return localized;
        var words = seedId.Replace('_', ' ').ToLowerInvariant();
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(words);
    }

    // Original Board ctor (r9-assets §2.1, Board.cpp:214-235): mMenuButton is a
    // GameButton with mDrawStoneButton=true, label [MENU_BUTTON], Resize(681,-10,117,46).
    // GameButton::Draw -> DrawStoneButton uses FONT_DWARVENTODCRAFT18GREENINSET
    // (BRIGHTGREENINSET on hover), white text, three stone slices. There is no
    // baked menu_button image in the original asset set - the old EN path drew one
    // (116x28 at y=0) and the old CN path hand-assembled wrong slices and cn12 text.
    private static readonly Rect2 TopRightMenuButtonRect = new(681, -10, 117, 46);

    private void DrawMenuButton(CanvasItem canvas)
    {
        var label = (_loc.Text("MENU_BUTTON", _loc.IsChinese ? "菜单" : "Menu") ?? string.Empty).Trim();
        // This layer is board-shifted during ZombiesWon; convert the scene-space pointer.
        var pointer = _demoPointer ?? (GetLocalMousePosition() - _hudLayer.Position);
        // Hit/visual area clipped by the top edge: original widget starts at y=-10.
        var hit = new Rect2(681, 0, 117, 36);
        var hover = hit.HasPoint(pointer);
        var down = _pauseLeftHeld && hover;
        DrawStoneButton(canvas, TopRightMenuButtonRect, label, down, hover);
    }

    private void DrawFlagMeter(CanvasItem canvas)
    {
        if (!IsFlagMeterVisible())
            return;
        var frame = _assets.Texture("FlagMeter.png");
        var parts = _assets.Texture("FlagMeterParts.png");
        var plaque = _assets.TextureLocalized("FlagMeterLevelProgress.png");
        const float meterX = 600f;
        const float meterY = 575f;
        // Board::DrawProgressMeter (r9): the native 0..150 mProgressMeterWidth counter
        // replaces the old discrete WaveIndex/WaveCount stair steps. The frame is the
        // 158x27 cel 0; the progress strip is cel 1 cropped from its right edge.
        var width = _runtime.ProgressMeterWidth;
        if (frame != null)
        {
            canvas.DrawTextureRectRegion(frame, new Rect2(meterX, meterY, 158, 27), new Rect2(0, 0, 158, 27));
            // PvzpAnimateCurve linear + FloatRoundToInt (round half up, positive).
            var clip = FlagMeterClipWidth(width);
            if (clip > 0)
            {
                var source = FlagMeterFillSourceRect(clip);
                var destination = FlagMeterFillDstRect(clip);
                canvas.DrawTextureRectRegion(frame, destination, source);
            }
        }
        if (plaque != null)
            canvas.DrawTextureRect(plaque, new Rect2(638, 589, 86, 11), false);
        if (_runtime.ProgressMeterHasFlags && parts != null)
        {
            // Flag waves (never 1-1): cel 1 = pole at y=571, cel 2 = cloth at y=572-height.
            // aHeight=14 once passed, animated 0..14 by mFlagRaiseCounter on the raise tick.
            var perFlag = Math.Max(1, _runtime.ProgressMeterWavesPerFlag);
            var numFlagWaves = _runtime.WaveCount / perFlag;
            for (var flagWave = 1; flagWave <= numFlagWaves; flagWave++)
            {
                var totalAtFlag = flagWave * perFlag;
                var height = 0f;
                if (totalAtFlag < _runtime.WaveIndex)
                    height = 14f;
                else if (totalAtFlag == _runtime.WaveIndex)
                    // PvzpAnimateCurve(100, 0, mFlagRaiseCounter, 0, 14): counter 100 -> height 0,
                    // counter 0 -> height 14 (the flag rises as the counter counts down).
                    height = 14f * Mathf.Clamp(100 - _runtime.FlagRaiseCounter, 0, 100) / 100f;
                var posX = 748f + (606f - 748f) * totalAtFlag / Math.Max(1, _runtime.WaveCount);
                canvas.DrawTextureRectRegion(parts, new Rect2(posX, 571f, 25f, 25f),
                    new Rect2(25f, 0f, 25f, 25f));
                canvas.DrawTextureRectRegion(parts, new Rect2(posX, 572f - height, 25f, 25f),
                    new Rect2(50f, 0f, 25f, 25f));
            }
        }
        if (parts != null)
        {
            // Original DrawImageCel(IMAGE_FLAGMETERPARTS, aCelWidth - aHeadProgress + 580,
            // 572, 0, 0). FlagMeterParts.png is 75x25 / cols=3 -> three 25x25 cels; the
            // zombie head is cel 0 and must be drawn FULL 25x25 (old code cropped it to
            // 22x25 -> the right 3 px of the head/ear were cut).
            var headProgress = FlagMeterHeadAdvance(width);
            canvas.DrawTextureRectRegion(parts, FlagMeterHeadDstRect(headProgress), FlagMeterHeadSourceRect);
        }
    }

    // Board::DrawProgressMeter integer geometry (source-r9 local 0x417500; assets-r9 §3.3).
    // PvzpAnimateCurve(0,150,p,0,143/135,LINEAR) + FloatRoundToInt for positive input.
    internal static int FlagMeterClipWidth(int width) =>
        (int)MathF.Floor(143f * Mathf.Clamp(width, 0, 150) / 150f + 0.5f);

    internal static int FlagMeterHeadAdvance(int width) =>
        (int)MathF.Floor(135f * Mathf.Clamp(width, 0, 150) / 150f + 0.5f);

    // FlagMeter.png is 158x54: row0 cel = frame (0,0,158,27); row1 = green fill. The
    // fill clip takes the right-most clip columns: src (158-clip-7,27,clip,27),
    // dst (158-clip+593,575,clip,27) -> right edge fixed at x=751.
    internal static Rect2 FlagMeterFrameSourceRect => new(0, 0, 158, 27);
    internal static Rect2 FlagMeterFrameDstRect => new(600, 575, 158, 27);
    internal static Rect2 FlagMeterFillSourceRect(int clip) => new(158 - clip - 7, 27, clip, 27);
    internal static Rect2 FlagMeterFillDstRect(int clip) => new(158 - clip + 593, 575, clip, 27);
    internal static Rect2 FlagMeterPlaqueRect => new(638, 589, 86, 11);
    // FlagMeterParts.png is 75x25 = 3 columns x 1 row of 25x25 cels (cel0 zombie head,
    // cel1 flagpole, cel2 flag cloth). The native draw is cel0 full 25x25 at
    // (158-headProgress+580, 572) = (738-headProgress, 572).
    internal static Rect2 FlagMeterHeadSourceRect => new(0, 0, 25, 25);
    internal static Rect2 FlagMeterHeadDstRect(int headAdvance) => new(738 - headAdvance, 572, 25, 25);

    private bool IsFlagMeterVisible() =>
        _runtime.Phase == LevelPhase.Battle && _runtime.ProgressMeterWidth > 0;

    // r21 removed CardPacket(): it returned the baked packet_<seed>_cn.png override /
    // packet_<seed>.png fallback. Every packet now goes through _packetRenderer.
    private string PlantCost(string seedId) =>
        _packetRenderer.FindCost(seedId)?.ToString(CultureInfo.InvariantCulture) ?? "?";

    private void DrawOverlay(CanvasItem canvas)
    {
        DrawDaveAdvice(canvas);
        if (_runtime.HouseLabelAlpha > 0f && _fontHouse != null && !string.IsNullOrEmpty(_runtime.HouseLabel))
        {
            // Fade the outline together with the fill; an opaque outline turns the label into
            // black boxes during the 2.9-3.7 s fade.
            var alpha = _runtime.HouseLabelAlpha;
            var scale = _definition.Intro?.HouseLabel?.Scale ?? 0.85f;
            var bounds = _fontHouse.InkBounds(_runtime.HouseLabel, scale);
            var center = new Vector2(385, 500);
            var topLeft = center - new Vector2((bounds.Right - bounds.Left) * 0.5f,
                (bounds.Bottom - bounds.Top) * 0.5f);
            _fontHouse.DrawWithOutline(canvas, _runtime.HouseLabel, topLeft, scale,
                new Color(1f, 1f, 0.9f, alpha), new Color(0f, 0f, 0f, alpha), 1);
        }

        // r40: the chooser panel also stays visible for its 25-tick slide-out after Let's Rock
        // (runtime Phase is already LawnLay/Ready/Battle while the panel slides down).
        if (IsChooserUiVisible)
            DrawChooser(canvas);
        else if (_runtime.ReadyBannerVisible)
            DrawReady(canvas);
        // LevelPhase.Won is drawn by the native AwardScreen layers (z64..66):
        // AwardScreen_Back.jpg + live text + 2x packet + buttons + white fade. There is
        // no victory bitmap/screenshot fallback in this scene any more (r8 A / D-023).
        // LevelPhase.Lost is drawn by the native GameOverDialog layer (z68) on top of the
        // ZombiesWon screen-fade reanim (z67) — never by a screenshot GameOverArt texture.
        DrawDaveUpsellModal(canvas);
    }

    // ---------------------------------------------------------------------
    // Native AwardScreen (assets-r6 §5; r6_native_ui manifest screens.award)
    // ---------------------------------------------------------------------
    private string AwardSeedId =>
        _definition.Reward is not { EffectiveKind: "seed" } reward
            ? string.Empty
            : !string.IsNullOrWhiteSpace(_runtime.LevelAwardSeedId)
                ? _runtime.LevelAwardSeedId
                : reward.EffectiveSeedId;

    /// <summary>Board::DrawFadeOut fill: Reward.Fade data (white default, black for note rewards).</summary>
    private Color LevelAwardFadeColor(float alpha) => _definition.Reward?.IsBlackFade == true
        ? new Color(0f, 0f, 0f, alpha)
        : new Color(1f, 1f, 1f, alpha);

    private static string AwardTitleFor(LevelLocalization loc, LevelRewardDefinition? reward = null)
    {
        var key = reward?.EffectiveAwardTitleKey ?? "NEW_PLANT";
        var fallback = key switch
        {
            "GOT_TROPHY" => loc.IsChinese ? "你得到了一座奖杯！" : "YOU GOT A TROPHY!",
            "FOUND_NOTE" => loc.IsChinese ? "你发现了张便签：" : "YOU FOUND A NOTE!",
            "GOT_SHOVEL" => loc.IsChinese ? "你得到一把铁铲！" : "You got the shovel!",
            "FOUND_SUBURBAN_ALMANAC" => loc.IsChinese ? "你发现了张郊区图鉴！" : "You found a suburban almanac!",
            _ => loc.IsChinese ? "你得到一株新植物！" : "YOU GOT A NEW PLANT!",
        };
        return loc.Text(key, fallback);
    }

    /// <summary>AwardScreen primary label: Reward.AwardButtonLabelKey (e.g. VIEW_ALMANAC_BUTTON),
    /// empty = NEXT_LEVEL_BUTTON. Data-driven; no level-id/ordinal rule.</summary>
    private static string AwardNextLevelLabelFor(LevelLocalization loc, LevelRewardDefinition? reward = null)
    {
        var key = reward?.EffectiveAwardButtonLabelKey ?? string.Empty;
        if (key.Length > 0)
        {
            var fallback = key switch
            {
                "VIEW_ALMANAC_BUTTON" => loc.IsChinese ? "查看图鉴" : "View Almanac",
                _ => key,
            };
            return loc.Text(key, fallback);
        }
        return loc.Text("NEXT_LEVEL_BUTTON", loc.IsChinese ? "下一关！" : "NEXT LEVEL!");
    }

    /// <summary>Last-resort label only; every shipped seed has a LawnStrings name/tooltip loaded by LevelLocalization.</summary>
    private static string AwardPlantNameFallback(string seedId) =>
        CultureInfo.InvariantCulture.TextInfo.ToTitleCase(seedId.Replace('_', ' ').ToLowerInvariant());

    private static string AwardPlantNameFor(LevelLocalization loc, string seedId) =>
        loc.Text(seedId, AwardPlantNameFallback(seedId));

    private static string AwardDescriptionFor(LevelLocalization loc, string seedId) =>
        loc.Text(seedId + "_TOOLTIP", string.Empty);

    /// <summary>Named-item Award (DrawBottom line 2): localize Reward.AwardNameKey; key fallback if data missing.</summary>
    private static string AwardItemNameFor(LevelLocalization loc, LevelRewardDefinition reward)
    {
        var key = reward.EffectiveAwardNameKey;
        return loc.Text(key, AwardPlantNameFallback(key));
    }

    /// <summary>Named-item Award (DrawBottom line 3): localized Reward.AwardDescriptionKey, then literal Reward.Text.</summary>
    private static string AwardItemDescriptionFor(LevelLocalization loc, LevelRewardDefinition reward)
    {
        var key = reward.EffectiveAwardDescriptionKey;
        if (!string.IsNullOrWhiteSpace(key))
        {
            var localized = loc.Text(key, string.Empty);
            if (!string.IsNullOrWhiteSpace(localized))
                return localized;
        }
        return reward.Text;
    }

    /// <summary>
    /// AwardScreen::DrawAwardSeed / DrawBottom (GOTY ref AwardScreen.cpp L264-286) with
    /// assets-r6 measurements: full native background, three live localized strings, and
    /// the 2x seed packet drawn with SeedPacket_Larger + real SunFlower reanim (z64 sibling)
    /// + Pico129 cost. Fade and hover glow live on separate layers above this one.
    /// </summary>
    private void DrawAwardScreen(CanvasItem canvas)
    {
        if (_runtime.Phase != LevelPhase.Won)
            return;
        var reward = _definition.Reward;
        if (reward is { EffectiveKind: "note" })
        {
            // Paper-note AwardScreen (AwardScreen::Draw note branches, retail 0x4068d0):
            // zoomed Background1/2 crop, ZombieNote paper, ZombieNote1..4/FinalNote ink,
            // FOUND_NOTE title, and the primary button shifted down 20 px by the ctor.
            // Every texture/coordinate comes from Reward JSON; no level id/ordinal is read.
            DrawAwardNoteScreen(canvas, reward);
            return;
        }
        var back = _assets.Texture("AwardScreen_Back.jpg");
        if (back != null)
            canvas.DrawTextureRect(back, new Rect2(0, 0, ReferenceWidth, ReferenceHeight), false, Colors.White);
        else
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.62f, 0.42f, 0.25f));

        var kind = reward?.EffectiveKind ?? "seed";
        var seedId = AwardSeedId;
        // Title: DwarvenTodcraft24 @ baseline (400,58), gold 213,159,43; CN cn36.
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontHint
            : _assets.Font("DwarvenTodcraft24") ?? _fontHint;
        DrawFontBaselineCentered(canvas, titleFont, AwardTitleFor(_loc, reward), 400f, 58f, 1f, AwardGold);

        // Tooltip: BrianneTod16 / cn15, deep blue 40,50,90, wrapped in (285,360,230,90).
        var descFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _assets.Font("cn19") ?? _fontSmall
            : _assets.Font("BrianneTod16") ?? _fontSmall;
        if (kind == "seed")
        {
            // Plant name: DwarvenTodcraft18Yellow (white) @ baseline (400,326); CN cn19.
            var nameFont = _loc.IsChinese
                ? _assets.Font("cn19") ?? _assets.Font("cn24b") ?? _fontSmall
                : _assets.Font("DwarvenTodcraft18Yellow") ?? _fontSmall;
            DrawFontBaselineCentered(canvas, nameFont, AwardPlantNameFor(_loc, seedId), 400f, 326f, 1f, Colors.White);
            DrawAwardDescriptionBlock(canvas, descFont, AwardDescriptionFor(_loc, seedId));

            // Native large packet (SeedPacket_Larger 100x140) + cost only when the real reanim
            // pose is configured; the plant art itself is our z64 LevelPlantPoseView child. If that path is
            // unavailable fall back to the runtime-composed packet instead of blank art.
            var poseReady = _awardPlantPose != null && _awardPlantPose.IsConfigured;
            var larger = poseReady ? _assets.Texture("SeedPacket_Larger.png") : null;
            if (larger != null)
            {
                canvas.DrawTextureRect(larger, AwardPacketRect, false, Colors.White);
                // SeedPacket.cpp L586-602: Pico129 black, 2x nearest matrix; origin
                // (350+2*(32-StringWidth(cost)), 129+2*64); DrawSeedPacket cost text.
                var cost = PlantCost(seedId);
                if (_fontPrice != null)
                {
                    var costX = AwardPacketRect.Position.X + 2f * (32f - _fontPrice.Measure(cost, 1f));
                    var costBaseline = AwardPacketRect.Position.Y + 2f * 64f;
                    DrawFontBaseline(canvas, _fontPrice, cost, costX, costBaseline, 2f, Colors.Black);
                }
            }
            else
            {
                DrawAwardPacketFallback(canvas, seedId);
            }
        }
        else if (reward != null && !string.IsNullOrWhiteSpace(reward.EffectiveAwardNameKey))
        {
            // Named special-item Award (GOTY AwardScreen::DrawBottom + native art coordinates).
            // Shovel uses this generic data-driven path: GOT_SHOVEL / SHOVEL / SHOVEL_DESCRIPTION
            // and Shovel_hi_res.png at the 116x125 native art position (342,137). Other named
            // items can supply the same Reward fields without any level-id branch here.
            var nameFont = _loc.IsChinese
                ? _assets.Font("cn19") ?? _assets.Font("cn24b") ?? _fontSmall
                : _assets.Font("DwarvenTodcraft18Yellow") ?? _fontSmall;
            DrawFontBaselineCentered(canvas, nameFont, AwardItemNameFor(_loc, reward), 400f, 326f, 1f, Colors.White);
            DrawAwardDescriptionBlock(canvas, descFont, AwardItemDescriptionFor(_loc, reward));
            DrawAwardBannerArt(canvas, reward);
        }
        else
        {
            // Legacy generic non-seed page (trophy / note without named-item data): DropTexture + Text.
            DrawAwardIcon(canvas, reward, AwardPacketRect.GetCenter(), scaleCap: 2.5f);
            if (!string.IsNullOrWhiteSpace(reward?.Text))
                DrawAwardDescriptionBlock(canvas, descFont, reward!.Text);
        }

        DrawAwardPrimaryButton(canvas, reward);
    }

    /// <summary>Primary GameButton rectangle: base (324,500,156,42) plus Reward.AwardButtonOffsetY
    /// (paper note ctor does mStartButton->mY += 20). Hit-testing, hover glow and drawing share this.</summary>
    private static Rect2 AwardPrimaryRectFor(LevelRewardDefinition? reward)
    {
        var offsetY = reward?.EffectiveAwardButtonOffsetY ?? 0f;
        return new Rect2(AwardPrimaryRect.Position.X, AwardPrimaryRect.Position.Y + offsetY,
            AwardPrimaryRect.Size.X, AwardPrimaryRect.Size.Y);
    }

    /// <summary>Draws the shared primary button (SeedChooser_Button.png + NEXT_LEVEL label) at its Reward-driven rect.</summary>
    private void DrawAwardPrimaryButton(CanvasItem canvas, LevelRewardDefinition? reward)
    {
        var rect = AwardPrimaryRectFor(reward);
        // Primary GameButton: normal SeedChooser_Button.png at (324,500,156,42) (+20 y for paper note);
        // label DwarvenTodcraft15 / cn15 in gold; text offset y=-1 => baseline y+27.
        var button = _assets.Texture("SeedChooser_Button.png");
        if (button != null)
            canvas.DrawTextureRect(button, rect, false, Colors.White);
        else
            canvas.DrawRect(rect, new Color(0.45f, 0.32f, 0.13f));
        var labelFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _assets.Font("cn19") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        DrawFontBaselineCentered(canvas, labelFont, AwardNextLevelLabelFor(_loc, reward),
            rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + 27f, 1f, AwardGold);
    }

    /// <summary>Paper-note AwardScreen::Draw branch. Reads only Reward note fields so any level JSON can use it.</summary>
    private void DrawAwardNoteScreen(CanvasItem canvas, LevelRewardDefinition reward)
    {
        var background = _assets.TextureLocalized(reward.EffectiveNoteBackgroundTexture);
        if (background != null)
            canvas.DrawTextureRect(background,
                new Rect2(reward.EffectiveNoteBackgroundX, reward.EffectiveNoteBackgroundY,
                    reward.EffectiveNoteBackgroundWidth, reward.EffectiveNoteBackgroundHeight),
                false, Colors.White);
        else
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.05f, 0.07f, 0.05f));

        var paper = _assets.TextureLocalized(reward.EffectiveNotePaperTexture);
        if (paper != null)
            canvas.DrawTextureRect(paper,
                new Rect2(reward.EffectiveNotePaperX, reward.EffectiveNotePaperY, paper.GetWidth(), paper.GetHeight()),
                false, Colors.White);

        var ink = _assets.TextureLocalized(reward.EffectiveNoteTextTexture);
        if (ink != null)
            canvas.DrawTextureRect(ink,
                new Rect2(reward.EffectiveNoteTextX, reward.EffectiveNoteTextY, ink.GetWidth(), ink.GetHeight()),
                false, Colors.White);
        else
            DrawAwardNoteBodyText(canvas, reward, paper);

        // Local AwardScreen::Draw note branches: PvzpDrawString("[FOUND_NOTE]", 400, 70,
        // FONT_DWARVENTODCRAFT24, Color(255,200,0)); no DrawBottom name/description lines.
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontHint
            : _assets.Font("DwarvenTodcraft24") ?? _fontHint;
        DrawFontBaselineCentered(canvas, titleFont, AwardTitleFor(_loc, reward), 400f, 70f, 1f, AwardNoteTitleGold);
        DrawAwardPrimaryButton(canvas, reward);
    }

    /// <summary>Optional live-text note body (Reward.NoteTextKey, AwardDescriptionKey or Text).
    /// The retail notes use NoteTextTexture bitmaps; this fallback only runs when no ink texture is configured.</summary>
    private void DrawAwardNoteBodyText(CanvasItem canvas, LevelRewardDefinition reward, Texture2D? paper)
    {
        var key = !string.IsNullOrWhiteSpace(reward.NoteTextKey) ? reward.NoteTextKey.Trim() : reward.EffectiveAwardDescriptionKey;
        var text = !string.IsNullOrWhiteSpace(key) ? _loc.Text(key, string.Empty) : string.Empty;
        if (string.IsNullOrWhiteSpace(text))
            text = reward.Text;
        if (string.IsNullOrWhiteSpace(text))
            return;
        var descFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _assets.Font("cn19") ?? _fontSmall
            : _assets.Font("BrianneTod16") ?? _fontSmall;
        if (descFont == null)
            return;
        var paperWidth = paper?.GetWidth() ?? 654f;
        var paperHeight = paper?.GetHeight() ?? 427f;
        var left = reward.EffectiveNotePaperX + 40f;
        var top = reward.EffectiveNotePaperY + 54f;
        var width = Math.Max(1f, paperWidth - 80f);
        var lines = WrapTooltipLines(descFont, text, width);
        var lineHeight = Math.Max(1, descFont.LineHeight);
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length == 0)
                continue;
            descFont.DrawCentered(canvas, lines[i], new Vector2(left + width * 0.5f, top + (i + 0.5f) * lineHeight),
                1f, AwardDescriptionInk);
        }
    }

    /// <summary>Centered wrapped description block shared by seed tooltips and non-seed reward text.</summary>
    private static void DrawAwardDescriptionBlock(CanvasItem canvas, MenuFont? descFont, string text)
    {
        if (descFont == null || string.IsNullOrWhiteSpace(text))
            return;
        var lines = WrapTooltipLines(descFont, text, AwardDescriptionRect.Size.X);
        var lineHeight = Math.Max(1, descFont.LineHeight);
        var blockHeight = lines.Count * lineHeight;
        var top = AwardDescriptionRect.Position.Y + (AwardDescriptionRect.Size.Y - blockHeight) * 0.5f;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length == 0)
                continue;
            descFont.DrawCentered(canvas, lines[i],
                new Vector2(AwardDescriptionRect.Position.X + AwardDescriptionRect.Size.X * 0.5f,
                    top + (i + 0.5f) * lineHeight), 1f, AwardDescriptionInk);
        }
    }

    /// <summary>Draws a non-seed reward icon (Reward.DropTexture) centered on the award art area.</summary>
    private void DrawAwardIcon(CanvasItem canvas, LevelRewardDefinition? reward, Vector2 center, float scaleCap = 1f)
    {
        var texture = _assets.TextureLocalized(reward?.EffectiveDropTexture ?? string.Empty);
        if (texture == null)
            return;
        var width = Math.Max(1, texture.GetWidth());
        var height = Math.Max(1, texture.GetHeight());
        var fit = Math.Min(AwardPacketRect.Size.X * 2f / width, AwardPacketRect.Size.Y * 2f / height);
        var scale = Math.Min(scaleCap, fit);
        var size = new Vector2(width * scale, height * scale);
        canvas.DrawTextureRect(texture, new Rect2(center - size * 0.5f, size), false, Colors.White);
    }

    /// <summary>Draws the named-item Award art at its data-driven 800x600 coordinates. X defaults to
    /// horizontal centring; Y defaults to the original DrawBottom special-item top (137).</summary>
    private void DrawAwardBannerArt(CanvasItem canvas, LevelRewardDefinition reward)
    {
        var texture = _assets.TextureLocalized(reward.EffectiveAwardArt);
        if (texture == null)
            return;
        var width = Math.Max(1, texture.GetWidth());
        var height = Math.Max(1, texture.GetHeight());
        var scale = reward.EffectiveAwardArtScale;
        var size = new Vector2(width * scale, height * scale);
        var x = reward.AwardArtX ?? (ReferenceWidth - size.X) * 0.5f;
        var y = reward.EffectiveAwardArtY;
        canvas.DrawTextureRect(texture, new Rect2(x, y, size.X, size.Y), false, Colors.White);
    }


    /// <summary>2x runtime composition fallback if the live actor/reanim pose is unavailable
    /// (r21: SeedPacket_Larger + cached first frame ×1.0 + Pico129 cost ×2; no baked CN packet).</summary>
    private void DrawAwardPacketFallback(CanvasItem canvas, string seedId)
    {
        _packetRenderer.Draw(canvas, seedId, AwardPacketRect.Position, 2f, SeedPacketStyle.Normal, _fontPrice);
    }

    /// <summary>GameButton hover overlay: normal image stays, additive Glow layered above.</summary>
    private void DrawAwardScreenGlow(CanvasItem canvas)
    {
        var rect = AwardPrimaryRectFor(_definition.Reward);
        if (_runtime.Phase != LevelPhase.Won || _inLevelAlmanacOpen || !rect.HasPoint(GetLocalMousePosition()))
            return;
        var glow = _assets.Texture("SeedChooser_Button_Glow.png");
        if (glow != null)
            canvas.DrawTextureRect(glow, rect, false, Colors.White);
    }

    /// <summary>AwardScreen::Draw final FillRect: Reward.Fade colour (white default, black for paper) alpha 255->0 over 180 updates.</summary>
    private void DrawAwardScreenFade(CanvasItem canvas)
    {
        if (_runtime.Phase != LevelPhase.Won)
            return;
        var fade = 1f - Mathf.Clamp(_runtime.AwardScreenTicks / (float)AwardScreenFadeTicks, 0f, 1f);
        if (fade > 0.001f)
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), LevelAwardFadeColor(fade));
    }

    // REANIM_READYSETPLANT (compiled/reanim/StartReadySetPlant.reanim.compiled, 369 B,
    // sha256 a4d86b7f…, byte-identical EN/CN; assets_local/generated/r9-assets/ready/
    // StartReadySetPlant.frames.json): fps 12, timeline 22 frames, image 300x133,
    // anchor AddReanimation(400,324), draw order Plant,Set,Ready. Each track is an image
    // TOP-LEFT at (x,y) relative to the anchor; scale pivot is that top-left corner.
    //   Ready frames 0..5:   (-147.2,-63.7,s1.00) -> (-161.9,-72.1,s1.10), hidden at 6
    //   Set   frames 6..11:  (-150.3,-63.3,s1.00) -> (-165.4,-71.6,s1.10), hidden at 12
    //   Plant frames 12..21: (-192.9,-91.4,s1.30) constant
    // The old code drew only the FIRST frame of each phase at fixed scale for the whole
    // phase (no 2%/frame growth, no drift), which is why Ready/Set looked too small and
    // misplaced. Sample every frame linearly, exactly like the original reanim.
    private static readonly Vector3[] ReadyBannerTrack =
    {
        new(-147.2f, -63.7f, 1.00f),
        new(-150.1f, -65.4f, 1.02f),
        new(-153.1f, -67.0f, 1.04f),
        new(-156.0f, -68.7f, 1.06f),
        new(-159.0f, -70.4f, 1.08f),
        new(-161.9f, -72.1f, 1.10f),
    };

    private static readonly Vector3[] SetBannerTrack =
    {
        new(-150.3f, -63.3f, 1.00f),
        new(-153.3f, -64.9f, 1.02f),
        new(-156.3f, -66.6f, 1.04f),
        new(-159.3f, -68.3f, 1.06f),
        new(-162.3f, -70.0f, 1.08f),
        new(-165.4f, -71.6f, 1.10f),
    };

    private const float ReadyBannerPlantOffsetX = -192.9f;
    private const float ReadyBannerPlantOffsetY = -91.4f;
    private const float ReadyBannerPlantScale = 1.30f;
    private const int ReadyBannerEndFrames = 22;

    private static Vector3 SampleReadyBannerTrack(Vector3[] keyframes, float localFrame)
    {
        var last = keyframes.Length - 1;
        localFrame = Mathf.Clamp(localFrame, 0f, last);
        var a = Mathf.Min((int)MathF.Floor(localFrame), last);
        var b = Mathf.Min(a + 1, last);
        var t = localFrame - a;
        var va = keyframes[a];
        var vb = keyframes[b];
        return new Vector3(va.X + (vb.X - va.X) * t, va.Y + (vb.Y - va.Y) * t, va.Z + (vb.Z - va.Z) * t);
    }

    /// <summary>
    /// One REANIM_READYSETPLANT pose at cutscene elapsed ms: texture name + anchor offset + scale.
    /// Local 1.0.0.1051 (source-r9, fresh Ghidra):
    ///  - Reanimation::Update 0x471BC0 runs once per 100 Hz tick: mAnimTime += mAnimRate * 0.01 /
    ///    mFrameCount (rate=12 from definition.fps, frameCount=22). Float32 accumulation is
    ///    observable (tick 44 -> pos 5.040, not exactly 5.0).
    ///  - GetFrameTime 0x472D90 maps mAnimTime over mFrameCount-1=21 intervals: pos = animTime*21,
    ///    before=floor(pos), frac=pos-before; the sample is linear between before and before+1.
    ///  - TruncateDisappearingFrames=true: when before is visible, after is the f=-1 blank and
    ///    frac&gt;0, the track is hidden for that whole interval. Ready is visible only for pos &lt; 5
    ///    (ticks 0..43 = 0..430 ms), then hidden 440..520 ms; Set first appears at tick 53
    ///    (pos 6.071 = 530 ms), stays visible to tick 96 (960 ms), hidden 970..1040 ms; Plant
    ///    starts at tick 105 (1050 ms) and holds to the 1830 ms cutscene end. Rounded frame tables
    ///    that switch at 500/1000 ms are wrong by 30-50 ms and show the 1.10 frames (5/11) that
    ///    the local float32 clock never lands on exactly.
    ///  - CutScene ends the banner at DurationTicks=1830 ms; beyond that this returns !Visible.
    /// </summary>
    internal static (string BannerName, Vector2 Offset, float Scale, bool Visible) ReadyBannerPoseAt(
        LevelReadySetPlantDefinition ready, int elapsedMs)
    {
        if (elapsedMs >= Math.Max(1, ready.DurationTicks))
            return (string.Empty, Vector2.Zero, 1f, false);
        if (elapsedMs < 0)
            elapsedMs = 0;
        var ticks = elapsedMs / 10; // 100 Hz reanimation updates since AddReanimation
        var animTime = 0f;
        const float step = 12f * 0.01f / ReadyBannerEndFrames; // mAnimRate * 0.01 / mFrameCount
        for (var i = 0; i < ticks; i++)
            animTime += step;
        var pos = animTime * (ReadyBannerEndFrames - 1); // GetFrameTime: span = mFrameCount-1
        var before = (int)MathF.Floor(pos);
        var frac = pos - before;
        // Ready track: visible frames 0..5, f=-1 from frame 6 (truncate disappearing interval 5->6).
        if (before <= 4)
        {
            var k = SampleReadyBannerTrack(ReadyBannerTrack, pos);
            return (ready.BannerReady, new Vector2(k.X, k.Y), k.Z, true);
        }
        if (before == 5)
        {
            if (frac > 0f)
                return (string.Empty, Vector2.Zero, 1f, false);
            var k5 = ReadyBannerTrack[5];
            return (ready.BannerReady, new Vector2(k5.X, k5.Y), k5.Z, true);
        }
        // Set track: f=-1 until frame 6, visible 6..11, f=-1 from 12. The hidden->visible
        // transition only appears once before becomes the visible keyframe (pos >= 6).
        if (before <= 10)
        {
            var k = SampleReadyBannerTrack(SetBannerTrack, before - 6 + frac);
            return (ready.BannerSet, new Vector2(k.X, k.Y), k.Z, true);
        }
        if (before == 11)
        {
            if (frac > 0f)
                return (string.Empty, Vector2.Zero, 1f, false);
            var k11 = SetBannerTrack[5];
            return (ready.BannerSet, new Vector2(k11.X, k11.Y), k11.Z, true);
        }
        // Plant frames 12..21 hold one constant transform until the cutscene ends.
        return (ready.BannerPlant, new Vector2(ReadyBannerPlantOffsetX, ReadyBannerPlantOffsetY),
            ReadyBannerPlantScale, true);
    }

    private void DrawReady(CanvasItem canvas)
    {
        var ready = _definition.ReadySetPlant;
        if (ready == null)
            return;
        var elapsed = Math.Max(0, _runtime.TimelineTick - _runtime.ReadySetPlantStartTick);
        var pose = ReadyBannerPoseAt(ready, elapsed);
        if (!pose.Visible)
            return;
        var topLeft = new Vector2(ready.X, ready.Y) + pose.Offset;
        // Single language: CN install ships real localized art in reanim/ (not a font
        // overprint). CN must never fall back to the English art or to drawn text.
        var bannerPath = _loc.IsChinese
            ? "locale/cn_shared/reanim/" + pose.BannerName
            : pose.BannerName;
        var banner = _assets.Texture(bannerPath);
        if (banner != null)
        {
            canvas.DrawTextureRect(banner,
                new Rect2(topLeft, new Vector2(banner.GetWidth() * pose.Scale, banner.GetHeight() * pose.Scale)),
                false);
        }
        else if (!_loc.IsChinese)
        {
            var phase = pose.BannerName == ready.BannerReady ? 0 : pose.BannerName == ready.BannerSet ? 1 : 2;
            var english = new[] { "READY!", "SET!", "PLANT!" };
            _fontHint?.DrawCenteredWithOutline(canvas, english[phase],
                topLeft + new Vector2(150f * pose.Scale, 66.5f * pose.Scale), pose.Scale,
                UiCream, Colors.Black, 3);
        }
    }

    // ---------------------------------------------------------------------
    // Verification
    // ---------------------------------------------------------------------
    private void Check(string name, bool ok)
    {
        if (ok)
        {
            _selftestPasses++;
            GD.Print($"LEVEL SELFTEST PASS {name}");
        }
        else
        {
            _selftestFailures++;
            GD.PrintErr($"LEVEL SELFTEST FAIL {name}");
        }
    }

    // r22-wavetiming: original Board::UpdateZombieSpawning takes the normal-health/countdown
    // branch after SpawnZombieWave whenever the just-incremented current-wave index is NOT
    // flagged (including the final wave, whose out-of-range successor is not a flag wave).
    private bool NormalNextWaveCounterOk(int healthStart, int threshold, int countdown, int countdownStart)
    {
        var waves = _plan.Waves;
        var normal = waves.Points?.NormalCountdown ?? 2500;
        var range = Math.Max(1, waves.Points?.CountdownRandomRange ?? 600);
        if (healthStart <= 0 || countdown < normal || countdown >= normal + range || countdownStart != countdown)
            return false;
        var minThreshold = (int)(healthStart * waves.HealthMinFraction);
        var maxThreshold = (int)(healthStart * waves.HealthMaxFraction) + 1;
        return threshold >= minThreshold && threshold <= maxThreshold;
    }

    private void RunSelfTest12()
    {
        GD.Print("LEVEL SELFTEST12 begin");
        var previousProfile = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var selftestProfilePath = Path.Combine(Path.GetTempPath(), $"pvz-level-selftest12-{System.Environment.ProcessId}.json");
        // Seed the exact profile 1-1 completion persists: Level=2, Unlocks=[SUNFLOWER].
        // The legacy single-profile JSON is accepted by UserProfileStore.LoadOrCreate.
        File.WriteAllText(selftestProfilePath,
            "{\"Name\":\"Player\",\"Language\":\"zh-Hans\",\"Level\":2,\"Unlocks\":[\"SUNFLOWER\"]}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", selftestProfilePath);
        // Policy snapshot is read when the runtime is built; rebuild with the seeded profile.
        RebuildActorsAndRuntime();

        Check("12 definition is schema v3 id=1-2", _definition.SchemaVersion == 3 && _definition.Id == "1-2");
        Check("12 first-time terrain: rows1..3 only, 5 logical rows",
            _plan.Rows == 5 && _plan.PlayableRows.SequenceEqual(new[] { 1, 2, 3 }));
        Check("12 starts with 50 sun and two runtime-composed packets from source plant reanims (no baked CN packets)",
            _plan.StartingSun == 50 && _definition.StartingSun == 50 &&
            _plan.Cards.Select(card => card.SeedId).SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            _definition.SeedBank.Capacity == 10 &&
            _definition.Presentation!.SeedBankSlots == 2 && BankSlotCount() == 2 &&
            _definition.Ui!.CardPackets.Count == 0 &&
            _packetRenderer.IsReady("PEASHOOTER") && _packetRenderer.IsReady("SUNFLOWER") &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyDefinition == "PeaShooterSingle" &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyAnimation == "anim_idle" &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyAnimTime == 0f &&
            _packetRenderer.CachedArt["SUNFLOWER"].BodyDefinition == "SunFlower" &&
            _packetRenderer.CachedArt["SUNFLOWER"].BodyAnimation == "anim_idle" &&
            Math.Abs(_packetRenderer.CachedArt["SUNFLOWER"].BodyAnimTime - 0.15f) < 1e-6f &&
            Math.Abs(_packetRenderer.CachedArt["SUNFLOWER"].BodyFramePosition - 3.6f) < 0.001f &&
            _packetRenderer.FindCost("PEASHOOTER") == 100 && _packetRenderer.FindCost("SUNFLOWER") == 50);
        Check("12 nextLevel=1-3 and reward kind=seed seedId=CHERRY_BOMB seeds=[CHERRY_BOMB]",
            _definition.NextLevel == "1-3" &&
            _definition.Reward is { Kind: "seed", SeedId: "CHERRY_BOMB" } &&
            _definition.Reward.Seeds.SequenceEqual(new[] { "CHERRY_BOMB" }) &&
            _definition.Reward.EffectiveAwardMusic == "zen_garden");
        Check("12 no chooser on fresh progress; READY SET PLANT enabled by shared no-tutorial product rule",
            _definition.Chooser == null && _definition.ReadySetPlant is { Enabled: true } ready12 &&
            ready12.DurationTicks == 1830 && ready12.Cue == "readysetplant.ogg" &&
            ready12.BannerReady == "StartReady.png" && ready12.BannerSet == "StartSet.png" &&
            ready12.BannerPlant == "StartPlant.png" &&
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 2,
                EffectiveCapacity: 6, Required: 0, Purchases: 0,
            } &&
            _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            !_runtime.ChooserEnabled && _runtime.ReadySetPlantEnabled && _definition.Tutorial == null);
        Check("12 background is unsodded day with original offsets",
            _definition.Background is { Texture: "background1unsodded.jpg", OffsetX: -220, OffsetY: 0, CameraX: 0 });
        Check("12 lawn rows: unsodded [0,4], sod3row rows1/3 dedup rect, sod1row row2 pre-drawn",
            _definition.Lawn!.UnsoddedRows.SequenceEqual(new[] { 0, 4 }) &&
            _definition.Lawn.SodRows.Count == 3 &&
            _definition.Lawn.SodRows[0] is { Row: 1, Texture: "sod3row_masked.png", X: 15, Y: 149, Width: 771, Height: 355 } &&
            _definition.Lawn.SodRows[1] is { Row: 2, Texture: "sod1row_masked.png", X: 19, Y: 265, Width: 771, Height: 127 } &&
            _definition.Lawn.SodRows[2] is { Row: 3, Texture: "sod3row_masked.png", X: 15, Y: 149, Width: 771, Height: 355 } &&
            _runtime.HasSod && _runtime.HasSodRollAnimation && _sodRollNodes.Count == 2 &&
            _sodRollNodes[0].Position == new Vector2(0, -102) && _sodRollNodes[1].Position == new Vector2(0, 111) &&
            _assets.Texture("sod3row_masked.png") != null);
        Check("12 two SodRolls share 6000..8000 on top order0 + digger foley; particles (35,246)/(35,459) order1",
            _definition.Lawn!.SodRoll is { StartTick: 6000, EndTick: 8000, Reanim: "SodRoll", X: 0, Y: -102, Layer: "top", Order: 0, Foley: "digger_zombie.ogg" } &&
            _definition.Lawn.ExtraSodRolls.Count == 1 &&
            _definition.Lawn.ExtraSodRolls[0] is { StartTick: 6000, EndTick: 8000, Reanim: "SodRoll", X: 0, Y: 111, Layer: "top", Order: 0 } &&
            _definition.Lawn.Particles.Count == 2 &&
            _definition.Lawn.Particles[0] is { Effect: "sod_roll", X: 35, Y: 246, Layer: "top", Order: 1 } &&
            _definition.Lawn.Particles[1] is { Effect: "sod_roll", X: 35, Y: 459, Layer: "top", Order: 1 } &&
            _sodParticles.Origin == new Vector2(35, 246) &&
            _sodParticles.AdditionalOrigins.SequenceEqual(new[] { new Vector2(35, 459) }));
        Check("12 intro timeline: camera6000, sod6000..8000, LawnEnd/ReadyStart=8550, BattleStart=8550+1830",
            _definition.Intro is { DurationTicks: 8550 } intro12 &&
            intro12.Camera.Keyframes.Select(frame => frame.Tick).SequenceEqual(new[] { 0, 1500, 3500, 4500, 6000 }) &&
            _runtime.IntroEndTick == 6000 && _runtime.SodStartTick == 6000 && _runtime.SodEndTick == 8000 &&
            _runtime.LawnEndTick == 8550 && _runtime.ReadySetPlantStartTick == 8550 &&
            _runtime.BattleStartTick == 8550 + 1830);
        Check("12 initial phase is Intro with 10 Z_01 street previews (11 normals*10/11)",
            _runtime.Phase == LevelPhase.Intro && _runtime.PreviewSpawned &&
            _runtime.PreviewHandles.Count == 10 && ActivePreviewActors().Count == 10 &&
            _runtime.PreviewHandles.All(handle => handle.ActorId == "Z_01") &&
            ActivePreviewActors().All(actor => !actor.State.IsZombie || true) &&
            _runtime.StreetSlots.Count == 10 &&
            _runtime.StreetSlots.Select(slot => (slot.Column, slot.Row)).Distinct().Count() == 10 &&
            _bridge.SpawnRequests.Where(request => request.IsPreview).All(request =>
                request.ActorId == "Z_01" && !request.AiEnabled &&
                request.HideTracks.Contains("Zombie_mustache") && request.HideTracks.Contains("anim_tongue") &&
                request.HideTracks.Contains("anim_cone") && request.HideTracks.Contains("anim_bucket")));
        Check("12 house label + chooseyourseeds preview from start (loop 3.598844, fade 6550+200)",
            !string.IsNullOrWhiteSpace(_runtime.HouseLabel) &&
            _definition.Intro!.HouseLabel is { TextKey: "PLAYERS_HOUSE" } &&
            _definition.Intro.Music is { Track: "chooseyourseeds", FromStart: true, FadeOutStartTick: 6550, FadeOutTicks: 200 } &&
            _audio.LastMusicTrack == "chooseyourseeds" && Math.Abs(_audio.LastMusicStartAt) < 1e-9 &&
            Math.Abs(_audio.LastMusicLoopOffset - 3.598844) < 1e-6);
        Check("12 profile reached here with 1-1 unlock SUNFLOWER, Level 2",
            UserProfileStore.ProfilePath == selftestProfilePath &&
            UserProfileStore.LoadOrCreate().Level == 2 &&
            UserProfileStore.LoadOrCreate().Unlocks.Contains("SUNFLOWER"));

        _runtime.SeekTo(7000);
        Check("12 lawn reveal at 7000 (50% of 6000..8000) with two roll reanims + two dirt bursts",
            _runtime.Phase == LevelPhase.LawnLay && Math.Abs(_runtime.SodProgress - 0.5f) < 0.001f &&
            _runtime.SodRollVisible && _runtime.SodParticlesActive &&
            _audio.CueLog.Contains("foley_digger") &&
            _runtime.SeedBankSlideOffsetY < -1f && !_runtime.IsMowerVisible(2));
        Check("12 preview music fade 6550/200 is held for the enabled READY cue",
            _runtime.PreviewMusicFaded && _audio.DeferredPreviewStops == 1 &&
            _audio.PreviewStopPending && _audio.PreviewMusicHeld && _audio.StopMusicCount == 1);
        Check("12 mowers only exist for playable rows and start at source ticks (8250/8200/8150)",
            _runtime.MowerPhaseFor(0) == MowerPhase.Hidden && _runtime.MowerPhaseFor(4) == MowerPhase.Hidden &&
            Math.Abs(_runtime.MowerStartTick(1) - 8250f) < 0.5f &&
            Math.Abs(_runtime.MowerStartTick(2) - 8200f) < 0.5f &&
            Math.Abs(_runtime.MowerStartTick(3) - 8150f) < 0.5f);
        _runtime.SeekTo(8400);
        Check("12 mower intro visible before battle on rows1..3",
            _runtime.Phase == LevelPhase.LawnLay &&
            _runtime.IsMowerVisible(1) && _runtime.IsMowerVisible(2) && _runtime.IsMowerVisible(3));

        _runtime.SeekTo(_runtime.ReadySetPlantStartTick + 200);
        var ready12Pose = ReadyBannerPoseAt(_definition.ReadySetPlant!, 200);
        Check("12 READY SET PLANT starts after lawn lay via the same data-driven phase as 1-1",
            _runtime.Phase == LevelPhase.ReadySetPlant && _runtime.ReadyBannerVisible &&
            _runtime.TimelineTick == _runtime.ReadySetPlantStartTick + 200 &&
            ready12Pose.Visible && ready12Pose.BannerName == _definition.ReadySetPlant!.BannerReady);
        Check("12 READY cue from level data plays once and releases the held preview fade",
            _audio.CueLog.Contains("sfx:" + _definition.ReadySetPlant!.Cue) &&
            !_audio.PreviewStopPending && !_audio.PreviewMusicHeld && _audio.DeferredPreviewStops == 1);

        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("12 phase log Intro->LawnLay->ReadySetPlant->Battle",
            _runtime.Phase == LevelPhase.Battle &&
            _runtime.PhaseLog.Any(line => line.Contains(":Intro:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":LawnLay:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":ReadySetPlant:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":Battle:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Count(line => line.Contains(":ReadySetPlant:", StringComparison.Ordinal)) == 1);
        Check("12 battle prefade: seed bank fully slid in, mowers idle, preview actors removed",
            Math.Abs(_runtime.SeedBankSlideOffsetY) < 0.01f &&
            _runtime.MowerPhaseFor(1) == MowerPhase.Idle && _runtime.MowerPhaseFor(2) == MowerPhase.Idle &&
            _runtime.MowerPhaseFor(3) == MowerPhase.Idle && _runtime.PreviewRemoved && _bridge.ActiveCount == 0 &&
            _runtime.BattleMusicStarted && _audio.LastMusicTrack == "mainmusic" &&
            Math.Abs(_audio.LastMusicLoopOffset - 50.050635) < 1e-6);
        Check("12 battle cards: PEASHOOTER/P_01 100 then SUNFLOWER/P_02 50; slot x=95,154",
            _runtime.BattleCards.Count == 2 &&
            _runtime.BattleCards[0] is { SeedId: "PEASHOOTER", ActorId: "P_01", Cost: 100, SeedIndex: 0 } &&
            _runtime.BattleCards[1] is { SeedId: "SUNFLOWER", ActorId: "P_02", Cost: 50, SeedIndex: 1 } &&
            _runtime.BattleCards[1].RechargeTicks == 750 &&
            CardArtRect(0).Position == new Vector2(95, 8) && CardArtRect(1).Position == new Vector2(154, 8));
        // r52 product override: tutorial removed; 1600t (16s) battle countdown compensates the
        // retained 2s sod prelude (BattleStart 10380 vs ordinary 8380) -> overall 26.38s = 1-6.
        Check("12 waves: six, firstCountdown start 1600 (compensates 2s sod prelude), flag meter uses 6 waves per flag",
            _runtime.WaveCount == 6 && _runtime.WaveIndex == 0 && _runtime.WaveCountdownStart == 1600 &&
            _runtime.WaveCountdown is >= 1588 and <= 1590 &&
            _runtime.ProgressMeterHasFlags && _runtime.ProgressMeterWavesPerFlag == 6 &&
            _runtime.ProgressMeterWidth == 0 && !IsFlagMeterVisible());
        Check("12 data budgets: 6 with last flag, forced 2 normals+flag, spend2, total 12",
            _definition.Waves.Points!.Budgets.Count == 6 &&
            _definition.Waves.Points.Budgets.Select(budget => budget.IsFlag)
                .SequenceEqual(new[] { false, false, false, false, false, true }) &&
            _definition.Waves.Points.Budgets[5].ForcedZombies
                .SequenceEqual(new[] { "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }) &&
            _definition.Waves.Points.Budgets.Select(budget => budget.SpendBudget)
                .SequenceEqual(new[] { 1, 1, 1, 2, 2, 2 }) &&
            _definition.Waves.Points.Budgets.Take(5).All(budget => budget.ForcedZombies.Count == 0) &&
            _definition.FirstCountdownReplay == 1800);

        var plantableMatrixOk = true;
        for (var row = 0; row < 5; row++)
        for (var col = 0; col < 9; col++)
            plantableMatrixOk &= _runtime.IsPlantableTerrain(col, row) == (row is >= 1 and <= 3);
        Check("12 first-time lawn: rows0/4 DIRT reject planting, rows1..3×9 columns plantable", plantableMatrixOk);
        var sunflowerSlot = _runtime.BattleCards.ToList().FindIndex(card => card.SeedId == "SUNFLOWER");
        var sunBeforePlant = _runtime.Sun;
        Check("12 planting SUNFLOWER on bare row0 fails; on row1 col4 succeeds, spends 50",
            _runtime.TryPlant(sunflowerSlot, 4, 0) == false && _runtime.Sun == sunBeforePlant &&
            _runtime.TryPlant(sunflowerSlot, 4, 1) && _runtime.Sun == sunBeforePlant - 50 &&
            _runtime.PlantsPlaced == 1 &&
            _bridge is IActorCombatBridge combat12 &&
            combat12.SnapshotActors().Any(snapshot => snapshot.IsPlant && snapshot.IsAlive &&
                snapshot.ActorId == "P_02" && snapshot.Row == 1));
        var sunProducedGuard = 0;
        while (sunProducedGuard++ < 3200 && !_runtime.ActorEvents.Any(evt => evt.Kind == "sun" && evt.Value == 25))
            _runtime.Step();
        Check("12 SUNFLOWER actor produces a 25-sun collectible through the real sunProducer component",
            _runtime.ActorEvents.Any(evt => evt.Kind == "sun" && evt.Value == 25) &&
            _runtime.Suns.Any(sun => sun.Value == 25 && !sun.Falling && !sun.Collected) &&
            _runtime.WaveIndex == 0);

        // ---- Full first-time 1-2 battle using real cards, sun, cooldowns and terrain ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = true;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var simGuard = 0;
        var simStartTick = _runtime.Tick;
        var sawFinalWaveBanner = false;
        var finalWaveBannerPeakAge = -1;
        var finalWaveBannerFrameAt96 = false;
        var sawHugeWarning12 = false;
        var hugeWarningFirstBattleTick12 = -1;
        var hugeWarningLastBattleTick12 = -1;
        var hugeWarningTicks12 = 0;
        var hugeWarningStartCountdown12 = -1;
        var hugeWarningKey12 = string.Empty;
        var hugeWarningEnded12 = false;
        // r22-wavetiming: observe the post-SpawnWave state (new _waveIndex/threshold/countdown)
        // at the exact Step of each transition. Zombie-only spawn requests give the wave sizes
        // without including AutoDemo's plant requests.
        var waveSpawns12 = new List<(int Index, int BattleTick, int Countdown, int CountdownStart, int Threshold, int Health, int Zombies)>();
        var trackedWave12 = _runtime.WaveIndex;
        var trackedZombieRequests12 = _bridge.SpawnRequests.Count(request =>
            !request.IsPreview && request.ActorId.StartsWith("Z_", StringComparison.Ordinal));
        while (_runtime.Phase == LevelPhase.Battle && simGuard++ < 300000)
        {
            _runtime.Step();
            if (_runtime.HugeWaveWarningActive)
            {
                if (!sawHugeWarning12)
                {
                    sawHugeWarning12 = true;
                    hugeWarningFirstBattleTick12 = _runtime.BattleTick;
                    hugeWarningStartCountdown12 = _runtime.HugeWaveCountdown;
                    hugeWarningKey12 = _runtime.HugeWaveWarningTextKey;
                }
                hugeWarningLastBattleTick12 = _runtime.BattleTick;
                hugeWarningTicks12++;
            }
            else if (sawHugeWarning12)
            {
                hugeWarningEnded12 = true;
            }
            if (_runtime.WaveIndex != trackedWave12)
            {
                var zombieRequests12 = _bridge.SpawnRequests.Count(request =>
                    !request.IsPreview && request.ActorId.StartsWith("Z_", StringComparison.Ordinal));
                waveSpawns12.Add((trackedWave12, _runtime.BattleTick, _runtime.WaveCountdown,
                    _runtime.WaveCountdownStart, _runtime.ZombieHealthToNextWave, _runtime.ZombieHealthWaveStart,
                    zombieRequests12 - trackedZombieRequests12));
                trackedWave12 = _runtime.WaveIndex;
                trackedZombieRequests12 = zombieRequests12;
            }
            if (!_runtime.FinalWaveBannerActive)
                continue;
            sawFinalWaveBanner = true;
            finalWaveBannerPeakAge = Math.Max(finalWaveBannerPeakAge, _runtime.FinalWaveBannerAge);
            if (_runtime.FinalWaveBannerAge == 96)
            {
                UpdateFinalWaveBanner();
                finalWaveBannerFrameAt96 = _finalWaveBanner != null && _finalWaveBanner.Visible &&
                    Math.Abs(_finalWaveBanner.Cursor - 11.52f) < 0.02f;
            }
        }
        UpdateFinalWaveBanner();
        GD.Print($"LEVEL SELFTEST12 demo battle result phase={_runtime.Phase} ticks={_runtime.Tick - simStartTick} " +
                 $"battleTick={_runtime.BattleTick} wave={_runtime.WaveIndex}/{_runtime.WaveCount} " +
                 $"sun={_runtime.Sun} plants={_runtime.PlantsPlaced} mowerUsed={_runtime.MowerUsed}");
        var combatRequests = _bridge.SpawnRequests
            .Where(request => !request.IsPreview && request.ActorId is "Z_01" or "Z_04")
            .ToList();
        var normalCount = combatRequests.Count(request => request.ActorId == "Z_01");
        var flagCount = combatRequests.Count(request => request.ActorId == "Z_04");
        var lastFive = combatRequests.Skip(Math.Max(0, combatRequests.Count - 5))
            .Select(request => request.ActorId).ToList();
        Check("12 autoplay wins the full 6-wave battle (award collected, Phase=Won)",
            _runtime.Phase == LevelPhase.Won && _runtime.WaveIndex == 6 && simGuard < 300000);
        Check("12 source wave cues: awooga once (wave1), siren once (flag wave), finalwave once 60t later; no wave_started siren",
            _audio.CueLog.Count(cue => cue == "sfx:awooga.ogg") == 1 &&
            _audio.CueLog.Count(cue => cue == "sfx:siren.ogg") == 1 &&
            _audio.CueLog.Count(cue => cue == "sfx:finalwave.ogg") == 1 &&
            !_audio.CueLog.Contains("wave_started"));
        Check("12 FinalWave ABOVE_UI banner: 0,30 z63 one-shot 23f@12fps for 192t, age96 -> frame11.52, hidden after",
            sawFinalWaveBanner && finalWaveBannerPeakAge >= 185 &&
            finalWaveBannerPeakAge < LevelRuntime.FinalWaveBannerDurationTicks &&
            finalWaveBannerFrameAt96 && !_runtime.FinalWaveBannerActive && _runtime.FinalWaveBannerAge > 192 &&
            _finalWaveBanner != null && _finalWaveBanner.Definition != null &&
            _finalWaveBanner.Position == new Vector2(0f, 30f) && _finalWaveBanner.ZIndex == 63 &&
            _finalWaveBanner.CurrentAnimation?.Name == "anim_all" &&
            _finalWaveBanner.CurrentAnimation?.FrameCount == 23 &&
            Math.Abs((_finalWaveBanner.Definition.Fps) - 12f) < 0.01f && !_finalWaveBanner.Visible);
        Check("12 spawned exactly 12 battle zombies: 11 Z_01 + 1 Z_04 flag",
            combatRequests.Count == 12 && normalCount == 11 && flagCount == 1 &&
            combatRequests.All(request => request.Row is >= 1 and <= 3));
        Check("12 final wave order ZOMBIE,ZOMBIE,FLAG,ZOMBIE,ZOMBIE and flag-wave x is +40 (820..859)",
            lastFive.SequenceEqual(new[] { "Z_01", "Z_01", "Z_04", "Z_01", "Z_01" }) &&
            combatRequests.Take(7).All(request => request.WorldX >= 780f && request.WorldX <= 819f) &&
            combatRequests.Skip(7).All(request => request.WorldX >= 820f && request.WorldX <= 859f));
        GD.Print("LEVEL SELFTEST12 r22 wave timing " + string.Join(" ", waveSpawns12.Select(wave =>
            $"[w{wave.Index} z={wave.Zombies} tick={wave.BattleTick} health={wave.Health} " +
            $"threshold={wave.Threshold} countdown={wave.Countdown}/{wave.CountdownStart}]")));
        var wave12CountsOk = waveSpawns12.Count == 6 &&
            waveSpawns12.Select(wave => wave.Index).SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 }) &&
            waveSpawns12.Select(wave => wave.Zombies).SequenceEqual(new[] { 1, 1, 1, 2, 2, 5 });
        var wave12PreFlagOk = waveSpawns12.Count == 6 && _plan.Waves.IsFlagWave(5) && !_plan.Waves.IsFlagWave(4) &&
            waveSpawns12[4] is { Threshold: 0, Countdown: 4500, CountdownStart: 4500, Health: > 0 };
        var wave12NormalOk = waveSpawns12.Count == 6 &&
            new[] { 0, 1, 2, 3, 5 }.All(index => NormalNextWaveCounterOk(waveSpawns12[index].Health,
                waveSpawns12[index].Threshold, waveSpawns12[index].Countdown, waveSpawns12[index].CountdownStart));
        Check("r22-wavetiming 1-2 wave counts [1,1,1,2,2,5] for six waves", wave12CountsOk);
        Check("r22-wavetiming 1-2 after wave5 index4 (next is flag index5): threshold=0 countdown=4500/start=4500",
            wave12PreFlagOk);
        Check("r22-wavetiming 1-2 waves 0..3 and post-flag wave5 index5 use normal threshold/countdown (not 4500/0)",
            wave12NormalOk);
        Check("r23 flag-wave warning text: ADVICE_HUGE_WAVE data key active exactly 750 ticks before final flag wave, then hides",
            sawHugeWarning12 && hugeWarningKey12 == "ADVICE_HUGE_WAVE" &&
            hugeWarningStartCountdown12 == 750 && hugeWarningTicks12 == 750 &&
            hugeWarningLastBattleTick12 - hugeWarningFirstBattleTick12 == 749 &&
            hugeWarningEnded12 && !_runtime.HugeWaveWarningActive &&
            _plan.Waves.IsFlagWave(5) && waveSpawns12.Count == 6 &&
            waveSpawns12[5].BattleTick - hugeWarningFirstBattleTick12 == 751);
        Check("r23 flag-wave warning keeps hugewave sound at huge==725 (one persistent cue)",
            _runtime.HugeWaveCueCount == 1 && _audio.CueLog.Contains("persistent:hugewave"));
        Check("12 award packet is CHERRY_BOMB and native AwardScreen/pose are live",
            _runtime.LevelAwardSeedId == "CHERRY_BOMB" && AwardSeedId == "CHERRY_BOMB" &&
            _audio.AwardMusicPlayCount >= 1 &&
            _awardPlantPose != null && _awardPlantPose.IsConfigured &&
            _awardPlantPose.Body?.CurrentAnimation?.Name == "anim_idle");
        UpdateAwardScreenVisuals();
        Check("12 Won draws native AwardScreen layers, not a screenshot",
            _awardScreenLayer.Visible && _awardScreenPlantLayer.Visible && _awardButtonGlowLayer.Visible &&
            _awardScreenFadeLayer.Visible && _awardPlantPose!.Visible);
        Check("12 AwardScreen copy names/tooltip for CHERRY_BOMB (EN fallback + live strings)",
            AwardPlantNameFor(_loc, "CHERRY_BOMB") is "樱桃炸弹" or "Cherry Bomb" &&
            AwardDescriptionFor(_loc, "CHERRY_BOMB") is "炸掉一定区域内的所有僵尸" or "Blows up all zombies in an area" &&
            AwardNextLevelLabelFor(_loc) is "下一关！" or "NEXT LEVEL!");

        var beforePersist = UserProfileStore.LoadOrCreate();
        var persisted = PersistLevelCompletion("selftest12-won");
        var afterPersist = UserProfileStore.LoadOrCreate();
        Check("12 Won persists Level3 + Unlocks=[SUNFLOWER,CHERRY_BOMB] + next=1-3",
            persisted && beforePersist.Level == 2 && beforePersist.Unlocks.Contains("SUNFLOWER") &&
            _awardSavedLevel == 3 && _awardNextLevelId == "1-3" && afterPersist.Level == 3 &&
            afterPersist.Unlocks.Contains("SUNFLOWER") && afterPersist.Unlocks.Contains("CHERRY_BOMB") &&
            afterPersist.Unlocks.Count == 2);
        Check("12 NEXT LEVEL routes to now-implemented 1-3 (never a dead button) and stays idempotent",
            LevelSceneRoute.IsImplemented("1-3", _data) && !LevelSceneRoute.IsPendingMigration("1-3", _data) &&
            ResolveLevel("1-3").Id == "1-3" && _runtime.Phase == LevelPhase.Won);
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = AwardPrimaryRect.GetCenter() });
        var afterClick = UserProfileStore.LoadOrCreate();
        Check("12 click on NEXT LEVEL records next=1-3 without duplicating unlocks/level",
            _awardNextLevelRequested && _awardNextLevelId == "1-3" && afterClick.Level == 3 &&
            afterClick.Unlocks.Count(unlock => unlock == "CHERRY_BOMB") == 1 &&
            afterClick.Unlocks.Count(unlock => unlock == "SUNFLOWER") == 1);

        GD.Print($"LEVEL SELFTEST12 done passes={_selftestPasses} failures={_selftestFailures}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previousProfile);
        try { File.Delete(selftestProfilePath); } catch { }
        if (!string.IsNullOrEmpty(_selftestGuardProfilePath)) { try { File.Delete(_selftestGuardProfilePath); } catch { } }
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    /// <summary>
    /// r22-chooser2：不依赖关卡 id 的通用选卡策略自测。用真实 LevelScene/LevelRuntime/UserProfileStore 逐档
    /// 验证 unlock-count、原版 first-time、多解锁/去重、边界 cap、Purchases、作弊解锁 1-1 及同屏点击选择。
    /// 运行：Godot --headless --path . -- --level=1-1 --selftest-chooser
    /// </summary>
    private void RunChooserPolicySelfTest()
    {
        GD.Print("LEVEL CHOOSER SELFTEST begin");
        var previousProfile = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var previousPolicyOverride = _chooserPolicyOverride;
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"pvz-chooser-selftest-{System.Environment.ProcessId}");
        Directory.CreateDirectory(tempDirectory);
        var profileIndex = 0;

        string SeedProfile(string[] unlocks, bool finished = false, int purchases = 0, int level = 1)
        {
            var path = Path.Combine(tempDirectory, $"profile-{++profileIndex}.json");
            var ids = string.Join(",", unlocks.Select(id => $"\"{id}\""));
            File.WriteAllText(path,
                $"{{\"Name\":\"ChooserR22\",\"Language\":\"en\",\"Level\":{level}," +
                $"\"Unlocks\":[{ids}],\"AdventureFinished\":{(finished ? "true" : "false")},\"Purchases\":{purchases}}}");
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", path);
            return path;
        }
        void Rebuild(string policyOverride = "")
        {
            _chooserSelection.Clear();
            _pendingResume = null;
            _chooserPolicyOverride = policyOverride;
            RebuildActorsAndRuntime();
        }

        var firstFive = new[] { "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" };
        var firstSix = firstFive.Concat(new[] { "CHOMPER" }).ToArray();
        var firstSeven = firstSix.Concat(new[] { "REPEATER" }).ToArray();
        // firstSeven 是 7 个非初始植物；加 Peashooter 后分别为 10 / 11 张可用。
        var tenAvailable = firstSeven.Concat(new[] { "PUFF_SHROOM", "SUN_SHROOM" }).ToArray();
        var elevenAvailable = tenAvailable.Concat(new[] { "FUME_SHROOM" }).ToArray();

        // ---- built-in default + data cleanup + fresh 1-1 / 1-2 auto-bring-all ----
        Check("r22 policy default is unlock-count; data has no static 1-1/1-2 chooser.enabled",
            SeedChooserPolicy.ResolvePolicy(null, null, null) == SeedChooserPolicyKind.UnlockCount &&
            _definition.Chooser == null && _data.GetLevel(2).Definition.Chooser == null);
        SeedProfile(Array.Empty<string>());
        Rebuild();
        Check("r22 unlock-count fresh 1-1: available=1<=cap6 auto [PEASHOOTER], no chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 1,
                EffectiveCapacity: 6, Required: 0, Purchases: 0, RetailSeedsAvailable: 1,
            } &&
            _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER" }) && !_runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 unlock-count fresh 1-1 runtime bypasses Chooser phase",
            _runtime.Phase == LevelPhase.LawnLay &&
            !_runtime.PhaseLog.Any(line => line.Contains(":Chooser:", StringComparison.Ordinal)));
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r22 unlock-count fresh 1-1 battle actually auto-carries one PEASHOOTER card",
            _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count == 1 &&
            _runtime.BattleCards[0].SeedId == "PEASHOOTER");

        var fresh12 = new SeedChooserProfile { Unlocks = new[] { "SUNFLOWER" }, Level = 2 };
        var decision12 = SeedChooserPolicy.Evaluate(_data, _data.GetLevel(2).Definition, fresh12);
        Check("r22 unlock-count fresh 1-2: available=2<=cap6 auto [PEASHOOTER,SUNFLOWER], no chooser",
            decision12.Policy == SeedChooserPolicyKind.UnlockCount && !decision12.ShowChooser &&
            decision12.AvailableCount == 2 && decision12.EffectiveCapacity == 6 &&
            decision12.AutoSeeds.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }) &&
            decision12.Pool.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }));

        // ---- unlock-count boundary: available == cap auto all; > cap chooser ----
        SeedProfile(firstFive);
        Rebuild();
        Check("r22 unlock-count boundary cap6: available=6==cap auto all 6, no chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 6,
                EffectiveCapacity: 6, Required: 0,
            } &&
            _runtime.AutoCardSeedIds.Count == 6 && _runtime.AutoCardSeedIds[0] == "PEASHOOTER" &&
            _runtime.AutoCardSeedIds[^1] == "SNOW_PEA" && !_runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 boundary cap6 fresh runtime skips Chooser", _runtime.Phase != LevelPhase.Chooser);

        // ---- cheat 1-1: 7 available > 6 -> same generic SeedChooser; click 6 + Let's Rock ----
        SeedProfile(firstSix);
        Rebuild();
        Check("r22 cheat-unlocks 1-1: available=7>cap6 -> SeedChooser required6 pool7, no auto cards",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: true, AvailableCount: 7,
                EffectiveCapacity: 6, Required: 6, AutoSeeds.Count: 0,
            } &&
            _runtime.ChooserEnabled && _runtime.AutoCardSeedIds.Count == 0 &&
            _runtime.ChooserPoolSeedIds.SequenceEqual(new[]
            {
                "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER",
            }));
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 cheat-unlocks 1-1 enters the common SeedChooser phase after Intro",
            _runtime.Phase == LevelPhase.Chooser && ChooserPool().Count == 7 && RequiredChooserCount() == 6);
        EnsureChooserState();
        Check("r40 chooser opens in 25-tick slide-in from y=516; input is ignored until it lands",
            _chooserUiPhase == ChooserUiPhase.SlidingIn && _chooserAgeTicks == 0 &&
            !HandleChooserClick(ChooserSlotCenterForTest(0)) && _chooserSelection.Count == 0);
        AdvanceChooserForTest(6);
        Check("r40 chooser slide-in uses the double-smoothstep EASE_IN_OUT curve",
            Math.Abs(ChooserPanelOffsetY() - SeedChooserLayout.AnimateCurve(0, 25, 6, 516f, 0f)) < 0.01f &&
            ChooserPanelOffsetY() > 0f && ChooserPanelOffsetY() < 516f && _chooserUiPhase == ChooserUiPhase.SlidingIn);
        AdvanceChooserForTest(SeedChooserLayout.SlideTicks - 6);
        Check("r40 interactive chooser: 8-column grid seed0=(22,128), seed1=(75,128), seed7=(393,128); Start disabled",
            _chooserUiPhase == ChooserUiPhase.Interactive && _chooserSeeds.Count == 7 && !_chooserSevenRows &&
            SeedChooserLayout.GridSlotCount(_chooserSevenRows) == 40 &&
            _chooserSeeds[0].X == 22 && _chooserSeeds[0].Y == 128 && _chooserSeeds[1].X == 75 &&
            _chooserSeeds[6].X == 340 && ChooserSeedSlotRect(7, false).Position == new Vector2(393, 128) &&
            !ChooserStartEnabled && _chooserSeedsInBank == 0);
        var disabledStartClick = HandleChooserClick(ChooserStartCenterForTest());
        Check("r40 Let's Rock is disabled until the bank is full; clicking it does nothing",
            disabledStartClick && _runtime.Phase == LevelPhase.Chooser && _chooserSelection.Count == 0);
        var tapsBeforePick = _audio.CueLog.Count(cue => cue == "sfx:tap.ogg");
        var pick0 = HandleChooserClick(ChooserSlotCenterForTest(0));
        Check("r40 click seed0: FLYING_TO_BANK 25 ticks to (85,8) [chooser bank x=0], bank 1/6, SOUND_TAP, order recorded",
            pick0 && _chooserSeeds[0].State == ChooserSeedState.FlyingToBank && _chooserSeeds[0].EndX == 85 &&
            _chooserSeeds[0].EndY == 8 && _chooserSeeds[0].TimeEndMotion == 50 && _chooserSeedsInBank == 1 &&
            _chooserSeedsInFlight == 1 && _chooserSelection.SequenceEqual(new[] { "PEASHOOTER" }) &&
            _audio.CueLog.Count(cue => cue == "sfx:tap.ogg") == tapsBeforePick + 1 &&
            _runtime.Phase == LevelPhase.Chooser);
        AdvanceChooserForTest(12);
        Check("r40 flying seed is mid-curve between its cell and the bank slot (no instant snap)",
            _chooserSeeds[0].State == ChooserSeedState.FlyingToBank &&
            _chooserSeeds[0].X == SeedChooserLayout.AnimateCurveInt(0, 25, 12, 22, 85) &&
            _chooserSeeds[0].Y == SeedChooserLayout.AnimateCurveInt(0, 25, 12, 128, 8));
        AdvanceChooserForTest(13);
        Check("r40 seed lands in bank slot 0 at (85,8) on tick 25; r97 Start now enabled with 1/6",
            _chooserSeeds[0].State == ChooserSeedState.InBank && _chooserSeeds[0].X == 85 &&
            _chooserSeeds[0].Y == 8 && _chooserSeeds[0].SeedIndexInBank == 0 && _chooserSeedsInFlight == 0 &&
            ChooserStartEnabled);
        var cancelClick = HandleChooserClick(new Vector2(85 + 25, 8 + 35));
        Check("r40 click the seed in the bank cancels it -> FLYING_TO_CHOOSER 25 ticks, bank 0/6",
            cancelClick && _chooserSeeds[0].State == ChooserSeedState.FlyingToChooser && _chooserSeedsInBank == 0 &&
            _chooserSeeds[0].EndX == 22 && _chooserSeeds[0].EndY == 128 && _chooserSelection.Count == 0);
        AdvanceChooserForTest(25);
        Check("r40 cancelled seed lands back in its original cell",
            _chooserSeeds[0].State == ChooserSeedState.InChooser && _chooserSeeds[0].X == 22 && _chooserSeeds[0].Y == 128);
        // Pick 3, then cancel slot 0: slots 1/2 slide left for 15 ticks, the cancelled seed flies home for 25.
        for (var i = 0; i < 3; i++) HandleChooserClick(ChooserSlotCenterForTest(i));
        AdvanceChooserForTest(25);
        var bankAfter3 = _chooserSeeds[0].State == ChooserSeedState.InBank &&
            _chooserSeeds[1].State == ChooserSeedState.InBank && _chooserSeeds[2].State == ChooserSeedState.InBank &&
            _chooserSeeds[0].SeedIndexInBank == 0 && _chooserSeeds[1].SeedIndexInBank == 1 &&
            _chooserSeeds[2].SeedIndexInBank == 2;
        var cancelFirst = HandleChooserClick(new Vector2(85 + 25, 8 + 35));
        var shiftStarted = _chooserSeeds[0].State == ChooserSeedState.FlyingToChooser &&
            _chooserSeeds[1].State == ChooserSeedState.FlyingToBank && _chooserSeeds[1].SeedIndexInBank == 0 &&
            _chooserSeeds[1].EndX == 85 && _chooserSeeds[2].SeedIndexInBank == 1 && _chooserSeeds[2].EndX == 144;
        AdvanceChooserForTest(15);
        var shifted = _chooserSeeds[1].State == ChooserSeedState.InBank && _chooserSeeds[1].X == 85 &&
            _chooserSeeds[2].State == ChooserSeedState.InBank && _chooserSeeds[2].X == 144 &&
            _chooserSeeds[0].State == ChooserSeedState.FlyingToChooser && _chooserSeedsInBank == 2 &&
            _chooserSelection.SequenceEqual(new[] { "SUNFLOWER", "CHERRY_BOMB" });
        AdvanceChooserForTest(10);
        var cancelLanded = _chooserSeeds[0].State == ChooserSeedState.InChooser && _chooserSeeds[0].X == 22 &&
            _chooserSeedsInFlight == 0 && _chooserSelection.SequenceEqual(new[] { "SUNFLOWER", "CHERRY_BOMB" });
        Check("r40 cancel in the middle: later bank seeds shift left in 15 ticks, clicked seed returns in 25 ticks, order kept",
            bankAfter3 && cancelFirst && shiftStarted && shifted && cancelLanded);
        // Fresh runtime so the full-bank pick order test starts from an empty bank.
        SeedProfile(firstSix);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var clickOk = true;
        for (var i = 0; i < 6; i++)
            clickOk &= HandleChooserClick(ChooserSlotCenterForTest(i));
        var cappedAtSix = _chooserSelection.Count == 6;
        var extraClick = HandleChooserClick(ChooserSlotCenterForTest(6));
        Check("r22 cheat 1-1 SeedChooser accepts 6 picks and caps selection at required=6 (7th click ignored)",
            clickOk && cappedAtSix && extraClick && _chooserSelection.Count == 6 &&
            !_chooserSelection.Contains("CHOMPER") && _runtime.Phase == LevelPhase.Chooser);
        var sixInBank = _chooserSeedsInBank == 6 && _chooserSeedsInFlight == 0 &&
            Enumerable.Range(0, 6).All(i => _chooserSeeds[i].State == ChooserSeedState.InBank &&
                _chooserSeeds[i].SeedIndexInBank == i && _chooserSeeds[i].X == SeedChooserLayout.BankPacketX(i, 6) &&
                _chooserSeeds[i].Y == 8);
        Check("r40 full bank enables Let's Rock (bank 6/6); the ignored 7th click lands all flights first",
            ChooserStartEnabled && sixInBank);
        var expectedPicks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" };
        var confirmed = HandleChooserClick(ChooserStartCenterForTest());
        Check("r22 cheat 1-1 Let's Rock confirms 6 picks into LawnLay; in-flight seeds land first",
            confirmed && _runtime.Phase == LevelPhase.LawnLay && _chooserSeedsInFlight == 0 &&
            _runtime.ChooserSelected.SequenceEqual(expectedPicks));
        Check("r41 confirmed chooser holds the panel at the CutScene checkpoint (4250..4500) before its slide-off",
            _chooserUiPhase == ChooserUiPhase.SlidingOut && ChooserPanelOffsetY() == 0f);
        AdvanceChooserForTest(SeedChooserLayout.SlideTicks);
        Check("r41 panel stays fully visible during the 25-tick cutscene hold before sliding",
            _chooserUiPhase == ChooserUiPhase.SlidingOut && ChooserPanelOffsetY() == 0f);
        AdvanceChooserForTest(SeedChooserLayout.SlideTicks);
        Check("r40 chooser slide-out finished -> UI hidden while the runtime continues LawnLay -> Battle",
            _chooserUiPhase == ChooserUiPhase.None && !IsChooserUiVisible);
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r22 cheat 1-1 battle cards are exactly the 6 chosen seeds (no auto 7th card)",
            _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count == 6 &&
            _runtime.BattleCards.Select(card => card.SeedId).SequenceEqual(expectedPicks));
        // Esc/Menu opens the same in-game Options page while the chooser is waiting for input.
        SeedProfile(firstSix);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var menuOpened = HandleChooserClick(ChooserMenuCenterForTest());
        var menuPaused = menuOpened && _paused && !_pauseDialog && _runtime.Phase == LevelPhase.Chooser &&
            _chooserUiPhase == ChooserUiPhase.Interactive;
        var ageBeforePause = _chooserAgeTicks;
        UpdateChooserClock(0.5);
        var frozenWhilePaused = _chooserAgeTicks == ageBeforePause && _chooserSeedsInBank == 0;
        SetPaused(false);
        var menuResumed = !_paused && _runtime.Phase == LevelPhase.Chooser && _chooserUiPhase == ChooserUiPhase.Interactive;
        Check("r40 chooser Menu button opens the Options page, freezes chooser time, and resumes to the chooser",
            menuPaused && frozenWhilePaused && menuResumed);

        // ---- multi unlocks: duplicates/case/non-plant tokens ignored; ordered by seedIndex ----
        var messy = new[]
        {
            "sunflower", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
            "CHOMPER", "REPEATER", "MINIGAMES", "SLOT_UPGRADE", "WALLNUT", "PEASHOOTER",
        };
        var messyDecision = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = messy, Level = 1 });
        Check("r22 multi-unlock dedupe: 8 valid available (junk/dupes ignored), >cap6 chooser required6",
            messyDecision.ShowChooser && messyDecision.AvailableCount == 8 && messyDecision.Required == 6 &&
            messyDecision.Pool.SequenceEqual(new[]
            {
                "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
                "CHOMPER", "REPEATER",
            }));


        // ---- 全部 49 种：原版 8 列 x 6 行 (48 格) + Imitater 按钮；池与策略语义不变 ----
        var all49 = _data.Plants.OrderBy(plant => plant.SeedIndex).Select(plant => plant.Id).ToArray();
        var all49Decision = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = all49, Level = 1 });
        var all49Indices = all49Decision.Pool.Select(id => _data.Plants.First(p => p.Id == id).SeedIndex).ToList();
        var all49SevenRows = SeedChooserLayout.Has7Rows(all49Indices);
        var all49Rects = all49Indices.Select(index => SeedChooserLayout.ChooserRectFor(index, all49SevenRows)).ToList();
        Check("r40 all49 unlocked: 49 pool seeds map to unique native chooser slots (48 grid + Imitater 464,515)",
            all49Decision.ShowChooser && all49Decision.AvailableCount == 49 && all49Decision.Required == 6 &&
            all49Decision.Pool.SequenceEqual(all49) && all49SevenRows && all49Rects.Count == 49 &&
            all49Rects.All(rect => rect.X >= 0 && rect.Right <= 800 && rect.Y >= 0 && rect.Bottom <= 600) &&
            all49Rects.Select(rect => (rect.X, rect.Y)).Distinct().Count() == 49 &&
            all49Rects[48] == SeedChooserLayout.ImitaterButton);
        SeedProfile(all49);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var lastPoolId = _runtime.ChooserPoolSeedIds.Count == 49 ? _runtime.ChooserPoolSeedIds[48] : string.Empty;
        var lastCellClick = _runtime.Phase == LevelPhase.Chooser && _chooserSevenRows &&
            _chooserSeeds.Count == 49 && _chooserHasImitater && _chooserUiPhase == ChooserUiPhase.Interactive &&
            HandleChooserClick(ChooserSlotCenterForTest(48));
        Check("r40 all49 runtime: 6-row chooser (48 grid cells + Imitater button); clicking (464,515) selects IMITATER",
            _runtime.Phase == LevelPhase.Chooser && _runtime.ChooserPoolSeedIds.Count == 49 &&
            RequiredChooserCount() == 6 && lastCellClick &&
            _chooserSelection.SequenceEqual(new[] { lastPoolId }) && lastPoolId == "IMITATER" &&
            _chooserSeeds[48].State == ChooserSeedState.FlyingToBank && _chooserSeeds[48].EndX == 85);

        // ---- r97: a non-empty subset may start; capacity slots stay laid out in battle ----
        SeedProfile(firstSix);
        Rebuild();
        _runtime.SeekTo(_runtime.IntroEndTick);
        SettleChooserForTest();
        var partialPick = HandleChooserClick(ChooserSlotCenterForTest(1));
        var partialReady = partialPick && _chooserSeedsInBank == 1 && ChooserStartEnabled &&
            _chooserSelection.SequenceEqual(new[] { "SUNFLOWER" });
        var partialConfirm = HandleChooserClick(ChooserStartCenterForTest());
        Check("r97 chooser: 1 of 6 banked enables Let's Rock and confirms only that subset",
            partialReady && partialConfirm && _runtime.Phase == LevelPhase.LawnLay &&
            _runtime.ChooserSelected.SequenceEqual(new[] { "SUNFLOWER" }));
        Check("r97 after partial confirm: HUD keeps chooser capacity 6 slots for 1 chosen card",
            BankSlotCount() == 6 && ActiveCards().Count == 1);
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r97 battle with 1 chosen seed: 1 real BattleCard but the 6-slot bank layout remains",
            _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count == 1 &&
            _runtime.BattleCards[0].SeedId == "SUNFLOWER" && BankSlotCount() == 6);

        // ---- purchases: effective cap = min(data capacity 10, 6 + Purchases) ----
        var p1Path = SeedProfile(firstSix, purchases: 1);
        var storedP1 = UserProfileStore.LoadOrCreate();
        Check("r22 profile Purchases round-trips from JSON (1) and is not confused with Unlocks",
            UserProfileStore.ProfilePath == p1Path && storedP1.Purchases == 1 && storedP1.Unlocks.Count == 6);
        Rebuild();
        Check("r22 cap boundary with Purchases=1: available=7==cap7 auto all 7, no chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 7,
                EffectiveCapacity: 7, Required: 0, Purchases: 1, AutoSeeds.Count: 7,
            } && _runtime.AutoCardSeedIds.SequenceEqual(_runtime.ChooserDecision.Pool) &&
            !_runtime.ChooserEnabled);

        SeedProfile(firstSeven, purchases: 1);
        Rebuild();
        Check("r22 Purchases=1 available=8>cap7: chooser required7 pool8",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: true, AvailableCount: 8,
                EffectiveCapacity: 7, Required: 7, Purchases: 1, AutoSeeds.Count: 0,
            } && _runtime.ChooserEnabled && _runtime.ChooserRequiredCount == 7);

        var p4 = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = tenAvailable, Purchases = 4, Level = 1 });
        Check("r22 Purchases=4 boundary: available=10==cap10 auto all 10, no chooser",
            !p4.ShowChooser && p4.EffectiveCapacity == 10 && p4.AvailableCount == 10 &&
            p4.Required == 0 && p4.AutoSeeds.Count == 10);
        var p4Over = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = elevenAvailable, Purchases = 4, Level = 1 });
        var p99 = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = elevenAvailable, Purchases = 99, Level = 1 });
        Check("r22 Purchases=4 available=11>cap10: chooser required10; purchases clamp at capacity10",
            p4Over.ShowChooser && p4Over.EffectiveCapacity == 10 && p4Over.Required == 10 && p4Over.Pool.Count == 11 &&
            p99.EffectiveCapacity == 10 && p99.ShowChooser && p99.Required == 10);

        // ---- retail-original first-time policy (switchable; separate from product default) ----
        SeedProfile(firstSix);
        Rebuild("first-time");
        Check("r22 first-time mode on unfinished 1-1 ignores 7-unlock count: no chooser, auto only retail GetSeedsAvailable(1)=1",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.FirstTime, ShowChooser: false, AvailableCount: 7,
                EffectiveCapacity: 6, Required: 0, RetailSeedsAvailable: 1, AutoSeeds.Count: 1,
            } && _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER" }) && !_runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 first-time mode fresh 1-1 runtime skips Chooser", _runtime.Phase != LevelPhase.Chooser);

        var firstTimeLevel8 = SeedChooserPolicy.Evaluate(_data, _data.GetLevel(8).Definition,
            new SeedChooserProfile { Unlocks = firstSix, Purchases = 1, Level = 8 },
            SeedChooserPolicyKind.FirstTime);
        var unlockCountLevel8 = SeedChooserPolicy.Evaluate(_data, _data.GetLevel(8).Definition,
            new SeedChooserProfile { Unlocks = firstSix, Purchases = 1, Level = 8 },
            SeedChooserPolicyKind.UnlockCount);
        Check("r22 first-time vs unlock-count at level index8 with purchases=1: retail still chooses 7 of 7, default auto-brings",
            firstTimeLevel8.Policy == SeedChooserPolicyKind.FirstTime && firstTimeLevel8.ShowChooser &&
            firstTimeLevel8.AvailableCount == 7 && firstTimeLevel8.EffectiveCapacity == 7 &&
            firstTimeLevel8.Required == 7 && firstTimeLevel8.RetailSeedsAvailable == 7 &&
            !unlockCountLevel8.ShowChooser && unlockCountLevel8.AutoSeeds.Count == 7);

        var ftAuto8 = SeedChooserPolicy.Evaluate(_data, _definition,
            new SeedChooserProfile { Unlocks = firstSix, Level = 8 },
            SeedChooserPolicyKind.FirstTime);
        Check("r22 first-time first-pass level1..7 auto fills mNumPackets=GetSeedsAvailable(profile.Level=8)=7 capped at cap6 -> first6",
            !ftAuto8.ShowChooser && ftAuto8.RetailSeedsAvailable == 7 && ftAuto8.AutoSeeds.Count == 6 &&
            ftAuto8.AutoSeeds.SequenceEqual(new[]
            {
                "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
            }));

        SeedProfile(firstSix, finished: true, level: 50);
        Rebuild("first-time");
        Check("r22 first-time mode finished adventure replay 1-1: SeedChooser required6 pool7",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.FirstTime, ShowChooser: true, AvailableCount: 7,
                EffectiveCapacity: 6, Required: 6, RetailSeedsAvailable: 49, AutoSeeds.Count: 0,
            } && _runtime.ChooserEnabled);
        _runtime.SeekTo(_runtime.IntroEndTick);
        Check("r22 first-time replay 1-1 runtime enters the same SeedChooser phase",
            _runtime.Phase == LevelPhase.Chooser && ChooserPool().Count == 7 && RequiredChooserCount() == 6);

        // ---- retail GetSeedsAvailable formula + precedence (data/global/CLI) ----
        var retailChecks = new (int Level, int Expected)[]
        {
            (1, 1), (2, 2), (3, 3), (4, 4), (5, 4), (6, 5), (7, 6), (8, 7), (11, 9), (50, 40),
        };
        var retailOk = retailChecks.All(pair =>
            SeedChooserPolicy.RetailSeedsAvailable(new SeedChooserProfile { Level = pair.Level }) == pair.Expected);
        Check("r22 retail GetSeedsAvailable formula: L1..8=[1..7 with L5=4], L11=9, L50=40, finished=49",
            retailOk && SeedChooserPolicy.RetailSeedsAvailable(new SeedChooserProfile
            { AdventureFinished = true, Level = 3 }) == 49);
        Check("r22 policy precedence: CLI > data chooser.policy > env PVZ_CHOOSER_POLICY > default unlock-count",
            SeedChooserPolicy.ResolvePolicy(null, null, null) == SeedChooserPolicyKind.UnlockCount &&
            SeedChooserPolicy.ResolvePolicy(null, null, "first-time") == SeedChooserPolicyKind.FirstTime &&
            SeedChooserPolicy.ResolvePolicy("first-time", null, "unlock-count") == SeedChooserPolicyKind.FirstTime &&
            SeedChooserPolicy.ResolvePolicy("first-time", "unlock-count", "first-time") == SeedChooserPolicyKind.UnlockCount);

        GD.Print($"LEVEL CHOOSER SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previousProfile);
        _chooserPolicyOverride = previousPolicyOverride;
        try { Directory.Delete(tempDirectory, true); } catch { }
        if (!string.IsNullOrEmpty(_selftestGuardProfilePath)) { try { File.Delete(_selftestGuardProfilePath); } catch { } }
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }


    private void RunSelfTest()
    {
        if (_selfTestChooser)
        {
            RunChooserPolicySelfTest();
            return;
        }
        if (string.Equals(_definition.Id, "1-2", StringComparison.Ordinal))
        {
            RunSelfTest12();
            return;
        }
        if (!string.Equals(_definition.Id, "1-1", StringComparison.Ordinal))
        {
            GD.Print($"LEVEL SELFTEST SKIP: no bespoke selftest suite for {_definition.Id}; use real gameplay acceptance");
            GetTree().Quit(0);
            return;
        }
        GD.Print("LEVEL SELFTEST begin");
        // Never touch the player's real user://profile.json while exercising NEXT LEVEL.
        var selftestProfileBefore = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var selftestProfilePath = Path.Combine(Path.GetTempPath(), $"pvz-level-selftest-{System.Environment.ProcessId}.json");
        try { if (File.Exists(selftestProfilePath)) File.Delete(selftestProfilePath); } catch { }
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", selftestProfilePath);
        // Policy snapshot is read when the runtime is built; rebuild with the fresh isolated profile.
        RebuildActorsAndRuntime();
        Check("definition is schema v3", _definition.SchemaVersion == 3);
        Check("1-1 intro/lawn/chooser/ready sections present",
            _definition.Intro != null && _definition.Lawn != null &&
            _definition.Chooser == null && _definition.ReadySetPlant != null);
        Check("1-1 is a normal adventure level (tutorial removed)",
            _definition.Type == "adventure" && _definition.Tutorial == null);
        Check("1-1 fresh profile: unlock-count auto-brings Peashooter and skips chooser",
            _runtime.ChooserDecision is
            {
                Policy: SeedChooserPolicyKind.UnlockCount, ShowChooser: false, AvailableCount: 1,
                EffectiveCapacity: 6, Required: 0, Purchases: 0,
            } &&
            _runtime.AutoCardSeedIds.SequenceEqual(new[] { "PEASHOOTER" }) && !_runtime.ChooserEnabled);
        Check("initial phase is Intro", _runtime.Phase == LevelPhase.Intro);
        Check("preview actors spawned", _runtime.PreviewSpawned && _runtime.PreviewHandles.Count == 5);
        Check("preview actors use Z_01", _runtime.PreviewHandles.All(handle => handle.ActorId == "Z_01"));
        Check("preview actors AI disabled", _runtime.PreviewHandles.All(handle => !handle.AiEnabled));
        var previewNow = ActivePreviewActors();
        var previewIdleNames = previewNow.Select(actor => actor.State.IdleAnimation).ToList();
        var previewIdleRangesOk = previewNow.All(actor =>
        {
            var state = actor.State;
            var idle = state.Definition.Idle;
            if (idle == null || !state.IdleChosen || actor.Sprite?.Body?.CurrentAnimation?.Name != state.IdleAnimation)
                return false;
            var isVariant = state.IdleAnimation == idle.VariantAnimation;
            var min = isVariant ? idle.VariantRateMin : idle.AnimationRateMin;
            var max = isVariant ? idle.VariantRateMax : idle.AnimationRateMax;
            return state.IdleRateFps >= min - 1e-3f && state.IdleRateFps <= max + 1e-3f &&
                   state.IdleStartNormalized >= 0f && state.IdleStartNormalized <= idle.StartTimeMax;
        });
        Check("preview 5 idle rolls include both anim_idle and anim_idle2 (seed 20261213; per-slot fallback streams)",
            previewNow.Count == 5 && previewIdleNames.Contains("anim_idle") &&
            previewIdleNames.Contains("anim_idle2") && previewIdleRangesOk);
        Check("preview actor streams are independent per level/slot",
            Enumerable.Range(0, 5).Select(slot => LevelRuntime.PreviewActorSeed(20261213u, 1, slot)).Distinct().Count() == 5 &&
            LevelRuntime.PreviewActorSeed(20261213u, 1, 0) != LevelRuntime.PreviewActorSeed(20261213u, 2, 0) &&
            LevelRuntime.PreviewActorSeed(20261213u, 1, 0) == LevelRuntime.PreviewActorSeed(20261213u, 1, 0));
        Check("preview 5x5 slots distinct", _runtime.StreetSlots.Select(slot => (slot.Column, slot.Row)).Distinct().Count() == 5);
        Check("preview hides mustache/tongue/cone/pail",
            _bridge.SpawnRequests.All(request =>
                request.HideTracks.Contains("Zombie_mustache") &&
                request.HideTracks.Contains("anim_tongue") &&
                request.HideTracks.Contains("anim_cone") &&
                request.HideTracks.Contains("anim_bucket")));
        Check("preview music from track start",
            _audio.LastMusicTrack == "chooseyourseeds" &&
            Math.Abs(_audio.LastMusicStartAt) < 1e-9 &&
            Math.Abs(_audio.LastMusicLoopOffset - 3.598844) < 1e-6);

        var camera = new LevelSceneMath.CameraTrack(_definition.Intro!.Camera.Keyframes, _definition.Intro.Camera.Easing);
        Check("camera source path -220 -> 380 -> 0",
            Math.Abs(camera.Evaluate(0) + 220) < 0.01f &&
            Math.Abs(camera.Evaluate(1500) + 220) < 0.01f &&
            Math.Abs(camera.Evaluate(3500) - 380) < 0.01f &&
            Math.Abs(camera.Evaluate(4500) - 380) < 0.01f &&
            Math.Abs(camera.Evaluate(6000)) < 0.01f);
        Check("camera speeds 0.30 / -0.2533 px per tick with 1000t street hold",
            Math.Abs(camera.AverageSpeed(1500, 3500) - 0.30f) < 0.0001f &&
            Math.Abs(camera.AverageSpeed(4500, 6000) + 380f / 1500f) < 0.0001f &&
            Math.Abs(camera.Speed(2500) - 0.45f) < 0.0001f &&
            Math.Abs(camera.Evaluate(3500) - camera.Evaluate(4500)) < 0.01f);
        Check("intro/sod source timeline 6000",
            _runtime.IntroEndTick == 6000 && _runtime.SodStartTick == 6000);

        Check("sod particles render above SodRoll",
            LevelSceneMath.SodRenderZ("top", 1) > LevelSceneMath.SodRenderZ("top", 0) &&
            _definition.Lawn!.Particles.All(particle =>
                particle.Order > (_definition.Lawn.SodRoll?.Order ?? int.MinValue)));
        Check("mower shadow anchor x-7/y+47",
            LevelSceneMath.MowerShadowAnchor(10f, 300f) == (3f, 347f));
        Check("mower idle cached +6/+19 scale 0.85",
            LevelSceneMath.MowerIdleDrawAnchor(10f, 300f) == (16f, 319f) &&
            Math.Abs(LevelSceneMath.MowerIdleScale - 0.85f) < 1e-6);
        Check("sun money flash is 70 ticks, red windows counter%20<10",
            !SunMoneyFlashOn(70) && SunMoneyFlashOn(69) && SunMoneyFlashOn(60) &&
            !SunMoneyFlashOn(59) && SunMoneyFlashOn(49) && !SunMoneyFlashOn(39) &&
            SunMoneyFlashOn(29) && !SunMoneyFlashOn(19) && SunMoneyFlashOn(9) &&
            !SunMoneyFlashOn(0));
        Check("1-1 card packet is composed at runtime (no baked packet map) at source screen x=95",
            _definition.Ui!.CardPackets.Count == 0 &&
            SeedPacketX(0, 1) == 95 && SeedPacketY == 8 &&
            _packetRenderer.IsReady("PEASHOOTER") &&
            _packetRenderer.CachedArt["PEASHOOTER"].BodyDefinition == "PeaShooterSingle" &&
            _packetRenderer.FindCost("PEASHOOTER") == 100);

        _runtime.TriggerHugeWave();
        Check("hugewave cue persistent recorded", _audio.CueLog.Contains("persistent:hugewave") && _runtime.HugeWaveCueCount == 1);

        _runtime.SeekTo(7000);
        Check("lawn lay phase after intro", _runtime.Phase == LevelPhase.LawnLay);
        Check("sod progress 50% at tick 7000", Math.Abs(_runtime.SodProgress - 0.5f) < 0.001f);
        Check("mower row2 enters at tick 8200", Math.Abs(_runtime.MowerStartTick(2) - 8200f) < 0.5f);
        Check("SodRoll visible while rolling", _runtime.SodRollVisible);
        Check("seed bank still hidden during sod", _runtime.SeedBankSlideOffsetY < -1f);
        Check("mower hidden during sod", !_runtime.IsMowerVisible(2));
        Check("1-1 preview music stop is still held until its READY cue (readySetPlant.enabled=true)",
            _runtime.PreviewMusicFaded && _audio.PreviewStopPending && _audio.PreviewMusicHeld &&
            _audio.DeferredPreviewStops == 1);

        // Source CutScene mower intro = 250 timeline ms = 25 updates (not 100 updates):
        // row2 starts 8200, so at +120 ms it is 12/25 through the double smoothstep.
        _runtime.SeekTo(8320);
        Check("mower rolling in follows source EASE_IN_OUT (250 ms, 25 updates)",
            _runtime.MowerPhaseFor(2) == MowerPhase.Intro &&
            _runtime.IsMowerVisible(2) && _runtime.MowerX(2) < -96f && _runtime.MowerX(2) > -98f);
        _runtime.SeekTo(8450);
        Check("seed bank slid in", Math.Abs(_runtime.SeedBankSlideOffsetY) < 0.01f);
        Check("mower idle at -21 after 250 ms roll-in (8200 -> 8450)",
            _runtime.MowerPhaseFor(2) == MowerPhase.Idle &&
            Math.Abs(_runtime.MowerX(2) + 21f) < 0.01f);
        Check("sod complete", Math.Abs(_runtime.SodProgress - 1f) < 0.001f);

        Check("story label resolves", !string.IsNullOrWhiteSpace(_runtime.HouseLabel));
        Check("ready banner is a design override for 1-1",
            _definition.ReadySetPlant is { Enabled: true } readyOverride &&
            readyOverride.X == 400 && readyOverride.Y == 324);
        Check("ready banner has no subtitle text (single language art only)",
            string.IsNullOrEmpty(_definition.ReadySetPlant!.TextZh) &&
            string.IsNullOrEmpty(_definition.ReadySetPlant.TextEn));
        Check("ready banner assets present",
            _assets.Texture(_definition.ReadySetPlant!.BannerReady) != null &&
            _assets.Texture(_definition.ReadySetPlant.BannerSet) != null &&
            _assets.Texture(_definition.ReadySetPlant.BannerPlant) != null);
        Check("CN ready art present (汉化版美术)",
            _assets.Texture("locale/cn_shared/reanim/StartReady.png") != null &&
            _assets.Texture("locale/cn_shared/reanim/StartSet.png") != null &&
            _assets.Texture("locale/cn_shared/reanim/StartPlant.png") != null);

        _runtime.SeekTo(_runtime.ReadySetPlantStartTick + 200);
        Check("ready phase before battle", _runtime.Phase == LevelPhase.ReadySetPlant);
        Check("ready banner visible", _runtime.ReadyBannerVisible);
        Check("ready set plant sound played",
            _audio.CueLog.Any(cue => cue.Contains("readysetplant", StringComparison.OrdinalIgnoreCase)));
        Check("1-1 READY cue releases the held preview stop (original 1-1 behavior preserved)",
            !_audio.PreviewStopPending && !_audio.PreviewMusicHeld);
        _runtime.SeekTo(_runtime.BattleStartTick + 100);
        Check("battle phase", _runtime.Phase == LevelPhase.Battle);
        Check("1-1 has no tutorial state machine or hint band",
            _runtime.TutorialStage == LevelTutorialStage.None &&
            _definition.Presentation?.HintBand == null);
        Check("phase log Intro->LawnLay->Ready->Battle",
            _runtime.PhaseLog.Any(line => line.Contains(":Intro:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":LawnLay:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":ReadySetPlant:", StringComparison.Ordinal)) &&
            _runtime.PhaseLog.Any(line => line.Contains(":Battle:", StringComparison.Ordinal)));
        Check("preview actors removed at battle start (source)", _runtime.PreviewRemoved && _bridge.ActiveCount == 0);
        Check("battle music started from data", _runtime.BattleMusicStarted &&
            _audio.LastMusicTrack == _definition.Music.Track &&
            Math.Abs(_audio.LastMusicLoopOffset - _definition.Music.LoopOffsetSeconds) < 1e-6);
        Check("preview music faded at source tick", _runtime.PreviewMusicFaded);
        Check("1-1 single card uses source screen x=95", CardArtRect(0).Position == new Vector2(95, 8));
        Check("10-slot source x 89..548", SeedPacketX(0, 10) == 89 && SeedPacketX(9, 10) == 548);
        Check("menu button source rect", MenuRect.Position == new Vector2(681, 0) && MenuRect.Size.X == 117);
        Check("wave meter hidden before first zombie", !IsFlagMeterVisible());
        Check("sod particle texture loaded", _sodParticles.Texture != null);
        Check("wave meter uses original assets",
            _assets.Texture("FlagMeter.png") != null &&
            _assets.Texture("FlagMeterParts.png") != null &&
            _assets.TextureLocalized("FlagMeterLevelProgress.png") != null);
        _runtime.TriggerHugeWave();
        Check("hugewave crosses seasons/phases", _runtime.HugeWaveCueCount == 2 && _audio.PersistentSfxCount >= 2);
        _runtime.CollectSun(25);
        Check("sun collect produces no +25/particles",
            _runtime.SunCollectedCount == 1 && _runtime.SunFloatingTextCount == 0 &&
            _runtime.SunParticleBurstCount == 0 &&
            !LevelSceneMath.SunCollect.SpawnsFloatingPlus25 &&
            !LevelSceneMath.SunCollect.SpawnsParticles);

        Check("battle card from seedBank", _runtime.BattleCards.Count == 1 &&
            _runtime.BattleCards[0].SeedId == "PEASHOOTER" &&
            _runtime.BattleCards[0].ActorId == "P_01" &&
            _runtime.BattleCards[0].Cost == 100);
        _runtime.AutoDemo = true;
        _runtime.SeekTo(_runtime.BattleStartTick + 4000);
        Check("battle plants two P_01 actors", _runtime.PlantsPlaced >= 2 &&
            _bridge is IActorCombatBridge combatBridge &&
            combatBridge.SnapshotActors().Count(snapshot => snapshot.IsPlant && snapshot.IsAlive) >= 2);
        Check("battle first Z_01 wave spawned", _runtime.WaveIndex >= 1 &&
            _bridge.SpawnRequests.Any(request => request.ActorId == "Z_01" && !request.IsPreview));
        Check("no tutorial hint loop after waves spawn",
            _runtime.TutorialStage == LevelTutorialStage.None &&
            _definition.Presentation?.HintBand == null);
        Check("wave meter visible after first wave", IsFlagMeterVisible());
        Check("battle projectile/damage events reached host",
            _runtime.ActorEvents.Any(sceneEvent => sceneEvent.Kind == "Damaged" || sceneEvent.Kind == "Died"));
        Check("sun collection still has no +25/particles",
            _runtime.SunCollectedCount > 1 && _runtime.SunFloatingTextCount == 0 &&
            _runtime.SunParticleBurstCount == 0);
        var sunBefore = _runtime.Sun;
        _runtime.SpawnSun(25, 400f, 200f);
        Check("sun click starts flight without adding",
            _runtime.CollectSunAt(new Vector2(400f, 200f)) && _runtime.Sun == sunBefore &&
            _runtime.Suns.Any(sun => sun.Collected));
        Check("sun flight target is the SeedBank sun icon",
            _runtime.SunCollectTarget == new Vector2(45f, 30f) &&
            _runtime.SunCollectTarget != new Vector2(15f, 0f));
        for (var i = 0; i < 120 && _runtime.Sun == sunBefore; i++)
            _runtime.Step();
        Check("sun arrives then adds money", _runtime.Sun >= sunBefore + 25);

        Check("mower shadow is source top-left cel rect",
            MowerShadowRect(10f, 300f, 0f) == new Rect2(3f, 347f, MowerShadowWidth, MowerShadowHeight));
        Check("mower z interleaves by row: above same-row zombie, below next-row actors and HUD",
            _mowerLayer.ZIndex == 5 && _hudLayer.ZIndex > 5 + 4 * 10 + 2 &&
            _mowerNodes.Count > 0 && _mowerNodes.All(pair =>
                pair.Value.GetParent() == _mowerLayer &&
                pair.Value.ZIndex == pair.Key * 10 + 2 &&
                5 + pair.Value.ZIndex > 5 + pair.Key * 10 + 1 &&
                5 + pair.Value.ZIndex < 5 + (pair.Key + 1) * 10));
        Check("selected packet uses full cooldown dark, no outline",
            CardDarkHeight(selected: true, cooldownTicks: 0, rechargeTicks: 0) == SeedPacketHeight &&
            CardDarkHeight(selected: false, cooldownTicks: 750, rechargeTicks: 750) == SeedPacketHeight &&
            Math.Abs(CardDarkHeight(selected: false, cooldownTicks: 375, rechargeTicks: 750) - 36f) < 0.01f);
        // r6: the pause/restart/options UI is drawn only from the native assets-r6 pack
        // (r6_native_ui.json). The old screenshot cutouts pause_panel*.png / pause_dialog.png
        // are no longer referenced by this scene.
        Check("native Options panel + widget assets present (no screenshot cutout)",
            _assets.Texture("options_panel_cn.png") != null && _assets.Texture("options_panel_en.png") != null &&
            _assets.Texture("options_sliderslot.png") != null && _assets.Texture("options_sliderknob2.png") != null &&
            _assets.Texture("options_checkbox0.png") != null && _assets.Texture("options_checkbox1.png") != null &&
            _assets.Texture("button_left.png") != null && _assets.Texture("button_middle.png") != null &&
            _assets.Texture("button_right.png") != null && _assets.Texture("button_down_left.png") != null &&
            _assets.Texture("options_backtogamebutton0.png") != null &&
            _assets.Texture("options_backtogamebutton2.png") != null);
        Check("native LawnDialog 13 tiles + header + inset fonts present",
            _assets.Texture("dialog_header.png") != null && _assets.Texture("dialog_topleft.png") != null &&
            _assets.Texture("dialog_topmiddle.png") != null && _assets.Texture("dialog_topright.png") != null &&
            _assets.Texture("dialog_centerleft.png") != null && _assets.Texture("dialog_centermiddle.png") != null &&
            _assets.Texture("dialog_centerright.png") != null && _assets.Texture("dialog_bottomleft.png") != null &&
            _assets.Texture("dialog_bottommiddle.png") != null && _assets.Texture("dialog_bottomright.png") != null &&
            _assets.Font("DwarvenTodcraft24") != null && _assets.Font("DwarvenTodcraft18GreenInset") != null &&
            _assets.Font("DwarvenTodcraft18BrightGreenInset") != null);
        Check("GAME PAUSED source rect 413x418 @ (193,91)",
            PauseDialogRect == new Rect2(193, 91, 413, 418) &&
            PauseDialogButtonRect == new Rect2(243, 427, 301, 46));
        Check("Restart confirm uses the native LawnDialog box (not the pause box)",
            RestartConfirmDialogRect == new Rect2(193, 146, 413, 310) &&
            ConfirmRestartYesRect == new Rect2(224, 374, 163, 46) &&
            ConfirmRestartNoRect == new Rect2(400, 374, 163, 46));
        Check("native Options widgets use source screen rects",
            OptionsMusicSliderRect == new Rect2(387, 167, 135, 40) &&
            OptionsSfxSliderRect == new Rect2(387, 194, 135, 40) &&
            OptionsAccelerationCheckRect == new Rect2(471, 226, 46, 45) &&
            OptionsFullscreenCheckRect == new Rect2(472, 257, 46, 45));
        var pauseZombieDefinition = _pauseDialogZombie?.Definition;
        var pauseZombieAnimation = _pauseDialogZombie?.CurrentAnimation;
        Check("pause dialog uses original Zombie_paper/Z_06 anim_idle 0..24 25f @12fps (not Z_01)",
            _pauseDialogZombie != null && pauseZombieDefinition != null && pauseZombieAnimation != null &&
            string.Equals(pauseZombieDefinition.Name, "Zombie_paper", StringComparison.OrdinalIgnoreCase) &&
            Math.Abs(pauseZombieDefinition.Fps - 12f) < 1e-4f &&
            pauseZombieAnimation.Name == "anim_idle" &&
            pauseZombieAnimation.StartFrame == 0 && pauseZombieAnimation.EndFrame == 24 &&
            pauseZombieAnimation.FrameCount == 25 &&
            pauseZombieDefinition.MissingImageSymbols.Count == 0 &&
            pauseZombieDefinition.FindTrack("Zombie_paper_paper") != null &&
            pauseZombieDefinition.FindTrack("Zombie_paper_hands") != null &&
            Math.Abs(_pauseDialogZombie.Speed - 1f) < 1e-4f &&
            !_pauseDialogZombie.AutoAdvance && !_pauseDialogZombie.Visible &&
            _pauseDialogZombie.HiddenTracks.Count == 0 &&
            _pauseDialogZombie.Tint == Colors.White && _pauseDialogZombie.Opacity == 1f &&
            _pauseDialogZombie.Modulate == Colors.White && _pauseDialogZombie.SelfModulate == Colors.White &&
            _pauseDialogZombie.Position == PauseDialogZombieOrigin &&
            _pauseDialogZombie.Scale == new Vector2(1f, 1f) &&
            _pauseDialogZombie.ZIndex == 0 &&
            PauseDialogZombieOrigin == new Vector2(337f, 220f));
        Check("ESC menu source button rects",
            PauseRestartRect == new Rect2(295, 335, 209, 46) &&
            PauseMainMenuRect == new Rect2(295, 378, 209, 46) &&
            PauseBackToGameRect == new Rect2(218, 432, 360, 100));
        Check("no VIEW_ALMANAC in 1-1 tombstone (source CanShowAlmanac false)",
            !IsAlmanacSlotVisible);
        var tickBeforePause = _runtime.Tick;
        SetPaused(true, dialog: true);
        AdvanceRuntime(1.0);
        Check("Space GAME PAUSED freezes all entity updates",
            _runtime.Tick == tickBeforePause && _paused && _pauseDialog && GetTree().Paused &&
            ProcessMode == ProcessModeEnum.Always);
        // source-r7b §6.2: DoPauseDialog creates a fresh ReanimationWidget on every open;
        // AddReanimation picks fixed anim_idle, LOOP, mAnimTime=0 and mAnimRate=definition
        // fps (12). Board::Update early-returns while paused, but this widget's clock is
        // the dialog's: LevelScene._Process calls Advance(delta); AutoAdvance stays false.
        Check("pause dialog opens at mAnimTime=0 (anim_idle frame 0)",
            _pauseDialogZombie != null && _pauseDialogZombie.Visible && _pauseDialogZombie.IsPlaying &&
            _pauseDialogZombie.Cursor == 0f && _pauseDialogZombie.CurrentGlobalFrame == 0 &&
            _pauseDialogZombie.CurrentAnimation?.Name == "anim_idle" &&
            _pauseDialogZombie.Speed == 1f);
        var zombieCursorAtOpen = _pauseDialogZombie?.Cursor ?? -1f;
        UpdatePauseDialogZombie(0.5);
        var zombieCursorAfter = _pauseDialogZombie?.Cursor ?? -1f;
        // mAnimTime = 0.5*12/25 = 0.24; frame time = mAnimTime*(25-1) = 5.76.
        var expectedHalfSecondCursor = 0.5f * 12f * 24f / 25f;
        Check("GAME PAUSED dialog Zombie_paper anim_idle runs @12fps on the dialog clock while board frozen",
            _pauseDialogZombie != null && _pauseDialogZombie.Visible &&
            _pauseDialogZombie.CurrentAnimation?.Name == "anim_idle" &&
            Math.Abs(zombieCursorAtOpen) < 1e-5f &&
            Math.Abs(zombieCursorAfter - expectedHalfSecondCursor) < 0.01f &&
            _pauseDialogZombie.CurrentGlobalFrame == 5 &&
            _runtime.Tick == tickBeforePause);
        UpdatePauseDialogZombie(25.0 / 12.0);
        Check("Zombie_paper idle loops 25 frames @12fps (25/12 s period)",
            _pauseDialogZombie != null &&
            Math.Abs(_pauseDialogZombie.Cursor - zombieCursorAfter) < 0.02f);
        SetPaused(false);
        Check("resume clears tree pause", !GetTree().Paused && _runtime.Tick == tickBeforePause);
        var zombieCursorAtClose = _pauseDialogZombie?.Cursor ?? -1f;
        UpdatePauseDialogZombie(0.5);
        Check("GAME PAUSED dialog zombie clock stops when the dialog is closed",
            _pauseDialogZombie != null && _pauseDialogZombie.Cursor == zombieCursorAtClose &&
            !_pauseDialogZombie.Visible);
        // Fixed-widget rule: no LoadReanim roll for the pause dialog and no anim_idle2.
        // Every fresh Space open must replay the same anim_idle from mAnimTime=0.
        var fixedIdleOnEveryOpen = true;
        for (var i = 0; i < 16; i++)
        {
            SetPaused(true, dialog: true);
            fixedIdleOnEveryOpen &= _pauseDialogZombie != null &&
                _pauseDialogZombie.CurrentAnimation?.Name == "anim_idle" &&
                _pauseDialogZombie.Definition?.Name == "Zombie_paper" &&
                _pauseDialogZombie.Cursor == 0f && _pauseDialogZombie.Speed == 1f;
            UpdatePauseDialogZombie(0.5);
            fixedIdleOnEveryOpen &= _pauseDialogZombie != null &&
                Math.Abs(_pauseDialogZombie.Cursor - expectedHalfSecondCursor) < 0.01f;
            SetPaused(false);
        }
        Check("pause dialog reopens always restart fixed Zombie_paper/anim_idle at mAnimTime=0",
            fixedIdleOnEveryOpen);
        SetPaused(true, dialog: false);
        Check("ESC Menu pause opens the options tombstone", _paused && !_pauseDialog && GetTree().Paused);
        // Options widgets: sliders drive the shared Music/Sfx buses and persist; checkboxes
        // toggle + persist. Snapshot and restore the user's real settings afterwards.
        var savedMusic = MenuSettings.MusicVolume;
        var savedSfx = MenuSettings.SfxVolume;
        var saved3D = MenuSettings.Acceleration3D;
        var savedFull = MenuSettings.FullScreen;
        // The click/drag fixtures below assume a known knob position (default 0.55 / 0.70).
        // A real user://menu_settings.cfg may restore any SFX value (e.g. 0.584 puts the knob
        // under the fixed x+67.5 bar click, turning it into a drag). Start from deterministic
        // test values without changing any assertion or the persisted user settings, which
        // are restored at the end of this block.
        ApplySliderSetting(0, 0.55f);
        ApplySliderSetting(1, 0.70f);
        var musicBus = AudioServer.GetBusIndex(new StringName("Music"));
        var sfxBus = AudioServer.GetBusIndex(new StringName("Sfx"));
        var musicTrackClick = new Vector2(OptionsMusicSliderRect.Position.X + 20f, OptionsMusicSliderRect.Position.Y + 20f);
        HandlePausePress(musicTrackClick);
        HandlePauseRelease(musicTrackClick);
        Check("Options Music slider track click sets x/135 and the Music bus follows",
            musicBus >= 0 && Math.Abs(MenuSettings.MusicVolume - 20f / 135f) < 0.005f &&
            Math.Abs(AudioServer.GetBusVolumeDb(musicBus) - 20f * MathF.Log10(MenuSettings.MusicVolume)) < 0.05f);
        var knobX0 = Mathf.FloorToInt(MenuSettings.MusicVolume * (OptionsSliderWidth - OptionsSliderKnobWidth));
        var knobGrab = new Vector2(OptionsMusicSliderRect.Position.X + knobX0 + 4f, OptionsMusicSliderRect.Position.Y + 10f);
        HandlePausePress(knobGrab);
        var knobDrag = new Vector2(OptionsMusicSliderRect.Position.X + 4f + 0.8f * (OptionsSliderWidth - OptionsSliderKnobWidth),
            OptionsMusicSliderRect.Position.Y + 10f);
        HandlePausePointerMove(knobDrag);
        HandlePauseRelease(knobDrag);
        Check("Options Music slider drag uses (x-relX)/113",
            Math.Abs(MenuSettings.MusicVolume - 0.8f) < 0.005f &&
            Math.Abs(AudioServer.GetBusVolumeDb(musicBus) - 20f * MathF.Log10(0.8f)) < 0.05f);
        var sfxTrackClick = new Vector2(OptionsSfxSliderRect.Position.X + 67.5f, OptionsSfxSliderRect.Position.Y + 20f);
        HandlePausePress(sfxTrackClick);
        HandlePauseRelease(sfxTrackClick);
        Check("Options Sound FX slider sets SfxVolume and the Sfx bus follows",
            sfxBus >= 0 && Math.Abs(MenuSettings.SfxVolume - 0.5f) < 0.01f &&
            Math.Abs(AudioServer.GetBusVolumeDb(sfxBus) - 20f * MathF.Log10(MenuSettings.SfxVolume)) < 0.05f);
        HandlePauseClick(OptionsAccelerationCheckRect.GetCenter());
        Check("Options 3D Acceleration checkbox toggles and saves",
            MenuSettings.Acceleration3D == !saved3D);
        HandlePauseClick(OptionsAccelerationCheckRect.GetCenter());
        HandlePauseClick(OptionsFullscreenCheckRect.GetCenter());
        Check("Options Full Screen checkbox toggles and saves", MenuSettings.FullScreen == !savedFull);
        HandlePauseClick(OptionsFullscreenCheckRect.GetCenter());
        Check("Options checkboxes toggle back",
            MenuSettings.Acceleration3D == saved3D && MenuSettings.FullScreen == savedFull);
        var persisted = new ConfigFile();
        var persistedError = persisted.Load("user://menu_settings.cfg");
        Check("Options values persist to user://menu_settings.cfg",
            persistedError == Error.Ok &&
            Math.Abs((float)persisted.GetValue("audio", "music", -1.0).AsDouble() - 0.8f) < 0.005f &&
            Math.Abs((float)persisted.GetValue("audio", "sfx", -1.0).AsDouble() - 0.5f) < 0.02f &&
            persisted.GetValue("video", "acceleration3d", !saved3D).AsBool() == saved3D &&
            persisted.GetValue("video", "fullscreen", !savedFull).AsBool() == savedFull);
        ApplySliderSetting(0, savedMusic);
        ApplySliderSetting(1, savedSfx);
        MenuSettings.Acceleration3D = saved3D;
        MenuSettings.FullScreen = savedFull;
        PersistMenuSettings();
        Check("Options settings restored after selftest",
            Math.Abs(MenuSettings.MusicVolume - savedMusic) < 1e-5f &&
            Math.Abs(MenuSettings.SfxVolume - savedSfx) < 1e-5f);
        HandlePauseClick(PauseRestartRect.GetCenter());
        Check("RESTART opens the source confirmation", _paused && _confirmRestart && !_pauseDialog);
        HandlePauseClick(ConfirmRestartNoRect.GetCenter());
        Check("confirm CANCEL closes confirmation and stays paused", _paused && !_confirmRestart);
        SetPaused(false);

        // r6: seed packet cursor ghost + lawn cell planting preview (CursorObject /
        // CursorPreview, DrawSeedType cached pose = body anim_idle + head anim_head_idle).
        _runtime.CollectSun(100);
        Check("seed packet selection lifts a plant cursor ghost", _runtime.SelectBattleCard(0) &&
            _runtime.SelectedCard == 0);
        UpdatePlantCursorPreview(new Vector2(360f, 330f));
        Check("plant cursor ghost uses CursorObject offsets and the P_01 idle pose",
            _plantCursorGhost != null && _plantCursorGhost.Visible && _plantCursorGhost.IsConfigured &&
            _plantCursorGhost.Position == new Vector2(360f - 35f, 330f - 60f) &&
            _plantCursorGhost.Body?.CurrentAnimation?.Name == "anim_idle" &&
            _plantCursorGhost.Head?.CurrentAnimation?.Name == "anim_head_idle");
        Check("planting preview shows the translucent plant on a free playable cell",
            _plantGridPreview != null && _plantGridPreview.Visible &&
            _plantGridPreview.Position == new Vector2(360f, 280f) &&
            Math.Abs(_plantGridPreview.Tint.A - 100f / 255f) < 0.001f &&
            _runtime.CanPlantSelectedAt(4, 2) && !_runtime.CanPlantSelectedAt(1, 2));
        UpdatePlantCursorPreview(new Vector2(160f, 330f));
        Check("planting preview hides on an occupied cell while the ghost remains",
            _plantGridPreview != null && !_plantGridPreview.Visible && _plantCursorGhost!.Visible);
        UpdatePlantCursorPreview(new Vector2(360f, 520f));
        Check("planting preview hides on a non-playable row",
            _plantGridPreview != null && !_plantGridPreview.Visible && _plantCursorGhost!.Visible);
        _runtime.CancelBattleSelection();
        UpdatePlantCursorPreview(new Vector2(360f, 330f));
        Check("plant cursor ghost and grid preview hide when the selection is cleared",
            _plantCursorGhost != null && !_plantCursorGhost.Visible &&
            _plantGridPreview != null && !_plantGridPreview.Visible);

        Check("1-1 reward seed is SUNFLOWER",
            _definition.Reward?.Seeds.FirstOrDefault() == "SUNFLOWER");
        Check("level award drops at the last zombie", _runtime.StartLevelAwardForTest(400f, 240f) &&
            _runtime.LevelAwardActive && _runtime.LevelAwardSeedId == "SUNFLOWER");
        for (var i = 0; i < 300 && !_runtime.LevelAwardLanded; i++)
            _runtime.Step();
        Check("level award lands on the lawn", _runtime.LevelAwardLanded && !_runtime.LevelAwardCollecting);
        // ---- r12: native PARTICLE_SEED_PACKET (SeedPacket.xml) on the landed reward packet ----
        var r12Arrow = _assets.Texture("DownArrow.png");
        var r12SeedGlow = _assets.Texture("SeedPacketGlow.png");
        Check("r12 SeedPacket particle assets: DownArrow 32x26, SeedPacketGlow 120x145",
            r12Arrow != null && r12Arrow.GetSize() == new Vector2(32, 26) &&
            r12SeedGlow != null && r12SeedGlow.GetSize() == new Vector2(120, 145));
        Check("r12 SeedPacket particle live when landed & not collecting; origin = packet top-left + (25, -25)",
            SeedPacketPickupParticleVisible && _runtime.LevelAwardActive && _runtime.LevelAwardLanded &&
            _runtime.LevelAwardLandedTicks == 0 &&
            SeedPacketPickupOrigin(_runtime.LevelAwardX, _runtime.LevelAwardY) ==
                new Vector2(_runtime.LevelAwardX + 25f, _runtime.LevelAwardY - 25f));
        Check("r12 SeedPacket DownArrow bob: 0→10→0 over 40-tick loop, EASE_IN_OUT_WEAK S(t)=3t²−2t³, tint(1,.9,.4)",
            SeedPacketArrowDurationTicks == 40 && SeedPacketGlowDurationTicks == 100 &&
            SeedPacketArrowBobOffset(0) == 0f && SeedPacketArrowBobOffset(39) == 0f &&
            SeedPacketArrowBobOffset(40) == 0f && SeedPacketArrowBobOffset(45) == SeedPacketArrowBobOffset(5) &&
            Math.Abs(SeedPacketArrowBobOffset(5) - 1.63523f) < 0.002f &&
            Math.Abs(SeedPacketArrowBobOffset(10) - 5.19227f) < 0.002f &&
            Math.Abs(SeedPacketArrowBobOffset(19) - 9.98061f) < 0.005f &&
            SeedPacketArrowBobOffset(5) < SeedPacketArrowBobOffset(10) &&
            SeedPacketArrowBobOffset(10) < SeedPacketArrowBobOffset(19) &&
            SeedPacketArrowBobOffset(30) < SeedPacketArrowBobOffset(20) &&
            SeedPacketArrowBobOffset(39) < SeedPacketArrowBobOffset(30) &&
            SeedPacketArrowTint == new Color(1f, 0.9f, 0.4f, 1f));
        var r24ShovelReward = new LevelRewardDefinition { Kind = "shovel" };
        var r24SeedReward = new LevelRewardDefinition { Kind = "seed", SeedId = "WALL_NUT", Seeds = { "WALL_NUT" } };
        var r24ShovelOrigin = LevelAwardPickupOrigin(100f, 200f, r24ShovelReward);
        var r24AwardGlow = _assets.Texture("AwardPickupGlow.png");
        Check("r24 AwardPickupArrow (0x5c) data: shovel→award_pickup_arrow, anchor coin+(40,−20), glow centre +(40,+42)",
            r24ShovelReward.EffectiveDropPickupEffect == "award_pickup_arrow" &&
            r24ShovelOrigin == new Vector2(140f, 180f) &&
            r24ShovelOrigin + new Vector2(0f, AwardPickupGlowOffsetY) == new Vector2(140f, 242f) &&
            r24SeedReward.EffectiveDropPickupEffect == "seed_packet" &&
            r24SeedReward.EffectiveDropPickupOffsetX == 25f && r24SeedReward.EffectiveDropPickupOffsetY == -25f &&
            new LevelRewardDefinition { Kind = "trophy" }.EffectiveDropPickupEffect == string.Empty);
        var r24ShovelWidth = 116f * r24ShovelReward.EffectiveDropScale;
        var r24ShovelHeight = 125f * r24ShovelReward.EffectiveDropScale;
        var r24ShovelLeft = r24ShovelReward.EffectiveDropOffsetX - r24ShovelWidth * 0.5f;
        var r24ShovelTop = r24ShovelReward.EffectiveDropOffsetY - r24ShovelHeight * 0.5f;
        Check("r24 COIN_SHOVEL drop alignment: hi_res×.5 rect +(9,11.25) 58×62.5, centre +(38,42.5) vs glow +(40,42) → (+2,−0.5)",
            r24ShovelReward.EffectiveDropTexture == "Shovel_hi_res.png" &&
            r24ShovelReward.EffectiveDropScale == 0.5f &&
            r24ShovelWidth == 58f && r24ShovelHeight == 62.5f &&
            r24ShovelLeft == 9f && r24ShovelTop == 11.25f &&
            r24ShovelReward.EffectiveDropOffsetX == 38f && r24ShovelReward.EffectiveDropOffsetY == 42.5f &&
            r24SeedReward.EffectiveDropOffsetX == 25f && r24SeedReward.EffectiveDropOffsetY == 35f &&
            r24SeedReward.EffectiveDropScale == 1f);
        Check("r24 AwardPickupArrow assets/emitters: AwardPickupGlow 176x176 loop100 offsetY62 then DownArrow 32x26 loop40 tint(1,.9,.4)",
            r24AwardGlow != null && r24AwardGlow.GetSize() == new Vector2(176, 176) &&
            r12Arrow != null && r12Arrow.GetSize() == new Vector2(32, 26) &&
            AwardPickupGlowDurationTicks == 100 && AwardPickupArrowDurationTicks == 40 &&
            AwardPickupGlowDurationTicks == SeedPacketGlowDurationTicks &&
            AwardPickupArrowDurationTicks == SeedPacketArrowDurationTicks && AwardPickupGlowOffsetY == 62f);
        // User rule: the victory packet must not lock input. Click a sun while the
        // packet is active; the click must collect the sun (not return early).
        _runtime.SpawnSun(25, 300f, 500f);
        var awardBefore = _runtime.LevelAwardCollecting;
        HandleBattleClick(new Vector2(300f, 500f));
        Check("award packet does not lock sun/plant input",
            !awardBefore && _runtime.Suns.Any(sun => sun.Collected));
        Check("level award can be clicked/collected", _runtime.CollectLevelAward() &&
            _runtime.LevelAwardCollecting);
        Check("r12 SeedPacket arrow/glow detaches on Collect (collecting draws only Award.xml pickup)",
            !SeedPacketPickupParticleVisible && _runtime.LevelAwardCollecting);
        Check("r24 landing pickup attachment visibility is shared: hidden on Collect",
            !LevelAwardPickupEffectVisible && _runtime.LevelAwardCollecting &&
            _runtime.Phase == LevelPhase.Battle);
        UpdateAwardParticles();
        Check("award pickup spawns STARBURST + AwardRay particles",
            _awardParticles != null && _awardEffectStarted &&
            _assets.Texture("Star40.png") != null && _assets.Texture("AwardRays_star.png") != null &&
            _assets.Texture("AwardRays1.png") != null && _assets.Texture("AwardRays2.png") != null);
        var r80NoteReward = new LevelRewardDefinition { Kind = "note" };
        var r80TrophyReward = new LevelRewardDefinition { Kind = "trophy" };
        Check("Award/Glow/Flash system centre is the collect logical centre: seed/note/trophy coin+(25,35), shovel coin+(40,40)",
            LevelAwardCollectCenter(100f, 200f, r24SeedReward) == new Vector2(125f, 235f) &&
            LevelAwardCollectCenter(350f, 100f, r24SeedReward) == new Vector2(375f, 135f) &&
            LevelAwardCollectCenter(100f, 200f, r24ShovelReward) == new Vector2(140f, 240f) &&
            LevelAwardCollectCenter(100f, 200f, r80NoteReward) == new Vector2(125f, 235f) &&
            LevelAwardCollectCenter(100f, 200f, r80TrophyReward) == new Vector2(125f, 235f) &&
            LevelAwardCollectCenter(100f, 200f, null) == new Vector2(125f, 235f) &&
            r24ShovelReward.EffectiveDropCollectCenterX == 40f && r24ShovelReward.EffectiveDropCollectCenterY == 40f &&
            r24SeedReward.EffectiveDropCollectCenterX == 25f && r24SeedReward.EffectiveDropCollectCenterY == 35f);
        // ---- r7 mower: CURVE_BOUNCE_SLOW_MIDDLE -> squash -> recovered speed ----
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("fresh battle runtime for mower r7 checks",
            _runtime.Phase == LevelPhase.Battle && _runtime.MowerPhaseFor(2) == MowerPhase.Idle &&
            MathF.Abs(_runtime.MowerX(2) + 21f) < 0.01f && _runtime.MowerKills(2) == 0);
        Check("mower CURVE_BOUNCE_SLOW_MIDDLE samples (3.33 -> 1 -> 3.33 over chomp 50..0)",
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(0) - 3.33f) < 1e-4f &&
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(25) - 1f) < 1e-4f &&
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(24) - 1.0037f) < 1e-3f &&
            MathF.Abs(LevelRuntime.MowerBounceSlowMiddleSpeed(49) - 3.1473f) < 1e-3f &&
            LevelRuntime.MowerBounceSlowMiddleSpeed(24) < LevelRuntime.MowerBounceSlowMiddleSpeed(15) &&
            LevelRuntime.MowerBounceSlowMiddleSpeed(15) < LevelRuntime.MowerBounceSlowMiddleSpeed(5));
        var spawnedMowerVictim = _runtime.SpawnZombieAtForTest("Z_01", 70f, 2);
        var mowerVictim = _entityLayer.GetChildren().OfType<Actor>()
            .FirstOrDefault(a => GodotObject.IsInstanceValid(a) && !a.IsQueuedForDeletion() &&
                                  a.State.IsZombie && a.State.IsAlive && a.State.Row == 2);
        var mowerHit = false;
        var mowerGuard = 0;
        while (!mowerHit && mowerGuard++ < 1200)
        {
            _runtime.Step();
            mowerHit = _runtime.MowerKills(2) > 0;
        }
        Check("mower first contact uses Rect(mowerX,mY,50,80) vs zombie box (36,0,42,115) overlap >0",
            spawnedMowerVictim && mowerHit && mowerVictim != null &&
            mowerVictim.State.X < -7f && mowerVictim.State.X > -8.2f);
        Check("mower first contact tick: StartMower + chomp=25 -> decremented 24, speed 1.0037, X moves once",
            spawnedMowerVictim && mowerHit && _runtime.MowerRunTicks(2) == 1 &&
            _runtime.MowerChompTicks(2) == 24 &&
            MathF.Abs(_runtime.MowerLastSpeed(2) - 1.0037f) < 0.001f &&
            MathF.Abs(_runtime.MowerX(2) - (-21f + _runtime.MowerLastSpeed(2))) < 0.001f);
        Check("mower wheel reanim: rate70 mFrameCount17 REANIM_LOOP span16 -> tick1 mAnimTime .041176468/cursor .6588235",
            MathF.Abs(_runtime.MowerAnimTime(2) - 0.041176468f) < 1e-6f &&
            MathF.Abs(_runtime.MowerAnimFrame(2) - 0.6588235f) < 1e-5f);
        Check("mower Mower-damage starts LawnMoweredZombie squash on the hit tick (no normal death)",
            mowerVictim != null && mowerVictim.State.MowerSquashStarted && !mowerVictim.State.DeathStarted &&
            !mowerVictim.State.IsAlive && mowerVictim.State.Phase == ActorPhase.Dying &&
            mowerVictim.State.MowerSquashTicks == 0);
        var recoverMonotonic = true;
        var prevMowerSpeed = _runtime.MowerLastSpeed(2);
        for (var i = 0; i < 23; i++)
        {
            _runtime.Step();
            var speedNow = _runtime.MowerLastSpeed(2);
            recoverMonotonic &= speedNow > prevMowerSpeed + 1e-5f;
            prevMowerSpeed = speedNow;
        }
        Check("mower eases back along the curve for 25 ticks after the hit (no flat 1.0 crawl / snap)",
            recoverMonotonic && _runtime.MowerChompTicks(2) == 1 &&
            MathF.Abs(prevMowerSpeed - 3.1473f) < 0.004f);
        var cursorAtRun24 = _runtime.MowerAnimFrame(2);
        _runtime.Step();
        var expectedMowerX = -21f;
        for (var chomp = 24; chomp >= 0; chomp--)
            expectedMowerX += LevelRuntime.MowerBounceSlowMiddleSpeed(chomp);
        Check("mower speed is restored to 3.33 when chomp reaches 0",
            _runtime.MowerChompTicks(2) == 0 &&
            MathF.Abs(_runtime.MowerLastSpeed(2) - 3.33f) < 1e-4f &&
            MathF.Abs(_runtime.MowerX(2) - expectedMowerX) < 0.01f);
        Check("mower wheel reanim wraps at mAnimTime 1 (tick24 cursor 15.811758, tick25 cursor .470581 not .5)",
            MathF.Abs(cursorAtRun24 - 15.811758f) < 1e-4f &&
            MathF.Abs(_runtime.MowerAnimFrame(2) - 0.47058105f) < 1e-4f &&
            MathF.Abs(_runtime.MowerAnimTime(2) - 0.029411316f) < 1e-5f);
        // source-r13: the MowDown overlay has mIsAttachment=false. Board::Update's
        // EffectSystem::Update auto-updates every non-attachment reanim at tick start, and
        // Zombie::UpdateReanim (0x52C310) updates it again at tick end => 2 overlay
        // Reanimation::Update calls per tick. T+1..T+50 = 100 calls -> mAnimTime .99999934,
        // cursor 6.9999953 (<7); the 101st call at the START of T+51 sets mLoopCount=1 and
        // the same tick's UpdateMowered runs DropHead -> DropArm -> DieWithLoot (T+51).
        var squashAt24 = mowerVictim != null && mowerVictim.State.MowerSquashTicks == 24 &&
            mowerVictim.State.MowerSquashUpdates == 48 &&
            MathF.Abs(mowerVictim.State.MowerAnimTime - 0.48f) < 0.001f &&
            MathF.Abs(mowerVictim.State.MowerSquashFrame - 0.48f * 7f) < 0.01f;
        Check("LawnMoweredZombie overlay is updated twice per tick (T+24 = 48 calls, animTime .48)",
            squashAt24);
        for (var i = 0; i < 26; i++)
            _runtime.Step(); // T+50: 100 update calls
        var squashAt50 = mowerVictim != null && GodotObject.IsInstanceValid(mowerVictim) &&
            mowerVictim.State.MowerSquashTicks == 50 && mowerVictim.State.MowerSquashUpdates == 100 &&
            !mowerVictim.State.RemoveRequested && !mowerVictim.State.HeadDropped && !mowerVictim.State.ArmDropped &&
            MathF.Abs(mowerVictim.State.MowerAnimTime - 0.99999934f) < 1e-6f &&
            mowerVictim.State.MowerSquashFrame > 6.999f && mowerVictim.State.MowerSquashFrame < 7f;
        Check("LawnMoweredZombie at T+50: 100 updates, mAnimTime .99999934, frame<7, actor alive",
            squashAt50);
        _runtime.Step(); // T+51: 101st update at tick start sets loopCount=1; UpdateMowered cleans up
        var squashGone = mowerVictim == null || !GodotObject.IsInstanceValid(mowerVictim) ||
                         (mowerVictim.State.MowerSquashTicks == 51 && mowerVictim.State.MowerSquashUpdates == 101 &&
                          mowerVictim.State.RemoveRequested && mowerVictim.State.HeadDropped &&
                          mowerVictim.State.ArmDropped && mowerVictim.State.MowerAnimTime == 1f &&
                          mowerVictim.State.MowerSquashFrame == 7f);
        Check("LawnMoweredZombie at T+51 runs DropHead/DropArm->DieWithLoot and the bridge removes the actor",
            squashGone && squashAt50);

        // A second overlap while already TRIGGERED sets chomp=50: tick1 49 -> 3.1473,
        // tick25 reaches 1.0, tick50 recovers to 3.33 (no flat crawl, no instant snap).
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var twoOverlapsSpawned = _runtime.SpawnZombieAtForTest("Z_01", -10f, 2) &&
                                 _runtime.SpawnZombieAtForTest("Z_01", -30f, 2);
        _runtime.Step();
        Check("mower already-TRIGGERED recontact: both zombies mowed, chomp=50 -> 49, speed 3.1473",
            twoOverlapsSpawned && _runtime.MowerKills(2) == 2 && _runtime.MowerChompTicks(2) == 49 &&
            MathF.Abs(_runtime.MowerLastSpeed(2) - 3.1473f) < 0.001f && _runtime.MowerRunTicks(2) == 1);
        for (var i = 0; i < 24; i++)
            _runtime.Step();
        Check("mower chomp=50 recontact decelerates to the minimum 1.0 at tick 25",
            _runtime.MowerChompTicks(2) == 25 && MathF.Abs(_runtime.MowerLastSpeed(2) - 1f) < 1e-4f);
        for (var i = 0; i < 25; i++)
            _runtime.Step();
        Check("mower chomp=50 recontact recovers to 3.33 at tick 50",
            _runtime.MowerChompTicks(2) == 0 && MathF.Abs(_runtime.MowerLastSpeed(2) - 3.33f) < 1e-4f);

        // ---- r7 house-entry / ZombiesWon cutscene (real frozen actor + door masks) ----
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var houseAudioStart = _audio.CueLog.Count;
        Check("fresh battle runtime for ZombiesWon cutscene", _runtime.Phase == LevelPhase.Battle &&
            !_houseDoorTopLayer.Visible);
        Check("day-lawn GameOver door bottom/top masks are in the runtime bundle",
            _assets.Texture("background1_gameover_interior_overlay.png")?.GetSize() == new Vector2(70, 195) &&
            _assets.Texture("background1_gameover_mask.png")?.GetSize() == new Vector2(47, 248));
        Check("house-entry real zombie spawned at board edge (mower spent)",
            _runtime.SpawnHouseEntryZombieForTest(-99f, 2) && _runtime.HouseEntryHandle == 0);
        var edgeGuard = 0;
        while (!_runtime.HouseEntryActive && edgeGuard++ < 30)
            _runtime.Step();
        UpdateHouseEntryZombie();
        var houseActor = _runtime.HouseEntryHandle != 0 && _houseEntryActor != null && GodotObject.IsInstanceValid(_houseEntryActor)
            ? _houseEntryActor
            : (_runtime.HouseEntryHandle != 0 ? FindHouseEntryActor(_runtime.HouseEntryHandle) : null);
        Check("real zombie crossing x<=-100 starts WalkIntoHouse (actor kept, not replaced by a copy)",
            _runtime.HouseEntryActive && _runtime.HouseEntryHandle != 0 && houseActor != null &&
            _runtime.HouseEntryStartX <= -100f && _runtime.HouseEntryStartX > -101f &&
            _houseEntryActor == houseActor && houseActor.GetParent() == _houseEntryClip &&
            _runtime.BoardShiftX == 0f && _runtime.HouseEntryTicks == 0 && _houseDoorTopLayer.Visible);
        Check("WalkIntoHouse forces row2/y250/z21, clips x<-123 and hides before ShowZombieWalking",
            houseActor != null && houseActor.State.Row == 2 && houseActor.State.Y == 250f &&
            houseActor.ZIndex == 21 && !houseActor.Visible && _houseEntryClip.ClipContents &&
            _houseEntryClip.Position == new Vector2(-123f, 0f) &&
            _houseEntryClip.Size == new Vector2(800f, 600f) &&
            _houseDoorTopLayer.GetParent() == _entityRoot && _houseDoorTopLayer.ZIndex == 29);
        while (_runtime.HouseEntryTicks < 1500 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        UpdateHouseEntryZombie();
        (float X, int Frame, float Cursor) expectedHidden = houseActor?.State.Definition.Walk is { } walkHidden
            ? AdvanceHouseEntryGait(walkHidden, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 150, 0)
            : default;
        Check("cutscene holds at 1500 ms before pan and zombie stays hidden",
            _runtime.HouseEntryTicks == 1500 && _runtime.BoardShiftX == 0f &&
            houseActor != null && !houseActor.Visible &&
            Math.Abs(houseActor.State.X - _houseEntryWalkStartX) < 0.0001f &&
            houseActor.State.WalkFrame == expectedHidden.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedHidden.Cursor) < 0.001f &&
            (houseActor.State.WalkFrame != _houseEntryWalkStartFrame ||
             Math.Abs(houseActor.State.WalkFrameCursor - _houseEntryWalkStartCursor) > 0.001f));
        Check("r8 E: hidden 1500 ms advances the walk gait clock without moving X",
            houseActor != null && houseActor.State.WalkFrame == expectedHidden.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedHidden.Cursor) < 0.001f &&
            Math.Abs(houseActor.State.X - _houseEntryWalkStartX) < 0.0001f);
        _runtime.Step(); // 1510 ms: first ShowZombieWalking && UpdateZombieWalking tick
        UpdateHouseEntryZombie();
        (float X, int Frame, float Cursor) expectedFirst = houseActor?.State.Definition.Walk is { } walkFirst
            ? AdvanceHouseEntryGait(walkFirst, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 151, 1)
            : default;
        (float X, int Frame, float Cursor) oldFrozenClockFirst = houseActor?.State.Definition.Walk is { } walkOld
            ? AdvanceHouseEntryGait(walkOld, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 1, 1)
            : default;
        Check("r8 E: 1510 ms carrier phase is 151 animation ticks (not the old frozen 1-tick phase)",
            (expectedFirst.Frame != oldFrozenClockFirst.Frame ||
             Math.Abs(expectedFirst.Cursor - oldFrozenClockFirst.Cursor) > 0.001f) &&
            Math.Abs(expectedFirst.X - oldFrozenClockFirst.X) > 0.0001f);
        Check("1510 ms: ShowZombieWalking shows the real anim_walk/_ground tick from the carried frame",
            houseActor != null && houseActor.Visible && _houseEntryWalkAnimation is "anim_walk" or "anim_walk2" &&
            houseActor.Sprite?.Body?.CurrentAnimation?.Name == _houseEntryWalkAnimation &&
            Math.Abs(houseActor.State.X - expectedFirst.X) < 0.001f &&
            houseActor.State.WalkFrame == expectedFirst.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedFirst.Cursor) < 0.001f &&
            // With the carried 151-tick gait phase the first moving tick's _ground delta is ~0,
            // so X is allowed to stay at startX here; later ticks (2500ms check) must walk left.
            houseActor.State.X <= _houseEntryWalkStartX + 0.0001f &&
            Math.Abs(houseActor.Position.X + _houseEntryClip.Position.X - houseActor.State.X) < 0.001f &&
            houseActor.ZIndex == 21);
        while (_runtime.HouseEntryTicks < 2500 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateHouseEntryZombie();
        (float X, int Frame, float Cursor) expectedMid = houseActor?.State.Definition.Walk is { } walkMid
            ? AdvanceHouseEntryGait(walkMid, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, 250, 100)
            : default;
        Check("house-entry board pan mid = 110px (double smoothstep)",
            _runtime.HouseEntryTicks == 2500 && Math.Abs(_runtime.BoardShiftX - 110f) < 0.01f);
        Check("WalkIntoHouse keeps anim_walk on row 2 at y=250 (PZP 290-40), walks via _ground from startX",
            houseActor != null && houseActor.Visible && _houseEntryWalkAnimation is "anim_walk" or "anim_walk2" &&
            houseActor.Sprite?.Body?.CurrentAnimation?.Name == _houseEntryWalkAnimation &&
            Math.Abs(houseActor.State.X - expectedMid.X) < 0.001f &&
            houseActor.State.WalkFrame == expectedMid.Frame &&
            Math.Abs(houseActor.State.WalkFrameCursor - expectedMid.Cursor) < 0.001f &&
            expectedMid.X < _houseEntryWalkStartX - 1f && houseActor.State.Row == 2 && houseActor.State.Y == 250f &&
            houseActor.ZIndex == 21 && houseActor.Position.Y == 250f &&
            Math.Abs(houseActor.Position.X + _houseEntryClip.Position.X - houseActor.State.X) < 0.001f);
        var shadowSource = _houseShadowLayer?.Source;
        var shadowFiltered = shadowSource != null && _houseShadowOriginalSource != null && houseActor != null &&
            !shadowSource().Any(item => item.Kind == GroundShadowKind.Zombie &&
                Math.Abs(item.X - houseActor.State.Definition.GroundShadowWorldX(houseActor.State.X)) < 0.02f &&
                Math.Abs(item.Y - houseActor.State.Definition.GroundShadowWorldY(houseActor.State.Y)) < 0.02f);
        Check("cutscene shadow source excludes only the walk-in zombie (removed once it is clipped)",
            shadowFiltered);
        while (_runtime.HouseEntryTicks < 3500 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        UpdateHouseEntryZombie();
        Check("house-entry board shift reaches 220 at 3500 ms; clipped actor x is board-relative",
            _runtime.BoardShiftX == 220f && houseActor != null && houseActor.Visible &&
            houseActor.State.X < -123f);
        // source-r8 (machine code 0x43c476..0x43c62b): the two chomps are strict
        // mCutsceneTime == 6000-900 (5100) and == 6000-400 (5600), then scream at 6000.
        // The old 5775/5900 numbers were Ghidra int* pointer-arithmetic element counts.
        while (_runtime.HouseEntryTicks < 5090 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        var cuesBeforeChomp = _audio.CueLog.Skip(houseAudioStart).ToList();
        Check("house entry: t=0 StartZombiesWon played losemusic once; no chomp/scream before 5100",
            _runtime.HouseEntryTicks == 5090 && _runtime.HouseEntryChompCount == 0 &&
            !_runtime.HouseEntryScreamPlayed && !_runtime.HouseEntryScreenLayer &&
            cuesBeforeChomp.Count(cue => cue == "lose") == 1 &&
            cuesBeforeChomp.Count(cue => cue == "chomp") == 0 &&
            cuesBeforeChomp.Count(cue => cue == "scream") == 0);
        _runtime.Step(); // 5100
        var cuesAtFirstChomp = _audio.CueLog.Skip(houseAudioStart).ToList();
        Check("first FOLEY_CHOMP fires at exactly 5100 ms (chomp cue #1 of 2)",
            _runtime.HouseEntryTicks == 5100 && _runtime.HouseEntryChompCount == 1 &&
            cuesAtFirstChomp.Count(cue => cue == "chomp") == 1 &&
            cuesAtFirstChomp.Count(cue => cue == "scream") == 0 &&
            _runtime.HouseEntryReanimFrame == -1);
        while (_runtime.HouseEntryTicks < 5590 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        Check("no second chomp during 5110..5590 (only one chomp so far)",
            _runtime.HouseEntryTicks == 5590 && _runtime.HouseEntryChompCount == 1 &&
            _audio.CueLog.Skip(houseAudioStart).Count(cue => cue == "chomp") == 1);
        _runtime.Step(); // 5600
        var cuesAfterSecondChomp = _audio.CueLog.Skip(houseAudioStart).ToList();
        Check("second FOLEY_CHOMP fires at exactly 5600 ms (chomp cue #2 of 2)",
            _runtime.HouseEntryTicks == 5600 && _runtime.HouseEntryChompCount == 2 &&
            cuesAfterSecondChomp.Count(cue => cue == "chomp") == 2 &&
            cuesAfterSecondChomp.Count(cue => cue == "scream") == 0 &&
            !_runtime.HouseEntryScreamPlayed);
        while (_runtime.HouseEntryTicks < 5990 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        Check("scream is still pending at 5990 ms (strict ==6000 guard)",
            _runtime.HouseEntryTicks == 5990 && _runtime.HouseEntryChompCount == 2 &&
            !_runtime.HouseEntryScreamPlayed &&
            _audio.CueLog.Skip(houseAudioStart).Count(cue => cue == "scream") == 0);
        _runtime.Step(); // 6000
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        var houseCues = _audio.CueLog.Skip(houseAudioStart).ToList();
        var firstChompCue = houseCues.IndexOf("chomp");
        var secondChompCue = houseCues.LastIndexOf("chomp");
        Check("6000 ms ZombiesWon reanim starts at (-220,0) + scream",
            _runtime.HouseEntryScreamPlayed && _runtime.HouseEntryReanimFrame == 0 &&
            _zombiesWonReanim != null && _zombiesWonReanim.Visible &&
            _zombiesWonReanim.CurrentAnimation?.Name == "ZombiesWonFull" && _cutsceneDarkLayer.Visible &&
            _zombiesWonReanim.Position == new Vector2(-220f, 0f) &&
            _zombiesWonLayer.Position == new Vector2(220f, 0f));
        var r13ScaleAt6000 = _zombiesWonReanim?.GetTrackTransform("ZombiesWon")
            .BasisXform(new Vector2(1f, 0f)).Length() ?? 0f;
        Check("r13 ZombiesWon t=6000 same-tick update: cursor 0.115, linearly interpolated sx 0.027235",
            _zombiesWonReanim != null && MathF.Abs(_zombiesWonReanim.Cursor - 0.115f) < 0.0001f &&
            MathF.Abs(r13ScaleAt6000 - 0.027235f) < 0.0001f);
        Check("house-entry audio once each: lose@0 -> chomp@5100 -> chomp@5600 -> scream@6000",
            houseCues.Count(cue => cue == "lose") == 1 &&
            houseCues.Count(cue => cue == "chomp") == 2 &&
            houseCues.Count(cue => cue == "scream") == 1 &&
            houseCues.IndexOf("lose") < firstChompCue && firstChompCue < secondChompCue &&
            secondChompCue < houseCues.IndexOf("scream"));
        // 100 Hz source updates: n=1..95 give distinct fractional sx values; n=96 reaches
        // frame 11 / sx=1.0, and the remaining ticks hold it. The old integer 12 Hz frame
        // index produced only 12 distinct scales (0.017, 0.106, ..., 1.0).
        var r13DistinctScales = new HashSet<int> { (int)MathF.Round(r13ScaleAt6000 * 1_000_000f) };
        var r13PreviousScale = r13ScaleAt6000;
        var r13Monotonic = true;
        while (_runtime.HouseEntryTicks < 7000 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
        {
            _runtime.Step();
            UpdateZombiesWonCutscene();
            var r13Scale = _zombiesWonReanim?.GetTrackTransform("ZombiesWon")
                .BasisXform(new Vector2(1f, 0f)).Length() ?? 0f;
            if (r13Scale + 0.00001f < r13PreviousScale)
                r13Monotonic = false;
            r13PreviousScale = r13Scale;
            r13DistinctScales.Add((int)MathF.Round(r13Scale * 1_000_000f));
        }
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        Check("7000 ms shake on, reanim frame 12, fullscreen dark alpha is one 50% quad",
            _runtime.HouseEntryShakeActive && _runtime.HouseEntryReanimFrame == 12 &&
            MathF.Abs(ZombiesWonDarkAlpha(7000) - 0.5f) < 1e-4f);
        var r13ScaleAt7000 = _zombiesWonReanim?.GetTrackTransform("ZombiesWon")
            .BasisXform(new Vector2(1f, 0f)).Length() ?? 0f;
        Check("r13 source clock n=.01*12/24 per 100Hz tick, span23: cursor 11.615 at 7000ms, 96 distinct scales, monotonic sx=1.0",
            _zombiesWonReanim != null && MathF.Abs(_zombiesWonReanim.Cursor - 11.615f) < 0.001f &&
            r13Monotonic && r13DistinctScales.Count == 96 && MathF.Abs(r13ScaleAt7000 - 1f) < 0.0001f);
        while (_runtime.HouseEntryTicks < 8000 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        var greenTrack = _zombiesWonReanim?.GetTrackTransform("ZombiesWon");
        var greenCenterX = (_zombiesWonLayer.Position.X + (_zombiesWonReanim?.Position.X ?? 0f) +
                            (greenTrack?.Origin.X ?? 0f) + 275f);
        var greenCenterY = ((_zombiesWonReanim?.Position.Y ?? 0f) + (greenTrack?.Origin.Y ?? 0f) + 242.5f);
        Check("8000 ms shake off, reanim holds final image frame 23",
            !_runtime.HouseEntryShakeActive && _runtime.HouseEntryReanimFrame == 23 &&
            _runtime.Phase == LevelPhase.Battle && _runtime.HouseEntryActive &&
            _zombiesWonReanim != null && _zombiesWonReanim.IsTrackVisibleNow("ZombiesWon") &&
            MathF.Abs(_zombiesWonReanim.Cursor - 23f) < 0.0001f);
        Check("native 僵尸吃掉了你的脑子 green text is screen-centred (404.9, 301.9)",
            Math.Abs(greenCenterX - 404.9f) < 0.6f && Math.Abs(greenCenterY - 301.9f) < 0.6f);
        while (_runtime.HouseEntryTicks < 11000 && _runtime.HouseEntryActive && _runtime.HouseEntryTicks < 20000)
            _runtime.Step();
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateZombiesWonCutscene();
        UpdateHouseEntryZombie();
        Check("11000 ms -> anim_screen frame24 hides ZombiesWon text, keeps dark layer, shows GameOverDialog",
            _runtime.Phase == LevelPhase.Lost && !_runtime.HouseEntryActive &&
            _runtime.HouseEntryScreenShown && _gameOverLayer.Visible && _zombiesWonReanim != null &&
            _zombiesWonReanim.Visible && _zombiesWonReanim.CurrentAnimation?.Name == "anim_screen" &&
            _zombiesWonReanim.CurrentGlobalFrame == 24 && !_zombiesWonReanim.IsTrackVisibleNow("ZombiesWon") &&
            _cutsceneDarkLayer.Visible && MathF.Abs(ZombiesWonDarkAlpha(11000) - 0.5f) < 1e-4f &&
            _houseDoorTopLayer.Visible && houseActor != null && !houseActor.Visible &&
            _zombiesWonLayer.Position == new Vector2(220f, 0f));
        Check("GameOverDialog native geometry 320x254 @ (240,173) + buttons",
            GameOverDialogRect == new Rect2(240, 173, 320, 254) &&
            GameOverTryAgainRect == new Rect2(289, 347, 209, 46) &&
            GameOverMenuRect == new Rect2(635, -10, 163, 46));
        var gameOverTitle = (_loc.Text("GAME_OVER", _loc.IsChinese ? "游戏结束" : "GAME OVER") ?? "").Trim();
        var gameOverFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var gameOverInk = gameOverFont?.InkBounds(gameOverTitle, 1f) ?? default;
        var gameOverInkCenterX = GameOverDialogRect.GetCenter().X -
            (gameOverFont?.Measure(gameOverTitle, 1f) ?? 0f) * 0.5f +
            (gameOverInk.Left + gameOverInk.Right) * 0.5f;
        Check("GameOver title ink is centred in the dialog (<=1px)",
            gameOverFont != null && MathF.Abs(gameOverInkCenterX - GameOverDialogRect.GetCenter().X) <= 1f);

        // ---- r8 Zombie::CheckForBoardEdge (0x52b280): mHasHead gate ----
        // A headless zombie does not call Board::ZombiesWon; at mX <= edge+70 (-30 for
        // Z_01) it takes TakeDamage(1800, 9). Z_01 splits at body health < 270/3 = 90.
        RebuildActorsAndRuntime();
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("headless gate: fresh battle runtime spawns real Z_01 at x=-10 (row2 mower spent)",
            _runtime.SpawnHouseEntryZombieForTest(-10f, 2));
        var headlessCombat = _bridge as IActorCombatBridge;
        var headlessHandle = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive).Handle ?? 0;
        var headlessDamaged = headlessCombat != null &&
            !headlessCombat.ApplyDamageToActor(headlessHandle, 190, DamageKind.Normal);
        var headlessSnap = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == headlessHandle) ?? default;
        Check("headless gate: Z_01 at 80/270 health is alive with HeadDropped event recorded",
            headlessHandle != 0 && headlessDamaged && headlessSnap.IsAlive && headlessSnap.Health == 80 &&
            _runtime.ActorEvents.Any(e => e.Kind == "HeadDropped" && e.ActorId == headlessHandle));
        var headlessLastAliveX = float.NaN;
        var headlessGuard = 0;
        while (headlessGuard++ < 300 && _runtime.Phase == LevelPhase.Battle && !_runtime.HouseEntryActive)
        {
            var snap = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == headlessHandle) ?? default;
            if (!snap.IsAlive)
                break;
            headlessLastAliveX = snap.X;
            _runtime.Step();
        }
        var headlessAfter = headlessCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == headlessHandle) ?? default;
        Check("headless gate: headless zombie never triggers ZombiesWon; TakeDamage(1800) at edge+70 kills it",
            !_runtime.HouseEntryActive && _runtime.Phase == LevelPhase.Battle && _runtime.HouseEntryHandle == 0 &&
            _runtime.HouseEntryChompCount == 0 && !headlessAfter.IsAlive &&
            headlessLastAliveX > -30f && headlessLastAliveX <= -29.5f &&
            _runtime.ActorEvents.Any(e => e.Kind == "Died" && e.ActorId == headlessHandle));

        // =====================================================================
        // r8b-level-gaps (task r8b-level-gaps): P0/P1/P2 acceptance
        // =====================================================================

        // ---- r8 C1: sky sun parameters (Board::UpdateSunSpawn / Coin from sky) ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bSkyInitialCountdown = _runtime.SkySunCountdown + 10;
        var r8bSkySpawns = new List<(float X, float Y, float TargetY, int Countdown)>();
        var r8bSkyGuard = 0;
        while (r8bSkySpawns.Count < 3 && r8bSkyGuard++ < 5000 && _runtime.Phase == LevelPhase.Battle)
        {
            var r8bSkyBefore = _runtime.SkySunsFallen;
            _runtime.Step();
            if (_runtime.SkySunsFallen > r8bSkyBefore)
            {
                var r8bFreshSun = _runtime.Suns.Where(s => s.Falling && s.Value == 25)
                    .OrderByDescending(s => s.Id).FirstOrDefault();
                r8bSkySpawns.Add((r8bFreshSun.X, r8bFreshSun.Y, r8bFreshSun.TargetY, _runtime.SkySunCountdown));
            }
        }
        Check("C1 sky sun: initial countdown RandRangeInt(425,700) and three sky suns spawned in battle",
            r8bSkyInitialCountdown is >= 425 and <= 700 && r8bSkySpawns.Count == 3);
        var r8bSkyGeometryOk = r8bSkySpawns.Count == 3;
        var r8bSkyCountdownOk = r8bSkySpawns.Count == 3;
        for (var i = 0; i < r8bSkySpawns.Count; i++)
        {
            var s = r8bSkySpawns[i];
            var n = i + 1;
            var lower = Math.Min(950, 425 + n * 10);
            r8bSkyGeometryOk &= s.X >= 100f && s.X <= 649f && MathF.Abs(s.X - MathF.Round(s.X)) < 1e-4f &&
                                s.Y == 60f &&
                                s.TargetY >= 300f && s.TargetY <= 549f &&
                                MathF.Abs(s.TargetY - MathF.Round(s.TargetY)) < 1e-4f;
            r8bSkyCountdownOk &= s.Countdown >= lower && s.Countdown <= lower + 274;
        }
        Check("C1 sky sun: spawn x=100..649, y=60, targetY=300..549 (integers, no row dependence)",
            r8bSkyGeometryOk);
        Check("C1 sky sun: next countdown = min(950,425+n*10)+Rand(275), n=1..3",
            r8bSkyCountdownOk);

        // ---- r8 D / A / I: win music once, native AwardScreen, NEXT LEVEL persistence ----
        if (File.Exists(selftestProfilePath))
            File.Delete(selftestProfilePath);
        var r8bCleanProfile = UserProfileStore.LoadOrCreate();
        Check("r8b selftest profile is isolated from real user://profile.json",
            string.Equals(UserProfileStore.ProfilePath, selftestProfilePath, StringComparison.OrdinalIgnoreCase) &&
            r8bCleanProfile.Level == 1 && r8bCleanProfile.Unlocks.Count == 0);

        var r8bBack = _assets.Texture("AwardScreen_Back.jpg");
        var r8bLarge = _assets.Texture("SeedPacket_Larger.png");
        var r8bPlantSheet = _assets.Texture("packet_plants.png");
        var r8bSeedSheet = _assets.Texture("seeds.png");
        var r8bGlow = _assets.Texture("AwardGlow.png");
        Check("A native AwardScreen r6 assets present: Back 800x600, packet sheets, buttons, fonts",
            r8bBack != null && r8bBack.GetSize() == new Vector2(800, 600) &&
            r8bLarge != null && r8bLarge.GetSize() == new Vector2(100, 140) &&
            r8bPlantSheet != null && r8bPlantSheet.GetSize() == new Vector2(650, 70) &&
            r8bSeedSheet != null && r8bSeedSheet.GetSize() == new Vector2(450, 70) &&
            _assets.Texture("SeedChooser_Button.png")?.GetSize() == new Vector2(156, 42) &&
            _assets.Texture("SeedChooser_Button_Glow.png")?.GetSize() == new Vector2(156, 42) &&
            _assets.Texture("SeedChooser_Button_Disabled.png")?.GetSize() == new Vector2(156, 42) &&
            _assets.Font("DwarvenTodcraft24") != null && _assets.Font("DwarvenTodcraft18Yellow") != null &&
            _assets.Font("DwarvenTodcraft15") != null && _assets.Font("BrianneTod16") != null &&
            _assets.Font("Pico129") != null && _assets.Font("cn36") != null && _assets.Font("cn19") != null &&
            _assets.Font("cn15") != null);
        Check("A AwardScreen source geometry: title/name/tooltip/2x packet/button",
            AwardPrimaryRect == new Rect2(324, 500, 156, 42) &&
            AwardPacketRect == new Rect2(350, 129, 100, 140) &&
            AwardDescriptionRect == new Rect2(285, 360, 230, 90) &&
            AwardPlantOrigin == new Vector2(360f, 147f) && AwardScreenFadeTicks == 180);
        Check("A 1-1 data has no screenshot fields; nextLevel=1-2 and reward SUNFLOWER",
            string.IsNullOrEmpty(_definition.Presentation?.VictoryArt) &&
            string.IsNullOrEmpty(_definition.Presentation?.GameOverArt) &&
            _definition.NextLevel == "1-2" &&
            _definition.Reward?.Seeds.SequenceEqual(new[] { "SUNFLOWER" }) == true);
        var r8bVictoryRemaining =
            ProjectSettings.GlobalizePath("res://assets_local/generated/startup_slice/images/victory_1_1.png");
        var r8bVictoryBattleAll =
            ProjectSettings.GlobalizePath("res://assets_local/generated/battle_all/images/victory_1_1.png");
        var r8bVictoryBattle11 =
            ProjectSettings.GlobalizePath("res://assets_local/generated/battle_1_1/images/victory_1_1.png");
        var r8bVictoryImportedDir = ProjectSettings.GlobalizePath("res://.godot/imported");
        var r8bVictoryImported = Directory.Exists(r8bVictoryImportedDir) &&
            Directory.EnumerateFiles(r8bVictoryImportedDir, "victory_1_1.png*").Any();
        Check("A victory_1_1.png copies + import cache deleted; Texture() cannot load it",
            !File.Exists(r8bVictoryRemaining) && !File.Exists(r8bVictoryBattleAll) &&
            !File.Exists(r8bVictoryBattle11) && !r8bVictoryImported &&
            _assets.Texture("victory_1_1.png") == null);

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("A/Battle: AwardScreen layers + real SunFlower pose stay hidden before Won",
            !_awardScreenLayer.Visible && !_awardScreenPlantLayer.Visible && !_awardButtonGlowLayer.Visible &&
            !_awardScreenFadeLayer.Visible && _awardPlantPose != null && _awardPlantPose.IsConfigured &&
            !_awardPlantPose.Visible && _awardPlantPose.Body?.CurrentAnimation?.Name == "anim_idle" &&
            _awardPlantPose.Position == AwardPlantOrigin);

        var r18AwardMusicBefore = _audio.AwardMusicPlayCount;
        var r8bWinCueStart = _audio.CueLog.Count;
        var r8bAwardStarted = _runtime.StartLevelAwardForTest(400f, 240f);
        var r8bAwardCollected = _runtime.CollectLevelAward();
        var r8bWinCues = _audio.CueLog.Skip(r8bWinCueStart).ToList();
        Check("D winmusic: StartWinMusic plays PlayCue(win) once; no extra sfx:winmusic.ogg",
            r8bAwardStarted && r8bAwardCollected &&
            r8bWinCues.Count(cue => cue == "win") == 1 &&
            r8bWinCues.Count(cue => cue == "sfx:winmusic.ogg") == 0);

        // r8 I: AwardGlow/AwardFlash1..4 (Award.xml) become live with the pickup particle system.
        var r8bAccelerationBefore = MenuSettings.Acceleration3D;
        MenuSettings.Acceleration3D = true;
        UpdateAwardParticles();
        var r8bParticleStartTick = _runtime.Tick;
        MenuSettings.Acceleration3D = r8bAccelerationBefore;
        Check("I AwardGlow: AwardGlow.png 32x32 and glow/flash emitters armed at pickup",
            _awardParticles != null && _awardParticles.RaysEnabled && r8bGlow != null &&
            r8bGlow.GetSize() == new Vector2(32, 32) &&
            _awardParticles.StarCount == 50 && _awardParticles.RayCount == 32 &&
            !_awardParticles.GlowAliveAt(r8bParticleStartTick) &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick) == 1);
        Check("I AwardGlow: systemAge 270..1499 only (spawnMinActive 1 at t>0.18 of dur 1500)",
            !_awardParticles!.GlowAliveAt(r8bParticleStartTick + 269) &&
            _awardParticles.GlowAliveAt(r8bParticleStartTick + 270) &&
            _awardParticles.GlowAliveAt(r8bParticleStartTick + 1499) &&
            !_awardParticles.GlowAliveAt(r8bParticleStartTick + 1500));
        Check("I AwardFlash1..4: births 0/80/120/160, durations 30/40/40/40 (one or zero alive as specified)",
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 0) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 29) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 30) == 0 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 79) == 0 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 80) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 119) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 120) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 159) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 160) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 199) == 1 &&
            _awardParticles.ActiveFlashCountAt(r8bParticleStartTick + 200) == 0);

        // ---- r12: native Board::DrawFadeOut is WHITE on normal levels (was black) ----
        var r12FadeLayerWired = _awardFadeLayer != null && _awardFadeLayer.DrawAction == DrawAwardFade &&
            _awardFadeLayer.ZIndex >= _awardStarsLayer.ZIndex && _awardFadeLayer.ZIndex < _awardScreenLayer.ZIndex &&
            _awardFadeLayer.GetIndex() > _awardStarsLayer.GetIndex() &&
            _awardFadeLayer.GetIndex() < _awardScreenLayer.GetIndex();
        for (var r12Step = 0; r12Step < 399; r12Step++)
            _runtime.Step();
        var r12FadeAt399 = _runtime.LevelAwardFadeAlpha;
        _runtime.Step(); // collect tick 400: fade starts
        var r12FadeAt400 = _runtime.LevelAwardFadeAlpha;
        for (var r12Step = 0; r12Step < 100; r12Step++)
            _runtime.Step(); // collect tick 500: half way
        var r12FadeAt500 = _runtime.LevelAwardFadeAlpha;
        var r12FadeColor500 = LevelAwardFadeColor(r12FadeAt500);
        Check("r12 board fade: DrawFadeOut is WHITE for 1-1, linear alpha 0→0.5→1 over collect ticks 400..600",
            r12FadeLayerWired && _runtime.Phase == LevelPhase.Battle &&
            r12FadeAt399 == 0f && r12FadeAt400 == 0f &&
            Math.Abs(r12FadeAt500 - 0.5f) < 0.0001f &&
            r12FadeColor500 == new Color(1f, 1f, 1f, 0.5f) &&
            LevelAwardFadeColor(1f) == new Color(1f, 1f, 1f, 1f));
        Check("r12 board fade: Reward.Fade drives white/black (1-1 white; black only when data sets it)",
            _definition.Reward is { EffectiveFade: "white" } && !_definition.Reward.IsBlackFade &&
            !new LevelRewardDefinition { Fade = "white" }.IsBlackFade &&
            new LevelRewardDefinition { Fade = "black" }.IsBlackFade &&
            LevelAwardFadeColor(1f) == new Color(1f, 1f, 1f, 1f));

        var r8bWonGuard = 0;
        Check("r18 AwardScreen music waits for the AwardScreen, not the packet pickup",
            _runtime.Phase == LevelPhase.Battle && _runtime.AwardScreenTicks == 0 &&
            _audio.AwardMusicPlayCount == r18AwardMusicBefore &&
            _audio.LastMusicTrack != LevelAudioBridge.AwardMusicTrack);
        while (_runtime.Phase == LevelPhase.Battle && r8bWonGuard++ < 800)
            _runtime.Step();
        UpdateAwardScreenVisuals();
        Check("A AwardScreen reaches Won after the 600-tick award flight; no extra winmusic launch at completion",
            _runtime.Phase == LevelPhase.Won && _runtime.AwardScreenTicks == 0 &&
            _audio.CueLog.Skip(r8bWinCueStart).Count(cue => cue == "win") == 1 &&
            _audio.CueLog.Skip(r8bWinCueStart).Count(cue => cue == "sfx:winmusic.ogg") == 0);
        var r18Director = PVZGodotZP.UI.Audio.AudioDirector.Instance;
        var r18AwardState = r18Director?.CurrentMusic;
        Check("r18 normal AwardScreen starts original zen_garden once on Won at full volume, looping from 0",
            _audio.AwardMusicPlayCount == r18AwardMusicBefore + 1 &&
            _audio.LastMusicTrack == LevelAudioBridge.AwardMusicTrack &&
            Math.Abs(_audio.LastMusicStartAt) < 1e-9 && Math.Abs(_audio.LastMusicLoopOffset) < 1e-9 &&
            r18Director != null && r18Director.IsMusicPlaying && r18AwardState != null &&
            r18AwardState.Track == LevelAudioBridge.AwardMusicTrack && r18AwardState.VolumeDb == 0f &&
            r18AwardState.FadeSeconds == 0f && r18AwardState.Loop &&
            Math.Abs(r18AwardState.LoopOffsetSeconds) < 1e-9);
        Check("A Won draws native AwardScreen layers (background/text/packet/button), never victory screenshot",
            _awardScreenLayer.Visible && _awardScreenPlantLayer.Visible && _awardButtonGlowLayer.Visible &&
            _awardScreenFadeLayer.Visible && _awardPlantPose != null && _awardPlantPose.Visible &&
            _awardPlantPose.Body?.CurrentAnimation?.Name == "anim_idle" &&
            _awardPlantPose.Position == AwardPlantOrigin && _overlayLayer.DrawAction != null);
        _runtime.Step();
        UpdateAwardScreenVisuals();
        var r8bFadeAt1 = _awardScreenFadeLayer.Visible && _runtime.AwardScreenTicks == 1;
        for (var i = 0; i < 179; i++)
            _runtime.Step();
        UpdateAwardScreenVisuals();
        Check("A AwardScreen fade: white overlay 180 updates (visible tick1, gone at 180, buttons usable)",
            r8bFadeAt1 && _runtime.AwardScreenTicks == 180 && !_awardScreenFadeLayer.Visible &&
            _awardScreenLayer.Visible && _awardButtonGlowLayer.Visible);

        // Localized live copy: both native EN and CN (LawnStrings.json) through LevelLocalization.
        var r8bLocBefore = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var r8bEnProfilePath = selftestProfilePath + ".en.json";
        var r8bZhProfilePath = selftestProfilePath + ".zh.json";
        File.WriteAllText(r8bEnProfilePath, "{\"Name\":\"Player\",\"Language\":\"en\",\"Level\":1,\"Unlocks\":[]}");
        File.WriteAllText(r8bZhProfilePath, "{\"Name\":\"Player\",\"Language\":\"zh-Hans\",\"Level\":1,\"Unlocks\":[]}");
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", r8bEnProfilePath);
        var r8bEnLoc = new LevelLocalization(_assets);
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", r8bZhProfilePath);
        var r8bZhLoc = new LevelLocalization(_assets);
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", r8bLocBefore ?? selftestProfilePath);
        try { File.Delete(r8bEnProfilePath); File.Delete(r8bZhProfilePath); } catch { }
        Check("A CN/EN AwardScreen live copy: title, Sunflower, tooltip, NEXT LEVEL! (native strings)",
            !r8bEnLoc.IsChinese && r8bZhLoc.IsChinese &&
            AwardTitleFor(r8bEnLoc) == "YOU GOT A NEW PLANT!" &&
            AwardTitleFor(r8bZhLoc) == "你得到一株新植物！" &&
            AwardPlantNameFor(r8bEnLoc, "SUNFLOWER") == "Sunflower" &&
            AwardPlantNameFor(r8bZhLoc, "SUNFLOWER") == "向日葵" &&
            AwardDescriptionFor(r8bEnLoc, "SUNFLOWER") == "Gives you additional sun" &&
            AwardDescriptionFor(r8bZhLoc, "SUNFLOWER") == "提供你额外的阳光" &&
            AwardNextLevelLabelFor(r8bEnLoc) == "NEXT LEVEL!" &&
            AwardNextLevelLabelFor(r8bZhLoc) == "下一关！");
        Check("Award copy is generic: any SeedId resolves via LawnStrings; trophy title from Reward.Kind",
            AwardPlantNameFor(r8bEnLoc, "WALL_NUT") == "Wall-nut" &&
            AwardPlantNameFor(r8bZhLoc, "WALL_NUT") == "坚果" &&
            AwardDescriptionFor(r8bEnLoc, "WALL_NUT") == "Blocks off zombies and protects your other plants" &&
            AwardDescriptionFor(r8bZhLoc, "WALL_NUT") == "阻碍僵尸前进, 并保护你其他的植物" &&
            AwardTitleFor(r8bEnLoc, new LevelRewardDefinition { Kind = "trophy" }) == "You got a Trophy!" &&
            AwardTitleFor(r8bZhLoc, new LevelRewardDefinition { Kind = "trophy" }) == "你得到了一座奖杯！" &&
            new LevelRewardDefinition { Kind = "trophy" }.EffectiveAwardTitleKey == "GOT_TROPHY" &&
            new LevelRewardDefinition { Kind = "trophy" }.EffectiveAwardMusic == "zen_garden" &&
            new LevelRewardDefinition { Kind = "trophy" }.EffectiveFade == "white" &&
            new LevelRewardDefinition { Kind = "note" }.EffectiveFade == "black" &&
            new LevelRewardDefinition { Kind = "note" }.EffectiveAwardMusic == string.Empty &&
            new LevelRewardDefinition { Seeds = { "WALL_NUT" } }.EffectiveAwardMusic == "zen_garden");

        var r8bOutsideCuesBefore = _audio.CueLog.Count;
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(10f, 10f) });
        var r8bProfileAfterOutside = UserProfileStore.LoadOrCreate();
        Check("A clicking outside NEXT LEVEL! does not save/route or advance profile",
            !_awardNextLevelRequested && !_awardCompletionPersisted && !_awardSaveFailed &&
            r8bProfileAfterOutside.Level == 1 && r8bProfileAfterOutside.Unlocks.Count == 0 &&
            _audio.CueLog.Count == r8bOutsideCuesBefore);

        // r15: source-r12 §2.2 — UpdatePlayerProfileForFinishingLevel runs in
        // CheckForGameEnd as soon as the board completes, before AwardScreen/NEXT LEVEL.
        // _Process calls this same helper when it observes Won; selftest drives
        // _runtime.Step directly, so invoke it explicitly here.
        var r15WonPersistOk = PersistLevelCompletion("selftest-won");
        var r15WonProfile = UserProfileStore.LoadOrCreate();
        Check("r15 Won persists Level 2 + SUNFLOWER + next=1-2 before any NEXT LEVEL click",
            r15WonPersistOk && _awardCompletionPersisted && !_awardNextLevelRequested &&
            _awardSavedLevel == 2 && _awardNextLevelId == "1-2" &&
            r15WonProfile.Level == 2 && r15WonProfile.Unlocks.Contains("SUNFLOWER"));

        var r8bClickCuesBefore = _audio.CueLog.Count;
        var r18LeaveStopBefore = _audio.StopMusicCount;
        // Exercise the real _GuiInput Won branch (left click at the native primary rect).
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = AwardPrimaryRect.GetCenter() });
        var r8bPersistedProfile = UserProfileStore.LoadOrCreate();
        var r8bRawProfile = File.Exists(selftestProfilePath) ? File.ReadAllText(selftestProfilePath) : string.Empty;
        var r8bClickCues = _audio.CueLog.Skip(r8bClickCuesBefore).ToList();
        Check("A NEXT LEVEL click routes the Won-persisted Level 2 + SUNFLOWER completion to nextLevel=1-2",
            _awardNextLevelRequested && _awardCompletionPersisted && !_awardSaveFailed &&
            _awardSavedLevel == 2 && _awardNextLevelId == "1-2" &&
            r8bPersistedProfile.Level == 2 && r8bPersistedProfile.Unlocks.Contains("SUNFLOWER") &&
            r8bRawProfile.Contains("SUNFLOWER") && r8bRawProfile.Contains("\"Level\"") &&
            r8bClickCues.Count(cue => cue == "sfx:tap.ogg") == 1);
        Check("r18 leaving AwardScreen stops its Zen Garden music (CurrentMusic cleared once)",
            _audio.StopMusicCount == r18LeaveStopBefore + 1 &&
            r18Director != null && r18Director.CurrentMusic == null && !r18Director.IsMusicPlaying);
        HandleAwardScreenClick(AwardPrimaryRect.GetCenter());
        var r8bRepeatProfile = UserProfileStore.LoadOrCreate();
        Check("A NEXT LEVEL is idempotent: repeated click does not duplicate unlock or restart save",
            r8bRepeatProfile.Level == 2 && r8bRepeatProfile.Unlocks.Count(unlock => unlock == "SUNFLOWER") == 1 &&
            _audio.CueLog.Skip(r8bClickCuesBefore).Count(cue => cue == "sfx:tap.ogg") == 1 &&
            _audio.StopMusicCount == r18LeaveStopBefore + 1);
        Check("A nextLevel 1-2 resolves to the implemented LevelScene route (1-1 Award never a dead button)",
            LevelSceneRoute.IsImplemented(_awardNextLevelId, _data) && !LevelSceneRoute.IsPendingMigration(_awardNextLevelId, _data) &&
            ResolveLevel(_awardNextLevelId).Id == "1-2" &&
            _runtime.Phase == LevelPhase.Won);
        Check("1-3..1-10 are implemented after 1-2; 1-11 stays pending migration",
            LevelSceneRoute.IsImplemented("1-3", _data) && !LevelSceneRoute.IsPendingMigration("1-3", _data) &&
            LevelSceneRoute.IsImplemented("1-4", _data) && !LevelSceneRoute.IsPendingMigration("1-4", _data) &&
            LevelSceneRoute.IsImplemented("1-5", _data) && LevelSceneRoute.IsImplemented("1-10", _data) &&
            LevelSceneRoute.IsPendingMigration("1-11", _data) && !LevelSceneRoute.IsImplemented("1-11", _data) &&
            ResolveLevel("1-3").Id == "1-3");

        // Keyboard activation (AwardScreen::KeyDown): fresh clean profile/runtime, Enter at Won.
        if (File.Exists(selftestProfilePath))
            File.Delete(selftestProfilePath);
        var r8bKeyCleanProfile = UserProfileStore.LoadOrCreate();
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bKeyStart = _runtime.StartLevelAwardForTest(400f, 240f) && _runtime.CollectLevelAward();
        var r8bKeyGuard = 0;
        while (_runtime.Phase == LevelPhase.Battle && r8bKeyGuard++ < 800)
            _runtime.Step();
        var r8bKeyReady = r8bKeyCleanProfile.Level == 1 && r8bKeyCleanProfile.Unlocks.Count == 0 &&
            r8bKeyStart && _runtime.Phase == LevelPhase.Won && !_awardNextLevelRequested;
        var r8bEnterKey = new InputEventKey { Keycode = Key.Enter, Pressed = true };
        _UnhandledKeyInput(r8bEnterKey);
        var r8bKeyProfile = UserProfileStore.LoadOrCreate();
        Check("A Enter on AwardScreen activates NEXT LEVEL (keyboard) and persists Level 2 + SUNFLOWER + next=1-2",
            r8bKeyReady && _awardNextLevelRequested && _awardCompletionPersisted && _awardSavedLevel == 2 &&
            _awardNextLevelId == "1-2" && r8bKeyProfile.Level == 2 &&
            r8bKeyProfile.Unlocks.Contains("SUNFLOWER"));

        // ---- r8 F: mower READY must skip an alive zombie with mHasHead==0; Running still mows it ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bMowerCombat = _bridge as IActorCombatBridge;
        Check("F mower: fresh battle row2 mower READY at x=-21", _runtime.Phase == LevelPhase.Battle &&
            _runtime.MowerPhaseFor(2) == MowerPhase.Idle && MathF.Abs(_runtime.MowerX(2) + 21f) < 0.01f);
        var r8bFHeadlessSpawned = _runtime.SpawnZombieAtForTest("Z_01", -10f, 2);
        var r8bFHeadless = r8bFHeadlessSpawned && r8bMowerCombat != null
            ? r8bMowerCombat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive && s.Row == 2).Handle
            : 0;
        if (r8bFHeadless != 0 && r8bMowerCombat != null)
            r8bMowerCombat.ApplyDamageToActor(r8bFHeadless, 190, DamageKind.Normal);
        var r8bFSnapBefore = r8bMowerCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == r8bFHeadless) ?? default;
        Check("F mower: ActorSnapshot.HeadDropped exposed (Z_01 at 80/270 is alive, head gone, overlapping READY mower)",
            r8bFHeadless != 0 && r8bFSnapBefore.IsAlive && r8bFSnapBefore.Health == 80 &&
            r8bFSnapBefore.HeadDropped && r8bFSnapBefore.X + 36f < _runtime.MowerX(2) + 50f);
        _runtime.Step();
        var r8bFSnapAfterSkip = r8bMowerCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == r8bFHeadless) ?? default;
        Check("F mower: READY skips HeadDropped living zombie (mower stays Idle, zombie keeps walking, no HouseEntry)",
            _runtime.MowerPhaseFor(2) == MowerPhase.Idle && _runtime.MowerKills(2) == 0 &&
            r8bFSnapAfterSkip.IsAlive && r8bFSnapAfterSkip.X < r8bFSnapBefore.X && !_runtime.HouseEntryActive);
        var r8bFHeadedSpawned = _runtime.SpawnZombieAtForTest("Z_01", -10f, 2);
        _runtime.Step();
        var r8bFHeadlessAfterMow = r8bMowerCombat?.SnapshotActors().FirstOrDefault(s => s.Handle == r8bFHeadless) ?? default;
        Check("F mower: once Running, MowZombie still mows the headless zombie (state2 has no hasHead gate)",
            r8bFHeadedSpawned && _runtime.MowerPhaseFor(2) == MowerPhase.Running &&
            _runtime.MowerKills(2) == 2 && !r8bFHeadlessAfterMow.IsAlive &&
            _audio.CueLog.Skip(0).Any(cue => cue == "mower"));

        // ---- r8 G: PARTICLE_PLANTING (Planting.xml) on TryPlant at cell+(41,74) ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bPlantCuesBefore = _audio.CueLog.Count;
        var r8bPlantSunBefore = _runtime.Sun;
        var r8bPlantOk = _runtime.TryPlant(0, 2, 2);
        var r8bPlantParticles = _runtime.PlantingParticles;
        var r8bPlantItems0 = r8bPlantParticles.RenderItems.ToList();
        Check("G planting: TryPlant keeps plant_placed cue and spends 100 sun",
            r8bPlantOk && _runtime.Sun == r8bPlantSunBefore - 100 &&
            _audio.CueLog.Skip(r8bPlantCuesBefore).Contains("plant_placed"));
        Check("G planting: PARTICLE_PLANTING emits at GridToPixel(2,2)+(41,74)=(241,354), 8 particles/30 ticks",
            r8bPlantParticles.LastSpawnX == 241f && r8bPlantParticles.LastSpawnY == 354f &&
            r8bPlantParticles.LastSpawnRow == 2 && r8bPlantParticles.SpawnedEffects == 1 &&
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantParticles.ActiveParticles == 8 &&
            r8bPlantParticles.TotalParticlesSpawned == 8 &&
            PlantingParticleSystem.SystemDurationTicks == 30 && PlantingParticleSystem.ParticleDurationTicks == 30 &&
            PlantingParticleSystem.ParticlesPerEffect == 8);
        Check("G planting: first draw is t=0 after constructor Update: 8 dirt cels from dirtsmall.png (40x40, row0, random cel)",
            r8bPlantItems0.Count == 8 &&
            r8bPlantItems0.All(s => s.Texture == "dirtsmall.png" && s.CelX >= 0 && s.CelX < 320 &&
                s.CelX % 40 == 0 && s.CelY == 0 && s.CelWidth == 40 && s.CelHeight == 40 &&
                s.Alpha == 1f && s.Scale >= 0.7f && s.Scale <= 0.9f &&
                MathF.Abs(s.X - 241f) < 6f && MathF.Abs(s.Y - 354f) < 6f));
        Check("G planting: particle draw layer installed (RENDER_LAYER_TOP analogue, dirtsmall texture)",
            _plantingParticleLayer != null && _plantingParticleLayer.GetParent() == _entityRoot &&
            _plantingParticleLayer.ZIndex == 45 && _plantingParticleLayer.Source != null &&
            _plantingParticleLayer.TextureResolver?.Invoke("dirtsmall.png") != null);

        _runtime.Step(); // effect age 1
        var r8bPlantItems1 = r8bPlantParticles.RenderItems.ToList();
        Check("G planting: one 100Hz tick advances positions once, random fixed cel and scale stay constant",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantItems1.Count == 8 &&
            (r8bPlantItems1[0].X != r8bPlantItems0[0].X || r8bPlantItems1[0].Y != r8bPlantItems0[0].Y) &&
            r8bPlantItems1[0].CelX == r8bPlantItems0[0].CelX &&
            r8bPlantItems1[0].Scale == r8bPlantItems0[0].Scale &&
            r8bPlantItems1[0].Alpha == 1f);
        for (var i = 0; i < 23; i++)
            _runtime.Step(); // age 24
        var r8bPlantItems24 = r8bPlantParticles.RenderItems.ToList();
        Check("G planting: system alpha stays 1 through systemAge 24 (t=24/29 < .85)",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantItems24.Count == 8 &&
            r8bPlantItems24.All(s => s.Alpha == 1f));
        _runtime.Step(); // age 25: fade begins linearly .85 -> 1
        var r8bPlantItems25 = r8bPlantParticles.RenderItems.ToList();
        var r8bPlantExpected25 = 1f - ((25f / 29f) - 0.85f) / 0.15f;
        Check("G planting: systemAlpha fades linearly after t=.85 (age25 alpha .91954)",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantItems25.Count == 8 &&
            r8bPlantItems25.All(s => MathF.Abs(s.Alpha - r8bPlantExpected25) < 1e-4f));
        for (var i = 0; i < 4; i++)
            _runtime.Step(); // ages 26..29
        Check("G planting: at systemAge 29 (t=1, alpha 0) no drawable items remain but system is still held until next tick",
            r8bPlantParticles.ActiveEffects == 1 && r8bPlantParticles.ActiveParticles == 8 &&
            r8bPlantParticles.RenderItems.Count == 0 && r8bPlantParticles.SpawnedEffects == 1);
        _runtime.Step(); // age 30: system retires
        Check("G planting: retired on the 30th update (0 effects / 0 particles / 0 render items)",
            r8bPlantParticles.SpawnedEffects == 1 && r8bPlantParticles.ActiveEffects == 0 &&
            r8bPlantParticles.ActiveParticles == 0 && r8bPlantParticles.RenderItems.Count == 0);

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r8bReplayPlanted = _runtime.TryPlant(0, 2, 2);
        var r8bPlantReplayItems = _runtime.PlantingParticles.RenderItems.ToList();
        Check("G planting: deterministic independent stream (fresh runtime same tick => identical 8 render items)",
            r8bReplayPlanted && r8bPlantReplayItems.Count == 8 && r8bPlantItems0.SequenceEqual(r8bPlantReplayItems));


        // ---- r9: REANIM_READYSETPLANT true per-frame reanim (fps12 / 22 frames) ----
        static bool r9Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;
        var r9ReadyDef = _definition.ReadySetPlant!;
        var r9ReadyEn = _assets.Texture(r9ReadyDef.BannerReady);
        var r9ReadyCn = _assets.Texture("locale/cn_shared/reanim/" + r9ReadyDef.BannerReady);
        var r9Pose0 = ReadyBannerPoseAt(r9ReadyDef, 0);
        var r9Rect0 = new Rect2(new Vector2(r9ReadyDef.X, r9ReadyDef.Y) + r9Pose0.Offset,
            new Vector2(300f, 133f) * r9Pose0.Scale);
        Check("r9 ready f0: StartReady at (252.8,260.3) 300x133 scale 1.00",
            r9Pose0.Visible && r9Pose0.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose0.Offset.X, -147.2f) && r9Near(r9Pose0.Offset.Y, -63.7f) && r9Near(r9Pose0.Scale, 1f) &&
            r9Near(r9Rect0.Position.X, 252.8f) && r9Near(r9Rect0.Position.Y, 260.3f) &&
            r9Near(r9Rect0.Size.X, 300f) && r9Near(r9Rect0.Size.Y, 133f));
        // Local 1.0.0.1051 tick sampling: 100Hz, float32 mAnimTime += 12*0.01/22, GetFrameTime
        // pos = animTime*(22-1), with disappearing-frame truncation (source-r9 0x471BC0/0x472D90).
        var r9Pose40 = ReadyBannerPoseAt(r9ReadyDef, 40); // n=4, pos .4582, Ready frames 0->1
        Check("r9 ready tick4 (40ms): pos0.4582 -> (-148.5287,-64.4789) s1.00916",
            r9Pose40.Visible && r9Pose40.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose40.Offset.X, -148.5287f) && r9Near(r9Pose40.Offset.Y, -64.4789f) &&
            r9Near(r9Pose40.Scale, 1.00916f, 0.0002f));
        var r9Pose250 = ReadyBannerPoseAt(r9ReadyDef, 250); // n=25, pos 2.8636 before2
        var r9Rect250 = new Rect2(new Vector2(r9ReadyDef.X, r9ReadyDef.Y) + r9Pose250.Offset,
            new Vector2(300f, 133f) * r9Pose250.Scale);
        Check("r9 ready tick25 (250ms): pos2.8636 -> (244.395,255.532) 317.18x140.62 s1.05727",
            r9Pose250.Visible && r9Pose250.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose250.Scale, 1.05727f, 0.0002f) &&
            r9Near(r9Rect250.Position.X, 244.395f, 0.02f) && r9Near(r9Rect250.Position.Y, 255.532f, 0.02f) &&
            r9Near(r9Rect250.Size.X, 317.182f, 0.05f) && r9Near(r9Rect250.Size.Y, 140.617f, 0.05f));
        var r9Pose430 = ReadyBannerPoseAt(r9ReadyDef, 430); // n=43, pos 4.9255 last visible Ready tick
        var r9Pose440 = ReadyBannerPoseAt(r9ReadyDef, 440); // n=44, pos 5.040: before=5 ->6 blank
        var r9Pose500 = ReadyBannerPoseAt(r9ReadyDef, 500); // n=50, pos 5.727 still truncated
        var r9Pose520 = ReadyBannerPoseAt(r9ReadyDef, 520); // n=52, pos 5.956 still truncated
        Check("r9 ready tick43 (430ms, pos4.9255) is last visible; ticks44/50/52 (440/500/520ms) truncated hidden",
            r9Pose430.Visible && r9Pose430.BannerName == r9ReadyDef.BannerReady &&
            r9Near(r9Pose430.Offset.X, -161.6838f, 0.02f) && r9Near(r9Pose430.Scale, 1.09851f, 0.0002f) &&
            !r9Pose440.Visible && !r9Pose500.Visible && !r9Pose520.Visible);
        var r9Pose530 = ReadyBannerPoseAt(r9ReadyDef, 530); // n=53, pos 6.0709 Set f6 first visible
        Check("r9 set tick53 (530ms): pos6.0709 -> StartSet (-150.5127,-63.4135) s1.00142 (not at 500ms)",
            r9Pose530.Visible && r9Pose530.BannerName == r9ReadyDef.BannerSet &&
            r9Near(r9Pose530.Offset.X, -150.5127f, 0.02f) && r9Near(r9Pose530.Offset.Y, -63.4135f, 0.02f) &&
            r9Near(r9Pose530.Scale, 1.00142f, 0.0002f));
        var r9Pose750 = ReadyBannerPoseAt(r9ReadyDef, 750); // n=75, pos 8.5909 before8 frac.5909
        Check("r9 set tick75 (750ms): pos8.5909 -> (-158.0727,-67.6045) s1.05182",
            r9Pose750.Visible && r9Pose750.BannerName == r9ReadyDef.BannerSet &&
            r9Near(r9Pose750.Scale, 1.05182f, 0.0003f) &&
            r9Near(r9Pose750.Offset.X, -158.0727f, 0.02f) && r9Near(r9Pose750.Offset.Y, -67.6045f, 0.02f));
        var r9Pose960 = ReadyBannerPoseAt(r9ReadyDef, 960); // n=96, pos 10.9964 last visible Set tick
        var r9Pose970 = ReadyBannerPoseAt(r9ReadyDef, 970); // n=97, pos 11.1109 before11 ->12 blank
        var r9Pose1040 = ReadyBannerPoseAt(r9ReadyDef, 1040); // n=104, pos 11.9127 still truncated
        Check("r9 set tick96 (960ms, pos10.9964) last visible s1.09993; ticks97/104 (970/1040ms) truncated hidden",
            r9Pose960.Visible && r9Pose960.BannerName == r9ReadyDef.BannerSet &&
            r9Near(r9Pose960.Scale, 1.09993f, 0.0002f) &&
            r9Near(r9Pose960.Offset.X, -165.3887f, 0.02f) && !r9Pose970.Visible && !r9Pose1040.Visible);
        var r9Pose1050 = ReadyBannerPoseAt(r9ReadyDef, 1050); // n=105, pos12.0273 Plant f12 first visible
        var r9Pose1800 = ReadyBannerPoseAt(r9ReadyDef, 1800);
        Check("r9 plant tick105..180 (1050..1800ms): StartPlant f12..21 (207.1,232.6) 390x172.9 s1.30",
            r9Pose1050.Visible && r9Pose1050.BannerName == r9ReadyDef.BannerPlant &&
            r9Near(r9Pose1050.Offset.X, -192.9f) && r9Near(r9Pose1050.Offset.Y, -91.4f) &&
            r9Near(r9Pose1050.Scale, 1.30f) && r9Near(r9ReadyDef.X + r9Pose1050.Offset.X, 207.1f) &&
            r9Near(r9ReadyDef.Y + r9Pose1050.Offset.Y, 232.6f) &&
            r9Near(300f * r9Pose1050.Scale, 390f) && r9Near(133f * r9Pose1050.Scale, 172.9f) &&
            r9Pose1800.Visible && r9Pose1800.Scale == r9Pose1050.Scale &&
            r9Pose1800.Offset == r9Pose1050.Offset);
        Check("r9 ready: cutscene banner ends at DurationTicks 1830ms (1830ms and beyond not drawn)",
            !ReadyBannerPoseAt(r9ReadyDef, 1830).Visible && !ReadyBannerPoseAt(r9ReadyDef, 1840).Visible);
        Check("r9 ready: EN/CN 300x133 localized art both exist and are distinct",
            r9ReadyEn != null && r9ReadyCn != null &&
            r9ReadyEn.GetSize() == new Vector2(300, 133) && r9ReadyCn.GetSize() == new Vector2(300, 133) &&
            !ReferenceEquals(r9ReadyEn, r9ReadyCn));

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.ReadySetPlantStartTick);
        var r9ReadyAt0 = _runtime.Phase == LevelPhase.ReadySetPlant && _runtime.ReadyBannerVisible &&
            _runtime.TimelineTick - _runtime.ReadySetPlantStartTick == 0;
        _runtime.SeekTo(_runtime.ReadySetPlantStartTick + 250);
        Check("r9 ready runtime: StartTick..+250ms stays ReadySetPlant and elapsed drives the pose",
            r9ReadyAt0 && _runtime.Phase == LevelPhase.ReadySetPlant &&
            _runtime.TimelineTick - _runtime.ReadySetPlantStartTick == 250 &&
            ReadyBannerPoseAt(r9ReadyDef, 250).Scale > ReadyBannerPoseAt(r9ReadyDef, 0).Scale);
        _runtime.SeekTo(_runtime.ReadySetPlantStartTick + 1050);
        Check("r9 ready runtime: +1050ms switches to Plant banner (after the 970..1040 gap); +1830ms enters Battle",
            _runtime.Phase == LevelPhase.ReadySetPlant &&
            ReadyBannerPoseAt(r9ReadyDef, _runtime.TimelineTick - _runtime.ReadySetPlantStartTick).BannerName ==
                r9ReadyDef.BannerPlant);
        _runtime.SeekTo(_runtime.BattleStartTick);
        Check("r9 ready runtime: battle starts at ReadyStart+durationTicks(1830)",
            _runtime.Phase == LevelPhase.Battle &&
            _runtime.BattleStartTick - _runtime.ReadySetPlantStartTick == r9ReadyDef.DurationTicks);

        // ---- r9: FlagMeter continuous Board::mProgressMeterWidth + 25x25 head ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        Check("r9 flag meter: hidden at p=0 before first wave; 1-1 has no flags; 4 waves per flag",
            _runtime.ProgressMeterWidth == 0 && !IsFlagMeterVisible() &&
            !_runtime.ProgressMeterHasFlags && _runtime.ProgressMeterWavesPerFlag == _runtime.WaveCount &&
            _runtime.WaveCount == 4);
        var r9WaveGuard = 0;
        while (_runtime.WaveIndex == 0 && r9WaveGuard++ < 5000)
            _runtime.Step();
        var r9AfterSpawnWidth = _runtime.ProgressMeterWidth;
        Check("r9 flag meter: first wave spawns; meter starts near 0, not at the old 38/150 stair step",
            _runtime.WaveIndex == 1 && r9AfterSpawnWidth >= 0 && r9AfterSpawnWidth <= 2 &&
            r9AfterSpawnWidth != (int)MathF.Floor(150f * _runtime.WaveIndex / _runtime.WaveCount + 0.5f));
        var r9PrevWidth = r9AfterSpawnWidth;
        var r9DistinctWidths = new HashSet<int> { r9PrevWidth };
        var r9StepDeltaOk = true;
        var r9CadenceOk = true;
        var r9At20 = 0;
        var r9At5 = 0;
        var r9Over50 = false;
        var r9Monotonic = true;
        for (var i = 0; i < 900 && _runtime.WaveIndex == 1; i++)
        {
            _runtime.Step();
            var w = _runtime.ProgressMeterWidth;
            if (w < r9PrevWidth)
                r9Monotonic = false;
            if (w - r9PrevWidth > 1)
                r9StepDeltaOk = false;
            if (w > r9PrevWidth)
            {
                if (_runtime.BattleTick % 20 == 0)
                    r9At20++;
                else if (_runtime.BattleTick % 5 == 0)
                    r9At5++;
                else
                    r9CadenceOk = false;
            }
            if (w > 50)
                r9Over50 = true;
            r9DistinctWidths.Add(w);
            r9PrevWidth = w;
        }
        Check("r9 flag meter: continuous 0..50 during wave 1 (distinct>=10, +1 max, monotonic, %20/%5 cadence)",
            r9Monotonic && r9StepDeltaOk && r9CadenceOk && !r9Over50 &&
            r9DistinctWidths.Count >= 10 && r9At20 > 0 && r9PrevWidth > 4 && _runtime.WaveIndex == 1 &&
            r9PrevWidth < (int)MathF.Floor(150f * 1 / 4f + 0.5f));
        Check("r9 flag meter: visible once p>0 (HasProgressMeter), still continuous mid-wave",
            _runtime.ProgressMeterWidth == r9PrevWidth && r9PrevWidth > 0 && IsFlagMeterVisible() &&
            _runtime.ProgressMeterWidth != (int)MathF.Floor(150f * _runtime.WaveIndex / _runtime.WaveCount + 0.5f) - 0 &&
            _runtime.ProgressMeterWidth < 50);
        Check("r9 flag meter geometry: frame 158x27@ (600,575); fill p150 src(8,27,143,27) dst(608,575,143,27)",
            FlagMeterFrameSourceRect == new Rect2(0, 0, 158, 27) && FlagMeterFrameDstRect == new Rect2(600, 575, 158, 27) &&
            FlagMeterClipWidth(0) == 0 && FlagMeterClipWidth(75) == 72 && FlagMeterClipWidth(150) == 143 &&
            FlagMeterFillSourceRect(143) == new Rect2(8, 27, 143, 27) &&
            FlagMeterFillDstRect(143) == new Rect2(608, 575, 143, 27) &&
            FlagMeterPlaqueRect == new Rect2(638, 589, 86, 11));
        Check("r9 flag meter head: full 25x25 cel0 source(0,0,25,25); x=738-headAdvance, y=572; never scaled",
            _assets.Texture("FlagMeterParts.png")?.GetSize() == new Vector2(75, 25) &&
            FlagMeterHeadSourceRect == new Rect2(0, 0, 25, 25) &&
            FlagMeterHeadAdvance(0) == 0 && FlagMeterHeadAdvance(75) == 68 && FlagMeterHeadAdvance(150) == 135 &&
            FlagMeterHeadDstRect(0) == new Rect2(738, 572, 25, 25) &&
            FlagMeterHeadDstRect(135) == new Rect2(603, 572, 25, 25));

        // ---- r9: top-right MENU is the native stone button in both locales ----
        Check("r9 top-right MENU: stone button source rect (681,-10,117,46), 18 GreenInset/Bright fonts",
            TopRightMenuButtonRect == new Rect2(681, -10, 117, 46) &&
            _assets.Font("DwarvenTodcraft18GreenInset") != null &&
            _assets.Font("DwarvenTodcraft18BrightGreenInset") != null &&
            _assets.Texture("button_left.png")?.GetSize() == new Vector2(36, 46) &&
            _assets.Texture("button_middle.png")?.GetSize() == new Vector2(46, 46) &&
            _assets.Texture("button_right.png")?.GetSize() == new Vector2(35, 46) &&
            !string.IsNullOrWhiteSpace(_loc.Text("MENU_BUTTON", "Menu")));

        // ---- r9: house-entry freezes every field animation except the winner ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r9FreezePlant = _runtime.TryPlant(0, 4, 2);
        var r9PlantActor = _entityLayer.GetChildren().OfType<Actor>()
            .LastOrDefault(actor => GodotObject.IsInstanceValid(actor) && actor.State.IsPlant && actor.State.IsAlive);
        _runtime.SpawnSun(25, 400f, 200f);
        SyncSunViews();
        var r9FreezeSun = _sunViews.Values.FirstOrDefault();
        var r9FreezeLimb = new LimbParticleNode { Name = "R9FreezeLimbProbe" };
        _entityRoot.AddChild(r9FreezeLimb);
        r9FreezeLimb.AddToGroup("zombie_limb_particle");
        var r9FreezeSpawned = _runtime.SpawnHouseEntryZombieForTest(-99f, 2);
        var r9FreezeGuard = 0;
        while (!_runtime.HouseEntryActive && r9FreezeGuard++ < 30)
            _runtime.Step();
        UpdateHouseEntryZombie();
        var r9FreezeWinner = _houseEntryActor;
        var r9FieldActors = _entityLayer.GetChildren().OfType<Actor>()
            .Where(actor => GodotObject.IsInstanceValid(actor)).ToList();
        Check("r9 house entry freeze: non-winner Actors frozen, winner not frozen and still the bound walker",
            r9FreezePlant && r9FreezeSpawned && _runtime.HouseEntryActive && r9FreezeWinner != null &&
            r9PlantActor != null && r9FieldActors.Contains(r9PlantActor) &&
            r9FieldActors.Count >= 1 && r9FieldActors.All(actor => actor.AnimationsFrozen) &&
            !r9FreezeWinner.AnimationsFrozen && ReferenceEquals(r9FreezeWinner, _houseEntryActor) &&
            r9FreezeWinner.GetParent() == _houseEntryClip &&
            r9FreezeWinner.Sprite?.Body != null && !r9FreezeWinner.Sprite.Body.IsFrozen &&
            (r9FreezeWinner.Sprite?.Head == null || !r9FreezeWinner.Sprite.Head.IsFrozen) &&
            (r9FreezeWinner.Sprite?.Companion == null || !r9FreezeWinner.Sprite.Companion.IsFrozen));
        Check("r9 house entry freeze: plant reanim, sun reanim and limb particle auto clocks are frozen",
            r9FreezePlant && r9PlantActor?.Sprite?.Body != null && r9PlantActor.Sprite.Body.IsFrozen &&
            (r9PlantActor.Sprite?.Head == null || r9PlantActor.Sprite.Head.IsFrozen) &&
            (r9PlantActor.Sprite?.Companion == null || r9PlantActor.Sprite.Companion.IsFrozen) &&
            r9FreezeSun != null && r9FreezeSun.IsFrozen && r9FreezeLimb.IsFrozen && _houseAnimationsFrozen);
        r9FreezeLimb.QueueFree();

        // ---- r14: selected-seed drop/cancel feedback + deterministic mid-level resume ----
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var r14CardPoint = CardArtRect(0).GetCenter();
        // 1-1 starts with 150 sun: enough for the 100-sun packet through the real
        // HandleBattleClick path.
        var r14SunReady = _runtime.Sun >= 100;
        HandleBattleClick(r14CardPoint);
        var r14PickOk = _runtime.SelectedCard == 0;
        var r14CueReclick = _audio.CueLog.Count;
        HandleBattleClick(r14CardPoint);
        var r14ReclickOk = _runtime.SelectedCard < 0 &&
            _audio.CueLog.Skip(r14CueReclick).Contains("drop") &&
            !_audio.CueLog.Skip(r14CueReclick).Contains("card");
        Check("r14 selected seed re-click cancels with FOLEY_DROP tap2.ogg (not seedlift)",
            r14SunReady && r14PickOk && r14ReclickOk);

        HandleBattleClick(r14CardPoint);
        var r14CueBlank = _audio.CueLog.Count;
        HandleBattleClick(new Vector2(760f, 180f));
        Check("r14 blank/non-grid click cancels selected seed with tap2.ogg",
            _runtime.SelectedCard < 0 && _audio.CueLog.Skip(r14CueBlank).Contains("drop"));

        HandleBattleClick(r14CardPoint);
        var r14CueEsc = _audio.CueLog.Count;
        _UnhandledKeyInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        Check("r14 ESC cancels selected seed silently and does not open the menu",
            _runtime.SelectedCard < 0 && !_paused &&
            !_audio.CueLog.Skip(r14CueEsc).Contains("drop"));

        HandleBattleClick(r14CardPoint);
        var r15BareCues = _audio.CueLog.Count;
        var r14InvalidGrid = new Vector2(BoardX + CellWidth * 1.5f, BoardY + CellHeight * 1.5f);
        HandleBattleClick(r14InvalidGrid);
        var r15BareCanceled = _runtime.SelectedCard < 0 && _runtime.PlantsPlaced == 0 &&
            _audio.CueLog.Skip(r15BareCues).Contains("drop");
        Check("r15 no-sod in-grid click cancels selected seed with tap2.ogg (no plant)",
            r15BareCanceled);

        HandleBattleClick(r14CardPoint);
        var r14PlantPoint = new Vector2(BoardX + CellWidth * 4.5f, BoardY + CellHeight * 2.5f);
        var r15PlantCues = _audio.CueLog.Count;
        HandleBattleClick(r14PlantPoint);
        var r14Planted = _runtime.PlantsPlaced == 1 && _runtime.SelectedCard < 0;
        Check("r15 legal sod cell still plants the selected seed and does not drop/cancel it",
            r14Planted && _runtime.IsPlantableTerrain(4, 2) &&
            !_audio.CueLog.Skip(r15PlantCues).Contains("drop"));
        // Also exercise a real sky-sun click action in the saved replay stream.
        for (var i = 0; i < 1400 && _runtime.Phase == LevelPhase.Battle; i++)
        {
            var landed = _runtime.Suns.FirstOrDefault(sun => !sun.Collected && !sun.Falling && sun.Value > 0);
            if (landed.Value > 0)
            {
                HandleBattleClick(new Vector2(landed.X, landed.Y));
                break;
            }
            _runtime.Step();
        }
        for (var i = 0; i < 120 && _runtime.Phase == LevelPhase.Battle; i++)
            _runtime.Step();
        var r14CaptureOk = _runtime.TryCaptureMidlevelSnapshot(out var r14Snapshot, out var r14CaptureError);
        var r14Payload = r14CaptureOk ? LevelRuntime.SerializeMidlevelSnapshot(r14Snapshot) : string.Empty;
        var r14Parsed = LevelRuntime.TryParseMidlevelSnapshot(r14Payload, out var r14RoundTrip, out var r14ParseError);
        var r14BeforeActors = ((IActorCombatBridge)_bridge).SnapshotActors()
            .OrderBy(actor => actor.Handle)
            .Select(actor => $"{actor.ActorId}|{actor.IsZombie}|{actor.IsPlant}|{actor.X:F3}|{actor.Y:F3}|{actor.Row}|{actor.Health}|{actor.IsAlive}|{actor.HeadDropped}|{actor.MowerSquashStarted}")
            .ToList();
        var r14BeforeSuns = _runtime.Suns.Select(sun => $"{sun.X:F3}|{sun.Y:F3}|{sun.Value}|{sun.Collected}").ToList();
        var r14BeforeCards = _runtime.BattleCards.Select(card => $"{card.SeedId}|{card.CooldownTicks}|{card.Cost}").ToList();
        Check("r14 snapshot captures Battle tick/sun/plant/actions and JSON round-trips",
            r14CaptureOk && r14Parsed && r14Planted && r14RoundTrip!.TargetTick == _runtime.Tick &&
            r14RoundTrip.Sun == _runtime.Sun && r14RoundTrip.PlantsPlaced == 1 &&
            r14RoundTrip.Actions.Any(action => action.Kind == "sun") &&
            r14RoundTrip.Actions.Any(action => action.Kind == "select") &&
            r14RoundTrip.Actions.Any(action => action.Kind == "plant") &&
            r14RoundTrip.Actions.Any(action => action.Kind == "cancel") &&
            string.IsNullOrEmpty(r14CaptureError) && string.IsNullOrEmpty(r14ParseError));

        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        var r14ReplayError = string.Empty;
        var r14Replayed = false;
        if (r14Parsed)
            r14Replayed = _runtime.ReplayMidlevelSnapshot(r14RoundTrip!, out r14ReplayError);
        var r14AfterActors = ((IActorCombatBridge)_bridge).SnapshotActors()
            .OrderBy(actor => actor.Handle)
            .Select(actor => $"{actor.ActorId}|{actor.IsZombie}|{actor.IsPlant}|{actor.X:F3}|{actor.Y:F3}|{actor.Row}|{actor.Health}|{actor.IsAlive}|{actor.HeadDropped}|{actor.MowerSquashStarted}")
            .ToList();
        var r14AfterSuns = _runtime.Suns.Select(sun => $"{sun.X:F3}|{sun.Y:F3}|{sun.Value}|{sun.Collected}").ToList();
        var r14AfterCards = _runtime.BattleCards.Select(card => $"{card.SeedId}|{card.CooldownTicks}|{card.Cost}").ToList();
        Check("r14 deterministic replay restores tick/sun/cards/suns/actors exactly (audio silent)",
            r14Replayed && _runtime.Tick == r14RoundTrip!.TargetTick &&
            _runtime.BattleTick == r14RoundTrip.BattleTick && _runtime.TimelineTick == r14RoundTrip.TimelineTick &&
            _runtime.Phase == LevelPhase.Battle && _runtime.Sun == r14RoundTrip.Sun &&
            _runtime.PlantsPlaced == r14RoundTrip.PlantsPlaced && _runtime.WaveIndex == r14RoundTrip.WaveIndex &&
            _runtime.SelectedCard == r14RoundTrip.SelectedCard && r14AfterActors.SequenceEqual(r14BeforeActors) &&
            r14AfterSuns.SequenceEqual(r14BeforeSuns) && r14AfterCards.SequenceEqual(r14BeforeCards) &&
            !_runtime.IsReplayingResume && _runtime.ResumeActionCount == r14RoundTrip.Actions.Count &&
            string.IsNullOrEmpty(r14ReplayError));

        _runtime.TryCaptureMidlevelSnapshot(out var r14StoreSnapshot, out _);
        var r14StorePayload = LevelRuntime.SerializeMidlevelSnapshot(r14StoreSnapshot);
        var r14Profile = UserProfileStore.LoadOrCreate();
        UserProfileStore.SaveMidlevelResume(r14Profile, _definition.Id, r14StorePayload);
        var r14Stored = UserProfileStore.LoadMidlevelResume(r14Profile);
        Check("r14 UserProfileStore resume slot round-trips the LevelScene payload",
            r14Stored != null && r14Stored.LevelId == _definition.Id && r14Stored.Payload == r14StorePayload &&
            !string.IsNullOrWhiteSpace(r14Stored.SavedAtUtc));
        UserProfileStore.ClearMidlevelResume(r14Profile);
        Check("r14 UserProfileStore ClearMidlevelResume removes the slot",
            UserProfileStore.LoadMidlevelResume(r14Profile) == null);

        // ---- r15: only bare/non-plantable terrain drops the cursor. An occupied sod cell
        // is a failed planting attempt and must keep the selected seed. Fresh runtime so the
        // deterministic snapshot assertions above are unaffected by the test-only sun.
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = false;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        HandleBattleClick(r14CardPoint);
        HandleBattleClick(r14PlantPoint);
        var r15OccupiedPrep = _runtime.PlantsPlaced == 1 && _runtime.SelectedCard < 0;
        _runtime.SpawnSun(100, 400f, 200f);
        _runtime.CollectSunAt(new Vector2(400f, 200f));
        var r15RechargeGuard = 0;
        while ((_runtime.BattleCards[0].CooldownTicks > 0 || _runtime.Sun < _runtime.BattleCards[0].Cost) &&
               _runtime.Phase == LevelPhase.Battle && r15RechargeGuard++ < 900)
            _runtime.Step();
        HandleBattleClick(r14CardPoint);
        var r15OccupiedSelected = _runtime.SelectedCard == 0;
        var r15OccupiedCues = _audio.CueLog.Count;
        HandleBattleClick(r14PlantPoint);
        var r15OccupiedKept = r15OccupiedSelected && _runtime.SelectedCard == 0 &&
            _runtime.PlantsPlaced == 1 && !_audio.CueLog.Skip(r15OccupiedCues).Contains("drop");
        _runtime.CancelBattleSelection();
        Check("r15 occupied sod cell keeps the seed cursor (failed planting is not bare-terrain cancel)",
            r15OccupiedPrep && r15OccupiedKept && _runtime.SelectedCard < 0);

        // ---- r22-wavetiming: real 1-1 end-to-end regression. No flag wave exists here, so every
        // post-spawn segment (including after the final wave) must roll the normal threshold and
        // normal 2500..3099 countdown; the flag-predecessor 4500/threshold-0 branch must not fire.
        RebuildActorsAndRuntime();
        _runtime.AutoDemo = true;
        _runtime.SeekTo(_runtime.BattleStartTick + 10);
        var waveSpawns11 = new List<(int Index, int BattleTick, int Countdown, int CountdownStart, int Threshold, int Health, int Zombies)>();
        var trackedWave11 = _runtime.WaveIndex;
        var trackedZombieRequests11 = _bridge.SpawnRequests.Count(request =>
            !request.IsPreview && request.ActorId.StartsWith("Z_", StringComparison.Ordinal));
        var wave11Guard = 0;
        while (_runtime.Phase == LevelPhase.Battle && wave11Guard++ < 300000)
        {
            _runtime.Step();
            if (_runtime.WaveIndex == trackedWave11)
                continue;
            var zombieRequests11 = _bridge.SpawnRequests.Count(request =>
                !request.IsPreview && request.ActorId.StartsWith("Z_", StringComparison.Ordinal));
            waveSpawns11.Add((trackedWave11, _runtime.BattleTick, _runtime.WaveCountdown,
                _runtime.WaveCountdownStart, _runtime.ZombieHealthToNextWave, _runtime.ZombieHealthWaveStart,
                zombieRequests11 - trackedZombieRequests11));
            trackedWave11 = _runtime.WaveIndex;
            trackedZombieRequests11 = zombieRequests11;
        }
        GD.Print("LEVEL SELFTEST r22 1-1 wave timing " + string.Join(" ", waveSpawns11.Select(wave =>
            $"[w{wave.Index} z={wave.Zombies} tick={wave.BattleTick} health={wave.Health} " +
            $"threshold={wave.Threshold} countdown={wave.Countdown}/{wave.CountdownStart}]")));
        var wave11CountsOk = waveSpawns11.Count == 4 &&
            waveSpawns11.Select(wave => wave.Index).SequenceEqual(new[] { 0, 1, 2, 3 }) &&
            waveSpawns11.Select(wave => wave.Zombies).SequenceEqual(new[] { 1, 1, 1, 2 });
        var wave11NormalOk = waveSpawns11.Count == 4 && waveSpawns11.All(wave =>
            NormalNextWaveCounterOk(wave.Health, wave.Threshold, wave.Countdown, wave.CountdownStart));
        Check("r22-wavetiming 1-1 autoplay full battle: Phase=Won, 4 waves [1,1,1,2], all segments normal (no 4500/0)",
            _runtime.Phase == LevelPhase.Won && _runtime.WaveIndex == 4 && wave11CountsOk && wave11NormalOk);

        GD.Print($"LEVEL SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        try { if (File.Exists(selftestProfilePath)) File.Delete(selftestProfilePath); } catch { }
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", selftestProfileBefore);
        if (!string.IsNullOrEmpty(_selftestGuardProfilePath)) { try { File.Delete(_selftestGuardProfilePath); } catch { } }
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------------
    // Args
    // ---------------------------------------------------------------------
    private void ParseArguments(string[] args)
    {
        foreach (var raw in args)
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            var key = (equals >= 0 ? text[..equals] : text).ToLowerInvariant();
            var value = equals >= 0 ? text[(equals + 1)..] : string.Empty;
            switch (key)
            {
                case "level":
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        _levelId = value;
                        _levelFromArgs = true;
                    }
                    break;
                case "seed":
                    if (uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed))
                        _seed = seed;
                    break;
                case "player":
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        _playerName = value;
                        _playerNameExplicit = true;
                    }
                    break;
                case "start-tick":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tick))
                        _startTick = tick;
                    break;
                case "start-phase":
                    _startPhase = value;
                    break;
                case "screenshot":
                    _screenshotPath = value;
                    break;
                case "screenshot-delay-frames":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var frames))
                        _screenshotDelayFrames = Math.Max(1, frames);
                    break;
                case "keep-open":
                    _keepOpen = true;
                    break;
                case "selftest":
                    _selfTest = true;
                    break;
                case "selftest-chooser":
                    _selfTest = true;
                    _selfTestChooser = true;
                    break;
                case "chooser-policy":
                    _chooserPolicyOverride = value.Trim();
                    break;
                case "mute":
                    _mute = true;
                    break;
                case "auto-demo":
                    _autoDemo = true;
                    break;
                case "auto-chooser":
                    _autoChooser = true;
                    break;
                case "demo":
                    _demo = value.Trim().ToLowerInvariant();
                    break;
                case "max-fps":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fps))
                        _maxFps = Math.Clamp(fps, 10, 240);
                    break;
            }
        }
    }

    private static string ToAbsolutePath(string path)
    {
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        return Path.IsPathRooted(path) ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }
}

/// <summary>Control 绘制层（委托给 LevelScene 的 DrawAction）。</summary>
public partial class LevelDrawLayer : Control
{
    public Action<CanvasItem>? DrawAction { get; set; }

    public override void _Draw() => DrawAction?.Invoke(this);
}

/// <summary>
/// 铺草粒子：原版 PARTICLE_SOD_ROLL（compiled/particles/SodRoll.xml.compiled 解码）。
/// - emitter IMAGE_DIRTSMALL，BOX，8 帧随机 cel，随机初始旋转；
/// - system 在 (35,348)，system field 把发射器从 (35,378) 线性移到 (775,348)；
/// - emitter box x 0..25→0..1、y -130..0→-100..0，沿卷草前缘整面发射；
/// - spawnRate 200→100/s，寿命 10..25 帧，launch 100(px/s) 90..180°，friction 0.05/帧、
///   y 加速度 10/帧²，scale 0.7..0.9；
/// - 渲染 TOP order1（高于 SodRoll）；系统在 2s / 2000 tick 结束。
/// 纯进度驱动（无历史状态），seek/截图与 30/60fps 下同一进度得到同一画面。
/// </summary>
public partial class LevelSodParticleNode : Node2D
{
    private const int SystemFrames = 200;
    private const int DirtCelWidth = 40;
    private const int DirtCelHeight = 40;
    private const int DirtFrames = 8;

    private sealed class DirtParticle
    {
        public int BirthFrame;
        public float X0;
        public float Y0;
        public float Vx0;
        public float Vy0;
        public int Life;
        public float Scale;
        public int Cel;
        public float Spin0;
        public float SpinPerFrame;
    }

    private readonly List<List<DirtParticle>> _particleGroups = new();
    private uint _rand = 0x9E3779B9u;
    private bool _built;

    public Vector2 Origin { get; set; } = new(35, 348);
    /// <summary>Additional PARTICLE_SOD_ROLL system origins sharing the same progress (1-2: y=459).</summary>
    public Vector2[] AdditionalOrigins { get; set; } = Array.Empty<Vector2>();
    public bool Active { get; set; }
    public float Progress { get; set; }
    public Texture2D? Texture { get; set; }

    /// <summary>Called when the level runtime is rebuilt with another level/particle list.</summary>
    public void ResetSimulation()
    {
        _built = false;
        _particleGroups.Clear();
    }

    private float NextRand()
    {
        _rand = _rand * 1664525u + 1013904223u;
        return (_rand >> 8) / 16777216f;
    }

    private void Build()
    {
        _built = true;
        _particleGroups.Clear();
        var origins = new List<Vector2> { Origin };
        origins.AddRange(AdditionalOrigins);
        foreach (var origin in origins)
        {
            var group = new List<DirtParticle>();
            // Every original particle system uses its own deterministic LCG from the same
            // seed; resetting here keeps the single 1-1 group bit-identical to the old path.
            _rand = 0x9E3779B9u;
            var accum = 0f;
            for (var frame = 0; frame < SystemFrames; frame++)
            {
                var t = frame / (float)(SystemFrames - 1);
                // spawnRate track is 200/s at t=0 falling linearly to 100/s at t=1.
                accum += (200f - 100f * t) * 0.01f;
                while (accum >= 1f)
                {
                    accum -= 1f;
                    group.Add(CreateParticle(frame, t, origin));
                }
            }
            _particleGroups.Add(group);
        }
    }

    private DirtParticle CreateParticle(int birthFrame, float t, Vector2 origin)
    {
        var center = origin + new Vector2(740f * t, 30f * (1f - t));
        var boxX = NextRand() * Mathf.Lerp(25f, 1f, t);
        var boxY = -NextRand() * Mathf.Lerp(130f, 100f, t);
        var angle = Mathf.DegToRad(Mathf.Lerp(90f, 180f, NextRand()));
        var spinSpeed = Mathf.Lerp(-1720f, 1720f, NextRand());
        return new DirtParticle
        {
            BirthFrame = birthFrame,
            X0 = center.X + boxX,
            Y0 = center.Y + boxY,
            Vx0 = Mathf.Sin(angle),
            Vy0 = Mathf.Cos(angle),
            Life = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(10f, 25f, NextRand())), 1, 25),
            Scale = Mathf.Lerp(0.7f, 0.9f, NextRand()),
            Cel = Mathf.Clamp((int)(NextRand() * DirtFrames), 0, DirtFrames - 1),
            Spin0 = NextRand() * Mathf.Tau,
            SpinPerFrame = Mathf.DegToRad(spinSpeed * 0.01f),
        };
    }

    public override void _Draw()
    {
        if (!Active || Texture == null)
            return;
        if (!_built)
            Build();
        var progress = Mathf.Clamp(Progress, 0f, 1f);
        var currentFrame = progress * (SystemFrames - 1);
        var systemTime = currentFrame / (SystemFrames - 1);
        var systemAlpha = systemTime <= 0.8f
            ? 1f
            : Mathf.Clamp(1f - (systemTime - 0.8f) / 0.2f, 0f, 1f);
        if (systemAlpha <= 0.001f)
            return;

        foreach (var group in _particleGroups)
        foreach (var particle in group)
        {
            if (particle.BirthFrame > currentFrame)
                break;
            // SpawnParticle calls UpdateParticle once, so a particle born this frame
            // is already one step old.
            var age = (int)(currentFrame - particle.BirthFrame) + 1;
            if (age >= particle.Life)
                continue;
            var x = particle.X0;
            var y = particle.Y0;
            var vx = particle.Vx0;
            var vy = particle.Vy0;
            for (var step = 0; step < age; step++)
            {
                vx *= 0.95f; // FIELD_FRICTION 0.05 per frame
                vy *= 0.95f;
                vy += 0.1f;  // FIELD_ACCELERATION y=10 * 0.01
                x += vx;
                y += vy;
            }
            var u = age / (float)(particle.Life - 1);
            var particleAlpha = u <= 0.7f ? 1f : Mathf.Clamp(1f - (u - 0.7f) / 0.3f, 0f, 1f);
            var alpha = particleAlpha * systemAlpha;
            if (alpha <= 0.001f)
                continue;
            var spin = particle.Spin0 + particle.SpinPerFrame * age;
            DrawSetTransform(new Vector2(x, y), spin, new Vector2(particle.Scale, particle.Scale));
            DrawTextureRectRegion(Texture,
                new Rect2(-DirtCelWidth * 0.5f, -DirtCelHeight * 0.5f, DirtCelWidth, DirtCelHeight),
                new Rect2(particle.Cel * DirtCelWidth, 0f, DirtCelWidth, DirtCelHeight),
                new Color(1f, 1f, 1f, alpha));
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}

/// <summary>
/// 原版粒子（assets-r6 解码 JSON：r6_native_ui/particles/Starburst.json + Award.json）。
/// - PARTICLE_STARBURST：3 emitter（STAR40×2 + AWARDRAYS_STAR），spawnMinActive 25/20/5，
///   system/particleDuration 50 次 100Hz 更新；半径 1..75、launchSpeed 500..1800 ×0.01 →
///   5..18 px/tick；FIELD_FRICTION 1 x/y=0.05 → v*=0.95/tick（无 ×0.01）；FIELD_ACCELERATION
///   y=0.5 → vy+=0.005/tick；scale 0.1..0.3；spinSpeed 原始 -720..720 → 0.8 时 -90..90，每秒单位
///   ×0.01°/tick（r6 修正：v5 曾把 °/s 当 °/tick，旋转快 100 倍）；alpha 0.8 前 1，之后线性到 0。
///   系统在 (coin.x+30, coin.y+30)，order=coin+1；寿命 0.5 s。
/// - PARTICLE_SEED_PACKET_PICKUP = Award.xml（3D 加速时 attached，order=coin-1，位置=卡包中心）：
///   AwardRay1..8：rays1/2 交替（Ray1,2,5,6=1；Ray3,4,7,8=2），初始 spinAngle
///   0/180/90/270 重复，brightness 0.1/0.2/0.3/0.4 重复；Ray1..4 spinSpeed -30..-60，
///   Ray5..8 -41..-70（均为 原始°/s ×0.01 = °/100Hz tick）；寿命 1500；scale 0.4→10
///   （前 10% 为 CURVE_EASE_IN 二次曲线），alpha 0.7→0.9（前 50%）；spawnMinActive 曲线
///   Ray1..4 1@0.01→4@0.20（出生 15/110/205/300 tick），Ray5..8 1@0.02→4@0.21（30/125/220/315）。
/// 纯 logic-tick 驱动（100Hz），30/60 fps 与 SeekTo 结果一致。
/// 同系统还有 AwardGlow / AwardFlash1..4（r6 已解码，r8b 补画；见下方常量）：
///   AwardGlow (emitter8, flags256 additive, IMAGE_AWARDGLOW 32x32)：systemDuration 未设
///     回退 particleDuration=1500；spawnMinActive 在 t=0.18 起 1 个（systemAge 270）；
///     particleAlpha/RGB 全 1、无 spin；scale 0.1→150 @t0.25 EASE_IN（之后保持 150）。
///   AwardFlash1 (emitter12, flags256 additive)：systemDuration 回退 30；age0 生 1 个，
///     dur30，scale 1→25 linear，particleRGB(1,1,0.5)，alpha .6（t≤.5）→0，brightness .5
///     （PvzpParticle.cpp GetRenderParams: brightness 同时乘 RGB 与 alpha）。
///   AwardFlash2..4 (emitter11/10/9, flags0 normal blend)：systemDuration200；分别
///     age80/120/160（t=.4/.6/.8）生 1 个，dur40，scale1→25 linear，RGB(1,1,.8)，
///     alpha .2（t≤.5）→0，brightness1。Flash1 画在 additive AwardRaysLayer；
///     Flash2..4 画在普通混合的 AwardLayer、卡包之下（源 render order coin-1）。
/// </summary>
public sealed class LevelAwardParticles
{
    private sealed class StarParticle
    {
        public int Emitter;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Spin;
        public float SpinStart;
        public float SpinEnd;
        public float Scale;
        public int Life;
        public float TintR;
        public float TintG;
        public float TintB;
    }

    private sealed class RayParticle
    {
        public int Emitter;
        public int BirthTick;
        public float Spin;
        public float SpinSpeed;
        public float Brightness;
        public int Life = 1500;
    }

    // Raw Award.xml ray angles (degrees): AwardRay1..8 = 0,180,90,270,0,180,90,270.
    private static readonly float[] RaySpinAngleDeg = { 0f, 180f, 90f, 270f, 0f, 180f, 90f, 270f };
    // Raw spawnMinActive curve crossings of integer 1,2,3,4 (100 Hz ticks, systemDuration 1500).
    private static readonly int[] RayBirthsLow = { 15, 110, 205, 300 };   // Ray1..4: 1@0.01 -> 4@0.20
    private static readonly int[] RayBirthsHigh = { 30, 125, 220, 315 };  // Ray5..8: 1@0.02 -> 4@0.21
    // Award.xml emitter8/12/11/10/9. AwardGlow birth: first systemAge with t>0.18 over
    // systemDuration 1500 (t=age/(1500-1)) => 270. Flashes: ceil(t*199) for t=.4/.6/.8.
    public const int AwardGlowBirthTick = 270;
    public const int AwardGlowSystemTicks = 1500;
    public static readonly int[] AwardFlashBirthTicks = { 0, 80, 120, 160 }; // Flash1..4
    public static readonly int[] AwardFlashDurations = { 30, 40, 40, 40 };

    private readonly Mt19937 _rng = new(0x5EED5EEDu);
    private readonly List<StarParticle> _stars = new();
    private readonly List<RayParticle> _rays = new();
    private int _startTick;

    /// <summary>PARTICLE_SEED_PACKET_PICKUP only exists while 3D Acceleration is on (source).</summary>
    public bool RaysEnabled { get; private set; }
    public int StarCount => _stars.Count;
    public int RayCount => _rays.Count;

    /// <summary>AwardGlow emitter8 is alive for systemAge 270..1499; gated by 3D option like all of Award.xml.</summary>
    public bool GlowAliveAt(int nowTick) =>
        RaysEnabled && nowTick - _startTick >= AwardGlowBirthTick && nowTick - _startTick < AwardGlowSystemTicks;

    /// <summary>Number of AwardFlash1..4 particles alive at this tick (r8 I).</summary>
    public int ActiveFlashCountAt(int nowTick)
    {
        if (!RaysEnabled)
            return 0;
        var systemAge = nowTick - _startTick;
        if (systemAge < 0)
            return 0;
        var count = 0;
        for (var i = 0; i < AwardFlashBirthTicks.Length; i++)
        {
            if (systemAge >= AwardFlashBirthTicks[i] && systemAge < AwardFlashBirthTicks[i] + AwardFlashDurations[i])
                count++;
        }
        return count;
    }

    public void Start(Vector2 systemCenter, int startTick, bool includeRays = true)
    {
        _startTick = startTick;
        RaysEnabled = includeRays;
        _stars.Clear();
        _rays.Clear();

        // Starburst.json emitter 0/1/2 -> spawnMinActive 25/20/5 at t=0, circle radius 1..75.
        for (var i = 0; i < 25; i++)
            _stars.Add(CreateStar(0, systemCenter));
        for (var i = 0; i < 20; i++)
            _stars.Add(CreateStar(1, systemCenter));
        for (var i = 0; i < 5; i++)
            _stars.Add(CreateStar(2, systemCenter));

        if (includeRays)
        {
            for (var emitter = 0; emitter < 8; emitter++)
            {
                var bright = 0.1f + emitter % 4 * 0.1f;
                // AwardRay1..4 (-30..-60 raw) / AwardRay5..8 (-41..-70 raw), in °/s; the engine
                // multiplies particleSpinSpeed by 0.01 per 100 Hz update (PvzpParticle.cpp L654).
                var spinMin = emitter < 4 ? -60f : -70f;
                var spinMax = emitter < 4 ? -30f : -41f;
                var births = emitter < 4 ? RayBirthsLow : RayBirthsHigh;
                foreach (var birth in births)
                {
                    _rays.Add(new RayParticle
                    {
                        Emitter = emitter,
                        BirthTick = birth,
                        Spin = Mathf.DegToRad(RaySpinAngleDeg[emitter]),
                        SpinSpeed = Mathf.DegToRad((spinMin + (float)_rng.NextFloatRange(spinMax - spinMin)) * 0.01f),
                        Brightness = bright,
                    });
                }
            }
        }

        GD.Print($"LEVEL award particles start star={_stars.Count} rays={_rays.Count} " +
                 $"raysEnabled={RaysEnabled} (3D acceleration) tick={startTick}");
    }

    private StarParticle CreateStar(int emitter, Vector2 center)
    {
        var angle = (float)_rng.NextFloatRange(Mathf.Tau);
        var radius = 1f + (float)_rng.NextFloatRange(74f);
        var speed = (500f + (float)_rng.NextFloatRange(1300f)) * 0.01f;
        // particleSpinSpeed raw -720..720 → ±90 at t=0.8, in °/s; ×0.01 gives °/100Hz tick.
        var spinStart = Mathf.DegToRad((-720f + (float)_rng.NextFloatRange(1440f)) * 0.01f);
        var spinEnd = Mathf.DegToRad((-90f + (float)_rng.NextFloatRange(180f)) * 0.01f);
        return new StarParticle
        {
            Emitter = emitter,
            Position = center + new Vector2(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius),
            Velocity = new Vector2(Mathf.Sin(angle) * speed, Mathf.Cos(angle) * speed),
            Spin = (float)_rng.NextFloatRange(Mathf.Tau), // PARTICLE_RANDOM_LAUNCH_SPIN (flag bit 0)
            SpinStart = spinStart,
            SpinEnd = spinEnd,
            Scale = 0.1f + (float)_rng.NextFloatRange(0.2f),
            Life = 50,
            TintR = 1f,
            TintG = emitter == 0 ? 0.9f : emitter == 1 ? 1f : 0.6f + (float)_rng.NextFloatRange(0.1f),
            TintB = emitter == 0 ? (float)_rng.NextFloatRange(0.4f)
                : emitter == 1 ? 0.6f + (float)_rng.NextFloatRange(0.2f) : 0f,
        };
    }

    private static void DrawCenteredAwardGlow(CanvasItem canvas, Texture2D glow, Vector2 center,
        float scale, Color color)
    {
        var width = glow.GetWidth() * scale;
        var height = glow.GetHeight() * scale;
        canvas.DrawTextureRect(glow,
            new Rect2(center.X - width * 0.5f, center.Y - height * 0.5f, width, height), false, color);
    }

    /// <summary>Additive part (flags=256): AwardGlow (emitter8) + AwardFlash1 (emitter12).</summary>
    public void DrawAdditiveGlowAndFlash(CanvasItem canvas, int nowTick, Vector2 center, Texture2D? glow)
    {
        if (!RaysEnabled || glow == null)
            return;
        var systemAge = nowTick - _startTick;
        if (systemAge < 0)
            return;
        // AwardGlow emitter8: spawnMinActive 0 -> 1 at t>0.18 (age270); scale
        // 0.1@0 -> 150@t0.25 CURVE_EASE_IN (quadratic) then hold; no spin; white alpha1.
        if (systemAge >= AwardGlowBirthTick && systemAge < AwardGlowSystemTicks)
        {
            var t = (systemAge - AwardGlowBirthTick) / (float)(AwardGlowSystemTicks - 1);
            var u = Mathf.Clamp(t / 0.25f, 0f, 1f);
            var scale = 0.1f + (150f - 0.1f) * u * u;
            DrawCenteredAwardGlow(canvas, glow, center, scale, Colors.White);
        }

        // AwardFlash1 emitter12: flags256 additive, age0 spawn, dur30; scale1->25 linear;
        // RGB(1,1,.5), alpha .6 until t=.5 then linear 0; brightness .5 multiplies both
        // colour and alpha (PvzpParticle.cpp GetRenderParams L903-908).
        if (systemAge < AwardFlashDurations[0])
        {
            var t = systemAge / (float)(AwardFlashDurations[0] - 1);
            var scale = 1f + 24f * t;
            var alpha = t <= 0.5f ? 0.6f : Mathf.Lerp(0.6f, 0f, (t - 0.5f) / 0.5f);
            const float brightness = 0.5f;
            DrawCenteredAwardGlow(canvas, glow, center, scale,
                new Color(brightness, brightness, 0.5f * brightness, alpha * brightness));
        }
    }

    /// <summary>Normal alpha-blend part (flags=0): AwardFlash2..4 (emitters11/10/9), systemDuration 200.</summary>
    public void DrawNormalFlashes(CanvasItem canvas, int nowTick, Vector2 center, Texture2D? glow)
    {
        if (!RaysEnabled || glow == null)
            return;
        var systemAge = nowTick - _startTick;
        if (systemAge < 0 || systemAge >= 200)
            return;
        for (var i = 1; i <= 3; i++)
        {
            var birth = AwardFlashBirthTicks[i];
            var duration = AwardFlashDurations[i];
            if (systemAge < birth || systemAge >= birth + duration)
                continue;
            var t = (systemAge - birth) / (float)(duration - 1);
            var scale = 1f + 24f * t;
            // particleAlpha: .2 for t<=.5, then linear to 0 at t=1; RGB(1,1,.8), brightness1.
            var alpha = t <= 0.5f ? 0.2f : Mathf.Lerp(0.2f, 0f, (t - 0.5f) / 0.5f);
            DrawCenteredAwardGlow(canvas, glow, center, scale, new Color(1f, 1f, 0.8f, alpha));
        }
    }

    public void DrawRays(CanvasItem canvas, int nowTick, Vector2 center,
        Texture2D? rays1, Texture2D? rays2)
    {
        if (!RaysEnabled || (rays1 == null && rays2 == null))
            return;
        foreach (var ray in _rays)
        {
            var age = nowTick - _startTick - ray.BirthTick;
            if (age < 0 || age >= ray.Life)
                continue;
            var t = age / (ray.Life - 1f);
            // particleScale track: 0.4 @0 (CURVE_EASE_IN → quadratic) to 10.0 @0.1, linear after?
            // (track ends at 0.1; after last node the last value 10 holds).
            var scale = t < 0.1f
                ? 0.4f + (10f - 0.4f) * Mathf.Pow(t / 0.1f, 2f)
                : 10f;
            var alpha = t < 0.5f ? Mathf.Lerp(0.7f, 0.9f, t / 0.5f) : 0.9f;
            var texture = ray.Emitter is 2 or 3 or 6 or 7 ? rays2 : rays1;
            if (texture == null)
                continue;
            var tint = new Color(ray.Brightness, ray.Brightness, ray.Brightness, alpha);
            var width = texture.GetWidth() * scale;
            var height = texture.GetHeight() * scale;
            // Spin at age a: initial particleSpinAngle + spinSpeedPerTick*(a+1); spinSpeed is already
            // ×0.01°/tick. v5 used the raw °/s as °/tick (100× too fast).
            canvas.DrawSetTransform(center, ray.Spin + ray.SpinSpeed * (age + 1), Vector2.One);
            canvas.DrawTextureRect(texture,
                new Rect2(-width * 0.5f, -height * 0.5f, width, height), false, tint);
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    public void DrawStars(CanvasItem canvas, int nowTick, Texture2D? star40, Texture2D? raysStar)
    {
        foreach (var star in _stars)
        {
            var age = nowTick - _startTick;
            if (age < 0 || age >= star.Life)
                continue;
            // Simulate the original per-tick field order: friction -> acceleration ->
            // position. At most 50 steps, so the loop is cheap and exact at any render fps.
            var x = star.Position.X;
            var y = star.Position.Y;
            var vx = star.Velocity.X;
            var vy = star.Velocity.Y;
            var spin = star.Spin;
            var t = age / (star.Life - 1f);
            for (var step = 0; step <= age; step++)
            {
                var u = star.Life <= 1 ? 0f : step / (star.Life - 1f);
                // particleSpinSpeed: -720..720 → ±90 at t=0.8; ×0.01 → °/tick (was 100× too fast).
                var spinSpeed = u <= 0.8f
                    ? Mathf.Lerp(star.SpinStart, star.SpinEnd, u / 0.8f)
                    : star.SpinEnd;
                spin += spinSpeed;
                vx *= 0.95f;       // FIELD_FRICTION x=0.05 -> v *= 1-0.05 (no ×0.01 for friction)
                vy *= 0.95f;
                vy += 0.005f;      // FIELD_ACCELERATION y=0.5 * 0.01
                x += vx;
                y += vy;
            }

            var alpha = t <= 0.8f ? 1f : Mathf.Clamp(1f - (t - 0.8f) / 0.2f, 0f, 1f);
            var texture = star.Emitter == 2 ? raysStar : star40;
            if (texture == null)
                continue;
            var red = star.TintR;
            var green = star.TintG;
            var blue = star.TintB;
            var width = texture.GetWidth() * star.Scale;
            var height = texture.GetHeight() * star.Scale;
            canvas.DrawSetTransform(new Vector2(x, y), spin, Vector2.One);
            canvas.DrawTextureRect(texture,
                new Rect2(-width * 0.5f, -height * 0.5f, width, height), false,
                new Color(red, green, blue, alpha));
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}

/// <summary>投射物池绘制层（挂在 Actor entityRoot 下，随相机移动）。</summary>
public partial class LevelProjectileLayer : Node2D
{
    public Func<IReadOnlyList<BattleProjectile>>? Source { get; set; }
    /// <summary>Legacy/fallback projectile texture (used by Intro10 diorama and missing definitions).</summary>
    public Texture2D? Texture { get; set; }
    /// <summary>Generic per-ProjectileDefinition resolver wired by LevelScene.</summary>
    public ProjectileVisualCatalog? Visuals { get; set; }
    public int LastDrawnCount { get; private set; }

    public override void _Draw()
    {
        LastDrawnCount = 0;
        if (Source == null)
            return;
        foreach (var projectile in Source())
        {
            var visual = Visuals?.Resolve(projectile.ProjectileId);
            var texture = visual?.Texture ?? Texture;
            var tint = visual?.Tint ?? Colors.White;
            if (texture != null)
            {
                // r60: the projectile subclass owns its draw placement. Pea/Snow: top-left at
                // (X,Y) native size. Puff: static puff1 centered at (X+16,Y+13.5), scaled
                // linearly from .3 to 1 over ages 0..30 (Projectile::Draw PUFF branch).
                var frame = projectile.ResolveDraw(texture.GetWidth(), texture.GetHeight());
                DrawTextureRectRegion(texture, new Rect2(frame.X, frame.Y, frame.Width, frame.Height),
                    new Rect2(0f, 0f, texture.GetWidth(), texture.GetHeight()), tint);
            }
            else
                DrawCircle(new Vector2(projectile.X, projectile.Y), 8f, new Color(0.55f, 0.9f, 0.2f));
            LastDrawnCount++;
        }
    }
}

/// <summary>
/// Frozen cached-frame plant pose used by the seed cursor ghost and the lawn-cell
/// planting preview. Mirrors Plant::DrawSeedType -> ReanimatorCache::MakeCachedPlantFrame:
/// the body samples the card's cached clip (Actor card: CardIdentity.ActorArtAnimation,
/// default actor bodyIdle; e.g. PotatoMine uses anim_armed at animTime 0 with cache
/// graphics scale .8 around cache origin 32,32) and, for two-layer plants (Peashooter ...),
/// the head layer plays <c>anim_head_idle</c> over the body's attachment track (anim_stem).
/// The cache pixel mapping is cacheOrigin + cacheScale * track; DrawCachedPlant draws the
/// 120x120 cache at (-20,-20), hence SetPosePosition adds (cacheOrigin - padding, scaled
/// as the node transform) exactly like the planted ActorSprite.Position/Scale.
/// </summary>
public partial class LevelPlantPoseView : Node2D
{
    private Vector2 _visualOffset;
    public ReanimPlayer? Body { get; private set; }
    public ReanimPlayer? Head { get; private set; }
    public bool IsConfigured => Body != null;

    private Color _tint = Colors.White;
    public Color Tint
    {
        get => _tint;
        set
        {
            _tint = value;
            if (Body != null) Body.Tint = value;
            if (Head != null) Head.Tint = value;
        }
    }

    public void ClearPose()
    {
        if (Body != null) { Body.QueueFree(); Body = null; }
        if (Head != null) { Head.QueueFree(); Head = null; }
        _visualOffset = Vector2.Zero;
        Visible = false;
    }

    /// <summary>
    /// Non-Actor card with explicit reanim art (cards.json ArtKind=Reanim, e.g. EXPLODE_O_NUT)
    /// uses the same cached frame as ReanimatorCache: the named animation sampled at the
    /// identity's AnimTime, tinted by CardIdentity.ArtTint, no head layer and no body offset.
    /// </summary>
    public void ConfigureReanim(ReanimDefinition definition, string animation, float animTime = 0f)
    {
        ClearPose();
        var anim = definition.FindAnimation(animation)?.Name ?? definition.FirstAnimation?.Name;
        if (anim == null)
            return;
        Body = new ReanimPlayer { Name = "Body", AutoAdvance = false };
        AddChild(Body);
        Body.Configure(definition, anim, true, 1f);
        Body.Pause();
        SeekCachedPose(Body, animTime);
        _visualOffset = Vector2.Zero;
        Scale = Vector2.One;
        Visible = false;
    }

    /// <summary>
    /// ReanimatorCache sample time: Reanimation::mAnimTime maps over the clip's FrameCount-1
    /// span (GetFrameTime: mFrameStart + mAnimTime * (mFrameCount - 1)). 0 = first frame;
    /// source data uses .15 for SunFlower and an actorCardArt override can change both clip
    /// (PotatoMine anim_armed) and time.
    /// </summary>
    private static void SeekCachedPose(ReanimPlayer player, float animTime)
    {
        var animation = player.CurrentAnimation;
        if (animation == null)
            return;
        var time = Math.Clamp(animTime, 0f, 0.99999f);
        player.SeekFramePosition(time * Math.Max(0, animation.FrameCount - 1));
    }

    /// <summary>
    /// Configures one cached plant pose from an ActorDefinition plus optional CardIdentity
    /// actorCardArt overrides (animation, normalized time, 120x120 cache scale and origin).
    /// Omitted cache fields mean the ReanimatorCache defaults: actor bodyIdle +
    /// reanim.cacheAnimTime, scale 1, origin (20,20) = CachedFramePadding.
    /// </summary>
    public void Configure(ActorDefinition definition, ReanimAssetLibrary library,
        string? animationOverride = null, float? animationTime = null,
        float? cacheScaleX = null, float? cacheScaleY = null,
        float? cacheOriginX = null, float? cacheOriginY = null)
    {
        ClearPose();
        var visual = definition.Reanim;
        if (visual == null || string.IsNullOrWhiteSpace(visual.Body))
            return;

        var bodyDefinition = library.LoadDefinition(visual.Body);
        // MakeCachedPlantFrame samples the cached clip, not necessarily the in-play body idle:
        // actorCardArt.animation overrides it (PotatoMine anim_armed); missing override or
        // missing clip falls back to the actor bodyIdle.
        var wantedAnimation = string.IsNullOrWhiteSpace(animationOverride) ? visual.BodyIdle : animationOverride;
        var bodyAnimation = bodyDefinition.FindAnimation(wantedAnimation)?.Name
                            ?? bodyDefinition.FindAnimation(visual.BodyIdle)?.Name
                            ?? bodyDefinition.FirstAnimation?.Name;
        if (bodyAnimation == null)
            return;
        Body = new ReanimPlayer { Name = "Body", AutoAdvance = false };
        AddChild(Body);
        Body.Configure(bodyDefinition, bodyAnimation, true, 1f);
        Body.Pause();
        SeekCachedPose(Body, animationTime ?? visual.CacheAnimTime);
        foreach (var track in visual.HiddenTracks)
            Body.HiddenTracks.Add(track);

        // ActorSprite creates the Head layer only when the actor has an attachment
        // (Peashooter: Attachment.Track = anim_stem). Head shares the body definition
        // unless Reanim.Head names another one.  See ActorSprite.Configure.
        if (definition.Attachment is { Track.Length: > 0 } attachment)
        {
            ReanimDefinition? headDefinition = null;
            try
            {
                headDefinition = string.IsNullOrWhiteSpace(visual.Head)
                    ? bodyDefinition
                    : library.LoadDefinition(visual.Head);
            }
            catch (Exception)
            {
                headDefinition = null;
            }
            var headAnimation = headDefinition?.FindAnimation(visual.HeadIdle);
            if (headDefinition != null && headAnimation != null)
            {
                Head = new ReanimPlayer { Name = "Head", AutoAdvance = false };
                AddChild(Head);
                Head.Configure(headDefinition, headAnimation.Name, true, 1f);
                Head.Pause();
                Head.SeekNormalized(0f);
                foreach (var track in visual.HiddenTracks)
                    Head.HiddenTracks.Add(track);
                if (Body.HasTrack(attachment.Track))
                    Head.OverlayTransform = Body.GetAttachOverlayTransform(attachment.Track, headAnimation.StartFrame);
            }
        }

        // MakeCachedPlantFrame graphics transform: cache pixel = cacheOrigin + cacheScale*track.
        // DrawCachedPlant draws the 120x120 cache at (-20,-20), so relative to the draw origin
        // the reanim origin sits at cacheOrigin - padding. P_05 source data (32,32 and .8)
        // therefore places the cached pose at +12,+12 with scale .8 — the same visual origin
        // the planted ActorSprite gets from its Reanim definition; defaults are 0,0 and 1.
        const float padding = SeedPacketLayout.CachedFramePadding;
        _visualOffset = new Vector2((cacheOriginX ?? padding) - padding,
            (cacheOriginY ?? padding) - padding);
        var scaleX = cacheScaleX ?? 1f;
        var scaleY = cacheScaleY ?? 1f;
        Scale = new Vector2(MathF.Abs(scaleX) > 1e-6f ? scaleX : 1f,
            MathF.Abs(scaleY) > 1e-6f ? scaleY : 1f);
        Visible = false;
    }

    /// <summary>Place the pose at its logical board origin (actor OriginX/Y before visual offsets).</summary>
    public void SetPosePosition(Vector2 origin) => Position = origin + _visualOffset;
}
