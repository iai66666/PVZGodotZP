using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r143: Plant::UpdateTorchwood (Plant.cpp 1378-1403) converts same-row PEA/SNOW_PEA
/// by projectile mRow only; there is no MOTION_STRAIGHT gate. A Threepeater off-row pea has
/// mRow = its target lane, so a Torchwood on that lane converts it. ConvertToFireball only
/// swaps the projectile type: the Threepeater mMotionType/mVelY/mShadowY arc must survive.</summary>
public class ThreepeaterTorchwoodR143Tests
{
    private static readonly DamageRangeFlags Ground = DamageRangeFlags.Ground;

    [Fact]
    public void OffRowThreepeaterPea_ConvertsToFireball_AndKeepsThreepeaterMotion()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var pea = catalog.GetProjectile("PEA");
        var fire = catalog.GetProjectile("FIRE_PEA");
        var off = BattleProjectile.Create(41, pea, 300f, 330f, 1, 3.33f, 20, 410f, false, Ground,
            velocityY: 3f, threepeaterMotion: true);
        var p = Assert.IsType<ThreepeaterPeaProjectile>(off);
        p.AdvanceMotion(); // non-trivial aged/current motion state: X, Y, velocityY, shadowY
        var x = p.X; var y = p.Y; var vy = p.VelocityY; var shadow = p.ShadowY; var age = p.AgeTicks;
        Assert.True(p.CanConvertAtTorchwood);
        Assert.Equal(ProjectileMotionKind.Threepeater, p.Motion);

        var converted = p.ConvertTo(fire, hitTorchwoodGridX: 3, fireAnimRate: 63.5f);
        var f = Assert.IsType<ThreepeaterFirePeaProjectile>(converted);
        Assert.IsAssignableFrom<FirePeaProjectile>(f);
        Assert.True(f.IsFireball);
        Assert.Equal("FIRE_PEA", f.ProjectileId);
        Assert.Equal(40, f.Damage);
        Assert.Equal(0, f.CollisionLeftExtend);
        Assert.Equal(0f, f.CollisionRightExtend - 30f, 3);
        Assert.False(f.CanConvertAtTorchwood);
        Assert.False(f.SuppressHitTest);
        Assert.Equal(ProjectileMotionKind.Threepeater, f.Motion);
        Assert.Equal(age, f.AgeTicks);
        Assert.Equal(p.Id, f.Id);
        Assert.Equal(x, f.X, 3); Assert.Equal(y, f.Y, 3); Assert.Equal(shadow, f.ShadowY, 3);
        Assert.Equal(vy, f.VelocityY, 4);
        Assert.Equal(0.97f, f.VelocityYDecay, 4);
        Assert.Equal(63.5f, f.FireAnimRate, 3);
        Assert.Equal(3, f.HitTorchwoodGridX);

        f.AdvanceMotion();
        Assert.Equal(x + 3.33f, f.X, 3);
        Assert.Equal(y + vy, f.Y, 4);
        Assert.Equal(vy * 0.97f, f.VelocityY, 4);
        Assert.Equal(shadow + vy * 0.97f, f.ShadowY, 3);
        Assert.Equal(age + 1, f.AgeTicks);
        Assert.Equal(1, f.FireElapsedTicks);
        Assert.False(f.CanConvertAtTorchwood);
        // A straight fireball never carries the Threepeater motion.
    }

    [Fact]
    public void StraightFirePeaConversion_DoesNotInventThreepeaterMotion()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var fire = catalog.GetProjectile("FIRE_PEA");
        var straight = BattleProjectile.Create(51, catalog.GetProjectile("PEA"), 300f, 330f, 1, 3.33f, 20,
            410f, false, Ground);
        var f = Assert.IsType<FirePeaProjectile>(straight.ConvertTo(fire, 3, 60f));
        Assert.IsNotType<ThreepeaterFirePeaProjectile>(f);
        Assert.Equal(ProjectileMotionKind.Straight, f.Motion);
        Assert.False(f.IsFireball && f.Motion == ProjectileMotionKind.Threepeater);
    }
}
