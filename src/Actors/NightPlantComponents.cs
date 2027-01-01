using System;
using System.Collections.Generic;
using System.Text.Json;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic grave-clearing task plant (r54 Grave Buster; GOTY Plant::UpdateGraveBuster 1105-1130):
///   State 0 LANDING: body plays anim_land PLAY_ONCE_AND_HOLD (data stateAnimations 0);
///     when the clip finishes (mounting tick counts +1 check delay), enters EATING:
///     StateTimer = eatTicks (400), emits PARTICLE_GRAVE_BUSTER at mX+40,mY+40 (renderOrder+4);
///     body switches to anim_idle REANIM_LOOP @12fps (data stateAnimations 1) and sinks
///     0..30 px by the linear StateTimer curve (presentation reads eatingSinkOffsetY).
///   State 1 EATING: StateTimer counts down; at 0 the live gravestone at PixelToGridX(mX),row
///     is consumed through IActorHost.TryConsumeGraveStoneAt (night-terrain GridItem API).
///     Even without a surviving grave the plant plays PARTICLE_GRAVE_BUSTER_DIE at
///     mX+40,mY+80 (renderOrder+4), then Plant::Die (RemoveRequest) in the same tick.
///     If the plant is eaten/shoveled before the task ends it never clears the grave.
/// Every number, particle, animation and optional nocturnal flag is component/state data.
/// </summary>
public sealed class GraveConsumeComponent : IActorComponent
{
    public const int StateLanding = 0;
    public const int StateEating = 1;

    private readonly int _landingTicks;
    private readonly int _landingAnimationFrames;
    private readonly int _eatTicks;
    private readonly string _landingCue;
    private readonly float _eatingSinkOffsetY;
    private readonly string _startParticle;
    private readonly float _startParticleOffsetX;
    private readonly float _startParticleOffsetY;
    private readonly int _startParticleZOffset;
    private readonly string _clearedParticle;
    private readonly float _clearedParticleOffsetX;
    private readonly float _clearedParticleOffsetY;
    private readonly int _clearedParticleZOffset;
    private readonly bool _hasLootDrop;
    private readonly float _lootDropOffsetX;
    private readonly float _lootDropOffsetY;
    private readonly int _lootDropFactor;
    private bool _completed;

    public GraveConsumeComponent(ComponentDefinition definition)
    {
        _landingTicks = Math.Max(1, definition.GetInt("landingTicks", 60));
        // r92: anim_land frame count from data. With the PlantInitialize body-rate roll
        // (RandRangeFloat(10,15)) the landing ends when the clip really finishes; the old
        // fixed 60-tick timer held the last frame for up to ~14 ticks at rate 13.65.
        _landingAnimationFrames = Math.Max(0, definition.GetInt("landingAnimationFrames", 0));
        _eatTicks = Math.Max(1, definition.GetInt("eatTicks", 400));
        _landingCue = definition.GetString("landingCue", string.Empty);
        _eatingSinkOffsetY = definition.GetFloat("eatingSinkOffsetY", 30f);
        _startParticle = definition.GetString("startParticle", string.Empty);
        _startParticleOffsetX = definition.GetFloat("startParticleOffsetX", 40f);
        _startParticleOffsetY = definition.GetFloat("startParticleOffsetY", 40f);
        _startParticleZOffset = definition.GetInt("startParticleZOffset", 4);
        _clearedParticle = definition.GetString("clearedParticle", string.Empty);
        _clearedParticleOffsetX = definition.GetFloat("clearedParticleOffsetX", 40f);
        _clearedParticleOffsetY = definition.GetFloat("clearedParticleOffsetY", 80f);
        _clearedParticleZOffset = definition.GetInt("clearedParticleZOffset", 4);
        // r87 optional data-driven DropLootPiece at task completion. The component never
        // names a plant/level: P_12 supplies mX+40,mY,dropFactor12 from Plant.cpp:1128.
        if (definition.TryGet("lootDrop", out var lootDrop) && lootDrop.ValueKind == JsonValueKind.Object)
        {
            if (lootDrop.TryGetProperty("offsetX", out var offsetX) &&
                offsetX.ValueKind == JsonValueKind.Number && offsetX.TryGetSingle(out var parsedOffsetX))
                _lootDropOffsetX = parsedOffsetX;
            if (lootDrop.TryGetProperty("offsetY", out var offsetY) &&
                offsetY.ValueKind == JsonValueKind.Number && offsetY.TryGetSingle(out var parsedOffsetY))
                _lootDropOffsetY = parsedOffsetY;
            if (lootDrop.TryGetProperty("dropFactor", out var factor) &&
                factor.ValueKind == JsonValueKind.Number && factor.TryGetInt32(out var parsedFactor))
                _lootDropFactor = parsedFactor;
            _hasLootDrop = _lootDropFactor > 0;
        }
    }

