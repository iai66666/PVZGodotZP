using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Startup;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// 1-0 原版固定泳池 diorama（GAMEMODE_INTRO），独立于 1-1 LevelScene。
/// 原版 CutScene::UpdateIntro：time==10 调 LoadIntroBoard 装载固定 28 植物/16 僵尸并预 Update 100 次；
/// R145: all 28 plants / 16 zombies now instantiate as real actors in exact original
/// CutScene::LoadIntroBoard call order/coordinates/rows (zero deferred). They are driven by
/// 100Hz Board::Update with AI enabled; time==13890 hands off to 1-1 (PreNewGame ADVENTURE).
/// 无 HUD/种子卡/阳光/种植物/放僵尸/重置/键盘或鼠标操作/自动 demo。
/// 视觉 presents/logo/board/pan/flash/fade 复用 StartupIntroOverlay 的绘制资源，但在 Initialize 后把其
/// IntroCutsceneData 恢复成 source-r16 的原版精确常量（5500/5900、5890-11890、10890-11890、13890），
/// 不使用参考录屏 remap 的 6000/12000/14100；actors 由本场景在其上按同一原版时间模拟。
/// </summary>
public partial class Intro10Scene : Control
{
    private const int ReferenceWidth = 800;
    private const int ReferenceHeight = 600;

    private Intro10Definition _data = null!;
    private LevelAssets _assets = null!;
    private ActorSceneBridge _bridge = null!;
    // R154 B: real 3-1 Pool runtime is the only actor/projectile/damage authority.
    private LevelRuntime _runtime = null!;
    private LevelAudioBridge _audio = null!;
    private TerrainKind _terrainKind = TerrainKind.Pool;
    private int _rows = 6;

    private Node2D _entityRoot = null!;
    private Node2D _entityLayer = null!;
    private LevelProjectileLayer _projectileLayer = null!;
    // R160 parity layers (same runtime state/level draw order as LevelScene).
    private LevelDrawLayer _poolWaterLayer = null!;
    private LevelDrawLayer _poolCausticLayer = null!;
    private ParticleStateLayer _poolSparklyLayer = null!;
    private ProjectileParticleLayer _plantingParticleLayer = null!;
    private ParticleStateLayer _poolPlantingParticleLayer = null!;
    private ParticleStateLayer _projectileTrailLayer = null!;
    private Node2D _punctuationLayer = null!;
    private PoolWaterEffect? _poolWaterEffect;
    private readonly Dictionary<int, SunSprite> _sunViews = new();
    private readonly Dictionary<int, CoinSprite> _coinViews = new();
    private readonly HashSet<int> _aliveViewIds = new();
    private readonly List<(long Order, Node2D View)> _punctuationOrder = new();
    private readonly Dictionary<int, IntroSplashVisual> _splashNodes = new();
    private readonly List<int> _splashDeadKeys = new();
    private Texture2D? _coinGlowTexture;
    private Texture2D? _coinSilverDollarTexture;
    private Texture2D? _coinGoldDollarTexture;
    private Texture2D? _coinAwardGlowTexture;
    private Texture2D? _coinBankTexture;
    private HealthOverlayStyle? _healthOverlayStyle;
    private bool _plantHealthDisplayEnabled;
    private bool _zombieHealthDisplayEnabled;
    private ProjectileParticleLayer[] _hitParticleRowLayers = Array.Empty<ProjectileParticleLayer>();
    private StartupAssets? _startupAssets;
    private StartupIntroOverlay? _cutsceneOverlay;
    private Texture2D? _peaTexture;

    private readonly SimClock _clock = new();
    // Board::Update counter (100 Hz), including the 100 pre-update ticks inside LoadIntroBoard.
    private int _boardTicks;
    // CutScene::mCutsceneTime units (10 per 100 Hz Update); 13890 at TimeIntro_End.
    private int _cutsceneTicks;
    private int _cutsceneTimeMs;
    // Real render-time seconds used to align actors with the overlay's original-constant pan (5890-11890ms).
    private double _presentationElapsed;
    private int _preUpdateTicksRun;
    private bool _boardLoaded;
    private bool _finished;
    private bool _boardVisibleLogged;
    private bool _panEndLogged;
    private int _shotsFired;
    private int _hits;
    private int _damageEvents;

    private bool _selfTest;
    // r111: explicit --max-fps only; otherwise keep the persisted PerformanceDisplay cap.
    private int? _maxFps;
    private string? _dataFile;
    private string _screenshotPath = string.Empty;
    private int _screenshotDelayFrames = 4;
    private bool _screenshotSaved;
    private bool _keepOpen;
    private ulong _frames;

    private int _selftestPasses;
    private int _selftestFailures;

    /// <summary>IActorSceneHost.Tick: Board::Update counter used by actor runtime timers.</summary>
    // Compatibility read-outs for old selftests/probes: every value comes from the real runtime.
    public int Tick => _runtime?.Tick ?? _boardTicks;
    public BoardLayout Layout => new(_terrainKind, _rows);
    public Mt19937 Rng => _runtime?.Rng ?? throw new InvalidOperationException("Intro10 real runtime not constructed yet");
    public LevelRuntime Runtime => _runtime;
    public bool IsFinished => _finished;
    public bool IsBoardLoaded => _boardLoaded;
    public int CutsceneTimeMs => _cutsceneTimeMs;
    public int BoardTicks => _boardTicks;
    public int PreUpdateTicksRun => _preUpdateTicksRun;
    public int ActiveActorCount => _bridge?.ActiveCount ?? 0;

    public override void _Ready()
    {
        Name = "Intro10Scene";
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        ParseArguments(OS.GetCmdlineUserArgs());
        if (_maxFps is int explicitMaxFps)
            Engine.MaxFps = explicitMaxFps;
        StartupFrameCapture.Parse();
        if (StartupFrameCapture.Enabled)
            StartupFrameCapture.PrepareWindow();

        // r104: centered 800x600 cutscene root that is NOT clipped in widescreen, so the real
        // 1400x600 pool board / street background and its diorama actors fill the visible span.
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);

        try
        {
            _data = Intro10Definition.Load(_dataFile);
        }
        catch (Exception exception)
        {
            GD.PrintErr("INTRO10 data load failed: " + exception.Message);
            GetTree().Quit(1);
            return;
        }

