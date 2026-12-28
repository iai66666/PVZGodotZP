using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.8 P4b Tree of Wisdom — GAMEMODE_TREE_OF_WISDOM (EN 1.0.0.1051).
/// Ported from Lawn/Challenge.cpp:5293-5713 TreeOfWisdom*, Lawn/Board.cpp (Zen/Tow chrome,
/// PickUpTool/MouseDown/GetZenButtonRect/DrawZenButtons/CanUseGameObject) and
/// Lawn/CursorObject.cpp. No plants / zombies / sun / coins: only the tree, six clouds,
/// the Tree Food tool, the TOW toolbar (TREE_FOOD + NEXT_GARDEN), the stone MAIN MENU
/// button, the ZEN shop button and the shared StoreScreenOverlay.
///
/// Rendering groups: the source's DrawRenderGroup(0,2,3,4) (Challenge.cpp:5312/5328/5331/
/// 5342) is mapped onto four in-sync ReanimPlayers on the same definition: tree (prefix
/// 'tree' -> group 2), grass ('grass' -> group 3), overlay ('overlay'/'leaf'/'bunch' ->
/// group 4) plus two white-overlay hover clones. The source assigns 'bg' to group 1
/// (5396) yet nothing ever draws group 1; its own comment calls the first draw '绘制背景'.
/// The bg track is a static 800x600 track from frame 0 (no transforms), so we draw it
/// first as the original visible background: ZenBackdropDraw with mirrored 16:9 wings.
/// </summary>
public partial class TreeOfWisdomScene : Control
{
    public const string ScenePath = "res://src/Scenes/TreeOfWisdomScene.tscn";
    public const string TreeReanimName = "TreeOfWisdom";
    public const string CloudsReanimName = "TreeOfWisdomClouds";
    public const string TreeFoodReanimName = "TreeFood";
    public const string ZenMusicTrack = "zen_garden";

    private const int WorldWidth = 800;
    private const int WorldHeight = 600;

    // ------------------------------------------------------------ probe/test surface
    /// <summary>Starting tree height override (probes only). Null = profile ChallengeRecords[TOW].</summary>
    public int? StartingHeightOverride { get; set; }
    /// <summary>Deterministic RNG seed override (probes only).</summary>
    public uint? RandomSeedOverride { get; set; }
    /// <summary>Probes drive ticks with ProbeAdvanceTicks and disable the wall-clock accumulator.</summary>
    public bool ManualClock { get; set; }
    public bool PauseSimulation { get; set; }
    /// <summary>Probe-only mouse override (headless capture cannot move the OS pointer).</summary>
    public Vector2? ProbeMouseOverride { get; set; }
    public void ProbeRefreshHud()
    {
        if (ProbeMouseOverride.HasValue) _mouse = ProbeMouseOverride.Value;
        ComputeHover();
        ApplyHoverOverlays();
        _hudSignature = long.MinValue;
        QueueRedrawHudIfChanged();
        _hud?.QueueRedraw();
    }
    public TreeOfWisdomRuntime Runtime => _runtime;
    public UserProfile Profile => _profile;
    public string ProfileName => _profile?.Name ?? string.Empty;
    public int TreeHeight => _runtime?.Height ?? 0;
    public TreeOfWisdomState TalkState => _runtime?.State ?? TreeOfWisdomState.Normal;
    public int StateCounter => _runtime?.StateCounter ?? 0;
    public int TalkIndex => _runtime?.TalkIndex ?? 0;
    public string CurrentTalkKey => TreeOfWisdomRules.TalkKey(TalkIndex);
    public bool CursorIsTreeFood => _cursorFood;
    public bool ToolActive => _runtime?.ToolActive ?? false;
    public bool IsStoreOpen => _store != null;
    public bool MouseOnTree => _mouseOnTree;
    public bool AssetsReady => _assetProblem.Length == 0;
    public string AssetProblem => _assetProblem;
    public ReanimDefinition? TreeDefinition => _defTree;
    public ReanimDefinition? CloudsDefinition => _defClouds;
    public ReanimDefinition? TreeFoodDefinition => _defFood;
    public ReanimPlayer? TreeLayer => _treeLayer;
    public ReanimPlayer? GrassLayer => _grassLayer;
    public ReanimPlayer? OverlayLayer => _overlayLayer;
    public ReanimPlayer? TreeFoodToolPlayer => _toolPlayer;
    public ReanimPlayer? CloudPlayer(int index) => index >= 0 && index < _cloudPlayers.Length ? _cloudPlayers[index] : null;
    public int ReadyCloudCount { get; private set; }
    public float LastMouseX => _mouse.X;
    public float LastMouseY => _mouse.Y;
    public string HoverChrome => _hoverChrome switch { 1 => "menu", 2 => "store", 3 => "food", 4 => "next", _ => "none" };
    public bool HasStoreClosedHandler => _store != null && _store.Closed != null;
    public int Ticks => _clock.Tick;
    /// <summary>Original mExtraOverlayColor alpha (0..1) currently enabled on the tree/overlay layers.</summary>
    public float TreeLayerHoverAlpha => _treeLayer != null && _treeLayer.ExtraOverlayEnabled ? _treeLayer.ExtraOverlayColor.A : 0f;
    public float OverlayLayerHoverAlpha => _overlayLayer != null && _overlayLayer.ExtraOverlayEnabled ? _overlayLayer.ExtraOverlayColor.A : 0f;
    public string LastRoute { get; private set; } = string.Empty;
    public int SavedCount { get; private set; }
    public int GrowEvents { get; private set; }
    public int FeedEvents { get; private set; }
    public bool LeftHandled => _leaveHandled;

