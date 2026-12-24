using System;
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

/// <summary>R164 Round11 real-window burn regression (R5-01/02/03 + R5-V1/V2/V3).</summary>
public partial class R164BurnReview5Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r164-burn-review5";
    private string _tag = "r164burn";
    private uint _seed = 20261213u;
    private bool _wide;
    private int _passed, _failed;

    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R164 BURN PASS " : "R164 BURN FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }
    private void AssertProbe(bool ok, string name)
    {
        if (!ok) Check(name, false);
    }
    // Different actors each start _particleOrdinal at 0; Godot may auto-rename duplicate sibling
    // node names. Count/find surprise OneShots by their bound ReanimDefinition instead of name.
    private static List<OneShotReanimEffect> OneShotNodes(LevelScene scene) =>
        scene.FindChildren("*", "", true, false).OfType<OneShotReanimEffect>().ToList();
    private static bool IsSurpriseNode(OneShotReanimEffect e) =>
        e.GetChildren().OfType<ReanimPlayer>().Any(p => p.Definition?.Name == "Zombie_surprise");
    private static int SurpriseNodeCount(LevelScene scene) => OneShotNodes(scene).Count(IsSurpriseNode);
    private static OneShotReanimEffect? LastSurpriseNode(LevelScene scene) =>
        OneShotNodes(scene).LastOrDefault(IsSurpriseNode);
    private static List<LimbParticleNode> LimbNodes(LevelScene scene) =>
        scene.FindChildren("*", "", true, false).OfType<LimbParticleNode>().ToList();
    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Frames(1);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no image"); return; }
        Directory.CreateDirectory(_outDir);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), path);
    }
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static bool AddMethodResult(object? result) => result is bool b && b;
    private static int EffectiveCanvasZ(Node? node)
    {
        var z = 0;
        for (Node? n = node; n is CanvasItem ci; n = n.GetParent())
        {
            z += ci.ZIndex;
            if (!ci.ZAsRelative) break;
        }
        return z;
    }
    private string WriteProfile(LevelDef level, string name)
    {
        var unlocks = level.Definition.SeedBank?.Chooser?.Pool?.ToList() ?? new List<string>();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = 1,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["StorePurchases"] = new Dictionary<string, int>(),
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }
    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }
    private async Task<(LevelScene Scene, LevelRuntime Rt)> OpenBattle(string profileName, string levelId = "1-1")
    {
        var level = GameDataLoader.LoadEmbedded().Levels.First(l => l.Definition.Id == levelId);
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(level, profileName));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene); await Frames(3);
        var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            var pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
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
    private static (Actor Actor, ZombieActor Z) SpawnZ(LevelRuntime rt, string id, float x, int row)
    {
        var rowY = (float)BoardGeometry.GridToPixelY(0, row, rt.Plan.Terrain);
        var h = rt.Bridge.Spawn(new ActorSpawnRequest(id, x, rowY, row, true, false, string.Empty, Array.Empty<string>()));
        var node = NodeFor(rt, h.Id) as ZombieActor ?? throw new Exception("spawn node missing " + id);
        return (node, node);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], System.Globalization.CultureInfo.InvariantCulture);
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
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            PVZGodotZP.UI.Menus.MenuSettings.EnsureLoaded();
            PVZGodotZP.UI.Menus.MenuSettings.Widescreen16x9 = _wide;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
            PVZGodotZP.UI.WidescreenLayout.ApplyDisplayMode(_wide, false);
            await Frames(4);
            var display = DisplayServer.GetName();
            var visible = GetViewport().GetVisibleRect().Size;
            GD.Print($"R164 BURN META tag={_tag} wide={_wide} display={display} visible={visible.X}x{visible.Y}");
            Check("real window (not headless)", display != "headless", "display=" + display);

            // ---------- Scene A: R5-V1/V2/V3 headless Z_01; R5-01 burning balloon ----------
            var (sa, rt) = await OpenBattle("r164_burn_a_" + _tag); scene = sa;
            sa.SetZombieHealthDisplayEnabled(true);
            await Frames(2);
            var host = (IActorHost)rt.Bridge;
            var (actorA, na) = SpawnZ(rt, "Z_01", 330f, 2);
            await Frames(2); na.SyncVisualFrame(); await Frames(1);
            var za = na.State;
            Check("health overlay initial visible for Z_01", na.HealthOverlayVisible, "visible=" + na.HealthOverlayVisible);
            var drained = ActorSimulation.ApplyDamage(za, 200, DamageKind.Normal, host);
            na.SyncVisualFrame(); await Frames(2);
            Check("Z_01 ordinary damage drops head: HeadDropped, alive, Sprite.Visible, overlay visible",
                !drained && za.HeadDropped && za.IsAlive && na.Sprite != null && na.Sprite.Visible && na.HealthOverlayVisible,
                $"drained={drained} head={za.HeadDropped} hp={za.Health} alive={za.IsAlive} overlay={na.HealthOverlayVisible}");
            var limbs = na.LimbParticles.ToList();
            Check("headless drop created manual-step limb particles before burn", limbs.Count > 0 && limbs.All(p => p.ManualStep),
                "count=" + limbs.Count + " manual=" + string.Join(",", limbs.Select(p => p.ManualStep)));
            var ages0 = limbs.Select(p => p.State?.Age ?? -1).ToArray();
            var pos0 = limbs.Select(p => p.Position).ToArray();
            for (var i = 0; i < 6; i++) rt.Step();
            await Frames(1);
            var agesControl = na.LimbParticles.Select(p => p.State?.Age ?? -1).ToArray();
            var posControl = na.LimbParticles.Select(p => p.Position).ToArray();
            Check("limb particle control steps before burn: age grows and position moves",
                agesControl.Length > 0 && agesControl.Zip(ages0, (a, b) => a > b).All(x => x) &&
                posControl.Zip(pos0, (a, b) => a.DistanceTo(b) > 0.001f).Any(x => x),
                $"ages {string.Join(",", ages0)} -> {string.Join(",", agesControl)} pos {string.Join(";", pos0)} -> {string.Join(";", posControl)}");
            var ageTicks0 = za.AgeTicks;
            var rng0 = host is IActorHost ? host.Rng.StateHash() : 0;
            var okBurnA = ActorSimulation.ApplyBurn(za, host);
            na.SyncVisualFrame(); await Frames(2);
            Check("R5-01/R4-01 headless Z_01 enters IsBurnedPhase 300 ticks: alive=false, body Sprite.Visible=true, Health unchanged, no AshDeath",
                okBurnA && za.IsBurnedPhase && za.BurnedPhaseCounter == 300 && !za.IsAlive && !za.RemoveRequested &&
                !za.AshDeathStarted && za.Health > 0 && na.Sprite!.Visible,
                $"burn={okBurnA} phase={za.IsBurnedPhase} counter={za.BurnedPhaseCounter} alive={za.IsAlive} health={za.Health} sprite={na.Sprite!.Visible}");
            var bodyA = na.Sprite.Body!;
            var tintA = bodyA.Tint; var addA = bodyA.ExtraAdditiveColor;
            Check("R5-V1 burned body opaque black tint + black additive (additive disabled), still visible",
                bodyA.Visible && tintA.R < 0.001f && tintA.G < 0.001f && tintA.B < 0.001f && tintA.A > 0.999f &&
                addA.R < 0.001f && addA.G < 0.001f && addA.B < 0.001f && !bodyA.HasExtraAdditivePass,
                $"tint={tintA} additive={addA} hasAddPass={bodyA.HasExtraAdditivePass} bodyVisible={bodyA.Visible}");
            Check("R5-V3 health overlay remains visible on burned body (opacity/number content label active)",
                na.HealthOverlayVisible && na.Sprite.Visible, "overlay=" + na.HealthOverlayVisible);
            var cursor0 = bodyA.Cursor; var clip0 = bodyA.CurrentAnimation?.Name ?? string.Empty;
            var ageBefore = za.AgeTicks;
            var limbAgesBurn0 = na.LimbParticles.Select(p => p.State?.Age ?? -1).ToArray();
            var limbPosBurn0 = na.LimbParticles.Select(p => p.Position).ToArray();
            for (var i = 0; i < 12; i++) rt.Step();
            na.SyncVisualFrame(); await Frames(2);
            var bodyA2 = na.Sprite.Body!;
            var limbAgesBurn12 = na.LimbParticles.Select(p => p.State?.Age ?? -1).ToArray();
            var limbPosBurn12 = na.LimbParticles.Select(p => p.Position).ToArray();
            Check("R5-V2 after burn 12 ticks: detached head/arm particles continue age+position (not frozen)",
                limbAgesBurn12.Length > 0 && limbAgesBurn12.Zip(limbAgesBurn0, (a, b) => a > b).All(x => x) &&
                limbPosBurn12.Zip(limbPosBurn0, (a, b) => a.DistanceTo(b) > 0.001f).Any(x => x),
                $"ages {string.Join(",", limbAgesBurn0)} -> {string.Join(",", limbAgesBurn12)} pos {string.Join(";", limbPosBurn0)} -> {string.Join(";", limbPosBurn12)}");
            Check("R5-V1/R5-03 burned body held: AutoAdvance=false, Speed=0, cursor/clip unchanged; AgeTicks+12 and counter=288",
                !bodyA2.AutoAdvance && MathF.Abs(bodyA2.Speed) < 0.0001f && MathF.Abs(bodyA2.Cursor - cursor0) < 0.0001f &&
                (bodyA2.CurrentAnimation?.Name ?? string.Empty) == clip0 && za.AgeTicks == ageBefore + 12 && za.BurnedPhaseCounter == 288,
                $"auto={bodyA2.AutoAdvance} speed={bodyA2.Speed} cursor {F(cursor0)}->{F(bodyA2.Cursor)} clip={clip0}->{bodyA2.CurrentAnimation?.Name} age {ageBefore}->{za.AgeTicks} counter={za.BurnedPhaseCounter}");
            Check("R5-V3 health overlay still visible after 12 burned ticks", na.HealthOverlayVisible && na.Sprite.Visible,
                "overlay=" + na.HealthOverlayVisible);
            Check("R5-V1 burned body remains black after 12 ticks", bodyA2.Tint.R < 0.001f && bodyA2.ExtraAdditiveColor.R < 0.001f,
                $"tint={bodyA2.Tint} add={bodyA2.ExtraAdditiveColor}");
            await Shot("burned_headless_t12");

            var (nodeB, nb) = SpawnZ(rt, "Z_17", 560f, 3);
            await Frames(2); nb.SyncVisualFrame(); await Frames(1);
            var zb = nb.State;
            var hb = zb.Health;
            var okBurnB = ActorSimulation.ApplyBurn(zb, host);
            nb.SyncVisualFrame(); await Frames(2);
            var bb = nb.Sprite!.Body!;
            Check("R5-01 flying balloon ApplyBurn enters shared IsBurnedPhase 300 and IsAlive=false, state=Burned",
                okBurnB && zb.IsBurnedPhase && zb.BurnedPhaseCounter == 300 && zb.State == BalloonComponent.StateBurned &&
                !zb.IsAlive && !zb.Flying && !zb.AshDeathStarted && !zb.RemoveRequested && zb.Health == hb &&
                bb.Visible && bb.Tint.R < 0.001f && bb.ExtraAdditiveColor.R < 0.001f,
                $"burn={okBurnB} phase={zb.IsBurnedPhase} counter={zb.BurnedPhaseCounter} state={zb.State} alive={zb.IsAlive} tint={bb.Tint} sprite={nb.Sprite.Visible}");
            var hpBeforeDamage = zb.Health;
            var dRet = ActorSimulation.ApplyDamage(zb, 10, DamageKind.Normal, host);
            var burnRet2 = ActorSimulation.ApplyBurn(zb, host);
            Check("R5-01 burning balloon rejects normal damage and re-burn: HP/state unchanged, no charred/removal",
                !dRet && !burnRet2 && zb.Health == hpBeforeDamage && zb.IsBurnedPhase && !zb.AshDeathStarted &&
                !zb.RemoveRequested && zb.BurnedPhaseCounter == 300,
                $"damageRet={dRet} hp={zb.Health} reburnRet={burnRet2} ash={zb.AshDeathStarted} removed={zb.RemoveRequested} counter={zb.BurnedPhaseCounter}");
            await Shot("burned_balloon_t0");

            // R5-V1 shield group + R5-03 eating door-arm pose survives burn (Z_07 screen-door)
            var (sdActor, sdNode) = SpawnZ(rt, "Z_07", 600f, 1);
            await Frames(2); sdNode.SyncVisualFrame(); await Frames(2);
            var sd = sdNode.State;
            Check("Z_07 screen-door spawned with shield health", sd.ShieldHealth > 0 && sdNode.Sprite?.Body != null,
                $"shield={sd.ShieldHealth}/{sd.ShieldMaxHealth} type={sd.ActiveShieldType}");
            sd.Phase = ActorPhase.Attacking;
            sdNode.SyncVisualFrame(); await Frames(2);
            var armPoseBefore = (int)typeof(ZombieActor).GetField("_shieldArmPose", Flags)!.GetValue(sdNode)!;
            Check("screen-door eating pose applied before burn (_shieldArmPose==1)", armPoseBefore == 1, "pose=" + armPoseBefore);
            var sdDmg = ActorSimulation.ApplyDamage(sd, sd.Health - 70, DamageKind.Normal, host, DamageFlags.BypassShield);
            sdNode.SyncVisualFrame(); await Frames(2);
            var sdBurn = ActorSimulation.ApplyBurn(sd, host);
            sdNode.SyncVisualFrame(); await Frames(2);
            var sdBody = sdNode.Sprite!.Body!;
            var armPoseAfter = (int)typeof(ZombieActor).GetField("_shieldArmPose", Flags)!.GetValue(sdNode)!;
            Check("R5-V1 burned shield group opaque black tint+additive; body black",
                sdBurn && sd.IsBurnedPhase && sdBody.Tint.R < 0.001f && sdBody.ShieldTint.R < 0.001f &&
                sdBody.ShieldAdditiveColor.R < 0.001f && !sdBody.HasShieldExtraAdditivePass,
                $"burn={sdBurn} phase={sd.IsBurnedPhase} bodyTint={sdBody.Tint} shieldTint={sdBody.ShieldTint} shieldAdd={sdBody.ShieldAdditiveColor} shieldAddPass={sdBody.HasShieldExtraAdditivePass}");
            Check("R5-03 burning eating screen-door keeps door-arm pose (_shieldArmPose==1, not reset by IsAlive=false)",
                armPoseAfter == 1 && sd.Phase == ActorPhase.Attacking && sd.ShieldHealth > 0,
                $"pose {armPoseBefore}->{armPoseAfter} phase={sd.Phase} shield={sd.ShieldHealth}");
            sa.QueueFree(); await Frames(3); scene = null;

            // ---------- Scene B: R5-V3 Dancer armraise burn hold + AgeTicks/spotlight ----------
            var (sb, rtb) = await OpenBattle("r164_burn_b_" + _tag); scene = sb;
            sb.SetZombieHealthDisplayEnabled(true); await Frames(2);
            var hostb = (IActorHost)rtb.Bridge;
            var (nodeD, nd) = SpawnZ(rtb, "Z_09", 380f, 1);
            await Frames(2); nd.SyncVisualFrame(); await Frames(1);
            var zd = nd.State;
            var dSpec = zd.Definition.Dancer!;
            var dmgD = ActorSimulation.ApplyDamage(zd, zd.Health - 70, DamageKind.Normal, hostb);
            nd.SyncVisualFrame(); await Frames(2);
            Check("Dancer staged headless alive at 70 hp", !dmgD && zd.HeadDropped && zd.IsAlive && zd.Health == 70,
                $"dmgRet={dmgD} head={zd.HeadDropped} hp={zd.Health} alive={zd.IsAlive}");
            var tickGuard = 0;
            while (!NightZombieRules.DanceBlocksWalk(hostb.Tick, dSpec.DanceFrameTicks, dSpec.DanceFrameCount, dSpec.DanceWalkLastFrame) && tickGuard++ < 1000) rtb.Step();
            zd.State = DancerComponent.StateDancingLeft; zd.StateTimer = 0;
            nd.SyncVisualFrame(); await Frames(2);
            var db = nd.Sprite!.Body!;
            Check("Dancer armraise pose is AutoAdvance=true before burn", db.CurrentAnimation?.Name == dSpec.RaiseAnimation && db.AutoAdvance,
                $"tick={hostb.Tick} guard={tickGuard} clip={db.CurrentAnimation?.Name} auto={db.AutoAdvance}");
            var dCursor0 = db.Cursor; var dAge0 = zd.AgeTicks;
            var dOk = ActorSimulation.ApplyBurn(zd, hostb);
            nd.SyncVisualFrame(); await Frames(2);
            Check("R5-03 Dancer burned: IsBurnedPhase, body visible black, state stays DancingLeft",
                dOk && zd.IsBurnedPhase && !zd.IsAlive && zd.State == DancerComponent.StateDancingLeft &&
                nd.Sprite.Visible && nd.Sprite.Body!.Tint.R < 0.001f && nd.Sprite.Body.AutoAdvance == false,
                $"burn={dOk} phase={zd.IsBurnedPhase} state={zd.State} alive={zd.IsAlive} auto={nd.Sprite.Body!.AutoAdvance} tint={nd.Sprite.Body.Tint}");
            for (var i = 0; i < 12; i++) rtb.Step();
            nd.SyncVisualFrame(); await Frames(2);
            var db2 = nd.Sprite!.Body!;
            Check("R5-03 Dancer burn animation frozen: AutoAdvance=false, cursor unchanged, armraise clip kept; Dancer state/timer frozen but AgeTicks+12",
                !db2.AutoAdvance && MathF.Abs(db2.Cursor - dCursor0) < 0.0001f && db2.CurrentAnimation?.Name == dSpec.RaiseAnimation &&
                zd.State == DancerComponent.StateDancingLeft && zd.StateTimer == 0 && zd.AgeTicks == dAge0 + 12 && zd.BurnedPhaseCounter == 288,
                $"auto={db2.AutoAdvance} cursor {F(dCursor0)}->{F(db2.Cursor)} clip={db2.CurrentAnimation?.Name} state={zd.State} timer={zd.StateTimer} age {dAge0}->{zd.AgeTicks} counter={zd.BurnedPhaseCounter}");
            var spot = nd.FindChild("DancerSpotlightFront", true, false) as CanvasItem;
            var rgb = DancerSpotlightRules.RgbForAge(zd.AgeTicks);
            var expCol = new Color(rgb.R / 255f, rgb.G / 255f, rgb.B / 255f);
            Check("R5-03 burned Dancer spotlight still visible and color follows advanced AgeTicks",
                spot != null && spot.Visible && MathF.Abs(spot.Modulate.R - expCol.R) < 0.01f && MathF.Abs(spot.Modulate.G - expCol.G) < 0.01f && MathF.Abs(spot.Modulate.B - expCol.B) < 0.01f,
                spot == null ? "no spotlight" : $"visible={spot.Visible} modulate={spot.Modulate} expected={expCol} age={zd.AgeTicks}");
            await Shot("burned_dancer_t12");
            sb.QueueFree(); await Frames(3); scene = null;

            // ---------- Scene C: R5-02 Dying reached by area Burn(127) and RowBurn; cold clear ----------
            var (sc, rtc) = await OpenBattle("r164_burn_c_" + _tag); scene = sc;
            await Frames(2);
            var hostc = (IActorHost)rtc.Bridge;
            var combat = (IActorCombatBridge)rtc.Bridge;
            var (nodeE, ne) = SpawnZ(rtc, "Z_01", 380f, 3);
            await Frames(2); ne.SyncVisualFrame();
            var ze = ne.State;
            var lethalE = ActorSimulation.ApplyDamage(ze, 10000, DamageKind.Normal, hostc);
            Check("Dying area-burn victim staged: lethal normal damage -> Phase Dying, not removed, HeadDropped",
                lethalE && ze.Phase == ActorPhase.Dying && !ze.IsAlive && !ze.RemoveRequested && ze.HeadDropped,
                $"lethal={lethalE} phase={ze.Phase} alive={ze.IsAlive} removed={ze.RemoveRequested} head={ze.HeadDropped}");
            var area = new AreaDamageSpec(ze.X + 30f, ze.Y + 50f, 130f, ze.Row, 0, 1800, DamageKind.Explosion, DamageFlags.Burn, DamageRangeFlags.All);
            var areaHits = combat.ApplyAreaDamage(area);
            Check("R5-02 real bridge ApplyAreaDamage(flags=Burn, range=127) reaches DYING -> immediate DieWithLoot (no charred)",
                areaHits >= 1 && ze.RemoveRequested && ze.Phase == ActorPhase.Dead && ze.ImmediateBodyRemoval &&
                !ze.IsBurnedPhase && !ze.AshDeathStarted,
                $"hits={areaHits} removed={ze.RemoveRequested} phase={ze.Phase} immediate={ze.ImmediateBodyRemoval} burned={ze.IsBurnedPhase} ash={ze.AshDeathStarted}");

            var (nodeF, nf) = SpawnZ(rtc, "Z_01", 380f, 4);
            await Frames(2); nf.SyncVisualFrame();
            var zf = nf.State;
            var lethalF = ActorSimulation.ApplyDamage(zf, 10000, DamageKind.Normal, hostc);
            zf.ChilledTicks = 150; zf.IceTrapTicks = 80;
            var rowHits = hostc.RowBurnRequest(zf, 4, DamageRangeFlags.All);
            Check("R5-02 real RowBurnRequest(127) reaches DYING -> RemoveColdEffects both counters zero then immediate DieWithLoot",
                lethalF && rowHits >= 1 && zf.RemoveRequested && zf.Phase == ActorPhase.Dead && zf.ImmediateBodyRemoval &&
                zf.ChilledTicks == 0 && zf.IceTrapTicks == 0 && !zf.IsBurnedPhase && !zf.AshDeathStarted,
                $"hits={rowHits} removed={zf.RemoveRequested} phase={zf.Phase} chilled={zf.ChilledTicks} ice={zf.IceTrapTicks} burned={zf.IsBurnedPhase} ash={zf.AshDeathStarted}");

            // ---------- Scene C continued: R5-02 running mower on DYING and BURNED zombies ----------
            var mowerRow = 2;
            var idleGuard = 0;
            while (rtc.MowerPhaseFor(mowerRow) != MowerPhase.Idle && idleGuard++ < 600) rtc.Step();
            Check("mower row2 is Idle before staged contact", rtc.MowerPhaseFor(mowerRow) == MowerPhase.Idle, "guard=" + idleGuard);
            var (trigActor, trigNode) = SpawnZ(rtc, "Z_01", 70f, mowerRow);
            await Frames(2); trigNode.SyncVisualFrame();
            var trigState = trigNode.State;
            var mowerTriggerGuard = 0;
            while (rtc.MowerKills(mowerRow) == 0 && mowerTriggerGuard++ < 1500) rtc.Step();
            Check("running mower triggered by a live zombie in row2", rtc.MowerKills(mowerRow) >= 1 &&
                rtc.MowerPhaseFor(mowerRow) == MowerPhase.Running && trigState.MowerSquashStarted,
                $"kills={rtc.MowerKills(mowerRow)} phase={rtc.MowerPhaseFor(mowerRow)} squash={trigState.MowerSquashStarted} guard={mowerTriggerGuard} trigX={trigState.X} row={trigState.Row} alive={trigState.IsAlive} head={trigState.HeadDropped} hp={trigState.Health} phaseState={trigState.Phase} mowerX={rtc.MowerX(mowerRow)} rtPhase={rt.Phase} tick={rtc.BattleTick}");

            var dyingMowerX = MathF.Min(720f, rtc.MowerX(mowerRow) + 160f);
            var (mActor, mNode) = SpawnZ(rtc, "Z_01", dyingMowerX, mowerRow);
            await Frames(2); mNode.SyncVisualFrame();
            var mState = mNode.State;
            var mDmg = ActorSimulation.ApplyDamage(mState, 10000, DamageKind.Normal, hostc);
            mNode.SyncVisualFrame(); await Frames(2);
            var mHeadBeforePuff = mState.HeadDropped;
            var mArmBeforePuff = mState.ArmDropped;
            var armEventsBeforePuff = rtc.ActorEvents.Count(e => e.Kind == "ArmDropped");
            var killsBeforeMowDying = rtc.MowerKills(mowerRow);
            var puffsBefore = rtc.ActorEvents.Count(e => e.Kind == "OneShotReanim");
            var mowerGuardD = 0;
            while (!mState.RemoveRequested && rtc.MowerPhaseFor(mowerRow) == MowerPhase.Running && mowerGuardD++ < 300) rtc.Step();
            var puffsAfter = rtc.ActorEvents.Count(e => e.Kind == "OneShotReanim");
            Check("R5-02 running mower puff-kills DYING zombie immediately: RemoveRequested, no MowerSquash overlay, kills+1, emits Puff reanim",
                mDmg && mState.RemoveRequested && mState.Phase == ActorPhase.Dead && mState.ImmediateBodyRemoval &&
                !mState.MowerSquashStarted && rtc.MowerKills(mowerRow) > killsBeforeMowDying && puffsAfter > puffsBefore,
                $"puffs {puffsBefore}->{puffsAfter} dmg={mDmg} removed={mState.RemoveRequested} phase={mState.Phase} immediate={mState.ImmediateBodyRemoval} squash={mState.MowerSquashStarted} kills={rtc.MowerKills(mowerRow)} before={killsBeforeMowDying} guard={mowerGuardD} mowerX={F(rtc.MowerX(mowerRow))}");
            var armEventsAfterPuff = rtc.ActorEvents.Count(e => e.Kind == "ArmDropped");
            Check("R6-D1 dying mower puff DropArm(0): pre-existing HeadDropped kept, ArmDropped false->true + ArmDropped event",
                mHeadBeforePuff && !mArmBeforePuff && mState.HeadDropped && mState.ArmDropped &&
                armEventsAfterPuff > armEventsBeforePuff,
                $"head {mHeadBeforePuff}->{mState.HeadDropped} arm {mArmBeforePuff}->{mState.ArmDropped} armReq={mState.ArmDropParticleRequested} armEvents {armEventsBeforePuff}->{armEventsAfterPuff}");
            await Frames(2);
            var puffNode = sc.FindChildren("OneShotReanim_Puff_*", "", true, false).OfType<OneShotReanimEffect>().LastOrDefault();
            var puffPlayer = puffNode?.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var puffCursor0 = puffPlayer?.Cursor ?? -1f;
            var cloudNode = sc.FindChildren("ParticleEffect_mower_cloud_*", "", true, false).OfType<ParticleEffectNode>().LastOrDefault();
            for (var i = 0; i < 3; i++) rtc.Step();
            await Frames(2);
            var puffCursor1 = puffPlayer?.Cursor ?? -1f;
            Check("R6-V1 mower Puff OneShot node exists with bound ReanimPlayer Definition/anim_puff, non-empty draw and advancing cursor",
                puffNode != null && puffNode.Visible && puffPlayer != null && puffPlayer.Definition?.Name == "Puff" &&
                puffPlayer.CurrentAnimation?.Name == "anim_puff" && puffPlayer.Visible && puffPlayer.LastDrawnPartCount > 0 &&
                puffCursor1 > puffCursor0 + 0.001f,
                puffNode == null ? "no OneShotReanim_Puff node" :
                    $"children={puffNode.GetChildCount()} def={puffPlayer?.Definition?.Name} anim={puffPlayer?.CurrentAnimation?.Name} parts={puffPlayer?.LastDrawnPartCount} cursor {F(puffCursor0)}->{F(puffCursor1)} vis={puffPlayer?.Visible}");
            Check("R6-D1 mower puff emits decoded mower_cloud particle at (X+110,Y,z=row*10+1) and draws",
                cloudNode != null && cloudNode.State?.Name == "mower_cloud" && cloudNode.Visible && cloudNode.DrawnItemCount > 0,
                cloudNode == null ? "no ParticleEffect_mower_cloud node" :
                    $"name={cloudNode.State?.Name} visible={cloudNode.Visible} drawn={cloudNode.DrawnItemCount} pos={cloudNode.Position}");

            var burnedMowerX = MathF.Min(740f, rtc.MowerX(mowerRow) + 160f);
            var (bActor, bNode) = SpawnZ(rtc, "Z_01", burnedMowerX, mowerRow);
            await Frames(2); bNode.SyncVisualFrame();
            var bState = bNode.State;
            var bArmBeforePuff = bState.ArmDropped;
            var bDmg = ActorSimulation.ApplyDamage(bState, 200, DamageKind.Normal, hostc);
            bNode.SyncVisualFrame(); await Frames(2);
            var bBurn = ActorSimulation.ApplyBurn(bState, hostc);
            bNode.SyncVisualFrame(); await Frames(2);
            var killsBeforeMowBurned = rtc.MowerKills(mowerRow);
            var mowerGuardB = 0;
            while (!bState.RemoveRequested && rtc.MowerPhaseFor(mowerRow) == MowerPhase.Running && mowerGuardB++ < 300) rtc.Step();
            Check("R5-02 running mower puff-kills burning IsBurnedPhase zombie: IsBurnedPhase/ImmediateBodyRemoval, no MowerSquash, kills+1",
                bDmg == false && bBurn && bState.RemoveRequested && bState.Phase == ActorPhase.Dead && bState.ImmediateBodyRemoval &&
                bState.IsBurnedPhase && !bState.MowerSquashStarted && rtc.MowerKills(mowerRow) > killsBeforeMowBurned &&
                !bArmBeforePuff && bState.ArmDropped,
                $"dmg={bDmg} burn={bBurn} removed={bState.RemoveRequested} phase={bState.Phase} immediate={bState.ImmediateBodyRemoval} burned={bState.IsBurnedPhase} squash={bState.MowerSquashStarted} kills={rtc.MowerKills(mowerRow)} before={killsBeforeMowBurned} guard={mowerGuardB} mowerX={F(rtc.MowerX(mowerRow))}");

            // R6-01: alive Digger is in the MowDown Puff table -> immediate Puff+Drop*+DieWithLoot, no 51-tick squash.
            var aliveDiggerX = MathF.Min(740f, rtc.MowerX(mowerRow) + 160f);
            var (dgActor, dgNode) = SpawnZ(rtc, "Z_18", aliveDiggerX, mowerRow);
            await Frames(2); dgNode.SyncVisualFrame();
            var dgState = dgNode.State;
            var dgAliveBefore = dgState.IsAlive;
            var dgHeadBefore = dgState.HeadDropped;
            var dgArmBefore = dgState.ArmDropped;
            var dgHelmTypeBefore = dgState.HelmetType;
            var dgKillsBefore = rtc.MowerKills(mowerRow);
            var dgGuard = 0;
            while (!dgState.RemoveRequested && rtc.MowerPhaseFor(mowerRow) == MowerPhase.Running && dgGuard++ < 300) rtc.Step();
            var dgPuffNode = sc.FindChildren("OneShotReanim_Puff_*", "", true, false).OfType<OneShotReanimEffect>().LastOrDefault();
            Check("R6-01 alive Digger mower hit takes Puff+DropHead/Arm/Helm+DieWithLoot immediately (no MowerSquash), Puff node exists",
                dgAliveBefore && dgState.RemoveRequested && dgState.Phase == ActorPhase.Dead && dgState.ImmediateBodyRemoval &&
                !dgState.MowerSquashStarted && rtc.MowerKills(mowerRow) > dgKillsBefore && dgGuard < 300 &&
                !dgHeadBefore && !dgArmBefore && dgState.HeadDropped && dgState.ArmDropped &&
                (dgHelmTypeBefore == 0 || (dgState.HelmetHealth == 0 && dgState.HelmetType == 0)) && dgPuffNode != null,
                $"aliveBefore={dgAliveBefore} removed={dgState.RemoveRequested} phase={dgState.Phase} immediate={dgState.ImmediateBodyRemoval} squash={dgState.MowerSquashStarted} kills={rtc.MowerKills(mowerRow)} before={dgKillsBefore} guard={dgGuard} head {dgHeadBefore}->{dgState.HeadDropped} arm {dgArmBefore}->{dgState.ArmDropped} helm {dgHelmTypeBefore}->{dgState.HelmetType}/{dgState.HelmetHealth} puff={(dgPuffNode != null)}");

            sc.QueueFree(); await Frames(3); scene = null;

            // ---------- Scene D: R6-02 mower gates + R6-V1 Digger_rising_dirt/Zombie_surprise OneShots ----------
            var (sd2, rtd) = await OpenBattle("r164_burn_d_" + _tag); scene = sd2; await Frames(2);
            var hostd = (IActorHost)rtd.Bridge;
            var (mcActor, mcNode) = SpawnZ(rtd, "Z_01", -30f, mowerRow);
            await Frames(2); mcNode.SyncVisualFrame();
            var mcState = mcNode.State;
            var mcCtl = ActorSimulation.StartMindControlled(mcState, hostd);
            var mcKillsBefore = rtd.MowerKills(mowerRow);
            for (var i = 0; i < 12; i++) rtd.Step();
            Check("R6-02 mower EffectedByDamage(127) rejects MindControlled: row1 mower stays Idle/kills0, MC zombie alive despite overlap",
                mcCtl && mcState.MindControlled && mcState.IsAlive && !mcState.RemoveRequested &&
                rtd.MowerKills(mowerRow) == mcKillsBefore && rtd.MowerPhaseFor(mowerRow) == MowerPhase.Idle,
                $"ctl={mcCtl} mc={mcState.MindControlled} alive={mcState.IsAlive} removed={mcState.RemoveRequested} x={F(mcState.X)} kills={rtd.MowerKills(mowerRow)}/{mcKillsBefore} mower={rtd.MowerPhaseFor(mowerRow)}");
            // Remove the MC actor without the mower, then reuse the same Idle row for the TangleKelp gate.
            AssertProbe(ActorSimulation.DieWithLoot(mcState, hostd), "MC gate actor removable after gate check");
            for (var i = 0; i < 3; i++) rtd.Step();

            var (tkActor, tkNode) = SpawnZ(rtd, "Z_01", -30f, mowerRow);
            await Frames(2); tkNode.SyncVisualFrame();
            var tkState = tkNode.State;
            tkState.TangleKelpGrabberHandle = 424242;
            tkState.TangleKelpDraggedUnder = true;
            tkState.AiEnabled = false;
            var tkKillsBefore = rtd.MowerKills(mowerRow);
            for (var i = 0; i < 6; i++) rtd.Step();
            Check("R6-02 mower skips IsTangleKelpTarget (locked/dragged) while physically overlapping: row0 Idle/kills0, target alive",
                tkState.IsTangleKelpTarget && tkState.IsAlive && !tkState.RemoveRequested &&
                rtd.MowerKills(mowerRow) == tkKillsBefore && rtd.MowerPhaseFor(mowerRow) == MowerPhase.Idle,
                $"tangle={tkState.IsTangleKelpTarget} alive={tkState.IsAlive} removed={tkState.RemoveRequested} x={F(tkState.X)} kills={rtd.MowerKills(mowerRow)}/{tkKillsBefore} mower={rtd.MowerPhaseFor(mowerRow)}");

            var (oneShotActor, oneShotNode) = SpawnZ(rtd, "Z_01", 300f, 3);
            await Frames(2); oneShotNode.SyncVisualFrame();
            var os = oneShotNode.State;
            oneShotNode.OnActorEvent(new ActorEvent(ActorEventType.OneShotReanim, os.Handle, os.ActorId,
                0, os.Row * 10 + 2, 0, 0, os.X, os.Y, 0, "Digger_rising_dirt||24|0"));
            await Frames(2);
            var dirtNode = sd2.FindChildren("OneShotReanim_Digger_rising_dirt_*", "", true, false).OfType<OneShotReanimEffect>().LastOrDefault();
            var dirtPlayer = dirtNode?.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var dirtCursor0 = dirtPlayer?.Cursor ?? -1f;
            for (var i = 0; i < 3; i++) rtd.Step();
            await Frames(2);
            var dirtCursor1 = dirtPlayer?.Cursor ?? -1f;
            Check("R6-V1 Digger_rising_dirt OneShot really spawns: node exists, child ReanimPlayer bound to Definition/timeline, draws, cursor advances",
                dirtNode != null && dirtNode.GetChildCount() > 0 && dirtPlayer != null && dirtPlayer.Definition != null &&
                dirtPlayer.CurrentAnimation != null && dirtPlayer.LastDrawnPartCount > 0 && dirtCursor1 > dirtCursor0 + 0.001f &&
                MathF.Abs(dirtCursor1 - 0.6912f) < 0.002f && !dirtNode.IsFollowAttached,
                dirtNode == null ? "no OneShotReanim_Digger_rising_dirt node" :
                    $"children={dirtNode.GetChildCount()} def={dirtPlayer?.Definition?.Name} anim={dirtPlayer?.CurrentAnimation?.Name} parts={dirtPlayer?.LastDrawnPartCount} cursor {F(dirtCursor0)}->{F(dirtCursor1)}");

            oneShotNode.OnActorEvent(new ActorEvent(ActorEventType.OneShotReanim, os.Handle, os.ActorId,
                0, os.Row * 10 + 2, 0, 0, os.X, os.Y, 0, "Zombie_surprise||12|0"));
            await Frames(2);
            var surpriseNode = sd2.FindChildren("OneShotReanim_Zombie_surprise_*", "", true, false).OfType<OneShotReanimEffect>().LastOrDefault();
            var surprisePlayer = surpriseNode?.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var surpriseCursor0 = surprisePlayer?.Cursor ?? -1f;
            for (var i = 0; i < 12; i++) rtd.Step();
            await Frames(2);
            var surpriseCursor1 = surprisePlayer?.Cursor ?? -1f;
            Check("R6-V1 Zombie_surprise OneShot really spawns: node exists, child ReanimPlayer bound to Definition/timeline, draws, cursor advances",
                surpriseNode != null && surpriseNode.GetChildCount() > 0 && surprisePlayer != null && surprisePlayer.Definition != null &&
                surprisePlayer.CurrentAnimation != null && surprisePlayer.LastDrawnPartCount > 0 && surpriseCursor1 > surpriseCursor0 + 0.001f &&
                MathF.Abs(surpriseCursor1 - 1.344f) < 0.002f && !surpriseNode.IsFollowAttached,
                surpriseNode == null ? "no OneShotReanim_Zombie_surprise node" :
                    $"children={surpriseNode.GetChildCount()} def={surprisePlayer?.Definition?.Name} anim={surprisePlayer?.CurrentAnimation?.Name} parts={surprisePlayer?.LastDrawnPartCount} cursor {F(surpriseCursor0)}->{F(surpriseCursor1)}");

            // R7-V1: OneShot Puff PLAY_ONCE frame position samples (source elapsed*rate/100*(N-1)/N, N=9 rate=12).
            oneShotNode.OnActorEvent(new ActorEvent(ActorEventType.OneShotReanim, os.Handle, os.ActorId,
                0, os.Row * 10 + 2, 0, 0, os.X, os.Y, 0, "Puff|anim_puff|12|0"));
            await Frames(2);
            var r7Puff = sd2.FindChildren("OneShotReanim_Puff_*", "", true, false).OfType<OneShotReanimEffect>().LastOrDefault();
            var r7PuffAttached = r7Puff?.IsFollowAttached ?? true;
            var r7Player = r7Puff?.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            for (var i = 0; i < 37; i++) rtd.Step();
            await Frames(2);
            var r7c37 = r7Player?.Cursor ?? -1f;
            for (var i = 0; i < 13; i++) rtd.Step();
            await Frames(2);
            var r7c50 = r7Player?.Cursor ?? -1f;
            for (var i = 0; i < 10; i++) rtd.Step();
            await Frames(2);
            var r7c60 = r7Player?.Cursor ?? -1f;
            for (var i = 0; i < 10; i++) rtd.Step();
            await Frames(2);
            var r7c70 = r7Player?.Cursor ?? -1f;
            var r7parts70 = r7Player?.LastDrawnPartCount ?? 0;
            for (var i = 0; i < 4; i++) rtd.Step();
            await Frames(2);
            var r7c74 = r7Player?.Cursor ?? -1f;
            rtd.Step();
            await Frames(2);
            var r7Alive75 = r7Puff != null && GodotObject.IsInstanceValid(r7Puff);
            Check("R7-V1 Puff PLAY_ONCE frame positions at 37/50/60/70/74 ticks match source mAnimTime*(N-1) (N9 rate12), alive through 74, gone at 75",
                r7Puff != null && r7Player != null && MathF.Abs(r7c37 - 3.9466667f) < 0.001f &&
                MathF.Abs(r7c50 - 5.3333333f) < 0.001f && MathF.Abs(r7c60 - 6.4f) < 0.001f &&
                MathF.Abs(r7c70 - 7.4666667f) < 0.001f && MathF.Abs(r7c74 - 7.8933333f) < 0.001f &&
                r7parts70 > 0 && !r7Alive75 && !r7PuffAttached,
                $"c37={F(r7c37)} c50={F(r7c50)} c60={F(r7c60)} c70={F(r7c70)} parts70={r7parts70} c74={F(r7c74)} alive75={r7Alive75}");

            // Clear the TangleKelp gate actor before staging R7-01 READY/Balloon tests on the same row.
            AssertProbe(ActorSimulation.DieWithLoot(tkState, hostd), "tangle gate actor removable");
            for (var i = 0; i < 3; i++) rtd.Step();

            // R7-01: READY mower must not be triggered by a headless (still alive) zombie.
            // x=-20 still overlaps the Idle mower horizontally, but stays above the headless board-edge
            // kill threshold (x<=-30) so only the READY mower gate is under test.
            var (hdActor, hdNode) = SpawnZ(rtd, "Z_01", -20f, mowerRow);
            await Frames(2); hdNode.SyncVisualFrame();
            var hdState = hdNode.State;
            var hdDmg = ActorSimulation.ApplyDamage(hdState, hdState.Health - 70, DamageKind.Normal, hostd);
            hdState.AiEnabled = false;
            var hdKillsBefore = rtd.MowerKills(mowerRow);
            for (var i = 0; i < 6; i++) rtd.Step();
            Check("R7-01 READY mower does not trigger on headless alive Z_01 overlap: stays Idle/kills0, zombie alive",
                !hdDmg && hdState.HeadDropped && hdState.IsAlive && hdState.Health > 0 && hdState.Health <= 70 && !hdState.RemoveRequested &&
                rtd.MowerKills(mowerRow) == hdKillsBefore && rtd.MowerPhaseFor(mowerRow) == MowerPhase.Idle,
                $"head={hdState.HeadDropped} alive={hdState.IsAlive} hp={hdState.Health} removed={hdState.RemoveRequested} kills={rtd.MowerKills(mowerRow)}/{hdKillsBefore} mower={rtd.MowerPhaseFor(mowerRow)} x={F(hdState.X)}");
            AssertProbe(ActorSimulation.DieWithLoot(hdState, hostd), "headless gate actor removable");
            for (var i = 0; i < 3; i++) rtd.Step();

            // R7-D1: Z_17 Balloon requires horizontal overlap >20 at READY; 10 must not trigger, 25 must.
            var (blActor, blNode) = SpawnZ(rtd, "Z_17", -17f, mowerRow);
            await Frames(2); blNode.SyncVisualFrame();
            var blState = blNode.State;
            var blSnap = ((IActorCombatBridge)rtd.Bridge).SnapshotActors().First(s => s.Handle == blState.Handle);
            var mowerRight = rtd.MowerX(mowerRow) + 50f;
            blState.X = mowerRight - 10f - blSnap.BodyLeft;
            blState.AiEnabled = false;
            var blKillsBefore = rtd.MowerKills(mowerRow);
            for (var i = 0; i < 5; i++) rtd.Step();
            Check("R7-D1 Balloon overlap=10 (<20) at READY mower does not trigger: stays Idle/kills0, balloon alive",
                blState.Flying && blState.IsAlive && !blState.RemoveRequested &&
                rtd.MowerKills(mowerRow) == blKillsBefore && rtd.MowerPhaseFor(mowerRow) == MowerPhase.Idle,
                $"flying={blState.Flying} alive={blState.IsAlive} removed={blState.RemoveRequested} x={F(blState.X)} bodyLeft={F(blSnap.BodyLeft)} kills={rtd.MowerKills(mowerRow)}/{blKillsBefore} mower={rtd.MowerPhaseFor(mowerRow)}");
            blState.X = mowerRight - 25f - blSnap.BodyLeft;
            var blGuard = 0;
            while (!blState.RemoveRequested && blGuard++ < 40) rtd.Step();
            Check("R7-D1 Balloon overlap=25 (>20) triggers READY mower: balloon Puff-immediate removed, kills+1",
                blState.RemoveRequested && blState.Phase == ActorPhase.Dead && blState.ImmediateBodyRemoval &&
                !blState.MowerSquashStarted && rtd.MowerKills(mowerRow) > blKillsBefore,
                $"removed={blState.RemoveRequested} phase={blState.Phase} immediate={blState.ImmediateBodyRemoval} squash={blState.MowerSquashStarted} kills={rtd.MowerKills(mowerRow)}/{blKillsBefore} guard={blGuard} x={F(blState.X)}");

            // R7-D2: Catapult/Zamboni MowDown explosion special (before Puff table, no squash).
            var zamboniX = MathF.Min(730f, rtd.MowerX(mowerRow) + 160f);
            var (zbActor, zbNode) = SpawnZ(rtd, "Z_13", zamboniX, mowerRow);
            await Frames(2); zbNode.SyncVisualFrame();
            var zbState = zbNode.State;
            var zbKillsBefore = rtd.MowerKills(mowerRow);
            var zbEvBefore = rtd.ActorEvents.Count(e => e.Kind == "Particle");
            var zbCueBefore = rtd.Audio.CueLog.Count(c => c == "explosion");
            var zbGuard = 0;
            while (!zbState.RemoveRequested && rtd.MowerPhaseFor(mowerRow) == MowerPhase.Running && zbGuard++ < 250) rtd.Step();
            await Frames(2);
            var zbCloud = sd2.FindChildren("ParticleEffect_zamboni_explosion_*", "", true, false).OfType<ParticleEffectNode>().LastOrDefault();
            var zbEvAfter = rtd.ActorEvents.Count(e => e.Kind == "Particle");
            var zbCueAfter = rtd.Audio.CueLog.Count(c => c == "explosion");
            Check("R7-D2 Zamboni mower hit takes special zamboni_explosion+explosion+DieWithLoot immediately (no MowerSquash), particle drawn",
                zbState.RemoveRequested && zbState.Phase == ActorPhase.Dead && zbState.ImmediateBodyRemoval &&
                !zbState.MowerSquashStarted && rtd.MowerKills(mowerRow) > zbKillsBefore && zbEvAfter > zbEvBefore &&
                zbCueAfter > zbCueBefore && zbCloud != null && zbCloud.State?.Name == "zamboni_explosion" && zbCloud.DrawnItemCount > 0,
                $"removed={zbState.RemoveRequested} phase={zbState.Phase} immediate={zbState.ImmediateBodyRemoval} squash={zbState.MowerSquashStarted} kills={rtd.MowerKills(mowerRow)}/{zbKillsBefore} events {zbEvBefore}->{zbEvAfter} cue {zbCueBefore}->{zbCueAfter} cloud={(zbCloud == null ? "none" : zbCloud.State?.Name + "/drawn" + zbCloud.DrawnItemCount)} guard={zbGuard}");

            var catapultX = MathF.Min(735f, rtd.MowerX(mowerRow) + 160f);
            var (cpActor, cpNode) = SpawnZ(rtd, "Z_23", catapultX, mowerRow);
            await Frames(2); cpNode.SyncVisualFrame();
            var cpState = cpNode.State;
            var cpKillsBefore = rtd.MowerKills(mowerRow);
            var cpEvBefore = rtd.ActorEvents.Count(e => e.Kind == "Particle");
            var cpGuard = 0;
            while (!cpState.RemoveRequested && rtd.MowerPhaseFor(mowerRow) == MowerPhase.Running && cpGuard++ < 250) rtd.Step();
            await Frames(2);
            var cpCloud = sd2.FindChildren("ParticleEffect_catapult_explosion_*", "", true, false).OfType<ParticleEffectNode>().LastOrDefault();
            var cpEvAfter = rtd.ActorEvents.Count(e => e.Kind == "Particle");
            Check("R7-D2 Catapult mower hit takes special catapult_explosion+explosion+DieWithLoot immediately (no MowerSquash), imported particle drawn",
                cpState.RemoveRequested && cpState.Phase == ActorPhase.Dead && cpState.ImmediateBodyRemoval &&
                !cpState.MowerSquashStarted && rtd.MowerKills(mowerRow) > cpKillsBefore && cpEvAfter > cpEvBefore &&
                cpCloud != null && cpCloud.State?.Name == "catapult_explosion" && cpCloud.DrawnItemCount > 0,
                $"removed={cpState.RemoveRequested} phase={cpState.Phase} immediate={cpState.ImmediateBodyRemoval} squash={cpState.MowerSquashStarted} kills={rtd.MowerKills(mowerRow)}/{cpKillsBefore} events {cpEvBefore}->{cpEvAfter} cloud={(cpCloud == null ? "none" : cpCloud.State?.Name + "/drawn" + cpCloud.DrawnItemCount)} guard={cpGuard}");

            // R7-02/R8-V2: burning headless newspaper zombie hit by running mower: DropShield(0) must
            // play the rip cue, but the source surprise is created and killed by AttachmentDie in
            // the same tick -> NO visible OneShotReanim_Zombie_surprise_* node may be created.
            var npX = MathF.Min(735f, rtd.MowerX(mowerRow) + 160f);
            var (npActor, npNode) = SpawnZ(rtd, "Z_06", npX, mowerRow);
            await Frames(2); npNode.SyncVisualFrame();
            var npState = npNode.State;
            var npDmg = ActorSimulation.ApplyDamage(npState, npState.Health - 70, DamageKind.Normal, hostd, DamageFlags.BypassShield);
            var npShieldBefore = npState.ShieldHealth;
            var npBurn = ActorSimulation.ApplyBurn(npState, hostd);
            npNode.SyncVisualFrame(); await Frames(2);
            var ripBefore = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            var npSurpriseBefore = rtd.ActorEvents.Count(e => e.Kind == "OneShotReanim");
            var npSurpriseNodesBefore = SurpriseNodeCount(sd2);
            var npKillsBefore = rtd.MowerKills(mowerRow);
            var npGuard = 0;
            while (!npState.RemoveRequested && rtd.MowerPhaseFor(mowerRow) == MowerPhase.Running && npGuard++ < 300) rtd.Step();
            await Frames(2);
            var ripAfter = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            var npSurpriseAfter = rtd.ActorEvents.Count(e => e.Kind == "OneShotReanim");
            var npSurpriseNodesAfter = SurpriseNodeCount(sd2);
            Check("R8-V2 headless burning newspaper mower puff DropShield(0): shield cleared, rip cue played, NO surprise event/node (same-tick AttachmentDie), immediate death",
                !npDmg && npShieldBefore > 0 && npBurn && npState.IsBurnedPhase && npState.RemoveRequested &&
                npState.ImmediateBodyRemoval && !npState.MowerSquashStarted && npState.ShieldHealth == 0 && npState.ShieldType == 0 &&
                rtd.MowerKills(mowerRow) > npKillsBefore && ripAfter > ripBefore &&
                npSurpriseNodesAfter == npSurpriseNodesBefore,
                $"shieldBefore={npShieldBefore} shieldAfter={npState.ShieldHealth}/{npState.ShieldType} burned={npState.IsBurnedPhase} removed={npState.RemoveRequested} rip {ripBefore}->{ripAfter} surpriseEvents {npSurpriseBefore}->{npSurpriseAfter} surpriseNodes {npSurpriseNodesBefore}->{npSurpriseNodesAfter} guard={npGuard}");

            // R8-M01/M02: normal Newspaper DropShield paths emit the visible attached surprise at raw mPos (-11,0), never +VisualRootOffset.
            var (nsActor, nsNode) = SpawnZ(rtd, "Z_06", 1500f, 3);
            await Frames(2); nsNode.SyncVisualFrame();
            var nsState = nsNode.State;
            var nsExpX = nsState.X - 11f; var nsExpY = nsState.Y;
            var nsVrootX = nsState.Definition.VisualRootOffsetX; var nsVrootY = nsState.Definition.VisualRootOffsetY;
            var nsRipBefore = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            var nsSnapBefore = SurpriseNodeCount(sd2);
            AssertProbe(nsState.ShieldHealth > 0 && (nsVrootX != 0f || nsVrootY != 0f), "normal newspaper break fixture vroot nonzero");
            var nsDmg = ActorSimulation.ApplyDamage(nsState, nsState.ShieldHealth, DamageKind.Normal, hostd);
            await Frames(2);
            var nsEffect = LastSurpriseNode(sd2);
            var nsSnapAfter = SurpriseNodeCount(sd2);
            var nsRipAfter = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            Check("R8-M01/M02 normal Newspaper shield break: rip cue + visible OneShotReanim_Zombie_surprise at raw (actor.X-11, actor.Y), not vroot-shifted",
                !nsDmg && nsState.IsAlive && nsState.ShieldHealth == 0 && nsRipAfter > nsRipBefore && nsSnapAfter > nsSnapBefore &&
                nsEffect != null && nsEffect.IsFollowAttached && nsEffect.GetChildCount() > 0 && MathF.Abs(nsEffect.Position.X - nsExpX) < 0.01f &&
                MathF.Abs(nsEffect.Position.Y - nsExpY) < 0.01f &&
                MathF.Abs(nsEffect.Position.X - (nsState.X + nsVrootX - 11f)) > 1f,
                $"state=({F(nsState.X)},{F(nsState.Y)}) vroot=({F(nsVrootX)},{F(nsVrootY)}) effect=({F(nsEffect?.Position.X ?? -999)},{F(nsEffect?.Position.Y ?? -999)}) expected=({F(nsExpX)},{F(nsExpY)}) vrootWrong=({F(nsState.X + nsVrootX - 11f)},{F(nsState.Y + nsVrootY)}) rip {nsRipBefore}->{nsRipAfter} nodes {nsSnapBefore}->{nsSnapAfter}");
            var nsPlayer = nsEffect?.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var nsStartX = nsState.X;
            nsState.AiEnabled = false;
            var nsFollowOk = true;
            var nsFollowDetail = "";
            for (var i = 0; i < 10; i++)
            {
                nsState.X -= 2f;
                rtd.Step();
                await Frames(2);
                var nsFx = nsState.X - 11f; var nsFy = nsState.Y;
                var nsAx = nsEffect != null && GodotObject.IsInstanceValid(nsEffect) ? nsEffect.Position.X : -999f;
                var nsAy = nsEffect != null && GodotObject.IsInstanceValid(nsEffect) ? nsEffect.Position.Y : -999f;
                var nsTickOk = MathF.Abs(nsAx - nsFx) < 0.01f && MathF.Abs(nsAy - nsFy) < 0.01f;
                if (!nsTickOk) { nsFollowOk = false; nsFollowDetail = $"tick={i + 1} actor=({F(nsState.X)},{F(nsState.Y)}) node=({F(nsAx)},{F(nsAy)}) expected=({F(nsFx)},{F(nsFy)})"; break; }
            }
            Check("R19 attached normal shield-break surprise follows moving Z_06 raw mPos each tick (node == actor.X-11, actor.Y), draws after 10 ticks",
                nsEffect != null && nsEffect.IsFollowAttached && nsFollowOk && MathF.Abs(nsState.X - nsStartX) >= 19.9f &&
                nsPlayer != null && nsPlayer.Cursor > 0.1f && nsPlayer.LastDrawnPartCount > 0,
                $"attached={nsEffect?.IsFollowAttached} moved {F(nsStartX)}->{F(nsState.X)} node=({F(nsEffect?.Position.X ?? -999)},{F(nsEffect?.Position.Y ?? -999)}) expected=({F(nsState.X - 11f)},{F(nsState.Y)}) perTick={nsFollowOk} {nsFollowDetail} cursor={F(nsPlayer?.Cursor ?? -1)} parts={nsPlayer?.LastDrawnPartCount ?? -1}");
            for (var i = 0; i < 114; i++) rtd.Step();
            await Frames(2);
            var nsAlive124 = nsEffect != null && GodotObject.IsInstanceValid(nsEffect);
            var nsC124 = nsPlayer?.Cursor ?? -1f;
            Check("R19 attached surprise remains alive through elapsed 124 with source frame position 13.8889",
                nsAlive124 && MathF.Abs(nsC124 - 13.888889f) < 0.01f,
                $"alive124={nsAlive124} cursor124={F(nsC124)} node=({F(nsEffect?.Position.X ?? -999)},{F(nsEffect?.Position.Y ?? -999)}) expected=({F(nsState.X - 11f)},{F(nsState.Y)})");
            rtd.Step();
            await Frames(2);
            var nsAlive125 = nsEffect != null && GodotObject.IsInstanceValid(nsEffect);
            Check("R19 attached surprise lifetime ends at 125 ticks (node freed)", !nsAlive125,
                $"alive125={nsAlive125} actor=({F(nsState.X)},{F(nsState.Y)})");

            var (ndActor, ndNode) = SpawnZ(rtd, "Z_06", 320f, 4);
            await Frames(2); ndNode.SyncVisualFrame();
            var ndState = ndNode.State;
            var ndExpX = ndState.X - 11f; var ndExpY = ndState.Y;
            var ndRipBefore = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            var ndSnapBefore = SurpriseNodeCount(sd2);
            var ndDied = ActorSimulation.ApplyDamage(ndState, 10000, DamageKind.Normal, hostd, DamageFlags.BypassShield);
            await Frames(2);
            var ndEffect = LastSurpriseNode(sd2);
            var ndSnapAfter = SurpriseNodeCount(sd2);
            var ndRipAfter = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            Check("R8-M02 normal Newspaper death DropShieldAtDeath: rip cue + visible surprise at raw (actor.X-11, actor.Y), not vroot-shifted",
                ndDied && ndState.Phase == ActorPhase.Dying && ndState.ShieldHealth == 0 && ndRipAfter > ndRipBefore &&
                ndSnapAfter > ndSnapBefore && ndEffect != null && ndEffect.IsFollowAttached && MathF.Abs(ndEffect.Position.X - ndExpX) < 0.01f &&
                MathF.Abs(ndEffect.Position.Y - ndExpY) < 0.01f,
                $"died={ndDied} phase={ndState.Phase} attached={ndEffect?.IsFollowAttached} state=({F(ndState.X)},{F(ndState.Y)}) effect=({F(ndEffect?.Position.X ?? -999)},{F(ndEffect?.Position.Y ?? -999)}) expected=({F(ndExpX)},{F(ndExpY)}) rip {ndRipBefore}->{ndRipAfter} nodes {ndSnapBefore}->{ndSnapAfter}");
            var ndStartX = ndState.X;
            ndState.X -= 3f;
            rtd.Step();
            await Frames(2);
            var ndFollowValid = ndEffect != null && GodotObject.IsInstanceValid(ndEffect);
            var ndAx = ndFollowValid ? ndEffect!.Position.X : -999f; var ndAy = ndFollowValid ? ndEffect!.Position.Y : -999f;
            Check("R19 attached death DropShield surprise follows the dying actor raw mPos after a tick (node == actor.X-11, actor.Y)",
                ndFollowValid && ndEffect!.IsFollowAttached && MathF.Abs(ndAx - (ndState.X - 11f)) < 0.01f && MathF.Abs(ndAy - ndState.Y) < 0.01f,
                $"movedX {F(ndStartX)}->{F(ndState.X)} node=({F(ndAx)},{F(ndAy)}) expected=({F(ndState.X - 11f)},{F(ndState.Y)}) phase={ndState.Phase} valid={ndFollowValid}");

            var (noActor, noNode) = SpawnZ(rtd, "Z_06", 320f, 1);
            await Frames(2); noNode.SyncVisualFrame();
            var noState = noNode.State;
            var noExpX = noState.X - 11f; var noExpY = noState.Y;
            var noRipBefore = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            var noSnapBefore = SurpriseNodeCount(sd2);
            var noAbsorbed = ActorSimulation.ApplyShieldOnlyDamage(noState, 150, hostd);
            await Frames(2);
            var noEffect = LastSurpriseNode(sd2);
            var noSnapAfter = SurpriseNodeCount(sd2);
            var noRipAfter = rtd.Audio.CueLog.Count(c => c == "newspaper_rip");
            Check("R8-M02 ShieldOnly Newspaper break: rip cue + visible surprise at raw (actor.X-11, actor.Y), not vroot-shifted",
                noAbsorbed == 150 && noState.ShieldHealth == 0 && noState.IsAlive && noRipAfter > noRipBefore &&
                noSnapAfter > noSnapBefore && noEffect != null && noEffect.IsFollowAttached && MathF.Abs(noEffect.Position.X - noExpX) < 0.01f &&
                MathF.Abs(noEffect.Position.Y - noExpY) < 0.01f,
                $"absorbed={noAbsorbed} shield={noState.ShieldHealth} attached={noEffect?.IsFollowAttached} state=({F(noState.X)},{F(noState.Y)}) effect=({F(noEffect?.Position.X ?? -999)},{F(noEffect?.Position.Y ?? -999)}) expected=({F(noExpX)},{F(noExpY)}) rip {noRipBefore}->{noRipAfter} nodes {noSnapBefore}->{noSnapAfter}");
            var noStartX = noState.X;
            noState.AiEnabled = false;
            noState.X -= 4f;
            rtd.Step();
            await Frames(2);
            var noFollowValid = noEffect != null && GodotObject.IsInstanceValid(noEffect);
            var noAx = noFollowValid ? noEffect!.Position.X : -999f; var noAy = noFollowValid ? noEffect!.Position.Y : -999f;
            Check("R19 attached ShieldOnly surprise follows the live actor raw mPos after a tick (node == actor.X-11, actor.Y)",
                noFollowValid && noEffect!.IsFollowAttached && MathF.Abs(noAx - (noState.X - 11f)) < 0.01f && MathF.Abs(noAy - noState.Y) < 0.01f,
                $"movedX {F(noStartX)}->{F(noState.X)} node=({F(noAx)},{F(noAy)}) expected=({F(noState.X - 11f)},{F(noState.Y)}) valid={noFollowValid}");

            // ---------- Scene E: Round20 R9-V/R9-V2 death-start surprise kill + R9-M01 Z_06 51-tick mower squash ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (se, rte) = await OpenBattle("r164_burn_e_" + _tag); scene = se; await Frames(2);
            var hoste = (IActorHost)rte.Bridge;
            var zmActorNode = SpawnZ(rte, "Z_06", -17f, mowerRow);
            await Frames(2); zmActorNode.Z.SyncVisualFrame();
            var zmState = zmActorNode.Z.State;
            var zmKillsBefore = rte.MowerKills(mowerRow);
            var zmPhase0 = rte.MowerPhaseFor(mowerRow);
            AssertProbe(zmState.Health == 270 && zmState.ShieldHealth == 150 && zmState.IsAlive && zmPhase0 == MowerPhase.Idle,
                "R9-M01 full hp/shield Z_06 READY mower fixture");
            var zmLimbCueBefore = rte.Audio.CueLog.Count(c => c == "zombie_died");
            rte.Step();
            await Frames(2);
            var zmSurprise = LastSurpriseNode(se);
            var zmPuffCount = OneShotNodes(se).Count(e => e.ReanimName == "Puff");
            var zmHeadNode = LimbNodes(se).FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieHead.png" && l.State.Definition.GroundOffsetY == 90f);
            var zmGlassesNode = LimbNodes(se).FirstOrDefault(l => l.State?.Definition.Image == "reanim/Zombie_paper_glasses.png");
            var zmLimbCueAtT = rte.Audio.CueLog.Count(c => c == "zombie_died");
            var zmHeadOk = zmHeadNode?.State is { } hd && hd.Definition.Image == "particles/ZombieHead.png" && hd.Definition.GroundOffsetY == 90f && hd.Definition.LaunchAngleMin == 150f && hd.Definition.LaunchSpeed == 3.3f;
            var zmGlassesOk = zmGlassesNode?.State is { } gd && gd.Definition.Image == "reanim/Zombie_paper_glasses.png" && gd.Definition.GroundOffsetY == 90f && gd.Definition.LaunchSpeed == 5.0f;
            Check("R20/R9-M01 full-shield Z_06 READY mower: single ordinary MowDown -> 51-tick LawnMowered squash Dying, no Puff, kills+1, attached surprise at raw",
                zmState.MowerSquashStarted && zmState.Phase == ActorPhase.Dying && !zmState.RemoveRequested &&
                !zmState.ImmediateBodyRemoval && zmState.Health == 0 && zmState.ShieldHealth == 0 && zmState.ShieldType == 0 &&
                rte.MowerKills(mowerRow) == zmKillsBefore + 1 && zmPuffCount == 0 && zmSurprise != null &&
                zmSurprise.IsFollowAttached && MathF.Abs(zmSurprise.Position.X - (zmState.X - 11f)) < 0.02f &&
                MathF.Abs(zmSurprise.Position.Y - zmState.Y) < 0.02f,
                $"before={zmPhase0} squash={zmState.MowerSquashStarted} phase={zmState.Phase} removed={zmState.RemoveRequested} immediate={zmState.ImmediateBodyRemoval} hp={zmState.Health} shield={zmState.ShieldHealth}/{zmState.ShieldType} kills={rte.MowerKills(mowerRow)}/{zmKillsBefore} puffNodes={zmPuffCount} surprise={(zmSurprise == null ? "none" : "attached=" + zmSurprise.IsFollowAttached + " pos=" + F(zmSurprise.Position.X) + "," + F(zmSurprise.Position.Y) + " exp=" + F(zmState.X - 11f) + "," + F(zmState.Y))}");
            Check("R10-M01/V1/D1 T: Newspaper DropHead immediate -> HeadDropped true, ArmDropped false, 1 limbs cue, TWO newspaper head emitters (ZombieHead ground90/angle150 + paper_glasses), no generic mower head",
                zmState.HeadDropped && !zmState.ArmDropped && !zmState.HeadDropPending && zmLimbCueAtT == zmLimbCueBefore + 1 &&
                zmHeadOk && zmGlassesOk && zmHeadNode != null && zmGlassesNode != null &&
                LimbNodes(se).Count(l => l.State?.Definition.Image == "reanim/Zombie_paper_leftarm_lower.png" || l.State?.Definition.Image == "particles/ZombieArm.png") == 0,
                $"headDropped={zmState.HeadDropped} armDropped={zmState.ArmDropped} headPending={zmState.HeadDropPending} cue zombie_died {zmLimbCueBefore}->{zmLimbCueAtT} headNode={(zmHeadNode == null ? "none" : zmHeadNode.Name + "/" + zmHeadNode.State?.Definition.Image + "/ground" + F(zmHeadNode.State?.Definition.GroundOffsetY ?? -1) + "/angle" + F(zmHeadNode.State?.Definition.LaunchAngleMin ?? -1))} glassesNode={(zmGlassesNode == null ? "none" : zmGlassesNode.Name + "/" + zmGlassesNode.State?.Definition.Image + "/ground" + F(zmGlassesNode.State?.Definition.GroundOffsetY ?? -1))}");
            for (var i = 0; i < 50; i++) rte.Step();
            await Frames(2);
            Check("R20/R9-M01 Z_06 LawnMowered squash remains for 50 ticks (not immediate removal), attached surprise still alive, kills still +1",
                zmState.MowerSquashStarted && !zmState.RemoveRequested && zmState.MowerSquashTicks == 50 &&
                rte.MowerKills(mowerRow) == zmKillsBefore + 1 && zmSurprise != null && GodotObject.IsInstanceValid(zmSurprise) &&
                SurpriseNodeCount(se) == 1,
                $"squash={zmState.MowerSquashStarted} ticks={zmState.MowerSquashTicks} removed={zmState.RemoveRequested} kills={rte.MowerKills(mowerRow)}/{zmKillsBefore} surpriseValid={zmSurprise != null && GodotObject.IsInstanceValid(zmSurprise)} surpriseNodes={SurpriseNodeCount(se)}");
            var zmHeadAlive50 = zmHeadNode != null && GodotObject.IsInstanceValid(zmHeadNode);
            var zmGlassesAlive50 = zmGlassesNode != null && GodotObject.IsInstanceValid(zmGlassesNode);
            var zmArmNodes50 = LimbNodes(se).Count(l => l.State?.Definition.Image == "reanim/Zombie_paper_leftarm_lower.png" || l.State?.Definition.Image == "particles/ZombieArm.png");
            Check("R10-M01/D1/V1 T+50: head/glasses rays still alive from T, no arm particle yet (ArmDropped false), no generic mower head",
                zmState.HeadDropped && !zmState.ArmDropped && zmHeadAlive50 && zmGlassesAlive50 && zmArmNodes50 == 0 && zmState.HeadDropParticleRequested,
                $"headDropped={zmState.HeadDropped} armDropped={zmState.ArmDropped} headAlive={zmHeadAlive50} glassesAlive={zmGlassesAlive50} armNodes={zmArmNodes50} headReq={zmState.HeadDropParticleRequested}");
            rte.Step();
            await Frames(3);
            Check("R20/R9-M01 Z_06 LawnMowered squash completes at tick 51: actor removed once (kills still +1), attached surprise dies with actor",
                zmState.RemoveRequested && zmState.Phase == ActorPhase.Dead && rte.MowerKills(mowerRow) == zmKillsBefore + 1 &&
                SurpriseNodeCount(se) == 0 && (zmSurprise == null || !GodotObject.IsInstanceValid(zmSurprise)),
                $"removed={zmState.RemoveRequested} phase={zmState.Phase} ticks={zmState.MowerSquashTicks} kills={rte.MowerKills(mowerRow)}/{zmKillsBefore} surpriseNodes={SurpriseNodeCount(se)} surpriseValid={zmSurprise != null && GodotObject.IsInstanceValid(zmSurprise)}");
            var zmLimbCueAtEnd = rte.Audio.CueLog.Count(c => c == "zombie_died");
            var zmArmNodesEnd = LimbNodes(se).Where(l => l.State?.Definition.Image == "reanim/Zombie_paper_leftarm_lower.png").ToList();
            var zmArmEnd = zmArmNodesEnd.FirstOrDefault();
            var zmGenericArmEnd = LimbNodes(se).Count(l => l.State?.Definition.Image == "particles/ZombieArm.png");
            var zmHeadCountEnd = LimbNodes(se).Count(l => l.State?.Definition.Image == "particles/ZombieHead.png" && l.State.Definition.GroundOffsetY == 90f);
            var zmGlassesCountEnd = LimbNodes(se).Count(l => l.State?.Definition.Image == "reanim/Zombie_paper_glasses.png");
            Check("R10-M01/D1/V1 T+51: only newspaper MOWERED arm emitted (paper_leftarm_lower override, MOWERED params), no second head, T head+glasses still alive; one extra limbs_pop cue",
                zmState.HeadDropped && zmState.ArmDropped && zmLimbCueAtEnd == zmLimbCueBefore + 2 &&
                zmArmNodesEnd.Count == 1 && zmArmEnd != null && zmArmEnd.State is { } ad && ad.Definition.Image == "reanim/Zombie_paper_leftarm_lower.png" &&
                ad.Definition.GroundOffsetY == 0f && ad.Definition.LaunchAngleMin == 190f && ad.Definition.SpinAngleDegrees == -90f && ad.Definition.EmitterOffsetX == 30f &&
                zmGenericArmEnd == 0 && zmHeadCountEnd == 1 && zmGlassesCountEnd == 1 && zmHeadAlive50 && zmGlassesAlive50,
                $"headDropped={zmState.HeadDropped} armDropped={zmState.ArmDropped} cues zombie_died {zmLimbCueBefore}->{zmLimbCueAtT}->{zmLimbCueAtEnd} armNodes={zmArmNodesEnd.Count} arm={(zmArmEnd == null ? "none" : zmArmEnd.Name + "/" + zmArmEnd.State?.Definition.Image + "/ground" + F(zmArmEnd.State?.Definition.GroundOffsetY ?? -1) + "/angle" + F(zmArmEnd.State?.Definition.LaunchAngleMin ?? -1) + "/spinAng" + F(zmArmEnd.State?.Definition.SpinAngleDegrees ?? -1) + "/emitX" + F(zmArmEnd.State?.Definition.EmitterOffsetX ?? -1))} genericArm={zmGenericArmEnd} head90Count={zmHeadCountEnd} glassesCount={zmGlassesCountEnd} oldHeadAlive={zmHeadAlive50} oldGlassesAlive={zmGlassesAlive50}");

            // R9-V: normal break -> 12 ticks visible surprise -> ordinary lethal damage must kill old attached surprise at death start.
            var (rvActor, rvNode) = SpawnZ(rte, "Z_06", 1500f, 4);
            await Frames(2); rvNode.SyncVisualFrame();
            var rvState = rvNode.State;
            rvState.AiEnabled = false;
            var rvBase = SurpriseNodeCount(se);
            AssertProbe(!ActorSimulation.ApplyDamage(rvState, rvState.ShieldHealth, DamageKind.Normal, hoste), "R9-V shield break fixture alive");
            await Frames(2);
            var rvBroken = LastSurpriseNode(se);
            for (var i = 0; i < 12; i++) rte.Step();
            await Frames(2);
            var rvPlayer = rvBroken?.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var rvCursorBefore = rvPlayer?.Cursor ?? -1f;
            var rvCountBeforeDeath = SurpriseNodeCount(se);
            var rvDied = ActorSimulation.ApplyDamage(rvState, 10000, DamageKind.Normal, hoste);
            var rvCountAtDeath = SurpriseNodeCount(se);
            var rvRemovedNow = rvBroken == null || !GodotObject.IsInstanceValid(rvBroken) || rvBroken.IsQueuedForDeletion();
            Check("R20/R9-V death PlayDeathAnim 8956 immediately kills old attached surprise: node count back to baseline at death tick, no new surprise nodes",
                rvDied && rvState.Phase == ActorPhase.Dying && rvCountBeforeDeath == rvBase + 1 && rvCountAtDeath == rvBase &&
                rvRemovedNow && rvCursorBefore > 1.0f,
                $"died={rvDied} phase={rvState.Phase} base={rvBase} beforeDeath={rvCountBeforeDeath} atDeath={rvCountAtDeath} oldQueuedOrInvalid={rvRemovedNow} cursorBefore={F(rvCursorBefore)}");
            await Frames(2);
            for (var i = 0; i < 12; i++) rte.Step();
            await Frames(2);
            Check("R20/R9-V old surprise stays gone over the next 12 dying ticks and is never drawn again (node invalid, count baseline)",
                (rvBroken == null || !GodotObject.IsInstanceValid(rvBroken)) && SurpriseNodeCount(se) == rvBase &&
                rvState.Phase == ActorPhase.Dying,
                $"oldValid={rvBroken != null && GodotObject.IsInstanceValid(rvBroken)} count={SurpriseNodeCount(se)} base={rvBase} phase={rvState.Phase}");

            // R9-V2: 1 HP + shield150, one HitsShieldAndBody 150 hit kills through shield; source new surprise is killed same stack -> zero frames.
            var (v2Actor, v2Node) = SpawnZ(rte, "Z_06", 1500f, 3);
            await Frames(2); v2Node.SyncVisualFrame();
            var v2State = v2Node.State;
            var v2Base = SurpriseNodeCount(se);
            AssertProbe(!ActorSimulation.ApplyDamage(v2State, v2State.Health - 1, DamageKind.Normal, hoste, DamageFlags.BypassShield) &&
                        v2State.Health == 1 && v2State.ShieldHealth == 150 && v2State.IsAlive, "R9-V2 1HP+150shield fixture");
            var v2RipBefore = rte.Audio.CueLog.Count(c => c == "newspaper_rip");
            var v2Died = ActorSimulation.ApplyDamage(v2State, 150, DamageKind.Normal, hoste, DamageFlags.HitsShieldAndBody);
            var v2CountAtDeath = SurpriseNodeCount(se);
            var v2RipAfter = rte.Audio.CueLog.Count(c => c == "newspaper_rip");
            Check("R20/R9-V2 lethal HitsShieldAndBody same-stack shield-break+death: zero surprise nodes at death tick (new surprise suppressed), rip cue still kept",
                v2Died && v2State.Phase == ActorPhase.Dying && v2State.Health == 0 && v2State.ShieldHealth == 0 && v2State.ShieldType == 0 &&
                v2CountAtDeath == v2Base && v2RipAfter > v2RipBefore,
                $"died={v2Died} phase={v2State.Phase} hp={v2State.Health} shield={v2State.ShieldHealth}/{v2State.ShieldType} base={v2Base} atDeath={v2CountAtDeath} rip {v2RipBefore}->{v2RipAfter}");
            await Frames(2);
            for (var i = 0; i < 12; i++) rte.Step();
            await Frames(2);
            Check("R20/R9-V2 lethal same-hit surprise stays absent for 12 dying ticks (no hidden 125-tick node)",
                SurpriseNodeCount(se) == v2Base && v2State.Phase == ActorPhase.Dying,
                $"count={SurpriseNodeCount(se)} base={v2Base} phase={v2State.Phase}");

            // ---------- Scene F: R10-M02 single ordered mower pass — earlier READY-skipped headless is not revisited same tick ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sf, rtf) = await OpenBattle("r164_burn_f_" + _tag); scene = sf; await Frames(2);
            var hostf = (IActorHost)rtf.Bridge;
            var (fa, fan) = SpawnZ(rtf, "Z_01", -15f, mowerRow);
            await Frames(2); fan.SyncVisualFrame();
            var (fb, fbn) = SpawnZ(rtf, "Z_01", -15f, mowerRow);
            await Frames(2); fbn.SyncVisualFrame();
            // R10-M02 requires the actual snapshot order: choose whichever handle appears first
            // in SnapshotActors() as the earlier headless entry (dictionary enumeration is not
            // guaranteed to match spawn-call order).
            var orderProbe = ((IActorCombatBridge)rtf.Bridge).SnapshotActors();
            var firstHandle = orderProbe[0].Handle;
            var es = fa.State.Handle == firstHandle ? fa.State : fb.State;
            var ls = fa.State.Handle == firstHandle ? fb.State : fa.State;
            var eDmg = ActorSimulation.ApplyDamage(es, 200, DamageKind.Normal, hostf);
            es.AiEnabled = false;
            ls.AiEnabled = false;
            await Frames(2);
            var snapf = ((IActorCombatBridge)rtf.Bridge).SnapshotActors();
            var ei = -1; var li = -1;
            for (var i = 0; i < snapf.Count; i++) { if (snapf[i].Handle == es.Handle) ei = i; if (snapf[i].Handle == ls.Handle) li = i; }
            var fKills = rtf.MowerKills(mowerRow);
            AssertProbe(!eDmg && es.HeadDropped && es.IsAlive && es.Health == 70 && !es.MowerSquashStarted &&
                        es.Phase != ActorPhase.Dying && rtf.MowerPhaseFor(mowerRow) == MowerPhase.Idle && ei >= 0 && li > ei,
                "R10-M02 fixture snapshot order [early headless, late healthy], READY mower");
            rtf.Step();
            await Frames(2);
            Check("R10-M02 READY trigger at later healthy zombie does not revisit earlier READY-skipped headless: only late squash, kills+1, early still alive",
                ls.MowerSquashStarted && ls.Phase == ActorPhase.Dying && !ls.RemoveRequested &&
                !es.MowerSquashStarted && es.IsAlive && es.HeadDropped && es.Health > 0 && es.Health <= 70 &&
                es.Phase != ActorPhase.Dying && !es.RemoveRequested &&
                rtf.MowerKills(mowerRow) == fKills + 1 && rtf.MowerPhaseFor(mowerRow) == MowerPhase.Running,
                $"snapshotOrder early={ei} late={li} early(alive={es.IsAlive},head={es.HeadDropped},hp={es.Health},squash={es.MowerSquashStarted},phase={es.Phase},removed={es.RemoveRequested}) late(squash={ls.MowerSquashStarted},phase={ls.Phase},removed={ls.RemoveRequested}) kills={rtf.MowerKills(mowerRow)}/{fKills} mower={rtf.MowerPhaseFor(mowerRow)}");
            var fKills2 = rtf.MowerKills(mowerRow);
            rtf.Step();
            await Frames(2);
            Check("R10-M02 existing READY-triggered mower works normally across ticks: next Running tick hits earlier headless once (kills +1 more)",
                es.MowerSquashStarted && es.Phase == ActorPhase.Dying && !es.RemoveRequested &&
                rtf.MowerKills(mowerRow) == fKills2 + 1 && rtf.MowerKills(mowerRow) == fKills + 2,
                $"early(squash={es.MowerSquashStarted},phase={es.Phase},removed={es.RemoveRequested},ticks={es.MowerSquashTicks}) kills={rtf.MowerKills(mowerRow)}/{fKills2}/{fKills} mower={rtf.MowerPhaseFor(mowerRow)}");

            // ---------- Scene G: Round24 R11-O1 Balloon/Pogo T head particles + R11-O2 Z07/Z08/Z09/Z10 51-tick squash ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sg, rtg) = await OpenBattle("r164_burn_g_" + _tag); scene = sg; await Frames(2);
            var hostg = (IActorHost)rtg.Bridge;
            var (balActor, balNode) = SpawnZ(rtg, "Z_17", -17f, mowerRow);
            await Frames(2); balNode.SyncVisualFrame();
            var balState = balNode.State;
            AssertProbe(balState.Flying && balState.IsAlive, "R11-O1 Balloon starts flying");
            var balStartY = balState.Y;
            ActorSimulation.ApplyDamage(balState, balState.FlyingHealth, DamageKind.Normal, hostg);
            // Keep the popping balloon away from the READY mower until the source 117-tick
            // PHASE_BALLOON_POPPING finishes and becomes grounded Walking (Flying=false).
            balState.X = 1500f; balNode.SyncVisualFrame();
            balState.AiEnabled = true;
            var gPopGuard = 0;
            while (gPopGuard++ < 300 && balState.IsAlive && (balState.Flying || balState.Phase == ActorPhase.BalloonPopping))
                rtg.Step();
            await Frames(2);
            balState.AiEnabled = false;
            balState.X = -17f; balState.Y = balStartY; balNode.SyncVisualFrame();
            AssertProbe(!balState.Flying && balState.Phase == ActorPhase.Walking && balState.IsAlive && !balState.HeadDropped, "R11-O1 Balloon grounded for normal (non-puff) MowDown");
            var (pogActor, pogNode) = SpawnZ(rtg, "Z_19", -17f, mowerRow);
            await Frames(2); pogNode.SyncVisualFrame();
            var pogState = pogNode.State; pogState.AiEnabled = false;
            var (sdGActor, sdNode2) = SpawnZ(rtg, "Z_07", -17f, mowerRow);
            await Frames(2); sdNode2.SyncVisualFrame();
            var sdState = sdNode2.State; sdState.AiEnabled = false;
            var (fbActor, fbNode) = SpawnZ(rtg, "Z_08", -17f, mowerRow);
            await Frames(2); fbNode.SyncVisualFrame();
            var fbState = fbNode.State; fbState.AiEnabled = false;
            var (dnActor, dnNode) = SpawnZ(rtg, "Z_09", -17f, mowerRow);
            await Frames(2); dnNode.SyncVisualFrame();
            var dnState = dnNode.State; dnState.AiEnabled = false;
            var (bkActor, bkNode) = SpawnZ(rtg, "Z_10", -17f, mowerRow);
            await Frames(2); bkNode.SyncVisualFrame();
            var bkState = bkNode.State; bkState.AiEnabled = false;
            var gScreenDoorActorZ = sdNode2.ZIndex; var gDancerActorZ = dnNode.ZIndex; var gBackupActorZ = bkNode.ZIndex;
            // Use each actual body-left span so every target overlaps the READY mower by 10px
            // (Football/Dancer offsets differ; x=-17 alone missed the wider Football body).
            var gMowerRight = rtg.MowerX(mowerRow) + 50f;
            var gSnap = ((IActorCombatBridge)rtg.Bridge).SnapshotActors();
            foreach (var gs in new[] { balState, pogState, sdState, fbState, dnState, bkState })
            {
                var sn = gSnap.First(s => s.Handle == gs.Handle);
                // Balloon has the source COMPLETE >20 horizontal overlap gate (R7-D1); use 25
                // for it, 10 for others. (10 missed until the Running mower advanced ~11px.)
                var gOverlap = gs == balState ? 25f : 10f;
                gs.X = gMowerRight - gOverlap - sn.BodyLeft;
            }
            AssertProbe(rtg.MowerPhaseFor(mowerRow) == MowerPhase.Idle && !balState.Flying && pogState.HasObject &&
                        sdState.IsAlive && fbState.IsAlive && dnState.IsAlive && bkState.IsAlive,
                "R11-O1/O2 Scene G six normal-branch targets overlap READY mower");
            var gPlantRowY = (float)BoardGeometry.GridToPixelY(0, mowerRow, rtg.Plan.Terrain);
            var gOldPlantHandle = rtg.Bridge.Spawn(new ActorSpawnRequest("P_01", 520f, gPlantRowY, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var gOldPlantNode = NodeFor(rtg, gOldPlantHandle.Id);
            var gOldPlantZ = gOldPlantNode?.ZIndex ?? -999;
            var gKillsBefore = rtg.MowerKills(mowerRow);
            var gCueBefore = rtg.Audio.CueLog.Count(c => c == "zombie_died");
            var gCueLogBefore = rtg.Audio.CueLog.Count;
            rtg.Step();
            await Frames(2);
            var gLimbsT = LimbNodes(sg);
            var gBalHead = gLimbsT.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieBalloonHead.png");
            var gBalHat = gLimbsT.FirstOrDefault(l => l.State?.Definition.Image == "reanim/Zombie_balloon_hat.png");
            var gBalProp = gLimbsT.FirstOrDefault(l => l.State?.Definition.Image == "reanim/Zombie_balloon_propeller.png");
            var gPogHead = gLimbsT.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombiePogoHead.png");
            var gPogGlasses = gLimbsT.FirstOrDefault(l => l.State?.Definition.Image == "reanim/Zombie_paper_glasses.png");
            var gCueT = rtg.Audio.CueLog.Count(c => c == "zombie_died");
            var gCueLogT = rtg.Audio.CueLog.Skip(gCueLogBefore).ToList();
            var gShieldHitsT = gCueLogT.Count(c => c == "shield_hit");
            Check("R11-O1 T: grounded BALLOON + POGO normal MowDown immediately DropHead with own ds head/extras (not generic ZombieHead), cue +2; POGO Break clears HasObject & Altitude, phase Dying",
                balState.MowerSquashStarted && pogState.MowerSquashStarted && sdState.MowerSquashStarted &&
                fbState.MowerSquashStarted && dnState.MowerSquashStarted && bkState.MowerSquashStarted &&
                balState.Phase == ActorPhase.Dying && pogState.Phase == ActorPhase.Dying && sdState.Phase == ActorPhase.Dying &&
                fbState.Phase == ActorPhase.Dying && dnState.Phase == ActorPhase.Dying && bkState.Phase == ActorPhase.Dying &&
                !balState.RemoveRequested && !pogState.RemoveRequested && !sdState.RemoveRequested && !fbState.RemoveRequested &&
                !dnState.RemoveRequested && !bkState.RemoveRequested && rtg.MowerKills(mowerRow) == gKillsBefore + 6 &&
                gShieldHitsT == 0 && gCueLogT.Count(c => c == "mower_splat") == 6 && gCueLogT.Count(c => c == "mower") == 1 &&
                balState.HeadDropped && !balState.ArmDropped && pogState.HeadDropped && !pogState.ArmDropped &&
                !pogState.HasObject && pogState.Altitude == 0f && !sdState.HeadDropped && !fbState.HeadDropped &&
                !dnState.HeadDropped && !bkState.HeadDropped &&
                gCueT == gCueBefore + 2 &&
                gBalHead?.State is { } bhd && bhd.Definition.GroundOffsetY == 90f && bhd.Definition.LaunchAngleMin == 150f &&
                gBalHat?.State is { } bh && bh.Definition.Image == "reanim/Zombie_balloon_hat.png" &&
                gBalProp?.State is { } bp && bp.Definition.Image == "reanim/Zombie_balloon_propeller.png" &&
                gPogHead?.State is { } phd && phd.Definition.GroundOffsetY == 90f && phd.Definition.LaunchAngleMin == 150f &&
                gPogGlasses?.State is { } pg && pg.Definition.Image == "reanim/Zombie_paper_glasses.png" &&
                gLimbsT.Count(l => l.State?.Definition.Image == "particles/ZombieHead.png" && l.State.Definition.GroundOffsetY == 90f) == 0,
                $"squash bal={balState.MowerSquashStarted} pog={pogState.MowerSquashStarted} sd={sdState.MowerSquashStarted} fb={fbState.MowerSquashStarted} dn={dnState.MowerSquashStarted} bk={bkState.MowerSquashStarted} kills={rtg.MowerKills(mowerRow)}/{gKillsBefore} cues zombie_died {gCueBefore}->{gCueT} shield_hit={gShieldHitsT} newCueLog=[{string.Join(",", gCueLogT)}] balHead={balState.HeadDropped} balArm={balState.ArmDropped} pogHead={pogState.HeadDropped} pogState={pogState.Phase} pobg={pogState.HasObject} alt={pogState.Altitude} sdHead={sdState.HeadDropped} fbHead={fbState.HeadDropped} dnHead={dnState.HeadDropped} bkHead={bkState.HeadDropped} balImgs={(gBalHead == null ? "none" : gBalHead.State?.Definition.Image + "/g" + F(gBalHead.State?.Definition.GroundOffsetY ?? -1))} hat={(gBalHat != null)} prop={(gBalProp != null)} pogImg={(gPogHead == null ? "none" : gPogHead.State?.Definition.Image + "/g" + F(gPogHead.State?.Definition.GroundOffsetY ?? -1))} pogGlasses={(gPogGlasses != null)}");
            for (var i = 0; i < 50; i++) rtg.Step();
            await Frames(2);
            var gCue50 = rtg.Audio.CueLog.Count(c => c == "zombie_died");
            Check("R11-O1/O2 T+50: all six still 51-tick squash ticks=50; Balloon/Pogo head+extras alive from T, no arm yet; Z07-10 still no head/arm; no extra limbs cue",
                balState.MowerSquashStarted && pogState.MowerSquashStarted && sdState.MowerSquashStarted &&
                fbState.MowerSquashStarted && dnState.MowerSquashStarted && bkState.MowerSquashStarted &&
                balState.MowerSquashTicks == 50 && pogState.MowerSquashTicks == 50 && sdState.MowerSquashTicks == 50 &&
                fbState.MowerSquashTicks == 50 && dnState.MowerSquashTicks == 50 && bkState.MowerSquashTicks == 50 &&
                !balState.RemoveRequested && !pogState.RemoveRequested && !sdState.RemoveRequested && !fbState.RemoveRequested &&
                !dnState.RemoveRequested && !bkState.RemoveRequested && gCue50 == gCueT &&
                balState.HeadDropped && !balState.ArmDropped && pogState.HeadDropped && !pogState.ArmDropped &&
                !sdState.HeadDropped && !fbState.HeadDropped && !dnState.HeadDropped && !bkState.HeadDropped &&
                gBalHead != null && GodotObject.IsInstanceValid(gBalHead) && gBalHat != null && GodotObject.IsInstanceValid(gBalHat) &&
                gBalProp != null && GodotObject.IsInstanceValid(gBalProp) && gPogHead != null && GodotObject.IsInstanceValid(gPogHead) &&
                gPogGlasses != null && GodotObject.IsInstanceValid(gPogGlasses) &&
                LimbNodes(sg).Count(l => (l.State?.Definition.Image ?? "") is "reanim/Zombie_outerarm_hand.png" or "reanim/Zombie_football_leftarm_hand.png" or "reanim/Zombie_Jackson_outerarm_hand.png" or "reanim/Zombie_dancer_innerarm_hand.png" or "particles/ZombieArm.png") == 0,
                $"ticks bal={balState.MowerSquashTicks} pog={pogState.MowerSquashTicks} sd={sdState.MowerSquashTicks} fb={fbState.MowerSquashTicks} dn={dnState.MowerSquashTicks} bk={bkState.MowerSquashTicks} cues {gCueT}->{gCue50} headDrop bal={balState.HeadDropped}/pog={pogState.HeadDropped}/sd={sdState.HeadDropped}/fb={fbState.HeadDropped}/dn={dnState.HeadDropped}/bk={bkState.HeadDropped} headAlive={(gBalHead != null && GodotObject.IsInstanceValid(gBalHead))}/{(gPogHead != null && GodotObject.IsInstanceValid(gPogHead))} arms={LimbNodes(sg).Count(l => (l.State?.Definition.Image ?? "") is "reanim/Zombie_outerarm_hand.png" or "reanim/Zombie_football_leftarm_hand.png" or "reanim/Zombie_Jackson_outerarm_hand.png" or "reanim/Zombie_dancer_innerarm_hand.png" or "particles/ZombieArm.png")}");
            rtg.Step();
            await Frames(3);
            var gLimbsEnd = LimbNodes(sg);
            var gArmImages = new[] { "reanim/Zombie_outerarm_hand.png", "reanim/Zombie_football_leftarm_hand.png", "reanim/Zombie_Jackson_outerarm_hand.png", "reanim/Zombie_dancer_innerarm_hand.png", "particles/ZombieArm.png" };
            var gArmNodes = gLimbsEnd.Where(l => gArmImages.Contains(l.State?.Definition.Image ?? "")).ToList();
            int GArm(string img) => gArmNodes.Count(l => l.State?.Definition.Image == img);
            var gGenericHead = gLimbsEnd.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieHead.png" && l.State.Definition.GroundOffsetY == 0f);
            var gFootballHead = gLimbsEnd.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieFootballHead.png");
            var gDancerHead = gLimbsEnd.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieDancerHead.png");
            var gBackupHead = gLimbsEnd.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieBackupDancerHead.png");
            var gCueEnd = rtg.Audio.CueLog.Count(c => c == "zombie_died");
            // R13-V01/M02: spawn a REAL new plant after the Dancer head exists; compressed z must
            // keep Dancer head strictly above both the old and later plant, normal body/head,
            // while still below its own (and Backup) high-offset body.
            var gNewPlantHandle = rtg.Bridge.Spawn(new ActorSpawnRequest("P_01", 400f, gPlantRowY, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var gNewPlantNode = NodeFor(rtg, gNewPlantHandle.Id);
            var gNewPlantZ = gNewPlantNode?.ZIndex ?? -999;
            var gArmsOk = gArmNodes.Count == 6 && gArmNodes.All(l => l.State is { } ad && ad.Definition.GroundOffsetY == 0f && ad.Definition.LaunchAngleMin == 190f && ad.Definition.SpinAngleDegrees == -90f && ad.Definition.EmitterOffsetX == 30f && ad.Definition.DurationTicks == 60);
            Check("R11-O2 T+51: Z07/Z08/Z09/Z10 all squash complete 51 with own type head+arm images (Backup scale .84), Balloon/Pogo only arms; 10 limb cues (4 delayed heads + 6 arms; total12); old T heads alive",
                balState.RemoveRequested && pogState.RemoveRequested && sdState.RemoveRequested && fbState.RemoveRequested && dnState.RemoveRequested && bkState.RemoveRequested &&
                balState.Phase == ActorPhase.Dead && sdState.MowerSquashTicks == 51 && fbState.MowerSquashTicks == 51 && dnState.MowerSquashTicks == 51 && bkState.MowerSquashTicks == 51 &&
                gCueEnd == gCueBefore + 12 && gArmsOk && GArm("reanim/Zombie_outerarm_hand.png") == 2 &&
                GArm("reanim/Zombie_football_leftarm_hand.png") == 1 && GArm("reanim/Zombie_Jackson_outerarm_hand.png") == 1 &&
                GArm("reanim/Zombie_dancer_innerarm_hand.png") == 1 && GArm("particles/ZombieArm.png") == 1 &&
                gGenericHead != null && gFootballHead != null && gDancerHead != null && gBackupHead != null &&
                gDancerHead!.ZIndex == gDancerActorZ - 1 && gBackupHead!.ZIndex == gBackupActorZ + 1 &&
                gGenericHead!.ZIndex == gScreenDoorActorZ + 1 &&
                gDancerActorZ == RowBandZ.DancerBody(mowerRow) && gBackupActorZ == RowBandZ.ZombieBody(mowerRow) && gScreenDoorActorZ == RowBandZ.ZombieBody(mowerRow) &&
                gDancerHead.ZIndex == RowBandZ.DancerHead(mowerRow) && gDancerHead.ZIndex > gScreenDoorActorZ &&
                gDancerHead.ZIndex > gGenericHead.ZIndex && gDancerHead.ZIndex > gBackupActorZ && gDancerHead.ZIndex > gOldPlantZ && gDancerHead.ZIndex > gNewPlantZ &&
                gDancerHead.ZIndex < gDancerActorZ && gBackupHead.ZIndex == RowBandZ.ZombieLimb(mowerRow) &&
                gOldPlantZ == RowBandZ.Plant(mowerRow) && gNewPlantZ == RowBandZ.Plant(mowerRow) &&
                gOldPlantHandle.Id != 0 && gNewPlantHandle.Id != 0 &&
                gBackupHead.State!.Definition.Scale == 0.84f && gDancerHead.State!.Definition.Scale == 0.8f &&
                gBalHead != null && GodotObject.IsInstanceValid(gBalHead) && gBalHat != null && GodotObject.IsInstanceValid(gBalHat) &&
                gBalProp != null && GodotObject.IsInstanceValid(gBalProp) && gPogHead != null && GodotObject.IsInstanceValid(gPogHead) &&
                gPogGlasses != null && GodotObject.IsInstanceValid(gPogGlasses) &&
                gLimbsEnd.Count(l => l.State?.Definition.Image == "particles/ZombieHead.png") == 1 &&
                sdState.HeadDropped && fbState.HeadDropped && dnState.HeadDropped && bkState.HeadDropped && balState.ArmDropped && pogState.ArmDropped,
                $"removed={balState.RemoveRequested}/{pogState.RemoveRequested}/{sdState.RemoveRequested}/{fbState.RemoveRequested}/{dnState.RemoveRequested}/{bkState.RemoveRequested} ticks={balState.MowerSquashTicks}/{pogState.MowerSquashTicks}/{sdState.MowerSquashTicks}/{fbState.MowerSquashTicks}/{dnState.MowerSquashTicks}/{bkState.MowerSquashTicks} cues {gCueBefore}->{gCueT}->{gCueEnd} arms={gArmNodes.Count} armCounts outer={GArm("reanim/Zombie_outerarm_hand.png")}/football={GArm("reanim/Zombie_football_leftarm_hand.png")}/dancer={GArm("reanim/Zombie_Jackson_outerarm_hand.png")}/backup={GArm("reanim/Zombie_dancer_innerarm_hand.png")}/generic={GArm("particles/ZombieArm.png")} armsOk={gArmsOk} genericHead={(gGenericHead != null)} fbHead={(gFootballHead != null)} dancerHead={(gDancerHead != null)} backupHead={(gBackupHead != null)} backupScale={F(gBackupHead?.State?.Definition.Scale ?? -1)} z dancer={gDancerHead?.ZIndex}/{gDancerActorZ}-1 backup={gBackupHead?.ZIndex}/{gBackupActorZ}+1 generic={gGenericHead?.ZIndex}/{gScreenDoorActorZ}+1 plantsOld={gOldPlantZ} plantsNew={gNewPlantZ} backupOrdinaryBody={gBackupActorZ} backupOrdinaryHead={gBackupHead?.ZIndex} oldHeadsAlive={(gBalHead != null && GodotObject.IsInstanceValid(gBalHead))}/{(gBalHat != null && GodotObject.IsInstanceValid(gBalHat))}/{(gBalProp != null && GodotObject.IsInstanceValid(gBalProp))}/{(gPogHead != null && GodotObject.IsInstanceValid(gPogHead))}/{(gPogGlasses != null && GodotObject.IsInstanceValid(gPogGlasses))}");

            // ---------- Scene H: R12-M01 isolated Z07 ScreenDoor READY mower T exact cue log (no TakeShieldDamage shield_hit) ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sh, rth) = await OpenBattle("r164_burn_h_" + _tag); scene = sh; await Frames(2);
            var hosth = (IActorHost)rth.Bridge;
            var (sdHActor, sdHNode) = SpawnZ(rth, "Z_07", -17f, mowerRow);
            await Frames(2); sdHNode.SyncVisualFrame();
            var sdHState = sdHNode.State; sdHState.AiEnabled = false;
            AssertProbe(sdHState.ShieldHealth == 1100 && sdHState.ShieldType == ArmorFoley.ShieldDoor && rth.MowerPhaseFor(mowerRow) == MowerPhase.Idle,
                "R12-M01 Z07 shield 1100/type Door READY mower fixture");
            var shCueLogBefore = rth.Audio.CueLog.Count;
            var shKillsBefore = rth.MowerKills(mowerRow);
            rth.Step();
            await Frames(2);
            var shCuesT = rth.Audio.CueLog.Skip(shCueLogBefore).ToList();
            Check("R12-M01 Z07 ScreenDoor READY mower T CueLog exactly [mower,mower_splat] (NO shield_hit from TakeShieldDamage), enters squash Dying shield0/0 kills+1",
                sdHState.MowerSquashStarted && sdHState.Phase == ActorPhase.Dying && !sdHState.RemoveRequested &&
                sdHState.ShieldHealth == 0 && sdHState.ShieldType == 0 && rth.MowerKills(mowerRow) == shKillsBefore + 1 &&
                !shCuesT.Contains("shield_hit") && shCuesT.Count(c => c == "mower") == 1 &&
                shCuesT.Count(c => c == "mower_splat") == 1 && shCuesT.Count == 2 &&
                shCuesT.SequenceEqual(new[] { "mower", "mower_splat" }),
                $"squash={sdHState.MowerSquashStarted} phase={sdHState.Phase} shield={sdHState.ShieldHealth}/{sdHState.ShieldType} kills={rth.MowerKills(mowerRow)}/{shKillsBefore} cueLogBefore={shCueLogBefore} newCues=[{string.Join(",", shCuesT)}]");

            // ---------- Scene I: R13-V01/M02 Dancer DropHead z-order with ordinary, old plant and later new plant ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (si, rti) = await OpenBattle("r164_burn_i_" + _tag); scene = si; await Frames(2);
            var hosti = (IActorHost)rti.Bridge;
            var (oiActor, oiNode) = SpawnZ(rti, "Z_01", 330f, mowerRow);
            await Frames(2); oiNode.SyncVisualFrame();
            var (diActor, diNode) = SpawnZ(rti, "Z_09", 300f, mowerRow);
            await Frames(2); diNode.SyncVisualFrame();
            oiNode.State.AiEnabled = false; diNode.State.AiEnabled = false;
            var iPlantY = (float)BoardGeometry.GridToPixelY(0, mowerRow, rti.Plan.Terrain);
            var iOldPlantHandle = rti.Bridge.Spawn(new ActorSpawnRequest("P_01", 300f, iPlantY, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var iOldPlantNode = NodeFor(rti, iOldPlantHandle.Id);
            var iOldPlantZ = iOldPlantNode?.ZIndex ?? -999;
            var iOrdinaryBodyZ = oiNode.ZIndex; var iDancerBodyZ = diNode.ZIndex;
            AssertProbe(iOldPlantHandle.Id != 0 && iOrdinaryBodyZ == RowBandZ.ZombieBody(mowerRow) && iDancerBodyZ == RowBandZ.DancerBody(mowerRow) && iOldPlantZ == RowBandZ.Plant(mowerRow),
                "R14 expanded normal-death fixture ordinary body210, Dancer body213, old plant200");
            AssertProbe(ActorSimulation.ApplyDamage(oiNode.State, 10000, DamageKind.Normal, hosti), "ordinary normal lethal for z fixture");
            AssertProbe(ActorSimulation.ApplyDamage(diNode.State, 10000, DamageKind.Normal, hosti), "Dancer normal lethal for z fixture");
            oiNode.SyncVisualFrame(); diNode.SyncVisualFrame();
            await Frames(2);
            var iLimbs = LimbNodes(si);
            var iOrdHead = iLimbs.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieHead.png");
            var iDancerHead = iLimbs.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieDancerHead.png");
            var iNewPlantHandle = rti.Bridge.Spawn(new ActorSpawnRequest("P_01", 340f, iPlantY, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var iNewPlantNode = NodeFor(rti, iNewPlantHandle.Id);
            var iNewPlantZ = iNewPlantNode?.ZIndex ?? -999;
            Check("R13-V01/M02 normal death Dancer head is above ordinary body/head and both old & later new same-row plants, while below its own high-offset body",
                iOrdHead != null && iDancerHead != null && iOrdHead.ZIndex == RowBandZ.ZombieLimb(mowerRow) && iDancerHead.ZIndex == RowBandZ.DancerHead(mowerRow) &&
                iOrdinaryBodyZ == RowBandZ.ZombieBody(mowerRow) && iDancerBodyZ == RowBandZ.DancerBody(mowerRow) &&
                iDancerHead.ZIndex > iOrdinaryBodyZ && iDancerHead.ZIndex > iOrdHead.ZIndex &&
                iDancerHead.ZIndex > iOldPlantZ && iDancerHead.ZIndex > iNewPlantZ && iDancerHead.ZIndex < iDancerBodyZ &&
                iOldPlantZ == RowBandZ.Plant(mowerRow) && iNewPlantZ == RowBandZ.Plant(mowerRow),
                $"ordinaryBodyZ={iOrdinaryBodyZ} ordinaryHeadZ={iOrdHead?.ZIndex} dancerBodyZ={iDancerBodyZ} dancerHeadZ={iDancerHead?.ZIndex} oldPlantZ={iOldPlantZ} newPlantZ={iNewPlantZ} dancerHeadIndex={iDancerHead?.GetIndex()} newPlantIndex={iNewPlantNode?.GetIndex()} traderParent={(iDancerHead?.GetParent()?.Name ?? "")} newPlantParent={(iNewPlantNode?.GetParent()?.Name ?? "")}");

            // ---------- Scene J: R13-D01 true-window Z22 Ladder RNG independent cloned two-draw oracle ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sj, rtj) = await OpenBattle("r164_burn_j_" + _tag); scene = sj; await Frames(2);
            var hostj = (IActorHost)rtj.Bridge;
            var (lzActor, lzNode) = SpawnZ(rtj, "Z_22", 520f, mowerRow);
            await Frames(2); lzNode.SyncVisualFrame();
            var lzState = lzNode.State; lzState.AiEnabled = false;
            AssertProbe(lzState.IsAlive && lzState.ShieldHealth == 500 && lzState.ShieldType == ArmorFoley.ShieldLadder &&
                        lzState.Definition.Walk is null && lzState.Definition.MowerSquash is not null, "R13-D01 Z22 Ladder dataOnly walk=null shield500/3 fixture");
            var jRng0 = hostj.Rng.Clone();
            var jTwo = jRng0.Clone();
            var jRoll = jTwo.NextFloatRange(0.37 - 0.23);
            jTwo.NextBelow(2);
            var jExpectedTwo = jTwo.StateHash();
            var jOne = jRng0.Clone();
            jOne.NextFloatRange(0.37 - 0.23);
            var jExpectedOne = jOne.StateHash();
            var jBeforeHash = hostj.Rng.StateHash();
            var jDied = ActorSimulation.ApplyDamage(lzState, 1800, DamageKind.Mower, hostj);
            var jActual = hostj.Rng.StateHash();
            Check("R13-D01 true-window Z22 Ladder mower StartWalkAnim consumes exact source two draws (PickRandomSpeed then Rand(2)); not old one-draw port behavior",
                jDied && lzState.MowerSquashStarted && jActual == jExpectedTwo && jActual != jExpectedOne && jActual != jBeforeHash &&
                MathF.Abs(lzState.Speed - (0.23f + (float)jRoll)) < 0.001f,
                $"died={jDied} squash={lzState.MowerSquashStarted} actual={jActual} expectedTwo={jExpectedTwo} expectedOne={jExpectedOne} before={jBeforeHash} speed={F(lzState.Speed)} expectedSpeed={F(0.23f + (float)jRoll)}");
            for (var i = 0; i < 50; i++) rtj.Step();
            await Frames(2);
            Check("R13-D01 Z22 Ladder still normal 51-tick squash after RNG fix (ticks50 not removed)", lzState.MowerSquashStarted && lzState.MowerSquashTicks == 50 && !lzState.RemoveRequested, $"ticks={lzState.MowerSquashTicks} removed={lzState.RemoveRequested}");
            rtj.Step(); await Frames(2);
            Check("R13-D01 Z22 Ladder completes at T+51 removed", lzState.RemoveRequested && lzState.MowerSquashTicks == 51, $"ticks={lzState.MowerSquashTicks} removed={lzState.RemoveRequested}");

            // ---------- Scene K: R13-M01 true-window Z12 Snorkel Walking READY mower gets 51-tick squash, not immediate DieNoLoot ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sk, rtk) = await OpenBattle("r164_burn_k_" + _tag); scene = sk; await Frames(2);
            var hostk = (IActorHost)rtk.Bridge;
            var (snkActor, snkNode) = SpawnZ(rtk, "Z_12", -17f, mowerRow);
            await Frames(2); snkNode.SyncVisualFrame();
            var skState = snkNode.State; skState.AiEnabled = false;
            AssertProbe(skState.IsAlive && skState.SnorkelPhase == SnorkelPhase.Walking &&
                        skState.Definition.MowerSquash is not null && rtk.MowerPhaseFor(mowerRow) == MowerPhase.Idle,
                "R13-M01 Z12 Snorkel Walking READY mower fixture");
            var skKillsBefore = rtk.MowerKills(mowerRow);
            var skCueBefore = rtk.Audio.CueLog.Count(c => c == "zombie_died");
            rtk.Step();
            await Frames(2);
            Check("R13-M01 true-window Z12 Snorkel Walking READY mower enters ordinary MowDown 51-tick squash at T (not immediate DieNoLoot/Dead/removed)",
                skState.MowerSquashStarted && skState.Phase == ActorPhase.Dying && !skState.RemoveRequested && !skState.ImmediateBodyRemoval &&
                skState.Health == 0 && rtk.MowerKills(mowerRow) == skKillsBefore + 1 && rtk.MowerPhaseFor(mowerRow) == MowerPhase.Running &&
                !skState.HeadDropped && !skState.ArmDropped && rtk.Audio.CueLog.Count(c => c == "zombie_died") == skCueBefore,
                $"squash={skState.MowerSquashStarted} phase={skState.Phase} removed={skState.RemoveRequested} immediate={skState.ImmediateBodyRemoval} hp={skState.Health} kills={rtk.MowerKills(mowerRow)}/{skKillsBefore} mower={rtk.MowerPhaseFor(mowerRow)} head={skState.HeadDropped} arm={skState.ArmDropped} cues={rtk.Audio.CueLog.Count(c => c == "zombie_died")}/{skCueBefore}");
            for (var i = 0; i < 50; i++) rtk.Step();
            await Frames(2);
            Check("R13-M01 Z12 Snorkel squash remains at T+50 ticks50, not removed, no head/arm yet", skState.MowerSquashStarted && skState.MowerSquashTicks == 50 && !skState.RemoveRequested && !skState.HeadDropped && !skState.ArmDropped,
                $"squash={skState.MowerSquashStarted} ticks={skState.MowerSquashTicks} removed={skState.RemoveRequested} head={skState.HeadDropped} arm={skState.ArmDropped}");
            rtk.Step();
            await Frames(3);
            var kLimbs = LimbNodes(sk);
            var kHead = kLimbs.FirstOrDefault(l => l.State?.Definition.Image == "reanim/Zombie_snorkle_head.png");
            var kArm = kLimbs.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieArm.png");
            var kCueAfter = rtk.Audio.CueLog.Count(c => c == "zombie_died");
            Check("R13-M01 T+51 Snorkel squash completes: removed ticks51, head reanim/Zombie_snorkle_head.png + arm particles/ZombieArm.png, two limbs cues; normal death special not used",
                skState.RemoveRequested && skState.MowerSquashTicks == 51 && skState.HeadDropped && skState.ArmDropped &&
                kHead != null && kHead.State?.Definition.GroundOffsetY == 0f && kArm != null && kArm.State?.Definition.GroundOffsetY == 0f &&
                kCueAfter == skCueBefore + 2,
                $"removed={skState.RemoveRequested} ticks={skState.MowerSquashTicks} head={skState.HeadDropped} arm={skState.ArmDropped} headNode={(kHead == null ? "none" : kHead.State?.Definition.Image + "/g" + F(kHead.State?.Definition.GroundOffsetY ?? -1))} armNode={(kArm == null ? "none" : kArm.State?.Definition.Image + "/g" + F(kArm.State?.Definition.GroundOffsetY ?? -1))} cues={skCueBefore}->{kCueAfter}");

            // ---------- Scene L: R14-V01 round30 expanded cross-layer true-window order ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sx, rtx) = await OpenBattle("r164_burn_l_" + _tag); scene = sx; await Frames(2);
            var hostx = (IActorHost)rtx.Bridge;
            var rowYx = (float)BoardGeometry.GridToPixelY(0, mowerRow, rtx.Plan.Terrain);
            var (ordxActor, ordxNode) = SpawnZ(rtx, "Z_01", 450f, mowerRow);
            await Frames(2); ordxNode.SyncVisualFrame(); ordxNode.State.AiEnabled = false;
            var (d1xActor, d1xNode) = SpawnZ(rtx, "Z_09", 300f, mowerRow);
            await Frames(2); d1xNode.SyncVisualFrame(); d1xNode.State.AiEnabled = false;
            var (bkxActor, bkxNode) = SpawnZ(rtx, "Z_10", 360f, mowerRow);
            await Frames(2); bkxNode.SyncVisualFrame(); bkxNode.State.AiEnabled = false;
            var (ord2xActor, ord2xNode) = SpawnZ(rtx, "Z_01", 600f, mowerRow);
            await Frames(2); ord2xNode.SyncVisualFrame(); ord2xNode.State.AiEnabled = false;
            var ordxBodyEff = EffectiveCanvasZ(ordxNode); var d1xBodyEff = EffectiveCanvasZ(d1xNode);
            var bkxBodyEff = EffectiveCanvasZ(bkxNode); var bkxRelZ = bkxNode.ZIndex;
            var oldPxH = rtx.Bridge.Spawn(new ActorSpawnRequest("P_01", 520f, rowYx, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2); var oldPxN = NodeFor(rtx, oldPxH.Id); var oldPxEff = EffectiveCanvasZ(oldPxN);
            AssertProbe(ActorSimulation.ApplyDamage(ord2xNode.State, 10000, DamageKind.Normal, hostx), "Scene L ordinary normal lethal for head z fixture");
            ord2xNode.SyncVisualFrame(); await Frames(2);
            var ordHeadx = LimbNodes(sx).FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieHead.png");
            var ordHeadEff = EffectiveCanvasZ(ordHeadx);
            var p18xH = rtx.Bridge.Spawn(new ActorSpawnRequest("P_18", 470f, rowYx, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2); var p18xN = NodeFor(rtx, p18xH.Id)!; p18xN.SyncVisualFrame();
            var guardx = 0;
            while (guardx++ < 160 && !ActorRenderOrderRules.UsesRaisedRenderOrder(p18xN.State)) { rtx.Step(); }
            await Frames(2); p18xN.SyncVisualFrame();
            AssertProbe(guardx < 160 && ActorRenderOrderRules.UsesRaisedRenderOrder(p18xN.State) && p18xN.ZIndex == RowBandZ.Particle(mowerRow),
                "Scene L real P_18 reaches raised Squash state and z=expanded particle slot");
            var projxN = sx.FindChild("ProjectileLayerRow_2", true, false);
            var hitxN = sx.FindChild("ProjectileParticlesRow_2", true, false);
            var mowerxN = sx.FindChild("Mower2", true, false);
            var projxEff = EffectiveCanvasZ(projxN); var hitxEff = EffectiveCanvasZ(hitxN); var mowerxEff = EffectiveCanvasZ(mowerxN);
            var profBeforeX = rtx.MowerPhaseFor(mowerRow);
            var (d2xActor, d2xNode) = SpawnZ(rtx, "Z_09", -17f, mowerRow);
            await Frames(2); d2xNode.SyncVisualFrame(); d2xNode.State.AiEnabled = false;
            var d2xBodyEff = EffectiveCanvasZ(d2xNode);
            AssertProbe(profBeforeX == MowerPhase.Idle && d2xNode.State.IsAlive && d2xNode.ZIndex == RowBandZ.DancerBody(mowerRow),
                "Scene L READY mower + grounded Dancer2 fixture expanded body213");
            rtx.Step(); await Frames(2);
            for (var i = 0; i < 50; i++) rtx.Step();
            await Frames(2); rtx.Step(); await Frames(3);
            var lxLimbs = LimbNodes(sx);
            var d2Headx = lxLimbs.FirstOrDefault(l => l.State?.Definition.Image == "particles/ZombieDancerHead.png");
            var d2Armx = lxLimbs.FirstOrDefault(l => l.State?.Definition.Image == "reanim/Zombie_Jackson_outerarm_hand.png");
            var d2HeadEff = EffectiveCanvasZ(d2Headx); var d2ArmEff = EffectiveCanvasZ(d2Armx);
            var newPxH = rtx.Bridge.Spawn(new ActorSpawnRequest("P_01", 400f, rowYx, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2); var newPxN = NodeFor(rtx, newPxH.Id); var newPxEff = EffectiveCanvasZ(newPxN);
            var sqEff = EffectiveCanvasZ(p18xN); var sqRaised = ActorRenderOrderRules.UsesRaisedRenderOrder(p18xN.State);
            Check("R14-V01 round30 true-window expanded cross-layer: hit < projectile < mower < raised Squash all strictly above Dancer body/head/arm; Dancer head above ordinary body/head/Backup/old+new plant and below own body; Backup ordinary",
                d2Headx != null && d2Armx != null && ordHeadx != null && projxN != null && hitxN != null && mowerxN != null &&
                d2xNode.State.MowerSquashStarted && d2xNode.State.MowerSquashTicks == 51 && sqRaised &&
                d2HeadEff == 5 + RowBandZ.DancerHead(mowerRow) && d2ArmEff == 5 + RowBandZ.DancerArm(mowerRow) &&
                d2xBodyEff == 5 + RowBandZ.DancerBody(mowerRow) && d1xBodyEff == d2xBodyEff &&
                bkxBodyEff == ordxBodyEff && bkxRelZ == RowBandZ.ZombieBody(mowerRow) &&
                ordxBodyEff == 5 + RowBandZ.ZombieBody(mowerRow) && ordHeadEff == 5 + RowBandZ.ZombieLimb(mowerRow) &&
                oldPxEff == 5 + RowBandZ.Plant(mowerRow) && newPxEff == 5 + RowBandZ.Plant(mowerRow) &&
                d2HeadEff > ordxBodyEff && d2HeadEff > ordHeadEff && d2HeadEff > bkxBodyEff &&
                d2HeadEff > oldPxEff && d2HeadEff > newPxEff && d2HeadEff < d2xBodyEff && d2xBodyEff < d2ArmEff &&
                projxEff == 5 + RowBandZ.Projectile(mowerRow) && mowerxEff == 5 + RowBandZ.Mower(mowerRow) &&
                hitxEff == 5 + RowBandZ.HitParticle(mowerRow) && sqEff == 5 + RowBandZ.Particle(mowerRow) &&
                hitxEff > d2ArmEff && projxEff > d2ArmEff && mowerxEff > d2ArmEff && sqEff > d2ArmEff &&
                hitxEff > d2HeadEff && projxEff > d2HeadEff && mowerxEff > d2HeadEff && sqEff > d2HeadEff &&
                hitxEff < projxEff && projxEff < mowerxEff && mowerxEff < sqEff,
                $"effective ordinaryBody={ordxBodyEff} ordinaryHead={ordHeadEff} d1Body={d1xBodyEff} backupBody={bkxBodyEff} (rel {bkxRelZ}) dancer2Body={d2xBodyEff} dancerHead={d2HeadEff} dancerArm={d2ArmEff} plantOld={oldPxEff} plantNew={newPxEff} projectile={projxEff} mower={mowerxEff} hit={hitxEff} squash={sqEff} squashRaised={sqRaised} squashState={p18xN.State} guard={guardx} d2Ticks={d2xNode.State.MowerSquashTicks} layers={(projxN == null ? "noProj" : projxN.Name.ToString())}/{(hitxN == null ? "noHit" : hitxN.Name.ToString())}/{(mowerxN == null ? "noMower" : mowerxN.Name.ToString())}");

            // ---------- Scene M: R15 TOP particles above all rows + house-entry/door expanded z ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sm, rtm) = await OpenBattle("r164_burn_m_" + _tag); scene = sm; await Frames(2);
            var hostm = (IActorHost)rtm.Bridge;
            var rowYm = (float)BoardGeometry.GridToPixelY(0, mowerRow, rtm.Plan.Terrain);
            var topNames = new[] { "PlantingParticles", "PoolPlantingParticles", "ProjectileTrailParticles" };
            var topZs = topNames.Select(n => EffectiveCanvasZ(sm.FindChild(n, true, false))).ToArray();
            Check("R15-V01/M04 TOP particle layers are root-relative above every row (effective TopParticle591) and below HUD592",
                topZs.All(z => z == LevelLayerZ.TopParticle) && LevelLayerZ.TopParticle > LevelLayerZ.HighestBoardZ &&
                LevelLayerZ.TopParticle < LevelLayerZ.TopUi && topZs.All(z => z > LevelLayerZ.HighestBoardZ),
                "names=" + string.Join(",", topNames) + " eff=[" + string.Join(",", topZs) + "] top=" + LevelLayerZ.TopParticle + " highestBoard=" + LevelLayerZ.HighestBoardZ);
            Check("R17-M01/M02 Actor.ParticleCanvasZ: TOP400000/legacy44/45 → TopParticle591; FOG+1 500001 → AboveFog594 (above Fog593, below TopUi595)",
                Actor.ParticleCanvasZ(400000) == LevelLayerZ.TopParticle && Actor.ParticleCanvasZ(500001) == LevelLayerZ.AboveFog &&
                Actor.ParticleCanvasZ(45) == LevelLayerZ.TopParticle && Actor.IsTopCanvasParticleZ(400000) && Actor.IsTopCanvasParticleZ(500001) &&
                Actor.IsAboveFogCanvasParticleZ(500001) && !Actor.IsAboveFogCanvasParticleZ(400000) &&
                LevelLayerZ.TopParticle == 591 && LevelLayerZ.Fog == 593 && LevelLayerZ.AboveFog == 594 && LevelLayerZ.TopUi == 595,
                $"PCZ(400000)={Actor.ParticleCanvasZ(400000)} PCZ(500001)={Actor.ParticleCanvasZ(500001)} PCZ(45)={Actor.ParticleCanvasZ(45)} aboveFog500001={Actor.IsAboveFogCanvasParticleZ(500001)}");
            var ctrlMH = rtm.Bridge.Spawn(new ActorSpawnRequest("P_01", 100f, rowYm, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2); var ctrlMN = NodeFor(rtm, ctrlMH.Id); var ctrlMEff = EffectiveCanvasZ(ctrlMN);
            var cherryMH = rtm.Bridge.Spawn(new ActorSpawnRequest("P_03", 420f, rowYm, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var pguard = 0;
            while (pguard++ < 150 && !sm.FindChildren("ParticleEffect_powie_*", "", true, false).OfType<ParticleEffectNode>().Any(n => GodotObject.IsInstanceValid(n) && n.Visible)) rtm.Step();
            await Frames(2);
            var powieM = sm.FindChildren("ParticleEffect_powie_*", "", true, false).OfType<ParticleEffectNode>().FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.Visible);
            var powieMEff = EffectiveCanvasZ(powieM);
            Check("R15-V01 dynamic real P_03 CherryBomb Powie is root-level TOP above row2 plant205 (guard<150)",
                pguard < 150 && ctrlMN != null && powieM != null && ctrlMEff == LevelLayerZ.EntityRoot + RowBandZ.Plant(mowerRow) &&
                powieMEff == LevelLayerZ.TopParticle && !powieM.ZAsRelative && powieMEff > ctrlMEff && powieMEff > LevelLayerZ.HighestBoardZ && powieMEff < LevelLayerZ.TopUi,
                $"guard={pguard} powieEff={powieMEff} powieRel={powieM?.ZIndex} ctrlEff={ctrlMEff} asRelative={powieM?.ZAsRelative} top={LevelLayerZ.TopParticle}");
            var houseSpawnedM = rtm.SpawnHouseEntryZombieForTest(-99f, mowerRow);
            var updateHouseM = typeof(LevelScene).GetMethod("UpdateHouseEntryZombie", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var hguard = 0;
            while (hguard++ < 3000 && (!rtm.HouseEntryActive || rtm.HouseEntryTicks <= 1600))
            {
                rtm.Step();
                updateHouseM.Invoke(sm, null);
            }
            await Frames(2); updateHouseM.Invoke(sm, null);
            var houseActorM = rtm.HouseEntryHandle != 0 ? NodeFor(rtm, rtm.HouseEntryHandle) : null;
            var doorM = sm.FindChild("HouseDoorTopLayer", true, false) as CanvasItem;
            var ctrlMEnd = NodeFor(rtm, ctrlMH.Id);
            Check("R15-V02/M04 house-entry winner uses RowBandZ HouseEntryZombieSlot205 (effective210) > row2 plant205; visible path no old21 override",
                houseSpawnedM && houseActorM != null && houseActorM.Visible && houseActorM.State.Row == 2 &&
                houseActorM.ZIndex == RowBandZ.At(2, RowBandZ.HouseEntryZombieSlot) &&
                EffectiveCanvasZ(houseActorM) == LevelLayerZ.EntityRoot + RowBandZ.At(2, RowBandZ.HouseEntryZombieSlot) &&
                ctrlMEnd != null && EffectiveCanvasZ(houseActorM) > EffectiveCanvasZ(ctrlMEnd) && EffectiveCanvasZ(houseActorM) < LevelLayerZ.EntityRoot + RowBandZ.ZombieBody(2),
                $"spawned={houseSpawnedM} ticks={rtm.HouseEntryTicks} active={rtm.HouseEntryActive} actorRel={houseActorM?.ZIndex} actorEff={EffectiveCanvasZ(houseActorM)} row2PlantEff={EffectiveCanvasZ(ctrlMEnd)} ordinaryBodyEff={LevelLayerZ.EntityRoot + RowBandZ.ZombieBody(2)}");
            Check("R15-V02/M04 HouseDoorTopLayer sits above row2 highest and row3 grave, below row3 plant (rel299/eff304), not old29",
                doorM != null && doorM.ZIndex == RowBandZ.Grave(3) + 2 && EffectiveCanvasZ(doorM) == LevelLayerZ.EntityRoot + RowBandZ.Grave(3) + 2 &&
                EffectiveCanvasZ(doorM) > LevelLayerZ.EntityRoot + RowBandZ.HighestEffect(2) &&
                EffectiveCanvasZ(doorM) > LevelLayerZ.EntityRoot + RowBandZ.Grave(3) &&
                EffectiveCanvasZ(doorM) < LevelLayerZ.EntityRoot + RowBandZ.Plant(3),
                $"doorRel={doorM?.ZIndex} doorEff={EffectiveCanvasZ(doorM)} row2HighestEff={LevelLayerZ.EntityRoot + RowBandZ.HighestEffect(2)} row3GraveEff={LevelLayerZ.EntityRoot + RowBandZ.Grave(3)} row3PlantEff={LevelLayerZ.EntityRoot + RowBandZ.Plant(3)}");

            // ---------- Scene N: R16-D01/V01/M01 real 1-5 conveyor EXPLODE_O_NUT Powie TOP ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sn36, rtn) = await OpenBattle("r164_burn_n_" + _tag, "1-5"); scene = sn36; await Frames(2);
            var conveyorN = typeof(LevelRuntime).GetField("_conveyor", Flags)?.GetValue(rtn);
            var addCardN = conveyorN?.GetType().GetMethod("AddCard", Flags);
            var addedN = addCardN != null && AddMethodResult(addCardN.Invoke(conveyorN, new object[] { "EXPLODE_O_NUT" }));
            var cardsN = (System.Collections.IList)typeof(LevelRuntime).GetField("_battleCards", Flags)!.GetValue(rtn)!;
            var nutSlotN = cardsN.Count - 1;
            var selectedN = addedN && rtn.SelectBattleCard(nutSlotN);
            var plantedN = selectedN && rtn.TryPlantSelected(1, 2);
            await Frames(2);
            var nutN = rtn.BowlingNuts.LastOrDefault(n => n.Explosive);
            var nutHandleN = nutN?.Id ?? 0;
            var (znActorN, znNodeN) = nutN != null ? SpawnZ(rtn, "Z_01", nutN.X + 55f, nutN.Row) : (null!, null!);
            if (znNodeN != null) { await Frames(2); znNodeN.State.AiEnabled = false; }
            var nguard = 0;
            while (nguard++ < 140 && !sn36.FindChildren("ParticleEffect_powie*", "", true, false).OfType<ParticleEffectNode>().Any(n => GodotObject.IsInstanceValid(n) && n.Visible)) rtn.Step();
            await Frames(2);
            var powieN = sn36.FindChildren("ParticleEffect_powie*", "", true, false).OfType<ParticleEffectNode>().FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.Visible);
            var powieNEff = EffectiveCanvasZ(powieN);
            Check("R16-D01/V01/M01 1-5 conveyor EXPLODE_O_NUT real hit: ExplosionFx Powie uses TOP via Actor.ParticleCanvasZ rel591/eff591 ZAsRelative=false above all rows",
                conveyorN != null && addedN && selectedN && plantedN && nutHandleN != 0 && nguard < 140 && powieN != null &&
                powieN.ZIndex == LevelLayerZ.TopParticle && !powieN.ZAsRelative && powieNEff == LevelLayerZ.TopParticle &&
                powieNEff > LevelLayerZ.HighestBoardZ && powieNEff < LevelLayerZ.Fog,
                $"added={addedN} selected={selectedN} planted={plantedN} nut={nutHandleN} slot={nutSlotN} guard={nguard} powieRel={powieN?.ZIndex} eff={powieNEff} asRelative={powieN?.ZAsRelative} top={LevelLayerZ.TopParticle} fog={LevelLayerZ.Fog}");

            // ---------- Scene O: R16-M02 Lead Dancer mower puff +2 slot15 / cloud +1 slot14 ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (so, rto) = await OpenBattle("r164_burn_o_" + _tag); scene = so; await Frames(2);
            var (daO, dnO) = SpawnZ(rto, "Z_09", -17f, mowerRow);
            await Frames(2); dnO.SyncVisualFrame(); dnO.State.AiEnabled = false;
            var dancerBodyO = RowBandZ.DancerBody(mowerRow); var dancerArmO = RowBandZ.DancerArm(mowerRow);
            dnO.State.Phase = ActorPhase.Dying; // source puff row !IsAlive / DYING, real trajectory
            var oguard = 0;
            rto.Step(); await Frames(3);
            var puffO = so.FindChildren("OneShotReanim_Puff_*", "", true, false).OfType<OneShotReanimEffect>().FirstOrDefault(n => GodotObject.IsInstanceValid(n));
            var cloudO = so.FindChildren("ParticleEffect_mower_cloud_*", "", true, false).OfType<ParticleEffectNode>().FirstOrDefault(n => GodotObject.IsInstanceValid(n));
            var puffOZ = EffectiveCanvasZ(puffO); var cloudOZ = EffectiveCanvasZ(cloudO);
            Check("R16-M02 Lead Dancer mower puff uses body+2 slot15 eff220 and cloud body+1 slot14 eff219: above Dancer body218/arm219 (ordinary stays12/11)",
                puffO != null && cloudO != null &&
                puffO.ZIndex == RowBandZ.At(mowerRow, RowBandZ.DancerBodySlot + 2) && cloudO.ZIndex == RowBandZ.At(mowerRow, RowBandZ.DancerBodySlot + 1) &&
                puffOZ == LevelLayerZ.EntityRoot + RowBandZ.At(mowerRow, RowBandZ.DancerBodySlot + 2) &&
                cloudOZ == LevelLayerZ.EntityRoot + RowBandZ.At(mowerRow, RowBandZ.DancerBodySlot + 1) &&
                puffOZ > cloudOZ && cloudOZ == LevelLayerZ.EntityRoot + dancerArmO &&
                puffOZ > LevelLayerZ.EntityRoot + dancerArmO && cloudOZ > LevelLayerZ.EntityRoot + dancerBodyO,
                $"body={dancerBodyO} arm={dancerArmO} puffRel={puffO?.ZIndex} puffEff={puffOZ} cloudRel={cloudO?.ZIndex} cloudEff={cloudOZ} ordinaryPuff={RowBandZ.At(mowerRow, RowBandZ.ZombieBodySlot + 2)} ordinaryCloud={RowBandZ.At(mowerRow, RowBandZ.ZombieBodySlot + 1)} guard={oguard}");

            // ---------- Scene P: R16-V02 strict TOP < CursorPreview < Fog/Storm < TopUi in real 4-1 fog ----------
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
            var (sp, rtp) = await OpenBattle("r164_burn_p_" + _tag, "4-1"); scene = sp; await Frames(3);
            var fogP = sp.FindChild("FogLayer", true, false) as CanvasItem;
            var topP = sp.FindChild("PlantingParticles", true, false) as CanvasItem;
            var previewP = sp.FindChild("PlantPreviewLayer", true, false) as CanvasItem;
            var topPEff = EffectiveCanvasZ(topP); var previewPEff = EffectiveCanvasZ(previewP); var fogPEff = EffectiveCanvasZ(fogP);
            Check("R17-M02/R16-V02 real 4-1: board590 < TOP dirt591 == CursorPreview591 (preview earlier sibling) < FogLayer593 < AboveFog594 < TopUi595; dirt under fog",
                rtp.StageHasFog && fogP != null && fogP.Visible && rtp.FogOpacityAt(6, 0) > 0 && topP != null && previewP != null &&
                LevelLayerZ.HighestBoardZ == 590 && LevelLayerZ.TopParticle == 591 && LevelLayerZ.CursorPreview == LevelLayerZ.TopParticle &&
                LevelLayerZ.Fog == 593 && LevelLayerZ.AboveFog == 594 && LevelLayerZ.TopUi == 595 &&
                LevelLayerZ.TopParticle < LevelLayerZ.Fog && LevelLayerZ.Fog < LevelLayerZ.AboveFog && LevelLayerZ.AboveFog < LevelLayerZ.TopUi &&
                topPEff == LevelLayerZ.TopParticle && previewPEff == LevelLayerZ.CursorPreview && previewPEff == topPEff && fogPEff == LevelLayerZ.Fog &&
                topPEff > LevelLayerZ.HighestBoardZ && topPEff < fogPEff && fogPEff < LevelLayerZ.TopUi &&
                previewP.GetIndex() < topP.GetParent()!.GetIndex(),
                $"fog={rtp.StageHasFog} fogVisible={fogP?.Visible} opacity(6,0)={rtp.FogOpacityAt(6, 0)} topEff={topPEff} previewEff={previewPEff} previewIndex={previewP?.GetIndex()} entityRootIndex={topP?.GetParent()?.GetIndex()} fogEff={fogPEff} highestBoard={LevelLayerZ.HighestBoardZ} topUi={LevelLayerZ.TopUi}");
            var rowYp = (float)BoardGeometry.GridToPixelY(0, mowerRow, rtp.Plan.Terrain);
            var lanternH = rtp.Bridge.Spawn(new ActorSpawnRequest("P_26", 100f, rowYp, mowerRow, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var lanternP = sp.FindChildren("ParticleEffect_lantern_shine*", "", true, false).OfType<ParticleEffectNode>().FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.Visible);
            var lanternEff = EffectiveCanvasZ(lanternP);
            Check("R17-M01 real 4-1 P_26 Plantern lantern_shine (source FOG+1=500001) uses AboveFog594: rel/eff594 ZAsRelative=false > FogLayer593 and TOP591, below TopUi595",
                lanternH.Id != 0 && lanternP != null && lanternP.ZIndex == LevelLayerZ.AboveFog && !lanternP.ZAsRelative && lanternEff == LevelLayerZ.AboveFog &&
                lanternEff > fogPEff && lanternEff > topPEff && lanternEff < LevelLayerZ.TopUi && Actor.ParticleCanvasZ(500001) == LevelLayerZ.AboveFog,
                $"lanternHandle={lanternH.Id} lanternRel={lanternP?.ZIndex} lanternEff={lanternEff} asRelative={lanternP?.ZAsRelative} fogEff={fogPEff} topEff={topPEff} aboveFog={LevelLayerZ.AboveFog} topUi={LevelLayerZ.TopUi}");

            GD.Print($"R164 BURN DONE wide={_wide} tag={_tag} out={_outDir}");
            if (scene != null) { scene.QueueFree(); await Frames(3); scene = null; }
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
            GD.PrintErr(ex.ToString());
        }
        finally
        {
            try { if (scene != null) scene.QueueFree(); GetTree().Paused = false; } catch { }
            GD.Print($"R164 BURN SUMMARY tag={_tag} pass={_passed} fail={_failed} wide={_wide}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