    public string Type => "graveConsume";
    public int LandingTicks => _landingTicks;
    public int LandingAnimationFrames => _landingAnimationFrames;
    public int EatTicks => _eatTicks;
    public float EatingSinkOffsetY => _eatingSinkOffsetY;
    public bool Completed => _completed;
    public bool HasLootDrop => _hasLootDrop;
    public float LootDropOffsetX => _lootDropOffsetX;
    public float LootDropOffsetY => _lootDropOffsetY;
    public int LootDropFactor => _lootDropFactor;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _completed = false;
        actor.TargetHandle = 0;
        actor.CanBeEaten = true;
        actor.State = actor.IsPreview ? -1 : StateLanding;
        actor.StateTimer = ResolveLandingTicks(actor);
        // r59: actor.Sleeping was set by PlantSleepRules at PlantInitialize (data-driven).
        // GOTY PlantInitialize seed GRAVEBUSTER: in play -> PlayFoley(FOLEY_GRAVEBUSTERCHOMP).
        if (!actor.IsPreview && actor.AiEnabled && _landingCue.Length > 0)
            context.Cue(_landingCue);
    }

    /// <summary>
    /// r92 GOTY Plant.cpp:168 rolls the body mAnimRate=RandRangeFloat(10,15) for every plant;
    /// :357-368 starts Grave Buster anim_land at that rate (PLAY_ONCE_AND_HOLD) and :1109-1114
    /// switches to anim_idle only when Reanimation::mLoopCount>0, checked by the next 100 Hz
    /// update after the clip finished. Project equivalent: a clip with N frames at rate R
    /// finishes after ceil(N*100/R) updates, then one more update performs the loop check.
    /// landingAnimationFrames=0 keeps the old data timer (used when no body rate exists).
    /// </summary>
    private int ResolveLandingTicks(ActorInstance actor)
    {
        if (_landingAnimationFrames > 0 && actor.BodyAnimationRateFps > 0.001f)
            return Math.Max(1, (int)Math.Ceiling(_landingAnimationFrames * 100.0 / actor.BodyAnimationRateFps) + 1);
        return _landingTicks;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Sleeping)
            return;
        switch (actor.State)
        {
            case StateLanding:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                // GOTY UpdateGraveBuster: loopCount>0 -> PlayBodyReanim(anim_idle, LOOP, 10, 12),
                // mStateCountdown=400, state=EATING, AddAttachedParticle(mX+40,mY+40,renderOrder+4,
                // PARTICLE_GRAVE_BUSTER). PlantActor switches the body from stateAnimations.
                actor.State = StateEating;
                actor.StateTimer = _eatTicks;
                if (_startParticle.Length > 0)
                    context.ReportParticle(_startParticle, actor.X + _startParticleOffsetX,
                        actor.Y + _startParticleOffsetY, RowBandZ.Dust(actor.Row));
                return;

            case StateEating:
                if (_completed)
                    return;
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                _completed = true;
                // GOTY: GridItem* aGraveStone = mBoard->GetGraveStoneAt(mPlantCol,mRow);
                // if (aGraveStone) { aGraveStone->GridItemDie(); mBoard->mGravesCleared++; }
                // then AddPvzpParticle(mX+40,mY+80,renderOrder+4,GRAVE_BUSTER_DIE); Die();
                context.Host.TryConsumeGraveStoneAt(actor.X, actor.Row);
                if (_clearedParticle.Length > 0)
                    context.ReportParticle(_clearedParticle, actor.X + _clearedParticleOffsetX,
                        actor.Y + _clearedParticleOffsetY, RowBandZ.Dust(actor.Row));
                actor.RequestRemove();
                // GOTY Plant.cpp:1128: Die() then unconditional DropLootPiece(mX+40,mY,12),
                // even when the cell no longer held a grave. The request point is the source
                // (thePosX,thePosY), not the eventual coin top-left.
                if (_hasLootDrop)
                    context.Host.RequestLootPiece(actor.X + _lootDropOffsetX, actor.Y + _lootDropOffsetY,
                        _lootDropFactor, ZombieLootReason.GraveConsume);
                return;
        }
    }
}

