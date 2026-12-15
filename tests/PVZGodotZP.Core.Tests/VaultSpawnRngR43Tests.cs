using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r43 — Z_05 pole-vaulter spawn RNG parity (local 1.0.0.1051):
/// Zombie::Initialize 0x52279d PickRandomSpeed (phase 0: .23..37, discarded)
/// -> LoadReanim 0x5227dd -> StartWalkAnim 0x52f2e0 PickRandomSpeed (phase 0: .23..37, discarded)
/// -> Rand(2) (discarded clip) -> pole-vaulter Initialize branch phase=0xB, anim_run,
/// PickRandomSpeed again (.66...68, kept). r43 adds the later-audited Zombie::Initialize
/// mGroanCounter draw Rand(101)+400 (0x5225dd..0x52265b) made from the same shared RNG
/// between the variant roll and PickRandomSpeed. Seed 20261216: Rand(101)=73 (counter 473),
/// discarded speeds 0.270358/0.368397, kept 0.67379988, next token 1455357355.
/// The branch is selected by VaultDefinition data only; previews keep one generic roll
/// and never take the third roll (they still draw the Initialize groan counter).
/// </summary>
public class VaultSpawnRngR43Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static float RollSpeed(Mt19937 rng, float min, float max) =>
        max > min ? min + (float)rng.NextFloatRange(max - min) : min;

    private static (float Min, float Max) WalkerRange(ActorDefinition definition)
    {
        var walker = definition.FindComponent("walker")!;
        return (walker.GetFloat("speedMin", 0.23f), walker.GetFloat("speedMax", 0.37f));
    }

    [Fact]
    public void Z05_OnBoardSpawn_Seed20261216_MatchesOriginalThreeStageStream()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var vault = definition.Vault!;
        var walk = definition.Walk!;
        Assert.True(vault.EnterPreVaultOnSpawn);
        Assert.Equal(0.23f, vault.SpawnSpeedMin, 3);
        Assert.Equal(0.37f, vault.SpawnSpeedMax, 3);
        Assert.Equal(0.66f, WalkerRange(definition).Min, 3);
        Assert.Equal(0.68f, WalkerRange(definition).Max, 3);
        Assert.Equal("anim_run", walk.Animation);
        Assert.True(string.IsNullOrEmpty(walk.AlternativeAnimation));

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        var expectedVariant = reference.NextBelow(5) == 0;
        var groanCounterRoll = reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
        var discarded1 = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        var discarded2 = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        var discardedClipRoll = reference.NextBelow(2);
        var (primaryMin, primaryMax) = WalkerRange(definition);
        var kept = RollSpeed(reference, primaryMin, primaryMax);
        var expectedNext = reference.NextUInt32();

        // r43 reference: the critic's R42A2-01 stream omitted the Initialize groan-counter
        // draw. With Rand(101)=73 included after the variant roll the shared stream gives
        // two discarded speed rolls 0.270358 and 0.368397 before the kept third roll 0.67380.
        Assert.False(expectedVariant);
        Assert.Equal(73, groanCounterRoll);
        Assert.Equal(0.27036f, discarded1, 4);
        Assert.Equal(0.36840f, discarded2, 4);
        Assert.Equal(1, discardedClipRoll);
        Assert.Equal(0.67380f, kept, 5);
        Assert.Equal(1455357355u, expectedNext);

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 780f, 280f, 2, 0, true, host);

        Assert.Equal(expectedVariant, actor.Variant);
        Assert.Equal(kept, actor.Speed);
        Assert.Equal(0.67380f, actor.Speed, 5);
        Assert.Equal(0.67379988f, actor.Speed, 7);
        Assert.Equal(473, actor.GroanCounter);
        Assert.Equal("anim_run", actor.WalkAnimation);
        Assert.Equal(walk.AnimRateFps(kept, "anim_run"), actor.WalkRateFps, 4);
        Assert.True(actor.InPreVaultPhase);
        Assert.False(actor.Vaulted);
        Assert.Same(walk, actor.ActiveWalk);
        Assert.Equal(ActorPhase.Walking, actor.Phase);
        Assert.Equal(0, actor.WalkFrame);
        Assert.Equal(0f, actor.WalkFrameCursor);
        // Exactly three PickRandomSpeed draws + one Rand(2) were consumed, in source order.
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
    }

    [Fact]
    public void Z05_OnBoardSpawn_MatchesOriginalReference_ForAll64Seeds()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var vault = definition.Vault!;
        var walk = definition.Walk!;
        var (primaryMin, primaryMax) = WalkerRange(definition);

        for (uint seed = 1; seed <= 64; seed++)
        {
            var reference = new Mt19937(seed);
            var expectedVariant = reference.NextBelow(5) == 0;
            reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            var clipRoll = reference.NextBelow(2);
            var expectedSpeed = RollSpeed(reference, primaryMin, primaryMax);
            var expectedClip = clipRoll == 0 && !string.IsNullOrWhiteSpace(walk.AlternativeAnimation)
                ? walk.AlternativeAnimation : walk.Animation;
            var expectedNext = reference.NextUInt32();

            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(catalog, definition, seed, 780f, 280f, 2, 0, true, host);

            Assert.Equal(expectedVariant, actor.Variant);
            Assert.Equal(expectedSpeed, actor.Speed);
            Assert.InRange(actor.Speed, primaryMin, primaryMax);
            Assert.Equal(expectedClip, actor.WalkAnimation);
            Assert.Equal(walk.AnimRateFps(expectedSpeed, expectedClip), actor.WalkRateFps, 4);
            Assert.True(actor.InPreVaultPhase);
            Assert.Equal(expectedNext, host.Rng.NextUInt32());
        }
    }

    [Fact]
    public void Z05_Preview_KeepsSingleGenericRollThenIdle_NoThirdVaultRoll()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var vault = definition.Vault!;
        var idle = definition.Idle!;
        var seeds = new List<uint> { 20261216u };
        for (uint seed = 1; seed <= 16; seed++)
            seeds.Add(seed);

        foreach (var seed in seeds)
        {
            var reference = new Mt19937(seed);
            var expectedVariant = reference.NextBelow(5) == 0;
            reference.NextBelow(101); // Initialize mGroanCounter=Rand(101)+400 (r43), previews too
            // Initialize's only roll runs before phase=0xB: default .23...37.
            var expectedSpeed = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            var useVariant = !string.IsNullOrWhiteSpace(idle.VariantAnimation) && reference.NextBelow(4) > 0;
            var rateMin = useVariant ? idle.VariantRateMin : idle.AnimationRateMin;
            var rateMax = useVariant ? idle.VariantRateMax : idle.AnimationRateMax;
            var expectedRate = rateMin + (float)reference.NextFloatRange(Math.Max(0f, rateMax - rateMin));
            var expectedStart = (float)reference.NextFloatRange(idle.StartTimeMax);
            var expectedNext = reference.NextUInt32();

            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(catalog, definition, seed, 1000f, 280f, 2, 0,
                aiEnabled: false, host, isPreview: true);

            Assert.Equal(expectedVariant, actor.Variant);
            Assert.Equal(expectedSpeed, actor.Speed);
            Assert.InRange(actor.Speed, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            Assert.False(actor.InPreVaultPhase);
            Assert.False(actor.Vaulted);
            Assert.Equal(useVariant ? idle.VariantAnimation : idle.Animation, actor.IdleAnimation);
            Assert.Equal(expectedRate, actor.IdleRateFps, 5);
            Assert.Equal(expectedStart, actor.IdleStartNormalized, 5);
            Assert.Equal(expectedNext, host.Rng.NextUInt32());
        }
    }

    [Fact]
    public void PreVaultSpawnRoll_IsSelectedByVaultData_NotActorIdOrLegacyIndex()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        // Rename the actor and change its legacy type index. Nothing in the spawn path may
        // key the third roll off either identity: the VaultDefinition opt-in is the selector.
        definition.Id = "Z_33";
        definition.LegacyId = "FLAG_ZOMBIE";
        definition.LegacyIndex = 0x1A;
        var vault = definition.Vault!;
        var (primaryMin, primaryMax) = WalkerRange(definition);

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        reference.NextBelow(5);
        reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        reference.NextBelow(2);
        var expectedSpeed = RollSpeed(reference, primaryMin, primaryMax);
        var expectedNext = reference.NextUInt32();

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 780f, 280f, 2, 0, true, host);
        Assert.Equal(expectedSpeed, actor.Speed);
        Assert.Equal("anim_run", actor.WalkAnimation);
        Assert.True(actor.InPreVaultPhase);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
    }

    [Fact]
    public void VaultSpawnRoll_WithoutDataOptIn_KeepsTwoRollFallback()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        definition.Vault!.EnterPreVaultOnSpawn = false;
        var (primaryMin, primaryMax) = WalkerRange(definition);

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        reference.NextBelow(5);
        reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
        _ = RollSpeed(reference, primaryMin, primaryMax);
        var expectedSpeed = RollSpeed(reference, primaryMin, primaryMax);
        reference.NextBelow(2);
        var expectedNext = reference.NextUInt32();

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 780f, 280f, 2, 0, true, host);
        Assert.Equal(expectedSpeed, actor.Speed);
        Assert.False(actor.InPreVaultPhase);
        Assert.Equal("anim_run", actor.WalkAnimation);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
    }

    [Fact]
    public void Z05_AfterVaultLanding_RollsPostVaultRangeOnce_AndStreamStaysAligned()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var vault = definition.Vault!;
        var (primaryMin, primaryMax) = WalkerRange(definition);
        const uint seed = 20261216u;
        var host = new PlantHost(seed, new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300));
        var reference = new Mt19937(seed);
        reference.NextBelow(5);
        reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        reference.NextBelow(2);
        var spawnSpeed = RollSpeed(reference, primaryMin, primaryMax);

        var actor = ActorSimulation.Spawn(catalog, definition, seed, 600f, 280f, 2, 0, true, host);
        Assert.Equal(spawnSpeed, actor.Speed);

        var guard = 0;
        while (actor.Phase == ActorPhase.Walking && guard++ < 80)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
        }
        Assert.Equal(ActorPhase.Vaulting, actor.Phase);
        for (var i = 0; i < vault.JumpDurationTicks; i++)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
        }

        Assert.True(actor.Vaulted);
        Assert.Equal(ActorPhase.Walking, actor.Phase);
        // Landing: one POST_VAULT PickRandomSpeed (.23...37), then Rand(2) for StartWalkAnim.
        var expectedPostSpeed = RollSpeed(reference, vault.PostVaultSpeedMin, vault.PostVaultSpeedMax);
        _ = reference.NextBelow(2); // StartWalkAnim still burns Rand(2) for the absent anim_walk2.
        var expectedNext = reference.NextUInt32();
        Assert.Equal(expectedPostSpeed, actor.Speed);
        Assert.InRange(actor.Speed, vault.PostVaultSpeedMin, vault.PostVaultSpeedMax);
        Assert.Equal("anim_walk", actor.WalkAnimation);
        Assert.Same(vault.PostVaultWalk, actor.ActiveWalk);
        Assert.Equal(vault.PostVaultWalk!.AnimRateFps(expectedPostSpeed, "anim_walk"), actor.WalkRateFps, 4);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
    }

    private sealed class PlantHost : IActorHost
    {
        public PlantHost(uint seed, ActorTarget plant)
        {
            Rng = new Mt19937(seed);
            Plant = plant;
        }

        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorTarget Plant { get; set; }
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (Plant.Row == actor.Row)
            {
                target = Plant;
                return true;
            }
            target = default;
            return false;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
