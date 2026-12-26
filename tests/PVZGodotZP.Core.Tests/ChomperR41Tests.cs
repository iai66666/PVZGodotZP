using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 Chomper: local 1.0.0.1051 Plant::UpdateChomper 0x461320 evidence.
///  - bite hold: commit at 70t, state 0xB waits for the same anim_bite to finish (105th update),
///  - Gargantuar/Redeye/Boss: FOLEY_SPLAT + TakeDamage(40), missed — never swallowed,
///  - fresh FindTargetZombie re-query at commit (no stored target handle),
///  - Zombie::DieWithLoot (0x5302f0) immediate removal: no death timeline, armor untouched,
///    no limb/armor drops, no gulp/falling/limbs-pop cue.
/// </summary>
public class ChomperR41Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static ActorDefinition Plant(string id) => Catalog.Plants.Single(p => p.Id == id);
    private static ActorDefinition Zombie(string id) => Catalog.Zombies.Single(z => z.Id == id);

    private static ActorInstance NewZombie(ChomperHost host, string id, long handle, float x)
    {
        var def = Zombie(id);
        var z = new ActorInstance();
        z.Initialize(def, handle, x, 240f, 2, 0, true);
        host.ZombieInstance = z;
        return z;
    }

    [Fact]
    public void DieWithLoot_RemovesArmoredZombieImmediately_NoCorpseCuesOrArmorDamage()
    {
        var host = new ChomperHost(41);
        var armor = ActorSimulation.Spawn(Catalog, Zombie("Z_02"), 7001, 300f, 240f, 2, 0, true, host);
        var helmetBefore = armor.HelmetHealth;
        Assert.True(armor.IsAlive);
        Assert.True(helmetBefore > 0);
        host.Events.Clear();
        host.Cues.Clear();

        Assert.True(ActorSimulation.DieWithLoot(armor, host));
        Assert.False(armor.IsAlive);
        Assert.Equal(0, armor.Health);
        Assert.True(armor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, armor.Phase);
        Assert.True(armor.ImmediateBodyRemoval);
        Assert.False(armor.DeathStarted);
        Assert.Equal(-1, armor.CorpseFade);
        Assert.False(armor.HeadDropPending);
        Assert.False(armor.ArmDropPending);
        Assert.Equal(helmetBefore, armor.HelmetHealth); // DieWithLoot does not call TakeDamage
        Assert.Empty(host.Cues); // no gulp / zombie_falling / limbs_pop
        var died = Assert.Single(host.Events);
        Assert.Equal(ActorEventType.Died, died.Type);
        Assert.Equal(armor.Handle, died.ActorHandle);
        Assert.False(ActorSimulation.DieWithLoot(armor, host)); // idempotent
        ActorSimulation.Step(armor, host); // no death timeline starts afterwards
        Assert.Single(host.Events);
        Assert.True(armor.RemoveRequested);
        Assert.Equal(-1, armor.CorpseFade);
    }

    [Fact]
    public void DieWithLoot_DoesNotSetLimbOrFlagDropRequests_OnDamageStateZombie()
    {
        var host = new ChomperHost(42);
        var z = ActorSimulation.Spawn(Catalog, Zombie("Z_01"), 7002, 300f, 240f, 2, 0, true, host);
        Assert.True(z.IsAlive);
        host.Events.Clear();
        Assert.True(ActorSimulation.DieWithLoot(z, host));
        Assert.True(z.ImmediateBodyRemoval);
        Assert.False(z.HeadDropped);
        Assert.False(z.ArmDropped);
        Assert.False(z.HeadDropParticleRequested);
        Assert.False(z.ArmDropParticleRequested);
        Assert.False(z.FlagDropped);
        Assert.False(z.HeadDropPending || z.ArmDropPending);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.HeadDropped or ActorEventType.ArmDropped or ActorEventType.Damaged);
        Assert.DoesNotContain("gulp", host.Cues);
        Assert.Empty(host.Cues);
    }

    [Theory]
    [InlineData("Z_24", 23)]
    [InlineData("Z_33", 32)]
    [InlineData("Z_26", 25)]
    public void Chomper_GargantuarRedeyeBoss_BiteFor40AndMiss_NoSwallow(string zombieId, int legacyIndex)
    {
        var def = Zombie(zombieId);
        Assert.Equal(legacyIndex, def.LegacyIndex);
        var host = new ChomperHost(43);
        var chomper = ActorSimulation.Spawn(Catalog, Plant("P_07"), 7100, 200f, 277f, 2, 2, true, host);
        // R152 F-09: source Boss mPosX0 world rect starts700 (Rect700,80,90,430); the old test
        // put it at x250 where its body is far beyond the Chomper. Place Boss x=-450 so its
        // real rect700..790 overlaps the same chomper region for this no-swallow check.
        var targetX = zombieId == "Z_26" ? -450f : 250f;
        var target = NewZombie(host, zombieId, 7200, targetX);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State);
        for (var i = 0; i < 69; i++) { host.Tick++; ActorSimulation.Step(chomper, host); }
        Assert.Empty(host.DamageRequests);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(new[] { "bigchomp", "splat" }, host.Cues);
        Assert.Empty(host.Chomps);
        var hit = Assert.Single(host.DamageRequests);
        Assert.Equal(chomper.Handle, hit.Source);
        Assert.Equal(target.Handle, hit.Target);
        Assert.Equal(40, hit.Damage);
        Assert.Equal(DamageKind.Normal, hit.Kind);
        Assert.Equal(MeleeConsumeComponent.StateMissed, chomper.State);
        Assert.Equal(35, chomper.StateTimer);
        for (var i = 0; i < 34; i++) { host.Tick++; ActorSimulation.Step(chomper, host); }
        Assert.Equal(MeleeConsumeComponent.StateMissed, chomper.State);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(MeleeConsumeComponent.StateReady, chomper.State);
        Assert.Empty(host.Chomps);
    }

    [Theory]
    [InlineData("Z_01")]
    [InlineData("Z_02")]
    [InlineData("Z_03")]
    public void Chomper_NormalArmoredZombies_AreSwallowedAt70T_CueOnlyBigchomp(string zombieId)
    {
        var host = new ChomperHost(44);
        var chomper = ActorSimulation.Spawn(Catalog, Plant("P_07"), 7300, 200f, 277f, 2, 2, true, host);
        var target = NewZombie(host, zombieId, 7400, 250f);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        for (var i = 0; i < 69; i++) { host.Tick++; ActorSimulation.Step(chomper, host); }
        Assert.Empty(host.Chomps);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        var chomp = Assert.Single(host.Chomps);
        Assert.Equal(target.Handle, chomp.TargetHandle);
        Assert.Equal(new[] { "bigchomp" }, host.Cues);
        Assert.DoesNotContain("chomp", host.Cues);
        Assert.DoesNotContain("gulp", host.Cues);
        Assert.Empty(host.DamageRequests);
        Assert.Equal(MeleeConsumeComponent.StateBiting, chomper.State); // 0xB hold
        Assert.Equal(35, chomper.StateTimer);
    }

    [Fact]
    public void Chomper_CommitReQueriesFreshTarget_NoStoredHandleLock()
    {
        var host = new ChomperHost(45);
        var chomper = ActorSimulation.Spawn(Catalog, Plant("P_07"), 7500, 200f, 277f, 2, 2, true, host);
        var first = NewZombie(host, "Z_01", 7600, 250f);
        host.Tick++;
        ActorSimulation.Step(chomper, host);
        Assert.Equal(first.Handle, chomper.TargetHandle);
        // The wind-up target is gone; a different zombie has entered the range at commit.
        var second = NewZombie(host, "Z_01", 7601, 245f);
        for (var i = 0; i < 70; i++) { host.Tick++; ActorSimulation.Step(chomper, host); }
        var chomp = Assert.Single(host.Chomps);
        Assert.Equal(second.Handle, chomp.TargetHandle);
        Assert.NotEqual(first.Handle, chomp.TargetHandle);
        Assert.Equal(new[] { "bigchomp" }, host.Cues);
    }

    private sealed class ChomperHost : IActorHost
    {
        public ChomperHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorInstance? ZombieInstance { get; set; }
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<ChompRequest> Chomps { get; } = new();
        public List<(long Source, long Target, int Damage, DamageKind Kind)> DamageRequests { get; } = new();
        public float GetRowY(int row) => 240f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (ZombieInstance is { IsAlive: true } z)
            {
                target = new ActorTarget(z.Handle, z.ActorId, z.X, z.Y, z.Row, z.Health, z.Definition);
                return true;
            }
            target = default;
            return false;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) =>
            DamageRequests.Add((source.Handle, target.Handle, damage, kind));
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) =>
            Chomps.Add(new ChompRequest(source.Handle, target.Handle, source.X, source.Y, source.Row));
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}