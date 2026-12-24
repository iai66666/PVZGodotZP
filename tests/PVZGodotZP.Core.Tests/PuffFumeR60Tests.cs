using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60 Puff/Fume contracts: attack-rectangle targeting, independent BattleProjectile classes,
/// Puff static puff1 centered age-scaled draw, MOTION_PUFF lifetime/collision/no-shadow/no-
/// torchwood capability, FumeCloud counter==15 timing + 100tick/40-particle JSON runtime,
/// per-victim damage -> splat ordering with fume last, and Puff muzzle/trail particle wiring.
/// Original evidence: PvZ-Portable Plant.cpp/Projectile.cpp/DoRowAreaDamage lines quoted in
/// work/rv-r60-src-b/REPORT.md §2; EN 1.0.0.1051 local evidence recorded there too.
/// </summary>
public class PuffFumeR60Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static ActorDefinition Plant(string id) => Catalog.Plants.Single(p => p.Id == id);
    private static ActorDefinition ZombieDef(string id) => Catalog.Zombies.Single(z => z.Id == id);

    private static ActorInstance Spawn(ActorCatalog catalog, PFHost host, string actorId, long handle,
        float x = 200f, float y = 277f, int row = 2)
    {
        host.Tick++;
        return ActorSimulation.Spawn(catalog, catalog.Get(actorId), handle, x, y, row, 2, true, host);
    }

    private static void Step(PFHost host, params ActorInstance[] actors)
    {
        host.Tick++;
        foreach (var actor in actors)
            ActorSimulation.Step(actor, host);
    }

    private static ActorInstance ManualZombie(PFHost host, long handle, float x, int row)
    {
        var z = new ActorInstance();
        z.Initialize(ZombieDef("Z_01"), handle, x, 277f - 37f + row * 100f, row, 0, true);
        host.Zombies.Add(z);
        return z;
    }

    private static BattleProjectile Create(string id, float x = 200f, float y = 300f, int row = 2,
        float velocityX = 3.33f, int damage = 20)
    {
        var definition = Catalog.GetProjectile(id);
        return BattleProjectile.Create(1, definition, x, y, row, velocityX, damage, 0f, false,
            definition.RangeFlags);
    }

    [Fact]
    public void Data_PuffSpore_IsIndependentMotion_StaticPuff1_Trail_AndThrowPlusPuffCues()
    {
        var catalog = Catalog;
        var puff = catalog.GetProjectile("PUFF");
        Assert.Equal(ProjectileMotionKind.Puff, puff.Motion);
        Assert.Equal("particles/PuffShroom_puff1.png", puff.Image);
        Assert.Equal("puff_shroom_trail", puff.TrailParticle);
        Assert.Equal(13f, puff.TrailOffsetX);
        Assert.Equal(13f, puff.TrailOffsetY);
        Assert.Equal(75, puff.MaxAgeTicks);
        Assert.Equal(20, puff.Damage);
        Assert.Equal(3.33f, puff.Speed, 3);
        // r64 D-PROJ-BOUND: every projectile uses the original WIDE_BOARD_WIDTH=800 cap.
        Assert.Equal(800f, puff.MaxX, 3);
        Assert.Equal(800f, catalog.GetProjectile("PEA").MaxX, 3);
        Assert.Equal(800f, catalog.GetProjectile("SNOW_PEA").MaxX, 3);
        // The zombie head-drop reanim is NOT the projectile visual (source-b §2.2).
        Assert.True(string.IsNullOrEmpty(puff.Reanim));
        Assert.True(string.IsNullOrEmpty(puff.Animation));
        // Plant::Fire: FOLEY_THROW always, then FOLEY_PUFF for the puff family (4550).
        Assert.Equal(new[] { "shoot", "puff" }, puff.FireCues);
        Assert.Equal(DamageRangeFlags.Ground | DamageRangeFlags.Dog, puff.RangeFlags);
        Assert.Equal(ProjectileMotionKind.Straight, catalog.GetProjectile("PEA").Motion);
        Assert.Equal(ProjectileMotionKind.Straight, catalog.GetProjectile("SNOW_PEA").Motion);

        var puffPlant = Plant("P_09");
        var shooter = puffPlant.FindComponent("shooter")!;
        Assert.Equal(60f, shooter.GetFloat("attackOffsetX", 0f));
        Assert.Equal(230f, shooter.GetFloat("attackWidth", 0f)); // GetPlantAttackRect 5182
        Assert.Equal(9, shooter.GetInt("damageRangeFlags", 0)); // damages grounds|dogs
        Assert.Equal("puff_shroom_muzzle", puffPlant.Shoot!.FireParticle);
        // R89 correction (source Plant.cpp:4668-4677): R16-era guard固化旧的 absolute 400000
        // (TopParticle) was wrong. Source uses MakeRenderOrder(LAWN_MOWER,row,1) for Puff
        // and Scaredy too; data now selects the row-relative port slot 61=MowerSlot+1.
        Assert.Equal((18f, 13f, RowBandZ.MowerSlot + 1), (puffPlant.Shoot.FireParticleOffsetX, puffPlant.Shoot.FireParticleOffsetY, puffPlant.Shoot.FireParticleRowZSlot));
        Assert.Equal(45, puffPlant.Shoot.FireParticleZIndex); // legacy absolute fallback default; row slot takes precedence
        Assert.Equal((40f, 40f), (puffPlant.Shoot.OriginX!.Value, puffPlant.Shoot.OriginY!.Value));

        var scaredy = Plant("P_14");
        Assert.Equal("puff_shroom_muzzle", scaredy.Shoot!.FireParticle);
        Assert.Equal((27f, 13f), (scaredy.Shoot.FireParticleOffsetX, scaredy.Shoot.FireParticleOffsetY));
        Assert.Equal(RowBandZ.MowerSlot + 1, scaredy.Shoot.FireParticleRowZSlot);
        Assert.Equal(800f, scaredy.FindComponent("shooter")!.GetFloat("attackWidth", 800f)); // default rect, NOT 230
        Assert.Equal(60f, scaredy.FindComponent("shooter")!.GetFloat("attackOffsetX", 60f));

        var fume = Plant("P_11");
        var area = fume.FindComponent("rowAreaAttack")!;
        Assert.Equal(60f, area.GetFloat("attackOffsetX", 0f));
        Assert.Equal(340f, area.GetFloat("attackWidth", 0f));
        Assert.Equal(9, area.GetInt("damageRangeFlags", 0));
        Assert.Equal("fume_cloud", area.GetString("cloudParticle", ""));
        Assert.Equal(35, area.GetInt("cloudTick", 0)); // mShootingCounter 50 -> 15 after 35 updates
        Assert.Equal(85f, area.GetFloat("cloudOffsetX", 0f));
        Assert.Equal(31f, area.GetFloat("cloudOffsetY", 0f));
        Assert.Equal(307000, area.GetInt("cloudParticleZIndex", 0));
    }

    [Fact]
    public void PuffProjectile_IsNotAPea_ScaleDrawGeometry_Lifetime_NoShadow_NoTorchwood()
    {
        var pea = Create("PEA");
        var snow = Create("SNOW_PEA");
        var puff = Create("PUFF", x: 200f, y: 300f);

        Assert.IsType<PeaProjectile>(pea);
        Assert.IsType<SnowPeaProjectile>(snow);
        Assert.IsAssignableFrom<PeaProjectile>(snow);
        Assert.IsType<PuffProjectile>(puff);
        Assert.IsNotAssignableFrom<PeaProjectile>(puff);
        Assert.IsNotType<PeaProjectile>(puff);
        Assert.Equal(ProjectileMotionKind.Puff, puff.Motion);
        Assert.Equal(ProjectileMotionKind.Straight, pea.Motion);
        Assert.True(pea.CanConvertAtTorchwood && snow.CanConvertAtTorchwood);
        Assert.False(puff.CanConvertAtTorchwood); // PeaAboutToHitTorchwood: straight pea/snow only
        Assert.Equal(15, pea.CollisionLeftExtend);
        Assert.Equal(15, snow.CollisionLeftExtend);
        Assert.Equal(0, puff.CollisionLeftExtend);
        Assert.True(pea.HasGroundShadow && snow.HasGroundShadow);
        Assert.False(puff.HasGroundShadow);
        Assert.Equal(ProjectileSplatKind.Puff, puff.SplatKind);
        Assert.Equal(ProjectileSplatKind.Pea, pea.SplatKind);
        Assert.Equal(ProjectileSplatKind.SnowPea, snow.SplatKind);
        Assert.Equal(1000, snow.ChillTicks);
        Assert.Equal(0.4f, snow.ChillSpeedFactor, 4);
        Assert.Equal(0, puff.ChillTicks);

        // DrawShadow: PEA +3 x1, SNOW -1 x1.3, PUFF returns early (no anchor).
        Assert.False(puff.TryGroundShadowAnchor(TerrainKind.Night, out _));
        Assert.True(pea.TryGroundShadowAnchor(TerrainKind.Night, out var peaAnchor));
        Assert.Equal(203f, peaAnchor.X, 3);
        Assert.Equal((1f, 1f), (peaAnchor.ScaleX, peaAnchor.ScaleY));
        Assert.Equal(1, peaAnchor.CelCol);
        Assert.True(snow.TryGroundShadowAnchor(TerrainKind.Night, out var snowAnchor));
        Assert.Equal(199f, snowAnchor.X, 3);
        Assert.Equal((1.3f, 1.3f), (snowAnchor.ScaleX, snowAnchor.ScaleY));

        // Projectile::Draw PUFF: 32x27 puff1 centered on (X+16, Y+13.5), scale linear age 0..30 .3→1.
        Assert.Equal(0.3f, PuffProjectile.ScaleForAge(0), 5);
        Assert.Equal(0.65f, PuffProjectile.ScaleForAge(15), 5);
        Assert.Equal(1f, PuffProjectile.ScaleForAge(30), 5);
        Assert.Equal(1f, PuffProjectile.ScaleForAge(60), 5);
        var d0 = puff.ResolveDraw(32f, 27f);
        Assert.Equal(200f + 16f - 32f * 0.3f / 2f, d0.X, 4);
        Assert.Equal(300f + 13.5f - 27f * 0.3f / 2f, d0.Y, 4);
        Assert.Equal(32f * 0.3f, d0.Width, 4);
        Assert.Equal(27f * 0.3f, d0.Height, 4);
        for (var i = 0; i < 30; i++) puff.AdvanceMotion();
        var d30 = puff.ResolveDraw(32f, 27f);
        Assert.Equal(200f + 30f * 3.33f, d30.X, 3); // scale 1: top-left == mPos
        Assert.Equal(300f, d30.Y, 3);
        Assert.Equal(32f, d30.Width, 3);
        Assert.Equal(27f, d30.Height, 3);

        // Collision: plain 40x40 at [x,x+40], no 15px pea left extend. Zombie body [zX+36,zX+78].
        var peaAt300 = Create("PEA", x: 300f); // [285,340]
        var puffAt300 = Create("PUFF", x: 300f); // [300,340]
        // zX=210 body [246,288]: only the left-extended pea rect reaches it.
        Assert.True(peaAt300.OverlapsZombieBody(210f));
        Assert.False(puffAt300.OverlapsZombieBody(210f));
        // zX=300 body [336,378]: both overlap on the right side.
        Assert.True(peaAt300.OverlapsZombieBody(300f));
        Assert.True(puffAt300.OverlapsZombieBody(300f));
        // Puff span zX in [222,304]: body right touches x at 222; body left touches x+40 at 304.
        Assert.True(puffAt300.OverlapsZombieBody(222f));
        Assert.False(puffAt300.OverlapsZombieBody(221.99f));
        Assert.True(puffAt300.OverlapsZombieBody(304f));
        Assert.False(puffAt300.OverlapsZombieBody(304.01f));
    }

    [Fact]
    public void PuffProjectile_LifetimeIs74HitTicks_AndAge75DiesBeforeCollision()
    {
        var definition = Catalog.GetProjectile("PUFF");
        var puff = BattleProjectile.Create(7, definition, 240f, 317f, 2, 3.33f, 20, 0f, false,
            definition.RangeFlags);
        var start = puff.X;
        for (var i = 0; i < 74; i++)
        {
            puff.AdvanceMotion();
            Assert.False(puff.ExpiredAfterMotion());
        }
        Assert.Equal(74, puff.AgeTicks);
        Assert.Equal(start + 74f * 3.33f, puff.X, 2);
        var lastX = puff.X;
        // Last collision window: zombie body left zX+36 <= x+40.
        Assert.True(puff.OverlapsZombieBody(lastX + 40f - 36f));
        Assert.False(puff.OverlapsZombieBody(lastX + 40f - 36f + 0.01f));
        puff.AdvanceMotion();
        Assert.Equal(75, puff.AgeTicks);
        Assert.True(puff.ExpiredAfterMotion()); // CheckForCollision dies before FindCollisionTarget
        Assert.Equal(ProjectileHitParticles.KindFor("PUFF"), puff.SplatKind);
    }

    [Fact]
    public void RangedAttackRectangle_Boundaries_Puff254_Fume364_LeftEdge_TouchVsStrict()
    {
        // Puff: Rect(mX+60, mY, 230, 80) -> [260,490] for a plant at x=200.
        var (pL, pR) = RangedAttackTargetRules.AttackSpan(200f, 60f, 230f);
        Assert.Equal((260f, 490f), (pL, pR));
        Assert.False(RangedAttackTargetRules.Qualifies(pL, pR, 182f - 0.01f));
        Assert.True(RangedAttackTargetRules.Qualifies(pL, pR, 182f)); // zX+78 == 260 touches
        Assert.True(RangedAttackTargetRules.Qualifies(pL, pR, 200f + 254f)); // zX+36 == 490
        Assert.False(RangedAttackTargetRules.Qualifies(pL, pR, 200f + 254.01f));
        // Fume: Rect(mX+60,mY,340,80) -> [260,600].
        var (fL, fR) = RangedAttackTargetRules.AttackSpan(200f, 60f, 340f);
        Assert.Equal((260f, 600f), (fL, fR));
        Assert.True(RangedAttackTargetRules.Qualifies(fL, fR, 200f + 364f));
        Assert.False(RangedAttackTargetRules.Qualifies(fL, fR, 200f + 364.01f));
        Assert.True(RangedAttackTargetRules.Qualifies(fL, fR, 182f));
        Assert.False(RangedAttackTargetRules.Qualifies(fL, fR, 181.99f));
        // Default shooter: BOARD_WIDTH 800 wide -> right edge = mX+60+800.
        var (dL, dR) = RangedAttackTargetRules.AttackSpan(200f, 60f, 800f);
        Assert.Equal((260f, 1060f), (dL, dR));
        Assert.True(RangedAttackTargetRules.Qualifies(dL, dR, 1060f - 36f));
        Assert.False(RangedAttackTargetRules.Qualifies(dL, dR, 1060f - 36f + 0.01f));
        // Zone that triggers targeting (>=0) but DoRowAreaDamage needs strict >0: the right-edge
        // zombie at zX=mX+364 overlaps by exactly 0 → Fume starts its clip but the edge zombie
        // takes no damage; one epsilon inside is hit.
        var edgeSpec = new RowAreaDamageSpec(1, 2, fL, fR, 20, DamageFlags.HitsShieldAndBody,
            DamageKind.Normal, DamageRangeFlags.Ground | DamageRangeFlags.Dog);
        Assert.False(RowAreaDamageFilter.Hits(in edgeSpec, 200f + 364f, 2));
        Assert.True(RowAreaDamageFilter.Hits(in edgeSpec, 200f + 363.99f, 2));
    }

    [Fact]
    public void ShooterAndFume_OutOfRange_NeverStartShotOrPlayCues_ThenBoundaryFires()
    {
        var catalog = Catalog;
        // --- Puff-shroom at x=200: target zombie at x=454.01 (beyond mX+254) never fires.
        var host = new PFHost(101u) { IsNight = true };
        var puff = Spawn(catalog, host, "P_09", 301);
        // P_09 PlantInitialize jitter moves mX by Rand(10)-5: use the live origin.
        var px = puff.X;
        var py = puff.Y;
        var z = ManualZombie(host, 11, px + 254.01f, 2);
        for (var i = 0; i < 600; i++) Step(host, puff);
        Assert.Equal(0, puff.ShotsFired);
        Assert.Empty(host.Projectiles);
        Assert.Empty(host.Cues);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ShotStarted);
        // Cooldown kept cycling while no target exists (never stuck at the start value).
        Assert.InRange(puff.AttackCooldown, 1, 150);

        // Exact inclusive right boundary zX = mX+254: body left = mX+290 == attack rect right.
        z.X = px + 254f;
        for (var i = 0; i < 600 && puff.ShotsFired == 0; i++) Step(host, puff);
        Assert.Equal(1, puff.ShotsFired);
        var shot = Assert.Single(host.Projectiles);
        // Puff release origin = mX+40,mY+40 (Plant::Fire 4554-4558) from shoot.originX/Y.
        Assert.Equal(("PUFF", 20, px + 40f, py + 40f, 2), (shot.ProjectileId, shot.Damage, shot.X, shot.Y, shot.Row));
        Assert.Equal(new[] { "shoot", "puff" }, host.Cues);
        // R89 correction: muzzle particle z is source MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,mRow,1)
        // = RowBandZ.At(row,MowerSlot+1); the old R16-guard expected 400000/TopParticle was wrong.
        var muzzle = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "puff_shroom_muzzle");
        Assert.Equal((RowBandZ.At(puff.Row, RowBandZ.MowerSlot + 1), px + 40f + 18f, py + 40f + 13f), (muzzle.A, muzzle.X, muzzle.Y));
        Assert.NotEqual(400000, muzzle.A);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ShotFrameReached && e.A == 28); // counter 29-1

        // --- Fume-shroom at x=200: zombie at x=564.01 (mX+364.01) never starts its clip.
        var host2 = new PFHost(202u) { IsNight = true };
        var fume = Spawn(catalog, host2, "P_11", 302);
        var fx = fume.X;
        var zf = ManualZombie(host2, 21, fx + 364.01f, 2);
        for (var i = 0; i < 600; i++) Step(host2, fume);
        Assert.Equal(0, fume.ShotsFired);
        Assert.Empty(host2.RowAreaSpecs);
        Assert.Empty(host2.Cues);
        Assert.DoesNotContain(host2.Events, e => e.Type == ActorEventType.ShotStarted);
        Assert.DoesNotContain(host2.Events, e => e.Type == ActorEventType.Particle);
        // Boundary zX = mX+364 is a targeting touch -> clip starts, but strict damage overlap 0
        // means the boundary zombie is not damaged (original >=0 target vs >0 damage).
        zf.X = fx + 364f;
        for (var i = 0; i < 600 && fume.ShotsFired == 0; i++) Step(host2, fume);
        Assert.Equal(1, fume.ShotsFired);
        var spec = Assert.Single(host2.RowAreaSpecs);
        Assert.Equal((fx + 60f, fx + 400f, 20, DamageFlags.HitsShieldAndBody, DamageRangeFlags.Ground | DamageRangeFlags.Dog),
            (spec.AttackLeft, spec.AttackRight, spec.Damage, spec.Flags, spec.RangeFlags));
        Assert.Equal(270, zf.Health); // edge-touch: targeting-only, not damaged
        Assert.Equal(new[] { "fume" }, host2.Cues); // zero hits -> no splat, still FOLEY_FUME
    }

    [Fact]
    public void FumeShroom_ShootingClip_CloudAtCounter15_Tick35_DamageAtTick49_PerHitSplatThenFume()
    {
        var catalog = Catalog;
        var host = new PFHost(4242u) { IsNight = true };
        var fume = Spawn(catalog, host, "P_11", 201);
        var z1 = ManualZombie(host, 1, 300f, 2); // body 336..378 inside 260..600
        var z2 = ManualZombie(host, 2, 420f, 2); // body 456..498 inside
        var far = ManualZombie(host, 3, 200f + 365f, 2); // body 601..643 outside
        var other = ManualZombie(host, 4, 420f, 1); // wrong row
        host.Sequence.Clear();
        var startTick = -1;
        ActorEvent cloud = default;
        var cloudTick = -1;
        var fireTick = -1;
        for (var i = 0; i < 600 && fume.ShotsFired == 0; i++)
        {
            var wasActive = fume.ShotActive;
            Step(host, fume);
            if (!wasActive && fume.ShotActive && fume.ShotsFired == 0 && startTick < 0)
                startTick = host.Tick;
            foreach (var e in host.Events.Where(e => e.Type == ActorEventType.Particle && e.Text == "fume_cloud"))
            {
                if (cloudTick < 0)
                {
                    cloud = e;
                    cloudTick = host.Tick;
                }
            }
            if (fume.ShotsFired > 0)
                fireTick = host.Tick;
        }
        Assert.True(startTick > 0);
        Assert.Equal(1, fume.ShotsFired);
        // UpdateShooting: mShootingCounter 50 -> 15 on the 35th update -> FumeCloud at (mX+85,mY+31).
        Assert.Equal(startTick + 35, cloudTick);
        Assert.Equal(("fume_cloud", RowBandZ.Particle(2), 200f + 85f, 277f + 31f), (cloud.Text, cloud.A, cloud.X, cloud.Y));
        // Fire at counter==1 = 49th update.
        Assert.Equal(startTick + 49, fireTick);
        Assert.Equal(new[] { "splat", "splat", "fume" }, host.Cues);
        // Per-victim order inside DoRowAreaDamage: dmg1, splat, dmg2, splat, then fume.
        Assert.Equal(new[] { "dmg:1", "cue:splat", "dmg:2", "cue:splat", "cue:fume" }, host.Sequence);
        Assert.Equal((250, 250, 270, 270), (z1.Health, z2.Health, far.Health, other.Health));
        var spec = Assert.Single(host.RowAreaSpecs);
        Assert.Equal((200f + 60f, 200f + 400f), (spec.AttackLeft, spec.AttackRight));
        Assert.Equal(DamageRangeFlags.Ground | DamageRangeFlags.Dog, spec.RangeFlags);
        var shotEvt = host.Events.Single(e => e.Type == ActorEventType.Shot);
        Assert.Equal((2, 20, 2), (shotEvt.A, shotEvt.B, shotEvt.C));
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ShotStarted && e.A == 50);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "fume_cloud");
    }

    [Fact]
    public void ParticleCatalog_HasFumeCloudMuzzleTrail_WithDecodedShape()
    {
        var catalog = ParticleCatalog.Default;
        Assert.True(catalog.Images.TryGetValue("IMAGE_PUFFSHROOM_PUFF1", out var puff1));
        Assert.Equal(("particles/PuffShroom_puff1.png", 1, 1), (puff1.File, puff1.Columns, puff1.Rows));
        Assert.True(catalog.Images.TryGetValue("IMAGE_PUFFSHROOM_PUFF2", out var puff2));
        Assert.Equal(("particles/PuffShroom_puff2.png", 1, 1), (puff2.File, puff2.Columns, puff2.Rows));

        Assert.True(ParticleCatalog.TryGet("fume_cloud", out var cloud));
        Assert.Equal(1, cloud.Emitters.Count);
        var ce = cloud.Emitters[0];
        Assert.Equal("IMAGE_PUFFSHROOM_PUFF1", ce.Image);
        Assert.Equal(100, ce.SystemDuration.Evaluate(0f, 0.5f), 3);
        Assert.Equal(40, ce.SpawnMaxLaunched.Evaluate(0f, 0.5f), 3);
        Assert.Equal(0f, ce.SpawnMinActive.Evaluate(0f, 0.5f), 3);
        Assert.Equal(40f, ce.SpawnMinActive.Evaluate(0.4f, 0.5f), 3);
        Assert.Equal((21f, -2f), (ce.EmitterOffsetX.Evaluate(0f, 0.5f), ce.EmitterOffsetY.Evaluate(0f, 0.5f)));
        Assert.Equal((50f, 60f), (ce.ParticleDuration.Evaluate(0f, 0f), ce.ParticleDuration.Evaluate(0f, 1f)));
        Assert.Equal((0.7f, 1.1f), (ce.ParticleScale.Evaluate(0f, 0f), ce.ParticleScale.Evaluate(0f, 1f)));
        Assert.Equal(0.9f, ce.SystemAlpha.Evaluate(0.8f, 0.5f), 3);
        Assert.Equal(0f, ce.SystemAlpha.Evaluate(1f, 0.5f), 3);
        Assert.Contains(ce.ParticleFields, f => f.FieldType == 6); // FIELD_POSITION spawn cloud drift
        Assert.Contains(ce.ParticleFields, f => f.FieldType == 9); // FIELD_SHAKE
        // position field: X 0 at t0, 20..300 at .6, 25..310 at t1
        var pos = ce.ParticleFields.First(f => f.FieldType == 6);
        Assert.Equal(20f, pos.X.Evaluate(0.6f, 0f), 2);
        Assert.Equal(300f, pos.X.Evaluate(0.6f, 1f), 2);
        Assert.Equal(25f, pos.X.Evaluate(1f, 0f), 2);
        Assert.Equal(310f, pos.X.Evaluate(1f, 1f), 2);

        Assert.True(ParticleCatalog.TryGet("puff_shroom_muzzle", out var muzzle));
        var me = Assert.Single(muzzle.Emitters);
        Assert.Equal("IMAGE_PUFFSHROOM_PUFF2", me.Image);
        Assert.Equal(0, me.EmitterTypeId); // circle
        Assert.Equal(20f, me.SystemDuration.Evaluate(0f, 0.5f), 3);
        Assert.Equal(6f, me.SpawnMinActive.Evaluate(0f, 0f), 3);
        Assert.Equal(8f, me.SpawnMinActive.Evaluate(0f, 1f), 3);
        Assert.Equal(5f, me.EmitterRadius.Evaluate(0f, 1f), 3);
        Assert.Equal(1, me.ParticleFlags & 1); // random launch spin
        Assert.Contains(me.ParticleFields, f => f.FieldType == 1);
        Assert.Contains(me.ParticleFields, f => f.FieldType == 2);
        Assert.Contains(me.ParticleFields, f => f.FieldType == 6);

        Assert.True(ParticleCatalog.TryGet("puff_shroom_trail", out var trail));
        Assert.Equal(2, trail.Emitters.Count);
        Assert.Equal("IMAGE_PUFFSHROOM_PUFF2", trail.Emitters[0].Image);
        Assert.Equal(20f, trail.Emitters[0].SpawnRate.Evaluate(0f, 0.5f), 3);
        Assert.Equal(10f, trail.Emitters[0].EmitterRadius.Evaluate(0f, 1f), 3);
        Assert.Equal(10f, trail.Emitters[0].LaunchSpeed.Evaluate(0f, 0.5f), 3);
        Assert.Equal(41, trail.Emitters[0].ParticleFlags); // random spin | system loops | random start
        Assert.Equal("FadeOut", trail.Emitters[1].Name);
        Assert.Equal(50f, trail.Emitters[1].CrossFadeDuration.Evaluate(0f, 0.5f), 3);
    }

    [Fact]
    public void FumeCloudRuntime_40Particles_100TickSystem_AtOffset()
    {
        Assert.True(ParticleCatalog.TryGet("fume_cloud", out var def));
        var state = new ParticleEffectState(def, 285f, 308f, 0xF00D1234u);
        Assert.Equal(0, state.Updates);
        Assert.Equal(0, state.TotalSpawned);
        var maxLive = 0;
        var firstParticlePosition = (X: 0f, Y: 0f);
        var firstSpawnTick = -1;
        for (var i = 0; i < 200 && !state.Finished; i++)
        {
            state.Step();
            if (state.TotalSpawned > 0 && firstSpawnTick < 0)
            {
                firstSpawnTick = i + 1;
                var items = new List<ParticleRenderItem>();
                state.FillRenderItems(items);
                if (items.Count > 0)
                    firstParticlePosition = (items[0].X, items[0].Y);
            }
            maxLive = Math.Max(maxLive, state.LiveParticleCount);
        }
        Assert.True(state.Finished);
        Assert.InRange(state.Updates, 90, 105);
        // Exactly 40 launched: spawnMinActive rises 0->40 at t=.4 and spawnMaxLaunched caps at 40.
        Assert.Equal(40, state.TotalSpawned);
        Assert.Equal(40, maxLive);
        // First particle baseline = caller (285,308) + emitterOffset (21,-2) + position-field/small Y jitter.
        // FIELD_SHAKE applies +-1px at particle t=0, so the first X is 285+21 +/- 1.
        Assert.InRange(firstParticlePosition.X, 285f + 21f - 1.01f, 285f + 21f + 1.01f);
        Assert.InRange(firstParticlePosition.Y, 308f - 2f - 5f - 6f, 308f - 2f + 5f + 6f);
    }

    [Fact]
    public void PuffTrailRuntime_AttachedThenFadeOut50_StopsSpawning()
    {
        Assert.True(ParticleCatalog.TryGet("puff_shroom_trail", out var def));
        // particles use PARTICLE_RANDOM_START_TIME: pick a seed with a visible live particle
        // (some draws start near the end of their 20 tick life and fade immediately).
        ParticleEffectState? state = null;
        var items = new List<ParticleRenderItem>();
        for (uint seed = 1; seed < 200 && state is null; seed++)
        {
            var candidate = new ParticleEffectState(def, 253f, 330f, seed);
            for (var i = 0; i < 10; i++) candidate.Step();
            items.Clear();
            candidate.FillRenderItems(items);
            if (candidate.TotalSpawned >= 2 && items.Any(it => it.Alpha > 0.05f))
                state = candidate;
        }
        Assert.NotNull(state);
        if (state is null) return;
        Assert.Equal(1, state.LiveEmitterCount); // FadeOut target emitter is not auto-created
        var spawnedAtFade = state.TotalSpawned;
        items.Clear();
        state.FillRenderItems(items);
        var alphaStart = items.Select(it => it.Alpha).DefaultIfEmpty(0f).Max();
        var centerXBefore = state.CenterX;
        var centerYBefore = state.CenterY;
        Assert.True(state.TriggerCrossFade("FadeOut"));
        // Translate moves live particles with the attached system centre.
        state.Translate(10f, -4f);
        Assert.Equal(centerXBefore + 10f, state.CenterX, 3);
        Assert.Equal(centerYBefore - 4f, state.CenterY, 3);
        var fadeSteps = 0;
        while (!state.Finished && fadeSteps < 200)
        {
            state.Step();
            fadeSteps++;
        }
        Assert.True(state.Finished);
        Assert.InRange(fadeSteps, 49, 51); // crossFadeDuration 50
        Assert.Equal(spawnedAtFade, state.TotalSpawned); // no new particles while fading
        // Alpha blend toward the FadeOut 1->0 curve: 25/50 ticks in should be visibly lower.
        ParticleEffectState? mid = null;
        for (uint seed = 1; seed < 200 && mid is null; seed++)
        {
            var candidate = new ParticleEffectState(def, 0f, 0f, seed);
            for (var i = 0; i < 10; i++) candidate.Step();
            items.Clear();
            candidate.FillRenderItems(items);
            if (candidate.TotalSpawned >= 2 && items.Any(it => it.Alpha > 0.05f))
                mid = candidate;
        }
        Assert.NotNull(mid);
        if (mid is null) return;
        items.Clear();
        mid.FillRenderItems(items);
        var midStart = items.Select(it => it.Alpha).DefaultIfEmpty(0f).Max();
        mid.TriggerCrossFade("FadeOut");
        for (var i = 0; i < 25; i++) mid.Step();
        items.Clear();
        mid.FillRenderItems(items);
        var alphaMid = items.Select(it => it.Alpha).DefaultIfEmpty(0f).Max();
        Assert.True(alphaStart > 0f);
        Assert.True(midStart > 0f);
        Assert.True(alphaMid < midStart, $"midStart={midStart} alphaMid={alphaMid} midItems={items.Count}");
    }

    [Fact]
    public void PuffTrail_FadeOutTargetEmitter_StaysActive50Ticks_EvenWithZeroLiveParticles()
    {
        Assert.True(ParticleCatalog.TryGet("puff_shroom_trail", out var def));
        ParticleEffectState? empty = null;
        for (uint seed = 1; seed < 2000 && empty is null; seed++)
        {
            var candidate = new ParticleEffectState(def, 253f, 330f, seed);
            for (var i = 0; i < 200 && !candidate.Finished && empty is null; i++)
            {
                if (candidate.LiveParticleCount == 0) empty = candidate;
                else candidate.Step();
            }
        }
        Assert.NotNull(empty);
        if (empty is null) return;
        Assert.False(empty.Finished);
        Assert.Equal(0, empty.LiveParticleCount);
        Assert.True(empty.TriggerCrossFade("FadeOut"));
        var steps = 0;
        while (!empty.Finished && steps < 200) { empty.Step(); steps++; }
        Assert.True(empty.Finished);
        Assert.InRange(steps, 49, 51); // source allocates FadeOut target emitter with systemDuration=50
        Assert.Equal(0, empty.LiveParticleCount);
    }

    [Fact]
    public void MuzzleRuntime_SpawnsMinActiveSixToEight_AndFinishesAfter20Ticks()
    {
        Assert.True(ParticleCatalog.TryGet("puff_shroom_muzzle", out var def));
        var state = new ParticleEffectState(def, 258f, 330f, 0xA11CEu);
        Assert.InRange(state.LiveParticleCount, 6, 8);
        var initial = state.LiveParticleCount;
        Assert.Equal(initial, state.TotalSpawned);
        var steps = 0;
        while (!state.Finished && steps < 100) { state.Step(); steps++; }
        Assert.True(state.Finished);
        Assert.InRange(steps, 15, 25);
        Assert.True(state.TotalSpawned >= initial);
    }

    private sealed class PFHost : IActorHost
    {
        public PFHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; }
        public List<ActorInstance> Zombies { get; } = new();
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<RowAreaDamageSpec> RowAreaSpecs { get; } = new();
        public List<string> Cues { get; } = new();
        public List<string> Sequence { get; } = new();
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

        /// <summary>Same pure semantics as ActorSceneBridge.TryGetZombieTargetInAttackSpan.</summary>
        public bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
            DamageRangeFlags rangeFlags, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var z in Zombies)
            {
                if (!z.IsAlive || z.Row != actor.Row)
                    continue;
                if (!CombatEligibility.EffectedByDamage(z.Phase, z.MindControlled, rangeFlags))
                    continue;
                if (!RangedAttackTargetRules.Qualifies(attackLeft, attackRight, z.X,
                        ZombieBodySpan.From(z.Definition)))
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
            return false;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id,
                projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage, x, y, row, direction));

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }

        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }

        public int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec)
        {
            RowAreaSpecs.Add(spec);
            var hits = 0;
            foreach (var z in Zombies)
            {
                if (!z.IsAlive || z.Row != spec.Row ||
                    !RowAreaDamageFilter.Hits(in spec, z.X, z.Row, ZombieBodySpan.From(z.Definition)))
                    continue;
                ActorSimulation.ApplyDamage(z, spec.Damage, spec.Kind, this, spec.Flags);
                hits++;
            }
            return hits;
        }

        /// <summary>Real per-victim ordering: damage then callback (splat cue) immediately per hit.</summary>
        public int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec, Action? onHit)
        {
            RowAreaSpecs.Add(spec);
            var hits = 0;
            foreach (var z in Zombies)
            {
                if (!z.IsAlive || z.Row != spec.Row)
                    continue;
                if (!CombatEligibility.EffectedByDamage(z.Phase, z.MindControlled, spec.RangeFlags))
                    continue;
                if (!RowAreaDamageFilter.Hits(in spec, z.X, z.Row, ZombieBodySpan.From(z.Definition)))
                    continue;
                ActorSimulation.ApplyDamage(z, spec.Damage, spec.Kind, this, spec.Flags);
                Sequence.Add($"dmg:{z.Handle}");
                hits++;
                onHit?.Invoke();
            }
            return hits;
        }

        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);

        public void PlayCue(string cue)
        {
            Cues.Add(cue);
            Sequence.Add("cue:" + cue);
        }
    }
}
