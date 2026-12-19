using System;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r118: the hard-coded 800 projectile despawn bound becomes a real-view window on widescreen.
/// 4:3 stays exactly the original rule (X &gt; 800 || X + 40 &lt; 0); 16:9 (visible world
/// [-133, 933]) despawns at 933 + 50 = 983 (the same right boundary as r113's rolling nut) and
/// at X + 40 &lt; -133 on the left. No definition MaxX / age / hit rule is changed.
/// </summary>
public class ProjectileWidescreenR118Tests
{
    private static readonly ActorCatalog Catalog = ActorCatalog.LoadEmbedded();
    private static readonly ProjectileDespawnWindow Wide16x9 =
        ProjectileDespawnWindow.ForVisibleStage(-133f, 933f);
    private static readonly string[] AllIds = { "PEA", "SNOW_PEA", "PUFF", "SCAREDY_PUFF", "FIRE_PEA" };

    private static BattleProjectile Create(ProjectileDefinition d, float x = 100f) =>
        BattleProjectile.Create(1, d, x, 300f, 2, 3.33f, 20, 0f, false, d.RangeFlags);

    [Fact]
    public void LegacyWindow_IsExactOriginal_AndAnyNonWideStageKeepsIt()
    {
        Assert.Equal(0f, ProjectileDespawnWindow.Legacy.Left);
        Assert.Equal(800f, ProjectileDespawnWindow.Legacy.Right);
        Assert.Equal(ProjectileDespawnWindow.Legacy, ProjectileDespawnWindow.ForVisibleStage(0f, 800f));
        Assert.Equal(ProjectileDespawnWindow.Legacy, ProjectileDespawnWindow.ForVisibleStage(-10f, 799f));
    }

    [Fact]
    public void Wide16x9_Window_IsVisibleSpanPlus50RightMargin()
    {
        Assert.Equal(-133f, Wide16x9.Left);
        Assert.Equal(983f, Wide16x9.Right);
        Assert.Equal(50f, ProjectileDespawnWindow.VisibleRightMargin);
        // 1920x1080 measures the same 1066x600 logical viewport -> the same window.
        Assert.Equal(Wide16x9, ProjectileDespawnWindow.ForVisibleStage(-133f, 933f));
        // a wide right edge with no negative left still never moves the left bound inward
        Assert.Equal(0f, ProjectileDespawnWindow.ForVisibleStage(25f, 933f).Left);
    }

    [Fact]
    public void EveryCatalogProjectile_LegacyBoundary_StillExact()
    {
        foreach (var id in AllIds)
        {
            var p = Create(Catalog.GetProjectile(id));
            p.X = 800f; Assert.False(p.ExpiredAfterMotion());
            p.X = 800.001f; Assert.True(p.ExpiredAfterMotion());
            p.X = -40f; Assert.False(p.ExpiredAfterMotion());
            p.X = -40.001f; Assert.True(p.ExpiredAfterMotion());
            // the parameterless overload is the 4:3 window too
            Assert.True(p.ExpiredAfterMotion(ProjectileDespawnWindow.Legacy));
        }
    }

    [Fact]
    public void EveryCatalogProjectile_WideWindow_ExpiresAt983_NotAt800()
    {
        foreach (var id in AllIds)
        {
            var p = Create(Catalog.GetProjectile(id));
            p.X = 800f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = 800.001f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = 933f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = 982.999f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = 983f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = 983.001f; Assert.True(p.ExpiredAfterMotion(Wide16x9));
            // the window overload never changes the original 4:3 answer
            Assert.True(p.ExpiredAfterMotion());
        }
    }

    [Fact]
    public void ThreepeaterOffRow_UsesSameWideWindow()
    {
        var d = Catalog.GetProjectile("PEA");
        var off = BattleProjectile.Create(9, d, 950f, 300f, 1, 3.33f, 20, 0f, false, d.RangeFlags,
            velocityY: 3f, threepeaterMotion: true, velocityYDecay: 0.97f);
        Assert.IsType<ThreepeaterPeaProjectile>(off);
        Assert.False(off.ExpiredAfterMotion(Wide16x9));
        off.AdvanceMotion();
        Assert.Equal(950f + 3.33f, off.X, 3);
        off.X = 983f; Assert.False(off.ExpiredAfterMotion(Wide16x9));
        off.X = 983.001f; Assert.True(off.ExpiredAfterMotion(Wide16x9));
        Assert.True(off.ExpiredAfterMotion());
    }

    [Fact]
    public void Puff_Age75DeathStillApplies_UnderWideWindow()
    {
        var d = Catalog.GetProjectile("PUFF");
        var puff = BattleProjectile.Create(7, d, 600f, 317f, 2, 3.33f, 20, 0f, false, d.RangeFlags);
        for (var i = 0; i < 74; i++)
        {
            puff.AdvanceMotion();
            Assert.False(puff.ExpiredAfterMotion(Wide16x9));
        }
        Assert.Equal(74, puff.AgeTicks);
        Assert.True(puff.X < 983f); // inside the wide window: death is the age limit
        puff.AdvanceMotion();
        Assert.Equal(75, puff.AgeTicks);
        Assert.True(puff.X < 983f);
        Assert.True(puff.ExpiredAfterMotion(Wide16x9));
        Assert.True(puff.ExpiredAfterMotion());
    }

    [Fact]
    public void Puff_WideBoundary_WhenYoung()
    {
        var d = Catalog.GetProjectile("PUFF");
        var puff = Create(d, 980f);
        puff.AdvanceMotion(); // 983.33 > 983 at age 1
        Assert.Equal(1, puff.AgeTicks);
        Assert.True(puff.ExpiredAfterMotion(Wide16x9));
        Assert.True(puff.ExpiredAfterMotion()); // same X would also be >800 in the 4:3 window
    }

    [Fact]
    public void LeftBoundary_Wide_UsesRealVisibleLeft()
    {
        foreach (var id in AllIds)
        {
            var p = Create(Catalog.GetProjectile(id));
            p.X = -133f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = -172.999f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = -173f; Assert.False(p.ExpiredAfterMotion(Wide16x9)); // X+40 == Left is alive
            p.X = -173.001f; Assert.True(p.ExpiredAfterMotion(Wide16x9));
            // the old 4:3 window would already have killed it at X < -40
            p.X = -40.001f; Assert.True(p.ExpiredAfterMotion());
            p.X = -40.001f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
        }
    }

    [Fact]
    public void CustomMaxX_StillIgnored_ByWindowedGate()
    {
        foreach (var d in new[]
                 {
                     new ProjectileDefinition { Id = "CUSTOM_PEA", MaxX = 5000f },
                     new ProjectileDefinition { Id = "CUSTOM_STRAIGHT_SPORE", MaxX = 5000f, Family = ProjectileFamily.Spore },
                     new ProjectileDefinition { Id = "CUSTOM_PUFF", MaxX = 5000f, Family = ProjectileFamily.Spore, Motion = ProjectileMotionKind.Puff, MaxAgeTicks = 75 },
                 })
        {
            var p = Create(d);
            p.X = 983f; Assert.False(p.ExpiredAfterMotion(Wide16x9));
            p.X = 983.001f; Assert.True(p.ExpiredAfterMotion(Wide16x9));
            p.X = 800.001f; Assert.True(p.ExpiredAfterMotion());
        }
    }
}
