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
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R156 real-window Magnet-shroom absorbed-item display probe.</summary>
public partial class R156MagnetProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r156-magnet"; private string _tag = "r156m"; private int _pass, _fail;
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", BF)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private void Check(string n, bool ok, string d = "") { if (ok) _pass++; else _fail++; var l = (ok ? "R156M PASS " : "R156M FAIL ") + n + (d.Length > 0 ? " | " + d : ""); GD.Print(l); if (!ok) GD.PrintErr(l); }
    private async Task<Image> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Frames(1);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
        var p = Path.Combine(_outDir, _tag + "_" + name + ".png");
        GD.Print($"R156M SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={img.SavePng(p)}");
        return img;
    }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]); else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..]; }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R156M ABORT: real window required"); GetTree().Quit(2); return; }
        _ = RunAsync();
    }
    private static Sprite2D? ItemNode(Actor magActor)
    {
        var field = typeof(PlantActor).GetField("_magnetItemVisuals", BF)!.GetValue(magActor)!;
        foreach (var mv in (IEnumerable)field)
        {
            var node = mv.GetType().GetField("Node", BF)?.GetValue(mv) as Sprite2D;
            if (node != null && GodotObject.IsInstanceValid(node)) return node;
        }
        return null;
    }
    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0; MenuSettings.EnsureLoaded();
            GD.Print($"R156M START tag={_tag} viewport={GetViewport().GetVisibleRect().Size} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9}");
            var data = PVZGodotZP.Data.GameDataLoader.LoadEmbedded(); var prof = Path.Combine(_outDir, "r156m_profile.json");
            var payload = new Dictionary<string, object?> { ["Name"] = "r156magnet", ["Language"] = "en", ["Level"] = 21, ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(), ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 5000 };
            File.WriteAllText(prof, JsonSerializer.Serialize(payload)); OS.SetEnvironment("PVZ_PROFILE_PATH", prof);
            var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", BF)!.SetValue(scene, "2-1"); AddChild(scene); await Frames(5);
            var rt = Fld<LevelRuntime>(scene, "_runtime"); var bridge = (ActorSceneBridge)Fld<IActorSceneBridge>(scene, "_bridge");
            if (rt.Phase == LevelPhase.Intro) rt.SkipIntro(); await Frames(2);
            if (rt.Phase == LevelPhase.Chooser)
            {
                var picks = rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();
                typeof(LevelScene).GetMethod("ConfirmChooser", BF, null, new[] { typeof(IReadOnlyList<string>) }, null)!.Invoke(scene, new object[] { picks });
                typeof(LevelScene).GetMethod("AdvanceChooserForTest", BF)!.Invoke(scene, new object[] { 200 });
            }
            var guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 5000) rt.Step(); await Frames(3);
            var terrain = rt.Plan.Terrain; var row = 1;
            var mx = (float)BoardGeometry.GridToPixelX(4); var my = (float)BoardGeometry.GridToPixelY(4, row, terrain);
            var mh = bridge.Spawn(new ActorSpawnRequest("P_32", mx, my, row, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var mag = NodeFor(rt, mh.Id); var st = mag?.State; if (mag is null || st is null) throw new Exception("magnet missing");
            var comp = st.GetComponent<MagnetShroomComponent>()!;
            // bucket zombie at distance, let MagnetShroom naturally target + suck it.
            var zh = bridge.Spawn(new ActorSpawnRequest("Z_03", 470f, BoardGeometry.GetZombiePosYBasedOnRow(470f, row, terrain), row, false, false, string.Empty, Array.Empty<string>()));
            var zst = bridge.TryGetActorState(zh.Id)!;
            var zActor = NodeFor(rt, zh.Id)!;
            await Frames(2);
            rt.Step(); await Frames(2);
            var item = comp.Items[0];
            GD.Print($"R156M BUCKET after1 state={st.State} timer={st.StateTimer} item={item.ItemType} pos=({item.PosX:F1},{item.PosY:F1}) dest=({item.DestOffsetX:F1},{item.DestOffsetY:F1}) actor=({mag.Position.X:F1},{mag.Position.Y:F1}) helm={zst.HelmetHealth}/{zst.HelmetType}");
            Check("real MagnetShroom naturally sucks full bucket (Pail1) into slot0", st.State == MagnetShroomComponent.StateSucking && item.ItemType == MagnetItemType.Pail1 && zst.HelmetHealth == 0, $"state={st.State} item={item.ItemType} helm={zst.HelmetHealth}");
            var node = ItemNode(mag);
            Check("bucket item Sprite2D exists, visible, has texture, is a child of the MagnetShroom actor root", node is { Visible: true, Texture: not null } && node.GetParent() == mag, $"node={(node == null ? "null" : $"vis={node.Visible} tex={node.Texture?.GetWidth()}x{node.Texture?.GetHeight()} pos={node.Position} scale={node.Scale} z={node.ZIndex} parent={node.GetParent()?.Name}")}");
            int steps = 0;
            while (steps < 300)
            {
                var dx = st.X + item.DestOffsetX - item.PosX; var dy = st.Y + item.DestOffsetY - item.PosY;
                if (MathF.Sqrt(dx * dx + dy * dy) <= 20.01f) break;
                rt.Step(); steps++;
            }
            await Frames(2);
            GD.Print($"R156M BUCKET arrived afterSteps={steps} state={st.State} item={item.ItemType} pos=({item.PosX:F2},{item.PosY:F2}) actor=({st.X:F1},{st.Y:F1}) nodePos=({node?.Position.X:F2},{node?.Position.Y:F2}) nodeGlobal=({node?.GlobalPosition.X:F2},{node?.GlobalPosition.Y:F2}) visible={node?.Visible} tex={(node?.Texture == null ? "null" : node.Texture.GetWidth() + "x" + node.Texture.GetHeight())}");
            var arrived = await Shot("magnet_bucket_arrived_at_head");
            Check("bucket reached the MagnetShroom head destination (local dest offset ~ (25,20)) and its visual node is still visible at that spot",
                MathF.Abs(item.PosX - (st.X + item.DestOffsetX)) <= 20.01f && node is { Visible: true } && node.Position.X < 100 && node.Position.Y < 100,
                $"pos=({item.PosX:F1},{item.PosY:F1}) dest=({st.X + item.DestOffsetX:F1},{st.Y + item.DestOffsetY:F1}) nodePos=({node?.Position})");
            // Pixel proof: remove item, step once to hide it, compare screenshots in actor-local ROI.
            var roi = new Rect2I((int)(st.X - 10), (int)(st.Y - 50), 140, 160);
            var before = arrived;
            item.ItemType = MagnetItemType.None; rt.Step(); await Frames(2);
            var after = await Shot("magnet_bucket_removed_control");
            int diff = 0, minX = 9999, minY = 9999, maxX = -1, maxY = -1;
            for (var y = roi.Position.Y; y < roi.End.Y && y < before.GetHeight(); y++)
                for (var x = roi.Position.X; x < roi.End.X && x < before.GetWidth(); x++)
                {
                    var a = before.GetPixel(x, y); var b = after.GetPixel(x, y);
                    if (MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B) > 0.08f) { diff++; minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y); }
                }
            Check("bucket is actually drawn in the real window screenshot at the head (pixel diff when removed)", diff > 20, $"diffPixels={diff} roi={roi} bbox=({minX},{minY})-({maxX},{maxY})");
            // All magnet item types/statuses: force slot0 at head and verify node texture/region/scale/visibility.
            st.State = MagnetShroomComponent.StateCharging; st.StateTimer = 1000000;
            item.DestOffsetX = 20; item.DestOffsetY = 20;
            var types = new[] { 1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,21 };
            var log = new List<string>(); var bad = new List<string>();
            foreach (var k in types)
            {
                item.ItemType = k; item.PosX = st.X + 20; item.PosY = st.Y + 20;
                rt.Step(); await Frames(1);
                var n = ItemNode(mag);
                var ok = n is { Visible: true, Texture: not null } && n.Position.X < 100;
                log.Add($"{k}:{(n?.Texture == null ? "null" : n.Texture.GetWidth() + "x" + n.Texture.GetHeight())} reg={(n?.RegionEnabled == true ? n.RegionRect.ToString() : "-")} sc={n?.Scale.X}");
                if (!ok) bad.Add(k.ToString());
                if (k is 1 or 4 or 7 or 10 or 13 or 14 or 17 or 21) await Shot("magnet_item_type_" + k);
            }
            Check("all 18 absorbable MagnetItemType values (pail1-3, football1-3, door1-3, pogo1-3, jack, ladder1-3/placed, pickaxe) resolve a visible sprite at the head", bad.Count == 0, $"bad=[{string.Join(",", bad)}] log=[{string.Join(";", log)}]");
        }
        catch (Exception e) { _fail++; GD.Print("R156M EXCEPTION " + e); }
        GD.Print($"R156M SUMMARY tag={_tag} pass={_pass} fail={_fail}");
        await Frames(2); GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }
}
