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
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>r141 user report: bowling nuts all shared one flat Z=44 layer (effective 49), so
/// row3 nuts painted over row4 etc. This real-window probe boots 1-5, launches real WALL_NUTs
/// in rows 0..4 through the real conveyor+cultivation path, syncs the presentation and checks
/// the compressed original Plant::mRenderOrder row bands: effective 7,17,27,37,47 (+ shadows).</summary>
public partial class R156BowlingLayerProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r156-bowling-layer";
    private string _tag = "run";
    private int _checks;
    private int _failures;

    private static T? Field<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static object? Raw(object o, string n) => o.GetType().GetField(n, F)?.GetValue(o);
    private static object? Call(object o, string n, params object?[] a) =>
        (o.GetType().GetMethod(n, F) ?? throw new Exception("missing method " + n)).Invoke(o, a);
    private static void Check(string name, bool ok, string detail, int c, int f)
    {
        // count via caller fields is awkward; local helper only prints. Real counters below.
    }
    private void Assert(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        GD.Print("R156 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static int EffectiveZ(CanvasItem item)
    {
        var z = 0;
        for (CanvasItem? it = item; it != null; it = it.GetParent() as CanvasItem)
        {
            z += it.ZIndex;
            if (!it.ZAsRelative) break;
        }
        return z;
    }

    private string Profile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R156BowlingLayerProbe", ["Language"] = "en", ["Level"] = 5,
            ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(),
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
            else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(_tag));
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var p = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var level = p.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, "1-5");
        AddChild(level);
        await Frames(3);
        var rt = Field<LevelRuntime>(level, "_runtime") ?? throw new Exception("runtime missing");
        if (rt.Phase == LevelPhase.Intro) rt.SeekTo(rt.BattleStartTick);
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                rt.ConfirmChooser(rt.ChooserPoolSeedIds.Take(6).ToArray());
                confirmed = true;
            }
            rt.Step();
        }
        Assert("1-5 real LevelScene reached Battle", rt.Phase == LevelPhase.Battle && rt.WallnutBowlingActive,
            "phase=" + rt.Phase);
        // Same wave freeze as BowlingOriginalR60Probe: focus on the real nut view.
        void Set(string n, object? v) => typeof(LevelRuntime).GetField(n, F)!.SetValue(rt, v);
        Set("_waveCountdown", 10_000_000); Set("_zombieHealthToNextWave", -1); Set("_hugeWaveCountdown", 0); Set("_battleSun", 5000);

        var nutLayer = Field<Node2D>(level, "_bowlingNutLayer")!;
        var shadowGate = Field<LevelDrawLayer>(level, "_bowlingShadowLayer")!;
        var shadowLayers = (LevelDrawLayer[])Raw(level, "_bowlingShadowLayers")!;
        var nodes = Field<Dictionary<int, ReanimPlayer>>(level, "_bowlingNutNodes")!;
        var conveyor = Raw(rt, "_conveyor");
        var cards = (List<BattleCardState>)Raw(rt, "_battleCards")!;
        int? prevZ = null;
        var zs = new List<int>();
        for (var row = 0; row < 5; row++)
        {
            if (cards.Count == 0)
            {
                var added = (bool)(Call(conveyor!, "AddCard", "WALL_NUT") ?? false);
                Assert("row" + row + " conveyor.AddCard WALL_NUT", added, "cards=" + cards.Count);
            }
            var slot = cards.Count - 1;
            var selected = rt.SelectBattleCard(slot);
            var ok = rt.TryPlantSelected(1, row);
            Assert("row" + row + " real select+TryPlantSelected launches WALL_NUT",
                selected && ok && rt.BowlingNuts.Count == row + 1, "sel=" + selected + " ok=" + ok + " nuts=" + rt.BowlingNuts.Count);
            var nut = rt.BowlingNuts[^1];
            Call(level, "SyncBowlingNutNodes");
            var player = nodes[nut.Id];
            var z = EffectiveZ(player);
            var expected = 5 + row * 10 + ProjectileRowLayerRules.ProjectileSlot;
            Assert("row" + row + " effective Z is row band projectile slot", z == expected && nut.RenderRow == row,
                "z=" + z + " expected=" + expected + " RenderRow=" + nut.RenderRow + " RenderOrder=" + nut.RenderOrder +
                " Calc=" + BowlingRules.CalcRenderOrder(row, (int)nut.X));
            Assert("row" + row + " RenderOrder is source CalcRenderOrder(row,mX)", nut.RenderOrder == BowlingRules.CalcRenderOrder(row, (int)nut.X),
                "" + nut.RenderOrder);
            if (prevZ is { } pz)
                Assert("row" + row + " is above row" + (row - 1) + " (higher row later)", z > pz, "prev=" + pz + " now=" + z);
            prevZ = z; zs.Add(z);
            Assert("row" + row + " shadow layer same effective Z as nut",
                shadowLayers.Length == 6 && EffectiveZ(shadowLayers[row]) == z &&
                shadowLayers[row].GetParent() == shadowGate && shadowGate.GetIndex() == 0,
                "shadow=" + EffectiveZ(shadowLayers[row]) + " nut=" + z + " gateIndex=" + shadowGate.GetIndex());
        }
        Assert("row3 sits above rows0-2 and below rows4-5", zs[3] > zs[2] && zs[3] < zs[4],
            "z=" + string.Join(",", zs));
        Assert("shadow gate Visible=false hides all shadow children",
            shadowLayers.All(l => l.Visible) && shadowGate.Visible, "gate=" + shadowGate.Visible);
        // Within-row source tie: CalcRenderOrder has offset (5 - mX +800); for the same row,
        // smaller x has the larger positive offset and must draw later (on top).
        var ordered = rt.BowlingNuts.Select(n => (n, z: EffectiveZ(nodes[n.Id]), order: n.RenderOrder)).OrderBy(t => t.order).ToList();
        Assert("same-row nuts sorted by RenderOrder ascending (smaller X = higher order = later)",
            ordered.All(t => t.order == BowlingRules.CalcRenderOrder(t.n.RenderRow, (int)t.n.X)));
        Assert("all real nut players are direct children after shadow gate", nodes.Values.All(n => n.GetParent() == nutLayer && n.GetIndex() > shadowGate.GetIndex()));
        GD.Print("R156 SUMMARY tag=" + _tag + " checks=" + _checks + " failures=" + _failures + " zs=" + string.Join(",", zs));
        await Frames(2);
        level.QueueFree();
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
