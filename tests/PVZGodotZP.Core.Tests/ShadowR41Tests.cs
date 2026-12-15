using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 plant shadow anchor regression. Source FUN_005127c0 is top-left at scale 1, and
/// original Plant::DrawShadow anchors are relative to (mX,mY). Godot plants spawn at
/// rowY-3 (original mY=rowY), so every plant definition stores the actor-local top-left
/// with +3 on Y (generic (-3,51) -> (-3,54); Chomper (-21,57) -> (-21,60)).
/// </summary>
public class ShadowR41Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void EveryPlantShadow_UsesActorLocalTopLeft_WithRowYMinus3OriginCorrection()
    {
        var shadowed = Catalog.Plants.Where(p => p.Shadow is not null).ToList();
        Assert.Equal(8, shadowed.Count);
        foreach (var plant in shadowed)
        {
            var shadow = plant.Shadow!;
            Assert.Equal("actor", shadow.Layer);
            Assert.Equal("plantshadow.png", shadow.Texture);
            Assert.Equal(1f, shadow.ScaleX);
            Assert.Equal(1f, shadow.ScaleY);
            Assert.Equal(0, shadow.ZIndex);
            if (plant.LegacyId == "CHOMPER")
            {
                // Source special branch (-21,57) + Godot rowY-3 plant origin.
                Assert.Equal(-21f, shadow.OffsetX);
                Assert.Equal(60f, shadow.OffsetY);
            }
            else
            {
                // Source generic (-3,51) + Godot rowY-3 plant origin.
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(54f, shadow.OffsetY);
            }
        }
    }

    [Fact]
    public void PotatoMine_BodyScaleAndOffset_DoNotChangeActorLocalShadowDefinition()
    {
        var mine = Catalog.Plants.Single(p => p.LegacyId == "POTATO_MINE");
        Assert.Equal(0.8f, mine.Reanim!.ScaleX, 3);
        Assert.Equal(0.8f, mine.Reanim.ScaleY, 3);
        Assert.Equal(12f, mine.Reanim.OffsetX, 3);
        Assert.Equal(12f, mine.Reanim.OffsetY, 3);
        Assert.Equal(-3f, mine.Shadow!.OffsetX, 3);
        Assert.Equal(54f, mine.Shadow.OffsetY, 3);
        Assert.Equal(1f, mine.Shadow.ScaleX, 3);
        Assert.Equal(1f, mine.Shadow.ScaleY, 3);
    }

    [Fact]
    public void Chomper_KeepsSpecialSourceTopLeft_ShiftedByPlantOriginOnly()
    {
        var chomper = Catalog.Plants.Single(p => p.LegacyId == "CHOMPER");
        Assert.Equal(-21f, chomper.Shadow!.OffsetX, 3);
        Assert.Equal(60f, chomper.Shadow.OffsetY, 3);
        Assert.Equal(57f + 3f, chomper.Shadow.OffsetY, 3);
        Assert.Equal(1f, chomper.Shadow.ScaleX, 3);
    }
}
