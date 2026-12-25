using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round115 W5-M3: HeadDropped during PLACING freezes ladder completion but anim_placeladder holds at its final frame.</summary>
public class W5M3R115Tests
{
    private sealed class Host : NullActorHost, IActorHost
    {
        private readonly HashSet<(int Column, int Row)> _ladders = new();
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public bool HasLadderAt(int column, int row) => _ladders.Contains((column, row));
        public bool AddLadderAt(int column, int row) { _ladders.Add((column, row)); return true; }
        public new bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            var found = PlantStackRules.FindPlantTarget(actor, ZombiePlantAttackType.Chew, Plants, this);
            if (found is null) return false;
            target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y, found.Row, found.Health,
                found.Definition, found.CanBeEaten, found.Sleeping);
            return true;
        }
    }

    private static int DrawsSince(Mt19937 before, Mt19937 live)
    {
        var clone = before;
        for (var n = 0; n <= 16; n++)
        {
            if (clone.StateHash() == live.StateHash()) return n;
            clone.NextUInt32();
        }
        return -1;
    }

    [Fact]
    public void PlacingMidHeadDropped_AnimClockContinuesToPlaceTicksHold_NoLadderAdded_PlacementFrozen_BleedOnly()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var cases = new (uint Seed, int Extra, int ExpectedRemaining)[]
        {
            (0xA1010001u, 5, 45),
            (0xA1010002u, 5, 45),
            (0xA1010003u, 20, 30),
        };
        foreach (var c in cases)
        {
            var host = new Host(c.Seed);
            var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x115001, 200f, host.GetRowY(0), 0, 2, true, host);
            host.Plants.Add(wall);
            var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x115002, 330f, host.GetRowY(0), 0, 0, true, host);
            host.Zombies.Add(z);
            z.GroanCounter = 1_000_000;
            var guard = 0;
            while (!z.LadderPlacing && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
            Assert.True(z.LadderPlacing, $"seed {c.Seed:X8}: reach placing");
            Assert.Equal(50, z.LadderPlacementTicks);
            Assert.Equal(1, z.LadderPlacingAnimTicks); // R114 transition-tick UpdateReanim
            for (var i = 0; i < c.Extra; i++) { host.Advance(); ActorSimulation.Step(z, host); }
            Assert.Equal(c.ExpectedRemaining, z.LadderPlacementTicks);
            Assert.Equal(1 + c.Extra, z.LadderPlacingAnimTicks);
            Assert.False(host.HasLadderAt(2, 0));
            var xHit = z.X;
            var shieldBefore = z.ShieldHealth;
            var animBefore = z.LadderPlacingAnimTicks;
            Assert.Equal(500, shieldBefore);
            _ = ActorSimulation.ApplyDamage(z, 400, DamageKind.Normal, host, DamageFlags.BypassShield); // body 500→100, HeadDropped, alive
            Assert.Equal(100, z.Health);
            Assert.True(z.HeadDropped);
            Assert.True(z.LadderPlacing);
            Assert.Equal(500, z.ShieldHealth); // bypassed shield, as lobbed projectiles do
            Assert.Equal(c.ExpectedRemaining, z.LadderPlacementTicks);
            Assert.Equal(animBefore, z.LadderPlacingAnimTicks);
            for (var i = 0; i < 80; i++)
            {
                var rngBefore = host.Rng.Clone();
                host.Advance(); ActorSimulation.Step(z, host);
                Assert.True(z.IsAlive);
                Assert.True(z.HeadDropped);
                Assert.Equal(1, DrawsSince(rngBefore, host.Rng)); // only headless bleed, no ladder placement RNG
                Assert.True(z.LadderPlacing);
                Assert.Equal(c.ExpectedRemaining, z.LadderPlacementTicks); // completion countdown frozen
                Assert.Equal(System.Math.Min(51, animBefore + i + 1), z.LadderPlacingAnimTicks); // R116: warm float32 loop is reached at the 51st UpdateReanim (was fixed 50)
                Assert.False(host.HasLadderAt(2, 0)); // never AddALadder
                Assert.False(z.LadderClimbActive);
                Assert.True(z.ComponentOwnsWalk); // still placing pose/state
                Assert.True(z.LadderCarrying); // review10: carrying flag stays true during placing/headless fake pose
                Assert.Equal(xHit, z.X, 4); // PLACING not Walking: no gait X
            }
            Assert.Equal(51, z.LadderPlacingAnimTicks); // R116 float32: warm loop reached at update51 (final hold mAnimTime=1)
            Assert.Equal(c.ExpectedRemaining, z.LadderPlacementTicks);
            Assert.True(z.LadderPlacing);
            Assert.False(host.HasLadderAt(2, 0));
            Assert.False(z.LadderClimbActive);
            Assert.True(z.Health > 0);
        }
    }
}
