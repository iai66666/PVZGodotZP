using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r44 / critic R43A-01 + R43A-02(1): the REAL Zombie::Initialize stream on one shared RNG.
/// Board::AddZombieInRow variant Rand(5) -> Zombie::Initialize x = data(780) + Rand(40)
/// (+40 flag wave) -> groan Rand(101)+400 -> PickRandomSpeed #1 .23..37 -> StartWalkAnim
/// PickRandomSpeed #2 .23..37 + Rand(2) -> [data branch Z_05: mVariant=0, x=870+Rand(10),
/// anim_run + PickRandomSpeed #3 .66..68]. r43 drew x before variant (swapped tokens) and
/// omitted both Rand(40) and the branch Rand(10) from its reference oracle.
/// </summary>
public class SpawnRngR44Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static float RollSpeed(Mt19937 rng, float min, float max) =>
        max > min ? min + (float)rng.NextFloatRange(max - min) : min;

    [Fact]
    public void SpawnBranchData_IsDeclaredOnlyByZ05_GenericPlacementIsUniversal()
    {
        var catalog = Catalog;
        Assert.Equal(33, catalog.Zombies.Count);
        foreach (var zombie in catalog.Zombies)
        {
            Assert.Equal(780f, zombie.InitializeSpawnX);
            Assert.Equal(40, zombie.InitializeSpawnXRandomRange);
            Assert.Equal(40f, zombie.FlagWaveSpawnXBonus);
            if (zombie.Id == "Z_05")
            {
                Assert.Equal(870f, zombie.SpawnX);
                Assert.Equal(10, zombie.SpawnXRandomRange);
                Assert.True(zombie.ForceNoVariant);
                Assert.True(zombie.Vault!.EnterPreVaultOnSpawn);
                Assert.True(ZombieSpawnRules.HasInitializeBranch(zombie, zombie.Vault));
            }
            else
            {
                Assert.Null(zombie.SpawnX);
                Assert.Equal(0, zombie.SpawnXRandomRange);
                Assert.False(zombie.ForceNoVariant);
                Assert.False(ZombieSpawnRules.HasInitializeBranch(zombie, zombie.Vault));
            }
        }
    }

    [Fact]
    public void OrdinaryWaveZombie_Seed20261216_VariantThenX40ThenGroan_NotSwapped()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_01");
        var walk = definition.Walk!;
        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        var variantRoll = reference.NextBelow(5);
        var xRoll = reference.NextBelow(40);
        var groanRoll = reference.NextBelow(101);
        var discardedSpeed = RollSpeed(reference, definition.SpeedMin, definition.SpeedMax);
        var keptSpeed = RollSpeed(reference, definition.SpeedMin, definition.SpeedMax);
        var clipRoll = reference.NextBelow(2);
        var expectedNext = reference.NextUInt32();

        // Critic r43 original-order numbers for this seed (r43 actual runtime had x=793, variantRoll=2).
        Assert.Equal(3, variantRoll);
        Assert.Equal(17, xRoll);
        Assert.Equal(797, 780 + xRoll);
        Assert.Equal(23, groanRoll);
        Assert.Equal(423, 400 + groanRoll);
        _ = discardedSpeed;

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
            rollInitializeSpawnX: true, isFlagWave: false);
        Assert.False(actor.Variant);
        Assert.Equal(797f, actor.X);
        Assert.Equal(423, actor.GroanCounter);
        Assert.Equal(keptSpeed, actor.Speed);
        Assert.Equal(clipRoll == 0 ? walk.AlternativeAnimation : walk.Animation, actor.WalkAnimation);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
    }

    [Fact]
    public void OrdinaryWaveZombie_FlagWaveAddsDataBonus40_NonFlagStays780To819_AllTokensMatch()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_01");
        for (uint seed = 1; seed <= 64; seed++)
        {
            foreach (var flag in new[] { false, true })
            {
                var reference = new Mt19937(seed);
                var expectedVariant = reference.NextBelow(5) == 0;
                var xRoll = reference.NextBelow(40);
                var expectedX = 780 + xRoll + (flag ? definition.FlagWaveSpawnXBonus : 0f);
                reference.NextBelow(101);
                _ = RollSpeed(reference, definition.SpeedMin, definition.SpeedMax);
                _ = RollSpeed(reference, definition.SpeedMin, definition.SpeedMax);
                reference.NextBelow(2);
                var expectedNext = reference.NextUInt32();

                var host = new NullActorHost(seed);
                var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
                    rollInitializeSpawnX: true, isFlagWave: flag);
                Assert.Equal(expectedVariant, actor.Variant);
                Assert.Equal(expectedX, actor.X);
                if (flag) Assert.InRange(actor.X, 820f, 859f);
                else Assert.InRange(actor.X, 780f, 819f);
                Assert.Equal(expectedNext, host.Rng.NextUInt32());
            }
        }
    }

    [Fact]
    public void SpawnBranch_UsesMutatedDefinitionData_NotActorIdLegacyIndexOrHardcodedNumbers()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        definition.Id = "Z_32";
        definition.LegacyId = "BUCKETHEAD_ZOMBIE";
        definition.LegacyIndex = 2;
        definition.InitializeSpawnX = 700f;
        definition.InitializeSpawnXRandomRange = 20;
        definition.FlagWaveSpawnXBonus = 7.5f;
        definition.SpawnX = 900f;
        definition.SpawnXRandomRange = 5;
        definition.ForceNoVariant = false;
        var vault = definition.Vault!;
        var walker = definition.FindComponent("walker")!;
        var min = walker.GetFloat("speedMin", 0.66f);
        var max = walker.GetFloat("speedMax", 0.68f);

        var sawVariantTrue = false;
        for (uint seed = 1; seed <= 64; seed++)
        {
            var reference = new Mt19937(seed);
            var expectedVariant = reference.NextBelow(5) == 0;
            var genericX = 700 + reference.NextBelow(20) + 7.5f; // discarded by the branch
            reference.NextBelow(101);
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
            reference.NextBelow(2);
            var expectedX = 900 + reference.NextBelow(5);
            var expectedSpeed = RollSpeed(reference, min, max);
            var expectedNext = reference.NextUInt32();
            _ = genericX;

            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(catalog, definition, seed, 0f, 280f, 2, 0, true, host,
                rollInitializeSpawnX: true, isFlagWave: true);
            Assert.Equal(expectedVariant, actor.Variant); // forceNoVariant=false: Rand(5) result survives
            if (expectedVariant) sawVariantTrue = true;
            Assert.InRange(actor.X, 900f, 904f);
            Assert.Equal(expectedX, actor.X); // 870 hardcode / flag +40 would fail here
            Assert.Equal(expectedSpeed, actor.Speed);
            Assert.True(actor.InPreVaultPhase);
            Assert.Equal(expectedNext, host.Rng.NextUInt32());
        }
        Assert.True(sawVariantTrue, "no seed in 1..64 produced Rand(5)==0; forceNoVariant=false was not observable");
    }

    [Fact]
    public void PinnedScriptedSpawn_KeepsExplicitX_NoGenericXDraw_ButBranchStillDrawsRand10()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var vault = definition.Vault!;
        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        var variant = reference.NextBelow(5) == 0;
        var groanRoll = reference.NextBelow(101);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        _ = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        reference.NextBelow(2);
        var branchRoll = reference.NextBelow(10);
        var keptSpeed = RollSpeed(reference, 0.66f, 0.68f);
        var expectedNext = reference.NextUInt32();

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 600f, 280f, 2, 0, true, host);
        Assert.Equal(600f, actor.X);
        Assert.True(actor.SpawnXIsPinned);
        Assert.False(actor.Variant); // branch clears it even for a scripted pinned spawn
        Assert.Equal(400 + groanRoll, actor.GroanCounter);
        Assert.Equal(keptSpeed, actor.Speed);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
        _ = variant;
        _ = branchRoll;
    }
}
