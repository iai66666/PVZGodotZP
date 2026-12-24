using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60 hit feedback (user #2/#23): Zombie::mJustGotShotCounter / mShieldJustGotShotCounter /
/// mShieldRecoilCounter as 100 Hz state, with the original 25-tick body flash, 25-tick shield
/// flash, 12-tick shield-only recoil and DoesntCauseFlash gating. Also pins the r60 data split
/// for the shield render groups / door-arm pose and the newspaper eat rates (reading and MAD
/// both 36 fps, chilled 18 fps, 24-frame clips with chomp beats at ticks 10 and 46).
/// Evidence: GOTY Zombie.cpp:175-177, 913-985, 4378-4386, 5725-5794, 6670-6681, 6722-6752,
/// 7607-7622, 7724-7729, 7828-7833; EN 1.0.0.1051 evidence in work/rv-r60-src-a/REPORT.md.
/// </summary>
public class HitFlashShieldR60Tests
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
    public void ShieldRenderGroupAndDoorArmPose_AreDeclaredAsData_NoActorIdBranch()
    {
        var c = Catalog;
        var door = c.Get("Z_07");
        var doorShield = door.ArmorAppearance!.Shield!;
        Assert.Equal(new[] { "anim_screendoor" }, doorShield.ShieldGroupTracks);
        Assert.Equal(new[] { "Zombie_outerarm_screendoor" }, doorShield.OverShieldGroupTracks);
        var pose = doorShield.ArmPose;
        Assert.NotNull(pose);
        Assert.Equal(new[] { "anim_innerarm", "Zombie_outerarm_hand", "Zombie_outerarm_lower", "Zombie_outerarm_upper" },
            pose!.NormalArmPrefixes);
        Assert.Equal(new[] { "Zombie_outerarm_screendoor", "Zombie_innerarm_screendoor" }, pose.DoorArmPrefixes);
        Assert.Equal(new[] { "Zombie_outerarm_lower", "Zombie_outerarm_hand" }, pose.MissingArmHidePrefixes);
        // While attached the baseline data still hides ordinary arms and shows the door tracks.
        Assert.Contains("anim_innerarm1", door.Reanim!.HiddenTracks);
        Assert.Contains("Zombie_outerarm_lower", door.Reanim.HiddenTracks);
        Assert.Contains("Zombie_outerarm_screendoor", door.Reanim.VisibleTracks);

        var paper = c.Get("Z_06");
        var paperShield = paper.ArmorAppearance!.Shield!;
        Assert.Equal(new[] { "Zombie_paper_paper" }, paperShield.ShieldGroupTracks);
        Assert.Equal(new[] { "Zombie_paper_hands" }, paperShield.OverShieldGroupTracks);
        Assert.Null(paperShield.ArmPose);

        // W5 M3 R106: Z_22 LADDER also opts into shield group data (Zombie_ladder_1).
        var ladderShield = c.Get("Z_22").ArmorAppearance!.Shield!;
        Assert.Equal(new[] { "Zombie_ladder_1" }, ladderShield.ShieldGroupTracks);
        Assert.Equal("Zombie_ladder_1", ladderShield.Track);
        Assert.Equal(2, ladderShield.Stages.Count);
        Assert.Equal("reanim/Zombie_ladder_1_damage1.png", ladderShield.Stages[0].ImageFile);
        Assert.Equal("reanim/Zombie_ladder_1_damage2.png", ladderShield.Stages[1].ImageFile);
        Assert.NotNull(ladderShield.Depleted?.Particle);
        Assert.Equal("reanim/Zombie_ladder_1_damage2.png", ladderShield.Depleted!.Particle!.Image);
        // Only the three shield zombies opt in; every other zombie has no shield group data.
        Assert.Equal(new[] { "Z_06", "Z_07", "Z_22" }, c.Zombies.Where(z =>
            z.ArmorAppearance?.Shield is { ShieldGroupTracks.Count: > 0 }).Select(z => z.Id).ToArray());
    }

    [Fact]
    public void NewspaperAndFootball_EatRatesAndFrameCounts_MatchLocalSource()
    {
        var c = Catalog;
        var paper = c.Get("Z_06");
        Assert.Equal(36f, paper.EatAnimationRateFps, 3);
        Assert.Equal(24, paper.Reanim!.EatFrameCount);
        Assert.Equal("anim_eat", paper.Reanim.Eat);
        Assert.Equal("anim_eat_nopaper", paper.Reanim.PaperEatNoPaper);
        Assert.False(string.IsNullOrWhiteSpace(paper.Reanim.PaperEatNoPaper));
        Assert.Equal(36f, c.Get("Z_07").EatAnimationRateFps, 3);
        Assert.Equal(40, c.Get("Z_07").Reanim!.EatFrameCount);
        Assert.Equal(36f, c.Get("Z_08").EatAnimationRateFps, 3);
        Assert.Equal(36, c.Get("Z_08").Reanim!.EatFrameCount);
        // Armor stays at the original r54 values requested by the user: Z_06 150->mad, Z_07 1100, Z_08 1400.
        Assert.Equal((150, 2, 270), (paper.ShieldMaxHealthForTests(), paper.ShieldTypeForTests(), paper.Health));
        Assert.Equal((1100, 1, 270), (c.Get("Z_07").ShieldMaxHealthForTests(), c.Get("Z_07").ShieldTypeForTests(), c.Get("Z_07").Health));
        Assert.Equal((1400, 3, 270), (c.Get("Z_08").HelmetMaxHealthForTests(), c.Get("Z_08").HelmetTypeForTests(), c.Get("Z_08").Health));
    }

    [Fact]
    public void BodyHit_Sets25TickFlash_Refreshes_AndDecaysOncePer100HzTick()
    {
        var c = Catalog;
        var host = new NullActorHost(0x60A1u);
        var z = Spawn("Z_01", host);
        Assert.All(new[] { z.JustGotShotCounter, z.ShieldJustGotShotCounter, z.ShieldRecoilCounter }, v => Assert.Equal(0, v));

        Assert.False(ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, host));
        Assert.Equal(250, z.Health);
        Assert.Equal(25, z.JustGotShotCounter);
        Assert.Equal(0, z.ShieldJustGotShotCounter);
        Assert.Equal(0, z.ShieldRecoilCounter);

        for (var i = 1; i <= 10; i++)
        {
            Tick(z, host);
            Assert.Equal(25 - i, z.JustGotShotCounter);
        }
        // A second hit refreshes the same 25-tick clock, it does not stack to 50 or add.
        Assert.False(ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, host));
        Assert.Equal(25, z.JustGotShotCounter);
        for (var i = 1; i <= 24; i++)
        {
            Tick(z, host);
            Assert.Equal(25 - i, z.JustGotShotCounter);
        }
        Tick(z, host);
        Assert.Equal(0, z.JustGotShotCounter);
        Tick(z, host);
        Assert.Equal(0, z.JustGotShotCounter); // clamped at zero, never flash again without a hit

        // DoesntCauseFlash (bit 3) suppresses body, helmet and shield flashes + recoil.
        Assert.False(ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, host, DamageFlags.DoesntCauseFlash));
        Assert.Equal(210, z.Health);
        Assert.Equal(0, z.JustGotShotCounter);
        Assert.Equal(0, z.ShieldJustGotShotCounter);
        Assert.Equal(0, z.ShieldRecoilCounter);
    }

    [Fact]
    public void HelmetHit_SetsBodyFlash25_AndHelmetOnlyPathHonoursDoesntCauseFlash()
    {
        var c = Catalog;
        foreach (var (id, helmetMax, bodyMax) in new[] { ("Z_02", 370, 270), ("Z_03", 1100, 270), ("Z_08", 1400, 270) })
        {
            var host = new NullActorHost(0x60A2u);
            var z = Spawn(id, host);
            Assert.Equal(helmetMax, z.HelmetMaxHealth);
            Assert.False(ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, host));
            Assert.Equal(bodyMax, z.Health);
            Assert.Equal(helmetMax - 20, z.HelmetHealth);
            Assert.Equal(25, z.JustGotShotCounter);
            Assert.Equal(0, z.ShieldJustGotShotCounter);
            Assert.Equal(0, z.ShieldRecoilCounter);
        }

        var host2 = new NullActorHost(0x60A3u);
        var bucket = Spawn("Z_03", host2);
        Assert.Equal(900, ActorSimulation.ApplyHelmetOnlyDamage(bucket, 900, host2)); // HelmOnly, flags=none
        Assert.Equal(200, bucket.HelmetHealth);
        Assert.Equal(270, bucket.Health);
        Assert.Equal(25, bucket.JustGotShotCounter);
        // Decay then a DoesntCauseFlash helmet-only hit: helmet loses HP, no new flash is armed.
        for (var i = 0; i < 25; i++) Tick(bucket, host2);
        Assert.Equal(0, bucket.JustGotShotCounter);
        Assert.Equal(50, ActorSimulation.ApplyHelmetOnlyDamage(bucket, 50, host2, DamageFlags.DoesntCauseFlash));
        Assert.Equal(150, bucket.HelmetHealth);
        Assert.Equal(0, bucket.JustGotShotCounter);
    }

    [Fact]
    public void DoorAndNewspaperShieldHit_Flash25_Recoil12_OnlyShieldGroupAndNeverBodyFlash()
    {
        var c = Catalog;
        foreach (var (id, shieldMax) in new[] { ("Z_07", 1100), ("Z_06", 150) })
        {
            var host = new NullActorHost(0x60A4u);
            var z = Spawn(id, host);
            Assert.False(ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, host));
            Assert.Equal(shieldMax - 20, z.ShieldHealth);
            Assert.Equal(270, z.Health);
            Assert.Equal(0, z.JustGotShotCounter); // TakeShieldDamage never starts a body flash
            Assert.Equal(25, z.ShieldJustGotShotCounter);
            Assert.Equal(12, z.ShieldRecoilCounter);

            Tick(z, host);
            Assert.Equal(24, z.ShieldJustGotShotCounter);
            Assert.Equal(11, z.ShieldRecoilCounter);
            Assert.Equal(0, z.JustGotShotCounter);
            for (var i = 0; i < 10; i++) Tick(z, host);
            Assert.Equal(1, z.ShieldRecoilCounter);
            Assert.Equal(14, z.ShieldJustGotShotCounter);
            Tick(z, host);
            Assert.Equal(0, z.ShieldRecoilCounter); // 12 ticks total, linear
            Assert.Equal(13, z.ShieldJustGotShotCounter);
            for (var i = 0; i < 12; i++) Tick(z, host);
            Assert.Equal(1, z.ShieldJustGotShotCounter);
            Tick(z, host);
            Assert.Equal(0, z.ShieldJustGotShotCounter); // 25 ticks total for the shield flash
            // A second shield hit after recoil expired re-arms both counters.
            Assert.False(ActorSimulation.ApplyDamage(z, 10, DamageKind.Normal, host));
            Assert.Equal(25, z.ShieldJustGotShotCounter);
            Assert.Equal(12, z.ShieldRecoilCounter);
        }
    }

    [Fact]
    public void ShieldFlags_HitsShieldAndBody_Bypass_DoesntCauseFlash_MatchTakeDamageRouting()
    {
        // DAMAGE_HITS_SHIELD_AND_BODY (Fume 0x2): shield + body both flash; NO shield recoil.
        var h1 = new NullActorHost(0x60A5u);
        var both = Spawn("Z_07", h1);
        Assert.False(ActorSimulation.ApplyDamage(both, 20, DamageKind.Normal, h1, DamageFlags.HitsShieldAndBody));
        Assert.Equal((1080, 250), (both.ShieldHealth, both.Health));
        Assert.Equal((25, 25, 0), (both.JustGotShotCounter, both.ShieldJustGotShotCounter, both.ShieldRecoilCounter));
        for (var i = 0; i < 12; i++) Tick(both, h1);
        Assert.Equal(0, both.ShieldRecoilCounter);
        Assert.Equal(13, both.ShieldJustGotShotCounter);
        Assert.Equal(13, both.JustGotShotCounter);

        // DAMAGE_BYPASSES_SHIELD (0x1): only the body flash; shield counters untouched.
        var h2 = new NullActorHost(0x60A6u);
        var bypass = Spawn("Z_07", h2);
        Assert.False(ActorSimulation.ApplyDamage(bypass, 20, DamageKind.Normal, h2, DamageFlags.BypassShield));
        Assert.Equal((1100, 250), (bypass.ShieldHealth, bypass.Health));
        Assert.Equal((25, 0, 0), (bypass.JustGotShotCounter, bypass.ShieldJustGotShotCounter, bypass.ShieldRecoilCounter));

        // DoesntCauseFlash suppresses the shield flash/recoil AND the body flash for every route.
        foreach (var flags in new[] { DamageFlags.DoesntCauseFlash, DamageFlags.DoesntCauseFlash | DamageFlags.HitsShieldAndBody,
                     DamageFlags.DoesntCauseFlash | DamageFlags.BypassShield })
        {
            var h = new NullActorHost(0x60A7u);
            var z = Spawn("Z_07", h);
            Assert.False(ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, h, flags));
            var bypasses = flags.HasFlag(DamageFlags.BypassShield);
            var hitsBody = bypasses || flags.HasFlag(DamageFlags.HitsShieldAndBody);
            Assert.Equal(hitsBody ? 250 : 270, z.Health);
            Assert.Equal((0, 0, 0), (z.JustGotShotCounter, z.ShieldJustGotShotCounter, z.ShieldRecoilCounter));
            if (!bypasses) Assert.Equal(1080, z.ShieldHealth);
            else Assert.Equal(1100, z.ShieldHealth);
        }

        // A shield hit does not erase a body flash that is already running (max(counter,0)).
        var h3 = new NullActorHost(0x60A8u);
        var mix = Spawn("Z_07", h3);
        Assert.False(ActorSimulation.ApplyDamage(mix, 20, DamageKind.Normal, h3, DamageFlags.BypassShield));
        Assert.Equal(25, mix.JustGotShotCounter);
        for (var i = 0; i < 10; i++) Tick(mix, h3);
        Assert.Equal(15, mix.JustGotShotCounter);
        Assert.False(ActorSimulation.ApplyDamage(mix, 20, DamageKind.Normal, h3)); // shield-only
        Assert.Equal(15, mix.JustGotShotCounter);
        Assert.Equal(25, mix.ShieldJustGotShotCounter);
        Assert.Equal(12, mix.ShieldRecoilCounter);
    }

    [Fact]
    public void ShieldBreakingHitWithOverflow_SetsShieldFlashRecoil_AndBodyFlashForTheSpillover()
    {
        var host = new NullActorHost(0x60AAu);
        var paper = Spawn("Z_06", host);
        Assert.False(ActorSimulation.ApplyDamage(paper, 170, DamageKind.Normal, host)); // shield150 + 20 spillover
        Assert.Equal((0, 250), (paper.ShieldHealth, paper.Health));
        Assert.Equal((25, 25, 12), (paper.JustGotShotCounter, paper.ShieldJustGotShotCounter, paper.ShieldRecoilCounter));
        Assert.True(paper.IsAlive && paper.ShieldType == 0);
    }

    [Fact]
    public void Initialize_ClearsFlashState()
    {
        var c = Catalog;
        var host = new NullActorHost(0x60A9u);
        var z = Spawn("Z_07", host);
        z.JustGotShotCounter = 25;
        z.ShieldJustGotShotCounter = 25;
        z.ShieldRecoilCounter = 12;
        z.Initialize(c.Get("Z_07"), 999, 600f, 280f, 2, 0, true);
        Assert.Equal((0, 0, 0), (z.JustGotShotCounter, z.ShieldJustGotShotCounter, z.ShieldRecoilCounter));
    }

    [Fact]
    public void Newspaper_ReadingAndMadEat_Both36Fps_WithChompBeatsAt10And46_ChilledHalvesRates()
    {
        var c = Catalog;
        var zDef = c.Get("Z_06");
        var plantDef = c.Plants.Single(p => p.Id == "P_04"); // WALL_NUT 4000 HP
        var host = new EatHost(0x60B0u);
        var plant = ActorSimulation.Spawn(c, plantDef, 71, 200f, 280f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(c, zDef, 72, 230f, 280f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.AutoApplyDamage = true;
        var step = 0;
        int StepPair() { step++; host.Tick = step; ActorSimulation.Step(plant, host); ActorSimulation.Step(zombie, host); return step; }

        // --- Reading (anim_eat): 24 frames, 36 fps, chomp at ticks 10 and 46. ---
        var readingEntry = -1;
        for (var guard = 0; guard < 400 && readingEntry < 0; guard++)
        {
            var wasAttacking = zombie.Phase == ActorPhase.Attacking;
            var tick = StepPair();
            if (!wasAttacking && zombie.Phase == ActorPhase.Attacking) readingEntry = tick;
        }
        Assert.True(readingEntry > 0);
        Assert.Equal(24, zDef.Reanim!.EatFrameCount);
        Assert.InRange(zombie.EatAnimTime, 36f * 0.01f / 24f - 2e-5f, 36f * 0.01f / 24f + 2e-5f);
        var prevEat = zombie.EatAnimTime;
        StepPair();
        Assert.InRange(WrapDelta(prevEat, zombie.EatAnimTime, 1f), 36f * 0.01f / 24f - 2e-5f, 36f * 0.01f / 24f + 2e-5f);
        var readingChomps = new List<int>();
        while (readingChomps.Count < 3 && step < readingEntry + 220)
        {
            var tick = StepPair();
            readingChomps.AddRange(host.CueTicks.Where(e => e.Tick == tick && e.Cue == "chomp").Select(e => e.Tick));
        }
        Assert.True(readingChomps.Count >= 3, $"reading chomps [{string.Join(",", readingChomps)}]");
        Assert.Equal(readingEntry + 10, readingChomps[0]);
        Assert.Equal(readingEntry + 46, readingChomps[1]);
        Assert.Equal(31, readingChomps[2] - readingChomps[1]); // .68 -> next .14 = .46 / (36/24) * 100

        // Break the 150 HP newspaper through the real damage pipeline -> gasping -> MAD.
        Assert.False(ActorSimulation.ApplyDamage(zombie, 150, DamageKind.Normal, host));
        Assert.Equal((0, 270), (zombie.ShieldHealth, zombie.Health));
        Assert.Equal(25, zombie.ShieldJustGotShotCounter);
        Assert.Equal(12, zombie.ShieldRecoilCounter);
        var madEntry = -1;
        for (var guard = 0; guard < 600 && madEntry < 0; guard++)
        {
            var wasAttacking = zombie.Phase == ActorPhase.Attacking;
            var tick = StepPair();
            if (!wasAttacking && zombie.Phase == ActorPhase.Attacking && zombie.State == NewspaperComponent.StateMad) madEntry = tick;
        }
        Assert.True(madEntry > 0, $"never re-attacked in MAD; state={zombie.State} phase={zombie.Phase}");
        Assert.Equal(36f, zDef.EatAnimationRateFps, 3);
        Assert.InRange(zombie.EatAnimTime, 36f * 0.01f / 24f - 2e-5f, 36f * 0.01f / 24f + 2e-5f);
        prevEat = zombie.EatAnimTime;
        StepPair();
        Assert.InRange(WrapDelta(prevEat, zombie.EatAnimTime, 1f), 36f * 0.01f / 24f - 2e-5f, 36f * 0.01f / 24f + 2e-5f);
        var madChomps = new List<int>();
        while (madChomps.Count < 3 && step < madEntry + 240)
        {
            var tick = StepPair();
            madChomps.AddRange(host.CueTicks.Where(e => e.Tick == tick && e.Cue == "chomp").Select(e => e.Tick));
        }
        Assert.True(madChomps.Count >= 3, $"MAD chomps [{string.Join(",", madChomps)}]");
        Assert.Equal(madEntry + 10, madChomps[0]);
        Assert.Equal(madEntry + 46, madChomps[1]);
        Assert.Equal(31, madChomps[2] - madChomps[1]); // same 36 fps / 24-frame absolute cadence as reading

        // Chilled MAD: 18 fps -> .0075 normalized per tick; steady chomp spacing doubles to 72 ticks.
        Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
        for (var i = 0; i < 4; i++) StepPair(); // consume the chill-applied tick + settle
        prevEat = zombie.EatAnimTime;
        StepPair();
        Assert.InRange(WrapDelta(prevEat, zombie.EatAnimTime, 1f), 18f * 0.01f / 24f - 2e-5f, 18f * 0.01f / 24f + 2e-5f);
        var chilledChomps = new List<int>();
        var chillStart = step;
        while (chilledChomps.Count < 5 && step < chillStart + 520)
        {
            var tick = StepPair();
            chilledChomps.AddRange(host.CueTicks.Where(e => e.Tick == tick && e.Cue == "chomp" && e.Tick > chillStart).Select(e => e.Tick));
        }
        Assert.True(chilledChomps.Count >= 5, $"chilled MAD chomps [{string.Join(",", chilledChomps)}]");
        // At 18fps / 24 frames the .14 -> .68 gap is 72 ticks and the .68 -> wrap -> .14 gap is 61..62 ticks.
        var chilledGaps = new List<int>();
        for (var i = 1; i < chilledChomps.Count; i++) chilledGaps.Add(chilledChomps[i] - chilledChomps[i - 1]);
        Assert.True(chilledGaps.Count(g => g == 72) >= 2 && chilledGaps.Any(g => g is 61 or 62),
            $"chilled chomps=[{string.Join(",", chilledChomps)}] gaps=[{string.Join(",", chilledGaps)}]");
        Assert.All(chilledGaps, g => Assert.True(g == 72 || g is 61 or 62, $"chilled gap {g} not 72/61/62"));
        Assert.Equal(ActorPhase.Attacking, zombie.Phase);
        Assert.True(plant.IsAlive && zombie.IsAlive);
        Assert.Equal(4, host.EatenAmounts.Distinct().Single());
    }

    private static float WrapDelta(float previous, float current, float period)
    {
        var delta = current - previous;
        if (delta < 0f) delta += period;
        return delta;
    }

    private sealed class EatHost : IActorHost
    {
        public EatHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorInstance? PlantInstance { get; set; }
        public bool AutoApplyDamage { get; set; }
        public List<int> EatenTicks { get; } = new();
        public List<int> EatenAmounts { get; } = new();
        public List<(int Tick, string Cue)> CueTicks { get; } = new();
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (PlantInstance is { IsAlive: true } plant)
            {
                target = new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health);
                return true;
            }
            target = default;
            return false;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            if (kind == DamageKind.Eaten)
            {
                EatenTicks.Add(Tick);
                EatenAmounts.Add(damage);
            }
            if (AutoApplyDamage && PlantInstance is { } plant && plant.Handle == target.Handle)
                ActorSimulation.ApplyDamage(plant, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => CueTicks.Add((Tick, cue));
    }
}

internal static class R60ArmorDataTestExtensions
{
    public static int ShieldMaxHealthForTests(this ActorDefinition def) =>
        def.FindComponent("armor")?.GetInt("shieldHealth", 0) ?? 0;
    public static int ShieldTypeForTests(this ActorDefinition def) =>
        def.FindComponent("armor")?.GetInt("shieldType", 0) ?? 0;
    public static int HelmetMaxHealthForTests(this ActorDefinition def) =>
        def.FindComponent("armor")?.GetInt("helmetHealth", 0) ?? 0;
    public static int HelmetTypeForTests(this ActorDefinition def) =>
        def.FindComponent("armor")?.GetInt("helmetType", 0) ?? 0;
}
