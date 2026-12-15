using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 B10: generic Walker eat cadence under chill. Original Zombie::UpdateEating
/// 0x52F4C0 chooses 4 ticks when mChilledCounter == 0 and 8 ticks when > 0; EatPlant
/// still subtracts 4 HP per bite. The 4 -> 8 ratio is data (walker parameter
/// chilledEatIntervalFactor = 2.0); no zombie-id or level-id branch is involved.
/// These tests drive the real WalkerComponent through ActorSimulation.Spawn/Step and
/// the real ActorSimulation.ApplyChill / DamageRequest -> ActorSimulation.ApplyDamage
/// pipeline with a durable Wall-nut target, and measure host tick gaps between bites.
/// </summary>
public class ChilledEatIntervalR41Tests
{
    private const uint Seed = 0x41u;

    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void All33ZombieWalkers_DeclareBaseFourTickEat_AndDataDrivenChilledFactorTwo()
    {
        var catalog = Catalog;
        Assert.Equal(33, catalog.Zombies.Count);
        foreach (var zombie in catalog.Zombies)
        {
            var walker = zombie.FindComponent("walker");
            Assert.NotNull(walker);
            Assert.Equal(4, walker!.GetInt("eatIntervalTicks", 0));
            Assert.Equal(4, walker.GetInt("eatDamage", 0));
            Assert.Equal(2.0f, walker.GetFloat("chilledEatIntervalFactor", 0f), 3);
        }
    }

