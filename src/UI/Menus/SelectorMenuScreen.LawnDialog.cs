using System;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.27 port-owned confirmation prompts (LawnDialog style, green stone buttons):
///   * trophy credits rewatch: 1051 GameSelector has NO click on the trophy; this prompt is the
///     explicit user-requested port extension (YES opens the complete CreditScreenOverlay, NO/
///     Escape/click-outside stay on the menu).
///   * quit: 1051 GameSelector::GameSelector_Quit -> LawnApp::ConfirmQuit (LawnApp.cpp 1825-1832):
///     DIALOG_QUIT, QUIT_HEADER / QUIT_MESSAGE / QUIT_BUTTON, Dialog::BUTTONS_OK_CANCEL. The port
///     previously quit immediately.
/// </summary>
public partial class SelectorMenuScreen
{
    private LawnConfirmDialog? _lawnConfirmDialog;

    public bool IsLawnConfirmOpen() =>
        _lawnConfirmDialog != null && GodotObject.IsInstanceValid(_lawnConfirmDialog) && _lawnConfirmDialog.IsOpen;
    public LawnConfirmDialog? ActiveLawnConfirm => IsLawnConfirmOpen() ? _lawnConfirmDialog : null;

    private LawnConfirmDialog MakeLawnConfirm(string kind, string headerKey, string headerEn, string headerCn,
        string bodyKey, string bodyEn, string bodyCn, string primaryKey, string primaryEn, string primaryCn,
        string secondaryKey, string secondaryEn, string secondaryCn)
    {
        return new LawnConfirmDialog
        {
            Name = "LawnConfirmDialog",
            Assets = _assets,
            Localization = _localization,
            Kind = kind,
            HeaderKey = headerKey,
            HeaderFallbackEn = headerEn,
            HeaderFallbackCn = headerCn,
            BodyKey = bodyKey,
            BodyFallbackEn = bodyEn,
            BodyFallbackCn = bodyCn,
            PrimaryLabelKey = primaryKey,
            PrimaryFallbackEn = primaryEn,
            PrimaryFallbackCn = primaryCn,
            SecondaryLabelKey = secondaryKey,
            SecondaryFallbackEn = secondaryEn,
            SecondaryFallbackCn = secondaryCn,
            PlayCue = _ => PlaySound(_grave),
        };
    }

    private void ShowLawnConfirm(LawnConfirmDialog dialog, string logEvent)
    {
        _lawnConfirmDialog = dialog;
        AddChild(dialog);
        MoveChild(dialog, GetChildCount() - 1);
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        UpdateMenuEntryButtons(0.0);
        LogEvent(logEvent);
    }

    private void OnLawnConfirmClosed(string logEvent)
    {
        _lawnConfirmDialog = null;
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        UpdateMenuEntryButtons(0.0);
        LogEvent(logEvent);
        QueueRedraw();
    }

    /// <summary>PORT EXTENSION (lead v1.0.27): clicking the trophy asks first. The prompt itself
    /// uses the original LawnDialog tiles and green stone buttons; only YES opens the MV.</summary>
    private void OpenTrophyCreditsConfirm()
    {
        if (IsLawnConfirmOpen() || !CanClickTrophy())
            return;
        var dialog = MakeLawnConfirm("trophy-credits",
            "CREDITS_REWATCH_HEADER", "Credits", "制作人员名单",
            "CREDITS_REWATCH_BODY", "Watch the credits again?", "再看一次制作人员名单？",
            "DIALOG_BUTTON_YES", "YES", "是",
            "DIALOG_BUTTON_NO", "NO", "否");
        dialog.Accepted = () =>
        {
            _lawnConfirmDialog = null;
            LogEvent("trophy_credits_confirm_yes");
            if (!OpenTrophyCredits("trophy-confirm-yes"))
            {
                UpdateChangeUserHotspot();
                UpdateChangeUserVisual();
                UpdateMenuEntryButtons(0.0);
            }
        };
        dialog.Cancelled = () => OnLawnConfirmClosed("trophy_credits_confirm_cancel");
        ShowLawnConfirm(dialog, "trophy_credits_confirm_open");
        GD.Print($"STARTUP selector trophy_credits_confirm_open source=mouse header=[{dialog.HeaderText}] body=[{dialog.BodyText}] yes=[{dialog.PrimaryLabel}] no=[{dialog.SecondaryLabel}]");
    }

    /// <summary>1051 GameSelector::GameSelector_Quit (1169-1171) -> LawnApp::ConfirmQuit (1825-1832):
    /// DIALOG_QUIT with QUIT_HEADER / QUIT_MESSAGE / QUIT_BUTTON and BUTTONS_OK_CANCEL. Quit only
    /// happens after the primary green stone button is activated.</summary>
    private void OpenQuitConfirm()
    {
        if (IsLawnConfirmOpen() || _transitioning || HasOpenDialog() || _phase is not (Phase.Sign or Phase.Idle))
            return;
        var dialog = MakeLawnConfirm("quit",
            "QUIT_HEADER", "Quit", "退出",
            "QUIT_MESSAGE", "Are you sure you wish to \nquit the game?", "确定要退出游戏吗？",
            "QUIT_BUTTON", "Quit", "退出游戏",
            "DIALOG_BUTTON_CANCEL", "CANCEL", "取消");
        dialog.Accepted = () =>
        {
            _lawnConfirmDialog = null;
            GD.Print("STARTUP selector quit");
            GetTree().Quit();
        };
        dialog.Cancelled = () => OnLawnConfirmClosed("quit_confirm_cancel");
        ShowLawnConfirm(dialog, "quit_confirm_open");
    }
}
