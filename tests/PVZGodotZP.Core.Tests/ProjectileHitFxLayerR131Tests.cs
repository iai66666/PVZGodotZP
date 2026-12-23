using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r131: hit-particle render order is data-driven per hit row.
///   Projectile::DoImpact (Projectile.cpp:825-940) attaches the splat to the hit zombie
///   (line 931) or adds it at mRenderOrder+1 (line 935): it is drawn inside that zombie's row
///   band (above its body, below every item of the next row; row stride 10000 in the source).
///   The port's single global ProjectileParticles layer at relative ZIndex 45 (effective 50)
///   was below row5's plant (50 / eff55) and zombie (51 / eff56), which is the reported
///   "sixth row impact effects hidden behind the zombie" bug. r131 installs one layer per row
///   at row*10+2 (ProjectileParticlesRow_0..5, RowFilter = row).
/// </summary>
public class ProjectileHitFxLayerR131Tests
{
    private static readonly int[] Rows = { 0, 1, 2, 3, 4, 5 };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void RowLayerSitsAboveOwnPlantAndZombie_AndBelowEveryItemOfTheNextRow(int row)
    {
        var rel = ProjectileParticleLayerRules.RowLayerZ(row);

        // R14-V01 round30: expanded slot65 is above every same-row actor (incl Dancer arm14),
        // projectile50 and mower60; particle70/dust75/health85 stay above the hit layer.
        Assert.Equal(RowBandZ.HitParticle(row), rel);
        Assert.Equal(5 + RowBandZ.HitParticle(row), ProjectileParticleLayerRules.EffectiveRowLayerZ(row));
        Assert.True(rel > RowBandZ.Plant(row), "hit row layer must be above its own plant slot");
        Assert.True(rel > RowBandZ.ZombieBody(row), "hit row layer must be above its own ordinary zombie body slot");
        Assert.True(rel > RowBandZ.DancerArm(row), "hit row layer must be above Dancer head/body/arm");
        Assert.True(rel > RowBandZ.DancerArm(row), "hit row layer must be above Dancer arm");
        Assert.True(rel < RowBandZ.Projectile(row), "hit layer stays below projectile (attached splat inside zombie band; old r131 order)");
        Assert.True(rel < RowBandZ.Mower(row), "hit layer stays below mower");
        Assert.Equal(31, RowBandZ.HitParticleSlot - RowBandZ.HighestActorSlot);

        // Not one slot of the next row may be covered: next row starts at its ice slot.
        Assert.True(rel < RowBandZ.Ice(row + 1), "row layer must stay below the next row's first board slot");
        Assert.True(rel < RowBandZ.Plant(row + 1), "row layer must stay below the next row's plants");
        Assert.True(rel < RowBandZ.ZombieBody(row + 1), "row layer must stay below the next row's zombies");

        // Same-row layers above the hit particle keep source order: rising Squash/particles,
        // dust and fire/fwoosh impact.
        Assert.True(rel < RowBandZ.Particle(row));
        Assert.True(rel < RowBandZ.Dust(row));
        Assert.True(rel < RowBandZ.HighestEffect(row));

        Assert.True(ProjectileParticleLayerRules.IsBattleRow(row));
        Assert.True(ProjectileParticleLayerRules.AboveSameRowZombie(row));
        Assert.True(ProjectileParticleLayerRules.StaysInsideOwnRowBand(row));
        Assert.Equal(RowBandZ.Ice(row + 1), ProjectileParticleLayerRules.NextRowFirstZ(row));
    }

