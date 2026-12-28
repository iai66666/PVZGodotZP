using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r67 store entry, kept in this partial file so SelectorMenuScreen.cs only gains narrow hooks.
/// Original GameSelector constructs mStoreButton in its ctor (130x89), SyncButtons sets its
/// visibility from CanShowStore (HasFinishedAdventure || Level &gt;= 25), and TrackButton
/// follows SelectorScreen_BG_Right +(334,441) every Update. At rest BG_Right=(71,41), so the
/// live entry sits at (405,482); the authored track offset also moves it up with the tombstone.
/// </summary>
public partial class SelectorMenuScreen
{
    private static readonly Vector2 StoreButtonSize = new(130f, 89f);
    private const float StoreTrackOffsetX = 334f;
    private const float StoreTrackOffsetY = 441f;
    private StoreScreenOverlay? _storeOverlay;
    private MenuButton? _storeButton;
    private bool _shopPreviewRequested;
    private string _shopPreviewVariant = StorePreviewFixture.DefaultVariant;
    private bool _shopPreviewReset;
    private bool _shopPreviewScheduled;

    public MenuButton? StoreButton =>
        _storeButton != null && GodotObject.IsInstanceValid(_storeButton) ? _storeButton : null;

    public bool IsStoreUnlocked =>
        _userProfile != null && StoreRules.CanShowStoreEntry(StoreCatalog.LoadEmbedded(),
            _userProfile.Level, _userProfile.AdventureFinished);

    public bool IsStoreButtonVisible => StoreButton?.Visible == true;

