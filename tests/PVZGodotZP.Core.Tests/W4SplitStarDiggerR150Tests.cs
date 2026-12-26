using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r150 W4 P_29 SPLIT_PEA, P_30 STARFRUIT and Z_18 DIGGER_ZOMBIE original-evidence tests.
/// Source citations: PvZ-Portable Plant.cpp 240-260/743-764/859-944/946-998/3205-3418/4610-4624/
/// 4744-4747/5168-5171; Projectile.cpp 142-149/246-249/295-304/411-418/644-683/1002-1004/
/// 1115-1117; Zombie.cpp 353-378/2700-2813/3940-3995/5081-5109/6650-6702/8039-8180/9304-9317.
/// Evidence cards: work/w4-research/cards/SPLITSTAR_DIGGER.md + docs/SPLITSTAR_DIGGER_R141.md.
/// </summary>
public class W4SplitStarDiggerR150Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private sealed class TestHost : NullActorHost, IActorHost
    {
        public TestHost(uint seed) : base(seed) { }
        public List<DamageRangeFlags> SpawnFlags { get; } = new();
        void IActorHost.SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction, DamageRangeFlags rangeFlags)
        {
            SpawnFlags.Add(rangeFlags);
            base.SpawnProjectileRequest(owner, projectile, x, y, row, direction);
        }

        /// <summary>Headless FindTargetZombie surface: scene bridge ports the real per-shot
        /// range flags + body span overlap, so the bare host records the split pea shots.</summary>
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

    private static ActorInstance Spawn(TestHost host, string actorId, float x, float y, int row, int column, long handle)
    {
        var def = Catalog.Get(actorId);
        var actor = ActorSimulation.Spawn(Catalog, def, handle, x, y, row, column, true, host);
        if (def.Kind == ActorKind.Plant) host.Plants.Add(actor); else host.Zombies.Add(actor);
        return actor;
    }

    private static void Step(TestHost host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    // ---------------------------------------------------------------- data contracts

    [Fact]
    public void Data_SplitPea_IsImplementedWithTwoHeadsBackwardsProjectileAndEvidenceFields()
    {
        var c = Catalog.Get("P_29");
        Assert.Equal(ActorImplementationStatus.Implemented, c.Status);
        Assert.Equal("SPLIT_PEA", c.LegacyId);
        Assert.Equal(28, c.LegacyIndex);
        Assert.Equal(300, c.Health);
        Assert.Equal(20, c.Damage);
        Assert.Equal(150, c.AttackInterval);
        Assert.Equal("PEA", c.Projectile);
        Assert.Equal(new[] { "health", "splitpea" }, c.Components.Select(x => x.Type).ToArray());
        Assert.Null(c.Shoot); // two independent head clips live in splitPea.frontShoot/backShoot
        Assert.False(c.Nocturnal);
        var plant = Data.GetPlant("SPLIT_PEA");
        Assert.Equal(125, plant.Cost);
        Assert.Equal(750, plant.RechargeTicks);
        Assert.Equal(28, plant.SeedIndex);

        Assert.Equal("SplitPea", c.Reanim!.Body);
        Assert.Equal("anim_idle", c.Reanim.BodyIdle);
        Assert.Equal("anim_head_idle", c.Reanim.HeadIdle);
        Assert.Equal("anim_idle", c.Attachment!.Track); // Plant.cpp 249/256: both attach to body anim_idle
        var back = Assert.Single(c.Reanim.AttachmentLayers);
        Assert.Equal("anim_idle", back.AttachTrack);
        Assert.Equal("anim_splitpea_idle", back.IdleAnimation);
        Assert.Equal("anim_splitpea_shooting", back.ShootAnimation);
        Assert.Equal("anim_SplitPea_blink", back.BlinkAnimation);

        // muzzle: GetPeaHeadOffset 3673-3691 falls back to the body anim_idle raw translation;
        // Fire 4610-4624 adds +24 / -64 X and -33 Y.
        Assert.Equal("anim_idle", c.Muzzle!.Track);
        Assert.Equal(24f, c.Muzzle.OffsetX);
        Assert.Equal(-33f, c.Muzzle.OffsetY);
        Assert.Equal(24f, c.Muzzle.FallbackX);
        Assert.Equal(-33f, c.Muzzle.FallbackY);

        var spec = c.SplitPea!;
        Assert.Equal("anim_shooting", spec.FrontShoot.Animation);
        Assert.Equal(25, spec.FrontShoot.FrameCount);
        Assert.Equal(45f, spec.FrontShoot.Rate);
        Assert.Equal(26, spec.FrontShoot.Counter);
        Assert.Equal(25, spec.FrontShoot.FireTick);
        Assert.Equal("anim_splitpea_shooting", spec.BackShoot.Animation);
        Assert.Equal(13, spec.BackShoot.FrameCount);
        Assert.Equal(35f, spec.BackShoot.Rate);
        Assert.Equal(26, spec.BackShoot.Counter);
        Assert.Equal(25, spec.BackShoot.FireTick);
        Assert.Equal("BACK_PEA", spec.BackProjectileId);
        Assert.Equal(1, spec.FrontDamageRangeFlags);
        Assert.Equal(1, spec.BackDamageRangeFlags);
        Assert.Equal(60f, spec.AttackOffsetX);
        Assert.Equal(800f, spec.AttackWidth);
        Assert.Equal(16f, spec.BackAttackRightOffset);
        Assert.Equal(-88f, spec.BackOriginDeltaX); // (aOffsetX-64)-(aOffsetX+24)
        Assert.Equal(150, spec.LaunchRate);
        Assert.Equal(15, spec.LaunchResetJitter);
        Assert.Equal(20, spec.BlendTicks);
        Assert.Equal(2, c.Blink!.ClipRoll);
        Assert.Equal(2, c.Blink.Clips.Count);
        Assert.Equal(15f, c.BodyRate!.OverrideMinFps);
        Assert.Equal(20f, c.BodyRate.OverrideMaxFps);
        Assert.Equal(-3f, c.Shadow!.OffsetX);
        Assert.Equal(51f, c.Shadow.OffsetY);

        // Two original PEA bodies: straight PEA (no shield bit) and BACK_PEA MOTION_BACKWARDS.
        var pea = Catalog.GetProjectile("PEA");
        Assert.Equal(ProjectileMotionKind.Straight, pea.Motion);
        var backPea = Catalog.GetProjectile("BACK_PEA");
        Assert.Equal(20, backPea.Damage);
        Assert.Equal(3.33f, backPea.Speed);
        Assert.Equal(ProjectileMotionKind.Backwards, backPea.Motion);
        Assert.Equal(ProjectileFamily.Pea, backPea.Family);
        Assert.Equal(DamageRangeFlags.Ground, backPea.RangeFlags);

        var backProj = BattleProjectile.Create(1, backPea, 200f, 100f, 0, -3.33f, 20, 180f, false,
            DamageRangeFlags.Ground);
        Assert.IsType<BackwardsPeaProjectile>(backProj);
        Assert.Equal(ProjectileMotionKind.Backwards, backProj.Motion);
        Assert.Equal(DamageFlags.BypassShield, backProj.DamageFlagsOnHit(false));
        backProj.AdvanceMotion();
        Assert.Equal(200f - 3.33f, backProj.X, 4); // Projectile.cpp 644-647 mPosX -= 3.33
        var straightPea = BattleProjectile.Create(2, pea, 200f, 100f, 0, 3.33f, 20, 180f, false,
            DamageRangeFlags.Ground);
        Assert.Equal(DamageFlags.None, straightPea.DamageFlagsOnHit(false)); // front pea never bypasses
    }

    [Fact]
    public void Data_Starfruit_IsImplementedWithStarProjectileAndTargetRules()
    {
        var c = Catalog.Get("P_30");
        Assert.Equal(ActorImplementationStatus.Implemented, c.Status);
        Assert.Equal("STARFRUIT", c.LegacyId);
        Assert.Equal(29, c.LegacyIndex);
        Assert.Equal(300, c.Health);
        Assert.Equal(20, c.Damage);
        Assert.Equal(150, c.AttackInterval);
        Assert.Equal("STAR", c.Projectile);
        Assert.Equal(new[] { "health", "starfruit" }, c.Components.Select(x => x.Type).ToArray());
        Assert.Equal(10f, c.PlantDrawHeightOffsetY);
        Assert.Null(c.Shadow); // Plant::DrawShadow early-return list includes STARFRUIT
        Assert.False(c.Nocturnal);
        var plant = Data.GetPlant("STARFRUIT");
        Assert.Equal(125, plant.Cost);
        Assert.Equal(750, plant.RechargeTicks);
        Assert.Equal(29, plant.SeedIndex);

        Assert.Equal("Starfruit", c.Reanim!.Body);
        Assert.Equal("anim_idle", c.Reanim.BodyIdle);
        Assert.Equal("anim_shoot", c.Reanim.Shoot);
        var shoot = c.Shoot!;
        Assert.Equal("body", shoot.Layer);
        Assert.Equal("anim_shoot", shoot.Animation);
        Assert.Equal(17, shoot.FrameCount);
        Assert.Equal(28f, shoot.Rate);
        Assert.Equal(40, shoot.Counter);
        Assert.Equal(39, shoot.FireTick);
        Assert.Equal(25f, shoot.OriginX);
        Assert.Equal(25f, shoot.OriginY);
        var spec = c.Starfruit!;
        Assert.Equal(1, spec.DamageRangeFlags);
        Assert.Equal(150, spec.LaunchRate);
        Assert.Equal(15, spec.LaunchResetJitter);
        Assert.Equal(3.33f, spec.StarSpeed);
        Assert.Equal(30f, spec.StarAngleDegrees);
        Assert.Equal(25f, spec.FireOriginX);
        Assert.Equal(25f, spec.FireOriginY);
        Assert.Equal(40f, spec.TargetCenterOffsetX);
        Assert.Equal(40f, spec.TargetCenterOffsetY);
        Assert.Equal(10f, spec.DiggerTargetWidthBonus);
        Assert.Equal(25, spec.DiggerEarlyRightSkipAge);
        Assert.Equal(12f, spec.BodyIdleFps);

        var star = Catalog.GetProjectile("STAR");
        Assert.Equal("STAR", star.Id);
        Assert.Equal(20, star.Damage);
        Assert.Equal(3.33f, star.Speed);
        Assert.Equal(ProjectileMotionKind.Star, star.Motion);
        Assert.Equal(ProjectileFamily.Star, star.Family);
        Assert.Equal("images/Projectile_star.png", star.Image);
        Assert.Equal(DamageRangeFlags.Ground, star.RangeFlags);
        Assert.Equal(ProjectileSplatKind.Star, ProjectileParticleCatalog.KindFor("STAR"));
        Assert.NotNull(ProjectileParticleCatalog.Get(ProjectileSplatKind.Star));

        var proj = Assert.IsType<StarProjectile>(BattleProjectile.Create(3, star, 300f, 200f, 2,
            -3.33f, 20, 250f, false, DamageRangeFlags.Ground, 0f, false, 0.97f, 0.08f, TerrainKind.Fog, 6));
        Assert.Equal(ProjectileMotionKind.Star, proj.Motion);
        Assert.Equal(DamageFlags.BypassShield, proj.DamageFlagsOnHit(false)); // left-moving star
        var rightStar = Assert.IsType<StarProjectile>(BattleProjectile.Create(4, star, 300f, 200f, 2,
            3.33f, 20, 250f, false, DamageRangeFlags.Ground, 0f, false, 0.97f, 0.08f, TerrainKind.Fog, 6));
        Assert.Equal(DamageFlags.None, rightStar.DamageFlagsOnHit(false));

        Assert.True(StarTargetRules.SkipsEarlyDigger(24, 3.33f));
        Assert.False(StarTargetRules.SkipsEarlyDigger(25, 3.33f));
        Assert.False(StarTargetRules.SkipsEarlyDigger(0, -3.33f)); // left-moving star never skips Digger
    }

    [Fact]
    public void Data_Digger_IsImplementedWithHelmetPhasesWalkDeathBurnAndAssets()
    {
        var z = Catalog.Get("Z_18");
        Assert.Equal(ActorImplementationStatus.Implemented, z.Status);
        Assert.Equal("DIGGER_ZOMBIE", z.LegacyId);
        Assert.Equal(17, z.LegacyIndex);
        Assert.Equal(270, z.Health);
        Assert.Equal(4, z.Damage);
        Assert.Equal(new[] { "health", "armor", "walker", "digger" }, z.Components.Select(x => x.Type).ToArray());
        Assert.Equal(50f, z.Melee!.BodyLeft);
        Assert.Equal(28f, z.Melee.BodyWidth);
        var armor = z.FindComponent("armor")!;
        Assert.Equal(100, armor.GetInt("helmetHealth", 0));
        Assert.Equal(4, armor.GetInt("helmetType", 0));
        Assert.Equal("Zombie_digger", z.Reanim!.Body);
        Assert.Equal("anim_walk", z.Reanim.Walk);
        Assert.Equal("anim_eat", z.Reanim.Eat);
        Assert.Equal("anim_death", z.Reanim.Death);
        Assert.Equal("anim_idle", z.Reanim.BodyIdle);
        Assert.Equal(18, z.Walk!.StartFrame);
        Assert.Equal(54, z.Walk.EndFrame);
        Assert.Equal(37, z.Walk.FrameCount);
        Assert.Equal(37, z.Walk.GroundX.Count);

        var spec = z.Digger!;
        Assert.Equal(32, spec.TunnelingState);
        Assert.Equal(33, spec.RisingState);
        Assert.Equal(34, spec.PauseWithoutAxeState);
        Assert.Equal(35, spec.RiseWithoutAxeState);
        Assert.Equal(36, spec.StunnedState);
        Assert.Equal(37, spec.WalkingState);
        Assert.Equal(38, spec.WalkingWithoutAxeState);
        Assert.Equal(0.66f, spec.TunnelSpeedMin);
        Assert.Equal(0.68f, spec.TunnelSpeedMax);
        Assert.Equal(0.12f, spec.WalkSpeed);
        Assert.Equal(-120f, spec.RiseStartAltitude);
        Assert.Equal(20f, spec.RiseMidAltitude);
        Assert.Equal(130, spec.RisingTicks);
        Assert.Equal(30, spec.LandingCounter);
        Assert.Equal(200, spec.PauseWithoutAxeTicks);
        Assert.Equal(150, spec.SurpriseCounter);
        Assert.Equal("anim_dig", spec.DigAnimation);
        Assert.Equal("anim_drill", spec.DrillAnimation);
        Assert.Equal("anim_landing", spec.LandingAnimation);
        Assert.Equal("anim_dizzy", spec.DizzyAnimation);
        Assert.Equal(21, spec.DizzyFrames);
        Assert.Equal("foley_digger", spec.TunnelSongCue);
        Assert.Equal("dirt_rise", spec.DirtRiseCue);
        Assert.Equal("wakeup", spec.WakeupCue);
        Assert.Equal(40, z.Death!.AnimationFrames);
        Assert.Equal(0.85f, z.Death.FallingSoundTime);
    }

    // ---------------------------------------------------------------- split pea behaviour

    [Fact]
    public void SplitPea_Launch_StartsBothHeads_FiresAtTick25_FromSourcesWithSeparateFlagsAndCues()
    {
        var host = new TestHost(0x1501u);
        var plant = Spawn(host, "P_29", 200f, 0f, 0, 2, 1);
        var front = Spawn(host, "Z_01", 500f, 0f, 0, 0, 2);
        var back = Spawn(host, "Z_01", 60f, 0f, 0, 0, 3);
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.Equal(0, plant.SplitPeaFrontShotTick);
        Assert.Equal(0, plant.SplitPeaBackShotTick);
        Assert.Empty(host.Projectiles);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ShotStarted);

        for (var i = 0; i < 24; i++) Step(host, plant);
        Assert.Empty(host.Projectiles);
        Step(host, plant); // tick 25: UpdateShooting counter == 1 -> Fire PRIMARY + SECONDARY
        Assert.Equal(2, host.Projectiles.Count);
        var first = host.Projectiles[0];
        Assert.Equal("PEA", first.ProjectileId);
        Assert.Equal(1, first.Direction);
        Assert.Equal(200f + 24f, first.X, 3);
        Assert.Equal(0f - 33f, first.Y, 3);
        Assert.Equal(0, first.Row);
        var second = host.Projectiles[1];
        Assert.Equal("BACK_PEA", second.ProjectileId);
        Assert.Equal(-1, second.Direction);
        Assert.Equal(200f + 24f - 88f, second.X, 3); // aOffsetX-64
        Assert.Equal(0f - 33f, second.Y, 3);
        Assert.Equal(new[] { DamageRangeFlags.Ground, DamageRangeFlags.Ground }, host.SpawnFlags.ToArray());
        Assert.Equal(2, host.Cues.Count(c => c == "shoot"));
        Assert.Equal(2, plant.ShotsFired);
        Assert.Equal(25, plant.SplitPeaFrontShotTick);
        Assert.Equal(25, plant.SplitPeaBackShotTick);

        Step(host, plant); // mShootingCounter 1->0, both heads restored idle
        Assert.Equal(-1, plant.SplitPeaFrontShotTick);
        Assert.Equal(-1, plant.SplitPeaBackShotTick);
        Assert.Equal(2, host.Projectiles.Count);
    }

    [Fact]
    public void SplitPea_OneSidedTargets_OnlyTheEligibleHeadFires()
    {
        var host = new TestHost(0x1502u);
        var plant = Spawn(host, "P_29", 260f, 0f, 1, 3, 1);
        var front = Spawn(host, "Z_01", 520f, 0f, 1, 0, 2);
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.Equal(0, plant.SplitPeaFrontShotTick);
        Assert.Equal(-1, plant.SplitPeaBackShotTick);
        for (var i = 0; i < 25; i++) Step(host, plant);
        var onlyFront = Assert.Single(host.Projectiles);
        Assert.Equal("PEA", onlyFront.ProjectileId);
        Assert.Equal(1, onlyFront.Direction);
        Assert.Equal(DamageRangeFlags.Ground, host.SpawnFlags[0]);

        var host2 = new TestHost(0x1503u);
        var plant2 = Spawn(host2, "P_29", 260f, 0f, 1, 3, 10);
        var back = Spawn(host2, "Z_01", 60f, 0f, 1, 0, 11);
        plant2.AttackCooldown = 1;
        Step(host2, plant2);
        Assert.Equal(-1, plant2.SplitPeaFrontShotTick);
        Assert.Equal(0, plant2.SplitPeaBackShotTick);
        for (var i = 0; i < 25; i++) Step(host2, plant2);
        var onlyBack = Assert.Single(host2.Projectiles);
        Assert.Equal("BACK_PEA", onlyBack.ProjectileId);
        Assert.Equal(-1, onlyBack.Direction);
        Assert.Equal(260f + 24f - 88f, onlyBack.X, 3);
        Assert.Equal(DamageRangeFlags.Ground, host2.SpawnFlags[0]);
    }

    [Fact]
    public void SplitPea_LaunchCounter25_StartsAdditionalBackShot_AndFiresAt25Ticks()
    {
        var host = new TestHost(0x1504u);
        var plant = Spawn(host, "P_29", 300f, 0f, 2, 4, 1);
        var back = Spawn(host, "Z_01", 60f, 0f, 2, 0, 2);
        plant.AttackCooldown = 26; // UpdateShooter decrements to 25 before the check
        Step(host, plant);
        Assert.Equal(-1, plant.SplitPeaFrontShotTick);
        Assert.Equal(0, plant.SplitPeaBackShotTick);
        Assert.Empty(host.Projectiles);
        for (var i = 0; i < 24; i++) Step(host, plant);
        Assert.Empty(host.Projectiles);
        Step(host, plant);
        var shot = Assert.Single(host.Projectiles);
        Assert.Equal("BACK_PEA", shot.ProjectileId);
        Assert.Equal(-1, shot.Direction);
        Assert.Equal(300f + 24f - 88f, shot.X, 3);
        Assert.Equal(DamageRangeFlags.Ground, host.SpawnFlags[0]);
    }

    // ---------------------------------------------------------------- starfruit behaviour

    [Fact]
    public void Starfruit_Launch_FiresFiveStarsAtTick39_WithFullVelocitySetRotationAndFlags()
    {
        var host = new TestHost(0x3001u);
        var plant = Spawn(host, "P_30", 200f, 0f, 0, 2, 1);
        var target = Spawn(host, "Z_01", 60f, 0f, 0, 0, 2);
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.True(plant.ShotActive);
        Assert.Equal(0, plant.ShotTick);
        Assert.Equal("anim_shoot", plant.ActiveShoot!.Animation);
        Assert.Empty(host.StarShots);
        for (var i = 0; i < 38; i++) Step(host, plant);
        Assert.Empty(host.StarShots);
        Assert.Equal(38, plant.ShotTick);
        Step(host, plant);
        Assert.Equal(5, host.StarShots.Count);
        Assert.Equal(39, plant.ShotTick);

        var expected = new (float X, float Y)[]
        {
            (-3.33f, 0f), (0f, 3.33f), (0f, -3.33f), (2.883865f, 1.665f), (2.883865f, -1.665f),
        };
        for (var i = 0; i < 5; i++)
        {
            var s = host.StarShots[i];
            Assert.Equal("STAR", s.ProjectileId);
            Assert.Equal(225f, s.X, 3);
            Assert.Equal(25f, s.Y, 3);
            Assert.Equal(0, s.Row);
            Assert.Equal(expected[i].X, s.VelocityX, 3);
            Assert.Equal(expected[i].Y, s.VelocityY, 3);
            Assert.Equal(DamageRangeFlags.Ground, s.RangeFlags);
            Assert.InRange(MathF.Abs(s.RotationSpeed), 0.05f, 0.1f);
        }
        // ProjectileInitialize 142-149: rotationSpeed sign is Rand(2)==0 -> negative.
        // The draws are part of the shared board RNG stream; all five speeds must differ in
        // general (not a copied constant).
        Assert.True(host.StarShots.Select(s => s.RotationSpeed).Distinct().Count() > 1);
        Assert.Equal(1, host.Cues.Count(c => c == "shoot")); // FOLEY_THROW once per volley
        Assert.Equal(5, plant.ShotsFired);

        // After the body anim_shoot clip completes (17f @28fps = 61 updates), ShotActive clears
        // and UpdateShooting's PlayIdleAnim(mDefinition->mFPS=12) rate is restored.
        for (var i = 0; i < 20; i++) Step(host, plant);
        Assert.Equal(59, plant.ShotTick);
        Assert.True(plant.ShotActive);
        for (var i = 0; i < 2; i++) Step(host, plant);
        Assert.Equal(61, plant.ShotTick);
        Assert.False(plant.ShotActive);
        Assert.Null(plant.ActiveShoot);
        Assert.Equal(12f, plant.BodyAnimationRateFps);
    }

    [Fact]
    public void Starfruit_FindStarFruitTarget_SameRowAndDiagonalAndDiggerWidthAndRecentEaten()
    {
        var host = new TestHost(0x3002u);
        var plant = Spawn(host, "P_30", 200f, 0f, 0, 2, 1);
        Assert.False(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        plant.RecentlyEatenCountdown = 1;
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        plant.RecentlyEatenCountdown = 0;

        // Same row left: rect right 138 < centerX 240 -> target.
        var left = Spawn(host, "Z_01", 60f, 0f, 0, 0, 2);
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        host.Zombies.Clear();

        // Same row right is ignored (same-row branch only fires when rect.right < centerStarX).
        var right = Spawn(host, "Z_01", 400f, 0f, 0, 0, 3);
        Assert.False(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        host.Zombies.Clear();

        // Diagonal row 1 at atan2(117,203) ~= 30 deg -> true.
        var diagonal = Spawn(host, "Z_01", 386f, 100f, 1, 0, 4);
        diagonal.Y = 100f; diagonal.Speed = 0f; diagonal.IceTrapTicks = 1;
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        // Row delta 1 window is 20..40; row delta >=2 window is 25..35.
        diagonal.X = 472f; // atan2(117, 529.6-240) ~= 22 deg
        // recompute with ice-frozen target: rectX=472+36=508 centerX=529; angle atan2(117,289)=22.0
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        diagonal.Row = 2; diagonal.Y = 200f; // same X but dy=217, dx=289 -> atan2(217,289)=36.9 not in 25..35
        Assert.False(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        diagonal.X = 559f; // dy 217, dx 376 -> 30.0 deg -> true for row delta 2
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        host.Zombies.Clear();

        // Digger width+10 extends ONLY the horizontal overlap test (hitX + width > centerStarX):
        // at X=159,row1,y=100 the Digger rect centre is 223, so hitX=223-38/2=204 and
        // 204+38=242 > 240 => true. Without the +10, 209+28=237 <240 and angle 81.7 deg fails.
        // A normal Z_01 at the same X has centre 216 -> 195+42=237 <240 and 78 deg => false.
        var normal = Spawn(host, "Z_01", 159f, 100f, 1, 0, 5);
        normal.Y = 100f; normal.Speed = 0f; normal.IceTrapTicks = 1;
        Assert.False(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        host.Zombies.Clear();
        var digger = Spawn(host, "Z_18", 159f, 100f, 1, 0, 6);
        digger.Y = 100f;
        // WALKING_WITHOUT_AXE is NOT IsWalkingBackwards (source 5081-5109), so its body
        // remains the unmirrored data rect 50..78 and the width+10 check below still isolates
        // only the horizontal overlap. STUNNED/WALKING would now be mirrored to 42..70.
        digger.State = DiggerComponent.StateWalkingWithoutAxe;
        digger.Underground = false; digger.OffGroundOnly = false; digger.IceTrapTicks = 1; digger.Speed = 0f;
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        host.Zombies.Clear();
    }

    [Fact]
    public void Starfruit_StarProjectile_MotionBoundsRowChangeRotationAndShadowSuppression()
    {
        var star = Catalog.GetProjectile("STAR");
        // Diagonal +30deg: 61 ticks later Y crosses rows.
        var p = Assert.IsType<StarProjectile>(BattleProjectile.Create(1, star, 300f, 180f, 1,
            2.883865f, 20, 180f + 57f, false, DamageRangeFlags.Ground, 1.665f, false, 0.97f, 0.075f, TerrainKind.Fog, 6));
        for (var i = 0; i < 60; i++) p.AdvanceMotion();
        Assert.Equal(2.883865f, p.VelocityX, 4); // no decay
        Assert.Equal(1.665f * 60f, p.Y - 180f, 3);
        Assert.Equal(0.075f * 60f, p.RotationRadians, 4);
        Assert.Equal(BoardGeometry.PixelToGridYKeepOnBoard((int)p.X, (int)p.Y, TerrainKind.Fog, 6), p.Row);
        Assert.False(p.ExpiredAfterMotion(ProjectileDespawnWindow.Legacy));
        var moved = p.Y;
        p.AdvanceMotion();
        Assert.Equal(moved + 1.665f, p.Y, 3);

        // R155 user: top recycle moved outside the real 600px viewport (was Y<40 while
        // still visible), bottom600 unchanged. In 16:9 the vertical bound is the same.
        var visibleTop = Assert.IsType<StarProjectile>(BattleProjectile.Create(20, star, 300f, 41f, 1,
            0f, 20, 200f, false, DamageRangeFlags.Ground, -1f, false, 0.97f, 0f, TerrainKind.Fog, 6));
        visibleTop.AdvanceMotion();
        Assert.False(visibleTop.ExpiredAfterMotion(ProjectileDespawnWindow.Legacy));
        Assert.False(visibleTop.ExpiredAfterMotion(new ProjectileDespawnWindow(-133f, 933f)));
        var top = Assert.IsType<StarProjectile>(BattleProjectile.Create(2, star, 300f, -79f, 1,
            0f, 20, 200f, false, DamageRangeFlags.Ground, -3.33f, false, 0.97f, 0f, TerrainKind.Fog, 6));
        top.AdvanceMotion();
        Assert.True(top.ExpiredAfterMotion(ProjectileDespawnWindow.Legacy));
        var bottom = Assert.IsType<StarProjectile>(BattleProjectile.Create(3, star, 300f, 598f, 1,
            0f, 20, 300f, false, DamageRangeFlags.Ground, 3.33f, false, 0.97f, 0f, TerrainKind.Fog, 6));
        bottom.AdvanceMotion();
        Assert.True(bottom.ExpiredAfterMotion(ProjectileDespawnWindow.Legacy));
        // shadowY - Y > 90 suppresses this tick's hit test (PEA|STAR rule).
        var dipped = Assert.IsType<StarProjectile>(BattleProjectile.Create(4, star, 300f, 100f, 1,
            0f, 20, 200f, false, DamageRangeFlags.Ground, 0f, false, 0.97f, 0f, TerrainKind.Fog, 6));
        Assert.True(dipped.SuppressHitTest);
    }

    // ---------------------------------------------------------------- digger behaviour

    [Fact]
    public void Digger_Spawn_IsTunnelingAt066To068_WithHelmetSpriteTransformAndUndergroundOnlyDamage()
    {
        var host = new TestHost(0x1801u);
        var z = Spawn(host, "Z_18", 780f, 0f, 0, 0, 1);
        Assert.Equal(DiggerComponent.StateTunneling, z.State);
        Assert.True(z.Underground);
        Assert.False(z.OffGroundOnly);
        Assert.True(z.HideGroundShadow);
        Assert.True(z.HasPickaxe);
        Assert.Equal(100, z.HelmetHealth);
        Assert.Equal(4, z.HelmetType);
        Assert.InRange(z.Speed, 0.66f, 0.68f);
        Assert.Contains("foley_digger", host.Cues);
        // r152: PARTICLE_DIGGER_TUNNEL is an attached particle (Zombie.cpp 371), not a
        // one-shot world Particle event; the presentation owns follow/detach (probe).
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(z));
        var spawnAnchor = DiggerComponent.TunnelParticleAnchor(z);
        Assert.Equal(z.X + 60f, spawnAnchor.X, 3);
        Assert.Equal(z.Y + 100f, spawnAnchor.Y, 3);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "digger_tunnel");
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.OffGround));
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Underground));
        Assert.False(IceTrapRules.CanBeChilled(z));
        Assert.False(IceTrapRules.CanBeFrozen(z));
        Assert.False(ActorSimulation.ApplyChill(z, 1000, 0.4f));
        Assert.Equal(0, z.ChilledTicks);

        var x0 = z.X;
        Step(host, z);
        Assert.Equal(x0 - z.Speed, z.X, 4); // mPosX -= mVelX (tunneling left)
        Assert.Equal(DiggerComponent.StateTunneling, z.State);
    }

    [Fact]
    public void Digger_TunnelAtXBelow10_EntersRising130_ThenStunned350_ThenWalksRight()
    {
        var host = new TestHost(0x1802u);
        var z = Spawn(host, "Z_18", 780f, 0f, 0, 0, 1);
        z.X = 9.5f;
        Step(host, z);
        Assert.Equal(DiggerComponent.StateRising, z.State);
        Assert.Equal(130, z.StateTimer);
        Assert.Equal(-120f, z.Altitude);
        Assert.False(z.Underground);
        Assert.True(z.OffGroundOnly);
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Underground));
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.OffGround));
        Assert.Contains("dirt_rise", host.Cues);
        Assert.Contains("wakeup", host.Cues);
        Assert.Contains("foley_digger", host.StopCues);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "digger_rise");
        Assert.Contains(host.Events, e => e.Type == ActorEventType.OneShotReanim && e.Text.StartsWith("Digger_rising_dirt|"));
        Assert.False(IceTrapRules.CanBeChilled(z));

        for (var i = 0; i < 100; i++) Step(host, z);
        Assert.Equal(DiggerComponent.StateRising, z.State);
        Assert.Equal(30, z.StateTimer);
        Assert.Equal(20f, z.Altitude, 3); // curve boundary: (30,0,pc=30,20,0,EASE_IN) t=0 -> 20
        for (var i = 0; i < 30; i++) Step(host, z);
        Assert.Equal(DiggerComponent.StateStunned, z.State);
        Assert.Equal(350, z.StateTimer); // 2 loops of anim_dizzy (21f @12fps) = 350 updates
        Assert.Equal(0f, z.Altitude);
        Assert.False(z.OffGroundOnly);
        Assert.False(z.Underground);
        Assert.False(z.HideGroundShadow);
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        Assert.True(IceTrapRules.CanBeChilled(z));

        for (var i = 0; i < 349; i++) Step(host, z);
        Assert.Equal(DiggerComponent.StateStunned, z.State);
        Step(host, z);
        Assert.Equal(DiggerComponent.StateWalking, z.State);
        Assert.False(z.Underground);
        Assert.False(z.OffGroundOnly);
        Assert.True(z.WalkReverse);
        Assert.Equal(0.12f, z.Speed, 3);
        var xBefore = z.X;
        for (var i = 0; i < 20; i++) Step(host, z);
        Assert.True(z.X > xBefore, "walking Digger must move right");
        Assert.Equal(DiggerComponent.StateWalking, z.State);
    }

    [Fact]
    public void Digger_LoseAxe_Pause200_SurpriseAt150_RiseWithoutAxe_WalksBackTowardsHouse()
    {
        var host = new TestHost(0x1803u);
        var z = Spawn(host, "Z_18", 400f, 0f, 0, 0, 1);
        var x0 = z.X;
        var comp = z.GetComponent<DiggerComponent>()!;
        Assert.True(comp.TryLoseAxeForMagnet(z, host));
        Assert.Equal(DiggerComponent.StatePauseWithoutAxe, z.State);
        Assert.Equal(200, z.StateTimer);
        Assert.False(z.HasPickaxe);
        Assert.Contains("foley_digger", host.StopCues);
        Assert.True(z.OffGroundOnly);
        Assert.False(z.Underground);
        Assert.False(IceTrapRules.CanBeChilled(z));
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.OffGround));
        // Pause: no tunnel movement.
        for (var i = 0; i < 20; i++) Step(host, z);
        Assert.Equal(x0, z.X, 3);
        Assert.Equal(180, z.StateTimer);

        // pc 200 -> 150 (50 ticks after LoseAxe): AddAttachedReanim(23,93, Zombie_surprise).
        for (var i = 0; i < 30; i++) Step(host, z);
        Assert.Equal(150, z.StateTimer);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.OneShotReanim && e.Text.StartsWith("Zombie_surprise|"));
        for (var i = 0; i < 150; i++) Step(host, z);
        Assert.Equal(DiggerComponent.StateRiseWithoutAxe, z.State);
        Assert.Equal(130, z.StateTimer);
        Assert.Equal(-120f, z.Altitude);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.OneShotReanim && e.Text.StartsWith("Digger_rising_dirt|"));
        for (var i = 0; i < 130; i++) Step(host, z);
        Assert.Equal(DiggerComponent.StateWalkingWithoutAxe, z.State);
        Assert.False(z.WalkReverse); // not in IsWalkingBackwards list -> walks left
        Assert.InRange(z.Speed, 0.23f, 0.37f);
        Assert.False(z.HasPickaxe);
        Assert.False(z.HideGroundShadow);
        var x1 = z.X;
        for (var i = 0; i < 20; i++) Step(host, z);
        Assert.True(z.X < x1, "walking without axe must move left");
        Assert.Equal(DiggerComponent.StateWalkingWithoutAxe, z.State);
    }

    [Fact]
    public void Digger_Burn_TunnelPhasesDieImmediately_OtherPhasesSpawnCharredDiggerAndStopSound()
    {
        var host = new TestHost(0x1804u);
        var z = Spawn(host, "Z_18", 400f, 0f, 0, 0, 1);
        host.Cues.Clear();
        var died = ActorSimulation.ApplyDamage(z, 1800, DamageKind.Explosion, host, DamageFlags.Burn);
        Assert.True(died);
        Assert.False(z.IsAlive);
        Assert.False(z.AshDeathStarted);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);
        Assert.Contains("foley_digger", host.StopCues);

        var host2 = new TestHost(0x1805u);
        var z2 = Spawn(host2, "Z_18", 400f, 0f, 0, 0, 2);
        z2.State = DiggerComponent.StateStunned;
        z2.StateTimer = 100;
        z2.Underground = false;
        z2.OffGroundOnly = false;
        z2.HideGroundShadow = false;
        host2.Cues.Clear();
        var ash = ActorSimulation.ApplyDamage(z2, 1800, DamageKind.Explosion, host2, DamageFlags.Burn);
        Assert.True(ash);
        Assert.True(z2.AshDeathStarted);
        Assert.Equal(0, z2.Health);
        Assert.Equal("anim_crumble", z2.AshAnimationOverride);
        Assert.Equal(14f, z2.AshCorpseExtraOffsetX); // Stunned IsWalkingBackwards -> +14
        Assert.Contains(host2.Events, e => e.Type == ActorEventType.AshDeath);

        var host3 = new TestHost(0x1806u);
        var z3 = Spawn(host3, "Z_18", 400f, 0f, 0, 0, 3);
        z3.State = DiggerComponent.StateWalkingWithoutAxe;
        z3.Underground = false; z3.OffGroundOnly = false; z3.HideGroundShadow = false;
        z3.WalkReverse = false;
        z3.HasObject = false; z3.HasPickaxe = false; // WALKING_WITHOUT_AXE only after DiggerLoseAxe
        z3.Phase = ActorPhase.Walking;
        Assert.True(ActorSimulation.ApplyDamage(z3, 1800, DamageKind.Explosion, host3, DamageFlags.Burn));
        Assert.Equal("anim_crumble_noaxe", z3.AshAnimationOverride);
        Assert.Equal(0f, z3.AshCorpseExtraOffsetX);
        Assert.Equal("Zombie_charred_digger", z3.Definition.Burn!.Reanim);
        Assert.Equal("Zombie_charred_digger", z3.Definition.Digger!.CharredReanim);
    }

    [Fact]
    public void Digger_DamageStatesDeathAndAudioData_IncludeCuesAndSourceParticleImages()
    {
        var z = Catalog.Get("Z_18");
        var ds = z.DamageStates!;
        Assert.Equal("Zombie_outerarm_lower", ds.ArmTrack);
        Assert.Equal("Zombie_digger_outerarm_upper", ds.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_DIGGER_OUTERARM_UPPER2", ds.ArmUpperImage);
        Assert.Equal("anim_head1", ds.HeadTrack);
        Assert.Equal("particles/ZombieDiggerArm.png", ds.ArmParticle!.Image);
        Assert.Equal("particles/ZombieDiggerHead.png", ds.HeadParticle!.Image);
        Assert.Equal(100, z.FindComponent("armor")!.GetInt("helmetHealth", 0));
        var appearance = z.ArmorAppearance!.Helmet!;
        Assert.Equal("Zombie_digger_hardhat", appearance.Track);
        Assert.Equal(2, appearance.Stages.Count);
        Assert.Equal("reanim/Zombie_digger_hardhat2.png", appearance.Stages[0].ImageFile);
        Assert.Equal("reanim/Zombie_digger_hardhat3.png", appearance.Stages[1].ImageFile);
        Assert.NotNull(appearance.Depleted);
        Assert.Equal("Zombie_digger_hardhat", appearance.Depleted!.ParticleTrack);
        Assert.Equal("reanim/Zombie_digger_hardhat3.png", appearance.Depleted.Particle!.Image);
        Assert.Equal(40, z.Death!.AnimationFrames);
        Assert.Equal(18f, z.Death.RateMin);
        Assert.Equal(18f, z.Death.RateMax);
        Assert.Equal(0.85f, z.Death.FallingSoundTime);
        Assert.Equal(33, z.Reanim!.EatFrameCount);
        Assert.True(FoleyCueTable.TryGet("wakeup", out var wake));
        Assert.Equal(83, wake.FoleyType);
        Assert.Equal(new[] { "wakeup.ogg" }, wake.Candidates);
        Assert.Equal("wakeup", z.Digger!.WakeupCue);
    }

    // ---------------------------------------------------------------- r151 review fixes (F-02 / F-04 / BACK_PEA x Torchwood)

    [Fact]
    public void Digger_IsWalkingBackwards_MirrorsSharedBodySpan_ForHitsTargetsAndSquashFacing()
    {
        var host = new TestHost(0x1807u);
        var z = Spawn(host, "Z_18", 300f, 0f, 2, 0, 1);
        // TUNNELING(32) is not IsWalkingBackwards -> unmirrored data body 50..78.
        Assert.False(ZombieAttackRules.IsWalkingBackwards(z));
        Assert.Equal(new ZombieBodySpan(50f, 28f), ZombieBodySpan.From(z));

        // Source Zombie.cpp 5081-5109: DIGGER RISING(33)/STUNNED(36)/WALKING(37) are backwards.
        // Zombie.cpp 8305-8323: mWidth 120 - bodyLeft 50 - width 28 = 42 -> [mX+42, mX+70].
        foreach (var state in new[] { DiggerComponent.StateRising, DiggerComponent.StateStunned, DiggerComponent.StateWalking })
        {
            z.State = state;
            Assert.True(ZombieAttackRules.IsWalkingBackwards(z), "state " + state);
            Assert.True(SquashTargetRules.IsWalkingBackwards(z), "squash facing gate state " + state);
            var body = ZombieBodySpan.From(z);
            Assert.Equal(42f, body.Left);
            Assert.Equal(28f, body.Width);
            Assert.Equal(70f, body.Right);
            var (left, right) = ZombieAttackRules.GetWorldBodySpan(z);
            Assert.Equal(342f, left);
            Assert.Equal(370f, right);
            // Snapshot assembly shares the same span helper.
            Assert.Equal(body, ZombieBodySpan.From(z));
        }
        foreach (var state in new[]
                 {
                     DiggerComponent.StateTunneling, DiggerComponent.StatePauseWithoutAxe,
                     DiggerComponent.StateRiseWithoutAxe, DiggerComponent.StateWalkingWithoutAxe,
                     DiggerComponent.StateCutscene,
                 })
        {
            z.State = state;
            Assert.False(ZombieAttackRules.IsWalkingBackwards(z), "state " + state);
            Assert.Equal(new ZombieBodySpan(50f, 28f), ZombieBodySpan.From(z));
        }

        // Hit path: a PEA at X=303 has [X-15, X+40] = [288,343]. It reaches the mirrored body
        // [342,370] but not the old unmirrored [350,378]. This is the boundary a real projectile
        // loses when only some callers mirror.
        z.State = DiggerComponent.StateWalking;
        var pea = BattleProjectile.Create(1, Catalog.GetProjectile("PEA"), 303f, 0f, 2,
            3.33f, 20, 0f, false, DamageRangeFlags.Ground);
        var unmirrored = new ZombieBodySpan(50f, 28f);
        Assert.False(pea.OverlapsZombieBody(z.X, unmirrored));
        Assert.True(pea.OverlapsZombieBody(z.X, ZombieBodySpan.From(z)));
        // Squash lead shares IsWalkingBackwards (mirrored center 300+42+14=356): WALKING
        // negates speed -> 356 - (-.12*100)=368; STUNNED is ZombieNotWalking -> 356.
        z.Speed = 0.12f;
        z.State = DiggerComponent.StateWalking;
        Assert.Equal(368f, SquashTargetRules.ZombieTargetLeadX(z, 100f), 3);
        z.State = DiggerComponent.StateStunned;
        Assert.Equal(356f, SquashTargetRules.ZombieTargetLeadX(z, 100f), 3);

        // Mind control is the first source IsWalkingBackwards branch: ordinary 120-36-42=42..84.
        var hostMc = new TestHost(0x1808u);
        var ordinary = Spawn(hostMc, "Z_01", 300f, 0f, 0, 0, 2);
        Assert.Equal(new ZombieBodySpan(36f, 42f), ZombieBodySpan.From(ordinary));
        Assert.True(ActorSimulation.StartMindControlled(ordinary, hostMc));
        Assert.True(ZombieAttackRules.IsWalkingBackwards(ordinary));
        var mcBody = ZombieBodySpan.From(ordinary);
        Assert.Equal(42f, mcBody.Left);
        Assert.Equal(84f, mcBody.Right);
        Assert.Equal((342f, 384f), ZombieAttackRules.GetWorldBodySpan(ordinary));

        // Starfruit same-row branch uses the mirrored right edge: P_30 X=40 centerX=80;
        // WALKING Digger X=9.5 -> int-mX 9 + 42 + 28 = 79 < 80 (old 50..78 gave 87 -> no target).
        var host2 = new TestHost(0x1809u);
        var starPlant = Spawn(host2, "P_30", 40f, 0f, 0, 1, 11);
        var digger = Spawn(host2, "Z_18", 9.5f, 0f, 0, 0, 12);
        digger.State = DiggerComponent.StateWalking;
        digger.Underground = false;
        digger.OffGroundOnly = false;
        digger.HideGroundShadow = false;
        digger.Speed = 0f;
        digger.IceTrapTicks = 1;
        Assert.True(CombatEligibility.EffectedByDamage(digger, DamageRangeFlags.Ground));
        Assert.True(StarTargetRules.FindStarFruitTarget(starPlant, starPlant.Definition.Starfruit!, host2.ZombieInstances));
    }

    [Fact]
    public void Starfruit_FindStarFruitTarget_UsesZombieRectY_WithAltitudeAndBodyTopOffset()
    {
        var host = new TestHost(0x3003u);
        var plant = Spawn(host, "P_30", 120f, 250f, 2, 1, 1); // centerStar (160,290)
        var pogo = Spawn(host, "Z_19", 300f, 0f, 3, 0, 2);
        pogo.Y = 335f;
        pogo.State = PogoComponent.StateHighBounce1; // source 21, speed 0 at this point
        pogo.Speed = 0f;
        pogo.Altitude = 55f;
        pogo.BodyTopOffset = 0f;
        Assert.True(CombatEligibility.EffectedByDamage(pogo, DamageRangeFlags.Ground));

        // Source GetZombieRect: rectY = mZombieRect.mY(0) + (mY 335 + mBodyY -55) = 280,
        // centerY 337, dx 197, dy 47 -> 13.4deg outside the 20..40 adjacent-row window.
        // Before r151 the altitude was omitted: rectY 335 centerY 392 angle 27.4 -> true.
        Assert.False(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));

        // Control: grounded Pogo at the same X/Y is targeted (angle 27.4).
        pogo.Altitude = 0f;
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));

        // PogoBreak mutates mZombieRect.mY to 17 (BodyTopOffset). At Y=299, dx 197:
        // with offset rectY 316 -> centerY 373 -> dy 83 -> angle 22.8 -> inside 20..40;
        // without the offset angle 18.5 -> outside. This isolates BodyTopOffset from altitude.
        pogo.Altitude = 0f;
        pogo.State = PogoComponent.StateNormal;
        pogo.Y = 299f;
        pogo.BodyTopOffset = 17f;
        Assert.True(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
        pogo.BodyTopOffset = 0f;
        Assert.False(StarTargetRules.FindStarFruitTarget(plant, plant.Definition.Starfruit!, host.ZombieInstances));
    }

    [Fact]
    public void SplitPea_BackPea_IsProjectilePeaType_AndConvertsToBackwardsFireball()
    {
        var peaDef = Catalog.GetProjectile("PEA");
        var backDef = Catalog.GetProjectile("BACK_PEA");
        var snowDef = Catalog.GetProjectile("SNOW_PEA");
        var spikeDef = Catalog.GetProjectile("SPIKE");
        var fireDef = Catalog.GetProjectile("FIRE_PEA");

        var back = BattleProjectile.Create(1, backDef, 300f, 100f, 1, -3.33f, 20, 60f, false, DamageRangeFlags.Ground);
        Assert.IsType<BackwardsPeaProjectile>(back);
        Assert.True(back.CanConvertAtTorchwood);
        Assert.True(back.IsTorchwoodPeaType); // PROJECTILE_PEA, motion only Backwards

        var straight = BattleProjectile.Create(2, peaDef, 300f, 100f, 1, 3.33f, 20, 60f, false, DamageRangeFlags.Ground);
        Assert.True(straight.IsTorchwoodPeaType);
        Assert.True(straight.CanConvertAtTorchwood);
        var snow = BattleProjectile.Create(3, snowDef, 300f, 100f, 1, 3.33f, 20, 60f, false, DamageRangeFlags.Ground);
        Assert.False(snow.IsTorchwoodPeaType); // PROJECTILE_SNOWPEA -> ConvertToPea branch
        Assert.True(snow.CanConvertAtTorchwood);
        var spike = BattleProjectile.Create(4, spikeDef, 300f, 100f, 1, 3.33f, 20, 60f, false, DamageRangeFlags.Ground);
        Assert.False(spike.IsTorchwoodPeaType);
        Assert.False(spike.CanConvertAtTorchwood);

        // Plant::UpdateTorchwood 1386-1400 -> ConvertToFireball 1199-1221. The old dead branch
        // now is the live product of BACK_PEA x Torchwood.
        var fire = Assert.IsType<BackwardsFirePeaProjectile>(back.ConvertTo(fireDef, 2, 63.5f));
        Assert.Equal("FIRE_PEA", fire.ProjectileId);
        Assert.Equal(40, fire.Damage);
        Assert.Equal(ProjectileMotionKind.Backwards, fire.Motion);
        Assert.True(fire.IsFireball);
        Assert.False(fire.CanConvertAtTorchwood);
        Assert.False(fire.IsTorchwoodPeaType);
        Assert.Equal(2, fire.HitTorchwoodGridX);
        Assert.Equal(63.5f, fire.FireAnimRate);
        Assert.Equal(55f, fire.ReanimOffsetX); // -25 + 80 (Projectile.cpp 1211-1215)
        Assert.True(fire.ReanimMirroredX);
        Assert.Equal(DamageFlags.HitsShieldAndBody, fire.DamageFlagsOnHit(false));
        Assert.Equal(DamageFlags.BypassShield, fire.DamageFlagsOnHit(true));

        var x0 = fire.X;
        fire.AdvanceMotion(); // keeps MOTION_BACKWARDS: X -= 3.33, not +3.33
        Assert.Equal(x0 - 3.33f, fire.X, 3);
        Assert.Equal(1, fire.AgeTicks);
        Assert.Equal(1, fire.FireElapsedTicks);
        Assert.Equal(x0 - 3.33f + 55f, fire.ResolveDraw(1f, 1f).X, 3);

        var normalFire = Assert.IsType<FirePeaProjectile>(straight.ConvertTo(fireDef, 2, 60f));
        Assert.False(normalFire.ReanimMirroredX);
        Assert.Equal(-25f, normalFire.ReanimOffsetX);
        Assert.Equal(ProjectileMotionKind.Straight, normalFire.Motion);
        var snowPea = snow.ConvertTo(peaDef, 2);
        Assert.IsNotType<SnowPeaProjectile>(snowPea);
        Assert.Equal("PEA", snowPea.ProjectileId);
        Assert.True(snowPea.IsTorchwoodPeaType);
    }

    // ---------------------------------------------------------------- r152 Digger attached particle lifecycle

    [Fact]
    public void Digger_TunnelParticleAttachment_LivesOnlyWhileTunneling_AndAnchorFollowsMotion()
    {
        var host = new TestHost(0x180Au);
        var z = Spawn(host, "Z_18", 700f, 0f, 1, 0, 1);
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(z));
        var anchor0 = DiggerComponent.TunnelParticleAnchor(z);
        Assert.Equal(700f + 60f, anchor0.X, 3);
        Assert.Equal(z.Y + 100f, anchor0.Y, 3);

        // TUNNELING: AttachmentUpdateAndMove sends live mPosX/mPosY each tick; the offset
        // anchor follows the actor by the same delta (source -mVelX = -Speed per tick).
        var x0 = z.X;
        Step(host, z);
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(z));
        Assert.Equal(x0 - z.Speed, z.X, 4);
        var anchor1 = DiggerComponent.TunnelParticleAnchor(z);
        Assert.Equal(anchor0.X - z.Speed, anchor1.X, 3);
        Assert.Equal(anchor0.Y, anchor1.Y, 3);

        // TUNNELING -> RISING: 2730 detach+die before the Altitude animation; at pc130 the
        // actor's Y/Altitude no longer carries a tunnel attachment.
        z.X = 9.5f;
        Step(host, z);
        Assert.Equal(DiggerComponent.StateRising, z.State);
        Assert.False(DiggerComponent.HasAttachedTunnelParticle(z));

        // DiggerLoseAxe 2708 on a fresh Digger: TUNNELING -> PAUSE_WITHOUT_AXE detaches it.
        var pausing = Spawn(host, "Z_18", 500f, 0f, 2, 0, 2);
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(pausing));
        var comp = pausing.GetComponent<DiggerComponent>()!;
        Assert.True(comp.TryLoseAxeForMagnet(pausing, host));
        Assert.Equal(DiggerComponent.StatePauseWithoutAxe, pausing.State);
        Assert.False(DiggerComponent.HasAttachedTunnelParticle(pausing));

        // Death / removal while TUNNELING: no surviving attached tunnel particle.
        var dying = Spawn(host, "Z_18", 500f, 0f, 3, 0, 3);
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(dying));
        Assert.True(ActorSimulation.DieWithLoot(dying, host));
        Assert.False(dying.IsAlive);
        Assert.False(DiggerComponent.HasAttachedTunnelParticle(dying));

        // Preview Digger is CUTSCENE(39), never TUNNELING: no attachment is created.
        var preview = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_18"), 4, 500f, 0f, 0, 0, true, host, true);
        Assert.Equal(DiggerComponent.StateCutscene, preview.State);
        Assert.False(DiggerComponent.HasAttachedTunnelParticle(preview));
    }

    // ---------------------------------------------------------------- Round8 review3 Digger regressions

    [Fact]
    public void Digger_GroundShadowData_UsesSourceDiggerBranch_ForwardAndBackwards()
    {
        var c = Catalog.Get("Z_18");
        Assert.Equal(2f, c.Shadow!.OffsetX);
        Assert.Equal(-1f, c.Shadow.BackwardsOffsetX);
        Assert.Equal(105f, c.Shadow.OffsetY);
        Assert.Equal(15f, c.VisualRootOffsetX);
        Assert.Equal(-8f, c.VisualRootOffsetY);

        var host = new TestHost(0x180Bu);
        var z = Spawn(host, "Z_18", 300f, 0f, 1, 0, 1);
        z.Altitude = 0f;

        // TUNNELING(32)/PAUSE(34)/RISE_WITHOUT_AXE(35)/WALKING_WITHOUT_AXE(38) are not backwards:
        // DrawShadow 9452-9462 Digger forward aShadowOffsetX +=17, aShadowOffsetY +=5 => +92+5:
        // world (X+17, Y+97).
        foreach (var st in new[] { DiggerComponent.StateTunneling, DiggerComponent.StatePauseWithoutAxe,
                     DiggerComponent.StateRiseWithoutAxe, DiggerComponent.StateWalkingWithoutAxe })
        {
            z.State = st;
            Assert.False(ZombieAttackRules.IsWalkingBackwards(z), "forward state " + st);
            Assert.Equal(z.X + 17f, c.GroundShadowWorldX(z.X, ZombieAttackRules.IsWalkingBackwards(z)), 3);
            Assert.Equal(z.Y + 97f, c.GroundShadowWorldY(z.Y), 3);
        }
        // RISING/STUNNED/WALKING(33/36/37) are IsWalkingBackwards: backwards aShadowOffsetX +=14.
        foreach (var st in new[] { DiggerComponent.StateRising, DiggerComponent.StateStunned, DiggerComponent.StateWalking })
        {
            z.State = st;
            Assert.True(ZombieAttackRules.IsWalkingBackwards(z), "backwards state " + st);
            Assert.Equal(z.X + 14f, c.GroundShadowWorldX(z.X, ZombieAttackRules.IsWalkingBackwards(z)), 3);
            Assert.Equal(z.Y + 97f, c.GroundShadowWorldY(z.Y), 3);
        }
        // A mind-controlled TUNNELING Digger also takes the backward shadow branch.
        Assert.True(ActorSimulation.StartMindControlled(z, host));
        z.State = DiggerComponent.StateTunneling;
        Assert.Equal(z.X + 14f, c.GroundShadowWorldX(z.X, ZombieAttackRules.IsWalkingBackwards(z)), 3);
    }

    [Fact]
    public void Digger_Dying_KeepsTunnelAttachment_AndBackwardsHasObject_UntilRemoval()
    {
        var host = new TestHost(0x180Cu);
        var z = Spawn(host, "Z_18", 500f, 0f, 2, 0, 1);
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(z));
        Assert.True(ActorSimulation.ApplyDamage(z, 100000, DamageKind.Normal, host));
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.False(z.IsAlive);
        Assert.True(z.HasObject);

        // Source 5094-5103: Digger DYING returns mHasObject (true), so IsWalkingBackwards
        // stays true. R3-03: the tunnel particle attachment does not detach at Dying start;
        // AttachmentDie runs in DieNoLoot at death-timeline end.
        Assert.True(ZombieAttackRules.IsWalkingBackwards(z));
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(z));
        var guard = 0;
        while (!z.RemoveRequested && guard++ < 600) Step(host, z);
        Assert.True(z.RemoveRequested);
        Assert.True(guard < 600);
        Assert.False(DiggerComponent.HasAttachedTunnelParticle(z));

        // mHasObject=false (DiggerLoseAxe) makes the DYING Digger's backwards branch false.
        var noAxe = Spawn(host, "Z_18", 500f, 0f, 3, 0, 2);
        Assert.True(noAxe.GetComponent<DiggerComponent>()!.TryLoseAxeForMagnet(noAxe, host));
        Assert.False(noAxe.HasObject);
        Assert.False(ZombieAttackRules.IsWalkingBackwards(noAxe));
        Assert.True(ActorSimulation.ApplyDamage(noAxe, 100000, DamageKind.Normal, host));
        Assert.Equal(ActorPhase.Dying, noAxe.Phase);
        Assert.False(ZombieAttackRules.IsWalkingBackwards(noAxe));
        Assert.False(DiggerComponent.HasAttachedTunnelParticle(noAxe)); // PAUSE already detached

        // Immediate DieWithLoot (RemoveRequested set at once) still clears the helper flag
        // for another TUNNELING Digger in the same tick.
        var immediate = Spawn(host, "Z_18", 500f, 0f, 4, 0, 3);
        Assert.True(DiggerComponent.HasAttachedTunnelParticle(immediate));
        Assert.True(ActorSimulation.DieWithLoot(immediate, host));
        Assert.True(immediate.RemoveRequested);
        Assert.False(DiggerComponent.HasAttachedTunnelParticle(immediate));
    }

    [Fact]
    public void BackwardsBoardEdgeExit_UsesDieNoLoot_NoLootRequestOrRng_ForMindControlAndDigger()
    {
        // Source Zombie::CheckForBoardEdge 4544-4550: ALL IsWalkingBackwards() at X>850 call
        // DieNoLoot (never DieWithLoot -> no DropLoot request and no loot RNG).
        var host = new TestHost(0x180Du);
        var mc = Spawn(host, "Z_01", 851f, 0f, 0, 0, 1);
        Assert.True(ActorSimulation.StartMindControlled(mc, host));
        mc.GroanCounter = int.MaxValue;
        var rngBefore = host.Rng.StateHash();
        var lootBefore = host.LootRequests.Count;
        host.Advance();
        ActorSimulation.Step(mc, host);
        Assert.True(mc.RemoveRequested);
        Assert.False(mc.IsAlive);
        Assert.Equal(lootBefore, host.LootRequests.Count);
        Assert.Equal(rngBefore, host.Rng.StateHash());
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == mc.Handle);

        // Walking Digger (IsWalkingBackwards 33/36/37) is also DieNoLoot at X>850.
        var host2 = new TestHost(0x180Eu);
        var dig = Spawn(host2, "Z_18", 851f, 0f, 1, 0, 2);
        dig.State = DiggerComponent.StateWalking;
        dig.Underground = false;
        dig.OffGroundOnly = false;
        dig.HideGroundShadow = false;
        dig.ComponentOwnsWalk = false;
        dig.WalkReverse = true;
        dig.Speed = 0.12f;
        dig.GroanCounter = int.MaxValue;
        var rng2 = host2.Rng.StateHash();
        var loot2 = host2.LootRequests.Count;
        host2.Advance();
        ActorSimulation.Step(dig, host2);
        Assert.True(dig.RemoveRequested);
        Assert.False(dig.IsAlive);
        Assert.Equal(loot2, host2.LootRequests.Count);
        Assert.Equal(rng2, host2.Rng.StateHash());
    }
}