    [Fact]
    public void RealWalker_Unchilled_BitesEvery4Ticks_For4DamageEach()
    {
        var catalog = Catalog;
        var (zombie, plant, host) = SpawnEatingPair(catalog);
        Step(host, plant, zombie, 160);

        var bites = host.EatenTicks;
        Assert.True(bites.Count >= 20, $"expected >=20 warm bites, got {bites.Count}: [{string.Join(",", bites)}]");
        var gaps = Gaps(bites);
        Assert.All(gaps, gap => Assert.Equal(4, gap));
        Assert.All(host.EatenAmounts, amount => Assert.Equal(4, amount));
        Assert.Equal(plant.MaxHealth - 4 * bites.Count, plant.Health);
        Assert.Equal(0, zombie.ChilledTicks);
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);
        Assert.True(plant.IsAlive && !plant.RemoveRequested);
    }

    [Fact]
    public void RealWalker_ApplyChillAfterBite_DoublesThePendingWaitAndEveryFollowingBiteTo8Ticks()
    {
        var catalog = Catalog;
        var (zombie, plant, host) = SpawnEatingPair(catalog);
        var warmBitesBeforeChill = 0;
        var chilled = false;
        var chillTick = -1;
        var firstChilledBite = -1;
        var speedAtChill = 0f;
        var walkRateAtChill = 0f;
        for (var tick = 1; tick <= 160; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (!chilled && host.EatenTicks.Count >= 3)
            {
                // Apply the real snow-pea chill right after a completed bite.
                Assert.Equal(0, zombie.ChilledTicks);
                Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
                Assert.Equal(1000, zombie.ChilledTicks);
                Assert.Equal(0.4f, zombie.ChillSpeedFactor, 3);
                Assert.Equal(4, zombie.AttackCooldown); // warm reset at this bite
                chilled = true;
                chillTick = tick;
                warmBitesBeforeChill = host.EatenTicks.Count;
                speedAtChill = zombie.Speed;
                walkRateAtChill = zombie.WalkRateFps;
            }
            else if (chilled && firstChilledBite < 0 && host.EatenTicks.Count > warmBitesBeforeChill)
            {
                firstChilledBite = host.EatenTicks[^1];
            }
        }

        Assert.True(chilled && firstChilledBite > 0);
        var bites = host.EatenTicks;
        // Warm prefix: every gap is the base 4-tick cadence.
        Assert.All(Gaps(bites.Take(warmBitesBeforeChill).ToList()), gap => Assert.Equal(4, gap));
        // The already-running warm countdown (4) is re-timed at half rate the tick chill
        // starts: the next bite lands exactly 8 ticks after the pre-chill bite.
        Assert.Equal(chillTick + 8, firstChilledBite);
        var chilledBites = bites.Skip(warmBitesBeforeChill).ToList();
        Assert.True(chilledBites.Count >= 10, $"expected >=10 chilled bites, got {chilledBites.Count}");
        Assert.All(Gaps(chilledBites), gap => Assert.Equal(8, gap));
        // Each chilled bite still deals 4 HP, not 8: only the frequency is halved.
        Assert.All(host.EatenAmounts, amount => Assert.Equal(4, amount));
        Assert.Equal(plant.MaxHealth - 4 * bites.Count, plant.Health);
        // Chilled bites cost roughly half the plant HP over the same 160-tick window:
        // 3 warm bites + N chilled bites instead of ~40 warm bites.
        Assert.True(bites.Count < 22, $"chilled damage should be near half of warm; bites={bites.Count}");
        // Chill only changes the eat countdown: stored speed/walk rate are untouched.
        Assert.Equal(speedAtChill, zombie.Speed);
        Assert.Equal(walkRateAtChill, zombie.WalkRateFps);
        Assert.True(zombie.ChilledTicks > 0);
    }

    [Fact]
    public void RealWalker_NaturalChillExpiry_Resumes4TickCadenceImmediately_AndReapplyWorksAgain()
    {
        var catalog = Catalog;
        var (zombie, plant, host) = SpawnEatingPair(catalog);
        var chilled = false;
        var chillTick = -1;
        var expiryTick = -1;
        var warmBitesBeforeChill = 0;
        for (var tick = 1; tick <= 1500; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (!chilled && host.EatenTicks.Count >= 3)
            {
                Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
                chilled = true;
                chillTick = tick;
                warmBitesBeforeChill = host.EatenTicks.Count;
            }
            else if (chilled && expiryTick < 0 && zombie.ChilledTicks == 0)
            {
                expiryTick = tick;
            }
            if (expiryTick > 0 && tick >= expiryTick + 24)
                break;
        }

        var bites = host.EatenTicks;
        Assert.True(chilled && expiryTick > 0, $"chill did not expire; ticks={host.Tick} chilledLeft={zombie.ChilledTicks}");
        Assert.Equal(chillTick + 1000, expiryTick);
        var warmPrefix = bites.Take(warmBitesBeforeChill).ToList();
        Assert.All(Gaps(warmPrefix), gap => Assert.Equal(4, gap));
        var chilledBitesBeforeExpiry = bites.Where(t => t > chillTick && t < expiryTick).ToList();
        Assert.True(chilledBitesBeforeExpiry.Count >= 100, $"expected ~125 chilled bites, got {chilledBitesBeforeExpiry.Count}");
        // Every full interval that starts and ends while chilled is 8 ticks.
        Assert.All(Gaps(chilledBitesBeforeExpiry), gap => Assert.Equal(8, gap));
        // With a 1000-tick chill (a multiple of 8) the expiry tick itself is a warm bite;
        // at minimum recovery must bite within one base interval and then keep 4-tick gaps.
        var firstAfterExpiry = bites.First(t => t >= expiryTick);
        Assert.InRange(firstAfterExpiry - expiryTick, 0, 4);
        var recovered = bites.Where(t => t >= expiryTick).ToList();
        Assert.True(recovered.Count >= 6, $"expected >=6 bites after recovery, got {recovered.Count}: [{string.Join(",", recovered)}]");
        Assert.All(Gaps(recovered), gap => Assert.Equal(4, gap));
        Assert.Equal(plant.MaxHealth - 4 * bites.Count, plant.Health);
        Assert.All(host.EatenAmounts, amount => Assert.Equal(4, amount));

        // Re-apply chill after recovery: 4 -> 8 again, and the plant still loses 4 HP per bite.
        var bitesAtRechill = bites.Count;
        Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
        var rechillTick = host.Tick;
        Step(host, plant, zombie, 32);
        var rechilledBites = host.EatenTicks.Skip(bitesAtRechill).ToList();
        Assert.True(rechilledBites.Count >= 3, $"expected >=3 bites after re-chill, got {rechilledBites.Count}");
        Assert.Equal(rechillTick + 8, rechilledBites[0]);
        Assert.All(Gaps(rechilledBites), gap => Assert.Equal(8, gap));
        Assert.Equal(plant.MaxHealth - 4 * host.EatenTicks.Count, plant.Health);
    }

    [Fact]
    public void RealWalker_RemovingChillImmediatelyAtChilledBite_RestoresTheNextBiteIn4Ticks()
    {
        var catalog = Catalog;
        var (zombie, plant, host) = SpawnEatingPair(catalog);
        var chilledAt = -1;
        var bitesAtChill = 0;
        for (var tick = 1; tick <= 100 && chilledAt < 0; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (host.EatenTicks.Count >= 2)
            {
                Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
                chilledAt = tick;
                bitesAtChill = host.EatenTicks.Count;
            }
        }
        Assert.True(chilledAt > 0);
        // Wait for the next (chilled) bite: the cooldown is reset to the 8-tick period.
        var guard = 0;
        while (host.EatenTicks.Count == bitesAtChill && guard++ < 40)
            StepOne(host, plant, zombie);
        Assert.Equal(bitesAtChill + 1, host.EatenTicks.Count);
        var chilledBite = host.EatenTicks[^1];
        Assert.Equal(chilledAt + 8, chilledBite);
        Assert.Equal(8, zombie.AttackCooldown);
        // Clear the chill right after that bite (equivalent to the counter reaching 0):
        // the pending 8-tick wait shrinks to the base 4-tick wait; the next bite is +4.
        zombie.ChilledTicks = 0;
        var clearedAt = host.Tick;
        Step(host, plant, zombie, 16);
        var after = host.EatenTicks.Skip(bitesAtChill + 1).ToList();
        Assert.True(after.Count >= 3);
        Assert.Equal(clearedAt + 4, after[0]);
        Assert.All(Gaps(after.Prepend(chilledBite).ToList()), gap => Assert.Equal(4, gap));
        Assert.Equal(plant.MaxHealth - 4 * host.EatenTicks.Count, plant.Health);
    }

    [Fact]
    public void ChilledEatFactor_IsReadFromData_AndInvalidValuesAreRejected()
    {
        var assembly = typeof(ActorCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(ActorCatalog.EmbeddedResource)!;
        using var reader = new StreamReader(stream);
        var root = JsonNode.Parse(reader.ReadToEnd())!.AsObject();
        var zombieNode = root["zombies"]!.AsArray().Single(z => (string?)z!["actorId"] == "Z_01")!.AsObject();
        var walkerNode = zombieNode["components"]!.AsArray().Single(c => (string?)c!["type"] == "walker")!.AsObject();
        walkerNode["params"]!["chilledEatIntervalFactor"] = 3.0;
        var catalog3 = ActorCatalog.FromJson(root.ToJsonString(), "<chilled factor 3.0 test>");
        var walker3 = catalog3.GetZombie(0).FindComponent("walker")!;
        Assert.Equal(3.0f, walker3.GetFloat("chilledEatIntervalFactor", 0f), 3);

        var (zombie, plant, host) = SpawnEatingPair(catalog3);
        var bitesAtChill = 0;
        var chilledAt = -1;
        for (var tick = 1; tick <= 100 && chilledAt < 0; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (host.EatenTicks.Count >= 2)
            {
                Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
                chilledAt = tick;
                bitesAtChill = host.EatenTicks.Count;
            }
        }
        Assert.True(chilledAt > 0);
        Step(host, plant, zombie, 60);
        var chilledBites = host.EatenTicks.Skip(bitesAtChill).ToList();
        Assert.True(chilledBites.Count >= 4, $"expected >=4 bites at factor 3, got {chilledBites.Count}");
        // Base 4 x data factor 3.0 = 12 ticks; damage per bite is still the data eatDamage 4.
        Assert.Equal(chilledAt + 12, chilledBites[0]);
        Assert.All(Gaps(chilledBites), gap => Assert.Equal(12, gap));
        Assert.All(host.EatenAmounts, amount => Assert.Equal(4, amount));
        Assert.Equal(plant.MaxHealth - 4 * host.EatenTicks.Count, plant.Health);

        // Invalid data is rejected by ActorCatalog validation (zero / negative factor).
        var invalid = JsonNode.Parse(root.ToJsonString())!.AsObject();
        var invalidWalker = invalid["zombies"]!.AsArray().Single(z => (string?)z!["actorId"] == "Z_01")!["components"]!
            .AsArray().Single(c => (string?)c!["type"] == "walker")!.AsObject();
        invalidWalker["params"]!["chilledEatIntervalFactor"] = 0.0;
        var ex = Assert.Throws<ActorDataException>(() => ActorCatalog.FromJson(invalid.ToJsonString(), "<invalid factor>"));
        Assert.Contains(ex.Errors, e => e.Contains("chilledEatIntervalFactor", StringComparison.Ordinal));
    }

    [Fact]
    public void WalkerWithoutFactorField_KeepsCompatibilityDefaultTwo()
    {
        var assembly = typeof(ActorCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(ActorCatalog.EmbeddedResource)!;
        using var reader = new StreamReader(stream);
        var root = JsonNode.Parse(reader.ReadToEnd())!.AsObject();
        var zombieNode = root["zombies"]!.AsArray().Single(z => (string?)z!["actorId"] == "Z_01")!.AsObject();
        var walkerNode = zombieNode["components"]!.AsArray().Single(c => (string?)c!["type"] == "walker")!.AsObject();
        Assert.True(walkerNode["params"]!.AsObject().Remove("chilledEatIntervalFactor"));
        var oldCatalog = ActorCatalog.FromJson(root.ToJsonString(), "<legacy walker without factor>");
        var (zombie, plant, host) = SpawnEatingPair(oldCatalog);
        var bitesBefore = 0;
        for (var tick = 1; tick <= 100; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            ActorSimulation.Step(zombie, host);
            if (host.EatenTicks.Count >= 2)
            {
                Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
                bitesBefore = host.EatenTicks.Count;
                break;
            }
        }
        Assert.True(bitesBefore >= 2);
        var chillTick = host.Tick;
        Step(host, plant, zombie, 40);
        var chilledBites = host.EatenTicks.Skip(bitesBefore).ToList();
        Assert.True(chilledBites.Count >= 3);
        Assert.Equal(chillTick + 8, chilledBites[0]);
        Assert.All(Gaps(chilledBites), gap => Assert.Equal(8, gap));
    }

    private static (ActorInstance Zombie, ActorInstance Plant, EatingHost Host) SpawnEatingPair(ActorCatalog catalog)
    {
        var host = new EatingHost(Seed);
        var plantDef = catalog.Plants.Single(p => p.Id == "P_04"); // WALL_NUT, 4000 HP durable target
        Assert.Equal(4000, plantDef.Health);
        var plant = ActorSimulation.Spawn(catalog, plantDef, 42, 200f, 280f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.GetZombie(0), 43, 230f, 280f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.AutoApplyDamage = true;
        return (zombie, plant, host);
    }

    private static void Step(EatingHost host, ActorInstance plant, ActorInstance zombie, int ticks)
    {
        for (var i = 0; i < ticks; i++)
            StepOne(host, plant, zombie);
    }

    private static void StepOne(EatingHost host, ActorInstance plant, ActorInstance zombie)
    {
        host.Tick++;
        ActorSimulation.Step(plant, host);
        ActorSimulation.Step(zombie, host);
    }

    private static List<int> Gaps(IReadOnlyList<int> ticks)
    {
        var gaps = new List<int>();
        for (var i = 1; i < ticks.Count; i++)
            gaps.Add(ticks[i] - ticks[i - 1]);
        return gaps;
    }

    private sealed class EatingHost : IActorHost
    {
        public EatingHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorInstance? PlantInstance { get; set; }
        public bool AutoApplyDamage { get; set; }
        public List<int> EatenTicks { get; } = new();
        public List<int> EatenAmounts { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();

        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }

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
            if (kind == DamageKind.Eaten)
            {
                EatenTicks.Add(Tick);
                EatenAmounts.Add(damage);
            }
            if (AutoApplyDamage && PlantInstance is { } plant && plant.Handle == target.Handle)
                ActorSimulation.ApplyDamage(plant, damage, kind, this);
        }

        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
