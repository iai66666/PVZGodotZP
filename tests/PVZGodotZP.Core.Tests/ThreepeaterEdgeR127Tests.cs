using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r127/r127b port-only edge-lane compensation for multi-row shooters (P_19 THREEPEATER): on
/// the top/bottom board row the outward head's out-of-bounds lane is mapped onto the shooter's
/// own row as a second independent straight pea instead of being dropped. r127b delays ONLY
/// that compensated straight pea by the data parameter shooter.edgeCompensationDelayTicks
/// (P_19 = 6 ticks = 60 ms at 100 Hz): the centre straight pea and the off-row
/// MOTION_THREEPEATER pea still leave on the original release tick; the delayed pea has its
/// own Shot event / cue / projectile and keeps the same origin, speed, damage and hit rect.
/// Targeting, cadence and RNG stay exactly the r116 rules; interior rows are unchanged.
/// </summary>
public class ThreepeaterEdgeR127Tests
{
    private const int Delay = 6;
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly DamageRangeFlags Ground = DamageRangeFlags.Ground;

    private sealed record Shot(int Id, string ProjectileId, float X, float Y, int Row, float VelocityX,
        float VelocityY, float ShadowOffsetY, float VelocityDecay, bool ThreepeaterMotion, int Damage,
        ProjectileDefinition Definition, long OwnerHandle);

    private sealed class R127Host : IActorHost
    {
        public R127Host(uint seed, int rowCount = 6, TerrainKind terrain = TerrainKind.Day)
        {
            Rng = new Mt19937(seed);
            RowCount = rowCount;
            Terrain = terrain;
        }

        public Mt19937 Rng { get; }
        public int RowCount { get; }
        public TerrainKind Terrain { get; }
        public int Tick { get; private set; }
        public bool IsNight => false;
        public bool IsWaterRow(int row) => BoardGeometry.IsWaterRow(Terrain, row);
        public float GetRowY(int row) => BoardGeometry.GridToPixelY(0, row, Terrain) - 40f;
        public int GetGridPixelX(int column) => BoardGeometry.GridToPixelX(column);
        public int GetGridPixelY(int column, int row) => BoardGeometry.GridToPixelY(column, row, Terrain);
        public List<ActorInstance> Zombies { get; } = new();
        public List<ActorInstance> Plants { get; } = new();
        public IReadOnlyList<ActorInstance> ZombieInstances => Zombies;
        public int ZombiesOnScreenCount => Zombies.Count;
        public List<Shot> Shots { get; } = new();
        private int _nextShotId = 1;
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public List<int> CueTicks { get; } = new();
        public void Advance() => Tick++;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction)
        {
            var damage = projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage;
            Shots.Add(new Shot(_nextShotId++, projectile.Id, x, y, row, direction * projectile.Speed, 0f, 0f, 1f,
                false, damage, projectile, owner.Handle));
        }

