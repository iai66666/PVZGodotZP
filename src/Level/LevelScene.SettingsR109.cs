using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r109 battle hotkeys + slow-motion mode.
///   * Slot keys call the exact same input path as a mouse click on that seed packet
///     (same slot cancels, another existing slot cancels the held packet like a click does,
///     shovel cursor drops, missing slot is a no-op, invalid pickup buzzes/flashes once).
///   * Shovel key mirrors the shovel button click: pick up via runtime.SelectShovel under the
///     same visibility/fade guards, or drop the current cursor when something is held.
///   * Slow key toggles Engine.TimeScale 0.1 <-> 1.0 only during the Battle phase. While the
///     pause menu/dialog is open the scale is suspended to 1.0 (so pause/menu animations keep
///     normal time) and restored to 0.1 if slow mode is still on after resuming. Leaving the
///     battle phase, restarting, exiting the scene or leaving the level always resets it.
/// Only the slow key owns a TimeScale write; the original probes that set Engine.TimeScale=0
/// manually never enable slow mode, so their freeze remains untouched.
/// </summary>
public sealed partial class LevelScene
{
    public const float SlowModeTimeScale = 0.1f;
    private bool _slowModeActive;
    private bool _slowTimeScaleApplied;

    /// <summary>True while the slow-motion toggle is on (also while paused/suspended).</summary>
    public bool SlowModeActive => _slowModeActive;
    /// <summary>True while this scene currently owns Engine.TimeScale=0.1.</summary>
    public bool SlowTimeScaleApplied => _slowTimeScaleApplied;

    /// <summary>Battle-only hotkey dispatch. Returns true when the key belongs to a bound action
    /// (even if that action is a no-op such as an empty card slot); false lets the normal key
    /// switch (Escape/Space/Enter/...) handle the event.</summary>
    private bool HandleBattleHotkey(Key keycode)
    {
        if (keycode == Key.None || _runtime.Phase != LevelPhase.Battle)
            return false;
        for (var slot = 0; slot < MenuSettings.HotkeySlotCount; slot++)
        {
            if (MenuSettings.GetHotkey(slot) != keycode)
                continue;
            SelectBattleCardFromInput(slot);
            return true;
        }
        if (MenuSettings.GetHotkey(MenuSettings.HotkeyShovelIndex) == keycode)
        {
            ActivateShovelFromInput();
            return true;
        }
        if (MenuSettings.GetHotkey(MenuSettings.HotkeySlowIndex) == keycode)
        {
            ToggleSlowMode("hotkey:" + keycode);
            return true;
        }
        return false;
    }

    /// <summary>Keyboard equivalent of clicking the shovel HUD button in Battle.</summary>
    private void ActivateShovelFromInput()
    {
        if (_runtime.Phase != LevelPhase.Battle)
            return;
        if (_runtime.SelectedCard >= 0 || _runtime.ShovelSelected)
        {
            // Board::MouseDown with a cursor object never reaches the shovel PickUpTool:
            // clicking the shovel area (or any blank/UI area) drops the held cursor instead.
            _runtime.CancelBattleSelection();
            return;
        }
        if (IsShovelButtonVisible() && _runtime.LevelAwardFadeAlpha <= 0.001f && !_runtime.LevelAwardCollecting)
            _runtime.SelectShovel();
    }

    private void ToggleSlowMode(string source)
    {
        if (_runtime.Phase != LevelPhase.Battle)
            return;
        SetSlowMode(!_slowModeActive, source);
    }

    private void SetSlowMode(bool active, string source)
    {
        if (_slowModeActive == active)
            return;
        _slowModeActive = active;
        if (active)
            ApplySlowTimeScale();
        else
            RestoreSlowTimeScale();
        GD.Print($"LEVEL slow mode {(active ? "ON" : "OFF")} source={source} timeScale={Engine.TimeScale:F1} " +
                 $"battle={_runtime.BattleTick} paused={_paused} applied={_slowTimeScaleApplied}");
    }

    private void ApplySlowTimeScale()
    {
        if (!_slowModeActive || _slowTimeScaleApplied || _paused || _resumePrompt || _inLevelAlmanacOpen ||
            _runtime.Phase != LevelPhase.Battle)
            return;
        Engine.TimeScale = SlowModeTimeScale;
        _slowTimeScaleApplied = true;
    }

    private void RestoreSlowTimeScale()
    {
        if (!_slowTimeScaleApplied)
            return;
        _slowTimeScaleApplied = false;
        Engine.TimeScale = 1.0;
    }

    /// <summary>Pause menu/dialog owns normal time again while it is open (slow state stays on).</summary>
    private void SuspendSlowTimeScaleForPause()
    {
        if (!_slowModeActive || !_slowTimeScaleApplied)
            return;
        RestoreSlowTimeScale();
        GD.Print($"LEVEL slow mode suspended for pause timeScale={Engine.TimeScale:F1}");
    }

    /// <summary>Resume the slow scale only when the Battle is actually running again.</summary>
    private void ResumeSlowTimeScaleAfterPause()
    {
        if (!_slowModeActive || _slowTimeScaleApplied)
            return;
        if (_paused || _resumePrompt || _inLevelAlmanacOpen || _runtime.Phase != LevelPhase.Battle)
            return;
        Engine.TimeScale = SlowModeTimeScale;
        _slowTimeScaleApplied = true;
        GD.Print($"LEVEL slow mode resumed after pause timeScale={Engine.TimeScale:F1}");
    }

    /// <summary>Restart / scene exit: clear the toggle and give 1.0 back when this scene owns it.</summary>
    private void ResetSlowModeForExit(string reason)
    {
        var wasActive = _slowModeActive || _slowTimeScaleApplied;
        _slowModeActive = false;
        if (_slowTimeScaleApplied)
        {
            _slowTimeScaleApplied = false;
            Engine.TimeScale = 1.0;
        }
        if (wasActive)
            GD.Print($"LEVEL slow mode reset reason={reason} timeScale={Engine.TimeScale:F1}");
    }

    /// <summary>Called once per frame after the runtime advanced: the battle ended (Won/Lost)
    /// or the phase left Battle -> cancel slow mode so award/menu screens never stay slowed.</summary>
    private void TickSlowModePhaseGuard()
    {
        if (_slowModeActive && _runtime.Phase != LevelPhase.Battle)
            SetSlowMode(false, "phase:" + _runtime.Phase);
    }
}
