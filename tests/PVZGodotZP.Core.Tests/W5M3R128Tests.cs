using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round128 W5-M3: Z22 LADDER has the ordinary source death timeline:
/// anim_death 36f, RandRangeFloat(24,30) rate followed by unconditional Rand(100),
/// no anim_death2/water alternative, then normal hold/fade removal.</summary>
public class W5M3R128Tests
{
    private sealed class Host : NullActorHost
    {
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
    }

    private static ActorInstance SpawnZ22(Host host)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x128001, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        // Isolate the pure death rows in this legacy R128 test: R129's lethal-with-shield
        // path now drops an attached shield with StartWalkAnim(0) FIRST (two extra draws).
        z.ShieldHealth = 0; z.ShieldType = 0; z.LadderCarrying = false;
        return z;
    }

    [Fact]
    public void Z22DeathTimeline_UsesSourceRateThenUnconditionalRand100_AndAlwaysAnimDeath()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var def = catalog.Get("Z_22");
        Assert.NotNull(def.Death);
        var death = def.Death!;
        Assert.Equal("anim_death", death.Animation);
        Assert.Equal(36, death.AnimationFrames);
        Assert.Equal(string.Empty, death.AlternativeAnimation);
        Assert.Equal(string.Empty, death.WaterAnimation);
        Assert.Equal(24f, death.RateMin);
        Assert.Equal(30f, death.RateMax);
        Assert.Equal(100, death.HoldTicks);
        Assert.Equal(10, death.PoolHoldTicks);
        Assert.Equal(10, death.FadeAlphaTicks);
        Assert.Equal("zombie_falling", death.FallingSoundCue);
        Assert.Equal(0.62f, death.FallingSoundTime); // R129 source Zombie.cpp:9183-9185 LADDER-specific aFallTime
        Assert.Equal(0.68f, catalog.Get("Z_05")!.Death!.FallingSoundTime); // R129 source Zombie.cpp:9142-9144 POLEVAULTER
        var sawHighRoll = false; var sawLowRoll = false; var sawRateSpread = false;
        for (uint i = 0; i < 48; i++)
        {
            var host = new Host(0x16012800u + i);
            var z = SpawnZ22(host);
            var expected = host.Rng.Clone();
            var expectedRate = 24f + (float)expected.NextFloatRange(6f);
            var expectedHit = expected.NextBelow(100);
            var expectedAfter = expected.StateHash();
            var hashBefore = host.Rng.StateHash();
            z.BeginDeath(host);
            Assert.True(z.DeathStarted);
            Assert.Equal("anim_death", z.DeathAnimation);
            Assert.Equal(expectedRate, z.DeathRateFps);
            Assert.InRange(z.DeathRateFps, 24f, 30f);
            Assert.Equal((int)MathF.Ceiling(36f / expectedRate * 100f), z.DeathAnimationTicks);
            Assert.InRange(z.DeathAnimationTicks, 120, 150);
            Assert.Equal(0, z.DeathTicks);
            Assert.Equal(-1, z.CorpseFade);
            Assert.Equal(expectedAfter, host.Rng.StateHash());
            Assert.NotEqual(hashBefore, host.Rng.StateHash()); // rate + unconditional Rand100 both drawn
            Assert.Equal(expected.StateHash(), host.Rng.StateHash());
            sawHighRoll |= expectedHit > death.AlternativeThreshold;
            sawLowRoll |= expectedHit <= death.AlternativeThreshold;
            sawRateSpread |= MathF.Abs(z.DeathRateFps - 27f) > 0.1f;
        }
        Assert.True(sawHighRoll && sawLowRoll); // both Rand(100) outcomes still use anim_death (no alt track)
        Assert.True(sawRateSpread);
    }

    [Fact]
    public void Z22DeathTimeline_ClipTicksAndNormalHoldFadeRemovalDuration()
    {
        var host = new Host(0x160128ffu);
        var z = SpawnZ22(host);
        z.BeginDeath(host);
        var clipTicks = z.DeathAnimationTicks;
        Assert.InRange(clipTicks, 120, 150);
        Assert.Equal((int)MathF.Ceiling(36f / z.DeathRateFps * 100f), clipTicks);
        var total = 0;
        while (!z.RemoveRequested && total++ < 1000) z.AdvanceDeathTimeline();
        Assert.True(z.RemoveRequested);
        Assert.Equal(clipTicks + 100, total); // R129: clip completes at end of tick N, UpdateDeath sees loopCount on N+1 then fades100..0 -> removal N+100
        Assert.Equal(0, z.CorpseFade);
        Assert.Equal(1f, z.DeathAnimTime);
        Assert.True(total <= 250 && total >= 220); // 1.2..1.5s clip + 1.00s normal hold/fade (source update order)
    }
}
