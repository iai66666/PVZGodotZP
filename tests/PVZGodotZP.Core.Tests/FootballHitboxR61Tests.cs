using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r61: every zombie-body overlap helper reads the body span from ActorDefinition.Melee
/// (ZombieBodySpan: Z_08 Football 50/57 -> [zX+50,zX+107]; Z_01 etc. 36/42 -> [zX+36,zX+78])
/// instead of the fixed ordinary body. Covers ranged targeting (Puff/Fume), Fume row damage,
/// Bowling, Pea/Puff projectile collision, circle/area explosions, Chomper melee rect and the
/// IActorHost default fallbacks.
/// </summary>
public class FootballHitboxR61Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly ZombieBodySpan Ordinary = ZombieBodySpan.Default;

    private static ZombieBodySpan FootballBody => ZombieBodySpan.From(Catalog.Get("Z_08"));

    private static BattleProjectile CreateProjectile(string id, float x, float y = 300f)
    {
        var definition = Catalog.GetProjectile(id);
        return BattleProjectile.Create(1, definition, x, y, 2, 3.33f, 20, 0f, false, definition.RangeFlags);
    }

    [Fact]
    public void Data_AllZombies_BodySpanFromMelee_FootballIsTheOnly50By57()
    {
        var zombies = Catalog.Zombies;
        Assert.Equal(33, zombies.Count);
        Assert.Equal(new ZombieBodySpan(50f, 57f), FootballBody);
        var nonDefault = new List<string>();
        foreach (var z in zombies)
        {
            var body = ZombieBodySpan.From(z);
            if (body != Ordinary)
                nonDefault.Add(z.Id);
            if (z.Id == "Z_08")
            {
                Assert.Equal(50f, body.Left);
                Assert.Equal(57f, body.Width);
                Assert.Equal(107f, body.Right);
                Assert.Equal(50f, z.Melee!.BodyLeft);
                Assert.Equal(57f, z.Melee.BodyWidth);
            }
            else if (z.Id == "Z_12")
            {
                // r116 3-3 Z_12 SNORKEL: Zombie.cpp:491-492 Rect(12,0,62,115) body /
                // Rect(-5,0,55,115) attack; only the body rect is used by body-span helpers.
                Assert.Equal(12f, body.Left);
                Assert.Equal(62f, body.Width);
                Assert.Equal(74f, body.Right);
                Assert.Equal(12f, z.Melee!.BodyLeft);
                Assert.Equal(62f, z.Melee.BodyWidth);
                Assert.Equal(-5f, z.Melee.AttackLeft);
                Assert.Equal(55f, z.Melee.AttackWidth);
            }
            else if (z.Id == "Z_13")
            {
                // r116 3-6 Z_13 ZAMBONI: ZombieInitialize 468-469 mZombieRect Rect(0,-13,153,140),
                // mZombieAttackRect Rect(10,-13,133,140).
                Assert.Equal(0f, body.Left);
                Assert.Equal(153f, body.Width);
                Assert.Equal(153f, body.Right);
                Assert.Equal(0f, z.Melee!.BodyLeft);
                Assert.Equal(153f, z.Melee.BodyWidth);
                Assert.Equal(10f, z.Melee.AttackLeft);
                Assert.Equal(133f, z.Melee.AttackWidth);
            }
            else if (z.Id == "Z_23")
            {
                // W5 M6 Z_23 CATAPULT: Zombie.cpp 6239-6262 Rect(0,-13,153,140).
                Assert.Equal(0f, body.Left); Assert.Equal(153f, body.Width); Assert.Equal(153f, body.Right);
                Assert.Equal(0f, z.Melee!.BodyLeft); Assert.Equal(153f, z.Melee.BodyWidth); Assert.Equal(-13f, z.Melee.BodyTop);
            }
            else if (z.Id is "Z_24" or "Z_33")
            {
                // W5 M8 Gargantuar + R152 Redeye share Zombie.cpp416-426 Rect(-17,-38,125,154).
                Assert.Equal(-17f, body.Left); Assert.Equal(125f, body.Width); Assert.Equal(108f, body.Right);
                Assert.Equal(-17f, z.Melee!.BodyLeft); Assert.Equal(-38f, z.Melee.BodyTop); Assert.Equal(-30f, z.Melee.AttackLeft); Assert.Equal(89f, z.Melee.AttackWidth); Assert.Equal(154f, z.Melee.BodyHeight);
            }
            else if (z.Id == "Z_18")
            {
                // r150 W4 Z_18 DIGGER: Zombie.cpp 359 Initialize mZombieRect Rect(50,0,28,115).
                Assert.Equal(50f, body.Left);
                Assert.Equal(28f, body.Width);
                Assert.Equal(78f, body.Right);
                Assert.Equal(50f, z.Melee!.BodyLeft);
                Assert.Equal(28f, z.Melee.BodyWidth);
                Assert.Equal(50f, z.Melee.AttackLeft);
                Assert.Equal(20f, z.Melee.AttackWidth);
            }
            else if (z.Id == "Z_21")
            {
                // R52 W5 BUNGEE: Zombie.cpp 338 Rect(-20,22,110,94), attack rect zero.
                Assert.Equal(-20f, body.Left);
                Assert.Equal(110f, body.Width);
                Assert.Equal(90f, body.Right);
                Assert.Equal(-20f, z.Melee!.BodyLeft);
                Assert.Equal(110f, z.Melee.BodyWidth);
                Assert.Equal(22f, z.Melee.BodyTop);
                Assert.Equal(94f, z.Melee.BodyHeight); // R152 F-09 source Rect(-20,22,110,94)
                Assert.Equal(0f, z.Melee.AttackWidth);
            }
            else if (z.Id == "Z_26")
            {
                // R152 F-09 Zombie.cpp691-694 ZOMBIE_BOSS Rect(700,80,90,430), zero attack rect.
                Assert.Equal(700f, body.Left); Assert.Equal(90f, body.Width); Assert.Equal(790f, body.Right);
                Assert.Equal(80f, z.Melee!.BodyTop); Assert.Equal(430f, z.Melee.BodyHeight); Assert.Equal(0f, z.Melee.AttackWidth);
            }
            else
            {
                Assert.Equal(36f, body.Left);
                Assert.Equal(42f, body.Width);
            }
        }
        Assert.Equal(new[] { "Z_08", "Z_12", "Z_13", "Z_18", "Z_21", "Z_23", "Z_24", "Z_26", "Z_33" }, nonDefault.ToArray());
        // Explicit ordinary data (Z_01..Z_04, Z_06, Z_07) and null Melee (Z_05, Z_09+) agree.
        Assert.Equal(Ordinary, ZombieBodySpan.From(Catalog.Get("Z_01")));
        Assert.Equal(Ordinary, ZombieBodySpan.From(Catalog.Get("Z_05")));
        Assert.Equal(Ordinary, ZombieBodySpan.From(Catalog.Get("Z_09")));
        Assert.Equal(Ordinary, ZombieBodySpan.From((ActorDefinition?)null));
    }

    [Fact]
    public void RangedAttack_PuffAndFume_Football_UsesDataBody_NotOrdinary36To78()
    {
        var football = FootballBody;
        // Puff at mX=120: attack rect [180, 410] (60/230).
        var (pL, pR) = RangedAttackTargetRules.AttackSpan(120f, 60f, 230f);
        Assert.Equal((180f, 410f), (pL, pR));
        // Gap 245 -> zX=365: football body [415,472], overlap -5 -> NOT a target.
        Assert.Equal(-5f, RangedAttackTargetRules.Overlap(pL, pR, 365f, football), 3);
        Assert.False(RangedAttackTargetRules.Qualifies(pL, pR, 365f, football));
        // The old ordinary-body oracle WOULD have targeted it (overlap +9): this is the r60-v1 bug.
        Assert.True(RangedAttackTargetRules.Qualifies(pL, pR, 365f, Ordinary));
        // Original inclusive boundary: zX+50 == 410 -> zX=360 (gap 240); one epsilon past is out.
        Assert.Equal(0f, RangedAttackTargetRules.Overlap(pL, pR, 360f, football), 4);
        Assert.True(RangedAttackTargetRules.Qualifies(pL, pR, 360f, football));
        Assert.False(RangedAttackTargetRules.Qualifies(pL, pR, 360.01f, football));
        // Left-side boundary: body right zX+107 == attackLeft 180 -> zX=73.
        Assert.True(RangedAttackTargetRules.Qualifies(pL, pR, 73f, football));
        Assert.False(RangedAttackTargetRules.Qualifies(pL, pR, 72.99f, football));

        // Fume at mX=120: attack rect [180, 520] (60/340).
        var (fL, fR) = RangedAttackTargetRules.AttackSpan(120f, 60f, 340f);
        Assert.Equal((180f, 520f), (fL, fR));
        // Gap 360 -> zX=480: football body [530,587], overlap -10 -> NOT a target.
        Assert.Equal(-10f, RangedAttackTargetRules.Overlap(fL, fR, 480f, football), 3);
        Assert.False(RangedAttackTargetRules.Qualifies(fL, fR, 480f, football));
        Assert.True(RangedAttackTargetRules.Qualifies(fL, fR, 480f, Ordinary)); // old oracle targeted
        // Boundary: zX=470 touches at 520 -> targeting yes, strict row damage still no.
        Assert.True(RangedAttackTargetRules.Qualifies(fL, fR, 470f, football));
        Assert.False(RangedAttackTargetRules.Qualifies(fL, fR, 470.01f, football));
        Assert.True(RangedAttackTargetRules.Qualifies(fL, fR, 73f, football)); // body right == 180
        Assert.True(RangedAttackTargetRules.Qualifies(fL, fR, 73.01f, football)); // overlap +0.01

        // Ordinary zombies keep the r60 boundaries exactly (254 / 254.01 / 364 / 364.01).
        Assert.True(RangedAttackTargetRules.Qualifies(pL, pR, 120f + 254f, Ordinary));
        Assert.False(RangedAttackTargetRules.Qualifies(pL, pR, 120f + 254.01f, Ordinary));
        Assert.True(RangedAttackTargetRules.Qualifies(fL, fR, 120f + 364f, Ordinary));
        Assert.False(RangedAttackTargetRules.Qualifies(fL, fR, 120f + 364.01f, Ordinary));
    }

    [Fact]
    public void FumeRowAreaDamage_Football_Gap360NoDamage_Gap350TouchOnly_Gap349_9Damages()
    {
        var football = FootballBody;
        var spec = new RowAreaDamageSpec(1, 3, 180f, 520f, 20, DamageFlags.HitsShieldAndBody,
            DamageKind.Normal, DamageRangeFlags.Ground | DamageRangeFlags.Dog);
        // r60-v1 observed: gap 360 (zX=480) took 20 helmet damage; original strict overlap is -10.
        Assert.False(RowAreaDamageFilter.Hits(in spec, 480f, 3, football));
        Assert.True(RowAreaDamageFilter.Hits(in spec, 480f, 3, Ordinary)); // old ordinary-body oracle
        // zX=470 -> body [520,577]: overlap == 0, targeting true but DoRowAreaDamage is strict > 0.
        Assert.False(RowAreaDamageFilter.Hits(in spec, 470f, 3, football));
        Assert.True(RowAreaDamageFilter.Hits(in spec, 469.99f, 3, football));
        Assert.True(RowAreaDamageFilter.Hits(in spec, 469.9f, 3, football));
        // Inside the old 14px overreach band: gap 245 -> zX=365 body [415,472], overlap 57 > 0 hits.
        Assert.True(RowAreaDamageFilter.Hits(in spec, 365f, 3, football));
        // Far-left strict boundary: body right zX+107 == 180 -> zX=73 (0) / 73.01 (>0).
        Assert.False(RowAreaDamageFilter.Hits(in spec, 73f, 3, football));
        Assert.True(RowAreaDamageFilter.Hits(in spec, 73.01f, 3, football));
        Assert.False(RowAreaDamageFilter.Hits(in spec, 480f, 2, football)); // wrong row
        var zeroSpec = default(RowAreaDamageSpec);
        Assert.False(RowAreaDamageFilter.Hits(in zeroSpec, 300f, 3, football)); // damage 0 guard
        // Ordinary body strict boundaries unchanged: zX=484 touches only; 483.99 hits.
        Assert.False(RowAreaDamageFilter.Hits(in spec, 484f, 3, Ordinary));
        Assert.True(RowAreaDamageFilter.Hits(in spec, 483.99f, 3, Ordinary));
        // The two-argument legacy overload remains the ordinary-body oracle.
        Assert.False(RowAreaDamageFilter.Hits(in spec, 484f, 3));
        Assert.True(RowAreaDamageFilter.Hits(in spec, 483.99f, 3));
    }

    [Fact]
    public void Bowling_Football_XOnlyBoundary_Uses50To107_NotOrdinary36To78()
    {
        var football = FootballBody;
        // nut attack [nutX, nutX+60] vs football [550,607] at zX=500: nutX in [490,607] touches.
        Assert.True(BowlingRules.OverlapsAttackX(490f, 500f, football));
        Assert.False(BowlingRules.OverlapsAttackX(489.99f, 500f, football));
        Assert.True(BowlingRules.OverlapsAttackX(607f, 500f, football));
        Assert.True(BowlingRules.OverlapsAttackX(607.01f, 500f, football)); // truncates to 607 (same touching case)
        Assert.False(BowlingRules.OverlapsAttackX(608f, 500f, football));
        // Old ordinary-body window is [476,578]: it hit 14px earlier on approach and stopped 29px earlier after.
        Assert.False(BowlingRules.OverlapsAttackX(480f, 500f, football));
        Assert.True(BowlingRules.OverlapsAttackX(480f, 500f, Ordinary));
        Assert.True(BowlingRules.OverlapsAttackX(600f, 500f, football));
        Assert.False(BowlingRules.OverlapsAttackX(600f, 500f, Ordinary));
        // Ordinary zombies keep [476,578] with the legacy overload and explicit default span.
        Assert.True(BowlingRules.OverlapsAttackX(476f, 500f));
        Assert.False(BowlingRules.OverlapsAttackX(475.99f, 500f));
        Assert.True(BowlingRules.OverlapsAttackX(578f, 500f));
        Assert.True(BowlingRules.OverlapsAttackX(578.01f, 500f)); // truncates to 578 (same touching case)
        Assert.False(BowlingRules.OverlapsAttackX(579f, 500f));
    }

    [Fact]
    public void PeaAndPuffProjectiles_FootballHitBoundaries_Use50To107()
    {
        var football = FootballBody;
        // zX=500, football body [550,607].
        // Pea rect [X-15, X+40]: first touch X=510 (X+40==550), last touch X=622 (X-15==607).
        Assert.True(CreateProjectile("PEA", 510f).OverlapsZombieBody(500f, football));
        Assert.False(CreateProjectile("PEA", 509.99f).OverlapsZombieBody(500f, football));
        Assert.True(CreateProjectile("PEA", 622f).OverlapsZombieBody(500f, football));
        Assert.False(CreateProjectile("PEA", 622.01f).OverlapsZombieBody(500f, football));
        // Old ordinary body [536,578]: X=496..593; X=505/610 would be wrong-side contacts.
        Assert.False(CreateProjectile("PEA", 505f).OverlapsZombieBody(500f, football));
        Assert.True(CreateProjectile("PEA", 505f).OverlapsZombieBody(500f, Ordinary));
        Assert.True(CreateProjectile("PEA", 610f).OverlapsZombieBody(500f, football));
        Assert.False(CreateProjectile("PEA", 610f).OverlapsZombieBody(500f, Ordinary));
        // Puff rect [X, X+40] (no left extend): X=510..607.
        Assert.True(CreateProjectile("PUFF", 510f).OverlapsZombieBody(500f, football));
        Assert.False(CreateProjectile("PUFF", 509.99f).OverlapsZombieBody(500f, football));
        Assert.True(CreateProjectile("PUFF", 607f).OverlapsZombieBody(500f, football));
        Assert.False(CreateProjectile("PUFF", 607.01f).OverlapsZombieBody(500f, football));
        // Legacy pure helper and TryFindHit carry the data body through.
        Assert.True(ProjectileCollision.OverlapsZombieBody(510f, 500f, true, football));
        Assert.False(ProjectileCollision.OverlapsZombieBody(509.99f, 500f, true, football));
        Assert.True(ProjectileCollision.OverlapsZombieBody(607f, 500f, false, football));
        Assert.False(ProjectileCollision.OverlapsZombieBody(607.01f, 500f, false, football));
        // Legacy pure helper (ProjectileInstance path) carries optional Body through TryFindHit.
        var puffDef = Catalog.GetProjectile("PUFF");
        var puffNearInst = new ProjectileInstance { Definition = puffDef, X = 510f, Row = 2 };
        var puffFarInst = new ProjectileInstance { Definition = puffDef, X = 509.99f, Row = 2 };
        var footballTarget = new ProjectileTarget(7, 500f, 280f, 2, true, football);
        var plainTarget = new ProjectileTarget(8, 500f, 280f, 2, true);
        Assert.True(ProjectileMotion.TryFindHit(puffNearInst, new[] { footballTarget }, out var hit) && hit.Handle == 7);
        Assert.False(ProjectileMotion.TryFindHit(puffFarInst, new[] { footballTarget }, out _));
        Assert.True(ProjectileMotion.TryFindHit(puffNearInst, new[] { plainTarget }, out _)); // ordinary 36/42 hit at 510
        // Ordinary bodies keep the r60 36/42 boundaries (Pea 496..593, Puff 496..578 for zX=500).
        Assert.True(CreateProjectile("PEA", 496f).OverlapsZombieBody(500f));
        Assert.False(CreateProjectile("PEA", 495.99f).OverlapsZombieBody(500f));
        Assert.True(CreateProjectile("PEA", 593f).OverlapsZombieBody(500f));
        Assert.False(CreateProjectile("PEA", 593.01f).OverlapsZombieBody(500f));
        Assert.True(CreateProjectile("PUFF", 496f).OverlapsZombieBody(500f));
        Assert.False(CreateProjectile("PUFF", 495.99f).OverlapsZombieBody(500f));
        Assert.True(CreateProjectile("PUFF", 578f).OverlapsZombieBody(500f));
        Assert.False(CreateProjectile("PUFF", 578.01f).OverlapsZombieBody(500f));
    }

    [Fact]
    public void Explosion_CircleVsFootballBody_Uses50To107_WithUnchangedTopAndHeight()
    {
        var football = FootballBody;
        var spec = new AreaDamageSpec(300f, 200f, 90f, 2, 1, 100, DamageKind.Explosion, DamageFlags.DoesntLeaveBody, DamageRangeFlags.All);
        const float zombieY = 200f; // r119: body top = mPosY = zombieY = 200 == centerY -> dy = 0
        // Right side: nearest body point zX+50; dx==90 at zX=340.
        Assert.True(AreaDamageFilter.Hits(in spec, 340f, zombieY, 2, football));
        Assert.False(AreaDamageFilter.Hits(in spec, 340.01f, zombieY, 2, football));
        // Old ordinary body [zX+36..+78] would still hit zX=345 (dx=81): 14px overreach.
        Assert.False(AreaDamageFilter.Hits(in spec, 345f, zombieY, 2, football));
        Assert.True(AreaDamageFilter.Hits(in spec, 345f, zombieY, 2, Ordinary));
        // Left side: nearest body point zX+107; dx==90 at zX=103.
        Assert.True(AreaDamageFilter.Hits(in spec, 103f, zombieY, 2, football));
        Assert.False(AreaDamageFilter.Hits(in spec, 102.99f, zombieY, 2, football));
        // Wider right edge [zX+107] means Football IS hit from the left where ordinary [zX+78] is not.
        Assert.True(AreaDamageFilter.Hits(in spec, 110f, zombieY, 2, football));
        Assert.False(AreaDamageFilter.Hits(in spec, 110f, zombieY, 2, Ordinary)); // old oracle missed it
        Assert.False(AreaDamageFilter.Hits(in spec, 340f, zombieY, 4, football)); // row span excluded
        // Direct inclusive circle/body geometry agrees, while vertical top/height stay unchanged.
        Assert.True(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 340f, zombieY, football));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 340.01f, zombieY, football));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 103f, zombieY, football));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 102.99f, zombieY, football));
        // Vertical: body top = mPosY (State.Y - Altitude); with centerY=200/r=90 the top may be at most 290 (zombieY 290).
        Assert.True(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 200f, 200f, football)); // top==centerY
        Assert.True(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 200f, 290f, football)); // top==290
        Assert.False(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 200f, 290.01f, football));
        // Ordinary overload stays the default 36/42 body.
        Assert.True(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 354f, zombieY));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(300f, 200f, 90f, 354.01f, zombieY));
    }

    [Fact]
    public void MeleeAttackRect_Football_UsesDataBody()
    {
        var football = FootballBody;
        // attack [200,240] vs football body [zX+50,zX+107]: overlap >= 0 for zX in [93,190].
        Assert.True(MeleeTargetRules.IsInRange(200f, 240f, 190f, 0f, football));
        Assert.False(MeleeTargetRules.IsInRange(200f, 240f, 190.01f, 0f, football));
        Assert.True(MeleeTargetRules.IsInRange(200f, 240f, 93f, 0f, football));
        Assert.False(MeleeTargetRules.IsInRange(200f, 240f, 92.99f, 0f, football));
        Assert.False(MeleeTargetRules.IsInRange(200f, 240f, 204f, 0f, football));
        Assert.True(MeleeTargetRules.IsInRange(200f, 240f, 204f, 0f, Ordinary)); // old ordinary oracle
        Assert.Equal(0f, MeleeTargetRules.HorizontalOverlap(240f, 240f, 190f, football), 4);
        Assert.Equal(-60f, MeleeTargetRules.HorizontalOverlap(200f, 240f, 250f, football), 3);
        Assert.True(MeleeTargetRules.IsInRange(200f, 240f, 250f, 60f, football));
        Assert.False(MeleeTargetRules.IsInRange(200f, 240f, 250.01f, 60f, football));
        // The default overloads remain the ordinary 36/42 oracle.
        Assert.True(MeleeTargetRules.IsInRange(200f, 240f, 204f, 0f));
        Assert.False(MeleeTargetRules.IsInRange(200f, 240f, 204.01f, 0f));
    }

    [Fact]
    public void HostDefaultFallbacks_ReadTargetDefinitionBody()
    {
        var catalog = Catalog;
        var host = new TargetOnlyHost(71u);
        IActorHost defaults = host; // default interface implementations are only reachable via IActorHost
        var puff = ActorSimulation.Spawn(catalog, catalog.Get("P_09"), 301, 120f, 270f, 2, 2, true, host);
        var fume = ActorSimulation.Spawn(catalog, catalog.Get("P_11"), 302, 120f, 270f, 2, 2, true, host);
        var football = catalog.Get("Z_08");
        var flags = DamageRangeFlags.Ground | DamageRangeFlags.Dog;
        // Puff attack [180,410] and Fume attack [180,520]; football zX=365 / 480 are out of reach.
        host.Target = new ActorTarget(501, new ActorId("Z_08"), 365f, 270f, 2, 270, football);
        Assert.False(defaults.TryGetZombieTargetInAttackSpan(puff, 180f, 410f, flags, out _));
        host.Target = new ActorTarget(501, new ActorId("Z_08"), 480f, 270f, 2, 270, football);
        Assert.False(defaults.TryGetZombieTargetInAttackSpan(fume, 180f, 520f, flags, out _));
        host.Target = new ActorTarget(501, new ActorId("Z_08"), 360f, 270f, 2, 270, football);
        Assert.True(defaults.TryGetZombieTargetInAttackSpan(puff, 180f, 410f, flags, out _));
        host.Target = new ActorTarget(501, new ActorId("Z_08"), 190f, 270f, 2, 270, football);
        Assert.True(defaults.TryGetZombieTargetInAttackRect(puff, 200f, 240f, 0f, 0f, out _));
        host.Target = new ActorTarget(501, new ActorId("Z_08"), 204f, 270f, 2, 270, football);
        Assert.False(defaults.TryGetZombieTargetInAttackRect(puff, 200f, 240f, 0f, 0f, out _));
        // Same target as an ordinary Z_01 IS in melee range (old oracle 36/42).
        var ordinary = catalog.Get("Z_01");
        host.Target = new ActorTarget(502, new ActorId("Z_01"), 204f, 270f, 2, 270, ordinary);
        Assert.True(defaults.TryGetZombieTargetInAttackRect(puff, 200f, 240f, 0f, 0f, out _));
        // TryGetZombieTargetInRange default fallback: attack [0,90] overlaps football [zX+50,zX+107]
        // only for zX <= 40 (40+50=90 touch); an ordinary body reaches zX <= 54 (54+36=90).
        host.Target = new ActorTarget(501, new ActorId("Z_08"), 45f, 270f, 2, 270, football);
        Assert.False(defaults.TryGetZombieTargetInRange(puff, 0f, 90f, 30f, out _));
        host.Target = new ActorTarget(502, new ActorId("Z_01"), 45f, 270f, 2, 270, ordinary);
        Assert.True(defaults.TryGetZombieTargetInRange(puff, 0f, 90f, 30f, out _));
    }

    private sealed class TargetOnlyHost : IActorHost
    {
        public TargetOnlyHost(uint seed) => Rng = new Mt19937(seed);
        public ActorTarget Target;
        public int Tick => 0;
        public bool IsNight => true;
        public Mt19937 Rng { get; }
        public float GetRowY(int row) => 240f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Target;
            return true;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }
}
