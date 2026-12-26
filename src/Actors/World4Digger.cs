using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// W4 Z_18 DIGGER_ZOMBIE contract (Zombie.cpp 353-378 Initialize; 2700-2715 DiggerLoseAxe;
/// 2717-2813 UpdateZombieDigger; 3940-3995 ZombieNotWalking; 5094-5106 IsWalkingBackwards;
/// 8039-8180 damage/ice reach; 9304-9317 HasShadow; 8995-8998 death rate 18; 8745-8781 ash).
/// States equal the source ZombiePhase numeric values 32..39.
/// </summary>
public sealed class DiggerDefinition
{
    public int TunnelingState { get; set; } = 32;
    public int RisingState { get; set; } = 33;
    public int PauseWithoutAxeState { get; set; } = 34;
    public int RiseWithoutAxeState { get; set; } = 35;
    public int StunnedState { get; set; } = 36;
    public int WalkingState { get; set; } = 37;
    public int WalkingWithoutAxeState { get; set; } = 38;
    public int CutsceneState { get; set; } = 39;

    public float TunnelSpeedMin { get; set; } = 0.66f;
    public float TunnelSpeedMax { get; set; } = 0.68f;
    public float WalkSpeed { get; set; } = 0.12f;
    public float RiseStartAltitude { get; set; } = -120f;
    public float RiseMidAltitude { get; set; } = 20f;
    public float RiseEndAltitude { get; set; } = 0f;
    public int RisingTicks { get; set; } = 130;
    public int LandingCounter { get; set; } = 30;
    public float RisingDrillRateFps { get; set; } = 20f;
    public float AnimRateFps { get; set; } = 12f;
    public string DigAnimation { get; set; } = "anim_dig";
    public string DrillAnimation { get; set; } = "anim_drill";
    public string LandingAnimation { get; set; } = "anim_landing";
    public string DizzyAnimation { get; set; } = "anim_dizzy";
    public int DizzyFrames { get; set; } = 21;
    /// <summary>UpdateZombieDigger STUNNED: body.loopCount &gt; 1 -&gt; WALKING. LOOP 21f@12fps
    /// needs ceil(21*100/12)=175 updates per loop; &gt;1 means the second crossing (350 ticks).</summary>
    public int StunnedLoopCrossings { get; set; } = 2;
    public int PauseWithoutAxeTicks { get; set; } = 200;
    public int SurpriseCounter { get; set; } = 150;
    public int TunnelDamageEligibleFlag { get; set; } = 64;
    public string TunnelSongCue { get; set; } = "foley_digger";
    public string DirtRiseCue { get; set; } = "dirt_rise";
    public string WakeupCue { get; set; } = "wakeup";
    public string TunnelParticle { get; set; } = "digger_tunnel";
    public string RiseParticle { get; set; } = "digger_rise";
    public float TunnelParticleOffsetX { get; set; } = 60f;
    public float TunnelParticleOffsetY { get; set; } = 100f;
    public float RaiseParticleOffsetX { get; set; } = 60f;
    public float RaiseParticleOffsetY { get; set; } = 118f;
    public float DirtReanimOffsetX { get; set; } = 13f;
    public float DirtReanimOffsetY { get; set; } = 97f;
    public string DirtReanim { get; set; } = "Digger_rising_dirt";
    public float DirtReanimRateFps { get; set; } = 24f;
    public string SurpriseReanim { get; set; } = "Zombie_surprise";
    public float SurpriseOffsetX { get; set; } = 23f;
    public float SurpriseOffsetY { get; set; } = 93f;
    public string PickaxeTrack { get; set; } = "Zombie_digger_pickaxe";
    public string DirtTrack { get; set; } = "Zombie_digger_dirt";
    public string HeadLightParticle { get; set; } = "zombie_headlight";
    public string CharredReanim { get; set; } = "Zombie_charred_digger";
    public string CharredAnimation { get; set; } = "anim_crumble";
    public string CharredNoAxeAnimation { get; set; } = "anim_crumble_noaxe";
    public float CharredBackwardsOffsetX { get; set; } = 14f;
    public float CharredOffsetX { get; set; } = 7f;
    public float CharredOffsetY { get; set; } = -2f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// W4 Z_18 DIGGER_ZOMBIE phase machine. During TUNNELING the shared walker is suspended
/// (ComponentOwnsWalk=true) and the component advances mPosX by mVelX = RandRangeFloat(.66,.68)
/// (PickRandomSpeed 1204-1207); at mPosX &lt; 10 the source enters DIGGER_RISING (mAltitude
/// -120, mPhaseCounter 130, anim_drill@20, dirt_rise + wakeup, tunnel particle detach,
/// StopZombieSound, digger_rise particle, Digger_rising_dirt reanim@24). Altitude uses
/// PvzpAnimateCurve(130,40,pc,-120,20,EASE_OUT) / (30,0,pc,20,0,EASE_IN); pc==30 plays
/// anim_landing, pc==0 enters STUNNED anim_dizzy LOOP blend10 12fps. STUNNED waits for
/// loopCount &gt; 1 then StartWalkAnim(20) and moves RIGHT. DiggerLoseAxe reproduces the
/// TUNNELING_PAUSE_WITHOUT_AXE 200-tick branch (rate 0, surprise attached at pc 150),
/// then RISE_WITHOUT_AXE 130 ticks, then WALKING_WITHOUT_AXE which the generic walker
/// handles with the ordinary .23..37 range and normal leftward direction.
/// </summary>
public sealed class DiggerComponent : IActorComponent
{
    public const int StateTunneling = 32;
    public const int StateRising = 33;
    public const int StatePauseWithoutAxe = 34;
    public const int StateRiseWithoutAxe = 35;
    public const int StateStunned = 36;
    public const int StateWalking = 37;
    public const int StateWalkingWithoutAxe = 38;
    public const int StateCutscene = 39;

