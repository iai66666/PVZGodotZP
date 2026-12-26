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
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R156 real-window Cattail probe: (1) health label is anchored to the actor root and
/// stays at the same world position through anim_shooting/tail swing and homing spike flight;
/// (2) the real CATTAIL_SPIKE screen draw rotation follows atan2(vy,vx) (right texture,y-down),
/// capturing an upward and a downward tracking spike.</summary>
public partial class R156CattailProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r156-cattail";
    private string _tag = "r156c";
    private int _pass, _fail;
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", BF)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private void Check(string n, bool ok, string d = "") { if (ok) _pass++; else _fail++; var l = (ok ? "R156C PASS " : "R156C FAIL ") + n + (d.Length > 0 ? " | " + d : ""); GD.Print(l); if (!ok) GD.PrintErr(l); }
    private async Task<Image> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Frames(1);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
        var p = Path.Combine(_outDir, _tag + "_" + name + ".png");
        GD.Print($"R156C SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={img.SavePng(p)}");
        return img;
    }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]); else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..]; }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R156C ABORT: real window required"); GetTree().Quit(2); return; }
        _ = RunAsync();
    }
    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0;
            MenuSettings.EnsureLoaded();
            GD.Print($"R156C START tag={_tag} viewport={GetViewport().GetVisibleRect().Size} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9}");
            var data = PVZGodotZP.Data.GameDataLoader.LoadEmbedded();
            var prof = Path.Combine(_outDir, "r156c_profile.json");
            var payload = new Dictionary<string, object?>
            {
                ["Name"] = "r156cattail", ["Language"] = "en", ["Level"] = 21,
                ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(),
                ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 5000
            };
            File.WriteAllText(prof, JsonSerializer.Serialize(payload)); OS.SetEnvironment("PVZ_PROFILE_PATH", prof);
            var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", BF)!.SetValue(scene, "3-1");
            AddChild(scene); await Frames(5);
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
            scene.SetPlantHealthDisplayEnabled(true);
            await Frames(2);

            var terrain = rt.Plan.Terrain; var catRow = 2;
            var cx = (float)BoardGeometry.GridToPixelX(1); var cy = (float)BoardGeometry.GridToPixelY(1, catRow, terrain);
            var ch = bridge.Spawn(new ActorSpawnRequest("P_44", cx, cy, catRow, true, false, string.Empty, Array.Empty<string>()));
            var targetUp = bridge.Spawn(new ActorSpawnRequest("Z_01", 430f, BoardGeometry.GetZombiePosYBasedOnRow(430f, 0, terrain), 0, false, false, string.Empty, Array.Empty<string>()));
            await Frames(3);
            var catNode = NodeFor(rt, ch.Id); var catState = catNode?.State;
            Check("real 3-1 battle spawned P_44 CATTAIL and enabled plant health display", catNode is PlantActor && catState is { IsAlive: true } && catState.Definition.LegacyId == "CATTAIL" && scene.PlantHealthDisplayEnabled,
                $"node={catNode?.GetType().Name} legacy={catState?.Definition.LegacyId} hp={catState?.Health}/{catState?.MaxHealth}");
            if (catNode is null || catState is null) return;
            catNode.RefreshHealthOverlay();
            await Frames(2);
            var label = catNode.HealthOverlay;
            Check("Cattail health label exists in its row layer and is visible", label != null && catNode.HealthOverlayVisible && label.Visible,
                $"label={label != null} visible={catNode.HealthOverlayVisible} text='{catNode.HealthOverlayText}' pos={label?.Position}");
            if (label is null) return;
            var idlePos = label.Position; var idleCenter = label.Position + label.InkCenterLocal; var idleState = new Vector2(catState.X, catState.Y);
            await Shot("cattail_idle_health_label");

            // Attack with the real shooter + real homing projectile.
            catState.AttackCooldown = 1;
            var posLog = new List<(int Tick, Vector2 Pos, bool Shot, string Anim, int Spikes, float SpikeAngle)>();
            Vector2 firstShotPos = idlePos; var maxDrift = 0f; float maxAbsStateDrift = 0f;
            HomingSpikeProjectile? upSpike = null; float upAngle = 0f; float upVy = 0f; float upVx = 0f; string upShotName = "";
            bool shotShootingShot = false;
            for (var i = 0; i < 220; i++)
            {
                if (i > 0) rt.Step();
                catNode.RefreshHealthOverlay();
                var spikes = rt.Projectiles.OfType<HomingSpikeProjectile>().ToArray();
                if (spikes.Length > 0)
                {
                    var s = spikes[0];
                    if (upSpike is null && s.VelocityY < -0.4f) { upSpike = s; upVy = s.VelocityY; upVx = s.VelocityX; upAngle = s.DrawRotationRadians; }
                    if (shotShootingShot == false && catState.ShotActive)
                    {
                        shotShootingShot = true; firstShotPos = label.Position;
                        await Shot("cattail_shooting_with_homing_spike");
                    }
                }
                maxDrift = MathF.Max(maxDrift, label.Position.DistanceTo(idlePos));
                maxAbsStateDrift = MathF.Max(maxAbsStateDrift, new Vector2(catState.X, catState.Y).DistanceTo(idleState));
                if (i % 5 == 0 || spikes.Length > 0)
                    posLog.Add((i, label.Position, catState.ShotActive, catState.ShotActive ? "anim_shooting" : "idle", spikes.Length, spikes.Length > 0 ? spikes[0].DrawRotationRadians : 0f));
            }
            GD.Print($"R156C LABEL idle={idlePos} state=({idleState.X:F1},{idleState.Y:F1}) maxDrift={maxDrift:F3} stateDrift={maxAbsStateDrift:F3} labelCenter={idleCenter} samples=[{string.Join(";", posLog.Where((_,i)=>i%10==0).Select(p => $"{p.Tick}:{p.Pos.X:F1},{p.Pos.Y:F1}:shot={p.Shot}:spikes={p.Spikes}:ang={p.SpikeAngle:F2}"))}]");
            Check("Cattail health label stays fixed at the actor-root anchor through the whole shooting animation (zero drift)", maxDrift < 0.001f && maxAbsStateDrift < 0.001f && shotShootingShot,
                $"idle={idlePos} maxDrift={maxDrift:F4}px stateDrift={maxAbsStateDrift:F4}px shotSeen={shotShootingShot}");
            Check("label block ink-centre is anchored at State+(40,40) actor-root body centre (not live tail ink centre)", MathF.Abs(idleCenter.X - (idleState.X + 40f)) < 0.01f && MathF.Abs(idleCenter.Y - (idleState.Y + 40f)) < 0.01f, $"inkCenter={idleCenter} nodePos={idlePos} inkLocalCenter={label.InkCenterLocal} rootCenter=({idleState.X + 40f:F1},{idleState.Y + 40f:F1})");

            Check("real upward tracking CATTAIL_SPIKE uses DrawRotation=atan2(vy,vx) (negative/up, texture points along flight)",
                upSpike is not null && upVy < -0.4f && MathF.Abs(upAngle - MathF.Atan2(upVy, upVx)) < 0.001f && upAngle < 0f,
                $"spike={(upSpike is null ? "none" : "id=" + upSpike.Id)} velocity=({upVx:F3},{upVy:F3}) DrawRotation={upAngle:F4} atan2={MathF.Atan2(upVy, upVx):F4} sourceRotation={upSpike?.RotationRadians:F4}");
            await Shot("cattail_up_spike_rotation");

            // Downward target: clear upper target, spawn below Cattail, wait for the next real shot.
            var upSnap = bridge.SnapshotActors().FirstOrDefault(s => s.Handle == targetUp.Id);
            if (upSnap.IsAlive && bridge is IActorCombatBridge combat) combat.KillActorWithLoot(targetUp.Id);
            var downTarget = bridge.Spawn(new ActorSpawnRequest("Z_01", 470f, BoardGeometry.GetZombiePosYBasedOnRow(470f, 5, terrain), 5, false, false, string.Empty, Array.Empty<string>()));
            catState.AttackCooldown = 1;
            HomingSpikeProjectile? downSpike = null; float downAngle = 0f, downVy = 0f, downVx = 0f;
            for (var i = 0; i < 160 && downSpike is null; i++)
            {
                rt.Step();
                foreach (var s in rt.Projectiles.OfType<HomingSpikeProjectile>())
                    if (s != upSpike && s.VelocityY > 0.4f) { downSpike = s; downVy = s.VelocityY; downVx = s.VelocityX; downAngle = s.DrawRotationRadians; break; }
            }
            Check("real downward tracking CATTAIL_SPIKE uses DrawRotation=atan2(vy,vx) (positive/down) on the same texture",
                downSpike is not null && downVy > 0.4f && MathF.Abs(downAngle - MathF.Atan2(downVy, downVx)) < 0.001f && downAngle > 0f,
                $"spike={(downSpike is null ? "none" : "id=" + downSpike.Id)} velocity=({downVx:F3},{downVy:F3}) DrawRotation={downAngle:F4} atan2={MathF.Atan2(downVy, downVx):F4} sourceRotation={downSpike?.RotationRadians:F4}");
            await Shot("cattail_down_spike_rotation");
            var idleLabelPos = label.Position; var finalDrift = label.Position.DistanceTo(idlePos);
            Check("after both up/down homing spikes flew, the Cattail label is still at the same root anchor", finalDrift < 0.001f, $"final={idleLabelPos} idle={idlePos} drift={finalDrift:F4}");
        }
        catch (Exception e) { _fail++; GD.Print("R156C EXCEPTION " + e); }
        GD.Print($"R156C SUMMARY tag={_tag} pass={_pass} fail={_fail}");
        await Frames(2);
        GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }
}
