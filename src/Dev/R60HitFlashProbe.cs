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
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r60-screendoor independent real-runtime probe. Runs the shipped LevelScene 2-7 (real
/// Embedded data + real startup_slice reanim/PNG assets + real LevelRuntime 100 Hz stepping +
/// real window rendering) and checks the original (GOTY Zombie.cpp) hit-feedback, shield
/// render-group and eating animation contracts against the r60 source-a audit.
///   Godot_v4.8-stable_mono_win64_console.exe --path . res://src/Dev/R60HitFlashProbe.tscn --out=...
/// </summary>
public partial class R60HitFlashProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly Color ChilledTint = new(75f / 255f, 75f / 255f, 1f, 1f);
    private string _out = "work/r60-screendoor-probe";
    private int _checks;
    private int _fails;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=")) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = Run();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        var line = "R60FLASH " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private void Log(string s) => GD.Print("R60FLASH " + s);
    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static T? Field<T>(object o, string n) where T : class =>
        o.GetType().GetField(n, F)?.GetValue(o) as T;

    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    private string Profile(string name, int lvl)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R60HitFlashProbe", ["Language"] = "en", ["Level"] = lvl, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var p = Path.Combine(dir, name + ".json");
        File.WriteAllText(p, JsonSerializer.Serialize(o));
        return p;
    }

    private async Task<(LevelScene Lv, LevelRuntime Rt, ActorSceneBridge Bridge, LevelAudioBridge Audio)> NewBattle(
        string name, string[] picks)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name, 17));
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(lv, "2-7");
        AddChild(lv);
        await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("missing runtime");
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 60000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                rt.ConfirmChooser(picks);
                confirmed = true;
            }
            rt.Step();
        }
        if (guard > 0) await Frames(2);
        SetField(rt, "_waveCountdown", 10000000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_battleSun", 5000);
        rt.Step();
        await Frames(2);
        var bridge = (ActorSceneBridge)(Field<IActorSceneBridge>(lv, "_bridge") ?? throw new Exception("missing bridge"));
        var audio = Field<LevelAudioBridge>(lv, "_audio") ?? throw new Exception("missing audio");
        return (lv, rt, bridge, audio);
    }

    private static int Slot(LevelRuntime rt, string seedId)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (rt.BattleCards[i].SeedId == seedId) return i;
        return -1;
    }

    private static ZombieActor? FindZombie(Node root, long handle)
    {
        foreach (var child in root.GetChildren())
        {
            if (child is ZombieActor z && z.Handle == handle) return z;
            var nested = FindZombie(child, handle);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static float WrapDelta(float previous, float current, float period)
    {
        var d = current - previous;
        if (d < 0f) d += period;
        return d;
    }

    private static bool Near(float a, float b, float eps = 0.0008f) => MathF.Abs(a - b) <= eps;
    private static bool NearColor(Color a, Color b, float eps = 0.0008f) =>
        Near(a.R, b.R, eps) && Near(a.G, b.G, eps) && Near(a.B, b.B, eps) && Near(a.A, b.A, eps);
    private static string C(Color c) => $"({c.R:F3},{c.G:F3},{c.B:F3},{c.A:F3})";

    private static int TrackIndex(ReanimPlayer p, string name)
    {
        var tracks = p.Definition?.Tracks;
        if (tracks is null) return -1;
        for (var i = 0; i < tracks.Count; i++)
            if (string.Equals(tracks[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static int OrderPosition(ReanimPlayer p, string trackName)
    {
        var idx = TrackIndex(p, trackName);
        var order = p.AdditiveLayerTrackOrder;
        for (var i = 0; i < order.Count; i++) if (order[i] == idx) return i;
        return -1;
    }

    private static bool PlantWalnut(LevelRuntime rt, out int slot)
    {
        slot = Slot(rt, "WALL_NUT");
        if (slot < 0) return false;
        foreach (var col in new[] { 4, 3, 2, 1, 0 })
        {
            if (!rt.TryPlant(slot, col, 1)) continue;
            for (var i = 0; i < 4; i++) rt.Step();
            return true;
        }
        return false;
    }

    private async Task Capture(string file, string note)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im is null)
        {
            Log("CAPTURE_FAIL " + file);
            _fails++;
            return;
        }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var p = Path.Combine(_out, file);
        var e = im.SavePng(p);
        Log($"SHOT {file} err={e} {im.GetWidth()}x{im.GetHeight()} note={note} path={p}");
    }

    private async Task Run()
    {
        try
        {
            await RunDoor();
            await RunNewspaper();
            await RunBodyFlash();
        }
        catch (Exception e)
        {
            _fails++;
            Log("EXCEPTION " + e);
        }
        Log($"SUMMARY checks={_checks} failures={_fails}");
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }

    // ================= Scene A: Z_07 screen door eating + shield flash =================
    private async Task RunDoor()
    {
        var picks = new[] { "WALL_NUT", "SUN_SHROOM", "PUFF_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "POTATO_MINE" };
        var (lv, rt, bridge, audio) = await NewBattle("flash_door", picks);
        Check("A real LevelScene 2-7 Battle + bridge renders", rt.Phase == LevelPhase.Battle && bridge.RendersVisuals && rt.Layout.Rows == 5,
            $"phase={rt.Phase} renders={bridge.RendersVisuals} rows={rt.Layout.Rows} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
        var planted = PlantWalnut(rt, out var wallSlot);
        await Frames(2);
        Check("A WALL_NUT planted with real TryPlant", planted && wallSlot >= 0, $"slot={wallSlot}");
        var plantSnap = bridge.SnapshotActors().Where(s => s.IsPlant && s.Row == 1 && s.IsAlive).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (!planted || plantSnap.Handle == 0) { lv.QueueFree(); await Frames(3); return; }
        var y1 = ((IActorHost)bridge).GetRowY(1);
        var zh = bridge.Spawn(new ActorSpawnRequest("Z_07", plantSnap.X + 46f, y1, 1, true, false, string.Empty, Array.Empty<string>()));
        await Frames(2);
        var zact = FindZombie(lv, zh.Id);
        var state = bridge.TryGetActorState(zh.Id);
        Check("A Z_07 real ZombieActor/Zombie reanim spawned in LevelScene", zact?.Sprite?.Body is not null && state is not null && state.ShieldHealth == 1100 && state.ShieldType == 1,
            $"actor={zact is not null} state={state is not null} shield={state?.ShieldHealth}");
        if (zact?.Sprite?.Body is not { } holdingBody || state is null) { lv.QueueFree(); await Frames(3); return; }
        var sp = zact.Sprite!;
        Check("A Z07 walking with door: ShowDoorArms(true) door arm visible, ordinary arms hidden",
            holdingBody.IsTrackVisibleNow("anim_screendoor") && holdingBody.IsTrackVisibleNow("Zombie_outerarm_screendoor") &&
            !holdingBody.IsTrackVisibleNow("Zombie_outerarm_lower") && !holdingBody.IsTrackVisibleNow("anim_innerarm1"),
            $"door={holdingBody.IsTrackVisibleNow("anim_screendoor")} outer={holdingBody.IsTrackVisibleNow("Zombie_outerarm_screendoor")} norm={holdingBody.IsTrackVisibleNow("Zombie_outerarm_lower")}");
        Check("A render-group data: anim_screendoor=SHIELD, Zombie_outerarm_screendoor=OVER_SHIELD, ordinary arms=BASE",
            holdingBody.TrackRenderGroup("anim_screendoor") == ReanimPlayer.RenderGroupShield &&
            holdingBody.TrackRenderGroup("Zombie_outerarm_screendoor") == ReanimPlayer.RenderGroupOverShield &&
            holdingBody.TrackRenderGroup("Zombie_outerarm_lower") == ReanimPlayer.RenderGroupBase &&
            holdingBody.TrackRenderGroup("anim_innerarm1") == ReanimPlayer.RenderGroupBase);
        await Capture("01_2-7_Z07_walking_holding_door.png", "Z_07 walking toward Wall-nut: door arms visible, normal arms hidden");

        var guard = 0;
        while (state.Phase != ActorPhase.Attacking && guard++ < 250) rt.Step();
        Check("A Z07 reaches Attacking at the Wall-nut", state.Phase == ActorPhase.Attacking, $"phase={state.Phase} ticks={guard} x={state.X:F1} plantX={plantSnap.X:F1}");
        guard = 0;
        while (state.Phase == ActorPhase.Attacking && state.EatAnimTime < 0.34f && guard++ < 90) rt.Step();
        await Frames(2);
        var body = sp.Body!;
        Check("A Z07 Attacking plays 40-frame anim_eat at 36fps cursor", body.CurrentAnimation?.Name == "anim_eat" &&
            body.CurrentAnimation?.FrameCount == 40 && state.EatAnimTime is > 0.33f and < 0.40f && !body.AutoAdvance,
            $"anim={body.CurrentAnimation?.Name} frames={body.CurrentAnimation?.FrameCount} eatT={state.EatAnimTime:F3} auto={body.AutoAdvance}");
        var normalArms = new[] { "anim_innerarm1", "anim_innerarm2", "anim_innerarm3", "Zombie_outerarm_hand", "Zombie_outerarm_upper", "Zombie_outerarm_lower" };
        var visibleNormal = normalArms.Where(t => body.IsTrackVisibleNow(t)).ToArray();
        Check("A Z07 ShowDoorArms(false): all 6 ordinary arms visible while eating", visibleNormal.Length == 6,
            $"visible=[{string.Join(",", visibleNormal)}] eatT={state.EatAnimTime:F3} cursor={body.Cursor:F2}");
        Check("A Z07 door arm tracks hidden while eating; shield board anim_screendoor still visible in SHIELD group",
            !body.IsTrackVisibleNow("Zombie_outerarm_screendoor") && !body.IsTrackVisibleNow("Zombie_innerarm_screendoor") &&
            !body.IsTrackVisibleNow("Zombie_innerarm_screendoor_hand") && body.IsTrackVisibleNow("anim_screendoor") && state.ShieldHealth == 1100,
            $"outerdoor={body.IsTrackVisibleNow("Zombie_outerarm_screendoor")} door={body.IsTrackVisibleNow("anim_screendoor")} shield={state.ShieldHealth}");
        await Capture("02_2-7_Z07_eating_normal_arms_door_still_in_hand.png", "Z_07 eating Wall-nut: ordinary inner/outer arms restored, anim_screendoor remains");

        // One real LevelRuntime projectile: UpdateProjectiles -> ApplyDamage -> ActorInstance counters.
        rt.SpawnProjectile(new ActorProjectileRequest(0, "PEA", state.X + 1f, state.Y + 40f, state.Row, 3.33f, 20));
        rt.Step();
        await Frames(2);
        Check("A real PEA 20 on eating Z07: shield 1080/body 270; shieldFlash=25, recoil=12, bodyFlash=0",
            state.ShieldHealth == 1080 && state.Health == 270 && state.ShieldJustGotShotCounter == 25 &&
            state.ShieldRecoilCounter == 12 && state.JustGotShotCounter == 0,
            $"shield={state.ShieldHealth} body={state.Health} sf={state.ShieldJustGotShotCounter} rc={state.ShieldRecoilCounter} bf={state.JustGotShotCounter}");
        var gray250 = 250f / 255f;
        Check("A shield flash render: SHIELD group gray250/white additive/+3px; body & over-shield use untouched body colours",
            NearColor(body.ShieldTint, new Color(gray250, gray250, gray250, 1f)) && NearColor(body.ShieldAdditiveColor, Colors.White) &&
            Near(body.ShieldOffsetX, 3f) && body.HasShieldExtraAdditivePass && !body.HasExtraAdditivePass &&
            NearColor(body.EffectiveTintForTrack("anim_screendoor"), new Color(gray250, gray250, gray250, 1f)) &&
            NearColor(body.EffectiveAdditiveForTrack("anim_screendoor"), Colors.White) &&
            Near(body.EffectiveOffsetXForTrack("anim_screendoor"), 3f) &&
            NearColor(body.EffectiveTintForTrack("anim_head1"), Colors.White) &&
            body.EffectiveAdditiveForTrack("anim_head1").R < 0.001f && Near(body.EffectiveOffsetXForTrack("anim_head1"), 0f) &&
            NearColor(body.EffectiveTintForTrack("Zombie_outerarm_screendoor"), Colors.White) &&
            body.EffectiveAdditiveForTrack("Zombie_outerarm_screendoor").R < 0.001f &&
            Near(body.EffectiveOffsetXForTrack("Zombie_outerarm_screendoor"), 0f),
            $"tint={C(body.ShieldTint)} add={C(body.ShieldAdditiveColor)} off={body.ShieldOffsetX:F2} extra={body.HasExtraAdditivePass} shieldExtra={body.HasShieldExtraAdditivePass}");
        var posShield = OrderPosition(body, "anim_screendoor");
        var posOver = OrderPosition(body, "Zombie_outerarm_screendoor");
        var posBaseArm = OrderPosition(body, "Zombie_outerarm_lower");
        var posInner = OrderPosition(body, "anim_innerarm1");
        Check("A inline pass order = base tracks (ordinary arms before shield) -> SHIELD -> OVER_SHIELD", posBaseArm >= 0 && posInner >= 0 && posShield >= 0 && posOver >= 0 &&
            posBaseArm < posShield && posInner < posShield && posShield < posOver,
            $"baseArm={posBaseArm} inner={posInner} shield={posShield} over={posOver} layers={body.InlineAdditiveLayerCount}");
        await Capture("03_2-7_Z07_shield_hit_gray_white_recoil3.png", "Z_07 shield hit while eating: gray+white only on screen door, +3px recoil, ordinary arms unchanged");

        for (var i = 0; i < 6; i++) rt.Step();
        await Frames(2);
        var gray190 = 190f / 255f;
        Check("A +6 ticks: shieldFlash 19, recoil 6 -> linear +1.5px and gray190; body still unflashed",
            state.ShieldJustGotShotCounter == 19 && state.ShieldRecoilCounter == 6 && state.JustGotShotCounter == 0 &&
            Near(body.ShieldOffsetX, 1.5f) && Near(body.ShieldTint.R, gray190) && Near(body.ShieldTint.G, gray190) &&
            Near(body.ShieldTint.B, gray190) && NearColor(body.ShieldAdditiveColor, Colors.White) && !body.HasExtraAdditivePass,
            $"sf={state.ShieldJustGotShotCounter} rc={state.ShieldRecoilCounter} off={body.ShieldOffsetX:F2} tint={C(body.ShieldTint)}");
        await Capture("04_2-7_Z07_shield_recoil_decay_1p5px.png", "Z_07 shield flash after 6 ticks: recoil decays linearly 3 -> 0 over 12 ticks");
        for (var i = 0; i < 6; i++) rt.Step();
        await Frames(2);
        Check("A +12 ticks: recoil 0, shield flash still active (13) with gray130 + white additive",
            state.ShieldRecoilCounter == 0 && state.ShieldJustGotShotCounter == 13 && Near(body.ShieldOffsetX, 0f) &&
            Near(body.ShieldTint.R, 130f / 255f) && NearColor(body.ShieldAdditiveColor, Colors.White) &&
            body.HasShieldExtraAdditivePass && !body.HasExtraAdditivePass,
            $"sf={state.ShieldJustGotShotCounter} rc={state.ShieldRecoilCounter} off={body.ShieldOffsetX:F3} tint={C(body.ShieldTint)}");
        for (var i = 0; i < 13; i++) rt.Step();
        await Frames(2);
        Check("A +25 ticks: shield flash ends -> white/black shield style, no shield additive pass, no body additive pass",
            state.ShieldJustGotShotCounter == 0 && state.ShieldRecoilCounter == 0 && state.JustGotShotCounter == 0 &&
            NearColor(body.ShieldTint, Colors.White) && NearColor(body.ShieldAdditiveColor, Colors.Black) &&
            !body.HasShieldExtraAdditivePass && !body.HasExtraAdditivePass && Near(body.ShieldOffsetX, 0f),
            $"sf={state.ShieldJustGotShotCounter} tint={C(body.ShieldTint)} add={C(body.ShieldAdditiveColor)} lite={body.HasShieldExtraAdditivePass}");

        // DoesntCauseFlash: shield HP drops, nothing flashes or recoils.
        var shieldBefore = state.ShieldHealth;
        bridge.ApplyDamageToActor(zh.Id, 20, DamageKind.Normal, DamageFlags.DoesntCauseFlash);
        await Frames(2);
        Check("A DoesntCauseFlash shield hit 20: shield-20, body270, all counters 0, renderer stays white/no additive",
            state.ShieldHealth == shieldBefore - 20 && state.Health == 270 &&
            state.ShieldJustGotShotCounter == 0 && state.ShieldRecoilCounter == 0 && state.JustGotShotCounter == 0 &&
            NearColor(body.ShieldTint, Colors.White) && NearColor(body.ShieldAdditiveColor, Colors.Black) &&
            !body.HasShieldExtraAdditivePass && !body.HasExtraAdditivePass,
            $"shield={state.ShieldHealth} body={state.Health} sf={state.ShieldJustGotShotCounter} rc={state.ShieldRecoilCounter} tint={C(body.ShieldTint)}");
        rt.Step();
        await Frames(2);
        Check("A DoesntCauseFlash hit remains unflashed after the following simulation tick",
            state.ShieldJustGotShotCounter == 0 && state.ShieldRecoilCounter == 0 && state.JustGotShotCounter == 0);

        // HitsShieldAndBody (Fume 0x2): both layers flash, no recoil.
        var shieldBeforeBoth = state.ShieldHealth;
        bridge.ApplyDamageToActor(zh.Id, 20, DamageKind.Normal, DamageFlags.HitsShieldAndBody);
        await Frames(2);
        var g250 = 250f / 255f;
        Check("A HitsShieldAndBody 20: shield & body both -20; bodyFlash=25 + shieldFlash=25, recoil stays 0",
            state.ShieldHealth == shieldBeforeBoth - 20 && state.Health == 250 && state.JustGotShotCounter == 25 &&
            state.ShieldJustGotShotCounter == 25 && state.ShieldRecoilCounter == 0,
            $"shield={state.ShieldHealth} body={state.Health} bf={state.JustGotShotCounter} sf={state.ShieldJustGotShotCounter} rc={state.ShieldRecoilCounter}");
        Check("A dual flash render: body additive gray250; SHIELD gray250+white; over-shield uses body gray, all offsets 0",
            NearColor(body.Tint, Colors.White) && Near(body.ExtraAdditiveColor.R, g250) && body.HasExtraAdditivePass &&
            body.HasShieldExtraAdditivePass && NearColor(body.ShieldTint, new Color(g250, g250, g250, 1f)) &&
            NearColor(body.ShieldAdditiveColor, Colors.White) && Near(body.ShieldOffsetX, 0f) &&
            Near(body.EffectiveAdditiveForTrack("anim_head1").R, g250) &&
            Near(body.EffectiveAdditiveForTrack("Zombie_outerarm_screendoor").R, g250) &&
            NearColor(body.EffectiveTintForTrack("Zombie_outerarm_screendoor"), Colors.White) &&
            NearColor(body.EffectiveAdditiveForTrack("anim_screendoor"), Colors.White),
            $"bodyExtra={C(body.ExtraAdditiveColor)} shieldTint={C(body.ShieldTint)} shieldAdd={C(body.ShieldAdditiveColor)}");
        await Capture("05_2-7_Z07_hits_shield_and_body_both_flash.png", "Z_07 HitsShieldAndBody (Fume flags): body additive gray + shield gray/white; no recoil");

        // 25 ticks later shield breaks through real damage: depleted data restores ordinary arms.
        for (var i = 0; i < 25; i++) rt.Step();
        await Frames(2);
        var bodyBeforeBreak = state.Health;
        var shieldLeft = state.ShieldHealth;
        bridge.ApplyDamageToActor(zh.Id, shieldLeft, DamageKind.Normal);
        await Frames(2);
        Check("A Z07 shield break (real 1080 remaining): shield0, body unchanged, anim_screendoor+door arms hidden, ordinary arms restored",
            state.ShieldHealth == 0 && state.ShieldType == 0 && state.Health == bodyBeforeBreak && state.IsAlive &&
            !body.IsTrackVisibleNow("anim_screendoor") && !body.IsTrackVisibleNow("Zombie_outerarm_screendoor") &&
            !body.IsTrackVisibleNow("Zombie_innerarm_screendoor") &&
            normalArms.All(t => body.IsTrackVisibleNow(t)),
            $"shield={state.ShieldHealth}/{shieldLeft} body={state.Health} door={body.IsTrackVisibleNow("anim_screendoor")} norm={string.Join(",", normalArms.Where(t => body.IsTrackVisibleNow(t)))}");
        Check("A after shield depletion eating continues with ordinary arms; flash counters no longer affect render",
            state.Phase == ActorPhase.Attacking && !body.HasShieldExtraAdditivePass && !body.HasExtraAdditivePass && state.Health == bodyBeforeBreak);
        rt.Step();
        await Frames(2);
        lv.QueueFree();
        await Frames(3);
    }

    // ================= Scene B: Z_06 newspaper reading/MAD eat + shield flash =================
    private async Task RunNewspaper()
    {
        var picks = new[] { "WALL_NUT", "SUN_SHROOM", "PUFF_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "POTATO_MINE" };
        var (lv, rt, bridge, audio) = await NewBattle("flash_newspaper", picks);
        var planted = PlantWalnut(rt, out var wallSlot);
        await Frames(2);
        var plantSnap = bridge.SnapshotActors().Where(s => s.IsPlant && s.Row == 1 && s.IsAlive).OrderByDescending(s => s.Handle).FirstOrDefault();
        Check("B WALL_NUT planted for newspaper", planted && plantSnap.Handle != 0, $"slot={wallSlot}");
        if (!planted || plantSnap.Handle == 0) { lv.QueueFree(); await Frames(3); return; }
        var y1 = ((IActorHost)bridge).GetRowY(1);
        var zh = bridge.Spawn(new ActorSpawnRequest("Z_06", plantSnap.X + 35f, y1, 1, true, false, string.Empty, Array.Empty<string>()));
        await Frames(2);
        var zact = FindZombie(lv, zh.Id);
        var state = bridge.TryGetActorState(zh.Id);
        Check("B Z_06 real ZombieActor bound with Zombie_paper, shield150/type2", zact?.Sprite?.Body is not null && state is not null &&
            zact.Sprite!.BodyDefinition?.Name == "Zombie_paper" && state.ShieldHealth == 150 && state.ShieldType == 2 && state.Health == 270,
            $"actor={zact is not null} shield={state?.ShieldHealth} type={state?.ShieldType}");
        if (zact?.Sprite?.Body is not { } body || state is null) { lv.QueueFree(); await Frames(3); return; }
        var sp = zact.Sprite!;
        var guard = 0;
        while (state.Phase != ActorPhase.Attacking && guard++ < 300) rt.Step();
        var entry = rt.Tick;
        Check("B Z06 begins eating -> anim_eat at 36fps seek-driven (24 frames, Fps12, Speed3, AutoAdvance=false)",
            state.Phase == ActorPhase.Attacking && body.CurrentAnimation?.Name == "anim_eat" && body.CurrentAnimation?.FrameCount == 24 &&
            body.Definition?.Fps == 12f && Near(body.Speed, 3f, 0.001f) && !body.AutoAdvance,
            $"entry={entry} anim={body.CurrentAnimation?.Name} frames={body.CurrentAnimation?.FrameCount} fps={body.Definition?.Fps} speed={body.Speed:F3} auto={body.AutoAdvance}");
        var markReading = audio.CueLog.Count;
        var readingChecks = new Dictionary<int, bool>();
        for (var i = 1; i <= 55; i++)
        {
            rt.Step();
            var n = audio.CueLog.Skip(markReading).Count(c => c.StartsWith("chomp", StringComparison.Ordinal));
            if (i == 9) readingChecks[i] = n == 0;
            if (i == 10) readingChecks[i] = n == 1;
            if (i == 45) readingChecks[i] = n == 1;
            if (i == 46) readingChecks[i] = n == 2;
        }
        Check("B reading anim_eat chomp timed events fire at ticks 10 and 46 (not 10/46 of a 12fps default)",
            readingChecks.Count == 4 && readingChecks.Values.All(v => v),
            $"i9={readingChecks.GetValueOrDefault(9)} i10={readingChecks.GetValueOrDefault(10)} i45={readingChecks.GetValueOrDefault(45)} i46={readingChecks.GetValueOrDefault(46)}");
        await Frames(2);
        var tBefore = state.EatAnimTime;
        var curBefore = body.Cursor;
        rt.Step();
        var stepT = WrapDelta(tBefore, state.EatAnimTime, 1f);
        var stepCur = WrapDelta(curBefore, body.Cursor, 24f - 1f);
        Check("B reading anim_eat cursor advances 36*0.01/24 = .015 normalized / .345 frame per 100Hz tick",
            Near(stepT, 0.015f, 0.00008f) && Near(stepCur, 0.015f * 23f, 0.004f) && body.CurrentAnimation?.Name == "anim_eat",
            $"dT={stepT:F5} dCursor={stepCur:F5} anim={body.CurrentAnimation?.Name} eatT={state.EatAnimTime:F4}");
        await Capture("06_2-7_Z06_reading_eat_anim_eat_36fps.png", "Z_06 reading while eating Wall-nut: anim_eat 24f at 36fps through walker cursor");

        // One real PEA hits the newspaper: only the SHIELD group greys/whitens and recoils.
        rt.SpawnProjectile(new ActorProjectileRequest(0, "PEA", state.X + 1f, state.Y + 40f, state.Row, 3.33f, 20));
        rt.Step();
        await Frames(2);
        Check("B real PEA 20 on Z06: shield130/body270; shieldFlash25, recoil12, bodyFlash0",
            state.ShieldHealth == 130 && state.Health == 270 && state.ShieldJustGotShotCounter == 25 &&
            state.ShieldRecoilCounter == 12 && state.JustGotShotCounter == 0,
            $"shield={state.ShieldHealth} body={state.Health} sf={state.ShieldJustGotShotCounter} rc={state.ShieldRecoilCounter} bf={state.JustGotShotCounter}");
        Check("B shield groups: newspaper paper=SHIELD, hands=OVER_SHIELD, body tracks=BASE",
            body.TrackRenderGroup("Zombie_paper_paper") == ReanimPlayer.RenderGroupShield &&
            body.TrackRenderGroup("Zombie_paper_hands") == ReanimPlayer.RenderGroupOverShield &&
            body.TrackRenderGroup("anim_head1") == ReanimPlayer.RenderGroupBase &&
            body.TrackRenderGroup("Zombie_paper_paper") != ReanimPlayer.RenderGroupBase);
        Check("B Z06 shield flash render: paper gray250/white additive/+3px; hands & head keep body colors, no recoil",
            Near(body.EffectiveTintForTrack("Zombie_paper_paper").R, 250f / 255f) &&
            NearColor(body.EffectiveAdditiveForTrack("Zombie_paper_paper"), Colors.White) &&
            Near(body.EffectiveOffsetXForTrack("Zombie_paper_paper"), 3f) &&
            NearColor(body.EffectiveTintForTrack("Zombie_paper_hands"), Colors.White) &&
            body.EffectiveAdditiveForTrack("Zombie_paper_hands").R < 0.001f &&
            Near(body.EffectiveOffsetXForTrack("Zombie_paper_hands"), 0f) &&
            NearColor(body.EffectiveTintForTrack("anim_head1"), Colors.White) &&
            body.EffectiveAdditiveForTrack("anim_head1").R < 0.001f &&
            body.HasShieldExtraAdditivePass && !body.HasExtraAdditivePass &&
            body.IsTrackVisibleNow("Zombie_paper_paper") && body.IsTrackVisibleNow("Zombie_paper_hands"),
            $"paperTint={C(body.EffectiveTintForTrack("Zombie_paper_paper"))} paperAdd={C(body.EffectiveAdditiveForTrack("Zombie_paper_paper"))} off={body.EffectiveOffsetXForTrack("Zombie_paper_paper")} handsAdd={C(body.EffectiveAdditiveForTrack("Zombie_paper_hands"))}");
        var pPaper = OrderPosition(body, "Zombie_paper_paper");
        var pHands = OrderPosition(body, "Zombie_paper_hands");
        var pHead = OrderPosition(body, "anim_head1");
        Check("B inline pass order: base body/head before SHIELD paper before OVER_SHIELD paper hands", pHead >= 0 && pPaper > pHead && pHands > pPaper,
            $"head={pHead} paper={pPaper} hands={pHands} layers={body.InlineAdditiveLayerCount}");
        await Capture("07_2-7_Z06_newspaper_shield_hit_gray_white_only_paper.png", "Z_06 newspaper shield hit: only paper greys/whitens + 3px recoil; head and hands stay normal");

        for (var i = 0; i < 25; i++) rt.Step();
        await Frames(2);
        Check("B after 25 ticks newspaper shield flash ends; body/paper remain as they were (shield130, no additive)",
            state.ShieldJustGotShotCounter == 0 && state.ShieldRecoilCounter == 0 && state.ShieldHealth == 130 && state.Health == 270 &&
            !body.HasShieldExtraAdditivePass && !body.HasExtraAdditivePass && NearColor(body.ShieldTint, Colors.White) &&
            NearColor(body.ShieldAdditiveColor, Colors.Black),
            $"sf={state.ShieldJustGotShotCounter} rc={state.ShieldRecoilCounter} extra={body.HasExtraAdditivePass} shield={state.ShieldHealth}");

        // Break the remaining 130 shield through the real damage entry (real DropShield -> gasp -> MAD).
        bridge.ApplyDamageToActor(zh.Id, state.ShieldHealth, DamageKind.Normal);
        var madEntry = -1;
        for (var i = 0; i < 700 && madEntry < 0; i++)
        {
            var wasAttacking = state.Phase == ActorPhase.Attacking;
            rt.Step();
            if (!wasAttacking && state.Phase == ActorPhase.Attacking && state.State == NewspaperComponent.StateMad) madEntry = rt.Tick;
        }
        await Frames(2);
        Check("B Z06 shield150 broken -> MAD state after gasp; re-attacks with anim_eat_nopaper (24f, 36fps warm, seek-driven)",
            madEntry > 0 && state.State == NewspaperComponent.StateMad && state.ShieldHealth == 0 && state.ShieldType == 0 && state.Health == 270 &&
            body.CurrentAnimation?.Name == "anim_eat_nopaper" && body.CurrentAnimation?.FrameCount == 24 &&
            Near(body.Speed, 3f, 0.001f) && !body.AutoAdvance && body.Definition?.Fps == 12f && state.EatAnimTime < 0.02f,
            $"madEntry={madEntry} state={state.State} anim={body.CurrentAnimation?.Name} frames={body.CurrentAnimation?.FrameCount} speed={body.Speed:F3} auto={body.AutoAdvance} eatT={state.EatAnimTime:F3} body={state.Health}");
        if (madEntry < 0 || body.CurrentAnimation?.Name != "anim_eat_nopaper") { lv.QueueFree(); await Frames(3); return; }
        var markMad = audio.CueLog.Count;
        var madChecks = new Dictionary<int, bool>();
        for (var i = 1; i <= 55; i++)
        {
            rt.Step();
            var n = audio.CueLog.Skip(markMad).Count(c => c.StartsWith("chomp", StringComparison.Ordinal));
            if (i == 9) madChecks[i] = n == 0;
            if (i == 10) madChecks[i] = n == 1;
            if (i == 45) madChecks[i] = n == 1;
            if (i == 46) madChecks[i] = n == 2;
        }
        Check("B MAD anim_eat_nopaper chomp timed events likewise fire at ticks 10 and 46 around its eating entry",
            madChecks.Count == 4 && madChecks.Values.All(v => v),
            $"i9={madChecks.GetValueOrDefault(9)} i10={madChecks.GetValueOrDefault(10)} i45={madChecks.GetValueOrDefault(45)} i46={madChecks.GetValueOrDefault(46)}");
        await Frames(2);
        var tBeforeMad = state.EatAnimTime;
        var curBeforeMad = body.Cursor;
        rt.Step();
        await Frames(2);
        var stepTmad = WrapDelta(tBeforeMad, state.EatAnimTime, 1f);
        var stepCurMad = WrapDelta(curBeforeMad, body.Cursor, 24f - 1f);
        Check("B MAD anim_eat_nopaper cursor advances 36*0.01/24 = .015 normalized / .345 frame per 100Hz tick (not 12fps .005/.115)",
            Near(stepTmad, 0.015f, 0.00008f) && Near(stepCurMad, 0.015f * 23f, 0.004f) && Near(body.Speed, 3f, 0.001f) &&
            body.CurrentAnimation?.Name == "anim_eat_nopaper" && !body.AutoAdvance,
            $"dT={stepTmad:F5} dCursor={stepCurMad:F5} speed={body.Speed:F3} auto={body.AutoAdvance} anim={body.CurrentAnimation?.Name}");
        for (var i = 0; i < 8; i++) rt.Step();
        await Frames(2);
        await Capture("08_2-7_Z06_mad_eat_anim_eat_nopaper_36fps_warm.png", "Z_06 MAD eating Wall-nut: anim_eat_nopaper 24 frames at 36fps warm, seek-driven cursor");

        // Chill halves the cursor to 18fps: .0075 per tick, .1725 cursor frame, chomp gaps 72/62.
        var tPreChill = state.EatAnimTime;
        var curPreChill = body.Cursor;
        var newlyChilled = ActorSimulation.ApplyChill(state, 1000, 0.4f);
        rt.Step();
        await Frames(2);
        var stepTChill = WrapDelta(tPreChill, state.EatAnimTime, 1f);
        var stepCurChill = WrapDelta(curPreChill, body.Cursor, 24f - 1f);
        Check("B chilled MAD: Body.Speed 1.5 (18fps), AutoAdvance=false, .0075 normalized / .1725 frame per tick",
            newlyChilled && state.ChilledTicks == 999 && Near(body.Speed, 1.5f, 0.001f) && !body.AutoAdvance &&
            Near(stepTChill, 0.0075f, 0.00008f) && Near(stepCurChill, 0.0075f * 23f, 0.004f) &&
            body.CurrentAnimation?.Name == "anim_eat_nopaper",
            $"speed={body.Speed:F3} dT={stepTChill:F5} dCur={stepCurChill:F5} auto={body.AutoAdvance} chilled={state.ChilledTicks} anim={body.CurrentAnimation?.Name}");
        var chillMark = audio.CueLog.Count;
        var chilledChompTicks = new List<int>();
        var lastCount = 0;
        for (var i = 0; i < 520 && chilledChompTicks.Count < 5; i++)
        {
            rt.Step();
            var n = audio.CueLog.Skip(chillMark).Count(c => c.StartsWith("chomp", StringComparison.Ordinal));
            if (n > lastCount)
            {
                for (var k = lastCount; k < n; k++) chilledChompTicks.Add(rt.Tick);
                lastCount = n;
            }
        }
        var chilledGaps = new List<int>();
        for (var i = 1; i < chilledChompTicks.Count; i++) chilledGaps.Add(chilledChompTicks[i] - chilledChompTicks[i - 1]);
        Check("B chilled MAD chomp beat gaps alternate 72 and 61/62 ticks (half rate: 24f/18fps), never warm 36/31",
            chilledChompTicks.Count >= 5 && chilledGaps.Take(4).All(g => g == 72 || g is 61 or 62) &&
            chilledGaps.Take(4).Count(g => g == 72) >= 2 && chilledGaps.Take(4).Any(g => g is 61 or 62),
            $"chomps=[{string.Join(",", chilledChompTicks.Select(t => t - chilledChompTicks[0]))}] gaps=[{string.Join(",", chilledGaps)}]");
        await Frames(2);
        await Capture("09_2-7_Z06_mad_chilled_anim_eat_nopaper_18fps.png", "Z_06 MAD chilled eating: anim_eat_nopaper at 18fps via walker cursor");
        rt.Step();
        await Frames(2);
        lv.QueueFree();
        await Frames(3);
    }

    // ================= Scene C: body / helmet hit flash + chilled additive stacking =================
    private async Task RunBodyFlash()
    {
        var picks = new[] { "WALL_NUT", "SUN_SHROOM", "PUFF_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "POTATO_MINE" };
        var (lv, rt, bridge, audio) = await NewBattle("flash_body", picks);
        var planted = PlantWalnut(rt, out _);
        await Frames(2);
        var plantSnap = bridge.SnapshotActors().Where(s => s.IsPlant && s.Row == 1 && s.IsAlive).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (!planted || plantSnap.Handle == 0) { lv.QueueFree(); await Frames(3); return; }
        var y1 = ((IActorHost)bridge).GetRowY(1);
        var zh = bridge.Spawn(new ActorSpawnRequest("Z_08", plantSnap.X + 35f, y1, 1, true, false, string.Empty, Array.Empty<string>()));
        var z1h = bridge.Spawn(new ActorSpawnRequest("Z_01", 610f, ((IActorHost)bridge).GetRowY(0), 0, true, false, string.Empty, Array.Empty<string>()));
        await Frames(2);
        var z8 = FindZombie(lv, zh.Id);
        var z8s = bridge.TryGetActorState(zh.Id);
        var z1 = FindZombie(lv, z1h.Id);
        var z1s = bridge.TryGetActorState(z1h.Id);
        if (z8?.Sprite?.Body is not { } b8 || z8s is null || z1?.Sprite?.Body is not { } b1 || z1s is null)
        {
            lv.QueueFree(); await Frames(3); return;
        }
        var guard = 0;
        while (z8s.Phase != ActorPhase.Attacking && guard++ < 200) rt.Step();
        await Frames(2);
        // r61: Football keeps its original 50px-wide body rect (mZombieRect.left=50, not the
        // generic 36). A PEA spawned at zX+1 has its right edge at X+40 and advances 3.33px
        // per tick, so it only touches the real body boundary on a later board tick. Advance
        // up to the first tick that changes helmet HP, then assert the unchanged flash/render
        // expectations on THAT impact tick instead of assuming a one-Step hit.
        var helmetBeforePea = z8s.HelmetHealth;
        rt.SpawnProjectile(new ActorProjectileRequest(0, "PEA", z8s.X + 1f, z8s.Y + 40f, z8s.Row, 3.33f, 20));
        var peaTicksToHit = 0;
        while (z8s.HelmetHealth == helmetBeforePea && peaTicksToHit < 60) { rt.Step(); peaTicksToHit++; }
        await Frames(2);
        var g250 = 250f / 255f;
        Check("C real PEA 20 on Z08 football: helmet 1400->1380, body270, bodyFlash=25 (TakeHelmDamage), shieldFlash/recoil 0",
            z8s.HelmetHealth == 1380 && z8s.Health == 270 && z8s.JustGotShotCounter == 25 && z8s.ShieldJustGotShotCounter == 0 &&
            z8s.ShieldRecoilCounter == 0 && z8.Sprite?.BodyDefinition?.Name == "Zombie_football",
            $"helm={helmetBeforePea}->{z8s.HelmetHealth} body={z8s.Health} bf={z8s.JustGotShotCounter} sf={z8s.ShieldJustGotShotCounter} rc={z8s.ShieldRecoilCounter} ticksToHit={peaTicksToHit}");
        Check("C Z08 body flash render: whole base reanim gets additive gray250 (helmet incl.), tint white, offset0, no shield pass",
            NearColor(b8.Tint, Colors.White) && Near(b8.ExtraAdditiveColor.R, g250) && b8.ExtraAdditiveColor.G == b8.ExtraAdditiveColor.R &&
            b8.HasExtraAdditivePass && !b8.HasShieldExtraAdditivePass && Near(b8.ShieldOffsetX, 0f) &&
            b8.EffectiveTintForTrack("zombie_football_helmet") == b8.Tint &&
            Near(b8.EffectiveAdditiveForTrack("zombie_football_helmet").R, g250) &&
            Near(b8.EffectiveAdditiveForTrack("anim_head1").R, g250) &&
            b8.TrackRenderGroup("zombie_football_helmet") == ReanimPlayer.RenderGroupBase && b8.TrackRenderGroup("anim_head1") == ReanimPlayer.RenderGroupBase,
            $"tint={C(b8.Tint)} add={C(b8.ExtraAdditiveColor)} pass={b8.HasExtraAdditivePass} shield={b8.HasShieldExtraAdditivePass}");
        await Capture("10_2-7_Z08_football_helmet_hit_body_flash_gray250.png", "Z_08 football helmet hit: whole body+helmet reanim gets the additive gray250 flash (no shield group)");

        // Chilled + hit: additive is ColorAdd(chilled blue tint, gray), normal tint stays blue.
        ActorSimulation.ApplyChill(z1s, 1000, 0.4f);
        bridge.ApplyDamageToActor(z1h.Id, 20, DamageKind.Normal);
        await Frames(2);
        var expectedChilledAdd = new Color(MathF.Min(1f, 75f / 255f + g250), MathF.Min(1f, 75f / 255f + g250), 1f, 1f);
        Check("C chilled + hit: normal tint stays chilled blue; additive = ColorAdd(chilled(75,75,255), gray250) = white",
            z1s.Health == 250 && z1s.ChilledTicks == 1000 && z1s.JustGotShotCounter == 25 &&
            NearColor(b1.Tint, ChilledTint) && NearColor(b1.ExtraAdditiveColor, expectedChilledAdd) &&
            b1.HasExtraAdditivePass && !b1.HasShieldExtraAdditivePass && Near(b1.EffectiveAdditiveForTrack("anim_head1").R, 1f),
            $"tint={C(b1.Tint)} add={C(b1.ExtraAdditiveColor)} expected={C(expectedChilledAdd)} health={z1s.Health}");
        for (var i = 0; i < 12; i++) rt.Step();
        await Frames(2);
        var g130 = 130f / 255f;
        var expectedMid = new Color(75f / 255f + g130, 75f / 255f + g130, 1f, 1f);
        Check("C +12 ticks chilled Z01: bodyFlash 13 -> additive = (205,205,255)/255 layered on blue tint (not replacing it)",
            z1s.JustGotShotCounter == 13 && NearColor(b1.Tint, ChilledTint) && NearColor(b1.ExtraAdditiveColor, expectedMid) &&
            b1.HasExtraAdditivePass,
            $"bf={z1s.JustGotShotCounter} tint={C(b1.Tint)} add={C(b1.ExtraAdditiveColor)} expected={C(expectedMid)}");
        await Capture("11_2-7_Z01_chilled_plus_hitflash_additive_stack.png", "Chilled Z_01 hit: tint remains blue, additive is blue+gray (white at first), walking with health bar-free original look");
        for (var i = 0; i < 13; i++) rt.Step();
        await Frames(2);
        Check("C +25 ticks chilled Z01: hit flash additive is gone, chilled additive/tint remain blue",
            z1s.JustGotShotCounter == 0 && NearColor(b1.Tint, ChilledTint) && NearColor(b1.ExtraAdditiveColor, ChilledTint) && b1.HasExtraAdditivePass,
            $"bf={z1s.JustGotShotCounter} tint={C(b1.Tint)} add={C(b1.ExtraAdditiveColor)}");
        rt.Step();
        await Frames(2);
        lv.QueueFree();
        await Frames(3);
    }
}
