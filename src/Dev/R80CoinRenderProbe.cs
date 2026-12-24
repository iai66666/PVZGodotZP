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
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r80 coin render probe (real 800x600 window, real 1-1 LevelScene, frozen runtime stepped by rt.Step()).
/// Checks the original PvzpDrawImageCenterScaledF / PvzpDrawImageCelCenterScaledF anchor semantics:
///   * COINGLOW top-left = mPos+(-14,-12), 80x80, visible alpha bbox 12..71 x 10..69 (60x60);
///   * dollar face top-left = mPos+(8,10): silver 43x40, gold 45x45;
///   * scaling is anchored at pos+size/2, not at pos (destination rect pos+size*(1-scale)/2, size*scale);
///   * grounded reanim child stays at mPos+(9,9); a probe-only AnimPhase=0 edit pins its frame 0;
///   * collected flight: dollar+glow shrink around the same anchors while the runtime moves the coin.
/// The isolated CoinSprite overlay lives only in this probe (CanvasLayer 100) and never in production nodes.
/// </summary>
public partial class R80CoinRenderProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    // Any pixel changed by the composited coin beyond 0.02/255 sum RGB counts as coin coverage. Baseline and
    // coin frames differ only by the coin, so this captures the full soft-alpha footprint instead of a hard core.
    private const float DiffThreshold = 0.02f;
    private string _out = "out";
    private int _checks;
    private int _fails;
    private int _nextProbeToken = 9000;
    private readonly List<string> _summary = new();

    private static T? Field<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static object? Raw(object o, string n) => o.GetType().GetField(n, F)?.GetValue(o);
    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    private void Log(string s) { GD.Print("R80 " + s); _summary.Add(s); }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        Log($"{(ok ? "CHECK-OK" : "CHECK-FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static string N2(double v) => v.ToString("F2", CultureInfo.InvariantCulture);

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        GD.Print($"R80 PROBE start out={_out} display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} renderer={RenderingServer.GetCurrentRenderingMethod()}");
        _ = RunAsync();
    }

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private string ProfilesDir => Path.Combine(_out, "profiles");

    private string WriteProfile(string name, int level, bool adventureFinished = false)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R80Coin", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = adventureFinished, ["Purchases"] = 0, ["Coins"] = 0,
            ["CoinsEarnedTotal"] = 0, ["DidntPurchasePacketUpgrade"] = 0, ["UseSeq"] = 1,
        };
        var path = Path.Combine(ProfilesDir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(o));
        return path;
    }

    private async Task<Image?> Capture(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im is null) { Log("CAPTURE NULL " + file); return null; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var p = Path.Combine(_out, file);
        var err = im.SavePng(p);
        Log($"SHOT {file} err={err} {im.GetWidth()}x{im.GetHeight()}");
        return im;
    }

    private sealed class Booted
    {
        public LevelScene Lv = null!; public LevelRuntime Rt = null!; public LevelAssets Assets = null!;
    }

    private async Task<Booted> NewBattle(string profile, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0; GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(lv, levelId);
        AddChild(lv);
        await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("missing runtime " + levelId);
        var confirmed = false; var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var picks = rt.ChooserPoolSeedIds.Take(Math.Max(1, rt.ChooserRequiredCount)).ToArray();
                if (picks.Length == 0) picks = rt.ChooserPoolSeedIds.ToArray();
                if (confirmed) break;
                rt.ConfirmChooser(picks); confirmed = true; continue;
            }
            if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen) { rt.DevSkipDaveToIdle(); continue; }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new Exception($"never reached Battle {levelId} phase={rt.Phase} tick={rt.TimelineTick}");
        await Frames(2);
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_battleSun", 5000);
        SetField(rt, "_skySunCountdown", 10_000_000);
        rt.Step(); await Frames(2);
        Log($"BOOT level={levelId} phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Plan.Rows}");
        return new Booted { Lv = lv, Rt = rt, Assets = Field<LevelAssets>(lv, "_assets") ?? throw new Exception("missing assets") };
    }

    private async Task Free(Booted b)
    {
        if (GodotObject.IsInstanceValid(b.Lv)) { b.Lv.QueueFree(); await Frames(3); }
        GetTree().Paused = false;
    }

    private async Task ClearCoins(Booted b)
    {
        if (Raw(b.Rt, "_coins") is IList cl) cl.Clear();
        if (Raw(b.Rt, "_suns") is IList sl) sl.Clear();
        await Frames(3);
        var views = Raw(b.Lv, "_coinViews") as IDictionary;
        Log($"CLEAR coins views={views?.Count ?? -1}");
    }

    private static CoinSprite? View(LevelScene lv, int id)
    {
        var views = Raw(lv, "_coinViews") as IDictionary;
        return views is not null && views.Contains(id) ? views[id] as CoinSprite : null;
    }

    private static (int count, float cx, float cy, int x0, int y0, int x1, int y1) DiffBox(Image? a, Image? b, int rx0, int ry0, int rx1, int ry1)
    {
        if (a is null || b is null) return (0, 0, 0, 0, 0, 0, 0);
        rx0 = Math.Max(0, rx0); ry0 = Math.Max(0, ry0); rx1 = Math.Min(a.GetWidth() - 1, rx1); ry1 = Math.Min(a.GetHeight() - 1, ry1);
        int n = 0, x0 = 9999, y0 = 9999, x1 = -1, y1 = -1; double sx = 0, sy = 0;
        for (var y = ry0; y <= ry1; y++)
            for (var x = rx0; x <= rx1; x++)
            {
                var ca = a.GetPixel(x, y); var cb = b.GetPixel(x, y);
                var d = Math.Abs(ca.R - cb.R) + Math.Abs(ca.G - cb.G) + Math.Abs(ca.B - cb.B);
                if (d > DiffThreshold) { n++; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; sx += x; sy += y; }
            }
        return n == 0 ? (0, 0, 0, 0, 0, 0, 0) : (n, (float)(sx / n), (float)(sy / n), x0, y0, x1, y1);
    }

    private static string BoxText((int count, float cx, float cy, int x0, int y0, int x1, int y1) d) =>
        d.count == 0
            ? "EMPTY"
            : $"count={d.count} centroid=({d.cx:F1},{d.cy:F1}) bbox=({d.x0},{d.y0})-({d.x1},{d.y1}) bboxCenter=({(d.x0 + d.x1) * 0.5:F1},{(d.y0 + d.y1) * 0.5:F1}) size=({d.x1 - d.x0 + 1}x{d.y1 - d.y0 + 1})";

    private readonly record struct Expected(double X0, double Y0, double X1, double Y1, double Px0, double Py0, double Px1, double Py1)
    {
        public double CenterX => (Px0 + Px1) * 0.5;
        public double CenterY => (Py0 + Py1) * 0.5;
        public double ContCenterX => (X0 + X1) * 0.5;
        public double ContCenterY => (Y0 + Y1) * 0.5;
    }

    /// <summary>
    /// Original PvzpDrawImageCenterScaledF(pos): pos is the unscaled top-left; the scale pivot is
    /// pos + size/2. COINGLOW (80x80) visible alpha bbox is 12..71 x 10..69 (continuous 12..72 x 10..70),
    /// i.e. a 60x60 square centred at native (42,40) = full-rect centre (40,40)+(2,0). Dollar faces fill
    /// their 43x40 (silver) / 45x45 (gold) box. Returned Px* are the inclusive changed-pixel indices.
    /// </summary>
    private static Expected Predict(CoinToken c, float scale, double faceW, double faceH)
    {
        var gcx = c.X - 14.0 + 40.0 + 2.0 * scale;
        var gcy = c.Y - 12.0 + 40.0;
        var ghw = 30.0 * scale;
        var fcx = c.X + 8.0 + faceW * 0.5;
        var fcy = c.Y + 10.0 + faceH * 0.5;
        var fhw = faceW * 0.5 * scale;
        var fhh = faceH * 0.5 * scale;
        var x0 = Math.Min(gcx - ghw, fcx - fhw);
        var x1 = Math.Max(gcx + ghw, fcx + fhw);
        var y0 = Math.Min(gcy - ghw, fcy - fhh);
        var y1 = Math.Max(gcy + ghw, fcy + fhh);
        return new Expected(x0, y0, x1, y1, Math.Floor(x0), Math.Floor(y0), Math.Ceiling(x1) - 1, Math.Ceiling(y1) - 1);
    }

    private async Task RunAsync()
    {
        try
        {
            Log("---- TEST real-window silver/gold drop + landing ----");
            var b = await NewBattle(WriteProfile("coin", 2), "1-1");
            try
            {
                await TestDrop(b, CoinKind.Silver, "silver", 43, 40);
                await ClearCoins(b);
                await TestDrop(b, CoinKind.Gold, "gold", 45, 45);
                await ClearCoins(b);
                await TestRuntimeCollection(b);
                await ClearCoins(b);
                await TestOverlayGeometry(b);
            }
            finally { await Free(b); }
        }
        catch (Exception e) { _fails++; GD.PrintErr("R80 EXCEPTION " + e); _summary.Add("EXCEPTION " + e); }
        Log($"SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails}");
        File.WriteAllLines(Path.Combine(_out, "summary.txt"), _summary);
        Engine.TimeScale = 1; GetTree().Quit(_fails == 0 ? 0 : 1);
    }

    // ============================================================ real drop: airborne -> grounded reanim
    private async Task TestDrop(Booted b, CoinKind kind, string tag, double faceW, double faceH)
    {
        Log($"---- TEST {tag}: real 1-1 fall -> last airborne frame -> first grounded frame ----");
        var rt = b.Rt; var lv = b.Lv; var T = tag.ToUpperInvariant();
        await ClearCoins(b);
        var baseline = await Capture($"r80_{tag}_00_baseline.png");
        var id = rt.SpawnCoinForTest(kind, 400, 300, CoinSpawnMotion.Coin);
        // Probe determinism only: pin CoinInitialize's rolled animation phase to 0 so the grounded
        // reanim shows frame 0 (whose original geometry is known from the reanim data). No runtime
        // logic/RNG/reward is changed; the token is replaced with the same record + AnimPhase=0.
        var list = (List<CoinToken>)Raw(rt, "_coins")!;
        var idx = list.FindIndex(t => t.Id == id);
        list[idx] = list[idx] with { AnimPhase = 0f };
        await Frames(2);
        var c0 = rt.Coins.First(c => c.Id == id);
        Log($"{T} spawn id={id} X={c0.X:F3} Y={c0.Y:F3} groundY={c0.GroundY:F3} vel=({c0.VelocityX:F3},{c0.VelocityY:F3}) phase={c0.AnimPhase:F3}");

        Image? pre = null; Image? post = null; CoinToken preC = default; CoinToken postC = default;
        CoinSprite? preV = null; CoinSprite? postV = null;
        bool preUsesFace = false, preReanimVisible = false, preChildVisible = false;
        float preAppliedScale = 0f, preAppliedAlpha = 0f;
        for (var i = 0; i < 600; i++)
        {
            var c = rt.Coins.First(x => x.Id == id);
            if (!c.HitGround && c.Y + c.VelocityY >= c.GroundY)
            {
                await Frames(2);
                pre = await Capture($"r80_{tag}_01_prelanding.png");
                preC = rt.Coins.First(x => x.Id == id);
                preV = View(lv, id);
                // The view object is mutated in place by the next rt.Step()+frame, so snapshot the
                // airborne state now (checking preV properties after landing would read post state).
                preUsesFace = preV?.UsesDollarFace ?? false;
                preReanimVisible = preV?.ReanimVisible ?? false;
                preAppliedScale = preV?.AppliedScale ?? 0f;
                preAppliedAlpha = preV?.AppliedAlpha ?? 0f;
                preChildVisible = preV?.Player?.Visible ?? false;
                Log($"{T} pre state=({preC.X:F3},{preC.Y:F3}) hitGround={preC.HitGround} collected={preC.Collected} usesDollarFace={preV?.UsesDollarFace} reanimVisible={preV?.ReanimVisible} appliedScale={preV?.AppliedScale:F3} alpha={preV?.AppliedAlpha:F3} childVisible={preV?.Player?.Visible}");
                rt.Step();
                await Frames(3);
                post = await Capture($"r80_{tag}_02_landed.png");
                postC = rt.Coins.First(x => x.Id == id);
                postV = View(lv, id);
                Log($"{T} post state=({postC.X:F3},{postC.Y:F3}) hitGround={postC.HitGround} collected={postC.Collected} usesDollarFace={postV?.UsesDollarFace} reanimVisible={postV?.ReanimVisible} appliedScale={postV?.AppliedScale:F3} alpha={postV?.AppliedAlpha:F3} childVisible={postV?.Player?.Visible} childPos=({postV?.Player?.Position.X:F2},{postV?.Player?.Position.Y:F2}) childScale=({postV?.Player?.Scale.X:F2},{postV?.Player?.Scale.Y:F2}) childFrame={postV?.Player?.CurrentGlobalFrame}");
                break;
            }
            rt.Step();
        }

        var captured = pre is not null && post is not null && preC.Id == id && postC.Id == id && !preC.HitGround && postC.HitGround;
        Check($"{tag}: captured last airborne frame then first grounded frame", captured, $"preHit={preC.HitGround} postHit={postC.HitGround} preId={preC.Id} postId={postC.Id}");
        if (!captured) return;

        Check($"{tag} airborne view: parent draws dollar+glow, reanim child hidden, scale 1 alpha 1",
            preUsesFace && !preReanimVisible && Math.Abs(preAppliedScale - 1f) < 0.0001f && Math.Abs(preAppliedAlpha - 1f) < 0.0001f && !preChildVisible,
            $"dollarFace={preUsesFace} reanimVisible={preReanimVisible} scale={preAppliedScale:F3} alpha={preAppliedAlpha:F3} childVisible={preChildVisible}");
        Check($"{tag} grounded view: dollar face hidden, spin reanim child visible",
            postV is { UsesDollarFace: false, ReanimVisible: true } && postV.Player is { Visible: true },
            $"dollarFace={postV?.UsesDollarFace} reanimVisible={postV?.ReanimVisible} childVisible={postV?.Player?.Visible}");
        var attach = new Vector2(postC.X + 9f, postC.Y + 9f);
        var playerPos = postV?.Player?.Position ?? new Vector2(-999, -999);
        Check($"{tag} grounded reanim node attach = mPos+(9,9)", playerPos.DistanceTo(attach) < 0.01f,
            $"childPos=({playerPos.X:F2},{playerPos.Y:F2}) expected=({attach.X:F2},{attach.Y:F2})");
        var frame0 = postV?.Player?.CurrentGlobalFrame ?? -1;
        Check($"{tag} grounded reanim pinned to original frame 0 by probe AnimPhase=0", frame0 == 0, $"CurrentGlobalFrame={frame0}");

        var dpre = DiffBox(baseline, pre, 340, 260, 480, 430);
        var dpost = DiffBox(baseline, post, 340, 260, 480, 430);
        Log($"{T} pre  pixel diff (threshold {DiffThreshold}): {BoxText(dpre)}");
        Log($"{T} post pixel diff (threshold {DiffThreshold}): {BoxText(dpost)}");
        var exp = Predict(preC, 1f, faceW, faceH);
        var preCx = (dpre.x0 + dpre.x1) * 0.5; var preCy = (dpre.y0 + dpre.y1) * 0.5;
        Log($"{T} pre original geometry: dollar top-left=({preC.X + 8:F2},{preC.Y + 10:F2}) face={faceW}x{faceH} center=({preC.X + 8 + faceW / 2:F2},{preC.Y + 10 + faceH / 2:F2}); glow top-left=({preC.X - 14:F2},{preC.Y - 12:F2}) 80x80 visible center=({preC.X + 28:F2},{preC.Y + 28:F2}); predicted union pixel bbox=({exp.Px0},{exp.Py0})-({exp.Px1},{exp.Py1}) center=({exp.CenterX:F1},{exp.CenterY:F1})");
        Check($"{tag} airborne measured pixel bbox center matches original draw geometry (<1px)",
            dpre.count > 0 && Math.Abs(preCx - exp.CenterX) < 1.0 && Math.Abs(preCy - exp.CenterY) < 1.0,
            $"measured=({preCx:F1},{preCy:F1}) expected=({exp.CenterX:F1},{exp.CenterY:F1}) delta=({preCx - exp.CenterX:F2},{preCy - exp.CenterY:F2})");
        var edgeOk = dpre.count > 0 && Math.Abs(dpre.x0 - exp.Px0) <= 2 && Math.Abs(dpre.x1 - exp.Px1) <= 2 &&
                     Math.Abs(dpre.y0 - exp.Py0) <= 2 && Math.Abs(dpre.y1 - exp.Py1) <= 2;
        Check($"{tag} airborne measured pixel bbox extents match original glow-visible 60x60 footprint (edges <=2px)",
            edgeOk, $"measured=({dpre.x0},{dpre.y0})-({dpre.x1},{dpre.y1}) expected=({exp.Px0},{exp.Py0})-({exp.Px1},{exp.Py1})");

        // Front/back geometric bbox centers evaluated at the SAME grounded state (the state step itself
        // moved mPos by a few px: e.g. gold 388.66,339.85 -> 389,343 due to Round(X)/Y=GroundY):
        //   airborne face rect top-left mPos+(8,10), size faceW x faceH;
        //   grounded reanim node attach mPos+(9,9), same native size box.
        var airFaceCenter = new Vector2(postC.X + 8f + (float)faceW * 0.5f, postC.Y + 10f + (float)faceH * 0.5f);
        var groundAnchorCenter = playerPos + new Vector2((float)faceW * 0.5f, (float)faceH * 0.5f);
        var geoDelta = groundAnchorCenter - airFaceCenter;
        Check($"{tag} front/back bbox-center delta <= ~1px at the same state: |((mPos+9)+half) - ((mPos+(8,10))+half)| <= 1.01px per axis",
            Math.Abs(geoDelta.X) <= 1.01f && Math.Abs(geoDelta.Y) <= 1.01f,
            $"state=({postC.X:F2},{postC.Y:F2}) airFaceCenter=({airFaceCenter.X:F2},{airFaceCenter.Y:F2}) groundAnchorCenter=({groundAnchorCenter.X:F2},{groundAnchorCenter.Y:F2}) delta=({geoDelta.X:F2},{geoDelta.Y:F2}) dist={geoDelta.Length():F2}px");

        var postCx = (dpost.x0 + dpost.x1) * 0.5; var postCy = (dpost.y0 + dpost.y1) * 0.5;
        var shiftX = postCx - preCx; var shiftY = postCy - preCy;
        var shift = Math.Sqrt(shiftX * shiftX + shiftY * shiftY);
        Log($"{T} measured pixel bbox center shift last-airborne -> landed = ({shiftX:F1},{shiftY:F1}) dist={shift:F1}px (pre-fix audit: diff centroid shift was (+37.5,+35.0))");
        Check($"{tag} landing pixel shift matches original footprint continuity (<=6px; pre-fix bug was ~51px)",
            dpost.count > 0 && shift <= 6.0, $"shift=({shiftX:F1},{shiftY:F1}) dist={shift:F1}px");
        var faceCenterX = preC.X + 8 + faceW * 0.5; var faceCenterY = preC.Y + 10 + faceH * 0.5;
        var toFace = Math.Sqrt((postCx - faceCenterX) * (postCx - faceCenterX) + (postCy - faceCenterY) * (postCy - faceCenterY));
        Check($"{tag} landed reanim pixel bbox center aligns with airborne dollar face center (<=4px)",
            dpost.count > 0 && toFace <= 4.0,
            $"postCenter=({postCx:F1},{postCy:F1}) airFaceCenter=({faceCenterX:F2},{faceCenterY:F2}) dist={toFace:F2}px");
        // Grounded reanim (frame 0) vs where the airborne COINGLOW visible 60x60 square would sit at
        // the grounded state: top-left mPos+(-14,-12)+visible(12,10) => center mPos+(28,28).
        var glowCx = postC.X + 28; var glowCy = postC.Y + 28;
        var toGlow = Math.Sqrt((postCx - glowCx) * (postCx - glowCx) + (postCy - glowCy) * (postCy - glowCy));
        var inGlow = dpost.count > 0 && postCx >= postC.X - 2 && postCx <= postC.X + 58 && postCy >= postC.Y - 2 && postCy <= postC.Y + 58;
        Check($"{tag} landed reanim aligns with airborne COINGLOW visible footprint at grounded state (center inside glow rect, <=5px from glow center)",
            inGlow && toGlow <= 5.0,
            $"postCenter=({postCx:F1},{postCy:F1}) glowVisibleCenterAtGroundedState=({glowCx:F2},{glowCy:F2}) dist={toGlow:F2}px glowRect=({postC.X - 2:F1},{postC.Y - 2:F1})-({postC.X + 58:F1},{postC.Y + 58:F1})");
    }

    // ============================================================ real click -> collected bank flight
    private async Task TestRuntimeCollection(Booted b)
    {
        Log("---- TEST collected flight in real 1-1 battle (click low coin near the bank) ----");
        var rt = b.Rt; var lv = b.Lv;
        await ClearCoins(b);
        var baseline = await Capture("r80_collect_00_baseline.png");
        var id = rt.SpawnCoinForTest(CoinKind.Silver, 70, 480, CoinSpawnMotion.Coin);
        await Frames(2);
        var c0 = rt.Coins.First(c => c.Id == id);
        Log($"COLLECT spawn id={id} X={c0.X:F2} Y={c0.Y:F2} groundY={c0.GroundY:F2}");
        var guard = 0;
        while (guard++ < 600)
        {
            var c = rt.Coins.First(x => x.Id == id);
            if (c.HitGround) break;
            rt.Step();
        }
        var grounded = rt.Coins.First(x => x.Id == id);
        await Frames(1);
        Log($"COLLECT grounded state X={grounded.X:F2} Y={grounded.Y:F2} hitGround={grounded.HitGround}");
        var clicked = rt.CollectCoinAt(new Vector2(grounded.X + 30f, grounded.Y + 30f));
        Check("silver: real mouse hit test starts collection", clicked);
        await Frames(2);
        var samples = 0; var allFormulaOk = true; var allCenterOk = true; var removedTicks = -1;
        var gapSamples = 0; var preMoveSamples = 0;
        for (var t = 0; t < 200; t++)
        {
            if (!rt.Coins.Any(c => c.Id == id)) { removedTicks = t; break; }
            var c = rt.Coins.First(x => x.Id == id);
            var v = View(lv, id);
            if (c.Collected && v is not null)
            {
                // R81 REVIEW16/17: HasCollectionDistance distinguishes the source gap frame
                // (Collected=true before the first collected Update: keep old mScale, alpha .35)
                // from R79 pre-move collection-distance frames (scale/alpha from CollectionDistance).
                var hasDistance = c.HasCollectionDistance;
                var dist = c.CollectionDistance;
                float expScale; float expAlpha;
                if (hasDistance)
                {
                    preMoveSamples++;
                    expScale = (float)Math.Clamp(dist * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1.0);
                    expAlpha = (float)Math.Clamp(dist * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1.0);
                }
                else
                {
                    gapSamples++;
                    expScale = MathF.Max(0.01f, c.Scale); // source old mScale until first collected Update
                    expAlpha = 0.35f;                      // GetColor with mCollectionDistance=0
                }
                if (!(Math.Abs(v.AppliedScale - expScale) < 0.002f && Math.Abs(v.AppliedAlpha - expAlpha) < 0.002f))
                {
                    allFormulaOk = false;
                    Log($"COLLECT formula mismatch tick={t} state=({c.X:F3},{c.Y:F3}) hasDistance={hasDistance} oldScale={c.Scale:F5} dist={dist:F4} viewScale={v.AppliedScale:F5} expScale={expScale:F5} viewAlpha={v.AppliedAlpha:F5} expAlpha={expAlpha:F5}");
                }
                if (v.AppliedScale < 0.995f && samples < 4)
                {
                    samples++;
                    // The coin bank HUD starts its own highlight the same tick collection begins, so a
                    // pre-spawn baseline would also contain HUD changes. Capture a same-tick reference by
                    // hiding only this coin view for one frame, then restore it and capture the coin.
                    v.Visible = false;
                    await Frames(1);
                    var refImg = await Capture($"r80_collect_ref_{samples:D2}.png");
                    v.Visible = true;
                    await Frames(1);
                    var file = $"r80_collect_mid_{samples:D2}_s{v.AppliedScale:F2}.png";
                    var img = await Capture(file);
                    var d = DiffBox(refImg, img, 0, 480, 199, 599);
                    var exp = Predict(c, v.AppliedScale, 43, 40);
                    var mc = d.count > 0 ? new Vector2((d.x0 + d.x1) * 0.5f, (d.y0 + d.y1) * 0.5f) : new Vector2(-1, -1);
                    var dx = mc.X - exp.CenterX; var dy = mc.Y - exp.CenterY;
                    var ok = d.count > 0 && Math.Abs(dx) <= 2.0 && Math.Abs(dy) <= 2.0;
                    allCenterOk &= ok;
                    Log($"COLLECT mid tick={t} state=({c.X:F2},{c.Y:F2}) dist={dist:F2} scale(view)={v.AppliedScale:F3} exp={expScale:F3} alpha(view)={v.AppliedAlpha:F3} exp={expAlpha:F3} usesFace={v.UsesDollarFace} reanimVisible={v.ReanimVisible} visibleRestored={v.Visible} | same-tick coin-only pixel diff {BoxText(d)} | expected bbox=({exp.Px0},{exp.Py0})-({exp.Px1},{exp.Py1}) center=({exp.CenterX:F1},{exp.CenterY:F1}) delta=({dx:F2},{dy:F2})");
                    Check($"collected flight sample {samples} (scale {v.AppliedScale:F2}): measured pixel bbox center within 2px of original anchored geometry", ok, $"delta=({dx:F2},{dy:F2})");
                    Log($"SHOT-DONE {file}");
                }
            }
            rt.Step();
            // process_frame fires before _process, so two frames guarantee LevelScene.SyncCoinViews ran.
            await Frames(2);
        }
        Log($"COLLECT removedTicks={removedTicks} samples={samples} gapSamples={gapSamples} preMoveSamples={preMoveSamples}");
        Check("collected flight: sampled at least 2 shrinking (scale<1) in-flight frames from the real runtime", samples >= 2, $"samples={samples} removedTicks={removedTicks}");
        Check("collected flight: CoinSprite.AppliedScale/AppliedAlpha match the runtime formula at every sampled tick (Has=false gap keeps old token.Scale + alpha.35; Has=true uses pre-move CollectionDistance)", allFormulaOk, $"gapSamples={gapSamples} preMoveSamples={preMoveSamples}");
        Check("collected flight: all pixel bbox centers match the anchored (pos+size/2) original geometry", allCenterOk && samples > 0);
        Check("collected flight: coin reaches the bank and is removed/scored", removedTicks > 0, $"removedTicks={removedTicks}");
    }

    // ============================================================ isolated actual-CoinSprite overlay geometry
    private CoinToken ProbeToken(CoinKind kind, float x, float y, float scale, bool collected = false) => new CoinToken(
        Id: _nextProbeToken++, Kind: kind, Value: kind == CoinKind.Diamond ? 100 : kind == CoinKind.Gold ? 5 : 1,
        X: x, Y: y, VelocityX: 0f, VelocityY: 0f, GroundY: 592f, Age: 0, DisappearCounter: 0,
        HitGround: false, Collected: collected, FromPresent: false, Scale: scale, FadeTicks: 0,
        DisappearTicks: 1000, HasBouncyArrow: false, AnimPhase: 0f, AnimRateFps: 24f, DrawOrder: 20000 + _nextProbeToken,
        CollectionDistance: collected ? MathF.Sqrt((x - CoinRules.CoinBankTargetX) * (x - CoinRules.CoinBankTargetX) + (y - CoinRules.CoinBankTargetY) * (y - CoinRules.CoinBankTargetY)) : 0f,
        HasCollectionDistance: collected); // synthetic collected fixture represents post-first-Update token (distance16 → .8/.56)

    private async Task TestOverlayGeometry(Booted b)
    {
        Log("---- TEST CoinSprite._Draw isolated overlay geometry (real window, actual CoinSprite class) ----");
        var lv = b.Lv;
        await ClearCoins(b);
        var baseline = await Capture("r80_overlay_00_baseline.png");
        var overlay = new CanvasLayer { Name = "R80ProbeOverlay", Layer = 100 };
        lv.AddChild(overlay);
        await Frames(2);
        var glow = Raw(lv, "_coinGlowTexture") as Texture2D;
        var silver = Raw(lv, "_coinSilverDollarTexture") as Texture2D;
        var gold = Raw(lv, "_coinGoldDollarTexture") as Texture2D;
        Check("coin textures: CoinGlow 80x80, silver dollar 43x40, gold dollar 45x45",
            glow?.GetSize() == new Vector2(80, 80) && silver?.GetSize() == new Vector2(43, 40) && gold?.GetSize() == new Vector2(45, 45),
            $"glow={glow?.GetSize()} silver={silver?.GetSize()} gold={gold?.GetSize()}");

        async Task<(Image? img, CoinSprite? sprite)> Shot(string file, CoinToken token, Texture2D? g, Texture2D? d)
        {
            var def = b.Assets.Reanim(token.Kind == CoinKind.Silver ? "Coin_silver" : "Coin_gold") ?? throw new Exception("missing coin reanim definition");
            var sp = new CoinSprite { Name = "R80_" + Path.GetFileNameWithoutExtension(file) };
            overlay.AddChild(sp);
            sp.Configure(token, def, g, d, null);
            await Frames(2);
            var img = await Capture(file);
            return (img, sp);
        }

        const float X = 200.37f; const float Y = 180.23f;
        // --- both textures, silver, scales 1 / .75 / .5
        var centers = new Dictionary<string, (double x, double y)>();
        foreach (var s in new[] { 1f, 0.75f, 0.5f })
        {
            var key = $"silver_{s:0.00}";
            var tok = ProbeToken(CoinKind.Silver, X, Y, s);
            var (img, sp) = await Shot($"r80_overlay_{key}.png", tok, glow, silver);
            var d = DiffBox(baseline, img, 140, 120, 320, 270);
            var exp = Predict(tok, s, 43, 40);
            var mx = (d.x0 + d.x1) * 0.5; var my = (d.y0 + d.y1) * 0.5;
            centers[key] = (mx, my);
            Log($"OVERLAY {key} state=({X:F2},{Y:F2}) scale={s:F2} appliedScale={sp?.AppliedScale:F2} | {BoxText(d)} | expected bbox=({exp.Px0},{exp.Py0})-({exp.Px1},{exp.Py1}) center=({exp.CenterX:F1},{exp.CenterY:F1}) | delta=({mx - exp.CenterX:F2},{my - exp.CenterY:F2})");
            Check($"overlay silver glow+face at scale {s:0.00}: pixel bbox center matches original top-left+centre-scale geometry (<1px)",
                d.count > 0 && Math.Abs(mx - exp.CenterX) < 1.0 && Math.Abs(my - exp.CenterY) < 1.0,
                $"measured=({mx:F1},{my:F1}) expected=({exp.CenterX:F1},{exp.CenterY:F1}) delta=({mx - exp.CenterX:F2},{my - exp.CenterY:F2})");
            if (s == 0.5f)
                Check("overlay silver scale 1.00 -> 0.50: pixel bbox center stays within 1px (scales around pos+size/2)",
                    Math.Abs(mx - centers["silver_1.00"].x) <= 1.0 && Math.Abs(my - centers["silver_1.00"].y) <= 1.0,
                    $"s1center=({centers["silver_1.00"].x:F1},{centers["silver_1.00"].y:F1}) s0.5center=({mx:F1},{my:F1}) delta=({mx - centers["silver_1.00"].x:F2},{my - centers["silver_1.00"].y:F2})");
            sp?.QueueFree(); await Frames(2);
        }
        // --- glow-only
        {
            var tok = ProbeToken(CoinKind.Silver, X, Y, 1f);
            var (img, sp) = await Shot("r80_overlay_glow_only_s1.png", tok, glow, null);
            var d = DiffBox(baseline, img, 140, 120, 320, 270);
            var mx = (d.x0 + d.x1) * 0.5; var my = (d.y0 + d.y1) * 0.5;
            var ex = X + 28; var ey = Y + 28;
            Log($"OVERLAY glow-only s=1: {BoxText(d)} | expected visible center=({ex:F2},{ey:F2}) top-left=({X - 14:F2},{Y - 12:F2}) 80x80 | delta=({mx - ex:F2},{my - ey:F2})");
            Check("overlay glow-only: COINGLOW is at original top-left mPos+(-14,-12) (visible bbox center <1px)",
                d.count > 0 && Math.Abs(mx - ex) < 1.0 && Math.Abs(my - ey) < 1.0,
                $"measured=({mx:F1},{my:F1}) expected=({ex:F2},{ey:F2}) delta=({mx - ex:F2},{my - ey:F2}) size=({d.x1 - d.x0 + 1}x{d.y1 - d.y0 + 1})");
            sp?.QueueFree(); await Frames(2);
        }
        // --- dollar-only at scale 1 and .5: same center, shrinking size around pos+size/2
        var dollarCenters = new Dictionary<string, (double x, double y)>();
        foreach (var s in new[] { 1f, 0.5f })
        {
            var key = $"dollar_only_{s:0.00}";
            var tok = ProbeToken(CoinKind.Silver, X, Y, s);
            var (img, sp) = await Shot($"r80_overlay_{key}.png", tok, null, silver);
            var d = DiffBox(baseline, img, 140, 120, 320, 270);
            var mx = (d.x0 + d.x1) * 0.5; var my = (d.y0 + d.y1) * 0.5;
            dollarCenters[key] = (mx, my);
            var ex = X + 8 + 21.5; var ey = Y + 10 + 20;
            var ew = 43 * s; var eh = 40 * s;
            Log($"OVERLAY {key}: {BoxText(d)} | expected center=({ex:F2},{ey:F2}) size=({ew:F1}x{eh:F1}) top-left=({X + 8 + 43 * (1 - s) * 0.5:F2},{Y + 10 + 40 * (1 - s) * 0.5:F2}) | delta=({mx - ex:F2},{my - ey:F2})");
            Check($"overlay dollar-only scale {s:0.00}: pixel bbox center matches original top-left mPos+(8,10)+size/2 (<1px)",
                d.count > 0 && Math.Abs(mx - ex) < 1.0 && Math.Abs(my - ey) < 1.0,
                $"measured=({mx:F1},{my:F1}) expected=({ex:F2},{ey:F2}) delta=({mx - ex:F2},{my - ey:F2})");
            Check($"overlay dollar-only scale {s:0.00}: drawn size matches 43x40 * scale within 1.5px",
                d.count > 0 && Math.Abs(d.x1 - d.x0 + 1 - ew) <= 1.5 && Math.Abs(d.y1 - d.y0 + 1 - eh) <= 1.5,
                $"measured=({d.x1 - d.x0 + 1}x{d.y1 - d.y0 + 1}) expected=({ew:F1}x{eh:F1})");
            sp?.QueueFree(); await Frames(2);
        }
        Check("overlay dollar-only scale 1.00 -> 0.50: pixel bbox center diff <1px (anchor stays at pos+size/2, old code drifted)",
            Math.Abs(dollarCenters["dollar_only_1.00"].x - dollarCenters["dollar_only_0.50"].x) < 1.0 && Math.Abs(dollarCenters["dollar_only_1.00"].y - dollarCenters["dollar_only_0.50"].y) < 1.0,
            $"s1=({dollarCenters["dollar_only_1.00"].x:F1},{dollarCenters["dollar_only_1.00"].y:F1}) s0.5=({dollarCenters["dollar_only_0.50"].x:F1},{dollarCenters["dollar_only_0.50"].y:F1}) delta=({dollarCenters["dollar_only_0.50"].x - dollarCenters["dollar_only_1.00"].x:F2},{dollarCenters["dollar_only_0.50"].y - dollarCenters["dollar_only_1.00"].y:F2})");
        // --- gold both textures at scale 1 and .5
        var goldCenters = new Dictionary<string, (double x, double y)>();
        foreach (var s in new[] { 1f, 0.5f })
        {
            var key = $"gold_{s:0.00}";
            var tok = ProbeToken(CoinKind.Gold, X, Y, s);
            var (img, sp) = await Shot($"r80_overlay_{key}.png", tok, glow, gold);
            var d = DiffBox(baseline, img, 140, 120, 320, 270);
            var mx = (d.x0 + d.x1) * 0.5; var my = (d.y0 + d.y1) * 0.5;
            goldCenters[key] = (mx, my);
            var exp = Predict(tok, s, 45, 45);
            Log($"OVERLAY {key}: {BoxText(d)} | expected bbox=({exp.Px0},{exp.Py0})-({exp.Px1},{exp.Py1}) center=({exp.CenterX:F1},{exp.CenterY:F1}) | delta=({mx - exp.CenterX:F2},{my - exp.CenterY:F2})");
            Check($"overlay gold glow+face at scale {s:0.00}: pixel bbox center matches original geometry (<1px)",
                d.count > 0 && Math.Abs(mx - exp.CenterX) < 1.0 && Math.Abs(my - exp.CenterY) < 1.0,
                $"measured=({mx:F1},{my:F1}) expected=({exp.CenterX:F1},{exp.CenterY:F1}) delta=({mx - exp.CenterX:F2},{my - exp.CenterY:F2})");
            sp?.QueueFree(); await Frames(2);
        }
        Check("overlay gold scale 1.00 -> 0.50: pixel bbox center diff <=1.1px",
            Math.Abs(goldCenters["gold_1.00"].x - goldCenters["gold_0.50"].x) <= 1.1 && Math.Abs(goldCenters["gold_1.00"].y - goldCenters["gold_0.50"].y) <= 1.1,
            $"s1=({goldCenters["gold_1.00"].x:F1},{goldCenters["gold_1.00"].y:F1}) s0.5=({goldCenters["gold_0.50"].x:F1},{goldCenters["gold_0.50"].y:F1}) delta=({goldCenters["gold_0.50"].x - goldCenters["gold_1.00"].x:F2},{goldCenters["gold_0.50"].y - goldCenters["gold_1.00"].y:F2})");

        // --- CoinSprite.Apply collected state: distance 16 from bank target -> scale .8, alpha .56.
        {
            var tok = ProbeToken(CoinKind.Silver, 39f, 542f, 1f, collected: true);
            var (img, sp) = await Shot("r80_overlay_collected_apply_dist16.png", tok, glow, silver);
            var d = DiffBox(baseline, img, 0, 480, 199, 599);
            var mx = (d.x0 + d.x1) * 0.5; var my = (d.y0 + d.y1) * 0.5;
            var s = sp?.AppliedScale ?? 0f;
            var exp = Predict(tok, s, 43, 40);
            Log($"OVERLAY collected Apply(dist=16): viewAppliedScale={sp?.AppliedScale:F3} expected=0.800 | viewAppliedAlpha={sp?.AppliedAlpha:F3} expected=0.560 | usesFace={sp?.UsesDollarFace} reanimVisible={sp?.ReanimVisible} | {BoxText(d)} | expected bbox=({exp.Px0},{exp.Py0})-({exp.Px1},{exp.Py1}) center=({exp.CenterX:F1},{exp.CenterY:F1}) | delta=({mx - exp.CenterX:F2},{my - exp.CenterY:F2})");
            Check("overlay collected Apply(distance=16): AppliedScale=0.8, AppliedAlpha=0.56, dollar face drawn by parent",
                sp is not null && Math.Abs(sp.AppliedScale - 0.8f) < 0.001f && Math.Abs(sp.AppliedAlpha - 0.56f) < 0.001f && sp.UsesDollarFace && !sp.ReanimVisible,
                $"scale={sp?.AppliedScale:F3} alpha={sp?.AppliedAlpha:F3} usesFace={sp?.UsesDollarFace} reanimVisible={sp?.ReanimVisible}");
            Check("overlay collected Apply(scale 0.8): pixel bbox center matches anchored glow+face geometry (<=2px; alpha .56 soft edges)",
                d.count > 0 && Math.Abs(mx - exp.CenterX) <= 2.0 && Math.Abs(my - exp.CenterY) <= 2.0,
                $"measured=({mx:F1},{my:F1}) expected=({exp.CenterX:F1},{exp.CenterY:F1}) delta=({mx - exp.CenterX:F2},{my - exp.CenterY:F2})");
            sp?.QueueFree(); await Frames(2);
        }
        overlay.QueueFree();
        await Frames(2);
    }
}
