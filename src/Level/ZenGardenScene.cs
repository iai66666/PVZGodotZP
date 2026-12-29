using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.8 independent Zen Garden scene.  Content space is the original 800x600 board; the
/// scene root is attached with WidescreenLayout.AttachContentRoot(allowOverflow:true) and
/// the 16:9 side wings are drawn from ZenGardenScene.Wide.cs.  No LevelRuntime/Board waves,
/// seed bank or zombies exist here: the only state owner is UserProfile.ZenGarden (via the
/// pure Core/ZenGarden rules), the session fields below are the original board-level runtime.
/// </summary>
public partial class ZenGardenScene : Control
{
    public const string ScenePath = "res://src/Scenes/ZenGardenScene.tscn";
    private const float RefWidth = 800f;
    private const float RefHeight = 600f;

    // 1051 Board.cpp Zen HUD geometry (content coordinates).
    public static readonly Rect2 MenuButtonRect = new(628f, -10f, 163f, 46f);
    public static readonly Rect2 StoreButtonRect = new(678f, 33f, 109f, 40f);
    public const float ToolSlotWidth = 70f;
    public const float ToolSlotHeight = 87f;
    public const float NextGardenX = 564f;

    // ---- infrastructure
    private StartupAssets _assets = null!;
    private StartupLocalization? _loc;
    private ZenStrings _strings = null!;
    private UserProfile _profile = null!;
    private IZenClock _clock = ZenSystemClock.Instance;
    private Mt19937 _rng = new(0x5A17C0DEu);
    private ActorCatalog? _actorCatalog;

    internal MenuFont? FontCharges { get; private set; }
    /// <summary>Font for the [ZEN_GARDEN] level title drawn at (780,595). EN keeps the original
    /// FONT_HOUSEOFTERROR16; CN uses cn19 because HouseofTerror16 has no CJK glyphs.</summary>
    internal MenuFont? FontLevelTitle { get; private set; }
    internal MenuFont? FontAdvice { get; private set; }
    internal MenuFont? FontDialogTitle { get; private set; }
    internal MenuFont? FontDialogBody { get; private set; }
    internal MenuFont? FontDialogButton { get; private set; }
    internal MenuFont? FontTiny { get; private set; }
    internal MenuFont? FontMoney { get; private set; }
    internal bool IsChinese => _loc?.IsChinese == true;

    private ZenSceneLayer _backdropLayer = null!;
    private ZenSceneLayer _overlayLayer = null!;
    private ZenSceneLayer _bottomHudLayer = null!;
    private ZenSceneLayer _hudLayer = null!;
    private ZenSceneLayer _topHudLayer = null!;
    private ZenSceneLayer _dialogLayer = null!;
    private ZenSceneLayer _plantOverlayLayer = null!;
    private ZenSceneLayer _shadowLayer = null!;
    private Node2D _entityLayer = null!;

    private bool _started;
    private bool _assetsFailed;
    private string _failureText = string.Empty;

    // ---- session/world state (never saved)
    private GardenKind _garden = GardenKind.Main;
    private bool _tutorialMode;
    private ZenTutorialState _tutorialState = ZenTutorialState.Off;
    private int _stateCounter = 3000;
    private bool _zenFading;
    private bool _storeOpen;
    private bool _sellDialogOpen;
    private int _sellIndex = -1;
    private string _sellDaveText = string.Empty;
    private int _coinsCollected;
    internal string ProbeSellDaveText => _sellDaveText;
    internal int ProbeCoinsCollected => _coinsCollected;
    private bool _exitRequested;
    private int _restoreZenMusicFrames;
    private double _tickAccumulator;
    private int _sessionTick;
    private bool _adviceTicksRunning;

    private string _adviceKey = string.Empty;
    private int _adviceTicksLeft;
    private bool _tutorialArrowWatering;
    private int _coinBankFadeCount;

    // pointer / cursor
    private Vector2 _pointer = new(-1f, -1f);
    private bool _pointerInside;
    private ZenTool? _cursorTool;
    private int _gloveIndex = -1;
    private bool _cartCursorFromGlove;
    private readonly HashSet<int> _highlightedPlants = new();

    // debug / probe hooks
    private ZenProbeDriver? _probe;

