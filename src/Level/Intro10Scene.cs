using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// 1-0 特殊可玩过场场景（独立于 1-1 LevelScene）。
///
/// 0..12s: 复用已验收 StartupIntroOverlay 的 presents / logo / board3 + pool / pan / flash / fade；
/// 原版 LoadIntroBoard 的已实现子集在此阶段待机展示（P_01×4 + Z_01×8，非 preview，AI 关闭）。
/// 12s: 释放 overlay，镜头回到 camera 0，激活已布置演员；玩家可继续种 P_01、放 Z_01 并真实战斗。
/// Enter/继续按钮 -> StartupTransition.CompleteIntro10(nextLevel)，进入 1-1。
/// 不改 LevelScene / LevelRuntime / 菜单；1-1 的流程与存档续玩不受影响。
/// </summary>
public partial class Intro10Scene : Control, IActorSceneHost
{
    private const int ReferenceWidth = 800;
    private const int ReferenceHeight = 600;
    private static readonly Rect2 CardRect = new(98f, 8f, 50f, 70f);
    private static readonly Rect2 DeployRect = new(646f, 10f, 144f, 30f);
    private static readonly Rect2 NextRect = new(646f, 45f, 144f, 28f);
    private static readonly Color InkCream = new(1f, 0.96f, 0.82f);
    private static readonly Color InkGold = new(1f, 0.84f, 0.25f);
    private static readonly Color InkGreen = new(0.55f, 0.95f, 0.42f);
    private static readonly Color BarBackground = new(0.055f, 0.075f, 0.055f, 0.88f);
    private static readonly Color PanelEdge = new(0.85f, 0.76f, 0.48f, 0.9f);

    private enum ToolMode
    {
        None,
        Plant,
        Zombie,
    }

    private Intro10Definition _data = null!;
    private LevelAssets _assets = null!;
    private ActorSceneBridge _bridge = null!;
    private TerrainKind _terrainKind = TerrainKind.Pool;
    private int _rows = 6;

    private LevelDrawLayer _stageLayer = null!;
    private LevelDrawLayer _hudLayer = null!;
    private Node2D _entityRoot = null!;
    private Node2D _entityLayer = null!;
    private LevelProjectileLayer _projectileLayer = null!;

    private StartupAssets? _startupAssets;
    private StartupIntroOverlay? _cutsceneOverlay;
    private MenuFont? _fontUi;
    private MenuFont? _fontSmall;
    private MenuFont? _fontTitle;
    private Texture2D? _stageBackground;
    private Texture2D? _poolTexture;
    private Texture2D? _peaTexture;
    private Texture2D? _packetTexture;

    private readonly SimClock _clock = new();
    private readonly Mt19937 _rng = new(0x1A10u);
    private readonly List<BattleProjectile> _projectiles = new();
    private readonly List<ActorSceneHandle> _preludeHandles = new();
    private readonly HashSet<int> _headDroppedHandles = new();
    private readonly List<ActorSceneEvent> _actorEvents = new();
    private readonly HashSet<int> _knownHandles = new();

    private int _nextProjectileId = 1;
    private float _cutsceneElapsed;
    private float _playableElapsed;
    private bool _playable;
    private bool _defeated;
    private bool _finished;
    private int _sun;
    private ToolMode _mode = ToolMode.None;
    private int _plantCooldownTicks;
    private int _zombieCooldownTicks;
    private string _toast = string.Empty;
    private int _toastTicks;
    private Vector2 _mousePosition = new(-1f, -1f);
    private bool _mouseInside;

    private bool _selfTest;
    private bool _autoDemo;
    private bool _autoDemoFired;
    private bool _startPlayable;
    private bool _mute;
    private int _maxFps = 60;
    private float _autoAdvanceSeconds = -1f;
    private string _startPhase = string.Empty;
    private string? _dataFile;
    private string _screenshotPath = string.Empty;
    private int _screenshotDelayFrames = 4;
    private bool _screenshotSaved;
    private bool _keepOpen;
    private ulong _frames;

    private int _selftestPasses;
    private int _selftestFailures;
    private int _plantPlacements;
    private int _zombieSpawns;
    private int _shotsFired;
    private int _hits;
    private int _damageEvents;
    private int _resets;
    private int _playerFacingShots;

    public int Tick { get; private set; }
    public BoardLayout Layout => new(_terrainKind, _rows);
    public Mt19937 Rng => _rng;
    public bool IsPlayable => _playable;
    public bool IsDefeated => _defeated;
    public int Sun => _sun;
    public int ActiveActorCount => _bridge?.ActiveCount ?? 0;

    public override void _Ready()
    {
        Name = "Intro10Scene";
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        ParseArguments(OS.GetCmdlineUserArgs());
        Engine.MaxFps = _maxFps;
        StartupFrameCapture.Parse();
        if (StartupFrameCapture.Enabled)
            StartupFrameCapture.PrepareWindow();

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
        // English HUD instructions keep the Latin bitmap face even in a Chinese profile
        // (cn12/cn19 lack several ASCII punctuation glyphs); only the title uses cn hint font.
        _fontUi = _assets.Font("BrianneTod16") ?? _assets.SmallFont;
        _fontSmall = _assets.Font("BrianneTod12") ?? _fontUi ?? _assets.SmallFont;
        _fontTitle = _assets.Localization.IsChinese
            ? _assets.Localization.HintFont ?? _assets.Localization.SmallFont ?? _assets.SmallFont
            : _fontUi;
        _stageBackground = _assets.Texture(_data.Presentation.Background);
        _poolTexture = _assets.Texture(_data.Presentation.PoolImage);
        _peaTexture = _assets.Texture("ProjectilePea.png");
        _packetTexture = _assets.Texture("packet_peashooter.png");
        _bridge = new ActorSceneBridge(_assets);
        _sun = _data.StartingSun;

        EnsureLayers();
        _bridge.Initialize(_entityLayer, this);

        var initialPlayable = _startPlayable && !_selfTest;
        SpawnPrelude(initialPlayable);

        if (_selfTest)
        {
            RunSelfTest();
            return;
        }

        GD.Print($"INTRO10 ready id={_data.Id} schema={_data.SchemaVersion} terrain={_terrainKind} rows={_rows} " +
                 $"nativePlants={_data.NativePlantCount} nativeZombies={_data.NativeZombieCount} " +
                 $"activePreludePlants={_data.Plants.Count} activePreludeZombies={_data.Zombies.Count} " +
                 $"deferredPlants={_data.Deferred.Plants.Count} deferredZombies={_data.Deferred.Zombies.Count} " +
                 $"sourcePreUpdateTicks={_data.Intro.PreUpdateTicks} idleStaging=true startPlayable={initialPlayable} fps={_maxFps}");

        if (initialPlayable)
        {
            EnterPlayable("args");
            return;
        }

        StartCutsceneOverlay();
    }