/// <summary>
/// Generic Hypno-shroom lure (r54; GOTY Zombie::AnimateChewSound 4838-4849): while awake, a zombie
/// chewing this plant does NOT reduce its health (Zombie::EatPlant seed HYPNOSHROOM early return at
/// 7057-7072); at the next eat-reanim timed event WalkerComponent calls ActorSimulation.Charm:
/// FOLEY_FLOOP, plant Die immediately, zombie StartMindControlled (SOUND_MINDCONTROLLED,
/// mVelX=0.17, mAnimTicksPerFrame=18), PARTICLE_MIND_CONTROL at zombie+(60,40), renderOrder+1.
/// r59: actor.Sleeping is owned by PlantSleepRules.SetSleeping at PlantInitialize/wake (day:
/// Sleeping = true, no charm; a sleeping Hypno is eaten normally by Walker). This component no
/// longer mutates the sleep flag; the charm parameters keep Walker ID-agnostic.
/// </summary>
public sealed class CharmOnBiteComponent : IActorComponent
{
    public CharmOnBiteComponent(ComponentDefinition definition)
    {
        CharmCue = definition.GetString("charmCue", "floop");
        ControlCue = definition.GetString("controlCue", "mindcontrolled");
        CharmSpeed = definition.GetFloat("charmSpeed", 0.17f);
        AnimTicksPerFrame = Math.Max(1, definition.GetInt("animTicksPerFrame", 18));
        Particle = definition.GetString("particle", "mind_control");
        ParticleOffsetX = definition.GetFloat("particleOffsetX", 60f);
        ParticleOffsetY = definition.GetFloat("particleOffsetY", 40f);
        ParticleZOffset = definition.GetInt("particleZOffset", 1);
    }
    public string Type => "charmOnBite";
    public string CharmCue { get; }
    public string ControlCue { get; }
    public float CharmSpeed { get; }
    public int AnimTicksPerFrame { get; }
    public string Particle { get; }
    public float ParticleOffsetX { get; }
    public float ParticleOffsetY { get; }
    public int ParticleZOffset { get; }

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // r59: sleeping is owned by PlantSleepRules.SetSleeping; charm checks read actor.Sleeping.
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // No per-tick sleep mutation: a plant does not re-evaluate StageIsNight every update.
    }
}

/// <summary>Generic Ice-shroom rules shared by the component, ActorSimulation and tests.</summary>
public static class IceTrapRules
{
    /// <summary>GOTY Zombie::AddAttachedParticle(75, 106, PARTICLE_ICE_TRAP_RELEASE) at thaw.</summary>
    public const string ReleaseParticle = "ice_trap_release";
    public const float ReleaseParticleOffsetX = 75f;
    public const float ReleaseParticleOffsetY = 106f;
    /// <summary>GOTY Plant::IceZombies: mBoard->mIceTrapCounter = 300; an in-pool zombie hit by
    /// HitIceTrap also gets exactly this countdown (Zombie.cpp 8404-8407), no RNG draw.</summary>
    public const int PoolFreezeTicks = 300;
    /// <summary>Zombie::ApplyChill(true): aChillTime=2000, CHILLED_SPEED_FACTOR .4 (the
    /// CheckForPool frozen-water gate also calls ApplyChill(true)).</summary>
    public const int TrapChillTicks = 2000;
    public const float ChilledSpeedFactor = 0.4f;

    /// <summary>GOTY Zombie::CanBeChilled 8039-8063 (all implemented zombie families):
    /// false for the Zamboni, a bobsled team that still owns its sled (GetBobsledPosition != -1),
    /// dead/dying, the grave/dancer-rising phases, and mind-controlled zombies. Altitude is not a
    /// criterion: a dolphin rider rising OUT_OF_POOL (altitude -40..0) and a TallNut-bonked
    /// pole vaulter (altitude 30) are still chilleable in the source.
    /// R162-B03: 8058-8062 — a ZOMBIE_BOSS is only chilleable/freezable while its head attack is
    /// exposed: PHASE_BOSS_HEAD_IDLE_BEFORE_SPIT (87), HEAD_IDLE_AFTER_SPIT (88) or HEAD_SPIT (89).
    /// Enter(78)/Idle(79)/Spawning(80)/Stomping(81)/bungee/RV/head-enter/head-leave/defeated are false.</summary>
    public static bool CanBeChilled(ActorInstance? zombie) =>
        zombie is not null && zombie.IsZombie && zombie.IsAlive && !zombie.MindControlled &&
        !zombie.GraveRising && !zombie.Underground && !zombie.OffGroundOnly &&
        !zombie.Definition.HasComponent("zamboni") &&
        !zombie.IsBobsledTeamWithSled &&
        (!zombie.Definition.HasComponent("boss") ||
            zombie.State is BossComponent.HeadIdleBefore or BossComponent.HeadIdleAfter or BossComponent.HeadSpit);

