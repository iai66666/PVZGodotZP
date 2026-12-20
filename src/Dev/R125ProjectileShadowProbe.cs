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
/// r125 real-window probe (non-headless), real LevelScene 3-1 / LevelRuntime / ActorSceneBridge /
/// Actor nodes with Engine.TimeScale=0 and explicit runtime.Step().
///   A: natural Peashooter on LilyPad row 2 (top plant) fires a real PEA; its shadow is
///      pixel-classified over the LilyPad (shadow-on-top vs hidden).
///   B: natural Snow Pea on LilyPad row 3 fires a real SNOW_PEA; same pixel proof.
///   C: real FIRE_PEA (manual host projectile request; 3-1 has no Torchwood in its chooser pool)
///      over a LilyPad on row 2; FirePea reanim exists; pixel proof + layer isolation.
///   D: six simultaneous projectiles (PEA/SNOW_PEA/FIRE_PEA on row2 and row3 LilyPads),
///      multi-shadow pixel proof.
///   E: LilyPad + WALL_NUT top plant (and a land-row WALL_NUT): says pixel-wise whether the
///      r125 row*10+1 rule also paints over top/ordinary plants (slot row*10).
/// Every part boots a fresh real 3-1 battle; no production state is changed except through
/// public runtime test hooks (TryPlant, SpawnZombieAtForTest, SpawnProjectile).
/// </summary>
public partial class R125ProjectileShadowProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r125-probe";
    private string _tag = "r125";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private readonly List<string> _statLines = new();
    private static readonly string[] Picks = { "PEASHOOTER", "SNOW_PEA", "LILY_PAD", "SUNFLOWER", "WALL_NUT", "POTATO_MINE" };

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R125 PASS " : "R125 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R125 LOG " + s);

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
            await RunPartAAsync();
            GC.Collect();
            await RunPartBAsync();
            GC.Collect();
            await RunPartCAsync();
            GC.Collect();
            await RunPartDAsync();
            GC.Collect();
            await RunPartEAsync();
            GC.Collect();
            await RunPartFAsync();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.Print("R125 EXCEPTION " + ex);
        }
        try
        {
            File.WriteAllText(Path.Combine(_outDir, _tag + "_pixel_stats.tsv"), string.Join("\n", _statLines) + "\n");
        }
        catch (Exception ex) { L("stat write failed " + ex.Message); }
        GD.Print("R125 SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed + " seed=" + _seed + " resolution=" + DisplayServer.WindowGetSize());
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

    private static bool IsBasePlant(ActorInstance s) => s.Definition.Placement?.IsAquaticBase == true;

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
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser)
        {
            ConfirmThroughScene(scene, Picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        }
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        for (var r = 0; r < 6; r++) FinishMower(rt, r);
        Check(profileName + ": real 3-1 LevelScene reached Battle (Pool, 6 rows, six picked cards incl LILY_PAD/SNOW_PEA)",
            rt.Phase == LevelPhase.Battle && rt.Layout.Terrain == TerrainKind.Pool && rt.Layout.Rows == 6 &&
            Slot(rt, "LILY_PAD") >= 0 && Slot(rt, "SNOW_PEA") >= 0 && Slot(rt, "PEASHOOTER") >= 0 && rt.Projectiles.Count == 0,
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
        if (err != Error.Ok) { _failed++; GD.Print("R125 FAIL capture " + name + " err=" + err); }
        return image;
    }

    // ------------------------------------------------------------------ pixel classification

    private sealed class OrderStats
    {
        public int Width, Height, Channels;
        public int RefPixels, Footprint, Overlap, Visible, Hidden, Darkened, Brightened, Neutral;
        public double SumDelta, MeanDelta;
        public int TopOverlap, TopVisible, TopHidden, LilyOverlap, LilyVisible, LilyHidden;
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
    /// A/B/C/D comparison: shadowOnLily = candle-free capture with the shadow visible over the
    /// reference plants; noShadowRef = the same frame with ONLY the shadow layers hidden (plants
    /// unchanged); shadowOnBg = shadow visible with the reference plants hidden; bg = neither.
    /// Overlap = pixels where (noShadowRef != bg), i.e. plant-painted pixels, AND
    /// (shadowOnBg != bg), i.e. inside the shadow's footprint without plants. For those pixels:
    /// hidden = shadowOnLily equals noShadowRef (tol 1 level) -> the plant masked the shadow;
    /// visible = otherwise (shadow contributes to the final composite).
    /// </summary>
    private static OrderStats Classify(Image shadowOnLily, Image noShadowRef, Image shadowOnBg, Image bg)
    {
        var ds = shadowOnLily.GetData(); var dr = noShadowRef.GetData();
        var dn = shadowOnBg.GetData(); var db = bg.GetData();
        var w = bg.GetWidth(); var h = bg.GetHeight();
        var ch = db.Length / (w * h);
        var st = new OrderStats { Width = w, Height = h, Channels = ch };
        if (ch <= 0 || ds.Length != db.Length || dr.Length != db.Length || dn.Length != db.Length) return st;
        for (var i = 0; i + ch <= db.Length; i += ch)
        {
            var refPaints = AnyDiff(dr, db, i, ch);
            var shadowPaints = AnyDiff(dn, db, i, ch);
            if (refPaints) st.RefPixels++;
            if (shadowPaints) st.Footprint++;
            if (!refPaints || !shadowPaints) continue;
            st.Overlap++;
            var d = MaxDiff(ds, dr, i, ch);
            if (d <= 1) { st.Hidden++; continue; }
            st.Visible++;
            double delta = Lum(ds, i) - Lum(dr, i);
            st.SumDelta += delta;
            if (delta < -0.5) st.Darkened++; else if (delta > 0.5) st.Brightened++; else st.Neutral++;
        }
        st.MeanDelta = st.Visible > 0 ? st.SumDelta / st.Visible : 0.0;
        return st;
    }

    private static string StatFields(OrderStats s) =>
        "w=" + s.Width + " h=" + s.Height + " ch=" + s.Channels + " refPixels=" + s.RefPixels + " footprint=" + s.Footprint +
        " overlap=" + s.Overlap + " visible=" + s.Visible + " hidden=" + s.Hidden + " darkened=" + s.Darkened +
        " brightened=" + s.Brightened + " neutral=" + s.Neutral + " meanDelta=" + s.MeanDelta.ToString("0.###", CultureInfo.InvariantCulture);

    private void AddStat(string name, OrderStats s)
    {
        L("PIXELS " + name + " " + StatFields(s));
        _statLines.Add(_tag + "\t" + name + "\t" + s.Width + "\t" + s.Height + "\t" + s.Channels + "\t" + s.RefPixels + "\t" +
            s.Footprint + "\t" + s.Overlap + "\t" + s.Visible + "\t" + s.Hidden + "\t" + s.Darkened + "\t" + s.Brightened + "\t" +
            s.Neutral + "\t" + s.MeanDelta.ToString("0.####", CultureInfo.InvariantCulture) + "\t" + s.TopOverlap + "\t" + s.TopVisible + "\t" + s.TopHidden + "\t" + s.LilyOverlap + "\t" + s.LilyVisible + "\t" + s.LilyHidden);
    }

    // visible = the shadow changed the composite by >1 level. A few footprint-boundary pixels
    // have such a small shadow alpha that the rounded result equals the no-shadow capture
    // (counted as hidden); the real coverage is the overwhelming majority. Old z=row*10 had
    // visible==0 (all opaque plant pixels unchanged), so 80% cleanly separates both orders.
    private static bool ShadowOnTop(OrderStats s) =>
        s.Overlap > 0 && s.Visible > 0 && s.Visible * 5 >= s.Overlap * 4 &&
        s.Darkened * 2 >= s.Visible && s.MeanDelta < -0.5;

    // ------------------------------------------------------------------ scene helpers

    private static void SetProjectileBodiesVisible(LevelScene scene, bool on)
    {
        Fld<CanvasItem>(scene, "_projectileLayer").Visible = on;
        Fld<CanvasItem?>(scene, "_projectileTrailLayer")!.Visible = on;
        foreach (var n in scene.FindChildren("FirePeaProjectile_*", "", true, false).OfType<CanvasItem>()) n.Visible = on;
        foreach (var n in scene.FindChildren("FireballImpact_*", "", true, false).OfType<CanvasItem>()) n.Visible = on;
        foreach (var n in scene.FindChildren("ProjectileParticles", "", true, false).OfType<CanvasItem>()) n.Visible = on;
    }

    private static List<CanvasItem> DedicatedShadowLayers(LevelScene scene, IReadOnlyList<int> rows)
    {
        return rows.SelectMany(r => scene.FindChildren("ProjectileShadowRow_" + r, "", true, false).OfType<CanvasItem>()).ToList();
    }

    private static List<CanvasItem> ZombieShadowLayers(LevelScene scene, IReadOnlyList<int> rows)
    {
        return rows.SelectMany(r => scene.FindChildren("GroundShadowRow_" + r, "", true, false).OfType<CanvasItem>()).ToList();
    }

    private static List<CanvasItem> ShadowLayersToHide(LevelScene scene, IReadOnlyList<int> rows)
    {
        var dedicated = DedicatedShadowLayers(scene, rows);
        // Before r125 (and for any legacy caller) the projectile shadows lived in the row*10
        // GroundShadowRow proxies; hiding those removes them too. After r125 only the dedicated
        // proxies contain them, so the zombie row layers are left visible in the experiment.
        return dedicated.Count > 0 ? dedicated : ZombieShadowLayers(scene, rows);
    }

    private static bool IsWaterRow(LevelRuntime rt, int row) => rt.Layout.IsWaterRow(row);

    // r125-only property, read by reflection so this same probe also compiles and runs against
    // the unfixed baseline copy (old GroundShadowRowLayer has no Filter property).
    private static string FilterOf(GroundShadowRowLayer l) =>
        l.GetType().GetProperty("Filter", Flags)?.GetValue(l)?.ToString() ?? "none(old)";

    // ------------------------------------------------------------------ global topology checks

    private async Task TopologyChecksAsync(string p, LevelScene scene, LevelRuntime rt)
    {
        await Frames(1);
        var entityRoot = Fld<Node2D>(scene, "_entityRoot");
        var entityLayer = Fld<Node2D>(scene, "_entityLayer");
        var gsl = entityRoot.GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
        Check(p + ": GroundShadowLayer controller exists under EntityRoot at legacy ZIndex -3",
            gsl is not null && gsl.RowOrdered && gsl.ZIndex == -3 && gsl.GetParent() == entityRoot);
        if (gsl is null) return;
        var rowLayersOk = gsl.RowLayers.Count == BoardGeometry.MaxRows;
        foreach (var rl in gsl.RowLayers)
            rowLayersOk &= rl.Row >= 0 && rl.Row < BoardGeometry.MaxRows && rl.ZIndex == rl.Row * 10 && FilterOf(rl) == "Zombie" &&
                rl.GetParent() == entityLayer && rl.Owner == gsl && rl.Position == Vector2.Zero;
        Check(p + ": zombie RowLayers remain 6 proxies at row*10 (Filter=Zombie, EntityLayer) - r92 order untouched", rowLayersOk,
            "count=" + gsl.RowLayers.Count + " z=[" + string.Join(",", gsl.RowLayers.Select(l => l.ZIndex)) + "]");
        Check(p + ": preview shadow layer unchanged (row -2, z=4, Filter=Zombie, under EntityLayer)",
            gsl.PreviewLayer is not null && gsl.PreviewLayer.Row == GroundShadowLayer.PreviewRow && gsl.PreviewLayer.ZIndex == 4 &&
            FilterOf(gsl.PreviewLayer) == "Zombie" && gsl.PreviewLayer.GetParent() == entityLayer);

        var all = entityLayer.GetChildren().OfType<GroundShadowRowLayer>().ToList();
        var dedicated = all.Where(l => l.Name.ToString().StartsWith("ProjectileShadowRow_", StringComparison.Ordinal)).OrderBy(l => l.Row).ToList();
        Check(p + ": six dedicated ProjectileShadowRow_{0..5} proxies exist under EntityLayer",
            dedicated.Count == BoardGeometry.MaxRows && dedicated.Select(l => l.Row).SequenceEqual(Enumerable.Range(0, BoardGeometry.MaxRows)),
            "count=" + dedicated.Count + " names=[" + string.Join(",", dedicated.Select(l => l.Name)) + "]");
        var zOk = dedicated.Count == BoardGeometry.MaxRows;
        foreach (var dl in dedicated)
        {
            var r = dl.Row;
            zOk &= dl.ZIndex == r * 10 + 1 && FilterOf(dl) == "Projectile" &&
                dl.Owner == gsl && dl.GetParent() == entityLayer && dl.Position == Vector2.Zero && dl.Visible && EffectiveZ(dl) == LevelLayerZ.EntityRoot + r * 10 + 1;
        }
        Check(p + ": dedicated layer z=row*10+1 and effective=EntityRoot(5)+row*10+1; Filter=Projectile, Owner=GroundShadowLayer, EntityLayer", zOk,
            string.Join(" ", dedicated.Select(l => "r" + l.Row + "=" + l.ZIndex + "/eff" + EffectiveZ(l) + "/" + FilterOf(l))));
        Check(p + ": slot constants unchanged (EntityRoot=5, row stride=10, Plant=0, Zombie=1, Squash particle=3, highest=63, preview=64, HUD=65)",
            LevelLayerZ.EntityRoot == 5 && LevelLayerZ.RowStride == 10 && ActorRenderOrderRules.RowStride == 10 &&
            ActorRenderOrderRules.PlantSlot == 0 && ActorRenderOrderRules.ZombieSlot == 1 && ActorRenderOrderRules.ParticleSlot == 3 &&
            LevelLayerZ.HighestBoardZ == 63 && LevelLayerZ.CursorPreview == 64 && LevelLayerZ.Hud == 65 && LevelLayerZ.TopUi == 65);
        var hud = Fld<CanvasItem>(scene, "_hudLayer");
        var preview = Fld<CanvasItem>(scene, "_plantPreviewLayer");
        var projLayer = Fld<CanvasItem>(scene, "_projectileLayer");
        var mowerLayer = Fld<CanvasItem>(scene, "_mowerLayer");
        var stage = Fld<CanvasItem>(scene, "_stageLayer");
        var caustic = Fld<CanvasItem>(scene, "_poolCausticLayer");
        var bowling = Fld<CanvasItem>(scene, "_bowlingNutLayer");
        Check(p + ": foreign layers unchanged by r125 (StageLayer=0, PoolCaustic=0, MowerLayer=5, projectile=44, BowlingNut=44, HUD=65, plant preview=64)",
            stage.ZIndex == 0 && caustic.ZIndex == 0 && mowerLayer.ZIndex == 5 && projLayer.ZIndex == 44 && bowling.ZIndex == 44 &&
            hud.ZIndex == 65 && preview.ZIndex == 64 && EffectiveZ(projLayer) == 49,
            "stage=" + stage.ZIndex + " caustic=" + caustic.ZIndex + " mower=" + mowerLayer.ZIndex + " projectile=" + projLayer.ZIndex + "/eff" + EffectiveZ(projLayer) +
            " bowling=" + bowling.ZIndex + " hud=" + hud.ZIndex + " preview=" + preview.ZIndex);
        var topEff = dedicated.Count == 0 ? -1 : dedicated.Max(EffectiveZ);
        Check(p + ": highest projectile-shadow effective z (row5: 56) stays below cursor preview 64 and HUD 65",
            dedicated.Count == BoardGeometry.MaxRows && topEff == 56 && topEff < LevelLayerZ.HighestBoardZ && topEff < preview.ZIndex && topEff < hud.ZIndex,
            "topEff=" + topEff);
        var particles = entityRoot.GetNodeOrNull<CanvasItem>("ProjectileParticles");
        var trails = Fld<CanvasItem?>(scene, "_projectileTrailLayer");
        Check(p + ": projectile particles / trail layers still z=45 (above the shadow, below HUD)",
            particles is not null && particles.ZIndex == 45 && trails is not null && trails.ZIndex == 45);
        L(p + ": ZTABLE " + string.Join(" ", Enumerable.Range(0, BoardGeometry.MaxRows).Select(r =>
            "r" + r + ":plant" + (LevelLayerZ.EntityRoot + r * 10) + "/zombie" + (LevelLayerZ.EntityRoot + r * 10 + 1) + "/projShadow" + (LevelLayerZ.EntityRoot + r * 10 + 1) + "/raiseSquash" + (LevelLayerZ.EntityRoot + r * 10 + 3) + "/bodyLayer" + EffectiveZ(projLayer))));
        L(p + ": RESIDUAL(pre-existing, unchanged) global ProjectileLayer z=44 -> eff " + EffectiveZ(projLayer) +
            "; row5 plant eff 55, zombie eff 56, new shadow eff 56. Row5 body layer is BELOW its own plant/zombie/shadow both before (shadow eff 55) and after (56). r125 does not touch the global projectile layer (see REPORT residual R-01).");
    }

    // ------------------------------------------------------------------ overlap experiment

    private async Task<OrderStats> ShadowOverLilyExperimentAsync(string name, LevelScene scene, IReadOnlyList<long> lilyHandles,
        IReadOnlyList<int> rows, bool isolate)
    {
        var lilies = lilyHandles.Select(h => ActorNode(scene, h)).Where(a => a is not null).Select(a => a!).ToList();
        var both = await CaptureAsync(name + "_both");
        foreach (var lily in lilies) lily.Visible = false;
        await Frames(1);
        var noLilyBoth = await CaptureAsync(name + "_noLily_both");
        foreach (var lily in lilies) lily.Visible = true;
        await Frames(1);
        SetProjectileBodiesVisible(scene, false);
        await Frames(1);
        var shadowOnLily = await CaptureAsync(name + "_shadowOnLily_only");
        var hide = ShadowLayersToHide(scene, rows);
        var wasVisible = hide.Select(l => l.Visible).ToList();
        foreach (var l in hide) l.Visible = false;
        await Frames(1);
        var lilyOnly = await CaptureAsync(name + "_lilyOnly_noShadow");
        foreach (var lily in lilies) lily.Visible = false;
        await Frames(1);
        var bg = await CaptureAsync(name + "_bg_noLily_noShadow");
        foreach (var l in hide) l.Visible = true;
        await Frames(1);
        var shadowOnBg = await CaptureAsync(name + "_shadowNoLily_only");
        foreach (var lily in lilies) lily.Visible = true;
        await Frames(1);
        SetProjectileBodiesVisible(scene, true);
        await Frames(1);
        var st = Classify(shadowOnLily, lilyOnly, shadowOnBg, bg);
        AddStat(name, st);
        Check(name + ": 3-1 LilyPad pixels exist and the projectile shadow footprint is non-empty without the LilyPad",
            st.RefPixels > 0 && st.Footprint > 0 && st.Channels >= 3, StatFields(st));
        Check(name + ": shadow pixels are PAINTED ON TOP of the LilyPad (visible>0, ~all overlap visible, darker; none hidden by lily)",
            ShadowOnTop(st), StatFields(st));

        if (isolate)
        {
            var dedicated = DedicatedShadowLayers(scene, rows);
            Check(name + ": dedicated layer exists so the projectile shadow can be hidden without touching the zombie proxy", dedicated.Count > 0,
                "dedicatedCount=" + dedicated.Count);
            if (dedicated.Count > 0)
            {
                SetProjectileBodiesVisible(scene, false);
                await Frames(1);
                foreach (var l in dedicated) l.Visible = false;
                await Frames(1);
                var isoProj = await CaptureAsync(name + "_iso_hideProjectileLayer");
                foreach (var l in dedicated) l.Visible = true;
                var zombie = ZombieShadowLayers(scene, rows);
                foreach (var l in zombie) l.Visible = false;
                await Frames(1);
                var isoZombie = await CaptureAsync(name + "_iso_hideZombieLayer");
                foreach (var l in zombie) l.Visible = true;
                await Frames(1);
                SetProjectileBodiesVisible(scene, true);
                await Frames(1);
                var sProj = Classify(isoProj, lilyOnly, shadowOnBg, bg);
                var sZombie = Classify(isoZombie, lilyOnly, shadowOnBg, bg);
                L("ISO " + name + " hideProjectileLayer: " + StatFields(sProj));
                L("ISO " + name + " hideZombieLayer: " + StatFields(sZombie));
                Check(name + ": hiding ONLY ProjectileShadowRow removes the shadow from the LilyPad (visible=0)",
                    sProj.Overlap == st.Overlap && sProj.Visible == 0 && sProj.Hidden == sProj.Overlap, StatFields(sProj));
                Check(name + ": hiding ONLY GroundShadowRow leaves the shadow on the LilyPad identical (zombie proxy no longer draws projectiles; no double draw)",
                    sZombie.Overlap == st.Overlap && sZombie.Visible == st.Visible && sZombie.Hidden == st.Hidden && sZombie.Visible > 0, StatFields(sZombie));
            }
        }
        return st;
    }

    // ------------------------------------------------------------------ A: natural PEA, row2, LilyPad + top Peashooter

    private static bool OverPadCentre(float cx) =>
        (cx >= 220f && cx <= 260f) || (cx >= 300f && cx <= 340f) || (cx >= 380f && cx <= 420f);

    private async Task RunPartAAsync()
    {
        L("=== A: 3-1 real Battle; row2 LilyPads (2,3,4); Peashooter top on (2,2); natural PEA ===");
        var (scene, rt) = await BootBattleAsync("r125_a_natural_pea");
        try
        {
            await TopologyChecksAsync("A", scene, rt);
            Check("A: 3-1 layout is 6-row Pool; rows 2 and 3 are water rows, 0/1/4/5 land",
                rt.Layout.Rows == 6 && rt.Layout.Terrain == TerrainKind.Pool && IsWaterRow(rt, 2) && IsWaterRow(rt, 3) &&
                !IsWaterRow(rt, 0) && !IsWaterRow(rt, 1) && !IsWaterRow(rt, 4) && !IsWaterRow(rt, 5));
            var lilyHandles = new List<long>();
            foreach (var col in new[] { 2, 3, 4 })
            {
                var planted = Plant(rt, "LILY_PAD", col, 2);
                var (h, s) = ActorAtCell(rt, col, 2, true);
                Check("A: plant LILY_PAD (" + col + ",2) -> real base plant actor", planted && h != 0 && s != null && IsBasePlant(s),
                    "planted=" + planted + " h=" + h + " state=" + (s != null));
                if (h != 0) lilyHandles.Add(h);
            }
            var topPlanted = Plant(rt, "PEASHOOTER", 2, 2);
            var (topH, topS) = ActorAtCell(rt, 2, 2, false);
            var topActor = ActorNode(scene, topH);
            var lilyActor = lilyHandles.Count > 0 ? ActorNode(scene, lilyHandles[0]) : null;
            await Frames(2);
            Check("A: PEASHOOTER planted on top of LilyPad (2,2) is a non-base plant actor at the same cell and z=row*10=20 (LilyPad z=20 unchanged)",
                topPlanted && topH != 0 && topS != null && !IsBasePlant(topS) && lilyActor != null && topActor != null &&
                lilyActor.ZIndex == 20 && topActor.ZIndex == 20 &&
                lilyActor.GetParent() == Fld<Node2D>(scene, "_entityLayer") && topActor.GetParent() == Fld<Node2D>(scene, "_entityLayer"),
                "top=" + (topActor == null ? "null" : "z" + topActor.ZIndex) + " lily=" + (lilyActor == null ? "null" : "z" + lilyActor.ZIndex));
            if (lilyActor != null && topActor != null)
            {
                var d2 = scene.FindChild("ProjectileShadowRow_2", true, false) as CanvasItem;
                Check("A: dedicated row2 proxy z=21 is a same-parent earlier sibling of BOTH z=20 plant actors (so it paints after them)",
                    d2 != null && d2.ZIndex == 21 && d2.GetParent() == lilyActor.GetParent() &&
                    d2.GetIndex() < lilyActor.GetIndex() && d2.GetIndex() < topActor.GetIndex(),
                    "proxy=" + (d2 == null ? "null" : "z" + d2.ZIndex + "/idx" + d2.GetIndex()) + " lilyIdx=" + lilyActor.GetIndex() + " topIdx=" + topActor.GetIndex());
            }
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 730f, 2);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            Check("A: frozen Z_01 target at x=730 row2 (natural shooting target, cannot reach the plants)", zH != 0 && zS != null,
                "h=" + zH + " x=" + (zS == null ? "?" : F(zS.X)));
            BattleProjectile? pea = null;
            var guard = 0;
            for (; guard < 6000; guard++)
            {
                rt.Step();
                pea = rt.Projectiles.FirstOrDefault(p => p.ProjectileId == "PEA" && p is not SnowPeaProjectile && p is not FirePeaProjectile);
                if (pea != null) break;
            }
            Check("A: real Peashooter on LilyPad naturally fired a real PEA projectile (not a manual request)",
                pea != null && pea is PeaProjectile && !(pea is SnowPeaProjectile) && !(pea is FirePeaProjectile) && pea.Row == 2 && guard < 6000,
                pea == null ? "no projectile in " + guard + " ticks" : "type=" + pea.GetType().Name + " x=" + F(pea.X) + " y=" + F(pea.Y) + " tick=" + rt.Tick + " guard=" + guard);
            if (pea != null)
            {
                var rowY = BoardGeometry.GridToPixelY(0, 2, rt.Layout.Terrain);
                var gsl = Fld<Node2D>(scene, "_entityRoot").GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
                var item = gsl?.Source?.Invoke().FirstOrDefault(i => i.Kind == GroundShadowKind.Pea && i.Row == 2 && Math.Abs(i.X - (pea.X + 3f)) < 0.05f);
                Check("A: bridge Source item for the natural PEA shadow has the source anchor (mPosX+3, rowY+67) with scale 1, kind Pea",
                    item is { Kind: GroundShadowKind.Pea, Row: 2 } && item.Value.ScaleX == 1f && item.Value.ScaleY == 1f && Math.Abs(item.Value.Y - (rowY + 67f)) < 0.05f,
                    item is null ? "no matching item" : "x=" + F(item.Value.X) + " y=" + F(item.Value.Y) + " sx=" + F(item.Value.ScaleX));
                var shotX = pea.X; var shotY = pea.Y; var shotShadowY = pea.ShadowY; var shotTick = rt.Tick;
                var inPad = false;
                var g2 = 0;
                while (g2++ < 500 && !pea.Dead && rt.Projectiles.Contains(pea))
                {
                    var cx = pea.X + 3f + 10.5f;
                    inPad = OverPadCentre(cx);
                    if (inPad) break;
                    if (cx > 445f) break;
                    rt.Step();
                }
                L("A: natural PEA first seen tick=" + shotTick + " spawn=(" + F(shotX) + "," + F(shotY) + ") shadowY=" + F(shotShadowY) + "; capture tick=" + rt.Tick + " X=" + F(pea.X) + " shadowX=" + F(pea.X + 3f) + " inPad=" + inPad);
                Check("A: natural PEA advanced until its ground shadow centre lies over a LilyPad cell centre band (row2 col2/3/4)", inPad,
                    "captureX=" + F(pea.X) + " cx=" + F(pea.X + 3f + 10.5f));
                if (inPad)
                {
                    var st = await ShadowOverLilyExperimentAsync("A_pea_row2", scene, lilyHandles, new[] { 2 }, false);
                    Check("A: natural PEA shadow pixels are visible over the LilyPad in row2 (pixel A/B/C/D)", ShadowOnTop(st), StatFields(st));
                }
            }
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ B: natural SNOW_PEA, row3

    private async Task RunPartBAsync()
    {
        L("=== B: 3-1 real Battle; row3 LilyPads (2,3,4); Snow Pea top on (2,3); natural SNOW_PEA ===");
        var (scene, rt) = await BootBattleAsync("r125_b_natural_snow");
        try
        {
            Check("B: row3 is a Pool water row while row2 is the other water row", IsWaterRow(rt, 2) && IsWaterRow(rt, 3));
            var lilyHandles = new List<long>();
            foreach (var col in new[] { 2, 3, 4 })
            {
                var planted = Plant(rt, "LILY_PAD", col, 3);
                var (h, s) = ActorAtCell(rt, col, 3, true);
                Check("B: plant LILY_PAD (" + col + ",3) -> real base plant actor", planted && h != 0 && s != null && IsBasePlant(s),
                    "planted=" + planted + " h=" + h);
                if (h != 0) lilyHandles.Add(h);
            }
            var topPlanted = Plant(rt, "SNOW_PEA", 2, 3);
            var (topH, topS) = ActorAtCell(rt, 2, 3, false);
            var topActor = ActorNode(scene, topH);
            var lilyActor = lilyHandles.Count > 0 ? ActorNode(scene, lilyHandles[0]) : null;
            await Frames(2);
            Check("B: SNOW_PEA planted on top of LilyPad (2,3): non-base plant actor z=row*10=30, LilyPad z=30 unchanged",
                topPlanted && topH != 0 && topS != null && !IsBasePlant(topS) && lilyActor != null && topActor != null &&
                lilyActor.ZIndex == 30 && topActor.ZIndex == 30,
                "top=" + (topActor == null ? "null" : "z" + topActor.ZIndex) + " lily=" + (lilyActor == null ? "null" : "z" + lilyActor.ZIndex));
            if (lilyActor != null && topActor != null)
            {
                var d3 = scene.FindChild("ProjectileShadowRow_3", true, false) as CanvasItem;
                Check("B: dedicated row3 proxy z=31 is a same-parent earlier sibling of BOTH z=30 plant actors",
                    d3 != null && d3.ZIndex == 31 && d3.GetParent() == lilyActor.GetParent() &&
                    d3.GetIndex() < lilyActor.GetIndex() && d3.GetIndex() < topActor.GetIndex(),
                    "proxy=" + (d3 == null ? "null" : "z" + d3.ZIndex + "/idx" + d3.GetIndex()) + " lilyIdx=" + lilyActor.GetIndex() + " topIdx=" + topActor.GetIndex());
            }
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 730f, 3);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            Check("B: frozen Z_01 target at x=730 row3", zH != 0 && zS != null, "h=" + zH);
            BattleProjectile? snow = null;
            var guard = 0;
            for (; guard < 6000; guard++)
            {
                rt.Step();
                snow = rt.Projectiles.FirstOrDefault(p => p.ProjectileId == "SNOW_PEA");
                if (snow != null) break;
            }
            Check("B: real Snow Pea on LilyPad naturally fired a real SNOW_PEA projectile (SnowPeaProjectile) at row3",
                snow is SnowPeaProjectile && snow.Row == 3 && guard < 6000,
                snow == null ? "no projectile in " + guard + " ticks" : "type=" + snow.GetType().Name + " x=" + F(snow.X) + " guard=" + guard);
            if (snow != null)
            {
                var rowY = BoardGeometry.GridToPixelY(0, 3, rt.Layout.Terrain);
                var gsl = Fld<Node2D>(scene, "_entityRoot").GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
                var item = gsl?.Source?.Invoke().FirstOrDefault(i => i.Kind == GroundShadowKind.SnowPea && i.Row == 3 && Math.Abs(i.X - (snow.X - 1f)) < 0.06f);
                Check("B: bridge Source item for natural SNOW_PEA shadow = (mPosX-1, rowY+67) scale 1.3 kind SnowPea",
                    item is { Kind: GroundShadowKind.SnowPea, Row: 3 } && Math.Abs(item.Value.ScaleX - 1.3f) < 0.001f && Math.Abs(item.Value.ScaleY - 1.3f) < 0.001f &&
                    Math.Abs(item.Value.Y - (rowY + 67f)) < 0.05f,
                    item is null ? "no matching item" : "x=" + F(item.Value.X) + " y=" + F(item.Value.Y) + " sx=" + F(item.Value.ScaleX));
                var shotTick = rt.Tick;
                var inPad = false;
                var g2 = 0;
                while (g2++ < 500 && !snow.Dead && rt.Projectiles.Contains(snow))
                {
                    var cx = snow.X - 1f + 13.65f;
                    inPad = OverPadCentre(cx);
                    if (inPad) break;
                    if (cx > 445f) break;
                    rt.Step();
                }
                L("B: natural SNOW_PEA first seen tick=" + shotTick + " spawnX=" + F(snow.X) + "; capture tick=" + rt.Tick + " X=" + F(snow.X) + " shadowX=" + F(snow.X - 1f) + " inPad=" + inPad);
                Check("B: natural SNOW_PEA advanced until its (1.3x scaled) shadow centre lies over a LilyPad cell centre band (row3)", inPad,
                    "captureX=" + F(snow.X) + " cx=" + F(snow.X - 1f + 13.65f));
                if (inPad)
                {
                    var st = await ShadowOverLilyExperimentAsync("B_snow_row3", scene, lilyHandles, new[] { 3 }, false);
                    Check("B: natural SNOW_PEA shadow pixels are visible over the LilyPad in row3 (pixel A/B/C/D)", ShadowOnTop(st), StatFields(st));
                }
            }
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ C: FIRE_PEA manual host request over LilyPad

    private static BattleProjectile RequestProjectile(LevelRuntime rt, string id, float x, int row, float speed = 3.33f, int damage = 20)
    {
        var rowY = BoardGeometry.GridToPixelY(0, row, rt.Layout.Terrain);
        var before = rt.Projectiles.Count;
        rt.SpawnProjectile(new ActorProjectileRequest(0, id, x, rowY + 40f, row, speed, damage));
        if (rt.Projectiles.Count != before + 1) throw new InvalidOperationException("projectile request did not append " + id);
        return rt.Projectiles[^1];
    }

    private async Task RunPartCAsync()
    {
        L("=== C: 3-1 real Battle; row2 LilyPad (3,2) only; FIRE_PEA via host projectile request at x=297 ===");
        var (scene, rt) = await BootBattleAsync("r125_c_firepea");
        try
        {
            var lilyOK = Plant(rt, "LILY_PAD", 3, 2);
            var (lilyH, lilyS) = ActorAtCell(rt, 3, 2, true);
            await Frames(2);
            Check("C: LilyPad (3,2) base actor planted (no top plant) at z=20",
                lilyOK && lilyH != 0 && lilyS != null && IsBasePlant(lilyS) && ActorNode(scene, lilyH)?.ZIndex == 20,
                "lilyH=" + lilyH + " z=" + ActorNode(scene, lilyH)?.ZIndex);
            var rowY = BoardGeometry.GridToPixelY(0, 2, rt.Layout.Terrain);
            var fire = RequestProjectile(rt, "FIRE_PEA", 297f, 2, 3.33f, 40);
            Check("C: host projectile request created a real FirePeaProjectile (FIRE_PEA, row2, shadowY=rowY+67)",
                fire is FirePeaProjectile && fire.ProjectileId == "FIRE_PEA" && fire.Row == 2 &&
                Math.Abs(fire.ShadowY - (rowY + 67f)) < 0.05f && Math.Abs(fire.X - 297f) < 0.01f,
                "type=" + fire.GetType().Name + " id=" + fire.ProjectileId + " x=" + F(fire.X) + " shadowY=" + F(fire.ShadowY) + " rowY=" + rowY);
            await Frames(3);
            var firePlayer = scene.FindChildren("FirePeaProjectile_*", "", true, false).OfType<ReanimPlayer>().FirstOrDefault();
            Check("C: real FirePea visual reanim exists (FirePea/anim_all, visible) at the r116 z=44 body layer (not touched by r125)",
                firePlayer != null && firePlayer.Definition?.Name == "FirePea" && firePlayer.CurrentAnimation?.Name == "anim_all" && firePlayer.Visible && firePlayer.ZIndex == 44,
                firePlayer == null ? "no ReanimPlayer" : "def=" + firePlayer.Definition?.Name + " anim=" + firePlayer.CurrentAnimation?.Name + " z=" + firePlayer.ZIndex);
            var gsl = Fld<Node2D>(scene, "_entityRoot").GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
            var items = gsl?.Source?.Invoke().Where(i => i.Kind != GroundShadowKind.Zombie).ToList() ?? new List<GroundShadowItem>();
            var item = items.FirstOrDefault(i => i.Row == 2 && Math.Abs(i.X - 297f) < 0.05f);
            Check("C: bridge Source item for FIRE_PEA shadow uses FIREBALL style: x=mPosX+0 (297), y=rowY+67, scale 1.4, kind Pea",
                items.Count == 1 && item.Kind == GroundShadowKind.Pea && Math.Abs(item.X - 297f) < 0.05f && Math.Abs(item.Y - (rowY + 67f)) < 0.05f &&
                Math.Abs(item.ScaleX - 1.4f) < 0.001f && Math.Abs(item.ScaleY - 1.4f) < 0.001f,
                "items=" + items.Count + (items.Count > 0 ? " x=" + F(items[0].X) + " y=" + F(items[0].Y) + " sx=" + F(items[0].ScaleX) + " kind=" + items[0].Kind : ""));
            var st = await ShadowOverLilyExperimentAsync("C_firepea_row2", scene, new[] { lilyH }, new[] { 2 }, true);
            Check("C: FIRE_PEA shadow pixels are visible over the LilyPad (pixel A/B/C/D + layer isolation)", ShadowOnTop(st), StatFields(st));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ D: multiple bullets

    private async Task RunPartDAsync()
    {
        L("=== D: 3-1 real Battle; 6 LilyPads row2/3; 6 live projectiles: 2 PEA + 2 SNOW_PEA + 2 FIRE_PEA ===");
        var (scene, rt) = await BootBattleAsync("r125_d_multi");
        try
        {
            var lilyHandles = new List<long>();
            foreach (var row in new[] { 2, 3 })
            foreach (var col in new[] { 2, 3, 4 })
            {
                var ok = Plant(rt, "LILY_PAD", col, row);
                var (h, s) = ActorAtCell(rt, col, row, true);
                if (h != 0) lilyHandles.Add(h);
                Check("D: LILY_PAD (" + col + "," + row + ") planted as base actor", ok && h != 0 && s != null && IsBasePlant(s), "h=" + h);
            }
            Check("D: six LilyPad base actors in row2/3", lilyHandles.Count == 6, "count=" + lilyHandles.Count);
            var specs = new (string Id, float X, int Row)[]
            {
                ("PEA", 205f, 2), ("SNOW_PEA", 276f, 2), ("FIRE_PEA", 356f, 2),
                ("PEA", 205f, 3), ("SNOW_PEA", 276f, 3), ("FIRE_PEA", 356f, 3),
            };
            foreach (var sp in specs) RequestProjectile(rt, sp.Id, sp.X, sp.Row);
            await Frames(3);
            var projs = rt.Projectiles;
            Check("D: six live projectiles in one tick: 2 plain PeaProjectile + 2 SnowPeaProjectile + 2 FirePeaProjectile on row2 and row3",
                projs.Count == 6 &&
                projs.Count(p => p.GetType() == typeof(PeaProjectile)) == 2 &&
                projs.Count(p => p is SnowPeaProjectile) == 2 &&
                projs.Count(p => p is FirePeaProjectile) == 2 &&
                projs.Count(p => p.Row == 2) == 3 && projs.Count(p => p.Row == 3) == 3,
                "types=" + string.Join(",", projs.Select(p => p.Row + ":" + p.GetType().Name)));
            var gsl = Fld<Node2D>(scene, "_entityRoot").GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer");
            var pi = gsl?.Source?.Invoke().Where(i => i.Kind != GroundShadowKind.Zombie).ToList() ?? new List<GroundShadowItem>();
            Check("D: bridge Source lists 6 projectile shadow items (row2: 3, row3: 3; SnowPea kind=2, Pea kind=4 incl two 1.4x FIRE_PEA)",
                pi.Count == 6 && pi.Count(i => i.Row == 2) == 3 && pi.Count(i => i.Row == 3) == 3 && pi.Count(i => i.Kind == GroundShadowKind.SnowPea) == 2 &&
                pi.Count(i => i.Kind == GroundShadowKind.Pea && Math.Abs(i.ScaleX - 1.4f) < 0.001f) == 2,
                "items=" + pi.Count + " rows=[" + string.Join(",", pi.Select(i => i.Row)) + "] kinds=[" + string.Join(",", pi.Select(i => i.Kind)) + "]");
            var fp = scene.FindChildren("FirePeaProjectile_*", "", true, false).OfType<ReanimPlayer>().Count();
            Check("D: both FIRE_PEA projectiles have their real FirePea reanim at z=44", fp == 2, "firePlayers=" + fp);
            var st = await ShadowOverLilyExperimentAsync("D_multi_six", scene, lilyHandles, new[] { 2, 3 }, false);
            Check("D: all six shadows (PEA+SNOW_PEA+FIRE_PEA on both pool rows) are visible above the LilyPads", ShadowOnTop(st), StatFields(st));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ E: top plant on LilyPad + ordinary land plant

    private async Task<OrderStats> TopPlantExperimentAsync(string name, LevelScene scene, long lilyHandle, long topHandle, IReadOnlyList<int> rows)
    {
        var lily = ActorNode(scene, lilyHandle)!;
        var top = ActorNode(scene, topHandle)!;
        var both = await CaptureAsync(name + "_both");
        lily.Visible = false;
        await Frames(1);
        var noLilyBoth = await CaptureAsync(name + "_noLily_both");
        lily.Visible = true;
        await Frames(1);
        SetProjectileBodiesVisible(scene, false);
        await Frames(1);
        var s = await CaptureAsync(name + "_shadowOnPlants_only");
        var hide = ShadowLayersToHide(scene, rows);
        foreach (var l in hide) l.Visible = false;
        await Frames(1);
        var lt = await CaptureAsync(name + "_lilyAndTop_noShadow");
        top.Visible = false;
        await Frames(1);
        var lilyOnlyImg = await CaptureAsync(name + "_lilyOnly_noShadow");
        lily.Visible = false;
        await Frames(1);
        var b = await CaptureAsync(name + "_bg_noShadow");
        foreach (var h in hide) h.Visible = true;
        await Frames(1);
        var n = await CaptureAsync(name + "_shadowNoPlants_only");
        lily.Visible = true;
        top.Visible = true;
        await Frames(1);
        SetProjectileBodiesVisible(scene, true);
        await Frames(1);
        var st = Classify(s, lt, n, b);
        var ds = s.GetData(); var dlt = lt.GetData(); var dl = lilyOnlyImg.GetData(); var db = b.GetData(); var dn = n.GetData();
        var ch = st.Channels;
        if (ch > 0 && ds.Length == db.Length && dlt.Length == db.Length && dl.Length == db.Length && dn.Length == db.Length)
        {
            for (var i = 0; i + ch <= db.Length; i += ch)
            {
                if (!AnyDiff(dn, db, i, ch)) continue;
                if (AnyDiff(dlt, dl, i, ch))
                {
                    st.TopOverlap++;
                    if (MaxDiff(ds, dlt, i, ch) <= 1) st.TopHidden++; else st.TopVisible++;
                }
                if (AnyDiff(dl, db, i, ch))
                {
                    st.LilyOverlap++;
                    if (MaxDiff(ds, dlt, i, ch) <= 1) st.LilyHidden++; else st.LilyVisible++;
                }
            }
        }
        AddStat(name, st);
        L("TOPMASK " + name + " topOverlap=" + st.TopOverlap + " topVisible=" + st.TopVisible + " topHidden=" + st.TopHidden +
          " lilyOverlap=" + st.LilyOverlap + " lilyVisible=" + st.LilyVisible + " lilyHidden=" + st.LilyHidden);
        Check(name + ": shadow is visible over the (LilyPad+top plant) union (pixel A/B/C/D)", ShadowOnTop(st), StatFields(st));
        return st;
    }

    private async Task RunPartEAsync()
    {
        L("=== E: 3-1 real Battle; row2 LilyPad (3,2)+WALL_NUT top plant; land row0 WALL_NUT; manual PEA shadows ===");
        var (scene, rt) = await BootBattleAsync("r125_e_topplant");
        try
        {
            var leafOk = Plant(rt, "LILY_PAD", 3, 2);
            var (lilyH, lilyS) = ActorAtCell(rt, 3, 2, true);
            var topOk = Plant(rt, "WALL_NUT", 3, 2);
            var (topH, topS) = ActorAtCell(rt, 3, 2, false);
            var landOk = Plant(rt, "WALL_NUT", 3, 0);
            var (landH, landS) = ActorAtCell(rt, 3, 0, false);
            await Frames(2);
            Check("E: LilyPad(3,2) z=20 + WALL_NUT top plant at same cell z=20 + WALL_NUT land plant (3,0) z=0 all exist (plant z untouched)",
                leafOk && topOk && landOk && lilyH != 0 && topH != 0 && landH != 0 && topS != null && !IsBasePlant(topS) &&
                ActorNode(scene, lilyH)?.ZIndex == 20 && ActorNode(scene, topH)?.ZIndex == 20 && ActorNode(scene, landH)?.ZIndex == 0,
                "lilyZ=" + ActorNode(scene, lilyH)?.ZIndex + " topZ=" + ActorNode(scene, topH)?.ZIndex + " landZ=" + ActorNode(scene, landH)?.ZIndex);
            RequestProjectile(rt, "PEA", 300f, 2);
            RequestProjectile(rt, "PEA", 300f, 0);
            await Frames(3);
            var topSt = await TopPlantExperimentAsync("E_wallnut_top_row2", scene, lilyH, topH, new[] { 2 });
            if (topSt.TopOverlap > 0)
            {
                Check("E: the row*10+1 shadow also paints ON TOP of the LilyPad's WALL_NUT top plant (same +0 plant slot as LilyPad) - measured consequence of the uniform rule",
                    topSt.TopVisible * 5 >= topSt.TopOverlap * 4 && topSt.TopVisible > topSt.TopHidden, "topOverlap=" + topSt.TopOverlap + " topVisible=" + topSt.TopVisible + " topHidden=" + topSt.TopHidden);
            }
            else
            {
                L("E: WALL_NUT top-plant silhouette does not reach the shadow strip at this geometry; slot order still says shadow z=21 > plant z=20 (both share row*10)");
            }
            var landSt = await ShadowOverLilyExperimentAsync("E_land_wallnut_row0", scene, new[] { landH }, new[] { 0 }, false);
            Check("E: uniform rule on a LAND row: with no plant the shadow is unchanged; where a z=0 WALL_NUT covers the row0 shadow strip the shadow paints above it too",
                landSt.Overlap == 0 || ShadowOnTop(landSt), "landOverlap=" + landSt.Overlap + " landVisible=" + landSt.Visible + " landHidden=" + landSt.Hidden);
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ F: same-z zombie and +1 splash stay above the shadow

    private async Task RunPartFAsync()
    {
        L("=== F: 3-1 real Battle; row2 LilyPad (3,2); frozen Z_01 at x=255; manual PEA x=297: does the same-z zombie still cover the shadow? ===");
        var (scene, rt) = await BootBattleAsync("r125_f_cover");
        try
        {
            var lilyOK = Plant(rt, "LILY_PAD", 3, 2);
            var (lilyH, lilyS) = ActorAtCell(rt, 3, 2, true);
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 255f, 2);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            await Frames(2);
            var zActor = ActorNode(scene, zH);
            var d2 = scene.FindChild("ProjectileShadowRow_2", true, false) as CanvasItem;
            Check("F: frozen Z_01 actor z=row*10+1=21 ties the projectile shadow proxy z=21, and the proxy is its earlier same-parent EntityLayer sibling (equal z -> actor paints after)",
                lilyOK && zActor != null && zS != null && zActor.ZIndex == 21 && d2 != null && d2.ZIndex == 21 &&
                d2.GetParent() == zActor.GetParent() && d2.GetIndex() < zActor.GetIndex(),
                "z=" + zActor?.ZIndex + " proxyIdx=" + d2?.GetIndex() + " zIdx=" + zActor?.GetIndex());
            if (zActor != null)
            {
                RequestProjectile(rt, "PEA", 297f, 2);
                await Frames(3);
                SetProjectileBodiesVisible(scene, false);
                await Frames(1);
                var both = await CaptureAsync("F_zombie_cover_both");
                zActor.Visible = false;
                await Frames(1);
                var noZombie = await CaptureAsync("F_zombie_cover_noZombie");
                zActor.Visible = true;
                await Frames(1);
                var hide = ShadowLayersToHide(scene, new[] { 2 });
                foreach (var l in hide) l.Visible = false;
                await Frames(1);
                var zombieOnly = await CaptureAsync("F_zombie_cover_zombieOnly");
                zActor.Visible = false;
                await Frames(1);
                var bg = await CaptureAsync("F_zombie_cover_bg");
                zActor.Visible = true;
                foreach (var l in hide) l.Visible = true;
                await Frames(1);
                SetProjectileBodiesVisible(scene, true);
                await Frames(1);
                var da = both.GetData(); var dnz = noZombie.GetData(); var dz = zombieOnly.GetData(); var dbg = bg.GetData();
                var w = bg.GetWidth(); var h = bg.GetHeight(); var ch = dbg.Length / (w * h);
                int overlap = 0, zombieOnTop = 0, shadowInfluences = 0, equalsNoZombie = 0;
                if (ch > 0 && da.Length == dbg.Length && dnz.Length == dbg.Length && dz.Length == dbg.Length)
                {
                    for (var i = 0; i + ch <= dbg.Length; i += ch)
                    {
                        var zombiePaints = AnyDiff(dz, dbg, i, ch);
                        var shadowPaints = AnyDiff(dnz, dbg, i, ch);
                        if (!zombiePaints || !shadowPaints) continue;
                        overlap++;
                        if (MaxDiff(da, dz, i, ch) <= 1) zombieOnTop++; else shadowInfluences++;
                        if (MaxDiff(da, dnz, i, ch) <= 1) equalsNoZombie++;
                    }
                }
                L("ZOMBIE_OVER_SHADOW overlap=" + overlap + " zombieOnTop=" + zombieOnTop + " shadowInfluences=" + shadowInfluences + " equalsNoZombie=" + equalsNoZombie);
                Check("F: the same-z Z_01 still paints ON TOP of the projectile shadow (its final pixels equal the no-shadow zombie capture on the overlapping silhouette; shadow does not cover the zombie)",
                    overlap > 0 && zombieOnTop > shadowInfluences && zombieOnTop * 2 >= overlap,
                    "overlap=" + overlap + " zombieOnTop=" + zombieOnTop + " shadowInfluences=" + shadowInfluences + " equalsNoZombie=" + equalsNoZombie);
            }
            rt.RequestSplash(700f, 330f, 2 * 10 + 1, 1f, 1f);
            await Frames(3);
            var splash = scene.FindChildren("Splash_*", "", true, false).OfType<ReanimPlayer>().LastOrDefault();
            var entityLayer = Fld<Node2D>(scene, "_entityLayer");
            var entityRoot = Fld<Node2D>(scene, "_entityRoot");
            Check("F: a +1 PoolSplash reanim (z=row*10+1=21) is a direct EntityRoot child added AFTER EntityLayer, so at equal z its tree order is after (on top of) the shadow proxy - unchanged",
                splash != null && splash.ZIndex == 21 && splash.GetParent() == entityRoot && splash.GetIndex() > entityLayer.GetIndex(),
                splash == null ? "no Splash node" : "z=" + splash.ZIndex + " idx=" + splash.GetIndex() + " entityLayerIdx=" + entityLayer.GetIndex());
        }
        finally { scene.QueueFree(); await Frames(3); }
    }
}
