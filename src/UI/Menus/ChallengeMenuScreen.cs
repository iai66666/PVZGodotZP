using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// R165: the original 1.0.0.1051 ChallengeScreen, used as the three mode-select pages
/// (Mini-Games / Puzzle / Survival). Everything is drawn at the source coordinates:
///   Challenge_Background.jpg 800x600 (widened for 16:9 with the exact Same WidescreenArt
///   call MoreSettingsPage uses); title baseline y=58 centered x=400 HouseofTerror28
///   (220,220,220); trophy at (718,26) scaled 0.5 and its count centered (739,73)
///   DwarvenTodcraft12 (255,240,0; 1051 ChallengeScreen.cpp:533; changed from 15 in v1.0.28);
///   104x115 cells (38+155*col, 93+119*row for Mini-Games
///   and Puzzle, 125+145*row for Survival); icon cel at +(13,4) from Challenge_Thumbnails
///   (cols=22) / Survival_Thumbnails (cols=11); frame at +(-6,-2) = Challenge_Window when
///   hovered (source line 438!) else Challenge_Window_Highlight; name centered x+52 at
///   baseline y+96 (single) or y+88/y+102 (wrapped, threshold 13 chars, half split at
///   space); normal text (42,42,90), hover (250,40,40); completed tile = Minigame_trophy
///   at +(-6,-2); locked tile = grey(92,92,92) icon + '?' + lock.png scaled 0.7 at +(24,9);
///   Back button = SeedChooser_Button2/Glow at (18,568,111,26), label (42,42,90);
///   tooltip = ToolTipWidget pale yellow box with black outline PICO129.
/// No invented animations: only the source's hover/press colour and pixel nudge.
/// </summary>
public partial class ChallengeMenuScreen : Control
{
    public const float SurfaceWidth = 800f;
    public const float SurfaceHeight = 600f;
    public static readonly Rect2 BackButtonRect = new(18f, 568f, 111f, 26f);
    public const string BackLabelKey = "BACK_TO_MENU";
    public const string NoticeKey = "CHALLENGE_NOT_AVAILABLE";

    private static readonly Color TitleColor = new(220f / 255f, 220f / 255f, 220f / 255f, 1f);
    private static readonly Color TrophyColor = new(255f / 255f, 240f / 255f, 0f, 1f);
    private static readonly Color NameColor = new(42f / 255f, 42f / 255f, 90f / 255f, 1f);
    private static readonly Color NameHoverColor = new(250f / 255f, 40f / 255f, 40f / 255f, 1f);
    private static readonly Color DisabledTint = new(92f / 255f, 92f / 255f, 92f / 255f, 1f);
    private static readonly Color RedTextColor = new(1f, 0f, 0f, 1f);
    private static readonly Color TooltipBackColor = new(1f, 1f, 200f / 255f, 1f);
    private static readonly Color PaperFallback = new(0.96f, 0.83f, 0.56f, 1f);
    // ChallengeScreen.cpp 151-152: page button label (255,240,0), hover (220,220,0);
    // UpdateButtons 376-377: current page label (64,64,64) and the current page is disabled.
    private static readonly Color PageLabelColor = new(255f / 255f, 240f / 255f, 0f, 1f);
    private static readonly Color PageLabelHoverColor = new(220f / 255f, 220f / 255f, 0f, 1f);
    private static readonly Color PageLabelSelectedColor = new(64f / 255f, 64f / 255f, 64f / 255f, 1f);
    private const float AutoWrapChars = 13f;
    private const float TooltipWrapWidth = 100f;

    public StartupAssets Assets = null!;
    public StartupLocalization? Localization;
    public UserProfile? Profile;
    /// <summary>minigames / puzzle / survival (ChallengeMenuCatalog.NormalizePage).</summary>
    public string Page = ChallengeMenuCatalog.PageMinigames;
    public Action? Closed;

    private readonly List<ChallengeMenuEntry> _entries = new();
    private bool _chinese;
    private bool _closed;
    private bool _activating;
    private bool _probeHoverForced;
    private int _probeHoverIndex = -1;
    private int _probeHoverPageIndex = -1;
    private int _hoverIndex = -1;
    private int _pressedIndex = -1;
    private int _hoverPageIndex = -1;
    private int _pressedPageIndex = -1;
    /// <summary>Explicit debug only (--challenge-cheat-pages): emulates the retail cheat-key
    /// paging that makes ShowPageButtons() true. Default false = original normal play, where
    /// every page button is hidden.</summary>
    private bool _cheatPageTabs;
    private bool _backDown;
    private Vector2 _hoverLocal;

    private Texture2D? _background;
    private Texture2D? _challengeWindow;
    private Texture2D? _challengeWindowHighlight;
    private Texture2D? _challengeBlank;
    private Texture2D? _lockOpen;
    private Texture2D? _challengeThumbnails;
    private Texture2D? _survivalThumbnails;
    private Texture2D? _lock;
    private Texture2D? _trophy;
    private Texture2D? _minigameTrophy;
    private Texture2D? _backNormal;
    private Texture2D? _backGlow;
    private MenuFont? _fontTitle;
    private MenuFont? _fontName;
    private MenuFont? _fontTrophy;
    private MenuFont? _fontTooltip;
    private MenuFont? _fontAchievementFill;
    private MenuFont? _fontAchievementOutline;

    // ---- v1.0.21: 1051 ChallengeScreen unlock gating (MoreTrophiesNeeded / AccomplishmentsNeeded) ----
    private bool _adventureFinished;
    private AudioStream? _paperSfx;
    private const int UnlockStateOff = 0;
    private const int UnlockStateShaking = 1;
    private const int UnlockStateFading = 2;
    private const float BlankLogicalWidth = 104f;
    private const float BlankLogicalHeight = 115f;
    private const float LockLogicalWidth = 80f;
    private int _unlockIndex = -1;
    private int _unlockState = UnlockStateOff;
    private int _unlockCounter;
    private float _unlockShakeX;
    private float _unlockShakeY;
    private float _unlockAccum;
    private readonly RandomNumberGenerator _unlockRng = new();

