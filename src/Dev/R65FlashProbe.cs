using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r65 real LevelScene 2-7 window probe: a real Z_01 loses its head from a real damage
/// call, then the 25-tick flash must decay while random headless bleed continues. Covers
/// warm / chilled / mind-controlled palettes. Production has no mocks here: real 2-7
/// LevelScene + bridge + LevelRuntime.Step + rendered CanvasItems and saved window frames.
/// Run windowed: Godot_console.exe --path . --resolution 800x600 --fixed-fps 60 --mute
///   res://src/Dev/R65FlashProbe.tscn -- --out=D:\...\r65-flash-shadow\out
/// </summary>
public partial class R65FlashProbe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Color Chilled = new(75f / 255f, 75f / 255f, 1f, 1f);
    private static readonly Color Charmed = new(128f / 255f, 64f / 255f, 192f / 255f, 1f);
    private string _out = "work/r65-flash-shadow/out";
    private int _checks, _fails;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        var line = $"R65FLASH {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static T? Field<T>(object o, string name) where T : class =>
        o.GetType().GetField(name, Flags)?.GetValue(o) as T;
    private static void SetField(object o, string name, object? v) =>
        (o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name)).SetValue(o, v);
    private async Task Frames(int n = 1) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static bool Near(float a, float b, float eps = 0.001f) => MathF.Abs(a - b) <= eps;
    private static bool NearColor(Color a, Color b, float eps = 0.0012f) =>
        Near(a.R, b.R, eps) && Near(a.G, b.G, eps) && Near(a.B, b.B, eps);
    private static string C(Color c) => $"({c.R:F4},{c.G:F4},{c.B:F4},{c.A:F3})";

    private string Profile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var o = new Dictionary<string, object?> {
            ["Name"] = "R65FlashProbe", ["Language"] = "en", ["Level"] = 17, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0 };
        var dir = Path.Combine(_out, "profiles"); Directory.CreateDirectory(dir);
        var p = Path.Combine(dir, name + ".json"); File.WriteAllText(p, JsonSerializer.Serialize(o)); return p;
    }

    private async Task<(LevelScene Lv, LevelRuntime Rt, ActorSceneBridge Bridge)> NewBattle(string name)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name));
        Engine.TimeScale = 0; GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(lv, "2-7");
        AddChild(lv); await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("missing runtime");
        var picks = new[] { "WALL_NUT", "SUN_SHROOM", "PUFF_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "POTATO_MINE" };
        var confirmed = false; var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 60000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed) { rt.ConfirmChooser(picks); confirmed = true; }
            rt.Step();
        }
        if (guard > 0) await Frames(2);
        SetField(rt, "_waveCountdown", 10000000); SetField(rt, "_zombieHealthToNextWave", -1); SetField(rt, "_battleSun", 5000);
        rt.Step(); await Frames(2);
        var bridge = (ActorSceneBridge)(Field<IActorSceneBridge>(lv, "_bridge") ?? throw new Exception("missing bridge"));
        return (lv, rt, bridge);
    }

    private static ZombieActor? FindZombie(Node root, long handle)
    {
        foreach (var n in root.GetChildren())
        {
            if (n is ZombieActor z && z.Handle == handle) return z;
            var nested = FindZombie(n, handle); if (nested is not null) return nested;
        }
        return null;
    }

    private async Task<Image?> Capture(string file, string note)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im is null) { Check("capture " + file, false, "null viewport image"); return null; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var p = Path.Combine(_out, file); var err = im.SavePng(p);
        Check("window frame " + file + " 800x600", err == Error.Ok && im.GetWidth() == 800 && im.GetHeight() == 600, $"err={err} {im.GetWidth()}x{im.GetHeight()} {note}");
        return im;
    }

    private async Task RunAsync()
    {
        try
        {
            await RunCase("warm", null);
            await RunCase("chilled", "chill");
            await RunCase("charmed", "charm");
            await RunFumeOriginalCase();
        }
        catch (Exception e) { _fails++; GD.PrintErr("R65FLASH EXCEPTION " + e); }
        GD.Print($"R65FLASH SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails}");
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }

    private async Task RunCase(string tag, string? mode)
    {
        var (lv, rt, bridge) = await NewBattle("r65_flash_" + tag);
        try
        {
            var y = ((IActorHost)bridge).GetRowY(0);
            var spawn = bridge.Spawn(new ActorSpawnRequest("Z_01", 610f, y, 0, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var z = FindZombie(lv, spawn.Id);
            var st = bridge.TryGetActorState(spawn.Id);
            var body = z?.Sprite?.Body;
            Check($"{tag}: real Z_01 spawned/bound in LevelScene 2-7", z is not null && st is not null && body is not null && z.Sprite!.BodyDefinition?.Name == "Zombie", $"handle={spawn.Id} body={z?.Sprite?.BodyDefinition?.Name}");
            if (z is null || st is null || body is null) return;
            if (mode == "chill") Check("chilled: ApplyChill(1000,.4) true", ActorSimulation.ApplyChill(st, 1000, 0.4f));
            if (mode == "charm") Check("charmed: StartMindControlled real runtime true", ActorSimulation.StartMindControlled(st, (IActorHost)bridge) && st.MindControlled);
            await Frames(2);
            var before = await Capture($"r65_{tag}_0_before.png", "normal baseline at same framing");
            // Real bound-level damage path, 270 -> 70: arm (<180) and head (<90) thresholds both crossed.
            bridge.ApplyDamageToActor(spawn.Id, 200, DamageKind.Normal);
            await Frames(2);
            Check($"{tag}: real damage 200 drops head; health70 justGotShot25", st.Health == 70 && st.HeadDropped && st.ArmDropped && st.JustGotShotCounter == 25,
                $"health={st.Health} head={st.HeadDropped} arm={st.ArmDropped} counter={st.JustGotShotCounter} hiddenHead={!body.GetVisibleTrackNames().Any(n => n.StartsWith("anim_head", StringComparison.OrdinalIgnoreCase))}");
            Check($"{tag}: head tracks gone but body tracks/layers still draw", !body.GetVisibleTrackNames().Any(n => n.StartsWith("anim_head", StringComparison.OrdinalIgnoreCase)) && body.GetVisibleTrackNames().Count > 0,
                $"visible={body.GetVisibleTrackNames().Count} inlineLayers={body.InlineAdditiveLayerCount} extraPass={body.HasExtraAdditivePass}");
            var baseTint = mode == "charm" ? Charmed : mode == "chill" ? Chilled : Colors.White;
            var baseAdd = mode == null ? Colors.Black : baseTint;
            Color ExpectedAdd(int counter)
            {
                var gray = Mathf.Clamp(counter * 10, 0, 250) / 255f;
                return new Color(Mathf.Min(1f, baseAdd.R + gray), Mathf.Min(1f, baseAdd.G + gray), Mathf.Min(1f, baseAdd.B + gray), 1f);
            }
            var c25 = ExpectedAdd(25);
            Check($"{tag}: hit tick Body tint={C(baseTint)} additive={C(c25)} pass=true",
                NearColor(body.Tint, baseTint) && NearColor(body.ExtraAdditiveColor, c25) && body.HasExtraAdditivePass && Near(body.ExtraAdditiveColor.R, c25.R),
                $"actual tint={C(body.Tint)} add={C(body.ExtraAdditiveColor)} pass={body.HasExtraAdditivePass} shieldPass={body.HasShieldExtraAdditivePass}");
            var hitShot = await Capture($"r65_{tag}_1_hit_bf25.png", "hit tick: gray250 additive on base tint");
            if (st.ChilledTicks > 0) Check("chilled baseline stays blue tint (not white)", NearColor(body.Tint, Chilled) && st.ChilledTicks > 0, $"tint={C(body.Tint)} chilled={st.ChilledTicks}");
            if (st.MindControlled) Check("charmed baseline stays purple tint and mirrored pose", NearColor(body.Tint, Charmed) && z.Sprite.Scale.X < 0f, $"tint={C(body.Tint)} scale={z.Sprite.Scale.X}");
            var initialHealth = st.Health; var bleedingTicks = new List<int>(); var lastHealth = st.Health; var colorMismatch = 0;
            Image? midShot = null; Image? endShot = null;
            for (var i = 1; i <= 25; i++)
            {
                rt.Step(); await Frames(1);
                if (st.Health < lastHealth) bleedingTicks.Add(i);
                lastHealth = st.Health;
                var expCounter = 25 - i; var expAdd = ExpectedAdd(expCounter);
                var shouldPass = mode is not null || expCounter > 0;
                if (st.JustGotShotCounter != expCounter || !NearColor(body.Tint, baseTint) || !NearColor(body.ExtraAdditiveColor, expAdd) || body.HasExtraAdditivePass != shouldPass) colorMismatch++;
                if (i == 12)
                {
                    Check($"{tag} @+12 ticks: counter13 tint stays base, additive={C(ExpectedAdd(13))} (fading, not permanent white)",
                        st.JustGotShotCounter == 13 && NearColor(body.Tint, baseTint) && NearColor(body.ExtraAdditiveColor, ExpectedAdd(13)),
                        $"actual add={C(body.ExtraAdditiveColor)} pass={body.HasExtraAdditivePass} health={st.Health}");
                    midShot = await Capture($"r65_{tag}_2_mid_bf13.png", "after12 ticks, counter13");
                }
            }
            Check($"{tag}: counter ticks 25->0, tint/additive match source every tick despite headless bleed; bleeds={string.Join(",", bleedingTicks)}",
                st.JustGotShotCounter == 0 && colorMismatch == 0 && bleedingTicks.Count > 0 && st.Health < initialHealth,
                $"health={initialHealth}->{st.Health} bleeds=[{string.Join(",", bleedingTicks)}] mismatches={colorMismatch}");
            Check($"{tag}: at tick25 headless body is normal (warm: white/black pass OFF; chill/charm: base additive only, no gray)",
                st.JustGotShotCounter == 0 && NearColor(body.Tint, baseTint) && NearColor(body.ExtraAdditiveColor, baseAdd) && body.HasExtraAdditivePass == (mode is not null),
                $"tint={C(body.Tint)} add={C(body.ExtraAdditiveColor)} pass={body.HasExtraAdditivePass} hiddenHeadStill={!body.GetVisibleTrackNames().Any(n => n.StartsWith("anim_head", StringComparison.OrdinalIgnoreCase))}");
            endShot = await Capture($"r65_{tag}_3_after25_normal.png", "after25 ticks: flash fully gone at same framing");
            // Quantified pixel check over a fixed screen region around the moving actor: the hit frame is brighter than both the intact-head baseline and the cleared headless frame.
            if (before is not null && hitShot is not null && endShot is not null)
            {
                var rect = new Rect2I((int)z.Position.X - 80, (int)z.Position.Y - 30, 160, 160);
                double beforeSum = 0, hitSum = 0, endSum = 0; var n = 0;
                for (var yy = rect.Position.Y; yy < rect.End.Y; yy++) for (var xx = rect.Position.X; xx < rect.End.X; xx++)
                {
                    var a = before.GetPixel(xx, yy); var b = hitShot.GetPixel(xx, yy); var c = endShot.GetPixel(xx, yy);
                    beforeSum += a.R + a.G + a.B; hitSum += b.R + b.G + b.B; endSum += c.R + c.G + c.B; n++;
                }
                var meanBefore = beforeSum / (n * 3); var meanHit = hitSum / (n * 3); var meanEnd = endSum / (n * 3);
                Check($"{tag}: same-framing body pixels are brighter on the hit frame than after25 ticks (flash truly rendered, then gone)",
                    meanHit > meanEnd + 0.003 && meanHit > meanBefore,
                    $"meanRGB before(head intact)={meanBefore:F4} hit(bf25,headless)={meanHit:F4} after25(normal,headless)={meanEnd:F4}");
            }
        }
        finally { if (GodotObject.IsInstanceValid(lv)) lv.QueueFree(); await Frames(3); }
    }

    private static int SlotOf(LevelRuntime rt, string seedId)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    /// <summary>Documents why Fume stays unchanged: a real planted P_11 fires its original
    /// flag-2 row attack at a real Z_07. Shield 1100->1080 and body 270->250 both flash, then
    /// both clear to normal. Local EN 0x466e17 pushes 2; TakeDamage 0x5317c0 calls
    /// TakeShieldDamage (0x530bc0) and, because bit1 is set, restores the full damage for
    /// TakeBodyDamage (0x5312d0).</summary>
    private async Task RunFumeOriginalCase()
    {
        var (lv, rt, bridge) = await NewBattle("r65_fume_original");
        try
        {
            var slot = SlotOf(rt, "FUME_SHROOM");
            var planted = slot >= 0 && rt.TryPlant(slot, 1, 2);
            await Frames(2);
            var fs = ((IActorCombatBridge)rt.Bridge).SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_11" && s.IsAlive);
            var fume = bridge.TryGetActorState(fs.Handle);
            Check("Fume original: real TryPlant P_11 in LevelScene 2-7", planted && fume is not null, $"slot={slot} handle={fs.Handle} x={fs.X} row={fs.Row}");
            if (fume is null) return;
            var y = ((IActorHost)bridge).GetRowY(2);
            var zh = bridge.Spawn(new ActorSpawnRequest("Z_07", fs.X + 140f, y, 2, true, false, string.Empty, Array.Empty<string>()));
            await Frames(2);
            var zstate = bridge.TryGetActorState(zh.Id); var znode = FindZombie(lv, zh.Id); var zbody = znode?.Sprite?.Body;
            if (zstate is null || zbody is null) { Check("Fume original: real Z_07 spawned/bound", false); return; }
            var guard = 0;
            while (fume.ShotsFired == 0 && guard++ < 900) rt.Step();
            await Frames(2);
            Check("Fume original: P_11 really fired; Z_07 shield1100->1080 AND body270->250 (both lose20)",
                fume.ShotsFired > 0 && zstate.ShieldHealth == 1080 && zstate.Health == 250 && zstate.JustGotShotCounter > 0 && zstate.ShieldJustGotShotCounter > 0 && zstate.ShieldRecoilCounter == 0,
                $"ticks={guard} shots={fume.ShotsFired} shield={zstate.ShieldHealth} body={zstate.Health} bf={zstate.JustGotShotCounter} sf={zstate.ShieldJustGotShotCounter} rc={zstate.ShieldRecoilCounter}");
            var c = zstate.JustGotShotCounter; var g = Mathf.Clamp(c * 10, 0, 250) / 255f;
            Check("Fume original: both body and shield really render flash passes; only shield group has grey tint + white additive; no recoil",
                zstate.JustGotShotCounter == zstate.ShieldJustGotShotCounter && NearColor(zbody.ExtraAdditiveColor, new Color(g, g, g, 1f)) && zbody.HasExtraAdditivePass && zbody.HasShieldExtraAdditivePass && NearColor(zbody.ShieldAdditiveColor, Colors.White) && NearColor(zbody.ShieldTint, new Color(g, g, g, 1f)) && Near(zbody.ShieldOffsetX, 0f),
                $"bf={zstate.JustGotShotCounter} sf={zstate.ShieldJustGotShotCounter} extra={C(zbody.ExtraAdditiveColor)} shieldTint={C(zbody.ShieldTint)} shieldAdd={C(zbody.ShieldAdditiveColor)} offset={zbody.ShieldOffsetX} passes={zbody.HasExtraAdditivePass}/{zbody.HasShieldExtraAdditivePass}");
            await Capture("r65_fume_original_z07_both_flash.png", "real P_11 row-area hit on Z_07: original both shield and body lose20 and flash");
            var ticks = 0; while (zstate.JustGotShotCounter > 0 && ticks < 30) { rt.Step(); ticks++; }
            await Frames(2);
            Check("Fume original: after remaining ticks both flashes clear to normal; shield still1080 body250",
                zstate.JustGotShotCounter == 0 && zstate.ShieldJustGotShotCounter == 0 && zstate.ShieldRecoilCounter == 0 && zstate.ShieldHealth == 1080 && zstate.Health == 250 && !zbody.HasExtraAdditivePass && !zbody.HasShieldExtraAdditivePass,
                $"ticks={ticks} bf={zstate.JustGotShotCounter} sf={zstate.ShieldJustGotShotCounter} shield={zstate.ShieldHealth} body={zstate.Health} add={C(zbody.ExtraAdditiveColor)} shieldAdd={C(zbody.ShieldAdditiveColor)}");
            await Capture("r65_fume_original_z07_after_normal.png", "same Z_07 after flashes cleared");
        }
        finally { if (GodotObject.IsInstanceValid(lv)) lv.QueueFree(); await Frames(3); }
    }
}
