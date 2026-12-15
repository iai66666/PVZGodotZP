using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r43 / R42A2-02 — per-zombie groan Foley contract (local 1.0.0.1051):
///  * Zombie::Initialize 0x5225dd..0x52265b consumes shared Rand(101)+400 for mGroanCounter;
///  * Zombie::UpdatePlaying 0x52b340..0x52b415 decrements it, then on ==0 rolls shared
///    Rand(board zombie count)==0 (probability 1/N); failure leaves the counter going
///    negative (no retry), success plays the variant/type Foley then Rand(1000)+500;
///  * headless / Boss(type 0x19) / level-award-dropped zombies skip play and reset;
///  * play pools: GROAN 6 variants, tongue-variant BRAINS 9, Gargantuar LOW_GROAN, Boss off;
///  * on-board Initialize play sound only for the data-declared Zamboni/Dolphin/Balloon.
/// </summary>
public class ZombieAudioR43Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class AudioHost : IActorHost
    {
        public AudioHost(uint seed, int zombieCount = 1)
        {
            Rng = new Mt19937(seed);
            OnBoardZombieCount = zombieCount;
        }

        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public int OnBoardZombieCount { get; set; }
        public bool HasLevelAwardDropped { get; set; }
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    private static ActorInstance Spawn(string zombieId, AudioHost host, bool preview = false, uint handle = 1)
    {
        var catalog = Catalog;
        var def = catalog.Get(zombieId);
        return ActorSimulation.Spawn(catalog, def, handle, 700f, 280f, 2, 0, !preview, host, isPreview: preview);
    }

    private static void Step(ActorInstance actor, AudioHost host)
    {
        host.Tick++;
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void Spawn_DrawsInitialGroanCounter_Rand101Plus400_FromSharedRng()
    {
        var catalog = Catalog;
        var def = catalog.Get("Z_01");
        for (uint seed = 1; seed <= 128; seed++)
        {
            var host = new AudioHost(seed);
            var reference = new Mt19937(seed);
            var expectedVariant = reference.NextBelow(5) == 0;
            var expectedCounter = 400 + reference.NextBelow(101);
            reference.NextFloatRange(def.SpeedMax - def.SpeedMin);
            var keptSpeed = def.SpeedMin + (float)reference.NextFloatRange(def.SpeedMax - def.SpeedMin);
            reference.NextBelow(2);

            var actor = ActorSimulation.Spawn(catalog, def, seed, 780f, 280f, 2, 0, true, host);
            Assert.Equal(expectedVariant, actor.Variant);
            Assert.Equal(keptSpeed, actor.Speed, 5);
            Assert.Equal(expectedCounter, actor.GroanCounter);
            Assert.InRange(actor.GroanCounter, 400, 500);
            // Exactly one extra shared-RNG draw (Rand(101)) is consumed at spawn, after
            // the variant roll and before the walker's first PickRandomSpeed.
            Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
        }
    }

    [Fact]
    public void PreviewSpawn_AlsoDrawsGroanCounter_ButNeverTicksAmbientGroan()
    {
        var host = new AudioHost(777);
        var reference = new Mt19937(777);
        reference.NextBelow(5);
        var expectedCounter = 400 + reference.NextBelow(101);
        var actor = Spawn("Z_01", host, preview: true);
        Assert.Equal(expectedCounter, actor.GroanCounter);
        Assert.Empty(host.Cues);
        var before = actor.GroanCounter;
        for (var i = 0; i < 1200; i++)
            Step(actor, host);
        Assert.Equal(before, actor.GroanCounter);
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void AiDisabledZombie_DoesNotTickGroan()
    {
        var catalog = Catalog;
        var def = catalog.Get("Z_01");
        var host = new AudioHost(9);
        var actor = ActorSimulation.Spawn(catalog, def, 1, 700f, 280f, 2, 0, false, host);
        var before = actor.GroanCounter;
        for (var i = 0; i < 1200; i++)
            Step(actor, host);
        Assert.Equal(before, actor.GroanCounter);
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void GroanChance_UsesSharedRandOfBoardZombieCount_AndResetsOnlyOnSuccess()
    {
        foreach (var n in new[] { 1, 2, 5, 10 })
        {
            var sawSuccess = false;
            var sawFailure = false;
            var needsFailure = n > 1; // N==1 always succeeds, failure has probability 0
            for (uint seed = 1; seed <= 200 && !(sawSuccess && (!needsFailure || sawFailure)); seed++)
            {
                var host = new AudioHost(seed, n);
                var actor = Spawn("Z_01", host);
                actor.Variant = false;
                host.Cues.Clear();
                actor.GroanCounter = 1;
                host.Rng.Seed(seed);
                var reference = new Mt19937(seed);
                var success = reference.NextBelow(n) == 0;
                var reset = success ? 500 + reference.NextBelow(1000) : 0;

                Step(actor, host);
                if (success)
                {
                    sawSuccess = true;
                    Assert.Equal(new[] { "zombie_groan" }, host.Cues);
                    Assert.Equal(reset, actor.GroanCounter);
                    Assert.InRange(actor.GroanCounter, 500, 1499);
                    // The stream after the check + reset draw stays aligned with the shared RNG.
                    Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
                }
                else
                {
                    sawFailure = true;
                    Assert.Empty(host.Cues);
                    Assert.Equal(0, actor.GroanCounter);
                    // Exactly one Rand(N) draw happened; a failed check resets nothing.
                    Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
                    Step(actor, host);
                    Assert.Equal(-1, actor.GroanCounter);
                    Assert.Empty(host.Cues);
                    // No retry and no further RNG draw on a failed check.
                    Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
                }
            }
            Assert.True(sawSuccess && (!needsFailure || sawFailure), $"N={n} needs the expected outcomes");
        }
    }

    [Fact]
    public void FailedCheck_FallsNegative_AndNeverRetriesEvenAfterManyTicks()
    {
        var host = new AudioHost(0, 7);
        var actor = Spawn("Z_01", host);
        host.Cues.Clear();
        host.Rng.Seed(2);
        var reference = new Mt19937(2);
        Assert.NotEqual(0, reference.NextBelow(7));
        actor.GroanCounter = 1;
        Step(actor, host);
        Assert.Empty(host.Cues);
        Assert.Equal(0, actor.GroanCounter);
        Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
        for (var i = 0; i < 4000; i++)
            Step(actor, host);
        Assert.Empty(host.Cues);
        Assert.Equal(-4000, actor.GroanCounter);
        Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
    }

    [Fact]
    public void Success_RepeatsAfterReset_WithExactSharedRngDraws()
    {
        var host = new AudioHost(11, 3);
        var actor = Spawn("Z_01", host);
        host.Cues.Clear();
        // Choose a seed for which the first check succeeds, then verify the next cycle too.
        for (uint seed = 1; seed < 500; seed++)
        {
            host.Rng.Seed(seed);
            var reference = new Mt19937(seed);
            if (reference.NextBelow(3) != 0) continue;
            actor.GroanCounter = 1;
            host.Cues.Clear();
            Step(actor, host);
            var reset = 500 + reference.NextBelow(1000);
            Assert.Equal(reset, actor.GroanCounter);
            Assert.Single(host.Cues);
            // Next check happens exactly at the reset countdown; no RNG is consumed before then.
            for (var i = 0; i < reset - 1; i++)
                Step(actor, host);
            Assert.Equal(1, actor.GroanCounter);
            reference = new Mt19937(seed);
            reference.NextBelow(3);
            reference.NextBelow(1000);
            Assert.Equal(reference.NextUInt32(), host.Rng.NextUInt32());
            break;
        }
    }

    [Fact]
    public void CueSelection_NormalGroan_VariantBrains_GargantuarLowGroan_BossSilent()
    {
        // N=1 makes every expired check succeed so only cue selection is under test.
        var catalog = Catalog;
        var z01 = catalog.Get("Z_01");
        var host = new AudioHost(5, 1);
        var actor = ActorSimulation.Spawn(catalog, z01, 1, 700f, 280f, 2, 0, true, host);
        host.Cues.Clear();
        actor.Variant = false;
        actor.GroanCounter = 1;
        Step(actor, host);
        Assert.Equal(new[] { "zombie_groan" }, host.Cues);
        host.Cues.Clear();
        actor.Variant = true; // mVariant tongue → FOLEY_BRAINS (9 variants)
        actor.GroanCounter = 1;
        Step(actor, host);
        Assert.Equal(new[] { "zombie_brains" }, host.Cues);

        host.Cues.Clear();
        var garg = ActorSimulation.Spawn(catalog, catalog.Get("Z_24"), 2, 700f, 280f, 2, 0, true, host);
        Assert.Empty(host.Cues);
        garg.Variant = false;
        garg.GroanCounter = 1;
        Step(garg, host);
        Assert.Equal(new[] { "zombie_low_groan" }, host.Cues);
        host.Cues.Clear();
        garg.Variant = true;
        garg.GroanCounter = 1;
        Step(garg, host);
        Assert.Equal(new[] { "zombie_low_groan" }, host.Cues); // type 0x17 beats mVariant

        host.Cues.Clear();
        var redeye = ActorSimulation.Spawn(catalog, catalog.Get("Z_33"), 3, 700f, 280f, 2, 0, true, host);
        redeye.Variant = false;
        redeye.GroanCounter = 1;
        Step(redeye, host);
        Assert.Equal(new[] { "zombie_groan" }, host.Cues); // local only checks type==0x17

        host.Cues.Clear();
        var boss = ActorSimulation.Spawn(catalog, catalog.Get("Z_26"), 4, 700f, 280f, 2, 0, true, host);
        Assert.Empty(host.Cues);
        boss.GroanCounter = 1;
        Step(boss, host);
        Assert.Empty(host.Cues);
        Assert.Equal(0, boss.GroanCounter); // no reset: silent type is excluded before Foley
        Step(boss, host);
        Assert.Equal(-1, boss.GroanCounter);
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void AudioRules_AreDataDriven_NotActorIdOrLegacyIndex()
    {
        var catalog = Catalog;
        var host = new AudioHost(17, 1);
        // Rename/reindex Gargantuar: the data audio block still selects the low groan.
        var garg = catalog.Get("Z_24");
        Assert.Equal("zombie_low_groan", garg.Audio?.GroanCue);
        garg.Id = "Z_01";
        garg.LegacyId = "ZOMBIE";
        garg.LegacyIndex = 0;
        var a = ActorSimulation.Spawn(catalog, garg, 1, 700f, 280f, 2, 0, true, host);
        a.Variant = false;
        a.GroanCounter = 1;
        Step(a, host);
        Assert.Equal(new[] { "zombie_low_groan" }, host.Cues);

        // Give an ordinary definition the legacy identity of Gargantuar: no low groan.
        host.Cues.Clear();
        var plain = catalog.Get("Z_01");
        plain.Id = "Z_24";
        plain.LegacyId = "GARGANTUAR";
        plain.LegacyIndex = 0x17;
        var b = ActorSimulation.Spawn(catalog, plain, 2, 700f, 280f, 2, 0, true, host);
        b.Variant = false;
        b.GroanCounter = 1;
        Step(b, host);
        Assert.Equal(new[] { "zombie_groan" }, host.Cues);

        Assert.Equal("", catalog.Get("Z_26").Audio?.GroanCue);
        Assert.Equal("zombie_appear_zamboni", catalog.Get("Z_13").Audio?.AppearCue);
        Assert.Equal("zombie_appear_dolphin", catalog.Get("Z_15").Audio?.AppearCue);
        Assert.Equal("zombie_appear_balloon", catalog.Get("Z_17").Audio?.AppearCue);
    }

    [Fact]
    public void HeadDropped_OrLevelAwardDropped_SkipsGroan_AndDoesNotReset()
    {
        // Head dropped: Z_01 loses its head below 1/3 body health (270 → 70 after 200 damage).
        var host = new AudioHost(31, 1);
        var actor = Spawn("Z_01", host);
        Assert.False(ActorSimulation.ApplyDamage(actor, 200, DamageKind.Normal, host));
        Assert.True(actor.HeadDropped);
        Assert.True(actor.IsAlive);
        host.Cues.Clear();
        actor.GroanCounter = 1;
        Step(actor, host);
        Assert.DoesNotContain("zombie_groan", host.Cues);
        Assert.Equal(0, actor.GroanCounter); // check draw happened, reset skipped
        host.Cues.Clear();
        Step(actor, host);
        Assert.DoesNotContain("zombie_groan", host.Cues);
        Assert.Equal(-1, actor.GroanCounter);

        // Level award already on the board: draw succeeds but nothing plays and no reset.
        var awardHost = new AudioHost(32, 1);
        var other = Spawn("Z_01", awardHost);
        awardHost.Cues.Clear();
        awardHost.HasLevelAwardDropped = true;
        other.GroanCounter = 1;
        Step(other, awardHost);
        Assert.Empty(awardHost.Cues);
        Assert.Equal(0, other.GroanCounter);
        awardHost.HasLevelAwardDropped = false;
        Step(other, awardHost);
        Assert.Equal(-1, other.GroanCounter);
        Assert.Empty(awardHost.Cues);
    }

    [Fact]
    public void SpawnAppearSound_OnlyDataDeclaredTypes_OnBoardOnly()
    {
        foreach (var (id, cue) in new[]
        {
            ("Z_13", "zombie_appear_zamboni"),
            ("Z_15", "zombie_appear_dolphin"),
            ("Z_17", "zombie_appear_balloon"),
        })
        {
            var onBoard = new AudioHost(42);
            _ = Spawn(id, onBoard, preview: false, handle: 1);
            Assert.Equal(new[] { cue }, onBoard.Cues);
            var preview = new AudioHost(42);
            _ = Spawn(id, preview, preview: true, handle: 1);
            Assert.Empty(preview.Cues);
        }
        foreach (var id in new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_05", "Z_24", "Z_26" })
        {
            var host = new AudioHost(42);
            _ = Spawn(id, host);
            Assert.Empty(host.Cues); // ordinary zombies have no spawn Foley at all
        }

        // Generic: any definition with audio.appearCue opts in, not just the three above.
        var catalog = Catalog;
        var custom = catalog.Get("Z_01");
        custom.Audio = new ZombieAudioDefinition { AppearCue = "zombie_appear_balloon" };
        var customHost = new AudioHost(43);
        _ = ActorSimulation.Spawn(catalog, custom, 1, 700f, 280f, 2, 0, true, customHost);
        Assert.Equal(new[] { "zombie_appear_balloon" }, customHost.Cues);
    }

    [Fact]
    public void Stats_FirstExpiredCheck_SucceedsWithProbabilityOneOverN_AndRangesMatch()
    {
        // Exact integer ranges (sample the generator itself over 20k draws).
        var rng = new Mt19937(0xC0FFEEu);
        var initial = new int[20000];
        var reset = new int[20000];
        for (var i = 0; i < initial.Length; i++) initial[i] = ZombieAudioRules.RollInitialCounter(rng);
        for (var i = 0; i < reset.Length; i++) reset[i] = ZombieAudioRules.RollResetCounter(rng);
        Assert.Equal(400, initial.Min());
        Assert.Equal(500, initial.Max());
        Assert.InRange(initial.Average(), 448.5, 451.5);
        Assert.Equal(500, reset.Min());
        Assert.Equal(1499, reset.Max());
        Assert.InRange(reset.Average(), 982.0, 1017.0);

        // End-to-end check draw: Rand(board zombie count)==0.
        var catalog = Catalog;
        var z01 = catalog.Get("Z_01");
        foreach (var (n, trials) in new[] { (4, 20000), (8, 20000), (3, 15000) })
        {
            var hits = 0;
            for (var trial = 0; trial < trials; trial++)
            {
                var host = new AudioHost((uint)(0x100000 + trial), n);
                var actor = ActorSimulation.Spawn(catalog, z01, 1, 700f, 280f, 2, 0, true, host);
                actor.Variant = false; // ordinary GROAN, not the 20% BRAINS variant
                host.Cues.Clear();
                actor.GroanCounter = 1;
                Step(actor, host);
                if (host.Cues.Contains("zombie_groan"))
                {
                    hits++;
                    Assert.InRange(actor.GroanCounter, 500, 1499);
                    Assert.Single(host.Cues);
                }
                else
                {
                    Assert.Equal(0, actor.GroanCounter);
                    Assert.Empty(host.Cues);
                }
            }
            var p = 1.0 / n;
            var tolerance = 4.5 * Math.Sqrt(p * (1.0 - p) / trials);
            var observed = hits / (double)trials;
            Assert.InRange(observed, p - tolerance, p + tolerance);
        }
    }
}
