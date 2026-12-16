using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r8b actor gaps headless probe:
///  - P_01 30/60/144: local PlantInitialize Rand(151) initial counter + UpdateShooter 0x45F8A0
///    (mLaunchRate-Rand(15), 136..150) and the unchanged 34-tick shooting cursor;
///  - ReanimPlayer.StartBlend(20) on anim_shooting entry and on return to anim_head_idle;
///  - PlantActor lethal chew: Sprite hidden, RemoveRequested, single gulp cue;
///  - PlantActor.ReanimPlayer additive eaten flash (clamp(countdown*3,0,255)).
/// Run: godot --headless --path . res://src/Dev/ActorGapR8BProbe.tscn
/// </summary>
public partial class ActorGapR8BProbe : Node2D
{
    private int _checks;
    private int _failures;

    public override void _Ready()
    {
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary;
        if (library is null)
        {
            GD.PrintErr("R8B PROBE FAIL: no reanim library");
            GetTree().Quit(1);
            return;
        }

        var summaries = new Dictionary<int, string>();
        var shotLists = new Dictionary<int, List<long>>();
        var blendLists = new Dictionary<int, List<int>>();
        foreach (var fps in new[] { 30, 60, 144 })
        {
            var summary = RunShooter(library, catalog, fps, out var shots, out var blendSeq);
            summaries[fps] = summary;
            shotLists[fps] = shots;
            blendLists[fps] = blendSeq;
        }
        Check(shotLists[30].SequenceEqual(shotLists[60]) && shotLists[30].SequenceEqual(shotLists[144]),
            $"P_01 shot ticks differ across 30/60/144: {Join(shotLists[30])} | {Join(shotLists[60])} | {Join(shotLists[144])}");
        Check(blendLists[30].SequenceEqual(blendLists[60]) && blendLists[30].SequenceEqual(blendLists[144]),
            $"P_01 20-tick StartBlend trace differs across 30/60/144: {Join(blendLists[30])} | {Join(blendLists[60])} | {Join(blendLists[144])}");
        RunPlantDeathAndFlash(library, catalog);

        GD.Print($"ACTOR GAP R8B probe done checks={_checks} failures={_failures}");
        foreach (var fps in new[] { 30, 60, 144 })
            GD.Print($"R8B {fps}fps {summaries[fps]}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private string RunShooter(ReanimAssetLibrary library, ActorCatalog catalog, int fps,
        out List<long> shotTicks, out List<int> blendSeq)
    {
        const uint seed = 1234;
        var shoot = catalog.GetPlant(0).Shoot!;
        var host = new ProbeHost(seed)
        {
            Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
        };
        var actor = Actor.Spawn(ActorId.Parse("P_01"), catalog, library, 40f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 1);
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        var head = sprite.Head!;
        var clock = new ActorFrameClock();
        shotTicks = new List<long>();
        blendSeq = new List<int>();
        var lastCount = 0;
        long simulationTick = 0;
        long firstLaunchTick = -1;
        long firstLaunchFrame = -1;
        var firstLaunchSeen = false;
        var returnBlendSeen = false;
        var returnBlendCounter = -1;
        var returnBlendFrame = -1;
        Transform2D oldPose = Transform2D.Identity;
        var oldPoseCaptured = false;
        var oldPoseTrack = "idle_mouth";
        var factorOneOk = false;
        var factorHalfOk = false;
        var blendEndOk = false;
        var midDetail = string.Empty;
        var frames = fps * 10;
        var dt = 1d / fps;
        for (var frame = 0; frame < frames; frame++)
        {
            if (body.AutoAdvance)
                body.Advance((float)dt);
            var steps = clock.Advance(dt);
            for (var step = 0; step < steps; step++)
            {
                simulationTick++;
                host.Tick = (int)simulationTick;
                // Capture the idle pose immediately before the tick whose UpdateShooter
                // decrements the launch counter 1 -> 0 and calls StartBlend(20).
                if (!oldPoseCaptured && !firstLaunchSeen && actor.State.AttackCooldown == 1)
                {
                    oldPose = head.GetTrackTransform(oldPoseTrack);
                    oldPoseCaptured = true;
                }
                actor.Tick(host);
                actor.SyncVisualFrame();

                if (actor.State.ShotActive && actor.State.ShotTick == 0 && !firstLaunchSeen)
                {
                    firstLaunchSeen = true;
                    firstLaunchTick = simulationTick;
                    firstLaunchFrame = frame;
                    Check(firstLaunchTick == 109, $"{fps}fps first launch tick {firstLaunchTick} != 109 (r57 order: rate, blink 400+Rand(400), then Rand(151)=109, override; tick 109 decrements to 0)");
                    Check(actor.State.AttackCooldown == new Mt19937AfterOne(seed).FirstReset,
                        $"{fps}fps reset at first launch is {actor.State.AttackCooldown}, expected {new Mt19937AfterOne(seed).FirstReset}");
                    Check(head.CurrentAnimation?.Name == shoot.Animation, $"{fps}fps head not in anim_shooting at launch (got {head.CurrentAnimation?.Name})");
                    Check(head.MaxBlendCounter == 20, $"{fps}fps StartBlend counter at launch is {head.MaxBlendCounter}, expected 20");
                    Check(head.HasActiveBlend, $"{fps}fps StartBlend did not activate at launch");
                    if (oldPoseCaptured)
                    {
                        var p0 = head.GetTrackTransform(oldPoseTrack);
                        factorOneOk = Math.Abs(p0.Origin.X - oldPose.Origin.X) < 0.001f &&
                                     Math.Abs(p0.Origin.Y - oldPose.Origin.Y) < 0.001f &&
                                     Math.Abs(p0.X.X - oldPose.X.X) < 0.001f &&
                                     Math.Abs(p0.Y.Y - oldPose.Y.Y) < 0.001f;
                        Check(factorOneOk, $"{fps}fps StartBlend factor=1 pose != captured idle pose: ({p0.Origin.X:F4},{p0.Origin.Y:F4}) vs ({oldPose.Origin.X:F4},{oldPose.Origin.Y:F4})");
                    }
                }
                if (firstLaunchSeen && simulationTick >= firstLaunchTick && simulationTick <= firstLaunchTick + 21)
                {
                    var counter = head.MaxBlendCounter;
                    blendSeq.Add(counter);
                    if (simulationTick == firstLaunchTick + 10)
                    {
                        var poseMid = head.GetTrackTransform(oldPoseTrack);
                        var newX = UnblendedTrackX(head, oldPoseTrack);
                        var expected = newX + (oldPose.Origin.X - newX) * 0.5f;
                        factorHalfOk = Math.Abs(poseMid.Origin.X - expected) < 0.01f &&
                                      Math.Abs(poseMid.Origin.X - oldPose.Origin.X) > 0.001f &&
                                      Math.Abs(poseMid.Origin.X - newX) > 0.001f;
                        Check(factorHalfOk, $"{fps}fps StartBlend factor=0.5 origin {poseMid.Origin.X:F4} != expected {expected:F4} (new {newX:F4}, old {oldPose.Origin.X:F4})");
                        midDetail = $"blendCounter={counter} oldX={oldPose.Origin.X:F3} newX={newX:F3} blendedX={poseMid.Origin.X:F3}";
                    }
                    if (simulationTick == firstLaunchTick + 21)
                    {
                        var poseEnd = head.GetTrackTransform(oldPoseTrack);
                        var newX = UnblendedTrackX(head, oldPoseTrack);
                        blendEndOk = Math.Abs(poseEnd.Origin.X - newX) < 0.001f && !head.HasActiveBlend;
                        Check(blendEndOk, $"{fps}fps blend end pose {poseEnd.Origin.X:F4} != new pose {newX:F4} or blend still active={head.HasActiveBlend}");
                    }
                }
                if (host.Projectiles.Count != lastCount)
                {
                    Check(host.Projectiles.Count == lastCount + 1, $"{fps}fps more than one projectile on tick {simulationTick}");
                    lastCount = host.Projectiles.Count;
                    shotTicks.Add(simulationTick);
                    Check(actor.State.ShotTick == shoot.FireTick, $"{fps}fps fire ShotTick {actor.State.ShotTick} != {shoot.FireTick}");
                }
            }
            // Render-frame pass: ActorSprite._Process then the head's own ReanimPlayer.Advance(delta).
            var animBefore = head.CurrentAnimation?.Name;
            sprite._Process(dt);
            if (animBefore == shoot.Animation && head.CurrentAnimation?.Name == catalog.GetPlant(0).Reanim!.HeadIdle)
            {
                if (!returnBlendSeen)
                {
                    returnBlendSeen = true;
                    returnBlendCounter = head.MaxBlendCounter;
                    returnBlendFrame = frame;
                    Check(returnBlendCounter == 20,
                        $"{fps}fps return-to-idle StartBlend counter {returnBlendCounter} != 20");
                    Check(head.HasActiveBlend, $"{fps}fps return-to-idle StartBlend not active");
                }
            }
            if (head.AutoAdvance)
                head.Advance((float)dt);
        }

        var expectedShots = new long[] { 143, 282, 421, 567, 710, 858 };
        Check(shotTicks.SequenceEqual(expectedShots), $"{fps}fps shot ticks [{Join(shotTicks)}] != [{Join(expectedShots)}]");
        for (var i = 1; i < shotTicks.Count; i++)
            Check(shotTicks[i] - shotTicks[i - 1] is >= 136 and <= 150,
                $"{fps}fps shot gap {shotTicks[i] - shotTicks[i - 1]} outside 136..150");
        var expectedBlend = Enumerable.Range(0, 22).Select(i => Math.Max(0, 20 - i)).ToList();
        Check(blendSeq.SequenceEqual(expectedBlend), $"{fps}fps blend counter trace [{Join(blendSeq)}] != expected [20..0,0]");
        Check(returnBlendSeen, $"{fps}fps never observed StartBlend(20) when the shooting layer returned to idle");
        Check(oldPoseCaptured, $"{fps}fps did not capture idle pose before launch");
        Check(factorOneOk, $"{fps}fps StartBlend factor=1 snapshot check failed");
        Check(factorHalfOk, $"{fps}fps StartBlend factor=0.5 check failed");
        Check(blendEndOk, $"{fps}fps StartBlend completion check failed");
        Check(body.CurrentAnimation?.Name == catalog.GetPlant(0).Reanim!.BodyIdle, $"{fps}fps body idle changed ({body.CurrentAnimation?.Name})");
        // A new launch (counter hit 0 again at tick 987) can already be playing anim_shooting
        // at the 10 s boundary; what matters is that the previous shot returned to idle via
        // StartBlend (returnBlendSeen above) and no state is stuck.
        Check(head.CurrentAnimation?.Name is "anim_shooting" or "anim_head_idle", $"{fps}fps head ended in an unexpected clip ({head.CurrentAnimation?.Name})");
        return $"shots=[{Join(shotTicks)}] blend=[{Join(blendSeq)}] {midDetail} returnBlend(counter={returnBlendCounter},atFrame={returnBlendFrame}) head={head.CurrentAnimation?.Name}";
    }

    private void RunPlantDeathAndFlash(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        var host = new ProbeHost(77);
        var actor = Actor.Spawn(ActorId.Parse("P_01"), catalog, library, 200f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 31);
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        var head = sprite.Head!;
        host.EventSink = evt => actor.OnActorEvent(evt);
        actor.SyncVisualFrame();
        Check(sprite.Visible, "plant sprite should start visible");
        Check(body.ExtraAdditiveStrength == 0f && !body.HasExtraAdditivePass, "plant must start without additive flash");

        var died = ActorSimulation.ApplyDamage(actor.State, 4, DamageKind.Eaten, host);
        Check(!died && actor.State.IsAlive && !actor.State.RemoveRequested, "first 4-damage chew must not kill a 300 HP plant");
        Check(actor.State.Health == 296, $"health after first chew {actor.State.Health} != 296");
        // r9: EatPlant only sets mRecentlyEatenCountdown=50. The flash is refreshed by
        // Zombie::AnimateChewEffect at reanim timed events, not by the 4-tick bite.
        Check(actor.State.EatenFlashCountdown == 0, $"EatenDamage must not refresh flash (countdown {actor.State.EatenFlashCountdown})");
        Check(actor.State.RecentlyEatenCountdown == 50, $"RecentlyEatenCountdown after chew {actor.State.RecentlyEatenCountdown} != 50");
        // Deliver the target-plant ChewEffect exactly as ActorSceneBridge.ReportActorEvent does.
        actor.OnActorEvent(new ActorEvent(ActorEventType.ChewEffect, actor.State.Handle, actor.State.ActorId, 0, 25, 0, 0, actor.State.X, actor.State.Y));
        Check(actor.State.EatenFlashCountdown == 25, $"EatenFlashCountdown after ChewEffect {actor.State.EatenFlashCountdown} != 25");
        actor.SyncVisualFrame();
        Check(sprite.Visible, "plant must stay visible while alive");
        var expectedStrength = 75f / 255f;
        Check(Math.Abs(body.ExtraAdditiveStrength - expectedStrength) < 0.0005f,
            $"body additive strength {body.ExtraAdditiveStrength:F4} != 75/255 ({expectedStrength:F4})");
        Check(Math.Abs(head.ExtraAdditiveStrength - expectedStrength) < 0.0005f,
            $"head additive strength {head.ExtraAdditiveStrength:F4} != 75/255");
        Check(body.HasExtraAdditivePass && head.HasExtraAdditivePass, "inline additive layers should be active after chew");
        Check(body.GetNodeOrNull<ReanimPlayer>("ExtraAdditivePass") is null,
            "whole-model ExtraAdditivePass child must not exist (it overlaid later normal tracks)");
        Check(body.InlineAdditiveLayerCount > 0 && body.InlineAdditiveLayerCount == body.AdditiveLayerTrackOrder.Count * 2,
            $"inline additive must be ordered normal/additive pairs (layers={body.InlineAdditiveLayerCount}, tracks={body.AdditiveLayerTrackOrder.Count})");
        var firstTrack = body.AdditiveLayerTrackOrder[0];
        var normalLayer = body.GetNodeOrNull<CanvasItem>($"Track_{firstTrack:00}_Norm");
        var additiveLayer = body.GetNodeOrNull<CanvasItem>($"Track_{firstTrack:00}_Add");
        Check(normalLayer is not null && normalLayer.Visible && additiveLayer is not null && additiveLayer.Visible,
            "first normal/additive track-layer pair is missing or hidden");
        Check(body.GetChild(body.GetChildCount() - 2) == body.GetNodeOrNull<CanvasItem>($"Track_{body.AdditiveLayerTrackOrder[^1]:00}_Norm") &&
              body.GetChild(body.GetChildCount() - 1) == body.GetNodeOrNull<CanvasItem>($"Track_{body.AdditiveLayerTrackOrder[^1]:00}_Add"),
            "normal/additive layers are not interleaved in track order");
        var material = additiveLayer?.Material as CanvasItemMaterial;
        Check(material is { BlendMode: CanvasItemMaterial.BlendModeEnum.Add }, "additive layer is not CanvasItemMaterial Add");
        Check(normalLayer?.Material is null, "normal track layer must use default mix material");
        var ordered = true;
        for (var i = 1; i < body.AdditiveLayerTrackOrder.Count; i++)
            ordered &= body.AdditiveLayerTrackOrder[i - 1] < body.AdditiveLayerTrackOrder[i];
        Check(ordered, "additive layer track order is not ascending original track index");

        // 10 ticks later: countdown 15 -> gray 45/255, then 25 ticks -> 0 / hidden.
        for (var tick = 1; tick <= 10; tick++)
        {
            host.Tick = tick;
            actor.Tick(host);
        }
        Check(actor.State.EatenFlashCountdown == 15, $"flash countdown after 10 ticks {actor.State.EatenFlashCountdown} != 15");
        Check(Math.Abs(body.ExtraAdditiveStrength - 45f / 255f) < 0.0005f,
            $"body additive strength after 10 ticks {body.ExtraAdditiveStrength:F4} != 45/255");
        for (var tick = 11; tick <= 25; tick++)
        {
            host.Tick = tick;
            actor.Tick(host);
        }
        Check(actor.State.EatenFlashCountdown == 0, $"flash countdown after 25 ticks {actor.State.EatenFlashCountdown} != 0");
        Check(body.ExtraAdditiveStrength == 0f && !body.HasExtraAdditivePass,
            $"additive flash should be off at countdown 0 (strength={body.ExtraAdditiveStrength}, visible={body.HasExtraAdditivePass})");
        Check(additiveLayer is not null && !additiveLayer.Visible && normalLayer is not null && !normalLayer.Visible,
            "inline additive/normal track layers should be hidden after flash expires");

        // Eat the remaining 296 HP at 4 per chew: the very last chew must hide and remove.
        var bites = 0;
        var diedAtBite = -1;
        while (diedAtBite < 0 && bites < 200)
        {
            bites++;
            host.Tick++;
            died = ActorSimulation.ApplyDamage(actor.State, 4, DamageKind.Eaten, host);
            if (died)
                diedAtBite = bites;
            else
                Check(actor.State.IsAlive && sprite.Visible, $"plant should remain alive/visible until lethal bite (bite {bites})");
        }
        Check(diedAtBite == 74, $"lethal chew count {diedAtBite} != 74 remaining (total 75 bites)");
        Check(actor.State.Health == 0, $"lethal chew leaves health {actor.State.Health} != 0");
        Check(actor.State.RemoveRequested, "lethal chew must set RemoveRequested (no 200-tick bridge fallback)");
        Check(actor.State.Phase == ActorPhase.Dead, $"lethal chew phase {actor.State.Phase} != Dead");
        Check(!actor.State.DeathStarted && !actor.State.HasOriginalDeathTimeline, "plant must not start a death animation/timeline");
        Check(!sprite.Visible, "plant sprite must be hidden immediately on the lethal chew");
        var shadow = sprite.GetNodeOrNull<CanvasItem>("Shadow");
        Check(shadow is null || !shadow.Visible, "plant shadow must be hidden immediately on death");
        Check(host.Cues.Count(c => c == "gulp") == 1, $"gulp cue count {host.Cues.Count(c => c == "gulp")} != 1");
        Check(host.Cues.Count == 1, $"unexpected cues on plant death: [{string.Join(",", host.Cues)}]");
        Check(host.Events.Any(e => e.Type == ActorEventType.Died && e.ActorHandle == actor.State.Handle), "Died event not reported on lethal chew");
        // Further sync/damage must keep it hidden/removed and never repeat the gulp.
        actor.SyncVisualFrame();
        Check(!sprite.Visible && actor.State.RemoveRequested, "plant must remain hidden/removed after a later sync");
        var more = ActorSimulation.ApplyDamage(actor.State, 4, DamageKind.Eaten, host);
        Check(!more && host.Cues.Count(c => c == "gulp") == 1, "dead plant accepted damage or replayed gulp");
        for (var tick = 0; tick < 250; tick++)
        {
            host.Tick++;
            ActorSimulation.Step(actor.State, host);
        }
        Check(!sprite.Visible && actor.State.RemoveRequested && host.Cues.Count(c => c == "gulp") == 1,
            "plant must never reappear or repeat gulp during the old 200-tick fallback window");
        GD.Print($"R8B plant visual: visible={sprite.Visible} phase={actor.State.Phase} removeRequested={actor.State.RemoveRequested} " +
                 $"flash={actor.State.EatenFlashCountdown} gulp={host.Cues.Count(c => c == "gulp")} bites={diedAtBite + 1 + 0}");
    }

    /// <summary>Animation-local unblended track origin X for the player's current cursor.</summary>
    private static float UnblendedTrackX(ReanimPlayer player, string trackName)
    {
        var track = player.Definition!.FindTrack(trackName)!;
        var animation = player.CurrentAnimation!;
        var local = Mathf.Clamp(player.Cursor, 0f, animation.FrameCount - 0.0001f);
        var offset = Math.Min((int)Mathf.Floor(local), animation.FrameCount - 1);
        var fraction = Mathf.Clamp(local - offset, 0f, 1f);
        var beforeIndex = Math.Min(animation.StartFrame + offset, track.Frames.Length - 1);
        var afterIndex = Math.Min(beforeIndex + 1, track.Frames.Length - 1);
        var before = track.Frames[beforeIndex];
        var after = track.Frames[afterIndex];
        return Mathf.Lerp(before.X, after.X, fraction);
    }

    private static string Join<T>(IEnumerable<T> values) => string.Join(",", values);

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
            return;
        _failures++;
        GD.PrintErr("R8B PROBE FAIL: " + message);
    }

    // Helper only used to make the expected first reset explicit in a readable check.
    private sealed class Mt19937AfterOne
    {
        public Mt19937AfterOne(uint seed)
        {
            var rng = new Mt19937(seed);
            // r57 PlantInitialize order: generic body rate, generic blink 400+Rand(400),
            // launch counter Rand(151), pea-family override 15..20; then UpdateShooter's reset.
            _ = rng.NextFloatRange(5f);
            _ = 400 + rng.NextBelow(400);
            _ = rng.NextBelow(151);
            _ = rng.NextFloatRange(5f);
            FirstReset = 150 - rng.NextBelow(15);
        }
        public int FirstReset { get; }
    }

    private sealed class ProbeHost : IActorHost
    {
        public ProbeHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public Action<ActorEvent>? EventSink { get; set; }
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Zombie.GetValueOrDefault();
            return Zombie.HasValue;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage, x, y, row, direction));
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { Events.Add(evt); EventSink?.Invoke(evt); }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
