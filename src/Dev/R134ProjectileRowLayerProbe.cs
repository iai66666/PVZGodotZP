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

/// <summary>
/// r134 real-window probe (non-headless). Drives the real res://src/Scenes/LevelScene.tscn in
/// 3-1 / 3-9 (six-row pool) with Engine.TimeScale=0 and explicit runtime.Step() ticks only.
///   T   topology: legacy _projectileLayer controller keeps Z=44/eff49, name, Source/Visuals and
///       Visible but is non-drawing (RowLayered=true); six child layers ProjectileLayerRow_0..5
///       have RowFilter=row and child Z = -42,-32,-22,-12,-2,+8 => effective 7,17,27,37,47,57;
///       controller.LastDrawnCount aggregates; r131 hit layers stay at row*10+2 in EntityLayer
///       (earlier in tree than the ProjectileLayer controller); mower same-z later sibling;
///       HUD65/preview64/HighestBoardZ63 unchanged.
///   N   natural row5 PEASHOOTER / SNOW_PEA / REPEATER (3-1, col1 row5, frozen Z_01@760 row5):
///       real UpdateShooting fires a real projectile; capture while its cel is over a row5
///       WALL_NUT (col3) and again while it is just before the row5 zombie. Pixel oracle: hide
///       _projectileLayer (all row children) and the cover actor to classify who is on top.
///   L   row0..4 manual PEA at x=297 (no Step: state is just before the hit tick) with a frozen
///       Z_01 at x=255 in row r and row r+1: six-state visible-toggle oracle for same-row zombie
///       above + opaque next-row zombie below, plus a probe-only NEGATIVE CONTROL raising the row
///       layer above the next row (restored).
///   F   3-9 natural PEASHOOTER at (1,5) -> row5 TORCHWOOD at (3,5) -> real FIRE_PEA
///       (REANIM_FIRE_PEA ReanimPlayer) over a row5 WALL_NUT at (4,5) and near a frozen row5
///       Z_01 at x=760: the FirePea reanim must be visible above the plant/zombie after r134
///       (before: Z=44/eff49 below row5 plant 50/55 and zombie 51/56).
/// The probe compiles against the unfixed baseline too (it uses node names and reflection for
/// r134-only properties RowFilter/RowLayered/RowLayers), so the same run on baseline_project is
/// the BEFORE data.
/// </summary>
public partial class R134ProjectileRowLayerProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r134-probe";
    private string _tag = "r134";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private readonly List<string> _statLines = new();

    private static readonly string[] Picks31 = { "PEASHOOTER", "SNOW_PEA", "REPEATER", "WALL_NUT", "PUFF_SHROOM", "SCAREDY_SHROOM" };
    private static readonly string[] Picks310 = { "PEASHOOTER", "WALL_NUT", "LILY_PAD", "TORCHWOOD", "TALL_NUT", "SUNFLOWER" };
    private static readonly int[] Rows = { 0, 1, 2, 3, 4, 5 };

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R134 PASS " : "R134 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R134 LOG " + s);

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

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            L("start tag=" + _tag + " seed=" + _seed + " window=" + DisplayServer.WindowGetSize() + " project=" + ProjectSettings.GlobalizePath("res://"));
            await TopologyAsync();
            GC.Collect();
            foreach (var shooter in new[] { "PEASHOOTER", "SNOW_PEA", "REPEATER" })
            {
                await Row5NaturalShooterAsync(shooter, shooter == "PEASHOOTER" ? "PEA" : shooter == "SNOW_PEA" ? "SNOW_PEA" : "PEA");
                GC.Collect();
            }
            for (var row = 0; row < 5; row++)
            {
                await RowLaneAsync(row);
                GC.Collect();
            }
            await FirePea310Async();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.Print("R134 EXCEPTION " + ex);
        }
        try
        {
            File.WriteAllText(Path.Combine(_outDir, _tag + "_pixel_stats.tsv"),
                "tag\tname\tw\th\tch\tkind\tfootprint\tcoverPixels\toverlap\tvisible\thidden\tmeanDeltaVisible\ttargetOverlap\ttargetVisible\ttargetHidden\ttargetExclusiveOverlap\ttargetExclusiveVisible\ttargetExclusiveHidden\tnextOverlap\tnextVisible\tnextHidden\tnextOpaqueOverlap\tnextOpaqueVisible\tnextOpaqueHidden\tnextPartialOverlap\tnextPartialVisible\n" +
                string.Join("\n", _statLines) + "\n");
        }
        catch (Exception ex) { L("stat write failed " + ex.Message); }
        GD.Print("R134 SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed + " seed=" + _seed + " resolution=" + DisplayServer.WindowGetSize());
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ generic helpers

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
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static T Fld<T>(object o, string name)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) return (T)f.GetValue(o)!;
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private static void SetFld(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) { f.SetValue(o, value); return; }
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private static void SetProp(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var p = t.GetProperty(name, Flags | BindingFlags.DeclaredOnly);
            if (p != null) { p.SetValue(o, value); return; }
        }
        throw new MissingMemberException(o.GetType().Name + "." + name);
    }

    private static object? Prop(object o, string name)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var p = t.GetProperty(name, Flags | BindingFlags.DeclaredOnly);
            if (p != null) return p.GetValue(o);
        }
        return null;
    }

    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");

    private static string Describe(LevelRuntime rt) => "phase=" + rt.Phase + " tick=" + rt.Tick + " btick=" + rt.BattleTick + " wave=" + rt.WaveIndex + "/" + rt.WaveCount + " seed=" + rt.Seed + " sun=" + rt.Sun;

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

    private static int EffectiveZ(Node node)
    {
        var sum = 0;
        for (Node? n = node; n is not null; n = n.GetParent())
        {
            if (n is CanvasItem ci)
            {
                sum += ci.ZIndex;
                if (!ci.ZAsRelative) break;
            }
        }
        return sum;
    }

    private static void Freeze(LevelRuntime rt, long handle)
    {
        var s = StateOf(rt, handle);
        if (s is null) return;
        s.AiEnabled = false;
        s.Speed = 0f;
    }

    private bool Plant(LevelRuntime rt, string seed, int col, int row)
    {
        var slot = Slot(rt, seed);
        if (slot < 0) return false;
        rt.BattleCards[slot].CooldownTicks = 0;
        return rt.TryPlant(slot, col, row);
    }

    private static (long Handle, ActorInstance? State) SpawnAt(LevelScene scene, LevelRuntime rt, string id, float x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return (0, null);
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, StateOf(rt, ns.Handle));
    }

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var mower)) mower.Phase = MowerPhase.Finished;
    }

    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_waveCountdownStart", 1000000);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }

    private static (long Handle, ActorInstance? State) ActorAtCell(LevelRuntime rt, int col, int row)
    {
        var x = BoardGeometry.GridToPixelX(col);
        foreach (var s in Snap(rt))
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f)
                return (s.Handle, StateOf(rt, s.Handle));
        return (0, null);
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootBattleAsync(string profileName, string levelId, int ordinal, IReadOnlyList<string> picks)
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(ordinal).Definition;
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, ordinal, def.SeedBank.Chooser!.Pool));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")!;
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", levelId);
        SetFld(scene, "_seed", _seed);
        AddChild(scene);
        await Frames(3);
        var rt = Runtime(scene);
        var guard = 0;
        // r132 added the original Dave intro/dials/upsell flow to 3-1..3-5. It freezes the timeline
        // waiting for input (level stays Intro, tick does not advance). Probe-only skip, same pattern
        // as R122ApproxFollowupProbe: when a Step made no progress in the same phase, consume the
        // pending Dave dialogue/upsell locally (declines without persisting) and keep pumping.
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            var beforeTick = rt.TimelineTick;
            var beforePhase = rt.Phase;
            rt.Step();
            if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase && rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle)
                rt.DevSkipDaveToIdle();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            ConfirmThroughScene(scene, picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
            {
                var beforeTick = rt.TimelineTick;
                var beforePhase = rt.Phase;
                rt.Step();
                if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase && rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle)
                    rt.DevSkipDaveToIdle();
            }
        }
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        for (var r = 0; r < 6; r++) FinishMower(rt, r);
        Check(profileName + ": real " + levelId + " reached Battle on the six-row pool board (rows=6, water rows 2/3, six picked cards incl the requested shooters)",
            rt.Phase == LevelPhase.Battle && rt.Layout.Terrain == TerrainKind.Pool && rt.Layout.Rows == 6 &&
            rt.Layout.IsWaterRow(2) && rt.Layout.IsWaterRow(3) && !rt.Layout.IsWaterRow(5) &&
            picks.All(p => Slot(rt, p) >= 0) && rt.Projectiles.Count == 0,
            Describe(rt) + " terrain=" + rt.Layout.Terrain + " rows=" + rt.Layout.Rows + " cards=[" + string.Join(",", rt.BattleCards.Select(c => c.SeedId)) + "]");
        return (scene, rt);
    }

    private async Task<Image> CaptureAsync(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage() ?? throw new InvalidOperationException("no viewport image for " + name);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        if (err != Error.Ok) { _failed++; GD.Print("R134 FAIL capture " + name + " err=" + err); }
        return image;
    }

    // ------------------------------------------------------------------ r134 layer discovery (reflection for baseline compatibility)

    private static LevelProjectileLayer Controller(LevelScene scene) => Fld<LevelProjectileLayer>(scene, "_projectileLayer");

    private static List<LevelProjectileLayer> RowLayers(LevelScene scene) =>
        scene.FindChildren("ProjectileLayerRow_*", "", true, false).OfType<LevelProjectileLayer>()
            .OrderBy(l => l.Name.ToString(), StringComparer.Ordinal).ToList();

    private static int? RowFilterOf(object layer)
    {
        var v = Prop(layer, "RowFilter");
        return v is int row ? row : null;
    }

    private static void SetProjectileVisualsVisible(LevelScene scene, bool on)
    {
        Controller(scene).Visible = on;
        foreach (var p in scene.FindChildren("FirePeaProjectile_*", "", true, false).OfType<CanvasItem>()) p.Visible = on;
    }

    private static void AddStat(string tag, string[] cols, List<string> lines)
    {
        lines.Add(string.Join("\t", cols));
    }

    // ------------------------------------------------------------------ T: topology / old-probe compatibility

    private async Task TopologyAsync()
    {
        L("=== T: per-row projectile layer topology, legacy controller compatibility, tree order ===");
        var (scene, rt) = await BootBattleAsync("r134_t", "3-1", 21, Picks31);
        try
        {
            await Frames(2);
            var entityRoot = Fld<Node2D>(scene, "_entityRoot");
            var entityLayer = Fld<Node2D>(scene, "_entityLayer");
            var controller = Controller(scene);
            var layers = RowLayers(scene);
            Check("T: _projectileLayer is still a LevelProjectileLayer child of EntityRoot at legacy ZIndex 44 (effective 49)", controller.GetParent() == entityRoot && controller.ZIndex == 44 && EffectiveZ(controller) == 49,
                "parent=" + controller.GetParent()?.Name + " z=" + controller.ZIndex + "/eff" + EffectiveZ(controller));
            Check("T: controller is RowLayered=true (non-drawing controller) and exposes exactly six ProjectileLayerRow_0..5 row layers", layers.Count == 6 && Equals(Prop(controller, "RowLayered"), true),
                "count=" + layers.Count + " rowLayered=" + (Prop(controller, "RowLayered")?.ToString() ?? "none(old)") + " names=[" + string.Join(",", layers.Select(l => l.Name)) + "]");
            var roster = Prop(controller, "RowLayers") as IEnumerable;
            var rosterList = roster is null ? new List<object>() : roster.Cast<object>().ToList();
            Check("T: controller.RowLayers roster has six entries identical to the named children", rosterList.Count == 6 && rosterList.OfType<LevelProjectileLayer>().SequenceEqual(layers),
                "roster=" + rosterList.Count);
            var layersGood = layers.Count == 6;
            for (var row = 0; row < 6; row++)
            {
                var layer = row < layers.Count ? layers[row] : null;
                var childZ = RowBandZ.Projectile(row) - ProjectileRowLayerRules.LegacyGlobalZ;
                var expectedEff = 5 + RowBandZ.Projectile(row);
                var ok = layer != null && layer.Name == "ProjectileLayerRow_" + row && layer.GetParent() == controller &&
                         RowFilterOf(layer) == row && layer.ZIndex == childZ && layer.ZAsRelative && EffectiveZ(layer) == expectedEff &&
                         layer.Visible && layer.Position == Vector2.Zero;
                layersGood &= ok;
                Check("T: row" + row + " layer name=ProjectileLayerRow_" + row + ", RowFilter=" + row + ", child Z=" + childZ + " (RowBandZ.Projectile(row)-44), effective=" + expectedEff + " (=5+row*100+50), parent=controller, ZAsRelative, zero position",
                    ok, layer == null ? "missing" : "filter=" + (RowFilterOf(layer)?.ToString() ?? "none(old)") + " z=" + layer.ZIndex + "/eff" + EffectiveZ(layer) + " parent=" + layer.GetParent()?.Name);
            }
            Check("T: effective row table = 55,155,255,355,455,555 = 5+row*100+50 (EntityRoot5); strictly above r131 hit particle band (5+row*100+45) and all actors (<=Dancer arm 14), below next-row first slot RowBandZ.Ice(row+1) and below own particle70/dust75/highest85",
                layersGood && layers.All(l => EffectiveZ(l) == 5 + RowBandZ.Projectile(RowFilterOf(l) ?? -1)) &&
                layers.All(l => l.ZIndex == RowBandZ.Projectile(RowFilterOf(l) ?? 0) - ProjectileRowLayerRules.LegacyGlobalZ) &&
                Enumerable.Range(0, 6).All(row => 5 + RowBandZ.Projectile(row) > 5 + RowBandZ.HitParticle(row) && 5 + RowBandZ.Projectile(row) > 5 + RowBandZ.DancerArm(row) && 5 + RowBandZ.Projectile(row) < 5 + RowBandZ.Ice(row + 1) && 5 + RowBandZ.Projectile(row) < 5 + RowBandZ.Particle(row)),
                "childZ=[" + string.Join(",", layers.Select(l => l.ZIndex)) + "] eff=[" + string.Join(",", layers.Select(EffectiveZ)) + "]");
            Check("T: Source/Visuals are shared by reference with the controller (forwarded to row children), so old probe Source swaps affect every row",
                layers.Count == 6 && layers.All(l => ReferenceEquals(l.Source, controller.Source) && ReferenceEquals(l.Visuals, controller.Visuals) && controller.Source != null && controller.Visuals != null),
                "sourceRef=" + (layers.Count > 0 && ReferenceEquals(layers[0].Source, controller.Source)) + " visualsRef=" + (layers.Count > 0 && ReferenceEquals(layers[0].Visuals, controller.Visuals)));
            Check("T: R17 seam after RowBandZ: board590 < Top=CursorPreview591 < Fog593 < AboveFog594 < Hud/TopUi595; row5 layer eff555 below all",
                LevelLayerZ.HighestBoardZ == 590 && LevelLayerZ.TopParticle == 591 && LevelLayerZ.CursorPreview == LevelLayerZ.TopParticle &&
                LevelLayerZ.Fog == 593 && LevelLayerZ.AboveFog == 594 && LevelLayerZ.Hud == 595 && LevelLayerZ.TopUi == 595 && LevelLayerZ.EntityRoot == 5 &&
                layers.Count == 6 && EffectiveZ(layers[5]) == 5 + RowBandZ.Projectile(5) && EffectiveZ(layers[5]) < LevelLayerZ.HighestBoardZ && EffectiveZ(layers[5]) < LevelLayerZ.CursorPreview && EffectiveZ(layers[5]) < LevelLayerZ.Hud,
                "effRows=[" + string.Join(",", layers.Select(EffectiveZ)) + "]");
            var hitLayers = scene.FindChildren("ProjectileParticlesRow_*", "", true, false).OfType<CanvasItem>().OrderBy(l => l.Name.ToString(), StringComparer.Ordinal).ToList();
            Check("T: r131 hit layers still exist (6) under EntityLayer at effective 5+row*100+45=50,150,..,550; strictly BELOW the same-row projectile layer 55,155,..,555 (RowBandZ hit45 < projectile50); EntityLayer comes BEFORE the ProjectileLayer controller in EntityRoot",
                hitLayers.Count == 6 && hitLayers.All(h => h.GetParent() == entityLayer) &&
                hitLayers.Select((h, i) => EffectiveZ(h) == 5 + RowBandZ.HitParticle(i)).All(x => x) &&
                hitLayers.Zip(layers, (h, l) => EffectiveZ(h) < EffectiveZ(l)).All(x => x) &&
                entityLayer.GetParent() == entityRoot && controller.GetParent() == entityRoot && entityLayer.GetIndex() < controller.GetIndex(),
                "entityLayerIdx=" + entityLayer.GetIndex() + " controllerIdx=" + controller.GetIndex() + " hitEff=[" + string.Join(",", hitLayers.Select(EffectiveZ)) + "]");
            var mowerLayer = Fld<Node2D>(scene, "_mowerLayer");
            var mowers = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes");
            Check("T: mower band after RowBandZ: _mowerLayer is a root sibling added after EntityRoot; every Mower{row} Z=RowBandZ.Mower(row)=row*100+60 has effective 5+RowBandZ.Mower(row)=65,165,..,565, strictly ABOVE that row's projectile layer (5+row*100+50) and below particle70/dust75/highest85",
                mowerLayer.GetParent() == scene && entityRoot.GetParent() == scene && entityRoot.GetIndex() < mowerLayer.GetIndex() && mowers.Count == 6 && layers.Count == 6 &&
                mowers.All(kv => kv.Value.ZIndex == RowBandZ.Mower(kv.Key) && kv.Value.GetParent() == mowerLayer && EffectiveZ(kv.Value) == 5 + RowBandZ.Mower(kv.Key) && EffectiveZ(kv.Value) > EffectiveZ(layers[kv.Key])),
                "entityRootIdx=" + entityRoot.GetIndex() + " mowerLayerIdx=" + mowerLayer.GetIndex() + " mowerEff=[" + string.Join(",", mowers.OrderBy(k => k.Key).Select(k => EffectiveZ(k.Value))) + "]");
            Check("T: R15 TOP layers ProjectileTrail/PlantingParticles use TopParticleLocal586 under EntityRoot (effective591), above HighestBoardZ590 and below HUD592; projectile shadow controller z-3",
                Fld<CanvasItem>(scene, "_projectileTrailLayer").ZIndex == LevelLayerZ.TopParticleLocal && Fld<CanvasItem>(scene, "_projectileTrailLayer").GetParent() == entityRoot &&
                EffectiveZ(Fld<CanvasItem>(scene, "_projectileTrailLayer")) == LevelLayerZ.TopParticle &&
                Fld<ProjectileParticleLayer>(scene, "_plantingParticleLayer").ZIndex == LevelLayerZ.TopParticleLocal && RowFilterOf(Fld<ProjectileParticleLayer>(scene, "_plantingParticleLayer")) == null &&
                EffectiveZ(Fld<CanvasItem>(scene, "_plantingParticleLayer")) == LevelLayerZ.TopParticle,
                "trail=" + Fld<CanvasItem>(scene, "_projectileTrailLayer").ZIndex + " planting=" + Fld<ProjectileParticleLayer>(scene, "_plantingParticleLayer").ZIndex);
            var legacyStandalone = new LevelProjectileLayer { ZIndex = 44 };
            Check("T: standalone new LevelProjectileLayer (legacy path used by Intro10Scene / r60 probes) stays RowLayered=false with no row children and RowFilter=null",
                Equals(Prop(legacyStandalone, "RowLayered"), false) && RowFilterOf(legacyStandalone) == null &&
                (Prop(legacyStandalone, "RowLayers") as IEnumerable)?.Cast<object>().Count() == 0,
                "rowLayered=" + Prop(legacyStandalone, "RowLayered") + " filter=" + RowFilterOf(legacyStandalone)?.ToString());
            legacyStandalone.Free();

            // functional: one manual row5 PEA -> only row5 child drawn; controller.LastDrawnCount aggregates; old probe API works.
            var beforeDrawn = controller.LastDrawnCount;
            rt.SpawnProjectile(new ActorProjectileRequest(0, "PEA", 500f, BoardGeometry.GridToPixelY(0, 5, rt.Layout.Terrain) + 40f, 5, 3.33f, 20));
            await Frames(3);
            var drawnOk = layers.Count == 6 && controller.LastDrawnCount == 1 && layers[5].LastDrawnCount == 1 && layers.Take(5).All(l => l.LastDrawnCount == 0);
            Check("T: a live row5 PEA is drawn ONLY by ProjectileLayerRow_5 (LastDrawnCount row5=1, row0..4=0) and controller.LastDrawnCount aggregates to 1 (ScaredySporeR61Probe reads it)",
                drawnOk && beforeDrawn == 0,
                "controller=" + controller.LastDrawnCount + " rows=[" + string.Join(",", layers.Select(l => l.LastDrawnCount)) + "]");
            Controller(scene).Visible = false;
            await Frames(2);
            var hiddenCount = controller.LastDrawnCount;
            Controller(scene).Visible = true;
            await Frames(2);
            Check("T: old-probe Visible=false/true round-trip on the controller: hidden layer is not redrawn (cached count like the legacy single layer) and after Visible=true the aggregated draw count is 1 again; pixel hiding is proven by every cover capture below (c1_noProjectile)",
                hiddenCount == 1 && controller.LastDrawnCount == 1 && controller.Visible, "hiddenCached=" + hiddenCount + " restored=" + controller.LastDrawnCount);
            var sourceBefore = controller.Source!;
            var only = rt.Projectiles.Where(p => p.Row == 5).ToList();
            controller.Source = () => only;
            await Frames(3);
            var overrideCount = controller.LastDrawnCount;
            Check("T: old-probe Source override on the controller forwards to the row children (only list keeps row5 drawn=1); restoring Source keeps drawing=1",
                overrideCount == 1 && layers.Count == 6 && layers[5].LastDrawnCount == 1 && layers.Take(5).All(l => l.LastDrawnCount == 0), "overrideDrawn=" + overrideCount + " rows=[" + string.Join(",", layers.Select(l => l.LastDrawnCount)) + "]");
            controller.Source = sourceBefore;
            await Frames(2);
            var restored = controller.LastDrawnCount;
            Check("T: restoring controller.Source restores the runtime source (drawn=1)", restored == 1, "restored=" + restored);
            L("ZTABLE134 row=0..5 childZ=[" + string.Join(",", layers.Select(l => l.ZIndex)) + "] controllerZ=" + controller.ZIndex + " entityRootZ=" + LevelLayerZ.EntityRoot + " eff=[" + string.Join(",", layers.Select(EffectiveZ)) + "] plantEff=[" + string.Join(",", Enumerable.Range(0, 6).Select(r => 5 + RowBandZ.Plant(r))) + "] zombieEff=[" + string.Join(",", Enumerable.Range(0, 6).Select(r => 5 + RowBandZ.ZombieBody(r))) + "] hitEff=[" + string.Join(",", Enumerable.Range(0, 6).Select(r => 5 + RowBandZ.HitParticle(r))) + "] nextRowFirstEff=[" + string.Join(",", Enumerable.Range(0, 6).Select(r => 5 + RowBandZ.Ice(r + 1))) + "] mowerEff=[" + string.Join(",", Enumerable.Range(0, 6).Select(r => 5 + RowBandZ.Mower(r))) + "] highestBoardZ=" + LevelLayerZ.HighestBoardZ + " mowerRootLater=" + (entityRoot.GetIndex() < mowerLayer.GetIndex()));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ cover / lane pixel classes (defined in .More.cs)
}
