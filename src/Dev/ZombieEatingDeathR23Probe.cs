using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// actor-r23 acceptance probe (headless, deterministic 30/60/144 ActorFrameClock).
/// Covers Z_01/Z_04 eating -> lethal hit -> PlayDeathAnim contract:
///  - StopEating clears eat timing; death uses PLAY_ONCE_AND_HOLD and death rate;
///  - StartBlend(20) snapshots the eating pose, then decrements once per new 100Hz tick;
///  - repeated SyncVisualFrame calls do not consume extra blend ticks;
///  - anim_death (39f) and anim_death2 (33f) both play to hold, fade and remove;
///  - legacy Z_03 PlayDeath also blends from eating;
///  - signatures are identical at 30/60/144 render FPS.
/// Run: godot --headless --path . res://src/Dev/ZombieEatingDeathR23Probe.tscn
/// </summary>
public partial class ZombieEatingDeathR23Probe : Node2D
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
            GD.PrintErr("R23 PROBE no reanim library");
            GetTree().Quit(2);
            return;
        }

        try
        {
            var signatures = new Dictionary<string, Dictionary<int, string>>();
            foreach (var zombieId in new[] { "Z_01", "Z_04" })
            {
                var def = catalog.Zombies.Single(z => z.Id == zombieId);
                foreach (var expectedClip in new[] { "anim_death", "anim_death2" })
                {
                    var seed = FindSeedForDeathClip(catalog, zombieId, expectedClip);
                    var key = zombieId + "/" + expectedClip + "/seed=" + seed;
                    var byFps = new Dictionary<int, string>();
                    foreach (var fps in new[] { 30, 60, 144 })
                        byFps[fps] = RunCase(library, catalog, zombieId, fps, seed, expectedClip);
                    signatures[key] = byFps;
                    Check(byFps[30] == byFps[60] && byFps[30] == byFps[144],
                        key + ": 30/60/144 death signatures identical",
                        $"sigLen={byFps[30].Length}/{byFps[60].Length}/{byFps[144].Length}");
                    if (!(byFps[30] == byFps[60] && byFps[30] == byFps[144]))
                        LogFirstDiff(key, byFps[30], byFps[60]);
                }
            }
            RunLegacyBlendCheck(library, catalog);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R23 PROBE EXCEPTION " + ex);
        }

        GD.Print($"R23 PROBE done checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private static string Sig(int rel, ActorInstance s, ReanimPlayer b) =>
        $"{rel}:{s.Phase}:{s.DeathTicks}:{Fmt(s.DeathAnimTime, 5)}:{Fmt(s.DeathAnimationFrame, 4)}:" +
        $"{b.CurrentAnimation?.Name}:{Fmt(b.Cursor, 4)}:{b.MaxBlendCounter}:{Fmt(b.Speed, 4)}:{s.CorpseFade}";

    private static string Fmt(float v, int places) => v.ToString("F" + places, CultureInfo.InvariantCulture);

    private string RunCase(ReanimAssetLibrary library, ActorCatalog catalog, string zombieId, int fps,
        uint seed, string expectedClip)
    {
        var label = $"{zombieId}@{fps} seed={seed} clip={expectedClip}";
        var host = new ProbeHost(seed, new ActorTarget(42, ActorId.Plant(4), 200f, 280f, 2, 4000));
        var zombie = Actor.Spawn(ActorId.Parse(zombieId), catalog, library, 230f, 280f, 2, 0,
            true, false, host, 11);
        zombie.ProcessMode = Node.ProcessModeEnum.Disabled;
        host.Register(zombie);
        var body = zombie.Sprite!.Body!;

        var clock = new ActorFrameClock();
        var eatTicks = 0;
        var entryTick = -1;
        var frames = 0;
        while (eatTicks < 60 && frames < fps * 10)
        {
            var steps = clock.Advance(1d / fps);
            var hitTarget = false;
            for (var i = 0; i < steps; i++)
            {
                host.Tick++;
                zombie.Tick(host);
                if (entryTick < 0 && zombie.State.Phase == ActorPhase.Attacking) entryTick = host.Tick;
                if (zombie.State.Phase == ActorPhase.Attacking)
                {
                    eatTicks++;
                    if (eatTicks >= 60) { hitTarget = true; break; }
                }
            }
            frames++;
            if (hitTarget) break;
        }
        Check(eatTicks == 60 && entryTick > 0, label + ": reached 60 mid-eat ticks",
            $"entry={entryTick} eatTicks={eatTicks}");
        Check(zombie.State.Phase == ActorPhase.Attacking && body.CurrentAnimation?.Name == "anim_eat",
            label + ": before hit is eating",
            $"phase={zombie.State.Phase} anim={body.CurrentAnimation?.Name} eatT={Fmt(zombie.State.EatAnimTime, 4)}");

        var oldPose = body.GetTrackTransform("Zombie_body");
        var oldCursor = body.Cursor;
        var bitesBeforeHit = host.DamageRequests;
        var chompsBeforeHit = host.ChompRequests;
        var hitTick = host.Tick;
        zombie.ApplyDamage(2000, DamageKind.Normal);

        Check(zombie.State.Phase == ActorPhase.Dying && zombie.State.DeathStarted && zombie.State.Health == 0,
            label + ": lethal hit enters Dying/DeathStarted",
            $"phase={zombie.State.Phase} deathStarted={zombie.State.DeathStarted} hp={zombie.State.Health}");
        Check(zombie.State.DeathAnimation == expectedClip && body.CurrentAnimation?.Name == expectedClip,
            label + ": expected death clip selected",
            $"stateClip={zombie.State.DeathAnimation} bodyClip={body.CurrentAnimation?.Name}");
        var expectedSpeed = zombie.State.DeathRateFps / 12f;
        Check(MathF.Abs(body.Speed - expectedSpeed) < 0.0005f,
            label + ": death FPS applied as ReanimPlayer.Speed",
            $"speed={Fmt(body.Speed, 4)} expected={Fmt(expectedSpeed, 4)} rate={Fmt(zombie.State.DeathRateFps, 4)}");
        Check(body.HasActiveBlend && body.MaxBlendCounter == 20,
            label + ": PlayDeathAnim starts StartBlend(20) blend",
            $"active={body.HasActiveBlend} counter={body.MaxBlendCounter}");
        Check(!body.AutoAdvance && body.Cursor == 0f,
            label + ": death is seek-driven at frame zero on hit tick",
            $"auto={body.AutoAdvance} cursor={Fmt(body.Cursor, 4)} oldCursor={Fmt(oldCursor, 4)}");
        var hitPose = body.GetTrackTransform("Zombie_body");
        Check(Near(hitPose, oldPose, 0.03f),
            label + ": StartBlend(20) snapshot is the mid-eat pose",
            $"old={Pose(oldPose)} hit={Pose(hitPose)}");
        Check(zombie.State.EatAnimTime == 0f && zombie.State.EatAnimLastTime == -1f &&
            zombie.State.AttackCooldown == 0 && zombie.State.WalkDeltaX == 0f,
            label + ": StopEating clears eat cursor/attack timing",
            $"eatT={zombie.State.EatAnimTime} last={zombie.State.EatAnimLastTime} cd={zombie.State.AttackCooldown} dx={zombie.State.WalkDeltaX}");

        var sig = new StringBuilder();
        sig.Append(Sig(0, zombie.State, body));
        var lastCursor = -1f;
        var cursorMonotonic = true;
        var speedStable = true;
        var clipStable = true;
        var blendScheduleOk = true;
        var blendDoneAt20 = false;
        var removedAt = -1;
        var deathFrame = zombie.State.Definition.Death!;
        var framesInClip = deathFrame.FramesFor(expectedClip);
        var expectedRemove = zombie.State.DeathAnimationTicks + deathFrame.HoldTicks - 1;

        for (var f = 0; f < fps * 8 && removedAt < 0; f++)
        {
            var steps = clock.Advance(1d / fps);
            for (var i = 0; i < steps; i++)
            {
                host.Tick++;
                zombie.Tick(host);
                // Actor._Process also calls SyncVisualFrame at render cadence; duplicate calls at
                // the same DeathTicks must not decrement the 100Hz blend more than once.
                zombie.SyncVisualFrame();
                zombie.SyncVisualFrame();
                var rel = host.Tick - hitTick;
                var blend = body.MaxBlendCounter;
                var expectedBlend = Math.Max(0, 20 - rel);
                if (blend != expectedBlend) blendScheduleOk = false;
                if (rel == 20 && blend == 0 && !body.HasActiveBlend) blendDoneAt20 = true;
                if (body.Cursor + 0.00005f < lastCursor) cursorMonotonic = false;
                lastCursor = body.Cursor;
                if (MathF.Abs(body.Speed - expectedSpeed) > 0.0005f) speedStable = false;
                if (body.CurrentAnimation?.Name != expectedClip) clipStable = false;
                if (!body.HasActiveBlend && rel < 20) blendScheduleOk = false;
                sig.Append('|').Append(Sig(rel, zombie.State, body));
                if (zombie.State.RemoveRequested) { removedAt = rel; break; }
            }
        }

        Check(speedStable && clipStable, label + ": death clip and rate stay constant through fade");
        Check(blendScheduleOk && blendDoneAt20, label + ": blend decrements exactly once per 100Hz death tick and ends at +20",
            $"scheduleOk={blendScheduleOk} doneAt20={blendDoneAt20} finalCounter={body.MaxBlendCounter}");
        Check(cursorMonotonic, label + ": death cursor never goes backwards");
        Check(removedAt == expectedRemove, label + ": actor removed at clip-hold end",
            $"removedAt={removedAt} expected={expectedRemove} animTicks={zombie.State.DeathAnimationTicks} hold={deathFrame.HoldTicks}");
        Check(zombie.State.RemoveRequested && zombie.State.Phase == ActorPhase.Dead && zombie.State.CorpseFade == 0,
            label + ": ends Dead with CorpseFade 0",
            $"remove={zombie.State.RemoveRequested} phase={zombie.State.Phase} fade={zombie.State.CorpseFade}");
        Check(MathF.Abs(zombie.State.DeathAnimTime - 1f) < 0.00001f &&
            MathF.Abs(body.Cursor - (framesInClip - 1f)) < 0.01f &&
            MathF.Abs(zombie.Sprite!.Modulate.A) < 0.001f,
            label + ": death holds final frame and fades to zero",
            $"animT={Fmt(zombie.State.DeathAnimTime, 5)} cursor={Fmt(body.Cursor, 4)} last={framesInClip - 1} alpha={Fmt(zombie.Sprite!.Modulate.A, 4)}");
        Check(host.Events.Count(e => e.Type == ActorEventType.Died) == 1 &&
            host.Events.Count(e => e.Type == ActorEventType.Removed) == 1,
            label + ": exactly one Died and one Removed event");
        Check(host.DamageRequests == bitesBeforeHit && host.ChompRequests == chompsBeforeHit,
            label + ": no more eating requests/chomps after lethal hit",
            $"bites {bitesBeforeHit}->{host.DamageRequests} chomps {chompsBeforeHit}->{host.ChompRequests}");

        GD.Print($"R23 CASE {label} entry={entryTick} hit={hitTick} rate={Fmt(zombie.State.DeathRateFps, 4)} " +
                 $"animTicks={zombie.State.DeathAnimationTicks} removedAt={removedAt} blendAtHit=20 speed={Fmt(expectedSpeed, 4)}");
        zombie.Free();
        return sig.ToString();
    }

    private void RunLegacyBlendCheck(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        // r24-cone gives Z_02 the normal death data and S15-110 opts in Z_03/Z_05 as well;
        // SCREEN_DOOR_ZOMBIE (Z_07) still uses the legacy Sprite.PlayDeath path (same reanim Zombie).
        var def = catalog.Zombies.Single(z => z.Id == "Z_07");
        Check(def.Death is null, "legacy Z_07 has no DeathDefinition (uses Sprite.PlayDeath path)");
        var host = new ProbeHost(123, new ActorTarget(42, ActorId.Plant(4), 200f, 280f, 2, 4000));
        var zombie = Actor.Spawn(ActorId.Parse("Z_07"), catalog, library, 230f, 280f, 2, 0, true, false, host, 22);
        zombie.ProcessMode = Node.ProcessModeEnum.Disabled;
        host.Register(zombie);
        var body = zombie.Sprite!.Body!;
        var guard = 0;
        var eatTicks = 0;
        while (eatTicks < 60 && guard++ < 500)
        {
            host.Tick++;
            zombie.Tick(host);
            if (zombie.State.Phase == ActorPhase.Attacking) eatTicks++;
        }
        Check(eatTicks == 60 && body.CurrentAnimation?.Name == "anim_eat", "Z_07 legacy setup reached mid-eat");
        var oldPose = body.GetTrackTransform("Zombie_body");
        zombie.ApplyDamage(2000, DamageKind.Normal);
        var hitPose = body.GetTrackTransform("Zombie_body");
        Check(zombie.State.Phase == ActorPhase.Dying && !zombie.State.DeathStarted &&
            body.CurrentAnimation?.Name == "anim_death" && body.HasActiveBlend && body.MaxBlendCounter == 20 &&
            body.AutoAdvance && Near(hitPose, oldPose, 0.03f),
            "Z_07 PlayDeath fallback also StartBlend(20) snapshots mid-eat pose",
            $"anim={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter} auto={body.AutoAdvance}");
        var cursor0 = body.Cursor;
        body.Advance(0.01f);
        Check(body.MaxBlendCounter == 19 && body.Cursor > cursor0,
            "Z_07 PlayDeath blend decreases and cursor advances on auto path",
            $"counter={body.MaxBlendCounter} cursor={Fmt(body.Cursor, 4)}");
        for (var i = 0; i < 19; i++) body.Advance(0.01f);
        Check(!body.HasActiveBlend && body.MaxBlendCounter == 0, "Z_07 PlayDeath blend completes after 20 ticks");
        zombie.Free();
    }

    private uint FindSeedForDeathClip(ActorCatalog catalog, string zombieId, string expectedClip)
    {
        var def = catalog.Zombies.Single(z => z.Id == zombieId);
        for (uint seed = 1; seed <= 400; seed++)
        {
            var host = new ProbeHost(seed, new ActorTarget(42, ActorId.Plant(4), 200f, 280f, 2, 4000));
            var zombie = ActorSimulation.Spawn(catalog, def, seed, 230f, 280f, 2, 0, true, host);
            var guard = 0;
            var eating = 0;
            while (eating < 5 && guard++ < 300)
            {
                host.Tick++;
                ActorSimulation.Step(zombie, host);
                if (zombie.Phase == ActorPhase.Attacking) eating++;
            }
            if (eating < 5) continue;
            ActorSimulation.ApplyDamage(zombie, 2000, DamageKind.Normal, host);
            if (zombie.DeathAnimation == expectedClip) return seed;
        }
        throw new InvalidOperationException($"no seed <=400 selected {expectedClip} for {zombieId}");
    }

    private void Check(bool ok, string message, string detail = "")
    {
        _checks++;
        if (!ok)
        {
            _failures++;
            GD.PrintErr("R23 FAIL " + message + (detail.Length > 0 ? " | " + detail : ""));
        }
        else GD.Print("R23 PASS " + message + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static bool Near(Transform2D a, Transform2D b, float eps) =>
        (a.X - b.X).Length() < eps && (a.Y - b.Y).Length() < eps && (a.Origin - b.Origin).Length() < eps;

    private static string Pose(Transform2D m) =>
        $"x={Fmt(m.X.X, 3)},{Fmt(m.X.Y, 3)} y={Fmt(m.Y.X, 3)},{Fmt(m.Y.Y, 3)} o={Fmt(m.Origin.X, 3)},{Fmt(m.Origin.Y, 3)}";

    private static void LogFirstDiff(string key, string a, string b)
    {
        var i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        var start = Math.Max(0, i - 50);
        GD.PrintErr($"R23 DIFF {key} at {i}: A=[{a.Substring(start, Math.Min(160, a.Length - start))}]");
        GD.PrintErr($"R23 DIFF {key} at {i}: B=[{b.Substring(start, Math.Min(160, b.Length - start))}]");
    }

    private sealed class ProbeHost : IActorHost
    {
        private readonly Dictionary<long, Actor> _actors = new();
        private readonly ActorTarget _plant;
        public ProbeHost(uint seed, ActorTarget plant)
        {
            Rng = new Mt19937(seed);
            _plant = plant;
        }
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public int DamageRequests { get; private set; }
        public int ChompRequests { get; private set; }
        public void Register(Actor actor) => _actors[actor.Handle] = actor;
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (actor.IsZombie && _plant.Row == actor.Row) { target = _plant; return true; }
            target = default;
            return false;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) => DamageRequests++;
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) => ChompRequests++;
        public void ReportActorEvent(in ActorEvent evt)
        {
            Events.Add(evt);
            if (_actors.TryGetValue(evt.ActorHandle, out var actor) && GodotObject.IsInstanceValid(actor))
                actor.OnActorEvent(evt);
        }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
