using System;
using System.Linq;
using System.Reflection;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M8 R136 focus:5-8 data, Gargantuar smash/throw, Imp flight/landing/immunity, Marigold production/ending.</summary>
public class W5M8R136Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private sealed class M8Host : NullActorHost
    {
        public M8Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public ActorInstance? SpawnedImp;
        public override bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            foreach (var p in Plants)
                if (p.IsPlant && p.IsAlive && p.Row == actor.Row && p.X <= actor.X + 20f)
                { target = new ActorTarget(p.Handle, p.ActorId, p.X, p.Y, p.Row, p.Health, p.Definition); return true; }
            target = default; return false;
        }
        public override long SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot)
        {
            _ = leader; _ = slot;
            var imp = ActorSimulation.Spawn(Catalog, Catalog.Get(actorId), 0x136B, x, GetZombieRowY(x, row), row, 0, true, this);
            Zombies.Add(imp); SpawnedImp = imp; return imp.Handle;
        }
    }
    private static ActorInstance Spawn(M8Host host, string id, long handle, float x, int row, int col = 0)
    { var a = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, BoardGeometry.GridToPixelY(col, row, host.Terrain), row, col, true, host); return a; }

    [Fact]
    public void Level58_V3_GargantuarIntro10_19_Pool39_Marigold_Only58Routed_RewardMelonPult()
    {
        var data = Data; var l = data.GetLevel(48).Definition;
        Assert.Equal("5-8", l.Id); Assert.Equal(48, l.Index); Assert.Equal(3, l.SchemaVersion); Assert.True(l.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(l, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(49).Definition, data)); Assert.False(LevelSceneRoute.IsImplemented(data.GetLevel(50).Definition, data));
        Assert.Equal("roof", l.Terrain.Kind); Assert.Equal(15, FlowerPotRules.PreplacedRoofCells(l.Index, false, true).Length);
        Assert.Equal(39, l.SeedBank.Chooser!.Pool.Count); Assert.Equal("MARIGOLD", l.SeedBank.Chooser.Pool[^1]);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "GARGANTUAR" }, l.AllowedZombies.ToArray()); Assert.DoesNotContain("IMP", l.AllowedZombies);
        Assert.Equal(20, l.Waves.Count); Assert.Equal(1800, l.Waves.FirstCountdown); Assert.Equal(1800, l.FirstCountdownReplay); Assert.Equal(1.0, l.Waves.Points!.PointMultiplier);
        Assert.Equal(new[] { 9, 19 }, l.Waves.Points.FlagWaves.ToArray());
        Assert.Equal("GARGANTUAR", l.Waves.Points.Budgets[10].IntroZombie); Assert.Equal("GARGANTUAR", l.Waves.Points.Budgets[19].IntroZombie);
        Assert.All(l.Waves.Points.Budgets.Where(b => b.Index != 10 && b.Index != 19), b => Assert.Null(b.IntroZombie));
        Assert.Equal("grazetheroof", l.Music.Track); Assert.Equal("MELON_PULT", Assert.Single(l.Reward!.Seeds)); Assert.Equal("5-9", l.NextLevel);
        Assert.Equal(3, data.GetLevel(49).Definition.SchemaVersion); Assert.NotEqual(true, data.GetLevel(50).Definition.Capabilities?.LevelScene);
        var g = Catalog.Get("Z_24"); Assert.Equal(ActorImplementationStatus.Implemented, g.Status); Assert.Equal(3000, g.Health); Assert.True(g.HasComponent("gargantuar")); Assert.Equal(-17f, g.Melee!.BodyLeft); Assert.Equal(-38f, g.Melee.BodyTop); Assert.Equal(125f, g.Melee.BodyWidth); Assert.Equal(-30f, g.Melee.AttackLeft); Assert.Equal(89f, g.Melee.AttackWidth);
        var i = Catalog.Get("Z_25"); Assert.Equal(ActorImplementationStatus.Implemented, i.Status); Assert.Equal(270, i.Health); Assert.True(i.HasComponent("imp"));
        var m = Catalog.Get("P_39"); Assert.Equal(ActorImplementationStatus.Implemented, m.Status); Assert.Equal(300, m.Health); Assert.True(m.HasComponent("marigold")); Assert.Equal("Marigold", m.Reanim!.Body);
    }

    [Fact]
    public void Gargantuar_SmashAt064_SquishAllInSquare_ThenNormal_HalfHealth_ThrowTimed074_RoofImpKinematics()
    {
        var host = new M8Host(0x13601u); var plant = Spawn(host, "P_01", 0x136A, 200f, 2, 2); host.Plants.Add(plant);
        var g = Spawn(host, "Z_24", 0x136B, 300f, 2, 2); host.Zombies.Add(g); var gc = g.GetComponent<GargantuarComponent>()!;
        Assert.True(g.HasObject); Assert.Equal(0, g.State);
        ActorSimulation.Step(g, host);
        Assert.Equal(GargantuarComponent.StateSmashing, g.State); Assert.True(g.ComponentOwnsWalk);
        var guard = 0; while (host.SquishRequests.Count == 0 && guard++ < 200) ActorSimulation.Step(g, host);
        Assert.InRange(g.GargantuarAnimationTime, 0.64f, 0.66f); Assert.Single(host.SquishRequests); Assert.Equal((g.Handle, 2, 2), host.SquishRequests[0]);
        while (g.State != 0 && guard++ < 400) ActorSimulation.Step(g, host);
        Assert.Equal(0, g.State); Assert.Equal(0f, g.GargantuarAnimationTime); Assert.False(g.ComponentOwnsWalk); Assert.True(g.HasObject);

        // second independent board: below half health and Roof distance 650-360-180=110 (no >140 Rand subtraction)
        var h = new M8Host(0x13602u); var t = Spawn(h, "Z_24", 0x136C, 650f, 2, 0); h.Zombies.Add(t); t.ApplyDamage(1501); Assert.Equal(1499, t.Health);
        ActorSimulation.Step(t, h); Assert.Equal(GargantuarComponent.StateThrowing, t.State); Assert.True(t.HasObject); Assert.True(t.ComponentOwnsWalk);
        var g2 = 0; while (h.SpawnedImp is null && g2++ < 200) ActorSimulation.Step(t, h);
        Assert.True(MathF.Abs(t.GargantuarAnimationTime - 0.74f) < 0.02f); Assert.NotNull(h.SpawnedImp);
        var imp = h.SpawnedImp!; Assert.Equal(ImpComponent.StateThrown, imp.State); Assert.Equal(t.X - 133f, imp.X); Assert.Equal(88f, imp.Altitude); Assert.Equal(3f, imp.ImpVelocityX); Assert.Equal(0.5f * ((t.X - 540f) / 3f) * 0.05f, imp.ImpVelocityZ, 4); Assert.False(t.HasObject);
        while (t.State != 0 && g2++ < 450) ActorSimulation.Step(t, h); Assert.Equal(0, t.State); Assert.Equal(0f, t.GargantuarAnimationTime);
    }

    [Fact]
    public void Imp_Thrown_Physics_Alt0_LandingAnim24_Normal_And_ThrownLanding_DamageImmune()
    {
        var host = new M8Host(0x13603u); var imp = Spawn(host, "Z_25", 0x136D, 700f, 2, 0); host.Zombies.Add(imp);
        imp.X = 517f; imp.Row = 2; imp.Altitude = 88f; imp.State = ImpComponent.StateThrown; imp.ImpVelocityX = 3f; imp.ImpVelocityZ = 0.5f * (110f / 3f) * 0.05f; imp.Phase = ActorPhase.Walking;
        var hp = imp.Health; Assert.False(imp.ApplyDamage(1000)); Assert.Equal(hp, imp.Health);
        var guard = 0; var prevX = imp.X; while (imp.State == ImpComponent.StateThrown && guard++ < 400) { ActorSimulation.Step(imp, host); Assert.True(imp.X <= prevX); prevX = imp.X; if (imp.State == ImpComponent.StateThrown) Assert.False(imp.ApplyDamage(999)); }
        Assert.Equal(ImpComponent.StateLanding, imp.State); Assert.Equal(0f, imp.Altitude); Assert.True(guard > 10); Assert.False(imp.ApplyDamage(999)); Assert.Equal(hp, imp.Health);
        var landingTicks = 0; while (imp.State == ImpComponent.StateLanding && landingTicks++ < 100) ActorSimulation.Step(imp, host);
        Assert.Equal(ImpComponent.StateNormal, imp.State); Assert.Equal(25, landingTicks); Assert.Equal(0f, imp.ImpLandingAnimationTime); var before=imp.Health; imp.ApplyDamage(1); Assert.Equal(before - 1, imp.Health);
    }

    [Fact]
    public void Marigold_Initial0_2500_Production2350_2500_Coin10pct_SpawnSun_FinalWaveEnding6000Stops()
    {
        var host = new M8Host(0x13604u); var p = Spawn(host, "P_39", 0x136E, 120f, 2, 1); host.Plants.Add(p); var mc = p.GetComponent<MarigoldComponent>()!;
        Assert.Equal(0, p.State); Assert.InRange(p.StateTimer, 0, 2500); Assert.InRange(mc.Counter, 0, 2500);
        var f = typeof(MarigoldComponent).GetField("_counter", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (var n = 0; n < 200; n++)
        {
            f.SetValue(mc, 1); ActorSimulation.Step(p, host);
            Assert.InRange(mc.Counter, 2350, 2500); Assert.Equal(mc.Counter, p.StateTimer); Assert.Equal(n + 1, host.MarigoldCoins.Count); Assert.Equal(n + 1, host.Cues.Count(c => c == "spawn_sun"));
        }
        var gold = host.MarigoldCoins.Count(c => c.Gold); Assert.InRange(gold, 5, 35); Assert.Contains(host.MarigoldCoins, c => !c.Gold); Assert.All(host.MarigoldCoins, c => { Assert.Equal(120f, c.X); Assert.Equal(p.Y, c.Y); });

        var h = new M8Host(0x13605u); h.IsFinalWaveStarted = true; var q = Spawn(h, "P_39", 0x136F, 120f, 2, 1); h.Plants.Add(q); var qc = q.GetComponent<MarigoldComponent>()!;
        ActorSimulation.Step(q, h); Assert.Equal(MarigoldComponent.StateEnding, q.State); Assert.Equal(6000, q.MarigoldEndingTicks);
        var g = 0; while (q.MarigoldEndingTicks > 0 && g++ < 7000) ActorSimulation.Step(q, h);
        Assert.Equal(0, q.MarigoldEndingTicks); var coinsAtStop = h.MarigoldCoins.Count; var counterAtStop = qc.Counter; var cuesAtStop = h.Cues.Count(c => c == "spawn_sun");
        for (var k = 0; k < 3000; k++) ActorSimulation.Step(q, h);
        Assert.Equal(MarigoldComponent.StateEnding, q.State); Assert.Equal(coinsAtStop, h.MarigoldCoins.Count); Assert.Equal(counterAtStop, qc.Counter); Assert.Equal(cuesAtStop, h.Cues.Count(c => c == "spawn_sun"));
    }
}
