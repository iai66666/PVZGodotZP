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

    /// <summary>
    /// Board zombie-list size for Zombie::UpdatePlaying's ambient groan chance
    /// (local 0x52b34a..0x52b35c: Rand(board+0xA0 /* mZombies.mSize */) == 0, probability
    /// 1/size). The scene bridge reports the number of non-preview zombies still on the
    /// board; headless hosts simulating a single zombie inherit 1.
    /// </summary>
    int OnBoardZombieCount => 1;

    /// <summary>
    /// Board::HasLevelAwardDropped (local 0x413a40): true once the level award has dropped /
    /// the board is fading out. Ambient groans are then skipped and the counter is not
    /// reset (same as the original condition). Default false for bare simulation hosts.
    /// </summary>
    bool HasLevelAwardDropped => false;

    float GetRowY(int row);

    /// <summary>Plant-side query: the zombie this shooter should target.</summary>
    bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target);

    /// <summary>
    /// Original Plant::FindTargetZombie horizontal overlap test for melee-trigger plants
    /// (r40): Plant attack rect [attackLeft, attackRight] against the ordinary zombie body
    /// rect x+36..x+78, same row, living and headed. A zombie already in its eating phase
    /// is allowed to overlap by up to <paramref name="eatingExtraRange"/> pixels outside
    /// the plant rect (Plant.cpp aExtraRange=30 for Potato Mine), and the leftmost target
    /// wins (highest -aZombieRect.mX weight). Hosts that only implement the legacy nearest-
    /// target query inherit this non-eating geometric check.
    /// </summary>
    bool TryGetZombieTargetInRange(ActorInstance actor, float attackLeft, float attackRight,
        float eatingExtraRange, out ActorTarget target)
    {
        if (!TryGetZombieTarget(actor, out target))
            return false;
        var zombieLeft = target.X + ExplosionGeometry.ZombieBodyLeft;
        var overlap = MathF.Min(attackRight, zombieLeft + ExplosionGeometry.ZombieBodyWidth) - MathF.Max(attackLeft, zombieLeft);
        return overlap >= 0f;
    }

    /// <summary>
    /// Original Plant::FindTargetZombie horizontal-overlap selection for the melee-consume
    /// attack rect (local 1.0.0.1051 0x4675c0, called by Plant::UpdateChomper 0x461320).
    /// Same-row living headed zombies qualify when GetRectOverlap(attackRect, zombieRect)
    /// is at least -extraRange, or -eatingExtraRange while the zombie is in its eating pose
    /// (mIsEating / ActorPhase.Attacking). The leftmost qualifying zombie body wins. Hosts
    /// that only implement the legacy nearest-target query inherit a single-target
    /// geometric fallback with the wider of the two allowances.
    /// </summary>
    bool TryGetZombieTargetInAttackRect(ActorInstance actor, float attackLeft, float attackRight,
        float extraRange, float eatingExtraRange, out ActorTarget target)
    {
        if (!TryGetZombieTarget(actor, out target))
            return false;
        var allowed = MathF.Max(MathF.Max(0f, extraRange), MathF.Max(0f, eatingExtraRange));
        return MeleeTargetRules.IsInRange(attackLeft, attackRight, target.X, allowed);
    }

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
