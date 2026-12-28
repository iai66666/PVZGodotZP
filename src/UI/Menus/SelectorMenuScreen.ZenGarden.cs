using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Level;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.8 Zen Garden entry in the original GameSelector:
///   * the 130x130 stone is TrackButton(mZenGardenButton, SelectorScreen_BG_Right, 100, 360);
///   * SyncButtons visibility = CanShowZenGarden() (non-trial &amp;&amp; finished || level&gt;=45);
///   * DrawOverlay paints plantspeechbubble (+106,+36) and waterdrop (+123,+45) while any
///     stored potted plant (all gardens, wheelbarrow excluded by the rule) needs water;
///   * GameSelector::Update calls ZenGarden::UpdatePlantNeeds every frame (even out of garden);
///   * click: KillGameSelector -&gt; PreNewGame(Zen) and SetupForZenTutorial when level==45,
///     not finished and the player still owns zero plants.
/// </summary>
public partial class SelectorMenuScreen
{
    private const float ZenTrackOffsetX = 100f;
    private const float ZenTrackOffsetY = 360f;
    private static readonly Vector2 ZenButtonSize = new(130f, 130f);
    private static readonly Mt19937 ZenClockRng = new(0x5A17C0DEu);
    private MenuButton? _zenGardenButton;
    private TextureRect? _zenSpeechBubble;
    private TextureRect? _zenWaterDrop;
    private bool _zenGardenNeedsWater;
    private ulong _zenLastNeedsUpdateMsec;
    private bool _zenProbeParsed, _zenProbeClickRequested, _zenProbeClickFired;

    public MenuButton? ZenGardenButton =>
        _zenGardenButton != null && GodotObject.IsInstanceValid(_zenGardenButton) ? _zenGardenButton : null;

    public bool IsZenGardenUnlocked => ZenGardenAccessRules.CanShowZenGarden(_userProfile);

    public bool IsZenGardenButtonVisible => ZenGardenButton?.Visible == true;

    public bool ZenGardenBadgeVisible =>
        _zenGardenNeedsWater && IsZenGardenButtonVisible && _zenSpeechBubble?.Visible == true;

    // ------------------------------------------------------------------ button creation

