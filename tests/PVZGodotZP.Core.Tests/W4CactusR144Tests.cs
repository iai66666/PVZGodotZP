using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r144 W4 P_27 CACTUS original-evidence tests. All numbers cite PvZ-Portable
/// Plant.cpp / Projectile.cpp / PvzpLib Reanimator.cpp and are recorded in
/// work/w4-research/cards/CACTUS_R141.md + docs/CACTUS_R141.md.</summary>
public class W4CactusR144Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private sealed class CactusHost : NullActorHost, IActorHost
    {
        public CactusHost(uint seed) : base(seed) { }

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

        /// <summary>r144: Cactus Plant::Fire sets the projectile's flags per shot (4680); the
        /// generic NullActorHost ProjectileRequest record has no flags column, so record the
        /// 6-arg IActorHost request overload here and forward the spawn to the old recorder.</summary>
        public readonly List<DamageRangeFlags> SpawnRangeFlags = new();
        // Explicit interface implementation: the r144 6-arg overload is a default interface member,
        // and only an explicit implementation is dispatched through IActorHost reliably.
        void IActorHost.SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction, DamageRangeFlags rangeFlags)
        {
            SpawnRangeFlags.Add(rangeFlags);
            base.SpawnProjectileRequest(owner, projectile, x, y, row, direction);
        }
    }

    private static ActorInstance SpawnPlant(CactusHost host, float x, float y, int row, int col, long handle = 1)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get("P_27"), handle, x, y, row, col, true, host);
        host.Plants.Add(actor);
        return actor;
    }

    private static ActorInstance SpawnZombie(CactusHost host, float x, int row, long handle)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_01"), handle, x, 0f, row, 0, true, host);
        host.Zombies.Add(actor);
        return actor;
    }

    private static void Step(CactusHost host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void Data_Cactus_ImplementedWithSourceFieldsOriginalReanimAndAlmanacCard()
    {
        var c = Catalog.Get("P_27");
        Assert.Equal(ActorImplementationStatus.Implemented, c.Status);
        Assert.Equal("CACTUS", c.LegacyId);
        Assert.Equal(26, c.LegacyIndex);
        Assert.Equal(300, c.Health);
        Assert.Equal(20, c.Damage);
        Assert.Equal(150, c.AttackInterval);
        Assert.Equal("SPIKE", c.Projectile);
        Assert.Equal(new[] { "health", "cactus" }, c.Components.Select(x => x.Type).ToArray());
        Assert.False(c.HasComponent("shooter"));
        Assert.Null(c.Muzzle);
        Assert.False(c.Nocturnal);
        Assert.Null(c.PlantSleep);
        var plant = Data.GetPlant("CACTUS");
        Assert.Equal(125, plant.Cost);
        Assert.Equal(750, plant.RechargeTicks);
        Assert.Equal(26, plant.SeedIndex);

        // Plant.cpp 786-813 / 3248 / 3284-3288 / 3411-3413 / 4635-4647: LOW uses the generic
        // body anim_shooting branch (18f), fires at counter==1 (ShotTick 34) with SECONDARY=1.
        var low = c.Shoot!;
        Assert.Equal("body", low.Layer);
        Assert.Equal("anim_shooting", low.Animation);
        Assert.Equal(20, low.StartFrame);
        Assert.Equal(37, low.EndFrame);
        Assert.Equal(18, low.FrameCount);
        Assert.Equal(35f, low.Rate);
        Assert.Equal(35, low.Counter);
        Assert.Equal(34, low.FireTick);
        Assert.Equal(70f, low.OriginX);
        Assert.Equal(23f, low.OriginY);
        Assert.Equal(string.Empty, low.FireParticle);

        // Plant.cpp 771-775 / 4637-4641: HIGH uses anim_shootinghigh (14f), counter 23, origin +93,-50.
        var spec = c.Cactus!;
        var high = spec.HighShoot;
        Assert.Equal("body", high.Layer);
        Assert.Equal("anim_shootinghigh", high.Animation);
        Assert.Equal(68, high.StartFrame);
        Assert.Equal(81, high.EndFrame);
        Assert.Equal(14, high.FrameCount);
        Assert.Equal(35f, high.Rate);
        Assert.Equal(23, high.Counter);
        Assert.Equal(22, high.FireTick);
        Assert.Equal(93f, high.OriginX);
        Assert.Equal(-50f, high.OriginY);
        Assert.Equal(string.Empty, high.FireParticle);
        Assert.Equal(1, spec.LowDamageRangeFlags); // 609-610 SECONDARY
        Assert.Equal(2, spec.HighDamageRangeFlags); // 609-610 PRIMARY
        Assert.Equal(60f, spec.AttackOffsetX); // 5187 default GetPlantAttackRect mX+60
        Assert.Equal(800f, spec.AttackWidth);
        Assert.Equal("anim_rise", spec.RiseAnimation);
        Assert.Equal(15, spec.RiseFrames);
        Assert.Equal("anim_idlehigh", spec.HighIdleAnimation);
        Assert.Equal(15, spec.HighIdleFrames);
        Assert.Equal("anim_lower", spec.LowerAnimation);
        Assert.Equal(13, spec.LowerFrames);
        Assert.Equal(12f, spec.TransitionRateFps);
        Assert.Equal(20, spec.BlendTicks);
        Assert.Equal("plantgrow", spec.RiseCue);
        Assert.Equal(15, spec.LaunchResetJitter);
        Assert.Equal(125, spec.RiseTicks); // Cactus.json anim_rise 15 frames @ 12 fps
        Assert.Equal(109, spec.LowerTicks); // anim_lower 13 frames @ 12 fps
        Assert.True(FoleyCueTable.TryGet("plantgrow", out var grow) && grow.FoleyType == 63); // FOLEY_PLANTGROW 0x3F

        // Cactus.json: fps 12, 22 tracks, animations anim_idle 5..19, anim_rise 38..52,
        // anim_idlehigh 53..67, anim_shootinghigh 68..81, anim_lower 82..94, anim_blink 0..4.
        Assert.Equal("Cactus", c.Reanim!.Body);
        Assert.Equal("anim_idle", c.Reanim.BodyIdle);
        Assert.Empty(c.Reanim.HiddenTracks);
        Assert.Equal(10f, c.BodyRate!.InitialMinFps);
        Assert.Equal(15f, c.BodyRate.InitialMaxFps);
        Assert.Null(c.BodyRate.OverrideMinFps);
        Assert.Equal(0f, c.BodyRate.FixedFps);
        var blink = c.Blink!;
        Assert.Equal(15f, blink.RateFps);
        Assert.Equal(400, blink.InitialDelayMinTicks);
        Assert.Equal(400, blink.InitialDelayJitterTicks);
        Assert.Equal(400, blink.PreRollMinTicks);
        Assert.Equal(400, blink.PreRollJitterTicks);
        Assert.Equal("anim_face", blink.AttachTrack);
        Assert.Equal("anim_eye", blink.HideTrackPrefix);
        var clip = Assert.Single(blink.Clips);
        Assert.Equal("anim_blink", clip.Animation);
        Assert.Equal(5, clip.Frames);
        Assert.Equal(0, blink.ClipRoll);
        Assert.NotNull(c.Shadow); // 3901-3905 override (-8,50), scale 1
        Assert.Equal(-8f, c.Shadow!.OffsetX);
        Assert.Equal(50f, c.Shadow.OffsetY);
        Assert.Equal(1f, c.Shadow.ScaleX);
        Assert.Equal(1f, c.Shadow.ScaleY);
        Assert.Equal(0, c.Shadow.ZIndex);
        Assert.Equal("actor", c.Shadow.Layer);
        Assert.Equal(0f, c.PlantDrawHeightOffset);

        // Source SPIKE projectile data (Projectile.cpp 48/718-721/999-1001/1189-1192).
        var spike = Catalog.GetProjectile("SPIKE");
        Assert.Equal(20, spike.Damage);
        Assert.Equal(3.33f, spike.Speed, 3);
        Assert.Equal(ProjectileFamily.Spike, spike.Family);
        Assert.Equal(ProjectileMotionKind.Straight, spike.Motion);
        Assert.Equal("images/ProjectileCactus.png", spike.Image);
        Assert.Equal(new[] { "shoot" }, spike.FireCues.ToArray());
        Assert.Equal(0, spike.MaxAgeTicks);
        Assert.Equal(0, spike.ChillTicks);
        Assert.Equal(string.Empty, spike.TrailParticle);

        // Pre-existing almanac / card art data stays usable after dataOnly->Implemented.
        var almanac = AlmanacCatalog.LoadEmbedded().Plants.Single(p => p.Id == "CACTUS");
        Assert.Equal("Cactus", almanac.Reanim);
        Assert.Equal("anim_idle", almanac.CacheAnim);
        Assert.Equal(125, almanac.Cost);
        Assert.Equal(750, almanac.RechargeTicks);
        Assert.NotNull(almanac.LiveShadowGeometry);
        Assert.Equal(-8f, almanac.LiveShadowGeometry!.OffsetX);
        Assert.Equal(50f, almanac.LiveShadowGeometry.OffsetY);
        var cards = CardCatalog.LoadEmbedded(Data);
        Assert.True(cards.Contains("CACTUS"));
    }

    [Fact]
    public void FlyingTargetFlags_AreGenericActorState_NotAnActorOrLevelName()
    {
        // Zombie.cpp 8175-8180: FLYING bit reaches IsFlying() targets; GROUND-only flags (1) do not.
        Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.Ground, false, true));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.Flying, false, true));
        Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.Flying, false, false));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.All, false, true));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.Ground | DamageRangeFlags.Flying, false, true));
        // Existing non-flying masks keep their pre-r144 behaviour exactly (legacy tests depend on this).
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, DamageRangeFlags.Submerged, false, false));
        Assert.True(CombatEligibility.EffectedByDamage(ActorPhase.Walking, false, (DamageRangeFlags)9, false, false));
        Assert.False(CombatEligibility.EffectedByDamage(ActorPhase.Vaulting, false, DamageRangeFlags.Ground, false, true));

        var host = new CactusHost(0x14410u);
        var z = SpawnZombie(host, 220f, 2, 2);
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        z.Flying = true;
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Flying));
        Assert.False(CombatEligibility.EffectedByDamage(z, (DamageRangeFlags)9));
        // The scene bridge's ActorSnapshot forwards the same flag; covered by R144CactusProbe.
    }

    [Fact]
    public void Spawn_LowState_RollsBodyBlinkAndLaunchCounterOnlyInPlay_NotForPreview()
    {
        const uint seed = 0x14411u;
        var host = new CactusHost(seed);
        var reference = new Mt19937(seed);
        var expectedRate = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedLaunch = reference.NextBelow(151);
        var c = SpawnPlant(host, 100f, 300f, 2, 1);
        Assert.Equal(30, c.State); // Plant.cpp 434-436 STATE_CACTUS_LOW
        Assert.Equal(0, c.StateTimer);
        Assert.InRange(c.PlantInitializeRateFps, 10f, 15f);
        Assert.True(MathF.Abs(c.PlantInitializeRateFps - expectedRate) < 0.0001f);
        Assert.Equal(c.PlantInitializeRateFps, c.BodyAnimationRateFps);
        Assert.Equal(expectedBlink, c.PlantBlink!.Countdown);
        Assert.Equal(expectedLaunch, c.AttackCooldown);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        Assert.False(c.ShotActive);
        Assert.Null(c.ActiveShoot);

        // Preview (seed packet/almanac): not a PlantInitialize Plant object; zero RNG tokens.
        var previewHost = new CactusHost(0x14412u);
        var previewRng = previewHost.Rng.StateHash();
        var preview = ActorSimulation.Spawn(Catalog, Catalog.Get("P_27"), 9, 100f, 300f, 2, 1, true, previewHost, isPreview: true);
        Assert.True(preview.IsPreview);
        Assert.Equal(30, preview.State);
        Assert.Equal(0, preview.AttackCooldown);
        Assert.Null(preview.PlantBlink);
        Assert.Equal(0f, preview.PlantInitializeRateFps);
        Assert.Equal(previewRng, previewHost.Rng.StateHash());
        previewHost.Advance();
        ActorSimulation.Step(preview, previewHost);
        Assert.False(preview.ShotActive);
        Assert.Empty(previewHost.Projectiles);
        Assert.Equal(previewRng, previewHost.Rng.StateHash());
        _ = expectedRate;
    }

    [Fact]
    public void LowState_FiresGroundOnlySpikeAtCounter1_HoldsClipToLoopEnd_ThenIdleRestore()
    {
        var host = new CactusHost(0x14413u);
        var c = SpawnPlant(host, 100f, 300f, 2, 1);
        var ground = SpawnZombie(host, 220f, 2, 2);
        c.AttackCooldown = 1;
        var before = host.Rng.Clone();
        Step(host, c);
        Assert.Equal(30, c.State);
        Assert.True(c.ShotActive);
        Assert.Equal(0, c.ShotTick);
        Assert.Equal("anim_shooting", c.ActiveShoot!.Animation);
        Assert.Equal(35, c.ActiveShoot.Counter);
        Assert.Equal(DamageRangeFlags.Ground, c.ActiveShotRangeFlags);
        Assert.Equal(150 - before.NextBelow(15), c.AttackCooldown);
        Assert.Equal(before.StateHash(), host.Rng.StateHash()); // no other RNG draw on start
        Assert.Empty(host.Projectiles);
        Assert.Single(host.Events, e => e.Type == ActorEventType.ShotStarted);
        for (var i = 1; i <= 33; i++)
        {
            Step(host, c);
            Assert.True(c.ShotActive, "low prefire tick " + i);
            Assert.Equal(i, c.ShotTick);
            Assert.Empty(host.Projectiles);
        }
        Step(host, c); // tick 34: mShootingCounter reaches 1 -> Fire(nullptr,row,SECONDARY)
        Assert.Equal(34, c.ShotTick);
        Assert.True(c.ShotActive); // mShootingCounter stays non-zero until the 18f@35fps clip ends
        var shot = Assert.Single(host.Projectiles);
        Assert.Equal("SPIKE", shot.ProjectileId);
        Assert.Equal(c.X + 70f, shot.X, 3); // Plant.cpp 4642-4646 low origin
        Assert.Equal(c.Y + 23f, shot.Y, 3);
        Assert.Equal(2, shot.Row);
        Assert.Equal(20, shot.Damage);
        Assert.Equal(DamageRangeFlags.Ground, host.SpawnRangeFlags.Last()); // 609-610 SECONDARY=1
        Assert.Equal(1, c.ShotsFired);
        Assert.Equal(1, host.Cues.Count(x => x == "shoot"));
        Assert.Equal(0, host.Cues.Count(x => x == "plantgrow"));
        Assert.Empty(host.Events.Where(e => e.Type == ActorEventType.Particle)); // Cactus has no muzzle particle
        for (var j = 35; j <= 51; j++)
        {
            Step(host, c);
            Assert.True(c.ShotActive, "low clip tail " + j);
            Assert.Equal(j, c.ShotTick);
            Assert.Single(host.Projectiles);
            Assert.Equal(1, c.ShotsFired);
        }
        Step(host, c); // tick 52 = ceil(18/35*100) clip end; UpdateShooting restores idle
        Assert.False(c.ShotActive);
        Assert.Equal(52, c.ShotTick);
        Assert.Null(c.ActiveShoot);
        Assert.True(c.CactusIdleSnapshotPending);
        Assert.Equal(12f, c.BodyAnimationRateFps); // PlayIdleAnim(def FPS) overwrites the initial roll
        Assert.Equal(30, c.State); // no PRIMARY/flying target: stays LOW (ground zombie not seen by flags 2)
        Assert.Single(host.Projectiles);
        Assert.Equal(1, c.ShotsFired);
        Step(host, c); // next tick: still no target, clip state cleared; no extra shot
        Assert.False(c.ShotActive);
        Assert.Equal(1, c.ShotsFired);
        Assert.NotEqual(0, ground.Health); // NullActorHost only records the request; real damage is the scene host's job
    }

    [Fact]
    public void FlyingOnlyTarget_DoesNotTriggerLowShot_Rises125Ticks_HighShot23Counter_FiresAt22_Clip40()
    {
        var host = new CactusHost(0x14414u);
        var c = SpawnPlant(host, 100f, 300f, 2, 1);
        var fly = SpawnZombie(host, 220f, 2, 2);
        fly.Flying = true;
        c.AttackCooldown = 1;
        Step(host, c); // UpdateShooting (none) -> UpdateCactus (LOW sees flying -> RISING) -> UpdateShooter (no fire in RISING)
        Assert.Equal(31, c.State);
        Assert.Equal(125, c.StateTimer);
        Assert.Equal(12f, c.BodyAnimationRateFps); // PlayBodyReanim(anim_rise,...,mFPS=12) overwrites the roll
        Assert.False(c.ShotActive);
        Assert.Empty(host.Projectiles);
        Assert.Equal(1, host.Cues.Count(x => x == "plantgrow")); // FOLEY_PLANTGROW only on entering RISING
        // No ShotStarted event exists before the first high shot (the cooldown reset in RISING does not fire).
        Assert.Empty(host.Events.Where(e => e.Type == ActorEventType.ShotStarted));
        Assert.InRange(c.AttackCooldown, 136, 150); // expiry during RISING still resets and consumes Rand(15)
        for (var i = 1; i <= 124; i++)
        {
            Step(host, c);
            Assert.Equal(31, c.State);
            Assert.Equal(125 - i, c.StateTimer);
            Assert.False(c.ShotActive);
            Assert.Empty(host.Projectiles);
        }
        Step(host, c); // 125th tick after the rise start: mLoopCount>0 -> HIGH, mLaunchCounter=1 -> first high shot same tick
        Assert.Equal(32, c.State);
        Assert.Equal(0, c.StateTimer);
        Assert.True(c.ShotActive);
        Assert.Equal(0, c.ShotTick);
        Assert.Equal("anim_shootinghigh", c.ActiveShoot!.Animation);
        Assert.Equal(23, c.ActiveShoot.Counter);
        Assert.Equal(DamageRangeFlags.Flying, c.ActiveShotRangeFlags); // 609-610 PRIMARY=2
        Assert.Equal(1, c.ShotGeneration);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.ShotStarted));
        Assert.Equal(1, host.Cues.Count(x => x == "plantgrow"));
        Assert.Empty(host.Projectiles);
        for (var j = 1; j <= 21; j++)
        {
            Step(host, c);
            Assert.Equal(j, c.ShotTick);
            Assert.True(c.ShotActive);
            Assert.Equal(32, c.State);
            Assert.Empty(host.Projectiles);
        }
        Step(host, c); // tick 22: counter 23 reaches 1 -> Fire PRIMARY
        Assert.Equal(22, c.ShotTick);
        Assert.True(c.ShotActive); // clip 14f@35fps = 40 ticks, still playing
        var shot = Assert.Single(host.Projectiles);
        Assert.Equal("SPIKE", shot.ProjectileId);
        Assert.Equal(c.X + 93f, shot.X, 3); // 4637-4641 high origin
        Assert.Equal(c.Y - 50f, shot.Y, 3);
        Assert.Equal(2, shot.Row);
        Assert.Equal(20, shot.Damage);
        Assert.Equal(DamageRangeFlags.Flying, host.SpawnRangeFlags.Last());
        Assert.Equal(1, c.ShotsFired);
        Assert.Equal(1, host.Cues.Count(x => x == "shoot"));
        for (var j = 23; j <= 39; j++)
        {
            Step(host, c);
            Assert.True(c.ShotActive, "high clip tail " + j);
            Assert.Equal(j, c.ShotTick);
            Assert.Equal(32, c.State);
            Assert.Single(host.Projectiles);
        }
        Step(host, c); // tick 40 = ceil(14/35*100); HIGH -> anim_idlehigh @defFPS, target still flying: stays HIGH
        Assert.False(c.ShotActive);
        Assert.Equal(40, c.ShotTick);
        Assert.Null(c.ActiveShoot);
        Assert.Equal(32, c.State);
        Assert.True(c.CactusIdleSnapshotPending);
        Assert.Equal(12f, c.BodyAnimationRateFps);
        Assert.Equal(1, c.ShotsFired);
        // The flying zombie has landed (e.g. Balloon LandFlyer in the future): HIGH no longer has a target.
        fly.Flying = false;
        Step(host, c);
        Assert.Equal(33, c.State);
        Assert.Equal(109, c.StateTimer);
        Assert.False(c.ShotActive); // ground zombie is NOT targeted in HIGH or LOWERING
        // Cooldown expiry while LOWERING resets + draws Rand(15) but never starts a shot or touches mShootingCounter.
        host.Zombies.Clear();
        var projectilesBeforeLowering = host.Projectiles.Count; // the one HIGH request already recorded
        c.AttackCooldown = 1;
        var lowerRng = host.Rng.Clone();
        Step(host, c);
        Assert.Equal(33, c.State);
        Assert.Equal(108, c.StateTimer);
        Assert.False(c.ShotActive);
        Assert.Equal(150 - lowerRng.NextBelow(15), c.AttackCooldown);
        Assert.Equal(lowerRng.StateHash(), host.Rng.StateHash());
        for (var i = 2; i <= 108; i++)
        {
            Step(host, c);
            Assert.Equal(33, c.State);
            Assert.Equal(109 - i, c.StateTimer);
            Assert.False(c.ShotActive);
            Assert.Equal(projectilesBeforeLowering, host.Projectiles.Count);
        }
        Step(host, c); // 109th tick after LOWERING starts: loopCount>0 -> LOW + PlayIdleAnim(0.0f) blend20
        Assert.Equal(30, c.State);
        Assert.Equal(0, c.StateTimer);
        Assert.True(c.CactusIdleSnapshotPending);
        Assert.False(c.ShotActive);
        Assert.Equal(projectilesBeforeLowering, host.Projectiles.Count);
        Assert.Equal(12f, c.BodyAnimationRateFps); // after the first rise, LOW idle stays at def FPS 12, never re-rolled
        Step(host, c);
        Assert.Equal(30, c.State);
        Assert.False(c.ShotActive);
        Assert.Equal(1, host.Cues.Count(x => x == "plantgrow"));
    }

    [Fact]
    public void NoTarget_CadenceResetConsumesExactJitterToken_NoShotsAndNoExtraRng()
    {
        var host = new CactusHost(0x14415u);
        var c = SpawnPlant(host, 100f, 300f, 2, 1);
        c.AttackCooldown = 1;
        var before = host.Rng.Clone();
        Step(host, c);
        var firstReset = 150 - before.NextBelow(15);
        Assert.Equal(firstReset, c.AttackCooldown);
        Assert.Equal(before.StateHash(), host.Rng.StateHash());
        Assert.False(c.ShotActive);
        Assert.Empty(host.Projectiles);
        Assert.Equal(30, c.State);
        var quiet = host.Rng.Clone();
        for (var i = 1; i < firstReset; i++)
        {
            Step(host, c);
            Assert.Equal(firstReset - i, c.AttackCooldown);
            Assert.Equal(quiet.StateHash(), host.Rng.StateHash());
            Assert.False(c.ShotActive);
        }
        var secondBefore = host.Rng.Clone();
        Step(host, c); // counter reaches 0: reset = 150 - Rand(15); still no target -> no FindTargetAndFire animation
        Assert.Equal(150 - secondBefore.NextBelow(15), c.AttackCooldown);
        Assert.Equal(secondBefore.StateHash(), host.Rng.StateHash());
        Assert.False(c.ShotActive);
        Assert.Empty(host.Projectiles);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ShotStarted);
    }

    [Fact]
    public void Blink_BlockedInRisingHighLowering_AfterPreRoll_LowStateStartsOriginalAnimBlink()
    {
        var host = new CactusHost(0x14416u);
        var c = SpawnPlant(host, 100f, 300f, 2, 1);
        c.AttackCooldown = 1_000_000;
        var fly = SpawnZombie(host, 220f, 2, 2);
        fly.Flying = true; // keeps HIGH from transitioning to LOWERING during the one-tick checks
        foreach (var state in new[] { 31, 32, 33 })
        {
            c.State = state;
            c.StateTimer = 50; 
            c.PlantBlink!.Countdown = 1;
            var before = host.Rng.Clone();
            var expected = 400 + before.NextBelow(400);
            Step(host, c);
            Assert.False(c.PlantBlink.Active, "state " + state + " must block blink clip attach");
            Assert.Equal(expected, c.PlantBlink.Countdown);
            Assert.Equal(before.StateHash(), host.Rng.StateHash());
            Assert.Equal(0, c.PlantBlink.StartedBlinks);
        }
        // LOW: no target / no shot -> plain anim_blink (5 frames on anim_face) starts with only the pre-roll draw.
        host.Zombies.Clear();
        c.State = 30;
        c.StateTimer = 0;
        c.PlantBlink.Countdown = 1;
        var lowBefore = host.Rng.Clone();
        var lowExpected = 400 + lowBefore.NextBelow(400);
        Step(host, c);
        Assert.True(c.PlantBlink.Active);
        Assert.Equal("anim_blink", c.PlantBlink.ActiveAnimation);
        Assert.Equal(5, c.PlantBlink.ActiveFrames);
        Assert.Equal(lowExpected, c.PlantBlink.Countdown);
        Assert.Equal(lowBefore.StateHash(), host.Rng.StateHash());
        Assert.Equal(1, c.PlantBlink.StartedBlinks);
        // A shot clip (mShootingCounter != 0) also blocks blink attach: ShotActive is already in the
        // generic PlantBlinkRules blocked expression; verify it with a real low shot.
        c.AttackCooldown = 1;
        c.PlantBlink.Countdown = 1_000_000;
        var g = SpawnZombie(host, 220f, 2, 3);
        _ = g;
        Step(host, c);
        Assert.True(c.ShotActive);
        c.PlantBlink.EndBlink(); // clear the still-running low blink overlay before isolating the shot block
        c.PlantBlink.Countdown = 1;
        var shotBefore = host.Rng.Clone();
        var shotPreRoll = 400 + shotBefore.NextBelow(400);
        Step(host, c);
        Assert.False(c.PlantBlink.Active);
        Assert.Equal(shotPreRoll, c.PlantBlink.Countdown);
        Assert.Equal(shotBefore.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void SpikeProjectile_GeometryFlagsSplatAndTorchwoodOptOut_AreSourceDataDriven()
    {
        var def = Catalog.GetProjectile("SPIKE");
        var p = BattleProjectile.Create(1, def, 300f, 200f, 2, def.Speed, def.Damage, 267f, false, DamageRangeFlags.Flying);
        Assert.IsType<SpikeProjectile>(p);
        Assert.Equal(ProjectileMotionKind.Straight, p.Motion);
        Assert.Equal(25, p.CollisionLeftExtend); // Projectile.cpp 1189-1192: Rect(mX-25,mY,65,40)
        Assert.False(p.CanConvertAtTorchwood); // only PEA/SNOW_PEA at Projectile.cpp 198-204
        Assert.Equal(ProjectileSplatKind.None, p.SplatKind); // DoImpact has no SPIKE case (849-909)
        Assert.True(p.HasGroundShadow); // default DrawShadow path 1075-1152, not Puff/Spore
        Assert.False(p.SuppressHitTest); // 301 only PEA/STAR have the shadow-delta hit-test skip
        Assert.Equal(DamageRangeFlags.Flying, p.RangeFlags);

        // Projectile rect = [X-25, X+40]; zombie body = [zX+36, zX+78] (inclusive touch counts).
        // Right-edge touch: X+40 == zX+36 -> zX == X+4.
        Assert.True(p.OverlapsZombieBody(304f));
        Assert.False(p.OverlapsZombieBody(304.01f));
        // Left-edge touch: X-25 == zX+78 -> zX == X-103.
        Assert.True(p.OverlapsZombieBody(197f));
        Assert.False(p.OverlapsZombieBody(196.99f));
    }

    [Fact]
    public void DamageAndShovel_UseGenericPlantPipeline_DoNotResetPostureAndNeverResurrectShots()
    {
        // Non-lethal damage leaves the two-posture state/counters untouched (Cactus has no TakeDamage override).
        var host = new CactusHost(0x14417u);
        var c = SpawnPlant(host, 100f, 300f, 2, 1);
        c.State = 32;
        c.AttackCooldown = 77;
        c.PlantBlink!.Countdown = 321;
        Assert.False(ActorSimulation.ApplyDamage(c, 100, DamageKind.Normal, host)); // returns "died"
        Assert.Equal(200, c.Health);
        Assert.True(c.IsAlive);
        Assert.Equal(32, c.State);
        Assert.Equal(77, c.AttackCooldown);
        Assert.Equal(321, c.PlantBlink.Countdown);
        Assert.Equal(0, c.PlantBlink.StartedBlinks);
        Assert.False(c.ShotActive);

        // Lethal normal damage, eaten and shovel all use Plant::Die -> immediate RemoveRequested in the
        // generic pipeline; the cactus component has no own death state or death animation.
        foreach (var (kind, amount) in new[] { (DamageKind.Normal, 300), (DamageKind.Eaten, 300), (DamageKind.Shovel, 1_000_000) })
        {
            var h = new CactusHost(0x14418u + (uint)kind);
            var actor = SpawnPlant(h, 100f, 300f, 2, 1);
            actor.AttackCooldown = 1;
            Assert.True(ActorSimulation.ApplyDamage(actor, amount, kind, h));
            Assert.False(actor.IsAlive);
            Assert.True(actor.RemoveRequested);
            Assert.False(actor.ShotActive);
            Assert.Equal(0, actor.ShotsFired);
            h.Advance();
            ActorSimulation.Step(actor, h); // dead actor: no UpdateShooting/UpdateCactus/UpdateShooter, no shot
            Assert.False(actor.ShotActive);
            Assert.Equal(0, actor.ShotsFired);
            Assert.Empty(h.Projectiles);
            Assert.DoesNotContain(h.Events, e => e.Type == ActorEventType.ShotStarted);
        }
    }
}