    [Fact]
    public void Row5Fix_BeforeGlobal45WasBelowRow5Zombie_AfterRow5LayerIsAboveItAndBelowPreviewAndHud()
    {
        const int entityRoot = 5;
        const int legacyRelative = 45; // ProjectileParticleLayerInstaller.ParticleRenderOrder (legacy global layer)

        // Before: EntityRoot 5 + 45 = 50 < row5 old plant 55 < row5 old zombie 56. That was the bug.
        Assert.Equal(50, entityRoot + legacyRelative);
        Assert.True(entityRoot + legacyRelative < entityRoot + 5 * 10);
        Assert.True(entityRoot + legacyRelative < entityRoot + 5 * 10 + 1);

        // After expanded map: 5 + (5*100+65) = 570 > row5 ordinary zombie body510/head511/Dancer body513.
        Assert.Equal(550, entityRoot + ProjectileParticleLayerRules.RowLayerZ(5));
        Assert.True(entityRoot + ProjectileParticleLayerRules.RowLayerZ(5) > entityRoot + RowBandZ.DancerArm(5));

        // No next row exists for row5; expanded board/UI seam: HighestBoardZ=5+5*100+85=590,
        // CursorPreview=591, TopUi/Hud=592.
        const int highestBoardZ = entityRoot + 5 * RowBandZ.Stride + RowBandZ.HighestRowOffset;
        const int cursorPreview = highestBoardZ + 1;
        const int hud = cursorPreview + 1;
        Assert.Equal(590, highestBoardZ);
        Assert.Equal(591, cursorPreview);
        Assert.Equal(592, hud);
        foreach (var row in Rows)
        {
            var eff = ProjectileParticleLayerRules.EffectiveRowLayerZ(row);
            Assert.True(eff < highestBoardZ, "row layer must stay inside the expanded board band");
            Assert.True(eff < cursorPreview, "row layer must stay below the cursor/preview band");
            Assert.True(eff < hud, "row layer must stay below the HUD band");
        }
        Assert.Equal(550, Rows.Max(ProjectileParticleLayerRules.EffectiveRowLayerZ));
        // The legacy global installer slot remains a public constant: the new layer lives at row*100+65.
        Assert.NotEqual(legacyRelative, ProjectileParticleLayerRules.RowLayerZ(5));
        Assert.Equal(545, ProjectileParticleLayerRules.RowLayerZ(5));
        Assert.Equal(45, ProjectileParticleLayerRules.HitParticleSlot);
        Assert.Equal(6, ProjectileParticleLayerRules.RowCount);
    }

    [Fact]
    public void RowFilter_DrawsEverySplatKindOnItsOwnRowLayerOnly()
    {
        var system = new ProjectileParticleSystem(seed: 13101u);
        system.Spawn(ProjectileSplatKind.Puff, 100f, 300f, 0);
        system.Spawn(ProjectileSplatKind.SnowPea, 200f, 360f, 2);
        system.Spawn(ProjectileSplatKind.Pea, 420f, 420f, 5);
        var items = system.RenderItems;

        Assert.NotEmpty(items);
        Assert.Contains(items, p => p.Row == 0 && p.Texture == "PuffShroomPuff2.png");
        Assert.Contains(items, p => p.Row == 2 && p.Texture == "SnowPeaSplats.png");
        Assert.Contains(items, p => p.Row == 5 && p.Texture == "PeaSplats.png");

        foreach (var row in Rows)
        {
            var selected = items.Where(p => ProjectileParticleLayerRules.Draws(row, p.Row)).ToList();
            Assert.All(selected, p => Assert.Equal(row, p.Row));
            if (row == 0) Assert.All(selected, p => Assert.Equal("PuffShroomPuff2.png", p.Texture));
            if (row == 2) Assert.All(selected, p => Assert.StartsWith("SnowPea", p.Texture));
            if (row == 5) Assert.All(selected, p => Assert.True(p.Texture is "PeaSplats.png" or "PeaParticles.png"));
            if (row is 1 or 3 or 4) Assert.Empty(selected);
        }

        // The row5 layer owns the real Pea splat cel (24x24 flash) plus its bits; it is non-empty.
        Assert.NotEmpty(items.Where(p => ProjectileParticleLayerRules.Draws(5, p.Row)));
        Assert.Contains(items, p => p.Row == 5 && p.Texture == "PeaSplats.png" && p.CelWidth == 24 && p.CelHeight == 24);
    }

