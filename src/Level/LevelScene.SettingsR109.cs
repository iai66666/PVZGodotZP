using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r109 battle hotkeys + r138 three-state speed cycle.
///   * Slot keys call the exact same input path as a mouse click on that seed packet
///     (same slot cancels, another existing slot cancels the held packet like a click does,
///     shovel cursor drops, missing slot is a no-op, invalid pickup buzzes/flashes once).
///   * Shovel key mirrors the shovel button click: pick up via runtime.SelectShovel under the
///     same visibility/fade guards, or drop the current cursor when something is held.
///   * r113: during Intro only the shovel binding is accepted and only while the scripted
///     shovel tutorial is active. Intro pickup/cancel uses this same ActivateShovelFromInput
///     -> runtime.SelectShovel path; slot and speed hotkeys stay Battle-only.
///   * r138: the speed key (MenuSettings.HotkeySlowIndex=11, config key "slow", default Tab)
///     cycles Normal 100 TPS (Engine.TimeScale 1.0) -> Slow 30 TPS (0.3) -> Fast 200 TPS (2.0)
///     -> Normal (1.0). Battle only. While the pause menu/dialog is open the selected stage is
///     suspended to 1.0 (so pause/menu animations keep normal time) and restored on resume.
///     Leaving the battle phase, restarting, exiting the scene or leaving the level resets
///     the cycle to Normal and gives 1.0 back. A fixed 100 Hz SimClock fed a 2.0x delta
///     executes ~200 ticks per real second (the Stats overlay counts the real Advance ticks).
///   * The speed cycle is the only owner of a non-1.0 Engine.TimeScale write; probes that set
///     Engine.TimeScale=0 manually while the cycle is Normal keep their freeze untouched
///     (1.0 is only written back when this scene applied a non-normal scale).
///   * r138 planthealth/zombiehealth actions (MenuSettings indices 13/14, default A/S) are
///     registered/persisted in MenuSettings and shown by MoreSettingsPage. Their Battle
///     behaviour is wired in r140 through the r139 TogglePlantHealthDisplay /
///     ToggleZombieHealthDisplay entry points; they are Battle-only like the other battle hotkeys.
/// </summary>
public sealed partial class LevelScene
{
    public const float SlowModeTimeScale = SpeedCycle.SlowTimeScale;
    public const float FastModeTimeScale = SpeedCycle.FastTimeScale;

    private readonly SpeedCycle _speedCycle = new();
    private bool _speedTimeScaleApplied;

    /// <summary>r138 selected stage of the three-state speed cycle.</summary>
    public SpeedStage BattleSpeedStage => _speedCycle.Stage;
    /// <summary>r138 scale that belongs to the selected stage (also while paused/suspended).</summary>
    public float SpeedCycleTargetTimeScale => _speedCycle.TargetTimeScale;
    /// <summary>r138 scale that should be in effect right now (1.0 while normal or suspended).</summary>
    public float SpeedCycleAppliedTimeScale => _speedCycle.AppliedTimeScale;
    /// <summary>r138 true when a non-Normal stage is selected but suspended (pause menu/dialog).</summary>
    public bool SpeedCycleSuspended => _speedCycle.Suspended;
    /// <summary>r138 expected simulated TPS at 100 Hz for the selected stage (100/30/200).</summary>
    public int SpeedCycleTargetTps => _speedCycle.TargetTps;

    /// <summary>
    /// v1.0.0: read-only TAB-equivalent gate used by the mobile speed toggle button. True
    /// exactly while PressSpeedCycleHotkey would accept a press: Battle phase, not paused,
    /// no resume prompt, no in-level Almanac and the cycle not suspended. Chooser (not
    /// Battle) and every pause state are therefore closed.
    /// </summary>
    public bool SpeedCycleToggleAvailable =>
        _runtime != null && _runtime.Phase == LevelPhase.Battle &&
        !_paused && !_resumePrompt && !_inLevelAlmanacOpen && !_speedCycle.Suspended;