    /// <summary>GOTY Zombie::HitIceTrap 8404: mInPool. SNORKEL / DOLPHIN_RIDER keep their own
    /// component flag; an ordinary zombie can only be mInPool when ZombieTypeCanGoInPool is
    /// true (data canGoInPool) and it is on a water row inside the CheckForPool range.</summary>
    public static bool IsInPool(ActorInstance? zombie, IActorHost host)
    {
        if (zombie is null || !zombie.IsZombie)
            return false;
        if (zombie.Definition.HasComponent("snorkel") || zombie.Definition.HasComponent("dolphinrider"))
            return zombie.InPool;
        if (!zombie.Definition.CanGoInPool)
            return false;
        // r118: ordinary zombies now keep the source mInPool flag (WalkerComponent.StepPoolMembership:
        // set on reaching a pool square, cleared on leaving; a zombie frozen at the water edge is
        // NOT mInPool). Using the flag (not the raw position) keeps a gate-frozen zombie out of
        // the in-pool 300-tick branch and lets its ice block draw like the source.
        _ = host;
        return zombie.InPool;
    }

    /// <summary>GOTY Zombie::CanBeFrozen 8065-8086: CanBeChilled plus the phase exclusions
    /// (pole vaulter IN_VAULT, dolphin INTO_POOL / IN_JUMP, snorkel INTO_POOL, bobsled crashing).
    /// </summary>
    public static bool CanBeFrozen(ActorInstance? zombie) =>
        CanBeChilled(zombie) && !zombie!.FreezeImmune &&
        !zombie.DamageImmune &&
        // W4 Z_17 / Zombie.cpp 8074: IsFlying() (PHASE_BALLOON_FLYING|POPPING) is never frozen;
        // Ice-shroom's ApplyChill(true) still slows it for 2000 ticks but no 20 damage is applied.
        !zombie.Flying &&
        // W4 Z_19 / Zombie.cpp 8082: IsBouncingPogo() (phases 20..28) can be chilled but not
        // frozen. Once PogoBreak returns to NORMAL the zombie is freezable again.
        !(zombie.Definition.Pogo is not null && PogoComponent.IsBouncingState(zombie.State)) &&
        // R106: Jack PHASE_JACK_IN_THE_BOX_POPPING is DamageImmune during its component
        // state; also reject the phase directly so ApplyButter mirrors CanBeFrozen even on
        // a state assigned without running the component tick.
        !(zombie.Definition.JackInTheBox is not null && zombie.State == JackInTheBoxComponent.StatePopping) &&
        zombie.Phase is not (ActorPhase.Vaulting or ActorPhase.EnteringPool or ActorPhase.DolphinIntoPool
            or ActorPhase.DolphinInJump or ActorPhase.SledCrashing) &&
        // R163 GOTY Zombie::CanBeFrozen 8137-8152: PHASE_IMP_GETTING_THROWN / PHASE_IMP_LANDING
        // are never frozen (HitIceTrap still ApplyChill(true) first via CanBeChilled, which
        // has no Imp exclusion, then returns before the ice trap and the 20 damage).
        !(zombie.Definition.HasComponent("imp") && zombie.State is ImpComponent.StateThrown or ImpComponent.StateLanding) &&
        // R62 / Zombie.cpp 8065-8086 CanBeFrozen last line: Bungee only while AT_BOTTOM.
        // Diving/Grabbing remain CanBeChilled (slow only) but Ice-shroom must not set IceTrap.
        (!zombie.IsBungeeZombie || zombie.BungeePhase == BungeeComponent.AtBottom) &&
        // v1.0.15: 1051 Zombie::CanBeFrozen 8066-8084 boss whitelist: only HEAD_IDLE_BEFORE,
        // HEAD_IDLE_AFTER and HEAD_SPIT can be frozen.
        (!zombie.IsBossZombie || BossComponent.CanBeFrozen(zombie));
}

