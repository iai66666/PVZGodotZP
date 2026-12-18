using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI;

/// <summary>
/// r113 always-processing autoload that dispatches the global fullscreen hotkey (action 12,
/// default F11 / the rebound key) from _Input on every page (title, hub, overlays, settings,
/// battle, pause, ...). It is registered after the other autoloads, so the current scene's own
/// _Input handlers run first: a pending rebind capture or a text edit has already consumed the
/// key (GetViewport().IsInputHandled()) and FullscreenHotkey.IsInputContextBlocking() is a
/// second explicit guard. Keys the scene did not consume reach this handler before any
/// _UnhandledKeyInput shortcut (Escape/Space/Enter/pause etc.).
/// </summary>
public partial class FullscreenHotkeyController : Node
{
    public static FullscreenHotkeyController? Instance { get; private set; }

    // Probe/diagnostic counters (read-only state).
    public int HandledCount { get; private set; }
    public int SkippedHandledCount { get; private set; }
    public int SkippedCaptureCount { get; private set; }
    public int IgnoredEchoCount { get; private set; }

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        MenuSettings.EnsureLoaded();
        GD.Print($"FULLSCREEN hotkey autoload ready action={MenuSettings.HotkeyFullscreenIndex} " +
                 $"key={MenuSettings.GetHotkey(MenuSettings.HotkeyFullscreenIndex)} " +
                 $"count={MenuSettings.HotkeyActionCount} processMode={ProcessMode}");
    }

    public override void _ExitTree()
    {
        if (ReferenceEquals(Instance, this))
            Instance = null;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed)
            return;
        if (!FullscreenHotkey.IsBoundKey(key))
        {
            if (key.Echo && key.Keycode == MenuSettings.GetHotkey(MenuSettings.HotkeyFullscreenIndex))
                IgnoredEchoCount++;
            return;
        }
        if (GetViewport().IsInputHandled())
        {
            SkippedHandledCount++;
            return;
        }
        if (FullscreenHotkey.IsInputContextBlocking())
        {
            SkippedCaptureCount++;
            return;
        }
        if (FullscreenHotkey.TryHandle(key))
            HandledCount++;
    }
}
