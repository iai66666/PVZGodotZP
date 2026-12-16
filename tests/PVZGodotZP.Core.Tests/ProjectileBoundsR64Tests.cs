using System;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r64 D-PROJ-BOUND: original Projectile::CheckForCollision (EN 0x46ce9d / Projectile.cpp:274)
/// hard-compares mPosX &gt; WIDE_BOARD_WIDTH (800) → Die before FindCollisionTarget, and
/// mPosX + mWidth(40) &lt; 0 → Die. That bound is shared by every projectile; data maxX=800 is
/// a mirror, not a per-id override. PUFF still additionally dies at age&gt;=75 first.
/// </summary>
public class ProjectileBoundsR64Tests
{
    private static readonly ActorCatalog Catalog = ActorCatalog.LoadEmbedded();

    private static BattleProjectile Create(ProjectileDefinition definition, float x = 100f)
    {
        return BattleProjectile.Create(1, definition, x, 300f, 2, 3.33f, 20, 0f, false,
            definition.RangeFlags);
    }

    [Fact]
    public void Data_AllProjectileDefinitions_MirrorOriginal800Bound_AndDefaultIs800()
    {
        var ids = Catalog.ProjectileDefinitions.Select(p => p.Id).ToArray();
        Assert.Contains("PEA", ids);
        Assert.Contains("SNOW_PEA", ids);
        Assert.Contains("PUFF", ids);
        Assert.Contains("SCAREDY_PUFF", ids);
        Assert.All(Catalog.ProjectileDefinitions, p => Assert.Equal(800f, p.MaxX, 3));
        Assert.Equal(800f, new ProjectileDefinition().MaxX, 3);
    }

    [Fact]
    public void AllCatalogProjectiles_ExpireStrictlyPast800_AndWhenXPlus40IsNegative()
    {
        foreach (var id in new[] { "PEA", "SNOW_PEA", "PUFF", "SCAREDY_PUFF" })
        {
            var projectile = Create(Catalog.GetProjectile(id));
            projectile.X = 800f;
            Assert.False(projectile.ExpiredAfterMotion()); // 800 itself is still alive (strict >800)
            projectile.X = 800.001f;
            Assert.True(projectile.ExpiredAfterMotion());

            projectile.X = -40f;
            Assert.False(projectile.ExpiredAfterMotion()); // X+40 == 0 is not <0
            projectile.X = -40.001f;
            Assert.True(projectile.ExpiredAfterMotion());
            projectile.X = -50f; // the old pea/puff -80 bound left 30 px alive past the original rect
            Assert.True(projectile.ExpiredAfterMotion());
        }
    }

    [Fact]
    public void HardBound_IgnoresCustomDefinitionMaxX_ForEveryMotionAndBodyFamily()
    {
        var definitions = new[]
        {
            new ProjectileDefinition { Id = "CUSTOM_PEA", MaxX = 900f, Family = ProjectileFamily.Pea },
            new ProjectileDefinition { Id = "CUSTOM_SNOW", MaxX = 900f, ChillTicks = 1000, ChillSpeedFactor = 0.4f },
            new ProjectileDefinition { Id = "CUSTOM_STRAIGHT_SPORE", MaxX = 900f, Family = ProjectileFamily.Spore, Motion = ProjectileMotionKind.Straight },
            new ProjectileDefinition { Id = "CUSTOM_PUFF", MaxX = 900f, Family = ProjectileFamily.Spore, Motion = ProjectileMotionKind.Puff, MaxAgeTicks = 75 },
        };
        foreach (var definition in definitions)
        {
            var projectile = Create(definition);
            projectile.X = 800f;
            Assert.False(projectile.ExpiredAfterMotion());
            projectile.X = 800.001f;
            Assert.True(projectile.ExpiredAfterMotion());
            projectile.X = -40f;
            Assert.False(projectile.ExpiredAfterMotion());
            projectile.X = -40.001f;
            Assert.True(projectile.ExpiredAfterMotion());
        }
    }

    [Fact]
    public void Puff_Age75DeathStillPrecedesBoardBounds()
    {
        var definition = Catalog.GetProjectile("PUFF");
        var puff = BattleProjectile.Create(7, definition, 300f, 317f, 2, 0f, 20, 0f, false, definition.RangeFlags);
        for (var i = 0; i < 74; i++)
        {
            puff.AdvanceMotion();
            Assert.False(puff.ExpiredAfterMotion());
        }
        Assert.Equal(74, puff.AgeTicks);
        Assert.Equal(300f, puff.X, 3); // well inside the board: death is the age limit, not a bound
        puff.AdvanceMotion();
        Assert.Equal(75, puff.AgeTicks);
        Assert.Equal(300f, puff.X, 3);
        Assert.True(puff.ExpiredAfterMotion());
    }

    [Fact]
    public void Puff_HardBoardBoundKillsBeforeAge75()
    {
        var definition = Catalog.GetProjectile("PUFF");
        var puff = BattleProjectile.Create(8, definition, 799f, 317f, 2, 3.33f, 20, 0f, false, definition.RangeFlags);
        puff.AdvanceMotion();
        Assert.Equal(1, puff.AgeTicks);
        Assert.Equal(802.33f, puff.X, 2);
        Assert.True(puff.ExpiredAfterMotion());
    }

    [Fact]
    public void LegacyProjectileMotionStep_UsesHard800AndLeftXPlus40_NotDefinitionMaxXOrOldMinus120()
    {
        var instance = new ProjectileInstance
        {
            Definition = new ProjectileDefinition { Id = "CUSTOM", Speed = 0.5f, MaxX = 900f },
            Direction = 1,
            X = 799.5f,
        };
        ProjectileMotion.Step(instance);
        Assert.Equal(800f, instance.X, 3);
        Assert.False(instance.Dead); // strict >800
        ProjectileMotion.Step(instance);
        Assert.Equal(800.5f, instance.X, 3);
        Assert.True(instance.Dead);

        instance.Dead = false;
        instance.Direction = -1;
        instance.X = -39f;
        ProjectileMotion.Step(instance); // -39.5: X+40=0.5, alive
        Assert.False(instance.Dead);
        ProjectileMotion.Step(instance); // -40.0: X+40=0 exactly, still alive
        Assert.Equal(-40f, instance.X, 3);
        Assert.False(instance.Dead);
        ProjectileMotion.Step(instance); // -40.5: X+40=-0.5 <0
        Assert.True(instance.Dead);
    }

    [Fact]
    public void LegacyTryFindHit_RejectsOutOfBoardOverlap_ButAcceptsOverlapAt799AndBelow()
    {
        var definition = new ProjectileDefinition { Id = "CUSTOM", Speed = 3.33f, MaxX = 900f };
        var target = new ProjectileTarget(7, 770f, 300f, 2, true); // body [806,848]
        var projectile = new ProjectileInstance { Definition = definition, Row = 2, X = 800.01f };
        Assert.True(ProjectileCollision.OverlapsZombieBody(projectile.X, target.X, peaFamily: true));
        Assert.False(ProjectileMotion.TryFindHit(projectile, new[] { target }, out _));

        projectile.X = 799.9f;
        Assert.True(ProjectileMotion.TryFindHit(projectile, new[] { target }, out var hit));
        Assert.Equal(7, hit.Handle);
    }
}