    public bool IsOpen => !_closed && GodotObject.IsInstanceValid(this);
    public string PageId => Page;
    public int EntryCount => _entries.Count;
    public int PlayableCount
    {
        get
        {
            var count = 0;
            foreach (var entry in _entries) if (entry.Playable) count++;
            return count;
        }
    }
    public bool IsChinese => _chinese;
    /// <summary>1051 HasFinishedAdventure() used by every gating decision (profile snapshot at open).</summary>
    public bool AdventureFinished => _adventureFinished;
    public int UnlockIndex => _unlockIndex;
    public string UnlockStateName => _unlockState switch { UnlockStateShaking => "shaking", UnlockStateFading => "fading", _ => "off" };
    public int UnlockCounter => _unlockCounter;
    public float UnlockShakeX => _unlockShakeX;
    public float UnlockShakeY => _unlockShakeY;
    public bool UnlockAnimationRunning => _unlockState != UnlockStateOff;
    public int UnlockedCount => CountGate(ChallengeGate.Unlocked);
    public int OneTrophyCount => CountGate(ChallengeGate.NeedsOneTrophy);
    public int HiddenCount => CountGate(ChallengeGate.Hidden);
    public int UnavailableCount
    {
        get
        {
            var n = 0;
            for (var i = 0; i < _entries.Count; i++)
                if (GateAt(i) == ChallengeGate.Unlocked && IsUnavailable(_entries[i])) n++;
            return n;
        }
    }
    public int HoverIndex => _hoverIndex;
    public int PressedIndex => _pressedIndex;
    public int HoverPageIndex => _hoverPageIndex;
    public int PressedPageIndex => _pressedPageIndex;
    public bool CheatPageTabsEnabled => _cheatPageTabs;
    /// <summary>Original ShowPageButtons/UpdateButtons visibility for the current page.</summary>
    public bool IsPageTabVisible(int index) =>
        ChallengeMenuCatalog.IsPageTabVisible(index, Page, _cheatPageTabs, false);
    public bool BackDown => _backDown;
    public static int PageTabCount => ChallengeMenuCatalog.PageTabCount;
    public static Rect2 PageTabRectAt(int index) => ChallengeMenuCatalog.PageTabRect(index);
    public string PageTabLabelAt(int index) => ChallengeMenuCatalog.PageTabLabel(index, _chinese);
    public string? LastRequestedLevelId { get; private set; }
    public string PageTitle => ChallengeMenuStrings.Get(ChallengeMenuCatalog.TitleKeyFor(Page), _chinese);
    public int TrophiesTotal => ChallengeMenuCatalog.TrophyTotalFor(Page);
    public int TrophiesGot => ChallengeMenuCatalog.TrophiesGot(Page, Profile?.ChallengeRecords);
    /// <summary>For the v1.0.28 font/pixel probe: original 1051 ChallengeScreen.cpp 526/462/533 fonts.</summary>
    public string TitleFontName => _fontTitle?.Name ?? string.Empty;
    public string NameFontName => _fontName?.Name ?? string.Empty;
    public string TrophyFontName => _fontTrophy?.Name ?? string.Empty;
    /// <summary>ChallengeScreen::Draw draws the count only for totals &gt; 0 (LIMBO has 0).</summary>
    public string TrophyText => TrophiesTotal > 0 ? $"{TrophiesGot}/{TrophiesTotal}" : string.Empty;
    public string BackLabel => ChallengeMenuStrings.Get(BackLabelKey, _chinese);
    public string HoverNoticeText
    {
        get
        {
            if (_hoverIndex < 0 || _hoverIndex >= _entries.Count) return string.Empty;
            return TooltipTextFor(_hoverIndex);
        }
    }

    public string BackgroundKind
    {
        get
        {
            if (WidescreenArt.IsActive(this) && _background != null && _background.GetWidth() == 800 && _background.GetHeight() == 600)
                return WidescreenArt.ChallengeWideKind;
            return _background != null ? "original_800" : "fallback_color";
        }
    }

    /// <summary>Wide 16:9 (800x600 content root centered at logical x=133) uses the same
    /// original-bitmap 9-slice as MoreSettingsPage; 4:3 draws the original 1:1.</summary>
    public bool WideBackdropActive => BackgroundKind == WidescreenArt.ChallengeWideKind;

    public ChallengeMenuEntry? EntryAt(int index) =>
        index >= 0 && index < _entries.Count ? _entries[index] : null;

    public static Rect2 GetTileRect(int index, string page)
    {
        var entries = ChallengeMenuCatalog.EntriesFor(page);
        return index >= 0 && index < entries.Count ? ChallengeMenuCatalog.TileRect(entries[index]) : default;
    }

    public override void _Ready()
    {
        Page = ChallengeMenuCatalog.NormalizePage(Page);
        if (Page.Length == 0) Page = ChallengeMenuCatalog.PageMinigames;
        Position = Vector2.Zero;
        Size = new Vector2(SurfaceWidth, SurfaceHeight);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 3000;
        _chinese = Localization?.IsChinese == true;
        _adventureFinished = Profile?.AdventureFinished == true;
        _unlockRng.Seed = 0x5EED121u;
        _entries.AddRange(ChallengeMenuCatalog.EntriesFor(Page));
        LoadArt();
        BeginPendingUnlockAnimation();
        var viewport = GetViewport();
        if (viewport != null)
            viewport.SizeChanged += OnViewportSizeChanged;
        ParseProbeArgs();
        GD.Print($"CHALLENGE menu ready page={Page} entries={_entries.Count} playable={PlayableCount} " +
                 $"chinese={_chinese} background={BackgroundKind} trophies={TrophyText} " +
                 $"adventureFinished={_adventureFinished} unlocked={UnlockedCount} needsOne={OneTrophyCount} " +
                 $"hidden={HiddenCount} unavailable={UnavailableCount} unlockIndex={_unlockIndex} unlockState={UnlockStateName} " +
                 $"wide={WidescreenArt.IsActive(this)} {WidescreenLayout.DescribeState()}");
        QueueRedraw();
    }

