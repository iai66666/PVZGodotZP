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
/// r52: Zombie::UpdateAnimSpeed 0x52F050 sets the eating mAnimRate to 36fps (20fps for
/// the special-type list). FUN_0052eff0 (0x52EFF0) then multiplies the playing track's
/// rate by [0x679300]=0.5 while chilled; Reanimation::Update advances normalized mAnimTime
/// by rate*0.01/frameCount per 100Hz tick. These tests drive the real WalkerComponent and
/// check the cursor step halves on chill and returns to warm on the thaw tick, while the
/// r41/r42 bite interval (8 chilled / 4 warm) remains unchanged. The 0.5 factor is a
/// walker data field; no actor-id or level-id branch is involved.
/// </summary>
public class ChilledEatAnimationR52Tests
{
    private const uint Seed = 0x52u;
    private const float Tolerance = 2e-5f;

    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void All33WalkerData_DeclareChilledEatAnimationRateHalf_AndKeepIntervalData()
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
            Assert.Equal(0.5f, walker.GetFloat("chilledEatAnimationRateFactor", 0f), 3);
            var component = new WalkerComponent(walker, zombie);
            Assert.Equal(1f, component.EatAnimationRateScale(false), 5);
            Assert.Equal(0.5f, component.EatAnimationRateScale(true), 5);
        }
    }

    [Theory]
    [InlineData(0, 36f, 40)] // Z_01 normal
    [InlineData(5, 36f, 24)] // Z_06 newspaper
    [InlineData(7, 36f, 36)] // Z_08 football
    [InlineData(11, 20f, 25)] // Z_12 snorkel: special UpdateAnimSpeed base rate 20fps
    public void SeekDrivenWalker_ChilledCursorStep_IsHalfForBothBaseRates(int zombieIndex, float baseRate, int frames)
    {
        var catalog = Catalog;
        var def = catalog.GetZombie(zombieIndex);
        Assert.Equal(baseRate, def.EatAnimationRateFps, 3);
        Assert.Equal(frames, def.Reanim?.EatFrameCount ?? -1);
        var (zombie, plant, host) = SpawnEatingPair(catalog, zombieIndex);
        var guard = 0;
        while (zombie.Phase != ActorPhase.Attacking && guard++ < 300)
            StepOne(host, plant, zombie);
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);

        var previous = zombie.EatAnimTime;
        StepOne(host, plant, zombie);
        var warm = WrapDelta(previous, zombie.EatAnimTime, 1f);
        Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
        previous = zombie.EatAnimTime;
        StepOne(host, plant, zombie);
        var chilled = WrapDelta(previous, zombie.EatAnimTime, 1f);

        var warmStep = baseRate * 0.01f / frames;
        Assert.InRange(warm, warmStep - Tolerance, warmStep + Tolerance);
        Assert.InRange(chilled, warmStep * 0.5f - Tolerance, warmStep * 0.5f + Tolerance);
        Assert.InRange(chilled / warm, 0.499f, 0.501f);
        Assert.Equal(999, zombie.ChilledTicks);
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);
    }

    [Fact]
    public void RealWalker_WarmChillNaturalThaw_HalvesThenRestoresEatCursor_AndKeeps8Then4BiteCadence()
    {
        var catalog = Catalog;
        var (zombie, plant, host) = SpawnEatingPair(catalog, 0);
        var warm = new List<float>();
        var chilled = new List<float>();
        var recovered = new List<float>();
        var chillApplied = false;
        var chillTick = -1;
        var expiryTick = -1;
        var bitesAtChill = -1;

        for (var tick = 1; tick <= 1600; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(plant, host);
            var wasAttacking = zombie.Phase == ActorPhase.Attacking && !zombie.HeadDropped;
            var previous = zombie.EatAnimTime;
            ActorSimulation.Step(zombie, host);
            if (wasAttacking && zombie.Phase == ActorPhase.Attacking && !zombie.HeadDropped)
            {
                var delta = WrapDelta(previous, zombie.EatAnimTime, 1f);
                if (!chillApplied) warm.Add(delta);
                else if (zombie.ChilledTicks > 0) chilled.Add(delta);
                else recovered.Add(delta);
            }

            if (!chillApplied && zombie.Phase == ActorPhase.Attacking && host.EatenTicks.Count >= 2)
            {
                Assert.Equal(0, zombie.ChilledTicks);
                Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
                chillApplied = true;
                chillTick = tick;
                bitesAtChill = host.EatenTicks.Count;
            }
            else if (chillApplied && expiryTick < 0 && zombie.ChilledTicks == 0)
            {
                expiryTick = tick;
            }
            if (expiryTick > 0 && tick >= expiryTick + 40)
                break;
        }

        Assert.True(chillApplied && chillTick > 0);
        Assert.Equal(chillTick + 1000, expiryTick);
        Assert.True(warm.Count >= 5, $"expected >=5 steady warm cursor steps before chill, got {warm.Count}");
        Assert.True(chilled.Count >= 990, $"expected >=990 chilled cursor steps, got {chilled.Count}");
        Assert.True(recovered.Count >= 30, $"expected >=30 recovered warm cursor steps, got {recovered.Count}");

        // Z_01 anim_eat has 36fps warm / 0.5 chilled and 40 frame intervals of normalized time.
        var warmStep = 36f * 0.01f / 40f;
        var chilledStep = 36f * 0.5f * 0.01f / 40f;
        Assert.All(warm, d => Assert.InRange(d, warmStep - Tolerance, warmStep + Tolerance));
        Assert.All(chilled, d => Assert.InRange(d, chilledStep - Tolerance, chilledStep + Tolerance));
        Assert.All(recovered, d => Assert.InRange(d, warmStep - Tolerance, warmStep + Tolerance));
        var ratio = chilled.Average() / warm.Average();
        Assert.True(MathF.Abs(ratio - 0.5f) < 0.001f, $"chilled/warm mean cursor ratio {ratio} != 0.5");
        // The very next 100Hz step after ApplyChill is already half; the thaw tick itself is warm.
        Assert.InRange(chilled[0] / warm[^1], 0.499f, 0.501f);
        Assert.InRange(recovered[0], warmStep - Tolerance, warmStep + Tolerance);

        // r41/r42 bite cadence stays intact: 8 ticks while chilled, 4 after thaw, 4 HP per bite.
        var bites = host.EatenTicks;
        var chilledBites = bites.Where(t => t > chillTick && t < expiryTick).ToList();
        Assert.True(chilledBites.Count >= 100, $"expected >=100 chilled bites, got {chilledBites.Count}");
        Assert.All(Gaps(chilledBites), gap => Assert.Equal(8, gap));
        var afterThaw = bites.Where(t => t >= expiryTick).ToList();
        Assert.True(afterThaw.Count >= 8, $"expected >=8 post-thaw bites, got {afterThaw.Count}");
        Assert.All(Gaps(afterThaw), gap => Assert.Equal(4, gap));
        Assert.All(host.EatenAmounts, amount => Assert.Equal(4, amount));
        Assert.Equal(plant.MaxHealth - 4 * bites.Count, plant.Health);
        Assert.True(plant.IsAlive && zombie.IsAlive);
        Assert.True(bitesAtChill >= 2);
    }

    [Fact]
    public void ChilledEatAnimationRateFactor_IsReadFromWalkerData()
    {
        var root = LoadEmbeddedRoot();
        FindWalker(root, "Z_01")["params"]!["chilledEatAnimationRateFactor"] = 0.25;
        var catalog = ActorCatalog.FromJson(root.ToJsonString(), "<chilled animation factor 0.25>");
        var (warm, chilled) = MeasureFirstSteadyWarmThenChilledStep(catalog);
        var warmStep = 36f * 0.01f / 40f;
        Assert.InRange(warm, warmStep - Tolerance, warmStep + Tolerance);
        Assert.InRange(chilled, warmStep * 0.25f - Tolerance, warmStep * 0.25f + Tolerance);
        Assert.InRange(chilled / warm, 0.249f, 0.251f);
    }

    [Fact]
    public void WalkerWithoutAnimationFactorField_DefaultsToHalf()
    {
        var root = LoadEmbeddedRoot();
        Assert.True(FindWalker(root, "Z_01")["params"]!.AsObject().Remove("chilledEatAnimationRateFactor"));
        var oldCatalog = ActorCatalog.FromJson(root.ToJsonString(), "<legacy walker without animation factor>");
        var walker = oldCatalog.GetZombie(0).FindComponent("walker")!;
        Assert.Equal(0.5f, walker.GetFloat("chilledEatAnimationRateFactor", 0.5f), 3);
        var (warm, chilled) = MeasureFirstSteadyWarmThenChilledStep(oldCatalog);
        Assert.InRange(chilled / warm, 0.499f, 0.501f);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    public void InvalidChilledEatAnimationRateFactor_IsRejected(double value)
    {
        var root = LoadEmbeddedRoot();
        FindWalker(root, "Z_01")["params"]!["chilledEatAnimationRateFactor"] = value;
        var ex = Assert.Throws<ActorDataException>(() => ActorCatalog.FromJson(root.ToJsonString(), "<invalid animation factor>"));
        Assert.Contains(ex.Errors, e => e.Contains("chilledEatAnimationRateFactor", StringComparison.Ordinal));
    }

    private static (float Warm, float Chilled) MeasureFirstSteadyWarmThenChilledStep(ActorCatalog catalog)
    {
        var (zombie, plant, host) = SpawnEatingPair(catalog, 0);
        var guard = 0;
        while (zombie.Phase != ActorPhase.Attacking && guard++ < 300)
            StepOne(host, plant, zombie);
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);
        var previous = zombie.EatAnimTime;
        StepOne(host, plant, zombie);
        var warm = WrapDelta(previous, zombie.EatAnimTime, 1f);
        Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
        previous = zombie.EatAnimTime;
        StepOne(host, plant, zombie);
        var chilled = WrapDelta(previous, zombie.EatAnimTime, 1f);
        Assert.Equal(999, zombie.ChilledTicks);
        return (warm, chilled);
    }

    private static JsonObject LoadEmbeddedRoot()
    {
        var assembly = typeof(ActorCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(ActorCatalog.EmbeddedResource)!;
        using var reader = new StreamReader(stream);
        return JsonNode.Parse(reader.ReadToEnd())!.AsObject();
    }

    private static JsonObject FindWalker(JsonObject root, string actorId) =>
        root["zombies"]!.AsArray().Single(z => (string?)z!["actorId"] == actorId)!["components"]!
            .AsArray().Single(c => (string?)c!["type"] == "walker")!.AsObject();

    private static (ActorInstance Zombie, ActorInstance Plant, EatingHost Host) SpawnEatingPair(
        ActorCatalog catalog, int zombieIndex)
    {
        var host = new EatingHost(Seed);
        var plantDef = catalog.Plants.Single(p => p.Id == "P_04"); // WALL_NUT, 4000 HP durable target
        Assert.Equal(4000, plantDef.Health);
        var plant = ActorSimulation.Spawn(catalog, plantDef, 42, 200f, 280f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.GetZombie(zombieIndex), 43, 230f, 280f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.AutoApplyDamage = true;
        return (zombie, plant, host);
    }

    private static void StepOne(EatingHost host, ActorInstance plant, ActorInstance zombie)
    {
        host.Tick++;
        ActorSimulation.Step(plant, host);
        ActorSimulation.Step(zombie, host);
    }

    private static float WrapDelta(float previous, float current, float period)
    {
        var delta = current - previous;
        if (delta < 0f) delta += period;
        return delta;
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
