using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r66: ActorSimulation raises exactly one Zombie::DropLoot request per life at the
/// original semantic points. NullActorHost records them; bare hosts keep a no-op default.</summary>
public class ZombieLootHooksR66Tests
{
    private static ActorInstance Spawn(ActorCatalog catalog, ActorDefinition def, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(catalog, def, handle, 520f, 240f, 2, 0, true, host);

    [Fact]
    public void HeadThreshold_RequestsAtThresholdOnly_ThenLethalDoesNotRollAgain()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(42u);
        var zombie = Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNormal), host);
        Assert.False(zombie.DroppedLoot);
        Assert.Empty(host.LootRequests);
        // 270 -> 70: arm (<180) and head (<90) thresholds. Head drop requests DropLoot once.
        Assert.False(ActorSimulation.ApplyDamage(zombie, 200, DamageKind.Normal, host));
        Assert.True(zombie.IsAlive && zombie.HeadDropped && zombie.ArmDropped);
        Assert.True(zombie.DroppedLoot);
        Assert.Single(host.LootRequests);
        Assert.Equal((zombie.Handle, ZombieLootReason.HeadThreshold), host.LootRequests[0]);
        // Further headless hits and the final lethal hit cannot consume another Rand(30000).
        Assert.False(ActorSimulation.ApplyDamage(zombie, 10, DamageKind.Normal, host));
        Assert.Single(host.LootRequests);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 1000, DamageKind.Normal, host));
        Assert.False(zombie.IsAlive);
        Assert.Single(host.LootRequests);
    }

    [Fact]
    public void SingleLethalHit_CrossingHeadThreshold_RequestsOnceAtThreshold()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(43u);
        var zombie = Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNormal), host);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 270, DamageKind.Normal, host));
        Assert.False(zombie.IsAlive);
        Assert.True(zombie.HeadDropped);
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.HeadThreshold, host.LootRequests[0].Reason);
    }

    [Fact]
    public void NormalDeath_WithoutDamageStates_RequestsAfterDeathNotBefore()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(44u);
        // r80/r87/r92: Z_06 newspaper, Z_07 screen door, Z_08 football, Z_09 dancer and
        // Z_10 backup dancer all own damageStates/death (threshold loot fires first).
        // The no-threshold legacy path is represented by the remaining data-only Z_11 row.
        var zombie = Spawn(catalog, catalog.Get("Z_11"), host);
        Assert.Null(zombie.Definition.DamageStates);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 100000, DamageKind.Normal, host));
        Assert.False(zombie.IsAlive);
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.NormalDeath, host.LootRequests[0].Reason);
        Assert.True(zombie.DroppedLoot);
    }

    [Fact]
    public void Newspaper_LethalHit_CrossesHeadThreshold_RequestsOnceAtThreshold()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(441u);
        var zombie = Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNewspaper), host);
        Assert.NotNull(zombie.Definition.DamageStates);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 100000, DamageKind.Normal, host));
        Assert.False(zombie.IsAlive);
        Assert.True(zombie.HeadDropped);
        Assert.False(zombie.ArmDropped); // remaining body health is 0, arm needs > 0
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.HeadThreshold, host.LootRequests[0].Reason);
        Assert.True(zombie.DroppedLoot);
    }

    [Fact]
    public void DieWithLoot_ChomperHammerPath_RequestsOnce()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(45u);
        var zombie = Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNormal), host);
        Assert.True(ActorSimulation.DieWithLoot(zombie, host));
        Assert.True(zombie.RemoveRequested && zombie.ImmediateBodyRemoval);
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.DieWithLoot, host.LootRequests[0].Reason);
        Assert.False(ActorSimulation.DieWithLoot(zombie, host));
        Assert.Single(host.LootRequests);
    }

    [Fact]
    public void MowerSquash_RequestsAtMowDownStart_NotAgainOnCompletion()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(46u);
        var zombie = Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNormal), host);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 1000, DamageKind.Mower, host));
        Assert.True(zombie.MowerSquashStarted);
        Assert.True(zombie.DroppedLoot);
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.MowerSquash, host.LootRequests[0].Reason);
        // Advance the squash timeline to removal: UpdateMowered's DieWithLoot must not re-roll.
        for (var i = 0; i < 80 && !zombie.RemoveRequested; i++)
            ActorSimulation.Step(zombie, host);
        Assert.True(zombie.RemoveRequested);
        Assert.Single(host.LootRequests);
    }

    [Fact]
    public void CharredAshDeath_RequestsAfterRateRoll_Once()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(47u);
        var zombie = Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNormal), host);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 1, DamageKind.Explosion, host, DamageFlags.Burn));
        Assert.True(zombie.AshDeathStarted && zombie.RemoveRequested);
        Assert.True(zombie.DroppedLoot);
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.AshDeath, host.LootRequests[0].Reason);
        // A second burn call on the already dead actor is rejected and adds no request.
        Assert.False(ActorSimulation.ApplyDamage(zombie, 1, DamageKind.Explosion, host, DamageFlags.Burn));
        Assert.Single(host.LootRequests);
    }

    [Fact]
    public void PreviewZombie_NeverRequestsLoot_AndPlantDeathDoesNotEither()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(48u);
        var preview = ActorSimulation.Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNormal), 10, 520f, 240f, 2, 0,
            aiEnabled: false, host, isPreview: true);
        ActorSimulation.DieWithLoot(preview, host);
        Assert.Empty(host.LootRequests);
        var plant = ActorSimulation.Spawn(catalog, catalog.GetPlant(0), 11, 80f, 240f, 2, 0, true, host);
        Assert.True(ActorSimulation.ApplyDamage(plant, 100000, DamageKind.Normal, host));
        Assert.Empty(host.LootRequests);
    }
}