    private void LoadArt()
    {
        _background = Localization?.Texture("images/Challenge_Background.jpg")
                      ?? Assets.Texture("images/Challenge_Background.jpg");
        _challengeWindow = Assets.Texture("images/Challenge_Window.png");
        _challengeWindowHighlight = Assets.Texture("images/Challenge_Window_Highlight.png");
        _challengeBlank = Assets.Texture("images/Challenge_Blank.png");
        _lockOpen = Assets.Texture("images/lock_open.png");
        _challengeThumbnails = Assets.Texture("images/Challenge_Thumbnails.jpg");
        _survivalThumbnails = Assets.Texture("images/Survival_Thumbnails.jpg");
        _lock = Assets.Texture("images/lock.png");
        _trophy = Assets.Texture("images/trophy.png");
        _minigameTrophy = Assets.Texture("images/Minigame_trophy.png");
        _backNormal = Assets.Texture("images/SeedChooser_Button2.png");
        _backGlow = Assets.Texture("images/SeedChooser_Button2_Glow.png");
        _paperSfx = Assets.HasFile("sounds/paper.ogg") ? Assets.Sound("paper.ogg") : null;
        _fontTitle = _chinese ? (Localization?.HintFont ?? Assets.Font("cn24b")) : Assets.Font("HouseofTerror28");
        _fontName = _chinese ? (Localization?.SmallFont ?? Assets.Font("cn12")) : Assets.Font("BrianneTod12");
        // 1051 ChallengeScreen.cpp 533: FONT_DWARVENTODCRAFT12 for the trophy count (was 15).
        _fontTrophy = Assets.Font("DwarvenTodcraft12");
        _fontTooltip = _chinese ? _fontName : Assets.Font("Pico129");
        if (_chinese)
        {
            // The original ContinuumBold faces have no CJK glyphs: use the CN V2 small face
            // for the record captions (最长连胜 / N轮) and draw the pale outline as offsets.
            _fontAchievementFill = Localization?.SmallFont ?? Assets.Font("cn12");
            _fontAchievementOutline = _fontAchievementFill;
        }
        else
        {
            _fontAchievementFill = Assets.Font("ContinuumBold14");
            _fontAchievementOutline = Assets.Font("ContinuumBold14outback") ?? _fontAchievementFill;
        }
        if (_background == null) GD.PrintErr("CHALLENGE menu: Challenge_Background.jpg missing");
        if (_challengeWindow == null || _challengeWindowHighlight == null) GD.PrintErr("CHALLENGE menu: Challenge_Window art missing");
        if (_challengeThumbnails == null || _survivalThumbnails == null) GD.PrintErr("CHALLENGE menu: thumbnail strips missing");
        if (_trophy == null || _lock == null || _minigameTrophy == null) GD.PrintErr("CHALLENGE menu: trophy/lock art missing");
        if (_backNormal == null || _backGlow == null) GD.PrintErr("CHALLENGE menu: Back button art missing");
    }

