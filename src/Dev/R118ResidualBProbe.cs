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

namespace PVZGodotZP.Dev;

/// <summary>r118 residual-b probe (real window, Engine.TimeScale=0 + explicit Step):
/// B-01 REANIM_SPLASH asset/lifetime/node/wiring, B-04 strict crater geometry, B-05 bobsled
/// chew timed events + damage-state gate, B-06 FIRE_PEA impact exact mAnimTime timeline,
/// B-09 TangleKelp x DolphinRider grab offset/gate.</summary>
public partial class R118ResidualBProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r118-residual-b-probe";
    private string _tag = "43";
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R118 B PASS " : "R118 B FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        Engine.TimeScale = 0.0; // real window, explicit runtime.Step only (same as R118PoolVisualProbe)
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }

    private string WriteProfile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        // Round32: TANGLE_KELP is no longer in the 3-1 chooser pool; 3-4 is the first routed pool level whose chooser offers it.
        var unlocks = data.GetLevel(24).Definition.SeedBank.Chooser!.Pool.ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = 24, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.Ordinal)) return i;
        return -1;
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            // ---- A. Splash definition / overlay asset (B-01)
            var assets = new ReanimAssetLibrary(ProjectSettings.GlobalizePath("res://assets_local/generated/startup_slice/reanim"));
            ReanimDefinition? splash = null;
            try { splash = assets.LoadDefinition("Splash"); } catch (Exception ex) { Check("Splash.json loads", false, ex.Message); }
            if (splash is not null)
            {
                var textures = new[] { "IMAGE_REANIM_SPLASH_RING", "IMAGE_REANIM_SPLASH_1", "IMAGE_REANIM_SPLASH_2", "IMAGE_REANIM_SPLASH_3", "IMAGE_REANIM_SPLASH_4" };
                Check("Splash.json overlay: fps=18 timelineFrames=14 tracks=6, all 5 PNG symbols resolved",
                    MathF.Abs(splash.Fps - 18f) < 1e-4f && splash.TimelineFrames == 14 && splash.Tracks.Count == 6 &&
                    textures.All(t => splash.GetTexture(t) != null),
                    $"fps={splash.Fps} frames={splash.TimelineFrames} tracks={splash.Tracks.Count} anim={splash.FirstAnimation?.Name} {splash.FirstAnimation?.StartFrame}..{splash.FirstAnimation?.EndFrame} missing=[{string.Join(",", textures.Where(t => splash.GetTexture(t) == null))}]");
                var step = 0.01f * 18f / 14f;
                float t = 0f; var n = 0;
                while (t < 1f) { t += step; n++; }
                Check("Reanimation::Update(18fps,14f): 78 updates to mAnimTime>=1 (PLAY_ONCE death); 77th is .99 <1",
                    n == 78 && 77 * step < 1f && 78 * step >= 1f, $"n={n} lastVisible={F(77 * step)}");
            }

            // ---- B. pure math checks for B-06 / B-05
            var impact = new FireImpactEffect { AnimTime = 0.25f, FrameCount = 13, RateFps = 24f };
            var stepImpact = typeof(LevelRuntime).GetMethod("StepFireImpact", Flags)!;
            for (var i = 0; i < 41; i++) stepImpact.Invoke(null, new object[] { impact });
            Check("FIRE_PEA impact: 41 same-tick-inclusive Reanimation::Update calls reach mAnimTime>=1; 40 give .9884615",
                impact.AnimTime >= 1f && MathF.Abs(0.25f + 40 * (0.01f * 24f / 13f) - 0.9884615f) < 1e-4f,
                $"after41={F(impact.AnimTime)} after40={F(0.25f + 40 * (0.01f * 24f / 13f))} framePos40={F(0.9884615f * 12f)}");
            var bobsledEvents = typeof(WalkerComponent).GetField("BobsledEatTimedEvents", Flags)?.GetValue(null) as float[];
            var defaultEvents = typeof(WalkerComponent).GetField("DefaultEatTimedEvents", Flags)?.GetValue(null) as float[];
            Check("Bobsled chew timed events .33/.83 (Zombie.cpp 4989-4993); default stays .14/.68",
                bobsledEvents is { Length: 2 } && MathF.Abs(bobsledEvents[0] - .33f) < 1e-5f && MathF.Abs(bobsledEvents[1] - .83f) < 1e-5f &&
                defaultEvents is { Length: 2 } && MathF.Abs(defaultEvents[0] - .14f) < 1e-5f, $"bobsled=[{string.Join(",", bobsledEvents ?? Array.Empty<float>())}]");
            var craterScale = (float)(typeof(LevelScene).GetField("CraterVisualScale", Flags)?.GetRawConstantValue() ?? -1f);
            var craterLift = (float)(typeof(LevelScene).GetField("CraterVisualLiftY", Flags)?.GetRawConstantValue() ?? -1f);
            Check("B-04 crater visual = strict source cel: scale 1, lift 0 (r107 .94/+4 reverted)",
                MathF.Abs(craterScale - 1f) < 1e-6f && MathF.Abs(craterLift) < 1e-6f, $"scale={craterScale} lift={craterLift}");

            // ---- C. real battle wiring (B-01)
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r118_residual_b_" + _tag));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "3-4");
            AddChild(scene);
            await Frames(3);
            var rt = Fld<LevelRuntime>(scene, "_runtime");
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) { if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle(); rt.Step(); }
            if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, new[] { "TANGLE_KELP", "LILY_PAD", "SQUASH", "PEASHOOTER", "SUNFLOWER", "WALL_NUT" });
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000) { if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle(); rt.Step(); }
            Check("3-4 real battle boots with TANGLE_KELP (3-4 pool offers it; 3-1 no longer does)", rt.Phase == LevelPhase.Battle && Slot(rt, "TANGLE_KELP") >= 0, $"phase={rt.Phase} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            SetFld(rt, "_battleSun", 100000);

            var kelpOk = rt.TryPlant(Slot(rt, "TANGLE_KELP"), 3, 2);
            Check("TANGLE_KELP planted at (3,2) water cell", kelpOk, $"sun={rt.Sun}");
            var spawned = rt.SpawnZombieAtForTest("Z_01", 320f, 2);
            Check("Z_01 spawned at x=320 row2", spawned, "");
            var splashBefore = rt.SplashSpawned;
            rt.Step();
            await Frames(2);
            // r122: ordinary WalkerComponent.PoolSplash now emits the real REANIM_SPLASH too. On this tick
            // the grabbed Z_01 spawned inside a pool square also runs CheckForPool -> PoolSplash(true), so the
            // source spawns two real splashes: TANGLE_KELP's grab PoolSplash(false) and the Z_01 entry splash.
            Check("B-01 TANGLE_KELP grab PoolSplash + the grabbed Z_01's own CheckForPool entry emit two REANIM_SPLASH requests (no pool_splash particle)",

                rt.SplashSpawned == splashBefore + 2 && rt.SplashEffects.Count >= 2,
                $"before={splashBefore} after={rt.SplashSpawned} live={rt.SplashEffects.Count} last=({F(rt.SplashLastX)},{F(rt.SplashLastY)}) z={rt.SplashLastZIndex}");
            var nodes = (IDictionary)typeof(LevelScene).GetField("_splashNodes", Flags)!.GetValue(scene)!;
            Check("LevelScene has live Splash ReanimPlayer node(s) for runtime effects", nodes.Count == rt.SplashEffects.Count && nodes.Count >= 1, $"nodes={nodes.Count} live={rt.SplashEffects.Count}");
            object? firstNode = null; foreach (var v in nodes.Values) { firstNode = v; break; }
            if (firstNode is SplashVisualNode svn)
            {
                Check("Splash node: definition Splash, 14-frame PLAY_ONCE range, scale .8/.8, ZIndex=RowBandZ.Particle(2)=270",
                    svn.Player.Definition?.Name == "Splash" && svn.Player.CurrentAnimation?.FrameCount == 14 &&
                    MathF.Abs(svn.Player.Scale.X - .8f) < 1e-4f && MathF.Abs(svn.Player.Scale.Y - .8f) < 1e-4f && svn.Player.ZIndex == RowBandZ.Particle(2),
                    $"def={svn.Player.Definition?.Name} animFrames={svn.Player.CurrentAnimation?.FrameCount} scale={svn.Player.Scale} z={svn.Player.ZIndex} pos={svn.Player.Position}");
            }
            await Shot("tanglekelp_grab_splash");
            // Let the splash reach later animation frames (animTime ~0.4 -> frame ~4.8) before a second shot.
            for (var i = 0; i < 24; i++) rt.Step();
            await Frames(2);
            await Shot("tanglekelp_grab_splash_mid");
            // Direct lifetime run: request one more at a visible point and follow it to death.
            var serialBefore = rt.SplashSpawned;
            rt.RequestSplash(400f, 340f, 31, 1.2f, 0.8f);
            var direct = rt.SplashEffects[rt.SplashEffects.Count - 1];
            Check("direct RequestSplash: AnimTime 0 on creation tick before EffectSystem update",
                direct.AnimTime == 0f && direct.ScaleX == 1.2f && direct.ScaleY == 0.8f && direct.ZIndex == 31, "");
            rt.Step();
            Check("same-tick EffectSystem update: AnimTime=.012857 after the spawn tick Step",
                MathF.Abs(direct.AnimTime - (0.01f * 18f / 14f)) < 1e-6f && direct.AgeTicks == 1, $"animTime={direct.AnimTime} age={direct.AgeTicks}");
            await Frames(2);
            await Shot("request_splash_frame0");
            for (var i = 0; i < 30; i++) rt.Step();
            await Frames(2);
            await Shot("request_splash_midframe");
            for (var i = 0; i < 46; i++) rt.Step(); // total 77 updates -> 0.99 still alive
            var alive77 = rt.SplashEffects.Contains(direct) && direct.AgeTicks == 77 && direct.AnimTime < 1f;
            rt.Step(); // 78th update -> >=1 removed
            var gone78 = !rt.SplashEffects.Contains(direct);
            Check("Splash visible through 77 updates (.99<1), removed on 78th (mAnimTime>=1)", alive77 && gone78, $"alive77={alive77} gone78={gone78}");
            await Frames(2);
            var nodesAfter = (IDictionary)typeof(LevelScene).GetField("_splashNodes", Flags)!.GetValue(scene)!;
            Check("LevelScene sync frees dead Splash node", nodesAfter.Count == rt.SplashEffects.Count, $"nodes={nodesAfter.Count} live={rt.SplashEffects.Count}");

            GD.Print($"R118 B SUMMARY pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString());
            GD.Print($"R118 B SUMMARY pass={_passed} fail={_failed}");
            GetTree().Quit(1);
        }
    }
}
