using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r9 zombie source contract (local 1.0.0.1051):
///  - Zombie::UpdateAnimSpeed 0x52F050: eating Z_01 rate 36fps, anim_eat 40 frames;
///  - Zombie::Animate 0x52BCA0: chomp + AnimateChewEffect at normalized 0.14/0.68;
///  - EatPlant (0x52FB40) only sets RecentlyEatenCountdown=50, never the flash;
///  - Zombie::UpdatePlaying 0x52B4D0..0x52B551: headless bleed 20%/tick, 1 HP.
/// </summary>
public class ZombieR9Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void EatClock_UsesLocal36FpsAndAnimEatFrameCount()
    {
        var catalog = Catalog;
        var z01 = catalog.GetZombie(0);
        Assert.Equal(36f, z01.EatAnimationRateFps);
        Assert.Equal(40, z01.Reanim!.EatFrameCount);
        Assert.Equal(36f, catalog.GetZombie(1).EatAnimationRateFps);
        var z05 = catalog.Zombies.Single(z => z.Id == "Z_05");
        Assert.Equal(3, z05.LegacyIndex);
        Assert.Equal(20f, z05.EatAnimationRateFps);
        Assert.Equal(28, z05.Reanim!.EatFrameCount);
    }

    [Fact]
    public void ChewTimedEvents_FollowReanimBeat_NotFourTickBites()
    {
        var catalog = Catalog;
        var host = new TestHost(21);
        var plant = ActorSimulation.Spawn(catalog, catalog.GetPlant(0), 10, 200f, 280f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.GetZombie(0), 11, 230f, 280f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.ZombieInstance = zombie;
        host.Instances[plant.Handle] = plant;
        host.Instances[zombie.Handle] = zombie;
        var entryTick = -1;
        var flash = new Dictionary<long, int>();
        for (var tick = 1; tick <= 800 && !plant.RemoveRequested; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (entryTick < 0 && zombie.Phase == ActorPhase.Attacking)
                entryTick = tick;
            flash[tick] = plant.EatenFlashCountdown;
        }

        Assert.True(entryTick > 0, "zombie never started eating");
        Assert.True(plant.RemoveRequested, "plant should be eaten");
        // 75 bites of 4 on the global mZombieAge % 4 cadence: the first bite is the next
        // age multiple of 4 strictly after the walker entered Attacking (entry itself does
        // not run UpdateEating's bite branch).
        Assert.Equal(75, host.DamageTicks.Count);
        var expectedFirstBite = (entryTick / 4 + 1) * 4;
        Assert.Equal(expectedFirstBite, host.DamageTicks[0]);
        Assert.Equal(0, zombie.AgeTicks % 4);
        for (var i = 1; i < host.DamageTicks.Count; i++)
            Assert.Equal(4, host.DamageTicks[i] - host.DamageTicks[i - 1]);
        var relChomps = host.ChompTicks.Select(t => (int)(t - entryTick)).ToArray();
        var relEffects = host.ChewTicks.Select(t => (int)(t - entryTick)).ToArray();
        // Source order: s UpdateReanim -> .009; s+16 Animate checks [.135,.144) -> first
        // chomp/flash. s+15 only has [.126,.135) (not .14), so it must NOT fire early.
        // r57: the new shared-RNG PlantInitialize tokens (generic rate + generic blink) move
        // this seed's zombie entry to tick 7; the plant is eaten at tick 304. The sixth reanim
        // beat would be at entry+298 = tick 305, one tick after the plant is already removed,
        // so only five chomp timers fire. The beat spacing is unchanged.
        Assert.Equal(new[] { 16, 76, 127, 187, 238 }, relChomps);
        Assert.Equal(relChomps, relEffects);
        Assert.DoesNotContain(entryTick + 15, host.ChompTicks);
        Assert.Equal(5, host.Cues.Count(c => c == "chomp"));
        Assert.Equal(304, entryTick + 238 + 59); // last beat, then the plant dies before the next one
        Assert.Equal(1, host.Cues.Count(c => c == "gulp"));
        // The eat clock is normalized mAnimTime: +36*0.01/40 = +0.009 per 100Hz tick.
        Assert.InRange(zombie.EatAnimTime, 0f, 1f);
        // Every flash is the source max(old,25) written by ChewEffect, decays 1/tick,
        // and reaches 0 with long fully-dark gaps before the next chomp.
        Assert.Equal(25, flash[entryTick + 16]);
        Assert.Equal(24, flash[entryTick + 17]);
        Assert.Equal(0, flash[entryTick + 41]);
        for (var d = 41; d <= 75; d++)
            Assert.Equal(0, flash[entryTick + d]);
        Assert.Equal(25, flash[entryTick + 76]);
        Assert.Equal(25, flash[entryTick + 127]);
        // Bite ticks before the first timed event have no flash (old bug refreshed here).
        foreach (var d in new[] { 4, 8, 12 })
            Assert.Equal(0, flash[entryTick + d]);
        Assert.Equal(host.DamageTicks.Count, host.DamageKinds.Count);
    }

    [Fact]
    public void HeadlessZombie_BleedsOneOnRand5Zero_UsingHostRng()
    {
        var catalog = Catalog;
        var host = new TestHost(17);
        var zombie = ActorSimulation.Spawn(catalog, catalog.GetZombie(0), 21, 700f, 280f, 2, 0, true, host);
        // 270 -> 90: arm drops, head does not (strictly below 1/3).
        Assert.False(ActorSimulation.ApplyDamage(zombie, 180, DamageKind.Normal, host));
        Assert.True(zombie.ArmDropped);
        Assert.False(zombie.HeadDropped);
        host.Rng.Seed(2026);
        var before = new Mt19937(2026);
        var headTicks = 40;
        for (var i = 0; i < headTicks; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            Assert.Equal(90, zombie.Health);
        }
        // Without a dropped head the bleed does not roll and consumes no RNG.
        Assert.Equal(before.NextUInt32(), host.Rng.NextUInt32());

        Assert.False(ActorSimulation.ApplyDamage(zombie, 1, DamageKind.Normal, host));
        Assert.Equal(89, zombie.Health);
        Assert.True(zombie.HeadDropped);
        host.Rng.Seed(2026);
        var reference = new Mt19937(2026);
        var hits = 0;
        for (var i = 0; i < 150; i++)
        {
            host.Tick++;
            var hpBefore = zombie.Health;
            var shouldHit = reference.NextBelow(5) == 0;
            ActorSimulation.Step(zombie, host);
            if (shouldHit) hits++;
            Assert.Equal(hpBefore - (shouldHit ? 1 : 0), zombie.Health);
        }
        Assert.InRange(hits, 15, 45);
        Assert.True(zombie.IsAlive);
        Assert.Equal(89 - hits, zombie.Health);
        // Continue until the bleed finishes it: one Died event, ordinary death started.
        var guard = 0;
        while (zombie.IsAlive && guard++ < 5000)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }
        Assert.False(zombie.IsAlive);
        Assert.True(zombie.DeathStarted);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.Equal(0, zombie.Health);
    }

    [Fact]
    public void BridgeVisitingZombieBeforePlant_StillShowsPeakOnEventTick()
    {
        // Actual LevelScene bridge currently iterates zombie before plant (evidence:
        // old logs saw recent=49/flash=24 at firstBite/Chomp). Original UpdateGameObjects
        // is plants -> zombies; countdown tick stamps keep the source end-of-tick peak
        // (25 additive / 50 recent) regardless of the bridge visit order.
        var catalog = Catalog;
        var host = new TestHost(21);
        var plant = ActorSimulation.Spawn(catalog, catalog.GetPlant(0), 10, 200f, 280f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.GetZombie(0), 11, 230f, 280f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.ZombieInstance = zombie;
        host.Instances[plant.Handle] = plant;
        host.Instances[zombie.Handle] = zombie;
        var entry = -1;
        var firstBiteSeen = false;
        for (var tick = 1; tick <= 400; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(zombie, host); // bridge's observed order: zombie first
            ActorSimulation.Step(plant, host);
            if (entry < 0 && zombie.Phase == ActorPhase.Attacking) entry = tick;
            if (entry > 0 && !firstBiteSeen && host.DamageTicks.Count > 0)
            {
                firstBiteSeen = true;
                // Warm bites land on global age multiples of 4 (mZombieAge % 4 == 0).
                Assert.Equal((entry / 4 + 1) * 4, tick);
                Assert.Equal(0, zombie.AgeTicks % 4);
                Assert.Equal(50, plant.RecentlyEatenCountdown);
            }
            if (entry > 0 && tick == entry + 16)
                Assert.Equal(25, plant.EatenFlashCountdown);
            if (entry > 0 && tick == entry + 17)
            {
                Assert.Equal(24, plant.EatenFlashCountdown);
                // Warm bites follow the global age multiples. r43 added Zombie::Initialize's
                // shared-RNG mGroanCounter draw; r57 adds the plant's generic PlantInitialize
                // body-rate + blink countdown draws. For this seed the entry is now tick 7,
                // first bite tick 8, and bites land on 8,12,16,20,24: tick 24 (entry+17) IS
                // a bite tick again, so the just-refreshed countdown is 50 (the stamp keeps
                // the plant's earlier same-tick decrement from consuming it). One tick later
                // it would read 49.
                var lastBite = host.DamageTicks[^1];
                Assert.Equal(24, tick);
                Assert.Equal(24, lastBite);
                Assert.Equal(50 - (tick - lastBite), plant.RecentlyEatenCountdown);
                Assert.Equal(50, plant.RecentlyEatenCountdown);
            }
            if (entry > 0 && tick == entry + 41)
                Assert.Equal(0, plant.EatenFlashCountdown);
            if (entry > 0 && tick >= entry + 42) break;
        }
        Assert.True(entry > 0 && firstBiteSeen);
        Assert.Equal(entry + 16, host.ChompTicks[0]);
        Assert.Equal(entry + 16, host.ChewTicks[0]);
    }

    [Fact]
    public void HeadlessZombie_StopsChewingAndDoesNotChomp()
    {
        var catalog = Catalog;
        var host = new TestHost(31);
        var plant = ActorSimulation.Spawn(catalog, catalog.GetPlant(0), 30, 200f, 280f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.GetZombie(0), 31, 230f, 280f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.ZombieInstance = zombie;
        host.Instances[plant.Handle] = plant;
        host.Instances[zombie.Handle] = zombie;
        var entry = -1;
        for (var tick = 1; tick <= 400 && entry < 0; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (zombie.Phase == ActorPhase.Attacking) entry = tick;
        }
        Assert.True(entry > 0);
        for (var i = 0; i < 20; i++)
        {
            host.Tick++;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
        }
        var bitesBefore = host.DamageKinds.Count(k => k == DamageKind.Eaten);
        Assert.True(bitesBefore > 0);
        // 270 -> 89: head gone. UpdateEating 0x52F629 skips the chew when mHasHead=0.
        Assert.False(ActorSimulation.ApplyDamage(zombie, 181, DamageKind.Normal, host));
        Assert.True(zombie.HeadDropped);
        var healthAtDrop = plant.Health;
        var chompsAtDrop = host.Cues.Count(c => c == "chomp");
        host.Rng.Seed(7);
        for (var i = 0; i < 30; i++)
        {
            host.Tick++;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            Assert.Equal(healthAtDrop, plant.Health);
            Assert.Equal(bitesBefore, host.DamageKinds.Count(k => k == DamageKind.Eaten));
        }
        Assert.Equal(chompsAtDrop, host.Cues.Count(c => c == "chomp"));
    }

    private sealed class TestHost : IActorHost
    {
        public TestHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public ActorInstance? PlantInstance { get; set; }
        public ActorInstance? ZombieInstance { get; set; }
        public Dictionary<long, ActorInstance> Instances { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public List<int> DamageTicks { get; } = new();
        public List<int> ChompTicks { get; } = new();
        public List<int> ChewTicks { get; } = new();
        public List<DamageKind> DamageKinds { get; } = new();
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (ZombieInstance is { IsAlive: true } zombie)
            {
                target = new ActorTarget(zombie.Handle, zombie.ActorId, zombie.X, zombie.Y, zombie.Row, zombie.Health);
                return true;
            }
            target = default;
            return false;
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
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageKinds.Add(kind);
            DamageTicks.Add(Tick);
            if (Instances.TryGetValue(target.Handle, out var victim))
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt)
        {
            Events.Add(evt);
            if (evt.Type != ActorEventType.ChewEffect)
                return;
            ChewTicks.Add(Tick);
            // ActorSceneBridge.ReportActorEvent dispatches evt to Actor named by
            // evt.ActorHandle; ChewEffect stores the TARGET PLANT handle there.
            if (Instances.TryGetValue(evt.ActorHandle, out var target))
                target.RefreshEatenFlash(evt.A > 0 ? evt.A : 25, Tick);
        }
        public void PlayCue(string cue)
        {
            Cues.Add(cue);
            if (cue == "chomp") ChompTicks.Add(Tick);
        }
    }
}
