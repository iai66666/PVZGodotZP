using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r134: the projectile body (PEA / SNOW_PEA / PUFF / SCAREDY_PUFF cel layers, plus FIRE_PEA's
/// REANIM_FIRE_PEA ReanimPlayer) is drawn in a per-hit-row band at EntityRoot-relative
/// ZIndex = row*10+2 (effective 7,17,27,37,47,57) instead of the single legacy Z=44 layer
/// (effective 49, which was below row5 plant 50/eff55 and zombie 51/eff56).
///   Source order: RENDER_LAYER_PLANT 302000 &lt; ZOMBIE 303000 &lt; PROJECTILE 305000 &lt;
///   LAWN_MOWER 306000 &lt; PARTICLE 307000; Board::MakeRenderOrder = row*10000 + layer + offset.
///   The r131 hit-particle layers share the same row*10+2 slot but live in EntityLayer, before
///   the ProjectileLayer controller in tree order, so the projectile body paints above the splat.
/// </summary>
public class ProjectileRowLayerR134Tests
{
    private static readonly int[] Rows = { 0, 1, 2, 3, 4, 5 };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ProjectileRowLayerSitsAboveOwnActors_AndBelowNextRowAndRowEffects(int row)
    {
        var rel = ProjectileRowLayerRules.RowLayerZ(row);
        Assert.Equal(row * 10 + 2, rel);
        Assert.Equal(5 + row * 10 + 2, ProjectileRowLayerRules.EffectiveRowLayerZ(row));

        // Above same-row plant (row*10+0) and zombie body (row*10+1), and above r131 hit particles at the same slot.
        Assert.True(rel > row * 10);
        Assert.True(rel > row * 10 + 1);
        Assert.Equal(ProjectileParticleLayerRules.RowLayerZ(row), rel);
        Assert.True(ProjectileRowLayerRules.AboveSameRowActors(row));

        // Never the next row: its band starts at (row+1)*10-3 (ice/crater/grave); plants +10, zombies +11.
        Assert.True(rel < (row + 1) * 10 - 3);
        Assert.True(rel < (row + 1) * 10);
        Assert.True(rel < (row + 1) * 10 + 1);
        Assert.Equal((row + 1) * 10 - 3, ProjectileRowLayerRules.NextRowFirstZ(row));
        Assert.True(rel < row * 10 + 3); // grave-rise / rising Squash (r124)
        Assert.True(rel < row * 10 + 4); // dust / stage particles
        Assert.True(rel < row * 10 + 8); // fire impact / fwoosh
        Assert.True(ProjectileRowLayerRules.StaysInsideOwnRowBand(row));
        Assert.True(ProjectileRowLayerRules.IsBattleRow(row));
    }

    [Fact]
    public void Row5Fix_Legacy44WasBelowRow5PlantAndZombie_NewRow5LayerIsAboveThemAndBelowPreviewAndHud()
    {
        const int entityRoot = 5;
        // before: legacy global layer 5+44 = 49 < row5 plant 50/eff55 < row5 zombie 51/eff56 (the bug)
        Assert.Equal(49, entityRoot + ProjectileRowLayerRules.LegacyGlobalZ);
        Assert.True(entityRoot + ProjectileRowLayerRules.LegacyGlobalZ < entityRoot + 5 * 10);
        Assert.True(entityRoot + ProjectileRowLayerRules.LegacyGlobalZ < entityRoot + 5 * 10 + 1);
        // old global was above row0..3 next-row actors: eff 49 > 5 + (row+1)*10 (+1)
        for (var row = 0; row < 4; row++)
            Assert.True(entityRoot + ProjectileRowLayerRules.LegacyGlobalZ > entityRoot + (row + 1) * 10 + 1);

        // after: row is its own layer at 52 rel / 57 eff = above row5 plant 55 and zombie 56.
        Assert.Equal(52, ProjectileRowLayerRules.RowLayerZ(5));
        Assert.Equal(57, ProjectileRowLayerRules.EffectiveRowLayerZ(5));
        Assert.True(entityRoot + ProjectileRowLayerRules.RowLayerZ(5) > entityRoot + 5 * 10 + 1);
        Assert.True(entityRoot + ProjectileRowLayerRules.RowLayerZ(5) > entityRoot + 5 * 10);

        // board/UI seam constants unchanged: HighestBoardZ 63, CursorPreview 64, TopUi/Hud 65.
        const int highestBoardZ = entityRoot + 5 * 10 + 8;
        const int cursorPreview = highestBoardZ + 1;
        const int hud = cursorPreview + 1;
        Assert.Equal(63, highestBoardZ);
        Assert.Equal(64, cursorPreview);
        Assert.Equal(65, hud);
        foreach (var row in Rows)
        {
            var eff = ProjectileRowLayerRules.EffectiveRowLayerZ(row);
            Assert.True(eff < highestBoardZ);
            Assert.True(eff < cursorPreview);
            Assert.True(eff < hud);
        }
        Assert.Equal(57, Rows.Max(ProjectileRowLayerRules.EffectiveRowLayerZ));
        Assert.Equal(new[] { 7, 17, 27, 37, 47, 57 }, Rows.Select(ProjectileRowLayerRules.EffectiveRowLayerZ).ToArray());
        Assert.Equal(new[] { 2, 12, 22, 32, 42, 52 }, Rows.Select(ProjectileRowLayerRules.RowLayerZ).ToArray());
    }

    [Fact]
    public void LegacyControllerStaysAt44_AndChildRelativeZIsNegativeButSumsToTheRowBand()
    {
        // The old _projectileLayer controller keeps Z=44 for old probes; its row children carry a
        // negative relative z. effective = EntityRoot(5) + controller(44) + childZ = 7..57.
        Assert.Equal(44, ProjectileRowLayerRules.LegacyGlobalZ);
        Assert.Equal(new[] { -42, -32, -22, -12, -2, 8 }, Rows.Select(ProjectileRowLayerRules.ChildZRelativeToLegacyController).ToArray());
        foreach (var row in Rows)
        {
            var childZ = ProjectileRowLayerRules.ChildZRelativeToLegacyController(row);
            Assert.InRange(childZ, -4096, 4096);
            Assert.Equal(ProjectileRowLayerRules.RowLayerZ(row), ProjectileRowLayerRules.LegacyGlobalZ + childZ);
            Assert.Equal(ProjectileRowLayerRules.EffectiveRowLayerZ(row), 5 + 44 + childZ);
            // The legacy controller itself would be at eff49 (the old bug value) but it no longer draws.
            Assert.InRange(childZ, -42, 8);
        }
        Assert.Equal("ProjectileLayerRow_", ProjectileRowLayerRules.RowLayerPrefix);
        Assert.Equal(6, ProjectileRowLayerRules.RowCount);
        Assert.Equal(2, ProjectileRowLayerRules.ProjectileSlot);
    }

    [Fact]
    public void FirePeaReanimUsesTheSameRowBandAsTheRowCelLayer_NotGlobal44()
    {
        foreach (var row in Rows)
        {
            Assert.Equal(ProjectileRowLayerRules.RowLayerZ(row), ProjectileRowLayerRules.FireReanimZ(row));
            Assert.Equal(5 + row * 10 + 2, 5 + ProjectileRowLayerRules.FireReanimZ(row));
            Assert.NotEqual(44, ProjectileRowLayerRules.FireReanimZ(row));
        }
        // row5 FIRE_PEA visual: 52 rel/57 eff > row5 zombie 51/eff56, < preview 64 / HUD 65.
        Assert.Equal(52, ProjectileRowLayerRules.FireReanimZ(5));
        Assert.True(5 + ProjectileRowLayerRules.FireReanimZ(5) > 5 + 5 * 10 + 1);
        Assert.True(5 + ProjectileRowLayerRules.FireReanimZ(5) < 64);
        Assert.True(5 + ProjectileRowLayerRules.FireReanimZ(5) < 65);
    }

    [Fact]
    public void RowFilterDrawsEachProjectileOnlyOnItsOwnRow()
    {
        var def = new ProjectileDefinition { Id = "PEA", Damage = 20 };
        BattleProjectile[] projectiles =
        {
            new PeaProjectile(1, def, 100f, 120f, 0, 3.33f, 20, 167f, false, DamageRangeFlags.Ground),
            new SnowPeaProjectile(2, new ProjectileDefinition { Id = "SNOW_PEA", Damage = 20, ChillTicks = 1000 }, 100f, 205f, 1, 3.33f, 20, 252f, false, DamageRangeFlags.Ground),
            new ThreepeaterPeaProjectile(3, def, 140f, 330f, 4, 3.33f, 20, 330f, false, DamageRangeFlags.Ground, velocityY: -3f),
            new ThreepeaterPeaProjectile(4, def, 140f, 400f, 5, 3.33f, 20, 400f, false, DamageRangeFlags.Ground, velocityY: 3f),
            new PuffProjectile(5, new ProjectileDefinition { Id = "PUFF", Family = ProjectileFamily.Spore, Motion = ProjectileMotionKind.Puff }, 120f, 520f, 5, 3.33f, 20, 572f, false, DamageRangeFlags.Ground),
            new StraightSporeProjectile(6, new ProjectileDefinition { Id = "SCAREDY_PUFF", Family = ProjectileFamily.Spore }, 120f, 290f, 2, 3.33f, 20, 337f, false, DamageRangeFlags.Ground),
            new FirePeaProjectile(7, new ProjectileDefinition { Id = "FIRE_PEA", Family = ProjectileFamily.Fireball, Damage = 40 }, 300f, 520f, 5, 3.33f, 40, 572f, false, DamageRangeFlags.Ground),
        };
        var expectedCounts = new[] { 1, 1, 1, 0, 1, 3 };
        for (var row = 0; row < 6; row++)
        {
            var selected = projectiles.Where(p => ProjectileRowLayerRules.Draws(row, p.Row)).ToList();
            Assert.Equal(expectedCounts[row], selected.Count);
            Assert.All(selected, p => Assert.Equal(row, p.Row));
            if (row == 5)
            {
                Assert.Contains(selected, p => p is FirePeaProjectile);
                Assert.Contains(selected, p => p is PeaProjectile && p is not FirePeaProjectile); // threepeater off-row target-row 5
                Assert.Contains(selected, p => p is PuffProjectile);
            }
            if (row == 4) Assert.Contains(selected, p => p is ThreepeaterPeaProjectile);
        }
        // every projectile is drawn by exactly one row layer
        foreach (var p in projectiles)
            Assert.Equal(1, Rows.Count(row => ProjectileRowLayerRules.Draws(row, p.Row)));
        // the FIRE_PEA reanim is placed at the same band as its row layer
        foreach (var p in projectiles.OfType<FirePeaProjectile>())
            Assert.Equal(ProjectileRowLayerRules.RowLayerZ(p.Row), ProjectileRowLayerRules.FireReanimZ(p.Row));
    }

    [Fact]
    public void PeaConvertedInPlaceByTorchwood_KeepsItsRow_AndFireVisualGetsTheRowBand()
    {
        var peaDef = new ProjectileDefinition { Id = "PEA", Damage = 20 };
        var fireDef = new ProjectileDefinition { Id = "FIRE_PEA", Family = ProjectileFamily.Fireball, Damage = 40 };
        foreach (var row in new[] { 0, 4, 5 })
        {
            var pea = new PeaProjectile(11, peaDef, 300f, 300f + row * 85f, row, 3.33f, 20, 337f + row * 85f, false, DamageRangeFlags.Ground);
            Assert.Equal(row, pea.Row);
            Assert.Equal(11, pea.Id);
            var next = pea.ConvertTo(fireDef, 3, 60f);
            Assert.IsType<FirePeaProjectile>(next);
            Assert.Equal(pea.Id, next.Id);
            Assert.Equal(row, next.Row);
            Assert.Equal(ProjectileRowLayerRules.RowLayerZ(row), ProjectileRowLayerRules.FireReanimZ(next.Row));
            Assert.True(ProjectileRowLayerRules.Draws(row, next.Row));
            Assert.DoesNotContain(Rows.Where(r => r != row), r => ProjectileRowLayerRules.Draws(r, next.Row));
        }
        var snowDef = new ProjectileDefinition { Id = "SNOW_PEA", ChillTicks = 1000, Damage = 20 };
        var snow = new SnowPeaProjectile(12, snowDef, 300f, 100f, 1, 3.33f, 20, 152f, false, DamageRangeFlags.Ground);
        var back = snow.ConvertTo(peaDef, 3);
        Assert.Equal(1, back.Row);
        Assert.Equal(ProjectileRowLayerRules.RowLayerZ(1), ProjectileRowLayerRules.RowLayerZ(back.Row));
    }

    [Fact]
    public void OutOfRangeRowsAreDrawnByNoRowLayer_AndTheRuleHasNoTerrainLevelOrProjectileIdBranch()
    {
        foreach (var bad in new[] { -3, -1, 6, 99 })
        {
            Assert.False(ProjectileRowLayerRules.IsBattleRow(bad));
            Assert.DoesNotContain(Rows, row => ProjectileRowLayerRules.Draws(row, bad));
        }
        Assert.False(ProjectileRowLayerRules.Draws(5, 4));
        Assert.False(ProjectileRowLayerRules.Draws(0, 5));
        Assert.True(ProjectileRowLayerRules.Draws(5, 5));

        var methods = typeof(ProjectileRowLayerRules).GetMethods(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly);
        Assert.NotEmpty(methods);
        foreach (var m in methods)
            Assert.All(m.GetParameters(), p => Assert.Equal(typeof(int), p.ParameterType));
        Assert.DoesNotContain(methods, m => m.GetParameters().Any(p => p.ParameterType == typeof(string) || p.ParameterType == typeof(TerrainKind)));
        // 3-1 / 3-10 are 6-row pool boards: water rows 2/3 use the exact same band as land rows.
        foreach (var waterRow in new[] { 2, 3 })
        {
            Assert.Equal(waterRow * 10 + 2, ProjectileRowLayerRules.RowLayerZ(waterRow));
            Assert.True(ProjectileRowLayerRules.StaysInsideOwnRowBand(waterRow));
        }
        // every rule method is a pure function of row: same row => same value every call.
        Assert.Equal(ProjectileRowLayerRules.RowLayerZ(5), ProjectileRowLayerRules.RowLayerZ(5));
        Assert.Equal(ProjectileRowLayerRules.FireReanimZ(5), ProjectileRowLayerRules.FireReanimZ(5));
    }
}
