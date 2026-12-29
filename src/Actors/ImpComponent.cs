using System;

namespace PVZGodotZP.Actors;

/// <summary>W5 M8 Z_25 IMP thrown flight (Zombie.cpp 2321-2348): PHASE_IMP_GETTING_THROWN71:
/// velZ-=.05; altitude+=velZ; X-=velX; then aDiffY=GetPosYBasedOnRow(mRow)-mPosY;
/// mPosY+=aDiffY; mAltitude+=aDiffY; altitude<=0 -> LANDING72 anim_land@24fps; loop done ->
/// normal0 + StartWalkAnim0. Normal on-board Imp remains ordinary walker/eater. R163: thrown
/// is the source off-ground damage class (EffectedByDamage returns DAMAGES_OFF_GROUND bit4):
/// 127 explosions (Cherry/Doom/Jalapeno/Cob) reach it but range-flag-1 shots do not; LANDING
/// is an ordinary zombie again (not off-ground). Explosive deaths are immediate (no anim).</summary>
public sealed class ImpComponent : IActorComponent, IPreTickActorComponent
{
    public const int StateNormal = 0;
    public const int StateThrown = 71;
    public const int StateLanding = 72;
    private readonly float _gravity; private readonly float _landRate; private readonly float _landFrames;
    public ImpComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = actor; _gravity = definition.GetFloat("gravity", 0.05f);
        _landRate = definition.GetFloat("landRateFps", 24f); _landFrames = definition.GetFloat("landFrames", 6f);
    }
    public string Type => "imp";
    public void OnSpawn(ActorInstance actor, ActorContext context)
    { _ = context; actor.State = StateNormal; actor.ImpVelocityX = 0f; actor.ImpVelocityZ = 0f; actor.ImpLandingAnimationTime = 0f; actor.ImpThrownAnimationTicks = 0; actor.ShadowAddsAltitude = false; actor.ComponentOwnsWalk = false; }
    public void PreTick(ActorInstance actor, ActorContext context)
    { _ = context; actor.ComponentOwnsWalk = actor.State is StateThrown or StateLanding; }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead) return;
        // R163: source UpdateZombieImp runs inside UpdateActions, gated by !IsImmobilizied().
        // An ice-trapped/buttered thrown Imp holds its altitude and animation cursor.
        if (actor.Immobilized) return;
        actor.ShadowAddsAltitude = actor.State == StateThrown;
        if (actor.State == StateThrown)
        {
            actor.ImpThrownAnimationTicks++;
            actor.ImpVelocityZ -= _gravity;
            actor.Altitude += actor.ImpVelocityZ;
            actor.X -= actor.ImpVelocityX;
            // R163 GOTY Zombie.cpp 2329-2331 (PvZ-Portable 2329-2331): aDiffY =
            // GetPosYBasedOnRow(mRow) - mPosY; mPosY += aDiffY; mAltitude += aDiffY.
            // On the roof slope this snaps the logical ground anchor to the Imp's own X
            // (the previous StepZombieRowPosition only moved 1 px/tick) and adds the same
            // delta to altitude, so the drawn parabola is unchanged while the shadow (drawn
            // at mPosY, see Zombie::DrawShadow 9638-9646) travels along the straight slope.
            var desiredY = context.Host.GetZombieRowY(actor.X, actor.Row) + actor.RowYOffset;
            var diffY = desiredY - actor.Y;
            actor.Y += diffY;
            actor.Altitude += diffY;
            if (actor.Altitude <= 0f)
            { actor.Altitude = 0f; actor.State = StateLanding; actor.ImpLandingAnimationTime = 0f; actor.ComponentOwnsWalk = true; actor.ShadowAddsAltitude = false; }
            return;
        }
        if (actor.State == StateLanding)
        {
            actor.ImpLandingAnimationTime = Math.Min(1f, actor.ImpLandingAnimationTime + _landRate / (_landFrames * 100f));
            if (actor.ImpLandingAnimationTime >= 1f)
            { actor.State = StateNormal; actor.ImpLandingAnimationTime = 0f; actor.ComponentOwnsWalk = false; actor.Phase = ActorPhase.Walking; actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host, 0); actor.WalkHardCutPending = true; actor.ReleaseWalkPending = true; /* v1.0.23: 1051 UpdateZombieImp ends PHASE_IMP_LANDING → NORMAL + StartWalkAnim(0) inside UpdateActions; the SAME tick then runs UpdateZombiePosition→UpdateZombieWalking with the fresh anim_walk mAnimTime=0 (frame0 _ground delta). The walker component ticked earlier this tick under ComponentOwnsWalk, so flag the generic same-tick release pass (balloon/digger precedent): WalkerComponent.Tick runs after the component loop and performs that missing first walking step + prey query now. Imp only. */ actor.WalkHardCutPending = true; /* v1.0.12 1051 StartWalkAnim(0): PlayZombieReanim anim_walk blend0 hard cut. Without this the normal walk path used walkBlend=20 and blended the landing (head-rotated) pose into walk => landing head misalignment. */ }
        }
    }
}
