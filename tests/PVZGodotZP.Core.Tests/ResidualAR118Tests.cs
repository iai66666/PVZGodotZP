using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r118 residual-a controlled 100Hz tick regressions for A-02/03/04/05/06/07/08/09/10/13/14/15/16.</summary>
public class ResidualAR118Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class TestHost : NullActorHost, IActorHost
    {
        private int _nextHandle = 1000;
        public readonly List<ActorInstance> Plants = new();
        public int BoardIceTrapTicksValue;
        public TestHost(uint seed = 0x118u, TerrainKind terrain = TerrainKind.Day) : base(seed) { Terrain = terrain; }

        bool IActorHost.TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            for (var i = 0; i < Plants.Count; i++)
            {
                var p = Plants[i];
                if (!p.IsPlant || !p.IsAlive || p.Row != actor.Row) continue;
                target = new ActorTarget(p.Handle, p.ActorId, p.X, p.Y, p.Row, p.Health, p.Definition, p.CanBeEaten, p.Sleeping);
                return true;
            }
            return false;
        }

        ActorInstance? IActorHost.FindActor(long handle)
        {
            foreach (var a in Plants) if (a.Handle == handle && !a.RemoveRequested) return a;
            foreach (var z in Zombies) if (z.Handle == handle && !z.RemoveRequested) return z;
            return null;
        }

        long IActorHost.SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot)
        {
            var catalog = Catalog;
            var actor = ActorSimulation.Spawn(catalog, catalog.Get(actorId), _nextHandle++, x, GetRowY(row), row, 0,
                true, this, rollInitializeSpawnX: true, relatedLeaderHandle: leader.Handle, summonSlot: slot);
            actor.X = x; actor.Y = GetRowY(row);
            Zombies.Add(actor);
            return actor.Handle;
        }

        void IActorHost.DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageRequests.Add((source, target, damage));
            var victim = Plants.FirstOrDefault(p => p.Handle == target.Handle) ?? Zombies.FirstOrDefault(z => z.Handle == target.Handle);
            if (victim is not null) ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }

        int IActorHost.BoardIceTrapTicks => BoardIceTrapTicksValue;
    }

    private static ActorInstance SpawnPlant(TestHost host, string id, float x, int row, long handle = 100)
    {
        var p = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, host.GetRowY(row), row, 2, true, host);
        host.Plants.Add(p);
        return p;
    }

    private static ActorInstance SpawnZombie(TestHost host, string id, float x, int row, long handle = 200)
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

    private static ActorContext Ctx(ActorInstance actor, IActorHost host) => new(actor, host);

    // ------------------------------------------------------------------ A-02
    [Fact]
    public void A02_OrdinaryZombie_CheckForPool_EntersSinks40_Rises40_WithExactRngAndSplash()
    {
        var host = new TestHost(0x202u, TerrainKind.Pool);
        var z = SpawnZombie(host, "Z_01", 679f, 2, 200);
        Assert.False(z.InPool); Assert.Equal(PoolHeight.Normal, z.PoolHeight);
        Step(host, z);
        Assert.True(z.InPool); Assert.Equal(PoolHeight.InToPool, z.PoolHeight); Assert.Equal(0f, z.Altitude);
        Assert.Contains("foley_zombiesplash", host.Cues);
        // r122 Zombie::PoolSplash 6904-6925: ordinary zombie entry emits the real REANIM_SPLASH
        // (mX+23,mY+78, mRenderOrder+1, OverrideScale .8/.8) through the r118 SplashRequest host
        // hook instead of the old pre-r118 pool_splash particle stand-in.
        Assert.Contains((z.X + 23f, z.Y + 78f, ActorRenderOrderRules.ZombieEffectZ(z), 0.8f, 0.8f), host.SplashRequests);

        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "pool_splash");
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "planting_pool" && Math.Abs(e.X - (z.X + 60f)) < 0.01f && Math.Abs(e.Y - (z.Y + 120f)) < 0.01f && e.A == ActorRenderOrderRules.ZombieEffectZ(z));
        for (var i = 1; i <= 39; i++)
        {
            Step(host, z);
            Assert.Equal(-i, z.Altitude);
            Assert.Equal(PoolHeight.InToPool, z.PoolHeight);
            Assert.True(z.InPool);
        }
        var rng = host.Rng.Clone();
        Step(host, z);
        var expectedSpeed = 0.23f + (float)rng.NextFloatRange(0.14);
        Assert.Equal(-40f, z.Altitude);
        Assert.Equal(PoolHeight.Normal, z.PoolHeight);
        Assert.True(z.InPool);
        Assert.Equal(expectedSpeed, z.Speed, 5);
        Assert.Equal(rng.StateHash(), host.Rng.StateHash());
        // StartWalkAnim 6769-6771 selects anim_swim before its default Rand(2) branch.
        Assert.Equal("anim_swim", z.WalkAnimation);
        Assert.NotNull(z.WalkOverride);
        Assert.Equal("anim_swim", z.WalkOverride!.Animation); Assert.Equal(42, z.WalkOverride.FrameCount);
        Assert.Equal(expectedSpeed * 42f / 49.8f * 47f, z.WalkRateFps, 3);
        host.Cues.Clear(); host.Events.Clear();
        z.X = 700f; // dry square, far enough that 40 walk ticks stay >= 680
        Step(host, z);
        Assert.Equal(PoolHeight.OutOfPool, z.PoolHeight); Assert.True(z.InPool); Assert.Equal(-40f, z.Altitude);
        Assert.Contains("plant_water", host.Cues);
        Assert.Contains((z.X + 23f, z.Y + 78f, ActorRenderOrderRules.ZombieEffectZ(z), 0.8f, 0.8f), host.SplashRequests);

        Assert.Null(z.WalkOverride);
        Assert.StartsWith("anim_walk", z.WalkAnimation);
        for (var i = 1; i <= 39; i++)
        {
            Step(host, z);
            Assert.Equal(-40f + i, z.Altitude); Assert.True(z.InPool); Assert.Equal(PoolHeight.OutOfPool, z.PoolHeight);
        }
        Step(host, z);
        Assert.Equal(0f, z.Altitude); Assert.False(z.InPool); Assert.Equal(PoolHeight.Normal, z.PoolHeight);
    }

    [Fact]
    public void A02_OrdinaryZombie_FrozenWaterEdge_SetsIceAndChill_WithoutInPool()
    {
        var host = new TestHost(0x203u, TerrainKind.Pool) { BoardIceTrapTicksValue = 57 };
        var z = SpawnZombie(host, "Z_01", 679f, 2, 200);
        Step(host, z);
        Assert.Equal(57, z.IceTrapTicks); Assert.Equal(2000, z.ChilledTicks);
        Assert.False(z.InPool); Assert.Equal(PoolHeight.Normal, z.PoolHeight);
        Assert.Contains("frozen", host.Cues);
    }

    // ------------------------------------------------------------------ A-03/04/05
    [Fact]
    public void A03_Snorkel_OutOfPoolRise_RemainsSubmergedOnly_UntilInPoolClears()
    {
        var host = new TestHost(0x303u, TerrainKind.Pool);
        var z = SpawnZombie(host, "Z_12", 100f, 2, 200);
        z.SnorkelPhase = SnorkelPhase.Walking; z.Phase = ActorPhase.Walking; z.InPool = true; z.Altitude = -90f;
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.OffGround));
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Submerged));
        Assert.True(CombatEligibility.EffectedByDamage(z, (DamageRangeFlags)13));
        z.SnorkelPhase = SnorkelPhase.EatingInPool; z.Phase = ActorPhase.Attacking;
        Assert.True(z.IsEating); Assert.False(z.IsSubmergedForDamage);
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        z.SnorkelPhase = SnorkelPhase.Walking; z.Phase = ActorPhase.Walking; z.InPool = false;
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
    }

    [Fact]
    public void A04_Snorkel_EatingInPool_HypnoCharm_AndWallnutChewFeedback()
    {
        var host = new TestHost(0x404u, TerrainKind.Pool) { IsNight = true };
        var hypno = SpawnPlant(host, "P_13", 100f, 2, 100);
        var z = SpawnZombie(host, "Z_12", 140f, 2, 200);
        Assert.False(hypno.Sleeping);
        z.InPool = true; z.SnorkelPhase = SnorkelPhase.EatingInPool; z.Phase = ActorPhase.Attacking;
        z.AgeTicks = 2; z.SnorkelAnimLastTime = 0.13f; z.SnorkelAnimTime = 0.15f;
        Step(host, z);
        Assert.True(z.MindControlled); Assert.Equal(0.17f, z.Speed, 4);
        Assert.True(hypno.RemoveRequested);
        Assert.Contains("floop", host.Cues); Assert.Contains("mindcontrolled", host.Cues);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.MindControlled);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "mind_control");
        Step(host, z);
        Assert.Equal(SnorkelPhase.DownFromEat, z.SnorkelPhase);

        var host2 = new TestHost(0x405u, TerrainKind.Pool);
        var wall = SpawnPlant(host2, "P_04", 100f, 2, 100);
        var feedback = wall.Definition.ChewFeedback!;
        var z2 = SpawnZombie(host2, "Z_12", 140f, 2, 200);
        z2.InPool = true; z2.SnorkelPhase = SnorkelPhase.EatingInPool; z2.Phase = ActorPhase.Attacking;
        z2.AgeTicks = 2; z2.SnorkelAnimLastTime = 0.13f; z2.SnorkelAnimTime = 0.15f;
        Step(host2, z2);
        Assert.False(z2.MindControlled); Assert.False(wall.RemoveRequested);
        Assert.Contains(feedback.SoundCue, host2.Cues);
        Assert.Contains(host2.Events, e => e.Type == ActorEventType.ChewEffect && e.ActorHandle == wall.Handle && e.TargetHandle == z2.Handle);
        Assert.Contains(host2.Events, e => e.Type == ActorEventType.ChewParticle && e.ActorHandle == wall.Handle && e.TargetHandle == z2.Handle);
    }

    [Fact]
    public void A05_Snorkel_Chilled_Halves_BeginClip_AndActiveRate_IncludingReverse()
    {
        var host = new TestHost(0x505u, TerrainKind.Pool);
        var z = SpawnZombie(host, "Z_12", 701f, 2, 200);
        z.ChilledTicks = 1000;
        Step(host, z);
        Assert.Equal(SnorkelPhase.IntoPool, z.SnorkelPhase);
        Assert.Equal(16f, z.SnorkelBaseAnimRateFps);
        Assert.Equal(8f, z.SnorkelAnimRateFps);
        z.SnorkelPhase = SnorkelPhase.DownFromEat; z.SnorkelBaseAnimRateFps = -24f; z.SnorkelAnimRateFps = -24f; z.SnorkelAnimFrameCount = 12;
        z.SnorkelAnimTime = 0.999f; z.SnorkelAnimFinished = false;
        Step(host, z);
        Assert.Equal(-12f, z.SnorkelAnimRateFps);
        z.ChilledTicks = 0; z.SnorkelAnimRateFps = -24f;
        Step(host, z);
        Assert.Equal(-24f, z.SnorkelAnimRateFps);
    }

    // ------------------------------------------------------------------ A-06/07
    [Fact]
    public void A06_Squash_ExcludesTangleKelpTargets_AndSledTeam_EvenWithCachedHandle()
    {
        var host = new TestHost(0x606u);
        var plant = SpawnPlant(host, "P_18", 200f, 2, 100);
        var held = SpawnZombie(host, "Z_01", 240f, 2, 201);
        var next = SpawnZombie(host, "Z_01", 250f, 2, 202);
        ActorInstance? Find() => SquashTargetRules.FindTarget(plant, host.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f);
        Assert.Same(held, Find());
        plant.TargetHandle = held.Handle;
        held.TangleKelpGrabberHandle = 999;
        Assert.Same(next, Find());
        held.TangleKelpGrabberHandle = 0; held.TangleKelpDraggedUnder = true;
        Assert.Same(next, Find());
        held.TangleKelpDraggedUnder = false;
        host.Zombies.Remove(held); host.Zombies.Remove(next);
        var sled = SpawnZombie(host, "Z_14", 240f, 2, 203);
        Assert.True(sled.IsBobsledTeamWithSled);
        Assert.Null(Find());
        sled.BobsledState = (int)BobsledPhase.Walkers; sled.BobsledSlot = -1; sled.ClearBodySpanOverride();
        Assert.Same(sled, Find());
    }

    [Fact]
    public void A07_OnlyMineChomperKelpSkipTangleKelpTargets_InTargetScan()
    {
        var host = new TestHost(0x707u);
        var held = SpawnZombie(host, "Z_01", 240f, 2, 201);
        held.TangleKelpGrabberHandle = 999;
        Assert.True(TangleKelpTargetRules.IsTangleKelpTarget(held));
        foreach (var id in new[] { "P_05", "P_07", "P_20" })
            Assert.True(TangleKelpTargetRules.PlantSkipsTangleKelpTarget(SpawnPlant(host, id, 200f, 2, 100 + id[^1])));
        foreach (var id in new[] { "P_01", "P_18", "P_19" })
            Assert.False(TangleKelpTargetRules.PlantSkipsTangleKelpTarget(SpawnPlant(host, id, 200f, 2, 200 + id[^1])));
    }

    // ------------------------------------------------------------------ A-08
    [Fact]
    public void A08_Squish_AwakeInstantPlants_RunDoSpecial_NotDamage()
    {
        var host = new TestHost(0x808u);
        var cherry = SpawnPlant(host, "P_03", 200f, 2, 100);
        Assert.True(ActorSimulation.SquishPlant(cherry, Ctx(cherry, host)));
        Assert.True(cherry.RemoveRequested); Assert.False(cherry.Squished);
        Assert.Single(host.ExplosionSpecs); Assert.Contains("cherrybomb", host.Cues);

        var hostJ = new TestHost(0x809u);
        var jal = SpawnPlant(hostJ, "P_21", 200f, 2, 100);
        Assert.True(ActorSimulation.SquishPlant(jal, Ctx(jal, hostJ)));
        Assert.True(jal.RemoveRequested); Assert.False(jal.Squished);
        Assert.Single(hostJ.FwooshRequests); Assert.Single(hostJ.RowBurnRequests);
        Assert.Contains(hostJ.IceTimerRequests, x => x.Row == 2);

        var hostNight = new TestHost(0x80Au) { IsNight = true };
        var ice = SpawnPlant(hostNight, "P_15", 200f, 2, 100);
        Assert.True(ActorSimulation.SquishPlant(ice, Ctx(ice, hostNight)));
        Assert.True(ice.RemoveRequested); Assert.False(ice.Squished);
        Assert.Contains("frozen", hostNight.Cues);

        var doomHost = new TestHost(0x80Bu) { IsNight = true };
        var doom = SpawnPlant(doomHost, "P_16", 200f, 2, 100);
        Assert.True(ActorSimulation.SquishPlant(doom, Ctx(doom, doomHost)));
        Assert.True(doom.RemoveRequested); Assert.False(doom.Squished);
        Assert.Single(doomHost.ExplosionSpecs); Assert.Single(doomHost.CraterRequests);

        var mineHost = new TestHost(0x80Cu);
        var mine = SpawnPlant(mineHost, "P_05", 200f, 2, 100);
        Assert.Equal(ProximityMineComponent.StateBuried, mine.State);
        Assert.True(ActorSimulation.SquishPlant(mine, Ctx(mine, mineHost)));
        Assert.True(mine.Squished); Assert.False(mine.RemoveRequested); Assert.Empty(mineHost.ExplosionSpecs);
        var mine2 = SpawnPlant(mineHost, "P_05", 280f, 2, 101);
        mine2.State = ProximityMineComponent.StateArmed;
        Assert.True(ActorSimulation.SquishPlant(mine2, Ctx(mine2, mineHost)));
        Assert.True(mine2.RemoveRequested); Assert.False(mine2.Squished); Assert.Single(mineHost.ExplosionSpecs);
    }

    [Fact]
    public void A08_Squish_SleepingInstant_FallsThrough_SquashGuard_And500Countdown()
    {
        var day = new TestHost(0x810u);
        var ice = SpawnPlant(day, "P_15", 200f, 2, 100);
        Assert.True(ice.Sleeping);
        Assert.True(ActorSimulation.SquishPlant(ice, Ctx(ice, day)));
        Assert.True(ice.Squished); Assert.False(ice.RemoveRequested); Assert.Equal(500, ice.SquishDisappearCountdown);
        Assert.DoesNotContain("frozen", day.Cues); Assert.Contains("squish", day.Cues);

        var host = new TestHost(0x811u);
        var squash = SpawnPlant(host, "P_18", 200f, 2, 101);
        squash.State = SquashComponent.StateLook;
        Assert.False(ActorSimulation.SquishPlant(squash, Ctx(squash, host)));
        Assert.False(squash.Squished);
        squash.State = SquashComponent.StateNotReady;
        Assert.True(ActorSimulation.SquishPlant(squash, Ctx(squash, host)));
        Assert.True(squash.Squished);

        var h2 = new TestHost(0x812u);
        var wall = SpawnPlant(h2, "P_04", 200f, 2, 102);
        Assert.True(ActorSimulation.SquishPlant(wall, Ctx(wall, h2)));
        for (var i = 1; i <= 500; i++)
        {
            Step(h2, wall);
            Assert.Equal(500 - i, wall.SquishDisappearCountdown);
            Assert.False(wall.RemoveRequested); Assert.True(wall.IsAlive);
        }
        Step(h2, wall);
        Assert.True(wall.RemoveRequested); Assert.False(wall.IsAlive);
    }

    // ------------------------------------------------------------------ A-09/10/16 Bobsled
    private static (TestHost Host, ActorInstance Leader, List<ActorInstance> Followers) Team(uint seed = 0x914u)
    {
        var host = new TestHost(seed);
        var leader = SpawnZombie(host, "Z_14", 700f, 4, 40);
        host.Advance();
        ActorSimulation.Step(leader, host);
        var followers = host.Zombies.Where(z => z.Handle != leader.Handle && z.ActorId.Value == leader.ActorId.Value).OrderBy(z => z.BobsledSlot).ToList();
        Assert.Equal(3, followers.Count);
        return (host, leader, followers);
    }

    [Fact]
    public void A16_Bobsled_Follower_SkipsVariantRand5_ButConsumesSourceOrder()
    {
        var (host, leader, followers) = Team(0x919u);
        Assert.All(followers, f => Assert.False(f.Variant));
        var rng = host.Rng.Clone();
        var follower = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_14"), 950, 1050f, host.GetRowY(4), 4, 0, true, host,
            rollInitializeSpawnX: true, relatedLeaderHandle: leader.Handle, summonSlot: 3);
        host.Zombies.Add(follower);
        _ = rng.NextBelow(40);       // ZombieInitialize generic mPosX draw, overwritten by parent+slot*50
        _ = rng.NextBelow(101);       // groan counter draw
        _ = rng.NextFloatRange(0.14); // single PickRandomSpeed (walker.spawnSpeedRolls=1)
        Assert.Equal(rng.StateHash(), host.Rng.StateHash());
        Assert.False(follower.Variant);
    }

    [Fact]
    public void A16_Crash_Team_Consumes_Rand2_PerMember_AndFollowerAnimTime_ThenGaitA10()
    {
        var (host, leader, followers) = Team(0x920u);
        var team = new[] { leader }.Concat(followers).ToArray();
        leader.HelmetHealth = 0;
        var rng = host.Rng.Clone();
        host.Advance();
        ActorSimulation.Step(leader, host);
        var leaderSpeed = 0.23f + (float)rng.NextFloatRange(0.14);
        _ = rng.NextBelow(2);
        Assert.Equal(leaderSpeed, leader.Speed, 5);
        foreach (var f in followers)
        {
            _ = rng.NextFloatRange(0.14);
            _ = rng.NextBelow(2);
            var draw = (float)rng.NextFloatRange(1f);
            Assert.Equal(draw, f.BobsledCrashAnimTime, 5);
            Assert.Equal(leader.Speed, f.Speed, 5);
            Assert.False(f.Variant);
        }
        Assert.Equal(rng.StateHash(), host.Rng.StateHash());
        foreach (var f in followers) ActorSimulation.Step(f, host);
        Assert.All(team, a => { Assert.Equal((int)BobsledPhase.Crashing, a.BobsledState); Assert.Equal(150, a.BobsledPhaseCounter); Assert.Equal(ActorPhase.SledCrashing, a.Phase); });
        var xBeforeCrash = team.Select(a => a.X).ToArray();
        for (var i = 0; i < 149; i++)
        {
            host.Advance();
            foreach (var a in team) ActorSimulation.Step(a, host);
        }
        for (var i = 0; i < team.Length; i++) Assert.True(team[i].X < xBeforeCrash[i]);
        Assert.Equal(1, leader.BobsledPhaseCounter);
        host.Advance();
        foreach (var a in team) ActorSimulation.Step(a, host);
        Assert.All(team, a => { Assert.Equal((int)BobsledPhase.Walkers, a.BobsledState); Assert.Equal(ActorPhase.Walking, a.Phase); Assert.False(a.ComponentOwnsWalk); });
        var walk = leader.Definition.CrashWalk!;
        Assert.NotNull(walk); Assert.Equal(39, walk.FrameCount); Assert.Equal(61.3f, walk.Distance, 3);
        Assert.All(team, a => { Assert.NotNull(a.WalkOverride); Assert.Equal(walk.Animation, a.WalkOverride!.Animation); Assert.Equal(walk.FrameCount, a.WalkOverride.FrameCount); Assert.Equal(walk.Distance, a.WalkOverride.Distance, 3); });
        Assert.Equal("anim_walk", leader.WalkAnimation);
        foreach (var f in followers) Assert.InRange(f.WalkLocalFrame, 0f, 37.999f);
        var f0 = followers[0];
        var frame = f0.WalkFrame;
        var expectedDx = -(walk.GroundX[frame + 1] - walk.GroundX[frame]) * walk.PixelsPerUnit * (f0.WalkRateFps / 100f);
        var x0 = f0.X;
        host.Advance(); ActorSimulation.Step(f0, host);
        Assert.Equal(x0 + expectedDx, f0.X, 4);
        Assert.NotEqual(-f0.Speed, expectedDx, 4);
    }

    [Fact]
    public void A09_BobsledBurn_AllFour300Ticks_ThenBobsledDie_NoDuplicateLootOrAsh()
    {
        var (host, leader, followers) = Team(0x921u);
        var team = new[] { leader }.Concat(followers).ToArray();
        host.LootRequests.Clear(); host.Events.Clear();
        Assert.True(ActorSimulation.ApplyBurn(leader, host));
        Assert.All(team, a =>
        {
            Assert.Equal((int)BobsledPhase.Burned, a.BobsledState);
            Assert.True(a.IsBobsledBurned); Assert.False(a.IsAlive); Assert.False(a.RemoveRequested);
            Assert.Equal(300, a.BobsledPhaseCounter); Assert.False(a.AshDeathStarted);
        });
        Assert.Equal(team.Select(a => a.Handle).OrderBy(x => x), host.LootRequests.Select(x => x.Handle).OrderBy(x => x));
        Assert.All(host.LootRequests, r => Assert.Equal(ZombieLootReason.BobsledBurn, r.Reason));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
        for (var i = 0; i < 299; i++)
        {
            host.Advance();
            foreach (var a in team) ActorSimulation.Step(a, host);
            Assert.All(team, a => { Assert.False(a.RemoveRequested); Assert.Equal(299 - i, a.BobsledPhaseCounter); });
        }
        host.Advance();
        foreach (var a in team) ActorSimulation.Step(a, host);
        Assert.All(team, a => { Assert.True(a.RemoveRequested); Assert.False(a.IsAlive); Assert.False(a.IsBobsledBurned); });
        Assert.Equal(4, host.LootRequests.Count);
        Assert.Equal(4, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
    }

    [Fact]
    public void A09_BobsledDie_FromDieWithLoot_KillsWholeTeam_OnlyOriginalDropsLoot()
    {
        var (host, leader, followers) = Team(0x922u);
        host.LootRequests.Clear(); host.Events.Clear();
        Assert.True(ActorSimulation.DieWithLoot(leader, host));
        Assert.All(new[] { leader }.Concat(followers), a => { Assert.True(a.RemoveRequested); Assert.False(a.IsAlive); });
        Assert.Single(host.LootRequests); Assert.Equal(leader.Handle, host.LootRequests[0].Handle);
        Assert.Equal(4, host.Events.Count(e => e.Type == ActorEventType.Died));
    }

    // ------------------------------------------------------------------ A-13/14/15
    [Fact]
    public void A13_FireResistance_IsDataShieldState_FireballFlagsAndSplashGate()
    {
        var host = new TestHost(0xA13u);
        var z01 = SpawnZombie(host, "Z_01", 600f, 1, 200);
        var z13 = SpawnZombie(host, "Z_13", 600f, 1, 201);
        Assert.False(z01.IsFireResistant); Assert.True(z13.IsFireResistant);
        z01.ShieldHealth = 100; z01.ShieldMaxHealth = 100; z01.ShieldType = 1; Assert.True(z01.IsFireResistant);
        z01.ShieldType = 3; Assert.True(z01.IsFireResistant);
        z01.ShieldType = 2; Assert.False(z01.IsFireResistant);
        z01.ShieldHealth = 0; Assert.False(z01.IsFireResistant);
        Assert.False(FirePeaProjectile.IsSplashDamageFor(true)); Assert.True(FirePeaProjectile.IsSplashDamageFor(false));
        Assert.Equal(DamageFlags.None, FirePeaProjectile.DamageFlagsFor(true));
        Assert.Equal(DamageFlags.HitsShieldAndBody, FirePeaProjectile.DamageFlagsFor(false));
    }

    [Fact]
    public void A14_ApplyChill_CanBeChilledGate_ZamboniAndSledTeam_AllowedNormal()
    {
        var host = new TestHost(0xA14u);
        var z01 = SpawnZombie(host, "Z_01", 600f, 1, 200);
        var z13 = SpawnZombie(host, "Z_13", 600f, 1, 201);
        var z14 = SpawnZombie(host, "Z_14", 700f, 4, 202);
        Assert.True(ActorSimulation.ApplyChill(z01, 1000, 0.4f));
        Assert.Equal(1000, z01.ChilledTicks);
        Assert.False(ActorSimulation.ApplyChill(z13, 1000, 0.4f)); Assert.Equal(0, z13.ChilledTicks);
        Assert.True(z14.IsBobsledTeamWithSled);
        Assert.False(ActorSimulation.ApplyChill(z14, 1000, 0.4f)); Assert.Equal(0, z14.ChilledTicks);
        Assert.False(IceTrapRules.CanBeFrozen(z13));
        z14.BobsledState = (int)BobsledPhase.Crashing; z14.Phase = ActorPhase.SledCrashing; z14.BobsledSlot = 0;
        Assert.False(IceTrapRules.CanBeFrozen(z14));
        z14.BobsledState = (int)BobsledPhase.Walkers; z14.BobsledSlot = -1; z14.Phase = ActorPhase.Walking;
        Assert.True(IceTrapRules.CanBeFrozen(z14));
    }

    [Fact]
    public void A15_Threepeater_Blink_ConsumesExactlyPreRoll_ThenRand3_AndSelectsHeadClip()
    {
        var host = new TestHost(0xA15u);
        var plant = SpawnPlant(host, "P_19", 200f, 2, 100);
        var blink = plant.PlantBlink!;
        Assert.NotNull(blink); Assert.Equal(3, blink.Definition.ClipRoll);
        blink.Countdown = 1;
        var rng = host.Rng.Clone();
        host.Advance();
        PlantBlinkRules.Tick(plant, host);
        var expectedDelay = 400 + rng.NextBelow(400);
        var hit = rng.NextBelow(3);
        Assert.Equal(expectedDelay, blink.Countdown);
        Assert.True(blink.Active);
        Assert.Equal("anim_blink" + (hit + 1), blink.ActiveAnimation);
        Assert.Equal(3, blink.ActiveFrames);
        Assert.Equal(rng.StateHash(), host.Rng.StateHash());
        var layer = plant.Definition.Reanim!.AttachmentLayers[hit];
        Assert.Equal(blink.ActiveAnimation, layer.BlinkAnimation);
        Assert.Equal("anim_face" + (hit + 1), layer.FaceTrack);
    }
}
