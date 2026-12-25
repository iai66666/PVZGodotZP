using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round127 W5-M3: a partial LADDER shield hit must not enter DetachShield's
/// StartWalkAnim(0)/RNG/cursor reset; only actual shield depletion does.</summary>
public class W5M3R127Tests
{
    private sealed class Host : NullActorHost
    {
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
    }

    private static ActorInstance SpawnCarryingZ22(Host host)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x127001, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
        // Pre-beat carrying gait sample equivalent to Review24's nonzero moving cursor.
        z.WalkFrame = 2; z.WalkFrameCursor = 0.7720704f; z.WalkDeltaX = -0.49565834f;
        z.WalkHardCutPending = false; z.ClearWalkBlendPending = false; z.EatRestartPending = false;
        Assert.True(z.LadderCarrying); Assert.Equal(500, z.ShieldHealth); Assert.Equal(3, z.ShieldType);
        Assert.Equal("anim_ladderwalk", z.WalkAnimation);
        return z;
    }

    [Fact]
    public void PartialLadderShieldDamage_DoesNotDetachWalkOrConsumeRng()
    {
        foreach (var amount in new[] { 1, 20, 100, 200, 300, 480, 499 })
        {
            var host = new Host(0x16012700u + (uint)amount);
            var z = SpawnCarryingZ22(host);
            var speed = z.Speed; var frame = z.WalkFrame; var cursor = z.WalkFrameCursor; var delta = z.WalkDeltaX;
            var hash = host.Rng.StateHash();
            _ = ActorSimulation.ApplyDamage(z, amount, DamageKind.Normal, host);
            Assert.Equal(500 - amount, z.ShieldHealth);
            Assert.Equal(3, z.ShieldType);
            Assert.True(z.LadderCarrying);
            Assert.False(z.LadderClimbActive); Assert.False(z.LadderPlacing);
            Assert.Equal(speed, z.Speed);
            Assert.Equal("anim_ladderwalk", z.WalkAnimation);
            Assert.Equal(frame, z.WalkFrame);
            Assert.Equal(cursor, z.WalkFrameCursor);
            Assert.Equal(delta, z.WalkDeltaX);
            Assert.False(z.WalkHardCutPending);
            Assert.False(z.ClearWalkBlendPending);
            Assert.False(z.EatRestartPending);
            Assert.Equal(hash, host.Rng.StateHash());
        }
    }

    [Fact]
    public void FullLadderShield500_StillDetachesAndStartsOrdinaryWalk()
    {
        var host = new Host(0x160127ffu);
        var z = SpawnCarryingZ22(host);
        var speed = z.Speed; var hash = host.Rng.StateHash();
        _ = ActorSimulation.ApplyDamage(z, 500, DamageKind.Normal, host);
        Assert.Equal(0, z.ShieldHealth); Assert.Equal(0, z.ShieldType);
        Assert.False(z.LadderCarrying); Assert.False(z.LadderClimbActive);
        Assert.Equal(ActorPhase.Walking, z.Phase); Assert.False(z.EatRestartPending);
        Assert.StartsWith("anim_walk", z.WalkAnimation);
        Assert.Equal(0, z.WalkFrame); Assert.Equal(0f, z.WalkFrameCursor); Assert.Equal(0f, z.WalkDeltaX);
        Assert.True(z.WalkHardCutPending);
        Assert.NotEqual(speed, z.Speed);
        Assert.NotEqual(hash, host.Rng.StateHash());
    }
}
