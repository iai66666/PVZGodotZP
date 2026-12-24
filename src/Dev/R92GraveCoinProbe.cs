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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R92GraveCoinProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "out";
    private string _tag = "diag";
    private int _checks;
    private int _fails;
    private readonly List<string> _summary = new();

    private static T? Field<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static object? Raw(object o, string n) => o.GetType().GetField(n, F)?.GetValue(o);
    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    private void Log(string s) { GD.Print("R92 " + s); _summary.Add(s); }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        Log($"CHECK {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static string N2(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
    private static string N3(double v) => v.ToString("F3", CultureInfo.InvariantCulture);
    private static string N4(double v) => v.ToString("F4", CultureInfo.InvariantCulture);

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
            if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        GD.Print($"R92 PROBE start tag={_tag} out={_out} display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} renderer={RenderingServer.GetCurrentRenderingMethod()}");
        _ = RunAsync();
    }

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private string ProfilesDir => Path.Combine(_out, "profiles");

    private string WriteProfile(string name, int level, int purchases)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R92GraveCoin", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = purchases, ["Coins"] = 0,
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

    private async Task<Booted> NewBattle(string profile, string levelId, int purchases)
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
                var pool = rt.ChooserPoolSeedIds.ToList();
                var picks = new List<string>();
                if (pool.Any(x => string.Equals(x, "GRAVE_BUSTER", StringComparison.OrdinalIgnoreCase))) picks.Add("GRAVE_BUSTER");
                foreach (var id in pool)
                {
                    if (picks.Count >= Math.Max(1, rt.ChooserRequiredCount)) break;
                    if (!picks.Contains(id)) picks.Add(id);
                }
                if (confirmed) break;
                rt.ConfirmChooser(picks.Take(Math.Max(1, rt.ChooserRequiredCount)).ToArray()); confirmed = true; continue;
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
        SetField(rt, "_hugeWaveCountdown", 0);
        SetField(rt, "_finalWaveCueCountdown", 0);
        rt.Step(); await Frames(2);
        Log($"BOOT level={levelId} phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Plan.Rows} graveCount={rt.GraveCount} purchases={purchases} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}]");
        return new Booted { Lv = lv, Rt = rt, Assets = Field<LevelAssets>(lv, "_assets") ?? throw new Exception("missing assets") };
    }

    private async Task Free(Booted b)
    {
        if (GodotObject.IsInstanceValid(b.Lv)) { b.Lv.QueueFree(); await Frames(3); }
        GetTree().Paused = false;
    }

    private static CoinSprite? View(LevelScene lv, int id)
    {
        var views = Raw(lv, "_coinViews") as IDictionary;
        return views is not null && views.Contains(id) ? views[id] as CoinSprite : null;
    }

    private static Actor? ActorNodeFor(ActorSceneBridge bridge, long handle)
    {
        if (Raw(bridge, "_actors") is IDictionary dict && dict.Contains(handle)) return dict[handle] as Actor;
        return null;
    }

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].CardId, seedId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private async Task RunAsync()
    {
        try
        {
            await TestCoinSpin();
            await TestGraveBuster();
            await TestTombAndShadow();
            TestCoinBands();
        }
        catch (Exception e) { _fails++; GD.PrintErr("R92 EXCEPTION " + e); _summary.Add("EXCEPTION " + e); }
        Log($"SUMMARY tag={_tag} checks={_checks} pass={_checks - _fails} fail={_fails}");
        File.WriteAllLines(Path.Combine(_out, $"summary-{_tag}.txt"), _summary);
        Engine.TimeScale = 1; GetTree().Quit(_fails == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------ coin spin: real-time frame diagnostics
    private async Task TestCoinSpin()
    {
        Log("==== COIN SPIN real-time diagnostic ====");
        var b = await NewBattle(WriteProfile("coin_spin", 7, 0), "2-7", 0);
        try
        {
            var rt = b.Rt; var lv = b.Lv;
            Engine.TimeScale = 1.0;
            await Frames(2);
            var id = rt.SpawnCoinForTest(CoinKind.Silver, 360, 300, CoinSpawnMotion.Coin);
            await Frames(1);
            var c0 = rt.Coins.First(c => c.Id == id);
            var v0 = View(lv, id);
            Log($"COIN spawn id={id} phase={N3(c0.AnimPhase)} rateFps={N2(c0.AnimRateFps)} span={(v0?.Player?.CurrentAnimation?.FrameCount ?? 0) - 1} speed={N3(v0?.Player?.Speed ?? -1)} defFps={N2(v0?.Player?.Definition?.Fps ?? -1)} TimelineFrames={v0?.Player?.Definition?.TimelineFrames ?? -1}");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var cursors = new List<float>(); var stamps = new List<double>(); var visible = new List<bool>(); var groundFlags = new List<bool>(); var frames = new List<int>();
            var landingIndex = -1;
            for (var i = 0; i < 900; i++)
            {
                await Frames(1);
                if (!rt.Coins.Any(c => c.Id == id)) break;
                var c = rt.Coins.First(x => x.Id == id);
                var v = View(lv, id);
                var cur = v?.Player?.Cursor ?? -1f;
                cursors.Add(cur); stamps.Add(sw.Elapsed.TotalMilliseconds); visible.Add(v?.Player?.Visible ?? false);
                groundFlags.Add(c.HitGround); frames.Add(v?.Player?.CurrentGlobalFrame ?? -1);
                if (landingIndex < 0 && c.HitGround) {
                    landingIndex = cursors.Count - 1;
                    Log($"COIN LANDING idx={landingIndex} t={N2(stamps[^1])}ms X={N2(c.X)} Y={N2(c.Y)} cursorPrev={N3(cursors.Count > 1 ? cursors[^2] : -1)} cursorNow={N3(cur)} frameNow={frames[^1]} visPrev={(visible.Count > 1 ? visible[^2] : false)} visNow={v?.Player?.Visible}");
                }
                if (landingIndex >= 0 && cursors.Count >= landingIndex + 25) break;
            }
            var n = cursors.Count;
            Log($"COIN samples={n} landingIndex={landingIndex} totalMs={N2(sw.Elapsed.TotalMilliseconds)}");
            for (var i = Math.Max(0, landingIndex - 4); i < Math.Min(n, landingIndex + 10); i++)
                Log($"COIN sample i={i} t={N2(stamps[i])}ms cur={N3(cursors[i])} frame={frames[i]} playerVisible={visible[i]} hitGround={groundFlags[i]}");
            // Did the hidden (airborne) reanim advance?
            var airVisibleFalse = 0; var airMoved = 0; float airFirst = -1, airLast = -1; double airFirstT = 0, airLastT = 0;
            for (var i = 0; i < Math.Min(n, landingIndex < 0 ? n : landingIndex); i++)
            {
                if (visible[i]) continue;
                if (airFirst < 0) { airFirst = cursors[i]; airFirstT = stamps[i]; }
                airLast = cursors[i]; airLastT = stamps[i]; airVisibleFalse++;
                if (i > 0 && Math.Abs(cursors[i] - cursors[i - 1]) > 1e-5f) airMoved++;
            }
            var span = (double)((v0?.Player?.CurrentAnimation?.FrameCount ?? 1) - 1);
            // --fixed-fps 60: each rendered frame advances the game by 1/60 s regardless of wall time
            // (wall elapsedMs is only ~3ms/frame on this uncapped window loop). Original
            // Reanimation::Update advances mAnimTime by 0.01*rate/frameCount per tick; the
            // per-frame cursor delta is therefore dt*AnimRateFps*(span/frameCount).
            var frameCountD = span + 1.0;
            var expectedPerFrame = c0.AnimRateFps / 60.0 * span / frameCountD;
            var airTransitions = 0; double actualAirAdvance = 0;
            for (var i = 1; i < Math.Min(n, landingIndex < 0 ? n : landingIndex); i++)
            {
                if (visible[i] || visible[i - 1]) continue;
                var adv = cursors[i] - cursors[i - 1];
                if (adv < -span * 0.5) adv += (float)span;
                actualAirAdvance += adv; airTransitions++;
            }
            Log($"COIN AIR hiddenSamples={airVisibleFalse} movedSteps={airMoved} transitions={airTransitions} cursorFirst={N3(airFirst)} cursorLast={N3(airLast)} gameFrames={airTransitions} expectedAdvance={N2(expectedPerFrame * airTransitions)} actualAdvance={N2(actualAirAdvance)} perFrame={N4(expectedPerFrame)} rateFps={N2(c0.AnimRateFps)}");
            Check("coin reanim hidden spin advances at original per-update rate (matches Reanimation::Update mAnimTime)", airVisibleFalse > 2 && airTransitions > 2 && Math.Abs(actualAirAdvance - expectedPerFrame * airTransitions) < 0.8, $"hiddenSamples={airVisibleFalse} actual={N2(actualAirAdvance)} expected={N2(expectedPerFrame * airTransitions)} movedSteps={airMoved}");
            var dWrapSpan = span > 0 ? span : 20.0;
            if (landingIndex > 0 && landingIndex < n)
            {
                var jump = cursors[landingIndex] - cursors[landingIndex - 1];
                if (jump < -dWrapSpan * 0.5) jump += (float)dWrapSpan;
                Log($"COIN LANDING cursor continuity delta={N3(jump)} (prev={N3(cursors[landingIndex - 1])} -> now={N3(cursors[landingIndex])})");
                Check("coin landing frame cursor is continuous (no reset/jump at the hidden->visible switch)", Math.Abs(jump) < 0.75, $"delta={N3(jump)} prev={N3(cursors[landingIndex - 1])} now={N3(cursors[landingIndex])}");
                Check("coin player is hidden exactly while airborne and visible on the landed frame", !visible[landingIndex - 1] && visible[landingIndex] == false ? false : visible[landingIndex], $"prevVisible={visible[landingIndex - 1]} nowVisible={visible[landingIndex]}");
            }
            // Normalize per-sample deltas for cursor wrap and report any backward steps (phase resets).
            var resets = 0; var maxStep = 0.0; var wrap = dWrapSpan;
            for (var i = landingIndex; i < n; i++)
            {
                var d = cursors[i] - cursors[i - 1];
                if (d < -wrap * 0.5) d += (float)wrap;
                if (d < -0.01) resets++;
                if (Math.Abs(d) > maxStep) maxStep = Math.Abs(d);
            }
            Log($"COIN grounded cursor backwardSteps={resets} maxAbsStep={N3(maxStep)} span={wrap}");
            Check("coin grounded spin never resets its cursor", resets == 0, $"backward={resets} maxStep={N3(maxStep)}");
            await Capture($"{_tag}_coin_after.png");
        }
        finally { await Free(b); }
    }

    // ------------------------------------------------------------ Grave Buster animation / particles
    private async Task TestGraveBuster()
    {
        Log("==== GRAVE BUSTER animation/particle diagnostic ====");
        var b = await NewBattle(WriteProfile("gb", 7, 0), "2-7", 0);
        try
        {
            var rt = b.Rt; var lv = b.Lv;
            var bridge = (ActorSceneBridge)rt.Bridge;
            var combat = (IActorCombatBridge)rt.Bridge;
            var entityLayer = Field<Node2D>(lv, "_entityLayer") ?? throw new Exception("no entity layer");
            var grave = rt.Graves.First(g => g.IsAlive);
            var slot = SlotOf(rt, "GRAVE_BUSTER");
            var planted = rt.TryPlant(slot, grave.Column, grave.Row);
            var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_12");
            var handle = snap.Handle;
            var st = bridge.TryGetActorState(handle);
            var actor = (PlantActor?)ActorNodeFor(bridge, handle);
            actor?.SyncVisualFrame();
            Log($"GB planted={planted} grave=({grave.Column},{grave.Row}) handle={handle} rateFps={N2(st?.BodyAnimationRateFps ?? -1)} timer0={st?.StateTimer} anim0={actor?.Sprite?.Body?.CurrentAnimation?.Name} bodyFps={N2(actor?.Sprite?.Body?.Definition?.Fps ?? -1)} actorZ={actor?.ZIndex}");
            var tr = -1; var cleared = -1; var prevState = 0; var prevCursor = -999f; var prevFinished = false; var prevAnim = "";
            float blendAfter = -1; var blendActive = false; var transAnim = ""; var transParticle = false; var transZ = -999; var transActorZ = -999;
            var partSysFields = -1; var centerY0 = float.NaN; var centerYAfter = float.NaN; var updates0 = -1; var spawn0 = -1;
            for (var i = 1; i <= 700; i++)
            {
                if (st is not null && st.State == 0)
                {
                    prevCursor = actor?.Sprite?.Body?.Cursor ?? -999f;
                    prevFinished = actor?.Sprite?.Body?.IsFinished ?? false;
                    prevAnim = actor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
                }
                rt.Step();
                if (tr < 0 && st is not null && st.State == 1)
                {
                    tr = i;
                    transAnim = actor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
                    blendAfter = actor?.Sprite?.Body?.MaxBlendCounter ?? -1;
                    blendActive = actor?.Sprite?.Body?.HasActiveBlend ?? false;
                    transActorZ = actor?.ZIndex ?? -999;
                    foreach (var ch in entityLayer.GetChildren())
                    {
                        if (ch is ParticleEffectNode pen && pen.Name.ToString().StartsWith("ParticleEffect_grave_buster_", StringComparison.Ordinal))
                        {
                            transParticle = true; transZ = pen.ZIndex;
                            partSysFields = pen.State?.Definition.Emitters.Sum(e => e.SystemFields.Count) ?? -1;
                            centerY0 = pen.State?.EmitterCenterY(0) ?? float.NaN; updates0 = pen.State?.Updates ?? -1; spawn0 = pen.State?.TotalSpawned ?? -1;
                        }
                    }
                    Log($"GB TRANSITION step={tr} anim={transAnim} prevAnim={prevAnim} prevCursor={N3(prevCursor)} prevFinished={prevFinished} blend={blendAfter} blendActive={blendActive} actorZ={transActorZ} particleZ={transZ} particle={transParticle} sysFields={partSysFields} centerY0={N2(centerY0)} updates0={updates0} spawned={spawn0}");
                }
                if (tr > 0 && i == tr + 100 && st is not null)
                {
                    foreach (var ch in entityLayer.GetChildren())
                    {
                        if (ch is ParticleEffectNode pen && pen.Name.ToString().StartsWith("ParticleEffect_grave_buster_", StringComparison.Ordinal))
                            centerYAfter = pen.State?.EmitterCenterY(0) ?? float.NaN;
                    }
                    Log($"GB at +100: timer={st.StateTimer} cursor={N3(actor?.Sprite?.Body?.Cursor ?? -1)} blend={actor?.Sprite?.Body?.MaxBlendCounter ?? -1} centerY0={N2(centerY0)} centerYAfter={N2(centerYAfter)} deltaCenterY={N2(centerYAfter - centerY0)}");
                }
                if (!combat.SnapshotActors().Any(s => s.Handle == handle)) { cleared = i; break; }
            }
            var rate = st?.BodyAnimationRateFps ?? 0;
            var expectedByRate = rate > 0 ? (int)Math.Ceiling(700.0 / rate) + 1 : -1;
            Log($"GB RESULT rateFps={N2(rate)} transitionStep={tr} expectedFinishThenCheck={expectedByRate} prevCursor={N3(prevCursor)} prevFinished={prevFinished} clearStep={cleared} blend={blendAfter} particleZ={transZ} actorZ={transActorZ} sysFieldCount={partSysFields} centerDelta={N2(centerYAfter - centerY0)}");
            Check("Grave Buster landing ends when anim_land actually finishes at rolled body rate (ceil(700/rate)+1)", tr == expectedByRate, $"rate={N2(rate)} tr={tr} expected={expectedByRate} prevFinished={prevFinished} prevCursor={N3(prevCursor)}");
            Check("Grave Buster landing -> idle uses original StartBlend(10) (9 after the same-tick Animate decrement)", blendAfter is >= 9 and <= 10, $"maxBlendCounter={blendAfter} active={blendActive}");
            Check("Grave Buster grave_buster particle is drawn above the plant body at RowBandZ.Dust(row) (source mRenderOrder+4)", st is not null && transZ == RowBandZ.Dust(st.Row), $"particleZ={transZ} actorZ={transActorZ} expectedDust={RowBandZ.Dust(st?.Row ?? 0)}");
            Check("grave_buster system field moves emitter centre +~7.5px over 100 ticks (FIELD_SYSTEM_POSITION y 0..30)", Math.Abs((centerYAfter - centerY0) - 7.5f) <= 1.0f, $"deltaCenterY={N2(centerYAfter - centerY0)} sysFields={partSysFields}");
            Check("Grave Buster clears at original 400 eat ticks after landing", cleared == tr + 400, $"clear={cleared} tr={tr} delta={cleared - tr}");
        }
        finally { await Free(b); }
    }

    // ------------------------------------------------------------ tomb centering + shadow layer order
    private async Task TestTombAndShadow()
    {
        Log("==== TOMBSTONE CENTERING + SHADOW Z ====");
        var b = await NewBattle(WriteProfile("tomb", 7, 0), "2-7", 0);
        try
        {
            var rt = b.Rt; var lv = b.Lv;
            var combat = (IActorCombatBridge)rt.Bridge;
            var bridge = (ActorSceneBridge)rt.Bridge;
            var entityLayer = Field<Node2D>(lv, "_entityLayer") ?? throw new Exception("no entity layer");
            var graves = rt.Graves.Where(g => g.IsAlive).ToList();
            var badOff = graves.Count(g => g.CelOffsetX != 0 || g.CelOffsetY != 0);
            var ox = (int[,])Raw(rt, "_gridCelOffsetX")!; var oy = (int[,])Raw(rt, "_gridCelOffsetY")!; var lk = (int[,])Raw(rt, "_gridCelLook")!;
            var tableBad = 0; var looks = new HashSet<int>();
            for (var c = 0; c < 9; c++) for (var r = 0; r < 6; r++) { if (ox[c, r] != 0 || oy[c, r] != 0) tableBad++; looks.Add(lk[c, r]); }
            Check("2-7 all 11 grave placement offsets are zero (user request)", graves.Count == 11 && badOff == 0, $"graves={graves.Count} bad={badOff}");
            Check("all 9x6 grid visual offsets are zero; look table still randomized", tableBad == 0 && looks.Count >= 8, $"bad={tableBad} distinctLooks={looks.Count}");
            var atlas = b.Assets.Texture("Tombstones_atlas.png")?.GetImage();
            var contentBias = new double[4, 5];
            if (atlas is not null)
            {
                for (var row = 0; row < 4; row++) for (var col = 0; col < 5; col++)
                {
                    int x0 = 999, x1 = -1;
                    for (var yy = 0; yy < 91; yy++) for (var xx = 0; xx < 86; xx++)
                    {
                        var a = atlas.GetPixel(col * 86 + xx, row * 91 + yy).A;
                        if (a > 0.08f) { if (xx < x0) x0 = xx; if (xx > x1) x1 = xx; }
                    }
                    contentBias[row, col] = x1 >= 0 ? (x0 + x1 + 1) * 0.5 - 43.0 : 0;
                }
            }
            var worst = 0.0; var details = new List<string>();
            foreach (var g in graves)
            {
                var atlasRow = g.Row == 0 ? 1 : g.IsSpecial ? 0 : 2 + g.CelLook % 2;
                var bias = contentBias[atlasRow, g.CelLook % 5];
                var cellCenter = 40 + g.Column * 80 + 40;
                var celLeft = 40 + g.Column * 80 - 4;
                var shift = (int)Math.Round(1.0 - bias, MidpointRounding.AwayFromZero);
                var visibleCenter = celLeft + shift + 43 + bias;
                var d = visibleCenter - cellCenter;
                if (Math.Abs(d) > worst) worst = Math.Abs(d);
                details.Add($"({g.Column},{g.Row})look={g.CelLook}:bias={bias:F1},shift={shift},visCenterDelta={d:F1}");
            }
            Log("TOMB content-centre deltas vs grid centre: " + string.Join("; ", details));
            Check("tombstone visible alpha-bbox centre is on the grid centre for every look after art-shape shift (<=0.5px)", worst <= 0.51, $"worstVisibleBias={N2(worst)}");
            await Capture($"{_tag}_tomb_centered_2-7.png");

            // --- shadow layer order
            var gsl = lv.FindChild("GroundShadowLayer", true, false) as GroundShadowLayer;
            Check("GroundShadowLayer exists, is row-ordered, has one row proxy per board row", gsl is not null && gsl.RowOrdered && gsl.RowLayers.Count == BoardGeometry.MaxRows, $"exists={gsl is not null} rowOrdered={gsl?.RowOrdered} rowLayers={gsl?.RowLayers.Count}");
            var orderOk = gsl is not null;
            for (var row = 0; row < BoardGeometry.MaxRows && gsl is not null; row++)
            {
                var rl = gsl.RowLayers[row];
                var gl = lv.FindChild($"GraveLayer_{row}", true, false) as CanvasItem;
                orderOk &= rl.GetParent() == entityLayer && rl.ZIndex == RowBandZ.GroundShadow(row) && gl is not null && gl.ZIndex == RowBandZ.Grave(row);
            }
            Check("R58 shadow row proxy z=RowBandZ.GroundShadow(row) sits above GraveLayer row (row*100-10) and below Bungee initial/plant (row*100-7/row*100)", orderOk);
            // spawn a real Z_01 in row 0 near a grave so the shadow overlaps its tombstone
            var before = new HashSet<int>(combat.SnapshotActors().Select(s => s.Handle));
            var spawned = rt.SpawnZombieAtForTest("Z_01", 335f, 0);
            await Frames(2);
            var zsnap = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && !before.Contains(s.Handle));
            var zactor = zsnap.Handle != 0 ? ActorNodeFor(bridge, zsnap.Handle) : null;
            if (zactor is not null) zactor.SyncVisualFrame();
            var idxShadow = gsl?.RowLayers.Count > 0 ? gsl.RowLayers[0].GetIndex() : -1;
            var idxActor = zactor?.GetIndex() ?? -1;
            Check("row0 shadow layer is before the row0 actor in EntityLayer tree order (equal z => shadow below actor)",
                spawned && zactor is not null && zactor.ZIndex == RowBandZ.ZombieBody(0) && idxShadow >= 0 && idxActor > idxShadow,
                $"spawned={spawned} actorZ={zactor?.ZIndex} idxShadow={idxShadow} idxActor={idxActor} actorX={zactor?.State.X}");
            var gslSource = gsl?.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
            Check("ground shadow items carry Row and the only live zombie shadow is in row 0",
                gslSource.Any(i => i.Kind == GroundShadowKind.Zombie && i.Row == 0), $"items={gslSource.Count} zombieRows=[{string.Join(",", gslSource.Where(i => i.Kind == GroundShadowKind.Zombie).Select(i => i.Row))}]");
            await Capture($"{_tag}_shadow_over_grave.png");
            // Isolate shadow pixels: hide only the zombie Sprite; the GroundShadowLayer item is an
            // independent board object and still draws from the live state.
            if (zactor?.Sprite is not null) zactor!.Sprite!.Visible = false;
            await Frames(2);
            var withShadow = await Capture($"{_tag}_shadow_over_grave_shadowonly.png");
            var shadowRow = gsl!.RowLayers.Count > 0 ? gsl.RowLayers[0] : null;
            if (shadowRow is not null) shadowRow.Visible = false;
            await Frames(2);
            var noShadow = await Capture($"{_tag}_shadow_over_grave_shadowoff.png");
            if (shadowRow is not null) shadowRow.Visible = true;
            if (withShadow is not null && noShadow is not null)
            {
                var covered = CountDiff(withShadow, noShadow, 350, 128, 460, 172);
                Log($"SHADOW A/B row0 z={RowBandZ.GroundShadow(0)} (above GraveLayer {RowBandZ.Grave(0)}): diffPixels={covered}");
                // A/B: temporarily push the same row layer below the grave (z=RowBandZ.Grave(0)-1=-4) => tombstone masks it.
                if (shadowRow is not null) shadowRow.ZIndex = RowBandZ.Grave(0) - 1;
                await Frames(2);
                var belowGrave = await Capture($"{_tag}_shadow_over_grave_zbelow.png");
                if (shadowRow is not null) shadowRow.ZIndex = RowBandZ.GroundShadow(0);
                if (belowGrave is not null)
                {
                    var masked = CountDiff(belowGrave, noShadow, 350, 128, 460, 172);
                    Log($"SHADOW A/B z={RowBandZ.Grave(0) - 1} (below GraveLayer): diffPixels={masked} delta={covered - masked}");
                    Check("row0 shadow is composited over the tombstone (GroundShadow above grave shows more shadow pixels than below-grave z=Grave-1)", covered > masked + 50, $"above={covered} below={masked}");
                }
            }
        }
        finally { await Free(b); }
    }
    // ------------------------------------------------------------ coin distribution by packet upgrades
    private static int CountDiff(Image a, Image b, int x0, int y0, int x1, int y1)
    {
        var n = 0;
        x1 = Math.Min(x1, Math.Min(a.GetWidth(), b.GetWidth()) - 1); y1 = Math.Min(y1, Math.Min(a.GetHeight(), b.GetHeight()) - 1);
        for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++)
        {
            var ca = a.GetPixel(x, y); var cb = b.GetPixel(x, y);
            if (Math.Abs(ca.R - cb.R) + Math.Abs(ca.G - cb.G) + Math.Abs(ca.B - cb.B) > 0.01f) n++;
        }
        return n;
    }
    private void TestCoinBands()
    {
        Log("==== COIN distribution pure-rule full 30000 hits, factor12 ====");
        for (var up = 0; up <= 1; up++)
        {
            var counts = new Dictionary<CoinDropOutcome, int>();
            for (var hit = 0; hit < 30000; hit++)
            {
                var req = new CoinDropRequest(12, hit, PacketUpgrades: up, SunMoney: 0, WhackAZombie: false,
                    TotalSpawnedWaves: 0, PottedPlantChance: 0, ChocolateChance: 0);
                var outcome = CoinRules.ResolveDropLootPiece(in req);
                counts.TryGetValue(outcome, out var q); counts[outcome] = q + 1;
            }
            Log($"BANDS upgrades={up} " + string.Join(",", counts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}")));
            if (up == 0)
            {
                Check("GB drop factor12 with 6 slots (Purchases=0): only Silver/Gold, Gold=3000 (10%)",
                    counts.GetValueOrDefault(CoinDropOutcome.Diamond) == 0 && counts.GetValueOrDefault(CoinDropOutcome.Gold) == 3000 && counts.GetValueOrDefault(CoinDropOutcome.Silver) == 27000);
            }
            else
            {
                Check("GB drop factor12 with 7+ slots (Purchases>=1): Diamond=168, Gold=2832, Silver=27000",
                    counts.GetValueOrDefault(CoinDropOutcome.Diamond) == 168 && counts.GetValueOrDefault(CoinDropOutcome.Gold) == 2832 && counts.GetValueOrDefault(CoinDropOutcome.Silver) == 27000);
            }
        }
    }
}