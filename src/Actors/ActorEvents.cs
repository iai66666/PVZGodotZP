using System;

namespace PVZGodotZP.Actors;

public enum ActorEventType
{
    Spawned,
    Shot,
    /// <summary>Animation cycle started (mShootingCounter set); no projectile yet.</summary>
    ShotStarted,
    /// <summary>Animation frame/counter reached the original Fire frame; release is pending.</summary>
    ShotFrameReached,
    SunProduced,
    Explosion,
    Chomp,
    Damaged,
    /// <summary>mBodyHealth &lt; 2/3 max: original DropArm (particle + FOLEY_LIMBS_POP).</summary>
    ArmDropped,
    /// <summary>mBodyHealth &lt; 1/3 max: original DropHead (head particle + FOLEY_LIMBS_POP).</summary>
    HeadDropped,
    Died,
    Removed,
    StateChanged,
    /// <summary>Zombie::AnimateChewEffect (0x52BB40): refresh the target plant's
    /// mEatenFlashCountdown to max(old, 25). ActorHandle is the PLANT handle so the scene
    /// bridge's existing ReportActorEvent dispatch reaches the plant Actor.OnActorEvent.</summary>
    ChewEffect,
    /// <summary>
    /// Zombie::AnimateChewEffect mouth particle (r24): the chewed actor's ChewFeedback data
    /// names the particle system; ActorHandle = chewed actor, TargetHandle = eater, X/Y = the
    /// emitter position already resolved from the eater's actor origin (mX+37, mY+40+bodyY).
    /// </summary>
    ChewParticle,
}

/// <summary>Presentation-facing event. The LevelScene bridge maps this to its own event queue.</summary>
public readonly record struct ActorEvent(
    ActorEventType Type,
    long ActorHandle,
    ActorId ActorId,
    long TargetHandle,
    int A,
    int B,
    int C,
    float X,
    float Y,
    /// <summary>DamageFlags bits for Damaged events (0 for non-damage events and old callers).</summary>
    int Flags = 0);

/// <summary>A target exposed by the scene bridge (world-space position + current health).</summary>
public readonly record struct ActorTarget(
    long Handle,
    ActorId ActorId,
    float X,
    float Y,
    int Row,
    int Health,
    ActorDefinition? Definition = null);

public readonly record struct SunRequest(
    long ActorHandle,
    int Value,
    float X,
    float Y);

public readonly record struct ExplosionRequest(
    long ActorHandle,
    int Damage,
    int RadiusColumns,
    int RadiusRows,
    float X,
    float Y,
    int Row);

/// <summary>
/// Pixel-geometry explosion request (r24, original Board::KillAllZombiesInRadius):
/// circle (CenterX, CenterY, RadiusPixels) tested against each zombie body rect, only rows
/// |row - Row| &lt;= RowSpan. The pixel circle is inclusive (dx*dx+dy*dy &lt;= r*r).
/// LegacyRadiusColumns/Rows let IActorHost implementations that only know the old column
/// approximation keep working through the default interface overload.
/// </summary>
public readonly record struct ExplosionSpec(
    long ActorHandle,
    int Damage,
    float CenterX,
    float CenterY,
    float RadiusPixels,
    int RowSpan,
    int Row,
    int LegacyRadiusColumns = 0,
    int LegacyRadiusRows = 0);

public readonly record struct ChompRequest(
    long ActorHandle,
    long TargetHandle,
    float X,
    float Y,
    int Row);

public readonly record struct ProjectileRequest(
    long OwnerHandle,
    ActorId OwnerActorId,
    string ProjectileId,
    int Damage,
    float X,
    float Y,
    int Row,
    int Direction);
