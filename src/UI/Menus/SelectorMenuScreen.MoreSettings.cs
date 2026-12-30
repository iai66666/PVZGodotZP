using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r106: main-menu 16:9 selector variant + the normal More Settings page host. The old r105
/// standalone menu button is gone; the entry lives in OptionsOverlay. This partial keeps the
/// main-menu wide selector logic only.
/// </summary>
public partial class SelectorMenuScreen
{
    private ReanimDefinition _originalSelector = null!;
    private ReanimDefinition? _wideSelector;
    private bool _selectorArtWide;
    private MoreSettingsPage? _moreSettingsPage;

    public bool IsMoreSettingsOpen() =>
        _moreSettingsPage != null && GodotObject.IsInstanceValid(_moreSettingsPage);

    public MoreSettingsPage? ActiveMoreSettings => IsMoreSettingsOpen() ? _moreSettingsPage : null;
    public MoreSettingsPage? ActiveMoreSettingsPage => ActiveMoreSettings;

    public bool SelectorArtIsWide => _selectorArtWide;
    public ReanimDefinition? WideSelectorDefinition => _wideSelector;
    public ReanimDefinition OriginalSelectorDefinition => _originalSelector;

    /// <summary>r105: in a real wide viewport the unclipped menu root accepts pointer input over
    /// the whole visible span (so the normal More Settings page receives every click and margin
    /// clicks are consumed by the menu's dialog guards). At 4:3 this is exactly 800x600.</summary>
    public override bool _HasPoint(Vector2 point)
    {
        var half = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
        if (half <= 0.01f)
            return point.X >= 0f && point.Y >= 0f && point.X < 800f && point.Y < 600f;
        return point.X >= -half - 0.01f && point.X <= 800f + half + 0.01f &&
               point.Y >= -0.01f && point.Y <= 600f + 0.01f;
    }

    /// <summary>r106: invoked by the OptionsOverlay 'More Settings' stone button. It is a
    /// normal page (not a draggable dialog): opened from Options and Back/Escape returns to
    /// Options. Nothing is position-offset; the root's centered 800x600 content is kept.</summary>
    private void OpenMoreSettingsPage(bool returnToOptions)
    {
        if (IsMoreSettingsOpen())
            return;
        if (_phase is not (Phase.Sign or Phase.Idle) || _transitioning || HasOpenDialog())
            return;
        if (_assets.MenuLayer == null)
            return;
        // r107 audio: NO extra tap here. The OptionsOverlay 'More Settings' stone already
        // plays the one original MenuAudio.PlayClick() when it is activated; the page open
        // itself is silent, and Back/Esc plays exactly one click in MoreSettingsPage.ClosePage.
        var page = new MoreSettingsPage
        {
            Name = "MoreSettingsPage",
            Assets = _assets.MenuLayer,
            Localization = _localization,
        };
        page.Closed = () =>
        {
            _moreSettingsPage = null;
            // r107: if the HD checkbox was toggled on this page, recreate the main-menu asset
            // layer so returning to Options already shows the new textures (no app restart).
            if (page.HdTexturesToggled)
                RefreshAssetsForHdChange();
            UpdateChangeUserHotspot();
            LogEvent("more_settings_closed");
            if (returnToOptions)
                OpenOptions();
        };
        _moreSettingsPage = page;
        AddChild(page);
        UpdateChangeUserHotspot();
        LogEvent("more_settings_open");
        GD.Print($"STARTUP selector MoreSettingsPage open mode={(returnToOptions ? "from_options" : "direct")} {WidescreenLayout.DescribeState()}");
    }

