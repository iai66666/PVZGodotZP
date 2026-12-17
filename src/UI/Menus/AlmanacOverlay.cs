using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

public enum AlmanacPage
{
    Index = 0,
    Plants = 1,
    Zombies = 2,
}

/// <summary>Full-screen 800x600 draw callback layer used by AlmanacOverlay.</summary>
public partial class AlmanacDrawLayer : Control
{
    public Action<CanvasItem>? DrawAction;

    public override void _Draw() => DrawAction?.Invoke(this);
}

/// <summary>
/// r67-almanac: original Suburban Almanac dialog (PvZ-Portable Lawn/Widget/AlmanacDialog.cpp,
/// 800x600). Three pages with the original backgrounds/cards/buttons/coordinates:
///   Index:   title, live Sunflower + Basic Zombie, View Plants / View Zombies stone buttons.
///   Plants:  49-entry grid (only HasSeedType entries are drawn), live selected plant on its
///            ground, plant card with name / wrapped LawnStrings description / cost / recharge.
///   Zombies: 26 windows (ZombieIsShown -> cached reanim frame or ZombieBlank), hover highlight,
///            live selected zombie clipped inside the card, ZombieHasDescription or
///            [NOT_ENCOUNTERED_YET], Yeti silhouette handling.
/// Rendering is split into three layers so live ReanimPlayer children sit between the static
/// back layer (backgrounds, window 1, plant grid packets, ground) and the front layer
/// (window 2 + hover, card frame, text, buttons).
/// </summary>
public partial class AlmanacOverlay : Control
{
    // Original AlmanacDialog.cpp widget rectangles (800x600).
    public static readonly Rect2 PlantsButtonRect = new(130, 345, 156, 42);
    public static readonly Rect2 ZombiesButtonRect = new(487, 345, 210, 48);
    public static readonly Rect2 CloseButtonRect = new(676, 567, 89, 26);
    public static readonly Rect2 IndexButtonRect = new(32, 567, 164, 26);
    public static readonly Rect2 PlantDescriptionRect = new(485, 309, 258, 230);
    public static readonly Rect2 PlantCostRect = new(485, 520, 134, 50);
    public static readonly Rect2 PlantRechargeRect = new(600, 520, 139, 50);
    public static readonly Rect2 ZombieDescriptionRect = new(484, 377, 258, 170);

    // Original gLawnStringFormats colours (PvzpStringFile.cpp:36-49).
    private static readonly Color TextBlue = new(40f / 255f, 50f / 255f, 90f / 255f, 1f);
    private static readonly Color FlavorBrown = new(143f / 255f, 67f / 255f, 27f / 255f, 1f);
    private static readonly Color NocturnalPurple = new(136f / 255f, 50f / 255f, 170f / 255f, 1f);
    private static readonly Color AquaticBlue = new(11f / 255f, 161f / 255f, 219f / 255f, 1f);
    private static readonly Color StatRed = new(204f / 255f, 36f / 255f, 29f / 255f, 1f);
    private static readonly Color TitleGrey = new(220f / 255f, 220f / 255f, 220f / 255f, 1f);
    private static readonly Color TitleGold = new(213f / 255f, 159f / 255f, 43f / 255f, 1f);
    private static readonly Color TitleGreen = new(0f, 196f / 255f, 0f, 1f);
    private static readonly Color ZombieNameGreen = new(190f / 255f, 255f / 255f, 235f / 255f, 1f);
    private static readonly Color ButtonLabelBlue = new(42f / 255f, 42f / 255f, 90f / 255f, 1f);

    // ---- provided by the owning menu ----
    public StartupAssets Assets = null!;
    public StartupLocalization? Localization;
    public UserProfile Profile = null!;
    public Action<string>? PlayCue;
    public Action? Closed;

    // ---- public state (also read by R67AlmanacProbe) ----
    public AlmanacPage Page { get; private set; } = AlmanacPage.Index;
    public int SelectedSeedIndex { get; private set; }
    public int SelectedZombieType { get; private set; }
    public int HoverSeedIndex { get; private set; } = -1;
    public int HoverZombieType { get; private set; } = -1;
    /// <summary>"", "plant", "zombie", "close", "index", "seed", "zombieEntry".</summary>
    public string HoverButton { get; private set; } = string.Empty;
    public AlmanacCatalog Catalog => _catalog;
    public IReadOnlyList<int> VisibleSeeds => _visibleSeeds;
    public IReadOnlyList<int> VisibleZombies => _visibleZombies;
    public int ThumbnailCount => _thumbClips.Count;
    public int LiveReanimCount => _liveClip?.GetChildCount() ?? 0;
    public int ThumbnailPlayerCount { get; private set; }
    public string CurrentTitle { get; private set; } = string.Empty;
    public string CurrentNameText { get; private set; } = string.Empty;
    public string CurrentDescriptionText { get; private set; } = string.Empty;
    public string CurrentDescriptionRaw { get; private set; } = string.Empty;
    public string CurrentCostText { get; private set; } = string.Empty;
    public string CurrentRechargeText { get; private set; } = string.Empty;
    public bool CurrentDescriptionIsNotEncountered { get; private set; }
    public int CurrentDescriptionLineCount { get; private set; }
    public int LastDrawCount { get; private set; }
    public bool IsChinese => Localization?.IsChinese == true;
    public IReadOnlyList<string> Warnings => _warnings;

