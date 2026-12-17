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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r80 newspaper probe (work/r80-newspaper only): real LevelScene 1-1 battle + real
/// Z_06 actor through ActorSceneBridge.Read -> MAD -> arm/head drops -> death -> fade,
/// plus a BypassShield lethal hit (DropShield(1U) path) and a Z_01 control. Captures
/// 800x600 window frames and asserts on live state, sprite tracks, particles and pixels.
/// </summary>
public partial class R80NewspaperProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "out";
    private int _checks;
    private int _fails;
    private readonly List<string> _summary = new();

    private static T? Field<T>(object o, string n) where T : class =>
        (T?)o.GetType().GetField(n, F)?.GetValue(o);

    private static object? Raw(object o, string n) => o.GetType().GetField(n, F)?.GetValue(o);

    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    private void Log(string s)
    {
        GD.Print("R80 " + s);
        _summary.Add(s);
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        Log($"{(ok ? "CHECK-OK" : "CHECK-FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : ""));
    }

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        GD.Print($"R80 PROBE start out={_out} display={DisplayServer.GetName()} " +
                 $"window={DisplayServer.WindowGetSize()} renderer={RenderingServer.GetCurrentRenderingMethod()}");
        _ = RunAsync();
    }

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private string ProfilesDir => Path.Combine(_out, "profiles");

    private string WriteProfile(string name, int level)
    {
        Directory.CreateDirectory(ProfilesDir);
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R80Newspaper", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 0,
            ["CoinsEarnedTotal"] = 0, ["DidntPurchasePacketUpgrade"] = 0, ["UseSeq"] = 1,
        };
        var path = Path.Combine(ProfilesDir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(o));
        return path;
    }

    private async Task<Image?> Capture(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im is null) { Log("CAPTURE NULL " + file); return null; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var p = Path.Combine(_out, file);
        var err = im.SavePng(p);
        Log($"SHOT {file} err={err} {im.GetWidth()}x{im.GetHeight()}");
        return im;
    }

    private sealed class Booted
    {
        public LevelScene Lv = null!;
        public LevelRuntime Rt = null!;
        public ActorSceneBridge Bridge = null!;
        public LevelAudioBridge Audio = null!;
        public LevelAssets Assets = null!;
    }

    private async Task<Booted> NewBattle(string profile, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(lv, levelId);
        AddChild(lv);
        await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("missing runtime " + levelId);
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var picks = rt.ChooserPoolSeedIds.Take(Math.Max(1, rt.ChooserRequiredCount)).ToArray();
                if (picks.Length == 0) picks = rt.ChooserPoolSeedIds.ToArray();
                if (confirmed) break;
                rt.ConfirmChooser(picks);
                confirmed = true;
                continue;
            }
            if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen) { rt.DevSkipDaveToIdle(); continue; }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle)
            throw new Exception($"never reached Battle {levelId} phase={rt.Phase} tick={rt.TimelineTick}");
        await Frames(2);
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_battleSun", 5000);
        SetField(rt, "_skySunCountdown", 10_000_000);
        rt.Step();
        await Frames(2);
        var b = new Booted
        {
            Lv = lv,
            Rt = rt,
            Bridge = (ActorSceneBridge)(Field<IActorSceneBridge>(lv, "_bridge") ?? rt.Bridge),
            Audio = Field<LevelAudioBridge>(lv, "_audio") ?? throw new Exception("audio bridge missing"),
            Assets = Field<LevelAssets>(lv, "_assets") ?? throw new Exception("assets missing"),
        };
        Log($"BOOT level={levelId} phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Plan.Rows}");
        return b;
    }

    private static IReadOnlyList<ActorSnapshot> Snapshots(LevelRuntime rt) =>
        ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static ZombieActor? GetView(ActorSceneBridge bridge, int handle)
    {
        var dict = (IDictionary?)typeof(ActorSceneBridge).GetField("_actors", F)?.GetValue(bridge);
        if (dict is null) return null;
        var key = (long)handle;
        if (!dict.Contains(key)) return null;
        return dict[key] as ZombieActor;
    }

    private static void ClearTransient(LevelRuntime rt)
    {
        if (Raw(rt, "_coins") is IList cl) cl.Clear();
        if (Raw(rt, "_suns") is IList sl) sl.Clear();
    }

    private static int CueCount(LevelAudioBridge audio, string cue) => audio.CueLog.Count(c => c == cue);

    private static List<string> ParticleImages(ZombieActor view) =>
        view.LimbParticles.Where(p => GodotObject.IsInstanceValid(p) && p.State is not null)
            .Select(p => p.State!.Definition.Image).ToList();

    private static bool HasArmorDropParticle(Node view, string slot = "shield")
    {
        var parent = view.GetParent();
        if (parent is null) return false;
        return parent.GetChildren().OfType<LimbParticleNode>()
            .Any(n => n.Name.ToString().StartsWith("ArmorDropParticle_" + slot + "_", StringComparison.Ordinal));
    }

    private static bool Near(float a, float b, float eps = 0.001f) => MathF.Abs(a - b) <= eps;

    private static (int count, float cx, float cy, int x0, int y0, int x1, int y1) DiffBox(
        Image? a, Image? b, int rx0, int ry0, int rx1, int ry1)
    {
        if (a is null || b is null) return (0, 0, 0, 0, 0, 0, 0);
        rx0 = Math.Max(0, rx0); ry0 = Math.Max(0, ry0);
        rx1 = Math.Min(a.GetWidth() - 1, rx1); ry1 = Math.Min(a.GetHeight() - 1, ry1);
        int n = 0, x0 = 9999, y0 = 9999, x1 = -1, y1 = -1;
        double sx = 0, sy = 0;
        for (var y = ry0; y <= ry1; y++)
        for (var x = rx0; x <= rx1; x++)
        {
            var ca = a.GetPixel(x, y);
            var cb = b.GetPixel(x, y);
            var d = Math.Abs(ca.R - cb.R) + Math.Abs(ca.G - cb.G) + Math.Abs(ca.B - cb.B);
            if (d > 0.10f)
            {
                n++;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
                sx += x; sy += y;
            }
        }
        return n == 0 ? (0, 0, 0, 0, 0, 0, 0) : (n, (float)(sx / n), (float)(sy / n), x0, y0, x1, y1);
    }

    private async Task Free(Booted b)
    {
        if (GodotObject.IsInstanceValid(b.Lv)) { b.Lv.QueueFree(); await Frames(3); }
        GetTree().Paused = false;
    }

    private async Task RunAsync()
    {
        try
        {
            await ScenarioNewspaperFull();
            await ScenarioBypassShieldLethal();
            await ScenarioZ01Control();
        }
        catch (Exception e)
        {
            _fails++;
            GD.PrintErr("R80 EXCEPTION " + e);
            _summary.Add("EXCEPTION " + e);
        }
        Log($"SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails}");
        File.WriteAllLines(Path.Combine(_out, "summary.txt"), _summary);
        Engine.TimeScale = 1;
        GetTree().Quit(_fails == 0 ? 0 : 1);
    }

    // ================================================================ 1. real Z_06 Read -> MAD -> arm/head -> death/fade
    private async Task ScenarioNewspaperFull()
    {
        Log("---- SCENARIO A: real Z_06 reading -> MAD -> arm/head -> death timeline/fade ----");
        var b = await NewBattle(WriteProfile("news-main", 1), "1-1");
        try
        {
            var rt = b.Rt;
            ClearTransient(rt);
            await Frames(2);
            var baseline = await Capture("r80_00_baseline.png");

            rt.SpawnZombieAtForTest("Z_06", 420f, 2);
            await Frames(3);
            var snap = Snapshots(rt).LastOrDefault(s => s.ActorId == "Z_06");
            var handle = snap.Handle;
            var state = b.Bridge.TryGetActorState(handle) ?? throw new Exception("Z_06 state missing");
            var view = GetView(b.Bridge, handle) ?? throw new Exception("Z_06 view missing");
            var body = view.Sprite?.Body ?? throw new Exception("Z_06 body reanim missing");
            Log($"SPAWN handle={handle} statePos=({state.X:F2},{state.Y:F2}) hp={state.Health} shield={state.ShieldHealth}/{state.ShieldMaxHealth} type={state.ShieldType} state={state.State} phase={state.Phase} viewPos=({view.Position.X:F1},{view.Position.Y:F1}) spritePos=({view.Sprite!.Position.X:F1},{view.Sprite.Position.Y:F1})");

            Check("Z_06 data opts into DamageStates + Death",
                state.Definition.DamageStates is not null && state.Definition.Death is not null,
                $"damage={state.Definition.DamageStates is not null} death={state.Definition.Death is not null} armTrack={state.Definition.DamageStates?.ArmTrack} anim={state.Definition.Death?.Animation}");
            Check("Z_06 reading spawn: hp270 shield150 type2 StateReading",
                state.Health == 270 && state.ShieldHealth == 150 && state.ShieldType == 2 &&
                state.State == NewspaperComponent.StateReading && state.IsAlive,
                $"hp={state.Health} shield={state.ShieldHealth}/{state.ShieldType} state={state.State} alive={state.IsAlive}");
            Check("Z_06 reading tracks: paper+hands+leftarm_lower+leftarm_upper+head visible",
                body.IsTrackVisibleNow("Zombie_paper_paper") && body.IsTrackVisibleNow("Zombie_paper_hands") &&
                body.IsTrackVisibleNow("Zombie_paper_leftarm_lower") && body.IsTrackVisibleNow("Zombie_paper_leftarm_upper") &&
                body.IsTrackVisibleNow("anim_head1"),
                $"paper={body.IsTrackVisibleNow("Zombie_paper_paper")} hands={body.IsTrackVisibleNow("Zombie_paper_hands")} lower={body.IsTrackVisibleNow("Zombie_paper_leftarm_lower")} upper={body.IsTrackVisibleNow("Zombie_paper_leftarm_upper")} head={body.IsTrackVisibleNow("anim_head1")} anim={body.CurrentAnimation?.Name}");
            Check("Z_06 spawn has no death timeline yet", !state.DeathStarted && state.CorpseFade == -1 && state.DeathTicks == 0,
                $"deathStarted={state.DeathStarted} corpseFade={state.CorpseFade} deathTicks={state.DeathTicks}");
            await Capture("r80_01_reading.png");

            // Gate: body below 2/3 while paper attached + READING must not drop the arm.
            var diedGate = b.Bridge.ApplyDamageToActor(handle, 100, DamageKind.Normal, DamageFlags.BypassShield);
            await Frames(2);
            var bodyFlash = view.Sprite.Modulate;
            Check("READING+BypassShield body 100 -> hp170, arm NOT dropped (shield type + reading gates)",
                !diedGate && state.Health == 170 && state.ShieldHealth == 150 && state.ShieldType == 2 &&
                state.State == NewspaperComponent.StateReading && !state.ArmDropped && !state.ArmDropPending &&
                !state.ArmDropParticleRequested && view.LimbParticles.Count == 0,
                $"died={diedGate} hp={state.Health} shield={state.ShieldHealth}/{state.ShieldType} state={state.State} arm={state.ArmDropped}/{state.ArmDropPending}/{state.ArmDropParticleRequested} particles={view.LimbParticles.Count}");
            Check("READING arm tracks still visible after gated hit",
                body.IsTrackVisibleNow("Zombie_paper_leftarm_lower") && body.IsTrackVisibleNow("Zombie_paper_hands"),
                $"lower={body.IsTrackVisibleNow("Zombie_paper_leftarm_lower")} hands={body.IsTrackVisibleNow("Zombie_paper_hands")} spriteModulate={bodyFlash}");
            await Capture("r80_02_reading_bypass100_gated.png");

            // Break the paper with the dedicated TakeShieldDamage path (same as bowling).
            var ripBefore = CueCount(b.Audio, "newspaper_rip");
            var absorbed = b.Bridge.ApplyShieldOnlyDamage(handle, 150);
            await Frames(2);
            Check("shield-only 150 breaks paper: shield0 type0 hp170 alive, rip cue once, paper track hidden",
                absorbed == 150 && state.Health == 170 && state.ShieldHealth == 0 && state.ShieldType == 0 &&
                state.State == NewspaperComponent.StateReading && state.IsAlive &&
                CueCount(b.Audio, "newspaper_rip") == ripBefore + 1 && !state.ArmDropped &&
                !body.IsTrackVisibleNow("Zombie_paper_paper") && body.IsTrackVisibleNow("Zombie_paper_hands") &&
                HasArmorDropParticle(view),
                $"absorbed={absorbed} hp={state.Health} shield={state.ShieldHealth}/{state.ShieldType} state={state.State} rip={CueCount(b.Audio, "newspaper_rip") - ripBefore} paperVisible={body.IsTrackVisibleNow("Zombie_paper_paper")} hands={body.IsTrackVisibleNow("Zombie_paper_hands")} armorParticle={HasArmorDropParticle(view)}");
            await Capture("r80_03_shield_broken_gasp.png");

            var gasp = 0;
            while (state.State != NewspaperComponent.StateMad && gasp < 500) { rt.Step(); gasp++; }
            Log($"MAD reached after {gasp} steps from shield break; x={state.X:F2} hp={state.Health}");
            Check("Read -> MADDENING anim_gasp 163 ticks -> MAD (164 Steps incl. entry), still alive/paperless",
                state.State == NewspaperComponent.StateMad && gasp == 164 && state.IsAlive &&
                state.Health == 170 && state.ShieldHealth == 0 && state.ShieldType == 0,
                $"state={state.State} gaspSteps={gasp} hp={state.Health} shield={state.ShieldHealth}/{state.ShieldType}");
            Check("MAD speed .89...91, rarrgh cue, no arm drop before a post-MAD body hit",
                state.Speed is >= 0.89f and <= 0.91f && b.Audio.CueLog.Contains("newspaper_rarrgh") &&
                !state.ArmDropped && !state.HeadDropped,
                $"speed={state.Speed} rarrgh={b.Audio.CueLog.Contains("newspaper_rarrgh")} arm={state.ArmDropped} head={state.HeadDropped}");
            await Frames(2);
            Log($"MAD visual: anim={body.CurrentAnimation?.Name} paperVisible={body.IsTrackVisibleNow("Zombie_paper_paper")} hands={body.IsTrackVisibleNow("Zombie_paper_hands")} lower={body.IsTrackVisibleNow("Zombie_paper_leftarm_lower")} headOverride={(body.TrackImageOverrides.TryGetValue("anim_head1", out var madHead) ? madHead : "<none>")}");
            Check("MAD visual uses paperless walk + mad head override, paper hidden",
                body.CurrentAnimation?.Name == "anim_walk_nopaper" &&
                !body.IsTrackVisibleNow("Zombie_paper_paper") &&
                body.IsTrackVisibleNow("Zombie_paper_hands") &&
                body.IsTrackVisibleNow("Zombie_paper_leftarm_lower") &&
                body.TrackImageOverrides.TryGetValue("anim_head1", out var madHeadSymbol) &&
                madHeadSymbol == "IMAGE_REANIM_ZOMBIE_PAPER_MADHEAD",
                $"anim={body.CurrentAnimation?.Name} paper={body.IsTrackVisibleNow("Zombie_paper_paper")} hands={body.IsTrackVisibleNow("Zombie_paper_hands")} lower={body.IsTrackVisibleNow("Zombie_paper_leftarm_lower")} override={(body.TrackImageOverrides.TryGetValue("anim_head1", out var mh) ? mh : "<none>")}");
            await Capture("r80_04_mad.png");

            // MAD body hit crosses the arm threshold: hp 170 (<180) -> DropArm.
            var limbCueBefore = CueCount(b.Audio, "zombie_died");
            var diedArm = b.Bridge.ApplyDamageToActor(handle, 80, DamageKind.Normal);
            await Frames(3);
            var imgsArm = ParticleImages(view);
            Check("MAD body 80 -> hp90: ArmDropped (<180), hp90 is NOT below 90 so no head drop, zombie still alive",
                !diedArm && state.IsAlive && state.Health == 90 && state.ArmDropped && !state.HeadDropped &&
                state.ArmDropParticleRequested && !state.ArmDropPending && bodyFlash.A == 1f,
                $"died={diedArm} alive={state.IsAlive} hp={state.Health} arm={state.ArmDropped} head={state.HeadDropped} armParticleRequested={state.ArmDropParticleRequested} pending={state.ArmDropPending}");
            Check("newspaper arm visuals: paper_hands + leftarm_lower hidden, leftarm_upper -> UPPER2",
                !body.IsTrackVisibleNow("Zombie_paper_hands") &&
                !body.IsTrackVisibleNow("Zombie_paper_leftarm_lower") &&
                body.IsTrackVisibleNow("Zombie_paper_leftarm_upper") &&
                body.TrackImageOverrides.TryGetValue("Zombie_paper_leftarm_upper", out var upperImg) &&
                upperImg == "IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_UPPER2",
                $"hands={body.IsTrackVisibleNow("Zombie_paper_hands")} lower={body.IsTrackVisibleNow("Zombie_paper_leftarm_lower")} upperVisible={body.IsTrackVisibleNow("Zombie_paper_leftarm_upper")} upperOverride={(body.TrackImageOverrides.TryGetValue("Zombie_paper_leftarm_upper", out var ui) ? ui : "<none>")}");
            Check("DropArm spawns the newspaper arm particle reanim/Zombie_paper_leftarm_lower.png once + zombie_died cue",
                imgsArm.Count(i => i == "reanim/Zombie_paper_leftarm_lower.png") == 1 && view.LimbParticles.Count == 1 &&
                CueCount(b.Audio, "zombie_died") == limbCueBefore + 1,
                $"particles=[{string.Join(",", imgsArm)}] count={view.LimbParticles.Count} diedCueDelta={CueCount(b.Audio, "zombie_died") - limbCueBefore}");
            if (view.LimbParticles.FirstOrDefault() is { State: { } armParticleState })
                Log($"ARM particle image={armParticleState.Definition.Image} age={armParticleState.Age} pos=({armParticleState.X:F1},{armParticleState.Y:F1}) duration={armParticleState.Definition.DurationTicks} groundOffset={armParticleState.Definition.GroundOffsetY} launch={armParticleState.Definition.LaunchSpeed}");
            await Capture("r80_05_arm_dropped.png");

            // Head threshold: 90 is not below 1/3 max; 89 is.
            Check("head threshold boundary: hp90 is NOT below 90 -> HeadDropped false after the arm hit",
                state.IsAlive && state.Health == 90 && state.HeadDropped == false,
                $"hp={state.Health} head={state.HeadDropped}");
            var died89 = b.Bridge.ApplyDamageToActor(handle, 1, DamageKind.Normal);
            await Frames(3);
            var imgsHead = ParticleImages(view);
            var glasses = view.LimbParticles.FirstOrDefault(p => GodotObject.IsInstanceValid(p) &&
                p.State is not null && p.State.Definition.Image == "reanim/Zombie_paper_glasses.png");
            Check("hp89 -> HeadDropped true, alive, head particle requested",
                !died89 && state.IsAlive && state.Health == 89 && state.HeadDropped &&
                state.HeadDropParticleRequested && state.HeadDropPending == false && state.ArmDropped,
                $"died={died89} alive={state.IsAlive} hp={state.Health} head={state.HeadDropped} headParticleRequested={state.HeadDropParticleRequested} arm={state.ArmDropped}");
            Check("newspaper head visuals hidden: anim_head1 + anim_head_glasses + anim_hairpiece + anim_hair",
                !body.IsTrackVisibleNow("anim_head1") && !body.IsTrackVisibleNow("anim_head_glasses") &&
                !body.IsTrackVisibleNow("anim_hairpiece") && !body.IsTrackVisibleNow("anim_hair"),
                $"head={body.IsTrackVisibleNow("anim_head1")} glasses={body.IsTrackVisibleNow("anim_head_glasses")} hairpiece={body.IsTrackVisibleNow("anim_hairpiece")} hair={body.IsTrackVisibleNow("anim_hair")}");
            Check("DropHead spawns PARTICLE_ZOMBIE_NEWSPAPER_HEAD: 3 live particles = paper arm + head + glasses",
                imgsHead.Count == 3 &&
                imgsHead.Count(i => i == "particles/ZombieHead.png") == 1 &&
                imgsHead.Count(i => i == "reanim/Zombie_paper_glasses.png") == 1 &&
                imgsHead.Count(i => i == "reanim/Zombie_paper_leftarm_lower.png") == 1,
                $"particles=[{string.Join(",", imgsHead)}] count={view.LimbParticles.Count}");
            var gs = glasses?.State;
            Check("newspaper glasses emitter carries original params (180 ticks, speed 5.0, angle150..170, spin +/-1720)",
                gs is not null &&
                gs.Definition.DurationTicks == 180 && gs.Definition.ParticleDurationTicks == 180 &&
                Near(gs.Definition.LaunchSpeed, 5.0f, 0.001f) && Near(gs.Definition.LaunchAngleMin, 150f, 0.001f) &&
                Near(gs.Definition.LaunchAngleMax, 170f, 0.001f) && gs.Definition.SpinSpeedMax == 1720f &&
                Near(gs.Definition.GravityPerTick, 0.17f, 0.0001f) && Near(gs.Definition.Scale, 0.8f, 0.001f),
                gs is null ? "glasses node missing" : $"img={gs.Definition.Image} dur={gs.Definition.DurationTicks}/{gs.Definition.ParticleDurationTicks} speed={gs.Definition.LaunchSpeed} angle={gs.Definition.LaunchAngleMin}..{gs.Definition.LaunchAngleMax} spin={gs.Definition.SpinSpeedMin}..{gs.Definition.SpinSpeedMax} pos=({gs.X:F1},{gs.Y:F1}) age={gs.Age}");
            await Capture("r80_06_head_dropped.png");

            // Lethal 89 damage: PlayDeathAnim's data-driven timeline begins on this tick.
            var fallingBefore = CueCount(b.Audio, "zombie_falling");
            var diedFinal = b.Bridge.ApplyDamageToActor(handle, 89, DamageKind.Normal);
            var animTicks = state.DeathAnimationTicks;
            Check("lethal 89: died, hp0, Dying, DeathStarted, anim_death (no alt), rate24..30, 36 frames -> 120..150 ticks",
                diedFinal && !state.IsAlive && state.Health == 0 && state.Phase == ActorPhase.Dying &&
                state.DeathStarted && state.DeathAnimation == "anim_death" &&
                state.DeathRateFps is >= 24f and <= 30f &&
                animTicks == (int)MathF.Ceiling(36f / state.DeathRateFps * 100f) && animTicks is >= 120 and <= 150 &&
                state.CorpseFade == -1 && state.DeathTicks == 0 && !state.RemoveRequested &&
                Snapshots(rt).Any(s => s.Handle == handle) &&
                state.Definition.Death!.FramesFor(state.DeathAnimation) == 36,
                $"died={diedFinal} hp={state.Health} phase={state.Phase} deathStarted={state.DeathStarted} anim={state.DeathAnimation} rate={state.DeathRateFps:F3} animTicks={animTicks} corpseFade={state.CorpseFade} ticks={state.DeathTicks} remove={state.RemoveRequested}");
            Check("lethal hit does not duplicate rip/limb cues; falling cue not yet fired",
                CueCount(b.Audio, "newspaper_rip") == ripBefore + 1 &&
                CueCount(b.Audio, "zombie_falling") == fallingBefore &&
                !state.FallingSoundTriggered,
                $"rip={CueCount(b.Audio, "newspaper_rip")} falling={CueCount(b.Audio, "zombie_falling")}");
            await Frames(3);
            var t0Alpha = view.Sprite!.Modulate.A;
            var t0Anim = body.CurrentAnimation?.Name ?? "";
            var t0Auto = body.AutoAdvance;
            Check("death t0 visual: anim_death seek-controlled (AutoAdvance=false), Sprite visible alpha1",
                view.Sprite.Visible && Near(t0Alpha, 1f) && t0Anim == "anim_death" && !t0Auto,
                $"anim={t0Anim} autoAdvance={t0Auto} spriteVisible={view.Sprite.Visible} modulate=({view.Sprite.Modulate.R:F2},{view.Sprite.Modulate.G:F2},{view.Sprite.Modulate.B:F2},{t0Alpha:F2}) deathTicks={state.DeathTicks} frame={state.DeathAnimationFrame:F2}");
            await Capture("r80_07_death_t0.png");

            int removedAt = -1, holdAt = -1, fade5At = -1;
            float holdAlpha = -1f, fade5Alpha = -1f, fadeSpriteAlpha = -1f;
            Image? holdShot = null, fadeShot = null;
            var at202Present = false;
            for (var i = 1; i <= animTicks + 160; i++)
            {
                rt.Step();
                if (i == Math.Max(1, animTicks / 2))
                {
                    await Frames(2);
                    await Capture("r80_08_death_mid.png");
                    Log($"DEATH mid +{i}: DeathTicks={state.DeathTicks} frame={state.DeathAnimationFrame:F2} animTime={state.DeathAnimTime:F4} CorpseFade={state.CorpseFade} alpha={state.CorpseAlpha:F2} spriteAnim={body.CurrentAnimation?.Name}");
                }
                if (i == 202)
                {
                    at202Present = Snapshots(rt).Any(s => s.Handle == handle);
                    await Frames(2);
                    await Capture("r80_09_death_t202_still_present.png");
                    Log($"DEATH +202: inBridge={at202Present} RemoveRequested={state.RemoveRequested} DeathTicks={state.DeathTicks} CorpseFade={state.CorpseFade} CorpseAlpha={state.CorpseAlpha:F2} Phase={state.Phase} spriteVisible={view.Sprite.Visible} modulateA={view.Sprite.Modulate.A:F2}");
                    Check("no legacy hard-delete at +202: real Z_06 corpse still in bridge, not RemoveRequested, fully opaque, death cursor advanced",
                        at202Present && !state.RemoveRequested && state.DeathTicks == 202 &&
                        state.CorpseFade >= 10 && state.CorpseFade <= 100 && Near(state.CorpseAlpha, 1f) &&
                        state.Phase == ActorPhase.Dying && view.Sprite.Visible && Near(view.Sprite.Modulate.A, 1f),
                        $"inBridge={at202Present} removed={state.RemoveRequested} ticks={state.DeathTicks} fade={state.CorpseFade} alpha={state.CorpseAlpha:F2} phase={state.Phase}");
                }
                if (state.CorpseFade >= 0 && holdAt < 0)
                {
                    holdAt = i;
                    holdAlpha = state.CorpseAlpha;
                    await Frames(2);
                    holdShot = await Capture("r80_10_death_landed_hold.png");
                    Log($"DEATH land/hold +{i}: DeathTicks={state.DeathTicks} animFrame={state.DeathAnimationFrame:F2} animTime={state.DeathAnimTime:F4} CorpseFade={state.CorpseFade} alpha={state.CorpseAlpha:F2} spriteModulateA={view.Sprite.Modulate.A:F2} bodyAnim={body.CurrentAnimation?.Name}");
                    Check("corpse hold starts exactly when the 36-frame clip completes: CorpseFade=99, alpha=1, sprite modulate=1",
                        i == animTicks && state.CorpseFade == 99 && Near(state.CorpseAlpha, 1f) &&
                        Near(view.Sprite.Modulate.A, 1f) && state.DeathTicks == animTicks &&
                        state.DeathAnimTime >= 1f && body.CurrentAnimation?.Name == "anim_death",
                        $"at=+{i} animTicks={animTicks} fade={state.CorpseFade} alpha={state.CorpseAlpha:F2} spriteA={view.Sprite.Modulate.A:F2} animTime={state.DeathAnimTime:F4}");
                }
                if (state.CorpseFade == 5)
                {
                    fade5At = i;
                    fade5Alpha = state.CorpseAlpha;
                    await Frames(2);
                    fadeSpriteAlpha = view.Sprite.Modulate.A;
                    fadeShot = await Capture("r80_11_death_fade_half.png");
                    Check("mZombieFade=5 -> CorpseAlpha=0.5 and Sprite.Modulate.A=0.5 (sprite still present, not RemoveRequested)",
                        Near(fade5Alpha, 0.5f) && Near(fadeSpriteAlpha, 0.5f) && state.IsAlive == false &&
                        !state.RemoveRequested && state.Phase == ActorPhase.Dying &&
                        Snapshots(rt).Any(s => s.Handle == handle),
                        $"at=+{i} fade={state.CorpseFade} stateAlpha={fade5Alpha:F3} spriteAlpha={fadeSpriteAlpha:F3} remove={state.RemoveRequested} phase={state.Phase}");
                }
                if (!Snapshots(rt).Any(s => s.Handle == handle))
                {
                    removedAt = i;
                    break;
                }
            }
            await Frames(2);
            var afterShot = await Capture("r80_12_death_removed.png");
            Log($"DEATH removedAt=+{removedAt} animTicks={animTicks} rate={state.DeathRateFps:F3} holdAt=+{holdAt} fade5At=+{fade5At} deathTicks={state.DeathTicks} corpseFade={state.CorpseFade} deathAnimTime={state.DeathAnimTime} viewStillBound={GetView(b.Bridge, handle) is not null} fallingCueCount={CueCount(b.Audio, "zombie_falling")}");
            Check("corpse is held from +animTicks, alpha starts <1 at +animTicks+90, fades each tick, removed at +animTicks+99",
                holdAt == animTicks && fade5At == animTicks + 94 && removedAt == animTicks + 99 && removedAt > 202,
                $"hold=+{holdAt} fade5=+{fade5At} removed=+{removedAt} expected={animTicks}/{animTicks + 94}/{animTicks + 99}");
            Check("after removal: RemoveRequested, Phase Dead, CorpseFade 0, DeathTicks=animTicks+99, DeathAnimTime=1, view unbound from bridge",
                state.RemoveRequested && state.Phase == ActorPhase.Dead && state.CorpseFade == 0 &&
                state.CorpseAlpha == 0f && state.DeathTicks == animTicks + 99 && Near(state.DeathAnimTime, 1f) &&
                GetView(b.Bridge, handle) is null && !Snapshots(rt).Any(s => s.Handle == handle),
                $"remove={state.RemoveRequested} phase={state.Phase} fade={state.CorpseFade} alpha={state.CorpseAlpha} ticks={state.DeathTicks} animTime={state.DeathAnimTime} viewBound={GetView(b.Bridge, handle) is not null}");
            Check("zombie_falling cue fires exactly once during the death clip; 36-frame clip shown (not 12fps auto 39-frame normal clip)",
                CueCount(b.Audio, "zombie_falling") == fallingBefore + 1 && state.FallingSoundTriggered &&
                state.DeathAnimationTicks == animTicks && animTicks <= 150,
                $"fallingDelta={CueCount(b.Audio, "zombie_falling") - fallingBefore} triggered={state.FallingSoundTriggered} animTicks={animTicks}");

            // Pixel proof: baseline vs fully-held corpse vs mid-fade corpse vs removed. Lower body ROI avoids the airborne head+glasses particles.
            if (baseline is not null && holdShot is not null && fadeShot is not null && afterShot is not null)
            {
                var dh = DiffBox(baseline, holdShot, 300, 220, 570, 420);
                var df = DiffBox(baseline, fadeShot, 300, 220, 570, 420);
                var da = DiffBox(baseline, afterShot, 300, 220, 570, 420);
                Log($"PIXEL fade ROI(300,220)-(570,420): hold count={dh.count} bbox=({dh.x0},{dh.y0})-({dh.x1},{dh.y1}) | fade5 count={df.count} bbox=({df.x0},{df.y0})-({df.x1},{df.y1}) | removed count={da.count}");
                Check("real window pixels: corpse changes pixels at hold, mid-fade differs less than hold, removed leaves baseline",
                    dh.count > 0 && df.count > 0 && df.count < dh.count && da.count < df.count,
                    $"hold={dh.count} fade5={df.count} removed={da.count}");
            }
        }
        finally { await Free(b); }
    }

    // ================================================================ 2. lethal BypassShield: PlayDeathAnim DropShield(1U)
    private async Task ScenarioBypassShieldLethal()
    {
        Log("---- SCENARIO B: lethal BypassShield while READ -> DropShield(1U) equivalent ----");
        var b = await NewBattle(WriteProfile("news-bypass", 1), "1-1");
        try
        {
            var rt = b.Rt;
            ClearTransient(rt);
            rt.SpawnZombieAtForTest("Z_06", 420f, 2);
            await Frames(3);
            var handle = Snapshots(rt).Last(s => s.ActorId == "Z_06").Handle;
            var state = b.Bridge.TryGetActorState(handle) ?? throw new Exception("Z_06 state missing");
            var view = GetView(b.Bridge, handle) ?? throw new Exception("Z_06 view missing");
            var body = view.Sprite!.Body!;
            Check("bypass scenario starts READING with paper+shield attached",
                state.State == NewspaperComponent.StateReading && state.Health == 270 &&
                state.ShieldHealth == 150 && state.ShieldType == 2 && body.IsTrackVisibleNow("Zombie_paper_paper"),
                $"state={state.State} hp={state.Health} shield={state.ShieldHealth}/{state.ShieldType} paper={body.IsTrackVisibleNow("Zombie_paper_paper")}");
            var ripBefore = CueCount(b.Audio, "newspaper_rip");
            var died = b.Bridge.ApplyDamageToActor(handle, 400, DamageKind.Normal, DamageFlags.BypassShield);
            await Frames(3);
            var imgs = ParticleImages(view);
            var glasses = view.LimbParticles.FirstOrDefault(p => GodotObject.IsInstanceValid(p) &&
                p.State is not null && p.State.Definition.Image == "reanim/Zombie_paper_glasses.png");
            var head = view.LimbParticles.FirstOrDefault(p => GodotObject.IsInstanceValid(p) &&
                p.State is not null && p.State.Definition.Image == "particles/ZombieHead.png");
            Check("BypassShield lethal 400: hp0, Dying, DeathStarted anim_death even though paper had 150 HP",
                died && !state.IsAlive && state.Health == 0 && state.Phase == ActorPhase.Dying &&
                state.DeathStarted && state.DeathAnimation == "anim_death" &&
                state.DeathRateFps is >= 24f and <= 30f && state.DeathAnimationTicks is >= 120 and <= 150 &&
                state.DeathTicks == 0 && !state.RemoveRequested,
                $"died={died} hp={state.Health} phase={state.Phase} deathStarted={state.DeathStarted} anim={state.DeathAnimation} rate={state.DeathRateFps:F3} animTicks={state.DeathAnimationTicks}");
            Check("PlayDeathAnim DropShield(1U): untouched newspaper detached (shield0/type0) + newspaper_rip once, not suppressed",
                state.ShieldHealth == 0 && state.ShieldType == 0 && !state.ShieldDropParticleSuppressed &&
                CueCount(b.Audio, "newspaper_rip") == ripBefore + 1,
                $"shield={state.ShieldHealth}/{state.ShieldType} suppressed={state.ShieldDropParticleSuppressed} ripDelta={CueCount(b.Audio, "newspaper_rip") - ripBefore}");
            Check("DropShield visuals after lethal: paper detached (track not visible) + paper drop particle spawned + death anim active",
                !body.IsTrackVisibleNow("Zombie_paper_paper") &&
                HasArmorDropParticle(view) && body.CurrentAnimation?.Name == "anim_death",
                $"paper={body.IsTrackVisibleNow("Zombie_paper_paper")} armorParticle={HasArmorDropParticle(view)} anim={body.CurrentAnimation?.Name}");
            Check("BypassShield lethal dropped head and spawned newspaper head+glasses emitters (no arm drop at health0)",
                state.HeadDropped && !state.ArmDropped && state.HeadDropParticleRequested &&
                head is not null && glasses is not null &&
                imgs.Count(i => i == "particles/ZombieHead.png") == 1 &&
                imgs.Count(i => i == "reanim/Zombie_paper_glasses.png") == 1,
                $"head={state.HeadDropped} arm={state.ArmDropped} particles=[{string.Join(",", imgs)}]");
            Check("death t0 sprite uses seek-driven anim_death at alpha1",
                view.Sprite.Visible && Near(view.Sprite.Modulate.A, 1f) && !body.AutoAdvance,
                $"visible={view.Sprite.Visible} spriteA={view.Sprite.Modulate.A:F2} auto={body.AutoAdvance}");
            await Capture("r80_13_bypass_lethal_shield_dropped.png");

            var ripAfter = CueCount(b.Audio, "newspaper_rip");
            for (var i = 0; i < 12; i++) rt.Step();
            await Frames(2);
            await Capture("r80_13b_bypass_death_mid.png");
            Check("no duplicate newspaper_rip after lethal DropShield; corpse still on the death timeline",
                CueCount(b.Audio, "newspaper_rip") == ripAfter && state.DeathStarted &&
                state.DeathTicks == 12 && state.CorpseFade == -1 && !state.RemoveRequested &&
                Snapshots(rt).Any(s => s.Handle == handle),
                $"rip={CueCount(b.Audio, "newspaper_rip")} deathTicks={state.DeathTicks} fade={state.CorpseFade} remove={state.RemoveRequested}");
        }
        finally { await Free(b); }
    }

    // ================================================================ 3. Z_01 control after shared gate/simulation changes
    private async Task ScenarioZ01Control()
    {
        Log("---- SCENARIO C: Z_01 ordinary zombie regression control ----");
        var b = await NewBattle(WriteProfile("z01-control", 1), "1-1");
        try
        {
            var rt = b.Rt;
            ClearTransient(rt);
            rt.SpawnZombieAtForTest("Z_01", 420f, 2);
            await Frames(3);
            var handle = Snapshots(rt).Last(s => s.ActorId == "Z_01").Handle;
            var state = b.Bridge.TryGetActorState(handle) ?? throw new Exception("Z_01 state missing");
            var view = GetView(b.Bridge, handle) ?? throw new Exception("Z_01 view missing");
            var body = view.Sprite!.Body!;
            var diedArm = b.Bridge.ApplyDamageToActor(handle, 100, DamageKind.Normal);
            await Frames(3);
            var armImgs = ParticleImages(view);
            Check("Z_01 body100 -> hp170 ArmDropped (unchanged), ordinary ZombieArm particle, outerarm override",
                !diedArm && state.Health == 170 && state.ArmDropped && !state.HeadDropped &&
                state.ArmDropParticleRequested && armImgs.Count(i => i == "particles/ZombieArm.png") == 1 &&
                !body.IsTrackVisibleNow("Zombie_outerarm_lower") &&
                body.IsTrackVisibleNow("Zombie_outerarm_upper") &&
                body.TrackImageOverrides.TryGetValue("Zombie_outerarm_upper", out var upperImage) &&
                upperImage == "IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2",
                $"died={diedArm} hp={state.Health} arm={state.ArmDropped} head={state.HeadDropped} particles=[{string.Join(",", armImgs)}] lower={body.IsTrackVisibleNow("Zombie_outerarm_lower")} upper={body.IsTrackVisibleNow("Zombie_outerarm_upper")} override={(body.TrackImageOverrides.TryGetValue("Zombie_outerarm_upper", out var ui) ? ui : "<none>")}");
            await Capture("r80_14_z01_arm_dropped.png");

            var died = b.Bridge.ApplyDamageToActor(handle, 1000, DamageKind.Normal);
            var animTicks = state.DeathAnimationTicks;
            var clip = state.DeathAnimation;
            Check("Z_01 lethal -> DeathStarted; anim_death(39f) or anim_death2(33f) still selected by Rand(100)>50; rate24..30",
                died && state.DeathStarted && clip is "anim_death" or "anim_death2" &&
                state.DeathRateFps is >= 24f and <= 30f &&
                animTicks == (int)MathF.Ceiling((clip == "anim_death2" ? 33f : 39f) / state.DeathRateFps * 100f) &&
                state.CorpseFade == -1 && state.DeathTicks == 0 && Snapshots(rt).Any(s => s.Handle == handle),
                $"died={died} anim={clip} rate={state.DeathRateFps:F3} animTicks={animTicks} corpseFade={state.CorpseFade} ticks={state.DeathTicks}");
            await Frames(2);
            await Capture("r80_15_z01_death_t0.png");
            var removedAt = -1;
            var at202 = false;
            for (var i = 1; i <= animTicks + 150; i++)
            {
                rt.Step();
                if (i == 202) at202 = Snapshots(rt).Any(s => s.Handle == handle);
                if (!Snapshots(rt).Any(s => s.Handle == handle)) { removedAt = i; break; }
            }
            await Frames(2);
            await Capture("r80_16_z01_removed.png");
            Check("Z_01 ordinary death timeline unchanged: present at +202, removed at animTicks+99, CorpseFade 0",
                at202 && removedAt == animTicks + 99 && removedAt > 202 &&
                state.RemoveRequested && state.Phase == ActorPhase.Dead && state.CorpseFade == 0 &&
                state.DeathTicks == animTicks + 99,
                $"at202={at202} removedAt=+{removedAt} expected=+{animTicks + 99} corpseFade={state.CorpseFade} deathTicks={state.DeathTicks} phase={state.Phase}");
        }
        finally { await Free(b); }
    }
}
