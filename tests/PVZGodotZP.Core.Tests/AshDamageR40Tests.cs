using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r40 ash/burn damage contract, verified against the local 1.0.0.1051 binary:
/// Zombie::ApplyBurn FUN_00532b70 compares BODY health with 0x708 (1800):
/// mBodyHealth >= 1800 (or boss type 0x19) -> TakeDamage(1800, flags 0x12) only;
/// body &lt; 1800 -> charred death that ignores shield/helmet health entirely. The source
/// has no 4000 threshold (4000 is the Wall-nut's health); the 4000 claim was withdrawn.
/// </summary>
public class AshDamageR40Tests
{
    private const DamageFlags Source0x12 = DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody;

    private static ActorInstance Spawn(ActorCatalog catalog, string id, IActorHost host, long handle, int health = 0)
    {
        var definition = catalog.Get(id);
        if (health > 0)
            definition.Health = health;
        // Row 2 mPosY is now the source value 250; stage-1 spawn overwrites explicit Y by contract.
        return ActorSimulation.Spawn(catalog, definition, handle, 640f, host.GetZombieRowY(640f, 2), 2, 0, true, host);
    }

    [Fact]
    public void BurnDefinition_DefaultsMatchLocalSource1800_Not4000()
    {
        var burn = BurnDefinition.Default;
        Assert.Equal(1800, burn.Threshold);
        Assert.Equal(1800, burn.Damage);
        Assert.Equal(Source0x12, burn.Flags);
        Assert.Equal(18, (int)burn.Flags);
        Assert.False(burn.Flags.HasFlag(DamageFlags.Burn));
        Assert.Equal(16, (int)DamageFlags.DoesntLeaveBody);
        Assert.Equal(128, (int)DamageFlags.Burn);
        Assert.Equal("Zombie_charred", burn.Reanim);
        Assert.Equal("anim_crumble", burn.Animation);
        Assert.Equal(7f, burn.OffsetX);
        Assert.Equal(-2f, burn.OffsetY);
        Assert.Equal(0.9f, burn.RateMin);
        Assert.Equal(1.1f, burn.RateMax);
        // actors.json omits "burn" -> the generic default is used for every zombie.
        var catalog = ActorCatalog.LoadEmbedded();
        Assert.Null(catalog.Get("Z_01").Burn);
        Assert.Null(catalog.Get("Z_24").Burn);
    }

