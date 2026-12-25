using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round129 W5-M3: per-type death falling times; lethal while climbing descends;
/// attached LADDER shield is dropped with StartWalkAnim(0) two RNG rows BEFORE death rate/Rand100.</summary>
public class W5M3R129Tests
{
    private sealed class Host : NullActorHost
    {
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
    }

    private static ActorInstance SpawnZ22(Host host, long handle = 0x129001)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), handle, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        return z;
    }

    [Fact]
    public void FallingSoundTimes_Ladder062_And_PoleVaulter068()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        Assert.Equal(0.62f, catalog.Get("Z_22").Death!.FallingSoundTime);
        Assert.Equal(0.62f, catalog.Get("Z_22").Death!.FallingSoundTimeFor("anim_death"));
        Assert.Equal(0.68f, catalog.Get("Z_05").Death!.FallingSoundTime);
        Assert.Equal(0.68f, catalog.Get("Z_05").Death!.FallingSoundTimeFor("anim_death"));
    }

    [Fact]
    public void LadderClimbDeath_ConvertsToFalling_DescendsEveryDyingTick_AndStillRemoves()
    {
        var host = new Host(0x16012901u);
        var z = SpawnZ22(host);
        z.ShieldHealth = 0; z.ShieldType = 0; z.LadderCarrying = false;
        z.LadderClimbActive = true; z.ComponentOwnsWalk = true; z.LadderUseCol = 2;
        z.Altitude = 8f; z.Falling = false; z.Phase = ActorPhase.Walking;
        z.BeginDeath(host);
        Assert.True(z.DeathStarted);
        Assert.Equal("anim_death", z.DeathAnimation);
        Assert.True(z.Falling);
        Assert.False(z.LadderClimbActive);
        Assert.False(z.ComponentOwnsWalk);
        Assert.Equal(8f, z.Altitude);
        Assert.Equal(0, z.DeathTicks);
        var altSeen = new List<float>();
        var clipTicks = z.DeathAnimationTicks;
        var steps = 0;
        while (!z.RemoveRequested && steps++ < 1000)
        {
            host.Advance();
            ActorSimulation.StepDeath(z, host);
            if (steps <= 12) altSeen.Add(z.Altitude);
        }
        Assert.True(z.RemoveRequested);
        Assert.Equal(7f, altSeen[0]);
        Assert.Equal(1f, altSeen[6]);
        Assert.Equal(0f, altSeen[7]);
        Assert.Equal(0f, altSeen[8]);
        Assert.False(z.Falling);
        Assert.False(z.LadderClimbActive);
        Assert.False(z.ComponentOwnsWalk);
        Assert.Equal(clipTicks + 100, steps);
        Assert.Equal(steps, z.DeathTicks);
        Assert.Equal(1f, z.DeathAnimTime);
        Assert.Equal(0, z.CorpseFade);
    }

    [Fact]
    public void HeldShieldLethal_DropsLadderShieldWithTwoWalkDrawsBeforeDeathRateRand100()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var walk = catalog.Get("Z_22").Walk!;
        // Case 1: BypassShield lethal (Cabbage/Kernel path) leaves the full attached LADDER shield.
        // Case 2: HitsShieldAndBody lethal while shield still remains >0.
        var cases = new[] { (Flags: DamageFlags.BypassShield, Health: 500, Amount: 1_000_000), (Flags: DamageFlags.HitsShieldAndBody, Health: 100, Amount: 200) };
        foreach (var c in cases)
        {
            var host = new Host(0x16012920u + (uint)c.Health);
            var z = SpawnZ22(host, 0x129100 + c.Health);
            Assert.True(z.LadderCarrying); Assert.Equal(500, z.ShieldHealth); Assert.Equal(3, z.ShieldType);
            if (c.Health < 500)
            {
                // Pre-damage body only (BypassShield leaves the attached LADDER shield intact)
                // so the fatal HitsShieldAndBody hit can leave shield>0 while health hits 0.
                _ = ActorSimulation.ApplyDamage(z, 500 - c.Health, DamageKind.Normal, host,
                    DamageFlags.BypassShield | DamageFlags.DoesntCauseFlash);
                Assert.Equal(c.Health, z.Health);
                Assert.Equal(500, z.ShieldHealth); Assert.Equal(3, z.ShieldType); Assert.True(z.LadderCarrying);
                Assert.True(z.IsAlive);
            }
            var predicted = host.Rng.Clone();
            var expSpeed = 0.23f + (float)predicted.NextFloatRange(0.37f - 0.23f);
            var expPick = predicted.NextBelow(2);
            var expRate = 24f + (float)predicted.NextFloatRange(6f);
            var expHit = predicted.NextBelow(100);
            var expectedHash = predicted.StateHash();
            var preHash = host.Rng.StateHash();
            _ = ActorSimulation.ApplyDamage(z, c.Amount, DamageKind.Normal, host, c.Flags);
            Assert.True(z.DeathStarted);
            Assert.Equal(0, z.ShieldHealth); Assert.Equal(0, z.ShieldType); Assert.False(z.LadderCarrying);
            Assert.Equal(ActorPhase.Dying, z.Phase);
            Assert.Equal(expSpeed, z.Speed);
            var expectedAnim = (expPick == 0 || walk.ForceAlternative) && !string.IsNullOrWhiteSpace(walk.AlternativeAnimation) ? walk.AlternativeAnimation : walk.Animation;
            Assert.Equal(expectedAnim, z.WalkAnimation);
            Assert.Equal(0, z.WalkFrame); Assert.Equal(0f, z.WalkFrameCursor); Assert.Equal(0f, z.WalkDeltaX);
            Assert.Equal(expRate, z.DeathRateFps);
            Assert.Equal("anim_death", z.DeathAnimation);
            Assert.Equal((int)MathF.Ceiling(36f / expRate * 100f), z.DeathAnimationTicks);
            Assert.Equal(expectedHash, host.Rng.StateHash());
            Assert.NotEqual(preHash, host.Rng.StateHash()); // 4 rows: walk speed float, Rand2, death rate float, Rand100
        }
    }
}