/// <summary>
/// Generic Ice-shroom delayed global freeze (r54; GOTY Plant::UpdateIceShroom 1604-1611,
/// DoSpecial SEED_ICESHROOM 4363-4371, Plant::IceZombies 4204-4225, Zombie::HitIceTrap 8392-8429):
///   awake in-play: State = DOINGSPECIAL, StateTimer = delayTicks (100); idle body stays as-is.
///   countdown 0 -> PlayFoley(FOLEY_FROZEN); for every on-board zombie (board mZombies order):
///     cold = ChilledTicks>0 || IceTrapTicks!=0 (sampled BEFORE this hit);
///     ApplyChill(true): ChilledTicks = max(2000, old), speed factor 0.4, FOLEY_FROZEN only on 0->pos;
///     if CanBeFrozen: IceTrapTicks = cold ? RandRangeInt(300,400) : RandRangeInt(400,600);
///     then TakeDamage(20, flags 1 = bypass shield; helmet still absorbs).
///   PARTICLE_ICE_TRAP at mX+40,mY+40 RENDER_LAYER_TOP (45); Die in the same tick.
/// All timings/ranges/cues/particles are component params; no actor/level id is inspected.
/// </summary>
public sealed class IceBlastComponent : IActorComponent
{
    public const int StateDoingSpecial = 1;
    private readonly int _delayTicks;
    private readonly int _chillTicks;
    private readonly float _chillSpeedFactor;
    private readonly string _chillCue;
    private readonly int _firstMinTicks;
    // v1.1.9 v119-poolice: CN_V2 Zombie::HitIceTrap 0x5323C0 / 1051 8390-8415 use
    // Rand(101)+300 and Rand(201)+400 — the data freezeMaxTicks=600 / coldFreezeMaxTicks=400
    // are the INCLUSIVE maximum. The exclusive property/call therefore adds 1.
    private readonly int _firstMaxInclusive;
    private readonly int _coldMinTicks;
    private readonly int _coldMaxInclusive;
    private readonly int _damage;
    private readonly DamageFlags _damageFlags;
    private readonly string _freezeCue;
    private readonly string _blastParticle;
    private readonly float _blastOffsetX;
    private readonly float _blastOffsetY;
    private readonly int _blastParticleZ;
    // r114: original IceTrap particle system includes the blue IceFlash full-screen emitter.
    // Data param flashKind: "ice" (default) / "" for none; only this blast requests the flash.
    private readonly ExplosionFlashKind _flashKind;
    private bool _done;

    public IceBlastComponent(ComponentDefinition definition)
    {
        _delayTicks = Math.Max(1, definition.GetInt("delayTicks", 100));
        _chillTicks = Math.Max(1, definition.GetInt("chillTicks", 2000));
        _chillSpeedFactor = Math.Clamp(definition.GetFloat("chillSpeedFactor", 0.4f), 0.05f, 1f);
        _chillCue = definition.GetString("chillCue", "frozen");
        _firstMinTicks = definition.GetInt("freezeMinTicks", 400);
        _firstMaxInclusive = Math.Max(_firstMinTicks, definition.GetInt("freezeMaxTicks", 600));
        _coldMinTicks = definition.GetInt("coldFreezeMinTicks", 300);
        _coldMaxInclusive = Math.Max(_coldMinTicks, definition.GetInt("coldFreezeMaxTicks", 400));
        _damage = Math.Max(0, definition.GetInt("damage", 20));
        _damageFlags = (DamageFlags)definition.GetInt("damageFlagsRaw", (int)DamageFlags.BypassShield);
        _freezeCue = definition.GetString("freezeCue", "frozen");
        _blastParticle = definition.GetString("blastParticle", "ice_trap");
        _blastOffsetX = definition.GetFloat("blastParticleOffsetX", 40f);
        _blastOffsetY = definition.GetFloat("blastParticleOffsetY", 40f);
        _blastParticleZ = definition.GetInt("blastParticleZIndex", 45);
        _flashKind = ExplosionFlashRules.Parse(definition.GetString("flashKind", "ice"));
    }

