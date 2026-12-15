using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r24 conehead walk-slide development probe. Runs the real Actor + Zombie reanim at
/// startup_slice for Z_01 and Z_02 on both anim_walk and anim_walk2 (100 Hz steps):
///  - world X per tick must equal the PLAYING clip's own _ground delta * ppu * rate/100;
///  - rendered cursor must be the state cursor; average pace must be original (0.47x);
///  - the planted foot's world X movement must stay small while the other foot swings;
///  - 30/60/144 FPS tick sampling of Z_02 must yield the same X/cursor/foot sync.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --quit-after 6000 --path . res://src/Dev/ZombieWalkSyncProbe.tscn
/// </summary>
public partial class ZombieWalkSyncProbe : Node2D
{
    private ActorCatalog _catalog = null!;
    private LevelAssets _assets = null!;
    private ReanimAssetLibrary _library = null!;
    private Node2D _checkRoot = null!;
    private int _checks;
    private int _failures;

    private static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "CONEWALK " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        try
        {
            _catalog = ActorCatalog.LoadEmbedded();
            _assets = new LevelAssets();
            _library = _assets.ReanimLibrary ?? throw new InvalidOperationException("no reanim library");
            GD.Print("CONEWALK assetRoot=" + _assets.AssetRoot);
            _checkRoot = new Node2D { Name = "CheckRoot" };
            AddChild(_checkRoot);
            RunChecks();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("CONEWALK EXCEPTION " + ex);
        }
        GD.Print("CONEWALK SUMMARY checks=" + _checks + " failures=" + _failures);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunChecks()
    {
        var z01 = _catalog.Get("Z_01");
        var z02 = _catalog.Get("Z_02");
        var w01 = z01.Walk!;
        var w02 = z02.Walk!;
        Check("Z_02 walk data: ppu==scale==1.0, walks both clips, alt ground has 47 own samples",
            Math.Abs(w02.PixelsPerUnit - 1f) < 0.0001f && Math.Abs(w02.Scale - 1f) < 0.0001f &&
            w02.Animation == "anim_walk" && w02.AlternativeAnimation == "anim_walk2" &&
            w02.AlternativeGroundX.Count == 47 && w02.GroundFor("anim_walk2") == w02.AlternativeGroundX &&
            w02.AlternativeGroundX.SequenceEqual(w01.AlternativeGroundX) && w02.GroundX.SequenceEqual(w01.GroundX),
            "ppu=" + F(w02.PixelsPerUnit) + " alt=" + w02.AlternativeGroundX.Count + "/47");
        Check("anim_walk2 ground differs from anim_walk ground (a silent fallback is not equivalent)",
            Math.Abs(w02.GroundX[14] - w02.AlternativeGroundX[14]) > 0.1f &&
            Math.Abs((w02.GroundX[15] - w02.GroundX[14]) - (w02.AlternativeGroundX[15] - w02.AlternativeGroundX[14])) > 0.1f,
            "g14=" + w02.GroundX[14] + " alt14=" + F(w02.AlternativeGroundX[14]) + " g14delta=" + F(w02.GroundX[15] - w02.GroundX[14]) + " alt14delta=" + F(w02.AlternativeGroundX[15] - w02.AlternativeGroundX[14]));

        var seeds = new Dictionary<string, uint>();
        for (uint s = 1; s <= 200 && seeds.Count < 2; s++)
        {
            var probeHost = new NullActorHost(s);
            var sim = ActorSimulation.Spawn(_catalog, z02, s + 7000, 700f, 280f, 2, 0, true, probeHost);
            if (sim.WalkAnimation == "anim_walk" && !seeds.ContainsKey("anim_walk")) seeds["anim_walk"] = s;
            if (sim.WalkAnimation == "anim_walk2" && !seeds.ContainsKey("anim_walk2")) seeds["anim_walk2"] = s;
        }
        Check("found deterministic Z_02 seeds for both walk clips", seeds.Count == 2, string.Join(" ", seeds.Select(kv => kv.Key + "=seed" + kv.Value)));

        foreach (var clip in new[] { "anim_walk", "anim_walk2" })
        {
            var seed = seeds[clip];
            var m01 = RunWalk("Z_01", seed, clip, 1000 + seed * 2);
            var m02 = RunWalk("Z_02", seed, clip, 2000 + seed * 2);
            m02.MaxDeltaVsZ01 = MaxTickDeltaDifference(m01, m02);
            Check(clip + ": Z_01 and Z_02 choose the same clip/speed and walk in exact lockstep",
                m02.Clip == clip && m02.Speed == m01.Speed && Math.Abs(m02.FinalX - m01.FinalX) < 0.002f && m02.MaxDeltaVsZ01 < 0.0005f,
                "speed=" + F(m02.Speed) + " finalX01=" + F(m01.FinalX) + " finalX02=" + F(m02.FinalX) + " maxTickDiff=" + m02.MaxDeltaVsZ01.ToString("0.######", CultureInfo.InvariantCulture));
            Check(clip + ": every Z_02 tick moves by its active clip ground delta * ppu * rate/100 (not 100/47, not the other clip)",
                m02.MaxGroundDeltaError < 0.001f && m02.MaxSpeed < 0.5f && MatchesActiveGround(clip, m02),
                "maxDeltaErr=" + m02.MaxGroundDeltaError.ToString("0.######", CultureInfo.InvariantCulture) + " maxTickStep=" + F(m02.MaxSpeed) + " usedAlt=" + m02.UsedAlternativeDelta + " usedWrong=" + m02.UsedWrongGroundDelta);
            Check(clip + ": Z_02 rendered body clip/cursor follows state walk clip/cursor",
                m02.MaxCursorError < 0.15f && m02.WrongAnimationTicks == 0 && m02.Clip == clip,
                "maxCursorErr=" + F(m02.MaxCursorError) + " wrongAnimTicks=" + m02.WrongAnimationTicks + " anim=" + m02.Clip);
            Check(clip + ": Z_02 average speed stays original 0.45..0.52 x speed (old 100/47 gave ~1.0 x speed)",
                m02.AverageSpeed >= m02.Speed * 0.45f && m02.AverageSpeed <= m02.Speed * 0.52f &&
                Math.Abs(m02.AverageSpeed - m01.AverageSpeed) < 0.0005f,
                "speed=" + F(m02.Speed) + " avg02=" + F(m02.AverageSpeed) + " avg01=" + F(m01.AverageSpeed) + " px/tick, oldPlaceholderWouldBe=" + F(m02.AverageSpeed * 2.127659574468085f) + " px/tick");
            // Planted windows measured against the 56x57 Zombie foot tracks at 100 Hz. The original
            // anim_walk windows (61..68 outer / 85..90 inner global) map to local 17..24 / 41..46.
            // anim_walk2 uses its own longer first stance local 16..31 (frame 91+16..91+31) and
            // local 39..46; both include the toe-roll-to-swing boundary where a wrong ground curve
            // or the old 100/47 body scale produces a visibly larger world-space foot jump.
            var outerFrom = clip == "anim_walk" ? 17 : 16;
            var outerTo = clip == "anim_walk" ? 24 : 31;
            var innerFrom = clip == "anim_walk" ? 41 : 39;
            var innerTo = clip == "anim_walk" ? 46 : 46;
            var slip01Outer = WindowMax(m01.OuterSlipByLocal, outerFrom, outerTo);
            var slip01Inner = WindowMax(m01.InnerSlipByLocal, innerFrom, innerTo);
            var slip02Outer = WindowMax(m02.OuterSlipByLocal, outerFrom, outerTo);
            var slip02Inner = WindowMax(m02.InnerSlipByLocal, innerFrom, innerTo);
            var slip01 = MathF.Max(slip01Outer, slip01Inner);
            var slip02 = MathF.Max(slip02Outer, slip02Inner);
            Check(clip + ": Z_02 planted-foot world-X slip within stance windows stays below 0.08 px/tick and equals Z_01",
                slip02 < 0.08f && MathF.Abs(slip02 - slip01) < 0.0002f,
                "Z02 outer[" + outerFrom + ".." + outerTo + "]=" + F(slip02Outer) + " inner[" + innerFrom + ".." + innerTo + "]=" + F(slip02Inner) +
                " max=" + F(slip02) + "; Z01 max=" + F(slip01) + "; unconstrained all-tick min-foot step was " + F(m02.MaxPlantedFootStep));
            _ = m01;
        }

        RunFpsParity(seeds["anim_walk2"]);
    }