        public void SpawnThreepeaterProjectileRequest(ActorInstance owner, ProjectileDefinition projectile,
            float x, float y, int row, float velocityY, float shadowOffsetY, float velocityDecay)
        {
            var damage = projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage;
            Shots.Add(new Shot(_nextShotId++, projectile.Id, x, y, row, projectile.Speed, velocityY,
                shadowOffsetY, velocityDecay, true, damage, projectile, owner.Handle));
        }

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) { Cues.Add(cue); CueTicks.Add(Tick); }
    }

    private static ActorInstance SpawnPlant(R127Host host, int column, int row, long handle = 100)
    {
        var p = ActorSimulation.Spawn(Catalog, Catalog.Get("P_19"), handle, host.GetGridPixelX(column),
            host.GetGridPixelY(column, row), row, column, true, host);
        host.Plants.Add(p);
        return p;
    }

    private static void AddStaticZombie(R127Host host, float x, int row, long handle)
    {
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_01"), handle, x, host.GetRowY(row), row, 0, false, host);
        z.Phase = ActorPhase.Walking;
        host.Zombies.Add(z);
    }

    private static void Step(R127Host host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    private static void Advance(R127Host host, ActorInstance actor, int ticks)
    {
        for (var i = 0; i < ticks; i++) Step(host, actor);
    }

    /// <summary>Run a fresh shooter until its first volley. With the data delay an edge-row
    /// volley shows only the two immediate peas here; the compensated straight pea is pending.</summary>
    private static (ActorInstance Plant, int Steps) FireFirstVolley(R127Host host, int column, int row, long handle = 100)
    {
        var plant = SpawnPlant(host, column, row, handle);
        plant.AttackCooldown = 1;
        var steps = 0;
        while (host.Shots.Count == 0 && steps < 200)
        {
            Step(host, plant);
            steps++;
        }
        return (plant, steps);
    }

    private static ShooterComponent Shooter(ActorInstance plant) => plant.GetComponent<ShooterComponent>()!;

    // ------------------------------------------------------------------ pure rules

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void ProjectileRow_MapsOutOfBoundsLaneToShooterRow_AllRowsAndBothRowCounts(int rowCount)
    {
        var last = rowCount - 1;
        // Top row: the above head (-1) is compensated on the shooter row; below/centre stay.
        Assert.Equal(new[] { 0, 0, 1 }, new[] { -1, 0, 1 }.Select(o => MultiRowFireRules.ProjectileRow(0, o, rowCount)));
        // Bottom row: the below head (+1) is compensated on the shooter row; centre/above stay.
        Assert.Equal(new[] { last, last, last - 1 }, new[] { 1, 0, -1 }.Select(o => MultiRowFireRules.ProjectileRow(last, o, rowCount)));
        // Every interior row follows the original three-lane rule unchanged.
        for (var row = 1; row < last; row++)
            Assert.Equal(new[] { row + 1, row, row - 1 }, new[] { 1, 0, -1 }.Select(o => MultiRowFireRules.ProjectileRow(row, o, rowCount)));
        // Every row available on the board produces three in-bounds rows (no out-of-range row ever).
        for (var row = 0; row < rowCount; row++)
        {
            var rows = MultiRowFireRules.ProjectileRows(row, new[] { 1, 0, -1 }, 1, rowCount);
            Assert.Equal(3, rows.Length);
            Assert.All(rows, r => Assert.InRange(r, 0, rowCount - 1));
            var edge = row == 0 || row == last;
            Assert.Equal(edge ? 2 : 1, rows.Count(r => r == row));
            Assert.Equal(edge ? 1 : 2, rows.Count(r => r != row));
            Assert.True(MultiRowFireRules.HeadFires(row, -1, rowCount));
            Assert.True(MultiRowFireRules.HeadFires(row, 0, rowCount));
            Assert.True(MultiRowFireRules.HeadFires(row, 1, rowCount));
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void PlanVolley_FlagsOnlyCompensatedOutOfBoardHeads(int rowCount)
    {
        var last = rowCount - 1;
        // Data head order is +1, 0, -1 (rowBelow, centre, rowAbove).
        var top = MultiRowFireRules.PlanVolley(0, new[] { 1, 0, -1 }, 1, rowCount);
        Assert.Equal(new[] { 1, 0, 0 }, top.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { false, false, true }, top.Select(s => s.Compensated).ToArray());
        var bottom = MultiRowFireRules.PlanVolley(last, new[] { 1, 0, -1 }, 1, rowCount);
        Assert.Equal(new[] { last, last, last - 1 }, bottom.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, false }, bottom.Select(s => s.Compensated).ToArray());
        for (var row = 1; row < last; row++)
        {
            var interior = MultiRowFireRules.PlanVolley(row, new[] { 1, 0, -1 }, 1, rowCount);
            Assert.Equal(new[] { row + 1, row, row - 1 }, interior.Select(s => s.Row).ToArray());
            Assert.All(interior, s => Assert.False(s.Compensated));
        }
        Assert.True(MultiRowFireRules.IsCompensatedLane(0, -1, rowCount));
        Assert.False(MultiRowFireRules.IsCompensatedLane(0, 0, rowCount));
        Assert.False(MultiRowFireRules.IsCompensatedLane(0, 1, rowCount));
        Assert.True(MultiRowFireRules.IsCompensatedLane(0, -1, 1)); // single-row board: the only other lane is off-board -> compensated
        Assert.Empty(MultiRowFireRules.PlanVolley(-1, new[] { 1, 0, -1 }, 1, rowCount));
    }

    [Fact]
    public void ProjectileRows_FallbackWithoutAttachedHeads_UsesSameCompensation_AndInvalidActorRowFiresNothing()
    {
        // The fallback has no head order: symmetric -span..+span ascending offsets.
        Assert.Equal(new[] { 0, 0, 1 }, MultiRowFireRules.ProjectileRows(0, null, 1, 6));
        Assert.Equal(new[] { 4, 5, 5 }, MultiRowFireRules.ProjectileRows(5, null, 1, 6));
        Assert.Equal(new[] { 3, 4, 4 }, MultiRowFireRules.ProjectileRows(4, null, 1, 5));
        Assert.Equal(new[] { 1, 2, 3 }, MultiRowFireRules.ProjectileRows(2, null, 1, 6));
        Assert.Empty(MultiRowFireRules.ProjectileRows(-1, new[] { 1, 0, -1 }, 1, 6));
        Assert.Empty(MultiRowFireRules.ProjectileRows(6, new[] { 1, 0, -1 }, 1, 6));
        Assert.Equal(MultiRowFireRules.NoRow, MultiRowFireRules.ProjectileRow(6, 0, 6));
        Assert.False(MultiRowFireRules.HeadFires(6, 0, 6));
        Assert.False(MultiRowFireRules.IsRowOnBoard(5, 5));
        var plan = MultiRowFireRules.PlanVolley(0, null, 1, 6);
        Assert.Equal(new[] { 0, 0, 1 }, plan.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, false }, plan.Select(s => s.Compensated).ToArray());
    }

    // ------------------------------------------------------------------ P19 data / delay parameter

    [Fact]
    public void P19_ShooterData_DeclaresEdgeCompensationDelaySixTicks()
    {
        var shooter = Catalog.Get("P_19").Components.Single(c => c.Type == "shooter");
        Assert.Equal(Delay, shooter.GetInt("edgeCompensationDelayTicks", -1));
        var host = new R127Host(0x1270u);
        var plant = SpawnPlant(host, 4, 0);
        Assert.Equal(Delay, Shooter(plant).EdgeCompensationDelayTicks);
        // The generic default stays 0 for a component definition that omits the parameter.
        var generic = new ComponentDefinition { Type = "shooter" };
        var component = new ShooterComponent(generic, Catalog.Get("P_01"), Catalog);
        Assert.Equal(0, component.EdgeCompensationDelayTicks);
        // The whitelist accepts the new key (otherwise ActorCatalog.LoadEmbedded above would fail).
        Assert.True(ComponentParameterRules.TryGetSpec("shooter", "edgeCompensationDelayTicks", out var spec));
        Assert.Equal(ComponentParameterKind.Int, spec.Kind);
    }

    // ------------------------------------------------------------------ top row: immediate 2, delayed compensated at +6

    [Fact]
    public void Threepeater_TopRow_FirstVolleyIsTwoPeas_ThenDelayedCompensatedStraightPeaAtTickPlusSix()
    {
        var host = new R127Host(0x1271u);
        AddStaticZombie(host, 600f, 1, 11); // only the in-bounds rowBelow neighbour triggers the launch
        var (plant, steps) = FireFirstVolley(host, 4, 0);
        Assert.True(steps <= 200, "the shot must start and release");
        var shooter = Shooter(plant);
        var fireTick = host.Tick;
        // --- original release tick: head1 (rowBelow TP) + head2 (centre straight) only.
        Assert.Equal(2, host.Shots.Count);
        Assert.Equal(new[] { 1, 0 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(1, shooter.PendingEdgeShotCount);
        Assert.Equal(Delay, shooter.PendingEdgeShotTicksRemaining);
        Assert.Equal(2, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.Shot), e => Assert.Equal(34, e.A));
        Assert.Equal(new[] { fireTick, fireTick }, host.CueTicks.ToArray());
        Assert.Equal(34, plant.ShotTick);
        // --- the delayed pea must NOT exist before delay elapsed: 5 ticks later still two shots.
        Advance(host, plant, Delay - 1);
        Assert.Equal(2, host.Shots.Count);
        Assert.Equal(1, shooter.PendingEdgeShotCount);
        Assert.Equal(1, shooter.PendingEdgeShotTicksRemaining);
        Assert.Equal(34 + Delay - 1, plant.ShotTick);
        // --- exactly +6 ticks after the release tick: the compensated straight pea appears.
        Step(host, plant);
        Assert.Equal(fireTick + Delay, host.Tick);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(0, shooter.PendingEdgeShotCount);
        Assert.Equal(40, plant.ShotTick);
        Assert.Equal(new[] { 1, 0, 0 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, false }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        var centre = host.Shots[1];
        var delayed = host.Shots[2];
        Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
        // Same origin, speed, damage, definition as the centre straight pea, but its own projectile id.
        Assert.Equal(plant.X + 45f, delayed.X, 3);
        Assert.Equal(plant.Y + 10f, delayed.Y, 3);
        Assert.Equal(3.33f, delayed.VelocityX, 3);
        Assert.Equal(20, delayed.Damage);
        Assert.Equal(0f, delayed.VelocityY, 5);
        Assert.Equal(0f, delayed.ShadowOffsetY, 5);
        Assert.Equal("PEA", delayed.ProjectileId);
        Assert.Equal(centre with { Id = 0 }, delayed with { Id = 0 });
        Assert.NotEqual(centre.Id, delayed.Id);
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(new[] { 34, 34, 40 }, host.Events.Where(e => e.Type == ActorEventType.Shot).Select(e => e.A).ToArray());
        // The delayed pea has its own cue on its own tick; the two immediate cues stayed on the release tick.
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
        Assert.Equal(new[] { fireTick, fireTick, fireTick + Delay }, host.CueTicks.ToArray());
        // The off-row TP pea carries the original motion parameters; all three request origins equal.
        Assert.Equal(3.0f, host.Shots[0].VelocityY, 3);
        Assert.Equal(-80f, host.Shots[0].ShadowOffsetY, 3);
        Assert.Equal(0.97f, host.Shots[0].VelocityDecay, 5);
        Assert.All(host.Shots, s => Assert.Equal(plant.X + 45f, s.X, 3));
        Assert.All(host.Shots, s => Assert.Equal(plant.Y + 10f, s.Y, 3));
        Assert.All(host.Shots, s => Assert.InRange(s.Row, 0, host.RowCount - 1));
        // --- finish the 65-tick clip: no fourth pea, pending stays empty, idle returns.
        while (plant.ShotActive && host.Tick < 500) Step(host, plant);
        Assert.False(plant.ShotActive);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(0, shooter.PendingEdgeShotCount);
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
    }

    [Fact]
    public void Threepeater_BottomRow_FirstVolleyIsCentrePlusUpPea_ThenDelayedStraightOnRow5AtTickPlusSix()
    {
        var host = new R127Host(0x1272u);
        AddStaticZombie(host, 600f, 4, 12); // only the in-bounds rowAbove neighbour has a target
        var (plant, steps) = FireFirstVolley(host, 4, 5);
        Assert.True(steps <= 200);
        var shooter = Shooter(plant);
        var fireTick = host.Tick;
        // head1 (+1) is the compensated out-of-bounds head -> delayed; head2 centre + head3 row4 fire now.
        Assert.Equal(2, host.Shots.Count);
        Assert.Equal(new[] { 5, 4 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { false, true }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(1, shooter.PendingEdgeShotCount);
        Assert.Equal(Delay, shooter.PendingEdgeShotTicksRemaining);
        Advance(host, plant, Delay);
        Assert.Equal(fireTick + Delay, host.Tick);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(new[] { 5, 4, 5 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { false, true, false }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(0, shooter.PendingEdgeShotCount);
        Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
        var centre = host.Shots[0];
        var delayed = host.Shots[2];
        Assert.Equal(centre with { Id = 0 }, delayed with { Id = 0 });
        Assert.Equal(plant.X + 45f, delayed.X, 3);
        Assert.Equal(plant.Y + 10f, delayed.Y, 3);
        Assert.Equal(3.33f, delayed.VelocityX, 3);
        Assert.Equal(20, delayed.Damage);
        // head3's rowAbove pea keeps the original MOTION_THREEPEATER motion (velY -3, shadow +80).
        Assert.Equal(4, host.Shots[1].Row);
        Assert.Equal(-3.0f, host.Shots[1].VelocityY, 3);
        Assert.Equal(80f, host.Shots[1].ShadowOffsetY, 3);
        Assert.Equal(new[] { 34, 34, 40 }, host.Events.Where(e => e.Type == ActorEventType.Shot).Select(e => e.A).ToArray());
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
        Assert.Equal(new[] { fireTick, fireTick, fireTick + Delay }, host.CueTicks.ToArray());
        Assert.All(host.Shots, s => Assert.InRange(s.Row, 0, host.RowCount - 1));
    }

    [Fact]
    public void Threepeater_InteriorRow_OriginalThreeLaneVolleyUnchanged_AllThreeImmediate()
    {
        var host = new R127Host(0x1273u);
        AddStaticZombie(host, 600f, 3, 13); // only the row below is needed to launch all three lanes
        var (plant, steps) = FireFirstVolley(host, 4, 2);
        Assert.True(steps <= 200);
        var shooter = Shooter(plant);
        var fireTick = host.Tick;
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(0, shooter.PendingEdgeShotCount);
        Assert.Equal(new[] { 3, 2, 1 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, true }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(new[] { 3.0f, 0f, -3.0f }, host.Shots.Select(s => s.VelocityY).ToArray());
        Assert.Equal(new[] { -80f, 0f, 80f }, host.Shots.Select(s => s.ShadowOffsetY).ToArray());
        Assert.All(host.Shots, s => Assert.Equal(plant.X + 45f, s.X, 3));
        Assert.All(host.Shots, s => Assert.Equal(plant.Y + 10f, s.Y, 3));
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.Shot), e => Assert.Equal(34, e.A));
        Assert.Equal(new[] { fireTick, fireTick, fireTick }, host.CueTicks.ToArray());
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
        // No timer is pending, so later steps never add a fourth pea.
        Advance(host, plant, Delay + 4);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(0, shooter.PendingEdgeShotCount);
    }

    [Fact]
    public void Threepeater_FiveRowBoard_UsesLiveRowCount_ForBothEdgesAndInterior()
    {
        // (row, targetRow, immediateRows, delayedRow-or--1, finalRows)
        foreach (var (row, targetRow, immediateRows, delayedRow) in new[]
                 {
                     (0, 1, new[] { 1, 0 }, 0),
                     (2, 3, new[] { 3, 2, 1 }, -1),
                     (4, 3, new[] { 4, 3 }, 4),
                 })
        {
            var host = new R127Host(0x1274u, rowCount: 5);
            Assert.Equal(5, host.RowCount);
            AddStaticZombie(host, 600f, targetRow, 14);
            var (plant, steps) = FireFirstVolley(host, 4, row, handle: 100 + row);
            var shooter = Shooter(plant);
            Assert.True(steps <= 200);
            Assert.Equal(immediateRows, host.Shots.Select(s => s.Row).ToArray());
            Assert.Equal(delayedRow >= 0 ? 1 : 0, shooter.PendingEdgeShotCount);
            if (delayedRow >= 0)
                Assert.Equal(Delay, shooter.PendingEdgeShotTicksRemaining);
            Advance(host, plant, Delay);
            var expected = immediateRows.Concat(delayedRow >= 0 ? new[] { delayedRow } : Array.Empty<int>()).ToArray();
            Assert.Equal(expected, host.Shots.Select(s => s.Row).ToArray());
            Assert.Equal(3, host.Shots.Count);
            Assert.All(host.Shots, s => Assert.InRange(s.Row, 0, 4));
            Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
            Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
            Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
            if (delayedRow >= 0)
            {
                Assert.Equal(40, plant.ShotTick); // delayed releases on the tick ShotTick reaches 40
                Assert.Equal(new[] { 34, 34, 40 }, host.Events.Where(e => e.Type == ActorEventType.Shot).Select(e => e.A).ToArray());
            }
            else
            {
                Assert.Equal(new[] { 34, 34, 34 }, host.Events.Where(e => e.Type == ActorEventType.Shot).Select(e => e.A).ToArray());
            }
        }
    }

    [Fact]
    public void Threepeater_EdgeRow_NonAdjacentTargetOnly_StillDoesNotLaunch()
    {
        // HasMultiRowTarget keeps the original in-bounds gate: a zombie two rows away is not
        // served by any head, so neither the launch nor the compensation branch runs.
        var host = new R127Host(0x1275u);
        AddStaticZombie(host, 600f, 2, 15); // row0 shooter: row2 is outside head1 (+1) / head2 (0) / head3 (-1)
        var plant = SpawnPlant(host, 4, 0);
        plant.AttackCooldown = 1;
        for (var i = 0; i < 400; i++) Step(host, plant);
        Assert.Empty(host.Shots);
        Assert.False(plant.ShotActive);
        Assert.Equal(0, Shooter(plant).PendingEdgeShotCount);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Shot);
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void Threepeater_EdgeRow_DelayedStraightPea_IsTorchwoodConvertible_LikeCentreStraightPea()
    {
        var host = new R127Host(0x1276u);
        AddStaticZombie(host, 600f, 1, 16);
        var (plant, steps) = FireFirstVolley(host, 4, 0);
        Assert.True(steps <= 200);
        Advance(host, plant, Delay);
        Assert.Equal(3, host.Shots.Count);
        var peaDefinition = Catalog.GetProjectile("PEA");
        var fireDefinition = Catalog.GetProjectile("FIRE_PEA");
        // Row 0 has TWO straight peas with the same definition/motion/damage/hit rect. The
        // delayed one only differs in the tick it is released on.
        var straight = host.Shots.Where(s => s.Row == 0).ToList();
        Assert.Equal(2, straight.Count);
        Assert.All(straight, s => Assert.False(s.ThreepeaterMotion));
        foreach (var shot in straight)
        {
            var projectile = BattleProjectile.Create(shot.Id, peaDefinition, shot.X, shot.Y, shot.Row,
                shot.VelocityX, shot.Damage, 0f, false, Ground);
            Assert.IsType<PeaProjectile>(projectile);
            Assert.Equal(ProjectileMotionKind.Straight, projectile.Motion);
            Assert.True(projectile.CanConvertAtTorchwood);
            Assert.Equal(55f, projectile.CollisionRightExtend + projectile.CollisionLeftExtend);
            Assert.Equal(20, projectile.Damage);
            // ConvertTo keeps same Id / pos / velocity: both straight peas convert independently.
            var fire = projectile.ConvertTo(fireDefinition, hitTorchwoodGridX: 5, fireAnimRate: 60f);
            Assert.IsType<FirePeaProjectile>(fire);
            Assert.NotSame(projectile, fire);
            Assert.Equal(shot.Id, fire.Id);
            Assert.Equal(shot.X, fire.X, 3);
            Assert.Equal(shot.Y, fire.Y, 3);
            Assert.Equal(shot.VelocityX, fire.VelocityX, 3);
        }
        // The off-row head stays MOTION_THREEPEATER and is the only non-convertible pea.
        var offRow = host.Shots.Single(s => s.ThreepeaterMotion);
        var three = Assert.IsType<ThreepeaterPeaProjectile>(BattleProjectile.Create(offRow.Id, peaDefinition,
            offRow.X, offRow.Y, offRow.Row, offRow.VelocityX, offRow.Damage, 0f, false, Ground, offRow.VelocityY,
            threepeaterMotion: true));
        Assert.False(three.CanConvertAtTorchwood);
        Assert.Equal(ProjectileMotionKind.Threepeater, three.Motion);
        // The delayed pea is the SECOND row0 straight one (id 3 at +6), the centre is id 2 at release.
        Assert.NotEqual(host.Shots[1].Id, host.Shots[2].Id);
    }

    [Fact]
    public void Threepeater_EdgeCompensation_ConsumesNoExtraRng_SameStateAsInteriorLegalRowVolley()
    {
        // Twin hosts, same seed and the same number of steps. Interior row 2 uses the unchanged
        // r116 three-lane code; top row 0 goes through the r127 compensation + r127b delay.
        // Spawn, cooldown reset, release and scheduling must consume exactly the same shared-RNG draws.
        var interior = new R127Host(0x1277u);
        AddStaticZombie(interior, 600f, 3, 21);
        var (pInterior, stepsInterior) = FireFirstVolley(interior, 4, 2, handle: 201);
        var edge = new R127Host(0x1277u);
        AddStaticZombie(edge, 600f, 1, 21);
        var (pEdge, stepsEdge) = FireFirstVolley(edge, 4, 0, handle: 201);
        Assert.Equal(stepsInterior, stepsEdge);
        Assert.Equal(3, interior.Shots.Count); // interior: all three on the release tick
        Assert.Equal(2, edge.Shots.Count);     // edge: two immediate, one pending
        // At the release tick the shared RNG stream is exactly identical.
        Assert.Equal(interior.Rng.StateHash(), edge.Rng.StateHash());
        // Advance both through the 6-tick delay: the edge delayed pea is scheduled without any draw.
        Advance(interior, pInterior, Delay);
        Advance(edge, pEdge, Delay);
        Assert.Equal(3, interior.Shots.Count);
        Assert.Equal(3, edge.Shots.Count);
        Assert.Equal(interior.Tick, edge.Tick);
        Assert.Equal(interior.Events.Count, edge.Events.Count);
        Assert.Equal(interior.Cues.Count, edge.Cues.Count);
        Assert.Equal(pInterior.AttackCooldown, pEdge.AttackCooldown);
        Assert.Equal(pInterior.ShotTick, pEdge.ShotTick);
        // Exact shared RNG state after the delayed release + the next 16 raw draws agree.
        Assert.Equal(interior.Rng.StateHash(), edge.Rng.StateHash());
        var a = interior.Rng.Clone();
        var b = edge.Rng.Clone();
        for (var i = 0; i < 16; i++)
            Assert.Equal(a.NextBelow(1_000_000), b.NextBelow(1_000_000));
        // Keep stepping through the rest of the 65-tick shot clip: still identical.
        for (var i = 0; i < 40; i++) { Step(interior, pInterior); Step(edge, pEdge); }
        Assert.Equal(interior.Rng.StateHash(), edge.Rng.StateHash());
        Assert.Equal(interior.Events.Count, edge.Events.Count);
        Assert.Equal(3, edge.Shots.Count);
        Assert.Equal(3, interior.Shots.Count);
        Assert.Equal(0, Shooter(pEdge).PendingEdgeShotCount);
    }

    [Fact]
    public void Threepeater_EdgeCompensation_KeepsCadenceCounterAndCooldownWindow()
    {
        var host = new R127Host(0x1278u);
        AddStaticZombie(host, 600f, 1, 17);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        var shooter = Shooter(plant);
        // StartShot does not touch AttackCooldown; the UpdateShooter reset happened when the
        // cycle started (150 - Rand(15) -> 135..150), and keeps decrementing during the clip.
        Assert.InRange(plant.AttackCooldown, 101, 150);
        var cooldownAfterVolley = plant.AttackCooldown;
        for (var i = 0; i < 10; i++) Step(host, plant);
        Assert.Equal(cooldownAfterVolley - 10, plant.AttackCooldown);
        Assert.Equal(3, host.Shots.Count); // delayed pea arrived; no additional volley inside the 65-tick clip
        Assert.Equal(0, shooter.PendingEdgeShotCount);
        for (var i = 0; i < 80 && plant.ShotActive; i++) Step(host, plant);
        Assert.False(plant.ShotActive);
        Assert.Equal(3, host.Shots.Count);
    }

    [Fact]
    public void Threepeater_DelayedPea_CountsDownOnlyInSimulationTick_NotOnHostClockOrIdleFrames()
    {
        // Mirrors pause / render frames / a scaled Engine.TimeScale: the host clock and idle
        // frame ticks alone must never advance the pending compensation shot. Only calling the
        // 100 Hz simulation Tick (ActorSimulation.Step) decrements the countdown.
        var host = new R127Host(0x1279u);
        AddStaticZombie(host, 600f, 1, 18);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        var shooter = Shooter(plant);
        Assert.Equal(2, host.Shots.Count);
        for (var i = 0; i < 200; i++) host.Advance(); // wall-clock / idle frames: no simulation tick
        Assert.Equal(2, host.Shots.Count);
        Assert.Equal(1, shooter.PendingEdgeShotCount);
        Assert.Equal(Delay, shooter.PendingEdgeShotTicksRemaining);
        // Five explicit 100 Hz ticks: still pending with one tick left.
        for (var i = 0; i < Delay - 1; i++) ActorSimulation.Step(plant, host);
        Assert.Equal(2, host.Shots.Count);
        Assert.Equal(1, shooter.PendingEdgeShotTicksRemaining);
        // The sixth simulation tick releases the delayed pea exactly once.
        ActorSimulation.Step(plant, host);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(0, shooter.PendingEdgeShotCount);
        for (var i = 0; i < 20; i++) ActorSimulation.Step(plant, host);
        Assert.Equal(3, host.Shots.Count);
    }

    [Fact]
    public void Threepeater_DelayedPea_CancelledWhenOwnerDiesOrIsRemovedBeforeDelay()
    {
        // (a) lethal damage before the delay -> no third pea, no delayed Shot event or cue.
        var host = new R127Host(0x127Au);
        AddStaticZombie(host, 600f, 1, 19);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        Assert.Equal(2, host.Shots.Count);
        Assert.True(ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Normal, host));
        Assert.False(plant.IsAlive);
        for (var i = 0; i < Delay + 10; i++) Step(host, plant);
        Assert.Equal(2, host.Shots.Count);
        Assert.Equal(2, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(2, host.Cues.Count(c => c == "shoot"));
        Assert.DoesNotContain(host.Events.Where(e => e.Type == ActorEventType.Shot), e => e.A == 40);

        // (b) explicit removal request before the delay -> the actor is no longer alive, Step
        // never ticks its components again and nothing is released even though the actor object
        // still exists in the bare-host test.
        var host2 = new R127Host(0x127Bu);
        AddStaticZombie(host2, 600f, 1, 20);
        var (plant2, _) = FireFirstVolley(host2, 4, 0);
        var shooter2 = Shooter(plant2);
        Assert.Equal(2, host2.Shots.Count);
        Assert.Equal(1, shooter2.PendingEdgeShotCount);
        plant2.RequestRemove();
        Assert.False(plant2.IsAlive);
        // Step() routes non-alive actors to the death timeline and never calls component Tick,
        // so the pending queue is inert (it is dropped with the component/ActorInstance).
        for (var i = 0; i < Delay + 10; i++) Step(host2, plant2);
        Assert.Equal(2, host2.Shots.Count);
        Assert.Equal(2, host2.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(2, host2.Cues.Count(c => c == "shoot"));
    }
}
