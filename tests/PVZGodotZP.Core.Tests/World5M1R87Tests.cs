using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>R87 REVIEW24-VIS-01: source Plant::Fire tail Plant.cpp 4658-4660 subtracts 5
/// from EVERY Fire caller's aOriginY when a FlowerPot is at invariant mPlantCol/mRow.
/// StarFruitFire (Plant.cpp 913-944) is a direct bypass with NO pot adjustment.</summary>
public sealed class World5M1R87Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class R87Host : NullActorHost, IActorHost
    {
        public R87Host(uint seed) : base(seed) { }
        public bool PotAll { get; set; }
        public int PotColumn { get; set; } = -1;
        public int PotRow { get; set; }
        public List<(int Column, int Row)> PotQueries { get; } = new();
        public bool HasFlowerPotAt(int column, int row)
        {
            PotQueries.Add((column, row));
            return PotAll || (column == PotColumn && row == PotRow);
        }
        public override bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
            DamageRangeFlags rangeFlags, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var other in Zombies)
            {
                if (other is null || !other.IsZombie || !other.IsAlive || other.IsPreview) continue;
                if (other.Row != actor.Row) continue;
                if (!CombatEligibility.EffectedByDamage(other, rangeFlags)) continue;
                if (!RangedAttackTargetRules.Qualifies(attackLeft, attackRight, other.X, ZombieBodySpan.From(other))) continue;
                if (best is null || other.X < best.X) best = other;
            }
            if (best is null) return false;
            target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
                best.Definition, best.CanBeEaten, best.Sleeping);
            return true;
        }
    }

    private static ActorInstance Spawn(R87Host host, string id, float x, float y, int row, int column, long handle)
    {
        var def = Catalog.Get(id);
        var actor = ActorSimulation.Spawn(Catalog, def, handle, x, y, row, column, true, host);
        if (def.Kind == ActorKind.Plant) host.Plants.Add(actor); else host.Zombies.Add(actor);
        return actor;
    }

    private static void Step(R87Host host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void R87_AllImplementedFireShooters_UseFixedColumnPotTail_AndBypassSetIsOnlyStarfruit()
    {
        var cat = Catalog;
        var implementedShooters = cat.Plants.Where(p => p.Status == ActorImplementationStatus.Implemented &&
            (p.Shoot is not null || p.Components.Any(c => c.Type == "splitpea"))).Select(p => p.LegacyId).OrderBy(s => s).ToArray();
        // Static coverage: all twelve implemented shooting plant definitions (11 Plant::Fire
        // callers incl. Fume's row-area Fire + Starfruit direct bypass). Fume consumes no
        // projectile/muzzle originY; its row-area geometry is X only and has no -5 site.
        Assert.Equal(new[] { "CABBAGE_PULT", "CACTUS", "FUME_SHROOM", "PEASHOOTER", "PUFF_SHROOM", "REPEATER",
            "SCAREDY_SHROOM", "SEA_SHROOM", "SNOW_PEA", "SPLIT_PEA", "STARFRUIT", "THREEPEATER" }, implementedShooters);
        var fireCallers = implementedShooters.Where(id => id != "STARFRUIT").ToArray();
        Assert.Equal(11, fireCallers.Length);
        Assert.Contains("FUME_SHROOM", fireCallers);
        var fireDefs = cat.Plants.Where(p => p.Status == ActorImplementationStatus.Implemented &&
            (p.Shoot is not null || p.Components.Any(c => c.Type == "splitpea")) && p.LegacyId != "STARFRUIT").ToArray();
        Assert.Equal(11, fireDefs.Length); Assert.Contains(fireDefs, d => d.LegacyId == "FUME_SHROOM");
        foreach (var def in fireDefs)
        {
            var fireId = def.Id;
            var potHost = new R87Host(0x8701u) { PotAll = true };
            var actor = Spawn(potHost, fireId, 360f, 300f, 2, 4, 1);
            Assert.Equal(-5f, ActorSimulation.PlantFirePotOffsetY(actor, potHost));
            Assert.Equal(actor.Y + 7f - 5f, ActorSimulation.AdjustPlantFireOriginY(actor, potHost, actor.Y + 7f), 3);
            var dryHost = new R87Host(0x8701u);
            var dryActor = Spawn(dryHost, fireId, 360f, 300f, 2, 4, 1);
            Assert.Equal(0f, ActorSimulation.PlantFirePotOffsetY(dryActor, dryHost));
        }
        // Plant::Fire uses fixed mPlantCol, even after Squash-style X displacement to another column.
        var movedHost = new R87Host(0x8702u) { PotColumn = 4, PotRow = 2 };
        var moved = Spawn(movedHost, "P_01", 360f, 300f, 2, 4, 1);
        moved.X = 447f; // geometric column 5, while PlantCellColumn stays 4
        movedHost.PotQueries.Clear();
        Assert.Equal(5, PlantStackRules.CellColumn(moved.X)); Assert.Equal(4, moved.PlantCellColumn);
        Assert.Equal(-5f, ActorSimulation.PlantFirePotOffsetY(moved, movedHost));
        Assert.Equal((4, 2), Assert.Single(movedHost.PotQueries));
    }

    [Fact]
    public void R87_ReleaseShot_AllStraightFireCallersAndLobbedCabbageUseExactlyOnePotMinus5()
    {
        // All ReleaseShot-based Plant::Fire callers plus the lobbed control. Non-lob uses muzzle or
        // Shoot.OriginY. Cabbage keeps its source -12 but must receive the shared tail ONCE (not -10).
        var ids = new[] { "P_01", "P_06", "P_08", "P_09", "P_14", "P_25", "P_27", "P_33" };
        foreach (var id in ids)
        {
            var host = new R87Host(0x8710u) { PotColumn = 4, PotRow = 2 };
            var actor = Spawn(host, id, 360f, 300f, 2, 4, 1);
            var shoot = actor.ActiveShoot ?? actor.Definition.Shoot; Assert.NotNull(shoot);
            host.Projectiles.Clear(); host.Events.Clear(); host.PotQueries.Clear();
            actor.ShotReleasePending = true;
            ActorSimulation.ReleaseShot(actor, host, 10f, 20f);
            var shot = Assert.Single(host.Projectiles);
            var baseY = actor.Y + (shoot!.OriginY ?? 20f);
            Assert.Equal(baseY - 5f, shot.Y, 3);
            Assert.NotEqual(baseY - 10f, shot.Y, 3);
            Assert.Contains((4, 2), host.PotQueries); // fixed planted column, not any other
            var shotEvent = Assert.Single(host.Events.Where(e => e.Type == ActorEventType.Shot));
            Assert.Equal(shot.Y, shotEvent.Y, 3);
            if (shoot.FireParticle.Length > 0)
            {
                var particle = Assert.Single(host.Events.Where(e => e.Type == ActorEventType.Particle && e.Text == shoot.FireParticle));
                Assert.Equal(shot.Y + shoot.FireParticleOffsetY, particle.Y, 3);
            }
        }
    }

    [Fact]
    public void R87_SplitPeaDirectFireFrontAndBack_GetPotMinus5_OnBothHeads()
    {
        var host = new R87Host(0x8721u) { PotAll = true };
        var plant = Spawn(host, "P_29", 200f, 0f, 0, 2, 1);
        var front = Spawn(host, "Z_01", 500f, 0f, 0, 0, 2);
        var back = Spawn(host, "Z_01", 60f, 0f, 0, 0, 3);
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.Equal(2, host.Events.Count(e => e.Type == ActorEventType.ShotStarted));
        Assert.Equal(0, plant.SplitPeaFrontShotTick);
        Assert.Equal(0, plant.SplitPeaBackShotTick);
        for (var i = 0; i < 25; i++) Step(host, plant); // counter 26 → 1 on the 26th total Step
        Assert.Equal(2, host.Projectiles.Count);
        Assert.All(host.Projectiles, p => Assert.Equal(plant.Y + plant.MuzzleLocalY - 5f, p.Y, 3));
        Assert.All(host.Projectiles, p => Assert.Equal(-38f, p.Y, 3)); // -33 source origin -5 pot
        Assert.Equal("PEA", host.Projectiles[0].ProjectileId);
        Assert.Equal("BACK_PEA", host.Projectiles[1].ProjectileId);
    }

    [Fact]
    public void R87_ThreepeaterMultiRowDirectFire_AllThreePeasGetPotMinus5()
    {
        var host = new R87Host(0x8731u) { PotAll = true };
        var plant = Spawn(host, "P_19", 200f, 300f, 2, 2, 1);
        var target = Spawn(host, "Z_01", 560f, 300f, 2, 0, 2); target.Speed = 0f;
        plant.AttackCooldown = 1;
        for (var i = 0; i < 300 && host.Projectiles.Count == 0; i++) Step(host, plant);
        Assert.Equal(3, host.Projectiles.Count);
        Assert.All(host.Projectiles, p => Assert.Equal(plant.Y + 10f - 5f, p.Y, 3));
        Assert.All(host.Projectiles, p => Assert.Equal(305f, p.Y, 3));
    }

    [Fact]
    public void R87_StarfruitDirectBypass_OnSameRoofPot_StillHasNoMinus5()
    {
        var host = new R87Host(0x8741u) { PotAll = true };
        var plant = Spawn(host, "P_30", 200f, 150f, 0, 2, 1);
        var target = Spawn(host, "Z_01", 60f, 150f, 0, 0, 2);
        plant.AttackCooldown = 1;
        for (var i = 0; i < 500 && host.StarShots.Count == 0; i++) Step(host, plant);
        Assert.NotEmpty(host.StarShots);
        Assert.All(host.StarShots, s => Assert.Equal(plant.Y + 25f, s.Y, 3)); // source StarFruitFire mY+25, NO pot tail
        Assert.All(host.StarShots, s => Assert.NotEqual(plant.Y + 20f, s.Y, 3));
    }
}
