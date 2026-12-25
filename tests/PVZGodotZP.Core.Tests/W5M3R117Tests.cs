using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round117 W5-M3: butter/IceTrap freeze holds PLACING animation time/state; thaw resumes without losing source completion timing.</summary>
public class W5M3R117Tests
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

    [Fact]
    public void ButterFrozenMidPlacing_HoldsAnimTimeAndState_RemainingCountsDown_ThawResumes_AddALadderAtStep450()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(0xC1500001u);
        var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x117001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(wall);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x117002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        var guard = 0;
        while (!z.LadderPlacing && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.LadderPlacing);
        Assert.Equal(1, z.LadderPlacingAnimTicks);
        var frozenTime = z.LadderPlacingAnimTime; var frozenX = z.X;
        Assert.True(ActorSimulation.ApplyButter(z, host));
        Assert.Equal(400, z.ButteredCounter);
        Assert.True(z.Immobilized);
        for (var k = 1; k <= 399; k++)
        {
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.Equal(400 - k, z.ButteredCounter); // butter remaining counts down every tick
            Assert.Equal(frozenTime, z.LadderPlacingAnimTime); // source rate0: mAnimTime stays frozen
            Assert.Equal(1, z.LadderPlacingAnimTicks); // old UpdateReanim call count is diagnostic in frozen state
            Assert.Equal(50, z.LadderPlacementTicks);
            Assert.True(z.LadderPlacing);
            Assert.False(host.HasLadderAt(2, 0));
            Assert.Equal(frozenX, z.X, 4);
            Assert.Equal(500, z.Health);
        }
        host.Advance(); ActorSimulation.Step(z, host); // k=400: ButteredCounter top-decrements to0, normal UpdateActions/Reanim resumes
        Assert.Equal(0, z.ButteredCounter);
        Assert.False(z.Immobilized);
        Assert.Equal(2, z.LadderPlacingAnimTicks);
        Assert.True(z.LadderPlacingAnimTime > frozenTime);
        Assert.True(z.LadderPlacing);
        Assert.False(host.HasLadderAt(2, 0));
        var total = 400;
        while (!host.HasLadderAt(2, 0) && total < 600)
        { host.Advance(); ActorSimulation.Step(z, host); total++; }
        Assert.Equal(450, total); // 1 update before freeze + 50 normal updates after thaw (#51 loops, next tick Add)
        Assert.True(host.HasLadderAt(2, 0));
        Assert.True(z.LadderClimbActive);
        Assert.False(z.LadderPlacing);
    }
}
