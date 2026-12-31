using System;
using Godot;
using PVZGodotZP.Core;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.1.7 first-run (task v117-firstrun): with no local profile a real launch must not
/// auto-create "Player". 1051 LawnApp.cpp 1245-1260 leaves mPlayerInfo null and
/// GameSelector.cpp 769-777/801-806 enters SELECTOR_NEW_USER: DoCreateUserDialog() opens the
/// original NewUserDialog (NewUserDialog.cpp: NEW_USER / PLEASE_ENTER_NAME / OK+CANCEL) over
/// the open selector, no anim_sign. Only FinishCreateUserDialog (LawnApp.cpp 831-890)
/// success writes the profile (TryCreateProfile: AddProfile -> SetCurrent -> Save); then the
/// dialog closes, anim_sign plays (SHOW_SIGN) and the selector reaches Idle. Empty name /
/// Cancel with no current user / duplicate name show the original message boxes and never
/// dismiss the create dialog (already implemented by ProfileDialogOverlay).
/// Explicit automation hooks (--startup-new-profile, --startup-player-name, selftests, probe
/// args) keep the pre-v1.1.7 LoadOrCreate behaviour so existing matrices stay reproducible;
/// a real launch passes none of them.
/// </summary>
public partial class SelectorMenuScreen
{
    /// <summary>True while the original NewUserDialog is still waiting for a name.</summary>
    public bool FirstRunNamingPending => _firstRunNaming && !_firstRunProfileReady;
    public bool FirstRunProfileReady => _firstRunProfileReady;
    public ProfileDialogOverlay? ActiveProfileDialog =>
        _profileDialog != null && GodotObject.IsInstanceValid(_profileDialog) ? _profileDialog : null;

    /// <summary>Explicit dev/test startup arguments: only these keep the old auto-create path.</summary>
    private bool HasAutomationStartupHook() =>
        _forceNewProfile || !string.IsNullOrWhiteSpace(_nameOverride) ||
        _challengeSelfTest || _trophyModalSelfTest ||
        _profileModeExplicit || _levelExplicit || _modesExplicit ||
        _autoAdventure || _challengePageArg.Length > 0 || _lockedDialogArg.Length > 0 ||
        _shopPreviewRequested || _shopPreviewReset;

    /// <summary>1051 GameSelector SELECTOR_NEW_USER entry (after anim_open completes, no profile).</summary>
    private void EnterNewUserState()
    {
        _phase = Phase.NewUser;
        // GameSelector.cpp 744-767: at anim_open completion the baked button tracks are hidden
        // and the stone-button widgets become visible even in SELECTOR_NEW_USER (no anim_sign
        // on this branch, 769-781). The modal dialog sits above them and owns all input.
        HideTrackedButtonsFromReanim();
        if (!_menuButtonsCreated)
        {
            CreateMenuButtons();
            _menuButtonsCreated = true;
        }
        if (_lockedPreview != null)
            _lockedPreview.Visible = false;
        LogEvent("selector_new_user_wait_name");
        OpenFirstRunDialog();
    }

    /// <summary>Opens the original NewUserDialog (ProfileDialogOverlay CreateUser mode) for first-run naming.</summary>
    private void OpenFirstRunDialog()
    {
        if (_profileDialog != null && GodotObject.IsInstanceValid(_profileDialog))
            return;
        var overlay = new ProfileDialogOverlay
        {
            Name = "FirstRunProfileDialog",
            Assets = _assets,
            Localization = _localization,
            StartInCreateUser = true,
            PlayCue = cue =>
            {
                switch (cue)
                {
                    case "tap": PlaySound(_tap); break;
                    case "bleep": PlaySound(_bleep); break;
                    case "grave": PlaySound(_grave); break;
                    default: PlaySound(_buttonClick); break;
                }
            },
        };
        overlay.CurrentChanged = profile =>
        {
            if (profile != null)
                ApplyFirstRunProfile(profile);
        };
        overlay.Closed = () =>
        {
            _profileDialog = null;
            UpdateChangeUserHotspot();
            UpdateChangeUserVisual();
            if (_phase == Phase.NewUser && !_firstRunProfileReady)
            {
                // FinishCreateUserDialog with no current user never dismisses the create dialog
                // (Cancel / empty name show [ENTER_YOUR_NAME]). Guard against an unexpected close.
                GD.PushWarning("FIRST RUN profile dialog closed without a profile; reopening");
                OpenFirstRunDialog();
            }
        };
        AddChild(overlay);
        _profileDialog = overlay;
        LogEvent("firstrun_profile_dialog_open");
    }

    /// <summary>FinishCreateUserDialog success: profile already saved+current (TryCreateProfile).</summary>
    private void ApplyFirstRunProfile(UserProfile profile)
    {
        // GameSelector::SyncProfile equivalent: name/level/mode locks/plate/trophy state.
        ApplyProfile(profile);
        // The foreground nodes were created during Opening with the placeholder name; the sign
        // is not up yet (no anim_sign), so refreshing the name text is enough for a fresh
        // profile (Level 1 / new layout / all modes locked are identical to the placeholder).
        if (_profileName != null && GodotObject.IsInstanceValid(_profileName))
        {
            _profileName.Text = _playerName + "!";
            _profileName.QueueRedraw();
        }
        _firstRunProfileReady = true;
        LogEvent($"firstrun_profile_created name={_playerName} level={_levelText} advanced={IsAdvancedProfile} modesUnlocked={_modesUnlocked}");
    }
}
