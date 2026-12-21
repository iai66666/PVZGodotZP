using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r109 settings/features probe (real window only).
///   --case=ui      : real main menu -> Options -> More Settings; 4 rows (widescreen, HD, Big Sun,
///                    Auto Collect), Hotkeys entry -> 15-row subpage (r138); real click/key capture,
///                    Esc cancel, conflict swap, Clear, Reset; persisted cfg text; screenshots.
///                    Works for 4:3 / 16:9 x HD off/on and zh-Hans / en.
///   --case=battle  : real 1-1 LevelScene at Battle. --focus=default|bigsun|auto|persist|realtime.
///                    r138: the speed hotkey is a three-state 100 -> 30 -> 200 -> 100 TPS cycle.
///   --case=restart : speed ON then real RestartLevel reload -> 1.0 / normal tick rate / exit.
/// </summary>
public partial class R109SettingsFeaturesProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly Key[] s_defaultKeys =
    {
        Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0,
        Key.Q, Key.Tab, Key.F11, Key.A, Key.S,
    };
    private static readonly string[] s_rowIds =
    {
        "slot1", "slot2", "slot3", "slot4", "slot5", "slot6", "slot7", "slot8", "slot9", "slot10", "shovel", "slow", "fullscreen",
        "planthealth", "zombiehealth",
    };

    private string _out = "work/r109-settings-features/out/probe";
    private string _case = "ui";
    private string _focus = "default";
    private string _tag = "run";
    private string _expectWide = "";
    private string _expectHd = "";
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;
    // RestartLevel reloads the current scene (the probe itself when it hosts the level).
    // Static C# state survives that reload: stage 0 arms slow + calls the real RestartLevel,
    // the reloaded probe (stage 1) verifies Engine.TimeScale==1.0 and a fresh normal level.
    private static int s_restartStage;
    private bool _skipFinalAwait;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--focus=", StringComparison.Ordinal)) _focus = raw[8..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--expect-wide=", StringComparison.Ordinal)) _expectWide = raw["--expect-wide=".Length..];
            else if (raw.StartsWith("--expect-hd=", StringComparison.Ordinal)) _expectHd = raw["--expect-hd=".Length..];
        }
        if (!Path.IsPathRooted(_out))
            _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out.Replace('/', Path.DirectorySeparatorChar));
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R109 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        GD.Print($"R109 begin case={_case} focus={_focus} tag={_tag} out={_out} window={DisplayServer.WindowGetSize()} " +
                 $"visible={GetViewport().GetVisibleRect().Size} wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures} " +
                 $"bigSun={MenuSettings.BigSun} autoCollect={MenuSettings.AutoCollect} hotkeys=[{HotkeySummary()}]");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R109 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private static string HotkeySummary()
    {
        var parts = new List<string>();
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
            parts.Add(s_rowIds[i] + "=" + (long)MenuSettings.GetHotkey(i));
        return string.Join(",", parts);
    }

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    private static bool AllBindingsUnique()
    {
        var seen = new HashSet<Key>();
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
        {
            var key = MenuSettings.GetHotkey(i);
            if (key == Key.None) continue;
            if (!seen.Add(key)) return false;
        }
        return true;
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 8000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
    }

    private void PushMotion(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private async Task PressAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await NextFrame();
    }

    private async Task ReleaseAsync()
    {
        var point = _mouse;
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await NextFrame();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
        await Frames(2);
    }

    private async Task RightClickAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Right,
            Pressed = true, ButtonMask = MouseButtonMask.Right,
        }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Right, Pressed = false,
        }, true);
        await NextFrame();
    }

    private async Task PushKeyAsync(Key keycode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
        await NextFrame();
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R109 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "ui") await RunUiAsync();
            else if (_case == "battle") await RunBattleAsync();
            else if (_case == "restart" && s_restartStage == 1) await RunRestartAfterReloadAsync();
            else if (_case == "restart") await RunRestartAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        if (_skipFinalAwait) return;
        GD.Print($"R109 SUMMARY case={_case} focus={_focus} tag={_tag} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ====================================================================== UI case
    private async Task RunUiAsync()
    {
        await Frames(3);
        var visible = GetViewport().GetVisibleRect().Size;
        var wide = MenuSettings.Widescreen16x9;
        var hd = MenuSettings.HdTextures;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        if (_expectWide.Length > 0)
            Check("ui: persisted widescreen16x9 matches run cfg", wide == (_expectWide == "1"), $"wide={wide} expect={_expectWide}");
        if (_expectHd.Length > 0)
            Check("ui: persisted hd_textures matches run cfg", hd == (_expectHd == "1"), $"hd={hd} expect={_expectHd}");
        Check("ui: real window size matches the requested resolution",
            wide ? DisplayServer.WindowGetSize() == new Vector2I(1280, 720) : DisplayServer.WindowGetSize() == new Vector2I(800, 600),
            $"window={DisplayServer.WindowGetSize()}");
        var expectedKind = wide ? WidescreenArt.ChallengeWideKind : "original_800";
        Check("ui: Big Sun and Auto Collect default OFF from cfg", !MenuSettings.BigSun && !MenuSettings.AutoCollect);
        Check("ui: initial hotkeys are the rounded defaults", DefaultKeysMatch());

        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("ui: main menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        if (!idle) return;
        await Frames(5);
        // MainMenu._Ready applies the persisted display mode (stretch/visible viewport) + content root.
        visible = GetViewport().GetVisibleRect().Size;
        rootOffset = WidescreenLayout.ContentOffset(visible);
        Check("ui: after MainMenu applies display mode the logical viewport/root offset match 4:3 or 16:9 HD ON/OFF",
            wide ? (visible == new Vector2(1066f, 600f) && rootOffset.X > 0.5f && Near(menu.Position, rootOffset))
                 : (Near(visible, new Vector2(800f, 600f)) && Near(rootOffset, Vector2.Zero) && Near(menu.Position, Vector2.Zero)),
            $"window={DisplayServer.WindowGetSize()} visible={visible} offset={rootOffset} menuPos={menu.Position} {WidescreenLayout.DescribeState()}");
        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("ui: main menu Options overlay opens", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        await ClickAsync(rootOffset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        var page = menu.ActiveMoreSettings;
        Check("ui: real click on Options' More Settings stone opens the normal page; Options closes",
            page != null && menu.IsMoreSettingsOpen() && Raw(menu, "_options") == null);
        if (page == null) return;

        Check("ui: 4 persisted rows in order widescreen16x9/hdTextures/bigSun/autoCollect",
            page.SettingRowCount == 4 && page.FirstSettingRowId == "widescreen16x9" && page.LastSettingRowId == "autoCollect",
            $"rows={page.SettingRowCount} first={page.FirstSettingRowId} last={page.LastSettingRowId}");
        Check("ui: 4-row checkbox column + Hotkeys button + unchanged Back slab geometry",
            MoreSettingsPage.WidescreenCheckboxRect == new Rect2(471f, 162f, 46f, 45f) &&
            MoreSettingsPage.HdTexturesCheckboxRect == new Rect2(471f, 212f, 46f, 45f) &&
            MoreSettingsPage.BigSunCheckboxRect == new Rect2(471f, 262f, 46f, 45f) &&
            MoreSettingsPage.AutoCollectCheckboxRect == new Rect2(471f, 312f, 46f, 45f) &&
            MoreSettingsPage.HotkeysButtonRect == new Rect2(295f, 372f, 209f, 46f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f),
            $"ws={MoreSettingsPage.WidescreenCheckboxRect} hd={MoreSettingsPage.HdTexturesCheckboxRect} big={MoreSettingsPage.BigSunCheckboxRect} auto={MoreSettingsPage.AutoCollectCheckboxRect} hk={MoreSettingsPage.HotkeysButtonRect}");
        var mainRects = new[]
        {
            MoreSettingsPage.WidescreenCheckboxRect, MoreSettingsPage.HdTexturesCheckboxRect,
            MoreSettingsPage.BigSunCheckboxRect, MoreSettingsPage.AutoCollectCheckboxRect,
            MoreSettingsPage.HotkeysButtonRect, MoreSettingsPage.BackButtonRect,
        };
        var layoutOk = true;
        for (var i = 0; i < mainRects.Length; i++)
        {
            var r = mainRects[i];
            if (r.Position.X < 0 || r.Position.Y < 0 || r.End.X > 800f || r.End.Y > 600f) layoutOk = false;
            for (var j = i + 1; j < mainRects.Length; j++)
                if (r.Intersects(mainRects[j])) layoutOk = false;
        }
        Check("ui: all main-page controls stay inside 800x600 and do not overlap", layoutOk);
        Check("ui: original 800x600 Challenge background / original 9-slice stays identical in the subpage flow",
            page.BackgroundKind == expectedKind && Raw(page, "_originalChallenge") is Texture2D mainBg && mainBg.GetSize() == new Vector2(800f, 600f),
            $"kind={page.BackgroundKind} expected={expectedKind}");
        Check("ui: page is a normal content-local zero page at (0,0) in the centered 800 content",
            Near(page.Position, Vector2.Zero) && Near(page.Size, new Vector2(800f, 600f)) && Near(menu.Position, rootOffset),
            $"pagePos={page.Position} menuPos={menu.Position} offset={rootOffset}");
        Check("ui: MoreSettingsPage still has no DialogDrag state/offset/API",
            typeof(MoreSettingsPage).GetField("_dialogDrag", F) == null &&
            typeof(MoreSettingsPage).GetField("DialogDragOffset", F) == null &&
            typeof(MoreSettingsPage).GetField("DialogDragging", F) == null &&
            typeof(MoreSettingsPage).GetProperty("DialogDragOffset", F) == null &&
            typeof(MoreSettingsPage).GetProperty("DialogDragging", F) == null);
        if (page.Localization?.IsChinese == true)
        {
            var fallback = Raw(page, "_cjkFallback") as SystemFont;
            Check("ui: CN missing-glyph fallback covers 快捷键 / 速度循环 / 植物血量 / 僵尸血量 labels",
                fallback != null && fallback.HasChar('键') && fallback.HasChar('捷') && fallback.HasChar('缓') && fallback.HasChar('默') &&
                fallback.HasChar('速') && fallback.HasChar('度') && fallback.HasChar('循') && fallback.HasChar('环') &&
                fallback.HasChar('植') && fallback.HasChar('物') && fallback.HasChar('血') && fallback.HasChar('量') &&
                fallback.HasChar('僵') && fallback.HasChar('尸'),
                fallback == null ? "no fallback font" : "has glyphs");
        }
        await Shot("r109_" + _tag + "_main");

        // ---- real checkbox clicks for both new options (save + cfg) ----
        await ClickAsync(rootOffset + MoreSettingsPage.BigSunCheckboxRect.GetCenter());
        await Frames(2);
        Check("ui: real click on Big Sun -> ON and persisted gameplay/big_sun=true",
            MenuSettings.BigSun && ConfigText().Contains("big_sun=true"), ConfigText().Replace("\n", " "));
        await ClickAsync(rootOffset + MoreSettingsPage.AutoCollectCheckboxRect.GetCenter());
        await Frames(2);
        Check("ui: real click on Auto Collect -> ON and persisted gameplay/auto_collect=true",
            MenuSettings.AutoCollect && ConfigText().Contains("auto_collect=true"));
        Check("ui: both new boxes visible independently checked and no display switch was touched",
            MenuSettings.BigSun && MenuSettings.AutoCollect && MenuSettings.Widescreen16x9 == wide && MenuSettings.HdTextures == hd);
        await Shot("r109_" + _tag + "_main_toggled");
        await ClickAsync(rootOffset + MoreSettingsPage.BigSunCheckboxRect.GetCenter());
        await ClickAsync(rootOffset + MoreSettingsPage.AutoCollectCheckboxRect.GetCenter());
        await Frames(2);
        Check("ui: second click on both new checkboxes restores OFF + cfg false",
            !MenuSettings.BigSun && !MenuSettings.AutoCollect && ConfigText().Contains("big_sun=false") && ConfigText().Contains("auto_collect=false"));

        // ---- Hotkeys subpage ----
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(3);
        Check("ui: original-stone Hotkeys entry opens the subpage on the same live page",
            page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen() && page.SettingRowCount == 4);
        var idsOk = page.HotkeyRowCount == 15 && MenuSettings.HotkeyActionCount == 15;
        for (var i = 0; i < page.HotkeyRowCount; i++)
            if (page.HotkeyRowId(i) != s_rowIds[i]) idsOk = false;
        Check("ui: subpage lists 10 seed slots + shovel + speed cycle + fullscreen + plant HP + zombie HP in order", idsOk, $"rows={page.HotkeyRowCount}");
        var rowsOk = true;
        for (var i = 0; i < 15; i++)
        {
            var expected = new Rect2(68f + i % 3 * 227f, 124f + i / 3 * 50f, 209f, 46f);
            var rect = page.HotkeyRowRect(i);
            if (rect != expected || rect.Position.X < 0 || rect.Position.Y < 0 || rect.End.X > 800f || rect.End.Y > 376f) rowsOk = false;
        }
        Check("ui: 15 rows use the original 209x46 stone size in a 3x5 grid above Reset/Clear/Back (r138 layout)",
            rowsOk && MoreSettingsPage.HotkeyResetRect == new Rect2(295f, 376f, 209f, 46f) &&
            MoreSettingsPage.HotkeyClearRect == new Rect2(522f, 376f, 209f, 46f) &&
            !MoreSettingsPage.HotkeyResetRect.Intersects(MoreSettingsPage.HotkeyClearRect) &&
            MoreSettingsPage.HotkeyResetRect.Position.Y >= page.HotkeyRowRect(14).End.Y &&
            MoreSettingsPage.HotkeyClearRect.Position.Y >= page.HotkeyRowRect(14).End.Y &&
            MoreSettingsPage.HotkeyResetRect.End.Y <= MoreSettingsPage.BackButtonRect.Position.Y &&
            MoreSettingsPage.HotkeyClearRect.End.Y <= MoreSettingsPage.BackButtonRect.Position.Y);
        var subRects = new List<Rect2>();
        for (var i = 0; i < page.HotkeyRowCount; i++) subRects.Add(page.HotkeyRowRect(i));
        subRects.Add(MoreSettingsPage.HotkeyResetRect);
        subRects.Add(MoreSettingsPage.HotkeyClearRect);
        subRects.Add(MoreSettingsPage.BackButtonRect);
        var noOverlap = true;
        for (var i = 0; i < subRects.Count; i++)
        {
            if (subRects[i].Position.X < 0 || subRects[i].Position.Y < 0 || subRects[i].End.X > 800f || subRects[i].End.Y > 600f)
                noOverlap = false;
            for (var j = i + 1; j < subRects.Count; j++)
                if (subRects[i].Intersects(subRects[j])) noOverlap = false;
        }
        Check("ui: all 15 hotkey rows, Reset, Clear and Back are inside 800x600 without overlap", noOverlap);
        Check("ui: all 15 subpage bindings start at their rounded defaults (F11 / A / S)",
            DefaultKeysMatch() && MenuSettings.GetHotkey(MenuSettings.HotkeyFullscreenIndex) == Key.F11 &&
            MenuSettings.GetHotkey(MenuSettings.HotkeyPlantHealthIndex) == Key.A &&
            MenuSettings.GetHotkey(MenuSettings.HotkeyZombieHealthIndex) == Key.S &&
            MenuSettings.Hotkeys.Count == 15 && MenuSettings.DefaultHotkeys.Count == 15);
        var chinese = page.Localization?.IsChinese == true;
        Check("ui: row 12/14/15 captions are Speed Cycle, Plant HP, Zombie HP with their default keys",
            page.HotkeyRowDisplayText(11) == (chinese ? "速度循环: TAB" : "Speed Cycle: TAB") &&
            page.HotkeyRowDisplayText(13) == (chinese ? "植物血量: A" : "Plant HP: A") &&
            page.HotkeyRowDisplayText(14) == (chinese ? "僵尸血量: S" : "Zombie HP: S"),
            $"r11=[{page.HotkeyRowDisplayText(11)}] r13=[{page.HotkeyRowDisplayText(13)}] r14=[{page.HotkeyRowDisplayText(14)}]");
        var hitOk = true;
        for (var i = 0; i < page.HotkeyRowCount; i++)
            if (MoreSettingsPage.HotkeyRowIndexAt(page.HotkeyRowRect(i).GetCenter()) != i) hitOk = false;
        Check("ui: r138 hit-test helper maps every row centre to its own index",
            hitOk && MoreSettingsPage.HotkeyRowIndexAt(MoreSettingsPage.HotkeyResetRect.GetCenter()) == -1 &&
            MoreSettingsPage.HotkeyRowIndexAt(MoreSettingsPage.HotkeyClearRect.GetCenter()) == -1 &&
            MoreSettingsPage.HotkeyRowIndexAt(page.HotkeyRowRect(14).End + new Vector2(6f, 2f)) == -1);
        Check("ui: subpage keeps the same original background + zero-position normal page (no drag)",
            page.BackgroundKind == expectedKind && Near(page.Position, Vector2.Zero) && Near(menu.Position, rootOffset) &&
            Raw(page, "_originalChallenge") is Texture2D subBg && subBg.GetSize() == new Vector2(800f, 600f));
        await Shot("r109_" + _tag + "_hotkeys");

        PushMotion(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        Check("ui: hover over row 14 (Plant HP) resolves to index 13 via the same painted rects", page.HotkeyHoverRow == 13, $"hover={page.HotkeyHoverRow}");
        PushMotion(rootOffset + page.HotkeyRowRect(14).GetCenter());
        await Frames(1);
        Check("ui: hover over row 15 (Zombie HP) resolves to index 14", page.HotkeyHoverRow == 14, $"hover={page.HotkeyHoverRow}");
        PushMotion(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);

        await ClickAsync(rootOffset + page.HotkeyRowRect(0).GetCenter());
        await Frames(2);
        Check("ui: click on Slot 1 row enters waiting-for-key state",
            page.HotkeyAwaitingKey && page.HotkeyWaitingRow == 0 && page.HotkeySelectedRow == 0);
        Check("ui: waiting row caption shows capture placeholder", page.HotkeyRowDisplayText(0).EndsWith("..."));
        await Shot("r109_" + _tag + "_waiting");
        await PushKeyAsync(Key.Escape);
        await Frames(2);
        Check("ui: Esc cancels waiting, stays in the subpage and leaves the binding untouched",
            page.HotkeysPageOpen && !page.HotkeyAwaitingKey && MenuSettings.GetHotkey(0) == Key.Key1);

        await ClickAsync(rootOffset + page.HotkeyRowRect(0).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.A);
        await Frames(2);
        Check("ui: pressing A rebinds Slot 1 to Key.A (conflict swap with default Plant HP)",
            page.HotkeysPageOpen && !page.HotkeyAwaitingKey && MenuSettings.GetHotkey(0) == Key.A);
        Check("ui: hotkey cfg persisted slot1=A", ConfigText().Contains("slot1=" + (long)Key.A), ConfigText().Replace("\n", " "));
        Check("ui: row caption reflects the new binding", page.HotkeyRowDisplayText(0).Contains("A"), page.HotkeyRowDisplayText(0));
        Check("ui: binding Slot 1 to A swaps Plant HP to old slot1 Key1 and persists hotkeys/planthealth",
            MenuSettings.GetHotkey(MenuSettings.HotkeyPlantHealthIndex) == Key.Key1 &&
            ConfigText().Contains("planthealth=" + (long)Key.Key1) && AllBindingsUnique(), HotkeySummary());

        await ClickAsync(rootOffset + page.HotkeyRowRect(11).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.A);
        await Frames(2);
        Check("ui: binding Speed Cycle to an already-owned key swaps: slow=A, slot1=old slow TAB",
            MenuSettings.GetHotkey(11) == Key.A && MenuSettings.GetHotkey(0) == Key.Tab && AllBindingsUnique(),
            HotkeySummary());
        Check("ui: swap persisted both hotkeys/slot1=TAB and hotkeys/slow=A",
            ConfigText().Contains("slot1=" + (long)Key.Tab) && ConfigText().Contains("slow=" + (long)Key.A));

        await ClickAsync(rootOffset + MoreSettingsPage.HotkeyClearRect.GetCenter());
        await Frames(2);
        Check("ui: Clear button clears the selected slow binding to Key.None and persists slow=0",
            page.HotkeySelectedRow == 11 && MenuSettings.GetHotkey(11) == Key.None && ConfigText().Contains("slow=0") && AllBindingsUnique());
        Check("ui: cleared row shows unbound marker", page.HotkeyRowDisplayText(11).Contains("None") || page.HotkeyRowDisplayText(11).Contains("NONE") || page.HotkeyRowDisplayText(11).Contains("无"),
            page.HotkeyRowDisplayText(11));

        await ClickAsync(rootOffset + MoreSettingsPage.HotkeyResetRect.GetCenter());
        await Frames(2);
        Check("ui: Reset restores all 15 defaults in memory and cfg (fullscreen=F11, Plant HP=A, Zombie HP=S)",
            DefaultKeysMatch() && ConfigText().Contains("slot1=" + (long)Key.Key1) && ConfigText().Contains("slow=" + (long)Key.Tab) &&
            ConfigText().Contains("planthealth=" + (long)Key.A) && ConfigText().Contains("zombiehealth=" + (long)Key.S));

        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(3);
        Check("ui: subpage original Back slab returns to main settings page (page still alive)",
            !page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen());
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(2);
        Check("ui: Hotkeys subpage can be reopened", page.HotkeysPageOpen);

        // r138: the two new actions rebind like every other row; conflict swaps and Reset are real UI flows.
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        Check("ui: click Plant HP row enters waiting-for-key state",
            page.HotkeyAwaitingKey && page.HotkeyWaitingRow == 13 && page.HotkeySelectedRow == 13);
        await PushKeyAsync(Key.P);
        await Frames(2);
        Check("ui: Plant HP rebinds to P and persists immediately (hotkeys/planthealth)",
            MenuSettings.GetHotkey(13) == Key.P && ConfigText().Contains("planthealth=" + (long)Key.P) &&
            page.HotkeyRowDisplayText(13).EndsWith(": P") && !page.HotkeyAwaitingKey, HotkeySummary());
        await ClickAsync(rootOffset + page.HotkeyRowRect(14).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.Z);
        await Frames(2);
        Check("ui: Zombie HP rebinds to Z and persists immediately (hotkeys/zombiehealth)",
            MenuSettings.GetHotkey(14) == Key.Z && ConfigText().Contains("zombiehealth=" + (long)Key.Z) &&
            page.HotkeyRowDisplayText(14).EndsWith(": Z") && AllBindingsUnique(), HotkeySummary());
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.Z);
        await Frames(2);
        Check("ui: Plant HP capturing Zombie HP's Z swaps: planthealth=Z, zombiehealth=old P, unique and persisted",
            MenuSettings.GetHotkey(13) == Key.Z && MenuSettings.GetHotkey(14) == Key.P && AllBindingsUnique() &&
            ConfigText().Contains("planthealth=" + (long)Key.Z) && ConfigText().Contains("zombiehealth=" + (long)Key.P),
            HotkeySummary());
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeyResetRect.GetCenter());
        await Frames(2);
        Check("ui: Reset after the new-action rebinds restores Plant HP=A and Zombie HP=S",
            DefaultKeysMatch() && ConfigText().Contains("planthealth=" + (long)Key.A) && ConfigText().Contains("zombiehealth=" + (long)Key.S));

        await PushKeyAsync(Key.Escape);
        await Frames(2);
        Check("ui: Esc on subpage (not waiting) returns to the main settings page",
            !page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen());
        await PushKeyAsync(Key.Escape);
        await Frames(5);
        var optionsAgain = Raw(menu, "_options") as OptionsOverlay;
        Check("ui: Esc on main page closes it and returns a fresh Options overlay",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(page) && optionsAgain != null && GodotObject.IsInstanceValid(optionsAgain));
        if (optionsAgain == null) return;

        // ---- leave a known persisted state for the separate-process persistence run ----
        await ClickAsync(rootOffset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(5);
        var page2 = menu.ActiveMoreSettings;
        Check("ui: Options stone reopens the page for persisted-state setup", page2 != null);
        if (page2 == null) return;
        await ClickAsync(rootOffset + MoreSettingsPage.BigSunCheckboxRect.GetCenter());
        await ClickAsync(rootOffset + MoreSettingsPage.AutoCollectCheckboxRect.GetCenter());
        await Frames(2);
        Check("ui: final persisted BigSun + AutoCollect both ON", MenuSettings.BigSun && MenuSettings.AutoCollect);
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(2);
        await ClickAsync(rootOffset + page2.HotkeyRowRect(0).GetCenter());
        await PushKeyAsync(Key.A);
        await Frames(1);
        await ClickAsync(rootOffset + page2.HotkeyRowRect(10).GetCenter());
        await PushKeyAsync(Key.F);
        await Frames(1);
        await ClickAsync(rootOffset + page2.HotkeyRowRect(11).GetCenter());
        await PushKeyAsync(Key.S);
        await Frames(2);
        Check("ui: final real rebinds: slot1=A, shovel=F, slow=S, all bindings unique",
            MenuSettings.GetHotkey(0) == Key.A && MenuSettings.GetHotkey(10) == Key.F && MenuSettings.GetHotkey(11) == Key.S && AllBindingsUnique(),
            HotkeySummary());
        Check("ui: final rebinds swap the new HP defaults too: planthealth=Key1, zombiehealth=Tab, unique",
            MenuSettings.GetHotkey(13) == Key.Key1 && MenuSettings.GetHotkey(14) == Key.Tab && AllBindingsUnique(), HotkeySummary());
        var cfgFinal = ConfigText();
        Check("ui: final cfg has both opt-ins and all persisted key codes",
            cfgFinal.Contains("big_sun=true") && cfgFinal.Contains("auto_collect=true") &&
            cfgFinal.Contains("slot1=" + (long)Key.A) && cfgFinal.Contains("shovel=" + (long)Key.F) && cfgFinal.Contains("slow=" + (long)Key.S) &&
            cfgFinal.Contains("planthealth=" + (long)Key.Key1) && cfgFinal.Contains("zombiehealth=" + (long)Key.Tab));
        await Shot("r109_" + _tag + "_hotkeys_final");
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(2);
        Check("ui: final Back returns to the main page with both checkboxes still ON",
            !page2.HotkeysPageOpen && GodotObject.IsInstanceValid(page2) && MenuSettings.BigSun && MenuSettings.AutoCollect &&
            MenuSettings.Widescreen16x9 == wide && MenuSettings.HdTextures == hd);
        await Shot("r109_" + _tag + "_main_final");
    }

    private static bool DefaultKeysMatch()
    {
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
            if (MenuSettings.GetHotkey(i) != s_defaultKeys[i]) return false;
        return true;
    }


    // ====================================================================== battle cases
    private const float SlowScale = 0.3f;
    private const float FastScale = 2.0f;

    private async Task<LevelScene?> SpawnLevelAsync()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startPhase", "battle");
        SetRaw(level, "_autoChooser", true);
        AddChild(level);
        var reached = await WaitUntil(() =>
        {
            var rt = Raw(level, "_runtime");
            return rt is LevelRuntime r && r.Phase == LevelPhase.Battle;
        }, 8000);
        Check("battle: 1-1 reaches Battle in the real LevelScene", reached, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        if (!reached) return null;
        await Frames(4);
        return level;
    }

    private static void ClearSuns(LevelRuntime runtime) => ((IList)Raw(runtime, "_suns")!).Clear();
    private static void ClearCoins(LevelRuntime runtime) => ((IList)Raw(runtime, "_coins")!).Clear();

    private async Task RunBattleAsync()
    {
        await Frames(3);
        Check("battle: slow motion starts OFF with Engine.TimeScale=1.0",
            Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f && !(bool)(Raw(GetTree().Root, "__paused") ?? false));
        var level = await SpawnLevelAsync();
        if (level == null) return;
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        if (_focus == "default") await BattleDefaultAsync(level, runtime);
        else if (_focus == "bigsun") await BattleBigSunAsync(level, runtime);
        else if (_focus == "auto") await BattleAutoCollectAsync(level, runtime);
        else if (_focus == "persist") await BattlePersistAsync(level, runtime);
        else if (_focus == "realtime") await BattleRealtimeAsync(level, runtime);
        else Check("known battle focus", false, _focus);

        if (GodotObject.IsInstanceValid(level))
        {
            if (Mathf.Abs((float)Engine.TimeScale - 1f) > 1e-6f) Engine.TimeScale = 1.0;
            level.QueueFree();
            await Frames(2);
        }
    }

    // ---------------------------------------------------------------- default / off path
    private async Task BattleDefaultAsync(LevelScene level, LevelRuntime runtime)
    {
        Check("default: BigSun=false AutoCollect=false loaded from cfg", !MenuSettings.BigSun && !MenuSettings.AutoCollect);
        Check("default: starting sun = original 150 (not doubled when Big Sun OFF)", runtime.Sun == 150, $"sun={runtime.Sun}");
        Check("default: hotkeys are the rounded defaults", DefaultKeysMatch());
        Check("default: nothing selected at Battle start", runtime.SelectedCard == -1 && !runtime.ShovelSelected);

        ClearSuns(runtime);
        ClearCoins(runtime);
        runtime.SpawnProducedSun(15, 300f, 200f, 0f, -1f, 300f, SunCoinRules.PlantInitialScale);
        var small = runtime.Suns[^1];
        Check("default: off path keeps produced 15-value sun at 15, scale .2, uncollected",
            small.Value == 15 && !small.Collected && small.FromPlant && Mathf.Abs(small.Scale - 0.2f) < 1e-4f,
            $"value={small.Value} scale={small.Scale}");
        runtime.SpawnProducedSun(25, 320f, 200f, 0f, -1f, 300f, SunCoinRules.PlantInitialScale);
        var normalSun = runtime.Suns[^1];
        Check("default: off path keeps produced 25-value sun at 25, scale .4, uncollected",
            normalSun.Value == 25 && !normalSun.Collected && Mathf.Abs(normalSun.Scale - 0.4f) < 1e-4f,
            $"value={normalSun.Value} scale={normalSun.Scale}");
        ClearSuns(runtime);
        runtime.SpawnSun(25, 100f, 100f);
        Check("default: off path SpawnSun(25) stays 25 uncollected", runtime.Suns[^1].Value == 25 && !runtime.Suns[^1].Collected);
        ClearSuns(runtime);
        var fallBefore = runtime.SkySunsFallen;
        SetRaw(runtime, "_skySunCountdown", 1);
        runtime.Step();
        var sky = runtime.Suns.Count > 0 ? runtime.Suns[^1] : default;
        Check("default: off path sky sun spawn value is 25 and uncollected",
            runtime.SkySunsFallen == fallBefore + 1 && runtime.Suns.Count > 0 && sky.Value == 25 && !sky.Collected,
            $"fallen={runtime.SkySunsFallen} suns={runtime.Suns.Count} value={(runtime.Suns.Count > 0 ? sky.Value : -1)}");
        ClearSuns(runtime);
        Call(runtime, "SpawnWhackSunCoinMotion", 300f, 200f);
        Check("default: off path whack sun-burst token is 25 and uncollected",
            runtime.Suns.Count == 1 && runtime.Suns[0].Value == 25 && runtime.Suns[0].FromCoinMotion && !runtime.Suns[0].Collected);
        ClearSuns(runtime);
        var w0 = runtime.WalletCoins;
        runtime.SpawnCoinForTest(CoinKind.Silver, 400, 300);
        Check("default: off path money coin stays uncollected at spawn; wallet unchanged",
            runtime.Coins.Count == 1 && !runtime.Coins[0].Collected && runtime.WalletCoins == w0);
        ClearCoins(runtime);

        // ---- empty slot is a silent no-op ----
        var seedId = runtime.BattleCards.Count > 0 ? runtime.BattleCards[0].SeedId : "PEASHOOTER";
        var cardList = (IList)(Raw(runtime, "_battleCards") ?? throw new Exception("_battleCards missing"));
        cardList.Clear();
        var flashBefore = (int)(Raw(level, "_sunMoneyFlashUntilTick") ?? -1);
        await PushKeyAsync(Key.Key1);
        Check("default: slot key on an empty bank is a no-op (no selection, no buzzer flash)",
            runtime.SelectedCard == -1 && runtime.BattleCards.Count == 0 &&
            (int)(Raw(level, "_sunMoneyFlashUntilTick") ?? -1) == flashBefore);
        var addBattleCard = typeof(LevelRuntime).GetMethod("AddBattleCard", F) ?? throw new Exception("AddBattleCard missing");
        for (var i = 0; i < 10; i++)
            addBattleCard.Invoke(runtime, new object?[] { i, seedId });
        SetRaw(runtime, "_battleSun", 5000);
        Check("default: probe installed a 10-slot bank of real plant cards + affordable sun",
            runtime.BattleCards.Count == 10 && runtime.SpendableSun >= 5000, $"cards={runtime.BattleCards.Count} seedId={seedId}");

        // ---- digit keys 1..9 and 0 map to slots 1..10, same key toggles off ----
        for (var i = 0; i < 10; i++)
        {
            await PushKeyAsync(s_defaultKeys[i]);
            var picked = runtime.SelectedCard == i;
            await PushKeyAsync(s_defaultKeys[i]);
            var toggled = runtime.SelectedCard == -1;
            Check($"default: key {s_defaultKeys[i]} picks slot {i + 1}; the same key again cancels (mouse toggle equivalent)",
                picked && toggled, $"picked={picked} after={runtime.SelectedCard}");
        }

        // ---- mouse equivalence while a card is already held ----
        await PushKeyAsync(Key.Key1);
        var slot1Held = runtime.SelectedCard == 0;
        await PushKeyAsync(Key.Key2);
        var keyCancelsOther = runtime.SelectedCard == -1;
        await PushKeyAsync(Key.Key1);
        var againHeld = runtime.SelectedCard == 0;
        var rect1 = (Rect2)(Call(level, "CardArtRect", 1) ?? default(Rect2));
        await ClickAsync(level.Position + rect1.GetCenter());
        var clickCancelsOther = runtime.SelectedCard == -1;
        Check("default: pressing another slot key while a card is held cancels just like a real click on that other card",
            slot1Held && keyCancelsOther && againHeld && clickCancelsOther && rect1.Size.X > 0,
            $"held={slot1Held} key={keyCancelsOther} heldAgain={againHeld} click={clickCancelsOther} rect={rect1}");
        await PushKeyAsync(Key.Key1);
        var heldForSameClick = runtime.SelectedCard == 0;
        var rect0 = (Rect2)(Call(level, "CardArtRect", 0) ?? default(Rect2));
        await ClickAsync(level.Position + rect0.GetCenter());
        Check("default: real mouse click on the held card cancels, same result as the second key press",
            heldForSameClick && runtime.SelectedCard == -1);

        // ---- shovel key ----
        if (runtime.ShovelAvailable) SetRaw(runtime, "_shovelUnlocked", false);
        await PushKeyAsync(Key.Q);
        Check("default: Q cannot pick a shovel when the level/profile does not offer it",
            !runtime.ShovelSelected && !runtime.ShovelAvailable);
        SetRaw(runtime, "_shovelUnlocked", true);
        Check("default: shovel becomes available after the profile unlock bit is set", runtime.ShovelAvailable);
        await PushKeyAsync(Key.Q);
        var pickedShovel = runtime.ShovelSelected;
        await PushKeyAsync(Key.Q);
        var droppedShovel = runtime.ShovelSelected;
        Check("default: Q picks up the shovel; Q again drops it (shovel button click equivalent)",
            pickedShovel && !droppedShovel);
        await PushKeyAsync(Key.Q);
        var qBeforeCard = runtime.ShovelSelected;
        await PushKeyAsync(Key.Key1);
        Check("default: pressing a slot key with the shovel held drops the shovel like clicking that card",
            qBeforeCard && !runtime.ShovelSelected && runtime.SelectedCard == -1);
        await PushKeyAsync(Key.Key1);
        var cardHeld = runtime.SelectedCard == 0;
        await PushKeyAsync(Key.Q);
        Check("default: Q with a card held cancels the held card (same as clicking the shovel area)",
            cardHeld && runtime.SelectedCard == -1 && !runtime.ShovelSelected);

        // ---- runtime rebind + conflict swap effects (real persisted UI flow is in case=ui) ----
        MenuSettings.BindHotkey(0, Key.A);
        await PushKeyAsync(Key.Key1);
        var oldSlotKeyDead = runtime.SelectedCard == -1;
        await PushKeyAsync(Key.A);
        var newSlotKeyWorks = runtime.SelectedCard == 0;
        await PushKeyAsync(Key.A);
        var newSlotKeyCancels = runtime.SelectedCard == -1;
        Check("default: rebound slot1=A works in Battle; old Key1 no longer picks",
            oldSlotKeyDead && newSlotKeyWorks && newSlotKeyCancels, HotkeySummary());
        var conflict = MenuSettings.BindHotkey(0, Key.Key2);
        Check("default: BindHotkey conflict swaps slot1/slot2 and stays unique",
            conflict == 1 && MenuSettings.GetHotkey(0) == Key.Key2 && MenuSettings.GetHotkey(1) == Key.A && AllBindingsUnique(),
            HotkeySummary());
        await PushKeyAsync(Key.Key2);
        var swappedSelect0 = runtime.SelectedCard == 0;
        await PushKeyAsync(Key.Key2);
        await PushKeyAsync(Key.A);
        var swappedSelect1 = runtime.SelectedCard == 1;
        await PushKeyAsync(Key.A);
        Check("default: swapped bindings take effect in Battle", swappedSelect0 && swappedSelect1);
        MenuSettings.BindHotkey(MenuSettings.HotkeyShovelIndex, Key.E);
        await PushKeyAsync(Key.Q);
        var oldShovelDead = !runtime.ShovelSelected;
        await PushKeyAsync(Key.E);
        var newShovelWorks = runtime.ShovelSelected;
        await PushKeyAsync(Key.E);
        Check("default: rebound shovel=E works, old Q no longer picks the shovel",
            oldShovelDead && newShovelWorks && !runtime.ShovelSelected, HotkeySummary());
        MenuSettings.BindHotkey(MenuSettings.HotkeySlowIndex, Key.T);
        await PushKeyAsync(Key.Tab);
        var oldSlowDead = level.BattleSpeedStage == SpeedStage.Normal && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f;
        await PushKeyAsync(Key.T);
        var newSlowOn = level.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f;
        await PushKeyAsync(Key.T);
        var newFastOn = level.FastModeActive && Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f;
        await PushKeyAsync(Key.T);
        var newSlowOff = level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
                         Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f;
        Check("default: rebound speed=T cycles 30 -> 200 -> 100; old TAB is no longer the speed key",
            oldSlowDead && newSlowOn && newFastOn && newSlowOff, HotkeySummary());
        MenuSettings.ResetHotkeysToDefaults();
        Check("default: probe restored rounded hotkey defaults in memory", DefaultKeysMatch());

        // ---- r138 three-state speed timing with the default TAB binding (fixed 60 fps driver) ----
        await Frames(2);
        Check("timing: before the speed cycle, Engine.TimeScale == 1.0, stage Normal and no cursor held",
            Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f && runtime.SelectedCard == -1 && !runtime.ShovelSelected &&
            level.BattleSpeedStage == SpeedStage.Normal && !level.SpeedTimeScaleApplied);
        var t0 = runtime.BattleTick;
        await Frames(60);
        var normalDelta = runtime.BattleTick - t0;
        GD.Print($"R109 TIMING normal frames=60 ticks={normalDelta} timeScale={Engine.TimeScale}");
        Check("timing: baseline normal cadence advances ~100 BattleTicks per 60 frames", normalDelta >= 90 && normalDelta <= 112, $"delta={normalDelta}");
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("timing: 1st TAB = Slow 30 TPS: SlowModeActive + Engine.TimeScale == 0.3",
            level.SlowModeActive && level.SlowTimeScaleApplied && !level.FastModeActive &&
            level.SpeedCycleTargetTps == 30 && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f,
            $"active={level.SlowModeActive} applied={level.SlowTimeScaleApplied} ts={Engine.TimeScale}");
        var t1 = runtime.BattleTick;
        await Frames(60);
        var slowDelta = runtime.BattleTick - t1;
        GD.Print($"R109 TIMING slow frames=60 ticks={slowDelta} timeScale={Engine.TimeScale}");
        Check("timing: during Slow 60 rendered frames advance ~30 BattleTicks (frame loop still runs)",
            slowDelta >= 20 && slowDelta <= 42 && slowDelta * 2 <= normalDelta, $"slow={slowDelta} normal={normalDelta}");
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("timing: 2nd TAB = Fast 200 TPS: FastModeActive + Engine.TimeScale == 2.0 (SlowModeActive false)",
            level.FastModeActive && level.FastTimeScaleApplied && !level.SlowModeActive && !level.SlowTimeScaleApplied &&
            level.SpeedCycleTargetTps == 200 && Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f,
            $"fast={level.FastModeActive} applied={level.FastTimeScaleApplied} ts={Engine.TimeScale}");
        var tFast = runtime.BattleTick;
        await Frames(60);
        var fastDelta = runtime.BattleTick - tFast;
        GD.Print($"R109 TIMING fast frames=60 ticks={fastDelta} timeScale={Engine.TimeScale}");
        Check("timing: during Fast 60 rendered frames advance ~200 BattleTicks (2x normal, not 4x)",
            fastDelta >= 150 && fastDelta <= 250 && fastDelta >= normalDelta * 3 / 2 && fastDelta < normalDelta * 3,
            $"fast={fastDelta} normal={normalDelta}");
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("timing: 3rd TAB restores 100 TPS: Normal stage, Engine.TimeScale=1.0, no speed flags",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SpeedTimeScaleApplied && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f,
            $"stage={level.BattleSpeedStage} ts={Engine.TimeScale}");
        var t2 = runtime.BattleTick;
        await Frames(30);
        var restoredDelta = runtime.BattleTick - t2;
        Check("timing: after the 3rd TAB normal tick rate resumes (~50 ticks per 30 frames)",
            restoredDelta >= 42 && restoredDelta <= 60, $"delta={restoredDelta}");

        // ---- pause suspends the speed scale (menu/pause time stays normal), Slow stage ----
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("pause: Slow 30 TPS active before pausing", level.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        Call(level, "SetPaused", true, false);
        await Frames(2);
        Check("pause: opening pause suspends 0.3 to 1.0 while the Slow stage stays selected",
            (bool)(Raw(level, "_paused") ?? false) && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f &&
            level.SlowModeActive && level.SpeedCycleSuspended && !level.SlowTimeScaleApplied && !level.SpeedTimeScaleApplied,
            $"paused={Raw(level, "_paused")} ts={Engine.TimeScale} slow={level.SlowModeActive} suspended={level.SpeedCycleSuspended}");
        var pausedTick = runtime.BattleTick;
        await Frames(15);
        Check("pause: BattleTick is frozen while paused and time scale is normal", runtime.BattleTick == pausedTick);
        var cardBeforePause = runtime.SelectedCard;
        await PushKeyAsync(Key.Key1);
        Check("pause: slot hotkey is ignored while paused", runtime.SelectedCard == cardBeforePause && !runtime.ShovelSelected);
        await PushKeyAsync(Key.Tab);
        Check("pause: TAB is ignored while paused (Slow stage selected, suspended, TimeScale still 1.0)",
            level.SlowModeActive && level.SpeedCycleSuspended && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f);
        Call(level, "SetPaused", false, false);
        await Frames(2);
        Check("pause: resuming restores the suspended Slow TimeScale=0.3", !(bool)(Raw(level, "_paused") ?? false) &&
            level.SlowTimeScaleApplied && !level.SpeedCycleSuspended && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        var resumedTick = runtime.BattleTick;
        await Frames(20);
        var resumedDelta = runtime.BattleTick - resumedTick;
        Check("pause: after resume the battle ticks slowly again (~6 ticks / 20 frames)", resumedDelta >= 2 && resumedDelta <= 12,
            $"delta={resumedDelta}");

        // ---- pause suspends the speed scale, Fast stage ----
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("pause: Fast 200 TPS active before the second pause", level.FastModeActive && Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f);
        Call(level, "SetPaused", true, false);
        await Frames(2);
        Check("pause: opening pause suspends 2.0 to 1.0 while the Fast stage stays selected",
            (bool)(Raw(level, "_paused") ?? false) && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f &&
            level.FastModeActive && level.SpeedCycleSuspended && !level.FastTimeScaleApplied && !level.SpeedTimeScaleApplied,
            $"paused={Raw(level, "_paused")} ts={Engine.TimeScale} fast={level.FastModeActive} suspended={level.SpeedCycleSuspended}");
        var pausedTickFast = runtime.BattleTick;
        await Frames(10);
        Check("pause: BattleTick is frozen while paused during the Fast stage", runtime.BattleTick == pausedTickFast);
        Call(level, "SetPaused", false, false);
        await Frames(2);
        Check("pause: resuming restores the suspended Fast TimeScale=2.0", !(bool)(Raw(level, "_paused") ?? false) &&
            level.FastTimeScaleApplied && !level.SpeedCycleSuspended && Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f,
            $"ts={Engine.TimeScale} fastApplied={level.FastTimeScaleApplied}");
        var fastResumedTick = runtime.BattleTick;
        await Frames(20);
        var fastResumedDelta = runtime.BattleTick - fastResumedTick;
        Check("pause: after resume the battle ticks fast again (~65 ticks / 20 frames at 60 fps)",
            fastResumedDelta >= 40 && fastResumedDelta <= 95, $"delta={fastResumedDelta}");
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("pause: TAB after resume toggles Fast -> Normal at 1.0",
            level.BattleSpeedStage == SpeedStage.Normal && !level.FastModeActive && !level.SlowModeActive &&
            Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f, $"stage={level.BattleSpeedStage} ts={Engine.TimeScale}");

        // ---- modal guard ----
        SetRaw(level, "_inLevelAlmanacOpen", true);
        var modalBefore = runtime.SelectedCard;
        await PushKeyAsync(Key.Key1);
        await PushKeyAsync(Key.Tab);
        Check("modal: in-level Almanac open blocks slot and speed hotkeys",
            runtime.SelectedCard == modalBefore && level.BattleSpeedStage == SpeedStage.Normal &&
            Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f);
        SetRaw(level, "_inLevelAlmanacOpen", false);

        // ---- r138: leaving Battle (real award path -> Won) gives 100 TPS back ----
        await PushKeyAsync(Key.Tab); // Slow
        await PushKeyAsync(Key.Tab); // Fast
        await Frames(1);
        Check("phase: Fast 2.0 is armed before the battle ends", level.FastModeActive && Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f);
        var awardStarted = runtime.StartLevelAwardForTest(400f, 240f);
        var awardCollected = runtime.CollectLevelAward();
        var awardSteps = 0;
        while (runtime.Phase == LevelPhase.Battle && awardSteps++ < 5000) runtime.Step();
        Check("phase: the real level-award path reaches Won",
            awardStarted && awardCollected && runtime.Phase == LevelPhase.Won,
            $"started={awardStarted} collected={awardCollected} phase={runtime.Phase} steps={awardSteps}");
        await Frames(3);
        Check("phase: leaving Battle resets the speed cycle to 100 TPS (Normal, 1.0, no residual flags)",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SpeedTimeScaleApplied && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f,
            $"stage={level.BattleSpeedStage} ts={Engine.TimeScale} applied={level.SpeedTimeScaleApplied}");
        level.QueueFree();
        await Frames(2);
        Check("phase: the Won level was freed with Engine.TimeScale back at 1.0", Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f);

        // ---- leaving the level resets the speed cycle / Engine.TimeScale ----
        var exitLevel = await SpawnLevelAsync();
        if (exitLevel == null) return;
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("exit: Slow is armed before leaving the level", exitLevel.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("exit: Fast is armed before leaving the level", exitLevel.FastModeActive && Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f);
        exitLevel.QueueFree();
        await Frames(2);
        Check("exit: leaving the level resets Engine.TimeScale to 1.0", Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f,
            $"timeScale={Engine.TimeScale}");
        Check("exit: level instance was freed", !GodotObject.IsInstanceValid(exitLevel));
    }

    // ---------------------------------------------------------------- Big Sun
    private async Task BattleBigSunAsync(LevelScene level, LevelRuntime runtime)
    {
        Check("bigsun: persisted option loaded ON (AutoCollect OFF)", MenuSettings.BigSun && !MenuSettings.AutoCollect);
        Check("bigsun: 1-1 starting sun stays 150 in the real Battle bank (only produced sun doubles)",
            runtime.Sun == 150, $"sun={runtime.Sun}");
        Check("bigsun: value rule 15->25 and every other positive value x2",
            LevelRuntime.EffectiveSunValue(15) == 25 && LevelRuntime.EffectiveSunValue(25) == 50 &&
            LevelRuntime.EffectiveSunValue(50) == 100 && LevelRuntime.EffectiveSunValue(123) == 246 && !MenuSettings.AutoCollect);
        Engine.TimeScale = 0;
        await Frames(1);
        ClearSuns(runtime);
        runtime.SpawnProducedSun(25, 300f, 200f, 0f, -1f, 300f, SunCoinRules.PlantInitialScale);
        var normalSun = runtime.Suns[^1];
        Check("bigsun: produced 25-value sun token becomes 50; initial scale .4*GetSunScale(50)=.8; stays uncollected",
            normalSun.Value == 50 && Mathf.Abs(normalSun.Scale - 0.8f) < 1e-4f && !normalSun.Collected,
            $"value={normalSun.Value} scale={normalSun.Scale}");
        ClearSuns(runtime);
        runtime.SpawnProducedSun(15, 300f, 200f, 0f, -1f, 300f, SunCoinRules.PlantInitialScale);
        var small = runtime.Suns[^1];
        Check("bigsun: Sun-shroom small output 15 becomes 25 (not 30); scale uses the 25 anchor",
            small.Value == 25 && Mathf.Abs(small.Scale - 0.4f) < 1e-4f, $"value={small.Value} scale={small.Scale}");
        ClearSuns(runtime);
        runtime.SpawnSun(25, 100f, 100f);
        Check("bigsun: SpawnSun(25) -> value 50 with value scale 2",
            runtime.Suns[^1].Value == 50 && Mathf.Abs(runtime.Suns[^1].Scale - 2f) < 1e-3f);
        ClearSuns(runtime);
        var fallBefore = runtime.SkySunsFallen;
        SetRaw(runtime, "_skySunCountdown", 1);
        runtime.Step();
        var sky = runtime.Suns[^1];
        Check("bigsun: sky sun becomes 50 with value scale 2",
            runtime.SkySunsFallen == fallBefore + 1 && sky.Value == 50 && Mathf.Abs(sky.Scale - 2f) < 1e-3f,
            $"value={sky.Value} scale={sky.Scale}");
        ClearSuns(runtime);
        Call(runtime, "SpawnWhackSunCoinMotion", 300f, 200f);
        var burst = runtime.Suns[^1];
        Check("bigsun: whack-a-zombie sun-burst token 25 -> 50 with value scale 2",
            burst.Value == 50 && burst.FromCoinMotion && Mathf.Abs(burst.Scale - 2f) < 1e-3f,
            $"value={burst.Value} scale={burst.Scale}");
        ClearSuns(runtime);
        Engine.TimeScale = 1;
        await Frames(1);
    }

    // ---------------------------------------------------------------- Auto Collect
    private async Task BattleAutoCollectAsync(LevelScene level, LevelRuntime runtime)
    {
        Check("auto: persisted option loaded ON (BigSun OFF)", MenuSettings.AutoCollect && !MenuSettings.BigSun);
        Engine.TimeScale = 0;
        await Frames(1);
        ClearSuns(runtime);
        ClearCoins(runtime);
        var sunStart = runtime.Sun;
        var sunCountStart = runtime.SunCollectedCount;
        runtime.SpawnProducedSun(25, 400f, 300f, 0f, -1f, 330f, SunCoinRules.PlantInitialScale);
        Check("auto: produced sun is Collected immediately at spawn (original Collected flight state)",
            runtime.Suns.Count == 1 && runtime.Suns[0].Collected && runtime.Suns[0].Value == 25 && runtime.SunBeingCollected == 25,
            $"suns={runtime.Suns.Count} collected={(runtime.Suns.Count > 0 && runtime.Suns[0].Collected)} pending={runtime.SunBeingCollected}");
        Check("auto: sun value is not credited before the original flight arrives", runtime.Sun == sunStart);
        await Shot("r109_" + _tag + "_auto_sun_flying");
        var sunPos = new Vector2(runtime.Suns[0].X, runtime.Suns[0].Y);
        Check("auto: clicking an already auto-collected sun cannot collect it again", !runtime.CollectSunAt(sunPos));
        var steps = 0;
        while (runtime.Suns.Count > 0 && steps < 600) { runtime.Step(); steps++; }
        Check("auto: original Collected flight credits the sun exactly once on arrival",
            runtime.Suns.Count == 0 && runtime.Sun == sunStart + 25 && runtime.SunCollectedCount == sunCountStart + 1 && steps > 0 && steps < 600,
            $"steps={steps} sun={runtime.Sun} collectedCount={runtime.SunCollectedCount}");
        for (var k = 0; k < 20; k++) runtime.Step();
        Check("auto: no duplicate credit after arrival / extra ticks", runtime.Sun == sunStart + 25 && runtime.SunCollectedCount == sunCountStart + 1);

        // money coins: silver, gold, diamond all immediately collected through BeginCoinCollection
        var w0 = runtime.WalletCoins;
        var id = runtime.SpawnCoinForTest(CoinKind.Silver, 400, 300);
        var coin = runtime.Coins.First(c => c.Id == id);
        Check("auto: silver coin is Collected immediately at spawn, bank fade starts, wallet unchanged before arrival",
            coin.Collected && runtime.CoinBankFadeTicks == CoinRules.CoinBankFadeTicks && runtime.WalletCoins == w0,
            $"collected={coin.Collected} fade={runtime.CoinBankFadeTicks} wallet={runtime.WalletCoins} before={w0}");
        var coinPos = new Vector2(coin.X + 30f, coin.Y + 30f);
        Check("auto: clicking an auto-collected coin cannot collect it again", !runtime.CollectCoinAt(coinPos));
        var cs = 0;
        while (runtime.Coins.Any(c => c.Id == id) && cs < 800) { runtime.Step(); cs++; }
        Check("auto: silver coin flight arrives, wallet credited exactly once (+1)",
            !runtime.Coins.Any(c => c.Id == id) && runtime.WalletCoins == w0 + 1, $"steps={cs} wallet={runtime.WalletCoins}");
        for (var k = 0; k < 20; k++) runtime.Step();
        Check("auto: no duplicate coin credit after arrival", runtime.WalletCoins == w0 + 1);
        foreach (var kind in new[] { CoinKind.Gold, CoinKind.Diamond })
        {
            var before = runtime.WalletCoins;
            var cid = runtime.SpawnCoinForTest(kind, 420, 280);
            var tok = runtime.Coins.First(c => c.Id == cid);
            var wasCollected = tok.Collected;
            var cst = 0;
            while (runtime.Coins.Any(c => c.Id == cid) && cst < 1200) { runtime.Step(); cst++; }
            var expected = CoinRules.GetCoinValue(kind);
            Check($"auto: {kind} coin is immediately Collected and credits exactly +{expected} once",
                wasCollected && !runtime.Coins.Any(c => c.Id == cid) && runtime.WalletCoins == before + expected,
                $"collected={wasCollected} steps={cst} wallet={runtime.WalletCoins} before={before}");
        }

        // sky sun and whack sun-burst also enter the same collected flight immediately
        var beforeSky = runtime.Sun;
        var beforeSkyCount = runtime.SunCollectedCount;
        var fallBefore = runtime.SkySunsFallen;
        SetRaw(runtime, "_skySunCountdown", 1);
        runtime.Step();
        Check("auto: sky sun spawn is immediately Collected (Falling token now in bank flight)",
            runtime.SkySunsFallen == fallBefore + 1 && runtime.Suns.Count == 1 && runtime.Suns[0].Collected && runtime.Suns[0].Value == 25,
            $"suns={runtime.Suns.Count}");
        var ss = 0;
        while (runtime.Suns.Count > 0 && ss < 800) { runtime.Step(); ss++; }
        Check("auto: sky sun arrives and credits 25 once", runtime.Sun == beforeSky + 25 && runtime.SunCollectedCount == beforeSkyCount + 1,
            $"steps={ss} sun={runtime.Sun}");

        var beforeBurst = runtime.Sun;
        Call(runtime, "SpawnWhackSunCoinMotion", 300f, 200f);
        Check("auto: whack-a-zombie sun-burst token is spawned Collected",
            runtime.Suns.Count == 1 && runtime.Suns[0].Collected && runtime.Suns[0].FromCoinMotion && runtime.Suns[0].Value == 25);
        var bs = 0;
        while (runtime.Suns.Count > 0 && bs < 800) { runtime.Step(); bs++; }
        Check("auto: whack sun-burst token flies and credits 25 once", runtime.Sun == beforeBurst + 25, $"steps={bs} sun={runtime.Sun}");
        Engine.TimeScale = 1;
        await Frames(1);
    }

    // ---------------------------------------------------------------- persistence across process
    private async Task BattlePersistAsync(LevelScene level, LevelRuntime runtime)
    {
        Check("persist: loaded BigSun=true AutoCollect=true from saved cfg", MenuSettings.BigSun && MenuSettings.AutoCollect);
        Check("persist: loaded rebinds slot1=A shovel=F slow=S and all remain unique",
            MenuSettings.GetHotkey(0) == Key.A && MenuSettings.GetHotkey(10) == Key.F && MenuSettings.GetHotkey(11) == Key.S && AllBindingsUnique(),
            HotkeySummary());
        Check("persist: untouched slots stay default Key2..Key0",
            MenuSettings.GetHotkey(1) == Key.Key2 && MenuSettings.GetHotkey(9) == Key.Key0);
        Check("persist: r138 swap results survived the cfg round-trip (planthealth=Key1, zombiehealth=Tab)",
            MenuSettings.GetHotkey(13) == Key.Key1 && MenuSettings.GetHotkey(14) == Key.Tab,
            HotkeySummary());
        Check("persist: saved BigSun keeps 1-1 starting sun at 150 (produced sun only)", runtime.Sun == 150, $"sun={runtime.Sun}");
        if (runtime.BattleCards.Count == 0)
        {
            var addBattleCard = typeof(LevelRuntime).GetMethod("AddBattleCard", F) ?? throw new Exception("AddBattleCard missing");
            addBattleCard.Invoke(runtime, new object?[] { 0, "PEASHOOTER" });
        }
        SetRaw(runtime, "_battleSun", 5000);
        await PushKeyAsync(Key.Key1);
        Check("persist: old default Key1 no longer selects slot1 after loading the rebound cfg", runtime.SelectedCard == -1);
        await PushKeyAsync(Key.A);
        Check("persist: loaded Key.A selects slot1", runtime.SelectedCard == 0);
        await PushKeyAsync(Key.A);
        Check("persist: Key.A again cancels the selection", runtime.SelectedCard == -1);
        SetRaw(runtime, "_shovelUnlocked", true);
        await PushKeyAsync(Key.Q);
        Check("persist: old shovel default Q is unbound after cfg load", !runtime.ShovelSelected);
        await PushKeyAsync(Key.F);
        Check("persist: loaded shovel=F selects the shovel", runtime.ShovelSelected);
        await PushKeyAsync(Key.F);
        await PushKeyAsync(Key.S);
        Check("persist: loaded speed=S enters Slow 30 TPS (SlowModeActive, TimeScale 0.3)",
            level.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        await PushKeyAsync(Key.Tab);
        Check("persist: old speed default TAB no longer advances the cycle (zombie HP owns Tab after the swap)",
            level.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        await PushKeyAsync(Key.S);
        Check("persist: second S enters Fast 200 TPS (FastModeActive, TimeScale 2.0)",
            level.FastModeActive && Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f);
        await PushKeyAsync(Key.S);
        Check("persist: third S restores Normal 100 TPS at TimeScale 1.0",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f);

        Engine.TimeScale = 0;
        await Frames(1);
        ClearSuns(runtime);
        ClearCoins(runtime);
        var sun0 = runtime.Sun;
        runtime.SpawnProducedSun(25, 400f, 300f, 0f, -1f, 330f, SunCoinRules.PlantInitialScale);
        var s = runtime.Suns[^1];
        Check("persist: loaded BigSun + AutoCollect combine to a 50-value immediately Collected sun (initial scale .8)",
            s.Value == 50 && s.Collected && Mathf.Abs(s.Scale - 0.8f) < 1e-4f, $"value={s.Value} scale={s.Scale} collected={s.Collected}");
        var steps = 0;
        while (runtime.Suns.Count > 0 && steps < 800) { runtime.Step(); steps++; }
        Check("persist: that sun flies via the original collected path and credits 50 once", runtime.Sun == sun0 + 50,
            $"steps={steps} sun={runtime.Sun} expected={sun0 + 50}");
        Engine.TimeScale = 1;
        await Frames(1);
    }

    // ---------------------------------------------------------------- real-time FPS/TPS measurement
    private async Task BattleRealtimeAsync(LevelScene level, LevelRuntime runtime)
    {
        await Frames(30);
        Engine.MaxFps = 60;
        var sw = Stopwatch.StartNew();
        var tick0 = runtime.BattleTick;
        var frames = 0;
        while (sw.ElapsedMilliseconds < 1500) { await NextFrame(); frames++; }
        var normalMs = sw.Elapsed.TotalMilliseconds;
        var normalTicks = runtime.BattleTick - tick0;
        var normalFps = frames * 1000.0 / normalMs;
        var normalTps = normalTicks * 1000.0 / normalMs;
        GD.Print($"R109 REALTIME normal frames={frames} ms={normalMs:F0} fps={normalFps:F1} ticks={normalTicks} tps={normalTps:F1}");
        Check("realtime: normal Battle runs near 100 ticks/s and keeps rendering live frames",
            normalTps >= 65 && normalTps <= 130 && normalFps >= 25, $"fps={normalFps:F1} tps={normalTps:F1}");
        await PushKeyAsync(Key.Tab);
        await Frames(10);
        Check("realtime: TAB turns Engine.TimeScale to 0.3", level.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        sw.Restart();
        var tick1 = runtime.BattleTick;
        var framesSlow = 0;
        while (sw.ElapsedMilliseconds < 1500) { await NextFrame(); framesSlow++; }
        var slowMs = sw.Elapsed.TotalMilliseconds;
        var slowTicks = runtime.BattleTick - tick1;
        var slowFps = framesSlow * 1000.0 / slowMs;
        var slowTps = slowTicks * 1000.0 / slowMs;
        GD.Print($"R109 REALTIME slow frames={framesSlow} ms={slowMs:F0} fps={slowFps:F1} ticks={slowTicks} tps={slowTps:F1} ratio={slowTps / Math.Max(0.001, normalTps):F3}");
        Check("realtime: slow mode lowers ticks to about 3/10 of normal tps",
            slowTps >= 18 && slowTps <= 42 && slowTps / Math.Max(0.001, normalTps) >= 0.18 && slowTps / Math.Max(0.001, normalTps) <= 0.45,
            $"normalTps={normalTps:F1} slowTps={slowTps:F1}");
        Check("realtime: rendering FPS stays normal during slow mode (not reduced to 3/10)",
            slowFps >= 25 && slowFps >= normalFps * 0.6, $"normalFps={normalFps:F1} slowFps={slowFps:F1}");
        await PushKeyAsync(Key.Tab);
        await Frames(10);
        Check("realtime: 2nd TAB enters Fast 200 TPS (FastModeActive, Engine.TimeScale=2.0)",
            level.FastModeActive && level.FastTimeScaleApplied && !level.SlowModeActive &&
            Mathf.Abs((float)Engine.TimeScale - FastScale) < 1e-5f,
            $"fast={level.FastModeActive} ts={Engine.TimeScale}");
        sw.Restart();
        var tickFast = runtime.BattleTick;
        var framesFast = 0;
        while (sw.ElapsedMilliseconds < 1500) { await NextFrame(); framesFast++; }
        var fastMs = sw.Elapsed.TotalMilliseconds;
        var fastTicks = runtime.BattleTick - tickFast;
        var fastFps = framesFast * 1000.0 / fastMs;
        var fastTps = fastTicks * 1000.0 / fastMs;
        GD.Print($"R109 REALTIME fast frames={framesFast} ms={fastMs:F0} fps={fastFps:F1} ticks={fastTicks} tps={fastTps:F1} ratio={fastTps / Math.Max(0.001, normalTps):F3}");
        Check("realtime: Fast stage raises real ticks to ~200 TPS (about 2x normal, not 4x)",
            fastTps >= 150 && fastTps <= 250 && fastTps / Math.Max(0.001, normalTps) >= 1.55 &&
            fastTps / Math.Max(0.001, normalTps) <= 2.5,
            $"normalTps={normalTps:F1} fastTps={fastTps:F1}");
        Check("realtime: rendering FPS stays normal during fast mode (not doubled or dropped)",
            fastFps >= 25 && fastFps >= normalFps * 0.6, $"normalFps={normalFps:F1} fastFps={fastFps:F1}");
        await PushKeyAsync(Key.Tab);
        await Frames(3);
        Check("realtime: 3rd TAB restores Normal 100 TPS at Engine.TimeScale=1.0",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SpeedTimeScaleApplied && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f);
        sw.Restart();
        var tickRestored = runtime.BattleTick;
        var framesRestored = 0;
        while (sw.ElapsedMilliseconds < 1200) { await NextFrame(); framesRestored++; }
        var restoredMs = sw.Elapsed.TotalMilliseconds;
        var restoredTicks = runtime.BattleTick - tickRestored;
        var restoredTps = restoredTicks * 1000.0 / restoredMs;
        var restoredFps = framesRestored * 1000.0 / restoredMs;
        GD.Print($"R109 REALTIME restored frames={framesRestored} ms={restoredMs:F0} fps={restoredFps:F1} ticks={restoredTicks} tps={restoredTps:F1}");
        Check("realtime: after the 3rd TAB actual ticks are back at ~100 TPS and rendering is live (no 2x residue)",
            restoredTps >= 65 && restoredTps <= 130 && restoredFps >= 25, $"tps={restoredTps:F1} fps={restoredFps:F1}");
    }

    // ---------------------------------------------------------------- real RestartLevel / exit
    private async Task RunRestartAsync()
    {
        await Frames(3);
        var level = await SpawnLevelAsync();
        if (level == null) return;
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        Check("restart: baseline TimeScale 1.0 in Battle", runtime.Phase == LevelPhase.Battle && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f);
        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("restart: slow armed before RestartLevel (TimeScale 0.3)", level.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        // In this harness the probe hosts the level, so RestartLevel's original
        // current==GetParent() branch reloads the current (probe) scene; the old level is
        // freed and its _ExitTree/ResetSlowModeForExit has already set Engine.TimeScale=1.0.
        // The reloaded probe (static stage 1) then verifies that reset state and a fresh level.
        s_restartStage = 1;
        _skipFinalAwait = true;
        Call(level, "RestartLevel");
        // Do not await anything here: this probe instance is the scene being reloaded.
    }

    private async Task RunRestartAfterReloadAsync()
    {
        await Frames(3);
        Check("restart: ReloadCurrentScene completed and the reloaded probe starts with Engine.TimeScale=1.0",
            Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f, $"timeScale={Engine.TimeScale}");
        var level = await SpawnLevelAsync();
        if (level == null) return;
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        Check("restart: fresh LevelScene after RestartLevel starts at Normal 100 TPS (stage Normal, 1.0)",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SlowTimeScaleApplied && !level.FastTimeScaleApplied && Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f,
            $"stage={level.BattleSpeedStage} slow={level.SlowModeActive} fast={level.FastModeActive} ts={Engine.TimeScale}");
        var t0 = runtime.BattleTick;
        await Frames(60);
        var d = runtime.BattleTick - t0;
        GD.Print($"R109 TIMING after-restart frames=60 ticks={d} timeScale={Engine.TimeScale}");
        Check("restart: reloaded Battle ticks at the normal 100Hz cadence after reset", d >= 90 && d <= 112, $"delta={d}");
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("restart: TAB can turn slow on again on the reloaded level",
            level.SlowModeActive && Mathf.Abs((float)Engine.TimeScale - SlowScale) < 1e-5f);
        level.QueueFree();
        await Frames(2);
        Check("exit: leaving the slow reloaded level resets Engine.TimeScale to 1.0",
            Mathf.Abs((float)Engine.TimeScale - 1f) < 1e-6f, $"ts={Engine.TimeScale}");
    }

}
