using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r40 Snow Pea: ProjectileDefinition drives the original cyan ProjectileSnowPea.png,
/// the two-cue fire foley (shoot + snow_pea_sparkles), and the 1000-tick chill
/// contract whose presentation tint comes from Zombie::DrawReanim 0x52bf60.
/// Generic projectile/state tests only; no level ids are involved.
/// </summary>
public class SnowPeaR40Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void SnowPeaDefinition_SelectsDedicatedTextureAndOriginalCues()
    {
        var catalog = Catalog;
        var snow = catalog.GetProjectile("SNOW_PEA");
        var pea = catalog.GetProjectile("PEA");
        var puff = catalog.GetProjectile("PUFF");

        // EN 1.0.0.1051 Projectile::Draw 0x46e540: type 1 selects IMAGE_PROJECTILESNOWPEA;
        // type 0 selects IMAGE_PROJECTILEPEA. Both source images are static 28x28 cels.
        Assert.Equal("images/ProjectileSnowPea.png", snow.Image);
        Assert.Equal("images/ProjectilePea.png", pea.Image);
        Assert.NotEqual(pea.Image, snow.Image);
        Assert.Equal("#FFFFFFFF", snow.Tint);
        Assert.Equal("#FFFFFFFF", pea.Tint);

        // Plant::Fire 0x466e00: FOLEY_THROW then FOLEY_SNOW_PEA_SPARKLES for seed 5.
        Assert.Equal(new[] { "shoot" }, pea.FireCues);
        Assert.Equal(new[] { "shoot", "snow_pea_sparkles" }, snow.FireCues);
        // r60: Plant::Fire plays FOLEY_THROW ("shoot") then FOLEY_PUFF ("puff").
        Assert.Equal(new[] { "shoot", "puff" }, puff.FireCues);
        Assert.Equal("frozen", snow.ChillCue);
        Assert.Equal(string.Empty, pea.ChillCue);

        // Existing simulation contract stays intact; this is the tint from 0x52c23b.
        Assert.Equal(1000, snow.ChillTicks);
        Assert.Equal(0.4f, snow.ChillSpeedFactor, 3);
        Assert.Equal(800f, snow.MaxX, 3); // r64: original CheckForCollision 0x46ce9d hard board cap
        Assert.Equal(800f, pea.MaxX, 3);
        Assert.Equal(800f, puff.MaxX, 3);
        Assert.Equal(75, SimCombat.ChilledTintR);
        Assert.Equal(75, SimCombat.ChilledTintG);
        Assert.Equal(255, SimCombat.ChilledTintB);
    }

    [Fact]
    public void PeaAndSnowPea_ReleaseTheirDataDrivenFireCues()
    {
        Assert.Equal(new[] { "shoot" }, FirstShotCues("PEASHOOTER"));
        Assert.Equal(new[] { "shoot", "snow_pea_sparkles" }, FirstShotCues("SNOW_PEA"));
    }

    [Fact]
    public void Chill_FirstApplication_RefreshMax_ExpiresAtZero_AndCanReapply()
    {
        var catalog = Catalog;
        var zombie = new ActorInstance();
        zombie.Initialize(catalog.GetZombie(0), 9001, 400f, 280f, 2, 0, true);
        var host = new RecordingHost(11);

        Assert.Equal(0, zombie.ChilledTicks);
        Assert.False(ActorSimulation.ApplyChill(zombie, 0, 0.2f));
        Assert.Equal(0, zombie.ChilledTicks);
        Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
        Assert.Equal(1000, zombie.ChilledTicks);
        Assert.Equal(0.4f, zombie.ChillSpeedFactor, 3);

        for (var tick = 0; tick < 400; tick++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }
        Assert.Equal(600, zombie.ChilledTicks);

        // A shorter refresh never reduces the remaining countdown, and is not a new chill.
        Assert.False(ActorSimulation.ApplyChill(zombie, 500, 0.5f));
        Assert.Equal(600, zombie.ChilledTicks);
        Assert.Equal(0.5f, zombie.ChillSpeedFactor, 3);
        // A full 1000-tick hit extends 600 → 1000 (max) without replaying the first-chill cue.
        Assert.False(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
        Assert.Equal(1000, zombie.ChilledTicks);
        Assert.Equal(0.4f, zombie.ChillSpeedFactor, 3);

        for (var tick = 0; tick < 999; tick++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }
        Assert.Equal(1, zombie.ChilledTicks);
        host.Tick++;
        ActorSimulation.Step(zombie, host);
        Assert.Equal(0, zombie.ChilledTicks);

        // Expiry restores the untinted state; a later hit is a fresh 0 → positive chill.
        Assert.True(ActorSimulation.ApplyChill(zombie, 1000, 0.4f));
        Assert.Equal(1000, zombie.ChilledTicks);
        Assert.Equal(0.4f, zombie.ChillSpeedFactor, 3);
    }

    private static string[] FirstShotCues(string legacyPlantId)
    {
        var catalog = Catalog;
        var plantDef = catalog.Plants.Single(p => string.Equals(p.LegacyId, legacyPlantId, StringComparison.Ordinal));
        var zombieDef = catalog.GetZombie(0);
        var host = new RecordingHost(7)
        {
            ZombieTarget = new ActorTarget(99, zombieDef.Key, 500f, 280f, 2, 270),
        };
        var actor = ActorSimulation.Spawn(catalog, plantDef, 1, 40f, 280f, 2, 0, true, host);
        host.Plants.Add(actor);
        for (var i = 0; i < 800 && host.Projectiles.Count == 0; i++)
        {
            host.Tick++;
            actor.SetVisualMuzzle(0f, 0f);
            ActorSimulation.Step(actor, host);
        }
        Assert.Single(host.Projectiles);
        Assert.Equal(plantDef.Projectile, host.Projectiles[0].ProjectileId);
        return host.Cues.ToArray();
    }

    private sealed class RecordingHost : IActorHost
    {
        public RecordingHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorTarget? ZombieTarget { get; set; }
        public List<ActorInstance> Plants { get; } = new();
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<string> Cues { get; } = new();

        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            target = ZombieTarget.GetValueOrDefault();
            return ZombieTarget.HasValue;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            return false;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage, x, y, row, direction));
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
