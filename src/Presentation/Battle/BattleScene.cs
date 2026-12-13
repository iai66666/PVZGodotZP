using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Data-driven battle presentation scene.
///
/// The simulation runs at a fixed 100 Hz through <see cref="SimClock"/>; rendering is
/// free-running (60 fps by default) and entity views interpolate between the previous
/// and current simulation tick. The 800x600 logical board uses the original layout:
///   lawn x = 40 + 80*col, y = 80 + 100*row.
/// Level plan data supplies terrain, seed bank, presentation art, wave schedule,
/// UI label/card packets, music and next-level id; production code does not branch
/// on level ids.
///
/// Run interactively:
///   godot --path . res://src/Scenes/BattleScene.tscn
/// Automated 800x600 screenshots:
///   godot --path . res://src/Scenes/BattleScene.tscn -- --demo=planted --screenshot=...
///   godot --path . res://src/Scenes/BattleScene.tscn -- --demo=battle  --screenshot=...
/// </summary>
public partial class BattleScene : Control
{
    private const int ReferenceWidth = 800;
    private const int ReferenceHeight = 600;
    private const int BoardX = 40;
    private const int BoardY = 80;
    private const int CellWidth = 80;
    private const int CellHeight = 100;
    private const int SeedArtWidth = 50;
    private const int SeedArtHeight = 70;
    private const int SeedSlotY = 8;
    private static readonly Vector2 SunCounterCenter = new(34, 78);

    private static readonly Rect2 MenuRect = new(680, 0, 116, 28);
    private Rect2 ShovelRect
    {
        get
        {
            var layout = CurrentSeedBankLayout();
            return layout.HasShovel
                ? new Rect2(layout.ShovelX, 0, layout.ShovelWidth, layout.ShovelHeight)
                : new Rect2(610, 0, 70, 72);
        }
    }
    private static readonly Rect2 PausePanel = new(195, 65, 405, 355);
    private static readonly Rect2 PauseResumeRect = new(250, 445, 300, 70);
    private static readonly Rect2 PauseRestartRect = new(280, 290, 240, 45);
    private static readonly Rect2 EndPanel = new(170, 120, 460, 330);
    private static readonly Rect2 EndRestartRect = new(330, 505, 140, 35);
    private static readonly Rect2 LoseRestartRect = new(255, 345, 275, 45);
    private static readonly Rect2 LoseMainMenuRect = new(700, 0, 95, 28);
    private static readonly Rect2 FallbackRestartRect = new(320, 354, 160, 38);
    private static readonly Rect2 ChooserPanelRect = new(0, 85, 465, 513);
    private static readonly Rect2 LetRockRect = new(150, 545, 170, 30);
    private static readonly Rect2 RandomRect = new(330, 547, 110, 26);
    private static readonly Rect2 AlmanacRect = new(555, 570, 90, 25);
    private static readonly Rect2 ShopRect = new(665, 570, 90, 25);
    private const int ChooserGridX = 28;
    private const int ChooserGridY = 165;
    private const int ChooserColumns = 5;
    private const int ChooserCellWidth = 84;
    private const int ChooserCellHeight = 80;
    private const int ChooserIconOffsetX = 17;
    private const int ChooserIconOffsetY = 5;

    private static readonly Color UiCream = new(0.957f, 0.914f, 0.784f);
    private static readonly Color UiInk = new(0.125f, 0.078f, 0.039f);
    private static readonly Color UiYellow = new(1f, 0.898f, 0.286f);
    private static readonly Color PauseSlate = new(0.188f, 0.2f, 0.259f);
    private static readonly Color PauseEdge = new(0.38f, 0.388f, 0.514f);

    private enum DemoPhase
    {
        None,
        Dave,
        Shovel,
        Start,
        Planted,
        Battle,
        Cooldown,
        FinalWave,
        Showcase,
        Chooser,
        ChooserSelected,
        Pause,
        Gait,
        Night,
        Shoot,
        Win,
        Lose,
    }

    private enum ModalState
    {
        None,
        Paused,
        Won,
        Lost,
    }

    private enum ScreenMode
    {
        Battle,
        SeedChooser,
    }

    private enum ShovelTutorialStage
    {
        None,
        Dave,
        Shovel,
        Done,
    }

    // ---------------------------------------------------------------------
    // Layers (drawn in sibling order)
    // ---------------------------------------------------------------------
    private BattleDrawControl _backgroundLayer = null!;
    private BattleDrawNode _shadowLayer = null!;
    private Node2D _entityLayer = null!;
    private ParticleField _particles = null!;
    private BattleDrawControl _hudBaseLayer = null!;
    private BattleDrawControl _hudTextLayer = null!;
    private BattleDrawControl _chooserLayer = null!;
    private BattleDrawControl _shovelTutorialLayer = null!;
    private BattleDrawControl _gaitPreviewLayer = null!;
    private BattleDrawControl _modalLayer = null!;

    // ---------------------------------------------------------------------
    // Simulation / presentation state
    // ---------------------------------------------------------------------
    private BattleAssets _assets = null!;
    private GameData? _data;
    private World? _world;
    private readonly SimClock _clock = new();
    private readonly RandomNumberGenerator _rng = new();
    private BitmapFont? _fontSun;
    private BitmapFont? _fontHint;
    private BitmapFont? _fontSmall;

    private LevelDef? _currentLevel;
    private int _initialLevelIndex = 1;
    private string? _initialLevelId;
    private uint _seed = 20261213;
    private bool _paused;
    private GameOverCutscene? _gameOver;
    private double _gameOverAccumulator;
    private Vector2 _gameOverShake;
    private bool _levelEnded;
    private bool _won;
    private int _selectedSlot = -1;
    private bool _selectionSuppressed;
    private bool _shovelMode;
    private double _elapsed;
    private double _levelEndElapsed;
    private string _hint = "";
    private bool _zombieSeen;
    private bool _hintBandVisible = true;
    private Vector2 _mouse;
    private bool _mouseInside;

    private readonly Dictionary<EntityId, PlantView> _plantViews = new();
    private readonly Dictionary<EntityId, ZombieView> _zombieViews = new();
    private readonly Dictionary<EntityId, ProjectileView> _projectileViews = new();
    private readonly Dictionary<EntityId, SunView> _sunViews = new();
    private readonly Dictionary<EntityId, MowerView> _mowerViews = new();
    private readonly Dictionary<EntityId, Vector2> _projectileMuzzles = new();
    private readonly List<(string Text, Vector2 Origin, float Age)> _floatingTexts = new();

    // ---------------------------------------------------------------------
    // Command-line driven verification
    // ---------------------------------------------------------------------
    private DemoPhase _demo = DemoPhase.None;
    private string? _screenshotPath;
    private string? _assetRootOverride;
    private bool _keepOpen;
    private bool _selfTest;
    private bool _autoCollectRequested;
    private bool _muteRequested;
    private bool _audioTest;
    private bool _skipNextSelfTest;
    private ScreenMode _screen = ScreenMode.Battle;
    private ShovelTutorialStage _shovelTutorialStage = ShovelTutorialStage.None;
    private readonly List<int> _chooserSelected = new();
    private string _chooserHint = "";
    private float _captureDelay = -1f;
    private float _framesSinceReady;
    private int _sunFlashCounter;
    private bool _captureQueued;
    private bool _captured;
    private readonly BattleAudioHooks _audio = new();
    private BattleSoundBank? _soundBank;
    private AudioStreamPlayer? _bgmPlayer;
    private AudioStreamPlayer? _bgmDrumsPlayer;
    private AudioStreamPlayer? _bgmHihatsPlayer;
    private AudioStreamOggVorbis? _bgmStream;
    private AudioStreamOggVorbis? _bgmDrumsStream;
    private AudioStreamOggVorbis? _bgmHihatsStream;
    private readonly MusicBurstStateMachine _musicBurst = new();
    private double _musicBurstAccumulator;
    private bool _bgmAvailable;
    private float _bgmFade;
    private int _bgmFadeDirection;
    private const float BgmSilentDb = -60f;
    private const float BgmFadeInSeconds = 1.0f;
    private const float BgmFadeOutSeconds = 0.8f;
    private string _bgmTrack = "";
    private string _loadedBgmTrack = "";
    private float _bgmTargetDb;
    private double _bgmLoopOffset;

    public override void _Ready()
    {
        Name = "BattleScene";
        MouseFilter = MouseFilterEnum.Stop;
        Engine.MaxFps = 60;
        _rng.Seed = 0x5EED1234;

        ParseArguments(OS.GetCmdlineUserArgs());
        EnsureLayers();

        _assets = new BattleAssets(_assetRootOverride);
        _fontSun = _assets.Font("DwarvenTodcraft24");
        _fontHint = _assets.Font("BrianneTod32");
        _fontSmall = _assets.Font("DwarvenTodcraft18");

        _soundBank = new BattleSoundBank(Path.Combine(_assets.RootPath, "sounds"));
        AddChild(_soundBank);
        _audio.Bank = _soundBank;
        _audio.SoundEnabled = !_muteRequested && !_selfTest && _demo == DemoPhase.None;

        try
        {
            _data = GameDataLoader.LoadEmbedded();
        }
        catch (Exception ex)
        {
            GD.PrintErr($"BATTLE data load failed: {ex}");
            SetHint("Game data failed to load");
            return;
        }

        _currentLevel = ResolveInitialLevel();
        StartLevel();

        if (_selfTest)
        {
            RunSelfTest();
            return;
        }

        if (_demo is DemoPhase.Chooser or DemoPhase.ChooserSelected)
        {
            if (_world?.Plan.CardSelection == CardSelectionMode.Chooser)
            {
                ShowSeedChooser();
                if (_demo == DemoPhase.ChooserSelected)
                    SelectFirstChooserForDemo();
            }
            else
                GD.Print("BATTLE chooser demo skipped: current level seedBank.mode is not chooser");
        }
        else if (_demo != DemoPhase.None)
        {
            if (_screen == ScreenMode.SeedChooser &&
                _world?.Plan.CardSelection == CardSelectionMode.Chooser)
            {
                var picks = ChooserPool.Take(RequiredChooserCount).ToList();
                if (picks.Count == RequiredChooserCount)
                {
                    _chooserSelected.Clear();
                    _chooserSelected.AddRange(picks);
                    StartLevel(picks, showChooser: false);
                }
            }
            PrepareDemo();
        }
        if (_screen == ScreenMode.SeedChooser && _captureDelay < 0f && !string.IsNullOrWhiteSpace(_screenshotPath))
            _captureDelay = 1.0f;

        if (!string.IsNullOrWhiteSpace(_screenshotPath))
        {
            DisplayServer.WindowSetSize(new Vector2I(ReferenceWidth, ReferenceHeight));
            GD.Print($"BATTLE screenshot requested: {BattleAssets.ToAbsolutePath(_screenshotPath)}");
        }

        GD.Print($"BATTLE assetRoot={_assets.RootPath} textures={_assets.CachedTextureCount} warnings={_assets.Warnings.Count}");
        GD.Print($"BATTLE soundRoot={_soundBank.SoundRoot} streams={_soundBank.LoadedStreamCount} warnings={_soundBank.Warnings.Count} enabled={_audio.SoundEnabled}");
        foreach (var warning in _soundBank.Warnings.Take(10))
            GD.Print($"BATTLE sound warning: {warning}");
        if (_audioTest)
        {
            RunAudioTest();
            return;
        }
        foreach (var warning in _assets.Warnings.Take(20))
            GD.Print($"BATTLE asset warning: {warning}");
        GD.Print($"BATTLE level={_world?.Plan.Index} levelId={_world?.Plan.Id} seed={_seed} playableRows=[{string.Join(",", _world?.Plan.PlayableRows ?? Array.Empty<int>())}]");
    }

    public override void _Process(double delta)
    {
        _framesSinceReady++;
        UpdateBgm(delta);
        if (_screen == ScreenMode.SeedChooser)
        {
            _chooserLayer.QueueRedraw();
            UpdateCapture(delta);
            return;
        }
        if (IsShovelTutorialActive)
        {
            _shovelTutorialLayer.QueueRedraw();
            UpdateCapture(delta);
            return;
        }
        if (_world == null)
            return;

        UpdateMusicBurst(delta);

        if (_gameOver is { Active: true })
        {
            AdvanceGameOverCutscene(delta);
            SyncViews((float)_clock.Alpha);
            UpdateAnimations(delta);
            UpdateFloatingTexts(delta);
            _particles.Update(delta);
            QueueDynamicRedraws();
            UpdateCapture(delta);
            return;
        }

        if (_sunFlashCounter > 0)
            _sunFlashCounter--;

        if (!_paused && !_levelEnded)
        {
            _clock.Advance(delta, _ =>
            {
                _world.Step();
                ConsumeEvents();
            });
            _elapsed += delta;
        }
        else if (_levelEnded)
        {
            _levelEndElapsed += delta;
        }

        SyncViews((float)_clock.Alpha);
        UpdateAnimations(delta);
        UpdateFloatingTexts(delta);
        UpdateHint();
        _particles.Update(delta);

        QueueDynamicRedraws();

        UpdateCapture(delta);
    }

    private void UpdateCapture(double delta)
    {
        if (_captureDelay > 0f && _framesSinceReady > 2)
        {
            _captureDelay -= (float)delta;
            if (_captureDelay <= 0f && !_captureQueued)
            {
                _captureQueued = true;
                CaptureAfterFrame();
            }
        }
    }

    // ---------------------------------------------------------------------
    // Setup
    // ---------------------------------------------------------------------
    private void EnsureLayers()
    {
        _backgroundLayer = new BattleDrawControl { Name = "BackgroundLayer", MouseFilter = MouseFilterEnum.Ignore };
        _backgroundLayer.ZIndex = -100;
        AddChild(_backgroundLayer);
        _backgroundLayer.DrawAction = DrawBackground;

        _shadowLayer = new BattleDrawNode { Name = "ShadowLayer" };
        _shadowLayer.ZIndex = -90;
        AddChild(_shadowLayer);
        _shadowLayer.DrawAction = DrawShadows;

        _entityLayer = new Node2D { Name = "EntityLayer" };
        AddChild(_entityLayer);

        _particles = new ParticleField { Name = "Particles" };
        AddChild(_particles);

        _hudBaseLayer = new BattleDrawControl { Name = "HudBaseLayer", MouseFilter = MouseFilterEnum.Ignore };
        _hudBaseLayer.ZIndex = 1100;
        AddChild(_hudBaseLayer);
        _hudBaseLayer.DrawAction = DrawHudBase;

        _hudTextLayer = new BattleDrawControl
        {
            Name = "HudTextLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 1200,
        };
        AddChild(_hudTextLayer);
        _hudTextLayer.DrawAction = DrawHudText;

        _chooserLayer = new BattleDrawControl
        {
            Name = "ChooserLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 1500,
        };
        AddChild(_chooserLayer);
        _chooserLayer.DrawAction = DrawSeedChooser;

        _shovelTutorialLayer = new BattleDrawControl
        {
            Name = "ShovelTutorialLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 1600,
        };
        AddChild(_shovelTutorialLayer);
        _shovelTutorialLayer.DrawAction = DrawShovelTutorial;

        _gaitPreviewLayer = new BattleDrawControl
        {
            Name = "GaitPreviewLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 1450,
        };
        AddChild(_gaitPreviewLayer);
        _gaitPreviewLayer.DrawAction = DrawGaitPreviewLabels;

        _modalLayer = new BattleDrawControl
        {
            Name = "ModalLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 2000,
        };
        AddChild(_modalLayer);
        _modalLayer.DrawAction = DrawModal;
    }

    private LevelDef ResolveInitialLevel()
    {
        if (_data == null || _data.Levels.Count == 0)
            throw new InvalidOperationException("No level definitions were loaded.");
        if (!string.IsNullOrWhiteSpace(_initialLevelId))
        {
            var byId = _data.Levels.FirstOrDefault(level =>
                string.Equals(level.Id, _initialLevelId, StringComparison.Ordinal));
            if (byId != null)
                return byId;
        }
        if (_data.TryGetLevel(_initialLevelIndex, out var byIndex))
            return byIndex;
        return _data.Levels[0];
    }

    private LevelDef? FindLevel(string? levelId)
    {
        if (_data == null || string.IsNullOrWhiteSpace(levelId))
            return null;
        return _data.Levels.FirstOrDefault(level => string.Equals(level.Id, levelId, StringComparison.Ordinal));
    }

    private void StartLevel(IReadOnlyList<int>? chosenSeeds = null, bool replay = false, bool showChooser = true)
    {
        ClearViews();
        _chooserLayer.Visible = false;
        if (_data == null)
            return;
        _currentLevel ??= ResolveInitialLevel();
        _world = new World(_data, _currentLevel.Index, _seed, replay);
        if (chosenSeeds is { Count: > 0 })
        {
            for (var i = 0; i < chosenSeeds.Count && i < SimConstants.SeedBankCapacity; i++)
                _world.SetCard(i, chosenSeeds[i], false);
        }
        _clock.Reset();
        _paused = false;
        _gameOver = null;
        _gameOverAccumulator = 0;
        ApplyGameOverShake(Vector2.Zero);
        _levelEnded = false;
        _won = false;
        _levelEndElapsed = 0;
        _elapsed = 0;
        _selectedSlot = -1;
        _selectionSuppressed = false;
        _shovelMode = false;
        _zombieSeen = false;
        _hintBandVisible = _world.Plan.Definition.Presentation.HintBand != null;
        var shovelTutorial = _world.Plan.Definition.Presentation.ShovelTutorial;
        _shovelTutorialStage = shovelTutorial == null
            ? ShovelTutorialStage.None
            : !string.IsNullOrWhiteSpace(shovelTutorial.IntroArt)
                ? ShovelTutorialStage.Dave
                : ShovelTutorialStage.Shovel;
        _shovelMode = false;
        _floatingTexts.Clear();
        _particles.Clear();
        _entityLayer.ProcessMode = ProcessModeEnum.Inherit;
        _world.AutoCollect = _autoCollectRequested;
        ConfigureBgm(_world.Plan);
        UpdateHint();
        QueueRedrawAll();
        var chooserAtStart = showChooser && _world.Plan.CardSelection == CardSelectionMode.Chooser;
        if (chooserAtStart)
        {
            ShowSeedChooser();
            return;
        }
        _chooserLayer.Visible = false;
        _screen = ScreenMode.Battle;
        if (_world.Plan.Definition.Presentation?.ReadySetPlantSound != false)
            _audio.Play("ready");
        StartBgm();
        GD.Print($"BATTLE started level={_world.Plan.Id} sun={_world.Sun} " +
                 $"cards={ActiveCardCount()} playableRows=[{string.Join(",", _world.Plan.PlayableRows)}]");
    }

