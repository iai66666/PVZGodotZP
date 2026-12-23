using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W4 4-1 actors (SEA_SHROOM / PLANTERN / JACK_IN_THE_BOX_ZOMBIE) original evidence tests.
/// All numeric expectations cite PvZ-Portable 1.0.0.1051 Plant.cpp / Zombie.cpp / Board.cpp and are
/// recorded in work/w4-research/cards/ACTORS_41.md.</summary>
public class W4ActorsR141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class W4Host : NullActorHost
    {
        public W4Host(uint seed) : base(seed) { }

        public override bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
            DamageRangeFlags rangeFlags, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            for (var i = 0; i < Zombies.Count; i++)
            {
                var other = Zombies[i];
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

    private static ActorInstance SpawnPlant(W4Host host, string id, float x, float y, int row, int col, long handle = 1)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, y, row, col, true, host);
        host.Plants.Add(actor);
        return actor;
    }

    private static ActorInstance SpawnZombie(W4Host host, string id, float x, int row, long handle, bool addToBoard = true)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, 0, row, 0, true, host);
        if (addToBoard) host.Zombies.Add(actor);
        return actor;
    }

    private static void Step(W4Host host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void Data_SeaShroom_IsImplementedWithSourceShooterPlacementAndNoShadow()
    {
        var sea = Catalog.Get("P_25");
        Assert.Equal(ActorImplementationStatus.Implemented, sea.Status);
        Assert.Equal("SEA_SHROOM", sea.LegacyId);
        Assert.Equal(300, sea.Health);
        Assert.Equal(20, sea.Damage);
        Assert.Equal(150, sea.AttackInterval);
        Assert.Equal("PUFF", sea.Projectile);
        Assert.Equal(28f, sea.PlantDrawHeightOffset);
        Assert.True(sea.Nocturnal);
        Assert.NotNull(sea.PlantSleep);
        Assert.True(sea.PlantSleep!.HasSleepTrack);
        // Plant.cpp 3812-3816: SEA_SHROOM is in the no-shadow early return.
        Assert.Null(sea.Shadow);
        Assert.True(sea.Placement?.RequiresWater == true);
        Assert.Equal("ADVICE_SEASHROOM_ON_WATER", sea.Placement?.NotInWaterAdviceKey);
        Assert.False(sea.Placement?.IsAquaticBase == true);
        Assert.Equal(new[] { "health", "shooter" }, sea.Components.Select(c => c.Type).ToArray());
        var shooter = sea.FindComponent("shooter")!;
        Assert.Equal(1, shooter.GetInt("burstCount", 0));
        Assert.Equal(150, shooter.GetInt("launchRate", 0));
        Assert.Equal(15, shooter.GetInt("launchResetJitter", 0));
        Assert.Equal(60f, shooter.GetFloat("attackOffsetX", 0));
        Assert.Equal(230f, shooter.GetFloat("attackWidth", 0));
        Assert.Equal(9, shooter.GetInt("damageRangeFlags", 0));
        Assert.Null(sea.Muzzle);
        var shoot = sea.Shoot!;
        Assert.Equal("body", shoot.Layer);
        Assert.Equal("anim_shooting", shoot.Animation);
        Assert.Equal(29, shoot.StartFrame);
        Assert.Equal(42, shoot.EndFrame);
        Assert.Equal(14, shoot.FrameCount);
        Assert.Equal(35f, shoot.Rate);
        Assert.Equal(29, shoot.Counter);
        Assert.Equal(28, shoot.FireTick);
        Assert.Equal(45f, shoot.OriginX);
        Assert.Equal(63f, shoot.OriginY);
        Assert.Equal(string.Empty, shoot.FireParticle); // no extra muzzle particle for SeaShroom
        // SeaShroom.json: anim_blink 0..3 = 4 frames on anim_face; live anim_waterline visible.
        var blink = sea.Blink!;
        Assert.Equal(4, Assert.Single(blink.Clips).Frames);
        Assert.Equal("anim_face", blink.AttachTrack);
        Assert.Equal(15f, blink.RateFps);
        Assert.Empty(sea.Reanim!.HiddenTracks); // ReanimationLawn.cpp 102 hides only in ReanimatorCache
        Assert.Equal("SeaShroom", sea.Reanim.Body);
        Assert.NotNull(sea.PlantInitializeJitter);
        Assert.Equal(10, sea.PlantInitializeJitter!.XRandomRange);
        Assert.Equal(-5f, sea.PlantInitializeJitter.XOffset);
        Assert.Equal(6, sea.PlantInitializeJitter.YRandomRange);
        Assert.Equal(-3f, sea.PlantInitializeJitter.YOffset);
        var projectile = Catalog.GetProjectile("PUFF");
        Assert.Equal(20, projectile.Damage);
        Assert.Equal(3.33f, projectile.Speed, 3);
        Assert.Equal(75, projectile.MaxAgeTicks);
        Assert.Equal(new[] { "shoot", "puff" }, projectile.FireCues.ToArray()); // Plant.cpp 4543,4550
    }

    [Fact]
    public void Data_Plantern_SourceFields_StateCountdownShadowAudioAndBlink()
    {
        var plantern = Catalog.Get("P_26");
        Assert.Equal(ActorImplementationStatus.Implemented, plantern.Status);
        Assert.Equal(300, plantern.Health);
        Assert.Equal(0, plantern.Damage);
        Assert.Equal("NONE", plantern.Projectile);
        Assert.False(plantern.Nocturnal);
        Assert.Null(plantern.PlantSleep);
        Assert.Null(plantern.Shoot);
        Assert.False(plantern.HasComponent("shooter"));
        Assert.Equal(new[] { "health", "plantern" }, plantern.Components.Select(c => c.Type).ToArray());
        Assert.DoesNotContain(plantern.Components, c => c.Type == "shooter");
        Assert.Equal("Plantern", plantern.Reanim!.Body);
        Assert.Equal("anim_idle", plantern.Reanim.BodyIdle);
        Assert.Empty(plantern.Reanim.HiddenTracks);
        Assert.NotNull(plantern.BodyRate);
        Assert.Equal(10f, plantern.BodyRate!.InitialMinFps);
        Assert.Equal(15f, plantern.BodyRate.InitialMaxFps);
        var blink = plantern.Blink!;
        Assert.Equal(15f, blink.RateFps);
        Assert.Equal(400, blink.InitialDelayMinTicks);
        Assert.Equal(400, blink.InitialDelayJitterTicks);
        Assert.Equal(0, blink.ClipRoll);
        Assert.Equal("anim_face", blink.AttachTrack);
        Assert.Equal("anim_eye", blink.HideTrackPrefix);
        var clip = Assert.Single(blink.Clips);
        Assert.Equal("anim_blink", clip.Animation);
        Assert.Equal(5, clip.Frames); // Plantern.json anim_blink 0..4
        Assert.NotNull(plantern.Shadow);
        Assert.Equal(-3f, plantern.Shadow!.OffsetX);
        Assert.Equal(57f, plantern.Shadow.OffsetY); // Plant.cpp 3906-3909 override
        Assert.Equal(1f, plantern.Shadow.ScaleX);
        Assert.Equal(1f, plantern.Shadow.ScaleY);
        Assert.Equal(0, plantern.Shadow.ZIndex);
        Assert.Equal("actor", plantern.Shadow.Layer);
        Assert.Equal(0f, plantern.PlantDrawHeightOffset);
        var component = plantern.FindComponent("plantern")!;
        Assert.Equal(50, component.GetInt("initialCountdown", 0));
        Assert.Equal("lantern_shine", component.GetString("particle", ""));
        Assert.Equal(40f, component.GetFloat("particleOffsetX", 0));
        Assert.Equal(40f, component.GetFloat("particleOffsetY", 0));
        Assert.Equal(500001, component.GetInt("particleZIndex", 0));
        Assert.Equal("plantern", component.GetString("soundCue", ""));
        var plantData = Data.GetPlant("PLANTERN");
        Assert.Equal(25, plantData.Cost);
        Assert.Equal(3000, plantData.RechargeTicks);
        Assert.Equal(25, plantData.SeedIndex);
        Assert.True(ParticleCatalog.TryGet("lantern_shine", out var shine));
        Assert.Equal(46, shine.EffectId);
        Assert.Equal(2, shine.EmitterCount);
        Assert.True(ParticleCatalog.TryGet("ice_trap", out _));
    }

    [Fact]
    public void Data_JackInTheBox_SourceFields_NotLegacyPlaceholderSpeed()
    {
        var jack = Catalog.Get("Z_16");
        Assert.Equal(ActorImplementationStatus.Implemented, jack.Status);
        Assert.Equal(500, jack.Health);
        Assert.Equal(0.66f, jack.SpeedMin);
        Assert.Equal(0.68f, jack.SpeedMax);
        Assert.Equal(0.67f, jack.Speed, 3);
        Assert.Equal(4, jack.Damage);
        Assert.Equal(4, jack.AttackInterval);
        Assert.NotNull(jack.Melee);
        Assert.Equal(120f, jack.Melee!.Width);
        Assert.Equal(36f, jack.Melee.BodyLeft);
        Assert.Equal(42f, jack.Melee.BodyWidth);
        Assert.Equal(20f, jack.Melee.AttackLeft);
        Assert.Equal(50f, jack.Melee.AttackWidth);
        Assert.Equal(15, jack.LegacyIndex);
        Assert.False(jack.PoolCapable);
        Assert.False(jack.CanGoInPool);
        var walker = jack.FindComponent("walker")!;
        Assert.Equal(0.66f, walker.GetFloat("speedMin", 0));
        Assert.Equal(0.68f, walker.GetFloat("speedMax", 0));
        Assert.Equal(4, walker.GetInt("eatDamage", 0));
        Assert.Equal(4, walker.GetInt("eatIntervalTicks", 0));
        Assert.Equal(2.0f, walker.GetFloat("chilledEatIntervalFactor", 0));
        Assert.Equal(0.5f, walker.GetFloat("chilledEatAnimationRateFactor", 0));
        Assert.Equal("Zombie_jackbox", jack.Reanim!.Body);
        Assert.Equal(15, jack.Reanim.EatFrameCount);
        var walk = jack.Walk!;
        Assert.Equal("anim_walk", walk.Animation);
        Assert.Equal("", walk.AlternativeAnimation);
        Assert.Equal(30, walk.StartFrame);
        Assert.Equal(48, walk.EndFrame);
        Assert.Equal(19, walk.FrameCount);
        Assert.Equal(19, walk.GroundX.Count);
        Assert.Equal(-49.8f, walk.GroundX[0], 3);
        Assert.Equal(-28.9f, walk.GroundX[^1], 3);
        Assert.Equal(20.9f, walk.Distance, 3);
        Assert.Equal(1f, walk.Scale);
        Assert.Equal(1f, walk.PixelsPerUnit);
        Assert.NotNull(jack.Idle);
        Assert.Equal("anim_idle", jack.Idle!.Animation);
        Assert.Equal("", jack.Idle.VariantAnimation);
        Assert.Equal(12f, jack.Idle.AnimationRateMin);
        Assert.Equal(18f, jack.Idle.AnimationRateMax);
        Assert.Equal(0.99f, jack.Idle.StartTimeMax);
        Assert.Empty(jack.Reanim.HiddenTracks); // no SetupReanimLayers default tracks exist on jackbox
        // Shadow: generic zombie ground shadow 8 / 100; backwards offset -4.
        Assert.NotNull(jack.Shadow);
        Assert.Equal("ground", jack.Shadow!.Layer);
        Assert.Equal(8f, jack.Shadow.OffsetX);
        Assert.Equal(100f, jack.Shadow.OffsetY);
        Assert.Equal(-4f, jack.Shadow.BackwardsOffsetX);
        Assert.Equal("plantshadow.png", jack.Shadow.Texture);
        Assert.Equal("plantshadow2.png", jack.Shadow.NightTexture);
        var ds = jack.DamageStates!;
        Assert.Equal("Zombie_jackbox_outerarm_lower", ds.ArmTrack);
        Assert.Empty(ds.ArmHideTracks);
        Assert.Equal("Zombie_jackbox_outerarm_lower", ds.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_JACKBOX_OUTERARM_LOWER2", ds.ArmUpperImage);
        Assert.Equal("particles/ZombieJackboxArm.png", ds.ArmParticle!.Image);
        Assert.Equal("anim_head1", ds.HeadTrack);
        Assert.NotEmpty(ds.HeadHidePrefixes);
        Assert.Equal(23, jack.Death!.AnimationFrames);
        Assert.Equal("", jack.Death.AlternativeAnimation);
        Assert.Equal(24f, jack.Death.RateMin);
        Assert.Equal(30f, jack.Death.RateMax);
        Assert.Equal(0.64f, jack.Death.FallingSoundTime);
        Assert.Equal(100, jack.Death.HoldTicks);
        Assert.NotNull(jack.MowerSquash);
        Assert.Equal("particles/ZombieJackboxArm.png", jack.MowerSquash!.ArmParticle!.Image);
        var jd = jack.JackInTheBox!;
        Assert.Equal(450, jd.DistanceMin);
        Assert.Equal(300, jd.DistanceRandomRange);
        Assert.Equal(20, jd.EarlyExplosionDivisor);
        Assert.Equal(3, jd.EarlyExplosionDistanceDivisor);
        Assert.Equal(2, jd.LimpSpeedFactor);
        Assert.Equal(110, jd.PopTicks);
        Assert.Equal(80, jd.SurpriseCounter);
        Assert.Equal("anim_pop", jd.PopAnimation);
        Assert.Equal(20, jd.PopBlendTicks);
        Assert.Equal(28f, jd.PopRateFps);
        Assert.Equal(6, jd.AnimTicksPerFrame);
        Assert.Equal(10, jd.ScaryPotterPhaseCounter);
        Assert.Equal(60f, jd.CenterOffsetX);
        Assert.Equal(60f, jd.CenterOffsetY);
        Assert.Equal(115f, jd.ZombieRadius);
        Assert.Equal(1, jd.RowSpan);
        Assert.Equal(90f, jd.PlantRadius);
        Assert.Equal(255, jd.NormalZombieFlags);
        Assert.Equal(127, jd.MindControlledZombieFlags);
        Assert.True(jd.Burn);
        Assert.Equal("jack_explode", jd.ExplosionParticle);
        Assert.Equal(400000, jd.ExplosionParticleZ);
        Assert.Equal(4, jd.ShakeX);
        Assert.Equal(-6, jd.ShakeY);
        Assert.Equal(12, jd.ShakeTicks);
        Assert.Equal(new[] { 0.53f, 0.53f }, jd.EatTimedEvents.ToArray());
        Assert.Equal(new[] { "Zombie_jackbox_box", "Zombie_jackbox_handle" }, jd.MagnetHideTrackPrefixes.ToArray());
        Assert.True(ParticleCatalog.TryGet("jack_explode", out var boom));
        Assert.Equal(5, boom.EffectId);
        Assert.Equal(4, boom.EmitterCount);
        Assert.Contains(boom.Emitters, e => e.Image == "IMAGE_SPROING");
        Assert.Contains(boom.Emitters, e => e.Image == "IMAGE_EXPLOSIONCLOUD");
        Assert.Contains(boom.Emitters, e => e.Image == "IMAGE_ZOMBOSS_PARTICLES");
    }

    [Fact]
    public void NewAudioCues_HaveOriginalFoleyRowsAndSamples()
    {
        Assert.True(FoleyCueTable.TryGet("jackinthebox", out var loop));
        Assert.Equal(14, loop.FoleyType);
        Assert.Equal(new[] { "jackinthebox.ogg" }, loop.Candidates);
        Assert.Equal(0f, loop.PitchRange);
        Assert.True(loop.Loop);
        Assert.True(loop.OneAtATime);
        Assert.True(FoleyCueTable.TryGet("jack_surprise", out var surprise));
        Assert.Equal(34, surprise.FoleyType);
        Assert.Equal(1f, surprise.PitchRange);
        Assert.Equal(new[] { "jack_surprise.ogg", "jack_surprise.ogg", "jack_surprise2.ogg" }, surprise.Candidates);
        Assert.True(FoleyCueTable.TryGet("explosion", out var explosion));
        Assert.Equal(23, explosion.FoleyType);
        Assert.True(FoleyCueTable.TryGet("puff", out var puff));
        Assert.Equal(29, puff.FoleyType);
        Assert.True(FoleyCueTable.TryGet("shoot", out var shoot));
        Assert.Equal(3, shoot.FoleyType);
        // SOUND_PLANTERN / SOUND_BOING are PlaySample non-Foley rows: not in the shared-RNG table.
        Assert.False(FoleyCueTable.TryGet("plantern", out _));
        Assert.False(FoleyCueTable.TryGet("boing", out _));
    }

    [Fact]
    public void SeaShroom_IsWaterOnlyAndDaySleepsNightsAwakes()
    {
        var seaDef = Catalog.Get("P_25");
        Assert.True(AquaticPlantingRules.CanOccupy(true, seaDef.Placement!.RequiresWater, false, false, false));
        Assert.False(AquaticPlantingRules.CanOccupy(false, seaDef.Placement.RequiresWater, false, false, false));
        var day = new W4Host(0x4101u);
        var a = SpawnPlant(day, "P_25", 200f, 277f, 2, 2);
        Assert.True(a.Sleeping);
        Assert.InRange(a.SleepAnimationRateFps, 6f, 8f); // REANIM_SLEEPING Z rate roll 6..8
        var night = new W4Host(0x4101u) { IsNight = true };
        var b = SpawnPlant(night, "P_25", 200f, 277f, 2, 2);
        Assert.False(b.Sleeping);
        Assert.False(b.Definition.AwakeChewImmune); // not an active-protected plant
        var planternDay = new W4Host(0x4102u);
        var p = SpawnPlant(planternDay, "P_26", 200f, 277f, 2, 2);
        Assert.False(p.Sleeping);
    }

    [Fact]
    public void SeaShroom_ShootsPuffAtOriginalOriginFireTickRangeAndCues()
    {
        var host = new W4Host(0x4103u) { IsNight = true };
        var sea = SpawnPlant(host, "P_25", 120f, 300f, 2, 1);
        var target = SpawnZombie(host, "Z_01", 120f + 80f, 2, 2);
        sea.AttackCooldown = 1;
        var before = host.Rng.Clone();
        host.Advance();
        ActorSimulation.Step(sea, host);
        Assert.True(sea.ShotActive);
        Assert.Equal(0, sea.ShotTick);
        Assert.Equal(150 - before.NextBelow(15), sea.AttackCooldown);
        Assert.Empty(host.Projectiles);
        for (var i = 1; i < 28; i++)
        {
            host.Advance();
            ActorSimulation.Step(sea, host);
            Assert.True(sea.ShotActive, $"tick {i}");
            Assert.Equal(i, sea.ShotTick);
            Assert.Empty(host.Projectiles);
        }
        host.Advance();
        ActorSimulation.Step(sea, host);
        Assert.False(sea.ShotActive);
        var shot = Assert.Single(host.Projectiles);
        Assert.Equal("PUFF", shot.ProjectileId);
        Assert.Equal(sea.X + 45f, shot.X, 3);
        Assert.Equal(sea.Y + 63f, shot.Y, 3);
        Assert.Equal(2, shot.Row);
        Assert.Equal(20, shot.Damage);
        var shotEvent = host.Events.Last(e => e.Type == ActorEventType.Shot);
        Assert.Equal(28, shotEvent.A);
        Assert.Equal(host.Cues.Count(c => c == "shoot"), 1);
        Assert.Equal(host.Cues.Count(c => c == "puff"), 1);
        Assert.True(host.Cues.IndexOf("shoot") < host.Cues.IndexOf("puff"));
        // Plant.cpp 804? no: the animation itself does not set a muzzle particle for SeaShroom.
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text.StartsWith("puff_shroom_muzzle"));
    }

    [Fact]
    public void SeaShroom_AttackSpanBoundary_Is230WideFromXPlus60_AndRespectsNoTarget()
    {
        var host = new W4Host(0x4104u) { IsNight = true };
        var sea = SpawnPlant(host, "P_25", 100f, 300f, 1, 1);
        // [X+60, X+290] against zombie body [zX+36, zX+78]; Qualifies uses overlap >= 0.
        var outside = SpawnZombie(host, "Z_01", 100f + 320f, 1, 20);
        sea.AttackCooldown = 1;
        host.Advance();
        ActorSimulation.Step(sea, host);
        Assert.False(sea.ShotActive);
        Assert.Empty(host.Projectiles);
        // Move the same target into the inclusive overlap boundary at x = X+254 (body 290..332).
        outside.X = 100f + 254f;
        while (sea.AttackCooldown > 1) { host.Advance(); ActorSimulation.Step(sea, host); }
        sea.AttackCooldown = 1;
        host.Advance();
        ActorSimulation.Step(sea, host);
        Assert.True(sea.ShotActive);
    }

    [Fact]
    public void Plantern_SpawnConsumesCountdown50LaunchRoll_ReportsLanternShineAndSample_NoAttack()
    {
        const uint seed = 0x4201u;
        var host = new W4Host(seed);
        var reference = new Mt19937(seed);
        var expectedRate = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedLaunch = reference.NextBelow(2501); // PlantInitialize mLaunchRate=2500
        var actor = SpawnPlant(host, "P_26", 200f, 300f, 2, 1);
        Assert.Equal(50, actor.StateTimer);
        Assert.Equal(expectedBlink, actor.PlantBlink!.Countdown);
        Assert.True(MathF.Abs(expectedRate - actor.PlantInitializeRateFps) < 0.001f);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        var particle = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle);
        Assert.Equal("lantern_shine", particle.Text);
        Assert.Equal(240f, particle.X, 3);
        Assert.Equal(340f, particle.Y, 3);
        Assert.Equal(500001, particle.A); // ZOrder.Fog(500000)+1
        Assert.Equal(new[] { "plantern" }, host.Cues.ToArray());
        _ = expectedLaunch;
        host.Advance();
        ActorSimulation.Step(actor, host);
        Assert.Equal(49, actor.StateTimer);
        for (var i = 0; i < 60; i++) { host.Advance(); ActorSimulation.Step(actor, host); }
        Assert.Equal(0, actor.StateTimer);
        Assert.Empty(host.Projectiles);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Shot);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Damaged);
    }

    [Fact]
    public void Plantern_Preview_ConsumesNoSharesRngAndReportsNoParticleOrSound()
    {
        const uint seed = 0x4202u;
        var host = new W4Host(seed);
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get("P_26"), 1, 200f, 300f, 2, 1, false, host, isPreview: true);
        Assert.Equal(0, actor.StateTimer);
        Assert.Equal(new Mt19937(seed).StateHash(), host.Rng.StateHash());
        Assert.All(host.Events, e => Assert.Equal(ActorEventType.Spawned, e.Type));
        Assert.Empty(host.Cues);
        Assert.Empty(host.Projectiles);
    }

    [Fact]
    public void Jack_InitialPhaseCounter_TruncatesBeforeMultiplying()
    {
        var spec = Catalog.Get("Z_16").JackInTheBox!;
        Assert.Equal(1342, JackInTheBoxComponent.InitialPhaseCounter(450, 0.67f, spec));
        Assert.Equal(1343, (int)(450f / 0.67f * 2f)); // wrong association differs by one!
        Assert.Equal(2, JackInTheBoxComponent.InitialPhaseCounter(1, 0.67f, spec));
        Assert.Equal(1332, JackInTheBoxComponent.InitialPhaseCounter(450, 0.675f, spec));
        Assert.Equal(0, JackInTheBoxComponent.InitialPhaseCounter(450, 0f, spec));
    }

    private static (bool Variant, float X, int Groan, float Speed, string WalkAnim, bool Early, int ExpectedCounter)
        ReferenceJack(Mt19937 rng, uint seed)
    {
        // Board::AddZombieInRow variant Rand(5), generic Initialize X Rand(40), Groan Rand(101),
        // two PickRandomSpeed rolls (.66..68), StartWalkAnim Rand(2), then Jack switch rolls.
        var variant = rng.NextBelow(5) == 0;
        var x = 780f + rng.NextBelow(40);
        var groan = ZombieAudioRules.RollInitialCounter(rng);
        var first = 0.66f + (float)rng.NextFloatRange(0.02f);
        _ = first;
        var speed = 0.66f + (float)rng.NextFloatRange(0.02f);
        _ = rng.NextBelow(2);
        var distance = 450 + rng.NextBelow(300);
        var early = rng.NextBelow(20) == 0;
        if (early) distance /= 3;
        return (variant, x, groan, speed, "anim_walk", early, (int)(distance / speed) * 2);
    }

    [Fact]
    public void Jack_Spawn_ConsumesExactReferenceRngAndInitializesFields()
    {
        var def = Catalog.Get("Z_16");
        for (uint seed = 0x4300u; seed < 0x4340u; seed++)
        {
            var host = new W4Host(seed);
            var rng = new Mt19937(seed);
            var refs = ReferenceJack(rng, seed);
            var jack = ActorSimulation.Spawn(Catalog, def, seed, 0f, 0f, 2, 0, true, host,
                rollInitializeSpawnX: true);
            Assert.Equal(refs.Variant, jack.Variant);
            Assert.Equal(refs.X, jack.X, 3);
            Assert.Equal(refs.Groan, jack.GroanCounter);
            Assert.Equal(refs.Speed, jack.Speed, 6);
            Assert.Equal(refs.WalkAnim, jack.WalkAnimation);
            Assert.Equal(refs.ExpectedCounter, jack.StateTimer);
            Assert.Equal(0, jack.State);
            Assert.Equal(6, jack.AnimTicksPerFrame);
            Assert.False(jack.DamageImmune);
            Assert.False(jack.WalkBlocked);
            Assert.Equal(refs.X, jack.X, 3);
            Assert.Equal(rng.StateHash(), host.Rng.StateHash());
            Assert.Equal(new[] { "jackinthebox" }, host.Cues.ToArray());
            Assert.Equal(500, jack.MaxHealth);
            Assert.Equal(500, jack.Health);
        }
        // both early and normal timers occur over 64 seeds (probability 1/20)
        var timers = new List<int>();
        for (uint seed = 0x4300u; seed < 0x4300u + 64; seed++)
        {
            var host = new W4Host(seed);
            var rng = new Mt19937(seed);
            timers.Add(ReferenceJack(rng, seed).ExpectedCounter);
        }
        Assert.Contains(timers, t => t < 500);
        Assert.Contains(timers, t => t > 1000);
    }

    [Fact]
    public void Jack_IsScaryPotterPhaseCounter10_AndPreviewStillConsumesSwitchRolls()
    {
        var def = Catalog.Get("Z_16");
        var host = new W4Host(0x4310u) { IsScaryPotterLevel = true };
        var jack = ActorSimulation.Spawn(Catalog, def, 1, 0f, 0f, 2, 0, true, host, rollInitializeSpawnX: true);
        Assert.Equal(10, jack.StateTimer);
        // Preview = same Zombie::Initialize RNG through the Jack switch (aDistance/Rand(20)),
        // but off-board LoadReanim takes the idle path: only one PickRandomSpeed, no Rand(2),
        // then ChooseIdle's Rand(4)+RandRangeFloat(12,18)+RandRangeFloat(0,0.99).
        var previewHost = new W4Host(0x4311u);
        var rng = new Mt19937(0x4311u);
        var variant = rng.NextBelow(5) == 0;
        var x = 780f + rng.NextBelow(40);
        var groan = ZombieAudioRules.RollInitialCounter(rng);
        var speed = 0.66f + (float)rng.NextFloatRange(0.02f);
        var distance = 450 + rng.NextBelow(300);
        if (rng.NextBelow(20) == 0) distance /= 3;
        _ = rng.NextBelow(4); // ChooseIdle variant roll
        var idleRate = 12f + (float)rng.NextFloatRange(6f);
        var idleStart = (float)rng.NextFloatRange(0.99f);
        var preview = ActorSimulation.Spawn(Catalog, def, 2, 0f, 0f, 2, 0, false, previewHost,
            isPreview: true, rollInitializeSpawnX: true);
        Assert.Equal((int)(distance / speed) * 2, preview.StateTimer);
        Assert.Equal(variant, preview.Variant);
        _ = x; // off-board preview keeps the explicit X = 0 (street slot in the real runtime); roll was consumed
        Assert.Equal(groan, preview.GroanCounter);
        Assert.Equal(speed, preview.Speed, 6);
        Assert.Equal(idleRate, preview.IdleRateFps, 4);
        Assert.Equal(idleStart, preview.IdleStartNormalized, 4);
        Assert.Equal("anim_idle", preview.IdleAnimation);
        Assert.Equal(rng.StateHash(), previewHost.Rng.StateHash());
        Assert.Empty(previewHost.Cues); // IsOnBoard() false: no StartZombieSound
        Assert.Empty(previewHost.Zombies); // host lists are test-owned; preview was not registered
        Assert.False(preview.WalkBlocked);
    }

    [Fact]
    public void Jack_RunningToPopping110ToExplosion_CuesParticleShakeDieNoLoot()
    {
        var host = new W4Host(0x4320u);
        var jack = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 1, 400f, 0f, 2, 0, true, host);
        host.Zombies.Add(jack);
        host.Cues.Clear();
        jack.StateTimer = 1;
        host.Advance();
        ActorSimulation.Step(jack, host);
        Assert.Equal(JackInTheBoxComponent.StatePopping, jack.State);
        Assert.Equal(110, jack.StateTimer);
        Assert.True(jack.DamageImmune);
        Assert.True(jack.WalkBlocked);
        Assert.Contains("boing", host.Cues);
        Assert.Contains("jackinthebox", host.StopCues);
        Assert.Equal(-1, host.Cues.IndexOf("jack_surprise"));
        for (var i = 1; i <= 29; i++) { host.Advance(); ActorSimulation.Step(jack, host); }
        Assert.Equal(81, jack.StateTimer);
        Assert.DoesNotContain("jack_surprise", host.Cues);
        host.Advance();
        ActorSimulation.Step(jack, host);
        Assert.Equal(80, jack.StateTimer);
        Assert.Single(host.Cues, c => c == "jack_surprise");
        for (var i = 80; i > 0; i--)
        {
            host.Advance();
            ActorSimulation.Step(jack, host);
            if (i > 1) Assert.True(jack.IsAlive, $"still alive at parser counter {i}");
        }
        Assert.False(jack.IsAlive);
        Assert.True(jack.RemoveRequested);
        Assert.True(jack.ImmediateBodyRemoval);
        Assert.Contains("explosion", host.Cues);
        var pe = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle);
        Assert.Equal("jack_explode", pe.Text);
        Assert.Equal(460f, pe.X, 3);
        Assert.Equal((float)jack.Y + 60f, pe.Y, 3);
        Assert.Equal(400000, pe.A);
        Assert.Contains(host.ScreenShakeRequests, s => s == (4, -6, 12));
        Assert.DoesNotContain(host.LootRequests, r => r.Handle == jack.Handle);
    }

    [Fact]
    public void Jack_Popping_BlocksNormalDamageAndSnowPeaChill_ButAllowsIceChillAndApplyBurn()
    {
        var host = new W4Host(0x4330u);
        var jack = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 1, 400f, 0f, 2, 0, true, host);
        host.Zombies.Add(jack);
        jack.StateTimer = 1;
        host.Advance();
        ActorSimulation.Step(jack, host);
        Assert.Equal(1, jack.State);
        host.Events.Clear();
        var before = jack.Health;
        Assert.False(ActorSimulation.ApplyDamage(jack, 100, DamageKind.Normal, host));
        Assert.Equal(before, jack.Health);
        Assert.False(ActorSimulation.ApplyChill(jack, 1000, 0.4f)); // snow pea's pre-damage chill payload
        Assert.Equal(0, jack.ChilledTicks);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Damaged);
        Assert.False(IceTrapRules.CanBeFrozen(jack));
        // Ice-shroom's direct ApplyChill (HitIceTrap 8400-8401) happens before CanBeFrozen: chilled but not frozen.
        Assert.True(jack.ApplyChill(2000, 0.4f));
        Assert.Equal(2000, jack.ChilledTicks);
        Assert.False(IceTrapRules.CanBeFrozen(jack));
        Assert.Equal(0, jack.IceTrapTicks);
        // ApplyBurn has no popping phase check: a second source can still char it.
        Assert.True(ActorSimulation.ApplyBurn(jack, host));
        Assert.True(jack.AshDeathStarted);
        Assert.False(jack.IsAlive);
    }

    [Fact]
    public void Jack_Explosion_RadiusFlags_PlantsOnlyForNormalJack_MindControlledKillsOrdinaryZombiesOnly()
    {
        // Normal Jack: flags 255 has ONLY_MINDCONTROLLED bit -> hits charmed zombie; kills plants; not ordinary zombies.
        var host = new W4Host(0x4340u);
        var jack = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 1, 400f, 0f, 2, 0, true, host);
        host.Zombies.Add(jack);
        var normal = SpawnZombie(host, "Z_01", 420f, 2, 2);
        var charmed = SpawnZombie(host, "Z_01", 430f, 2, 3);
        ActorSimulation.StartMindControlled(charmed, host);
        var far = SpawnZombie(host, "Z_01", 650f, 2, 4);
        var farRow = SpawnZombie(host, "Z_01", 420f, 4, 5);
        var plantIn = SpawnPlant(host, "P_26", 430f, 300f, 2, 5, 6);
        var plantOut = SpawnPlant(host, "P_26", 600f, 300f, 2, 7, 7);
        var plantOnEdge = SpawnPlant(host, "P_26", 400f - 70f, 300f, 2, 3, 8); // rect [340,400], centre x=460? -> dx=60>90? see below
        host.Events.Clear();
        jack.StateTimer = 1;
        host.Advance();
        ActorSimulation.Step(jack, host);
        for (var i = 0; i < 110; i++) { host.Advance(); ActorSimulation.Step(jack, host); }
        Assert.False(jack.IsAlive);
        Assert.True(charmed.AshDeathStarted); // charred by the 255 burn because ONLY_MINDCONTROLLED matches
        Assert.True(normal.IsAlive); // flags 255 does NOT hit normal zombies (bit7 = ONLY_MINDCONTROLLED)
        Assert.True(far.IsAlive);
        Assert.True(farRow.IsAlive);
        Assert.False(plantIn.IsAlive); // plant within 90 of centre (460, y+60)
        Assert.True(plantOut.IsAlive);
        // Mind-controlled Jack: flags 127 hits ordinary zombies only, and never plants.
        var host2 = new W4Host(0x4341u);
        var jack2 = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 10, 400f, 0f, 2, 0, true, host2);
        host2.Zombies.Add(jack2);
        ActorSimulation.StartMindControlled(jack2, host2);
        var n2 = SpawnZombie(host2, "Z_01", 420f, 2, 12);
        var c2 = SpawnZombie(host2, "Z_01", 430f, 2, 13);
        ActorSimulation.StartMindControlled(c2, host2);
        var p2 = SpawnPlant(host2, "P_26", 430f, 300f, 2, 5, 14);
        jack2.StateTimer = 1;
        host2.Advance();
        ActorSimulation.Step(jack2, host2);
        for (var i = 0; i < 110; i++) { host2.Advance(); ActorSimulation.Step(jack2, host2); }
        Assert.True(n2.AshDeathStarted);
        Assert.True(c2.IsAlive);
        Assert.True(p2.IsAlive);
        _ = plantOnEdge;
    }

    [Fact]
    public void Jack_FrozenStopsCounterAndLoop_ThawResumesAndRestartsSong_HeadlessNeverPops()
    {
        var host = new W4Host(0x4350u);
        var jack = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 1, 400f, 0f, 2, 0, true, host);
        host.Zombies.Add(jack);
        host.Cues.Clear();
        jack.StateTimer = 5;
        jack.IceTrapTicks = 2;
        host.Advance();
        ActorSimulation.Step(jack, host);
        Assert.Equal(1, jack.IceTrapTicks);
        Assert.Equal(5, jack.StateTimer); // IsImmobilizied -> no decrement
        Assert.Contains("jackinthebox", host.StopCues);
        host.Advance();
        ActorSimulation.Step(jack, host); // thaw tick: Step decrements IceTrapTicks to 0 first
        Assert.Equal(0, jack.IceTrapTicks);
        Assert.Equal(4, jack.StateTimer);
        Assert.Single(host.Cues, c => c == "jackinthebox"); // thaw restarts StartZombieSound
        // Head loss before opening prevents popping (Zombie.cpp 2040 mHasHead gate).
        var host2 = new W4Host(0x4351u);
        var jack2 = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 2, 400f, 0f, 2, 0, true, host2);
        host2.Zombies.Add(jack2);
        ActorSimulation.ApplyDamage(jack2, 400, DamageKind.Normal, host2);
        Assert.True(jack2.HeadDropped);
        Assert.True(jack2.IsAlive);
        var oldCue = host2.Cues.Count(c => c == "jackinthebox");
        jack2.StateTimer = 1;
        host2.Advance();
        ActorSimulation.Step(jack2, host2);
        Assert.Equal(0, jack2.State);
        Assert.Equal(0, jack2.StateTimer);
        Assert.False(jack2.DamageImmune);
        Assert.Contains("jackinthebox", host2.StopCues);
        Assert.True(host2.Cues.Count(c => c == "jackinthebox") <= oldCue);
    }

    [Fact]
    public void Jack_MagnetDisarm_OnlyRunning_HidesBoxRerollsSpeedAndStopsSong_NoExplosion()
    {
        var host = new W4Host(0x4360u);
        var jack = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 1, 400f, 0f, 2, 0, true, host);
        host.Zombies.Add(jack);
        var comp = jack.GetComponent<JackInTheBoxComponent>()!;
        var beforeHash = host.Rng.StateHash();
        Assert.True(comp.TryDisarmForMagnet(jack, host));
        Assert.Equal(JackInTheBoxComponent.StateDisarmed, jack.State);
        Assert.False(jack.DamageImmune);
        Assert.False(jack.WalkBlocked);
        Assert.NotEqual(beforeHash, host.Rng.StateHash());
        Assert.Contains("jackinthebox", host.StopCues);
        Assert.InRange(jack.Speed, 0.66f, 0.68f);
        Assert.False(comp.TryDisarmForMagnet(jack, host));
        Assert.False(comp.SongPlaying);
        // Disarmed NEVER pops or explodes even at counter 0.
        jack.StateTimer = 0;
        var cuesBefore = host.Cues.Count(c => c == "explosion");
        for (var i = 0; i < 120; i++) { host.Advance(); ActorSimulation.Step(jack, host); }
        Assert.Equal(JackInTheBoxComponent.StateDisarmed, jack.State);
        Assert.True(jack.IsAlive);
        Assert.Equal(cuesBefore, host.Cues.Count(c => c == "explosion"));
        // Popping can't be disarmed.
        var host2 = new W4Host(0x4361u);
        var jack2 = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_16"), 2, 400f, 0f, 2, 0, true, host2);
        host2.Zombies.Add(jack2);
        jack2.StateTimer = 1;
        host2.Advance();
        ActorSimulation.Step(jack2, host2);
        Assert.Equal(JackInTheBoxComponent.StatePopping, jack2.State);
        Assert.False(jack2.GetComponent<JackInTheBoxComponent>()!.TryDisarmForMagnet(jack2, host2));
    }
}
