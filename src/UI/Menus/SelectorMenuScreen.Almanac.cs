using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r67-almanac additions to the original GameSelector main menu:
///   * mAlmanacButton tracked to SelectorScreen_BG_Right +(256,387) (rest = 327,428), 99x99,
///     IMAGE_SELECTORSCREEN_ALMANAC / ..HIGHLIGHT (localized CN art when available); visible
///     only when CanShowAlmanac (AdventureFinished || Level &gt;= 15).
///   * almanac_key_shadow selector track: normal almanac shadow when the button is visible,
///     hidden while neither Almanac nor Store is available (original GameSelector::SyncButtons).
///   * click = DoAlmanacDialog()-&gt;WaitForResult(true): opens the full-screen AlmanacOverlay,
///     then returns to the unchanged main menu (title music still playing).
///   * first-run popup: profile.AlmanacPopupPending set by level completion crossing the
///     unlock threshold; opens the dialog once when the selector is idle, then clears it.
/// All other members live here so the shared SelectorMenuScreen.cs hunks stay minimal.
/// </summary>
public partial class SelectorMenuScreen
{
    private const float AlmanacTrackOffsetX = 256f;
    private const float AlmanacTrackOffsetY = 387f;
    private const string AlmanacShadowTrack = "almanac_key_shadow";
    private const string AlmanacShadowSymbol = "IMAGE_REANIM_SELECTORSCREEN_ALMANAC_SHADOW";

    private AlmanacOverlay? _almanacOverlay;
    private MenuButton? _almanacButton;
    private int _almanacShadowState = -1;
    private bool _almanacShadowSymbolTried;
    private bool _almanacShadowSymbolReady;

    public bool IsAlmanacOverlayOpen() =>
        _almanacOverlay != null && GodotObject.IsInstanceValid(_almanacOverlay);

    public AlmanacOverlay? ActiveAlmanac => IsAlmanacOverlayOpen() ? _almanacOverlay : null;

    public MenuButton? AlmanacButton =>
        _almanacButton != null && GodotObject.IsInstanceValid(_almanacButton) ? _almanacButton : null;

    public bool IsAlmanacUnlocked => AlmanacRules.CanShowAlmanac(AlmanacCatalog.Embedded,
        _userProfile?.Level ?? 1, _userProfile?.AdventureFinished ?? false);

    public bool IsAlmanacButtonVisible => AlmanacButton?.Visible == true;

    /// <summary>Called once from CreateMenuButtons after the normal stone buttons exist.</summary>
    private void CreateAlmanacButton()
    {
        _almanacButton = null;
        _almanacShadowState = -1;
        if (_userProfile == null || _menu == null)
            return;
        var normal = _localization?.Texture("images/SelectorScreen_Almanac.png")
                     ?? _assets.Texture("images/SelectorScreen_Almanac.png");
        var hover = _localization?.Texture("images/SelectorScreen_AlmanacHighlight.png")
                    ?? _assets.Texture("images/SelectorScreen_AlmanacHighlight.png");
        if (normal == null)
        {
            GD.PushWarning("STARTUP selector: almanac button texture missing");
            return;
        }
        var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var button = new MenuButton
        {
            Name = "AlmanacButton",
            Normal = normal,
            Hover = hover ?? normal,
            Position = bgRight + new Vector2(AlmanacTrackOffsetX, AlmanacTrackOffsetY),
            Size = normal.GetSize(),
            Font = _font24,
            ZIndex = 40,
        };
        button.MouseEntered += () => PlaySound(_bleep);
        button.Pressed += OnAlmanacButtonPressed;
        AddChild(button);
        _almanacButton = button;
        // Deliberately NOT added to _buttons: r18 SelectorHitR18Probe asserts the exact 7
        // original buttons in _buttons+_labelButtons. UpdateAlmanacMenu toggles MouseFilter
        // from _phase/_transitioning/HasOpenDialog, and DestroyDynamicMenuNodes discards
        // _almanacButton explicitly on a profile switch (CreateMenuButtons recreates it).
        UpdateAlmanacMenu(0.0);
        GD.Print($"STARTUP selector almanac button created unlocked={IsAlmanacUnlocked} pos={button.Position} size={button.Size}");
    }

    /// <summary>Per-frame: track the live BG_Right transform, reflect the unlock and handle the
    /// one-time first-run dialog. Called from _Process after UpdateChangeUserHotspot.</summary>
    private void UpdateAlmanacMenu(double delta)
    {
        var button = _almanacButton;
        if (button != null && GodotObject.IsInstanceValid(button))
        {
            if (_menu != null && GodotObject.IsInstanceValid(_menu))
            {
                var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
                var target = bgRight + new Vector2(AlmanacTrackOffsetX, AlmanacTrackOffsetY);
                if (button.Position != target)
                    button.Position = target;
            }
            var unlocked = IsAlmanacUnlocked;
            if (button.Visible != unlocked)
                button.Visible = unlocked;
            // Same interactivity window as the original mouse-visible GameSelector buttons:
            // only in SELECTOR_IDLE with no dialog over the menu.
            var interactive = _phase == Phase.Idle && !_transitioning && !HasOpenDialog();
            var filter = interactive ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            if (button.MouseFilter != filter)
                button.MouseFilter = filter;
            UpdateAlmanacShadow(unlocked);
        }

        // AwardScreen's first-run Almanac by proxy: the selector reaches idle with the pending
        // flag saved by the completed level; open exactly once, then clear + save the flag.
        if (_phase == Phase.Idle && !_transitioning && _userProfile != null &&
            _userProfile.AlmanacPopupPending && IsAlmanacUnlocked && !HasOpenDialog() &&
            (_options == null || !GodotObject.IsInstanceValid(_options)))
        {
            GD.Print("STARTUP selector almanac first-run auto popup");
            OpenAlmanac(true);
        }
    }

