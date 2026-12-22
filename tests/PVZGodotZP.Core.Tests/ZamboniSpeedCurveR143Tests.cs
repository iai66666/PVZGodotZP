using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r143 audit: Zamboni has no ground shadow in the original HasShadow contract, and its
/// movement speed follows the original X curve (not a timer). It falls from .25 at X>=700 to
/// ~.1 at X<=400 and then stays; before this test only the first .25 tick was covered.</summary>
public class ZamboniSpeedCurveR143Tests
{
    private static ActorInstance Spawn(NullActorHost host, float x)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_13"), 77, x, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        return z;
    }

    private static void Step(NullActorHost host, ActorInstance z)
    {
        host.Advance();
        ActorSimulation.Step(z, host);
    }

    [Fact]
    public void Zamboni_HasNoGroundShadow_PerOriginalHasShadow()
    {
        // Zombie::HasShadow 9319-9322 explicitly returns false for ZOMBIE_ZAMBONI, and its
        // reanim has no shadow track. The port's data leavesShadow null for the same reason.
        var host = new NullActorHost(0x142u);
        var z = Spawn(host, 800f);
        Assert.Null(z.Definition.Shadow);
        Assert.False(z.ShowsGroundShadow);
    }

    [Fact]
    public void Zamboni_SpeedFollowsSourceXCurve_NotAConstant()
    {
        var host = new NullActorHost(0x143u);
        var z = Spawn(host, 800f);
        Step(host, z);
        Assert.Equal(0.25f, z.Speed, 4);
        z.X = 500f;
        Step(host, z);
        Assert.Equal(0.15f, z.Speed, 4);
        Assert.Equal(499.85f, z.X, 3);
        z.X = 420f;
        Step(host, z);
        Assert.Equal(0.11f, z.Speed, 4);
        z.X = 399f;
        Step(host, z);
        Assert.Equal(0.11f, z.Speed, 4);
    }

    [Fact]
    public void Zamboni_NaturalRun_SpeedFallsAfterXCrosses700()
    {
        var host = new NullActorHost(0x144u);
        var z = Spawn(host, 800f);
        Step(host, z);
        Assert.Equal(0.25f, z.Speed, 4);
        for (var i = 1; i < 1300 && z.IsAlive; i++) Step(host, z);
        Assert.InRange(z.X, 510f, 530f);
        Assert.InRange(z.Speed, 0.15f, 0.16f);
    }
}
