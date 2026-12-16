using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 Repeater regression. Local 1.0.0.1051: Plant::UpdateShooting (0x464820) decrements
/// mShootingCounter and Fire()s when it reaches 1; Plant::UpdateShooter (0x45F8A0) calls
/// FindTargetAndFire at expiry (counter 0 after reset 150-Rand(15)) and again whenever
/// mLaunchCounter==25 (Repeater seed 7). FindTargetAndFire sets the animation counter to 26
/// at rate 45fps regardless of an already running shooting animation. The second animation's
/// shot therefore reaches mShootingCounter==1 on the same 100Hz tick that the next primary
/// trigger restarts it: FindTargetAndFire has no ShotActive guard and must not be swallowed
/// while the first shot's muzzle release is still pending for the visual sync.
/// </summary>
public class RepeaterR41Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly ActorTarget Target = new(99, ActorId.Zombie(1), 500f, 280f, 2, 270);

    [Fact]
    public void Repeater_Data_MatchesOriginalCounters_AndHasNoDeadBurstIntervalField()
    {
        var catalog = Catalog;
        var repeater = catalog.Plants.Single(p => p.Id == "P_08");
        var shooter = repeater.FindComponent("shooter")!;
        Assert.Equal(2, shooter.GetInt("burstCount", 0));
        Assert.Equal(150, shooter.GetInt("launchRate", 0));
        Assert.Equal(15, shooter.GetInt("launchResetJitter", 0));
        Assert.False(shooter.TryGet("burstIntervalTicks", out _));
        Assert.NotNull(repeater.Shoot);
        Assert.Equal("anim_shooting", repeater.Shoot!.Animation);
        Assert.Equal(SimCombat.RepeaterShootingCounter, repeater.Shoot.Counter);
        Assert.Equal(26, repeater.Shoot.Counter);
        Assert.Equal(SimCombat.RepeaterSecondaryLaunchCounter, 150 - repeater.Shoot.SecondaryStartDelayTicks);
        Assert.Equal(25, repeater.Shoot.FireTick);
        Assert.Equal(45f, repeater.Shoot.Rate, 3);
        Assert.Equal(11.25f, repeater.Shoot.FireFrame, 3);
        Assert.Equal(125, repeater.Shoot.SecondaryStartDelayTicks);
        Assert.Equal(25, 150 - repeater.Shoot.SecondaryStartDelayTicks);

        // Pea and SnowPea remain single-shot shooters with their original 35/34 contract.
        foreach (var id in new[] { "P_01", "P_06" })
        {
            var plant = catalog.Plants.Single(p => p.Id == id);
            Assert.Equal(1, plant.FindComponent("shooter")!.GetInt("burstCount", 0));
            Assert.Equal(0, plant.Shoot!.SecondaryStartDelayTicks);
            Assert.Equal(35, plant.Shoot.Counter);
            Assert.Equal(34, plant.Shoot.FireTick);
            Assert.Equal(35f, plant.Shoot.Rate, 3);
        }
    }

    /// <summary>
    /// Independent tick model of local UpdateShooting then UpdateShooter for Repeater:
    /// mShootingCounter starts at 26 whenever FindTargetAndFire succeeds (trigger at
    /// launchCounter==25 OR after the expiry reset); every following tick decrements first,
    /// fires exactly at value 1 (elapsed tick 25), and a trigger on that same tick restarts
    /// the counter at 26 after Fire has happened.
    /// </summary>
    private static List<long> ReferenceRepeaterShotTicks(uint seed, int ticks, bool target = true)
    {
        var rng = new Mt19937(seed);
        // r57 / R56-A01-A02 PlantInitialize order for Repeater (EN 0x45db60):
        //   generic body rate RandRangeFloat(10,15), generic mBlinkCountdown=400+Rand(400),
        //   mLaunchCounter=Rand(151) (ShooterComponent.OnSpawn), pea-family override RandRangeFloat(15,20).
        _ = rng.NextFloatRange(5f);
        var blinkCountdown = 400 + rng.NextBelow(400);
        var launch = rng.NextBelow(151);
        _ = rng.NextFloatRange(5f);
        var shooting = 0;
        var shots = new List<long>();
        for (var tick = 1; tick <= ticks; tick++)
        {
            if (shooting > 0)
            {
                shooting--;
                if (shooting == 1)
                    shots.Add(tick);
            }
            launch--;
            if (launch <= 0)
            {
                launch = 150 - rng.NextBelow(15);
                if (target)
                    shooting = 26;
            }
            if (launch == 25 && target)
                shooting = 26;
            // r57: UpdateBlink/DoBlink pre-roll after the shooter tick on the shared board RNG.
            if (blinkCountdown > 0)
            {
                blinkCountdown--;
                if (blinkCountdown == 0)
                    blinkCountdown = 400 + rng.NextBelow(400);
            }
        }
        return shots;
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(7u)]
    [InlineData(11u)]
    [InlineData(99u)]
    [InlineData(1234u)]
    [InlineData(20261216u)]
    public void Repeater_PureSimulation_MatchesOriginalUpdateShootingAndUpdateShooter(uint seed)
    {
        var catalog = Catalog;
        var definition = catalog.Plants.Single(p => p.Id == "P_08");
        var host = new Host(seed) { Zombie = Target };
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        var shots = new List<long>();
        const int ticks = 2000;
        for (var tick = 1; tick <= ticks; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            while (host.Projectiles.Count > shots.Count)
                shots.Add(tick);
        }
        var expected = ReferenceRepeaterShotTicks(seed, ticks);
        Assert.Equal(expected, shots);
        var gaps = shots.Zip(shots.Skip(1), (a, b) => b - a).ToList();
        Assert.NotEmpty(gaps);
        Assert.All(gaps, g => Assert.True(g == 25 || (g >= 111 && g <= 125), $"seed {seed}: gap {g}"));
        for (var i = 1; i < gaps.Count; i++)
            Assert.NotEqual(gaps[i] == 25, gaps[i - 1] == 25);
        Assert.Contains(25L, gaps);
        Assert.Contains(gaps, g => g is >= 111 and <= 125);
        Assert.Equal(expected.Count, actor.ShotsFired);
        Assert.Equal(expected.Count, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(expected.Count, host.Events.Count(e => e.Type == ActorEventType.ShotFrameReached));
        // A ShotStarted in the last 25 ticks of the window is still in flight at the cutoff.
        var startedCount = host.Events.Count(e => e.Type == ActorEventType.ShotStarted);
        Assert.InRange(startedCount - expected.Count, 0, 1);
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.ShotStarted), e => Assert.Equal(26, e.A));
        Assert.All(host.Events.Where(e => e.Type is ActorEventType.Shot or ActorEventType.ShotFrameReached), e => Assert.Equal(25, e.A));
    }

    [Fact]
    public void Repeater_Seed1234_OriginalScheduleIncludesInitialCounter25TriggerThenPairsEveryReset()
    {
        // r57 PlantInitialize order: generic rate, generic blink 400+Rand(400), launch
        // counter Rand(151) = 109, pea override 15..20. Local 0x45F8A0 checks ==25 on every
        // tick, so tick 84 starts the first double-shot animation (fires tick 109), then the
        // expiry trigger at tick 109 restarts it (fires tick 134), and so on for every reset.
        // The periodic generic blink pre-roll (400+Rand(400)) runs after the shooter tick.
        var expected = new long[] { 109, 134, 248, 273, 387, 412, 533, 558, 676, 701, 824, 849, 971, 996, 1120, 1145 };
        var reference = ReferenceRepeaterShotTicks(1234, 1200);
        Assert.Equal(expected, reference);
        var catalog = Catalog;
        var definition = catalog.Plants.Single(p => p.Id == "P_08");
        var host = new Host(1234) { Zombie = Target };
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        Assert.Equal(109, actor.AttackCooldown);
        var shots = new List<long>();
        for (var tick = 1; tick <= 1200; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            while (host.Projectiles.Count > shots.Count)
                shots.Add(tick);
        }
        Assert.Equal(expected, shots);
        var gaps = shots.Zip(shots.Skip(1), (a, b) => b - a).ToList();
        Assert.Equal(new long[] { 25, 114, 25, 114, 25, 121, 25, 118, 25, 123, 25, 122, 25, 124, 25 }, gaps);
        Assert.Equal(16, actor.ShotsFired);
        // ShotStarted occurs 25 ticks before each release (the animation counter is 26 and
        // the first decrement happens on the following 100Hz tick).
        var started = host.Events.Where(e => e.Type == ActorEventType.ShotStarted).ToList();
        Assert.Equal(expected.Length, started.Count);
        Assert.All(started, e => Assert.Equal(26, e.A));
        Assert.Equal(16, host.Projectiles.Count);
        Assert.All(host.Projectiles, p => Assert.Equal("PEA", p.ProjectileId));
        Assert.Equal(expected.Length, host.Cues.Count(c => c == "shoot"));
    }

    [Fact]
    public void Repeater_Seed1234_FirstShotAtTick109_HasPendingReleaseOwnedByPreviousGeneration_AndNextPrimarySurvives()
    {
        // Deterministic core-level reproduction of the visual-bound tick order: Step() marks
        // the secondary animation's shot pending; later in the SAME Step UpdateShooter expires
        // and FindTargetAndFire starts the next primary animation. Sync (ReleaseShot) runs after Step.
        var catalog = Catalog;
        var definition = catalog.Plants.Single(p => p.Id == "P_08");
        var host = new Host(1234) { Zombie = Target };
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        actor.VisualBound = true;
        var shots = new List<long>();
        for (var tick = 1; tick <= 400; tick++)
        {
            host.Tick = tick;
            actor.SetVisualMuzzle(10f, 20f);
            ActorSimulation.Step(actor, host);
            if (tick == 84)
            {
                Assert.True(actor.ShotActive);
                Assert.Equal(0, actor.ShotTick);
                Assert.Empty(host.Projectiles);
            }
            if (tick == 109)
            {
                // UpdateShooting set pending for generator N at tick 25, then UpdateShooter
                // restarted generator N+1 (ShotTick 0) on the same tick.
                Assert.True(actor.ShotReleasePending);
                Assert.Equal(25, actor.PendingShotTick);
                Assert.Equal(11.25f, actor.PendingShotFrame, 3);
                Assert.Equal(actor.ShotGeneration - 1, actor.PendingShotGeneration);
                Assert.True(actor.ShotActive);
                Assert.Equal(0, actor.ShotTick);
                Assert.Equal(0f, actor.ShotFrame);
                Assert.Equal(139, actor.AttackCooldown);
                ActorSimulation.ReleaseShot(actor, host, 10f, 20f);
                Assert.Single(host.Projectiles);
                shots.Add(tick);
                var evt = host.Events.Last(e => e.Type == ActorEventType.Shot);
                Assert.Equal(25, evt.A);
                Assert.Equal(1125, evt.B);
                Assert.Equal(1, actor.ShotsFired);
                // Releasing the previous generation must not clear the new primary animation.
                Assert.True(actor.ShotActive);
                Assert.Equal(0, actor.ShotTick);
                Assert.False(actor.ShotReleasePending);
            }
            else if (actor.ShotReleasePending)
            {
                var wasSameGeneration = actor.PendingShotGeneration == actor.ShotGeneration;
                ActorSimulation.ReleaseShot(actor, host, 10f, 20f);
                shots.Add(tick);
                if (tick == 134)
                {
                    Assert.True(wasSameGeneration);
                    Assert.Equal(25, actor.ShotTick);
                    Assert.False(actor.ShotActive);
                }
            }
        }
        Assert.Equal(new long[] { 109, 134, 248, 273, 387 }, shots);
        Assert.Equal(5, actor.ShotsFired);
        Assert.Equal(5, host.Projectiles.Count);
        Assert.All(host.Projectiles, p => Assert.Equal("PEA", p.ProjectileId));
    }

    [Fact]
    public void Repeater_Counter25_TriggersSecondaryAnimation_WithoutAPriorPrimaryAnimationInThatCycle()
    {
        // r57: seed 1234 launch counter starts at 109 after the generic rate/blink draws.
        // Target absent at initial expiry tick 109 (reset=139 consuming Rand(15)); target
        // appears at tick 200 before the launchCounter reaches 25 at tick 223. Local 0x45F8A0
        // calls FindTargetAndFire at ==25 even though no primary shot animation ran in this
        // cycle. Its 26/45fps animation fires at tick 248; expiry at 248 restarts primary → 273.
        var catalog = Catalog;
        var definition = catalog.Plants.Single(p => p.Id == "P_08");
        var host = new Host(1234); // no Zombie target initially
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        var shots = new List<long>();
        for (var tick = 1; tick <= 500; tick++)
        {
            if (tick == 200)
                host.Zombie = Target;
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            while (host.Projectiles.Count > shots.Count)
                shots.Add(tick);
            if (tick <= 199)
            {
                Assert.False(actor.ShotActive);
                Assert.Empty(host.Projectiles);
            }
            if (tick == 223)
            {
                Assert.True(actor.ShotActive);
                Assert.Equal(0, actor.ShotTick);
                Assert.Equal(25, actor.AttackCooldown);
            }
        }
        Assert.Equal(new long[] { 248, 273, 387, 412 }, shots);
        Assert.Equal(4, host.Projectiles.Count);
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.ShotStarted), e => Assert.Equal(26, e.A));
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.Shot), e => Assert.Equal(25, e.A));
    }

    [Fact]
    public void Repeater_NoTarget_NeverStartsShootingAnimationOrFires()
    {
        var catalog = Catalog;
        var definition = catalog.Plants.Single(p => p.Id == "P_08");
        var host = new Host(1234);
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        for (var tick = 1; tick <= 600; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            Assert.False(actor.ShotActive);
            Assert.False(actor.ShotReleasePending);
        }
        Assert.Empty(host.Projectiles);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ShotStarted or ActorEventType.ShotFrameReached or ActorEventType.Shot);
        Assert.Equal(0, actor.ShotsFired);
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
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
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