    public string Type => "iceBlast";
    public int DelayTicks => _delayTicks;
    public int ChillTicks => _chillTicks;
    public int FirstFreezeMin => _firstMinTicks;
    public int FirstFreezeMaxExclusive => _firstMaxInclusive + 1;
    public int ColdFreezeMin => _coldMinTicks;
    public int ColdFreezeMaxExclusive => _coldMaxInclusive + 1;
    public bool Detonated => _done;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _done = false;
        actor.State = 0;
        actor.StateTimer = 0;
        if (actor.IsPreview || !actor.AiEnabled)
            return;
        // r59: PlantInitialize's SetSleeping ran before this OnSpawn. Asleep stays in
        // State 0/StateTimer 0 (UpdateIceShroom's !mIsAsleep gate); awake enters
        // DOINGSPECIAL immediately with delayTicks, as before.
        if (actor.Sleeping)
            return;
        actor.State = StateDoingSpecial;
        actor.StateTimer = _delayTicks;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (_done || actor.Sleeping)
            return;
        if (actor.State != StateDoingSpecial)
        {
            // GOTY UpdateIceShroom: first awake tick sets state/countdown; Plant::Update then
            // decrements mDoSpecialCountdown at the end of the same tick.
            actor.State = StateDoingSpecial;
            actor.StateTimer = _delayTicks;
        }
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        if (actor.StateTimer > 0)
            return;
        Detonate(actor, context);
    }

    private void Detonate(ActorInstance actor, ActorContext context)
    {
        _done = true;
        // Plant::DoSpecial SEED_ICESHROOM: FOLEY_FROZEN first, then IceZombies() over the live board list.
        if (_freezeCue.Length > 0)
            context.Cue(_freezeCue);
        var zombies = context.Host.ZombieInstances;
        for (var i = 0; i < zombies.Count; i++)
            HitIceTrap(zombies[i], context.Host);
        // GOTY Plant::IceZombies 4213: the board-level pool freeze. While > 0 the pool water
        // animation stops (Board::Update 5800), CheckForPool freezes zombies at the water edge
        // (6947-6953) and SpawnZombiesFromPool returns without spawning its three risers (4740).
        context.Host.BoardIceTrapRequest(IceTrapRules.PoolFreezeTicks);
        if (_blastParticle.Length > 0)
            context.ReportParticle(_blastParticle, actor.X + _blastOffsetX, actor.Y + _blastOffsetY, _blastParticleZ);
        // Original IceTrap system IceFlash: 30 tick blue full-screen flash; no board shake in
        // original Plant::IceZombies / DoSpecial (only the screen flash; Doom/Cherry/Jalapeno/
        // PotatoMine are the ShakeBoard callers).
        if (_flashKind != ExplosionFlashKind.None)
            context.ScreenFlash(_flashKind);
        actor.RequestRemove();
    }

    /// <summary>GOTY Zombie::HitIceTrap for one zombie (also used directly by probes/tests).</summary>
    public bool TriggerSpecial(ActorInstance actor, ActorContext context)
    {
        if (_done || actor.Sleeping)
            return false;
        actor.State = StateDoingSpecial;
        actor.StateTimer = 0;
        Tick(actor, context);
        return _done;
    }

    public void HitIceTrap(ActorInstance zombie, IActorHost host)
    {
        if (!IceTrapRules.CanBeChilled(zombie))
            return;
        var cold = zombie.ChilledTicks > 0 || zombie.IceTrapTicks != 0;
        var newlyChilled = zombie.ApplyChill(_chillTicks, _chillSpeedFactor);
        if (newlyChilled && _chillCue.Length > 0)
            host.PlayCue(_chillCue);
        if (!IceTrapRules.CanBeFrozen(zombie))
            return;
        // Zombie::HitIceTrap 8404-8415 (CN_V2 0x5323C0): an in-pool zombie (mInPool: Snorkel/
        // Dolphin own flag, ordinary zombies the CheckForPool water-square predicate) always
        // gets 300 ticks and consumes no RandRangeInt draw. Otherwise cold (chilled or already
        // trapped) Rand(101)+300 = 300..400 INCLUSIVE, fresh Rand(201)+400 = 400..600 INCLUSIVE.
        if (IceTrapRules.IsInPool(zombie, host))
            zombie.IceTrapTicks = IceTrapRules.PoolFreezeTicks;
        else if (cold)
            zombie.IceTrapTicks = host.Rng.NextRange(_coldMinTicks, _coldMaxInclusive + 1);
        else
            zombie.IceTrapTicks = host.Rng.NextRange(_firstMinTicks, _firstMaxInclusive + 1);
        if (_damage > 0)
            ActorSimulation.ApplyDamage(zombie, _damage, DamageKind.Normal, host, _damageFlags);
    }
}

/// <summary>
/// Generic Doom-shroom delayed area annihilation (r54; GOTY Plant::UpdateDoomShroom 1584-1602,
/// DoSpecial SEED_DOOMSHROOM 4323-4336, KillAllPlantsNearDoom 4279-4290):
///   awake in-play: State=DOINGSPECIAL, StateTimer=delayTicks (100), body anim_explode @23fps
///     PLAY_ONCE_AND_HOLD (data stateAnimations state 1), FOLEY_REVERSE_EXPLOSION at entry.
///   countdown 0: PlaySample(SOUND_DOOMSHROOM); KillAllZombiesInRadius(row, mX+40,mY+40,250,±3,
///     burn=true,flags127) -> ExplosionSpec Burn; all plants in the same cell Die
///     (KillPlantsInCellRequest); PARTICLE_DOOM at mX+40,mY+40 RENDER_LAYER_TOP (45);
///     AddACrater(col,row) counter=18000 ticks; Die in the same tick.
/// All geometry/timing/cue/particle params are data; no actor/level id is inspected.
/// </summary>
public sealed class DoomBlastComponent : IActorComponent
{
    public const int StateDoingSpecial = 1;
    private readonly int _delayTicks;
    private readonly float _radiusPixels;
    private readonly int _rowSpan;
    private readonly float _centerOffsetX;
    private readonly float _centerOffsetY;
    private readonly int _damage;
    private readonly bool _burn;
    private readonly DamageRangeFlags _rangeFlags;
    private readonly string _fuseCue;
    private readonly string _detonationCue;
    private readonly string _particle;
    private readonly int _particleZ;
    private readonly int _craterTicks;
    private readonly int _legacyRadiusColumns;
    // r114: original DoSpecial Doom order: particle -> crater -> ShakeBoard(3,-4) -> Die.
    private readonly int _shakeTicks;
    private readonly int _shakeX;
    private readonly int _shakeY;
    // r114: Doom particle system includes the purple DoomFlash full-screen emitter.
    private readonly ExplosionFlashKind _flashKind;
    private bool _detonated;

