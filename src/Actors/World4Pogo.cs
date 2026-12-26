using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// W4 Z_19 POGO_ZOMBIE contract. Evidence: Zombie.cpp 602-611 (ZombieInitialize POGO
/// branch), 1199-1203 (PickRandomSpeed .45), 1402-1428 (PogoBreak), 1430-1525
/// (UpdateZombiePogo), 4111-4154 (walking uses mVelX and chilled factor), 6832
/// (CheckIfPreyCaught skips a bouncing pogo), 8025-8028 (GetPosYBasedOnRow -16),
/// 5981-5983 (GetDrawPos +16), 6215-6218 (DrawIceTrap -10,+20), 3566-3570 (DropHead ->
/// PogoBreak + POGO_HEAD particle), 3786-3792 (lost-arm image overrides), 8082
/// (CanBeFrozen false while bouncing), 9538-9551 (shadow altitude add), 8951-8954
/// (PlayDeathAnim clears the altitude), 8640-8643 (MowDown DropHead + altitude 0).
/// All constants are data on ActorDefinition.Pogo; no actor/legacy/level id is read.
/// </summary>
public sealed class PogoDefinition
{
    public int NormalState { get; set; } = 0;
    public int BouncingState { get; set; } = 20;
    public int HighBounce1State { get; set; } = 21;
    public int HighBounce2State { get; set; } = 22;
    public int HighBounce3State { get; set; } = 23;
    public int HighBounce4State { get; set; } = 24;
    public int HighBounce5State { get; set; } = 25;
    public int HighBounce6State { get; set; } = 26;
    public int ForwardBounce2State { get; set; } = 27;
    public int ForwardBounce7State { get; set; } = 28;
    /// <summary>POGO_BOUNCE_TIME = 80 (Zombie.cpp 1435-1525; POGO init Rand(80)+1).</summary>
    public int BounceTime { get; set; } = 80;
    /// <summary>PvzpAnimateCurveFloat(80,0,pc,9.0f,height+9.0f,CURVE_BOUNCE_SLOW_MIDDLE).</summary>
    public float MinAltitude { get; set; } = 9f;
    public float DefaultHeight { get; set; } = 40f;
    public float HighBounce1Height { get; set; } = 50f;
    public float HighBounceHeightStep { get; set; } = 20f;
    public float ForwardBounce2Height { get; set; } = 90f;
    public float ForwardBounce7Height { get; set; } = 170f;
    public int FoleyPhaseCounter { get; set; } = 5;
    public string FoleyCue { get; set; } = "pogo_zombie";
    public int AnimationResetPhaseCounter { get; set; } = 7;
    public int TallNutCheckPhaseCounter { get; set; } = 70;
    public string TallNutBonkCue { get; set; } = "bonk";
    public string StickTrack { get; set; } = "Zombie_pogo_stick";
    public float StickParticleOffsetY { get; set; } = 30f;
    public string BreakParticle { get; set; } = "zombie_pogo";
    /// <summary>Zombie::GetPosYBasedOnRow 8025-8028: POGO mPosY is 16 px above an ordinary zombie.</summary>
    public float RowYOffset { get; set; } = -16f;
    /// <summary>ZombieInitialize 608: mZombieAttackRect = Rect(10,0,30,115).</summary>
    public float InitialAttackLeft { get; set; } = 10f;
    public float InitialAttackWidth { get; set; } = 30f;
    /// <summary>PogoBreak 1423-1424: mZombieAttackRect = Rect(20,17,50,115), mZombieRect=(36,17,42,115).</summary>
    public float BrokenAttackLeft { get; set; } = 20f;
    public float BrokenAttackWidth { get; set; } = 50f;
    public float InitialBodyTop { get; set; } = 0f;
    public float BrokenBodyTop { get; set; } = 17f;
    /// <summary>UpdateZombiePogo 1516: mVelX = (mX - aPlant->mX + 60) / POGO_BOUNCE_TIME.</summary>
    public float ForwardDistanceOffsetX { get; set; } = 60f;
    /// <summary>PickRandomSpeed 1200-1203: ZOMBIE_POGO always sets mVelX = 0.45 (no RNG draw).</summary>
    public float BounceSpeed { get; set; } = 0.45f;
    public string BounceAnimation { get; set; } = "anim_pogo";
    public float BounceAnimationRateFps { get; set; } = 40f;
    /// <summary>Zombie::DrawIceTrap 6213-6218: POGO adjusts the shared (46,92) ice overlay origin
    /// by (-10,+20). Presentation-only.</summary>
    public float IceTrapOffsetX { get; set; } = -10f;
    public float IceTrapOffsetY { get; set; } = 20f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Z_19 POGO_ZOMBIE phase machine. States are the source ZombiePhase values 20..28
/// (BOUNCING=20, HIGH_BOUNCE_1..6=21..26, FORWARD_BOUNCE_2=27, FORWARD_BOUNCE_7=28).
/// While bouncing the shared walker is suspended (ComponentOwnsWalk=true) and this
/// component reproduces Zombie::Update order: mPhaseCounter--, UpdateZombieWalking
/// (aSpeed=mVelX, chilled x ChillSpeedFactor), then UpdateZombiePogo (altitude curve,
/// pc==7 animation reset, pc==5 FOLEY_POGO_ZOMBIE, pc==70 FORWARD_BOUNCE_2 Tall-nut
/// bonk, pc==0 vault-target query and phase rotation). PogoBreak clears mHasObject,
/// restores the normal attack/body rects, StartWalkAnim(0) (hard cut; PickRandomSpeed
/// .45 + Rand(2)) and sets HEIGHT_FALLING (Falling=true, Altitude kept until it hits 0).
/// </summary>
public sealed class PogoComponent : IActorComponent
{
    private readonly PogoDefinition _spec;

