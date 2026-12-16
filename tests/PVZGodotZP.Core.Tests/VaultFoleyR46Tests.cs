using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r46 / R45A-02 — pole-vaulter anim_jump timed-event Foley (local r10_cn.exe 1.0.0.1051):
///   * UpdateZombiePolevaulter 0x525dc0 checks Reanimation::ShouldTriggerTimedEvent(0.2)
///     at 0x526038 and (0.4) at 0x5260a5 while IN_VAULT; on a hit 0x526090 plays
///     FOLEY_GRASSSTEP (0x4A, table row 74 pitchRange 2.0, one candidate grassstep.ogg)
///     and 0x5260fd plays FOLEY_POLEVAULT (0x4E, row 78 pitchRange 5.0, polevault.ogg).
///     Both call sites draw RandFloat(pitchRange) at 0x526075/0x5260e2 BEFORE core
///     0x515020, which draws Rand(1) only when the 8-slot/10-update guard admits it.
///   * The cues/times live in VaultDefinition.TimedCues (actors.json vault.timedCues), so
///     no actor id, legacy type index or level id selects the sounds.
///   * PLAY_ONCE_AND_HOLD anim_jump (43 frames at 24 fps) reaches mAnimTime 0.2 on the
///     36th Vaulting tick and 0.4 on the 72nd; the landing tick does not re-fire them.
///   * Two vaulters queued within 9 updates still draw both wrapper pitch floats but the
///     second same-type core request is rejected (no Rand(1)); repeated vaults after the
///     guard window each draw 4 shared tokens (2 cues x pitch + candidate).
/// </summary>
public class VaultFoleyR46Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance SpawnVaulter(ActorCatalog catalog, FoleyVaultHost host, uint handle, float x)
    {
        var definition = catalog.Get("Z_05");
        return ActorSimulation.Spawn(catalog, definition, handle, x, 280f, 2, 0, true, host);
    }

    private static void StepToVault(ActorInstance actor, FoleyVaultHost host)
    {
        for (var guard = 0; actor.Phase == ActorPhase.Walking && guard < 200; guard++)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
        }
        Assert.Equal(ActorPhase.Vaulting, actor.Phase);
        Assert.Equal(0, actor.VaultElapsedTicks);
    }

    [Fact]
    public void Data_Z05VaultTimedCues_AreGrassstepAt02_AndPolevaultAt04()
    {
        var vault = Catalog.Get("Z_05").Vault!;
        Assert.Equal(2, vault.TimedCues.Count);
        Assert.Equal(0.2f, vault.TimedCues[0].Time, 5);
        Assert.Equal("grassstep", vault.TimedCues[0].Cue);
        Assert.Equal(0.4f, vault.TimedCues[1].Time, 5);
        Assert.Equal("polevault", vault.TimedCues[1].Cue);
        Assert.Equal(43, vault.JumpFrameCount);
        Assert.Equal(24f, vault.JumpRateFps, 4);
        Assert.Equal(180, vault.JumpDurationTicks);

        var grass = FoleyCueTable.Get("grassstep");
        Assert.Equal(0x4A, grass.FoleyType);
        Assert.Equal(2f, grass.PitchRange);
        Assert.Equal(new[] { "grassstep.ogg" }, grass.Candidates);
        Assert.True(grass.PitchBeforeCore);
        Assert.False(grass.Loop);
        Assert.False(grass.OneAtATime);

        var pole = FoleyCueTable.Get("polevault");
        Assert.Equal(0x4E, pole.FoleyType);
        Assert.Equal(5f, pole.PitchRange);
        Assert.Equal(new[] { "polevault.ogg" }, pole.Candidates);
        Assert.True(pole.PitchBeforeCore);
        Assert.False(pole.Loop);
        Assert.False(pole.OneAtATime);
    }

    [Fact]
    public void Vault_EmitsGrassstepAtElapsed36_AndPolevaultAtElapsed72_WithFourSharedDrawsBeforeLandingRolls()
    {
        var catalog = Catalog;
        var host = new FoleyVaultHost(20261216u, new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300));
        var actor = SpawnVaulter(catalog, host, 1, 600f);
        StepToVault(actor, host);
        var vaultStartTick = host.Tick;
        Assert.Empty(host.Records);
        Assert.Equal(0f, actor.VaultAnimTime);
        Assert.Equal(-1f, actor.VaultAnimLastTime);

        // Independent stream reference from the post-trigger-tick state: each accepted
        // PlayFoleyPitch call is RandFloat(range) then Rand(1).
        var reference = host.Rng.Clone();
        var expectedGrassPitch = (float)(reference.NextUInt31() / 2147483647.0 * 2.0);
        var expectedGrassVariant = reference.NextBelow(1);
        var expectedPolePitch = (float)(reference.NextUInt31() / 2147483647.0 * 5.0);
        var expectedPoleVariant = reference.NextBelow(1);

        // Vaulting ticks 1..179: cues at 36 and 72 only; every other tick is RNG-silent.
        for (var elapsed = 1; elapsed <= 179; elapsed++)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
            Assert.Equal(ActorPhase.Vaulting, actor.Phase);
            Assert.Equal(elapsed, actor.VaultElapsedTicks);
            if (elapsed == 36)
            {
                Assert.Single(host.Records);
                Assert.Equal("grassstep", host.Records[0].Cue);
                Assert.Equal(vaultStartTick + 36, host.Records[0].Tick);
                Assert.Equal(expectedGrassPitch, host.Records[0].PitchSemitones);
                Assert.True(host.Records[0].Accepted);
                Assert.True(host.Records[0].PitchDrawn);
                Assert.True(host.Records[0].VariantDrawn);
                Assert.Equal(expectedGrassVariant, host.Records[0].VariantIndex);
            }
            else if (elapsed == 72)
            {
                Assert.Equal(2, host.Records.Count);
                Assert.Equal("polevault", host.Records[1].Cue);
                Assert.Equal(vaultStartTick + 72, host.Records[1].Tick);
                Assert.Equal(expectedPolePitch, host.Records[1].PitchSemitones);
                Assert.True(host.Records[1].Accepted);
                Assert.True(host.Records[1].PitchDrawn);
                Assert.True(host.Records[1].VariantDrawn);
                Assert.Equal(expectedPoleVariant, host.Records[1].VariantIndex);
            }
            else
            {
                Assert.Equal(elapsed < 36 ? 0 : elapsed < 72 ? 1 : 2, host.Records.Count);
            }
        }

        // Exactly the four Foley raw draws by the last IN_VAULT tick, nothing else.
        Assert.Equal(2, host.Records.Count);
        Assert.Equal(new[] { vaultStartTick + 36, vaultStartTick + 72 }, host.Records.Select(r => r.Tick));
        Assert.Equal(new[] { 0x4A, 0x4E }, host.Records.Select(r => r.FoleyType));
        Assert.Equal(new[] { 0, 0 }, host.Records.Select(r => r.VariantIndex));
        Assert.All(host.Records, r => Assert.Equal(0, r.SlotIndex));
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        Assert.Equal(HashNext3(reference), HashNext3(host.Rng));

        // Tick 180: landing rolls happen AFTER the timed-event checks, and no cue fires again.
        var expectedPostSpeed = 0.23f + (float)reference.NextFloatRange(0.37 - 0.23);
        _ = reference.NextBelow(2); // anim_walk2 is absent; Rand(2) is still consumed
        host.Tick++;
        ActorSimulation.Step(actor, host);
        Assert.True(actor.Vaulted);
        Assert.Equal(ActorPhase.Walking, actor.Phase);
        Assert.Equal(2, host.Records.Count);
        Assert.Equal(expectedPostSpeed, actor.Speed);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void RepeatedVaults_OnTheSameHost_EachAcceptedAndFourDrawsPerVault()
    {
        var catalog = Catalog;
        var host = new FoleyVaultHost(424242u, new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300));
        var vault = catalog.Get("Z_05").Vault!;
        var allAccepted = 0;
        for (uint round = 1; round <= 3; round++)
        {
            var actor = SpawnVaulter(catalog, host, round, 600f);
            StepToVault(actor, host);
            var startTick = host.Tick;
            var before = host.Records.Count;
            for (var elapsed = 1; elapsed <= vault.JumpDurationTicks; elapsed++)
            {
                host.Tick++;
                ActorSimulation.Step(actor, host);
            }
            Assert.True(actor.Vaulted);
            var roundRecords = host.Records.Skip(before).ToList();
            Assert.Equal(2, roundRecords.Count);
            Assert.Equal(new[] { "grassstep", "polevault" }, roundRecords.Select(r => r.Cue));
            Assert.Equal(new[] { startTick + 36, startTick + 72 }, roundRecords.Select(r => r.Tick));
            Assert.All(roundRecords, r => Assert.True(r.Accepted && r.PitchDrawn && r.VariantDrawn));
            Assert.InRange(roundRecords[0].PitchSemitones, 0f, 2f);
            Assert.InRange(roundRecords[1].PitchSemitones, 0f, 5f);
            allAccepted += roundRecords.Count;
        }
        Assert.Equal(6, allAccepted);
        // Fresh vaults are >10 updates apart: no candidate was blocked by the guard.
        Assert.All(host.Records, r => Assert.True(r.VariantDrawn && r.Accepted));
    }

    [Fact]
    public void VaultTimedCues_AreSelectedOnlyByVaultData_NotActorIdOrLegacyType()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        // Same hostile rename/mutation pattern as the spawn-branch oracle: nothing in the
        // timing path may key off the actor identity. Only the VaultDefinition data changes.
        definition.Id = "Z_99";
        definition.LegacyId = "ZOMBIE";
        definition.LegacyIndex = 0;
        var vault = definition.Vault!;
        vault.TimedCues = new List<VaultTimedCueDefinition>
        {
            new() { Time = 0.5f, Cue = "bigchomp" },
        };
        var host = new FoleyVaultHost(777u, new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300));
        var actor = ActorSimulation.Spawn(catalog, definition, 9, 600f, 280f, 2, 0, true, host);
        StepToVault(actor, host);
        var startTick = host.Tick;
        for (var elapsed = 1; elapsed <= vault.JumpDurationTicks; elapsed++)
        {
            host.Tick++;
            ActorSimulation.Step(actor, host);
        }
        Assert.True(actor.Vaulted);
        Assert.Single(host.Records);
        Assert.Equal("bigchomp", host.Records[0].Cue);
        // 0.5 falls in the interval ((n-1)*24*.01/43, n*24*.01/43] for n=90 only.
        Assert.Equal(startTick + 90, host.Records[0].Tick);
        Assert.Equal(-2f, FoleyCueTable.Get("bigchomp").PitchRange);
        Assert.True(host.Records[0].PitchSemitones < 0f);
        Assert.True(host.Records[0].Accepted && host.Records[0].VariantDrawn);
        Assert.DoesNotContain("grassstep", host.Cues);
        Assert.DoesNotContain("polevault", host.Cues);
    }

    [Fact]
    public void QueuedVaulters_WithinGuardWindow_PayBothWrapperPitches_ButOnlyOneCandidatePerType()
    {
        // Two Z_05 actors spawned in the same tick at the same X, stepped A then B. Their
        // speeds differ by <.02 px/tick so both reach the vault frame event within a few
        // ticks; search a bounded deterministic seed range for a pair inside the 9-update
        // guard (the same relationship holds for any queued pair offset 0..9).
        var catalog = Catalog;
        uint? chosenSeed = null;
        int chosenDelta = -1;
        FoleyVaultHost? chosenHost = null;
        for (uint seed = 1; seed <= 256 && chosenSeed is null; seed++)
        {
            var host = new FoleyVaultHost(seed, new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300));
            var a = SpawnVaulter(catalog, host, 1, 600f);
            var b = SpawnVaulter(catalog, host, 2, 600f);
            var trigA = -1; var trigB = -1;
            for (var t = 0; t < 500 && !(a.Vaulted && b.Vaulted); t++)
            {
                host.Tick++;
                ActorSimulation.Step(a, host);
                if (trigA < 0 && a.Phase == ActorPhase.Vaulting) trigA = host.Tick;
                ActorSimulation.Step(b, host);
                if (trigB < 0 && b.Phase == ActorPhase.Vaulting) trigB = host.Tick;
            }
            Assert.True(a.Vaulted && b.Vaulted);
            Assert.True(trigA > 0 && trigB > 0);
            var delta = Math.Abs(trigB - trigA);
            if (delta < 9)
            {
                chosenSeed = seed; chosenDelta = delta; chosenHost = host;
            }
        }
        Assert.True(chosenSeed.HasValue, "no queued pair with trigger delta < 9 found in seeds 1..256");
        var h = chosenHost!;
        // 4 cue requests reached the audio path (two per vaulter).
        Assert.Equal(new[] { "grassstep", "grassstep", "polevault", "polevault" }, h.Cues);
        var grass = h.Records.Where(r => r.Cue == "grassstep").ToList();
        var pole = h.Records.Where(r => r.Cue == "polevault").ToList();
        Assert.Equal(2, grass.Count); Assert.Equal(2, pole.Count);
        Assert.Equal(chosenDelta, grass[1].Tick - grass[0].Tick);
        Assert.Equal(chosenDelta, pole[1].Tick - pole[0].Tick);
        // Wrapper RandFloat(range) is consumed before core even when the core rejects.
        Assert.All(grass.Concat(pole), r => Assert.True(r.PitchDrawn));
        Assert.InRange(grass[0].PitchSemitones, 0f, 2f);
        Assert.InRange(grass[1].PitchSemitones, 0f, 2f);
        Assert.InRange(pole[0].PitchSemitones, 0f, 5f);
        Assert.InRange(pole[1].PitchSemitones, 0f, 5f);
        // Only the first same-type request inside the 10-update window draws Rand(1).
        Assert.True(grass[0].Accepted && grass[0].VariantDrawn);
        Assert.False(grass[1].Accepted); Assert.False(grass[1].VariantDrawn);
        Assert.True(pole[0].Accepted && pole[0].VariantDrawn);
        Assert.False(pole[1].Accepted); Assert.False(pole[1].VariantDrawn);
        Assert.Equal(2, h.Records.Count(r => r.Accepted && r.VariantDrawn));
        Assert.Equal(4, h.Records.Count(r => r.PitchDrawn));
        Assert.Equal(2, h.Records.Count(r => !r.Accepted && r.PitchDrawn && !r.VariantDrawn));
    }

    private static string HashNext3(Mt19937 rng)
    {
        var clone = rng.Clone();
        return string.Join(",", Enumerable.Range(0, 3).Select(_ => clone.NextUInt32().ToString()));
    }

    private sealed class FoleyRecord
    {
        public string Cue { get; init; } = string.Empty;
        public int Tick { get; init; }
        public int FoleyType { get; init; }
        public bool PitchDrawn { get; init; }
        public float PitchSemitones { get; init; }
        public bool VariantDrawn { get; init; }
        public int VariantIndex { get; init; }
        public int SlotIndex { get; init; }
        public bool Accepted { get; init; }
    }

    /// <summary>
    /// Test host that mirrors production AudioDirector.PlayFoleyCue: a Foley cue name
    /// consumes host.Rng with FoleyRules.Plan at the current 100 Hz host.Tick, honours the
    /// per-FoleyType guard/pool, and records the exact simulated result. Non-Foley cues
    /// never touch the board stream.
    /// </summary>
    private sealed class FoleyVaultHost : IActorHost
    {
        private readonly Dictionary<int, List<FoleyVoiceState>> _pools = new();

        public FoleyVaultHost(uint seed, ActorTarget? plant)
        {
            Rng = new Mt19937(seed);
            Plant = plant;
        }

        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorTarget? Plant { get; set; }
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public List<FoleyRecord> Records { get; } = new();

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
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);

        public void PlayCue(string cue)
        {
            Cues.Add(cue);
            if (!FoleyCueTable.TryGet(cue, out var spec))
                return;
            if (!_pools.TryGetValue(spec.FoleyType, out var voices))
                _pools[spec.FoleyType] = voices = new List<FoleyVoiceState>();
            var attempt = FoleyRules.Plan(Rng, Tick, voices, spec.VariantCount, spec.PitchRange,
                spec.PitchBeforeCore, spec.Loop, spec.OneAtATime);
            if (attempt.Accepted && !attempt.Reused)
            {
                while (voices.Count <= attempt.SlotIndex)
                    voices.Add(new FoleyVoiceState(false, 0));
                voices[attempt.SlotIndex] = new FoleyVoiceState(true, Tick);
            }
            Records.Add(new FoleyRecord
            {
                Cue = cue,
                Tick = Tick,
                FoleyType = spec.FoleyType,
                PitchDrawn = attempt.PitchDrawn,
                PitchSemitones = attempt.PitchSemitones,
                VariantDrawn = attempt.VariantDrawn,
                VariantIndex = attempt.VariantIndex,
                SlotIndex = attempt.SlotIndex,
                Accepted = attempt.Accepted,
            });
        }
    }
}