    private void ParseProbeArgs()
    {
        var challengePageProbe = false;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--challenge-page=", StringComparison.OrdinalIgnoreCase))
            {
                challengePageProbe = true;
                continue;
            }
            if (raw.StartsWith("--challenge-hover=", StringComparison.OrdinalIgnoreCase))
            {
                var value = raw["--challenge-hover=".Length..].Trim();
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
                    ProbeHover(index);
            }
            else if (raw.StartsWith("--challenge-hover-tab=", StringComparison.OrdinalIgnoreCase))
            {
                var value = raw["--challenge-hover-tab=".Length..].Trim();
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
                    ProbeHoverTab(index);
            }
            else if (raw.StartsWith("--challenge-cheat-pages", StringComparison.OrdinalIgnoreCase))
            {
                // Explicit cheat/debug switch only. Default false: original retail page buttons
                // are hidden (ShowPageButtons = mTodCheatKeys && page != SURVIVAL && page != PUZZLE).
                var equalsIndex = raw.IndexOf('=');
                var flagValue = equalsIndex >= 0 ? raw[(equalsIndex + 1)..].Trim() : "true";
                _cheatPageTabs = !flagValue.Equals("false", StringComparison.OrdinalIgnoreCase);
            }
        }
        // --challenge-page is the deterministic evidence-capture hook. In that mode freeze hover
        // to "none" unless an explicit --challenge-hover / --challenge-hover-tab was supplied,
        // so the host's physical cursor cannot leak a random hover state into a screenshot.
        if (challengePageProbe && !_probeHoverForced)
        {
            _probeHoverForced = true;
            _probeHoverIndex = -1;
            _probeHoverPageIndex = -1;
            _hoverIndex = -1;
            _hoverPageIndex = -1;
        }
    }

    private void OnViewportSizeChanged() => QueueRedraw();

    private int HitIndex(Vector2 point)
    {
        for (var i = 0; i < _entries.Count; i++)
            if (ChallengeMenuCatalog.TileRect(_entries[i]).HasPoint(point))
                return i;
        return -1;
    }

    /// <summary>ChallengeScreen.cpp 138-153 mPageButton cells: (200+100*i, 540, 100, 75).
    /// The bottom 25px of these rectangles overlap the last tile row on the full 5x4 pages;
    /// the original tile rectangles stay authoritative there (a tile hit wins), so a page tab
    /// is picked only where no challenge tile is under the pointer (its text band, y&gt;565).</summary>
    private int HitPageTab(Vector2 point)
    {
        if (!_cheatPageTabs) return -1;
        if (HitIndex(point) >= 0) return -1;
        for (var i = 0; i < ChallengeMenuCatalog.PageTabCount; i++)
            if (IsPageTabVisible(i) && ChallengeMenuCatalog.PageTabRect(i).HasPoint(point))
                return i;
        return -1;
    }

    private void SetHover(int index)
    {
        if (_hoverIndex == index) return;
        _hoverIndex = index;
        QueueRedraw();
    }

    private void SetHoverPage(int index)
    {
        if (_hoverPageIndex == index) return;
        _hoverPageIndex = index;
        QueueRedraw();
    }

    /// <summary>Deterministic hover used by evidence captures; mirrors a real pointer over the tile.</summary>
    public void ProbeHover(int index)
    {
        _probeHoverForced = index >= -1;
        _probeHoverIndex = index;
        _probeHoverPageIndex = -1;
        _hoverPageIndex = -1;
        if (index >= 0 && index < _entries.Count)
        {
            _hoverLocal = ChallengeMenuCatalog.TileRect(_entries[index]).GetCenter();
            _hoverIndex = index;
        }
        else
        {
            _hoverIndex = -1;
        }
        QueueRedraw();
    }

    /// <summary>Deterministic hover used by evidence captures; mirrors the pointer over a page tab.</summary>
    public void ProbeHoverTab(int index)
    {
        _probeHoverForced = true;
        _probeHoverIndex = -1;
        _probeHoverPageIndex = index >= 0 && index < ChallengeMenuCatalog.PageTabCount ? index : -1;
        _hoverIndex = -1;
        _hoverPageIndex = _probeHoverPageIndex;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        AdvanceUnlockAnimation(delta);
        if (_probeHoverForced)
        {
            SetHover(_probeHoverIndex);
            SetHoverPage(_probeHoverPageIndex >= 0 && IsPageTabVisible(_probeHoverPageIndex) ? _probeHoverPageIndex : -1);
            return;
        }
        var local = GetLocalMousePosition();
        var inside = local.X >= 0f && local.Y >= 0f && local.X < SurfaceWidth && local.Y < SurfaceHeight;
        _hoverLocal = local;
        SetHover(inside ? HitIndex(local) : -1);
        SetHoverPage(inside ? HitPageTab(local) : -1);
    }

    // ------------------------------------------------------------------ 1051 unlock gating / animation

    private IReadOnlyDictionary<string, int>? Records => Profile?.ChallengeRecords;

    /// <summary>1051 ChallengeScreen::DrawButton branch for one cell (Hidden / NeedsOneTrophy / Unlocked).</summary>
    public ChallengeGate GateAt(int index) =>
        index >= 0 && index < _entries.Count
            ? ChallengeMenuCatalog.GateFor(_entries[index], _adventureFinished, Records)
            : ChallengeGate.Hidden;

    /// <summary>Port-scope "not implemented" flag; gating itself never depends on Playable.</summary>
    private static bool IsUnavailable(ChallengeMenuEntry entry) =>
        entry.Page == ChallengeMenuPage.Limbo || !entry.Playable;

    /// <summary>Only an unlocked, implemented cell may be pressed (1051 mDisabled cells ignore clicks).</summary>
    public bool IsEntryClickable(int index) =>
        index >= 0 && index < _entries.Count && GateAt(index) == ChallengeGate.Unlocked &&
        !IsUnavailable(_entries[index]);

    private int CountGate(ChallengeGate gate)
    {
        var n = 0;
        for (var i = 0; i < _entries.Count; i++)
            if (GateAt(i) == gate) n++;
        return n;
    }

    /// <summary>1051 ChallengeScreen ctor 158-181: on opening the page with a persisted
    /// mHasNew* flag, clear it (saving the profile) and start SetUnlockChallengeIndex 214-233
    /// (mUnlockState=UNLOCK_SHAKING, counter=100, highest freshly-unlocked cell on the page).
    /// v1.2.1: the Puzzle page owns two independent flags — mHasNewScaryPotter is tested first
    /// and mHasNewIZombie only in the else branch (ChallengeScreen.cpp 169-181). Only the flag
    /// that starts the animation is consumed; the other stays persisted for a later open. The
    /// animation cell is the highest unlocked one inside that subpage (SP 0..9, IZ 10..19;
    /// source 214-233 filters the Puzzle page with IsScaryPotterLevel/IsIZombieLevel).</summary>
    private void BeginPendingUnlockAnimation()
    {
        _unlockIndex = -1;
        _unlockState = UnlockStateOff;
        _unlockCounter = 0;
        _unlockShakeX = 0f;
        _unlockShakeY = 0f;
        _unlockAccum = 0f;
        var profile = Profile;
        if (profile == null)
            return;
        if (Page == ChallengeMenuCatalog.PagePuzzle)
        {
            if (!TryTakePendingPuzzleUnlock(profile, _adventureFinished, out var puzzleIndex, out var isIZombie))
                return;
            SaveConsumedUnlockFlag(profile);
            StartUnlockAnimation(puzzleIndex, $"subpage={(isIZombie ? "izombie" : "scary_potter")}");
            return;
        }
        var hasNew = Page switch
        {
            ChallengeMenuCatalog.PageMinigames => profile.HasNewMiniGame,
            ChallengeMenuCatalog.PageSurvival => profile.HasNewSurvival,
            _ => false,
        };
        if (!hasNew)
            return;
        // Consume the persisted flag exactly once (source clears mHasNew* in the constructor).
        if (Page == ChallengeMenuCatalog.PageMinigames) profile.HasNewMiniGame = false;
        else if (Page == ChallengeMenuCatalog.PageSurvival) profile.HasNewSurvival = false;
        SaveConsumedUnlockFlag(profile);
        StartUnlockAnimation(
            ChallengeMenuCatalog.HighestUnlockedEntryIndex(Page, _adventureFinished, profile.ChallengeRecords),
            string.Empty);
    }

    private void SaveConsumedUnlockFlag(UserProfile profile)
    {
        try
        {
            UserProfileStore.Save(profile);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"CHALLENGE unlock flag save failed page={Page}: {exception.Message}");
        }
    }

    private void StartUnlockAnimation(int index, string subpage)
    {
        if (index < 0 || index >= _entries.Count)
            return; // boundary only: 1051 leaves mUnlockChallengeIndex at its 0 initialiser; a persisted flag always unlocks a cell
        _unlockIndex = index;
        _unlockState = UnlockStateShaking;
        _unlockCounter = 100;
        var extra = subpage.Length > 0 ? " " + subpage : string.Empty;
        GD.Print($"CHALLENGE unlock start page={Page} index={index} level={_entries[index].LevelId}{extra} " +
                 $"state=shaking counter=100 flagConsumedSaved=true");
    }

    /// <summary>v1.2.1: pure flag/cell decision of the Puzzle branch (1051 ChallengeScreen.cpp
    /// 169-181 then SetUnlockChallengeIndex 214-233). HasNewScaryPotter is tested first; only
    /// the flag that starts the animation is consumed, the other stays persisted for a later
    /// page open. The cell is the highest unlocked cell inside that subpage (SP 0..9, IZ 10..19).
    /// Returns false when neither flag is set (nothing consumed). Exposed for the headless test.</summary>
    public static bool TryTakePendingPuzzleUnlock(UserProfile profile, bool adventureFinished,
        out int index, out bool isIZombie)
    {
        index = -1;
        isIZombie = false;
        if (profile.HasNewScaryPotter)
        {
            profile.HasNewScaryPotter = false;
        }
        else if (profile.HasNewIZombie)
        {
            profile.HasNewIZombie = false;
            isIZombie = true;
        }
        else
        {
            return false;
        }
        index = ChallengeMenuCatalog.HighestUnlockedPuzzleIndex(isIZombie, adventureFinished, profile.ChallengeRecords);
        return true;
    }

    /// <summary>1051 ChallengeScreen::Update 544-574 advanced at the widget update rate (100 Hz).</summary>
    private void AdvanceUnlockAnimation(double delta)
    {
        if (_unlockState == UnlockStateOff)
            return;
        _unlockAccum += (float)Math.Clamp(delta, 0.0, 0.25) * 100f;
        var steps = Math.Min((int)_unlockAccum, 8);
        if (steps <= 0)
            return;
        _unlockAccum -= steps;
        for (var i = 0; i < steps && _unlockState != UnlockStateOff; i++)
            TickUnlockAnimation();
        QueueRedraw();
    }

    private void TickUnlockAnimation()
    {
        if (_unlockCounter > 0) _unlockCounter--;
        if (_unlockState == UnlockStateShaking)
        {
            if (_unlockCounter == 0)
            {
                PlayUnlockPaperFoley();
                _unlockState = UnlockStateFading;
                _unlockCounter = 50;
                _unlockShakeX = 0f;
                _unlockShakeY = 0f;
                GD.Print($"CHALLENGE unlock state=fading index={_unlockIndex} counter=50 foley=paper");
            }
            else
            {
                _unlockShakeX = _unlockRng.RandfRange(-2f, 2f);
                _unlockShakeY = _unlockRng.RandfRange(-2f, 2f);
            }
        }
        else if (_unlockState == UnlockStateFading && _unlockCounter == 0)
        {
            _unlockState = UnlockStateOff;
            _unlockCounter = 0;
            _unlockIndex = -1;
            GD.Print("CHALLENGE unlock state=off");
        }
    }

    private void PlayUnlockPaperFoley()
    {
        if (_paperSfx == null) return;
        if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySfx(_paperSfx);
    }

    /// <summary>TodAnimateCurve(aStart, aEnd, aCounter, vStart, vEnd, CURVE_LINEAR).</summary>
    private static float LinearCurve(float start, float end, float counter, float from, float to)
    {
        var span = end - start;
        var t = Mathf.Abs(span) < 0.0001f ? 0f : Mathf.Clamp((counter - start) / span, 0f, 1f);
        return Mathf.Lerp(from, to, t);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_closed) return;
        if (@event is InputEventMouseMotion motion)
        {
            _hoverLocal = motion.Position;
            if (!_probeHoverForced)
            {
                SetHover(HitIndex(motion.Position));
                SetHoverPage(HitPageTab(motion.Position));
            }
            AcceptEvent();
            return;
        }
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            if (mouse.Pressed) OnPress(mouse.Position);
            else OnRelease(mouse.Position);
            AcceptEvent();
        }
    }

    private void OnPress(Vector2 point)
    {
        if (_activating) return;
        if (BackButtonRect.HasPoint(point))
        {
            _backDown = true;
            MenuAudio.PlayClick();
            QueueRedraw();
            return;
        }
        var index = HitIndex(point);
        if (IsEntryClickable(index))
        {
            _pressedIndex = index;
            _pressedPageIndex = -1;
            MenuAudio.PlayClick();
            QueueRedraw();
            return;
        }
        var pageIndex = HitPageTab(point);
        if (pageIndex >= 0 && ChallengeMenuCatalog.PageTabOrder[pageIndex] != Page)
        {
            // ButtonWidget::MouseDown -> ChallengeScreen::ButtonPress: SOUND_BUTTONCLICK for the
            // page buttons too (the current page button is disabled and never gets here).
            _pressedPageIndex = pageIndex;
            _pressedIndex = -1;
            MenuAudio.PlayClick();
            QueueRedraw();
        }
    }

    private void OnRelease(Vector2 point)
    {
        if (_backDown)
        {
            _backDown = false;
            var inside = BackButtonRect.HasPoint(point);
            QueueRedraw();
            if (inside) CloseFromBack();
            return;
        }
        if (_pressedPageIndex >= 0)
        {
            var pressedPage = _pressedPageIndex;
            _pressedPageIndex = -1;
            QueueRedraw();
            if (pressedPage == HitPageTab(point))
                SwitchPage(pressedPage);
            return;
        }
        if (_pressedIndex < 0) return;
        var pressed = _pressedIndex;
        _pressedIndex = -1;
        QueueRedraw();
        if (pressed == HitIndex(point))
            ActivateEntry(pressed);
    }

    /// <summary>
    /// ChallengeScreen::ButtonDepress PAGE: mPageIndex = aPageIndex; UpdateButtons();
    /// (no screen rebuild, no animation). Same instance redraws the new page. LIMBO is part of
    /// the original ChallengePage enum order, but every LIMBO cell is an R165 locked placeholder.
    /// </summary>
    public void SwitchPage(int pageTabIndex)
    {
        if (pageTabIndex < 0 || pageTabIndex >= ChallengeMenuCatalog.PageTabCount) return;
        var target = ChallengeMenuCatalog.PageTabOrder[pageTabIndex];
        if (target == Page) return;
        Page = target;
        _adventureFinished = Profile?.AdventureFinished == true;
        _entries.Clear();
        _entries.AddRange(ChallengeMenuCatalog.EntriesFor(Page));
        BeginPendingUnlockAnimation();
        _hoverIndex = -1;
        _pressedIndex = -1;
        _hoverPageIndex = -1;
        _pressedPageIndex = -1;
        _backDown = false;
        _probeHoverForced = false;
        _probeHoverIndex = -1;
        _probeHoverPageIndex = -1;
        LastRequestedLevelId = null;
        GD.Print($"CHALLENGE tab page={Page} entries={_entries.Count} playable={PlayableCount} trophies={TrophyText} " +
                 $"adventureFinished={_adventureFinished} unlocked={UnlockedCount} needsOne={OneTrophyCount} hidden={HiddenCount} " +
                 $"unavailable={UnavailableCount} unlockIndex={_unlockIndex} unlockState={UnlockStateName}");
        QueueRedraw();
    }

    private void ActivateEntry(int index)
    {
        if (_activating || index < 0 || index >= _entries.Count) return;
        var entry = _entries[index];
        if (!IsEntryClickable(index)) return;
        _activating = true;
        LastRequestedLevelId = entry.LevelId;
        GD.Print($"CHALLENGE click page={Page} index={index} row={entry.Row} col={entry.Col} levelId={entry.LevelId}");
        if (!ChallengeMenuRoute.StartChallenge(Page, entry.LevelId)) _activating = false;
    }

    /// <summary>Back arrow / Escape: original KillChallengeScreen + DoBackToMain (no animation).</summary>
    public void CloseFromBack()
    {
        if (_closed) return;
        _closed = true;
        LastRequestedLevelId = null;
        GD.Print($"CHALLENGE menu back page={Page}");
        Closed?.Invoke();
        QueueFree();
    }

    public override void _Input(InputEvent @event)
    {
        if (_closed) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            CloseFromBack();
        }
    }

    private static void DrawBaselineCentered(CanvasItem canvas, MenuFont? font, string text, float centerX,
        float baselineY, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        var width = (int)font.Measure(text, 1f);
        var bounds = font.InkBounds(text, 1f);
        var x = centerX - (width / 2);
        font.Draw(canvas, text, new Vector2(x + bounds.Left, baselineY + bounds.Top), 1f, color);
    }

    private void DrawBackdrop()
    {
        if (_background == null)
        {
            DrawRect(new Rect2(0f, 0f, SurfaceWidth, SurfaceHeight), PaperFallback);
            return;
        }
        if (WidescreenArt.IsActive(this))
        {
            var origin = WidescreenArt.Origin1066(this);
            if (WidescreenArt.DrawOriginalChallengeWide(this, _background, origin))
                return;
        }
        DrawTextureRect(_background, new Rect2(0f, 0f, SurfaceWidth, SurfaceHeight), false, Colors.White);
    }

    private void DrawHeader()
    {
        DrawBaselineCentered(this, _fontTitle, PageTitle, 400f, 58f, TitleColor);
        if (_trophy != null)
            DrawTextureRect(_trophy, new Rect2(718f, 26f, _trophy.GetWidth() * 0.5f, _trophy.GetHeight() * 0.5f),
                false, Colors.White);
        DrawBaselineCentered(this, _fontTrophy, TrophyText, 739f, 73f, TrophyColor);
    }

    public override void _Draw()
    {
        DrawBackdrop();
        DrawHeader();
        for (var i = 0; i < _entries.Count; i++)
            DrawEntry(i);
        DrawPageTabs();
        DrawBackButton();
        DrawTooltip();
    }

    /// <summary>
    /// ChallengeScreen.cpp 138-153 + UpdateButtons 365-378 + ButtonWidget::Draw:
    /// four text-only buttons (IMAGE_BLANK for normal/over/down) at (200+100*i, 540, 100, 75),
    /// FONT_BRIANNETOD12 centered, baseline = (75 + ascent - ascent/6 - 1)/2, label colors
    /// (255,240,0) normal / (220,220,0) hover / (64,64,64) selected current page. Pressed text
    /// is nudged +1,+1. Order is original enum order SURVIVAL, CHALLENGE, LIMBO, PUZZLE, labels
    /// PAGE 0 / PAGE 1 / Limbo Page / PAGE 3. VISIBILITY stays original: ShowPageButtons() is
    /// mTodCheatKeys &amp;&amp; page != SURVIVAL &amp;&amp; page != PUZZLE (false in normal play, so
    /// all page buttons are hidden); only the explicit --challenge-cheat-pages debug flag turns
    /// cheat paging on and then UpdateButtons' visibility rule is applied per button.
    /// </summary>
    private void DrawPageTabs()
    {
        var font = _fontName;
        if (font == null) return;
        if (!_cheatPageTabs) return; // original normal play: ShowPageButtons() is false
        var ascent = font.Base;
        for (var i = 0; i < ChallengeMenuCatalog.PageTabCount; i++)
        {
            if (!IsPageTabVisible(i)) continue;
            var rect = ChallengeMenuCatalog.PageTabRect(i);
            var isCurrent = ChallengeMenuCatalog.PageTabOrder[i] == Page;
            var hover = !isCurrent && _hoverPageIndex == i;
            var down = hover && _pressedPageIndex == i;
            var color = isCurrent ? PageLabelSelectedColor : (hover ? PageLabelHoverColor : PageLabelColor);
            var label = ChallengeMenuCatalog.PageTabLabel(i, _chinese);
            var width = (int)font.Measure(label, 1f);
            var x = rect.Position.X + ((int)rect.Size.X - width) / 2 + (down ? 1 : 0);
            var y = rect.Position.Y + ((int)rect.Size.Y + ascent - ascent / 6 - 1) / 2 + (down ? 1 : 0);
            DrawBaseline(this, font, label, x, y, color);
        }
    }

    /// <summary>
    /// 1051 ChallengeScreen::DrawButton 373-515:
    ///   AccomplishmentsNeeded &gt;= 2  -&gt; IMAGE_CHALLENGE_BLANK only;
    ///   == 1 / port-unavailable -&gt; grey icon, '?', lock.png at +(24,9) scale .7, no record overlay unless record &gt; 0;
    ///   == 0 -&gt; real icon + name + record/trophy overlay;
    ///   unlock target -&gt; shaking: grey icon + '?' + shaking lock; fading: icon 92→255, lock_open alpha 255→0.
    /// </summary>
    private void DrawEntry(int index)
    {
        var entry = _entries[index];
        var rect = ChallengeMenuCatalog.TileRect(entry);
        var pos = rect.Position;
        if (_pressedIndex == index) pos += Vector2.One;
        var gate = GateAt(index);
        if (gate == ChallengeGate.Hidden)
        {
            // 1051 510-513: blank cell (no frame/name/lock/tooltip) until the trophy prefix reaches it.
            if (_challengeBlank != null)
                DrawTextureRect(_challengeBlank, new Rect2(pos.X, pos.Y, BlankLogicalWidth, BlankLogicalHeight), false, Colors.White);
            return;
        }
        var unavailable = IsUnavailable(entry);
        var lockedLook = gate == ChallengeGate.NeedsOneTrophy || unavailable;
        var isUnlockTarget = index == _unlockIndex;
        var shakingTarget = isUnlockTarget && _unlockState == UnlockStateShaking;
        var fadingTarget = isUnlockTarget && _unlockState == UnlockStateFading;
        var disabledLook = lockedLook || shakingTarget;
        // 1051 423: highlight = mIsOver && index != mUnlockChallengeIndex (disabled non-target cells can hover).
        var highlight = !unavailable && _hoverIndex == index && !isUnlockTarget;
        var iconTint = Colors.White;
        if (disabledLook)
            iconTint = DisabledTint;
        else if (fadingTarget)
        {
            var v = LinearCurve(50f, 25f, _unlockCounter, 92f, 255f) / 255f;
            iconTint = new Color(v, v, v, 1f);
        }
        DrawIconCel(entry, pos, iconTint);
        var frame = highlight ? _challengeWindow : _challengeWindowHighlight;
        if (frame != null)
            DrawTextureRect(frame, new Rect2(pos.X - 6f, pos.Y - 2f, frame.GetWidth(), frame.GetHeight()), false, Colors.White);
        var nameColor = highlight ? NameHoverColor : NameColor;
        if (disabledLook)
        {
            DrawWrappedName("?", pos, false, nameColor);
        }
        else
        {
            var name = ChallengeMenuStrings.Get(entry.NameKey, _chinese);
            DrawWrappedName(name, pos, entry.Page == ChallengeMenuPage.Survival, nameColor);
        }
        if (isUnlockTarget)
        {
            // 1051 473-484: the unlock target always draws the lock instead of record overlays.
            if (fadingTarget && _lockOpen != null)
            {
                var a = LinearCurve(25f, 0f, _unlockCounter, 255f, 0f) / 255f;
                DrawTextureRect(_lockOpen, new Rect2(pos.X + 24f, pos.Y + 9f, LockLogicalWidth * 0.7f, LockLogicalWidth * 0.7f),
                    false, new Color(1f, 1f, 1f, a));
            }
            else if (_lock != null)
            {
                DrawTextureRect(_lock, new Rect2(pos.X + 24f + _unlockShakeX, pos.Y + 9f + _unlockShakeY,
                    LockLogicalWidth * 0.7f, LockLogicalWidth * 0.7f), false, Colors.White);
            }
            return;
        }
        // 1051 485-508: record > 0 draws the beaten trophy / endless caption; otherwise a
        // disabled (locked or port-unavailable) cell draws lock.png.
        var hasRecord = ChallengeMenuCatalog.TryGetRecord(Records, entry.LevelId, out var record) && record > 0;
        if (hasRecord)
        {
            DrawRecordOverlay(entry, pos);
            return;
        }
        if (lockedLook && _lock != null)
            DrawTextureRect(_lock, new Rect2(pos.X + 24f, pos.Y + 9f, LockLogicalWidth * 0.7f, LockLogicalWidth * 0.7f),
                false, Colors.White);
    }

    private void DrawIconCel(ChallengeMenuEntry entry, Vector2 pos, Color tint)
    {
        var strip = entry.Page == ChallengeMenuPage.Survival ? _survivalThumbnails : _challengeThumbnails;
        if (strip == null) return;
        var celWidth = 80f;
        var celHeight = 65f;
        if (entry.IconIndex < 0 || (entry.IconIndex + 1) * celWidth > strip.GetWidth() + 0.5f) return;
        var src = new Rect2(entry.IconIndex * celWidth, 0f, celWidth, celHeight);
        var dst = new Rect2(pos.X + 13f, pos.Y + 4f, celWidth, celHeight);
        DrawTextureRectRegion(strip, dst, src, tint);
    }

    /// <summary>ChallengeScreen.cpp 448-515: the original 13-character / half-position space split.</summary>
    private void DrawWrappedName(string name, Vector2 pos, bool survivalEnabledEntry, Color color)
    {
        if (string.IsNullOrEmpty(name)) return;
        // v1.1.0 V128-48: the source (ChallengeScreen.cpp 437-467) counts std::string units
        // (1 byte per ASCII char, 2 per GBK CJK glyph in CN_V2) and splits only at spaces.
        // There is no width measurement and no character breaking. Reference checks:
        // docs/evidence/v1.0.28/reference/shots/mg_list.png + sv_list.png measured in the
        // v1.1.0 menu evidence (7-glyph no-space CN names sit at y+88, "你看， 他们像柱子一样"
        // wraps at its space).
        if (ChallengeMenuCatalog.NameUnitLength(name) < (int)AutoWrapChars)
        {
            DrawBaselineCentered(this, _fontName, name, pos.X + 52f, pos.Y + 96f, color);
            return;
        }
        var (line1, line2) = ChallengeMenuCatalog.NameLines(name, survivalEnabledEntry);
        if (line2.Length == 0)
        {
            // Original: long name without a space stays on one line at the two-line first baseline.
            DrawBaselineCentered(this, _fontName, name, pos.X + 52f, pos.Y + 88f, color);
            return;
        }
        DrawBaselineCentered(this, _fontName, line1, pos.X + 52f, pos.Y + 88f, color);
        DrawBaselineCentered(this, _fontName, line2, pos.X + 52f, pos.Y + 102f, color);
    }

    private void DrawRecordOverlay(ChallengeMenuEntry entry, Vector2 pos)
    {
        if (!ChallengeMenuCatalog.TryGetRecord(Profile?.ChallengeRecords, entry.LevelId, out var record) || record <= 0)
            return;
        if (ChallengeMenuCatalog.IsBeaten(entry, record))
        {
            if (_minigameTrophy != null)
                DrawTextureRect(_minigameTrophy, new Rect2(pos.X - 6f, pos.Y - 2f, _minigameTrophy.GetWidth(), _minigameTrophy.GetHeight()),
                    false, Colors.White);
            return;
        }
        if (!entry.IsEndless) return;
        var text = ChallengeMenuCatalog.RecordText(entry, record, _chinese);
        if (string.IsNullOrEmpty(text)) return;
        if (entry.Page == ChallengeMenuPage.Survival)
        {
            var box = new Rect2(pos.X, pos.Y + 15f, 96f, 200f);
            if (_chinese)
            {
                DrawAchievementWrappedCn(text, box);
            }
            else
            {
                DrawWrappedCentered(this, text, box, _fontAchievementOutline, Colors.White);
                DrawWrappedCentered(this, text, box, _fontAchievementFill, RedTextColor);
            }
        }
        else
        {
            if (_chinese)
            {
                DrawAchievementLineCn(text, pos.X + 48f, pos.Y + 48f);
            }
            else
            {
                DrawBaselineCentered(this, _fontAchievementOutline, text, pos.X + 48f, pos.Y + 48f, Colors.White);
                DrawBaselineCentered(this, _fontAchievementFill, text, pos.X + 48f, pos.Y + 48f, RedTextColor);
            }
        }
    }

    private void DrawAchievementLineCn(string text, float centerX, float baselineY)
    {
        var font = _fontAchievementFill;
        if (font == null) return;
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                DrawBaselineCentered(this, font, text, centerX + dx, baselineY + dy, Colors.White);
            }
        DrawBaselineCentered(this, font, text, centerX, baselineY, RedTextColor);
    }

    private void DrawAchievementWrappedCn(string text, Rect2 box)
    {
        var font = _fontAchievementFill;
        if (font == null) return;
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", string.Empty).Split('\n'))
            WrapParagraph(paragraph, font, box.Size.X, lines);
        var centerX = box.Position.X + box.Size.X * 0.5f;
        var y = box.Position.Y + font.Base;
        foreach (var line in lines)
        {
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    DrawBaselineCentered(this, font, line, centerX + dx, y + dy, Colors.White);
                }
            DrawBaselineCentered(this, font, line, centerX, y, RedTextColor);
            y += font.LineHeight;
        }
    }

    private static void DrawWrappedCentered(CanvasItem canvas, string text, Rect2 box, MenuFont? font, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", string.Empty).Split('\n'))
            WrapParagraph(paragraph, font, box.Size.X, lines);
        var y = box.Position.Y + font.Base;
        foreach (var line in lines)
        {
            DrawBaselineCentered(canvas, font, line, box.Position.X + box.Size.X * 0.5f, y, color);
            y += font.LineHeight;
        }
    }

    private static void WrapParagraph(string paragraph, MenuFont font, float width, List<string> lines)
    {
        if (paragraph.Length == 0) { lines.Add(string.Empty); return; }
        var current = new System.Text.StringBuilder();
        foreach (var word in SplitKeepSpaces(paragraph))
        {
            var candidate = current.ToString() + word;
            if (current.Length > 0 && font.Measure(candidate.TrimEnd(), 1f) > width)
            {
                lines.Add(current.ToString().TrimEnd());
                current.Clear();
            }
            current.Append(word);
        }
        if (current.Length > 0) lines.Add(current.ToString().TrimEnd());
    }

    private static IEnumerable<string> SplitKeepSpaces(string text)
    {
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != ' ') continue;
            yield return text.Substring(start, i - start + 1);
            start = i + 1;
        }
        if (start < text.Length) yield return text.Substring(start);
    }

    /// <summary>1051 ChallengeScreen::UpdateToolTip 625-697: NeedsOneTrophy cells show the
    /// original unlock hint (FINISH_ADVENTURE / ONE_MORE_* / 10_SURVIVAL); port-unavailable
    /// cells keep the scope notice; Hidden cells never show a tooltip.</summary>
    private string TooltipTextFor(int index)
    {
        if (index < 0 || index >= _entries.Count) return string.Empty;
        var entry = _entries[index];
        var gate = GateAt(index);
        if (gate == ChallengeGate.NeedsOneTrophy)
        {
            var key = ChallengeMenuCatalog.UnlockTooltipKey(entry, _adventureFinished, Records);
            return key.Length > 0 ? ChallengeMenuStrings.Get(key, _chinese) : string.Empty;
        }
        if (gate == ChallengeGate.Unlocked && IsUnavailable(entry))
            return ChallengeMenuStrings.Get(NoticeKey, _chinese);
        return string.Empty;
    }

    private void DrawTooltip()
    {
        if (_hoverIndex < 0 || _hoverIndex >= _entries.Count) return;
        var entry = _entries[_hoverIndex];
        var text = TooltipTextFor(_hoverIndex);
        if (string.IsNullOrEmpty(text)) return;
        var font = _fontTooltip;
        if (font == null) return;
        var lines = WrapTooltip(text, font, TooltipWrapWidth);
        var maxWidth = 0f;
        foreach (var line in lines) maxWidth = Mathf.Max(maxWidth, font.Measure(line, 1f));
        var width = maxWidth + 10f;
        var ascent = font.Base;
        var height = 6f + lines.Count * ascent + lines.Count * 2f - 2f;
        var rect = ChallengeMenuCatalog.TileRect(entry);
        var posX = rect.Position.X + 52f - width * 0.5f;
        if (posX < 0f) posX = 0f;
        else if (posX + width > SurfaceWidth) posX = SurfaceWidth - width;
        var posY = rect.Position.Y;
        if (posY < 0f) posY = 0f;
        else if (posY + height > SurfaceHeight) posY = SurfaceHeight - height;
        var panel = new Rect2(posX, posY, width, height);
        DrawRect(panel, TooltipBackColor);
        DrawRect(new Rect2(posX, posY, width - 1f, height - 1f), Colors.Black, false, 1f);
        var baseline = posY + 1f + ascent;
        foreach (var line in lines)
        {
            DrawBaselineCentered(this, font, line, posX + width * 0.5f, baseline, Colors.Black);
            baseline += ascent + 2f;
        }
    }

    /// <summary>ToolTipWidget::GetLines for the empty title/warning case (mGetsLinesWidth=100).</summary>
    private static List<string> WrapTooltip(string text, MenuFont font, float limit)
    {
        var lines = new List<string>();
        var current = new System.Text.StringBuilder();
        var width = 0f;
        foreach (var ch in text)
        {
            if (ch == '\r') continue;
            if (ch == '\n')
            {
                lines.Add(current.ToString());
                current.Clear();
                width = 0f;
                continue;
            }
            width += font.Measure(ch.ToString(), 1f);
            if (ch == ' ')
            {
                if (width >= limit && current.Length > 0)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    width = 0f;
                    continue;
                }
                current.Append(ch);
                continue;
            }
            if (ch > 127 && width >= limit && current.Length > 0)
            {
                lines.Add(current.ToString());
                current.Clear();
                width = 0f;
            }
            current.Append(ch);
        }
        if (current.Length > 0) lines.Add(current.ToString());
        if (lines.Count == 0) lines.Add(string.Empty);
        return lines;
    }

    // ------------------------------------------------------------------------ back button

    private void DrawBackButton()
    {
        if (_backNormal == null) return;
        var rect = BackButtonRect;
        var hover = rect.HasPoint(_hoverPoint());
        var down = _backDown && hover;
        var texture = hover && _backGlow != null ? _backGlow : _backNormal;
        DrawTextureRect(texture, new Rect2(rect.Position + (down ? Vector2.One : Vector2.Zero), rect.Size), false, Colors.White);
        var font = _fontName;
        if (font == null) return;
        var label = BackLabel;
        var labelWidth = (int)font.Measure(label, 1f);
        var ascent = font.Base;
        // NewLawnButton::Draw: aFontX = mTranslateX(1) + (mWidth - StringWidth)/2 and
        // aFontY = mTranslateY(1) + (mHeight - ascent/6 + ascent - 1)/2 -- all integer math.
        var fontX = rect.Position.X + 1 + ((int)rect.Size.X - labelWidth) / 2 + (down ? 1 : 0);
        var fontY = rect.Position.Y + 1 + ((int)rect.Size.Y - ascent / 6 + ascent - 1) / 2 + (down ? 1 : 0);
        DrawBaseline(this, font, label, fontX, fontY, NameColor);
    }

    private Vector2 _hoverPoint() => _hoverLocal;

    private static void DrawBaseline(CanvasItem canvas, MenuFont font, string text, float x, float baseline, Color color)
    {
        var bounds = font.InkBounds(text, 1f);
        font.Draw(canvas, text, new Vector2(x + bounds.Left, baseline + bounds.Top), 1f, color);
    }
}
