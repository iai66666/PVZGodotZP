using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round9 independent-review4 R4-01/R4-02/R4-03 regressions.</summary>
public class W4BurnDieNoLootBobsledR164Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class TestHost : NullActorHost, IActorHost
    {
        private int _nextHandle = 1000;
        public List<(long Handle, string Reanim)> AttachmentDies { get; } = new();
        public void AttachmentReanimTypeDie(long actorHandle, string reanimName) => AttachmentDies.Add((actorHandle, reanimName));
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

    [Fact]
    public void R5_01_BurningBalloon_IsBurnedPhase_ImmuneToDamageAndReburn_ThenDieAt300()
    {
        var host = new TestHost(0x16501u);
        var z = Spawn(host, "Z_17", 600f, 0, 501);
        Assert.True(z.Flying);
        host.LootRequests.Clear(); host.Events.Clear();
        var rng0 = host.Rng.StateHash();
        var age0 = z.AgeTicks;
        Assert.True(ActorSimulation.ApplyBurn(z, host));
        Assert.True(z.IsBurnedPhase);
        Assert.Equal(300, z.BurnedPhaseCounter);
        Assert.Equal(BalloonComponent.StateBurned, z.State);
        Assert.Equal(300, z.StateTimer);
        Assert.False(z.IsAlive);
        Assert.False(z.Flying);
        Assert.False(z.RemoveRequested);
        Assert.False(z.AshDeathStarted);
        Assert.Equal(270, z.Health);
        Assert.Equal(rng0, host.Rng.StateHash());
        Assert.Single(host.LootRequests);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);

        // Source TakeDamage 7979 returns immediately for PHASE_ZOMBIE_BURNED; no hp loss/event.
        var eventsBefore = host.Events.Count;
        host.Advance();
        Assert.False(ActorSimulation.ApplyDamage(z, 10, DamageKind.Normal, host));
        Assert.Equal(270, z.Health);
        Assert.Equal(eventsBefore, host.Events.Count);
        Step(host, z);
        Assert.Equal(300 - 1, z.BurnedPhaseCounter);
        Assert.Equal(age0 + 1, z.AgeTicks); // Zombie::Update 4315 age increments in BURNED
        Assert.False(z.IsAlive);

        // Second ApplyBurn 8670 returns at once: no charred AshDeath, no rate RNG, same loot.
        var rng1 = host.Rng.StateHash();
        Assert.False(ActorSimulation.ApplyBurn(z, host));
        Assert.False(z.AshDeathStarted);
        Assert.False(z.RemoveRequested);
        Assert.Equal(270, z.Health);
        Assert.Equal(rng1, host.Rng.StateHash());
        Assert.Equal(eventsBefore, host.Events.Count);
        Assert.Single(host.LootRequests);

        for (var i = 0; i < 298; i++)
        {
            Step(host, z);
            Assert.False(z.RemoveRequested);
            Assert.Equal(298 - i, z.BurnedPhaseCounter);
            Assert.Equal(298 - i, z.StateTimer);
            Assert.Equal(rng0, host.Rng.StateHash());
        }
        Step(host, z);
        Assert.True(z.RemoveRequested);
        Assert.Equal(0, z.BurnedPhaseCounter);
        Assert.Equal(age0 + 300, z.AgeTicks);
        Assert.Single(host.LootRequests);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
    }

    [Fact]
    public void R5_02_Burn_Dying_ImmediateDieWithLoot_NoCharredOrRateRng_AndNormalDamageStillRejectsDying()
    {
        var host = new TestHost(0x16502u);
        var z = Spawn(host, "Z_01", 500f, 0, 502);
        Assert.True(ActorSimulation.ApplyDamage(z, 10000, DamageKind.Normal, host));
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.True(z.DeathStarted);
        Assert.False(z.IsAlive);
        Assert.False(z.RemoveRequested);
        host.Events.Clear();
        var lootBefore = host.LootRequests.Count;
        var rngBefore = host.Rng.StateHash();
        // Normal TakeDamage 7979 rejects IsDeadOrDying: no hp/phase/event changes.
        Assert.False(ActorSimulation.ApplyDamage(z, 10, DamageKind.Normal, host));
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.False(z.RemoveRequested);
        Assert.Empty(host.Events);
        Assert.Equal(rngBefore, host.Rng.StateHash());
        // ApplyBurn 8694-8711: PHASE_ZOMBIE_DYING -> DieWithLoot immediately (not charred, no rate RNG).
        Assert.True(ActorSimulation.ApplyBurn(z, host));
        Assert.True(z.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, z.Phase);
        Assert.True(z.ImmediateBodyRemoval);
        Assert.False(z.IsBurnedPhase);
        Assert.False(z.AshDeathStarted);
        Assert.Equal(0, z.Health);
        Assert.Equal(rngBefore, host.Rng.StateHash());
        Assert.Equal(lootBefore, host.LootRequests.Count); // sticky: death already called DropLoot
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
        Assert.False(ActorSimulation.ApplyBurn(z, host)); // mDead/RemoveRequested rejected
    }

    [Fact]
    public void R5_02_AreaTargetGate_AllowsDyingAndBurnedOnlyWithDyingRangeBit_DeadAlwaysExcluded()
    {
        Assert.True(CombatEligibility.CanReceiveAreaDamage(true, false, ActorPhase.Dying, DamageRangeFlags.All));
        Assert.True(CombatEligibility.CanReceiveAreaDamage(true, false, ActorPhase.Walking, DamageRangeFlags.All));
        Assert.False(CombatEligibility.CanReceiveAreaDamage(true, false, ActorPhase.Dying, DamageRangeFlags.Ground));
        Assert.False(CombatEligibility.CanReceiveAreaDamage(true, false, ActorPhase.Walking, DamageRangeFlags.Ground));
        Assert.False(CombatEligibility.CanReceiveAreaDamage(true, true, ActorPhase.Dead, DamageRangeFlags.All));
        Assert.False(CombatEligibility.CanReceiveAreaDamage(false, true, ActorPhase.Walking, DamageRangeFlags.All));
        Assert.True(CombatEligibility.CanReceiveAreaDamage(true, true, ActorPhase.Walking, DamageRangeFlags.Ground));
        // CombatEligibility.EffectedByDamage itself permits Dying with All (flags 127), exactly as review harness C.
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Dying, false, DamageRangeFlags.All));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.All));
    }

    [Fact]
    public void R5_03_ApplyBurn_ClearsIceTrapCounter_ButRemoveColdEffectsClearsBoth_AndAgeStillAdvances()
    {
        var host = new TestHost(0x16503u);
        var z = Spawn(host, "Z_01", 500f, 0, 503);
        Assert.False(ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host));
        Assert.True(z.HeadDropped); // generic burned branch (!mHasHead), not charred
        z.ChilledTicks = 200;
        z.IceTrapTicks = 100;
        var age0 = z.AgeTicks;
        Assert.True(ActorSimulation.ApplyBurn(z, host));
        Assert.True(z.IsBurnedPhase);
        Assert.Equal(0, z.IceTrapTicks);      // ApplyBurn 8685-8688 RemoveIceTrap
        Assert.Equal(200, z.ChilledTicks);    // ApplyBurn alone leaves mChilledCounter
        Step(host, z);
        Assert.Equal(age0 + 1, z.AgeTicks);
        Assert.Equal(299, z.BurnedPhaseCounter);
        // BurnRow 4237 calls RemoveColdEffects first: clears ice trap AND chill countdown.
        z.ChilledTicks = 200;
        z.IceTrapTicks = 100;
        z.RemoveColdEffects();
        Assert.Equal(0, z.IceTrapTicks);
        Assert.Equal(0, z.ChilledTicks);
    }

    [Fact]
    public void R5_03_HeadDroppedDancer_GenericBurn_FreezesStateTimer_WhileAgeStillAdvances()
    {
        var host = new TestHost(0x16504u);
        var z = Spawn(host, "Z_09", 500f, 0, 504);
        var state0 = z.State;
        var timer0 = z.StateTimer;
        var age0 = z.AgeTicks;
        Assert.False(ActorSimulation.ApplyDamage(z, z.Health - 70, DamageKind.Normal, host));
        Assert.Equal(70, z.Health);
        Assert.True(z.HeadDropped);
        Assert.True(z.IsAlive);
        Assert.True(ActorSimulation.ApplyBurn(z, host));
        Assert.True(z.IsBurnedPhase);
        Assert.False(z.IsAlive);
        Assert.Equal(state0, z.State);
        Assert.Equal(timer0, z.StateTimer); // Dancer component tick does not run in BURNED
        for (var i = 0; i < 10; i++) Step(host, z);
        Assert.Equal(age0 + 10, z.AgeTicks);
        Assert.Equal(state0, z.State);
        Assert.Equal(timer0, z.StateTimer);
        Assert.Equal(290, z.BurnedPhaseCounter);
        Assert.False(z.RemoveRequested);
    }

    [Fact]
    public void R6_01_MowDownPuffPredicate_CoversAliveSpecialTypesAndPhases()
    {
        static bool Puff(bool alive = true, bool puffType = false, bool grave = false, bool inPool = false,
            bool flying = false, bool sled = false, ActorPhase phase = ActorPhase.Walking) =>
            CombatEligibility.IsMowDownPuff(alive, puffType, grave, inPool, flying, sled, phase);
        Assert.False(Puff());
        Assert.True(Puff(puffType: true));
        foreach (var phase in new[] { ActorPhase.Vaulting, ActorPhase.EnteringPool, ActorPhase.BalloonPopping, ActorPhase.Dying })
            Assert.True(Puff(phase: phase), "phase " + phase);
        Assert.True(Puff(grave: true));
        Assert.True(Puff(inPool: true));
        Assert.True(Puff(flying: true));
        Assert.True(Puff(sled: true));
        Assert.True(Puff(alive: false));
        // Catalog data types map to the source type list.
        var host = new TestHost(0x16601u);
        Assert.True(Spawn(host, "Z_18", 500, 0, 601).IsMowDownPuffType); // Digger
        Assert.True(Spawn(host, "Z_20", 500, 0, 602).IsMowDownPuffType); // Yeti
        Assert.True(Spawn(host, "Z_15", 500, 0, 603).IsMowDownPuffType); // Dolphin Rider
        Assert.False(Spawn(host, "Z_01", 500, 0, 604).IsMowDownPuffType);
    }

    [Fact]
    public void R6_02_MowerRangeGate_ExcludesMindControlled_AndTangleKelpIsMarked()
    {
        Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Walking, true, DamageRangeFlags.All));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.All));
        var host = new TestHost(0x16602u);
        var z = Spawn(host, "Z_01", 500, 0, 605);
        Assert.False(z.IsTangleKelpTarget);
        z.TangleKelpGrabberHandle = 777;
        Assert.True(z.IsTangleKelpTarget);
        z.TangleKelpGrabberHandle = 0;
        z.TangleKelpDraggedUnder = true;
        Assert.True(z.IsTangleKelpTarget);
    }

    [Fact]
    public void R6_D1_MowDownPuffDrops_LethalHeadDroppedAddsArmDropBeforeDieWithLoot()
    {
        var host = new TestHost(0x16603u);
        var z = Spawn(host, "Z_01", 500, 0, 606);
        Assert.True(ActorSimulation.ApplyDamage(z, 10000, DamageKind.Normal, host));
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.True(z.HeadDropped);
        Assert.False(z.ArmDropped);
        host.Events.Clear(); host.StopCues.Clear();
        Assert.True(ActorSimulation.ApplyMowDownPuffDropParts(z, host));
        Assert.True(z.ArmDropped);
        Assert.True(z.ArmDropParticleRequested);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.HeadDropped); // already lost
        Assert.True(ActorSimulation.DieWithLoot(z, host));
        Assert.True(z.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, z.Phase);
    }

    [Fact]
    public void R6_D1_MowDownPuffDrops_AliveHelmetAndShieldClearWithArmGuard()
    {
        var host = new TestHost(0x16604u);
        var cone = Spawn(host, "Z_02", 500, 0, 607);
        Assert.True(cone.HelmetHealth > 0 && cone.HelmetType != 0);
        host.Events.Clear();
        Assert.True(ActorSimulation.ApplyMowDownPuffDropParts(cone, host));
        Assert.True(cone.HeadDropped);
        Assert.True(cone.ArmDropped);
        Assert.True(cone.HeadDropParticleRequested);
        Assert.True(cone.ArmDropParticleRequested);
        Assert.Equal(0, cone.HelmetHealth);
        Assert.Equal(0, cone.HelmetType);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ArmDropped);

        var door = Spawn(host, "Z_07", 500, 1, 608);
        Assert.True(door.ShieldHealth > 0 && door.ShieldType != 0);
        host.Events.Clear();
        Assert.True(ActorSimulation.ApplyMowDownPuffDropParts(door, host));
        Assert.True(door.HeadDropped);
        // Source DropArm runs BEFORE DropShield and DOOR shield blocks it; shield then drops.
        Assert.False(door.ArmDropped);
        Assert.Equal(0, door.ShieldHealth);
        Assert.Equal(0, door.ShieldType);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.True(ParticleCatalog.TryGet("mower_cloud", out _));
    }

    [Fact]
    public void R7_V1_OneShotFramePosition_UsesSourcePlayOnceMapping()
    {
        static void Near(float expected, float actual) => Assert.True(MathF.Abs(expected - actual) < 0.0001f, $"expected {expected} got {actual}");
        Assert.Equal(75, OneShotReanimRules.TotalUpdates(9, 12f));
        Near(0.10666667f, OneShotReanimRules.FramePosition(1, 9, 12f, false));
        Near(0.32f, OneShotReanimRules.FramePosition(3, 9, 12f, false));
        Near(1.06666667f, OneShotReanimRules.FramePosition(10, 9, 12f, false));
        Near(2.13333333f, OneShotReanimRules.FramePosition(20, 9, 12f, false));
        Near(3.94666667f, OneShotReanimRules.FramePosition(37, 9, 12f, false));
        Near(5.33333333f, OneShotReanimRules.FramePosition(50, 9, 12f, false));
        Near(6.4f, OneShotReanimRules.FramePosition(60, 9, 12f, false));
        Near(7.46666667f, OneShotReanimRules.FramePosition(70, 9, 12f, false));
        Near(7.89333333f, OneShotReanimRules.FramePosition(74, 9, 12f, false));
        Near(8f, OneShotReanimRules.FramePosition(75, 9, 12f, false));
        Near(0.6912f, OneShotReanimRules.FramePosition(3, 25, 24f, false));
        Assert.Equal(105, OneShotReanimRules.TotalUpdates(25, 24f));
        Near(1.344f, OneShotReanimRules.FramePosition(12, 15, 12f, false));
        Assert.Equal(125, OneShotReanimRules.TotalUpdates(15, 12f));
        // LOOP wraps mAnimTime at 1 and maps span N-1.
        Near(0f, OneShotReanimRules.FramePosition(75, 9, 12f, true));
        Near(0.10666667f, OneShotReanimRules.FramePosition(76, 9, 12f, true));
    }

    [Fact]
    public void R7_01_MowerReadyAndBalloonOverlapRules()
    {
        Assert.True(CombatEligibility.MowerReadyCanTrigger(false, false));
        Assert.False(CombatEligibility.MowerReadyCanTrigger(true, false));
        Assert.False(CombatEligibility.MowerReadyCanTrigger(false, true));
        Assert.False(CombatEligibility.MowerReadyCanTrigger(true, true));
        Assert.Equal(20f, CombatEligibility.MowerOverlapThreshold(true));
        Assert.Equal(0f, CombatEligibility.MowerOverlapThreshold(false));
    }

    [Fact]
    public void R8_V2_NewspaperMowDownPuff_DropShieldKeepsRipOnly_NoVisibleSurprise()
    {
        var host = new TestHost(0x16701u);
        var z = Spawn(host, "Z_06", 500, 0, 701);
        Assert.True(z.ShieldHealth > 0);
        Assert.False(ActorSimulation.ApplyDamage(z, z.Health - 70, DamageKind.Normal, host, DamageFlags.BypassShield));
        Assert.True(z.HeadDropped);
        Assert.True(z.IsAlive);
        Assert.True(z.ShieldHealth > 0);
        var shieldType = z.ShieldType;
        Assert.True(ActorSimulation.ApplyBurn(z, host));
        Assert.True(z.IsBurnedPhase);
        host.Cues.Clear(); host.Events.Clear();
        Assert.True(ActorSimulation.ApplyMowDownPuffDropParts(z, host));
        Assert.Equal(0, z.ShieldHealth);
        Assert.Equal(0, z.ShieldType);
        Assert.True(shieldType == ArmorFoley.ShieldNewspaper);
        Assert.Contains(ArmorFoley.NewspaperRipCue, host.Cues);
        // R8-V2: source calls DieWithLoot in the same tick, AttachmentDie/ReanimationDie kills the
        // surprise before any draw. MowDown must keep the rip cue but emit NO visible surprise.
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.OneShotReanim);
        Assert.True(z.IsBurnedPhase);
    }

    [Fact]
    public void R8_M01_M02_NormalNewspaperShieldBreak_EmitsRawMposSurprise()
    {
        var host = new TestHost(0x16801u);
        var z = Spawn(host, "Z_06", 500, 0, 801);
        Assert.True(z.ShieldHealth > 0);
        Assert.NotEqual(0f, z.Definition.VisualRootOffsetX);
        var expX = z.X - 11f; var expY = z.Y;
        host.Cues.Clear(); host.Events.Clear();
        Assert.False(ActorSimulation.ApplyDamage(z, z.ShieldHealth, DamageKind.Normal, host));
        Assert.Equal(0, z.ShieldHealth);
        Assert.True(z.IsAlive);
        Assert.Contains(ArmorFoley.NewspaperRipCue, host.Cues);
        var ev = host.Events.Single(e => e.Type == ActorEventType.OneShotReanim);
        Assert.Equal("Zombie_surprise||12|0", ev.Text);
        Assert.True(ev.Attached);
        Assert.Equal(expX, ev.X, 3);
        Assert.Equal(expY, ev.Y, 3);
        Assert.NotEqual(z.X + z.Definition.VisualRootOffsetX - 11f, ev.X, 3);
    }

    [Fact]
    public void R8_M01_M02_NewspaperDeathDropShield_EmitsRawMposSurprise()
    {
        var host = new TestHost(0x16802u);
        var z = Spawn(host, "Z_06", 500, 1, 802);
        Assert.True(z.ShieldHealth > 0);
        var expX = z.X - 11f; var expY = z.Y;
        host.Cues.Clear(); host.Events.Clear();
        Assert.True(ActorSimulation.ApplyDamage(z, 10000, DamageKind.Normal, host, DamageFlags.BypassShield));
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.Equal(0, z.ShieldHealth);
        Assert.Contains(ArmorFoley.NewspaperRipCue, host.Cues);
        var ev = host.Events.Single(e => e.Type == ActorEventType.OneShotReanim);
        Assert.True(ev.Attached);
        Assert.Equal(expX, ev.X, 3);
        Assert.Equal(expY, ev.Y, 3);
    }

    [Fact]
    public void R8_M01_M02_ShieldOnlyNewspaperBreak_EmitsRawMposSurprise()
    {
        var host = new TestHost(0x16803u);
        var z = Spawn(host, "Z_06", 500, 2, 803);
        Assert.True(z.ShieldHealth > 0);
        var expX = z.X - 11f; var expY = z.Y;
        host.Cues.Clear(); host.Events.Clear();
        Assert.Equal(z.ShieldHealth, ActorSimulation.ApplyShieldOnlyDamage(z, 150, host));
        Assert.Equal(0, z.ShieldHealth);
        Assert.True(z.IsAlive);
        Assert.Contains(ArmorFoley.NewspaperRipCue, host.Cues);
        var ev = host.Events.Single(e => e.Type == ActorEventType.OneShotReanim);
        Assert.True(ev.Attached);
        Assert.Equal(expX, ev.X, 3);
        Assert.Equal(expY, ev.Y, 3);
    }

    [Fact]
    public void R19_OrdinaryOneShotEvents_AreNotAttached()
    {
        var ordinary = new ActorEvent(ActorEventType.OneShotReanim, 1, new ActorId("Z_01"), 0, 0, 0, 0, 10f, 20f,
            0, "Digger_rising_dirt||24|0");
        Assert.False(ordinary.Attached);
        Assert.False(ordinary.Equals(ordinary with { Attached = true }));
    }

    [Fact]
    public void R20_DeathStart_KillsOldAttachedSurprise_NoNewOnLaterLethal()
    {
        var host = new TestHost(0x20A01u);
        var z = Spawn(host, "Z_06", 500f, 0, 901);
        Assert.False(ActorSimulation.ApplyDamage(z, z.ShieldHealth, DamageKind.Normal, host));
        var oldSurprise = host.Events.Single(e => e.Type == ActorEventType.OneShotReanim);
        Assert.True(oldSurprise.Attached);
        host.Events.Clear(); host.AttachmentDies.Clear(); host.Cues.Clear();
        Assert.True(ActorSimulation.ApplyDamage(z, 10000, DamageKind.Normal, host));
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.Single(host.AttachmentDies, x => x.Handle == z.Handle && x.Reanim == "Zombie_surprise");
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.OneShotReanim);
        Assert.Equal(0, z.ShieldHealth);
    }

    [Fact]
    public void R20_LethalHitsShieldAndBody_SameStackDie_NoVisibleSurprise()
    {
        var host = new TestHost(0x20A02u);
        var z = Spawn(host, "Z_06", 500f, 1, 902);
        Assert.False(ActorSimulation.ApplyDamage(z, z.Health - 1, DamageKind.Normal, host, DamageFlags.BypassShield));
        Assert.Equal(1, z.Health);
        Assert.Equal(150, z.ShieldHealth);
        host.Events.Clear(); host.AttachmentDies.Clear(); host.Cues.Clear();
        Assert.True(ActorSimulation.ApplyDamage(z, 150, DamageKind.Normal, host, DamageFlags.HitsShieldAndBody));
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.Equal(0, z.Health);
        Assert.Equal(0, z.ShieldHealth);
        Assert.Equal(0, z.ShieldType);
        Assert.Contains(ArmorFoley.NewspaperRipCue, host.Cues);
        Assert.Single(host.AttachmentDies, x => x.Handle == z.Handle && x.Reanim == "Zombie_surprise");
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.OneShotReanim);
    }

    [Fact]
    public void R20_Z06_HasGenericMowerSquash_51TicksOnce_WithVisibleSurpriseUntilEnd()
    {
        var host = new TestHost(0x20A03u);
        var z = Spawn(host, "Z_06", -17f, 2, 903);
        var squash = z.Definition.MowerSquash;
        Assert.NotNull(squash);
        Assert.Equal(8f, squash!.RateFps);
        Assert.Equal(101, squash.UpdateTicks);
        Assert.Equal(51, squash.DurationTicks);
        Assert.Equal(8, squash.Frames.Count);
        var z1Squash = Catalog.Get("Z_01").MowerSquash!;
        for (var frame = 0; frame < 8; frame++)
        {
            var a = squash.Frames[frame]; var b = z1Squash.Frames[frame];
            Assert.Equal(b.X, a.X); Assert.Equal(b.Y, a.Y); Assert.Equal(b.Kx, a.Kx); Assert.Equal(b.Sx, a.Sx); Assert.Equal(b.Sy, a.Sy);
        }
        host.Events.Clear(); host.Cues.Clear();
        Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
        Assert.True(z.MowerSquashStarted);
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.False(z.RemoveRequested);
        Assert.Equal(0, z.Health);
        Assert.Equal(0, z.ShieldHealth);
        Assert.Equal(0, z.ShieldType);
        // Ordinary MowDown with a Newspaper shield: DropShield(0) creates the attached surprise;
        // this is the 51-tick squash path, not the same-stack lethal PlayDeathAnim path.
        var surprise = host.Events.Single(e => e.Type == ActorEventType.OneShotReanim);
        Assert.True(surprise.Attached);
        Assert.Equal(0, host.AttachmentDies.Count); // BeginDeath / death-start cleanup not entered
        for (var tick = 0; tick < 50; tick++)
        {
            Step(host, z);
            Assert.False(z.RemoveRequested);
            Assert.True(z.MowerSquashStarted);
            Assert.Equal(tick + 1, z.MowerSquashTicks);
        }
        Step(host, z);
        Assert.True(z.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, z.Phase);
        Assert.Equal(51, z.MowerSquashTicks);
        Assert.Equal(101, z.MowerSquashUpdates);
    }

    [Fact]
    public void R10_M01_D1_Z06_MowDown_HeadImmediatelyAtT_ThenArmOnlyAtT51_WithNewspaperData()
    {
        var host = new TestHost(0x22A01u);
        var z = Spawn(host, "Z_06", -17f, 2, 911);
        var ds = z.Definition.DamageStates!;
        var mower = z.Definition.MowerSquash!;
        // Source data: the newspaper DropHead particle is the real DamageStates newspaper
        // definition with its glasses second emitter, not the generic MowerSquash head data.
        Assert.Equal(90f, ds.HeadParticle!.GroundOffsetY);
        Assert.Equal(150f, ds.HeadParticle.LaunchAngleMin);
        Assert.Single(ds.HeadParticleExtras);
        Assert.Equal("reanim/Zombie_paper_glasses.png", ds.HeadParticleExtras[0].Image);
        Assert.Equal("reanim/Zombie_paper_leftarm_lower.png", ds.ArmParticle!.Image);
        // The MOWERED arm parameters remain generic (presentation applies the newspaper image override).
        Assert.Equal("particles/ZombieArm.png", mower.ArmParticle!.Image);
        Assert.Equal(0f, mower.ArmParticle.GroundOffsetY);
        Assert.Equal(-90f, mower.ArmParticle.SpinAngleDegrees);
        host.Events.Clear(); host.Cues.Clear();
        Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
        Assert.True(z.MowerSquashStarted);
        Assert.True(z.HeadDropped);
        Assert.False(z.ArmDropped);
        Assert.False(z.HeadDropPending);
        Assert.True(z.HeadDropParticleRequested);
        Assert.False(z.ArmDropPending);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
        Assert.Equal(0, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_died"));
        Assert.Equal(1, host.Cues.Count(c => c == "newspaper_rip"));
        for (var i = 0; i < 50; i++)
        {
            Step(host, z);
            Assert.False(z.RemoveRequested);
            Assert.True(z.HeadDropped);
            Assert.False(z.ArmDropped);
        }
        Assert.Equal(50, z.MowerSquashTicks);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
        Assert.Equal(0, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_died"));
        Step(host, z);
        Assert.True(z.RemoveRequested);
        Assert.True(z.ArmDropped);
        Assert.True(z.HeadDropped);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped)); // T+51 DropHead no-op
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
        Assert.Equal(2, host.Cues.Count(c => c == "zombie_died")); // T head + T+51 arm only
    }

    [Fact]
    public void R10_M01_Z06_MowerSquash_WhileEatingNewspaperRollsStopEatingRngTwice()
    {
        var seed = 0x22A02u;
        var hostEat = new TestHost(seed);
        var zEat = Spawn(hostEat, "Z_06", -17f, 2, 912);
        zEat.Phase = ActorPhase.Attacking;
        zEat.EatingActive = true; // R111: true mIsEating fixture for MowDown StopEating
        var hostWalk = new TestHost(seed);
        var zWalk = Spawn(hostWalk, "Z_06", -17f, 2, 912);
        zWalk.Phase = ActorPhase.Walking;
        Assert.Equal(hostEat.Rng.StateHash(), hostWalk.Rng.StateHash());
        var eatBefore = hostEat.Rng.StateHash();
        var walkBefore = hostWalk.Rng.StateHash();
        Assert.True(ActorSimulation.ApplyDamage(zEat, 1800, DamageKind.Mower, hostEat));
        Assert.True(ActorSimulation.ApplyDamage(zWalk, 1800, DamageKind.Mower, hostWalk));
        // StopEating -> StartWalkAnim(20) consumes PickRandomSpeed + Rand(2) for an eating
        // newspaper zombie before the mower overlay; the non-eating control stays RNG-neutral.
        Assert.NotEqual(eatBefore, hostEat.Rng.StateHash());
        Assert.Equal(walkBefore, hostWalk.Rng.StateHash());
    }

    [Fact]
    public void R11_O1_BalloonMowDown_T_DropHead_TypeParticlesAndExtras_ThenArmOnlyAt51()
    {
        var host = new TestHost(0x23A01u);
        var z = Spawn(host, "Z_17", -17f, 2, 921);
        z.Flying = false; z.FlyingHealth = 0; z.AiEnabled = false;
        var ds = z.Definition.DamageStates!;
        var m = z.Definition.MowerSquash!;
        Assert.Equal("particles/ZombieBalloonHead.png", ds.HeadParticle!.Image);
        Assert.Equal(2, ds.HeadParticleExtras.Count);
        Assert.Equal("reanim/Zombie_balloon_hat.png", ds.HeadParticleExtras[0].Image);
        Assert.Equal("reanim/Zombie_balloon_propeller.png", ds.HeadParticleExtras[1].Image);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", m.ArmParticle!.Image);
        Assert.Contains("anim_hat", ds.HeadHidePrefixes);
        Assert.Contains("hat", ds.HeadHidePrefixes);
        host.Events.Clear(); host.Cues.Clear();
        Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
        Assert.True(z.MowerSquashStarted);
        Assert.True(z.HeadDropped);
        Assert.False(z.ArmDropped);
        Assert.False(z.HeadDropPending);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
        Assert.Equal(0, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_died"));
        for (var i = 0; i < 50; i++) { Step(host, z); Assert.False(z.RemoveRequested); Assert.True(z.HeadDropped); Assert.False(z.ArmDropped); }
        Assert.Equal(50, z.MowerSquashTicks);
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_died"));
        Step(host, z);
        Assert.True(z.RemoveRequested); Assert.True(z.ArmDropped);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
        Assert.Equal(2, host.Cues.Count(c => c == "zombie_died"));
    }

    [Fact]
    public void R11_O1_PogoMowDown_T_DropHead_PogoBreak_ClearsObjectAndAltitude_ThenArmOnlyAt51()
    {
        var host = new TestHost(0x23A02u);
        var z = Spawn(host, "Z_19", -17f, 2, 922);
        Assert.True(z.HasObject);
        z.Altitude = 40f; z.AiEnabled = false;
        var ds = z.Definition.DamageStates!;
        Assert.Equal("particles/ZombiePogoHead.png", ds.HeadParticle!.Image);
        Assert.Single(ds.HeadParticleExtras);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", z.Definition.MowerSquash!.ArmParticle!.Image);
        host.Events.Clear(); host.Cues.Clear();
        var rngBefore = host.Rng.StateHash();
        Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
        Assert.True(z.MowerSquashStarted);
        Assert.True(z.HeadDropped);
        Assert.False(z.HasObject);
        Assert.Equal(0f, z.Altitude);
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.False(z.ArmDropped);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
        Assert.Equal(0, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_died"));
        Assert.NotEqual(rngBefore, host.Rng.StateHash()); // PogoBreak -> StartWalkAnim shared draw
        for (var i = 0; i < 50; i++) { Step(host, z); Assert.False(z.RemoveRequested); Assert.Equal(ActorPhase.Dying, z.Phase); Assert.False(z.ArmDropped); }
        Step(host, z);
        Assert.True(z.RemoveRequested); Assert.True(z.ArmDropped);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
        Assert.Equal(2, host.Cues.Count(c => c == "zombie_died"));
    }

    [Fact]
    public void R11_O2_AllNormalMowDownTypes_HaveMowerSquash_CompleteEnumerationAndTypeImages()
    {
        var c = Catalog;
        var normal = new[]
        {
            "Z_01","Z_02","Z_03","Z_04","Z_05","Z_06","Z_07","Z_08","Z_09","Z_10","Z_11","Z_12",
            "Z_14","Z_16","Z_17","Z_19","Z_22","Z_27","Z_28","Z_29","Z_30","Z_31","Z_32"
        };
        foreach (var id in normal)
        {
            var m = c.Get(id).MowerSquash;
            Assert.True(m is not null, id + " missing mowerSquash");
            Assert.Equal(8, m!.Frames.Count);
            Assert.Equal(101, m.UpdateTicks);
            Assert.Equal(51, m.DurationTicks);
            Assert.Equal(8f, m.RateFps);
        }
        // All remaining types are either explosion specials, boss, or puff-exclusive source types.
        Assert.Equal(new[] { "Z_13", "Z_21", "Z_23", "Z_24", "Z_25", "Z_26", "Z_33" },
            c.Zombies.Where(z => z.MowerSquash is null).Select(z => z.Id).OrderBy(x => x).ToArray());
        Assert.Equal("particles/ZombieFootballHead.png", c.Get("Z_08").MowerSquash!.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_football_leftarm_hand.png", c.Get("Z_08").MowerSquash!.ArmParticle!.Image);
        Assert.Equal("particles/ZombieDancerHead.png", c.Get("Z_09").MowerSquash!.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_Jackson_outerarm_hand.png", c.Get("Z_09").MowerSquash!.ArmParticle!.Image);
        Assert.Equal("particles/ZombieBackupDancerHead.png", c.Get("Z_10").MowerSquash!.HeadParticle!.Image);
        Assert.Equal(0.84f, c.Get("Z_10").MowerSquash!.HeadParticle!.Scale, 3);
        Assert.Equal("reanim/Zombie_dancer_innerarm_hand.png", c.Get("Z_10").MowerSquash!.ArmParticle!.Image);
        Assert.Equal("particles/ZombieBobsledHead.png", c.Get("Z_14").MowerSquash!.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_bobsled_outerarm_hand.png", c.Get("Z_14").MowerSquash!.ArmParticle!.Image);
        Assert.Equal("particles/ZombieLadderHead.png", c.Get("Z_22").MowerSquash!.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", c.Get("Z_22").MowerSquash!.ArmParticle!.Image);
        Assert.Equal("reanim/Zombie_snorkle_head.png", c.Get("Z_12").MowerSquash!.HeadParticle!.Image);
        Assert.Equal("particles/ZombieBalloonHead.png", c.Get("Z_17").MowerSquash!.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", c.Get("Z_17").MowerSquash!.ArmParticle!.Image);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", c.Get("Z_19").MowerSquash!.ArmParticle!.Image);
        Assert.Equal("particles/ZombieDiggerHead.png", c.Get("Z_18").MowerSquash!.HeadParticle!.Image);
        Assert.Equal("particles/ZombieDiggerArm.png", c.Get("Z_18").MowerSquash!.ArmParticle!.Image);
    }

    [Fact]
    public void R11_O2_MissingImplementedRows_Enter51TickMowerSquash_NotNormalDeath()
    {
        var ids = new[] { "Z_07", "Z_08", "Z_09", "Z_10" };
        for (var n = 0; n < ids.Length; n++)
        {
            var host = new TestHost(0x23B00u + (uint)n);
            var z = Spawn(host, ids[n], -17f, 2, 931 + n);
            z.AiEnabled = false;
            host.Events.Clear(); host.Cues.Clear();
            Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
            Assert.True(z.MowerSquashStarted, ids[n]);
            Assert.Equal(ActorPhase.Dying, z.Phase);
            Assert.False(z.RemoveRequested);
            Assert.False(z.ImmediateBodyRemoval);
            Assert.False(z.HeadDropped, ids[n] + " should not DropHead at T");
            Assert.False(z.ArmDropped);
            Assert.Equal(0, host.Cues.Count(c => c == "zombie_died"));
            for (var i = 0; i < 50; i++)
            {
                Step(host, z);
                Assert.False(z.RemoveRequested, ids[n]);
                Assert.True(z.MowerSquashStarted);
            }
            Assert.Equal(50, z.MowerSquashTicks);
            Assert.False(z.HeadDropped);
            Assert.False(z.ArmDropped);
            Step(host, z);
            Assert.True(z.RemoveRequested, ids[n]);
            Assert.True(z.HeadDropped);
            Assert.True(z.ArmDropped);
            Assert.Equal(51, z.MowerSquashTicks);
            Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
            Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
            Assert.Equal(2, host.Cues.Count(c => c == "zombie_died"));
        }
    }

    [Fact]
    public void R11_O2_DataOnlyNormalBranchRows_GetGeneric51TickMowerSquashAndDropLoot()
    {
        var ids = new[] { "Z_11", "Z_22", "Z_27", "Z_28", "Z_29", "Z_30", "Z_31", "Z_32" };
        for (var n = 0; n < ids.Length; n++)
        {
            var host = new TestHost(0x23C00u + (uint)n);
            var z = Spawn(host, ids[n], -17f, 2, 950 + n);
            host.LootRequests.Clear();
            Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host), ids[n]);
            Assert.True(z.MowerSquashStarted, ids[n]);
            Assert.Equal(ActorPhase.Dying, z.Phase);
            Assert.Contains(host.LootRequests, l => l.Reason == ZombieLootReason.MowerSquash);
            for (var i = 0; i < 50; i++) { Step(host, z); Assert.False(z.RemoveRequested, ids[n]); }
            Assert.Equal(50, z.MowerSquashTicks);
            Step(host, z);
            Assert.True(z.RemoveRequested, ids[n]);
            Assert.Equal(51, z.MowerSquashTicks);
        }
    }

    [Fact]
    public void R12_M01_ScreenDoorMower_T_NoShieldHitCue_OrdinaryShieldDamageStillPlaysIt()
    {
        var host = new TestHost(0x24A01u);
        var z = Spawn(host, "Z_07", -17f, 2, 961);
        Assert.Equal(1100, z.ShieldHealth);
        Assert.Equal(ArmorFoley.ShieldDoor, z.ShieldType);
        z.AiEnabled = false;
        host.Cues.Clear(); host.Events.Clear();
        Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
        Assert.True(z.MowerSquashStarted);
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.Equal(0, z.ShieldHealth);
        Assert.Equal(0, z.ShieldType);
        Assert.DoesNotContain("shield_hit", host.Cues);
        Assert.Equal(0, z.ShieldJustGotShotCounter); // no TakeShieldDamage flash/recoil on Mower
        Assert.DoesNotContain("zombie_died", host.Cues); // Door does not DropHead at T
        // Ordinary projectile/shield damage (not Mower) must keep its TakeShieldDamage foley.
        var host2 = new TestHost(0x24A02u);
        var z2 = Spawn(host2, "Z_07", -17f, 2, 962);
        host2.Cues.Clear();
        Assert.False(ActorSimulation.ApplyDamage(z2, 100, DamageKind.Normal, host2));
        Assert.True(z2.ShieldHealth > 0);
        Assert.Contains("shield_hit", host2.Cues);
    }

    [Fact]
    public void R13_D01_LadderMower_StartWalkAnimRng_IndependentTwoDrawOracle_EatingDrawsNone()
    {
        var seed = 0x24A03u;
        var hostMower = new TestHost(seed);
        var zMower = Spawn(hostMower, "Z_22", -17f, 2, 963);
        Assert.NotNull(zMower.Definition.Walk); Assert.Equal("anim_walk", zMower.Definition.Walk!.Animation);
        Assert.Equal(ActorImplementationStatus.Implemented, zMower.Definition.Status); // W5 M3 R105: real Ladder walker
        // R13-D01 independent oracle: clone the RNG and replay the source order directly:
        // PickRandomSpeed NextFloatRange(0.37-0.23), then StartWalkAnim Rand(2) NextBelow(2).
        // Never call the port's WalkerComponent.StartWalkAnim to produce the expected value.
        var rng0 = hostMower.Rng.Clone();
        var two = rng0.Clone();
        var expectedSpeedRoll = two.NextFloatRange(0.37 - 0.23);
        two.NextBelow(2);
        var expectedTwoHash = two.StateHash();
        var one = rng0.Clone();
        one.NextFloatRange(0.37 - 0.23);
        var oneDrawHash = one.StateHash();
        Assert.NotEqual(oneDrawHash, expectedTwoHash);
        zMower.AiEnabled = false;
        Assert.True(ActorSimulation.ApplyDamage(zMower, 1800, DamageKind.Mower, hostMower));
        Assert.True(zMower.MowerSquashStarted);
        Assert.Equal(0, zMower.ShieldHealth);
        Assert.Equal(0, zMower.ShieldType);
        Assert.Equal(expectedTwoHash, hostMower.Rng.StateHash());
        Assert.NotEqual(oneDrawHash, hostMower.Rng.StateHash());
        Assert.Equal(0.23f + (float)expectedSpeedRoll, zMower.Speed, 3);
        Assert.DoesNotContain("shield_hit", hostMower.Cues);

        var hostEat = new TestHost(0x24A04u);
        var zEat = Spawn(hostEat, "Z_22", -17f, 2, 964);
        zEat.AiEnabled = false;
        zEat.Phase = ActorPhase.Attacking;
        zEat.EatingActive = true; // R111: true mIsEating fixture, not merely the Attacking pose
        var eatBefore = hostEat.Rng.StateHash();
        Assert.True(ActorSimulation.ApplyDamage(zEat, 1800, DamageKind.Mower, hostEat));
        Assert.True(zEat.MowerSquashStarted);
        Assert.Equal(eatBefore, hostEat.Rng.StateHash()); // eating: only PlayZombieReanim anim_eat, no StartWalkAnim
    }

    [Fact]
    public void R13_M01_SnorkelWalking_MowerGets51TickSquash_IntoPoolIsPuffRow()
    {
        {
            var host = new TestHost(0x25A01u);
            var z = Spawn(host, "Z_12", -17f, 2, 971);
            z.SnorkelPhase = SnorkelPhase.Walking; z.AiEnabled = false;
            host.Events.Clear(); host.Cues.Clear();
            Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
            Assert.True(z.MowerSquashStarted, "mower squash must start for Walking");
            Assert.Equal(ActorPhase.Dying, z.Phase);
            Assert.False(z.RemoveRequested);
            Assert.False(z.ImmediateBodyRemoval);
            Assert.Equal(0, z.Health);
            Assert.Equal(0, host.Cues.Count(c => c == "zombie_died")); // no T head drop for Snorkel
            for (var i = 0; i < 50; i++) { Step(host, z); Assert.False(z.RemoveRequested); }
            Assert.Equal(50, z.MowerSquashTicks);
            Step(host, z);
            Assert.True(z.RemoveRequested);
            Assert.Equal(51, z.MowerSquashTicks);
            Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.HeadDropped));
            Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.ArmDropped));
            Assert.Equal(2, host.Cues.Count(c => c == "zombie_died"));
            Assert.Equal("reanim/Zombie_snorkle_head.png", z.Definition.MowerSquash!.HeadParticle!.Image);
            Assert.Equal("particles/ZombieArm.png", z.Definition.MowerSquash!.ArmParticle!.Image);
        }
        // R14-T1: INTO_POOL is the source 8590 puff row, never a 51-tick squash. The real mower
        // loop tests snapshot.IsMowDownPuff before ApplyDamage; synthetic ApplyDamage(Mower) is
        // unreachable for it. Set the real EnteringPool phase and assert the pure puff predicate.
        var poolHost = new TestHost(0x25A02u);
        var intoPool = Spawn(poolHost, "Z_12", -17f, 2, 970);
        intoPool.SnorkelPhase = SnorkelPhase.IntoPool; intoPool.Phase = ActorPhase.EnteringPool; intoPool.InPool = false;
        Assert.True(CombatEligibility.IsMowDownPuff(intoPool.IsAlive, false, false, intoPool.InPool, false, false, intoPool.Phase));
        Assert.False(intoPool.MowerSquashStarted);
        // Ordinary lethal damage (not Mower) must keep the source PlayDeathAnim Snorkel
        // immediate DieNoLoot special.
        var normalHost = new TestHost(0x25A03u);
        var normal = Spawn(normalHost, "Z_12", 500f, 2, 972);
        Assert.True(ActorSimulation.ApplyDamage(normal, 10000, DamageKind.Normal, normalHost));
        Assert.True(normal.RemoveRequested);
        Assert.True(normal.ImmediateBodyRemoval);
        Assert.False(normal.MowerSquashStarted);
    }

    [Fact]
    public void R13_V01_M02_DancerHeadZ_AboveOrdinaryBodyHeadAndPlants_BelowOwnHighOffsetBody()
    {
        var host = new TestHost(0x25B01u);
        var ordinary = Spawn(host, "Z_01", 330f, 2, 973);
        var dancer = Spawn(host, "Z_09", 300f, 2, 974);
        var backup = Spawn(host, "Z_10", 360f, 2, 975);
        var row = 2;
        var ordinaryBody = ActorRenderOrderRules.BattleZIndex(ordinary);
        var dancerBody = ActorRenderOrderRules.BattleZIndex(dancer);
        var backupBody = ActorRenderOrderRules.BattleZIndex(backup);
        var ordinaryHead = ordinaryBody + ActorRenderOrderRules.DropHeadLimbZOffset(ordinary);
        var dancerHead = dancerBody + ActorRenderOrderRules.DropHeadLimbZOffset(dancer);
        var backupHead = backupBody + ActorRenderOrderRules.DropHeadLimbZOffset(backup);
        var dancerArm = dancerBody + 1;
        Assert.Equal(RowBandZ.ZombieBody(row), ordinaryBody);
        Assert.Equal(RowBandZ.DancerBody(row), dancerBody);
        Assert.Equal(RowBandZ.ZombieBody(row), backupBody); // R14-M02: summoned Backup SetRow offset4 -> ordinary
        Assert.False(ActorRenderOrderRules.IsHighOffsetZombie(backup));
        Assert.Equal(RowBandZ.ZombieLimb(row), ordinaryHead);
        Assert.Equal(RowBandZ.DancerHead(row), dancerHead);
        Assert.Equal(RowBandZ.ZombieLimb(row), backupHead);
        Assert.Equal(RowBandZ.DancerArm(row), dancerArm);
        Assert.True(dancerHead > ordinaryBody);
        Assert.True(dancerHead > ordinaryHead);
        Assert.True(dancerHead > backupHead);
        Assert.True(dancerHead > RowBandZ.Plant(row)); // all old/new plants slot0
        Assert.True(dancerHead < dancerBody);
        Assert.True(dancerBody < dancerArm);
        // R14-V01 round30 cross-layer: all higher source layers are strictly above Dancer arm.
        Assert.True(RowBandZ.Projectile(row) > dancerArm);
        Assert.True(RowBandZ.Mower(row) > RowBandZ.Projectile(row));
        Assert.True(RowBandZ.HitParticle(row) > dancerArm);
        Assert.True(RowBandZ.HitParticle(row) < RowBandZ.Projectile(row));
        Assert.True(RowBandZ.Mower(row) > RowBandZ.Projectile(row));
        Assert.True(RowBandZ.Particle(row) > RowBandZ.Mower(row));
        Assert.True(RowBandZ.Dust(row) > RowBandZ.Particle(row));
        Assert.True(RowBandZ.PlantHealth(row) > RowBandZ.Dust(row));
        // R145 follow-up: canonical health z is global above projectiles; only top-row
        // fwoosh/fire-impact rel585/eff590 remains above the global zombie-health rel584/eff589.
        Assert.True(RowBandZ.PlantHealth(row) == 583 && RowBandZ.ZombieHealth(row) == 584);
        if (row == 5) Assert.True(RowBandZ.HighestEffect(row) > RowBandZ.ZombieHealth(row));
        else Assert.True(RowBandZ.HighestEffect(row) < RowBandZ.ZombieHealth(row));
        Assert.True(RowBandZ.Ice(row + 1) > RowBandZ.HighestEffect(row));
    }
}