    // ------------------------------------------------------------ data
    private StartupAssets _assets = null!;
    private MenuAssets _menu = null!;
    private ReanimAssetLibrary _library = null!;
    private ReanimDefinition? _defTree;
    private ReanimDefinition? _defClouds;
    private ReanimDefinition? _defFood;
    private ZenStrings _strings = null!;
    private ZenStrings? _englishStrings;
    private UserProfile _profile = null!;
    private TreeOfWisdomLaunchRequest? _request;
    private TreeOfWisdomRuntime _runtime = null!;
    private Mt19937 _rng = new(1u);
    private readonly SimClock _clock = new();
    private MenuFont? _fontBubble;
    private MenuFont? _fontHeight;
    private bool _chinese;
    private string _assetProblem = string.Empty;

    // Textures (UI layer; reanim textures stay inside their definitions).
    private Texture2D? _texBubble;
    private Texture2D? _texShovelBank;
    private Texture2D? _texChocolate;
    private Texture2D? _texNextGarden;
    private Texture2D? _texShop;
    private Texture2D? _texShopHi;
    private Texture2D? _texTreeFoodCursor;
    private AudioStream? _sndTap;
    private AudioStream? _sndBuzzer;
    private AudioStream? _sndFertilizer;
    private AudioStream? _sndGraveButton;

    // Canvas nodes
    private Control? _world;
    private TreeOfWisdomDrawLayer? _hud;
    private readonly List<ReanimPlayer> _treeLayers = new();
    private readonly ReanimPlayer?[] _cloudPlayers = new ReanimPlayer?[TreeOfWisdomRules.CloudCount];
    private ReanimPlayer? _treeLayer, _grassLayer, _overlayLayer, _toolPlayer;
    private float[] _cloudApplied = new float[TreeOfWisdomRules.CloudCount];
    private Viewport? _viewport;
    private bool _leaving;
    private bool _leaveHandled;
    private bool _storeOpen;
    private StoreScreenOverlay? _store;
    private bool _cursorFood;
    private Vector2 _mouse = new(-1000f, -1000f);
    private Vector2 _lastMouse = new(-1000f, -1000f);
    private int _hoverChrome;
    private bool _mouseOnTree;
    private long _hudSignature = long.MinValue;
    private bool _destroyed;

