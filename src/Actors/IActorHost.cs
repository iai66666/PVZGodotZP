using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// The only contract between the actor runtime and a scene. LevelScene implements
/// this bridge; the actor code never references LevelScene, World or BattleScene.
/// </summary>
public interface IActorHost
{
    int Tick { get; }
    bool IsNight { get; }
    Mt19937 Rng { get; }

    float GetRowY(int row);

    /// <summary>Plant-side query: the zombie this shooter should target.</summary>
    bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target);

    /// <summary>Zombie-side query: the plant this walker should eat.</summary>
    bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target);

    void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction);
    void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind);
    void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows);
    /// <summary>
    /// Pixel-geometry explosion (r24). Hosts that only implement the legacy column overload
    /// inherit this default, which forwards the legacy approximation.
    /// </summary>
    void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) =>
        ExplosionRequest(source, spec.Damage, spec.LegacyRadiusColumns, spec.LegacyRadiusRows);
    void SunRequest(ActorInstance source, int value, float x, float y);
    void ChompRequest(ActorInstance source, ActorTarget target);
    void ReportActorEvent(in ActorEvent evt);
    void PlayCue(string cue);
}

/// <summary>Headless/default host: deterministic tick + RNG, records requests, no targets.</summary>
public sealed class NullActorHost : IActorHost
{
    public NullActorHost(uint seed = 1u)
    {
        Rng = new Mt19937(seed);
    }

    public int Tick { get; private set; }
    public bool IsNight { get; set; }
    public Mt19937 Rng { get; }
    public List<ProjectileRequest> Projectiles { get; } = new();
    public List<ActorEvent> Events { get; } = new();
    public List<SunRequest> Suns { get; } = new();
    public List<ExplosionRequest> Explosions { get; } = new();
    public List<ExplosionSpec> ExplosionSpecs { get; } = new();
    public List<ChompRequest> Chomps { get; } = new();
    public List<(ActorInstance Source, ActorTarget Target, int Damage)> DamageRequests { get; } = new();
    public List<string> Cues { get; } = new();

    public void Advance() => Tick++;

    public float GetRowY(int row) => 80f + row * 100f;

    public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        return false;
    }

    public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        return false;
    }

    public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction)
    {
        Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage, x, y, row, direction));
    }

    public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) =>
        DamageRequests.Add((source, target, damage));

    public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) =>
        Explosions.Add(new ExplosionRequest(source.Handle, damage, radiusColumns, radiusRows, source.X, source.Y, source.Row));

    public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec)
    {
        ExplosionSpecs.Add(spec);
        Explosions.Add(new ExplosionRequest(source.Handle, spec.Damage, spec.LegacyRadiusColumns, spec.LegacyRadiusRows,
            spec.CenterX, spec.CenterY, spec.Row));
    }

    public void SunRequest(ActorInstance source, int value, float x, float y) =>
        Suns.Add(new SunRequest(source.Handle, value, x, y));

    public void ChompRequest(ActorInstance source, ActorTarget target) =>
        Chomps.Add(new ChompRequest(source.Handle, target.Handle, source.X, source.Y, source.Row));

    public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);

    public void PlayCue(string cue) => Cues.Add(cue);
}