    private void EnsureLayers()
    {
        _stageLayer = new LevelDrawLayer
        {
            Name = "StageLayer",
            ZIndex = 0,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            DrawAction = DrawStage,
        };
        AddChild(_stageLayer);

        _entityRoot = new Node2D { Name = "EntityRoot", ZIndex = 5, Visible = false };
        AddChild(_entityRoot);
        _entityLayer = new Node2D { Name = "EntityLayer" };
        _entityRoot.AddChild(_entityLayer);
        _projectileLayer = new LevelProjectileLayer
        {
            Name = "ProjectileLayer",
            ZIndex = 100,
            Source = () => _projectiles,
            Texture = _peaTexture,
        };
        _entityRoot.AddChild(_projectileLayer);

        _hudLayer = new LevelDrawLayer
        {
            Name = "HudLayer",
            ZIndex = 300,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            DrawAction = DrawHud,
        };
        AddChild(_hudLayer);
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
        _cutsceneOverlay = new StartupIntroOverlay
        {
            Name = "CutsceneOverlay",
            Position = Vector2.Zero,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            ZIndex = 0,
        };
        _cutsceneOverlay.Initialize(_startupAssets, playerName);
        _cutsceneOverlay.Completed = () =>
        {
            if (!_playable)
                EnterPlayable("overlay_complete");
        };
        AddChild(_cutsceneOverlay);
        GD.Print($"INTRO10 cutscene overlay owner=Intro10Scene player={playerName} " +
                 $"boardVisibleMs={_data.Intro.BoardVisibleMs} playableStartMs={_data.Playable.StartMs} " +
                 $"preludeActors={_data.Plants.Count + _data.Zombies.Count} aiEnabled=false");
    }

    private void SpawnPrelude(bool active)
    {
        _preludeHandles.Clear();
        _knownHandles.Clear();
        var spawnedPlants = 0;
        var spawnedZombies = 0;
        foreach (var plant in _data.Plants)
        {
            var x = BoardGeometry.GridToPixelX(plant.GridX);
            var y = BoardGeometry.GridToPixelY(0, plant.GridY, _terrainKind) - 3f;
            var handle = _bridge.Spawn(new ActorSpawnRequest(plant.ActorId, x, y, plant.GridY, active, false,
                string.Empty, Array.Empty<string>()));
            if (handle.Id == 0)
                continue;
            _preludeHandles.Add(handle);
            _knownHandles.Add(handle.Id);
            spawnedPlants++;
        }
        foreach (var zombie in _data.Zombies)
        {
            var y = BoardGeometry.GridToPixelY(0, zombie.Row, _terrainKind) - 40f;
            var handle = _bridge.Spawn(new ActorSpawnRequest(zombie.ActorId, zombie.X, y, zombie.Row, active, false,
                string.Empty, Array.Empty<string>()));
            if (handle.Id == 0)
                continue;
            _preludeHandles.Add(handle);
            _knownHandles.Add(handle.Id);
            spawnedZombies++;
        }
        GD.Print($"INTRO10 prelude spawned plants={spawnedPlants}/{_data.Plants.Count} " +
                 $"zombies={spawnedZombies}/{_data.Zombies.Count} active={active} handles={_preludeHandles.Count}");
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

    private void EnterPlayable(string reason)
    {
        if (_playable || _finished)
            return;
        _playable = true;
        if (_cutsceneOverlay != null)
        {
            _cutsceneOverlay.Visible = false;
            _cutsceneOverlay.QueueFree();
            _cutsceneOverlay = null;
        }
        _entityRoot.Visible = true;
        _entityRoot.Position = Vector2.Zero;
        _stageLayer.Visible = true;
        _hudLayer.Visible = true;
        foreach (var handle in _preludeHandles)
            _bridge.SetAiEnabled(handle, true);
        _playableElapsed = 0f;
        _autoDemoFired = false;
        _mode = ToolMode.None;
        _plantCooldownTicks = 0;
        _zombieCooldownTicks = 0;
        _defeated = false;
        _toast = string.Empty;
        _toastTicks = 0;
        if (!_selfTest)
            _clock.Reset();
        Tick = 0;
        _playerFacingShots = 0;
        GD.Print($"INTRO10 playable start reason={reason} cutsceneMs={(int)MathF.Round(_cutsceneElapsed * 1000f)} " +
                 $"sun={_sun} preludeActors={_preludeHandles.Count} mode=none fps={_maxFps}");
        QueueRedraw();
        _stageLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
        StartupFrameCapture.Mark("intro10_playable");
    }

    public override void _Process(double delta)
    {
        _frames++;
        if (_finished)
            return;

        if (!_playable)
        {
            // StartupIntroOverlay owns StartupFrameCapture.Tick while it is the visible cutscene.
            _cutsceneElapsed += (float)delta;
            UpdateCutsceneActors();
            if (_cutsceneElapsed * 1000f >= _data.Playable.StartMs)
                EnterPlayable("timeline");
            return;
        }

        StartupFrameCapture.Tick(this, delta);
        _playableElapsed += (float)delta;
        if (_toastTicks > 0)
            _toastTicks--;
        if (!_defeated)
            _clock.Advance(delta, _ => StepPlayableTick());
        UpdateAutoDemo(delta);
        UpdateMouseHover();
        _projectileLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
        _stageLayer.QueueRedraw();
        StartupFrameCapture.Mark(_defeated ? "intro10_defeated" : "intro10_playable");
        TryCaptureScreenshot();
    }

    private void UpdateCutsceneActors()
    {
        var ms = _cutsceneElapsed * 1000f;
        var boardVisible = ms >= _data.Intro.BoardVisibleMs && ms < _data.Intro.PlayableStartMs;
        if (_entityRoot.Visible != boardVisible)
            _entityRoot.Visible = boardVisible;
        if (boardVisible)
            _entityRoot.Position = new Vector2(PanXForMs(ms), 0f);
    }

    private void StepPlayableTick()
    {
        if (_defeated || _finished)
            return;
        Tick++;
        if (_plantCooldownTicks > 0)
            _plantCooldownTicks--;
        if (_zombieCooldownTicks > 0)
            _zombieCooldownTicks--;
        _bridge.Tick(Tick);
        UpdateProjectiles();
        CheckDefeat();
        if (Tick == 1 || Tick % 100 == 0)
            GD.Print($"INTRO10 tick={Tick} plants={AlivePlantCount} zombies={AliveZombieCount} " +
                     $"projectiles={_projectiles.Count} shots={_shotsFired} hits={_hits} sun={_sun}");
    }

    private void UpdateProjectiles()
    {
        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            var projectile = _projectiles[i];
            var x = projectile.X + projectile.VelocityX;
            if (x > 900f || x < -80f)
            {
                _projectiles.RemoveAt(i);
                continue;
            }

            var peaFamily = ProjectileCollision.IsPeaFamily(projectile.ProjectileId);
            ActorSnapshot? hit = null;
            foreach (var snapshot in _bridge.SnapshotActors())
            {
                if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.Row != projectile.Row)
                    continue;
                if (!ProjectileCollision.OverlapsZombieBody(x, snapshot.X, peaFamily))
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
            var shadowY = ProjectileShadow.StepShadowY(projectile.ShadowY, projectile.X, x, projectile.Row, _terrainKind);
            _projectiles[i] = projectile with { X = x, ShadowY = shadowY };
        }
    }