        _terrainKind = _data.TerrainKind;
        _rows = _data.Rows;
        _assets = new LevelAssets();
        _peaTexture = _assets.Texture("ProjectilePea.png");
        _bridge = new ActorSceneBridge(_assets);
        // R160 health bars: same style object construction and default-OFF switches as
        // LevelScene (A/S via the shared hotkey settings). Configure before Bridge.Initialize
        // so the row health layers are built with this style.
        _healthOverlayStyle = HealthOverlayStyle.Create(_assets.Menu,
            _assets.Localization.IsChinese ? StartupLanguage.SimplifiedChinese : StartupLanguage.English);
        _bridge.ConfigureHealthOverlay(_healthOverlayStyle, _plantHealthDisplayEnabled, _zombieHealthDisplayEnabled);
        EnsureLayers();
        // R154 B: construct the same real 3-1 pool runtime as LevelScene. Its public actor
        // bridge is the presentation bridge created by EnsureLayers; there is no private host,
        // projectile list, collision or damage path in this scene anymore.
        var gameData=GameDataLoader.LoadEmbedded();
        var poolDefinition=LevelLoader.Load().Find("3-1") ?? throw new InvalidOperationException("R154 Intro10 requires real level3-1 definition");
        var poolPlan=LevelInterpreter.Interpret(poolDefinition,gameData);
        _audio=new LevelAudioBridge(this);
        // R158 user: original 1-0 has NO plant/zombie/planting/impact SFX. The R156 change to
        // deferStartupAudio:false let the real LevelRuntime start its chooseyourseeds preview
        // music at construction and exposed live battle cues (shoot/hit/etc). Keep the whole
        // LevelAudioBridge silent: no preview/chooser music, no combat cues; overlay music and
        // its original timeline still play directly through AudioDirector.
        _runtime=new LevelRuntime(gameData,poolDefinition,poolPlan,_assets,_audio,_bridge,_entityLayer,
            seed:0x1A10u,deferStartupAudio:true,poolCleanerOwned:true);

        if (_selfTest)
        {
            // R15-D01 selftest must inspect the real StartupIntroOverlay foreground children
            // (their z participates in the cutscene ordering check), not null placeholders.
            StartCutsceneOverlay();
            RunSelfTest();
            return;
        }

