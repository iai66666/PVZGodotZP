using System;
using System.Linq;
using System.Reflection;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r65 regressions: headless decay uses the original TakeDamage(aDamage, 9U) flags
/// (BYPASSES_SHIELD | DOESNT_CAUSE_FLASH), so random headless bleed never re-arms the
/// hit flash; Fume stays the original mixed-shield routing (flags 2U).
/// Local EN 1.0.0.1051: Zombie::UpdatePlaying 0x52B4D0..0x52B551 -> TakeDamage(damage,9);
/// Plant::Fire 0x466E0D..0x466E1A -> DoRowAreaDamage(20,2), TakeDamage 0x5317C0 ->
/// TakeShieldDamage 0x530BC0 + TakeBodyDamage 0x5312D0 for bit1.
/// </summary>
public class HeadlessFlashR65Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 600f, 280f, 2, 0, true, host);

    private static void Tick(ActorInstance actor, NullActorHost host)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void RealDecapitationHit_HeadlessRandomBleed_DoesNotRefreshFlash_CounterDecays25ToZero()
    {
        var host = new NullActorHost(0x65F1u);
        var zombie = Spawn("Z_01", host);
        // Health 270 -> 70 crosses both thresholds (arm <180, head <90) in the real damage pipeline.
        Assert.False(ActorSimulation.ApplyDamage(zombie, 200, DamageKind.Normal, host));
        Assert.True(zombie.HeadDropped && zombie.ArmDropped && zombie.IsAlive);
        Assert.Equal((70, 25), (zombie.Health, zombie.JustGotShotCounter));

        var health = zombie.Health;
        var bleedAmount = 0;
        for (var i = 1; i <= 25; i++)
        {
            Tick(zombie, host);
            bleedAmount += health - zombie.Health;
            health = zombie.Health;
            Assert.Equal(25 - i, zombie.JustGotShotCounter);
        }
        Assert.True(bleedAmount > 0, "the 25-tick fade window must include random headless bleed damage");
        Assert.Equal(0, zombie.JustGotShotCounter);
        Assert.True(zombie.IsAlive);
        // Further bleed must stay no-flash: the counter never leaves zero again without a real hit.
        var lateBleed = 0;
        for (var i = 0; i < 20; i++)
        {
            var before = zombie.Health;
            Tick(zombie, host);
            lateBleed += before - zombie.Health;
            Assert.Equal(0, zombie.JustGotShotCounter);
            Assert.Equal(0, zombie.ShieldJustGotShotCounter);
            Assert.Equal(0, zombie.ShieldRecoilCounter);
        }
        Assert.True(lateBleed > 0, "additional headless bleed ticks must be observed after the flash has cleared");
    }

    [Fact]
    public void HeadlessBleed_OriginalFlags9_BypassesShield_WithoutStartingShieldOrBodyFlash()
    {
        var host = new NullActorHost(0x65F2u);
        var door = Spawn("Z_07", host);
        // This shipped data set has no head-drop thresholds on armored zombies, so construct the
        // original headless-with-shield state directly. The bleed call is then the only damage:
        // without bit0 the shield would absorb it; without bit3 the body counter would be reset.
        typeof(ActorInstance).GetProperty(nameof(ActorInstance.HeadDropped), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(door, true);
        typeof(ActorInstance).GetProperty(nameof(ActorInstance.ArmDropped), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(door, true);
        typeof(ActorInstance).GetProperty(nameof(ActorInstance.Health), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(door, 70);
        Assert.True(door.HeadDropped && door.ArmDropped);
        Assert.Equal((1100, 70, 0), (door.ShieldHealth, door.Health, door.JustGotShotCounter));
        var shieldBefore = door.ShieldHealth;
        var bled = 0;
        for (var i = 0; i < 100; i++)
        {
            var before = door.Health;
            Tick(door, host);
            bled += Math.Max(0, before - door.Health);
            Assert.Equal(shieldBefore, door.ShieldHealth);
            Assert.Equal((0, 0, 0), (door.JustGotShotCounter, door.ShieldJustGotShotCounter, door.ShieldRecoilCounter));
        }
        Assert.True(bled > 0 || door.Health < 70, "headless bleed must occur during the decay window or the next 100 ticks");
        Assert.True(door.Health < 70);
    }

    [Fact]
    public void FumeShroom_DataAndDamage_RoutinelyRemainOriginalFlags2_ShieldAndBodyBothLose20()
    {
        var fume = Catalog.Get("P_11");
        var area = fume.FindComponent("rowAreaAttack")!;
        Assert.Equal(2, area.GetInt("damageFlagsRaw", 0));
        Assert.Equal(DamageFlags.HitsShieldAndBody, (DamageFlags)area.GetInt("damageFlagsRaw", 0));

        var host = new NullActorHost(0x65F3u);
        var door = Spawn("Z_07", host);
        Assert.False(ActorSimulation.ApplyDamage(door, 20, DamageKind.Normal, host, (DamageFlags)area.GetInt("damageFlagsRaw", 0)));
        Assert.Equal((1080, 250), (door.ShieldHealth, door.Health));
        Assert.Equal((25, 25, 0), (door.JustGotShotCounter, door.ShieldJustGotShotCounter, door.ShieldRecoilCounter));
        for (var i = 0; i < 25; i++) Tick(door, host);
        Assert.Equal((0, 0, 0), (door.JustGotShotCounter, door.ShieldJustGotShotCounter, door.ShieldRecoilCounter));
    }
}