    private void CheckDefeat()
    {
        foreach (var snapshot in _bridge.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            if (snapshot.X > -30f)
                continue;
            _defeated = true;
            _mode = ToolMode.None;
            _toast = string.Empty;
            _toastTicks = 0;
            GD.Print($"INTRO10 defeated handle={snapshot.Handle} x={snapshot.X:F1} row={snapshot.Row} tick={Tick}");
            break;
        }
    }

    public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;

    public void SpawnProjectile(ActorProjectileRequest request)
    {
        var shadowY = ProjectileShadow.InitialShadowY(request.X, request.Row, _terrainKind);
        var highGround = ProjectileShadow.IsHighGround(_terrainKind, request.X, request.Row);
        _projectiles.Add(new BattleProjectile(_nextProjectileId++, request.ProjectileId, request.X, request.Y,
            request.Row, request.VelocityX, request.Damage, shadowY, highGround));
        _shotsFired++;
    }

    public void Report(ActorSceneEvent sceneEvent)
    {
        _actorEvents.Add(sceneEvent);
        if (string.Equals(sceneEvent.Kind, "HeadDropped", StringComparison.Ordinal))
            _headDroppedHandles.Add(sceneEvent.ActorId);
        if (string.Equals(sceneEvent.Kind, "damage", StringComparison.Ordinal) ||
            string.Equals(sceneEvent.Kind, "Damaged", StringComparison.Ordinal))
            _damageEvents++;
    }

    public void PlayCue(string cue)
    {
        if (_mute)
            return;
        cue = cue switch
        {
            "throw" => "shoot",
            "snow_pea" => "shoot",
            _ => cue,
        };
        AudioDirector.Instance?.PlayCue(cue);
    }

    public int NextRandom(int maxExclusive) => _rng.NextBelow(maxExclusive);

    public void SpawnSun(int value, float worldX, float worldY)
    {
        _ = value;
        _ = worldX;
        _ = worldY;
    }

    private int AlivePlantCount => _bridge.SnapshotActors().Count(snapshot => snapshot.IsPlant && snapshot.IsAlive);

    private int AliveZombieCount => _bridge.SnapshotActors().Count(snapshot => snapshot.IsZombie && snapshot.IsAlive);

    private bool HasPlantAt(int gridX, int gridY, float plantX)
    {
        foreach (var snapshot in _bridge.SnapshotActors())
        {
            if (snapshot.IsPlant && snapshot.IsAlive && snapshot.Row == gridY && Math.Abs(snapshot.X - plantX) < 30f)
                return true;
        }
        return false;
    }

    private void SetToast(string message, int ticks = 160)
    {
        _toast = message;
        _toastTicks = ticks;
    }

    private void SelectMode(ToolMode mode, bool toggle = false)
    {
        if (!_playable || _defeated || _finished)
            return;
        _mode = toggle && _mode == mode ? ToolMode.None : mode;
        _hudLayer.QueueRedraw();
        _stageLayer.QueueRedraw();
    }

    public bool TryPlantAtGrid(int gridX, int gridY)
    {
        if (!_playable || _defeated || _finished)
            return false;
        if (gridX < 0 || gridX >= BoardGeometry.Columns || gridY < 0 || gridY >= _rows)
            return false;
        if (!_data.Playable.AllowAllRows && gridY is 2 or 3)
        {
            SetToast("Only land rows are available in this mode");
            return false;
        }
        if (_plantCooldownTicks > 0)
        {
            SetToast("P_01 seed packet is recharging");
            return false;
        }
        var plantX = BoardGeometry.GridToPixelX(gridX);
        if (HasPlantAt(gridX, gridY, plantX))
        {
            SetToast("That cell already has a plant");
            return false;
        }
        if (AlivePlantCount >= _data.Playable.MaxPlants)
        {
            SetToast("Plant limit reached");
            return false;
        }
        if (_sun < _data.Playable.PlantCost)
        {
            SetToast("Not enough sun for P_01");
            return false;
        }
        var rowY = BoardGeometry.GridToPixelY(0, gridY, _terrainKind);
        var handle = _bridge.Spawn(new ActorSpawnRequest(_data.Playable.PlantActor, plantX, rowY - 3f, gridY,
            true, false, string.Empty, Array.Empty<string>()));
        if (handle.Id == 0)
            return false;
        _knownHandles.Add(handle.Id);
        _sun -= _data.Playable.PlantCost;
        _plantCooldownTicks = _data.Playable.PlantCooldownTicks;
        _plantPlacements++;
        _mode = ToolMode.None;
        SetToast($"P_01 planted at ({gridX},{gridY})");
        if (!_mute) AudioDirector.Instance?.Call("PlayCue", "plant_placed");
        GD.Print($"INTRO10 plant actor={_data.Playable.PlantActor} grid=({gridX},{gridY}) x={plantX} rowY={rowY - 3f} " +
                 $"sunLeft={_sun} plants={AlivePlantCount}");
        _stageLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
        return true;
    }