    [Fact]
    public void RowLayersPartitionEveryLiveRenderItem_ExactlyOnce_AcrossTicks()
    {
        var system = new ProjectileParticleSystem(seed: 13102u);
        foreach (var row in Rows)
            system.Spawn(ProjectileSplatKind.Pea, 260f + row * 7f, 240f + row * 60f, row);

        var sawRow5Splat = false;
        var sawRow5Bits = false;
        for (var tick = 0; tick < 26; tick++)
        {
            var items = system.RenderItems;
            var selectedPerLayer = new List<ProjectileParticleSprite>[ProjectileParticleLayerRules.RowCount];
            var total = 0;
            foreach (var row in Rows)
            {
                var selected = items.Where(p => ProjectileParticleLayerRules.Draws(row, p.Row)).ToList();
                Assert.All(selected, p => Assert.Equal(row, p.Row));
                selectedPerLayer[row] = selected;
                total += selected.Count;
            }
            // No item is dropped by the six layers and no item is drawn by two layers.
            Assert.Equal(items.Count, total);
            Assert.Equal(items.Count, items.Select((p, i) => i).Count());
            foreach (var item in items)
                Assert.Equal(1, Rows.Count(row => ProjectileParticleLayerRules.Draws(row, item.Row)));
            if (tick == 0)
            {
                foreach (var row in Rows)
                    Assert.NotEmpty(selectedPerLayer[row]);
                sawRow5Splat = selectedPerLayer[5].Any(p => p.Texture == "PeaSplats.png");
                sawRow5Bits = selectedPerLayer[5].Any(p => p.Texture == "PeaParticles.png");
            }
            if (tick == 19)
                Assert.Empty(selectedPerLayer[5]); // 20-tick splat/bits expired; other layers share the same duration
            system.Advance();
        }
        Assert.True(sawRow5Splat);
        Assert.True(sawRow5Bits);
        Assert.Equal(0, system.ActiveEffects);
        Assert.Empty(system.RenderItems);
    }

    [Fact]
    public void OutOfRangeSpriteRows_AreDrawnByNoRowLayer()
    {
        // A row layer only accepts sprites whose Row equals its own row. A malformed/out-of-band
        // sprite row (negative, >= MaxRows) must not leak into any layer or into another row.
        foreach (var badRow in new[] { -3, -1, ProjectileParticleLayerRules.RowCount, 99 })
        {
            Assert.False(ProjectileParticleLayerRules.IsBattleRow(badRow));
            Assert.DoesNotContain(Rows, row => ProjectileParticleLayerRules.Draws(row, badRow));
        }
        foreach (var row in Rows)
            Assert.True(ProjectileParticleLayerRules.IsBattleRow(row));
        Assert.False(ProjectileParticleLayerRules.Draws(5, 4));
        Assert.False(ProjectileParticleLayerRules.Draws(0, 5));
        Assert.True(ProjectileParticleLayerRules.Draws(5, 5));
    }

    [Fact]
    public void ThreepeaterOffRowPea_CarriesItsTargetRow_AndIsDrawnByThatRowLayerAboveItsTargetZombie()
    {
        var definition = new ProjectileDefinition { Id = "PEA", Damage = 20 };
        var offRow = new ThreepeaterPeaProjectile(1, definition, 140f, 400f, 5, 3.33f, 20, 400f, false,
            DamageRangeFlags.Ground, velocityY: 3f);
        Assert.Equal(5, offRow.Row); // Fire(theRow=rowBelow/rowAbove): the projectile stays in the target lane
        Assert.Equal(ProjectileSplatKind.Pea, offRow.SplatKind);
        Assert.Equal(ProjectileMotionKind.Threepeater, offRow.Motion);

        var system = new ProjectileParticleSystem(seed: 13103u);
        system.Spawn(offRow.SplatKind, 480f, 400f, offRow.Row);
        var items = system.RenderItems;
        Assert.NotEmpty(items);
        Assert.All(items, p => Assert.Equal(5, p.Row));
        Assert.All(items, p => Assert.True(ProjectileParticleLayerRules.Draws(5, p.Row)));
        Assert.DoesNotContain(items, p => Rows.Where(r => r != 5).Any(r => ProjectileParticleLayerRules.Draws(r, p.Row)));
        Assert.True(ProjectileParticleLayerRules.RowLayerZ(offRow.Row) > RowBandZ.ZombieBody(offRow.Row));
        Assert.True(ProjectileParticleLayerRules.StaysInsideOwnRowBand(offRow.Row));

        // The straight middle head of the same volley uses its own row (row5) too; an off-row pea
        // targeting row4 must land in the row4 band, not row5's.
        var row4 = new ThreepeaterPeaProjectile(2, definition, 140f, 330f, 4, 3.33f, 20, 330f, false,
            DamageRangeFlags.Ground, velocityY: -3f);
        Assert.Equal(4, row4.Row);
        Assert.Equal(ProjectileSplatKind.Pea, row4.SplatKind);
        Assert.True(ProjectileParticleLayerRules.RowLayerZ(row4.Row) < RowBandZ.Plant(5));
        Assert.True(ProjectileParticleLayerRules.RowLayerZ(row4.Row) > RowBandZ.ZombieBody(row4.Row));
    }