    private void CreateZenGardenButton()
    {
        if (_zenGardenButton != null && GodotObject.IsInstanceValid(_zenGardenButton))
            return;
        _zenGardenButton = null;
        if (_userProfile == null || _menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var normal = _localization?.Texture("images/SelectorScreen_ZenGarden.png")
                     ?? _assets.Texture("images/SelectorScreen_ZenGarden.png");
        var hover = _localization?.Texture("images/SelectorScreen_ZenGardenHighlight.png")
                    ?? _assets.Texture("images/SelectorScreen_ZenGardenHighlight.png");
        if (normal == null)
        {
            GD.PushWarning("STARTUP selector: Zen Garden button texture missing");
            return;
        }
        var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var unlocked = IsZenGardenUnlocked;
        var button = new MenuButton
        {
            Name = "ZenGardenButton",
            Normal = normal,
            Hover = hover ?? normal,
            Position = bgRight + new Vector2(ZenTrackOffsetX, ZenTrackOffsetY),
            Size = ZenButtonSize,
            Visible = unlocked,
            Font = _font24,
            ZIndex = 40,
        };
        button.MouseEntered += () => PlaySound(_bleep);
        button.Pressed += OnZenGardenButtonPressed;
        AddChild(button);
        _zenGardenButton = button;
        // Water-need badge: original GameSelector::DrawOverlay draws plantspeechbubble at
        // button+(106,36) and waterdrop at button+(123,45), above the stone (ZIndex 41).
        var bubbleTex = _assets.Texture("images/plantspeechbubble.png");
        var dropTex = _assets.Texture("images/waterdrop.png");
        if (bubbleTex != null && dropTex != null)
        {
            _zenSpeechBubble = MakeZenBadgeTexture(bubbleTex, "ZenWaterBubble", 41);
            _zenWaterDrop = MakeZenBadgeTexture(dropTex, "ZenWaterDrop", 42);
        }
        UpdateZenGardenMenu(0.0);
        GD.Print($"STARTUP selector zen garden button created unlocked={unlocked} pos={button.Position} " +
                 $"size={button.Size} level={_userProfile.Level} finished={_userProfile.AdventureFinished}");
    }

    private TextureRect MakeZenBadgeTexture(Texture2D texture, string name, int zIndex)
    {
        var rect = new TextureRect
        {
            Name = name,
            Texture = texture,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = zIndex,
        };
        AddChild(rect);
        return rect;
    }

    // ------------------------------------------------------------------ per-frame sync

    private void UpdateZenGardenMenu(double delta)
    {
        if (!_zenProbeParsed)
        {
            _zenProbeParsed = true;
            foreach (var raw in OS.GetCmdlineUserArgs())
                if (string.Equals(raw, "--zen-menu-click", StringComparison.OrdinalIgnoreCase))
                    _zenProbeClickRequested = true;
        }
        if (_zenProbeClickRequested && !_zenProbeClickFired && _phase == Phase.Idle &&
            IsMenuEntryInteractive() && IsZenGardenUnlocked && _zenGardenButton != null)
        {
            _zenProbeClickFired = true;
            GD.Print($"ZENPROBE MENU click button=ZenGardenButton pos={_zenGardenButton.Position} size={_zenGardenButton.Size} " +
                     $"level={_userProfile?.Level} tutorial={ZenGardenAccessRules.ShouldDoZenTutorial(_userProfile)}");
            OnZenGardenButtonPressed();
        }
        UpdateZenPlantNeeds();
        var button = _zenGardenButton;
        if (button == null || !GodotObject.IsInstanceValid(button))
            return;
        if (_menu != null && GodotObject.IsInstanceValid(_menu))
        {
            var bgRight = _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
            var target = bgRight + new Vector2(ZenTrackOffsetX, ZenTrackOffsetY);
            if (button.Position != target)
                button.Position = target;
            if (button.Size != ZenButtonSize)
                button.Size = ZenButtonSize;
        }
        var unlocked = IsZenGardenUnlocked;
        if (button.Visible != unlocked)
        {
            button.Visible = unlocked;
            GD.Print($"STARTUP selector zen garden visibility={unlocked} level={_userProfile?.Level} " +
                     $"finished={_userProfile?.AdventureFinished}");
        }
        var filter = IsMenuEntryInteractive() ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (button.MouseFilter != filter)
            button.MouseFilter = filter;

        _zenGardenNeedsWater = ZenGardenAccessRules.PlantsNeedWater(_userProfile, ZenSystemClock.Instance);
        var showBadge = unlocked && _zenGardenNeedsWater;
        if (_zenSpeechBubble != null && GodotObject.IsInstanceValid(_zenSpeechBubble))
        {
            if (_zenSpeechBubble.Visible != showBadge)
                _zenSpeechBubble.Visible = showBadge;
            if (showBadge)
                _zenSpeechBubble.Position = button.Position + new Vector2(106f, 36f);
        }
        if (_zenWaterDrop != null && GodotObject.IsInstanceValid(_zenWaterDrop))
        {
            if (_zenWaterDrop.Visible != showBadge)
                _zenWaterDrop.Visible = showBadge;
            if (showBadge)
                _zenWaterDrop.Position = button.Position + new Vector2(123f, 45f);
        }
    }

    /// <summary>GameSelector::Update -&gt; mApp-&gt;mZenGarden-&gt;UpdatePlantNeeds(): scans the
    /// persisted plant list (all gardens) about once a second; persists when a plant changes.
    /// </summary>
    private void UpdateZenPlantNeeds()
    {
        var profile = _userProfile;
        var state = profile?.ZenGarden;
        if (profile == null || state?.Plants == null || state.Plants.Count == 0)
            return;
        var nowMs = Time.GetTicksMsec();
        if (nowMs - _zenLastNeedsUpdateMsec < 250)
            return;
        _zenLastNeedsUpdateMsec = nowMs;
        try
        {
            var updated = ZenGardenRules.UpdatePlantNeeds(state, ZenSystemClock.Instance, ZenClockRng);
            if (updated > 0)
            {
                UserProfileStore.Save(profile);
                GD.Print($"STARTUP selector zen plant needs refreshed count={updated}");
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("STARTUP selector zen UpdatePlantNeeds failed: " + exception.Message);
        }
    }

    // ------------------------------------------------------------------ routing

    private void OnZenGardenButtonPressed()
    {
        if (!IsMenuEntryInteractive() || !IsZenGardenUnlocked || _userProfile == null)
            return;
        // GameSelector ButtonDepress ZEN_GARDEN: KillGameSelector -&gt; PreNewGame(Zen,false)
        // then SetupForZenTutorial when the tutorial gate holds.
        PlaySound(_grave);
        _transitioning = true;
        foreach (var b in _buttons)
            if (GodotObject.IsInstanceValid(b)) b.MouseFilter = MouseFilterEnum.Ignore;
        UpdateMenuEntryButtons(0.0);
        var tutorial = ZenGardenAccessRules.ShouldDoZenTutorial(_userProfile);
        LogEvent($"zen_garden_pressed level={_userProfile.Level} finished={_userProfile.AdventureFinished} tutorial={tutorial}");
        ZenGardenRouter.EnterZenGarden(_userProfile.Name, tutorial, "selector");
    }
}
