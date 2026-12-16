using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60-layers: armed Potato Mine light reanim frame window (original Plant::UpdatePotato
/// 1181-1194 and Plant::DistanceToClosestZombie 4908-4930): mFrameCount starts at 10 and
/// every ARMED tick without a target becomes AnimateCurve(200,50,distance,10,3,LINEAR),
/// where distance = min over same-row EffectedByDamage(77) zombies of
/// max(0, -GetRectOverlap([mX,mX+55], [zX+36,zX+78])) (1000 when none).
/// </summary>
public class PotatoMineLightR60Tests
{
    private static readonly ActorCatalog Catalog = ActorCatalog.LoadEmbedded();

    [Theory]
    [InlineData(0f, 3)]
    [InlineData(50f, 3)]
    [InlineData(60f, 3)]
    [InlineData(61f, 4)]
    [InlineData(80f, 4)]
    [InlineData(100f, 5)]
    [InlineData(110f, 6)]
    [InlineData(125f, 7)]   // 6.5 → FloatRoundToInt 7 (round half away from zero)
    [InlineData(140f, 7)]
    [InlineData(200f, 10)]
    [InlineData(1000f, 10)]
    [InlineData(5000f, 10)]
    public void FrameCountCurve_MatchesAnimateCurve200To50_10To3(float distance, int expected)
    {
        Assert.Equal(expected, PotatoMineLightRules.FrameCountForDistance(distance));
    }

    [Fact]
    public void FrameCountCurve_IsMonotonicTenToThree_AndHasExactEndpoints()
    {
        Assert.Equal(10, PotatoMineLightRules.FrameCountForDistance(200f));
        Assert.Equal(3, PotatoMineLightRules.FrameCountForDistance(50f));
        var previous = 3;
        for (var d = 50f; d <= 200f; d += 1f)
        {
            var current = PotatoMineLightRules.FrameCountForDistance(d);
            Assert.InRange(current, 3, 10);
            Assert.True(current >= previous, $"d={d} current={current} previous={previous}");
            previous = current;
        }
    }

    private static ActorInstance Mine(float x = 200f)
    {
        var mine = new ActorInstance();
        mine.Initialize(Catalog.Get("P_05"), 1, x, 277f, 2, 2, true);
        return mine;
    }

    private static ActorInstance Zombie(string id, float x, int row = 2, long handle = 10)
    {
        var z = new ActorInstance();
        z.Initialize(Catalog.Get(id), handle, x, 240f, row, 0, true);
        return z;
    }

    [Fact]
    public void Distance_UsesPrimaryAttackRect055_AgainstZombieBodyRect3678_ClampedAtZero()
    {
        var mine = Mine(200f);
        // zX=121 → zombie rect [157,199]: overlap [200,255]∩[157,199] = -1 → distance 1.
        Assert.Equal(1f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, new[] { Zombie("Z_01", 121f) }), 3);
        // zX=100 → [136,178]: overlap = -22 → distance 22.
        Assert.Equal(22f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, new[] { Zombie("Z_01", 100f) }), 3);
        // zX=219 → zombie left 255 == attack right: overlap 0 → distance 0 (still target-eligible).
        Assert.Equal(0f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, new[] { Zombie("Z_01", 219f) }), 3);
        // zX=240 → zombie left 276, overlap 255-276=-21 → distance 21.
        Assert.Equal(21f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, new[] { Zombie("Z_01", 240f) }), 3);
        // No zombies → default 1000 → frameCount 10.
        Assert.Equal(1000f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, Array.Empty<ActorInstance>()), 3);
    }

    [Fact]
    public void Distance_PicksMinimumAcrossSameRowEligibleZombies_AndSkipsIneligibleOnes()
    {
        var mine = Mine(200f);
        var host = new NullActorHost(1234u);
        var near = Zombie("Z_01", 300f, 2, 11);          // [336,378] → distance 81
        var closer = Zombie("Z_02", 180f, 2, 12);        // [216,258] overlaps attack [200,255] → 0
        var otherRow = Zombie("Z_01", 200f, 1, 13);      // wrong row → ignored
        var charmed = Zombie("Z_01", 210f, 2, 14);
        Assert.True(ActorSimulation.StartMindControlled(charmed, host)); // flags 77: not ONLY_MINDCONTROLLED → excluded
        var vaulting = Zombie("Z_05", 220f, 2, 15);
        vaulting.Phase = ActorPhase.Vaulting;            // flags 77 lacks DAMAGES_OFF_GROUND → excluded
        var dying = Zombie("Z_01", 220f, 2, 16);
        dying.MarkDying();                               // flags 77 lacks DAMAGES_DYING → excluded
        var dead = Zombie("Z_01", 220f, 2, 17);
        dead.Phase = ActorPhase.Dead;
        var all = new[] { near, otherRow, charmed, vaulting, dying, dead, closer };
        Assert.Equal(0f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, all), 3);
        // Remove the overlapping zombie: the next eligible is 'near' at distance 81 (→4).
        var withoutCloser = new[] { near, otherRow, charmed, vaulting, dying, dead };
        Assert.Equal(81f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, withoutCloser), 3);
        Assert.Equal(4, PotatoMineLightRules.FrameCountForDistance(
            PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, withoutCloser)));
    }

    private static (NullActorHost Host, ActorInstance Mine) ArmedMine()
    {
        var host = new NullActorHost(41u);
        var mine = ActorSimulation.Spawn(Catalog, Catalog.Get("P_05"), 8801, 200f, 277f, 2, 2, true, host);
        for (var i = 0; i < 1606; i++)
        {
            host.Advance();
            ActorSimulation.Step(mine, host);
        }
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        return (host, mine);
    }

    [Fact]
    public void ArmedMine_StartsAtFrameCount10_ThenRefreshesEveryTickFromNearestZombieDistance()
    {
        var (host, mine) = ArmedMine();
        // The arming tick (1606) created the light with mFrameCount=10; the first ARMED
        // check is tick 1607 (matches PotatoMineR40Tests timing).
        Assert.Equal(10, mine.MineGlowFrameCount);

        var z = Zombie("Z_01", 319f, 2, 9001); // zLeft=355, attack right=255 → distance 100
        host.Zombies.Add(z);
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(5, mine.MineGlowFrameCount); // AnimateCurve(...,100,...) = 5.333 → 5

        z.X = 250f; // zLeft=286 → overlap 255-286=-31 → distance 31 → ≤50 → 3
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(3, mine.MineGlowFrameCount);

        z.X = 350f; // zLeft=386 → distance 131 → warped .46 → 10-3.22=6.78 → 7
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(7, mine.MineGlowFrameCount);

        z.X = 450f; // zLeft=486 → distance 231 ≥200 → 10
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(10, mine.MineGlowFrameCount);

        // A mind-controlled zombie no longer counts (EffectedByDamage(77) excludes it):
        // the other zombie is far → 10 stays 10, then remove it to prove exclusion.
        z.X = 250f;
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(3, mine.MineGlowFrameCount);
        Assert.True(ActorSimulation.StartMindControlled(z, host));
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(10, mine.MineGlowFrameCount);
    }

    [Fact]
    public void ArmedMine_IgnoresDifferentRowZombies_ForTheLightDistance()
    {
        var (host, mine) = ArmedMine();
        host.Zombies.Add(Zombie("Z_01", 250f, 1, 9101)); // row 1 while mine is row 2
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(10, mine.MineGlowFrameCount);
        host.Zombies[0].Row = 2;
        host.Advance();
        ActorSimulation.Step(mine, host);
        Assert.Equal(3, mine.MineGlowFrameCount);
    }

    [Fact]
    public void Distance_UsesDataDrivenGetZombieRect_Football50To107_AndIntegerTruncatedOrigins()
    {
        var mine = Mine(200f);
        // Z_08 (football) data melee rect: bodyLeft=50, bodyWidth=57 → [zX+50, zX+107].
        // At zX=240: [290,347] vs attack [200,255] → overlap -35 → distance 35 (not the default 21).
        Assert.Equal(35f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, new[] { Zombie("Z_08", 240f, 2, 88) }), 3);
        Assert.Equal(3, PotatoMineLightRules.FrameCountForDistance(35f));
        // Default Z_01 at the same x uses [276,318] → overlap -21 → distance 21.
        Assert.Equal(21f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, new[] { Zombie("Z_01", 240f, 2, 89) }), 3);
        // GetZombieRect offsets integer mX (truncate mPosX): 121.9 → 121 → [157,199] vs [200,255] → distance 1.
        Assert.Equal(1f, PotatoMineLightRules.DistanceToClosestZombie(mine, 0f, 55f, new[] { Zombie("Z_01", 121.9f, 2, 90) }), 3);
        // Plant mX likewise truncates: 200.9 → 200 (not 200.9).
        Assert.Equal(1f, PotatoMineLightRules.DistanceToClosestZombie(Mine(200.9f), 0f, 55f, new[] { Zombie("Z_01", 121.9f, 2, 91) }), 3);
    }
}
