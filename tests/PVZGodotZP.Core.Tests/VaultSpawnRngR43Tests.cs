using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r43/r44 — Z_05 pole-vaulter spawn RNG parity against the local 1.0.0.1051 original.
///
/// Real wave stream (the oracle r43 got wrong; corrected by r44 / critic R43A-01/R43A-02):
///   Board::AddZombieInRow 0x40ddf2      variant = (Rand(5)==0)
///   Zombie::Initialize 0x522597         x = 780 + Rand(40) (+40 on a flag wave)  [discarded by Z_05]
///   Zombie::Initialize 0x522651         mGroanCounter = 400 + Rand(101)
///   Zombie::Initialize 0x52279d         PickRandomSpeed #1 .23..37 (discarded)
///   StartWalkAnim 0x52f2e0              PickRandomSpeed #2 .23..37 (discarded) + Rand(2) clip
///   type-3 branch 0x522cd8..0x522d0f    mVariant=0; x = 870 + Rand(10)  [kept X]
///                                       anim_run + PickRandomSpeed #3 .66..68 [kept speed]
///
/// Seed 20261216 original: variantRoll=3(false), Rand(40)=17, Rand(101)=23 (counter 423),
/// discarded speeds 0.36839658 / 0.29820234, clipRoll=0, Rand(10)=5 -> X=875,
/// kept speed 0.67894596, next token 310765152.
/// Off-board previews consume the same variant/x40/groan/speed1 and LoadReanim idle draws
/// first, then the branch Rand(10) (0x522cb4 is reached after LoadReanim returns), but never
/// the third PickRandomSpeed; the rolled X is discarded in favour of the street-slot pin.
/// LoadReanim 0x5244e0 always draws Rand(4) BEFORE checking anim_idle2: even with Z_05's
/// empty idle.variantAnimation the roll is consumed, then rate/start come from anim_idle.
/// The branch is selected and sized only by ActorDefinition data (spawnX=870,
/// spawnXRandomRange=10, forceNoVariant=true on Z_05; vault.enterPreVaultOnSpawn=true);
/// no actor id, legacy type index or level id is read.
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
    public void Z05_OnBoardSpawn_Seed20261216_MatchesOriginalWaveStream_WithDiscardedX40_AndBranchRand10()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var vault = definition.Vault!;
        var walk = definition.Walk!;
        // Data contract: only the definition fields carry the original 870/10/variant-clear values.
        Assert.Equal(870f, definition.SpawnX);
        Assert.Equal(10, definition.SpawnXRandomRange);
        Assert.True(definition.ForceNoVariant);
        Assert.Equal(780f, definition.InitializeSpawnX);
        Assert.Equal(40, definition.InitializeSpawnXRandomRange);
        Assert.Equal(40f, definition.FlagWaveSpawnXBonus);
        Assert.Equal(0.2f, definition.Appearance!.VariantChance, 3); // Rand(5) is STILL consumed
        Assert.True(vault.EnterPreVaultOnSpawn);
        Assert.Equal(0.23f, vault.SpawnSpeedMin, 3);
        Assert.Equal(0.37f, vault.SpawnSpeedMax, 3);
        Assert.Equal(0.66f, WalkerRange(definition).Min, 3);
        Assert.Equal(0.68f, WalkerRange(definition).Max, 3);
        Assert.Equal("anim_run", walk.Animation);
        Assert.True(string.IsNullOrEmpty(walk.AlternativeAnimation));

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        var variantRoll = reference.NextBelow(5);
        var expectedVariant = variantRoll == 0;
        var discardedX40 = reference.NextBelow(40);
        var groanCounterRoll = reference.NextBelow(101);
        var discarded1 = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        var discarded2 = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        var discardedClipRoll = reference.NextBelow(2);
        var branchX10 = reference.NextBelow(10);
        var (primaryMin, primaryMax) = WalkerRange(definition);
        var kept = RollSpeed(reference, primaryMin, primaryMax);
        var expectedNext = reference.NextUInt32();

        // Independent cross-check against the critic-r43 original-stream numbers for this seed.
        Assert.Equal(3, variantRoll);
        Assert.Equal(17, discardedX40);
        Assert.Equal(23, groanCounterRoll);
        Assert.Equal(0.36839658f, discarded1, 7);
        Assert.Equal(0.29820234f, discarded2, 7);
        Assert.Equal(0, discardedClipRoll);
        Assert.Equal(5, branchX10);
        Assert.Equal(0.67894596f, kept, 7);
        Assert.Equal(310765152u, expectedNext);
        Assert.False(expectedVariant);

        var host = new NullActorHost(seed);
        // rollInitializeSpawnX:true is the real wave path: the actor rolls its own X from data
        // in source order instead of LevelRuntime drawing Rand(40) before Bridge.Spawn.
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
            isPreview: false, rollInitializeSpawnX: true, isFlagWave: false);

        Assert.Equal(875f, actor.X); // 870 + Rand(10)=5, NOT 780+Rand(40)=797
        Assert.False(actor.Variant);
        Assert.False(expectedVariant);
        Assert.Equal(423, actor.GroanCounter);
        Assert.Equal(kept, actor.Speed);
        Assert.Equal(0.67894596f, actor.Speed, 7);
        Assert.Equal("anim_run", actor.WalkAnimation);
        Assert.Equal(walk.AnimRateFps(kept, "anim_run"), actor.WalkRateFps, 4);
        Assert.True(actor.InPreVaultPhase);
        Assert.False(actor.Vaulted);
        Assert.Same(walk, actor.ActiveWalk);
        Assert.Equal(ActorPhase.Walking, actor.Phase);
        Assert.Equal(0, actor.WalkFrame);
        Assert.Equal(0f, actor.WalkFrameCursor);
        Assert.False(actor.SpawnXIsPinned);
        // Exactly the seven original draws plus the kept third speed were consumed, in order.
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
            reference.NextBelow(5); // AddZombieInRow variant roll (always consumed, final mVariant=0)
            reference.NextBelow(40); // generic Initialize x roll, discarded by the Z05 branch
            var groanRoll = reference.NextBelow(101);
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            var clipRoll = reference.NextBelow(2);
            var expectedX = 870 + reference.NextBelow(10);
            var expectedSpeed = RollSpeed(reference, primaryMin, primaryMax);
            var expectedClip = clipRoll == 0 && !string.IsNullOrWhiteSpace(walk.AlternativeAnimation)
                ? walk.AlternativeAnimation : walk.Animation;
            var expectedNext = reference.NextUInt32();

            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
                isPreview: false, rollInitializeSpawnX: true, isFlagWave: false);

            Assert.False(actor.Variant); // forceNoVariant data, even on seeds where Rand(5)==0
            Assert.Equal(expectedX, actor.X);
            Assert.InRange(actor.X, 870f, 879f);
            Assert.Equal(400 + groanRoll, actor.GroanCounter);
            Assert.Equal(expectedSpeed, actor.Speed);
            Assert.InRange(actor.Speed, primaryMin, primaryMax);
            Assert.Equal(expectedClip, actor.WalkAnimation);
            Assert.Equal(walk.AnimRateFps(expectedSpeed, expectedClip), actor.WalkRateFps, 4);
            Assert.True(actor.InPreVaultPhase);
            Assert.Equal(expectedNext, host.Rng.NextUInt32());
        }
    }

    [Fact]
    public void Z05_FlagWaveSpawn_KeepsBranchX870To879_DropsFlagBonus_AndStillClearsVariant()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var vault = definition.Vault!;
        var (primaryMin, primaryMax) = WalkerRange(definition);
        // Several seeds, including some where Rand(5)==0 so the branch clear is observable.
        for (uint seed = 1; seed <= 64; seed++)
        {
            var reference = new Mt19937(seed);
            var variant = reference.NextBelow(5) == 0;
            reference.NextBelow(40);
            reference.NextBelow(101);
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            reference.NextBelow(2);
            var expectedX = 870 + reference.NextBelow(10);
            var expectedSpeed = RollSpeed(reference, primaryMin, primaryMax);
            var expectedNext = reference.NextUInt32();

            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
                isPreview: false, rollInitializeSpawnX: true, isFlagWave: true);

            Assert.Equal(expectedX, actor.X);
            Assert.InRange(actor.X, 870f, 879f); // flag +40 is discarded by the branch override
            Assert.False(actor.Variant); // even when Rand(5)==0 (seed 1..64 includes such seeds)
            if (variant) Assert.False(actor.Variant);
            Assert.Equal(expectedSpeed, actor.Speed);
            Assert.Equal(expectedNext, host.Rng.NextUInt32());
        }
    }

    [Fact]
    public void Z05_Preview_ConsumesOriginalStream_Rand10AfterIdle_XStaysPinned_NoThirdSpeed()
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
            reference.NextBelow(5); // AddZombieInRow variant roll (final mVariant is forced 0)
            reference.NextBelow(40); // generic Initialize x roll, discarded (street slot pins X)
            var groanRoll = reference.NextBelow(101);
            // Initialize's only PickRandomSpeed before phase=0xB: ordinary .23...37 range.
            var expectedSpeed = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            // LoadReanim off-board idle runs before the type-3 branch at 0x522cb4.
            // 0x5244db..0x5244e7: Rand(4) is ALWAYS drawn before the anim_idle2 lookup; Z_05's
            // idle.variantAnimation is empty, so the roll is consumed but only anim_idle can win.
            Assert.Equal(string.Empty, idle.VariantAnimation);
            var idleVariantRoll = reference.NextBelow(4);
            var useVariant = !string.IsNullOrWhiteSpace(idle.VariantAnimation) && idleVariantRoll > 0;
            var rateMin = useVariant ? idle.VariantRateMin : idle.AnimationRateMin;
            var rateMax = useVariant ? idle.VariantRateMax : idle.AnimationRateMax;
            var expectedRate = rateMin + (float)reference.NextFloatRange(Math.Max(0f, rateMax - rateMin));
            var expectedStart = (float)reference.NextFloatRange(idle.StartTimeMax);
            // Branch 0x522cdb Rand(10) is consumed for previews too; anim_run + third speed are not.
            var branchRand10 = reference.NextBelow(10);
            var expectedNext = reference.NextUInt32();

            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(catalog, definition, seed, 1000f, 280f, 2, 0,
                aiEnabled: false, host, isPreview: true, rollInitializeSpawnX: true, isFlagWave: false);

            Assert.False(actor.Variant);
            Assert.Equal(400 + groanRoll, actor.GroanCounter);
            Assert.Equal(1000f, actor.X); // street-slot pin survives the discarded branch X
            Assert.Equal(expectedSpeed, actor.Speed);
            Assert.InRange(actor.Speed, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            Assert.False(actor.InPreVaultPhase);
            Assert.False(actor.Vaulted);
            Assert.Equal(useVariant ? idle.VariantAnimation : idle.Animation, actor.IdleAnimation);
            Assert.Equal(expectedRate, actor.IdleRateFps, 5);
            Assert.Equal(expectedStart, actor.IdleStartNormalized, 5);
            _ = branchRand10;
            Assert.Equal(expectedNext, host.Rng.NextUInt32());
        }
    }

    [Fact]
    public void PreVaultSpawnRoll_IsSelectedByVaultData_NotActorIdOrLegacyIndex()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        // Rename the actor and change its legacy type index. Nothing in the spawn path may
        // key the branch off either identity: the data fields are the only selector.
        definition.Id = "Z_33";
        definition.LegacyId = "FLAG_ZOMBIE";
        definition.LegacyIndex = 0x1A;
        var vault = definition.Vault!;
        var (primaryMin, primaryMax) = WalkerRange(definition);

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        reference.NextBelow(5);
        reference.NextBelow(40);
        reference.NextBelow(101);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        reference.NextBelow(2);
        var expectedX = 870 + reference.NextBelow(10);
        var expectedSpeed = RollSpeed(reference, primaryMin, primaryMax);
        var expectedNext = reference.NextUInt32();

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
            isPreview: false, rollInitializeSpawnX: true, isFlagWave: false);
        Assert.Equal(expectedX, actor.X);
        Assert.Equal(875f, actor.X);
        Assert.Equal(expectedSpeed, actor.Speed);
        Assert.Equal("anim_run", actor.WalkAnimation);
        Assert.True(actor.InPreVaultPhase);
        Assert.False(actor.Variant);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
    }

    [Fact]
    public void VaultSpawnRoll_WithoutDataOptIn_KeepsTwoRollFallback()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        // Without the vault opt-in the whole branch is off: no Rand(10), no 870 override,
        // no variant clear. This is a synthetic data mutation, not an original Z_05 path.
        definition.Vault!.EnterPreVaultOnSpawn = false;
        var (primaryMin, primaryMax) = WalkerRange(definition);

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        var expectedVariant = reference.NextBelow(5) == 0;
        var xRoll = reference.NextBelow(40);
        reference.NextBelow(101);
        _ = RollSpeed(reference, primaryMin, primaryMax);
        var expectedSpeed = RollSpeed(reference, primaryMin, primaryMax);
        reference.NextBelow(2);
        var expectedNext = reference.NextUInt32();

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
            isPreview: false, rollInitializeSpawnX: true, isFlagWave: false);
        Assert.Equal(expectedVariant, actor.Variant);
        Assert.Equal(780f + xRoll, actor.X); // generic 780+Rand(40), no branch override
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
        // Pinned scripted spawn (explicit x=600): the caller-authored placement seam keeps X
        // and does not draw the generic Rand(40) placement; the Z05 data branch below still
        // consumes its original Rand(10) before the kept third PickRandomSpeed.
        reference.NextBelow(5);
        reference.NextBelow(101);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        reference.NextBelow(2);
        _ = reference.NextBelow(10); // branch Rand(10)=x870+roll, even for this pinned-position spawn
        var spawnSpeed = RollSpeed(reference, primaryMin, primaryMax);

        // Pinned explicit x=600 keeps the scripted placement; the branch draws are still consumed.
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 600f, 280f, 2, 0, true, host);
        Assert.Equal(600f, actor.X);
        Assert.True(actor.SpawnXIsPinned);
        Assert.Equal(spawnSpeed, actor.Speed);
        Assert.False(actor.Variant);

        var guard = 0;
        while (actor.Phase == ActorPhase.Walking && guard++ < 80)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
        }
        Assert.Equal(ActorPhase.Vaulting, actor.Phase);
        var vaultStartTick = host.Tick;
        for (var i = 0; i < vault.JumpDurationTicks; i++)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
        }

        Assert.True(actor.Vaulted);
        Assert.Equal(ActorPhase.Walking, actor.Phase);
        // r46 / R45A-02: while Vaulting, local UpdateZombiePolevaulter fires two timed
        // Foley calls before the landing rolls: 0.2 -> FOLEY_GRASSSTEP (type 0x4A, pitch 2.0),
        // 0.4 -> FOLEY_POLEVAULT (type 0x4E, pitch 5.0). anim_jump (43f at 24fps) reaches
        // them on Vaulting ticks 36 and 72. PlantHost.PlayCue mirrors the production
        // AudioDirector Foley path on the same shared RNG, so each accepted request draws
        // RandFloat(range) then Rand(1) BEFORE the post-vault PickRandomSpeed/Rand(2).
        Assert.Equal(new[] { "grassstep", "polevault" }, host.Cues);
        Assert.Equal(2, host.FoleyRecords.Count);
        Assert.Equal(new[] { "grassstep", "polevault" }, host.FoleyRecords.Select(r => r.Cue));
        Assert.Equal(new[] { 0x4A, 0x4E }, host.FoleyRecords.Select(r => r.FoleyType));
        Assert.Equal(new[] { vaultStartTick + 36, vaultStartTick + 72 }, host.FoleyRecords.Select(r => r.Tick));
        Assert.All(host.FoleyRecords, r => Assert.True(r.Accepted && r.PitchDrawn && r.VariantDrawn));
        var expectedGrassPitch = (float)(reference.NextUInt31() / 2147483647.0 * 2.0);
        Assert.Equal(0, reference.NextBelow(1));
        var expectedPolePitch = (float)(reference.NextUInt31() / 2147483647.0 * 5.0);
        Assert.Equal(0, reference.NextBelow(1));
        Assert.Equal(expectedGrassPitch, host.FoleyRecords[0].PitchSemitones);
        Assert.Equal(expectedPolePitch, host.FoleyRecords[1].PitchSemitones);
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
        private readonly Dictionary<int, List<FoleyVoiceState>> _foleyPools = new();
        public List<(string Cue, int Tick, int FoleyType, bool Accepted, bool PitchDrawn, float PitchSemitones, bool VariantDrawn, int Variant)> FoleyRecords { get; } = new();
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
        public void PlayCue(string cue)
        {
            Cues.Add(cue);
            if (!FoleyCueTable.TryGet(cue, out var spec))
                return; // non-Foley cues never touch the shared board Rng
            if (!_foleyPools.TryGetValue(spec.FoleyType, out var voices))
                _foleyPools[spec.FoleyType] = voices = new List<FoleyVoiceState>();
            // r46: mirror production AudioDirector.PlayFoleyCue (FoleyRules.Plan on the
            // shared host Rng at the current update count, per-FoleyType voice state).
            var attempt = FoleyRules.Plan(Rng, Tick, voices, spec.VariantCount, spec.PitchRange,
                spec.PitchBeforeCore, spec.Loop, spec.OneAtATime);
            if (attempt.Accepted && !attempt.Reused)
            {
                while (voices.Count <= attempt.SlotIndex)
                    voices.Add(new FoleyVoiceState(false, 0));
                voices[attempt.SlotIndex] = new FoleyVoiceState(true, Tick);
            }
            FoleyRecords.Add((cue, Tick, spec.FoleyType, attempt.Accepted, attempt.PitchDrawn,
                attempt.PitchSemitones, attempt.VariantDrawn, attempt.VariantIndex));
        }
    }
}
