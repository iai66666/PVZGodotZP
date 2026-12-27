using System;
using System.Collections.Generic;
using Godot;

namespace PVZGodotZP.UI;

/// <summary>
/// v1.0.2: the single boundary between the custom-drawn profile name editor and the OS
/// virtual keyboard.
///
/// The profile name box is drawn by ProfileDialogOverlay (bitmap fonts, 12-char filter,
/// blinking caret), so it is not a Godot LineEdit/TextEdit. LineEdit/TextEdit only raise
/// the keyboard from their own focus/editing code; the public API they call underneath is
/// DisplayServer.virtual_keyboard_show(existing_text, get_global_rect(), type, max_length,
/// caret, ...) / virtual_keyboard_hide(). We call that same DisplayServer API from the
/// name box's click/focus path on Android/iOS only (DisplayServer has the
/// FEATURE_VIRTUAL_KEYBOARD feature there). Desktop never enters this boundary.
///
/// On Android the dispatcher ignores the position rect, but LineEdit passes its global
/// rect and the docs name it as the text's screen-space rect, so the profile dialog passes
/// the name box's global canvas rect. The OS keyboard returns characters as InputEventKey
/// (keycode 0 + unicode) and Backspace/Enter as key events; ProfileDialogOverlay._Input
/// keeps handling those through the existing HandleEditKey filter.
///
/// The static Test* members exist only so the real-window evidence probe can act as a
/// recording DisplayServer stand-in on this Windows host (no Android device is present).
/// They are inert unless a probe writes them; mobile builds leave them untouched and hit
/// the real DisplayServer calls below.
/// </summary>
public static class MobileVirtualKeyboard
{
    /// <summary>One recorded virtual_keyboard_show(existing_text, position, type, max_length, cursor_start, cursor_end) call.</summary>
    public sealed class ShowRequest
    {
        public ShowRequest(string existingText, Rect2 screenRect, DisplayServer.VirtualKeyboardType type,
            int maxLength, int cursorStart, int cursorEnd)
        {
            ExistingText = existingText;
            ScreenRect = screenRect;
            Type = type;
            MaxLength = maxLength;
            CursorStart = cursorStart;
            CursorEnd = cursorEnd;
        }

        public string ExistingText { get; }
        public Rect2 ScreenRect { get; }
        public DisplayServer.VirtualKeyboardType Type { get; }
        public int MaxLength { get; }
        public int CursorStart { get; }
        public int CursorEnd { get; }

        public override string ToString() =>
            $"existing=\"{ExistingText}\" rect=({ScreenRect.Position.X:0.###},{ScreenRect.Position.Y:0.###},{ScreenRect.Size.X:0.###},{ScreenRect.Size.Y:0.###}) " +
            $"type={Type} max={MaxLength} cursor=[{CursorStart},{CursorEnd}]";
    }

    // ---------------------------------------------------------------- evidence-probe controls
    // Inert unless set by a probe in the same assembly. Never read by production gameplay.
    public static bool? PlatformAvailableForTests;
    public static Action<ShowRequest>? InterceptShowForTests;
    public static Action? InterceptHideForTests;
    public static Func<int>? InterceptHeightForTests;
    public static bool RecordRequestsForTests;
    public static readonly List<ShowRequest> RecordedShows = new();
    public static int ShowCalls { get; private set; }
    public static int HideCalls { get; private set; }
    public static int HeightQueries { get; private set; }
    public static int NativeShowCalls { get; private set; }
    public static int NativeHideCalls { get; private set; }

    /// <summary>
    /// Production gate: Android/iOS only and only when the display server advertises the
    /// virtual keyboard feature. The test override lets the Windows evidence probe exercise
    /// the mobile branch without calling the Windows DisplayServer.
    /// </summary>
    public static bool IsSupported =>
        PlatformAvailableForTests ??
        (MobilePlatform.IsMobileOs && DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard));

    public static void Show(string existingText, Rect2 screenRect, DisplayServer.VirtualKeyboardType type,
        int maxLength, int cursorStart, int cursorEnd)
    {
        var request = new ShowRequest(existingText, screenRect, type, maxLength, cursorStart, cursorEnd);
        ShowCalls++;
        if (RecordRequestsForTests)
            RecordedShows.Add(request);
        if (InterceptShowForTests != null)
        {
            InterceptShowForTests(request);
            return;
        }
        if (!IsSupported)
            return;
        NativeShowCalls++;
        DisplayServer.VirtualKeyboardShow(existingText, screenRect, type, maxLength, cursorStart, cursorEnd);
    }

    public static void Hide()
    {
        HideCalls++;
        if (InterceptHideForTests != null)
        {
            InterceptHideForTests();
            return;
        }
        if (!IsSupported)
            return;
        NativeHideCalls++;
        DisplayServer.VirtualKeyboardHide();
    }

    public static int GetHeight()
    {
        HeightQueries++;
        if (InterceptHeightForTests != null)
            return InterceptHeightForTests();
        if (!IsSupported)
            return 0;
        return DisplayServer.VirtualKeyboardGetHeight();
    }

    /// <summary>Probe helper: reset the recorder and drop every stand-in so the host DisplayServer is untouched.</summary>
    public static void ResetTestHooks()
    {
        PlatformAvailableForTests = null;
        InterceptShowForTests = null;
        InterceptHideForTests = null;
        InterceptHeightForTests = null;
        RecordRequestsForTests = false;
        RecordedShows.Clear();
        ShowCalls = 0;
        HideCalls = 0;
        HeightQueries = 0;
        NativeShowCalls = 0;
        NativeHideCalls = 0;
    }
}