    public PogoComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.Pogo ?? throw new InvalidOperationException($"{actor.Id} pogo component has no pogo data block");
    }

    public const int StateNormal = 0;
    public const int StateBouncing = 20;
    public const int StateHighBounce1 = 21;
    public const int StateForwardBounce2 = 27;

    public string Type => "pogo";
    public PogoDefinition Spec => _spec;

    /// <summary>Plant::FindTargetZombie 4850-4856 + 4864-4867: a Potato Mine skips a POGO that still
    /// carries its stick (mHasObject), exactly like the pole-vaulter in-vault skips. R69: it also
    /// skips Z_21 Bungee whenever mTargetCol != mPlantCol (adjacent-column body overlap must not
    /// arm/explode the mine; only a Bungee targeting this mine's column is a candidate).</summary>
    public static bool PotatoMineSkipsTarget(ActorInstance plant, ActorInstance zombie) =>
        plant.Definition.FindComponent("proximityMine") is not null &&
        ((zombie.Definition.Pogo is not null && zombie.HasObject) ||
         // R71: ActorSceneBridge.Spawn passes column:0, so ActorInstance.Column is NOT the
         // planted cell. Use the authoritative X-derived PlantStackRules.CellColumn (mPlantCol).
         (zombie.IsBungeeZombie && zombie.BungeeTargetCol != PlantStackRules.CellColumn(plant)));

    /// <summary>Plant::FindTargetZombie 4839-4842: Chomper skips only PHASE_POGO_BOUNCING (20),
    /// not HIGH_BOUNCE_1 / FORWARD_BOUNCE_2. R69: it also skips a Z_21 Bungee targeting this
    /// Chomper's own column (mTargetCol == mPlantCol); a Bungee targeting another column remains
    /// a normal candidate under the ordinary range/eligibility rules.</summary>
    public static bool ChomperSkipsTarget(ActorInstance plant, ActorInstance zombie) =>
        plant.Definition.FindComponent("meleeConsume") is not null &&
        ((zombie.Definition.Pogo is not null && zombie.State == StateBouncing) ||
         // R71: real planted column comes from X (PlantStackRules.CellColumn), never Column=0.
         (zombie.IsBungeeZombie && zombie.BungeeTargetCol == PlantStackRules.CellColumn(plant)));