    /// <summary>
    /// r107: HD texture mode changed in MoreSettings. Re-create StartupAssets/MenuAssets, fonts
    /// and the selector definitions from disk (so the new MenuAssets/ReanimAssetLibrary HD
    /// snapshot is picked up), then rebuild the dynamic menu exactly like SwitchSelectorArtMode.
    /// Only called for the finished Sign/Idle menu (the only phases where MoreSettings is
    /// reachable); the page itself is already closing. 16:9-art selection is recomputed.
    /// </summary>
    private void RefreshAssetsForHdChange()
    {
        if (_phase is not (Phase.Sign or Phase.Idle) || _transitioning)
        {
            GD.Print($"HD selector refresh skipped phase={_phase} transitioning={_transitioning}");
            return;
        }
        var started = Time.GetTicksMsec();
        var assets = new StartupAssets();
        if (!assets.Validate())
        {
            GD.PrintErr("HD selector refresh: startup_slice validation failed; keeping the previous assets");
            return;
        }
        assets.LoadLocalization(_userProfile?.Language ?? string.Empty);
        _assets = assets;
        _localization = assets.Localization;
        _font12 = _localization?.SmallFont ?? _assets.Font("BrianneTod12");
        _font16 = _localization?.Font ?? _assets.Font("BrianneTod16");
        _font24 = _localization?.Font ?? _assets.Font("DwarvenTodcraft24");
        _originalSelector = _localization?.SelectorScreen
                            ?? _assets.Reanim("SelectorScreen")
                            ?? throw new InvalidOperationException("SelectorScreen reanim missing after HD refresh");
        _wideSelector = SelectorWideArtWanted() ? WidescreenArt.TryBuildWideSelector(_originalSelector) : null;
        _selectorArtWide = _wideSelector != null;
        _selector = _selectorArtWide ? _wideSelector! : _originalSelector;
        _pressSymbolRegistered = false;
        RegisterChangeUserPressTexture();

        // Same rebuild steps as SwitchSelectorArtMode (r105/r106 live 16:9 switch).
        DestroyDynamicMenuNodes();
        DiscardForRebuild(_background);
        _background = null!;
        foreach (var cloud in _clouds) DiscardForRebuild(cloud.Player);
        _clouds.Clear();
        foreach (var flower in _flowers) DiscardForRebuild(flower);
        _flowers.Clear();
        _flowerPlaying.Clear();
        DiscardForRebuild(_grass);
        _grass = null;
        _leafStarted = false;
        _leafCounter = 50f;
        DiscardForRebuild(GetNodeOrNull("Sky"));

        BuildSky();
        BuildClouds();
        BuildMenuReanim();
        BuildGrass();
        BuildFlowers();
        FinishRebuiltMenuAtIdle();
        QueueRedraw();
        GD.Print($"HD selector refresh done hdEnabled={_assets.MenuLayer?.HdTexturesEnabled} wide={_selectorArtWide} " +
                 $"ms={Time.GetTicksMsec() - started} {HdTexturePack.Describe()}");
    }

    /// <summary>v1.0.27 layout root fix: only select the 1066-wide S1 selector art when the
    /// whole native-wide picture is visible (logical visible width >= 1066, e.g. 1280x720 and
    /// 1920x1080 at 16:9). A 4:3-window/16:9-setting combination (800 logical width) and 16:10
    /// (960 logical width) previously used the wide variant with its 133px side bands cropped,
    /// which removed the 1051 BG_Left-relative trophy at content x=-123. Those now keep the
    /// original 800x600 selector art (black bars when the logical viewport is wider than 800),
    /// so the trophy sits at the 4:3 position (screen 10,310.2) and moves with BG_Left at every
    /// resolution/setting, with no per-trophy clamping.
    /// This is selector-local on purpose: other screens keep WidescreenArt.IsActive's contract.</summary>
    private bool SelectorWideArtWanted() =>
        WidescreenArt.IsActive(this) &&
        WidescreenLayout.VisibleSize(this).X >= WidescreenArt.WideWidth - 0.5f;

