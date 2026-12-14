using System.Globalization;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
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
    private static readonly Rect2 MenuRect = new(681, 0, 117, 28);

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
    private LevelDrawLayer _overlayLayer = null!;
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
    private int _sunFlashCounter;
    private bool _mute;
    private int _maxFps = 60;
    private int _selftestFailures;
    private int _selftestPasses;
    private bool _screenshotSaved;
    private int _screenshotDelayFrames = 4;

    public override void _Ready()
    {
        Name = "LevelScene";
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
        AddChild(_decorLayer);

        _entityRoot = new Node2D { Name = "EntityRoot", ZIndex = 5 };
        AddChild(_entityRoot);
        _entityLayer = new Node2D { Name = "EntityLayer" };
        _entityRoot.AddChild(_entityLayer);
        // Original render order: projectile 305000 > zombie 303000 > plant 302000.
        // EntityRoot Z=5, actor battle Z=row*10+kind, so 44 keeps projectiles above
        // actors and below HUD (50).
        _projectileLayer = new LevelProjectileLayer { Name = "ProjectileLayer", ZIndex = 44 };
        _entityRoot.AddChild(_projectileLayer);
        _sunLayer = new Node2D { Name = "SunLayer", ZIndex = 20 };
        _entityRoot.AddChild(_sunLayer);

        _sodRollLayer = new Node2D { Name = "SodRollLayer", ZIndex = 30 };
        AddChild(_sodRollLayer);

        _sodParticles = new LevelSodParticleNode
        {
            Name = "SodParticles",
            ZIndex = 31,
            Origin = new Vector2(35f, 348f),
        };
        AddChild(_sodParticles);

        _hudLayer = new LevelDrawLayer { Name = "HudLayer", MouseFilter = MouseFilterEnum.Ignore };
        _hudLayer.ZIndex = 50;
        _hudLayer.DrawAction = DrawHud;
        AddChild(_hudLayer);

        _overlayLayer = new LevelDrawLayer { Name = "OverlayLayer", MouseFilter = MouseFilterEnum.Ignore };
        _overlayLayer.ZIndex = 60;
        _overlayLayer.DrawAction = DrawOverlay;
        AddChild(_overlayLayer);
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
        _runtime.AutoDemo = _autoDemo;
        _projectileLayer.Source = () => _runtime.Projectiles;
        _projectileLayer.Texture = _assets.Texture("ProjectilePea.png");
        BuildMowerNodes();
        BuildSodRollNode();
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
        if (!_paused)
            _runtime.Advance(delta);
        if (_sunFlashCounter > 0)
            _sunFlashCounter--;
        if (_autoChooser && _runtime.Phase == LevelPhase.Chooser)
            ConfirmChooser(AllChooserPool());
        _entityRoot.Position = new Vector2(-_runtime.CameraX, 0f);
        UpdateDecorNodes();
        SyncSunViews();
        _projectileLayer.QueueRedraw();
        _stageLayer.QueueRedraw();
        _mowerShadowLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
        _overlayLayer.QueueRedraw();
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
            // Reanim content extends ~60 px to the right of the transform origin. Shift
            // the node so the visible car front ends near x=-15 and never covers grass.
            player.Position = new Vector2(drawX - camera - 26f, drawY + 10f);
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
            if (_sodRoll != null)
            {
                var cap = _sodRoll.GetTrackPointGlobal("SodRollCap");
                var roll = _sodRoll.GetTrackPointGlobal("SodRoll");
                _sodParticles.Emitter = new Vector2(roll.X + 8f, cap.Y - 35f);
            }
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
            // Collected sun must be visible above the seed bank while it flies to
            // (15,0); falling/landed suns stay below the HUD but above lawn actors.
            view.ZIndex = sun.Collected ? 80 : 20;
            if (sun.Collected)
            {
                var distance = new Vector2(sun.X, sun.Y).DistanceTo(new Vector2(15f, 0f));
                var scale = Mathf.Clamp(distance * 0.05f, 0.5f, 1.0f) * 0.9f;
                view.Scale = new Vector2(scale, scale);
            }
            else
            {
                view.Scale = new Vector2(0.9f, 0.9f);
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
        if (@event is InputEventMouseMotion motion)
        {
            _ = motion;
            _hudLayer.QueueRedraw();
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
            _paused = !_paused;
            return;
        }
        if (_paused)
        {
            _paused = false;
            return;
        }
        if (_runtime.CollectSunAt(position))
            return;

        for (var i = 0; i < _runtime.BattleCards.Count; i++)
        {
            if (!CardArtRect(i).Grow(4).HasPoint(position))
                continue;
            _runtime.SelectBattleCard(i);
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

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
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
                    _paused = !_paused;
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
                    _runtime.SelectBattleCard((int)key.Keycode - (int)Key.Key1);
                    AcceptEvent();
                }
                break;
            }
            case Key.Space:
            case Key.Enter:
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
                var reveal = LevelSceneMath.SodRevealWidth(progress, width);
                // Keep the hard clip edge under the SodRollCap (roll middle) so the
                // original reanim covers the seam.
                if (progress > 0f && _sodRoll != null && _runtime.SodRollVisible)
                {
                    var rollX = _sodRoll.GetTrackPointGlobal("SodRoll").X;
                    if (rollX > row.X + 1f)
                        reveal = Math.Clamp(rollX + 10f - row.X, 0f, width);
                }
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
            var (shadowX, shadowY) = LevelSceneMath.MowerShadowAnchor(_runtime.MowerX(row), mowerY);
            var center = new Vector2(shadowX - _runtime.CameraX, shadowY);
            // PvzpDrawImageCelCenterScaledF: source anchor is the center of plantshadow.png.
            var size = new Vector2(86f, 36f);
            if (shadow != null)
                canvas.DrawTextureRect(shadow, new Rect2(center - size * 0.5f, size), false,
                    new Color(0f, 0f, 0f, 0.38f));
            else
                canvas.DrawCircle(center, 18, new Color(0f, 0f, 0f, 0.28f));
        }
    }

    // ---------------------------------------------------------------------
    // HUD / overlays
    // ---------------------------------------------------------------------
    private readonly record struct CardHudState(string SeedId, int Cost, int Cooldown, int Recharge, int SelectIndex);

    private int ActiveCardCount => _runtime.Phase == LevelPhase.Battle && _runtime.BattleCards.Count > 0
        ? _runtime.BattleCards.Count
        : ActiveCards().Count;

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
                var shadow = new Rect2(art.Position + new Vector2(2, 3), art.Size);
                if (shadow.End.Y <= 87 + bankOffset)
                    canvas.DrawRect(shadow, new Color(0f, 0f, 0f, 0.28f));

                var packet = CardPacket(card.SeedId);
                if (packet != null)
                {
                    canvas.DrawTextureRect(packet, art, false);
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

                if (card.Cooldown > 0 && card.Recharge > 0)
                {
                    var ratio = card.Cooldown / (float)card.Recharge;
                    var darkHeight = Mathf.Clamp(68f * ratio + 2f, 0f, 70f);
                    canvas.DrawRect(new Rect2(art.Position.X, art.Position.Y, art.Size.X, darkHeight),
                        new Color(0f, 0f, 0f, 0.55f));
                }
                else if (_runtime.Phase == LevelPhase.Battle && _runtime.Sun < card.Cost)
                {
                    canvas.DrawRect(art, new Color(0.04f, 0.08f, 0.18f, 0.38f));
                }

                if (card.SelectIndex >= 0 && _runtime.SelectedCard == card.SelectIndex)
                    canvas.DrawRect(art.Grow(1), new Color(1f, 0.92f, 0.35f, 0.8f), false, 2);
            }

            if (_fontSun != null)
            {
                var sun = _runtime.Phase == LevelPhase.Battle ? _runtime.Sun : _plan.StartingSun;
                _fontSun.DrawCentered(canvas, sun.ToString(CultureInfo.InvariantCulture),
                    new Vector2(SeedBankX + 34, 78 + bankOffset), 1.0f,
                    _sunFlashCounter > 0 ? new Color(0.75f, 0f, 0f) : Colors.Black);
            }

            DrawMenuButton(canvas);
        }

        if (_runtime.Phase != LevelPhase.Battle)
        {
            DrawPauseOverlay(canvas);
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
                DrawPauseOverlay(canvas);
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
        DrawPauseOverlay(canvas);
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

    private void DrawPauseOverlay(CanvasItem canvas)
    {
        if (!_paused)
            return;
        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, 0.55f));
        _fontHint?.DrawCenteredWithOutline(canvas, _loc.Text("PAUSED", "PAUSED"),
            new Vector2(400, 280), 1.0f, UiCream, Colors.Black, 3);
        _fontSmall?.DrawCentered(canvas, _loc.Text("CLICK_TO_RESUME", "Click to resume"),
            new Vector2(400, 330), 0.8f, UiCream);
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
            return _assets.Texture(overrideName);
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
            return;
        }
        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, 0.72f));
        _fontHint?.DrawCenteredWithOutline(canvas, fallback, new Vector2(400, 280), 0.9f,
            UiCream, Colors.Black, 3);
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
                canvas.DrawRect(cell.Grow(-2), new Color(1f, 0.92f, 0.35f, 0.9f), false, 2);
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
        var center = new Vector2(ready.X, ready.Y);
        var phase = elapsed switch
        {
            < 600 => 0,
            < 1200 => 1,
            _ => 2,
        };
        if (_loc.IsChinese)
        {
            // Chinese mode: no English READY/SET/PLANT reanim. Main word cn-like font,
            // subtitle in the small Chinese font; never both languages.
            var words = new[] { "准备", "安放", "种植" };
            _fontHint?.DrawCenteredWithOutline(canvas, words[phase], center, 1.5f,
                new Color(0.92f, 0.10f, 0.08f), Colors.Black, 3);
            if (_fontSmall != null && !string.IsNullOrEmpty(ready.TextZh))
                _fontSmall.DrawCenteredWithOutline(canvas, ready.TextZh,
                    new Vector2(center.X, ready.SubtitleY), 1.35f, UiCream, Colors.Black, 2);
            return;
        }

        var bannerName = phase switch
        {
            0 => ready.BannerReady,
            1 => ready.BannerSet,
            _ => ready.BannerPlant,
        };
        var banner = _assets.Texture(bannerName);
        if (banner != null)
        {
            canvas.DrawTextureRect(banner,
                new Rect2(center.X - banner.GetWidth() * 0.5f, center.Y - banner.GetHeight() * 0.5f,
                    banner.GetWidth(), banner.GetHeight()), false);
        }
        else
        {
            var english = new[] { "READY!", "SET!", "PLANT!" };
            _fontHint?.DrawCenteredWithOutline(canvas, english[phase], center, 1f,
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
        Check("card shadow fits inside 87 px bank",
            CardArtRect(0).Position.Y + 8 + CardArtRect(0).Size.Y <= 87.01f);

        _runtime.TriggerHugeWave();
        Check("hugewave cue persistent recorded", _audio.CueLog.Contains("persistent:hugewave") && _runtime.HugeWaveCueCount == 1);

        _runtime.SeekTo(7000);
        Check("lawn lay phase after intro", _runtime.Phase == LevelPhase.LawnLay);
        Check("sod progress 50% at tick 7000", Math.Abs(_runtime.SodProgress - 0.5f) < 0.001f);
        Check("mower row2 enters at tick 8200", Math.Abs(_runtime.MowerStartTick(2) - 8200f) < 0.5f);
        Check("SodRoll visible while rolling", _runtime.SodRollVisible);
        Check("seed bank still hidden during sod", _runtime.SeedBankSlideOffsetY < -1f);
        Check("mower hidden during sod", !_runtime.IsMowerVisible(2));

        _runtime.SeekTo(8300);
        Check("seed bank slid in", Math.Abs(_runtime.SeedBankSlideOffsetY) < 0.01f);
        Check("mower rolling in", _runtime.IsMowerVisible(2) &&
            Math.Abs(_runtime.MowerX(2) - LevelSceneMath.MowerIntroX(8300, 8200)) < 0.01f);
        Check("sod complete", Math.Abs(_runtime.SodProgress - 1f) < 0.001f);

        Check("story label resolves", !string.IsNullOrWhiteSpace(_runtime.HouseLabel));
        Check("ready banner is a design override for 1-1",
            _definition.ReadySetPlant is { Enabled: true } readyOverride &&
            readyOverride.TextZh.Contains("准备", StringComparison.Ordinal) &&
            readyOverride.TextEn.Contains("READY", StringComparison.Ordinal));
        Check("ready banner assets present",
            _assets.Texture(_definition.ReadySetPlant!.BannerReady) != null &&
            _assets.Texture(_definition.ReadySetPlant.BannerSet) != null &&
            _assets.Texture(_definition.ReadySetPlant.BannerPlant) != null);

        _runtime.SeekTo(_runtime.ReadySetPlantStartTick + 200);
        Check("ready phase before battle", _runtime.Phase == LevelPhase.ReadySetPlant);
        Check("ready banner visible", _runtime.ReadyBannerVisible);
        Check("ready set plant sound played",
            _audio.CueLog.Any(cue => cue.Contains("readysetplant", StringComparison.OrdinalIgnoreCase)));
        _runtime.SeekTo(_runtime.BattleStartTick + 100);
        Check("battle phase", _runtime.Phase == LevelPhase.Battle);
        Check("tutorial starts PICK_UP with specific hint",
            _runtime.TutorialStage == LevelTutorialStage.PickUp &&
            _runtime.TutorialHintKey == "ADVICE_CLICK_PEASHOOTER");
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
        Check("tutorial reaches COMPLETED without looping hint",
            _runtime.TutorialStage == LevelTutorialStage.Completed &&
            _runtime.TutorialHintKey == "ADVICE_ZOMBIE_ONSLAUGHT");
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
        for (var i = 0; i < 120 && _runtime.Sun == sunBefore; i++)
            _runtime.Step();
        Check("sun arrives then adds money", _runtime.Sun >= sunBefore + 25);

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
/// 铺草粒子：原版 PARTICLE_SOD_ROLL 在 TOP order1；emitter 随 mSodPosition 从
/// (35,348) 向右移动（systemField x 0..740, y +30..0），粒子落在卷起的草皮上。
/// </summary>
public partial class LevelSodParticleNode : Node2D
{
    private static readonly Vector2[] Offsets =
    {
        new(0, -28), new(5, -20), new(9, -12), new(12, -2), new(3, -35), new(7, 4),
        new(14, -6), new(18, -18), new(2, -8), new(10, 8), new(16, 2), new(6, -24),
    };

    public Vector2 Origin { get; set; } = new(35, 348);
    public Vector2 Emitter { get; set; }
    public bool Active { get; set; }
    public float Progress { get; set; }
    public Texture2D? Texture { get; set; }

    public override void _Draw()
    {
        if (!Active)
            return;
        // Fallback only: LevelScene feeds the current SodRoll track point as Emitter,
        // so dirt stays on the brown rolled strip and never on the revealed lawn.
        var emitter = Emitter != Vector2.Zero
            ? Emitter
            : new Vector2(Origin.X + Progress * 740f + 28f, Origin.Y + (1f - Progress) * 30f);
        for (var i = 0; i < Offsets.Length; i++)
        {
            var phase = (Progress * 9f + i * 0.37f) % 1f;
            var position = emitter + Offsets[i] - new Vector2(phase * 4f, phase * 18f);
            var alpha = 0.45f + (1f - phase) * 0.55f;
            var cel = ((int)(Progress * 48f) + i) % 8;
            if (Texture != null)
            {
                DrawTextureRectRegion(Texture, new Rect2(position.X - 16f, position.Y - 16f, 32f, 32f),
                    new Rect2(cel * 40f, 0f, 40f, 40f), new Color(1f, 1f, 1f, alpha));
            }
            else
            {
                DrawCircle(position, 3f, new Color(0.46f, 0.34f, 0.18f, alpha));
            }
        }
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
                DrawTextureRect(Texture, new Rect2(projectile.X - 14f, projectile.Y - 14f, 28f, 28f), false);
            else
                DrawCircle(new Vector2(projectile.X, projectile.Y), 8f, new Color(0.55f, 0.9f, 0.2f));
        }
    }
}
