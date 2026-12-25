using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round108 W5-M3: Z22 spawn/eating RNG order, carrying StopEating, KERNEL/BUTTER impact Foley.</summary>
public class W5M3R108Tests
{
    private static ActorInstance Spawn(string id, NullActorHost host, long handle)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        return ActorSimulation.Spawn(catalog, catalog.Get(id), handle, 330f, 100f, 0, 0, true, host);
    }

    [Fact]
    public void Z22_OnBoardSpawn_ConsumesExactSourceFourDraws_FinalCarrySpeedUsesRawDraw6()
    {
        const uint seed = 0x10701u;
        var host = new NullActorHost(seed);
        var z = Spawn("Z_22", host, 0x10701);
        // Raw MT order: #1 variant, #2 groan, #3 generic speed, #4 generic speed,
        // #5 Rand(2) walk variant, #6 final carrying speed .79..81. Exactly six raw draws.
        var reference = new Mt19937(seed);
        for (var i = 0; i < 6; i++) reference.NextUInt32();
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        Assert.Equal(0xF49DDD0F154C03C0UL, host.Rng.StateHash());
        var speedRef = new Mt19937(seed);
        for (var i = 0; i < 5; i++) speedRef.NextUInt32();
        var expectedSpeed = 0.79f + (float)speedRef.NextFloatRange(0.81f - 0.79f);
        Assert.Equal(expectedSpeed, z.Speed);
        Assert.InRange(z.Speed, 0.79f, 0.81f);
        Assert.Equal(0.79801314f, z.Speed, 6);
        Assert.True(z.LadderCarrying);
        Assert.Equal("anim_ladderwalk", z.WalkAnimation);
        // Next host draw is raw #7, matching the source state after six draws.
        Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
    }

    [Fact]
    public void LadderCarrying_EatingRestore_UsesOneCarrySpeedDraw_NoRand2()
    {
        const uint seed = 0x10801u;
        var host = new NullActorHost(seed);
        var reference = new NullActorHost(seed);
        var z = Spawn("Z_22", host, 0x10801);
        _ = Spawn("Z_22", reference, 0x10801);
        Assert.Equal(reference.Rng.StateHash(), host.Rng.StateHash());
        z.Phase = ActorPhase.Attacking;
        z.EatingActive = true; // R110 true mIsEating; Phase Attacking alone is only the pose
        z.EatAnimTime = 0.42f;
        z.EatAnimLastTime = 0.31f;
        var speedBefore = z.Speed;
        Assert.True(z.WalkHardCutPending); // running StartWalkAnim(0) at spawn is a hard cut
        z.GetComponent<WalkerComponent>()!.Tick(z, new ActorContext(z, host));
        var expectedSpeed = 0.79f + (float)reference.Rng.NextFloatRange(0.81f - 0.79f);
        Assert.Equal(expectedSpeed, z.Speed);
        Assert.NotEqual(speedBefore, z.Speed);
        Assert.Equal(reference.Rng.StateHash(), host.Rng.StateHash()); // exactly one carry speed draw
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.Equal("anim_ladderwalk", z.WalkAnimation);
        Assert.Equal(0f, z.EatAnimTime);
        Assert.Equal(-1f, z.EatAnimLastTime);
        Assert.True(z.LadderCarrying);
        Assert.False(z.WalkHardCutPending); // StopEating StartWalkAnim(20), not hard cut
    }

    [Fact]
    public void LadderCarrying_StopEatingForDeath_AlsoDrawsOneCarrySpeedOnly()
    {
        const uint seed = 0x10802u;
        var host = new NullActorHost(seed);
        var reference = new NullActorHost(seed);
        var z = Spawn("Z_22", host, 0x10802);
        _ = Spawn("Z_22", reference, 0x10802);
        var speedBefore = z.Speed;
        z.GetComponent<WalkerComponent>()!.RollStopEatingForDeath(z, host);
        var expectedSpeed = 0.79f + (float)reference.Rng.NextFloatRange(0.81f - 0.79f);
        Assert.Equal(expectedSpeed, z.Speed);
        Assert.NotEqual(speedBefore, z.Speed);
        Assert.Equal(reference.Rng.StateHash(), host.Rng.StateHash());
        Assert.Equal("anim_ladderwalk", z.WalkAnimation);
        Assert.True(z.LadderCarrying);
        Assert.False(z.WalkHardCutPending); // StopEating(20) still sets blend20 before death clip
    }

    [Fact]
    public void ArmorFoley_KernelAndButter_ImpactCueMatrix_MatchesSource()
    {
        // KERNEL: only FOLEY_KERNEL_SPLAT; suppress helmet cue and generic splat.
        foreach (var helmet in new[] { 0, 1, 2, 3, 4 })
            Assert.Equal(new[] { "kernel_splat" }, ArmorFoley.ProjectileImpactCuesFor("KERNEL", helmet));
        // BUTTER: its row first; helmet cue remains; generic splat suppressed.
        Assert.Equal(new[] { "butter" }, ArmorFoley.ProjectileImpactCuesFor("BUTTER", 0));
        Assert.Equal(new[] { "butter", "plastichit" }, ArmorFoley.ProjectileImpactCuesFor("BUTTER", 1));
        Assert.Equal(new[] { "butter", "plastichit" }, ArmorFoley.ProjectileImpactCuesFor("BUTTER", 3));
        Assert.Equal(new[] { "butter", "plastichit" }, ArmorFoley.ProjectileImpactCuesFor("BUTTER", 4));
        Assert.Equal(new[] { "butter", "shield_hit" }, ArmorFoley.ProjectileImpactCuesFor("BUTTER", 2));
        // Targetless ground uses helmet none; generic orb behavior unchanged.
        Assert.Equal(new[] { "kernel_splat" }, ArmorFoley.ProjectileImpactCuesFor("KERNEL"));
        Assert.Equal(new[] { "butter" }, ArmorFoley.ProjectileImpactCuesFor("BUTTER"));
        Assert.Equal(new[] { "plastichit", "hit" }, ArmorFoley.ProjectileImpactCues(1));
        Assert.Equal(new[] { "hit" }, ArmorFoley.ProjectileImpactCues(0));
    }

    [Fact]
    public void FoleyTable_KernelButterRows_HaveSourcePitchCandidatesAndRngOrder()
    {
        var kernel = FoleyCueTable.Get("kernel_splat");
        Assert.Equal(32, kernel.FoleyType);
        Assert.Equal(10f, kernel.PitchRange);
        Assert.Equal(new[] { "kernelpult.ogg", "kernelpult2.ogg" }, kernel.Candidates);
        var butter = FoleyCueTable.Get("butter");
        Assert.Equal(43, butter.FoleyType);
        Assert.Equal(2f, butter.PitchRange);
        Assert.Equal(new[] { "butter.ogg" }, butter.Candidates);
        // Accepted row: wrapper pitch (RandFloat) before core, then Rand(candidate count).
        const uint seed = 0x10803u;
        var rng = new Mt19937(seed);
        var reference = new Mt19937(seed);
        var attempt = FoleyRules.Plan(rng, 1000, Array.Empty<FoleyVoiceState>(), kernel.VariantCount, kernel.PitchRange, kernel.PitchBeforeCore);
        var pitch = (float)(reference.NextUInt31() / 2147483647.0 * kernel.PitchRange);
        var variant = reference.NextBelow(kernel.VariantCount);
        Assert.True(attempt.Accepted);
        Assert.Equal(pitch, attempt.PitchSemitones);
        Assert.Equal(variant, attempt.VariantIndex);
        Assert.Equal(reference.StateHash(), rng.StateHash());
        var rng2 = new Mt19937(seed);
        var attempt2 = FoleyRules.Plan(rng2, 1000, Array.Empty<FoleyVoiceState>(), butter.VariantCount, butter.PitchRange, butter.PitchBeforeCore);
        var reference2 = new Mt19937(seed);
        var pitch2 = (float)(reference2.NextUInt31() / 2147483647.0 * butter.PitchRange);
        var variant2 = reference2.NextBelow(butter.VariantCount);
        Assert.True(attempt2.Accepted);
        Assert.Equal(pitch2, attempt2.PitchSemitones);
        Assert.Equal(variant2, attempt2.VariantIndex);
        Assert.Equal(reference2.StateHash(), rng2.StateHash());
    }

    [Fact]
    public void RuntimeSlice_ContainsByteExactButterAndKernelpultOggs()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "assets_local", "generated", "startup_slice", "sounds"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var root = Path.Combine(dir!.FullName, "assets_local", "generated", "startup_slice", "sounds");
        var expected = new (string File, int Size, string Sha)[ ]
        {
            ("butter.ogg", 16569, "F55D9FAF0C35247EBEB67C0C4081DB95A4CC8FA4AF4C63A4B07342AE7960051D"),
            ("kernelpult.ogg", 6047, "1C555F280B60985DF802EC676C455ABA2B2A82F2E8EF15754F53FC49EEFD02AD"),
            ("kernelpult2.ogg", 8295, "4F152B11EC89EC766BC728FBF36C7C64DCF0ADE7AC6160C7B922519367D4FC8B"),
        };
        foreach (var e in expected)
        {
            var path = Path.Combine(root, e.File);
            Assert.True(File.Exists(path), path);
            Assert.Equal(e.Size, new FileInfo(path).Length);
            Assert.Equal(e.Sha, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
        }
    }
}