    public static bool IsBouncingState(int state) => state >= 20 && state <= 28;
    public bool IsBouncing(ActorInstance actor) => IsBouncingState(actor.State);

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Switch branch runs for previews too (no IsOnBoard gate): mVariant=false; phase=
        // BOUNCING; mPhaseCounter=Rand(80)+1; mHasObject=true; attack rect (10,0,30,115);
        // PlayZombieReanim(anim_pogo, PLAY_ONCE_AND_HOLD, 0, 40) with mAnimTime=1.0.
        actor.Variant = false;
        actor.HasObject = true;
        actor.State = _spec.BouncingState;
        actor.StateTimer = 1 + context.Rng.NextBelow(Math.Max(1, _spec.BounceTime));
        actor.Altitude = 0f;
        actor.ComponentOwnsWalk = true;
        actor.SetAttackRectOverride(_spec.InitialAttackLeft, _spec.InitialAttackWidth);
        actor.BodyTopOffset = _spec.InitialBodyTop;
        actor.PogoAnimationResetPending = false;
        actor.PogoPreviewAnimationTicks = -1; // Initialize: mAnimTime=1.0 held last frame
        actor.ShadowAddsAltitude = true;
        if (!actor.IsPreview && actor.Row >= 0)
        {
            actor.RowYOffset = _spec.RowYOffset;
            actor.Y += _spec.RowYOffset;
        }
    }

    /// <summary>R145 chooser preview half of Zombie::Update 4325-4375: off-board previews set
    /// doUpdate=true (IsOnBoard false), decrement mPhaseCounter and call UpdateZombiePogo even
    /// though UpdatePlaying is skipped. No host context, no rewards/cues, no horizontal walk
    /// and no shared RNG: just phase timer, source altitude curve, pc==7 anim reset, and the
    /// pc==0 no-plant branch (back to BOUNCING 80, speed .45). This is why the preview moves
    /// in the original; the former preview clock only ticked Bungee and left Pogo on held pose.</summary>
    public void TickPreview(ActorInstance actor)
    {
        if (actor.IsPreview != true || !actor.IsAlive || !IsBouncingState(actor.State))
            return;
        if (actor.StateTimer > 0) actor.StateTimer--;
        actor.Altitude = BounceAltitude(actor.StateTimer, _spec.DefaultHeight, _spec);
        if (actor.StateTimer == _spec.AnimationResetPhaseCounter)
        {
            actor.PogoAnimationResetPending = true;
            // Same tick's trailing Zombie::Animate advances mAnimTime once after the reset.
            actor.PogoPreviewAnimationTicks = 1;
        }
        else if (actor.PogoPreviewAnimationTicks >= 0)
            actor.PogoPreviewAnimationTicks++;
        if (actor.StateTimer != 0) return;
        // Off-board has no plant target: UpdateZombiePogo pc==0 takes the no-plant branch.
        actor.State = _spec.BouncingState;
        actor.Speed = _spec.BounceSpeed;
        actor.StateTimer = _spec.BounceTime;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive)
            return;
        if (!IsBouncingState(actor.State))
        {
            actor.ShadowAddsAltitude = actor.Falling;
            return;
        }
        actor.ShadowAddsAltitude = true;
        if (actor.IceTrapTicks > 0)
            return; // IsImmobilizied: no mPhaseCounter--, no walking, no UpdateZombiePogo

        // Zombie::Update 4347-4350: mPhaseCounter-- happens before walking / pogo update.
        if (actor.StateTimer > 0)
            actor.StateTimer--;

        // UpdateZombieWalking 4120-4128: IsBouncingPogo -> aSpeed=mVelX (== actor.Speed),
        // chilled multiplier applies, mPosX -= aSpeed (no _ground gait for a bouncing pogo).
        var speed = actor.Speed;
        if (actor.ChilledTicks > 0)
            speed *= actor.ChillSpeedFactor;
        var direction = ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f;
        actor.X -= speed * direction;
        actor.WalkDeltaX = -speed * direction;

        UpdatePogo(actor, context);
    }

    private void UpdatePogo(ActorInstance actor, ActorContext context)
    {
        var state = actor.State;
        var counter = actor.StateTimer;
        var height = _spec.DefaultHeight;
        if (state >= _spec.HighBounce1State && state <= _spec.HighBounce6State)
            height = _spec.HighBounce1Height + _spec.HighBounceHeightStep * (state - _spec.HighBounce1State);
        else if (state == _spec.ForwardBounce2State)
            height = _spec.ForwardBounce2Height;
        else if (state == _spec.ForwardBounce7State)
            height = _spec.ForwardBounce7Height;
        actor.Altitude = BounceAltitude(counter, height, _spec);

        if (counter == _spec.AnimationResetPhaseCounter)
            actor.PogoAnimationResetPending = true;
        if (counter == _spec.FoleyPhaseCounter)
            context.Cue(_spec.FoleyCue);

        if (state == _spec.ForwardBounce2State && counter == _spec.TallNutCheckPhaseCounter)
        {
            if (context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Vault, out var target) &&
                TallNutComponent.From(target.Definition) is { } tall)
            {
                if (tall.BonkCue.Length > 0)
                    context.Cue(tall.BonkCue);
                if (tall.BlockParticle.Length > 0)
                    context.ReportParticle(tall.BlockParticle, target.X + tall.BlockParticleOffsetX,
                        target.Y + tall.BlockParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
                actor.ShieldType = 0;
                actor.ShieldHealth = 0;
                PogoBreak(actor, context, false);
                return;
            }
        }

        if (counter != 0)
            return;

        ActorTarget plant = default;
        var onBoard = !actor.IsPreview;
        var hasPlant = onBoard && context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Vault, out plant);
        if (!hasPlant)
        {
            actor.State = _spec.BouncingState;
            // PickRandomSpeed for ZOMBIE_POGO is the fixed 0.45 branch; no RNG draw.
            actor.Speed = _spec.BounceSpeed;
            actor.StateTimer = _spec.BounceTime;
            return;
        }

        if (state == _spec.HighBounce1State)
        {
            actor.State = _spec.ForwardBounce2State;
            actor.Speed = (actor.X - plant.X + _spec.ForwardDistanceOffsetX) / Math.Max(1, _spec.BounceTime);
            actor.StateTimer = _spec.BounceTime;
        }
        else
        {
            actor.State = _spec.HighBounce1State;
            actor.Speed = 0f;
            actor.StateTimer = _spec.BounceTime;
        }
    }

    /// <summary>PvzpAnimateCurveFloat(80,0,pc,9.0f,height+9.0f,CURVE_BOUNCE_SLOW_MIDDLE):
    /// warp=(pc-80)/(0-80); bounce=1-|2w-1|; invQuad=2b-b^2; clamped to start for w>=1.
    /// </summary>
    public static float BounceAltitude(int phaseCounter, float height, PogoDefinition spec)
    {
        var warp = (phaseCounter - (float)spec.BounceTime) / (0f - spec.BounceTime);
        if (warp <= 0f) return spec.MinAltitude;
        if (warp >= 1f) return spec.MinAltitude;
        var bounce = 1f - MathF.Abs(2f * warp - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return height * warped + spec.MinAltitude;
    }

    /// <summary>
    /// Zombie::PogoBreak (1402-1428). Caller already verified HasObject? The source
    /// re-checks it; when !mHasObject this is a no-op. theDamageFlags &amp; DAMAGE_DOESNT_LEAVE_BODY
    /// (16) suppresses the PARTICLE_ZOMBIE_POGO stick drop. Does not check phase.
    /// </summary>
    public bool PogoBreak(ActorInstance actor, ActorContext context, bool doesNotLeaveBody)
    {
        if (!actor.HasObject)
            return false;
        if (!doesNotLeaveBody && !string.IsNullOrEmpty(_spec.BreakParticle))
        {
            var x = actor.X + 15f;
            var y = actor.Y + 40f;
            if (context.Host.TryGetActorTrackCenter(actor, _spec.StickTrack, out var point))
            {
                x = point.X;
                y = point.Y;
            }
            context.ReportParticle(_spec.BreakParticle, x, y + _spec.StickParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
        }
        actor.HasObject = false;
        actor.State = _spec.NormalState;
        actor.StateTimer = 0;
        actor.Falling = true; // HEIGHT_FALLING: altitude steps --1 per awake tick until 0
        actor.PogoAnimationResetPending = false;
        actor.SetAttackRectOverride(_spec.BrokenAttackLeft, _spec.BrokenAttackWidth);
        actor.BodyTopOffset = _spec.BrokenBodyTop;
        actor.ShieldHealth = 0;
        actor.ShieldType = 0;
        // StartWalkAnim(0): PickRandomSpeed (.45) + Rand(2) walk clip roll, hard clip cut.
        var walker = actor.GetComponent<WalkerComponent>();
        if (walker is not null)
        {
            actor.WalkHardCutPending = true;
            actor.Phase = ActorPhase.Walking;
            actor.ComponentOwnsWalk = false;
            walker.StartWalkAnim(actor, context.Host);
        }
        return true;
    }

    /// <summary>Plant.cpp 1931-1943 -> Zombie::PogoBreak(16U) without the stick particle.
    /// Only callable while the pogo still carries the stick (mHasObject).</summary>
    public static bool BreakForMagnet(ActorInstance zombie, ActorContext context)
    {
        if (zombie.GetComponent<PogoComponent>() is not { } pogo)
            return false;
        return pogo.PogoBreak(zombie, context, doesNotLeaveBody: true);
    }

    /// <summary>Zombie::CanBeFrozen 8065-8086: IsBouncingPogo() returns false (chill still applies).</summary>
    public static bool BlocksFreeze(int state) => IsBouncingState(state);

    /// <summary>Zombie::PlayDeathAnim 8951-8954: mAltitude=0 for POGO before the death clip.</summary>
    public void OnDeathStart(ActorInstance actor)
    {
        actor.Altitude = 0f;
        actor.PogoAnimationResetPending = false;
    }
}