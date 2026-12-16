using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r61 D1 regression: Scaredy-shroom's shot is the PROJECTILE_PUFF body with MOTION_STRAIGHT,
/// not Puff-shroom's 75-tick MOTION_PUFF. Original: Plant.cpp:4510-4513 (type PUFF for
/// Puff/Scaredy/Sea), Plant.cpp:4740-4743 (only Puff/Sea become MOTION_PUFF), Projectile.cpp:78
/// (ctor default STRAIGHT), :266-272 (age-75 death only for MOTION_PUFF), :274 (straight dies at
/// mPosX &gt; WIDE_BOARD_WIDTH=800 or mPosX+40&lt;0), :1005-1008/:1129-1130/:132-136/:888-891 (same
/// spore draw / no shadow / trail / splat), :198-204 (torchwood only PEA/SNOW_PEA), and
/// Plant::GetDamageRangeFlags:605-640 (Scaredy absent → default 1 Ground).
/// </summary>
public class ScaredySporeR61Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static BattleProjectile Create(string id, float x = 69f, float y = 300f, int row = 2,
        float velocityX = 3.33f)
    {
        var definition = Catalog.GetProjectile(id);
        return BattleProjectile.Create(1, definition, x, y, row, velocityX, definition.Damage, 0f, false,
            definition.RangeFlags);
    }

    [Fact]
    public void Data_ScaredyHasItsOwnStraightSporeDefinition_WhilePuffAndSeaKeepShortPuff()
    {
        var catalog = Catalog;
        var scaredy = catalog.Get("P_14");
        var puff = catalog.Get("P_09");
        var sea = catalog.Get("P_25");

        Assert.Equal("SCAREDY_PUFF", scaredy.Projectile);
        Assert.Equal("PUFF", puff.Projectile);
        Assert.Equal("PUFF", sea.Projectile); // data-only Sea-shroom: Plant.cpp:4740 also gives it MOTION_PUFF

        var straight = catalog.GetProjectile("SCAREDY_PUFF");
        Assert.Equal(ProjectileMotionKind.Straight, straight.Motion);
        Assert.Equal(ProjectileFamily.Spore, straight.Family);
        Assert.Equal(20, straight.Damage);
        Assert.Equal(3.33f, straight.Speed, 3);
        Assert.Equal(800f, straight.MaxX, 3); // WIDE_BOARD_WIDTH (GameConstants.h:32), Projectile.cpp:274
        Assert.Equal(0, straight.MaxAgeTicks); // no 75-tick MOTION_PUFF age gate
        Assert.Equal(DamageRangeFlags.Ground, straight.RangeFlags); // GetDamageRangeFlags(Scaredy) default 1
        Assert.Equal("particles/PuffShroom_puff1.png", straight.Image);
        Assert.Equal("puff_shroom_trail", straight.TrailParticle);
        Assert.Equal((13f, 13f), (straight.TrailOffsetX, straight.TrailOffsetY));
        Assert.Equal(new[] { "shoot", "puff" }, straight.FireCues);
        Assert.Equal(0, straight.ChillTicks);
        Assert.True(string.IsNullOrEmpty(straight.Reanim));
        Assert.True(string.IsNullOrEmpty(straight.Animation));

        var shortPuff = catalog.GetProjectile("PUFF");
        Assert.Equal(ProjectileMotionKind.Puff, shortPuff.Motion);
        Assert.Equal(ProjectileFamily.Spore, shortPuff.Family);
        Assert.Equal(75, shortPuff.MaxAgeTicks);
        Assert.Equal(DamageRangeFlags.Ground | DamageRangeFlags.Dog, shortPuff.RangeFlags);
        Assert.Equal("particles/PuffShroom_puff1.png", shortPuff.Image);
        Assert.Equal("puff_shroom_trail", shortPuff.TrailParticle);
        Assert.Equal(new[] { "shoot", "puff" }, shortPuff.FireCues);
    }

    [Fact]
    public void Factory_SelectsStraightSporeFromDefinitionData_NotFromAnIdString()
    {
        var straight = Create("SCAREDY_PUFF");
        var puff = Create("PUFF");

        Assert.IsType<StraightSporeProjectile>(straight);
        Assert.IsType<PuffProjectile>(puff);
        Assert.IsAssignableFrom<SporeProjectile>(straight);
        Assert.IsAssignableFrom<SporeProjectile>(puff);
        Assert.IsNotType<PuffProjectile>(straight);
        Assert.IsNotAssignableFrom<PeaProjectile>(straight);
        Assert.Equal(ProjectileMotionKind.Straight, straight.Motion);
        Assert.Equal(ProjectileMotionKind.Puff, puff.Motion);

        // The whole PROJECTILE_PUFF body/visual policy is shared; only motion/lifetime differs.
        Assert.Equal(ProjectileSplatKind.Puff, straight.SplatKind);
        Assert.Equal(puff.SplatKind, straight.SplatKind);
        Assert.Equal(ProjectileSplatKind.Puff, ProjectileHitParticles.KindFor("SCAREDY_PUFF"));
        Assert.Equal(ProjectileSplatKind.Puff, ProjectileHitParticles.KindFor("PUFF"));
        Assert.Equal(ProjectileSplatKind.Pea, ProjectileHitParticles.KindFor("PEA"));
        Assert.Equal(ProjectileSplatKind.SnowPea, ProjectileHitParticles.KindFor("SNOW_PEA"));
        Assert.Equal(ProjectileSplatKind.None, ProjectileHitParticles.KindFor("NO_SUCH_PROJECTILE"));
        Assert.False(straight.HasGroundShadow);
        Assert.False(straight.TryGroundShadowAnchor(TerrainKind.Night, out _));
        Assert.Equal(0, straight.CollisionLeftExtend);
        Assert.False(straight.CanConvertAtTorchwood);
        Assert.Equal(0, straight.ChillTicks);
        Assert.Equal(0.3f, StraightSporeProjectile.ScaleForAge(0), 5);
        Assert.Equal(0.65f, StraightSporeProjectile.ScaleForAge(15), 5);
        Assert.Equal(1f, StraightSporeProjectile.ScaleForAge(30), 5);
        Assert.Equal(1f, StraightSporeProjectile.ScaleForAge(200), 5);
        var frame = straight.ResolveDraw(32f, 27f); // age 0: centered scaled puff1, same as PuffProjectile
        var puffFrame = puff.ResolveDraw(32f, 27f);
        Assert.Equal(puffFrame, frame);
        Assert.Equal(69f + 16f - 32f * 0.3f / 2f, frame.X, 4);
        Assert.Equal(300f + 13.5f - 27f * 0.3f / 2f, frame.Y, 4);

        // No id switch: an arbitrary future id with Family=Spore + Motion=Straight gets the
        // straight spore class; the same data with Family=Pea stays pea; Motion=Puff stays Puff.
        var synthetic = new ProjectileDefinition
        {
            Id = "ANY_FUTURE_SPORE",
            Family = ProjectileFamily.Spore,
            Motion = ProjectileMotionKind.Straight,
            Image = "particles/PuffShroom_puff1.png",
        };
        Assert.IsType<StraightSporeProjectile>(BattleProjectile.Create(2, synthetic, 10f, 20f, 0,
            3.33f, 20, 0f, false, synthetic.RangeFlags));
        synthetic.Family = ProjectileFamily.Pea;
        Assert.IsType<PeaProjectile>(BattleProjectile.Create(3, synthetic, 10f, 20f, 0,
            3.33f, 20, 0f, false, synthetic.RangeFlags));
        synthetic.Family = ProjectileFamily.Spore;
        synthetic.Motion = ProjectileMotionKind.Puff;
        synthetic.MaxAgeTicks = 75;
        Assert.IsType<PuffProjectile>(BattleProjectile.Create(4, synthetic, 10f, 20f, 0,
            3.33f, 20, 0f, false, synthetic.RangeFlags));
    }

    [Fact]
    public void StraightSpore_OutlivesAge75_ReachesGap400Zombie_For20Damage()
    {
        var definition = Catalog.GetProjectile("SCAREDY_PUFF");
        // 2-7 real placement: P_14 mX=40 → Plant::Fire origin mX+29=69; right-side Z_01 at mX+400=440.
        var shot = BattleProjectile.Create(11, definition, 69f, 300f, 3, 3.33f, 20, 0f, false, definition.RangeFlags);
        const float zombieX = 440f;
        var hitAge = -1;
        var xAt74 = 0f;
        for (var tick = 0; tick < 300; tick++)
        {
            shot.AdvanceMotion();
            if (shot.AgeTicks == 74)
            {
                xAt74 = shot.X;
                Assert.False(shot.ExpiredAfterMotion());
                Assert.False(shot.OverlapsZombieBody(zombieX));
            }
            if (shot.AgeTicks == 75)
                Assert.False(shot.ExpiredAfterMotion()); // Projectile.cpp:268 is MOTION_PUFF only
            if (shot.ExpiredAfterMotion())
                break;
            if (shot.OverlapsZombieBody(zombieX))
            {
                hitAge = shot.AgeTicks;
                break;
            }
        }

        Assert.Equal(69f + 74f * 3.33f, xAt74, 2); // 315.42: Puff's last observed X, still in flight here
        Assert.InRange(hitAge, 76, 200); // 111 ticks for a stationary zombie: >> Puff's age-75 cut-off
        Assert.True(shot.X + 40f >= zombieX + 36f); // plain 40-wide spore rect right edge reaches body left
        Assert.True(shot.X <= zombieX + 78f);

        // The identical geometry with PuffProjectile still ends before the target: age-75 pre-collision death.
        var puffDef = Catalog.GetProjectile("PUFF");
        var puff = BattleProjectile.Create(12, puffDef, 69f, 300f, 3, 3.33f, 20, 0f, false, puffDef.RangeFlags);
        for (var i = 0; i < 74; i++)
        {
            puff.AdvanceMotion();
            Assert.False(puff.ExpiredAfterMotion());
            Assert.False(puff.OverlapsZombieBody(zombieX));
        }
        puff.AdvanceMotion(); // age 75
        Assert.Equal(75, puff.AgeTicks);
        Assert.True(puff.ExpiredAfterMotion());
    }

    [Fact]
    public void StraightSpore_HasNoAgeLimit_FullRowLifetimeEndsAtOriginalBoardBounds()
    {
        // Projectile.cpp:274 — straight motion only dies at mPosX > WIDE_BOARD_WIDTH (800) or
        // mPosX + mWidth(40) < 0, independent of the 75-tick MOTION_PUFF age gate.
        var shot = Create("SCAREDY_PUFF", x: 69f);
        for (var i = 0; i < 219; i++)
        {
            shot.AdvanceMotion();
            Assert.False(shot.ExpiredAfterMotion());
        }
        Assert.Equal(219, shot.AgeTicks);
        Assert.Equal(69f + 219f * 3.33f, shot.X, 2);
        Assert.True(shot.X < 800f);
        shot.AdvanceMotion();
        Assert.Equal(220, shot.AgeTicks);
        Assert.True(shot.X > 800f);
        Assert.True(shot.ExpiredAfterMotion());
        // Travels ~732.6 px: past the 400 px gap-400 target and far beyond the 246.4 px Puff ever flew.
        Assert.True(shot.X - 69f > 400f + 74f * 3.33f);

        // Left bound uses the original mPosX + mWidth < 0 (X < -40), not the legacy -80.
        var leftDef = Catalog.GetProjectile("SCAREDY_PUFF");
        var back = BattleProjectile.Create(13, leftDef, -36f, 300f, 3, -3.33f, 20, 0f, false, leftDef.RangeFlags);
        back.AdvanceMotion(); // -39.33
        Assert.False(back.ExpiredAfterMotion());
        back.AdvanceMotion(); // -42.66
        Assert.True(back.ExpiredAfterMotion());
    }
}
