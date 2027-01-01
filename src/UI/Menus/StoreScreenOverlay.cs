using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r67 Crazy Dave's Twiddydinkies store screen overlay, opened from the real main menu.
/// Layout and rules follow PvZ-Portable StoreScreen.cpp (GOTY reference; values cross-checked
/// against the 1.0.0.1051 asset/string pack):
///   background (day/night) -> car/hatchback (closed during 50-tick page flip) -> sign slide
///   -> page items (8 spots: row1 422+74*i @206, row2 372+74*i @310; hit 50x87)
///   -> coinbank (650,559) + coin balance -> prev/next + Page x of y -> MAIN MENU button -> modal dialogs.
/// Purchases are pure StoreRules mutations, then written to UserProfile and saved immediately
/// (UserProfileStore.Save); the menu's profile object stays the source of truth on reload.
/// </summary>
public partial class StoreScreenOverlay : Control
{
    // ---------------------------------------------------------------- public contract
    public StartupAssets Assets = null!;
    public StartupLocalization? Localization;
    public UserProfile? Profile;
    public Action? Closed;
    /// <summary>Original Opens on Store_BackgroundNight when a night board opened it; main-menu entry is day.</summary>
    public bool Night;
    /// <summary>r142: SeedChooserScreen_Store sets the Back label [STORE_BACK_TO_GAME] after opening the store.</summary>
    public bool OpenedFromChooser;
    // r137: IntroDialogue (partial StoreScreenOverlay.Dave.cs) is set by the AwardScreen store entry.

    /// <summary>Probe/test clock overrides; production leaves them null (local time).</summary>
    public Func<int>? UnixSecondsOverride;
    public Func<int>? DayNumberOverride;

    public const int StoreScreenWidth = 800;
    public const int StoreScreenHeight = 600;
    public const int ItemSize = 74;
    // R154 C: source wooden sign drop is 60 ticks; it must start together with the other
    // entrance elements (storeTime0), not after an extra50-tick delay. Input becomes ready
    // when that real opening animation completes; other Dave/hatch/prewarm timing untouched.
    public const int StoreOpenTicks = 60;
    // v1.0.28 C: 1051 StoreScreen::CanInteractWithButtons/UpdateMouse gate is mStoreTime >= 120
    // (the 60-tick constant above is only the sign-drop/UI-visible threshold).
    public const int StoreInteractTicks = 120;
    public const int StoreSignStartTicks = 0;
    public const int StoreSignDropTicks = 60;
    public const int HatchFlipTicks = 50;
    public static readonly Vector2 ItemRow1Origin = new(422f, 206f);
    public static readonly Vector2 ItemRow2Origin = new(372f, 310f);
    public static readonly Vector2 CoinBankPosition = new(650f, 559f);
    public static readonly Vector2 PageStringPosition = new(470f, 500f);
    public static readonly Rect2 BackButtonRect = new(366f, 512f, 138f, 80f);
    public static readonly Rect2 PrevButtonRect = new(252f, 402f, 96f, 75f);
    public static readonly Rect2 NextButtonRect = new(596f, 402f, 136f, 83f);
    private static readonly Rect2 DialogPanelRect = new(147f, 114f, 506f, 373f);

    public int Page => _page;
    public int StoreTimeTicks => _storeTimeTicks;
    public int HatchTicks => _hatchTicks;
    /// <summary>1051 StoreScreen::CanInteractWithButtons (StoreScreen.cpp 616-619):
    /// mStoreTime >= 120 && !mBubbleClickToContinue && mHatchTimer <= 0 && !mWaitForDialog.</summary>
    public bool CanInteractWithButtons => _dialog == null && _storeTimeTicks >= StoreInteractTicks &&
                                          _hatchTicks <= 0 && !_buttonsLocked && !_bubbleClickToContinue;
    public bool IsInteractive => CanInteractWithButtons;
    /// <summary>True when the catalog/profile shows more than one page (1051 IsPageShown(PLANT_UPGRADES)).</summary>
    public bool HasMultiplePages => StoreRules.GetVisiblePages(_catalog, _state).Count > 1;
    /// <summary>Prev/Next can be clicked now (multi-page store, 120-tick gate, no dialog/bubble/hatch/intro).</summary>
    public bool PrevNextInteractable => HasMultiplePages && CanInteractWithButtons;
    public StoreCatalog Catalog => _catalog;
    public StoreState State => _state;
    public UserProfile OwnedProfile => _profile;
    public bool HasDialog => _dialog != null;
    public string DialogTitle => _dialog?.Title ?? string.Empty;
    public string DialogBody => _dialog?.Body ?? string.Empty;
    public IReadOnlyList<string> DialogButtons => _dialog?.Buttons ?? Array.Empty<string>();
    public int DialogHoverButton => _dialogHover;
    public int HoverItemSlot => _hoverItemSlot;
    public int HoverChromeButton => _hoverChrome;
    public IReadOnlyList<int> VisiblePages => StoreRules.GetVisiblePages(_catalog, _state);

    public static Vector2 GetStorePosition(int spotIndex) => spotIndex <= 3
        ? ItemRow1Origin + new Vector2(ItemSize * spotIndex, 0f)
        : ItemRow2Origin + new Vector2(ItemSize * (spotIndex - 4), 0f);

    /// <summary>v1.1.8 v118-fonts: CN_V2 store price left edge (cell origin). Measured on the
    /// CN_V2 store page 2 reference: baseline pos.Y+85, cells stepped by cell_w (cn13 digits
    /// 8 px, comma 3 px), cell origin = floor(pos.X + 25 - width/2).</summary>
    public static float CnPriceOriginX(float posX, float cellWidth) =>
        MathF.Floor(posX + 25f - cellWidth * 0.5f);

    public static Rect2 GetItemClickRect(int spotIndex) => new(GetStorePosition(spotIndex), new Vector2(50f, 87f));

    public StoreItemDefinition? GetItemAtSlot(int slot) => _catalog.ItemAt(_page, slot);
    public StoreItemStatus GetStatus(StoreItemDefinition? item) =>
        StoreRules.GetStatus(_catalog, _state, item, TodayDayNumber(), zenGardenFull: false);
    public int GetCost(StoreItemDefinition item) => StoreRules.GetCost(_catalog, _state, item);

    public Rect2 GetDialogButtonRect(int index)
    {
        var rects = _dialog?.ButtonRects;
        return rects != null && index >= 0 && index < rects.Length ? rects[index] : default;
    }

    // ---------------------------------------------------------------- state
    private sealed class StoreDialog
    {
        public string Title = string.Empty;
        public string Body = string.Empty;
        public string[] Buttons = Array.Empty<string>();
        public Action<int>? OnChoice;
        public int CancelIndex;
        public int DefaultIndex;
        // r142: LawnDialog::CalcSize / Resize layout (auto-sized, stage-centred)
        public Rect2 Rect;
        public List<string> Lines = new();
        public Rect2[] ButtonRects = Array.Empty<Rect2>();
    }

    public int StoreDialogGraveSounds { get; private set; }
    public bool StoreDialogGraveSoundLoaded => _sndGraveButton != null;
    public Rect2 DialogRect => _dialog?.Rect ?? default;
    public IReadOnlyList<string> DialogLines => (IReadOnlyList<string>)_dialog?.Lines ?? Array.Empty<string>();
    public string StoreDialogFonts => $"title={_fontDialogTitle?.Name} body={_fontDialogBody?.Name} button={_fontDialogButton?.Name} hover={_fontDialogButtonHover?.Name}";

    private StoreCatalog _catalog = null!;
    private StoreState _state = null!;
    private UserProfile _profile = null!;
    private bool _chinese;
    private int _page;
    private int _storeTimeTicks;
    private double _tickAccumulator;
    private int _hatchTicks;
    private bool _hatchOpen = true;
    private int _hoverItemSlot = -1;
    private int _hoverChrome = -1; // 0 back, 1 prev, 2 next
    private int _pressedChrome = -1;
    private StoreDialog? _dialog;
    private int _dialogHover = -1;
    private int _dialogPressed = -1;
    private bool _closed;
    private bool _loggedClose;
    private static readonly Rect2 StoreScreenRect = new(0f, 0f, StoreScreenWidth, StoreScreenHeight);
    // r108: the store screen and its confirmation dialog are click-only: no DialogDrag state.

    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _itemIconTextures = new(StringComparer.OrdinalIgnoreCase);
    private Texture2D? _texBackground, _texBackgroundNight, _texCar, _texCarClosed, _texCarNight, _texCarClosedNight;
    private Texture2D? _texHatchbackOpen, _texSign, _texCoinBank, _texPriceTag, _texFlash;
    private MenuFont? _fontPrice, _fontBalance, _fontOverlay, _fontX5, _fontButton, _fontPage;
    // R143 original StoreScreen.cpp 430/436: FONT_HOUSEOFTERROR16 red wrapped centered for
    // COMING_SOON / SOLD_OUT. EN uses the real HouseofTerror16 glyph metrics with a white-mask
    // page conversion; zh uses the localized cn19 face with a dark outline for legibility.
    private MenuFont? _fontStatus;
    private MenuFont? _fontStatusOutline;
    private MenuFont? _fontDialogTitle, _fontDialogBody, _fontDialogButton, _fontDialogButtonHover;
    private float _labelScale = 1f;
    private AudioStream? _sndClick, _sndHatchOpen, _sndHatchClose, _sndGraveButton;
    private RuntimeSeedPacketRenderer? _packets;
    private AudioStream? _sndBleep;
    private StoreBackdropLayer? _backdrop;
    private ReanimPlayer? _dave;
    // R145: chooser entry pays the synchronous image/font/packet/sound load before switching
    // screens. _Ready reuses these prepared fields so AddChild no longer blocks the audio start.
    private bool _visualsWarmed;

