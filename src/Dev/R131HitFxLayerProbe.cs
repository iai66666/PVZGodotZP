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
/// r131 real-window probe (non-headless). Drives the real res://src/Scenes/LevelScene.tscn in
/// 3-1 (six-row pool), with Engine.TimeScale=0 and explicit runtime.Step() ticks only.
///   T  topology: six ProjectileParticlesRow_{0..5} layers under EntityLayer with RowFilter=row,
///      ZIndex=row*10+2 (effective 7..57), inserted before every actor; legacy global
///      ProjectileParticles node is gone from LevelScene; planting/trail/projectile/HUD layers
///      unchanged; legacy ProjectileParticleLayerInstaller.Install still yields the single
///      all-rows layer at Z=45; mowers stay above by later root sibling order at equal z.
///   R0..R4  real row hit with manual PEA (x=297) on a frozen Z_01 at x=255 in row r while a
///      second frozen Z_01 stands in row r+1 at the same x. Five same-tick captures give the
///      masks: target zombie paints, next-row zombie paints, particle footprint. On
///      target-exclusive overlap pixels the particle must be visible (after fix) or hidden
///      (before fix); on next-row overlap pixels the particle must stay hidden.
///   R5  row5 (bottom land lane of the six-row pool): natural Peashooter PEA, natural Snow Pea
///      SNOW_PEA (both planted at (2,5) and fired by real UpdateShooting), manual PUFF and
///      SCAREDY_PUFF spores (PuffSplat bits) and manual FIRE_PEA (FireballImpact reanim,
///      projectiles.json SplatKind None -> no particle item at all). Same pixel oracle.
/// The probe compiles against the unfixed baseline too: it only uses node names and reflection
/// for r131-only properties (RowFilter), so the same run on baseline_project is the BEFORE data.
/// </summary>
public partial class R131HitFxLayerProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r131-probe";
    private string _tag = "r131";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private readonly List<string> _statLines = new();

    private static readonly string[] Picks = { "PEASHOOTER", "SNOW_PEA", "LILY_PAD", "SUNFLOWER", "WALL_NUT", "POTATO_MINE" };
    private static readonly int[] Rows = { 0, 1, 2, 3, 4, 5 };

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R131 PASS " : "R131 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R131 LOG " + s);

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
            await TopologyAndLegacyAsync();
            GC.Collect();
            for (var row = 0; row < 5; row++)
            {
                await RowLaneAsync(row);
                GC.Collect();
            }
            await Row5NaturalAsync("PEASHOOTER", "PEA");
            GC.Collect();
            await Row5NaturalAsync("SNOW_PEA", "SNOW_PEA");
            GC.Collect();
            await Row5ManualAsync("PUFF", 255f, 297f, true, "PuffShroomPuff2.png");
            GC.Collect();
            await Row5ManualAsync("SCAREDY_PUFF", 255f, 297f, true, "PuffShroomPuff2.png");
            GC.Collect();
            await Row5FireAsync();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.Print("R131 EXCEPTION " + ex);
        }
        try
        {
            File.WriteAllText(Path.Combine(_outDir, _tag + "_pixel_stats.tsv"),
                "tag\tname\tw\th\tch\ttargetPixels\tnextPixels\tfootprint\ttargetOverlap\ttargetVisible\ttargetHidden\ttargetExclusiveOverlap\ttargetExclusiveVisible\ttargetExclusiveHidden\tmeanDeltaExclusive\tnextOverlap\tnextVisible\tnextHidden\tnextOpaqueOverlap\tnextOpaqueVisible\tnextOpaqueHidden\tnextPartialOverlap\tnextPartialVisible\tnextPartialHidden\tfreeFootprint\tfreeVisible\ttargetExclusiveSigOverlap\ttargetExclusiveSigVisible\ttargetExclusiveSigHidden\tnextOpaqueReclassifiedByCoverage\n" +
                string.Join("\n", _statLines) + "\n");
        }
        catch (Exception ex) { L("stat write failed " + ex.Message); }
        GD.Print("R131 SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed + " seed=" + _seed + " resolution=" + DisplayServer.WindowGetSize());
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

    private static (long Handle, ActorInstance? State) ActorAtCell(LevelRuntime rt, int col, int row, bool basePlant)
    {
        var x = BoardGeometry.GridToPixelX(col);
        foreach (var s in Snap(rt))
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f && s.IsBasePlant == basePlant)
                return (s.Handle, StateOf(rt, s.Handle));
        return (0, null);
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootBattleAsync(string profileName)
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(21).Definition;
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, 21, def.SeedBank.Chooser!.Pool));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")!;
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", "3-1");
        SetFld(scene, "_seed", _seed);
        AddChild(scene);
        await Frames(3);
        var rt = Runtime(scene);
        var guard = 0;
        // r134 test-harness compatibility: r132 added the original Dave intro/dialogue/upsell flow to
        // 3-1..3-5, which freezes the timeline in Intro waiting for input (this probe never advanced it
        // and got stuck at tick 100000). Probe-only skip: when a Step made no progress in the same
        // phase, consume the pending Dave dialogue/upsell locally (declines without persisting) and
        // keep pumping - same pattern as R122ApproxFollowupProbe. No r131 product assertion changes.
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
            ConfirmThroughScene(scene, Picks);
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
        Check(profileName + ": real 3-1 LevelScene reached Battle on the six-row pool board (rows=6, water rows 2/3, cards PEA/SNOW_PEA/LILY_PAD available)",
            rt.Phase == LevelPhase.Battle && rt.Layout.Terrain == TerrainKind.Pool && rt.Layout.Rows == 6 &&
            rt.Layout.IsWaterRow(2) && rt.Layout.IsWaterRow(3) && !rt.Layout.IsWaterRow(5) &&
            Slot(rt, "PEASHOOTER") >= 0 && Slot(rt, "SNOW_PEA") >= 0 && Slot(rt, "LILY_PAD") >= 0 && rt.Projectiles.Count == 0,
            Describe(rt) + " terrain=" + rt.Layout.Terrain + " rows=" + rt.Layout.Rows);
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
        if (err != Error.Ok) { _failed++; GD.Print("R131 FAIL capture " + name + " err=" + err); }
        return image;
    }

    // ------------------------------------------------------------------ r131 layer discovery (reflection for baseline compatibility)

    private static List<CanvasItem> RowLayers(LevelScene scene) =>
        scene.FindChildren("ProjectileParticlesRow_*", "", true, false).OfType<CanvasItem>()
            .OrderBy(l => l.Name.ToString(), StringComparer.Ordinal).ToList();

    private static List<CanvasItem> ParticleLayersToHide(LevelScene scene)
    {
        var rows = RowLayers(scene);
        if (rows.Count > 0) return rows;
        // Before r131 the same particles were drawn by the single global layer.
        var legacy = Fld<Node2D>(scene, "_entityRoot").GetNodeOrNull<CanvasItem>("ProjectileParticles");
        return legacy != null ? new List<CanvasItem> { legacy } : new List<CanvasItem>();
    }

    private static int? FilterOf(object layer)
    {
        var p = layer.GetType().GetProperty("RowFilter", Flags);
        return p?.GetValue(layer) is int row ? row : null;
    }

    private static void SetVisible(IEnumerable<CanvasItem> items, bool visible)
    {
        foreach (var item in items) item.Visible = visible;
    }

    private static string StatFields(HitStats s) =>
        "w=" + s.Width + " h=" + s.Height + " ch=" + s.Channels + " targetPixels=" + s.TargetPixels + " nextPixels=" + s.NextPixels +
        " footprint=" + s.Footprint + " targetOverlap=" + s.TargetOverlap + " targetVisible=" + s.TargetVisible + " targetHidden=" + s.TargetHidden +
        " targetExclusiveOverlap=" + s.TargetExclusiveOverlap + " targetExclusiveVisible=" + s.TargetExclusiveVisible +
        " targetExclusiveHidden=" + s.TargetExclusiveHidden + " meanDeltaExclusive=" + s.MeanDeltaExclusive.ToString("0.###", CultureInfo.InvariantCulture) +
        " nextOverlap=" + s.NextOverlap + " nextVisible=" + s.NextVisible + " nextHidden=" + s.NextHidden +
        " nextOpaqueOverlap=" + s.NextOpaqueOverlap + " nextOpaqueVisible=" + s.NextOpaqueVisible + " nextOpaqueHidden=" + s.NextOpaqueHidden +
        " nextPartialOverlap=" + s.NextPartialOverlap + " nextPartialVisible=" + s.NextPartialVisible + " nextPartialHidden=" + s.NextPartialHidden +
        " freeFootprint=" + s.FreeFootprint + " freeVisible=" + s.FreeVisible +
        " targetExclusiveSigOverlap=" + s.TargetExclusiveSigOverlap + " targetExclusiveSigVisible=" + s.TargetExclusiveSigVisible +
        " targetExclusiveSigHidden=" + s.TargetExclusiveSigHidden + " nextOpaqueReclassifiedByCoverage=" + s.NextOpaqueReclassifiedByCoverage;

    private void AddStat(string name, HitStats s)
    {
        L("PIXELS " + name + " " + StatFields(s));
        _statLines.Add(string.Join("\t", new[]
        {
            _tag, name, s.Width.ToString(), s.Height.ToString(), s.Channels.ToString(),
            s.TargetPixels.ToString(), s.NextPixels.ToString(), s.Footprint.ToString(),
            s.TargetOverlap.ToString(), s.TargetVisible.ToString(), s.TargetHidden.ToString(),
            s.TargetExclusiveOverlap.ToString(), s.TargetExclusiveVisible.ToString(), s.TargetExclusiveHidden.ToString(),
            s.MeanDeltaExclusive.ToString("0.####", CultureInfo.InvariantCulture),
            s.NextOverlap.ToString(), s.NextVisible.ToString(), s.NextHidden.ToString(),
            s.NextOpaqueOverlap.ToString(), s.NextOpaqueVisible.ToString(), s.NextOpaqueHidden.ToString(),
            s.NextPartialOverlap.ToString(), s.NextPartialVisible.ToString(), s.NextPartialHidden.ToString(),
            s.FreeFootprint.ToString(), s.FreeVisible.ToString(),
            s.TargetExclusiveSigOverlap.ToString(), s.TargetExclusiveSigVisible.ToString(), s.TargetExclusiveSigHidden.ToString(),
            s.NextOpaqueReclassifiedByCoverage.ToString(),
        }));
    }

    // ------------------------------------------------------------------ T: topology / legacy API / tie order

    private async Task TopologyAndLegacyAsync()
    {
        L("=== T: topology, legacy API, mower + same-z tree order ===");
        var (scene, rt) = await BootBattleAsync("r131_t");
        try
        {
            await Frames(2);
            var entityRoot = Fld<Node2D>(scene, "_entityRoot");
            var entityLayer = Fld<Node2D>(scene, "_entityLayer");
            var layers = RowLayers(scene);
            Check("T: six ProjectileParticlesRow_{0..5} layers exist in the real 3-1 LevelScene", layers.Count == 6,
                "count=" + layers.Count + " names=[" + string.Join(",", layers.Select(l => l.Name)) + "]");
            var layersGood = layers.Count == 6;
            for (var row = 0; row < 6; row++)
            {
                var layer = row < layers.Count ? layers[row] : null;
                var ok = layer is ProjectileParticleLayer ppl && layer.Name == "ProjectileParticlesRow_" + row &&
                         FilterOf(layer) == row && ppl.ZIndex == RowBandZ.HitParticle(row) && layer.GetParent() == entityLayer &&
                         EffectiveZ(layer) == 5 + RowBandZ.HitParticle(row) && ppl.Source != null && ppl.TextureResolver != null &&
                         ppl.Position == Vector2.Zero && layer.Visible;
                layersGood &= ok;
                Check("T: row" + row + " layer = name ProjectileParticlesRow_" + row + ", RowFilter=" + row + ", ZIndex=" + RowBandZ.HitParticle(row) +
                      ", eff=" + (5 + RowBandZ.HitParticle(row)) + ", parent EntityLayer, zero position, Source+TextureResolver set", ok,
                    layer == null ? "missing" : "name=" + layer.Name + " filter=" + (FilterOf(layer)?.ToString() ?? "none(old)") + " z=" + layer.ZIndex + "/eff" + EffectiveZ(layer) + " parent=" + layer.GetParent()?.Name);
            }
            var allLayers = layers.Count == 6 ? layers : new List<CanvasItem>();
            var zTableOk = allLayers.Count == 6;
            foreach (var layer in allLayers)
            {
                var row = layer.ZIndex / RowBandZ.Stride;
                zTableOk &= layer.ZIndex == RowBandZ.HitParticle(row) && layer.ZIndex > RowBandZ.DancerArm(row) &&
                            layer.ZIndex > RowBandZ.ZombieBody(row) && layer.ZIndex > RowBandZ.Plant(row) &&
                            layer.ZIndex < RowBandZ.Projectile(row) && layer.ZIndex < RowBandZ.Mower(row) &&
                            layer.ZIndex < RowBandZ.Particle(row) && layer.ZIndex < RowBandZ.Dust(row) &&
                            layer.ZIndex < RowBandZ.NextRowFirstBoardSlot(row) &&
                            EffectiveZ(layer) < LevelLayerZ.CursorPreview && EffectiveZ(layer) < LevelLayerZ.Hud &&
                            EffectiveZ(layer) < LevelLayerZ.HighestBoardZ + 1;
            }
            Check("T: R14 expanded Z table row0..5 hit rel45,145,.. / eff50,150,..: above own plant/ordinary/Dancer arm, below hit<projectile50<mower60<particle70<dust75<health, next-row ice, preview/HUD",
                zTableOk, "rel=[" + string.Join(",", allLayers.Select(l => l.ZIndex)) + "] eff=[" + string.Join(",", allLayers.Select(EffectiveZ)) + "]");
            Check("T: R17 seam constants (HighestBoardZ=590 TopParticle=CursorPreview=591 Fog=593 AboveFog=594 Hud/TopUi=595 EntityRoot=5 RowStride=100, HitSlot45)",
                LevelLayerZ.HighestBoardZ == 590 && LevelLayerZ.TopParticle == 591 && LevelLayerZ.CursorPreview == LevelLayerZ.TopParticle &&
                LevelLayerZ.Fog == 593 && LevelLayerZ.AboveFog == 594 && LevelLayerZ.Hud == 595 && LevelLayerZ.TopUi == 595 &&
                LevelLayerZ.EntityRoot == 5 && LevelLayerZ.RowStride == 100 && RowBandZ.HitParticleSlot == 45,
                "highest=" + LevelLayerZ.HighestBoardZ + " preview=" + LevelLayerZ.CursorPreview + " hud=" + LevelLayerZ.Hud);

            Check("T: legacy global EntityRoot/ProjectileParticles layer is no longer installed (row layers are the only hit-particle draw path)",
                entityRoot.GetNodeOrNull<CanvasItem>("ProjectileParticles") == null,
                "legacyNode=" + (entityRoot.GetNodeOrNull<CanvasItem>("ProjectileParticles") == null ? "absent" : "PRESENT"));
            var planting = Fld<ProjectileParticleLayer>(scene, "_plantingParticleLayer");
            var trail = Fld<CanvasItem>(scene, "_projectileTrailLayer");
            var projLayer = Fld<CanvasItem>(scene, "_projectileLayer");
            var hud = Fld<CanvasItem>(scene, "_hudLayer");
            var preview = Fld<CanvasItem>(scene, "_plantPreviewLayer");
            Check("T: R15 TOP planting/trail layers are TopParticleLocal586 under EntityRoot (effective591), RowFilter=null; controller Z44 kept; HUD592/preview591",
                planting.ZIndex == LevelLayerZ.TopParticleLocal && planting.GetParent() == entityRoot && FilterOf(planting) == null && planting.Source != null &&
                trail.ZIndex == LevelLayerZ.TopParticleLocal && EffectiveZ(planting) == LevelLayerZ.TopParticle && EffectiveZ(trail) == LevelLayerZ.TopParticle &&
                projLayer.ZIndex == 44 && EffectiveZ(projLayer) == 49 && hud.ZIndex == LevelLayerZ.Hud && preview.ZIndex == LevelLayerZ.CursorPreview,
                "planting=z" + planting.ZIndex + "/filter=" + (FilterOf(planting)?.ToString() ?? "null") + " trail=" + trail.ZIndex + " proj=" + projLayer.ZIndex +
                " hud=" + hud.ZIndex + " preview=" + preview.ZIndex);

            // mower / same-z tie: the mower layer is a root sibling added after EntityRoot; its
            // ReanimPlayers have the same effective z as the row hit layer -> later in tree order.
            var mowerLayer = Fld<Node2D>(scene, "_mowerLayer");
            Check("T: _mowerLayer is a root sibling added AFTER EntityRoot (root index greater => same effective z draws later/above)",
                mowerLayer.GetParent() == scene && entityRoot.GetParent() == scene && entityRoot.GetIndex() < mowerLayer.GetIndex() && mowerLayer.ZIndex == 5,
                "root=" + scene.GetType().Name + " entityRootIdx=" + entityRoot.GetIndex() + " mowerLayerIdx=" + mowerLayer.GetIndex() + " mowerLayerZ=" + mowerLayer.ZIndex);
            var mowers = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes");
            var mowerOk = mowers.Count == 6 && allLayers.Count == 6;
            if (allLayers.Count == 6)
            {
                foreach (var kv in mowers)
                    mowerOk &= kv.Value.ZIndex == RowBandZ.Mower(kv.Key) && kv.Value.GetParent() == mowerLayer &&
                               EffectiveZ(kv.Value) == 5 + RowBandZ.Mower(kv.Key) && EffectiveZ(kv.Value) > EffectiveZ(allLayers[kv.Key]);
            }
            Check("T: every Mower{row} ReanimPlayer has expanded ZIndex=row*100+60 (relative), parent _mowerLayer, strictly above that row's hit layer45 and below particle70",
                mowerOk, "mowerZ=[" + string.Join(",", mowers.OrderBy(k => k.Key).Select(k => k.Value.ZIndex + "/eff" + EffectiveZ(k.Value))) + "]");

            // Actors are children of EntityLayer. The row layers were inserted in EnsureLayers,
            // before RebuildActorsAndRuntime; every actor (and every later +2 zombie sublayer
            // sibling such as ArmorDropParticle_*/limb particles appended to EntityLayer) therefore
            // comes after the row layer in tree order at equal z and paints above it.
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 400f, 5);
            var planted = Plant(rt, "PEASHOOTER", 2, 5);
            await Frames(2);
            var actorChildren = entityLayer.GetChildren().OfType<Actor>().ToList();
            var minActorIdx = actorChildren.Count == 0 ? int.MaxValue : actorChildren.Min(a => a.GetIndex());
            var firstRowLayerIdx = allLayers.Count == 0 ? -1 : allLayers.Min(l => l.GetIndex());
            Check("T: EntityLayer children: all six hit layers precede every Actor (index min " + firstRowLayerIdx + " < first actor " + minActorIdx + "), so equal-z later siblings (armor-drop / limb particles / zamboni smoke appended after) still draw above the hit layer",
                actorChildren.Count >= 2 && allLayers.Count == 6 && allLayers.All(l => l.GetIndex() < minActorIdx) && firstRowLayerIdx < minActorIdx &&
                allLayers.All(l => l.GetParent() == entityLayer),
                "actors=" + actorChildren.Count + " minActorIdx=" + minActorIdx + " layerIdx=[" + string.Join(",", allLayers.Select(l => l.GetIndex())) + "]");
            Check("T: the frozen row5 Z_01 and Peashooter actors themselves are at expanded zombie body slot10 / plant slot0 (510/500)",
                zH != 0 && planted && ActorNode(scene, zH)?.ZIndex == RowBandZ.ZombieBody(5) && actorChildren.Any(a => a.ZIndex == RowBandZ.Plant(5)),
                "zombieZ=" + ActorNode(scene, zH)?.ZIndex + " actorZs=[" + string.Join(",", actorChildren.Select(a => a.ZIndex)) + "]");

            // Legacy API: the one-call single all-rows layer (used by external/legacy callers) still exists unchanged.
            var scratch = new Node2D();
            var legacy = ProjectileParticleLayerInstaller.Install(scratch, _ => null, () => Array.Empty<ProjectileParticleSprite>());
            var legacyOk = legacy.Name == "ProjectileParticles" && legacy.ZIndex == 45 && legacy.GetParent() == scratch && FilterOf(legacy) == null && legacy.Source != null;
            Check("T: legacy API kept - ProjectileParticleLayerInstaller.Install(...) still returns single all-rows 'ProjectileParticles' layer at Z=45 with RowFilter=null", legacyOk,
                "name=" + legacy.Name + " z=" + legacy.ZIndex + " filter=" + (FilterOf(legacy)?.ToString() ?? "null"));
            Check("T: legacy constant ParticleRenderOrder == 45 unchanged (LevelScene no longer installs it for hit particles)", ProjectileParticleLayerInstaller.ParticleRenderOrder == 45);
            scratch.Free();

            for (var row = 0; row < 6; row++)
                L("ZTABLE row=" + row + " plantEff=" + (5 + RowBandZ.Plant(row)) + " zombieEff=" + (5 + RowBandZ.ZombieBody(row)) + " hitLayerRel=" + RowBandZ.HitParticle(row) + " hitLayerEff=" + (5 + RowBandZ.HitParticle(row)) +
                  " nextRowFirstRel=" + RowBandZ.NextRowFirstBoardSlot(row) + " nextRowFirstEff=" + (5 + RowBandZ.Ice(row + 1)) + " mowerEff=" + (mowers.TryGetValue(row, out var m) ? EffectiveZ(m) : -1) +
                  " mowerRootLater=" + (entityRoot.GetIndex() < mowerLayer.GetIndex()));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ pixel classification

    private sealed class HitStats
    {
        public int Width, Height, Channels;
        public int TargetPixels, NextPixels, Footprint;
        public int TargetOverlap, TargetVisible, TargetHidden;
        public int TargetExclusiveOverlap, TargetExclusiveVisible, TargetExclusiveHidden;
        // r141 Round18: same-row AboveOwnZombie only counts pixels whose particle footprint over the
        // background is significant (MaxDiff(particleOnly,bg) > 2).  A 1-2 level footprint (AA rim) can
        // round to a <=1 change after the zombie is composited and says nothing about draw order; the
        // unscaled 4:3 ratio hid that, the 1.2x window scaling exposed it (49/67=73% < 80%).
        public int TargetExclusiveSigOverlap, TargetExclusiveSigVisible, TargetExclusiveSigHidden;
        public double MeanDeltaExclusive;
        public int NextOverlap, NextVisible, NextHidden;
        // next-row overlap split by whether the next-row zombie FULLY covers what is underneath.
        // r141 Round18: noParticle == nextZombieOnly alone is not proof of full opacity (a 97%-alpha
        // anti-aliased silhouette pixel can satisfy it while leaking 3-4 levels to a bright particle).
        // nextOpaque now ALSO requires nextPlusParticle == nextOnly (next-row zombie over the
        // particle-only background equals it over the plain background).  Pixels that fail that
        // coverage probe are reclassified as nextPartial (see NextOpaqueReclassifiedByCoverage).
        public int NextOpaqueOverlap, NextOpaqueVisible, NextOpaqueHidden;
        public int NextOpaqueReclassifiedByCoverage;
        public int NextPartialOverlap, NextPartialVisible, NextPartialHidden;
        public int FreeFootprint, FreeVisible;
    }

    private static int MaxDiff(byte[] a, byte[] b, int i, int ch)
    {
        var d = 0;
        for (var c = 0; c < ch; c++) d = Math.Max(d, Math.Abs(a[i + c] - b[i + c]));
        return d;
    }

    private static bool AnyDiff(byte[] a, byte[] b, int i, int ch)
    {
        for (var c = 0; c < ch; c++) if (a[i + c] != b[i + c]) return true;
        return false;
    }

    private static double Lum(byte[] d, int i) => 0.299 * d[i] + 0.587 * d[i + 1] + 0.114 * d[i + 2];

    /// <summary>
    /// both          : everything visible (zombie(s) + hit particle layer(s) + plant/bg/HUD)
    /// noParticle    : same frame, ONLY the hit-particle layers hidden (baseline: legacy ProjectileParticles)
    /// targetOnly    : noParticle + next-row zombie hidden (row5: identical to noParticle; no next row)
    /// bg            : target zombie hidden as well (no zombies, no particle layers)
    /// particleOnly  : bg + hit-particle layers visible again (footprint over plain background)
    /// nextOnly      : bg + next-row zombie visible only (target zombie hidden, no particle layers)
    ///
    /// targetPaints  = targetOnly != bg               (pixels the target zombie paints)
    /// nextPaints    = noParticle != targetOnly        (pixels the next-row zombie paints on top of no-particle scene)
    /// footprint     = particleOnly != bg              (pixels the hit particles change over the same background)
    /// On target-exclusive overlap pixels (targetPaints & footprint & !nextPaints) we compare both vs noParticle:
    ///   diff &gt; 1 => the particle is VISIBLE ON TOP of the same-row zombie; diff &lt;= 1 => the zombie hides it.
    /// On next-row overlap pixels (nextPaints & footprint) the same diff should stay &lt;= 1: next-row zombie covers it.
    /// A sprite silhouette has anti-aliased / partially transparent edge pixels where anything drawn BELOW
    /// still contributes partially. To separate that from a real wrong-order bug the next-row overlap is
    /// split by COVERAGE: fully-covering next-row pixels are those where noParticle == nextOnly, i.e.
    /// the pixel is identical whether or not the target zombie (and the particle below) exists. On those
    /// "nextOpaque" pixels a correctly-below particle must change nothing (nextOpaqueVisible == 0); if the
    /// layer were raised above the next row the same pixels would flip to visible (probe NEGATIVE CONTROL).
    /// The remaining "nextPartial" pixels are the translucent silhouette rim; partial see-through there is
    /// blending, not the particle covering the zombie, and is reported separately.
    /// </summary>
    private static HitStats Classify(Image both, Image noParticle, Image targetOnly, Image bg, Image particleOnly, Image nextOnly, Image? nextPlusParticle = null)
    {
        var db = both.GetData(); var dn = noParticle.GetData(); var dt = targetOnly.GetData(); var dg = bg.GetData(); var dp = particleOnly.GetData(); var dno = nextOnly.GetData();
        // r141 Round18 coverage probe: next-row zombie over the particle-only background, target hidden.
        byte[]? dnp = null;
        if (nextPlusParticle != null) { var p = nextPlusParticle.GetData(); if (p.Length == dg.Length) dnp = p; }
        var w = bg.GetWidth(); var h = bg.GetHeight();
        var ch = db.Length / (w * h);
        var st = new HitStats { Width = w, Height = h, Channels = ch };
        if (ch <= 0 || db.Length != dg.Length || dn.Length != dg.Length || dt.Length != dg.Length || dp.Length != dg.Length || dno.Length != dg.Length) return st;
        double sumDelta = 0;
        for (var i = 0; i + ch <= dg.Length; i += ch)
        {
            var targetPaints = AnyDiff(dt, dg, i, ch);
            var nextPaints = AnyDiff(dn, dt, i, ch);
            var footprint = AnyDiff(dp, dg, i, ch);
            if (targetPaints) st.TargetPixels++;
            if (nextPaints) st.NextPixels++;
            if (footprint) st.Footprint++;
            if (targetPaints && footprint)
            {
                st.TargetOverlap++;
                if (MaxDiff(db, dn, i, ch) > 1) st.TargetVisible++; else st.TargetHidden++;
            }
            if (targetPaints && footprint && !nextPaints)
            {
                st.TargetExclusiveOverlap++;
                if (MaxDiff(db, dn, i, ch) > 1)
                {
                    st.TargetExclusiveVisible++;
                    sumDelta += Lum(db, i) - Lum(dn, i);
                }
                else st.TargetExclusiveHidden++;
                // r141 Round18: only a particle footprint that is visible on its own (same >2 tolerance the
                // next-row oracle uses) can prove same-row order.  Tiny 1-2 level AA footprints may round
                // away once the zombie is composited and made the wide 80% ratio fail by construction.
                if (MaxDiff(dp, dg, i, ch) > 2)
                {
                    st.TargetExclusiveSigOverlap++;
                    if (MaxDiff(db, dn, i, ch) > 1) st.TargetExclusiveSigVisible++; else st.TargetExclusiveSigHidden++;
                }
            }
            if (nextPaints && footprint)
            {
                st.NextOverlap++;
                // Next-row tolerance is 2 levels (not 1): on a pixel where the next-row zombie already
                // equals the no-target capture (nextOnly), an 8-bit rounded blend can still leak a
                // 1-2 level rounding sliver of a high-contrast particle (observed 2/255 at 1280 wide).
                // A wrong order (particle above) changes these pixels by tens to hundreds of levels
                // (see NEGATIVE CONTROL), so >2 cleanly separates rounding from a real order bug.
                var nextShows = MaxDiff(db, dn, i, ch) > 2;
                if (nextShows) st.NextVisible++; else st.NextHidden++;
                // r141 Round18: "noParticle == nextOnly" is only a proxy for full coverage.  At a high-alpha
                // anti-aliased silhouette pixel (alpha~0.97) the target zombie's contribution can round to
                // the same 8-bit value while a bright particle still leaks 3-4 levels through (seen at
                // (296,139) row0 4:3, every row at 1280 wide).  nextOpaque now also requires the direct
                // coverage probe: next-row zombie over the particle-only background == nextOnly.
                var targetHiddenByNext = targetPaints && !AnyDiff(dn, dno, i, ch);
                var nextOpaqueByBgProbe = dnp == null || !AnyDiff(dnp, dno, i, ch);
                if (targetHiddenByNext && nextOpaqueByBgProbe)
                {
                    // The target zombie paints here AND the next-row zombie fully replaces everything below.
                    st.NextOpaqueOverlap++;
                    if (nextShows) st.NextOpaqueVisible++; else st.NextOpaqueHidden++;
                }
                else
                {
                    // Not proven opaque: translucent silhouette rim and/or target zombie has no pixel here.
                    // The layer below can contribute partially through next-zombie alpha there.
                    if (targetHiddenByNext && dnp != null) st.NextOpaqueReclassifiedByCoverage++;
                    st.NextPartialOverlap++;
                    if (nextShows) st.NextPartialVisible++; else st.NextPartialHidden++;
                }
            }
            if (footprint && !targetPaints && !nextPaints)
            {
                st.FreeFootprint++;
                if (AnyDiff(db, dn, i, ch)) st.FreeVisible++;
            }
        }
        st.MeanDeltaExclusive = st.TargetExclusiveVisible > 0 ? sumDelta / st.TargetExclusiveVisible : 0.0;
        return st;
    }

    // r141 Round18: same-row visibility is judged only on pixels whose particle footprint over the
    // background is significant (MaxDiff(particleOnly,bg) > 2; see HitStats.TargetExclusiveSig*).
    // The old all-footprint ratio was 36/39=92.3% at 800x600 but 49/67=73.1% at 1280x720 only because
    // the 1.2x window scaling adds tiny 1-2 level AA footprints; the significant ones are 30/30 (4:3)
    // and 46/47 (16:9, the one remainder is footprint 3 with a 1-level post-zombie delta).
    private static bool AboveOwnZombie(HitStats s) =>
        s.TargetExclusiveSigOverlap > 0 && s.TargetExclusiveSigVisible > 0 &&
        s.TargetExclusiveSigVisible * 5 >= s.TargetExclusiveSigOverlap * 4 &&
        s.TargetExclusiveSigHidden < s.TargetExclusiveSigVisible;

    /// <summary>After the fix the next-row zombie stays above the particle: on every next-row pixel that it FULLY covers (target zombie paints there, noParticle == nextOnly AND the Round18 coverage probe nextPlusParticle == nextOnly, so the pixel is independent of what is underneath: nextOpaque*) the particle changes nothing. Translucent silhouette-rim / target-empty pixels (nextPartial*) are reported separately and may blend through.</summary>
    private static bool BelowNextRow(HitStats s) =>
        s.NextOpaqueOverlap > 0 && s.NextOpaqueVisible == 0 && s.NextOpaqueHidden == s.NextOpaqueOverlap &&
        s.NextVisible == s.NextPartialVisible && s.NextHidden == s.NextOpaqueHidden + s.NextPartialHidden;

    private static (int Opaque, int OpaqueVisible, int Partial, int PartialVisible) NextRowBreakdown(
        Image both, Image noParticle, Image targetOnly, Image bg, Image particleOnly, Image nextOnly, Image? nextPlusParticle = null)
    {
        var db = both.GetData(); var dn = noParticle.GetData(); var dt = targetOnly.GetData(); var dg = bg.GetData(); var dp = particleOnly.GetData(); var dno = nextOnly.GetData();
        byte[]? dnp = null;
        if (nextPlusParticle != null) { var p = nextPlusParticle.GetData(); if (p.Length == dg.Length) dnp = p; }
        var ch = dg.Length / (bg.GetWidth() * bg.GetHeight());
        int opaque = 0, opaqueVisible = 0, partial = 0, partialVisible = 0;
        if (ch <= 0) return (0, 0, 0, 0);
        for (var i = 0; i + ch <= dg.Length; i += ch)
        {
            if (!AnyDiff(dn, dt, i, ch) || !AnyDiff(dp, dg, i, ch)) continue;
            var shows = MaxDiff(db, dn, i, ch) > 2; // same rounding tolerance as Classify's next-row branch
            // same opaque definition as Classify: target zombie paints here AND the next-row zombie fully
            // replaces everything underneath (Round18 coverage probe when available)
            if (AnyDiff(dt, dg, i, ch) && !AnyDiff(dn, dno, i, ch) && (dnp == null || !AnyDiff(dnp, dno, i, ch))) { opaque++; if (shows) opaqueVisible++; }
            else { partial++; if (shows) partialVisible++; }
        }
        return (opaque, opaqueVisible, partial, partialVisible);
    }

    // ------------------------------------------------------------------ common same-tick capture experiment

    /// <summary>
    /// Same-tick, same-position captures with only CanvasItem.Visible toggled (plus one probe-only
    /// negative control that raises the row layer's ZIndex above the next row and restores it).
    /// </summary>
    private async Task<HitStats> RunHitExperimentAsync(string name, LevelScene scene, Actor targetActor, Actor? nextActor, int row = -1)
    {
        var layers = ParticleLayersToHide(scene);
        Check(name + ": hit-particle draw layers found (after fix: six ProjectileParticlesRow_*; baseline: legacy ProjectileParticles)",
            layers.Count > 0, "count=" + layers.Count + " names=[" + string.Join(",", layers.Select(l => l.Name)) + "]");
        var both = await CaptureAsync(name + "_c0_both");
        SetVisible(layers, false);
        await Frames(1);
        var noParticle = await CaptureAsync(name + "_c1_noParticle");
        if (nextActor != null) nextActor.Visible = false;
        await Frames(1);
        var targetOnly = await CaptureAsync(name + "_c2_targetOnly_noParticle");
        targetActor.Visible = false;
        Image nextOnly;
        if (nextActor != null)
        {
            nextActor.Visible = true; // next-row zombie alone: target zombie hidden, no particles
            await Frames(1);
            nextOnly = await CaptureAsync(name + "_c2b_nextOnly_noParticle");
            nextActor.Visible = false;
            await Frames(1);
        }
        else
        {
            nextOnly = targetOnly; // row5 has no next row
        }
        var bg = await CaptureAsync(name + "_c3_bg_noZombies_noParticle");
        SetVisible(layers, true);
        await Frames(1);
        var particleOnly = await CaptureAsync(name + "_c4_particleOnly_noZombies");
        // r141 Round18 coverage probe: target zombie hidden, particle layer visible, show ONLY the next-row
        // zombie over this different background.  If the next-row zombie is truly opaque here this equals
        // nextOnly (captured with the layer hidden).  A 97%-alpha AA pixel leaking a bright particle differs
        // by 3-4 levels and is NOT "fully covered" (this is what nextOpaqueVisible=1 was).
        Image? nextPlusParticle = null;
        if (nextActor != null)
        {
            nextActor.Visible = true;
            await Frames(1);
            nextPlusParticle = await CaptureAsync(name + "_c5_nextPlusParticle_targetHidden");
            nextActor.Visible = false;
            await Frames(1);
        }
        targetActor.Visible = true;
        if (nextActor != null) nextActor.Visible = true;
        await Frames(1);
        var st = Classify(both, noParticle, targetOnly, bg, particleOnly, nextOnly, nextPlusParticle);
        if (st.NextOpaqueReclassifiedByCoverage > 0)
            L("COVERAGE " + name + " old nextOpaque proxy pixels reclassified as partial (nextPlusParticle != nextOnly): " + st.NextOpaqueReclassifiedByCoverage);
        AddStat(name, st);

        if (nextActor != null && row >= 0 && layers.Count == 6)
        {
            // NEGATIVE CONTROL (probe-only, restored): raise ONLY this row's hit layer above the next
            // row's zombie (z = row*10+22 => eff row*10+27 > next-row zombie row*10+11) and capture.
            // If the oracle is meaningful the opaque-next overlap pixels now flip to visible.
            var layer = layers[row];
            var originalZ = layer.ZIndex;
            layer.ZIndex = RowBandZ.Projectile(row + 1);
            await Frames(1);
            var wrong = await CaptureAsync(name + "_negctrl_layerRaisedAboveNextRow_both");
            layer.ZIndex = originalZ;
            await Frames(1);
            var ctl = NextRowBreakdown(wrong, noParticle, targetOnly, bg, particleOnly, nextOnly, nextPlusParticle);
            L("NEGCTRL " + name + " raised row" + row + " layer Z " + originalZ + " -> " + RowBandZ.Projectile(row + 1) + " (above next-row zombie): opaqueNextOverlap=" + ctl.Opaque +
              " opaqueVisible=" + ctl.OpaqueVisible + " partial=" + ctl.Partial + " partialVisible=" + ctl.PartialVisible);
            Check(name + ": NEGATIVE CONTROL - raising ONLY the row" + row + " hit layer above the next row flips the opaque next-row oracle to visible (opaqueVisible>0, >80% of opaque overlap)",
                ctl.Opaque > 0 && ctl.OpaqueVisible > 0 && ctl.OpaqueVisible * 5 >= ctl.Opaque * 4,
                "opaque=" + ctl.Opaque + " opaqueVisible=" + ctl.OpaqueVisible + " partial=" + ctl.Partial + " partialVisible=" + ctl.PartialVisible);
        }
        return st;
    }

    private static BattleProjectile RequestProjectile(LevelRuntime rt, string id, float x, int row, float speed = 3.33f, int damage = 20)
    {
        var rowY = BoardGeometry.GridToPixelY(0, row, rt.Layout.Terrain);
        var before = rt.Projectiles.Count;
        rt.SpawnProjectile(new ActorProjectileRequest(0, id, x, rowY + 40f, row, speed, damage));
        if (rt.Projectiles.Count != before + 1) throw new InvalidOperationException("projectile request did not append " + id);
        return rt.Projectiles[^1];
    }

    private static string ItemsSummary(LevelRuntime rt) =>
        "active=" + rt.ProjectileParticles.ActiveEffects + " particles=" + rt.ProjectileParticles.ActiveParticles +
        " items=[" + string.Join(",", rt.ProjectileParticles.RenderItems.GroupBy(p => p.Row + ":" + p.Texture).Select(g => g.Key + "x" + g.Count())) + "]";

    // ------------------------------------------------------------------ R0..R4: PEA hit, same-row zombie above + next-row zombie above

    private async Task RowLaneAsync(int row)
    {
        var name = "row" + row + "_pea_manual";
        L("=== " + name + ": real 3-1; frozen Z_01 at x=255 in row" + row + " and row" + (row + 1) + "; manual PEA x=297 ===");
        var (scene, rt) = await BootBattleAsync("r131_" + name);
        try
        {
            var rowY = BoardGeometry.GridToPixelY(0, row, rt.Layout.Terrain);
            var (targetH, targetS) = SpawnAt(scene, rt, "Z_01", 255f, row);
            Freeze(rt, targetH);
            if (targetS != null) SetProp(targetS, "Health", 100000);
            var (nextH, nextS) = SpawnAt(scene, rt, "Z_01", 255f, row + 1);
            Freeze(rt, nextH);
            if (nextS != null) SetProp(nextS, "Health", 100000);
            await Frames(2);
            var targetActor = targetH != 0 ? ActorNode(scene, targetH) : null;
            var nextActor = nextH != 0 ? ActorNode(scene, nextH) : null;
            Check(name + ": target Z_01 (row" + row + ") at actor z=" + RowBandZ.ZombieBody(row) + " and next-row Z_01 (row" + (row + 1) + ") at z=" + RowBandZ.ZombieBody(row + 1),
                targetActor != null && nextActor != null && targetActor.ZIndex == RowBandZ.ZombieBody(row) && nextActor.ZIndex == RowBandZ.ZombieBody(row + 1),
                "target=" + (targetActor == null ? "null" : "h" + targetH + "/z" + targetActor.ZIndex) + " next=" + (nextActor == null ? "null" : "h" + nextH + "/z" + nextActor.ZIndex));
            var pea = RequestProjectile(rt, "PEA", 297f, row);
            Check(name + ": manual host request created a real PeaProjectile row=" + row + " x=297 y=" + F(rowY + 40f),
                pea is PeaProjectile && !(pea is SnowPeaProjectile) && !(pea is FirePeaProjectile) && pea.Row == row && Math.Abs(pea.X - 297f) < 0.01f,
                "type=" + pea.GetType().Name + " row=" + pea.Row + " x=" + F(pea.X) + " y=" + F(pea.Y));
            var hitBefore = rt.ProjectileHitCount;
            var guard = 0;
            while (rt.ProjectileHitCount == hitBefore && guard++ < 60) rt.Step();
            var hit = rt.LastProjectileHit;
            Check(name + ": PEA hit row" + row + " zombie at tick " + rt.Tick + ", splat attached to the zombie body (Projectile::DoImpact)",
                rt.ProjectileHitCount == hitBefore + 1 && hit is { } hr && hr.Row == row && hr.ProjectileId == "PEA" && rt.ProjectileParticles.ActiveEffects == 1,
                hit is { } h2 ? "id=" + h2.Id + " type=" + h2.ProjectileId + " pX=" + F(h2.ProjectileX) + " zX=" + F(h2.ZombieX) + " splat=(" + F(h2.SplatX) + "," + F(h2.SplatY) + ") row=" + h2.Row : "no hit record");
            for (var k = 0; k < 4; k++) rt.Step();
            var items = rt.ProjectileParticles.RenderItems;
            Check(name + ": after hit+4 ticks RenderItems are non-empty and ALL carry Row=" + row + " (the hit row): " + ItemsSummary(rt),
                items.Count > 0 && items.All(p => p.Row == row) && items.Any(p => p.Texture == "PeaSplats.png") && items.Any(p => p.Texture == "PeaParticles.png"),
                ItemsSummary(rt));
            if (targetActor == null || nextActor == null) return;
            var st = await RunHitExperimentAsync(name, scene, targetActor, nextActor, row);
            Check(name + ": PIXEL ORACLE - row" + row + " PEA hit particle is PAINTED ON TOP of the row" + row + " zombie (target-exclusive overlap visible, >80% and hidden<visible)",
                AboveOwnZombie(st), StatFields(st));
            Check(name + ": PIXEL ORACLE - row" + row + " PEA hit particle stays BELOW the next-row (row" + (row + 1) + ") zombie: on every fully-covered next-row pixel (nextOpaqueOverlap>0: target zombie paints there AND noParticle==nextOnly) the particle changes nothing (nextOpaqueVisible==0); only translucent silhouette-rim pixels may blend through (nextPartialVisible)",
                BelowNextRow(st), StatFields(st));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ R5: natural Peashooter / Snow Pea in the bottom lane

    private async Task Row5NaturalAsync(string seedId, string expectedId)
    {
        var name = "row5_" + expectedId.ToLowerInvariant() + "_natural";
        L("=== " + name + ": real 3-1; " + seedId + " planted at (2,5); natural fire at frozen Z_01 x=480 row5 ===");
        var (scene, rt) = await BootBattleAsync("r131_" + name);
        try
        {
            var planted = Plant(rt, seedId, 2, 5);
            var (plantH, plantS) = ActorAtCell(rt, 2, 5, false);
            await Frames(2);
            Check(name + ": " + seedId + " planted on the bottom land lane (col2,row5) as a real actor at z=50",
                planted && plantH != 0 && plantS != null && ActorNode(scene, plantH)?.ZIndex == RowBandZ.Plant(5),
                "planted=" + planted + " h=" + plantH + " z=" + ActorNode(scene, plantH)?.ZIndex);
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 480f, 5);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            await Frames(2);
            var targetActor = zH != 0 ? ActorNode(scene, zH) : null;
            Check(name + ": frozen row5 Z_01 at x=480, actor z=51", zH != 0 && targetActor != null && targetActor.ZIndex == RowBandZ.ZombieBody(5) && zS != null,
                "h=" + zH + " z=" + targetActor?.ZIndex + " stateX=" + (zS == null ? "?" : F(zS.X)));
            if (targetActor == null) return;
            BattleProjectile? shot = null;
            var guard = 0;
            for (; guard < 6000; guard++)
            {
                rt.Step();
                shot = rt.Projectiles.FirstOrDefault(p => p.Row == 5 && p.ProjectileId == expectedId);
                if (shot != null) break;
            }
            Check(name + ": the real " + seedId + " at (2,5) NATURALLY fired a real " + expectedId + " projectile on row5 (shot tick " + rt.Tick + ", guard " + guard + ")",
                shot != null && shot.Row == 5 && shot.ProjectileId == expectedId && guard < 6000,
                shot == null ? "no projectile in " + guard + " ticks" : "type=" + shot.GetType().Name + " x=" + F(shot.X) + " y=" + F(shot.Y) + " shadowY=" + F(shot.ShadowY));
            if (shot == null) return;
            var hitBefore = rt.ProjectileHitCount;
            var g2 = 0;
            while (rt.ProjectileHitCount == hitBefore && g2++ < 600) rt.Step();
            var hit = rt.LastProjectileHit;
            Check(name + ": natural " + expectedId + " hit the row5 zombie at tick " + rt.Tick + "; hit record row=5, particles active=1",
                rt.ProjectileHitCount == hitBefore + 1 && hit is { } hr && hr.Row == 5 && hr.ProjectileId == expectedId && rt.ProjectileParticles.ActiveEffects == 1,
                hit is { } h2 ? "id=" + h2.Id + " type=" + h2.ProjectileId + " pX=" + F(h2.ProjectileX) + " zX=" + F(h2.ZombieX) + " splat=(" + F(h2.SplatX) + "," + F(h2.SplatY) + ") row=" + h2.Row : "no hit record");
            for (var k = 0; k < 4; k++) rt.Step();
            var items = rt.ProjectileParticles.RenderItems;
            var expectPrefix = expectedId == "SNOW_PEA" ? "SnowPea" : "Pea";
            Check(name + ": after hit+4 ticks RenderItems non-empty, ALL Row=5, textures " + expectPrefix + "Splats.png + " + expectPrefix + "Particles.png: " + ItemsSummary(rt),
                items.Count > 0 && items.All(p => p.Row == 5) && items.Any(p => p.Texture == expectPrefix + "Splats.png") && items.Any(p => p.Texture == expectPrefix + "Particles.png"),
                ItemsSummary(rt));
            var st = await RunHitExperimentAsync(name, scene, targetActor, null);
            Check(name + ": PIXEL ORACLE - row5 " + expectedId + " hit particle is PAINTED ON TOP of the row5 zombie (target-exclusive overlap visible, >80% and hidden<visible); no next row exists (nextOverlap must be 0)",
                AboveOwnZombie(st) && st.NextOverlap == 0, StatFields(st));
            Check(name + ": row5 hit layer eff550 stays below CursorPreview591 and HUD592 (expanded HighestBoardZ590)",
                LevelLayerZ.HighestBoardZ == 590 && LevelLayerZ.CursorPreview == 591 && LevelLayerZ.Hud == 595 && 5 + RowBandZ.HitParticle(5) < LevelLayerZ.CursorPreview && 5 + RowBandZ.HitParticle(5) < LevelLayerZ.Hud);
        }
        finally { scene.QueueFree(); await Frames(3); }
    }
}
