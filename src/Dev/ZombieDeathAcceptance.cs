using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r3-critical-death acceptance. Runs the exact same Z_01 damage schedule at 30/60/144
/// render FPS and compares a per-100Hz-tick snapshot of:
///   arm/head state, head/arm hidden tracks, upper-arm image override,
///   head/arm particle X/Y/Spin/Age/Alpha, death clip frame, mZombieFade and alpha,
///   body reanim cursor and removal tick.
/// The only thing that may differ is wall-clock frame count; the snapshots are tick-indexed.
/// </summary>
public partial class ZombieDeathAcceptance : Node2D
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
            GD.PrintErr("ZOMBIE DEATH FAIL: no reanim library");
            GetTree().Quit(1);
            return;
        }

        var run30 = Run(catalog, library, 30);
        var run60 = Run(catalog, library, 60);
        var run144 = Run(catalog, library, 144);

        Check(run30.Snapshots.SequenceEqual(run60.Snapshots), Diff("30/60", run30.Snapshots, run60.Snapshots));
        Check(run30.Snapshots.SequenceEqual(run144.Snapshots), Diff("30/144", run30.Snapshots, run144.Snapshots));
        Check(run30.Snapshots.Count == run60.Snapshots.Count && run30.Snapshots.Count == run144.Snapshots.Count,
            "tick snapshot count differs");

        GD.Print($"ZOMBIE DEATH acceptance done checks={_checks} failures={_failures} " +
                 $"anim={run30.DeathAnimation} rate={run30.DeathRate:F3} animTicks={run30.DeathAnimationTicks} " +
                 $"fadeStart={run30.FadeStartTick} removed={run30.RemovedTick} " +
                 $"headSpawn={run30.HeadSpawnTick} headLand={run30.HeadLandTick} " +
                 $"alphaAtFade0={run30.FadeAlpha0:F4} alphaAtFade5={run30.FadeAlpha5:F4} " +
                 $"headDropX={run30.HeadDropX:F4} headDropY={run30.HeadDropY:F4} ticks30={run30.Snapshots.Count}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private RunResult Run(ActorCatalog catalog, Presentation.Reanim.ReanimAssetLibrary library, int fps)
    {
        var definition = catalog.GetZombie(0);
        var host = new Host(20261214);
        var actor = (ZombieActor)Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 700f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 1);
        var clock = new ActorFrameClock();
        var snapshots = new List<string>(460);
        long step = 0;
        var deathStep = -1;
        var headSpawnStep = -1;
        var headDropX = 0f;
        var headDropY = 0f;
        var headLandStep = -1;
        var fadeStartStep = -1;
        var removedStep = -1;
        var fadeAlpha0 = -1f;
        var fadeAlpha5 = -1f;

        for (var frame = 0; frame < fps * 8 && step < 460; frame++)
        {
            var ticks = clock.Advance(1d / fps);
            for (var i = 0; i < ticks; i++)
            {
                step++;
                host.Tick = (int)step;

                // Fixed source damage schedule: 270 -> 179 (arm) -> 89 (head) -> 0 (death).
                if (step == 5)
                    actor.ApplyDamage(91);
                else if (step == 6)
                    actor.ApplyDamage(90);
                else if (step == 7)
                    actor.ApplyDamage(89);

                actor.Tick(host);

                if (deathStep < 0 && actor.State.DeathStarted)
                    deathStep = (int)step;
                if (headSpawnStep < 0 && actor.State.HeadDropped && actor.LimbParticles.Count > 1)
                {
                    headSpawnStep = (int)step;
                    var headNode = FindHead(actor);
                    if (headNode?.State is { } headState)
                    {
                        headDropX = headState.X;
                        headDropY = headState.Y;
                    }
                }

                var head = FindHead(actor);
                if (head?.State is { } hs)
                {
                    if (headLandStep < 0 && hs.Y >= headDropY + 89.9f)
                        headLandStep = (int)step;
                }

                if (fadeStartStep < 0 && actor.State.CorpseFade >= 0)
                    fadeStartStep = (int)step;
                if (fadeAlpha0 < 0f && actor.State.CorpseFade == 1)
                    fadeAlpha0 = actor.Sprite?.Modulate.A ?? -1f;
                if (fadeAlpha5 < 0f && actor.State.CorpseFade == 5)
                    fadeAlpha5 = actor.Sprite?.Modulate.A ?? -1f;
                if (removedStep < 0 && actor.State.RemoveRequested)
                    removedStep = (int)step;

                snapshots.Add(Snapshot(step, actor));
            }
        }

        Check(deathStep > 0, "death never started");
        Check(actor.State.HeadDropped, "head never dropped");
        Check(actor.State.ArmDropped, "arm never dropped");
        Check(fadeStartStep > 0, "fade never started");
        Check(removedStep > 0, "corpse never removed");
        Check(deathStep > 0 && fadeStartStep == deathStep + actor.State.DeathAnimationTicks - 1,
            $"fade start {fadeStartStep} != death {deathStep} + animTicks {actor.State.DeathAnimationTicks} - 1");
        var holdTicks = definition.Death!.HoldTicks;
        var expectedRemoved = holdTicks <= 0 ? fadeStartStep : fadeStartStep + holdTicks - 1;
        Check(removedStep == expectedRemoved,
            $"removed {removedStep} != expected {expectedRemoved} (hold {holdTicks})");
        Check(actor.Sprite?.Body is not null && Math.Abs(actor.Sprite.Body.Cursor - actor.State.DeathAnimationFrame) < 0.001f,
            "body death cursor != state frame");
        Check(actor.Sprite?.Body?.CurrentAnimation?.Name == actor.State.DeathAnimation,
            "body is not playing the selected death clip");
        Check(actor.Sprite?.Body?.TrackImageOverrides.ContainsKey("Zombie_outerarm_upper") == true,
            "arm upper2 image override missing");
        Check(actor.Sprite?.Body?.IsTrackVisibleNow("anim_head1") == false, "head track still visible");
        Check(actor.Sprite?.Body?.IsTrackVisibleNow("Zombie_outerarm_lower") == false, "arm track still visible");
        Check(actor.LimbParticles.Count == 0, "limb particles did not expire by tick 460");
        Check(host.Cues.Count == 2 && host.Cues.All(cue => cue == "zombie_died"),
            "arm/head did not each play the limbs_pop cue");

        return new RunResult(snapshots, actor.State.DeathAnimation, actor.State.DeathRateFps,
            actor.State.DeathAnimationTicks, fadeStartStep, removedStep, headSpawnStep, headLandStep,
            fadeAlpha0, fadeAlpha5, headDropX, headDropY, host.Cues.Count);
    }

    private static LimbParticleNode? FindHead(ZombieActor actor) =>
        actor.LimbParticles.FirstOrDefault(p => p.Name.ToString().Contains("anim_head1", StringComparison.Ordinal));

    private static string Snapshot(long step, ZombieActor actor)
    {
        var state = actor.State;
        var sprite = actor.Sprite;
        var body = sprite?.Body;
        var arm = actor.LimbParticles.FirstOrDefault(p => p.Name.ToString().Contains("outerarm", StringComparison.Ordinal));
        var head = FindHead(actor);
        return string.Join("|",
            "t=" + step.ToString(CultureInfo.InvariantCulture),
            "hp=" + state.Health.ToString(CultureInfo.InvariantCulture),
            "arm=" + state.ArmDropped,
            "head=" + state.HeadDropped,
            "phase=" + state.Phase,
            "death=" + state.DeathStarted,
            "clip=" + state.DeathAnimation,
            "rate=" + F(state.DeathRateFps),
            "animTicks=" + state.DeathAnimationTicks,
            "deathTick=" + state.DeathTicks,
            "frame=" + F(state.DeathAnimationFrame),
            "fade=" + state.CorpseFade,
            "alpha=" + F(state.CorpseAlpha),
            "removed=" + state.RemoveRequested,
            "bodyCursor=" + F(body?.Cursor ?? -1f),
            "bodyAnim=" + (body?.CurrentAnimation?.Name ?? "-"),
            "headVisible=" + (body?.IsTrackVisibleNow("anim_head1") ?? false),
            "armVisible=" + (body?.IsTrackVisibleNow("Zombie_outerarm_lower") ?? false),
            "upperOverride=" + (body?.TrackImageOverrides.ContainsKey("Zombie_outerarm_upper") ?? false),
            "modulateA=" + F(sprite?.Modulate.A ?? -1f),
            "armParticle=" + Particle(arm),
            "headParticle=" + Particle(head));
    }

    private static string Particle(LimbParticleNode? node)
    {
        if (node?.State is not { } state)
            return "-";
        return string.Join(",",
            F(state.X), F(state.Y), F(state.Spin), F(state.Alpha),
            state.Age.ToString(CultureInfo.InvariantCulture), state.Expired);
    }

    private static string F(float value) => value.ToString("F4", CultureInfo.InvariantCulture);

    private static string Diff(string label, IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        var count = Math.Min(a.Count, b.Count);
        for (var i = 0; i < count; i++)
        {
            if (a[i] != b[i])
                return $"{label} first difference at index {i}:\n  {a[i]}\n  {b[i]}";
        }
        return a.Count == b.Count ? $"{label} snapshots unexpectedly equal" : $"{label} length {a.Count} vs {b.Count}";
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
            return;
        _failures++;
        GD.PrintErr("ZOMBIE DEATH FAIL: " + message);
    }

    private sealed record RunResult(
        List<string> Snapshots,
        string DeathAnimation,
        float DeathRate,
        int DeathAnimationTicks,
        int FadeStartTick,
        int RemovedTick,
        int HeadSpawnTick,
        int HeadLandTick,
        float FadeAlpha0,
        float FadeAlpha5,
        float HeadDropX,
        float HeadDropY,
        int CueCount);

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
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