        GD.Print($"INTRO10 ready mode=fixed-diorama-full id={_data.Id} schema={_data.SchemaVersion} terrain={_terrainKind} rows={_rows} " +
                 $"nativePlants={_data.NativePlantCount} nativeZombies={_data.NativeZombieCount} activePlants={_data.Plants.Count} activeZombies={_data.Zombies.Count} " +
                 $"deferredPlants={_data.Deferred.Plants.Count} deferredZombies={_data.Deferred.Zombies.Count} fullNative=true " +
                 $"loadMs={_data.Intro.BoardLoadMs} preUpdateTicks={_data.Intro.PreUpdateTicks} panStartMs={_data.Intro.PanStartMs} panEndMs={_data.Intro.PanEndMs} " +
                 $"boardVisibleMs={_data.Intro.BoardVisibleMs} fadeOutStartMs={_data.Intro.FadeOutStartMs} endMs={_data.Intro.EndMs} next={_data.NextLevel} fps={_maxFps?.ToString() ?? Engine.MaxFps.ToString()}");
        StartCutsceneOverlay();
    }

    public override void _Draw()
    {
        // R160: the overlay now sits at Stage z(-20), so its board/black backdrop is below the
        // board layers. Do not paint this Control's z0 black rect while the overlay is alive
        // (it would cover the lowered overlay and its pool/board art). The overlay's own _Draw
        // paints the black full-span backdrop in every phase; after it is released, this rect
        // remains the final hand-off black.
        if (_cutsceneOverlay != null && GodotObject.IsInstanceValid(_cutsceneOverlay) && _cutsceneOverlay.Visible)
            return;
        DrawRect(WidescreenLayout.VisibleSpanInContent(this), Colors.Black);
    }

    private void EnsureLayers()
    {
        _entityRoot = new Node2D { Name = "EntityRoot", ZIndex = LevelLayerZ.EntityRoot, Visible = false };
        AddChild(_entityRoot);
        _entityLayer = new Node2D { Name = "EntityLayer" };
        _entityRoot.AddChild(_entityLayer);

        // R160 pool effect: LevelScene draws PoolWaterEffect base+shading (in Stage z) and the
        // repeat-sampled caustic layer at PoolCaustic z. Intro10's board background is the
        // cutscene overlay at Stage(-20), so the two water passes sit one step above it
        // (effective -19/-18), still below every board row slot (lowest -4). They are children
        // of EntityRoot so they inherit the board pan and the board-window visibility.
        _poolWaterLayer = new LevelDrawLayer
        {
            Name = "PoolWaterLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            ZIndex = LevelLayerZ.Stage + 1 - LevelLayerZ.EntityRoot,
            DrawAction = DrawIntroPoolWater,
        };
        _poolWaterLayer.TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled;
        _entityRoot.AddChild(_poolWaterLayer);
        _poolCausticLayer = new LevelDrawLayer
        {
            Name = "PoolCausticLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            ZIndex = LevelLayerZ.PoolCaustic + 1 - LevelLayerZ.EntityRoot,
            DrawAction = DrawIntroPoolCaustic,
        };
        _poolCausticLayer.TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled;
        _entityRoot.AddChild(_poolCausticLayer);
        // Board::Update 5804: the perpetual pool sparkle belongs to the pool stage; LevelScene
        // draws it at EntityRoot-relative -3 (source GROUND row2 offset0). Runtime now spawns
        // it in StepIntro10Diorama every time the previous one dies.
        _poolSparklyLayer = new ParticleStateLayer
        {
            Name = "PoolSparklyParticles",
            ZIndex = -3,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.PoolSparklyParticles,
        };
        _entityRoot.AddChild(_poolSparklyLayer);

        // R160: same projectile layering/size/position as LevelScene. The controller keeps the
        // legacy name/Z44/Texture/Source/Visuals contract and forwards them to one drawing
        // child per board row. All children share the R145 global plant-projectile z (rel579,
        // effective584 > every actor, < plant health588), and each only draws its own Row
        // (out-of-band rows are not drawn). The old single layer painted all rows at rel550.
        _projectileLayer = new LevelProjectileLayer
        {
            Name = "ProjectileLayer",
            ZIndex = ProjectileRowLayerRules.LegacyGlobalZ,
            Source = () => _runtime.Projectiles,
            Texture = _peaTexture,
        };
        _entityRoot.AddChild(_projectileLayer);
        _projectileLayer.EnableRowLayers(BoardGeometry.MaxRows);
        // R160: same per-definition resolver as LevelScene — PEA/SNOW_PEA/CABBAGE/BASKETBALL
        // and other projectile Image/Tint fields, not the single pea fallback texture.
        _projectileLayer.Visuals = new ProjectileVisualCatalog(
            ActorCatalog.LoadEmbedded(), _assets.Texture, _peaTexture);
        // R160: the bridge-installed GroundShadowLayer (LevelRuntime ctor -> Bridge.Initialize)
        // is now the one and only shadow source: it draws zombie AND projectile shadows via
        // per-row proxies under EntityLayer. The pre-R154 ProjectileShadowLayer duplicated
        // every pea shadow; it is removed so 1-0 has the same shadow wiring as LevelScene.

        // R154 B: draw the REAL LevelRuntime projectile hit/splat particle system in the same
        // row-banded slots as LevelScene. Runtime.UpdateProjectiles creates the particles and
        // its Audio bridge plays the hit cues; Intro10 no longer owns any hit simulation.
        _hitParticleRowLayers = ProjectileParticleLayerInstaller.InstallRowLayers(
            _entityLayer, _assets.Texture, () => _runtime.ProjectileParticles.RenderItems);
        // R160: remaining LevelScene effect layers whose runtime state is shared with 1-0.
        // Even where the fixed cast rarely creates state, later spawns (splash/trails/etc.)
        // now draw at the exact LevelScene z instead of silently disappearing.
        _plantingParticleLayer = new ProjectileParticleLayer
        {
            Name = "PlantingParticles",
            ZIndex = LevelLayerZ.TopParticleLocal,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.PlantingParticles.RenderItems,
        };
        _entityRoot.AddChild(_plantingParticleLayer);
        _poolPlantingParticleLayer = new ParticleStateLayer
        {
            Name = "PoolPlantingParticles",
            ZIndex = LevelLayerZ.TopParticleLocal,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.PoolPlantingParticles,
        };
        _entityRoot.AddChild(_poolPlantingParticleLayer);
        _projectileTrailLayer = new ParticleStateLayer
        {
            Name = "ProjectileTrailParticles",
            ZIndex = LevelLayerZ.TopParticleLocal,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.ProjectileTrails,
        };
        _entityRoot.AddChild(_projectileTrailLayer);
        // R160 suns/coins: same unified punctuation layer/draw-order as LevelScene. Effective
        // z592 sits above top particles(591) and below the cutscene foreground(593, raised in
        // StartCutsceneOverlay), mirroring the original Board::Draw layer order in the intro.
        _punctuationLayer = new Node2D
        {
            Name = "PunctuationLayer",
            ZIndex = LevelLayerZ.TopParticle + 1 - LevelLayerZ.EntityRoot,
        };
        _entityRoot.AddChild(_punctuationLayer);
    }

    private void StartCutsceneOverlay()
    {
        _startupAssets = new StartupAssets();
        if (!_startupAssets.Validate())
        {
            foreach (var error in _startupAssets.Errors)
                GD.PrintErr("INTRO10 cutscene asset: " + error);
            GD.PrintErr("INTRO10 cutscene assets invalid; cannot run measured presents/logo/board timeline");
            GetTree().Quit(1);
            return;
        }
        _startupAssets.LoadLocalization(_assets.Localization.IsChinese ? "zh-Hans" : "en");
        var playerName = StartupTransition.Instance?.PlayerName ?? "Player";
        // The 1-1 street preview belongs to LevelScene; this 1-0 cutscene ends at TimeIntro_End=13890.
        if (StartupTransition.Instance != null)
            StartupTransition.Instance.UseLevelSceneStreetHandoff = true;
        _cutsceneOverlay = new StartupIntroOverlay
        {
            Name = "CutsceneOverlay",
            Position = Vector2.Zero,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            // R160: the overlay's own _Draw is the board background (Stage analog). Keep it
            // below every board slot, especially row0 ground shadows (effective -4): with the
            // old Z0 they were hidden behind the background.
            ZIndex = LevelLayerZ.Stage,
        };
        _cutsceneOverlay.Initialize(_startupAssets, playerName);
        // StartupIntroOverlay.Initialize remaps its timeline to the old reference recording; restore
        // the retail CutScene constants from 1-0.json before the overlay is added/processed.
        ApplyOriginalIntroTimeline();
        // Informational only: the 13890 ms TimeIntro_End tick below owns the hand-off.
        _cutsceneOverlay.Completed = () => GD.Print("INTRO10 overlay visual layer completed (handoff owned by TimeIntro_End=13890)");
        AddChild(_cutsceneOverlay);
        // Foreground children keep their relative order and sit above every expanded RowBandZ
        // row, the top-particle band and the sun/coin punctuation layer. RaiseForegroundAbove takes
        // a LOCAL child z, so compensate for the overlay's Stage-level ZIndex.
        _cutsceneOverlay.RaiseForegroundAbove(LevelLayerZ.TopParticle + 2 - _cutsceneOverlay.ZIndex);
        GD.Print($"INTRO10 cutscene overlay owner=Intro10Scene player={playerName} timeline=retail-exact " +
                 $"presents={_data.Intro.PresentsStartMs}-{_data.Intro.PresentsFadeOutEndMs} logo={_data.Intro.LogoStartMs}-{_data.Intro.LogoEndMs} " +
                 $"boardVisibleMs={_data.Intro.BoardVisibleMs} panStartMs={_data.Intro.PanStartMs} panEndMs={_data.Intro.PanEndMs} " +
                 $"fadeOut={_data.Intro.FadeOutStartMs}-{_data.Intro.FadeOutEndMs} endMs={_data.Intro.EndMs} " +
                 $"fixedDioramaActors={_data.Plants.Count + _data.Zombies.Count} fullNative=true deferred={_data.Deferred.Plants.Count + _data.Deferred.Zombies.Count}");
    }

    /// <summary>
    /// Replace StartupIntroOverlay's recording remap with the exact retail constants read from source-r16.
    /// Only the data-driven timing fields are restored; no StartupIntroOverlay source file is modified.
    /// </summary>
    private void ApplyOriginalIntroTimeline()
    {
        var cutscene = _startupAssets?.IntroCutscene;
        if (cutscene == null)
            return;
        var t = _data.Intro;
        cutscene.PresentsStartMs = t.PresentsStartMs;
        cutscene.PresentsFadeInMs = t.PresentsFadeInEndMs - t.PresentsStartMs;
        cutscene.PresentsFadeOutStartMs = t.PresentsFadeOutStartMs;
        cutscene.PresentsEndMs = t.PresentsFadeOutEndMs;
        cutscene.LogoScaleStartMs = t.LogoStartMs;
        cutscene.LogoScaleEndMs = t.LogoEndMs;
        cutscene.LogoHoldUntilMs = t.PanEndMs;
        cutscene.PanStartMs = t.PanStartMs;
        cutscene.PanEndMs = t.PanEndMs;
        cutscene.BoardXFrom = t.BoardXFrom;
        cutscene.BoardXTo = t.BoardXTo;
        cutscene.FlashMs = t.FlashMs;
        cutscene.SirenMs = t.SirenMs;
        cutscene.FadeOutStartMs = t.FadeOutStartMs;
        cutscene.FadeOutEndMs = t.FadeOutEndMs;
        cutscene.EndMs = t.EndMs;
        GD.Print($"INTRO10 overlay timing restored to retail: presents={cutscene.PresentsStartMs}-{cutscene.PresentsEndMs} " +
                 $"logo={cutscene.LogoScaleStartMs}-{cutscene.LogoScaleEndMs} pan={cutscene.PanStartMs}-{cutscene.PanEndMs} " +
                 $"flash={cutscene.FlashMs} siren={cutscene.SirenMs} fade={cutscene.FadeOutStartMs}-{cutscene.FadeOutEndMs} end={cutscene.EndMs}");
    }

    private float PanXForMs(float ms)
    {
        var start = _data.Intro.PanStartMs;
        var end = _data.Intro.PanEndMs;
        if (ms <= start)
            return _data.Intro.BoardXFrom;
        if (ms >= end)
            return _data.Intro.BoardXTo;
        var t = (ms - start) / Mathf.Max(1f, end - start);
        return Mathf.Lerp(_data.Intro.BoardXFrom, _data.Intro.BoardXTo, t);
    }

    /// <summary>r107: the diorama actor pan that is actually drawn. 4:3 = raw linear 100 -> -100.
    /// 16:9: the 1400px background3 only covers a smaller pan interval, so the same linear ramp
    /// is remapped onto it across the SAME 5890..11890 ms window. Uses the same pure helper and
    /// inputs as StartupIntroOverlay.WideBoardPan so actors stay glued to the background art
    /// (r104 clamped only the background, which split them for the first ~0.4 s).</summary>
    private float DisplayPanXForMs(float ms)
    {
        var raw = PanXForMs(ms);
        var half = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
        if (half <= 0.01f || _data == null || _assets == null)
            return raw;
        var texture = _assets.Texture(_data.Background);
        if (texture == null || texture.GetWidth() <= 0)
            return raw;
        var (lowOrigin, highOrigin) = WidescreenMotion.CoverOriginRange(texture.GetWidth(), half);
        var offsetX = _data.Presentation.BackgroundOffsetX;
        return WidescreenMotion.RemapLinearValue(raw, _data.Intro.BoardXFrom, _data.Intro.BoardXTo,
            lowOrigin - offsetX, highOrigin - offsetX);
    }

    /// <summary>
    /// CutScene::LoadIntroBoard @0x43dba0: fixed original table of all 28 plants + 16 zombies
    /// in exact source call order (1-0.json), then exactly 100 Board::Update pre-updates.
    /// The actors are real on-board actors with AI enabled, exactly like GAMEMODE_INTRO's
    /// ShouldRunUpsellBoard path; they are not preview poses and never wait for player input.
    /// </summary>
    private void LoadIntroBoard()
    {
        if (_boardLoaded)
            return;
        GD.Print($"INTRO10 LoadIntroBoard timeMs={_cutsceneTimeMs} nativePlants={_data.NativePlantCount} nativeZombies={_data.NativeZombieCount} " +
                 $"implementedPlants={_data.Plants.Count} implementedZombies={_data.Zombies.Count} deferredPlants={_data.Deferred.Plants.Count} deferredZombies={_data.Deferred.Zombies.Count}");
        // R154 B: spawn +100 real pre-updates go through LevelRuntime.PrepareIntro10Diorama;
        // its Bridge is the same real ActorSceneBridge used for presentation.
        _runtime.PrepareIntro10Diorama(_data);
        SyncFirePeaNodes(); SyncFireImpactNodes();
        _boardLoaded = true; _boardTicks = _runtime.Tick; _preUpdateTicksRun = _runtime.Intro10PreUpdateTicks;
        _shotsFired = _runtime.ProjectileRequests.Count; _hits = _runtime.Intro10Hits; _damageEvents = _runtime.Intro10DamageEvents;
        GD.Print($"INTRO10 preUpdate done ticks={_preUpdateTicksRun} boardTicks={_boardTicks} actors={ActiveActorCount} " +
                 $"plantsAlive={AlivePlantCount} zombiesAlive={AliveZombieCount} shots={_shotsFired} hits={_hits} damage={_damageEvents}");
        GD.Print($"INTRO10 diorama fixed state actors={ActiveActorCount} plants={DescribeActors(true)} zombies={DescribeActors(false)}");
    }

    private string DescribeActors(bool plants)
    {
        var snapshots = _bridge.SnapshotActors()
            .Where(s => s.IsAlive && s.IsPlant == plants)
            .OrderBy(s => s.Handle)
            .Select(s => $"{s.ActorId}@{s.X.ToString("F1", CultureInfo.InvariantCulture)},r{s.Row}");
        return string.Join(";", snapshots);
    }

    public override void _Process(double delta)
    {
        _frames++;
        if (!_finished)
        {
            _presentationElapsed += delta;
            _clock.Advance(delta, _ => StepCutsceneTick());
        }
        UpdateActorPresentation();
        SyncHealthOverlayViewLimits();
        SyncParityViews();
        StartupFrameCapture.Tick(this, delta);
        TryCaptureScreenshot();
    }

    /// <summary>One 100 Hz Board::Update while the CutScene is in GAMEMODE_INTRO.</summary>
    private void StepCutsceneTick()
    {
        if (_finished)
            return;
        _cutsceneTicks++;
        _cutsceneTimeMs = _cutsceneTicks * 10;
        if (!_boardLoaded && _cutsceneTimeMs >= _data.Intro.BoardLoadMs)
            LoadIntroBoard();
        if (_cutsceneTimeMs >= _data.Intro.EndMs)
        {
            FinishCutscene("timeline");
            return;
        }
        if (!_boardLoaded)
            return;
        // Board::Update continues after CutScene::Update on the same tick; the outer tick is counted
        // here too (t=5900 -> 590 outer + 100 pre-updates = 690; t=11890 -> 1289).
        StepBoardTick();
        if (!_boardVisibleLogged && _cutsceneTimeMs >= _data.Intro.BoardVisibleMs)
        {
            _boardVisibleLogged = true;
            GD.Print($"INTRO10 diorama visible timeMs={_cutsceneTimeMs} boardTicks={_boardTicks} actors={ActiveActorCount} " +
                     $"plantsAlive={AlivePlantCount} zombiesAlive={AliveZombieCount} shots={_shotsFired} hits={_hits} panX={PanXForMs(_cutsceneTimeMs):F1}");
        }
        if (!_panEndLogged && _cutsceneTimeMs >= _data.Intro.PanEndMs)
        {
            _panEndLogged = true;
            GD.Print($"INTRO10 diorama pan end / black timeMs={_cutsceneTimeMs} boardTicks={_boardTicks} actors={ActiveActorCount} " +
                     $"plantsAlive={AlivePlantCount} zombiesAlive={AliveZombieCount} shots={_shotsFired} hits={_hits} panX={PanXForMs(_cutsceneTimeMs):F1} simulationContinues=true");
        }
    }

    private void StepBoardTick()
    {
        // R154 B: the real LevelRuntime.Tick → Bridge.Tick → UpdateBattle's real projectile
        // collision/damage/effect system. No local AdvanceMotion/Overlap/ApplyDamage loop.
        _runtime.Step();
        _boardTicks = _runtime.Tick;
        _shotsFired = _runtime.ProjectileRequests.Count;
        _hits = _runtime.Intro10Hits; _damageEvents = _runtime.Intro10DamageEvents;
        _projectileLayer.QueueRedraw();
        _poolWaterLayer.QueueRedraw();
        _poolCausticLayer.QueueRedraw();
        _poolSparklyLayer.QueueRedraw();
        _plantingParticleLayer.QueueRedraw();
        _poolPlantingParticleLayer.QueueRedraw();
        _projectileTrailLayer.QueueRedraw();
        foreach (var hitLayer in _hitParticleRowLayers) hitLayer.QueueRedraw();
        // R158: FirePeaProjectile has no static texture cel; mirror LevelScene's live FIRE_PEA
        // reanim body + fireball impact reanim on the same visible entity root.
        SyncFirePeaNodes();
        SyncFireImpactNodes();
    }

    private void UpdateActorPresentation()
    {
        if (_finished || !_boardLoaded)
        {
            if (_entityRoot.Visible)
                _entityRoot.Visible = false;
            return;
        }
        var ms = _presentationElapsed * 1000.0;
        var boardVisible = ms >= _data.Intro.BoardVisibleMs && ms < _data.Intro.PanEndMs;
        if (_entityRoot.Visible != boardVisible)
            _entityRoot.Visible = boardVisible;
        if (boardVisible)
            _entityRoot.Position = new Vector2(DisplayPanXForMs((float)ms), 0f);
    }

    private int AlivePlantCount => _bridge.SnapshotActors().Count(snapshot => snapshot.IsPlant && snapshot.IsAlive);

    private int AliveZombieCount => _bridge.SnapshotActors().Count(snapshot => snapshot.IsZombie && snapshot.IsAlive);

    /// <summary>TimeIntro_End=13890: original PreNewGame(GAMEMODE_ADVENTURE,false) -> new 1-1 board.
    /// StartupTransition hands the pending 1-1 to LevelScene (which owns the 1-1 street intro).</summary>
    private void FinishCutscene(string reason)
    {
        if (_finished)
            return;
        _finished = true;
        _entityRoot.Visible = false;
        if (_cutsceneOverlay != null)
        {
            _cutsceneOverlay.Completed = null;
            _cutsceneOverlay.Visible = false;
            _cutsceneOverlay.QueueFree();
            _cutsceneOverlay = null;
        }
        GD.Print($"INTRO10 end reason={reason} timeMs={_cutsceneTimeMs} next={_data.NextLevel} boardTicks={_boardTicks} " +
                 $"actors={ActiveActorCount} plantsAlive={AlivePlantCount} zombiesAlive={AliveZombieCount} shots={_shotsFired} hits={_hits} damage={_damageEvents}");
        var transition = StartupTransition.Instance;
        if (transition != null)
        {
            // Selftest verifies the handoff state without actually replacing the test scene with LevelScene.
            transition.CompleteIntro10(_data.NextLevel, changeScene: !_selfTest);
            return;
        }
        GD.PrintErr("INTRO10 end: StartupTransition autoload missing; fallback direct LevelScene");
        if (!_selfTest)
            GetTree().ChangeSceneToFile(LevelSceneRoute.ScenePath);
    }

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
                case "selftest":
                    _selfTest = true;
                    break;
                case "max-fps":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fps))
                        _maxFps = Math.Clamp(fps, 10, 240);
                    break;
                case "mute":
                    // Accepted for runner compatibility; the real LevelAudioBridge owns output now.
                    break;
                case "intro10-file":
                    if (!string.IsNullOrWhiteSpace(value))
                        _dataFile = value;
                    break;
                case "screenshot":
                    _screenshotPath = value;
                    break;
                case "screenshot-delay-frames":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var delay))
                        _screenshotDelayFrames = Math.Max(1, delay);
                    break;
                case "keep-open":
                    _keepOpen = true;
                    break;
                // No auto-demo / auto-advance / start-phase / skip-intro: 1-0 is not playable and
                // cannot be skipped, interactive or auto-played. Unknown args are ignored.
            }
        }
    }

    private void TryCaptureScreenshot()
    {
        if (string.IsNullOrWhiteSpace(_screenshotPath) || _screenshotSaved || _frames < (ulong)_screenshotDelayFrames)
            return;
        _screenshotSaved = true;
        var image = GetViewport().GetTexture().GetImage();
        if (image != null)
        {
            // r102: capture the native window pixels when --window-size=WxH is explicit.
            var explicitWindow = WidescreenLayout.WindowSizeArg.HasValue;
            if (!explicitWindow && (image.GetWidth() != ReferenceWidth || image.GetHeight() != ReferenceHeight))
                image.Resize(ReferenceWidth, ReferenceHeight, Image.Interpolation.Bilinear);
            var path = ToAbsolutePath(_screenshotPath);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var error = image.SavePng(path);
            GD.Print($"INTRO10 screenshot {path} result={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        }
        if (!_keepOpen && !StartupFrameCapture.Enabled)
            GetTree().Quit();
    }

    private static string ToAbsolutePath(string path)
    {
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        return Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    // ------------------------------------------------------------------ selftest

    private void Check(string label, bool condition, string? detail = null)
    {
        if (condition)
        {
            _selftestPasses++;
            GD.Print("INTRO10 SELFTEST PASS " + label + (detail != null ? " :: " + detail : string.Empty));
        }
        else
        {
            _selftestFailures++;
            GD.PrintErr("INTRO10 SELFTEST FAIL " + label + (detail != null ? " :: " + detail : string.Empty));
        }
    }

    private void RunSelfTest()
    {
        Check("data schema/id/type", _data.SchemaVersion == 3 && _data.Id == "1-0" && _data.Type == "intro");
        Check("pool terrain has 6 rows", _terrainKind == TerrainKind.Pool && _rows == 6);
        Check("native source counts 28/16", _data.NativePlantCount == 28 && _data.NativeZombieCount == 16,
            $"plants={_data.NativePlantCount} zombies={_data.NativeZombieCount}");
        Check("full native prelude has all 28 plants / 16 zombies, mapped to real actor types",
            _data.Plants.Count == 28 && _data.Zombies.Count == 16 &&
            _data.Plants.All(p => p.ActorId == Intro10Definition.ActorIdForPlantNative(p.Native)) &&
            _data.Zombies.All(z => z.ActorId == Intro10Definition.ActorIdForZombieNative(z.Native)) &&
            _data.Plants.Select(p => p.ActorId).Distinct().Count() == 6 &&
            _data.Zombies.Select(z => z.ActorId).Distinct().OrderBy(x => x).SequenceEqual(new[] { "Z_01", "Z_02", "Z_03", "Z_08", "Z_12", "Z_23" }),
            $"activePlants={_data.Plants.Count} activeZombies={_data.Zombies.Count} plantTypes={string.Join(",", _data.Plants.Select(p => p.ActorId).Distinct())} zombieTypes={string.Join(",", _data.Zombies.Select(z => z.ActorId).Distinct())}");
        Check("zero deferred native actors after R145 full cast", _data.Deferred.Plants.Count == 0 && _data.Deferred.Zombies.Count == 0,
            $"deferredPlants={_data.Deferred.Plants.Count} deferredZombies={_data.Deferred.Zombies.Count}");
        Check("all 28 plants preserve exact source CutScene::LoadIntroBoard call order/cells/types",
            string.Join(";", _data.Plants.Select(p => p.Native + "@" + p.GridX + "," + p.GridY)) ==
            "THREEPEATER@0,1;LILYPAD@0,2;PEASHOOTER@0,2;LILYPAD@0,3;PEASHOOTER@0,3;SUNFLOWER@0,4;THREEPEATER@1,0;SUNFLOWER@1,1;LILYPAD@1,2;SUNFLOWER@1,2;THREEPEATER@1,4;THREEPEATER@1,5;SUNFLOWER@2,0;PEASHOOTER@2,1;LILYPAD@2,3;PEASHOOTER@2,3;SUNFLOWER@2,4;SUNFLOWER@2,5;TORCHWOOD@3,0;THREEPEATER@3,4;LILYPAD@4,2;TORCHWOOD@4,2;TORCHWOOD@5,1;TORCHWOOD@5,4;TORCHWOOD@5,5;SPIKEWEED@6,0;SPIKEWEED@6,4;SPIKEWEED@7,1");
        Check("all 16 zombies preserve exact source CutScene::LoadIntroBoard call order/x/row/types",
            string.Join(";", _data.Zombies.Select(z => z.Native + "@" + z.X.ToString(CultureInfo.InvariantCulture) + "," + z.Row)) ==
            "NORMAL@460,0;FOOTBALL@680,0;TRAFFIC_CONE@730,0;NORMAL@810,0;TRAFFIC_CONE@670,1;NORMAL@740,1;NORMAL@880,1;NORMAL@500,2;TRAFFIC_CONE@680,2;PAIL@604,3;SNORKEL@880,3;NORMAL@600,4;PAIL@690,4;NORMAL@780,4;CATAPULT@730,5;NORMAL@590,5");
        Check("retail exact cutscene timing load10/visible5900/pan5890-11890/fade10890-11890/end13890",
            _data.Intro.BoardLoadMs == 10 && _data.Intro.BoardVisibleMs == 5900 && _data.Intro.LogoStartMs == 5500 &&
            _data.Intro.LogoEndMs == 5900 && _data.Intro.FlashMs == 5900 && _data.Intro.PreUpdateTicks == 100 &&
            _data.Intro.PanStartMs == 5890 && _data.Intro.PanEndMs == 11890 && _data.Intro.FadeOutStartMs == 10890 &&
            _data.Intro.FadeOutEndMs == 11890 && _data.Intro.EndMs == 13890 && _data.NextLevel == "1-1",
            $"load={_data.Intro.BoardLoadMs} visible={_data.Intro.BoardVisibleMs} pan={_data.Intro.PanStartMs}-{_data.Intro.PanEndMs} fade={_data.Intro.FadeOutStartMs}-{_data.Intro.FadeOutEndMs} end={_data.Intro.EndMs}");
        Check("bridge renders actors", _bridge.RendersVisuals && _bridge.Name == "actor-runtime", _bridge.Name);
        var installedShadow = _entityRoot.GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
        var shadowProxies = _entityLayer.GetChildren().OfType<GroundShadowRowLayer>().Where(l => l.Row >= 0 && !l.BungeeOnly).ToList();
        var shadowMinEffectiveZ = shadowProxies.Count > 0 ? _entityRoot.ZIndex + shadowProxies.Min(l => l.ZIndex) : int.MaxValue;
        Check("bridge-installed row-ordered ground shadows draw above the lowered overlay background and below actors",
            installedShadow != null && installedShadow.RowOrdered && installedShadow.RowLayers.Count == BoardGeometry.MaxRows &&
            installedShadow.IsProcessing() && shadowProxies.Count == BoardGeometry.MaxRows &&
            shadowProxies.All(l => l.Visible && l.IsInsideTree() && l.GetParent() == _entityLayer && l.Owner != null) &&
            _entityRoot.GetNodeOrNull<GroundShadowLayer>("ProjectileShadowLayer") == null &&
            shadowMinEffectiveZ > _cutsceneOverlay!.ZIndex && shadowMinEffectiveZ < _entityRoot.ZIndex,
            $"rowProxies={shadowProxies.Count} shadowMinEffZ={shadowMinEffectiveZ} overlayBgEffZ={_cutsceneOverlay?.ZIndex} actorRootEffZ={_entityRoot.ZIndex}");
        Check("R160 parity layers exist without a private simulation",
            _poolWaterLayer.GetParent() == _entityRoot && _poolCausticLayer.GetParent() == _entityRoot &&
            _poolSparklyLayer.GetParent() == _entityRoot && _plantingParticleLayer.GetParent() == _entityRoot &&
            _poolPlantingParticleLayer.GetParent() == _entityRoot && _projectileTrailLayer.GetParent() == _entityRoot &&
            _punctuationLayer.GetParent() == _entityRoot && _healthOverlayStyle != null,
            $"poolZ={_entityRoot.ZIndex + _poolWaterLayer.ZIndex}/{_entityRoot.ZIndex + _poolCausticLayer.ZIndex} punctuationZ={_entityRoot.ZIndex + _punctuationLayer.ZIndex}");
        Check("no scene graph HUD or playable input surface",
            GetType().GetMethod("TryPlantAtGrid") == null && GetType().GetMethod("SpawnZombieAt") == null &&
            GetType().GetMethod("ResetPlayable") == null && GetType().GetMethod("_GuiInput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)?.DeclaringType == typeof(Control) &&
            GetType().GetMethod("_UnhandledKeyInput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)?.DeclaringType == typeof(Node),
            $"children={GetChildCount()}");
        var streetPreviewRequests = _bridge.SpawnRequests.Where(r => r.IsPreview).ToList();
        var preDioramaRequests = _bridge.SpawnRequests.Where(r => !r.IsPreview).ToList();
        Check("only real 3-1 street previews exist before time==10ms; no intro actor or runtime step has started",
            !_boardLoaded && !_runtime.IsIntro10Diorama && _runtime.Intro10Handles.Count == 0 && preDioramaRequests.Count == 0 &&
            streetPreviewRequests.Count > 0 && _bridge.ActiveCount == streetPreviewRequests.Count &&
            !_entityRoot.Visible && _cutsceneTimeMs == 0 && _runtime.Tick == 0,
            $"previewRequests={streetPreviewRequests.Count} active={_bridge.ActiveCount} introHandles={_runtime.Intro10Handles.Count} tick={_runtime.Tick}");

        StepCutsceneTick(); // cutscene time 10: LoadIntroBoard + 100 pre-Updates + the outer UpdateGameObjects.
        var dioramaRequests = _bridge.SpawnRequests.Where(r => !r.IsPreview).ToList();
        var projectileRowLayers = _projectileLayer.RowLayers;
        var projectileEffectiveZ = projectileRowLayers.Count > 0
            ? projectileRowLayers.Min(l => _entityRoot.ZIndex + _projectileLayer.ZIndex + l.ZIndex) : 0;
        // R15-D01: read the real synced actor z after LoadIntroBoard instead of the retired maxGridY*10 formula.
        // QueueFree()d street previews stay children until the end of this frame in the synchronous selftest.
        var dioramaActors = _entityLayer.GetChildren().OfType<Actor>().Where(a => !a.IsQueuedForDeletion()).ToList();
        var maxShooterActorZ = dioramaActors.Where(a => a.State.IsPlant).Select(a => _entityRoot.ZIndex + a.ZIndex).DefaultIfEmpty(0).Max();
        var maxDioramaActorZ = dioramaActors.Select(a => _entityRoot.ZIndex + a.ZIndex).DefaultIfEmpty(0).Max();
        var overlayZ = _cutsceneOverlay!.ZIndex;
        var foregroundItems = _cutsceneOverlay.GetChildren().OfType<CanvasItem>()
            .Where(c => overlayZ + c.ZIndex >= LevelLayerZ.TopParticle + 1).ToList();
        var overlayForegroundMinZ = foregroundItems.Count > 0 ? foregroundItems.Min(c => overlayZ + c.ZIndex) : int.MaxValue;
        Check("row-layered projectiles match LevelScene's R145 global projectile band, above actors and below cutscene foreground",
            _projectileLayer.GetParent() == _entityRoot && _projectileLayer.ZIndex == ProjectileRowLayerRules.LegacyGlobalZ && _projectileLayer.ZAsRelative &&
            _projectileLayer.RowLayers.Count == BoardGeometry.MaxRows &&
            _projectileLayer.RowLayers.Select(l => l.RowFilter).OrderBy(r => r).SequenceEqual(new int?[] { 0, 1, 2, 3, 4, 5 }) &&
            projectileRowLayers.All(l => _entityRoot.ZIndex + _projectileLayer.ZIndex + l.ZIndex == ProjectileRowLayerRules.EffectiveRowLayerZ(l.RowFilter ?? 0)) &&
            dioramaActors.Count == 44 && dioramaActors.Count(a => a.State.IsPlant) == 28 && dioramaActors.Count(a => a.State.IsZombie) == 16 &&
            projectileEffectiveZ > maxShooterActorZ && projectileEffectiveZ < overlayForegroundMinZ &&
            maxDioramaActorZ < overlayForegroundMinZ && foregroundItems.Count >= 4 &&
            overlayZ == LevelLayerZ.Stage && _entityRoot.ZIndex + _punctuationLayer.ZIndex < overlayForegroundMinZ,
            $"actors={dioramaActors.Count} plants={dioramaActors.Count(a => a.State.IsPlant)} zombies={dioramaActors.Count(a => a.State.IsZombie)} projectileRowLayers={projectileRowLayers.Count} projectileEffZ={projectileEffectiveZ} maxShooterActorEffZ={maxShooterActorZ} maxActorEffZ={maxDioramaActorZ} overlayBgZ={overlayZ} overlayForegroundMinZ={overlayForegroundMinZ} foregroundCount={foregroundItems.Count}");
        Check("LoadIntroBoard runs at time==10ms", _boardLoaded && _cutsceneTimeMs == 10 && _cutsceneTicks == 1,
            $"timeMs={_cutsceneTimeMs} tick={_cutsceneTicks}");
        Check("fixed prelude spawned all44 on-board actors (28 plants+16 zombies) after the real constructor street previews were removed",
            _bridge.ActiveCount == 44 && _runtime.Intro10Handles.Count == 44 && _runtime.PreviewRemoved && streetPreviewRequests.Count > 0 &&
            dioramaRequests.Count == 44 && dioramaRequests.All(r => r.AiEnabled && !r.IsPreview && r.HideTracks.Count == 0) &&
            dioramaRequests.Take(28).All(r => r.ActorId.StartsWith("P_", StringComparison.Ordinal)) &&
            dioramaRequests.Skip(28).All(r => r.ActorId.StartsWith("Z_", StringComparison.Ordinal)),
            $"active={_bridge.ActiveCount} handles={_runtime.Intro10Handles.Count} requestTotal={_bridge.SpawnRequests.Count} preview={streetPreviewRequests.Count} diorama={dioramaRequests.Count}");
        var plantRequestsOk = _data.Plants.Select((p, i) => (p, i)).All(x =>
            dioramaRequests[x.i].ActorId == x.p.ActorId && dioramaRequests[x.i].Row == x.p.GridY &&
            Mathf.IsEqualApprox(dioramaRequests[x.i].WorldX, BoardGeometry.GridToPixelX(x.p.GridX)) &&
            Mathf.IsEqualApprox(dioramaRequests[x.i].WorldY, BoardGeometry.GridToPixelY(0, x.p.GridY, _terrainKind)));
        var zombieRequestsOk = _data.Zombies.Select((z, i) => (z, i)).All(x =>
            dioramaRequests[28 + x.i].ActorId == x.z.ActorId && dioramaRequests[28 + x.i].Row == x.z.Row &&
            Mathf.IsEqualApprox(dioramaRequests[28 + x.i].WorldX, x.z.X) &&
            Mathf.IsEqualApprox(dioramaRequests[28 + x.i].WorldY, BoardGeometry.GetZombiePosYBasedOnRow(x.z.X, x.z.Row, _terrainKind)));
        Check("all44 actors spawned in original CutScene::LoadIntroBoard order at source coordinates/rows", plantRequestsOk && zombieRequestsOk,
            string.Join(";", dioramaRequests.Select(r => $"{r.ActorId}:{r.WorldX:F0}/{r.WorldY:F0}:r{r.Row}")));
        Check("exactly 100 Board::Update pre-updates ran inside LoadIntroBoard",
            _preUpdateTicksRun == 100 && _cutsceneTimeMs == 10,
            $"preUpdates={_preUpdateTicksRun} boardTicks={_boardTicks} cutsceneMs={_cutsceneTimeMs}");
        Check("pre-update count is exactly 100 before the outer update (boardTicks==101 after it)", _boardTicks == 101, $"boardTicks={_boardTicks}");
        // R160: one bridge GroundShadowLayer feeds both zombie and pea shadows from live state
        // (same source as LevelScene). Verify pea anchors/cels and that zombie items exist.
        var shadowItems = installedShadow?.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
        var preShadowItems = shadowItems.Where(i => i.Kind is GroundShadowKind.Pea or GroundShadowKind.SnowPea).ToList();
        var zombieShadowItems = shadowItems.Where(i => i.Kind == GroundShadowKind.Zombie).ToList();
        var runtimeProjectiles = _runtime.Projectiles;
        var preShadowAnchorsOk = runtimeProjectiles.Count > 0 && preShadowItems.Count == runtimeProjectiles.Count && zombieShadowItems.Count > 0;
        for (var i = 0; i < runtimeProjectiles.Count && i < preShadowItems.Count; i++)
        {
            var projectile = runtimeProjectiles[i];
            if (!ProjectileShadow.TryAnchor(projectile.ProjectileId, projectile.X, projectile.ShadowY, projectile.Row,
                    _terrainKind, projectile.ShadowOnHighGround, out var anchor) ||
                !Mathf.IsEqualApprox(preShadowItems[i].X, anchor.X) || !Mathf.IsEqualApprox(preShadowItems[i].Y, anchor.Y) ||
                preShadowItems[i].Kind != GroundShadowKind.Pea || preShadowItems[i].CelCol != 0 ||
                preShadowItems[i].Row != projectile.Row)
            {
                preShadowAnchorsOk = false;
                break;
            }
        }
        Check("bridge GroundShadowLayer draws live pea anchors at (mPosX+3,mShadowY) and zombie shadows per row",
            preShadowAnchorsOk && preShadowItems.Count > 0 && preShadowItems[0].Y != runtimeProjectiles[0].Y &&
            zombieShadowItems.Any(i => i.Row == 0) && zombieShadowItems.All(i => i.Row >= 0),
            preShadowItems.Count > 0 && runtimeProjectiles.Count > 0
                ? $"projectiles={runtimeProjectiles.Count} peaShadowItems={preShadowItems.Count} zombieShadowItems={zombieShadowItems.Count} firstShadow=({preShadowItems[0].X:F1},{preShadowItems[0].Y:F1}) firstFlightY={runtimeProjectiles[0].Y:F1} firstShadowRow={preShadowItems[0].Row}"
                : $"projectiles={runtimeProjectiles.Count} shadowItems={preShadowItems.Count} zombieShadowItems={zombieShadowItems.Count}");
        var afterPre = _bridge.SnapshotActors();
        // Robust check against the original coordinate multiset by row (two row-0 zombies exist).
        var zombiesWalkedRobust = _data.Zombies.All(z => afterPre.Any(s => s.IsZombie && s.IsAlive && s.Row == z.Row &&
            s.X < z.X - 5f && s.X > z.X - 150f));
        Check("pre-update actually stepped the diorama: all16 zombies walked left", afterPre.Count(s => s.IsZombie && s.IsAlive) == 16 && zombiesWalkedRobust,
            $"zombies={afterPre.Count(s => s.IsZombie && s.IsAlive)} x={string.Join(",", afterPre.Where(s => s.IsZombie).OrderBy(s => s.Handle).Select(s => s.X.ToString("F1", CultureInfo.InvariantCulture)))}");
        var plantsStayed = _data.Plants.All(p => afterPre.Any(s => s.IsPlant && s.IsAlive && s.Row == p.GridY &&
            Mathf.IsEqualApprox(s.X, BoardGeometry.GridToPixelX(p.GridX))));
        Check("pre-update P_01 stay on their original cells", plantsStayed);
        Check("diorama actors remain AI-enabled (no player activation step)",
            dioramaRequests.All(r => r.AiEnabled && !r.IsPreview && r.HideTracks.Count == 0) && afterPre.Count(s => s.IsAlive) == 44 && afterPre.Count(s => s.IsPlant && s.IsAlive) == 28);

        // Presentation contract shared with the overlay's original-constant board window (5890-11890 pan, 5900 first visible).
        _presentationElapsed = 5.899;
        UpdateActorPresentation();
        var hiddenBeforeBoard = !_entityRoot.Visible;
        _presentationElapsed = 5.900;
        UpdateActorPresentation();
        var expectedAtVisible = DisplayPanXForMs(5900);
        var visibleAtBoard = _entityRoot.Visible && Mathf.Abs(_entityRoot.Position.X - expectedAtVisible) < 0.01f &&
            Mathf.IsEqualApprox(PanXForMs(5890), _data.Intro.BoardXFrom);
        _presentationElapsed = 8.890;
        UpdateActorPresentation();
        var expectedMidPan = DisplayPanXForMs(8890);
        var panMid = _entityRoot.Visible && Mathf.Abs(_entityRoot.Position.X - expectedMidPan) < 0.01f;
        _presentationElapsed = 10.890;
        UpdateActorPresentation();
        var stillVisibleAtFade = _entityRoot.Visible;
        _presentationElapsed = 11.890;
        UpdateActorPresentation();
        var hiddenAtBlack = !_entityRoot.Visible && Mathf.IsEqualApprox(PanXForMs(11890), _data.Intro.BoardXTo);
        Check("fixed diorama visible only during retail board window 5900-11890ms and pans +100->-100 from 5890",
            hiddenBeforeBoard && visibleAtBoard && panMid && stillVisibleAtFade && hiddenAtBlack,
            $"before={hiddenBeforeBoard} at5.900={visibleAtBoard} x={expectedAtVisible:F2} mid={panMid} fade={stillVisibleAtFade} at11.890={hiddenAtBlack}");

        // Input and legacy automation flags must not drive 1-0: push keys/clicks and verify nothing happens.
        var ticksBeforeInput = _boardTicks;
        var timeBeforeInput = _cutsceneTimeMs;
        var actorsBeforeInput = _bridge.ActiveCount;
        var shotsBeforeInput = _shotsFired;
        GetViewport().PushInput(new InputEventKey { Keycode = Key.R, Pressed = true });
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Key1, Pressed = true });
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(400f, 122f) });
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = new Vector2(500f, 122f) });
        Check("R/1/left/right input cannot plant, deploy or reset", _boardTicks == ticksBeforeInput && _cutsceneTimeMs == timeBeforeInput &&
            _bridge.ActiveCount == actorsBeforeInput && _bridge.SpawnRequests.Count(r => !r.IsPreview) == 44 && _shotsFired == shotsBeforeInput,
            $"boardTicks={_boardTicks}/{ticksBeforeInput} requests={_bridge.SpawnRequests.Count} dioramaRequests={_bridge.SpawnRequests.Count(r => !r.IsPreview)} actors={_bridge.ActiveCount}/{actorsBeforeInput}");

        // Run the rest of the original cutscene clock tick-by-tick; no interaction, no auto-demo.
        // Source-r16 §2.5 cumulative Board::Update counts: t=5900 -> 690, t=11890 -> 1289, end -> 1488.
        var guard = 0;
        while (!_finished && _cutsceneTimeMs < _data.Intro.BoardVisibleMs && guard++ < 2000)
            StepCutsceneTick();
        Check("first visible tick t=5900 has 690 board updates (590 outer + 100 pre-updates)",
            _cutsceneTimeMs == 5900 && _boardTicks == 690 && _cutsceneTicks == 590,
            $"timeMs={_cutsceneTimeMs} cutsceneTicks={_cutsceneTicks} boardTicks={_boardTicks}");
        while (!_finished && _cutsceneTimeMs < _data.Intro.PanEndMs && guard++ < 2000)
            StepCutsceneTick();
        Check("first black tick t=11890 has 1289 board updates (1189 outer + 100 pre-updates)",
            _cutsceneTimeMs == 11890 && _boardTicks == 1289 && _cutsceneTicks == 1189,
            $"timeMs={_cutsceneTimeMs} cutsceneTicks={_cutsceneTicks} boardTicks={_boardTicks}");
        while (!_finished && guard++ < 2000)
            StepCutsceneTick();
        Check("cutscene reaches TimeIntro_End at 13890ms with 1488 completed board updates", _finished && _cutsceneTimeMs == 13890 && _boardTicks == 1488 && guard < 2000,
            $"finished={_finished} timeMs={_cutsceneTimeMs} boardTicks={_boardTicks} stepped={guard} cutsceneTicks={_cutsceneTicks}");
        Check("fixed diorama kept simulating on its own (shots/hits/damage)", _shotsFired > 0 && _hits > 0 && _damageEvents > 0,
            $"shots={_shotsFired} hits={_hits} damage={_damageEvents} actors={ActiveActorCount} projectiles={_runtime.Projectiles.Count}");
        Check("only the original44 intro actors (28 plants+16 zombies) were ever spawned after the street previews",
            _bridge.SpawnRequests.Count(r => !r.IsPreview) == 44 && _runtime.Intro10Handles.Count == 44 && streetPreviewRequests.All(r => r.IsPreview),
            $"requests={_bridge.SpawnRequests.Count} preview={streetPreviewRequests.Count} diorama={_bridge.SpawnRequests.Count(r => !r.IsPreview)} handles={_runtime.Intro10Handles.Count} active={ActiveActorCount}");
        var transition = StartupTransition.Instance;
        Check("TimeIntro_End hands pending 1-1 to ADVENTURE/LevelScene and cannot loop to 1-0",
            transition != null && transition.PendingLevelId == "1-1" && !transition.ShouldPlayIntro10("1-1"),
            $"pending={transition?.PendingLevelId ?? "<none>"} transitioning={transition?.IsTransitioning}");
        Check("hand-off hides actors and releases overlay", !_entityRoot.Visible && _cutsceneOverlay == null && _finished);
        var finishedTime = _cutsceneTimeMs;
        StepCutsceneTick();
        Check("no further cutscene ticks after end", _cutsceneTimeMs == finishedTime && _cutsceneTimeMs == 13890);

        GD.Print($"INTRO10 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        if (_selftestFailures == 0)
            GetTree().Quit(0);
        else
            GetTree().Quit(1);
    }
}
