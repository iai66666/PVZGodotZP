using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M7 R135 focus: 5-7 v3 data, UMBRELLA_LEAF trigger/countdown/reflecting/render layer/3x3/Bungee bounce.</summary>
public class W5M7R135Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private sealed class M7Host : NullActorHost, IActorHost { public M7Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; } }
    private static ActorInstance Plant(M7Host host, string id, int col, int row, long handle) {
        var a = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, BoardGeometry.GridToPixelX(col), BoardGeometry.GridToPixelY(col, row, host.Terrain), row, col, true, host); host.Plants.Add(a); return a; }

    [Fact]
    public void Level57_V3_Data30Waves_NoIntro_Pool38_RewardMarigold_NextPending()
    {
        var data = Data; var l = data.GetLevel(47).Definition;
        Assert.Equal("5-7", l.Id); Assert.Equal(47, l.Index); Assert.Equal(3, l.SchemaVersion); Assert.True(l.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(l, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(48).Definition, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(49).Definition, data)); Assert.False(LevelSceneRoute.IsImplemented(data.GetLevel(50).Definition, data));
        Assert.Equal("roof", l.Terrain.Kind); Assert.Equal(15, FlowerPotRules.PreplacedRoofCells(l.Index, false, true).Length);
        Assert.Equal("chooser", l.SeedBank.Mode); Assert.Equal(10, l.SeedBank.Capacity); Assert.Equal(6, l.SeedBank.Chooser!.Required);
        Assert.Equal(38, l.SeedBank.Chooser.Pool.Count); Assert.Equal("UMBRELLA_LEAF", l.SeedBank.Chooser.Pool[^1]);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUNGEE_ZOMBIE", "LADDER_ZOMBIE", "CATAPULT_ZOMBIE" }, l.AllowedZombies.ToArray());
        Assert.Equal(30, l.Waves.Count); Assert.Equal(30, l.Waves.Points!.Budgets.Count); Assert.Equal(1800, l.Waves.FirstCountdown); Assert.Equal(1800, l.FirstCountdownReplay); Assert.Equal(1.0, l.Waves.Points.PointMultiplier);
        Assert.Equal(new[] { 9, 19, 29 }, l.Waves.Points.FlagWaves.ToArray());
        Assert.All(l.Waves.Points.Budgets, b => Assert.Null(b.IntroZombie)); // 5-7 no introduced/forced intro zombie
        Assert.Equal("grazetheroof", l.Music.Track); Assert.Equal("MARIGOLD", Assert.Single(l.Reward!.Seeds)); Assert.Equal("5-8", l.NextLevel);
        Assert.Equal(3, data.GetLevel(48).Definition.SchemaVersion); Assert.Equal(3, data.GetLevel(49).Definition.SchemaVersion); Assert.NotEqual(true, data.GetLevel(50).Definition.Capabilities?.LevelScene);
    }

    [Fact]
    public void Umbrella_Trigger_Countdown5_Reflects_AnimBlock60_ThenNotReady_RenderOrder_3x3()
    {
        var d = Catalog.Get("P_38"); Assert.Equal(ActorImplementationStatus.Implemented, d.Status); Assert.Equal(300, d.Health); Assert.True(d.HasComponent("umbrella")); Assert.Equal("Umbrellaleaf", d.Reanim!.Body);
        var host = new M7Host(0x13501u); var u = Plant(host, "P_38", 3, 2, 0x135A); var c = u.GetComponent<UmbrellaComponent>()!;
        Assert.Equal(UmbrellaComponent.StateNotReady, u.State); Assert.Equal(RowBandZ.At(2, RowBandZ.PlantSlot), ActorRenderOrderRules.BattleZIndex(u));
        Assert.True(c.TryTrigger(u)); Assert.False(c.TryTrigger(u)); Assert.Equal(UmbrellaComponent.StateTriggered, u.State); Assert.Equal(5, u.StateTimer); Assert.False(u.UmbrellaProjectileLayer);
        for (var i = 0; i < 5; i++) ActorSimulation.Step(u, host);
        Assert.Equal(UmbrellaComponent.StateReflecting, u.State); Assert.Equal(0, u.StateTimer); Assert.True(u.UmbrellaProjectileLayer);
        Assert.Equal(RowBandZ.Projectile(2), ActorRenderOrderRules.BattleZIndex(u));
        Assert.True(MathF.Abs(u.UmbrellaAnimationTime - 5f * 22f / (13f * 100f)) < 0.0001f);
        for (var i = 0; i < 54; i++) ActorSimulation.Step(u, host);
        Assert.Equal(UmbrellaComponent.StateReflecting, u.State);
        ActorSimulation.Step(u, host);
        Assert.Equal(UmbrellaComponent.StateNotReady, u.State); Assert.Equal(0, u.StateTimer); Assert.False(u.UmbrellaProjectileLayer); Assert.Equal(0f, u.UmbrellaAnimationTime);
        Assert.Equal(RowBandZ.At(2, RowBandZ.PlantSlot), ActorRenderOrderRules.BattleZIndex(u));
        // Board::FindUmbrellaPlant: first live non-NotOnGround umbrella with |dcol|<=1,|drow|<=1.
        var u2 = Plant(host, "P_38", 2, 1, 0x135B); Plant(host, "P_01", 3, 2, 0x135C);
        Assert.Same(u, UmbrellaComponent.FindUmbrellaPlant(host.Plants, 2, 1));
        Assert.Same(u, UmbrellaComponent.FindUmbrellaPlant(host.Plants, 4, 3));
        Assert.Null(UmbrellaComponent.FindUmbrellaPlant(host.Plants, 5, 2));
        Assert.Null(UmbrellaComponent.FindUmbrellaPlant(host.Plants, 3, 4));
        Assert.Same(u2, UmbrellaComponent.FindUmbrellaPlant(new[] { u2 }, 1, 0));
        u2.Sleeping = false; u2.CanBeEaten = false;
    }

    [Fact]
    public void BungeeLanding_Altitude40_FindsUmbrella_TriggersAndRises_WithHitUmbrella()
    {
        var host = new M7Host(0x13503u); var u = Plant(host, "P_38", 3, 2, 0x135D);
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_21"), 0x135E, 300f, BoardGeometry.GridToPixelY(3, 2, host.Terrain), 2, 3, true, host); host.Zombies.Add(z);
        z.AiEnabled = true; z.BungeePhase = BungeeComponent.Diving; z.Altitude = 45f; z.BungeeTargetCol = 3; z.Row = 2; z.BungeeRelatedHandle = 0;
        ActorSimulation.Step(z, host);
        Assert.Equal(BungeeComponent.Rising, z.BungeePhase); Assert.True(z.BungeeHitUmbrella); Assert.True(z.BungeeProjectileLayer);
        Assert.Equal(UmbrellaComponent.StateTriggered, u.State); Assert.Equal(5, u.StateTimer);
        Assert.Contains("boing", host.Cues);
        Assert.True(z.Altitude > 0f && z.Altitude < 45f);
    }
}
