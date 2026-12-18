using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r105: main-menu 16:9 selector variant + the More Settings entry/page. Kept in a separate
/// partial so SelectorMenuScreen.cs only grows by a handful of hook lines.
/// </summary>
public partial class SelectorMenuScreen
{
    private ReanimDefinition _originalSelector = null!;
    private ReanimDefinition? _wideSelector;
    private bool _selectorArtWide;
    private MoreSettingsButton? _moreSettingsButton;
    private MoreSettingsOverlay? _moreSettingsOverlay;

    public bool IsMoreSettingsOpen() =>
        _moreSettingsOverlay != null && GodotObject.IsInstanceValid(_moreSettingsOverlay);

    public MoreSettingsOverlay? ActiveMoreSettings => IsMoreSettingsOpen() ? _moreSettingsOverlay : null;

    public MoreSettingsButton? MoreSettingsButton =>
        _moreSettingsButton != null && GodotObject.IsInstanceValid(_moreSettingsButton) ? _moreSettingsButton : null;

    public bool SelectorArtIsWide => _selectorArtWide;
    public ReanimDefinition? WideSelectorDefinition => _wideSelector;
    public ReanimDefinition OriginalSelectorDefinition => _originalSelector;

    /// <summary>r105: in a real wide viewport the unclipped menu root accepts pointer input over
    /// the whole visible span (so the right-band entry works and margin clicks are consumed by
    /// the menu's dialog guards). At 4:3 this is exactly the original 800x600 rectangle.</summary>
    public override bool _HasPoint(Vector2 point)
    {
        var half = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
        if (half <= 0.01f)
            return point.X >= 0f && point.Y >= 0f && point.X < 800f && point.Y < 600f;
        return point.X >= -half - 0.01f && point.X <= 800f + half + 0.01f &&
               point.Y >= -0.01f && point.Y <= 600f + 0.01f;
    }

    private Texture2D? MenuUiTexture(string fileName)
    {
        var layer = _assets.MenuLayer;
        if (layer == null)
            return null;
        return layer.Texture("images/" + fileName) ?? layer.Texture(fileName);
    }

    /// <summary>
    /// Original stone 3-slice + SeedChooser button material for the one new entry. The button
    /// is a standalone Control and deliberately not part of _buttons/_labelButtons.
    /// </summary>
    private void EnsureMoreSettingsButton()
    {
        if (_moreSettingsButton != null && GodotObject.IsInstanceValid(_moreSettingsButton))
            return;
        if (_assets.MenuLayer == null)
            return;
        var chinese = _localization?.IsChinese == true;
        var label = _localization?.Get("MORE_SETTINGS", "More Settings")
                    ?? (chinese ? "更多设置" : "More Settings");
        var font = chinese
            ? _localization?.OptionsFont ?? _assets.MenuLayer.Font("cn15")
            : _assets.MenuLayer.Font("DwarvenTodcraft18GreenInset");
        var button = new MoreSettingsButton
        {
            Name = "MoreSettingsButton",
            ZIndex = 80,
            Label = label,
            Font = font,
            StoneLeft = MenuUiTexture("button_left.png"),
            StoneMiddle = MenuUiTexture("button_middle.png"),
            StoneRight = MenuUiTexture("button_right.png"),
            StoneDownLeft = MenuUiTexture("button_down_left.png"),
            StoneDownMiddle = MenuUiTexture("button_down_middle.png"),
            StoneDownRight = MenuUiTexture("button_down_right.png"),
            SeedButton = MenuUiTexture("SeedChooser_Button.png"),
            SeedGlow = MenuUiTexture("SeedChooser_Button_Glow.png"),
            // cn15 is a white glyph atlas: tint it with the original stone-button green.
            // DwarvenTodcraft18GreenInset is already the original green inset glyph art.
            NormalColor = chinese ? new Color(0f, 214f / 255f, 0f, 1f) : Colors.White,
            HoverColor = chinese ? new Color(0f, 1f, 0f, 1f) : Colors.White,
            OutlineColor = Colors.Black,
            OutlinePixels = 1,
            LabelScale = 1f,
            Visible = false,
        };
        button.Pressed += OnMoreSettingsPressed;
        AddChild(button);
        _moreSettingsButton = button;
        button.ApplyLayout(WidescreenArt.IsActive(this));
        GD.Print($"STARTUP selector more-settings entry created label='{label}' font={font?.Name ?? "none"} " +
                 $"stone={(button.StoneLeft != null && button.StoneMiddle != null && button.StoneRight != null)} " +
                 $"seed={(button.SeedButton != null && button.SeedGlow != null)}");
    }

    private void UpdateMoreSettingsButton()
    {
        var button = _moreSettingsButton;
        if (button == null || !GodotObject.IsInstanceValid(button))
            return;
        var wide = WidescreenArt.IsActive(this);
        if (button.UseRightBand != wide)
            button.ApplyLayout(wide);
        var inMenu = _phase is Phase.Sign or Phase.Idle;
        var interactive = inMenu && !_transitioning && !HasOpenDialog() &&
                          (_options == null || !GodotObject.IsInstanceValid(_options));
        // Also hidden while an original modal (Options/Help/Profile/Almanac/Store) or this
        // page is open: a wide Options panel only covers the 800 centre, so without this the
        // right-band stone would still paint over the modal's edge in 16:9.
        if (button.Visible != interactive)
            button.Visible = interactive;
        button.SetInteractive(interactive);
    }

    private void OnMoreSettingsPressed()
    {
        if (_phase is not (Phase.Sign or Phase.Idle) || _transitioning || HasOpenDialog())
            return;
        if (_options != null && GodotObject.IsInstanceValid(_options))
            return;
        if (_assets.MenuLayer == null)
            return;
        PlaySound(_tap);
        var overlay = new MoreSettingsOverlay
        {
            Name = "MoreSettingsOverlay",
            Assets = _assets.MenuLayer,
            Localization = _localization,
        };
        overlay.Closed = () =>
        {
            _moreSettingsOverlay = null;
            UpdateChangeUserHotspot();
            LogEvent("more_settings_closed");
        };
        _moreSettingsOverlay = overlay;
        AddChild(overlay);
        UpdateChangeUserHotspot();
        LogEvent("more_settings_open");
    }

    /// <summary>
    /// Called each frame before menu animation updates. A real 16:9 viewport + complete local
    /// wide art selects the S1 variant; OFF / 4:3 / non-16:9 / missing art uses the original.
    /// Only Sign/Idle can toggle (the More Settings entry is reachable only then), so rebuilding
    /// the presentation at the finished anim_sign pose never interrupts anim_open.
    /// </summary>
    private void ApplySelectorArtModeIfNeeded()
    {
        if (_originalSelector == null)
            return;
        if (_phase is not (Phase.Sign or Phase.Idle) || _transitioning)
            return;
        var wantWide = WidescreenArt.IsActive(this);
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
        UpdateSelectorBackdrop();
        UpdateMoreSettingsButton();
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
            MoveChild(_moreSettingsOverlay!, GetChildCount() - 1);
        QueueRedraw();
    }
}
