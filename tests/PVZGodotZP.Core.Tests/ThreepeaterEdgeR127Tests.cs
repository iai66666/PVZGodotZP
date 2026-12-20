using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r127 port-only edge-lane compensation for multi-row shooters (P_19 THREEPEATER): on the
/// top/bottom board row the outward head's out-of-bounds lane is mapped onto the shooter's
/// own row as a second independent straight pea instead of being dropped. A volley is always
/// three projectiles on three (not necessarily distinct) in-bounds rows: two straight peas on
/// the shooter row + one MOTION_THREEPEATER pea on the remaining valid neighbour row.
/// Targeting, cadence and RNG stay exactly the r116 rules; interior rows are unchanged.
/// </summary>
public class ThreepeaterEdgeR127Tests
{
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
        public void PlayCue(string cue) => Cues.Add(cue);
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

    /// <summary>Run a fresh shooter until its first volley (attackCooldown=1 starts the shot on tick 1).</summary>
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
    }

    // ------------------------------------------------------------------ top row: 3 shots, 2 straight on row 0 + 1 off-row on row 1

    [Fact]
    public void Threepeater_TopRow_CompensatedVolley_IsThreeIndependentProjectiles_TwoStraightPlusUpPea()
    {
        var host = new R127Host(0x1271u);
        AddStaticZombie(host, 600f, 1, 11); // only the in-bounds rowBelow neighbour triggers the launch
        var (plant, steps) = FireFirstVolley(host, 4, 0);
        Assert.True(steps <= 200, "the shot must start and release");
        Assert.Equal(3, host.Shots.Count);
        // Fire order follows the attached heads: head1 (+1) row1, head2 (0) row0, head3 (-1) -> compensated row0.
        Assert.Equal(new[] { 1, 0, 0 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { 3.33f, 3.33f, 3.33f }, host.Shots.Select(s => s.VelocityX).ToArray());
        Assert.All(host.Shots, s => Assert.Equal(plant.X + 45f, s.X, 3));
        Assert.All(host.Shots, s => Assert.Equal(plant.Y + 10f, s.Y, 3));
        Assert.All(host.Shots, s => Assert.InRange(s.Row, 0, host.RowCount - 1));
        Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
        Assert.Equal(new[] { 20, 20, 20 }, host.Shots.Select(s => s.Damage).ToArray());
        Assert.All(host.Shots, s => Assert.Equal("PEA", s.ProjectileId));
        // head1 was the below head: its Threepeater pea flies down (velocityY +3.0) on row 1.
        var offRow = host.Shots[0];
        Assert.True(offRow.ThreepeaterMotion);
        Assert.Equal(3.0f, offRow.VelocityY, 3);
        Assert.Equal(-80f, offRow.ShadowOffsetY, 3);
        Assert.Equal(0.97f, offRow.VelocityDecay, 5);
        // head2 (centre) and the compensated head3 are both ordinary MOTION_STRAIGHT peas.
        foreach (var straight in new[] { host.Shots[1], host.Shots[2] })
        {
            Assert.False(straight.ThreepeaterMotion);
            Assert.Equal(0f, straight.VelocityY, 5);
            Assert.Equal(0f, straight.ShadowOffsetY, 5);
            Assert.Equal(3.33f, straight.VelocityX, 3);
            Assert.Equal(20, straight.Damage);
            Assert.Equal("PEA", straight.Definition.Id);
            Assert.Equal("PEA", Catalog.GetProjectile("PEA").Id);
            Assert.True(straight.Definition.Damage > 0);
        }
        // Two same-row straight peas carry identical motion/damage definitions: same origin, same
        // velocity, same damage, same range flags, same max age; but they are two projectiles.
        Assert.Equal(host.Shots[1] with { Id = 0 }, host.Shots[2] with { Id = 0 });
        Assert.NotEqual(host.Shots[1].Id, host.Shots[2].Id);
        // 3 Shot events and 3 throw cues on the same release tick (FireMultiRow emits once per head).
        var shots = host.Events.Where(e => e.Type == ActorEventType.Shot).ToList();
        Assert.Equal(3, shots.Count);
        Assert.All(shots, e => Assert.Equal(34, e.A));
        Assert.All(shots, e => Assert.Equal(plant.X + 45f, e.X, 3));
        Assert.All(shots, e => Assert.Equal(plant.Y + 10f, e.Y, 3));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
        Assert.Equal(34, plant.ShotTick);
        Assert.True(plant.ShotActive);
    }

    [Fact]
    public void Threepeater_BottomRow_CompensatedVolley_TwoStraightOnRow5_PlusDownPeaOnRow4()
    {
        var host = new R127Host(0x1272u);
        AddStaticZombie(host, 600f, 4, 12); // only the in-bounds rowAbove neighbour has a target
        var (plant, steps) = FireFirstVolley(host, 4, 5);
        Assert.True(steps <= 200);
        Assert.Equal(3, host.Shots.Count);
        // head1 (+1) at row 5 is compensated; head2 row5 straight; head3 row4 off-row.
        Assert.Equal(new[] { 5, 5, 4 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.All(host.Shots, s => Assert.InRange(s.Row, 0, host.RowCount - 1));
        Assert.All(host.Shots, s => Assert.Equal(plant.X + 45f, s.X, 3));
        Assert.All(host.Shots, s => Assert.Equal(plant.Y + 10f, s.Y, 3));
        Assert.All(host.Shots, s => Assert.Equal(3.33f, s.VelocityX, 3));
        Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
        Assert.False(host.Shots[0].ThreepeaterMotion);
        Assert.False(host.Shots[1].ThreepeaterMotion);
        Assert.Equal(host.Shots[0] with { Id = 0 }, host.Shots[1] with { Id = 0 });
        Assert.True(host.Shots[2].ThreepeaterMotion);
        Assert.Equal(-3.0f, host.Shots[2].VelocityY, 3);
        Assert.Equal(80f, host.Shots[2].ShadowOffsetY, 3);
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
    }

    [Fact]
    public void Threepeater_InteriorRow_OriginalThreeLaneVolleyUnchanged()
    {
        var host = new R127Host(0x1273u);
        AddStaticZombie(host, 600f, 3, 13); // only the row below is needed to launch all three lanes
        var (plant, steps) = FireFirstVolley(host, 4, 2);
        Assert.True(steps <= 200);
        Assert.Equal(new[] { 3, 2, 1 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, true }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(new[] { 3.0f, 0f, -3.0f }, host.Shots.Select(s => s.VelocityY).ToArray());
        Assert.Equal(new[] { -80f, 0f, 80f }, host.Shots.Select(s => s.ShadowOffsetY).ToArray());
        Assert.All(host.Shots, s => Assert.Equal(plant.X + 45f, s.X, 3));
        Assert.All(host.Shots, s => Assert.Equal(plant.Y + 10f, s.Y, 3));
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
    }

    [Fact]
    public void Threepeater_FiveRowBoard_UsesLiveRowCount_ForBothEdgesAndInterior()
    {
        foreach (var (row, targetRow, expectedRows) in new[]
                 {
                     (0, 1, new[] { 1, 0, 0 }),
                     (2, 3, new[] { 3, 2, 1 }),
                     (4, 3, new[] { 4, 4, 3 }),
                 })
        {
            var host = new R127Host(0x1274u, rowCount: 5);
            Assert.Equal(5, host.RowCount);
            AddStaticZombie(host, 600f, targetRow, 14);
            FireFirstVolley(host, 4, row, handle: 100 + row);
            Assert.Equal(expectedRows, host.Shots.Select(s => s.Row).ToArray());
            Assert.All(host.Shots, s => Assert.InRange(s.Row, 0, 4));
            Assert.Equal(3, host.Shots.Count);
            Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
            Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
            Assert.Equal(expectedRows.Count(r => r == row), host.Shots.Count(s => s.Row == row));
            Assert.Equal(expectedRows.Distinct().Count(r => r != row), host.Shots.Count(s => s.ThreepeaterMotion));
            Assert.Equal(expectedRows.Count(r => r == row), host.Shots.Count(s => !s.ThreepeaterMotion));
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
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Shot);
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void Threepeater_EdgeRow_ExtraStraightPea_IsTorchwoodConvertible_LikeCentreStraightPea()
    {
        var host = new R127Host(0x1276u);
        AddStaticZombie(host, 600f, 1, 16);
        FireFirstVolley(host, 4, 0);
        Assert.Equal(3, host.Shots.Count);
        var peaDefinition = Catalog.GetProjectile("PEA");
        var fireDefinition = Catalog.GetProjectile("FIRE_PEA");
        // Row 0 has TWO straight peas with the same definition/motion/damage/hit rect. They take
        // the existing row == actor.Row branch -> SpawnProjectileRequest -> PeaProjectile.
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
        Assert.Equal(2, host.Shots.Count(s => !s.ThreepeaterMotion && s.Row == 0));
    }

    [Fact]
    public void Threepeater_EdgeCompensation_ConsumesNoExtraRng_SameStateAsInteriorLegalRowVolley()
    {
        // Twin hosts, same seed and the same number of steps. Interior row 2 uses the unchanged
        // r116 three-lane code; top row 0 goes through the r127 compensation. Spawn, cooldown
        // reset and projectile release must consume exactly the same shared-RNG draws.
        var interior = new R127Host(0x1277u);
        AddStaticZombie(interior, 600f, 3, 21);
        var (pInterior, stepsInterior) = FireFirstVolley(interior, 4, 2, handle: 201);
        var edge = new R127Host(0x1277u);
        AddStaticZombie(edge, 600f, 1, 21);
        var (pEdge, stepsEdge) = FireFirstVolley(edge, 4, 0, handle: 201);
        Assert.Equal(3, interior.Shots.Count);
        Assert.Equal(3, edge.Shots.Count);
        Assert.Equal(stepsInterior, stepsEdge);
        Assert.Equal(interior.Tick, edge.Tick);
        Assert.Equal(interior.Events.Count, edge.Events.Count);
        Assert.Equal(interior.Cues.Count, edge.Cues.Count);
        Assert.Equal(pInterior.AttackCooldown, pEdge.AttackCooldown);
        Assert.Equal(pInterior.ShotTick, pEdge.ShotTick);
        // Exact shared RNG state after the volley + the next 16 raw draws agree.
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
    }

    [Fact]
    public void Threepeater_EdgeCompensation_KeepsCadenceCounterAndCooldownWindow()
    {
        var host = new R127Host(0x1278u);
        AddStaticZombie(host, 600f, 1, 17);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        // StartShot does not touch AttackCooldown; the UpdateShooter reset happened when the
        // cycle started (150 - Rand(15) -> 135..150), and keeps decrementing during the clip.
        Assert.InRange(plant.AttackCooldown, 101, 150);
        var cooldownAfterVolley = plant.AttackCooldown;
        for (var i = 0; i < 10; i++) Step(host, plant);
        Assert.Equal(cooldownAfterVolley - 10, plant.AttackCooldown);
        Assert.Equal(3, host.Shots.Count); // no additional volley inside the 65-tick clip
        for (var i = 0; i < 80 && plant.ShotActive; i++) Step(host, plant);
        Assert.False(plant.ShotActive);
        Assert.Equal(3, host.Shots.Count);
    }
}
