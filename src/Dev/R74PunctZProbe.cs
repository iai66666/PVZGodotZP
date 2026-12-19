using System;
using System.Collections;
using System.Collections.Generic;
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
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r74 live-window probe for the residual R73-V1-01 defect: collected Sun/Diamond reanim
/// children promoted themselves to relative ZIndex=1, painting above later-created standing
/// punctuation in the shared PunctuationLayer. This probe lives only in the r74 frozen copy.
/// It drives real LevelScene/LevelRuntime with viewport pointer events and reads real 800x600
/// window frames. Pixel occlusion is an independent oracle: the same frozen frame is captured
/// with neither/both/one of the two live views hidden, and every overlapping pixel where the
/// combined frame equals one standalone view is counted as that view being painted on top.
/// </summary>
public partial class R74PunctZProbe : Node
{
    private enum PKind { Silver, Gold, Diamond, Sun }

    private sealed class Scenario
    {
        public string Name = "";
        public PKind Early = PKind.Sun, Late = PKind.Silver;
        public int EarlyValue = 25, LateValue = 25;
        public float EarlyX, EarlyY, LateX, LateY, ClickX, ClickY;
        public bool ClickEarly = true;
        public bool WaitLateLanded;
    }

    private sealed class OccStats
    {
        // Strong overlap = both standalone views change the pixel by more than ContrastThreshold
        // (8/255 on at least one channel) versus the punctuation-free background frame.
        public int EarlyVisible, LateVisible, Both;
        public int EarlyTopPx, LateTopPx, TiePx, EarlyDecisivePx, LateDecisivePx;
        public double EarlyModelAbs, LateModelAbs;
        public int EMinX = int.MaxValue, EMaxX = -1, EMinY = int.MaxValue, EMaxY = -1;
        public int LMinX = int.MaxValue, LMaxX = -1, LMinY = int.MaxValue, LMaxY = -1;

        public double EarlyModelMean => Both > 0 ? EarlyModelAbs / Both : double.NaN;
        public double LateModelMean => Both > 0 ? LateModelAbs / Both : double.NaN;
        // The later-created view is the top only if the late-on-top model fits clearly better
        // overall AND there is no overlap pixel that is decisive evidence for the opposite order
        // (opposite model almost exact, late-top model off by >8 RGB units). The decisive test
        // catches mixed layering, e.g. a collected Diamond's parent glow below a later coin but
        // its Z-promoted reanim child above that coin.
        public bool LateTopClear => Both > 0 && LateModelAbs < EarlyModelAbs && LateDecisivePx > 0 &&
                                    EarlyDecisivePx * 100 <= Both;
        public bool EarlyTopClear => Both > 0 && EarlyModelAbs < LateModelAbs && EarlyDecisivePx > 0 &&
                                     LateDecisivePx * 100 <= Both;

        public string Box(int x0, int x1, int y0, int y1) =>
            x1 < 0 ? "none" : "(" + x0 + "," + y0 + ")-(" + x1 + "," + y1 + ")";