    /// <summary>Called at the end of ParseStartupArgs, before LoadOrCreate: dev/test fixture only.</summary>
    private void ParseStorePreviewArgs()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            var key = (equals >= 0 ? text[..equals] : text).ToLowerInvariant();
            var value = equals >= 0 ? text[(equals + 1)..] : "true";
            if (key == "startup-shop-preview")
            {
                var off = value.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                          value.Equals("off", StringComparison.OrdinalIgnoreCase) ||
                          value.Equals("0", StringComparison.Ordinal);
                _shopPreviewRequested = !off;
                if (!off && value.Length > 0 && !value.Equals("true", StringComparison.OrdinalIgnoreCase))
                    _shopPreviewVariant = value;
            }
            else if (key == "startup-shop-preview-reset")
            {
                _shopPreviewReset = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
            }
        }
        if (!_shopPreviewRequested)
            return;
        StorePreviewFixture.Prepare(_shopPreviewVariant, _shopPreviewReset);
    }

    /// <summary>Ensures the original Store entry from _Ready and after a profile rebuild. The
    /// node exists even while locked (hidden); Visible follows CanShowStore every frame.</summary>
    private void CreateStoreButton()
    {
        if (_storeButton != null && GodotObject.IsInstanceValid(_storeButton))
            return;
        _storeButton = null;
        if (_userProfile == null || _menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var unlocked = IsStoreUnlocked;
        var normal = _localization?.Texture("images/SelectorScreen_Store.png")
                     ?? _assets.MenuLayer?.Texture("images/SelectorScreen_Store.png");
        var hover = _localization?.Texture("images/SelectorScreen_StoreHighlight.png")
                    ?? _assets.MenuLayer?.Texture("images/SelectorScreen_StoreHighlight.png");
        if (normal == null && hover == null)
        {
            GD.PushWarning("STARTUP selector: store button textures missing");
            return;
        }
        var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var button = new MenuButton
        {
            Name = "StoreButton",
            Normal = normal,
            Hover = hover,
            Position = bgRight + new Vector2(StoreTrackOffsetX, StoreTrackOffsetY),
            Size = StoreButtonSize,
            Visible = unlocked,
            Font = _font24,
            ZIndex = 40,
        };
        button.MouseEntered += () => PlaySound(_bleep);
        button.Pressed += () =>
        {
            PlaySound(_grave);
            OpenStore();
        };
        AddChild(button);
        // Keep r18's existing _buttons contract: eligible StoreButton was historically listed
        // here, while the newly-created locked/hidden one must not change the exact count.
        // DestroyDynamicMenuNodes frees both cases explicitly; eligible entries are also in
        // _buttons so the Adventure start disables them with the rest of the active buttons.
        if (unlocked)
            _buttons.Add(button);
        _storeButton = button;
        UpdateStoreMenu();
        GD.Print($"STARTUP selector store button created visible={unlocked} level={_userProfile.Level} finished={_userProfile.AdventureFinished} " +
                 $"texture={(normal != null)} preview={_shopPreviewRequested}");
        if (_shopPreviewRequested && !_shopPreviewScheduled && unlocked)
            ScheduleShopPreview();
    }

    /// <summary>Per-frame TrackButton(mStoreButton, SelectorScreen_BG_Right, 334, 441) plus
    /// SyncButtons visibility and the same Sign/Idle interactivity window as the normal entries.</summary>
    private void UpdateStoreMenu()
    {
        var button = _storeButton;
        if (button == null || !GodotObject.IsInstanceValid(button))
            return;
        if (_menu != null && GodotObject.IsInstanceValid(_menu))
        {
            var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
            var target = bgRight + new Vector2(StoreTrackOffsetX, StoreTrackOffsetY);
            if (button.Position != target)
                button.Position = target;
            if (button.Size != StoreButtonSize)
                button.Size = StoreButtonSize;
        }
        var unlocked = IsStoreUnlocked;
        if (button.Visible != unlocked)
            button.Visible = unlocked;
        var filter = IsMenuEntryInteractive() ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (button.MouseFilter != filter)
            button.MouseFilter = filter;
    }

    private void ScheduleShopPreview()
    {
        _shopPreviewScheduled = true;
        var timer = GetTree().CreateTimer(0.65);
        timer.Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
                return;
            if (IsStoreOverlayOpen() || _transitioning)
                return;
            if (_phase is not (Phase.Sign or Phase.Idle))
            {
                _shopPreviewScheduled = false;
                ScheduleShopPreview();
                return;
            }
            OpenStore();
        };
    }

    private bool IsStoreOverlayOpen() =>
        _storeOverlay != null && GodotObject.IsInstanceValid(_storeOverlay);

    /// <summary>
    /// r141: GameSelector::Update (reference 775-782) — once the Adventure start animation has
    /// finished (mStartingGameCounter &gt; 450) and the persistent magic taco flag targets this
    /// level, the original shows the store, SetupForIntro(601), waits for it to close and only
    /// then starts the level. This is the fallback entry after quitting/restarting at 4-5; the
    /// normal path is the AwardScreen CONTINUE (aLevel 35) which uses the same 601 dialogue.
    /// Everything is flag/target driven (target = next ordinal recorded by the taco reward);
    /// no level id is hardcoded here.
    /// </summary>
    private bool TryOpenMagicTacoStoreIntro(string requestedLevelId)
    {
        var profile = _userProfile;
        if (profile == null || _storeOverlay != null && GodotObject.IsInstanceValid(_storeOverlay))
            return false;
        if (!TacoRewardRules.ShouldOpenStoreIntro(profile.NeedsMagicTacoReward, profile.Level, profile.MagicTacoRewardLevel))
            return false;
        var overlay = new StoreScreenOverlay
        {
            Name = "MagicTacoStoreOverlay",
            Assets = _assets,
            Localization = _localization,
            Profile = profile,
            IntroDialogue = true,
            IntroDialogIndex = TacoRewardRules.StoreIntroDialog,
        };
        overlay.Closed = () =>
        {
            var wasCurrent = ReferenceEquals(_storeOverlay, overlay);
            if (wasCurrent)
                _storeOverlay = null;
            if (!wasCurrent || !GodotObject.IsInstanceValid(this) || !IsInsideTree())
                return;
            UpdateChangeUserHotspot();
            UpdateChangeUserVisual();
            // GameSelector: WaitForResult(true) then PreNewGame(ADVENTURE,false). The level is
            // re-resolved from the current profile (it was already advanced to the target level).
            var nextLevel = ResolveAdventureLevelId();
            LogEvent($"magic_taco_store_closed -> RequestBattle({nextLevel})");
            if (StartupTransition.Instance != null)
                StartupTransition.Instance.RequestBattle(nextLevel);
            else
                GD.PrintErr("STARTUP selector: StartupTransition autoload missing");
        };
        AddChild(overlay);
        _storeOverlay = overlay;
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        LogEvent($"magic_taco_store_open level={profile.Level} target={profile.MagicTacoRewardLevel} " +
                 $"intro={overlay.IntroDialogIndex} requested={requestedLevelId}");
        return true;
    }

    private void OpenStore()
    {
        if (_transitioning || IsStoreOverlayOpen() || _userProfile == null)
            return;
        if (_profileDialog != null && GodotObject.IsInstanceValid(_profileDialog))
            return;
        if (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay))
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        if (_phase is not (Phase.Sign or Phase.Idle))
            return;
        var catalog = StoreCatalog.LoadEmbedded();
        if (!StoreRules.CanShowStoreEntry(catalog, _userProfile.Level, _userProfile.AdventureFinished))
            return;
        var overlay = new StoreScreenOverlay
        {
            Name = "StoreScreenOverlay",
            Assets = _assets,
            Localization = _localization,
            Profile = _userProfile,
        };
        overlay.Closed = () =>
        {
            _storeOverlay = null;
            if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
                return;
            // SS:1001-1005 -> GameSelector.cpp 1186-1192: mGoToTreeNow -> KillGameSelector +
            // PreNewGame(GAMEMODE_TREE_OF_WISDOM,false). ZenGardenRouter performs the real swap.
            if (overlay.GoToTreeNow)
            {
                LogEvent("store_menu -> tree_of_wisdom");
                ZenGardenRouter.EnterTreeOfWisdom(_userProfile?.Name, fromZen: false, source: "store_menu");
                return;
            }
            UpdateChangeUserHotspot();
        };
        AddChild(overlay);
        _storeOverlay = overlay;
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        LogEvent($"store_open level={_userProfile.Level} finished={_userProfile.AdventureFinished} coins={_userProfile.Coins}");
    }
}
