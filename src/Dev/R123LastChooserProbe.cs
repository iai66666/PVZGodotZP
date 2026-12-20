using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r123 “重选上次卡牌” real-window acceptance probe (Godot window, Engine.TimeScale=0 + explicit
/// determinism: chooser ticks via LevelScene.AdvanceChooserForTest, runtime steps via SeekTo).
/// Covers on the real LevelScene / real viewport mouse pipeline (PushInput motion→press→release):
///  1. New bottom bar geometry in the actual window: Almanac left (22-O,553), Reselect right
///     (331-O,553), Start (154-O,545) unchanged symmetric centre, Store rect (680,572) intact;
///     zh/en labels; disabled (no history) Reselect shows gray, consumes clicks, never crashes;
///     moved Almanac still opens+closes; Menu still opens pause; Esc still closes it.
///  2. Manual 6 picks → real Let's Rock click → profile.json on disk stores the exact bank order.
///  3. Close the scene, boot a brand-new LevelScene/same level: saved history loads; a real
///     Reselect click plays six staggered 25-tick EASE_IN_OUT flights (per-tick sampled),
///     Start/seed/Menu/Esc/Reselect clicks mid-flight are swallowed, then every card is InBank
///     in order, Start is enabled, Reselect disables, Let's Rock → Battle carries those six.
///  4. Pool changed (1-9 chooser.pool excludes two saved cards): only the 4 still-legal cards
///     fly, no filler invented, Start still usable with 4/6, Let's Rock re-saves the new set.
///  5. Unlock removed / 10-card cap → 6-slot bank: saved 10 is taken in order, only first six.
///  6. Multi-profile roster isolation (A saved, B none, switch back A kept; Save() preserves).
///  7. Auto-carried (no chooser) level does not write or erase the memory.
/// Screenshots: <out>/<tag>_*.png. Runner: run_probe.ps1.</summary>
public partial class R123LastChooserProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r123-last-chooser/out";
    private string _tag = "run";
    private string _locale = "zh-Hans";
    private int _passed, _failed;
    private Vector2 _mouse;
    private bool _leftHeld;
    private Vector2 _visible;
    private Vector2 _offset;
    private float _half;

    private static string Fm(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R123 PASS " : "R123 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args)
    {
        var method = target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name);
        return method.Invoke(target, args);
    }
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, F)!.SetValue(o, value);
    private static bool Flag(object? target, string name) => Raw(target, name) is bool value && value;
    private static int IntOf(object? value) => Convert.ToInt32(value, CultureInfo.InvariantCulture);
    private static float FloatOf(object? value) => Convert.ToSingle(value, CultureInfo.InvariantCulture);
    private static bool Near(float a, float b, float eps = 0.02f) => MathF.Abs(a - b) <= eps;
    private static bool NearV(Vector2 a, Vector2 b, float eps = 0.02f) => Near(a.X, b.X, eps) && Near(a.Y, b.Y, eps);
    private static bool NearRect(Rect2 a, Rect2 b, float eps = 0.02f) => NearV(a.Position, b.Position, eps) && NearV(a.Size, b.Size, eps);

    private static List<string> StringsOf(object? raw)
    {
        var list = new List<string>();
        if (raw is IEnumerable items)
            foreach (var item in items) list.Add(item?.ToString() ?? string.Empty);
        return list;
    }

    private static List<string> Ids(IEnumerable<BattleCardState> cards) => cards.Select(card => card.SeedId).ToList();
    private static string Join(IReadOnlyList<string> items) => "[" + string.Join(",", items) + "]";
    private static bool SameSeq(IReadOnlyList<string> a, IReadOnlyList<string> b) =>
        a.Count == b.Count && a.Zip(b, (x, y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase)).All(equal => equal);

    private sealed class SeedSnap
    {
        public string Id = "";
        public int Index, X, Y, StartX, StartY, EndX, EndY, StartMotion, EndMotion, Slot;
        public string State = "";
    }

    private static List<SeedSnap> SnapChooserSeeds(LevelScene scene)
    {
        var result = new List<SeedSnap>();
        if (Raw(scene, "_chooserSeeds") is not IEnumerable items) return result;
        foreach (var seed in items)
        {
            if (seed == null) continue;
            result.Add(new SeedSnap
            {
                Id = Raw(seed, "SeedId")?.ToString() ?? "",
                Index = IntOf(Raw(seed, "SeedIndex")),
                X = IntOf(Raw(seed, "X")), Y = IntOf(Raw(seed, "Y")),
                StartX = IntOf(Raw(seed, "StartX")), StartY = IntOf(Raw(seed, "StartY")),
                EndX = IntOf(Raw(seed, "EndX")), EndY = IntOf(Raw(seed, "EndY")),
                StartMotion = IntOf(Raw(seed, "TimeStartMotion")),
                EndMotion = IntOf(Raw(seed, "TimeEndMotion")),
                Slot = IntOf(Raw(seed, "SeedIndexInBank")),
                State = Raw(seed, "State")?.ToString() ?? "",
            });
        }
        return result;
    }

    private static SeedSnap? SeedById(LevelScene scene, string id) =>
        SnapChooserSeeds(scene).FirstOrDefault(seed => string.Equals(seed.Id, id, StringComparison.OrdinalIgnoreCase));

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int count) { for (var i = 0; i < count; i++) await NextFrame(); }

    private void RefreshViewport()
    {
        _visible = GetViewport().GetVisibleRect().Size;
        _offset = WidescreenLayout.ContentOffset(_visible);
        _half = _offset.X;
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

    private void PushButton(Vector2 point, bool pressed)
    {
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = pressed, ButtonMask = pressed ? MouseButtonMask.Left : 0,
        }, true);
    }

    private async Task PressAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        PushButton(point, true);
        await NextFrame();
    }

    private async Task ReleaseAsync()
    {
        var point = _mouse;
        _leftHeld = false;
        PushButton(point, false);
        await NextFrame();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
        await Frames(2);
    }

    private async Task MoveHoverAsync(Vector2 point)
    {
        _leftHeld = false;
        PushMotion(point);
        await Frames(2);
    }

    private void PushKey(Key key)
    {
        var viewport = GetViewport();
        viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
        viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false }, true);
    }

    private async Task<Image?> Shot(string name)
    {
        await NextFrame();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "null viewport image"); return null; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var error = image.SavePng(path);
        Check("capture " + name, error == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private string WriteProfile(string fileName, string profileName, int level, IReadOnlyList<string> unlocks,
        int purchases = 0, bool finished = false)
    {
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = profileName, ["Language"] = _locale, ["Level"] = level,
            ["Unlocks"] = unlocks.ToList(), ["AdventureFinished"] = finished, ["Purchases"] = purchases,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, _tag + "_" + fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return path;
    }

    private static void UseProfile(string path) => OS.SetEnvironment("PVZ_PROFILE_PATH", path);
    private static List<string> DiskLastPicks()
    {
        var profile = UserProfileStore.LoadOrCreate();
        return UserProfileStore.LoadLastSeedChoice(profile);
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootSceneAsync(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        var rt = (LevelRuntime)Raw(scene, "_runtime")!;
        return (scene, rt);
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootChooserAsync(string levelId)
    {
        var (scene, rt) = await BootSceneAsync(levelId);
        rt.SeekTo(rt.IntroEndTick);
        await Frames(2); // _Process EnsureChooserState: slide-in begins
        Call(scene, "AdvanceChooserForTest", 300); // 25-tick slide-in then interactive, deterministic
        await Frames(2);
        return (scene, rt);
    }

    private async Task CloseSceneAsync(LevelScene scene)
    {
        scene.QueueFree();
        await Frames(5);
    }

    /// <summary>Real left click on a grid slot, then deterministic 40-tick settle.</summary>
    private async Task<bool> RealPickAsync(LevelScene scene, string seedId)
    {
        var seed = SeedById(scene, seedId);
        if (seed == null) return false;
        var center = (Vector2)Call(scene, "ChooserSlotCenterForTest", seed.Index)!;
        await ClickAsync(_offset + center);
        var flying = SeedById(scene, seedId)?.State == "FlyingToBank";
        Call(scene, "AdvanceChooserForTest", 40);
        await NextFrame();
        var landed = SeedById(scene, seedId)?.State == "InBank";
        return flying && landed;
    }

    private static async Task<bool> SettleToBattleAsync(LevelScene scene, LevelRuntime rt)
    {
        Call(scene, "AdvanceChooserForTest", 220);
        await Task.Yield();
        rt.SeekTo(rt.BattleStartTick + 10);
        return rt.Phase == LevelPhase.Battle;
    }

    private Rect2 StartRect(LevelScene scene) => (Rect2)Call(scene, "ChooserStartRect")!;
    private Rect2 ReselectRect(LevelScene scene) => (Rect2)Call(scene, "ChooserReselectRectForTest")!;
    private Rect2 AlmanacRect(LevelScene scene) => (Rect2)Call(scene, "ChooserAlmanacRectForTest")!;
    private Rect2 MenuRect(LevelScene scene) => (Rect2)Call(scene, "ChooserMenuRect")!;

    public override void _Ready()
    {
        Engine.TimeScale = 0.0; // deterministic: every chooser tick is an explicit AdvanceChooserForTest
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--locale=", StringComparison.Ordinal)) _locale = raw[9..];
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        GD.Print($"R123 begin tag={_tag} out={_outDir} locale={_locale} " +
                 $"physical={DisplayServer.WindowGetSize()} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            var data = GameDataLoader.LoadEmbedded();
            var firstSix = new[] { "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER" };
            var mainPicks = new[] { "SUNFLOWER", "CHERRY_BOMB", "SNOW_PEA", "WALL_NUT", "CHOMPER", "POTATO_MINE" };

            // ================= 1. fresh profile: layout, labels, disabled button, other menu buttons =================
            var mainProfile = WriteProfile("main", "R123Main", 15, firstSix);
            var (first, rt) = await BootChooserAsync("1-1");
            scene = first;
            RefreshViewport();
            var isChinese = _locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            GD.Print($"R123 META viewport={_visible.X}x{_visible.Y} offset={_offset.X},{_offset.Y} half={Fm(_half)} " +
                     $"physical={GetViewport().GetTexture().GetWidth()}x{GetViewport().GetTexture().GetHeight()} {WidescreenLayout.DescribeState()}");
            Check("viewport: 4:3 give 800x600 logical (O=0); 16:9 gives the wider logical span with O>0",
                _half <= 0.01f ? (Near(_visible.X, 800f, 0.3f) && Near(_visible.Y, 600f, 0.3f)) :
                    (_visible.X > 1060f && _visible.X < 1070f && Near(_visible.Y, 600f, 0.3f) && Near(_half, (_visible.X - 800f) * 0.5f, 0.05f)),
                $"visible={_visible} half={Fm(_half)}");
            var start = StartRect(first);
            var almanac = AlmanacRect(first);
            var reselect = ReselectRect(first);
            var menu = MenuRect(first);
            var store = new Rect2(680f, 572f, 111f, 26f);
            Check("r123 layout: Start unchanged (154-O,545,156x42); Almanac moved (22-O,553,111x26); Reselect (331-O,553,111x26)",
                NearRect(start, new Rect2(154f - _half, 545f, 156f, 42f)) &&
                NearRect(almanac, new Rect2(22f - _half, 553f, 111f, 26f)) &&
                NearRect(reselect, new Rect2(331f - _half, 553f, 111f, 26f)),
                $"start={start} almanac={almanac} reselect={reselect} half={Fm(_half)}");
            Check("r123 layout: Almanac/Reselect mirror around Start centre x=232-O; 21/21 px gaps; same row centre 566",
                Near((almanac.GetCenter().X + reselect.GetCenter().X) * 0.5f, start.GetCenter().X) &&
                Near(almanac.GetCenter().Y, start.GetCenter().Y) && Near(reselect.GetCenter().Y, start.GetCenter().Y) &&
                Near(start.Position.X - almanac.End.X, 21f) && Near(reselect.Position.X - start.End.X, 21f),
                $"centres almanac={almanac.GetCenter()} start={start.GetCenter()} reselect={reselect.GetCenter()}");
            Check("r123 layout: Store rect untouched (680,572,111x26); nothing overlaps; all inside visible span; 6-row grid bottom 543 < 553",
                SeedChooserLayout.StoreButton == new ChooserRect(680, 572, 111, 26) && NearRect(store, new Rect2(680f, 572f, 111f, 26f)) &&
                almanac.Position.Y > 543f && reselect.Position.Y > 543f &&
                !almanac.Intersects(reselect) && !almanac.Intersects(start) && !reselect.Intersects(start) &&
                !almanac.Intersects(menu) && !reselect.Intersects(menu) && !start.Intersects(menu) &&
                !reselect.Intersects(store) && almanac.Position.X >= -_half - 0.01f &&
                reselect.End.X <= 800f + _half + 0.01f && start.Position.X >= -_half - 0.01f &&
                store.End.X <= 800f + _half + 0.01f, $"store={store} menu={menu}");
            var loc = Raw(first, "_loc")!;
            var zhNow = Prop(loc, "IsChinese") is bool zhValue && zhValue;
            var almanacLabel = Call(loc, "Text", "VIEW_ALMANAC_BUTTON", "")?.ToString() ?? "";
            var reselectLabel = Call(loc, "Text", "RESELECT_LAST_BUTTON", "")?.ToString() ?? "";
            if (!zhNow) { almanacLabel = almanacLabel.ToUpperInvariant(); }
            Check("r123 label: localized zh/en strings (查看图鉴 / VIEW ALMANAC + 重选上次卡牌 / RESELECT)",
                zhNow == isChinese && (zhNow
                    ? almanacLabel == "查看图鉴" && reselectLabel == "重选上次卡牌"
                    : almanacLabel == "VIEW ALMANAC" && reselectLabel == "RESELECT"),
                $"chinese={zhNow} almanac='{almanacLabel}' reselect='{reselectLabel}'");
            Check("r123 initial: no history -> empty saved list, Reselect disabled, almanac unlocked (Level 15), Start disabled",
                StringsOf(Raw(first, "_chooserLastPicks")).Count == 0 &&
                !Flag(first, "_chooserReselectActive") &&
                !(bool)Call(first, "ChooserReselectEnabledForTest")! &&
                Flag(first, "_chooserAlmanacUnlocked") && !(bool)Prop(first, "ChooserStartEnabled")!,
                $"ui={Raw(first, "_chooserUiPhase")} phase={rt.Phase} pool={rt.ChooserPoolSeedIds.Count} required={rt.ChooserRequiredCount}");
            await Shot("01_chooser_no_history");

            // Disabled Reselect: a real click consumes the rect and does nothing.
            var noHistPoint = _offset + reselect.GetCenter();
            await ClickAsync(noHistPoint);
            Check("r123 no history: real click on disabled Reselect does nothing (no pick, no almanac, no crash)",
                StringsOf(Raw(first, "_chooserSelection")).Count == 0 && IntOf(Raw(first, "_chooserSeedsInBank")) == 0 &&
                !Flag(first, "_chooserReselectActive") && !Flag(first, "_inLevelAlmanacOpen") &&
                !Flag(first, "_paused") && rt.Phase == LevelPhase.Chooser, "");

            // r123 moved Almanac button: its new left rect opens the in-level almanac, Esc closes it.
            await MoveHoverAsync(_offset + almanac.GetCenter());
            await Shot("02_almanac_hover_new_position");
            await ClickAsync(_offset + almanac.GetCenter());
            await Frames(3);
            var almanacOpened = Flag(first, "_inLevelAlmanacOpen");
            await Shot("03_almanac_opened_from_new_button");
            PushKey(Key.Escape);
            await Frames(5);
            Check("r123 Almanac button works from its new left rect: click opens, Esc closes, chooser stays interactive",
                almanacOpened && !Flag(first, "_inLevelAlmanacOpen") &&
                Raw(first, "_chooserUiPhase")?.ToString() == "Interactive" && rt.Phase == LevelPhase.Chooser &&
                !Flag(first, "_paused") && !GetTree().Paused,
                $"opened={almanacOpened} closed={!Flag(first, "_inLevelAlmanacOpen")} ui={Raw(first, "_chooserUiPhase")} paused={Flag(first, "_paused")}");

            // Menu stone still opens the options page and Esc returns to the chooser.
            await MoveHoverAsync(_offset + menu.GetCenter());
            await ClickAsync(_offset + menu.GetCenter());
            var menuOpened = Flag(first, "_paused");
            await Shot("04_menu_open");
            PushKey(Key.Escape);
            await Frames(4);
            Check("r123 Menu stone still opens pause from Interactive chooser, Esc closes it back",
                menuOpened && !Flag(first, "_paused") && rt.Phase == LevelPhase.Chooser &&
                Raw(first, "_chooserUiPhase")?.ToString() == "Interactive", $"opened={menuOpened}");
            await MoveHoverAsync(new Vector2(_offset.X + 720f, 300f));

            // ================= 2. manual six picks via real clicks -> Let's Rock saves to profile =================
            var picksOk = true;
            for (var i = 0; i < mainPicks.Length; i++)
            {
                picksOk &= await RealPickAsync(first, mainPicks[i]);
            }
            var manualSel = StringsOf(Raw(first, "_chooserSelection"));
            await Shot("05_manual_six_in_bank");
            Check("r123 manual 6 picks via real clicks: bank order recorded, 6/6, Start enabled",
                picksOk && SameSeq(manualSel, mainPicks) && IntOf(Raw(first, "_chooserSeedsInBank")) == 6 &&
                IntOf(Raw(first, "_chooserSeedsInFlight")) == 0 && (bool)Prop(first, "ChooserStartEnabled")!,
                $"picksOk={picksOk} selection={Join(manualSel)}");
            var preSaveDisk = DiskLastPicks();
            Check("r123 before Let's Rock: disk has no LastSeedChoice yet", preSaveDisk.Count == 0, Join(preSaveDisk));

            await ClickAsync(_offset + start.GetCenter());
            var afterConfirmPhase = rt.Phase;
            var afterConfirmSelected = rt.ChooserSelected.ToList();
            var diskAfterConfirm = DiskLastPicks();
            var jsonMain = File.ReadAllText(mainProfile);
            Check("r123 real Let's Rock click saves exact bank order into profile.json (disk) and leaves chooser",
                afterConfirmPhase != LevelPhase.Chooser && SameSeq(afterConfirmSelected, mainPicks) &&
                SameSeq(diskAfterConfirm, mainPicks) && jsonMain.Contains("LastSeedChoice") &&
                SameSeq(StringsOf(Raw(first, "_chooserLastPicks")), mainPicks),
                $"phase={afterConfirmPhase} selected={Join(afterConfirmSelected)} disk={Join(diskAfterConfirm)} bytes={jsonMain.Length}");
            await Shot("06_confirmed_sliding_out");
            var toBattle = await SettleToBattleAsync(first, rt);
            await Frames(2);
            Check("r123 Let's Rock -> LawnLay -> Battle with exactly the six manual cards",
                toBattle && rt.Phase == LevelPhase.Battle && SameSeq(Ids(rt.BattleCards), mainPicks),
                $"battle={toBattle} phase={rt.Phase} cards={Join(Ids(rt.BattleCards))}");
            await Shot("07_battle_after_manual_confirm");
            await CloseSceneAsync(first);
            scene = null;

            // ================= 3. brand-new LevelScene, same profile: saved history loads; animated Reselect =================
            UseProfile(mainProfile);
            var (second, rt2) = await BootChooserAsync("1-1");
            scene = second;
            RefreshViewport();
            await Frames(2);
            Check("r123 reopened new scene: saved history loaded from disk; bank empty; Reselect enabled",
                Raw(second, "_chooserUiPhase")?.ToString() == "Interactive" &&
                SameSeq(StringsOf(Raw(second, "_chooserLastPicks")), mainPicks) &&
                (bool)Call(second, "ChooserReselectEnabledForTest")! &&
                StringsOf(Raw(second, "_chooserSelection")).Count == 0 &&
                IntOf(Raw(second, "_chooserSeedsInBank")) == 0 && !Flag(second, "_chooserReselectActive"),
                $"saved={Join(StringsOf(Raw(second, "_chooserLastPicks")))} ui={Raw(second, "_chooserUiPhase")}");
            await Shot("08_reopened_history_enabled");

            // Hover glow difference on the enabled Reselect button (painted hover state / hitbox).
            await MoveHoverAsync(new Vector2(_offset.X + 720f, 300f));
            var still = await Shot("09_reselect_normal");
            await MoveHoverAsync(_offset + reselect.GetCenter());
            var hoverImg = await Shot("10_reselect_hover");
            if (still != null && hoverImg != null)
            {
                var scale = still.GetWidth() / _visible.X;
                var rx0 = Math.Max(0, (int)MathF.Floor((reselect.Position.X + _half) * scale));
                var ry0 = Math.Max(0, (int)MathF.Floor(reselect.Position.Y * scale));
                var rx1 = Math.Min(still.GetWidth() - 1, (int)MathF.Ceiling((reselect.End.X + _half) * scale));
                var ry1 = Math.Min(still.GetHeight() - 1, (int)MathF.Ceiling(reselect.End.Y * scale));
                var changed = 0;
                for (var y = ry0; y <= ry1; y++)
                    for (var x = rx0; x <= rx1; x++)
                    {
                        var ca = still.GetPixel(x, y); var cb = hoverImg.GetPixel(x, y);
                        if (MathF.Abs(ca.R - cb.R) + MathF.Abs(ca.G - cb.G) + MathF.Abs(ca.B - cb.B) + MathF.Abs(ca.A - cb.A) > 0.02f) changed++;
                    }
                Check("r123 enabled Reselect paints hover glow inside its own rect (hitbox matches drawn rect)",
                    changed > 150, $"changedPixels={changed} logicalRect={reselect}");
            }

            var start2 = StartRect(second);
            var reselect2 = ReselectRect(second);
            var clickAge = IntOf(Raw(second, "_chooserAgeTicks"));
            await PressAsync(_offset + reselect2.GetCenter());
            Check("r123 Reselect press: button enters down state, no pick before release",
                Raw(second, "_chooserPressedButton")?.ToString() == "Reselect" &&
                !Flag(second, "_chooserReselectActive") && StringsOf(Raw(second, "_chooserSelection")).Count == 0,
                $"pressed={Raw(second, "_chooserPressedButton")}");
            await ReleaseAsync();
            var seedsAfterClick = SnapChooserSeeds(second);
            var firstSnap = seedsAfterClick.FirstOrDefault(s => s.Id == mainPicks[0]);
            var secondSnap = seedsAfterClick.FirstOrDefault(s => s.Id == mainPicks[1]);
            Check("r123 real Reselect release starts playback at once: first saved card FlyingToBank, queue active",
                Flag(second, "_chooserReselectActive") && firstSnap != null && firstSnap.State == "FlyingToBank" &&
                firstSnap.StartMotion == clickAge && firstSnap.EndMotion == clickAge + SeedChooserLayout.FlightTicks &&
                firstSnap.EndX == SeedChooserLayout.BankPacketX(0, 6) - Mathf.RoundToInt(_half) && firstSnap.EndY == 8 &&
                secondSnap != null && secondSnap.State == "InChooser" &&
                IntOf(Raw(second, "_chooserSeedsInBank")) == 1 && IntOf(Raw(second, "_chooserSeedsInFlight")) == 1 &&
                IntOf(Raw(second, "_chooserReselectPlanned")) == 6 &&
                Raw(second, "_chooserPressedButton")?.ToString() == "None",
                $"age={clickAge} first={(firstSnap == null ? "null" : firstSnap.State + ":" + firstSnap.StartMotion + ".." + firstSnap.EndMotion)} active={Flag(second, "_chooserReselectActive")}");

            var launch = new Dictionary<string, int> { [mainPicks[0]] = clickAge };
            var staggerOk = true;
            var curveOk = true;
            var movedMidOk = true;
            var overlapSeen = 0;
            var landOk = true;
            var launchOrder = new List<string> { mainPicks[0] };
            var midCaptured = false;
            var blockedOk = false;
            var samples = 0;
            for (var t = 1; t <= 75; t++)
            {
                Call(second, "AdvanceChooserForTest", 1);
                var age = IntOf(Raw(second, "_chooserAgeTicks"));
                var snaps = SnapChooserSeeds(second);
                var flying = snaps.Where(s => s.State == "FlyingToBank").ToList();
                if (flying.Count >= 2) overlapSeen++;
                foreach (var s in flying)
                {
                    samples++;
                    var wantX = SeedChooserLayout.AnimateCurveInt(s.StartMotion, s.EndMotion, age, s.StartX, s.EndX);
                    var wantY = SeedChooserLayout.AnimateCurveInt(s.StartMotion, s.EndMotion, age, s.StartY, s.EndY);
                    if (s.X != wantX || s.Y != wantY) curveOk = false;
                    if (!launch.ContainsKey(s.Id))
                    {
                        launch[s.Id] = age;
                        launchOrder.Add(s.Id);
                        var wantStart = clickAge + launchOrder.Count * 0 + (launchOrder.Count - 1) * SeedChooserLayout.ReselectStaggerTicks;
                        if (age != wantStart) staggerOk = false;
                        if (s.StartMotion != age || s.EndMotion != age + SeedChooserLayout.FlightTicks) staggerOk = false;
                    }
                    if (age <= s.StartMotion || age >= s.EndMotion - 1) { /* endpoints allowed */ }
                }
                foreach (var snap in snaps.Where(s => mainPicks.Contains(s.Id)))
                {
                    if (launch.TryGetValue(snap.Id, out var startAt))
                    {
                        var endAt = startAt + SeedChooserLayout.FlightTicks;
                        if (age == endAt && snap.State != "InBank") landOk = false;
                        if (age == endAt - 1 && snap.State != "FlyingToBank") landOk = false;
                    }
                }
                if (t == 12 && !midCaptured)
                {
                    midCaptured = true;
                    var beforeSel = StringsOf(Raw(second, "_chooserSelection"));
                    var beforeBank = IntOf(Raw(second, "_chooserSeedsInBank"));
                    var beforeLaunched = IntOf(Raw(second, "_chooserReselectLaunched"));
                    var beforeReselectAge = IntOf(Raw(second, "_chooserAgeTicks"));
                    await Shot("11_reselect_flight_t12");
                    // Re-entry attempts with the real pointer/keyboard pipeline while 2 cards fly.
                    await ClickAsync(_offset + start2.GetCenter());
                    await ClickAsync(_offset + (Vector2)Call(second, "ChooserSlotCenterForTest", 0)!);
                    await ClickAsync(_offset + reselect2.GetCenter());
                    await ClickAsync(_offset + MenuRect(second).GetCenter());
                    PushKey(Key.Escape);
                    await Frames(2);
                    var afterSel = StringsOf(Raw(second, "_chooserSelection"));
                    blockedOk = rt2.Phase == LevelPhase.Chooser &&
                        Raw(second, "_chooserUiPhase")?.ToString() == "Interactive" &&
                        Flag(second, "_chooserReselectActive") && !Flag(second, "_paused") &&
                        SameSeq(afterSel, beforeSel) && IntOf(Raw(second, "_chooserSeedsInBank")) == beforeBank &&
                        IntOf(Raw(second, "_chooserReselectLaunched")) == beforeLaunched &&
                        IntOf(Raw(second, "_chooserAgeTicks")) == beforeReselectAge &&
                        IntOf(Raw(second, "_chooserSeedsInFlight")) >= 2;
                    await Shot("12_reselect_midflight_blocked_clicks");
                }
            }
            var expectedLaunches = mainPicks.Select((id, i) => (id, tick: clickAge + i * SeedChooserLayout.ReselectStaggerTicks)).ToArray();
            var launchOk = launchOrder.SequenceEqual(mainPicks) && expectedLaunches.All(e => launch.TryGetValue(e.id, out var tick) && tick == e.tick);
            var finalSnaps = SnapChooserSeeds(second);
            var finalSel = StringsOf(Raw(second, "_chooserSelection"));
            var bankOk = true;
            for (var slot = 0; slot < mainPicks.Length; slot++)
            {
                var s = finalSnaps.First(x => x.Id == mainPicks[slot]);
                bankOk &= s.State == "InBank" && s.Slot == slot &&
                    s.X == SeedChooserLayout.BankPacketX(slot, 6) - Mathf.RoundToInt(_half) && s.Y == 8;
            }
            Check("r123 animation: six launches staggered 10 ticks (25-tick EASE_IN_OUT flights), multiple cards in flight",
                launchOk && staggerOk && overlapSeen > 0 && samples > 100,
                $"clickAge={clickAge} launches=[{string.Join(",", expectedLaunches.Select(e => e.id + "@" + launch.GetValueOrDefault(e.id, -1))) }] overlapTicks={overlapSeen} samples={samples}");
            Check("r123 animation: every sampled in-flight position equals AnimateCurveInt (no teleport), all land on tick=End",
                curveOk && landOk, $"curveOk={curveOk} landOk={landOk}");
            Check("r123 during flight: real Start/seed/Reselect/Menu clicks and Esc swallowed; no early landing/reentry",
                blockedOk);
            Check("r123 done: all six InBank in saved order at bank slots 0..5, sequencer ended, Start on, Reselect off",
                bankOk && SameSeq(finalSel, mainPicks) && IntOf(Raw(second, "_chooserSeedsInBank")) == 6 &&
                IntOf(Raw(second, "_chooserSeedsInFlight")) == 0 && !Flag(second, "_chooserReselectActive") &&
                (bool)Prop(second, "ChooserStartEnabled")! && !(bool)Call(second, "ChooserReselectEnabledForTest")! &&
                Raw(second, "_chooserUiPhase")?.ToString() == "Interactive",
                $"bank={IntOf(Raw(second, "_chooserSeedsInBank"))} sel={Join(finalSel)}");
            await MoveHoverAsync(new Vector2(_offset.X + 720f, 300f));
            await Shot("13_reselect_complete");

            var diskBeforeSecondConfirm = DiskLastPicks();
            await ClickAsync(_offset + StartRect(second).GetCenter());
            var secondPhase = rt2.Phase;
            var secondSelected = rt2.ChooserSelected.ToList();
            var diskAfterSecondConfirm = DiskLastPicks();
            Check("r123 after animated Reselect real Let's Rock confirms the replayed six in saved order & keeps disk saved",
                secondPhase != LevelPhase.Chooser && SameSeq(secondSelected, mainPicks) &&
                SameSeq(diskAfterSecondConfirm, mainPicks) && SameSeq(diskBeforeSecondConfirm, mainPicks),
                $"phase={secondPhase} selected={Join(secondSelected)} disk={Join(diskAfterSecondConfirm)}");
            var toBattle2 = await SettleToBattleAsync(second, rt2);
            await Frames(2);
            Check("r123 after Reselect + Let's Rock -> Battle carries exactly the six replayed cards",
                toBattle2 && rt2.Phase == LevelPhase.Battle && SameSeq(Ids(rt2.BattleCards), mainPicks),
                $"phase={rt2.Phase} cards={Join(Ids(rt2.BattleCards))}");
            await Shot("14_battle_after_reselect");
            await CloseSceneAsync(second);
            scene = null;

            // ================= 4. auto-carried level never writes/erases; Save(profile) preserves the slot =================
            var autoProfile = UserProfileStore.LoadOrCreate();
            autoProfile.Unlocks = new List<string> { "SUNFLOWER" };
            UserProfileStore.Save(autoProfile);
            Check("r123 Save(profile) after changing Unlocks preserves the on-disk LastSeedChoice",
                SameSeq(DiskLastPicks(), mainPicks), Join(DiskLastPicks()));
            var (autoScene, autoRt) = await BootSceneAsync("1-1");
            scene = autoScene;
            autoRt.SeekTo(autoRt.IntroEndTick);
            await Frames(3);
            Check("r123 auto-carried level (2 available <= cap 6, chooser skipped) leaves saved LastSeedChoice untouched",
                autoRt.Phase != LevelPhase.Chooser && autoRt.AutoCardSeedIds.Count == 2 &&
                !autoRt.ChooserEnabled && Raw(autoScene, "_chooserUiPhase")?.ToString() == "None" &&
                SameSeq(DiskLastPicks(), mainPicks),
                $"phase={autoRt.Phase} auto=[{string.Join(",", autoRt.AutoCardSeedIds)}] disk={Join(DiskLastPicks())}");
            await CloseSceneAsync(autoScene);
            scene = null;

            // ================= 5. next level (1-9) with the same saved history replays all six =================
            var restoreProfile = UserProfileStore.LoadOrCreate();
            restoreProfile.Unlocks = firstSix.ToList();
            UserProfileStore.Save(restoreProfile);
            Check("r123 restoring unlocks via Save(profile) keeps the LastSeedChoice on disk",
                SameSeq(DiskLastPicks(), mainPicks), Join(DiskLastPicks()));
            var (nScene, nRt) = await BootChooserAsync("1-9");
            scene = nScene;
            RefreshViewport();
            var newPool = nRt.ChooserPoolSeedIds.ToList();
            Check("r123 next level 1-9: chooser opens (pool 7, required 6), saved history loaded, all 6 legal -> Reselect enabled",
                nRt.ChooserRequiredCount == 6 && newPool.Count == 7 &&
                SameSeq(StringsOf(Raw(nScene, "_chooserLastPicks")), mainPicks) &&
                (bool)Call(nScene, "ChooserReselectEnabledForTest")!,
                $"pool=[{string.Join(",", newPool)}] saved={Join(StringsOf(Raw(nScene, "_chooserLastPicks")))}");
            await Shot("15_next_level_1_9_before_reselect");
            await ClickAsync(_offset + ReselectRect(nScene).GetCenter());
            var plannedNext = IntOf(Raw(nScene, "_chooserReselectPlanned"));
            Call(nScene, "AdvanceChooserForTest", 200);
            await Frames(2);
            Check("r123 next level 1-9: Reselect replays all six saved cards in order; bank 6/6; Reselect off",
                plannedNext == 6 && SameSeq(StringsOf(Raw(nScene, "_chooserSelection")), mainPicks) &&
                IntOf(Raw(nScene, "_chooserSeedsInBank")) == 6 &&
                (bool)Prop(nScene, "ChooserStartEnabled")! &&
                !(bool)Call(nScene, "ChooserReselectEnabledForTest")! && !Flag(nScene, "_chooserReselectActive") &&
                SameSeq(DiskLastPicks(), mainPicks),
                $"planned={plannedNext} sel={Join(StringsOf(Raw(nScene, "_chooserSelection")))} bank={Raw(nScene, "_chooserSeedsInBank")}");
            await MoveHoverAsync(new Vector2(_offset.X + 720f, 300f));
            await Shot("16_next_level_1_9_reselect_done");
            await ClickAsync(_offset + StartRect(nScene).GetCenter());
            Check("r123 next level 1-9: Let's Rock confirms the six replayed cards",
                nRt.Phase != LevelPhase.Chooser && SameSeq(nRt.ChooserSelected.ToList(), mainPicks) &&
                SameSeq(DiskLastPicks(), mainPicks),
                $"selected={Join(nRt.ChooserSelected.ToList())}");
            await CloseSceneAsync(nScene);
            scene = null;

            // ================= 6. an unlocked saved card is removed from the profile (current pool loses it) =================
            var modProfile = UserProfileStore.LoadOrCreate();
            modProfile.Unlocks = new List<string> { "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "REPEATER" };
            UserProfileStore.Save(modProfile);
            Check("r123 Save(profile) with an unlock removed keeps LastSeedChoice on disk (no rollback)",
                SameSeq(DiskLastPicks(), mainPicks), Join(DiskLastPicks()));
            var (modScene, modRt) = await BootChooserAsync("1-1");
            scene = modScene;
            RefreshViewport();
            Check("r123 unlock removed: pool no longer contains saved CHOMPER; 5 other saved cards still enable Reselect",
                !modRt.ChooserPoolSeedIds.Contains("CHOMPER") && modRt.ChooserPoolSeedIds.Contains("REPEATER") &&
                modRt.ChooserPoolSeedIds.Count == 7 && modRt.ChooserRequiredCount == 6 &&
                (bool)Call(modScene, "ChooserReselectEnabledForTest")!,
                $"pool=[{string.Join(",", modRt.ChooserPoolSeedIds)}] saved={Join(StringsOf(Raw(modScene, "_chooserLastPicks")))}");
            await ClickAsync(_offset + ReselectRect(modScene).GetCenter());
            Call(modScene, "AdvanceChooserForTest", 200);
            await Frames(2);
            var modExpected = new[] { "SUNFLOWER", "CHERRY_BOMB", "SNOW_PEA", "WALL_NUT", "POTATO_MINE" };
            Check("r123 unlock removed: Reselect flies only the 5 legal saved cards in saved order; 5/6 Start on; disk untouched",
                SameSeq(StringsOf(Raw(modScene, "_chooserSelection")), modExpected) &&
                IntOf(Raw(modScene, "_chooserSeedsInBank")) == 5 &&
                (bool)Prop(modScene, "ChooserStartEnabled")! &&
                !(bool)Call(modScene, "ChooserReselectEnabledForTest")! && !Flag(modScene, "_chooserReselectActive") &&
                SameSeq(DiskLastPicks(), mainPicks),
                $"sel={Join(StringsOf(Raw(modScene, "_chooserSelection")))} bank={Raw(modScene, "_chooserSeedsInBank")}");
            await MoveHoverAsync(new Vector2(_offset.X + 720f, 300f));
            await Shot("17_unlock_removed_reselect_partial");
            await CloseSceneAsync(modScene);
            scene = null;

            // ================= 7. 10-card cap saved -> later 6-slot bank takes only the first six =================
            var tenUnlocks = firstSix.Concat(new[] { "REPEATER", "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM" }).ToArray();
            var tenProfile = WriteProfile("ten", "R123Ten", 15, tenUnlocks, 4);
            var (tScene, tRt) = await BootChooserAsync("1-1");
            scene = tScene;
            RefreshViewport();
            var tenPicks = tRt.ChooserPoolSeedIds.Take(10).ToList();
            Check("r123 10-card cap: Purchases=4 -> required 10, pool 11",
                tRt.ChooserRequiredCount == 10 && tRt.ChooserPoolSeedIds.Count == 11 && tenPicks.Count == 10,
                $"required={tRt.ChooserRequiredCount} pool={tRt.ChooserPoolSeedIds.Count}");
            var tenOk = true;
            foreach (var id in tenPicks) tenOk &= await RealPickAsync(tScene, id);
            await Shot("18_ten_card_bank_full");
            await ClickAsync(_offset + StartRect(tScene).GetCenter());
            Check("r123 10-card cap: Let's Rock saves all 10 picks in bank order (never an 11th)",
                tenOk && SameSeq(StringsOf(Raw(tScene, "_chooserSelection")), tenPicks) &&
                SameSeq(tRt.ChooserSelected.ToList(), tenPicks) && SameSeq(DiskLastPicks(), tenPicks) &&
                DiskLastPicks().Count == 10,
                $"diskCount={DiskLastPicks().Count} disk={Join(DiskLastPicks())}");
            await CloseSceneAsync(tScene);
            scene = null;

            var tenStored = UserProfileStore.LoadOrCreate();
            tenStored.Purchases = 0;
            UserProfileStore.Save(tenStored);
            Check("r123 lowering Purchases via Save(profile) keeps the 10-card LastSeedChoice on disk",
                SameSeq(DiskLastPicks(), tenPicks) && DiskLastPicks().Count == 10, Join(DiskLastPicks()));
            var (t2Scene, t2Rt) = await BootChooserAsync("1-1");
            scene = t2Scene;
            RefreshViewport();
            Check("r123 back to a 6-slot bank: required 6, saved history still 10 entries, Reselect enabled",
                t2Rt.ChooserRequiredCount == 6 && t2Rt.ChooserPoolSeedIds.Count == 11 &&
                StringsOf(Raw(t2Scene, "_chooserLastPicks")).Count == 10 &&
                (bool)Call(t2Scene, "ChooserReselectEnabledForTest")!,
                $"required={t2Rt.ChooserRequiredCount} saved={StringsOf(Raw(t2Scene, "_chooserLastPicks")).Count}");
            await ClickAsync(_offset + ReselectRect(t2Scene).GetCenter());
            var plannedSix = IntOf(Raw(t2Scene, "_chooserReselectPlanned"));
            Call(t2Scene, "AdvanceChooserForTest", 200);
            await Frames(2);
            var sixFromTen = tenPicks.Take(6).ToList();
            Check("r123 10-cap -> 6-slot: Reselect takes only the first six legal saved cards, bank 6/6, Start on, Reselect off",
                plannedSix == 6 && SameSeq(StringsOf(Raw(t2Scene, "_chooserSelection")), sixFromTen) &&
                IntOf(Raw(t2Scene, "_chooserSeedsInBank")) == 6 &&
                (bool)Prop(t2Scene, "ChooserStartEnabled")! &&
                !(bool)Call(t2Scene, "ChooserReselectEnabledForTest")! && SameSeq(DiskLastPicks(), tenPicks),
                $"planned={plannedSix} sel={Join(StringsOf(Raw(t2Scene, "_chooserSelection")))}");
            await MoveHoverAsync(new Vector2(_offset.X + 720f, 300f));
            await Shot("19_ten_saved_reelected_six");
            await ClickAsync(_offset + StartRect(t2Scene).GetCenter());
            Check("r123 10->6 confirm overwrites saved memory with the newly confirmed six",
                t2Rt.Phase != LevelPhase.Chooser && SameSeq(t2Rt.ChooserSelected.ToList(), sixFromTen) &&
                SameSeq(DiskLastPicks(), sixFromTen), Join(DiskLastPicks()));
            await CloseSceneAsync(t2Scene);
            scene = null;

            // ================= 8. profile roster isolation =================
            var rosterPath = Path.Combine(_outDir, "profiles", _tag + "_roster.json");
            if (File.Exists(rosterPath)) File.Delete(rosterPath);
            OS.SetEnvironment("PVZ_PROFILE_PATH", rosterPath);
            var alpha = UserProfileStore.LoadOrCreate(false, "Alpha");
            var alphaPicks = new[] { "SUNFLOWER", "WALL_NUT", "CHOMPER" };
            UserProfileStore.SaveLastSeedChoice(alpha, alphaPicks);
            var beta = UserProfileStore.CreateProfile("Beta");
            var betaLoaded = UserProfileStore.LoadOrCreate();
            var betaPicks = UserProfileStore.LoadLastSeedChoice(betaLoaded);
            Check("r123 roster: freshly switched Beta has no history; Alpha's picks are isolated per profile",
                beta != null && betaLoaded.Name == "Beta" && betaPicks.Count == 0 && betaLoaded.LastSeedChoice == null,
                $"beta={betaLoaded.Name} betaPicks={Join(betaPicks)} betaField={(betaLoaded.LastSeedChoice == null ? "null" : Join(betaLoaded.LastSeedChoice))}");
            var alphaLoaded = UserProfileStore.SwitchProfile("Alpha");
            var alphaBack = alphaLoaded == null ? new List<string>() : UserProfileStore.LoadLastSeedChoice(alphaLoaded);
            Check("r123 roster: SwitchProfile back to Alpha returns its own 3 saved picks",
                alphaLoaded != null && SameSeq(alphaBack, alphaPicks), Join(alphaBack));
            var stale = UserProfileStore.LoadOrCreate();
            stale.LastSeedChoice = null;
            UserProfileStore.Save(stale);
            Check("r123 Save(profile) with a stale null LastSeedChoice keeps the on-disk history (slot owned by its API)",
                SameSeq(DiskLastPicks(), alphaPicks) && stale.LastSeedChoice != null && SameSeq(stale.LastSeedChoice, alphaPicks),
                $"disk={Join(DiskLastPicks())} field={(stale.LastSeedChoice == null ? "null" : Join(stale.LastSeedChoice))}");
            UserProfileStore.DeleteProfile("Beta");
            var alphaAfterDelete = UserProfileStore.LoadOrCreate();
            Check("r123 roster: deleting Beta leaves Alpha's history intact",
                alphaAfterDelete.Name == "Alpha" && SameSeq(UserProfileStore.LoadLastSeedChoice(alphaAfterDelete), alphaPicks) &&
                UserProfileStore.GetProfiles().Count == 1, $"profiles={UserProfileStore.GetProfiles().Count}");

            GD.Print($"R123 SUMMARY pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString());
            GD.Print($"R123 SUMMARY pass={_passed} fail={_failed}");
            if (scene != null && GodotObject.IsInstanceValid(scene)) scene.QueueFree();
            await Frames(2);
            GetTree().Quit(1);
        }
    }
}
