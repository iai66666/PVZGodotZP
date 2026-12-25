using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r116 world-3 step 3 (3-3): P19 THREEPEATER cross-row fire + Z_12 SNORKEL pool state
/// machine pure 100Hz tests and the 3-3 v3 migration data assertions. The real-window
/// LevelScene probe is R116World3SnorkelProbe.</summary>
public class World3SnorkelR116Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly DamageRangeFlags Ground = DamageRangeFlags.Ground;

    private sealed class SimHost : IActorHost
    {
        public SimHost(uint seed = 1u, TerrainKind terrain = TerrainKind.Pool)
        {
            Rng = new Mt19937(seed);
            Terrain = terrain;
        }
        public Mt19937 Rng { get; }
        public TerrainKind Terrain { get; set; }
        public int Tick { get; private set; }
        public bool IsNight => false;
        public int RowCount => 6;
        public bool IsWaterRow(int row) => BoardGeometry.IsWaterRow(Terrain, row);
        public float GetRowY(int row) => BoardGeometry.GridToPixelY(0, row, Terrain) - 40f;
        public int GetGridPixelX(int column) => BoardGeometry.GridToPixelX(column);
        public int GetGridPixelY(int column, int row) => BoardGeometry.GridToPixelY(column, row, Terrain);
        public List<ActorInstance> Zombies { get; } = new();
        public List<ActorInstance> Plants { get; } = new();
        public int ZombiesOnScreenCount => Zombies.Count;
        public IReadOnlyList<ActorInstance> ZombieInstances => Zombies;
        public List<(long Owner, string ProjectileId, float X, float Y, int Row, float VelocityX)> Projectiles { get; } = new();
        public List<(ActorInstance Source, ActorTarget Target, int Damage, DamageKind Kind)> Damages { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public List<(float X, float Y, int ZIndex, float ScaleX, float ScaleY)> SplashRequests { get; } = new();
        public void SplashRequest(float x, float y, int zIndex, float scaleX, float scaleY) =>
            SplashRequests.Add((x, y, zIndex, scaleX, scaleY));
        public List<(long Handle, ZombieLootReason Reason)> LootRequests { get; } = new();
        public void ZombieLootRequested(ActorInstance actor, ZombieLootReason reason) => LootRequests.Add((actor.Handle, reason));
        public void Advance() => Tick++;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var other in Plants)
            {
                if (!other.IsPlant || !other.IsAlive || other.Row != actor.Row) continue;
                if (!ZombieAttackRules.OverlapsPlantForTarget(actor, other.X)) continue;
                if (best is null || other.X > best.X) best = other;
            }
            if (best is null) return false;
            target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
                best.Definition, best.CanBeEaten, best.Sleeping);
            return true;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction) => Projectiles.Add((owner.Handle, projectile.Id, x, y, row, direction * projectile.Speed));
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            Damages.Add((source, target, damage, kind));
            var victim = Plants.FirstOrDefault(p => p.Handle == target.Handle) ?? Zombies.FirstOrDefault(z => z.Handle == target.Handle);
            if (victim is not null)
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    private static ActorInstance SpawnPlant(SimHost host, string id, int column, int row, long handle = 100)
    {
        var catalog = Catalog;
        var p = ActorSimulation.Spawn(catalog, catalog.Get(id), handle, host.GetGridPixelX(column),
            host.GetGridPixelY(column, row), row, column, true, host);
        host.Plants.Add(p);
        return p;
    }

    private static ActorInstance SpawnSnorkel(SimHost host, float x, int row = 2, long handle = 200)
    {
        var catalog = Catalog;
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_12"), handle, x, host.GetRowY(row), row, 0, true, host);
        host.Zombies.Add(z);
        return z;
    }

    private static bool Hit(ActorInstance actor, DamageRangeFlags flags) =>
        CombatEligibility.EffectedByDamage(actor.Phase, actor.MindControlled, flags);

    private static void Step(SimHost host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    private static int AdvanceUntil(SimHost host, ActorInstance actor, Func<bool> condition, int maxTicks)
    {
        var ticks = 0;
        while (!condition() && ticks < maxTicks)
        {
            if (actor.RemoveRequested) break;
            Step(host, actor);
            ticks++;
        }
        return ticks;
    }

    // ------------------------------------------------------------------ P19 data / shooter

    [Fact]
    public void P19_IsImplemented_MultiRowThreeHeadShooterData()
    {
        var p = Catalog.Get("P_19");
        Assert.Equal("THREEPEATER", p.LegacyId);
        Assert.Equal(ActorImplementationStatus.Implemented, p.Status);
        Assert.Equal("ThreePeater", p.Reanim!.Body);
        Assert.Equal("multiHead", p.Shoot!.Layer);
        Assert.Equal(13, p.Shoot.FrameCount);
        Assert.Equal(20f, p.Shoot.Rate);
        Assert.Equal(35, p.Shoot.Counter);
        Assert.Equal(34, p.Shoot.FireTick);
        Assert.Equal(45f, p.Shoot.OriginX);
        Assert.Equal(10f, p.Shoot.OriginY);
        Assert.Null(p.Muzzle);
        Assert.Equal("health,shooter", string.Join(",", p.Components.Select(c => c.Type)));
        var s = p.Components.Single(c => c.Type == "shooter");
        Assert.True(s.GetBool("multiRow", false));
        Assert.Equal(150, s.GetInt("launchRate", -1));
        Assert.Equal(15, s.GetInt("launchResetJitter", -1));
        Assert.Equal(3f, s.GetFloat("offRowVelocityY", 0f));
        Assert.Equal(0.97f, s.GetFloat("offRowVelocityDecay", 0f));
        Assert.Equal(80f, s.GetFloat("offRowShadowOffsetY", 0f));
        Assert.Equal(new[] { 1, 0, -1 }, p.Reanim.AttachmentLayers.Select(l => l.RowOffset).ToArray());
        Assert.Equal(new[] { "anim_head1", "anim_head2", "anim_head3" }, p.Reanim.AttachmentLayers.Select(l => l.AttachTrack).ToArray());
        Assert.Equal(new[] { "anim_head_idle1", "anim_head_idle2", "anim_head_idle3" }, p.Reanim.AttachmentLayers.Select(l => l.IdleAnimation).ToArray());
        Assert.Equal(new[] { "anim_shooting1", "anim_shooting2", "anim_shooting3" }, p.Reanim.AttachmentLayers.Select(l => l.ShootAnimation).ToArray());
        // Award card keeps all three cached head animations (r116 3-2).
        Assert.Equal(new[] { "anim_head_idle1", "anim_head_idle3", "anim_head_idle2" },
            CardCatalog.LoadEmbedded(Data).Get("THREEPEATER").ExtraAnimations.ToArray());
    }

    private static void AddStaticZombie(SimHost host, string id, float x, int row, long handle)
    {
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, host.GetRowY(row), row, 0, false, host);
        z.Phase = ActorPhase.Walking;
        host.Zombies.Add(z);
    }

    [Fact]
    public void Threepeater_FiresAllServedRows_FromTheSameOrigin_WhenAnyServedRowHasTarget()
    {
        var host = new SimHost(0x33u);
        var plant = SpawnPlant(host, "P_19", 4, 2);
        AddStaticZombie(host, "Z_01", 600f, 3, 11); // only the row below has a target
        plant.AttackCooldown = 1;
        var steps = AdvanceUntil(host, plant, () => host.Projectiles.Count > 0, 260);
        Assert.True(steps <= 260);
        Assert.Equal(new[] { 3, 2, 1 }, host.Projectiles.Select(p => p.Row).ToArray());
        Assert.All(host.Projectiles, p => Assert.Equal(plant.X + 45f, p.X, 3));
        Assert.All(host.Projectiles, p => Assert.Equal(plant.Y + 10f, p.Y, 3));
        Assert.All(host.Projectiles, p => Assert.Equal("PEA", p.ProjectileId));
        Assert.All(host.Projectiles, p => Assert.Equal(3.33f, p.VelocityX, 2));
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
        // The firing tick is FireTick (Counter-1 = 34) elapsed ticks after the launch.
        Assert.Equal(34, plant.ShotTick);
        Assert.True(plant.ShotActive);
        // Head clips keep running for all 13 frames @20fps = 65 ticks after launch.
        for (var i = 0; i < 30; i++) Step(host, plant);
        Assert.True(plant.ShotActive);
        for (var i = 0; i < 3; i++) Step(host, plant);
        Assert.False(plant.ShotActive);
        Assert.Equal(3, host.Projectiles.Count);
    }

    [Fact]
    public void Threepeater_EdgeRowsCompensateOutOfBoundsLanes_AndNonAdjacentTargetsDoNotLaunch()
    {
        // r127 port-only edge-lane compensation: the original dropped an out-of-bounds head's
        // pea (row0: rows 1,0; row5: rows 5,4). Now that head's pea is mapped onto the
        // shooter's own row as a second independent straight pea, so every volley is 3 peas.
        // r135: r127b's 6-tick delay is removed again -> all three fire on the release tick:
        // row0 [1,0,0] (head1 TP, head2 straight, compensated head3 straight) and
        // row5 [5,5,4] (head1 compensated straight, head2 straight, head3 TP). The neighbour
        // pea is still the only launch trigger here. This bare SimHost has no presentation
        // mouth, so all origins keep the simulation fallback mX+45,mY+10; types/RNG/mouth
        // origins and detailed timing are covered by ThreepeaterEdgeR127Tests.
        var host = new SimHost(0x34u);
        var top = SpawnPlant(host, "P_19", 4, 0, 101);
        AddStaticZombie(host, "Z_01", 600f, 1, 12);
        top.AttackCooldown = 1;
        AdvanceUntil(host, top, () => host.Projectiles.Count > 0, 260);
        Assert.Equal(new[] { 1, 0, 0 }, host.Projectiles.Select(p => p.Row).ToArray());
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.All(host.Projectiles, p => Assert.Equal(3.33f, p.VelocityX, 2));
        Assert.All(host.Projectiles, p => Assert.Equal(top.X + 45f, p.X, 3));
        Assert.All(host.Projectiles, p => Assert.Equal(top.Y + 10f, p.Y, 3));
        host.Projectiles.Clear();
        host.Events.Clear();
        var bottom = SpawnPlant(host, "P_19", 4, 5, 102);
        AddStaticZombie(host, "Z_01", 600f, 4, 13);
        bottom.AttackCooldown = 1;
        AdvanceUntil(host, bottom, () => host.Projectiles.Count > 0, 260);
        Assert.Equal(new[] { 5, 5, 4 }, host.Projectiles.Select(p => p.Row).ToArray());
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        host.Projectiles.Clear();
        // A target two rows away is not served by any head: nothing launches (LaunchThreepeater gate).
        var far = SpawnPlant(host, "P_19", 2, 2, 103);
        host.Zombies.RemoveAll(z => z.Row != 4);
        far.AttackCooldown = 1;
        for (var i = 0; i < 400; i++) Step(host, far);
        Assert.Empty(host.Projectiles);
        Assert.False(far.ShotActive);
    }

    [Fact]
    public void Threepeater_Cadence_IsLaunchRateMinusRand15_AndStartsAtZeroJitter()
    {
        var host = new SimHost(0x35u);
        var plant = SpawnPlant(host, "P_19", 4, 2);
        AddStaticZombie(host, "Z_01", 600f, 2, 14);
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.True(plant.ShotActive);
        Assert.InRange(plant.AttackCooldown, 135, 150);
        // During the 65-tick shooting clip the cadence counter keeps decrementing (source UpdateShooter).
        for (var i = 0; i < 10; i++) Step(host, plant);
        Assert.InRange(plant.AttackCooldown, 125, 140);
    }

    [Fact]
    public void ThreepeaterOffRowProjectile_Motion_ShadowGate_AndTorchwoodRule()
    {
        var catalog = Catalog;
        var pea = catalog.GetProjectile("PEA");
        var above = BattleProjectile.Create(1, pea, 405f, 260f, 1, 3.33f, 20, 250f - 85f + 67f + 80f, false, Ground,
            -3f, threepeaterMotion: true);
        var p = Assert.IsType<ThreepeaterPeaProjectile>(above);
        Assert.Equal(ProjectileMotionKind.Threepeater, p.Motion);
        // r143: Plant::UpdateTorchwood matches projectile mRow only (no motion gate).
        Assert.True(p.CanConvertAtTorchwood);
        var shadowBefore = p.ShadowY;
        p.AdvanceMotion();
        Assert.Equal(405f + 3.33f, p.X, 2);
        Assert.Equal(260f - 3f, p.Y, 3);
        Assert.Equal(-3f * 0.97f, p.VelocityY, 3);
        Assert.Equal(shadowBefore - 3f * 0.97f, p.ShadowY, 3);
        // PeaAboutToHitTorchwood's collision skip requires MOTION_STRAIGHT; conversion isn't gated
        // that way, so the straight middle pea and a same-row off-row pea both convert.
        var straight = BattleProjectile.Create(2, pea, 405f, 260f, 2, 3.33f, 20, 250f + 67f, false, Ground);
        Assert.True(straight.CanConvertAtTorchwood);
        // Projectile.cpp:301 shadow-delta gate: > 90 px skips the collision test.
        var far = BattleProjectile.Create(3, pea, 405f, 260f, 1, 3.33f, 20, 400f, false, Ground, 0f, false);
        Assert.True(far.SuppressHitTest);
        Assert.False(straight.SuppressHitTest);
    }

    // ------------------------------------------------------------------ SNORKEL data / state machine

    [Fact]
    public void Z12_Snorkel_Data_Implemented_WithPoolOnlyAndSnorkelComponent()
    {
        var z = Catalog.Get("Z_12");
        Assert.Equal("SNORKEL_ZOMBIE", z.LegacyId);
        Assert.Equal(ActorImplementationStatus.Implemented, z.Status);
        Assert.True(z.PoolOnly);
        // r116 3-8: Z_15 DOLPHIN_RIDER is the other poolOnly zombie (Board::IsZombieTypePoolOnly).
        Assert.All(Catalog.Zombies.Where(o => o.Id is not ("Z_12" or "Z_15")), o => Assert.False(o.PoolOnly));
        Assert.Equal("Zombie_snorkle", z.Reanim!.Body);
        Assert.Equal(0.66f, z.SpeedMin);
        Assert.Equal(0.68f, z.SpeedMax);
        Assert.Equal("health,armor,walker,snorkel", string.Join(",", z.Components.Select(c => c.Type)));
        Assert.Equal(12f, z.Melee!.BodyLeft);
        Assert.Equal(62f, z.Melee.BodyWidth);
        Assert.Equal(-5f, z.Melee.AttackLeft);
        Assert.Equal(55f, z.Melee.AttackWidth);
        var c = z.Components.Single(x => x.Type == "snorkel");
        Assert.Equal(700f, c.GetFloat("enterPoolMinX", 0f));
        Assert.Equal(720f, c.GetFloat("enterPoolMaxX", 0f));
        Assert.Equal(0.2f, c.GetFloat("enterPoolSpeed", 0f));
        Assert.Equal(0.3f, c.GetFloat("swimSpeed", 0f));
        Assert.Equal(0.83f, c.GetFloat("splashTime", 0f));
        Assert.Equal(16f, c.GetFloat("jumpInPoolRateFps", 0f));
        Assert.Equal(12f, c.GetFloat("swimRateFps", 0f));
        Assert.Equal(24f, c.GetFloat("upToEatRateFps", 0f));
        Assert.Equal(20f, c.GetFloat("eatRateFps", 0f));
        Assert.Equal(19, c.GetInt("jumpInPoolFrames", 0));
        Assert.Equal(7, c.GetInt("swimFrames", 0));
        Assert.Equal(12, c.GetInt("upToEatFrames", 0));
        Assert.Equal(25, c.GetInt("eatFrames", 0));
        Assert.Equal(25, z.Reanim.EatFrameCount);
        Assert.NotNull(z.Death);
        Assert.Equal(14f, z.Death!.RateMin);
        Assert.Equal(14f, z.Death.RateMax);
        Assert.Equal(35, z.Death.AnimationFrames);
        Assert.Equal(string.Empty, z.Death.AlternativeAnimation);
        Assert.NotNull(z.DamageStates);
        Assert.NotNull(z.MowerSquash);
        Assert.True(ParticleCatalog.TryGet(c.GetString("splashParticle", ""), out _));
        // r116 3-9: P_24 TALL_NUT is implemented now and is still not in the 3-3 chooser.
        Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get("P_24").Status);
        Assert.DoesNotContain("TALL_NUT", Data.GetLevel(23).Definition.SeedBank.Chooser!.Pool);
    }

    [Fact]
    public void EffectedByDamage_SubmergedAndEnteringPool_UseSourceRangeBits()
    {
        static bool Hit(ActorPhase phase, DamageRangeFlags flags) =>
            CombatEligibility.EffectedByDamage(phase, false, flags);
        // Submerged Snorkel (Zombie.cpp:8163-8180): only sources with DAMAGES_SUBMERGED reach it.
        Assert.False(Hit(ActorPhase.Submerged, DamageRangeFlags.Ground));
        Assert.True(Hit(ActorPhase.Submerged, DamageRangeFlags.Submerged));
        Assert.False(Hit(ActorPhase.Submerged, DamageRangeFlags.OffGround));
        Assert.True(Hit(ActorPhase.Submerged, DamageRangeFlags.All));
        // 77 = Potato Mine (ground|submerged|dog|underground) and 13 = Squash/Melon include bit 2.
        Assert.True(Hit(ActorPhase.Submerged, (DamageRangeFlags)77));
        Assert.True(Hit(ActorPhase.Submerged, (DamageRangeFlags)13));
        Assert.False(Hit(ActorPhase.Submerged, (DamageRangeFlags)9));
        // INTO_POOL is off-ground class (Zombie.cpp:8142-8156): only OffGround reaches it.
        Assert.False(Hit(ActorPhase.EnteringPool, DamageRangeFlags.Ground));
        Assert.False(Hit(ActorPhase.EnteringPool, DamageRangeFlags.Submerged));
        Assert.True(Hit(ActorPhase.EnteringPool, DamageRangeFlags.OffGround));
        Assert.True(Hit(ActorPhase.EnteringPool, DamageRangeFlags.All));
        Assert.False(Hit(ActorPhase.EnteringPool, (DamageRangeFlags)13));
        // Ordinary walking / eating phases keep the legacy behaviour (ground reaches them).
        Assert.True(Hit(ActorPhase.Walking, DamageRangeFlags.Ground));
        Assert.True(Hit(ActorPhase.Attacking, DamageRangeFlags.Ground));
        Assert.True(Hit(ActorPhase.Attacking, DamageRangeFlags.Submerged));
    }

    [Fact]
    public void Snorkel_DiveIntoPool_Splash_ThenSwimsSubmergedAtPointThree()
    {
        var host = new SimHost(0x41u);
        var z = SpawnSnorkel(host, 732f, 2);
        Assert.InRange(z.Speed, 0.66f, 0.68f);
        var ticks = AdvanceUntil(host, z, () => z.SnorkelPhase == SnorkelPhase.IntoPool, 200);
        Assert.True(ticks < 200);
        Assert.InRange(z.X, 700f, 720.01f);
        Assert.Equal(ActorPhase.EnteringPool, z.Phase);
        Assert.Equal(0.2f, z.Speed, 3);
        Assert.False(z.InPool);
        Assert.False(Hit(z, Ground));
        Assert.True(Hit(z, DamageRangeFlags.OffGround));
        ticks = AdvanceUntil(host, z, () => z.SnorkelPhase == SnorkelPhase.WalkingInPool, 200);
        Assert.True(ticks is >= 118 and <= 125, "INTO_POOL anim_jumpinpool 19f @16fps lasts ~119 ticks");
        Assert.True(z.InPool);
        Assert.Equal(ActorPhase.Submerged, z.Phase);
        Assert.Equal(0.3f, z.Speed, 3);
        Assert.InRange(z.Altitude, 9.8f, 10.01f);
        Assert.Contains("zombie_entering_water", host.Cues);
        // r118 residual-b B-01: Zombie.cpp 1957-1959 REANIM_SPLASH at (mX-47,mY+73) 1.2x0.8 plus
        // PLANTING_POOL at (mX-10,mY+115) (the particle previously named pool_splash).
        var plantPool = host.Events.Last(e => e.Type == ActorEventType.Particle && e.Text == "planting_pool");
        Assert.NotEmpty(host.SplashRequests);
        Assert.Equal((plantPool.X - 37f, plantPool.Y - 42f, ActorRenderOrderRules.ZombieEffectZ(z), 1.2f, 0.8f), host.SplashRequests[^1]);
        Assert.False(Hit(z, Ground));
        Assert.True(Hit(z, DamageRangeFlags.Submerged));
        var x = z.X;
        for (var i = 0; i < 10; i++) Step(host, z);
        Assert.Equal(x - 3f, z.X, 2); // 0.3 px / tick
        Assert.True(z.ComponentOwnsWalk);
    }

    [Fact]
    public void Snorkel_RisesToEat_SwimsUp_BitesAndDivesBackAfterThePlantIsGone()
    {
        var host = new SimHost(0x42u);
        var plant = SpawnPlant(host, "P_01", 4, 2, 101);
        var z = SpawnSnorkel(host, 732f, 2, 201);
        var ticks = AdvanceUntil(host, z, () => z.SnorkelPhase == SnorkelPhase.UpToEat, 2500);
        Assert.True(ticks < 2500, "snorkel should reach the plant in column 4 and rise to eat");
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.True(Hit(z, Ground));
        Assert.True(z.IsEating);
        Assert.InRange(z.X, plant.X, plant.X + 56f);
        // UP_TO_EAT: 12 frames @24fps = 50 ticks, then EATING_IN_POOL.
        ticks = AdvanceUntil(host, z, () => z.SnorkelPhase == SnorkelPhase.EatingInPool, 80);
        Assert.InRange(ticks, 45, 55);
        Assert.True(z.IsEating);
        var healthBefore = plant.Health;
        for (var i = 0; i < 40; i++) Step(host, z);
        Assert.True(plant.Health < healthBefore, "the swimming snorkel must chew the plant");
        Assert.Contains(host.Damages, d => d.Target.Handle == plant.Handle && d.Damage == 4 && d.Kind == DamageKind.Eaten);
        Assert.Contains("chomp", host.Cues);
        // Keep eating until the plant dies, then go back down and resume swimming.
        ticks = AdvanceUntil(host, z, () => !plant.IsAlive, 1000);
        Assert.True(ticks < 1000);
        Assert.True(z.IsAlive);
        ticks = AdvanceUntil(host, z, () => z.SnorkelPhase == SnorkelPhase.DownFromEat, 20);
        Assert.True(ticks < 20);
        Assert.Equal(ActorPhase.Submerged, z.Phase);
        Assert.False(z.IsEating);
        ticks = AdvanceUntil(host, z, () => z.SnorkelPhase == SnorkelPhase.WalkingInPool, 80);
        Assert.InRange(ticks, 45, 55); // anim_uptoeat backwards @-24fps = 50 ticks
        Assert.Equal(0.3f, z.Speed, 3);
        var x = z.X;
        Step(host, z);
        Assert.True(z.X < x);
    }

    [Fact]
    public void Snorkel_Death_OnLandOrDivingIsImmediate_SubmergedUses14fpsDeathClip()
    {
        var host = new SimHost(0x43u);
        var land = SpawnSnorkel(host, 600f, 0, 210);
        Step(host, land);
        Assert.True(ActorSimulation.ApplyDamage(land, 100000, DamageKind.Normal, host));
        Assert.True(land.RemoveRequested);
        Assert.True(land.ImmediateBodyRemoval);
        Assert.False(land.DeathStarted);

        var diving = SpawnSnorkel(host, 732f, 2, 211);
        AdvanceUntil(host, diving, () => diving.SnorkelPhase == SnorkelPhase.IntoPool, 200);
        Assert.True(ActorSimulation.ApplyDamage(diving, 100000, DamageKind.Normal, host));
        Assert.True(diving.RemoveRequested);
        Assert.True(diving.ImmediateBodyRemoval);
        Assert.False(diving.DeathStarted);

        var pool = SpawnSnorkel(host, 732f, 2, 212);
        AdvanceUntil(host, pool, () => pool.SnorkelPhase == SnorkelPhase.WalkingInPool, 400);
        Assert.True(ActorSimulation.ApplyDamage(pool, 100000, DamageKind.Normal, host));
        Assert.False(pool.RemoveRequested);
        Assert.True(pool.DeathStarted);
        Assert.Equal(14f, pool.DeathRateFps);
        Assert.Equal("anim_death", pool.DeathAnimation);
        Assert.Equal(35, pool.Definition.Death!.FramesFor(pool.DeathAnimation));
        for (var i = 0; i < 700 && !pool.RemoveRequested; i++) Step(host, pool);
        Assert.True(pool.RemoveRequested);
    }

    [Fact]
    public void Snorkel_HeadDropWhileSwimming_DiesWithLoot_WithoutDeathClip()
    {
        var host = new SimHost(0x44u);
        var z = SpawnSnorkel(host, 732f, 2);
        AdvanceUntil(host, z, () => z.SnorkelPhase == SnorkelPhase.WalkingInPool, 400);
        Assert.False(ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host)); // 270-200=70 still alive
        Assert.True(z.IsAlive);
        Assert.True(z.HeadDropped);
        Assert.False(z.DeathStarted);
        Step(host, z);
        Assert.False(z.IsAlive);
        Assert.True(z.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, z.Phase);
        Assert.Contains(host.LootRequests, r => r.Handle == z.Handle);
    }

    [Fact]
    public void WaveRowPicker_PoolOnlyFilter_SpawnsSnorkelOnlyOnWaterRows()
    {
        var picker = new WaveRowPicker(6, new[] { 0, 1, 2, 3, 4, 5 });
        var rng = new Mt19937(0x45u);
        for (var i = 0; i < 500; i++)
        {
            var row = picker.PickWithRowFilter(rng, 10, 20, r => BoardGeometry.IsWaterRow(TerrainKind.Pool, r));
            Assert.Contains(row, new[] { 2, 3 });
        }
        // The unfiltered pick still reaches land rows (shared smooth state).
        var other = new WaveRowPicker(6, new[] { 0, 1, 2, 3, 4, 5 });
        var seen = new HashSet<int>();
        for (var i = 0; i < 200; i++) seen.Add(other.Pick(new Mt19937((uint)(i + 1)), 10, 20));
        Assert.Contains(0, seen);
        Assert.Contains(5, seen);
        // 3-3 has 6 playable rows (including water) and exactly the 3-3 allowed zombie list.
        var def = Data.GetLevel(23).Definition;
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SNORKEL_ZOMBIE" }, def.AllowedZombies.ToArray());
    }

    // ------------------------------------------------------------------ 3-3 v3 migration

    [Fact]
    public void Level33_V3Migration_KeepsOriginalPoolWavesAndReward_Only34PlusPending()
    {
        var data = Data;
        var def = data.GetLevel(23).Definition;
        Assert.Equal("3-3", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal(50, def.StartingSun);
        Assert.True(def.CoinDropEnabled);
        Assert.Equal(1800, def.FirstCountdownReplay);
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Equal(6, def.SeedBank.Chooser!.Required);
        Assert.Equal(19, def.SeedBank.Chooser.Pool.Count);
        Assert.Equal("THREEPEATER", def.SeedBank.Chooser.Pool[^1]);
        Assert.Equal("SQUASH", def.SeedBank.Chooser.Pool[^2]);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SNORKEL_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("background3.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal("background3.jpg", def.Presentation.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.True(def.Presentation.ShowShovel);
        Assert.Equal("gameover_1_2.png", def.Presentation.GameOverArt);
        Assert.Equal(8380, def.Intro!.DurationTicks);
        Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f }, def.Intro.Camera.Keyframes.Select(k => k.X).ToArray());
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_12" }, def.Intro.StreetZombies!.Types.ToArray());
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.Empty(def.Lawn.SodRows);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("3-4", def.NextLevel);
        Assert.Equal(new[] { "TANGLE_KELP" }, def.Reward!.Seeds.ToArray());
        Assert.Equal(0, def.Reward.Money);
        Assert.Equal("You got a new plant!", def.Reward.Text);
        Assert.Null(def.Graves);
        Assert.Null(def.CoinDropRule);
        Assert.Equal(20, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var points = def.Waves.Points!;
        Assert.Equal(20, points.Budgets.Count);
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 1, 4, 5, 5, 5, 6, 6, 6, 7, 4 },
            points.Budgets.Select(b => b.SpendBudget).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7 },
            points.Budgets.Select(b => b.BasePoints).ToArray());
        Assert.Equal(new[] { 9, 19 }, points.FlagWaves.ToArray());
        Assert.True(points.Budgets[9].IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" },
            points.Budgets[9].ForcedZombies.ToArray());
        Assert.Equal("SNORKEL_ZOMBIE", points.Budgets[10].IntroZombie);
        Assert.Equal(new[] { "SNORKEL_ZOMBIE" }, points.Budgets[10].ForcedZombies.ToArray());
        Assert.Equal(1, points.Budgets[10].SpendBudget);
        Assert.Equal("SNORKEL_ZOMBIE", points.Budgets[19].IntroZombie);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE", "SNORKEL_ZOMBIE" },
            points.Budgets[19].ForcedZombies.ToArray());
        Assert.Equal(new[] { "CONEHEAD_ZOMBIE" }, points.Budgets[19].MissingZombies.ToArray());
        Assert.Equal(4, points.Budgets[19].SpendBudget);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(19, plan.ChooserPoolSeedIndices.Count);
        Assert.Equal(data.GetPlant("THREEPEATER").SeedIndex, plan.ChooserPoolSeedIndices[^1]);
        Assert.Equal(6, plan.ChooserRequired);
        Assert.Equal(20, plan.Waves.WaveCount);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(data.GetZombie("SNORKEL_ZOMBIE").TypeIndex, plan.Waves.Points.Budgets[10].IntroZombieTypeIndex);
        Assert.Equal(new[] { data.GetZombie("SNORKEL_ZOMBIE").TypeIndex }, plan.Waves.Points.Budgets[10].ForcedZombieTypeIndices.ToArray());
        Assert.Equal(9, plan.Waves.Points.Budgets[19].ForcedZombieTypeIndices.Count);
        Assert.Equal(new[] { data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex }, plan.Waves.Points.Budgets[19].MissingZombieTypeIndices.ToArray());
        Assert.Equal(6, plan.Rows);
        Assert.True(LevelSceneRoute.IsImplemented("3-3", data));
        // r116 3-8: 3-1..3-8 are routed; 3-9..3-10 remain legacy pending.
        Assert.True(LevelSceneRoute.IsImplemented("3-4", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-5", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-6", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-7", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(42).Definition, data)); // R93: 5-2 opened
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(43).Definition, data)); // W5 M3: 5-3 opened
        var p510 = data.GetLevel(50).Definition;
        Assert.Equal(3, p510.SchemaVersion); Assert.NotEqual(true, p510.Capabilities?.LevelScene);
        Assert.NotNull(LevelSceneRoute.GetUnsupportedReason(p510, data));
        Assert.False(LevelSceneRoute.IsImplemented(p510, data));
        // TANGLE_KELP (P_20): implemented in r116 3-4 with the data-driven tangleKelp component.
        var kelp = Catalog.Get("P_20");
        Assert.Equal(ActorImplementationStatus.Implemented, kelp.Status);
        Assert.True(kelp.Placement?.RequiresWater == true);
        Assert.NotNull(kelp.FindComponent("tangleKelp"));
    }
}
