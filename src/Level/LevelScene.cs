using System.Globalization;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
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

    // en_05/cn_12 pause menu: the MENU tombstone is a 470x510 crop at (165,40).
    private static readonly Rect2 PausePanelRect = new(165, 40, 470, 510);
    // source-r5: options menu image 423x498 @ (188,51); rects are menu-local
    // restart (107,284,209,46), main (107,327,209,46), back (30,381).
    // VIEW_ALMANAC (107,241,209,46) is only shown after adventure completion or
    // level>=15, so 1-1/1-2 correctly have no almanac slot (en_05/cn_12 match).
    private static readonly Rect2 PauseRestartRect = new(295, 335, 209, 46);
    private static readonly Rect2 PauseMainMenuRect = new(295, 378, 209, 46);
    private static readonly Rect2 PauseBackToGameRect = new(218, 432, 360, 100);
    // Source RESTART_LEVEL opens DIALOG_CONFIRM_RESTART (RESTART / CANCEL). The
    // confirm reuses the pause dialog frame; the two hit rects split its bottom plate.
    private static readonly Rect2 ConfirmRestartYesRect = new(253, 422, 138, 47);
    private static readonly Rect2 ConfirmRestartNoRect = new(399, 422, 138, 47);

    // GAME PAUSED dialog: LawnApp::DoPauseDialog (Space). source-r5 measured
    // 413x418 @ (193,91) for 1.0.0.1051 (dialog.CalcSize with mSpaceAfterHeader=155).
    // Widget order: panel -> title/body -> zombie -> button.
    // The original reanim is REANIM_ZOMBIE_NEWSPAPER at dialog+(144,129); per the
    // user request we use a normal Z_01 for now, aligned so its visible bbox sits on
    // the original newspaper zombie's bbox and its feet stay on the same floor.
    private static readonly Rect2 PauseDialogRect = new(193, 91, 413, 418);
    private static readonly Vector2 PauseDialogTitleCenter = new(398, 189);
    private static readonly Vector2 PauseDialogBodyCenter = new(393, 377);
    private static readonly Vector2 PauseDialogOriginalZombieAnchor = new(337, 220); // (144,129)
    // Z_01 visible ink at scale 1.03 lands on the original zombie bbox
    // (x 343..417 vs 335..425, y 230..352); origin is the source anchor (144,129).
    private static readonly Vector2 PauseDialogZombieOrigin = new(337, 223);
    private const float PauseDialogZombieScale = 1.03f;
    private static readonly Rect2 PauseDialogButtonRect = new(247, 420, 295, 51);
    private static readonly Vector2 PauseDialogButtonCenter = new(393, 448);
    // Fallback when pause_dialog.png is absent: the previously accepted 420x317 frame.
    private static readonly Rect2 LegacyPauseDialogRect = new(190, 142, 420, 317);
    private static readonly Rect2 LegacyPauseDialogButtonRect = new(250, 377, 300, 46);

    private static readonly Color UiCream = new(0.957f, 0.914f, 0.784f);
    private static readonly Color UiInk = new(0.125f, 0.078f, 0.039f);
    private static readonly Color UiYellow = new(1f, 0.898f, 0.286f);
    private static readonly Rect2 LetRockRect = new(150, 545, 170, 30);
    private const int ChooserGridX = 28;
    private const int ChooserGridY = 165;
    private const int ChooserColumns = 5;
    private const int ChooserCellWidth = 84;
    private const int ChooserCellHeight = 80;

    private LevelAssets _assets = null!;
    private GameData _data = null!;
    private LevelDefinition _definition = null!;
    private LevelPlan _plan = null!;
    private LevelRuntime _runtime = null!;
    private LevelAudioBridge _audio = null!;
    private IActorSceneBridge _bridge = null!;
    private MenuFont? _fontSun;
    private MenuFont? _fontHint;
    private MenuFont? _fontSmall;
    private MenuFont? _fontHouse;
    private MenuFont? _fontPrice;
    private LevelLocalization _loc = null!;

    private LevelDrawLayer _stageLayer = null!;
    private LevelDrawLayer _mowerShadowLayer = null!;
    private Node2D _entityRoot = null!;
    private Node2D _entityLayer = null!;
    private Node2D _decorLayer = null!;
    private Node2D _sodRollLayer = null!;
    private LevelSodParticleNode _sodParticles = null!;
    private LevelDrawLayer _hudLayer = null!;
    private LevelDrawLayer _tooltipLayer = null!;
    private LevelDrawLayer _overlayLayer = null!;
    private LevelDrawLayer _awardLayer = null!;
    private LevelDrawLayer _awardRaysLayer = null!;
    private LevelDrawLayer _awardStarsLayer = null!;
    private LevelDrawLayer _pauseLayer = null!;
    private LevelDrawLayer _pauseTextLayer = null!;
    private Node2D _pauseZombieLayer = null!;
    private ReanimPlayer? _pauseDialogZombie;
    private ReanimPlayer? _houseEntryZombie;
    private LevelAwardParticles? _awardParticles;
    private bool _awardEffectStarted;
    private Vector2 _awardStarOrigin;
    private Node2D _sunLayer = null!;
    private LevelProjectileLayer _projectileLayer = null!;
    private readonly Dictionary<int, ReanimPlayer> _sunViews = new();

    private ReanimPlayer? _sodRoll;
    private readonly Dictionary<int, ReanimPlayer> _mowerNodes = new();

    private int _frames;
    private bool _notified;
    private bool _startApplied;
    private string _levelId = "1-1";
    private bool _levelFromArgs;
    private string _playerName = "Player";
    private uint _seed = 20261213;
    private int _startTick = -1;
    private string _startPhase = string.Empty;
    private string? _screenshotPath;
    private bool _keepOpen;
    private bool _selfTest;
    private bool _autoDemo;
    private bool _autoChooser;
    private bool _notMigrated;
    private LevelDrawLayer? _notMigratedLayer;
    private bool _paused;
    private bool _pauseDialog;
    private bool _confirmRestart;
    private bool _treePaused;
    private string _demo = string.Empty;
    private bool _demoCardSelected;
    private bool _demoPauseOpened;
    private bool _demoAwardStarted;
    private bool _demoAwardCollected;
    private bool _demoMowerStarted;
    private bool _demoHouseStarted;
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
        if (!_levelFromArgs)
            _levelId = StartupTransition.ConsumePendingLevelId() ?? _levelId;
        Engine.MaxFps = _maxFps;
        StartupFrameCapture.Parse();
        if (StartupFrameCapture.Enabled)
            StartupFrameCapture.PrepareWindow();

        _assets = new LevelAssets();
        _fontSun = _assets.SunFont;
        _loc = _assets.Localization;
        _fontHint = _loc.IsChinese ? _loc.HintFont ?? _assets.HintFont : _assets.HintFont;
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

        var level = ResolveLevel(_levelId);
        if (!LevelSceneRoute.IsImplemented(level.Id))
        {
            ShowNotMigrated(level);
            return;
        }
        _definition = level.Definition;
        _plan = LevelInterpreter.Interpret(_definition, _data);
        EnsureLayers();
        RebuildActorsAndRuntime();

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
        if (_data.TryGetLevel(1, out var first) && (string.IsNullOrWhiteSpace(id) || id == "1-1"))
        {
            var byId = _data.Levels.FirstOrDefault(level => string.Equals(level.Id, id, StringComparison.Ordinal));
            return byId ?? first;
        }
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
        // Original render order: projectile 305000 > zombie 303000 > plant 302000.
        // EntityRoot Z=5, actor battle Z=row*10+kind, so 44 keeps projectiles above
        // actors and below HUD (50).
        _projectileLayer = new LevelProjectileLayer { Name = "ProjectileLayer", ZIndex = 44 };
        _entityRoot.AddChild(_projectileLayer);
        ProjectileParticleLayerInstaller.Install(_entityRoot, _assets.Texture, () => _runtime.ProjectileParticles.RenderItems);
        // User rule: the seed bank stays behind suns. SunLayer is a child of EntityRoot
        // (z=5), so 51 puts every sun at effective z=56: above HudLayer (50, seed bank,
        // packets, sun counter) and below OverlayLayer (60, Ready/pause/chooser).
        // This also covers falling suns, not just the collected flight.
        _sunLayer = new Node2D { Name = "SunLayer", ZIndex = 51 };
        _entityRoot.AddChild(_sunLayer);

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
        _hudLayer.ZIndex = 50;
        _hudLayer.DrawAction = DrawHud;
        AddChild(_hudLayer);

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
                     _stageLayer, _mowerShadowLayer, _hudLayer, _tooltipLayer, _overlayLayer,
                     _awardRaysLayer, _awardLayer, _awardStarsLayer, _pauseLayer, _pauseTextLayer,
                 })
            layer.ProcessMode = ProcessModeEnum.Always;
        _pauseZombieLayer.ProcessMode = ProcessModeEnum.Always;
    }

    private void RebuildActorsAndRuntime()
    {
        foreach (var view in _sunViews.Values)
            view.QueueFree();
        _sunViews.Clear();
        foreach (var player in _mowerNodes.Values)
            player.QueueFree();
        _mowerNodes.Clear();
        _sodRoll?.QueueFree();
        _sodRoll = null;
        _bridge.Clear();

        _runtime = new LevelRuntime(_data, _definition, _plan, _assets, _audio, _bridge, _entityLayer,
            _seed, _playerName);
        // Source evidence (source-r2): the visible sun center lands at (45,30) in
        // screen space, not the seed-bank top-left (15,0). Coin.cpp's board-local
        // (15,0) gets the board/UI origin offset; using icon-local coordinates here
        // avoids putting the sun 4 px right / 3 px low on the counter.
        _runtime.SunCollectTarget = new Vector2(45f, 30f);
        _runtime.AutoDemo = _autoDemo;
        _projectileLayer.Source = () => _runtime.Projectiles;
        _projectileLayer.Texture = _assets.Texture("ProjectilePea.png");
        BuildMowerNodes();
        BuildSodRollNode();
        BuildPauseDialogZombie();
        BuildHouseEntryZombie();
        _sodParticles.Origin = new Vector2(
            _definition.Lawn?.Particles.FirstOrDefault()?.X ?? 35,
            _definition.Lawn?.Particles.FirstOrDefault()?.Y ?? 348);
        _sodParticles.Texture = _assets.Texture("dirtsmall.png");
        _sodParticles.Active = false;

        if (!_startApplied && _startTick >= 0)
            ApplyStartTick(_startTick);
        if (!_startApplied && !string.IsNullOrWhiteSpace(_startPhase))
            ApplyStartPhase(_startPhase);
        _startApplied = true;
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
                ZIndex = 4 + row,
                Visible = false,
            };
            _decorLayer.AddChild(player);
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
    /// Space GAME PAUSED 窗内僵尸。source-r5 证明原版是 REANIM_ZOMBIE_NEWSPAPER
    /// （唯一一只，挂在 LawnDialog 的 ReanimationWidget 上，暂停时仍在动）。
    /// 用户本轮要求先放普通 Z_01 且暂停时不动，所以这里用 Zombie/anim_idle 的第 0 帧，
    /// AutoAdvance=false；位置按原版读报僵尸的可见 bbox 对齐（origin (337,220) 的
    /// 原版锚点换算成 Z_01 的 bbox）。
    /// </summary>
    private void BuildPauseDialogZombie()
    {
        _pauseDialogZombie?.QueueFree();
        _pauseDialogZombie = null;
        var definition = _assets.Reanim("Zombie");
        if (definition == null)
        {
            _assets.Warnings.Add("pause dialog zombie reanim 'Zombie' missing");
            return;
        }

        var player = new ReanimPlayer
        {
            Name = "PauseDialogZombie",
            Position = PauseDialogZombieOrigin,
            Scale = new Vector2(PauseDialogZombieScale, PauseDialogZombieScale),
            ZIndex = 0,
            AutoAdvance = false,
            Visible = false,
            ProcessMode = ProcessModeEnum.Always,
        };
        foreach (var track in new[]
                 {
                     "Zombie_mustache", "anim_tongue", "anim_cone", "anim_bucket",
                     "Zombie_flaghand", "Zombie_innerarm_screendoor", "Zombie_duckytube",
                     "Zombie_whitewater", "Zombie_whitewater2", "Zombie_innerarm_screendoor_hand",
                     "Zombie_outerarm_screendoor", "anim_screendoor",
                 })
            player.HiddenTracks.Add(track);
        _pauseZombieLayer.AddChild(player);
        try
        {
            player.Configure(definition, "anim_idle", loop: true, speed: 1f);
            player.Pause();
            player.SeekNormalized(0f);
            _pauseDialogZombie = player;
            GD.Print($"LEVEL pause dialog zombie reanim=Zombie anim_idle frame=0 " +
                     $"origin=({PauseDialogZombieOrigin.X},{PauseDialogZombieOrigin.Y}) " +
                     $"scale={PauseDialogZombieScale} (frozen)");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL pause dialog zombie configure failed: {exception.Message}");
            player.QueueFree();
        }
    }

    /// <summary>
    /// 进家动画实体：原版 WalkIntoHouse 把僵尸强制到 row2/y290 并继续 anim_walk，
    /// 由 CutScene 播 chomp/scream/震屏。本场景没有独立 CutScene，因此用一个
    /// ReanimPlayer 在房子门口重放同一段 anim_walk（runtime 的 250-tick 序列驱动），
    /// 音效/音乐由 LevelRuntime 负责。
    /// </summary>
    private void BuildHouseEntryZombie()
    {
        _houseEntryZombie?.QueueFree();
        _houseEntryZombie = null;
        if (_entityLayer == null)
            return;
        var definition = _assets.Reanim("Zombie");
        if (definition == null)
        {
            _assets.Warnings.Add("house entry zombie reanim 'Zombie' missing");
            return;
        }
        var player = new ReanimPlayer
        {
            Name = "HouseEntryZombie",
            AutoAdvance = false,
            Visible = false,
            ProcessMode = ProcessModeEnum.Pausable,
        };
        foreach (var track in new[]
                 {
                     "Zombie_mustache", "anim_tongue", "anim_cone", "anim_bucket",
                     "Zombie_flaghand", "Zombie_innerarm_screendoor", "Zombie_duckytube",
                     "Zombie_whitewater", "Zombie_whitewater2", "Zombie_innerarm_screendoor_hand",
                     "Zombie_outerarm_screendoor", "anim_screendoor",
                 })
            player.HiddenTracks.Add(track);
        _entityLayer.AddChild(player);
        try
        {
            player.Configure(definition, "anim_walk", loop: true, speed: 1f);
            player.Pause();
            player.SeekNormalized(0f);
            _houseEntryZombie = player;
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL house entry zombie configure failed: {exception.Message}");
            player.QueueFree();
        }
    }

    private void UpdateHouseEntryZombie()
    {
        if (_houseEntryZombie == null)
            return;
        var active = _runtime.HouseEntryActive && _runtime.Phase == LevelPhase.Battle;
        _houseEntryZombie.Visible = active;
        if (!active)
            return;
        var row = _runtime.HouseEntryRow;
        if (row < 0)
            row = 2;
        var ticks = _runtime.HouseEntryTicks;
        // WalkIntoHouse: continued anim_walk at the normal zombie walk speed.
        var x = 40f - 0.3f * ticks;
        var y = BoardGeometry.GridToPixelY(0, row, _plan.Terrain) - 40f;
        _houseEntryZombie.Position = new Vector2(x, y);
        _houseEntryZombie.ZIndex = row * 10 + 1;
        // Z_01 anim_walk is 47 frames over a 166-tick stride at speed 0.3 (49.8
        // reanim-unit ground distance). Deterministic in the fixed tick.
        _houseEntryZombie.SeekNormalized((ticks * 0.283f % 47f) / 47f);
    }

    private void UpdatePauseDialogZombie()
    {
        if (_pauseDialogZombie == null)
            return;
        _pauseDialogZombie.Visible = _paused && _pauseDialog && !_confirmRestart;
        if (!_pauseDialogZombie.Visible)
            return;
        _pauseDialogZombie.Position = PauseDialogZombieOrigin;
        _pauseDialogZombie.Scale = new Vector2(PauseDialogZombieScale, PauseDialogZombieScale);
    }

    private void BuildSodRollNode()
    {
        var roll = _definition.Lawn?.SodRoll;
        if (roll == null)
            return;
        var definition = _assets.Reanim(roll.Reanim);
        if (definition == null)
        {
            _assets.Warnings.Add($"SodRoll reanim '{roll.Reanim}' missing");
            return;
        }
        _sodRoll = new ReanimPlayer
        {
            Name = "SodRoll",
            Position = new Vector2(roll.X, roll.Y),
            // Parent SodRollLayer is z=30; child stays 0 so particles (z=31) are above.
            ZIndex = 0,
            Visible = false,
            AutoAdvance = false,
        };
        _sodRollLayer.AddChild(_sodRoll);
        try
        {
            _sodRoll.Configure(definition, definition.Animations[0].Name, loop: false, speed: 1f);
            _sodRoll.Pause();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL SodRoll configure failed: {exception.Message}");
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
                _runtime.SeekTo(Math.Min(_runtime.SodEndTick - 1, _runtime.SodStartTick + 1000));
                break;
            case "ready":
                if (_runtime.Phase == LevelPhase.Chooser)
                    ConfirmChooser(AllChooserPool());
                else if (_runtime.HasSod && _runtime.Phase == LevelPhase.Intro)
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
        HandleDemoHooks();
        if (_autoChooser && _runtime.Phase == LevelPhase.Chooser)
            ConfirmChooser(AllChooserPool());
        _entityRoot.Position = new Vector2(-_runtime.CameraX, 0f);
        UpdateDecorNodes();
        SyncSunViews();
        _projectileLayer.QueueRedraw();
        _stageLayer.QueueRedraw();
        _mowerShadowLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
        _tooltipLayer.QueueRedraw();
        _overlayLayer.QueueRedraw();
        UpdateAwardParticles();
        _awardLayer.QueueRedraw();
        _awardRaysLayer.QueueRedraw();
        _awardStarsLayer.QueueRedraw();
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        UpdatePauseDialogZombie();
        UpdateHouseEntryZombie();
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

    /// <summary>Gameplay tick advancement, gated by the pause MENU.</summary>
    private void AdvanceRuntime(double delta)
    {
        if (!_paused)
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
            // Source FUN_004586E0: idle holds the cached pose; triggered advances
            // anim_normal at rate 70 (0.7 frame/tick). Drive it from the fixed tick
            // so 30/60 fps captures and SeekTo show the same wheel frame.
            player.SeekNormalized(Mathf.Clamp(_runtime.MowerAnimFrame(row) / 17f, 0f, 0.9999f));
        }

        if (_sodRoll != null)
        {
            var visible = _runtime.SodRollVisible;
            _sodRoll.Visible = visible;
            if (visible)
            {
                // Keep grass reveal and roll position on the same mSodPosition curve.
                _sodRoll.SeekNormalized(_runtime.SodProgress);
            }
        }

        _sodParticles.Active = _runtime.SodParticlesActive;
        _sodParticles.Visible = _sodParticles.Active;
        if (_runtime.SodParticlesActive)
        {
            _sodParticles.Progress = _runtime.SodProgress;
        }
    }

    /// <summary>阳光用原版 Sun.reanim 绘制；收集反馈由 runtime 负责（无 +25/粒子）。</summary>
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
                view = new ReanimPlayer
                {
                    Name = $"Sun{sun.Id}",
                    AutoAdvance = true,
                    Scale = new Vector2(0.9f, 0.9f),
                    ZIndex = 20,
                };
                _sunLayer.AddChild(view);
                view.Configure(definition, "anim_all");
                view.SeekNormalized((sun.Id * 0.173f) % 1f);
                _sunViews[sun.Id] = view;
            }
            view.Position = new Vector2(sun.X, sun.Y);
            // All suns live on SunLayer (effective z=56, above the seed bank), so the
            // bank/slot is always behind the sun and the collected sun can land on the
            // sun-counter icon. Collected sun is one step above other suns, never HUD-clipped.
            view.ZIndex = sun.Collected ? 1 : 0;
            if (sun.Collected)
            {
                var distance = new Vector2(sun.X, sun.Y).DistanceTo(_runtime.SunCollectTarget);
                var scale = Mathf.Clamp(distance * 0.05f, 0.5f, 1.0f) * 0.9f;
                view.Scale = new Vector2(scale, scale);
                // Coin::GetColor: collected sun fades toward 0.35 alpha as it reaches
                // the counter, matching the original flight instead of a hard pop.
                view.Opacity = Mathf.Clamp(distance * 0.035f, 0.35f, 1f);
            }
            else
            {
                view.Scale = new Vector2(0.9f, 0.9f);
                view.Opacity = 1f;
            }
        }

        if (_sunViews.Count <= alive.Count)
            return;
        List<int>? stale = null;
        foreach (var id in _sunViews.Keys)
        {
            if (!alive.Contains(id))
                (stale ??= new List<int>()).Add(id);
        }
        if (stale == null)
            return;
        foreach (var id in stale)
        {
            _sunViews[id].QueueFree();
            _sunViews.Remove(id);
        }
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
        if (_paused)
        {
            if (@event is InputEventMouseMotion)
            {
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
                return;
            }
            if (@event is InputEventMouseButton pauseButton && pauseButton.Pressed)
            {
                if (pauseButton.ButtonIndex == MouseButton.Left)
                    HandlePauseClick(pauseButton.Position);
                else if (pauseButton.ButtonIndex == MouseButton.Right)
                    SetPaused(false);
                AcceptEvent();
            }
            return;
        }
        if (@event is InputEventMouseMotion motion)
        {
            _ = motion;
            _hudLayer.QueueRedraw();
            _tooltipLayer.QueueRedraw();
            _overlayLayer.QueueRedraw();
            return;
        }
        if (@event is not InputEventMouseButton button || !button.Pressed)
            return;
        if (_runtime.Phase == LevelPhase.Chooser)
        {
            if (button.ButtonIndex != MouseButton.Left)
                return;
            if (HandleChooserClick(button.Position))
                AcceptEvent();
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
        if (button.ButtonIndex != MouseButton.Left)
            return;
        AcceptEvent();
    }

    private void HandleBattleClick(Vector2 position)
    {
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
        if (_runtime.CollectSunAt(position))
            return;

        for (var i = 0; i < _runtime.BattleCards.Count; i++)
        {
            if (!CardArtRect(i).Grow(4).HasPoint(position))
                continue;
            SelectBattleCardFromInput(i);
            return;
        }

        var gridX = (int)((position.X - BoardX) / CellWidth);
        var gridY = (int)((position.Y - BoardY) / CellHeight);
        if (position.X < BoardX || position.X >= BoardX + BoardGeometry.Columns * CellWidth ||
            position.Y < BoardY || position.Y >= BoardY + _plan.Rows * CellHeight)
            return;
        if (_runtime.SelectedCard >= 0)
            _runtime.TryPlantSelected(gridX, gridY);
    }

    /// <summary>
    /// SeedPacket::MouseDown: a failed lift plays SOUND_BUZZER; only the
    /// out-of-money branch also sets mOutOfMoneyCounter=70.
    /// </summary>
    private void SelectBattleCardFromInput(int slot)
    {
        if (slot < 0 || slot >= _runtime.BattleCards.Count)
            return;
        if (_runtime.SelectBattleCard(slot))
            return;

        var card = _runtime.BattleCards[slot];
        _audio.PlaySfx("buzzer.ogg", -8f);
        if (_runtime.Sun < card.Cost)
            _sunMoneyFlashUntilTick = _runtime.Tick + 70;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (_paused)
        {
            if (key.Keycode is Key.Escape or Key.Space)
            {
                if (_confirmRestart)
                {
                    _confirmRestart = false;
                    _pauseLayer.QueueRedraw();
                    _pauseTextLayer.QueueRedraw();
                }
                else
                {
                    SetPaused(false);
                }
            }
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
        switch (key.Keycode)
        {
            case Key.Escape:
                if (_runtime.Phase == LevelPhase.Battle)
                {
                    // LawnApp: ESC opens the in-level options MENU (en_05), not the
                    // GAME PAUSED dialog; both freeze the board.
                    SetPaused(true, dialog: false);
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
                    _runtime.SkipIntro();
                else if (_runtime.Phase == LevelPhase.LawnLay)
                    _runtime.SeekTo(_runtime.BattleStartTick);
                else if (_runtime.Phase == LevelPhase.ReadySetPlant)
                    _runtime.SeekTo(_runtime.BattleStartTick);
                else if (_runtime.Phase == LevelPhase.Chooser)
                    ConfirmChooser(AllChooserPool());
                AcceptEvent();
                break;
        }
    }

    /// <summary>While GetTree().Paused is set, _UnhandledKeyInput is not delivered to
    /// Pausable nodes; this Always node still gets _Input and can close the MENU.</summary>
    public override void _Input(InputEvent @event)
    {
        if (!_paused)
            return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo &&
            key.Keycode is Key.Escape or Key.Space)
        {
            if (_confirmRestart)
            {
                // Esc/Space cancels the restart confirmation, stays paused.
                _confirmRestart = false;
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
            }
            else
            {
                SetPaused(false);
            }
            GetViewport().SetInputAsHandled();
        }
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

        // Sod rows reveal left to right (original mSodPosition 0..1000 linear).
        var lawn = _definition.Lawn;
        if (lawn != null)
        {
            var progress = _runtime.SodProgress;
            foreach (var row in lawn.SodRows)
            {
                var sodTexture = _assets.Texture(row.Texture);
                if (sodTexture == null)
                    continue;
                var width = row.Width > 0 ? row.Width : sodTexture.GetWidth();
                var height = row.Height > 0 ? row.Height : sodTexture.GetHeight();
                // Board::DrawFog uses the raw mSodPosition curve for the row width
                // (0..IMAGE_SOD1ROW width). The SodRoll reanim is drawn above the row
                // and its body always covers this clip edge: at 50% the roll spans
                // x=398..432 while the grass ends at x=404.5, so there is no dirt seam.
                // Do not snap this to a sampled track point; that reintroduced the gap.
                var reveal = LevelSceneMath.SodRevealWidth(progress, width);
                if (reveal <= 0.5f)
                    continue;
                canvas.DrawTextureRectRegion(sodTexture,
                    new Rect2(row.X - camera, row.Y, reveal, height),
                    new Rect2(0, 0, reveal, height), Colors.White);
            }
        }
    }

    private void DrawMowerShadows(CanvasItem canvas)
    {
        var shadow = _assets.Texture("plantshadow.png");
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
    // Pause MENU / GAME PAUSED (Source: en_05/cn_12 + source-r5 §9.2/§9.3)
    // ---------------------------------------------------------------------
    private void DrawPauseBack(CanvasItem canvas)
    {
        if (!_paused)
            return;
        if (_pauseDialog || _confirmRestart)
        {
            DrawPauseDialogBack(canvas);
            return;
        }
        var panel = _assets.Texture(_loc.IsChinese ? "pause_panel_cn.png" : "pause_panel.png");
        if (panel != null)
        {
            canvas.DrawTextureRect(panel, PausePanelRect, false);
            return;
        }

        // Texture-free fallback; only used if the generated pause_panel.png is absent.
        var rect = new Rect2(188, 60, 423, 480);
        canvas.DrawRect(rect, new Color(0.18f, 0.18f, 0.25f, 0.97f));
        canvas.DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X, 2f)), new Color(0.38f, 0.39f, 0.52f));
        _fontHint?.DrawCenteredWithOutline(canvas, _loc.Text("PAUSED", "MENU"),
            new Vector2(400, 130), 1.0f, UiCream, Colors.Black, 3);
        _fontSmall?.DrawCentered(canvas, _loc.Text("RESUME_GAME", "Back to Game"),
            PauseBackToGameRect.GetCenter(), 0.8f, UiCream);
        _fontSmall?.DrawCentered(canvas, _loc.Text("RESTART_LEVEL", "Restart Level"),
            PauseRestartRect.GetCenter(), 0.7f, UiCream);
        _fontSmall?.DrawCentered(canvas, _loc.Text("MAIN_MENU_BUTTON", "Main Menu"),
            PauseMainMenuRect.GetCenter(), 0.7f, UiCream);
    }

    /// <summary>Dialog panel only; the frozen zombie (Node2D) draws above it.</summary>
    private void DrawPauseDialogBack(CanvasItem canvas)
    {
        var frame = _assets.Texture("pause_dialog.png");
        if (frame != null)
        {
            canvas.DrawTextureRect(frame, PauseDialogRect, false);
            return;
        }

        // Legacy accepted dialog (420x317) fallback.
        frame = _assets.Texture("dialog_pause.png");
        if (frame != null)
        {
            canvas.DrawTextureRect(frame, LegacyPauseDialogRect, false);
            return;
        }
        canvas.DrawRect(PauseDialogRect, new Color(0.16f, 0.17f, 0.22f, 0.98f));
        canvas.DrawRect(PauseDialogRect, new Color(0.45f, 0.46f, 0.6f), false, 4f);
    }

    /// <summary>Title, body and Resume Game text — drawn above the dialog zombie.</summary>
    private void DrawPauseFront(CanvasItem canvas)
    {
        if (!_paused)
            return;
        if (_confirmRestart)
        {
            DrawRestartConfirmFront(canvas);
            return;
        }
        if (!_pauseDialog)
            return;
        var tallDialog = _assets.Texture("pause_dialog.png") != null;
        var titleCenter = tallDialog ? PauseDialogTitleCenter : new Vector2(400, 222);
        var bodyCenter = tallDialog ? PauseDialogBodyCenter : new Vector2(400, 286);
        var buttonCenter = tallDialog ? PauseDialogButtonCenter : LegacyPauseDialogButtonRect.GetCenter();
        var title = _loc.IsChinese ? _loc.Text("GAME_PAUSED", "游戏暂停") : "GAME PAUSED";
        var body = _loc.IsChinese ? _loc.Text("CLICK_TO_RESUME", "点击返回游戏") : "Click to resume game";
        var button = _loc.IsChinese ? _loc.Text("RESUME_GAME", "返回游戏") : "Resume Game";
        var titleFont = _loc.IsChinese ? _loc.HintFont ?? _fontSmall : _fontSmall;
        // Source HUD font for the .1051 GAME PAUSED title is a gold 18 px serif.
        titleFont?.DrawCenteredWithOutline(canvas, title, titleCenter,
            _loc.IsChinese ? 0.95f : 1.0f,
            new Color(0.906f, 0.706f, 0.322f), Colors.Black, 2);
        _fontSmall?.DrawCenteredWithOutline(canvas, body, bodyCenter,
            _loc.IsChinese ? 0.78f : 0.72f,
            new Color(0.93f, 0.88f, 0.64f), Colors.Black, 2);

        if (!tallDialog)
        {
            var left = _assets.Texture("button_left.png");
            var middle = _assets.Texture("button_middle.png");
            var right = _assets.Texture("button_right.png");
            var buttonRect = LegacyPauseDialogButtonRect;
            if (left != null && middle != null && right != null)
            {
                canvas.DrawTexture(left, buttonRect.Position);
                for (var x = buttonRect.Position.X + 36f; x < buttonRect.End.X - 35f; x += 46f)
                    canvas.DrawTexture(middle, new Vector2(x, buttonRect.Position.Y));
                canvas.DrawTexture(right, new Vector2(buttonRect.End.X - 35f, buttonRect.Position.Y));
            }
            else
            {
                canvas.DrawRect(buttonRect, new Color(0.3f, 0.31f, 0.4f));
            }
        }
        _fontSmall?.DrawCenteredWithOutline(canvas, button, buttonCenter,
            _loc.IsChinese ? 1.0f : 0.95f,
            new Color(0.12f, 0.82f, 0.12f), Colors.Black, 2);
    }

    /// <summary>Source DIALOG_CONFIRM_RESTART: YES = RESTART, NO = CANCEL.</summary>
    private void DrawRestartConfirmFront(CanvasItem canvas)
    {
        var tall = _assets.Texture("pause_dialog.png") != null;
        var titleCenter = tall ? PauseDialogTitleCenter : new Vector2(400, 222);
        var bodyCenter = tall ? PauseDialogBodyCenter : new Vector2(400, 286);
        var titleFont = _loc.IsChinese ? _loc.HintFont ?? _fontSmall : _fontSmall;
        var title = _loc.IsChinese ? "要重新开始关卡吗？" : "Restart level?";
        var body = _loc.IsChinese ? "当前关卡进度将丢失" : "Current level progress will be lost";
        var yes = _loc.IsChinese ? "重新开始" : "RESTART";
        var no = _loc.IsChinese ? "取消" : "CANCEL";
        titleFont?.DrawCenteredWithOutline(canvas, title, titleCenter,
            _loc.IsChinese ? 0.9f : 0.95f, new Color(0.906f, 0.706f, 0.322f), Colors.Black, 2);
        _fontSmall?.DrawCenteredWithOutline(canvas, body, bodyCenter,
            _loc.IsChinese ? 0.78f : 0.7f, new Color(0.93f, 0.88f, 0.64f), Colors.Black, 2);
        if (!tall)
        {
            canvas.DrawRect(new Rect2(250, 420, 138, 46), new Color(0.3f, 0.31f, 0.4f));
            canvas.DrawRect(new Rect2(397, 420, 138, 46), new Color(0.3f, 0.31f, 0.4f));
        }
        _fontSmall?.DrawCenteredWithOutline(canvas, yes, ConfirmRestartYesRect.GetCenter(),
            _loc.IsChinese ? 0.9f : 0.8f, new Color(0.12f, 0.82f, 0.12f), Colors.Black, 2);
        _fontSmall?.DrawCenteredWithOutline(canvas, no, ConfirmRestartNoRect.GetCenter(),
            _loc.IsChinese ? 0.9f : 0.8f, new Color(0.93f, 0.88f, 0.64f), Colors.Black, 2);
    }

    private void HandlePauseClick(Vector2 position)
    {
        if (_confirmRestart)
        {
            if (ConfirmRestartYesRect.HasPoint(position))
            {
                GD.Print($"LEVEL pause menu RESTART confirm YES click=({position.X:F0},{position.Y:F0})");
                _confirmRestart = false;
                SetPaused(false);
                RestartLevel();
            }
            else if (ConfirmRestartNoRect.HasPoint(position) || PauseDialogRect.HasPoint(position) == false)
            {
                GD.Print($"LEVEL pause menu RESTART confirm CANCEL click=({position.X:F0},{position.Y:F0})");
                _confirmRestart = false;
                _pauseLayer.QueueRedraw();
                _pauseTextLayer.QueueRedraw();
            }
            return;
        }
        if (_pauseDialog)
        {
            // "Click to resume game": the whole modal is the hit target (source dialog).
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
            _audio.PlaySfx("buttonclick.ogg", -6f);
            _pauseLayer.QueueRedraw();
            _pauseTextLayer.QueueRedraw();
            UpdatePauseDialogZombie();
            return;
        }
        if (PauseMainMenuRect.HasPoint(position))
        {
            GD.Print($"LEVEL pause menu MAIN_MENU click=({position.X:F0},{position.Y:F0})");
            SetPaused(false);
            _audio.PlaySfx("buttonclick.ogg", -6f);
            // Source MAIN_MENU: QUIT board result -> back to main. Keep the global
            // music stopped until MainMenu/Title starts its own track; SFX keep playing.
            _audio.StopMusic(0.3f);
            GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
        }
    }

    private void SetPaused(bool paused, bool dialog = false)
    {
        if (_paused == paused)
            return;
        if (paused && _runtime.Phase != LevelPhase.Battle)
            return;
        _paused = paused;
        _pauseDialog = paused && dialog;
        _confirmRestart = false;
        _treePaused = paused;
        GetTree().Paused = paused;
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        UpdatePauseDialogZombie();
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

    private void RestartLevel()
    {
        // Source RESTART_LEVEL: StopAllMusic + CancelPausedFoley, then restart the
        // same level/game mode. There is no saved profile state in this slice.
        GetTree().Paused = false;
        _treePaused = false;
        _audio.StopMusic(0.2f);
        GD.Print("LEVEL RESTART_LEVEL -> reload scene");
        var current = GetTree().CurrentScene;
        if (current == this || current == GetParent())
            GetTree().ReloadCurrentScene();
        else
            GetTree().ChangeSceneToFile(LevelSceneRoute.ScenePath);
    }

    public override void _ExitTree()
    {
        if (_treePaused)
            GetTree().Paused = false;
        _treePaused = false;
    }

    // ---------------------------------------------------------------------
    // Level award packet (Source: CoinType::COIN_FINAL_SEED_PACKET)
    // ---------------------------------------------------------------------
    private Rect2 LevelAwardHitRect()
    {
        var scale = _runtime.LevelAwardScale;
        return new Rect2(_runtime.LevelAwardX, _runtime.LevelAwardY,
            SeedPacketWidth * scale, SeedPacketHeight * scale).Grow(4f);
    }

    private void UpdateAwardParticles()
    {
        if (_runtime.LevelAwardCollecting && !_awardEffectStarted)
        {
            _awardEffectStarted = true;
            _awardParticles = new LevelAwardParticles();
            _awardStarOrigin = new Vector2(_runtime.LevelAwardX + 30f, _runtime.LevelAwardY + 30f);
            _awardParticles.Start(_awardStarOrigin, _runtime.Tick);
            GD.Print($"LEVEL award pickup STARBURST at ({_awardStarOrigin.X:F1},{_awardStarOrigin.Y:F1}) " +
                     "order=coin+1; AwardRay1..8 attached order=coin-1");
        }
        if (!_runtime.LevelAwardActive && !_runtime.LevelAwardCollecting)
            _awardEffectStarted = false;
    }

    /// <summary>PARTICLE_SEED_PACKET_PICKUP: AwardRay1..8 below the packet (order-1).</summary>
    private void DrawAwardRays(CanvasItem canvas)
    {
        if (_awardParticles == null || !_runtime.LevelAwardCollecting)
            return;
        var scale = _runtime.LevelAwardScale;
        var center = new Vector2(_runtime.LevelAwardX + 25f * scale, _runtime.LevelAwardY + 35f * scale);
        _awardParticles.DrawRays(canvas, _runtime.Tick, center,
            _assets.Texture("AwardRays1.png"), _assets.Texture("AwardRays2.png"));
    }

    /// <summary>PARTICLE_STARBURST: 50 star particles above the packet (order+1).</summary>
    private void DrawAwardStars(CanvasItem canvas)
    {
        if (_awardParticles == null || !_runtime.LevelAwardCollecting)
            return;
        _awardParticles.DrawStars(canvas, _runtime.Tick,
            _assets.Texture("Star40.png"), _assets.Texture("AwardRays_star.png"));
    }

    private void DrawAward(CanvasItem canvas)
    {
        var fade = _runtime.LevelAwardFadeAlpha;
        if (fade > 0.001f)
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, fade));
        if (!_runtime.LevelAwardActive)
            return;

        var x = _runtime.LevelAwardX;
        var y = _runtime.LevelAwardY;
        var scale = _runtime.LevelAwardScale;
        var pulse = 0.9f + 0.1f * Mathf.Sin(_runtime.LevelAwardAge * 0.12f);
        var glow = _assets.Texture("AwardPickupGlow.png");
        if (glow != null && (_runtime.LevelAwardLanded || _runtime.LevelAwardCollecting))
        {
            // PARTICLE_SEED_PACKET uses IMAGE_AWARDPICKUPGLOW; keep it behind/around
            // the clickable packet (Coin::UpdateFall anchors the particle on the coin).
            var size = new Vector2(190f * pulse, 190f * pulse);
            var center = new Vector2(x + SeedPacketWidth * 0.5f, y + SeedPacketHeight * 0.5f);
            canvas.DrawTextureRect(glow, new Rect2(center - size * 0.5f, size), false,
                new Color(1f, 1f, 1f, 0.95f));
        }

        var packet = CardPacket(_runtime.LevelAwardSeedId);
        if (packet == null)
            return;
        var w = SeedPacketWidth * scale;
        var h = SeedPacketHeight * scale;
        // Coin::Draw: DrawSeedPacket at 0.5*(mWidth - mScale*mWidth) + mPosX etc.
        var rect = new Rect2(x + (SeedPacketWidth - w) * 0.5f, y + (SeedPacketHeight - h) * 0.5f, w, h);
        canvas.DrawTextureRect(packet, rect, false, Colors.White);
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
                    // Real path: a Z_01 with the row's mower spent walks past x=40.
                    _runtime.SpawnHouseEntryZombieForTest(41f, 2);
                }
                break;
            case "award":
            case "award-drop":
                if (!_demoAwardStarted && _runtime.Phase == LevelPhase.Battle && _runtime.BattleTick >= 60)
                {
                    _demoAwardStarted = true;
                    _runtime.StartLevelAwardForTest(400f, 240f);
                }
                else if (_demo == "award" && _demoAwardStarted && !_demoAwardCollected && _runtime.LevelAwardLanded &&
                         _runtime.LevelAwardLandedTicks >= 45)
                {
                    _demoAwardCollected = true;
                    _runtime.CollectLevelAward();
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

    private Rect2 CardArtRect(int slot) =>
        new(SeedPacketX(slot, BankSlotCount()), SeedPacketY + _runtime.SeedBankSlideOffsetY,
            SeedPacketWidth, SeedPacketHeight);

    private List<PlannedCard> ActiveCards()
    {
        var cards = _plan.Cards.ToList();
        if (_runtime.ChooserSelected.Count == 0)
            return cards;
        var selected = new List<PlannedCard>();
        for (var i = 0; i < _runtime.ChooserSelected.Count; i++)
        {
            var id = _runtime.ChooserSelected[i];
            var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (plant != null)
                selected.Add(new PlannedCard { Slot = i, SeedIndex = plant.SeedIndex, SeedId = plant.Id });
        }
        return selected.Count > 0 ? selected : cards;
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
        if (_runtime.Phase is LevelPhase.Intro or LevelPhase.Chooser)
            return;
        var bankOffset = _runtime.SeedBankSlideOffsetY;
        var bankVisible = bankOffset > -86.5f;
        if (bankVisible)
        {
            var bank = _assets.Texture("SeedBank.png");
            if (bank != null)
                canvas.DrawTexture(bank, new Vector2(SeedBankX, bankOffset));

            var slots = BankSlotCount();
            var extraWidth = SeedBankExtraWidth(slots);
            if (extraWidth > 0 && bank != null)
            {
                var source = new Rect2(446 - 12, 0, extraWidth + 12, 87);
                canvas.DrawTextureRectRegion(bank,
                    new Rect2(SeedBankX + 446 - 12, bankOffset, extraWidth + 12, 87), source);
            }

            var cards = CurrentCardHudStates();
            for (var slot = 0; slot < slots; slot++)
            {
                if (slot >= cards.Count)
                    continue;
                var card = cards[slot];
                var art = CardArtRect(slot);
                // User rule: no drawn packet shadow. The packet art already carries its
                // baked outline; a separate offset rect made the card look like it had a
                // black drop shadow inside the bank.

                // Source SeedPacket::Draw: insufficient sun (CanTakeSunMoney false)
                // colorizes the whole packet with grayness 128, alpha untouched.
                var unaffordable = _runtime.Phase == LevelPhase.Battle && card.Cost > 0 &&
                                   _runtime.Sun < card.Cost;
                var packetTint = unaffordable ? new Color(128 / 255f, 128 / 255f, 128 / 255f) : Colors.White;

                var packet = CardPacket(card.SeedId);
                if (packet != null)
                {
                    canvas.DrawTextureRect(packet, art, false, packetTint);
                }
                else
                {
                    canvas.DrawRect(art, new Color(0.18f, 0.2f, 0.12f));
                    // Fallback only: startup_slice packets already bake the original price.
                    // Source: FONT_PICO129, x=packetX+32-width, y=packetY+ascent+54.
                    var cost = card.Cost.ToString(CultureInfo.InvariantCulture);
                    if (_fontPrice != null)
                    {
                        var width = _fontPrice.Measure(cost, 1f);
                        _fontPrice.Draw(canvas, cost,
                            new Vector2(art.Position.X + 32f - width, art.Position.Y + _fontPrice.Base + 54f), 1f,
                            Colors.Black);
                    }
                }

                var selected = card.SelectIndex >= 0 && _runtime.SelectedCard == card.SelectIndex;
                var darkHeight = CardDarkHeight(selected, card.Cooldown, card.Recharge);
                if (darkHeight > 0f)
                {
                    // Source SeedPacket::Draw redraws the packet cel colorized RGB(64,64,64)
                    // clipped to the cooldown height; a selected packet uses the same
                    // pass at fraction 1.0 (full card), never a DrawRect/outline.
                    var darkRect = new Rect2(art.Position.X, art.Position.Y, art.Size.X, darkHeight);
                    if (packet != null)
                        canvas.DrawTextureRectRegion(packet, darkRect,
                            new Rect2(0f, 0f, art.Size.X, darkHeight), CardDarkTint);
                    else
                        canvas.DrawRect(darkRect, new Color(0.25f, 0.25f, 0.25f, 0.9f));
                }
                // Unaffordable packets were already grayed above with the source 128
                // colorize; a failed click only adds the buzzer + sun-counter flash.
            }

            if (_fontSun != null)
            {
                var sun = _runtime.Phase == LevelPhase.Battle ? _runtime.Sun : _plan.StartingSun;
                // Source SeedBank::Draw: advance-center x=34 (bank-local), baseline y=78,
                // centered alignment. ContinuumBold14's ink box is offset +5/-4.5 from
                // that advance/baseline pair, so centering the measured ink box at
                // (39,73.5) is the same glyph placement (pixel-verified vs EN/CN 1-1).
                _fontSun.DrawCentered(canvas, sun.ToString(CultureInfo.InvariantCulture),
                    new Vector2(SeedBankX + 39, 73.5f + bankOffset), 1.0f,
                    SunMoneyIsRed() ? new Color(1f, 0f, 0f) : Colors.Black);
            }

            DrawMenuButton(canvas);
        }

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

        var hintBand = _definition.Presentation?.HintBand;
        if (hintBand != null && _fontHint != null)
        {
            if (hintBand.HideAfterFirstZombie && _runtime.AliveZombieCount > 0)
            {
                return;
            }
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
        if (selected)
            return SeedPacketHeight;
        if (cooldownTicks <= 0 || rechargeTicks <= 0)
            return 0f;
        var ratio = cooldownTicks / (float)rechargeTicks;
        return Mathf.Clamp(68f * ratio + 2f, 0f, SeedPacketHeight);
    }

    private bool SunMoneyIsRed() => SunMoneyFlashOn(_sunMoneyFlashUntilTick - _runtime.Tick);

    private int HoveredCardSlot()
    {
        if (_runtime.Phase != LevelPhase.Battle || _runtime.SeedBankSlideOffsetY < -70f)
            return -1;
        var mouse = GetLocalMousePosition();
        if (!new Rect2(0, 0, ReferenceWidth, ReferenceHeight).HasPoint(mouse))
            return -1;
        var count = Math.Min(_runtime.BattleCards.Count, BankSlotCount());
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
            return;

        var card = _runtime.BattleCards[slot];
        var font = _loc.IsChinese ? _loc.SmallFont ?? _fontPrice : _fontPrice;
        if (font == null)
            return;
        // PICO129 LayerSetAscent=12; the CN cn12 atlas is also a 12 px font.
        const int ascent = 12;
        var name = CardDisplayName(card.SeedId);
        string warning;
        if (card.CooldownTicks > 0)
            warning = _loc.Text("WAITING_FOR_SEED", "Recharging...");
        else if (_runtime.Sun < card.Cost)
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
            foreach (var character in paragraph)
            {
                var candidate = line + character;
                if (line.Length > 0 && font.Measure(candidate, 1f) > wrapWidth)
                {
                    result.Add(line);
                    line = character == ' ' ? string.Empty : character.ToString();
                }
                else
                {
                    line = candidate;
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
        var localized = _loc.Text(seedId, string.Empty);
        if (!string.IsNullOrEmpty(localized) && !string.Equals(localized, seedId, StringComparison.Ordinal))
            return localized;
        var words = seedId.Replace('_', ' ').ToLowerInvariant();
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(words);
    }

    private void DrawMenuButton(CanvasItem canvas)
    {
        if (!_loc.IsChinese)
        {
            var menu = _assets.Texture("menu_button.png");
            if (menu != null)
                canvas.DrawTextureRect(menu, new Rect2(681, 0, 116, 28), false);
            return;
        }

        var left = _assets.Texture("button_left.png");
        var middle = _assets.Texture("button_middle.png");
        var right = _assets.Texture("button_right.png");
        if (left == null || middle == null || right == null)
            return;
        canvas.DrawTexture(left, new Vector2(681, -10));
        for (var x = 681 + 36; x < 681 + 81; x += 46)
            canvas.DrawTexture(middle, new Vector2(x, -10));
        canvas.DrawTexture(right, new Vector2(681 + 81, -10));
        _fontSmall?.DrawCenteredWithOutline(canvas, _loc.Text("MENU_BUTTON", "菜单"),
            new Vector2(739, 10), 1.0f, new Color(0.25f, 0.95f, 0.2f), Colors.Black, 2);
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
        var progress = Mathf.Clamp(_runtime.WaveIndex / (float)Math.Max(1, _runtime.WaveCount), 0f, 1f);
        if (frame != null)
        {
            canvas.DrawTextureRectRegion(frame, new Rect2(meterX, meterY, 158, 27), new Rect2(0, 0, 158, 27));
            var clip = 143f * progress;
            if (clip > 1f)
            {
                var source = new Rect2(158 - clip - 7, 27, clip, 27);
                var destination = new Rect2(158 - clip + 593, meterY, clip, 27);
                canvas.DrawTextureRectRegion(frame, destination, source);
            }
        }
        if (plaque != null)
            canvas.DrawTextureRect(plaque, new Rect2(638, 589, 86, 11), false);
        if (parts != null)
        {
            var headProgress = 135f * progress;
            canvas.DrawTextureRectRegion(parts, new Rect2(738 - headProgress, 572, 22, 25),
                new Rect2(0, 0, 22, 25));
        }
        // 1-1 / first adventure level: no flags on the progress meter.
    }

    private bool IsFlagMeterVisible() =>
        _runtime.Phase == LevelPhase.Battle && _runtime.WaveIndex > 0;

    private Texture2D? CardPacket(string seedId)
    {
        if (string.IsNullOrWhiteSpace(seedId))
            return null;
        var packets = _definition.Ui?.CardPackets;
        if (packets != null && packets.TryGetValue(seedId, out var overrideName) && !string.IsNullOrWhiteSpace(overrideName))
        {
            var overridden = _assets.Texture(overrideName);
            if (overridden != null)
                return overridden;
            // A missing localized/override packet must not leave the card black or
            // empty; fall through to the bright generic packet art.
        }
        var generic = "packet_" + seedId.Replace("_", string.Empty).ToLowerInvariant() + ".png";
        return _assets.Texture(generic);
    }

    private string PlantCost(string seedId)
    {
        var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, seedId, StringComparison.Ordinal));
        return plant?.Cost.ToString(CultureInfo.InvariantCulture) ?? "?";
    }

    private void DrawOverlay(CanvasItem canvas)
    {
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

        if (_runtime.Phase == LevelPhase.Chooser)
            DrawChooser(canvas);
        else if (_runtime.ReadyBannerVisible)
            DrawReady(canvas);
        else if (_runtime.Phase == LevelPhase.Won)
            DrawEnd(canvas, _definition.Presentation?.VictoryArt,
                _loc.Text("WIN", "LEVEL COMPLETE!"));
        else if (_runtime.Phase == LevelPhase.Lost)
            DrawEnd(canvas, _definition.Presentation?.GameOverArt,
                _loc.Text("LOSE", "ZOMBIES ATE YOUR BRAINS!"));
    }

    private void DrawEnd(CanvasItem canvas, string? artName, string fallback)
    {
        var art = !string.IsNullOrWhiteSpace(artName) ? _assets.Texture(artName) : null;
        if (art != null)
        {
            canvas.DrawTextureRect(art, new Rect2(0, 0, ReferenceWidth, ReferenceHeight), false);
        }
        else
        {
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, 0.72f));
            _fontHint?.DrawCenteredWithOutline(canvas, fallback, new Vector2(400, 280), 0.9f,
                UiCream, Colors.Black, 3);
        }

        // AwardScreen ctor: mFadeInCounter=180; Draw fills white with alpha
        // AnimateCurve(180,0,counter,255,0), so the award page starts black and
        // fades in over 1.8 s after the packet flight.
        if (_runtime.Phase == LevelPhase.Won)
        {
            var fade = 1f - Mathf.Clamp(_runtime.AwardScreenTicks / 180f, 0f, 1f);
            if (fade > 0.001f)
                canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, fade));
        }
    }

    private void DrawChooser(CanvasItem canvas)
    {
        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.08f, 0.1f, 0.06f, 0.92f));
        if (_fontHint != null)
            _fontHint.DrawCenteredWithOutline(canvas, _loc.Text("CHOOSE_YOUR_PLANTS", "CHOOSE YOUR PLANTS!"),
                new Vector2(400, 130), 0.8f,
                UiCream, Colors.Black, 2);
        var pool = ChooserPool();
        var selected = _runtime.ChooserSelected;
        for (var i = 0; i < pool.Count && i < 25; i++)
        {
            var plant = pool[i];
            var cell = ChooserCellRect(i);
            var packet = CardPacket(plant);
            if (packet != null)
                canvas.DrawTextureRect(packet, new Rect2(cell.Position + new Vector2(17, 5), new Vector2(50, 70)), false);
            else
                canvas.DrawRect(cell.Grow(-3), new Color(0.16f, 0.12f, 0.08f));
            if (selected.Contains(plant))
            {
                // SeedChooserScreen draws chosen seeds as the same RGB(64,64,64)
                // darkened packet in the grid, not outlined.
                var packetRect = new Rect2(cell.Position + new Vector2(17, 5), new Vector2(50, 70));
                if (packet != null)
                    canvas.DrawTextureRect(packet, packetRect, false, CardDarkTint);
                else
                    canvas.DrawRect(packetRect, new Color(0.25f, 0.25f, 0.25f, 0.9f));
            }
        }
        var required = RequiredChooserCount();
        if (_fontSmall != null)
        {
            var helpFont = _loc.IsChinese ? _loc.HintFont ?? _fontSmall : _fontSmall;
            helpFont?.DrawCenteredWithOutline(canvas,
                _loc.ChooserHelp(Math.Max(0, required - selected.Count), _plan.Id),
                new Vector2(400, 500), _loc.IsChinese ? 0.55f : 0.7f, UiCream, Colors.Black, 2);
            helpFont?.DrawCenteredWithOutline(canvas, _loc.Text("LETS_ROCK", "LET'S ROCK!"),
                LetRockRect.GetCenter(), _loc.IsChinese ? 0.55f : 0.62f, UiCream,
                Colors.Black, 2);
        }
        canvas.DrawRect(LetRockRect, new Color(0.55f, 0.25f, 0.1f), false, 2);
    }

    private void DrawReady(CanvasItem canvas)
    {
        var ready = _definition.ReadySetPlant;
        if (ready == null)
            return;
        var elapsed = Math.Max(0, _runtime.TimelineTick - _runtime.ReadySetPlantStartTick);
        // Source: CutScene.cpp AddReanimation(400,324, ..., REANIM_READYSETPLANT);
        // reanim x/y are top-left offsets from that anchor. 12 fps, 22 frames:
        // Ready 0..5 (0..500 ms), Set 6..11 (500..1000 ms), Plant 12..21 (1000..1833 ms).
        // The first visible frame of each segment gives these static anchors.
        var anchor = new Vector2(ready.X, ready.Y);
        var phase = elapsed switch
        {
            < 500 => 0,
            < 1000 => 1,
            _ => 2,
        };
        var topLeft = phase switch
        {
            0 => anchor + new Vector2(-147.2f, -63.7f),  // (252.8,260.3)
            1 => anchor + new Vector2(-150.3f, -63.3f),  // (249.7,260.7)
            _ => anchor + new Vector2(-192.9f, -91.4f),  // (207.1,232.6)
        };
        var scale = phase == 2 ? 1.3f : 1.0f;

        var bannerName = phase switch
        {
            0 => ready.BannerReady,
            1 => ready.BannerSet,
            _ => ready.BannerPlant,
        };
        // Single language: CN install ships real localized art in reanim/ (not a font
        // overprint). CN must never fall back to the English art or to drawn text.
        var bannerPath = _loc.IsChinese
            ? "locale/cn_shared/reanim/" + bannerName
            : bannerName;
        var banner = _assets.Texture(bannerPath);
        if (banner != null)
        {
            canvas.DrawTextureRect(banner,
                new Rect2(topLeft, new Vector2(banner.GetWidth() * scale, banner.GetHeight() * scale)),
                false);
        }
        else if (!_loc.IsChinese)
        {
            var english = new[] { "READY!", "SET!", "PLANT!" };
            _fontHint?.DrawCenteredWithOutline(canvas, english[phase],
                topLeft + new Vector2(150f, 66.5f), 1f,
                UiCream, Colors.Black, 3);
        }
    }

    private Rect2 ChooserCellRect(int index) =>
        new(ChooserGridX + index % ChooserColumns * ChooserCellWidth,
            ChooserGridY + index / ChooserColumns * ChooserCellHeight,
            ChooserCellWidth, ChooserCellHeight);

    private List<string> ChooserPool()
    {
        var flow = _definition.Chooser;
        var seedBank = _definition.SeedBank;
        var pool = flow?.Pool is { Count: > 0 } ? flow.Pool
            : seedBank?.Chooser?.Pool is { Count: > 0 } ? seedBank.Chooser.Pool
            : _data.Plants.Select(plant => plant.Id).Take(10).ToList();
        return pool.ToList();
    }

    private int RequiredChooserCount()
    {
        var flow = _definition.Chooser;
        var required = flow?.Required > 0 ? flow.Required
            : _definition.SeedBank?.Chooser?.Required ?? 0;
        return Math.Min(required, ChooserPool().Count);
    }

    private List<string> AllChooserPool() => ChooserPool().Take(RequiredChooserCount()).ToList();

    private bool HandleChooserClick(Vector2 position)
    {
        var pool = ChooserPool();
        for (var i = 0; i < pool.Count && i < 25; i++)
        {
            if (!ChooserCellRect(i).HasPoint(position))
                continue;
            var plant = pool[i];
            if (_chooserSelection.Contains(plant))
                _chooserSelection.Remove(plant);
            else if (_chooserSelection.Count < RequiredChooserCount())
                _chooserSelection.Add(plant);
            return true;
        }
        if (LetRockRect.HasPoint(position) && _chooserSelection.Count == RequiredChooserCount())
        {
            ConfirmChooser(_chooserSelection.ToList());
            return true;
        }
        return false;
    }

    private readonly List<string> _chooserSelection = new();

    private void ConfirmChooser(IReadOnlyList<string> selection)
    {
        _runtime.ConfirmChooser(selection);
        GD.Print($"LEVEL chooser confirmed [{string.Join(",", selection)}] -> phase={_runtime.Phase}");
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

    private void RunSelfTest()
    {
        GD.Print("LEVEL SELFTEST begin");
        Check("definition is schema v3", _definition.SchemaVersion == 3);
        Check("1-1 intro/lawn/chooser/ready sections present",
            _definition.Intro != null && _definition.Lawn != null &&
            _definition.Chooser != null && _definition.ReadySetPlant != null);
        Check("1-1 is a normal adventure level (tutorial removed)",
            _definition.Type == "adventure" && _definition.Tutorial == null);
        Check("chooser disabled for 1-1", !_definition.Chooser!.Enabled);
        Check("initial phase is Intro", _runtime.Phase == LevelPhase.Intro);
        Check("preview actors spawned", _runtime.PreviewSpawned && _runtime.PreviewHandles.Count == 5);
        Check("preview actors use Z_01", _runtime.PreviewHandles.All(handle => handle.ActorId == "Z_01"));
        Check("preview actors AI disabled", _runtime.PreviewHandles.All(handle => !handle.AiEnabled));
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
        Check("card packet is the bright CN bank art (not the dark flash capture)",
            _definition.Ui!.CardPackets.TryGetValue("PEASHOOTER", out var packetName) &&
            packetName == "packet_peashooter_cn.png" &&
            _assets.Texture(packetName) != null &&
            SeedPacketX(0, 1) == 95 && SeedPacketY == 8);

        _runtime.TriggerHugeWave();
        Check("hugewave cue persistent recorded", _audio.CueLog.Contains("persistent:hugewave") && _runtime.HugeWaveCueCount == 1);

        _runtime.SeekTo(7000);
        Check("lawn lay phase after intro", _runtime.Phase == LevelPhase.LawnLay);
        Check("sod progress 50% at tick 7000", Math.Abs(_runtime.SodProgress - 0.5f) < 0.001f);
        Check("mower row2 enters at tick 8200", Math.Abs(_runtime.MowerStartTick(2) - 8200f) < 0.5f);
        Check("SodRoll visible while rolling", _runtime.SodRollVisible);
        Check("seed bank still hidden during sod", _runtime.SeedBankSlideOffsetY < -1f);
        Check("mower hidden during sod", !_runtime.IsMowerVisible(2));

        // Mower intro is 100 updates (= 1000 timeline ms) from MowerStartTick; the
        // midpoint is +500 ms, not +50 ms (TimelineTick advances 10 per 100 Hz step).
        _runtime.SeekTo(8700);
        Check("mower rolling in follows source EASE_IN_OUT",
            _runtime.MowerPhaseFor(2) == MowerPhase.Intro &&
            _runtime.IsMowerVisible(2) && _runtime.MowerX(2) < -89f && _runtime.MowerX(2) > -92f);
        _runtime.SeekTo(9200);
        Check("seed bank slid in", Math.Abs(_runtime.SeedBankSlideOffsetY) < 0.01f);
        Check("mower idle at -21 after 100-tick roll-in",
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
        Check("selected packet uses full cooldown dark, no outline",
            CardDarkHeight(selected: true, cooldownTicks: 0, rechargeTicks: 0) == SeedPacketHeight &&
            CardDarkHeight(selected: false, cooldownTicks: 750, rechargeTicks: 750) == SeedPacketHeight &&
            Math.Abs(CardDarkHeight(selected: false, cooldownTicks: 375, rechargeTicks: 750) - 36f) < 0.01f);
        Check("pause menu panel asset present",
            _assets.Texture(_loc.IsChinese ? "pause_panel_cn.png" : "pause_panel.png") != null);
        Check("GAME PAUSED dialog asset and Space mode present",
            _assets.Texture("pause_dialog.png") != null &&
            _assets.Texture("dialog_pause.png") != null);
        Check("GAME PAUSED source rect 413x418 @ (193,91)",
            PauseDialogRect == new Rect2(193, 91, 413, 418));
        Check("pause dialog Z_01 present for Space mode",
            _pauseDialogZombie != null && _pauseDialogZombie.CurrentAnimation?.Name == "anim_idle" &&
            !_pauseDialogZombie.AutoAdvance &&
            Math.Abs(_pauseDialogZombie.Scale.X - PauseDialogZombieScale) < 1e-4f);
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
        SetPaused(false);
        Check("resume clears tree pause", !GetTree().Paused && _runtime.Tick == tickBeforePause);
        SetPaused(true, dialog: false);
        Check("ESC Menu pause opens the options tombstone", _paused && !_pauseDialog && GetTree().Paused);
        HandlePauseClick(PauseRestartRect.GetCenter());
        Check("RESTART opens the source confirmation", _paused && _confirmRestart && !_pauseDialog);
        HandlePauseClick(ConfirmRestartNoRect.GetCenter());
        Check("confirm CANCEL closes confirmation and stays paused", _paused && !_confirmRestart);
        SetPaused(false);

        Check("1-1 reward seed is SUNFLOWER",
            _definition.Reward?.Seeds.FirstOrDefault() == "SUNFLOWER");
        Check("level award drops at the last zombie", _runtime.StartLevelAwardForTest(400f, 240f) &&
            _runtime.LevelAwardActive && _runtime.LevelAwardSeedId == "SUNFLOWER");
        for (var i = 0; i < 300 && !_runtime.LevelAwardLanded; i++)
            _runtime.Step();
        Check("level award lands on the lawn", _runtime.LevelAwardLanded && !_runtime.LevelAwardCollecting);
        // User rule: the victory packet must not lock input. Click a sun while the
        // packet is active; the click must collect the sun (not return early).
        _runtime.SpawnSun(25, 300f, 500f);
        var awardBefore = _runtime.LevelAwardCollecting;
        HandleBattleClick(new Vector2(300f, 500f));
        Check("award packet does not lock sun/plant input",
            !awardBefore && _runtime.Suns.Any(sun => sun.Collected));
        Check("level award can be clicked/collected", _runtime.CollectLevelAward() &&
            _runtime.LevelAwardCollecting);
        UpdateAwardParticles();
        Check("award pickup spawns STARBURST + AwardRay particles",
            _awardParticles != null && _awardEffectStarted &&
            _assets.Texture("Star40.png") != null && _assets.Texture("AwardRays_star.png") != null &&
            _assets.Texture("AwardRays1.png") != null && _assets.Texture("AwardRays2.png") != null);
        for (var i = 0; i < 650; i++)
            _runtime.Step();
        Check("packet flight/growth hands over to the award screen",
            _runtime.Phase == LevelPhase.Won && _runtime.AwardScreenTicks > 0);

        GD.Print($"LEVEL SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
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
                        _playerName = value;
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

    private readonly List<DirtParticle> _particles = new();
    private uint _rand = 0x9E3779B9u;
    private bool _built;

    public Vector2 Origin { get; set; } = new(35, 348);
    public bool Active { get; set; }
    public float Progress { get; set; }
    public Texture2D? Texture { get; set; }

    private float NextRand()
    {
        _rand = _rand * 1664525u + 1013904223u;
        return (_rand >> 8) / 16777216f;
    }

    private void Build()
    {
        _built = true;
        _particles.Clear();
        var accum = 0f;
        for (var frame = 0; frame < SystemFrames; frame++)
        {
            var t = frame / (float)(SystemFrames - 1);
            // spawnRate track is 200/s at t=0 falling linearly to 100/s at t=1.
            accum += (200f - 100f * t) * 0.01f;
            while (accum >= 1f)
            {
                accum -= 1f;
                _particles.Add(CreateParticle(frame, t));
            }
        }
    }

    private DirtParticle CreateParticle(int birthFrame, float t)
    {
        var center = Origin + new Vector2(740f * t, 30f * (1f - t));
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

        foreach (var particle in _particles)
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
/// 胜利奖励卡包拾取粒子（source-r5 §8 + decoded Starburst/Award definitions）：
/// - PARTICLE_STARBURST = Starburst.xml：3 个 emitter（25 橙星 / 20 白星 / 5 星芒），
///   寿命 50 tick，launchSpeed 500..1800 → 5..18 px/tick，半径 1..75，friction 0.05/ tick，
///   y 加速度 0.005/tick，spin ±720°/tick 渐降到 ±90，additive；
///   系统在 (coin.x+30, coin.y+30)、order=coin+1。
/// - PARTICLE_SEED_PACKET_PICKUP = Award.xml：AwardRay1..8（AwardRays1/2 交替，
///   additive，寿命 1500，scale 0.4→10，spin −41..−70°/tick），attached 到卡包中心、
///   order=coin−1。AwardGlow/AwardFlash 发射器已解码但 systemDuration 语义未定，
///   本轮不伪造其数值（见报告）。
/// 纯 tick 驱动，30/60 fps 与 SeekTo 结果一致。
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

    private readonly Mt19937 _rng = new(0x5EED5EEDu);
    private readonly List<StarParticle> _stars = new();
    private readonly List<RayParticle> _rays = new();
    private int _startTick;

    public void Start(Vector2 systemCenter, int startTick)
    {
        _startTick = startTick;
        _stars.Clear();
        _rays.Clear();

        // Starburst.xml emitter 0/1/2 -> spawnMinActive 25/20/5 at t=0.
        for (var i = 0; i < 25; i++)
            _stars.Add(CreateStar(0, systemCenter));
        for (var i = 0; i < 20; i++)
            _stars.Add(CreateStar(1, systemCenter));
        for (var i = 0; i < 5; i++)
            _stars.Add(CreateStar(2, systemCenter));

        // AwardRay1..8: spawnMinActive 1 at t=0.02 and 4 at t=0.21 of the 1500-tick
        // particle life -> four births per emitter. The eight rays are laid out at
        // 45° steps (the source fan), then spin per emitter.
        for (var emitter = 0; emitter < 8; emitter++)
        {
            var bright = 0.1f + emitter % 4 * 0.1f;
            foreach (var birth in new[] { 30, 120, 220, 315 })
            {
                _rays.Add(new RayParticle
                {
                    Emitter = emitter,
                    BirthTick = birth,
                    Spin = Mathf.DegToRad(emitter * 45f),
                    SpinSpeed = Mathf.DegToRad(-41f - (float)_rng.NextFloatRange(29f)),
                    Brightness = bright,
                });
            }
        }

        GD.Print($"LEVEL award particles start star={_stars.Count} rays={_rays.Count} tick={startTick}");
    }

    private StarParticle CreateStar(int emitter, Vector2 center)
    {
        var angle = (float)_rng.NextFloatRange(Mathf.Tau);
        var radius = 1f + (float)_rng.NextFloatRange(74f);
        var speed = (500f + (float)_rng.NextFloatRange(1300f)) * 0.01f;
        // sp=0 spinSpeed random 720..-720 (per tick); at t=0.8 random -90..90.
        var spinStart = Mathf.DegToRad(-720f + (float)_rng.NextFloatRange(1440f));
        var spinEnd = Mathf.DegToRad(-90f + (float)_rng.NextFloatRange(180f));
        return new StarParticle
        {
            Emitter = emitter,
            Position = center + new Vector2(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius),
            Velocity = new Vector2(Mathf.Sin(angle) * speed, Mathf.Cos(angle) * speed),
            Spin = (float)_rng.NextFloatRange(Mathf.Tau), // PARTICLE_RANDOM_LAUNCH_SPIN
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

    public void DrawRays(CanvasItem canvas, int nowTick, Vector2 center,
        Texture2D? rays1, Texture2D? rays2)
    {
        if (rays1 == null && rays2 == null)
            return;
        foreach (var ray in _rays)
        {
            var age = nowTick - _startTick - ray.BirthTick;
            if (age < 0 || age >= ray.Life)
                continue;
            var t = age / (ray.Life - 1f);
            var scale = t < 0.1f ? Mathf.Lerp(0.4f, 10f, t / 0.1f) : 10f;
            var alpha = t < 0.5f ? Mathf.Lerp(0.7f, 0.9f, t / 0.5f) : 0.9f;
            var texture = ray.Emitter is 2 or 3 or 6 or 7 ? rays2 : rays1;
            if (texture == null)
                continue;
            var tint = new Color(ray.Brightness, ray.Brightness, ray.Brightness, alpha);
            var width = texture.GetWidth() * scale;
            var height = texture.GetHeight() * scale;
            canvas.DrawSetTransform(center, ray.Spin + ray.SpinSpeed * age, Vector2.One);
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
            // position. At most 50 steps, so a closed-form loop is cheap.
            var x = star.Position.X;
            var y = star.Position.Y;
            var vx = star.Velocity.X;
            var vy = star.Velocity.Y;
            var spin = star.Spin;
            var t = age / (star.Life - 1f);
            for (var step = 0; step <= age; step++)
            {
                var u = star.Life <= 1 ? 0f : step / (star.Life - 1f);
                var spinSpeed = u <= 0.8f
                    ? Mathf.Lerp(star.SpinStart, star.SpinEnd, u / 0.8f)
                    : star.SpinEnd;
                spin += spinSpeed;
                vx *= 0.95f;       // FIELD_FRICTION 5%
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
    public Texture2D? Texture { get; set; }

    public override void _Draw()
    {
        if (Source == null)
            return;
        foreach (var projectile in Source())
        {
            if (Texture != null)
                DrawTextureRect(Texture, new Rect2(projectile.X, projectile.Y, 28f, 28f), false);
            else
                DrawCircle(new Vector2(projectile.X, projectile.Y), 8f, new Color(0.55f, 0.9f, 0.2f));
        }
    }
}