    public bool SpawnZombieAt(float x, int row)
    {
        if (!_playable || _defeated || _finished)
            return false;
        if (row < 0 || row >= _rows)
            return false;
        if (_zombieCooldownTicks > 0)
        {
            SetToast("Z_01 deploy is recharging");
            return false;
        }
        if (AliveZombieCount >= _data.Playable.MaxZombies)
        {
            SetToast("Zombie limit reached");
            return false;
        }
        x = Mathf.Clamp(x, 36f, 900f);
        var rowY = BoardGeometry.GridToPixelY(0, row, _terrainKind) - 40f;
        var handle = _bridge.Spawn(new ActorSpawnRequest(_data.Playable.ZombieActor, x, rowY, row, true, false,
            string.Empty, Array.Empty<string>()));
        if (handle.Id == 0)
            return false;
        _knownHandles.Add(handle.Id);
        _zombieCooldownTicks = _data.Playable.ZombieCooldownTicks;
        _zombieSpawns++;
        SetToast($"Z_01 deployed at x={Mathf.RoundToInt(x)} row={row}");
        GD.Print($"INTRO10 deploy zombie actor={_data.Playable.ZombieActor} x={x:F1} row={row} ai=True zombies={AliveZombieCount}");
        _stageLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
        return true;
    }

    public void ResetPlayable()
    {
        if (!_playable || _finished)
            return;
        _bridge.Clear();
        _bridge.Initialize(_entityLayer, this);
        foreach (var child in _entityLayer.GetChildren())
        {
            if (child is LimbParticleNode)
                child.QueueFree();
        }
        _projectiles.Clear();
        _headDroppedHandles.Clear();
        _actorEvents.Clear();
        _knownHandles.Clear();
        _nextProjectileId = 1;
        _clock.Reset();
        Tick = 0;
        _sun = _data.StartingSun;
        _mode = ToolMode.None;
        _plantCooldownTicks = 0;
        _zombieCooldownTicks = 0;
        _defeated = false;
        _playableElapsed = 0f;
        _autoDemoFired = false;
        _toast = string.Empty;
        _toastTicks = 0;
        _resets++;
        SpawnPrelude(true);
        SetToast("1-0 reset", 120);
        GD.Print($"INTRO10 reset count={_resets} sun={_sun} actors={_bridge.ActiveCount}");
        _stageLayer.QueueRedraw();
        _hudLayer.QueueRedraw();
    }

    public void ContinueToNext(string reason)
    {
        if (_finished)
            return;
        _finished = true;
        _mode = ToolMode.None;
        GD.Print($"INTRO10 continue reason={reason} next={_data.NextLevel} tick={Tick} " +
                 $"plantsAlive={AlivePlantCount} zombiesAlive={AliveZombieCount} sun={_sun}");
        var transition = StartupTransition.Instance;
        if (transition != null)
        {
            transition.CompleteIntro10(_data.NextLevel);
            return;
        }
        GD.PrintErr("INTRO10 continue: StartupTransition autoload missing; fallback direct LevelScene");
        GetTree().ChangeSceneToFile(LevelSceneRoute.ScenePath);
    }

    private void UpdateAutoDemo(double delta)
    {
        if (!_autoDemo)
            return;
        if (!_autoDemoFired && _playableElapsed >= 0.15f)
        {
            _autoDemoFired = true;
            SelectMode(ToolMode.Plant);
            var planted = TryPlantAtGrid(1, 4);
            var zombie = SpawnZombieAt(700f, 4);
            GD.Print($"INTRO10 auto-demo actions planted={planted} deployedZombie={zombie} " +
                     $"sun={_sun} plantsAlive={AlivePlantCount} zombiesAlive={AliveZombieCount}");
        }
        if (_autoAdvanceSeconds > 0f && _playableElapsed >= _autoAdvanceSeconds)
            ContinueToNext("auto");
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
                case "auto-demo":
                    _autoDemo = true;
                    break;
                case "auto-advance":
                    _autoAdvanceSeconds = 4f;
                    if (!string.IsNullOrWhiteSpace(value) &&
                        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var advance))
                        _autoAdvanceSeconds = Mathf.Clamp(advance, 0.05f, 60f);
                    break;
                case "start-phase":
                    _startPhase = value.Trim().ToLowerInvariant();
                    if (_startPhase == "playable")
                        _startPlayable = true;
                    break;
                case "skip-intro":
                    _startPlayable = true;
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
            if (image.GetWidth() != ReferenceWidth || image.GetHeight() != ReferenceHeight)
                image.Resize(ReferenceWidth, ReferenceHeight, Image.Interpolation.Bilinear);
            var path = ToAbsolutePath(_screenshotPath);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var error = image.SavePng(path);
            GD.Print($"INTRO10 screenshot {path} result={error}");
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

    // --------------------------------------------------------------------- input

    public override void _GuiInput(InputEvent @event)
    {
        if (!_playable || _finished)
            return;
        if (@event is InputEventMouseMotion motion)
        {
            _mousePosition = motion.Position;
            _mouseInside = true;
            UpdateMouseHover();
            return;
        }
        if (@event is not InputEventMouseButton button || !button.Pressed)
            return;
        if (button.ButtonIndex == MouseButton.Left)
        {
            HandleLeftClick(button.Position);
            AcceptEvent();
        }
        else if (button.ButtonIndex == MouseButton.Right)
        {
            HandleRightClick(button.Position);
            AcceptEvent();
        }
    }

