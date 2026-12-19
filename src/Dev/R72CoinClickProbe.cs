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
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r72 independent regression probe for R71-V1-01. It uses the real LevelScene / LevelRuntime
/// with a pinned board seed and isolated profile files, injects genuine viewport mouse events
/// (no direct Collect* call for the click assertions) and captures the real 800x600 window.
/// The probe is deliberately black-box about the fix: it only reads existing public state and
/// pre-existing scene nodes (CoinLayer/SunLayer, CoinSprite), not the new DrawOrder fields.
/// Run windowed with --r72-out=&lt;dir&gt;.
/// </summary>
public partial class R72CoinClickProbe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const uint FixedSeed = 20261213u;
    private string _out = "work/r72-coinclick/runs/R72CoinClickProbe-out";
    private int _checks;
    private int _fails;
    private readonly List<string> _lines = new();

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--r72-out=", StringComparison.Ordinal)) _out = raw["--r72-out=".Length..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        GD.Print($"R72COIN BEGIN out={_out} display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()}");
        _ = RunAsync();
    }

    private void Log(string s)
    {
        _lines.Add(s);
        GD.Print("R72COIN " + s);
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        var line = (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        _lines.Add(line);
        GD.Print("R72COIN " + line);
        if (!ok) GD.PrintErr("R72COIN FAIL " + name + " | " + detail);
    }

    private static object? Raw(object o, string name) => o.GetType().GetField(name, Flags)?.GetValue(o);
    private static T Field<T>(object o, string name) where T : class =>
        (T)(Raw(o, name) ?? throw new Exception("missing/null field " + name));

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Real viewport pointer sequence: hover, left press, release, settle frames.</summary>
    private async Task Click(Vector2 p, int settle = 2)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = p, GlobalPosition = p });
        await Frames(1);
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = true,
            ButtonMask = MouseButtonMask.Left
        });
        await Frames(2);
        GetViewport().PushInput(new InputEventMouseButton
        { Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = false });
        await Frames(settle);
    }

    private async Task<Image?> Capture(string file)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        if (img == null)
        {
            Check("capture " + file, false, "null viewport image");
            return null;
        }
        if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_out, file);
        var err = img.SavePng(path);
        Check("window frame " + file + " non-headless 800x600",
            err == Error.Ok && img.GetWidth() == 800 && img.GetHeight() == 600 && DisplayServer.GetName() != "headless",
            $"err={err} size={img.GetWidth()}x{img.GetHeight()} display={DisplayServer.GetName()}");
        return img;
    }

    private string WriteProfile(string name, int wallet)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R72CoinClickProbe", ["Language"] = "en", ["Level"] = 1, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = wallet,
            ["CoinsEarnedTotal"] = wallet, ["DidntPurchasePacketUpgrade"] = 0,
        };
        var path = Path.Combine(_out, "profiles", name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(o));
        return path;
    }

    private async Task<(LevelScene Lv, LevelRuntime Rt)> NewBattleScene(string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = ps.Instantiate<LevelScene>();
        var t = typeof(LevelScene);
        t.GetField("_levelId", Flags)!.SetValue(lv, "1-1");
        t.GetField("_seed", Flags)!.SetValue(lv, FixedSeed);
        t.GetField("_startPhase", Flags)!.SetValue(lv, "battle");
        AddChild(lv);
        await Frames(5);
        var rt = Field<LevelRuntime>(lv, "_runtime");
        // The 49-unlock probe profile opens the genuine chooser during the start-phase seek.
        // Drive the real chooser confirmation and runtime ticks (TimeScale is 0) to Battle.
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 60000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var picks = rt.ChooserPoolSeedIds.Take(Math.Max(1, rt.ChooserRequiredCount)).ToArray();
                if (picks.Length == 0) picks = rt.ChooserPoolSeedIds.ToArray();
                rt.ConfirmChooser(picks);
                continue;
            }
            if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen)
            {
                rt.DevSkipDaveToIdle();
                continue;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle)
            throw new Exception("never reached Battle: phase=" + rt.Phase + " guard=" + guard);
        await Frames(2);
        return (lv, rt);
    }

    private async Task FreeScene(LevelScene lv)
    {
        if (GodotObject.IsInstanceValid(lv))
        {
            lv.QueueFree();
            await Frames(3);
        }
    }

    private static Vector2 IntersectionCenter(float ax, float ay, float bx, float by, float size)
    {
        var left = MathF.Max(ax, bx);
        var right = MathF.Min(ax + size, bx + size);
        var top = MathF.Max(ay, by);
        var bottom = MathF.Min(ay + size, by + size);
        return new Vector2((left + right) * 0.5f, (top + bottom) * 0.5f);
    }

    private static bool MoneyRectHit(in CoinToken coin, Vector2 p) =>
        p.X >= coin.X && p.X < coin.X + 60f && p.Y >= coin.Y && p.Y < coin.Y + 60f;

    private static string CoinState(LevelRuntime rt, int id)
    {
        foreach (var c in rt.Coins)
            if (c.Id == id)
                return $"id{id}:{c.Kind}:present:Collected={c.Collected}:pos=({c.X:F2},{c.Y:F2}):fade={c.FadeTicks}";
        return $"id{id}:absent";
    }

    private static string SunState(LevelRuntime rt, int id)
    {
        foreach (var s in rt.Suns)
            if (s.Id == id)
                return $"sun{id}:value{s.Value}:present:Collected={s.Collected}:pos=({s.X:F2},{s.Y:F2}):fade={s.FadeTicks}";
        return $"sun{id}:absent";
    }

    private static string I(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ main R71-V1-01 scenario
    private async Task<string> RunOverlapMoneyScenarioAsync(string tag, string profileName, bool capture)
    {
        var profile = WriteProfile(profileName, 37);
        var (lv, rt) = await NewBattleScene(profile);
        try
        {
            var startRng = rt.Rng.StateHash();
            var startSuns = rt.Suns.Count;
            Log($"[{tag}] scene display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} level={rt.Definition.Id} phase={rt.Phase} seed=0x{rt.Seed:X8} tick={rt.Tick} battleTick={rt.BattleTick} wallet={rt.WalletCoins} rng={startRng:X16} suns={startSuns} coins={rt.Coins.Count}");
            Check(tag + ": real LevelScene 1-1 is in Battle on the pinned seed with isolated wallet 37 and an empty coin list",
                rt.Phase == LevelPhase.Battle && rt.Seed == FixedSeed && rt.WalletCoins == 37 && rt.Coins.Count == 0,
                $"phase={rt.Phase} seed=0x{rt.Seed:X8} wallet={rt.WalletCoins} coins={rt.Coins.Count} suns={startSuns}");
            var id1 = rt.SpawnCoinForTest(CoinKind.Silver, 310, 280);
            var id2 = rt.SpawnCoinForTest(CoinKind.Gold, 312, 280);
            await Frames(2);
            var c1 = rt.Coins.First(c => c.Id == id1);
            var c2 = rt.Coins.First(c => c.Id == id2);
            var layer = Raw(lv, "_coinLayer") as Node;
            var childOrder = layer == null ? Array.Empty<string>() : layer.GetChildren().Select(n => n.Name.ToString()).ToArray();
            Log($"[{tag}] spawned id1={CoinState(rt, id1)} id2={CoinState(rt, id2)} coinLayerChildren=[{string.Join(",", childOrder)}]");
            Check(tag + ": production SpawnCoinForTest yields id1 Silver at (300,272) then id2 Gold at (302,272) (R71 repro coordinates)",
                id1 == 1 && id2 == 2 && c1.Kind == CoinKind.Silver && c2.Kind == CoinKind.Gold &&
                c1.X == 300f && c1.Y == 272f && c2.X == 302f && c2.Y == 272f,
                $"id1={id1}:{c1.Kind}@({c1.X},{c1.Y}) id2={id2}:{c2.Kind}@({c2.X},{c2.Y})");
            Check(tag + ": later-created id2 is the later CoinLayer child, i.e. drawn above id1",
                childOrder.Length >= 2 && childOrder[^2] == "Coin" + id1 && childOrder[^1] == "Coin" + id2,
                $"children=[{string.Join(",", childOrder)}]");
            var point = IntersectionCenter(c1.X, c1.Y, c2.X, c2.Y, 60f);
            var bothHit = MoneyRectHit(in c1, point) && MoneyRectHit(in c2, point);
            var sunsAtPoint = rt.Suns.Where(s => !s.Collected && s.FadeTicks <= 0 &&
                new Vector2(s.X, s.Y).DistanceTo(point) <= 34f).Select(s => s.Id).ToArray();
            Check(tag + ": shared click point lies inside both 60x60 money hit rects and no sun covers it",
                bothHit && sunsAtPoint.Length == 0,
                $"common=({I(point.X)},{I(point.Y)}) inId1={MoneyRectHit(in c1, point)} inId2={MoneyRectHit(in c2, point)} sunsThere=[{string.Join(",", sunsAtPoint)}]");
            if (capture) await Capture(tag + "-01-overlap-before-click.png");
            var actionsBefore = rt.ResumeActionCount;
            var rngBeforeClick = rt.Rng.StateHash();
            await Click(point, 2);
            var rngAfterClick = rt.Rng.StateHash();
            var a1 = rt.Coins.FirstOrDefault(c => c.Id == id1);
            var a2 = rt.Coins.FirstOrDefault(c => c.Id == id2);
            var present1 = rt.Coins.Any(c => c.Id == id1);
            var present2 = rt.Coins.Any(c => c.Id == id2);
            var actionsAfter = rt.ResumeActionCount;
            Log($"[{tag}] after real viewport click common=({I(point.X)},{I(point.Y)}) " + CoinState(rt, id1) + " " + CoinState(rt, id2) +
                $" wallet={rt.WalletCoins} coinsCollected={rt.CoinsCollected} bankFade={rt.CoinBankFadeTicks} actions={actionsBefore}->{actionsAfter} rng {rngBeforeClick:X16}->{rngAfterClick:X16}");
            Check(tag + ": real viewport click on the overlap selects the top/later coin id2 Gold and NOT the covered bottom id1 Silver",
                present2 && a2.Collected && present1 && !a1.Collected,
                $"id1Collected={(present1 ? a1.Collected : (bool?)null)} id2Collected={(present2 ? a2.Collected : (bool?)null)}");
            Check(tag + ": top Gold id2 starts collection while bottom Silver id1 stays present, uncollected and unfaded",
                present2 && a2.Collected && a2.FadeTicks == 0 && a2.Kind == CoinKind.Gold && present1 && !a1.Collected && a1.FadeTicks == 0 && a1.Kind == CoinKind.Silver,
                CoinState(rt, id1) + " " + CoinState(rt, id2));
            Check(tag + ": click credits nothing yet (wallet 37, CoinsCollected 0) and sets the coin-bank fade from the collected coin",
                rt.WalletCoins == 37 && rt.CoinsCollected == 0 && rt.CoinBankFadeTicks == CoinRules.CoinBankFadeTicks,
                $"wallet={rt.WalletCoins} coinsCollected={rt.CoinsCollected} bankFade={rt.CoinBankFadeTicks}");
            Check(tag + ": one real click records exactly one resume action (coin collection only)",
                actionsAfter == actionsBefore + 1, $"actions={actionsBefore}->{actionsAfter}");
            var start2X = a2.X;
            var start2Y = a2.Y;
            for (var k = 0; k < 30; k++) rt.Step();
            await Frames(2);
            var m1 = rt.Coins.FirstOrDefault(c => c.Id == id1);
            var m2 = rt.Coins.FirstOrDefault(c => c.Id == id2);
            var presentMid1 = rt.Coins.Any(c => c.Id == id1);
            var presentMid2 = rt.Coins.Any(c => c.Id == id2);
            var views = Raw(lv, "_coinViews") as IDictionary;
            var midView2 = presentMid2 && views != null && views.Contains(id2) ? views[id2] as CoinSprite : null;
            var midAlpha = midView2 == null ? "null" : I(midView2.AppliedAlpha);
            var midScale = midView2 == null ? "null" : I(midView2.AppliedScale);
            Log($"[{tag}] after 30 runtime steps: id1=({I(m1.X)},{I(m1.Y)}) collected={m1.Collected} present={presentMid1}; id2=({I(m2.X)},{I(m2.Y)}) collected={m2.Collected} present={presentMid2} view alpha={midAlpha} scale={midScale} dollarFace={midView2?.UsesDollarFace}");
            Check(tag + ": top Gold id2 is visibly in bank flight after 30 ticks (moved toward 39,558, still Collected, CoinSprite dollar-face applied) while bottom id1 is untouched",
                presentMid2 && m2.Collected && m2.X < start2X - 1f && m2.Y > start2Y + 1f && midView2 != null &&
                midView2.UsesDollarFace && midView2.AppliedAlpha >= 0.35f && midView2.AppliedAlpha <= 1f &&
                presentMid1 && !m1.Collected && m1.FadeTicks == 0,
                $"id2 ({I(start2X)},{I(start2Y)})->({I(m2.X)},{I(m2.Y)}) collected={m2.Collected} alpha={midAlpha} scale={midScale} dollar={midView2?.UsesDollarFace}; id1 present={presentMid1} collected={m1.Collected} fade={m1.FadeTicks}");
            if (capture) await Capture(tag + "-02-top-gold-in-flight.png");
            var flightTicks = 30;
            while (rt.Coins.Any(c => c.Id == id2) && flightTicks < 600)
            {
                rt.Step();
                flightTicks++;
            }
            await Frames(2);
            var rngAfterTop = rt.Rng.StateHash();
            var walletAfterTop = rt.WalletCoins;
            var coinsCollectedAfterTop = rt.CoinsCollected;
            var earnedAfterTop = rt.CoinsEarnedTotal;
            var disk1 = UserProfileStore.LoadOrCreate();
            Log($"[{tag}] top arrival after {flightTicks} ticks: wallet={walletAfterTop} earned={earnedAfterTop} coinsCollected={coinsCollectedAfterTop} levelCoins={rt.LevelCoinsCollected} diamonds={rt.DiamondsCollected} disk={disk1.Coins}/{disk1.CoinsEarnedTotal} rng={rngAfterTop:X16}");
            Check(tag + ": top Gold finishes its flight and credits exactly its value 5 once (wallet 37->42, earned 42, disk 42, counters 5/1/0)",
                !rt.Coins.Any(c => c.Id == id2) && rt.WalletCoins == 42 && rt.CoinsEarnedTotal == 42 &&
                rt.CoinsCollected == 5 && rt.LevelCoinsCollected == 1 && rt.DiamondsCollected == 0 &&
                disk1.Coins == 42 && disk1.CoinsEarnedTotal == 42,
                $"wallet={rt.WalletCoins} earned={rt.CoinsEarnedTotal} collected={rt.CoinsCollected} level={rt.LevelCoinsCollected} diamonds={rt.DiamondsCollected} disk={disk1.Coins}/{disk1.CoinsEarnedTotal}");
            var b = rt.Coins.FirstOrDefault(c => c.Id == id1);
            var bottomPresent = rt.Coins.Any(c => c.Id == id1);
            Check(tag + ": bottom Silver id1 was retained after the top Gold flew away and credited (still in _coins, Silver, uncollected, not fading)",
                bottomPresent && b.Kind == CoinKind.Silver && !b.Collected && b.FadeTicks == 0 && rt.Coins.Count == 1,
                CoinState(rt, id1) + $" count={rt.Coins.Count}");
            if (capture) await Capture(tag + "-03-top-credited-bottom-remains.png");
            var point2 = new Vector2(b.X + 30f, b.Y + 30f);
            var sunsAtPoint2 = rt.Suns.Where(s => !s.Collected && s.FadeTicks <= 0 &&
                new Vector2(s.X, s.Y).DistanceTo(point2) <= 34f).Count();
            await Click(point2, 2);
            var bb = rt.Coins.FirstOrDefault(c => c.Id == id1);
            var bottomCollected = rt.Coins.Any(c => c.Id == id1) && bb.Collected;
            Log($"[{tag}] second real click at remaining bottom centre=({I(point2.X)},{I(point2.Y)}) sunsThere={sunsAtPoint2} -> " + CoinState(rt, id1) + $" wallet={rt.WalletCoins}");
            Check(tag + ": the retained bottom Silver can then be collected by a second real click at its centre, still without early credit",
                bottomCollected && rt.WalletCoins == 42 && rt.CoinBankFadeTicks == CoinRules.CoinBankFadeTicks,
                $"bottomCollected={bottomCollected} wallet={rt.WalletCoins} bankFade={rt.CoinBankFadeTicks}");
            var flight2 = 0;
            while (rt.Coins.Any(c => c.Id == id1) && flight2++ < 600) rt.Step();
            await Frames(2);
            var disk2 = UserProfileStore.LoadOrCreate();
            var endRng = rt.Rng.StateHash();
            Log($"[{tag}] both flights done: wallet={rt.WalletCoins} earned={rt.CoinsEarnedTotal} collected={rt.CoinsCollected} level={rt.LevelCoinsCollected} diamonds={rt.DiamondsCollected} coins={rt.Coins.Count} disk={disk2.Coins}/{disk2.CoinsEarnedTotal} rng={endRng:X16}");
            Check(tag + ": bottom Silver then finishes its own flight and credits +1 once (wallet 43, earned 43, disk 43, level coins 2, coins empty)",
                rt.Coins.Count == 0 && rt.WalletCoins == 43 && rt.CoinsEarnedTotal == 43 && rt.CoinsCollected == 6 &&
                rt.LevelCoinsCollected == 2 && rt.DiamondsCollected == 0 && disk2.Coins == 43 && disk2.CoinsEarnedTotal == 43,
                $"wallet={rt.WalletCoins} earned={rt.CoinsEarnedTotal} collected={rt.CoinsCollected} level={rt.LevelCoinsCollected} coins={rt.Coins.Count} disk={disk2.Coins}/{disk2.CoinsEarnedTotal}");
            if (capture) await Capture(tag + "-04-both-credited-hud.png");
            var sig = string.Join("|",
                "seed=" + rt.Seed.ToString("X8", CultureInfo.InvariantCulture),
                "startRng=" + startRng.ToString("X16", CultureInfo.InvariantCulture),
                "startSuns=" + startSuns.ToString(CultureInfo.InvariantCulture),
                "id1=" + id1.ToString(CultureInfo.InvariantCulture) + ":" + c1.Kind + ":" + I(c1.X) + ":" + I(c1.Y),
                "id2=" + id2.ToString(CultureInfo.InvariantCulture) + ":" + c2.Kind + ":" + I(c2.X) + ":" + I(c2.Y),
                "children=" + string.Join(",", childOrder),
                "point=" + I(point.X) + "," + I(point.Y),
                "rngBeforeClick=" + rngBeforeClick.ToString("X16", CultureInfo.InvariantCulture),
                "rngAfterClick=" + rngAfterClick.ToString("X16", CultureInfo.InvariantCulture),
                "actions=" + actionsBefore.ToString(CultureInfo.InvariantCulture) + "->" + actionsAfter.ToString(CultureInfo.InvariantCulture),
                "afterClick=id1:" + (present1 ? a1.Collected.ToString() : "absent") + ":fade" + a1.FadeTicks.ToString(CultureInfo.InvariantCulture) + ",id2:" + (present2 ? a2.Collected.ToString() : "absent") + ":fade" + a2.FadeTicks.ToString(CultureInfo.InvariantCulture),
                "bankFadeAfterClick=" + rt.CoinBankFadeTicks.ToString(CultureInfo.InvariantCulture),
                "mid30=id1:" + I(m1.X) + "," + I(m1.Y) + "," + m1.Collected.ToString() + ",id2:" + I(m2.X) + "," + I(m2.Y) + "," + m2.Collected.ToString() + ",alpha" + midAlpha + ",scale" + midScale + ",dollar" + (midView2?.UsesDollarFace.ToString() ?? "null"),
                "rngAfterTop=" + rngAfterTop.ToString("X16", CultureInfo.InvariantCulture),
                "afterTop=wallet" + walletAfterTop.ToString(CultureInfo.InvariantCulture) + ",collected" + coinsCollectedAfterTop.ToString(CultureInfo.InvariantCulture) + ",earned" + earnedAfterTop.ToString(CultureInfo.InvariantCulture) + ",flightTicks" + flightTicks.ToString(CultureInfo.InvariantCulture),
                "bottomAfterTop=" + bottomPresent.ToString() + ":" + I(b.X) + ":" + I(b.Y) + ":" + b.Collected.ToString() + ":" + b.FadeTicks.ToString(CultureInfo.InvariantCulture),
                "point2=" + I(point2.X) + "," + I(point2.Y) + ",suns" + sunsAtPoint2.ToString(CultureInfo.InvariantCulture),
                "endRng=" + endRng.ToString("X16", CultureInfo.InvariantCulture),
                "end=wallet" + rt.WalletCoins.ToString(CultureInfo.InvariantCulture) + ",collected" + rt.CoinsCollected.ToString(CultureInfo.InvariantCulture) + ",level" + rt.LevelCoinsCollected.ToString(CultureInfo.InvariantCulture) + ",diamonds" + rt.DiamondsCollected.ToString(CultureInfo.InvariantCulture) + ",earned" + rt.CoinsEarnedTotal.ToString(CultureInfo.InvariantCulture) + ",coins" + rt.Coins.Count.ToString(CultureInfo.InvariantCulture) + ",flight2" + flight2.ToString(CultureInfo.InvariantCulture));
            Log("[" + tag + "] SIGNATURE " + sig);
            return sig;
        }
        finally
        {
            await FreeScene(lv);
        }
    }

    // ------------------------------------------------------------------ all coin kinds matrix
    private async Task RunKindMatrixAsync()
    {
        var profile = WriteProfile("kinds", 0);
        var (lv, rt) = await NewBattleScene(profile);
        try
        {
            Log($"[kinds] scene display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} level={rt.Definition.Id} phase={rt.Phase} seed=0x{rt.Seed:X8} wallet={rt.WalletCoins} sun={rt.Sun} coins={rt.Coins.Count} suns={rt.Suns.Count}");
            Check("kinds: fresh pinned-seed 1-1 Battle with isolated wallet 0 and empty coin/sun board",
                rt.Phase == LevelPhase.Battle && rt.Seed == FixedSeed && rt.WalletCoins == 0 && rt.Coins.Count == 0 && rt.Suns.Count == 0,
                $"phase={rt.Phase} seed=0x{rt.Seed:X8} wallet={rt.WalletCoins} sun={rt.Sun} coins={rt.Coins.Count} suns={rt.Suns.Count}");
            var bankSunBefore = rt.Sun;
            var coinLayer = Raw(lv, "_coinLayer") as Node;
            var sunLayer = Raw(lv, "_sunLayer") as Node;

            // (a) Diamond first (bottom), Gold later (top). Click -> later Gold. Second immediate click
            // skips the already-collected top and gets the covered Diamond.
            var d1 = rt.SpawnCoinForTest(CoinKind.Diamond, 180, 340);
            var g1 = rt.SpawnCoinForTest(CoinKind.Gold, 172, 348);
            await Frames(2);
            var td1 = rt.Coins.First(c => c.Id == d1);
            var tg1 = rt.Coins.First(c => c.Id == g1);
            var pA = IntersectionCenter(td1.X, td1.Y, tg1.X, tg1.Y, 60f);
            var aOrder = coinLayer == null ? "" : string.Join(",", coinLayer.GetChildren().Select(n => n.Name.ToString()));
            Check("kinds a: Diamond id then Gold id overlap; both 60x60 hit rects contain the common point and Gold is the later layer child",
                MoneyRectHit(in td1, pA) && MoneyRectHit(in tg1, pA) && td1.Value == 100 && tg1.Value == 5 && g1 > d1 &&
                aOrder.EndsWith("Coin" + d1 + ",Coin" + g1, StringComparison.Ordinal),
                $"diamond={CoinState(rt, d1)} gold={CoinState(rt, g1)} common=({I(pA.X)},{I(pA.Y)}) layer=[{aOrder}]");
            await Click(pA, 2);
            var aD = rt.Coins.FirstOrDefault(c => c.Id == d1);
            var aG = rt.Coins.FirstOrDefault(c => c.Id == g1);
            Log($"[kinds a] after click1 common=({I(pA.X)},{I(pA.Y)}): " + CoinState(rt, d1) + " " + CoinState(rt, g1));
            Check("kinds a1: overlapping Diamond(bottom)+Gold(top) real click selects later Gold and leaves Diamond uncollected",
                aG.Collected && !aD.Collected && rt.WalletCoins == 0,
                $"diamondCollected={aD.Collected} goldCollected={aG.Collected} wallet={rt.WalletCoins}");
            await Click(pA, 2);
            aD = rt.Coins.FirstOrDefault(c => c.Id == d1);
            aG = rt.Coins.FirstOrDefault(c => c.Id == g1);
            Log($"[kinds a] after immediate click2 common=({I(pA.X)},{I(pA.Y)}): " + CoinState(rt, d1) + " " + CoinState(rt, g1));
            Check("kinds a2: immediate second real click skips already-collected top Gold and selects the covered Diamond (newest still-clickable hit)",
                aG.Collected && aD.Collected && !rt.Coins.Any(c => c.Id == d1 && c.Collected == false),
                $"diamondCollected={aD.Collected} goldCollected={aG.Collected}");

            // (b) Silver first (bottom), Diamond later (top). Click -> later Diamond.
            var s2 = rt.SpawnCoinForTest(CoinKind.Silver, 500, 260);
            var d2 = rt.SpawnCoinForTest(CoinKind.Diamond, 520, 275);
            await Frames(2);
            var ts2 = rt.Coins.First(c => c.Id == s2);
            var td2 = rt.Coins.First(c => c.Id == d2);
            var pB = IntersectionCenter(ts2.X, ts2.Y, td2.X, td2.Y, 60f);
            Check("kinds b: Silver id then Diamond id overlap; both rects contain the common point and Diamond is later",
                MoneyRectHit(in ts2, pB) && MoneyRectHit(in td2, pB) && ts2.Value == 1 && td2.Value == 100 && d2 > s2,
                $"silver={CoinState(rt, s2)} diamond={CoinState(rt, d2)} common=({I(pB.X)},{I(pB.Y)})");
            await Click(pB, 2);
            var bS = rt.Coins.FirstOrDefault(c => c.Id == s2);
            var bD = rt.Coins.FirstOrDefault(c => c.Id == d2);
            Log($"[kinds b] after click common=({I(pB.X)},{I(pB.Y)}): " + CoinState(rt, s2) + " " + CoinState(rt, d2));
            Check("kinds b: overlapping Silver(bottom)+Diamond(top) real click selects the later Diamond and leaves Silver uncollected",
                bD.Collected && !bS.Collected && rt.WalletCoins == 0,
                $"silverCollected={bS.Collected} diamondCollected={bD.Collected} wallet={rt.WalletCoins}");

            // (c) Two overlapping suns: earlier value 25, later value 50. Click -> later 50.
            rt.SpawnSun(25, 400f, 330f);
            rt.SpawnSun(50, 404f, 334f);
            await Frames(2);
            var sc0 = rt.Suns[^2];
            var sc1 = rt.Suns[^1];
            var pC = new Vector2(402f, 332f);
            var cDist0 = new Vector2(sc0.X, sc0.Y).DistanceTo(pC);
            var cDist1 = new Vector2(sc1.X, sc1.Y).DistanceTo(pC);
            var sOrder = sunLayer == null ? "" : string.Join(",", sunLayer.GetChildren().Select(n => n.Name.ToString()));
            Check("kinds c: two overlapping suns (25 first, 50 later) both inside the 34px sun hit radius and later sun is the later SunLayer child",
                sc0.Value == 25 && sc1.Value == 50 && cDist0 <= 34f && cDist1 <= 34f && sc1.Id > sc0.Id &&
                sOrder.EndsWith("Sun" + sc0.Id + ",Sun" + sc1.Id, StringComparison.Ordinal),
                $"sunA={SunState(rt, sc0.Id)} sunB={SunState(rt, sc1.Id)} dist=({I(cDist0)},{I(cDist1)}) layer=[{sOrder}]");
            await Click(pC, 2);
            var c0a = rt.Suns.FirstOrDefault(s => s.Id == sc0.Id);
            var c1a = rt.Suns.FirstOrDefault(s => s.Id == sc1.Id);
            Log($"[kinds c] after click ({I(pC.X)},{I(pC.Y)}): " + SunState(rt, sc0.Id) + " " + SunState(rt, sc1.Id));
            Check("kinds c: overlapping suns real click selects the later-created/value50 sun and leaves the earlier/value25 sun uncollected",
                c1a.Collected && !c0a.Collected && rt.Sun == bankSunBefore,
                $"firstSunCollected={c0a.Collected} laterSunCollected={c1a.Collected} sun={rt.Sun}/{bankSunBefore}");

            // (d) Earlier money coin + later sun at the same centre: original shared mCoins order -> later sun.
            var s4 = rt.SpawnCoinForTest(CoinKind.Silver, 600, 418);
            await Frames(2);
            var ts4 = rt.Coins.First(c => c.Id == s4);
            rt.SpawnSun(25, 620f, 440f);
            await Frames(2);
            var sd = rt.Suns[^1];
            var pD = new Vector2(ts4.X + 30f, ts4.Y + 30f);
            Check("kinds d: earlier Silver coin and later sun overlap at the coin centre (620,440), both eligible",
                ts4.Kind == CoinKind.Silver && ts4.X + 30f == 620f && ts4.Y + 30f == 440f && sd.Value == 25 &&
                MoneyRectHit(in ts4, pD) && new Vector2(sd.X, sd.Y).DistanceTo(pD) <= 34f,
                $"coin={CoinState(rt, s4)} sun={SunState(rt, sd.Id)} point=({I(pD.X)},{I(pD.Y)})");
            await Click(pD, 2);
            var dCoin = rt.Coins.FirstOrDefault(c => c.Id == s4);
            var dSun = rt.Suns.FirstOrDefault(s => s.Id == sd.Id);
            Log($"[kinds d] after click ({I(pD.X)},{I(pD.Y)}): " + CoinState(rt, s4) + " " + SunState(rt, sd.Id));
            Check("kinds d: earlier coin + later overlapping sun real click selects the later-created sun (original shared mCoins creation order)",
                dSun.Collected && !dCoin.Collected && rt.WalletCoins == 0,
                $"coinCollected={dCoin.Collected} sunCollected={dSun.Collected}");

            // (e) Earlier sun + later money coin at the same centre: later coin wins.
            rt.SpawnSun(25, 240f, 460f);
            await Frames(2);
            var se = rt.Suns[^1];
            var s5 = rt.SpawnCoinForTest(CoinKind.Silver, 220, 438);
            await Frames(2);
            var ts5 = rt.Coins.First(c => c.Id == s5);
            var pE = new Vector2(ts5.X + 30f, ts5.Y + 30f);
            Check("kinds e: earlier sun and later Silver coin overlap at the coin centre (240,460), both eligible",
                se.Value == 25 && ts5.Kind == CoinKind.Silver && ts5.X + 30f == 240f && ts5.Y + 30f == 460f &&
                new Vector2(se.X, se.Y).DistanceTo(pE) <= 34f && MoneyRectHit(in ts5, pE),
                $"sun={SunState(rt, se.Id)} coin={CoinState(rt, s5)} point=({I(pE.X)},{I(pE.Y)})");
            await Click(pE, 2);
            var eCoin = rt.Coins.FirstOrDefault(c => c.Id == s5);
            var eSun = rt.Suns.FirstOrDefault(s => s.Id == se.Id);
            Log($"[kinds e] after click ({I(pE.X)},{I(pE.Y)}): " + CoinState(rt, s5) + " " + SunState(rt, se.Id));
            Check("kinds e: earlier sun + later overlapping Silver coin real click selects the later-created coin",
                eCoin.Collected && !eSun.Collected && rt.Sun == bankSunBefore,
                $"sunCollected={eSun.Collected} coinCollected={eCoin.Collected}");

            var collectedCoins = rt.Coins.Where(c => c.Collected).ToList();
            var collectedSuns = rt.Suns.Where(s => s.Collected).ToList();
            var pendingCoinValue = collectedCoins.Sum(c => c.Value);
            var pendingSunValue = collectedSuns.Sum(s => s.Value);
            Log($"[kinds] pending immediately after clicks: coins=[{string.Join(";", collectedCoins.Select(c => c.Id + ":" + c.Kind + ":" + c.Value))}] suns=[{string.Join(";", collectedSuns.Select(s => s.Id + ":" + s.Value))}] wallet={rt.WalletCoins} sun={rt.Sun}/{bankSunBefore}");
            Check("kinds: before flights settle nothing is credited early and the exact pending sets are Gold(5)+2 Diamonds(200)+Silver(1)=206 and suns 50+25=75",
                collectedCoins.Count == 4 && pendingCoinValue == 206 && collectedSuns.Count == 2 && pendingSunValue == 75 &&
                rt.WalletCoins == 0 && rt.Sun == bankSunBefore && rt.CoinsCollected == 0,
                $"pendingCoins={collectedCoins.Count}/{pendingCoinValue} pendingSuns={collectedSuns.Count}/{pendingSunValue} wallet={rt.WalletCoins} sun={rt.Sun}/{bankSunBefore}");
            var guard = 0;
            while (guard++ < 500 && (rt.Coins.Any(c => c.Collected) || rt.Suns.Any(s => s.Collected))) rt.Step();
            await Frames(2);
            var disk = UserProfileStore.LoadOrCreate();
            Log($"[kinds] after arrival steps={guard}: wallet={rt.WalletCoins} earned={rt.CoinsEarnedTotal} collected={rt.CoinsCollected} levelCoins={rt.LevelCoinsCollected} diamonds={rt.DiamondsCollected} sun={rt.Sun}/{bankSunBefore} disk={disk.Coins}/{disk.CoinsEarnedTotal} coins=[{string.Join(";", rt.Coins.Select(c => c.Id + ":" + c.Kind + ":" + c.Collected))}] suns=[{string.Join(";", rt.Suns.Select(s => s.Id + ":" + s.Value + ":" + s.Collected))}]");
            Check("kinds: collected Diamond/Gold/Silver finish bank flight and credit exactly once (wallet 0->206, earned 206, disk 206; counters coins 206, level 2, diamonds 2)",
                rt.WalletCoins == 206 && rt.CoinsEarnedTotal == 206 && disk.Coins == 206 && disk.CoinsEarnedTotal == 206 &&
                rt.CoinsCollected == 206 && rt.LevelCoinsCollected == 2 && rt.DiamondsCollected == 2 &&
                !rt.Coins.Any(c => c.Collected),
                $"wallet={rt.WalletCoins} earned={rt.CoinsEarnedTotal} disk={disk.Coins}/{disk.CoinsEarnedTotal} collected={rt.CoinsCollected} level={rt.LevelCoinsCollected} diamonds={rt.DiamondsCollected} stillCollected={rt.Coins.Count(c => c.Collected)}");
            Check("kinds: collected suns finish their flight and add sun money exactly once (+75), none still Collected",
                rt.Sun == bankSunBefore + 75 && !rt.Suns.Any(s => s.Collected),
                $"sun={rt.Sun} before={bankSunBefore} expected={bankSunBefore + 75} stillCollected={rt.Suns.Count(s => s.Collected)}");
            var bottomCoinIds = new[] { s2, s4 };
            var bottomSunIds = new[] { sc0.Id, se.Id };
            Check("kinds: all and only the unselected bottom coins (Silver s2,s4) and earlier suns (25,25) remain, untouched and uncollected",
                rt.Coins.Count == 2 && rt.Coins.All(c => !c.Collected && c.Kind == CoinKind.Silver) &&
                bottomCoinIds.All(id => rt.Coins.Any(c => c.Id == id)) && rt.Suns.Count == 2 &&
                rt.Suns.All(s => !s.Collected && s.Value == 25 && s.FadeTicks == 0) &&
                bottomSunIds.All(id => rt.Suns.Any(s => s.Id == id)),
                $"coins=[{string.Join(";", rt.Coins.Select(c => c.Id + ":" + c.Kind + ":" + c.Collected))}] suns=[{string.Join(";", rt.Suns.Select(s => s.Id + ":" + s.Value + ":" + s.Collected))}]");
        }
        finally
        {
            await FreeScene(lv);
        }
    }

    // ------------------------------------------------------------------ cross-type visual == click
    private async Task RunCrossTypeVisualAsync(bool capture)
    {
        await RunCrossTypeVisualCaseAsync("cross-silver-then-sun", sunLater: true, "cross_silver_then_sun", capture);
        await RunCrossTypeVisualCaseAsync("cross-sun-then-silver", sunLater: false, "cross_sun_then_silver", capture);
    }

    private async Task RunCrossTypeVisualCaseAsync(string tag, bool sunLater, string profileName, bool capture)
    {
        var profile = WriteProfile(profileName, 0);
        var (lv, rt) = await NewBattleScene(profile);
        try
        {
            var shared = Raw(lv, "_coinLayer") as Node2D;
            var sunAlias = Raw(lv, "_sunLayer") as Node2D;
            var entityRoot = Raw(lv, "_entityRoot") as Node2D;
            var hud = Raw(lv, "_hudLayer") as CanvasItem;
            var tooltip = Raw(lv, "_tooltipLayer") as CanvasItem;
            var overlay = Raw(lv, "_overlayLayer") as CanvasItem;
            var sharedOk = shared != null && sunAlias != null && ReferenceEquals(shared, sunAlias) &&
                           shared.Name.ToString() == "PunctuationLayer" && shared.GetParent() == entityRoot &&
                           shared.ZIndex == LevelLayerZ.PunctuationRelative && shared.ZAsRelative && entityRoot != null &&
                           entityRoot.ZIndex == LevelLayerZ.EntityRoot && entityRoot.GetParent() == lv &&
                           hud != null && hud.ZIndex == LevelLayerZ.Hud && tooltip != null && tooltip.ZIndex == LevelLayerZ.Tooltip &&
                           overlay != null && overlay.ZIndex == LevelLayerZ.Overlay &&
                           entityRoot.ZIndex + shared.ZIndex > hud.ZIndex &&
                           entityRoot.ZIndex + shared.ZIndex < tooltip.ZIndex;
            Check(tag + ": _sunLayer/_coinLayer both alias the single PunctuationLayer under EntityRoot at LevelLayerZ.PunctuationRelative (r120 TopUi+7); HUD/Tooltip/Overlay use LevelLayerZ", 
                sharedOk,
                $"sameFieldRef={ReferenceEquals(shared, sunAlias)} name={shared?.Name} parent={(shared?.GetParent() == entityRoot ? "EntityRoot" : shared?.GetParent()?.Name.ToString())} layerZ={shared?.ZIndex} entityZ={entityRoot?.ZIndex} hudZ={hud?.ZIndex} tooltipZ={tooltip?.ZIndex} overlayZ={overlay?.ZIndex}");
            var sunsBefore = rt.Suns.Count;
            int coinId;
            if (sunLater)
            {
                // Both spawn before any frame: SyncSunViews runs before SyncCoinViews, so the
                // layer sort (not insertion timing) must put the later sun above the coin.
                coinId = rt.SpawnCoinForTest(CoinKind.Silver, 600, 418);
                rt.SpawnSun(25, 620f, 440f);
            }
            else
            {
                rt.SpawnSun(25, 240f, 460f);
                coinId = rt.SpawnCoinForTest(CoinKind.Silver, 220, 438);
            }
            var sunId = rt.Suns[^1].Id;
            await Frames(2);
            var coinToken = rt.Coins.First(c => c.Id == coinId);
            var sunToken = rt.Suns.First(s => s.Id == sunId);
            var coinViews = Raw(lv, "_coinViews") as IDictionary;
            var sunViews = Raw(lv, "_sunViews") as IDictionary;
            var cv = coinViews != null && coinViews.Contains(coinId) ? coinViews[coinId] as CoinSprite : null;
            var sv = sunViews != null && sunViews.Contains(sunId) ? sunViews[sunId] as SunSprite : null;
            var children = shared == null ? Array.Empty<string>() : shared.GetChildren().Select(n => n.Name.ToString()).ToArray();
            var cvIdx = cv?.GetIndex() ?? -1;
            var svIdx = sv?.GetIndex() ?? -1;
            var point = new Vector2(coinToken.X + 30f, coinToken.Y + 30f);
            var bothHit = MoneyRectHit(in coinToken, point) && new Vector2(sunToken.X, sunToken.Y).DistanceTo(point) <= 34f;
            var topName = sunLater ? "Sun" + sunId : "Coin" + coinId;
            var expectedTop = sunLater ? "later-created Sun" : "later-created Silver coin";
            Check(tag + ": earlier " + (sunLater ? "Silver coin" : "Sun") + " then later " + (sunLater ? "Sun" : "Silver coin") + " share the exact centre and both are eligible real-click hits",
                rt.Suns.Count == sunsBefore + 1 && rt.Coins.Count == 1 && bothHit && coinToken.Kind == CoinKind.Silver &&
                MathF.Abs(coinToken.X + 30f - sunToken.X) < 0.001f && MathF.Abs(coinToken.Y + 30f - sunToken.Y) < 0.001f,
                $"coin={CoinState(rt, coinId)} sun={SunState(rt, sunId)} centre=({I(point.X)},{I(point.Y)}) coinHit={MoneyRectHit(in coinToken, point)} sunDist={I(new Vector2(sunToken.X, sunToken.Y).DistanceTo(point))}");
            var topIdx = sunLater ? svIdx : cvIdx;
            var bottomIdx = sunLater ? cvIdx : svIdx;
            var visualOk = cv != null && sv != null && ReferenceEquals(cv.GetParent(), shared) && ReferenceEquals(sv.GetParent(), shared) &&
                           cv.ZIndex == 0 && sv.ZIndex == 0 && cv.ZAsRelative && sv.ZAsRelative && topIdx > bottomIdx &&
                           topIdx >= 0 && topIdx < children.Length && children[topIdx] == topName;
            Check(tag + ": visual stack — both live views are equal-z0 direct siblings of PunctuationLayer and " + expectedTop + " is the later (painted-on-top) child",
                visualOk,
                $"coinParent={(cv?.GetParent() == shared ? "shared" : cv?.GetParent()?.Name.ToString())} sunParent={(sv?.GetParent() == shared ? "shared" : sv?.GetParent()?.Name.ToString())} coinZ={cv?.ZIndex} sunZ={sv?.ZIndex} coinIdx={cvIdx} sunIdx={svIdx} children=[{string.Join(",", children)}]");
            if (capture) await Capture(tag + "-before-click.png");
            var actionsBefore = rt.ResumeActionCount;
            await Click(point, 2);
            var coinAfter = rt.Coins.FirstOrDefault(c => c.Id == coinId);
            var sunAfter = rt.Suns.FirstOrDefault(s => s.Id == sunId);
            var coinPresent = rt.Coins.Any(c => c.Id == coinId);
            var sunPresent = rt.Suns.Any(s => s.Id == sunId);
            var actionsAfter = rt.ResumeActionCount;
            var chosen = sunLater
                ? sunPresent && sunAfter.Collected && coinPresent && !coinAfter.Collected
                : coinPresent && coinAfter.Collected && sunPresent && !sunAfter.Collected;
            Log($"[{tag}] after real click centre=({I(point.X)},{I(point.Y)}) " + CoinState(rt, coinId) + " " + SunState(rt, sunId) + $" actions={actionsBefore}->{actionsAfter} wallet={rt.WalletCoins} sun={rt.Sun} coinsCollected={rt.CoinsCollected}");
            Check(tag + ": real viewport click at the common centre collects the visually top " + expectedTop + " and leaves the covered earlier token uncollected",
                chosen && actionsAfter == actionsBefore + 1,
                $"coin=({CoinState(rt, coinId)}) sun=({SunState(rt, sunId)}) actions={actionsBefore}->{actionsAfter}");
            Check(tag + ": the click credits nothing yet (wallet 0, Sun bank 150, CoinsCollected 0)",
                rt.WalletCoins == 0 && rt.Sun == 150 && rt.CoinsCollected == 0,
                $"wallet={rt.WalletCoins} sun={rt.Sun} coinsCollected={rt.CoinsCollected}");
            for (var k = 0; k < 20; k++) rt.Step();
            await Frames(2);
            if (sunLater)
            {
                var topNow = rt.Suns.FirstOrDefault(s => s.Id == sunId);
                var bottomNow = rt.Coins.FirstOrDefault(c => c.Id == coinId);
                var topPresent = rt.Suns.Any(s => s.Id == sunId);
                var bottomPresent = rt.Coins.Any(c => c.Id == coinId);
                Log($"[{tag}] after 20 ticks: " + CoinState(rt, coinId) + " " + SunState(rt, sunId));
                Check(tag + ": after 20 runtime ticks the chosen later Sun is in bank flight toward (45,30), still Collected; the covered earlier Silver stays present, uncollected and unfaded",
                    topPresent && topNow.Collected && topNow.X < sunToken.X - 1f && topNow.Y < sunToken.Y - 1f &&
                    bottomPresent && bottomNow.Kind == CoinKind.Silver && !bottomNow.Collected && bottomNow.FadeTicks == 0,
                    $"sunNow=({I(topNow.X)},{I(topNow.Y)}) collected={topNow.Collected}; coinNow=({I(bottomNow.X)},{I(bottomNow.Y)}) collected={bottomNow.Collected} fade={bottomNow.FadeTicks} present={bottomPresent}");
                if (capture) await Capture(tag + "-after-click-flight.png");
                var ticks = 20;
                while (rt.Suns.Any(s => s.Collected) && ticks++ < 600) rt.Step();
                await Frames(2);
                var disk = UserProfileStore.LoadOrCreate();
                var bottomFinal = rt.Coins.FirstOrDefault(c => c.Id == coinId);
                var bottomFinalPresent = rt.Coins.Any(c => c.Id == coinId);
                Log($"[{tag}] arrival ticks={ticks}: wallet={rt.WalletCoins} sun={rt.Sun} coinsCollected={rt.CoinsCollected} coins=[{string.Join(";", rt.Coins.Select(c => c.Id + ":" + c.Kind + ":" + c.Collected))}] suns={rt.Suns.Count} disk={disk.Coins}/{disk.CoinsEarnedTotal}");
                Check(tag + ": later Sun finishes its flight to the bank (+25: Sun 150→175, then removed) while earlier Silver stays retained, uncollected, wallet/disk still 0",
                    rt.Sun == 175 && rt.Suns.Count == 0 && bottomFinalPresent && bottomFinal.Kind == CoinKind.Silver &&
                    !bottomFinal.Collected && bottomFinal.FadeTicks == 0 && rt.Coins.Count == 1 &&
                    rt.WalletCoins == 0 && rt.CoinsCollected == 0 && disk.Coins == 0 && disk.CoinsEarnedTotal == 0,
                    $"sun={rt.Sun} suns={rt.Suns.Count} coin=({CoinState(rt, coinId)}) coins={rt.Coins.Count} wallet={rt.WalletCoins} disk={disk.Coins}/{disk.CoinsEarnedTotal}");
                if (capture) await Capture(tag + "-after-arrival-loser-remains.png");
            }
            else
            {
                var topNow = rt.Coins.FirstOrDefault(c => c.Id == coinId);
                var bottomNow = rt.Suns.FirstOrDefault(s => s.Id == sunId);
                var topPresent = rt.Coins.Any(c => c.Id == coinId);
                var bottomPresent = rt.Suns.Any(s => s.Id == sunId);
                Log($"[{tag}] after 20 ticks: " + CoinState(rt, coinId) + " " + SunState(rt, sunId));
                Check(tag + ": after 20 runtime ticks the chosen later Silver coin is in bank flight toward (39,558), still Collected; the covered earlier Sun stays present, uncollected and unfaded",
                    topPresent && topNow.Collected && topNow.X < coinToken.X - 1f && topNow.Y > coinToken.Y + 1f &&
                    bottomPresent && bottomNow.Value == 25 && !bottomNow.Collected && bottomNow.FadeTicks == 0,
                    $"coinNow=({I(topNow.X)},{I(topNow.Y)}) collected={topNow.Collected}; sunNow=({I(bottomNow.X)},{I(bottomNow.Y)}) collected={bottomNow.Collected} fade={bottomNow.FadeTicks} present={bottomPresent}");
                if (capture) await Capture(tag + "-after-click-flight.png");
                var ticks = 20;
                while (rt.Coins.Any(c => c.Collected) && ticks++ < 600) rt.Step();
                await Frames(2);
                var disk = UserProfileStore.LoadOrCreate();
                var bottomFinal = rt.Suns.FirstOrDefault(s => s.Id == sunId);
                var bottomFinalPresent = rt.Suns.Any(s => s.Id == sunId);
                Log($"[{tag}] arrival ticks={ticks}: wallet={rt.WalletCoins} earned={rt.CoinsEarnedTotal} coinsCollected={rt.CoinsCollected} coins={rt.Coins.Count} suns=[{string.Join(";", rt.Suns.Select(s => s.Id + ":" + s.Value + ":" + s.Collected))}] sunBank={rt.Sun} disk={disk.Coins}/{disk.CoinsEarnedTotal}");
                Check(tag + ": later Silver finishes its flight to the bank (+1: wallet 0→1, earned/disk 1) while earlier Sun stays retained, uncollected, value25; Sun bank stays150",
                    rt.WalletCoins == 1 && rt.CoinsEarnedTotal == 1 && rt.CoinsCollected == 1 && rt.LevelCoinsCollected == 1 &&
                    rt.DiamondsCollected == 0 && disk.Coins == 1 && disk.CoinsEarnedTotal == 1 && rt.Coins.Count == 0 &&
                    bottomFinalPresent && bottomFinal.Value == 25 && !bottomFinal.Collected && bottomFinal.FadeTicks == 0 &&
                    rt.Suns.Count == 1 && rt.Sun == 150,
                    $"wallet={rt.WalletCoins} earned={rt.CoinsEarnedTotal} collected={rt.CoinsCollected} level={rt.LevelCoinsCollected} disk={disk.Coins}/{disk.CoinsEarnedTotal} sun=({SunState(rt, sunId)}) sunBank={rt.Sun}");
                if (capture) await Capture(tag + "-after-arrival-loser-remains.png");
            }
        }
        finally
        {
            await FreeScene(lv);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            var sig1 = await RunOverlapMoneyScenarioAsync("run1", "overlap_run1", capture: true);
            var sig2 = await RunOverlapMoneyScenarioAsync("run2", "overlap_run2", capture: false);
            Check("same-seed: two fresh isolated LevelScene runs (seed 20261213) produce an identical overlap-click signature (chosen coin, flight positions, RNG checkpoints, final wallet/disk)",
                sig1.Length > 0 && sig1 == sig2,
                sig1 == sig2 ? "run1 and run2 signatures are byte-identical" : "run1=" + sig1 + " run2=" + sig2);
            await RunKindMatrixAsync();
            await RunCrossTypeVisualAsync(capture: true);
        }
        catch (Exception ex)
        {
            _fails++;
            Log("EXCEPTION " + ex);
            GD.PrintErr("R72COIN EXCEPTION " + ex);
        }
        Engine.TimeScale = 1;
        var summary = "R72COIN SUMMARY checks=" + _checks + " pass=" + (_checks - _fails) + " fail=" + _fails;
        Log(summary);
        try { File.WriteAllText(Path.Combine(_out, "summary.txt"), summary + "\n" + string.Join("\n", _lines) + "\n"); } catch { }
        GetTree().Paused = false;
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }
}
