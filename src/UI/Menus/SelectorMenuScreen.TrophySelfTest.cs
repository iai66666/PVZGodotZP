using System;
using System.Threading.Tasks;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.29 modal-trophy self-test (`-- --scene=res://src/Scenes/MainMenu.tscn --trophy-modal-selftest`).
/// Runs against the profile supplied through PVZ_PROFILE_PATH (none / silver / gold48 fixtures).
/// It opens each real selector dialog through the same private entry point the button uses and
/// asserts the 1051 rules: window dialogs keep the trophy + sparkle layers visible above/below
/// correctly, Store/Almanac/full-screen pages suppress the selector's trophy draw while the
/// particle system keeps advancing, tooltip/hover stay hidden while modal and restore on close.
/// </summary>
public partial class SelectorMenuScreen
{
    private async Task<bool> ModalSelfTestFrames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return true;
    }

    private async Task ModalSelfTestWaitMs(long ms)
    {
        var end = Time.GetTicksMsec() + (ulong)ms;
        while (Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private int _tmsPass, _tmsFail;
    private void ModalSelfTestCheck(string name, bool ok, string detail = "")
    {
        _tmsPass += ok ? 1 : 0; _tmsFail += ok ? 0 : 1;
        GD.Print($"R165_TROPHY_MODAL_CHECK {(ok ? "PASS" : "FAIL")} {name} :: {detail}");
    }
    private static string TmsF(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Keep the synthetic pointer in the trophy hover region: the real OS cursor can
    /// emit a motion event and overwrite the synthetic pointer while full-screen pages are open.</summary>
    private void ModalSelfTestHoverAtTrophy()
    {
        _trophyPointerFromEvent = true;
        _trophyPointerViewport = GetGlobalTransformWithCanvas() * TrophyHoverRectLocal.GetCenter();
    }
    private static bool TmsValid(GodotObject? o) => o != null && GodotObject.IsInstanceValid(o);

    private async Task RunTrophyModalSelfTest()
    {
        _tmsPass = 0; _tmsFail = 0;
        try
        {
            Engine.TimeScale = 1.0;
            var start = Time.GetTicksMsec();
            while (_phase != Phase.Idle && Time.GetTicksMsec() - start < 25000)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ModalSelfTestCheck("selector.idle", _phase == Phase.Idle, $"phase={_phase} waited={Time.GetTicksMsec() - start}ms");
            if (!TrophyHasTrophy)
            {
                // Fresh/no-trophy profile: the item layer must stay hidden with and without a dialog.
                ModalSelfTestHoverAtTrophy();
                await ModalSelfTestFrames(2);
                ModalSelfTestCheck("none.hidden", !TrophyItemLayerVisible && !TrophySparkleLayerVisible && !TrophySparkleActive,
                    $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} active={TrophySparkleActive}");
                OpenQuitConfirm();
                await ModalSelfTestFrames(3);
                ModalSelfTestCheck("none.modal.hidden", IsLawnConfirmOpen() && !TrophyItemLayerVisible && !TrophyHovered && !TrophyTooltipVisible,
                    $"confirm={IsLawnConfirmOpen()} item={TrophyItemLayerVisible} hover={TrophyHovered} tip={TrophyTooltipVisible}");
                ActiveLawnConfirm?.Cancel("trophy-modal-selftest");
                await ModalSelfTestFrames(3);
                ModalSelfTestCheck("none.close.restored", !IsLawnConfirmOpen() && !TrophyItemLayerVisible,
                    $"confirm={IsLawnConfirmOpen()} item={TrophyItemLayerVisible}");
                GD.Print($"R165_TROPHY_MODAL_SELFTEST pass={_tmsPass} fail={_tmsFail} hasTrophy=False timescale={Engine.TimeScale}");
                GetTree().Quit(_tmsFail == 0 ? 0 : 1);
                return;
            }

            // Synthetic hover pointer at the centre of the 1051 [50,135)x[325,550] region.
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(4);
            ModalSelfTestCheck("hover.idle.tooltip", TrophyHovered && TrophyTooltipVisible && TrophyTooltipLayerVisible,
                $"hover={TrophyHovered} tip={TrophyTooltipVisible} layer={TrophyTooltipLayerVisible}");
            ModalSelfTestCheck("sparkle.idle.active", TrophySparkleActive && TrophySparkleLayerVisible,
                $"active={TrophySparkleActive} layer={TrophySparkleLayerVisible} count={TrophySparkleCount}");
            var bg = TrophyTrackOriginLocal;
            var item = TrophyItemRectLocal;
            ModalSelfTestCheck("position.bgLeft+10,390",
                MathF.Abs(item.Position.X - (bg.X + 10f)) < 0.05f && MathF.Abs(item.Position.Y - (bg.Y + 390f)) < 0.05f,
                $"bgLeft={bg} item={item.Position} expected=({TmsF(bg.X + 10f)},{TmsF(bg.Y + 390f)})");

            // ---- Quit window dialog: 1051 keeps drawing the selector behind it.
            OpenQuitConfirm();
            await ModalSelfTestFrames(3);
            var quit = ActiveLawnConfirm;
            ModalSelfTestCheck("quit.opens", IsLawnConfirmOpen() && quit != null && quit.Kind == "quit", quit == null ? "null" : $"kind={quit.Kind}");
            ModalSelfTestCheck("quit.item.sparkle.visible", TrophyItemLayerVisible && TrophySparkleLayerVisible && TrophySparkleActive,
                $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} active={TrophySparkleActive}");
            ModalSelfTestCheck("quit.position.still.live",
                MathF.Abs(TrophyItemRectLocal.Position.X - (TrophyTrackOriginLocal.X + 10f)) < 0.05f &&
                MathF.Abs(TrophyItemRectLocal.Position.Y - (TrophyTrackOriginLocal.Y + 390f)) < 0.05f &&
                MathF.Abs(TrophyItemRectLocal.Position.X - item.Position.X) < 0.05f && MathF.Abs(TrophyItemRectLocal.Position.Y - item.Position.Y) < 0.05f,
                $"item={TrophyItemRectLocal.Position} bgLeft={TrophyTrackOriginLocal}");
            ModalSelfTestCheck("quit.dialog.above.trophy", quit != null && quit.ZIndex > TrophySparkleZIndex && quit.ZIndex > TrophyTooltipZIndex,
                quit == null ? "null" : $"dialogZ={quit.ZIndex} sparkleZ={TrophySparkleZIndex} tooltipZ={TrophyTooltipZIndex}");
            ModalSelfTestCheck("quit.tooltip.hidden", !TrophyHovered && !TrophyTooltipVisible && !TrophyTooltipLayerVisible,
                $"hover={TrophyHovered} tip={TrophyTooltipVisible} layer={TrophyTooltipLayerVisible}");
            var spawnedBefore = TrophySparklesSpawned;
            await ModalSelfTestWaitMs(1350);
            ModalSelfTestCheck("quit.sparkle.keeps.updating", TrophySparkleActive && TrophySparklesSpawned > spawnedBefore,
                $"spawned {spawnedBefore}->{TrophySparklesSpawned} count={TrophySparkleCount} maxLive={TrophySparkleMaxLive}");
            quit?.Cancel("trophy-modal-selftest");
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(3);
            ModalSelfTestCheck("quit.close.tooltip.restored", !IsLawnConfirmOpen() && TrophyItemLayerVisible && TrophySparkleLayerVisible && TrophyHovered && TrophyTooltipVisible,
                $"confirm={IsLawnConfirmOpen()} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} hover={TrophyHovered} tip={TrophyTooltipVisible}");

            // ---- Click-trophy confirmation window dialog (same LawnConfirmDialog as the user's report).
            OpenTrophyCreditsConfirm();
            await ModalSelfTestFrames(3);
            var tconf = ActiveLawnConfirm;
            ModalSelfTestCheck("trophyConfirm.opens", tconf != null && tconf.Kind == "trophy-credits", tconf == null ? "null" : $"kind={tconf.Kind}");
            ModalSelfTestCheck("trophyConfirm.item.sparkle.visible", TrophyItemLayerVisible && TrophySparkleLayerVisible,
                $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");
            ModalSelfTestCheck("trophyConfirm.tooltip.hidden", !TrophyHovered && !TrophyTooltipVisible, $"hover={TrophyHovered} tip={TrophyTooltipVisible}");
            tconf?.Cancel("trophy-modal-selftest");
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(3);
            ModalSelfTestCheck("trophyConfirm.close.restored", !IsLawnConfirmOpen() && TrophyHovered && TrophyTooltipVisible,
                $"confirm={IsLawnConfirmOpen()} hover={TrophyHovered} tip={TrophyTooltipVisible}");

            // ---- Options window dialog: selector keeps drawing beneath (no 1051 early return).
            OpenOptions();
            await ModalSelfTestFrames(4);
            ModalSelfTestCheck("options.opens", TmsValid(_options), _options == null ? "null" : $"z={_options!.ZIndex}");
            ModalSelfTestCheck("options.item.sparkle.visible", TrophyItemLayerVisible && TrophySparkleLayerVisible && TrophySparkleActive,
                $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} active={TrophySparkleActive}");
            ModalSelfTestCheck("options.dialog.above.trophy", TmsValid(_options) && _options!.ZIndex > TrophySparkleZIndex && _options.ZIndex > TrophyTooltipZIndex,
                _options == null ? "null" : $"dialogZ={_options.ZIndex}");
            ModalSelfTestCheck("options.tooltip.hidden", !TrophyHovered && !TrophyTooltipVisible, $"hover={TrophyHovered} tip={TrophyTooltipVisible}");
            var optionsToClose = _options;
            if (TmsValid(optionsToClose))
            {
                optionsToClose!.Closed?.Invoke();
                if (TmsValid(optionsToClose)) optionsToClose.QueueFree();
                _options = null;
            }
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(4);
            ModalSelfTestCheck("options.close.restored", TmsValid(_options) == false && TrophyHovered && TrophyTooltipVisible,
                $"hover={TrophyHovered} tip={TrophyTooltipVisible}");

            // ---- Profile / Change user window dialog.
            OpenProfileDialog();
            await ModalSelfTestFrames(4);
            ModalSelfTestCheck("profile.opens", TmsValid(_profileDialog), _profileDialog == null ? "null" : $"z={_profileDialog!.ZIndex}");
            ModalSelfTestCheck("profile.item.sparkle.visible", TrophyItemLayerVisible && TrophySparkleLayerVisible,
                $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");
            ModalSelfTestCheck("profile.tooltip.hidden", !TrophyHovered && !TrophyTooltipVisible, $"hover={TrophyHovered} tip={TrophyTooltipVisible}");
            var profileToClose = _profileDialog;
            if (TmsValid(profileToClose))
            {
                profileToClose!.Closed?.Invoke();
                if (TmsValid(profileToClose)) profileToClose.QueueFree();
                _profileDialog = null;
            }
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(4);
            ModalSelfTestCheck("profile.close.restored", !TmsValid(_profileDialog) && TrophyHovered && TrophyTooltipVisible,
                $"hover={TrophyHovered} tip={TrophyTooltipVisible}");

            // ---- Mode locked message box (window dialog).
            ShowLocked("Mini-Games");
            await ModalSelfTestFrames(4);
            ModalSelfTestCheck("locked.opens", IsLockedDialogOpen(), $"open={IsLockedDialogOpen()}");
            ModalSelfTestCheck("locked.item.sparkle.visible", TrophyItemLayerVisible && TrophySparkleLayerVisible,
                $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");
            ModalSelfTestCheck("locked.tooltip.hidden", !TrophyHovered && !TrophyTooltipVisible, $"hover={TrophyHovered} tip={TrophyTooltipVisible}");
            ActiveLockedDialog?.CloseFromOk("trophy-modal-selftest");
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(4);
            ModalSelfTestCheck("locked.close.restored", !IsLockedDialogOpen() && TrophyHovered && TrophyTooltipVisible,
                $"open={IsLockedDialogOpen()} hover={TrophyHovered} tip={TrophyTooltipVisible}");

            // ---- Store: 1051 Draw 485-486 does not draw the selector while DIALOG_STORE is up; the
            // particle system (Update 692-694) still advances. Port: layers hidden, active stays true.
            OpenStore();
            await ModalSelfTestFrames(5);
            ModalSelfTestCheck("store.opens", IsStoreOverlayOpen(), $"open={IsStoreOverlayOpen()}");
            ModalSelfTestCheck("store.selector.suppressed", TrophySelectorDrawSuppressed && !TrophyItemLayerVisible && !TrophySparkleLayerVisible && !TrophyHovered && !TrophyTooltipVisible,
                $"suppressed={TrophySelectorDrawSuppressed} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} hover={TrophyHovered} tip={TrophyTooltipVisible}");
            var storeSpawned = TrophySparklesSpawned;
            await ModalSelfTestWaitMs(1350);
            ModalSelfTestCheck("store.sparkle.advances.while.hidden", TrophySparkleActive && TrophySparklesSpawned > storeSpawned,
                $"active={TrophySparkleActive} spawned {storeSpawned}->{TrophySparklesSpawned}");
            if (TmsValid(_storeOverlay)) _storeOverlay!.QueueFree();
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(6);
            ModalSelfTestCheck("store.close.restored", !IsStoreOverlayOpen() && !TrophySelectorDrawSuppressed && TrophyItemLayerVisible && TrophySparkleLayerVisible && TrophyHovered && TrophyTooltipVisible,
                $"open={IsStoreOverlayOpen()} suppressed={TrophySelectorDrawSuppressed} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} hover={TrophyHovered} tip={TrophyTooltipVisible}");

            // ---- Almanac: 1051 Draw 485-486 early return too.
            OpenAlmanac(false);
            await ModalSelfTestFrames(5);
            ModalSelfTestCheck("almanac.opens", IsAlmanacOverlayOpen(), $"open={IsAlmanacOverlayOpen()}");
            ModalSelfTestCheck("almanac.selector.suppressed", TrophySelectorDrawSuppressed && !TrophyItemLayerVisible && !TrophySparkleLayerVisible && TrophySparkleActive,
                $"suppressed={TrophySelectorDrawSuppressed} item={TrophyItemLayerVisible} sparkleLayer={TrophySparkleLayerVisible} active={TrophySparkleActive}");
            ActiveAlmanac?.Close();
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(6);
            ModalSelfTestCheck("almanac.close.restored", !IsAlmanacOverlayOpen() && TrophyItemLayerVisible && TrophySparkleLayerVisible && TrophyHovered && TrophyTooltipVisible,
                $"open={IsAlmanacOverlayOpen()} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} hover={TrophyHovered} tip={TrophyTooltipVisible}");

            // ---- Full-screen replacement pages (1051 kills/replaces the selector; port page covers it).
            OpenHelp();
            await ModalSelfTestFrames(5);
            ModalSelfTestCheck("help.fullscreen.suppressed", TmsValid(_helpOverlay) && TrophySelectorDrawSuppressed && !TrophyItemLayerVisible && !TrophySparkleLayerVisible,
                $"open={TmsValid(_helpOverlay)} suppressed={TrophySelectorDrawSuppressed} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");
            if (TmsValid(_helpOverlay)) { _helpOverlay!.Close(); }
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(5);
            ModalSelfTestCheck("help.close.restored", !TmsValid(_helpOverlay) && TrophyItemLayerVisible && TrophySparkleLayerVisible,
                $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");

            OpenChallengeMenu(ChallengeMenuCatalog.PagePuzzle);
            await ModalSelfTestFrames(6);
            ModalSelfTestCheck("challenge.fullscreen.suppressed", IsChallengeMenuOpen() && TrophySelectorDrawSuppressed && !TrophyItemLayerVisible && !TrophySparkleLayerVisible,
                $"open={IsChallengeMenuOpen()} suppressed={TrophySelectorDrawSuppressed} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");
            ActiveChallengeMenu?.CloseFromBack();
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(6);
            ModalSelfTestCheck("challenge.close.restored", !IsChallengeMenuOpen() && TrophyItemLayerVisible && TrophySparkleLayerVisible,
                $"item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");

            OpenMoreSettingsPage(false);
            await ModalSelfTestFrames(5);
            ModalSelfTestCheck("moreSettings.fullscreen.suppressed", IsMoreSettingsOpen() && TrophySelectorDrawSuppressed && !TrophyItemLayerVisible && !TrophySparkleLayerVisible,
                $"open={IsMoreSettingsOpen()} suppressed={TrophySelectorDrawSuppressed} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible}");
            var moreToClose = _moreSettingsPage;
            if (TmsValid(moreToClose))
            {
                moreToClose!.Closed?.Invoke();
                if (TmsValid(moreToClose)) moreToClose.QueueFree();
                _moreSettingsPage = null;
            }
            ModalSelfTestHoverAtTrophy();
            await ModalSelfTestFrames(6);
            ModalSelfTestCheck("moreSettings.close.restored", !IsMoreSettingsOpen() && TrophyItemLayerVisible && TrophySparkleLayerVisible && TrophyHovered && TrophyTooltipVisible,
                $"open={IsMoreSettingsOpen()} item={TrophyItemLayerVisible} sparkle={TrophySparkleLayerVisible} hover={TrophyHovered} tip={TrophyTooltipVisible}");

            GD.Print($"R165_TROPHY_MODAL_SELFTEST pass={_tmsPass} fail={_tmsFail} hasTrophy=True timescale={Engine.TimeScale}");
            GetTree().Quit(_tmsFail == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr("R165_TROPHY_MODAL_SELFTEST FATAL " + exception);
            GD.Print($"R165_TROPHY_MODAL_SELFTEST pass={_tmsPass} fail={_tmsFail + 1}");
            GetTree().Quit(1);
        }
    }
}