    /// <summary>v1.0.0 read-only gate description for logs and probes.</summary>
    public string SpeedCycleToggleGate => _runtime == null
        ? "no-runtime"
        : $"phase={_runtime.Phase} paused={_paused} resumePrompt={_resumePrompt} " +
          $"almanac={_inLevelAlmanacOpen} suspended={_speedCycle.Suspended}";

    /// <summary>
    /// v1.0.0: the mobile-only 切换流速 button calls this one entry point. It goes through the
    /// same PressSpeedCycleHotkey gate/handler as the Tab key (Battle only; pause, resume
    /// prompt and in-level Almanac ignored; 100 -> 30 -> 200 -> 100, same Engine.TimeScale).
    /// </summary>
    public void PressSpeedCycleFromMobileButton()
    {
        if (!SpeedCycleToggleAvailable)
        {
            GD.Print($"LEVEL speed cycle ignored source=mobile-toggle gate {SpeedCycleToggleGate}");
            return;
        }
        PressSpeedCycleHotkey("mobile-toggle");
    }

    /// <summary>r109 compat: true while the 30 TPS (0.3x) stage is selected (also while paused).</summary>
    public bool SlowModeActive => _speedCycle.Stage == SpeedStage.Slow;
    /// <summary>True while this scene currently owns Engine.TimeScale=0.3.</summary>
    public bool SlowTimeScaleApplied => SlowModeActive && _speedTimeScaleApplied;
    /// <summary>r138: true while the 200 TPS (2.0x) stage is selected (also while paused).</summary>
    public bool FastModeActive => _speedCycle.Stage == SpeedStage.Fast;
    /// <summary>r138: true while this scene currently owns Engine.TimeScale=2.0.</summary>
    public bool FastTimeScaleApplied => FastModeActive && _speedTimeScaleApplied;
    /// <summary>r138: true while this scene currently owns a non-1.0 speed scale (0.3 or 2.0).</summary>
    public bool SpeedTimeScaleApplied => _speedTimeScaleApplied;