        public override string ToString() =>
            "strongOverlapPx=" + Both + " earlyVisiblePx=" + EarlyVisible + " lateVisiblePx=" + LateVisible +
            " lateModelMeanAbsErr=" + LateModelMean.ToString("F3") + " earlyModelMeanAbsErr=" + EarlyModelMean.ToString("F3") +
            " lateModelWinPx=" + LateTopPx + " earlyModelWinPx=" + EarlyTopPx + " tiePx=" + TiePx +
            " lateDecisivePx=" + LateDecisivePx + " earlyDecisivePx=" + EarlyDecisivePx +
            " earlyBox=" + Box(EMinX, EMaxX, EMinY, EMaxY) + " lateBox=" + Box(LMinX, LMaxX, LMinY, LMaxY);
    }

    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const uint FixedSeed = 20261213u;
    private string _out = ".";
    private string _case = "all";
    private int _checks;
    private int _fails;
    private readonly List<string> _lines = new();

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
            else if (a.StartsWith("--case=", StringComparison.Ordinal)) _case = a[7..];
        }
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        GD.Print("R74Z BEGIN case=" + _case + " display=" + DisplayServer.GetName() + " window=" + DisplayServer.WindowGetSize() + " out=" + _out);
        _ = RunAsync();
    }

    private void Log(string s) { _lines.Add(s); GD.Print("R74Z " + s); }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        var line = (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        _lines.Add(line);
        GD.Print("R74Z " + line);
        if (!ok) GD.PrintErr("R74Z FAIL " + name + " | " + detail);
    }

    private static object? Raw(object o, string name) =>
        o.GetType().GetField(name, Flags)?.GetValue(o);

    private static T Field<T>(object o, string name) where T : class =>
        (T)(Raw(o, name) ?? throw new Exception("missing/null field " + name));

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Real viewport pointer sequence: hover, left press, release, settle frames.</summary>
    private async Task Click(Vector2 p, int settle = 2)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = p, GlobalPosition = p });
        await Frames(1);
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left
        });
        await Frames(2);
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = p, GlobalPosition = p, ButtonIndex = MouseButton.Left, Pressed = false
        });
        await Frames(settle);
    }

    private async Task<Image> GrabAsync()
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("null viewport image");
        if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        return img;
    }

    private void SaveWindow(Image img, string fileName)
    {
        var path = Path.Combine(_out, fileName);
        var err = img.SavePng(path);
        Check("window frame " + fileName + " non-headless 800x600",
            err == Error.Ok && img.GetWidth() == 800 && img.GetHeight() == 600 && DisplayServer.GetName() != "headless",
            "err=" + err + " size=" + img.GetWidth() + "x" + img.GetHeight() + " display=" + DisplayServer.GetName() + " path=" + path);
        Log("SHOT " + path);
    }

    private string WriteProfile(string name, int wallet)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var obj = new Dictionary<string, object?>
        {
            ["Name"] = "R74PunctZProbe",
            ["Language"] = "en",
            ["Level"] = 1,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
            ["Coins"] = wallet,
            ["CoinsEarnedTotal"] = wallet,
            ["DidntPurchasePacketUpgrade"] = 0,
        };
        var path = Path.Combine(_out, "profiles", name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(obj));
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

    // ------------------------------------------------------------------ token/view helpers

    private static string KindLabel(PKind k) => k switch
    {
        PKind.Silver => "Silver",
        PKind.Gold => "Gold",
        PKind.Diamond => "Diamond",
        _ => "Sun",
    };

    private static string ViewName(PKind k, int id) => (k == PKind.Sun ? "Sun" : "Coin") + id;

    private static int SpawnToken(LevelRuntime rt, PKind kind, int value, float x, float y)
    {
        switch (kind)
        {
            case PKind.Sun:
                rt.SpawnSun(value, x, y);
                return rt.Suns[^1].Id;
            case PKind.Silver:
                return rt.SpawnCoinForTest(CoinKind.Silver, (int)MathF.Round(x), (int)MathF.Round(y));
            case PKind.Gold:
                return rt.SpawnCoinForTest(CoinKind.Gold, (int)MathF.Round(x), (int)MathF.Round(y));
            default:
                return rt.SpawnCoinForTest(CoinKind.Diamond, (int)MathF.Round(x), (int)MathF.Round(y));
        }
    }

    private static SunToken? FindSun(LevelRuntime rt, int id)
    {
        foreach (var s in rt.Suns) if (s.Id == id) return s;
        return null;
    }

    private static CoinToken? FindCoin(LevelRuntime rt, int id)
    {
        foreach (var c in rt.Coins) if (c.Id == id) return c;
        return null;
    }

    private static Node2D? GetView(LevelScene lv, PKind kind, int id)
    {
        var table = Raw(lv, kind == PKind.Sun ? "_sunViews" : "_coinViews") as IDictionary;
        return table != null && table.Contains(id) ? table[id] as Node2D : null;
    }

    private static ReanimPlayer? GetPlayer(Node2D? view) => view switch
    {
        SunSprite s => s.Player,
        CoinSprite c => c.Player,
        _ => null,
    };

    private static long? DrawOrderOf(LevelRuntime rt, PKind kind, int id)
    {
        if (kind == PKind.Sun) { var s = FindSun(rt, id); return s?.DrawOrder; }
        var c = FindCoin(rt, id);
        return c?.DrawOrder;
    }

    private static bool ExistsToken(LevelRuntime rt, PKind kind, int id) =>
        kind == PKind.Sun ? FindSun(rt, id).HasValue : FindCoin(rt, id).HasValue;

    private static bool IsCollected(LevelRuntime rt, PKind kind, int id)
    {
        if (kind == PKind.Sun) return FindSun(rt, id)?.Collected ?? false;
        return FindCoin(rt, id)?.Collected ?? false;
    }

    private static bool HitTest(LevelRuntime rt, PKind kind, int id, Vector2 p)
    {
        if (kind == PKind.Sun)
        {
            var s = FindSun(rt, id);
            if (s is not { } sun || sun.Collected || sun.FadeTicks > 0) return false;
            return new Vector2(sun.X, sun.Y).DistanceTo(p) <= 34f;
        }
        var c = FindCoin(rt, id);
        if (c is not { } coin || coin.Collected) return false;
        return p.X >= coin.X && p.X < coin.X + 60f && p.Y >= coin.Y && p.Y < coin.Y + 60f;
    }

    private static string TokenText(LevelRuntime rt, PKind kind, int id)
    {
        if (kind == PKind.Sun)
        {
            var s = FindSun(rt, id);
            return s is { } sun
                ? "sun" + id + "{value=" + sun.Value + ",pos=(" + sun.X.ToString("F2") + "," + sun.Y.ToString("F2") + "),collected=" + sun.Collected + ",scale=" + sun.Scale.ToString("F3") + ",age=" + sun.Age + ",draw=" + sun.DrawOrder + "}"
                : "sun" + id + ":absent";
        }
        var c = FindCoin(rt, id);
        return c is { } coin
            ? "coin" + id + "{" + coin.Kind + ",value=" + coin.Value + ",pos=(" + coin.X.ToString("F2") + "," + coin.Y.ToString("F2") + "),collected=" + coin.Collected + ",hitGround=" + coin.HitGround + ",scale=" + coin.Scale.ToString("F3") + ",fade=" + coin.FadeTicks + ",draw=" + coin.DrawOrder + "}"
            : "coin" + id + ":absent";
    }

    private static string ChildrenNames(Node? layer)
    {
        if (layer == null) return "<null>";
        return string.Join(",", layer.GetChildren().Where(c => !c.IsQueuedForDeletion()).Select(c => c.Name.ToString()));
    }

    private static int CoinWalletValue(PKind kind) => kind switch
    {
        PKind.Silver => 1,
        PKind.Gold => 5,
        PKind.Diamond => 100,
        _ => 0,
    };

    // ------------------------------------------------------------------ independent pixel occlusion oracle

    private static int MaxDiff(byte[] a, byte[] b, int i)
    {
        var m = 0;
        for (var k = 0; k < 4; k++)
        {
            var d = Math.Abs(a[i + k] - b[i + k]);
            if (d > m) m = d;
        }
        return m;
    }

    private static OccStats Analyze(Image bg, Image earlyOnly, Image lateOnly, Image both)
    {
        const double contrastThreshold = 8.0;
        var st = new OccStats();
        var w = bg.GetWidth();
        var h = bg.GetHeight();
        var bgD = bg.GetData();
        var eD = earlyOnly.GetData();
        var lD = lateOnly.GetData();
        var cD = both.GetData();
        for (var y = 0; y < h; y++)
        {
            var row = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var i = row + x * 4;
                var ev = MaxDiff(bgD, eD, i) > 1;
                var lv = MaxDiff(bgD, lD, i) > 1;
                if (ev)
                {
                    st.EarlyVisible++;
                    if (x < st.EMinX) st.EMinX = x;
                    if (x > st.EMaxX) st.EMaxX = x;
                    if (y < st.EMinY) st.EMinY = y;
                    if (y > st.EMaxY) st.EMaxY = y;
                }
                if (lv)
                {
                    st.LateVisible++;
                    if (x < st.LMinX) st.LMinX = x;
                    if (x > st.LMaxX) st.LMaxX = x;
                    if (y < st.LMinY) st.LMinY = y;
                    if (y > st.LMaxY) st.LMaxY = y;
                }
                if (MaxDiff(bgD, eD, i) <= contrastThreshold || MaxDiff(bgD, lD, i) <= contrastThreshold) continue;
                st.Both++;

                // Both views are translucent sprites, so the top one may be seen through the
                // bottom one. Fit the two possible normal-alpha compositing models per pixel:
                //   late on top:  both = lateOnly + (1-a_late) * (earlyOnly - bg)
                //   early on top: both = earlyOnly + (1-a_early) * (lateOnly - bg)
                // The single scalar (1-alpha) is projected onto [0,1] by least squares per pixel;
                // the model with the smaller absolute RGB residual explains that pixel's top.
                double numLate = 0, denLate = 0, numEarly = 0, denEarly = 0;
                for (var c = 0; c < 3; c++)
                {
                    double g = bgD[i + c], e = eD[i + c], l = lD[i + c], b = cD[i + c];
                    numLate += (b - l) * (e - g);
                    denLate += (e - g) * (e - g);
                    numEarly += (b - e) * (l - g);
                    denEarly += (l - g) * (l - g);
                }
                var s = denLate > 1e-9 ? Math.Clamp(numLate / denLate, 0.0, 1.0) : 0.0;
                var t = denEarly > 1e-9 ? Math.Clamp(numEarly / denEarly, 0.0, 1.0) : 0.0;
                double absLate = 0, absEarly = 0;
                for (var c = 0; c < 3; c++)
                {
                    double g = bgD[i + c], e = eD[i + c], l = lD[i + c], b = cD[i + c];
                    absLate += Math.Abs(b - (l + s * (e - g)));
                    absEarly += Math.Abs(b - (e + t * (l - g)));
                }
                st.LateModelAbs += absLate;
                st.EarlyModelAbs += absEarly;
                if (absLate + 0.01 < absEarly) st.LateTopPx++;
                else if (absEarly + 0.01 < absLate) st.EarlyTopPx++;
                else st.TiePx++;
                if (absLate <= 2.0 && absEarly > 8.0) st.LateDecisivePx++;
                if (absEarly <= 2.0 && absLate > 8.0) st.EarlyDecisivePx++;
            }
        }
        return st;
    }

    /// <summary>
    /// Freeze the real window frame and capture background, early-only, late-only and both
    /// (the returned combined frame is saved when saveAs is set). Temporarily hiding a view
    /// node only removes its quads from the frame; no runtime state or z is changed.
    /// </summary>
    private async Task<OccStats> OcclusionAsync(Node2D early, Node2D late, string tag, string? saveAs = null, Node2D? extraHide = null)
    {
        var prevE = early.Visible;
        var prevL = late.Visible;
        var prevX = extraHide?.Visible ?? false;
        try
        {
            if (extraHide != null) extraHide.Visible = false;
            early.Visible = false;
            late.Visible = false;
            var bg = await GrabAsync();
            early.Visible = true;
            late.Visible = false;
            var eo = await GrabAsync();
            early.Visible = false;
            late.Visible = true;
            var lo = await GrabAsync();
            early.Visible = true;
            late.Visible = true;
            var both = await GrabAsync();
            if (tag.StartsWith("sun25-silver-repro/", StringComparison.Ordinal))
            {
                var dbg = Path.Combine(_out, "debug");
                Directory.CreateDirectory(dbg);
                var dbgName = tag.Replace('/', '_');
                bg.SavePng(Path.Combine(dbg, dbgName + "-bg.png"));
                eo.SavePng(Path.Combine(dbg, dbgName + "-earlyOnly.png"));
                lo.SavePng(Path.Combine(dbg, dbgName + "-lateOnly.png"));
                both.SavePng(Path.Combine(dbg, dbgName + "-both.png"));
            }
            if (saveAs != null) SaveWindow(both, saveAs);
            var stats = Analyze(bg, eo, lo, both);
            Log("[" + tag + "] occlusion " + stats);
            return stats;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(early)) early.Visible = prevE;
            if (GodotObject.IsInstanceValid(late)) late.Visible = prevL;
            if (extraHide != null && GodotObject.IsInstanceValid(extraHide)) extraHide.Visible = prevX;
        }
    }

    private void CheckPixelTop(string tag, OccStats st, bool requireOverlap)
    {
        if (st.Both == 0 && !requireOverlap)
        {
            Log("[" + tag + "] no overlapping visible pixels at this frozen frame; pixel top not asserted (structural order still checked)");
            return;
        }
        var ok = st.LateTopClear;
        Check(tag + ": real-window pixel compositing — later/higher shared-DrawOrder view is painted above earlier view",
            ok, st.ToString());
    }

    // ------------------------------------------------------------------ live pixel probe

    private async Task RunScenarioAsync(Scenario sc)
    {
        var tag = sc.Name;
        var prefix = "r74-" + tag;
        var profile = WriteProfile("r74_" + tag, 0);
        var (lv, rt) = await NewBattleScene(profile);
        Node2D? earlyView = null;
        Node2D? lateView = null;
        try
        {
            Log("[" + tag + "] BEGIN " + KindLabel(sc.Early) + "(" + sc.EarlyValue + ")@" + sc.EarlyX + "," + sc.EarlyY + " then " + KindLabel(sc.Late) + "(" + sc.LateValue + ")@" + sc.LateX + "," + sc.LateY + " clickEarly=" + sc.ClickEarly + " waitLand=" + sc.WaitLateLanded);
            var startSun = rt.Sun;
            Check(tag + "/start: fresh real 1-1 Battle, empty punctuation lists, profile wallet 0 / Sun 150",
                rt.Phase == LevelPhase.Battle && rt.Coins.Count == 0 && rt.Suns.Count == 0 && rt.WalletCoins == 0 && rt.Sun == 150,
                "phase=" + rt.Phase + " coins=" + rt.Coins.Count + " suns=" + rt.Suns.Count + " wallet=" + rt.WalletCoins + " sun=" + rt.Sun);
            var layer = Raw(lv, "_coinLayer") as Node2D;
            var sunAlias = Raw(lv, "_sunLayer") as Node2D;
            Check(tag + "/layer: one shared PunctuationLayer at LevelLayerZ.PunctuationRelative under Pausable EntityRoot (LevelLayerZ.EntityRoot), effective TopUi+7",
                layer != null && ReferenceEquals(layer, sunAlias) && layer.Name.ToString() == "PunctuationLayer" && layer.GetParent() == Raw(lv, "_entityRoot") && layer.ZIndex == LevelLayerZ.PunctuationRelative && layer.ZAsRelative,
                "sameRef=" + ReferenceEquals(layer, sunAlias) + " layer=" + layer?.Name + " z=" + layer?.ZIndex);

            var earlyId = SpawnToken(rt, sc.Early, sc.EarlyValue, sc.EarlyX, sc.EarlyY);
            var lateId = SpawnToken(rt, sc.Late, sc.LateValue, sc.LateX, sc.LateY);
            await Frames(3);
            earlyView = GetView(lv, sc.Early, earlyId);
            lateView = GetView(lv, sc.Late, lateId);
            Check(tag + "/spawn: both views exist as live children of the shared layer, DrawOrder early < late",
                layer != null && earlyView != null && lateView != null && ReferenceEquals(earlyView.GetParent(), layer) && ReferenceEquals(lateView.GetParent(), layer) &&
                DrawOrderOf(rt, sc.Early, earlyId) < DrawOrderOf(rt, sc.Late, lateId),
                "early=" + TokenText(rt, sc.Early, earlyId) + " late=" + TokenText(rt, sc.Late, lateId) + " children=[" + ChildrenNames(layer) + "]");
            if (earlyView == null || lateView == null || layer == null) throw new Exception("missing views for " + tag);

            CheckLayerState(tag, lv, rt, sc, earlyId, lateId, "spawn");
            var earlyPlayer = GetPlayer(earlyView);
            var latePlayer = GetPlayer(lateView);
            Log("[" + tag + "/spawn] views early=" + earlyView.Name + " visible=" + earlyView.Visible + " z=" + earlyView.ZIndex + " playerVisible=" + earlyPlayer?.Visible + " playerZ=" + earlyPlayer?.ZIndex + "; late=" + lateView.Name + " visible=" + lateView.Visible + " z=" + lateView.ZIndex + " playerVisible=" + latePlayer?.Visible + " playerZ=" + latePlayer?.ZIndex + (lateView is CoinSprite cs0 ? " dollarFace=" + cs0.UsesDollarFace + " reanimVisible=" + cs0.ReanimVisible : ""));

            var pre = await OcclusionAsync(earlyView, lateView, tag + "/before-click", prefix + "-before-click.png");
            CheckPixelTop(tag + "/before-click", pre, false);

            if (sc.WaitLateLanded)
            {
                var landTicks = 0;
                while (landTicks < 400 && FindCoin(rt, lateId) is { HitGround: false })
                {
                    rt.Step(); landTicks++;
                    await Frames(1);
                }
                await Frames(2);
                var lc = FindCoin(rt, lateId);
                var lv2 = lateView as CoinSprite;
                Check(tag + "/landed: later coin reached HitGround and its visible spin reanim child is shown",
                    landTicks < 400 && lc is { HitGround: true, Collected: false } && lv2 != null && lv2.ReanimVisible && lv2.Player != null && lv2.Player.Visible && !lv2.UsesDollarFace && lv2.Player.ZIndex == 0,
                    "landTicks=" + landTicks + " " + TokenText(rt, PKind.Silver, lateId) + " reanimVisible=" + lv2?.ReanimVisible + " dollarFace=" + lv2?.UsesDollarFace + " childZ=" + lv2?.Player?.ZIndex);
                CheckLayerState(tag, lv, rt, sc, earlyId, lateId, "landed-" + landTicks);
                var preLand = await OcclusionAsync(earlyView, lateView, tag + "/before-click-landed", prefix + "-before-click-landed.png");
                CheckPixelTop(tag + "/before-click-landed", preLand, false);
            }

            Check(tag + "/pre-click: exactly the two spawned tokens remain, both uncollected; click point hits only the intended " + (sc.ClickEarly ? "earlier" : "later") + " token",
                rt.Suns.Count == (sc.Early == PKind.Sun ? 1 : 0) + (sc.Late == PKind.Sun ? 1 : 0) + 0 &&
                rt.Coins.Count == ((sc.Early != PKind.Sun) ? 1 : 0) + ((sc.Late != PKind.Sun) ? 1 : 0) &&
                !IsCollected(rt, sc.Early, earlyId) && !IsCollected(rt, sc.Late, lateId) &&
                (sc.ClickEarly
                    ? HitTest(rt, sc.Early, earlyId, new Vector2(sc.ClickX, sc.ClickY)) && !HitTest(rt, sc.Late, lateId, new Vector2(sc.ClickX, sc.ClickY))
                    : HitTest(rt, sc.Late, lateId, new Vector2(sc.ClickX, sc.ClickY))),
                "suns=" + rt.Suns.Count + " coins=" + rt.Coins.Count + " earlyHit=" + HitTest(rt, sc.Early, earlyId, new Vector2(sc.ClickX, sc.ClickY)) + " lateHit=" + HitTest(rt, sc.Late, lateId, new Vector2(sc.ClickX, sc.ClickY)) + " " + TokenText(rt, sc.Early, earlyId) + " " + TokenText(rt, sc.Late, lateId));

            var actionsBefore = rt.ResumeActionCount;
            await Click(new Vector2(sc.ClickX, sc.ClickY), 2);
            var targetIsEarly = sc.ClickEarly;
            var targetKind = targetIsEarly ? sc.Early : sc.Late;
            var targetId = targetIsEarly ? earlyId : lateId;
            var otherKind = targetIsEarly ? sc.Late : sc.Early;
            var otherId = targetIsEarly ? lateId : earlyId;
            Check(tag + "/click: real viewport click selects the intended token and credits nothing yet",
                IsCollected(rt, targetKind, targetId) && !IsCollected(rt, otherKind, otherId) && rt.WalletCoins == 0 && rt.CoinsCollected == 0 && rt.Sun == 150 && rt.ResumeActionCount == actionsBefore + 1,
                "target=" + TokenText(rt, targetKind, targetId) + " other=" + TokenText(rt, otherKind, otherId) + " wallet=" + rt.WalletCoins + " sun=" + rt.Sun + " actions=" + actionsBefore + "->" + rt.ResumeActionCount);
            CheckLayerState(tag, lv, rt, sc, earlyId, lateId, "after-click");
            var afterClick = await OcclusionAsync(earlyView, lateView, tag + "/after-click", prefix + "-after-click.png");
            CheckPixelTop(tag + "/after-click", afterClick, false);

            // tick 1..8: look for the first frozen flight frame in which the earlier and later views
            // visibly overlap. Structural z/order is asserted on every tick.
            var overlapTick = -1;
            OccStats? flightStats = null;
            var tick = 0;
            for (; tick < 8 && overlapTick < 0; tick++)
            {
                rt.Step();
                await Frames(1);
                if (!ExistsToken(rt, targetKind, targetId))
                {
                    Log("[" + tag + "/tick" + (tick + 1) + "] collected token already absent");
                    break;
                }
                CheckLayerState(tag, lv, rt, sc, earlyId, lateId, "tick" + (tick + 1));
                var st = await OcclusionAsync(earlyView, lateView, tag + "/tick" + (tick + 1), tick == 0 ? prefix + "-flight-tick1.png" : null);
                if (st.Both > 0)
                {
                    overlapTick = tick + 1;
                    flightStats = st;
                    if (sc.Name == "sun25-silver-repro")
                    {
                        var s1 = FindSun(rt, earlyId)!.Value;
                        var c1 = FindCoin(rt, lateId)!.Value;
                        Check("sun25-silver repro: after Step1 the collected earlier Sun centre (" + s1.X.ToString("F2") + "," + s1.Y.ToString("F2") + ") is inside later Silver 60x60 rect (" + c1.X.ToString("F2") + "," + c1.Y.ToString("F2") + ")+60 and its child Z did not change",
                            s1.X >= c1.X && s1.X < c1.X + 60f && s1.Y >= c1.Y && s1.Y < c1.Y + 60f && s1.Collected && !c1.Collected,
                            "sun=" + TokenText(rt, PKind.Sun, earlyId) + " silver=" + TokenText(rt, PKind.Silver, lateId));
                    }
                    if (tick > 0)
                    {
                        var shot = await GrabAsync();
                        SaveWindow(shot, prefix + "-flight-overlap-tick" + overlapTick + ".png");
                    }
                    break;
                }
            }
            if (flightStats == null)
            {
                Check(tag + "/flight: collected earlier/later views visibly overlap during flight (real window)", false,
                    "no pixel overlap in first " + Math.Max(tick, 1) + " tick(s); early=" + TokenText(rt, sc.Early, earlyId) + " late=" + TokenText(rt, sc.Late, lateId));
            }
            else
            {
                CheckPixelTop(tag + "/flight-tick" + overlapTick, flightStats, true);
            }

            if (sc.Name == "sun25-silver-repro")
            {
                Check("sun25-silver repro: the visible overlap already occurs at the first runtime tick after selecting the earlier Sun",
                    overlapTick == 1, "overlapTick=" + overlapTick);
            }

            // Continue the whole flight: every tick that still has both tokens must keep
            // [earlier, later] sibling order and all view/reanim child Z=0.
            var allOk = true;
            string lastBad = "";
            var extraSteps = 0;
            while (extraSteps < 600 && ExistsToken(rt, targetKind, targetId))
            {
                rt.Step(); extraSteps++;
                await Frames(1);
                if (ExistsToken(rt, targetKind, targetId))
                {
                    var ls = LayerState(lv, rt, sc, earlyId, lateId);
                    if (!ls.Ok) { allOk = false; lastBad = ls.Detail; }
                }
            }
            await Frames(2);
            var arrivalTicks = tick + extraSteps;
            Check(tag + "/flight-every-remaining-tick: shared layer order and relative Z=0 of both views and reanim children never change until arrival",
                allOk, "extraSteps=" + extraSteps + (lastBad.Length > 0 ? " lastBad=" + lastBad : "") + " children=[" + ChildrenNames(layer) + "]");

            var targetGone = !ExistsToken(rt, targetKind, targetId);
            var otherPresent = ExistsToken(rt, otherKind, otherId);
            var otherCollected = otherPresent && IsCollected(rt, otherKind, otherId);
            var targetValue = 0;
            if (targetKind == PKind.Sun) targetValue = targetIsEarly ? sc.EarlyValue : sc.LateValue;
            else targetValue = CoinWalletValue(targetKind);
            var expSun = targetKind == PKind.Sun ? 150 + targetValue : 150;
            var expWallet = targetKind == PKind.Sun ? 0 : targetValue;
            var expCoins = targetKind == PKind.Sun ? 0 : targetValue;
            var expDiam = targetKind == PKind.Diamond ? 1 : 0;
            var expLevelCoins = targetKind is PKind.Silver or PKind.Gold ? 1 : 0;
            var disk = UserProfileStore.LoadOrCreate();
            var otherViewAfter = GetView(lv, otherKind, otherId);
            var otherPlayerAfter = GetPlayer(otherViewAfter);
            Check(tag + "/arrival: flight completed at tick " + arrivalTicks + "; selected token credited exactly once and removed, later/earlier unselected token remains uncollected and unfaded",
                targetGone && otherPresent && !otherCollected &&
                rt.Sun == expSun && rt.WalletCoins == expWallet && rt.CoinsCollected == expCoins &&
                rt.DiamondsCollected == expDiam && rt.LevelCoinsCollected == expLevelCoins &&
                disk.Coins == expWallet && disk.CoinsEarnedTotal == expWallet &&
                otherViewAfter != null && ReferenceEquals(otherViewAfter.GetParent(), layer) &&
                otherViewAfter.ZIndex == 0 && otherPlayerAfter != null && otherPlayerAfter.ZIndex == 0 && otherPlayerAfter.ZAsRelative &&
                !rt.Coins.Any(c => c.Collected) && !rt.Suns.Any(s => s.Collected),
                "targetGone=" + targetGone + " other=" + TokenText(rt, otherKind, otherId) + " sun=" + rt.Sun + "/" + expSun + " wallet=" + rt.WalletCoins + "/" + expWallet + " coinsCollected=" + rt.CoinsCollected + "/" + expCoins + " diamonds=" + rt.DiamondsCollected + "/" + expDiam + " levelCoins=" + rt.LevelCoinsCollected + "/" + expLevelCoins + " disk=" + disk.Coins + "/" + disk.CoinsEarnedTotal + " children=[" + ChildrenNames(layer) + "] otherViewZ=" + otherViewAfter?.ZIndex + " otherChildZ=" + otherPlayerAfter?.ZIndex + " targetViewAfter=" + (GetView(lv, targetKind, targetId) == null ? "null" : "present"));

            var arrivedShot = await GrabAsync();
            SaveWindow(arrivedShot, prefix + "-arrived.png");
        }
        finally
        {
            await FreeScene(lv);
        }
    }

    private (bool Ok, string Detail) LayerState(LevelScene lv, LevelRuntime rt, Scenario sc, int earlyId, int lateId)
    {
        var layer = Raw(lv, "_coinLayer") as Node2D;
        var ev = GetView(lv, sc.Early, earlyId);
        var lv2 = GetView(lv, sc.Late, lateId);
        var ep = GetPlayer(ev);
        var lp = GetPlayer(lv2);
        var eo = DrawOrderOf(rt, sc.Early, earlyId);
        var lo = DrawOrderOf(rt, sc.Late, lateId);
        var ei = ev != null && GodotObject.IsInstanceValid(ev) ? ev.GetIndex() : -1;
        var li = lv2 != null && GodotObject.IsInstanceValid(lv2) ? lv2.GetIndex() : -1;
        var order = layer != null && ev != null && lv2 != null && ReferenceEquals(ev.GetParent(), layer) && ReferenceEquals(lv2.GetParent(), layer) &&
                    ei >= 0 && li > ei && eo.HasValue && lo.HasValue && eo.Value < lo.Value;
        var z = ev != null && lv2 != null && ev.ZIndex == 0 && lv2.ZIndex == 0 && ev.ZAsRelative && lv2.ZAsRelative &&
                ep != null && lp != null && ep.ZIndex == 0 && lp.ZIndex == 0 && ep.ZAsRelative && lp.ZAsRelative &&
                (ev is CoinSprite ec ? ec.Player?.GetIndex() == 0 : true) && (lv2 is CoinSprite lc2 ? lc2.Player?.GetIndex() == 0 : true);
        var detail = "children=[" + ChildrenNames(layer) + "] idxE=" + ei + " idxL=" + li + " drawE=" + eo + " drawL=" + lo +
                     " viewZ=(" + ev?.ZIndex + "," + lv2?.ZIndex + ") viewRel=(" + ev?.ZAsRelative + "," + lv2?.ZAsRelative + ")" +
                     " childZ=(" + ep?.ZIndex + "," + lp?.ZIndex + ") childRel=(" + ep?.ZAsRelative + "," + lp?.ZAsRelative + ")" +
                     " early=" + TokenText(rt, sc.Early, earlyId) + " late=" + TokenText(rt, sc.Late, lateId);
        return (order && z, detail);
    }

    private void CheckLayerState(string tag, LevelScene lv, LevelRuntime rt, Scenario sc, int earlyId, int lateId, string phase)
    {
        var s = LayerState(lv, rt, sc, earlyId, lateId);
        Check(tag + "/" + phase + ": earlier view index < later view index in shared PunctuationLayer; both view and reanim child Z stay relative 0",
            s.Ok, s.Detail);
    }

    // ------------------------------------------------------------------ three-way scenario

    private (bool Ok, string Detail) ThreeState(LevelScene lv, LevelRuntime rt, int oldId, int coinId, int newId)
    {
        var layer = Raw(lv, "_coinLayer") as Node2D;
        var oldV = GetView(lv, PKind.Sun, oldId) as SunSprite;
        var coinV = GetView(lv, PKind.Silver, coinId) as CoinSprite;
        var newV = GetView(lv, PKind.Sun, newId) as SunSprite;
        var oldP = oldV?.Player;
        var coinP = coinV?.Player;
        var newP = newV?.Player;
        var names = ChildrenNames(layer);
        var expected = "Sun" + oldId + ",Coin" + coinId + ",Sun" + newId;
        var idxOk = oldV != null && coinV != null && newV != null && oldV.GetIndex() == 0 && coinV.GetIndex() == 1 && newV.GetIndex() == 2;
        var zOk = oldV != null && coinV != null && newV != null && oldV.ZIndex == 0 && coinV.ZIndex == 0 && newV.ZIndex == 0 &&
                  oldP != null && coinP != null && newP != null && oldP.ZIndex == 0 && coinP.ZIndex == 0 && newP.ZIndex == 0 &&
                  oldP.ZAsRelative && coinP.ZAsRelative && newP.ZAsRelative && oldV.ZAsRelative && coinV.ZAsRelative && newV.ZAsRelative;
        var detail = "children=[" + names + "] expected=[" + expected + "] idxOk=" + idxOk +
                     " viewZ=(" + oldV?.ZIndex + "," + coinV?.ZIndex + "," + newV?.ZIndex + ")" +
                     " childZ=(" + oldP?.ZIndex + "," + coinP?.ZIndex + "," + newP?.ZIndex + ")" +
                     " old=" + TokenText(rt, PKind.Sun, oldId) + " coin=" + TokenText(rt, PKind.Silver, coinId) + " newSun=" + TokenText(rt, PKind.Sun, newId);
        return (names == expected && idxOk && zOk, detail);
    }

    private async Task RunThreeWayAsync()
    {
        var profile = WriteProfile("r74_three_way", 0);
        var (lv, rt) = await NewBattleScene(profile);
        SunSprite? oldView = null, newView = null;
        CoinSprite? coinView = null;
        try
        {
            rt.SpawnSun(25, 400f, 360f);
            var coinId = rt.SpawnCoinForTest(CoinKind.Silver, 340, 330);
            rt.SpawnSun(25, 410f, 320f);
            await Frames(3);
            var oldId = rt.Suns[0].Id;
            var newId = rt.Suns[1].Id;
            oldView = GetView(lv, PKind.Sun, oldId) as SunSprite;
            newView = GetView(lv, PKind.Sun, newId) as SunSprite;
            coinView = GetView(lv, PKind.Silver, coinId) as CoinSprite;
            var st0 = ThreeState(lv, rt, oldId, coinId, newId);
            Check("three-way/spawn: spawn order Sun25-old, Silver, Sun25-new yields shared children [SunOld,Coin,SunNew] by DrawOrder 1<2<3 and all children Z=0",
                st0.Ok, st0.Detail);
            var pre = await GrabAsync();
            SaveWindow(pre, "r74-three-way-before-click.png");

            var point = new Vector2(408f, 360f);
            Check("three-way/click-geometry: (408,360) is inside earlier Sun radius-34 hit circle, outside later Sun hit circle and outside Silver 60x60 hit rect",
                HitTest(rt, PKind.Sun, oldId, point) && !HitTest(rt, PKind.Sun, newId, point) && !HitTest(rt, PKind.Silver, coinId, point),
                "oldSunHit=" + HitTest(rt, PKind.Sun, oldId, point) + " newSunHit=" + HitTest(rt, PKind.Sun, newId, point) + " coinHit=" + HitTest(rt, PKind.Silver, coinId, point));

            await Click(point, 2);
            Check("three-way/click: real click collects the earliest, lowest-DrawOrder Sun only; middle Silver and newest Sun stay uncollected",
                IsCollected(rt, PKind.Sun, oldId) && !IsCollected(rt, PKind.Silver, coinId) && !IsCollected(rt, PKind.Sun, newId) && rt.WalletCoins == 0 && rt.CoinsCollected == 0 && rt.Sun == 150,
                TokenText(rt, PKind.Sun, oldId) + " " + TokenText(rt, PKind.Silver, coinId) + " " + TokenText(rt, PKind.Sun, newId));
            var st1 = ThreeState(lv, rt, oldId, coinId, newId);
            Check("three-way/after-click: layer order and all relative Z=0 unchanged", st1.Ok, st1.Detail);

            rt.Step();
            await Frames(2);
            var oldNow = FindSun(rt, oldId)!.Value;
            var coinNow = FindCoin(rt, coinId)!.Value;
            var newNow = FindSun(rt, newId)!.Value;
            Check("three-way/tick1: collected old Sun centre moved inside later standing Silver hit rect; new Sun is still standing at its own position",
                oldNow.X >= coinNow.X && oldNow.X < coinNow.X + 60f && oldNow.Y >= coinNow.Y && oldNow.Y < coinNow.Y + 60f &&
                newNow.X == 410f && newNow.Y == 320f && !newNow.Collected && !coinNow.Collected,
                "old=" + TokenText(rt, PKind.Sun, oldId) + " coin=" + TokenText(rt, PKind.Silver, coinId) + " new=" + TokenText(rt, PKind.Sun, newId));
            var st2 = ThreeState(lv, rt, oldId, coinId, newId);
            Check("three-way/tick1: flight keeps shared children [SunOld,Coin,SunNew] and all view/reanim children relative Z=0", st2.Ok, st2.Detail);

            if (oldView == null || newView == null || coinView == null) throw new Exception("three-way views missing");
            var oldVsNew = await OcclusionAsync(oldView, newView, "three-way/tick1 old-collected-vs-new-standing", "r74-three-way-flight1.png");
            CheckPixelTop("three-way/tick1 old-collected-vs-new-standing", oldVsNew, true);
            Check("three-way/tick1: newer higher-DrawOrder Sun is painted on top of the flying earlier Sun (real-window pixels)",
                oldVsNew.LateTopClear, oldVsNew.ToString());

            var oldVsCoin = await OcclusionAsync(oldView, coinView, "three-way/tick1 old-collected-vs-middle-coin (new Sun hidden)", "r74-three-way-flight1-new-sun-hidden.png", newView);
            CheckPixelTop("three-way/tick1 old-collected-vs-middle-coin (new Sun hidden)", oldVsCoin, true);
            Check("three-way/tick1: with the newer Sun temporarily hidden for the oracle, later Silver is painted above the flying earlier Sun (real-window pixels)",
                oldVsCoin.LateTopClear, oldVsCoin.ToString());

            var allOk = true;
            string lastBad = "";
            var ticks = 1;
            while (ticks < 600 && ExistsToken(rt, PKind.Sun, oldId))
            {
                rt.Step(); ticks++;
                await Frames(1);
                if (ExistsToken(rt, PKind.Sun, oldId))
                {
                    var s = ThreeState(lv, rt, oldId, coinId, newId);
                    if (!s.Ok) { allOk = false; lastBad = s.Detail; }
                }
            }
            await Frames(2);
            Check("three-way/flight-every-remaining-tick: [oldSun,Coin,newSun] order and relative Z=0 never change until old Sun arrives", allOk,
                "ticks=" + ticks + (lastBad.Length > 0 ? " lastBad=" + lastBad : "") + " " + ThreeState(lv, rt, oldId, coinId, newId).Detail);
            var namesAfter = ChildrenNames(Raw(lv, "_coinLayer") as Node2D);
            var disk = UserProfileStore.LoadOrCreate();
            Check("three-way/arrival: old Sun credited +25 and removed; later Silver and newer Sun remain uncollected in children [Coin,SunNew]; wallet/disk 0",
                !ExistsToken(rt, PKind.Sun, oldId) && ExistsToken(rt, PKind.Silver, coinId) && ExistsToken(rt, PKind.Sun, newId) &&
                !IsCollected(rt, PKind.Silver, coinId) && !IsCollected(rt, PKind.Sun, newId) &&
                rt.Sun == 175 && rt.WalletCoins == 0 && rt.CoinsCollected == 0 && disk.Coins == 0 && disk.CoinsEarnedTotal == 0 &&
                namesAfter == "Coin" + coinId + ",Sun" + newId,
                "names=[" + namesAfter + "] " + TokenText(rt, PKind.Sun, oldId) + " " + TokenText(rt, PKind.Silver, coinId) + " " + TokenText(rt, PKind.Sun, newId) + " sun=" + rt.Sun + " wallet=" + rt.WalletCoins + " disk=" + disk.Coins + "/" + disk.CoinsEarnedTotal);
            var shot = await GrabAsync();
            SaveWindow(shot, "r74-three-way-arrived.png");
        }
        finally
        {
            await FreeScene(lv);
        }
    }

    // ------------------------------------------------------------------ scenario list / entry

    private static List<Scenario> Scenarios() => new()
    {
        new Scenario { Name = "sun25-silver-repro", Early = PKind.Sun, EarlyValue = 25, EarlyX = 400, EarlyY = 360, Late = PKind.Silver, LateX = 340, LateY = 330, ClickX = 408, ClickY = 360, ClickEarly = true },
        new Scenario { Name = "silver-then-new-sun", Early = PKind.Silver, EarlyX = 600, EarlyY = 418, Late = PKind.Sun, LateValue = 25, LateX = 620, LateY = 440, ClickX = 620, ClickY = 440, ClickEarly = false },
        new Scenario { Name = "sun50-gold", Early = PKind.Sun, EarlyValue = 50, EarlyX = 400, EarlyY = 360, Late = PKind.Gold, LateX = 380, LateY = 340, ClickX = 432, ClickY = 360, ClickEarly = true },
        new Scenario { Name = "sun15-gold", Early = PKind.Sun, EarlyValue = 15, EarlyX = 400, EarlyY = 360, Late = PKind.Gold, LateX = 385, LateY = 342, ClickX = 368, ClickY = 360, ClickEarly = true },
        new Scenario { Name = "diamond-silver", Early = PKind.Diamond, EarlyX = 430, EarlyY = 360, Late = PKind.Silver, LateX = 396, LateY = 357, ClickX = 460, ClickY = 370, ClickEarly = true },
        new Scenario { Name = "diamond-gold", Early = PKind.Diamond, EarlyX = 430, EarlyY = 360, Late = PKind.Gold, LateX = 396, LateY = 357, ClickX = 460, ClickY = 370, ClickEarly = true },
        new Scenario { Name = "diamond-then-new-sun", Early = PKind.Diamond, EarlyX = 400, EarlyY = 330, Late = PKind.Sun, LateValue = 25, LateX = 366, LateY = 331, ClickX = 440, ClickY = 340, ClickEarly = true },
        new Scenario { Name = "sun25-then-silver-collected", Early = PKind.Sun, EarlyValue = 25, EarlyX = 240, EarlyY = 460, Late = PKind.Silver, LateX = 220, LateY = 438, ClickX = 240, ClickY = 460, ClickEarly = false },
        new Scenario { Name = "gold-then-new-sun", Early = PKind.Gold, EarlyX = 600, EarlyY = 418, Late = PKind.Sun, LateValue = 25, LateX = 620, LateY = 440, ClickX = 620, ClickY = 440, ClickEarly = false },
        new Scenario { Name = "silver-then-diamond", Early = PKind.Silver, EarlyX = 400, EarlyY = 358, Late = PKind.Diamond, LateX = 430, LateY = 360, ClickX = 460, ClickY = 370, ClickEarly = false },
        new Scenario { Name = "silver-then-gold", Early = PKind.Silver, EarlyX = 310, EarlyY = 280, Late = PKind.Gold, LateX = 312, LateY = 280, ClickX = 332, ClickY = 302, ClickEarly = false },
        new Scenario { Name = "gold-then-silver", Early = PKind.Gold, EarlyX = 310, EarlyY = 280, Late = PKind.Silver, LateX = 312, LateY = 280, ClickX = 332, ClickY = 302, ClickEarly = false },
        new Scenario { Name = "sun25-then-landed-silver", Early = PKind.Sun, EarlyValue = 25, EarlyX = 400, EarlyY = 430, Late = PKind.Silver, LateX = 340, LateY = 330, ClickX = 430, ClickY = 430, ClickEarly = true, WaitLateLanded = true },
        new Scenario { Name = "sun25-then-landed-gold", Early = PKind.Sun, EarlyValue = 25, EarlyX = 400, EarlyY = 440, Late = PKind.Gold, LateX = 385, LateY = 342, ClickX = 370, ClickY = 440, ClickEarly = true, WaitLateLanded = true },
    };

    private async Task RunAsync()
    {
        try
        {
            if (_case is "all" or "main")
            {
                foreach (var sc in Scenarios())
                {
                    if (_case == "main" && sc.Name != "sun25-silver-repro") continue;
                    await RunScenarioAsync(sc);
                }
            }
            if (_case is "all" or "three" or "main") await RunThreeWayAsync();
        }
        catch (Exception ex)
        {
            _fails++;
            Log("EXCEPTION " + ex);
            GD.PrintErr("R74Z EXCEPTION " + ex);
        }
        Engine.TimeScale = 1;
        GetTree().Paused = false;
        var summary = "R74Z SUMMARY case=" + _case + " checks=" + _checks + " pass=" + (_checks - _fails) + " fail=" + _fails;
        Log(summary);
        try { File.WriteAllText(Path.Combine(_out, "summary.txt"), summary + "\n" + string.Join("\n", _lines) + "\n"); } catch { }
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }
}