    private static bool MatchesActiveGround(string clip, WalkMetrics m) =>
        clip == "anim_walk2" ? m.UsedAlternativeDelta && !m.UsedWrongGroundDelta : !m.UsedAlternativeDelta;

    private static float WindowMax(float[] values, int from, int to)
    {
        var max = 0f;
        for (var i = Math.Max(0, from); i <= Math.Min(values.Length - 1, to); i++)
            max = MathF.Max(max, values[i]);
        return max;
    }

    private static float MaxTickDeltaDifference(WalkMetrics a, WalkMetrics b)
    {
        var n = Math.Min(a.Deltas.Count, b.Deltas.Count);
        var max = 0f;
        for (var i = 0; i < n; i++)
            max = MathF.Max(max, MathF.Abs(a.Deltas[i] - b.Deltas[i]));
        return max;
    }

    private Dictionary<string, float> FootWorld(Actor actor)
    {
        var body = actor.Sprite!.Body!;
        var x = actor.Sprite.Scale.X;
        return new Dictionary<string, float>
        {
            ["outer"] = actor.WorldX + body.GetTrackPointLocal("Zombie_outerleg_foot").X * x,
            ["inner"] = actor.WorldX + body.GetTrackPointLocal("Zombie_innerleg_foot").X * x,
        };
    }

