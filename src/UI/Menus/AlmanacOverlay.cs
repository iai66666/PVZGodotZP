using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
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
    /// <summary>r86: auto-fit factor applied to the official EN description (1.0 = authored size).</summary>
    public float CurrentDescriptionScale { get; private set; } = 1f;
    /// <summary>r86: bottom edge (rect.Y + wrapped height) of the description at its fitted scale.</summary>
    public float CurrentDescriptionBottom { get; private set; }
    /// <summary>r86: lowest allowed bottom edge (plant: above Cost/Recharge; zombie: description box).</summary>
    public float CurrentDescriptionBoxBottom { get; private set; }
    /// <summary>r91: widest wrapped description line at CurrentDescriptionScale (CN limit 260 px).</summary>
    public float CurrentDescriptionMaxLineWidth { get; private set; }
    /// <summary>r91: true when the fitted description exceeds its vertical limit or the CN horizontal limit.</summary>
    public bool CurrentDescriptionOverflow { get; private set; }
    public int LastDrawCount { get; private set; }
    public bool IsChinese => Localization?.IsChinese == true;
    public IReadOnlyList<string> Warnings => _warnings;

    private AlmanacCatalog _catalog = null!;
    private AlmanacStrings _strings = null!;
    private GameData _data = null!;
    private LevelAssets _levelAssets = null!;
    private RuntimeSeedPacketRenderer _packet = null!;
    private MenuAssets? _menuAssets;
    private AlmanacDrawLayer _layerWideBack = null!;
    private Vector2 _wideBackBase;
    private AlmanacDrawLayer _layerBack = null!;
    private AlmanacDrawLayer _layerFront = null!;
    // v1.1.0 V110-20: 1051 AlmanacDialog.cpp 371-379 / 418-426 hover highlight = a second draw
    // of the cell frame image in DRAWMODE_ADDITIVE with colorize white alpha 48. These two
    // full-canvas layers carry ONLY that additive pass (CanvasItemMaterial.BlendMode.Add):
    // the back one is the first child of _layerBack, so it draws after the base window/title/
    // ground and BEFORE the cached zombie thumbnails that RebuildThumbnails appends later;
    // the front one is the last child of _layerFront, so it draws after Window2/card/text.
    // The old normal-alpha 48/255 redraw was a brightness approximation, not additive.
    private AlmanacDrawLayer _layerZombieHoverBack = null!;
    private AlmanacDrawLayer _layerZombieHoverFront = null!;
    // v1.1.0: the almanac previews take their initial random phase from the shared Mt19937
    // source (1051 RandRangeInt -> Zombie.cpp 234/250-251 Bungee, 527-530 Pogo) instead of the
    // old fixed 150/80. The 1051 RNG is the process-wide Mersenne Twister; the port seeds one
    // Mt19937 per Almanac open. RngSeedOverride != 0 fixes the seed for deterministic tests.
    private Mt19937 _rng = new(1);
    public static uint RngSeedOverride { get; set; }
    public uint AlmanacRngSeed { get; private set; }
    public int LiveBungeeInitialPhase { get; private set; } = -1;
    public int LivePogoInitialPhase { get; private set; } = -1;
    /// <summary>1051 hover highlight color: additive white with alpha 48 (AlmanacDialog 374/421).</summary>
    public const float ZombieHoverAdditiveAlpha = 48f / 255f;
    private Control _liveClip = null!;
    private Texture2D? _texPlantShadow, _texLanternShine;
    private readonly List<AlmanacLiveBob> _liveBobs = new();
    private readonly List<AlmanacAttachmentTracker> _liveAttachments = new();
    private double _liveTicks;
    // v1.0.12 Bungee off-board CUTSCENE preview: body + its source mAltitude curve clock.
    private ReanimPlayer? _liveBungeeCutsceneBody;
    // v1.0.13: source DrawBungeeReanim draws the 8x64 BungeeCord.png column before the body;
    // it is NOT a Zombie_bungi reanim track. Live Almanac only added the body ReanimPlayer,
    // so the cord (and the bob that lifts the anchor) went missing.
    private BungeeCordNode? _liveBungeeCord;
    private Vector2 _liveBungeeCutsceneBase;
    private int _liveBungeeCutsceneCounter;
    private double _liveBungeeCutsceneAccum;
    // v1.0.13 Pogo off-board bounce: Zombie::UpdateZombiePogo keeps the initiated hold pose alive.
    private ReanimPlayer? _livePogoBody;
    private Vector2 _livePogoBase;
    private int _livePogoCounter;
    private double _livePogoAccum;
    private float _livePogoSpeed = 1f;
    private string _livePogoAnimation = "anim_pogo";
    private readonly List<Control> _thumbClips = new();
    private readonly List<int> _visibleSeeds = new();
    private readonly List<int> _visibleZombies = new();
    private readonly Dictionary<int, CardIdentity> _plantIdentities = new();
    private readonly List<string> _warnings = new();
    private readonly HashSet<string> _warnedTextures = new(StringComparer.Ordinal);
    private Vector2 _pointer = new(-1000f, -1000f);
    // RebuildLive computes the live stage's page-local base position (0,0 for Index/Plants,
    // the zombie window rect for Zombies).
    private Vector2 _liveClipBasePosition;
    private bool _closed;
    private bool _ready;
    // r108: the almanac is click-only: no DialogDrag state (drag is opt-in, default off).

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
    private MenuFont? _fontDescription, _fontChrome, _fontButtonSmall, _fontPlantButton, _fontZombieButton, _fontZombieButtonHot;
    private MenuFont? _fontPrice;
    private float _plantTitleScale = 1f;
    // r86: descriptions that exceed the original card height are uniformly shrunk (full text kept,
    // no placeholders/truncation) by at most 5%. r91: zh-Hans also limits the widest line to the
    // 260 px CN column; EN keeps its r86 258 px wrap / font line height and 0.95 floor.
    private const float MinDescriptionScale = 0.95f;
    private const float DescriptionScaleStep = 0.01f;

    /// <summary>r91: full-line pitch actually used for description drawing. CN uses the measured
    /// 15 px CN almanac pitch (cn12 is a 12 px cell font); EN uses BrianneTod12's own LineHeight.</summary>
    private float DescriptionLineHeight => IsChinese ? _catalog.Layout.ZhHansDescriptionLineHeight : _fontDescription?.LineHeight ?? 0f;
    /// <summary>r91: CN wraps at the CN V2 authored width (273 px, zero source-line reflow); EN keeps rect width.</summary>
    private float DescriptionWrapWidth => IsChinese ? _catalog.Layout.ZhHansDescriptionWrapWidth : 0f;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3200;
        MouseDefaultCursorShape = CursorShape.Arrow;

        AlmanacRngSeed = RngSeedOverride != 0
            ? RngSeedOverride
            : (uint)(Time.GetTicksUsec() & 0xFFFFFFFFUL) ^ (uint)(Time.GetTicksMsec() & 0xFFFFFFFFUL);
        _rng = new Mt19937(AlmanacRngSeed);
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
                 $"visibleSeeds={_visibleSeeds.Count} visibleZombies={_visibleZombies.Count} strings={_strings.Count} rngSeed={AlmanacRngSeed}");
    }

    // ------------------------------------------------------------------ assets

    /// <summary>r86: base (non-localized) art for pages that must use the official English asset.
    /// The CN Almanac_IndexBack.jpg is a community annotation sheet (extra stat notes and a
    /// tieba link), so the Index page always loads the clean base startup_slice image instead.</summary>
    private Texture2D? BaseImage(string name)
    {
        var texture = _menuAssets?.Texture("images/" + name);
        if (texture == null && _warnedTextures.Add(name))
            _warnings.Add("missing almanac image: images/" + name);
        return texture;
    }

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
        // r86: force base/EN art for the Index page, bypassing locale/cn_shared community notes.
        _texIndexBack = BaseImage("Almanac_IndexBack.jpg");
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
        _texPlantShadow = Image("plantshadow.png");
        _texLanternShine = Image("particles/LanternShine.png");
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
        // r91: zh-Hans descriptions are the CN V2 Chinese text and use the CN almanac body face
        // cn12 (= CN V2 font1, byte-identical page); EN keeps the official BrianneTod12. cn12 lacks
        // a few ASCII punctuation glyphs, which no longer matters because zh-Hans no longer draws
        // EN copy. r86's separate chrome face stays: cost/recharge/not-encountered use cn12 in CN.
        _fontDescription = Font("BrianneTod12", "cn12") ?? Localization?.SmallFont;
        _fontChrome = Font("BrianneTod12", "cn12") ?? Localization?.SmallFont;
        _fontButtonSmall = Font("BrianneTod12", "cn12b") ?? Localization?.SmallFont;
        _fontPlantButton = Font("DwarvenTodcraft18Yellow", "cn15") ?? Localization?.OptionsFont;
        _fontZombieButton = Font("DwarvenTodcraft18GreenInset", "cn15") ?? Localization?.OptionsFont;
        _fontZombieButtonHot = Font("DwarvenTodcraft18BrightGreenInset", "cn15") ?? _fontZombieButton;
        _fontPrice = Assets.Font("Pico129");
    }

    private void BuildLayers()
    {
        // r107: 16:9 wide backdrop. Same original 800x600 page bitmap is cut into horizontal
        // paper bands and widened to 1066x600 (no wide-patch file, no blur/ambient wash). The
        // layer sits at content-local (-133,0) so its centre lands on the screen centre; the
        // original page structures stay exactly behind their original 800x600 content coords.
        // Hidden at 4:3, where _layerBack draws the same original bitmap 1:1 at (0,0).
        _layerWideBack = new AlmanacDrawLayer
        {
            Name = "AlmanacWideBack", Position = new Vector2(-133f, 0f), Size = new Vector2(1066f, 600f),
            MouseFilter = MouseFilterEnum.Ignore, Visible = false, DrawAction = DrawWideBack,
        };
        AddChild(_layerWideBack);
        _layerBack = new AlmanacDrawLayer
        {
            Name = "AlmanacBack", Position = Vector2.Zero, Size = new Vector2(800f, 600f),
            MouseFilter = MouseFilterEnum.Ignore, DrawAction = DrawBack,
        };
        AddChild(_layerBack);
        _layerZombieHoverBack = new AlmanacDrawLayer
        {
            Name = "AlmanacZombieHoverAdditiveBack", Position = Vector2.Zero, Size = new Vector2(800f, 600f),
            MouseFilter = MouseFilterEnum.Ignore, DrawAction = DrawZombieHoverAdditiveBack,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        _layerBack.AddChild(_layerZombieHoverBack);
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
        _layerZombieHoverFront = new AlmanacDrawLayer
        {
            Name = "AlmanacZombieHoverAdditiveFront", Position = Vector2.Zero, Size = new Vector2(800f, 600f),
            MouseFilter = MouseFilterEnum.Ignore, DrawAction = DrawZombieHoverAdditiveFront,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        _layerFront.AddChild(_layerZombieHoverFront);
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
            // v1.0.29 K01: almanac.json cardScale/offset/cacheOrigin are legacy pre-R152 values.
            // cards.json actorCardArt is the canonical SeedPacketDrawSeed geometry and carries the
            // R152 wide caches: Melon-pult/Winter Melon 160x120 origin(40,20) scale .7 delta(6,10),
            // Cob Cannon 200x120 origin(20,20) scale .52 delta(1,13). Without these fields the
            // Almanac rendered those three cards from a clipped 120x120 cache.
            CardCatalog.Default.TryGet(plant.Id, out var liveCard);
            var useCanonicalWideCache = liveCard != null &&
                (liveCard.ActorArtCacheWidth > SeedPacketLayout.CachedFrameSize ||
                 liveCard.ActorArtCacheHeight > SeedPacketLayout.CachedFrameSize);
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
                // Original SeedPacket.cpp:308-316 / Plant::IsUpgrade: the 8 upgrade packets use
                // the purple cel 1 and Imitater cel 0; every other plant keeps the day cel 2.
                PacketBackgroundCel = liveCard?.PacketBackgroundCel ?? SeedPacketLayout.NormalDayPacketCel,
                ArtTint = CardTint.White,
                ActorArtScaleX = useCanonicalWideCache ? liveCard!.ActorArtScaleX : plant.CardScaleX,
                ActorArtScaleY = useCanonicalWideCache ? liveCard!.ActorArtScaleY : plant.CardScaleY,
                ActorArtOffsetX = useCanonicalWideCache ? liveCard!.ActorArtOffsetX : plant.CardOffsetX,
                ActorArtOffsetY = useCanonicalWideCache ? liveCard!.ActorArtOffsetY : plant.CardOffsetY,
                ActorArtCacheOriginX = useCanonicalWideCache ? liveCard!.ActorArtCacheOriginX : plant.CacheOriginX,
                ActorArtCacheOriginY = useCanonicalWideCache ? liveCard!.ActorArtCacheOriginY : plant.CacheOriginY,
                ActorArtCacheScaleX = useCanonicalWideCache ? liveCard!.ActorArtCacheScaleX : plant.CacheScaleX,
                ActorArtCacheScaleY = useCanonicalWideCache ? liveCard!.ActorArtCacheScaleY : plant.CacheScaleY,
                ActorArtCacheWidth = useCanonicalWideCache ? liveCard!.ActorArtCacheWidth : SeedPacketLayout.CachedFrameSize,
                ActorArtCacheHeight = useCanonicalWideCache ? liveCard!.ActorArtCacheHeight : SeedPacketLayout.CachedFrameSize,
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
        // v1.1.0: 1051 SeedTypeAvailable - the nine store plants come from Profile.StorePurchases
        // (PLANT_* store item ids), all adventure seeds from Unlocks/SeenPlants.
        _visibleSeeds.AddRange(AlmanacRules.VisibleSeedIndexes(_catalog, Profile.Unlocks, Profile.SeenPlants, Profile.StorePurchases));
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
        UpdateWideBackdrop();
        _layerWideBack?.QueueRedraw();
        _layerBack?.QueueRedraw();
        _layerFront?.QueueRedraw();
        _layerZombieHoverBack?.QueueRedraw();
        _layerZombieHoverFront?.QueueRedraw();
    }

    /// <summary>r107: show/hide the widened original-art backdrop only for SETTING ON + real
    /// 16:9. The centred 800x600 content root (titles, seed grid, cards, live actors,
    /// buttons and every hit rect) never moves or scales; at 4:3 the layer is hidden and
    /// _layerBack draws the original page 1:1 as before.</summary>
    private void UpdateWideBackdrop()
    {
        if (_layerWideBack == null)
            return;
        var active = WidescreenArt.IsActive(this) && CurrentOriginalBackground() != null;
        if (_layerWideBack.Visible != active)
        {
            _layerWideBack.Visible = active;
            _layerBack?.QueueRedraw();
            _layerWideBack.QueueRedraw();
        }
        if (!active)
            return;
        var basePosition = WidescreenArt.Origin1066(this);
        if (basePosition != _wideBackBase || _layerWideBack.Position != basePosition)
        {
            _wideBackBase = basePosition;
            _layerWideBack.Position = basePosition;
            _layerWideBack.QueueRedraw();
        }
    }

    public bool IsWideBackdropActive => _layerWideBack != null && _layerWideBack.Visible;

    /// <summary>r107: pointer picking covers the whole real visible span (content-local
    /// (-133,0,1066,600) at 16:9) so the modal almanac consumes clicks in the side bands;
    /// r108 the almanac is not draggable. At 4:3 the span is (0,0,800,600).</summary>
    public override bool _HasPoint(Vector2 point) => WidescreenLayout.VisibleSpanInContent(this).HasPoint(point);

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
        // r108: fixed almanac again — no drag branch; pages switch/close on MouseUp as before.
        var point = button.Position;
        UpdatePointer(point);
        if (button.Pressed)
        {
            HandleMouseDown(point);
        }
        else
            HandleMouseUp(point);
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
        _liveBobs.Clear();
        _liveAttachments.Clear();
        _liveTicks = 0.0;
        _liveBungeeCutsceneBody = null;
        _liveBungeeCutsceneCounter = 0;
        _liveBungeeCutsceneAccum = 0.0;
        _liveBungeeCord = null;
        _livePogoBody = null;
        _livePogoCounter = 0;
        _livePogoAccum = 0.0;
        _livePogoSpeed = 1f;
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

    /// <summary>Source live origin (AlmanacDialog::SetupPlant offset + PlantDrawHeightOffset).</summary>
    private static Vector2 PlantLiveOrigin(AlmanacPlantDef plant, float x, float y) =>
        new(x + plant.LiveOffsetX, y + plant.LiveOffsetY + plant.DrawHeightOffsetY);

    /// <summary>Expand source track prefixes against the actual definition track names
    /// (Reanimation::AssignRenderGroupToPrefix semantics).</summary>
    private static List<string> ExpandTrackPrefixes(ReanimDefinition definition, IEnumerable<string> prefixes)
    {
        var result = new List<string>();
        foreach (var prefix in prefixes)
        {
            if (string.IsNullOrWhiteSpace(prefix)) continue;
            foreach (var track in definition.Tracks)
                if (track.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    result.Add(track.Name);
        }
        return result;
    }

    /// <summary>Plant::DrawShadow / Zombie::DrawShadow live layer. Points are the original
    /// PvzpDrawImageCelCenterScaledF draw-parameter deltas; the unscaled 86x36 cel centre is
    /// kept at parameter + cel/2, so the drawn top-left is parameter + cel/2*(1-scale).
    /// Added before the live body so it covers the ground but sits below the plant/zombie.</summary>
    private Sprite2D? AddLiveShadow(Vector2 bodyOrigin, AlmanacShadowGeometryDef? geometry)
    {
        if (geometry == null || _texPlantShadow == null) return null;
        var cel = new Vector2(_texPlantShadow.GetWidth(), _texPlantShadow.GetHeight());
        var scaleX = geometry.ScaleX;
        var scaleY = geometry.ScaleY;
        var (left, top) = ShadowGeometry.CenterScaledTopLeft(
            bodyOrigin.X + geometry.OffsetX, bodyOrigin.Y + geometry.OffsetY, cel.X, cel.Y, scaleX, scaleY);
        var sprite = new Sprite2D
        {
            Name = "AlmanacShadow",
            Texture = _texPlantShadow,
            Centered = false,
            Position = new Vector2(left, top),
            Scale = new Vector2(scaleX, scaleY),
        };
        _liveClip.AddChild(sprite);
        return sprite;
    }

    /// <summary>Original Plant::Draw/PlantInitialize live-detail body: liveAnim override
    /// (Sun-shroom anim_bigidle), live-only hidden prefixes (Kernel-pult Cornpult_butter),
    /// extras and the Plantern attached light. Aquatic/flying ±2px secondary motion is driven
    /// continuously from _Process at the source 100 Hz mAppCounter rate.</summary>
    private void AddLivePlant(AlmanacPlantDef plant, Vector2 origin, bool loop = true, float speed = 1f)
    {
        var definition = Definition(plant.Reanim);
        if (definition == null) return;
        var bodyAnimation = !string.IsNullOrWhiteSpace(plant.LiveAnim)
            ? plant.LiveAnim
            : definition.FindAnimation("anim_idle") != null ? "anim_idle" : plant.CacheAnim;
        // Live plants do not hide anim_waterline (that is a ReanimatorCache-only rule).
        var hidden = ExpandTrackPrefixes(definition, plant.LiveHiddenTrackPrefixes);
        // r86: Plant.cpp:220-288 sets the shooter body and every attached head to the same
        // RandRangeFloat(15,20) fps. liveFps is the deterministic data value (18 fps); layers
        // with followHostSpeed reuse host.Speed so body and heads can never drift apart.
        var liveSpeed = plant.LiveFps > 0f && definition.Fps > 0f ? plant.LiveFps / definition.Fps : speed;
        // r108: Plant::UpdateReanim (Plant.cpp:2766-2779) body-only overlay specials that apply in
        // the almanac (board=null): Potato Mine / Instant Coffee scale the body to 0.8 and move it
        // +12 X (and +12/+10 Y) from the DrawShadow parameter. The shadow keeps its own source
        // scale (Plant::DrawShadow) and stays at `origin`; only the body player is offset/scaled.
        var bodyOrigin = origin + new Vector2(plant.LiveReanimOffsetX, plant.LiveReanimOffsetY);
        var body = AddLivePlayer(definition, bodyAnimation, hidden, bodyOrigin, loop, liveSpeed);
        if (body != null)
            body.Scale = new Vector2(plant.LiveScaleX, plant.LiveScaleY);
        if (body != null && plant.Flying) _liveBobs.Add(new AlmanacLiveBob(body, bodyOrigin, flying: true));
        if (body != null && plant.Aquatic) _liveBobs.Add(new AlmanacLiveBob(body, bodyOrigin, flying: false));
        // A head animation claimed by an attached live layer is no longer a flat sibling player:
        // it hangs under the body and follows its attach track (ExtraAnims stays intact for cache art).
        var attachedAnims = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var layer in plant.LiveLayers)
            if (!string.IsNullOrWhiteSpace(layer.Anim))
                attachedAnims.Add(layer.Anim);
        for (var i = 0; i < plant.ExtraAnims.Count; i++)
        {
            if (attachedAnims.Contains(plant.ExtraAnims[i])) continue;
            var extra = AddLivePlayer(definition, plant.ExtraAnims[i], hidden, origin, loop, liveSpeed);
            if (extra != null && plant.Aquatic) _liveBobs.Add(new AlmanacLiveBob(extra, origin, flying: false));
        }
        if (body != null)
            foreach (var layer in plant.LiveLayers)
                AddLiveAttachedLayer(body, layer);
        if (!string.IsNullOrWhiteSpace(plant.LiveParticle) && _texLanternShine != null)
        {
            // Plant.cpp:413-420 AddAttachedParticle(mX+40, mY+40, ..., PARTICLE_LANTERN_SHINE).
            var particlePosition = new Vector2(origin.X + plant.LiveParticleOffsetX,
                origin.Y - plant.DrawHeightOffsetY + plant.LiveParticleOffsetY);
            var shine = new AlmanacLanternShine
            {
                Name = "AlmanacLanternShine",
                Position = particlePosition,
                Texture = _texLanternShine,
            };
            _liveClip.AddChild(shine);
        }
    }

    /// <summary>ReanimPlayer live layer attached to one body track: BossSetupReanim's driver
    /// on Boss_head2 with offset (28,-84) x1.2, or the Balloon propeller layer on hat.
    /// Overlay = body.GetAttachOverlayTransform(track, baseFrame) * offsetScale.</summary>
    private ReanimPlayer? AddLiveAttachedLayer(ReanimPlayer host, AlmanacLiveLayerDef layer)
    {
        if (host.Definition == null || string.IsNullOrWhiteSpace(layer.AttachTrack)) return null;
        var definition = string.IsNullOrWhiteSpace(layer.Reanim) ? host.Definition : Definition(layer.Reanim);
        if (definition == null) return null;
        var animName = !string.IsNullOrWhiteSpace(layer.Anim) ? layer.Anim
            : !string.IsNullOrWhiteSpace(layer.Track) ? definition.FirstAnimation?.Name ?? string.Empty
            : definition.FindAnimation("anim_idle") != null ? "anim_idle" : definition.FirstAnimation?.Name ?? string.Empty;
        var anim = definition.FindAnimation(animName);
        if (anim == null)
        {
            _warnings.Add($"reanim {definition.Name} has no animation '{animName}' for live layer");
            return null;
        }
        // r86: followHostSpeed shares the exact playback rate multiplier with the host body
        // (shooter heads); otherwise use the layer's authored rate multiplier (Flag 15/12 = 1.25).
        var speed = layer.FollowHostSpeed && host.Speed > 0f ? host.Speed : layer.Speed <= 0f ? 1f : layer.Speed;
        var player = new ReanimPlayer
        {
            Name = definition.Name + ":" + (string.IsNullOrWhiteSpace(layer.Track) ? anim.Name : layer.Track),
            Position = Vector2.Zero,
            Scale = Vector2.One,
            AutoAdvance = layer.Loop,
        };
        var offset = new Transform2D(new Vector2(layer.ScaleX, 0f), new Vector2(0f, layer.ScaleY),
            new Vector2(layer.OffsetX, layer.OffsetY));
        player.Configure(definition, anim.Name, layer.Loop, speed);
        if (!string.IsNullOrWhiteSpace(layer.Track))
            player.PlayLayer(layer.Track, layer.Loop, speed);
        // v1.0.13: 1051 Reanimation::DrawRenderGroup (Reanimator.cpp 859-878) flushes an attached
        // reanim right after its HOST TRACK (AttachmentDraw), not after the whole body. Drawing
        // the layer as an ordinary child ReanimPlayer put the Flag banner over the head; the
        // source Zombie.reanim order draws Zombie_flaghand (track 15) BELOW anim_head1 (18).
        // ReanimPlayer.AttachInline gives the child its ordered slots at that exact host track
        // (Balloon: hat 26 below propeller 28; Boss driver: Boss_head2 53 below Boss_head 56).
        // Same tree pattern as PlantZombieActors.Boss: inline draws it, AddChild only owns it.
        if (!host.AttachInline(player, layer.AttachTrack))
            _warnings.Add($"reanim {host.Definition?.Name} has no attach track '{layer.AttachTrack}' for live layer");
        host.AddChild(player);
        var tracker = new AlmanacAttachmentTracker
        {
            Name = "AlmanacAttachmentTracker",
            Host = host,
            Layer = player,
            AttachTrack = layer.AttachTrack,
            BaseFrame = layer.BaseFrame,
            Offset = offset,
        };
        host.AddChild(tracker);
        _liveAttachments.Add(tracker);
        tracker.Apply();
        return player;
    }

    /// <summary>r86: a behind secondary is drawn as a frozen sibling only when no attached live layer
    /// claims it. FLAG_ZOMBIE's Zombie_FlagPole is now a live layer on Zombie_flaghand (15 fps).
    /// Cache thumbnails still use Secondary unchanged.</summary>
    private static bool SecondaryClaimedByLiveLayer(AlmanacZombieDef zombie, AlmanacSecondaryZombieDef secondary)
    {
        foreach (var layer in zombie.LiveLayers)
        {
            if (string.IsNullOrWhiteSpace(layer.AttachTrack)) continue;
            var reanim = string.IsNullOrWhiteSpace(layer.Reanim) ? zombie.Reanim : layer.Reanim;
            if (string.Equals(reanim, secondary.Reanim, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void AddLiveZombie(AlmanacZombieDef zombie, Vector2 origin, bool includeSecondary = true, bool withShadow = false)
    {
        var definition = Definition(zombie.Reanim);
        if (definition == null) return;
        var offset = new Vector2(zombie.LiveDx, zombie.LiveDy);
        if (withShadow)
            AddLiveShadow(origin + offset, zombie.LiveShadowGeometry);
        if (includeSecondary && zombie.Secondary is { DrawBehind: true } behind && !SecondaryClaimedByLiveLayer(zombie, behind))
        {
            var secondary = Definition(behind.Reanim);
            if (secondary != null)
                AddLivePlayer(secondary, behind.LiveAnim, Array.Empty<string>(), origin + offset, loop: false, speed: 0f, animate: false);
        }
        var hidden = ExpandTrackPrefixes(definition, zombie.LiveHiddenTrackPrefixes);
        hidden.AddRange(zombie.HiddenTracks);
        var liveAnim = !string.IsNullOrWhiteSpace(zombie.LiveAnim)
            ? zombie.LiveAnim
            : definition.FindAnimation("anim_idle") != null ? "anim_idle" : zombie.CacheAnim;
        var hold = zombie.LiveAnimHold;
        // r108: Zombie::UpdateReanim (Zombie.cpp:5310-5365) positions the body reanim overlay at
        //   (mPos + TranslateF) + (mImageOffsetX + 15 + 30*(1-s), mImageOffsetY + mBodyY - 8 + 120*(1-s))
        // and scales it by mScaleZombie = s. GetDrawPos' per-type mImageOffset (Pole Vaulter,
        // Football, Zomboni, Bobsled, Balloon, Pogo, Yeti, Catapult, Gargantuar, Bungee) is part
        // of that. The DrawShadow parameter above is already correct (uses the raw mPos plus the
        // same TranslateF); the body used to sit at the bare mPos, i.e. 45px left / 8px low for
        // every unit-scale type and unscaled for the two 0.8-scale dancers.
        var scale = zombie.LiveScale > 0f ? zombie.LiveScale : 1f;
        var bodyOrigin = origin + offset + new Vector2(
            15f + zombie.LiveImageOffsetX + 30f * (1f - scale),
            zombie.LiveImageOffsetY + zombie.LiveBodyY - 8f + 120f * (1f - scale));
        // v1.0.12: source PlayZombieReanim fps (Bungee anim_drop 24, definition fps 12).
        var liveFps = zombie.LiveAnimFps > 0f ? zombie.LiveAnimFps : definition.Fps;
        var liveSpeed = liveFps > 0f && definition.Fps > 0f ? liveFps / definition.Fps : 1f;
        var bounce = zombie.LivePogoBounce;
        var body = AddLivePlayer(definition, liveAnim, hidden, bodyOrigin,
            loop: !hold && !bounce, speed: liveSpeed, animate: !hold || bounce);
        if (body == null) return;
        body.Scale = new Vector2(scale, scale);
        if (zombie.LiveBungeeCutscene) StartLiveBungeeCutscene(body);
        if (hold)
        {
            // ZombieInitialize 527-536: Pogo anim_pogo PLAY_ONCE_AND_HOLD @40fps with mAnimTime=1.0.
            // LiveAnimHold alone freezes forever; LivePogoBounce lets UpdateZombiePogo restart it.
            body.SeekNormalized(Mathf.Clamp(zombie.LiveAnimTime, 0f, 0.99999f));
            if (!bounce)
            {
                body.AutoAdvance = false;
                body.SetProcess(false);
            }
        }
        if (bounce) StartLivePogoBounce(body, liveSpeed, liveAnim);
        if (zombie.LiveShieldTrackPrefixes.Count > 0 || zombie.LiveOverShieldTrackPrefixes.Count > 0)
        {
            // ScreenDoor AttachShield: anim_screendoor in RENDER_GROUP_SHIELD, the outer door arm
            // over it; the normal body arms stay hidden through HiddenTracks.
            body.SetShieldGroupTracks(
                ExpandTrackPrefixes(definition, zombie.LiveShieldTrackPrefixes),
                ExpandTrackPrefixes(definition, zombie.LiveOverShieldTrackPrefixes));
        }
        foreach (var layer in zombie.LiveLayers)
            AddLiveAttachedLayer(body, layer);
    }

    /// <summary>v1.0.12: original AlmanacDialog::SetupZombie calls ZombieInitialize(..., ZOMBIE_WAVE_UI);
    /// IsOnBoard() is false (Zombie.cpp 4177-4186), so Zombie.cpp 237-254 selects
    /// PHASE_BUNGEE_CUTSCENE / mPhaseCounter=RandRangeInt(0,200) and PlayZombieReanim("anim_drop",
    /// REANIM_LOOP, 0, 24f). Every 100Hz Update decrements the counter (Zombie.cpp 4234-4237) and
    /// UpdateZombieBungee 1320-1327 sets mAltitude=PvzpAnimateCurve(200,0,counter,40,0,
    /// CURVE_SIN_WAVE) (0..80px), resetting to 200 at <=0. mBodyY=-mAltitude so the body bobs
    /// up/down over the fixed Almanac mPosY. The generic anim_idle fallback has neither the
    /// 24fps anim_drop clip nor this altitude motion.</summary>
    private void StartLiveBungeeCutscene(ReanimPlayer body)
    {
        _liveBungeeCutsceneBody = body;
        _liveBungeeCutsceneBase = body.Position;
        // v1.1.0: source initial phase is RandRangeInt(0,200) (Zombie.cpp 250-251). Draw it
        // from the shared Mt19937 (0..200 inclusive); RngSeedOverride pins it for tests.
        _liveBungeeCutsceneCounter = AlmanacRules.RollBungeeInitialPhase(_rng);
        LiveBungeeInitialPhase = _liveBungeeCutsceneCounter;
        GD.Print($"ALMANAC phase bungee={_liveBungeeCutsceneCounter} rngSeed={AlmanacRngSeed}");
        _liveBungeeCutsceneAccum = 0.0;
        CreateLiveBungeeCord(body);
        ApplyLiveBungeeCutsceneAltitude();
        RefreshLiveBungeeCord();
    }

    /// <summary>v1.0.13: source Zombie::DrawBungeeReanim (Zombie.cpp 5447-5452) calls
    /// DrawBungeeCord(g, -22, ...) BEFORE aBodyReanim->Draw(g). DrawBungeeCord (5770-5804)
    /// tiles the separate 8x64 IMAGE_BUNGEECORD (BungeeCord.png) column upward from the
    /// Zombie_bungi_body track anchor; it is not a reanim track. Cord x is (translate 15)
    /// + theOffsetX(-22) + 61 - 4 = window-local 92 = body origin x 54 + 38. The node is a
    /// child of _liveClip before the body, so the existing window ClipContents gives the
    /// source window clip; its bottom follows the anim_drop body track and its top is open.</summary>
    private void CreateLiveBungeeCord(ReanimPlayer body)
    {
        var reanimRoot = _levelAssets?.ReanimLibrary?.RootPath;
        var texture = reanimRoot != null ? ActorShadow.LoadTexture(reanimRoot, "BungeeCord.png") : null;
        var cord = new BungeeCordNode
        {
            Name = "AlmanacBungeeCord",
            CordTexture = texture,
            AnchorX = body.Position.X + 38f,
            ZIndex = 0,
            Visible = texture != null,
        };
        _liveClip.AddChild(cord);
        _liveClip.MoveChild(cord, body.GetIndex());
        _liveBungeeCord = cord;
    }

    private void RefreshLiveBungeeCord()
    {
        if (_liveBungeeCord is null || _liveBungeeCutsceneBody is null) return;
        if (!GodotObject.IsInstanceValid(_liveBungeeCord) || !GodotObject.IsInstanceValid(_liveBungeeCutsceneBody)) return;
        var anchor = _liveBungeeCutsceneBody.GetTrackPointLocal("Zombie_bungi_body");
        _liveBungeeCord.AnchorX = _liveBungeeCutsceneBody.Position.X + 38f;
        // OwnerWorldY is the design-space screen origin mapped to our window-local coordinate
        // system (clip top 124). This reproduces source's tile-until-y > -celHeight stop; the
        // Almanac window ClipContents still cuts at the green window.
        _liveBungeeCord.Refresh(_liveBungeeCutsceneBody.Position.Y + anchor.Y, _liveClipBasePosition.Y);
    }

    private void ApplyLiveBungeeCutsceneAltitude()
    {
        if (_liveBungeeCutsceneBody is null || !GodotObject.IsInstanceValid(_liveBungeeCutsceneBody)) return;
        var altitude = BungeeComponent.CutsceneAltitudeFor(_liveBungeeCutsceneCounter);
        _liveBungeeCutsceneBody.Position = _liveBungeeCutsceneBase - new Vector2(0f, altitude);
    }

    private void AdvanceLiveBungeeCutscene(double delta)
    {
        if (_liveBungeeCutsceneBody is null) return;
        _liveBungeeCutsceneAccum += delta * 100.0;
        var changed = false;
        while (_liveBungeeCutsceneAccum >= 1.0)
        {
            _liveBungeeCutsceneAccum -= 1.0;
            if (_liveBungeeCutsceneCounter > 0) _liveBungeeCutsceneCounter--;
            if (_liveBungeeCutsceneCounter <= 0) _liveBungeeCutsceneCounter = 200;
            changed = true;
        }
        if (changed) ApplyLiveBungeeCutsceneAltitude();
    }

    /// <summary>v1.0.13: 1051 Zombie::Update -> UpdateZombiePogo (Zombie.cpp 4257-4260, 1369-1459)
    /// for an off-board ZOMBIE_WAVE_UI zombie. ZombieInitialize 527-536 leaves Pogo at anim_pogo
    /// PLAY_ONCE_AND_HOLD @40fps with mAnimTime=1.0; every subsequent 100Hz tick calls
    /// UpdateZombiePogo: at mPhaseCounter==7 it sets mAnimTime=0 and PLAY_ONCE_AND_HOLD (so the
    /// 11-frame anim_pogo @40fps actually plays for 0.275s of every 0.8s cycle), at 0 it resets
    /// mPhaseCounter=POGO_BOUNCE_TIME=80, and always sets mAltitude=TodAnimateCurveFloat(80,0,
    /// counter,9,40+9,CURVE_BOUNCE_SLOW_MIDDLE) (9..49px; GetDrawPos mBodyY=-mAltitude). Fixed
    /// initial counter=80 is inside the source Rand(80)+1 range and keeps screenshots deterministic.</summary>
    private void StartLivePogoBounce(ReanimPlayer body, float speed, string animation)
    {
        _livePogoBody = body;
        _livePogoBase = body.Position;
        // v1.1.0: 1051 Zombie.cpp 527-530 mPhaseCounter = Rand(POGO_BOUNCE_TIME) + 1 (1..80).
        _livePogoCounter = AlmanacRules.RollPogoInitialPhase(_rng);
        LivePogoInitialPhase = _livePogoCounter;
        GD.Print($"ALMANAC phase pogo={_livePogoCounter} rngSeed={AlmanacRngSeed}");
        _livePogoAccum = 0.0;
        _livePogoSpeed = speed;
        _livePogoAnimation = animation;
        ApplyLivePogoAltitude();
    }

    private void ApplyLivePogoAltitude()
    {
        if (_livePogoBody is null || !GodotObject.IsInstanceValid(_livePogoBody)) return;
        _livePogoBody.Position = _livePogoBase - new Vector2(0f, AlmanacPogoClock.AltitudeFor(_livePogoCounter));
    }

    private void AdvanceLivePogoBounce(double delta)
    {
        if (_livePogoBody is null) return;
        _livePogoAccum += delta * 100.0;
        var changed = false;
        while (_livePogoAccum >= 1.0)
        {
            _livePogoAccum -= 1.0;
            if (_livePogoCounter > 0) _livePogoCounter--;
            if (_livePogoCounter == AlmanacPogoClock.AnimationResetCounter && GodotObject.IsInstanceValid(_livePogoBody))
            {
                // Zombie.cpp 1390-1395: mAnimTime=0.0; mLoopType=REANIM_PLAY_ONCE_AND_HOLD.
                _livePogoBody.Play(_livePogoAnimation, loop: false, _livePogoSpeed);
            }
            if (_livePogoCounter <= 0) _livePogoCounter = AlmanacPogoClock.BounceTicks;
            changed = true;
        }
        if (changed) ApplyLivePogoAltitude();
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
                _liveClipBasePosition = Vector2.Zero;
                _liveClip.Position = _liveClipBasePosition;
                _liveClip.Size = new Vector2(800f, 600f);
                var indexPlant = _catalog.FindPlant(_catalog.IndexPlantId);
                if (indexPlant != null)
                    AddLivePlant(indexPlant, PlantLiveOrigin(indexPlant, layout.IndexPlantPositionX, layout.IndexPlantPositionY));
                var indexZombie = _catalog.GetZombie(_catalog.IndexZombieType);
                if (indexZombie != null)
                    AddLiveZombie(indexZombie, new Vector2(layout.IndexZombiePositionX, layout.IndexZombiePositionY));
                break;
            }
            case AlmanacPage.Plants:
            {
                _liveClip.ClipContents = false;
                _liveClipBasePosition = Vector2.Zero;
                _liveClip.Position = _liveClipBasePosition;
                _liveClip.Size = new Vector2(800f, 600f);
                var plant = _catalog.GetPlant(SelectedSeedIndex);
                if (plant != null)
                {
                    // AlmanacDialog::SetupPlant offset + PlantDrawHeightOffset(board=null).
                    // The live shadow follows the final body origin (Grave Buster is excluded
                    // from DrawShadow; all other 40 plants draw it before the body).
                    var origin = PlantLiveOrigin(plant, layout.PlantPositionX, layout.PlantPositionY);
                    var liveShadow = AddLiveShadow(origin, plant.LiveShadowGeometry);
                    // Aquatic PlantDrawHeightOffset floating shifts both the plant and its DrawShadow parameter.
                    if (liveShadow != null && plant.Aquatic)
                        _liveBobs.Add(new AlmanacLiveBob(liveShadow, liveShadow.Position, flying: false));
                    AddLivePlant(plant, origin);
                }
                break;
            }
            case AlmanacPage.Zombies:
            {
                // AlmanacDialog::DrawZombies: mZombie->BeginDraw translates by (mPosX,mPosY)=
                // (559,175) and then SetClipRect(-42,-51,197,187) is applied in that translated
                // space -> the transparent window interior (517,124,197,187) in screen pixels.
                // Clipping the live stage to its own rectangle (not the whole card) is required
                // so large live animations (Zomboss) cannot leak over the stone card frame.
                var windowClip = new Rect2(layout.ZombiePositionX - 42f, layout.ZombiePositionY - 51f,
                    197f, 187f);
                _liveClip.ClipContents = true;
                _liveClipBasePosition = windowClip.Position;
                _liveClip.Position = _liveClipBasePosition;
                _liveClip.Size = windowClip.Size;
                var zombie = _catalog.GetZombie(SelectedZombieType);
                if (zombie != null && !AlmanacRules.ZombieHasSilhouette(zombie, Profile.Level, Profile.AdventureFinished))
                    AddLiveZombie(zombie, new Vector2(layout.ZombiePositionX, layout.ZombiePositionY) - windowClip.Position,
                        includeSecondary: true, withShadow: true);
                break;
            }
        }
        _liveClip.Visible = _liveClip.GetChildCount() > 0;
        // Apply the t=0 source position right away (sin(0)=0 for both floating branches).
        ApplyLiveBobs();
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
                new(zombie.ThumbDx - 1f + zombie.CacheAdjustX + cacheX * 0.5f,
                    zombie.ThumbDy - 8f + zombie.CacheAdjustY + cacheY * 0.5f);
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
            if (zombie.CacheOccluderHiddenTracks.Count > 0)
            {
                // ReanimatorCache Boss cached frame (ReanimationLawn.cpp:298-312): after the
                // first boss + driver pass, hide boss_body1/boss_neck/boss_head2 on the boss
                // reanim and redraw it so the front head/body occludes the driver.
                var occluderHidden = new List<string>(zombie.CacheHiddenTracks);
                occluderHidden.AddRange(zombie.CacheOccluderHiddenTracks);
                AddThumbPlayer(clip, zombie.Reanim, zombie.CacheAnim, occluderHidden,
                    CacheToScreen(zombie.CachePosX, zombie.CachePosY), silhouette);
            }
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

    // Continuous ±2px secondary motion: PlantDrawHeightOffset(board=null) floating for
    // aquatic plants (body and shadow) at the source 100 Hz mAppCounter, and Plant::Draw's
    // separate flying sine on the Instant Coffee body (shadow stays at its height offset).
    public override void _Process(double delta)
    {
        UpdateWideBackdrop();
        AdvanceLiveBungeeCutscene(delta);
        RefreshLiveBungeeCord();
        AdvanceLivePogoBounce(delta);
        if (_liveBobs.Count == 0) return;
        _liveTicks += delta * 100.0;
        ApplyLiveBobs();
    }

    private void ApplyLiveBobs()
    {
        if (_liveBobs.Count == 0) return;
        var aquatic = Mathf.Sin((float)((_liveTicks % 200.0) * (Math.PI * 2.0 / 200.0))) * 2f;
        var flying = Mathf.Sin((float)(_liveTicks * 0.03)) * 2f;
        foreach (var bob in _liveBobs)
        {
            if (!GodotObject.IsInstanceValid(bob.Node)) continue;
            bob.Node.Position = bob.Base + new Vector2(0f, bob.Flying ? flying : aquatic);
        }
    }

    /// <summary>One live node taking part in the source ±2px secondary vertical motion.</summary>
    private sealed class AlmanacLiveBob
    {
        public AlmanacLiveBob(Node2D node, Vector2 basePosition, bool flying)
        {
            Node = node; Base = basePosition; Flying = flying;
        }
        public Node2D Node { get; }
        public Vector2 Base { get; }
        public bool Flying { get; }
    }

    private string RechargeValue(int rechargeTicks) =>
        _strings.Get(AlmanacRules.RechargeKey(rechargeTicks), "fast");

    private void RefreshTextState()
    {
        CurrentDescriptionIsNotEncountered = false;
        CurrentCostText = string.Empty;
        CurrentRechargeText = string.Empty;
        CurrentDescriptionRaw = string.Empty;
        CurrentDescriptionText = string.Empty;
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
        UpdateDescriptionMetrics();
    }

    /// <summary>r86/r91: largest uniform scale in [0.95, 1.0] at which the full description
    /// fits above the plant Cost/Recharge row / inside the zombie description box. Uses the same
    /// wrap and line-height arithmetic as DrawLawnWrapped (including {SHORTLINE}). EN uses the
    /// 258 px box width and BrianneTod12 line height (17 px). r91: zh-Hans uses the CN V2
    /// authored wrap width (273 px, so the source line breaks are kept verbatim), the measured
    /// 15 px CN line pitch and an additional 260 px max-line-width limit.</summary>
    private (List<LawnTextLine> Lines, float TotalHeight, float Scale) LayoutFittedDescription(
        string markup, Rect2 rect, MenuFont font, float maxBottom, float lineHeight, float wrapWidth,
        float maxLineWidth)
    {
        var steps = Mathf.RoundToInt((1f - MinDescriptionScale) / DescriptionScaleStep);
        var width = wrapWidth > 0f ? wrapWidth : rect.Size.X;
        var pitch = lineHeight > 0f ? lineHeight : font.LineHeight;
        for (var step = 0; step <= steps; step++)
        {
            var scale = 1f - step * DescriptionScaleStep;
            var lines = LawnTextLayout.Wrap(LawnTextMarkup.Tokenize(markup), width,
                text => font.Measure(text, scale));
            var total = lines.Sum(line => MathF.Max(1f, (pitch + line.LineSpacingOffset) * scale));
            var widest = lines.Count == 0 ? 0f : lines.Max(line => line.Width);
            if ((rect.Position.Y + total <= maxBottom + 0.01f && widest <= maxLineWidth + 0.01f) || step == steps)
                return (lines, total, scale);
        }
        throw new InvalidOperationException("description auto-fit loop did not execute");
    }

    private void UpdateDescriptionMetrics()
    {
        CurrentDescriptionScale = 1f;
        CurrentDescriptionBottom = 0f;
        CurrentDescriptionMaxLineWidth = 0f;
        CurrentDescriptionOverflow = false;
        CurrentDescriptionLineCount = 0;
        CurrentDescriptionBoxBottom = 0f;
        if (Page == AlmanacPage.Index) return;
        var isPlant = Page == AlmanacPage.Plants;
        var zombie = isPlant ? null : _catalog.GetZombie(SelectedZombieType);
        var rect = isPlant ? PlantDescriptionRect
            : new Rect2(ZombieDescriptionRect.Position.X, zombie?.DescriptionY ?? ZombieDescriptionRect.Position.Y,
                ZombieDescriptionRect.Size.X, ZombieDescriptionRect.Size.Y);
        // r86: fit limits come from almanac.json.layout. Plant ink must clear the Cost/Recharge row
        // at y=520 (fit bottom 519). The zombie purple panel's solid interior ends at y=538; the
        // drawn card bevel starts at y=539, so the original 258x170 box bottom (547, or 542 for
        // Zomboni) is NOT a safe ink limit (long official EN copy was visibly cut there).
        CurrentDescriptionBoxBottom = isPlant ? _catalog.Layout.PlantDescriptionFitBottom
            : _catalog.Layout.ZombieDescriptionFitBottom;
        var chrome = !isPlant && CurrentDescriptionIsNotEncountered;
        var text = chrome ? CurrentDescriptionText : CurrentDescriptionRaw;
        var font = chrome ? _fontChrome : _fontDescription;
        if (string.IsNullOrEmpty(text) || font == null) return;
        if (chrome)
        {
            var chromeLines = LawnTextLayout.Wrap(LawnTextMarkup.Tokenize(text), rect.Size.X, value => font.Measure(value, 1f));
            CurrentDescriptionLineCount = chromeLines.Count;
            CurrentDescriptionBottom = rect.Position.Y + chromeLines.Sum(line => MathF.Max(1f, font.LineHeight + line.LineSpacingOffset));
            CurrentDescriptionMaxLineWidth = chromeLines.Count == 0 ? 0f : chromeLines.Max(line => line.Width);
            CurrentDescriptionOverflow = CurrentDescriptionBottom > CurrentDescriptionBoxBottom + 0.01f;
            return;
        }
        // r91: zh-Hans uses the CN V2 text on cn12 with the measured CN pitch/wrap width; EN keeps
        // the r86 box width, BrianneTod12 line height and no extra horizontal limit.
        var lineHeight = IsChinese ? _catalog.Layout.ZhHansDescriptionLineHeight : 0f;
        var wrapWidth = IsChinese ? _catalog.Layout.ZhHansDescriptionWrapWidth : 0f;
        var maxLineWidth = IsChinese ? _catalog.Layout.ZhHansDescriptionMaxLineWidth : float.PositiveInfinity;
        var (lines, total, scale) = LayoutFittedDescription(text, rect, font, CurrentDescriptionBoxBottom,
            lineHeight, wrapWidth, maxLineWidth);
        CurrentDescriptionScale = scale;
        CurrentDescriptionLineCount = lines.Count;
        CurrentDescriptionBottom = rect.Position.Y + total;
        CurrentDescriptionMaxLineWidth = lines.Count == 0 ? 0f : lines.Max(line => line.Width);
        CurrentDescriptionOverflow = CurrentDescriptionBottom > CurrentDescriptionBoxBottom + 0.01f ||
            CurrentDescriptionMaxLineWidth > maxLineWidth + 0.01f;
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

/// <summary>v1.0.13: source Pogo off-board bounce numbers from Zombie.h 23 and Zombie.cpp 1369-1459.
/// Altitude formula equals PogoComponent.BounceAltitude(counter, 40, spec with BounceTime=80,
/// MinAltitude=9) / TodAnimateCurveFloat(80,0,counter,9,49,CURVE_BOUNCE_SLOW_MIDDLE):
/// warp=(counter-80)/(0-80); warp<=0 or >=1 return the start 9 (clamped bounce curve);
/// bounce=1-|2w-1|; invQuad=2b-b^2; result=40*warped+9 (peak 49 at counter 40).</summary>
public static class AlmanacPogoClock
{
    public const int BounceTicks = 80;
    public const int AnimationResetCounter = 7;
    public const float MinAltitude = 9f;
    public const float BounceHeight = 40f;

    public static float AltitudeFor(int phaseCounter)
    {
        var warp = (phaseCounter - (float)BounceTicks) / (0f - BounceTicks);
        if (warp <= 0f || warp >= 1f) return MinAltitude;
        var bounce = 1f - MathF.Abs(2f * warp - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return BounceHeight * warped + MinAltitude;
    }
}

/// <summary>Keeps a live attached layer (Boss driver on Boss_head2, Balloon propeller on hat)
/// in sync with its host body track: OverlayTransform = host.GetAttachOverlayTransform(track,
/// baseFrame) * offsetScale, matching AttachReanim's offset matrix (28,-84) x1.2 for the boss.
public partial class AlmanacAttachmentTracker : Node
{
    public ReanimPlayer Host = null!;
    public ReanimPlayer Layer = null!;
    public string AttachTrack = string.Empty;
    public int BaseFrame;
    public Transform2D Offset = Transform2D.Identity;

    public void Apply()
    {
        if (Host == null || Layer == null || !GodotObject.IsInstanceValid(Host) || !GodotObject.IsInstanceValid(Layer)) return;
        if (Host.Definition == null || Host.CurrentAnimation == null || string.IsNullOrEmpty(AttachTrack)) return;
        Layer.OverlayTransform = Host.GetAttachOverlayTransform(AttachTrack, BaseFrame) * Offset;
    }

    public override void _Process(double delta)
    {
        _ = delta;
        Apply();
    }
}

/// <summary>Plantern's live attached PARTICLE_LANTERN_SHINE (PlantInitialize:413-420).
/// Decoded particle data (LanternShine.xml.compiled): 2 emitters, 10 active each, 200x200
/// IMAGE_LANTERNSHINE, duration 60..120 ticks, alpha 0.5 -> 0.3..0.5 (linear), scale 1 ->
/// 0.7..1, spin -20..-40 / +20..+40 deg/s, box x/y = 0, no launch speed. The original draws
/// it additively; Here 20 deterministic additive copies reproduce the swirling soft glow
/// without touching gameplay or the battle particle runtime.</summary>
public partial class AlmanacLanternShine : Node2D
{
    private struct ShineParticle
    {
        public float Duration;
        public float Phase;
        public float EndAlpha;
        public float EndScale;
        public float SpinDegPerSec;
    }

    private static readonly ShineParticle[] Particles = BuildParticles();
    private Texture2D? _texture;
    private CanvasItemMaterial? _additive;
    private float _time;
    public const int ExpectedParticleCount = 20;

    public Texture2D? Texture
    {
        get => _texture;
        set { _texture = value; QueueRedraw(); }
    }
    public int ParticleCount => Particles.Length;
    public int DrawnParticleCount { get; private set; }
    public float ElapsedSeconds => _time;

    public override void _Ready()
    {
        _additive ??= new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        Material = _additive;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawnParticleCount = 0;
        if (_texture == null) return;
        var center = new Vector2(_texture.GetWidth() * 0.5f, _texture.GetHeight() * 0.5f);
        for (var i = 0; i < Particles.Length; i++)
        {
            var p = Particles[i];
            if (p.Duration <= 0f) continue;
            var cycle = _time / p.Duration + p.Phase;
            var life = cycle - Mathf.Floor(cycle);
            var age = life * p.Duration;
            var alpha = Mathf.Lerp(0.5f, p.EndAlpha, life);
            var scale = Mathf.Lerp(1f, p.EndScale, life);
            DrawSetTransform(Vector2.Zero, Mathf.DegToRad(p.SpinDegPerSec * age), new Vector2(scale, scale));
            DrawTexture(_texture, -center, new Color(1f, 1f, 1f, alpha));
            DrawnParticleCount++;
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private static ShineParticle[] BuildParticles()
    {
        var particles = new ShineParticle[ExpectedParticleCount];
        uint state = 0x9E3779B9u;
        float Next()
        {
            state = state * 1664525u + 1013904223u;
            return ((state >> 8) & 0xFFFFFF) / 16777216f;
        }
        for (var i = 0; i < particles.Length; i++)
        {
            // emitters 0/1 differ only by spin direction (-20..-40 vs +20..+40 deg/s).
            var spinSign = i < particles.Length / 2 ? -1f : 1f;
            particles[i].Duration = 0.6f + Next() * 0.6f;    // 60..120 source ticks
            particles[i].Phase = Next();
            particles[i].SpinDegPerSec = spinSign * (20f + Next() * 20f);
            particles[i].EndAlpha = 0.3f + Next() * 0.2f;
            particles[i].EndScale = 0.7f + Next() * 0.3f;
        }
        return particles;
    }
}
