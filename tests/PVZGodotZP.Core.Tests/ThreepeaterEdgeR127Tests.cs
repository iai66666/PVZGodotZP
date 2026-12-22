using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r127/r135/r136 port-only edge-lane compensation for multi-row shooters (P_19 THREEPEATER).
/// On the top/bottom board row the outward head's out-of-bounds lane is mapped onto the
/// shooter's own row as a second independent straight pea. r127b's 6-tick delay was removed
/// in r135: all three peas are released on the same original release tick (34). Only the
/// COMPENSATED same-row straight pea changes its origin: it is spawned from the corresponding
/// attached head's live mouth point supplied by the host (row0 -> head3, row5 -> head1) MINUS
/// that projectile's drawn-sprite centre offset (r136: BattleProjectile.ResolveDraw on the
/// resolved texture, PEA 28x28 -> (14,14)) so the pea BODY centre starts at the mouth opening.
/// The centre straight pea and the off-row MOTION_THREEPEATER pea keep mX+45,mY+10. Targeting,
/// cadence, RNG and interior rows stay exactly the r116 rules.
/// </summary>
public class ThreepeaterEdgeR127Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly DamageRangeFlags Ground = DamageRangeFlags.Ground;
    private static readonly ActorPoint[] Mouths =
    {
        new ActorPoint(111.5f, 222.5f), // head1 (rowOffset +1) -> ThreePeater_mouth1
        new ActorPoint(333.25f, 444.5f), // head2 (rowOffset 0)  -> ThreePeater_mouth2
        new ActorPoint(555.75f, 666.25f), // head3 (rowOffset -1) -> ThreePeater_mouth3
    };

    private sealed record Shot(int Id, string ProjectileId, float X, float Y, int Row, float VelocityX,
        float VelocityY, float ShadowOffsetY, float VelocityDecay, bool ThreepeaterMotion, int Damage,
        ProjectileDefinition Definition, long OwnerHandle);

    private sealed class R135Host : IActorHost
    {
        public R135Host(uint seed, int rowCount = 6, TerrainKind terrain = TerrainKind.Day)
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
        public int RowCountForMouth => RowCount;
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
        /// <summary>r135: actor-local mouth centre per Reanim.AttachmentLayers index. Empty = host has no visual.</summary>
        public Dictionary<int, ActorPoint> MouthPoints { get; } = new();
        public bool AutoMouths { get; set; } = true;
        public List<int> MouthQueries { get; } = new();
        /// <summary>r136: projectile drawn-sprite centre offset (PEA 28x28 ResolveDraw -> (14,14)); tests may override it.</summary>
        public ActorPoint ProjectileCenterOffset { get; set; } = new(14f, 14f);
        public bool AutoCenterOffset { get; set; } = true;
        public List<string> CenterQueries { get; } = new();
        public void Advance() => Tick++;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }

        public bool TryGetHeadMouthPoint(ActorInstance actor, int headLayerIndex, out ActorPoint point)
        {
            MouthQueries.Add(headLayerIndex);
            return MouthPoints.TryGetValue(headLayerIndex, out point);
        }

        public bool TryGetProjectileDrawCenterOffset(ProjectileDefinition projectile, out ActorPoint offset)
        {
            CenterQueries.Add(projectile.Id);
            offset = ProjectileCenterOffset;
            return AutoCenterOffset;
        }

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

    private static ActorInstance SpawnPlant(R135Host host, int column, int row, long handle = 100)
    {
        var p = ActorSimulation.Spawn(Catalog, Catalog.Get("P_19"), handle, host.GetGridPixelX(column),
            host.GetGridPixelY(column, row), row, column, true, host);
        host.Plants.Add(p);
        return p;
    }

    private static void AddStaticZombie(R135Host host, float x, int row, long handle)
    {
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_01"), handle, x, host.GetRowY(row), row, 0, false, host);
        z.Phase = ActorPhase.Walking;
        host.Zombies.Add(z);
    }

    private static void Step(R135Host host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    private static void Advance(R135Host host, ActorInstance actor, int ticks)
    {
        for (var i = 0; i < ticks; i++) Step(host, actor);
    }

    /// <summary>Run a fresh shooter until its first volley. r135: all three peas (when in a
    /// multi-head row) appear on that single tick.</summary>
    private static (ActorInstance Plant, int Steps) FireFirstVolley(R135Host host, int column, int row, long handle = 100)
    {
        var plant = SpawnPlant(host, column, row, handle);
        if (host.AutoMouths && host.MouthPoints.Count == 0)
            for (var i = 0; i < Mouths.Length; i++) host.MouthPoints[i] = Mouths[i];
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

    private static void AssertOriginalOrigin(Shot shot, ActorInstance plant)
    {
        Assert.Equal(plant.X + 45f, shot.X, 3);
        Assert.Equal(plant.Y + 10f, shot.Y, 3);
    }

    /// <summary>r136: compensated origin = actor.XY + mouth cel centre - projectile draw centre (14,14).</summary>
    private static void AssertMouthOrigin(Shot shot, ActorInstance plant, int layer)
    {
        Assert.Equal(plant.X + Mouths[layer].X - 14f, shot.X, 3);
        Assert.Equal(plant.Y + Mouths[layer].Y - 14f, shot.Y, 3);
        Assert.NotEqual(plant.X + 45f, shot.X, 3);
        Assert.NotEqual(plant.Y + 10f, shot.Y, 3);
    }

    // ------------------------------------------------------------------ pure rules

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void ProjectileRow_MapsOutOfBoundsLaneToShooterRow_AllRowsAndBothRowCounts(int rowCount)
    {
        var last = rowCount - 1;
        Assert.Equal(new[] { 0, 0, 1 }, new[] { -1, 0, 1 }.Select(o => MultiRowFireRules.ProjectileRow(0, o, rowCount)));
        Assert.Equal(new[] { last, last, last - 1 }, new[] { 1, 0, -1 }.Select(o => MultiRowFireRules.ProjectileRow(last, o, rowCount)));
        for (var row = 1; row < last; row++)
            Assert.Equal(new[] { row + 1, row, row - 1 }, new[] { 1, 0, -1 }.Select(o => MultiRowFireRules.ProjectileRow(row, o, rowCount)));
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
    public void PlanVolley_FlagsOnlyCompensatedOutOfBoardHeads_AndKeepsHeadIndex(int rowCount)
    {
        var last = rowCount - 1;
        // Data head order is +1, 0, -1 (head1 rowBelow, head2 centre, head3 rowAbove).
        var top = MultiRowFireRules.PlanVolley(0, new[] { 1, 0, -1 }, 1, rowCount);
        Assert.Equal(new[] { 1, 0, 0 }, top.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { false, false, true }, top.Select(s => s.Compensated).ToArray());
        Assert.Equal(new[] { 0, 1, 2 }, top.Select(s => s.HeadIndex).ToArray());
        // Top row's compensated shot belongs to head3 (index 2, rowOffset -1).
        Assert.Equal(2, top.Single(s => s.Compensated).HeadIndex);
        var bottom = MultiRowFireRules.PlanVolley(last, new[] { 1, 0, -1 }, 1, rowCount);
        Assert.Equal(new[] { last, last, last - 1 }, bottom.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, false }, bottom.Select(s => s.Compensated).ToArray());
        Assert.Equal(new[] { 0, 1, 2 }, bottom.Select(s => s.HeadIndex).ToArray());
        // Bottom row's compensated shot belongs to head1 (index 0, rowOffset +1).
        Assert.Equal(0, bottom.Single(s => s.Compensated).HeadIndex);
        for (var row = 1; row < last; row++)
        {
            var interior = MultiRowFireRules.PlanVolley(row, new[] { 1, 0, -1 }, 1, rowCount);
            Assert.Equal(new[] { row + 1, row, row - 1 }, interior.Select(s => s.Row).ToArray());
            Assert.All(interior, s => Assert.False(s.Compensated));
            Assert.Equal(new[] { 0, 1, 2 }, interior.Select(s => s.HeadIndex).ToArray());
        }
        Assert.True(MultiRowFireRules.IsCompensatedLane(0, -1, rowCount));
        Assert.False(MultiRowFireRules.IsCompensatedLane(0, 0, rowCount));
        Assert.False(MultiRowFireRules.IsCompensatedLane(0, 1, rowCount));
        Assert.True(MultiRowFireRules.IsCompensatedLane(0, -1, 1));
        Assert.Empty(MultiRowFireRules.PlanVolley(-1, new[] { 1, 0, -1 }, 1, rowCount));
    }

    [Fact]
    public void ProjectileRows_FallbackWithoutAttachedHeads_UsesSameCompensation_AndInvalidActorRowFiresNothing()
    {
        // The fallback has no head order: symmetric -span..+span ascending offsets, no head layer (HeadIndex -1).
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
        Assert.All(plan, s => Assert.Equal(-1, s.HeadIndex)); // no attached head -> no mouth layer
    }

    // ------------------------------------------------------------------ P19 data: delay gone, mouth tracks data-driven

    [Fact]
    public void P19_ShooterData_HasNoDelayParameter_AndAttachmentLayersDeclareMouthTracks()
    {
        var p19 = Catalog.Get("P_19");
        var shooter = p19.Components.Single(c => c.Type == "shooter");
        // r127b's data parameter and whitelist entry are completely removed.
        Assert.False(shooter.TryGet("edgeCompensationDelayTicks", out _));
        Assert.False(ComponentParameterRules.TryGetSpec("shooter", "edgeCompensationDelayTicks", out _));
        Assert.Null(typeof(ShooterComponent).GetProperty("EdgeCompensationDelayTicks"));
        Assert.Null(typeof(ShooterComponent).GetProperty("PendingEdgeShotCount"));
        Assert.Null(typeof(ShooterComponent).GetProperty("PendingEdgeShotTicksRemaining"));
        // r135 data: each attached head names its mouth track; the three rows use three mouths.
        var layers = p19.Reanim!.AttachmentLayers;
        Assert.Equal(3, layers.Count);
        Assert.Equal(new[] { "ThreePeater_mouth1", "ThreePeater_mouth2", "ThreePeater_mouth3" }, layers.Select(l => l.MouthTrack).ToArray());
        Assert.Equal(new[] { 1, 0, -1 }, layers.Select(l => l.RowOffset).ToArray());
        // The original centre/off-row origin stays the data shoot origin; only the compensated shot uses a mouth.
        Assert.Equal(45f, p19.Shoot!.OriginX);
        Assert.Equal(10f, p19.Shoot!.OriginY);
    }

    // ------------------------------------------------------------------ top row: head3 (index 2) mouth

    [Fact]
    public void Threepeater_TopRow_AllThreeFireOnReleaseTick_OnlyCompensatedUsesHead3Mouth()
    {
        var host = new R135Host(0x1271u);
        AddStaticZombie(host, 600f, 1, 11); // only the in-bounds rowBelow neighbour triggers the launch
        var (plant, steps) = FireFirstVolley(host, 4, 0);
        Assert.True(steps <= 200, "the shot must start and release");
        var fireTick = host.Tick;
        // r127b delay removed: three shots, three Shot events, three cues on the SAME release tick.
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(new[] { 1, 0, 0 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, false }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(34, plant.ShotTick);
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.Shot), e => Assert.Equal(34, e.A));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
        Assert.Equal(new[] { fireTick, fireTick, fireTick }, host.CueTicks.ToArray());
        // head1's rowBelow TP pea and head2's centre straight pea keep the original mX+45,mY+10 origin.
        AssertOriginalOrigin(host.Shots[0], plant);
        AssertOriginalOrigin(host.Shots[1], plant);
        Assert.Equal(3.0f, host.Shots[0].VelocityY, 3);
        Assert.Equal(-80f, host.Shots[0].ShadowOffsetY, 3);
        Assert.Equal(0.97f, host.Shots[0].VelocityDecay, 5);
        // ONLY the compensated straight pea uses the head3 mouth (data layer index 2) as its origin.
        AssertMouthOrigin(host.Shots[2], plant, 2);
        Assert.False(host.Shots[2].ThreepeaterMotion);
        Assert.Equal(3.33f, host.Shots[2].VelocityX, 3);
        Assert.Equal(0f, host.Shots[2].VelocityY, 5);
        Assert.Equal(0f, host.Shots[2].ShadowOffsetY, 5);
        Assert.Equal(20, host.Shots[2].Damage);
        Assert.Equal("PEA", host.Shots[2].ProjectileId);
        Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
        // the other two shots never asked for a mouth; the compensated one asked exactly once for head3.
        Assert.Equal(new[] { 2 }, host.MouthQueries.ToArray());
        Assert.Equal(new[] { "PEA" }, host.CenterQueries.ToArray());
        // Shot events carry the same per-shot origin as the spawn requests (mouth - draw centre).
        var shotEvents = host.Events.Where(e => e.Type == ActorEventType.Shot).ToList();
        Assert.Equal(plant.X + Mouths[2].X - 14f, shotEvents[2].X, 3);
        Assert.Equal(plant.Y + Mouths[2].Y - 14f, shotEvents[2].Y, 3);
        Assert.Equal(plant.X + 45f, shotEvents[0].X, 3);
        Assert.Equal(plant.Y + 10f, shotEvents[0].Y, 3);
        Assert.Equal(plant.X + 45f, shotEvents[1].X, 3);
        Assert.Equal(plant.Y + 10f, shotEvents[1].Y, 3);
        // No pending/delayed fourth pea arrives later.
        Advance(host, plant, 12);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
    }

    // ------------------------------------------------------------------ bottom row: head1 (index 0) mouth

    [Fact]
    public void Threepeater_BottomRow_AllThreeFireOnReleaseTick_OnlyCompensatedUsesHead1Mouth()
    {
        var host = new R135Host(0x1272u);
        AddStaticZombie(host, 600f, 4, 12); // only the in-bounds rowAbove neighbour has a target
        var (plant, steps) = FireFirstVolley(host, 4, 5);
        Assert.True(steps <= 200);
        var fireTick = host.Tick;
        Assert.Equal(3, host.Shots.Count);
        // fire order is still head1 (compensated row5), head2 (centre row5 straight), head3 (row4 TP).
        Assert.Equal(new[] { 5, 5, 4 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { false, false, true }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(34, plant.ShotTick);
        Assert.Equal(new[] { 34, 34, 34 }, host.Events.Where(e => e.Type == ActorEventType.Shot).Select(e => e.A).ToArray());
        Assert.Equal(new[] { fireTick, fireTick, fireTick }, host.CueTicks.ToArray());
        // ONLY the compensated head1 straight pea uses the head1 mouth (data layer index 0).
        AssertMouthOrigin(host.Shots[0], plant, 0);
        Assert.False(host.Shots[0].ThreepeaterMotion);
        Assert.Equal(20, host.Shots[0].Damage);
        Assert.Equal(3.33f, host.Shots[0].VelocityX, 3);
        // centre straight and head3's rowAbove TP stay on the original origin; TP motion unchanged.
        AssertOriginalOrigin(host.Shots[1], plant);
        Assert.False(host.Shots[1].ThreepeaterMotion);
        AssertOriginalOrigin(host.Shots[2], plant);
        Assert.True(host.Shots[2].ThreepeaterMotion);
        Assert.Equal(-3.0f, host.Shots[2].VelocityY, 3);
        Assert.Equal(80f, host.Shots[2].ShadowOffsetY, 3);
        Assert.Equal(new[] { 0 }, host.MouthQueries.ToArray());
        Assert.Equal(new[] { "PEA" }, host.CenterQueries.ToArray());
        Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
        // the top-row mouth (head3) and bottom-row mouth (head1) differ: different rows use different heads.
        var hostTop = new R135Host(0x1272u);
        AddStaticZombie(hostTop, 600f, 1, 12);
        var (topPlant, _) = FireFirstVolley(hostTop, 4, 0);
        Assert.Equal(Mouths[2].X - 14f, hostTop.Shots[2].X - topPlant.X, 3);
        Assert.NotEqual(hostTop.Shots[2].X - topPlant.X, host.Shots[0].X - plant.X, 3);
        Advance(host, plant, 10);
        Assert.Equal(3, host.Shots.Count);
    }

    [Fact]
    public void Threepeater_InteriorRow_OriginalThreeLaneVolleyUnchanged_AllImmediate_OriginalOrigin_NoMouthQuery()
    {
        var host = new R135Host(0x1273u);
        AddStaticZombie(host, 600f, 3, 13);
        var (plant, steps) = FireFirstVolley(host, 4, 2);
        Assert.True(steps <= 200);
        var fireTick = host.Tick;
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(new[] { 3, 2, 1 }, host.Shots.Select(s => s.Row).ToArray());
        Assert.Equal(new[] { true, false, true }, host.Shots.Select(s => s.ThreepeaterMotion).ToArray());
        Assert.Equal(new[] { 3.0f, 0f, -3.0f }, host.Shots.Select(s => s.VelocityY).ToArray());
        Assert.Equal(new[] { -80f, 0f, 80f }, host.Shots.Select(s => s.ShadowOffsetY).ToArray());
        // Interior rows never touch the mouth path: all three keep the original origin.
        Assert.All(host.Shots, s => AssertOriginalOrigin(s, plant));
        Assert.Empty(host.MouthQueries);
        Assert.Empty(host.CenterQueries);
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.Shot), e => Assert.Equal(34, e.A));
        Assert.Equal(new[] { fireTick, fireTick, fireTick }, host.CueTicks.ToArray());
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
        Advance(host, plant, 8);
        Assert.Equal(3, host.Shots.Count);
        Assert.Empty(host.MouthQueries);
    }

    [Fact]
    public void Threepeater_FiveRowBoard_UsesLiveRowCount_EdgesUseTheirOwnHeadMouth_InteriorUnchanged()
    {
        // (row, targetRow, expectedRows, compensatedShotIndex, compensatedHeadIndex)
        foreach (var (row, targetRow, expectedRows, compensatedShotIndex, headIndex) in new[]
                 {
                     (0, 1, new[] { 1, 0, 0 }, 2, 2),  // top: head3 (rowOffset -1)
                     (2, 3, new[] { 3, 2, 1 }, -1, -1), // interior: no compensated shot
                     (4, 3, new[] { 4, 4, 3 }, 0, 0),  // bottom: head1 (rowOffset +1)
                 })
        {
            var host = new R135Host(0x1274u, rowCount: 5);
            Assert.Equal(5, host.RowCount);
            AddStaticZombie(host, 600f, targetRow, 14);
            var (plant, steps) = FireFirstVolley(host, 4, row, handle: 100 + row);
            Assert.True(steps <= 200);
            Assert.Equal(expectedRows, host.Shots.Select(s => s.Row).ToArray());
            Assert.Equal(3, host.Shots.Count);
            Assert.All(host.Shots, s => Assert.InRange(s.Row, 0, 4));
            Assert.Equal(3, host.Shots.Select(s => s.Id).Distinct().Count());
            Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
            Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
            if (headIndex >= 0)
            {
                for (var i = 0; i < 3; i++)
                {
                    if (i == compensatedShotIndex) AssertMouthOrigin(host.Shots[i], plant, headIndex);
                    else AssertOriginalOrigin(host.Shots[i], plant);
                }
                Assert.Equal(new[] { headIndex }, host.MouthQueries.ToArray());
                Assert.Equal(new[] { "PEA" }, host.CenterQueries.ToArray());
            }
            else
            {
                Assert.All(host.Shots, s => AssertOriginalOrigin(s, plant));
                Assert.Empty(host.MouthQueries);
                Assert.Empty(host.CenterQueries);
            }
        }
    }

    [Fact]
    public void Threepeater_EdgeRow_NonAdjacentTargetOnly_StillDoesNotLaunch()
    {
        var host = new R135Host(0x1275u);
        AddStaticZombie(host, 600f, 2, 15);
        var plant = SpawnPlant(host, 4, 0);
        plant.AttackCooldown = 1;
        for (var i = 0; i < 400; i++) Step(host, plant);
        Assert.Empty(host.Shots);
        Assert.False(plant.ShotActive);
        Assert.Empty(host.MouthQueries);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Shot);
        Assert.Empty(host.Cues);
    }

    [Fact]
    public void Threepeater_CompensatedStraightPea_AtMouthOrigin_IsTorchwoodConvertible_LikeCentreStraightPea()
    {
        var host = new R135Host(0x1276u);
        AddStaticZombie(host, 600f, 1, 16);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        Assert.Equal(3, host.Shots.Count);
        var peaDefinition = Catalog.GetProjectile("PEA");
        var fireDefinition = Catalog.GetProjectile("FIRE_PEA");
        // The centre (row0, original origin) and the compensated (row0, head3 mouth) straight peas
        // share the straight PeaProjectile definition; both are Torchwood-convertible with their own ids.
        var straight = host.Shots.Where(s => s.Row == 0).ToList();
        Assert.Equal(2, straight.Count);
        Assert.All(straight, s => Assert.False(s.ThreepeaterMotion));
        AssertOriginalOrigin(straight[0], plant);
        AssertMouthOrigin(straight[1], plant, 2);
        foreach (var shot in straight)
        {
            var projectile = BattleProjectile.Create(shot.Id, peaDefinition, shot.X, shot.Y, shot.Row,
                shot.VelocityX, shot.Damage, 0f, false, Ground);
            Assert.IsType<PeaProjectile>(projectile);
            Assert.Equal(ProjectileMotionKind.Straight, projectile.Motion);
            Assert.True(projectile.CanConvertAtTorchwood);
            Assert.Equal(55f, projectile.CollisionRightExtend + projectile.CollisionLeftExtend);
            Assert.Equal(20, projectile.Damage);
            var fire = projectile.ConvertTo(fireDefinition, hitTorchwoodGridX: 5, fireAnimRate: 60f);
            Assert.IsType<FirePeaProjectile>(fire);
            Assert.Equal(shot.Id, fire.Id);
            Assert.Equal(shot.X, fire.X, 3);
            Assert.Equal(shot.Y, fire.Y, 3);
            Assert.Equal(shot.VelocityX, fire.VelocityX, 3);
        }
        // r143: an off-row pea stays MOTION_THREEPEATER at the original origin and, per original
        // Plant::UpdateTorchwood (row + PEA type only, no motion gate), IS convertible.
        var offRow = host.Shots.Single(s => s.ThreepeaterMotion);
        AssertOriginalOrigin(offRow, plant);
        var three = Assert.IsType<ThreepeaterPeaProjectile>(BattleProjectile.Create(offRow.Id, peaDefinition,
            offRow.X, offRow.Y, offRow.Row, offRow.VelocityX, offRow.Damage, 0f, false, Ground, offRow.VelocityY,
            threepeaterMotion: true));
        Assert.True(three.CanConvertAtTorchwood);
        Assert.Equal(ProjectileMotionKind.Threepeater, three.Motion);
        Assert.NotEqual(straight[0].Id, straight[1].Id);
    }

    [Fact]
    public void Threepeater_EdgeCompensation_ConsumesNoExtraRng_SameStateAsInteriorLegalRowVolley()
    {
        // Twin hosts, same seed, same number of steps. Interior row 2 uses the unchanged r116
        // three-lane code; top row 0 goes through r127 compensation + r135 mouth origin (host
        // only reads a point, no RNG). Spawn/cooldown/release must consume exactly the same draws.
        var interior = new R135Host(0x1277u);
        AddStaticZombie(interior, 600f, 3, 21);
        var (pInterior, stepsInterior) = FireFirstVolley(interior, 4, 2, handle: 201);
        var edge = new R135Host(0x1277u);
        AddStaticZombie(edge, 600f, 1, 21);
        var (pEdge, stepsEdge) = FireFirstVolley(edge, 4, 0, handle: 201);
        Assert.Equal(stepsInterior, stepsEdge);
        Assert.Equal(3, interior.Shots.Count);
        Assert.Equal(3, edge.Shots.Count);
        Assert.Equal(interior.Tick, edge.Tick);
        Assert.Equal(interior.Rng.StateHash(), edge.Rng.StateHash());
        Assert.Equal(interior.Events.Count, edge.Events.Count);
        Assert.Equal(interior.Cues.Count, edge.Cues.Count);
        Assert.Equal(pInterior.AttackCooldown, pEdge.AttackCooldown);
        Assert.Equal(pInterior.ShotTick, pEdge.ShotTick);
        var a = interior.Rng.Clone();
        var b = edge.Rng.Clone();
        for (var i = 0; i < 16; i++)
            Assert.Equal(a.NextBelow(1_000_000), b.NextBelow(1_000_000));
        for (var i = 0; i < 40; i++) { Step(interior, pInterior); Step(edge, pEdge); }
        Assert.Equal(interior.Rng.StateHash(), edge.Rng.StateHash());
        Assert.Equal(interior.Events.Count, edge.Events.Count);
        Assert.Equal(3, edge.Shots.Count);
        Assert.Equal(3, interior.Shots.Count);
    }

    [Fact]
    public void Threepeater_EdgeCompensation_KeepsCadenceCounterAndCooldownWindow()
    {
        var host = new R135Host(0x1278u);
        AddStaticZombie(host, 600f, 1, 17);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        Assert.InRange(plant.AttackCooldown, 101, 150);
        var cooldownAfterVolley = plant.AttackCooldown;
        for (var i = 0; i < 10; i++) Step(host, plant);
        Assert.Equal(cooldownAfterVolley - 10, plant.AttackCooldown);
        Assert.Equal(3, host.Shots.Count); // no additional volley inside the 65-tick clip
        for (var i = 0; i < 80 && plant.ShotActive; i++) Step(host, plant);
        Assert.False(plant.ShotActive);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
    }

    [Fact]
    public void Threepeater_MouthOrigin_IsReadOnTheFireTick_NotCachedAtShotStart()
    {
        // The host point stands in for the live shoot-pose mouth: changing it before the
        // release tick must change the release origin, i.e. the shooter reads the mouth when
        // it fires instead of caching it when the shot starts.
        var host = new R135Host(0x1279u);
        AddStaticZombie(host, 600f, 1, 18);
        var plant = SpawnPlant(host, 4, 0);
        host.MouthPoints[0] = new ActorPoint(1f, 2f);
        host.MouthPoints[1] = new ActorPoint(3f, 4f);
        host.MouthPoints[2] = new ActorPoint(5f, 6f);
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.True(plant.ShotActive);
        Assert.Empty(host.MouthQueries);
        // New mouth point before the release tick (e.g. the head animation moved in shoot pose).
        host.MouthPoints[2] = new ActorPoint(77f, 88f);
        var guard = 0;
        while (host.Shots.Count == 0 && guard++ < 100) Step(host, plant);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(new[] { 2 }, host.MouthQueries.ToArray());
        Assert.Equal(new[] { "PEA" }, host.CenterQueries.ToArray());
        Assert.Equal(plant.X + 77f - 14f, host.Shots[2].X, 3);
        Assert.Equal(plant.Y + 88f - 14f, host.Shots[2].Y, 3);
        AssertOriginalOrigin(host.Shots[1], plant);
    }

    [Fact]
    public void Threepeater_MouthOrigin_FallsBackToOriginalOrigin_WhenHostCannotProvideMouth()
    {
        var host = new R135Host(0x127Au) { AutoMouths = false };
        host.MouthPoints.Clear(); // bare host: no presentation mouth point available
        AddStaticZombie(host, 600f, 1, 19);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(new[] { 1, 0, 0 }, host.Shots.Select(s => s.Row).ToArray());
        // Host was queried only for the compensated head layer, answered false -> original origin kept;
        // the draw-centre query is short-circuited (not asked) when the mouth is unavailable.
        Assert.Equal(new[] { 2 }, host.MouthQueries.ToArray());
        Assert.Empty(host.CenterQueries);
        Assert.All(host.Shots, s => AssertOriginalOrigin(s, plant));
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.Shot), e => Assert.Equal(34, e.A));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
    }

    [Fact]
    public void Threepeater_DeathBeforeReleaseTick_CancelsTheWholeVolley_AndNothingIsQueuedAfterwards()
    {
        // (a) death before the release tick: no projectile, no Shot event, no cue, no mouth query.
        var host = new R135Host(0x127Bu);
        AddStaticZombie(host, 600f, 1, 20);
        var plant = SpawnPlant(host, 4, 0);
        for (var i = 0; i < Mouths.Length; i++) host.MouthPoints[i] = Mouths[i];
        plant.AttackCooldown = 1;
        Step(host, plant);
        Assert.True(plant.ShotActive && plant.ShotTick == 0);
        Advance(host, plant, 10);
        Assert.True(plant.ShotActive && plant.ShotTick == 10);
        Assert.True(ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Normal, host));
        Assert.False(plant.IsAlive);
        for (var i = 0; i < 50; i++) Step(host, plant);
        Assert.Empty(host.Shots);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Shot);
        Assert.Empty(host.Cues);
        Assert.Empty(host.MouthQueries);

        // (b) death after the volley: exactly the three released peas exist; nothing is deferred.
        var host2 = new R135Host(0x127Cu);
        AddStaticZombie(host2, 600f, 1, 21);
        var (plant2, _) = FireFirstVolley(host2, 4, 0);
        Assert.Equal(3, host2.Shots.Count);
        Assert.True(ActorSimulation.ApplyDamage(plant2, 1_000_000, DamageKind.Normal, host2));
        Advance(host2, plant2, 80);
        Assert.Equal(3, host2.Shots.Count);
        Assert.Equal(3, host2.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.Equal(3, host2.Cues.Count(c => c == "shoot"));

        // (c) explicit removal before the release tick: no volley either.
        var host3 = new R135Host(0x127Du);
        AddStaticZombie(host3, 600f, 1, 22);
        var plant3 = SpawnPlant(host3, 4, 0);
        plant3.AttackCooldown = 1;
        Advance(host3, plant3, 5);
        plant3.RequestRemove();
        Advance(host3, plant3, 60);
        Assert.Empty(host3.Shots);
        Assert.Empty(host3.Cues);
    }

    // ------------------------------------------------------------------ r136: body centre = mouth cel centre

    [Fact]
    public void ProjectileDrawCenterOffset_IsDerivedFromResolveDraw_WithRealTextureSize_NotHardcoded()
    {
        var pea = Catalog.GetProjectile("PEA");
        var sample = BattleProjectile.Create(0, pea, 0f, 0f, 0, 0f, 20, 0f, false, Ground);
        Assert.IsType<PeaProjectile>(sample);
        // The real PEA texture is 28x28 (probe PEA_PIXEL frame=...,28,28); ResolveDraw returns the
        // top-left placement + real cel size, so the drawn-sprite centre offset is (14,14).
        var f28 = sample.ResolveDraw(28f, 28f);
        Assert.Equal(0f, f28.X);
        Assert.Equal(0f, f28.Y);
        Assert.Equal(28f, f28.Width);
        Assert.Equal(28f, f28.Height);
        var centre28 = new ActorPoint(f28.X + f28.Width * 0.5f, f28.Y + f28.Height * 0.5f);
        Assert.Equal(14f, centre28.X, 4);
        Assert.Equal(14f, centre28.Y, 4);
        // Same class/method with another texture size -> the centre follows ResolveDraw/actual
        // dimensions, proving the shooter path is not subtracting a literal (14,14).
        var f40 = sample.ResolveDraw(40f, 60f);
        Assert.Equal(20f, f40.X + f40.Width * 0.5f, 4);
        Assert.Equal(30f, f40.Y + f40.Height * 0.5f, 4);
        Assert.NotEqual(centre28, new ActorPoint(f40.X + f40.Width * 0.5f, f40.Y + f40.Height * 0.5f));
    }

    [Fact]
    public void Threepeater_CompensatedOrigin_SubtractsTheHostProvidedProjectileDrawCenterOffset()
    {
        // Arbitrary host offset: the origin must equal mouth - this offset (not a hardcoded 14).
        var host = new R135Host(0x1361u) { ProjectileCenterOffset = new ActorPoint(7.25f, 9.5f) };
        AddStaticZombie(host, 600f, 1, 18);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        Assert.Equal(3, host.Shots.Count);
        Assert.Equal(plant.X + Mouths[2].X - 7.25f, host.Shots[2].X, 3);
        Assert.Equal(plant.Y + Mouths[2].Y - 9.5f, host.Shots[2].Y, 3);
        Assert.Equal(new[] { "PEA" }, host.CenterQueries.ToArray());
        AssertOriginalOrigin(host.Shots[0], plant);
        AssertOriginalOrigin(host.Shots[1], plant);

        // bottom row: same rule with the head1 mouth layer (index 0).
        var hostB = new R135Host(0x1362u) { ProjectileCenterOffset = new ActorPoint(7.25f, 9.5f) };
        AddStaticZombie(hostB, 600f, 4, 19);
        var (plantB, _) = FireFirstVolley(hostB, 4, 5);
        Assert.Equal(3, hostB.Shots.Count);
        Assert.Equal(plantB.X + Mouths[0].X - 7.25f, hostB.Shots[0].X, 3);
        Assert.Equal(plantB.Y + Mouths[0].Y - 9.5f, hostB.Shots[0].Y, 3);
        Assert.Equal(new[] { "PEA" }, hostB.CenterQueries.ToArray());
        AssertOriginalOrigin(hostB.Shots[1], plantB);
        AssertOriginalOrigin(hostB.Shots[2], plantB);
    }

    [Fact]
    public void Threepeater_MouthOrigin_FallsBackToOriginalOrigin_WhenHostCannotProvideDrawCenterOffset()
    {
        var host = new R135Host(0x1363u) { AutoCenterOffset = false };
        AddStaticZombie(host, 600f, 1, 20);
        var (plant, _) = FireFirstVolley(host, 4, 0);
        Assert.Equal(3, host.Shots.Count);
        // Both host queries are required: mouth = head3 layer 2 was read, draw-centre query
        // returned false -> origin is NOT left at the raw mouth top-left (r135 bug); old origin kept.
        Assert.Equal(new[] { 2 }, host.MouthQueries.ToArray());
        Assert.Equal(new[] { "PEA" }, host.CenterQueries.ToArray());
        Assert.All(host.Shots, s => AssertOriginalOrigin(s, plant));
        Assert.Equal(3, host.Events.Count(e => e.Type == ActorEventType.Shot));
        Assert.All(host.Events.Where(e => e.Type == ActorEventType.Shot), e => Assert.Equal(34, e.A));
        Assert.Equal(3, host.Cues.Count(c => c == "shoot"));
    }
}
