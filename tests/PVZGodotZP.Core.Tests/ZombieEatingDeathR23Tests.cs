using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// actor-r23 — zombie killed while eating. Local 1.0.0.1051 PlayDeathAnim 0x533240:
/// StopEating 0x52f440 clears the eating flag and calls StartWalkAnim(20) (speed +
/// Rand(2) walk clip); PlayZombieReanim(track, PLAY_ONCE_AND_HOLD, blend 20, rate)
/// then selects RandRangeFloat(24,30) before Rand(100) &gt; 50 → anim_death2.
/// </summary>
public class ZombieEatingDeathR23Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Theory]
    [InlineData("Z_01")]
    [InlineData("Z_04")]
    public void LethalHitWhileEating_ClearsEatState_SelectsDeathAndRemoves(string zombieId)
    {
        var catalog = Catalog;
        var def = catalog.Zombies.Single(z => z.Id == zombieId);
        const uint seed = 20261215u;
        var host = new Host(seed, new ActorTarget(42, ActorId.Plant(4), 600f, 280f, 2, 4000));
        var zombie = ActorSimulation.Spawn(catalog, def, 1, 610f, 280f, 2, 0, true, host);

        AdvanceUntilEatingAndLetItChew(zombie, host, 25);
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);
        Assert.True(zombie.EatAnimTime > 0f);
        Assert.True(zombie.AttackCooldown > 0);
        var bitesBeforeHit = host.DamageRequests;
        var chompsBeforeHit = host.Events.Count(e => e.Type == ActorEventType.ChewEffect);

        // Independent replay of every RNG draw from spawn through the death selection.
        var reference = ReplaySpawn(catalog, def, seed);
        var expectedWalk = RollAfterEating(def, reference);
        var death = def.Death!;
        var expectedRate = death.RateMin + (float)reference.NextFloatRange(death.RateMax - death.RateMin);
        var expectedAnimation = !string.IsNullOrWhiteSpace(death.AlternativeAnimation) &&
                               reference.NextBelow(100) > death.AlternativeThreshold
            ? death.AlternativeAnimation : death.Animation;

        Assert.True(ActorSimulation.ApplyDamage(zombie, 2000, DamageKind.Normal, host));
        Assert.Equal(0, zombie.Health);
        Assert.Equal(ActorPhase.Dying, zombie.Phase);
        Assert.True(zombie.DeathStarted);
        Assert.Equal(expectedAnimation, zombie.DeathAnimation);
        Assert.Equal(expectedRate, zombie.DeathRateFps, 4);
        Assert.Equal(expectedWalk.Speed, zombie.Speed, 4);
        Assert.Equal(expectedWalk.Animation, zombie.WalkAnimation);
        Assert.Equal(def.Walk!.AnimRateFps(expectedWalk.Speed, expectedWalk.Animation), zombie.WalkRateFps, 3);
        Assert.Equal(0, zombie.EatAnimTime);
        Assert.Equal(-1f, zombie.EatAnimLastTime);
        Assert.Equal(0, zombie.AttackCooldown);
        Assert.Equal(0f, zombie.WalkDeltaX);
        var expectedAnimTicks = (int)MathF.Ceiling(death.FramesFor(expectedAnimation) / expectedRate * 100f);
        Assert.Equal(expectedAnimTicks, zombie.DeathAnimationTicks);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Removed);

        var expectedRemoveStep = expectedAnimTicks + death.HoldTicks; // R129: fade starts tick after clip completes -> clipTicks+100
        for (var step = 1; step < expectedRemoveStep; step++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            Assert.False(zombie.RemoveRequested, $"removed early at death step {step}/{expectedRemoveStep}");
            Assert.Equal(ActorPhase.Dying, zombie.Phase);
            Assert.Equal(bitesBeforeHit, host.DamageRequests);
            Assert.Equal(chompsBeforeHit, host.Events.Count(e => e.Type == ActorEventType.ChewEffect));
        }
        host.Tick++;
        ActorSimulation.Step(zombie, host);
        Assert.True(zombie.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, zombie.Phase);
        Assert.Equal(0, zombie.CorpseFade);
        Assert.Equal(1f, zombie.DeathAnimTime);
        Assert.Equal(expectedRemoveStep, zombie.DeathTicks);
        Assert.Equal(bitesBeforeHit, host.DamageRequests);
        Assert.Equal(chompsBeforeHit, host.Events.Count(e => e.Type == ActorEventType.ChewEffect));
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Removed));
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Died));
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_falling"));
    }

    [Theory]
    [InlineData("Z_01")]
    [InlineData("Z_04")]
    public void EatingDeath_SelectsBothAnimDeathAndAnimDeath2(string zombieId)
    {
        var catalog = Catalog;
        var def = catalog.Zombies.Single(z => z.Id == zombieId);
        var seen = new HashSet<string>();
        for (uint seed = 1; seed <= 160 && seen.Count < 2; seed++)
        {
            var host = new Host(seed, new ActorTarget(42, ActorId.Plant(4), 600f, 280f, 2, 4000));
            var zombie = ActorSimulation.Spawn(catalog, def, seed, 610f, 280f, 2, 0, true, host);
            AdvanceUntilEatingAndLetItChew(zombie, host, 5);
            var reference = ReplaySpawn(catalog, def, seed);
            _ = RollAfterEating(def, reference);
            var death = def.Death!;
            var rate = death.RateMin + (float)reference.NextFloatRange(death.RateMax - death.RateMin);
            var expected = reference.NextBelow(100) > death.AlternativeThreshold
                ? death.AlternativeAnimation : death.Animation;
            Assert.True(ActorSimulation.ApplyDamage(zombie, 2000, DamageKind.Explosion, host));
            Assert.Equal(expected, zombie.DeathAnimation);
            Assert.Equal(rate, zombie.DeathRateFps, 4);
            Assert.Equal(death.FramesFor(expected), expected == "anim_death2" ? 33 : 39);
            seen.Add(expected);
        }
        Assert.Equal(new[] { "anim_death", "anim_death2" }, seen.OrderBy(x => x).ToArray());
    }

    [Theory]
    [InlineData("Z_01")]
    [InlineData("Z_04")]
    public void WalkingDeath_DoesNotRollStopEating_DrawsRateThenClip(string zombieId)
    {
        var catalog = Catalog;
        var def = catalog.Zombies.Single(z => z.Id == zombieId);
        const uint seed = 77u;
        var host = new Host(seed, null);
        var zombie = ActorSimulation.Spawn(catalog, def, 1, 610f, 280f, 2, 0, true, host);
        var reference = ReplaySpawn(catalog, def, seed);
        var death = def.Death!;
        var expectedRate = death.RateMin + (float)reference.NextFloatRange(death.RateMax - death.RateMin);
        var expected = reference.NextBelow(100) > death.AlternativeThreshold
            ? death.AlternativeAnimation : death.Animation;
        var speedBefore = zombie.Speed;
        var walkBefore = zombie.WalkAnimation;

        Assert.True(ActorSimulation.ApplyDamage(zombie, 2000, DamageKind.Normal, host));
        Assert.Equal(expected, zombie.DeathAnimation);
        Assert.Equal(expectedRate, zombie.DeathRateFps, 4);
        // StopEating is a no-op when not eating: no extra speed/walk draws or reroll.
        Assert.Equal(speedBefore, zombie.Speed);
        Assert.Equal(walkBefore, zombie.WalkAnimation);
    }

    private static void AdvanceUntilEatingAndLetItChew(ActorInstance zombie, Host host, int chewTicks)
    {
        var guard = 0;
        while (zombie.Phase != ActorPhase.Attacking && guard++ < 200)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);
        for (var i = 0; i < chewTicks; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            Assert.Equal(ActorPhase.Attacking, zombie.Phase);
        }
    }

    private static Mt19937 ReplaySpawn(ActorCatalog catalog, ActorDefinition def, uint seed)
    {
        var reference = new Mt19937(seed);
        if (def.Appearance is { VariantChance: > 0f } && def.Kind == ActorKind.Zombie)
            reference.NextBelow(5);
        if (def.Kind == ActorKind.Zombie)
            reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
        var walk = def.Walk!;
        if (walk.FrameCount > 0)
        {
            // Zombie::Initialize PickRandomSpeed, then LoadReanim -> StartWalkAnim(0)
            // PickRandomSpeed (the kept value), then Rand(2) for the walk clip.
            if (def.SpeedMax > def.SpeedMin)
            {
                reference.NextFloatRange(def.SpeedMax - def.SpeedMin);
                reference.NextFloatRange(def.SpeedMax - def.SpeedMin);
            }
            if (!string.IsNullOrWhiteSpace(walk.AlternativeAnimation))
                reference.NextBelow(2);
        }
        return reference;
    }

    private static (float Speed, string Animation) RollAfterEating(ActorDefinition def, Mt19937 reference)
    {
        var walk = def.Walk!;
        var speed = def.SpeedMax > def.SpeedMin
            ? def.SpeedMin + (float)reference.NextFloatRange(def.SpeedMax - def.SpeedMin)
            : def.SpeedMin;
        var animation = walk.Animation;
        if (!string.IsNullOrWhiteSpace(walk.AlternativeAnimation))
        {
            var roll = reference.NextBelow(2);
            if (roll == 0 || walk.ForceAlternative)
                animation = walk.AlternativeAnimation;
        }
        return (speed, animation);
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed, ActorTarget? plant)
        {
            Rng = new Mt19937(seed);
            Plant = plant;
        }

        public ActorTarget? Plant { get; }
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public int DamageRequests { get; private set; }
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (Plant is { } plant && plant.Row == actor.Row)
            {
                target = plant;
                return true;
            }
            target = default;
            return false;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) => DamageRequests++;
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
