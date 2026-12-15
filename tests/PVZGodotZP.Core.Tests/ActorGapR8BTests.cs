using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r8b actor gaps: local 1.0.0.1051 shooter cadence (0x45F8A0) and immediate plant death
/// on the lethal chew (Zombie::EatPlant -> SOUND_GULP + Plant::Die, GOTY Zombie.cpp:7115-7121).
/// </summary>
public class ActorGapR8BTests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void ShooterData_CarriesLocalLaunchRateAndResetJitter()
    {
        var catalog = Catalog;
        foreach (var id in new[] { "P_01", "P_06", "P_08", "P_09" })
        {
            var def = catalog.Plants.Single(p => p.Id == id);
            var shooter = def.FindComponent("shooter");
            Assert.NotNull(shooter);
            // Local table 0x69F2B0 entry +0x1C = 0x96 for every shooter; UpdateShooter 0x45F8A0
            // resets with Rand(15).
            Assert.Equal(150, shooter!.GetInt("launchRate", -1));
            Assert.Equal(15, shooter.GetInt("launchResetJitter", -1));
        }
    }

    /// <summary>
    /// Independent model of local PlantInitialize 0x45DEAD + UpdateShooter 0x45F8A0:
    /// initial mLaunchCounter = Rand(mLaunchRate+1), expiry reset = mLaunchRate - Rand(15),
    /// and the project's existing shooting animation contract fires at FireTick=34.
    /// </summary>
    private static List<long> ReferenceShotTicks(uint seed, int ticks)
    {
        var rng = new Mt19937(seed);
        var counter = rng.NextBelow(151);
        var shots = new List<long>();
        long? pendingFireTick = null;
        for (long tick = 1; tick <= ticks; tick++)
        {
            if (pendingFireTick == tick)
            {
                shots.Add(tick);
                pendingFireTick = null;
            }
            counter--;
            if (counter <= 0)
            {
                counter = 150 - rng.NextBelow(15);
                pendingFireTick = tick + 34;
            }
        }
        return shots;
    }

    [Fact]
    public void Peashooter_InitialLaunchCounter_IsRand151()
    {
        var catalog = Catalog;
        var definition = catalog.GetPlant(0);
        for (uint seed = 1; seed <= 20; seed++)
        {
            var host = new TestHost(seed) { Zombie = Target };
            var actor = ActorSimulation.Spawn(catalog, definition, seed, 40f, 280f, 2, 2, true, host);
            var reference = new Mt19937(seed);
            Assert.Equal(reference.NextBelow(151), actor.AttackCooldown);
            Assert.InRange(actor.AttackCooldown, 0, 150);
        }

        // One continuous stream: all 151 outcomes occur with a roughly flat distribution.
        var distributionHost = new TestHost(42);
        var histogram = new int[151];
        for (uint i = 0; i < 20000; i++)
        {
            var actor = ActorSimulation.Spawn(catalog, definition, i + 1, 40f, 280f, 2, 2, true, distributionHost);
            histogram[actor.AttackCooldown]++;
        }
        Assert.Equal(20000, histogram.Sum());
        Assert.All(histogram, count => Assert.InRange(count, 60, 220));
        Assert.True(histogram[0] > 0 && histogram[150] > 0);
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(7u)]
    [InlineData(11u)]
    [InlineData(99u)]
    [InlineData(1234u)]
    public void Peashooter_ShotSchedule_MatchesLocalUpdateShooter(uint seed)
    {
        var catalog = Catalog;
        var definition = catalog.GetPlant(0);
        var host = new TestHost(seed) { Zombie = Target };
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        var shots = new List<long>();
        var lastCount = 0;
        for (var tick = 1; tick <= 2000; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            if (host.Projectiles.Count != lastCount)
            {
                Assert.Equal(lastCount + 1, host.Projectiles.Count);
                lastCount = host.Projectiles.Count;
                shots.Add(tick);
            }
        }
        Assert.Equal(ReferenceShotTicks(seed, 2000), shots);
        Assert.True(shots.Count >= 12, $"expected a steady stream of shots, got {shots.Count}");
        for (var i = 1; i < shots.Count; i++)
            Assert.InRange(shots[i] - shots[i - 1], 136, 150);
        // First launch window: 0..150 initial counter -> launch tick 1..150, release +34.
        Assert.InRange(shots[0], 35, 184);
    }

    [Fact]
    public void Peashooter_ExpiryWithoutTarget_StillResetsCounter_AndNextShotWaitsForNextWindow()
    {
        var catalog = Catalog;
        var definition = catalog.GetPlant(0);
        var host = new TestHost(7); // no Zombie target
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        var reference = new Mt19937(7);
        var initial = reference.NextBelow(151);
        Assert.Equal(41, initial);
        Assert.Equal(initial, actor.AttackCooldown);

        for (var tick = 1; tick < initial; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            Assert.False(actor.ShotActive);
            Assert.Empty(host.Projectiles);
        }
        Assert.Equal(1, actor.AttackCooldown);

        host.Tick = initial; // tick 41: counter hits 0 with no target
        ActorSimulation.Step(actor, host);
        var firstReset = 150 - reference.NextBelow(15);
        Assert.Equal(firstReset, actor.AttackCooldown);
        Assert.Equal(143, actor.AttackCooldown);
        Assert.False(actor.ShotActive);
        Assert.Empty(host.Projectiles);

        // Target appears one tick after the missed window. FindTargetAndFire is only
        // attempted on an expiry tick, so the plant must wait for the next 136..150 window.
        host.Zombie = Target;
        for (var tick = 42; tick < 41 + firstReset; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            Assert.False(actor.ShotActive);
            Assert.Empty(host.Projectiles);
        }
        Assert.Equal(1, actor.AttackCooldown);
        host.Tick = 41 + firstReset; // tick 184: next expiry starts the shot
        ActorSimulation.Step(actor, host);
        Assert.True(actor.ShotActive);
        Assert.InRange(actor.AttackCooldown, 136, 150);
        Assert.Empty(host.Projectiles);
        for (var i = 1; i <= 34; i++)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
            if (i < 34)
                Assert.Empty(host.Projectiles);
        }
        Assert.Single(host.Projectiles);
        Assert.Equal(41 + firstReset + 34, host.Tick);
        Assert.Equal(218, host.Tick);
    }

    [Fact]
    public void Repeater_SecondShotAtCounter25_MatchesLocalUpdateShooter()
    {
        var catalog = Catalog;
        var definition = catalog.Plants.Single(p => p.Id == "P_08");
        Assert.Equal(2, definition.FindComponent("shooter")!.GetInt("burstCount", 0));
        var host = new TestHost(1234) { Zombie = Target };
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        var shots = new List<long>();
        var last = 0;
        for (var tick = 1; tick <= 800; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            if (host.Projectiles.Count != last)
            {
                last = host.Projectiles.Count;
                shots.Add(tick);
            }
        }
        // Local 0x45F8A0: every tick that finds mLaunchCounter==25 calls FindTargetAndFire
        // for Repeater (seed 7), including the initial Rand(151) countdown: seed 1234 starts
        // at 144, so tick 119 hits 25 and starts a 26-counter/45fps animation that fires 25
        // ticks later at tick 144. On tick 144 the expiry trigger restarts the animation
        // (fires 169); tick 288 has the second animation's fire and the next expiry restart.
        // Local UpdateShooting 0x464820 fires at mShootingCounter==1. The complete original
        // schedule (also covering the VisualBound pending-release overlap) is pinned in
        // RepeaterR41Tests; this pure-simulation test keeps the shared burst/shooter cadence.
        Assert.Equal(new long[] { 144, 169, 288, 313, 425, 450, 563, 588, 702, 727 }, shots);
    }
    [Fact]
    public void EatenCountdown_ChewEffectRefreshesFlash_AndDecaysOncePer100HzTick()
    {
        var catalog = Catalog;
        var host = new TestHost(5);
        var plant = ActorSimulation.Spawn(catalog, catalog.GetPlant(0), 1, 200f, 280f, 2, 2, true, host);
        var died = ActorSimulation.ApplyDamage(plant, 4, DamageKind.Eaten, host);
        Assert.False(died);
        // EatPlant only sets mRecentlyEatenCountdown=50; the white flash is refreshed
        // by Zombie::AnimateChewEffect at reanim timed events, not by the 4-tick bite.
        Assert.Equal(0, plant.EatenFlashCountdown);
        Assert.Equal(50, plant.RecentlyEatenCountdown);
        Assert.True(plant.IsAlive);
        Assert.False(plant.RemoveRequested);
        plant.RefreshEatenFlash();
        Assert.Equal(25, plant.EatenFlashCountdown);
        for (var tick = 1; tick <= 10; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
        }
        Assert.Equal(15, plant.EatenFlashCountdown);
        Assert.Equal(40, plant.RecentlyEatenCountdown);
        for (var tick = 11; tick <= 25; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
        }
        Assert.Equal(0, plant.EatenFlashCountdown);
        Assert.Equal(25, plant.RecentlyEatenCountdown);
        for (var tick = 26; tick <= 50; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
        }
        Assert.Equal(0, plant.RecentlyEatenCountdown);
        // A second chew refreshes both counters.
        ActorSimulation.ApplyDamage(plant, 4, DamageKind.Eaten, host);
        Assert.Equal(0, plant.EatenFlashCountdown);
        Assert.Equal(50, plant.RecentlyEatenCountdown);
        plant.RefreshEatenFlash();
        Assert.Equal(25, plant.EatenFlashCountdown);
        Assert.True(plant.IsAlive);
    }

    [Fact]
    public void ZombieChewingPeashooter_NonLethalBitesFlash_AndLethalBiteRemovesPlantWithGulp()
    {
        var catalog = Catalog;
        var host = new TestHost(21);
        var plant = ActorSimulation.Spawn(catalog, catalog.GetPlant(0), 10, 200f, 280f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.GetZombie(0), 11, 230f, 280f, 2, 0, true, host);
        host.Instances[plant.Handle] = plant;
        host.Instances[zombie.Handle] = zombie;
        host.PlantInstance = plant;
        host.ZombieInstance = zombie;
        host.AutoApplyDamage = true;

        var firstBiteChecked = false;
        for (var tick = 1; tick <= 2000 && !plant.RemoveRequested; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (host.DamageKinds.Count == 0 || firstBiteChecked)
                continue;
            firstBiteChecked = true;
            Assert.Equal(DamageKind.Eaten, host.DamageKinds[^1]);
            Assert.Equal(296, plant.Health);
            Assert.Equal(ActorPhase.Idle, plant.Phase);
            Assert.False(plant.RemoveRequested || plant.DeathStarted);
            // Zombie::EatPlant sets mRecentlyEatenCountdown=50; the 4-tick bite does NOT
            // refresh the white flash. That follows the eat reanim timed events only.
            Assert.Equal(0, plant.EatenFlashCountdown);
            Assert.Equal(50, plant.RecentlyEatenCountdown);
        }

        Assert.True(firstBiteChecked);
        Assert.True(plant.RemoveRequested, "plant should request removal on the lethal chew tick");
        Assert.Equal(ActorPhase.Dead, plant.Phase);
        Assert.Equal(0, plant.Health);
        Assert.False(plant.IsAlive);
        Assert.False(plant.DeathStarted);
        Assert.False(plant.HasOriginalDeathTimeline);
        Assert.Equal(75, host.DamageKinds.Count(k => k == DamageKind.Eaten));
        Assert.Equal(1, host.Cues.Count(c => c == "gulp"));
        // No other cue: the plant death branch never invokes zombie death/limb cues.
        Assert.DoesNotContain("zombie_died", host.Cues);
        Assert.Equal(DamageKind.Eaten, host.DamageKinds[^1]);

        // The plant is already non-targetable; the zombie switches back to walking and
        // no further gulp or chew requests are emitted.
        var deadTick = host.Tick;
        for (var tick = deadTick + 1; tick <= deadTick + 40; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            Assert.Equal(75, host.DamageKinds.Count(k => k == DamageKind.Eaten));
            Assert.Equal(1, host.Cues.Count(c => c == "gulp"));
        }
        var zombieLeftPlant = zombie.Phase == ActorPhase.Walking;
        Assert.True(zombieLeftPlant, $"zombie kept eating a dead plant: phase={zombie.Phase}");
        Assert.NotNull(host.PlantInstance);
        Assert.False(host.PlantInstance!.IsAlive);

        // Further damage on the removed plant is ignored and never repeats the gulp.
        Assert.False(ActorSimulation.ApplyDamage(plant, 4, DamageKind.Eaten, host));
        Assert.Equal(1, host.Cues.Count(c => c == "gulp"));
        // Chomp sounds and ChewEffect target events arrive in pairs on the reanim beat;
        // the 4-tick bite cadence never emits a chomp by itself.
        Assert.True(host.Events.Count(e => e.Type == ActorEventType.ChewEffect) > 0);
        Assert.Equal(host.Events.Count(e => e.Type == ActorEventType.ChewEffect), host.Cues.Count(c => c == "chomp"));
    }

    [Fact]
    public void NonEatenLethalPlantDamage_AlsoRemovesImmediately_WithoutGulp()
    {
        var catalog = Catalog;
        var host = new TestHost(3);
        var plant = ActorSimulation.Spawn(catalog, catalog.GetPlant(0), 1, 200f, 280f, 2, 2, true, host);
        var died = ActorSimulation.ApplyDamage(plant, 999, DamageKind.Normal, host);
        Assert.True(died);
        Assert.True(plant.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, plant.Phase);
        Assert.DoesNotContain("gulp", host.Cues);
        Assert.False(plant.DeathStarted);
        Assert.False(plant.HasOriginalDeathTimeline);
    }

    private static readonly ActorTarget Target = new(99, ActorId.Zombie(1), 500f, 280f, 2, 270);

    private sealed class TestHost : IActorHost
    {
        public TestHost(uint seed) => Rng = new Mt19937(seed);

        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public ActorInstance? ZombieInstance { get; set; }
        public ActorInstance? PlantInstance { get; set; }
        public bool AutoApplyDamage { get; set; }
        public Dictionary<long, ActorInstance> Instances { get; } = new();
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<string> Cues { get; } = new();
        public List<DamageKind> DamageKinds { get; } = new();
        public List<ActorEvent> Events { get; } = new();

        public float GetRowY(int row) => 280f;

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (ZombieInstance is { IsAlive: true } zombie)
            {
                target = new ActorTarget(zombie.Handle, zombie.ActorId, zombie.X, zombie.Y, zombie.Row, zombie.Health);
                return true;
            }
            target = Zombie.GetValueOrDefault();
            return Zombie.HasValue;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (PlantInstance is { IsAlive: true } plant)
            {
                target = new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health);
                return true;
            }
            target = default;
            return false;
        }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage, x, y, row, direction));

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageKinds.Add(kind);
            if (AutoApplyDamage && Instances.TryGetValue(target.Handle, out var victim))
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }

        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt)
        {
            Events.Add(evt);
            // ActorSceneBridge.ReportActorEvent dispatches to the Actor named by
            // evt.ActorHandle; ChewEffect carries the TARGET PLANT handle.
            if (evt.Type == ActorEventType.ChewEffect && Instances.TryGetValue(evt.ActorHandle, out var target))
                target.RefreshEatenFlash(evt.A > 0 ? evt.A : 25, Tick);
        }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