    [Fact]
    public void FirePea_HasNoSplatParticleItem_AndItsRowPlusEightImpactReanimationIsAlreadyAboveTheSameRowZombie()
    {
        var definition = new ProjectileDefinition { Id = "FIRE_PEA", Damage = 40 };
        var fire = new FirePeaProjectile(7, definition, 300f, 400f, 5, 3.33f, 40, 400f, false, DamageRangeFlags.Ground);
        Assert.Equal(5, fire.Row);
        // FIRE_PEA never reaches SpawnProjectileHitParticles: SplatKind None -> no RenderItems from the splat pool.
        Assert.Equal(ProjectileSplatKind.None, fire.SplatKind);
        Assert.Null(ProjectileParticleCatalog.Get(fire.SplatKind));
        var system = new ProjectileParticleSystem(seed: 13104u);
        system.Spawn(fire.SplatKind, 300f, 400f, fire.Row);
        Assert.Equal(0, system.ActiveEffects);
        Assert.Empty(system.RenderItems);

        // Its real hit FX is the FireballImpact reanim at expanded highest row slot85:
        // row5: 585 relative / 590 effective > all actor/projectile/mower/hit/particle layers; < preview591 < HUD592.
        Assert.Equal(85, ProjectileParticleLayerRules.HighestRowOffset);
        Assert.Equal(585, RowBandZ.HighestEffect(fire.Row));
        Assert.True(RowBandZ.HighestEffect(fire.Row) > RowBandZ.DancerArm(fire.Row));
        Assert.Equal(590, 5 + RowBandZ.HighestEffect(fire.Row));
        Assert.True(5 + RowBandZ.HighestEffect(fire.Row) < 591);
        Assert.True(5 + RowBandZ.HighestEffect(fire.Row) < 592);
        Assert.True(ProjectileParticleLayerRules.RowLayerZ(fire.Row) < RowBandZ.HighestEffect(fire.Row));
    }

    [Fact]
    public void RowRuleHasNoTerrainLevelOrActorBranch_AndPoolWaterRowsUseTheSameBand()
    {
        // The pure rule takes only the hit row. Every row uses the same formula: there is no
        // terrain/level/plant/projectile-id input anywhere in ProjectileParticleLayerRules.
        var methods = typeof(ProjectileParticleLayerRules).GetMethods(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly);
        foreach (var m in methods)
        {
            if (m.Name is nameof(ProjectileParticleLayerRules.RowLayerZ) or nameof(ProjectileParticleLayerRules.EffectiveRowLayerZ)
                or nameof(ProjectileParticleLayerRules.NextRowFirstZ) or nameof(ProjectileParticleLayerRules.AboveSameRowZombie)
                or nameof(ProjectileParticleLayerRules.StaysInsideOwnRowBand) or nameof(ProjectileParticleLayerRules.IsBattleRow)
                or nameof(ProjectileParticleLayerRules.Draws))
                Assert.All(m.GetParameters(), p => Assert.Equal(typeof(int), p.ParameterType));
        }
        // 3-1 is a 6-row pool board: water rows 2 and 3 have no special layer.
        foreach (var waterRow in new[] { 2, 3 })
        {
            Assert.Equal(RowBandZ.HitParticle(waterRow), ProjectileParticleLayerRules.RowLayerZ(waterRow));
            Assert.True(ProjectileParticleLayerRules.RowLayerZ(waterRow) < RowBandZ.Ice(waterRow + 1));
        }
        // 5-row non-pool boards simply never spawn rows 5; rows 0..4 keep the identical values.
        Assert.Equal(new[] { 45, 145, 245, 345, 445, 545 }, Rows.Select(ProjectileParticleLayerRules.RowLayerZ).ToArray());
        Assert.Equal(new[] { 50, 150, 250, 350, 450, 550 }, Rows.Select(ProjectileParticleLayerRules.EffectiveRowLayerZ).ToArray());
        Assert.DoesNotContain(methods, m => m.GetParameters().Any(p => p.ParameterType == typeof(string) || p.ParameterType == typeof(TerrainKind)));
    }
}