    private AlmanacCatalog _catalog = null!;
    private AlmanacStrings _strings = null!;
    private GameData _data = null!;
    private LevelAssets _levelAssets = null!;
    private RuntimeSeedPacketRenderer _packet = null!;
    private MenuAssets? _menuAssets;
    private AlmanacDrawLayer _layerBack = null!;
    private AlmanacDrawLayer _layerFront = null!;
    private Control _liveClip = null!;
    private readonly List<Control> _thumbClips = new();
    private readonly List<int> _visibleSeeds = new();
    private readonly List<int> _visibleZombies = new();
    private readonly Dictionary<int, CardIdentity> _plantIdentities = new();
    private readonly List<string> _warnings = new();
    private readonly HashSet<string> _warnedTextures = new(StringComparer.Ordinal);
    private Vector2 _pointer = new(-1000f, -1000f);
    private bool _closed;
    private bool _ready;

    // ---- textures ----
    private Texture2D? _texIndexBack, _texPlantBack, _texZombieBack, _texPlantCard, _texZombieCard;
    private Texture2D? _texZombieWindow, _texZombieWindow2, _texZombieBlank, _texImitater;
    private Texture2D? _texClose, _texCloseHl, _texIndexButton, _texIndexButtonHl;
    private Texture2D? _texGroundDay, _texGroundNight, _texGroundPool, _texGroundNightPool, _texGroundRoof, _texGroundIce;
    private Texture2D? _texPlantButton, _texPlantButtonGlow, _texSeedPacketFlash;
    private Texture2D? _texStoneLeft, _texStoneMiddle, _texStoneRight;
    private Texture2D? _texStoneDownLeft, _texStoneDownMiddle, _texStoneDownRight;

    // ---- fonts ----
    private MenuFont? _fontIndexTitle, _fontPlantTitle, _fontZombieTitle, _fontPlantName, _fontZombieName;
    private MenuFont? _fontDescription, _fontButtonSmall, _fontPlantButton, _fontZombieButton, _fontZombieButtonHot;
    private MenuFont? _fontPrice;
    private float _plantTitleScale = 1f;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3200;
        MouseDefaultCursorShape = CursorShape.Arrow;

        _catalog = AlmanacCatalog.Embedded;
        _strings = AlmanacStrings.Load(Assets.RootPath, IsChinese);
        _warnings.AddRange(_strings.Warnings);
        _menuAssets = Assets.MenuLayer;
        _data = GameDataLoader.LoadEmbedded();
        _levelAssets = new LevelAssets(Assets.RootPath);
        _packet = new RuntimeSeedPacketRenderer(_levelAssets, _data);

        LoadArt();
        LoadFonts();
        BuildLayers();
        BuildPlantIdentities();

