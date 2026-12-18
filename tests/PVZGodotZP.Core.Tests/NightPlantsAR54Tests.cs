using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r54 night plants A: P_10 Sun-shroom / P_11 Fume-shroom / P_14 Scaredy-shroom generic
/// runtime contracts. Source: work/pvz_research/rebuild/source-night.md §7.2/§8.2 and the
/// original Plant.cpp lines cited in each actors.json evidence. These are mechanism tests,
/// not a claim of full level/game acceptance.
/// </summary>
public class NightPlantsAR54Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorDefinition Plant(string id) => Catalog.Plants.Single(p => p.Id == id);
    private static ActorDefinition ZombieDef(string id) => Catalog.Zombies.Single(z => z.Id == id);

    private static ActorInstance Spawn(ActorCatalog catalog, R54Host host, string actorId, long handle,
        float x = 200f, float y = 277f, int row = 2)
    {
        var def = catalog.Get(actorId);
        host.Tick++;
        return ActorSimulation.Spawn(catalog, def, handle, x, y, row, 2, true, host);
    }

    private static void Step(R54Host host, params ActorInstance[] actors)
    {
        host.Tick++;
        foreach (var actor in actors)
            ActorSimulation.Step(actor, host);
    }

    private static ActorInstance ManualZombie(R54Host host, long handle, float x, int row, int shield = 0,
        int shieldType = 0, float? y = null)
    {
        var z = new ActorInstance();
        z.Initialize(ZombieDef("Z_01"), handle, x, y ?? (277f - 37f + row * 100f), row, 0, true);
        z.ShieldMaxHealth = shield;
        z.ShieldHealth = shield;
        z.ShieldType = shield > 0 ? shieldType : 0;
        host.Zombies.Add(z);
        return z;
    }

    [Fact]
    public void Data_P10_P11_P14_AreGenericComponentsWithOriginalContracts()
    {
        var sun = Plant("P_10");
        Assert.Equal(ActorImplementationStatus.Implemented, sun.Status);
        Assert.Equal("SunShroom", sun.Reanim!.Body);
        Assert.Null(sun.FindComponent("shooter"));
        var producer = sun.FindComponent("sunProducer")!;
        Assert.True(producer.GetBool("nocturnal", false));
        Assert.Equal(15, producer.GetInt("sunValue", -1));
        Assert.Equal(25, producer.GetInt("grownSunValue", -1));
        Assert.Equal(12000, producer.GetInt("growthTicks", -1));
        Assert.Equal(100, producer.GetInt("growAnimationTicks", -1)); // ceil(12 frames / 12 fps * 100)
        Assert.Equal((300, 1250), (producer.GetInt("initialMinTicks", -1), producer.GetInt("initialMaxTicks", -1)));
        Assert.Equal((2350, 2500), (producer.GetInt("intervalMinTicks", -1), producer.GetInt("intervalMaxTicks", -1)));
        Assert.Equal("plantgrow", producer.GetString("growCue", ""));
        Assert.Contains(sun.StateAnimations!, a => a.State == 0 && a.Animation == "anim_idle" && a.Loop && a.RateMinFps == 10f && a.RateMaxFps == 15f);
        Assert.Contains(sun.StateAnimations!, a => a.State == 1 && a.Animation == "anim_grow" && !a.Loop && a.RateFps == 12f);
        Assert.Contains(sun.StateAnimations!, a => a.State == 2 && a.Animation == "anim_bigidle" && a.Loop &&
            a.RateMinFps == 12f && a.RateMaxFps == 15f);

        var fume = Plant("P_11");
        Assert.Equal(ActorImplementationStatus.Implemented, fume.Status);
        Assert.Equal("Fumeshroom", fume.Reanim!.Body);
        Assert.Equal("NONE", fume.Projectile);
        Assert.Null(fume.FindComponent("shooter"));
        var area = fume.FindComponent("rowAreaAttack")!;
        Assert.True(area.GetBool("nocturnal", false));
        Assert.Equal(60f, area.GetFloat("attackOffsetX", 0f), 3);
        Assert.Equal(340f, area.GetFloat("attackWidth", 0f), 3);
        Assert.Equal(20, area.GetInt("damage", 0));
        Assert.Equal(2, area.GetInt("damageFlagsRaw", 0));
        Assert.Equal(DamageFlags.HitsShieldAndBody, (DamageFlags)area.GetInt("damageFlagsRaw", 0));
        Assert.Equal((150, 15, 1), (area.GetInt("launchRate", 0), area.GetInt("launchResetJitter", 0), area.GetInt("burstCount", 0)));
        Assert.Equal("fume", area.GetString("attackCue", ""));
        Assert.Equal("splat", area.GetString("hitCue", ""));
        Assert.Equal(150, fume.AttackInterval);
        Assert.NotNull(fume.Shoot);
        Assert.Equal((50, 35f, 30, 49, 17.15f), (fume.Shoot!.Counter, fume.Shoot.Rate, fume.Shoot.FrameCount, fume.Shoot.FireTick, fume.Shoot.FireFrame));
        Assert.Equal("body", fume.Shoot.Layer);

        var scaredy = Plant("P_14");
        Assert.Equal(ActorImplementationStatus.Implemented, scaredy.Status);
        Assert.Equal("ScaredyShroom", scaredy.Reanim!.Body);
        var hide = scaredy.FindComponent("threatHide")!;
        Assert.True(hide.GetBool("nocturnal", false));
        Assert.Equal(120f, hide.GetFloat("radiusPixels", 0f), 3);
        Assert.Equal(1, hide.GetInt("rowSpan", -1));
        Assert.Equal((0f, 20f), (hide.GetFloat("centerOffsetX", -1f), hide.GetFloat("centerOffsetY", -1f)));
        Assert.Equal((13, 10f), (hide.GetInt("hideAnimationFrames", 0), hide.GetFloat("hideAnimationFps", 0f)));
        Assert.Equal((10, 7f, 12f), (hide.GetInt("raiseAnimationFrames", 0), hide.GetFloat("raiseRateMinFps", 0f), hide.GetFloat("raiseRateMaxFps", 0f)));
        Assert.Equal(150, hide.GetInt("launchRate", 0));
        var shooter = scaredy.FindComponent("shooter")!;
        Assert.True(shooter.GetBool("holdShotAfterRelease", false));
        Assert.True(shooter.GetBool("nocturnal", false));
        Assert.Equal((1, 150, 15), (shooter.GetInt("burstCount", 0), shooter.GetInt("launchRate", 0), shooter.GetInt("launchResetJitter", 0)));
        Assert.Equal("SCAREDY_PUFF", scaredy.Projectile); // r61: spore body, Motion=Straight (D1)
        Assert.NotNull(scaredy.Shoot);
        Assert.Equal((25, 35f, 15, 24, 29f, 21f), (scaredy.Shoot!.Counter, scaredy.Shoot.Rate, scaredy.Shoot.FrameCount, scaredy.Shoot.FireTick, scaredy.Shoot.OriginX ?? -1f, scaredy.Shoot.OriginY ?? -1f));
        Assert.Contains(scaredy.StateAnimations!, a => a.State == 0 && a.Animation == "anim_idle" && a.Loop && a.RateMinFps == 10f && a.RateMaxFps == 15f && a.BlendTicks == 20);
        Assert.Contains(scaredy.StateAnimations!, a => a.State == 1 && a.Animation == "anim_scared" && !a.Loop && a.RateFps == 10f && a.BlendTicks == 10);
        // r92: PlayBodyReanim("anim_scaredidle", REANIM_LOOP, 10, 0.0f) leaves mAnimRate at the
        // previous 10fps (theAnimRate is only assigned when > 0): 11-frame loop, NOT rate-0 freeze.
        Assert.Contains(scaredy.StateAnimations!, a => a.State == 2 && a.Animation == "anim_scaredidle" && a.Loop && !a.Freeze && a.RateFps == 10f && a.BlendTicks == 10);
        Assert.Contains(scaredy.StateAnimations!, a => a.State == 3 && a.Animation == "anim_grow" && !a.Loop && a.RateMinFps == 7f && a.RateMaxFps == 12f && a.BlendTicks == 10);
        // Component order is the original UpdateScaredyShroom-before-UpdateShooter order.
        Assert.Equal(new[] { "health", "threatHide", "shooter" }, scaredy.Components.Select(c => c.Type));

        var fumeCue = FoleyCueTable.Get("fume");
        Assert.Equal((30, 10f), (fumeCue.FoleyType, fumeCue.PitchRange));
        Assert.Equal(new[] { "fume.ogg" }, fumeCue.Candidates);
        var growCue = FoleyCueTable.Get("plantgrow");
        Assert.Equal((63, -2f), (growCue.FoleyType, growCue.PitchRange));
        Assert.Equal(new[] { "plantgrow.ogg" }, growCue.Candidates);
        Assert.Equal(0, fume.Shoot!.FireFrame.CompareTo(17.15f));
    }

    [Fact]
    public void SunShroom_GrowsAt12000_Then100GrowTicks_Produces15Then25_PausesDuringGrowth()
    {
        var host = new R54Host(12345u) { IsNight = true };
        var catalog = Catalog;
        var sun = Spawn(catalog, host, "P_10", 101);
        var spawnTick = host.Tick;
        Assert.Equal(SunProducerComponent.StateSmall, sun.State);
        Assert.InRange(sun.StateTimer, 300, 1250);
        var growTick = -1;
        var bigTick = -1;
        for (var i = 0; i < 18000 && (bigTick < 0 || !host.Produced.Any(p => p.Value == 25)); i++)
        {
            Step(host, sun);
            if (sun.State == SunProducerComponent.StateGrowing && growTick < 0)
                growTick = host.Tick;
            if (sun.State == SunProducerComponent.StateBig && bigTick < 0)
                bigTick = host.Tick;
        }
        Assert.Equal(spawnTick + 12000, growTick); // exactly 12000 100Hz updates after placement
        Assert.Equal(growTick + 100, bigTick); // anim_grow: 12 frames @12fps = 100 updates
        var small = host.Produced.Where(p => p.Tick < growTick).ToList();
        var big = host.Produced.Where(p => p.Value == 25).ToList();
        Assert.NotEmpty(small);
        Assert.NotEmpty(big);
        Assert.All(small, p => Assert.Equal(15, p.Value));
        Assert.All(host.Produced.Where(p => p.Tick >= growTick), p => Assert.Equal(25, p.Value));
        // anim_grow covers ticks 12001..12100; UpdateSunShroom does not call
        // UpdateProductionPlant during GROWING, so no sun is emitted in those ticks.
        Assert.Empty(host.Produced.Where(p => p.Tick > growTick && p.Tick <= bigTick));
        Assert.Single(host.Cues, c => c == "plantgrow");
        Assert.Single(host.Events, e => e.Type == ActorEventType.StateChanged && e.A == SunProducerComponent.StateBig);
        // r58: PlantInitialize switch tail jitter moves the logical Sun-shroom by
        // Rand(10)-5 on both axes; the sun centre is still mX/mY + 30px (SunCoinRules).
        Assert.InRange(sun.X, 195f, 204f);
        Assert.InRange(sun.Y, 272f, 281f);
        Assert.All(host.Suns, s => Assert.Equal(sun.X + SunCoinRules.SunCenterOffset, s.X));
        Assert.All(host.Suns, s => Assert.Equal(sun.Y + SunCoinRules.SunCenterOffset, s.Y));
        Assert.Equal(0, sun.Health - 300);
    }

    [Fact]
    public void FumeShroom_RowArea_HitsEverySameRowOverlap_WithFlags2ShieldAndBody()
    {
        var host = new R54Host(4242u) { IsNight = true };
        var catalog = Catalog;
        var fume = Spawn(catalog, host, "P_11", 201);
        var shielded = ManualZombie(host, 1, 300f, 2, shield: 100, shieldType: 1); // body 336..378 inside 260..600
        var plain = ManualZombie(host, 2, 420f, 2);                              // body 456..498 inside
        var otherRow = ManualZombie(host, 3, 420f, 1);                           // wrong row
        var beyond = ManualZombie(host, 4, 621f, 2);                             // body left 657 > 600 (no overlap)
        var boundary = ManualZombie(host, 5, 564f, 2);                           // body 600..642: edge-touch overlap==0, strict >0 required
        var sliver = ManualZombie(host, 6, 563.5f, 2);                           // body 599.5..641.5: 0.5px overlap
        Assert.Contains("health", fume.Components.Select(c => c.Type));
        for (var i = 0; i < 500 && host.RowAreaSpecs.Count == 0; i++)
            Step(host, fume);
        Assert.Single(host.RowAreaSpecs);
        var spec = host.RowAreaSpecs[0];
        Assert.Equal(201, spec.SourceHandle);
        Assert.Equal(2, spec.Row);
        Assert.Equal(260f, spec.AttackLeft, 3);
        Assert.Equal(600f, spec.AttackRight, 3);
        Assert.Equal(20, spec.Damage);
        Assert.Equal(DamageFlags.HitsShieldAndBody, spec.Flags);
        Assert.Equal(3, host.RowAreaHits[0]);
        // Fume damage 20 with 0x2: shield and body/helmet BOTH lose 20.
        Assert.Equal(80, shielded.ShieldHealth);
        Assert.Equal(250, shielded.Health);
        Assert.Equal(250, plain.Health);
        Assert.Equal(270, otherRow.Health);
        Assert.Equal(270, beyond.Health);
        Assert.Equal(270, boundary.Health);
        Assert.Equal(250, sliver.Health);
        Assert.Equal(0, otherRow.ShieldHealth);
        // Plant::DoRowAreaDamage: FOLEY_SPLAT once per hit (3), then FOLEY_FUME once.
        Assert.Equal(new[] { "splat", "splat", "splat", "fume" }, host.Cues);
        var shot = host.Events.Single(e => e.Type == ActorEventType.Shot);
        Assert.Equal((3, 20, 2), (shot.A, shot.B, shot.C));
        Assert.Equal("rowAreaAttack", fume.Components[1].Type);
        var comp = fume.GetComponent<RowAreaAttackComponent>()!;
        Assert.Equal(DamageFlags.HitsShieldAndBody, comp.Flags);
        Assert.Equal((60f, 340f), (comp.AttackOffsetX, comp.AttackWidth));
    }

    [Fact]
    public void ScaredyShroom_120pxThreat_Lowering130_ScaredFreezesShooting_RaisingThenReloads()
    {
        var host = new R54Host(777u) { IsNight = true };
        var catalog = Catalog;
        var plant = Spawn(catalog, host, "P_14", 301);
        var z = ManualZombie(host, 11, 400f, 2, y: 277f - 37f); // row 2 zombie actor Y=240 (original rowY-40)
        // Far target 200px away: shooter fires, threat circle (center 200,297 r120 vs body 436..478,280..395) is empty.
        for (var i = 0; i < 400 && host.Projectiles.Count == 0; i++)
            Step(host, plant);
        Assert.Single(host.Projectiles);
        var first = host.Projectiles[0];
        Assert.Equal(("SCAREDY_PUFF", 20, 229f, 298f, 2), (first.ProjectileId, first.Damage, first.X, first.Y, first.Row));
        var fireTick = host.Tick;
        Assert.True(plant.ShotActive, "holdShotAfterRelease keeps ShotActive after the fire release");
        Assert.Equal(24, plant.ShotTick);
        Assert.Equal(1, plant.ShotsFired);
        // r60: FOLEY_THROW then FOLEY_PUFF at release (Plant::Fire 4543-4551).
        Assert.Equal(new[] { "shoot", "puff" }, host.Cues);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ShotStarted && e.A == 25);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ShotFrameReached && e.A == 24);

        // Put the zombie body 84px right of the plant: body left = 200+84+36 = 320 => circle boundary 120 inclusive.
        z.X = 284f;
        var clearTick = -1;
        var lowerTick = -1;
        for (var i = 0; i < 120 && lowerTick < 0; i++)
        {
            Step(host, plant);
            if (clearTick < 0 && !plant.ShotActive)
                clearTick = host.Tick;
            if (plant.State == ThreatHideComponent.StateLowering && lowerTick < 0)
            {
                lowerTick = host.Tick;
                Assert.False(plant.ShotActive);
            }
        }
        Assert.True(clearTick > fireTick);
        // mShootingCounter stays >0 during the tail of anim_shooting: hide cannot start until the
        // tick AFTER ShotActive drops (the hide component runs before the shooter).
        Assert.Equal(clearTick + 1, lowerTick);
        Assert.Equal(20, clearTick - fireTick); // ShotTick 24 at fire, clears when ShotTick>43 => 20 ticks later.
        Assert.Equal(ThreatHideComponent.StateLowering, plant.State);
        Assert.Equal(130, plant.StateTimer); // ceil(13 frames / 10fps * 100)
        Assert.Equal(149, plant.AttackCooldown); // hide resets 150 before shooter decrements
        for (var k = 1; k <= 129; k++)
        {
            Step(host, plant);
            Assert.Equal(ThreatHideComponent.StateLowering, plant.State);
            Assert.Equal(130 - k, plant.StateTimer);
            Assert.Equal(149, plant.AttackCooldown);
            Assert.Single(host.Projectiles);
        }
        Step(host, plant);
        Assert.Equal(ThreatHideComponent.StateScared, plant.State);
        Assert.Equal(0, plant.StateTimer);
        Assert.Equal(149, plant.AttackCooldown);
        var scaredTick = host.Tick;
        for (var k = 0; k < 600; k++)
        {
            Step(host, plant);
            Assert.Equal(ThreatHideComponent.StateScared, plant.State);
            Assert.Equal(149, plant.AttackCooldown);
            Assert.Single(host.Projectiles);
        }
        Assert.True(scaredTick > 0);

        // 1px beyond the inclusive radius: body left=321 => dx=121 >120. Shooter range still true.
        z.X = 285f;
        Step(host, plant);
        Assert.Equal(ThreatHideComponent.StateRaising, plant.State);
        Assert.InRange(plant.StateTimer, 84, 143); // ceil(100/rate), rate in [7,12]
        var raiseTimer = plant.StateTimer;
        Assert.Equal(149, plant.AttackCooldown);
        for (var k = 1; k < raiseTimer; k++)
        {
            Step(host, plant);
            Assert.Equal(ThreatHideComponent.StateRaising, plant.State);
            Assert.Equal(raiseTimer - k, plant.StateTimer);
            Assert.Equal(149, plant.AttackCooldown);
            Assert.Single(host.Projectiles);
        }
        Step(host, plant);
        Assert.Equal(ThreatHideComponent.StateReady, plant.State);
        var readyTick = host.Tick;
        Assert.Equal(148, plant.AttackCooldown); // resumes from previous 149, minus this tick's decrement
        for (var k = 1; k <= 147; k++)
        {
            Step(host, plant);
            Assert.Single(host.Projectiles);
            Assert.Equal(ThreatHideComponent.StateReady, plant.State);
        }
        for (var i = 0; i < 60 && host.Projectiles.Count < 2; i++)
            Step(host, plant);
        Assert.Equal(2, host.Projectiles.Count);
        Assert.Equal(172, host.Tick - readyTick); // 148 ticks cooldown to StartShot + 24 ticks to fire
        Assert.Equal(new[] { "shoot", "puff", "shoot", "puff" }, host.Cues);
    }

    [Fact]
    public void NightOnlyPlants_SleepInDay_FreezeTimers_NoStageAutoWake_ExplicitWakeResumes()
    {
        var catalog = Catalog;
        var host = new R54Host(99u) { IsNight = false };
        var sun = Spawn(catalog, host, "P_10", 1);
        var fume = Spawn(catalog, host, "P_11", 2);
        var scaredy = Spawn(catalog, host, "P_14", 3);
        // Far target so the Scaredy shooter would fire if awake.
        ManualZombie(host, 50, 520f, 2);
        var timer0 = sun.StateTimer;
        for (var i = 0; i < 400; i++)
            Step(host, sun, fume, scaredy);
        Assert.True(sun.Sleeping && fume.Sleeping && scaredy.Sleeping);
        Assert.Equal(SunProducerComponent.StateSmall, sun.State);
        Assert.Equal(timer0, sun.StateTimer);
        Assert.Empty(host.Produced);
        Assert.Empty(host.RowAreaSpecs);
        Assert.Empty(host.Projectiles);
        host.IsNight = true;
        Step(host, sun, fume, scaredy);
        // r59 / R57-A04: GOTY SetSleeping is called by PlantInitialize (day) and the Coffee Bean
        // wake counter / upgrade paths, never from a per-tick StageIsNight re-evaluation.
        // StageIsNight is constant for a board, so flipping the test host alone must not wake.
        Assert.True(sun.Sleeping && fume.Sleeping && scaredy.Sleeping);
        Assert.Empty(host.Produced);
        // The terminal SetSleeping(false): all three body rates are already >= 2 fps, so the
        // GOTY:600 conditional 10..15 roll is skipped and the shared RNG stays untouched.
        var wakeHash = host.Rng.StateHash();
        Assert.True(PlantSleepRules.SetSleeping(sun, false, host));
        Assert.True(PlantSleepRules.SetSleeping(fume, false, host));
        Assert.True(PlantSleepRules.SetSleeping(scaredy, false, host));
        Assert.Equal(wakeHash, host.Rng.StateHash());
        Step(host, sun, fume, scaredy);
        Assert.False(sun.Sleeping || fume.Sleeping || scaredy.Sleeping);
        for (var i = 0; i < 1500 && host.Produced.Count == 0; i++)
            Step(host, sun, fume, scaredy);
        Assert.Contains(host.Produced, p => p.Value == 15);
    }

    private sealed class R54Host : IActorHost
    {
        public R54Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; }
        public List<ActorInstance> Zombies { get; } = new();
        public List<SunRequest> Suns { get; } = new();
        public List<(int Tick, int Value, float X, float Y)> Produced { get; } = new();
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<RowAreaDamageSpec> RowAreaSpecs { get; } = new();
        public List<int> RowAreaHits { get; } = new();
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();

        public float GetRowY(int row) => 240f + row * 100f;

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var z in Zombies)
            {
                if (!z.IsAlive || z.Row != actor.Row || z.X < actor.X - 20f)
                    continue;
                if (best is null || z.X < best.X)
                    best = z;
            }
            if (best is null)
                return false;
            target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health, best.Definition);
            return true;
        }

        public bool TryGetZombieNearPoint(ActorInstance actor, float centerX, float centerY, float radiusPixels,
            int rowSpan, out ActorTarget target)
        {
            target = default;
            foreach (var z in Zombies)
            {
                if (!z.IsAlive || Math.Abs(z.Row - actor.Row) > rowSpan)
                    continue;
                if (!ExplosionGeometry.OverlapsZombieBody(centerX, centerY, radiusPixels, z.X, z.Y,
                        ZombieBodySpan.From(z.Definition)))
                    continue;
                target = new ActorTarget(z.Handle, z.ActorId, z.X, z.Y, z.Row, z.Health, z.Definition);
                return true;
            }
            return false;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id,
                projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage, x, y, row, direction));

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }

        public void SunRequest(ActorInstance source, int value, float x, float y)
        {
            Suns.Add(new SunRequest(source.Handle, value, x, y));
            Produced.Add((Tick, value, x, y));
        }

        public void ChompRequest(ActorInstance source, ActorTarget target) { }

        public int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec)
        {
            RowAreaSpecs.Add(spec);
            var hits = 0;
            foreach (var z in Zombies)
            {
                if (!z.IsAlive || !RowAreaDamageFilter.Hits(in spec, z.X, z.Row, ZombieBodySpan.From(z.Definition)))
                    continue;
                ActorSimulation.ApplyDamage(z, spec.Damage, spec.Kind, this, spec.Flags);
                hits++;
            }
            RowAreaHits.Add(hits);
            return hits;
        }

        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