    private ZenGardenState? State => _profile?.ZenGarden;
    private List<ZenPottedPlant>? Plants => _profile?.ZenGarden?.Plants;
    public UserProfile? Profile => _profile;
    public GardenKind CurrentGarden => _garden;
    public bool IsStoreOpen => _storeOpen;
    public bool IsSellDialogOpen => _sellDialogOpen;
    public ZenTutorialState TutorialState => _tutorialState;
    public bool TutorialMode => _tutorialMode;
    public int ChallengeStateCounter => _stateCounter;
    public bool IsZenFading => _zenFading;
    public ZenTool? CursorTool => _cursorTool;
    public bool IsReadyScene => _started && !_assetsFailed;
    public PtSnapshot ProbeSnapshot() => new(_garden, Plants?.Count ?? -1, _stateCounter, _zenFading,
        _cursorTool.HasValue ? (int)_cursorTool.Value : -1, _storeOpen, _sellDialogOpen, (int)_tutorialState,
        _daveMessageIndex >= 0, _daveMessageIndex, _coins.Count, WsOffsetX, _adviceKey, _tutorialArrowWatering);

    public readonly record struct PtSnapshot(
        GardenKind Garden, int Plants, int Counter, bool Fading, int Cursor, bool StoreOpen,
        bool SellDialog, int Tutorial, bool DaveSpeaking, int DaveIndex, int Coins, float OffsetX,
        string AdviceKey, bool Arrow);

    public override void _Ready()
    {
        Name = "ZenGardenScene";
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        AddToGroup(PerformancePreferences.SimulationGroup);
        MenuSettings.EnsureLoaded();
        if (WidescreenLayout.WindowSizeArg is { } windowSize)
            DisplayServer.WindowSetSize(windowSize);
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);

        ParseCommandLine();
        var request = ZenGardenRouter.ConsumePendingZen();
        _probe = ZenProbeDriver.TryCreate(this, request);
        var profileName = request?.ProfileName ?? _argProfileName;
        _tutorialMode = request?.Tutorial ?? _argTutorial;
        _profile = ResolveProfile(profileName);
        if (_profile == null)
        {
            Fail("No user profile available for Zen Garden.");
            return;
        }
        _clock = _probe?.Clock ?? ZenSystemClock.Instance;
        var seed = _probe?.RngSeed ?? unchecked(0x5A17C0DEu ^ (uint)(_profile.Id * 0x9E3779B9u));
        _rng = new Mt19937(seed);

        _assets = new StartupAssets();
        if (!_assets.Validate())
        {
            Fail("startup_slice validation failed: " + string.Join(" | ", _assets.Errors));
            return;
        }
        _assets.LoadLocalization(_profile.Language);
        _loc = _assets.Localization;
        _strings = ZenStrings.Load(_assets, _loc);
        LoadFonts();
        _actorCatalog = ActorCatalog.LoadEmbedded();
        // IMAGE_REANIM_POT_TOP_DARK (ZenGarden.cpp UpdatePlantEffectState SetImageOverride):
        // the dark pot-top art is not referenced by Pot.reanim; register the original texture
        // symbol so SetTrackImageOverride("Pot_top", "IMAGE_REANIM_POT_TOP_DARK") can draw it.
        var potDefinition = _assets.Reanim("Pot");
        if (potDefinition != null && _assets.ReanimLibrary != null)
            _assets.ReanimLibrary.RegisterImageAlias(potDefinition, "IMAGE_REANIM_POT_TOP_DARK", "reanim/Pot_top_dark.png");

