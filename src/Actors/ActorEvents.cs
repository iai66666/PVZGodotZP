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
    /// <summary>
    /// Zombie::ApplyBurn charred branch (local 1.0.0.1051 0x532b70): the zombie itself is
    /// removed at once, and a separate one-shot Zombie_charred reanim starts at (X,Y) with
    /// render order = the zombie's. A = round(AshRateFactor * 1000) in 900..1100. Presentation
    /// spawns the corpse node as a sibling so it survives the actor's queue_free.
    /// </summary>
    AshDeath,
    /// <summary>Generic presentation particle request (r54). ActorHandle owns the event, A = absolute ZIndex,
    /// X/Y = world position, Text = particle system key in particles.json. Actor base dispatches it so any
    /// component can request original particles without per-actor code.</summary>
    Particle,
    /// <summary>A zombie received Hypno-shroom mind control. X/Y = zombie raw position at the trigger.</summary>
    MindControlled,
    /// <summary>Zombie ice trap expired (mIceTrapCounter reached 0): attached ICE_TRAP_RELEASE at mX+75,mY+106.</summary>
    IceTrapReleased,
    /// <summary>W4 Z_18: source AddReanimation/AddAttachedReanim one-shot effect (Digger_rising_dirt,
    /// Zombie_surprise). Text = "reanim|animation|rateFps|loop"; A = ZIndex; X/Y world.</summary>
    OneShotReanim,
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
    int Flags = 0,
    /// <summary>Particle system key for Particle events; empty otherwise.</summary>
    string Text = "",
    /// <summary>R19: this OneShotReanim is an AddAttachedReanim-style attachment. Presentation
    /// follows the event actor at the event raw offset until the actor disappears; ordinary
    /// AddReanimation one-shots (Digger dirt/surprise, Puff) leave this false and stay static.</summary>
    bool Attached = false);

/// <summary>A target exposed by the scene bridge (world-space position + current health).</summary>
public readonly record struct ActorTarget(
    long Handle,
    ActorId ActorId,
    float X,
    float Y,
    int Row,
    int Health,
    ActorDefinition? Definition = null,
    /// <summary>False while a target is in a state that cannot be damaged by chewing
    /// (Potato Mine after leaving STATE_NOTREADY). It remains targetable/playable in
    /// the eat pose, but no bite damage or chew feedback is emitted.</summary>
    bool CanBeEaten = true,
    /// <summary>Plant is asleep (daytime nocturnal mushroom): awake-only chew triggers
    /// such as Hypno-shroom do not fire; it is eaten as an ordinary plant instead.</summary>
    bool Sleeping = false);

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
    int LegacyRadiusRows = 0,
    /// <summary>DamageFlags forwarded to ApplyAreaDamage. Burn = original burn=true (ApplyBurn).</summary>
    DamageFlags Flags = DamageFlags.None,
    /// <summary>Original Plant::GetDamageRangeFlags passed to KillAllZombiesInRadius
    /// (Cherry/Doom 127, Potato Mine 77, Explode-o-nut 33). Default 127 = legacy all.
    /// Data-driven through the component's damageRangeFlags param.</summary>
    DamageRangeFlags RangeFlags = DamageRangeFlags.All);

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


/// <summary>r116 3-6 Board::DoFwoosh (Zombie.cpp / Board.cpp 9281-9306): one REANIM_JALAPENO_FIRE
/// flame placed at 750*i/11+10 along the row, y = rowY - 10, render layer particle row+1.
/// RateMultiplier (+-0.7..1.3), Scale (0.9..1.1) and the X flip are already rolled on the
/// shared RNG by the caller in source order (rate, scale, flip per flame).</summary>
public readonly record struct FwooshFlame(float X, float Y, float RateMultiplier, float ScaleX, float ScaleY);

/// <summary>r116 3-6 Board::DoFwoosh request payload (presentation only, no damage/RNG).</summary>
public readonly record struct FwooshSpec(
    int Row,
    string Reanim,
    string Animation,
    string DoneAnimation,
    float DoneRateFps,
    int CountdownTicks,
    int FadeTicks,
    int ZIndex,
    IReadOnlyList<FwooshFlame> Flames);
