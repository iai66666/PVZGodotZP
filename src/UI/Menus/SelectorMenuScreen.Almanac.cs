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
///     almanac-only shadow when it is the sole entry, key-only shadow for Store alone, hidden
///     while neither entry is available (original GameSelector::SyncButtons four-state rule).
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
    private const string KeyShadowSymbol = "IMAGE_REANIM_SELECTORSCREEN_KEY_SHADOW";

    private AlmanacOverlay? _almanacOverlay;
    private MenuButton? _almanacButton;
    private int _almanacShadowState = -1;
    private bool _almanacShadowSymbolTried;
    private bool _almanacShadowSymbolReady;
    private bool _keyShadowSymbolTried;
    private bool _keyShadowSymbolReady;

    public bool IsAlmanacOverlayOpen() =>
        _almanacOverlay != null && GodotObject.IsInstanceValid(_almanacOverlay);

    public AlmanacOverlay? ActiveAlmanac => IsAlmanacOverlayOpen() ? _almanacOverlay : null;

    public MenuButton? AlmanacButton =>
        _almanacButton != null && GodotObject.IsInstanceValid(_almanacButton) ? _almanacButton : null;

    public bool IsAlmanacUnlocked => AlmanacRules.CanShowAlmanac(AlmanacCatalog.Embedded,
        _userProfile?.Level ?? 1, _userProfile?.AdventureFinished ?? false);

    public bool IsAlmanacButtonVisible => AlmanacButton?.Visible == true;

    /// <summary>Ensures the original Almanac entry from _Ready and after a profile rebuild.
    /// It exists even while locked (hidden); visibility follows CanShowAlmanac every frame.</summary>
    private void CreateAlmanacButton()
    {
        if (_almanacButton != null && GodotObject.IsInstanceValid(_almanacButton))
            return;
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
        var unlocked = IsAlmanacUnlocked;
        var button = new MenuButton
        {
            Name = "AlmanacButton",
            Normal = normal,
            Hover = hover ?? normal,
            Position = bgRight + new Vector2(AlmanacTrackOffsetX, AlmanacTrackOffsetY),
            Size = normal.GetSize(),
            Visible = unlocked,
            Font = _font24,
            ZIndex = 40,
        };
        button.MouseEntered += () => PlaySound(_bleep);
        button.Pressed += OnAlmanacButtonPressed;
        AddChild(button);
        _almanacButton = button;
        // Deliberately NOT added to _buttons: r18 SelectorHitR18Probe asserts the exact
        // original buttons in _buttons+_labelButtons. UpdateAlmanacMenu toggles MouseFilter
        // from the menu phase/modals, and DestroyDynamicMenuNodes discards _almanacButton
        // explicitly on a profile switch (CreateMenuButtons/EnsureMenuEntryButtons recreates it).
        UpdateAlmanacMenu(0.0);
        GD.Print($"STARTUP selector almanac button created unlocked={unlocked} pos={button.Position} size={button.Size}");
    }

    /// <summary>Opening paints the entry widgets at their live tracked positions but keeps
    /// them mouse-transparent. Once anim_open hands over to Sign/Idle they accept hover and
    /// clicks like the original buttons, unless a modal dialog/transition owns the menu.</summary>
    private bool IsMenuEntryInteractive()
    {
        if (_phase is not (Phase.Sign or Phase.Idle) || _transitioning || HasOpenDialog())
            return false;
        return _options == null || !GodotObject.IsInstanceValid(_options);
    }

    /// <summary>Per-frame owner for both entries and the SyncButtons shadow state. Safe from
    /// _Ready (phase Opening) and after every menu/profile rebuild.</summary>
    private void UpdateMenuEntryButtons(double delta)
    {
        UpdateAlmanacMenu(delta);
        UpdateStoreMenu();
        // v1.0.28: the Zen Garden water-can entry is removed from the selector (user request).
        UpdateAlmanacShadow();
    }

    private void EnsureMenuEntryButtons()
    {
        CreateAlmanacButton();
        CreateStoreButton();
        // v1.0.28: no CreateZenGardenButton (Zen Garden entry removed).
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
                var size = button.Normal?.GetSize() ?? button.Size;
                if (button.Size != size)
                    button.Size = size;
            }
            var unlocked = IsAlmanacUnlocked;
            if (button.Visible != unlocked)
                button.Visible = unlocked;
            // Original sets mMouseVisible=true as soon as anim_open finishes and anim_sign
            // starts. Opening remains mouse-transparent; Starting and modals are non-interactive.
            var filter = IsMenuEntryInteractive() ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            if (button.MouseFilter != filter)
                button.MouseFilter = filter;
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

    /// <summary>Original GameSelector::SyncButtons almanac_key_shadow handling, independent
    /// of whether either MenuButton node exists yet. States: 0=hidden (neither entry),
    /// 1=default combined art (both), 2=almanac-only override, 3=key-only override (Store alone).</summary>
    private void UpdateAlmanacShadow() =>
        ApplyAlmanacShadowState(IsAlmanacUnlocked, IsStoreUnlocked);

    private void ApplyAlmanacShadowState(bool almanacAvailable, bool storeAvailable)
    {
        if (_menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var state = almanacAvailable ? (storeAvailable ? 1 : 2) : (storeAvailable ? 3 : 0);
        if (state == 2 && !EnsureAlmanacShadowTexture())
            state = 1;
        if (state == 3 && !EnsureKeyShadowTexture())
            state = 1;
        if (state == _almanacShadowState)
            return;
        _almanacShadowState = state;
        if (state == 0)
        {
            _menu.HiddenTracks.Add(AlmanacShadowTrack);
            _menu.TrackImageOverrides.Remove(AlmanacShadowTrack);
        }
        else if (state == 2)
        {
            _menu.HiddenTracks.Remove(AlmanacShadowTrack);
            _menu.SetTrackImageOverride(AlmanacShadowTrack, AlmanacShadowSymbol);
        }
        else if (state == 3)
        {
            _menu.HiddenTracks.Remove(AlmanacShadowTrack);
            _menu.SetTrackImageOverride(AlmanacShadowTrack, KeyShadowSymbol);
        }
        else
        {
            // Both entries use the authored combined almanac+key shadow.
            _menu.HiddenTracks.Remove(AlmanacShadowTrack);
            _menu.TrackImageOverrides.Remove(AlmanacShadowTrack);
        }
        _menu.QueueRedraw();
        GD.Print($"STARTUP selector almanac shadow state={state} unlocked={almanacAvailable} store={storeAvailable}");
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
        RegisterSelectorTexture(AlmanacShadowSymbol, texture, "almanac button shadow");
        _almanacShadowSymbolReady = true;
        return true;
    }

    private bool EnsureKeyShadowTexture()
    {
        if (_keyShadowSymbolReady)
            return true;
        if (_keyShadowSymbolTried)
            return false;
        _keyShadowSymbolTried = true;
        var texture = _assets.MenuLayer?.Texture("images/SelectorScreen_key_shadow.png");
        if (texture == null)
            return false;
        RegisterSelectorTexture(KeyShadowSymbol, texture, "selector key-only shadow");
        _keyShadowSymbolReady = true;
        return true;
    }

    private void OnAlmanacButtonPressed()
    {
        if (!IsMenuEntryInteractive())
            return;
        PlaySound(_tap);
        OpenAlmanac(false);
    }

    /// <summary>GameSelector_Almanac: DoAlmanacDialog()-&gt;WaitForResult(true); the selector
    /// stays underneath and the title theme resumes when the dialog closes.</summary>
    private void OpenAlmanac(bool firstRun)
    {
        if (!IsMenuEntryInteractive())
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