    [Theory]
    [InlineData("Z_01", 0, 0)]      // ordinary zombie
    [InlineData("Z_02", 370, 0)]    // Conehead helmet
    [InlineData("Z_03", 1100, 0)]   // Buckethead helmet
    [InlineData("Z_07", 0, 1100)]   // Screen-door shield
    public void ApplyBurn_BodyBelow1800_CharredDeath_IgnoresArmorAndNormalDeath(string id, int helmet, int shield)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x401u);
        var actor = Spawn(catalog, id, host, 401);
        Assert.Equal((270, helmet, shield), (actor.Health, actor.HelmetHealth, actor.ShieldHealth));
        var eventsBefore = host.Events.Count;

        // Generic area-damage flag route: Damage 1800 + DamageFlags.Burn.
        var died = ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host, DamageFlags.Burn);

        Assert.True(died);
        Assert.True(actor.AshDeathStarted);
        Assert.False(actor.DeathStarted);
        Assert.False(actor.MowerSquashStarted);
        Assert.False(actor.IsAlive);
        Assert.Equal(0, actor.Health);
        Assert.True(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.InRange(actor.AshRateFactor, 0.9f, 1.1f);
        // Armor is never read nor reduced on the charred branch.
        Assert.Equal((helmet, shield), (actor.HelmetHealth, actor.ShieldHealth));

        var added = host.Events.Skip(eventsBefore).ToArray();
        var ash = Assert.Single(added, e => e.Type == ActorEventType.AshDeath);
        Assert.Equal(actor.Handle, ash.ActorHandle);
        Assert.Equal((int)MathF.Round(actor.AshRateFactor * 1000f), ash.A);
        // r42: AshDeath carries the charred world anchor = State + visualRootOffset(15,-8) + burn(7,-2).
        Assert.Equal(640f + 15f + 7f, ash.X, 3);
        // r119: mPosY=Zombie::GetPosYBasedOnRow at day row2 = 250 (not the old rowTop-40=240).
        Assert.Equal(250f - 8f - 2f, ash.Y, 3);
        Assert.Equal((int)DamageFlags.Burn, ash.Flags);
        Assert.Single(added, e => e.Type == ActorEventType.Damaged);
        Assert.Single(added, e => e.Type == ActorEventType.Died);
        Assert.DoesNotContain(added, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);
        Assert.DoesNotContain(added, e => e.Type == ActorEventType.Removed);
    }

    [Fact]
    public void ApplyBurn_HugeArmor_Above4000_DoesNotProtectFromCharredThreshold()
    {
        // arbitrary armor values (both > 4000) never enter the ApplyBurn body check
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x402u);
        var cone = Spawn(catalog, "Z_02", host, 402);
        cone.HelmetHealth = 5000;
        cone.HelmetMaxHealth = 5000;
        Assert.True(ActorSimulation.ApplyDamage(cone, 1800, DamageKind.Explosion, host, DamageFlags.Burn));
        Assert.True(cone.AshDeathStarted);
        Assert.Equal((5000, 5000), (cone.HelmetHealth, cone.HelmetMaxHealth));
        Assert.Equal(0, cone.Health);

        var host2 = new NullActorHost(0x403u);
        var bucket = Spawn(catalog, "Z_03", host2, 403);
        bucket.HelmetHealth = 4001;
        bucket.HelmetMaxHealth = 4001;
        Assert.True(ActorSimulation.ApplyDamage(bucket, 1800, DamageKind.Explosion, host2, DamageFlags.Burn));
        Assert.True(bucket.AshDeathStarted);
        Assert.Equal(4001, bucket.HelmetHealth);

        var host3 = new NullActorHost(0x404u);
        var door = Spawn(catalog, "Z_07", host3, 404);
        door.ShieldHealth = 5000;
        door.ShieldMaxHealth = 5000;
        Assert.True(ActorSimulation.ApplyDamage(door, 1800, DamageKind.Explosion, host3, DamageFlags.Burn));
        Assert.True(door.AshDeathStarted);
        Assert.Equal((5000, 5000), (door.ShieldHealth, door.ShieldMaxHealth));
        Assert.Equal(0, door.Health);
        Assert.True(door.AshDeathStarted);

        // body 1799 with both shield and helmet > 4000 still charred (body-only threshold)
        var host4 = new NullActorHost(0x405u);
        var both = Spawn(catalog, "Z_02", host4, 405, health: 1799);
        both.HelmetHealth = 4500; both.HelmetMaxHealth = 4500;
        both.ShieldHealth = 4500; both.ShieldMaxHealth = 4500;
        Assert.True(ActorSimulation.ApplyDamage(both, 1800, DamageKind.Explosion, host4, DamageFlags.Burn));
        Assert.True(both.AshDeathStarted);
        Assert.Equal((4500, 4500, 0), (both.HelmetHealth, both.ShieldHealth, both.Health));
    }

    [Fact]
    public void ApplyBurn_ThresholdBoundary_1799Charred_1800PlainDamage_1801Survives()
    {
        // 1799 < 1800 -> charred branch
        var catalog = ActorCatalog.LoadEmbedded();
        var hostLow = new NullActorHost(0x410u);
        var low = Spawn(catalog, "Z_01", hostLow, 410, health: 1799);
        Assert.True(ActorSimulation.ApplyDamage(low, 1800, DamageKind.Explosion, hostLow, DamageFlags.Burn));
        Assert.True(low.AshDeathStarted);
        Assert.False(low.DeathStarted);
        Assert.Equal(0, low.Health);
        Assert.Contains(hostLow.Events, e => e.Type == ActorEventType.AshDeath);

        // 1800 >= 1800 -> TakeDamage(1800, 0x12) only. Lethal 0x12 removes the body without
        // a normal death clip (DAMAGE_DOESNT_LEAVE_BODY) and never uses the charred reanim.
        var hostEdge = new NullActorHost(0x411u);
        var edge = Spawn(catalog, "Z_01", hostEdge, 411, health: 1800);
        var edgeEvents = hostEdge.Events.Count;
        var hashBefore = hostEdge.Rng.StateHash();
        Assert.True(ActorSimulation.ApplyDamage(edge, 1800, DamageKind.Explosion, hostEdge, DamageFlags.Burn));
        Assert.False(edge.AshDeathStarted);
        Assert.False(edge.DeathStarted);
        Assert.True(edge.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, edge.Phase);
        Assert.Equal(0, edge.Health);
        Assert.Equal(hashBefore, hostEdge.Rng.StateHash()); // no charred rate roll
        var edgeAdded = hostEdge.Events.Skip(edgeEvents).ToArray();
        var edgeDamaged = Assert.Single(edgeAdded, e => e.Type == ActorEventType.Damaged);
        Assert.Equal(1800, edgeDamaged.A);
        Assert.Equal(0, edgeDamaged.B);
        Assert.Equal((int)Source0x12, edgeDamaged.Flags);
        Assert.Single(edgeAdded, e => e.Type == ActorEventType.Died);
        Assert.DoesNotContain(edgeAdded, e => e.Type == ActorEventType.AshDeath);
        Assert.DoesNotContain(edgeAdded, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);

        // 1801 -> survives with 1 HP, no charred, no death
        var hostHigh = new NullActorHost(0x412u);
        var high = Spawn(catalog, "Z_01", hostHigh, 412, health: 1801);
        var highEvents = hostHigh.Events.Count;
        var highHash = hostHigh.Rng.StateHash();
        Assert.False(ActorSimulation.ApplyDamage(high, 1800, DamageKind.Explosion, hostHigh, DamageFlags.Burn));
        Assert.Equal(1, high.Health);
        Assert.True(high.IsAlive);
        Assert.False(high.AshDeathStarted);
        Assert.False(high.DeathStarted);
        Assert.False(high.RemoveRequested);
        Assert.Equal(highHash, hostHigh.Rng.StateHash());
        var highAdded = hostHigh.Events.Skip(highEvents).ToArray();
        var highDamaged = Assert.Single(highAdded, e => e.Type == ActorEventType.Damaged);
        Assert.Equal((1800, 1, (int)Source0x12), (highDamaged.A, highDamaged.B, highDamaged.Flags));
        Assert.DoesNotContain(highAdded, e => e.Type is ActorEventType.Died or ActorEventType.AshDeath);
    }

    [Fact]
    public void ApplyBurn_Gargantuar3000_SurvivesAt1200_NotCharred_NoRngDraw()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x420u);
        var garg = Spawn(catalog, "Z_24", host, 420);
        Assert.Equal(3000, garg.Health);
        var eventsBefore = host.Events.Count;
        var hashBefore = host.Rng.StateHash();

        Assert.False(ActorSimulation.ApplyDamage(garg, 1800, DamageKind.Explosion, host, DamageFlags.Burn));

        Assert.Equal(1200, garg.Health);
        Assert.Equal(1200, garg.BodyHealth);
        Assert.True(garg.IsAlive);
        Assert.False(garg.AshDeathStarted);
        Assert.False(garg.DeathStarted);
        Assert.False(garg.RemoveRequested);
        Assert.Equal(hashBefore, host.Rng.StateHash()); // high-body branch does not roll the charred rate
        var added = host.Events.Skip(eventsBefore).ToArray();
        var damaged = Assert.Single(added, e => e.Type == ActorEventType.Damaged);
        Assert.Equal((1800, 1200, (int)DamageKind.Explosion, (int)Source0x12),
            (damaged.A, damaged.B, damaged.C, damaged.Flags));
        Assert.DoesNotContain(added, e => e.Type is ActorEventType.Died or ActorEventType.AshDeath);
        // No normal death is started either: the 3000-HP body merely took 1800 damage.
        Assert.NotEqual(ActorPhase.Dying, garg.Phase);
        Assert.NotEqual(ActorPhase.Dead, garg.Phase);
    }

    [Fact]
    public void ApplyBurn_Body4000WithShield5000_Takes1800ThroughShieldAndBody_NoFalseKill()
    {
        // The 0x12 TakeDamage flags include HitsShieldAndBody: shield loses 1800 and the body
        // also loses 1800. Body 4000 remains alive at 2200 (>= threshold is never charred).
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x421u);
        var big = Spawn(catalog, "Z_01", host, 421, health: 4000);
        big.ShieldHealth = 5000; big.ShieldMaxHealth = 5000;
        var hashBefore = host.Rng.StateHash();

        Assert.False(ActorSimulation.ApplyDamage(big, 1800, DamageKind.Explosion, host, DamageFlags.Burn));

        Assert.Equal(2200, big.Health);
        Assert.Equal(3200, big.ShieldHealth);
        Assert.True(big.IsAlive);
        Assert.False(big.AshDeathStarted);
        Assert.False(big.DeathStarted);
        Assert.Equal(hashBefore, host.Rng.StateHash());
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.Died or ActorEventType.AshDeath);
    }

    [Fact]
    public void ApplyBurn_HighBodyBranch_ShieldRoutingIsHitsShieldAndBody()
    {
        // Body 1801, shield 1100: shield absorbs 1100, HitsShieldAndBody resets the full 1800
        // for helmet/body -> body 1801-1800 = 1, alive; shield 0. If plain overflow (no reset)
        // were used the body would only lose 700 and stay at 1101 — this pins the 0x12 routing.
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x422u);
        var actor = Spawn(catalog, "Z_07", host, 422, health: 1801);
        Assert.False(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host, DamageFlags.Burn));
        Assert.Equal(1, actor.Health);
        Assert.Equal(0, actor.ShieldHealth);
        Assert.True(actor.IsAlive);
        Assert.False(actor.AshDeathStarted);
    }

    [Fact]
    public void ApplyBurn_CharredRateRoll_ConsumesExactlyOneSharedRngDraw()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x430u);
        var actor = Spawn(catalog, "Z_01", host, 430);
        // Spawn itself may draw from the shared stream (variant/speed rolls). A twin host that
        // performs the identical Spawn ends in the same RNG state; exactly one further draw is
        // the charred mAnimRate *= RandRangeFloat(0.9, 1.1).
        var twinHost = new NullActorHost(0x430u);
        Spawn(catalog, "Z_01", twinHost, 431);
        Assert.Equal(twinHost.Rng.StateHash(), host.Rng.StateHash());
        var expectedRate = 0.9f + (float)twinHost.Rng.NextFloatRange(0.2);
        var expectedRng = twinHost.Rng;

        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host, DamageFlags.Burn));

        Assert.Equal(expectedRate, actor.AshRateFactor, 6);
        Assert.Equal(expectedRng.StateHash(), host.Rng.StateHash());
        var ash = Assert.Single(host.Events, e => e.Type == ActorEventType.AshDeath);
        Assert.Equal((int)MathF.Round(expectedRate * 1000f), ash.A);

        // Already charred: a second ApplyBurn is the original "phase==2 -> return" no-op.
        var eventsAtDeath = host.Events.Count;
        var hashAtDeath = host.Rng.StateHash();
        Assert.False(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host, DamageFlags.Burn));
        Assert.False(ActorSimulation.ApplyBurn(actor, host));
        Assert.Equal(eventsAtDeath, host.Events.Count);
        Assert.Equal(hashAtDeath, host.Rng.StateHash());
    }

    [Fact]
    public void ApplyBurn_NonBurnExplosion_StillUsesNormalDeath_NeverCharred()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x431u);
        var actor = Spawn(catalog, "Z_01", host, 431);
        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host));
        Assert.False(actor.AshDeathStarted);
        Assert.True(actor.DeathStarted);
        Assert.Contains(actor.DeathAnimation, new[] { "anim_death", "anim_death2" });
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
        // Normal exposion does consume the normal death rolls; death anim is held for fading.
        Assert.False(actor.RemoveRequested);
    }

    [Fact]
    public void ApplyBurn_PlantsAndDeadTargets_AreNoOps()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x432u);
        var plant = ActorSimulation.Spawn(catalog, catalog.Get("P_01"), 432, 200f, 300f, 2, 2, true, host);
        var plantHealth = plant.Health;
        var eventsBefore = host.Events.Count;
        Assert.False(ActorSimulation.ApplyDamage(plant, 1800, DamageKind.Explosion, host, DamageFlags.Burn));
        Assert.Equal(plantHealth, plant.Health);
        Assert.True(plant.IsAlive);
        Assert.False(plant.AshDeathStarted);
        Assert.Equal(eventsBefore, host.Events.Count);
    }

    [Fact]
    public void BurnDefinition_PerActorThresholdAndDamage_AreConfigurable()
    {
        // Default remains 1800: Garg 3000 survives (covered above). With an opt-in override
        // threshold 4000 the same generic code charred-kills body 3000 (not hard-coded 1800).
        var catalog = ActorCatalog.LoadEmbedded();
        var def = catalog.Get("Z_24");
        def.Burn = new BurnDefinition { Threshold = 4000 };
        var host = new NullActorHost(0x440u);
        var garg = Spawn(catalog, "Z_24", host, 440);
        Assert.True(ActorSimulation.ApplyDamage(garg, 1800, DamageKind.Explosion, host, DamageFlags.Burn));
        Assert.True(garg.AshDeathStarted);
        Assert.False(garg.DeathStarted);
        Assert.Equal(0, garg.Health);

        // "body >= threshold" is inclusive: threshold exactly 3000 -> plain 1800 damage, survives.
        var catalog2 = ActorCatalog.LoadEmbedded();
        var def2 = catalog2.Get("Z_24");
        def2.Burn = new BurnDefinition { Threshold = 3000, Damage = 1000 };
        var host2 = new NullActorHost(0x441u);
        var garg2 = Spawn(catalog2, "Z_24", host2, 441);
        Assert.False(ActorSimulation.ApplyDamage(garg2, 1800, DamageKind.Explosion, host2, DamageFlags.Burn));
        Assert.False(garg2.AshDeathStarted);
        Assert.Equal(2000, garg2.Health);
        Assert.Equal(1000, Assert.Single(host2.Events, e => e.Type == ActorEventType.Damaged).A);
    }

    [Fact]
    public void FuseExplosion_BurnParameter_IsGenericData_CherryBombOptsIn()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var cherryFuse = catalog.Get("P_03").FindComponent("fuseExplosion");
        Assert.NotNull(cherryFuse);
        Assert.True(cherryFuse!.GetBool("burn", false)); // actors.json P_03 params.burn = true
        var mine = catalog.Get("P_05").FindComponent("proximityMine");
        Assert.NotNull(mine);
        Assert.False(mine!.GetBool("burn", false)); // original mine passes burn=false
        Assert.Equal(18, mine.GetInt("damageFlagsRaw", 0));
        Assert.Null(catalog.Get("P_01").FindComponent("fuseExplosion"));

        // Drive the real component: 99 ticks no explosion, tick 100 emits one burn ExplosionSpec.
        var host = new NullActorHost(0x450u);
        var plantDef = catalog.Get("P_03");
        var plant = ActorSimulation.Spawn(catalog, plantDef, 450, 300f, 200f, 2, 4, true, host);
        for (var i = 0; i < 99; i++)
            ActorSimulation.Step(plant, host);
        Assert.Empty(host.ExplosionSpecs);
        Assert.True(plant.IsAlive);
        ActorSimulation.Step(plant, host);
        var spec = Assert.Single(host.ExplosionSpecs);
        Assert.Equal(1800, spec.Damage);
        Assert.Equal(115f, spec.RadiusPixels);
        Assert.Equal(1, spec.RowSpan);
        Assert.Equal(2, spec.Row);
        Assert.Equal(340f, spec.CenterX);
        Assert.Equal(240f, spec.CenterY);
        Assert.Equal(DamageFlags.Burn, spec.Flags);
        Assert.True(plant.RemoveRequested);
    }

    [Fact]
    public void DoesntLeaveBodyFlag_OnPlainLethalHit_RemovesWithoutDeathTimeline()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(0x460u);
        var actor = Spawn(catalog, "Z_01", host, 460);
        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host, Source0x12));
        Assert.True(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.False(actor.DeathStarted);
        Assert.False(actor.AshDeathStarted);
        Assert.Equal(0, actor.Health);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Died);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);
    }
}
