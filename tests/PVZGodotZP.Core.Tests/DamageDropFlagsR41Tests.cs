using System;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41-headfix: DamageFlags.DoesntLeaveBody follows the local 1.0.0.1051 originals.
///  - Board::KillAllZombiesInRadius 0x41d8a0 non-burn branch calls TakeDamage(0x708) with
///    EAX=0x12 at 0x41d935 (HitsShieldAndBody|DoesntLeaveBody).
///  - PlayDeathAnim 0x533240 calls DieNoLoot immediately for flags&0x10 (non Boss/Garg):
///    no m_anim_death, no drops.
///  - DropHead 0x529a30 / DropArm 0x529ef0 clear the lost-part state and hide tracks first,
///    then return before AddPvzpParticle and (for DropHead) before DropFlag when flags&0x10.
///  - DropHelm/DropShield likewise skip only their particles.
/// The pure state below is what the presentation later uses for particle spawning.
/// </summary>
public class DamageDropFlagsR41Tests
{
    private const DamageFlags Source0x12 = DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody;
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 700f, 280f, 2, 0, true, host);

    [Theory]
    [InlineData("Z_01")] // ordinary
    [InlineData("Z_02")] // conehead
    [InlineData("Z_03")] // buckethead
    [InlineData("Z_04")] // flag zombie companion
    public void DoesntLeaveBody_LethalExplosion_ImmediateDieNoLoot_NoParticleRequests(string id)
    {
        var host = new NullActorHost(0x411u);
        var actor = Spawn(id, host, 41);
        var helmetBefore = actor.HelmetHealth;
        var shieldBefore = actor.ShieldHealth;

        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host, Source0x12));

        Assert.True(actor.ImmediateBodyRemoval);
        Assert.True(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.Equal(0, actor.Health);
        Assert.False(actor.DeathStarted);
        Assert.False(actor.AshDeathStarted);
        Assert.Equal(0, actor.DeathTicks);

        // mHasHead/mHasArm are cleared by UpdateDamageStates before PlayDeathAnim, but
        // DropHead/DropArm(flags&0x10) returned before leaving any particle request.
        Assert.True(actor.HeadDropped);
        Assert.False(actor.ArmDropped);
        Assert.False(actor.HeadDropPending);
        Assert.False(actor.ArmDropPending);
        Assert.False(actor.HeadDropParticleRequested);
        Assert.False(actor.ArmDropParticleRequested);
        Assert.False(actor.FlagDropped);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Died);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);
        Assert.DoesNotContain("zombie_died", host.Cues);

        if (id == "Z_02")
        {
            Assert.True(helmetBefore > 0 && actor.HelmetHealth == 0);
            Assert.True(actor.HelmetDropParticleSuppressed);
        }
        if (id == "Z_03")
        {
            Assert.True(helmetBefore > 0 && actor.HelmetHealth == 0);
            Assert.True(actor.HelmetDropParticleSuppressed);
        }
    }

    [Fact]
    public void ScreenDoorShield_DoesntLeaveBody_DepletesShieldWithoutDropParticle()
    {
        var host = new NullActorHost(0x417u);
        var actor = Spawn("Z_07", host, 47);
        Assert.Equal(1100, actor.ShieldHealth);
        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host, Source0x12));
        Assert.True(actor.ImmediateBodyRemoval);
        Assert.Equal(0, actor.ShieldHealth);
        Assert.True(actor.ShieldDropParticleSuppressed);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);
    }

    [Fact]
    public void NormalLethalExplosion_StillStartsDeathAndRequestsHeadParticle()
    {
        var host = new NullActorHost(0x412u);
        var actor = Spawn("Z_01", host, 42);
        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Explosion, host));
        Assert.False(actor.ImmediateBodyRemoval);
        Assert.False(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dying, actor.Phase);
        Assert.True(actor.DeathStarted);
        Assert.True(actor.HeadDropped);
        Assert.True(actor.HeadDropParticleRequested);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.Contains("zombie_died", host.Cues);
    }

    [Fact]
    public void NonLethalDoesntLeaveBody_HidesPartsButDoesNotRequestParticlesOrDropFlag()
    {
        var host = new NullActorHost(0x413u);
        var actor = Spawn("Z_04", host, 43);
        // 270 -> 170: below the arm threshold, still alive. The original UpdateDamageStates
        // passes the hit's flags to DropArm, whose flags&0x10 path hides the arm with no
        // particle and no limb cue.
        Assert.False(ActorSimulation.ApplyDamage(actor, 100, DamageKind.Explosion, host, Source0x12));
        Assert.True(actor.IsAlive);
        Assert.True(actor.ArmDropped);
        Assert.False(actor.ArmDropPending);
        Assert.False(actor.ArmDropParticleRequested);
        Assert.False(actor.FlagDropped);
        Assert.Equal(0, host.Cues.Count);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ArmDropped);

        // 170 -> 89: crossing the head threshold under flags&0x10 hides the head but must
        // not leave a head particle nor trigger DropFlag (both are after DropHead's early return).
        Assert.False(ActorSimulation.ApplyDamage(actor, 81, DamageKind.Explosion, host, Source0x12));
        Assert.True(actor.IsAlive);
        Assert.True(actor.HeadDropped);
        Assert.False(actor.HeadDropPending);
        Assert.False(actor.HeadDropParticleRequested);
        Assert.False(actor.FlagDropped);
        Assert.Equal(0, host.Cues.Count);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.HeadDropped);
    }

    [Theory]
    [InlineData("Z_02", 370)] // cone helmet
    [InlineData("Z_03", 1100)] // bucket helmet
    public void NonLethalHelmetDepletion_WithDoesntLeaveBody_SuppressesDropParticleOnly(string id, int helmet)
    {
        var host = new NullActorHost(0x414u);
        var actor = Spawn(id, host, 44);
        Assert.Equal(helmet, actor.HelmetHealth);
        // Exactly depletes the helmet/cone and deals no body damage: zombie stays alive.
        Assert.False(ActorSimulation.ApplyDamage(actor, helmet, DamageKind.Explosion, host, Source0x12));
        Assert.True(actor.IsAlive);
        Assert.Equal(270, actor.Health);
        Assert.Equal(0, actor.HelmetHealth);
        Assert.True(actor.HelmetDropParticleSuppressed);
        Assert.False(actor.ImmediateBodyRemoval);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.Died or ActorEventType.ArmDropped or ActorEventType.HeadDropped);
        Assert.Equal(0, host.Cues.Count);
    }

    [Fact]
    public void NormalHelmetDepletion_DoesNotSuppressDropParticle()
    {
        var host = new NullActorHost(0x415u);
        var actor = Spawn("Z_02", host, 45);
        Assert.False(ActorSimulation.ApplyDamage(actor, 370, DamageKind.Normal, host));
        Assert.Equal(0, actor.HelmetHealth);
        Assert.False(actor.HelmetDropParticleSuppressed);
        Assert.True(actor.IsAlive);
    }

    [Fact]
    public void BossAndGargantuar_KeepTheirNormalDeathPathForDoesntLeaveBodyFlag()
    {
        // Local PlayDeathAnim 0x533240 compares mZombieType at +0x24 against 0x19/0x17/0x20
        // before the immediate DieNoLoot branch. Those legacy ids must not get ImmediateBodyRemoval.
        foreach (var id in new[] { "Z_24", "Z_26", "Z_33" })
        {
            var definition = Catalog.Get(id);
            if (definition.LegacyIndex is not (0x17 or 0x19 or 0x20))
                continue;
            var host = new NullActorHost(0x416u);
            var actor = ActorSimulation.Spawn(Catalog, definition, 46, 700f, 280f, 2, 0, true, host);
            var died = ActorSimulation.ApplyDamage(actor, 99999, DamageKind.Explosion, host, Source0x12);
            Assert.True(died);
            Assert.False(actor.ImmediateBodyRemoval);
        }
    }
}
