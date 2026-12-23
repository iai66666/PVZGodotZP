using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round9 independent-review4 R4-01/R4-02/R4-03 regressions.</summary>
public class W4BurnDieNoLootBobsledR164Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class TestHost : NullActorHost, IActorHost
    {
        private int _nextHandle = 1000;
        public TestHost(uint seed = 0x164u) : base(seed) { }
        long IActorHost.SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot)
        {
            var catalog = Catalog;
            var a = ActorSimulation.Spawn(catalog, catalog.Get(actorId), _nextHandle++, x, GetRowY(row), row, 0, true, this,
                rollInitializeSpawnX: true, relatedLeaderHandle: leader.Handle, summonSlot: slot);
            a.X = x; a.Y = GetRowY(row);
            Zombies.Add(a);
            return a.Handle;
        }
        ActorInstance? IActorHost.FindActor(long handle)
        {
            foreach (var z in Zombies) if (z.Handle == handle && !z.RemoveRequested) return z;
            return null;
        }
    }

    private static ActorInstance Spawn(TestHost host, string id, float x, int row, long handle)
    {
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
        host.Zombies.Add(z);
        return z;
    }

    private static void Step(TestHost host, params ActorInstance[] actors)
    {
        host.Advance();
        foreach (var a in actors) ActorSimulation.Step(a, host);
    }

    [Fact]
    public void Burn_HeadDroppedZombie_Enters300TickBurnedPhase_NoAshCharredOrRateRng_ThenDieWithLoot()
    {
        var host = new TestHost(0x16401u);
        var z = Spawn(host, "Z_01", 500f, 0, 401);
        Assert.False(ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host));
        Assert.True(z.HeadDropped);
        Assert.True(z.IsAlive);
        Assert.Equal(70, z.Health);
        Assert.False(z.AshDeathStarted);
        // DropHead already called DropLoot at the 1/3 threshold (Zombie::UpdateDamageStates
        // 3925); the burned branch DropLoot is sticky/no-op and must not request a second drop.
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.HeadThreshold, host.LootRequests[0].Reason);
        host.Events.Clear();
        var rngBefore = host.Rng.StateHash();
        var ashFactorBefore = z.AshRateFactor;

        Assert.True(ActorSimulation.ApplyBurn(z, host));
        Assert.True(z.IsBurnedPhase);
        Assert.Equal(300, z.BurnedPhaseCounter);
        Assert.Equal(70, z.Health);
        Assert.False(z.IsAlive);
        Assert.False(z.RemoveRequested);
        Assert.False(z.AshDeathStarted);
        Assert.Equal(ashFactorBefore, z.AshRateFactor);
        Assert.Equal(rngBefore, host.Rng.StateHash()); // no RandRangeFloat(.9,1.1)
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.HeadThreshold, host.LootRequests[0].Reason);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Damaged);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Died);

        for (var i = 0; i < 299; i++)
        {
            Step(host, z);
            Assert.False(z.RemoveRequested);
            Assert.Equal(299 - i, z.BurnedPhaseCounter);
            Assert.Equal(70, z.Health);
            Assert.Equal(rngBefore, host.Rng.StateHash());
            Assert.Single(host.LootRequests);
            Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Died);
        }
        Step(host, z);
        Assert.True(z.RemoveRequested);
        Assert.False(z.IsAlive);
        Assert.Equal(0, z.BurnedPhaseCounter);
        Assert.Single(host.LootRequests); // DieWithLoot sticky, no second DropLoot
        Assert.Equal(ZombieLootReason.HeadThreshold, host.LootRequests[0].Reason);
        Assert.Equal(rngBefore, host.Rng.StateHash());
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
    }

    [Fact]
    public void Burn_Yeti_EntersSame300TickBurnedPhase_NoHeadNeeded_ThenDieWithLoot()
    {
        var host = new TestHost(0x16402u);
        var z = Spawn(host, "Z_20", 500f, 0, 402);
        Assert.False(z.HeadDropped);
        Assert.NotNull(z.Definition.Yeti);
        host.Events.Clear(); host.LootRequests.Clear();
        var rngBefore = host.Rng.StateHash();
        Assert.True(ActorSimulation.ApplyBurn(z, host));
        Assert.True(z.IsBurnedPhase);
        Assert.Equal(300, z.BurnedPhaseCounter);
        Assert.Equal(1350, z.Health);
        Assert.False(z.IsAlive);
        Assert.False(z.RemoveRequested);
        Assert.False(z.AshDeathStarted);
        Assert.Equal(rngBefore, host.Rng.StateHash());
        Assert.Single(host.LootRequests);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
        for (var i = 0; i < 299; i++)
        {
            Step(host, z);
            Assert.False(z.RemoveRequested);
            Assert.Equal(299 - i, z.BurnedPhaseCounter);
            Assert.Equal(rngBefore, host.Rng.StateHash());
        }
        Step(host, z);
        Assert.True(z.RemoveRequested);
        Assert.Equal(1, host.LootRequests.Count);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
    }

    [Fact]
    public void DieNoLoot_BoardEdge_MindControlledDigger_StopsDiggerSong_NoLootRequestOrRng()
    {
        var host = new TestHost(0x16403u);
        var z = Spawn(host, "Z_18", 849.9f, 0, 403);
        var digger = z.GetComponent<DiggerComponent>()!;
        Assert.True(digger.SongPlaying);
        Assert.True(ActorSimulation.StartMindControlled(z, host));
        z.GroanCounter = int.MaxValue;
        host.LootRequests.Clear(); host.StopCues.Clear();
        var rngBefore = host.Rng.StateHash();
        Assert.True(z.X + 0.17f > 850f);
        Step(host, z);
        Assert.True(z.RemoveRequested);
        Assert.False(z.IsAlive);
        Assert.False(digger.SongPlaying);
        Assert.Contains("foley_digger", host.StopCues);
        Assert.Empty(host.LootRequests);
        Assert.Equal(rngBefore, host.Rng.StateHash());
    }

    [Fact]
    public void DieNoLoot_BoardEdge_MindControlledJack_StopsJackSong_NoLootRequestOrRng()
    {
        var host = new TestHost(0x16404u);
        var z = Spawn(host, "Z_16", 500f, 0, 404);
        var jack = z.GetComponent<JackInTheBoxComponent>()!;
        Assert.Equal(JackInTheBoxComponent.StateRunning, z.State);
        Step(host, z); // PreTick starts the running song
        Assert.True(jack.SongPlaying);
        Assert.True(ActorSimulation.StartMindControlled(z, host));
        z.X = 849.9f; z.GroanCounter = int.MaxValue;
        host.LootRequests.Clear(); host.StopCues.Clear();
        var rngBefore = host.Rng.StateHash();
        // Jack uses anim_walk gait GroundX (some frames have zero displacement); step until
        // the mind-controlled walker crosses X>850 and CheckForBoardEdge calls DieNoLoot.
        var guard = 0;
        while (!z.RemoveRequested && guard++ < 50) Step(host, z);
        Assert.True(z.RemoveRequested, $"guard={guard} x={z.X} state={z.State} phase={z.Phase} mc={z.MindControlled} alive={z.IsAlive} speed={z.Speed} backwards={ZombieAttackRules.IsWalkingBackwards(z)}");
        Assert.False(z.IsAlive);
        Assert.False(jack.SongPlaying);
        Assert.Contains("jackinthebox", host.StopCues);
        Assert.Empty(host.LootRequests);
        Assert.Equal(rngBefore, host.Rng.StateHash());
    }

    private static (TestHost Host, ActorInstance Leader, ActorInstance[] Team) BobsledTeam(uint seed)
    {
        var host = new TestHost(seed);
        var leader = Spawn(host, "Z_14", 600f, 4, 410);
        host.Advance();
        ActorSimulation.Step(leader, host);
        var followers = host.Zombies.Where(z => z.Handle != leader.Handle && z.ActorId.Value == leader.ActorId.Value)
            .OrderBy(z => z.BobsledSlot).ToArray();
        Assert.Equal(3, followers.Length);
        var team = new[] { leader }.Concat(followers).ToArray();
        Assert.All(team, a => Assert.True(a.IsBobsledTeamWithSled));
        return (host, leader, team);
    }

    [Fact]
    public void Bobsled_MindControlled_MovesRightWhileSlidingAndCrashing()
    {
        var (host, leader, team) = BobsledTeam(0x16405u);
        foreach (var a in team)
        {
            Assert.True(ActorSimulation.StartMindControlled(a, host));
            Assert.True(ZombieAttackRules.IsWalkingBackwards(a));
        }
        var xBeforeSlide = team.Select(a => a.X).ToArray();
        Step(host, team);
        for (var i = 0; i < team.Length; i++)
        {
            Assert.Equal((int)BobsledPhase.Sliding, team[i].BobsledState);
            Assert.True(team[i].X > xBeforeSlide[i], "MC sliding sled must go right for member " + i);
        }
        leader.HelmetHealth = 0;
        var xBeforeCrash = team.Select(a => a.X).ToArray();
        Step(host, team);
        Assert.All(team, a => Assert.Equal((int)BobsledPhase.Crashing, a.BobsledState));
        for (var i = 0; i < team.Length; i++)
            Assert.True(team[i].X > xBeforeCrash[i], "MC crashing sled must go right for member " + i);
    }

    [Fact]
    public void DieNoLoot_BoardEdge_MindControlledBobsled_KillsWholeTeam_NoLootOrRng()
    {
        var (host, leader, team) = BobsledTeam(0x16406u);
        foreach (var a in team)
        {
            Assert.True(ActorSimulation.StartMindControlled(a, host));
            a.X = 849.9f;
            a.GroanCounter = int.MaxValue;
        }
        host.LootRequests.Clear(); host.Events.Clear(); host.StopCues.Clear();
        var rngBefore = host.Rng.StateHash();
        Step(host, leader);
        Assert.True(leader.RemoveRequested);
        Assert.All(team, a => Assert.True(a.RemoveRequested, "BobsledDie from DieNoLoot must remove the whole team"));
        Assert.All(team, a => Assert.False(a.IsAlive));
        Assert.Empty(host.LootRequests);
        Assert.Equal(rngBefore, host.Rng.StateHash());
        Assert.Equal(4, host.Events.Count(e => e.Type == ActorEventType.Died));
    }
}