    private void ConfigureBgm(LevelPlan plan)
    {
        var music = plan.Definition.Music;
        _bgmTrack = music.Track;
        _bgmTargetDb = (float)music.VolumeDb;
        _bgmLoopOffset = music.LoopOffsetSeconds;
        if (_bgmAvailable && _bgmPlayer != null && _bgmStream != null &&
            string.Equals(_bgmTrack, _loadedBgmTrack, StringComparison.OrdinalIgnoreCase))
        {
            _bgmStream.LoopOffset = _bgmLoopOffset;
            return;
        }

        _bgmPlayer?.Stop();
        _bgmPlayer?.QueueFree();
        _bgmDrumsPlayer?.Stop();
        _bgmDrumsPlayer?.QueueFree();
        _bgmHihatsPlayer?.Stop();
        _bgmHihatsPlayer?.QueueFree();
        _bgmPlayer = null;
        _bgmDrumsPlayer = null;
        _bgmHihatsPlayer = null;
        _bgmStream = null;
        _bgmDrumsStream = null;
        _bgmHihatsStream = null;
        _bgmAvailable = false;
        _musicBurst.Reset();
        var nightTrack = string.Equals(_bgmTrack, "nightmusic", StringComparison.OrdinalIgnoreCase);
        var layerDirName = nightTrack ? "bgm_layers_night" : "bgm_layers";
        var layerDir = Path.Combine(_assets.RootPath, "sounds", layerDirName);
        var melodyLayer = Path.Combine(layerDir, "melody.ogg");
        var drumsLayer = Path.Combine(layerDir, "drums.ogg");
        var hihatsLayer = Path.Combine(layerDir, "hihats.ogg");
        var path = File.Exists(melodyLayer) ? melodyLayer : ResolveBgmPath(_bgmTrack);
        if (!File.Exists(path))
        {
            GD.Print($"BATTLE bgm unavailable: {path}");
            return;
        }
        try
        {
            _bgmStream = AudioStreamOggVorbis.LoadFromFile(path);
            if (_bgmStream == null)
            {
                _bgmAvailable = false;
                GD.Print($"BATTLE bgm empty: {path}");
                return;
            }
            _bgmStream.Loop = true;
            _bgmStream.LoopOffset = _bgmLoopOffset;
            _bgmPlayer = new AudioStreamPlayer
            {
                Name = "BattleBgmMelody",
                Stream = _bgmStream,
                VolumeDb = BgmSilentDb,
                Autoplay = false,
            };
            AddChild(_bgmPlayer);

            if (File.Exists(drumsLayer))
            {
                _bgmDrumsStream = AudioStreamOggVorbis.LoadFromFile(drumsLayer);
                if (_bgmDrumsStream != null)
                {
                    _bgmDrumsStream.Loop = true;
                    _bgmDrumsStream.LoopOffset = _bgmLoopOffset;
                    _bgmDrumsPlayer = new AudioStreamPlayer
                    {
                        Name = "BattleBgmDrums",
                        Stream = _bgmDrumsStream,
                        VolumeDb = BgmSilentDb,
                        Autoplay = false,
                    };
                    AddChild(_bgmDrumsPlayer);
                }
            }
            if (File.Exists(hihatsLayer))
            {
                _bgmHihatsStream = AudioStreamOggVorbis.LoadFromFile(hihatsLayer);
                if (_bgmHihatsStream != null)
                {
                    _bgmHihatsStream.Loop = true;
                    _bgmHihatsStream.LoopOffset = _bgmLoopOffset;
                    _bgmHihatsPlayer = new AudioStreamPlayer
                    {
                        Name = "BattleBgmHihats",
                        Stream = _bgmHihatsStream,
                        VolumeDb = BgmSilentDb,
                        Autoplay = false,
                    };
                    AddChild(_bgmHihatsPlayer);
                }
            }
            _bgmAvailable = true;
            _loadedBgmTrack = _bgmTrack;
            GD.Print($"BATTLE bgm path={path} seconds={_bgmStream.GetLength():F3} " +
                     $"loop={_bgmStream.Loop} loopOffset={_bgmStream.LoopOffset:F6} targetVolumeDb={_bgmTargetDb} " +
                     $"layers={(_bgmDrumsStream != null ? 1 : 0) + (_bgmHihatsStream != null ? 1 : 0)}+melody");
        }
        catch (Exception ex)
        {
            _bgmAvailable = false;
            GD.PrintErr($"BATTLE bgm load failed: {ex.Message}");
        }
    }

    private string ResolveBgmPath(string track)
    {
        var primary = Path.Combine(_assets.RootPath, "sounds", "bgm", track + ".ogg");
        if (!File.Exists(primary))
            GD.PushWarning($"BATTLE missing BGM track: {primary}");
        return primary;
    }

    private void StartBgm()
    {
        if (!_bgmAvailable || _bgmPlayer == null)
            return;
        _bgmPlayer.Stop();
        _bgmDrumsPlayer?.Stop();
        _bgmHihatsPlayer?.Stop();
        _bgmPlayer.StreamPaused = false;
        if (_bgmDrumsPlayer != null) _bgmDrumsPlayer.StreamPaused = false;
        if (_bgmHihatsPlayer != null) _bgmHihatsPlayer.StreamPaused = false;
        _bgmPlayer.VolumeDb = BgmSilentDb;
        if (_bgmDrumsPlayer != null) _bgmDrumsPlayer.VolumeDb = BgmSilentDb;
        if (_bgmHihatsPlayer != null) _bgmHihatsPlayer.VolumeDb = BgmSilentDb;
        _musicBurst.Reset();
        _bgmFade = 0f;
        _bgmFadeDirection = _muteRequested ? 0 : 1;
        _bgmPlayer.Play();
        _bgmDrumsPlayer?.Play();
        _bgmHihatsPlayer?.Play();
    }

    private void FadeOutBgm()
    {
        if (!_bgmAvailable || _bgmPlayer == null)
            return;
        if (_muteRequested)
        {
            _bgmFadeDirection = 0;
            _bgmPlayer.Stop();
            _bgmDrumsPlayer?.Stop();
            _bgmHihatsPlayer?.Stop();
            return;
        }
        _bgmFade = Mathf.Clamp((_bgmPlayer.VolumeDb - BgmSilentDb) / (_bgmTargetDb - BgmSilentDb), 0f, 1f);
        _bgmFadeDirection = -1;
    }

    private void ToggleBgmPause(bool paused)
    {
        if (_bgmPlayer != null)
            _bgmPlayer.StreamPaused = paused;
        if (_bgmDrumsPlayer != null)
            _bgmDrumsPlayer.StreamPaused = paused;
        if (_bgmHihatsPlayer != null)
            _bgmHihatsPlayer.StreamPaused = paused;
    }

    private void UpdateBgm(double delta)
    {
        if (!_bgmAvailable || _bgmPlayer == null)
            return;
        if (_bgmFadeDirection != 0)
        {
            var duration = _bgmFadeDirection > 0 ? BgmFadeInSeconds : BgmFadeOutSeconds;
            _bgmFade = Mathf.Clamp(_bgmFade + (float)delta * _bgmFadeDirection / duration, 0f, 1f);
        }
        ApplyBgmVolumes();
        if (_bgmFadeDirection > 0 && _bgmFade >= 1f)
            _bgmFadeDirection = 0;
        else if (_bgmFadeDirection < 0 && _bgmFade <= 0f)
        {
            _bgmFadeDirection = 0;
            _bgmPlayer.Stop();
            _bgmDrumsPlayer?.Stop();
            _bgmHihatsPlayer?.Stop();
        }
    }

    private void ApplyBgmVolumes()
    {
        if (_bgmPlayer == null)
            return;
        var melodyDb = Mathf.Lerp(BgmSilentDb, _bgmTargetDb, _bgmFade);
        _bgmPlayer.VolumeDb = melodyDb;
        SetBgmLayerVolume(_bgmDrumsPlayer, _musicBurst.DrumsVolume, melodyDb);
        SetBgmLayerVolume(_bgmHihatsPlayer, _musicBurst.HihatVolume, melodyDb);
    }

    private static void SetBgmLayerVolume(AudioStreamPlayer? player, float layer, float melodyDb)
    {
        if (player == null)
            return;
        player.VolumeDb = layer <= 0.0001f
            ? BgmSilentDb
            : melodyDb + Mathf.LinearToDb(layer);
    }

    private void UpdateMusicBurst(double delta)
    {
        if (_world == null || _paused || _gameOver is { Active: true })
            return;
        _musicBurstAccumulator += delta * 100.0;
        var ticks = (int)_musicBurstAccumulator;
        if (ticks <= 0)
            return;
        _musicBurstAccumulator -= ticks;
        _musicBurst.Tick(_world.AliveZombieCount(), ticks, paused: false);
    }

    private int ActiveCardCount()
    {
        if (_world == null)
            return 0;
        var count = 0;
        for (var i = 0; i < _world.Cards.Length; i++)
            if (_world.Cards[i].Active)
                count++;
        return count;
    }

    private List<(int Slot, int SeedIndex)> ActiveCards()
    {
        var cards = new List<(int Slot, int SeedIndex)>();
        if (_world == null)
            return cards;
        for (var i = 0; i < _world.Cards.Length; i++)
        {
            if (_world.Cards[i].Active)
                cards.Add((i, _world.Cards[i].SeedIndex));
        }
        return cards;
    }

    private void ClearViews()
    {
        foreach (var view in _plantViews.Values)
            view.QueueFree();
        foreach (var view in _zombieViews.Values)
            view.QueueFree();
        foreach (var view in _projectileViews.Values)
            view.QueueFree();
        foreach (var view in _sunViews.Values)
            view.QueueFree();
        foreach (var view in _mowerViews.Values)
            view.QueueFree();
        _plantViews.Clear();
        _zombieViews.Clear();
        _projectileViews.Clear();
        _sunViews.Clear();
        _mowerViews.Clear();
        _projectileMuzzles.Clear();
        _floatingTexts.Clear();
        _particles.Clear();
    }

    // ---------------------------------------------------------------------
    // Main loop helpers
    // ---------------------------------------------------------------------
    private void ConsumeEvents()
    {
        if (_world == null)
            return;
        while (_world.Events.TryDequeue(out var evt))
            HandleEvent(evt);
    }

    private void HandleEvent(in SimEvent evt)
    {
        var type = (SimEventType)evt.Type;
        switch (type)
        {
            case SimEventType.Shoot:
                _audio.Play("shoot");
                if (_plantViews.TryGetValue(evt.Source, out var shooter))
                {
                    shooter.Shoot();
                    var muzzle = shooter.GetMuzzleGlobal();
                    var projectile = FindNewestProjectile(shooter, evt.A);
                    if (muzzle is { } muzzlePoint && projectile is { } fired)
                    {
                        if (_projectileViews.TryGetValue(fired.Id, out var projectileView) &&
                            projectileView != null)
                            projectileView.SetMuzzleOrigin(muzzlePoint, _world?.Tick ?? 0);
                        else
                            _projectileMuzzles[fired.Id] = muzzlePoint;
                        _particles.SpawnBurst(muzzlePoint, new Color(0.55f, 0.85f, 0.25f),
                            3, 26f, 0.25f, 2.2f);
                    }
                }
                break;
            case SimEventType.Hit:
                _audio.Play("hit");
                if (_zombieViews.TryGetValue(evt.Source, out var zombie))
                {
                    zombie.Flash();
                    _particles.SpawnBurst(zombie.Position + new Vector2(46, 56), new Color(0.65f, 0.9f, 0.3f), 4, 42f, 0.3f, 2.5f);
                }
                break;
            case SimEventType.ShieldBroken:
                _audio.Play("newspaper_rip");
                if (_zombieViews.TryGetValue(evt.Source, out var shielded))
                {
                    shielded.OnShieldBroken();
                    _particles.SpawnBurst(shielded.Position + new Vector2(44, 70),
                        new Color(0.92f, 0.9f, 0.78f), 8, 55f, 0.55f, 3.2f);
                }
                break;
            case SimEventType.ZombieDied:
                _audio.Play("zombie_died");
                if (_zombieViews.TryGetValue(evt.Source, out var dead))
                {
                    dead.BeginDeath();
                    _particles.SpawnBurst(dead.Position + new Vector2(45, 66), new Color(0.45f, 0.4f, 0.3f), 7, 55f, 0.5f, 3f);
                }
                break;
            case SimEventType.ZombieSpawned:
                _audio.Play("zombie_spawned");
                break;
            case SimEventType.PlantPlaced:
                _audio.Play("plant_placed");
                if (_plantViews.TryGetValue(evt.Source, out var placedView))
                    _particles.SpawnBurst(placedView.Position + new Vector2(40, 66),
                        new Color(0.5f, 0.42f, 0.25f), 5, 26f, 0.35f, 2.3f);
                break;
            case SimEventType.PlantRemoved:
                _audio.Play("plant_removed");
                if (_plantViews.TryGetValue(evt.Source, out var removed))
                {
                    _particles.SpawnBurst(removed.Position + new Vector2(40, 58), new Color(0.32f, 0.62f, 0.2f), 8, 46f, 0.55f, 3f);
                }
                break;
            case SimEventType.SunCollected:
                _audio.Play("sun_collected");
                _floatingTexts.Add(("+25", new Vector2(45, 52), 0f));
                _particles.SpawnBurst(new Vector2(45, 60), new Color(1f, 0.9f, 0.3f), 6, 34f, 0.4f, 2.3f);
                break;
            case SimEventType.WaveStarted:
                if (_world?.Plan.Definition.Presentation.WaveStartedSound == true)
                    _audio.Play("wave_started");
                GD.Print($"BATTLE wave={evt.A + 1}/{_world?.Waves.NumWaves} count={evt.B} flag={evt.C}");
                UpdateHint();
                break;
            case SimEventType.HugeWave:
                _audio.Play("huge_wave");
                _musicBurst.TriggerHuge();
                SetHint("A huge wave of zombies is approaching!");
                break;
            case SimEventType.MowerTriggered:
                _audio.Play("mower");
                _particles.SpawnBurst(new Vector2(24, 378), new Color(0.55f, 0.52f, 0.45f), 6, 32f, 0.5f, 3f);
                break;
            case SimEventType.LevelWon:
                _audio.Play("win");
                FadeOutBgm();
                _won = true;
                _levelEnded = true;
                _hintBandVisible = false;
                _paused = false;
                _modalLayer.QueueRedraw();
                GD.Print($"BATTLE won level={_world?.Plan.Id} tick={_world?.Tick} sun={_world?.Sun}");
                break;
            case SimEventType.LevelLost:
                _gameOver = new GameOverCutscene();
                _gameOver.Start();
                _gameOverAccumulator = 0;
                _gameOverShake = Vector2.Zero;
                ApplyGameOverShake(Vector2.Zero);
                FadeOutBgm();
                _won = false;
                _levelEnded = false;
                _hintBandVisible = false;
                _paused = false;
                _modalLayer.QueueRedraw();
                GD.Print($"BATTLE lost cutscene start level={_world?.Plan.Id} tick={_world?.Tick} zombieRow={evt.B}");
                break;
        }
    }

    private ProjectileEntity? FindNewestProjectile(PlantView shooter, int projectileType)
    {
        if (_world == null)
            return null;
        var targetX = shooter.Position.X + 44f;
        ProjectileEntity? best = null;
        var bestDistance = float.MaxValue;
        foreach (var (_, projectile) in _world.Projectiles.Active())
        {
            if (projectile.Dead || projectile.Row != shooter.Row ||
                projectile.ProjectileType != projectileType)
                continue;
            var distance = Mathf.Abs(projectile.X - targetX);
            if (distance < bestDistance)
            {
                best = projectile;
                bestDistance = distance;
            }
        }
        return best;
    }

    private void SyncViews(float alpha)
    {
        if (_world == null)
            return;
        var tick = _world.Tick;

        foreach (var (id, plant) in _world.Plants.Active())
        {
            if (!_plantViews.TryGetValue(id, out var view))
            {
                view = new PlantView(id, plant.SeedIndex, _world.Data.GetPlant(plant.SeedIndex).Id,
                    _assets, plant.Row) { Name = $"Plant{id.Slot}" };
                _entityLayer.AddChild(view);
                _plantViews[id] = view;
            }
            view.UpdateFrom(plant, tick);
        }
        RemoveMissing(_plantViews, _world.Plants);

        foreach (var (id, zombie) in _world.Zombies.Active())
        {
            if (!_zombieViews.TryGetValue(id, out var view))
            {
                view = new ZombieView(id, _assets, zombie.Row, zombie.TypeIndex,
                    _world.Data.GetZombie(zombie.TypeIndex).Id) { Name = $"Zombie{id.Slot}" };
                _entityLayer.AddChild(view);
                _zombieViews[id] = view;
            }
            view.UpdateFrom(zombie, tick);
        }

        foreach (var (id, projectile) in _world.Projectiles.Active())
        {
            if (!_projectileViews.TryGetValue(id, out var view))
            {
                var puffDefinition = projectile.ProjectileType == SimCombat.ProjectilePuff
                    ? _assets.BundleReanim?.LoadDefinition("Puff")
                    : null;
                view = new ProjectileView(id,
                    projectile.ProjectileType == SimCombat.ProjectilePuff
                        ? null
                        : _assets.Image("ProjectilePea.png"),
                    projectile.ProjectileType, projectile.Row, puffDefinition) { Name = $"Pea{id.Slot}" };
                _entityLayer.AddChild(view);
                _projectileViews[id] = view;
            }
            if (_projectileMuzzles.Remove(id, out var muzzleOrigin))
                view.SetMuzzleOrigin(muzzleOrigin, tick);
            view.UpdateFrom(projectile, tick);
        }
        RemoveMissing(_projectileViews, _world.Projectiles);

        foreach (var (id, coin) in _world.Coins.Active())
        {
            if (coin.CoinType != 0)
                continue;
            if (!_sunViews.TryGetValue(id, out var view))
            {
                if (_assets.BundleReanim == null)
                    continue;
                view = new SunView(id, _assets.BundleReanim, id.Slot) { Name = $"Sun{id.Slot}" };
                _entityLayer.AddChild(view);
                _sunViews[id] = view;
            }
            view.UpdateFrom(coin, tick);
        }
        RemoveMissing(_sunViews, _world.Coins);

        foreach (var (id, mower) in _world.Mowers.Active())
        {
            if (!_mowerViews.TryGetValue(id, out var view))
            {
                if (_assets.BundleReanim == null)
                    continue;
                view = new MowerView(id, _assets.BundleReanim, mower.Row) { Name = $"Mower{id.Slot}" };
                _entityLayer.AddChild(view);
                _mowerViews[id] = view;
            }
            view.UpdateFrom(mower, tick);
        }
        RemoveMissing(_mowerViews, _world.Mowers);

        foreach (var view in _plantViews.Values)
            view.ApplyAlpha(alpha);
        foreach (var view in _zombieViews.Values)
            view.ApplyAlpha(alpha);
        foreach (var view in _projectileViews.Values)
            view.ApplyAlpha(alpha);
        foreach (var view in _sunViews.Values)
            view.ApplyAlpha(alpha);
        foreach (var view in _mowerViews.Values)
            view.ApplyAlpha(alpha);
    }

