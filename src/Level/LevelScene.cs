using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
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
    // R163 Zombie::SetupDrawZombieWon (Zombie.cpp 9343-9370) clips by background type:
    // day/night x < -123; pool/fog x < -172; roof/boss x < -220 AND y >= 187 (height 187).
    // The single r7 Control at -123 was only the day/night branch.  It cut the roof chimney
    // winner's left half at -123 and hid every pool/fog door pixel left of -123 (the pool
    // door art sits at -172/-171, the fog door art at -173/-172).
    private const float HouseEntryClipPoolLeftX = -172f;
    private const float HouseEntryClipRoofLeftX = -220f;
    private const float HouseEntryClipRoofHeight = 187f;

    /// <summary>R163: Zombie::SetupDrawZombieWon's per-background g->ClipRect, expressed as the
    /// reparented winner's Control rect in content coordinates.  Source calls ClipRect after
    /// Zombie::BeginDraw translated by (+mX,+mY), so (-123/-172/-220 - mX, -mY) resolves to
    /// these fixed board-local thresholds; the EntityRoot board shift/camera moves the clip
    /// with the board exactly like the previous -123 Control.</summary>
    private static (float Left, float Width, float Height) HouseEntryClipFor(TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Pool or TerrainKind.Fog => (HouseEntryClipPoolLeftX, ReferenceWidth, ReferenceHeight),
            TerrainKind.Roof => (HouseEntryClipRoofLeftX, ReferenceWidth, HouseEntryClipRoofHeight),
            _ => (HouseEntryClipLeftX, ReferenceWidth, ReferenceHeight),
        };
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
    // r106: the three 209x46 stone buttons (Restart Level / Main Menu / More Settings)
    // are stacked immediately below the unchanged four options rows and above the original
    // Back-To-Game slab (top 432). Only their vertical pitch is tightened (39 vs 43) so the
    // new same-size More Settings button fits without overlapping rows or the footer.
    // VIEW_ALMANAC (107,241,209,46) is only shown after adventure completion or
    // level>=15, so 1-1/1-2 correctly have no almanac slot (en_05/cn_12 match).
    private static readonly Rect2 PauseRestartRect = new(295, 303, 209, 46);
    private static readonly Rect2 PauseMainMenuRect = new(295, 342, 209, 46);
    private static readonly Rect2 PauseMoreSettingsRect = new(295, 381, 209, 46);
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
    // R162: AwardScreen mMenuButton (AwardScreen.cpp 162-177): GameButton 111x26 at (677,16).
    private static readonly Rect2 AwardMenuRect = new(677, 16, 111, 26);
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
    // r139: level-scoped health readout (default OFF; reset on rebuild / new scene / leave).
    private HealthOverlayStyle? _healthOverlayStyle;
    private bool _plantHealthDisplayEnabled;
    private bool _zombieHealthDisplayEnabled;
    public bool PlantHealthDisplayEnabled => _plantHealthDisplayEnabled;
    public bool ZombieHealthDisplayEnabled => _zombieHealthDisplayEnabled;

    private LevelDrawLayer _stageLayer = null!;
    // r123: original mCausticImage alone is RenderImageFlag_Repeat (PoolEffect.cpp:50);
    // the base/shading images are GL_CLAMP_TO_EDGE. CanvasItem.TextureRepeat is per-item,
    // so the caustic gets its own z0 layer directly after StageLayer.
    private LevelDrawLayer _poolCausticLayer = null!;
    private LevelDrawLayer[] _mowerShadowLayers = null!;
    // Board::DrawGridItems gravestones: one draw layer per row, local z=row*10-1 inside
    // EntityLayer so they sit behind that row's plants (z=row*10) but above every earlier row.
    private readonly List<LevelDrawLayer> _graveLayers = new();
    // r54 Board::DrawGridItems GRIDITEM_CRATER: one layer per row at local z=row*10-2, below the
    // row gravestone layer (row*10-1) and row plants (row*10). DrawCrater uses crater.png or,
    // while counter<9000, crater_fading.png; night boards select cel column 1 (GOTY 241-313).
    private readonly List<LevelDrawLayer> _craterLayers = new();
    // W5 M3/R107 Board::DrawGridItems GRIDITEM_LADDER: per-row layer, source renderOrder
    // MakeRenderOrder(PLANT,row,800) is ABOVE plants but BELOW all same-row zombies in the
    // source (PLANT=302000+800 < ZOMBIE=303000). Compressed below zombie body slot10.
    private readonly List<LevelDrawLayer> _ladderLayers = new();
    // r107: draw the crater art on whole native texels (Nearest) so the source's transparent
    // border colours cannot be bilinearly sampled into a light fringe at scaled window sizes.
    // The sprite is slightly inset and lifted from the raw cel centre per user visual feedback.
    // r118 residual-b B-04: strict source geometry. r107's 0.94 centred inset + 4px upward
    // lift was an explicit user aesthetic override, NOT source (GridItem::DrawCrater
    // 241-313 / PvzpDrawImageCelF draw the 90x61 cel 1:1 at GridToPixelX-8, GridToPixelY+40).
    // The current user directive ("strict equivalence wherever possible") supersedes it.
    private const float CraterVisualScale = 1f;
    private const float CraterVisualLiftY = 0f;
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
    // r131: hit-particle draw layers ProjectileParticlesRow_0..5, one per row (row*10+2, RowFilter=row).
    private ProjectileParticleLayer[] _hitParticleRowLayers = Array.Empty<ProjectileParticleLayer>();
    // R56: Bungee-attached hit particles (source AddAttachedParticle -> drawn after zombie body).
    // Dedicated row layers at Bungee effect z (above ProjectileSlot+ARMS); normal row layers skip them.
    private ProjectileParticleLayer[] _bungeeHitParticleRowLayers = Array.Empty<ProjectileParticleLayer>();
    private ProjectileParticleLayer[] _bungeeInitialHitParticleRowLayers = Array.Empty<ProjectileParticleLayer>();
    private int _bungeeParticleLayerBossState = -1;
    private ParticleStateLayer? _poolPlantingParticleLayer;
    private ParticleStateLayer? _poolSparklyLayer;
    private PoolWaterEffect? _poolWaterEffect;
    private ParticleStateLayer? _projectileTrailLayer;
    // r65 runtime-owned grave-rise particle systems, one row-aware layer per board row.
    private ParticleStateLayer[] _graveRiseParticleLayers = Array.Empty<ParticleStateLayer>();
    // r86 runtime-owned PARTICLE_POW systems for whack_a_zombie hammer kills: screen-space
    // RENDER_LAYER_ABOVE_UI, direct LevelScene child at z66 (above overlay 60 / cursor 65).
    private ParticleStateLayer? _whackPowLayer;
    private LevelDrawLayer _pauseLayer = null!;
    private LevelDrawLayer _pauseTextLayer = null!;
    // r114: full-screen Doom (purple) / Ice (blue) explosion flash overlay (see DrawExplosionFlash).
    private LevelDrawLayer _explosionFlashLayer = null!;
    private MoreSettingsPage? _moreSettingsPage;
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
    private Sprite2D? _cobCannonCursorSprite; // R148 COB_CANNON target cursor (-11,+7 from mouse)
    // r54 whack_a_zombie：CURSOR_TYPE_HAMMER reanim (Hammer.json anim_whack_zombie, 24fps,
    // PLAY_ONCE_AND_HOLD, mAnimTime=1 -> mouseDown resets to 0.2). Driven by runtime.HammerSwingAge.
    private Node2D? _hammerCursorLayer;
    private ReanimPlayer? _hammerCursor;
    // 当前 Plant::mHighlighted 的活植物 handle（0=无）；铲子离开/取消时立即清除。
    private int _shovelHoverHandle;
    // v1.1.3 V113-firstaid: Plant::mHighlighted for the held WALL_NUT/TALL_NUT/PUMPKIN card hover
    // (1051 Board::UpdateCursor 3258-3279). Separate from the shovel hover handle; the two cursor
    // types are mutually exclusive, and each preview clears its own handle on every non-hover frame.
    private int _firstAidHoverHandle;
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
    // R162: profile.AdventureFinished after the completion save, for the AwardScreen menu-button gate.
    private bool _awardSavedAdventureFinished;
    // r132: the original 3-4 AwardScreen Continue opens StoreScreen before advancing.
    private StoreScreenOverlay? _awardStoreOverlay;
    public StoreScreenOverlay? AwardStoreOverlay => IsAwardStoreOpen ? _awardStoreOverlay : null;
    public bool IsAwardStoreOpen => _awardStoreOverlay != null && GodotObject.IsInstanceValid(_awardStoreOverlay);
    // r72: _sunLayer and _coinLayer are compatibility aliases for the one shared
    // PunctuationLayer that draws standing suns, money and diamonds in original mCoins order.
    private Node2D _sunLayer = null!;
    private LevelProjectileLayer _projectileLayer = null!;
    private Node2D _bowlingNutLayer = null!;
    private LevelDrawLayer _bowlingShadowLayer = null!;
    private LevelDrawLayer[] _bowlingShadowLayers = Array.Empty<LevelDrawLayer>();
    private readonly Dictionary<int, ReanimPlayer> _bowlingNutNodes = new();
    private ReanimDefinition? _bowlingNutDefinition;
    private readonly Dictionary<int, SunSprite> _sunViews = new();
    // R75: presentation-only wide HUD flight offsets. Runtime token paths always approach the
    // original content targets (45,30)/(39,558); these start-distance samples convert the
    // remaining distance into a visual-only parent offset toward the screen-left HUD counter.
    private readonly Dictionary<int, float> _sunWideFlightStartDistance = new();
    private readonly Dictionary<int, float> _coinWideFlightStartDistance = new();
    // r66 money coins: original reanim spin (silver/gold/diamonds) + moving silver/gold dollar
    // sprites. r72: alias of _sunLayer (same PunctuationLayer above HUD and below overlays).
    private Node2D _coinLayer = null!;
    private ParticleStateLayer? _zenPickupParticleLayer;
    private readonly Dictionary<int, CoinSprite> _coinViews = new();
    private Texture2D? _coinGlowTexture;
    private Texture2D? _coinSilverDollarTexture;
    private Texture2D? _coinGoldDollarTexture;
    private Texture2D? _coinAwardGlowTexture;
    private Texture2D? _coinBankTexture;
    // R165 ENDLESS award item art (loaded straight from the original extracted PNGs).
    private Texture2D? _coinPresentTexture;
    private Texture2D? _coinPresentOpenTexture;
    private Texture2D? _coinChocolateTexture;
    private Texture2D? _coinMoneyBagTexture;

    // Main lawn.sodRoll plus optional lawn.extraSodRolls; all seek the same SodProgress.
    private readonly List<ReanimPlayer> _sodRollNodes = new();
    private readonly Dictionary<int, ReanimPlayer> _mowerNodes = new();
    // r128: per-frame sync scratch memory reused by SyncSunViews/SyncCoinViews/
    // SyncBowlingNutNodes/SortPunctuationViews (these used to allocate every frame).
    private readonly HashSet<int> _aliveViewIds = new();
    private readonly List<(long Order, Node2D View)> _punctuationOrder = new();
    // r128: last seeked mower cursor per row (idle mowers seek the same frame every frame).
    private readonly Dictionary<int, float> _mowerSeekFrames = new();
    // r128: cached DrawLawnSod layer list (was rebuilt with List+LINQ closures every frame).
    private LevelLawnDefinition? _sodLayerCacheLawn;
    private List<SodLayerItem>? _sodLayerCache;
    // r128: last board/entity offsets applied by ApplyBoardShift (skip identical rewrites).
    private Vector2 _lastBoardOffset = new(float.NaN, float.NaN);
    private Vector2 _lastEntityOffset = new(float.NaN, float.NaN);

    private int _frames;
    private bool _notified;
    private bool _startApplied;
    private string _levelId = string.Empty;
    // Fallback only for hosts without the StartupTransition autoload (normal play uses it).
    private static string? _fallbackPendingLevelId;
    // r160 R3-D1: one-shot LawnApp::mSawYeti carry set only by the restart action and consumed
    // once by the next LevelScene._Ready (source Board.cpp 1222 PickZombieWaves reads it before
    // 1227 clears it; LawnApp.cpp 1000-1008 sets mSawYeti = mBoard->mKilledYeti on restart).
    private static bool _pendingRestartSawYeti;
    private static string _pendingRestartSawYetiLevelId = string.Empty;
    private bool _sawYetiFromRestart;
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
    private bool _selfTestModeUnlock;
    // v1.1.8 v118-coin: dedicated fixed-seed coin-drop suite (`--selftest-coin`), dispatched
    // before the WNB/IZombie/survival special suites so every mode can be measured.
    private bool _selfTestCoin;
    // v1.2.2 v1122-rowy: dedicated all-zombies x all-terrains row-Y suite (`--selftest-row-y`).
    private bool _selfTestRowY;
    private bool _r166PresentDemo;
    private bool _r166PresentDemoRan;
    private bool _r167AdviceDemo;
    private bool _r167AdviceDemoPicked;
    private bool _r167AdviceDemoCaptured;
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
    // r141 review6 N-02: an ESC pause during Intro owns the Board::Pause SCENE_LEVEL_INTRO audio exception.
    private bool _introPauseAudioBypass;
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
    // v1.1.0 V110-81: the 70-tick out-of-money flash now lives on LevelRuntime
    // (mOutOfMoneyCounter: SeedPacket::MouseDown 741 / Board::TakeSunMoney 8699 set 70,
    // Board::Update 5886-5889 decrements in every non-paused scene; SeedBank::Draw 966-969
    // reds the sun number while counter%20 < 10). No per-scene clone remains.
    private bool _mute;
    // r111: explicit --max-fps only; otherwise keep the persisted PerformanceDisplay cap.
    private int? _maxFps;
    private int _selftestFailures;
    private int _selftestPasses;
    private bool _screenshotSaved;
    private int _screenshotDelayFrames = 4;

    /// <summary>r139: toggle plant health readout (A key is wired by the hotkey layer).</summary>
    public void TogglePlantHealthDisplay() => SetPlantHealthDisplayEnabled(!_plantHealthDisplayEnabled);
    /// <summary>r139: toggle zombie health readout (S key is wired by the hotkey layer).</summary>
    public void ToggleZombieHealthDisplay() => SetZombieHealthDisplayEnabled(!_zombieHealthDisplayEnabled);

    public void SetPlantHealthDisplayEnabled(bool enabled)
    {
        if (_plantHealthDisplayEnabled == enabled) return;
        _plantHealthDisplayEnabled = enabled;
        ApplyHealthOverlayState("plant-toggle");
    }

    public void SetZombieHealthDisplayEnabled(bool enabled)
    {
        if (_zombieHealthDisplayEnabled == enabled) return;
        _zombieHealthDisplayEnabled = enabled;
        ApplyHealthOverlayState("zombie-toggle");
    }

    /// <summary>r139: feed the live visible horizontal span (wide layout) to the health-label clamp.</summary>
    private void SyncHealthOverlayViewLimits()
    {
        if (_bridge is not ActorSceneBridge host) return;
        var span = WsSpan();
        host.HealthOverlayLeftLimit = span.Position.X + HealthOverlayRules.ScreenEdgeMarginLogical;
        host.HealthOverlayRightLimit = span.End.X - HealthOverlayRules.ScreenEdgeMarginLogical;
    }

    private void ApplyHealthOverlayState(string source)
    {
        if (_bridge is ActorSceneBridge healthHost)
            healthHost.ConfigureHealthOverlay(_healthOverlayStyle, _plantHealthDisplayEnabled, _zombieHealthDisplayEnabled);
        GD.Print($"LEVEL health_overlay plant={_plantHealthDisplayEnabled} zombie={_zombieHealthDisplayEnabled} " +
                 $"source={source} phase={(_runtime != null ? _runtime.Phase.ToString() : "none")}");
    }

    /// <summary>r139: a runtime rebuild inside the same scene starts a fresh level lifecycle: both switches OFF.</summary>
    private void ResetHealthOverlayForRebuild()
    {
        if (!_plantHealthDisplayEnabled && !_zombieHealthDisplayEnabled) return;
        _plantHealthDisplayEnabled = false;
        _zombieHealthDisplayEnabled = false;
        if (_bridge is ActorSceneBridge healthHost)
            healthHost.ConfigureHealthOverlay(_healthOverlayStyle, false, false);
        GD.Print("LEVEL health_overlay reset=rebuild plant=false zombie=false");
    }

    public override void _Ready()
    {
        Name = "LevelScene";
        // r111: tells the global stats overlay to count real LevelRuntime ticks while this scene
        // is alive (including pause/freeze, where the measured rate truthfully falls to zero).
        AddToGroup(PerformancePreferences.SimulationGroup);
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
        // r160 R3-D1: consume the restart one-shot carry (only for the exact restart level).
        // Source reads mSawYeti inside PickZombieWaves (Board.cpp 1222 -> 728-733) and clears
        // it only afterwards (1227); this bool is the value of that one read. Any scene start
        // not preceded by RestartLevel leaves both statics false/empty.
        _sawYetiFromRestart = _pendingRestartSawYeti && !string.IsNullOrWhiteSpace(pendingLevelId) &&
            string.Equals(pendingLevelId.Trim(), _pendingRestartSawYetiLevelId, StringComparison.Ordinal);
        _pendingRestartSawYeti = false;
        _pendingRestartSawYetiLevelId = string.Empty;
        if (!string.IsNullOrWhiteSpace(pendingLevelId))
            _levelId = pendingLevelId.Trim();
        // v1.0.21 Zombiquarium is a dedicated Control scene (not a board-wave mode): route it
        // before the LevelRuntime/board setup. TryEnter returns false for every other level.
        if (ZombiquariumRoute.TryEnter(this, _levelId, _playerName))
            return;
        if (_maxFps is int explicitMaxFps)
            Engine.MaxFps = explicitMaxFps;
        StartupFrameCapture.Parse();
        if (StartupFrameCapture.Enabled)
            StartupFrameCapture.PrepareWindow();

        // r104: centered 800x600 stage; when wide it is not clipped, so the real 1400x600
        // background / street / lawn and actors extend to the full visible view.
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);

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
        // v1.1.8 v118-fonts (r95-seedpacket verified against CN_V2): packet cost digits are
        // Pico129 in EN but cn12 with cell_w advances / ascent 12 in CN_V2 (the shared
        // RuntimeSeedPacket renderer switches to CnV2FontText when the price font is cn12).
        _fontPrice = _loc.IsChinese
            ? _assets.Font("cn12") ?? _assets.SmallFont
            : _assets.Font("Pico129") ?? _assets.SmallFont;
        _audio = new LevelAudioBridge(this);
        _bridge = new ActorSceneBridge(_assets);
        // r139: same fonts/colours/outline as the FPS/TPS readout for the active locale; every
        // label of this LevelScene shares this style. Both switches start OFF for a new level.
        _healthOverlayStyle = HealthOverlayStyle.Create(_assets.Menu,
            _loc.IsChinese ? StartupLanguage.SimplifiedChinese : StartupLanguage.English);
        if (_bridge is ActorSceneBridge healthHost)
            healthHost.ConfigureHealthOverlay(_healthOverlayStyle, _plantHealthDisplayEnabled, _zombieHealthDisplayEnabled);
        GD.Print($"LEVEL health_overlay style locale={_healthOverlayStyle.Locale} chinese={_healthOverlayStyle.IsChinese} " +
                 $"plantFont={_healthOverlayStyle.FontName(false)} zombieFont={_healthOverlayStyle.FontName(true)} " +
                 $"outline={HealthOverlayStyle.OutlinePixelsLogical}px defaults=off");
        SyncWidescreenStageState();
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
        EnsureScaryPotterLayers();
        EnsureIZombieLayers();
        EnsureIZombieBrainHealthLayer(); // v1.1.10 v1110-brain: dedicated top-band IZ brain health readout layer
        EnsureBeghouledScreenFlashLayer();
        PrepareResumeAtStartup();
        RebuildActorsAndRuntime();
        if (_pendingResume != null)
            TryRestorePendingResume();

        if (_selfTest)
        {
            if (_selfTestRowY)
                RunZombieRowYV122SelfTest();
            else if (_selfTestCoin)
                RunCoinDropV118SelfTest();
            else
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
        // R165 standalone MiniGames-page ids resolve to a programmatic data variant derived from
        // their adventure base (the 50-entry adventure catalog is left untouched).
        if (MiniGameCatalog.IsMiniGameLevelId(id))
        {
            // LawnApp::CanSpawnYetis 2422-2426: profile.AdventureFinished && (AdventureClears>=2 || profile.Level>=40).
            // Only the Wall-nut Bowling variant adds ZOMBIE_YETI to its allowed pool (Challenge.cpp 2489-2490).
            var canSpawnYetis = false;
            try
            {
                var yetiProfile = UserProfileStore.LoadOrCreate();
                canSpawnYetis = MiniGameChallengeRules.CanSpawnYetis(
                    yetiProfile.AdventureFinished, yetiProfile.AdventureClears, yetiProfile.Level);
            }
            catch { /* resolver is also used by tooling without a profile; keep the normal 5-type pool */ }
            var mini = MiniGameCatalog.ResolveDefinition(id, _data, canSpawnYetis)
                       ?? throw new InvalidOperationException($"minigame variant {id} could not be built");
            var zombieById = _data.Zombies.ToDictionary(zombie => zombie.Id, StringComparer.Ordinal);
            return LevelProjection.ToLevelDef(mini, zombieById);
        }
        // R165 Survival: 11 definitions embedded in their own SurvivalCatalog (index 101..111).
        if (SurvivalCatalog.IsSurvivalLevelId(id))
        {
            var survival = SurvivalCatalog.Find(id)
                           ?? throw new InvalidOperationException($"survival level {id} could not be found");
            var survivalZombiesById = _data.Zombies.ToDictionary(zombie => zombie.Id, StringComparer.Ordinal);
            return LevelProjection.ToLevelDef(survival, survivalZombiesById);
        }
        return _data.Levels.FirstOrDefault(level => string.Equals(level.Id, id, StringComparison.Ordinal))
               ?? _data.Levels.FirstOrDefault()
               ?? throw new InvalidOperationException("no levels loaded");
    }

    private void EnsureLayers()
    {
        // r114: LevelDrawLayers that participate in the Board::ShakeBoard translation get an
        // explicit 800x600 rect. A zero-size Control stops being submitted once its Position
        // is non-zero (Godot culls its empty rect) — the debugmove probe shows the screen
        // going to the clear colour. Size does not clip (ClipContents=false, MouseFilter=Ignore)
        // and changes no drawing coordinates (all DrawActions draw in local 800x600 space).
        _stageLayer = new LevelDrawLayer { Name = "StageLayer", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(ReferenceWidth, ReferenceHeight) };
        _stageLayer.ZIndex = LevelLayerZ.Stage; // R60: below row0 negative board slots (eff min -9)
        // r123: PoolEffect.cpp:50 sets Repeat on mCausticImage only. GLInterface.cpp:559 uses
        // GL_CLAMP_TO_EDGE for every other image (and :1659 clamps their UVs to the half-texel
        // inset), so the stage's base/shading DrawPolygon calls must stay clamp-sampled.
        _stageLayer.TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled;
        _stageLayer.DrawAction = DrawStage;
        AddChild(_stageLayer);

        // r123: this layer is inserted after StageLayer at the same ZIndex 0 and before all
        // actors/mower layers. Only the caustic passes are issued here (original draw order is
        // base -> shading -> caustic); the Repeat flag must not leak onto base/shading because
        // at v=0 it wraps the last texel row (non-zero alpha) into the top pool rim seam.
        _poolCausticLayer = new LevelDrawLayer { Name = "PoolCausticLayer", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(ReferenceWidth, ReferenceHeight) };
        _poolCausticLayer.ZIndex = LevelLayerZ.PoolCaustic; // R60: above Stage(-20), below LowestBoardZ(-9)
        _poolCausticLayer.TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled;
        _poolCausticLayer.DrawAction = DrawPoolCaustic;
        AddChild(_poolCausticLayer);

        // v1.0.12: the original LawnMower::Draw draws its shadow at the mower's own render
        // order (RENDER_LAYER_LAWN_MOWER 306000 > ZOMBIE 303000 > PLANT 302000 > PROJECTILE
        // 305000), i.e. above same-row plants/zombies/projectiles and just before the mower
        // body. A single z=1 layer below every actor hid the roof shadow behind flowerpots
        // and the MOWERED corpse until the crushing animation ended. One layer per row at
        // effective z 5+RowBandZ.Mower(row) restores that exact interleaving; these siblings
        // precede _mowerLayer in tree order, so the shadow still draws behind the mower body.
        _mowerShadowLayers = new LevelDrawLayer[BoardGeometry.MaxRows];
        for (var shadowRow = 0; shadowRow < BoardGeometry.MaxRows; shadowRow++)
        {
            var row = shadowRow;
            var shadowLayer = new LevelDrawLayer
            {
                Name = $"MowerShadowLayer_{row}", MouseFilter = MouseFilterEnum.Ignore,
                Size = new Vector2(ReferenceWidth, ReferenceHeight),
                ZIndex = LevelLayerZ.EntityRoot + RowBandZ.Mower(row),
            };
            shadowLayer.DrawAction = canvas => DrawMowerShadowRow(canvas, row);
            AddChild(shadowLayer);
            _mowerShadowLayers[row] = shadowLayer;
        }

        // r120: CursorPreview (source RENDER_LAYER_TOP-1) is one band for every row:
        // LevelLayerZ.CursorPreview = HighestBoardZ + 1 (64 for the 6-row pool board), i.e.
        // above graves/plants/zombies/row-5 particles and below the unified TopUi stack (65).
        _plantPreviewLayer = new Node2D { Name = "PlantPreviewLayer", ZIndex = LevelLayerZ.CursorPreview };
        AddChild(_plantPreviewLayer);
        // r141 RENDER_LAYER_FOG: later sibling at the same z=64 -> paints over the cursor preview,
        // below HudLayer (65). Hidden/no draw for levels without StageHasFog.
        EnsureFogLayer();
        // r141 Stormy Night 4-10: same RENDER_LAYER_FOG z as fog, later sibling, below HUD 65.
        EnsureStormyLayer();

        _decorLayer = new Node2D { Name = "DecorLayer", ZIndex = 4 };
        _decorLayer.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_decorLayer);

        _entityRoot = new Node2D { Name = "EntityRoot", ZIndex = LevelLayerZ.EntityRoot };
        // Explicit Pausable (not Inherit) because LevelScene itself is Always so the
        // pause MENU stays live; every gameplay/reanim node under here must stop.
        _entityRoot.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_entityRoot);
        _entityLayer = new Node2D { Name = "EntityLayer" };
        _entityRoot.AddChild(_entityLayer);
        // r118: original PoolSparkly draws at MakeRenderOrder(GROUND, 2, 0) = 220000, i.e. above
        // the water/backdrop and below every actor (row0 plant 302000). entityRoot z=5 -> -3.
        _poolSparklyLayer = new ParticleStateLayer
        {
            Name = "PoolSparklyParticles",
            ZIndex = -3,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.PoolSparklyParticles,
        };
        _entityRoot.AddChild(_poolSparklyLayer);
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var graveRow = row;
            var graveLayer = new LevelDrawLayer
            {
                Name = $"GraveLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                ZIndex = RowBandZ.Grave(row),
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
                ZIndex = RowBandZ.Crater(row),
                // r107: crater.png/crater_fading.png retain RGB in low-alpha edge texels.
                // Linear sampling there produced the reported pale fringe at 1280x720; the
                // original 800px software blit and our r87 grave layers use whole texels.
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                DrawAction = canvas => DrawCraters(canvas, craterRow),
            };
            _entityLayer.AddChild(craterLayer);
            _craterLayers.Add(craterLayer);
        }
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var ladderRow = row;
            var ladderLayer = new LevelDrawLayer
            {
                Name = $"LadderLayer_{row}", MouseFilter = MouseFilterEnum.Ignore,
                // R106 VIS-01: source GridItem_LADDER renderOrder MakeRenderOrder(PLANT,row,800)
                // is below every same-row zombie. R163: slot 4 (RowBandZ.Ladder) keeps it above
                // the plant and below the whole R163 Bobsled band 6..9 (was 9, colliding with leader).
                ZIndex = RowBandZ.Ladder(row),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                DrawAction = canvas => DrawLadders(canvas, ladderRow),
            };
            _entityLayer.AddChild(ladderLayer);
            _ladderLayers.Add(ladderLayer);
        }
        BuildIceLayers();
        // R163 SetupDrawZombieWon: the source ClipRect is background-specific - day/night
        // x < -123, pool/fog x < -172, roof/boss x < -220 with height 187.  This Control is
        // the CanvasItem equivalent; the walk-in actor is reparented into it at cutscene start.
        var houseEntryClip = HouseEntryClipFor(_plan.Terrain);
        _houseEntryClip = new Control
        {
            Name = "HouseEntryClip", Position = new Vector2(houseEntryClip.Left, 0f),
            Size = new Vector2(houseEntryClip.Width, houseEntryClip.Height), ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore, ProcessMode = ProcessModeEnum.Pausable,
        };
        _entityLayer.AddChild(_houseEntryClip);
        _houseDoorTopLayer = new LevelDrawLayer
        {
            Name = "HouseDoorTopLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = HouseDoorMaskZ,
            DrawAction = DrawHouseDoorTop, Visible = false,
        };
        _entityRoot.AddChild(_houseDoorTopLayer);
        _mowerLayer = new Node2D { Name = "MowerLayer", ZIndex = 5 };
        _mowerLayer.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_mowerLayer);
        // Original render order: projectile 305000 > zombie 303000 > plant 302000, below the
        // row's mower 306000 / particles 307000. r134: the legacy single layer at Z=44 (eff49)
        // was BELOW row5 plant 50/eff55 and zombie 51/eff56. It is now a non-drawing controller
        // (name/Z44/Source/Visible kept for old probes) whose children ProjectileLayerRow_0..5
        // each draw one projectile.Row at effective row*10+2 = 7,17,27,37,47,57: above that
        // row's plant/zombie and r131 hit particles, below next-row first slot (row+1)*10-3,
        // below +3/+4/+8 row effects, below mower/splash by same-z tree order, and below
        // CursorPreview 64 / HUD 65 even on row5 (57 < 63 HighestBoardZ). See ProjectileRowLayerRules.
        _projectileLayer = new LevelProjectileLayer { Name = "ProjectileLayer", ZIndex = 44 };
        _entityRoot.AddChild(_projectileLayer);
        _projectileLayer.EnableRowLayers(BoardGeometry.MaxRows);
        // Mode-owned rolling nuts draw above zombies/plants like projectiles, but with the original
        // Plant::CalcRenderOrder: layer PROJECTILE + row*10000 + (5 - mX + 800). Sorted original
        // order is row band first, so row 3 is above rows 0-2 and below rows 4-5. r141 user found
        // all balls were one flat layer (effective 49 = row4 slot4). Each player now gets the
        // compressed equivalent of its source mRenderOrder (row*10+2 under EntityRoot=5).
        _bowlingNutLayer = new Node2D { Name = "BowlingNutLayer", ZIndex = 44 };
        _entityRoot.AddChild(_bowlingNutLayer);
        // Plant::DrawShadow paints the ground shadow before the body at the same render order.
        // _bowlingShadowLayer stays the first child / global Visible gate (old probes), and its
        // row children carry the same per-row z as that row's nuts (tree order: shadow < body).
        _bowlingShadowLayer = new LevelDrawLayer
        {
            Name = "BowlingNutShadowLayer",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _bowlingNutLayer.AddChild(_bowlingShadowLayer);
        _bowlingShadowLayers = new LevelDrawLayer[BoardGeometry.MaxRows];
        for (var shadowRow = 0; shadowRow < BoardGeometry.MaxRows; shadowRow++)
        {
            var row = shadowRow;
            var rowShadow = new LevelDrawLayer
            {
                Name = $"BowlingNutShadowRow_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                DrawAction = canvas => DrawBowlingNutShadows(canvas, row),
                ZIndex = row * LevelLayerZ.RowStride + ProjectileRowLayerRules.ProjectileSlot -
                         _bowlingNutLayer.ZIndex,
            };
            _bowlingShadowLayer.AddChild(rowShadow);
            _bowlingShadowLayers[row] = rowShadow;
        }
        // r131: hit particles are row-banded instead of one global Z=45 layer (effective 50, which
        // is BELOW row5's plant 50/eff55 and zombie 51/eff56). ProjectileParticlesRow_0..5 are
        // direct children of _entityLayer, added here in EnsureLayers BEFORE RebuildActorsAndRuntime
        // creates the runtime/bridge and any actor. Each has ZIndex=row*10+2 (eff 7..57) and draws
        // only sprites whose Row is its own row: above that row's plant (+0) and zombie (+1), below
        // the next row's first slot (+10-3) and next-row actors; row5 eff57 < CursorPreview64 < HUD65.
        // Same-z (+2) mower (later root sibling MowerLayer), PoolSplash (appended to EntityRoot)
        // and armor-drop/limb particles (appended to EntityLayer after this) stay on top by tree order.
        _hitParticleRowLayers = ProjectileParticleLayerInstaller.InstallRowLayers(
            _entityLayer, _assets.Texture, () => _runtime.ProjectileParticles.RenderItems);
        // R56 source Projectile::DoImpact 931 -> Zombie::AddAttachedParticle -> Zombie::Draw
        // 6332-6345 draws the splat AFTER the body. Bungee Grabbing root is ProjectileSlot(50),
        // cargo/plant51, ARMS52: its attached hit sprites need z=53, not the old HitParticle45.
        for (var hitRow = 0; hitRow < _hitParticleRowLayers.Length; hitRow++)
            _hitParticleRowLayers[hitRow].SpriteFilter = sprite => !IsBungeeAttachedParticleHandle(sprite.AnchorHandle);
        _bungeeHitParticleRowLayers = new ProjectileParticleLayer[BoardGeometry.MaxRows];
        _bungeeInitialHitParticleRowLayers = new ProjectileParticleLayer[BoardGeometry.MaxRows];
        for (var hitRow = 0; hitRow < _bungeeHitParticleRowLayers.Length; hitRow++)
        {
            // Grabbing/Projectile-layer Bungee root=50, cargo=51, ARMS=52 → attached hit fx 53.
            var bungeeHit = new ProjectileParticleLayer
            {
                Name = "BungeeHitParticlesRow_" + hitRow,
                ZIndex = RowBandZ.At(hitRow, RowBandZ.ProjectileSlot + 3),
                RowFilter = hitRow,
                SpriteFilter = sprite => IsBungeeProjectileAttachedParticleHandle(sprite.AnchorHandle),
                TextureResolver = _assets.Texture,
                Source = () => _runtime.ProjectileParticles.RenderItems,
            };
            _entityLayer.AddChild(bungeeHit);
            _bungeeHitParticleRowLayers[hitRow] = bungeeHit;
            // Initial Bungee (AtBottom/Diving) body root=Grave−3, cargo−2, ARMS−1: attached hit
            // particles must be above ARMS but still below the plant slot. A dedicated pre-actor
            // layer at PlantSlot (0) satisfies both by z and same-z tree order (plants later).
            var initialHit = new ProjectileParticleLayer
            {
                Name = "BungeeInitialHitParticlesRow_" + hitRow,
                // R58: strictly above initial ARMS (root+2) and ordinary shadows; strictly below plant.
                ZIndex = RowBandZ.BungeeInitialHit(hitRow),
                RowFilter = hitRow,
                SpriteFilter = sprite => IsBungeeInitialAttachedParticleHandle(sprite.AnchorHandle),
                TextureResolver = _assets.Texture,
                Source = () => _runtime.ProjectileParticles.RenderItems,
            };
            _entityLayer.AddChild(initialHit);
            _bungeeInitialHitParticleRowLayers[hitRow] = initialHit;
        }
        // PARTICLE_PLANTING is RENDER_LAYER_TOP (400000): above actors/mower/projectiles
        // and below HUD/seed bank. Under EntityRoot(z5) a ZIndex of 45 gives effective 50,
        // 15 below the r120 TopUi HUD band (LevelLayerZ.Hud = 65); tie-broken after the
        // projectile particles, the HUD still draws on top of the dirt.
        _plantingParticleLayer = new ProjectileParticleLayer
        {
            Name = "PlantingParticles",
            ZIndex = LevelLayerZ.TopParticleLocal,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.PlantingParticles.RenderItems,
        };
        _entityRoot.AddChild(_plantingParticleLayer);
        // r116: pool-square planting splash (PARTICLE_PLANTING_POOL -> ParticleCatalog 'planting_pool').
        _poolPlantingParticleLayer = new ParticleStateLayer
        {
            Name = "PoolPlantingParticles",
            ZIndex = LevelLayerZ.TopParticleLocal,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.PoolPlantingParticles,
        };
        _entityRoot.AddChild(_poolPlantingParticleLayer);
        // r60 Puff projectile trail (PARTICLE_PUFFSHROOM_TRAIL): runtime-owned
        // ParticleEffectState systems, drawn at the original RENDER_LAYER_TOP board order.
        _projectileTrailLayer = new ParticleStateLayer
        {
            Name = "ProjectileTrailParticles",
            ZIndex = LevelLayerZ.TopParticleLocal,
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
                ZIndex = RowBandZ.Particle(row),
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
        // EntityRoot z=5 + LevelLayerZ.PunctuationRelative = effective TopUi+7 = 72: above the
        // HUD band (65, seed bank/packets/counter: user rule), below TooltipLayer (73) and
        // OverlayLayer (75, Ready/pause/chooser). Covers falling suns and collected flight too.
        // _sunLayer/_coinLayer remain aliases of this layer.
        var punctuationLayer = new Node2D { Name = "PunctuationLayer", ZIndex = LevelLayerZ.PunctuationRelative };
        _entityRoot.AddChild(punctuationLayer);
        _sunLayer = punctuationLayer;
        _coinLayer = punctuationLayer;
        // v1.0.8 Board::AddTodParticle(coin.X+30, coin.Y+30, mRenderOrder+1, PRESENT_PICKUP):
        // above the coin punctuation layer; the runtime owns the real ParticleEffectState list.
        _zenPickupParticleLayer = new ParticleStateLayer
        {
            Name = "ZenPickupParticles",
            ZIndex = 1, // relative to punctuationLayer: one slot above the coins, below Tooltip
            TextureResolver = _assets.Texture,
            Source = () => _runtime.ZenPickupParticles,
        };
        punctuationLayer.AddChild(_zenPickupParticleLayer);

        // Source render order: REANIM_SODROLL 400000, PARTICLE_SOD_ROLL 400001.
        // Godot only needs the relative order; particles are +1 and draw on top.
        _sodRollLayer = new Node2D { Name = "SodRollLayer", ZIndex = LevelLayerZ.TopParticle };
        _sodRollLayer.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_sodRollLayer);

        _sodParticles = new LevelSodParticleNode
        {
            Name = "SodParticles",
            ZIndex = LevelLayerZ.TopParticle, // source 400001; same top band, added after SodRollLayer
            Origin = new Vector2(35f, 348f),
            ProcessMode = ProcessModeEnum.Pausable,
        };
        AddChild(_sodParticles);

        _hudLayer = new LevelDrawLayer { Name = "HudLayer", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(ReferenceWidth, ReferenceHeight) };
        // Original 800x600 software blit is integer 1:1; keep the HUD (seed bank, flag meter,
        // 25x25 zombie-head cel, baked text) pixel-crisp when the 800x600 canvas is scaled
        // to the 1600x1200 window instead of linear-filtering the tiny sprites.
        _hudLayer.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _hudLayer.ZIndex = LevelLayerZ.Hud;
        _hudLayer.DrawAction = DrawHud;
        AddChild(_hudLayer);

        // TextFadeOn scales glyphs up to 2.003x; keep the animated warning on its own
        // linear-filtered layer above the pixel-crisp HUD and below tooltips/overlays.
        _waveWarningLayer = new LevelDrawLayer
        {
            Name = "WaveWarningLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.WaveWarning,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            TextureFilter = CanvasItem.TextureFilterEnum.Linear, DrawAction = DrawHugeWaveWarning,
        };
        AddChild(_waveWarningLayer);

        // Board::Draw paints mToolTip last, above suns/UI. Keep it above the suns/coins
        // layer (effective TopUi+7) and the HUD, below the pause/Ready overlay (TopUi+10).
        _tooltipLayer = new LevelDrawLayer { Name = "TooltipLayer", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(ReferenceWidth, ReferenceHeight) };
        _tooltipLayer.ZIndex = LevelLayerZ.Tooltip;
        _tooltipLayer.DrawAction = DrawTooltipWide;
        AddChild(_tooltipLayer);

        _overlayLayer = new LevelDrawLayer { Name = "OverlayLayer", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(ReferenceWidth, ReferenceHeight) };
        _overlayLayer.ZIndex = LevelLayerZ.Overlay;
        _overlayLayer.DrawAction = DrawOverlay;
        AddChild(_overlayLayer);

        // Source CursorObject::Draw is the last thing Board::Draw paints: above the
        // tooltip/overlays, below the pause dialogs (LevelLayerZ.Pause..PauseText). The ghost
        // is a frozen first-frame plant pose that follows the mouse while a seed is lifted.
        _plantCursorLayer = new Node2D { Name = "PlantCursorLayer", ZIndex = LevelLayerZ.PlantCursor, ProcessMode = ProcessModeEnum.Always };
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
        _cobCannonCursorSprite = new Sprite2D
        {
            Name = "CobCannonTargetCursor",
            Texture = _assets.Texture("CobCannon_target.png"),
            Centered = false,
            Visible = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _plantCursorLayer.AddChild(_cobCannonCursorSprite);
        BuildHammerCursor();
        // r86 PARTICLE_POW (Challenge::MouseDownWhackAZombie AddPvzpParticle(theX-3, theY+9,
        // RENDER_LAYER_ABOVE_UI)): screen-space, above HUD/overlay and the hammer cursor,
        // below the pause dialogs. Draws only the runtime's whack-triggered ParticleEffectState list.
        _whackPowLayer = new ParticleStateLayer
        {
            Name = "WhackPowParticles",
            ZIndex = LevelLayerZ.WhackPow,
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
            ZIndex = LevelLayerZ.AwardRays,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            DrawAction = DrawAwardRays,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_awardRaysLayer);

        _awardLayer = new LevelDrawLayer { Name = "AwardLayer", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(ReferenceWidth, ReferenceHeight) };
        _awardLayer.ZIndex = LevelLayerZ.Award;
        _awardLayer.DrawAction = DrawAward;
        AddChild(_awardLayer);

        _awardStarsLayer = new LevelDrawLayer
        {
            Name = "AwardStarsLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = LevelLayerZ.AwardStars,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            DrawAction = DrawAwardStars,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_awardStarsLayer);

        // Board::DrawFadeOut is a RENDER_LAYER_SCREEN_FADE item: it sits above the whole
        // board, HUD and every pickup particle (incl. the 2x award packet), but below the
        // native AwardScreen page that replaces the board at collect tick 600 (r12).
        _awardFadeLayer = new LevelDrawLayer
        {
            Name = "AwardFadeLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.AwardFade,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            DrawAction = DrawAwardFade,
        };
        AddChild(_awardFadeLayer);

        // Native AwardScreen page: drawn only in LevelPhase.Won (screen space, no board
        // shift). Background/text/button normal layer LevelLayerZ.AwardScreen, 2x packet's
        // real plant pose AwardScreenPlant (added after -> above packet bg), additive hover
        // glow AwardButtonGlow, and the native fullscreen white fade AwardScreenFade on top.
        _awardScreenLayer = new LevelDrawLayer
        {
            Name = "AwardScreenLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.AwardScreen,
            DrawAction = DrawAwardScreen, Visible = false,
        };
        AddChild(_awardScreenLayer);
        _awardScreenPlantLayer = new Node2D
        {
            Name = "AwardScreenPlantLayer", ZIndex = LevelLayerZ.AwardScreenPlant, Visible = false,
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_awardScreenPlantLayer);
        _awardButtonGlowLayer = new LevelDrawLayer
        {
            Name = "AwardButtonGlowLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.AwardButtonGlow,
            DrawAction = DrawAwardScreenGlow, Visible = false,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_awardButtonGlowLayer);
        _awardScreenFadeLayer = new LevelDrawLayer
        {
            Name = "AwardScreenFadeLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.AwardScreenFade,
            DrawAction = DrawAwardScreenFade, Visible = false,
        };
        AddChild(_awardScreenFadeLayer);

        // source-r6 §6: ZombiesWon reanim render order = RENDER_LAYER_SCREEN_FADE (above UI,
        // below dialogs): CutsceneDark → ZombiesWon reanim at (-220,0) → GameOverLayer.
        _cutsceneDarkLayer = new LevelDrawLayer
        {
            Name = "CutsceneDarkLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.CutsceneDark,
            DrawAction = DrawZombiesWonDark, Visible = false,
        };
        AddChild(_cutsceneDarkLayer);
        _zombiesWonLayer = new Node2D { Name = "ZombiesWonLayer", ZIndex = LevelLayerZ.ZombiesWon, Visible = false };
        AddChild(_zombiesWonLayer);
        _gameOverLayer = new LevelDrawLayer
        {
            Name = "GameOverLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.GameOver,
            DrawAction = DrawGameOverDialog, Visible = false,
        };
        AddChild(_gameOverLayer);

        // Space GAME PAUSED widget order (source): panel -> title/body -> zombie -> button.
        // Keep the zombie in its own Node2D between the panel and the text/button layers.
        _pauseZombieLayer = new Node2D { Name = "PauseZombieLayer", ZIndex = LevelLayerZ.PauseZombie };
        AddChild(_pauseZombieLayer);

        _pauseLayer = new LevelDrawLayer { Name = "PauseLayer", MouseFilter = MouseFilterEnum.Ignore };
        _pauseLayer.ZIndex = LevelLayerZ.Pause;
        _pauseLayer.DrawAction = DrawPauseBack;
        AddChild(_pauseLayer);

        _pauseTextLayer = new LevelDrawLayer { Name = "PauseTextLayer", MouseFilter = MouseFilterEnum.Ignore };
        _pauseTextLayer.ZIndex = LevelLayerZ.PauseText;
        _pauseTextLayer.DrawAction = DrawPauseFront;
        AddChild(_pauseTextLayer);

        // r114: the original DoomFlash/IceFlash PARTICLE_FULLSCREEN emitters are painted here
        // as a true full-viewport flash (not a 1600px world quad). LevelLayerZ.ExplosionFlash
        // is above every board / HUD / cutscene layer and below the pause layers (Pause..)
        // and the MoreSettingsPage (3000), mirroring original RENDER_LAYER_TOP = 400000 < dialogs.
        // The draw reads MenuSettings.ExplosionFlashEnabled and the runtime's tick ages every
        // repaint, so toggling the FPS & Display checkbox applies on the very next frame.
        _explosionFlashLayer = new LevelDrawLayer
        {
            Name = "ExplosionFlashLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.ExplosionFlash,
            DrawAction = DrawExplosionFlash,
        };
        AddChild(_explosionFlashLayer);

        // Draw nodes must keep repainting while the tree is paused (the pause panel
        // itself and the frozen frame behind it). Gameplay nodes stay Pausable.
        foreach (var layer in new[]
                 {
                     _stageLayer, _poolCausticLayer, _hudLayer, _waveWarningLayer, _tooltipLayer, _overlayLayer,
                     _awardRaysLayer, _awardLayer, _awardStarsLayer, _awardFadeLayer, _pauseLayer, _pauseTextLayer,
                     _cutsceneDarkLayer, _gameOverLayer, _houseDoorTopLayer,
                     _awardScreenLayer, _awardButtonGlowLayer, _awardScreenFadeLayer,
                     _explosionFlashLayer,
                 })
            layer.ProcessMode = ProcessModeEnum.Always;
        foreach (var shadowLayer in _mowerShadowLayers)
            shadowLayer.ProcessMode = ProcessModeEnum.Always;
        _pauseZombieLayer.ProcessMode = ProcessModeEnum.Always;
        _zombiesWonLayer.ProcessMode = ProcessModeEnum.Always;
        _awardScreenPlantLayer.ProcessMode = ProcessModeEnum.Always;
        // Source AddReanimation(0,30,ABOVE_UI,order0,FinalWave): screen-space one-shot
        // banner above HUD / overlay / tooltip, below pause dialogs (LevelLayerZ.Pause..).
        _finalWaveBanner = new ReanimPlayer
        {
            Name = "FinalWaveBanner", Position = new Vector2(0f, 30f), ZIndex = LevelLayerZ.FinalWaveBanner,
            AutoAdvance = false, Visible = false, ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_finalWaveBanner);
        BuildFinalWaveBanner();
        EnsureDaveLayer();
        // r139/r141: health labels live in the bridge's per-row plant/zombie layers under
        // _entityRoot; there is no collision-avoidance/layout-pass node (labels may overlap).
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

    /// <summary>
    /// r115: the first unhelmeted whack hit used to synchronously spawn loot, parse
    /// Coin_silver + Diamond/Coin reanim JSON and load coin textures inside HammerAt. That
    /// 200ms-class cold main-thread hitch consumed PARTICLE_POW ticks before a new frame could
    /// be presented. Warm these view-only assets once during level construction (before any
    /// battle/timeline tick), so a hit never pays first-use disk I/O. No RNG, actor, damage,
    /// input or profile/save state is touched; generic to every whack_a_zombie plan.
    /// </summary>
    private void PrewarmWhackHitPresentationAssets()
    {
        if (_plan.WhackAZombie is not { Enabled: true })
            return;
        EnsureCoinTextures();
        _ = _assets.Reanim("Coin_silver");
        _ = _assets.Reanim("Coin_gold");
        _ = _assets.Reanim("Diamond");
        _ = _assets.Reanim("Sun");
    }

    private void RebuildActorsAndRuntime()
    {
        ResetHealthOverlayForRebuild();
        if (_awardStoreOverlay != null && GodotObject.IsInstanceValid(_awardStoreOverlay))
            _awardStoreOverlay.QueueFree();
        _awardStoreOverlay = null;
        if (_chooserStoreOverlay != null && GodotObject.IsInstanceValid(_chooserStoreOverlay))
        {
            var oldChooserStore = _chooserStoreOverlay;
            _chooserStoreOverlay = null;
            oldChooserStore.QueueFree();
        }
        _chooserStoreOverlay = null;
        foreach (var view in _sunViews.Values)
            view.QueueFree();
        _sunViews.Clear();
        _sunWideFlightStartDistance.Clear();
        foreach (var view in _coinViews.Values)
            view.QueueFree();
        _coinViews.Clear();
        _coinWideFlightStartDistance.Clear();
        foreach (var player in _mowerNodes.Values)
            player.QueueFree();
        _mowerNodes.Clear();
        _mowerSeekFrames.Clear();
        foreach (var sodRollNode in _sodRollNodes)
            sodRollNode.QueueFree();
        _sodRollNodes.Clear();
        ClearBowlingNutNodes();
        _scaryPotterRakeChargesApplied = 0;
        _awardNextLevelRequested = false;
        _awardNextLevelId = string.Empty;
        _awardCompletionPersisted = false;
        _awardSavedAdventureFinished = false;
        _awardSaveFailed = false;
        _awardParticles = null;
        _awardEffectStarted = false;
        _outcomeResumeCleared = false;
        ResetHouseEntryVisual();
        _bridge.Clear();
        SyncWidescreenStageState();
        _chooserSelection.Clear();
        ResetChooserUi();

        // 选卡开关/池/目标张数/自动卡统一来自 SeedChooserPolicy（profile -> decision）。
        // 默认 unlock-count；--chooser-policy / chooser.policy / PVZ_CHOOSER_POLICY 可切 first-time。
        var chooserProfile = UserProfileStore.LoadOrCreate();
        var miniGamePreviouslyBeaten = IsMiniGameDefinition &&
            MiniGameRecordCount(chooserProfile, _definition.ChallengeModeId) > 0;
        var vasebreakerPreviouslyBeaten = VasebreakerNameKey(_definition.Id).Length > 0 &&
            UserProfileStore.GetChallengeRecord(chooserProfile, _definition.Id) > 0;
        // v1.0.28 I,Zombie: IZ1's first-clear Dave opening (CutScene mCrazyDaveDialogStart=2200)
        // is skipped on replay (StartLevelIntro CancelIntro 868-871), like Vasebreaker SP1.
        var izombiePreviouslyBeaten = IZombieNameKey(_definition.Id).Length > 0 &&
            UserProfileStore.GetChallengeRecord(chooserProfile, _definition.Id) > 0;
        if (izombiePreviouslyBeaten && _definition.Intro != null &&
            _definition.Dave is { NonScrollingCutscene: true } &&
            string.Equals((_definition.MinigameMode ?? string.Empty).Trim(), "izombie", StringComparison.OrdinalIgnoreCase))
        {
            _definition = MiniGameCatalog.CloneDefinition(_definition);
            _definition.Intro = null;
            _definition.Dave = null;
            if (_definition.Lawn != null)
                _definition.Lawn.MowerEntryTicks = 0;
            GD.Print("LEVEL izombie IZ1 replay: first-clear Dave intro skipped (HasBeatenChallenge)");
        }
        // v1.0.18: 1051 CutScene::StartLevelIntro 821-823 gives SCARY_POTTER_1 an opening Dave
        // (dialogStart 3000, mCrazyDaveTime 2500 -> non-scrolling Intro with DaveEnter at 2000
        // and TalkIndex at 2750) ONLY while !HasBeatenChallenge(SP1). A replay has no Dave and
        // StartLevelIntro CancelIntro 868-871 goes straight into battle, so drop the first-clear
        // Intro/Dave pair for this run only (never mutate the shared LevelDefinition).
        if (vasebreakerPreviouslyBeaten && _definition.Intro != null &&
            _definition.Dave is { NonScrollingCutscene: true } &&
            _definition.ScaryPotter is { Enabled: true, PuzzleMode: true })
        {
            _definition = MiniGameCatalog.CloneDefinition(_definition);
            _definition.Intro = null;
            _definition.Dave = null;
            // CancelIntro fast-forwards mCutsceneTime past the 550-tick mower entry; with no
            // Intro the port therefore must not keep a stand-alone 550-tick LawnLay before Battle.
            if (_definition.Lawn != null)
                _definition.Lawn.MowerEntryTicks = 0;
            GD.Print("LEVEL vasebreaker SP1 replay: first-clear Dave intro skipped (HasBeatenChallenge)");
        }
        // v118-coin: Challenge::SpawnLevelAward 2259-2261 uses the three-page trophy total for
        // the 48th gold-sunflower coin, including the standalone ScaryPotter / I-Zombie pages.
        // Supply the real pre-win total for every definition (previously mini-games only).
        var miniGameTrophiesBefore = MiniGameTrophyCount(chooserProfile);
        // v1.0.28 V128-39: AwardScreen.cpp:253 uses GetNumTrophies(CHALLENGE_PAGE_CHALLENGE) after
        // this win for the GOT_TROPHY description (>17 -> GET_MORE_TROPHIES).
        var miniGamePageTrophiesBefore = IsMiniGameDefinition
            ? ChallengeMenuCatalog.TrophiesGot(ChallengeMenuCatalog.PageMinigames, chooserProfile.ChallengeRecords) : 0;
        // R165 Survival: HasBeatenChallenge (normal >=5 flags, hard >=10; endless never) before
        // this run, plus the pre-run trophy count for the 48-trophy gold sunflower rule.
        var survivalEntry = _definition.Survival is { Enabled: true }
            ? SurvivalCatalog.FindEntry(_definition.Id) : null;
        var survivalPreviousRecord = survivalEntry == null
            ? 0 : UserProfileStore.GetChallengeRecord(chooserProfile, survivalEntry.LevelId);
        var survivalPreviouslyBeaten = survivalEntry != null &&
            SurvivalCatalog.HasBeatenOriginal(survivalEntry, survivalPreviousRecord);
        // 1051 Zombie::TrySpawnLevelAward 7174-7187 + LawnApp::TrophiesNeedForGoldSunflower
        // 3273-3277: the 48th-trophy gold-sunflower test uses the three-page total, never the
        // survival page alone. TrophiesAllPages == GetNumTrophies(SURVIVAL)+GetNumTrophies(
        // CHALLENGE)+GetNumTrophies(PUZZLE) with HasBeatenChallenge semantics.
        var survivalTrophiesBefore = survivalEntry == null ? 0 : MiniGameTrophyCount(chooserProfile);
        // AwardScreen.cpp 240-255 description uses GetNumTrophies(SURVIVAL) after this win only.
        var survivalPageTrophiesBefore = survivalEntry == null
            ? 0 : ChallengeMenuCatalog.TrophiesGot("survival", chooserProfile.ChallengeRecords);
        if (survivalEntry != null)
            _survivalFlagsPersisted = Math.Max(0, survivalPreviousRecord);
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
        // v1.1.0 I,Zombie: 1051 IZombieInitLevel draws the fixed+random plant layout from the
        // shared board RNG; every entry differed in the original (reference izombie-preview /
        // izombie-opening). The port default seed 20261213 made every IZ entry identical, so an
        // unpinned IZ entry now takes a fresh time/process seed. --seed=<n>, deterministic
        // selftests and midlevel resumes keep their pinned seed.
        if (_seed == 20261213 && _pendingResume == null && !_selfTest &&
            string.Equals(_plan.MinigameMode, "izombie", StringComparison.OrdinalIgnoreCase))
            _seed = unchecked((uint)DateTime.UtcNow.Ticks ^ (uint)System.Environment.ProcessId * 2654435761u);
        _runtime = new LevelRuntime(_data, _definition, _plan, _assets, _audio, _bridge, _entityLayer,
            _seed, _playerName, deferStartupAudio: _pendingResume != null,
            chooserProfile: chooserSnapshot, chooserPolicy: chooserPolicy,
            walletCoins: chooserProfile.Coins, purchases: chooserProfile.Purchases,
            coinsEarnedTotal: chooserProfile.CoinsEarnedTotal,
            // r69: a production resume is constructed with the snapshot's immutable Dave
            // decision so a profile changed by the live upsell answer cannot reselect the script.
            daveResume: _pendingResume?.Dave,
            // r118: original LawnMowerInitialize gate StoreItem::STORE_ITEM_POOL_CLEANER. The
            // shop (r67) persists mPurchases[] in UserProfile.StorePurchases; the water rows
            // only get PoolCleaners after that purchase. Without it they get ordinary mowers.
            poolCleanerOwned: chooserProfile.StorePurchases.TryGetValue("POOL_CLEANER", out var poolCleanerCount) &&
                               poolCleanerCount > 0,
            // r141 4-5: Board::PlaceRake charges come from the same profile mPurchases[RAKE].
            // A resume replay must see the charges the captured run started with (snapshot field).
            rakeCharges: _pendingResume != null
                ? _pendingResume.ScaryPotterRakeChargesInitial
                : (chooserProfile.StorePurchases.TryGetValue("RAKE", out var rakeCount) ? rakeCount : 0),
            // r160 R3-D1: the one-shot mSawYeti value read by the initial PickZombieWaves.
            sawYeti: _sawYetiFromRestart,
            // W5: Board::InitLawnMowers 1616-1637 requires STORE_ITEM_ROOF_CLEANER before any
            // roof mower exists. Default-absent purchase = zero mowers on the roof board.
            roofCleanerOwned: chooserProfile.StorePurchases.TryGetValue("ROOF_CLEANER", out var roofCleanerCount) &&
                               roofCleanerCount > 0,
            miniGamePreviouslyBeaten: miniGamePreviouslyBeaten,
            miniGameAdventureFinished: chooserProfile.AdventureFinished,
            miniGameTotalTrophiesBefore: miniGameTrophiesBefore,
            miniGamePageTrophiesBefore: miniGamePageTrophiesBefore,
            survivalPreviouslyBeaten: survivalPreviouslyBeaten,
            survivalTrophiesBefore: survivalTrophiesBefore,
            survivalAdventureFinished: chooserProfile.AdventureFinished,
            survivalPageTrophiesBefore: survivalPageTrophiesBefore,
            vasebreakerPreviouslyBeaten: vasebreakerPreviouslyBeaten,
            survivalPlayerId: chooserProfile.Id,
            izombiePreviouslyBeaten: izombiePreviouslyBeaten,
            // v1.1.3 V113-firstaid: StoreRules.ApplyPurchase writes StorePurchases["FIRSTAID"]=1
            // (store.json kind "permanent", default branch); Board.cpp 2882 reads that purchase.
            firstAidPurchased: FirstAidRules.IsPurchased(chooserProfile.StorePurchases));
        // v1.1.4 V114-save: synchronous 1051 Board::TryToSaveGame at
        // mNextSurvivalStageCounter==1 (while still in the Battle phase at that exact tick).
        _runtime.SurvivalCheckpointRequested += OnSurvivalCheckpointRequested;
        // v1.2.7 v1127-mobile-save: every completed endless round auto-saves the new round once the
        // new layout is fully built (mobile robustness; 1051 PC has no IZ/SP round autosave).
        _runtime.IZombieEndlessRoundStarted += OnIZombieEndlessRoundStarted;
        _runtime.ScaryPotterEndlessRoundStarted += OnScaryPotterEndlessRoundStarted;
        // Consumed by the ctor above exactly like Board.cpp 1227's post-PickZombieWaves reset.
        _sawYetiFromRestart = false;
        // Source evidence (source-r2): the visible sun center lands at (45,30) in
        // screen space, not the seed-bank top-left (15,0). Coin.cpp's board-local
        // (15,0) gets the board/UI origin offset; using icon-local coordinates here
        // avoids putting the sun 4 px right / 3 px low on the counter.
        // r104: the bank/sun counter is left-edge anchored in widescreen; targets follow it.
        SyncHudCollectTargets();
        SyncWidescreenStageBounds();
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
        PrewarmWhackHitPresentationAssets();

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
        var lawnDefinition = _assets.Reanim("LawnMower");
        if (lawnDefinition == null)
            _assets.Warnings.Add("LawnMower reanim missing; mower visuals disabled");
        foreach (var row in _plan.PlayableRows)
        {
            // r118: the runtime (LawnMowerInitialize gate: water row AND purchased PoolCleaner)
            // decides the mower type. An unpurchased water row is an ordinary LawnMower.
            var isPoolCleaner = _runtime.MowerIsPoolCleaner(row);
            var isRoofCleaner = _runtime.MowerIsRoofCleaner(row);
            var definition = isRoofCleaner ? _assets.Reanim("RoofCleaner")
                : isPoolCleaner ? _assets.Reanim("PoolCleaner") : lawnDefinition;
            if (isRoofCleaner && definition == null)
            {
                _assets.Warnings.Add($"RoofCleaner reanim missing; row {row} roof mower visual disabled");
                continue;
            }
            if (isPoolCleaner && definition == null)
            {
                _assets.Warnings.Add($"PoolCleaner reanim missing; row {row} pool mower visual disabled");
                continue;
            }
            if (definition == null)
                continue;
            var mowerScale = isPoolCleaner ? 0.8f : isRoofCleaner ? 0.85f : LevelSceneMath.MowerIdleScale;
            var player = new ReanimPlayer
            {
                Name = $"Mower{row}",
                AutoAdvance = false,
                Scale = new Vector2(mowerScale, mowerScale),
                Visible = false,
                // r83: same-row mower is above that row's zombie (row*10+1) and
                // below the next row's actors (row*10+10), matching original row bands.
                ZIndex = RowBandZ.Mower(row),
            };
            _mowerLayer.AddChild(player);
            try
            {
                if (isRoofCleaner)
                {
                    // R50 RoofCleaner reanim has no anim_* clips: play its full 9-frame timeline
                    // (LawnMower.cpp 48-81: REANIM_ROOF_CLEANER, AddReanimation(0,18), scale .85).
                    player.ConfigureFrameRange(definition, "RoofCleaner", 0, definition.TimelineFrames - 1,
                        loop: true, speed: 1f);
                }
                else
                {
                    player.Configure(definition, isPoolCleaner ? "anim_land" : "anim_normal", loop: true, speed: 1f);
                }
                player.Pause();
                player.SeekNormalized(0f);
                _mowerNodes[row] = player;
                if (isPoolCleaner)
                    GD.Print($"LEVEL pool cleaner node row={row} reanim=PoolCleaner anim=anim_land scale=0.8");
                if (isRoofCleaner)
                    GD.Print($"LEVEL roof cleaner node row={row} reanim=RoofCleaner frames={definition.TimelineFrames} scale=0.85");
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
        // Zombie::DrawShadow IsWalkingBackwards branch: MC, Digger 33/36/37, Yeti running.
        var shadowBackwards = ZombieAttackRules.IsWalkingBackwards(state);
        var shadowX = state.Definition.GroundShadowWorldX(state.X, shadowBackwards);
        var shadowY = state.Definition.GroundShadowWorldY(state.Y,
            state.ShadowAddsAltitude ? 0f : state.Altitude); // R163: source +mAltitude cancels body -mAltitude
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
    /// hides the winner before that and clips its draw afterwards with the background-specific
    /// Rect (R163: day/night x>=-123, pool/fog x>=-172, roof/boss x>=-220 and height 187). The real
    /// zombie (not a screenshot/copy) keeps anim_walk via Zombie::UpdateZombieWalking, which
    /// advances _ground per reanim frame: (_ground[after]-_ground[before]) * 0.01 * mAnimRate
    /// per 100Hz Step, while anim frames advance by mAnimRate/100. WalkIntoHouse forces
    /// mPosY=290 and zombie layer row 2 (z=21). R163: State.Y is source mPosY directly
    /// (BoardGeometry.GetZombiePosYBasedOnRow == source Zombie::GetPosYBasedOnRow:
    /// GetPosYBasedOnRow(x+40,row)-30), so these source constants are used unchanged.
    /// r107: the pre-1500 hide is only invisible in the original 800x600 window because
    /// board-relative x is then &lt;= -100. In an expanded (16:9) viewport the visible span
    /// starts at content x=-133, so the same zombie is still on screen when the cutscene
    /// starts. Keep that real actor visible from t=0 there. R163: WalkIntoHouse runs at the
    /// ZombiesWon call, before the cutscene clock, so its terrain placement (row2/y290 and the
    /// pool/fog -80 X shift, or the roof chimney anchor) must apply from t=0 too - the old
    /// wide-only pre-1500 ordinary-position early return showed pool/fog at the lawn door and
    /// jumped -80px at 1510ms. At 4:3 every line stays behaviourally equal.
    /// </summary>
    private void UpdateHouseEntryZombie()
    {
        var doorScene = (_runtime.HouseEntryActive || _runtime.Phase == LevelPhase.Lost) &&
                        HouseGameOverArtForCurrentStage() != null;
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
        // r107: 16:9 keeps the r7 winner visible from cutscene t=0 (the normal actor was just
        // reparented, not removed/replaced). Before 1500ms the original walk-in does not move
        // the board. R163: visibility is the ONLY 16:9 pre-1500 difference - WalkIntoHouse has
        // already run (ZombiesWon is its call site), so the terrain placement below applies
        // from the first visible tick, exactly like the roof chimney branch. 4:3 stays hidden
        // until ShowZombieWalking (ms>1500).
        var wideImmediate = WsOffsetX > 0.01f;
        actor.Visible = ms > 1500 || wideImmediate;
        (float X, int Frame, float Cursor) gait = state.ActiveWalk is { } walk
            ? AdvanceHouseEntryGait(walk, _houseEntryWalkAnimation, _houseEntryWalkStartFrame,
                _houseEntryWalkStartCursor, _houseEntryWalkStartX, _houseEntryWalkRate, animTicks, moveTicks)
            : (X: _houseEntryWalkStartX, Frame: _houseEntryWalkStartFrame, Cursor: _houseEntryWalkStartCursor);
        var x = gait.X;
        state.X = x;
        state.WalkFrame = gait.Frame;
        state.WalkFrameCursor = gait.Cursor;
        state.WalkDeltaX = 0f;
        // R143/R163 WalkIntoHouse (Zombie.cpp 9641-9710): terrain/type-specific entry.
        // Source sets mPosY=290 (day/night/pool/fog) or mPosY=250 (roof), and State.Y is
        // source mPosY directly (BoardGeometry.GetZombiePosYBasedOnRow = source
        // Zombie::GetPosYBasedOnRow = GetPosYBasedOnRow(x+40,row)-30; ActorSprite adds only
        // the source visual-root offset). R143's extra -40 was a wrong origin conversion: it
        // drew the roof chimney winner 40px too high (floating above the cap) and the
        // door walker 40px above the source door line. Use the source values as-is.
        var terrain = _plan.Terrain;
        var roofChimney = terrain == TerrainKind.Roof;
        var poolStage = BoardGeometry.HasPool(terrain); // Pool and Fog (StageHasPool), not roof.
        var legacy = state.Definition.LegacyId;
        var gargantuar = legacy is "GARGANTUAR" or "REDEYE_GARGANTUAR";
        var football = legacy == "FOOTBALL_ZOMBIE";
        var zamboni = legacy == "ZOMBONI";
        var polevaulter = legacy == "POLE_VAULTING_ZOMBIE";
        float sourceX; var sourceY = 290f; int entryZ;
        if (roofChimney)
        {
            // Roof/Boss: fixed chimney anchor, never ordinary walking into the door.
            sourceX = -180f; sourceY = 250f;
            if (gargantuar) sourceY += 5f;
            else if (football) sourceX -= 14f;
            else if (zamboni) sourceX -= 28f;
            state.Altitude = HouseEntryChimneyAltitude(ms);
            entryZ = RowBandZ.Grave(0); // source MakeRenderOrder(GRAVE_STONE,0,2) port layer
        }
        else
        {
            sourceX = x;
            if (gargantuar) sourceY += 30f;
            else if (zamboni) sourceY += 15f;
            if (poolStage) sourceX -= football ? 10f : 80f;
            entryZ = RowBandZ.At(2, RowBandZ.HouseEntryZombieSlot); // ZOMBIE,row2,0
        }
        state.Row = roofChimney ? 0 : 2;
        state.X = sourceX;
        state.Y = sourceY;
        var roofIdle = roofChimney && !polevaulter && actor.Sprite?.Body?.HasTrack("anim_idle") == true;
        // Reparented under the per-terrain clip Control: actor-local x = board x - clip left.
        var localPosition = new Vector2(sourceX - _houseEntryClip.Position.X, sourceY - _houseEntryClip.Position.Y);
        if (!actor.Visible)
        {
            actor.Position = localPosition;
            actor.ZIndex = entryZ; // source slot while hidden and visible
            return;
        }
        actor.SyncVisualFrame();
        if (roofIdle) ApplyRoofHouseEntryIdle(actor, animTicks);
        actor.Position = localPosition;
        actor.ZIndex = entryZ;
    }

    /// <summary>R143 Zombie::UpdateZombieChimney (9633-9639): source curve is the INT-returning
    /// PvzpAnimateCurve(4000,5000,t,200,0,CURVE_EASE_IN): clamp progress, warp t², round to int.</summary>
    private static float HouseEntryChimneyAltitude(int cutsceneMs)
    {
        var progress = Math.Clamp((cutsceneMs - 4000) / 1000f, 0f, 1f);
        var warped = progress * progress; // PvzpCurveQuad (CURVE_EASE_IN)
        var value = 200f + (0f - 200f) * warped;
        return (int)MathF.Floor(value + 0.5f);
    }

    /// <summary>R143 roof WalkIntoHouse PlayZombieReanim("anim_idle", LOOP, 0, 15.0f).
    /// ActorSprite normally plays the forced walk gait; for the roof chimney winner override
    /// only the body clip, deterministically from cutscene ticks (same loop span formula as
    /// the original reanimation clock). Head/attachments and all other terrain are untouched.</summary>
    private static void ApplyRoofHouseEntryIdle(Actor actor, int elapsedTicks)
    {
        var sprite = actor.Sprite;
        var body = sprite?.Body;
        if (sprite == null || body == null || !body.HasTrack("anim_idle")) return;
        sprite.PlayBody("anim_idle", true, 1f);
        body.AutoAdvance = false;
        var count = Math.Max(1f, body.CurrentAnimation?.FrameCount ?? 1f);
        var span = Math.Max(1f, count - 1f);
        var cursor = elapsedTicks * 15f / 100f * (span / count);
        cursor %= span;
        if (cursor < 0f) cursor += span;
        body.SeekFramePosition(cursor);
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
        string? InteriorOverlay, Vector2 InteriorPosition, string Mask, Vector2 MaskPosition);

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
        // r116 BACKGROUND_3_POOL: interior overlay (-171,241), mask (-172,234)
        // (GOTY Board.cpp DrawHouseDoorBottom/DrawHouseDoorTop 6686-6709).
        TerrainKind.Pool => new HouseGameOverArt(
            "background3_gameover_interior_overlay.png", new Vector2(-171f, 241f),
            "background3_gameover_mask.png", new Vector2(-172f, 234f)),
        // r141 BACKGROUND_4_FOG: Board::DrawHouseDoorBottom 6693 interior overlay (-172,246),
        // DrawHouseDoorTop 6705 mask (-173,133).
        TerrainKind.Fog => new HouseGameOverArt(
            "background4_gameover_interior_overlay.png", new Vector2(-172f, 246f),
            "background4_gameover_mask.png", new Vector2(-173f, 133f)),
        // W5 M1 BACKGROUND_5_ROOF: Board::DrawHouseDoorBottom 6686-6696 has no roof case
        // (nothing painted before the zombies). DrawHouseDoorTop 6706 draws
        // IMAGE_BACKGROUND5_GAMEOVER_MASK at (-220,81); R162: BACKGROUND_6_BOSS (5-10 night
        // roof) uses IMAGE_BACKGROUND6_GAMEOVER_MASK at the same (-220,81) - see
        // HouseGameOverArtForCurrentStage (the night bitmap is a separate palette).
        TerrainKind.Roof => new HouseGameOverArt(
            null, Vector2.Zero, "background5_gameover_mask.png", new Vector2(-220f, 81f)),
        _ => null,
    };

    /// <summary>R162: 5-10 is BACKGROUND_6_BOSS = night roof (LevelDefinition.Background). Its
    /// door mask is IMAGE_BACKGROUND6_GAMEOVER_MASK at the same (-220,81) as BACKGROUND_5_ROOF
    /// (Board.cpp 6704-6705) but a separate night-palette bitmap - never the day bg5 mask.</summary>
    private bool IsNightRoofBackground =>
        _plan.Terrain == TerrainKind.Roof &&
        (string.Equals(_definition.Background?.Id, "BACKGROUND_6_BOSS", StringComparison.OrdinalIgnoreCase) ||
         _definition.Background?.Night == true ||
         string.Equals(_definition.Background?.Texture, "background6.jpg", StringComparison.OrdinalIgnoreCase));

    /// <summary>R162: source Board::Draw gives the DOOR_MASK render item a terrain-specific z:
    /// roof uses MakeRenderOrder(GRAVE_STONE, 0, 4); all other stages use
    /// MakeRenderOrder(GRAVE_STONE, 3, 2). The compressed row band maps that to
    /// Grave(0)+4 for roof (just above the roof winner at Grave(0)) and Grave(3)+2 elsewhere.</summary>
    private int HouseDoorMaskZ =>
        _plan.Terrain == TerrainKind.Roof ? RowBandZ.Grave(0) + 4 : RowBandZ.Grave(3) + 2;

    /// <summary>Door art for the current background type: roof defaults to the day bg5 mask,
    /// night roof (BACKGROUND_6_BOSS) overrides it with the bg6 palette mask.</summary>
    private HouseGameOverArt? HouseGameOverArtForCurrentStage()
    {
        var art = HouseGameOverArtFor(_plan.Terrain);
        if (art is { } value && IsNightRoofBackground)
            return value with { Mask = "background6_gameover_mask.png" };
        return art;
    }

    /// <summary>Board::DrawHouseDoorTop: masks the zombie exiting into the house, by background type.</summary>
    private void DrawHouseDoorTop(CanvasItem canvas)
    {
        if (!(_runtime.HouseEntryActive || _runtime.Phase == LevelPhase.Lost) ||
            HouseGameOverArtForCurrentStage() is not { } art)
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
        // v1.0.27 C09: 1051 CutScene::UpdateZombiesWon 1459-1468 creates REANIM_ZOMBIESWON;
        // the retail asset ships one ZombiesWon reanim per language and the ONLY difference
        // between the two JSONs is the image: ZombiesWon.json -> ZombiesWon_cn_rgba.png (CN
        // green art) / ZombiesWon_en.json -> ZombiesWon_en_rgba.png ("THE ZOMBIES ATE YOUR
        // BRAINS!"). Same 564x468 size and identical keyframes, so picking the definition by
        // locale is the whole fix; the EN player used to show the CN art.
        var reanimName = _loc.IsChinese ? "ZombiesWon" : "ZombiesWon_en";
        var source = _assets.Reanim(reanimName) ?? _assets.Reanim("ZombiesWon");
        if (source == null)
        {
            _assets.Warnings.Add($"ZombiesWon reanim missing ({reanimName}); house-entry brain screen disabled");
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
            GD.Print($"LEVEL ZombiesWon cutscene reanim ready reanim={reanimName} tracks={cutsceneDefinition.Tracks.Count} " +
                     $"fps={cutsceneDefinition.Fps} images={string.Join(",", cutsceneDefinition.ImageFiles.Values)} pos=(-220,0)");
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

        // r107: the green ZOMBIES ATE YOUR BRAINS! reanim is an 800-wide screen-space art
        // (its art centre is at local x~404.9, designed to sit on the 4:3 screen centre).
        // In 4:3 the board-shift layer is +220 and the old fixed -220 cancelled it exactly.
        // In 16:9 the visual board shift is clamped by StageShiftFor (220 -> 87), so keeping
        // the fixed -220 pushed the art to content-local -133 = screen x 0: the text was
        // off-centre to the left by the whole side band. Anchor it so layer+reanim = 0 in
        // every layout (4:3 -220 stays exactly the original value; 16:9 uses -87).
        // v1.0.27 C01: node position is the un-shaken base only. The 1051 shake is NOT a
        // translation of the whole reanim: CutScene::UpdateZombiesWon sets
        // SetShakeOverride("ZombiesWon",1.0) at t=7000 / 0.0 at t=8000; the track instance
        // is sampled once per 100 Hz Reanimation::Update and DrawTrack adds mShakeX/Y as
        // the final matrix translation of that ONE track. The runtime already rolled those
        // 100 (x,y) pairs from an isolated clone of its RNG; draw them here while the
        // fullscreen/dark layer stays put. After 8000 the final offset is held until the
        // anim_screen layer hides the track at LostTimeEnd.
        var position = new Vector2(-_zombiesWonLayer.Position.X, 0f);
        _zombiesWonReanim.Position = position;
        var shake = new Vector2(_runtime.HouseEntryShakeX, _runtime.HouseEntryShakeY);
        if (!MenuSettings.ScreenShakeEnabled)
            shake = Vector2.Zero; // r114 accessibility: timeline/draw values stay rolled.
        _zombiesWonReanim.SetTrackShakeOffset("ZombiesWon", shake.X, shake.Y);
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
            canvas.DrawRect(WsFullView(), new Color(0f, 0f, 0f, a));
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
        // r108: GameOverDialog is click-only again (no drag state / offset).
        var survival = _runtime.IsSurvivalMode;
        var lastStand = _runtime.IsLastStandMode;
        var special = survival || lastStand;
        // Original GameOverDialog(message, true) for survival: header=challenge name, non-empty
        // body -> CalcSize grows the dialog; the footer TRY_AGAIN / MAIN MENU stay at their
        // fixed source rects. Use the space above those buttons for the original R173 message.
        var dialogRect = special ? new Rect2(240f, 108f, 320f, 319f) : GameOverDialogRect;
        DrawNativeDialogFrame(canvas, dialogRect);
        // v1.0.27 C10: 1051 LawnDialog ctor 52 sets the header font FONT_DWARVENTODCRAFT24
        // (24 px) for every dialog including GameOverDialog (LawnDialog.cpp 441-470). The CN
        // pak localizes that face to its 24 px CN header font (cn24b, same choice as the
        // r165 LawnConfirmDialog HEADER / CreditScreen LawnDialog headers). The old cn36 was
        // 1.5x too large: audit measured the CN title ink 142x31 px vs 1051 93x20 px.
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn24b") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var title = survival
            ? (_loc.Text(_runtime.SurvivalDefinition?.NameKey ?? string.Empty, _runtime.Definition.DisplayName) ?? string.Empty).Trim()
            : lastStand
                ? (_loc.Text("LAST_STAND", _runtime.Definition.DisplayName) ?? string.Empty).Trim()
            : (_loc.Text("GAME_OVER", _loc.IsChinese ? "游戏结束" : "GAME OVER") ?? "").Trim();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialogRect.Position.X + dialogRect.Size.X * 0.5f;
        // contentInsets.top 35+15 (empty message) + 45 + ascent 27 = local baseline 122.
        var baseline = special ? dialogRect.Position.Y + 76f : GameOverDialogRect.Position.Y + 122f;
        // v1.0.27 C10 + v1.1.8 v118-fonts: cn24b is the documented CN LawnDialog header
        // face and now uses the B31/v1.1.7 header rule (24/26 scale, 10px left of centre).
        // Long survival challenge names still shrink to fit the 320px dialog.
        var titleScale = _loc.IsChinese ? CnDialogTitleScale : 1f;
        if (special && titleFont != null)
        {
            var measured = titleFont.Measure(title, 1f);
            if (measured * titleScale > dialogRect.Size.X - 40f)
                titleScale = MathF.Max(0.55f, (dialogRect.Size.X - 40f) / measured);
        }
        GameOverLastTitle = title;
        GameOverLastBody = string.Empty;
        // v1.0.27 C10: 1051 CN headers are plain gold glyphs (no black outline): the original
        // reference f12943_gameover.png shows regular ~24px CN ink, 93x20 px. Draw both locales
        // with the native font fill only (the old CN-only 1px black outline thickened cn36).
        DrawFontBaselineCentered(canvas, titleFont, title,
            centerX - (_loc.IsChinese ? CnDialogTitleShiftX : 0f), baseline, titleScale, ink);
        if (special)
        {
            // CutScene::UpdateZombiesWon LostTimeEnd: GameOverDialog(SURVIVAL_DEATH_MESSAGE, true)
            // with {FLAGS} = Pluralize(GetSurvivalFlagsCompleted(), ONE_FLAG, COUNT_FLAGS).
            var flags = lastStand ? _runtime.LastStandFlagsCompleted : _runtime.SurvivalFlagsCompleted;
            var flagsWord = flags == 1 ? _loc.Text("ONE_FLAG", "1 flag")
                : _loc.Text("COUNT_FLAGS", "{COUNT} flags").Replace("{COUNT}", flags.ToString());
            var deathTemplate = lastStand
                ? _loc.Text("LAST_STAND_DEATH_MESSAGE", "You survived for {FLAGS}!!")
                : _loc.Text("SURVIVAL_DEATH_MESSAGE", "You survived for {FLAGS}");
            var death = (deathTemplate.Replace("{FLAGS}", flagsWord) ?? string.Empty).Trim();
            GameOverLastBody = death;
            var bodyFont = _loc.IsChinese
                ? _assets.Font("cn19") ?? _loc.HintFont ?? _assets.Font("cn15") ?? _loc.SmallFont ?? _fontSmall
                : _assets.Font("BrianneTod16") ?? _loc.SmallFont ?? _fontSmall;
            if (bodyFont != null && death.Length > 0)
            {
                var lines = WrapChooserDialogText(bodyFont, death, dialogRect.Size.X - 44f)
                    .Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
                var lineHeight = Math.Max(1, bodyFont.LineHeight);
                var bodyTop = dialogRect.Position.Y + 94f;
                for (var i = 0; i < lines.Count; i++)
                {
                    bodyFont.DrawCentered(canvas, lines[i],
                        new Vector2(centerX, bodyTop + (i + 0.5f) * lineHeight), 1f, ink);
                }
            }
            GD.Print($"LEVEL survival gameover title={title} body={death.Replace("\n", " ")} flags={flags} dialog={dialogRect.Position.X},{dialogRect.Position.Y},{dialogRect.Size.X},{dialogRect.Size.Y}");
        }
        else if (_runtime.IZombieActive)
        {
            // v1.0.28 I,Zombie src ZombiesWon(nullptr): I_ZOMBIE_DEATH_MESSAGE, or the ENDLESS
            // variant ENDLESS_PUZZLE_DEATH_MESSAGE with {STREAK}=mSurvivalStage (completed).
            var izDeathKey = _runtime.IsIZombieEndless ? "ENDLESS_PUZZLE_DEATH_MESSAGE" : "I_ZOMBIE_DEATH_MESSAGE";
            var izFallback = _runtime.IsIZombieEndless
                ? "You made it to a streak of {STREAK}" : "You lost all your zombies!";
            var izDeathText = (_loc.Text(izDeathKey, izFallback) ?? string.Empty)
                .Replace("{STREAK}", Math.Max(0, _runtime.IZombieStage).ToString()).Trim();
            if (izDeathText.Length > 0)
            {
                var bodyFont = _loc.IsChinese ? (_loc.HintFont ?? _fontSmall ?? titleFont) : (_fontSmall ?? titleFont);
                var bodyBaseline = baseline + (_loc.IsChinese ? 32f : 30f);
                if (_loc.IsChinese)
                    DrawFontBaselineCenteredWithOutline(canvas, bodyFont, izDeathText, centerX, bodyBaseline, 0.9f, ink, Colors.Black, 1);
                else
                    DrawFontBaselineCentered(canvas, bodyFont, izDeathText, centerX, bodyBaseline, 0.85f, ink);
            }
        }
        else if (_runtime.IsVasebreakerEndless)
        {
            // Board.cpp 5113-5137: endless Scary Potter GameOverDialog body is
            // ENDLESS_PUZZLE_DEATH_MESSAGE with {STREAK}=mSurvivalStage (completed stages).
            var deathKey = "ENDLESS_PUZZLE_DEATH_MESSAGE";
            var deathText = _loc.Text(deathKey, "You made it to a streak of {STREAK}")
                .Replace("{STREAK}", Math.Max(0, _runtime.ScaryPotterClearedStages).ToString()).Trim();
            if (deathText.Length > 0)
            {
                var bodyFont = _loc.IsChinese ? (_loc.HintFont ?? _fontSmall ?? titleFont) : (_fontSmall ?? titleFont);
                var bodyBaseline = baseline + (_loc.IsChinese ? 32f : 30f);
                if (_loc.IsChinese)
                    DrawFontBaselineCenteredWithOutline(canvas, bodyFont, deathText, centerX, bodyBaseline, 0.9f, ink, Colors.Black, 1);
                else
                    DrawFontBaselineCentered(canvas, bodyFont, deathText, centerX, bodyBaseline, 0.85f, ink);
            }
        }

        var mouse = GetLocalMousePosition();
        var tryAgain = (_loc.Text("TRY_AGAIN", _loc.IsChinese ? "再次尝试" : "Try Again") ?? "").Trim();
        var mainMenu = (_loc.Text("MAIN_MENU_BUTTON", _loc.IsChinese ? "主菜单" : "Main Menu") ?? "").Trim();
        var tryHover = GameOverTryAgainRect.HasPoint(mouse);
        var menuHover = GameOverMenuRect.HasPoint(WsRightHud(mouse));
        DrawStoneButton(canvas, GameOverTryAgainRect, tryAgain, _pauseLeftHeld && tryHover, tryHover);
        // LawnDialog.cpp:533-538: mMenuButton is resized to 635-mX,-10-mY in dialog-local
        // coordinates, i.e. screen (635,-10); it stays at the screen top-right while dragging.
        canvas.DrawSetTransform(Vector2.Zero);
        // r104: the GameOver MAIN MENU stone stays pinned to the screen's top-right edge.
        canvas.DrawSetTransform(new Vector2(WsOffsetX, 0f));
        DrawStoneButton(canvas, GameOverMenuRect, mainMenu, _pauseLeftHeld && menuHover, menuHover);
        canvas.DrawSetTransform(Vector2.Zero);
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
                $"{identity.ActorArtCacheScaleY}:{identity.ActorArtCacheOriginX}:{identity.ActorArtCacheOriginY}:mirror={identity.MirrorX}");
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
            if (identity.MirrorX)
            {
                _plantCursorGhost.ApplyMirrorXInPlace();
                _plantGridPreview.ApplyMirrorXInPlace();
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
        var won = _runtime != null && _runtime.Phase == LevelPhase.Won && !_runtime.AdventureReplaySkipsAwardScreen;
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

    /// <summary>R75 REVIEW13-VIS-01 / CursorObject.cpp 323 + Plant.cpp 3538-3580:
    /// the planting-cell preview calls PlantDrawHeightOffset(board, plant=null, seed, gridX, gridY),
    /// adding PlantFlowerPotHeightOffset(seed,1) when this cell holds a live FlowerPot and the
    /// selected seed is not FLOWERPOT itself. The held cursor follows board=null static offset;
    /// only the cell ghost uses this board-aware value (Cabbage 340→335, Chomper 235→225).
    /// </summary>
    private float PlantCursorCellHeightOffset(string actorId, int gridX, int gridY, float staticHeight)
    {
        _actorCatalog ??= ActorCatalog.LoadEmbedded();
        if (!ActorId.TryParse(actorId, out var key) || !_actorCatalog.TryGet(key, out var definition) ||
            definition.HasComponent("flowerpot"))
            return staticHeight;
        var hasPot = _bridge is ActorSceneBridge liveBridge && liveBridge.HasFlowerPotAt(gridX, gridY);
        return FlowerPotRules.PlantDrawHeightOffsetWithPot(staticHeight, hasPot, false, definition.FlowerPotHeightOffsetY);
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
        {
            ApplyFirstAidHoverTarget(0);
            return;
        }
        var selected = _runtime.SelectedCard;
        // r141 4-5: CURSOR_TYPE_PLANT_FROM_USABLE_COIN draws the same ghost + grid preview
        // (CursorObject::Draw case CURSOR_TYPE_PLANT_FROM_USABLE_COIN). The hidden seed bank
        // (SlideOffsetY == -87) must not disable that cursor.
        var usableInHand = _runtime.UsableSeedInHand;
        var active = !_paused && _runtime.Phase == LevelPhase.Battle && !_runtime.HouseEntryActive &&
                     _runtime.LevelAwardFadeAlpha <= 0.001f &&
                     (usableInHand || (selected >= 0 && selected < _runtime.BattleCards.Count &&
                      _runtime.SeedBankSlideOffsetY > -70f));
        if (!active)
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            ApplyFirstAidHoverTarget(0);
            return;
        }

        var seedId = usableInHand ? _runtime.UsableSeedInHandId : _runtime.BattleCards[selected].CardId;
        var actorId = usableInHand ? _runtime.UsableSeedInHandActorId : _runtime.BattleCards[selected].ActorId;
        // R150 P49: holding an Imitater shows the chosen target's held-plant ghost and its
        // target placement-cell preview; grid validity already uses target rules.
        var imitaterGhostTarget = usableInHand ? string.Empty : _runtime.BattleCards[selected].ImitaterTargetId;
        if (!string.IsNullOrEmpty(imitaterGhostTarget) &&
            _packetRenderer.CardCatalog.TryGet(imitaterGhostTarget, out var imitaterTargetIdentity))
        {
            seedId = imitaterTargetIdentity.Id;
            if (!_bridge.TryGetActorIdForSeed(imitaterTargetIdentity.SeedIndex, out actorId))
                actorId = _runtime.BattleCards[selected].ActorId;
        }
        if (!_packetRenderer.CardCatalog.TryGet(seedId, out var identity))
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            ApplyFirstAidHoverTarget(0);
            return;
        }
        // Standard plant cards (plants.json) and cached-pose reanim cards (EXPLODE_O_NUT)
        // both show the held idle plant and the translucent planting-cell ghost.
        var isReanimCard = !identity.IsPlant && identity.ArtKind == CardArtKind.Reanim &&
                           !string.IsNullOrWhiteSpace(identity.Reanim);
        // v1.1.0 SEED_LEFTPEATER: non-plant Actor-backed identity (hidden plant, cards.json)
        // whose cursor ghost and placement preview use the cached REPEATER pose mirrored.
        var isActorCard = !identity.IsPlant && identity.ArtKind == CardArtKind.Actor &&
                          !string.IsNullOrWhiteSpace(identity.ActorId);
        if (!identity.IsPlant && !isReanimCard && !isActorCard)
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            ApplyFirstAidHoverTarget(0);
            return;
        }
        EnsurePlantPose(identity, actorId);
        if (!string.IsNullOrEmpty(imitaterGhostTarget))
        {
            // R151 V-F5: Imitater variation of target cached frames is washed-out (LESS for
            // the five source exceptions); ordinary target cards remain untouched.
            var lessWashed = imitaterGhostTarget is "HYPNOSHROOM" or "SQUASH" or "POTATOMINE" or "GARLIC" or "LILYPAD"
                or "HYPNO_SHROOM" or "POTATO_MINE" or "LILY_PAD";
            _plantCursorGhost.ApplyImitaterCopyFilter(lessWashed);
            _plantGridPreview.ApplyImitaterCopyFilter(lessWashed);
        }
        else
        {
            // R152 N-01: EnsurePlantPose may reuse the ordinary card's identical target pose
            // key after an Imitater ghost; explicitly clear the washed material every time a
            // non-Imitater/ordinary card owns these views.
            _plantCursorGhost.ClearImitaterCopyFilter();
            _plantGridPreview.ClearImitaterCopyFilter();
        }
        if (!_plantCursorGhost.IsConfigured)
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            ApplyFirstAidHoverTarget(0);
            return;
        }

        var mouse = forcedMouse ?? _demoPointer ?? GetLocalMousePosition();
        // r107: the cursor/preview may draw over the whole real visible span (content-local
        // (-133,0,1066,600) at 16:9). The old 0..800 x 0..600 test hid the held-plant ghost
        // (and the shovel/hammer cursors) in the wide side bands. At 4:3 WsSpan() is exactly
        // the original (0,0,800,600) rectangle, so nothing changes there.
        if (!WsSpan().HasPoint(mouse))
        {
            _plantCursorGhost.Visible = false;
            _plantGridPreview.Visible = false;
            ApplyFirstAidHoverTarget(0);
            return;
        }

        // CursorObject::Update: mX = mouseX - 25, mY = mouseY - 35; DrawSeedType adds
        // (-10, heightOffset - 25 [+30 flying]) in the original 800x600 board space.
        // Use the CardCatalog id directly: non-Actor cards (EXPLODE_O_NUT) are not in plants.json.
        var seedKey = identity.Id;
        var plantHeightOffset = PlantCursorHeightOffset(actorId);
        var drawOffset = PlantCursorDrawOffset(seedKey, plantHeightOffset);
        _plantCursorGhost.SetPosePosition(mouse + new Vector2(-25f, -35f) + drawOffset);
        _plantCursorGhost.Visible = true;

        // CursorPreview::Update: grid = PlantingPixelToGridX/Y(mouse); show only when
        // Board::CanPlantAt(gridX, gridY, seed) == PLANTING_OK.
        var gridX = -1;
        var gridY = -1;
        var pointerBoardBottom = _plan.Terrain is TerrainKind.Pool or TerrainKind.Fog
            ? BoardY + _plan.Rows * BoardGeometry.RowHeightPool
            : BoardY + _plan.Rows * CellHeight;
        if (mouse.X >= BoardX && mouse.X < BoardX + BoardGeometry.Columns * CellWidth &&
            mouse.Y >= BoardY && mouse.Y < pointerBoardBottom)
        {
            gridX = BoardGeometry.PixelToGridX((int)MathF.Floor(mouse.X));
            gridY = BoardGeometry.PixelToGridY((int)mouse.X, (int)MathF.Floor(mouse.Y), _plan.Terrain, _plan.Rows);
        }
        // 1051 Board::UpdateCursor 3258-3279: while holding WALL_NUT/TALL_NUT (or the analogous
        // PUMPKIN branch), highlight the replaceable same-type plant when CanPlantAt()==OK.
        // The Imitater card resolves to its copied target type in FirstAidHoverHandle.
        var firstAidHover = gridX >= 0 && gridY >= 0
            ? (usableInHand
                ? _runtime.FirstAidHoverHandle(_runtime.UsableSeedInHandActorId, gridX, gridY)
                : _runtime.FirstAidHoverHandle(_runtime.BattleCards[selected], gridX, gridY))
            : 0;
        ApplyFirstAidHoverTarget(firstAidHover);
        if (gridX >= 0 && gridY >= 0 &&
            (usableInHand ? _runtime.CanPlantUsableSeedAt(gridX, gridY) : _runtime.CanPlantSelectedAt(gridX, gridY)))
        {
            // CursorPreview::Update uses GridToPixelX/Y (original mY=rowY, r60) and Draw
            // applies PlantDrawHeightOffset(board=null, plant=null, seed): both the live
            // ActorSprite and this cached pose therefore sit at rowY+plantHeightOffset.
            // Go through SetPosePosition so the cached-frame origin delta (P_05: cacheOrigin
            // 32,32 minus the 20 px cache padding = +12,+12 at scale .8) matches ActorSprite.
            var cellHeightOffset = PlantCursorCellHeightOffset(actorId, gridX, gridY, plantHeightOffset);
            var cell = new Vector2(BoardGeometry.GridToPixelX(gridX),
                BoardGeometry.GridToPixelY(gridX, gridY, _plan.Terrain) + cellHeightOffset);
            // r107: draw the translucent grid ghost in the top board band of its current row
            // (above that row's grave; row 5 needs the higher band above all pool actors).
            _plantPreviewLayer.ZIndex = PlantPreviewZForRow(gridY);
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
        // v1.0.21 Raining Seeds has GetNumSeedsInBank()==0 and no bank: extra width 0 (x=456) and
        // a fixed y=0 shovel bank just like Scary Potter's hidden-bank show.
        // Board::GetShovelButtonRect 1306-1313: Slot Machine forces x=600 (the special slot
        // ban is followed by IsSlotMachineLevel() || IsSquirrelLevel() -> aRect.mX=600).
        var x = _runtime.SlotMachineActive
            ? 600f
            // v1.0.28 M01: 1051 Board::GetShovelButtonRect 1307-1315 uses GetSeedBankExtraWidth(),
            // which is driven by mSeedBank->mNumPackets. Board::InitLevel 1425 sets mNumPackets =
            // GetNumSeedsInBank(); HasConveyorBeltSeedBank 8805-8807 returns 10, so a conveyor
            // level always has extra width 153 -> shovel rect x = 456 + 153 = 609. The old port
            // passed BankSlotCount(), whose conveyor branch read Presentation.SeedBankSlots (<=6),
            // so the shovel was drawn and hit-tested at 456 on top of the belt (EN 1051 original
            // screenshot orig_04_invis_battle.png shows the shovel at x=609, outside the belt).
            : ShovelBankX + (_runtime.RainingSeedsActive ? 0
                : _runtime.IsConveyorActive ? SeedBankExtraWidth(10)
                : SeedBankExtraWidth(BankSlotCount()));
        // GetShovelButtonRect has y=0; the battle HUD bank slides down from -87 during the
        // cutscene, but the intro shovel tutorial / 4-5 hidden-bank shovel draw at (x,0).
        var y = _runtime.Phase == LevelPhase.Intro || _runtime.ScaryPotterActive || _runtime.RainingSeedsActive
            ? 0f : _runtime.SeedBankSlideOffsetY;
        return new Rect2(x, y, ShovelBankWidth, ShovelBankHeight);
    }

    /// <summary>CutScene::ShowShovel 的通用结果显示条件：战斗阶段 + profile 有 SHOVEL + 关卡 showShovel 开关 + HUD 已滑入。</summary>
    private bool IsShovelButtonVisible()
    {
        if (!_runtime.ShovelAvailable || _runtime.HouseEntryActive)
            return false;
        // r141 4-5: the seed bank stays off-screen (mSunMoney 0), but ShowShovel() includes
        // ScaryPotter and mShowShovel is true, so the shovel bank is visible at its fixed y=0.
        if (_runtime.Phase == LevelPhase.Battle && (_runtime.ScaryPotterActive || _runtime.RainingSeedsActive))
            return true;
        if (_runtime.Phase == LevelPhase.Battle)
            return _runtime.SeedBankSlideOffsetY > -70f;
        if (_runtime.Phase == LevelPhase.Intro)
            return _definition.Presentation?.ShowShovelInIntro == true;
        return false;
    }

    /// <summary>R148 P48 CursorObject::Draw CURSOR_TYPE_COBCANNON_TARGET: IMAGE_COBCANNON_TARGET
    /// when y>=80. CursorObject::Update (1051 CursorObject.cpp 61-62) sets the cursor origin to
    /// (mouseX-25, mouseY-35), GameObject::BeginDraw (GameObject.cpp 17-24) translates by it, and
    /// CursorObject::Draw 208 draws the cel at (-11,+7) -> cel top-left = mouse+(-36,-28)
    /// (the old port only applied (-11,+7), shifting the reticle by (+25,+35)).
    /// The cursor is active while runtime holds the READY
    /// cannon handle; left click is handled by the runtime's delayed target state.</summary>
    private void UpdateCobCannonCursorPreview(Vector2? forcedMouse = null)
    {
        if (_cobCannonCursorSprite is null) return;
        var active = _runtime.CobCannonTargeting && _runtime.Phase == LevelPhase.Battle && !_paused &&
                     !_runtime.HouseEntryActive && _runtime.LevelAwardFadeAlpha <= 0.001f;
        var mouse = forcedMouse ?? _demoPointer ?? GetLocalMousePosition();
        if (!active || !WsSpan().HasPoint(mouse) || mouse.Y < 80f)
        {
            _cobCannonCursorSprite.Visible = false;
            return;
        }
        // 1051 CursorObject::Update (-25,-35) + DrawImageCel(-11,7) = (-36,-28) from the mouse.
        _cobCannonCursorSprite.Position = mouse + new Vector2(
            CobCannonRules.TargetTopLeftOffsetX, CobCannonRules.TargetTopLeftOffsetY);
        _cobCannonCursorSprite.Visible = true;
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
        // r107: the cursor/preview may draw over the whole real visible span (content-local
        // (-133,0,1066,600) at 16:9). The old 0..800 x 0..600 test hid the held-plant ghost
        // (and the shovel/hammer cursors) in the wide side bands. At 4:3 WsSpan() is exactly
        // the original (0,0,800,600) rectangle, so nothing changes there.
        if (!WsSpan().HasPoint(mouse))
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
        _hammerCursorLayer = new Node2D { Name = "HammerCursorLayer", ZIndex = LevelLayerZ.HammerCursor, ProcessMode = ProcessModeEnum.Always };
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
                     !_runtime.HouseEntryActive && _runtime.LevelAwardFadeAlpha <= 0.001f &&
                     // B24 1051 SeedPacket::MouseDown 811-817 + CursorObject::Draw 177-200:
                     // selecting a seed packet or shovel switches the cursor away from HAMMER,
                     // so the hammer reanim must not draw while a plant/tool is held.
                     _runtime.SelectedCard < 0 && !_runtime.ShovelSelected;
        if (!active)
        {
            _hammerCursor.Visible = false;
            return;
        }
        var mouse = forcedMouse ?? _demoPointer ?? GetLocalMousePosition();
        // r107: the cursor/preview may draw over the whole real visible span (content-local
        // (-133,0,1066,600) at 16:9). The old 0..800 x 0..600 test hid the held-plant ghost
        // (and the shovel/hammer cursors) in the wide side bands. At 4:3 WsSpan() is exactly
        // the original (0,0,800,600) rectangle, so nothing changes there.
        if (!WsSpan().HasPoint(mouse))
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

    /// <summary>v1.1.3 V113-firstaid: exclusive Plant::mHighlighted target for the held seed card
    /// (0 = none). Mirrors ApplyShovelHoverTarget so the previous plant is always cleared.</summary>
    private void ApplyFirstAidHoverTarget(int handle)
    {
        if (handle == _firstAidHoverHandle)
            return;
        if (_firstAidHoverHandle != 0)
            _bridge.SetPlantHighlight(_firstAidHoverHandle, false);
        _firstAidHoverHandle = handle;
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
        if (nuts.Count == 0 && _bowlingNutNodes.Count == 0)
            return;
        var alive = _aliveViewIds;
        alive.Clear();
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
            // 1051 Plant.cpp:2759-2765: GIANT_WALLNUT (Wall-nut Bowling 2) draws at 2x scale
            // with the source (-76,-64) offset applied on top of the normal nut placement.
            if (nut.Giant)
            {
                player.Scale = new Vector2(2f, 2f);
                player.Position = new Vector2(nut.X - 76f, nut.Y - 3f - 64f);
            }
            else
            {
                player.Scale = Vector2.One;
                player.Position = new Vector2(nut.X, nut.Y - 3f);
            }
            // Original Plant mRenderOrder row band. Relative to the Z44 BowlingNutLayer: row0..5
            // becomes -42..8, effective 7,17,27,37,47,57 (same band as ProjectileRowLayerRules).
            player.ZIndex = nut.RenderRow * LevelLayerZ.RowStride +
                            ProjectileRowLayerRules.ProjectileSlot - _bowlingNutLayer.ZIndex;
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
        // Source sorts the single render list by mRenderOrder. Row bands are already separated by
        // ZIndex; inside one row smaller mX has a larger positive CalcRenderOrder offset and so
        // draws later (on top). Godot breaks equal-Z by sibling order, so keep players ascending
        // by mRenderOrder after the shadow gate (ascending = painted first -> last/top).
        if (nuts.Count > 0)
        {
            var ordered = nuts.Where(n => _bowlingNutNodes.ContainsKey(n.Id))
                .OrderBy(n => n.RenderOrder).ThenBy(n => n.Id).ToList();
            var slot = _bowlingShadowLayer.GetIndex() + 1;
            foreach (var nut in ordered)
            {
                var node = _bowlingNutNodes[nut.Id];
                if (node.GetIndex() != slot)
                    _bowlingNutLayer.MoveChild(node, slot);
                slot++;
            }
        }
    }

    /// <summary>
    /// Plant::DrawShadow generic day branch for rolling nuts (Wallnut.reanim / Explode-o-nut):
    /// IMAGE_PLANTSHADOW 86x36 drawn from its top-left at root+(-3,+51), scale 1, never rotated
    /// by anim_face kx. The root is the same (nut.X, nut.Y - 3) as the nut's ReanimPlayer body.
    /// This layer is the first child of _bowlingNutLayer, so it paints before the bodies.
    /// </summary>
    private void DrawBowlingNutShadows(CanvasItem canvas, int renderRow)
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
            if (nut.RenderRow != renderRow)
                continue;
            if (nut.Giant)
            {
                // 1051 Plant.cpp:3914-3919: giant shadow offset (-33,56) at 1.7 scale.
                var giantTopLeft = new Vector2(nut.X - 33f, nut.Y - 3f + 56f);
                canvas.DrawTextureRect(texture, new Rect2(giantTopLeft, size * 1.7f), false);
            }
            else
            {
                var topLeft = new Vector2(nut.X + config.ShadowOffsetX, nut.Y - 3f + config.ShadowOffsetY);
                canvas.DrawTextureRect(texture, new Rect2(topLeft, size), false);
            }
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
        // R166 evidence probe only (--r166-present-demo with --level=3-2|4-6 --start-phase=battle):
        // drive the real first-time battle runtime to wave 6 and make the one original loot call
        // so TrySpawnModeUnlockPresent drops the real unlock present in the live window. This
        // never sets a profile flag; only a later real present pickup does.
        if (_r166PresentDemo && !_r166PresentDemoRan && _runtime != null && _runtime.Phase == LevelPhase.Battle)
        {
            _r166PresentDemoRan = true;
            MenuSettings.EnsureLoaded();
            MenuSettings.AutoCollect = false;
            _runtime.SetWaveIndexForTest(ModeUnlockRules.MidwaveThreshold + 1);
            _runtime.RequestLootPiece(400f, 300f, 100, PVZGodotZP.Actors.ZombieLootReason.NormalDeath);
            GD.Print($"R166 PRESENT DEMO requested level={_definition.Id} index={_definition.Index} wave={_runtime.WaveIndex}");
        }
        if (_r167AdviceDemo && _r166PresentDemoRan && !_r167AdviceDemoPicked)
        {
            for (var ci = 0; ci < _runtime.Coins.Count; ci++)
            {
                var presentCoin = _runtime.Coins[ci];
                if (!CoinRules.IsModeUnlockPresent(presentCoin.Kind) || presentCoin.Collected || !presentCoin.HitGround ||
                    presentCoin.DisappearCounter < 24)
                    continue;
                var center = new Vector2(presentCoin.X + 40f, presentCoin.Y + 20f);
                if (_runtime.CollectCoinAt(center))
                {
                    _r167AdviceDemoPicked = true;
                    GD.Print($"R167 ADVICE DEMO auto pickup at ({center.X:F0},{center.Y:F0}) landedTicks={presentCoin.DisappearCounter}");
                }
                break;
            }
        }
        _frames++;
        SyncWidescreenStageState();
        SyncHudCollectTargets();
        SyncWidescreenStageBounds();
        SyncHealthOverlayViewLimits();
        AdvanceRuntime(delta);
        // v1.1.3 V113: freeze on-board actor presentation whenever G01 freezes their 100 Hz
        // simulation (1051 Plant::Update 2880-2902 / Zombie::Update 4198-4215 doUpdate gate).
        // Runs before child Actor._Process in this same frame; Battle resumes every player.
        SyncActorAnimationFreeze();
        SyncVasebreakerProgress();
        SyncIZombieProgress();
        TickIZombieAutoDave();
        SyncSurvivalProgress();
        TickSlowModePhaseGuard();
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
            {
                var persisted = PersistLevelCompletion("won");
                if (persisted && _runtime.IsMiniGameMode)
                    ContinueMiniGameAfterWin("won");
                if (persisted && _runtime.IsVasebreakerPuzzleMode)
                    ContinueVasebreakerAfterWin("won");
                if (persisted && _runtime.IZombieActive)
                    ContinueIZombieAfterWin("won");
                if (persisted && _runtime.IsSurvivalMode)
                    ContinueSurvivalAfterWin("won");
                // R165 finished-adventure replay (5-1..5-8): LawnApp::CheckForGameEnd
                // 1453-1466 shows no AwardScreen -> PreNewGame -> next level directly.
                if (persisted && _runtime.AdventureReplaySkipsAwardScreen)
                    ActivateAwardScreenNext("replay-skip");
            }
            ClearCurrentLevelResume(_runtime.Phase == LevelPhase.Won ? "won" : "lost");
        }
        if (!_resumePrompt)
        {
            HandleDemoHooks();
            if (_autoChooser && _runtime.Phase == LevelPhase.Chooser && IsChooserInteractive && !IsChooserStoreOpen)
                ConfirmChooser(AllChooserPool());
        }
        ApplyBoardShift(_runtime.BoardShiftX);
        UpdateDecorNodes();
        SyncSunViews();
        SyncCoinViews();
        SyncScaryPotterViews();
        SyncIZombieViews();
        SyncBowlingNutNodes();
        _bowlingShadowLayer.QueueRedraw();
        foreach (var shadowLayer in _bowlingShadowLayers)
            shadowLayer.QueueRedraw();
        _projectileLayer.QueueRedraw();
        _stageLayer.QueueRedraw();
        QueueFogRedraw();
        QueueStormyRedraw();
        _poolCausticLayer.QueueRedraw();
        foreach (var graveLayer in _graveLayers)
            graveLayer.QueueRedraw();
        foreach (var craterLayer in _craterLayers)
            craterLayer.QueueRedraw();
        foreach (var ladderLayer in _ladderLayers)
            ladderLayer.QueueRedraw();
        foreach (var iceLayer in _iceLayers)
            iceLayer.QueueRedraw();
        SyncFwooshNodes();
        SyncFirePeaNodes();
        SyncFireImpactNodes();
        SyncSplashNodes();
        SyncRainEffectNodes();
        SyncPortalCombatNodes();
        foreach (var shadowLayer in _mowerShadowLayers)
            shadowLayer.QueueRedraw();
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
        _explosionFlashLayer.QueueRedraw();
        // r104: GameOver hover reads GetLocalMousePosition(); keep it repainting like the pause
        // layers so a hover that follows an OS cursor warp is never missed when motion events
        // and the viewport mouse position update land on adjacent frames.
        if (_runtime.Phase == LevelPhase.Lost)
            _gameOverLayer.QueueRedraw();
        UpdatePauseDialogZombie(delta);
        UpdatePlantCursorPreview();
        UpdateIZombieCursorPreview();
        UpdateShovelCursorPreview();
        UpdateCobCannonCursorPreview();
        UpdateHammerCursor();
        UpdateFinalWaveBanner();
        UpdateSlotMachineView();
        UpdateHouseEntryZombie();
        UpdateZombiesWonCutscene();
        UpdateAwardScreenVisuals();
        SyncDaveViews();
        _sodParticles.QueueRedraw();

        StartupFrameCapture.Mark(_runtime.Phase.ToString());
        StartupFrameCapture.Tick(this, delta);
        if (_r167AdviceDemo && !_r167AdviceDemoPicked) _frames = Math.Min(_frames, _screenshotDelayFrames - 1);
        if (_r167AdviceDemo && _r167AdviceDemoPicked && !_r167AdviceDemoCaptured && _runtime.BoardAdviceTallUnlock &&
            _runtime.BoardAdviceTicksRemaining > 0)
        {
            _r167AdviceDemoCaptured = true;
            // The viewport texture still shows the previous rendered frame here; capture on the
            // next frame so the tall advice band is actually in that image.
            _screenshotDelayFrames = _frames + 1;
            GD.Print($"R167 ADVICE DEMO capture queued frame={_frames + 1} key={_runtime.BoardAdviceKey} ticks={_runtime.BoardAdviceTicksRemaining}");
        }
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
        // r104: the visual shift is clamped to the 1400px background coverage in widescreen;
        // the runtime's BoardShiftX value itself (and every test of it) is untouched.
        var visualShift = StageShiftFor(shift);
        // r114: original Board::ShakeBoard offset (mX/mY of the Board widget) for THIS frame.
        // Runtime.ScreenShakeOffset* is already gated by MenuSettings.ScreenShakeEnabled, so a
        // disabled setting or a setting toggled off during pause produces exactly (0,0) here
        // on the next _Process (LevelScene keeps processing while the tree is paused).
        // This is a pure presentation translation: no logical X/Y, hit rect, or saved value
        // reads these layer positions. The per-layer local position of HUD widgets (and
        // pointer conversions relative to the layer) follow the drawn board, as in original.
        var shake = new Vector2(_runtime.ScreenShakeOffsetX, _runtime.ScreenShakeOffsetY);
        var offset = new Vector2(visualShift, 0f) + shake;
        var entityOffset = new Vector2(-StageCameraX + visualShift + shake.X, shake.Y);
        // r128: at rest (normal Battle: camera 0, shift 0, no shake) every layer is already
        // at this offset. Re-assigning ~25 native Position properties per rendered frame was
        // pure marshalling churn, so skip the whole block when both offsets are unchanged.
        if (offset == _lastBoardOffset && entityOffset == _lastEntityOffset)
            return;
        _lastBoardOffset = offset;
        _lastEntityOffset = entityOffset;
        _stageLayer.Position = offset;
        _poolCausticLayer.Position = offset;
        foreach (var shadowLayer in _mowerShadowLayers)
            shadowLayer.Position = offset;
        _mowerLayer.Position = offset;
        // CutScene::UpdateZombiesWon adds REANIM_ZOMBIES_WON at board x=-220 while the
        // board itself is panned +220; the z67 reanim must follow the same board shift
        // (original screen position is 0, i.e. the native green text centred on 800x600).
        _zombiesWonLayer.Position = offset;
        _sodRollLayer.Position = offset;
        _sodParticles.Position = offset;
        _plantPreviewLayer.Position = offset;
        _decorLayer.Position = offset;
        _entityRoot.Position = entityOffset;
        // r141 fog is stage-absolute like EntityRoot: same camera / house-entry shift / shake.
        if (_fogLayer != null)
            _fogLayer.Position = entityOffset;
        if (_stormLayer != null)
            _stormLayer.Position = entityOffset;
        _hudLayer.Position = offset;
        _tooltipLayer.Position = offset;
        _overlayLayer.Position = offset;
        _awardRaysLayer.Position = offset;
        _awardLayer.Position = offset;
        _awardStarsLayer.Position = offset;
        // r114: board-owned layers that the r113 cutscene pan never moved (they are outside
        // the pan's visual language) still follow the Board shake, because the original
        // Board widget translates ALL of Board::DrawGameObjects: wave warning / modal overlay
        // text, cursor preview + cursor objects, whack particle, pickup fade, FinalWave banner.
        // During the loss pan visualShift stays 0 for these layers (unchanged r113 geometry);
        // ScreenShakeOffset is reset to zero at BeginHouseEntry so they come back to rest.
        _waveWarningLayer.Position = shake;
        _plantCursorLayer.Position = shake;
        if (_whackPowLayer != null)
            _whackPowLayer.Position = shake;
        if (_hammerCursorLayer != null)
            _hammerCursorLayer.Position = shake;
        _awardFadeLayer.Position = shake;
        if (_finalWaveBanner != null)
            _finalWaveBanner.Position = new Vector2(0f, 30f) + shake;
    }

    /// <summary>
    /// r114 full-screen explosion flash. Draws one opaque-to-transparent screen rectangle per
    /// live Doom/Ice flash, in request order (oldest first, source-over), over the whole visible
    /// viewport (WsFullView: 800x600 at 4:3, the full 1066x600 / 1920-friendly span at 16:9).
    /// Colours/durations come from ExplosionFlashRules (Doom purple 50 ticks / Ice blue 30 ticks).
    /// Z=69: above all board and HUD content, below pause layers (70+) and the MoreSettingsPage
    /// (3000); the paused frame keeps the frozen alpha exactly like the original frozen board.
    /// Reads MenuSettings.ExplosionFlashEnabled on every draw: OFF paints nothing at all and
    /// does not depend on whether the runtime still holds an in-flight flash (independent of
    /// the ScreenShake gate). No texture / HD asset is read: HD on/off behaves identically.
    /// </summary>
    private void DrawExplosionFlash(CanvasItem canvas)
    {
        if (!MenuSettings.ExplosionFlashEnabled || _runtime.ScreenFlashCount == 0)
            return;
        var span = WsFullView();
        var flashes = _runtime.ScreenFlashes;
        for (var i = 0; i < flashes.Count; i++)
        {
            var sample = flashes[i].Sample;
            if (sample.Alpha <= 0.001f)
                continue;
            canvas.DrawRect(span, new Color(
                Mathf.Clamp(sample.Red, 0f, 1f), Mathf.Clamp(sample.Green, 0f, 1f),
                Mathf.Clamp(sample.Blue, 0f, 1f), Mathf.Clamp(sample.Alpha, 0f, 1f)));
        }
    }

    /// <summary>Gameplay tick advancement, gated by the pause MENU.</summary>
    private void AdvanceRuntime(double delta)
    {
        // The restored board stays frozen behind the modal CONTINUE GAME? dialog; the in-level
        // Almanac dialog (r86) freezes the board the same way while it owns input.
        // R102: the chooser store overlay freezes the chooser clock; it must also hold the
        // single runtime SimClock (preview-only in Chooser) so previews do not tick behind it.
        if (!_paused && !_resumePrompt && !_inLevelAlmanacOpen && !IsChooserStoreOpen && !IsAwardCreditsOpen)
            _runtime.Advance(delta);
        else if (_paused)
            // Board::Update still calls mChallenge->Update()->UpdateStormyNight while paused
            // (Challenge.cpp 1890-1903); AdvancePaused runs only that 100 Hz state machine.
            _runtime.AdvancePaused(delta);
        SyncBossBungeeParticleLayerZ();
    }

    /// <summary>R163 user rule: the shared per-row Bungee attached-hit particle layers also
    /// follow ActorRenderOrderRules.BungeeOverBossZ while a Boss is on the board, so no
    /// Bungee-owned render layer stays below the Boss actor. Only runs on a state change.</summary>
    private void SyncBossBungeeParticleLayerZ()
    {
        if (_bungeeHitParticleRowLayers.Length == 0 || _bungeeInitialHitParticleRowLayers.Length == 0) return;
        var boss = _bridge is ActorSceneBridge host && host.BossOnBoard;
        var key = boss ? 1 : 0;
        if (key == _bungeeParticleLayerBossState) return;
        _bungeeParticleLayerBossState = key;
        for (var row = 0; row < _bungeeHitParticleRowLayers.Length; row++)
        {
            var hit = RowBandZ.At(row, RowBandZ.ProjectileSlot + 3);
            var initialHit = RowBandZ.BungeeInitialHit(row);
            _bungeeHitParticleRowLayers[row].ZIndex = boss ? ActorRenderOrderRules.BungeeOverBossZ(row, hit) : hit;
            _bungeeInitialHitParticleRowLayers[row].ZIndex = boss
                ? ActorRenderOrderRules.BungeeOverBossZ(row, initialHit) : initialHit;
        }
    }

    /// <summary>R56: true when this hit-particle anchor is a live Bungee actor; its attached splat is routed to BungeeHitParticlesRow_{row} above the Bungee composite.</summary>
    private ActorInstance? ParticleAnchorState(long handle)
    {
        if (handle == 0 || _runtime?.Bridge is not ActorSceneBridge bridge) return null;
        return bridge.TryGetActorState((int)handle);
    }

    private bool IsBungeeAttachedParticleHandle(long handle) =>
        ParticleAnchorState(handle) is { IsBungeeZombie: true };

    private bool IsBungeeProjectileAttachedParticleHandle(long handle) =>
        ParticleAnchorState(handle) is { IsBungeeZombie: true, BungeeProjectileLayer: true };

    private bool IsBungeeInitialAttachedParticleHandle(long handle) =>
        ParticleAnchorState(handle) is { IsBungeeZombie: true, BungeeProjectileLayer: false };

    private void UpdateDecorNodes()
    {
        var camera = StageCameraX;
        foreach (var (row, player) in _mowerNodes)
        {
            var visible = _runtime.IsMowerVisible(row);
            player.Visible = visible;
            if (!visible)
                continue;
            var squishedMower = _runtime.MowerPhaseFor(row) == MowerPhase.Squished;
            var y = BoardGeometry.GridToPixelY(0, row, _plan.Terrain);
            var mowerY = LevelSceneMath.MowerRowY(y);
            if (_runtime.MowerIsPoolCleaner(row))
            {
                // r116 LawnMower::Draw LAWNMOWER_POOL (PvZ-Portable LawnMower.cpp:277-369):
                // AddReanimation at (0,18); Draw adds transX = mPosX+6 (-10 while triggered),
                // transY = mPosY - altitude (-7 triggered / -33 idle) and the reanim origin +18.
                // r118 EXACT 1.0.0.1051 anchor. READY (not triggered) does NOT draw the
                // live reanim: LawnMower::Draw 356-368 calls ReanimatorCache::DrawCachedMower
                // (pool cache = DrawReanimatorFrame(10,25, scale .8) inside a 90x100 image,
                // drawn at posX-20, posY=19) under the idle graphics translation
                // (mPosX+6, mPosY-33) -> effective origin (mPosX-4, mPosY+11).
                // TRIGGERED/SQUISHED draws the live reanim: (mPosX+6-10, mPosY-altitude-7)
                // plus its AddReanimation origin (0,18) = (mPosX-4, mPosY-altitude+11).
                // Both states share the same anchor, which is why r116's idle-only +18
                // formula (mPosX+6, mPosY-15) was 10px right / 26px too high and the
                // source-correct shadow looked misaligned under it.
                // R157 USER-FOUND REGRESSION: R154 wrongly treated the cached frame's .8
                // (the single Graphics scale inside MakeCachedMowerFrame) as a second .8 and
                // rendered idle at .64. The far/pool cached draw uses g.mScaleX=1; the inner
                // .8 is the ONLY scale. Restore the pre-R154 pool scale .8 and its source
                // anchor (mPosX-4, mPosY-altitude+11) for idle/land as for every other pool
                // state. Do not shrink .64 and do not shift -6/+6 (that made the cleaner float).
                player.Scale = new Vector2(0.8f, 0.8f);
                var poolX = _runtime.MowerX(row) - 4f;
                var poolY = mowerY - _runtime.MowerAltitude(row) + 11f;
                player.Position = new Vector2(poolX - camera, poolY);
                var animation = _runtime.MowerAnimation(row);
                if (!string.Equals(player.CurrentAnimation?.Name, animation, StringComparison.OrdinalIgnoreCase))
                {
                    player.Play(animation, !_runtime.MowerAnimationHolds(row), 1f);
                    // Play resets the cursor; the cached last-seeked frame belongs to the old clip.
                    _mowerSeekFrames.Remove(row);
                }
                // r118 LawnMower::Draw (LawnMower.cpp:338-341): during UP_TO_LAND / DOWN_TO_POOL
                // the pool cleaner graphics are clipped to SetClipRect(-50,-50,150,132+mAltitude).
                // In the reanim's local space the bottom line is (64 + mAltitude)/0.8. The
                // ClipBottomLocal world line uses the existing world-Y clip shader.
                var poolHeight = _runtime.MowerPoolHeight(row);
                player.ClipBottomLocal = poolHeight is PoolMowerHeight.DownToPool or PoolMowerHeight.UpToLand
                    ? 80f + 1.25f * _runtime.MowerAltitude(row)
                    : null;
            }
            else if (_runtime.MowerIsRoofCleaner(row))
            {
                // v1.0.9: RoofCleaner READY/ROLLING_IN must use the cached-frame anchor.
                // LawnMower::Draw 356-368 draws the LIVE reanim only for TRIGGERED/SQUISHED;
                // READY/ROLLING_IN go through DrawCachedMower(0,19). MakeCachedMowerFrame's
                // 90x100 image draws the reanim at local (10,0) scale .85; DrawCachedMower puts
                // that image at g.trans + (-20,19), g.trans = (mPosX+6, mPosY-40). So the READY
                // reanim content anchor is (mPosX-4, mPosY-21), not the live-reanim (mPosX+6,
                // mPosY-22) that was used before. That old anchor put the idle roof mower 10px
                // too far right (+1px up), which made the source-correct shadow look misaligned
                // to the left. TRIGGERED still uses the live reanim (mPosX-4, mPosY+14).
                player.ClipBottomLocal = null;
                var triggered = _runtime.MowerPhaseFor(row) == MowerPhase.Running;
                var roofX = _runtime.MowerX(row) - 4f;
                var roofY = _runtime.MowerY(row) + (triggered ? 14f : -21f);
                player.Position = new Vector2(roofX - camera, roofY);
            }
            else
            {
                player.ClipBottomLocal = null;
                var (drawX, drawY) = LevelSceneMath.MowerIdleDrawAnchor(_runtime.MowerX(row), mowerY);
                // Reanim content extends right of the transform origin. With the reference
                // row2 ink bbox (0..43,331..380) this offset is 14 px right and 1 px up from
                // the previous -26/0 placement; the car bottom then sits on the turf bottom
                // and the source shadow anchor (mPosX-7, mPosY+47) stays under the body.
                player.Position = new Vector2(drawX - camera - MowerScreenOffsetX, drawY - MowerScreenOffsetY);
            }
            // Source FUN_004586E0: idle holds the cached pose; triggered sets mAnimRate=70
            // and each 100Hz tick runs Reanimation::Update. anim_normal mFrameCount=17,
            // REANIM_LOOP GetFrameTime span=16 (mFrameCount-1): cursor=mAnimTime*16.
            // SeekFramePosition takes that cursor directly; SeekNormalized would multiply
            // by FrameCount=17 and make the wheel spin 17/16 too fast inside the cycle.
            // r128: idle mowers report the same frame every rendered frame; a repeated Seek
            // re-queued the whole 17-part redraw. Seek only when the frame really changed
            // (Play-clear above covers a clip switch whose cursor reset to frame 0).
            if (squishedMower)
            {
                // R163 LawnMower::SquishMower (LawnMower.cpp:408-417): OverrideScale(.85,.22),
                // SetPosition(-11,65); MOWER_SQUISHED uses the non-triggered Draw trans for
                // roof (-40) / pool (-33) and the plain graphics trans for lawn. No shadow
                // (LawnMower::Draw 285 skips it while MOWER_SQUISHED).
                player.Scale = new Vector2(0.85f, 0.22f);
                float squishX, squishY;
                if (_runtime.MowerIsPoolCleaner(row))
                {
                    squishX = _runtime.MowerX(row) + 6f - 11f;
                    squishY = _runtime.MowerY(row) - _runtime.MowerAltitude(row) - 33f + 18f + 65f;
                }
                else if (_runtime.MowerIsRoofCleaner(row))
                {
                    squishX = _runtime.MowerX(row) + 6f - 11f;
                    squishY = _runtime.MowerY(row) - 40f + 18f + 65f;
                }
                else
                {
                    var (sdx, sdy) = LevelSceneMath.MowerIdleDrawAnchor(_runtime.MowerX(row), mowerY);
                    squishX = sdx - MowerScreenOffsetX - 11f;
                    squishY = sdy - MowerScreenOffsetY + 65f;
                }
                player.Position = new Vector2(squishX - camera, squishY);
            }
            var mowerFrame = _runtime.MowerAnimFrame(row);
            if (!_mowerSeekFrames.TryGetValue(row, out var lastMowerFrame) || lastMowerFrame != mowerFrame)
            {
                _mowerSeekFrames[row] = mowerFrame;
                player.SeekFramePosition(mowerFrame);
            }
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
        var alive = _aliveViewIds;
        alive.Clear();
        var sunWideShiftX = MathF.Max(0f, WsOffsetX);
        var sunVisualTarget = _runtime.SunCollectTarget + new Vector2(-sunWideShiftX, 0f);
        var sunRuntimeTarget = _runtime.SunCollectTarget;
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
            var sunDisplayPosition = new Vector2(sun.X, sun.Y);
            var sunDisplayTarget = sunRuntimeTarget;
            if (sun.Collected && sunWideShiftX > 0.01f)
            {
                if (!_sunWideFlightStartDistance.TryGetValue(sun.Id, out var startDistance))
                {
                    startDistance = sunDisplayPosition.DistanceTo(sunRuntimeTarget);
                    _sunWideFlightStartDistance[sun.Id] = startDistance;
                }
                var currentDistance = sunDisplayPosition.DistanceTo(sunRuntimeTarget);
                // R78 REVIEW14-VIS-01: normalized progress reaches 1 at the runtime arrival band
                // (<8px), so at the last displayed frame offset=-WideShift and the displayed
                // position is token-shift. Distance to the shifted HUD target then equals the
                // original runtime distance: last-frame scale/alpha are exactly the 4:3 values.
                var flightProgress = SunCoinRules.CollectedPresentationProgress(startDistance, currentDistance, SunCoinRules.CollectArriveDistance);
                sunDisplayPosition += new Vector2(-sunWideShiftX * flightProgress, 0f);
                sunDisplayTarget = sunVisualTarget;
            }
            else
            {
                _sunWideFlightStartDistance.Remove(sun.Id);
            }
            // One sprite call gets both the actual displayed position and its same-space target;
            // scale/alpha distance is measured against what is really drawn (non-collected/
            // 4:3 passes the unshifted token position and original runtime target).
            view.Apply(sun, sunDisplayTarget, sunDisplayPosition);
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
                    _sunWideFlightStartDistance.Remove(id);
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
        // v1.0.10 Coin::UpdateCollected 607-611: DIALOG_STORE is a runtime destination condition.
        _runtime.StoreDialogOpen = IsAwardStoreOpen || IsChooserStoreOpen;
        var alive = _aliveViewIds;
        alive.Clear();
        var coinWideShiftX = MathF.Max(0f, WsOffsetX);
        foreach (var coin in _runtime.Coins)
        {
            // v1.0.10: money destination depends on Dave / store dialog (CoinCollectTargetFor);
            // wide-screen only shifts the presentation position relative to that target.
            var coinRuntimeTarget = _runtime.CoinCollectTargetFor(coin.Kind);
            var coinVisualTarget = coinRuntimeTarget + new Vector2(-coinWideShiftX, 0f);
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
                // v1.0.8 collected-present icon uses the shared ZenPottedIconView (same Pot / sprout /
                // actor reanim loader as ZenGardenScene).
                view.Configure(coin, definition, _coinGlowTexture,
                    coin.Kind == CoinKind.Silver ? _coinSilverDollarTexture : _coinGoldDollarTexture,
                    _coinAwardGlowTexture, _coinPresentTexture, _coinChocolateTexture, _coinMoneyBagTexture,
                    _assets.Texture("AwardPickupGlow.png"), _assets.Texture("DownArrow.png"), _coinPresentOpenTexture,
                    name => _assets.Reanim(name));
                _coinViews[coin.Id] = view;
            }
            var coinDisplayPosition = new Vector2(coin.X, coin.Y);
            var coinDisplayTarget = coinRuntimeTarget;
            if (coin.Collected && coinWideShiftX > 0.01f)
            {
                if (!_coinWideFlightStartDistance.TryGetValue(coin.Id, out var startDistance))
                {
                    startDistance = coinDisplayPosition.DistanceTo(coinRuntimeTarget);
                    _coinWideFlightStartDistance[coin.Id] = startDistance;
                }
                var currentDistance = coinDisplayPosition.DistanceTo(coinRuntimeTarget);
                // R78: normalized progress hits 1 at the money arrival band (<12px); the last
                // displayed coin has full HUD offset so its scale/alpha distance matches 4:3.
                var flightProgress = SunCoinRules.CollectedPresentationProgress(startDistance, currentDistance, CoinRules.MoneyCollectArriveDistance);
                coinDisplayPosition += new Vector2(-coinWideShiftX * flightProgress, 0f);
                coinDisplayTarget = coinVisualTarget;
            }
            else
            {
                _coinWideFlightStartDistance.Remove(coin.Id);
            }
            // CoinSprite keeps local-space coin.X/Y _Draw, and stores visualPosition - token
            // position in its parent Position. Its scale/alpha distance uses our actual display pos.
            view.Apply(coin, coinDisplayTarget, coinDisplayPosition);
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
                    _coinWideFlightStartDistance.Remove(id);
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
        if (_coinViews.Count == 0 && _sunViews.Count == 0)
            return;
        var ordered = _punctuationOrder;
        ordered.Clear();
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
        // R165 ENDLESS reward art: original Present.png (80x80), chocolate.png (57x66) and
        // moneybag_hi_res.png (already in the slice, 182x171 at half-scale draw).
        _coinPresentTexture ??= _assets.Texture("Present.png");
        // R167 original Coin::Draw 900-914 IsPresentWithAdvice collected art (PRESENTOPEN) +
        // Coin::UpdateFall attached PARTICLE_AWARD_PICKUP_ARROW textures for landed presents.
        _coinPresentOpenTexture ??= _assets.Texture("PresentOpen.png");
        _coinChocolateTexture ??= _assets.Texture("chocolate.png");
        _coinMoneyBagTexture ??= _assets.Texture("moneybag_hi_res.png");
        // Loaded straight from disk like the reanim textures: local-only coinbank.png has no
        // committed .import sidecar (assets_local is git-ignored).
        // r107: images/coinbank.png follows the HD setting too (same relative key as the mirror).
        if (_coinBankTexture == null)
        {
            var bankOriginal = Path.Combine(_assets.AssetRoot, "images", "coinbank.png");
            _coinBankTexture = LoadAbsoluteTexture(HdTexturePack.Resolve("images/coinbank.png") ?? bankOriginal,
                bankOriginal, _assets.AssetRoot);
        }
    }

    private static Texture2D? LoadAbsoluteTexture(string path, string? originalPath = null, string? assetRoot = null)
    {
        if (!File.Exists(path))
            return null;
        var image = Image.LoadFromFile(path);
        if (image == null || image.IsEmpty())
            return null;
        var texture = ImageTexture.CreateFromImage(image);
        // r108: coin bank follows a live HD toggle in place (same Texture2D object).
        if (originalPath != null)
            HdTexturePack.RegisterHotSwap(texture, image, originalPath, assetRoot);
        return texture;
    }

    private static Texture2D? LoadReanimFileTexture(ReanimAssetLibrary? library, string relative)
    {
        var originalPath = library?.ResolveOriginalImagePath(relative);
        var path = library?.ResolveImagePath(relative);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return null;
        var image = Image.LoadFromFile(path);
        if (image == null || image.IsEmpty())
            return null;
        var texture = ImageTexture.CreateFromImage(image);
        // r108: coin glow / dollar / award glow textures join the live HD refresh.
        HdTexturePack.RegisterHotSwap(texture, image, originalPath, library?.AssetRootPath);
        return texture;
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
            // r102: an explicit --window-size=WxH capture keeps the native window pixels
            // (16:9 evidence must not be squashed back to 800x600). Old runs still resize.
            var explicitWindow = WidescreenLayout.WindowSizeArg.HasValue;
            if (!explicitWindow && (image.GetWidth() != ReferenceWidth || image.GetHeight() != ReferenceHeight))
                image.Resize(ReferenceWidth, ReferenceHeight, Image.Interpolation.Bilinear);
            var path = ToAbsolutePath(_screenshotPath);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var error = image.SavePng(path);
            GD.Print($"LEVEL screenshot {path} result={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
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
        // v1.0.16 credits screen: its modal Control owns pointer input until it is closed.
        if (IsAwardCreditsOpen)
            return;
        // r106: the in-level More Settings page is a normal full-viewport page hosted by this
        // content root; it owns pointer input while open (its Back/Escape returns to pause Options).
        if (IsMoreSettingsPageOpen)
            return;
        // r104: with the wide root _HasPoint spanning the side bands, an open in-level Almanac
        // (a centered 800x600 Control that consumes its own clicks) must shield the level input.
        if (_inLevelAlmanacOpen)
            return;
        if (IsAwardStoreOpen)
            return;
        if (IsChooserStoreOpen)
            return;
        if (_resumePrompt)
        {
            if (@event is InputEventMouseMotion resumeMotion)
            {
                // r108: Continue Game? is click-only; motion only refreshes hover paints.
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
                return;
            }
            if (@event is InputEventMouseButton resumeButton)
            {
                if (resumeButton.ButtonIndex == MouseButton.Left && resumeButton.Pressed)
                    HandleResumePromptPress(resumeButton.Position, resumeButton.DoubleClick);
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
            // r87-dialogs: GameOverLayer is not repainted by _Process; motion must refresh
            // hover (TRY AGAIN stays at its fixed default rect, MAIN MENU is screen-pinned).
            if (_runtime.Phase == LevelPhase.Lost)
                _gameOverLayer.QueueRedraw();
            _chooserPointer = motion.Position;
            // v1.1.0 I02: ImitaterDialog hover cursor/tooltip + Dialog::MouseDrag.
            if (_runtime.Phase == LevelPhase.Chooser)
                HandleChooserPointerMove(motion.Position);
            if (BeghouledActive)
                _runtime.BeghouledPointerMove(motion.Position);
            _hudLayer.QueueRedraw();
            _tooltipLayer.QueueRedraw();
            _overlayLayer.QueueRedraw();
            UpdateMobileHudPointer(motion.Position);
            return;
        }
        // v1.0.2: the mobile-only HUD stone buttons (植物显血/僵尸显血/切换流速) live in the
        // same _hudLayer band as the top-right Menu button and own their own press/release.
        if (@event is InputEventMouseButton mobileHudButton && mobileHudButton.ButtonIndex == MouseButton.Left &&
            TryHandleMobileHudButtonMouse(mobileHudButton))
        {
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton button)
            return;
        // r87-dialogs: modal popups need their own release (drag end) and stay ahead of
        // gameplay input. HandleLostClick/HandleDaveIntroClick alone act on press as before.
        if (_runtime.Phase == LevelPhase.Intro && _runtime.DaveOfferPending && button.ButtonIndex == MouseButton.Left)
        {
            // r108: Dave's upsell is click-only again (no drag state); YES/NO act on press.
            if (button.Pressed)
                HandleDaveIntroClick(button.Position, MouseButton.Left);
            AcceptEvent();
            return;
        }
        if (_runtime.Phase == LevelPhase.Lost && button.ButtonIndex == MouseButton.Left)
        {
            // r108: GameOverDialog is click-only again; TRY AGAIN / MAIN MENU act on press.
            if (button.Pressed)
                HandleLostClick(button.Position);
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
        if (_runtime.Phase == LevelPhase.Won && button.ButtonIndex == MouseButton.Left)
        {
            // v1.0.25 1051 AwardScreen::MouseDown/MouseUp 459-473: MouseDown only plays SOUND_TAP
            // (and arms the credits GameButton held art); MouseUp inside the button activates.
            // This must run BEFORE the generic "!button.Pressed return" below, otherwise the
            // release never reaches the Won branch and ROLL_CREDITS cannot activate.
            if (IsAwardCreditsReward(_runtime.AwardScreenReward))
            {
                if (button.Pressed) HandleAwardCreditsPress(button.Position);
                else HandleAwardCreditsRelease(button.Position);
            }
            else if (button.Pressed)
            {
                HandleAwardScreenPress(button.Position);
            }
            else
            {
                HandleAwardScreenClick(button.Position);
            }
            AcceptEvent();
            return;
        }
        if (!button.Pressed)
        {
            // v1.0.21 Beghouled: Board::MouseUp 4616 -> Challenge::MouseUp 1104 cancels the drag
            // capture (and shows the drag hint when the score is still 0).
            if (_runtime.Phase == LevelPhase.Battle && BeghouledActive)
            {
                _runtime.BeghouledMouseUp();
                AcceptEvent();
            }
            return;
        }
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
                _runtime.CancelCobCannonTargetingFromInput();
                _runtime.CancelBattleSelection();
                if (_runtime.IZombieActive)
                    _runtime.CancelIZombieSelectionFromInput();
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
        if (button.ButtonIndex != MouseButton.Left)
            return;
        AcceptEvent();
    }

    /// <summary>GameOverDialog buttons (source-r6 §6): [TRY_AGAIN] footer and [MAIN_MENU_BUTTON].</summary>
    private void HandleLostClick(Vector2 position)
    {
        if (_runtime.Phase != LevelPhase.Lost)
            return;
        // TRY AGAIN is at its default dialog-local rect (r108: no dialog drag); MAIN MENU is
        // pinned to screen (635,-10), same as before.
        if (GameOverTryAgainRect.HasPoint(position))
        {
            GD.Print($"LEVEL game over TRY_AGAIN click=({position.X:F0},{position.Y:F0})");
            _pauseLeftHeld = false;
            RestartLevel();
            return;
        }
        if (GameOverMenuRect.HasPoint(WsRightHud(position)))
        {
            GD.Print($"LEVEL game over MAIN_MENU click=({position.X:F0},{position.Y:F0})");
            _pauseLeftHeld = false;
            _audio.StopMusic(0.3f);
            ReturnToModeSelectorOrMain("gameover-click");
        }
    }

    // ---------------------------------------------------------------------
    // AwardScreen input / NEXT LEVEL persistence
    // ---------------------------------------------------------------------
    /// <summary>AwardScreen::MouseUp: primary GameButton starts the next level. Only the
    /// visible NEXT LEVEL! stone button is active for 1-1 (the MAIN MENU button is hidden
    /// for an unfinished adventure with level<=3, so there is no extra click target).</summary>
    /// <summary>AwardScreen::MouseDown 459-464: one SOUND_TAP when the press lands on the
    /// visible primary or main-menu button. The action itself happens on MouseUp.</summary>
    private void HandleAwardScreenPress(Vector2 position)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen || IsAwardStoreOpen || IsAwardCreditsOpen)
            return;
        var screenReward = _runtime.AwardScreenReward;
        if (IsAwardCreditsReward(screenReward))
            return; // credits GameButton press is handled by HandleAwardCreditsPress.
        var overMenu = AwardMainMenuVisible && AwardMenuRect.HasPoint(position);
        if (overMenu || AwardPrimaryRectFor(screenReward).HasPoint(position))
            _audio.PlaySfx("tap.ogg", -8f);
    }

    private void HandleAwardScreenClick(Vector2 position)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen || IsAwardStoreOpen)
            return;
        // R162 AwardScreen::MouseUp 585-593: the visible MAIN MENU button (677,16,111,26)
        // wins its own click; the two rects never overlap with the primary (324..480,500..542).
        if (AwardMainMenuVisible && AwardMenuRect.HasPoint(position))
        {
            GD.Print($"LEVEL award MAIN_MENU click=({position.X:F0},{position.Y:F0})");
            ActivateAwardScreenMainMenu("click");
            return;
        }
        var screenReward = _runtime.AwardScreenReward;
        if (!AwardPrimaryRectFor(screenReward).HasPoint(position))
            return;
        // v1.0.16 1051 AwardScreen::StartButtonPressed 363-366: AWARD_CREDITS_ZOMBIENOTE kills
        // the AwardScreen and calls ShowCreditScreen; it does NOT advance to the next level.
        if (IsAwardCreditsReward(screenReward))
        {
            GD.Print($"LEVEL award ROLL_CREDITS click=({position.X:F0},{position.Y:F0})");
            OpenAwardCreditsScreen("click");
            return;
        }
        var action = screenReward?.EffectiveAwardAction ?? string.Empty;
        var opensAlmanac = string.Equals(action, "openAlmanac", StringComparison.OrdinalIgnoreCase);
        var opensStore = string.Equals(action, "openStore", StringComparison.OrdinalIgnoreCase);
        GD.Print(opensAlmanac
            ? $"LEVEL award VIEW ALMANAC click=({position.X:F0},{position.Y:F0})"
            : opensStore
                ? $"LEVEL award CONTINUE click=({position.X:F0},{position.Y:F0}) -> STORE"
                : $"LEVEL award NEXT LEVEL click=({position.X:F0},{position.Y:F0})");
        if (opensAlmanac)
        {
            TriggerAwardAlmanac("click");
            return;
        }
        if (opensStore)
        {
            TriggerAwardStore("click");
            return;
        }
        ActivateAwardScreenNext("click");
    }

    /// <summary>AwardScreen::KeyDown: Space / Return start the primary button. Esc does the
    /// same on early levels because the menu button is hidden+disabled there (source
    /// AwardScreen.cpp L450-470).</summary>
    private void HandleAwardScreenKey(Key keycode)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen || IsAwardStoreOpen)
            return;
        if (keycode is not (Key.Space or Key.Enter or Key.KpEnter or Key.Escape))
            return;
        // R162 AwardScreen::KeyDown 458-469: Esc = MAIN MENU while that button is visible;
        // on the early levels where it is hidden Esc falls through to the primary button.
        if (keycode == Key.Escape && AwardMainMenuVisible)
        {
            GD.Print("LEVEL award MAIN_MENU key=Esc");
            ActivateAwardScreenMainMenu("key:Esc");
            return;
        }
        if (IsAwardCreditsReward(_runtime.AwardScreenReward))
        {
            GD.Print($"LEVEL award ROLL_CREDITS key={keycode}");
            OpenAwardCreditsScreen("key:" + keycode);
            return;
        }
        var action = _runtime.AwardScreenReward?.EffectiveAwardAction ?? string.Empty;
        if (string.Equals(action, "openAlmanac", StringComparison.OrdinalIgnoreCase))
        {
            TriggerAwardAlmanac("key:" + keycode);
            return;
        }
        if (string.Equals(action, "openStore", StringComparison.OrdinalIgnoreCase))
        {
            TriggerAwardStore("key:" + keycode);
            return;
        }
        ActivateAwardScreenNext("key:" + keycode);
    }

    /// <summary>R162 AwardScreen mMenuButton visibility (AwardScreen.cpp 173-177, 209-214):
    /// hidden for an unfinished adventure with profile level <= 3 (after winning 1-1..1-3),
    /// and for the finished-adventure aLevel == 1 page (5-10 final-boss award resets Level=1 +
    /// AdventureFinished=true). Late levels (5-1 win -> profile.Level 42 etc.) show MAIN MENU.</summary>
    private bool AwardMainMenuVisible
    {
        get
        {
            if (_runtime == null || _runtime.Phase != LevelPhase.Won)
                return false;
            if (_runtime.IsMiniGameMode || _runtime.IsVasebreakerPuzzleMode || _runtime.IsSurvivalMode)
                return false; // original non-adventure AwardScreen hides the top-right menu button
            int level;
            bool finished;
            if (_awardCompletionPersisted && _awardSavedLevel > 0)
            {
                level = _awardSavedLevel;
                finished = _awardSavedAdventureFinished;
            }
            else
            {
                try
                {
                    var profile = UserProfileStore.LoadOrCreate();
                    level = profile.Level;
                    finished = profile.AdventureFinished;
                }
                catch
                {
                    return false;
                }
            }
            return !AwardMainMenuHiddenFor(level, finished, _runtime.AwardScreenReward);
        }
    }

    /// <summary>R162 AwardScreen_Menu (AwardScreen.cpp 589-593, 458-469): KillAwardScreen +
    /// ShowGameSelector. Completion was already persisted at the Won transition (source
    /// UpdatePlayerProfileForFinishingLevel runs before AwardScreen construction); the award
    /// music is released and the shared MainMenu scene opens (same route as pause -> Leave Game).</summary>
    private void ActivateAwardScreenMainMenu(string source)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen || IsAwardStoreOpen)
            return;
        if (!PersistLevelCompletion("award-menu:" + source))
            return;
        _awardNextLevelRequested = true;
        GD.Print($"LEVEL award MAIN_MENU source={source} level={_awardSavedLevel} -> main menu " +
                 $"completionPersisted={_awardCompletionPersisted}");
        GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
        _audio.StopMusic(0.2f);
        if (_selfTest)
            return;
        if (_runtime.IZombieActive)
            ReturnToIZombieSelectPage("award-main-menu:" + source);
        else if (_runtime.IsMiniGameMode)
            ReturnToMiniGameSelectPage("award-main-menu:" + source);
        else if (_runtime.IsVasebreakerPuzzleMode)
            ReturnToVasebreakerSelectPage("award-main-menu:" + source);
        else if (_runtime.IsSurvivalMode)
            ReturnToSurvivalSelectPage("award-main-menu:" + source);
        else
            GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
    }

    /// <summary>r86 AwardScreen::StartButtonPressed almanac branch: open the in-level Almanac
    /// dialog first and continue to the next level only after the dialog closes (original
    /// DoAlmanacDialog()-&gt;WaitForResult() then KillAwardScreen/PreNewGame). Reward.AwardAction
    /// is the only switch; no level id/ordinal is consulted.</summary>
    private void TriggerAwardAlmanac(string source)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen || IsAwardStoreOpen)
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

    /// <summary>
    /// r132 AwardScreen::StartButtonPressed aLevel==25: CONTINUE opens StoreScreen and waits
    /// for it to close, then continues to the next adventure level. Reward.AwardAction is the
    /// only switch (no level-id branch). The profile was already advanced to Level 25 by
    /// PersistLevelCompletion before this point, so the real StoreRules gate is open.
    /// </summary>
    private void TriggerAwardStore(string source)
    {
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen || IsAwardStoreOpen)
            return;
        if (!_awardCompletionPersisted && !PersistLevelCompletion("award:" + source))
        {
            GD.PushWarning($"LEVEL award store completion save failed source={source}");
            return;
        }
        UserProfile profile;
        try { profile = UserProfileStore.LoadOrCreate(); }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL award store profile read failed source={source}: {exception.Message}");
            ActivateAwardScreenNext("store-profile-unavailable");
            return;
        }
        var catalog = StoreCatalog.LoadEmbedded();
        if (!StoreRules.CanShowStoreEntry(catalog, profile.Level, profile.AdventureFinished))
        {
            GD.PushWarning($"LEVEL award store locked source={source} level={profile.Level}");
            ActivateAwardScreenNext("store-locked");
            return;
        }
        var bundle = _assets.Localization.StartupBundle;
        var startupLoc = _assets.Localization.Startup;
        if (bundle == null || startupLoc == null)
        {
            GD.PushWarning($"LEVEL award store unavailable source={source}: startup bundle not loaded");
            ActivateAwardScreenNext("store-unavailable");
            return;
        }
        var overlay = new StoreScreenOverlay
        {
            Name = "AwardStoreOverlay",
            Assets = bundle,
            Localization = startupLoc,
            Profile = profile,
            // r137: AwardScreen::StartButtonPressed aLevel==25 -> ShowStoreScreen(); SetupForIntro(301).
            // r141: aLevel==35 (4-4 taco) uses SetupForIntro(601); Reward.EffectiveAwardStoreIntro
            // supplies the dialog index (carkeys 301, taco 601) so no level-id branch is needed.
            // Only this Award entry runs the Dave introduction; the main-menu store does not.
            IntroDialogue = true,
            IntroDialogIndex = _definition.Reward?.EffectiveAwardStoreIntro ?? 301,
            // IsZenGardenFull(true) includes dropped COIN_AWARD_PRESENT / COIN_PRESENT_PLANT coins.
            DroppedPresentCountProvider = () => _runtime?.CountDroppedPresentsForZenStore() ?? 0,
        };
        overlay.Closed = () =>
        {
            var wasCurrent = ReferenceEquals(_awardStoreOverlay, overlay);
            if (wasCurrent) _awardStoreOverlay = null;
            if (!wasCurrent || !GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
            if (_runtime.Phase == LevelPhase.Won) ActivateAwardScreenNext("store-closed");
        };
        AddChild(overlay);
        _awardStoreOverlay = overlay;
        GD.Print($"LEVEL award STORE opened source={source} level={profile.Level} coins={profile.Coins} " +
                 $"next={ResolveNextLevelId()} intro={overlay.IntroDialogIndex} overlay={overlay.GetType().Name}");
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
        // v1.0.28 I,Zombie is isMinigame=true for the chooser/HUD data path but settles on the
        // Puzzle page exactly like Vasebreaker, never as a MiniGames-page trophy.
        if (_runtime != null && _runtime.IZombieActive)
            return PersistIZombieCompletion(source);
        if (_runtime != null && _runtime.IsMiniGameMode)
            return PersistMiniGameCompletion(source);
        if (_runtime != null && _runtime.IsVasebreakerPuzzleMode)
            return PersistVasebreakerCompletion(source);
        if (_runtime != null && _runtime.IsSurvivalMode)
            return PersistSurvivalCompletion(source);
        _awardSaveFailed = false;
        var nextLevelId = ResolveNextLevelId();
        var nextOrdinal = ResolveNextLevelOrdinal();
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            var previousLevel = profile.Level;
            var previousFinished = profile.AdventureFinished;
            var finishesAdventure = _definition.Completion?.FinishesAdventure == true;
            // W5 M10 LawnApp.cpp1308-1317 final-level settlement: SetLevel(1), FinishedAdventure++.
            var finalBossRestart = _definition.Boss is { Enabled: true } && finishesAdventure;
            var added = new List<string>();
            if (finalBossRestart) { profile.Level = 1; profile.AdventureFinished = true; }
            else if (nextOrdinal > profile.Level)
                profile.Level = nextOrdinal;
            // R165: a finished-adventure replay never grants first-clear unlocks again.
            foreach (var unlockId in _runtime!.AdventureReplaySkipsAwardScreen
                         ? Array.Empty<string>()
                         : _definition.Reward?.GetUnlockIds() ?? Array.Empty<string>())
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
            {
                profile.AdventureFinished = true;
                // LawnApp::UpdatePlayerProfileForFinishingLevel 1310-1317: FINAL_LEVEL increments
                // mFinishedAdventure. Track it as AdventureClears (legacy finished saves normalize
                // to 1 in UserProfileStore) so CanSpawnYetis' clears>=2 branch is real.
                profile.AdventureClears = MiniGameChallengeRules.AdventureClearsAfterFinalClear(
                    previousFinished, profile.AdventureClears);
                // R166: HasFinishedAdventure() opens all three mode flags in GameSelector::SyncProfile.
                ModeUnlockRules.UnlockAll(profile);
            }
            // r141 4-4 Taco (LawnApp::UpdatePlayerProfileForFinishingLevel 1323-1326): a taco-kind
            // reward completed before the adventure has been finished sets mNeedsMagicTacoReward.
            // The target ordinal is the next level (recorded with the flag so GameSelector never
            // hardcodes 35). After AdventureFinished a replay never raises the flag again.
            var magicTacoQueued = false;
            if (!_runtime!.AdventureReplaySkipsAwardScreen &&
                TacoRewardRules.GrantsMagicTacoReward(_definition.Reward?.EffectiveKind, previousFinished))
            {
                profile.NeedsMagicTacoReward = true;
                profile.MagicTacoRewardLevel = nextOrdinal;
                magicTacoQueued = true;
            }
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
            _awardSavedAdventureFinished = profile.AdventureFinished;
            _awardCompletionPersisted = true;
            _awardNextLevelId = finalBossRestart ? _runtime.Data.GetLevel(1).Id : nextLevelId;
            GD.Print($"LEVEL award COMPLETION saved source={source} level {previousLevel}->{profile.Level} " +
                     $"unlocks=[{string.Join(",", profile.Unlocks)}] added=[{string.Join(",", added)}] " +
                     $"adventureFinished {previousFinished}->{profile.AdventureFinished} " +
                     $"finishesAdventure={finishesAdventure} " +
                     $"magicTaco={magicTacoQueued} tacoTarget={profile.MagicTacoRewardLevel} " +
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
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested || _inLevelAlmanacOpen || IsAwardStoreOpen)
            return false;
        if (!PersistLevelCompletion(source))
            return false;
        // v1.0.18 1051 AwardScreen::StartButtonPressed 394-397: first-clear 5-10 trophy page ->
        // KillAwardScreen(); ShowAwardScreen(AWARD_CREDITS_ZOMBIENOTE); (the Sunflower ending MV).
        if (TryRedirectFirstClearAwardToCreditsNote(source))
            return true;
        if (_runtime.IZombieActive)
        {
            _awardNextLevelRequested = true;
            GD.Print($"LEVEL izombie award PRIMARY source={source} key={_definition.Id} -> Puzzle page");
            GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
            _audio.StopMusic(0.2f);
            if (!_selfTest)
                ReturnToIZombieSelectPage("award-primary:" + source);
            return true;
        }
        if (_runtime.IsMiniGameMode)
        {
            _awardNextLevelRequested = true;
            GD.Print($"LEVEL minigame award PRIMARY source={source} level={_awardSavedLevel} -> MiniGames page");
            GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
            _audio.StopMusic(0.2f);
            if (!_selfTest)
                ReturnToMiniGameSelectPage("award-primary:" + source);
            return true;
        }
        if (_runtime.IsVasebreakerPuzzleMode)
        {
            _awardNextLevelRequested = true;
            GD.Print($"LEVEL vasebreaker award PRIMARY source={source} key={_definition.Id} -> Puzzle page");
            GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
            _audio.StopMusic(0.2f);
            if (!_selfTest)
                ReturnToVasebreakerSelectPage("award-primary:" + source);
            return true;
        }
        if (_runtime.IsSurvivalMode)
        {
            _awardNextLevelRequested = true;
            GD.Print($"LEVEL SURVIVAL award PRIMARY source={source} key={_definition.Id} -> Survival page");
            GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
            _audio.StopMusic(0.2f);
            if (!_selfTest)
                ReturnToSurvivalSelectPage("award-primary:" + source);
            return true;
        }
        // v1.0.28: the old 5-4 AwardScreen -> Zen Garden tutorial jump is removed. The Watering
        // Can remains a normal display/collection reward, but grants no unlock and the primary
        // button now follows the normal persisted NEXT LEVEL route (5-4 -> 5-5). Together with
        // the closed ZenGardenAccessRules/Router, no Award can enter ZenGardenScene/ToW.
        // Persisted routing target: normal levels use NextLevel; final boss resets to 1-1
        // even though NextLevel is intentionally empty. _awardNextLevelId is set by
        // PersistLevelCompletion and survives the already-persisted early return above.
        var nextLevelId = !string.IsNullOrWhiteSpace(_awardNextLevelId) ? _awardNextLevelId : ResolveNextLevelId();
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
        // v1.0.27 C05: CutScene::StartZombiesWon switches the board to SCENE_ZOMBIES_WON;
        // Board::MouseDown/Board::KeyDown are not dispatched there. Ignore every board click
        // (menu hit rect, suns, award coin, packets, shovel, hammer) for the 11 s cutscene.
        if (_runtime.HouseEntryActive)
            return;
        // v1.0.21 LAST_STAND onslaught button (original mStoreButton) is a board button.
        if (TryHandleLastStandButtonClick(position)) return;
        // R148 P48 Board::MouseDownCobcannonFire 3592-3611: a pending target-cursor click
        // consumes the press before shovel/coin/card/board hit tests (ClearCursor in source).
        if (_runtime.CobCannonTargeting && _runtime.TryFireCobCannonTargetAt(position))
            return;
        // r141 4-5: Board::MouseHitTest returns false while IsScaryPotterDaveTalking
        // (counter>0 && Dave state != OFF); Challenge::MouseDown 1022-1026 advances the
        // stage-clear Dave dialog and consumes the click while a line is current.
        if (_runtime.ScaryPotterDaveTalking)
        {
            if (_runtime.ScaryPotterBattleDaveDialogueActive)
                _runtime.AdvanceScaryPotterDaveDialogue();
            return;
        }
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
        if (MenuRect.HasPoint(WsRightHud(position)))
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

        // v1.0.21 Beghouled: coins/award keep precedence; then SeedPacket::MouseDown ->
        // Challenge::BeghouledPacketClicked / Challenge::MouseDown 1031-1049.
        if (BeghouledActive)
        {
            HandleBeghouledBattleClick(position);
            return;
        }

        // v1.0.28 I,Zombie: zombie packet click / zombie cursor placement. Coins and the level
        // award (including the replay money bag) keep their precedence above.
        if (_runtime.IZombieActive)
        {
            HandleIZombieBattleClick(position);
            return;
        }

        // r141 4-5: COIN_USABLE_SEED_PACKET becomes CURSOR_TYPE_PLANT_FROM_USABLE_COIN.
        if (_runtime.UsableSeedInHand)
        {
            var usableX = BoardGeometry.PixelToGridX((int)MathF.Floor(position.X));
            var usableY = BoardGeometry.PixelToGridY((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), _plan.Terrain, _plan.Rows);
            var usableBottom = _plan.Terrain is TerrainKind.Pool or TerrainKind.Fog
                ? BoardY + _plan.Rows * BoardGeometry.RowHeightPool
                : BoardY + _plan.Rows * CellHeight;
            if (usableX < 0 || usableY < 0 ||
                position.X < BoardX || position.X >= BoardX + BoardGeometry.Columns * CellWidth ||
                position.Y < BoardY || position.Y >= usableBottom)
            {
                _runtime.DropUsableSeedFromInput();
                return;
            }
            if (!_runtime.IsPlantableTerrain(usableX, usableY))
            {
                _runtime.DropUsableSeedFromInput();
                return;
            }
            _runtime.TryPlantUsableSeedAt(usableX, usableY);
            return;
        }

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
                if (CardArtRect(i).Grow(4).HasPoint(WsLeftHud(position)))
                {
                    _runtime.CancelBattleSelection();
                    return;
                }
            }
            // r121: use the same PixelToGrid inverse as the planted cursor preview,
            // shovel hit-test and BoardGeometry.  In a 6-row pool board the row height is
            // 85, not the 4:3 lawn CellHeight=100; using 100 here moved the hit-test one
            // row down by 75 px at the bottom (row 5 upper half clicked row 4).
            var selectedX = BoardGeometry.PixelToGridX((int)MathF.Floor(position.X));
            var selectedY = BoardGeometry.PixelToGridY((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), _plan.Terrain, _plan.Rows);
            var clickBoardBottom = _plan.Terrain is TerrainKind.Pool or TerrainKind.Fog
                ? BoardY + _plan.Rows * BoardGeometry.RowHeightPool
                : BoardY + _plan.Rows * CellHeight;
            if (selectedX < 0 || selectedY < 0 ||
                position.X < BoardX || position.X >= BoardX + BoardGeometry.Columns * CellWidth ||
                position.Y < BoardY || position.Y >= clickBoardBottom)
            {
                _runtime.CancelBattleSelection();
                return;
            }
            if (!_runtime.IsPlantableTerrain(selectedX, selectedY))
            {
                // v1.0.28 M25 / V128-29: 1051 Board::CanPlantAt Challenge::CanPlantAt 2452-2454
                // returns PLANTING_NOT_PASSED_LINE for Wall-nut Bowling gridX > 2 and Board.cpp
                // 3748-3750 displays [ADVICE_NOT_PASSED_LINE] (HINT_FAST, 500 ticks). The old
                // port silently dropped the card cursor on the red line's right side. The CN_V2
                // wording is 在红线的左边才能放坚果墙 (LevelLocalization CN_V2 override).
                if (_runtime.WallnutBowlingActive)
                    _runtime.ShowBoardAdvice("ADVICE_NOT_PASSED_LINE");
                _runtime.CancelBattleSelection();
                return;
            }
            if (!_runtime.TryPlantSelected(selectedX, selectedY))
            {
                // v1.0.21 Board::MouseDownWithPlant 3712-3717: PLANTING_NOT_ON_ART shows
                // ADVICE_WRONG_ART_TYPE with the outlined seed's localized name.
                if (_runtime.ShowSeeingStarsWrongArtAdvice(selectedX, selectedY))
                    return;
                // r118 Board::MouseDownWithPlant (Board.cpp:3639-3760): failed planting on a
                // pool square shows the localized MessageWidget advice (HINT_FAST, 500 ticks).
                var adviceKey = _runtime.PlantingAdviceKeyForSelected(selectedX, selectedY);
                if (adviceKey.Length > 0)
                    _runtime.ShowBoardAdvice(adviceKey);
            }
            return;
        }

        if (_runtime.TryCollectUsableSeedAt(position))
            return;

        // v1.0.21 SLOT_MACHINE: handle and fixed reel packets are hit-tested by Board::MouseDown
        // after coin/usable packet pickup and before generic seed cards. Only normal-state
        // handle clicks or resting packets consume the click; rolling packets fail MouseHitTest.
        if (_runtime.SlotMachineActive && _runtime.HandleSlotMachineClick(WsLeftHud(position)))
            return;

        // R148 P48 Plant::MouseHitTest READY CobCannon -> CURSOR_TYPE_COBCANNON_TARGET.
        // Only with normal cursor (no held seed/shovel/usable-coin); coins/suns already won.
        if (!_runtime.ShovelSelected && _runtime.SelectedCard < 0 && !_runtime.UsableSeedInHand &&
            _runtime.TryPickCobCannonAt(position))
            return;

        // Board::MouseHitTest: mShowShovel && GetShovelButtonRect().Contains(x,y) &&
        // CanInteractWithBoardButtons() → OBJECT_TYPE_SHOVEL → PickUpTool.
        // 种子卡在光标时已在上面提前落卡返回，故这里只可能是正常光标。
        if (IsShovelButtonVisible() && ShovelButtonRect().HasPoint(WsLeftHud(position)) &&
            _runtime.LevelAwardFadeAlpha <= 0.001f && !_runtime.LevelAwardCollecting)
        {
            // r113: same gated entry point as the shovel hotkey and the Intro click.
            ActivateShovelFromInput();
            return;
        }

        for (var i = 0; i < _runtime.BattleCards.Count; i++)
        {
            if (!CardArtRect(i).Grow(4).HasPoint(WsLeftHud(position)))
                continue;
            SelectBattleCardFromInput(i);
            return;
        }

        // Board::MouseDown: hit-test NONE with CURSOR_TYPE_HAMMER → Challenge::MouseDownWhackAZombie.
        // Every UI / sun / award / card / selected-seed case above returned first. The runtime
        // itself also requires whack_a_zombie, so ordinary levels never reach a hammer.
        if (_runtime.WhackAZombieActive)
            _runtime.HammerAt(position);
        // r141 4-5: Board::MouseDown -> Challenge::MouseDown 1090-1094 ScaryPotterMalletPot.
        // Only reachable with CURSOR_TYPE_NORMAL (all card/shovel/usable-coin paths above returned).
        if (_runtime.ScaryPotterActive)
            _runtime.ScaryPotterClickAt(position);
    }

    /// <summary>
    /// SeedPacket::MouseDown: a failed lift plays SOUND_BUZZER; only the
    /// out-of-money branch also sets mOutOfMoneyCounter=70.
    /// </summary>
    private void SelectBattleCardFromInput(int slot)
    {
        // v1.0.21 SLOT_MACHINE: bank packets are fixed reel faces; hotkeys never lift them.
        if (_runtime.SlotMachineActive)
            return;
        // v1.0.28 I,Zombie: a hotkey on a zombie packet is the same click as the mouse.
        if (_runtime.IZombieActive)
        {
            _runtime.IZombieCardClicked(slot);
            return;
        }
        // v1.0.21 Beghouled: pressing a packet hotkey is the same purchase click as the mouse
        // (SeedPacket::MouseDown -> BeghouledPacketClicked); it must never lift a plant cursor.
        if (_runtime.BeghouledActive)
        {
            _runtime.BeghouledCardClicked(slot);
            return;
        }
        if (slot < 0 || slot >= _runtime.BattleCards.Count)
            return;
        // r109: a keyboard press must be the same as a mouse click on that seed packet.
        // Board::MouseDown with a plant already in the cursor never calls SeedPacket::MouseDown:
        // clicking ANY existing card (the same slot or a different one) drops the held cursor.
        if (_runtime.SelectedCard >= 0)
        {
            _runtime.CancelBattleSelection();
            return;
        }
        if (_runtime.ShovelSelected)
        {
            // 光标有工具时 Board::MouseDown 不会进 SeedPacket::MouseDown：先按空点落铲并清光标。
            _runtime.CancelBattleSelection();
            return;
        }
        // B03 1051 SeedPacket::MouseDown 868-871: any packet click during Whack's
        // BEFORE_PICK_SEED/PICK_SEED tutorial completes it (also applies to a failed pickup,
        // because SeedPacket::MouseDown reached the tutorial branch before returning).
        _runtime.NotifyWhackTutorialPacketClicked();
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
            _runtime.SetOutOfMoneyCounter(70); // SeedPacket::MouseDown 741 mOutOfMoneyCounter=70
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (_inLevelAlmanacOpen)
            return; // AlmanacDialog::KeyDown owns Esc/Return; no Award/pause shortcut may leak through.
        if (IsAwardCreditsOpen)
            return; // CreditScreen owns Space/Return/Escape (PauseCredits) and its buttons.
        if (IsAwardStoreOpen)
            return; // StoreScreenOverlay owns Escape/Return and the board is already Won.
        if (IsChooserStoreOpen)
            return; // Chooser-owned store owns Escape/Return; chooser clock/input stay frozen.
        // R96 W5M2R3-MECH-01: the active warning LawnDialog owns Y/Space/Enter=YES and N/Esc=NO
        // before the chooser's ESC=menu or any pause/battle shortcut sees the key.
        if (!string.IsNullOrEmpty(_chooserWarningKey))
        {
            HandleChooserWarningKey(key.Keycode);
            AcceptEvent();
            return;
        }
        // v1.1.0 I02: the modal ImitaterDialog (LawnDialog::KeyDown) owns Space/Return/Y
        // (ID_YES) and Escape/N (ID_NO) while it is open; both close it. Must run before
        // the chooser's Esc=menu and any pause shortcut.
        if (HandleChooserImitaterDialogKey(key.Keycode))
        {
            AcceptEvent();
            return;
        }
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
        // v1.0.27 C07: during the house-entry cutscene the original is in SCENE_ZOMBIES_WON:
        // Board::KeyDown Esc is gated by != SCENE_ZOMBIES_WON and CanPauseNow() rejects the
        // non-playing scene, so Space/Enter/Esc/seed hotkeys must not pause or select cards.
        if (_runtime.Phase == LevelPhase.Battle && _runtime.HouseEntryActive)
        {
            if (key.Keycode is Key.Escape or Key.Space or Key.Enter or Key.KpEnter)
                AcceptEvent();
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
                ReturnToModeSelectorOrMain("gameover-key");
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
        // r109: rebindable battle hotkeys (seed slots 1..10, shovel, slow motion). They are
        // evaluated before the original key switch so a user-rebound key such as Space can
        // own its action; Esc is never bindable (it is the settings cancel key).
        // r113: the scripted Intro shovel tutorial admits only the shovel binding; every
        // other hotkey remains Battle-only inside HandleBattleHotkey.
        var battleHotkeysAllowed = _runtime.Phase == LevelPhase.Battle ||
            (_runtime.Phase == LevelPhase.Intro && _runtime.DaveShovelTutorialActive);
        if (battleHotkeysAllowed && key.Keycode != Key.Escape && HandleBattleHotkey(key.Keycode))
        {
            AcceptEvent();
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
                    if (_runtime.SelectedCard >= 0 || _runtime.ShovelSelected || _runtime.UsableSeedInHand)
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
            case Key.Space:
            case Key.Enter:
                if (_runtime.Phase == LevelPhase.Battle)
                {
                    if (_runtime.ScaryPotterBattleDaveDialogueActive)
                    {
                        _runtime.AdvanceScaryPotterDaveDialogue();
                        AcceptEvent();
                        return;
                    }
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
                        // The cutscene dialogue itself still advances with Space/Return,
                        // exactly like a left click on Crazy Dave's line.
                        _runtime.AdvanceDaveDialogue();
                        AcceptEvent();
                        return;
                    }
                    if (_runtime.DaveShovelTutorialActive)
                    {
                        AcceptEvent();
                        return;
                    }
                }
                // r111: Space/Return are NOT a cutscene/ready-set-plant fast-forward.
                // SkipIntro()/SeekTo(BattleStartTick) here were a debug/test accelerator
                // from the first LevelScene port, not a native player binding: the
                // original SeedChooserScreen::KeyDown only binds ESC, and the intro,
                // lawn-lay and READY SET PLANT animations must play out for the player.
                // Probes that need to bypass them call runtime.SkipIntro()/SeekTo()
                // explicitly (the public test APIs are unchanged). The chooser remains
                // mouse-only (no Space/Enter confirm).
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
        if (IsAwardCreditsOpen)
            return;
        if (IsAwardStoreOpen)
            return;
        if (IsChooserStoreOpen)
            return;
        // r106: MoreSettingsPage handles its own Escape; pause shortcuts must stay dormant.
        // IsInputHandled guards against a child page closing on this same key event (the page
        // calls SetInputAsHandled in _Input) so the pause is never also cancelled.
        if (IsMoreSettingsPageOpen || GetViewport().IsInputHandled())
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
        canvas.DrawRect(WsSpan(), Colors.Black);
        var camera = StageCameraX;
        // r106: level backgrounds use the original 1400px art again (no wide-patch bitmaps);
        // r104's window-bounded camera coverage keeps the original stage at every window width.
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
            canvas.DrawRect(WsSpan(), new Color(0.42f, 0.55f, 0.25f));
        }

        DrawLawnSod(canvas, camera);
        // r118: original Board::DrawBackdrop draws the SCENE_ZOMBIES_WON house interior
        // (DrawHouseDoorBottom) BEFORE mPoolEffect->PoolEffectDraw. The pool water is
        // therefore composited OVER the house-door-bottom image, exactly as source.
        // Board::Draw: if (gameScene == SCENE_ZOMBIES_WON) DrawHouseDoorBottom(g) after
        // the background/sod. The interior overlay is chosen by background type (day at
        // (-126,225), night at (-125,196)); zombies then draw over it and the top mask
        // (RENDER_ITEM_DOOR_MASK, z=34) covers their exit.
        if ((_runtime.HouseEntryActive || _runtime.Phase == LevelPhase.Lost) &&
            HouseGameOverArtForCurrentStage() is { } houseArt)
        {
            var doorBottom = string.IsNullOrEmpty(houseArt.InteriorOverlay)
                ? null : _assets.Texture(houseArt.InteriorOverlay);
            if (doorBottom != null)
                canvas.DrawTexture(doorBottom,
                    new Vector2(houseArt.InteriorPosition.X - camera, houseArt.InteriorPosition.Y));
        }
        DrawPoolWater(canvas, camera);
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
        // v1.0.28 I,Zombie: Challenge::DrawBackdrop draws the red line at
        // x = 40 + columnLimit*80 - 8 (IZ1-5 352 / IZ6-8+ENDLESS 432 / IZ9 512), y=77.
        if (_runtime.IZombieActive && _runtime.Phase != LevelPhase.Chooser)
        {
            var izStripe = _assets.Texture("Wallnut_bowlingstripe.png");
            if (izStripe != null)
                canvas.DrawTexture(izStripe, new Vector2(
                    40f + IZombieRules.ColumnLimit(_plan.Id) * 80f - 8f - camera, 77f));
        }

    }

    // r92 user request "墓碑应该在格子正中间": after LevelRuntime.Graves zeroes the original
    /// <summary>
    /// r116: original Board::DrawBackdrop -> mPoolEffect->PoolEffectDraw(g, StageIsNight())
    /// runs right after the background (and before all actors/mowers/house overlay).
    /// r141: Board.cpp 5935-5937 guards it with StageHasPool() = Pool OR Fog (8734-8737) and
    /// passes StageIsNight() (fog=true -> *_night textures and 0x30 caustic alpha).
    /// 4-5 is Night terrain after migration, so it never reaches this water branch.
    /// </summary>
    private void DrawPoolWater(CanvasItem canvas, float camera)
    {
        if (_runtime == null || !BoardGeometry.HasPool(_plan.Terrain))
            return;
        _poolWaterEffect ??= new PoolWaterEffect(_assets);
        if (!_poolWaterEffect.Ready)
            return;
        // r123: base/shading are GL_CLAMP_TO_EDGE in the original; only mCausticImage has
        // RenderImageFlag_Repeat. Keep this CanvasItem Disabled (set in EnsureLayers) and draw
        // the two clamped layers here; DrawPoolCaustic owns the separate Repeat-enabled layer.
        // r119: PoolEffect.cpp keeps vertices whose coordinates are inside g->mClipRect. The
        // equivalent Godot clip is the complete actually-visible content-root span
        // (4:3 800x600, 16:9 [-O,800+O]), not the old 800px reference rectangle. Passing the
        // reference width discarded caustic/base/shading triangles while the intro/chooser
        // preview camera panned the pool into the extra 16:9 columns (white background3 hole).
        _poolWaterEffect.DrawBaseAndShading(canvas, _runtime.PoolEffectCounter, camera, WsSpan(),
            _plan.IsStageNight);
    }

    /// <summary>r123: the caustic-only pass of the original three-layer PoolEffectDraw.
    /// mCausticImage is the only pool texture flagged RenderImageFlag_Repeat in source
    /// (PoolEffect.cpp:50). It runs on its own CanvasItem at ZIndex 0 directly after
    /// StageLayer and before MowerShadowLayer, preserving base -> shading -> caustic order.
    /// The Repeat-enabled item is restricted to this layer so the bilinear fetch at the
    /// base/shading top edge v=0 clamps instead of wrapping the bottom texel row (which
    /// painted a thin alpha seam along the pool rim at high-resolution scaling).</summary>
    private void DrawPoolCaustic(CanvasItem canvas)
    {
        if (_runtime == null || !BoardGeometry.HasPool(_plan.Terrain))
            return;
        _poolWaterEffect ??= new PoolWaterEffect(_assets);
        if (!_poolWaterEffect.Ready)
            return;
        _poolWaterEffect.DrawCaustic(canvas, _runtime.PoolEffectCounter, StageCameraX, WsSpan(),
            _plan.IsStageNight);
    }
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

    // r120: CursorPreview (source RENDER_LAYER_TOP - 1) is ONE band for every row: it sits
    // exactly above the highest possible board item (LevelLayerZ.HighestBoardZ = 63 for the
    // 6-row pool board) and below the unified TopUi stack (Hud = 65). The old per-row 49/58
    // split duplicated the row band and let row-5 particle layers (row*10+8) tie the preview.
    private static int PlantPreviewZForRow(int gridY) => LevelLayerZ.CursorPreview;

    /// <summary>
    /// Original GridItem::DrawGraveStone (GOTY GridItem.cpp L158-200), per-row draw layer.
    /// <summary>
    /// v1.0.10 GridItem::DrawCrater (1051 Lawn/GridItem.cpp 225-295) via CraterVisualRules.Resolve:
    ///   base (GridToPixelX(col)-8, GridToPixelY(col,row)+40), unscaled cel (scale 1, lift 0);
    ///   water square  -> crater_water_day.png (StageIsNight: crater_water_night.png), col 1 while
    ///                    counter&lt;9000, y += sin(row*PI + col*PI*0.25 + mainCounter*PI*2/200)*2;
    ///   roof stage    -> col&lt;5 crater_roof_left.png (+16,-16), col&gt;=5 crater_roof_center.png
    ///                    (+18,-9), col 1 while fading;
    ///   other night   -> crater.png cel col 1, counter&lt;9000 crater_fading.png cel col 1;
    ///   other day     -> crater.png cel col 0, counter&lt;9000 crater_fading.png cel col 0;
    ///   counter&lt;25 linear alpha counter/25. All crater art is an Image cel, never a reanim.
    /// (The old roof branch drew the generic day crater at the day offset: wrong art + wrong place.)
    /// </summary>
    private void DrawCraters(CanvasItem canvas, int row)
    {
        if (_runtime is null)
            return;
        if (_runtime.BeghouledActive)
        {
            // v1.0.21 Beghouled: permanent Challenge crater cells (IMAGE_CRATER cel 1) and the
            // rotating Twist hover overlay, drawn in the same row layer as ordinary craters.
            DrawBeghouledCratersAndOverlay(canvas, row);
            return;
        }
        foreach (var crater in _runtime.Craters)
        {
            if (!crater.IsAlive || crater.Row != row)
                continue;
            var visual = CraterVisualRules.Resolve(_plan.Terrain, crater.Column, crater.Row, crater.Counter, _runtime.BattleTick);
            var texture = _assets.Texture(visual.Texture);
            if (texture is null)
                continue;
            var columns = CraterVisualRules.CelColumns(visual.Texture);
            var celWidth = texture.GetWidth() / (float)columns;
            var celHeight = texture.GetHeight();
            var drawWidth = celWidth * CraterVisualScale;
            var drawHeight = celHeight * CraterVisualScale;
            var x = visual.X + (celWidth - drawWidth) * 0.5f;
            var y = visual.Y + (celHeight - drawHeight) * 0.5f - CraterVisualLiftY;
            var color = new Color(1f, 1f, 1f, visual.Alpha);
            canvas.DrawTextureRectRegion(texture, new Rect2(x, y, drawWidth, drawHeight),
                new Rect2(visual.CelColumn * celWidth, 0f, celWidth, celHeight), color);
        }
    }

    /// <summary>W5 M3 GridItem::DrawLadder 403-410: ladder5 image at GridToPixelX+25,
    /// GridToPixelY-4, uniform scale0.8. R107: row layer Z=ZombieBodySlot-1=row*100+9,
    /// above plants but below every same-row zombie (source PLANT+800 < ZOMBIE).</summary>
    private void DrawLadders(CanvasItem canvas, int row)
    {
        if (_runtime is null) return;
        var texture = _assets.Texture("reanim/textures/reanim/Zombie_ladder_5.png");
        if (texture is null) return;
        foreach (var ladder in _runtime.Ladders)
        {
            if (!ladder.IsAlive || ladder.Row != row) continue;
            var x = BoardGeometry.GridToPixelX(ladder.Column) + 25f;
            var y = BoardGeometry.GridToPixelY(ladder.Column, ladder.Row, _plan.Terrain) - 4f;
            canvas.DrawTextureRect(texture, new Rect2(x, y, texture.GetWidth() * 0.8f, texture.GetHeight() * 0.8f), false, Colors.White);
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
        // r128: the merged-strip list only depends on the level's lawn definition. It used
        // to be rebuilt with a new List/SodLayerItem objects and LINQ/closure predicates on
        // every rendered frame; cache it once per lawn definition instead.
        if (!ReferenceEquals(_sodLayerCacheLawn, lawn) || _sodLayerCache is null)
        {
            _sodLayerCacheLawn = lawn;
            _sodLayerCache = BuildSodLayerCache(lawn);
        }
        var items = _sodLayerCache;
        if (items.Count == 0 && lawn.Reveals.Count == 0)
            return;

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

    private List<SodLayerItem> BuildSodLayerCache(LevelLawnDefinition lawn)
    {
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

        return items;
    }

    private void DrawMowerShadowRow(CanvasItem canvas, int row)
    {
        if (!_plan.PlayableRows.Contains(row))
            return;
        // LawnMower::DrawShadow selects IMAGE_PLANTSHADOW2 whenever StageIsNight is true;
        // the anchor/scale is unchanged. Fall back to the day cel only if the night asset
        // is absent, so a partial asset install never erases the mower shadow.
        var nightStage = _plan.IsStageNight;
        var shadow = _assets.Texture(nightStage ? "plantshadow2.png" : "plantshadow.png")
                     ?? (nightStage ? _assets.Texture("plantshadow.png") : null);
        if (!_runtime.IsMowerVisible(row))
            return;
        // R163 LawnMower::Draw 285: MOWER_SQUISHED draws no shadow.
        if (_runtime.MowerPhaseFor(row) == MowerPhase.Squished)
            return;
            var y = BoardGeometry.GridToPixelY(0, row, _plan.Terrain);
            var mowerY = LevelSceneMath.MowerRowY(y);
            var poolCleaner = _runtime.MowerIsPoolCleaner(row);
            var roofCleaner = _runtime.MowerIsRoofCleaner(row);
            // original Draw skips the shadow while the pool cleaner is in the water.
            if (poolCleaner && _runtime.MowerPoolHeight(row) != PoolMowerHeight.Land)
                return;
            Rect2 rect;
            if (poolCleaner)
            {
                // R144 LawnMower::Draw 295-315 LAWNMOWER_POOL: aShadowX=mPosX-7-17=-24,
                // aShadowY=mPosY-mAltitude+47-8=+39. PvzpDrawImageCelCenterScaledF takes the
                // scale==1 special path DrawImageF(posX,posY) => pos is TOP-LEFT, not a center.
                // Only non-unit scale uses the unscaled cel centre. Use live mower Y and altitude.
                rect = new Rect2(_runtime.MowerX(row) - 24f - StageCameraX,
                    _runtime.MowerY(row) - _runtime.MowerAltitude(row) + 39f,
                    MowerShadowWidth, MowerShadowHeight);
            }
            else if (roofCleaner)
            {
                // R143 LawnMower::Draw 295-320 LAWNMOWER_ROOF: aShadowX=mPosX-7-9=-16,
                // aShadowY=mPosY-mAltitude+47-36, +36 when MOWER_TRIGGERED (Running);
                // scaleY=1.2. CenterScaledTopLeft keeps the unscaled 86x36 centre fixed.
                var triggered = _runtime.MowerPhaseFor(row) == MowerPhase.Running;
                var paramX = _runtime.MowerX(row) - 16f;
                var paramY = _runtime.MowerY(row) - _runtime.MowerAltitude(row) + 11f + (triggered ? 36f : 0f);
                var (left, top) = ShadowGeometry.CenterScaledTopLeft(paramX, paramY,
                    MowerShadowWidth, MowerShadowHeight, 1f, 1.2f);
                rect = new Rect2(left - StageCameraX, top, MowerShadowWidth, MowerShadowHeight * 1.2f);
            }
            else
            {
                // r116 LawnMower::Draw LAWNMOWER_POOL shadow anchor: mPosX-7-17, mPosY-altitude+47-8.
                rect = MowerShadowRect(_runtime.MowerX(row), mowerY, StageCameraX);
            }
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
            // r108: Continue Game? / its Restart confirmation are click-only (no drag offset).
            if (_confirmResumeRestart)
                DrawNativeDialogFrame(canvas, ResumeRestartConfirmRect);
            else
                DrawNativeDialogFrame(canvas, ResumePromptDialogRect, tallBottom: true);
            return;
        }
        if (!_paused)
            return;
        if (_confirmRestart)
        {
            // r108: confirmations are click-only (no drag offset).
            DrawNativeDialogFrame(canvas, RestartConfirmDialogRect);
            return;
        }
        if (_pauseDialog)
        {
            // r108: GAME PAUSED keeps the original Dialog drag.
            canvas.DrawSetTransform(_pauseGamePausedDrag.Offset);
            DrawNativeDialogFrame(canvas, PauseDialogRect);
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }
        // r108: pause Options keeps the original Dialog drag. Leave Game? on top is click-only:
        // its frame/front sit at the default rect while Options stays where the player left it.
        canvas.DrawSetTransform(_pauseOptionsDrag.Offset);
        DrawOptionsMenu(canvas);
        canvas.DrawSetTransform(Vector2.Zero);
        // Leave Game? is a modal LawnDialog on top of the in-game Options menu.
        if (_confirmLeaveGame)
            DrawNativeDialogFrame(canvas, LeaveGameDialogRect);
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
        // r106: one shared painter (StoneButtonArt) is used by the pause menu's original
        // Restart Level / Main Menu buttons AND the new More Settings entry in both Options
        // panels, guaranteeing identical size, original stone slices and green caption art.
        float? cnAnchor = rect == PauseRestartRect ? 361f
            : rect == PauseMainMenuRect ? 370f
            : rect == TopRightMenuButtonRect ? 719f
            : null;
        StoneButtonArt.Draw(canvas, rect, label, down, hover, _loc.IsChinese,
            name => _assets.Texture(name), name => _assets.Font(name),
            CnGreen, CnGreenHover, cnAnchor);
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
        // r106: three 209x46 original stone buttons stacked above the original footer slab:
        // Restart Level / Main Menu / More Settings (same helper, same source art).
        var restartLabel = (_loc.Text("RESTART_LEVEL", _loc.IsChinese ? "重新开始" : "Restart Level") ?? "").Trim();
        var mainMenuLabel = (_loc.Text("MAIN_MENU_BUTTON", _loc.IsChinese ? "主菜单" : "Main Menu") ?? "").Trim();
        var moreSettingsLabel = (_loc.Text("MORE_SETTINGS", _loc.IsChinese ? "更多设置" : "More Settings") ?? "").Trim();
        DrawStoneButton(canvas, PauseRestartRect, restartLabel,
            _pauseLeftHeld && PauseRestartRect.HasPoint(mouse), PauseRestartRect.HasPoint(mouse));
        DrawStoneButton(canvas, PauseMainMenuRect, mainMenuLabel,
            _pauseLeftHeld && PauseMainMenuRect.HasPoint(mouse), PauseMainMenuRect.HasPoint(mouse));
        DrawStoneButton(canvas, PauseMoreSettingsRect, moreSettingsLabel,
            _pauseLeftHeld && PauseMoreSettingsRect.HasPoint(mouse), PauseMoreSettingsRect.HasPoint(mouse));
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

    // v1.1.8 v118-fonts: 1051 CN LawnDialog rule (v1.0.27 B31, v1.1.7 ProfileDialogOverlay,
    // v1.1.8 LawnConfirmDialog/ModeLockedDialog): CN dialog headers use the 24px header face
    // cn24b scaled 24/26 (1051 CN advances 24px, our cn24b advances 26px) and sit 10px left
    // of the dialog centre; CN dialog bodies use cn13 with the 1051 DwarvenTodcraft15 line
    // spacing of 24px (not cn15 and not cn13's own 19px line box). The 1051 CN dialog text is
    // a plain gold fill (no CN-only black outline; same as the v1.1.7/v1.1.8 menu dialogs and
    // the v1.0.27 C10 GameOver header). The dialog rects and vertical-centre baselines stay
    // exactly as calibrated before; only the face, header scale/shift and body line spacing change.
    private const float CnDialogTitleScale = 24f / 26f;
    private const float CnDialogTitleShiftX = 10f;
    private const float CnDialogBodyLineHeight = 24f;

    private MenuFont? DialogTitleFont() => _loc.IsChinese
        ? _assets.Font("cn24b") ?? _loc.HintFont ?? _fontSmall
        : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;

    private MenuFont? DialogBodyFont() => _loc.IsChinese
        ? _assets.Font("cn13") ?? _loc.SmallFont ?? _fontSmall
        : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;

    /// <summary>LawnDialog header: CN cn24b at 24/26 shifted 10px left; EN DwarvenTodcraft24 centred.</summary>
    private void DrawLawnDialogTitle(CanvasItem canvas, MenuFont? font, string text, float centerX,
        float baselineY, Color ink)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        if (_loc.IsChinese)
            DrawFontBaselineCentered(canvas, font, text, centerX - CnDialogTitleShiftX, baselineY,
                CnDialogTitleScale, ink);
        else
            DrawFontBaselineCentered(canvas, font, text, centerX, baselineY, 1f, ink);
    }

    /// <summary>Title, body and the footer stone button — drawn above the dialog zombie.</summary>
    private void DrawPauseFront(CanvasItem canvas)
    {
        canvas.DrawSetTransform(Vector2.Zero);
        if (_resumePrompt)
        {
            if (_confirmResumeRestart)
                DrawResumeRestartConfirmFront(canvas);
            else
                DrawResumePromptFront(canvas);
            return;
        }
        if (!_paused)
            return;
        if (_confirmLeaveGame)
        {
            DrawLeaveGameConfirmFront(canvas);
            return;
        }
        if (_confirmRestart)
        {
            DrawRestartConfirmFront(canvas);
            return;
        }
        if (!_pauseDialog)
            return; // Options widget painting lives in DrawOptionsMenu (back layer).

        canvas.DrawSetTransform(_pauseGamePausedDrag.Offset);
        var titleFont = DialogTitleFont();
        var bodyFont = DialogBodyFont();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var title = (_loc.Text("GAME_PAUSED", _loc.IsChinese ? "游戏暂停" : "GAME PAUSED") ?? "").Trim();
        var body = (_loc.Text("CLICK_TO_RESUME", _loc.IsChinese ? "点击返回游戏" : "Click to resume game") ?? "").Trim();
        var centerX = PauseDialogRect.Position.X + PauseDialogRect.Size.X * 0.5f;
        // LawnDialog::Draw header baseline = dialogTop + 45 + ascent(DwarvenTodcraft24) = +107.
        // Body: aFontY=271 + vertical center offset -> local baseline 274/275 (assets-r6).
        if (_loc.IsChinese)
        {
            // v1.1.8 v118-fonts: CN_V2 pause dialog reference (41_space_pause_dialog.png): the
            // original hardcoded CN strings carry gdi42 side padding (' 游戏暂停  ' /
            // '    点击返回游戏    '), so the visible gold text sits left of the generic
            // -10 header / -5 lines-area rule. Measured CN_V2 800x600 bboxes: title
            // x330..422,y181..202; body x336..425,y372..384. Draw the trimmed strings at
            // the same visible centres (title centreX-23.5 baseline +107; body centreX-19
            // baseline +293) with cn24b x 24/26 and cn13/24px. (EN keeps assets-r6 +275.)
            DrawFontBaselineCentered(canvas, titleFont, title, centerX - 23.5f,
                PauseDialogRect.Position.Y + 107f, CnDialogTitleScale, ink);
            DrawFontBaselineCentered(canvas, bodyFont, body, centerX - 19f,
                PauseDialogRect.Position.Y + 293f, 1f, ink);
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
        var titleFont = DialogTitleFont();
        var bodyFont = DialogBodyFont();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        // v1.0.28 NewOptionsDialog.cpp 333-358: Survival uses its own restart dialog text
        // (RESTART_SURVIVAL_HEADER / RESTART_SURVIVAL_BODY). CN from cn_shared LawnStrings:
        // 重新开始生存模式？ / 想要从头再尝试一次这个生存关卡吗？
        string title;
        string body;
        if (_runtime != null && _runtime.IsSurvivalMode)
        {
            title = (_loc.Text("RESTART_SURVIVAL_HEADER", _loc.IsChinese ? "重新开始生存模式？" : "Restart Survival?") ?? "").Trim();
            body = (_loc.Text("RESTART_SURVIVAL_BODY", _loc.IsChinese
                ? "想要从头再尝试一次这个生存关卡吗？"
                : "Do you want to try this survival \nlevel again from the beginning?") ?? "");
        }
        else
        {
            title = (_loc.Text("RESTART_LEVEL_HEADER", _loc.IsChinese ? "重新开始本关？" : "Restart Level?") ?? "").Trim();
            body = (_loc.Text("RESTART_LEVEL_BODY", _loc.IsChinese
                ? "你想要重新尝试本关吗？"
                : "Do you want to try this level \nagain from the beginning?") ?? "");
        }
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var titleBaseline = dialog.Position.Y + 107f;
        DrawLawnDialogTitle(canvas, titleFont, title, centerX, titleBaseline, ink);
        if (_loc.IsChinese)
        {
            // CN body (cn13) is one line: vertically re-center it in the same area as the EN lines.
            // LawnDialog lines area is insetLeft+2 .. w-insetRight-2 => its centre is dialogCentre-5.
            DrawFontBaselineCentered(canvas, bodyFont, body, centerX - 5f, dialog.Position.Y + 147f, 1f, ink);
        }
        else
        {
            var bodyLines = body.Replace("\r", string.Empty).Split('\n');
            // EN: two baselines, local 135 and 159 (line spacing 24).
            for (var i = 0; i < bodyLines.Length; i++)
                DrawFontBaselineCentered(canvas, bodyFont, bodyLines[i], centerX,
                    dialog.Position.Y + 135f + i * 24f, 1f, ink);
        }

        var mouse = GetLocalMousePosition();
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
        var titleFont = DialogTitleFont();
        var bodyFont = DialogBodyFont();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var titleBaseline = dialog.Position.Y + 107f;
        // v1.1.4 V114-save: 1051 ContinueDialog.cpp 40-53 — adventure shows the continue/restart
        // line; survival (or its stage-end counter) shows CONTINUE_GAME_OR_RESTART; every other
        // non-adventure mode shows CONTINUE_GAME and a NEW_GAME_BUTTON instead of Restart.
        var adventureMode = IsAdventureResumeSlot;
        var survivalText = _runtime?.IsSurvivalMode == true || (_runtime?.SurvivalNextStageCounter ?? 0) > 0;
        var bodyOrRestart = adventureMode || survivalText;
        var title = _loc.IsChinese ? "继续游戏？" : _loc.Text("CONTINUE_GAME_HEADER", "CONTINUE GAME?");
        DrawLawnDialogTitle(canvas, titleFont, title, centerX, titleBaseline, ink);
        if (_loc.IsChinese)
        {
            // The 1.0.0.1051 CN executable hard-codes these dialog strings in code;
            // they are not LawnStrings keys. They are emitted by r14_str_dump.
            var cnBody = bodyOrRestart
                ? "你想继续当前游戏还是重玩此关卡？"
                : "你想继续当前游戏还是开始新游戏？";
            DrawFontBaselineCentered(canvas, bodyFont, cnBody, centerX - 5f, dialog.Position.Y + 162f, 1f, ink);
        }
        else
        {
            // Reference 800x600 (en_22): two lines, local baselines 150 and 174.
            var body = bodyOrRestart
                ? _loc.Text("CONTINUE_GAME_OR_RESTART", "Do you want to continue your current game or restart the level?")
                : _loc.Text("CONTINUE_GAME", "Do you want to continue your current game or start a new game?");
            var bodyLines = WrapDialogLines(bodyFont, body, dialog.Size.X - 86f);
            DrawDialogLinesCentered(canvas, bodyFont, bodyLines, centerX, dialog.Position.Y + 162f, ink, false);
        }

        var mouse = GetLocalMousePosition();
        var continueLabel = _loc.Text("CONTINUE_BUTTON", "Continue");
        var restartLabel = adventureMode
            ? (_loc.IsChinese ? "重玩关卡" : "Restart Level")
            : _loc.Text("NEW_GAME_BUTTON", "New Game");
        var cancelLabel = _loc.Text("DIALOG_BUTTON_CANCEL", _loc.IsChinese ? "取消" : "CANCEL");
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
        var titleFont = DialogTitleFont();
        var bodyFont = DialogBodyFont();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var titleBaseline = dialog.Position.Y + 107f;
        // v1.1.4 V114-save: 1051 ContinueDialog.cpp 162-189 — adventure keeps the original
        // Restart confirmation; non-adventure asks NEW_GAME_HEADER / NEW_GAME with the
        // NEW_GAME_BUTTON yes label (New Game click, then this confirmation).
        var adventureMode = IsAdventureResumeSlot;
        var title = adventureMode
            ? (_loc.IsChinese ? "重新开始关卡？" : "Restart Level?")
            : (_loc.IsChinese ? "开始新游戏？" : _loc.Text("NEW_GAME_HEADER", "New Game?"));
        var body = adventureMode
            ? (_loc.IsChinese ? "你真的要重玩此关？" : "Are you sure that you want to restart the level?")
            : (_loc.IsChinese ? "你确定要开始新游戏吗？" : _loc.Text("NEW_GAME", "Are you sure that you want to start a new game?"));
        DrawLawnDialogTitle(canvas, titleFont, title, centerX, titleBaseline, ink);
        if (_loc.IsChinese)
        {
            // CN body (cn13) is one line; keep the same re-centred baseline as the EN confirm;
            // LawnDialog's lines area (w-86 starting at insetLeft+2) centres at dialogCentre-5.
            DrawFontBaselineCentered(canvas, bodyFont, body, centerX - 5f, dialog.Position.Y + 147f, 1f, ink);
        }
        else
        {
            var bodyLines = WrapDialogLines(bodyFont, body, dialog.Size.X - 86f);
            DrawDialogLinesCentered(canvas, bodyFont, bodyLines, centerX, dialog.Position.Y + 147f, ink, false);
        }

        var mouse = GetLocalMousePosition();
        var yesLabel = (adventureMode
            ? _loc.Text("RESTART_BUTTON", "RESTART")
            : _loc.Text("NEW_GAME_BUTTON", "New Game")).Trim();
        var noLabel = _loc.Text("DIALOG_BUTTON_CANCEL", _loc.IsChinese ? "取消" : "CANCEL").Trim();
        var yesHover = ResumeRestartConfirmYesRect.HasPoint(mouse);
        var noHover = ResumeRestartConfirmNoRect.HasPoint(mouse);
        DrawStoneButton(canvas, ResumeRestartConfirmYesRect, yesLabel, false, yesHover);
        DrawStoneButton(canvas, ResumeRestartConfirmNoRect, noLabel, false, noHover);
    }

    private void DrawLeaveGameConfirmFront(CanvasItem canvas)
    {
        var dialog = LeaveGameDialogRect;
        var titleFont = DialogTitleFont();
        var bodyFont = DialogBodyFont();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var title = _loc.IsChinese ? "离开游戏？" : "Leave Game?";
        DrawLawnDialogTitle(canvas, titleFont, title, centerX, dialog.Position.Y + 107f, ink);
        var body = _loc.IsChinese
            ? "你想返回主菜单吗？\n\n你的游戏进度将被保存。"
            : "Do you want to return\nto the main menu?\n\nYour game will be saved.";
        var lines = body.Replace("\r", string.Empty).Split('\n');
        // LawnDialog centers the body block between the header and the button row. The
        // block centre shifts by half the height difference from the 413x310 confirm dialogs.
        var centerBaseline = dialog.Position.Y + 147f + (dialog.Size.Y - 310f) * 0.5f;
        var bodyCenterX = _loc.IsChinese ? centerX - 5f : centerX;
        DrawDialogLinesCentered(canvas, bodyFont, lines, bodyCenterX, centerBaseline, ink, false);

        var mouse = GetLocalMousePosition();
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
        // r108: same funnel as the menu toggle: exiting fullscreen must restore a 16:9 client
        // when the widescreen setting is ON (and keep 800x600 when it is OFF).
        WidescreenLayout.SetFullscreen(enabled, "level-pause-options");
        GD.Print($"LEVEL options fullscreen={enabled} mode={DisplayServer.WindowGetMode()} {WidescreenLayout.DescribeState()}");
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
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            return;
        }
        if (PauseMoreSettingsRect.HasPoint(position))
        {
            // r107 audio: same original stone-button click as Restart Level / Main Menu
            // (buttonclick.ogg, -6 dB) once on release; the MoreSettings page itself is silent
            // on open, plays one click for its Toggle and one for Back/Esc (ClosePage).
            _audio.PlaySfx("buttonclick.ogg", -6f);
            OpenPauseMoreSettingsPage();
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

    /// <summary>r106: in-level Options entry opens the same normal MoreSettingsPage as the main menu.</summary>
    public bool IsMoreSettingsPageOpen =>
        _moreSettingsPage != null && GodotObject.IsInstanceValid(_moreSettingsPage);
    public MoreSettingsPage? ActiveMoreSettingsPage => IsMoreSettingsPageOpen ? _moreSettingsPage : null;

    private void OpenPauseMoreSettingsPage()
    {
        if (IsMoreSettingsPageOpen)
            return;
        _pauseLeftHeld = false;
        var page = new MoreSettingsPage
        {
            Name = "MoreSettingsPage",
            Assets = _assets.Menu,
            Localization = _loc.Startup,
        };
        page.Closed = () =>
        {
            _moreSettingsPage = null;
            if (page.HdTexturesToggled)
            {
                // r108: all texture objects were already re-uploaded in place by HdTexturePack.
                // The seed-packet renderer also caches rasterized frames + GetImage copies.
                _packetRenderer.InvalidateCache();
                GD.Print($"LEVEL HD textures applied in place: {HdTexturePack.Describe()} " +
                         $"hdEnabled={_assets.Menu.HdTexturesEnabled} sameLevel={_levelId}");
            }
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
        };
        _moreSettingsPage = page;
        AddChild(page);
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        GD.Print($"LEVEL pause Options -> MoreSettingsPage open {WidescreenLayout.DescribeState()}");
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
        // 1051 NewOptionsDialog MAIN_MENU -> DoConfirmBackToMain -> DoBackToMain -> ShowGameSelector.
        // Unlike victory/GameOver (ShowChallengeScreen) this must open the plain tombstone main menu.
        ReturnToMainMenuFromPause("leave-game");
    }

    private void CancelLeaveGame()
    {
        _confirmLeaveGame = false;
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
        // r109 slow motion: the pause menu/dialog must run at normal time; suspend the slow
        // scale while paused and restore it on resume when slow mode is still on.
        if (paused)
            SuspendSlowTimeScaleForPause();
        else
            ResumeSlowTimeScaleAfterPause();
        // r87-dialogs: every new pause menu / GAME PAUSED dialog starts at its default
        // centered position and previous offsets never accumulate into the next open.
        ResetPauseMenuDrags();
        _confirmRestart = false;
        _confirmLeaveGame = false;
        _pauseLeftHeld = false;
        _pauseSliderActive = -1;
        _pauseSliderDragging = false;
        _treePaused = paused;
        if (paused && _runtime.Phase == LevelPhase.Intro)
        {
            // Board::Pause 4687-4691: pausing in SCENE_LEVEL_INTRO skips GamePause/GameMusicPause.
            // Set the bypass BEFORE GetTree().Paused so AudioDirector never sees paused && !bypass.
            _introPauseAudioBypass = true;
            _audio.TreePauseAudioBypass = true;
        }
        GetTree().Paused = paused;
        if (!paused && _introPauseAudioBypass)
        {
            // Clear only after the tree pause is gone (mirror of Almanac guard teardown): music was
            // never StreamPaused and MuteOnPause Foley slots were never marked PausedForGamePause.
            _introPauseAudioBypass = false;
            _audio.TreePauseAudioBypass = false;
        }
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
            // v1.1.4 V114-save: adventure keeps the legacy single slot; every other mode
            // reads its own slot keyed by the stable level/mode id (1051 per-GameMode save).
            // The slot kind comes from the immutable definition (not runtime state that is
            // only fully initialised after this startup check: Plan.ChallengeModeId, wave mode
            // etc. can still be empty for a non-adventure clone during construction).
            var adventureMode = IsAdventureResumeSlot;
            var resume = adventureMode
                ? UserProfileStore.LoadMidlevelResume(profile)
                : UserProfileStore.LoadModeResume(profile, _definition.Id);
            // v1.1.6 V116-saves migration: v1.1.4/v1.1.5 wrote adventure 1-5/2-5/3-5/4-5 into a
            // per-mode slot because IsMinigame also flags the board rule. 1051 uses ADVENTURE's
            // single legacy slot for them; if the legacy slot is empty adopt the old per-mode
            // slot, migrate it to legacy and remove the per-mode copy below.
            var migratedModeKey = string.Empty;
            if (adventureMode && resume == null)
            {
                var oldModeResume = UserProfileStore.LoadModeResume(profile, _definition.Id);
                if (oldModeResume is not null && string.Equals(oldModeResume.LevelId, _definition.Id, StringComparison.Ordinal))
                {
                    resume = oldModeResume;
                    migratedModeKey = _definition.Id;
                }
            }
            if (resume == null)
            {
                GD.Print($"LEVEL resume none slot={(adventureMode ? "adventure" : "mode:" + _definition.Id)} level={_definition.Id}");
                return;
            }
            if (!string.Equals(resume.LevelId, _definition.Id, StringComparison.Ordinal))
            {
                GD.Print($"LEVEL resume slot belongs to level={resume.LevelId}; starting {_definition.Id} fresh");
                return;
            }
            if (!LevelRuntime.TryParseMidlevelSnapshot(resume.Payload, out var snapshot, out var error) ||
                !string.Equals(snapshot.LevelId, _definition.Id, StringComparison.Ordinal))
            {
                GD.PushWarning($"LEVEL resume invalid level={resume.LevelId}: {error}; clearing and starting fresh");
                ClearCurrentLevelResume("invalid-resume-load");
                if (migratedModeKey.Length > 0)
                    UserProfileStore.ClearModeResume(profile, migratedModeKey);
                return;
            }
            if (migratedModeKey.Length > 0)
            {
                // ClearModeResume also deletes a legacy slot with the same LevelId, so remove the
                // old per-mode copy FIRST (legacy is empty here), then write the legacy slot.
                UserProfileStore.ClearModeResume(profile, migratedModeKey);
                UserProfileStore.SaveMidlevelResume(profile, resume.LevelId, resume.Payload);
                GD.Print($"LEVEL resume MIGRATED old per-mode slot mode:{migratedModeKey} -> adventure legacy slot level={resume.LevelId}");
            }
            _seed = snapshot.Seed;
            _pendingResume = snapshot;
            GD.Print($"LEVEL resume found slot={(adventureMode ? "adventure" : "mode:" + _definition.Id)} level={snapshot.LevelId} tick={snapshot.TargetTick} " +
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
        // v1.2.5 V2: a snapshot carrying the full runtime+actor+scene state is restored DIRECTLY
        // (no replay, no simulation step, no RNG draw). Only Battle is enabled for direct restore
        // in v1.2.5; a V2 Chooser snapshot keeps the legacy replay path (V2 still saved it).
        if (snapshot.Version >= 2 && snapshot.FullState is not null)
        {
            if (string.Equals(snapshot.Phase, nameof(LevelPhase.Battle), StringComparison.Ordinal))
            {
                var directSw = System.Diagnostics.Stopwatch.StartNew();
                if (TryRestoreFullStateDirect(snapshot, out var directError))
                {
                    directSw.Stop();
                    GD.Print($"LEVEL resume RESTORE_MODE=direct-v2 elapsedMs={directSw.Elapsed.TotalMilliseconds:F2} tick={_runtime.Tick} battle={_runtime.BattleTick} actorsMode=direct");
                    RefreshPresentationAfterResumeRestore("v2-direct");
                    OpenResumePrompt(treePaused: true);
                    GD.Print($"LEVEL resume prompt OPEN level={_definition.Id} tick={_runtime.Tick} " +
                             $"sun={_runtime.Sun} plants={_runtime.PlantsPlaced} treePaused={GetTree().Paused} mode=direct-v2 replaying={_runtime.IsReplayingResume}");
                    return true;
                }
                GD.PushWarning($"LEVEL resume V2 direct restore failed: {directError}; rebuilding a fresh runtime and falling back to legacy replay");
                RebuildActorsAndRuntime();
            }
            else
            {
                GD.Print($"LEVEL resume V2 snapshot phase={snapshot.Phase}: direct restore is only enabled for Battle in v1.2.5; using legacy replay");
            }
        }
        var autoDemoBeforeReplay = _runtime.AutoDemo;
        _runtime.AutoDemo = false;
        var replaySw = System.Diagnostics.Stopwatch.StartNew();
        var replayed = _runtime.ReplayMidlevelSnapshot(snapshot, out var error);
        replaySw.Stop();
        _runtime.AutoDemo = autoDemoBeforeReplay;
        GD.Print($"LEVEL resume RESTORE_MODE=replay-v1 elapsedMs={replaySw.Elapsed.TotalMilliseconds:F2} targetTick={snapshot.TargetTick} actions={snapshot.Actions.Count} replaying={_runtime.IsReplayingResume}");
        // Replay re-executes the captured PlaceRake charge spend; it is the same purchase
        // already persisted by the original run, so do not subtract the profile again.
        _scaryPotterRakeChargesApplied = _runtime.ScaryPotterRakeChargesUsed;
        if (replayed)
        {
            // v1.2.5: present the replayed simulation state before pausing the tree. Actor node
            // positions/clips are otherwise only synced by the render-frame Actor._Process, which
            // never runs once the Continue prompt pauses the tree inside _Ready (wrong Digger
            // position before Continue). Presentation-only: no Step/RNG/clock change.
            RefreshPresentationAfterResumeRestore("v1-replay");
            OpenResumePrompt(treePaused: true);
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
    /// <summary>v1.1.4 V114-save: the legacy single resume slot belongs to Adventure Mode
    /// only. Derived from the immutable LevelDefinition so it is identical at construction
    /// (startup resume lookup) and mid-battle: survival (Survival.Enabled), I,Zombie
    /// (type=izombie), Vasebreaker/Scary Potter (type=scary_potter) and every mini-game
    /// (IsMinigame / ChallengeModeId, including the clones that inherit type=adventure such as
    /// War and Peas / Last Stand) use their own per-mode slot keyed by the level id.</summary>
    private bool IsAdventureResumeSlot =>
        _definition.Type == "adventure" &&
        _definition.Survival?.Enabled != true && string.IsNullOrEmpty(_definition.ChallengeModeId);

    /// <summary>v1.1.4 V114-save: raised synchronously by LevelRuntime at the exact 100 Hz
    /// tick where mNextSurvivalStageCounter==1 (1051 Board::UpdateLevelEndSequence 1745
    /// TryToSaveGame). The board is still in Battle at that tick, so the captured snapshot has
    /// Phase=Battle and SurvivalNextStageCounter=1.</summary>
    private void OnSurvivalCheckpointRequested()
    {
        if (_selfTest)
            return;
        var saved = SaveCurrentLevelResume("survival-stage-end");
        GD.Print($"LEVEL survival stage-end TryToSaveGame (mNextSurvivalStageCounter==1) saved={saved} level={_definition.Id} tick={_runtime.Tick} battle={_runtime.BattleTick} counter={_runtime.SurvivalNextStageCounter}");
    }

    private bool SaveCurrentLevelResume(string reason)
    {
        // v1.1.4 V114-save: 1051 Board::NeedSaveGame 322-331 — excluded modes never save.
        // Port: Zen Garden / Tree of Wisdom are separate scenes (not LevelScene); the 1-0
        // intro diorama is the INTRO mode; the ICE mini-game and UPSELL board do not exist
        // in this port. The 1-1 first-run tutorial still runs in an ordinary Battle scene and
        // stays saveable (1051 NeedSaveGame does not exclude it).
        if (_runtime.IsIntro10Diorama)
        {
            GD.Print($"LEVEL resume NOT saved reason={reason}: INTRO diorama (1051 NeedSaveGame exclusion)");
            return false;
        }
        // Automatic source calls (survival mNextSurvivalStageCounter==1, app focus loss) run
        // only in SCENE_PLAYING (Battle). The port's established Leave Game / app-close
        // contract also saves the seed-chooser freeze (Chooser is the mid-level pre-battle
        // state; r85/r89), so those two reasons keep their pre-existing phase set.
        var automatic = reason is "survival-stage-end" or "focus-out";
        if (_runtime.Phase is not (LevelPhase.Battle or LevelPhase.Chooser) ||
            (automatic && _runtime.Phase != LevelPhase.Battle))
        {
            GD.Print($"LEVEL resume NOT saved reason={reason}: phase={_runtime.Phase}");
            return false;
        }
        try
        {
            if (!_runtime.TryCaptureMidlevelSnapshot(out var snapshot, out var error, _chooserSelection, ChooserImitaterTargetId))
            {
                GD.PushWarning($"LEVEL resume capture failed reason={reason}: {error}");
                return false;
            }
            // v1.2.5 V2: attach the full runtime + actor + scene state captured at the same tick.
            // If the V2 capture fails (e.g. an unsupported runtime field) fall back to a V1
            // snapshot (replayable Actions) instead of failing the save entirely.
            var fullCaptured = false;
            if (_bridge is ActorSceneBridge fullActorBridge)
            {
                try
                {
                    var full = _runtime.CaptureFullStateSnapshot(fullActorBridge.CaptureActorStateJson(), CaptureSceneResumeStateJson());
                    snapshot.Version = 2;
                    snapshot.FullState = full;
                    snapshot.StateDigest = full.Digest;
                    fullCaptured = true;
                }
                catch (Exception fullException)
                {
                    snapshot.Version = 1;
                    snapshot.FullState = null;
                    GD.PushWarning($"LEVEL resume V2 capture failed reason={reason}: {fullException.Message}; saving V1 snapshot instead");
                }
            }
            else
            {
                snapshot.Version = 1;
                snapshot.FullState = null;
            }
        var payload = LevelRuntime.SerializeMidlevelSnapshot(snapshot);
        var profile = UserProfileStore.LoadOrCreate();
        var adventureMode = IsAdventureResumeSlot;
        if (adventureMode)
        {
            // Drop a stale pre-v1.1.6 per-mode copy for special adventure boards (1-5/2-5/3-5/4-5)
            // BEFORE writing legacy: ClearModeResume also removes a legacy slot with that LevelId.
            if (_definition.IsMinigame) UserProfileStore.ClearModeResume(profile, _definition.Id);
            UserProfileStore.SaveMidlevelResume(profile, _definition.Id, payload);
        }
        else
            UserProfileStore.SaveModeResume(profile, _definition.Id, payload);
        GD.Print($"LEVEL resume SAVED reason={reason} slot={(adventureMode ? "adventure" : "mode:" + _definition.Id)} level={_definition.Id} tick={snapshot.TargetTick} " +
                $"battle={snapshot.BattleTick} sun={snapshot.Sun} plants={snapshot.PlantsPlaced} " +
                $"actions={snapshot.Actions.Count} chooser=[{string.Join(",", snapshot.ChooserSelection)}] " +
                $"v2={fullCaptured} fullStateBytes={(fullCaptured ? snapshot.FullState!.RuntimeStateJson.Length : 0)} " +
                $"actorBytes={(fullCaptured ? snapshot.FullState!.ActorStateJson?.Length ?? 0 : 0)} sceneBytes={(fullCaptured ? snapshot.FullState!.SceneStateJson?.Length ?? 0 : 0)} " +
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
            if (!IsAdventureResumeSlot)
            {
                // v1.1.4 V114-save: only this mode's own slot is cleared; other modes and
                // the adventure legacy slot stay untouched.
                UserProfileStore.ClearModeResume(profile, _definition.Id);
                GD.Print($"LEVEL mode resume CLEARED reason={reason} level={_definition.Id}");
                return;
            }
            var resume = UserProfileStore.LoadMidlevelResume(profile);
            if (resume == null)
                return;
            if (!string.Equals(resume.LevelId, _definition.Id, StringComparison.Ordinal))
                return;
            UserProfileStore.ClearMidlevelResume(profile);
            if (_definition.IsMinigame) UserProfileStore.ClearModeResume(profile, _definition.Id);
            GD.Print($"LEVEL resume CLEARED reason={reason} level={_definition.Id}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL resume clear failed reason={reason}: {exception.Message}");
        }
    }

    /// <summary>
    /// r160 R3-D1: source restart confirmation (LawnApp::FinishRestartConfirmDialog 1000-1008 and
    /// NewOptionsDialog 374-381) copies mSawYeti = mBoard->mKilledYeti BEFORE creating the next
    /// board. Queue that one-shot carry for the next LevelScene (and the restart target level) and
    /// return the level id. RestartLevel calls this; the method is public so probes/tests can
    /// exercise the real restart carry path without driving the pause / confirm dialog or a
    /// scene reload. The next LevelScene._Ready consumes the carry exactly once.
    /// </summary>
    public string QueueRestartCarryForNextBoard()
    {
        var levelId = _definition.Id;
        var sawYeti = _runtime?.KilledYeti == true;
        _pendingRestartSawYeti = sawYeti;
        _pendingRestartSawYetiLevelId = levelId;
        if (!StartupTransition.QueueLevelRestart(levelId))
            _fallbackPendingLevelId = levelId;
        return levelId;
    }

    private void RestartLevel()
    {
        // r109: a restart always resets slow motion / Engine.TimeScale.
        ResetSlowModeForExit("restart");
        // Source RESTART_LEVEL: StopAllMusic + CancelPausedFoley, then restart the
        // same level/game mode. A restart discards the mid-level resume of this level.
        _resumePrompt = false;
        _confirmResumeRestart = false;
        _confirmLeaveGame = false;
        ClearCurrentLevelResume("restart-level");
        GetTree().Paused = false;
        _treePaused = false;
        // v1.1.3 V113-cleanup: every restart path (game-over TRY AGAIN click/key, pause-menu
        // restart confirm click/key, Continue/Resume-dialog restart click/key) funnels here.
        // Source RESTART_LEVEL destroys the old Board (all its particles/reanim/audio) before
        // PreNewGame; a scene reload alone would leave this board's transient particles and the
        // autoload AudioDirector's SFX/persistent/foley loops (dancer music etc.) alive. One
        // unified entry clears both before the old music stop; the new scene starts clean.
        _runtime.ClearTransientEffectsAndAudio("restart");
        _audio.StopMusic(0.2f);
        // Reload constructs a fresh LevelScene: hand the canonical current-level id
        // (from the resolved catalog definition, never a level-specific literal) to its
        // one-shot pending slot so pause/game-over/resume restart all reopen this level.
        var restartLevelId = QueueRestartCarryForNextBoard();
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
        // r108: Continue Game? and its Restart confirmation are click-only (no drag state);
        // stone buttons keep their original press path.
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
        _pauseLeftHeld = false;
        _treePaused = false;
        GetTree().Paused = false;
        _audio.PlaySfx("buttonclick.ogg", -6f);
        // Original ContinueDialog::ButtonDepress(Continue) erases the loaded save file:
        // the session now continues in-memory and a later Leave Game? writes it again.
        // 1051: the survival stage-end save (mNextSurvivalStageCounter==1) is kept so the
        // same stage boundary can still be resumed after Continue; every other save is
        // deleted here.
        var keepSurvivalStageEnd = _runtime.IsSurvivalMode && _runtime.SurvivalNextStageCounter == 1;
        if (keepSurvivalStageEnd)
            GD.Print("LEVEL resume CONTINUE keeps the survival stage-end save (mNextSurvivalStageCounter==1)");
        else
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
        _pauseLeftHeld = false;
        _treePaused = false;
        GetTree().Paused = false;
        _audio.PlaySfx("buttonclick.ogg", -6f);
        _audio.StopMusic(0.3f);
        GD.Print($"LEVEL resume CANCEL source={source} -> main menu (resume slot kept)");
        ReturnToModeSelectorOrMain("resume-cancel");
    }

    /// <summary>
    /// Local 1.0.0.1051 also calls Board::TryToSaveGame from the app shutdown path: keep the
    /// same mid-level snapshot when the window is closed during active battle (and not while
    /// the Continue prompt is already showing, where the resume slot is authoritative).
    /// </summary>
    public override void _Notification(int what)
    {
        // v1.2.7 v1127-mobile-save: mobile has no WM_CLOSE_REQUEST. Godot 4 delivers
        // NOTIFICATION_APPLICATION_PAUSED before the app is suspended/backgrounded (the only
        // reliable pre-suspend callback) and NOTIFICATION_WM_GO_BACK_REQUEST when the Android
        // back button quits the app (quit_on_go_back default true). Both now save the resume
        // slot with the same Battle/Chooser/!resumePrompt guard as the desktop app-close path.
        // ApplicationPaused may arrive together with FocusOut: a repeated save of the same state
        // is harmless and each reason is logged (no gameplay state/RNG is touched by a save).
        var closeReason = what == (int)NotificationWMCloseRequest ? "app-close"
            : what == (int)NotificationApplicationPaused ? "app-pause"
            : what == (int)NotificationWMGoBackRequest ? "back-request"
            : null;
        if (closeReason != null && !_selfTest && !_notMigrated &&
            _runtime != null && (_runtime.Phase == LevelPhase.Battle || _runtime.Phase == LevelPhase.Chooser) &&
            !_resumePrompt)
        {
            // r89: chooser-phase snapshots are saveable (r85); WM_CLOSE/mobile pause/back must use
            // the same phase set as pause -> Leave Game, otherwise closing at chooser loses it.
            // Saves also work while the tree is paused (pause menu open): no Step/render is needed.
            var saved = SaveCurrentLevelResume(closeReason);
            if (what != (int)NotificationWMCloseRequest)
                GD.Print($"LEVEL {closeReason} TryToSaveGame saved={saved} level={_definition.Id} tick={_runtime?.Tick} battle={_runtime?.BattleTick} treePaused={GetTree().Paused}");
        }
        if (what == (int)NotificationApplicationFocusOut && !_selfTest && !_notMigrated &&
            _runtime != null && _runtime.Phase == LevelPhase.Battle && !_resumePrompt)
        {
            // v1.1.4 V114-save: 1051 LawnApp focus-loss TryToSaveGame (NeedSaveGame requires
            // SCENE_PLAYING); writes only the current mode's slot.
            var focusSaved = SaveCurrentLevelResume("focus-out");
            GD.Print($"LEVEL focus-out TryToSaveGame saved={focusSaved} level={_definition.Id}");
        }
    }

    public override void _ExitTree()
    {
        // r142: a chooser-owned store torn down with the scene must not run its Closed refresh.
        _chooserStoreOverlay = null;
        // r139: leaving the level ends its lifecycle; a fresh LevelScene starts with both switches OFF.
        _plantHealthDisplayEnabled = false;
        _zombieHealthDisplayEnabled = false;
        ResetSlowModeForExit("exit-tree");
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
        if (_introPauseAudioBypass)
        {
            _introPauseAudioBypass = false;
            if (_audio != null) _audio.TreePauseAudioBypass = false;
        }
    }

    // ---------------------------------------------------------------------
    // Level award packet (Source: CoinType::COIN_FINAL_SEED_PACKET)
    // ---------------------------------------------------------------------
    private Rect2 LevelAwardHitRect()
    {
        var reward = _runtime.LevelAwardReward ?? _definition.Reward;
        if (reward != null && reward.EffectiveKind is "carkeys" or "taco")
        {
            // Coin::MouseHitTest uses the logical 80x80 coin rect [mPosX,mPosX+mWidth) x
            // [mPosY,mPosY+mHeight), independent of the draw scale. mWidth/mHeight = 80 are
            // recoverable from the original collect-centre formula (mWidth/2,mHeight/2).
            // r141: COIN_TACO is the same 80x80 logical coin (IMAGE_TACO) as COIN_CARKEYS.
            return new Rect2(_runtime.LevelAwardX, _runtime.LevelAwardY,
                reward.EffectiveDropCollectCenterX * 2f, reward.EffectiveDropCollectCenterY * 2f);
        }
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
            var source = texture != null ? AwardDropSourceRect(reward, texture) : new Rect2(0f, 0f, SeedPacketWidth, SeedPacketHeight);
            var width = source.Size.X * reward.EffectiveDropScale * scale;
            var height = source.Size.Y * reward.EffectiveDropScale * scale;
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
        if (_runtime.LevelAwardActive && _runtime.LevelAwardCollecting && !_awardEffectStarted)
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
        canvas.DrawRect(WsFullView(), LevelAwardFadeColor(fade));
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
            // Coin.cpp:835-839 grayscale-flashes the body while uncollected (75 ticks, 255→55→255).
            // The attachment glow was already drawn above in full colour and is NOT flashed.
            // Coin.cpp:921-933: sunflower trophies draw one cel (0=silver,1=gold) at .6; generic
            // COIN_TROPHY draws the whole trophy_hi_res.png at .5. Rewards carry both geometry.
            var source = AwardDropSourceRect(reward, texture);
            var size = source.Size * reward.EffectiveDropScale * scale;
            var center = new Vector2(x + reward.EffectiveDropOffsetX, y + reward.EffectiveDropOffsetY);
            var destination = new Rect2(center - size * 0.5f, size);
            var modulate = AwardDropBodyModulate(_runtime, reward);
            if (reward.DropTextureCelCount is > 1)
                canvas.DrawTextureRectRegion(texture, destination, source, modulate);
            else
                canvas.DrawTextureRect(texture, destination, false, modulate);
            return;
        }

        var w = SeedPacketWidth * scale;
        var h = SeedPacketHeight * scale;
        // Coin::Draw: DrawSeedPacket at 0.5*(mWidth - mScale*mWidth) + mPosX etc.
        var rect = new Rect2(x + (SeedPacketWidth - w) * 0.5f, y + (SeedPacketHeight - h) * 0.5f, w, h);
        // r21: runtime SeedPacket at the coin's graphics scale (switch to SeedPacket_Larger
        // above 1x, exactly like DrawSeedPacket g->mScaleX > 1).
        _packetRenderer.Draw(canvas, _runtime.LevelAwardSeedId, rect.Position, scale,
            SeedPacketStyle.Normal, _fontPrice,
            acceleratedPricePlus: _runtime.PacketUsesAcceleratedPricing(_runtime.LevelAwardSeedId));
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
    private readonly record struct CardHudState(string SeedId, int Cost, int Cooldown, int Recharge, int SelectIndex,
        string ImitaterTargetId = "");

    // v1.1.2: once BattleCards exists it is the one card source in every phase (Battle, and
    // LawnLay/ReadySetPlant after a survival repick where ConfirmChooser rebuilds it).
    private int ActiveCardCount => _runtime.BattleCards.Count > 0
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
        // r111: this is a pure LAYOUT/DRAW count (bank width, packet X table, shovel X and
        // the empty-slot silhouettes) - it never feeds card capacity, unlocks or chooser
        // decisions. Before the unlock-count chooser opens (available <= effective cap) the
        // original hides every slot that has no packet (e.g. 1-1 shows one card in a 6-slot
        // bank). The user asked for the seed slots to always be visible, with the original
        // empty-slot silhouette, so lay out the whole capacity the unlock-count policy uses:
        // 6 + owned packet upgrades (clamped by the bank's data capacity, 1..10). A capacity-
        // limited board (e.g. the 3-slot whack bank) therefore still shows only its own 3;
        // conveyor keeps its own 10-packet belt width and is not part of the standard bank.
        if (_runtime == null)
            return Math.Clamp(Math.Max(1, _definition.Presentation?.SeedBankSlots ?? 0), 1, 10);
        if (_runtime.IsConveyorActive)
            return Math.Clamp(Math.Max(1, _definition.Presentation?.SeedBankSlots ?? 0), 1, 10);
        var capacity = SeedChooserPolicy.EffectiveCapacity(_definition, _runtime.PacketUpgrades);
        var requested = Math.Max(1, _definition.Presentation?.SeedBankSlots ?? 0);
        return Math.Clamp(Math.Max(Math.Max(ActiveCardCount, capacity), requested), 1, 10);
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
        // v1.1.2: BattleCards is the single confirmed card source as soon as it exists, not
        // only in Phase.Battle. Survival repick rebuilds it at ConfirmChooser while the phase
        // is LawnLay; adventure builds it at StartBattle. Before that (the Let's Rock cutscene
        // LawnLay/ReadySetPlant) the confirmed ChooserSelected + Runtime.ChooserImitaterTargetId
        // are the same cards AddBattleCard will create: the Imitater card already carries its
        // chosen target and the target's cost (source SeedPacket::Draw mImitaterType).
        if (_runtime.BattleCards.Count > 0)
        {
            foreach (var card in _runtime.BattleCards)
            {
                result.Add(new CardHudState(card.SeedId, _runtime.GetCurrentPlantCost(card), card.CooldownTicks,
                    card.RechargeTicks, result.Count, card.ImitaterTargetId));
            }
            return result;
        }
        var chooserTarget = _runtime.ChooserImitaterTargetId;
        foreach (var card in ActiveCards())
        {
            var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, card.SeedId, StringComparison.Ordinal));
            var targetId = string.Empty;
            var targetPlant = default(PlantDef);
            if (string.Equals(card.SeedId, "IMITATER", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(chooserTarget))
            {
                targetPlant = _data.Plants.FirstOrDefault(p =>
                    string.Equals(p.Id, chooserTarget, StringComparison.OrdinalIgnoreCase) &&
                    p.SeedIndex >= 0 && p.SeedIndex < 40);
                if (targetPlant != null) targetId = targetPlant.Id;
            }
            // v1.3.0 v130-price-display: 1051 SeedPacket::Draw 618 always calls
            // mBoard->GetCurrentPlantCost(mPacketType, mImitaterType) - also before BattleCards
            // exists (chooser/LawnLay/ReadySetPlant bank preview). Use the runtime's 1051-shaped
            // string overload so the pre-battle card shows the same live current cost as the
            // charge (base live PlantDef.Cost, Imitater = copied target cost, +50 per living
            // upgrade plant in Survival Endless; Imitater packets never accelerate).
            var cost = _runtime.GetCurrentPlantCost(card.SeedId, targetId);
            // A real slot index (not the old -1 sentinel) keeps the cutscene packet style from
            // colliding with TutorialFlashCardSlot == -1 and losing SeedBankCutsceneDarken.
            result.Add(new CardHudState(card.SeedId, cost, 0, 0, result.Count, targetId));
        }
        return result;
    }

    private void DrawHud(CanvasItem canvas)
    {
        // r104: the ORIGINAL HUD widgets are anchored to the screen edges in widescreen.
        // Left group (seed bank, sun counter, cards, shovel, coin bank) is drawn shifted by -O;
        // right group (Menu, flag meter, Level label) by +O. At 4:3 O=0 -> identity.
        var hudOffset = new Vector2(WsOffsetX, 0f);
        var leftShift = new Vector2(-WsOffsetX, 0f);
        if (_runtime.Phase == LevelPhase.Intro)
        {
            // v1.0.21 Beghouled: original day cutscene shows the seed bank sliding down at
            // cutscene ticks 4000..4250 and moving right at 4750..6000 (CutScene::AnimateBoard
            // 1153-1174). The generic Intro HUD returns before the bank; draw it here for this mode.
            if (BeghouledActive)
            {
                canvas.DrawSetTransform(leftShift);
                DrawBeghouledIntroBank(canvas);
                canvas.DrawSetTransform(Vector2.Zero);
            }
            // r67: CutScene::StartLevelIntro sets mShowShovel=true for the adventure
            // Wall-nut Bowling entry, so the shovel bank is drawn at y=0 during the intro.
            if (IsShovelButtonVisible())
            {
                canvas.DrawSetTransform(leftShift);
                DrawShovelHud(canvas);
                canvas.DrawSetTransform(Vector2.Zero);
            }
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
        // r141 4-5: the seed bank (and its CHERRYBOMB packet/sun counter) is never visible:
        // mSunMoney stays 0 so Challenge::Update 1925-1935 never slides it down.
        // r165 Puzzle Vasebreaker: the fixed CHERRYBOMB bank slides in once a sun pot raises
        // sun > 0 (Challenge::Update 1925-1935). Adventure 4-5 has no sun pots: always hidden.
        var bankVisible = !cutscene && bankOffset > -86.5f && (!_runtime.ScaryPotterActive || _runtime.IsVasebreakerPuzzleMode);
        if (bankVisible)
            canvas.DrawSetTransform(leftShift);
        if (bankVisible && _runtime.SlotMachineActive)
        {
            DrawSlotMachineHud(canvas, bankOffset);
        }
        else if (bankVisible && _runtime.IsConveyorActive)
        {
            DrawConveyorBeltHud(canvas, bankOffset);
        }
        else if (bankVisible && _runtime.IZombieActive)
        {
            // v1.0.28: zombie seed bank (packet_0 + thumbnail + price + red sun flash).
            DrawIZombieHud(canvas, bankOffset);
        }
        else if (bankVisible && _runtime.BeghouledActive)
        {
            // v1.0.21: Beghouled's dynamic 4/5-packet bank, Beghouled prices and inactive style.
            DrawBeghouledHud(canvas, bankOffset);
        }
        else if (bankVisible)
        {
            var bankX = _runtime.SeedBankOffsetX;
            // v1.1.1: shared alpha=0 RGB edge-bleed (800x600 returns the original texture).
            var bank = TransparentEdgeBleed.Load(_assets.Texture("SeedBank.png"), "SeedBank.png", this);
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
            // r97/r111: every laid-out slot without a real packet draws the original pale
            // IMAGE_SEEDPACKETSILHOUETTE the chooser uses, at the same card geometry (bank
            // slide X/Y and capacity X table). r111 extends this from chooser boards to all
            // standard banks: locked/auto boards before the chooser opens show all slots too.
            // They stay decorative only: hover/click/tooltip/hotkey loops still range over
            // BattleCards.Count real cards, and the conveyor branch above is untouched.
            var emptySlotSilhouette = _assets.Texture("SeedPacketSilhouette.png");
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
                // R150: Imitater's displayed/affordability cost is the target dynamic cost
                // already stored on BattleCardState (source GetCost/mImitaterType).
                // v1.0.28 SeedPacket::Draw 618 GetCurrentPlantCost: Survival Endless upgrade
                // plants display the live base+50*CountPlantByType price (Imitater never).
                // v1.3.0 v130-price-display: CardHudState.Cost is _runtime.GetCurrentPlantCost(card)
                // (1051 SeedPacket::Draw 618 GetCurrentPlantCost: base live PlantDef.Cost + 50 per
                // living upgrade plant in Survival Endless; Imitater = target base, never
                // accelerated). Grayness/affordability below already uses this live value; now the
                // printed price comes from the same value via displayCostOverride (the renderer
                // used to fall back to the static PlantDef.Cost through FindCost).
                var liveCost = card.Cost;
                var selected = card.SelectIndex >= 0 && _runtime.SelectedCard == card.SelectIndex;
                // Source SeedPacket::Draw: while gameScene != PLAYING the packet grayness is
                // mSeedBank->mCutSceneDarken (255 -> 128 across the bank right-shift); battle
                // switches to normal selected/cooldown/affordability styling.
                var style = _runtime.Phase == LevelPhase.Battle
                    ? SeedPacketPresentation.BattleStyle(true, _runtime.SpendableSun, liveCost, selected,
                        card.Cooldown, card.Recharge, drawCost: true)
                    : SeedPacketPresentation.CutsceneStyle(_runtime.SeedBankCutsceneDarken, true);
                // B03 1051 SeedPacket.cpp 674-677: TUTORIAL_WHACK_A_ZOMBIE_PICK_SEED forces
                // aGrayness = GetFlashingColor(mMainCounter,75).mRed (55..255 triangle, period 75),
                // taking priority over unaffordable/cooldown grayness.
                if (_runtime.WhackTutorialPickSeed)
                    style = style with { Grayness = _runtime.WhackTutorialFlashGrayness };
                // v1.0.23 SeedPacket::Draw 0x488220 tutorial flash: 1-1 state 1 (timer -1,
                // peashooter packet) and 1-2 state 5 (sunflower packet) -> GetFlashingColor(75).
                if (card.SelectIndex == _runtime.TutorialFlashCardSlot)
                    style = style with { Grayness = _runtime.TutorialFlashGrayness };
                _packetRenderer.Draw(canvas, card.SeedId, art.Position, 1f, style, _fontPrice,
                    imitaterTargetId: card.ImitaterTargetId, displayCostOverride: liveCost);
            }

            if (_fontSun != null)
            {
                // R145: Big Sun doubles only produced sun values, never the initial wallet/display.
                // v1.1.3 v113-suncarry: 1051 Board::mSunMoney survives InitSurvivalStage/StartLevel,
                // so the survival repick pan-left/LawnLay/Ready bank must show the carried balance,
                // not startingSun. Unified with the chooser preview bank + battle HUD via one helper
                // (stage 0 / non-survival Intro/Chooser still shows the raw startingSun).
                var sun = _runtime.SeedBankDisplaySun;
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
        if (bankVisible)
            canvas.DrawSetTransform(Vector2.Zero);

        // r141 4-5: the shovel bank is a separate Board::DrawShovel widget at fixed (x,0),
        // independent from the hidden seed-bank slide.
        if (IsShovelButtonVisible())
        {
            canvas.DrawSetTransform(leftShift);
            DrawShovelHud(canvas);
            canvas.DrawSetTransform(Vector2.Zero);
        }

        // r66 Board::DrawUICoinBank: shown by Coin::Collect for 1000 ticks, fading at the end.
        if (!cutscene && _runtime.CoinBankFadeTicks > 0)
        {
            canvas.DrawSetTransform(leftShift);
            DrawCoinBankHud(canvas);
            canvas.DrawSetTransform(Vector2.Zero);
        }

        // Right anchors: top-right Menu stone button, bottom-right flag meter + Level label.
        canvas.DrawSetTransform(hudOffset);
        // v1.0.21 Beghouled: CutScene::StartLevelIntro 667 hides mMenuButton for the entire
        // cutscene and CutScene::Update 1425 restores it only at StartPlaying. The generic port
        // HUD already omits it during Intro; suppress it for the 1830-tick READY SET PLANT band too.
        // v1.0.27 C03/C08: CutScene::StartLevelIntro 667 and StartZombiesWon 1439 set
        // mMenuButton->mBtnNoDraw = true; it is restored only when the cutscene is over
        // (1425 / GameOverDialog ctor 469). The in-game MENU stone therefore exists only in
        // the live Battle phase: not in LawnLay/ReadySetPlant/Intro, not in house-entry, not
        // in Lost (the GameOver dialog adds its own MAIN_MENU button at 635,-10 at t=11000).
        if (!cutscene && _runtime.Phase == LevelPhase.Battle)
            DrawMenuButton(canvas);

        if (cutscene || _runtime.Phase != LevelPhase.Battle)
        {
            canvas.DrawSetTransform(Vector2.Zero);
            return;
        }

        DrawFlagMeter(canvas);
        var meter = IsFlagMeterVisible();
        var ui = _definition.Ui;
        var labelName = meter ? ui.LabelArtMeter : ui.LabelArt;
        var label = _assets.Texture(labelName);
        // Original Board::DrawLevel 6713-6719: Adventure draws [LEVEL] N-M, every Challenge
        // mode draws the localised gChallengeDefs.mChallengeName instead (never the internal id).
        string levelLabel;
        if (_runtime.IsSurvivalMode)
        {
            // Board::DrawLevel 6813-6832: survival/challenge draws the local challenge name,
            // appended with " - N completed flags" once at least one flag is completed.
            // v1.2.4: the flags>0 suffix rule is the shared pure LevelTitleLayout.FlagsTitle.
            levelLabel = LevelTitleLayout.FlagsTitle(
                _loc.Text(_runtime.SurvivalDefinition?.NameKey ?? string.Empty, _runtime.Definition.DisplayName),
                _runtime.SurvivalFlagsCompleted,
                _loc.Text("ONE_FLAG", "1 flag"),
                _loc.Text("COUNT_FLAGS", "{COUNT} flags"),
                _loc.Text("FLAGS_COMPLETED", "{FLAGS} completed"));
        }
        else if (_runtime.IsLastStandMode)
        {
            // Board::DrawLevel 6813-6832 also appends the completed-flags text for LAST_STAND.
            levelLabel = LevelTitleLayout.FlagsTitle(
                _loc.Text("LAST_STAND", _runtime.Definition.DisplayName),
                _runtime.LastStandFlagsCompleted,
                _loc.Text("ONE_FLAG", "1 flag"),
                _loc.Text("COUNT_FLAGS", "{COUNT} flags"),
                _loc.Text("FLAGS_COMPLETED", "{FLAGS} completed"));
        }
        else if (_runtime.IZombieActive)
        {
            // v1.0.28 Board::DrawLevel: I,Zombie draws gChallengeDefs.mChallengeName; ENDLESS
            // additionally shows the ENDLESS_STREAK template with mSurvivalStage (+1 while the
            // streak fade is on screen).
            var izName = _loc.Text(IZombieNameKey(_plan.Id), _runtime.Definition.DisplayName);
            // v1.2.4 (1051 Board.cpp 6823-6835): the ENDLESS_STREAK suffix is appended only while
            // aStreak = mSurvivalStage + (mNextSurvivalStageCounter>0 ? 1 : 0) is > 0 (the old
            // code always appended it, showing " - 0 streak" before the first win).
            levelLabel = _runtime.IsIZombieEndless
                ? LevelTitleLayout.EndlessTitle(izName, _runtime.IZombieStage, _runtime.IZombieNextStageCounter,
                    _loc.Text("ENDLESS_STREAK", "{STREAK} streak"))
                : izName;
        }
        else if (_runtime.IsMiniGameMode)
        {
            // v1.0.28 M23 / CN_V2 wording ruling: the in-level HUD name must equal the
            // Challenge menu CN_V2 name. cn_shared (图鉴加强) diverges for WALL_NUT_BOWLING:
            // CN_V2 = 坚果保龄球模式 (menu fixed by r165-mode-ui), cn_shared = 坚果保龄球.
            // ChallengeMenuStrings holds the CN_V2 name table for all 20 MiniGames.
            var miniNameKey = MiniGameCatalog.FindPlayable(_runtime.ChallengeModeId)?.NameKey ?? string.Empty;
            levelLabel = ChallengeMenuStrings.Get(miniNameKey, _loc.IsChinese,
                _loc.Text(miniNameKey, _runtime.Definition.DisplayName));
        }
        else if (_runtime.IsVasebreakerPuzzleMode)
        {
            // Original ChallengeScreen CHALLENGE_PAGE_PUZZLE names SCARY_POTTER_1..9/ENDLESS;
            // Board::DrawLevel draws the localised challenge name, never the internal level id.
            var vasebreakerName = _loc.Text(VasebreakerNameKey(_plan.Id), _plan.DisplayName);
            // v1.2.4 (1051 Board.cpp 6823-6835): Endless Scary Potter appends the same
            // ENDLESS_STREAK suffix as Endless I, Zombie, only while aStreak > 0.
            levelLabel = _runtime.IsVasebreakerEndless
                ? LevelTitleLayout.EndlessTitle(vasebreakerName, _runtime.ScaryPotterStage,
                    _runtime.ScaryPotterNextStageCounter, _loc.Text("ENDLESS_STREAK", "{STREAK} streak"))
                : vasebreakerName;
        }
        else
            levelLabel = _loc.LevelLabel(_plan.Id);
        // v1.2.4 (1051 Board.cpp 6841-6851): EVERY non-adventure title is DS_ALIGN_RIGHT at
        // aPosX=780, or 593 while the progress meter is visible. The old predicate only listed
        // MiniGame/Survival/LastStand, so I, Zombie and Scary Potter (Puzzle) titles were centred
        // (CN at 559/750, EN InkBounds) and long titles such as "... - 12 streak" ran under
        // the progress meter (FlagMeter at x>=600) or off-screen.
        var rightAlignedLabel = LevelTitleLayout.RightAligned(_runtime.IsAdventureMode);
        var labelGold = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        if (_loc.IsChinese)
        {
            // v1.1.8 v118-fonts: Board::DrawLevel uses FONT_HOUSEOFTERROR16 (source aPosX=780,
            // or 593 with the meter; aPosY=595; right-aligned; RGB 224,187,98). In CN_V2 that
            // face is gdi42 font3 (cn36) at 1/2 with cell_w advances (FONT_MAPPING.md §3,
            // already proven for the Slot Machine MessageWidget16 advice). The old cn24b×0.55
            // was the hint face (13px tall) and contradicted the CN_V2 capture bbox.
            if (_assets.Font("cn36") is { } cnLabelFont)
            {
                const float cnScale = 0.5f;
                var bounds = cnLabelFont.InkBounds(levelLabel, cnScale);
                if (rightAlignedLabel)
                {
                    // v1.2.4: shared LevelTitleLayout — right aligned at aPosX 593/780 by the gdi42
                    // cell advance + 3px overhang, CN baseline 590. With the meter the 2px outline
                    // ink ends at 596.5..598, strictly left of the FlagMeter frame at x=600.
                    var inkTopLeft = LevelTitleLayout.ChineseInkTopLeft(cnLabelFont, levelLabel, meter);
                    CnV2FontText.DrawWithOutline(canvas, cnLabelFont, levelLabel, inkTopLeft, cnScale,
                        labelGold, Colors.Black, 2);
                }
                else
                {
                    // Adventure HUD label art is centred at (559,586)/(750,586); keep that
                    // centre for the CN text fallback (same label box 572..600).
                    var center = meter ? new Vector2(559f, 586f) : new Vector2(750f, 586f);
                    var topLeft = center - new Vector2((bounds.Right - bounds.Left) * 0.5f,
                        (bounds.Bottom - bounds.Top) * 0.5f);
                    CnV2FontText.DrawWithOutline(canvas, cnLabelFont, levelLabel, topLeft, cnScale,
                        labelGold, Colors.Black, 2);
                }
            }
        }
        else if (label != null && !rightAlignedLabel)
        {
            // v1.2.4: the baked adventure label art is Adventure-only; every challenge mode
            // (incl. I, Zombie / Scary Potter, now right-aligned) draws the 1051
            // FONT_HOUSEOFTERROR16 text below, never the adventure label texture.
            canvas.DrawTextureRect(label, meter ? new Rect2(518, 572, 82, 28) : new Rect2(705, 572, 95, 28), false);
        }
        else
        {
            // v1.1.8: Board::DrawLevel FONT_HOUSEOFTERROR16. The old HintFont (BrianneTod32)
            // fallback was the wrong face; use the visible HouseofTerror16 fill page (same as
            // the Slot Machine advice). EN right-aligned text uses baseline 595 at x=593/780.
            var fallbackLabelFont = HouseOfTerror16FillFont() ?? _fontSmall ?? _fontHint;
            if (fallbackLabelFont != null)
            {
                if (rightAlignedLabel)
                {
                    // v1.2.4: shared LevelTitleLayout — DS_ALIGN_RIGHT by advance at aPosX 593/780,
                    // baseline 595 (1051 Board.cpp:6841-6851).
                    var penX = LevelTitleLayout.RightX(meter) - fallbackLabelFont.Measure(levelLabel, 1f);
                    DrawFontBaseline(canvas, fallbackLabelFont, levelLabel, penX, LevelTitleLayout.BaselineY, 1f, labelGold);
                }
                else
                {
                    var bounds = fallbackLabelFont.InkBounds(levelLabel, 1f);
                    var center = meter ? new Vector2(559f, 586f) : new Vector2(750f, 586f);
                    fallbackLabelFont.Draw(canvas, levelLabel,
                        new Vector2(center.X - (bounds.Right - bounds.Left) * 0.5f,
                            center.Y - (bounds.Bottom - bounds.Top) * 0.5f), 1f, labelGold);
                }
            }
        }

        canvas.DrawSetTransform(Vector2.Zero);
        // v1.0.2: mobile-only 植物显血 / 僵尸显血 / 切换流速 stone buttons on the SAME HudLayer
        // as the top-right Menu button (drawn just above the FPS/TPS readout, below the
        // overlay advice bands / tooltips / pause / dialogs). Non-Battle and cutscene states
        // already returned above; DrawMobileHudButtons also re-checks the OS and hotkey gate.
        DrawMobileHudButtons(canvas, leftShift);
        var hintBand = _definition.Presentation?.HintBand;
        if (hintBand != null && _fontHint != null &&
            !(hintBand.HideAfterFirstZombie && _runtime.AliveZombieCount > 0))
        {
            // r104: the original hint band spans the whole screen (text stays centered at 400).
            canvas.DrawRect(new Rect2(-WsOffsetX, hintBand.Y, ReferenceWidth + 2f * WsOffsetX, hintBand.Height), new Color(0f, 0f, 0f, 0.5f));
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
            _packetRenderer.Draw(canvas, card.CardId, art.Position, 1f, style, _fontPrice, clip,
                imitaterTargetId: card.ImitaterTargetId);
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

    private bool SunMoneyIsRed() => SunMoneyFlashOn(_runtime.OutOfMoneyCounter);

    private int HoveredCardSlot()
    {
        if (_runtime.Phase != LevelPhase.Battle || _runtime.SeedBankSlideOffsetY < -70f)
            return -1;
        // r104: the bank is drawn shifted by -O, so the pointer is converted into that HUD space.
        // v1.0.21: _demoPointer is the existing deterministic pointer hook (same as ShuffleTooltip
        // and cursor previews); real input leaves it null and uses the live mouse position.
        var mouse = WsLeftHud(_demoPointer ?? GetLocalMousePosition());
        if (!new Rect2(0, 0, ReferenceWidth + 2f * WsOffsetX, ReferenceHeight).HasPoint(mouse))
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
        // v1.0.27 C06: Board::UpdateToolTip 3225 hides the tooltip in SCENE_ZOMBIES_WON;
        // the bank is already hidden in the cutscene, so a hovered packet must not leave
        // its cream tooltip floating over the cutscene / GameOver dialog.
        if (_paused || _runtime.HouseEntryActive || _runtime.Phase != LevelPhase.Battle)
            return;
        if (_runtime.SlotMachineActive)
        {
            DrawSlotMachineTooltip(canvas);
            return;
        }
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
        // Board::UpdateToolTip 3400-3422: in Beghouled a packet's label is the mode-specific
        // upgrade/button description instead of the plant name. Board.cpp 3509-3518: an inactive
        // Beghouled packet shows BEGHOULED_NO_CRATERS (Crater) or BEGHOULED_SEED_ALREADY_PURCHASED.
        var name = _runtime.BeghouledActive
            ? _loc.Text(BeghouledTooltipKey(card.SeedId), BeghouledTooltipFallback(card.SeedId))
            : CardDisplayName(card.CardId);
        if (string.IsNullOrEmpty(name)) name = CardDisplayName(card.CardId);
        // v1.1.0 I07 (real 1051 capture im_level_tooltip_bank.png): the battle-bank Imitater
        // card uses Plant::GetNameString(IMITATER, target) = "<Imitater> <target>" as the
        // single PICO129/cn12 label (the reference box is 88x18 for Wall-nut: 6 CJK*cell_w 12
        // + space cell_w 6 = 78, +10; ink top = box y+3). It is not a bold title and carries
        // no description; the target description lives in the chooser tooltip.
        if (!_runtime.BeghouledActive && card.SeedId.Equals("IMITATER", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(card.ImitaterTargetId))
        {
            name = (CardDisplayName("IMITATER") + " " + CardDisplayName(card.ImitaterTargetId)).Trim();
            if (string.IsNullOrEmpty(name)) name = CardDisplayName(card.CardId);
        }
        string warning;
        if (_runtime.BeghouledActive && !_runtime.BeghouledCardActive(slot))
            warning = card.SeedId == "BEGHOULED_CRATER"
                ? _loc.Text("BEGHOULED_NO_CRATERS", "No craters to fill")
                : _loc.Text("BEGHOULED_SEED_ALREADY_PURCHASED", "Already purchased");
        else if (!card.FromConveyor && card.CooldownTicks > 0)
            warning = _loc.Text("WAITING_FOR_SEED", "Recharging...");
        else if (!card.FromConveyor && _runtime.SpendableSun < _runtime.GetCurrentPlantCost(card))
            warning = _loc.Text("NOT_ENOUGH_SUN", "Not enough sun!");
        else
            warning = string.Empty;

        // CN_V2 (Pico129 LayerSetAscent 12, gdi42 cell_w advances) must also drive normal
        // battle-card labels: real im_level_tooltip_bank.png shows the Imitater label at
        // 88x18 with glyph pitch 12/6 and ink top box.y+3. EN keeps its existing BMFont path.
        warning = warning.TrimEnd();
        var cnV2 = _loc.IsChinese;
        var bodyAscent = cnV2 ? CnV2TooltipBodyAscent : (float)ascent;
        float TextWidth(string value) => ChooserTooltipLayoutAdvance(font, value, cnV2, title: false);
        var maxWidth = Math.Max(TextWidth(name), TextWidth(warning));
        var wrapWidth = Math.Max(maxWidth - 30f, 100f);
        var lines = cnV2
            ? WrapTooltipLinesCnv2ForBattle(name, font, wrapWidth)
            : WrapTooltipLines(font, name, wrapWidth);
        foreach (var line in lines)
            maxWidth = Math.Max(maxWidth, TextWidth(line));

        var width = maxWidth + 10f;
        var height = 6f;
        if (warning.Length > 0)
            height += (cnV2 ? CnV2TooltipTitleAscent : ascent) + 2f;
        height += lines.Count * bodyAscent + lines.Count * 2f - 2f;

        var art = CardArtRect(slot);
        // Board tooltip anchor uses C++ integer division; EN 800 reference also follows it.
        var x = Mathf.Clamp(art.Position.X + MathF.Truncate((SeedPacketWidth - width) * 0.5f), 0f,
            Mathf.Max(0f, ReferenceWidth - width));
        var y = Mathf.Clamp(art.End.Y, 0f, Mathf.Max(0f, ReferenceHeight - height));
        var rect = new Rect2(x, y, width, height);
        canvas.DrawRect(rect, new Color(1f, 1f, 200 / 255f));
        // ToolTipWidget::Draw outer 1px black ring on the layout rect boundary (CN_V2
        // reference: yellow starts x+1/y+1); explicit strips avoid Godot AA halo.
        canvas.DrawRect(new Rect2(x, y, width, 1f), Colors.Black);
        canvas.DrawRect(new Rect2(x, y + height - 1f, width, 1f), Colors.Black);
        canvas.DrawRect(new Rect2(x, y, 1f, height), Colors.Black);
        canvas.DrawRect(new Rect2(x + width - 1f, y, 1f, height), Colors.Black);

        var penY = y + 1f;
        if (warning.Length > 0)
        {
            if (cnV2)
                DrawChooserTooltipLineCnV2(canvas, font, warning, x, width, penY + bodyAscent, false,
                    new Color(1f, 0f, 0f));
            else
                DrawTooltipLine(canvas, font, warning, x, width, penY, ascent + 2f, new Color(1f, 0f, 0f));
            penY += bodyAscent + 2f;
        }
        foreach (var line in lines)
        {
            if (cnV2)
                DrawChooserTooltipLineCnV2(canvas, font, line, x, width, penY + bodyAscent, false);
            else
                DrawTooltipLine(canvas, font, line, x, width, penY, ascent + 2f, Colors.Black);
            penY += bodyAscent + 2f;
        }
    }

    /// <summary>CN_V2 ToolTipWidget::GetLines for a battle seed-packet label: only spaces/
    /// newlines break, using cell_w advances (the same rule already verified for the CN
    /// seed-chooser tooltips in SeedChooserLayout.WrapTooltipLinesCnv2).</summary>
    private static List<string> WrapTooltipLinesCnv2ForBattle(string text, MenuFont font, float wrapWidth)
    {
        return SeedChooserLayout.WrapTooltipLinesCnv2(text, wrapWidth,
            ch => ChooserTooltipLayoutAdvance(font, ch.ToString(), cnV2: true, title: false));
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
        // r104: this layer is drawn in the left-anchored HUD space (shift -O).
        var pointer = WsLeftHud(_demoPointer ?? (GetLocalMousePosition() - _tooltipLayer.Position));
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
        // ToolTipWidget::Draw outer 1px black ring on the layout rect boundary (CN_V2
        // reference: yellow starts x+1/y+1); explicit strips avoid Godot AA halo.
        canvas.DrawRect(new Rect2(x, y, width, 1f), Colors.Black);
        canvas.DrawRect(new Rect2(x, y + height - 1f, width, 1f), Colors.Black);
        canvas.DrawRect(new Rect2(x, y, 1f, height), Colors.Black);
        canvas.DrawRect(new Rect2(x + width - 1f, y, 1f, height), Colors.Black);
        DrawTooltipLine(canvas, font, text, x, width, y + 1f, ascent + 2f, Colors.Black);
    }

    private static bool IsClosingWrapPunctuation(char c) =>
        c is '，' or '。' or '！' or '？' or '；' or '：' or '、' or '）' or '］' or '｝' or '〉' or '》' or '」' or '』' or '】' or '〕' or '〗' or '〙' or '〛' or '”' or '’' or '…' or '～' or
            ',' or '.' or '!' or '?' or ';' or ':' or ')' or ']' or '}';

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
                        // Match PvzpDrawStringWrappedHelper: closing punctuation never starts a
                        // new line. If it overflows, carry the preceding character with it
                        // (the original would break at the previous auto-break point).
                        if (IsClosingWrapPunctuation(character) && line.Length > 1)
                        {
                            var carry = line[^1];
                            result.Add(line[..^1]);
                            line = carry.ToString() + character;
                        }
                        else
                        {
                            result.Add(line);
                            line = character.ToString();
                        }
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
        // r104: right-anchored HUD space (draw transform +O).
        var pointer = WsRightHud(_demoPointer ?? (GetLocalMousePosition() - _hudLayer.Position));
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
        if (_runtime.BeghouledActive)
        {
            // Board::DrawProgressMeter 6621-6625: "score/75 MATCHES", then return (no flags/head).
            DrawBeghouledMatchLabel(canvas);
            return;
        }
        if (_runtime.IZombieActive)
        {
            // v1.1.0 Board::DrawProgressMeter 6720-6724: StrFormat("%d / %d %s",
            // mChallengeScore, 5, [PROGRESS_METER_BRAINS]) DwarvenTodcraft12 gold at the
            // centered x=600+celWidth/2=679 baseline 589; 6758-6764 returns before flags/head.
            var izFont = _loc.IsChinese
                ? _assets.Font("cn12") ?? _fontSmall ?? _fontHint ?? _fontSun
                : _assets.Font("DwarvenTodcraft12") ?? _fontSmall ?? _fontHint ?? _fontSun;
            var izWord = _loc.Text("PROGRESS_METER_BRAINS", _loc.IsChinese ? "脑子" : "brains");
            // v1.3.0 v130-numeric-display: denominator = IZombieRules.BrainCount (the same
            // value that gates IZombieScoreBrain's award/unlock and progress width), not a literal.
            DrawFontBaselineCentered(canvas, izFont, IZombieProgressText(_runtime.IZombieScore, izWord), 679f, 589f, 1f,
                new Color(224f / 255f, 187f / 255f, 98f / 255f));
            return;
        }
        if (_runtime.SlotMachineActive)
        {
            // v1.0.28 M03: 1051 Board::DrawProgressMeter 6708-6713 draws
            // StrFormat("%d / %d %s", ClampInt(mSunMoney,0,2000), 2000, [PROGRESS_METER_SUN_SLOT_MACHINE])
            // in DwarvenTodcraft12 gold (224,187,98) at (679,589); 6758-6764 returns
            // before the zombie-head cel for Slot Machine. The old port drew the generic plaque,
            // flags and the zombie head, but no sun label at all.
            // v1.3.0 v130-numeric-display: clamp + denominator both read the runtime
            // LevelRuntime.SlotMachineWinningScore via SlotMachineProgressText (shared with
            // the win/almost-there/progress-width checks); no display-side 2000 literal.
            var sunWord = _loc.Text("SUN", _loc.IsChinese ? "阳光" : "SUN");
            var slotColor = new Color(224f / 255f, 187f / 255f, 98f / 255f);
            if (_loc.IsChinese && _assets.Font("cn13") is { } cnSlotFont)
            {
                // v1.1.3 v113: CN_V2 capture (CNV2_slot_bottom_zoom.png = 6x nearest crop of 800x600,
                // origin 520,566) shows `50/2000 太阳` (no spaces around '/') in gdi42 font4 = cn13 at
                // 1.0, cell_w=xadvance-1, baseline 589 -> ink x645..727, y578..589. Anchor 686 = the
                // captured ink centre (old cn12 `50 / 2000 太阳` at 679 was 120 px wide, ink 631..724).
                var label = SlotMachineProgressText(_runtime.Sun, sunWord, compactSlash: true);
                var measure = CnV2FontText.Measure(cnSlotFont, label, 1f);
                var bounds = cnSlotFont.InkBounds(label, 1f);
                var originX = SlotMachineProgressLocalCenterX(chinese: true) - measure * 0.5f;
                CnV2FontText.Draw(canvas, cnSlotFont, label,
                    new Vector2(originX + bounds.Left, 589f + bounds.Top), 1f, slotColor);
            }
            else
            {
                var slotFont = _loc.IsChinese
                    ? _assets.Font("cn12") ?? _fontSmall ?? _fontHint ?? _fontSun
                    : _assets.Font("DwarvenTodcraft12") ?? _fontSmall ?? _fontHint ?? _fontSun;
                DrawFontBaselineCentered(canvas, slotFont, SlotMachineProgressText(_runtime.Sun, sunWord, compactSlash: false),
                    SlotMachineProgressLocalCenterX(_loc.IsChinese), 589f, 1f, slotColor);
            }
        }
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
        // DrawProgressMeter 6665-6670: final Boss levels return after frame + plaque; no
        // zombie-head / flag cels are drawn. The green fill above is the Boss health bar.
        if (parts != null && !_runtime.IsBossLevelActive && !_runtime.SlotMachineActive)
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

    /// <summary>v1.3.0 v130-numeric-display: I,Zombie progress label "score / BrainCount word".
    /// BrainCount is the same constant used by IZombieScoreBrain (progress width, award/unlock
    /// gate) — no display-side literal 5.</summary>
    internal static string IZombieProgressText(int score, string brainsWord) =>
        $"{score} / {IZombieRules.BrainCount} {brainsWord}";

    private bool IsFlagMeterVisible() => _runtime.ProgressMeterVisible;

    // r21 removed CardPacket(): it returned the baked packet_<seed>_cn.png override /
    // packet_<seed>.png fallback. Every packet now goes through _packetRenderer.
    private string PlantCost(string seedId) =>
        _packetRenderer.FindCost(seedId)?.ToString(CultureInfo.InvariantCulture) ?? "?";

    private void DrawOverlay(CanvasItem canvas)
    {
        DrawDaveAdvice(canvas);
        // r118: Board::DisplayAdvice plain MessageWidget (water planting hints).
        DrawBoardAdvice(canvas);
        // v1.0.23: original 1-1/1-2 TutorialArrowShow particle (persists independently of advice).
        DrawTutorialArrow(canvas);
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
        DrawLastStandOnslaughtButton(canvas);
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

    /// <summary>Board::DrawFadeOut fill. R156 user: EVERY level award drop (including the
    /// 4-9 paper note and all other note rewards) fades the board to WHITE / brighten; the old
    /// Reward.Fade="black" branch made note pickups fade to black. The data field remains as
    /// historical provenance, but it no longer changes the fade colour for any award.</summary>
    private Color LevelAwardFadeColor(float alpha) => new Color(1f, 1f, 1f, alpha);

    private static string AwardTitleFor(LevelLocalization loc, LevelRewardDefinition? reward = null)
    {
        var key = reward?.EffectiveAwardTitleKey ?? "NEW_PLANT";
        var fallback = key switch
        {
            "GOT_TROPHY" => loc.IsChinese ? "你得到了一座奖杯！" : "YOU GOT A TROPHY!",
            "FOUND_NOTE" => loc.IsChinese ? "你发现了张便签：" : "YOU FOUND A NOTE!",
            "GOT_SHOVEL" => loc.IsChinese ? "你得到一把铁铲！" : "You got the shovel!",
            "FOUND_SUBURBAN_ALMANAC" => loc.IsChinese ? "你发现了张郊区图鉴！" : "You found a suburban almanac!",
            "FOUND_KEYS" => loc.IsChinese ? "你发现了疯狂戴夫的车钥匙！" : "You found Crazy Dave's car key!",
            "FOUND_TACO" => loc.IsChinese ? "你发现了一个玉米卷！" : "You found a taco!",
            "FOUND_WATERING_CAN" => loc.IsChinese ? "你发现了个水罐！" : "You found a Watering Can!",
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
                "CONTINUE_BUTTON" => loc.IsChinese ? "继续" : "Continue",
                "MAIN_MENU_BUTTON" or "AWARD_MAIN_MENU_BUTTON" => loc.IsChinese ? "主菜单" : "MAIN MENU",
                _ => key,
            };
            return loc.Text(key, fallback);
        }
        return loc.Text("NEXT_LEVEL_BUTTON", loc.IsChinese ? "下一关！" : "NEXT LEVEL!");
    }

    /// <summary>v1.0.18 1051 AwardScreen.cpp 133-138: on an adventure AwardScreen with aLevel==1
    /// (the 5-10 first-clear silver trophy page after Level was reset to 1) the primary label is
    /// [CONTINUE_BUTTON] and the menu button is hidden; all other pages fall back to the data
    /// label / NEXT_LEVEL_BUTTON. Replay credits-note uses its own ROLL_CREDITS branch earlier.</summary>
    private string AwardPrimaryLabelForDisplay(LevelRewardDefinition? reward) =>
        AwardPrimaryLabelFor(_loc, reward, _runtime?.IsAdventureMode, _awardSavedLevel);

    /// <summary>v1.0.28 V128-40, 1051 AwardScreen.cpp 97-145 constructor order: credits/help
    /// special pages first, then non-adventure modes always use [MAIN_MENU_BUTTON] (the
    /// primary returns to the mode page through the existing award routes), and ONLY adventure
    /// pages reach the aLevel==1 CONTINUE / data-label / NEXT_LEVEL branches. P-SP-1..9 first
    /// clears are non-adventure trophy awards, so their old NEXT_LEVEL label was wrong.</summary>
    internal static string AwardPrimaryLabelFor(LevelLocalization loc, LevelRewardDefinition? reward,
        bool? isAdventureMode, int savedLevel)
    {
        if (isAdventureMode == false)
            return loc.Text("MAIN_MENU_BUTTON", loc.IsChinese ? "主菜单" : "MAIN MENU");
        if (isAdventureMode == true &&
            string.IsNullOrEmpty(reward?.EffectiveAwardButtonLabelKey) && savedLevel == 1)
            return loc.Text("CONTINUE_BUTTON", loc.IsChinese ? "继续" : "Continue");
        return AwardNextLevelLabelFor(loc, reward);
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
    /// r116 3-4: a level whose JSON has no reward block completes through
    /// CompleteLevel() without any award drop/unlock (Definition.Reward is null). The
    /// runtime Phase.Won layers still exist so the completion save and the NEXT LEVEL
    /// route keep their usual path, but there is no award to show: draw the neutral
    /// completion page (backdrop + completion title + NEXT LEVEL button) with NO seed
    /// packet, plant name, tooltip or unlock. Never fabricate a reward for the UI.
    /// </summary>
    private void DrawAwardNoRewardScreen(CanvasItem canvas)
    {
        // Plain level-complete panel: no seed-packet frame, no plant name/tooltip and no
        // unlock, because there is no Reward data for this completion at all.
        canvas.DrawRect(WsSpan(), new Color(0.16f, 0.23f, 0.16f));
        var panel = new Rect2(150f, 190f, 500f, 180f);
        canvas.DrawRect(panel, new Color(0.10f, 0.15f, 0.10f));
        canvas.DrawRect(panel, new Color(0.67f, 0.53f, 0.28f), false, 4f);
        // v1.1.8 v118-fonts: AwardScreen title is FONT_DWARVENTODCRAFT24 in 1051; the CN face
        // is cn24b x 24/26 (FONT_MAPPING.md §3). The old cn36 was 1.5x too large.
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn24b") ?? _loc.HintFont ?? _fontHint
            : _assets.Font("DwarvenTodcraft24") ?? _fontHint;
        DrawFontBaselineCentered(canvas, titleFont, _loc.IsChinese ? "关卡完成！" : "LEVEL COMPLETE!", 400f, 300f,
            _loc.IsChinese ? 1.35f * (24f / 26f) : 1.35f, AwardGold);
        DrawAwardPrimaryButton(canvas, null);
        DrawAwardMenuButton(canvas);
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
        var reward = _runtime.AwardScreenReward;
        if (reward is null)
        {
            DrawAwardNoRewardScreen(canvas);
            return;
        }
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
        {
            // r107: the original 800x600 AwardScreen_Back.jpg is widened to the real 16:9
            // visible span by its content-aligned horizontal slices (no wide-patch bitmap, no
            // blur sides). Title/seed packet/text/buttons keep their original 800x600 coords at
            // the centre of the screen. 4:3 (or unavailable slices) draws the original 1:1.
            if (!DrawAwardWideBackdrop(canvas, back))
                canvas.DrawTextureRect(back, new Rect2(0, 0, ReferenceWidth, ReferenceHeight), false, Colors.White);
        }
        else
            canvas.DrawRect(WsSpan(), new Color(0.62f, 0.42f, 0.25f));

        var kind = reward?.EffectiveKind ?? "seed";
        var seedId = AwardSeedId;
        // Title: DwarvenTodcraft24 @ baseline (400,58), gold 213,159,43. v1.1.8 v118-fonts:
        // 1051 AwardScreen.cpp uses FONT_DWARVENTODCRAFT24 -> CN cn24b x 24/26 (not cn36).
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn24b") ?? _loc.HintFont ?? _fontHint
            : _assets.Font("DwarvenTodcraft24") ?? _fontHint;
        DrawFontBaselineCentered(canvas, titleFont, AwardTitleFor(_loc, reward), 400f, 58f,
            _loc.IsChinese ? 24f / 26f : 1f, AwardGold);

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
                // v1.1.2: the canonical base + 2x price come from the shared resolver/renderer
                // (drawArt=false); the live animated plant pose stays the separate child layer.
                // Geometry/price origin are unchanged (SeedPacketLayout.CostOriginX/BaselineY).
                _packetRenderer.Draw(canvas, seedId, AwardPacketRect.Position, 2f,
                    SeedPacketStyle.Normal, _fontPrice,
                    acceleratedPricePlus: _runtime.PacketUsesAcceleratedPricing(seedId), drawArt: false);
            }
            else
            {
                DrawAwardPacketFallback(canvas, seedId);
            }
        }
        else if (kind == "trophy" && IsMiniGameDefinition)
        {
            // v1.0.28 V128-37/38/39 + 1051 AwardScreen.cpp:240-256: the non-adventure GOT_TROPHY
            // page draws DrawBottom(GOT_TROPHY, TROPHY, msg) using DwarvenTodcraft18Yellow name at
            // baseline 326, then IMAGE_TROPHY_HI_RES (166x136) at (400-w/2, 137) original size.
            // The old legacy branch omitted the TROPHY line, enlarged the icon via DrawAwardIcon
            // (200x164 centred at 400,199 = 1.205x) and ignored the >17 description rule.
            var nameFont = _loc.IsChinese
                ? _assets.Font("cn19") ?? _assets.Font("cn24b") ?? _fontSmall
                : _assets.Font("DwarvenTodcraft18Yellow") ?? _fontSmall;
            DrawFontBaselineCentered(canvas, nameFont, AwardItemNameFor(_loc, reward!), 400f, 326f, 1f, Colors.White);
            DrawAwardDescriptionBlock(canvas, descFont, AwardItemDescriptionFor(_loc, reward!));
            var trophyHi = _assets.TextureLocalized("trophy_hi_res.png") ?? _assets.Texture("trophy_hi_res.png");
            if (trophyHi != null)
                canvas.DrawTextureRect(trophyHi,
                    new Rect2(400f - trophyHi.GetWidth() * 0.5f, 137f, trophyHi.GetWidth(), trophyHi.GetHeight()),
                    false, Colors.White);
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
            var genericDescription = reward is null ? string.Empty : (!string.IsNullOrWhiteSpace(reward.EffectiveAwardDescriptionKey)
                ? _loc.Text(reward.EffectiveAwardDescriptionKey, reward.Text)
                : reward.Text);
            if (!string.IsNullOrWhiteSpace(genericDescription))
                DrawAwardDescriptionBlock(canvas, descFont, genericDescription);
        }

        DrawAwardPrimaryButton(canvas, reward);
        DrawAwardMenuButton(canvas);
    }

    /// <summary>Primary GameButton rectangle: base (324,500,156,42) plus Reward.AwardButtonOffsetY
    /// (paper note ctor does mStartButton->mY += 20). Hit-testing, hover glow and drawing share this.</summary>
    private static Rect2 AwardPrimaryRectFor(LevelRewardDefinition? reward)
    {
        if (IsAwardCreditsReward(reward))
            return AwardCreditsButtonRect; // AwardScreen.cpp 103-120: credits PlayButton (325,505,190,73).
        var offsetY = reward?.EffectiveAwardButtonOffsetY ?? 0f;
        return new Rect2(AwardPrimaryRect.Position.X, AwardPrimaryRect.Position.Y + offsetY,
            AwardPrimaryRect.Size.X, AwardPrimaryRect.Size.Y);
    }

    /// <summary>Draws the shared primary button (SeedChooser_Button.png + NEXT_LEVEL label) at its Reward-driven rect.</summary>
    private void DrawAwardPrimaryButton(CanvasItem canvas, LevelRewardDefinition? reward)
    {
        var rect = AwardPrimaryRectFor(reward);
        if (IsAwardCreditsReward(reward))
        {
            DrawAwardCreditsPrimaryButton(canvas, rect);
            return;
        }
        // Primary GameButton: normal SeedChooser_Button.png at (324,500,156,42) (+20 y for paper note);
        // label DwarvenTodcraft15 -> CN cn13 (FONT_MAPPING.md §3) in gold; baseline y+27.
        var button = _assets.Texture("SeedChooser_Button.png");
        if (button != null)
            canvas.DrawTextureRect(button, rect, false, Colors.White);
        else
            canvas.DrawRect(rect, new Color(0.45f, 0.32f, 0.13f));
        var labelFont = _loc.IsChinese
            ? _assets.Font("cn13") ?? _assets.Font("cn19") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        DrawFontBaselineCentered(canvas, labelFont, AwardPrimaryLabelForDisplay(reward),
            rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + 27f, 1f, AwardGold);
    }

    /// <summary>R162 AwardScreen::mMenuButton (AwardScreen.cpp 162-177): the 111x26 Button2 at
    /// (677,16), label AWARD_MAIN_MENU_BUTTON, BrianneTod12/cn12, over image = the glow variant
    /// SeedChooser_Button2_Glow (same shared Button2 painter as the chooser small buttons).
    /// Hidden via AwardMainMenuVisible for early/edge pages, exactly like source mBtnNoDraw.</summary>
    private void DrawAwardMenuButton(CanvasItem canvas)
    {
        if (!AwardMainMenuVisible)
            return;
        var label = (_loc.Text("AWARD_MAIN_MENU_BUTTON", _loc.IsChinese ? "主菜单" : "MAIN MENU") ?? string.Empty).Trim();
        if (label.Length == 0)
            label = _loc.IsChinese ? "主菜单" : "MAIN MENU";
        var hover = AwardMenuRect.HasPoint(GetLocalMousePosition());
        DrawChooserSmallButton(canvas, AwardMenuRect, label, true, hover, false);
    }

    /// <summary>Paper-note AwardScreen::Draw branch. Reads only Reward note fields so any level JSON can use it.</summary>
    private void DrawAwardNoteScreen(CanvasItem canvas, LevelRewardDefinition reward)
    {
        var isCredits = IsAwardCreditsReward(reward);
        var background = _assets.TextureLocalized(reward.EffectiveNoteBackgroundTexture);
        if (background != null)
            canvas.DrawTextureRect(background,
                new Rect2(reward.EffectiveNoteBackgroundX, reward.EffectiveNoteBackgroundY,
                    reward.EffectiveNoteBackgroundWidth, reward.EffectiveNoteBackgroundHeight),
                false, isCredits ? AwardCreditsBackdropTint : Colors.White);
        else
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.05f, 0.07f, 0.05f));

        // AwardScreen.cpp 216-217: credits-only Color(0,0,0,64) FillRect(0,525,800,600),
        // after the tinted background and before the note paper/ink.
        if (isCredits)
            canvas.DrawRect(AwardCreditsShadeSpan(WsOffsetX), AwardCreditsShadeColor);

        var paper = _assets.TextureLocalized(reward.EffectiveNotePaperTexture);
        if (paper != null)
            canvas.DrawTextureRect(paper,
                new Rect2(reward.EffectiveNotePaperX, reward.EffectiveNotePaperY, paper.GetWidth(), paper.GetHeight()),
                false, Colors.White);

        var ink = _assets.TextureLocalized(reward.EffectiveNoteTextTexture);
        if (ink != null)
        {
            // v1.0.25: the credits sheets are opaque white-on-black mattes. Ordinary
            // ZombieNote1..4/FinalNote alpha-ink textures bypass this conversion untouched.
            var drawInk = ink;
            if (isCredits)
            {
                drawInk = AwardCreditsInkFor(ink, out var inkConverted);
                if (!_awardCreditsInkLogged)
                {
                    _awardCreditsInkLogged = true;
                    GD.Print($"LEVEL award credits ink mode={(inkConverted ? "matte->alpha" : "alpha")} " +
                             $"size={ink.GetWidth()}x{ink.GetHeight()} chinese={_loc.IsChinese} src={reward.EffectiveNoteTextTexture}");
                }
            }
            canvas.DrawTextureRect(drawInk,
                isCredits
                    ? AwardCreditsInkRect // AwardScreen.cpp 219: DrawImage(...,149,103,475,325).
                    : new Rect2(reward.EffectiveNoteTextX, reward.EffectiveNoteTextY, ink.GetWidth(), ink.GetHeight()),
                false, Colors.White);
        }
        else
            DrawAwardNoteBodyText(canvas, reward, paper);

        // Local AwardScreen::Draw note branches: PvzpDrawString("[FOUND_NOTE]", 400, 70,
        // FONT_DWARVENTODCRAFT24, Color(255,200,0)); no DrawBottom name/description lines.
        // v1.1.8 v118-fonts: FOUND_NOTE title uses FONT_DWARVENTODCRAFT24 -> CN cn24b x 24/26.
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn24b") ?? _loc.HintFont ?? _fontHint
            : _assets.Font("DwarvenTodcraft24") ?? _fontHint;
        if (!string.Equals(reward.NoteId, "credits", StringComparison.OrdinalIgnoreCase))
            DrawFontBaselineCentered(canvas, titleFont, AwardTitleFor(_loc, reward), 400f, 70f,
                _loc.IsChinese ? 24f / 26f : 1f, AwardNoteTitleGold);
        DrawAwardPrimaryButton(canvas, reward);
        DrawAwardMenuButton(canvas);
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
        var textureWidth = Math.Max(1, texture.GetWidth());
        var textureHeight = Math.Max(1, texture.GetHeight());
        // Original TodDrawImageCelCenterScaledF(image, x, y, celCol, scaleX, scaleY) crops one
        // vertical column (cel) before scaling. IMAGE_SUNFLOWER_TROPHY is a 2-column strip:
        // cel0 = silver, cel1 = gold. Only draw a region when a multi-cel strip is declared.
        var celCount = reward.AwardArtCelCount is > 1 ? reward.AwardArtCelCount.Value : 1;
        var celWidth = Math.Max(1, textureWidth / celCount);
        var cel = Math.Clamp(reward.AwardArtCel, 0, celCount - 1);
        var source = new Rect2(cel * celWidth, 0f, celWidth, textureHeight);
        var scale = reward.EffectiveAwardArtScale;
        var size = source.Size * scale;
        var x = reward.AwardArtX ?? (ReferenceWidth - size.X) * 0.5f;
        var y = reward.EffectiveAwardArtY;
        var destination = new Rect2(x, y, size.X, size.Y);
        if (celCount > 1)
            canvas.DrawTextureRectRegion(texture, destination, source, Colors.White);
        else
            canvas.DrawTextureRect(texture, destination, false, Colors.White);
    }


    /// <summary>2x runtime composition fallback if the live actor/reanim pose is unavailable
    /// (r21: SeedPacket_Larger + cached first frame ×1.0 + Pico129 cost ×2; no baked CN packet).</summary>
    private void DrawAwardPacketFallback(CanvasItem canvas, string seedId)
    {
        _packetRenderer.Draw(canvas, seedId, AwardPacketRect.Position, 2f, SeedPacketStyle.Normal, _fontPrice,
            acceleratedPricePlus: _runtime.PacketUsesAcceleratedPricing(seedId));
    }

    /// <summary>GameButton hover overlay: normal image stays, additive Glow layered above.</summary>
    private void DrawAwardScreenGlow(CanvasItem canvas)
    {
        var rect = AwardPrimaryRectFor(_runtime.AwardScreenReward);
        // AwardScreen.cpp 107-110: the credits GameButton has mOverOverlayImage = nullptr.
        // Its only hover change is the label colour (white -> gold) in DrawAwardCreditsPrimaryButton.
        if (IsAwardCreditsReward(_runtime.AwardScreenReward))
            return;
        if (_runtime.Phase != LevelPhase.Won || _inLevelAlmanacOpen || IsAwardStoreOpen || !rect.HasPoint(GetLocalMousePosition()))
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
            canvas.DrawRect(WsFullView(), AwardScreenFadeFill(_runtime.AwardScreenReward, fade));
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
                case "selftest-mode-unlock":
                    _selfTest = true;
                    _selfTestModeUnlock = true;
                    break;
                case "selftest-coin":
                    _selfTest = true;
                    _selfTestCoin = true;
                    break;
                case "selftest-row-y":
                    _selfTest = true;
                    _selfTestRowY = true;
                    break;
                case "r166-present-demo":
                    _r166PresentDemo = true;
                    break;
                case "izombie-auto-dave":
                    _izombieAutoDave = true;
                    break;
                case "r167-advice-demo":
                    // R167 evidence probe only: same real drop as --r166-present-demo, then one
                    // real CollectCoinAt after the glow has been visible, and capture the screenshot
                    // at the first frame the original tall unlock advice is active.
                    _r167AdviceDemo = true;
                    _r166PresentDemo = true;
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
