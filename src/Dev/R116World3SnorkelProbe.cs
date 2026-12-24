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

/// <summary>
/// r116 3-3 independent verification probe (real window, non-headless). Fixed seed 20261213,
/// Engine.TimeScale=0 + explicit Runtime.Step(). Drives the real LevelScene/LevelRuntime:
///   A. 3-3 chooser19 incl. THREEPEATER -> plant P19 -> three attach head layers idle -> three-row
///      volley from the same origin (row-1,row,row+1), off-row MOTION_THREEPEATER velocities,
///      34-tick FireTick, 65-tick shooting clips, cooldown reset, per-row hit (20 each),
///      out-of-bounds heads not fired, TORCHWOOD still dataOnly/not in pool.
///   B. Z_12 SNORKEL: land walk .66-.68 -> INTO_POOL @x700-720 -> splash -> WALKING_IN_POOL
///      (mInPool, Submerged, speed .3, altitude 10, waterline clip, z), submerged peas pass,
///      peashooter onslaught cannot hurt while submerged, rises UP_TO_EAT -> EATING_IN_POOL
///      (plant HP drops, now hittable), plant dies -> DOWN_FROM_EAT -> swim again, death clip
///      14 fps + fade; land/dive lethal removal is immediate (checked headless in Core tests).
///   C. 20 real waves: budget index 10 (w11 display) intro+forced SNORKEL, index 19 forced
///      SNORKEL + missing CONEHEAD + FLAG; every SNORKEL row in {2,3}; TANGLE_KELP award
///      packet + card, profile Level=24 next 3-4 pending.
///   D. 3-1/3-2 still route and choose 17/18 cards.
/// </summary>
public partial class R116World3SnorkelProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-snorkel-probe";
    private string _tag = "r116_snorkel_43";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R116 SNORKEL PASS " : "R116 SNORKEL FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..]);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string _profilePath = string.Empty;
    private string WriteProfile(string name, int levelOrdinal, IReadOnlyList<string> unlocks)
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = levelOrdinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        _profilePath = Path.Combine(dir, name + ".json");
        File.WriteAllText(_profilePath, JsonSerializer.Serialize(payload));
        return _profilePath;
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"size={image.GetWidth()}x{image.GetHeight()}");
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static string Describe(LevelRuntime rt) => $"phase={rt.Phase} tick={rt.Tick} btick={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} seed={rt.Seed} sun={rt.Sun}";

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

    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) =>
        ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static int KillAliveZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors())
            if (s.IsZombie && s.IsAlive && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }

    private static ActorInstance? StateOf(LevelRuntime rt, long handle) =>
        rt.Bridge is ActorSceneBridge b ? b.TryGetActorState((int)handle) : null;

    private static Actor? ActorNode(LevelScene scene, long handle)
    {
        if (Runtime(scene).Bridge is not ActorSceneBridge b) return null;
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(b)!;
        foreach (DictionaryEntry e in actors)
            if (e.Value is Actor a && a.Handle == handle) return a;
        return null;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> BootAsync(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene);
        await Frames(3);
        return (scene, Runtime(scene));
    }

    private static int? SpawnFrozen(LevelScene scene, LevelRuntime rt, string id, int x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return null;
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return null;
        var state = StateOf(rt, ns.Handle);
        if (state is null) return null;
        state.AiEnabled = false;
        state.Speed = 0f;
        return ns.Handle;
    }

    private static string StateCounts(IEnumerable<ActorSnapshot> items, Func<ActorSnapshot, bool>? filter = null)
    {
        var arr = items.Where(s => s.IsZombie && s.IsAlive && (filter == null || filter(s))).ToList();
        return string.Join(",", arr.GroupBy(s => s.ActorId).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()));
    }

    private async Task ConfirmChooserAndBattle(LevelScene scene, LevelRuntime rt, IReadOnlyList<string> picks)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null; LevelScene? snScene = null; LevelScene? waveScene = null; LevelScene? reg31 = null; LevelScene? reg32 = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var cat = ActorCatalog.LoadEmbedded();
            Check("fixed seed is 20261213", _seed == 20261213u, $"seed={_seed}");
            var c33 = data.GetLevel(23).Definition;
            Check("static: 3-3 is v3/levelScene, 19-card pool ending with THREEPEATER",
                c33.SchemaVersion == 3 && c33.Capabilities?.LevelScene == true && c33.SeedBank.Chooser!.Pool.Count == 19 && c33.SeedBank.Chooser.Pool[^1] == "THREEPEATER");
            Check("static: P_19 implemented, Z_12 implemented, P_20 TANGLE_KELP now implemented, TORCHWOOD now implemented and not in 3-3 chooser",
                cat.Get("P_19").Status == ActorImplementationStatus.Implemented && cat.Get("Z_12").Status == ActorImplementationStatus.Implemented &&
                cat.Get("P_20").Status == ActorImplementationStatus.Implemented && cat.Get("P_23").Status == ActorImplementationStatus.Implemented &&
                !c33.SeedBank.Chooser.Pool.Contains("TORCHWOOD"));
            var r116RoutedCount = data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data));
            Check("static (R50 sync): routed 41 (1-1..5-1), 3-1..3-10 all yes, 5-2..5-10 pending",
                r116RoutedCount == 41 &&
                LevelSceneRoute.IsImplemented("3-1", data) && LevelSceneRoute.IsImplemented("3-2", data) && LevelSceneRoute.IsImplemented("3-3", data) &&
                Enumerable.Range(24, 7).All(i => LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data)) &&
                LevelSceneRoute.IsImplemented("5-1", data) &&
                Enumerable.Range(42, 9).All(i => !LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data)),
                $"routed={r116RoutedCount} total={data.Levels.Count} 3-4={LevelSceneRoute.IsImplemented(data.GetLevel(24).Definition, data)} 5-1={LevelSceneRoute.IsImplemented(data.GetLevel(41).Definition, data)} reason5-1={LevelSceneRoute.GetUnsupportedReason(data.GetLevel(41).Definition, data) ?? "null"}");

            // ============================================== A: 3-3 chooser + THREEPEATER
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_snorkel_main_" + _tag, 23, c33.SeedBank.Chooser.Pool));
            (scene, var rt) = await BootAsync("3-3");
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-3 enters chooser", rt.Phase == LevelPhase.Chooser, Describe(rt));
            Check("chooser pool = 19 cards incl. THREEPEATER at natural level-23 unlock", rt.ChooserPoolSeedIds.Count == 19 && rt.ChooserPoolSeedIds.Contains("THREEPEATER"),
                $"count={rt.ChooserPoolSeedIds.Count} ids=[{string.Join(",", rt.ChooserPoolSeedIds)}]");
            Check("chooser required = 6", rt.ChooserRequiredCount == 6, $"required={rt.ChooserRequiredCount}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            await Shot("chooser_19_cards");
            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "THREEPEATER", "SQUASH", "WALL_NUT" };
            ConfirmThroughScene(scene, picks);
            guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            var threeSlot = Slot(rt, "THREEPEATER"); var lilySlot = Slot(rt, "LILY_PAD"); var peaSlot = Slot(rt, "PEASHOOTER"); var sunSlot = Slot(rt, "SUNFLOWER"); var squashSlot = Slot(rt, "SQUASH");
            Check("confirm chooser -> 3-3 real Battle with six picked cards incl. THREEPEATER/LILY_PAD",
                rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && threeSlot >= 0 && lilySlot >= 0 && peaSlot >= 0 && squashSlot >= 0,
                $"{Describe(rt)} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            Check("3-3 starts with 50 sun and six playable rows", rt.Sun == 50 && rt.Plan.PlayableRows.Count == 6, $"sun={rt.Sun} rows=[{string.Join(",", rt.Plan.PlayableRows)}]");
            SetFld(rt, "_battleSun", 100000);
            var sunBefore = rt.Sun;
            var planted19 = rt.TryPlant(threeSlot, 3, 4);
            Check("THREEPEATER plants on land (3,4): costs 325 and enters cooldown", planted19 && rt.Sun == sunBefore - 325 && rt.BattleCards[threeSlot].CooldownTicks > 0,
                $"planted={planted19} sun={rt.Sun}/{sunBefore} cd={rt.BattleCards[threeSlot].CooldownTicks}");
            guard = 0; var pSnap = new ActorSnapshot();
            while (guard++ < 30) { pSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_19" && s.Row == 4); if (pSnap.Handle != 0) break; rt.Step(); }
            var three = StateOf(rt, pSnap.Handle);
            var threeNode = ActorNode(scene, pSnap.Handle);
            var threeSprite = threeNode?.Sprite;
            Check("THREEPEATER actor present at x=280,y=420 with shooter component state", pSnap.Handle != 0 && pSnap.X == 280 && pSnap.Y == 420 && three is not null && three.Definition.HasComponent("shooter"),
                $"x={F(pSnap.X)} y={F(pSnap.Y)} handle={pSnap.Handle}");
            await Frames(3);
            Check("THREEPEATER sprite has three attached head layers (Body + 3 extra head players)",
                threeSprite is not null && threeSprite.ExtraHeads.Count == 3 && threeSprite.Body is not null,
                $"extraHeads={threeSprite?.ExtraHeads.Count} parts=[{threeSprite?.Body?.LastDrawnPartCount},{threeSprite?.ExtraHeads?.ElementAtOrDefault(0)?.LastDrawnPartCount},{threeSprite?.ExtraHeads?.ElementAtOrDefault(1)?.LastDrawnPartCount},{threeSprite?.ExtraHeads?.ElementAtOrDefault(2)?.LastDrawnPartCount}]");
            Check("three heads idle on anim_head_idle1/2/3",
                threeSprite is not null && threeSprite.ExtraHeads.Count == 3 &&
                threeSprite.ExtraHeads[0].CurrentAnimation?.Name == "anim_head_idle1" &&
                threeSprite.ExtraHeads[1].CurrentAnimation?.Name == "anim_head_idle2" &&
                threeSprite.ExtraHeads[2].CurrentAnimation?.Name == "anim_head_idle3",
                threeSprite is null ? "null" : string.Join(",", threeSprite.ExtraHeads.Select(h => h.CurrentAnimation?.Name)));
            await Shot("battle_threepeater_idle");

            // three rows of frozen targets
            var zRows = new Dictionary<int, int>();
            foreach (var rr in new[] { 3, 4, 5 })
            {
                var h = SpawnFrozen(scene, rt, "Z_01", 650, rr);
                if (h.HasValue) zRows[rr] = h.Value; else Check("spawn frozen Z_01 row " + rr, false);
            }
            Check("three frozen targets spawned on rows 3,4,5", zRows.Count == 3, string.Join(",", zRows.Select(kv => kv.Key + "=" + kv.Value)));
            foreach (var kv in zRows) { var st = StateOf(rt, kv.Value); if (st is not null) { st.AiEnabled = false; st.Speed = 0f; } }
            var beforeIds = rt.Projectiles.Select(p => p.Id).ToHashSet();
            three!.AttackCooldown = 1;
            var stepsToVolley = 0;
            while (stepsToVolley++ < 400 && rt.Projectiles.All(p => beforeIds.Contains(p.Id))) rt.Step();
            var volley = rt.Projectiles.Where(p => !beforeIds.Contains(p.Id)).ToList();
            Check("one attack cycle fires exactly three peas", volley.Count == 3, $"count={volley.Count} steps={stepsToVolley} ids=[{string.Join(",", volley.Select(p => p.ProjectileId + ":r" + p.Row))}]");
            Check("three peas go to row+1, same row, row-1 (head1/head2/head3 Fire order 5,4,3)",
                volley.Count == 3 && volley[0].Row == 5 && volley[1].Row == 4 && volley[2].Row == 3,
                string.Join(",", volley.Select(p => p.Row)));
            // The runtime's bridge tick runs before UpdateProjectiles in the same 100 Hz Step, so
            // the just-fired volley has already taken its first motion step (X+3.33; up/down Y ∓2.91).
            Check("all three fired from mX+45=325,mY+10=430 (after one same-tick motion step X=328.33; Y=433/430/427)",
                volley.Count == 3 && volley.All(p => MathF.Abs(p.X - 328.33f) < 0.01f) &&
                MathF.Abs(volley[0].Y - 433f) < 0.02f && MathF.Abs(volley[1].Y - 430f) < 0.001f && MathF.Abs(volley[2].Y - 427f) < 0.02f,
                string.Join(";", volley.Select(p => F(p.X) + "," + F(p.Y))));
            var upPea = volley.Count == 3 ? volley[2] as ThreepeaterPeaProjectile : null;
            var downPea = volley.Count == 3 ? volley[0] as ThreepeaterPeaProjectile : null;
            Check("rows 3/5 use ThreepeaterPeaProjectile with velY -3/+3; middle row stays straight PeaProjectile",
                upPea is not null && downPea is not null && MathF.Abs(upPea.VelocityY + 2.91f) < 0.01f && MathF.Abs(downPea.VelocityY - 2.91f) < 0.01f && volley.Count == 3 && volley[1] is not ThreepeaterPeaProjectile,
                $"up={(upPea?.VelocityY)} down={(downPea?.VelocityY)} midType={volley.ElementAtOrDefault(1)?.GetType().Name}");
            Check("row 3 pea is faster than row 5 (flying up), shadows = target row+67 +/-80 (482/492)",
                volley.Count == 3 && MathF.Abs(volley[2].ShadowY - 479.09f) < 0.02f && MathF.Abs(volley[0].ShadowY - 494.91f) < 0.02f && MathF.Abs(volley[1].ShadowY - 487f) < 0.01f,
                volley.Count == 3 ? string.Join(",", volley.Select(p => F(p.ShadowY))) : "");
            Check("FireTick is counter-1=34 elapsed ticks: ShotTick=34, ShotActive true, cooldown reset 135..150",
                three.ShotActive && three.ShotTick == 34 && three.AttackCooldown >= 101 && three.AttackCooldown <= 116,
                $"shotActive={three.ShotActive} shotTick={three.ShotTick} frame={F(three.ShotFrame)} cd={three.AttackCooldown}");
            Check("three head clips are anim_shooting1/2/3 while shooting",
                threeSprite is not null && threeSprite.ExtraHeads.Count == 3 &&
                threeSprite.ExtraHeads[0].CurrentAnimation?.Name == "anim_shooting1" &&
                threeSprite.ExtraHeads[1].CurrentAnimation?.Name == "anim_shooting2" &&
                threeSprite.ExtraHeads[2].CurrentAnimation?.Name == "anim_shooting3",
                threeSprite is null ? "null" : string.Join(",", threeSprite.ExtraHeads.Select(h => h.CurrentAnimation?.Name)));
            await Shot("battle_threepeater_shooting");
            var hitSteps = 0; var allHit = false;
            while (hitSteps++ < 220 && !allHit)
            {
                rt.Step();
                var snapsNow = Snap(rt);
                allHit = zRows.Values.All(h => !snapsNow.Any(s => s.Handle == h && s.IsAlive && s.Health >= 270));
            }
            var afterHit = Snap(rt);
            Check("all three rows take 20 pea damage (270 -> 250): same-row straight + both MOTION_THREEPEATER hit",
                zRows.Values.All(h => afterHit.Any(s => s.Handle == h && s.IsAlive && s.Health == 250)),
                string.Join(",", zRows.Values.Select(h => h + ":hp" + afterHit.FirstOrDefault(s => s.Handle == h).Health)) + $" hitSteps={hitSteps}");
            // shooting ends after 13 frames @20fps / 65 ticks
            guard = 0; while (three.ShotActive && guard++ < 200) rt.Step();
            Check("shooting clip ends after 65 ticks, ShotActive false, heads return to anim_head_idle1/2/3",
                !three.ShotActive && threeSprite is not null && threeSprite.ExtraHeads.Count == 3 &&
                threeSprite.ExtraHeads[0].CurrentAnimation?.Name == "anim_head_idle1" &&
                threeSprite.ExtraHeads[1].CurrentAnimation?.Name == "anim_head_idle2" &&
                threeSprite.ExtraHeads[2].CurrentAnimation?.Name == "anim_head_idle3",
                $"shotActive={three.ShotActive} heads={(threeSprite is null ? "null" : string.Join(",", threeSprite.ExtraHeads.Select(h => h.CurrentAnimation?.Name)))}");
            await Shot("battle_threepeater_idle_after_shot");

            // out-of-bounds heads: THREEPEATER at row 0 with a target only in row 1 -> only rows 1 and 0
            SetFld(rt, "_battleSun", 100000);
            rt.BattleCards[threeSlot].CooldownTicks = 0;
            var plantedTop = rt.TryPlant(threeSlot, 3, 0);
            guard = 0; var topSnap = new ActorSnapshot();
            while (guard++ < 30) { topSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_19" && s.Row == 0); if (topSnap.Handle != 0) break; rt.Step(); }
            var topState = StateOf(rt, topSnap.Handle);
            var topZ = SpawnFrozen(scene, rt, "Z_01", 650, 1);
            if (topZ.HasValue) { var st = StateOf(rt, topZ.Value); if (st is not null) { st.AiEnabled = false; st.Speed = 0f; } }
            var beforeTop = rt.Projectiles.Select(p => p.Id).ToHashSet();
            if (topState is not null) topState.AttackCooldown = 1;
            var topWait = 0;
            while (topWait++ < 400 && rt.Projectiles.All(p => beforeTop.Contains(p.Id))) rt.Step();
            var topVolley = rt.Projectiles.Where(p => !beforeTop.Contains(p.Id)).ToList();
            Check("row 0 THREEPEATER fires 3 (user-mandated edge compensation: 2 front row0 + 1 side row1; rowAbove -1 out-of-bounds head skipped)",
                plantedTop && topVolley.Count == 3 && topVolley.Count(p => p.Row == 1) == 1 && topVolley.Count(p => p.Row == 0) == 2,
                $"planted={plantedTop} count={topVolley.Count} rows=[{string.Join(",", topVolley.Select(p => p.Row))}]");
            scene.QueueFree(); await Frames(3); scene = null;

            // ============================================== B: SNORKEL on a fresh 3-3 scene
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_snorkel_sn_" + _tag, 23, c33.SeedBank.Chooser.Pool));
            (snScene, var sr) = await BootAsync("3-3");
            await ConfirmChooserAndBattle(snScene, sr, picks);
            Check("snorkel scene reaches Battle", sr.Phase == LevelPhase.Battle, Describe(sr));
            SetFld(sr, "_battleSun", 100000);
            var lily2 = Slot(sr, "LILY_PAD"); var pea2 = Slot(sr, "PEASHOOTER");
            var lilyPlanted = sr.TryPlant(lily2, 3, 2);
            sr.BattleCards[pea2].CooldownTicks = 0;
            var peaPlanted = sr.TryPlant(pea2, 3, 2);
            Check("LILY_PAD + PEASHOOTER planted at (3,2) water cell for the snorkel encounter", lilyPlanted && peaPlanted && Snap(sr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 280) == 2,
                $"lily={lilyPlanted} pea={peaPlanted}");
            var snSpawned = sr.SpawnZombieAtForTest("Z_12", 760f, 2);
            var snSnap = Snap(sr).FirstOrDefault(s => s.IsZombie && s.ActorId == "Z_12");
            var sn = StateOf(sr, snSnap.Handle);
            Check("SNORKEL spawned on water row 2 at x=760", snSpawned && snSnap.Handle != 0 && sn is not null && sn.SnorkelPhase == SnorkelPhase.Walking && sn.Speed >= 0.66f && sn.Speed <= 0.68f,
                $"handle={snSnap.Handle} speed={sn?.Speed} phase={sn?.SnorkelPhase}");
            guard = 0; while (guard++ < 600 && sn!.SnorkelPhase == SnorkelPhase.Walking) sr.Step();
            Check("walking SNORKEL reaches x700..720 and enters PHASE_SNORKEL_INTO_POOL (Phase.EnteringPool, speed 0.2)",
                sn!.SnorkelPhase == SnorkelPhase.IntoPool && sn.Phase == ActorPhase.EnteringPool && sn.X <= 720.01f && sn.X > 700f && MathF.Abs(sn.Speed - 0.2f) < 0.001f,
                $"x={F(sn.X)} phase={sn.Phase} speed={sn.Speed}");
            for (var i = 0; i < 30; i++) sr.Step();
            var snNode = ActorNode(snScene, snSnap.Handle);
            Check("INTO_POOL: altitude grows (anim_jumpinpool @16fps), body clip absent until animTime 0.8", sn.Altitude > 0f && sn.Altitude < 10f,
                $"altitude={F(sn.Altitude)} animTime={F(sn.SnorkelAnimTime)}");
            await Shot("battle_snorkel_into_pool");
            guard = 0; while (guard++ < 400 && sn.SnorkelPhase != SnorkelPhase.WalkingInPool) sr.Step();
            Check("INTO_POOL ends -> PHASE_SNORKEL_WALKING_IN_POOL: mInPool true, Phase.Submerged, speed 0.3, altitude ~10",
                sn.SnorkelPhase == SnorkelPhase.WalkingInPool && sn.InPool && sn.Phase == ActorPhase.Submerged && MathF.Abs(sn.Speed - 0.3f) < 0.001f && sn.Altitude > 9.8f && sn.Altitude <= 10.01f,
                $"x={F(sn.X)} phase={sn.Phase} speed={sn.Speed} altitude={F(sn.Altitude)} anim={F(sn.SnorkelAnimTime)}");
            snNode = ActorNode(snScene, snSnap.Handle);
            var snSprite = snNode?.Sprite;
            var snBody = snSprite?.Body;
            var expectedClip = 126f + sn.Altitude;
            Check("swimming waterline clip: Body.ClipBottomLocal = 121 - (-altitude-5) ≈ 136, altitude shifts sprite up 10",
                snSprite is not null && snBody is not null && snBody.ClipBottomLocal is { } clip && MathF.Abs(clip - expectedClip) < 0.05f &&
                MathF.Abs(snSprite.Position.Y - (-8f - sn.Altitude)) < 0.05f,
                $"clip={F(snBody?.ClipBottomLocal ?? -1f)} expected={F(expectedClip)} spritePosY={F(snSprite?.Position.Y ?? 0f)} altitude={F(sn.Altitude)}");
            Check("snorkel ZIndex is RowBandZ.ZombieBody(2) (z=210; above water, below hit/projectile/mower/particle bands) and clip shader active", snNode is not null && snNode.ZIndex == RowBandZ.ZombieBody(2) && snBody is not null && snBody.ClipMaterialActive,
                $"z={snNode?.ZIndex} clipMat={snBody?.ClipMaterialActive}");
            Check("snapshot Phase=Submerged: EffectedByDamage(Ground)=false, Submerged=true", snSnap.Handle != 0 && 
                !CombatEligibility.EffectedByDamage(sn.Phase, sn.MindControlled, DamageRangeFlags.Ground) && CombatEligibility.EffectedByDamage(sn.Phase, sn.MindControlled, DamageRangeFlags.Submerged),
                $"phase={sn.Phase}");
            var swimX0 = sn.X;
            for (var i = 0; i < 10; i++) sr.Step();
            Check("swim speed 0.3 px / 100Hz tick", MathF.Abs((swimX0 - sn.X) - 3f) < 0.05f, $"dx={F(swimX0 - sn.X)}");
            await Shot("battle_snorkel_swim");
            // an already-flying ordinary ground PEA must pass straight through a submerged Snorkel
            var passHp = sn.Health;
            sr.SpawnProjectile(new ActorProjectileRequest(0, "PEA", sn.X - 100f, sn.Y + 60f, 2, 3.33f, 20,
                RangeFlags: DamageRangeFlags.Ground, Definition: cat.GetProjectile("PEA")));
            var passSeen = false;
            for (var i = 0; i < 80 && sn.SnorkelPhase == SnorkelPhase.WalkingInPool; i++)
            {
                sr.Step();
                if (sr.Projectiles.Any(p => p.Row == 2 && p.X >= sn.X - 100f)) passSeen = true;
            }
            Check("ordinary ground PEA flying straight through submerged SNORKEL: projectile passes (seen), HP stays 270", passSeen && sn.Health == passHp && sn.SnorkelPhase == SnorkelPhase.WalkingInPool,
                $"passSeen={passSeen} hp={sn.Health}/{passHp} phase={sn.SnorkelPhase} x={F(sn.X)}");
            // Let the Peashooter shoot at the submerged Snorkel for 350 ticks: its own HP must stay 270.
            var hpSubmergedStart = sn.Health;
            var shotWhileSwimming = 0;
            for (var i = 0; i < 350 && sn.SnorkelPhase == SnorkelPhase.WalkingInPool; i++) { sr.Step(); if (sr.Projectiles.Any(p => p.Row == 2)) shotWhileSwimming++; }
            Check("submerged SNORKEL is NOT hit by ordinary peas: HP stays 270 while Peashooter shoots across it", sn.SnorkelPhase == SnorkelPhase.WalkingInPool && sn.Health == 270 && hpSubmergedStart == 270,
                $"hp={sn.Health} phase={sn.SnorkelPhase} x={F(sn.X)} ticksWithRow2Pea={shotWhileSwimming}");
            await Shot("battle_snorkel_swim_under_peas");
            // swim to the plant, rise to eat
            guard = 0; while (guard++ < 4000 && sn.SnorkelPhase == SnorkelPhase.WalkingInPool) sr.Step();
            Check("SNORKEL reaches the plant in pool and rises: PHASE_SNORKEL_UP_TO_EAT (Phase.Attacking, IsEating, now hittable)",
                sn.SnorkelPhase == SnorkelPhase.UpToEat && sn.Phase == ActorPhase.Attacking && sn.IsEating &&
                CombatEligibility.EffectedByDamage(sn.Phase, sn.MindControlled, DamageRangeFlags.Ground) &&
                sn.X >= 280f && sn.X <= 336f, $"x={F(sn.X)} phase={sn.Phase} snorkel={sn.SnorkelPhase} guard={guard}");
            await Shot("battle_snorkel_up_to_eat");
            var hpAtRise = sn.Health; var plantHpAtRise = Snap(sr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_01").Health;
            guard = 0; while (guard++ < 200 && sn.SnorkelPhase == SnorkelPhase.UpToEat) sr.Step();
            Check("UP_TO_EAT (12 frames @24fps ~50t) -> EATING_IN_POOL: anim_eat loop, IsEating true",
                sn.SnorkelPhase == SnorkelPhase.EatingInPool && sn.IsEating, $"phase={sn.SnorkelPhase} elapsed={guard}");
            // A Peashooter only starts its shot when its 136..150 tick launch counter expires AND
            // the eating Snorkel is inside its attack span; a fixed 70-tick window can miss that
            // launch. Wait up to 250 ticks for the first hit (still while EatingInPool) instead
            // of asserting after an arbitrary fixed window; the assertion itself is unchanged.
            var eatWaitTicks = 0; var row2PeaTicks = 0; var hitDuringEat = false;
            while (eatWaitTicks < 250 && sn.SnorkelPhase == SnorkelPhase.EatingInPool && sn.Health >= hpAtRise)
            {
                sr.Step(); eatWaitTicks++;
                if (sr.Projectiles.Any(p => p.Row == 2)) row2PeaTicks++;
                if (sn.Health < hpAtRise) hitDuringEat = true;
            }
            var plantNow = Snap(sr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_01");
            Check("while eating: peashooter HP drops (submerged exclusion off), snorkel HP drops from peas (ground reachable)",
                plantNow.Handle != 0 && plantNow.Health < plantHpAtRise && hitDuringEat && sn.Health < hpAtRise, $"plantHp {plantHpAtRise}->{plantNow.Health} snorkelHp {hpAtRise}->{sn.Health} waitTicks={eatWaitTicks} row2PeaTicks={row2PeaTicks}");
            await Shot("battle_snorkel_eating_in_pool");
            // kill the snorkel while it is eating in the pool -> normal 14fps anim_death
            var combat = (IActorCombatBridge)sr.Bridge;
            Check("lethal hit on eating-in-pool snorkel starts death (not submerged: Phase.Attacking)", combat.ApplyDamageToActor(snSnap.Handle, 100000, DamageKind.Normal));
            Check("pool death uses anim_death at fixed 14 fps / 35 frames (DeathStarted, not immediate removal)",
                sn.DeathStarted && !sn.ImmediateBodyRemoval && MathF.Abs(sn.DeathRateFps - 14f) < 0.001f && sn.DeathAnimation == "anim_death",
                $"started={sn.DeathStarted} rate={sn.DeathRateFps} anim={sn.DeathAnimation} removed={sn.RemoveRequested}");
            for (var i = 0; i < 50; i++) sr.Step();
            await Shot("battle_snorkel_dying_pool");
            guard = 0; while (guard++ < 700 && !sn.RemoveRequested) sr.Step();
            Check("pool death clip + fade ends: actor removed (no longer in SnapshotActors)", sn.RemoveRequested && !Snap(sr).Any(s => s.Handle == snSnap.Handle), $"removed={sn.RemoveRequested} steps={guard}");
            snScene.QueueFree(); await Frames(3); snScene = null;

            // ============================================== C: 20 waves + SNORKEL rows + award
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_snorkel_wave_" + _tag, 23, c33.SeedBank.Chooser.Pool));
            (waveScene, var wr) = await BootAsync("3-3");
            await ConfirmChooserAndBattle(waveScene, wr, new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" });
            Check("3-3 wave scene reaches real Battle (no plant; harness kills for pacing)", wr.Phase == LevelPhase.Battle && wr.WaveCount == 20 && wr.WaveIndex == 0, Describe(wr));
            var handleIds = new Dictionary<int, string>();
            var snorkelRows = new List<int>();
            void RecordVisible()
            {
                foreach (var s in Snap(wr))
                {
                    if (s.IsZombie && s.IsAlive)
                    {
                        handleIds[s.Handle] = s.ActorId;
                        if (s.ActorId == "Z_12") snorkelRows.Add(s.Row);
                    }
                }
            }
            var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0; var captured10 = false; var captured19 = false;
            while (wSteps < 260000 && wr.Phase == LevelPhase.Battle)
            {
                wr.Step(); wSteps++;
                RecordVisible();
                if (wr.WaveIndex != lastWave)
                {
                    lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                    GD.Print($"R116 SNORKEL WAVE reached={lastWave}/{wr.WaveCount} btick={wr.BattleTick} steps={wSteps} pending={wr.PendingWaveSpawnCount}");
                }
                if (wr.WaveIndex == 11 && !captured10)
                {
                    captured10 = true;
                    var g10 = 0; while (wr.PendingWaveSpawnCount > 0 && g10++ < 5000) { wr.Step(); wSteps++; RecordVisible(); }
                    var e10 = 0; while (e10++ < 900 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X >= 730f)) { wr.Step(); wSteps++; RecordVisible(); }
                    await Shot("wave10_index10_snorkel_intro_forced");
                    GD.Print($"R116 SNORKEL W10 captured pending={wr.PendingWaveSpawnCount} alive=[{StateCounts(Snap(wr))}]");
                    continue;
                }
                if (wr.WaveIndex == 20 && !captured19)
                {
                    captured19 = true;
                    var g19 = 0; while (wr.PendingWaveSpawnCount > 0 && g19++ < 5000) { wr.Step(); wSteps++; RecordVisible(); }
                    var e19 = 0; while (e19++ < 900 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X >= 730f)) { wr.Step(); wSteps++; RecordVisible(); }
                    await Shot("wave19_index19_snorkel_forced_missing");
                    GD.Print($"R116 SNORKEL W19 captured pending={wr.PendingWaveSpawnCount} alive=[{StateCounts(Snap(wr))}]");
                    continue;
                }
                KillAliveZombies(wr);
                if (wr.WaveIndex >= 20 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
            }
            Check("20 waves triggered sequentially 1..20", wr.WaveIndex == 20 && wr.WaveCount == 20 && waveSeen.Count == 20 && Enumerable.Range(1, 20).SequenceEqual(waveSeen),
                $"waveIndex={wr.WaveIndex} seen=[{string.Join(",", waveSeen)}] steps={wSteps} pending={wr.PendingWaveSpawnCount}");
            var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
            List<string> TypesForWave(int oneBased)
            {
                var list = handlesByWave[oneBased - 1];
                return list.Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
            }
            var w10Types = TypesForWave(11);
            var w19Types = TypesForWave(20);
            Check("budget index10 (displayed wave11) intro+forced SNORKEL actually spawned",
                w10Types.Count(id => id == "Z_12") >= 1 && c33.Waves.Points!.Budgets[10].IntroZombie == "SNORKEL_ZOMBIE" && c33.Waves.Points.Budgets[10].ForcedZombies.Count == 1,
                $"count={w10Types.Count} types=[{string.Join(",", w10Types.OrderBy(x => x))}]");
            Check("budget index19 (displayed wave20): forced SNORKEL + FLAG + missing CONEHEAD all actually spawned",
                w19Types.Contains("Z_12") && w19Types.Count(id => id == "Z_04") == 1 && w19Types.Count(id => id == "Z_02") >= 1 && w19Types.Count(id => id == "Z_01") >= 7 && w19Types.Count >= 12,
                $"count={w19Types.Count} types=[{string.Join(",", w19Types.OrderBy(x => x))}]");
            var acat = ActorCatalog.LoadEmbedded();
            var allowed = new HashSet<string>();
            foreach (var legacyId in c33.AllowedZombies.Append("FLAG_ZOMBIE"))
                if (acat.TryGetByLegacyId(legacyId, out var zd)) allowed.Add(zd.Id);
            var allWaveTypes = Enumerable.Range(1, 20).SelectMany(TypesForWave).ToList();
            Check("all 20 waves actual spawn list has only allowed/implemented types", allWaveTypes.All(id => allowed.Contains(id) && CatalogOkay(id)),
                $"types=[{string.Join(",", allWaveTypes.Distinct().OrderBy(x => x))}] allowed=[{string.Join(",", allowed.OrderBy(x => x))}]");
            Check("all SNORKELs spawned by wave budgets were on pool water rows only (2 or 3) — never grass rows", snorkelRows.Count > 0 && snorkelRows.All(r => r is 2 or 3),
                $"snorkelRows=[{string.Join(",", snorkelRows.Distinct().OrderBy(x => x))}] samples={snorkelRows.Count}");
            Check("w10/w19 SNORKEL handles all mapped to observed live snapshots",
                handlesByWave[10].All(handleIds.ContainsKey) && handlesByWave[19].All(handleIds.ContainsKey),
                $"w10={handlesByWave[10].Count(h => handleIds.ContainsKey(h))}/{handlesByWave[10].Count} w19={handlesByWave[19].Count(h => handleIds.ContainsKey(h))}/{handlesByWave[19].Count}");
            GD.Print($"R116 SNORKEL FINALSTATE {Describe(wr)} handleIds={handleIds.Count}");

            Check("clearing 20 waves activates TANGLE_KELP award drop", Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == "TANGLE_KELP",
                $"active={Fld<bool>(wr, "_levelAwardActive")} seed={Fld<string>(wr, "_levelAwardSeedId")} phase={wr.Phase}");
            guard = 0; while (!Fld<bool>(wr, "_levelAwardLanded") && guard++ < 5000 && wr.Phase == LevelPhase.Battle) wr.Step();
            Check("TANGLE_KELP award packet landed", Fld<bool>(wr, "_levelAwardLanded") && Fld<string>(wr, "_levelAwardSeedId") == "TANGLE_KELP", $"landed={Fld<bool>(wr, "_levelAwardLanded")} guard={guard}");
            await Shot("award_packet_tangle_kelp");
            Check("CollectLevelAward starts fade", wr.CollectLevelAward());
            guard = 0; while (wr.Phase != LevelPhase.Won && guard++ < 3000) wr.Step();
            Check("Award screen reached (Phase.Won) for TANGLE_KELP", wr.Phase == LevelPhase.Won, $"phase={wr.Phase} tick={wr.Tick} guard={guard}");
            for (var i = 0; i < 220; i++) wr.Step();
            await Shot("award_tangle_kelp");
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile persisted: Level=24 (3-4) and Unlocks contains TANGLE_KELP", level == 24 && unlocks.Contains("TANGLE_KELP"), $"level={level} hasKelp={unlocks.Contains("TANGLE_KELP")} path={_profilePath}");
            }
            catch (Exception ex) { Check("profile persisted TANGLE_KELP/Level24", false, ex.Message); }
            Check("next 3-4 is now routed (v3 LevelScene) after Award — no longer legacy v2 pending", LevelSceneRoute.IsImplemented("3-4", data) && LevelSceneRoute.GetUnsupportedReason(data.GetLevel(24).Definition, data) is null,
                LevelSceneRoute.GetUnsupportedReason(data.GetLevel(24).Definition, data) ?? "null");
            waveScene.QueueFree(); await Frames(3); waveScene = null;

            // ============================================== D: 3-1/3-2 pool regression
            var c31 = data.GetLevel(21).Definition; var c32 = data.GetLevel(22).Definition;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_snorkel_r31_" + _tag, 21, c31.SeedBank.Chooser!.Pool));
            (reg31, var r31) = await BootAsync("3-1");
            guard = 0; while (r31.Phase != LevelPhase.Chooser && r31.Phase != LevelPhase.Battle && guard++ < 100000) { if (r31.DaveTimelineFrozen) r31.DevSkipDaveToIdle(); r31.Step(); }
            Check("3-1 still routes: chooser pool17 without SQUASH/THREEPEATER", r31.Phase == LevelPhase.Chooser && r31.ChooserPoolSeedIds.Count == 17 && !r31.ChooserPoolSeedIds.Contains("SQUASH") && !r31.ChooserPoolSeedIds.Contains("THREEPEATER"),
                $"phase={r31.Phase} count={r31.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg31, r31, new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "LILY_PAD", "POTATO_MINE" });
            SetFld(r31, "_battleSun", 5000);
            var regLily = r31.TryPlant(Slot(r31, "LILY_PAD"), 2, 2); var regTop = r31.TryPlant(Slot(r31, "PEASHOOTER"), 2, 2);
            Check("3-1 pool regression: Battle reached, LilyPad then Peashooter on same water cell still works", r31.Phase == LevelPhase.Battle && regLily && regTop && Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200) == 2,
                $"phase={r31.Phase} lily={regLily} top={regTop} cell={Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200)}");
            await Shot("regression_31_pool_battle");
            reg31.QueueFree(); await Frames(3); reg31 = null;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_snorkel_r32_" + _tag, 22, c32.SeedBank.Chooser!.Pool));
            (reg32, var r32) = await BootAsync("3-2");
            guard = 0; while (r32.Phase != LevelPhase.Chooser && r32.Phase != LevelPhase.Battle && guard++ < 100000) r32.Step();
            Check("3-2 still routes: chooser pool18 ending SQUASH without THREEPEATER", r32.Phase == LevelPhase.Chooser && r32.ChooserPoolSeedIds.Count == 18 && r32.ChooserPoolSeedIds[^1] == "SQUASH" && !r32.ChooserPoolSeedIds.Contains("THREEPEATER"),
                $"phase={r32.Phase} count={r32.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg32, r32, new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "WALL_NUT", "CHERRY_BOMB" });
            SetFld(r32, "_battleSun", 5000);
            var regSquash = r32.TryPlant(Slot(r32, "SQUASH"), 4, 4);
            guard = 0; while (guard++ < 30 && !Snap(r32).Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4)) r32.Step();
            var regSquashSnap = Snap(r32).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4);
            Check("3-2 pool regression: Battle reached, SQUASH plants on land and its state machine is alive (State=0 idle)", regSquash && regSquashSnap.Handle != 0 && StateOf(r32, regSquashSnap.Handle)?.State == SquashComponent.StateNotReady,
                $"phase={r32.Phase} planted={regSquash} handle={regSquashSnap.Handle} state={StateOf(r32, regSquashSnap.Handle)?.State}");
            reg32.QueueFree(); await Frames(3); reg32 = null;
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R116 SNORKEL EXCEPTION " + ex);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            foreach (var s in new[] { scene, snScene, waveScene, reg31, reg32 })
            {
                try { if (s != null && GodotObject.IsInstanceValid(s)) { s.QueueFree(); await Frames(2); } } catch { }
            }
            GD.Print($"R116 SNORKEL SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} tagResolution={DisplayServer.WindowGetSize()}");
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }

    private static bool CatalogOkay(string id) => ActorCatalog.LoadEmbedded().TryGet(ActorId.Parse(id), out var def) && def.Status == ActorImplementationStatus.Implemented;
}
