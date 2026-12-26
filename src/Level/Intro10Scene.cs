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
public partial class Intro10Scene : Control, IActorSceneHost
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
    private GroundShadowLayer _projectileShadowLayer = null!;
    private readonly List<GroundShadowItem> _projectileShadowItems = new();
    private ProjectileParticleLayer[] _hitParticleRowLayers = Array.Empty<ProjectileParticleLayer>();
    private StartupAssets? _startupAssets;
    private StartupIntroOverlay? _cutsceneOverlay;
    private Texture2D? _peaTexture;

    private readonly SimClock _clock = new();
    private readonly Mt19937 _rng = new(0x1A10u);
    private readonly List<BattleProjectile> _projectiles = new();
    private readonly List<ActorSceneHandle> _preludeHandles = new();
    private readonly HashSet<int> _knownHandles = new();

    private int _nextProjectileId = 1;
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
    private bool _mute;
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
    public int Tick => _boardTicks;
    public BoardLayout Layout => new(_terrainKind, _rows);
    public Mt19937 Rng => _rng;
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
        EnsureLayers();
        // R154 B: construct the same real 3-1 pool runtime as LevelScene. Its public actor
        // bridge is the presentation bridge created by EnsureLayers; no private IActorSceneHost
        // or simplified projectile list is a simulation authority anymore.
        var gameData=GameDataLoader.LoadEmbedded();
        var poolDefinition=LevelLoader.Load().Find("3-1") ?? throw new InvalidOperationException("R154 Intro10 requires real level3-1 definition");
        var poolPlan=LevelInterpreter.Interpret(poolDefinition,gameData);
        _audio=new LevelAudioBridge(this);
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
        // The overlay draws the measured cutscene on top; underneath stays black during the
        // final fade to 1-1 (after the overlay is released at TimeIntro_End).
        // r104: cover the whole visible span (content-local); in 4:3 this is exactly (0,0,800,600).
        DrawRect(WidescreenLayout.VisibleSpanInContent(this), Colors.Black);
    }

    private void EnsureLayers()
    {
        _entityRoot = new Node2D { Name = "EntityRoot", ZIndex = 5, Visible = false };
        AddChild(_entityRoot);
        _entityLayer = new Node2D { Name = "EntityLayer" };
        _entityRoot.AddChild(_entityLayer);
        // Same diorama z-band as 1-1 LevelScene (EntityRoot 5 + 44 = 49): above every actor
        // row that carries a shooter and BELOW StartupIntroOverlay's foreground, whose
        // LogoDarken (Z=90) and PvZLogo (Z=100) are children of the Z=0 overlay. The old
        // relative Z=100 made the layer effective 105, i.e. peas were painted over the
        // logo while original CutScene::DrawIntro paints DrawIntro after the whole board.
        _projectileLayer = new LevelProjectileLayer
        {
            Name = "ProjectileLayer",
            // R15-D01/M04(e): above all diorama actors through row5 (body510/Dancer514); below
            // the cutscene foreground lifted above the expanded board band.
            ZIndex = RowBandZ.Projectile(5),
            // R154: draw the real runtime's projectile list (the old private list is no
            // longer advanced by Intro10).
            Source = () => _runtime?.Projectiles ?? _projectiles,
            Texture = _peaTexture,
        };
        _entityRoot.AddChild(_projectileLayer);
        // Board::Draw RENDER_LAYER_GROUND+3: pea shadows are ground decals, not children of
        // the projectile. ActorSceneBridge only feeds its own GroundShadowLayer from
        // LevelRuntime projectiles, and Intro10Scene is not a LevelRuntime, so the diorama
        // supplies its live pool to this sibling in the same effective ground band (5-3=2,
        // above the overlay's board background at 0 and below every actor).
        _projectileShadowLayer = new GroundShadowLayer
        {
            Name = "ProjectileShadowLayer",
            ZIndex = -3,
            PeaShadow = _assets.Texture("pea_shadows.png"),
            Source = BuildProjectileShadowItems,
        };
        _entityRoot.AddChild(_projectileShadowLayer);
        // R154 B: draw the REAL LevelRuntime projectile hit/splat particle system in the same
        // row-banded slots as LevelScene. Runtime.UpdateProjectiles creates the particles and
        // its Audio bridge plays the hit cues; Intro10 no longer owns any hit simulation.
        _hitParticleRowLayers = ProjectileParticleLayerInstaller.InstallRowLayers(
            _entityLayer, _assets.Texture, () => _runtime.ProjectileParticles.RenderItems);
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
            ZIndex = 0,
        };
        _cutsceneOverlay.Initialize(_startupAssets, playerName);
        // StartupIntroOverlay.Initialize remaps its timeline to the old reference recording; restore
        // the retail CutScene constants from 1-0.json before the overlay is added/processed.
        ApplyOriginalIntroTimeline();
        // Informational only: the 13890 ms TimeIntro_End tick below owns the hand-off.
        _cutsceneOverlay.Completed = () => GD.Print("INTRO10 overlay visual layer completed (handoff owned by TimeIntro_End=13890)");
        AddChild(_cutsceneOverlay);
        // Foreground children keep their relative order but move above every expanded RowBandZ row;
        // the overlay's own _Draw board background remains at Z0 behind the diorama actors.
        _cutsceneOverlay.RaiseForegroundAbove(LevelLayerZ.HighestBoardZ + 1);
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

    private void SpawnPrelude()
    {
        _preludeHandles.Clear();
        _knownHandles.Clear();
        var spawnedPlants = 0;
        var spawnedZombies = 0;
        foreach (var plant in _data.Plants)
        {
            var x = BoardGeometry.GridToPixelX(plant.GridX);
            // r60: PlantInitialize mPos uses original mY=rowY (no Godot rowY-3 origin shift).
            var y = BoardGeometry.GridToPixelY(0, plant.GridY, _terrainKind);
            var handle = _bridge.Spawn(new ActorSpawnRequest(plant.ActorId, x, y, plant.GridY, true, false,
                string.Empty, Array.Empty<string>()));
            if (handle.Id == 0)
                continue;
            _preludeHandles.Add(handle);
            _knownHandles.Add(handle.Id);
            spawnedPlants++;
            GD.Print($"INTRO10 fixed plant actor={plant.ActorId} grid=({plant.GridX},{plant.GridY}) x={x:F0} y={y:F0} row={plant.GridY} ai=True origin=LoadIntroBoard");
        }
        foreach (var zombie in _data.Zombies)
        {
            var y = BoardGeometry.GetZombiePosYBasedOnRow(zombie.X, zombie.Row, _terrainKind);
            var handle = _bridge.Spawn(new ActorSpawnRequest(zombie.ActorId, zombie.X, y, zombie.Row, true, false,
                string.Empty, Array.Empty<string>()));
            if (handle.Id == 0)
                continue;
            _preludeHandles.Add(handle);
            _knownHandles.Add(handle.Id);
            spawnedZombies++;
            GD.Print($"INTRO10 fixed zombie actor={zombie.ActorId} x={zombie.X:F0} y={y:F0} row={zombie.Row} ai=True origin=LoadIntroBoard");
        }
        GD.Print($"INTRO10 prelude spawned plants={spawnedPlants}/{_data.Plants.Count} zombies={spawnedZombies}/{_data.Zombies.Count} " +
                 $"active=True preview=False handles={_preludeHandles.Count}");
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
        _projectileShadowLayer.QueueRedraw();
        foreach (var hitLayer in _hitParticleRowLayers) hitLayer.QueueRedraw();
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

    /// <summary>
    /// r118: the 1-0 diorama is also drawn in the wider visible span (its 1400px pool background
    /// and actor root are panned to cover [-O,800+O]). Projectile despawn therefore uses the same
    /// real-view rule as LevelRuntime: 4:3 stays the original (0,800); in widescreen the window is
    /// the currently visible stage-world span (entity-root pan included), so a pea is no longer
    /// culled at 800 inside the 16:9 view. No other lifetime rule is touched.
    /// </summary>
    private ProjectileDespawnWindow CurrentProjectileWindow()
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var half = WidescreenLayout.ContentOffset(visible).X;
        if (half <= 0.01f)
            return ProjectileDespawnWindow.Legacy;
        var span = WidescreenLayout.VisibleSpanInContent(visible);
        var shift = _entityRoot.Position.X;
        return ProjectileDespawnWindow.ForVisibleStage(span.Position.X - shift, span.End.X - shift);
    }

    private void UpdateProjectiles()
    {
        var window = CurrentProjectileWindow();
        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            var projectile = _projectiles[i];
            // r60: the diorama uses the same BattleProjectile class hierarchy as the battle.
            projectile.AdvanceMotion();
            if (projectile.ExpiredAfterMotion(window))
            {
                _projectiles.RemoveAt(i);
                continue;
            }

            ActorSnapshot? hit = null;
            foreach (var snapshot in _bridge.SnapshotActors())
            {
                if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.Row != projectile.Row)
                    continue;
                if (!projectile.OverlapsZombieBody(snapshot.X, snapshot.Body))
                    continue;
                if (hit is { } previous && snapshot.X >= previous.X)
                    continue;
                hit = snapshot;
            }
            if (hit is { } zombie)
            {
                _bridge.ApplyDamageToActor(zombie.Handle, projectile.Damage, DamageKind.Normal);
                _hits++;
                _projectiles.RemoveAt(i);
                continue;
            }
            projectile.AfterSurvivingTick(_terrainKind);
        }
    }

    /// <summary>
    /// Projectile::DrawShadow (FUN_0046e8c0) for the live diorama pool: IMAGE_PEA_SHADOWS
    /// top-left at (mPosX + 3, mShadowY) for PEA, 21x9 day cel; mShadowY is the ground-row
    /// anchor tracked at spawn/step (GridToPixelY(row)+67 on the pool), never the flight Y.
    /// </summary>
    private IReadOnlyList<GroundShadowItem> BuildProjectileShadowItems()
    {
        _projectileShadowItems.Clear();
        foreach (var projectile in _runtime?.Projectiles ?? _projectiles)
        {
            if (!projectile.TryGroundShadowAnchor(_terrainKind, out var anchor))
                continue;
            var kind = projectile is SnowPeaProjectile ? GroundShadowKind.SnowPea : GroundShadowKind.Pea;
            _projectileShadowItems.Add(new GroundShadowItem(anchor.X, anchor.Y, anchor.ScaleX,
                anchor.ScaleY, kind, anchor.CelCol));
        }
        return _projectileShadowItems;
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
                    _mute = true;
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

    // ------------------------------------------------------------------ IActorSceneHost

    public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;

    public void SpawnProjectile(ActorProjectileRequest request)
    {
        var shadowY = ProjectileShadow.InitialShadowY(request.X, request.Row, _terrainKind);
        var highGround = ProjectileShadow.IsHighGround(_terrainKind, request.X, request.Row);
        var definition = request.Definition;
        if (definition is null && ActorCatalog.LoadEmbedded().TryGetProjectile(request.ProjectileId, out var known))
            definition = known;
        if (definition is null)
            return;
        _projectiles.Add(BattleProjectile.Create(_nextProjectileId++, definition, request.X, request.Y,
            request.Row, request.VelocityX, request.Damage, shadowY, highGround, request.RangeFlags));
        _shotsFired++;
    }

    public void Report(ActorSceneEvent sceneEvent)
    {
        if (string.Equals(sceneEvent.Kind, "damage", StringComparison.Ordinal) ||
            string.Equals(sceneEvent.Kind, "Damaged", StringComparison.Ordinal))
            _damageEvents++;
    }

    public void PlayCue(string cue)
    {
        // Retail LoadIntroBoard sets mMuteSoundsForCutscene=true: actor cues are silent;
        // the overlay owns the 1-0 music/logo flash/SIREN cues.
        _ = cue;
        _ = _mute;
    }

    public int NextRandom(int maxExclusive) => _rng.NextBelow(maxExclusive);

    public void SpawnSun(int value, float worldX, float worldY)
    {
        _ = value;
        _ = worldX;
        _ = worldY;
    }

    // Intro10 is the retail non-interactive cutscene board: no collectible coins are spawned.
    public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY, float groundY, float startScale)
    {
        _ = value;
        _ = centerX;
        _ = centerY;
        _ = velocityX;
        _ = velocityY;
        _ = groundY;
        _ = startScale;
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
        var shadowEffectiveZ = _entityRoot.ZIndex + _projectileShadowLayer.ZIndex;
        Check("pea shadow layer uses the ground band below actors and above the overlay board",
            _projectileShadowLayer.GetParent() == _entityRoot && _projectileShadowLayer.ZIndex == -3 &&
            _projectileShadowLayer.ZAsRelative && _projectileShadowLayer.PeaShadow != null &&
            shadowEffectiveZ > 0 && shadowEffectiveZ < _entityRoot.ZIndex + 5,
            $"shadowEffZ={shadowEffectiveZ} overlayBoardZ=0 minActorEffZ={_entityRoot.ZIndex + 5}");
        Check("no scene graph HUD or playable input surface",
            GetType().GetMethod("TryPlantAtGrid") == null && GetType().GetMethod("SpawnZombieAt") == null &&
            GetType().GetMethod("ResetPlayable") == null && GetType().GetMethod("_GuiInput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)?.DeclaringType == typeof(Control) &&
            GetType().GetMethod("_UnhandledKeyInput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)?.DeclaringType == typeof(Node),
            $"children={GetChildCount()}");
        Check("board is empty before time==10ms", !_boardLoaded && _bridge.ActiveCount == 0 && !_entityRoot.Visible && _cutsceneTimeMs == 0);

        StepCutsceneTick(); // cutscene time 10: LoadIntroBoard + 100 pre-Updates + the outer UpdateGameObjects.
        var projectileEffectiveZ = _entityRoot.ZIndex + _projectileLayer.ZIndex;
        // R15-D01: read the real synced actor z after LoadIntroBoard instead of the retired maxGridY*10 formula.
        var dioramaActors = _entityLayer.GetChildren().OfType<Actor>().ToList();
        var maxShooterActorZ = dioramaActors.Where(a => a.State.IsPlant).Select(a => _entityRoot.ZIndex + a.ZIndex).DefaultIfEmpty(0).Max();
        var maxDioramaActorZ = dioramaActors.Select(a => _entityRoot.ZIndex + a.ZIndex).DefaultIfEmpty(0).Max();
        var foregroundItems = _cutsceneOverlay.GetChildren().OfType<CanvasItem>()
            .Where(c => c.ZIndex >= LevelLayerZ.HighestBoardZ + 1).ToList();
        var overlayForegroundMinZ = foregroundItems.Count > 0 ? foregroundItems.Min(c => c.ZIndex) : int.MaxValue;
        Check("projectile layer is a diorama child above measured shooter actors and below lifted cutscene foreground",
            _projectileLayer.GetParent() == _entityRoot && _projectileLayer.ZIndex == RowBandZ.Projectile(5) && _projectileLayer.ZAsRelative &&
            dioramaActors.Count == 44 && dioramaActors.Count(a => a.State.IsPlant) == 28 && dioramaActors.Count(a => a.State.IsZombie) == 16 &&
            projectileEffectiveZ > maxShooterActorZ && projectileEffectiveZ < overlayForegroundMinZ &&
            maxDioramaActorZ < overlayForegroundMinZ && foregroundItems.Count >= 4,
            $"projectileEffZ={projectileEffectiveZ} maxShooterActorEffZ={maxShooterActorZ} maxActorEffZ={maxDioramaActorZ} overlayForegroundMinZ={overlayForegroundMinZ} foregroundCount={foregroundItems.Count}");
        Check("LoadIntroBoard runs at time==10ms", _boardLoaded && _cutsceneTimeMs == 10 && _cutsceneTicks == 1,
            $"timeMs={_cutsceneTimeMs} tick={_cutsceneTicks}");
        Check("fixed prelude spawned all44 on-board actors (28 plants+16 zombies)", _bridge.ActiveCount == 44 && _preludeHandles.Count == 44 &&
            _bridge.SpawnRequests.Count == 44 && _bridge.SpawnRequests.All(r => r.AiEnabled && !r.IsPreview && r.HideTracks.Count == 0) &&
            _bridge.SpawnRequests.Take(28).All(r => r.ActorId.StartsWith("P_", StringComparison.Ordinal)) &&
            _bridge.SpawnRequests.Skip(28).All(r => r.ActorId.StartsWith("Z_", StringComparison.Ordinal)),
            $"active={_bridge.ActiveCount} handles={_preludeHandles.Count} requests={_bridge.SpawnRequests.Count}");
        var plantRequestsOk = _data.Plants.Select((p, i) => (p, i)).All(x =>
            _bridge.SpawnRequests[x.i].ActorId == x.p.ActorId && _bridge.SpawnRequests[x.i].Row == x.p.GridY &&
            Mathf.IsEqualApprox(_bridge.SpawnRequests[x.i].WorldX, BoardGeometry.GridToPixelX(x.p.GridX)) &&
            Mathf.IsEqualApprox(_bridge.SpawnRequests[x.i].WorldY, BoardGeometry.GridToPixelY(0, x.p.GridY, _terrainKind)));
        var zombieRequestsOk = _data.Zombies.Select((z, i) => (z, i)).All(x =>
            _bridge.SpawnRequests[28 + x.i].ActorId == x.z.ActorId && _bridge.SpawnRequests[28 + x.i].Row == x.z.Row &&
            Mathf.IsEqualApprox(_bridge.SpawnRequests[28 + x.i].WorldX, x.z.X) &&
            Mathf.IsEqualApprox(_bridge.SpawnRequests[28 + x.i].WorldY, BoardGeometry.GetZombiePosYBasedOnRow(x.z.X, x.z.Row, _terrainKind)));
        Check("all44 actors spawned in original CutScene::LoadIntroBoard order at source coordinates/rows", plantRequestsOk && zombieRequestsOk,
            string.Join(";", _bridge.SpawnRequests.Select(r => $"{r.ActorId}:{r.WorldX:F0}/{r.WorldY:F0}:r{r.Row}")));
        Check("exactly 100 Board::Update pre-updates ran inside LoadIntroBoard",
            _preUpdateTicksRun == 100 && _cutsceneTimeMs == 10,
            $"preUpdates={_preUpdateTicksRun} boardTicks={_boardTicks} cutsceneMs={_cutsceneTimeMs}");
        Check("pre-update count is exactly 100 before the outer update (boardTicks==101 after it)", _boardTicks == 101, $"boardTicks={_boardTicks}");
        var preShadowItems = BuildProjectileShadowItems();
        var preShadowAnchorsOk = _projectiles.Count > 0 && preShadowItems.Count == _projectiles.Count;
        for (var i = 0; i < _projectiles.Count && i < preShadowItems.Count; i++)
        {
            var projectile = _projectiles[i];
            if (!ProjectileShadow.TryAnchor(projectile.ProjectileId, projectile.X, projectile.ShadowY, projectile.Row,
                    _terrainKind, projectile.ShadowOnHighGround, out var anchor) ||
                !Mathf.IsEqualApprox(preShadowItems[i].X, anchor.X) || !Mathf.IsEqualApprox(preShadowItems[i].Y, anchor.Y) ||
                preShadowItems[i].Kind != GroundShadowKind.Pea || preShadowItems[i].CelCol != 0)
            {
                preShadowAnchorsOk = false;
                break;
            }
        }
        Check("live pea ground shadows follow the diorama pool at (mPosX+3, mShadowY) with day cel",
            preShadowAnchorsOk && preShadowItems.Count > 0 && preShadowItems[0].Y != _projectiles[0].Y,
            preShadowItems.Count > 0 && _projectiles.Count > 0
                ? $"projectiles={_projectiles.Count} shadowItems={preShadowItems.Count} firstShadow=({preShadowItems[0].X:F1},{preShadowItems[0].Y:F1}) firstFlightY={_projectiles[0].Y:F1}"
                : $"projectiles={_projectiles.Count} shadowItems={preShadowItems.Count}");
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
            _bridge.SpawnRequests.All(r => r.AiEnabled && !r.IsPreview) && afterPre.Count(s => s.IsAlive) == 44 && afterPre.Count(s => s.IsPlant && s.IsAlive) == 28);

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
            _bridge.ActiveCount == actorsBeforeInput && _bridge.SpawnRequests.Count == 44 && _shotsFired == shotsBeforeInput,
            $"boardTicks={_boardTicks}/{ticksBeforeInput} requests={_bridge.SpawnRequests.Count} actors={_bridge.ActiveCount}/{actorsBeforeInput}");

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
            $"shots={_shotsFired} hits={_hits} damage={_damageEvents} actors={ActiveActorCount} projectiles={_projectiles.Count}");
        Check("only the original44 actors (28 plants+16 zombies) were ever spawned", _bridge.SpawnRequests.Count == 44 && _preludeHandles.Count == 44,
            $"requests={_bridge.SpawnRequests.Count} handles={_preludeHandles.Count} active={ActiveActorCount}");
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
