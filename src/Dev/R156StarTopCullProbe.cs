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
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R156 F: real-window pin for the StarProjectile top recycle. A real LevelScene 4-9
/// battle spawns a real P_30 Starfruit; its real upward STAR stays in the runtime/render pool
/// through Y&lt;40 down to Y&lt;-80 and is only removed after its centre is far above the viewport.</summary>
public partial class R156StarTopCullProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r156-star";
    private string _tag = "r156star";
    private int _pass, _fail;
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private void Check(string n, bool ok, string d = "") { if (ok) _pass++; else _fail++; var l = (ok ? "R156T PASS " : "R156T FAIL ") + n + (d.Length > 0 ? " | " + d : ""); GD.Print(l); if (!ok) GD.PrintErr(l); }
    private async Task<Image> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
        var p = Path.Combine(_outDir, name);
        GD.Print($"R156T SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={img.SavePng(p)}");
        return img;
    }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]); else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..]; }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R156T ABORT: real window required"); GetTree().Quit(2); return; }
        _ = RunAsync();
    }
    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0;
            MenuSettings.EnsureLoaded();
            GD.Print($"R156T START tag={_tag} viewport={GetViewport().GetVisibleRect().Size} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures}");
            var data = PVZGodotZP.Data.GameDataLoader.LoadEmbedded();
            var prof = Path.Combine(_outDir, "r156t_profile.json");
            var payload = new Dictionary<string, object?>
            {
                ["Name"] = "r156star", ["Language"] = "en", ["Level"] = 49,
                ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(),
                ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 5000
            };
            File.WriteAllText(prof, JsonSerializer.Serialize(payload));
            OS.SetEnvironment("PVZ_PROFILE_PATH", prof);
            var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", BF)!.SetValue(scene, "4-9");
            AddChild(scene);
            await Frames(5);
            var rt = Fld<LevelRuntime>(scene, "_runtime");
            var bridge = (ActorSceneBridge)Fld<IActorSceneBridge>(scene, "_bridge");
            if (rt.Phase == LevelPhase.Intro) rt.SkipIntro();
            await Frames(2);
            if (rt.Phase == LevelPhase.Chooser)
            {
                var picks = rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();
                typeof(LevelScene).GetMethod("ConfirmChooser", BF, null, new[] { typeof(IReadOnlyList<string>) }, null)!.Invoke(scene, new object[] { picks });
                typeof(LevelScene).GetMethod("AdvanceChooserForTest", BF)!.Invoke(scene, new object[] { 200 });
            }
            var guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 5000) rt.Step();
            await Frames(3);
            Check("real LevelScene 4-9 battle (Fog) is active", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Fog, $"phase={rt.Phase} terrain={rt.Plan.Terrain} level={rt.Plan.Id}");

            var terrain = rt.Plan.Terrain; var row = 0;
            var sx = (float)BoardGeometry.GridToPixelX(3);
            var sy = (float)BoardGeometry.GridToPixelY(3, row, terrain);
            var sh = bridge.Spawn(new ActorSpawnRequest("P_30", sx, sy, row, true, false, string.Empty, Array.Empty<string>()));
            var st = bridge.TryGetActorState(sh.Id);
            var zh = bridge.Spawn(new ActorSpawnRequest("Z_01", sx - 240f, 0f, row, false, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            if (st is null) throw new Exception("P_30 state missing");
            st.AttackCooldown = 1;
            for (var i = 0; i < 50 && !rt.Projectiles.OfType<StarProjectile>().Any(s => s.VelocityY < -1f); i++) rt.Step();
            await Frames(2);
            var ups = rt.Projectiles.OfType<StarProjectile>().Where(s => s.VelocityX == 0f && s.VelocityY < -3f).ToArray();
            Check("real P_30 fires the real upward STAR (vx=0, vy=-3.33, motion=Star)", ups.Length == 1 && MathF.Abs(ups[0].VelocityY + 3.33f) < 0.01f && ups[0].Motion == ProjectileMotionKind.Star,
                $"stars={rt.Projectiles.OfType<StarProjectile>().Count()} up={ups.Length} {(ups.Length > 0 ? $"y={ups[0].Y:F2} vy={ups[0].VelocityY:F3}" : "")}");
            if (ups.Length == 0) { Check("upward star found", false); return; }
            var up = ups[0];
            var upId = up.Id;
            var stars = rt.Projectiles.OfType<StarProjectile>().ToArray();
            await Shot("star_volley_at_spawn");

            int firstBelow40Tick = -1, firstBelow79Tick = -1, removeTick = -1;
            float firstBelow40Y = 0f, firstBelow79Y = 0f, lastAliveY = up.Y, removedAtY = 0f;
            bool sawBelow40Visible = false, sawBelow79Visible = false, shotBelow40 = false, shotNearTop = false;
            var step = 0;
            while (step++ < 800)
            {
                rt.Step();
                var live = rt.Projectiles.Contains(up);
                if (!live) { removeTick = step; removedAtY = up.Y; break; }
                lastAliveY = up.Y;
                if (up.Y < 40f && firstBelow40Tick < 0) { firstBelow40Tick = step; firstBelow40Y = up.Y; sawBelow40Visible = true; }
                if (up.Y < -79f && firstBelow79Tick < 0) { firstBelow79Tick = step; firstBelow79Y = up.Y; sawBelow79Visible = true; }
                if (!shotBelow40 && up.Y < 38f && up.Y > 5f)
                {
                    shotBelow40 = true;
                    GD.Print($"R156T STAR below40 screenshot tick={step} id={upId} x={up.X:F1} y={up.Y:F1} stillInPool={live}");
                    await Shot("star_below_y40_still_visible");
                }
                if (!shotNearTop && up.Y < 15f && up.Y > -20f)
                {
                    shotNearTop = true;
                    GD.Print($"R156T STAR nearTop screenshot tick={step} id={upId} x={up.X:F1} y={up.Y:F1} stillInPool={live}");
                    await Shot("star_near_top_still_visible");
                }
            }
            GD.Print($"R156T CULL tag={_tag} starId={upId} startY={firstBelow40Y:F2} firstBelow40Tick={firstBelow40Tick} yBelow40={firstBelow40Y:F2} firstBelow79Tick={firstBelow79Tick} yBelow79={firstBelow79Y:F2} lastAliveY={lastAliveY:F2} removeTick={removeTick} removedAtY={removedAtY:F2} steps={step}");
            Check("STAR at Y<40 (old hard-cull threshold) is still alive in the real runtime pool and captured on screen", sawBelow40Visible && shotBelow40 && firstBelow40Tick > 0 && firstBelow40Y < 40f, $"tick={firstBelow40Tick} y={firstBelow40Y:F2}");
            Check("STAR remains alive through the whole visible top band and is removed only on the step its centre passes below Y=-80", removeTick > 0 && lastAliveY >= -80f && removedAtY < -80f && removedAtY > -90f, $"lastAliveTick={removeTick - 1} lastAliveY={lastAliveY:F2} removedAtY={removedAtY:F2} removeTick={removeTick} (old Y<40 would have removed near y=36.7)");
            GD.Print($"R156T OTHER volley={stars.Length} remainingStars={rt.Projectiles.OfType<StarProjectile>().Count()} (other directions are outside this top-cull pin)");
            Check("real window screenshot captured at the old-cull Y<40 band with the star still in the pool", shotBelow40, $"shotBelow40={shotBelow40}");
        }
        catch (Exception e) { _fail++; GD.Print("R156T EXCEPTION " + e); }
        GD.Print($"R156T SUMMARY tag={_tag} pass={_pass} fail={_fail}");
        await Frames(2);
        GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }
}