    private void RemoveMissing<TView, TEntity>(Dictionary<EntityId, TView> views, EntityPool<TEntity> pool)
        where TView : BattleEntityView
        where TEntity : class
    {
        if (views.Count == 0)
            return;
        List<EntityId>? stale = null;
        foreach (var (id, _) in views)
        {
            if (pool.TryGet(id, out _))
                continue;
            if (views[id] is ZombieView { Dying: true })
                continue;
            (stale ??= new List<EntityId>()).Add(id);
        }
        if (stale == null)
            return;
        foreach (var id in stale)
        {
            views[id].QueueFree();
            views.Remove(id);
        }
    }

    private void UpdateAnimations(double delta)
    {
        foreach (var plant in _plantViews.Values)
            plant.Tick();

        List<EntityId>? finished = null;
        foreach (var (id, zombie) in _zombieViews)
        {
            zombie.TickFlash(delta);
            if (zombie.Dying && zombie.TickDeath(delta))
                (finished ??= new List<EntityId>()).Add(id);
        }
        if (finished != null)
        {
            foreach (var id in finished)
            {
                _zombieViews[id].QueueFree();
                _zombieViews.Remove(id);
            }
        }
    }

    private void UpdateFloatingTexts(double delta)
    {
        for (var i = _floatingTexts.Count - 1; i >= 0; i--)
        {
            var text = _floatingTexts[i];
            text.Age += (float)delta;
            if (text.Age > 0.9f)
            {
                _floatingTexts.RemoveAt(i);
                continue;
            }
            _floatingTexts[i] = text;
        }
    }

    private void UpdateHint()
    {
        if (_world == null || _paused || _levelEnded)
            return;
        _zombieSeen = _world.AliveZombieCount() > 0;
        var hintBand = _world.Plan.Definition.Presentation.HintBand;
        _hintBandVisible = hintBand != null && !(hintBand.HideAfterFirstZombie && _zombieSeen);
        if (IsShovelVisible && !_zombieSeen)
        {
            _hint = _shovelMode ? "Click on a plant to dig it up!" : "Click on the shovel to pick it up!";
            return;
        }
        if (_selectedSlot >= 0 && !_selectionSuppressed)
        {
            _hint = "Click on the grass to plant your seed!";
            return;
        }
        if (_world.AliveZombieCount() > 0)
        {
            _hint = "Collect sun and defend your lawn!";
            return;
        }
        if (HasAnyPlant())
        {
            _hint = "Click on the falling sun to collect it!";
            return;
        }
        _hint = "Click on a seed packet to pick it up!";
    }

    private bool HasAnyPlant()
    {
        if (_world == null)
            return false;
        foreach (var (_, plant) in _world.Plants.Active())
            if (!plant.Dead)
                return true;
        return false;
    }

    private void SetHint(string text) => _hint = text;

    private void FlashSunCounterOnFailedPurchase() => _sunFlashCounter = 20;

    private void QueueDynamicRedraws()
    {
        _shadowLayer.QueueRedraw();
        _hudBaseLayer.QueueRedraw();
        _hudTextLayer.QueueRedraw();
        _chooserLayer.QueueRedraw();
        _modalLayer.QueueRedraw();
    }

    private void QueueRedrawAll()
    {
        _backgroundLayer.QueueRedraw();
        _shadowLayer.QueueRedraw();
        _hudBaseLayer.QueueRedraw();
        _hudTextLayer.QueueRedraw();
        _chooserLayer.QueueRedraw();
        _modalLayer.QueueRedraw();
    }