    public DoomBlastComponent(ComponentDefinition definition)
    {
        _delayTicks = Math.Max(1, definition.GetInt("delayTicks", 100));
        _radiusPixels = Math.Max(1f, definition.GetFloat("radiusPixels", 250f));
        _rowSpan = Math.Max(0, definition.GetInt("rowSpan", 3));
        _centerOffsetX = definition.GetFloat("centerOffsetX", 40f);
        _centerOffsetY = definition.GetFloat("centerOffsetY", 40f);
        _damage = definition.GetInt("damage", 1800);
        _burn = definition.GetBool("burn", true);
        // Original Plant::GetDamageRangeFlags(DOOMSHROOM) = 127 (includes OffGround bit4).
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", (int)DamageRangeFlags.All);
        _fuseCue = definition.GetString("fuseCue", "reverse_explosion");
        _detonationCue = definition.GetString("detonationCue", "doomshroom");
        _particle = definition.GetString("detonationParticle", "doom");
        _particleZ = definition.GetInt("detonationParticleZIndex", 45);
        _craterTicks = Math.Max(1, definition.GetInt("craterTicks", 18000));
        _legacyRadiusColumns = Math.Max(0, (int)MathF.Round(_radiusPixels / 80f) - 1);
        _shakeTicks = Math.Max(0, definition.GetInt("shakeTicks", 0));
        _shakeX = definition.GetInt("shakeX", 0);
        _shakeY = definition.GetInt("shakeY", 0);
        _flashKind = ExplosionFlashRules.Parse(definition.GetString("flashKind", "doom"));
    }

    public string Type => "doomBlast";
    public int DelayTicks => _delayTicks;
    public float RadiusPixels => _radiusPixels;
    public int RowSpan => _rowSpan;
    public int CraterTicks => _craterTicks;
    public bool Detonated => _detonated;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _detonated = false;
        actor.State = 0;
        actor.StateTimer = 0;
        if (actor.IsPreview || !actor.AiEnabled)
            return;
        // GOTY PlantInitialize handles Doom-shroom as a normal fungus; the State=DOINGSPECIAL,
        // countdown=100, anim_explode and FOLEY_REVERSE_EXPLOSION all happen in the first
        // awake Plant::Update (UpdateDoomShroom). Leaving state/cue to Tick keeps the original
        // cue order (DoPlantingEffects plant_placed first) and the same 100-tick detonation.
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (_detonated || actor.Sleeping)
            return;
        if (actor.State != StateDoingSpecial)
        {
            actor.State = StateDoingSpecial;
            actor.StateTimer = _delayTicks;
            if (_fuseCue.Length > 0)
                context.Cue(_fuseCue);
        }
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        if (actor.StateTimer > 0)
            return;
        Detonate(actor, context);
    }

    /// <summary>Plant::Squish -> DoSpecial for an awake Doom-shroom: detonate immediately
    /// through the normal Tick path (same RNG/damage/crater order as countdown 0).</summary>
    public bool TriggerSpecial(ActorInstance actor, ActorContext context)
    {
        if (_detonated || actor.Sleeping)
            return false;
        actor.State = StateDoingSpecial;
        actor.StateTimer = 0;
        Tick(actor, context);
        return _detonated;
    }

    private void Detonate(ActorInstance actor, ActorContext context)
    {
        _detonated = true;
        if (_detonationCue.Length > 0)
            context.Cue(_detonationCue);
        var centerX = actor.X + _centerOffsetX;
        var centerY = actor.Y + _centerOffsetY;
        // Board::KillAllZombiesInRadius(mRow,aPosX,aPosY,250,3,burn=true,127). The bridge burns
        // through ApplyBurn; charmed zombies are excluded (EffectedByDamage flags 127 lack ONLY_MINDCONTROLLED).
        var spec = new ExplosionSpec(actor.Handle, _damage, centerX, centerY, _radiusPixels, _rowSpan,
            actor.Row, _legacyRadiusColumns, _rowSpan, _burn ? DamageFlags.Burn : DamageFlags.None,
            _rangeFlags);
        context.Host.ExplosionRequest(actor, in spec);
        // KillAllPlantsNearDoom: every living plant in the same cell (including this shroom).
        context.Host.KillPlantsInCellRequest(actor, actor.X, actor.Row);
        if (_particle.Length > 0)
            context.ReportParticle(_particle, centerX, centerY, _particleZ);
        if (_flashKind != ExplosionFlashKind.None)
            context.ScreenFlash(_flashKind);
        // AddACrater(mPlantCol,mRow)->mGridItemCounter = 18000; does not touch gravestones.
        context.Host.CraterRequest(actor, actor.X, actor.Row, _craterTicks);
        // Original Plant::DoSpecial SEED_DOOMSHROOM: ... AddPvzpParticle(DOOM) -> AddACrater ->
        // ShakeBoard(3,-4) -> Die. Visual-only request; RNG/damage/save are untouched.
        if (_shakeTicks > 0)
            context.ScreenShake(_shakeX, _shakeY, _shakeTicks);
        actor.RequestRemove();
    }
}

