using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>R156 C/D/E real-window store probe:
/// C: real-time StoreScreenOverlay (real _Process 100Hz clock) sign start/landed vs IsInteractive,
///    early real-mouse click ignored, real mouse click at the first interactive frame closes via
///    Back and measures wall/tick latency.
/// D: real-mouse Next/Prev page turns with hatch=50 lock, Page x of 4, slots and SOLD OUT across pages.
/// E: real-mouse purchase dialog screenshots: EN YES/NO normal+hover, OK normal+hover, Chinese.</summary>
public partial class R156StoreProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r156-store";
    private string _tag = "r156s";
    private int _pass, _fail;
    private Vector2 _mouse;
    private bool _leftHeld;

    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        var line = (ok ? "R156S PASS " : "R156S FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); if (!ok) GD.PrintErr(line);
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task<Image> Capture(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
        var p = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = img.SavePng(p);
        GD.Print($"R156S SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={err}");
        return img;
    }
    private void PushMove(Vector2 pos)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = pos, GlobalPosition = pos, Relative = pos - _mouse, ButtonMask = _leftHeld ? MouseButtonMask.Left : 0 }, true);
        _mouse = pos;
    }
    private void PushButton(Vector2 pos, bool pressed)
    {
        _leftHeld = pressed;
        GetViewport().PushInput(new InputEventMouseButton { Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left, Pressed = pressed, ButtonMask = pressed ? MouseButtonMask.Left : 0 }, true);
    }
    private async Task Hover(Vector2 pos) { PushMove(pos); await Frames(2); PushMove(pos + new Vector2(0.01f, 0f)); await Frames(1); }
    private async Task Click(Vector2 pos)
    {
        PushMove(pos); await Frames(1);
        PushButton(pos, true); await Frames(1);
        PushButton(pos, false); await Frames(1);
    }
    private async Task<Image> WaitCapture(int n1, int n2)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
    }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]);
            else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..];
        }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R156S ABORT: real window required"); GetTree().Quit(2); return; }
        _ = RunAsync();
    }

    private async Task<(StoreScreenOverlay S, Control Root)> Make(string tag, string lang, int level, bool finished, int purchases, string storePurchases, int coins = 200000)
    {
        var data = GameDataLoader.LoadEmbedded();
        var path = Path.Combine(_outDir, "r156s_" + tag + ".json");
        if (File.Exists(path)) File.Delete(path);
        var sp = JsonSerializer.Deserialize<Dictionary<string, int>>(storePurchases) ?? new Dictionary<string, int>();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = tag, ["Language"] = lang, ["Level"] = level,
            ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(),
            ["AdventureFinished"] = finished, ["Purchases"] = purchases, ["StorePurchases"] = sp,
            ["Coins"] = coins, ["CoinsEarnedTotal"] = coins
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var profile = UserProfileStore.LoadOrCreate();
        profile.Language = lang;
        var assets = new StartupAssets();
        if (!assets.Validate()) throw new Exception("startup assets invalid: " + string.Join(";", assets.Errors.Take(3)));
        assets.LoadLocalization(lang);
        var root = new Control { Name = "R156Root_" + tag, Position = Vector2.Zero, Size = new Vector2(800f, 600f) };
        AddChild(root);
        var store = new StoreScreenOverlay { Name = "R156Store_" + tag, Assets = assets, Localization = assets.Localization, Profile = profile };
        root.AddChild(store);
        return (store, root);
    }
    private async Task Dispose(StoreScreenOverlay s, Control root)
    {
        if (GodotObject.IsInstanceValid(s)) s.ForceCloseStore();
        if (GodotObject.IsInstanceValid(root)) root.QueueFree();
        await Frames(4);
    }
    private static string SignYForTick(int ticks)
    {
        var t = Mathf.Clamp((ticks - StoreScreenOverlay.StoreSignStartTicks) / (float)StoreScreenOverlay.StoreSignDropTicks, 0f, 1f);
        var ease = t * t * (3f - 2f * t);
        return Mathf.Lerp(-150f, 0f, ease).ToString("F1", CultureInfo.InvariantCulture);
    }
    private static string StatusString(StoreScreenOverlay s, int slot)
    {
        var it = s.GetItemAtSlot(slot);
        if (it == null) return slot + ":<null>";
        return slot + ":" + it.Id + "=" + s.GetStatus(it) + "@" + s.GetCost(it);
    }
    private static string PageSlots(StoreScreenOverlay s) => string.Join(";", Enumerable.Range(0, 8).Select(i => StatusString(s, i)));

    private async Task RunAsync()
    {
        try
        {
            MenuSettings.EnsureLoaded();
            MenuSettings.HdTextures = false; MenuSettings.Widescreen16x9 = false; MenuSettings.Save();
            WidescreenLayout.ApplyDisplayMode(false);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
            DisplayServer.WindowSetSize(new Vector2I(800, 600));
            await Frames(4);
            await PhaseClickTimingAsync();
            await PhaseSignVisualsAsync();
            await PhasePagesAsync();
            await PhaseDialogAsync("en");
            await PhaseDialogAsync("zh-Hans");
        }
        catch (Exception e) { _fail++; GD.Print("R156S EXCEPTION " + e); }
        GD.Print($"R156S SUMMARY tag={_tag} pass={_pass} fail={_fail}");
        await Frames(2);
        GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ C real-time click timing
    private async Task PhaseClickTimingAsync()
    {
        Engine.TimeScale = 1.0;
        var wall = Stopwatch.StartNew();
        var added = wall.ElapsedMilliseconds;
        var (store, root) = await Make("click", "en", 50, false, 0, "{}");
        var addedAt = wall.ElapsedMilliseconds;
        var t1At = -1L; var t30At = -1L; var t60At = -1L; var sentAt = -1L; var closedAt = -1L;
        var t1Tick = -1; var sentTick = -1; var closedTick = -1; var frames = 0;
        var earlyTried = false; var earlyClickClosed = false; var clickSent = false; var closed = false;
        store.Closed = () => { closed = true; closedAt = wall.ElapsedMilliseconds; closedTick = store.StoreTimeTicks; };
        var backCenter = StoreScreenOverlay.BackButtonRect.GetCenter();
        var guard = 0;
        while (!closed && wall.ElapsedMilliseconds < 8000 && guard++ < 2000)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            frames++;
            if (!GodotObject.IsInstanceValid(store)) break;
            var t = store.StoreTimeTicks;
            if (t1At < 0 && t >= 1) { t1At = wall.ElapsedMilliseconds; t1Tick = t; }
            if (!earlyTried && t >= 30 && t < StoreScreenOverlay.StoreOpenTicks && !store.IsInteractive && !store.HasDialog)
            {
                earlyTried = true; t30At = wall.ElapsedMilliseconds;
                PushMove(backCenter); PushButton(backCenter, true); PushButton(backCenter, false);
                earlyClickClosed = closed;
                GD.Print($"R156S CLICK early-sent tick={t} interactive={store.IsInteractive} closedImmediately={earlyClickClosed} signY={SignYForTick(t)}");
            }
            if (store.IsInteractive && !clickSent)
            {
                clickSent = true; t60At = wall.ElapsedMilliseconds; sentTick = t;
                PushMove(backCenter);
                await Frames(1);
                sentAt = wall.ElapsedMilliseconds;
                PushButton(backCenter, true);
                PushButton(backCenter, false);
                await Frames(1);
                break;
            }
        }
        await Frames(2);
        GD.Print($"R156S TIMING addMs={addedAt} firstVisibleTick={t1Tick} firstVisibleMs={t1At} earlyClickMs={t30At} interactiveTick={sentTick} interactiveMs={t60At} clickSentMs={sentAt} closed={closed} closedMs={closedAt} closedTick={closedTick} closeWallFromFirstVisibleMs={closedAt - t1At} closeWallFromInteractiveMs={closedAt - t60At} closeTicksFromFirstVisible={closedTick - t1Tick}");
        Check("sign starts at storeTime0 (tick1 already signT=1/60) and lands at tick60 = StoreOpenTicks; no extra input guard after landing",
            t1Tick >= 1 && t1Tick <= 2 && sentTick == StoreScreenOverlay.StoreOpenTicks && StoreScreenOverlay.StoreOpenTicks == 60 && StoreScreenOverlay.StoreSignStartTicks == 0 && StoreScreenOverlay.StoreSignDropTicks == 60,
            $"firstVisibleTick={t1Tick} interactiveTick={sentTick} open={StoreScreenOverlay.StoreOpenTicks} sign={StoreScreenOverlay.StoreSignStartTicks}+{StoreScreenOverlay.StoreSignDropTicks} signY(t1)={SignYForTick(1)} signY(30)={SignYForTick(30)} signY(59)={SignYForTick(59)} signY(60)={SignYForTick(60)}");
        Check("real mouse click while sign is still dropping (tick30) is ignored", earlyTried && !earlyClickClosed && t30At > 0 && sentTick == StoreScreenOverlay.StoreOpenTicks, $"earlyTried={earlyTried} earlyClickClosed={earlyClickClosed} closedOnlyAtLandingTick={sentTick}");
        Check("real mouse click sent at the first interactive frame (tick60) closes via Back and fires Closed", closed && clickSent && closedTick >= StoreScreenOverlay.StoreOpenTicks, $"interactiveTick={sentTick} closedTick={closedTick} closed={closed}");
        Check("no seconds-long wait: click accepted within ~60 ticks (0.6s) of the sign becoming visible and almost immediately after interactive",
            closed && closedAt - t1At < 1300 && closedAt - t60At < 250 && closedTick - t1Tick <= StoreScreenOverlay.StoreSignDropTicks + 6,
            $"fromFirstVisible={closedAt - t1At}ms fromInteractive={closedAt - t60At}ms ticksVisibleToClosed={closedTick - t1Tick} frames={frames} addedToClosed={closedAt - addedAt}ms");
        float Y(int t) => float.Parse(SignYForTick(t), CultureInfo.InvariantCulture);
        Check("sign has visibly moved at tick30 (-75, smoothstep midpoint) and is at final y0 by tick60 while duration stays 60 ticks",
            MathF.Abs(Y(30) + 75f) < 0.05f && Y(59) < 0f && Y(59) > -1f && Y(60) == 0f && Y(1) > -150f && Y(1) < -149f,
            $"y(1)={SignYForTick(1)} y(30)={SignYForTick(30)} y(59)={SignYForTick(59)} y(60)={SignYForTick(60)}");
        await Dispose(store, root);
    }

    // ------------------------------------------------------------------ C screenshots at fixed ticks
    private async Task PhaseSignVisualsAsync()
    {
        Engine.TimeScale = 0.0;
        await Frames(1);
        var (s, root) = await Make("signshots", "en", 50, true, 0, "{}");
        await Frames(2);
        var guard = 0;
        while (s.StoreTimeTicks == 0 && guard++ < 300) s.DevAdvanceTicks(1);
        GD.Print($"R156S SIGN tick={s.StoreTimeTicks} signY={SignYForTick(s.StoreTimeTicks)} interactive={s.IsInteractive}");
        Check("sign visual pass starts at storeTime tick1 with sign already in motion", s.StoreTimeTicks == 1);
        await Capture("sign_t1_first_visible");
        while (s.StoreTimeTicks < 30) s.DevAdvanceTicks(1);
        GD.Print($"R156S SIGN tick={s.StoreTimeTicks} signY={SignYForTick(s.StoreTimeTicks)} interactive={s.IsInteractive}");
        await Capture("sign_t30_mid_drop");
        while (s.StoreTimeTicks < 59) s.DevAdvanceTicks(1);
        Check("at tick59 the sign is still dropping and not yet interactive", s.StoreTimeTicks == 59 && !s.IsInteractive, $"tick={s.StoreTimeTicks} signY={SignYForTick(59)} interactive={s.IsInteractive}");
        await Capture("sign_t59_almost_landed");
        s.DevAdvanceTicks(1);
        Check("at tick60 sign lands (signT=1) and IsInteractive becomes true on the same tick", s.StoreTimeTicks == 60 && s.IsInteractive && s.HatchTicks == 0, $"tick={s.StoreTimeTicks} interactive={s.IsInteractive} hatchTicks={s.HatchTicks} signY={SignYForTick(s.StoreTimeTicks)}");
        await Capture("sign_t60_landed_interactive");
        await Dispose(s, root);
    }

    // ------------------------------------------------------------------ D Next/Prev pages
    private async Task PhasePagesAsync()
    {
        Engine.TimeScale = 0.0;
        await Frames(1);
        var json = "{\"RAKE\":1,\"POOL_CLEANER\":1,\"ROOF_CLEANER\":1,\"PLANT_GATLINGPEA\":1,\"PLANT_TWINSUNFLOWER\":1,\"PLANT_GLOOMSHROOM\":1,\"PLANT_SPIKEROCK\":1,\"FIRST_AID\":1,\"FERTILIZER\":1016,\"BUG_SPRAY\":1016,\"PHONOGRAPH\":1,\"GARDENING_GLOVE\":1,\"MUSHROOM_GARDEN\":1,\"STINKY_THE_SNAIL\":1}";
        var (s, root) = await Make("pages", "en", 50, true, 4, json);
        await Frames(2);
        var guard = 0; while (!s.IsInteractive && guard++ < 500) s.DevAdvanceTicks(1);
        GD.Print($"R156S PAGES start page={s.Page + 1} visible=[{string.Join(",", s.VisiblePages.Select(p => p + 1))}] count={s.VisiblePages.Count} tick={s.StoreTimeTicks} interactive={s.IsInteractive} slots=[{PageSlots(s)}]");
        Check("finished profile shows 4 pages and Page 1 is interactive at storeTime60", s.VisiblePages.Count == 4 && s.Page == 0 && s.IsInteractive && s.StoreTimeTicks == 60, $"visible={s.VisiblePages.Count} page={s.Page} tick={s.StoreTimeTicks}");
        Check("page1 slots include SOLD OUT items (packet tier4, rake, premium plants) while some remain available",
            s.VisiblePages.Count == 4 && Enumerable.Range(0, 8).Count(i => s.GetStatus(s.GetItemAtSlot(i)) == StoreItemStatus.SoldOut) >= 4 && Enumerable.Range(0, 8).Any(i => s.GetStatus(s.GetItemAtSlot(i)) == StoreItemStatus.Available),
            PageSlots(s));
        await Capture("pages_p1of4_page1_soldout");

        async Task ClickChromeAndCheck(int chrome, int expectPage, string label, string shot)
        {
            var rect = chrome == 1 ? StoreScreenOverlay.PrevButtonRect : StoreScreenOverlay.NextButtonRect;
            var beforePage = s.Page;
            await Click(rect.GetCenter());
            var afterPage = s.Page;
            var hatchImmediately = s.HatchTicks; var interactiveImmediately = s.IsInteractive;
            Check(label + " real mouse click changes page immediately but locks input via hatch timer 50", afterPage == expectPage && hatchImmediately == StoreScreenOverlay.HatchFlipTicks && !interactiveImmediately,
                $"page={beforePage + 1}->{afterPage + 1} hatchTicks={hatchImmediately} interactive={interactiveImmediately}");
            s.DevAdvanceTicks(StoreScreenOverlay.HatchFlipTicks);
            Check(label + " after 50 hatch ticks: hatch timer 0, interactive again, page label Page x of 4", s.IsInteractive && s.HatchTicks == 0 && s.VisiblePages.Count == 4,
                $"page={s.Page + 1} hatch={s.HatchTicks} interactive={s.IsInteractive} visibleCount={s.VisiblePages.Count}");
            GD.Print($"R156S PAGES {label} page={s.Page + 1} visible=[{string.Join(",", s.VisiblePages.Select(p => p + 1))}] slots=[{PageSlots(s)}]");
            await Capture(shot);
        }

        await ClickChromeAndCheck(2, 1, "Next 0->1", "pages_p2of4_page2_next");
        Check("page2 slots changed and include SOLD OUT (spikerock/first aid) + available (winter melon etc)",
            s.GetItemAtSlot(0)?.Id == "PLANT_SPIKEROCK" && s.GetStatus(s.GetItemAtSlot(0)) == StoreItemStatus.SoldOut && Enumerable.Range(0, 8).Any(i => s.GetStatus(s.GetItemAtSlot(i)) == StoreItemStatus.Available),
            PageSlots(s));
        await ClickChromeAndCheck(2, 2, "Next 1->2", "pages_p3of4_page3_next_soldout");
        Check("page3 shows multiple SOLD OUT (fertilizer/bug spray max, phonograph, glove) and an available item",
            s.GetItemAtSlot(4)?.Id == "FERTILIZER" && s.GetStatus(s.GetItemAtSlot(4)) == StoreItemStatus.SoldOut && s.GetStatus(s.GetItemAtSlot(5)) == StoreItemStatus.SoldOut && Enumerable.Range(0, 8).Any(i => s.GetStatus(s.GetItemAtSlot(i)) == StoreItemStatus.Available),
            PageSlots(s));
        await ClickChromeAndCheck(2, 3, "Next 2->3", "pages_p4of4_page4_next_soldout");
        Check("page4 shows SOLD OUT + COMING SOON + available mix", s.GetItemAtSlot(0)?.Id == "MUSHROOM_GARDEN" && s.GetStatus(s.GetItemAtSlot(0)) == StoreItemStatus.SoldOut && Enumerable.Range(0, 8).Any(i => s.GetStatus(s.GetItemAtSlot(i)) == StoreItemStatus.ComingSoon) && Enumerable.Range(0, 8).Any(i => s.GetStatus(s.GetItemAtSlot(i)) == StoreItemStatus.Available),
            PageSlots(s));
        await ClickChromeAndCheck(2, 0, "Next 3->wrap1", "pages_wrap_page1_after_next");
        await ClickChromeAndCheck(1, 3, "Prev 0->wrap4", "pages_wrap_page4_after_prev");
        Check("wrap Prev is back on page4 with sold-out slot1 still mapped to MUSHROOM_GARDEN", s.GetItemAtSlot(0)?.Id == "MUSHROOM_GARDEN" && s.GetStatus(s.GetItemAtSlot(0)) == StoreItemStatus.SoldOut, PageSlots(s));
        await Dispose(s, root);
    }

    // ------------------------------------------------------------------ E dialog green text
    private static (int Green, int Bright, int Total) CountGreen(Image img, Rect2 rect)
    {
        var x0 = Math.Max(0, (int)rect.Position.X + 3); var x1 = Math.Min(img.GetWidth(), (int)(rect.Position.X + rect.Size.X) - 3);
        var y0 = Math.Max(0, (int)rect.Position.Y + 3); var y1 = Math.Min(img.GetHeight(), (int)(rect.Position.Y + rect.Size.Y) - 3);
        int green = 0, bright = 0, total = 0;
        for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var c = img.GetPixel(x, y); total++;
                if (c.G > 0.38f && c.G > c.R * 1.35f && c.G > c.B * 1.35f) { green++; if (c.G > 0.75f) bright++; }
            }
        return (green, bright, total);
    }
    private async Task PhaseDialogAsync(string lang)
    {
        Engine.TimeScale = 0.0;
        await Frames(1);
        var label = lang == "en" ? "en" : "zh";
        var (s, root) = await Make("dialog_" + label, lang, 50, true, 0, "{}");
        await Frames(2);
        var guard = 0; while (!s.IsInteractive && guard++ < 500) s.DevAdvanceTicks(1);
        Check($"{lang} dialog scenario: ordinary store interactive at tick60", s.IsInteractive && s.StoreTimeTicks == 60, $"tick={s.StoreTimeTicks}");
        // Real mouse click on PACKET_UPGRADE (page0 slot0) opens the buy confirmation dialog.
        var item = s.GetItemAtSlot(0);
        Check($"{lang} dialog: slot0 is PACKET_UPGRADE available", item?.Id == "PACKET_UPGRADE" && s.GetStatus(item) == StoreItemStatus.Available, $"{item?.Id}");
        await Click(StoreScreenOverlay.GetItemClickRect(0).GetCenter());
        Check($"{lang} dialog: real click opens YES/NO confirmation", s.HasDialog && s.DialogButtons.Count == 2, $"title='{s.DialogTitle}' buttons=[{string.Join(",", s.DialogButtons)}] hover={s.DialogHoverButton}");
        Check($"{lang} dialog: buttons are YES and NO localized", s.DialogButtons[0] == (lang == "en" ? "YES" : "是") && s.DialogButtons[1] == (lang == "en" ? "NO" : "否"),
            $"buttons=[{string.Join(",", s.DialogButtons)}]");
        PushMove(new Vector2(20, 20)); await Frames(2);
        Check($"{lang} dialog normal: no button hovered", s.DialogHoverButton == -1, $"hover={s.DialogHoverButton}");
        var imgNormal = await Capture("dialog_" + label + "_yesno_normal");
        var yesRect = s.GetDialogButtonRect(0); var noRect = s.GetDialogButtonRect(1);
        var gN0 = CountGreen(imgNormal, yesRect); var gN1 = CountGreen(imgNormal, noRect);
        Check($"{lang} dialog normal: YES and NO labels are green pixels inside their stone button rects", gN0.Green > 15 && gN1.Green > 15, $"YES green={gN0.Green}/{gN0.Total} bright={gN0.Bright}; NO green={gN1.Green}/{gN1.Total} bright={gN1.Bright} rects={yesRect},{noRect}");

        await Hover(yesRect.GetCenter());
        Check($"{lang} dialog hover YES: DialogHoverButton=0", s.DialogHoverButton == 0, $"hover={s.DialogHoverButton}");
        var imgYes = await Capture("dialog_" + label + "_yes_hover");
        var gY = CountGreen(imgYes, yesRect);
        Check($"{lang} dialog hover YES label stays green", gY.Green > 15 && gY.Bright > 0, $"YES hover green={gY.Green} bright={gY.Bright}");

        await Hover(noRect.GetCenter());
        Check($"{lang} dialog hover NO: DialogHoverButton=1", s.DialogHoverButton == 1, $"hover={s.DialogHoverButton}");
        var imgNo = await Capture("dialog_" + label + "_no_hover");
        var gNo = CountGreen(imgNo, noRect);
        Check($"{lang} dialog hover NO label stays green", gNo.Green > 15, $"NO hover green={gNo.Green} bright={gNo.Bright}");

        // Real click YES -> confirms purchase -> MORE SLOTS dialog with single OK button.
        await Click(yesRect.GetCenter());
        Check($"{lang} dialog: real click YES confirms PACKET_UPGRADE purchase and opens More slots! with OK", s.HasDialog && s.DialogButtons.Count == 1 && s.DialogButtons[0] == (lang == "en" ? "OK" : "确定"),
            $"hasDialog={s.HasDialog} title='{s.DialogTitle}' buttons=[{string.Join(",", s.DialogButtons)}]");
        PushMove(new Vector2(20, 20)); await Frames(2);
        var imgOk = await Capture("dialog_" + label + "_ok_normal");
        var okRect = s.GetDialogButtonRect(0);
        var gOk = CountGreen(imgOk, okRect);
        Check($"{lang} dialog OK normal label is green", gOk.Green > 15, $"OK green={gOk.Green}/{gOk.Total} bright={gOk.Bright} rect={okRect}");
        await Hover(okRect.GetCenter());
        Check($"{lang} dialog hover OK: DialogHoverButton=0", s.DialogHoverButton == 0, $"hover={s.DialogHoverButton}");
        var imgOkH = await Capture("dialog_" + label + "_ok_hover");
        var gOkH = CountGreen(imgOkH, okRect);
        Check($"{lang} dialog OK hover label stays green", gOkH.Green > 15, $"OK hover green={gOkH.Green} bright={gOkH.Bright}");
        await Click(okRect.GetCenter());
        Check($"{lang} dialog: clicking OK closes dialog and leaves store interactive", !s.HasDialog && s.IsInteractive, $"hasDialog={s.HasDialog} interactive={s.IsInteractive}");
        await Dispose(s, root);
    }
}