    // ============================================================ lifecycle
    public override void _Ready()
    {
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);
        WidescreenBackdrop.Begin(this);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        _viewport = GetViewport();
        if (_viewport != null) _viewport.SizeChanged += OnViewportSizeChanged;
        _request = ZenGardenRouter.ConsumePendingTree();
        try
        {
            LoadProfile();
            LoadAssets();
            if (_assetProblem.Length == 0) BuildWorld();
        }
        catch (Exception exception)
        {
            _assetProblem = exception.Message;
            GD.PushError("TOW init failed: " + exception);
        }
        QueueRedraw();
        _hud?.QueueRedraw();
        MaybeStartTowCursorProbe();
    }

    public override void _ExitTree()
    {
        if (_destroyed) return;
        _destroyed = true;
        if (_viewport != null && GodotObject.IsInstanceValid(_viewport))
            _viewport.SizeChanged -= OnViewportSizeChanged;
        _viewport = null;
        // Board::DisposeBoard (Board.cpp:243-248): TOW -> TreeOfWisdomLeave() (pending tool grows).
        try { TreeOfWisdomLeave(); }
        catch (Exception exception) { GD.PushWarning("TOW exit leave failed: " + exception.Message); }
    }

    private void LoadProfile()
    {
        var requestedName = _request?.ProfileName;
        UserProfile? requested = null;
        if (!string.IsNullOrWhiteSpace(requestedName))
            requested = UserProfileStore.FindProfile(requestedName);
        _profile = requested ?? UserProfileStore.LoadOrCreate();
        _profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        _profile.ChallengeRecords ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    private void LoadAssets()
    {
        _assets = new StartupAssets();
        // Validate builds ReanimLibrary/strings. Other required assets might be missing in a
        // partial slice; keep going as long as the TOW pieces load below.
        if (!_assets.Validate())
        {
            foreach (var error in _assets.Errors) GD.PushWarning("TOW startup asset: " + error);
        }
        _assets.LoadLocalization(_profile.Language);
        _menu = _assets.MenuLayer ?? new MenuAssets(_assets.RootPath);
        _chinese = _assets.Localization?.IsChinese == true || (_profile.Language ?? "").StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        _strings = ZenStrings.Load(_assets, _assets.Localization);
        try { _englishStrings = ZenStrings.Load(_assets.RootPath, "en"); } catch { _englishStrings = null; }
        _library = _assets.ReanimLibrary ?? new ReanimAssetLibrary(Path.Combine(_assets.RootPath, "reanim"));
        _defTree = _library.LoadDefinition(TreeReanimName);
        _defClouds = _library.LoadDefinition(CloudsReanimName);
        _defFood = _library.LoadDefinition(TreeFoodReanimName);
        if (_defTree == null || _defClouds == null || _defFood == null)
        { _assetProblem = "Tree of Wisdom reanim definitions failed to load"; return; }
        if (_defTree.MissingImageSymbols.Count > 0) GD.PushError("TOW missing tree images: " + string.Join(",", _defTree.MissingImageSymbols));
        if (_defClouds.MissingImageSymbols.Count > 0) GD.PushError("TOW missing cloud images: " + string.Join(",", _defClouds.MissingImageSymbols));
        if (_defFood.MissingImageSymbols.Count > 0) GD.PushError("TOW missing tree food images: " + string.Join(",", _defFood.MissingImageSymbols));
        // Bubble text: the CN strings carry manual line breaks authored for the 15 px localized
        // face (14 chars in the 233 px rect); the EN table was authored for BrianneTod16.
        _fontBubble = _chinese ? (_menu.Font("cn15") ?? _menu.Font(CnV2FontText.DialogFontName) ?? _menu.Font("BrianneTod16"))
                              : (_menu.Font("BrianneTod16") ?? _menu.Font("cn15"));
        // FONT_HOUSEOFTERROR16 white: the generated page is pure-black alpha ink, so re-upload the
        // same FNT metrics with white RGB + original alpha (same fix StoreScreenOverlay uses).
        _fontHeight = LoadWhiteMaskFont("HouseofTerror16") ?? _menu.Font("DwarvenTodcraft18");
        _texBubble = _menu.Texture("images/Store_SpeechBubble2.png");
        _texShovelBank = _menu.Texture("images/ShovelBank.png");
        _texChocolate = _menu.Texture("images/Chocolate.png");
        _texNextGarden = _menu.Texture("images/Zen_NextGarden.png");
        _texShop = _menu.Texture("images/zenshopbutton.png");
        _texShopHi = _menu.Texture("images/zenshopbutton_highlight.png");
        _texTreeFoodCursor = _menu.Texture("images/TreeFood.png");
        _sndTap = HasSound("tap.ogg") ? _assets.Sound("tap.ogg") : null;
        _sndBuzzer = HasSound("buzzer.ogg") ? _assets.Sound("buzzer.ogg") : null;
        _sndFertilizer = HasSound("fertilizer.ogg") ? _assets.Sound("fertilizer.ogg") : null;
        _sndGraveButton = HasSound("gravebutton.ogg") ? _assets.Sound("gravebutton.ogg") : null;
        GD.Print($"TOW assets tree={_defTree.Tracks.Count}tracks/{_defTree.Animations.Count}anims missing={_defTree.MissingImageSymbols.Count} " +
                 $"clouds={_defClouds.Tracks.Count}tracks missing={_defClouds.MissingImageSymbols.Count} food={_defFood.TimelineFrames}f missing={_defFood.MissingImageSymbols.Count} " +
                 $"chinese={_chinese} font={_fontBubble?.Name ?? "-"} heightFont={_fontHeight?.Name ?? "-"} heightCovers={( _fontHeight?.Covers("100 Feet Tall") ?? false)} stringKeys={_strings.Count}");
    }

    private MenuFont? LoadWhiteMaskFont(string name)
    {
        var fnt = Path.Combine(_assets.RootPath, "fonts", name + ".fnt");
        if (!File.Exists(fnt)) return null;
        try { return MenuFont.Load(fnt, _menu, c => new Color(1f, 1f, 1f, c.A)); }
        catch (Exception exception) { GD.PushWarning("TOW white-mask font load failed " + name + ": " + exception.Message); return null; }
    }

    private bool HasSound(string file) => _assets.HasFile("sounds/" + file);

    private AudioDirector? Director => AudioDirector.Instance;

    private void PlayUi(AudioStream? stream)
    {
        if (stream != null) Director?.PlaySfx(stream, 0f, 1f);
    }

    // ============================================================ build world
    private void BuildWorld()
    {
        _world = new Control { Name = "TowWorld", MouseFilter = MouseFilterEnum.Ignore, Position = Vector2.Zero, Size = new Vector2(WorldWidth, WorldHeight) };
        AddChild(_world);
        _hud = new TreeOfWisdomDrawLayer { Name = "TowHud", MouseFilter = MouseFilterEnum.Ignore, Position = Vector2.Zero, Size = new Vector2(WorldWidth, WorldHeight), OnDraw = DrawHud };
        AddChild(_hud);

        var height = StartingHeightOverride ?? TreeOfWisdomRules.GetHeight(_profile.ChallengeRecords);
        _runtime = new TreeOfWisdomRuntime(height);
        var seed = RandomSeedOverride ?? unchecked((uint)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() ^ (uint)System.Environment.ProcessId);
        _rng = new Mt19937(seed);
        _runtime.Initialize(_rng);

        BuildClouds();
        BuildTreeLayers();

        // First tree animation: anim_grow{clamp(record,1,50)} rate 18, then mAnimTime = 0.99.
        PlayTreeAnimation(_runtime.AnimationName, _runtime.AnimationRate, startNormalized: TreeOfWisdomRules.InitTreeAnimTime);
        for (var i = 0; i < _cloudPlayers.Length; i++) _cloudApplied[i] = float.NaN;
        SyncCloudPlayers(force: true);

        _clock.Reset();
        GD.Print($"TOW ready profile={_profile.Name} height={_runtime.Height} anim={_runtime.AnimationName} " +
                 $"state={_runtime.State} counter={_runtime.StateCounter} talk={_runtime.TalkIndex} clouds={ReadyCloudCount} " +
                 $"cloudCounters=[{string.Join(",", Array.ConvertAll(_runtime.Clouds, c => c.Counter))}] " +
                 $"cloudTimes=[{string.Join(",", Array.ConvertAll(_runtime.Clouds, c => c.AnimTime.ToString("0.###", CultureInfo.InvariantCulture)))}] " +
                 $"foodRaw={GetTreeFoodRaw()} seed={seed} from={_request?.Source ?? "direct"} fromZen={_request?.FromZen ?? false}");

        // K09: first entry without any tree food -> Crazy Dave 3200 dialogue; its click grants
        // TREE_FOOD=1005 and then starts MUSIC_TUNE_ZEN_GARDEN. Otherwise TOW starts the music now.
        // StartLevelIntro TOW branch starts MUSIC_TUNE_ZEN_GARDEN even when the first-entry
        // Dave cutscene is active (CutScene.cpp:918-921); later entries also start it here.
        StartDave3200IfNeeded();
        Director?.PlayMusicWithFadeIn(ZenMusicTrack, 0.0, 0.0f, 0.5f, 0.5f);
    }

    private void BuildClouds()
    {
        for (var i = 0; i < TreeOfWisdomRules.CloudCount; i++)
        {
            var trackName = "Cloud" + (i + 1).ToString(CultureInfo.InvariantCulture);
            var track = _defClouds!.FindTrack(trackName);
            if (track == null) { GD.PushError($"TOW missing cloud track {trackName}"); continue; }
            var first = -1; var last = -1;
            var limit = Math.Min(track.Frames.Length, _defClouds.TimelineFrames);
            for (var f = 0; f < limit; f++)
            {
                if (track.Frames[f].F < 0f) continue;
                if (first < 0) first = f;
                last = f;
            }
            if (first < 0) { GD.PushError($"TOW cloud track {trackName} has no visible frames"); continue; }
            var player = new ReanimPlayer
            {
                Name = "TowCloud" + (i + 1),
                AutoAdvance = false,
            };
            _world!.AddChild(player);
            player.ConfigureFrameRange(_defClouds, trackName, first, last, loop: false, speed: 0f);
            player.QueueRedraw();
            _cloudPlayers[i] = player;
            _runtime.CloudFrameCounts[i] = Math.Max(1, player.CurrentAnimation?.FrameCount ?? (last - first + 1));
            ReadyCloudCount++;
        }
    }

    private static bool IsTreeTrack(string name) => name.StartsWith("tree", StringComparison.OrdinalIgnoreCase);
    private static bool IsGrassTrack(string name) => name.StartsWith("grass", StringComparison.OrdinalIgnoreCase);
    private static bool IsOverlayTrack(string name) =>
        name.StartsWith("overlay", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("leaf", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("bunch", StringComparison.OrdinalIgnoreCase);

    private void BuildTreeLayers()
    {
        // Child order == source DrawRenderGroup order: clouds (already added), tree (2),
        // grass (3), overlay/leaf/bunch (4). Hover white pass is now drawn per track inside
        // ReanimPlayer.DrawTrackOn (ExtraOverlayEnabled), exactly like Reanimation::DrawTrack —
        // no cloned players, no shader approximation.
        _treeLayer = CreateTreeLayer("TowTree", IsTreeTrack);
        _grassLayer = CreateTreeLayer("TowGrass", IsGrassTrack);
        _overlayLayer = CreateTreeLayer("TowOverlay", IsOverlayTrack);
        _treeLayer.ExtraOverlayColor = new Color(1f, 1f, 1f, TreeOfWisdomRules.HoverTreeAlpha(_runtime.Height) / 255f);
        _overlayLayer.ExtraOverlayColor = new Color(1f, 1f, 1f, TreeOfWisdomRules.HoverOverlayAlpha / 255f);
    }

    private ReanimPlayer CreateTreeLayer(string name, Func<string, bool> belongs)
    {
        var player = new ReanimPlayer
        {
            Name = name,
            Position = new Vector2(0.5f, 0.5f), // TreeOfWisdomInit: AddReanimation(0.5, 0.5, ...)
            AutoAdvance = false,
        };
        _world!.AddChild(player);
        foreach (var track in _defTree!.Tracks)
            if (!belongs(track.Name)) player.HiddenTracks.Add(track.Name);
        player.Configure(_defTree, _runtime.AnimationName, loop: false, speed: _runtime.AnimationRate / Math.Max(1f, _defTree.Fps));
        _treeLayers.Add(player);
        return player;
    }

    private void PlayTreeAnimation(string animationName, float rateFramesPerSecond, float startNormalized)
    {
        if (_defTree == null) return;
        var speed = rateFramesPerSecond / Math.Max(1f, _defTree.Fps);
        foreach (var player in _treeLayers)
        {
            if (!player.TryPlay(animationName, loop: false, speed: speed))
            {
                GD.PushWarning($"TOW animation missing: {animationName}");
                continue;
            }
            if (startNormalized >= 0f)
            {
                var frames = Math.Max(1, player.CurrentAnimation?.FrameCount ?? 1);
                player.SeekFramePosition(startNormalized * frames);
            }
            player.QueueRedraw();
        }
    }

    private void SyncCloudPlayers(bool force)
    {
        for (var i = 0; i < _cloudPlayers.Length; i++)
        {
            var player = _cloudPlayers[i];
            if (player == null) continue;
            var cloud = _runtime.Clouds[i];
            if (!force && Mathf.IsEqualApprox(_cloudApplied[i], cloud.AnimTime)) continue;
            var frames = Math.Max(1, _runtime.CloudFrameCounts[i]);
            player.SeekFramePosition(cloud.AnimTime * frames);
            player.QueueRedraw();
            _cloudApplied[i] = cloud.AnimTime;
        }
    }

    private void OnViewportSizeChanged()
    {
        QueueRedraw();
        _hud?.QueueRedraw();
    }

    // ============================================================ simulation
    public override void _Process(double delta)
    {
        if (_assetProblem.Length > 0 || PauseSimulation) return;
        if (_storeOpen || _leaving) return;
        if (!ManualClock) _clock.Advance(delta, _ => StepTick());
        UpdateMouseAndHover();
    }

    /// <summary>Probe helper: run exactly N 100 Hz ticks (no wall-clock dependence).</summary>
    public void ProbeAdvanceTicks(int ticks)
    {
        for (var i = 0; i < ticks; i++) StepTick();
    }

    /// <summary>One 100 Hz board update in Board::Update order: EffectSystem::Update (tree/tool
    /// reanim advance) -> mChallenge->Update() (tool loopCount check, counters, talk state,
    /// explicit cloud Update) -> render sync.</summary>
    public void StepTick()
    {
        if (_runtime == null || _leaving) return;
        const float dt = 0.01f;

        // 0) Board::Update begins with mCutScene->Update(): first-entry K09 intro timeline.
        //    While the cutscene runs the talk counter is frozen (mGameScene != SCENE_PLAYING).
        if (_cutsceneActive) CutsceneTick(dt);

        // 1) EffectSystem::Update: every non-attachment reanimation advances once.
        foreach (var player in _treeLayers) player.Advance(dt);
        if (_toolPlayer != null) _toolPlayer.Advance(dt);

        var oldHeight = _runtime.Height;
        var oldState = _runtime.State;
        var oldTalk = _runtime.TalkIndex;
        var toolFinished = _toolPlayer != null && _toolPlayer.IsFinished;

        // 2) Challenge::TreeOfWisdomUpdate (tool completion first, then state counter, then
        //    state switch, then the cloud counters; the runtime also applies the explicit
        //    aReanimCloud->Update() second cloud step).
        _runtime.Tick(_rng, toolFinished, dt, scenePlaying: !_cutsceneActive);

        // 3) Mirror state mutations into the view.
        if (_runtime.Height != oldHeight)
        {
            OnTreeGrew();
            if (_toolPlayer != null) RemoveToolPlayer();
            if (_mouseOnTree) ApplyHoverOverlays(); // hover alpha threshold (18) / overlay follow the new height
        }
        else if (_toolPlayer != null && !_runtime.ToolActive)
        {
            RemoveToolPlayer();
        }
        SyncCloudPlayers(force: false);
        foreach (var player in _treeLayers) player.QueueRedraw();
        if (_toolPlayer != null) _toolPlayer.QueueRedraw();

        if (_runtime.State != oldState || _runtime.TalkIndex != oldTalk || _runtime.Height != oldHeight)
        {
            GD.Print($"TOW state={_runtime.State} counter={_runtime.StateCounter} talk={_runtime.TalkIndex} height={_runtime.Height} tool={_runtime.ToolActive} tick={_clock.Tick}");
        }
        QueueRedrawHudIfChanged();
    }

    private void OnTreeGrew()
    {
        GrowEvents++;
        PlayTreeAnimation(_runtime.AnimationName, _runtime.AnimationRate, startNormalized: -1f);
        Director?.PlayCue("plantgrow");
        GD.Print($"TOW grow height={_runtime.Height} anim={_runtime.AnimationName} rate={_runtime.AnimationRate} state={_runtime.State} counter={_runtime.StateCounter}");
        SaveProfile();
        QueueRedrawHudIfChanged();
    }

    public void SaveProfile()
    {
        if (_profile == null || _runtime == null) return;
        try
        {
            _profile.ChallengeRecords ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            TreeOfWisdomRules.RemoveCaseVariants(_profile.ChallengeRecords);
            _profile.ChallengeRecords[TreeOfWisdomRules.RecordKey] = _runtime.Height;
            UserProfileStore.Save(_profile);
            SavedCount++;
            GD.Print($"TOW save height={_runtime.Height} foodRaw={GetTreeFoodRaw()} saved={SavedCount}");
        }
        catch (Exception exception)
        {
            GD.PushWarning("TOW save failed: " + exception.Message);
        }
    }

    public int GetTreeFoodRaw()
    {
        if (_profile?.StorePurchases == null) return 0;
        return _profile.StorePurchases.TryGetValue(TreeOfWisdomRules.TreeFoodItemId, out var raw) ? raw : 0;
    }

    private void SetTreeFoodRaw(int raw)
    {
        _profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        _profile.StorePurchases[TreeOfWisdomRules.TreeFoodItemId] = Math.Max(0, raw);
    }

    // ============================================================ input
    public override void _GuiInput(InputEvent @event)
    {
        if (_assetProblem.Length > 0 || _leaving || _storeOpen) return;
        if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            _mouse = button.Position;
            if (button.Pressed)
            {
                HandleClick(button.Position);
                AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion motion)
        {
            _mouse = motion.Position;
        }
    }

    private void UpdateMouseAndHover()
    {
        _mouse = ProbeMouseOverride ?? GetLocalMousePosition();
        if (_mouse != _lastMouse)
        {
            _lastMouse = _mouse;
            if (_cursorFood && _hud != null) _hud.QueueRedraw();
        }
        var oldChrome = _hoverChrome;
        var oldOnTree = _mouseOnTree;
        ComputeHover();
        if (oldChrome != _hoverChrome) _hud?.QueueRedraw();
        if (oldOnTree != _mouseOnTree) ApplyHoverOverlays();
    }

    private void ComputeHover()
    {
        if (_runtime == null) return;
        if (_cutsceneActive) { _mouseOnTree = false; _hoverChrome = 0; return; } // board buttons/interaction off during the CutScene
        _mouseOnTree = _cursorFood && TreeOfWisdomRules.HitRect(_runtime.Height).Contains(_mouse.X, _mouse.Y);
        _hoverChrome = 0;
        if (!_cursorFood)
        {
            if (TreeOfWisdomRules.MenuButtonRect.Contains(_mouse.X, _mouse.Y)) _hoverChrome = 1;
            else if (TreeOfWisdomRules.StoreButtonRect.Contains(_mouse.X, _mouse.Y)) _hoverChrome = 2;
            else if (_runtime.CanFeed && TreeOfWisdomRules.FoodButtonRect.Contains(_mouse.X, _mouse.Y)) _hoverChrome = 3;
            else if (TreeOfWisdomRules.NextGardenButtonRect.Contains(_mouse.X, _mouse.Y)) _hoverChrome = 4;
        }
    }

    private void ApplyHoverOverlays()
    {
        if (_runtime == null) return;
        // Challenge::TreeOfWisdomDraw: group 2 (tree/wood) gets mExtraOverlayColor alpha
        // 128 when size<18 else 48; group 4 (overlay/leaf/bunch = the roots) always alpha 32;
        // group 3 (grass) and bg never get the overlay. Drawn per track inside ReanimPlayer.
        if (_treeLayer != null)
        {
            _treeLayer.ExtraOverlayEnabled = _mouseOnTree;
            _treeLayer.ExtraOverlayColor = new Color(1f, 1f, 1f, TreeOfWisdomRules.HoverTreeAlpha(_runtime.Height) / 255f);
            _treeLayer.QueueRedraw();
        }
        if (_overlayLayer != null)
        {
            _overlayLayer.ExtraOverlayEnabled = _mouseOnTree;
            _overlayLayer.ExtraOverlayColor = new Color(1f, 1f, 1f, TreeOfWisdomRules.HoverOverlayAlpha / 255f);
            _overlayLayer.QueueRedraw();
        }
    }

    /// <summary>Board::MouseDown for TOW: with a tool the board consumes the click first
    /// (Challenge::TreeOfWisdomTool); otherwise menu button, store button, then tool hits.</summary>
    public void HandleClick(Vector2 p)
    {
        if (_runtime == null || _leaving || _storeOpen || _assetProblem.Length > 0) return;
        if (_cutsceneActive)
        {
            // CutScene::MouseDown -> AdvanceCrazyDaveDialog only advances a live message; clicks
            // before t=2750 or while Dave is leaving are ignored.
            if (_daveMessageActive) AdvanceTutorial();
            return;
        }
        if (_cursorFood)
        {
            if (TreeOfWisdomRules.HitRect(_runtime.Height).Contains(p.X, p.Y)) Fertilize();
            _cursorFood = false; // ClearCursor unconditionally in TreeOfWisdomTool
            _mouseOnTree = false;
            ApplyHoverOverlays();
            ComputeHover();
            _hud?.QueueRedraw();
            return;
        }
        if (TreeOfWisdomRules.MenuButtonRect.Contains(p.X, p.Y))
        {
            PlayUi(_sndGraveButton ?? _sndTap);
            BackToMainMenu();
            return;
        }
        if (TreeOfWisdomRules.StoreButtonRect.Contains(p.X, p.Y))
        {
            PlayUi(_sndTap);
            OpenStore();
            return;
        }
        if (TreeOfWisdomRules.NextGardenButtonRect.Contains(p.X, p.Y))
        {
            PlayUi(_sndTap);
            NextGarden();
            return;
        }
        if (_runtime.CanFeed && TreeOfWisdomRules.FoodButtonRect.Contains(p.X, p.Y))
        {
            PickUpTreeFood();
            return;
        }
    }

    private void PickUpTreeFood()
    {
        // Board::PickUpTool OBJECT_TYPE_TREE_FOOD (Board.cpp:4456-4468).
        if (!_runtime.CanFeed) return;
        if (TreeOfWisdomRules.CanPickTreeFood(GetTreeFoodRaw()))
        {
            _cursorFood = true;
            GD.Print($"TOW pick tree_food cursor=TREE_FOOD foodRaw={GetTreeFoodRaw()} height={_runtime.Height} state={_runtime.State}");
        }
        else
        {
            PlayUi(_sndBuzzer);
            GD.Print($"TOW pick tree_food denied buzzer foodRaw={GetTreeFoodRaw()} height={_runtime.Height} state={_runtime.State}");
        }
        ComputeHover();
        _hud?.QueueRedraw();
    }

    /// <summary>Challenge::TreeOfWisdomFertilize (Challenge.cpp:5461-5479).</summary>
    private void Fertilize()
    {
        var raw = GetTreeFoodRaw();
        if (raw <= 0) return;
        SetTreeFoodRaw(raw - 1);
        _runtime.Fertilize();
        _cursorFood = false;
        SpawnToolPlayer();
        PlayUi(_sndFertilizer);
        FeedEvents++;
        SaveProfile();
        GD.Print($"TOW fertilize foodRaw {raw}->{GetTreeFoodRaw()} state={_runtime.State} tool=True toolPos=({TreeOfWisdomRules.TreeFoodX},{TreeOfWisdomRules.TreeFoodY}) height={_runtime.Height}");
        QueueRedrawHudIfChanged();
    }

    private void SpawnToolPlayer()
    {
        if (_toolPlayer != null) return;
        if (_defFood == null || _world == null) return;
        var player = new ReanimPlayer
        {
            Name = "TowTreeFoodTool",
            Position = new Vector2(TreeOfWisdomRules.TreeFoodX, TreeOfWisdomRules.TreeFoodY),
            AutoAdvance = false,
        };
        _world.AddChild(player);
        player.ConfigureFrameRange(_defFood, "TreeFoodTool", 0, Math.Max(0, _defFood.TimelineFrames - 1), loop: false, speed: 1f);
        player.QueueRedraw();
        _toolPlayer = player;
    }

    private void RemoveToolPlayer()
    {
        if (_toolPlayer == null) return;
        var player = _toolPlayer;
        _toolPlayer = null;
        if (IsInstanceValid(player)) { player.GetParent()?.RemoveChild(player); player.QueueFree(); }
    }

    // ============================================================ exits (K06)
    /// <summary>Challenge::TreeOfWisdomLeave (Challenge.cpp:5630-5641): every pending zen tool
    /// grows the tree, then GridItemDie. Idempotent.</summary>
    public void TreeOfWisdomLeave()
    {
        if (_runtime == null) return;
        var grew = _runtime.Leave();
        if (grew)
        {
            OnTreeGrew();
            GD.Print($"TOW leave pending tool -> grow height={_runtime.Height} state={_runtime.State}");
        }
        if (_toolPlayer != null) RemoveToolPlayer();
        _leaveHandled = true;
    }

    /// <summary>TreeOfWisdomNextGarden: Leave -> KillBoard -> PreNewGame(ZEN, false) (Challenge.cpp:5644-5649).</summary>
    public void NextGarden()
    {
        if (_leaving) return;
        _leaving = true;
        TreeOfWisdomLeave();
        SaveProfile();
        LastRoute = "zen";
        GD.Print($"TOW next_garden -> zen profile={_profile?.Name} height={_runtime.Height} source=tow fromTree=true");
        ZenGardenRouter.EnterZenGarden(_profile?.Name, tutorial: false, source: "tow", fromTreeOfWisdom: true);
    }

    /// <summary>Main Menu button: Board::MouseDown -> DoBackToMain; Board::DisposeBoard calls
    /// TreeOfWisdomLeave first (Board.cpp:247-248).</summary>
    public void BackToMainMenu()
    {
        if (_leaving) return;
        _leaving = true;
        TreeOfWisdomLeave();
        SaveProfile();
        LastRoute = "main";
        GD.Print($"TOW menu -> main profile={_profile?.Name} height={_runtime.Height}");
        ZenGardenRouter.ReturnToMainMenu(_profile?.Name);
    }

    /// <summary>Challenge::TreeOfWisdomOpenStore (Challenge.cpp:5652-5660): Leave, ShowStoreScreen,
    /// back label STORE_BACK_TO_GAME, mPage = STORE_PAGE_ZEN2, wait, then resume ZEN music.</summary>
    public void OpenStore()
    {
        if (_storeOpen || _leaving) return;
        TreeOfWisdomLeave();
        _storeOpen = true;
        _cursorFood = false;
        _mouseOnTree = false;
        ApplyHoverOverlays();
        var overlay = new StoreScreenOverlay
        {
            Name = "TowStoreOverlay",
            Assets = _assets,
            Localization = _assets.Localization,
            Profile = _profile,
            OpenedFromZen = true,
            OpenedFromChooser = false,
            InitialPageId = "ZEN2",
            IntroDialogue = false,
        };
        _store = overlay;
        overlay.Closed = OnStoreClosed;
        AddChild(overlay);
        GD.Print($"TOW store open page=ZEN2 back=STORE_BACK_TO_GAME profile={_profile.Name} foodRaw={GetTreeFoodRaw()}");
    }

    private void OnStoreClosed()
    {
        var overlay = _store;
        _store = null;
        _storeOpen = false;
        var goTree = overlay?.GoToTreeNow ?? false;
        GD.Print($"TOW store closed stay=tow goToTreeNow={goTree} height={_runtime.Height} foodRaw={GetTreeFoodRaw()} page={(overlay != null ? overlay.Page.ToString() : "-")}");
        // TreeOfWisdomOpenStore: mMusic->MakeSureMusicIsPlaying(MUSIC_TUNE_ZEN_GARDEN).
        Director?.PlayMusicWithFadeIn(ZenMusicTrack, 0.0, 0.0f, 0.25f, 0.25f);
        QueueRedrawHudIfChanged();
    }

    private void QueueRedrawHudIfChanged()
    {
        if (_hud == null || _runtime == null) return;
        var h = new HashCode();
        h.Add(_runtime.State);
        h.Add(_runtime.TalkIndex);
        h.Add(_runtime.Height);
        h.Add(_runtime.ToolActive);
        h.Add(_cursorFood);
        h.Add(_hoverChrome);
        h.Add(_mouseOnTree);
        if (_runtime.State == TreeOfWisdomState.JustGrew) h.Add(_runtime.StateCounter);
        h.Add(GetTreeFoodRaw());
        var sig = h.ToHashCode();
        if (sig == _hudSignature) return;
        _hudSignature = sig;
        _hud.QueueRedraw();
    }

    /// <summary>Nested immediate-draw layer (same pattern as StoreBackdropLayer).</summary>
    private sealed partial class TreeOfWisdomDrawLayer : Control
    {
        public Action<CanvasItem>? OnDraw;
        public override void _Draw() { OnDraw?.Invoke(this); }
    }
}