    // ---------------------------------------------------------------- lifecycle
    /// <summary>R145 chooser prewarm: load the expensive immutable resources while the chooser
    /// is still the visible screen. _Ready then skips Load* and only builds the live tree.
    /// Safe/idempotent; profile-owned StoreState is still built fresh in _Ready.</summary>
    public void PrewarmVisuals()
    {
        if (_visualsWarmed) return;
        _catalog ??= StoreCatalog.LoadEmbedded();
        _chinese = Localization?.IsChinese == true;
        LoadFonts();
        LoadStrings();
        LoadTextures();
        LoadSounds();
        LoadPacketRenderer();
        _visualsWarmed = true;
    }

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(StoreScreenWidth, StoreScreenHeight);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3000;
        _catalog = StoreCatalog.LoadEmbedded();
        _profile = Profile ?? UserProfileStore.LoadOrCreate();
        Profile = _profile;
        _state = BuildState(_profile);
        _chinese = Localization?.IsChinese == true;
        // r137: only the car-key/Taco Award entry sets IntroDialogue before AddChild; v1.0.8 Zen
        // tutorial uses the same SetupForIntro path with dialog 2600 (Z:2380-2384).
        _introMode = IntroDialogue;
        if (!_visualsWarmed)
        {
            LoadFonts();
            LoadStrings();
            LoadTextures();
            LoadSounds();
            LoadPacketRenderer();
            _visualsWarmed = true;
        }
        _backdrop = new StoreBackdropLayer { Name = "Backdrop", DrawAction = DrawBackdrop };
        AddChild(_backdrop);
        TrySetupWide(); // r137: 16:9 backdrop + wide hatchback when the wide store overlay is installed
        CreateAdditiveHighlightLayer(); // r137: GOTY additive hover pass
        TryCreateDave();
        var pages = StoreRules.GetVisiblePages(_catalog, _state);
        _page = pages.Count > 0 ? pages[0] : 0;
        // v1.0.28: the Zen tutorial FERTILIZER=1005 grant and ZEN1 page are removed.
        ApplyConfiguredInitialPage(pages);
        if (_introMode)
        {
            // AwardScreen.cpp StartButtonPressed aLevel==25: ShowStoreScreen()->SetupForIntro(301).
            // r141: aLevel==35 taco -> SetupForIntro(601) via IntroDialogIndex; 301 stays default.
            SetupForIntro(IntroDialogIndex);
            EnsureStoreMusic();
        }
        GD.Print($"SHOP overlay ready profile={_profile.Name} level={_profile.Level} finished={_profile.AdventureFinished} " +
                 $"coins={_profile.Coins} pages=[{string.Join(",", pages)}] chinese={_chinese} packets={_packets != null} " +
                 $"intro={_introMode} wide={IsWideStore} art={WideArtKind} size={Size.X:0.###}x{Size.Y:0.###}");
    }

    public override void _ExitTree()
    {
        ShutdownStoreDave();
        if (!_closed)
        {
            _closed = true;
            Closed?.Invoke();
        }
    }

    private static StoreState BuildState(UserProfile profile)
    {
        var state = new StoreState
        {
            Coins = profile.Coins,
            Level = profile.Level,
            AdventureFinished = profile.AdventureFinished,
            PacketUpgrades = profile.Purchases,
            Purchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            Unlocks = new HashSet<string>(profile.Unlocks ?? new List<string>(), StringComparer.OrdinalIgnoreCase),
        };
        if (profile.StorePurchases != null)
            foreach (var pair in profile.StorePurchases)
                state.Purchases[pair.Key] = pair.Value;
        return state;
    }

    private int NowUnixSeconds() => UnixSecondsOverride != null
        ? UnixSecondsOverride()
        : (int)Math.Min(int.MaxValue, DateTimeOffset.Now.ToUnixTimeSeconds());

    private int TodayDayNumber() => DayNumberOverride != null
        ? DayNumberOverride()
        : StoreRules.DaysSince2000(DateTime.Now);

    // ---------------------------------------------------------------- asset loading
    private MenuFont? Font(string name) => _assetsMenu?.Font(name) ?? Assets.Font(name);

    private MenuAssets? _assetsMenu => Assets.MenuLayer;

    private void LoadFonts()
    {
        // v1.1.8 v118-fonts: 1051 StoreScreen.cpp 420 draws the price with FONT_BRIANNETOD12
        // (EN keeps it). The CN_V2 store reference (store page 2) renders the price with the
        // gdi42 font4 face = cn13: 6x10 digit ink, 8 px cell_w pitch, 3 px comma. cn12/cn13
        // here are the CN_V2 localized replacement for this one text (Almanac description
        // stays cn12). Store packet art itself never draws a cost (DrawCost=false).
        _fontPrice = _chinese ? Font("cn13") ?? Font("BrianneTod12") : Font("BrianneTod12");
        _fontBalance = Font("ContinuumBold14");
        // HouseofTerror20/16/28 render as solid black boxes with the current .fnt pages
        // (see LevelAssets comment); use the validated Dwarven/Brianne faces instead.
        // v1.1.8: 1051 StoreScreen.cpp 303/356/365/411/416 draw the slot text, "x5" and the red
        // COMING SOON / SOLD OUT status with FONT_HOUSEOFTERROR16. CN_V2's gdi42 renders that face
        // as font3 (cn36) at 1/2 scale with cell_w advances (verified in LevelScene messages and
        // StoreScreenOverlay.Dave style 2). EN keeps the existing Dw15 fallback (HouseofTerror16
        // is an outline-only page here).
        _fontOverlay = Font(_chinese ? "cn36" : "DwarvenTodcraft15");
        _fontX5 = Font(_chinese ? "cn36" : "DwarvenTodcraft15");
        // v1.1.8: 1051 StoreScreen.cpp:80 mBackButton->SetFont(FONT_HOUSEOFTERROR20); EN has only a
        // black-ink HouseofTerror20 page here (AlmanacOverlay.cs:299-302), so draw the same face
        // from HouseofTerror28 at 20/28 (the almanac plant-title precedent). CN keeps cn19
        // (1051 HouseofTerror20 role = cn19, same as the almanac plant title).
        _fontButton = _chinese ? Font("cn19") : (Font("HouseofTerror28") ?? Font("HouseofTerror20") ?? Font("BrianneTod32"));
        _fontPage = Font(_chinese ? "cn12" : "BrianneTod12");
        // r142 original LawnDialog fonts: DwarvenTodcraft24 header, DwarvenTodcraft15 body
        // (both Color E0BB62); LawnStoneButton->DrawStoneButton uses DwarvenTodcraft18GreenInset /
        // BrightGreenInset with a white label. CN keeps the established localized cn faces.
        // v1.1.8: 1051 LawnDialog CN typography (B31 / v1.1.7 ProfileDialogOverlay): header cn24b
        // * 24/26 (+10px left shift, baseline rel 107), body cn13 with the 1051 Dw15 24px line spacing.
        _fontDialogTitle = _chinese ? Font("cn24b") : Font("DwarvenTodcraft24");
        _fontDialogBody = _chinese ? Font("cn13") : Font("DwarvenTodcraft15");
        _fontDialogButton = _chinese ? Font("cn19") : Font("DwarvenTodcraft18GreenInset");
        _fontDialogButtonHover = _chinese ? _fontDialogButton : Font("DwarvenTodcraft18BrightGreenInset");
        if (_chinese)
        {
            // v1.1.8: 1051 FONT_HOUSEOFTERROR16 CN = gdi42 font3 (cn36) at 1/2, cell_w advances.
            _fontStatus = Font("cn36") ?? _fontDialogTitle ?? _fontDialogBody ?? _fontOverlay;
        }
        else
        {
            // Source FONT_HOUSEOFTERROR16: the generated default page is only the outline
            // silhouette (export sourcePage=HouseofTerror16Outline.png). Pair it with the
            // original fill page (_HouseofTerror16.png, local generated fill mask); draw the
            // silhouette in dark ink first and then the red fill glyphs on top.
            var fillFont = LoadWhiteMaskFont("HouseofTerror16", "HouseofTerror16_fill_page.png", luminanceAlpha: true);
            if (fillFont != null)
            {
                _fontStatus = fillFont;
                _fontStatusOutline = LoadWhiteMaskFont("HouseofTerror16");
                // v1.1.8: 1051 StoreScreen.cpp:303/356/365 draw the packet-upgrade slot text and
                // "x5" with FONT_HOUSEOFTERROR16 as well -> share the EN fill page here.
                _fontOverlay = fillFont;
                _fontX5 = fillFont;
            }
            else
            {
                // If the local generated fill page is absent, never tint the outline-only
                // default page (it would be a solid blob). Fall back to the legible UI face.
                _fontStatus = _fontOverlay;
                _fontStatusOutline = null;
            }
        }
        // EN back label is now the HouseofTerror20 face (via HouseofTerror28 @20/28), not BrianneTod32 @0.62.
        _labelScale = _chinese ? 1f : 20f / 28f;
    }

    private void LoadStrings()
    {
        try
        {
            var path = Path.Combine(Assets.RootPath, "text", "store_strings.json");
            if (!File.Exists(path))
            {
                GD.PushWarning("SHOP store_strings.json missing: using built-in English defaults");
                return;
            }
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var language = _chinese ? "zh" : "en";
            if (doc.RootElement.TryGetProperty(language, out var table) && table.ValueKind == JsonValueKind.Object)
                foreach (var property in table.EnumerateObject())
                    if (property.Value.ValueKind == JsonValueKind.String)
                        _strings[property.Name] = property.Value.GetString() ?? string.Empty;
            // R140: keep the loaded zh table. The earlier r142 English hard-overrides made
            // the Chinese shop show English Buy/Not-enough/More-slots dialogs even though the
            // shipped store_strings.json zh already has all six translations (plus Visit Tree).
            // T(key, EN fallback) still uses English defaults for missing keys (EN table, etc.).
            if (_chinese)
            {
                // v1.1.0 CN_V2 text audit: 1051 StoreScreen.cpp hardcodes the purchase-confirm
                // copy in Chinese (923-924: _S("买下这个物品？") / _S("你真的要买下这个物品吗？")),
                // the more-slots line (941: "你现在可以在每个关卡中选用%d个种子了！") and the
                // page label (490-503, CN_V2 reference README 123 + shop_open_04.png:
                // "第1页，共4页" with no spaces). The generated/untracked store_strings.json zh
                // row is a different localization (购买/确定/共 4 页, 携带) and the v1.0.24
                // workaround ("带上 %d 颗种子") was also not CN_V2. 选/用 are present in all
                // four cn*.fnt glyph sets (1543 glyphs; verified), so no glyph is lost.
                _strings["BUY_ITEM_HEADER"] = "买下这个物品？";
                _strings["BUY_ITEM"] = "你真的要买下这个物品吗？";
                _strings["NOW_YOU_CAN_CHOOSE_X_SEEDS"] = "你现在可以在每个关卡中选用%d个种子了！";
                // v1.1.0 CN_V2 LawStrings audit: NOT_ENOUGH_MONEY / CANNOT_AFFORD_ITEM /
                // MORE_SLOTS are absent from the original CN_V2 LawnStrings.txt; the CN_V2
                // exe carries these hardcoded literals instead (dumped at exe+0x26D718..):
                // title '    资金不足    ', body '你现在还买不起这个物品。\n去杀僵尸赚取更多钱币。'
                // (padding spaces trimmed; the port dialog centres its title itself).
                _strings["NOT_ENOUGH_MONEY"] = "资金不足";
                _strings["CANNOT_AFFORD_ITEM"] = "你现在还买不起这个物品。\n去杀僵尸赚取更多钱币。";
                _strings["MORE_SLOTS"] = "更多卡槽！";
                // CN_V2 LawnStrings.txt [STORE_PAGE] = '第{PAGE}页，共 {NUM_PAGES} 页' (with the
                // spaces exactly as in the original table; the earlier no-space form came
                // from a different community translation's screenshot, not CN_V2).
                _strings["STORE_PAGE"] = "第{PAGE}页，共 {NUM_PAGES} 页";
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("SHOP store_strings load failed: " + exception.Message);
        }
    }

    private string T(string key, string fallback) =>
        _strings.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value) ? value : fallback;

    /// <summary>R143: the AssetForge HouseofTerror16 page is pure-black alpha ink (RGB 0,0,0),
    /// so ordinary tinting multiplies to a black box. Keep the original FNT metrics/atlas
    /// rects and re-upload only the page with white RGB + original alpha; then the source red
    /// colour tint renders the genuine HouseofTerror16 letters. Scoped to this store font.</summary>
    private MenuFont? LoadWhiteMaskFont(string name, string? pageFile = null, bool luminanceAlpha = false)
    {
        var menu = _assetsMenu;
        var root = Assets?.RootPath;
        if (menu == null || string.IsNullOrWhiteSpace(root)) return null;
        var fnt = Path.Combine(root, "fonts", name + ".fnt");
        if (!File.Exists(fnt)) return null;
        string? pagePath = null;
        if (!string.IsNullOrWhiteSpace(pageFile))
        {
            pagePath = Path.Combine(root, "fonts", pageFile);
            if (!File.Exists(pagePath)) return null;
        }
        try
        {
            return MenuFont.Load(fnt, menu,
                luminanceAlpha ? c => new Color(1f, 1f, 1f, Math.Max(c.R, Math.Max(c.G, c.B)))
                               : c => new Color(1f, 1f, 1f, c.A), pagePath);
        }
        catch (Exception exception)
        {
            GD.PushWarning("SHOP white-mask font load failed " + name + ": " + exception.Message);
            return null;
        }
    }

    private void LoadTextures()
    {
        _texBackground = BaseTexture("images/Store_Background.jpg");
        _texBackgroundNight = BaseTexture("images/Store_BackgroundNight.jpg") ?? _texBackground;
        _texCar = MaskedBaseTexture("images/Store_Car.jpg", "images/Store_Car_.png");
        _texCarClosed = MaskedBaseTexture("images/Store_CarClosed.jpg", "images/Store_CarClosed_.png");
        _texCarNight = BaseTexture("images/Store_Car_night.png");
        _texCarClosedNight = BaseTexture("images/Store_CarClosed_night.png");
        _texHatchbackOpen = BaseTexture("images/Store_HatchbackOpen.png");
        _texSign = LocalizedTexture("images/Store_Sign.png");
        _texCoinBank = BaseTexture("images/coinbank.png");
        _texPriceTag = BaseTexture("images/Store_PriceTag.png");
        _texFlash = BaseTexture("images/SeedPacketFlash.png");
        _texBackground ??= BaseTexture("images/background1.jpg");
        _sndBleep = LoadOgg("bleep.ogg");
    }

    private void LoadSounds()
    {
        _sndClick = LoadOgg("buttonclick.ogg");
        _sndGraveButton = LoadOgg("gravebutton.ogg"); // LawnDialog::ButtonPress SOUND_GRAVEBUTTON
        _sndHatchOpen = LoadOgg("hatchback_open.ogg");
        _sndHatchClose = LoadOgg("hatchback_close.ogg");
    }

    private AudioStream? LoadOgg(string fileName)
    {
        var path = Path.Combine(Assets.RootPath, "sounds", fileName);
        if (!File.Exists(path))
            return null;
        try { return AudioStreamOggVorbis.LoadFromFile(path); }
        catch (Exception exception)
        {
            GD.PushWarning($"SHOP sound load failed {fileName}: {exception.Message}");
            return null;
        }
    }

    /// <summary>R142b: store art is read from the local HD texture mirror unconditionally when a
    /// matching mirror file exists, independent of the global MenuSettings.HdTextures toggle.
    /// This is scoped to StoreScreenOverlay only (menu/world/other screens keep their setting).
    /// Localized Chinese baked art still has priority via LocalizedTexture before this fallback.
    /// Missing mirrors fall back to the normal MenuAssets path, so partial HD packs stay safe.</summary>
    public int StoreHdTextureCount { get; private set; }
    public int StoreOriginalTextureCount { get; private set; }
    public int StoreHdFailedTextureCount { get; private set; }

    private Texture2D? BaseTexture(string relative)
    {
        if (_textures.TryGetValue(relative, out var cached))
            return cached;
        Texture2D? texture = null;
        var root = Assets?.RootPath;
        if (!string.IsNullOrWhiteSpace(root) && !string.IsNullOrWhiteSpace(relative))
        {
            try
            {
                var fullPath = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                var hdPath = HdTexturePack.ResolveUnderIfEnabled(true, root, fullPath);
                if (!string.IsNullOrWhiteSpace(hdPath) && File.Exists(hdPath))
                {
                    var image = Image.LoadFromFile(hdPath);
                    if (image != null && !image.IsEmpty())
                    {
                        texture = ImageTexture.CreateFromImage(image);
                        StoreHdTextureCount++;
                    }
                    else
                    {
                        StoreHdFailedTextureCount++;
                        GD.PushWarning("SHOP store HD texture empty: " + hdPath);
                    }
                }
            }
            catch (Exception exception)
            {
                StoreHdFailedTextureCount++;
                GD.PushWarning("SHOP store HD texture failed: " + relative + ": " + exception.Message);
            }
        }
        if (texture == null)
        {
            texture = _assetsMenu?.Texture(relative);
            if (texture != null) StoreOriginalTextureCount++;
        }
        _textures[relative] = texture;
        return texture;
    }

    private Texture2D? LocalizedTexture(string relative)
    {
        var texture = Localization?.Texture(relative) ?? BaseTexture(relative);
        return texture;
    }

    private Texture2D? ItemTexture(string relative)
    {
        if (_itemIconTextures.TryGetValue(relative, out var cached))
            return cached;
        Texture2D? texture;
        if (relative.StartsWith("reanim:", StringComparison.OrdinalIgnoreCase))
        {
            var path = Path.Combine(Assets.RootPath, "reanim", "textures", "reanim",
                relative["reanim:".Length..]);
            texture = _assetsMenu?.TextureAbsolute(path);
        }
        else
        {
            // R142b: HD mirror covers Store_PacketUpgrade / AquariumGardenIcon / TreeOfWisdomIcon
            // and other store icons through the same store-local override; missing ones fall back.
            texture = BaseTexture("images/" + relative);
        }
        _itemIconTextures[relative] = texture;
        return texture;
    }

    /// <summary>Original Store_Car.jpg/Store_CarClosed.jpg are color RGB and the matching _.png is the alpha mask.</summary>
    private Texture2D? MaskedBaseTexture(string colorRelative, string maskRelative)
    {
        // R142b: the HD mirror also carries Store_Car/Store_CarClosed RGB + alpha-mask PNGs;
        // load both through the store-local HD-preferred BaseTexture cache.
        var color = BaseTexture(colorRelative);
        var mask = BaseTexture(maskRelative);
        if (color == null || mask == null)
            return null;
        var colorImage = color.GetImage();
        var maskImage = mask.GetImage();
        if (colorImage == null || maskImage == null)
            return null;
        colorImage.Convert(Image.Format.Rgba8);
        maskImage.Convert(Image.Format.Rgba8);
        if (colorImage.GetWidth() != maskImage.GetWidth() || colorImage.GetHeight() != maskImage.GetHeight())
            return null;
        var width = colorImage.GetWidth();
        var height = colorImage.GetHeight();
        var colorBytes = colorImage.GetData();
        var maskBytes = maskImage.GetData();
        for (var i = 0; i + 3 < colorBytes.Length && i + 3 < maskBytes.Length; i += 4)
        {
            var alpha = Math.Max(maskBytes[i], Math.Max(maskBytes[i + 1], maskBytes[i + 2]));
            colorBytes[i + 3] = (byte)alpha;
        }
        var composited = Image.CreateFromData(width, height, false, Image.Format.Rgba8, colorBytes);
        return ImageTexture.CreateFromImage(composited);
    }

    private void LoadPacketRenderer()
    {
        try
        {
            var levelAssets = new LevelAssets(Assets.RootPath);
            var data = GameDataLoader.LoadEmbedded();
            _packets = new RuntimeSeedPacketRenderer(levelAssets, data);
        }
        catch (Exception exception)
        {
            GD.PushWarning("SHOP seed packet renderer unavailable: " + exception.Message);
            _packets = null;
        }
    }

    // ---------------------------------------------------------------- ticking / lifecycle
    public override void _Process(double delta)
    {
        if (_dialog == null)
        {
            _tickAccumulator += delta * 100.0;
            var guard = 0;
            while (_tickAccumulator >= 1.0 && guard++ < 20)
            {
                _tickAccumulator -= 1.0;
                Tick();
            }
        }
        else
        {
            // Original StoreScreen::Update calls UpdateCrazyDave() before its mWaitForDialog
            // early return: Dave keeps breathing/blinking under a purchase confirmation.
            _daveOnlyAccumulator += (float)(delta * 100.0);
            var daveGuard = 0;
            while (_daveOnlyAccumulator >= 1f && daveGuard++ < 20)
            {
                _daveOnlyAccumulator -= 1f;
                AdvanceStoreDaveTick();
                // StoreScreen::Update updates mCoins before the mWaitForDialog early return.
                AdvanceTacoDiamond();
            }
        }
        if (_introMode)
            EnsureStoreMusic(); // MakeSureMusicIsPlaying(CRAZY_DAVE_MAIN_THEME) once per update
        _backdrop?.QueueRedraw();
        _additiveLayer?.QueueRedraw();
        QueueRedraw();
    }

    private void TryCreateDave() => InitializeStoreDaveView();

    /// <summary>Probe helper: run N deterministic 100 Hz store ticks without wall-clock waiting.</summary>
    public void DevAdvanceTicks(int count)
    {
        for (var i = 0; i < count; i++)
            Tick();
        _backdrop?.QueueRedraw();
        _additiveLayer?.QueueRedraw();
        QueueRedraw();
    }

    private void Tick()
    {
        // Original StoreScreen::Update: UpdateCrazyDave() first; while Dave is still OFF or
        // ENTERING the store clock does not advance (mStoreTime stays 0).
        AdvanceStoreDaveTick();
        // Original StoreScreen::Update: the mCoins loop runs right after UpdateCrazyDave and
        // before the mWaitForDialog return; coins tick at 100 Hz like the store clock.
        AdvanceTacoDiamond();
        if (_davePhase == DavePhase.Off || _davePhase == DavePhase.Entering)
            return;
        _storeTimeTicks++;
        if (_hatchTicks > 0)
        {
            _hatchTicks--;
            if (_hatchTicks == 0)
            {
                _hatchOpen = true;
                _buttonsLocked = false; // EnableButtons(true) at mHatchTimer == 0
                if (!_hatchOpenSoundPlayed)
                    PlaySfx(_sndHatchOpen);
                _hatchOpenSoundPlayed = false;
                GD.Print($"SHOP hatch timer 0 -> open=true buttonsLocked={_buttonsLocked} tick={_storeTimeTicks}");
            }
        }
        else if (_startDialog != -1 && !_startDialogIssued)
        {
            // else if (mStartDialog != -1) { SetBubbleText(mStartDialog, 0, true); mStartDialog = -1; }
            var dialogIndex = _startDialog;
            _startDialog = -1;
            _startDialogIssued = true;
            SetStoreDaveBubble(dialogIndex, 0, true);
        }
        else if (!_bubbleClickToContinue)
        {
            if (_bubbleCountDown > 0)
            {
                _bubbleCountDown--;
                if (_bubbleCountDown == 0)
                {
                    // Original: if any CRAZY_DAVE_* foley is still playing keep a 1-tick hold;
                    // otherwise CrazyDaveStopTalking(). (Do not stop the voice at 0 directly.)
                    if (StoreDaveVoicePlaying)
                        _bubbleCountDown = 1;
                    else
                        StopStoreDaveTalking();
                }
            }
            else
            {
                // Ambient chatter: mAmbientSpeechCountDown-- only while no bubble countdown runs.
                _ambientSpeechCountDown--;
                if (_ambientSpeechCountDown <= 0)
                {
                    var pick = PickAmbientStoreDaveMessage();
                    _previousAmbientSpeechIndex = pick;
                    SetStoreDaveBubble(pick, 800, false);
                    _ambientSpeechCountDown = 500 + (int)(NextStoreDaveRandom() % 501u); // RandRangeInt(500,1000)
                    GD.Print($"SHOP dave ambient pick={pick} previous={_previousAmbientSpeechIndex} nextCountdown={_ambientSpeechCountDown} " +
                             $"finished={_state.AdventureFinished}");
                }
            }
        }
        // Original UpdateMouse() is called at the end of Update, after the bubble/ambient block.
        UpdateStoreMouse();
    }

    private void PlaySfx(AudioStream? stream)
    {
        if (stream == null)
            return;
        AudioDirector.Instance?.PlaySfx(stream);
    }

    // ---------------------------------------------------------------- input
    public override bool _HasPoint(Vector2 point) => true;

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            // r108: click-only store again — no drag branch, hover is read at the plain pointer.
            HandleStorePointer(@event, motion.Position);
            return;
        }
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            HandleStorePointer(@event, mouse.Position);
            AcceptEvent();
        }
    }

    /// <summary>r137: shared pointer pipeline for the root and the wide left side-band forwarder.
    /// 'point' is always in this overlay's original 800-stage logical coordinates.</summary>
    internal void HandleStorePointer(InputEvent @event, Vector2 point)
    {
        if (@event is InputEventMouseMotion)
        {
            UpdateHover(point);
            QueueRedraw();
            return;
        }
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            if (mouse.Pressed)
                OnPointerDown(point);
            else
                OnPointerUp(point);
            UpdateHover(point);
            QueueRedraw();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (key.Keycode == Key.Escape)
        {
            if (_dialog != null)
                ResolveDialog(_dialog.CancelIndex);
            else if (_hatchTicks <= 0 || _introMode)
                CloseStore(); // StoreScreen::KeyDown: ESC = ButtonDepress(Back) even while click-to-continue
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_bubbleClickToContinue && key.Keycode is Key.Space or Key.Enter or Key.KpEnter)
        {
            // StoreScreen::KeyDown: mBubbleClickToContinue && (SPACE || RETURN) -> AdvanceCrazyDaveDialog()
            AdvanceStoreDaveDialogue();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_dialog != null && key.Keycode is Key.Enter or Key.KpEnter or Key.Space)
        {
            ResolveDialog(_dialog.DefaultIndex);
            GetViewport().SetInputAsHandled();
        }
    }

    private int HitChromeButton(Vector2 point)
    {
        if (_buttonsLocked || _bubbleClickToContinue)
            return -1;
        if (BackButtonRect.HasPoint(point) && _hatchTicks <= 0)
            return 0;
        // 1051 UpdateMouse (StoreScreen.cpp 531) / CanInteractWithButtons (616-619): Prev/Next
        // interaction starts at mStoreTime >= 120 and is blocked while bubble/hatch/dialog.
        if (_storeTimeTicks >= StoreInteractTicks && _dialog == null && _hatchTicks <= 0 &&
            StoreRules.GetVisiblePages(_catalog, _state).Count > 1)
        {
            if (PrevButtonRect.HasPoint(point))
                return 1;
            if (NextButtonRect.HasPoint(point))
                return 2;
        }
        return -1;
    }

    private int HitItemSlot(Vector2 point)
    {
        if (_buttonsLocked || _bubbleClickToContinue || _storeTimeTicks < StoreInteractTicks || _hatchTicks > 0)
            return -1;
        for (var slot = 0; slot < 8; slot++)
        {
            var item = _catalog.ItemAt(_page, slot);
            if (item == null)
                continue;
            if (GetStatus(item) == StoreItemStatus.Unavailable)
                continue;
            if (GetItemClickRect(slot).HasPoint(point))
                return slot;
        }
        return -1;
    }

    private int HitDialogButton(Vector2 point)
    {
        var buttons = _dialog?.Buttons ?? Array.Empty<string>();
        for (var i = 0; i < buttons.Length; i++)
            if (GetDialogButtonRect(i).HasPoint(point))
                return i;
        return -1;
    }

    private void UpdateHover(Vector2 point)
    {
        _lastPointerLocal = point; // StoreScreen::UpdateMouse samples the last mouse position each tick
        if (_dialog != null)
        {
            _hoverItemSlot = -1;
            _hoverChrome = -1;
            _dialogHover = HitDialogButton(point);
            return;
        }
        _dialogHover = -1;
        if (_buttonsLocked || _bubbleClickToContinue)
        {
            _hoverChrome = -1; // StoreScreen::UpdateMouse returns early while click-to-continue
            _hoverItemSlot = -1;
            return;
        }
        _hoverChrome = _storeTimeTicks >= StoreOpenTicks ? HitChromeButton(point) : -1;
        _hoverItemSlot = _hoverChrome >= 0 ? -1 : HitItemSlot(point);
    }

    private void OnPointerDown(Vector2 point)
    {
        if (_dialog != null)
        {
            _dialogPressed = HitDialogButton(point);
            // LawnDialog::ButtonPress -> PlaySample(SOUND_GRAVEBUTTON) on mouse press.
            if (_dialogPressed >= 0)
            {
                PlaySfx(_sndGraveButton);
                StoreDialogGraveSounds++;
            }
            return;
        }
        if (_introMode && _bubbleClickToContinue)
        {
            // StoreScreen::MouseDown: any click advances Dave while a click-to-continue bubble is up.
            AdvanceStoreDaveDialogue();
            return;
        }
        if (_buttonsLocked || _storeTimeTicks < StoreOpenTicks || _hatchTicks > 0)
            return;
        _pressedChrome = HitChromeButton(point);
        if (_pressedChrome >= 0)
            return;
        var slot = HitItemSlot(point);
        if (slot >= 0)
            OnItemClicked(slot);
    }

    private void OnPointerUp(Vector2 point)
    {
        if (_dialog != null)
        {
            var pressed = _dialogPressed;
            _dialogPressed = -1;
            if (pressed >= 0 && pressed == HitDialogButton(point))
                ResolveDialog(pressed);
            return;
        }
        var chrome = _pressedChrome;
        _pressedChrome = -1;
        if (chrome >= 0 && !_buttonsLocked && !_bubbleClickToContinue && _storeTimeTicks >= StoreOpenTicks && _hatchTicks <= 0 && chrome == HitChromeButton(point))
            OnChromePressed(chrome);
    }

    private void OnChromePressed(int chrome)
    {
        if (chrome == 0)
        {
            PlaySfx(_sndClick);
            CloseStore();
        }
        else if (chrome == 1)
            ChangePage(false);
        else if (chrome == 2)
            ChangePage(true);
    }

    private void ChangePage(bool forward)
    {
        if (_dialog != null || _hatchTicks > 0 || _buttonsLocked || _bubbleClickToContinue ||
            _storeTimeTicks < StoreInteractTicks)
            return;
        var next = StoreRules.StepVisiblePage(_catalog, _state, _page, forward);
        // StoreScreen::ButtonDepress Prev/Next: mBubbleCountDown=0; CrazyDaveStopTalking(); then hatch close.
        StopStoreDaveTalking();
        _bubbleCountDown = 0;
        _page = next;
        _hoverItemSlot = -1;
        _hatchTicks = HatchFlipTicks;
        _hatchOpen = true;
        PlaySfx(_sndHatchClose);
        GD.Print($"SHOP page flip -> {_page + 1} hatchTicks={_hatchTicks}");
    }

    private void OnItemClicked(int slot)
    {
        if (_dialog != null || _buttonsLocked || _bubbleClickToContinue || _storeTimeTicks < StoreInteractTicks || _hatchTicks > 0)
            return;
        var item = _catalog.ItemAt(_page, slot);
        if (item == null)
            return;
        var status = GetStatus(item);
        if (status != StoreItemStatus.Available)
            return;
        var cost = GetCost(item);
        GD.Print($"SHOP item click {item.Id} cost={cost} coins={_state.Coins}");
        // StoreScreen::PurchaseItem first lines (both branches): mBubbleCountDown=0; CrazyDaveStopTalking();
        StopStoreDaveTalking();
        _bubbleCountDown = 0;
        if (_state.Coins < cost)
        {
            // DIALOG_NOT_ENOUGH_MONEY, BUTTONS_FOOTER: title/body are GetString(...,"EN fallback").
            // Original: no click sample here; the dialog's footer stone button is the only sound.
            ShowDialog(T("NOT_ENOUGH_MONEY", "Not enough money"),
                T("CANNOT_AFFORD_ITEM", "You can't afford this item yet. Earn more coins by killing zombies!"),
                new[] { T("DIALOG_BUTTON_OK", "OK") },
                _ => { }, cancelIndex: 0, defaultIndex: 0);
            return;
        }
        var captured = item;
        // LawnDialog BUTTONS_YES_NO: mLawnYesButton = left button, mLawnNoButton = right.
        ShowDialog(T("BUY_ITEM_HEADER", "Buy this item?"),
            T("BUY_ITEM", "Are you sure you want to buy this item?"),
            new[] { T("DIALOG_BUTTON_YES", "YES"), T("DIALOG_BUTTON_NO", "NO") },
            choice =>
            {
                if (choice == 0)
                    ConfirmPurchase(captured);
            }, cancelIndex: 1, defaultIndex: 0);
    }

    // StoreScreen::PurchaseItem: the 9 premium plants are store item ids PLANT_*; the profile
    // Unlock list (and SeedChooser) stores their SeedType.PlantId spelling.
    private static readonly Dictionary<string, string> StorePremiumPlantSeeds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PLANT_GATLINGPEA"] = "GATLING_PEA", ["PLANT_TWINSUNFLOWER"] = "TWIN_SUNFLOWER", ["PLANT_GLOOMSHROOM"] = "GLOOM_SHROOM",
        ["PLANT_CATTAIL"] = "CATTAIL", ["PLANT_WINTERMELON"] = "WINTER_MELON", ["PLANT_GOLD_MAGNET"] = "GOLD_MAGNET",
        ["PLANT_SPIKEROCK"] = "SPIKEROCK", ["PLANT_COBCANNON"] = "COB_CANNON", ["PLANT_IMITATER"] = "IMITATER",
    };

    private static bool IsPremiumPlant(string itemId) => StorePremiumPlantSeeds.ContainsKey(itemId);

    private bool AllPremiumPlantsOwned() => StorePremiumPlantSeeds.Values.All(id => _state.Unlocks.Contains(id));

    private void ShowDialog(string title, string body, string[] buttons, Action<int> onChoice, int cancelIndex, int defaultIndex)
    {
        _dialog = new StoreDialog
        {
            Title = title, Body = body, Buttons = buttons, OnChoice = onChoice,
            CancelIndex = cancelIndex, DefaultIndex = defaultIndex,
        };
        LayoutStoreDialog(_dialog);
        _dialogHover = -1;
        _dialogPressed = -1;
    }

    private void ResolveDialog(int index)
    {
        var dialog = _dialog;
        if (dialog == null)
            return;
        if (index < 0 || index >= dialog.Buttons.Length)
            return;
        _dialog = null;
        _dialogHover = -1;
        _dialogPressed = -1;
        // No sample here: ButtonWidget played SOUND_GRAVEBUTTON when the press began; keyboard
        // confirm (LawnDialog::KeyDown -> ButtonDepress) is silent in the original.
        dialog.OnChoice?.Invoke(index);
    }

    private void ConfirmPurchase(StoreItemDefinition item)
    {
        var result = StoreRules.ApplyPurchase(_catalog, _state, item.Id, NowUnixSeconds(), TodayDayNumber(), zenGardenFull: false);
        if (!result.Success)
        {
            GD.PushWarning($"SHOP purchase rejected item={item.Id} outcome={result.Outcome}");
            return;
        }
        if (!PersistResult(result))
            return;
        GD.Print($"SHOP purchased {item.Id} cost={result.Cost} coins={_state.Coins} stored={result.StoredValue}");
        // StoreScreen::PurchaseItem post-success barks: FIRSTAID -> 3400; all nine premium
        // plants owned after this purchase -> 4000 (SetBubbleText(...,800,false)).
        if (string.Equals(item.Id, "FIRSTAID", StringComparison.OrdinalIgnoreCase))
            SetStoreDaveBubble(3400, 800, false);
        if (IsPremiumPlant(item.Id) && AllPremiumPlantsOwned())
            SetStoreDaveBubble(4000, 800, false);
        if (result.NewPacketUpgradeTier >= 0)
        {
            var template = T("NOW_YOU_CAN_CHOOSE_X_SEEDS", "Now you can choose to take %d seeds with you per level!");
            var slots = 6 + result.NewPacketUpgradeTier;
            var body = template.Replace("%d", slots.ToString(CultureInfo.InvariantCulture))
                .Replace("{SLOTS}", slots.ToString(CultureInfo.InvariantCulture));
            ShowDialog(T("MORE_SLOTS", "More slots!"), body, new[] { T("DIALOG_BUTTON_OK", "OK") },
                _ => { }, cancelIndex: 0, defaultIndex: 0);
        }
        // v1.0.28: TREE_OF_WISDOM is no longer sold; the Visit Tree dialog branch is removed.
    }

    private bool PersistResult(StorePurchaseResult result)
    {
        // The wallet debit uses the r66 UserProfileStore.TrySpendCoins API; StoreRules already
        // applied the same cost + inventory mutation to _state (both views started equal).
        if (!UserProfileStore.TrySpendCoins(_profile, result.Cost))
        {
            GD.PushError($"SHOP wallet rejected debit cost={result.Cost} profileCoins={_profile.Coins}; rolling back in-memory state");
            _state = BuildState(_profile);
            return false;
        }
        if (_profile.Coins != _state.Coins)
        {
            GD.PushError($"SHOP wallet/state divergence after debit: wallet={_profile.Coins} state={_state.Coins}");
            _state = BuildState(_profile);
            return false;
        }
        _profile.Purchases = _state.PacketUpgrades;
        _profile.StorePurchases = new Dictionary<string, int>(_state.Purchases, StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(result.UnlockedPlantId) &&
            !_profile.Unlocks.Any(existing => string.Equals(existing, result.UnlockedPlantId, StringComparison.OrdinalIgnoreCase)))
            _profile.Unlocks.Add(result.UnlockedPlantId!);
        // v1.0.28: Zen purchase side effects (potted Marigold, TREE_OF_WISDOM) are removed.
        UserProfileStore.Save(_profile);
        // Save() normalizes the record in place; mirror any normalized values back into the live state.
        _state.Coins = _profile.Coins;
        _state.PacketUpgrades = _profile.Purchases;
        _state.Purchases = new Dictionary<string, int>(_profile.StorePurchases, StringComparer.OrdinalIgnoreCase);
        _state.Unlocks = new HashSet<string>(_profile.Unlocks, StringComparer.OrdinalIgnoreCase);
        return true;
    }

    public void CloseStore()
    {
        if (_closed)
            return;
        if (_dialog != null)
        {
            _dialog = null;
            return;
        }
        _closed = true;
        ShutdownStoreDave();
        Closed?.Invoke();
        QueueFree();
    }

    /// <summary>Test/probe helper: close regardless of an open dialog (never used by pointer flow).</summary>
    public void ForceCloseStore()
    {
        if (_closed)
            return;
        _closed = true;
        _dialog = null;
        ShutdownStoreDave();
        Closed?.Invoke();
        QueueFree();
    }

    // ---------------------------------------------------------------- drawing
    /// <summary>Backdrop layer draw: background, car/hatchback, sign slide (Dave reanim rides this layer).</summary>
    private void DrawBackdrop(CanvasItem canvas)
    {
        if (_catalog == null)
            return;
        var screen = new Rect2(0f, 0f, StoreScreenWidth, StoreScreenHeight);
        if (IsWideStore)
        {
            // r137: validated 1066x600 wide backdrop over the full visible span (-offsetX..800+offsetX).
            DrawWideStoreBackground(canvas);
        }
        else
        {
            var background = Night ? _texBackgroundNight : _texBackground;
            if (background != null)
                canvas.DrawTextureRect(background, screen, false, Colors.White);
            else
                canvas.DrawRect(screen, new Color(0.24f, 0.45f, 0.55f));
        }

        DrawCar(canvas);

        // R154 C: keep the original 60-tick smoothstep drop speed/duration, but align its
        // start with the other entrance elements at storeTime0 (was late ticks50..110).
        var signT = Mathf.Clamp((_storeTimeTicks - StoreSignStartTicks) / (float)StoreSignDropTicks, 0f, 1f);
        var signEase = signT * signT * (3f - 2f * signT);
        var signY = Mathf.Lerp(-150f, 0f, signEase);
        if (_texSign != null)
            canvas.DrawTexture(_texSign, new Vector2(285f, signY), Colors.White);

        // r137: DrawCrazyDave draws the speech bubble before the Dave reanim (which is the
        // _backdrop child StoreDave, drawn after this method).
        DrawStoreDaveBubble(canvas);
    }

    public override void _Draw()
    {
        if (_catalog == null)
            return;
        if (_hatchTicks == 0 && _hatchOpen)
            for (var slot = 0; slot < 8; slot++)
            {
                var item = _catalog.ItemAt(_page, slot);
                if (item != null)
                    DrawItem(slot, item);
            }

        DrawCoinBank();
        DrawChrome();
        if (_dialog != null)
        {
            // r142: original LawnDialog modal draws only the dialog (Sexy modal widgets do NOT
            // dim the screen). The auto-sized stone dialog is centred on the 800 stage.
            DrawDialog(_dialog);
        }
        // StoreScreen::DrawOverlay (reference 525-533): the store-owned mCoins draw after the
        // store root/dialog. Only the taco diamond coin exists here; its reanim is the ZIndex 3 child.
        DrawTacoDiamondCoinOverlay(this);
    }

    private void DrawCar(CanvasItem canvas)
    {
        if (DrawWideCar(canvas))
            return; // r137: 16:9 hatchback (day/night, open/closed overlay layers)
        var open = _hatchTicks == 0 && _hatchOpen;
        if (open)
        {
            if (_texCar != null)
                canvas.DrawTexture(_texCar, new Vector2(196f, 138f), Colors.White);
            if (_texHatchbackOpen != null)
                canvas.DrawTexture(_texHatchbackOpen, new Vector2(299f, 0f), Colors.White);
            if (Night && _texCarNight != null)
                canvas.DrawTexture(_texCarNight, new Vector2(688f, 193f), Colors.White);
        }
        else
        {
            if (_texCarClosed != null)
                canvas.DrawTexture(_texCarClosed, new Vector2(196f, 138f), Colors.White);
            if (Night && _texCarNight != null)
                canvas.DrawTexture(_texCarNight, new Vector2(688f, 193f), Colors.White);
            if (Night && _texCarClosedNight != null)
                canvas.DrawTexture(_texCarClosedNight, new Vector2(337f, 187f), Colors.White);
        }
    }

    private void DrawCoinBank()
    {
        if (_texCoinBank != null)
            DrawTexture(_texCoinBank, CoinBankPosition, Colors.White);
        var label = CoinRules.GetMoneyString(_state.Coins);
        _fontBalance?.DrawRightTop(this, label,
            new Vector2(CoinBankPosition.X + 116f, CoinBankPosition.Y + 8f), 1f,
            new Color(180f / 255f, 255f / 255f, 90f / 255f));
    }

    private void DrawChrome()
    {
        var pages = StoreRules.GetVisiblePages(_catalog, _state);
        var multi = pages.Count > 1;
        var enabled = _hatchTicks <= 0 && _dialog == null && _storeTimeTicks >= StoreInteractTicks && !_buttonsLocked;
        // v1.0.28 C (1051 StoreScreen.cpp 114-120 + ButtonWidget/NewLawnButton draw):
        // mDisabledImage = STORE_*BUTTONDISABLED + SetDisabled(true) is applied in the ctor
        // ONLY when !IsPageShown(PLANT_UPGRADES) — the one-page shop. Those profiles therefore
        // see the red tail-light disabled art; a multi-page shop (SLOT_UPGRADES +
        // PLANT_UPGRADES) has no disabled image, so ButtonWidget::Draw falls through to the
        // normal PREV/NEXT art from the first frame, including Dave entrance / intro / hatch
        // flips. Hover and clicks are separately gated by CanInteractWithButtons (120 ticks).
        if (!multi)
        {
            var disabledPrev = BaseTexture("images/Store_PrevButtonDisabled.png");
            var disabledNext = BaseTexture("images/Store_NextButtonDisabled.png");
            if (disabledPrev != null)
                DrawTexture(disabledPrev, PrevButtonRect.Position, Colors.White);
            if (disabledNext != null)
                DrawTexture(disabledNext, NextButtonRect.Position, Colors.White);
        }
        else
        {
            DrawChromeButton(1, PrevButtonRect, "images/Store_PrevButton", "images/Store_PrevButtonHighlight");
            DrawChromeButton(2, NextButtonRect, "images/Store_NextButton", "images/Store_NextButtonHighlight");
        }

        if (multi && !_buttonsLocked && _hatchTicks <= 0)
        {
            // 1051 Draw 490-503: the label only exists while mPrevButton is enabled; its
            // ordinal is the visible-page position, not the raw catalog index.
            var pageOrdinal = pages.IndexOf(_page) + 1;
            if (pageOrdinal <= 0) pageOrdinal = 1;
            var label = T("STORE_PAGE", "Page {PAGE} of {NUM_PAGES}")
                .Replace("{PAGE}", pageOrdinal.ToString(CultureInfo.InvariantCulture))
                .Replace("{NUM_PAGES}", pages.Count.ToString(CultureInfo.InvariantCulture));
            _fontPage?.DrawCentered(this, label, PageStringPosition, 1f, new Color(80f / 255f, 80f / 255f, 80f / 255f));
        }

        // Back button is drawn in every state except while a modal dialog is up (dialog covers it).
        var hovered = _hoverChrome == 0 && enabled;
        var pressed = _pressedChrome == 0 && hovered;
        Texture2D? back = null;
        if (pressed)
            back = BaseTexture("images/Store_MainMenuButtonDown.png");
        back ??= hovered ? BaseTexture("images/Store_MainMenuButtonHighlight.png") : BaseTexture("images/Store_MainMenuButton.png");
        var tint = enabled || _dialog != null ? Colors.White : new Color(1f, 1f, 1f, 0.75f);
        if (back != null)
            DrawTexture(back, BackButtonRect.Position, tint);
        else
            DrawRect(BackButtonRect, new Color(0.24f, 0.3f, 0.46f));
        var labelColor = hovered
            ? new Color(167f / 255f, 192f / 255f, 235f / 255f)
            : new Color(98f / 255f, 153f / 255f, 235f / 255f);
        var center = BackButtonRect.Position + BackButtonRect.Size * 0.5f + new Vector2(-7f + (pressed ? 2f : 0f), 1f);
        // Z:2385 and SeedChooserScreen:747 both set [STORE_BACK_TO_GAME] even when the
        // store uses SetupForIntro (Zen tutorial 2600 / chooser); Award intros keep NEXT LEVEL.
        var backKey = BackButtonLabelKey;
        var backLabel = backKey == "STORE_NEXT_LEVEL_BUTTON"
            ? GetStoreLore(backKey, "NEXT LEVEL")
            : T(backKey, backKey == "STORE_BACK_TO_GAME" ? "GO BACK" : "MAIN MENU");
        _fontButton?.DrawCentered(this, backLabel, center, _labelScale, labelColor);
    }

    private void DrawChromeButton(int id, Rect2 rect, string normalBase, string highlightBase)
    {
        var hovered = CanInteractWithButtons && _hoverChrome == id;
        var pressed = _pressedChrome == id && hovered;
        var suffix = (hovered || pressed) ? highlightBase : normalBase;
        var texture = LocalizedTexture(suffix + ".png") ?? BaseTexture(suffix + ".png");
        if (texture != null)
            DrawTexture(texture, rect.Position, Colors.White);
    }

    private void DrawItem(int slot, StoreItemDefinition item)
    {
        var status = GetStatus(item);
        if (status == StoreItemStatus.Unavailable)
            return;
        var pos = GetStorePosition(slot);
        DrawItemIcon(item, pos);
        if (_texPriceTag != null)
            DrawTexture(_texPriceTag, new Vector2(pos.X - 3f, pos.Y + 70f), Colors.White);
        var costLabel = CoinRules.GetMoneyString(GetCost(item));
        // EN 1051 StoreScreen.cpp 420: aPosX+23, aPosY+85 baseline, FONT_BRIANNETOD12, black,
        // DS_ALIGN_CENTER. MenuFont.DrawCentered centres the measured glyph box, and
        // BrianneTod12 digit ink is centred 5.5 px above the baseline => (pos+23, pos+80) is
        // the same glyph placement (0.5 px rounding).
        // CN_V2 (store page 2 reference): cn13 at cell_w 8 (comma 3), baseline pos+85, cell
        // origin floor(pos+25 - width/2). "$7500" => 427 for pos 422; "$10,000" => 569 for
        // pos 570; row-2 "$30,000"/"$2000" => 371/451 for 372/446 (all measured).
        if (string.Equals(_fontPrice?.Name, "cn13", StringComparison.Ordinal))
        {
            var cnWidth = CnV2FontText.Measure(_fontPrice!, costLabel, 1f);
            var cnOriginX = CnPriceOriginX(pos.X, cnWidth);
            var cnBounds = _fontPrice!.InkBounds(costLabel, 1f);
            CnV2FontText.Draw(this, _fontPrice, costLabel,
                new Vector2(cnOriginX + cnBounds.Left, pos.Y + 85f + cnBounds.Top), 1f, Colors.Black);
        }
        else
        {
            _fontPrice?.DrawCentered(this, costLabel, new Vector2(pos.X + 23f, pos.Y + 80f), 1f, Colors.Black);
        }

        if (status == StoreItemStatus.ComingSoon)
        {
            var rect = new Rect2(pos.X, pos.Y, 60f, 70f);
            DrawStoreStatusText(T("COMING_SOON", "Coming Soon"), rect);
        }
        else if (status == StoreItemStatus.SoldOut)
        {
            var rect = new Rect2(pos.X, pos.Y, 50f, 70f);
            DrawStoreStatusText(T("SOLD_OUT", "Sold Out"), rect);
        }
        else if (_hoverItemSlot == slot && _dialog == null)
        {
            // Seed packets use the original SeedPacketFlash overlay (DrawItem: item type 0..8).
            // Every other icon's hover is the original additive pass (StoreScreenOverlay.Highlight.cs)
            // and must NOT be drawn again here as a second normal-alpha copy.
            // v1.1.0: 1051 StoreScreen.cpp 418-423 DrawImage(IMAGE_SEEDPACKETFLASH, aPosX, aPosY)
            // runs after DrawItemIcon reset DRAWMODE_NORMAL/ColorizeImages=false, so the flash
            // is drawn fully opaque white. The old 0.85 alpha made the hover 15% dimmer.
            if (UsesSeedPacketFlash(item) && _texFlash != null)
                DrawTexture(_texFlash, pos, Colors.White);
        }
    }

    private void DrawItemIcon(StoreItemDefinition item, Vector2 pos)
    {
        var x = pos.X;
        var y = pos.Y;
        var icon = item.Icon;
        if (icon == "packetUpgrade")
        {
            // r137 GOTY alpha fix: StoreScreen::DrawItemIcon sets Color(255,255,255,32) before
            // DrawImage, but Graphics::DrawImage only forwards mColor when ColorizeImages is on
            // (the additive highlight pass). The normal pass passes Color::White, so the stack of
            // seed packets is fully opaque; the old 32/255 here made it a 12.5% ghost.
            var tex = ItemTexture("Store_PacketUpgrade.png");
            if (tex != null)
                DrawTexture(tex, new Vector2(x - 7f, y + 7f), new Color(1f, 1f, 1f, PacketUpgradeNormalAlpha));
            else
                DrawRect(new Rect2(x - 7f, y + 7f, 65f, 65f), new Color(0.5f, 0.5f, 0.55f, 0.25f));
            var label = T("STORE_UPGRADE_SLOTS", "{SLOTS}\nslots")
                .Replace("{SLOTS}", StoreRules.GetPacketUpgradeSlotLabel(_state).ToString(CultureInfo.InvariantCulture));
            var slotRect = new Rect2(x, y + 6f, 55f, 70f); // 1051 StoreScreen.cpp:302
            if (_chinese)
                DrawCnGdi42Wrapped(_fontOverlay, label, slotRect, Colors.White);
            else
                DrawWrapped(_fontOverlay, label, slotRect, Colors.White);
            return;
        }
        if (icon.StartsWith("seed:", StringComparison.OrdinalIgnoreCase))
        {
            var plantId = icon["seed:".Length..];
            if (_packets != null)
            {
                // v1.1.2: canonical CardCatalog identity through the shared resolver/renderer;
                // the Store position only hides the packet price (DrawCost=false) — identity,
                // art, cel and cost source are the same as chooser/bank/battle.
                _packets.Draw(this, plantId, pos, 1f, SeedPacketStyle.Normal with { DrawCost = false }, _fontPrice);
                return;
            }
        }
        switch (icon)
        {
            case "poolCleaner": DrawIcon("icon_poolcleaner.png", x + 1f, y + 7f); break;
            case "rake": DrawIcon("icon_rake.png", x - 5f, y + 10f); break;
            case "roofCleaner": DrawIcon("icon_roofcleaner.png", x, y + 28f); break;
            case "imitaterSeed": DrawIcon("ImitaterSeed.png", x, y); break;
            case "firstAid": DrawIcon("Store_FirstAidWallnutIcon.png", x - 1f, y + 13f); break;
            case "mushroomGarden": DrawIcon("Store_MushroomGardenIcon.png", x - 8f, y + 2f); break;
            case "aquariumGarden": DrawIcon("Store_AquariumGardenIcon.png", x - 8f, y + 2f); break;
            case "treeOfWisdom": DrawIcon("Store_TreeOfWisdomIcon.png", x - 8f, y + 2f); break;
            case "treeFood": DrawIcon("TreeFood.png", x - 8f, y - 2f); break;
            case "stinky": DrawIconAt("reanim:Stinky_turn3.png", x - 24f, y + 14f); break;
            case "goldWateringCan": DrawIcon("WateringCanGold.png", x - 14f, y - 4f); break;
            case "fertilizer":
                DrawIcon("Fertilizer.png", x - 11f, y - 2f);
                DrawX5Label(x, y);
                break;
            case "phonograph": DrawIcon("Phonograph.png", x - 12f, y + 3f); break;
            case "bugSpray":
                DrawIcon("bug_spray.png", x - 12f, y + 3f);
                DrawX5Label(x, y);
                break;
            case "gardenGlove": DrawIcon("Zen_GardenGlove.png", x - 12f, y + 3f); break;
            case "wheelBarrow": DrawIcon("Zen_WheelBarrow.png", x - 12f, y + 3f); break;
            default:
                GD.PushWarning("SHOP unknown item icon token: " + icon);
                DrawRect(new Rect2(x, y, 50f, 70f), new Color(0.3f, 0.3f, 0.35f, 0.5f));
                break;
        }
    }

    private void DrawIcon(string file, float x, float y)
    {
        var tex = ItemTexture(file);
        if (tex == null)
            return;
        DrawTexture(tex, new Vector2(x, y), Colors.White);
    }

    private void DrawIconAt(string token, float x, float y)
    {
        var tex = ItemTexture(token);
        if (tex == null)
            return;
        DrawTexture(tex, new Vector2(x, y), Colors.White);
    }

    private static readonly Color StoreDialogTextColor = new(224f / 255f, 187f / 255f, 98f / 255f);

    /// <summary>r142: LawnDialog::CalcSize (auto width/height from header text + wrapped body),
    /// then LawnApp::NewDialog -> CenterDialog((800-w)/2,(600-h)/2), then LawnDialog::Resize
    /// button area arithmetic. Fonts: DwarvenTodcraft24 / 15; mButtonHeight=24; constant
    /// mContentInsets=(36,35,46,36), DIALOG_HEADER_OFFSET=45, mSpaceAfterHeader=10.
    /// The resulting sizes for the fallback-English store dialogs are: not-enough-money
    /// 506x254 at (147,173); buy-confirm / more-slots / visit-tree 413x254 at (193,173).</summary>
    private void LayoutStoreDialog(StoreDialog dialog)
    {
        const int insetLeft = 36, insetTop = 35, insetRight = 46, insetBottom = 36, headerOffset = 45;
        const int tileW = 93; const int minImageWidth = 107 + 120 + 93; const int minImageHeight = 97 + 112 + 45;
        var titleFont = _fontDialogTitle;
        var bodyFont = _fontDialogBody;
        var w = insetLeft + insetRight;
        if (!string.IsNullOrEmpty(dialog.Title) && titleFont != null)
            w += (int)MathF.Round(titleFont.Measure(dialog.Title, _chinese ? 24f / 26f : 1f));
        if (w <= minImageWidth) w = minImageWidth;
        else
        {
            var extra = (w - minImageWidth) % tileW;
            if (extra > 0) w += tileW - extra;
        }
        var h = insetTop + insetBottom + headerOffset; // 116
        if (!string.IsNullOrEmpty(dialog.Title) && titleFont != null)
            // CN header keeps the 1051 Dw24 36px font-height slot (ink is 22px at cn24b*24/26; the 2-line
            // CN error box measured 308px high in v1.1.7, which requires this 36px slot).
            h += (_chinese ? 36 : (int)titleFont.LineHeight) + 10; // -ascentPadding(0) + GetHeight() + mSpaceAfterHeader(10)
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(dialog.Body) && bodyFont != null)
        {
            w += tileW;
            var basicWidth = w - insetLeft - insetRight - 4;
            lines = WrapLines(bodyFont, dialog.Body, basicWidth);
            var wrappedHeight = _chinese
                ? lines.Count * 24
                : (lines.Count - 1) * bodyFont.LineHeight + (bodyFont.LineHeight - bodyFont.Base);
            if (wrappedHeight < 0) wrappedHeight = 0;
            h += wrappedHeight + 30;
        }
        h += 24; // Dialog ctor mButtonHeight: no component image => 24
        if (h < minImageHeight) h = minImageHeight;
        else
        {
            var extra = (h - minImageHeight) % 54;
            if (extra > 0) h += 54 - extra;
        }
        var x = (StoreScreenWidth - w) / 2;
        var y = (StoreScreenHeight - h) / 2;
        // LawnDialog::Resize button geometry (button images: left36/middle46/right35, height46)
        var areaX = insetLeft - 5;
        var areaY = h - insetBottom - 46 + 2;
        var areaW = w - insetRight - insetLeft + 8;
        const int minButtonW = 36 + 35, midW = 46, gap = 8;
        var rects = new List<Rect2>();
        if (dialog.Buttons.Length >= 2)
        {
            var extraW = (areaW - gap) / 2 - midW - minButtonW + 1;
            if (extraW <= 0) extraW = 0;
            else { var rem = extraW % midW; if (rem > 0) extraW += midW - rem; }
            var bw = minButtonW + extraW;
            rects.Add(new Rect2(x + areaX, y + areaY, bw, 46)); // mLawnYesButton (left)
            rects.Add(new Rect2(x + areaW - bw + areaX, y + areaY, bw, 46)); // mLawnNoButton (right)
        }
        else
        {
            var extraW = areaW - midW - minButtonW + 1;
            if (extraW <= 0) extraW = 0;
            else { var rem = extraW % midW; if (rem > 0) extraW += midW - rem; }
            var bw = minButtonW + extraW;
            rects.Add(new Rect2(x + areaX + (areaW - bw) / 2, y + areaY, bw, 46));
        }
        dialog.Rect = new Rect2(x, y, w, h);
        dialog.Lines = lines;
        dialog.ButtonRects = rects.ToArray();
        GD.Print($"SHOP dialog layout title=\"{dialog.Title}\" body=\"{dialog.Body}\" size={w}x{h} at ({x},{y}) " +
                 $"lines={lines.Count} buttons=[{string.Join(",", rects.Select(r => $"{r.Position.X:0},{r.Position.Y:0},{r.Size.X:0}x{r.Size.Y:0}"))}] " +
                 $"fonts title={titleFont?.Name} body={bodyFont?.Name} button={_fontDialogButton?.Name} hover={_fontDialogButtonHover?.Name}");
    }

    private void DrawDialog(StoreDialog dialog)
    {
        var rect = dialog.Rect;
        DrawStoneDialogFrame(rect);
        var x = (int)rect.Position.X; var y = (int)rect.Position.Y; var w = (int)rect.Size.X; var h = (int)rect.Size.Y;
        // LawnDialog::Draw text block (header baseline, vertical-centre wrapped body, left aligned)
        int fontY = 35 + 45;
        if (!string.IsNullOrEmpty(dialog.Title) && _fontDialogTitle != null)
        {
            var titleFont = _fontDialogTitle;
            if (_chinese)
            {
                // 1051 LawnDialog CN header: cn24b * 24/26, baseline rel 107, 10px left of the centre.
                DrawStoreFontBaselineCentered(this, titleFont, dialog.Title, x + w * 0.5f - 10f,
                    y + 35 + 45 + 27, 24f / 26f, StoreDialogTextColor);
                fontY = 35 + 45 + 36 + 10; // Dw24 36px header slot -> same body top as EN
            }
            else
            {
                var offsetY = fontY - 0 + titleFont.Base; // ascentPadding = 0
                DrawStoreFontBaselineCentered(this, titleFont, dialog.Title, x + w * 0.5f, y + offsetY, 1f, StoreDialogTextColor);
                fontY = offsetY - titleFont.Base + titleFont.LineHeight + 10;
            }
        }
        if (dialog.Lines.Count > 0 && _fontDialogBody != null)
        {
            var bodyFont = _fontDialogBody;
            var spacing = _chinese ? 24f : bodyFont.LineHeight; // CN: 1051 Dw15 line spacing 24, not cn13's 19px box
            var linesWidth = w - 36 - 46 - 4;
            var linesHeight = _chinese
                ? dialog.Lines.Count * 24f
                : (dialog.Lines.Count - 1) * spacing + (bodyFont.LineHeight - bodyFont.Base);
            var linesAreaHeight = h - 36 - 24 - fontY - 55;
            var areaY = fontY + (linesAreaHeight - linesHeight) / 2;
            for (var i = 0; i < dialog.Lines.Count; i++)
                DrawStoreFontBaselineLeft(this, bodyFont, dialog.Lines[i], x + 36 + 2, y + areaY + bodyFont.Base + i * spacing, 1f, StoreDialogTextColor);
        }
        for (var i = 0; i < dialog.Buttons.Length && i < dialog.ButtonRects.Length; i++)
        {
            var hovered = _dialogHover == i;
            var pressed = _dialogPressed == i && hovered;
            DrawDialogButton(dialog.ButtonRects[i], dialog.Buttons[i], hovered, pressed);
        }
    }

    /// <summary>DrawStoneButton (GameButton.cpp): tiled stone button images, button_down_* +1px while
    /// pressed, DwarvenTodcraft18GreenInset / BrightGreenInset (hover) ORIGINAL GREEN label; baseline formula</summary>
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);

    private void DrawDialogButton(Rect2 rect, string label, bool hovered, bool pressed)
    {
        // v1.0.27 GameButton.cpp DrawStoneButton 14-47 via the shared painter: EN
        // DwarvenTodcraft18GreenInset / BrightGreenInset drawn White (green is baked in the
        // font art); CN cn19 filled RGB(0,214,0) normal / RGB(0,255,0) hover or down with the
        // native (-2,-1) black Inset shadow. The previous code modulated both faces pure green
        // (losing the bright hover face) and had no CN shadow. Lawn stone button presses shift
        // the label/cells +1 in x only; StoneButtonArt implements that exact layout.
        StoneButtonArt.Draw(this, rect, label, pressed, hovered, _chinese,
            name => BaseTexture("images/" + name),
            name => name == "cn19"
                ? _fontDialogButton
                : (name == "DwarvenTodcraft18BrightGreenInset" ? _fontDialogButtonHover ?? _fontDialogButton : _fontDialogButton),
            CnGreen, CnGreenHover);
    }

    private static void DrawStoreFontBaselineLeft(CanvasItem canvas, MenuFont? font, string text, float x,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(x + bounds.Left, baselineY + bounds.Top), scale, color);
    }

    /// <summary>r142: LawnDialog::Draw 3x3 image tiling: top row at y+DIALOG_HEADER_OFFSET(45),
    /// aRepeatX/Y from the actual art sizes, bottom row, dialog_header at ((w-187)/2-5, y).</summary>
    private void DrawStoneDialogFrame(Rect2 panel)
    {
        var x = panel.Position.X; var y = panel.Position.Y; var w = (int)panel.Size.X; var h = (int)panel.Size.Y;
        var tl = BaseTexture("images/dialog_topleft.png"); var tm = BaseTexture("images/dialog_topmiddle.png"); var tr = BaseTexture("images/dialog_topright.png");
        var cl = BaseTexture("images/dialog_centerleft.png"); var cm = BaseTexture("images/dialog_centermiddle.png"); var cr = BaseTexture("images/dialog_centerright.png");
        var bl = BaseTexture("images/dialog_bottomleft.png"); var bm = BaseTexture("images/dialog_bottommiddle.png"); var br = BaseTexture("images/dialog_bottomright.png");
        var header = BaseTexture("images/dialog_header.png");
        if (tl == null || tm == null || tr == null || cl == null || cm == null || cr == null || bl == null || bm == null || br == null)
        {
            DrawRect(panel, new Color(0.2f, 0.22f, 0.3f, 0.98f));
            DrawRect(panel, new Color(0.55f, 0.58f, 0.75f), false, 3f);
            return;
        }
        var repeatX = (w - (int)tr.GetWidth() - (int)tl.GetWidth()) / Math.Max(1, (int)tm.GetWidth());
        var repeatY = (h - (int)tl.GetHeight() - (int)bl.GetHeight() - 45) / Math.Max(1, (int)cl.GetHeight());
        var px = (float)x; var py = y + 45f;
        DrawTexture(tl, new Vector2(px, py), Colors.White); px += tl.GetWidth();
        for (var i = 0; i < repeatX; i++) { DrawTexture(tm, new Vector2(px, py), Colors.White); px += tm.GetWidth(); }
        DrawTexture(tr, new Vector2(px, py), Colors.White);
        py += tr.GetHeight();
        for (var row = 0; row < repeatY; row++)
        {
            px = x;
            DrawTexture(cl, new Vector2(px, py), Colors.White); px += cl.GetWidth();
            for (var i = 0; i < repeatX; i++) { DrawTexture(cm, new Vector2(px, py), Colors.White); px += cm.GetWidth(); }
            DrawTexture(cr, new Vector2(px, py), Colors.White);
            py += cl.GetHeight();
        }
        px = x;
        DrawTexture(bl, new Vector2(px, py), Colors.White); px += bl.GetWidth();
        for (var i = 0; i < repeatX; i++) { DrawTexture(bm, new Vector2(px, py), Colors.White); px += bm.GetWidth(); }
        DrawTexture(br, new Vector2(px, py), Colors.White);
        if (header != null)
            DrawTexture(header, new Vector2(x + (w - (int)header.GetWidth()) / 2 - 5, y), Colors.White);
    }

    // ---------------------------------------------------------------- wrapped text
    private List<string> WrapLines(MenuFont? font, string text, float maxWidth)
    {
        var lines = new List<string>();
        if (font == null)
        {
            lines.Add(text);
            return lines;
        }
        foreach (var rawParagraph in text.Replace("\r", string.Empty).Split('\n'))
        {
            var paragraph = rawParagraph.TrimEnd();
            if (paragraph.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }
            if (paragraph.Contains(' '))
            {
                var current = string.Empty;
                foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var candidate = current.Length == 0 ? word : current + " " + word;
                    if (font.Measure(candidate, 1f) <= maxWidth)
                    {
                        current = candidate;
                        continue;
                    }
                    if (current.Length > 0)
                    {
                        lines.Add(current);
                        current = string.Empty;
                    }
                    // Keep a word intact when it only slightly exceeds the narrow shelf slot
                    // (e.g. "Coming" in a 60px "Coming Soon" label); only very long tokens break.
                    if (font.Measure(word, 1f) <= maxWidth * 1.35f)
                    {
                        current = word;
                        continue;
                    }
                    lines.AddRange(WrapCharacters(font, word, maxWidth));
                }
                if (current.Length > 0)
                    lines.Add(current);
            }
            else
            {
                lines.AddRange(WrapCharacters(font, paragraph, maxWidth));
            }
        }
        return lines;
    }

    private static List<string> WrapCharacters(MenuFont font, string paragraph, float maxWidth)
    {
        var lines = new List<string>();
        var current = string.Empty;
        for (var i = 0; i < paragraph.Length; i++)
        {
            var candidate = current + paragraph[i];
            if (current.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
            {
                lines.Add(current);
                current = paragraph[i].ToString();
            }
            else
            {
                current = candidate;
            }
        }
        if (current.Length > 0)
            lines.Add(current);
        return lines;
    }

    /// <summary>v1.1.8: 1051 StoreScreen.cpp:356/365 "x5" (FONT_HOUSEOFTERROR16, White, right
    /// aligned at aPosX+56 on baseline aPosY+62). CN_V2 gdi42 = cn36 at 1/2 with cell_w advance.</summary>
    private void DrawX5Label(float x, float y)
    {
        if (_chinese)
        {
            DrawCnGdi42RightBaseline(_fontX5, "x5", new Vector2(x + 56f, y + 62f), Colors.White);
            return;
        }
        // 1051 StoreScreen.cpp:356/365 right-aligned on baseline aPosY+62.
        var f = _fontX5;
        if (f == null) return;
        var bounds = f.InkBounds("x5", 1f);
        f.DrawRightTop(this, "x5", new Vector2(x + 56f, y + 62f + bounds.Top), 1f, Colors.White);
    }

    /// <summary>CN_V2 gdi42 wrapped text (FONT_HOUSEOFTERROR16 -> cn36 x 1/2, cell_w advances):
    /// horizontally centred, vertically middle in the given 1051 rect.</summary>
    private void DrawCnGdi42Wrapped(MenuFont? font, string text, Rect2 rect, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        const float scale = CnV2FontText.DialogScale;
        var lines = WrapStoreDaveLines(font, text, rect.Size.X / scale);
        var lineHeight = Math.Max(1f, font.LineHeight * scale);
        var total = lines.Count * lineHeight;
        var top = rect.Position.Y + Math.Max(0f, (rect.Size.Y - total) * 0.5f);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0) continue;
            var width = CnV2FontText.Measure(font, line, scale);
            var x = rect.Position.X + (rect.Size.X - width) * 0.5f;
            CnV2FontText.Draw(this, font, line, new Vector2(x, top + i * lineHeight), scale, color);
        }
    }

    /// <summary>CN_V2 gdi42 right-aligned, baseline-anchored text (cell_w advance).</summary>
    private void DrawCnGdi42RightBaseline(MenuFont? font, string text, Vector2 rightBaseline, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        const float scale = CnV2FontText.DialogScale;
        var width = CnV2FontText.Measure(font, text, scale);
        var bounds = font.InkBounds(text, scale);
        CnV2FontText.Draw(this, font, text, new Vector2(rightBaseline.X - width + bounds.Left, rightBaseline.Y + bounds.Top), scale, color);
    }

    /// <summary>R143 StoreScreen.cpp 430/436: red FONT_HOUSEOFTERROR16 wrapped centered over
    /// the sold-out / coming-soon item. Chinese keeps cn19 with a dark outline instead of the
    /// English glyph mask (and never shows English fallback); same red fill and wrap rects.</summary>
    private void DrawStoreStatusText(string text, Rect2 rect)
    {
        var red = new Color(1f, 0f, 0f);
        if (_chinese)
        {
            // v1.1.8: CN_V2 gdi42 (font3=cn36 at 1/2, cell_w) draws these FONT_HOUSEOFTERROR16
            // status labels directly in red; the EN fill/outline page pair is an EN-only device.
            DrawCnGdi42Wrapped(_fontStatus ?? _fontOverlay, text, rect, red);
            return;
        }
        // EN original HouseofTerror16: silhouette/outline page underneath + original fill page
        // tinted red on top. Both use identical FNT metrics so wrapping/centres line up exactly.
        var fill = _fontStatus ?? _fontOverlay;
        if (ReferenceEquals(fill, _fontOverlay) || _fontStatusOutline == null)
        {
            DrawWrapped(fill, text, rect, red);
            return;
        }
        var lines = WrapLines(fill, text, rect.Size.X);
        var lineHeight = Math.Max(1, fill.LineHeight);
        var total = lines.Count * lineHeight;
        var startY = rect.Position.Y + Math.Max(0f, (rect.Size.Y - total) * 0.5f);
        var centerX = rect.Position.X + rect.Size.X * 0.5f;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length == 0) continue;
            var center = new Vector2(centerX, startY + lineHeight * (i + 0.5f));
            _fontStatusOutline.DrawCentered(this, lines[i], center, 1f, new Color(0.08f, 0.03f, 0.02f));
            fill.DrawCentered(this, lines[i], center, 1f, red);
        }
    }

    private void DrawWrapped(MenuFont? font, string text, Rect2 rect, Color color, Color? outline = null, int outlinePixels = 0)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var lines = WrapLines(font, text, rect.Size.X);
        var lineHeight = Math.Max(1, font.LineHeight);
        var total = lines.Count * lineHeight;
        var startY = rect.Position.Y + Math.Max(0f, (rect.Size.Y - total) * 0.5f);
        var centerX = rect.Position.X + rect.Size.X * 0.5f;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length == 0)
                continue;
            var center = new Vector2(centerX, startY + lineHeight * (i + 0.5f));
            if (outline is { } oc && outlinePixels > 0)
                font.DrawCenteredWithOutline(this, lines[i], center, 1f, color, oc, outlinePixels);
            else
                font.DrawCentered(this, lines[i], center, 1f, color);
        }
    }
}