    private void HandleLeftClick(Vector2 point)
    {
        if (CardRect.Grow(4f).HasPoint(point))
        {
            SelectMode(ToolMode.Plant, toggle: true);
            return;
        }
        if (DeployRect.HasPoint(point))
        {
            SelectMode(ToolMode.Zombie, toggle: true);
            return;
        }
        if (NextRect.HasPoint(point))
        {
            ContinueToNext("click");
            return;
        }
        if (_defeated)
            return;
        if (_mode == ToolMode.Plant)
        {
            if (TryGridFromPoint(point, out var gridX, out var gridY))
                TryPlantAtGrid(gridX, gridY);
            else
                _mode = ToolMode.None;
            return;
        }
        if (_mode == ToolMode.Zombie)
        {
            if (TryZombiePoint(point, out var x, out var row))
            {
                SpawnZombieAt(x, row);
                _mode = ToolMode.None;
            }
            else
            {
                _mode = ToolMode.None;
            }
            return;
        }
        SetToast("Choose P_01 card [1] then a lawn cell, or right-click to deploy Z_01");
    }

    private void HandleRightClick(Vector2 point)
    {
        if (_defeated || _finished)
            return;
        if (!TryZombiePoint(point, out var x, out var row))
            return;
        if (SpawnZombieAt(x, row))
            _mode = ToolMode.None;
    }

    private bool TryGridFromPoint(Vector2 point, out int gridX, out int gridY)
    {
        gridX = BoardGeometry.PixelToGridX((int)point.X);
        gridY = BoardGeometry.PixelToGridY((int)point.X, (int)point.Y, _terrainKind, _rows);
        if (point.Y < BoardGeometry.LawnYMin || point.X < BoardGeometry.LawnXMin)
            return false;
        return gridX >= 0 && gridX < BoardGeometry.Columns && gridY >= 0 && gridY < _rows;
    }

    private bool TryZombiePoint(Vector2 point, out float x, out int row)
    {
        x = Mathf.Clamp(point.X, 36f, 790f);
        row = -1;
        if (point.Y < BoardGeometry.LawnYMin || point.Y >= BoardGeometry.LawnYMin + _rows * BoardGeometry.RowHeightPool)
            return false;
        row = Mathf.Clamp((int)((point.Y - BoardGeometry.LawnYMin) / BoardGeometry.RowHeightPool), 0, _rows - 1);
        return true;
    }

