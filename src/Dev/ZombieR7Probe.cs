using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
/// r7 zombie acceptance probe (zombie-r7b): preview/pause idle roll and rate, permanent
/// DropHead tongue hide, original REANIM_LOOP frame-time (no held last frame / reset hitch),
/// and the LawnMoweredZombie overlay linkage at 30/60/144 render FPS.
/// Run without args for deterministic checks; run with "--live-fps=N" (and Godot
/// --fixed-fps N) for the real _Process path.
/// </summary>
public partial class ZombieR7Probe : Node2D
{
    private ActorCatalog _catalog = null!;
    private ReanimAssetLibrary _library = null!;
    private int _checks;
    private int _failures;
    private int _liveFps;
    private double _elapsed;
    private double _deltaSum;
    private int _deltaFrames;

    private static readonly string[] StreetHideTracks =
    {
        "Zombie_mustache", "anim_tongue", "anim_cone", "anim_bucket", "anim_screendoor",
        "Zombie_flaghand", "Zombie_duckytube", "Zombie_whitewater", "Zombie_whitewater2",
        "Zombie_innerarm_screendoor", "Zombie_innerarm_screendoor_hand", "Zombie_outerarm_screendoor",
    };

    private static readonly int[] FpsSet = { 30, 60, 144 };

    private void Log(string s) { GD.Print("R7PROBE " + s); }
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (ok)
        {
            Log("PASS " + name + (detail.Length > 0 ? " | " + detail : ""));
            return;
        }
        _failures++;
        var line = "FAIL " + name + (detail.Length > 0 ? " | " + detail : "");
        GD.PrintErr("R7PROBE " + line);
        Log(line);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        _deltaSum += delta;
        _deltaFrames++;
    }

    public override async void _Ready()
    {
        SetProcess(true);
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--live-fps=", StringComparison.Ordinal) &&
                int.TryParse(arg.Substring("--live-fps=".Length), out var parsed))
                _liveFps = parsed;
        }

        var assets = new LevelAssets();
        _catalog = ActorCatalog.LoadEmbedded();
        _library = assets.ReanimLibrary!;
        if (_library is null) { GD.PrintErr("R7 PROBE FAIL: no library"); GetTree().Quit(1); return; }
        try
        {
            if (_liveFps > 0)
            {
                await RunLiveAsync(_liveFps);
            }
            else
            {
                ProbeIdleDistribution();
                await ProbePreviewBridgeRestoreAsync();
                await ProbeTongueAsync();
                ProbeLoopTiming();
                await ProbeWalkLinkageAsync();
                ProbeMowerSquash();
            }
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R7 PROBE EXCEPTION " + ex);
            Log("EXCEPTION " + ex.Message);
        }
        Log($"SUMMARY checks={_checks} failures={_failures} liveFps={_liveFps}");
        Log("R7 PROBE done");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    // ---------------------------------------------------------------------
    // 1a. Idle distribution / rates / random start on the simulation path.
    // ---------------------------------------------------------------------
    private void ProbeIdleDistribution()
    {
        var def = _catalog.GetZombie(0);
        var host = new Host(20261213u);
        const int n = 400;
        int idle2 = 0, idle = 0;
        float min2 = float.MaxValue, max2 = float.MinValue, min1 = float.MaxValue, max1 = float.MinValue;
        float startMin = float.MaxValue, startMax = float.MinValue;
        bool rangesOk = true;
        var starts = new HashSet<int>();
        var rateOut = new List<string>();

        for (var i = 0; i < n; i++)
        {
            var state = ActorSimulation.Spawn(_catalog, def, 9000 + i, 300f + i * 0.1f, 200f, 2, 0,
                aiEnabled: false, host, isPreview: true);
            var anim = state.IdleAnimation;
            var rate = state.IdleRateFps;
            var start = state.IdleStartNormalized;
            starts.Add(BitConverter.SingleToInt32Bits(start));
            startMin = MathF.Min(startMin, start); startMax = MathF.Max(startMax, start);
            if (anim == "anim_idle2")
            {
                idle2++; min2 = MathF.Min(min2, rate); max2 = MathF.Max(max2, rate);
                if (rate < 12f - 1e-4f || rate > 24f + 1e-4f) rangesOk = false;
            }
            else if (anim == "anim_idle")
            {
                idle++; min1 = MathF.Min(min1, rate); max1 = MathF.Max(max1, rate);
                if (rate < 12f - 1e-4f || rate > 18f + 1e-4f) rangesOk = false;
            }
            else rangesOk = false;
            if (state.IdleSeeked) rangesOk = false;
            if (rateOut.Count < 6) rateOut.Add($"{anim}@{rate:F2}@start{start:F3}");
        }

        Check("idle roll idle2 ~75% / idle ~25% over 400 seeds",
            idle2 is >= 270 and <= 330 && idle is >= 70 and <= 130, $"idle2={idle2} idle={idle}");
        Check("idle2 rate in [12,24] and spans the range", min2 >= 12f - 1e-4f && max2 <= 24f + 1e-4f && max2 - min2 > 8f,
            $"min={min2:F3} max={max2:F3}");
        Check("idle rate in [12,18] and spans the range", min1 >= 12f - 1e-4f && max1 <= 18f + 1e-4f && max1 - min1 > 3f,
            $"min={min1:F3} max={max1:F3}");
        Check("idle start normalized random in [0,0.99)", startMin >= 0f && startMax < 0.99f && startMax - startMin > 0.9f && starts.Count >= 395,
            $"min={startMin:F3} max={startMax:F3} distinct={starts.Count}/{n}");
        Check("idle data/ranges consistent", rangesOk, string.Join(", ", rateOut));
    }

    // ---------------------------------------------------------------------
    // 1b. Preview spawn path: Actor.Spawn + bridge's forced PlayBody(anim_idle).
    // ---------------------------------------------------------------------
    private async Task ProbePreviewBridgeRestoreAsync()
    {
        var actors = new List<Actor>();
        int clobbered = 0, animOk = 0, speedOk = 0, startOk = 0, stableOk = 0, advanceOk = 0, variantOk = 0;
        double maxStartErr = 0;
        string firstBad = "";
        var samples = new List<string>();
        const int n = 40;
        for (var i = 0; i < n; i++)
        {
            var host = new Host((uint)(7100 + i));
            var a = Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, 300f + i * 20f, 200f, -2,
                aiEnabled: false, isPreview: true, host: host, handle: 1000 + i, idleAnimation: "anim_idle",
                hideTracks: StreetHideTracks, parent: this);
            actors.Add(a);
            var chosen = a.State.IdleAnimation;
            var rate = a.State.IdleRateFps;
            var norm = a.State.IdleStartNormalized;
            var body = a.Sprite!.Body!;
            var count = body.CurrentAnimation!.FrameCount;
            var span = count - 1f;
            var expectedSpeed = rate / Math.Max(0.001f, a.Sprite.BodyDefinition?.Fps ?? 12f);

            // Exactly ActorSceneBridge.Spawn for IsPreview: forced replay of request.IdleAnimation.
            a.Sprite.PlayBody("anim_idle", true, force: true);
            var wasClobbered = body.CurrentAnimation?.Name == "anim_idle" && Math.Abs(body.Speed - 1f) < 1e-5f && body.Cursor == 0f;
            if (wasClobbered) clobbered++;

            // Next Actor._Process -> SyncVisualFrame -> ApplyVisualState / ApplyIdleVariant.
            a.SyncVisualFrame();
            var targetCursor = norm * span;
            var curAnim = body.CurrentAnimation?.Name;
            var err = Math.Abs(body.Cursor - targetCursor);
            maxStartErr = Math.Max(maxStartErr, err);
            if (curAnim == chosen) animOk++; else if (firstBad.Length == 0) firstBad = $"frame {i}: anim visual={curAnim} chosen={chosen}";
            if (Math.Abs(body.Speed - expectedSpeed) < 1e-4f) speedOk++; else if (firstBad.Length == 0) firstBad = $"frame {i}: speed {body.Speed} != {expectedSpeed}";
            if (err < 0.002f) startOk++; else if (firstBad.Length == 0) firstBad = $"frame {i}: cursor {body.Cursor} != {targetCursor}";
            if (i < 6) samples.Add($"[{i}] {chosen} rate={rate:F2} startNorm={norm:F3} -> body={curAnim} speed={body.Speed:F3} cursor={body.Cursor:F3}/{targetCursor:F3}");

            // A second sync with the same state must not restart the idle.
            var serialBefore = body.PlaySerial;
            var cursorBefore = body.Cursor;
            a.SyncVisualFrame();
            if (body.PlaySerial == serialBefore && Math.Abs(body.Cursor - cursorBefore) < 1e-5f && body.CurrentAnimation?.Name == chosen) stableOk++;

            // Manual frame advance (the player's own _Process path) then another sync: time must continue.
            body.Advance(10f / 60f);
            var advanced = body.Cursor;
            a.SyncVisualFrame();
            var advancedStep = advanced - cursorBefore;
            if (advancedStep < 0f) advancedStep += span;
            var cont = advancedStep > 0f && Math.Abs(body.Cursor - advanced) < 1e-5f && body.CurrentAnimation?.Name == chosen;
            if (cont) advanceOk++;

            // SetVariant toggling must not touch the chosen idle/time either.
            a.Sprite.SetVariant(true); var c1 = body.Cursor;
            a.Sprite.SetVariant(false); a.Sprite.SetVariant(a.State.Variant); a.SyncVisualFrame();
            if (Math.Abs(body.Cursor - c1) < 1e-5f && body.CurrentAnimation?.Name == chosen) variantOk++;
        }

        Check("bridge force PlayBody did reset body (bug precondition)", clobbered == n, $"{clobbered}/{n}");
        Check("preview sync restores chosen idle animation", animOk == n, $"{animOk}/{n} {firstBad}");
        Check("preview sync restores idle rate speed (fps*Speed=IdleRateFps)", speedOk == n, $"{speedOk}/{n}");
        Check("preview sync restores random start cursor = mAnimTime*(count-1)", startOk == n, $"{startOk}/{n} maxErr={maxStartErr:F5}");
        Check("repeated sync does not restart idle", stableOk == n, $"{stableOk}/{n}");
        Check("advance continues from restored time (no reset on sync)", advanceOk == n, $"{advanceOk}/{n}");
        Check("SetVariant toggles do not touch idle time/animation", variantOk == n, $"{variantOk}/{n}");
        foreach (var s in samples) Log("preview " + s);

        foreach (var a in actors) a.QueueFree();
        await Frame();
    }

    // ---------------------------------------------------------------------
    // 2. DropHead hides anim_tongue permanently; SetVariant(true) cannot reveal it.
    // ---------------------------------------------------------------------
    private async Task ProbeTongueAsync()
    {
        var host = new Host(555u);
        var a = Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, 600f, 260f, 2, aiEnabled: true,
            isPreview: false, host: host, handle: 3001, parent: this);
        a.State.Variant = true;
        a.SyncVisualFrame();
        var body = a.Sprite!.Body!;
        var visibleBefore = body.IsTrackVisibleNow("anim_tongue") && !body.HiddenTracks.Contains("anim_tongue");
        Check("variant=true initially shows anim_tongue (precondition)", visibleBefore,
            $"hidden={body.HiddenTracks.Contains("anim_tongue")} visibleNow={body.IsTrackVisibleNow("anim_tongue")}");

        // 270 max health, head drop threshold is < 90: 190 damage leaves 80 without killing.
        ActorSimulation.ApplyDamage(a.State, 190, DamageKind.Normal, host);
        a.SyncVisualFrame();
        Check("normal damage 190 triggers DropHead", a.State.HeadDropped && a.State.Variant && a.State.IsAlive,
            $"headDropped={a.State.HeadDropped} armDropped={a.State.ArmDropped} health={a.State.Health} variant={a.State.Variant}");
        Check("anim_tongue hidden right after DropHead",
            body.HiddenTracks.Contains("anim_tongue") && !body.IsTrackVisibleNow("anim_tongue"),
            $"hidden={body.HiddenTracks.Contains("anim_tongue")} visibleNow={body.IsTrackVisibleNow("anim_tongue")}");
        Check("anim_head* hidden right after DropHead",
            body.HiddenTracks.Contains("anim_head1") && !body.IsTrackVisibleNow("anim_head1"), "");

        var stayedHidden = true;
        var logs = new List<string>();
        for (var i = 0; i < 8; i++)
        {
            a.Sprite.SetVariant(true);       // explicit re-show attempt with State.Variant still true
            a.SyncVisualFrame();            // SyncVisualFrame also calls SetVariant(State.Variant) first
            var h = body.HiddenTracks.Contains("anim_tongue");
            var v = body.IsTrackVisibleNow("anim_tongue");
            if (!h || v) stayedHidden = false;
            if (i < 3) logs.Add($"sync{i + 1}: hidden={h} visibleNow={v}");
        }
        a.Sprite.SetVariant(false); a.Sprite.SetVariant(true); a.SyncVisualFrame();
        var toggleHidden = body.HiddenTracks.Contains("anim_tongue") && !body.IsTrackVisibleNow("anim_tongue");
        Check("anim_tongue stays hidden across 8 SetVariant(true)+sync rounds", stayedHidden, string.Join("; ", logs));
        Check("anim_tongue stays hidden after SetVariant(false)->(true) toggle", toggleHidden, "");
        Check("DropHead particles still spawned (arm+head)", ((ZombieActor)a).LimbParticles.Count == 2,
            $"particles={((ZombieActor)a).LimbParticles.Count} variant={a.State.Variant}");

        a.QueueFree();
        await Frame();
    }

    // ---------------------------------------------------------------------
    // 3a. Pure ReanimPlayer loops: original mAnimTime -> (FrameCount-1) mapping.
    // ---------------------------------------------------------------------
    private sealed class LoopStats
    {
        public int Samples; public int Wraps; public int LastFrameBeforeSamples; public int MaxBefore;
        public int FramesSeen; public float MaxCursor; public float MaxEndFraction; public double SumStep;
        public float MaxStepError; public float MeasuredRateFps;
    }

    private LoopStats MeasureLoop(string animName, float rateFps, float dt, int samples)
    {
        var definition = _library.LoadDefinition("Zombie");
        var anim = definition.FindAnimation(animName)!;
        var count = anim.FrameCount;
        var span = count - 1f;
        var player = new ReanimPlayer { Name = "Loop_" + animName, AutoAdvance = false };
        AddChild(player);
        player.Configure(definition, animName, loop: true, speed: rateFps / Math.Max(1f, definition.Fps));
        float prev = player.Cursor;
        var stats = new LoopStats { MaxCursor = prev };
        var seen = new HashSet<int>();
        var expectedStep = rateFps * (span / count) * dt;
        for (var i = 0; i < samples; i++)
        {
            player.Advance(dt);
            var cur = player.Cursor;
            var step = cur - prev;
            if (step < -span * 0.5f) { step += span; stats.Wraps++; }
            stats.SumStep += step;
            stats.MaxStepError = MathF.Max(stats.MaxStepError, MathF.Abs(step - expectedStep));
            if (cur > stats.MaxCursor) stats.MaxCursor = cur;
            var before = (int)MathF.Floor(cur);
            if (before >= count - 1) stats.LastFrameBeforeSamples++;
            if (before > stats.MaxBefore) stats.MaxBefore = before;
            if (before == count - 2) stats.MaxEndFraction = MathF.Max(stats.MaxEndFraction, cur - before);
            if (before >= 0 && before < count - 1) seen.Add(before);
            prev = cur;
            stats.Samples++;
        }
        stats.FramesSeen = seen.Count;
        stats.MeasuredRateFps = (float)(stats.SumStep / (stats.Samples * (double)dt) / (span / (double)count));
        player.QueueFree();
        return stats;
    }

    private void ProbeLoopTiming()
    {
        var definition = _library.LoadDefinition("Zombie");
        // Boundary/representative rates for the four Z_01 loops.
        var cases = new (string Anim, float Rate)[]
        {
            ("anim_idle", 12f), ("anim_idle", 15f), ("anim_idle", 18f),
            ("anim_idle2", 12f), ("anim_idle2", 18f), ("anim_idle2", 24f),
            ("anim_walk", 12f), ("anim_walk", 20f), ("anim_walk2", 12f), ("anim_walk2", 20f),
        };
        foreach (var (animName, rate) in cases)
        {
            var anim = definition.FindAnimation(animName)!;
            var span = anim.FrameCount - 1f;
            var samples = (int)MathF.Ceiling(anim.FrameCount / rate * 60f * 3f) + 8;
            var s = MeasureLoop(animName, rate, 1f / 60f, samples);
            var expectedStep = rate * (span / anim.FrameCount) / 60f;
            Check($"loop {animName}@{rate:F0} original frame-time (no held last frame)",
                s.LastFrameBeforeSamples == 0 && s.MaxBefore == anim.FrameCount - 2 && s.FramesSeen == anim.FrameCount - 1 &&
                s.Wraps >= 1 && MathF.Abs(s.MeasuredRateFps - rate) < 0.03f && s.MaxStepError < 0.002f,
                $"count={anim.FrameCount} span={span:F0} samples={s.Samples} wraps={s.Wraps} measuredRate={s.MeasuredRateFps:F3} " +
                $"beforeMax={s.MaxBefore} beforeEndSamples={s.LastFrameBeforeSamples} seen={s.FramesSeen}/{anim.FrameCount - 1} " +
                $"maxCursor={s.MaxCursor:F3} endFractionMax={s.MaxEndFraction:F2} stepErr={s.MaxStepError:F5} expectedStep={expectedStep:F4}");
        }

        // 30/60/144: over one virtual second every rate must measure the same.
        foreach (var (animName, rate) in new[] { ("anim_idle", 15f), ("anim_idle2", 21f), ("anim_walk", 14f), ("anim_walk2", 14f) })
        {
            var measured = new List<float>();
            var held = 0;
            foreach (var fps in FpsSet)
            {
                var s = MeasureLoop(animName, rate, 1f / fps, fps);
                measured.Add(s.MeasuredRateFps);
                held += s.LastFrameBeforeSamples;
            }
            var spread = measured.Max() - measured.Min();
            Check($"loop {animName}@{rate:F0} same rate at 30/60/144", spread < 0.05f && held == 0 && MathF.Abs(measured[0] - rate) < 0.05f,
                $"measured30/60/144=[{string.Join(", ", measured.Select(v => v.ToString("F3", CultureInfo.InvariantCulture)))}] spread={spread:F4} lastBeforeSamples={held}");
        }
    }

    // ---------------------------------------------------------------------
    // 3b. Z_01 walk linkage: state WalkLocalFrame == body cursor, continuous over loop wrap.
    // ---------------------------------------------------------------------
    private async Task ProbeWalkLinkageAsync()
    {
        var def = _catalog.GetZombie(0);
        double finalX0 = 0, finalCursor0 = 0;
        var summary = new List<string>();
        var failedChecks = 0;
        foreach (var fps in FpsSet)
        {
            var host = new Host(4242u);
            var a = Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, 700f, 200f, 2, aiEnabled: true,
                isPreview: false, host: host, handle: 5000 + fps, parent: this);
            a.SetProcess(false);
            a.Sprite!.SetProcess(false);
            var body = a.Sprite.Body!;
            body.SetProcess(false);
            a.SyncVisualFrame();
            var animName = a.State.WalkAnimation;
            var count = body.CurrentAnimation!.FrameCount;
            var span = count - 1f;
            var rate = a.State.WalkRateFps;
            var stepPerTick = rate / 100f * (span / count);
            var clock = new ActorFrameClock();
            var frames = fps * 6;
            float prevCursor = body.Cursor;
            float maxCursor = 0, maxEndFraction = 0;
            double sumStep = 0;
            int wraps = 0, badCursor = 0, badAnim = 0, sawEndBefore = 0, maxBefore = -1, badStep = 0;
            var seen = new bool[count];
            for (var f = 0; f < frames; f++)
            {
                var steps = clock.Advance(1d / fps);
                for (var t = 0; t < steps; t++)
                {
                    host.Tick = (int)clock.Tick;
                    a.Tick(host);
                }
                if (steps == 0) a.SyncVisualFrame();

                var cur = body.Cursor;
                if (body.CurrentAnimation?.Name != a.State.WalkAnimation) badAnim++;
                if (Math.Abs(cur - a.State.WalkLocalFrame) > 0.001f) badCursor++;
                var before = (int)MathF.Floor(cur);
                var d = cur - prevCursor;
                if (d < -span * 0.5f) { d += span; wraps++; }
                sumStep += d;
                if (d > steps * stepPerTick + 0.002f || d < -0.0001f) badStep++;
                if (before >= count - 1) sawEndBefore++;
                if (before > maxBefore) maxBefore = before;
                if (before >= 0 && before < count) seen[before] = true;
                if (before == count - 2) maxEndFraction = MathF.Max(maxEndFraction, cur - before);
                maxCursor = MathF.Max(maxCursor, cur);
                prevCursor = cur;
            }

            var seenCount = seen.Count(v => v);
            var finalX = a.State.X;
            var finalCursor = a.State.WalkLocalFrame;
            var measuredPerTick = sumStep / Math.Max(1, clock.Tick);
            Check($"walk {fps}fps cursor==WalkLocalFrame and animation stays {animName}",
                badCursor == 0 && badAnim == 0 && Math.Abs(finalX) < 900f,
                $"badCursor={badCursor} badAnim={badAnim} rate={rate:F3} ticks={clock.Tick} frames={frames} finalCursor={finalCursor:F4}");
            Check($"walk {fps}fps loop has no held last frame and continuous wrap",
                sawEndBefore == 0 && maxBefore == count - 2 && seenCount == count - 1 && wraps >= 1 && badStep == 0 &&
                Math.Abs(measuredPerTick - stepPerTick) < 0.003f,
                $"count={count} beforeMax={maxBefore} beforeEndSamples={sawEndBefore} seen={seenCount}/{count - 1} wraps={wraps} " +
                $"maxCursor={maxCursor:F3} endFractionMax={maxEndFraction:F2} stepPerTick={measuredPerTick:F4}/{stepPerTick:F4} badStep={badStep}");
            if (badCursor + badAnim + sawEndBefore + badStep > 0 || seenCount != count - 1) failedChecks++;
            summary.Add($"fps={fps} anim={animName} rate={rate:F3} ticks={clock.Tick} frames={frames} finalX={finalX:F4} cursor={finalCursor:F4}");

            if (fps == 30) { finalX0 = finalX; finalCursor0 = finalCursor; }
            else
            {
                Check($"walk {fps}fps same 600-tick world state as 30fps",
                    Math.Abs(finalX - finalX0) < 0.0005f && Math.Abs(finalCursor - finalCursor0) < 0.001f,
                    $"X={finalX:F4}/{finalX0:F4} cursor={finalCursor:F4}/{finalCursor0:F4}");
            }

            a.QueueFree();
        }
        Check("walk checks aggregated", failedChecks == 0, $"failedFps={failedChecks}");
        foreach (var s in summary) Log("walk " + s);

        // idle clock at 30/60/144 belongs to the ReanimPlayer loop checks above; also verify
        // that a walking actor's free-running loop does not get re-seeked/reset by syncing.
        await Frame();
    }

    // ---------------------------------------------------------------------
    // 4. LawnMoweredZombie overlay linkage with the real Actor.Tick path.
    // ---------------------------------------------------------------------
    private static string Overlay(ReanimPlayer b)
    {
        var m = b.OverlayTransform;
        return FormattableString.Invariant($"origin=({m.Origin.X:F4},{m.Origin.Y:F4}) X=({m.X.X:F4},{m.X.Y:F4}) Y=({m.Y.X:F4},{m.Y.Y:F4})");
    }

    private void ProbeMowerSquash()
    {
        // r13 timing: overlay gets 2 Reanimation::Update calls/tick (EffectSystem + UpdateReanim):
        // 0 at T, 100 updates after T+50 (frame = animTime*7), 101st at start of T+51 -> removal/drop.
        var targets = new HashSet<int> { 0, 5, 12, 24, 25, 37, 49, 50, 51 };
        var perFps = new Dictionary<int, Dictionary<int, string>>();
        foreach (var fps in FpsSet)
        {
            var host = new Host(4242u);
            var a = Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, 700f, 200f, 2, aiEnabled: true,
                isPreview: false, host: host, handle: 6000 + fps, parent: this);
            a.SetProcess(false);
            a.Sprite!.SetProcess(false);
            var body = a.Sprite.Body!;
            body.SetProcess(false);
            a.SyncVisualFrame();
            for (var i = 0; i < 37; i++)
            {
                host.Tick++;
                a.Tick(host);
            }
            var cursorBeforeSquash = body.Cursor;
            var died = ActorSimulation.ApplyDamage(a.State, 1800, DamageKind.Mower, host);
            a.SyncVisualFrame();
            var tick0State = a.State.MowerSquashStarted && !a.State.DeathStarted && !a.State.ArmDropped && !a.State.HeadDropped;
            Check($"mower {fps}fps: DamageKind.Mower links to squash only (no anim_death/limb drop)", died && tick0State,
                $"started={a.State.MowerSquashStarted} deathStarted={a.State.DeathStarted} arm={a.State.ArmDropped} head={a.State.HeadDropped} phase={a.State.Phase}");

            var clock = new ActorFrameClock();
            var snaps = new Dictionary<int, string>();
            var limbDropBeforeEnd = false;
            void Record()
            {
                var t = a.State.MowerSquashTicks;
                if (!targets.Contains(t) || snaps.ContainsKey(t)) return;
                var s = Overlay(body);
                snaps[t] = s;
                if (fps == 60) Log($"mower60 t={t} frame={a.State.MowerSquashFrame:F2} {s} alpha={a.Sprite.Modulate.A:F2} anim={body.CurrentAnimation?.Name} auto={body.AutoAdvance}");
            }
            Record();
            var frames = (int)Math.Ceiling(fps * 1.25);
            for (var f = 0; f < frames; f++)
            {
                var steps = clock.Advance(1d / fps);
                for (var t = 0; t < steps; t++)
                {
                    host.Tick = (int)clock.Tick;
                    a.Tick(host);
                    if (a.State.MowerSquashTicks < 51 && (a.State.ArmDropped || a.State.HeadDropped || host.Cues.Count > 0))
                        limbDropBeforeEnd = true;
                    Record();
                }
                if (steps == 0) a.SyncVisualFrame();
            }
            perFps[fps] = snaps;
            Check($"mower {fps}fps: overlay driven at ticks 0/5/12/24/25/37/49/50/51 and removed at 51",
                snaps.Count == targets.Count && a.State.RemoveRequested && a.State.Phase == ActorPhase.Dead && a.State.MowerSquashTicks == 51,
                $"snapshotTicks=[{string.Join(",", snaps.Keys.OrderBy(v => v))}] squashTicks={a.State.MowerSquashTicks} remove={a.State.RemoveRequested} phase={a.State.Phase}");
            Check($"mower {fps}fps: body keeps walking at the 100 Hz cursor (0x52C310, not frozen), alpha 1, walk clip held",
                !body.AutoAdvance && Math.Abs(body.Cursor - a.State.WalkLocalFrame) < 0.001f && body.Cursor != cursorBeforeSquash &&
                Math.Abs(a.Sprite.Modulate.A - 1f) < 1e-4f && body.CurrentAnimation?.Name == a.State.WalkAnimation,
                $"cursor={body.Cursor:F4} state.WalkLocalFrame={a.State.WalkLocalFrame:F4} before={cursorBeforeSquash:F4} alpha={a.Sprite.Modulate.A:F2} anim={body.CurrentAnimation?.Name}");
            // r13: the 101st overlay update happens at the start of T+51: DropHead, DropArm
            // (MOWERED particles) then DieWithLoot. No normal anim_death; both limbs survive
            // (not dropped) until then.
            var za = (ZombieActor)a;
            Check($"mower {fps}fps: no limb drop/normal death before tick 51; at 51 DropHead+DropArm use MOWERED particles then remove",
                !a.State.DeathStarted && !limbDropBeforeEnd && a.State.ArmDropped && a.State.HeadDropped &&
                host.Cues.FindAll(c => c == "zombie_died").Count == 2 && za.LimbParticles.Count == 2 &&
                za.LimbParticles.All(p => p.State != null && Math.Abs(p.State.Definition.LaunchAngleMin - 190f) < 0.01f &&
                    p.State.Definition.GroundOffsetY == 0f && p.State.Definition.EmitterOffsetX >= 0f),
                $"deathStarted={a.State.DeathStarted} beforeEnd={limbDropBeforeEnd} arm={a.State.ArmDropped} head={a.State.HeadDropped} cues=[{string.Join(",", host.Cues)}] particles={za.LimbParticles.Count}");
            a.QueueFree();
        }

        // Cross-fps: the same squash tick has the exact same overlay matrix.
        var same = true;
        var diff = "";
        foreach (var t in targets)
        {
            var a0 = perFps[30].GetValueOrDefault(t);
            var a1 = perFps[60].GetValueOrDefault(t);
            var a2 = perFps[144].GetValueOrDefault(t);
            if (a0 is null || a0 != a1 || a0 != a2) { same = false; diff += $" t={t}:[{a0}]/[{a1}]/[{a2}]"; }
        }
        Check("mower squash overlay identical at 30/60/144 for every sampled tick", same, diff);

        // Matrix value checks at tick 25 (animTime 0.5 -> frame 3.5) and tick 51 (animTime 1 -> frame 7).
        var frame35 = _catalog.GetZombie(0).MowerSquash!.FrameAt(3.5f);
        var frame7 = _catalog.GetZombie(0).MowerSquash!.FrameAt(7f);
        Log($"mower expected f3.5 origin=({frame35.X:F4},{frame35.Y:F4}) sx={frame35.Sx:F4} sy={frame35.Sy:F4} kx={frame35.Kx:F2}");
        Log($"mower expected f7 origin=({frame7.X:F4},{frame7.Y:F4}) sx={frame7.Sx:F4} sy={frame7.Sy:F4} kx={frame7.Kx:F2}");
        Log("mower clocks: " + string.Join(" | ", FpsSet.Select(f => $"fps{f}=[{string.Join("; ", perFps[f].OrderBy(kv => kv.Key).Select(kv => kv.Key + ":" + kv.Value))}]")));
    }

    // ---------------------------------------------------------------------
    // 1c. Live _Process path under --fixed-fps N: real-rate preview idle.
    // ---------------------------------------------------------------------
    private async Task RunLiveAsync(int fps)
    {
        var actors = new List<Actor>();
        var hosts = new List<Host>();
        const int liveCount = 24;
        for (var i = 0; i < liveCount; i++)
        {
            var host = new Host((uint)(100 + i));
            var a = Actor.Spawn(ActorId.Parse("Z_01"), _catalog, _library, 300f + i * 40f, 200f, -2,
                aiEnabled: false, isPreview: true, host: host, handle: 8000 + i, idleAnimation: "anim_idle",
                hideTracks: StreetHideTracks, parent: this);
            hosts.Add(host);
            actors.Add(a);
            // ActorSceneBridge preview forced call.
            a.Sprite!.PlayBody("anim_idle", true, force: true);
        }

        Log($"LIVE begin requestedFps={fps} actors={actors.Count} ticksPerSec=100");
        await Frame();
        await Frame();

        var prev = actors.Select(a => a.Sprite!.Body!.Cursor).ToArray();
        var prevStart = (float[])prev.Clone();
        var sum = new double[actors.Count];
        var counts = actors.Select(a => a.Sprite!.Body!.CurrentAnimation!.FrameCount).ToArray();
        var initialOk = actors.Select((a, i) =>
            a.Sprite!.Body!.CurrentAnimation?.Name == a.State.IdleAnimation &&
            Math.Abs(a.Sprite.Body.Speed - a.State.IdleRateFps / Math.Max(0.001f, a.Sprite.BodyDefinition?.Fps ?? 12f)) < 1e-4f).ToArray();

        _elapsed = 0;
        _deltaSum = 0;
        _deltaFrames = 0;
        var frames = fps;
        for (var f = 0; f < frames; f++)
        {
            await Frame();
            for (var i = 0; i < actors.Count; i++)
            {
                var body = actors[i].Sprite!.Body!;
                var cur = body.Cursor;
                var span = counts[i] - 1f;
                var d = cur - prev[i];
                if (d < -span * 0.5f) d += span;
                sum[i] += d;
                prev[i] = cur;
            }
        }
        var elapsed = _elapsed;
        var allRateOk = true;
        var startPoseOk = true;
        var liveIdle = 0;
        var liveIdle2 = 0;
        var avgDelta = _deltaFrames > 0 ? _deltaSum / _deltaFrames : 1.0 / fps;
        var perFrameSeconds = elapsed / Math.Max(1, frames);
        for (var i = 0; i < actors.Count; i++)
        {
            var a = actors[i];
            var b = a.Sprite!.Body!;
            var anim = b.CurrentAnimation!;
            var span = anim.FrameCount - 1f;
            var measuredRate = sum[i] * anim.FrameCount / span / Math.Max(1e-6, elapsed);
            var expected = a.State.IdleRateFps;
            var ok = Math.Abs(measuredRate - expected) < 0.08f + expected * 0.012f && initialOk[i] &&
                     b.CurrentAnimation?.Name == a.State.IdleAnimation;
            allRateOk &= ok;
            if (a.State.IdleAnimation == "anim_idle") liveIdle++; else liveIdle2++;
            // Baseline cursor was read at the ProcessFrame boundary after the first processed
            // frames, whose startup delta is not identical to the steady-state delta. It must
            // lie between the restored random start pose and a few frames later (never frame 0).
            var startPose = a.State.IdleStartNormalized * span;
            var perFrameAdvance = expected * (span / anim.FrameCount) * perFrameSeconds;
            var d = prevStart[i] - startPose;
            if (d < 0f) d += span;
            var matches = d >= -0.01f && d <= Math.Max(0.02, perFrameAdvance * 6d);
            startPoseOk &= matches;
            Log($"LIVE fpsArg={fps} actor[{i}] chosen={a.State.IdleAnimation} body={b.CurrentAnimation?.Name} expectedRate={expected:F3} " +
                $"measuredRate={measuredRate:F3} cursorStepSum={sum[i]:F4} span={span:F0} speed={b.Speed:F3} startNorm={a.State.IdleStartNormalized:F3} " +
                $"startPose={startPose:F3} cursorAtStart={prevStart[i]:F3} finalCursor={b.Cursor:F3} startPoseOk={matches} ok={ok}");
        }
        Check($"live fps={fps}: elapsed~1s over {frames} frames", Math.Abs(elapsed - 1.0) < 0.02 && _deltaFrames >= frames,
            $"elapsed={elapsed:F4} deltaFrames={_deltaFrames} deltaSum={_deltaSum:F4} avgDelta={(_deltaFrames > 0 ? _deltaSum / _deltaFrames : 0):F6}");
        Check($"live fps={fps}: preview idle actual rate == IdleRateFps (single advance, random variant/speed kept)", allRateOk,
            $"elapsed={elapsed:F4} idle={liveIdle} idle2={liveIdle2}");
        Check($"live fps={fps}: both idle variants appear in the 24-actor preview sample", liveIdle > 0 && liveIdle2 > 0,
            $"idle={liveIdle} idle2={liveIdle2}");
        Check($"live fps={fps}: baseline pose is immediately after restored random start (not 0)", startPoseOk,
            $"perFrameSeconds={perFrameSeconds:F6} avgDelta={avgDelta:F6}");

        foreach (var a in actors) a.QueueFree();
        await Frame();
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f - 40f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