    private readonly DiggerDefinition _spec;
    private bool _songPlaying;

    public DiggerComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.Digger ?? throw new InvalidOperationException($"{actor.Id} digger component has no digger data block");
    }

    public string Type => "digger";
    public DiggerDefinition Spec => _spec;
    public bool SongPlaying => _songPlaying;
    public bool HasAxe => _hasAxe;
    private bool _hasAxe;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _songPlaying = false;
        _hasAxe = true;
        actor.HasPickaxe = true;
        actor.HasObject = true; // ZombieInitialize 358 mHasObject=true; DiggerLoseAxe clears it
        actor.Underground = false;
        actor.OffGroundOnly = false;
        actor.HideGroundShadow = false;
        actor.Altitude = 0f;
        actor.StateTimer = 0;
        if (actor.IsPreview || !actor.AiEnabled)
        {
            actor.State = StateCutscene;
            actor.DiggerPhase = StateCutscene;
            return;
        }
        actor.State = StateTunneling;
        actor.DiggerPhase = StateTunneling;
        actor.Altitude = 0f;
        actor.ComponentOwnsWalk = true;
        actor.WalkReverse = false;
        // ZombieInitialize 370-374: the Digger branch (on-board) runs after LoadReanim's
        // StartWalkAnim and calls PlayZombieReanim("anim_dig", LOOP_FULL_LAST_FRAME, 0, 12)
        // then PickRandomSpeed -> PHASE_DIGGER_TUNNELING -> RandRangeFloat(.66,.68).
        var span = _spec.TunnelSpeedMax - _spec.TunnelSpeedMin;
        actor.Speed = _spec.TunnelSpeedMin + (span > 0f ? (float)context.Rng.NextFloatRange(span) : 0f);
        actor.WalkSpeedMinOverride = _spec.TunnelSpeedMin;
        actor.WalkSpeedMaxOverride = _spec.TunnelSpeedMax;
        SyncReachFlags(actor);
        StartSong(actor, context);
        // 371: AddAttachedParticle(60, 100, PARTICLE_DIGGER_TUNNEL) is an attachment to
        // mAttachmentID (follows mPosX/mPosY every 100 Hz update; dies on detach), not a
        // world-position particle event. The presentation ZombieActor owns that attachment
        // via DiggerComponent.HasAttachedTunnelParticle / TunnelParticleAnchor below.
    }

    /// <summary>Zombie::AddAttachedParticle(60,100,PARTICLE_DIGGER_TUNNEL) at Initialize 371:
    /// the tunnel dust lives on an on-board TUNNELING(32) Digger. RISING and the
    /// TUNNELING_PAUSE_WITHOUT_AXE of DiggerLoseAxe (2708) detach+die it immediately. A killing
    /// hit while TUNNELING keeps the attachment through the Dying animation; DieNoLoot's
    /// AttachmentDie (7429) at removal, or RemoveRequested for immediate DieWithLoot, dies it.
    /// Never spawned for previews (CUTSCENE 39) and never re-created after detach.</summary>
    public static bool HasAttachedTunnelParticle(ActorInstance actor) =>
        actor.Definition.Digger is not null && !actor.IsPreview && !actor.RemoveRequested &&
        actor.State == StateTunneling;

    /// <summary>Source AttachParticle offset: system centre = zombie mPos + (thePosX,thePosY)
    /// = (mX+60, mY+100) for PARTICLE_DIGGER_TUNNEL. AttachmentUpdateAndMove sends the live
    /// mPosX/mPosY each 100 Hz tick, so the anchor moves by the same delta as the actor.</summary>
    public static (float X, float Y) TunnelParticleAnchor(ActorInstance actor)
    {
        var spec = actor.Definition.Digger ?? throw new InvalidOperationException("not a Digger actor");
        return (actor.X + spec.TunnelParticleOffsetX, actor.Y + spec.TunnelParticleOffsetY);
    }

    /// <summary>Zombie::IsWalkingBackwards 5081-5109 for Digger: live RISING(33)/STUNNED(36)/
    /// WALKING(37); plus the dying/burned/mowered phase branch 5094-5103 returning mHasObject
    /// (our ActorPhase.Dying/Dead + HasObject; HasObject is cleared by DiggerLoseAxe).</summary>
    public static bool IsWalkingBackwards(ActorInstance actor) =>
        actor.MindControlled || (actor.Definition.Digger is not null &&
            (actor.State is StateRising or StateStunned or StateWalking ||
             (actor.HasObject && actor.Phase is ActorPhase.Dying or ActorPhase.Dead)));

    /// <summary>Zombie::EffectedByDamage 8142-8155 / 8169-8180 phase class flags.</summary>
    public static bool IsOffGroundOnly(int state) =>
        state is StateRising or StatePauseWithoutAxe or StateRiseWithoutAxe;

    public static bool IsUnderground(int state) => state == StateTunneling;

    public static bool IsShadowHidden(int state) =>
        state is StateTunneling or StateRising or StatePauseWithoutAxe or StateRiseWithoutAxe;

    private void SyncReachFlags(ActorInstance actor)
    {
        actor.DiggerPhase = actor.State;
        actor.Underground = IsUnderground(actor.State);
        actor.OffGroundOnly = IsOffGroundOnly(actor.State);
        actor.HideGroundShadow = IsShadowHidden(actor.State);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive)
            return;
        SyncReachFlags(actor);
        if (actor.HeadDropped) StopSound(actor, context.Host);
        if (actor.State is StateWalking or StateWalkingWithoutAxe or StateCutscene)
            return;
        if (actor.IceTrapTicks > 0)
            return; // IsImmobilizied: UpdatePlaying skips UpdateActions and mPhaseCounter--
        // Zombie::Update 4347-4350: mPhaseCounter-- (if >0) before UpdateActions.
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        switch (actor.State)
        {
            case StateTunneling:
                if (actor.X < 10.0f)
                    EnterRising(actor, context);
                else
                    MoveTunnel(actor);
                break;
            case StateRising:
                UpdateRise(actor, context, false);
                break;
            case StatePauseWithoutAxe:
                if (actor.StateTimer == _spec.SurpriseCounter)
                    EmitSurprise(actor, context);
                if (actor.StateTimer <= 0)
                    EnterRiseWithoutAxe(actor, context);
                break;
            case StateRiseWithoutAxe:
                UpdateRise(actor, context, true);
                break;
            case StateStunned:
                if (actor.StateTimer <= 0)
                    EnterWalking(actor, context);
                break;
        }
        // R163: source UpdatePlaying runs CheckIfPreyCaught after UpdateZombiePosition
        // (movement); a TUNNELING digger only ever targets a buried Potato Mine there.
        if (actor.State == StateTunneling)
            actor.GetComponent<WalkerComponent>()?.TunnelDiggerPreyTick(actor, context);
        SyncReachFlags(actor);
    }

    private void MoveTunnel(ActorInstance actor)
    {
        // ZombieNotWalking(): mIsEating stops UpdateZombieWalking's TUNNELING movement.
        if (actor.EatingActive)
            return;
        // UpdateZombieWalking 4116-4130/4147-4154: TUNNELING uses aSpeed=mVelX directly
        // (no _ground, no chill) and IsWalkingBackwards selects +aSpeed, else mPosX -= aSpeed.
        var backward = IsWalkingBackwards(actor);
        actor.X += backward ? actor.Speed : -actor.Speed;
    }

    private void EnterRising(ActorInstance actor, ActorContext context)
    {
        actor.Altitude = _spec.RiseStartAltitude;
        actor.State = StateRising;
        actor.StateTimer = _spec.RisingTicks;
        context.Cue(_spec.DirtRiseCue);
        context.Cue(_spec.WakeupCue);
        StopSound(actor, context.Host);
        context.ReportParticle(_spec.RiseParticle, actor.X + _spec.RaiseParticleOffsetX,
            actor.Y + _spec.RaiseParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
        // AddReanimation(mPosX+13, mPosY+97, mRenderOrder+1, REANIM_DIGGER_DIRT) rate 24.
        context.Host.ReportActorEvent(new ActorEvent(ActorEventType.OneShotReanim, actor.Handle, actor.ActorId,
            0, ActorRenderOrderRules.ZombieEffectZ(actor), 0, 0, actor.X + _spec.DirtReanimOffsetX, actor.Y + _spec.DirtReanimOffsetY,
            0, ReanimSpec(_spec.DirtReanim, string.Empty, _spec.DirtReanimRateFps, false)));
        SyncReachFlags(actor);
    }

    private void UpdateRise(ActorInstance actor, ActorContext context, bool withoutAxe)
    {
        if (actor.StateTimer > 40)
            actor.Altitude = EaseOut(actor.StateTimer, 130f, 40f, _spec.RiseStartAltitude, _spec.RiseMidAltitude);
        else
            actor.Altitude = EaseIn(actor.StateTimer, 30f, 0f, _spec.RiseMidAltitude, _spec.RiseEndAltitude);
        if (actor.StateTimer == _spec.LandingCounter)
            context.Report(ActorEventType.StateChanged, 0, 0, (int)(actor.StateTimer * 100f), 0, actor.X, actor.Y);
        if (actor.StateTimer > 0)
            return;
        actor.Altitude = 0f;
        if (withoutAxe)
        {
            EnterWalkingWithoutAxe(actor, context);
            return;
        }
        actor.State = StateStunned;
        // loopCount > 1 of anim_dizzy LOOP 21 frames at 12 fps: two crossings.
        actor.StateTimer = (int)MathF.Ceiling(_spec.StunnedLoopCrossings * _spec.DizzyFrames * 100f /
            MathF.Max(0.001f, _spec.AnimRateFps));
        SyncReachFlags(actor);
    }

    /// <summary>PvzpAnimateCurve(timeStart, timeEnd, age, start, end, EASE_OUT/CURVE_INV_QUAD).</summary>
    public static float EaseOut(float age, float start, float end, float from, float to)
    {
        var t = Math.Clamp((age - start) / (end - start), 0f, 1f);
        return from + (to - from) * (2f * t - t * t);
    }

    public static float EaseIn(float age, float start, float end, float from, float to)
    {
        var t = Math.Clamp((age - start) / (end - start), 0f, 1f);
        return from + (to - from) * (t * t);
    }

    private static string ReanimSpec(string reanim, string animation, float rateFps, bool loop) =>
        $"{reanim}|{animation}|{rateFps.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{(loop ? 1 : 0)}";

    private void EmitSurprise(ActorInstance actor, ActorContext context)
    {
        // AddAttachedReanim(23, 93, REANIM_ZOMBIE_SURPRISE) at PAUSE pc==150.
        context.Host.ReportActorEvent(new ActorEvent(ActorEventType.OneShotReanim, actor.Handle, actor.ActorId,
            0, RowBandZ.ZombieLimb(actor.Row), 0, 0, actor.X + _spec.SurpriseOffsetX, actor.Y + _spec.SurpriseOffsetY,
            0, ReanimSpec(_spec.SurpriseReanim, string.Empty, 12f, false)));
    }

    private void EnterRiseWithoutAxe(ActorInstance actor, ActorContext context)
    {
        actor.Altitude = _spec.RiseStartAltitude;
        actor.State = StateRiseWithoutAxe;
        actor.StateTimer = _spec.RisingTicks;
        context.Cue(_spec.DirtRiseCue);
        context.ReportParticle(_spec.RiseParticle, actor.X + _spec.RaiseParticleOffsetX,
            actor.Y + _spec.RaiseParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
        context.Host.ReportActorEvent(new ActorEvent(ActorEventType.OneShotReanim, actor.Handle, actor.ActorId,
            0, ActorRenderOrderRules.ZombieEffectZ(actor), 0, 0, actor.X + _spec.DirtReanimOffsetX, actor.Y + _spec.DirtReanimOffsetY,
            0, ReanimSpec(_spec.DirtReanim, string.Empty, _spec.DirtReanimRateFps, false)));
        SyncReachFlags(actor);
    }

    private void EnterWalking(ActorInstance actor, ActorContext context)
    {
        actor.State = StateWalking;
        actor.StateTimer = 0;
        actor.ComponentOwnsWalk = false;
        actor.WalkReverse = true;
        actor.WalkSpeedMinOverride = _spec.WalkSpeed;
        actor.WalkSpeedMaxOverride = _spec.WalkSpeed;
        actor.WalkHardCutPending = false; // StartWalkAnim(20): blend 20
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
        actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host);
        actor.ReleaseWalkPending = true;
        SyncReachFlags(actor);
    }

    private void EnterWalkingWithoutAxe(ActorInstance actor, ActorContext context)
    {
        actor.State = StateWalkingWithoutAxe;
        actor.StateTimer = 0;
        actor.ComponentOwnsWalk = false;
        actor.WalkReverse = false;
        actor.WalkSpeedMinOverride = null;
        actor.WalkSpeedMaxOverride = null;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
        actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host);
        actor.ReleaseWalkPending = true;
        SyncReachFlags(actor);
    }

    /// <summary>Zombie::DiggerLoseAxe 2700-2715. Magnet-shroom is not implemented yet; this is
    /// the generic hook it will call. Returns true when the phase was TUNNELING.</summary>
    public bool TryLoseAxeForMagnet(ActorInstance actor, IActorHost host)
    {
        if (!_hasAxe)
            return false;
        _hasAxe = false;
        actor.HasPickaxe = false;
        actor.HasObject = false; // DiggerLoseAxe 2700-2715 mHasObject=false
        var wasTunneling = actor.State == StateTunneling;
        if (wasTunneling)
        {
            actor.State = StatePauseWithoutAxe;
            actor.StateTimer = _spec.PauseWithoutAxeTicks;
            StopSound(actor, host);
            SyncReachFlags(actor);
        }
        return wasTunneling;
    }

    public void StopSoundIfPlaying(ActorInstance actor, IActorHost host) => StopSound(actor, host);

    private void StartSong(ActorInstance actor, ActorContext context)
    {
        if (_songPlaying || string.IsNullOrEmpty(_spec.TunnelSongCue)) return;
        context.Cue(_spec.TunnelSongCue);
        _songPlaying = true;
    }

    private void StopSound(ActorInstance actor, IActorHost host)
    {
        _ = actor;
        if (!_songPlaying) return;
        _songPlaying = false;
        host.StopCue(_spec.TunnelSongCue);
    }
}

