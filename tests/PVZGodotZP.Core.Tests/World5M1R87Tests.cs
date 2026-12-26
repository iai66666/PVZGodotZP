using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>R87 REVIEW24-VIS-01: source Plant::Fire tail Plant.cpp 4658-4660 subtracts 5
/// from EVERY Fire caller's aOriginY when a FlowerPot is at invariant mPlantCol/mRow.
/// StarFruitFire (Plant.cpp 913-944) is a direct bypass with NO pot adjustment.</summary>
public sealed class World5M1R87Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class R87Host : NullActorHost, IActorHost
    {
        public R87Host(uint seed) : base(seed) { }
        public bool PotAll { get; set; }
        public int PotColumn { get; set; } = -1;
        public int PotRow { get; set; }
        public List<(int Column, int Row)> PotQueries { get; } = new();
        public bool HasFlowerPotAt(int column, int row)
        {
            PotQueries.Add((column, row));
            return PotAll || (column == PotColumn && row == PotRow);
        }
        public override bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
            DamageRangeFlags rangeFlags, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var other in Zombies)
            {
                if (other is null || !other.IsZombie || !other.IsAlive || other.IsPreview) continue;
                if (other.Row != actor.Row) continue;
                if (!CombatEligibility.EffectedByDamage(other, rangeFlags)) continue;
                if (!RangedAttackTargetRules.Qualifies(attackLeft, attackRight, other.X, ZombieBodySpan.From(other))) continue;
                if (best is null || other.X < best.X) best = other;
            }
            if (best is null) return false;
            target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
                best.Definition, best.CanBeEaten, best.Sleeping);
            return true;
        }
    }

    private static ActorInstance Spawn(R87Host host, string id, float x, float y, int row, int column, long handle)
    {
        var def = Catalog.Get(id);
        var actor = ActorSimulation.Spawn(Catalog, def, handle, x, y, row, column, true, host);
        if (def.Kind == ActorKind.Plant) host.Plants.Add(actor); else host.Zombies.Add(actor);
        return actor;
    }

    private static void Step(R87Host host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void R87_AllImplementedFireShooters_UseFixedColumnPotTail_AndBypassSetIsOnlyStarfruit()
    {
        var cat = Catalog;
        var implementedShooters = cat.Plants.Where(p => p.Status == ActorImplementationStatus.Implemented &&
            (p.Shoot is not null || p.Components.Any(c => c.Type == "splitpea"))).Select(p => p.LegacyId).OrderBy(s => s).ToArray();
        // Static coverage: all twelve implemented shooting plant definitions (11 Plant::Fire
        // callers incl. Fume's row-area Fire + Starfruit direct bypass). Fume consumes no
        // projectile/muzzle originY; its row-area geometry is X only and has no -5 site.
        Assert.Equal(new[] { "CABBAGE_PULT", "CACTUS", "CATTAIL", "FUME_SHROOM", "GATLING_PEA", "GLOOM_SHROOM", "KERNEL_PULT", "MELON_PULT", "PEASHOOTER", "PUFF_SHROOM", "REPEATER",
            "SCAREDY_SHROOM", "SEA_SHROOM", "SNOW_PEA", "SPLIT_PEA", "STARFRUIT", "THREEPEATER", "WINTER_MELON" }, implementedShooters);
        var fireCallers = implementedShooters.Where(id => id != "STARFRUIT").ToArray();
        Assert.Equal(17, fireCallers.Length); // R147 P2 adds CATTAIL
        Assert.Contains("FUME_SHROOM", fireCallers);
        var fireDefs = cat.Plants.Where(p => p.Status == ActorImplementationStatus.Implemented &&
            (p.Shoot is not null || p.Components.Any(c => c.Type == "splitpea")) && p.LegacyId != "STARFRUIT").ToArray();
        Assert.Equal(17, fireDefs.Length); Assert.Contains(fireDefs, d => d.LegacyId == "FUME_SHROOM");
        foreach (var def in fireDefs)
        {
            var fireId = def.Id;
            var potHost = new R87Host(0x8701u) { PotAll = true };
            var actor = Spawn(potHost, fireId, 360f, 300f, 2, 4, 1);
            Assert.Equal(-5f, ActorSimulation.PlantFirePotOffsetY(actor, potHost));
            Assert.Equal(actor.Y + 7f - 5f, ActorSimulation.AdjustPlantFireOriginY(actor, potHost, actor.Y + 7f), 3);
            var dryHost = new R87Host(0x8701u);
            var dryActor = Spawn(dryHost, fireId, 360f, 300f, 2, 4, 1);
            Assert.Equal(0f, ActorSimulation.PlantFirePotOffsetY(dryActor, dryHost));
        }
        // Plant::Fire uses fixed mPlantCol, even after Squash-style X displacement to another column.
        var movedHost = new R87Host(0x8702u) { PotColumn = 4, PotRow = 2 };
        var moved = Spawn(movedHost, "P_01", 360f, 300f, 2, 4, 1);
        moved.X = 447f; // geometric column 5, while PlantCellColumn stays 4
        movedHost.PotQueries.Clear();
        Assert.Equal(5, PlantStackRules.CellColumn(moved.X)); Assert.Equal(4, moved.PlantCellColumn);
        Assert.Equal(-5f, ActorSimulation.PlantFirePotOffsetY(moved, movedHost));
        Assert.Equal((4, 2), Assert.Single(movedHost.PotQueries));
    }

    [Fact]
    public void R87_ReleaseShot_AllStraightFireCallersAndLobbedCabbageUseExactlyOnePotMinus5()
    {
        // All ReleaseShot-based Plant::Fire callers plus the lobbed control. Non-lob uses muzzle or
        // Shoot.OriginY. Cabbage keeps its source -12 but must receive the shared tail ONCE (not -10).
        var ids = new[] { "P_01", "P_06", "P_08", "P_09", "P_14", "P_25", "P_27", "P_33" };
        foreach (var id in ids)
        {
            var host = new R87Host(0x8710u) { PotColumn = 4, PotRow = 2 };
            var actor = Spawn(host, id, 360f, 300f, 2, 4, 1);
            var shoot = actor.ActiveShoot ?? actor.Definition.Shoot; Assert.NotNull(shoot);
            host.Projectiles.Clear(); host.Events.Clear(); host.PotQueries.Clear();
            actor.ShotReleasePending = true;
            ActorSimulation.ReleaseShot(actor, host, 10f, 20f);
            var shot = Assert.Single(host.Projectiles);
            var baseY = actor.Y + (shoot!.OriginY ?? 20f);
            Assert.Equal(baseY - 5f, shot.Y, 3);
            Assert.NotEqual(baseY - 10f, shot.Y, 3);
            Assert.Contains((4, 2), host.PotQueries); // fixed planted column, not any other
            var shotEvent = Assert.Single(host.Events.Where(e => e.Type == ActorEventType.Shot));
            Assert.Equal(shot.Y, shotEvent.Y, 3);
            if (shoot.FireParticle.Length > 0)
            {
                var particle = Assert.Single(host.Events.Where(e => e.Type == ActorEventType.Particle && e.Text == shoot.FireParticle));
                Assert.Equal(shot.Y + shoot.FireParticleOffsetY, particle.Y, 3);
            }
        }
    }

    [Fact]
    public void R87_SplitPeaDirectFireFrontAndBack_GetPotMinus5_OnBothHeads()
    {
        var host = new R87Host(0x8721u) { PotAll = true };
        var plant = Spawn(host, "P_29", 200f, 0f, 0, 2, 1);
        var front = Spawn(host, "Z_01", 500f, 0f, 0, 0, 2);
        var back = Spawn(host, "Z_01", 60f, 0f, 0, 0, 3);
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.Equal(2, host.Events.Count(e => e.Type == ActorEventType.ShotStarted));
        Assert.Equal(0, plant.SplitPeaFrontShotTick);
        Assert.Equal(0, plant.SplitPeaBackShotTick);
        for (var i = 0; i < 25; i++) Step(host, plant); // counter 26 → 1 on the 26th total Step
        Assert.Equal(2, host.Projectiles.Count);
        Assert.All(host.Projectiles, p => Assert.Equal(plant.Y + plant.MuzzleLocalY - 5f, p.Y, 3));
        Assert.All(host.Projectiles, p => Assert.Equal(-38f, p.Y, 3)); // -33 source origin -5 pot
        Assert.Equal("PEA", host.Projectiles[0].ProjectileId);
        Assert.Equal("BACK_PEA", host.Projectiles[1].ProjectileId);
    }

    [Fact]
    public void R87_ThreepeaterMultiRowDirectFire_AllThreePeasGetPotMinus5()
    {
        var host = new R87Host(0x8731u) { PotAll = true };
        var plant = Spawn(host, "P_19", 200f, 300f, 2, 2, 1);
        var target = Spawn(host, "Z_01", 560f, 300f, 2, 0, 2); target.Speed = 0f;
        plant.AttackCooldown = 1;
        for (var i = 0; i < 300 && host.Projectiles.Count == 0; i++) Step(host, plant);
        Assert.Equal(3, host.Projectiles.Count);
        Assert.All(host.Projectiles, p => Assert.Equal(plant.Y + 10f - 5f, p.Y, 3));
        Assert.All(host.Projectiles, p => Assert.Equal(305f, p.Y, 3));
    }

    [Fact]
    public void R87_StarfruitDirectBypass_OnSameRoofPot_StillHasNoMinus5()
    {
        var host = new R87Host(0x8741u) { PotAll = true };
        var plant = Spawn(host, "P_30", 200f, 150f, 0, 2, 1);
        var target = Spawn(host, "Z_01", 60f, 150f, 0, 0, 2);
        plant.AttackCooldown = 1;
        for (var i = 0; i < 500 && host.StarShots.Count == 0; i++) Step(host, plant);
        Assert.NotEmpty(host.StarShots);
        Assert.All(host.StarShots, s => Assert.Equal(plant.Y + 25f, s.Y, 3)); // source StarFruitFire mY+25, NO pot tail
        Assert.All(host.StarShots, s => Assert.NotEqual(plant.Y + 20f, s.Y, 3));
    }

    [Fact]
    public void R88_SnowPeaPuffAndTrail_DataIsSourceFaithfulAndCatalogImagesResolve()
    {
        var cat = Catalog; var snow = cat.Get("P_06"); var shoot = snow.Shoot!;
        Assert.Equal("snowpea_puff", shoot.FireParticle);
        Assert.Equal(8f, shoot.FireParticleOffsetX); Assert.Equal(13f, shoot.FireParticleOffsetY);
        // Source Plant.cpp:4666 MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,mRow,1); row-relative, not top400000.
        Assert.Equal(RowBandZ.MowerSlot + 1, shoot.FireParticleRowZSlot);
        Assert.Equal(RowBandZ.At(1, RowBandZ.MowerSlot + 1), RowBandZ.At(1, shoot.FireParticleRowZSlot)); // row1=161
        var proj = cat.GetProjectile("SNOW_PEA");
        Assert.Equal("snowpea_trail", proj.TrailParticle);
        Assert.Equal(8f, proj.TrailOffsetX); Assert.Equal(13f, proj.TrailOffsetY);
        Assert.Equal(new[] { "shoot", "snow_pea_sparkles" }, proj.FireCues);
        Assert.Equal(1000, proj.ChillTicks); Assert.Equal(0.4f, proj.ChillSpeedFactor);
        var particles = ParticleCatalog.Default;
        Assert.Equal(48, particles.Systems.Count); // R150: + gloomcloud/wintermelonimpact/blastmark/popcorn_splash/imitater_morph
        Assert.True(particles.Systems.ContainsKey("snowpea_puff"));
        Assert.True(particles.Systems.ContainsKey("snowpea_trail"));
        var puff = particles.Systems["snowpea_puff"];
        Assert.Equal("SnowPeaPuff", puff.SourceName);
        Assert.Equal("compiled/particles/SnowPeaPuff.xml.compiled", puff.SourceEntry);
        Assert.Equal("0d463864066a5426106ff2ce4f12bc46e772326bc46410d4730320854a94df17", puff.SourceEntrySha256);
        Assert.Equal(2, puff.EmitterCount); Assert.Equal(2, puff.Emitters.Count);
        Assert.Equal("IMAGE_SNOWPEA_PUFF", puff.Emitters[0].Image); Assert.Equal(20f, puff.Emitters[0].SystemDuration.Evaluate(0, 0));
        Assert.Equal("IMAGE_SNOWPEA_PARTICLES", puff.Emitters[1].Image); Assert.Equal(20f, puff.Emitters[1].SystemDuration.Evaluate(0, 0));
        var trail = particles.Systems["snowpea_trail"];
        Assert.Equal("SnowPeaTrail", trail.SourceName);
        Assert.Equal("compiled/particles/SnowPeaTrail.xml.compiled", trail.SourceEntry);
        Assert.Equal("56fdeef6da9b4758ddea72988b5a2a96f96f03b623082b9f54ae754a6e6aa9f1", trail.SourceEntrySha256);
        Assert.Equal(2, trail.EmitterCount); Assert.Equal(2, trail.Emitters.Count);
        Assert.Equal("IMAGE_SNOWFLAKES", trail.Emitters[0].Image);
        Assert.Equal(20f, trail.Emitters[0].SystemDuration.Evaluate(0, 0));
        Assert.Equal(20f, trail.Emitters[0].SpawnRate.Evaluate(0, 0));
        Assert.Equal("FadeOut", trail.Emitters[1].Name); Assert.True(trail.Emitters[1].CrossFadeDuration.IsSet);
        Assert.Equal(50f, trail.Emitters[1].CrossFadeDuration.Evaluate(0, 0));
        Assert.Equal(("particles/SnowPea_puff.png", 6, 1), (particles.Images["IMAGE_SNOWPEA_PUFF"].File, particles.Images["IMAGE_SNOWPEA_PUFF"].Columns, particles.Images["IMAGE_SNOWPEA_PUFF"].Rows));
        Assert.Equal(("particles/SnowPea_particles.png", 3, 1), (particles.Images["IMAGE_SNOWPEA_PARTICLES"].File, particles.Images["IMAGE_SNOWPEA_PARTICLES"].Columns, particles.Images["IMAGE_SNOWPEA_PARTICLES"].Rows));
        Assert.Equal(("particles/SnowFlakes.png", 3, 1), (particles.Images["IMAGE_SNOWFLAKES"].File, particles.Images["IMAGE_SNOWFLAKES"].Columns, particles.Images["IMAGE_SNOWFLAKES"].Rows));
    }

    [Fact]
    public void R88_SnowPeaReleaseShot_EmitsMuzzleAtPostPotOriginPlus8_13_Row61Z_AndSparklesCueOnce()
    {
        var host = new R87Host(0x8811u) { PotColumn = 0, PotRow = 1 };
        var actor = Spawn(host, "P_06", 40f, 255f, 1, 0, 1);
        Assert.Equal(40f, actor.X); Assert.Equal(255f, actor.Y);
        host.Projectiles.Clear(); host.Events.Clear(); host.Cues.Clear(); host.PotQueries.Clear();
        actor.ShotReleasePending = true;
        ActorSimulation.ReleaseShot(actor, host, 61.6f, 15.7f);
        var shot = Assert.Single(host.Projectiles);
        Assert.Equal("SNOW_PEA", shot.ProjectileId); Assert.Equal(101.6f, shot.X, 3); Assert.Equal(265.7f, shot.Y, 3);
        var particle = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle);
        Assert.Equal("snowpea_puff", particle.Text);
        Assert.Equal(109.6f, particle.X, 3); Assert.Equal(278.7f, particle.Y, 3); // post-pot shotY265.7 +13
        Assert.Equal(RowBandZ.At(1, 61), particle.A); Assert.Equal(161, particle.A);
        Assert.Contains((0, 1), host.PotQueries);
        Assert.Equal(1, host.Cues.Count(c => c == "snow_pea_sparkles"));
        Assert.Equal(1, host.Cues.Count(c => c == "shoot"));
        Assert.Single(host.Events, e => e.Type == ActorEventType.Shot);
    }

    [Fact]
    public void R88_SnowPeaTrailState_IsAttached20TickSnowflakeEmitter_ThenFinished()
    {
        var trail = ParticleCatalog.Default.Systems["snowpea_trail"];
        var state = new ParticleEffectState(trail, 109.6f, 278.7f, 0x8812u);
        Assert.Equal("snowpea_trail", state.Name);
        Assert.Equal(20, state.EmitterDuration(0));
        Assert.Equal(2, state.Definition.Emitters.Count); // main SnowFlakes emitter + FadeOut target definition
        Assert.False(state.Finished);
        for (var i = 0; i < 19; i++) { state.Step(); Assert.False(state.Finished); }
        Assert.True(state.TotalSpawned > 0); Assert.True(state.LiveParticleCount > 0);
        state.Step(); Assert.Equal(20, state.Updates);
        // Extracted particleFlags=41 includes SYSTEM_LOOPS (bit3): the 20-tick emitter cycles while attached.
        Assert.False(state.Finished); Assert.Equal(0, state.EmitterAge(0));
        Assert.True(state.TriggerCrossFade("FadeOut")); // R92: target already age1 at arm (fraction1/49)
        for (var i = 0; i < 80 && !state.Finished; i++) state.Step();
        Assert.True(state.Finished); Assert.Equal(70, state.Updates); // 20 loop updates + 50 further updates; target deleted at hit+50
        var puff = ParticleCatalog.Default.Systems["snowpea_puff"];
        var puffState = new ParticleEffectState(puff, 109.6f, 278.7f, 0x8813u);
        Assert.Equal(20, puffState.EmitterDuration(0)); Assert.Equal(20, puffState.EmitterDuration(1));
        for (var i = 0; i < 20; i++) puffState.Step();
        Assert.True(puffState.TotalSpawned > 0); Assert.True(puffState.Finished);
    }

    private static List<(int Age, float X, float Y)> R89ParticleSnapshots(ParticleEffectState state)
    {
        var result = new List<(int Age, float X, float Y)>();
        var emitters = (System.Collections.IEnumerable)(typeof(ParticleEffectState)
            .GetField("_emitters", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(state)!);
        foreach (var emitter in emitters)
        {
            var particles = (System.Collections.IEnumerable)emitter.GetType()
                .GetField("Particles", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(emitter)!;
            foreach (var particle in particles)
            {
                var t = particle.GetType();
                result.Add(((int)t.GetField("Age", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(particle)!,
                    (float)t.GetField("X", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(particle)!,
                    (float)t.GetField("Y", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(particle)!));
            }
        }
        return result;
    }

    [Fact]
    public void R89_TrailFlags41_NewParticlesStartAge1_AndTranslateLeavesExistingParticlesInPlace()
    {
        var trail = ParticleCatalog.Default.Systems["snowpea_trail"];
        var state = new ParticleEffectState(trail, 300f, 200f, 0x8901u);
        for (var i = 0; i < 20; i++) state.Step(); // 20-tick loop boundary: fourth spawn age1
        Assert.Equal(20, state.Updates);
        var before = R89ParticleSnapshots(state);
        Assert.Equal(new[] { 16, 11, 6, 1 }, before.Select(p => p.Age).ToArray()); // RANDOM_START_TIME bit6 clear
        Assert.Equal(4, state.LiveParticleCount);
        var cx = state.CenterX; var cy = state.CenterY;
        state.Translate(10f, -5f);
        Assert.Equal(cx + 10f, state.CenterX); Assert.Equal(cy - 5f, state.CenterY);
        var after = R89ParticleSnapshots(state);
        Assert.Equal(before, after); // flags41 bit5 DONT_FOLLOW: existing particles do not move with emitter
        // A normal muzzle system (flags1, bit5 clear) still carries its existing particles with the emitter.
        var muzzle = ParticleCatalog.Default.Systems["puff_shroom_muzzle"];
        var follow = new ParticleEffectState(muzzle, 300f, 200f, 0x8902u);
        for (var i = 0; i < 15; i++) follow.Step();
        Assert.True(follow.LiveParticleCount > 0);
        var fBefore = R89ParticleSnapshots(follow);
        follow.Translate(10f, -5f);
        var fAfter = R89ParticleSnapshots(follow);
        Assert.Equal(fBefore.Select(p => (p.X + 10f, p.Y - 5f)).ToArray(), fAfter.Select(p => (p.X, p.Y)).ToArray());
        // The corrected bit6 still selects random start age for a real bit6 emitter (lantern_shine flags2137).
        var random = ParticleCatalog.Default.Systems["lantern_shine"];
        var randomState = new ParticleEffectState(random, 300f, 200f, 0x8903u);
        for (var i = 0; i < 30; i++) randomState.Step();
        Assert.True(randomState.TotalSpawned > 0);
        Assert.Contains(R89ParticleSnapshots(randomState), p => p.Age > 1);
    }

    [Fact]
    public void R89_SnowPeaTrail_KillImmediately_ClearsAllParticlesWithoutFadeOut()
    {
        var trail = ParticleCatalog.Default.Systems["snowpea_trail"];
        var state = new ParticleEffectState(trail, 300f, 200f, 0x8911u);
        for (var i = 0; i < 14; i++) state.Step();
        Assert.True(state.LiveParticleCount > 0); Assert.True(state.TotalSpawned > 0);
        var updates = state.Updates; var spawned = state.TotalSpawned;
        state.KillImmediately();
        Assert.True(state.Finished); Assert.Equal(0, state.LiveParticleCount); Assert.Equal(0, state.LiveEmitterCount);
        Assert.False(state.TriggerCrossFade("FadeOut")); // already dead -> no fade path
        state.Step(); Assert.Equal(updates, state.Updates); Assert.Equal(spawned, state.TotalSpawned);
        Assert.Empty(R89ParticleSnapshots(state));
    }

    [Fact]
    public void R89_PuffAndScaredyMuzzleZ_IsRowRelativeMower61_ThroughSharedFireEvent()
    {
        foreach (var id in new[] { "P_09", "P_14" })
        {
            var cat = Catalog; var def = cat.Get(id);
            Assert.Equal(RowBandZ.MowerSlot + 1, def.Shoot!.FireParticleRowZSlot);
            Assert.Equal(45, def.Shoot.FireParticleZIndex); // legacy absolute default no longer400000
            var host = new R87Host(0x8921u);
            var actor = Spawn(host, id, 200f, 300f, 2, 2, 1);
            host.Projectiles.Clear(); host.Events.Clear(); host.Cues.Clear();
            actor.ShotReleasePending = true;
            ActorSimulation.ReleaseShot(actor, host, 10f, 20f);
            var pe = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "puff_shroom_muzzle");
            Assert.Equal(RowBandZ.At(2, RowBandZ.MowerSlot + 1), pe.A); Assert.Equal(261, pe.A);
            Assert.NotEqual(400000, pe.A);
        }
    }

    private static int R90MaxCrossFadeAge(ParticleEffectState state)
    {
        var max = 0;
        var emitters = (System.Collections.IEnumerable)(typeof(ParticleEffectState)
            .GetField("_emitters", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(state)!);
        foreach (var emitter in emitters)
        {
            var particles = (System.Collections.IEnumerable)emitter.GetType()
                .GetField("Particles", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(emitter)!;
            foreach (var particle in particles)
            {
                var age = (int)particle.GetType().GetField("CrossFadeAge", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(particle)!;
                max = Math.Max(max, age);
            }
        }
        return max;
    }

    private static List<float> R92RenderAlphas(ParticleEffectState state)
    {
        var items = new List<ParticleRenderItem>();
        state.FillRenderItems(items);
        return items.Select(i => i.Alpha).ToList();
    }

    [Fact]
    public void R92_DetachedTrail_HitTickArmsTargetAge1_FractionAndRemovalAtHitPlus50_BothSnowPeaAndPuff()
    {
        var seed = 0x9201u;
        foreach (var name in new[] { "snowpea_trail", "puff_shroom_trail" })
        {
            var def = ParticleCatalog.Default.Systems[name];
            var fadeDef = def.Emitters.Single(e => e.Name == "FadeOut");
            var state = new ParticleEffectState(def, 300f, 200f, seed++);
            for (var i = 0; i < 14; i++) state.Step();
            Assert.True(state.LiveParticleCount > 0);
            var preAlphas = R92RenderAlphas(state);
            Assert.Equal(state.LiveParticleCount, preAlphas.Count);
            var preUpdates = state.Updates;
            // Hit tick: source CrossFade constructs/Updates target: alive target age1, timeValue0.
            // The source emitter is not stepped this tick (runtime skip), so Updates unchanged.
            Assert.True(state.TriggerCrossFade("FadeOut"));
            Assert.Equal(preUpdates, state.Updates);
            Assert.Equal(1, R90MaxCrossFadeAge(state));
            var armAlphas = R92RenderAlphas(state);
            Assert.Equal(preAlphas.Count, armAlphas.Count);
            for (var i = 0; i < preAlphas.Count; i++)
            {
                var expected = preAlphas[i] + (1f - preAlphas[i]) * (1f / 49f);
                Assert.InRange(MathF.Abs(armAlphas[i] - expected), 0f, 0.0002f);
            }
            var previousAlphas = armAlphas;
            for (var n = 1; n <= 48; n++)
            {
                state.Step();
                Assert.False(state.Finished);
                Assert.Equal(n + 1, R90MaxCrossFadeAge(state)); // target age n+1
                var alphas = R92RenderAlphas(state);
                Assert.Equal(preAlphas.Count, alphas.Count);
                previousAlphas = alphas;
                if (n == 48)
                {
                    // fraction=(48+1)/49=1 -> rendered alpha is exactly target own alpha at timeValue48/49 =1/49.
                    var finalTargetAlpha = fadeDef.ParticleAlpha.Evaluate(48f / 49f, 0f);
                    for (var i = 0; i < alphas.Count; i++) Assert.InRange(MathF.Abs(alphas[i] - finalTargetAlpha), 0f, 0.0002f);
                }
            }
            state.Step(); // hit+49: target age50, own alpha timeValue1→0; live still exists but not visible
            Assert.False(state.Finished); Assert.Equal(50, R90MaxCrossFadeAge(state));
            Assert.Empty(R92RenderAlphas(state)); Assert.True(state.LiveParticleCount > 0);
            state.Step(); // hit+50: target age>=50 deletes it; emitter dead; port Finished at target/emitter death
            Assert.True(state.Finished); Assert.Equal(preUpdates + 50, state.Updates);
            Assert.Equal(0, state.LiveParticleCount);
        }
    }

    private sealed class R93Obs
    {
        public float X, Y, VX, VY, TimeValue, LastTimeValue, AlphaInterp, ScaleInterp;
        public int Age, Duration, CrossFadeAge, CrossFadeTotal;
        public readonly float[] FieldInterpX = new float[8];
        public readonly float[] FieldInterpY = new float[8];
    }

    private sealed class R93Model
    {
        public float X, Y, VX, VY, TimeValue, LastTimeValue;
        public int Age, Duration;
    }

    private static List<R93Obs> R93Snapshots(ParticleEffectState state)
    {
        var result = new List<R93Obs>();
        var emitters = (System.Collections.IEnumerable)(typeof(ParticleEffectState)
            .GetField("_emitters", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(state)!);
        foreach (var emitter in emitters)
        {
            var particles = (System.Collections.IEnumerable)emitter.GetType()
                .GetField("Particles", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(emitter)!;
            foreach (var p in particles)
            {
                var t = p.GetType();
                float F(string name) => (float)t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(p)!;
                int I(string name) => (int)t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(p)!;
                var interp = (float[])t.GetField("Interp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(p)!;
                var o = new R93Obs { X = F("X"), Y = F("Y"), VX = F("VX"), VY = F("VY"), TimeValue = F("TimeValue"), LastTimeValue = F("LastTimeValue"),
                    Age = I("Age"), Duration = I("Duration"), CrossFadeAge = I("CrossFadeAge"), CrossFadeTotal = I("CrossFadeTotal"), AlphaInterp = interp[3], ScaleInterp = interp[7] };
                Array.Copy((float[])t.GetField("FieldInterpX", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(p)!, o.FieldInterpX, 8);
                Array.Copy((float[])t.GetField("FieldInterpY", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!.GetValue(p)!, o.FieldInterpY, 8);
                result.Add(o);
            }
        }
        return result;
    }

    private static R93Model R93Init(R93Obs o) => new R93Model { X = o.X, Y = o.Y, VX = o.VX, VY = o.VY, TimeValue = o.TimeValue, LastTimeValue = o.LastTimeValue, Age = o.Age, Duration = o.Duration };

    /// <summary>Independent source model PvzpParticle.cpp 635-672 during CrossFade: normal aging until
    /// duration; only from age>=duration is age held at duration-1. Fields 1 friction,2 acceleration,6 position.</summary>
    private static void R93SourceStep(ParticleEmitterDefinition def, R93Obs o, R93Model m)
    {
        var age = m.Age; var dur = m.Duration;
        if (age >= dur)
        {
            if ((def.ParticleFlags & 16) != 0) age = 0;
            else age = dur - 1; // source particle has mCrossFadeDuration=50 > 0
        }
        var tv = dur > 1 ? age / (float)(dur - 1) : 0f;
        for (var i = 0; i < def.ParticleFields.Count && i < 8; i++)
        {
            var f = def.ParticleFields[i];
            var x = f.X.Evaluate(tv, o.FieldInterpX[i]);
            var y = f.Y.Evaluate(tv, o.FieldInterpY[i]);
            if (f.FieldType == 1) { m.VX *= 1f - x; m.VY *= 1f - y; }
            else if (f.FieldType == 2) { m.VX += 0.01f * x; m.VY += 0.01f * y; }
            else if (f.FieldType == 6)
            {
                var lx = f.X.EvaluateFromLast(m.LastTimeValue, o.FieldInterpX[i]);
                var ly = f.Y.EvaluateFromLast(m.LastTimeValue, o.FieldInterpY[i]);
                m.X += x - lx; m.Y += y - ly;
            }
        }
        m.X += m.VX; m.Y += m.VY;
        m.Age = age + 1; m.LastTimeValue = tv; m.TimeValue = tv;
    }

    private static List<ParticleRenderItem> R93Items(ParticleEffectState state)
    {
        var items = new List<ParticleRenderItem>(); state.FillRenderItems(items); return items;
    }

    [Fact]
    public void R93_FadeOutSourceParticlesContinueAging_AllAlphaScalePositionTicksMatchSourceModel_BothSnowPeaAndPuff()
    {
        var seed = 0x9301u;
        foreach (var name in new[] { "snowpea_trail", "puff_shroom_trail" })
        {
            var def = ParticleCatalog.Default.Systems[name];
            var sourceDef = def.Emitters[0]; var fadeDef = def.Emitters.Single(e => e.Name == "FadeOut");
            var state = new ParticleEffectState(def, 300f, 200f, seed++);
            for (var i = 0; i < 14; i++) state.Step();
            var snapshot = R93Snapshots(state); var preItems = R93Items(state);
            Assert.True(snapshot.Count > 0); Assert.Equal(snapshot.Count, preItems.Count);
            Assert.True(state.TriggerCrossFade("FadeOut"));
            var models = snapshot.Select(R93Init).ToList();
            var alphaMismatchTicks = 0; var scaleMismatchTicks = 0; var posMismatchTicks = 0;
            var maxAlphaDiff = 0f; var maxScaleDiff = 0f; var maxPosDiff = 0f; var comparisons = 0; var sourceAgeAdvanced = false;
            for (var n = 1; n <= 48; n++)
            {
                state.Step();
                for (var i = 0; i < snapshot.Count; i++)
                {
                    R93SourceStep(sourceDef, snapshot[i], models[i]);
                    if (MathF.Abs(models[i].TimeValue - snapshot[i].TimeValue) > 0.0001f) sourceAgeAdvanced = true;
                }
                var items = R93Items(state);
                Assert.Equal(snapshot.Count, items.Count);
                var targetAlpha = fadeDef.ParticleAlpha.Evaluate(n / 49f, 0f); // R92 target own timeValue n/49
                var fraction = (n + 1) / 49f; // R92 target age n+1
                var tickAlpha = 0f; var tickScale = 0f; var tickPos = 0f;
                for (var i = 0; i < snapshot.Count; i++)
                {
                    var srcAlphaNow = sourceDef.ParticleAlpha.Evaluate(models[i].TimeValue, snapshot[i].AlphaInterp);
                    var expectedAlpha = srcAlphaNow + (targetAlpha - srcAlphaNow) * fraction;
                    var expectedScale = sourceDef.ParticleScale.Evaluate(models[i].TimeValue, snapshot[i].ScaleInterp);
                    var da = MathF.Abs(items[i].Alpha - expectedAlpha); var ds = MathF.Abs(items[i].ScaleX - expectedScale);
                    var dp = MathF.Max(MathF.Abs(items[i].X - models[i].X), MathF.Abs(items[i].Y - models[i].Y));
                    maxAlphaDiff = MathF.Max(maxAlphaDiff, da); maxScaleDiff = MathF.Max(maxScaleDiff, ds); maxPosDiff = MathF.Max(maxPosDiff, dp);
                    tickAlpha = MathF.Max(tickAlpha, da); tickScale = MathF.Max(tickScale, ds); tickPos = MathF.Max(tickPos, dp); comparisons++;
                }
                if (tickAlpha > 0.0005f) alphaMismatchTicks++;
                if (tickScale > 0.002f) scaleMismatchTicks++;
                if (tickPos > 0.05f) posMismatchTicks++;
            }
            Assert.True(sourceAgeAdvanced); // test is meaningful: source TimeValue evolves beyond hit snapshot
            Assert.Equal(0, alphaMismatchTicks); Assert.Equal(0, scaleMismatchTicks); Assert.Equal(0, posMismatchTicks);
            Assert.True(maxAlphaDiff <= 0.0005f); Assert.True(maxScaleDiff <= 0.002f); Assert.True(maxPosDiff <= 0.05f);
            Assert.True(comparisons >= 48);
        }
    }
}