    private WalkMetrics RunWalk(string id, uint seed, string clip, long handle)
    {
        var host = new NullActorHost(seed);
        var actor = Actor.Spawn(ActorId.Parse(id), _catalog, _library, 700f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: handle, parent: _checkRoot);
        actor.ProcessMode = Node.ProcessModeEnum.Disabled;
        var state = actor.State;
        var walk = state.Definition.Walk!;
        var body = actor.Sprite!.Body!;
        var ground = walk.GroundFor(clip);
        var m = new WalkMetrics { Clip = state.WalkAnimation, Speed = state.Speed };
        if (m.Clip != clip) return m;

        // First 100 Hz tick selects/plays the gait clip and aligns the visual cursor.
        host.Advance();
        actor.Tick(host);
        actor.SyncVisualFrame();
        if (body.CurrentAnimation?.Name != clip) m.WrongAnimationTicks++;
        var lastX = state.X;
        var startX = state.X;
        m.Deltas.Add(state.X - startX);
        var lastFoot = FootWorld(actor);
        var outerMax = 0f;
        var innerMax = 0f;
        var maxPlanted = 0f;
        var sumPlanted = 0f;
        const int ticks = 1600;
        for (var i = 0; i < ticks; i++)
        {
            var beforeFrame = state.WalkFrame;
            var xBefore = state.X;
            host.Advance();
            actor.Tick(host);
            actor.SyncVisualFrame();
            var actual = state.X - xBefore;
            m.Deltas.Add(actual);
            var at = Math.Clamp(beforeFrame, 0, walk.FrameCount - 2);
            var expected = -(ground[at + 1] - ground[at]) * walk.PixelsPerUnit * (state.WalkRateFps / 100f);
            var wrongGround = -(walk.GroundX[at + 1] - walk.GroundX[at]) * walk.PixelsPerUnit * (state.WalkRateFps / 100f);
            m.MaxGroundDeltaError = MathF.Max(m.MaxGroundDeltaError, MathF.Abs(actual - expected));
            m.MaxSpeed = MathF.Max(m.MaxSpeed, MathF.Abs(actual));
            if (clip == "anim_walk2")
            {
                if (at == 14 && MathF.Abs(actual - wrongGround) > 0.0005f) m.UsedAlternativeDelta = true;
                if (at == 14 && MathF.Abs(actual - wrongGround) < 0.0001f) m.UsedWrongGroundDelta = true;
            }
            if (body.CurrentAnimation?.Name != clip) m.WrongAnimationTicks++;
            m.MaxCursorError = MathF.Max(m.MaxCursorError, MathF.Abs(body.Cursor - state.WalkLocalFrame));
            var foot = FootWorld(actor);
            var dOuter = MathF.Abs(foot["outer"] - lastFoot["outer"]);
            var dInner = MathF.Abs(foot["inner"] - lastFoot["inner"]);
            outerMax = MathF.Max(outerMax, dOuter);
            innerMax = MathF.Max(innerMax, dInner);
            // At least one foot is in stance throughout the walk cycle. The smaller of the
            // two world-X deltas is the planted foot's slip for this tick. A wrong ppu moves
            // the whole body too far while the planted foot's local track stays at 1:1.
            var plantedStep = MathF.Min(dOuter, dInner);
            maxPlanted = MathF.Max(maxPlanted, plantedStep);
            sumPlanted += plantedStep;
            if (state.WalkFrame == beforeFrame && beforeFrame >= 0 && beforeFrame < 64)
            {
                m.OuterSlipByLocal[beforeFrame] = MathF.Max(m.OuterSlipByLocal[beforeFrame], dOuter);
                m.InnerSlipByLocal[beforeFrame] = MathF.Max(m.InnerSlipByLocal[beforeFrame], dInner);
            }
            lastFoot = foot;
            lastX = state.X;
        }
        m.FinalX = state.X;
        m.AverageSpeed = (startX - state.X) / (ticks + 1);
        m.MaxPlantedFootStep = maxPlanted;
        m.MeanPlantedFootStep = sumPlanted / ticks;
        m.OuterFootStepMax = outerMax;
        m.InnerFootStepMax = innerMax;
        _ = lastX;
        actor.Free();
        return m;
    }

