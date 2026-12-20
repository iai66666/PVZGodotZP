using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r125: user-requested layer order for projectile ground shadows (PEA / SNOW_PEA / FIRE_PEA).
/// The dedicated per-row proxy sits at row*10+1 (EntityRoot-relative): strictly above every
/// plant slot row*10 (LilyPad, top plant, ordinary plant), tied with the unchanged zombie
/// slot row*10+1, and below mower/armor (+2), raised Squash / grave-rise particles (+3), dust
/// (+4), the next row's first slot and the cursor-preview/HUD bands. Only the row is an input.
/// </summary>
public class ProjectileShadowR125Tests
{
    private static readonly ActorCatalog Catalog = ActorCatalog.LoadEmbedded();

    private static ActorInstance SpawnPlant(NullActorHost host, string id, int column, int row, long handle = 1)
    {
        return ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle,
            host.GetGridPixelX(column), host.GetGridPixelY(column, row), row, column, true, host);
    }

    private static ActorInstance SpawnZombie(NullActorHost host, string id, float x, int row, long handle = 2)
    {
        return ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 11)]
    [InlineData(2, 21)]
    [InlineData(3, 31)]
    [InlineData(4, 41)]
    [InlineData(5, 51)]
    public void RowLayerZ_IsOnePerRow_AtRowTimesTenPlusOne(int row, int expected)
    {
        Assert.Equal(expected, ProjectileShadowLayerRules.RowLayerZ(row));
        Assert.Equal(row * ActorRenderOrderRules.RowStride + ActorRenderOrderRules.ZombieSlot,
            ProjectileShadowLayerRules.RowLayerZ(row));
        Assert.True(ProjectileShadowLayerRules.DrawsAboveRowPlants(row));
        Assert.True(ProjectileShadowLayerRules.StaysInsideOwnRowBand(row));
    }

    [Fact]
    public void DedicatedLayer_IsStrictlyAboveRealPlants_IncludingLilyPad_OnEveryBoardRow()
    {
        var host = new NullActorHost(0x12501u);
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var lily = SpawnPlant(host, "P_17", 2, row, 100 + row);
            var shooter = SpawnPlant(host, "P_01", 2, row, 200 + row);
            var zombie = SpawnZombie(host, "Z_01", 350f, row, 300 + row);
            var shadowZ = ProjectileShadowLayerRules.RowLayerZ(row);
            // Plant bodies (LilyPad and the top shooter share the one plant slot) keep row*10.
            Assert.Equal(row * 10, ActorRenderOrderRules.BattleZIndex(lily));
            Assert.Equal(row * 10, ActorRenderOrderRules.BattleZIndex(shooter));
            Assert.True(shadowZ > ActorRenderOrderRules.BattleZIndex(lily));
            Assert.True(shadowZ > ActorRenderOrderRules.BattleZIndex(shooter));
            // Zombies keep row*10+1. The shadow layer ties that slot but is installed before any
            // actor, so the equal-z tree order still paints the zombie (and its child layers) on top.
            Assert.Equal(row * 10 + 1, ActorRenderOrderRules.BattleZIndex(zombie));
            Assert.Equal(ActorRenderOrderRules.BattleZIndex(zombie), shadowZ);
        }
    }

    [Fact]
    public void DedicatedLayer_StaysBelowMower_ArmorDrop_RaisedSquash_Particles_AndNextRow()
    {
        var host = new NullActorHost(0x12502u);
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var shadowZ = ProjectileShadowLayerRules.RowLayerZ(row);
            // Mowers / armor-drop + limb particles / mower splash all keep their existing +2 slot.
            Assert.Equal(row * 10 + 2, row * 10 + ProjectileShadowLayerRules.MowerSlot);
            Assert.True(shadowZ < row * 10 + ProjectileShadowLayerRules.MowerSlot);
            // r124 raised Squash uses the source PARTICLE slot row*10+3: still above the shadow.
            var squash = SpawnPlant(host, "P_18", 4, row, 1000 + row);
            squash.State = SquashComponent.StateRising;
            var raised = ActorRenderOrderRules.BattleZIndex(squash);
            Assert.Equal(row * 10 + ActorRenderOrderRules.ParticleSlot, raised);
            Assert.True(shadowZ < raised);
            // Grave-rise particles / dust / the highest fwoosh-fire-impact slot stay above too.
            Assert.True(shadowZ < row * 10 + 3);
            Assert.True(shadowZ < row * 10 + 4);
            Assert.True(shadowZ <= row * 10 + ProjectileShadowLayerRules.HighestRowOffset);
            // The shadow stays in its own row band: below the next row's lowest slot (ice, -3),
            // and therefore also below the next row's plants (0) and zombies (+1).
            if (row < BoardGeometry.MaxRows - 1)
            {
                Assert.True(shadowZ < (row + 1) * 10 - 3);
                Assert.True(shadowZ < (row + 1) * 10);
                Assert.True(shadowZ < (row + 1) * 10 + 1);
            }
        }
    }

    [Fact]
    public void HighestRow_EffectiveShadowZ_StaysBelowPreviewAndHudBands()
    {
        // LevelLayerZ: EntityRoot=5, CursorPreview=64, HUD=TopUi=65, highest board item eff=63.
        const int entityRoot = 5;
        var eff = entityRoot + ProjectileShadowLayerRules.RowLayerZ(BoardGeometry.MaxRows - 1);
        Assert.Equal(56, eff);
        Assert.True(eff < 63);
        Assert.True(eff < 64); // cursor preview band
        Assert.True(eff < 65); // HUD / seed bank band
        Assert.True(ProjectileShadowLayerRules.RowLayerZ(BoardGeometry.MaxRows - 1)
            <= (BoardGeometry.MaxRows - 1) * 10 + ProjectileShadowLayerRules.HighestRowOffset);
    }

    [Fact]
    public void Rule_IsUniformPerRow_OnlyRowNumberIsAnInput_NoTerrainOrKindArgument()
    {
        var method = typeof(ProjectileShadowLayerRules).GetMethod(nameof(ProjectileShadowLayerRules.RowLayerZ))!;
        var parameter = Assert.Single(method.GetParameters());
        Assert.Equal(typeof(int), parameter.ParameterType);
        foreach (var terrain in Enum.GetValues<TerrainKind>())
        foreach (var row in Enumerable.Range(0, BoardGeometry.MaxRows))
        {
            _ = terrain;
            Assert.Equal(row * 10 + 1, ProjectileShadowLayerRules.RowLayerZ(row));
        }
        // The pool rows carry water and the land rows do not, yet the formula is identical.
        Assert.True(BoardGeometry.IsWaterRow(TerrainKind.Pool, 2) && BoardGeometry.IsWaterRow(TerrainKind.Pool, 3));
        Assert.False(BoardGeometry.IsWaterRow(TerrainKind.Pool, 0) || BoardGeometry.IsWaterRow(TerrainKind.Pool, 1) ||
                     BoardGeometry.IsWaterRow(TerrainKind.Pool, 4) || BoardGeometry.IsWaterRow(TerrainKind.Pool, 5));
        Assert.Equal(ProjectileShadowLayerRules.RowLayerZ(2), 21);
        Assert.Equal(ProjectileShadowLayerRules.RowLayerZ(3), 31);
    }
}