    private bool IsStoreVisibleForAlmanacShadow()
    {
        // r67-shop adds MenuButton "StoreButton" via its own partial file. When present and
        // visible the original SyncButtons leaves the default key shadow and hides the
        // almanac-only shadow override; without it no store exists yet.
        var store = GetNodeOrNull<Control>("StoreButton");
        return store != null && GodotObject.IsInstanceValid(store) && store.Visible;
    }

    /// <summary>Original GameSelector::SyncButtons almanac_key_shadow handling:
    /// almanac visible + store closed -&gt; SelectorScreen_almanac_shadow.png;
    /// either visible -&gt; default key shadow; neither -&gt; track hidden.</summary>
    private void UpdateAlmanacShadow(bool unlocked)
    {
        if (_menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var storeOpen = IsStoreVisibleForAlmanacShadow();
        var state = unlocked ? (storeOpen ? 1 : 2) : (storeOpen ? 1 : 0);
        if (state == 2 && !EnsureAlmanacShadowTexture())
            state = 1;
        if (state == _almanacShadowState)
            return;
        _almanacShadowState = state;
        if (state == 0)
        {
            _menu.HiddenTracks.Add(AlmanacShadowTrack);
            _menu.TrackImageOverrides.Remove(AlmanacShadowTrack);
        }
        else if (state == 1)
        {
            _menu.HiddenTracks.Remove(AlmanacShadowTrack);
            _menu.TrackImageOverrides.Remove(AlmanacShadowTrack);
        }
        else
        {
            _menu.HiddenTracks.Remove(AlmanacShadowTrack);
            _menu.SetTrackImageOverride(AlmanacShadowTrack, AlmanacShadowSymbol);
        }
        _menu.QueueRedraw();
        GD.Print($"STARTUP selector almanac shadow state={state} unlocked={unlocked} store={storeOpen}");
    }

    private bool EnsureAlmanacShadowTexture()
    {
        if (_almanacShadowSymbolReady)
            return true;
        if (_almanacShadowSymbolTried)
            return false;
        _almanacShadowSymbolTried = true;
        var texture = _assets.MenuLayer?.Texture("images/SelectorScreen_almanac_shadow.png");
        if (texture == null)
            return false;
        _selector.SetTexture(AlmanacShadowSymbol, new ReanimTextureInfo(texture, 1, 1, "almanac button shadow"));
        _almanacShadowSymbolReady = true;
        return true;
    }

    private void OnAlmanacButtonPressed()
    {
        if (_phase != Phase.Idle || _transitioning || HasOpenDialog())
            return;
        PlaySound(_tap);
        OpenAlmanac(false);
    }

    /// <summary>GameSelector_Almanac: DoAlmanacDialog()-&gt;WaitForResult(true); the selector
    /// stays underneath and the title theme resumes when the dialog closes.</summary>
    private void OpenAlmanac(bool firstRun)
    {
        if (_phase != Phase.Idle || _transitioning || HasOpenDialog())
            return;
        if (!IsAlmanacUnlocked || _userProfile == null || _assets.MenuLayer == null)
            return;
        var overlay = new AlmanacOverlay
        {
            Name = "AlmanacOverlay",
            Assets = _assets,
            Localization = _localization,
            Profile = _userProfile,
        };
        overlay.PlayCue = cue =>
        {
            if (cue == "grave")
                PlaySound(_grave);
            else
                PlaySound(_tap);
        };
        overlay.Closed = () =>
        {
            _almanacOverlay = null;
            StartupTransition.Instance?.EnsureMenuMusic(_assets.Sound("menu_bgm.ogg"));
            UpdateChangeUserHotspot();
            LogEvent("almanac_closed");
        };
        _almanacOverlay = overlay;
        AddChild(overlay);
        UpdateChangeUserHotspot();
        LogEvent(firstRun ? "almanac_first_run_open" : "almanac_open");

        if (_userProfile.AlmanacPopupPending)
        {
            // Consume the one-time first-run flag on a fresh copy so the save cannot overwrite
            // concurrent profile changes made during the battle (coins, unlocks, ...).
            var fresh = UserProfileStore.LoadOrCreate();
            if (fresh.AlmanacPopupPending)
            {
                fresh.AlmanacPopupPending = false;
                UserProfileStore.Save(fresh);
            }
            _userProfile = fresh;
        }
    }
}