        // 1051 render-layer order (Board.cpp RenderLayer values): backdrop -> additive
        // wave/overlay -> bottom HUD (toolbar, next-garden, menu/store) -> plant shadows
        // -> plants/coins/particles -> plant-need overlays -> coin bank -> speech bubble
        // -> Crazy Dave -> advice/cursor/tooltip -> above-UI ZEN_TOOL animations/dialog.
        // In particular the toolbar belongs BELOW plants and Dave belongs ABOVE the bubble.
        _backdropLayer = new ZenSceneLayer { Name = "ZenBackdrop", ZIndex = -100, DrawAction = DrawBackdropLayer };
        AddChild(_backdropLayer);
        _overlayLayer = new ZenSceneLayer
        {
            Name = "ZenGreenhouseOverlay", ZIndex = -90, DrawAction = DrawOverlayLayer,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        AddChild(_overlayLayer);
        _bottomHudLayer = new ZenSceneLayer { Name = "ZenBottomHud", ZIndex = -80, DrawAction = DrawBottomHudLayer };
        AddChild(_bottomHudLayer);
        _shadowLayer = new ZenSceneLayer { Name = "ZenPlantShadows", ZIndex = -50, DrawAction = DrawPlantShadows };
        AddChild(_shadowLayer);
        _entityLayer = new Node2D { Name = "ZenEntities", ZIndex = 0 };
        AddChild(_entityLayer);
        _plantOverlayLayer = new ZenSceneLayer { Name = "ZenPlantOverlays", ZIndex = 550, DrawAction = DrawPlantOverlayLayer };
        AddChild(_plantOverlayLayer);
        _hudLayer = new ZenSceneLayer { Name = "ZenHud", ZIndex = 2000, DrawAction = DrawHudLayer };
        AddChild(_hudLayer);
        _topHudLayer = new ZenSceneLayer { Name = "ZenTopHud", ZIndex = 2200, DrawAction = DrawTopHudLayer };
        AddChild(_topHudLayer);
        _dialogLayer = new ZenSceneLayer { Name = "ZenDialog", ZIndex = 2600, DrawAction = DrawDialogLayer };
        AddChild(_dialogLayer);

        _started = true;
        PlayZenMusic();
        InitLevel(GardenKind.Main);
        if (_tutorialMode)
            BeginTutorial();
        // 16:9/4:3 setting changes: the root binder tracks window changes; force a redraw here.
        GetViewport().SizeChanged += OnViewportSizeChanged;
        GD.Print($"ZEN scene ready profile={_profile.Name} level={_profile.Level} finished={_profile.AdventureFinished} " +
                 $"tutorial={_tutorialMode} plants={Plants?.Count ?? 0} visible={WidescreenLayout.VisibleSize(this)} " +
                 $"offset={WsOffsetX:0.###} wide={WidescreenArt.IsActive(this)}");
        _probe?.OnReady(this);
    }

    private string? _argProfileName;
    private bool _argTutorial;

