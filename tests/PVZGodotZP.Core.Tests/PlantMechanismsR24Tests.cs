using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r24 plant mechanisms (EN 1.0.0.1051):
///  - CherryBomb: fuse countdown 100, anim_explode + reverse_explosion cue at spawn, DoSpecial
///    at tick 100 with FOLEY_CHERRYBOMB+JUICY, pixel explosion (mX+40, mY+40, radius 115,
///    rowRange 1, 1800 damage), PARTICLE_POWIE and same-tick removal.
///  - Wallnut: health stages CRACKED1/2 (&lt; max*2/3 / &lt; max/3, integer division),
///    stage-entry WALLNUT_EAT_LARGE, eaten slowdown data and chomp_soft + WALLNUT_EAT_SMALL at
///    the eater's mouth on the chew timed events.
///  - Original 100 Hz particle simulation for Powie / WallnutEatLarge / WallnutEatSmall.
/// </summary>
public class PlantMechanismsR24Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorDefinition Plant(ActorCatalog c, string id) => c.Plants.Single(p => p.Id == id);

    // ---------------------------------------------------------------- data contracts

    [Fact]
    public void CherryBomb_Data_IsOriginalFuseAndPixelExplosion()
    {
        var cherry = Plant(Catalog, "P_03");
        var fuse = cherry.FindComponent("fuseExplosion");
        Assert.NotNull(fuse);
        Assert.Equal(100, fuse!.GetInt("fuseTicks", -1));
        Assert.Equal(1800, fuse.GetInt("damage", -1));
        Assert.Equal(40f, fuse.GetFloat("centerOffsetX", -1f));
        Assert.Equal(40f, fuse.GetFloat("centerOffsetY", -1f));
        Assert.Equal(115f, fuse.GetFloat("radiusPixels", -1f));
        Assert.Equal(1, fuse.GetInt("rowSpan", -1));
        Assert.Equal("anim_explode", fuse.GetString("fuseAnimation", ""));
        Assert.Equal(10f, fuse.GetFloat("fuseAnimationRateMin", -1f));
        Assert.Equal(15f, fuse.GetFloat("fuseAnimationRateMax", -1f));
        Assert.Equal("reverse_explosion", fuse.GetString("fuseCue", ""));
        Assert.Equal(new[] { "cherrybomb", "juicy" }, fuse.GetStringList("detonationCues"));
        Assert.Equal("powie", fuse.GetString("detonationParticle", ""));
        Assert.Equal(45, fuse.GetInt("detonationParticleZIndex", -1));
        Assert.Equal(12, fuse.GetInt("shakeTicks", -1));
        Assert.Equal(3, fuse.GetInt("shakeX", -1));
        Assert.Equal(-4, fuse.GetInt("shakeY", 0));
        // No other plant was given r24 plant-only data by accident.
        Assert.Null(Plant(Catalog, "P_01").HealthStages);
        Assert.Null(Plant(Catalog, "P_02").HealthStages);
        Assert.Null(Plant(Catalog, "P_02").ChewFeedback);
        Assert.Null(cherry.HealthStages);
    }

    [Fact]
    public void Wallnut_Data_HealthStagesCracked1Then2_AndChompSoft()
    {
        var wallnut = Plant(Catalog, "P_04");
        Assert.Equal(4000, wallnut.Health);
        var stages = wallnut.HealthStages;
        Assert.NotNull(stages);
        Assert.Equal(2, stages!.Stages.Count);
        // Most-damaged stage first: < max/3 (1333) -> CRACKED2; else < max*2/3 (2666) -> CRACKED1.
        var cracked2 = stages.Stages[0];
        Assert.Equal("cracked2", cracked2.Id);
        Assert.Equal(1, cracked2.HealthBelowNumerator);
        Assert.Equal(3, cracked2.HealthBelowDenominator);
        Assert.Equal("anim_face", cracked2.Track);
        Assert.Equal("IMAGE_REANIM_WALLNUT_CRACKED2", cracked2.ImageSymbol);
        Assert.Equal("reanim/Wallnut_cracked2.png", cracked2.ImageFile);
        var cracked1 = stages.Stages[1];
        Assert.Equal("cracked1", cracked1.Id);
        Assert.Equal(2, cracked1.HealthBelowNumerator);
        Assert.Equal(3, cracked1.HealthBelowDenominator);
        Assert.Equal("anim_face", cracked1.Track);
        Assert.Equal("IMAGE_REANIM_WALLNUT_CRACKED1", cracked1.ImageSymbol);
        Assert.Equal("reanim/Wallnut_cracked1.png", cracked1.ImageFile);
        foreach (var stage in stages.Stages)
        {
            Assert.Equal("wallnut_eat_large", stage.Particle);
            Assert.Equal(40f, stage.ParticleOffsetX);
            Assert.Equal(10f, stage.ParticleOffsetY);
            Assert.Equal(4, stage.ParticleZOffset);
        }
        Assert.Equal(0.1f, stages.EatenAnimationRateFps);
        Assert.Equal(10f, stages.ResumeAnimationRateMin);
        Assert.Equal(15f, stages.ResumeAnimationRateMax);

        var chew = wallnut.ChewFeedback;
        Assert.NotNull(chew);
        Assert.Equal("chomp_soft", chew!.SoundCue);
        Assert.Equal("wallnut_eat_small", chew.Particle);
        Assert.Equal(37f, chew.EmitterOffsetX);
        Assert.Equal(40f, chew.EmitterOffsetY);
        Assert.Equal(44, chew.ParticleZIndex);
    }

    [Fact]
    public void Wallnut_StageFor_MatchesOriginalIntegerComparisons()
    {
        var stages = Plant(Catalog, "P_04").HealthStages!;
        Assert.Null(stages.StageFor(4000, 4000));
        Assert.Null(stages.StageFor(2666, 4000)); // 4000*2/3 = 2666; 2666 is NOT < 2666
        Assert.Equal("cracked1", stages.StageFor(2665, 4000)!.Id);
        Assert.Equal("cracked1", stages.StageFor(1334, 4000)!.Id);
        Assert.Equal("cracked1", stages.StageFor(1333, 4000)!.Id); // 4000/3 = 1333; 1333 is NOT < 1333
        Assert.Equal("cracked2", stages.StageFor(1332, 4000)!.Id);
        Assert.Equal("cracked2", stages.StageFor(1, 4000)!.Id);

        var live = new ActorInstance();
        live.Initialize(Plant(Catalog, "P_04"), 77, 80f, 277f, 2, 2, true);
        Assert.Null(stages.StageFor(live.Health, live.MaxHealth));
        live.ApplyDamage(1334); // 2666
        Assert.Equal(2666, live.Health);
        Assert.Null(stages.StageFor(live.Health, live.MaxHealth));
        live.ApplyDamage(4); // 2662 -> cracked1
        Assert.Equal("cracked1", stages.StageFor(live.Health, live.MaxHealth)!.Id);
        live.ApplyDamage(2662 - 1333); // exactly 1333 -> still cracked1
        Assert.Equal(1333, live.Health);
        Assert.Equal("cracked1", stages.StageFor(live.Health, live.MaxHealth)!.Id);
        live.ApplyDamage(4); // 1329 -> cracked2
        Assert.Equal("cracked2", stages.StageFor(live.Health, live.MaxHealth)!.Id);
    }

    // ---------------------------------------------------------------- CherryBomb component

    [Fact]
    public void CherryBomb_FuseCountdown100_ThenExplodesWithPixelGeometry_CuesAndRemoves()
    {
        var catalog = Catalog;
        var cherry = Plant(catalog, "P_03");
        var host = new TestHost(1234);
        const float x = 200f, y = 300f;
        var actor = ActorSimulation.Spawn(catalog, cherry, 500, x, y, 2, 2, true, host);

        Assert.Equal(100, actor.StateTimer);
        // PlantInitialize: FOLEY_REVERSE_EXPLOSION at spawn, nothing else.
        Assert.Equal(new[] { "reverse_explosion" }, host.Cues);
        Assert.Empty(host.ExplosionSpecs);
        Assert.False(actor.RemoveRequested);
        Assert.True(actor.IsAlive);

        for (var tick = 1; tick <= 99; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            Assert.Equal(100 - tick, actor.StateTimer);
        }
        Assert.Empty(host.ExplosionSpecs);
        Assert.Empty(host.Events.Where(e => e.Type == ActorEventType.Explosion));
        Assert.Equal(new[] { "reverse_explosion" }, host.Cues);
        Assert.True(actor.IsAlive);
        Assert.False(actor.RemoveRequested);

        host.Tick = 100;
        ActorSimulation.Step(actor, host);

        Assert.Single(host.ExplosionSpecs);
        var spec = host.ExplosionSpecs[0];
        Assert.Equal(actor.Handle, spec.ActorHandle);
        Assert.Equal(1800, spec.Damage);
        Assert.Equal(x + 40f, spec.CenterX); // mX + mWidth/2
        Assert.Equal(y + 40f, spec.CenterY); // mY + mHeight/2
        Assert.Equal(115f, spec.RadiusPixels);
        Assert.Equal(1, spec.RowSpan);
        Assert.Equal(2, spec.Row);
        // DoSpecial order: CHERRYBOMB then JUICY; Powie reported after damage; Die same tick.
        Assert.Equal(new[] { "reverse_explosion", "cherrybomb", "juicy" }, host.Cues);
        var explosion = host.Events.Single(e => e.Type == ActorEventType.Explosion);
        Assert.Equal(actor.Handle, explosion.ActorHandle);
        Assert.Equal(1800, explosion.A);
        Assert.Equal(115, explosion.B);
        Assert.Equal(1, explosion.C);
        Assert.Equal(x + 40f, explosion.X);
        Assert.Equal(y + 40f, explosion.Y);
        Assert.Equal(0, actor.StateTimer);
        Assert.True(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.False(actor.IsAlive);

        // No second detonation on later steps.
        for (var tick = 101; tick <= 130; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
        }
        Assert.Single(host.ExplosionSpecs);
        Assert.Equal(3, host.Cues.Count);
    }

    [Fact]
    public void CherryBomb_PreviewOrAiDisabled_IsSilentAndNeverExplodes()
    {
        var catalog = Catalog;
        var cherry = Plant(catalog, "P_03");
        var host = new TestHost(77);
        var preview = ActorSimulation.Spawn(catalog, cherry, 1, 200f, 300f, 2, 2, true, host, isPreview: true);
        var disabled = ActorSimulation.Spawn(catalog, cherry, 2, 200f, 300f, 2, 2, false, host);
        Assert.Empty(host.Cues);
        for (var tick = 1; tick <= 130; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(preview, host);
            ActorSimulation.Step(disabled, host);
        }
        Assert.Empty(host.ExplosionSpecs);
        Assert.True(preview.IsAlive);
        Assert.True(disabled.IsAlive);
    }

    [Fact]
    public void ExplosionGeometry_IsInclusiveCircleAgainstZombieBodyRect()
    {
        // centre (240,340), radius 115; zombie actor Y = rowTop-40 -> rect top = actorY+40.
        const float cx = 240f, cy = 340f, r = 115f, zy = cy - 40f;
        // Rect x = [zx+36, zx+78]: touches circle at zx+78 == cx-r (zx=47) / zx+36 == cx+r (zx=319).
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 46f, zy));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 47f, zy));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 200f, zy));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 319f, zy));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 320f, zy));
        // Vertical: top = zy+40; a rect starting 115 below the centre still touches, 116 does not
        // (zombie x=200 puts the circle centre inside the body's x range, dx=0).
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 200f, cy + 115f - 40f));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 200f, cy + 116f - 40f));
        // Diagonal corner distance: rect left = cx+dx, top = cy+60 -> sqrt(dx^2+60^2) vs 115.
        // dx=98 -> 114.93 (hit); dx=99 -> 115.76 (miss).
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, cx + 98f - 36f, cy + 60f - 40f));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, cx + 99f - 36f, cy + 60f - 40f));
    }

    [Fact]
    public void FuseExplosion_LegacyHostOverload_StillReceivesApproximateColumnRequest()
    {
        var catalog = Catalog;
        var host = new LegacyOnlyHost(5);
        var actor = ActorSimulation.Spawn(catalog, Plant(catalog, "P_03"), 9, 200f, 300f, 2, 2, true, host);
        for (var tick = 1; tick <= 100; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
        }
        // IActorHost's default overload forwards to the legacy method for hosts that do not
        // implement the pixel overload: 115px rounds to legacy radiusColumns 0 (=> 80px).
        Assert.Single(host.LegacyExplosions);
        Assert.Equal(1800, host.LegacyExplosions[0].Damage);
        Assert.Equal(0, host.LegacyExplosions[0].RadiusColumns);
        Assert.Equal(1, host.LegacyExplosions[0].RadiusRows);
    }

    // ---------------------------------------------------------------- Wallnut chew feedback

    [Fact]
    public void ChewingWallnut_PlaysChompSoftAndEmitsMouthParticleEvents()
    {
        var catalog = Catalog;
        var host = new TestHost(31);
        var walnut = ActorSimulation.Spawn(catalog, Plant(catalog, "P_04"), 100, 80f, 277f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.Zombies[0], 200, 140f, 240f, 2, 0, true, host);
        host.PlantInstance = walnut;
        host.ZombieInstance = zombie;
        host.Instances[walnut.Handle] = walnut;

        for (var tick = 1; tick <= 160; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(zombie, host);
            ActorSimulation.Step(walnut, host);
        }

        var chewEffects = host.Events.Where(e => e.Type == ActorEventType.ChewEffect).ToList();
        var chewParticles = host.Events.Where(e => e.Type == ActorEventType.ChewParticle).ToList();
        Assert.True(chewEffects.Count >= 2, $"expected at least two chew beats, got {chewEffects.Count}");
        Assert.Equal(chewEffects.Count, chewParticles.Count);
        Assert.Equal(chewEffects.Count, host.Cues.Count(c => c == "chomp_soft"));
        Assert.DoesNotContain("chomp", host.Cues); // plain FOLEY_CHOMP must not fire for Wall-nut
        foreach (var particle in chewParticles)
        {
            Assert.Equal(walnut.Handle, particle.ActorHandle);
            Assert.Equal(zombie.Handle, particle.TargetHandle);
            Assert.Equal(zombie.X + 37f, particle.X, 3);
            Assert.Equal(zombie.Y + 40f, particle.Y, 3);
        }
        Assert.True(walnut.Health < 4000, "host must route the chew damage to the Wall-nut");
        Assert.True(walnut.RecentlyEatenCountdown > 0);
    }

    [Fact]
    public void ChewingOrdinaryPlant_KeepsDefaultChompCueAndNoChewParticle()
    {
        var catalog = Catalog;
        var host = new TestHost(33);
        var plantDef = Plant(catalog, "P_02");
        var plant = ActorSimulation.Spawn(catalog, plantDef, 101, 80f, 277f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.Zombies[0], 201, 140f, 240f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.ZombieInstance = zombie;
        host.Instances[plant.Handle] = plant;

        for (var tick = 1; tick <= 90; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(zombie, host);
            ActorSimulation.Step(plant, host);
        }
        var chewEffects = host.Events.Count(e => e.Type == ActorEventType.ChewEffect);
        Assert.True(chewEffects > 0);
        Assert.Equal(chewEffects, host.Cues.Count(c => c == "chomp"));
        Assert.DoesNotContain("chomp_soft", host.Cues);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ChewParticle);
    }

    // ---------------------------------------------------------------- particle catalog + simulation

    [Fact]
    public void ParticleCatalog_HasOriginalSystemsAndTextureSheets()
    {
        var catalog = ParticleCatalog.Default;
        Assert.True(catalog.Systems.TryGetValue("powie", out var powie));
        Assert.Equal(3, powie.Emitters.Count);
        Assert.Equal("Powie", powie.SourceName);
        Assert.Equal(4, powie.EffectId);
        Assert.Equal(new[] { "PowieSmallClouds", "PowieBigClouds", "PowieWord" }, powie.Emitters.Select(e => e.Name));
        Assert.Equal(new[] { "IMAGE_EXPLOSIONCLOUD", "IMAGE_EXPLOSIONCLOUD", "IMAGE_EXPLOSIONPOWIE" }, powie.Emitters.Select(e => e.Image));
        Assert.Equal(200, powie.Emitters[0].SystemDuration.Evaluate(0f, .5f));
        Assert.Equal(50, powie.Emitters[2].SystemDuration.Evaluate(0f, .5f));
        Assert.Equal(100f, powie.Emitters[2].ParticleDuration.Evaluate(0f, .5f)); // empty track -> default 100

        Assert.True(catalog.Systems.TryGetValue("wallnut_eat_large", out var large));
        Assert.Equal(36, large.EffectId);
        Assert.Equal("WallnutEatLarge", large.SourceName);
        Assert.Single(large.Emitters);
        Assert.Equal("IMAGE_WALLNUTPARTICLESLARGE", large.Emitters[0].Image);
        Assert.Equal(5, large.Emitters[0].ImageFrames);
        Assert.Equal(1, large.Emitters[0].EmitterTypeId);
        Assert.Equal(6, (int)large.Emitters[0].SpawnMaxLaunched.Evaluate(0f, .5f));

        Assert.True(catalog.Systems.TryGetValue("wallnut_eat_small", out var small));
        Assert.Equal(37, small.EffectId);
        Assert.Equal("WallnutEatSmall", small.SourceName);
        Assert.Equal(0, small.Emitters[0].EmitterTypeId);
        Assert.Equal(3, (int)small.Emitters[0].SpawnMaxLaunched.Evaluate(0f, .5f));

        Assert.Equal("particles/ExplosionCloud.png", catalog.Images["IMAGE_EXPLOSIONCLOUD"].File);
        Assert.Equal(1, catalog.Images["IMAGE_EXPLOSIONCLOUD"].Columns);
        Assert.Equal("particles/ExplosionPowie.png", catalog.Images["IMAGE_EXPLOSIONPOWIE"].File);
        Assert.Equal(5, catalog.Images["IMAGE_WALLNUTPARTICLESLARGE"].Columns);
        Assert.Equal(1, catalog.Images["IMAGE_WALLNUTPARTICLESLARGE"].Rows);
        Assert.Equal(5, catalog.Images["IMAGE_WALLNUTPARTICLESSMALL"].Columns);
    }

    [Fact]
    public void ParticleTrack_Evaluate_FollowsFloatTrackEvaluate()
    {
        var track = new ParticleTrackDefinition
        {
            Nodes = new List<EmitterTrackNode>
            {
                new() { T = 0.4f, Lo = 0.15f, Hi = 0.15f },
                new() { T = 1f, Lo = 1f, Hi = 1f },
            },
        };
        Assert.Equal(0.15f, track.Evaluate(0f, 0f), 5);
        Assert.Equal(0.15f, track.Evaluate(0.4f, 0f), 5);
        Assert.Equal(0.575f, track.Evaluate(0.7f, 0f), 5);
        Assert.Equal(1f, track.Evaluate(1f, 0f), 5);
        var range = new ParticleTrackDefinition { Nodes = new List<EmitterTrackNode> { new() { T = 0f, Lo = 0.5f, Hi = 1.5f } } };
        Assert.Equal(0.5f, range.Evaluate(0f, 0f), 5);
        Assert.Equal(1.5f, range.Evaluate(0f, 1f), 5);
        Assert.Equal(1f, range.Evaluate(0f, .5f), 5);
        var empty = new ParticleTrackDefinition { Default = 100f };
        Assert.False(empty.IsSet);
        Assert.Equal(100f, empty.Evaluate(0.3f, 0.77f));
        Assert.Equal(0f, empty.EvaluateFromLast(-1f, 0f));
        var zero = new ParticleTrackDefinition();
        Assert.True(zero.IsConstantZero());
    }

    [Fact]
    public void Powie_Simulation_SpawnsThreeEmitters_WordLives50Ticks_CloudsEndBy200()
    {
        var catalog = ParticleCatalog.Default;
        var state = new ParticleEffectState(catalog.Systems["powie"], 240f, 340f, 0xC0FFEEu);
        var items = new List<ParticleRenderItem>();
        state.FillRenderItems(items);

        // Constructor ran each emitter's first Update: all three emitters have spawned.
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONCLOUD");
        Assert.Equal(50, state.EmitterDuration(2));
        Assert.Equal(200, state.EmitterDuration(0));
        Assert.Equal(200, state.EmitterDuration(1));

        var word = items.Single(i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        Assert.Equal(240f, word.X, 3);
        Assert.Equal(340f, word.Y, 3);
        Assert.Equal(1f, word.ScaleX, 3);
        Assert.Equal(1f, word.Alpha, 3);
        Assert.Equal(0, word.Frame);

        // PowieWord lives 50 ticks: present through Update 49, gone at Update 50.
        for (var i = 0; i < 48; i++) state.Step(); // Updates=48
        state.FillRenderItems(items);
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        state.Step(); // Updates=49 -> emitter age 49, still alive
        state.FillRenderItems(items);
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        state.Step(); // Updates=50 -> word emitter dies and is cleared
        state.FillRenderItems(items);
        Assert.DoesNotContain(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        Assert.False(state.Finished);

        // Clouds spread out from the explosion centre and stop spawning at their caps.
        var clouds = items.Where(i => i.ImageSymbol == "IMAGE_EXPLOSIONCLOUD").ToList();
        Assert.NotEmpty(clouds);
        Assert.All(clouds, c =>
        {
            var dx = c.X - 240f;
            var dy = c.Y - 340f;
            Assert.True(dx * dx + dy * dy > 1.0f, "clouds must have travelled away from the centre");
        });

        // Run to the end: everything is cleared by 200 updates.
        for (var i = 0; i < 200; i++) state.Step();
        Assert.True(state.Finished);
        Assert.Equal(0, state.LiveParticleCount);
        Assert.Equal(14 + 14 + 1, state.TotalSpawned); // spawnMaxLaunched caps + one Powie word
    }

    [Fact]
    public void Powie_Simulation_IsDeterministicPerSeed_AndIndependentOfRenderRate()
    {
        var def = ParticleCatalog.Default.Systems["powie"];
        var a = new ParticleEffectState(def, 100f, 200f, 424242u);
        var b = new ParticleEffectState(def, 100f, 200f, 424242u);
        var c = new ParticleEffectState(def, 100f, 200f, 424243u);
        var ia = new List<ParticleRenderItem>();
        var ib = new List<ParticleRenderItem>();
        var ic = new List<ParticleRenderItem>();
        a.FillRenderItems(ia); b.FillRenderItems(ib); c.FillRenderItems(ic);
        Assert.Equal(ia.Count, ib.Count);
        Assert.Equal(ia.Count, ic.Count);
        for (var i = 0; i < 30; i++) { a.Step(); b.Step(); c.Step(); }
        a.FillRenderItems(ia); b.FillRenderItems(ib); c.FillRenderItems(ic);
        Assert.Equal(ia.Count, ib.Count);
        for (var i = 0; i < ia.Count; i++)
        {
            Assert.Equal(ia[i].X, ib[i].X, 4);
            Assert.Equal(ia[i].Y, ib[i].Y, 4);
            Assert.Equal(ia[i].Alpha, ib[i].Alpha, 4);
            Assert.Equal(ia[i].SpinRadians, ib[i].SpinRadians, 4);
        }
        Assert.True(ia.Zip(ic, (x, y) => Math.Abs(x.X - y.X) + Math.Abs(x.Y - y.Y)).Any(d => d > 0.01));
        // Alpha fades with particle/systemAlpha tracks (no permanent opaque clouds).
        Assert.Contains(ia, i => i.ImageSymbol == "IMAGE_EXPLOSIONCLOUD" && i.Alpha < 1f);
    }

    [Fact]
    public void WallnutEatLarge_Simulation_SpawnsUpToSixParticles_AndDies()
    {
        var state = new ParticleEffectState(ParticleCatalog.Default.Systems["wallnut_eat_large"], 160f, 290f, 0xBEEFu);
        var items = new List<ParticleRenderItem>();
        // Powie-style spawnRate 50/s: 0 particles at construction, first particles on later ticks.
        Assert.Equal(0, state.LiveParticleCount);
        for (var i = 0; i < 40; i++) state.Step();
        state.FillRenderItems(items);
        Assert.Equal(6, state.TotalSpawned);
        Assert.NotEmpty(items);
        Assert.True(items.Count <= 6);
        Assert.All(items, i => Assert.Equal("IMAGE_WALLNUTPARTICLESLARGE", i.ImageSymbol));
        Assert.All(items, i => Assert.InRange(i.Frame, 0, 4));
        Assert.Contains(items, i => i.ScaleX is >= 0.8999f and <= 1.1001f);
        // Particles start near (plant mX+40 + [-30..10], mY+10 + [-10..30]) and fly up-left/up-right.
        Assert.All(items, i =>
        {
            Assert.InRange(i.X, 160f - 30f - 80f, 160f + 10f + 80f);
            Assert.InRange(i.Y, 290f - 10f - 80f, 290f + 30f + 20f);
        });
        for (var i = 0; i < 200; i++) state.Step();
        Assert.True(state.Finished);
        Assert.Equal(0, state.LiveParticleCount);
        Assert.Equal(6, state.TotalSpawned);
    }

    [Fact]
    public void WallnutEatSmall_Simulation_SpawnsUpToThreeParticles_AtEmitterOffsets()
    {
        var state = new ParticleEffectState(ParticleCatalog.Default.Systems["wallnut_eat_small"], 177f, 280f, 0x5EEDu);
        var items = new List<ParticleRenderItem>();
        for (var i = 0; i < 20; i++) state.Step();
        state.FillRenderItems(items);
        Assert.Equal(3, state.TotalSpawned);
        Assert.NotEmpty(items);
        Assert.All(items, i => Assert.Equal("IMAGE_WALLNUTPARTICLESSMALL", i.ImageSymbol));
        Assert.All(items, i => Assert.InRange(i.Frame, 0, 4));
        Assert.All(items, i =>
        {
            // EMITTER_CIRCLE radius 0..10 around the mouth point.
            Assert.InRange(i.X, 177f - 10f - 60f, 177f + 10f + 60f);
            Assert.InRange(i.Y, 280f - 10f - 60f, 280f + 10f + 60f);
        });
        for (var i = 0; i < 200; i++) state.Step();
        Assert.True(state.Finished);
        Assert.Equal(0, state.LiveParticleCount);
        Assert.Equal(3, state.TotalSpawned);
    }

    // ---------------------------------------------------------------- test host

    private sealed class TestHost : IActorHost
    {
        public TestHost(uint seed) => Rng = new Mt19937(seed);

        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorInstance? PlantInstance { get; set; }
        public ActorInstance? ZombieInstance { get; set; }
        public Dictionary<long, ActorInstance> Instances { get; } = new();
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<ExplosionSpec> ExplosionSpecs { get; } = new();

        public float GetRowY(int row) => 240f; // rowTop(280) - 40: the zombie reanim origin

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (ZombieInstance is { IsAlive: true } zombie)
            {
                target = new ActorTarget(zombie.Handle, zombie.ActorId, zombie.X, zombie.Y, zombie.Row, zombie.Health, zombie.Definition);
                return true;
            }
            target = default;
            return false;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (PlantInstance is { IsAlive: true } plant && plant.Row == actor.Row &&
                plant.X <= actor.X + 20f && actor.X - plant.X <= 60f)
            {
                target = new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health, plant.Definition);
                return true;
            }
            target = default;
            return false;
        }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            if (Instances.TryGetValue(target.Handle, out var victim))
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }

        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) => ExplosionSpecs.Add(spec);
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    /// <summary>Host implementing only the legacy overload: must still receive the default-forwarded request.</summary>
    private sealed class LegacyOnlyHost : IActorHost
    {
        public LegacyOnlyHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<ExplosionRequest> LegacyExplosions { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 240f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) =>
            LegacyExplosions.Add(new ExplosionRequest(source.Handle, damage, radiusColumns, radiusRows, source.X, source.Y, source.Row));
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}