    private void UpdateMouseHover()
    {
        if (!_playable || _finished)
            return;
        _mousePosition = GetLocalMousePosition();
        _mouseInside = new Rect2(0f, 0f, ReferenceWidth, ReferenceHeight).HasPoint(_mousePosition);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (!_playable)
        {
            if (key.Keycode is Key.Enter or Key.KpEnter or Key.Space or Key.Escape)
            {
                EnterPlayable("key:" + key.Keycode);
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (_finished)
            return;
        switch (key.Keycode)
        {
            case Key.Key1:
                SelectMode(ToolMode.Plant);
                break;
            case Key.Key2:
                SelectMode(ToolMode.Zombie);
                break;
            case Key.Escape:
                _mode = ToolMode.None;
                _hudLayer.QueueRedraw();
                _stageLayer.QueueRedraw();
                break;
            case Key.R:
                ResetPlayable();
                break;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                ContinueToNext("key:" + key.Keycode);
                break;
            default:
                return;
        }
        GetViewport().SetInputAsHandled();
    }

    // --------------------------------------------------------------------- drawing

    private void DrawStage(CanvasItem canvas)
    {
        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), Colors.Black);
        var presentation = _data.Presentation;
        if (_stageBackground != null)
            canvas.DrawTexture(_stageBackground, new Vector2(presentation.BackgroundOffsetX, presentation.BackgroundOffsetY));
        else
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.32f, 0.42f, 0.22f));
        if (_poolTexture != null)
            canvas.DrawTextureRect(_poolTexture,
                new Rect2(presentation.PoolX, presentation.PoolY, presentation.PoolWidth, presentation.PoolHeight), false);
        else
            canvas.DrawRect(new Rect2(presentation.PoolX, presentation.PoolY, presentation.PoolWidth, presentation.PoolHeight),
                new Color(0.18f, 0.55f, 0.78f, 0.8f));

        if (!_playable)
            return;

        // Optional placement guides sit under the actors (stage z0 < entity z5).
        if (_mode != ToolMode.None)
        {
            for (var column = 0; column <= BoardGeometry.Columns; column++)
            {
                var x = BoardGeometry.LawnXMin + column * BoardGeometry.ColumnWidth;
                canvas.DrawLine(new Vector2(x, BoardGeometry.LawnYMin), new Vector2(x, BoardGeometry.LawnYMin + _rows * BoardGeometry.RowHeightPool),
                    new Color(1f, 1f, 1f, 0.16f), 1f);
            }
            for (var row = 0; row <= _rows; row++)
            {
                var y = BoardGeometry.LawnYMin + row * BoardGeometry.RowHeightPool;
                canvas.DrawLine(new Vector2(BoardGeometry.LawnXMin, y), new Vector2(BoardGeometry.LawnXMin + BoardGeometry.Columns * BoardGeometry.ColumnWidth, y),
                    new Color(1f, 1f, 1f, 0.16f), 1f);
            }
        }
        if (!_mouseInside)
            return;
        if (_mode == ToolMode.Plant && TryGridFromPoint(_mousePosition, out var hoverX, out var hoverY))
        {
            var plantX = BoardGeometry.GridToPixelX(hoverX);
            var blocked = HasPlantAt(hoverX, hoverY, plantX) || _sun < _data.Playable.PlantCost;
            var rect = new Rect2(BoardGeometry.LawnXMin + hoverX * BoardGeometry.ColumnWidth,
                BoardGeometry.LawnYMin + hoverY * BoardGeometry.RowHeightPool,
                BoardGeometry.ColumnWidth, BoardGeometry.RowHeightPool);
            var tint = blocked ? new Color(1f, 0.25f, 0.2f, 0.26f) : new Color(0.75f, 1f, 0.5f, 0.28f);
            canvas.DrawRect(rect, tint);
            canvas.DrawRect(rect, new Color(1f, 1f, 0.75f, 0.8f), false, 2f);
        }
        else if (_mode == ToolMode.Zombie && TryZombiePoint(_mousePosition, out var hoverZx, out var hoverRow))
        {
            var rowRect = new Rect2(BoardGeometry.LawnXMin, BoardGeometry.LawnYMin + hoverRow * BoardGeometry.RowHeightPool,
                BoardGeometry.Columns * BoardGeometry.ColumnWidth, BoardGeometry.RowHeightPool);
            canvas.DrawRect(rowRect, new Color(1f, 0.75f, 0.25f, 0.14f));
            canvas.DrawRect(rowRect, new Color(1f, 0.88f, 0.48f, 0.5f), false, 2f);
            canvas.DrawLine(new Vector2(hoverZx, rowRect.Position.Y + 8f), new Vector2(hoverZx, rowRect.End.Y - 8f),
                new Color(1f, 0.92f, 0.55f, 0.85f), 2f);
        }
    }

    private void DrawHud(CanvasItem canvas)
    {
        if (!_playable)
            return;
        canvas.DrawRect(new Rect2(0f, 0f, ReferenceWidth, 86f), BarBackground);
        canvas.DrawRect(new Rect2(0f, 0f, ReferenceWidth, 2f), PanelEdge);
        canvas.DrawRect(new Rect2(0f, 84f, ReferenceWidth, 2f), PanelEdge);

        // Sun counter.
        canvas.DrawCircle(new Vector2(31f, 43f), 17f, new Color(0.95f, 0.63f, 0.12f));
        canvas.DrawCircle(new Vector2(31f, 43f), 13f, new Color(1f, 0.9f, 0.25f));
        canvas.DrawCircle(new Vector2(31f, 43f), 6f, new Color(1f, 0.98f, 0.65f, 0.8f));
        DrawTextLeft(canvas, _fontUi, _sun.ToString(CultureInfo.InvariantCulture), new Vector2(51f, 37f), 0.82f, InkGold);

        // Seed packet P_01.
        var selectedPlant = _mode == ToolMode.Plant;
        canvas.DrawRect(CardRect.Grow(3f), selectedPlant ? new Color(1f, 0.86f, 0.25f) : new Color(0.12f, 0.14f, 0.1f));
        if (_packetTexture != null)
            canvas.DrawTextureRect(_packetTexture, CardRect, false, _plantCooldownTicks > 0 ? new Color(0.55f, 0.55f, 0.55f) : Colors.White);
        else
        {
            canvas.DrawRect(CardRect, new Color(0.18f, 0.62f, 0.22f));
            DrawTextCentered(canvas, _fontSmall, "P_01", CardRect.GetCenter(), 0.8f, Colors.White);
        }
        if (_plantCooldownTicks > 0)
            canvas.DrawRect(CardRect, new Color(0f, 0f, 0f, 0.34f));
        canvas.DrawRect(CardRect, selectedPlant ? new Color(1f, 0.85f, 0.2f) : new Color(0.8f, 0.75f, 0.55f, 0.6f), false, selectedPlant ? 3f : 1f);

        // Title and instructions.
        if (_assets.Localization.IsChinese && _fontTitle != null)
            _fontTitle.DrawWithOutline(canvas, "1-0 特殊可玩过场", new Vector2(165f, 3f), 0.62f, InkCream, Colors.Black, 1);
        else
            DrawTextLeft(canvas, _fontUi, "1-0 INTRO PLAYGROUND", new Vector2(165f, 8f), 1f, InkCream);
        DrawTextLeft(canvas, _fontSmall, "P_01 Peashooter [1]   |   Z_01 Zombie [2]", new Vector2(165f, 30f), 0.9f, InkCream);
        var alivePlants = AlivePlantCount;
        var aliveZombies = AliveZombieCount;
        var status = _defeated
            ? "A zombie reached the house. Press R to reset."
            : _mode == ToolMode.Plant
                ? "P_01 selected: left-click any lawn cell (100 sun). Esc cancels."
                : _mode == ToolMode.Zombie
                    ? "Z_01 selected: left-click lawn to deploy. Esc cancels."
                    : $"Living: P_01 x{alivePlants}   Z_01 x{aliveZombies}   Tick {Tick}   FPS {Engine.GetFramesPerSecond():F0}";
        DrawTextLeft(canvas, _fontSmall, status, new Vector2(165f, 49f), 0.82f, InkCream);

        DrawHudButton(canvas, DeployRect, "Deploy Z_01 [2]", _mode == ToolMode.Zombie);
        DrawHudButton(canvas, NextRect, "Next 1-1 [Enter]", false);

        // Footer help.
        canvas.DrawRect(new Rect2(0f, 573f, ReferenceWidth, 27f), new Color(0.02f, 0.03f, 0.02f, 0.72f));
        DrawTextCentered(canvas, _fontSmall,
            "LMB card + lawn: plant P_01   |   RMB on lawn: deploy Z_01   |   R: reset   |   Enter: continue to 1-1",
            new Vector2(400f, 586.5f), 0.78f, new Color(0.95f, 0.95f, 0.82f));

        if (_toastTicks > 0 && !string.IsNullOrWhiteSpace(_toast))
        {
            var width = Math.Clamp(Measure(_fontUi, _toast, 0.9f) + 44f, 200f, 660f);
            var rect = new Rect2((ReferenceWidth - width) * 0.5f, 96f, width, 34f);
            canvas.DrawRect(rect, new Color(0.05f, 0.07f, 0.05f, 0.9f));
            canvas.DrawRect(rect, PanelEdge, false, 1.5f);
            DrawTextCentered(canvas, _fontUi, _toast, rect.GetCenter(), 0.9f, InkCream);
        }

        if (_defeated)
        {
            canvas.DrawRect(new Rect2(0f, 0f, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, 0.48f));
            var panel = new Rect2(150f, 218f, 500f, 142f);
            canvas.DrawRect(panel, new Color(0.07f, 0.05f, 0.05f, 0.96f));
            canvas.DrawRect(panel, new Color(0.92f, 0.6f, 0.45f), false, 3f);
            DrawTextCentered(canvas, _fontUi, "ZOMBIES REACHED THE HOUSE", new Vector2(400f, 260f), 1.05f, new Color(1f, 0.72f, 0.58f));
            DrawTextCentered(canvas, _fontSmall, "R: retry 1-0      |      Enter: continue to 1-1", new Vector2(400f, 312f), 0.9f, InkCream);
        }
    }

    private void DrawHudButton(CanvasItem canvas, Rect2 rect, string label, bool highlighted)
    {
        var fill = highlighted ? new Color(0.3f, 0.45f, 0.18f, 0.96f) : new Color(0.15f, 0.21f, 0.14f, 0.96f);
        canvas.DrawRect(rect, fill);
        canvas.DrawRect(rect, highlighted ? InkGold : PanelEdge, false, highlighted ? 2.5f : 1.25f);
        DrawTextCentered(canvas, _fontSmall, label, rect.GetCenter() + new Vector2(0f, 0f), 0.86f, InkCream);
    }

    private static float Measure(MenuFont? font, string text, float scale)
    {
        if (font == null)
            return text.Length * 8f * scale;
        return font.Measure(text, scale);
    }

    private static void DrawTextCentered(CanvasItem canvas, MenuFont? font, string text, Vector2 center, float scale, Color color)
    {
        if (string.IsNullOrEmpty(text))
            return;
        if (font != null)
        {
            font.DrawCenteredWithOutline(canvas, text, center, scale, color, Colors.Black, 1);
            return;
        }
        var fallback = ThemeDB.FallbackFont;
        var width = fallback.GetStringSize(text, HorizontalAlignment.Left, -1, 16).X;
        canvas.DrawString(fallback, new Vector2(center.X - width * 0.5f, center.Y + 6f), text,
            HorizontalAlignment.Left, -1, 16, color);
    }

    private static void DrawTextLeft(CanvasItem canvas, MenuFont? font, string text, Vector2 topLeft, float scale, Color color)
    {
        if (string.IsNullOrEmpty(text))
            return;
        if (font != null)
        {
            font.DrawWithOutline(canvas, text, topLeft, scale, color, Colors.Black, 1);
            return;
        }
        var fallback = ThemeDB.FallbackFont;
        canvas.DrawString(fallback, new Vector2(topLeft.X, topLeft.Y + 16f), text, HorizontalAlignment.Left, -1, 16, color);
    }

    // --------------------------------------------------------------------- selftest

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

    private void AdvanceSelftestTicks(int count)
    {
        for (var i = 0; i < count; i++)
            StepPlayableTick();
    }

    private void RunSelfTest()
    {
        Check("data schema/id/type", _data.SchemaVersion == 2 && _data.Id == "1-0" && _data.Type == "intro");
        Check("pool terrain has 6 rows", _terrainKind == TerrainKind.Pool && _rows == 6);
        Check("native source counts", _data.NativePlantCount == 28 && _data.NativeZombieCount == 16,
            $"plants={_data.NativePlantCount} zombies={_data.NativeZombieCount}");
        Check("implemented prelude only P_01/Z_01", _data.Plants.All(p => p.ActorId == "P_01") &&
            _data.Zombies.All(z => z.ActorId == "Z_01") && _data.Plants.Count == 4 && _data.Zombies.Count == 8,
            $"activePlants={_data.Plants.Count} activeZombies={_data.Zombies.Count}");
        Check("deferred native actors kept", _data.Deferred.Plants.Count == 24 && _data.Deferred.Zombies.Count == 8,
            $"deferredPlants={_data.Deferred.Plants.Count} deferredZombies={_data.Deferred.Zombies.Count}");
        Check("intro timing 6s board / 12s playable",
            _data.Intro.BoardVisibleMs == 6000 && _data.Playable.StartMs == 12000 &&
            _data.Intro.PreUpdateTicks == 100);
        Check("source P_01 cells", string.Join(";", _data.Plants.Select(p => p.GridX + "," + p.GridY)) == "0,2;0,3;2,1;2,3");
        Check("source Z_01 placements",
            string.Join(";", _data.Zombies.Select(z => z.X.ToString(CultureInfo.InvariantCulture) + "," + z.Row)) ==
            "460,0;810,0;740,1;880,1;500,2;600,4;780,4;590,5");
        Check("bridge renders actors", _bridge.RendersVisuals && _bridge.Name == "actor-runtime", _bridge.Name);
        Check("prelude spawned 12 idle actors", _bridge.ActiveCount == 12 && _preludeHandles.Count == 12 &&
            _bridge.SpawnRequests.All(request => !request.IsPreview && !request.AiEnabled && request.ActorId is "P_01" or "Z_01"),
            $"active={_bridge.ActiveCount} handles={_preludeHandles.Count}");
        Check("prelude hidden and camera at board start",
            !_entityRoot.Visible && Mathf.IsEqualApprox(PanXForMs(6000f), _data.Intro.BoardXFrom) &&
            !_stageLayer.Visible && !_hudLayer.Visible);
        Check("pan midpoint is camera 0", Mathf.IsEqualApprox(PanXForMs(9000f), 0f), $"panMid={PanXForMs(9000f)}");

        // Deterministic pre-playable frames: actors are idle (no AI movement) until 12s.
        var before = _bridge.SnapshotActors().OrderBy(a => a.Handle).Select(a => a.X).ToArray();
        _bridge.Tick(0);
        _bridge.Tick(0);
        var afterIdle = _bridge.SnapshotActors().OrderBy(a => a.Handle).Select(a => a.X).ToArray();
        Check("prelude AI disabled before playable", before.SequenceEqual(afterIdle));

        EnterPlayable("selftest");
        Check("playable activates stage/hud/entity", _playable && _stageLayer.Visible && _hudLayer.Visible && _entityRoot.Visible &&
            Mathf.IsEqualApprox(_entityRoot.Position.X, 0f));
        Check("playable releases overlay", _cutsceneOverlay == null);
        var startSnapshots = _bridge.SnapshotActors();
        var originalZombieX = startSnapshots.Where(a => a.IsZombie).ToDictionary(a => a.Handle, a => a.X);
        AdvanceSelftestTicks(40);
        var movedSnapshots = _bridge.SnapshotActors();
        var movedZombies = movedSnapshots.Count(a => a.IsZombie && originalZombieX.TryGetValue(a.Handle, out var oldX) && a.X < oldX - 0.5f);
        Check("prelude Z_01 walk after activation", movedZombies > 0, $"moved={movedZombies} tick={Tick}");

        // Manual plant: card selection -> lawn cell.
        _mode = ToolMode.Plant;
        var sunBefore = _sun;
        var plantCountBefore = AlivePlantCount;
        var planted = TryPlantAtGrid(2, 4);
        var cellSnapshots = _bridge.SnapshotActors();
        Check("click plant P_01 consumes sun and spawns", planted && _sun == sunBefore - _data.Playable.PlantCost &&
            AlivePlantCount == plantCountBefore + 1 && _mode == ToolMode.None,
            $"sun {sunBefore}->{_sun} plants={AlivePlantCount}");
        Check("new P_01 at grid (2,4)", cellSnapshots.Any(a => a.IsPlant && a.IsAlive && a.Row == 4 && Math.Abs(a.X - 200f) < 0.01f));
        _mode = ToolMode.Plant;
        var duplicateRejected = !TryPlantAtGrid(2, 4);
        Check("duplicate cell rejected", duplicateRejected && _sun == sunBefore - _data.Playable.PlantCost);
        _plantCooldownTicks = 0;
        _mode = ToolMode.Plant;
        var poolRowPlanted = TryPlantAtGrid(4, 3);
        Check("P_01 can be planted on special 1-0 pool row", poolRowPlanted && AlivePlantCount == plantCountBefore + 2);
        Check("new plant cooldown set", !TryPlantAtGrid(5, 3) && _plantCooldownTicks > 0);

        // Manual zombie deploy: x/row -> real Z_01 actor.
        _plantCooldownTicks = 0;
        _zombieCooldownTicks = 0;
        var zombiesBefore = AliveZombieCount;
        var deployed = SpawnZombieAt(700f, 4);
        Check("right-click style deploy Z_01 spawns actor", deployed && AliveZombieCount == zombiesBefore + 1 &&
            _bridge.SnapshotActors().Any(a => a.IsZombie && a.IsAlive && a.Row == 4 && Math.Abs(a.X - 700f) < 0.01f));
        Check("zombie deploy cooldown blocks immediate repeat", !SpawnZombieAt(700f, 4) && AliveZombieCount == zombiesBefore + 1);

        // Real P_01 -> pea -> Z_01 damage round-trip.
        _zombieCooldownTicks = 0;
        var guard = 0;
        while (_hits == 0 && guard++ < 900 && !_defeated)
            StepPlayableTick();
        Check("P_01 shoots and hits Z_01 via shared actor runtime", _shotsFired > 0 && _hits > 0 && !_defeated,
            $"shots={_shotsFired} hits={_hits} ticks={guard} projectiles={_projectiles.Count}");
        Check("damage reported to host", _damageEvents > 0, $"damageEvents={_damageEvents}");
        Check("plants alive during combat", AlivePlantCount > 0, $"plants={AlivePlantCount} zombies={AliveZombieCount}");

        // Spawn a zombie at the house edge to verify fail-safe + reset.
        _zombieCooldownTicks = 0;
        _bridge.Spawn(new ActorSpawnRequest("Z_01", -31f, BoardGeometry.GridToPixelY(0, 0, _terrainKind) - 40f, 0,
            true, false, string.Empty, Array.Empty<string>()));
        StepPlayableTick();
        Check("zombie at house edge raises defeat state", _defeated);
        var tickAtDefeat = Tick;
        AdvanceSelftestTicks(5);
        Check("defeat freezes gameplay tick", Tick == tickAtDefeat);

        ResetPlayable();
        Check("reset rebuilds prelude and clears defeat",
            !_defeated && _sun == _data.StartingSun && AlivePlantCount == 4 && AliveZombieCount == 8 &&
            _projectiles.Count == 0 && Tick == 0, $"plants={AlivePlantCount} zombies={AliveZombieCount} sun={_sun}");
        Check("reset counters isolated", _resets == 1 && _preludeHandles.Count == 12);

        // Synthesized InputEvents through _GuiInput / _UnhandledKeyInput: verifies the
        // actual card -> lawn and right-click deploy handler paths, not only helper calls.
        var clickCard = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(123f, 43f) };
        _GuiInput(clickCard);
        Check("GuiInput card click selects P_01", _mode == ToolMode.Plant);
        var sunBeforeClick = _sun;
        var plantsBeforeClick = AlivePlantCount;
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(400f, 122f) });
        Check("GuiInput lawn click plants P_01 at grid (4,0)",
            _sun == sunBeforeClick - _data.Playable.PlantCost && AlivePlantCount == plantsBeforeClick + 1 &&
            _bridge.SnapshotActors().Any(a => a.IsPlant && a.IsAlive && a.Row == 0 && Math.Abs(a.X - 360f) < 0.01f),
            $"sun={_sun} plants={AlivePlantCount}");
        var zombiesBeforeClick = AliveZombieCount;
        _GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = new Vector2(500f, 122f) });
        Check("GuiInput right-click deploys Z_01 at clicked row0 x",
            AliveZombieCount == zombiesBeforeClick + 1 &&
            _bridge.SnapshotActors().Any(a => a.IsZombie && a.IsAlive && a.Row == 0 && Math.Abs(a.X - 500f) < 0.01f),
            $"zombies={AliveZombieCount}");
        _UnhandledKeyInput(new InputEventKey { Keycode = Key.R, Pressed = true });
        Check("R key resets again through key handler", _resets == 2 && AlivePlantCount == 4 && AliveZombieCount == 8 && _sun == _data.StartingSun);

        GD.Print($"INTRO10 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        if (_selftestFailures == 0)
            GetTree().Quit(0);
        else
            GetTree().Quit(1);
    }
}
