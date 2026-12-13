using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class ZOrderTests
{
    [Fact]
    public void RowOffset_IsTenThousand() => Assert.Equal(10_000, ZOrder.RowOffset);

    [Fact]
    public void Make_CombinesRowLayerAndOffset()
    {
        Assert.Equal(302_000, ZOrder.Make(ZOrder.Plant, 0));
        Assert.Equal(332_000, ZOrder.Make(ZOrder.Plant, 3));
        Assert.Equal(332_005, ZOrder.Make(ZOrder.Plant, 3, 5));
    }

    [Fact]
    public void Layers_HaveExpectedOrdering()
    {
        Assert.True(ZOrder.Ground < ZOrder.Plant);
        Assert.True(ZOrder.Plant < ZOrder.Zombie);
        Assert.True(ZOrder.Zombie < ZOrder.Projectile);
        Assert.True(ZOrder.Projectile < ZOrder.LawnMower);
        Assert.True(ZOrder.LawnMower < ZOrder.Particle);
        Assert.True(ZOrder.Particle < ZOrder.Top);
        Assert.True(ZOrder.Top < ZOrder.Fog);
        Assert.True(ZOrder.Fog < ZOrder.UiTop);
        Assert.True(ZOrder.UiTop < ZOrder.ScreenFade);
    }

    [Fact]
    public void RowSorting_DominatesLayerSorting()
    {
        Assert.True(ZOrder.Make(ZOrder.Ground, 1) < ZOrder.Make(ZOrder.Zombie, 0));
        Assert.True(ZOrder.Make(ZOrder.Zombie, 0) < ZOrder.Make(ZOrder.Plant, 1));
    }
}
