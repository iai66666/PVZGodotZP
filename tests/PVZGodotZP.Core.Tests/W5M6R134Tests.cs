using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M6 R134 focus:5-6 data, GARLIC yuckyFace, CATAPULT Z23+BASKETBALL.</summary>
public class W5M6R134Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();
    public readonly record struct LobShot(long Owner,string ProjectileId,float X,float Y,int Row,float VX,float VY,float VZ,float AccZ,DamageRangeFlags Flags);
    private sealed class M6Host : NullActorHost, IActorHost
    {
        public M6Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public List<LobShot> LobShots { get; } = new();
        public List<ProjectileRequest> AllShots { get; } = new();
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            var plant = Plants.FirstOrDefault(p => p.IsAlive && p.IsPlant && p.Row == actor.Row);
            target = plant is null ? default : new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health, plant.Definition, plant.CanBeEaten, plant.Sleeping);
            return plant is not null;
        }
        public void SpawnLobbedProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, float vx, float vy, float vz, float az, DamageRangeFlags flags)
        {
            LobShots.Add(new LobShot(owner.Handle, projectile.Id, x, y, row, vx, vy, vz, az, flags));
            AllShots.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage, x, y, row, 1));
        }
    }
    private static ActorInstance SpawnPlant(M6Host host, string id, int col, int row, long handle)
    {
        var a = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, BoardGeometry.GridToPixelX(col), BoardGeometry.GridToPixelY(col, row, host.Terrain), row, col, true, host);
        host.Plants.Add(a); return a;
    }

    [Fact]
    public void Level56_V3_Data_CatapultIntro_Pool37_UmbrellaLeafReward_NextPending()
    {
        var data = Data; var l = data.GetLevel(46).Definition;
        Assert.Equal("5-6", l.Id); Assert.Equal(46, l.Index); Assert.Equal(3, l.SchemaVersion); Assert.True(l.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(l, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(47).Definition, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(48).Definition, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(49).Definition, data)); Assert.False(LevelSceneRoute.IsImplemented(data.GetLevel(50).Definition, data));
        Assert.Equal("roof", l.Terrain.Kind); Assert.Equal(15, FlowerPotRules.PreplacedRoofCells(l.Index, false, true).Length);
        Assert.Equal(20, l.Waves.Count); Assert.Equal(20, l.Waves.Points!.Budgets.Count); Assert.Equal(1800, l.Waves.FirstCountdown); Assert.Equal(1800, l.FirstCountdownReplay);
        Assert.Equal(new[] { 9, 19 }, l.Waves.Points.FlagWaves.ToArray()); Assert.Equal(1.0, l.Waves.Points.PointMultiplier);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "CATAPULT_ZOMBIE" }, l.AllowedZombies.ToArray());
        Assert.Equal(37, l.SeedBank.Chooser!.Pool.Count); Assert.Equal("GARLIC", l.SeedBank.Chooser.Pool[^1]);
        Assert.Equal(new[] { 9, 10, 19 }, l.Waves.Points.Budgets.Where(b => b.IntroZombie != null || b.Index == 9).Select(b => b.Index).ToArray());
        Assert.Null(l.Waves.Points.Budgets[9].IntroZombie); Assert.Equal("CATAPULT_ZOMBIE", l.Waves.Points.Budgets[10].IntroZombie); Assert.Equal("CATAPULT_ZOMBIE", l.Waves.Points.Budgets[19].IntroZombie);
        Assert.Contains("CATAPULT_ZOMBIE", l.Waves.Points.Budgets[10].ForcedZombies); Assert.Contains("CATAPULT_ZOMBIE", l.Waves.Points.Budgets[19].ForcedZombies);
        Assert.Equal("grazetheroof", l.Music.Track); Assert.Equal("UMBRELLA_LEAF", Assert.Single(l.Reward!.Seeds)); Assert.Equal("5-7", l.NextLevel);
        Assert.Equal(3, data.GetLevel(47).Definition.SchemaVersion); Assert.Equal(3, data.GetLevel(48).Definition.SchemaVersion); Assert.Equal(3, data.GetLevel(49).Definition.SchemaVersion); Assert.NotEqual(true, data.GetLevel(50).Definition.Capabilities?.LevelScene);
    }

    [Fact]
    public void Garlic_Data_AndYuckyFace_FirstChewPause_70_170RowSwitch_270Restore_NoChewDamage()
    {
        var d = Catalog.Get("P_37"); Assert.Equal(ActorImplementationStatus.Implemented, d.Status); Assert.Equal(400, d.Health);
        Assert.NotNull(d.Reanim); Assert.Equal("Garlic", d.Reanim!.Body); Assert.True(d.HasComponent("garlic"));
        var host = new M6Host(0x13401u); var garlic = SpawnPlant(host, "P_37", 1, 0, 0x134A);
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_01"), 0x134B, garlic.X + 20f, BoardGeometry.GridToPixelY(1, 0, host.Terrain), 0, 0, true, host); host.Zombies.Add(z);
        z.Speed = 0.23f;
        var guard = 0; while (!z.YuckyFace && guard++ < 60) ActorSimulation.Step(z, host);
        Assert.True(z.YuckyFace); Assert.Equal(0, z.YuckyFaceCounter); Assert.Equal(400, garlic.Health); Assert.True(host.Cues.Any(c => c == "chomp"));
        // First bite only starts yuck; chew damage stays skipped while yucky (EatPlant 7041).
        while (z.YuckyFaceCounter < 70 && guard++ < 200) { ActorSimulation.Step(z, host); Assert.Equal(400, garlic.Health); }
        Assert.Equal(70, z.YuckyFaceCounter); Assert.True(z.YuckyFace); Assert.False(z.EatingActive); Assert.Equal(400, garlic.Health);
        while (z.YuckyFaceCounter < 170 && guard++ < 300) { ActorSimulation.Step(z, host); Assert.Equal(400, garlic.Health); }
        Assert.Equal(170, z.YuckyFaceCounter); Assert.True(z.YuckyFace); Assert.Equal(1, z.Row); // row0: up out of board, single allowed neighbor down1
        while (z.YuckyFaceCounter < 271 && guard++ < 500) ActorSimulation.Step(z, host);
        Assert.False(z.YuckyFace); Assert.Equal(0, z.YuckyFaceCounter); Assert.Equal(400, garlic.Health);
    }

    [Fact]
    public void CatapultZ23_Data_AndLaunching300_FireAt545_BasketballLob_SummonDecrement_Reload()
    {
        var d = Catalog.Get("Z_23"); Assert.Equal(ActorImplementationStatus.Implemented, d.Status); Assert.Equal(850, d.Health);
        Assert.Contains("catapult", d.Components.Select(c => c.Type)); Assert.Equal("anim_shoot", d.Reanim!.Shoot); Assert.Equal("anim_walk", d.Reanim.Walk);
        var p = Catalog.GetProjectile("BASKETBALL"); Assert.Equal(75, p.Damage); Assert.Equal(ProjectileMotionKind.Lobbed, p.Motion); Assert.Equal("basketball", p.FireCues[0]);
        var host = new M6Host(0x13402u); var plant = SpawnPlant(host, "P_01", 3, 0, 0x134C);
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_23"), 0x134D, plant.X + 150f, BoardGeometry.GridToPixelY(3, 0, host.Terrain), 0, 0, true, host); host.Zombies.Add(z);
        Assert.Equal(20, z.CatapultSummonCounter); Assert.Equal(0, z.State);
        ActorSimulation.Step(z, host);
        Assert.Equal(CatapultComponent.StateLaunching, z.State); Assert.Equal(300, z.StateTimer); Assert.True(z.ComponentOwnsWalk); Assert.Empty(host.LobShots);
        var launchX = z.X; var originX = launchX + 113f; var originY = z.Y - 44f; var rangeX = MathF.Max(40f, originX - plant.X - 20f); var rangeY = plant.Y - originY;
        var ticks = 0; while (host.LobShots.Count == 0 && ticks++ < 90) ActorSimulation.Step(z, host);
        Assert.Single(host.LobShots); var shot = host.LobShots[0]; Assert.Equal("BASKETBALL", shot.ProjectileId); Assert.Equal(originX, shot.X, 3); Assert.Equal(originY, shot.Y, 3);
        Assert.Equal(0, shot.Row); Assert.Equal(-rangeX / 120f, shot.VX, 3); Assert.Equal(0f, shot.VY); Assert.Equal(rangeY / 120f - 7f, shot.VZ, 3); Assert.Equal(0.115f, shot.AccZ); Assert.Equal((DamageRangeFlags)13, shot.Flags);
        Assert.True(host.Cues.Contains("basketball")); Assert.Equal(73, ticks); Assert.Equal(20, z.CatapultSummonCounter);
        var all = 0; while (z.State == CatapultComponent.StateLaunching && all++ < 100) ActorSimulation.Step(z, host);
        Assert.Equal(CatapultComponent.StateReloading, z.State); Assert.Equal(19, z.CatapultSummonCounter); Assert.Equal(61, all);
        var reload = 0; while (z.State == CatapultComponent.StateReloading && reload++ < 400) ActorSimulation.Step(z, host);
        Assert.Equal(CatapultComponent.StateLaunching, z.State); Assert.Equal(300, z.StateTimer); Assert.Equal(19, z.CatapultSummonCounter);
        // one ball left -> after the next complete loop, counter0 transitions to Normal/walk.
        z.CatapultSummonCounter = 1; var finish = 0; while (z.State != CatapultComponent.StateNormal && finish++ < 300) ActorSimulation.Step(z, host);
        Assert.Equal(CatapultComponent.StateNormal, z.State); Assert.Equal(0, z.CatapultSummonCounter); Assert.False(z.ComponentOwnsWalk);
    }
}