    private void RunFpsParity(uint seed)
    {
        var z02 = _catalog.Get("Z_02");
        var samples = new Dictionary<int, string>();
        var slips = new Dictionary<int, float>();
        foreach (var fps in new[] { 30, 60, 144 })
        {
            var host = new NullActorHost(seed);
            var actor = Actor.Spawn(ActorId.Parse("Z_02"), _catalog, _library, 700f, 280f, 2,
                aiEnabled: true, isPreview: false, host: host, handle: 6000 + fps, parent: _checkRoot);
            actor.ProcessMode = Node.ProcessModeEnum.Disabled;
            var clock = new ActorFrameClock();
            var lastFoot = new Dictionary<string, float>();
            var haveFoot = false;
            var outerSlip = new float[64];
            var innerSlip = new float[64];
            var ticks = 0;
            while (clock.Tick < 300)
            {
                var steps = clock.Advance(1.0 / fps);
                for (var i = 0; i < steps; i++)
                {
                    var beforeFrame = actor.State.WalkFrame;
                    host.Advance();
                    ticks++;
                    actor.Tick(host);
                    actor.SyncVisualFrame();
                    var foot = FootWorld(actor);
                    if (haveFoot && actor.State.WalkFrame == beforeFrame && beforeFrame >= 0 && beforeFrame < 64)
                    {
                        outerSlip[beforeFrame] = MathF.Max(outerSlip[beforeFrame], MathF.Abs(foot["outer"] - lastFoot["outer"]));
                        innerSlip[beforeFrame] = MathF.Max(innerSlip[beforeFrame], MathF.Abs(foot["inner"] - lastFoot["inner"]));
                    }
                    haveFoot = true;
                    lastFoot = foot;
                }
            }
            samples[fps] = "x=" + F(actor.WorldX) + ",frame=" + actor.State.WalkLocalFrame.ToString("0.####", CultureInfo.InvariantCulture) +
                           ",clip=" + actor.State.WalkAnimation + ",ticks=" + ticks;
            slips[fps] = MathF.Max(WindowMax(outerSlip, 16, 31), WindowMax(innerSlip, 39, 46));
            GD.Print("CONEWALK FPS " + fps + " " + samples[fps] + " maxWalk2PlantedFootSlip=" + F(slips[fps]));
            actor.Free();
        }
        Check("Z_02 anim_walk2: 30/60/144 FPS sampling reaches identical X/walk cursor after 300 ticks",
            samples[30] == samples[60] && samples[30] == samples[144],
            samples[30] + " | " + samples[60] + " | " + samples[144]);
        Check("Z_02 anim_walk2: planted-foot slip is FPS-independent and below 0.08 px/tick",
            MathF.Abs(slips[30] - slips[60]) < 0.0001f && MathF.Abs(slips[30] - slips[144]) < 0.0001f && slips[60] < 0.08f,
            "30=" + F(slips[30]) + " 60=" + F(slips[60]) + " 144=" + F(slips[144]));
    }

    private sealed class WalkMetrics
    {
        public string Clip = string.Empty;
        public float Speed;
        public float FinalX;
        public float AverageSpeed;
        public float MaxDeltaVsZ01;
        public float MaxGroundDeltaError;
        public float MaxCursorError;
        public float MaxSpeed;
        public int WrongAnimationTicks;
        public bool UsedAlternativeDelta;
        public bool UsedWrongGroundDelta;
        public float MaxPlantedFootStep;
        public float MeanPlantedFootStep;
        public float OuterFootStepMax;
        public float InnerFootStepMax;
        public float[] OuterSlipByLocal { get; } = new float[64];
        public float[] InnerSlipByLocal { get; } = new float[64];
        public List<float> Deltas { get; } = new();
    }
}