    // ---------------------------------------------------------------------
    // Input
    // ---------------------------------------------------------------------
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            _mouse = motion.Position;
            _mouseInside = new Rect2(0, 0, ReferenceWidth, ReferenceHeight).HasPoint(_mouse);
            return;
        }
        if (@event is not InputEventMouseButton button || !button.Pressed)
            return;
        _mouse = button.Position;
        _mouseInside = true;
        if (_screen == ScreenMode.SeedChooser)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleChooserClick(button.Position);
                AcceptEvent();
            }
            return;
        }
        if (button.ButtonIndex == MouseButton.Left)
        {
            HandleClick(button.Position);
            AcceptEvent();
        }
        else if (button.ButtonIndex == MouseButton.Right)
        {
            CancelSelection();
            AcceptEvent();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (_screen == ScreenMode.SeedChooser)
        {
            switch (key.Keycode)
            {
                case Key.Space:
                case Key.Enter:
                    StartBattleWithSelection();
                    AcceptEvent();
                    break;
                case Key.R:
                    RandomizeChooser();
                    AcceptEvent();
                    break;
                case Key.Escape:
                    _chooserHint = "Choose plants, then click LET'S ROCK.";
                    AcceptEvent();
                    break;
            }
            return;
        }
        switch (key.Keycode)
        {
            case Key.Escape:
                if (_levelEnded)
                    return;
                TogglePause();
                AcceptEvent();
                break;
            case Key.R:
                RestartLevel();
                AcceptEvent();
                break;
            case Key.S:
                if (_levelEnded || _paused)
                    return;
                _shovelMode = !_shovelMode;
                _audio.Play("shovel");
                _selectionSuppressed = false;
                if (_shovelMode)
                    _selectedSlot = -1;
                AcceptEvent();
                break;
            case Key.Key1:
            case Key.Key2:
            case Key.Key3:
            case Key.Key4:
            case Key.Key5:
            case Key.Key6:
            case Key.Key7:
            case Key.Key8:
            case Key.Key9:
            {
                if (_levelEnded || _paused || _world == null)
                    return;
                var slot = (int)key.Keycode - (int)Key.Key1;
                TrySelectCard(slot);
                AcceptEvent();
                break;
            }
        }
    }

    private void HandleClick(Vector2 position)
    {
        if (_world == null)
            return;

        if (IsShovelTutorialActive)
        {
            AdvanceShovelTutorial(position);
            return;
        }

        if (_levelEnded)
        {
            var victoryName = _world.Plan.Definition.Presentation.VictoryArt;
            var victoryArt = !string.IsNullOrWhiteSpace(victoryName) && _assets.Image(victoryName) != null;
            var restartRect = _won
                ? (victoryArt ? EndRestartRect : FallbackRestartRect)
                : LoseRestartRect;
            if (!_won && LoseMainMenuRect.HasPoint(position))
            {
                _audio.Play("button");
                GetTree().ReloadCurrentScene();
                return;
            }
            if (restartRect.HasPoint(position))
            {
                _audio.Play("button");
                if (_won && victoryArt)
                    GoToNextLevel();
                else
                    RestartLevel();
            }
            return;
        }
        if (_paused)
        {
            if (PauseResumeRect.HasPoint(position))
                TogglePause();
            else if (PauseRestartRect.HasPoint(position))
                RestartLevel();
            return;
        }
        if (MenuRect.HasPoint(position))
        {
            TogglePause();
            return;
        }
        if (IsShovelVisible && ShovelRect.HasPoint(position))
        {
            _shovelMode = !_shovelMode;
            _audio.Play("shovel");
            if (_shovelMode)
                _selectedSlot = -1;
            return;
        }

        if (TryCollectSun(position))
            return;

        for (var slot = 0; slot < _world.Cards.Length; slot++)
        {
            if (!_world.Cards[slot].Active)
                continue;
            if (GetCardRect(slot).HasPoint(position))
            {
                TrySelectCard(slot);
                return;
            }
        }

        var gridX = (int)((position.X - BoardX) / CellWidth);
        var gridY = (int)((position.Y - BoardY) / CellHeight);
        if (position.X < BoardX || position.X >= BoardX + BoardGeometry.Columns * CellWidth ||
            position.Y < BoardY || position.Y >= BoardY + _world.Layout.Rows * CellHeight)
            return;

        if (_shovelMode)
        {
            if (_world.TryShovel(gridX, gridY))
            {
                _shovelMode = false;
                SetHint("Plant another seed!");
            }
            else
            {
                SetHint("Pick a plant to dig up!");
            }
            return;
        }

        if (_selectedSlot >= 0 && !_selectionSuppressed)
        {
            if (!_world.IsPlayableRow(gridY))
            {
                SetHint("Plant on the grass!");
                return;
            }
            var planted = _world.TryPlant(_selectedSlot, gridX, gridY);
            if (planted != null)
            {
                _particles.SpawnBurst(new Vector2(BoardX + gridX * CellWidth + 40, BoardY + gridY * CellHeight + 72),
                    new Color(0.45f, 0.35f, 0.2f), 5, 28f, 0.35f, 2.5f);
                _selectedSlot = -1;
                _selectionSuppressed = false;
                SetHint("Click on the falling sun to collect it!");
            }
            else
            {
                var card = _world.Cards[_selectedSlot];
                var def = _world.Data.GetPlant(card.SeedIndex);
                if (card.CooldownTicks > 0)
                    SetHint("This seed packet is recharging!");
                else if (_world.Sun < def.Cost)
                {
                    SetHint("Not enough sun!");
                    FlashSunCounterOnFailedPurchase();
                }
                else
                    SetHint("There is already a plant there!");
            }
        }
    }

    private bool TryCollectSun(Vector2 position)
    {
        if (_world == null)
            return false;
        foreach (var (id, coin) in _world.Coins.Active())
        {
            if (coin.Dead || coin.CoinType != 0)
                continue;
            var center = new Vector2(coin.X + 3f, coin.Y - 14f);
            if (center.DistanceTo(position) > 32f)
                continue;
            if (_world.CollectSun(id))
            {
                if (_sunViews.TryGetValue(id, out var view))
                {
                    view.QueueFree();
                    _sunViews.Remove(id);
                }
                _particles.SpawnBurst(center, new Color(1f, 0.9f, 0.3f), 8, 38f, 0.4f, 2.5f);
                return true;
            }
        }
        return false;
    }

    private void TrySelectCard(int slot)
    {
        if (_world == null || slot < 0 || slot >= _world.Cards.Length)
            return;
        var card = _world.Cards[slot];
        if (!card.Active)
            return;
        if (_selectedSlot == slot && !_selectionSuppressed)
        {
            _selectionSuppressed = true;
            return;
        }
        if (card.CooldownTicks > 0)
        {
            SetHint("This seed packet is recharging!");
            return;
        }
        var def = _world.Data.GetPlant(card.SeedIndex);
        if (_world.Sun < def.Cost)
        {
            SetHint("Not enough sun!");
            FlashSunCounterOnFailedPurchase();
            return;
        }
        _selectedSlot = slot;
        _selectionSuppressed = false;
        _shovelMode = false;
        _world.SelectCard(slot);
        _audio.Play("card");
        SetHint("Click on the grass to plant your seed!");
    }

    private void CancelSelection()
    {
        if (_world == null)
            return;
        if (_selectedSlot >= 0)
            _selectionSuppressed = true;
        _shovelMode = false;
    }

    private readonly record struct SeedBankLayout(
        int Slots, int AreaX, int AreaWidth, int FirstCardX, int Pitch, int FrameWidth, int FrameHeight,
        int ArtWidth, int ArtHeight, int ShovelX, int ShovelWidth, int ShovelHeight,
        bool HasShovel);

    /// <summary>
    /// Data-driven packet layout. 3-slot values come from the original
    /// first_center 132 / pitch 75 / frame 72x70 / art 50x70 reference; 6-slot
    /// uses the 2-1 slot area 60..455 (first measured packet at 95, pitch 59);
    /// 10-slot keeps the original 79/51 formula. No level-id branches.
    /// </summary>
    private SeedBankLayout CurrentSeedBankLayout()
    {
        var requested = _world?.Plan.Definition.Presentation?.SeedBankSlots ?? 0;
        var active = ActiveCardCount();
        var slots = requested > 0 ? Math.Max(requested, active) : Math.Max(3, active);
        if (slots <= 1)
            return new SeedBankLayout(1, 0, 446, 96, 75, 72, 70, 50, 70, 610, 70, 72, false);
        if (slots == 2)
            return new SeedBankLayout(2, 0, 446, 96, 75, 72, 70, 50, 70, 610, 70, 72, false);
        if (slots == 3)
            return new SeedBankLayout(3, 0, 446, 96, 75, 72, 70, 50, 70, 610, 70, 72, false);
        if (slots == 6)
            return new SeedBankLayout(6, 60, 395, 95, 59, 59, 70, 50, 70, 460, 70, 60, true);
        if (slots >= 10)
            return new SeedBankLayout(10, 0, 599, 79, 51, 50, 70, 50, 70, 610, 70, 72, true);
        return new SeedBankLayout(slots, 0, 446, 85, 59, 50, 70, 50, 70, 610, 70, 72, true);
    }

    private Rect2 GetCardFrameRect(int slot)
    {
        var layout = CurrentSeedBankLayout();
        return new Rect2(layout.FirstCardX + slot * layout.Pitch, SeedSlotY,
            layout.FrameWidth, layout.FrameHeight);
    }

    private Rect2 GetCardArtRect(int slot)
    {
        var layout = CurrentSeedBankLayout();
        var frame = GetCardFrameRect(slot);
        return new Rect2(frame.Position, layout.ArtWidth, layout.ArtHeight);
    }

    private Rect2 GetCardRect(int slot) => GetCardFrameRect(slot);

    /// <summary>Original Board::GetSeedBankExtraWidth (0x41C290).</summary>
    private static int SeedBankExtraWidth(int count) => count switch
    {
        <= 6 => 0,
        7 => 60,
        8 => 76,
        9 => 112,
        _ => 153,
    };

    private Vector2 GridCenter(int column, int row) =>
        new(BoardX + (column + 0.5f) * CellWidth, BoardY + (row + 0.5f) * CellHeight);

    private static int ExpectedReplayCountdown(LevelPlan plan) =>
        plan.Waves.FirstCountdownReplayTicks > 0
            ? plan.Waves.FirstCountdownReplayTicks
            : plan.Waves.FirstCountdownTicks;

    // ---------------------------------------------------------------------
    // Retained Choose Your Plants flow (future chooser-mode levels only)
    // ---------------------------------------------------------------------
    private int RequiredChooserCount =>
        _world?.Plan.CardSelection == CardSelectionMode.Chooser
            ? Math.Min(_world.Plan.ChooserRequired, _world.Plan.ChooserPoolSeedIndices.Count)
            : 0;

    private IReadOnlyList<int> ChooserPool =>
        _world?.Plan.ChooserPoolSeedIndices ?? Array.Empty<int>();

    private void SelectFirstChooserForDemo()
    {
        var pool = ChooserPool;
        for (var i = 0; i < RequiredChooserCount && i < pool.Count; i++)
            ToggleChooserSeed(pool[i]);
        _chooserHint = "Selected 6 plants for the demo screenshot.";
        _chooserLayer.QueueRedraw();
    }

    private void ShowSeedChooser()
    {
        if (_world == null)
            return;
        _chooserLayer.Visible = true;
        _screen = ScreenMode.SeedChooser;
        _chooserSelected.Clear();
        _chooserHint = "";
        _paused = false;
        _levelEnded = false;
        _won = false;
        _hintBandVisible = false;
        _chooserLayer.QueueRedraw();
        _audio.SoundEnabled = !_muteRequested && !_selfTest && _demo == DemoPhase.None;
        GD.Print($"BATTLE seed chooser level={_world.Plan.Id} required={RequiredChooserCount} " +
                 $"selected=[{string.Join(",", _chooserSelected)}]");
    }

    private void RunChooserSelfTest(LevelPlan chooserPlan, Action<string, bool> check)
    {
        check("chooser screen shown", _screen == ScreenMode.SeedChooser);
        check("chooser requires six",
            RequiredChooserCount == 6 && chooserPlan.ChooserRequired == 6);
        check("chooser pool matches plan",
            ChooserPool.SequenceEqual(chooserPlan.ChooserPoolSeedIndices));
        check("chooser starts empty", _chooserSelected.Count == 0);
        check("chooser pool cards available",
            ChooserPool.All(seed => CardPacket(seed) != null));
        check("chooser title assets",
            _assets.Image("seed_chooser_background.png") != null &&
            _assets.Image("seed_chooser_title.png") != null);

        HandleChooserClick(LetRockRect.GetCenter());
        check("chooser blocks before required",
            _screen == ScreenMode.SeedChooser && _chooserSelected.Count == 0 &&
            _chooserHint.Contains("Select 6"));

        var pool = ChooserPool;
        for (var i = 0; i < 5 && i < pool.Count; i++)
            HandleChooserClick(GetChooserCellRect(i).GetCenter());
        check("chooser keeps selection order",
            _chooserSelected.SequenceEqual(pool.Take(5)));
        HandleChooserClick(LetRockRect.GetCenter());
        check("chooser still blocks at five",
            _screen == ScreenMode.SeedChooser && _chooserSelected.Count == 5);

        if (pool.Count > 5)
            HandleChooserClick(GetChooserCellRect(5).GetCenter());
        check("chooser accepts six", _chooserSelected.Count == 6);

        if (pool.Count > 6)
        {
            var firstSelected = _chooserSelected[0];
            HandleChooserClick(GetChooserCellRect(6).GetCenter());
            check("chooser caps selection at six",
                _chooserSelected.Count == 6 &&
                !_chooserSelected.Contains(firstSelected) &&
                _chooserSelected[^1] == pool[6]);
        }

        var expected = _chooserSelected.ToList();
        HandleChooserClick(LetRockRect.GetCenter());
        check("chooser starts battle", _screen == ScreenMode.Battle);
        var chooserSubtreeHidden = !_chooserLayer.IsVisibleInTree();
        foreach (var child in _chooserLayer.GetChildren())
            if (child is CanvasItem childItem && childItem.IsVisibleInTree())
                chooserSubtreeHidden = false;
        check("chooser layer and children hidden after start", chooserSubtreeHidden);
        check("chooser card count", ActiveCardCount() == 6);
        var orderOk = expected.Count == 6 && _world != null;
        for (var i = 0; i < expected.Count; i++)
            orderOk &= _world != null && i < _world.Cards.Length && _world.Cards[i].Active &&
                       _world.Cards[i].SeedIndex == expected[i];
        check("chooser selection order becomes card order", orderOk);
    }

    private void StartBattleWithSelection()
    {
        if (_world == null)
            return;
        var required = RequiredChooserCount;
        if (_chooserSelected.Count != required)
        {
            _chooserHint = $"Select {required} plants before LET'S ROCK!";
            _chooserLayer.QueueRedraw();
            return;
        }
        var chosen = _chooserSelected.ToList();
        _screen = ScreenMode.Battle;
        _chooserHint = "";
        StartLevel(chosen, showChooser: false);
        GD.Print($"BATTLE chooser start level={_world.Plan.Id} cards=[{string.Join(",", chosen)}]");
    }

    private void RandomizeChooser()
    {
        var required = RequiredChooserCount;
        var pool = ChooserPool.ToList();
        for (var i = pool.Count - 1; i > 0; i--)
        {
            var j = _rng.RandiRange(0, i);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        _chooserSelected.Clear();
        _chooserSelected.AddRange(pool.Take(required));
        _chooserHint = "Random plant selection.";
        _chooserLayer.QueueRedraw();
    }

    private void ToggleChooserSeed(int seedIndex)
    {
        if (!ChooserPool.Contains(seedIndex))
            return;
        var index = _chooserSelected.IndexOf(seedIndex);
        if (index >= 0)
        {
            _chooserSelected.RemoveAt(index);
            _chooserHint = "Plant removed.";
            return;
        }
        if (_chooserSelected.Count >= RequiredChooserCount && _chooserSelected.Count > 0)
            _chooserSelected.RemoveAt(0);
        _chooserSelected.Add(seedIndex);
        _chooserHint = "Plant added.";
    }

    private Rect2 GetChooserCellRect(int seedIndex)
    {
        var column = seedIndex % ChooserColumns;
        var row = seedIndex / ChooserColumns;
        return new Rect2(ChooserGridX + column * ChooserCellWidth,
            ChooserGridY + row * ChooserCellHeight, ChooserCellWidth, ChooserCellHeight);
    }

    private int FindCardSlot(int seedIndex)
    {
        if (_world == null)
            return -1;
        for (var i = 0; i < _world.Cards.Length; i++)
        {
            var card = _world.Cards[i];
            if (card.Active && card.SeedIndex == seedIndex)
                return i;
        }
        return -1;
    }

    private void HandleChooserClick(Vector2 position)
    {
        if (_screen != ScreenMode.SeedChooser || _world == null)
            return;
        if (LetRockRect.HasPoint(position))
        {
            StartBattleWithSelection();
            return;
        }
        if (RandomRect.HasPoint(position))
        {
            RandomizeChooser();
            return;
        }
        if (AlmanacRect.HasPoint(position))
        {
            _chooserHint = "Almanac is not implemented in this slice.";
            return;
        }
        if (ShopRect.HasPoint(position))
        {
            _chooserHint = "Crazy Dave's shop is not implemented in this slice.";
            return;
        }
        if (MenuRect.HasPoint(position))
        {
            _chooserHint = "Choose plants, then click LET'S ROCK.";
            return;
        }
        for (var i = _chooserSelected.Count - 1; i >= 0; i--)
        {
            if (!GetCardRect(i).HasPoint(position))
                continue;
            _chooserSelected.RemoveAt(i);
            _chooserHint = "Plant removed from the seed bank.";
            return;
        }
        var pool = ChooserPool;
        for (var i = 0; i < pool.Count; i++)
        {
            if (GetChooserCellRect(i).HasPoint(position))
            {
                ToggleChooserSeed(pool[i]);
                return;
            }
        }
    }

    private void TogglePause()
    {
        if (_levelEnded)
            return;
        _paused = !_paused;
        _audio.Play(_paused ? "pause" : "button");
        ToggleBgmPause(_paused);
        _entityLayer.ProcessMode = _paused ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        _modalLayer.QueueRedraw();
    }

    private void AdvanceGameOverCutscene(double delta)
    {
        if (_gameOver == null)
            return;
        _gameOverAccumulator += delta * 100.0;
        var ticks = (int)_gameOverAccumulator;
        if (ticks > 0)
        {
            _gameOverAccumulator -= ticks;
            var flags = _gameOver.Advance(ticks);
            if ((flags & 3) != 0)
                _audio.Play("chomp");
            if ((flags & 4) != 0)
                _audio.Play("scream");
            if ((flags & 8) != 0)
            {
                _levelEnded = true;
                _won = false;
                ApplyGameOverShake(Vector2.Zero);
                _audio.Play("lose");
                _modalLayer.QueueRedraw();
                GD.Print($"BATTLE lost cutscene done level={_world?.Plan.Id} tick={_world?.Tick}");
            }
        }

        if (_gameOver is { Active: true, ShakeActive: true })
        {
            var shake = new Vector2(
                Mathf.Sin(_gameOver.Ticks * 1.7f) * 2f,
                Mathf.Cos(_gameOver.Ticks * 2.3f) * 1.5f);
            ApplyGameOverShake(shake);
        }
        else
        {
            ApplyGameOverShake(Vector2.Zero);
        }
    }

    private void ApplyGameOverShake(Vector2 offset)
    {
        _gameOverShake = offset;
        _backgroundLayer.Position = offset;
        _entityLayer.Position = offset;
        _hudBaseLayer.Position = offset;
        _hudTextLayer.Position = offset;
    }

    private void RestartLevel()
    {
        StartLevel(replay: true);
        _modalLayer.QueueRedraw();
    }

    private void AdvanceShovelTutorial(Vector2 position)
    {
        var tutorial = ShovelTutorial;
        if (tutorial == null)
        {
            _shovelTutorialStage = ShovelTutorialStage.Done;
            return;
        }

        if (_shovelTutorialStage == ShovelTutorialStage.Dave)
        {
            _shovelTutorialStage = ShovelTutorialStage.Shovel;
            _audio.Play("button");
            _shovelTutorialLayer.QueueRedraw();
            return;
        }

        if (_shovelTutorialStage == ShovelTutorialStage.Shovel && ShovelRect.HasPoint(position))
        {
            _shovelTutorialStage = ShovelTutorialStage.Done;
            _shovelMode = true;
            _audio.Play("shovel");
            _shovelTutorialLayer.QueueRedraw();
            QueueDynamicRedraws();
            UpdateHint();
        }
    }

    private void GoToNextLevel()
    {
        var next = FindLevel(_world?.Plan.Definition.NextLevel);
        if (next != null)
        {
            _currentLevel = next;
            StartLevel();
            return;
        }
        RestartLevel();
    }

    private void EndRestart()
    {
        _levelEnded = false;
        _paused = false;
        _won = false;
        StartLevel(replay: true);
    }

    // ---------------------------------------------------------------------
    // Background / shadows
    // ---------------------------------------------------------------------
    private void DrawBackground(CanvasItem canvas)
    {
        var plan = _world?.Plan;
        var presentation = plan?.Definition.Presentation;
        var backgroundName = presentation?.Background;
        var background = !string.IsNullOrWhiteSpace(backgroundName) ? _assets.Image(backgroundName) : null;
        if (background != null)
        {
            canvas.DrawTextureRect(background,
                new Rect2(presentation?.BackgroundOffsetX ?? 0,
                    presentation?.BackgroundOffsetY ?? 0,
                    background.GetWidth(), background.GetHeight()), false);
        }
        else
        {
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.42f, 0.55f, 0.25f));
        }

        if (presentation != null)
        {
            foreach (var row in presentation.SodRows)
            {
                var sod = _assets.Image(row.Texture);
                if (sod != null)
                    canvas.DrawTexture(sod, new Vector2(row.X, row.Y));
            }

            if (_world?.Graves.Count > 0)
            {
                var atlas = _assets.Image("Tombstones_atlas.png");
                var mounds = _assets.Image("Tombstone_mounds.png");
                var fallbackGrave = _assets.Image("Night_grave_graphic.png");
                foreach (var grave in _world.Graves)
                {
                    var dest = new Rect2(grave.X - 3, grave.Y + 9, 86, 91);
                    canvas.DrawCircle(new Vector2(grave.X + 40, grave.Y + 92), 22,
                        new Color(0f, 0f, 0f, 0.26f));
                    if (atlas == null)
                    {
                        if (fallbackGrave != null)
                            canvas.DrawTexture(fallbackGrave, new Vector2(grave.X - 4, grave.Y - 14));
                        continue;
                    }
                    var variant = Math.Abs(grave.Counter) % 20;
                    var source = new Rect2((variant % 5) * 86, (variant / 5) * 91, 86, 91);
                    if (mounds != null)
                        canvas.DrawTextureRectRegion(mounds, dest, source);
                    canvas.DrawTextureRectRegion(atlas, dest, source);
                }
            }

            if (_hintBandVisible && _hint.Length > 0 && presentation.HintBand is { } hintBand)
                canvas.DrawRect(new Rect2(0, hintBand.Y, ReferenceWidth, hintBand.Height),
                    new Color(0, 0, 0, 0.5f));
        }
    }

    private void DrawShadows(CanvasItem canvas)
    {
        var shadow = _assets.Image("plantshadow.png");
        foreach (var view in _plantViews.Values)
        {
            var center = view.Position + new Vector2(40, 72);
            if (shadow != null)
                canvas.DrawTextureRect(shadow, new Rect2(center.X - 43, center.Y - 18, 86, 36), false,
                    new Color(0f, 0f, 0f, 0.32f));
            else
                canvas.DrawCircle(center, 26, new Color(0f, 0f, 0f, 0.25f));
        }
        foreach (var view in _zombieViews.Values)
        {
            var center = view.Position + new Vector2(36, 124);
            if (shadow != null)
                canvas.DrawTextureRect(shadow, new Rect2(center.X - 34, center.Y - 14, 68, 28), false,
                    new Color(0f, 0f, 0f, 0.3f));
        }
        foreach (var view in _mowerViews.Values)
            canvas.DrawCircle(view.Position + new Vector2(28, 62), 18, new Color(0f, 0f, 0f, 0.22f));
    }

    // ---------------------------------------------------------------------
    // HUD
    // ---------------------------------------------------------------------
    private void DrawHudBase(CanvasItem canvas)
    {
        var cardCount = ActiveCardCount();
        var layout = CurrentSeedBankLayout();
        var bank = _assets.Image("SeedBank.png");
        if (bank != null)
        {
            canvas.DrawTexture(bank, Vector2.Zero);
            var extraWidth = SeedBankExtraWidth(layout.Slots);
            if (extraWidth > 0)
            {
                canvas.DrawRect(new Rect2(446, 0, extraWidth, 87), new Color(0.32f, 0.16f, 0.06f));
                canvas.DrawRect(new Rect2(446, 0, extraWidth, 87),
                    new Color(0.72f, 0.5f, 0.2f, 0.55f), false, 2);
            }
            for (var i = 0; i < 9; i++)
                canvas.DrawRect(new Rect2(446 + i, 2 + i, 1, 83 - i * 2), new Color(0f, 0f, 0f, 0.18f - i * 0.02f));
        }
        else
            canvas.DrawRect(new Rect2(0, 0, 455, 87), new Color(0.42f, 0.19f, 0.07f));
        var sunBank = _assets.Image("SunBank.png");
        if (sunBank != null)
            canvas.DrawTexture(sunBank, Vector2.Zero);

        if (_world != null)
        {
            for (var slot = 0; slot < layout.Slots; slot++)
            {
                var rect = GetCardArtRect(slot);
                canvas.DrawRect(new Rect2(rect.Position + new Vector2(5, 8), rect.Size),
                    new Color(0f, 0f, 0f, 0.2f));
            }
            for (var slot = 0; slot < _world.Cards.Length; slot++)
            {
                var card = _world.Cards[slot];
                if (!card.Active)
                    continue;
                var rect = GetCardArtRect(slot);
                var packet = CardPacket(card.SeedIndex);
                if (packet != null)
                {
                    canvas.DrawTextureRect(packet, rect, false);
                }
                else
                {
                    DrawFallbackPacket(canvas, rect, card.SeedIndex);
                }
            }
        }

        DrawMenuButton(canvas);

        if (IsShovelVisible)
        {
            var shovelBank = _assets.Image("ShovelBank.png");
            if (shovelBank != null)
                canvas.DrawTextureRect(shovelBank, ShovelRect, false);
            var shovel = _assets.Image("Shovel.png");
            if (shovel != null)
                canvas.DrawTextureRect(shovel,
                    new Rect2(ShovelRect.Position + new Vector2(5, 0),
                        new Vector2(60, Mathf.Min(60, ShovelRect.Size.Y))), false);
        }
    }

    private void DrawFallbackPacket(CanvasItem canvas, Rect2 rect, int seedIndex)
    {
        var accent = seedIndex switch
        {
            SimCombat.SeedPeashooter => new Color(0.30f, 0.75f, 0.20f),
            SimCombat.SeedSunflower => new Color(0.95f, 0.78f, 0.18f),
            SimCombat.SeedCherryBomb => new Color(0.80f, 0.15f, 0.12f),
            SimCombat.SeedWallNut => new Color(0.55f, 0.34f, 0.12f),
            SimCombat.SeedPotatoMine => new Color(0.62f, 0.42f, 0.20f),
            SimCombat.SeedSnowPea => new Color(0.35f, 0.82f, 0.95f),
            SimCombat.SeedChomper => new Color(0.62f, 0.30f, 0.72f),
            SimCombat.SeedRepeater => new Color(0.24f, 0.62f, 0.18f),
            _ => new Color(0.4f, 0.5f, 0.3f),
        };
        canvas.DrawRect(rect, new Color(0.18f, 0.2f, 0.12f));
        canvas.DrawRect(rect.Grow(-2), new Color(0.36f, 0.42f, 0.28f));
        canvas.DrawRect(new Rect2(rect.Position + new Vector2(4, 4), new Vector2(rect.Size.X - 8, 46)),
            accent.Darkened(0.5f));
        canvas.DrawCircle(rect.Position + new Vector2(25, 29), 14, accent);
        if (_fontSmall != null)
        {
            var def = _world?.Data.GetPlant(seedIndex);
            var cost = def?.Cost.ToString(CultureInfo.InvariantCulture) ?? "?";
            _fontSmall.DrawCentered(canvas, cost, new Vector2(rect.Position.X + 25, rect.Position.Y + 60),
                0.62f, UiCream);
        }
    }

    private Texture2D? CardPacket(int seedIndex)
    {
        if (_world == null)
            return null;
        var plant = _world.Data.GetPlant(seedIndex);
        var packets = _world.Plan.Definition.Ui.CardPackets;
        if (packets.TryGetValue(plant.Id, out var overrideName) && !string.IsNullOrWhiteSpace(overrideName))
            return _assets.Image(overrideName);
        var genericName = "packet_" + plant.Id.Replace("_", string.Empty).ToLowerInvariant() + ".png";
        return _assets.Image(genericName);
    }

    private bool IsShovelVisible => _world?.Plan.Definition.Presentation.ShowShovel == true;

    private LevelShovelTutorialDefinition? ShovelTutorial =>
        _world?.Plan.Definition.Presentation.ShovelTutorial;

    private bool IsShovelTutorialActive =>
        _shovelTutorialStage is ShovelTutorialStage.Dave or ShovelTutorialStage.Shovel;

    private bool IsSeedBankHidden =>
        ShovelTutorial is { HideSeedBank: true } && IsShovelTutorialActive;

    private void CompleteShovelTutorialForTest()
    {
        if (!IsShovelTutorialActive)
            return;
        if (_shovelTutorialStage == ShovelTutorialStage.Dave)
            AdvanceShovelTutorial(new Vector2(400, 300));
        if (_shovelTutorialStage == ShovelTutorialStage.Shovel)
            AdvanceShovelTutorial(ShovelRect.GetCenter());
    }

    private void CompleteChooserForSelfTest()
    {
        if (_screen != ScreenMode.SeedChooser ||
            _world?.Plan.CardSelection != CardSelectionMode.Chooser)
            return;
        var pool = ChooserPool;
        _chooserSelected.Clear();
        for (var i = 0; i < RequiredChooserCount && i < pool.Count; i++)
            _chooserSelected.Add(pool[i]);
        _chooserHint = "";
        StartBattleWithSelection();
    }

    private void DrawMenuButton(CanvasItem canvas)
    {
        var button = _assets.Image("menu_button.png");
        if (button != null)
        {
            canvas.DrawTextureRect(button, MenuRect, false);
            return;
        }
        var left = _assets.Image("button_left.png");
        var middle = _assets.Image("button_middle.png");
        var right = _assets.Image("button_right.png");
        if (left == null || middle == null || right == null)
        {
            canvas.DrawRect(MenuRect, new Color(0.23f, 0.24f, 0.3f));
            return;
        }
        var scale = MenuRect.Size.Y / 46f;
        var leftWidth = 36f * scale;
        var rightWidth = 35f * scale;
        var middleWidth = Mathf.Max(1f, MenuRect.Size.X - leftWidth - rightWidth);
        canvas.DrawTextureRectRegion(left, new Rect2(MenuRect.Position, new Vector2(leftWidth, MenuRect.Size.Y)),
            new Rect2(0, 0, 36, 46));
        canvas.DrawTextureRectRegion(middle,
            new Rect2(MenuRect.Position.X + leftWidth, MenuRect.Position.Y, middleWidth, MenuRect.Size.Y),
            new Rect2(0, 0, 46, 46));
        canvas.DrawTextureRectRegion(right,
            new Rect2(MenuRect.Position.X + leftWidth + middleWidth, MenuRect.Position.Y,
                rightWidth, MenuRect.Size.Y), new Rect2(0, 0, 35, 46));
    }

    private void DrawHudText(CanvasItem canvas)
    {
        if (_world == null)
            return;

        // Hovered cell (only while a packet or the shovel is armed).
        if ((_selectedSlot >= 0 && !_selectionSuppressed) || _shovelMode)
        {
            if (_mouseInside)
            {
                var gridX = (int)((_mouse.X - BoardX) / CellWidth);
                var gridY = (int)((_mouse.Y - BoardY) / CellHeight);
                if (gridX >= 0 && gridX < BoardGeometry.Columns && gridY >= 0 && gridY < _world.Layout.Rows)
                {
                    var cell = new Rect2(BoardX + gridX * CellWidth, BoardY + gridY * CellHeight,
                        CellWidth, CellHeight);
                    var playable = _world.IsPlayableRow(gridY);
                    canvas.DrawRect(cell, playable ? new Color(1f, 1f, 1f, 0.16f) : new Color(1f, 0.15f, 0.1f, 0.18f));
                    canvas.DrawRect(cell, playable ? new Color(1f, 1f, 1f, 0.5f) : new Color(1f, 0.3f, 0.2f, 0.6f), false, 2);
                }
            }
        }

        // Seed packet cooldown / affordability masks.
        for (var slot = 0; slot < _world.Cards.Length; slot++)
        {
            var card = _world.Cards[slot];
            if (!card.Active)
                continue;
            var rect = GetCardArtRect(slot);
            if (card.CooldownTicks > 0 && card.TotalCooldownTicks > 0)
            {
                var progress = 1f - card.CooldownTicks / (float)card.TotalCooldownTicks;
                canvas.DrawRect(rect, new Color(0f, 0f, 0f, 0.52f));
                canvas.DrawRect(new Rect2(rect.Position.X + 3, rect.Position.Y + rect.Size.Y - rect.Size.Y * progress + 3,
                    rect.Size.X - 6, Mathf.Max(0f, rect.Size.Y * progress - 6)), new Color(0.55f, 0.9f, 0.35f, 0.18f));
            }
            // Original 1-1 picked packets lift without a bright selection ring.
        }

        // Sun counter.
        if (_fontSun != null)
        {
            var sunColor = _sunFlashCounter > 0 && _sunFlashCounter % 20 < 10
                ? new Color(1f, 0f, 0f)
                : UiInk;
            _fontSun.DrawCentered(canvas, _world.Sun.ToString(CultureInfo.InvariantCulture),
                SunCounterCenter, 0.65f, sunColor);
        }

        // Level label.
        DrawFlagMeter(canvas);
        var meterVisible = IsFlagMeterVisible();
        var ui = _world.Plan.Definition.Ui;
        var labelName = meterVisible ? ui.LabelArtMeter : ui.LabelArt;
        var label = !string.IsNullOrWhiteSpace(labelName) ? _assets.Image(labelName) : null;
        if (label != null)
        {
            canvas.DrawTextureRect(label,
                meterVisible ? new Rect2(518, 572, 82, 28) : new Rect2(705, 572, 95, 28), false);
        }
        else if (_fontSmall != null)
        {
            var labelText = string.IsNullOrWhiteSpace(ui.Label) ? $"Level {_world.Plan.Id}" : ui.Label;
            _fontSmall.DrawCentered(canvas, labelText,
                meterVisible ? new Vector2(559, 586) : new Vector2(750, 586),
                0.75f, new Color(0.878f, 0.733f, 0.384f), true, Colors.Black, 2);
        }

        // Hint text.
        if (!_levelEnded && !_paused && _demo != DemoPhase.Gait &&
            _hintBandVisible && _fontHint != null && _hint.Length > 0)
        {
            var hintBand = _world.Plan.Definition.Presentation.HintBand;
            var hintCenter = hintBand != null
                ? new Vector2(400, hintBand.Y + hintBand.Height / 2f)
                : new Vector2(400, 452);
            _fontHint.DrawCentered(canvas, _hint, hintCenter, 0.8f,
                new Color(0.976f, 0.941f, 0.667f), true, Colors.Black, 3);
        }

        // Shovel cursor hint.
        if (_shovelMode && _mouseInside)
        {
            var shovel = _assets.Image("Shovel.png");
            if (shovel != null)
                canvas.DrawTextureRect(shovel, new Rect2(_mouse - new Vector2(40, 40), new Vector2(80, 80)), false);
        }

        // Floating "+25".
        if (_fontSmall != null)
        {
            foreach (var (text, origin, age) in _floatingTexts)
            {
                var alpha = Mathf.Clamp(1f - age / 0.9f, 0f, 1f);
                var position = origin - new Vector2(0, age * 38f);
                _fontSmall.DrawCentered(canvas, text, position, 0.85f,
                    new Color(UiYellow.R, UiYellow.G, UiYellow.B, alpha), true,
                    new Color(0f, 0f, 0f, alpha), 2);
            }
        }
    }

    /// <summary>
    /// Original FlagMeter. The level label shifts from (705,572) to (518,572) when
    /// the meter appears. The plan's presentation.flagMeter selects always/auto/never.
    /// The zombie head walks right-to-left, the green fill grows from the head to the
    /// right edge, and the final flag wave is full with the brain flag above the head.
    /// </summary>
    private void DrawFlagMeter(CanvasItem canvas)
    {
        if (_world == null || !IsFlagMeterVisible())
            return;
        var frame = _assets.Image("FlagMeter.png");
        var parts = _assets.Image("FlagMeterParts.png");
        var plaque = _assets.Image("FlagMeterLevelProgress.png");
        const float meterX = 600f;
        const float meterY = 576f;
        var progress = Mathf.Clamp(_world.Waves.CurrentWave / (float)Mathf.Max(1, _world.Waves.NumWaves), 0f, 1f);
        var headX = meterX + 2f + (1f - progress) * 138f;
        var fillStart = headX + 24f;
        var barRight = meterX + 154f;
        var fillWidth = Mathf.Max(0f, barRight - fillStart);

        if (frame != null)
        {
            canvas.DrawTextureRectRegion(frame, new Rect2(meterX, meterY, 158, 22),
                new Rect2(0, 0, 158, 22));
            if (fillWidth > 1f)
            {
                canvas.DrawTextureRectRegion(frame,
                    new Rect2(fillStart, meterY + 8, fillWidth, 10),
                    new Rect2(4 + (150f - fillWidth), 36, fillWidth, 10));
            }
        }
        if (plaque != null)
            canvas.DrawTextureRect(plaque, new Rect2(637, meterY + 13, 86, 11), false);
        if (parts != null)
        {
            canvas.DrawTextureRectRegion(parts, new Rect2(headX, meterY - 7, 26, 30),
                new Rect2(0, 0, 22, 25));
            var finalFlagWave = _world.Waves.NumWaves > 0 &&
                                _world.Waves.CurrentWave >= _world.Waves.NumWaves &&
                                _world.Waves.IsFlagWave(_world.Waves.NumWaves - 1);
            if (finalFlagWave && progress >= 0.999f)
            {
                canvas.DrawTextureRectRegion(parts, new Rect2(headX + 2f, meterY - 30, 30, 25),
                    new Rect2(45, 0, 30, 25));
            }
        }
    }

    private bool IsFlagMeterVisible()
    {
        if (_world == null)
            return false;
        return _world.Plan.Definition.Presentation.FlagMeter switch
        {
            "always" => true,
            "never" => false,
            _ => _world.Waves.CurrentWave > 0,
        };
    }

    // ---------------------------------------------------------------------
    // Modal overlay
    // ---------------------------------------------------------------------
    private void DrawSeedChooser(CanvasItem canvas)
    {
        if (_screen != ScreenMode.SeedChooser || _world == null)
            return;

        var backdrop = _assets.Image("seed_chooser_background.png");
        if (backdrop != null)
            canvas.DrawTextureRect(backdrop, new Rect2(0, 0, ReferenceWidth, ReferenceHeight), false);
        else
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.25f, 0.2f, 0.14f));

        var panel = _assets.Image("SeedChooser_Background.png");
        if (panel != null)
            canvas.DrawTextureRect(panel, ChooserPanelRect, false);

        var bank = _assets.Image("SeedBank.png");
        if (bank != null)
            canvas.DrawTextureRect(bank, new Rect2(0, 0, 446, 87), false);
        var chooserSunBank = _assets.Image("SunBank.png");
        if (chooserSunBank != null)
            canvas.DrawTexture(chooserSunBank, Vector2.Zero);
        if (_fontSun != null)
            _fontSun.DrawCentered(canvas, _world.Sun.ToString(CultureInfo.InvariantCulture),
                SunCounterCenter, 0.65f, UiInk);

        for (var i = 0; i < _chooserSelected.Count; i++)
        {
            var packet = CardPacket(_chooserSelected[i]);
            if (packet == null)
                continue;
            var frame = GetCardFrameRect(i);
            var rect = GetCardArtRect(i);
            canvas.DrawRect(new Rect2(rect.Position + new Vector2(5, 8), rect.Size),
                new Color(0f, 0f, 0f, 0.2f));
            canvas.DrawTextureRect(packet, rect, false);
            if (frame.HasPoint(_mouse))
                canvas.DrawRect(frame.Grow(1), new Color(1f, 0.92f, 0.35f, 0.7f), false, 2);
        }

        var title = _assets.Image("seed_chooser_title.png");
        if (title != null)
            canvas.DrawTextureRect(title, new Rect2(88, 92, 294, 32), false);
        else if (_fontHint != null)
            _fontHint.DrawCentered(canvas, "CHOOSE YOUR PLANTS!", new Vector2(232, 108), 0.7f, UiCream,
                true, Colors.Black, 2);

        var required = RequiredChooserCount;
        var pool = ChooserPool;
        for (var i = 0; i < pool.Count; i++)
        {
            var seed = pool[i];
            var cell = GetChooserCellRect(i);
            var packet = CardPacket(seed);
            var selected = _chooserSelected.Contains(seed);
            if (packet == null)
            {
                canvas.DrawRect(cell.Grow(-3), new Color(0.16f, 0.12f, 0.08f));
                if (_fontSmall != null)
                    _fontSmall.DrawCentered(canvas, "?", cell.GetCenter(), 0.7f, UiCream);
                continue;
            }
            var packetRect = new Rect2(cell.Position + new Vector2(ChooserIconOffsetX, ChooserIconOffsetY),
                50, 70);
            if (selected)
                canvas.DrawRect(packetRect, new Color(0f, 0f, 0f, 0.3f));
            canvas.DrawTextureRect(packet, packetRect, false);
            if (selected)
            {
                canvas.DrawRect(cell.Grow(-2), new Color(1f, 0.92f, 0.35f, 0.9f), false, 2);
                canvas.DrawRect(cell.Grow(-5), new Color(1f, 0.92f, 0.35f, 0.25f), false, 1);
            }
            if (cell.HasPoint(_mouse))
                canvas.DrawRect(cell.Grow(-2), new Color(1f, 1f, 1f, 0.55f), false, 2);
        }

        if (_fontSmall != null)
        {
            var hint = !string.IsNullOrEmpty(_chooserHint)
                ? _chooserHint
                : _chooserSelected.Count == required
                    ? "All set! Click LET'S ROCK."
                    : $"Select {required - _chooserSelected.Count} more plant(s) for Level {_world.Plan.Id}";
            _fontSmall.DrawCentered(canvas, hint, new Vector2(232, 350), 0.68f, UiCream,
                true, Colors.Black, 2);
            _fontSmall.DrawCentered(canvas, "The seed bank above shows your selection order.",
                new Vector2(232, 520), 0.55f, new Color(0.92f, 0.86f, 0.7f), true, Colors.Black, 2);
        }

        var enabled = _chooserSelected.Count == required;
        var button = _assets.Image(enabled ? "SeedChooser_Button.png" : "SeedChooser_Button_Disabled.png");
        if (button != null)
            canvas.DrawTextureRect(button, LetRockRect, false);
        else
            canvas.DrawRect(LetRockRect, enabled ? new Color(0.55f, 0.25f, 0.1f) : new Color(0.3f, 0.3f, 0.3f));
        if (_fontSmall != null)
            _fontSmall.DrawCentered(canvas, "LET'S ROCK!", LetRockRect.GetCenter() + new Vector2(0, -1),
                0.62f, enabled ? UiCream : new Color(0.6f, 0.6f, 0.6f), true, Colors.Black, 2);
        if (LetRockRect.HasPoint(_mouse))
            canvas.DrawRect(LetRockRect.Grow(2), new Color(1f, 0.92f, 0.35f, 0.5f), false, 2);

        var randomButton = _assets.Image("SeedChooser_Button2.png");
        if (randomButton != null)
            canvas.DrawTextureRect(randomButton, RandomRect, false);
        else
            canvas.DrawRect(RandomRect, new Color(0.8f, 0.66f, 0.42f));
        if (_fontSmall != null)
            _fontSmall.DrawCentered(canvas, "RANDOM", RandomRect.GetCenter() + new Vector2(0, 1), 0.52f, UiInk);
        if (RandomRect.HasPoint(_mouse))
            canvas.DrawRect(RandomRect.Grow(2), new Color(1f, 0.92f, 0.35f, 0.5f), false, 2);

        if (AlmanacRect.HasPoint(_mouse))
            canvas.DrawRect(AlmanacRect, new Color(1f, 1f, 1f, 0.35f), false, 2);
        if (ShopRect.HasPoint(_mouse))
            canvas.DrawRect(ShopRect, new Color(1f, 1f, 1f, 0.35f), false, 2);

        DrawMenuButton(canvas);
    }

    private void DrawShovelTutorial(CanvasItem canvas)
    {
        if (!IsShovelTutorialActive)
            return;
        var tutorial = ShovelTutorial;
        if (tutorial == null)
            return;
        var artName = _shovelTutorialStage == ShovelTutorialStage.Dave
            ? tutorial.IntroArt
            : tutorial.ShovelArt;
        var art = !string.IsNullOrWhiteSpace(artName) ? _assets.Image(artName) : null;
        if (art != null)
        {
            canvas.DrawTextureRect(art, new Rect2(0, 0, ReferenceWidth, ReferenceHeight), false);
            return;
        }

        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0.06f, 0.08f, 0.05f, 0.96f));
        if (_fontHint != null)
        {
            _fontHint.DrawCentered(canvas,
                _shovelTutorialStage == ShovelTutorialStage.Dave
                    ? "Greetings, neighbor!"
                    : tutorial.HintText,
                new Vector2(400, 300), 0.8f, UiCream, true, Colors.Black, 3);
        }
    }

    private void DrawGaitPreviewLabels(CanvasItem canvas)
    {
        if (_demo != DemoPhase.Gait || _fontSmall == null)
            return;
        var frames = new[] { 44, 50, 58, 61, 66, 70, 84, 90 };
        _fontHint?.DrawCentered(canvas,
            "Zombie.json anim_walk 44..90 | _ground planted 61-66 / 84-90",
            new Vector2(400, 100), 0.55f, UiCream, true, Colors.Black, 2);
        for (var i = 0; i < frames.Length; i++)
        {
            var planted = ZombieGaitAnimator.IsPlanted(frames[i]);
            _fontSmall.DrawCentered(canvas, frames[i].ToString(CultureInfo.InvariantCulture),
                new Vector2(58 + i * 92 + 40, 430), 0.62f,
                planted ? new Color(1f, 0.85f, 0.25f) : UiCream,
                true, Colors.Black, 2);
        }
    }

    private void DrawModal(CanvasItem canvas)
    {
        if (_gameOver is { Active: true })
        {
            canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.55f));
            DrawTitle(canvas, GameOverCutscene.Message, new Vector2(400, 280));
            return;
        }
        if (!_paused && !_levelEnded)
            return;

        if (_levelEnded && _won)
        {
            var victoryName = _world?.Plan.Definition.Presentation.VictoryArt;
            var victory = !string.IsNullOrWhiteSpace(victoryName) ? _assets.Image(victoryName) : null;
            if (victory != null)
            {
                canvas.DrawTextureRect(victory, new Rect2(0, 0, ReferenceWidth, ReferenceHeight), false);
                if (EndRestartRect.HasPoint(_mouse))
                    canvas.DrawRect(EndRestartRect.Grow(2), new Color(1f, 0.92f, 0.4f, 0.55f), false, 2);
                return;
            }
        }

        if (_paused)
        {
            var pausePanel = _assets.Image("pause_panel.png");
            if (pausePanel != null)
            {
                canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, 0.55f));
                canvas.DrawTextureRect(pausePanel, new Rect2(165, 40, 470, 510), false);
                return;
            }
        }

        if (_levelEnded && !_won)
        {
            var gameOverName = _world?.Plan.Definition.Presentation.GameOverArt;
            var gameOver = !string.IsNullOrWhiteSpace(gameOverName) ? _assets.Image(gameOverName) : null;
            if (gameOver != null)
            {
                canvas.DrawTextureRect(gameOver, new Rect2(0, 0, ReferenceWidth, ReferenceHeight), false);
                if (LoseRestartRect.HasPoint(_mouse))
                    canvas.DrawRect(LoseRestartRect, new Color(1f, 0.92f, 0.4f, 0.18f), false, 2);
                if (LoseMainMenuRect.HasPoint(_mouse))
                    canvas.DrawRect(LoseMainMenuRect, new Color(1f, 1f, 1f, 0.25f), false, 2);
                return;
            }
        }

        canvas.DrawRect(new Rect2(0, 0, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, 0.55f));
        var panel = _levelEnded ? EndPanel : PausePanel;
        canvas.DrawRect(panel, PauseSlate);
        canvas.DrawRect(panel, PauseEdge, false, 3);
        canvas.DrawRect(new Rect2(panel.Position.X + 6, panel.Position.Y + 6, panel.Size.X - 12, panel.Size.Y - 12),
            new Color(0.13f, 0.14f, 0.19f), false, 1);

        if (_levelEnded)
        {
            var title = _won ? $"LEVEL {_world?.Plan.Id} COMPLETE!" : "THE ZOMBIES ATE YOUR BRAINS!";
            var subtitle = _won
                ? "Your lawn survived the first wave."
                : "The zombies reached your house. Try again!";
            DrawTitle(canvas, title, new Vector2(400, 176));
            if (_fontHint != null)
                _fontHint.DrawCentered(canvas, subtitle, new Vector2(400, 222), 0.5f, UiCream);
            DrawStoneButton(canvas, _won ? FallbackRestartRect : LoseRestartRect, "PLAY AGAIN");
            return;
        }

        DrawTitle(canvas, "GAME PAUSED", new Vector2(400, 110));
        if (_fontHint != null)
            _fontHint.DrawCentered(canvas, "Click to resume game", new Vector2(400, 158), 0.5f,
                new Color(0.75f, 0.78f, 0.8f));
        DrawStoneButton(canvas, PauseResumeRect, "RESUME GAME");
        DrawStoneButton(canvas, PauseRestartRect, "RESTART LEVEL");
    }

    private void DrawTitle(CanvasItem canvas, string text, Vector2 center, float scale = 0.78f)
    {
        if (_fontHint != null)
            _fontHint.DrawCentered(canvas, text, center, scale, UiCream, true, Colors.Black, 3);
    }

    private void DrawStoneButton(CanvasItem canvas, Rect2 rect, string label)
    {
        var hover = rect.HasPoint(_mouse);
        canvas.DrawRect(rect, hover ? new Color(0.31f, 0.32f, 0.43f) : new Color(0.24f, 0.25f, 0.34f));
        canvas.DrawRect(rect, hover ? new Color(0.62f, 0.64f, 0.8f) : new Color(0.43f, 0.44f, 0.56f), false, 2);
        if (_fontSmall != null)
            _fontSmall.DrawCentered(canvas, label, rect.GetCenter() + new Vector2(0, 1), 0.85f, UiCream, true, Colors.Black, 2);
    }

    // ---------------------------------------------------------------------
    // Demo / screenshot verification
    // ---------------------------------------------------------------------
    private async void RunAudioTest()
    {
        _audio.SoundEnabled = true;
        foreach (var cue in new[] { "plant_placed", "shoot", "hit", "zombie_spawned", "sun_collected", "coin_collected", "chomp", "scream", "mower", "win" })
        {
            _audio.Play(cue);
            await ToSignal(GetTree().CreateTimer(0.12), SceneTreeTimer.SignalName.Timeout);
        }
        await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        var bgmOffset = _bgmStream?.LoopOffset ?? 0d;
        var bgmLoopOk = _bgmStream is { Loop: true } &&
                        Mathf.Abs((float)bgmOffset - (float)_bgmLoopOffset) < 0.001f;
        var bgmVolumeOk = Mathf.Abs(_bgmTargetDb - (float)(_world?.Plan.Definition.Music.VolumeDb ?? -6.0)) < 0.01f;
        var nightLayerCheck = string.Equals(_bgmTrack, "nightmusic", StringComparison.OrdinalIgnoreCase);
        var layersOk = _bgmDrumsStream is { Loop: true } &&
                       (nightLayerCheck || _bgmHihatsStream is { Loop: true }) &&
                       Mathf.Abs((float)(_bgmDrumsStream?.LoopOffset ?? 0) - (float)_bgmLoopOffset) < 0.001f &&
                       (nightLayerCheck ||
                        Mathf.Abs((float)(_bgmHihatsStream?.LoopOffset ?? 0) - (float)_bgmLoopOffset) < 0.001f);
        var bgmOk = _bgmAvailable && _bgmPlayer != null && bgmLoopOk && bgmVolumeOk && layersOk;
        GD.Print($"AUDIO TEST streams={_soundBank?.LoadedStreamCount} playing={_soundBank?.PlayingVoiceCount} " +
                 $"warnings={_soundBank?.Warnings.Count} cues={_audio.Cues.Count} " +
                 $"bgmLoaded={_bgmAvailable} bgmPlaying={_bgmPlayer?.Playing} bgmLoop={_bgmStream?.Loop} " +
                 $"bgmLayers={(layersOk ? "melody+drums+hihats" : "missing")} " +
                 $"bgmLoopOffset={bgmOffset:F6} bgmTargetDb={_bgmTargetDb} bgmOk={bgmOk}");
        GetTree().Quit(bgmOk ? 0 : 1);
    }

    private void PrepareDemo()
    {
        if (_world == null)
            return;
        var plan = _world.Plan;
        if (_demo is DemoPhase.Dave or DemoPhase.Shovel)
        {
            _shovelTutorialStage = _demo == DemoPhase.Dave
                ? ShovelTutorialStage.Dave
                : ShovelTutorialStage.Shovel;
            _clock.Reset();
            _captureDelay = 1.0f;
            SyncViews(1f);
            GD.Print($"BATTLE demo={_demo} shovelTutorial={_shovelTutorialStage}");
            return;
        }
        if (_demo == DemoPhase.Gait)
        {
            var bundle = _assets.BundleReanim;
            var zombieDef = bundle?.LoadDefinition("Zombie");
            if (zombieDef != null)
            {
                var hidden = _assets.Manifest?.Zombies.TryGetValue("ZOMBIE", out var normalSpec) == true
                    ? normalSpec.HiddenTracks
                    : new List<string>();
                var frames = new[] { 44, 50, 58, 61, 66, 70, 84, 90 };
                for (var i = 0; i < frames.Length; i++)
                {
                    var player = new ReanimPlayer
                    {
                        Name = $"GaitPreview{frames[i]}",
                        AutoAdvance = false,
                        Position = new Vector2(58 + i * 92, 230),
                        Scale = new Vector2(0.9f, 0.9f),
                    };
                    _entityLayer.AddChild(player);
                    player.Configure(zombieDef, "anim_walk");
                    foreach (var track in hidden)
                        player.HiddenTracks.Add(track);
                    player.SeekNormalized((frames[i] - ZombieGaitAnimator.StartFrame) /
                                          (float)(ZombieGaitAnimator.EndFrame - ZombieGaitAnimator.StartFrame));
                }
            }
            _clock.Reset();
            _captureDelay = 1.0f;
            _gaitPreviewLayer.QueueRedraw();
            GD.Print("BATTLE demo=Gait frames=44,50,58,61,66,70,84,90");
            return;
        }
        if (_demo == DemoPhase.Night)
        {
            _world.SpawnPlant(SimCombat.SeedPuffShroom, 2, plan.PrimaryRow);
            _world.SpawnZombie(SimCombat.ZombieNewspaper, plan.PrimaryRow, 650f);
            _clock.Reset();
            _elapsed = 0;
            _captureDelay = 1.0f;
            SyncViews(1f);
            GD.Print("BATTLE demo=Night puff+newspaper graves=" + _world.Graves.Count);
            return;
        }
        if (_demo == DemoPhase.Shoot)
        {
            var pea = _world.Data.GetPlant("PEASHOOTER").SeedIndex;
            _world.SpawnPlant(pea, 2, plan.PrimaryRow);
            _world.SpawnPlant(pea, 4, plan.PrimaryRow);
            _world.SpawnZombie(SimCombat.ZombieNormal, plan.PrimaryRow, 700f);
            for (var i = 0; i < 500; i++)
            {
                _world.Step();
                ConsumeEvents();
                if (_world.Projectiles.Count > 0)
                    break;
            }
            _clock.Reset();
            _elapsed = 0;
            _captureDelay = 0.02f;
            SyncViews(1f);
            GD.Print($"BATTLE demo=Shoot projectiles={_world.Projectiles.Count} views={_projectileViews.Count}");
            return;
        }
        if (_demo == DemoPhase.Showcase)
        {
            var showcaseRow = plan.PlayableRows.Count > 1 ? plan.PlayableRows[1] : plan.PrimaryRow;
            var showcaseCards = ActiveCards();
            var showcaseSeeds = plan.CardSelection == CardSelectionMode.Chooser &&
                                plan.ChooserPoolSeedIndices.Count > showcaseCards.Count
                ? plan.ChooserPoolSeedIndices.ToList()
                : showcaseCards.Select(card => card.SeedIndex).ToList();
            for (var i = 0; i < showcaseSeeds.Count && i < 8; i++)
                _world.SpawnPlant(showcaseSeeds[i], i + 1, showcaseRow);
            var zombieIds = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "FLAG_ZOMBIE" };
            for (var i = 0; i < zombieIds.Length; i++)
            {
                var typeIndex = _world.Data.GetZombie(zombieIds[i]).TypeIndex;
                _world.SpawnZombie(typeIndex, plan.PlayableRows[i % plan.PlayableRows.Count], 680f - i * 110f);
            }
            _clock.Reset();
            _elapsed = 0;
            _captureDelay = 1.0f;
            SyncViews(1f);
            GD.Print($"BATTLE demo=Showcase cards={showcaseCards.Count} " +
                     $"plants={showcaseSeeds.Count} zombieTypes={zombieIds.Length}");
            return;
        }
        if (ShovelTutorial != null)
            _shovelTutorialStage = ShovelTutorialStage.Done;
        var normalZombie = _world.Data.GetZombie("ZOMBIE").TypeIndex;
        var peashooter = _world.Data.GetPlant("PEASHOOTER").SeedIndex;
        _world.AutoCollect = _demo is DemoPhase.Battle or DemoPhase.Win or DemoPhase.FinalWave;
        if (_demo == DemoPhase.Start)
        {
            var activeForStart = ActiveCards();
            var firstSeed = activeForStart.Count > 0 ? activeForStart[0].SeedIndex : peashooter;
            if (plan.Tutorial is not { Enabled: true })
            {
                _world.SpawnPlant(firstSeed, 6, plan.PrimaryRow);
                _world.SpawnPlant(firstSeed, 7, plan.PrimaryRow);
            }
            _clock.Reset();
            _elapsed = 0;
            _captureDelay = 0.25f;
            SyncViews(1f);
            UpdateHint();
            GD.Print($"BATTLE demo=Start tick={_world.Tick} sun={_world.Sun} plants={_world.Plants.Count}");
            return;
        }
        EntityId? planted = null;
        var activeBattleCards = ActiveCards();
        if (_demo == DemoPhase.Battle && activeBattleCards.Count >= 2)
        {
            // Show the level's auto-filled bank as plants without changing its sun.
            _world.AutoCollect = false;
            var startColumn = Math.Clamp(9 - activeBattleCards.Count, 1, 6);
            for (var i = 0; i < activeBattleCards.Count; i++)
            {
                var column = startColumn + i;
                if (column > 8)
                    break;
                _world.SpawnPlant(activeBattleCards[i].SeedIndex, column, plan.PrimaryRow);
            }
        }
        else
        {
            var firstSeed = activeBattleCards.Count > 0 ? activeBattleCards[0].SeedIndex : 0;
            planted = _world.TryPlant(firstSeed, 7, plan.PrimaryRow);
            if (_demo == DemoPhase.Battle && planted != null &&
                plan.Tutorial is { Enabled: true, RequiredPlants: > 1 } &&
                activeBattleCards.Count == 1)
            {
                // Demo-only second plant to clear the tutorial's spawn block.
                _world.SpawnPlant(firstSeed, 6, plan.PrimaryRow);
            }
        }
        GD.Print($"BATTLE demo={_demo} autoCollect={_world.AutoCollect} planted={(planted?.ToString() ?? "direct")}");

        var ticks = 0;
        switch (_demo)
        {
            case DemoPhase.Planted:
            {
                while (ticks++ < 4000)
                {
                    _world.Step();
                    ConsumeEvents();
                    if (_world.Phase != GamePhase.Playing)
                        break;
                    var visibleSun = false;
                    foreach (var (_, coin) in _world.Coins.Active())
                    {
                        if (!coin.Dead && coin.CoinType == 0 && coin.CoinState == CoinState.Falling &&
                            coin.Y > 80f && coin.Y < 260f)
                        {
                            visibleSun = true;
                            break;
                        }
                    }
                    if (visibleSun)
                        break;
                }
                break;
            }
            case DemoPhase.Battle:
            {
                var maxTicks = 9000;
                while (ticks++ < maxTicks)
                {
                    _world.Step();
                    ConsumeEvents();
                    if (_world.Phase != GamePhase.Playing)
                        break;
                    var visibleZombie = false;
                    foreach (var (_, zombie) in _world.Zombies.Active())
                    {
                        if (!zombie.Dead && zombie.X < 720f)
                        {
                            visibleZombie = true;
                            break;
                        }
                    }
                    if (visibleZombie)
                        break;
                }
                break;
            }
            case DemoPhase.FinalWave:
            {
                if (plan.PlayableRows.Count > 1)
                {
                    foreach (var row in plan.PlayableRows)
                    {
                        foreach (var column in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
                            _world.SpawnPlant(peashooter, column, row);
                    }
                }
                else
                {
                    foreach (var column in new[] { 2, 3, 4, 5, 6, 8 })
                        _world.SpawnPlant(peashooter, column, plan.PrimaryRow);
                }
                while (ticks++ < 40000 && _world.Phase == GamePhase.Playing &&
                       _world.Waves.CurrentWave < _world.Waves.NumWaves)
                {
                    _world.Step();
                    ConsumeEvents();
                }
                break;
            }
            case DemoPhase.Cooldown:
            {
                while (ticks++ < 90)
                {
                    _world.Step();
                    ConsumeEvents();
                }
                break;
            }
            case DemoPhase.Pause:
            {
                _paused = true;
                _entityLayer.ProcessMode = ProcessModeEnum.Disabled;
                break;
            }
            case DemoPhase.Win:
            {
                var defender = plan.PlayableRows.Count > 1
                    ? _world.Data.GetPlant("REPEATER").SeedIndex
                    : peashooter;
                var wall = _world.Data.GetPlant("TALL_NUT").SeedIndex;
                if (plan.PlayableRows.Count > 1)
                {
                    foreach (var row in plan.PlayableRows)
                    {
                        foreach (var column in new[] { 6, 7, 8 })
                            _world.SpawnPlant(wall, column, row);
                        foreach (var column in new[] { 1, 2, 3, 4, 5 })
                            _world.SpawnPlant(defender, column, row);
                    }
                }
                else
                {
                    foreach (var column in new[] { 2, 3, 4, 5, 6, 8 })
                        _world.SpawnPlant(peashooter, column, plan.PrimaryRow);
                }
                while (ticks++ < 90000 && _world.Phase == GamePhase.Playing)
                {
                    _world.Step();
                    ConsumeEvents();
                }
                break;
            }
            case DemoPhase.Lose:
            {
                foreach (var id in _world.Mowers.Active().Select(item => item.Id).ToList())
                    _world.Mowers.Free(id);
                _world.SpawnZombie(normalZombie, plan.PrimaryRow, -60f);
                _world.Step();
                ConsumeEvents();
                break;
            }
        }

        if (_demo == DemoPhase.Lose && _gameOver is { Active: true })
        {
            _gameOver.Finish();
            _levelEnded = true;
            _won = false;
            ApplyGameOverShake(Vector2.Zero);
            _audio.Play("lose");
        }

        GD.Print($"BATTLE demo fast-forward ticks={ticks} worldTick={_world.Tick} sun={_world.Sun} " +
                 $"plants={_world.Plants.Count} zombies={_world.Zombies.Count} coins={_world.Coins.Count} " +
                 $"phase={_world.Phase}");
        _clock.Reset();
        _elapsed = 0;
        SyncViews(1f);
        _captureDelay = 1.0f;
        UpdateHint();
    }

    private void RunSelfTest()
    {
        if (_world == null || _data == null)
            return;
        var passed = 0;
        var failed = 0;
        void Check(string name, bool ok)
        {
            if (ok)
            {
                passed++;
                GD.Print($"SELFTEST PASS {name}");
            }
            else
            {
                failed++;
                GD.PrintErr($"SELFTEST FAIL {name}");
            }
        }

        if (_world.Plan.CardSelection == CardSelectionMode.Chooser)
            RunChooserSelfTest(_world.Plan, Check);
        SyncViews(1f);

        var plan = _world.Plan;
        var definition = plan.Definition;
        Check("plan loaded", _currentLevel != null && plan.Id == _currentLevel.Id && plan.Index == _currentLevel.Index);
        Check("starts directly in battle", _screen == ScreenMode.Battle);
        var startupValidation = Path.Combine(_assets.RootPath, "validation.json");
        var startupValidationText = File.Exists(startupValidation)
            ? File.ReadAllText(startupValidation)
            : "";
        Check("startup_slice single-root validation",
            startupValidationText.Contains("\"singleRoot\": true", StringComparison.Ordinal) &&
            startupValidationText.Contains("\"fallbacksAllowed\": false", StringComparison.Ordinal) &&
            startupValidationText.Contains("\"passed\": true", StringComparison.Ordinal));
        var startupRequired = new[]
        {
            "manifest.json", "images/background1unsodded.jpg", "images/sod1row_masked.png",
            "images/packet_peashooter.png", "images/SeedBank.png", "images/SunBank.png",
            "images/level_label_1_1.png", "images/FlagMeter.png", "images/FlagMeterParts.png",
            "images/FlagMeterLevelProgress.png", "images/plantshadow.png",
            "images/ProjectilePea.png", "images/menu_button.png", "images/pause_panel.png",
            "images/victory_1_1.png", "images/gameover_1_2.png",
            "reanim/json/Sun.json", "reanim/json/LawnMower.json",
            "reanim/json/PeaShooterSingle.json", "reanim/json/SunFlower.json",
            "reanim/json/Wallnut.json", "reanim/json/Zombie.json",
            "fonts/DwarvenTodcraft12.fnt", "fonts/DwarvenTodcraft18.fnt",
            "fonts/DwarvenTodcraft24.fnt", "fonts/HouseofTerror16.fnt",
            "menu_background.png", "title_background.jpg", "title_logo.png", "title_sign.png",
            "options_panel.png", "options_button.png", "options_checkbox_off.png",
            "options_checkbox_on.png", "options_slider_knob.png", "options_slider_slot.png",
            "menu_btn_adventure.png", "menu_btn_minigames.png",
            "menu_btn_puzzle.png", "menu_btn_survival.png",
            "sounds/readysetplant.ogg", "sounds/throw.ogg", "sounds/points.ogg",
            "sounds/lawnmower.ogg", "sounds/pause.ogg", "sounds/buttonclick.ogg",
            "reanim/json/SelectorScreen.json", "reanim/json/LoadBar_sprout.json",
            "reanim/json/LoadBar_Zombiehead.json", "reanim/json/Zombie_hand.json",
            "sounds/roll_in.ogg", "sounds/evillaugh.ogg", "sounds/dirt_rise.ogg",
            "sounds/loadingbar_flower.ogg", "sounds/loadingbar_zombie.ogg",
            "sounds/tap.ogg",
            "sounds/bgm_layers/melody.ogg", "sounds/bgm_layers/drums.ogg",
            "sounds/bgm_layers/hihats.ogg",
        };
        Check("startup_slice 1-1/menu/Sun/LawnMower files",
            startupRequired.All(relative => File.Exists(Path.Combine(
                _assets.RootPath, relative.Replace('/', Path.DirectorySeparatorChar)))));
        Check("playable rows match plan", _world.PlayableRows.SequenceEqual(plan.PlayableRows));
        Check("starting sun matches plan", _world.Sun == plan.StartingSun);
        var startupBackground = definition.Presentation?.Background;
        Check("startup background asset",
            !string.IsNullOrWhiteSpace(startupBackground) && _assets.Image(startupBackground) != null);
        Check("startup SunBank icon", _assets.Image("SunBank.png") != null);
        Check("bundle Sun and LawnMower assets",
            _assets.BundleReanim?.LoadDefinition("Sun") != null &&
            _assets.BundleReanim?.LoadDefinition("LawnMower") != null);
        Check("mower views textured",
            _mowerViews.Count == _world.Mowers.Count &&
            _mowerViews.Values.All(view => view.Player != null));
        Check("mower idle animation", _mowerViews.Count > 0 &&
            _mowerViews.Values.All(view => view.Player is { AutoAdvance: false }));
        Check("pea muzzle track",
            _assets.BundleReanim?.LoadDefinition("PeaShooterSingle")
                .FindTrack("idle_mouth") != null);
        var expectedSeeds = plan.CardSelection == CardSelectionMode.Chooser
            ? _chooserSelected.ToList()
            : plan.Cards.Select(card => card.SeedIndex).ToList();
        Check("card count matches plan", ActiveCardCount() == expectedSeeds.Count);
        var cardsMatch = true;
        for (var i = 0; i < expectedSeeds.Count; i++)
        {
            if (i >= _world.Cards.Length)
            {
                cardsMatch = false;
                continue;
            }

            var actualCard = _world.Cards[i];
            cardsMatch &= actualCard.Active && actualCard.SeedIndex == expectedSeeds[i];
        }
        Check("card identities match plan", cardsMatch);
        Check("mower count matches playable rows", _world.Mowers.Count == plan.PlayableRows.Count);
        Check("wave count matches plan", _world.Waves.NumWaves == plan.Waves.WaveCount);
        Check("first play countdown matches plan", _world.Waves.ZombieCountDown == plan.Waves.FirstCountdownTicks);
        if (plan.Terrain == TerrainKind.Night)
        {
            Check("night world has no sky sun",
                _world.IsNightLevel && !_world.SkySunEnabled && _world.SkySunCountdown == 0);
            Check("night graves from plan", _world.Graves.Count == 4);
            var puffDef = _data.GetPlant("PUFF_SHROOM");
            Check("puff shroom costs zero", puffDef.Cost == 0);
            var newsDef = _data.GetZombie("NEWSPAPER_ZOMBIE");
            var newsWorld = new World(_data, plan.Index, _seed ^ 0x2A2A);
            var newsId = newsWorld.SpawnZombie(newsDef.TypeIndex, plan.PrimaryRow, 650f);
            newsWorld.Zombies.TryGet(newsId, out var news);
            var shieldBefore = news?.ShieldHealth ?? 0;
            if (news != null)
                SimQueries.ApplyDamage(newsWorld, news, newsDef.ShieldHealth);
            var shieldBroken = newsWorld.Events.Drain()
                .Any(e => e.Type == (int)SimEventType.ShieldBroken && e.Source == newsId);
            Check("newspaper 270+150 shield break",
                newsDef.BodyHealth == 270 && newsDef.ShieldHealth == 150 && shieldBefore == 150 &&
                news is { ShieldState: ZombieShieldState.Mad } &&
                news.Speed >= 0.89f && news.Speed <= 0.91f && shieldBroken);
        }
        else if (plan.Terrain == TerrainKind.Day)
        {
            Check("day sky sun enabled",
                _world.SkySunEnabled && _world.SkySunCountdown > 0);
        }
        var bankLayout = CurrentSeedBankLayout();
        var requestedSlots = definition.Presentation?.SeedBankSlots ?? 0;
        var bankLayoutOk = requestedSlots switch
        {
            1 => bankLayout.Slots == 1 && bankLayout.FirstCardX == 96 &&
                 bankLayout.Pitch == 75 && bankLayout.FrameWidth == 72 &&
                 bankLayout.ArtWidth == 50 && !bankLayout.HasShovel,
            2 => bankLayout.Slots == 2 && bankLayout.FirstCardX == 96 &&
                 bankLayout.Pitch == 75 && bankLayout.FrameWidth == 72 &&
                 bankLayout.ArtWidth == 50 && !bankLayout.HasShovel,
            3 => bankLayout.Slots == 3 && bankLayout.FirstCardX == 96 &&
                 bankLayout.Pitch == 75 && bankLayout.FrameWidth == 72 &&
                 bankLayout.ArtWidth == 50 && !bankLayout.HasShovel,
            6 => bankLayout.Slots == 6 && bankLayout.AreaX == 60 &&
                 bankLayout.AreaWidth == 395 && bankLayout.FirstCardX == 95 &&
                 bankLayout.Pitch == 59 && bankLayout.FrameWidth == 59 &&
                 bankLayout.ArtWidth == 50 && bankLayout.ShovelX == 460 &&
                 bankLayout.ShovelHeight == 60,
            >= 10 => bankLayout.Slots == 10 && bankLayout.FirstCardX == 79 &&
                     bankLayout.Pitch == 51 && bankLayout.FrameWidth == 50 &&
                     bankLayout.ArtWidth == 50 && bankLayout.ShovelX == 610 &&
                     SeedBankExtraWidth(10) == 153,
            _ => bankLayout.Slots >= 4 && bankLayout.Slots ==
                 Math.Max(4, ActiveCardCount()),
        };
        Check("seed bank slot layout matches reference", bankLayoutOk);
        Check("seed bank extra width matches layout",
            SeedBankExtraWidth(bankLayout.Slots) == (bankLayout.Slots >= 10 ? 153 : 0));
        Check("seed card frame/art rects",
            GetCardRect(0).Size == new Vector2(bankLayout.FrameWidth, bankLayout.FrameHeight) &&
            GetCardArtRect(0).Size == new Vector2(bankLayout.ArtWidth, bankLayout.ArtHeight));
        Check("sun counter position", SunCounterCenter == new Vector2(34, 78) && _fontSun != null);
        Check("pause dim layer above HUD/entities",
            _modalLayer.ZIndex > _hudTextLayer.ZIndex &&
            _modalLayer.ZIndex > _entityLayer.ZIndex);

        Check("bgm stream loaded", _bgmAvailable && _bgmStream != null);
        var nightMusic = string.Equals(_bgmTrack, "nightmusic", StringComparison.OrdinalIgnoreCase);
        Check("bgm layers loaded",
            _bgmDrumsStream != null && (nightMusic || _bgmHihatsStream != null));
        var musicBurst = new MusicBurstStateMachine();
        musicBurst.Tick(9);
        var burstOff = musicBurst.State == MusicBurstState.Off;
        musicBurst.Tick(10);
        var burstStarted = musicBurst.State == MusicBurstState.Starting;
        musicBurst.Tick(12, MusicBurstStateMachine.StartTicks);
        var burstOn = musicBurst.State == MusicBurstState.On &&
                      musicBurst.HihatVolume > 0.99f && musicBurst.DrumsVolume > 0.99f;
        musicBurst.Tick(3, MusicBurstStateMachine.OnMinTicks);
        var burstFinishing = musicBurst.State == MusicBurstState.Finishing;
        musicBurst.Tick(3, MusicBurstStateMachine.FinishTicks);
        var burstDone = musicBurst.State == MusicBurstState.Off;
        Check("music burst state machine", burstOff && burstStarted && burstOn && burstFinishing && burstDone);
        var music = definition.Music;
        Check("bgm loop/offset/volume from plan",
            _bgmStream is { Loop: true } &&
            Math.Abs(_bgmStream.LoopOffset - music.LoopOffsetSeconds) < 0.0001 &&
            Math.Abs(_bgmTargetDb - (float)music.VolumeDb) < 0.01f);

        var assetManifest = _assets.Manifest;
        var bundleReanim = _assets.BundleReanim;
        Check("startup_slice manifest present", assetManifest != null && bundleReanim != null);
        if (assetManifest != null && bundleReanim != null)
        {
            foreach (var (plantId, visual) in assetManifest.Plants)
            {
                var loaded = false;
                try
                {
                    bundleReanim.LoadDefinition(visual.Reanim);
                    loaded = true;
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"SELFTEST bundle plant {plantId} failed: {ex.Message}");
                }

                Check($"bundle plant {plantId} loads", loaded);
            }

            foreach (var (zombieId, visual) in assetManifest.Zombies)
            {
                var loaded = false;
                try
                {
                    bundleReanim.LoadDefinition(visual.Reanim);
                    loaded = true;
                }
                catch (Exception ex)
                {
                    GD.PrintErr($"SELFTEST bundle zombie {zombieId} failed: {ex.Message}");
                }

                Check($"bundle zombie {zombieId} loads", loaded);
            }

            var packetsOk = assetManifest.Plants.Count >= 9 &&
                            assetManifest.Plants.Keys.All(id => _assets.Image(
                                "packet_" + id.Replace("_", string.Empty).ToLowerInvariant() + ".png") != null);
            Check("bundle card packets load", packetsOk);
            Check("bundle night assets",
                _assets.Image("background2.jpg") != null &&
                _assets.Image("Night_grave_graphic.png") != null &&
                bundleReanim.LoadDefinition("Puffshroom") != null &&
                bundleReanim.LoadDefinition("Zombie_paper") != null &&
                bundleReanim.LoadDefinition("Puff").FindAnimation("anim_puff") != null);
            Check("bundle pea shooter uses PeaShooterSingle",
                assetManifest.Plants.TryGetValue("PEASHOOTER", out var pea) &&
                pea.Reanim == "PeaShooterSingle");
            if (assetManifest.Plants.TryGetValue("PEASHOOTER", out var muzzleSpec))
            {
                var muzzleActor = new ManifestPlantActor(muzzleSpec, bundleReanim);
                AddChild(muzzleActor);
                var muzzlePoint = muzzleActor.GetMuzzleGlobal();
                Check("pea head muzzle global", muzzlePoint is not null);
                muzzleActor.QueueFree();
            }
            Check("bundle repeater uses PeaShooter",
                assetManifest.Plants.TryGetValue("REPEATER", out var repeater) &&
                repeater.Reanim == "PeaShooter");
            Check("bundle flag companion",
                assetManifest.Zombies.TryGetValue("FLAG_ZOMBIE", out var flag) &&
                flag.FlagCompanion is { Reanim: "Zombie_FlagPole" } &&
                flag.VisibleTracks.Contains("Zombie_flaghand"));
            Check("bundle normal hides 12 accessories",
                assetManifest.Zombies.TryGetValue("ZOMBIE", out var normalZombie) &&
                normalZombie.HiddenTracks.Count == 12);
            var paperDefinition = bundleReanim.LoadDefinition("Zombie_paper");
            Check("bundle newspaper paper animations",
                assetManifest.Zombies.TryGetValue("NEWSPAPER_ZOMBIE", out var newspaper) &&
                newspaper.PaperAnimations != null &&
                paperDefinition.FindAnimation(newspaper.PaperAnimations.Gasp) != null &&
                paperDefinition.FindAnimation(newspaper.PaperAnimations.WalkNoPaper) != null &&
                paperDefinition.FindAnimation(newspaper.PaperAnimations.EatNoPaper) != null);
            var flagCompanionLoads = false;
            try
            {
                if (assetManifest.Zombies.TryGetValue("FLAG_ZOMBIE", out var flagSpec) &&
                    flagSpec.FlagCompanion is { } companionSpec)
                {
                    bundleReanim.LoadDefinition(companionSpec.Reanim);
                    flagCompanionLoads = true;
                }
            }
            catch (Exception ex)
            {
                GD.PrintErr($"SELFTEST flag companion failed: {ex.Message}");
            }
            Check("bundle flag companion definition loads", flagCompanionLoads);
            Check("bundle pole vaulter definition",
                assetManifest.Zombies.TryGetValue("POLE_VAULTING_ZOMBIE", out var pole) &&
                pole.Reanim == "Zombie_polevaulter");
            var zombieDefinition = bundleReanim.LoadDefinition("Zombie");
            var gait = ZombieGaitAnimator.TryCreate(zombieDefinition);
            var gaitLoaded = gait != null &&
                             Math.Abs(gait.NetDistance - ZombieGaitAnimator.Distance) < 0.1f;
            var plantedStill = false;
            var moving = false;
            var speedsDiffer = false;
            if (gait != null)
            {
                gait.SeekFrame(61);
                plantedStill = Math.Abs(gait.StepFrame()) < 0.0001f;
                gait.SeekFrame(50);
                moving = Math.Abs(gait.StepFrame()) > 0.0001f;

                var slow = new ZombieGaitAnimator(zombieDefinition) { Speed = 0.23f };
                var fast = new ZombieGaitAnimator(zombieDefinition) { Speed = 0.37f };
                for (var i = 0; i < 300; i++)
                {
                    slow.Advance();
                    fast.Advance();
                }
                speedsDiffer = Math.Abs(slow.Cursor - fast.Cursor) > 0.1f &&
                               Math.Abs(slow.VisualX - fast.VisualX) > 0.1f;
                GD.Print($"SELFTEST gait loaded={gaitLoaded} planted={plantedStill} " +
                         $"moving={moving} slowX={slow.VisualX:F2} fastX={fast.VisualX:F2} " +
                         $"slowC={slow.Cursor:F2} fastC={fast.Cursor:F2}");
            }
            Check("zombie _ground gait platform/moving/speed",
                gaitLoaded && plantedStill && moving && speedsDiffer);
            try
            {
                var potato = bundleReanim.LoadDefinition("PotatoMine");
                Check("bundle potato rise/armed animations",
                    potato.FindAnimation("anim_rise") != null && potato.FindAnimation("anim_armed") != null);
                var chomper = bundleReanim.LoadDefinition("Chomper");
                Check("bundle chomper idle/bite animations",
                    chomper.FindAnimation("anim_idle") != null && chomper.FindAnimation("anim_bite") != null);
                var shooter = bundleReanim.LoadDefinition("PeaShooterSingle");
                Check("bundle shooter shooting animation",
                    shooter.FindAnimation("anim_shooting") != null);
                var poleVaulter = bundleReanim.LoadDefinition("Zombie_polevaulter");
                Check("bundle pole run/jump animations",
                    poleVaulter.FindAnimation("anim_run") != null &&
                    poleVaulter.FindAnimation("anim_jump") != null);
                var zombie = bundleReanim.LoadDefinition("Zombie");
                Check("bundle cone/bucket accessory tracks",
                    zombie.FindTrack("anim_cone") != null && zombie.FindTrack("anim_bucket") != null);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"SELFTEST bundle behavior animations failed: {ex.Message}");
            }
        }

        if (plan.Waves.Mode == WaveMode.Points && plan.Waves.Points is { } pointRules)
        {
            if (pointRules.Budgets.Count > 0)
            {
                var expectedWaves = WaveBudgetComposer.Compose(
                    pointRules,
                    _data.Zombies.ToDictionary(zombie => zombie.TypeIndex),
                    new Mt19937(_seed));
                var actualWaves = Enumerable.Range(0, _world.Waves.NumWaves)
                    .Select(index => _world.Waves.GetWave(index).ToList()).ToList();
                var matches = expectedWaves.Count == actualWaves.Count &&
                              expectedWaves.Zip(actualWaves).All(pair => pair.First.SequenceEqual(pair.Second));
                if (plan.Graves.Count == 0)
                    Check("WaveBudgetComposer matches WaveDirector", matches);
                else
                    GD.Print("SELFTEST composer exact skipped: graves consume RNG before WaveDirector");
                Check("budget count matches plan", pointRules.Budgets.Count == plan.Waves.WaveCount);
                Check("planned zombie total", expectedWaves.Sum(wave => wave.Count) > 0);
                GD.Print($"SELFTEST waves level={plan.Id} " +
                         $"[{string.Join(",", actualWaves.Select(wave => wave.Count))}] " +
                         $"total={actualWaves.Sum(wave => wave.Count)}");
            }
        }
        else if (plan.Waves.Mode == WaveMode.Script)
        {
            Check("script wave count matches", plan.Waves.ScriptWaves.Count == plan.Waves.WaveCount);
        }

        var speedWorld = new World(_world.Data, plan.Index, _seed ^ 0x51A2);
        void CheckZombieSpeed(string zombieId, bool regular)
        {
            var type = speedWorld.Data.GetZombie(zombieId).TypeIndex;
            var id = speedWorld.SpawnZombie(type, 2, 700f);
            speedWorld.Zombies.TryGet(id, out var zombie);
            var speed = zombie?.Speed ?? 0f;
            var expectedTicks = speed < 0.3f ? 12 : 15;
            var expectedSpeed = zombieId == "FLAG_ZOMBIE"
                ? Math.Abs(speed - 0.45f) < 0.0001f
                : zombieId == "POLE_VAULTING_ZOMBIE"
                    ? speed >= 0.66f && speed < 0.68f
                    : speed >= 0.23f && speed < 0.37f;
            Check($"zombie speed {zombieId}",
                zombie != null && expectedSpeed && zombie.AnimTicksPerFrame == expectedTicks);
        }

        CheckZombieSpeed("ZOMBIE", true);
        CheckZombieSpeed("CONEHEAD_ZOMBIE", true);
        CheckZombieSpeed("BUCKETHEAD_ZOMBIE", true);
        CheckZombieSpeed("FLAG_ZOMBIE", false);
        CheckZombieSpeed("POLE_VAULTING_ZOMBIE", false);

        var cut = new GameOverCutscene();
        cut.Start();
        var cut0 = cut.Advance(GameOverCutscene.Chomp1Tick - 1);
        var cut1 = cut.Advance(1);
        var cut2 = cut.Advance(GameOverCutscene.Chomp2Tick - GameOverCutscene.Chomp1Tick);
        var cut3 = cut.Advance(GameOverCutscene.ScreamTick - GameOverCutscene.Chomp2Tick);
        var cut4 = cut.Advance(GameOverCutscene.ShakeStartTick - GameOverCutscene.ScreamTick);
        var shakeStarted = cut.ShakeActive;
        var cut5 = cut.Advance(GameOverCutscene.ShakeEndTick - GameOverCutscene.ShakeStartTick);
        var shakeEnded = cut.ShakeActive;
        var cut6 = cut.Advance(GameOverCutscene.GameOverTick - GameOverCutscene.ShakeEndTick);
        Check("gameover cutscene timing",
            GameOverCutscene.Message == "ZOMBIE ATE YOUR BRAINS!" &&
            cut0 == 0 && (cut1 & 1) != 0 && (cut2 & 2) != 0 && (cut3 & 4) != 0 &&
            cut4 == 0 && shakeStarted && !shakeEnded &&
            (cut6 & 8) != 0 && cut.Finished);

        if (ShovelTutorial is not null)
        {
            Check("shovel tutorial starts with Dave and hidden bank",
                IsShovelTutorialActive && _shovelTutorialStage == ShovelTutorialStage.Dave &&
                IsSeedBankHidden);
            HandleClick(new Vector2(400, 300));
            Check("shovel tutorial shows shovel stage", _shovelTutorialStage == ShovelTutorialStage.Shovel &&
                                                       IsSeedBankHidden);
            HandleClick(ShovelRect.GetCenter());
            Check("shovel tutorial done restores bank",
                !IsShovelTutorialActive && !IsSeedBankHidden && _shovelMode);

            var shovelSeed = plan.Cards.First().SeedIndex;
            _world.SpawnPlant(shovelSeed, 4, plan.PrimaryRow);
            HandleClick(GridCenter(4, plan.PrimaryRow));
            Check("shovel removes plant", _world.Plants.Count == 0 && !_shovelMode);
        }

        if (plan.Tutorial is { Enabled: true, RequiredPlants: > 1 } tutorial)
        {
            var tutorialCard = plan.Cards
                .OrderBy(card => _world.Data.GetPlant(card.SeedIndex).Cost)
                .ThenBy(card => card.Slot)
                .First();
            var initialSunCountdown = _world.SkySunCountdown;
            var blockedTicks = 0;
            while (blockedTicks++ < 2000)
                _world.Step();
            Check("tutorial blocks zombies before planting",
                _world.TutorialState == 1 && _world.TutorialBlocksSpawning &&
                _world.Waves.CurrentWave == 0 && _world.AliveZombieCount() == 0);
            Check("tutorial blocks sun before planting",
                _world.SunsFallen == 0 && _world.SkySunCountdown == initialSunCountdown);

            Check("sun counter idle is not flashing", _sunFlashCounter == 0);
            var savedSelfTestSun = _world.Sun;
            _world.Sun = 0;
            HandleClick(GetCardRect(tutorialCard.Slot).GetCenter());
            var failedPurchaseFlash = _sunFlashCounter > 0;
            _world.Sun = savedSelfTestSun;
            _sunFlashCounter = 0;
            Check("sun flashes only on failed purchase", failedPurchaseFlash);

            HandleClick(GetCardRect(tutorialCard.Slot).GetCenter());
            Check("tutorial select card enters state 2", _world.TutorialState == 2);
            HandleClick(GridCenter(4, plan.PrimaryRow));
            Check("tutorial first plant enters state 3",
                _world.TutorialState == 3 && _world.TutorialPlantsPlaced == 1);
            Check("tutorial first plant sets sun countdown 200",
                _world.SkySunCountdown == 200 && !_world.TutorialBlocksSun);
            Check("tutorial still blocks wave after one plant",
                _world.Waves.CurrentWave == 0 && _world.AliveZombieCount() == 0);

            _world.SpawnPlant(tutorialCard.SeedIndex, 5, plan.PrimaryRow);
            Check("tutorial second plant enters state 4",
                _world.TutorialState == 4 && _world.TutorialPlantsPlaced == 2 &&
                !_world.TutorialBlocksSpawning);
            Check("tutorial state 4 sets zombie countdown 100",
                _world.Waves.ZombieCountDown == 100 && _world.Waves.ZombieCountDownStart == 100);
            for (var tick = 0; tick < 110; tick++)
            {
                _world.Step();
                ConsumeEvents();
            }
            Check("tutorial first wave starts after countdown",
                _world.Waves.CurrentWave >= 1 && _world.AliveZombieCount() > 0);

            RestartLevel();
            Check("tutorial restart state 1", _world.TutorialState == 1 &&
                                               _world.TutorialPlantsPlaced == 0 &&
                                               _world.TutorialBlocksSpawning &&
                                               _world.TutorialBlocksSun);
            Check("tutorial restart uses firstCountdownReplay",
                _world.Waves.ZombieCountDown == ExpectedReplayCountdown(plan));
        }

        var activeForTest = ActiveCards();
        if (activeForTest.Count > 0)
        {
            var cheapest = activeForTest
                .OrderBy(card => _world.Data.GetPlant(card.SeedIndex).Cost)
                .ThenBy(card => card.Slot)
                .First();
            var cost = _world.Data.GetPlant(cheapest.SeedIndex).Cost;
            var startingSun = _world.Sun;
            HandleClick(GetCardRect(cheapest.Slot).GetCenter());
            Check("card selected", _selectedSlot == cheapest.Slot && !_selectionSuppressed);
            var primaryRow = plan.PrimaryRow;
            HandleClick(GridCenter(6, primaryRow));
            var planted = false;
            foreach (var (_, plant) in _world.Plants.Active())
            {
                planted |= !plant.Dead && plant.SeedIndex == cheapest.SeedIndex &&
                           plant.Column == 6 && plant.Row == primaryRow;
            }
            Check("card planted on primary row", planted);
            Check("sun spent by card cost", _world.Sun == startingSun - cost);

            var second = activeForTest.FirstOrDefault(card => card.Slot != cheapest.Slot);
            if (activeForTest.Count > 1)
            {
                HandleClick(GetCardRect(second.Slot).GetCenter());
                Check("second card unaffordable after spend", _selectedSlot == -1);
            }

            HandleClick(MenuRect.GetCenter());
            Check("menu pauses", _paused);
            HandleClick(PauseResumeRect.GetCenter());
            Check("resume unpauses", !_paused);

            RestartLevel();
            Check("restart resets plan", _world.Plan.Id == plan.Id && _world.Tick == 0 &&
                                          _world.Sun == plan.StartingSun && _world.Plants.Count == 0);
            CompleteShovelTutorialForTest();
            CompleteChooserForSelfTest();
            Check("restart uses firstCountdownReplay",
                _world.Waves.ZombieCountDown == ExpectedReplayCountdown(plan));

            var lastRow = plan.PlayableRows[^1];
            var restartCards = ActiveCards();
            var restartCard = restartCards
                .OrderBy(card => _world.Data.GetPlant(card.SeedIndex).Cost)
                .ThenBy(card => card.Slot)
                .First();
            HandleClick(GetCardRect(restartCard.Slot).GetCenter());
            HandleClick(GridCenter(2, lastRow));
            var lastRowPlanted = false;
            foreach (var (_, plant) in _world.Plants.Active())
            {
                lastRowPlanted |= !plant.Dead && plant.SeedIndex == restartCard.SeedIndex &&
                                  plant.Column == 2 && plant.Row == lastRow;
            }
            Check("card planted on last playable row", lastRowPlanted);
        }

        Check("sound ids match original",
            _soundBank != null &&
            _soundBank.SoundId("sun_collected") == 46 &&
            _soundBank.SoundId("coin_collected") == 93 &&
            _soundBank.SoundId("puff") == 89 &&
            _soundBank.SoundId("chomp") == 28 &&
            _soundBank.SoundId("scream") == 163 &&
            _soundBank.SoundId("lose") == 41 &&
            _soundBank.SoundId("pause") == 43);
        Check("shoot cue uses THROW 61/62",
            _soundBank != null && _soundBank.SoundIds("shoot").SequenceEqual(new[] { 61, 62 }));
        Check("audio hooks recorded", _audio.Cues.Count > 0);

        _levelEnded = true;
        _won = false;
        HandleClick(LoseRestartRect.GetCenter());
        Check("lose try-again restarts same level", !_levelEnded && !_won &&
                                                     _world.Plan.Id == plan.Id && _world.Tick == 0);
        CompleteChooserForSelfTest();

        var next = FindLevel(plan.Definition.NextLevel);
        if (!_skipNextSelfTest &&
            !string.IsNullOrWhiteSpace(plan.Definition.Presentation.VictoryArt) && next != null)
        {
            _levelEnded = true;
            _won = true;
            HandleClick(EndRestartRect.GetCenter());
            var nextIsChooser = string.Equals(next.Definition.SeedBank?.Mode, "chooser",
                StringComparison.Ordinal);
            Check("victory advances to nextLevel",
                _world.Plan.Id == next.Id &&
                (nextIsChooser
                    ? _screen == ScreenMode.SeedChooser
                    : _screen == ScreenMode.Battle && !_levelEnded));
        }

        GD.Print($"SELFTEST SUMMARY level={plan.Id} passed={passed} failed={failed} audioCues={_audio.Cues.Count}");
        GetTree().Quit(failed == 0 ? 0 : 1);
    }

    private async void CaptureAfterFrame()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        FinishCapture();
    }

    private void FinishCapture()
    {
        if (_captured || _world == null)
            return;
        _captured = true;
        var path = BattleAssets.ToAbsolutePath(_screenshotPath ?? "res://docs/evidence/battle_1_1.png");
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var image = GetViewport().GetTexture().GetImage();
            var size = $"{image.GetWidth()}x{image.GetHeight()}";
            var error = image.SavePng(path);
            GD.Print($"SCREENSHOT path={path} size={size} error={error}");
            PrintValidation();
            if (error != Error.Ok)
                GD.PrintErr($"SCREENSHOT failed: {error}");
        }
        catch (Exception ex)
        {
            GD.PrintErr($"SCREENSHOT exception: {ex}");
        }
        if (!_keepOpen)
            GetTree().Quit();
    }

    private void PrintValidation()
    {
        if (_world == null)
            return;
        GD.Print("BATTLE VALIDATE BEGIN");
        GD.Print($"BATTLE VALIDATE level={_world.Plan.Id} seed={_seed} tick={_world.Tick} phase={_world.Phase} sun={_world.Sun} autoCollect={_world.AutoCollect}");
        GD.Print($"BATTLE VALIDATE screen={_screen} chooser=[{string.Join(",", _chooserSelected)}] hint='{_chooserHint}'");
        GD.Print($"BATTLE VALIDATE playableRows=[{string.Join(",", _world.PlayableRows)}] plants={_world.Plants.Count} zombies={_world.Zombies.Count} projectiles={_world.Projectiles.Count} coins={_world.Coins.Count} mowers={_world.Mowers.Count}");
        var cards = new List<string>();
        for (var i = 0; i < _world.Cards.Length; i++)
        {
            var card = _world.Cards[i];
            if (!card.Active)
                continue;
            cards.Add($"slot{i}:seed={card.SeedIndex}:cd={card.CooldownTicks}/{card.TotalCooldownTicks}");
        }
        GD.Print($"BATTLE VALIDATE cards=[{string.Join(",", cards)}] selected={_selectedSlot} suppressed={_selectionSuppressed} shovel={_shovelMode}");
        foreach (var (id, plant) in _world.Plants.Active())
        {
            GD.Print($"BATTLE VALIDATE plant {id} seed={plant.SeedIndex} col={plant.Column} row={plant.Row} x={plant.X:F1} y={plant.Y:F1} hp={plant.Health}");
            if (_plantViews.TryGetValue(id, out var view))
            {
                GD.Print($"BATTLE VALIDATE plant view pos=({view.Position.X:F1},{view.Position.Y:F1}) actor={view.Actor?.Body?.Definition?.Name} " +
                         $"body={view.Actor?.Body?.CurrentAnimation?.Name} head={view.Actor?.Head?.CurrentAnimation?.Name}");
            }
        }
        foreach (var (id, zombie) in _world.Zombies.Active())
        {
            GD.Print($"BATTLE VALIDATE zombie {id} type={zombie.TypeIndex} row={zombie.Row} x={zombie.X:F1} y={zombie.Y:F1} hp={zombie.Health} phase={zombie.Phase}");
            if (_zombieViews.TryGetValue(id, out var view))
                GD.Print($"BATTLE VALIDATE zombie view pos=({view.Position.X:F1},{view.Position.Y:F1}) body={view.Actor?.Body?.CurrentAnimation?.Name} frame={view.Actor?.Body?.CurrentGlobalFrame} parts={view.Actor?.Body?.LastDrawnPartCount}");
        }
        foreach (var (id, coin) in _world.Coins.Active())
            GD.Print($"BATTLE VALIDATE coin {id} type={coin.CoinType} state={coin.CoinState} x={coin.X:F1} y={coin.Y:F1} targetY={coin.TargetY:F1}");
        foreach (var (id, mower) in _world.Mowers.Active())
            GD.Print($"BATTLE VALIDATE mower {id} row={mower.Row} x={mower.X:F1} y={mower.Y:F1} triggered={mower.Triggered}");
        GD.Print($"BATTLE VALIDATE hint='{_hint}' hintBand={_hintBandVisible} paused={_paused} ended={_levelEnded} won={_won}");
        GD.Print($"BATTLE VALIDATE views plants={_plantViews.Count} zombies={_zombieViews.Count} projectiles={_projectileViews.Count} suns={_sunViews.Count} mowers={_mowerViews.Count}");
        GD.Print("BATTLE VALIDATE audio cues=[" + string.Join(",", _audio.Cues.OrderBy(pair => pair.Key).Select(pair => pair.Key + ":" + pair.Value)) + "]");
        GD.Print($"BATTLE VALIDATE assetRoot={_assets.RootPath} textures={_assets.CachedTextureCount} warnings={_assets.Warnings.Count}");
        foreach (var warning in _assets.Warnings.Take(20))
            GD.Print($"BATTLE VALIDATE warning: {warning}");
        if (_screenshotPath != null)
            GD.Print($"BATTLE VALIDATE screenshot={BattleAssets.ToAbsolutePath(_screenshotPath)}");
        GD.Print("BATTLE VALIDATE END");
    }

    // ---------------------------------------------------------------------
    // Arguments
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
            var value = equals >= 0 ? text[(equals + 1)..] : "true";
            switch (key)
            {
                case "self-test":
                    _selfTest = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "screenshot":
                    _screenshotPath = value;
                    break;
                case "demo":
                    _demo = value.ToLowerInvariant() switch
                    {
                        "planted" => DemoPhase.Planted,
                        "dave" => DemoPhase.Dave,
                        "shovel" => DemoPhase.Shovel,
                        "start" => DemoPhase.Start,
                        "battle" => DemoPhase.Battle,
                        "cooldown" => DemoPhase.Cooldown,
                        "chooser" => DemoPhase.Chooser,
                        "chooser-selected" => DemoPhase.ChooserSelected,
                        "finalwave" => DemoPhase.FinalWave,
                        "showcase" => DemoPhase.Showcase,
                        "pause" => DemoPhase.Pause,
                        "gait" => DemoPhase.Gait,
                        "night" => DemoPhase.Night,
                        "shoot" => DemoPhase.Shoot,
                        "win" => DemoPhase.Win,
                        "lose" => DemoPhase.Lose,
                        "true" => DemoPhase.Battle,
                        _ => DemoPhase.Battle,
                    };
                    break;
                case "seed":
                    if (uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed))
                        _seed = seed;
                    break;
                case "level":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var level))
                        _initialLevelIndex = Math.Max(1, level);
                    break;
                case "level-id":
                    _initialLevelId = value;
                    break;
                case "asset-root":
                    _assetRootOverride = value;
                    break;
                case "keep-open":
                    _keepOpen = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "auto-collect":
                    _autoCollectRequested = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "mute":
                    _muteRequested = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "audio-test":
                    _audioTest = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "self-test-skip-next":
                case "skip-next":
                    _skipNextSelfTest = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
            }
        }
    }
}

/// <summary>Control canvas with a draw callback (keeps the scene graph tiny).</summary>
internal partial class BattleDrawControl : Control
{
    public Action<CanvasItem>? DrawAction;

    public override void _Draw() => DrawAction?.Invoke(this);
}

/// <summary>Node2D canvas with a draw callback.</summary>
internal partial class BattleDrawNode : Node2D
{
    public Action<CanvasItem>? DrawAction;

    public override void _Draw() => DrawAction?.Invoke(this);
}

/// <summary>Presentation-side sound hook. Cue counts are kept for validation; the bank plays the Ogg.</summary>
public sealed class BattleAudioHooks
{
    public Dictionary<string, int> Cues { get; } = new(StringComparer.Ordinal);
    public BattleSoundBank? Bank { get; set; }
    public bool SoundEnabled { get; set; } = true;

    public void Play(string cue)
    {
        Cues[cue] = Cues.TryGetValue(cue, out var count) ? count + 1 : 1;
        if (SoundEnabled)
            Bank?.Play(cue);
    }
}
