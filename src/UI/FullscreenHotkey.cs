using System;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI;

/// <summary>
/// r113 global fullscreen hotkey (MenuSettings action 12, default F11, config [hotkeys] fullscreen).
///   * Works on every page: it is dispatched from the always-processing autoload
///     FullscreenHotkeyController after the current scene's own _Input handlers (so a pending
///     hotkey rebind capture or a text edit box already consumed the key and it is never also
///     toggled) and before any _UnhandledKeyInput game shortcut.
///   * Dialogs whose _Input swallows every key (ProfileDialogOverlay list/confirm/message,
///     SelectorMenuScreen's AwardScreen help note) call TryHandle before consuming, so the
///     shortcut still works there; rebind capture and the name edit box are explicitly excluded.
///   * Toggle funnels through WidescreenLayout.SetFullscreen and persists MenuSettings.FullScreen
///     exactly like the Options checkbox: 4:3 enters real Fullscreen and exits to 800x600 Keep;
///     16:9 keeps the wide layout (Expand/1066x600) and exits to a real 16:9 client 1280x720.
///   * Key repeats (Echo) and releases never toggle; an unbound (Key.None) action is inert.
/// </summary>
public static class FullscreenHotkey
{
    public const string ToggleSource = "hotkey-fullscreen";

    /// <summary>True when the event is a fresh (non-Echo) press of the bound fullscreen key.</summary>
    public static bool IsBoundKey(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return false;
        var bound = MenuSettings.GetHotkey(MenuSettings.HotkeyFullscreenIndex);
        if (bound == Key.None)
            return false;
        var pressed = key.Keycode != Key.None ? key.Keycode : key.PhysicalKeycode;
        return pressed == bound;
    }

    /// <summary>True while a rebind capture or a text edit owns keyboard input.</summary>
    public static bool IsInputContextBlocking()
    {
        if (MoreSettingsPage.AnyHotkeyCaptureActive || ProfileDialogOverlay.AnyTextEditingActive)
            return true;
        var viewport = (Engine.GetMainLoop() as SceneTree)?.Root?.GetViewport();
        var focus = viewport?.GuiGetFocusOwner();
        return focus is LineEdit or TextEdit;
    }

    /// <summary>
    /// Handles the fullscreen key if applicable. Returns false (without consuming the event) for
    /// every other key or when an input context (rebind capture / text edit) owns the keyboard.
    /// </summary>
    public static bool TryHandle(InputEvent @event)
    {
        if (!IsBoundKey(@event))
            return false;
        if (IsInputContextBlocking())
            return false;
        if (DisplayServer.GetName() == "headless")
            return false;
        var window = WidescreenLayout.MainWindow;
        if (window == null)
            return false;
        var target = !WidescreenLayout.IsFullscreenMode;
        // Same order as the Options fullscreen checkbox: persist the target, then go through the
        // single r108 funnel that owns window mode / 16:9 client restoration.
        WidescreenLayout.SetFullscreen(target, ToggleSource);
        MenuSettings.FullScreen = target;
        try { MenuSettings.Save(); }
        catch (Exception exception) { GD.PushWarning($"FULLSCREEN hotkey save failed: {exception.Message}"); }
        var viewport = window.GetViewport();
        if (viewport != null)
            viewport.SetInputAsHandled();
        GD.Print($"FULLSCREEN hotkey toggle key={MenuSettings.GetHotkey(MenuSettings.HotkeyFullscreenIndex)} " +
                 $"enable={target} mode={window.Mode} cfg={(target ? "fullscreen=true" : "fullscreen=false")} " +
                 $"{WidescreenLayout.DescribeState()}");
        return true;
    }
}