/// <summary>
/// r54 generic zombie-vs-zombie melee target rule (GOTY Zombie::FindZombieTarget 6450-6480,
/// GetZombieRect 8305-8323, GetZombieAttackRect 8325-8347): a zombie only fights zombies with
/// the OPPOSITE mind-controlled state, in the same row, not dead/dying; GetRectOverlap(own
/// attack rect, target body rect) >= 20, or >= 0 while the target is eating (mIsEating).
/// IsWalkingBackwards mirrors both rects around mWidth: x' = mWidth - x - w. For the ordinary
/// 2-x zombie defaults (width 120, body 36..78, attack 50..70) the mirrored attack stays 50..70;
/// a Football body is 50..107 unmirrored and 13..70 mirrored. Rects are compared on the raw
/// mPos x axis only (same row), so no vertical term is needed for the horizontal overlap test.
/// </summary>
public static class ZombieMeleeRules
{
    public static float HorizontalOverlap(ActorInstance actor, ActorInstance other)
    {
        var self = actor.Definition.Melee ?? Default;
        var selfLeft = self.AttackLeft;
        if (ZombieAttackRules.IsWalkingBackwards(actor))
            selfLeft = self.Width - selfLeft - self.AttackWidth;
        // R163: read the LIVE GetZombieRect span. Boss OnSpawn sets a per-instance override
        // (bodyLeft 700 minus mPosX 700 = 0, width 90) because the source starts the boss
        // at mPosX=0 with an absolute rect x=700..790; raw Definition.Melee.BodyLeft=700
        // would place the chew target at State.X+700=1400 and no charmed zombie could reach it.
        // ZombieBodySpan.From already mirrors a backwards (mind-controlled) body around
        // mWidth, so do not mirror the target a second time here.
        var targetBody = ZombieBodySpan.From(other);
        var targetLeft = other.X + targetBody.Left;
        var selfRight = actor.X + selfLeft + self.AttackWidth;
        var targetRight = targetLeft + targetBody.Width;
        return MathF.Min(selfRight, targetRight) - MathF.Max(actor.X + selfLeft, targetLeft);
    }
    private static readonly ZombieMeleeRectDefinition Default = new();

    /// <summary>Returns the first qualifying zombie in board order (original mZombies iteration).</summary>
    public static bool TryFindFoodTarget(ActorInstance? actor, IReadOnlyList<ActorInstance>? zombies,
        out ActorTarget target)
    {
        target = default;
        if (actor is null || !actor.IsZombie || zombies is null)
            return false;
        for (var i = 0; i < zombies.Count; i++)
        {
            var other = zombies[i];
            if (other is null || ReferenceEquals(other, actor) || !other.IsZombie || !other.IsAlive || other.IsPreview)
                continue;
            if (other.Row != actor.Row || other.MindControlled == actor.MindControlled)
                continue;
            var overlap = HorizontalOverlap(actor, other);
            if (overlap < 20f && !(overlap >= 0f && other.IsEating))
                continue;
            target = new ActorTarget(other.Handle, other.ActorId, other.X, other.Y, other.Row, other.Health,
                other.Definition, other.CanBeEaten, other.Sleeping);
            return true;
        }
        return false;
    }
}
