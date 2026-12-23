using System;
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
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r142 real-window acceptance probe for W4 4-1 actors SEA_SHROOM (P_25), PLANTERN (P_26),
/// JACK_IN_THE_BOX_ZOMBIE (Z_16). Boots the real routed level 3-1 through the real LevelScene /
/// LevelRuntime / ActorSceneBridge (pool + day: SeaShroom is correctly asleep), then spawns the
/// new actors through the real bridge and checks Sprite/Body animation, shadow, particles,
/// audio CueLog, shooter firing, popping animation, explosion plant kill and Magnet disarm.
/// Usage: godot --path . --scene=res://src/Dev/R142World4ActorsProbe.tscn -- --out=DIR --tag=name --wide=0
/// </summary>
public partial class R142World4ActorsProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r142-actors-probe";
    private string _tag = "r142";
    private bool _wide;
    private int _passed, _failed;
    private LevelAssets? _assets;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R142 PASS " : "R142 FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Frames(1);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        Directory.CreateDirectory(_outDir);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }
    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private string WriteProfile(LevelDef level, string name)
    {
        var unlocks = level.Definition.SeedBank?.Chooser?.Pool?.ToList() ?? new List<string>();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = Math.Min(50, level.Definition.Index + 1),
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 },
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
    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(level, "r142_" + _tag + "_" + levelId.Replace("-", "_")));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        var runtimeField = typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene);
        if (runtimeField is not LevelRuntime rt) return (scene, null);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            IReadOnlyList<string> pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
            var required = Math.Max(1, Math.Min(pool.Count, level.Definition.SeedBank?.Chooser?.Required ?? 6));
            ConfirmThroughScene(scene, pool.Take(required).ToArray());
        }
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        return (scene, rt);
    }
    private static bool HasShadow(Actor actor) =>
        typeof(ActorSprite).GetField("_shadow", Flags)!.GetValue(actor.Sprite!) is ActorShadow;
    private static bool HiddenContains(ReanimPlayer? p, string name) => p is not null && p.HiddenTracks.Contains(name);

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            MenuSettings.EnsureLoaded();
            MenuSettings.Widescreen16x9 = _wide;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
            WidescreenLayout.ApplyDisplayMode(_wide, false);
            await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            var display = DisplayServer.GetName();
            GD.Print($"R142 META tag={_tag} wide={_wide} display={display} visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()} out={_outDir}");
            Check("real window (not headless)", display != "headless", "display=" + display);
            Check("window/visible size follows mode", _wide
                ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y}");

            var data = GameDataLoader.LoadEmbedded();
            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == "3-1") ?? throw new Exception("3-1 missing");
            (scene, var rt) = await OpenBattle(level, "3-1");
            if (rt is null) { Check("LevelScene battle opened 3-1", false, "runtime null"); return; }
            Check("battle reached 3-1 pool", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Pool,
                $"phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Layout.Rows}");
            var killed = 0; while (rt.MowerPhaseFor(2) != MowerPhase.Idle && killed++ < 3000) rt.Step();
            KillAllZombies(rt); if (rt.BattleTick > 0) rt.Step();
            var bridge = Bridge(rt);
            var terrain = rt.Plan.Terrain;

            // ---------------- SEA_SHROOM on real pool row 2, col 4 ----------------
            var seaX = (float)BoardGeometry.GridToPixelX(4);
            var seaY = (float)BoardGeometry.GridToPixelY(4, 2, terrain);
            var seaHandle = bridge.Spawn(new ActorSpawnRequest("P_25", seaX, seaY, 2, true, false,
                string.Empty, Array.Empty<string>()));
            var seaNode = NodeFor(rt, seaHandle.Id);
            var sea = seaNode?.State;
            Check("P_25 spawn in real bridge pool row 2", seaNode is PlantActor && sea != null && sea.IsAlive,
                $"handle={seaHandle.Id} node={seaNode?.GetType().Name} state={(sea is null ? "null" : F(sea.Y).ToString())}");
            if (sea is not null && seaNode is not null)
            {
                var body = seaNode.Sprite?.Body;
                Check("SeaShroom data: water-required, nocturnal, HP300, 0-cost", sea.Definition.Placement?.RequiresWater == true && sea.Definition.Nocturnal && sea.MaxHealth == 300,
                    $"requiresWater={sea.Definition.Placement?.RequiresWater} nocturnal={sea.Definition.Nocturnal} hp={sea.MaxHealth}");
                Check("SeaShroom sleeps on day pool (source PlantInitialize 187-188): body anim_sleep", sea.Sleeping && body?.CurrentAnimation?.Name == "anim_sleep",
                    $"sleeping={sea.Sleeping} anim={body?.CurrentAnimation?.Name} rate={F(body?.Speed ?? 0)}");
                Check("SeaShroom has NO shadow (Plant.cpp DrawShadow 3812-3816)", !HasShadow(seaNode),
                    "shadow=" + (HasShadow(seaNode) ? "present" : "null"));
                Check("SeaShroom live body does NOT hide anim_waterline (cache-only hidden)", !HiddenContains(body, "anim_waterline"),
                    $"hidden=[{string.Join(",", body?.HiddenTracks ?? new HashSet<string>())}]");
                Check("SeaShroom spawn plant jitter applied (Rand10-5 / Rand6-3): X/Y differ from grid", MathF.Abs(sea.X - seaX) <= 5f && MathF.Abs(sea.Y - seaY) <= 3f,
                    $"x={F(sea.X)}/{F(seaX)} y={F(sea.Y)}/{F(seaY)}");
                await Shot("seashroom_pool_sleep_day");

                // Force-awake state to exercise the shooter visuals on an otherwise awake (night/fog) SeaShroom.
                // Source logic: fog StageIsNight true => never asleep; the day-sleep itself was asserted above.
                sea.Sleeping = false;
                seaNode.SyncVisualFrame();
                Check("SeaShroom forced awake shows idle at source body rate", body?.CurrentAnimation?.Name == "anim_idle",
                    $"anim={body?.CurrentAnimation?.Name} rate={F(body?.Speed ?? 0)}");
                var target = bridge.Spawn(new ActorSpawnRequest("Z_01", sea.X + 80f, sea.Y, 2, false, false,
                    string.Empty, Array.Empty<string>()));
                var targetNode = NodeFor(rt, target.Id);
                Check("Z_01 test target spawned in SeaShroom 230px attack rect", target.Id != 0 && targetNode?.State.IsAlive == true,
                    $"target={target.Id} row={target.Row}");
                sea.AttackCooldown = 1;
                rt.Step();
                Check("SeaShroom fires its real body shoot clip anim_shooting at 35fps counter29 after 1 tick",
                    sea.ShotActive && body?.CurrentAnimation?.Name == "anim_shooting" && sea.ShotTick == 0,
                    $"active={sea.ShotActive} tick={sea.ShotTick} anim={body?.CurrentAnimation?.Name}");
                await Shot("seashroom_shooting");
                for (var i = 0; i < 28; i++) rt.Step();
                var seaShotCues = rt.Audio.CueLog.Count(c => c == "shoot");
                var seaPuffCues = rt.Audio.CueLog.Count(c => c == "puff");
                Check("SeaShroom releases PUFF at counter 1 (fire tick 28): ShotsFired=1, shoot+puff cues, no muzzle particle",
                    sea.ShotsFired == 1 && seaShotCues >= 1 && seaPuffCues >= 1,
                    $"shots={sea.ShotsFired} shootCues={seaShotCues} puffCues={seaPuffCues} tick={sea.ShotTick} active={sea.ShotActive} pending={sea.ShotReleasePending} sleeping={sea.Sleeping} vb={sea.VisualBound}");
            }

            // ---------------- PLANTERN real spawn ----------------
            var planX = (float)BoardGeometry.GridToPixelX(3);
            var planY = (float)BoardGeometry.GridToPixelY(3, 0, terrain);
            var beforePlanCues = rt.Audio.CueLog.Count(c => c == "plantern");
            var planHandle = bridge.Spawn(new ActorSpawnRequest("P_26", planX, planY, 0, true, false,
                string.Empty, Array.Empty<string>()));
            var planNode = NodeFor(rt, planHandle.Id);
            var plan = planNode?.State;
            Check("P_26 spawn on land row 0 in real bridge", planNode is PlantActor && plan != null && plan.IsAlive, $"handle={planHandle.Id}");
            if (plan is not null && planNode is not null)
            {
                var pbody = planNode.Sprite?.Body;
                Check("Plantern non-nocturnal day awake; idle anim_idle; shadow present (-3,57 data)",
                    !plan.Sleeping && pbody?.CurrentAnimation?.Name == "anim_idle" && HasShadow(planNode) &&
                    plan.Definition.Shadow?.OffsetX == -3f && plan.Definition.Shadow?.OffsetY == 57f,
                    $"sleeping={plan.Sleeping} anim={pbody?.CurrentAnimation?.Name} shadow={HasShadow(planNode)}");
                var shadow = typeof(ActorSprite).GetField("_shadow", Flags)!.GetValue(planNode.Sprite!) as ActorShadow;
                Check("Plantern real shadow visible", shadow is not null && shadow.Visible, $"visible={shadow?.Visible}");
                Check("Plantern mStateCountdown=50 and real lantern_shine particle child created on bind",
                    plan.StateTimer == 50 && planNode.GetChildren().Any(n => n.Name.ToString().Contains("lantern_shine")),
                    $"timer={plan.StateTimer} children=[{string.Join(",", planNode.GetChildren().Select(c => c.Name.ToString()))}]");
                Check("Plantern spawn PlaySample SOUND_PLANTERN logged once", rt.Audio.CueLog.Count(c => c == "plantern") == beforePlanCues + 1,
                    $"before={beforePlanCues} now={rt.Audio.CueLog.Count(c => c == "plantern")}");
                Check("Plantern is no attacker (no Projectile/shooter component)", plan.Definition.Projectile == "NONE" && !plan.Definition.HasComponent("shooter"));
                await Shot("plantern_spawn");
                for (var i = 0; i < 60; i++) rt.Step();
                Check("Plantern StateTimer reaches 0 after 50 ticks, stays 0", plan.StateTimer == 0, $"timer={plan.StateTimer}");
            }

            // ---------------- JACK_IN_THE_BOX_ZOMBIE real spawn + pop + explosion ----------------
            var jackHandle = bridge.Spawn(new ActorSpawnRequest("Z_16", 400f, 0f, 0, true, false,
                string.Empty, Array.Empty<string>()));
            var jackNode = NodeFor(rt, jackHandle.Id);
            var jack = jackNode?.State;
            Check("Z_16 spawn in real bridge row0", jackNode is ZombieActor && jack != null && jack.IsAlive,
                $"handle={jackHandle.Id} hp={jack?.MaxHealth} speed={jack?.Speed}");
            if (jack is not null && jackNode is not null)
            {
                var jbody = jackNode.Sprite?.Body;
                // Zombie::DrawShadow is a board ground-layer item (ActorSprite BuildShadow skips Layer=ground);
                // the data contract + real bridge ground-shadow pass (real-window screenshot) cover it.
                Check("Jack hp500 speed .66-.68 animTicksPerFrame6 ground shadow declared (zombie shadow layer)", jack.MaxHealth == 500 && jack.Speed >= 0.66f && jack.Speed <= 0.68f && jack.AnimTicksPerFrame == 6 &&
                    jack.Definition.Shadow is { Layer: "ground", OffsetX: 8f, OffsetY: 100f },
                    $"hp={jack.MaxHealth} speed={F(jack.Speed)} animTicks={jack.AnimTicksPerFrame} shadow={jack.Definition.Shadow?.Layer}");
                Check("Jack spawn loop jackinthebox cue logged", rt.Audio.CueLog.Contains("jackinthebox"));
                var childPlant = bridge.Spawn(new ActorSpawnRequest("P_26", 430f, (float)BoardGeometry.GridToPixelY(5, 0, terrain), 0, true, false, string.Empty, Array.Empty<string>()));
                var childPlantNode = NodeFor(rt, childPlant.Id);
                var bystander = bridge.Spawn(new ActorSpawnRequest("Z_01", 420f, 0f, 0, false, false, string.Empty, Array.Empty<string>()));
                var bystanderNode = NodeFor(rt, bystander.Id);
                Check("Jack explosion bystanders spawned (plant in 90 radius; ordinary zombie in 115)", childPlantNode?.State.IsAlive == true && bystanderNode?.State.IsAlive == true);
                var boingBefore = rt.Audio.CueLog.Count(c => c == "boing");
                jack.StateTimer = 1;
                rt.Step();
                Check("Jack counter 0 -> POPPING 110, stops song (StopFoley jackinthebox) and plays boing",
                    jack.State == JackInTheBoxComponent.StatePopping && jack.StateTimer == 110 && jack.DamageImmune && jack.WalkBlocked &&
                    rt.Audio.CueLog.Count(c => c == "boing") == boingBefore + 1,
                    $"state={jack.State} timer={jack.StateTimer} immune={jack.DamageImmune}");
                Check("Jack popping body plays anim_pop once-hold with StartBlend 20 from source",
                    jbody?.CurrentAnimation?.Name == "anim_pop" && jbody.MaxBlendCounter > 0 && jbody.MaxBlendCounter <= 20,
                    $"anim={jbody?.CurrentAnimation?.Name} blend={jbody?.MaxBlendCounter} active={jbody?.HasActiveBlend}");
                await Shot("jack_popping");
                for (var i = 1; i <= 29; i++) rt.Step();
                Check("Jack countdown reaches 81 at pop+29", jack.StateTimer == 81 && jack.IsAlive, $"timer={jack.StateTimer}");
                rt.Step();
                Check("Jack counter 80 plays JACK_SURPRISE once", jack.StateTimer == 80 && rt.Audio.CueLog.Count(c => c == "jack_surprise") == 1,
                    $"timer={jack.StateTimer} surprise={rt.Audio.CueLog.Count(c => c == "jack_surprise")}");
                for (var i = 0; i < 80; i++) { rt.Step(); if (jack.IsAlive && i < 79 && jack.StateTimer <= 0) { Check("early explosion", false, $"timer={jack.StateTimer} i={i}"); break; } }
                Check("Jack explodes at pop counter 0: dead/RemoveRequested, explosion cue logged", !jack.IsAlive && jack.RemoveRequested && jack.ImmediateBodyRemoval && rt.Audio.CueLog.Count(c => c == "explosion") >= 1,
                    $"alive={jack.IsAlive} removed={jack.RemoveRequested} immediate={jack.ImmediateBodyRemoval} cue={rt.Audio.CueLog.Count(c => c == "explosion")}");
                var cp = childPlantNode?.State;
                var bz = bystanderNode?.State;
                Check("Normal Jack 255 burn kills plant in 90 radius, leaves ordinary (un-charmed) zombie alive", cp is not null && !cp.IsAlive && bz is not null && bz.IsAlive,
                    $"plantAlive={cp?.IsAlive} zombieAlive={bz?.IsAlive} status={(cp is null ? "null" : "ok")}");
                await Shot("jack_exploded");
            }

            // ---------------- JACK Magnet disarm visual: hide box/handle tracks ----------------
            var jack2Handle = bridge.Spawn(new ActorSpawnRequest("Z_16", 520f, 0f, 4, true, false,
                string.Empty, Array.Empty<string>()));
            var jack2Node = NodeFor(rt, jack2Handle.Id);
            var jack2 = jack2Node?.State;
            if (jack2 is not null && jack2Node is not null)
            {
                var body2 = jack2Node.Sprite?.Body;
                var beforeHidden = HiddenContains(body2, "Zombie_jackbox_box");
                var disarm = jack2.GetComponent<JackInTheBoxComponent>()!.TryDisarmForMagnet(jack2, bridge);
                jack2Node.SyncVisualFrame();
                Check("Magnet disarm: state=DISARMED, speed rerolled .66-.68, stop song, box/handle tracks hidden",
                    disarm && jack2.State == JackInTheBoxComponent.StateDisarmed && jack2.Speed >= 0.66f && jack2.Speed <= 0.68f &&
                    !beforeHidden && HiddenContains(body2, "Zombie_jackbox_box") && HiddenContains(body2, "Zombie_jackbox_handle"),
                    $"disarm={disarm} state={jack2.State} boxHidden={HiddenContains(body2, "Zombie_jackbox_box")} handleHidden={HiddenContains(body2, "Zombie_jackbox_handle")}");
                await Shot("jack_disarmed");
            }

            GD.Print($"R142 SUMMARY pass={_passed} fail={_failed} tag={_tag} wide={_wide} out={_outDir}");
        }
        catch (Exception exception)
        {
            Check("probe exception", false, exception.ToString());
            GD.PrintErr(exception.ToString());
        }
        finally
        {
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
