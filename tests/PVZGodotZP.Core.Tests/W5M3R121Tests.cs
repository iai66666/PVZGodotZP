using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round121 W5-M3: shield-break pending anim_eat restart must not leak past StopEating/interruption into the next meal.</summary>
public class W5M3R121Tests
{
    private sealed class Host : NullActorHost, IActorHost
    {
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public new bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            var found = PlantStackRules.FindPlantTarget(actor, ZombiePlantAttackType.Chew, Plants, this);
            if (found is null) return false;
            target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y, found.Row, found.Health,
                found.Definition, found.CanBeEaten, found.Sleeping);
            return true;
        }
    }

    [Fact]
    public void ShieldBreakPendingRestart_ClearedByStopEatingWhenWholeFoodStackRemovedBeforeNextSync()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(0x16013001u);
        var sunflower = ActorSimulation.Spawn(catalog, catalog.Get("P_02"), 0x121001, 200f, host.GetRowY(0), 0, 2, true, host);
        var pot = ActorSimulation.Spawn(catalog, catalog.Get("P_34"), 0x121003, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(sunflower); host.Plants.Add(pot);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x121002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
        var guard = 0;
        while (!z.EatingActive && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        for (var i = 0; i < 5; i++) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive); Assert.True(z.LadderCarrying);
        _ = ActorSimulation.ApplyDamage(z, 500, DamageKind.Normal, host);
        Assert.Equal(0, z.ShieldHealth); Assert.False(z.LadderCarrying);
        Assert.Equal(ActorPhase.Attacking, z.Phase); Assert.True(z.EatingActive);
        Assert.Equal(0f, z.EatAnimTime); Assert.Equal(-1f, z.EatAnimLastTime);
        Assert.True(z.EatRestartPending);
        // R121 R16-MECH-01: before the next presentation Sync, the whole edible stack disappears.
        _ = ActorSimulation.ApplyDamage(sunflower, 1_000_000, DamageKind.Normal, host);
        _ = ActorSimulation.ApplyDamage(pot, 1_000_000, DamageKind.Normal, host);
        host.Advance(); ActorSimulation.Step(z, host); // Walker Attacking finds no food -> StopEating -> Walking
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.False(z.EatRestartPending); // must not leak into the next meal's A0
        Assert.Equal(0f, z.EatAnimTime); Assert.Equal(-1f, z.EatAnimLastTime);
        for (var i = 0; i < 4; i++) { host.Advance(); ActorSimulation.Step(z, host); Assert.False(z.EatRestartPending); }
    }

    [Fact]
    public void PreviewBungeeZIndex_IsBelowAllOrdinaryPreviews_WhileBattleBungeeKeepsBattleZ()
    {
        // Source CutScene.cpp 181-189: Bungee preview mRenderOrder = GROUND (200000) below
        // ordinary preview LAWN (300000); y-bucket ordinary previews are >=8 (originY70).
        Assert.Equal(5, ActorRenderOrderRules.PreviewZIndexFor(isBungeePreview: true, stateY: 50f));
        Assert.Equal(1, ActorRenderOrderRules.PreviewBungeeArmsRelativeZIndex); // preview-only arms +1; battle remains +2
        Assert.Equal(7, ActorRenderOrderRules.PreviewZIndexFor(isBungeePreview: false, stateY: 54f)); // R122 top-row ordinary seed2026121700
        Assert.True(ActorRenderOrderRules.PreviewBungeeRootZIndex + ActorRenderOrderRules.PreviewBungeeMaxRelativeOverlayZIndex <
                    ActorRenderOrderRules.PreviewZIndexFor(isBungeePreview: false, stateY: 54f));
        for (var y = 54f; y <= 500f; y += 17f)
        {
            var z = ActorRenderOrderRules.PreviewZIndexFor(isBungeePreview: false, stateY: y);
            Assert.Equal(5 + (int)Math.Clamp(y / 20f, 0f, 40f), z);
            Assert.True(ActorRenderOrderRules.PreviewBungeeRootZIndex + ActorRenderOrderRules.PreviewBungeeMaxRelativeOverlayZIndex < z);
        }
        // Non-preview battle Bungee keeps the existing row-band BattleZIndex exactly.
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(0x16013002u);
        var battleBungee = ActorSimulation.Spawn(catalog, catalog.Get("Z_21"), 0x121004, 330f, host.GetRowY(0), 0, 0, false, host);
        host.Zombies.Add(battleBungee);
        Assert.True(battleBungee.IsBungeeZombie);
        Assert.False(battleBungee.IsPreview);
        var expectedBattleZ = battleBungee.BungeeProjectileLayer ? RowBandZ.Projectile(battleBungee.Row) : RowBandZ.BungeeInitial(battleBungee.Row);
        Assert.Equal(expectedBattleZ, ActorRenderOrderRules.BattleZIndex(battleBungee));
        Assert.NotEqual(ActorRenderOrderRules.PreviewBungeeRootZIndex, ActorRenderOrderRules.BattleZIndex(battleBungee));
    }
}