    private void ParseCommandLine()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal)) continue;
            var text = raw[2..];
            var eq = text.IndexOf('=');
            var key = (eq >= 0 ? text[..eq] : text).ToLowerInvariant();
            var value = eq >= 0 ? text[(eq + 1)..] : "true";
            switch (key)
            {
                case "zen-profile": _argProfileName = value; break;
                case "zen-tutorial": _argTutorial = value is not ("false" or "0" or "off" or "no"); break;
            }
        }
    }

    private void LoadFonts()
    {
        // Zen tool charge counts use FONT_HOUSEOFTERROR16. The slice's HouseofTerror16 page is
        // the outline silhouette only; the original _HouseofTerror16 fill page is provided as
        // HouseofTerror16_fill_page.png (same white-mask pairing the store screen uses).
        MenuFont? whiteHouse = null;
        try
        {
            var rootPath = _assets.RootPath;
            var fntPath = System.IO.Path.Combine(rootPath, "fonts", "HouseofTerror16.fnt");
            var fillPath = System.IO.Path.Combine(rootPath, "fonts", "HouseofTerror16_fill_page.png");
            if (System.IO.File.Exists(fntPath) && System.IO.File.Exists(fillPath))
            {
                var menuAssets = new MenuAssets(rootPath);
                whiteHouse = MenuFont.Load(fntPath, menuAssets,
                    c => new Color(1f, 1f, 1f, Math.Max(c.R, Math.Max(c.G, c.B))), fillPath);
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning("ZEN HouseofTerror16 charge font load failed: " + ex.Message);
        }
        FontCharges = whiteHouse ?? _assets.Font("HouseofTerror16") ?? _loc?.SmallFont;
        // v1.0.24 i18n: Board::DrawLevel [ZEN_GARDEN] is FONT_HOUSEOFTERROR16 in EN; that face
        // has no CJK glyphs, so the CN string 禅境花园 was invisible. Keep EN unchanged and
        // use the CN menu-title face (cn19, 19px) for the right-aligned title; charge counts
        // above keep FONT_HOUSEOFTERROR16 in both locales.
        FontLevelTitle = IsChinese
            ? _assets.Font("cn19") ?? _loc?.Font ?? FontCharges
            : FontCharges;
        FontTiny = _loc?.SmallFont ?? FontCharges;
        // MessageWidget::GetFont = FONT_HOUSEOFTERROR28. CN V2's MessageWidget draws
        // font3 (cn36) at 7/9 with the gdi42 cell advance; cn24b was a synthetic face,
        // not the original advice face (same correction LevelScene uses).
        FontAdvice = IsChinese
            ? _assets.Font("cn36") ?? _loc?.HintFont ?? _assets.Font("HouseofTerror28")
            : _assets.Font("HouseofTerror28") ?? _loc?.HintFont;
        FontDialogTitle = IsChinese ? _assets.Font("cn19") ?? _loc?.Font : _assets.Font("DwarvenTodcraft24");
        FontDialogBody = IsChinese ? _assets.Font("cn15") ?? _loc?.Font : _assets.Font("DwarvenTodcraft15");
        FontDialogButton = IsChinese ? _assets.Font("cn19") ?? _loc?.Font : _assets.Font("DwarvenTodcraft18GreenInset");
        // Board::DrawUICoinBank: FONT_CONTINUUMBOLD14 money readout.
        FontMoney = _assets.Font("ContinuumBold14");
    }

    private void OnViewportSizeChanged() => RefreshLayers();

    private static UserProfile? ResolveProfile(string? name)
    {
        try
        {
            var current = UserProfileStore.GetCurrentProfile();
            if (!string.IsNullOrWhiteSpace(name) &&
                (current == null || !string.Equals(current.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                var switched = UserProfileStore.SwitchProfile(name);
                if (switched != null) return switched;
            }
            return current ?? UserProfileStore.LoadOrCreate();
        }
        catch (Exception exception)
        {
            GD.PushWarning($"ZEN profile load failed: {exception.Message}");
            return null;
        }
    }

    private void Fail(string message)
    {
        _assetsFailed = true;
        _failureText = message;
        GD.PrintErr("ZEN scene failed: " + message);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_assetsFailed) return;
        DrawRect(new Rect2(0, 0, RefWidth, RefHeight), Colors.Black);
        DrawString(ThemeDB.FallbackFont, new Vector2(24, 48), "Zen Garden failed to start", HorizontalAlignment.Left, -1, 20, Colors.White);
        var y = 84f;
        foreach (var part in _failureText.Split('|'))
        {
            DrawString(ThemeDB.FallbackFont, new Vector2(24, y), part.Trim(), HorizontalAlignment.Left, 752, 12,
                new Color(1f, 0.6f, 0.6f));
            y += 20f;
            if (y > 570f) break;
        }
    }

    // ------------------------------------------------------------------ level lifecycle

    private void PlayZenMusic()
    {
        try
        {
            StartupTransition.Instance?.StopMenuMusic();
            var director = AudioDirector.Instance;
            if (director == null)
                return;
            var stream = _assets.Sound("bgm/zen_garden.ogg");
            if (stream == null)
                return;
            if (stream is AudioStreamOggVorbis ogg)
                ogg.Loop = true;
            // AudioDirector.PlayMusic(track, ...) resolves the track's stream from its asset
            // roots; passing the already loaded stream is deterministic and avoids a lookup.
            director.PlayMusicStreamWithFadeIn(stream, "zen_garden", 0.0, 0f, 0.2f, 0.2f);
            GD.Print("ZEN music start track=zen_garden");
        }
        catch (Exception exception)
        {
            GD.PushWarning("ZEN music start failed: " + exception.Message);
        }
    }

    /// <summary>ZenGarden::ZenGardenInitLevel: place the current garden's stored plants,
    /// reset the fade counter to 3000, add Stinky and start the original music.</summary>
    internal void InitLevel(GardenKind kind)
    {
        _garden = kind;
        _stateCounter = 3000;
        _zenFading = false;
        RebuildViews();
        AddStinky();
        RefreshLayers();
        GD.Print($"ZEN init level garden={kind} placed={_views.Count} plants={Plants?.Count ?? 0} " +
                 $"stateCounter={_stateCounter} stinky={(HasStinky() ? $"{_stinky.PosX:0},{_stinky.PosY:0}" : "none")}");
    }

    /// <summary>Full garden change (ZenGarden::GotoNextGarden): LeaveGarden first, clear all
    /// transient things, then rebuild the newly selected garden from the profile.</summary>
    private void SwitchGarden(GardenKind kind)
    {
        LeaveGarden();
        ClearAdvice();
        _garden = kind;
        RebuildViews();
        _stateCounter = 3000;
        _zenFading = false;
        _cursorTool = null;
        _gloveIndex = -1;
        ClearEntities();
        AddStinky();
        RefreshLayers();
        GD.Print($"ZEN switch garden={kind} placed={_views.Count} plants={Plants?.Count ?? 0}");
    }

    internal void ClearAdvice()
    {
        _adviceKey = string.Empty;
        _adviceTicksLeft = 0;
        _adviceTicksRunning = false;
    }

    internal void ShowAdvice(string key, bool tall = false, int ticks = 1500)
    {
        if (string.IsNullOrEmpty(key)) return;
        _adviceKey = key;
        _adviceTicksLeft = Math.Max(0, ticks);
        _adviceTicksRunning = ticks > 0; // ticks==0: stays until replaced/cleared
        _adviceTall = tall;
        _adviceBandStyle = AdviceStyleForKey(key);
    }

    private bool _adviceTall;

    /// <summary>ZenGarden::LeaveGarden: finish pending ZEN_TOOL grid items through the normal
    /// tool effect path, store Stinky's position, score collecting coins and remove the rest.</summary>
    internal void LeaveGarden()
    {
        if (_toolItems.Count > 0)
        {
            var items = _toolItems.ToArray();
            _toolItems.Clear();
            foreach (var item in items)
            {
                item.Destroy();
                ApplyFeedingTool(item.PosX, item.PosY, item.Tool, item.GoldWatering);
            }
        }
        if (_stinky != null)
        {
            var state = State;
            if (state != null && _garden == GardenKind.Main)
            {
                state.StinkyPosX = Mathf.RoundToInt(_stinky.PosX);
                state.StinkyPosY = Mathf.RoundToInt(_stinky.PosY);
            }
            DestroyStinky();
        }
        foreach (var coin in _coins.ToArray())
        {
            if (coin.Collected) ScoreCoin(coin, fromLeave: true);
            coin.Destroy();
        }
        _coins.Clear();
        // C14 / B09 / B12 / G14: no conditional. Stinky coordinates (written above), pending
        // collected coin values (ScoreCoin fromLeave) and every other LeaveGarden mutation must
        // be on disk before SwitchGarden / Menu / TOW even if the caller never saves again.
        Persist();
    }

    // ------------------------------------------------------------------ persistence

    internal void Persist()
    {
        if (_profile == null) return;
        try
        {
            UserProfileStore.Save(_profile);
        }
        catch (Exception exception)
        {
            GD.PushWarning("ZEN save failed: " + exception.Message);
        }
    }

    private string _lastSfx = string.Empty;
    private int _sfxCount;
    private readonly List<string> _sfxHistory = new();
    internal string ProbeLastSfx => _lastSfx;
    internal int ProbeSfxCount => _sfxCount;
    internal int ProbeSfxHistoryCount => _sfxHistory.Count;
    internal bool ProbeSfxHistoryContainsFrom(int from, string file)
    {
        for (var i = Math.Max(0, from); i < _sfxHistory.Count; i++)
            if (string.Equals(_sfxHistory[i], file, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    internal void PlaySfx(string file, float volumeDb = 0f)
    {
        if (_assets == null || string.IsNullOrEmpty(file)) return;
        _lastSfx = file;
        _sfxCount++;
        _sfxHistory.Add(file);
        if (!_assets.HasFile("sounds/" + file)) { RecordZenSample(file, volumeDb, false); return; }
        var stream = _assets.Sound(file);
        if (stream == null) { RecordZenSample(file, volumeDb, false); return; }
        if (AudioDirector.Instance != null)
            AudioDirector.Instance.PlaySfx(stream, volumeDb);
        else
        {
            var player = new AudioStreamPlayer { Stream = stream, Bus = new StringName("Sfx") };
            AddChild(player);
            player.Finished += player.QueueFree;
            player.Play();
        }
        RecordZenSample(file, volumeDb, true);
    }

    // ------------------------------------------------------------------ main loop

    public override void _Process(double delta)
    {
        if (_assetsFailed)
        {
            QueueRedraw();
            return;
        }
        if (!_started) return;
        UpdatePointerFromMouse();
        _tickAccumulator += delta;
        var steps = 0;
        while (_tickAccumulator >= 0.01 && steps < 8)
        {
            _tickAccumulator -= 0.01;
            Tick100();
            steps++;
        }
        if (steps >= 8) _tickAccumulator = 0;
        if (_restoreZenMusicFrames > 0)
        {
            // The store's last update re-asserts crazy_dave (its _Process may still run in the
            // frame after Closed). Restore Zen music once the store node has actually left the
            // tree (source MakeSureMusicIsPlaying after WaitForResult).
            _restoreZenMusicFrames--;
            if (_restoreZenMusicFrames == 0) PlayZenMusic();
        }
        UpdateStageVisuals();
        UpdateHover();
        RefreshLayers();
        _probe?.Tick(this, delta);
    }

    private void UpdatePointerFromMouse()
    {
        if (_probe?.HasPointerOverride == true) return;
        var inside = GetViewport().GetVisibleRect().HasPoint(GetViewport().GetMousePosition());
        var local = GetLocalMousePosition();
        _pointer = local;
        _pointerInside = inside || WsSpan().HasPoint(local);
    }

    /// <summary>One 100 Hz board tick: ZenGardenUpdate order then the original per-view work.</summary>
    internal void Tick100()
    {
        _sessionTick++;
        _adviceTicksLeft = Math.Max(0, _adviceTicksLeft - 1);
        if (_adviceTicksLeft == 0 && _adviceKey.Length > 0 && _adviceTicksRunning)
        {
            _adviceKey = string.Empty;
            _adviceTicksRunning = false;
        }
        // 1051 ZenGarden::ZenGardenUpdate only returns for DIALOG_STORE; the ZEN_SELL
        // dialog is modal for input only and does NOT freeze plant/coin/Stinky/counter updates.
        if (_storeOpen || HasStoreOverlay)
            return;
        if (_daveMessageIndex >= 0)
        {
            // Crazy Dave talks in ticks; no automatic advance (the original Advances on click).
        }

        // --- ZenGardenUpdate: challenge state / fade counter
        if (_cursorTool != null)
        {
            _zenFading = false;
            _stateCounter = 3000;
        }
        else if (_tutorialState == ZenTutorialState.Off)
        {
            if (_stateCounter > 0) _stateCounter--;
            if (!_zenFading && _stateCounter == 0)
            {
                _zenFading = true;
                _stateCounter = 50;
            }
        }

        // Board::Update decrements mCoinBankFadeCount every tick while it is non-zero.
        if (_coinBankFadeCount > 0) _coinBankFadeCount--;

        // --- UpdatePlantNeeds (all stored plants, across all gardens)
        var state = State;
        if (state != null)
        {
            var updated = ZenGardenRules.UpdatePlantNeeds(state, _clock, _rng);
            if (updated > 0) Persist();
        }

        // --- PottedPlantUpdate for every placed plant (only the current garden is placed)
        TickPlantViews();
        TickHappyFx();
        TickOneShotFx();

        // --- GridItems: ZEN_TOOL then STINKY (source iteration order)
        TickToolItem();
        TickStinky();

        // --- tutorial transition: KEEP_WATERING -> VISIT_STORE as soon as a fertilizer need exists
        if (_tutorialMode && _tutorialState == ZenTutorialState.KeepWatering &&
            ZenGardenRules.CountPlantsNeedingFertilizer(State, _clock) > 0)
        {
            ShowAdvice("ADVICE_ZEN_GARDEN_VISIT_STORE", tall: true, ticks: 1500); // HINT_TALL_LONG
            _tutorialState = ZenTutorialState.VisitStore;
            GD.Print("ZEN tutorial state=25 VISIT_STORE store enabled");
        }

        // --- coins
        TickCoins();
    }

    // ------------------------------------------------------------------ exit

    public override void _ExitTree()
    {
        if (GetViewport() != null)
            GetViewport().SizeChanged -= OnViewportSizeChanged;
        if (_started && !_assetsFailed && _profile != null)
        {
            try
            {
                LeaveGarden();
            }
            catch (Exception exception)
            {
                GD.PushWarning("ZEN exit LeaveGarden failed: " + exception.Message);
            }
        }
        ReleaseZenFoleyBank();
    }

    internal void RequestReturnToMainMenu()
    {
        if (_exitRequested) return;
        _exitRequested = true;
        LeaveGarden();
        ClearAdvice();
        ZenGardenRouter.ReturnToMainMenu(_profile?.Name);
    }

    // ------------------------------------------------------------------ shared helpers

    internal void ResetFade()
    {
        if (_zenFading || _stateCounter != 3000)
        {
            _zenFading = false;
            _stateCounter = 3000;
        }
    }

    internal void RefreshLayers()
    {
        _backdropLayer?.QueueRedraw();
        _overlayLayer?.QueueRedraw();
        _bottomHudLayer?.QueueRedraw();
        _shadowLayer?.QueueRedraw();
        _plantOverlayLayer?.QueueRedraw();
        _hudLayer?.QueueRedraw();
        _topHudLayer?.QueueRedraw();
        _dialogLayer?.QueueRedraw();
    }
}