    /// <summary>Hotkey dispatch. Battle owns every rebindable action; Intro admits only the
    /// shovel binding while the scripted shovel tutorial is active (r113). Returns true when the
    /// key belongs to an action allowed in this phase (even if it is a no-op such as an empty
    /// card slot); false lets the normal key switch (Escape/Space/Enter/...) handle the event.</summary>
    private bool HandleBattleHotkey(Key keycode)
    {
        if (keycode == Key.None)
            return false;
        var introShovelTutorial = _runtime.Phase == LevelPhase.Intro && _runtime.DaveShovelTutorialActive;
        if (_runtime.Phase != LevelPhase.Battle && !introShovelTutorial)
            return false;
        if (introShovelTutorial)
        {
            // r113: only the shovel binding is available before Battle, and only inside the
            // scripted tutorial. Slot/speed hotkeys remain Battle-only.
            if (MenuSettings.GetHotkey(MenuSettings.HotkeyShovelIndex) != keycode)
                return false;
            ActivateShovelFromInput();
            return true;
        }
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
            PressSpeedCycleHotkey("hotkey:" + keycode);
            return true;
        }
        if (MenuSettings.GetHotkey(MenuSettings.HotkeyPlantHealthIndex) == keycode)
        {
            TogglePlantHealthDisplay();
            return true;
        }
        if (MenuSettings.GetHotkey(MenuSettings.HotkeyZombieHealthIndex) == keycode)
        {
            ToggleZombieHealthDisplay();
            return true;
        }
        return false;
    }

    /// <summary>Keyboard equivalent of clicking the shovel HUD button. Battle always; Intro only
    /// during the active shovel tutorial (r113). ShovelAvailable/visibility/fade gates and the
    /// cursor cancel/drop flow remain in this single entry point.</summary>
    private void ActivateShovelFromInput()
    {
        var introTutorial = _runtime.Phase == LevelPhase.Intro && _runtime.DaveShovelTutorialActive;
        if (_runtime.Phase != LevelPhase.Battle && !introTutorial)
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

    /// <summary>r138 speed hotkey: 100 → 30 → 200 → 100 TPS. Battle only; a resumed/paused
    /// board never reaches here (LevelScene._UnhandledKeyInput routes paused keys to HandlePausedKey).</summary>
    private void PressSpeedCycleHotkey(string source)
    {
        if (_runtime.Phase != LevelPhase.Battle)
            return;
        if (_paused || _resumePrompt || _inLevelAlmanacOpen)
            return;
        if (!_speedCycle.Press())
            return;
        SyncSpeedTimeScale();
        GD.Print($"LEVEL speed cycle stage={_speedCycle.Stage} targetTps={_speedCycle.TargetTps} " +
                 $"timeScale={Engine.TimeScale:F1} applied={_speedTimeScaleApplied} suspended={_speedCycle.Suspended} " +
                 $"source={source} battle={_runtime.BattleTick} paused={_paused}");
    }

    private bool SpeedScaleAllowed =>
        _runtime.Phase == LevelPhase.Battle && !_paused && !_resumePrompt && !_inLevelAlmanacOpen;

    /// <summary>Write the stage scale when allowed; otherwise make sure a scale we own is 1.0.</summary>
    private void SyncSpeedTimeScale()
    {
        if (!_speedCycle.TimeScaleApplied || !SpeedScaleAllowed)
        {
            RestoreSpeedTimeScale();
            return;
        }
        Engine.TimeScale = _speedCycle.AppliedTimeScale;
        _speedTimeScaleApplied = true;
    }

    /// <summary>Give 1.0 back only when this scene actually applied a non-normal speed scale.</summary>
    private void RestoreSpeedTimeScale()
    {
        if (!_speedTimeScaleApplied)
            return;
        _speedTimeScaleApplied = false;
        Engine.TimeScale = 1.0;
    }

    /// <summary>Pause menu/dialog owns normal time again while it is open (stage stays selected).</summary>
    private void SuspendSlowTimeScaleForPause()
    {
        if (!_speedCycle.Suspend())
            return;
        RestoreSpeedTimeScale();
        GD.Print($"LEVEL speed cycle suspended for pause stage={_speedCycle.Stage} timeScale={Engine.TimeScale:F1}");
    }

    /// <summary>Resume the suspended stage scale only when the Battle is actually running again.</summary>
    private void ResumeSlowTimeScaleAfterPause()
    {
        if (!_speedCycle.Resume())
            return;
        SyncSpeedTimeScale();
        GD.Print($"LEVEL speed cycle resumed after pause stage={_speedCycle.Stage} targetTps={_speedCycle.TargetTps} " +
                 $"timeScale={Engine.TimeScale:F1} applied={_speedTimeScaleApplied}");
    }

    /// <summary>Restart / scene exit / leaving Battle: clear the stage and give 1.0 back when owned.</summary>
    private void ResetSlowModeForExit(string reason)
    {
        var wasActive = _speedCycle.Stage != SpeedStage.Normal || _speedTimeScaleApplied || _speedCycle.Suspended;
        _speedCycle.Reset();
        RestoreSpeedTimeScale();
        if (wasActive)
            GD.Print($"LEVEL speed cycle reset reason={reason} stage={_speedCycle.Stage} timeScale={Engine.TimeScale:F1}");
    }

    /// <summary>Called once per frame after the runtime advanced: leaving Battle clears the cycle;
    /// modal states (pause is suspended through SetPaused, here the in-level Almanac/resume prompt)
    /// keep the stage but give the modal normal time, and re-apply the stage once it closes.</summary>
    private void TickSlowModePhaseGuard()
    {
        if (_speedCycle.Stage != SpeedStage.Normal && _runtime.Phase != LevelPhase.Battle)
        {
            ResetSlowModeForExit("phase:" + _runtime.Phase);
            return;
        }
        if (_speedCycle.Stage == SpeedStage.Normal || _speedCycle.Suspended)
            return;
        if (!SpeedScaleAllowed)
        {
            RestoreSpeedTimeScale();
            return;
        }
        if (!_speedTimeScaleApplied || Mathf.Abs((float)Engine.TimeScale - _speedCycle.AppliedTimeScale) > 1e-5f)
            SyncSpeedTimeScale();
    }
}