    /// <summary>
    /// Called each frame before menu animation updates. Only a full 1066-wide viewport + complete
    /// local wide art selects the S1 variant; OFF / 4:3 / 16:10 / missing art uses the original.
    /// Only Sign/Idle can toggle (the More Settings entry is reachable only then), so rebuilding
    /// the presentation at the finished anim_sign pose never interrupts anim_open.
    /// </summary>
    private void ApplySelectorArtModeIfNeeded()
    {
        if (_originalSelector == null)
            return;
        if (_phase is not (Phase.Sign or Phase.Idle) || _transitioning)
            return;
        var wantWide = SelectorWideArtWanted();
        if (!wantWide)
        {
            if (_selectorArtWide)
                SwitchSelectorArtMode(false);
            return;
        }
        if (_wideSelector == null)
            _wideSelector = WidescreenArt.TryBuildWideSelector(_originalSelector);
        if (_wideSelector == null || _selectorArtWide)
            return;
        SwitchSelectorArtMode(true);
    }

    private void SwitchSelectorArtMode(bool wide)
    {
        GD.Print($"WIDESCREEN selector mode -> {(wide ? "wide16x9" : "original800")} {WidescreenLayout.DescribeState()}");
        _selectorArtWide = wide;
        _selector = wide ? _wideSelector! : _originalSelector;

        // Remove the old presentation nodes (the open dialogs and the More Settings button stay).
        DestroyDynamicMenuNodes();
        DiscardForRebuild(_background);
        _background = null!;
        foreach (var cloud in _clouds)
            DiscardForRebuild(cloud.Player);
        _clouds.Clear();
        foreach (var flower in _flowers)
            DiscardForRebuild(flower);
        _flowers.Clear();
        _flowerPlaying.Clear();
        DiscardForRebuild(_grass);
        _grass = null;
        _leafStarted = false;
        _leafCounter = 50f;
        DiscardForRebuild(GetNodeOrNull("Sky"));

        BuildSky();
        BuildClouds();
        BuildMenuReanim();
        BuildGrass();
        BuildFlowers();
        FinishRebuiltMenuAtIdle();
        QueueRedraw();
    }

    private static void DiscardForRebuild(Node? node)
    {
        if (node == null || !GodotObject.IsInstanceValid(node))
            return;
        var parent = node.GetParent();
        parent?.RemoveChild(node);
        node.QueueFree();
    }

    /// <summary>
    /// Same finished-sign pose as RebuildForeground (profile switch), but used right after the
    /// layers were rebuilt for the wide/original variant. Keeps _background/_lockedPreview that
    /// the freshly-run BuildMenuReanim created, so locked-mode artwork stays intact.
    /// </summary>
    private void FinishRebuiltMenuAtIdle()
    {
        HideTrackedButtonsFromReanim();
        _menu.Play("anim_sign", loop: false, speed: MenuAnimFps / ReanimFps);
        CreateMenuButtons();
        BuildToast();
        _menu.SeekFramePosition(_menu.CurrentAnimation!.FrameCount);
        _menu.Advance(1f);
        if (_background != null)
        {
            _background.Play("anim_sign", loop: false, speed: MenuAnimFps / ReanimFps);
            _background.SeekFramePosition(_background.CurrentAnimation!.FrameCount);
            _background.Advance(1f);
        }
        UpdateLevelPlatePosition();
        if (_lockedPreview != null)
            _lockedPreview.Visible = false;
        if (_profileName != null)
            _profileName.Visible = true;
        if (_welcome != null)
            _welcome.Visible = true;
        if (_levelDigits != null)
            _levelDigits.Visible = true;
        if (_levelLabel != null)
            _levelLabel.Visible = true;
        UpdateProfileNamePosition();
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        // createMenuButtons appended fresh controls after any open dialog; keep the open modal
        // last in tree order so it stays on top for both drawing and GUI picking after a switch.
        if (_profileDialog != null && GodotObject.IsInstanceValid(_profileDialog))
            MoveChild(_profileDialog, GetChildCount() - 1);
        if (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay))
            MoveChild(_helpOverlay, GetChildCount() - 1);
        if (_options != null && GodotObject.IsInstanceValid(_options))
            MoveChild(_options, GetChildCount() - 1);
        if (IsMoreSettingsOpen())
            MoveChild(_moreSettingsPage!, GetChildCount() - 1);
        QueueRedraw();
    }
}
