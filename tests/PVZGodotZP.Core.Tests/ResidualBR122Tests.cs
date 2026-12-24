using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r122 approximation-followup controlled 100Hz tick regressions:</summary>
/// <summary>  B-01 edge: ordinary CheckForPool PoolSplash is a real SplashRequest (updated in ResidualAR118Tests).</summary>
/// <summary>  A-04 residual: Hypno-charmed Snorkel in the pool attacks opposing zombies (FindZombieTarget).</summary>
/// <summary>  ApplyBurn in mInPool / phase list => immediate DieWithLoot, no charred/RNG/AshDeath.</summary>
/// <summary>  TangleKelp PoolSplash on a Snorkel in SNORKEL_WALKING_IN_POOL uses the (-37,+8) offset.</summary>
/// <summary>  CoinLootRules.CanDropLoot: finished-adventure replays (1-x) drop loot again.</summary>
public class ResidualBR122Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class Host : NullActorHost, IActorHost
    {
        public readonly List<ActorInstance> Plants = new();
        public Host(uint seed = 0x122u, TerrainKind terrain = TerrainKind.Day) : base(seed) { Terrain = terrain; }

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
    }

    private static ActorInstance SpawnPlant(Host host, string id, float x, int row, long handle = 100)
    {
        var p = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, host.GetRowY(row), row, 2, true, host);
        host.Plants.Add(p);
        return p;
    }

    private static ActorInstance SpawnZombie(Host host, string id, float x, int row, long handle = 200)
    {
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
        host.Zombies.Add(z);
        return z;
    }

    private static void Step(Host host, params ActorInstance[] actors)
    {
        host.Advance();
        foreach (var a in actors) ActorSimulation.Step(a, host);
    }

    private static int Count<T>(IEnumerable<T> items, Func<T, bool> predicate) => items.Count(predicate);

    // ------------------------------------------------------------------ A-04 residual
    [Fact]
    public void A04b_CharmedSnorkelInPool_FindsAndEatsOpposingZombie_ThenStopsWhenRivalDies()
    {
        var host = new Host(0x1221u, TerrainKind.Pool);
        var sn = SpawnZombie(host, "Z_12", 320f, 2, 200);
        // Charmed Snorkel swimming in the pool: source PHASE_SNORKEL_WALKING_IN_POOL.
        sn.SnorkelPhase = SnorkelPhase.WalkingInPool; sn.InPool = true; sn.Phase = ActorPhase.Submerged;
        sn.ComponentOwnsWalk = true; sn.Altitude = -40f;
        Assert.True(ActorSimulation.StartMindControlled(sn, host));
        sn.Speed = 0.3f;
        var rival = SpawnZombie(host, "Z_01", 360f, 2, 201); // body [396,438] overlaps mirrored attack [390,445]
        var rivalHp0 = rival.Health;
        Assert.False(rival.MindControlled);
        Assert.True(((IActorHost)host).TryGetZombieFoodTarget(sn, out var found) && found.Handle == rival.Handle);
        Step(host, sn);
        Assert.Equal(SnorkelPhase.UpToEat, sn.SnorkelPhase);
        Assert.Equal(ActorPhase.Attacking, sn.Phase);
        Assert.True(sn.IsEating);
        // Source CheckIfPreyCaught 6866-6880: EatZombie on the same 4-tick (8 chilled) beat, 4
        // damage BypassShield|DoesntCauseFlash (flags 9) while rising and while eating in pool.
        for (var i = 0; i < 6; i++) Step(host, sn);
        var dealt = rivalHp0 - rival.Health;
        Assert.True(dealt >= 4 && dealt % 4 == 0, $"rival must take 4-damage EatZombie bites, dealt={dealt}");
        // Continue until UpToEat -> EatingInPool, then until the rival is dead.
        var guard = 0;
        while (sn.SnorkelPhase == SnorkelPhase.UpToEat && guard++ < 200) Step(host, sn);
        Assert.Equal(SnorkelPhase.EatingInPool, sn.SnorkelPhase);
        while (rival.IsAlive && guard++ < 1000) Step(host, sn);
        Assert.False(rival.IsAlive);
        // No opposing zombie: source stops eating -> DOWN_FROM_EAT reverse anim_uptoeat.
        Step(host, sn);
        Assert.Equal(SnorkelPhase.DownFromEat, sn.SnorkelPhase);
        Assert.False(sn.IsEating);
    }

    [Fact]
    public void A04b_CharmedSnorkelInPool_WithOnlyPlantTarget_SwimsBackwards_NoPlantBite()
    {
        var host = new Host(0x1222u, TerrainKind.Pool);
        var plant = SpawnPlant(host, "P_01", 330f, 2, 100);
        var sn = SpawnZombie(host, "Z_12", 320f, 2, 200);
        sn.SnorkelPhase = SnorkelPhase.WalkingInPool; sn.InPool = true; sn.Phase = ActorPhase.Submerged;
        sn.ComponentOwnsWalk = true; sn.Altitude = -40f;
        Assert.True(ActorSimulation.StartMindControlled(sn, host));
        sn.Speed = 0.3f;
        var x0 = sn.X; var hp0 = plant.Health;
        for (var i = 0; i < 20; i++) Step(host, sn);
        Assert.Equal(SnorkelPhase.WalkingInPool, sn.SnorkelPhase);
        Assert.Equal(x0 + 6f, sn.X, 3); // 20 x 0.3 rightwards (charmed walks backwards)
        Assert.Equal(hp0, plant.Health);
    }

    // ------------------------------------------------------------------ ApplyBurn 8694-8711
    private static (ActorInstance Actor, Host Host) PoolBurnFixture(string actorId, uint seed, long handle = 200)
    {
        var host = new Host(seed, TerrainKind.Pool);
        var z = SpawnZombie(host, actorId, 320f, 2, handle);
        return (z, host);
    }

    private static void AssertBurnIsImmediateDieWithLoot(ActorInstance z, Host host)
    {
        var rngBefore = host.Rng.StateHash();
        host.Events.Clear(); host.Cues.Clear(); host.LootRequests.Clear(); host.DamageRequests.Clear();
        var handled = ActorSimulation.ApplyBurn(z, host, DamageKind.Explosion);
        Assert.True(handled);
        Assert.True(z.RemoveRequested); Assert.False(z.IsAlive); Assert.Equal(0, z.Health);
        Assert.Equal(rngBefore, host.Rng.StateHash()); // no RandRangeFloat(0.9,1.1) charred roll
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Damaged);
        Assert.Contains(host.LootRequests, l => l.Handle == z.Handle && l.Reason == ZombieLootReason.DieWithLoot);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == z.Handle);
    }

    [Fact]
    public void ApplyBurn_InPoolOrdinaryZombie_ImmediateDieWithLoot_NoCharredNoRng()
    {
        var (z, host) = PoolBurnFixture("Z_01", 0x1223u);
        z.InPool = true; z.Altitude = -40f;
        AssertBurnIsImmediateDieWithLoot(z, host);
        // Control: the same actor out of the pool takes the charred branch (RNG draw + AshDeath).
        var (c, hostC) = PoolBurnFixture("Z_01", 0x1224u, 300);
        var rng0 = hostC.Rng.StateHash();
        Assert.True(ActorSimulation.ApplyBurn(c, hostC, DamageKind.Explosion));
        Assert.NotEqual(rng0, hostC.Rng.StateHash());
        Assert.Contains(hostC.Events, e => e.Type == ActorEventType.AshDeath);
        Assert.Contains(hostC.LootRequests, l => l.Reason == ZombieLootReason.AshDeath);
    }

    [Fact]
    public void ApplyBurn_SnorkelPoolPhases_ImmediateDieWithLoot_NoCharredNoRng()
    {
        foreach (var phase in new[] { SnorkelPhase.WalkingInPool, SnorkelPhase.UpToEat, SnorkelPhase.EatingInPool, SnorkelPhase.DownFromEat })
        {
            var (z, host) = PoolBurnFixture("Z_12", 0x1225u);
            z.SnorkelPhase = phase; z.InPool = true; z.Altitude = -40f;
            z.Phase = phase is SnorkelPhase.UpToEat or SnorkelPhase.EatingInPool ? ActorPhase.Attacking : ActorPhase.Submerged;
            AssertBurnIsImmediateDieWithLoot(z, host);
        }
        // PHASE_SNORKEL_INTO_POOL is in the source phase list even though mInPool is still false.
        var (into, hostInto) = PoolBurnFixture("Z_12", 0x1226u);
        into.SnorkelPhase = SnorkelPhase.IntoPool; into.InPool = false; into.Phase = ActorPhase.EnteringPool;
        AssertBurnIsImmediateDieWithLoot(into, hostInto);
    }

    [Fact]
    public void ApplyBurn_DolphinPoolPhases_AndVaultAndGraveRise_ImmediateDieWithLoot()
    {
        foreach (var phase in new[] { DolphinRiderPhase.IntoPool, DolphinRiderPhase.Riding, DolphinRiderPhase.InJump })
        {
            var (z, host) = PoolBurnFixture("Z_15", 0x1227u);
            z.DolphinPhase = phase;
            z.Phase = phase switch
            {
                DolphinRiderPhase.IntoPool => ActorPhase.DolphinIntoPool,
                DolphinRiderPhase.Riding => ActorPhase.DolphinRiding,
                _ => ActorPhase.DolphinInJump,
            };
            z.InPool = phase != DolphinRiderPhase.IntoPool;
            AssertBurnIsImmediateDieWithLoot(z, host);
        }
        var (v, hostV) = PoolBurnFixture("Z_05", 0x1228u);
        v.Phase = ActorPhase.Vaulting;
        AssertBurnIsImmediateDieWithLoot(v, hostV);
        var (g, hostG) = PoolBurnFixture("Z_01", 0x1229u);
        g.BeginGraveRise(150);
        Assert.True(g.GraveRising && !g.InPool);
        AssertBurnIsImmediateDieWithLoot(g, hostG);
    }

    // ------------------------------------------------------------------ TangleKelp x Snorkel PoolSplash offsets
    [Fact]
    public void TangleKelp_GrabSnorkelWalkingInPool_PoolSplashUsesMinus37Plus8Offset()
    {
        var host = new Host(0x122Au, TerrainKind.Pool);
        var kelp = SpawnPlant(host, "P_20", 360f, 2, 100);
        var sn = SpawnZombie(host, "Z_12", 320f, 2, 200);
        sn.SnorkelPhase = SnorkelPhase.WalkingInPool; sn.InPool = true; sn.Phase = ActorPhase.Submerged;
        sn.ComponentOwnsWalk = true; sn.Altitude = 10f; sn.Speed = 0.3f;
        Step(host, kelp);
        Assert.Equal(TangleKelpComponent.StateGrabbing, kelp.State);
        Assert.Contains(host.SplashRequests, s =>
            Math.Abs(s.X - (sn.X - 14f)) < 0.01f && Math.Abs(s.Y - (sn.Y + 86f)) < 0.01f &&
            s.ZIndex == ActorRenderOrderRules.ZombieEffectZ(sn) && MathF.Abs(s.ScaleX - 0.8f) < 1e-4f && MathF.Abs(s.ScaleY - 0.8f) < 1e-4f);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "planting_pool" &&
            Math.Abs(e.X - (sn.X + 23f)) < 0.01f && Math.Abs(e.Y - (sn.Y + 128f)) < 0.01f && e.A == ActorRenderOrderRules.ZombieEffectZ(sn));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "pool_splash");
    }

    [Fact]
    public void TangleKelp_GrabOrdinaryPoolZombie_KeepsDefaultPlus23Plus78Splash()
    {
        var host = new Host(0x122Bu, TerrainKind.Pool);
        var kelp = SpawnPlant(host, "P_20", 360f, 2, 100);
        var z = SpawnZombie(host, "Z_01", 320f, 2, 200);
        z.InPool = true;
        Step(host, kelp);
        Assert.Equal(TangleKelpComponent.StateGrabbing, kelp.State);
        Assert.Contains(host.SplashRequests, s =>
            Math.Abs(s.X - (z.X + 23f)) < 0.01f && Math.Abs(s.Y - (z.Y + 78f)) < 0.01f && s.ZIndex == ActorRenderOrderRules.ZombieEffectZ(z));
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "planting_pool" &&
            Math.Abs(e.X - (z.X + 60f)) < 0.01f && Math.Abs(e.Y - (z.Y + 120f)) < 0.01f && e.A == ActorRenderOrderRules.ZombieEffectZ(z));
    }

    // ------------------------------------------------------------------ B-09 residual: grabbed Dolphin movement
    [Fact]
    public void B09b_GrabbedDolphinRiding_KeepsMovingAndClip_ButSkipsExitAndJump()
    {
        var host = new Host(0x122Cu, TerrainKind.Pool);
        var z = SpawnZombie(host, "Z_15", 300f, 2, 200);
        z.DolphinPhase = DolphinRiderPhase.Riding; z.Phase = ActorPhase.DolphinRiding;
        z.InPool = true; z.ComponentOwnsWalk = true; z.Altitude = 0f; z.Speed = 0.4f;
        z.DolphinAnimFrameCount = 10; z.DolphinAnimRateFps = 12f; z.DolphinAnimLoop = true;
        z.DolphinAnimTime = 0f; z.DolphinAnimLastTime = -1f; z.DolphinLoopCount = 0;
        // A plant in vault range must NOT start the jump while grabbed.
        SpawnPlant(host, "P_01", 250f, 2, 100);
        z.TangleKelpGrabberHandle = 999; // IsTangleKelpTarget (live TangleKelp lock)
        var x0 = z.X;
        Step(host, z);
        Assert.Equal(x0 - 0.4f, z.X, 3); // source UpdateZombieWalking RIDING mVelX branch
        Assert.Equal(0.012f, z.DolphinAnimTime, 4); // UpdateReanim still advances the ride clip
        Assert.Equal(DolphinRiderPhase.Riding, z.DolphinPhase);
        Assert.Equal(ActorPhase.DolphinRiding, z.Phase);
        Assert.Equal(0, z.DolphinJumpCounter);
        // chilled: mVelX * CHILLED_SPEED_FACTOR
        z.ChilledTicks = 1000;
        var frozenFactor = z.ChillSpeedFactor;
        var x1 = z.X;
        Step(host, z);
        Assert.Equal(x1 - 0.4f * frozenFactor, z.X, 3);
        // Without the grab the phase machine runs again (a plant in range starts the jump).
        z.ChilledTicks = 0; z.TangleKelpGrabberHandle = 0;
        Step(host, z);
        Assert.Equal(DolphinRiderPhase.InJump, z.DolphinPhase);
    }

    [Fact]
    public void B09b_GrabbedWalker_DoesNotAcquireRivalZombieFoodTarget()
    {
        var host = new Host(0x122Du, TerrainKind.Day);
        var z = SpawnZombie(host, "Z_01", 300f, 0, 200);
        var rival = SpawnZombie(host, "Z_01", 305f, 0, 201); // mirrored body [347,389] overlaps z attack [320,370] by 23
        Assert.True(ActorSimulation.StartMindControlled(rival, host));
        Assert.True(((IActorHost)host).TryGetZombieFoodTarget(z, out var t) && t.Handle == rival.Handle);
        z.TangleKelpGrabberHandle = 999; // grabbed: CheckIfPreyCaught 6860 returns before any query
        for (var i = 0; i < 80; i++) { Step(host, z); z.X = 300f; } // hold X so overlap stays valid
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.True(z.Health > 0);
        z.TangleKelpGrabberHandle = 0;
        var guard = 0;
        while (z.Phase == ActorPhase.Walking && guard++ < 120) { Step(host, z); z.X = 300f; }
        Assert.Equal(ActorPhase.Attacking, z.Phase);
    }

    // ------------------------------------------------------------------ CoinDropEnabled dynamic gate
    [Fact]
    public void CoinLootRules_FirstTimeAdventureVsFinishedAdventure()
    {
        Assert.False(CoinLootRules.CanDropLoot(false, false)); // 1-x first play-through: off
        Assert.True(CoinLootRules.CanDropLoot(true, false));   // 2-1 onward
        Assert.True(CoinLootRules.CanDropLoot(false, true));   // finished adventure: 1-x replay
        Assert.True(CoinLootRules.CanDropLoot(true, true));
    }
}
