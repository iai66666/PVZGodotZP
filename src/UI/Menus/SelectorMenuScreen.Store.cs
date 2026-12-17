using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r67 store entry, kept in this partial file so SelectorMenuScreen.cs only gains three narrow
/// one-line hooks (CreateStoreButton / ParseStorePreviewArgs / HasOpenDialog clause).
/// Original GameSelector: store button at (405,484) 130x89, visible only when
/// HasFinishedAdventure || Level &gt;= 25 (finishing 3-4); hidden before unlock.
/// </summary>
public partial class SelectorMenuScreen
{
    private StoreScreenOverlay? _storeOverlay;
    private MenuButton? _storeButton;
    private bool _shopPreviewRequested;
    private string _shopPreviewVariant = StorePreviewFixture.DefaultVariant;
    private bool _shopPreviewReset;
    private bool _shopPreviewScheduled;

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

    /// <summary>Called from CreateMenuButtons after the stone buttons exist. Hidden before unlock.</summary>
    private void CreateStoreButton()
    {
        _storeButton = null;
        if (_userProfile == null)
            return;
        var catalog = StoreCatalog.LoadEmbedded();
        if (!StoreRules.CanShowStoreEntry(catalog, _userProfile.Level, _userProfile.AdventureFinished))
            return;
        var normal = _localization?.Texture("images/SelectorScreen_Store.png")
                     ?? _assets.MenuLayer?.Texture("images/SelectorScreen_Store.png");
        var hover = _localization?.Texture("images/SelectorScreen_StoreHighlight.png")
                    ?? _assets.MenuLayer?.Texture("images/SelectorScreen_StoreHighlight.png");
        if (normal == null && hover == null)
        {
            GD.PushWarning("STARTUP selector: store button textures missing");
            return;
        }
        var button = new MenuButton
        {
            Name = "StoreButton",
            Normal = normal,
            Hover = hover,
            Position = new Vector2(405f, 484f),
            Size = new Vector2(130f, 89f),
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
        _buttons.Add(button); // RebuildForeground / DestroyDynamicMenuNodes cleans it with the stone buttons
        _storeButton = button;
        GD.Print($"STARTUP selector store button visible level={_userProfile.Level} finished={_userProfile.AdventureFinished} " +
                 $"texture={(normal != null)} preview={_shopPreviewRequested}");
        if (_shopPreviewRequested && !_shopPreviewScheduled)
            ScheduleShopPreview();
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
            if (GodotObject.IsInstanceValid(this) && IsInsideTree())
                UpdateChangeUserHotspot();
        };
        AddChild(overlay);
        _storeOverlay = overlay;
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        LogEvent($"store_open level={_userProfile.Level} finished={_userProfile.AdventureFinished} coins={_userProfile.Coins}");
    }
}
