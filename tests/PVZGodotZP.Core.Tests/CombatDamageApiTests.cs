using System;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// 1-5 Wall-nut Bowling shared combat API: normal-nut helmet-only route (Zombie::TakeHelmDamage,
/// cone 900 -> helmet 370 absorbed, 530 overflow discarded, body 270 untouched/alive),
/// fallback full damage for unarmored targets, generic armor flags and 90px/row±1 area filter.
/// </summary>
public class CombatDamageApiTests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, IActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 700f, 280f, 2, 0, true, host);

    [Fact]
    public void HelmetOnly_Conehead900_AbsorbsOnlyRemainingHelmet_DiscardsOverflow_DoesNotKill()
    {
        var host = new NullActorHost(101u);
        var cone = Spawn("Z_02", host, 11);
        Assert.Equal((370, 370, 270), (cone.HelmetHealth, cone.HelmetMaxHealth, cone.Health));
        Assert.True(cone.IsAlive);
        var eventsBefore = host.Events.Count;

        var absorbed = ActorSimulation.ApplyHelmetOnlyDamage(cone, 900, host);

        Assert.Equal(370, absorbed); // 900 - 370 = 530 overflow is discarded
        Assert.Equal(0, cone.HelmetHealth);
        Assert.Equal(370, cone.HelmetMaxHealth);
        Assert.Equal(270, cone.Health);
        Assert.Equal(270, cone.BodyHealth);
        Assert.True(cone.IsAlive);
        Assert.Equal(ActorPhase.Walking, cone.Phase);
        Assert.False(cone.DeathStarted);
        Assert.False(cone.ArmDropped);
        Assert.False(cone.HeadDropped);
        Assert.False(cone.RemoveRequested);

        var added = host.Events.Skip(eventsBefore).ToArray();
        var damaged = Assert.Single(added, e => e.Type == ActorEventType.Damaged);
        Assert.Equal(370, damaged.A);
        Assert.Equal(270, damaged.B);
        Assert.Equal((int)DamageFlags.HelmetOnly, damaged.Flags);
        Assert.DoesNotContain(added, e => e.Type == ActorEventType.Died);
        Assert.DoesNotContain(added, e => e.Type == ActorEventType.Removed);
        Assert.DoesNotContain(added, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);

        // No helmet left: another helmet-only hit is a no-op, not 900 body damage.
        var countAtZero = host.Events.Count;
        Assert.Equal(0, ActorSimulation.ApplyHelmetOnlyDamage(cone, 900, host));
        Assert.Equal(270, cone.Health);
        Assert.Equal(ActorPhase.Walking, cone.Phase);
        Assert.Equal(countAtZero, host.Events.Count);
        Assert.True(cone.IsAlive);

        // A later ordinary hit (the caller's no-helmet fallback) kills the 270 body normally.
        Assert.True(ActorSimulation.ApplyDamage(cone, 1800, DamageKind.Normal, host));
        Assert.Equal(0, cone.Health);
        Assert.False(cone.IsAlive);
        Assert.True(cone.DeathStarted);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died);
    }

    [Fact]
    public void BowlingNutCallerPattern_HelmetOnlyThenBodyFallback_WorksGenerically()
    {
        // Intended LevelRuntime bowling call shape (both methods on IActorCombatBridge):
        // if (combat.ApplyHelmetOnlyDamage(handle, 900) == 0)
        //     combat.ApplyDamageToActor(handle, 1800, DamageKind.Normal);
        static bool NutCollision(ActorInstance zombie, IActorHost host)
        {
            if (ActorSimulation.ApplyHelmetOnlyDamage(zombie, 900, host) > 0)
                return false; // helmet absorbed the nut; even overkill does not kill or reach body
            return ActorSimulation.ApplyDamage(zombie, 1800, DamageKind.Normal, host);
        }

        var hostCone = new NullActorHost(201u);
        var cone = Spawn("Z_02", hostCone, 21);
        Assert.False(NutCollision(cone, hostCone));
        Assert.Equal((0, 270), (cone.HelmetHealth, cone.Health));
        Assert.True(cone.IsAlive);
        // Second physical nut: no helmet -> 1800 body path -> dies.
        Assert.True(NutCollision(cone, hostCone));
        Assert.False(cone.IsAlive);
        Assert.Equal(0, cone.Health);

        // Buckethead: 1100 helmet takes 900 twice (900 then 200 absorbed), body stays 270;
        // only the third nut (no helmet) uses 1800 and kills the zombie.
        var hostBucket = new NullActorHost(202u);
        var bucket = Spawn("Z_03", hostBucket, 22);
        Assert.Equal((1100, 270), (bucket.HelmetHealth, bucket.Health));
        Assert.False(NutCollision(bucket, hostBucket));
        Assert.Equal((200, 270), (bucket.HelmetHealth, bucket.Health));
        Assert.True(bucket.IsAlive);
        Assert.False(NutCollision(bucket, hostBucket));
        Assert.Equal((0, 270), (bucket.HelmetHealth, bucket.Health));
        Assert.True(bucket.IsAlive);
        Assert.True(NutCollision(bucket, hostBucket));
        Assert.False(bucket.IsAlive);

        // Unarmored ordinary zombie: helmet-only is a no-op (0 absorbed), fallback 1800 kills.
        var hostPlain = new NullActorHost(203u);
        var plain = Spawn("Z_01", hostPlain, 23);
        Assert.True(NutCollision(plain, hostPlain)); // helmet-only returned 0 -> fallback 1800 killed
        Assert.False(plain.IsAlive);
        Assert.Equal(0, plain.Health);
    }

    [Fact]
    public void HelmetOnlyFlagOnGenericDamage_IsSamePath_AndShieldFlagsMirrorTakeDamage()
    {
        var host = new NullActorHost(301u);
        var bucket = Spawn("Z_03", host, 31);
        Assert.False(ActorSimulation.ApplyDamage(bucket, 900, DamageKind.Explosion, host, DamageFlags.HelmetOnly));
        Assert.Equal((200, 270), (bucket.HelmetHealth, bucket.Health));
        Assert.True(bucket.IsAlive);
        var helmetEvent = host.Events.Last(e => e.Type == ActorEventType.Damaged);
        Assert.Equal(900, helmetEvent.A); // ActorSimulation.ApplyHelmetOnlyDamage reports absorbed? see assert
        Assert.Equal((int)DamageFlags.HelmetOnly, helmetEvent.Flags);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Died);

        // No-helmet target: generic helmet-only flag is a no-op, not normal 900 body damage.
        var hostNoHelmet = new NullActorHost(302u);
        var plain = Spawn("Z_01", hostNoHelmet, 32);
        var before = hostNoHelmet.Events.Count;
        Assert.False(ActorSimulation.ApplyDamage(plain, 900, DamageKind.Normal, hostNoHelmet, DamageFlags.HelmetOnly));
        Assert.Equal(270, plain.Health);
        Assert.Equal(before, hostNoHelmet.Events.Count);
        Assert.True(plain.IsAlive);

        // Original TakeDamage bits: Z_07 SCREEN_DOOR has shield 1100, no helmet, body 270.
        var shieldHost = new NullActorHost(303u);
        var door = Spawn("Z_07", shieldHost, 33);
        Assert.Equal((1100, 0, 270), (door.ShieldHealth, door.HelmetHealth, door.Health));
        Assert.False(ActorSimulation.ApplyDamage(door, 100, DamageKind.Normal, shieldHost));
        Assert.Equal((1000, 270), (door.ShieldHealth, door.Health)); // normal: shield absorbs, body untouched
        Assert.Equal((int)DamageFlags.None, shieldHost.Events.Last(e => e.Type == ActorEventType.Damaged).Flags);

        var bypassHost = new NullActorHost(304u);
        var doorBypass = Spawn("Z_07", bypassHost, 34);
        Assert.False(ActorSimulation.ApplyDamage(doorBypass, 100, DamageKind.Normal, bypassHost, DamageFlags.BypassShield));
        Assert.Equal((1100, 170), (doorBypass.ShieldHealth, doorBypass.Health));
        Assert.Equal((int)DamageFlags.BypassShield, bypassHost.Events.Last(e => e.Type == ActorEventType.Damaged).Flags);

        var bothHost = new NullActorHost(305u);
        var doorBoth = Spawn("Z_07", bothHost, 35);
        Assert.False(ActorSimulation.ApplyDamage(doorBoth, 100, DamageKind.Normal, bothHost, DamageFlags.HitsShieldAndBody));
        Assert.Equal((1000, 170), (doorBoth.ShieldHealth, doorBoth.Health)); // full 100 also goes to body
        Assert.Equal((int)DamageFlags.HitsShieldAndBody, bothHost.Events.Last(e => e.Type == ActorEventType.Damaged).Flags);
    }

    [Fact]
    public void AreaDamageFilter_ExplodeONut90px_RowsPlusMinusOne_InclusiveCircleVsBodyRect()
    {
        var spec = new AreaDamageSpec(CenterX: 400f, CenterY: 300f, RadiusPixels: 90f, Row: 2, RowSpan: 1, Damage: 1800);
        Assert.Equal(DamageKind.Explosion, spec.Kind);
        Assert.Equal(DamageFlags.None, spec.Flags);
        // Actor Y=260 puts the body rect top at 300 (zombieY+40), so centerY lies on the body.
        const float y = 260f;
        // Body rect x=zombieX+36..+78. zombieX=232 gives nearest x=310 => dx=90 inclusive.
        Assert.True(AreaDamageFilter.Hits(in spec, 232f, y, 2));
        Assert.False(AreaDamageFilter.Hits(in spec, 231f, y, 2)); // dx=91 outside 90px
        Assert.True(AreaDamageFilter.Hits(in spec, 232f, y, 1));
        Assert.True(AreaDamageFilter.Hits(in spec, 232f, y, 3));
        Assert.False(AreaDamageFilter.Hits(in spec, 232f, y, 0)); // row-2 excluded
        Assert.False(AreaDamageFilter.Hits(in spec, 232f, y, 4)); // row+2 excluded
        // Far side of the circle is symmetric around the 42px body rectangle.
        Assert.True(AreaDamageFilter.Hits(in spec, 454f, y, 2)); // right-side body left=490, dx=90
        Assert.False(AreaDamageFilter.Hits(in spec, 455f, y, 2)); // dx=91
        // Zero/negative span clamps to same row only.
        var zeroSpan = spec with { RowSpan = 0 };
        Assert.True(AreaDamageFilter.Hits(in zeroSpan, 232f, y, 2));
        Assert.False(AreaDamageFilter.Hits(in zeroSpan, 232f, y, 1));
        var negativeSpan = spec with { RowSpan = -2 };
        Assert.True(AreaDamageFilter.Hits(in negativeSpan, 232f, y, 2));
        Assert.False(AreaDamageFilter.Hits(in negativeSpan, 232f, y, 3));
    }
}