        SelectedSeedIndex = 0;
        SelectedZombieType = _catalog.IndexZombieType;
        _ready = true;
        Page = AlmanacPage.Index;
        EnterPage();
        foreach (var warning in _warnings)
            GD.PushWarning("ALMANAC warning: " + warning);
        GD.Print($"ALMANAC open page=index zh={IsChinese} plants={_catalog.Plants.Count} zombies={_catalog.Zombies.Count} " +
                 $"visibleSeeds={_visibleSeeds.Count} visibleZombies={_visibleZombies.Count} strings={_strings.Count}");
    }

    // ------------------------------------------------------------------ assets

    private Texture2D? Image(string name)
    {
        var localized = IsChinese ? Localization?.Texture("images/" + name) : null;
        var texture = localized ?? _menuAssets?.Texture("images/" + name);
        if (texture == null && _warnedTextures.Add(name))
            _warnings.Add("missing almanac image: images/" + name);
        return texture;
    }

    private void LoadArt()
    {
        _texIndexBack = Image("Almanac_IndexBack.jpg");
        _texPlantBack = Image("Almanac_PlantBack.jpg");
        _texZombieBack = Image("Almanac_ZombieBack.jpg");
        _texPlantCard = Image("Almanac_PlantCard.png");
        _texZombieCard = Image("Almanac_ZombieCard.png");
        _texZombieWindow = Image("Almanac_ZombieWindow.png");
        _texZombieWindow2 = Image("Almanac_ZombieWindow2.png");
        _texZombieBlank = Image("Almanac_ZombieBlank.png");
        _texImitater = Image("Almanac_Imitater.png");
        _texClose = Image("Almanac_CloseButton.png");
        _texCloseHl = Image("Almanac_CloseButtonHighlight.png");
        _texIndexButton = Image("Almanac_IndexButton.png");
        _texIndexButtonHl = Image("Almanac_IndexButtonHighlight.png");
        _texGroundDay = Image("Almanac_GroundDay.jpg");
        _texGroundNight = Image("Almanac_GroundNight.jpg");
        _texGroundPool = Image("Almanac_GroundPool.jpg");
        _texGroundNightPool = Image("Almanac_GroundNightPool.jpg");
        _texGroundRoof = Image("Almanac_GroundRoof.jpg");
        _texGroundIce = Image("Almanac_GroundIce.jpg");
        _texPlantButton = Image("SeedChooser_Button.png");
        _texPlantButtonGlow = Image("SeedChooser_Button_Glow.png");
        _texSeedPacketFlash = Image("SeedPacketFlash.png");
        _texStoneLeft = Image("button_left.png");
        _texStoneMiddle = Image("button_middle.png");
        _texStoneRight = Image("button_right.png");
        _texStoneDownLeft = Image("button_down_left.png");
        _texStoneDownMiddle = Image("button_down_middle.png");
        _texStoneDownRight = Image("button_down_right.png");
    }

    private MenuFont? Font(string english, string chinese) =>
        IsChinese ? Assets.Font(chinese) : Assets.Font(english);

    private void LoadFonts()
    {
        _fontIndexTitle = Font("HouseofTerror28", "cn24b") ?? Localization?.BigFont ?? Localization?.Font;
        // The AssetForge HouseofTerror20 page is pure-black alpha ink (RGB 0,0,0), so tinting
        // cannot reproduce the original gold fill + dark outline. The 28px page carries both
        // layers, so EN draws it at 20/28 scale: same original title metrics (font20 width 261
        // for 'Suburban Almanac - Plants'), original gold colour (213,159,43), baseline 48.
        if (IsChinese)
        {
            _fontPlantTitle = Font("HouseofTerror20", "cn19") ?? Localization?.Font;
            _plantTitleScale = 1f;
        }
        else
        {
            _fontPlantTitle = Assets.Font("HouseofTerror28") ?? Assets.Font("HouseofTerror20");
            _plantTitleScale = 20f / 28f;
        }
        _fontZombieTitle = Font("DwarvenTodcraft24", "cn24b") ?? Localization?.Font;
        _fontPlantName = Font("DwarvenTodcraft18Yellow", "cn19") ?? Localization?.Font;
        _fontZombieName = Font("DwarvenTodcraft18GreenInset", "cn19") ?? Localization?.Font;
        _fontDescription = Font("BrianneTod12", "cn12") ?? Localization?.SmallFont;
        _fontButtonSmall = Font("BrianneTod12", "cn12b") ?? Localization?.SmallFont;
        _fontPlantButton = Font("DwarvenTodcraft18Yellow", "cn15") ?? Localization?.OptionsFont;
        _fontZombieButton = Font("DwarvenTodcraft18GreenInset", "cn15") ?? Localization?.OptionsFont;
        _fontZombieButtonHot = Font("DwarvenTodcraft18BrightGreenInset", "cn15") ?? _fontZombieButton;
        _fontPrice = Assets.Font("Pico129");
    }

    private void BuildLayers()
    {
        _layerBack = new AlmanacDrawLayer
        {
            Name = "AlmanacBack", Position = Vector2.Zero, Size = new Vector2(800f, 600f),
            MouseFilter = MouseFilterEnum.Ignore, DrawAction = DrawBack,
        };
        AddChild(_layerBack);
        _liveClip = new Control
        {
            Name = "AlmanacLive", Position = Vector2.Zero, Size = new Vector2(800f, 600f),
            MouseFilter = MouseFilterEnum.Ignore, ClipContents = false,
        };
        AddChild(_liveClip);
        _layerFront = new AlmanacDrawLayer
        {
            Name = "AlmanacFront", Position = Vector2.Zero, Size = new Vector2(800f, 600f),
            MouseFilter = MouseFilterEnum.Ignore, DrawAction = DrawFront,
        };
        AddChild(_layerFront);
    }

    /// <summary>
    /// Synthetic Reanim cards for the plant grid: original DrawSeedPacket -> cached plant frame
    /// (body + extra head layers + cache transform/tint) inside the original 50x70 packet with
    /// Pico129 price. Uses RuntimeSeedPacketRenderer unchanged for the packet composition.
    /// </summary>
    private void BuildPlantIdentities()
    {
        foreach (var plant in _catalog.Plants)
        {
            _plantIdentities[plant.SeedIndex] = new CardIdentity
            {
                Id = "ALMANAC_" + plant.Id,
                DisplayNameKey = plant.NameKey,
                FallbackName = plant.Id,
                IsPlant = true,
                SeedIndex = plant.SeedIndex,
                Cost = plant.Cost,
                ShowPrice = true,
                RechargeTicks = plant.RechargeTicks,
                ArtKind = CardArtKind.Reanim,
                Reanim = plant.Reanim,
                Animation = plant.CacheAnim,
                AnimTime = plant.CacheAnimTime,
                ExtraAnimations = plant.ExtraAnims,
                HiddenAnimTracks = plant.CacheHiddenTracks,
                ArtTint = CardTint.White,
                ActorArtScaleX = plant.CardScaleX,
                ActorArtScaleY = plant.CardScaleY,
                ActorArtOffsetX = plant.CardOffsetX,
                ActorArtOffsetY = plant.CardOffsetY,
                ActorArtCacheOriginX = plant.CacheOriginX,
                ActorArtCacheOriginY = plant.CacheOriginY,
                ActorArtCacheScaleX = plant.CacheScaleX,
                ActorArtCacheScaleY = plant.CacheScaleY,
                Source = "r67-almanac",
                Evidence = "almanac.json cached-frame rules",
            };
        }
    }

    public bool TryGetPacketIdentity(int seedIndex, out CardIdentity identity) =>
        _plantIdentities.TryGetValue(seedIndex, out identity!);

    private ReanimDefinition? Definition(string name)
    {
        try
        {
            var definition = _levelAssets.ReanimLibrary?.LoadDefinition(name);
            if (definition == null)
                _warnings.Add("missing reanim definition: " + name);
            return definition;
        }
        catch (Exception exception)
        {
            _warnings.Add($"reanim {name} failed: {exception.Message}");
            return null;
        }
    }

    // ------------------------------------------------------------------ page / selection state

    private void RefreshVisibility()
    {
        _visibleSeeds.Clear();
        _visibleSeeds.AddRange(AlmanacRules.VisibleSeedIndexes(_catalog, Profile.Unlocks, Profile.SeenPlants));
        _visibleZombies.Clear();
        _visibleZombies.AddRange(AlmanacRules.VisibleZombieTypes(_catalog, Profile.Level, Profile.AdventureFinished,
            Profile.SeenZombies));
        if (!_visibleSeeds.Contains(SelectedSeedIndex) && _visibleSeeds.Count > 0)
            SelectedSeedIndex = _visibleSeeds[0];
        if (!_visibleZombies.Contains(SelectedZombieType) && _visibleZombies.Count > 0)
            SelectedZombieType = _visibleZombies.Contains(_catalog.IndexZombieType)
                ? _catalog.IndexZombieType
                : _visibleZombies[0];
    }

    private void EnterPage()
    {
        RefreshVisibility();
        RefreshTextState();
        RebuildLive();
        RebuildThumbnails();
        UpdatePointer(_pointer);
        QueueRedrawAll();
        GD.Print($"ALMANAC page={Page} selectedSeed={SelectedSeedIndex} selectedZombie={SelectedZombieType} " +
                 $"visibleSeeds={_visibleSeeds.Count} visibleZombies={_visibleZombies.Count} " +
                 $"thumbs={_thumbClips.Count} live={LiveReanimCount} title={CurrentTitle}");
    }

    public void RefreshFromProfile()
    {
        if (!_ready) return;
        RefreshVisibility();
        RefreshTextState();
        RebuildLive();
        RebuildThumbnails();
        UpdatePointer(_pointer);
        QueueRedrawAll();
    }

    public void ShowPage(AlmanacPage page)
    {
        if (!_ready) return;
        Page = page;
        EnterPage();
    }

    public void ShowPlant(int seedIndex)
    {
        if (!_ready || _catalog.GetPlant(seedIndex) == null) return;
        SelectedSeedIndex = seedIndex;
        Page = AlmanacPage.Plants;
        EnterPage();
    }

    public void ShowZombie(int typeIndex)
    {
        if (!_ready || _catalog.GetZombie(typeIndex) == null) return;
        SelectedZombieType = typeIndex;
        Page = AlmanacPage.Zombies;
        EnterPage();
    }

    private void SelectSeed(int seedIndex)
    {
        if (seedIndex == SelectedSeedIndex) return;
        SelectedSeedIndex = seedIndex;
        RefreshTextState();
        RebuildLive();
        QueueRedrawAll();
        GD.Print($"ALMANAC select plant seed={seedIndex} id={_catalog.GetPlant(seedIndex)?.Id} name={CurrentNameText}");
    }

    private void SelectZombie(int typeIndex)
    {
        if (typeIndex == SelectedZombieType) return;
        SelectedZombieType = typeIndex;
        RefreshTextState();
        RebuildLive();
        QueueRedrawAll();
        GD.Print($"ALMANAC select zombie type={typeIndex} id={_catalog.GetZombie(typeIndex)?.Id} name={CurrentNameText} described={!CurrentDescriptionIsNotEncountered}");
    }

    public void HandleEscape()
    {
        if (_closed) return;
        if (Page == AlmanacPage.Index)
            Close();
        else
            ShowPage(AlmanacPage.Index);
    }

    public void Close()
    {
        if (_closed) return;
        _closed = true;
        Closed?.Invoke();
        QueueFree();
    }

    // ------------------------------------------------------------------ hit tests

    public Vector2 SeedPosition(AlmanacPlantDef plant) =>
        plant.UseImitaterCell
            ? new Vector2(20f, 23f)
            : new Vector2(plant.SeedIndex % 8 * 52 + 26, plant.SeedIndex / 8 * 78 + 92);

    public Vector2 ZombiePosition(AlmanacZombieDef zombie) =>
        new(zombie.GridCol * 85 + 22, zombie.GridRow * 80 + 86);

    public int SeedHitTest(Vector2 point)
    {
        if (Page != AlmanacPage.Plants) return -1;
        foreach (var seedIndex in _visibleSeeds)
        {
            var plant = _catalog.GetPlant(seedIndex);
            if (plant == null) continue;
            var pos = SeedPosition(plant);
            var rect = plant.UseImitaterCell ? new Rect2(pos, new Vector2(34f, 46f)) : new Rect2(pos, new Vector2(50f, 70f));
            if (rect.HasPoint(point)) return seedIndex;
        }
        return -1;
    }

    public int ZombieHitTest(Vector2 point)
    {
        if (Page != AlmanacPage.Zombies) return -1;
        foreach (var typeIndex in _visibleZombies)
        {
            var zombie = _catalog.GetZombie(typeIndex);
            if (zombie == null) continue;
            if (new Rect2(ZombiePosition(zombie), new Vector2(76f, 76f)).HasPoint(point)) return typeIndex;
        }
        return -1;
    }

    private void UpdatePointer(Vector2 point)
    {
        _pointer = point;
        var hoverSeed = -1;
        var hoverZombie = -1;
        var hoverButton = string.Empty;
        if (Page == AlmanacPage.Index)
        {
            if (PlantsButtonRect.HasPoint(point)) hoverButton = "plant";
            else if (ZombiesButtonRect.HasPoint(point)) hoverButton = "zombie";
            else if (CloseButtonRect.HasPoint(point)) hoverButton = "close";
        }
        else
        {
            if (CloseButtonRect.HasPoint(point)) hoverButton = "close";
            else if (IndexButtonRect.HasPoint(point)) hoverButton = "index";
            else if (Page == AlmanacPage.Plants)
            {
                hoverSeed = SeedHitTest(point);
                if (hoverSeed >= 0) hoverButton = "seed";
            }
            else if (Page == AlmanacPage.Zombies)
            {
                hoverZombie = ZombieHitTest(point);
                if (hoverZombie >= 0) hoverButton = "zombieEntry";
            }
        }
        if (hoverSeed == HoverSeedIndex && hoverZombie == HoverZombieType && hoverButton == HoverButton)
            return;
        HoverSeedIndex = hoverSeed;
        HoverZombieType = hoverZombie;
        HoverButton = hoverButton;
        MouseDefaultCursorShape = hoverButton.Length > 0 ? CursorShape.PointingHand : CursorShape.Arrow;
        QueueRedrawAll();
    }

    private void QueueRedrawAll()
    {
        _layerBack?.QueueRedraw();
        _layerFront?.QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_closed) return;
        if (@event is InputEventMouseMotion motion)
        {
            UpdatePointer(motion.Position);
            AcceptEvent();
            return;
        }
        if (@event is not InputEventMouseButton button || button.ButtonIndex != MouseButton.Left)
            return;
        UpdatePointer(button.Position);
        if (button.Pressed)
            HandleMouseDown(button.Position);
        else
            HandleMouseUp(button.Position);
        AcceptEvent();
    }

    private void HandleMouseDown(Vector2 point)
    {
        // AlmanacDialog::MouseDown: tap for plant/close/index buttons, gravebutton for the stone
        // zombie button; selecting a different entry also plays tap and rebuilds the live view.
        if (Page == AlmanacPage.Index)
        {
            if (PlantsButtonRect.HasPoint(point)) PlayCue?.Invoke("tap");
            else if (ZombiesButtonRect.HasPoint(point)) PlayCue?.Invoke("grave");
            else if (CloseButtonRect.HasPoint(point)) PlayCue?.Invoke("tap");
            return;
        }
        if (CloseButtonRect.HasPoint(point) || IndexButtonRect.HasPoint(point))
            PlayCue?.Invoke("tap");
        if (Page == AlmanacPage.Plants)
        {
            var seedIndex = SeedHitTest(point);
            if (seedIndex >= 0 && seedIndex != SelectedSeedIndex)
            {
                SelectSeed(seedIndex);
                PlayCue?.Invoke("tap");
            }
        }
        else if (Page == AlmanacPage.Zombies)
        {
            var typeIndex = ZombieHitTest(point);
            if (typeIndex >= 0 && typeIndex != SelectedZombieType)
            {
                SelectZombie(typeIndex);
                PlayCue?.Invoke("tap");
            }
        }
    }

    private void HandleMouseUp(Vector2 point)
    {
        // AlmanacDialog::MouseUp switches page / closes when the pointer is over a button.
        if (Page == AlmanacPage.Index)
        {
            if (PlantsButtonRect.HasPoint(point)) ShowPage(AlmanacPage.Plants);
            else if (ZombiesButtonRect.HasPoint(point)) ShowPage(AlmanacPage.Zombies);
            else if (CloseButtonRect.HasPoint(point)) Close();
            return;
        }
        if (CloseButtonRect.HasPoint(point)) Close();
        else if (IndexButtonRect.HasPoint(point)) ShowPage(AlmanacPage.Index);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_closed) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            HandleEscape();
            GetViewport().SetInputAsHandled();
        }
    }

    // ------------------------------------------------------------------ live stage

    private void ClearLive()
    {
        foreach (var child in _liveClip.GetChildren())
        {
            _liveClip.RemoveChild(child);
            child.QueueFree();
        }
    }

    private ReanimPlayer? AddLivePlayer(ReanimDefinition definition, string animation, IEnumerable<string> hidden,
        Vector2 position, bool loop = true, float speed = 1f, bool animate = true)
    {
        var anim = definition.FindAnimation(animation) ?? definition.FindAnimation("anim_idle")
                   ?? definition.FirstAnimation;
        if (anim == null)
        {
            _warnings.Add($"reanim {definition.Name} has no animation '{animation}'");
            return null;
        }
        var player = new ReanimPlayer
        {
            Name = definition.Name + ":" + anim.Name,
            Position = position,
            Scale = Vector2.One,
            AutoAdvance = animate,
        };
        foreach (var track in hidden)
            if (!string.IsNullOrWhiteSpace(track))
                player.HiddenTracks.Add(track);
        _liveClip.AddChild(player);
        player.Configure(definition, anim.Name, loop, speed);
        if (!animate)
        {
            player.SeekFramePosition(0f);
            player.SetProcess(false);
        }
        return player;
    }

    private void AddLivePlant(AlmanacPlantDef plant, Vector2 origin, bool loop = true, float speed = 1f)
    {
        var definition = Definition(plant.Reanim);
        if (definition == null) return;
        var bodyAnimation = definition.FindAnimation("anim_idle") != null ? "anim_idle" : plant.CacheAnim;
        // Live plants do not hide anim_waterline (that is a ReanimatorCache-only rule).
        AddLivePlayer(definition, bodyAnimation, Array.Empty<string>(), origin, loop, speed);
        for (var i = 0; i < plant.ExtraAnims.Count; i++)
            AddLivePlayer(definition, plant.ExtraAnims[i], Array.Empty<string>(), origin, loop, speed);
    }

    private void AddLiveZombie(AlmanacZombieDef zombie, Vector2 origin, bool includeSecondary = true)
    {
        var definition = Definition(zombie.Reanim);
        if (definition == null) return;
        var offset = new Vector2(zombie.LiveDx, zombie.LiveDy);
        if (includeSecondary && zombie.Secondary is { DrawBehind: true } behind)
        {
            var secondary = Definition(behind.Reanim);
            if (secondary != null)
                AddLivePlayer(secondary, behind.LiveAnim, Array.Empty<string>(), origin + offset, loop: false, speed: 0f, animate: false);
        }
        var liveAnim = definition.FindAnimation("anim_idle") != null ? "anim_idle" : zombie.CacheAnim;
        AddLivePlayer(definition, liveAnim, zombie.HiddenTracks, origin + offset);
    }

    private void RebuildLive()
    {
        if (_liveClip == null) return;
        ClearLive();
        var layout = _catalog.Layout;
        switch (Page)
        {
            case AlmanacPage.Index:
            {
                _liveClip.ClipContents = false;
                _liveClip.Position = Vector2.Zero;
                _liveClip.Size = new Vector2(800f, 600f);
                var indexPlant = _catalog.FindPlant(_catalog.IndexPlantId);
                if (indexPlant != null)
                    AddLivePlant(indexPlant, new Vector2(layout.IndexPlantPositionX, layout.IndexPlantPositionY));
                var indexZombie = _catalog.GetZombie(_catalog.IndexZombieType);
                if (indexZombie != null)
                    AddLiveZombie(indexZombie, new Vector2(layout.IndexZombiePositionX, layout.IndexZombiePositionY));
                break;
            }
            case AlmanacPage.Plants:
            {
                _liveClip.ClipContents = false;
                _liveClip.Position = Vector2.Zero;
                _liveClip.Size = new Vector2(800f, 600f);
                var plant = _catalog.GetPlant(SelectedSeedIndex);
                if (plant != null)
                    AddLivePlant(plant, new Vector2(layout.PlantPositionX + plant.LiveOffsetX,
                        layout.PlantPositionY + plant.LiveOffsetY));
                break;
            }
            case AlmanacPage.Zombies:
            {
                // The card covers everything outside its transparent window; clipping the live
                // stage to the card rectangle matches the original SetClipRect + card overlay.
                var card = new Rect2(layout.ZombieCardX, layout.ZombieCardY, 324f, 497f);
                _liveClip.ClipContents = true;
                _liveClip.Position = card.Position;
                _liveClip.Size = card.Size;
                var zombie = _catalog.GetZombie(SelectedZombieType);
                if (zombie != null && !AlmanacRules.ZombieHasSilhouette(zombie, Profile.Level, Profile.AdventureFinished))
                    AddLiveZombie(zombie, new Vector2(layout.ZombiePositionX, layout.ZombiePositionY) - card.Position);
                break;
            }
        }
        _liveClip.Visible = _liveClip.GetChildCount() > 0;
    }

    private void RebuildThumbnails()
    {
        if (_layerBack == null) return;
        foreach (var clip in _thumbClips)
        {
            if (GodotObject.IsInstanceValid(clip))
            {
                _layerBack.RemoveChild(clip);
                clip.QueueFree();
            }
        }
        _thumbClips.Clear();
        ThumbnailPlayerCount = 0;
        if (Page != AlmanacPage.Zombies)
            return;
        foreach (var typeIndex in _visibleZombies)
        {
            var zombie = _catalog.GetZombie(typeIndex);
            if (zombie == null) continue;
            var pos = ZombiePosition(zombie);
            var clip = new Control
            {
                Name = $"ZombieThumb{typeIndex}",
                Position = pos + new Vector2(2f, 2f),
                Size = new Vector2(72f, 72f),
                ClipContents = true,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _layerBack.AddChild(clip);
            // AlmanacDialog: clip at (x+2,y+2,72,72); translate(x+1+dx, y-6+dy); scale 0.5.
            // Cache building drew the zombie at CachePosX/CachePosY inside the cached frame.
            Vector2 CacheToScreen(float cacheX, float cacheY) =>
                new(zombie.ThumbDx - 1f + cacheX * 0.5f, zombie.ThumbDy - 8f + cacheY * 0.5f);
            // Yeti before it can spawn: original sets ColorizeImages Color(0,0,0,40) -> silhouette.
            var silhouette = AlmanacRules.ZombieHasSilhouette(zombie, Profile.Level, Profile.AdventureFinished);
            if (zombie.Secondary is { DrawBehind: true } behind)
                AddThumbPlayer(clip, behind.Reanim, behind.Anim, Array.Empty<string>(),
                    CacheToScreen(behind.PosX, behind.PosY));
            AddThumbPlayer(clip, zombie.Reanim, zombie.CacheAnim, zombie.CacheHiddenTracks,
                CacheToScreen(zombie.CachePosX, zombie.CachePosY), silhouette);
            if (zombie.Secondary is { DrawBehind: false } front)
                AddThumbPlayer(clip, front.Reanim, front.Anim, Array.Empty<string>(),
                    CacheToScreen(front.PosX, front.PosY));
            _thumbClips.Add(clip);
        }
        _layerBack.QueueRedraw();
    }

    private void AddThumbPlayer(Control clip, string reanim, string animation, IEnumerable<string> hidden, Vector2 position,
        bool silhouette = false)
    {
        var definition = Definition(reanim);
        if (definition == null) return;
        var anim = definition.FindAnimation(animation) ?? definition.FirstAnimation;
        if (anim == null) return;
        var player = new ReanimPlayer
        {
            Name = definition.Name + ":" + anim.Name,
            Position = position,
            Scale = new Vector2(0.5f, 0.5f),
            AutoAdvance = false,
            // Original ZombieHasSilhouette: SetColor(Color(0,0,0,40)) + SetColorizeImages(true).
            Tint = silhouette ? new Color(0f, 0f, 0f, 40f / 255f) : Colors.White,
        };
        foreach (var track in hidden)
            if (!string.IsNullOrWhiteSpace(track))
                player.HiddenTracks.Add(track);
        clip.AddChild(player);
        player.Configure(definition, anim.Name, loop: false, speed: 0f);
        player.SeekFramePosition(0f);
        player.SetProcess(false); // static cached frame, matches ReanimatorCache thumbnails
        ThumbnailPlayerCount++;
    }

    // ------------------------------------------------------------------ derived text state

    private string RechargeValue(int rechargeTicks) =>
        _strings.Get(AlmanacRules.RechargeKey(rechargeTicks), "fast");

    private void RefreshTextState()
    {
        CurrentDescriptionIsNotEncountered = false;
        CurrentCostText = string.Empty;
        CurrentRechargeText = string.Empty;
        CurrentDescriptionRaw = string.Empty;
        CurrentDescriptionLineCount = 0;
        var layout = _catalog.Layout;
        switch (Page)
        {
            case AlmanacPage.Index:
                CurrentTitle = _strings.Get("SUBURBAN_ALMANAC_INDEX", "Suburban Almanac - Index");
                CurrentNameText = string.Empty;
                CurrentDescriptionText = string.Empty;
                break;
            case AlmanacPage.Plants:
            {
                CurrentTitle = _strings.Get("SUBURBAN_ALMANAC_PLANTS", "Suburban Almanac - Plants");
                var plant = _catalog.GetPlant(SelectedSeedIndex);
                CurrentNameText = plant == null ? string.Empty : _strings.Get(plant.NameKey, plant.Id);
                CurrentDescriptionRaw = plant == null ? string.Empty : _strings.Get(plant.DescriptionKey, string.Empty);
                CurrentDescriptionText = CurrentDescriptionRaw;
                if (plant != null && !plant.HideStats)
                {
                    CurrentCostText = _strings.CostMarkup(plant.Cost);
                    CurrentRechargeText = _strings.RechargeMarkup(plant.RechargeTicks);
                }
                break;
            }
            case AlmanacPage.Zombies:
            {
                CurrentTitle = _strings.Get("SUBURBAN_ALMANAC_ZOMBIES", "Suburban Almanac - Zombies");
                var zombie = _catalog.GetZombie(SelectedZombieType);
                if (zombie == null) { CurrentNameText = string.Empty; break; }
                var silhouette = AlmanacRules.ZombieHasSilhouette(zombie, Profile.Level, Profile.AdventureFinished);
                CurrentNameText = silhouette ? "???" : _strings.Get(zombie.NameKey, zombie.Id);
                var described = AlmanacRules.ZombieHasDescription(zombie, Profile.Level, Profile.AdventureFinished,
                    Profile.SeenZombies);
                CurrentDescriptionIsNotEncountered = !described;
                CurrentDescriptionRaw = described ? _strings.Get(zombie.DescriptionKey, string.Empty) : string.Empty;
                CurrentDescriptionText = described
                    ? CurrentDescriptionRaw
                    : _strings.Get("NOT_ENCOUNTERED_YET", "(not encountered yet)");
                break;
            }
        }
        CurrentDescriptionLineCount = CountDescriptionLines();
    }

    private int CountDescriptionLines()
    {
        if (string.IsNullOrEmpty(CurrentDescriptionText) || _fontDescription == null)
            return 0;
        var tokens = LawnTextMarkup.Tokenize(CurrentDescriptionText);
        var width = Page == AlmanacPage.Plants ? PlantDescriptionRect.Size.X :
            Page == AlmanacPage.Zombies ? ZombieDescriptionRect.Size.X : 258f;
        var lines = LawnTextLayout.Wrap(tokens, width, text => _fontDescription.Measure(text, 1f));
        return lines.Count;
    }

    // Probe helpers for the two "shown / has description" sets.
    public bool IsZombieShown(int typeIndex)
    {
        var def = _catalog.GetZombie(typeIndex);
        return def != null && AlmanacRules.IsZombieShown(def, Profile.Level, Profile.AdventureFinished, Profile.SeenZombies);
    }

    public bool IsZombieDescribed(int typeIndex)
    {
        var def = _catalog.GetZombie(typeIndex);
        return def != null && AlmanacRules.ZombieHasDescription(def, Profile.Level, Profile.AdventureFinished, Profile.SeenZombies);
    }

    public bool IsZombieSilhouette(int typeIndex)
    {
        var def = _catalog.GetZombie(typeIndex);
        return def != null && AlmanacRules.ZombieHasSilhouette(def, Profile.Level, Profile.AdventureFinished);
    }
}
