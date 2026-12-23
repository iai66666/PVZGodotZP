using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>r115 real-window 1-8 chooser screenshot probe (4:3/16:9 x HD off/on).</summary>
public partial class R115SeedPacketVisualProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r115-seed";
    private string _tag = "1-8";
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "") { if (ok) _passed++; else _failed++; GD.Print((ok ? "R115 SEED PASS " : "R115 SEED FAIL ") + name + " detail=" + detail); }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs()) { if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..]; else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..]; }
        _outDir = Path.GetFullPath(_outDir); _ = RunAsync();
    }
    private string WriteProfile()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?> { ["Name"] = "R115SeedChooser", ["Language"] = "zh-Hans", ["Level"] = 8, ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0 };
        var dir = Path.Combine(_outDir, "profiles"); Directory.CreateDirectory(dir); var path = Path.Combine(dir, "profile_1_8.json"); File.WriteAllText(path, JsonSerializer.Serialize(payload)); return path;
    }
    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale = 0.0; GetTree().Paused = false;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile());
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "1-8");
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            var guard = 0; while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("1-8 enters chooser", rt.Phase == LevelPhase.Chooser, $"phase={rt.Phase} tick={rt.Tick} pool={rt.ChooserPoolSeedIds.Count} required={rt.ChooserRequiredCount}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("no viewport image");
            var path = Path.Combine(_outDir, _tag + "_chooser_1-8.png"); var err = image.SavePng(path);
            Check("capture 1-8 chooser", err == Error.Ok && System.IO.File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()} err={err}");
            var renderer = (RuntimeSeedPacketRenderer)typeof(LevelScene).GetField("_packetRenderer", Flags)!.GetValue(scene)!;
            var canvas = new ChooserProbeCanvas { Position = Vector2.Zero, Size = new Vector2(800, 600), MouseFilter = Control.MouseFilterEnum.Ignore, Renderer = renderer };
            AddChild(canvas); await Frames(3);
            GD.Print("R115 SEED SOURCES " + string.Join(",", canvas.Sources));
            Check("CHOMPER reanim", canvas.SourceOf("CHOMPER") == "reanim", canvas.SourceOf("CHOMPER"));
            Check("HYPNO_SHROOM reanim", canvas.SourceOf("HYPNO_SHROOM") == "reanim", canvas.SourceOf("HYPNO_SHROOM"));
            Check("POTATO_MINE reanim", canvas.SourceOf("POTATO_MINE") == "reanim", canvas.SourceOf("POTATO_MINE"));
            Check("SUNFLOWER reanim", canvas.SourceOf("SUNFLOWER") == "reanim", canvas.SourceOf("SUNFLOWER"));
            Check("r139 TALL_NUT uses the fitted cached reanim layout (not the sheet)", canvas.SourceOf("TALL_NUT") == "reanim", canvas.SourceOf("TALL_NUT"));
        }
        catch (Exception ex) { _failed++; GD.PrintErr("R115 SEED EXCEPTION " + ex); }
        finally { Engine.TimeScale = 1.0; if (scene != null) { scene.QueueFree(); await Frames(2); } GD.Print($"R115 SEED SUMMARY tag={_tag} pass={_passed} fail={_failed}"); GetTree().Quit(_failed == 0 ? 0 : 1); }
    }
    private sealed partial class ChooserProbeCanvas : Control
    {
        public RuntimeSeedPacketRenderer Renderer = null!;
        public readonly List<string> Sources = new();
        public override void _Draw()
        {
            Sources.Clear();
            foreach (var id in new[] { "CHOMPER", "HYPNO_SHROOM", "POTATO_MINE", "SUNFLOWER", "TALL_NUT" })
            {
                Renderer.Draw(this, id, new Vector2(40, 300), 1f, SeedPacketStyle.Normal, null);
                Sources.Add(id + ":" + Renderer.LastIllustrationSource);
            }
        }
        public string SourceOf(string id) => Sources.FirstOrDefault(s => s.StartsWith(id + ":", StringComparison.Ordinal))?.Split(':', 2)[1] ?? "?";
    }
}
