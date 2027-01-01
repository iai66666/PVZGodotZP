using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

public sealed class WalkerComponent : IActorComponent
{
    private static readonly float[] DefaultEatTimedEvents = { 0.14f, 0.68f };
    private static readonly float[] PoleVaultEatTimedEvents = { 0.38f, 0.80f };
    // r118 residual-b B-05: Zombie::Animate 4989-4993 ZOMBIE_BOBSLED (all 4 team members,
    // including the post-crash walkers) uses aLeftHandTime=0.33, aRightHandTime=0.83.
    private static readonly float[] BobsledEatTimedEvents = { 0.33f, 0.83f };
    // R162-B03: Zombie.cpp 4994-4997 ZOMBIE_IMP uses aLeftHandTime=0.33, aRightHandTime=0.79.
    private static readonly float[] ImpEatTimedEvents = { 0.33f, 0.79f };
    private readonly int _eatIntervalTicks;
    private readonly int _eatDamage;
    private readonly float _chilledEatIntervalFactor;
    private readonly float _chilledEatAnimationRateFactor;
    private readonly float _speedMin;
    private readonly float _speedMax;
    private readonly int _spawnSpeedRolls;
    private readonly WalkDefinition? _walk;
    // R164 GOTY Zombie::HasYuckyFaceImage 4695-4711: the 10 original zombie types that swap
    // anim_head1 for the grossout head while mYuckyFace && counter 70..270. Types without the
    // image skip the long hold (counter jumps 21 -> 170 in UpdateYuckyFace). Declared in data
    // as walker.params.hasYuckyFaceImage.
    private readonly bool _hasYuckyFaceImage;
    private VaultComponent? _vault;

    public WalkerComponent(ComponentDefinition definition, ActorDefinition actorDefinition)
    {
        _speedMin = definition.GetFloat("speedMin", 0.3f);
        _speedMax = definition.GetFloat("speedMax", _speedMin);
        _eatIntervalTicks = Math.Max(1, definition.GetInt("eatIntervalTicks", 4));
        _eatDamage = definition.GetInt("eatDamage", 4);
        // Zombie::UpdateEating 0x52F4C0 chooses the bite period from mChilledCounter:
        // 4 ticks warm, 8 ticks chilled. The 4 -> 8 ratio is data (walker
        // chilledEatIntervalFactor, 2.0 for every original zombie); 2 is only the
        // compatibility fallback for catalogs authored before the field existed.
        _chilledEatIntervalFactor = definition.GetFloat("chilledEatIntervalFactor", 2f);
        if (!float.IsFinite(_chilledEatIntervalFactor) || _chilledEatIntervalFactor <= 0f)
            _chilledEatIntervalFactor = 2f;
        // Zombie::UpdateAnimSpeed 0x52F050 -> FUN_0052eff0 (0x52EFF0): after selecting the
        // eating mAnimRate (36 fps, or 20 fps for the special types), the helper multiplies
        // the current track's rate by [0x679300]=0.5 while the zombie is chilled. This is
        // the eating animation-rate factor, separate from ChillSpeedFactor (walk ×0.4)
        // and chilledEatIntervalFactor (bite period ×2).
        _chilledEatAnimationRateFactor = definition.GetFloat("chilledEatAnimationRateFactor", 0.5f);
        if (!float.IsFinite(_chilledEatAnimationRateFactor) || _chilledEatAnimationRateFactor <= 0f)
            _chilledEatAnimationRateFactor = 0.5f;
        _walk = actorDefinition.Walk;
        _hasYuckyFaceImage = definition.GetBool("hasYuckyFaceImage", false);
        // r116 3-6: original ZombieInitialize calls PickRandomSpeed once at 0x52279d for every
        // zombie; the second roll belongs to LoadReanim -> StartWalkAnim(0), which the Zamboni
        // and Bobsled team do NOT run at spawn (they PlayZombieReanim their drive/push clip).
        _spawnSpeedRolls = Math.Clamp(definition.GetInt("spawnSpeedRolls", 2), 1, 2);
    }

    public string Type => "walker";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _vault = actor.GetComponent<VaultComponent>();
        // W5 Z_21: BungeeComponent owns the single generic PickRandomSpeed draw and all
        // movement; the walker component stays declared for the shared implemented-zombie data
        // contract but must not perform the ordinary second speed roll / walk-clip Rand(2).
        if (actor.Definition.HasComponent("bungee"))
            return;
        // Zombie::Initialize calls PickRandomSpeed first (0x52279d). On-board zombies then
        // go through LoadReanim -> StartWalkAnim(0) (0x52f2e0), which calls PickRandomSpeed
        // a second time and only afterwards burns Rand(2) to choose anim_walk2/anim_walk.
        // The first roll is overwritten, but it still advances the shared RNG stream. While
        // mZombiePhase is still the default 0 both rolls take the ordinary .23...37 range;
        // a vault actor with EnterPreVaultOnSpawn only enters PRE_VAULT (0xB) below, after
        // this generic part. Off-board previews keep the single generic roll and never
        // enter the branch (LoadReanim takes the idle path for them).
        // R108 exact source Z22 on-board spawn order (Zombie.cpp 240,246-249,1061-64,291-302,
        // 6760/6779/6794-95,1209-1211):
        //   #1 generic PickRandomSpeed(.23..37) [Initialize]
        //   #2 generic PickRandomSpeed(.23..37) + #3 Rand(2) [LoadReanim->StartWalkAnim(0)]
        //   then switch sets PHASE_LADDER_CARRYING -> StartWalkAnim(0): #4 PickRandomSpeed
        //   (.79..81) and anim_ladderwalk WITHOUT Rand(2).
        // LadderComponent.OnSpawn therefore leaves on-board actors non-carrying. Preview keeps
        // the legacy preinstalled carry override and single generic roll.
        var ladderCarryWalk = actor.Definition.Ladder is { } ladderSpec &&
            string.Equals(actor.WalkOverride?.Animation, ladderSpec.CarryWalkAnimation, StringComparison.Ordinal);
        PickRandomSpeed(actor, context.Host, ignoreLadderCarrying: ladderCarryWalk);
        if (!actor.IsPreview && _spawnSpeedRolls >= 2)
            PickRandomSpeed(actor, context.Host);

        // r139: a component may pre-install WalkOverride before the walker's OnSpawn (e.g. a
        // future type branch); use the active gait here rather than ignoring it. Dolphin Rider
        // deliberately defers its branch until AfterSpawn so these generic rolls + Rand(2) stay
        // the original .23..37 range.
        var spawnWalk = actor.WalkOverride ?? _walk;
        actor.GaitDriven = spawnWalk is not null;
        if (spawnWalk is not null)
            actor.WalkAnimation = spawnWalk.Animation;
        // Source StartWalkAnim: PHASE_LADDER_CARRYING selects anim_ladderwalk after
        // PickRandomSpeed and does NOT burn Rand(2). All other zombie spawns keep the roll.
        if (spawnWalk is not null && !actor.IsPreview && !ladderCarryWalk)
        {
            RollWalkAnimation(actor, context.Host, spawnWalk);
        }
        actor.WalkFrameCursor = 0f;
        actor.WalkFrame = 0;
        actor.WalkRateFps = spawnWalk is null ? 0f : ScaleAwareRate(actor, spawnWalk);
        actor.WalkDeltaX = 0f;

        // R108: after LoadReanim's generic StartWalkAnim above, the LADDER Initialize branch
        // sets PHASE_LADDER_CARRYING and calls StartWalkAnim(0) again. This fourth speed draw
        // is .79..81 and selects anim_ladderwalk without Rand(2).
        if (!actor.IsPreview && actor.Definition.Ladder is not null &&
            actor.GetComponent<LadderComponent>() is { } ladderComponent)
        {
            ladderComponent.BeginCarrying(actor);
            StartWalkAnim(actor, context.Host);
        }

        // Local 1.0.0.1051 Zombie::Initialize pole-vaulter branch (source-13-14-evidence/
        // ghidra_s1314_more.txt:740-750): on-board only, phase=0xB, play anim_run, then
        // PickRandomSpeed again. The third roll is now in the walker's PRE_VAULT range and
        // is the value that survives; the generic rolls and the walk-clip Rand(2) are
        // discarded. VaultDefinition data opts in (never an actor id / legacy type), so
        // ordinary walkers and previews keep their previous roll counts and ranges.
        if (!actor.IsPreview && _vault?.Spec is { EnterPreVaultOnSpawn: true } vaultSpec)
        {
            // r44 / R43A-01: local Zombie::Initialize 0x522cb4..0x522d0f. After the generic
            // StartWalkAnim PickRandomSpeed + Rand(2) above, the pole-vaulter branch clears
            // mVariant and overwrites mPosX = SpawnX + Rand(SpawnXRandomRange) (0x522cdb..
            // 0x522cef) BEFORE the kept third PickRandomSpeed. Data (ActorDefinition.SpawnX /
            // SpawnXRandomRange / ForceNoVariant) selects and sizes the branch; no actor id,
            // legacy type index or level id is read. The real wave path is unpinned so the
            // rolled X survives (Z_05: 870..879, dropping the generic roll and flag bonus);
            // scripted pinned spawns still consume the draw but keep their explicit X.
            if (ZombieSpawnRules.HasInitializeBranch(actor.Definition, vaultSpec))
            {
                var branchX = ZombieSpawnRules.RollInitializeBranch(actor, context.Host.Rng);
                if (!actor.SpawnXIsPinned)
                    actor.X = branchX;
            }
            actor.InPreVaultPhase = true;
            PickRandomSpeed(actor, context.Host);
            if (_walk is not null)
            {
                actor.WalkAnimation = _walk.Animation;
                actor.WalkRateFps = ScaleAwareRate(actor, _walk);
                actor.WalkFrame = 0;
                actor.WalkFrameCursor = 0f;
                actor.WalkDeltaX = 0f;
            }
        }
        actor.Phase = ActorPhase.Walking;
    }

    /// <summary>W5 Bungee landing release (Zombie.cpp 1326): StartWalkAnim(0) = one PickRandomSpeed +
    /// the walk-clip Rand(2) selection, clearing HEIGHT_GETTING_BUNGEE_DROPPED's movement block.</summary>
    internal void StartWalkAfterBungeeDrop(ActorInstance actor, IActorHost host)
    {
        actor.WalkBlocked = false;
        actor.ComponentOwnsWalk = false;
        PickRandomSpeed(actor, host);
        var walk = actor.WalkOverride ?? _walk;
        actor.GaitDriven = walk is not null;
        if (walk is not null)
            RollWalkAnimation(actor, host, walk);
        actor.WalkFrameCursor = 0f;
        actor.WalkFrame = 0;
        actor.WalkRateFps = walk is null ? 0f : ScaleAwareRate(actor, walk);
        actor.WalkDeltaX = 0f;
        actor.Phase = ActorPhase.Walking;
        actor.WalkHardCutPending = true;
    }

    /// <summary>Source UpdatePlaying/UpdateActions/UpdateZombiePosition/CheckForPool order:
    /// UpdateZombiePool advances the current height first, the phase action runs, then
    /// CheckForPool tests the post-move square and may start the next transition.</summary>
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead || actor.Immobilized)
            return;
        if (actor.ComponentOwnsWalk)
        {
            // R112: source UpdateZombieWalking does NOT stop for HEIGHT_UP_LADDER. Each
            // climbing tick still applies the _ground gait displacement (on top of Ladder's
            // own slow -0.5) AND advances the walk reanim clock. AdvanceGait does both once;
            // StepClimb already did altitude/-0.5 earlier this tick.
            if (actor.LadderClimbActive && actor.IsAlive)
                AdvanceClimbGait(actor, context.Host);
            return;
        }
        if (actor.BungeeDropImmune)
            return; // HEIGHT_GETTING_BUNGEE_DROPPED: WalkBlocked, no walking/eat/pool transition
        AdvancePoolHeight(actor, context);
        var phaseBefore = actor.Phase;
        var eatingBefore = actor.EatingActive;
        var climbingBefore = actor.LadderClimbActive;
        TickActions(actor, context);
        // R112 same-tick UpdateReanim/UpdateZombieWalking for a climb that BEGAN inside
        // TickActions (Tick entry was not in the ComponentOwnsWalk path):
        //  * Attacking had already eaten (EatingActive true): the source's pre-StopEating
        //    UpdateZombieWalking was skipped while mIsEating; only the new walk clip gets
        //    one UpdateReanim advance this tick (cursor only, no X displacement).
        //  * Attacking pose but not eating yet: source was still walking; give this tick the
        //    normal _ground displacement + clock once (not twice; Attacking did not walk).
        //  * Walking direct entry already ran AdvanceGait earlier in TickActions; no extra.
        if (actor.IsAlive && !actor.Immobilized && !climbingBefore &&
            actor.LadderClimbActive && actor.ComponentOwnsWalk &&
            phaseBefore == ActorPhase.Attacking)
        {
            if (eatingBefore) AdvanceStopEatingReanimFirstTick(actor, context.Host);
            else AdvanceClimbGait(actor, context.Host);
        }
        else if (actor.IsAlive && !actor.Immobilized &&
                 phaseBefore == ActorPhase.Attacking && eatingBefore &&
                 actor.Phase == ActorPhase.Walking && !actor.ComponentOwnsWalk &&
                 !(actor.YuckyFace && actor.YuckyFaceCounter <= 170))
        {
            // R113 MECH-01/VIS-01: ordinary/carrying StopEating -> StartWalkAnim(20) on the
            // tick its target dies/disappears. Source Zombie::Update still runs Animate/
            // UpdateReanim after UpdatePlaying: cursor=perTick and blend20→19 at this tick.
            // Only the clock advances (no X): this tick's UpdateZombieWalking still saw
            // mIsEating==true. Climb transitions are already handled above (no double).
            // R164 GOTY: the yucky StopEating at counter 70 ends with UpdateAnimSpeed=0
            // (mYuckyFace && counter<170), so that tick's UpdateReanim adds 0 and the new
            // walk clip stays at cursor 0 until the counter 170 StartWalkAnim(20).
            AdvanceStopEatingReanimFirstTick(actor, context.Host);
        }
        if (actor.IsAlive && !actor.ComponentOwnsWalk && !actor.Immobilized)
            CheckForPool(actor, context);
    }

    private void TickActions(ActorInstance actor, ActorContext context)
    {
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;
        // r116 3-3 SNORKEL: while its pool phases own movement/eating (SnorkelComponent
        // ComponentOwnsWalk) this generic walker must not poke the walking/eating branches;
        // on land (SnorkelPhase.Walking) the ordinary walker remains in charge.
        if (actor.ComponentOwnsWalk)
            return;
        // r54 Ice-shroom: Zombie::IsImmobilizied() (mIceTrapCounter>0) skips UpdateActions, so a
        // frozen zombie does not move, vault, roll timers or chew. ActorSimulation.Step already
        // decremented IceTrapTicks before components run (thaw tick acts again like the source).
        if (actor.Immobilized)
            return;
        // R164 v1.0.6: UpdateYuckyFace now runs in ActorSimulation.Step after the action phase
        // (source Animate() runs after UpdatePlaying/UpdateActions). While the source
        // UpdateAnimSpeed gate mYuckyFace && counter < 170 holds mAnimRate at 0, the walker's
        // GetTrackVelocity("ground") is 0 too: no X, no gait cursor, no eating/acquire. The
        // counter==170 tick is action-free as well (Animate comes after UpdateActions);
        // walking resumes on tick 171. This gate must sit before the special-type early
        // returns so a forced garlic effect also holds Catapult/Gargantuar/Boss walkers.
        if (actor.IsZombie && actor.YuckyFace && actor.YuckyFaceCounter < 170)
            return;
        // W5 M6: CATAPULT neither chases nor eats prey; CatapultComponent owns its movement
        // and firing state machine (Zombie::CheckIfPreyCaught early-returns for it).
        if (actor.IsCatapultZombie || actor.Definition.HasComponent("gargantuar") || actor.IsBossZombie)
            return; // W5 M8 GargantuarComponent owns walking/smash/throw; no bite/eat
        if (actor.Phase == ActorPhase.Vaulting)
        {
            if (_vault?.Spec is { } vaultSpec)
            {
                // r46 / R45A-02: local UpdateZombiePolevaulter 0x526038..0x5260fd. The anim_jump
                // body reanim was advanced by the end of the previous 100 Hz tick; this tick
                // tests its [mLastFrameTime, mAnimTime) interval for the data-declared timed cues
                // (Z_05: 0.2 -> grassstep, 0.4 -> polevault) before movement/landing. Both cues
                // reach the host synchronously, so their wrapper pitch + accepted variant draws
                // precede the loop-end StartWalkAnim rolls in the shared board RNG stream.
                AdvanceJumpReanim(actor, vaultSpec);
                // r116 3-9: Zombie::UpdateZombiePolevaulter (PvZ-Portable 1755-1768). While the
                // anim_jump normalized cursor is in (0.6, 0.7], re-find the vault target: a
                // TallNut ends the jump with FOLEY_BONK + PARTICLE_TALL_NUT_BLOCK at
                // plant+(60,-20) renderOrder+1; mPosX=plant.mX, mPosY-=30 (falling). The common
                // aJumpEnds tail restores the ordinary attack rect and StartWalkAnim(0).
                if (actor.VaultAnimTime > 0.5f && !actor.Vaulted &&
                    context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Vault, out var tallTarget) &&
                    TallNutComponent.From(tallTarget.Definition) is { } tall &&
                    actor.VaultAnimTime > tall.VaultBlockStartTime && actor.VaultAnimTime <= tall.VaultBlockEndTime)
                {
                    EmitTallNutBonk(actor, tallTarget, tall, context);
                    CompleteVault(actor, vaultSpec, context.Host);
                    actor.X = tallTarget.X;
                    // PvZ-Portable Zombie.cpp:1764-1766: pole-vaulter TallNut bonk sets
                    // HEIGHT_FALLING and mPosY -= 30 directly. It does NOT raise mAltitude;
                    // the draw offset is the logical mPosY itself. The next awake tick clears
                    // Falling (one source HEIGHT_FALLING tick), then UpdateZombiePosition
                    // restores mPosY at 1 px/tick while the walker can already act again.
                    actor.Y -= tall.VaultBlockFallHeight;
                    actor.Altitude = 0f;
                    actor.VaultBonkFalling = true;
                    actor.Falling = true;
                    return;
                }
                EmitJumpTimedCues(actor, vaultSpec, context);
                // Zombie::UpdateZombieWalking uses aSpeed=mVelX and mPosX -= aSpeed during IN_VAULT.
                actor.X -= actor.VaultSpeed;
                // Zombie.cpp:1796: during IN_VAULT the original re-samples GetPosYBasedOnRow
                // directly (not the 1 px/tick normal-height UpdateZombiePosition stepper).
                // v1.2.2: 1051 Zombie.cpp 1736 is this(Polevaulter)->GetPosYBasedOnRow(mRow),
                // which carries the type offset (RowYOffset; 0 for Z_05 today) like every other
                // row-Y resample. Never drop it here.
                actor.Y = context.Host.GetZombieRowY(actor.X, actor.Row) + actor.RowYOffset;
                actor.VaultElapsedTicks++;
                actor.VaultTicks = Math.Max(0, actor.VaultDurationTicks - actor.VaultElapsedTicks);
                if (actor.VaultElapsedTicks >= actor.VaultDurationTicks)
                    CompleteVault(actor, vaultSpec, context.Host);
            }
            else
            {
                // Legacy component-params fallback when no typed VaultDefinition is present.
                actor.X += actor.VaultSpeed;
                actor.Y = context.Host.GetZombieRowY(actor.X, actor.Row) + actor.RowYOffset;
                actor.VaultTicks--;
                if (actor.VaultTicks <= 0)
                {
                    actor.Phase = ActorPhase.Walking;
                    actor.Vaulted = true;
                }
            }

            return;
        }

        if (actor.Phase == ActorPhase.Attacking)
        {
            actor.WalkDeltaX = 0f;
            // r116 3-4: Zombie::CheckIfPreyCaught returns immediately while IsTangleKelpTarget()
            // (Zombie.cpp:6860): no bite, rival or charm interaction and no plant-target query.
            // The eating pose and animation keep advancing until DragUnder's StopEating.
            if (actor.IsTangleKelpTarget)
            {
                var heldPeriod = EatIntervalTicks(actor);
                actor.AttackCooldown = actor.AgeTicks > 0 ? heldPeriod - actor.AgeTicks % heldPeriod : heldPeriod;
                AdvanceEatReanim(actor, context);
                return;
            }
            // R112/R114 source CheckIfPreyCaught 6862 !mHasHead returns BEFORE the eat beat
            // gate, rival query and plant/ladder/StopEating.
            if (actor.HeadDropped)
            {
                if (actor.EatingActive)
                {
                    // Truly mIsEating: keep the existing eat-pose early return; only bleed.
                    AdvanceEatReanim(actor, context);
                    return;
                }
                // R114 MECH-01: head dropped in the pre-beat FAKE Attacking window. Source
                // never entered eating (mIsEating=false) and would have kept walking all
                // along; do not freeze in Attacking. Restore Walking this tick, continue
                // the preserved _ground gait (clock+X), hard-cut the fake anim_eat pose back
                // to original walk and clear only that fake pose blend (one-shot flag).
                actor.WalkHardCutPending = true;
                actor.ClearWalkBlendPending = true;
                actor.EatingActive = false;
                actor.EatRestartPending = false; // R121: interrupted before current meal -> pending restart invalid
                actor.EatAnimTime = 0f;
                actor.EatAnimLastTime = -1f;
                actor.Phase = ActorPhase.Walking;
                var resumeHeadlessWalk = ActiveWalk(actor);
                if (resumeHeadlessWalk is not null)
                {
                    var headlessRate = ScaleAwareRate(actor, resumeHeadlessWalk) *
                                       (NightZombieRules.IsMovingAtChilledSpeed(context.Host, actor) ? 0.5f : 1f);
                    actor.WalkRateFps = headlessRate;
                    actor.GaitDriven = true;
                    AdvanceGait(actor, resumeHeadlessWalk, headlessRate);
                }
                return;
            }
            // r54: Zombie::UpdateEating calls FindZombieTarget first for both normal and
            // mind-controlled zombies (opposite mind-controlled state, same row, attack rect
            // overlap >=20 or >=0 while the target is eating). Charmed zombies eat other zombies.
            if (context.Host.TryGetZombieFoodTarget(actor, out var rival))
            {
                // Source EatZombie -> StartEating only on the global eat beat (R111 OBS cleanup).
                if (actor.AgeTicks > 0 && actor.AgeTicks % EatIntervalTicks(actor) == 0)
                    actor.EatingActive = true;
                ChewZombieTarget(actor, rival, context);
                return;
            }
            // A mind-controlled zombie never eats plants (UpdateEating: if (!mMindControlled) FindPlantTarget).
            if (actor.MindControlled || !context.Host.TryGetPlantTarget(actor, out var food))
            {
                // v1.1.0 I,Zombie: CheckIfPreyCaught 6797-6814 runs IZombieEatBrain after the
                // plant query; as long as IZombieGetBrainTarget returns a live brain the
                // walker stays in the eat pose and StartEating's clip advances. Every global
                // eat beat calls IZombieEatBrain (counter--, 1 damage). Without a target the
                // regular StopEating path below rerolls speed + Rand(2) exactly like source.
                if (!actor.MindControlled && context.Host.IZombieBrainInReach(actor))
                {
                    var brainPeriod = EatIntervalTicks(actor);
                    if (actor.AgeTicks > 0 && actor.AgeTicks % brainPeriod == 0)
                    {
                        if (!actor.EatingActive)
                        {
                            // Only the first StartEating restarts anim_eat at mAnimTime=0/mLastFrameTime=-1
                            // (1051 StartEating 6722-6752); later beats keep the eat clip cursor running
                            // so the .14/.68 timed events keep firing.
                            actor.EatAnimTime = 0f;
                            actor.EatAnimLastTime = -1f;
                        }
                        actor.EatingActive = true;
                        actor.EatRestartPending = false;
                        actor.ClearWalkBlendPending = false;
                        actor.WalkDeltaX = 0f;
                        actor.AttackCooldown = brainPeriod;
                        context.Host.IZombieBrainBite(actor);
                    }
                    // v1.1.10: 1051 Zombie::Animate 4897-4900 evaluates the eat-reanim .14/.68 timed
                    // events (AnimateChewSound + AnimateChewEffect) while eating a brain too; port
                    // brain branches previously advanced the reanim without emitting them.
                    CheckEatTimedEvents(actor, context);
                    AdvanceEatReanim(actor, context);
                    return;
                }
                // Zombie::StopEating -> StartWalkAnim(20): PickRandomSpeed() again and
                // Rand(2)==0 → anim_walk2 / else anim_walk. The walk clip and speed are
                // re-rolled every time a zombie resumes walking after a meal, so one
                // zombie visibly alternates between the two source gaits.
                var resumeWalk = ActiveWalk(actor);
                var wasEating = actor.EatingActive;
                // R110 Zombie::StopEating 6800-6813 first checks true mIsEating. An
                // Attacking pose entered on a walk frame event but not yet an eat beat has
                // EatingActive=false and must not reroll speed/Rand(2) when its target vanishes.
                if (wasEating && resumeWalk is not null)
                {
                    if (actor.IsZombie && actor.LadderCarrying)
                    {
                        // R109 StopEating -> StartWalkAnim(20) on PHASE_LADDER_CARRYING:
                        // carrying PickRandomSpeed only; do NOT roll Rand(2). Blend=20 from
                        // the eating pose; carrying spawn/fallback/DetachShield keep blend0.
                        StartWalkAnim(actor, context.Host, blendTicks: 20);
                    }
                    else
                    {
                        PickRandomSpeed(actor, context.Host);
                        RollWalkAnimation(actor, context.Host, resumeWalk);
                        actor.WalkRateFps = ScaleAwareRate(actor, resumeWalk);
                        actor.WalkHardCutPending = false; // StopEating StartWalkAnim(20) normal blend
                    }
                }
                actor.EatingActive = false;
                actor.EatRestartPending = false; // R121: StopEating/target-gone clears stale pending restart (new meal must StartBlend20 at A0)
                actor.Phase = ActorPhase.Walking;
                if (wasEating)
                {
                    actor.WalkFrame = 0;
                    actor.WalkFrameCursor = 0f;
                }
                else
                {
                    // R112 pre-beat pose only: source never entered anim_eat and the original
                    // walking gait simply continues. Preserve its frame/cursor and hard-cut
                    // the pose back to walk (no spurious StartWalkAnim(20) blend).
                    actor.WalkHardCutPending = true;
                    actor.ClearWalkBlendPending = true;
                    actor.WalkDeltaX = 0f;
                }
                actor.EatAnimTime = 0f;
                actor.EatAnimLastTime = -1f;
                return;
            }

            // R109/R110 source EatPlant 7044-7055 is reached only on an eat beat
            // (mZombieAge % aTicksBetweenEats == 0). A live ladder stops only a zombie whose
            // true mIsEating is true (already ate >=1 beat); a first-entry walker has
            // EatingActive=false so StopEating returns immediately with 0 RNG draws.
            var eatPeriod = EatIntervalTicks(actor);
            var eatAge = actor.AgeTicks;
            var onEatBeat = eatAge > 0 && eatAge % eatPeriod == 0;
            if (onEatBeat && LadderClimbRules.TryStopForLadder(actor, food, context.Host))
                return;
            // R164 v1.0.6: garlic is a normal chew target (EatPlant 7033-7132 damage 4 per
            // global eat beat) until AnimateChewSound's reanim timed event raises mYuckyFace.
            // The old W5 M6 early garlic branch bypassed both the HP damage and the original
            // trigger timing; removed. See EmitChewFeedback for the garlic yuck trigger.
            // EatPlant reached StartEating (after the ladder branch): mIsEating=true.
            if (onEatBeat)
            {
                if (!actor.EatingActive)
                {
                    // GOTY Zombie::StartEating 6722-6752 → PlayZombieReanim("anim_eat", LOOP,
                    // 20, 0): PlayReanim restarts mAnimTime=0 / mLastFrameTime=-1 at the global
                    // eat beat. The pre-beat Attacking pose approximation had advanced the
                    // cursor from its earlier walk-frame entry; reset so the .14/.68 Animate
                    // timed events land on the source ticks (first chew event 15t after
                    // StartEating, as in the source UpdateReanim→Animate interval check).
                    actor.EatAnimTime = 0f;
                    actor.EatAnimLastTime = -1f;
                }
                actor.EatingActive = true;
                actor.ClearWalkBlendPending = false;
                actor.EatRestartPending = false; // R121: a new genuine eating beat must not carry an interrupted-meal restart flag
                // StartEating switches to the eat clip from its frame0. Until this beat the
                // pre-eating Attacking pose keeps the original walk frame/cursor untouched
                // (R112 pre-beat ladder interruption restores original anim_walk untouched).
                actor.WalkFrame = 0;
                actor.WalkFrameCursor = 0f;
                actor.WalkDeltaX = 0f;
            }

            // Zombie::EatPlant calls StartEating before the Potato Mine state guard, so
            // the walker stays in the eat pose but deals no damage and runs no chew beat
            // while its food is not chewable (mine rising/armed). The mine's own tick
            // sees this Attacking phase and applies FindTargetZombie's +30 eating range.
            if (!food.CanBeEaten)
            {
                AdvanceEatReanim(actor, context);
                return;
            }

            // B10 / Zombie::UpdateEating 0x52F4C0: the period is 4 ticks warm and 8
            // ticks while chilled (mChilledCounter > 0), but this is NOT a countdown
            // reset by each bite. The original only eats when the zombie's global
            // mZombieAge is a multiple of the active period. ActorSimulation.Step has
            // already incremented AgeTicks and decremented ChilledTicks for this tick,
            // in the same order as Zombie::Update -> UpdatePlaying. A chill/thaw flip
            // therefore selects the next globally aligned age without rescaling any
            // pending wait. AttackCooldown only mirrors the remaining wait for probes.
            // r54 Hypno-shroom: awake charm plants take no bite damage (Plant::Update/GOTY
            // Zombie::EatPlant 7057-7072 early-returns for HYPNOSHROOM). The plant dies and the
            // zombie is charmed at the chew timed event below instead.
            var charmFood = !food.Sleeping && food.Definition?.FindComponent("charmOnBite") is not null;
            // r60: original Zombie::EatPlant 7057-7072 also early-returns for awake Cherry,
            // Jalapeno, Doom, Ice, Hypno and the other active-protected plants. The plant
            // stays selectable in CanBeEaten/FindPlantTarget and still reaches CheckEatTimedEvents
            // below (chomp, chew flash, Hypno charm); only the bite HP damage/report is skipped.
            var awakeChewImmune = food.Definition?.AwakeChewImmune == true && !food.Sleeping;
            if (onEatBeat && !charmFood && !awakeChewImmune)
            {
                // Zombie::EatPlant (DAMAGE_PER_EAT=4 on a 4-tick chew cadence): Eaten marks
                // the plant-side feedback (mRecentlyEatenCountdown=50; gulp on death).
                context.Host.DamageRequest(actor, food, _eatDamage, DamageKind.Eaten);
                context.Report(ActorEventType.Damaged, food.Handle, _eatDamage, 0, 0, food.X, food.Y);
            }
            actor.AttackCooldown = eatAge > 0 ? eatPeriod - eatAge % eatPeriod : eatPeriod;
            // Source order inside Zombie::Update: UpdatePlaying/UpdateEating -> Animate
            // (0x52BCA0, checks the already-completed reanim interval) -> UpdateReanim
            // (0x52C310 -> 0x471BC0, advances normalized mAnimTime by rate*0.01/N).
            CheckEatTimedEvents(actor, context);
            // R164 v1.0.6: the garlic yuck face is raised inside CheckEatTimedEvents
            // (AnimateChewSound → UpdateAnimSpeed(0)); the tick-end UpdateReanim adds rate 0,
            // so the eat cursor stays on the pose that fired the .14/.68 event.
            if (!(actor.YuckyFace && actor.YuckyFaceCounter < 170))
                AdvanceEatReanim(actor, context);
            return;
        }

        // Zombie::IsMovingAtChilledSpeed (Zombie.cpp 6595-6631): the Dancer troupe shares
        // chill through the leader's mFollowerZombieID slots (a butter-detached backup has
        // mRelatedZombieID=0 and no longer shares it). Every other actor falls back to its
        // own ChilledTicks>0.
        var chilled = NightZombieRules.IsMovingAtChilledSpeed(context.Host, actor);
        // Phase components (newspaper gasp, dancer finger-snap/hold/arm-raise, backup rising)
        // run before the walker and hold it in place without disabling the component itself.
        if (actor.WalkBlocked)
        {
            actor.WalkDeltaX = 0f;
            // r119: Y is owned by ActorSimulation.StepZombieRowPosition (UpdateZombiePosition).
            // r90: a summoned Z_10 backup dancer also carries GraveRising while
            // BackupDancerComponent.StateRising so the presentation can clip it, but original
            // SummonBackupDancer sets SetAnimRate(0): its anim_walk stays frozen and must NOT run
            // the generic grave-riser gait advance below.
            if (actor.GraveRising && actor.Definition.BackupDancer is null)
            {
                // Zombie::Update decrements mPhaseCounter and calls UpdateZombieRiseFromGrave,
                // whose early return skips UpdateActions/UpdateWalking, but the same Update
                // still calls UpdateReanim at tick end. The walk clip is therefore advanced
                // at the existing _ground rate while the actor stays at grave X-25.
                var risingWalk = ActiveWalk(actor);
                if (risingWalk is not null)
                {
                    var risingRate = ScaleAwareRate(actor, risingWalk) * (chilled ? 0.5f : 1f);
                    actor.WalkRateFps = risingRate;
                    var graveX = actor.X;
                    AdvanceGait(actor, risingWalk, risingRate);
                    actor.X = graveX;
                    actor.WalkDeltaX = 0f;
                }
            }
            // Dancer/Backup troupe pause (ZombieNotWalking DANCER/BACKUP branch): source
            // UpdateZombieWalking returns early (no X), but UpdateAnimSpeed still calls
            // ApplyAnimRate(mOriginalAnimRate) -> the anim_walk clip keeps looping in place.
            // Advance only the gait frame clock, never X (WalkDeltaX stays 0).
            if (actor.DancerGroupPaused && !actor.GraveRising)
            {
                var pausedWalk = ActiveWalk(actor);
                if (pausedWalk is not null)
                {
                    var pausedRate = actor.DancerOriginalAnimRateFps * (chilled ? 0.5f : 1f);
                    actor.WalkRateFps = pausedRate;
                    AdvanceGaitClockOnly(actor, pausedWalk, pausedRate);
                }
            }
            return;
        }
        var factor = chilled ? actor.ChillSpeedFactor : 1f;
        var frameBefore = actor.WalkFrame;
        var walk = ActiveWalk(actor);
        if (walk is not null)
        {
            // Source UpdateAnimSpeed: mVelX * (frameCount/distance) * 47 / scale;
            // ApplyAnimRate halves the rate when chilled. UpdateWalking samples the same
            // _ground frame pair the body reanim is on, so world X and the rendered
            // (count-1-interval) loop stay together without an extra held last frame.
            var rate = ScaleAwareRate(actor, walk) * (chilled ? 0.5f : 1f);
            actor.WalkRateFps = rate;
            // v1.0.16 dust_foot: 1051 UpdateZombieWalking 4041-4061 performs this timed-event
            // test after its movement but BEFORE this tick's UpdateReanim. The cursor at tick
            // entry is already the previous tick's mAnimTime, so the completed interval is
            // [stored last, entry current]. Report after AdvanceGait (post-move mX/mY).
            var localAtEntry = actor.WalkLocalFrame;
            var dustIntervalValid = context.Tick == actor.WalkDustAdvanceTick + 1 &&
                actor.WalkDustIntervalLast >= 0f &&
                actor.WalkDustIntervalCurrent == localAtEntry && rate > 0f;
            var dustIntervalLast = actor.WalkDustIntervalLast;
            AdvanceGait(actor, walk, rate);
            if (dustIntervalValid)
                DustFootRules.EmitWalkTimedEvents(actor, context, walk, dustIntervalLast, localAtEntry);
            actor.WalkDustIntervalLast = localAtEntry;
            actor.WalkDustIntervalCurrent = actor.WalkLocalFrame;
            actor.WalkDustAdvanceTick = context.Tick;
        }
        else
        {
            var direction = NightZombieRules.GaitIsBackwards(actor) ? -1f : 1f;
            actor.X -= actor.Speed * factor * direction;
            actor.WalkDeltaX = -actor.Speed * factor * direction;
        }

        // r119: mPosY is updated centrally after all phase movement (UpdateZombiePosition,
        // max 1 px/tick toward Zombie::GetPosYBasedOnRow at the post-move X), never snapped here.

        // r54: stop for an opposite-state zombie in reach first; a mind-controlled walker
        // never acquires plants (it walks right, back towards the zombie spawn).
        // r116 3-8 Zombie::CheckIfPreyCaught 6848-6852: every dolphin phase except
        // WALKING_IN_POOL returns before target acquisition. ChewBlocked carries that state.
        // r116 3-9: Zombie::CheckIfPreyCaught 6861 returns early for HEIGHT_FALLING; a TallNut-
        // bonked zombie (actor.Falling, Altitude 30 -> 0) cannot acquire either rival or plant
        // targets until UpdateZombieFalling sets altitude 0 / normal height. Movement continues.
        // r122 Zombie::CheckIfPreyCaught 6860 returns for IsTangleKelpTarget() before BOTH
        // FindZombieTarget and FindPlantTarget; the rival query must be gated the same way.
        // R113 DATA-01: CheckIfPreyCaught !mHasHead returns before the eat-beat gate and
        // BOTH target queries. A headless walker must keep its _ground gait and never enter
        // Attacking; gate rival acquisition too (not only the Attacking-branch early return).
        var hasRivalTarget = !actor.HeadDropped && !actor.Falling && !actor.ChewBlocked && !actor.IsTangleKelpTarget &&
                             context.Host.TryGetZombieFoodTarget(actor, out _);
        // r153 P_31 PUMPKIN: UpdateZombiePolevaulter runs BEFORE CheckIfPreyCaught and uses
        // FindPlantTarget(ATTACKTYPE_VAULT). The VAULT query keeps only the normal-position
        // plant (Zombie.cpp 6417-6424): the Tall-nut inside a pumpkin is still the vault
        // target (bonk at jump mAnimTime .6...7); a pumpkin-only cell has no VAULT target
        // and falls through to the CHEW query below (top = pumpkin) and eats the shell.
        // R164 GOTY Zombie::EatPlant 7041-7042: mYuckyFace early-returns before StartEating, so
        // no plant is acquired while the yuck face runs (counter 171..270 included). The
        // walker stays Walking; this is not an Attacking beat and does not advance eat reanim.
        var canAcquirePlant = !actor.HeadDropped && !actor.Falling && !actor.ChewBlocked && !hasRivalTarget &&
                              !actor.MindControlled && !actor.IsTangleKelpTarget && !actor.YuckyFace;
        if (canAcquirePlant && _vault is { } vault && !actor.Vaulted && !actor.HeadDropped &&
            context.Host.TryGetPlantTarget(actor, ZombiePlantAttackType.Vault, out var vaultPlant))
        {
            // W5 M3 UpdateZombiePolevaulter 1712-1727: a ladder in the vault target's cell
            // replaces the vault. Only a plant still ahead (cell pixelX+40 > mPosX) at normal
            // height and not yet used column starts climbing; either way return without jumping.
            if (context.Host.HasLadderAt(PlantStackRules.CellColumn(vaultPlant.X), vaultPlant.Row))
            {
                var ladderCol = PlantStackRules.CellColumn(vaultPlant.X);
                var ladderPlantX = BoardGeometry.GridToPixelX(ladderCol) + 40f;
                if (ladderPlantX > actor.X && !actor.Falling && actor.Altitude <= 0.001f &&
                    actor.LadderUseCol != ladderCol)
                    LadderClimbRules.BeginClimb(actor, ladderCol);
                return;
            }
            // Original UpdateZombiePolevaulter requires mHasHead && HEIGHT_ZOMBIE_NORMAL.
            // r60: local EN UpdateZombiePolevaulter 0x525dc0 is reached from UpdateActions
            // every 100 Hz tick (not only on a walk frame event): 0x525dd1 phase==0xb,
            // 0x525df5 FindPlantTarget(ATTACKTYPE_VAULT) -> 0x52e780 -> GetZombieAttackRect
            // 0x532140 with the PRE_VAULT rect (-29,0,70,115) at 0x522d30..0x522d4c.
            if (vault.Spec is { } vaultSpec)
            {
                // Zombie::UpdateZombiePolevaulter 0x52E...: enter IN_VAULT, anim_jump at 24fps
                // PLAY_ONCE_AND_HOLD blend20, jumpDistance = mX - plant.mX - 80, mVelX =
                // jumpDistance / (frameCount/24*100), mHasObject=false on this trigger tick.
                actor.Phase = ActorPhase.Vaulting;
                actor.VaultDurationTicks = vaultSpec.JumpDurationTicks;
                actor.VaultElapsedTicks = 0;
                // r46 / R45A-02: PlayZombieReanim(anim_jump, PLAY_ONCE_AND_HOLD, 20, 24fps)
                // resets mAnimTime=0 / mLastFrameTime=-1; end-of-tick UpdateReanim supplies
                // the first step before the next Vaulting tick checks timed cues.
                actor.VaultAnimTime = 0f;
                actor.VaultAnimLastTime = -1f;
                actor.VaultTicks = vaultSpec.JumpDurationTicks;
                // Zombie.cpp 1675-1679: aJumpDistance = mX - aPlant->mX - 80; in Wall-nut Bowling
                // the original overrides it to 0 → the pole-vaulter does an in-place IN_VAULT jump
                // over the rolling nut (VaultSpeed 0), landing at the same X as POST_VAULT.
                var jumpDistance = context.Host.IsWallnutBowlingLevel
                    ? 0f
                    : MathF.Truncate(actor.X) - vaultPlant.X - vaultSpec.JumpDistanceOffsetX;
                var duration = vaultSpec.JumpFrameCount * 100f / MathF.Max(1f, vaultSpec.JumpRateFps);
                actor.VaultSpeed = jumpDistance / MathF.Max(0.001f, duration);
                actor.VaultPoleDropped = true;
                return;
            }
            actor.Phase = ActorPhase.Vaulting;
            actor.VaultTicks = vault.DurationTicks;
            var targetX = vaultPlant.X - vault.LandOffsetX;
            actor.VaultSpeed = (targetX - actor.X) / vault.DurationTicks;
            return;
        }

        ActorTarget plant = default;
        var hasPlantTarget = canAcquirePlant && context.Host.TryGetPlantTarget(actor, out plant);
        if (!hasRivalTarget && !hasPlantTarget)
        {
            // v1.1.0 CheckIfPreyCaught 6797-6814: after the zombie/plant queries, I,Zombie
            // calls IZombieEatBrain(this); a live brain target keeps the walker in its meal
            // and StartEating runs on the global eat beat (mZombieAge % period == 0,
            // period 4 warm / 8 chilled). Before the first beat the walker keeps Walking.
            if (!actor.MindControlled && context.Host.IZombieBrainInReach(actor))
            {
                var brainPeriod = EatIntervalTicks(actor);
                if (actor.AgeTicks > 0 && actor.AgeTicks % brainPeriod == 0)
                {
                    actor.Phase = ActorPhase.Attacking;
                    if (!actor.EatingActive)
                    {
                        actor.EatAnimTime = 0f;
                        actor.EatAnimLastTime = -1f;
                        actor.WalkFrame = 0;
                        actor.WalkFrameCursor = 0f;
                    }
                    actor.EatingActive = true;
                    actor.ClearWalkBlendPending = false;
                    actor.EatRestartPending = false;
                    actor.WalkDeltaX = 0f;
                    actor.AttackCooldown = brainPeriod;
                    context.Host.IZombieBrainBite(actor);
                    CheckEatTimedEvents(actor, context);
                    AdvanceEatReanim(actor, context);
                }
                else if (!actor.EatingActive)
                {
                    // 1051 CheckIfPreyCaught 6789-6792 only acts on the global eat beat;
                    // non-beat ticks do not drop an already-started meal back to Walking.
                    actor.Phase = ActorPhase.Walking;
                }
                return;
            }
            actor.Phase = ActorPhase.Walking;
            return;
        }

        // R164 Zombie::EatPlant 7034-7040: while moonwalking in (PHASE_DANCER_DANCING_IN) a
        // Dancer never starts eating a plant. The first plant contact on the global eat beat
        // sets mPhaseCounter=1 and returns; the next tick's top-level decrement reaches 0 →
        // SNAPPING_FINGERS (early summon). No plant damage, no Attacking pose, no StopEating,
        // and no snack for a Hypno-shroom either (EatPlant returns before StartEating).
        // A mind-controlled rival zombie still wins: CheckIfPreyCaught calls EatZombie first.
        if (hasPlantTarget && !hasRivalTarget && actor.Definition.Dancer is not null &&
            actor.HasComponent("dancer") && actor.State == DancerComponent.StateDancingIn)
        {
            if (actor.AgeTicks > 0 && actor.AgeTicks % EatIntervalTicks(actor) == 0)
                actor.StateTimer = 1;
            return;
        }

        // R110/R111 CheckIfPreyCaught 6866-6891/EatPlant 7044-7057: the ladder branch runs
        // BEFORE StartEating, but only on the GLOBAL eat beat (mZombieAge>0 &&
        // age % aTicksBetweenEats == 0; chilled uses the same EatIntervalTicks 8). A walker
        // first entering a cell that already has a ladder must stay Walking on non-beat
        // ticks (no frame-event Attacking pose, no early climb). On the beat EatingActive is
        // false => StopEating returns immediately (0 RNG/speed/anim change) and BeginClimb
        // sets HEIGHT_UP_LADDER; the next tick is the first altitude +0.8 step.
        if (!hasRivalTarget && hasPlantTarget && actor.Definition.Digger is null &&
            !actor.HeadDropped &&
            context.Host.HasLadderAt(PlantStackRules.CellColumn(plant.X), plant.Row))
        {
            var ladderBeat = actor.AgeTicks > 0 && actor.AgeTicks % EatIntervalTicks(actor) == 0;
            if (!ladderBeat) return; // keep Walking, wait for the global eat beat
            LadderClimbRules.TryStopForLadder(actor, plant, context.Host);
            return;
        }

        // Attack/idle animation switches on the next _ground frame event, not on an
        // arbitrary tick: the walker keeps the current step until the cursor advances.
        var frameEvent = walk is null || actor.WalkFrame != frameBefore;

        if (!frameEvent)
            return;

        // Attack animation starts at its own frame 0; the walker no longer moves while eating.
        actor.Phase = ActorPhase.Attacking;
        var entryEatPeriod = EatIntervalTicks(actor);
        var entryEatPhase = actor.AgeTicks % entryEatPeriod;
        actor.AttackCooldown = entryEatPhase == 0 ? entryEatPeriod : entryEatPeriod - entryEatPhase;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
        // R112: do NOT reset WalkFrame/WalkFrameCursor here. Before the first eat beat this
        // is only the Attacking pose approximation; a ladder arriving in that window must
        // resume the original walking continuity. The actual StartEating path resets them.
        // StartEating (s) -> Animate (mLastFrameTime=-1, nothing fires) -> UpdateReanim:
        // the entry tick advances the eat clip once to .009 and stores mLastFrameTime=0.
        AdvanceEatReanim(actor, context);
        // W4 P_28 Blover: Zombie::EatPlant 7065-7089 calls thePlant->DoSpecial() and returns
        // before any bite damage (triggered=true). Run the target's data-declared on-eat hook
        // when the walker enters the eating pose; repeat attempts hit the same DoSpecial gate.
        if (context.Host.FindActor(plant.Handle) is { } eatTarget)
        {
            var targetComponents = eatTarget.Components;
            for (var ci = 0; ci < targetComponents.Count; ci++)
                if (targetComponents[ci] is IOnEatAttemptActorComponent onEat)
                    onEat.OnEatAttempt(eatTarget, actor, context);
        }
    }

    /// <summary>
    /// Local 1.0.0.1051 Zombie::UpdateAnimSpeed 0x52F050: eating non-special zombies use
    /// mAnimRate 36.0f (0x679558); UpdateReanim->Reanimation::Update adds animRate*0.01/N
    /// to normalized mAnimTime per 100Hz tick. At tick s+1 Animate 0x52BCA0 checks the
    /// interval [last=0, current=.009) completed by tick s; s+16 checks [.135,.144) and
    /// is the first default timed event (.14). Final UpdateReanim then moves to .153.
    /// r52: while chilled, 0x52EFF0 multiplies that mAnimRate by 0.5 (36→18, 20→10), so
    /// the normalized cursor and these timed events both progress at half speed.
    /// </summary>
    /// <summary>R163: Zombie::CheckIfPreyCaught 6824-6901 for a TUNNELING Digger. Original
    /// UpdatePlaying calls UpdateZombiePosition (Digger movement, 4116-4130) and then
    /// CheckIfPreyCaught for every phase except the 6834-6864 early-return list; TUNNELING is
    /// NOT in that list. FindZombieTarget returns nullptr (6452); FindPlantTarget(CHEW)
    /// goes through CanTargetPlant 6361-6364 which accepts ONLY a STATE_NOTREADY Potato Mine.
    /// EatPlant's StartEating returns early for TUNNELING (6729-6731) so there is no anim
    /// change; the 4-point bite is on the global eat beat (mZombieAge % period == 0, period 8
    /// while chilled) and only the mine's health drops. Once no target remains, StopEating only
    /// clears mIsEating for TUNNELING (6808-6809) — no speed/clip reroll. Called by
    /// DiggerComponent after its MoveTunnel so the order matches the source tick.</summary>
    public void TunnelDiggerPreyTick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.HeadDropped) return;
        var period = EatIntervalTicks(actor);
        if (actor.AgeTicks == 0 || actor.AgeTicks % period != 0) return;
        ActorTarget food = default;
        if (!actor.MindControlled && context.Host.TryGetPlantTarget(actor, out food))
        {
            actor.EatingActive = true;
            actor.ClearWalkBlendPending = false;
            actor.EatRestartPending = false;
            context.Host.DamageRequest(actor, food, _eatDamage, DamageKind.Eaten);
            context.Report(ActorEventType.Damaged, food.Handle, _eatDamage, 0, 0, food.X, food.Y);
            actor.AttackCooldown = period - actor.AgeTicks % period;
            return;
        }
        if (actor.EatingActive)
        {
            actor.EatingActive = false;
            actor.EatRestartPending = false;
            actor.AttackCooldown = 0;
        }
    }

    private static void CheckEatTimedEvents(ActorInstance actor, ActorContext context)
    {
        if (actor.Definition.Reanim is not { EatFrameCount: > 0 } visual)
            return;
        var frames = visual.EatFrameCount;
        if (frames <= 0 || actor.Definition.EatAnimationRateFps <= 0f)
            return;
        var last = actor.EatAnimLastTime;
        var current = actor.EatAnimTime;
        if (last < 0f)
            return; // first Animate after StartEating: mLastFrameTime = -1
        // Normal timed events are 0x67A10C/0x679644 (.14/.68). The vault primitive uses
        // the pole-vaulter clip's 0x67A108/0x679664 = (.38/.80); data selects it by component
        // instead of the legacy zombie type index.
        var fired = false;
        IReadOnlyList<float> events = actor.Definition.HasComponent("bobsled") ? BobsledEatTimedEvents
            : actor.Definition.HasComponent("vault") ? PoleVaultEatTimedEvents
            : actor.Definition.HasComponent("imp") ? ImpEatTimedEvents
            : actor.Definition.Ladder is { EatTimedEvents.Count: > 0 } ladder ? ladder.EatTimedEvents
            : actor.Definition.Newspaper is { EatTimedEvents.Count: > 0 } newspaper ? newspaper.EatTimedEvents
            : actor.Definition.JackInTheBox is { EatTimedEvents.Count: > 0 } jack ? jack.EatTimedEvents
            : DefaultEatTimedEvents;
        if (current >= last)
        {
            // Normal interval [last, current), inclusive-left/exclusive-right.
            foreach (var threshold in events)
                if (threshold >= last && threshold < current)
                    fired = true;
        }
        else
        {
            // Loop wrap: [last,1) union [0,current).
            foreach (var threshold in events)
                if (threshold >= last || threshold < current)
                    fired = true;
        }
        if (!fired)
            return;
        EmitChewFeedback(actor, context);
    }

    /// <summary>AnimateChewSound + AnimateChewEffect at an eat-reanim timed event. Shared by
    /// the ordinary Walker and Snorkel pool eating (Zombie.cpp CheckIfPreyCaught is the same
    /// EatPlant path; Snorkel UpToEat is excluded by the caller because AnimateChewSound 4832
    /// returns there). Awake Hypno charm, target ChewFeedback cue and flash/particle are data driven.</summary>
    public static void EmitChewFeedback(ActorInstance actor, ActorContext context)
    {
        // r54 Hypno-shroom: Zombie::AnimateChewSound 4838-4849 — a chewing zombie whose
        // FindPlantTarget is an awake charm plant triggers floop + plant Die + StartMindControlled
        // instead of the normal chew cue/effect. Awake-only: sleeping Hypno is eaten normally.
        var charmProbe = context.Host.TryGetPlantTarget(actor, out var charmFood) ? charmFood : (ActorTarget?)null;
        if (charmProbe is { } probe && !probe.Sleeping &&
            probe.Definition?.FindComponent("charmOnBite") is not null)
        {
            var plantState = context.Host.FindActor(probe.Handle);
            if (plantState is not null && ActorSimulation.Charm(plantState, actor, context.Host))
                return;
        }
        // AnimateChewSound 4725-4779: FindPlantTarget selects the plant cue (the target's
        // ChewFeedback data, else FOLEY_CHOMP/FOLEY_CHOMP_SOFT); with no plant target the
        // default chomp still plays. This is independent of the IZ brain target below.
        var hasFood = context.Host.TryGetPlantTarget(actor, out var food);
        // AnimateChewEffect 4782-4795: I,Zombie + IZombieGetBrainTarget FIRST -> arm that
        // brain's mTransparentCounter = max(cur,25) and return, BEFORE any plant flash or
        // particle. A zombie chewing a col-0 plant while the brain is also in reach keeps the
        // PLANT sound from AnimateChewSound but the FLASH belongs to the brain (1051 order).
        var brainEffect = !actor.MindControlled && context.Host.IZombieBrainInReach(actor);
        var feedback = hasFood ? food.Definition?.ChewFeedback : null;
        if (hasFood && food.Definition?.HasComponent("garlic") == true)
        {
            // GOTY Zombie::AnimateChewSound 4851-4862: SEED_GARLIC sets mYuckyFace=true,
            // mYuckyFaceCounter=0, UpdateAnimSpeed() (→0 while counter<170) and FOLEY_CHOMP
            // (only on the first event; the !mYuckyFace guard mutes later chew events).
            // The counter/row/slide timeline is driven by UpdateYuckyFace in ActorSimulation.
            if (!actor.YuckyFace)
            {
                actor.YuckyFace = true;
                actor.YuckyFaceCounter = 0;
                context.Cue("chomp");
            }
            if (brainEffect)
            {
                context.Host.IZombieBrainChewEffect(actor);
                return;
            }
            // AnimateChewEffect (plant eaten flash) still runs this same timed event.
            context.Host.ReportActorEvent(new ActorEvent(
                ActorEventType.ChewEffect, food.Handle, food.ActorId, actor.Handle, 25, 0, 0, food.X, food.Y));
            return;
        }
        // r54: a mind-controlled zombie chewing another zombie with no plant target uses
        // FOLEY_CHOMP_SOFT (GOTY AnimateChewSound 4873-4882); normals keep FOLEY_CHOMP.
        var cue = feedback?.SoundCue is { Length: > 0 } chewCue ? chewCue : (actor.MindControlled ? "chomp_soft" : "chomp");
        context.Cue(cue);
        // v1.1.10 AnimateChewEffect priority: the brain flash is armed at the same 0.14/0.68
        // eat-reanim timed events and suppresses the plant flash/particle even when hasFood.
        if (brainEffect)
        {
            context.Host.IZombieBrainChewEffect(actor);
            return;
        }
        // AnimateChewEffect needs a live chew target (FindPlantTarget); on a lethal-chew
        // tick the plant is already gone, so the sound still plays but no ChewEffect is sent.
        if (!hasFood)
            return;
        context.Host.ReportActorEvent(new ActorEvent(
            ActorEventType.ChewEffect, food.Handle, food.ActorId, actor.Handle, 25, 0, 0, food.X, food.Y));
        // AnimateChewEffect (Zombie.cpp:4901-4934): a Wall-nut target also emits
        // PARTICLE_WALLNUT_EAT_SMALL at the eater's mouth on every chew beat (mPosX+37,
        // mPosY+40+bodyY). Target data supplies the system name and emitter offsets.
        if (feedback is { Particle.Length: > 0 })
        {
            context.Host.ReportActorEvent(new ActorEvent(
                ActorEventType.ChewParticle, food.Handle, food.ActorId, actor.Handle, 0, 0, 0,
                actor.X + feedback.EmitterOffsetX, actor.Y + feedback.EmitterOffsetY));
        }
    }

    /// <summary>
    /// r54 Zombie::UpdateEating 6876-6880 + EatZombie 7134-7142: chew an opposing zombie on the
    /// same global 4/8-tick eat cadence; 4 body damage (bypass shield + no hit flash, flags 9)
    /// through the normal damage pipeline; chew animation timed cues advance identically to plants.
    /// </summary>
    private static bool YuckyCanMoveToRow(ActorInstance actor, int row, IActorHost host)
    {
        if (row < 0 || row >= host.RowCount) return false;
        // Zombie.cpp 4785-4809: adjacent row must exist and be same pool/non-pool category.
        return host.IsWaterRow(row) == host.IsWaterRow(actor.Row);
    }

    /// <summary>W5 M6 Zombie::UpdateYuckyFace 4741-4828: increment each Animate tick; at70
    /// StopEating/StartWalkAnim(20); at170 StartWalkAnim(20) then move to an allowed adjacent
    /// row (one-sided uses it; both allowed -> Rand(2)==0 down else up); >270 restore false.</summary>
    private void StopEatingForYuck(ActorInstance actor, ActorContext context)
    {
        // GOTY Zombie::StopEating 6800-6822: mIsEating=false, StartWalkAnim(20), door arms etc.
        // The follow-up UpdateAnimSpeed sets rate 0 while mYuckyFace && counter < 170, so the
        // walk clip that StartWalkAnim just selected stays at cursor 0 until counter 170.
        actor.EatingActive = false;
        actor.EatAnimTime = 0f; actor.EatAnimLastTime = -1f;
        actor.Phase = ActorPhase.Walking;
        StartWalkAnim(actor, context.Host, 20);
    }

    /// <summary>GOTY Zombie::UpdateYuckyFace sound half: 4750-4755 at counter 70 and
    /// 4770-4777 at the no-face counter-21 jump: if CountZombiesOnScreen()<=5 && mHasHead →
    /// FOLEY_YUCK; else if <=10 && mHasHead && Rand(2)==0 → FOLEY_YUCK. The short-circuit
    /// order reproduces the source Rand draw (drawn only for 6..10 with a head).</summary>
    private static void PlayYuckFoley(ActorInstance actor, ActorContext context)
    {
        if (actor.HeadDropped) return;
        var visible = context.Host.ZombiesOnScreenCount;
        if (visible <= 5)
        {
            context.Cue("yuck");
            return;
        }
        if (visible <= 10 && context.Rng.NextBelow(2) == 0)
            context.Cue("yuck");
    }

    public void UpdateYuckyFace(ActorInstance actor, ActorContext context)
    {
        actor.YuckyFaceCounter++;
        // GOTY Zombie.cpp 4744-4756: a type without a grossout face image never plays the long
        // face hold: at counter 21 StopEating() then mYuckyFaceCounter=170 in the same call,
        // and the ==170 block below still runs this tick (two StartWalkAnim(20) draws total).
        if (actor.YuckyFaceCounter > 20 && actor.YuckyFaceCounter < 170 && !_hasYuckyFaceImage)
        {
            StopEatingForYuck(actor, context);
            actor.YuckyFaceCounter = 170;
            PlayYuckFoley(actor, context);
        }
        if (actor.YuckyFaceCounter > 270)
        {
            actor.YuckyFace = false;
            actor.YuckyFaceCounter = 0;
            return;
        }
        if (actor.YuckyFaceCounter == 70)
        {
            StopEatingForYuck(actor, context);
            PlayYuckFoley(actor, context);
        }
        if (actor.YuckyFaceCounter == 170)
        {
            actor.EatingActive = false;
            actor.Phase = ActorPhase.Walking;
            StartWalkAnim(actor, context.Host, 20);
            var up = YuckyCanMoveToRow(actor, actor.Row - 1, context.Host);
            var down = YuckyCanMoveToRow(actor, actor.Row + 1, context.Host);
            // GOTY Zombie::SetRow 8183-8189 only writes mRow and mRenderOrder. mPosX and mPosY
            // are untouched: UpdateZombiePosition's 1 px/tick walk toward the new row's Y is the
            // visible transition (ActorSimulation.StepZombieRowPosition), and IceTrap freezing
            // skips that stepper while mRow already reads the new row.
            if (down && !up) actor.Row++;
            else if (!down && up) actor.Row--;
            else if (down && up) actor.Row += context.Rng.NextBelow(2) == 0 ? 1 : -1;
        }
    }

    private void ChewZombieTarget(ActorInstance actor, ActorTarget rival, ActorContext context)
    {
        if (actor.HeadDropped)
        {
            AdvanceEatReanim(actor, context);
            return;
        }
        var eatPeriod = EatIntervalTicks(actor);
        var eatAge = actor.AgeTicks;
        if (eatAge > 0 && eatAge % eatPeriod == 0)
        {
            var rivalState = context.Host.FindActor(rival.Handle);
            if (rivalState is not null)
                ActorSimulation.ApplyDamage(rivalState, _eatDamage, DamageKind.Normal, context.Host,
                    DamageFlags.BypassShield | DamageFlags.DoesntCauseFlash);
        }
        actor.AttackCooldown = eatAge > 0 ? eatPeriod - eatAge % eatPeriod : eatPeriod;
        CheckEatTimedEvents(actor, context);
        AdvanceEatReanim(actor, context);
    }

    /// <summary>
    /// Reanimation::Update 0x471BC0: mLastFrameTime = current mAnimTime, then
    /// mAnimTime += mAnimRate * 0.01 / mFrameCount (float32); loop type 0 wraps when
    /// the new time exceeds 1.0. The old time is what next tick's Animate tests.
    /// </summary>
    private static void AdvanceJumpReanim(ActorInstance actor, VaultDefinition vault)
    {
        if (!float.IsFinite(vault.JumpRateFps) || vault.JumpRateFps <= 0f)
            return;
        var frames = Math.Max(1, vault.JumpFrameCount);
        // PLAY_ONCE_AND_HOLD: float32 accumulation clamps at 1.0 (mLoopCount becomes 1);
        // it never wraps. 0.2 fires on the 36th Vaulting tick, 0.4 on the 72nd for Z_05.
        var step = vault.JumpRateFps * 0.01f / frames;
        actor.VaultAnimLastTime = actor.VaultAnimTime;
        var next = actor.VaultAnimTime + step;
        actor.VaultAnimTime = next > 1f ? 1f : next;
    }

    /// <summary>
    /// r46 / R45A-02: local UpdateZombiePolevaulter checks Reanimation::ShouldTriggerTimedEvent
    /// (0x473b70) at 0x526038 for 0.2 (FOLEY_GRASSSTEP 0x4A) and at 0x5260a5 for 0.4
    /// (FOLEY_POLEVAULT 0x4E). The helper requires mLastFrameTime > 0 / positive rate and
    /// uses the normal half-open interval [mLastFrameTime, mAnimTime). Timings and cue names
    /// come only from VaultDefinition.TimedCues; the walker keys nothing off actor/legacy/level ids.
    /// </summary>
    private static void EmitJumpTimedCues(ActorInstance actor, VaultDefinition vault, ActorContext context)
    {
        if (vault.TimedCues is not { Count: > 0 } cues)
            return;
        if (actor.VaultAnimLastTime <= 0f || !(vault.JumpRateFps > 0f))
            return;
        var last = actor.VaultAnimLastTime;
        var current = actor.VaultAnimTime;
        foreach (var timed in cues)
        {
            if (timed is null || string.IsNullOrWhiteSpace(timed.Cue))
                continue;
            var fired = current >= last
                ? timed.Time >= last && timed.Time < current
                : timed.Time >= last || timed.Time < current;
            if (fired)
                context.Cue(timed.Cue);
        }
    }

    /// <summary>Zombie.cpp 1760-1762 / 1891-1893: FOLEY_BONK then PARTICLE_TALL_NUT_BLOCK at
    /// the target plant's (mX+60, mY-20, mRenderOrder+1). Cue/particle/offsets come from the
    /// target's tallNut component params (never an actor/seed/level id).</summary>
    private static void EmitTallNutBonk(ActorInstance actor, in ActorTarget target,
        TallNutComponent tall, ActorContext context)
    {
        if (tall.BonkCue.Length > 0)
            context.Cue(tall.BonkCue);
        if (tall.BlockParticle.Length > 0)
            context.ReportParticle(tall.BlockParticle, target.X + tall.BlockParticleOffsetX,
                target.Y + tall.BlockParticleOffsetY, ActorRenderOrderRules.ZombieEffectZ(actor));
    }

    /// <summary>
    /// Reanimation::Update 0x471BC0: mLastFrameTime = current mAnimTime, then
    /// mAnimTime += mAnimRate * 0.01 / mFrameCount (float32); loop type 0 wraps when
    /// the new time exceeds 1.0. The old time is what next tick's Animate tests.
    /// </summary>
    private void AdvanceEatReanim(ActorInstance actor, ActorContext context)
    {
        if (actor.Definition.Reanim is not { EatFrameCount: > 0 } visual)
            return;
        var frames = visual.EatFrameCount;
        // UpdateAnimSpeed sets mAnimRate=36/20 fps, then 0x52EFF0 halves the playing
        // track's rate when chilled. Reanimation::Update advances mAnimTime by rate*0.01/N.
        // UpdateAnimSpeed's eating mAnimRate goes through ApplyAnimRate: IsMovingAtChilledSpeed
        // (group-shared for the Dancer troupe), not the per-actor eat interval check.
        var rate = actor.Definition.EatAnimationRateFps *
                   EatAnimationRateScale(NightZombieRules.IsMovingAtChilledSpeed(context.Host, actor));
        var step = rate * 0.01f / frames;
        if (frames <= 0 || step <= 0f)
            return;
        var current = actor.EatAnimTime;
        actor.EatAnimLastTime = current;
        var next = current + step;
        while (next >= 1f)
            next -= 1f;
        actor.EatAnimTime = next;
    }

    /// <summary>Chilled eat period: ceil(eatIntervalTicks * chilledEatIntervalFactor), at least 1.
    /// Data 4 x 2.0 = 8 matches Zombie::UpdateEating 0x52F4C0 (mChilledCounter>0 ? 8 : 4).</summary>
    private int ChilledEatIntervalTicks
    {
        get
        {
            var scaled = _eatIntervalTicks * (double)_chilledEatIntervalFactor;
            if (!double.IsFinite(scaled) || scaled <= 0d)
                return _eatIntervalTicks;
            return scaled >= int.MaxValue ? int.MaxValue : Math.Max(1, (int)Math.Ceiling(scaled));
        }
    }

    /// <summary>Active EatPlant period from the actor's live chill state: base warm, scaled chilled.</summary>
    private int EatIntervalTicks(ActorInstance actor) =>
        actor.ChilledTicks > 0 ? ChilledEatIntervalTicks : _eatIntervalTicks;

    /// <summary>Zombie::UpdateAnimSpeed 0x52F050 -> 0x52EFF0: the eating reanim rate is
    /// multiplied by walker.chilledEatAnimationRateFactor (0.5) while chilled; warm is 1.
    /// Shared with ZombieActor so seek-driven and auto-advanced anim_eat use one rate.</summary>
    public float EatAnimationRateScale(bool chilled) =>
        chilled ? _chilledEatAnimationRateFactor : 1f;

    /// <summary>
    /// Zombie::StopEating (0x52f440) -> StartWalkAnim(20): when a zombie is killed while
    /// eating, the original clears mIsEating and rerolls PickRandomSpeed plus Rand(2)
    /// walk clip before PlayDeathAnim draws the death rate/clip. The dying phase prevents
    /// walking afterwards, but the walk values and RNG draw order stay observable.
    /// </summary>
    public void RollStopEatingForDeath(ActorInstance actor, IActorHost host)
    {
        var walk = ActiveWalk(actor);
        if (walk is null)
            return;
        PickRandomSpeed(actor, host);
        if (actor.IsZombie && actor.LadderCarrying && actor.WalkOverride is { } carryWalk)
        {
            // R108/R109 StopEating -> StartWalkAnim(20) carrying branch: one carrying speed draw,
            // carry clip with no Rand(2), blend20 (not a hard cut). Death replaces the clip.
            actor.WalkHardCutPending = false;
            actor.WalkAnimation = carryWalk.Animation;
            actor.WalkRateFps = ScaleAwareRate(actor, carryWalk);
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
            return;
        }
        actor.WalkHardCutPending = false; // StopEating StartWalkAnim(20) requests a 20t blend
        RollWalkAnimation(actor, host, walk);
        actor.WalkRateFps = ScaleAwareRate(actor, walk);
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
    }

    /// <summary>
    /// Zombie::UpdateZombiePool 3267-3298 for the ordinary pool-capable walkers:
    ///   IN_TO_POOL: altitude-- each 100Hz tick to -40*mScaleZombie, then height NORMAL and
    ///                StartWalkAnim(0) (PickRandomSpeed + Rand(2)); mInPool stays true.
    ///   OUT_OF_POOL: altitude++ until 0, then height NORMAL and mInPool=false.
    /// CheckForPool enters/leaves the water and owns the mInPool membership transition.
    /// </summary>
    private void AdvancePoolHeight(ActorInstance actor, ActorContext context)
    {
        if (!actor.Definition.CanGoInPool)
            return;
        switch (actor.PoolHeight)
        {
            case PoolHeight.OutOfPool:
                actor.Altitude++;
                if (actor.Altitude >= 0f)
                {
                    actor.Altitude = 0f;
                    actor.PoolHeight = PoolHeight.Normal;
                    actor.InPool = false;
                }
                break;
            case PoolHeight.InToPool:
                actor.Altitude--;
                var depth = -40f * Math.Max(0.0001f, (actor.Definition.Walk?.Scale ?? actor.Definition.Reanim?.ScaleY ?? 1f) * actor.ZombieScale);
                if (actor.Altitude <= depth)
                {
                    actor.Altitude = depth;
                    actor.PoolHeight = PoolHeight.Normal;
                    StartWalkAnim(actor, context.Host);
                }
                break;
        }
    }

    /// <summary>Zombie::CheckForPool 6927-6967 (after UpdateZombiePosition/CheckIfPreyCaught).
    /// Frozen pool water at the edge applies chill + ice trap without setting mInPool. Otherwise
    /// entering sets IN_TO_POOL/mInPool and PoolSplash(true); leaving sets OUT_OF_POOL,
    /// StartWalkAnim(0), then PoolSplash(false); mInPool clears only when OUT_OF_POOL reaches 0.</summary>
    private void CheckForPool(ActorInstance actor, ActorContext context)
    {
        // v1.1.9 v119-poolice: source CheckForPool 6849-6860 returns for IsFlying()
        // (PHASE_BALLOON_FLYING 73 / POPPING 74) before the height gate. Z_12/Z_15 are
        // excluded by their CanGoInPool data because they own their pool phase machines.
        if (!actor.Definition.CanGoInPool || actor.Flying || actor.PoolHeight != PoolHeight.Normal)
            return;
        var onPoolSquare = TangleKelpTargetRules.IsPoolSquareForCheck(actor, context.Host);
        if (!actor.InPool && onPoolSquare)
        {
            var boardTicks = context.Host.BoardIceTrapTicks;
            if (boardTicks > 0)
            {
                actor.IceTrapTicks = boardTicks;
                if (IceTrapRules.CanBeChilled(actor) &&
                    actor.ApplyChill(IceTrapRules.TrapChillTicks, IceTrapRules.ChilledSpeedFactor))
                    context.Cue("frozen");
                return;
            }
            actor.PoolHeight = PoolHeight.InToPool;
            actor.InPool = true;
            PoolSplash(actor, context, true);
        }
        else if (actor.InPool && !onPoolSquare)
        {
            actor.PoolHeight = PoolHeight.OutOfPool;
            StartWalkAnim(actor, context.Host);
            PoolSplash(actor, context, false);
        }
    }

    /// <summary>Zombie::PoolSplash 6904-6925 for ordinary walkers. r122: the real REANIM_SPLASH
    /// (requested through the r118 host Splash port) is spawned at (mX+23, mY+78) with
    /// OverrideScale(0.8,0.8); PLANTING_POOL is the source particle at the same origin +(37,42).
    /// The old pool_splash particle was only the pre-r118 stand-in for this missing reanim and
    /// is no longer emitted here (the source creates exactly one reanim and one particle). The
    /// cue order is source: REANIM + particle then FOLEY_ZOMBIESPLASH (in) / FOLEY_PLANT_WATER (out).</summary>

    private static void PoolSplash(ActorInstance actor, ActorContext context, bool intoPool)
    {
        var z = ActorRenderOrderRules.ZombieEffectZ(actor);
        context.Splash(actor.X + 23f, actor.Y + 78f, z, 0.8f, 0.8f);
        context.ReportParticle("planting_pool", actor.X + 60f, actor.Y + 120f, z);
        context.Cue(intoPool ? "foley_zombiesplash" : "plant_water");
    }

    /// <summary>Zombie::StartWalkAnim(0): PickRandomSpeed, swim branch or Rand(2)+anim_walk, plus UpdateAnimSpeed _ground rate. Public for phase components (W4 Z_17 balloon pop -> walking).</summary>
    public void StartWalkAnim(ActorInstance actor, IActorHost host, int blendTicks = 0)
    {
        PickRandomSpeed(actor, host);
        // R109 source StartWalkAnim(theBlendTime): StopEating passes 20 (blend from the
        // eating pose), while spawn / ladder-placement fallback / DetachShield pass 0
        // (hard cut). R107 source 6754-6764: PHASE_LADDER_CARRYING selects anim_ladderwalk
        // after PickRandomSpeed and consumes no Rand(2); keep the installed carry gait.
        if (blendTicks > 0) actor.WalkHardCutPending = false;
        if (actor.IsZombie && actor.LadderCarrying && actor.WalkOverride is { } carryWalk)
        {
            actor.WalkAnimation = carryWalk.Animation;
            actor.WalkRateFps = ScaleAwareRate(actor, carryWalk);
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
            actor.WalkHardCutPending = blendTicks <= 0;
            return;
        }
        // Zombie::StartWalkAnim 6769-6771: mInPool && height != IN/OUT && TrackExists(anim_swim)
        // selects the swim loop before the default Rand(2) branch (so no Rand(2) is drawn).
        if (actor.InPool && actor.PoolHeight == PoolHeight.Normal &&
            actor.Definition.SwimWalk is { } swim && !string.IsNullOrWhiteSpace(swim.Animation))
        {
            actor.WalkOverride = swim;
            actor.WalkAnimation = swim.Animation;
            actor.WalkRateFps = ScaleAwareRate(actor, swim);
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
            return;
        }
        actor.WalkOverride = null;
        RollWalkAnimation(actor, host);
        actor.WalkRateFps = _walk is null ? 0f : ScaleAwareRate(actor, _walk);
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
    }

    /// <summary>Zombie::PickRandomSpeed: RandRangeFloat(speedMin, speedMax), also called by StartWalkAnim.</summary>
    private void PickRandomSpeed(ActorInstance actor, IActorHost host, bool ignoreLadderCarrying = false)
    {
        // Zombie::PickRandomSpeed 1191-1198: ZOMBIE_YETI has two fixed branches, no RNG draw:
        // PHASE_YETI_RUNNING -> 0.8 and otherwise -> 0.4. The same routine is called by the
        // initial Initialize roll and by every StartWalkAnim (spawn, stop eating, ...).
        if (actor.Definition.Yeti is { } yeti)
        {
            actor.Speed = actor.State == yeti.RunningState ? yeti.RunningSpeed : yeti.WalkSpeed;
            return;
        }
        // R107 Zombie::PickRandomSpeed 1209-1211: PHASE_LADDER_CARRYING uses .79..81.
        // DetachShield clears LadderCarrying before its StartWalkAnim(0), restoring ordinary range.
        if (!ignoreLadderCarrying && actor.IsZombie && actor.LadderCarrying)
        {
            actor.Speed = 0.79f + (float)host.Rng.NextFloatRange(0.81f - 0.79f);
            return;
        }
        float min;
        float max;
        if (actor.Vaulted && _vault?.Spec is { } vault)
        {
            // After the vault the original phase is POST_VAULT, so PickRandomSpeed falls
            // through to the ordinary RandRangeFloat(0.23, 0.37) branch (not PRE_VAULT's .66...68).
            min = vault.PostVaultSpeedMin;
            max = vault.PostVaultSpeedMax;
        }
        else if (!actor.InPreVaultPhase && _vault?.Spec is { EnterPreVaultOnSpawn: true } spawn)
        {
            // Generic Initialize / StartWalkAnim calls (including the single preview roll)
            // run before phase=0xB. PickRandomSpeed's phase-0 branch is the ordinary range,
            // not the walker's primary PRE_VAULT range.
            min = spawn.SpawnSpeedMin;
            max = spawn.SpawnSpeedMax;
        }
        else
        {
            min = actor.WalkSpeedMinOverride ?? _speedMin;
            max = actor.WalkSpeedMaxOverride ?? _speedMax;
        }
        actor.Speed = max > min ? min + (float)host.Rng.NextFloatRange(max - min) : min;
    }

    /// <summary>Public re-roll for phase components (newspaper MAD, dancer snap) using the active PickRandomSpeed range.</summary>
    public void RerollSpeed(ActorInstance actor, IActorHost host) => PickRandomSpeed(actor, host);

    /// <summary>
    /// StartWalkAnim's default branch: Rand(2)==0 and anim_walk2 exists → anim_walk2,
    /// else anim_walk. FLAG_ZOMBIE still burns the Rand(2) call (keeps the wave RNG
    /// sequence intact) and forces the anim_walk2 branch.
    /// </summary>
    private void RollWalkAnimation(ActorInstance actor, IActorHost host, WalkDefinition? walk = null)
    {
        walk ??= _walk;
        // R13-D01: source StartWalkAnim always calls Rand(2) after PickRandomSpeed before
        // checking TrackExists(anim_walk2)/anim_walk. A dataOnly walker row may have _walk ==
        // null (e.g. Z22 Ladder); that must still consume the single NextBelow(2) draw even
        // though there is no port walk definition to assign. (The body-reanim existence guard
        // is source-side; real Ladder has a body reanim. OnSpawn only calls this when a
        // spawn walk exists, so routed Z13/Z14 spawn RNG is not changed.)
        if (walk is not null)
            actor.WalkAnimation = walk.Animation;
        if (actor.WalkVariantRollDisabled)
            return;
        var roll = host.Rng.NextBelow(2);
        if (walk is not null && (roll == 0 || walk.ForceAlternative) && !string.IsNullOrWhiteSpace(walk.AlternativeAnimation))
            actor.WalkAnimation = walk.AlternativeAnimation;
    }

    /// <summary>Primary run/walk before landing; the vault's post-walk (anim_walk) afterwards.</summary>
    private WalkDefinition? ActiveWalk(ActorInstance actor) => actor.ActiveWalk;

    /// <summary>
    /// Original UpdateZombiePolevaulter loop-end: mPosX -=150, phase=POST_VAULT, then
    /// StartWalkAnim(0): PickRandomSpeed falls to the ordinary range (actor.Vaulted is set
    /// before rolling), Rand(2) is burned and anim_walk becomes the active gait/_ground.
    /// </summary>
    private void CompleteVault(ActorInstance actor, VaultDefinition vault, IActorHost host)
    {
        actor.X -= vault.LandShiftX;
        actor.VaultTicks = 0;
        actor.Vaulted = true;
        actor.Phase = ActorPhase.Walking;
        var walk = vault.PostVaultWalk ?? _walk;
        if (walk is null)
            return;
        PickRandomSpeed(actor, host);
        RollWalkAnimation(actor, host, walk);
        actor.WalkRateFps = ScaleAwareRate(actor, walk);
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
    }

    /// <summary>r132 LittleTrouble: Zombie::UpdateAnimSpeed 6697 divides the _ground walk
    /// playback rate by mScaleZombie (rate*2 at .5); AdvanceGait multiplies the per-tick _ground
    /// displacement by the same scale, so world walking speed stays unchanged (as source).</summary>
    private static float ScaleAwareRate(ActorInstance actor, WalkDefinition walk) =>
        walk.AnimRateFps(actor.Speed, actor.WalkAnimation) / Math.Max(0.0001f, actor.ZombieScale);

    /// <summary>R163 Gargantuar normal-state gait (Zombie.cpp UpdateZombieWalking + UpdateAnimSpeed):
    /// the source shares `_ground` displacement / walk reanim advance with every walker; only
    /// the trigger checks differ (GargantuarComponent). Chilled halves mAnimRate (and therefore
    /// displacement), matching the shared walker. Caller already checked Immobilized and the
    /// phase transition so this runs after UpdateZombieGargantuar's pre-movement decision.</summary>
    internal void AdvanceGargantuarGait(ActorInstance actor)
    {
        var walk = ActiveWalk(actor);
        if (walk is null)
        {
            var fallback = actor.ChilledTicks > 0 ? actor.ChillSpeedFactor : 1f;
            var dx = -actor.Speed * fallback * (ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f);
            actor.X += dx; actor.WalkDeltaX = dx;
            return;
        }
        var rate = ScaleAwareRate(actor, walk) * (actor.ChilledTicks > 0 ? 0.5f : 1f);
        actor.WalkRateFps = rate;
        AdvanceGait(actor, walk, rate);
    }

    /// <summary>R112 climbing tick: the source still runs UpdateZombieWalking for
    /// HEIGHT_UP_LADDER, so apply the same _ground displacement and clock as AdvanceGait
    /// (once) in addition to StepClimb's altitude/-0.5. WalkDeltaX reports that gait delta.</summary>
    private void AdvanceClimbGait(ActorInstance actor, IActorHost host)
    {
        var walk = ActiveWalk(actor);
        if (walk is null) { actor.WalkDeltaX = 0f; return; }
        var rateFps = ScaleAwareRate(actor, walk) *
                      (NightZombieRules.IsMovingAtChilledSpeed(host, actor) ? 0.5f : 1f);
        actor.WalkRateFps = rateFps;
        AdvanceGait(actor, walk, rateFps);
    }

    /// <summary>R112/R113 same-tick UpdateReanim for StopEating→StartWalkAnim(20) (climb or
    /// ordinary recovery): advance the new walk clip one update (cursor/frame), no X, because
    /// this tick's UpdateZombieWalking still saw mIsEating==true.</summary>
    private void AdvanceStopEatingReanimFirstTick(ActorInstance actor, IActorHost host)
    {
        var walk = ActiveWalk(actor);
        actor.WalkDeltaX = 0f;
        if (walk is null) return;
        var rateFps = ScaleAwareRate(actor, walk) *
                      (NightZombieRules.IsMovingAtChilledSpeed(host, actor) ? 0.5f : 1f);
        actor.WalkRateFps = rateFps;
        AdvanceGaitClockOnly(actor, walk, rateFps);
    }

    private static void AdvanceGaitClockOnly(ActorInstance actor, WalkDefinition walk, float rateFps)
    {
        var span = walk.FrameCount - 1f;
        var ground = walk.GroundFor(actor.WalkAnimation);
        if (rateFps <= 0f || span <= 0f || ground.Count < walk.FrameCount) return;
        var position = actor.WalkLocalFrame + rateFps / 100f * (span / walk.FrameCount);
        while (position >= span)
            position -= span;
        while (position < 0f)
            position += span;
        var before = Math.Clamp((int)MathF.Floor(position), 0, walk.FrameCount - 2);
        actor.WalkFrame = before;
        actor.WalkFrameCursor = position - before;
    }

    private static void AdvanceGait(ActorInstance actor, WalkDefinition walk, float rateFps)
    {
        var ground = walk.GroundFor(actor.WalkAnimation);
        var span = walk.FrameCount - 1f; // REANIM_LOOP frame-time intervals (GetFrameTime: mFrameCount - 1)
        if (rateFps <= 0f || span <= 0f || ground.Count < walk.FrameCount)
        {
            actor.WalkDeltaX = 0f;
            return;
        }

        // Zombie::UpdateZombieWalking @0x52AA40 -> Reanimation::GetTrackVelocity @0x4738D0:
        // every 100 Hz tick moves by (_ground[after] - _ground[before]) * 0.01 * mAnimRate,
        // times mScaleZombie; no unit conversion (1 reanim unit = 1 board px at scale 1).
        // The frame pair is the pre-tick frame time, exactly as Reanimation::GetTrackVelocity
        // reads GetFrameTime(). Only this per-tick fraction keeps the planted foot still.
        // The platform windows are a slow toe roll, not a hard stop: only 65..68 have a zero
        // delta in the data.
        var frame = Math.Clamp(actor.WalkFrame, 0, walk.FrameCount - 2);
        var deltaX = -(ground[frame + 1] - ground[frame]) * walk.PixelsPerUnit * (rateFps / 100f) * actor.ZombieScale;

        // Zombie::IsWalkingBackwards (5081-5109): MC, Digger 33/36/37 and Yeti running flip the
        // shared gait displacement sign. It is an OR, not WalkReverse XOR MindControlled: a
        // mind-controlled running Yeti/Digger must stay rightward (R3-02).
        // R164: DANCING_IN keeps += aSpeed for BOTH a normal and a charmed dancer (its
        // moonwalk _ground velocity is negative), while the normal walk clip flips right for
        // a charmed dancer. GaitIsBackwards encodes that source OR-branch.
        var direction = NightZombieRules.GaitIsBackwards(actor) ? -1f : 1f;
        actor.X += deltaX * direction;
        actor.WalkDeltaX = deltaX * direction;

        // Reanimation::Update: mAnimTime += 0.01 * mAnimRate / mFrameCount. For
        // REANIM_LOOP, GetFrameTime maps mAnimTime over mFrameCount-1 intervals
        // (aFrameCount = mFrameCount - 1), so the frame position advances
        // rateFps/100 * (FrameCount-1)/FrameCount per tick and wraps at FrameCount-1.
        // The old FrameCount-step cursor held the last frame for a whole interval and
        // re-used the last _ground delta: that was the loop-end / reset hitch.
        var position = actor.WalkLocalFrame + rateFps / 100f * (span / walk.FrameCount);
        while (position >= span)
            position -= span;
        while (position < 0f)
            position += span;
        var before = Math.Clamp((int)MathF.Floor(position), 0, walk.FrameCount - 2);
        actor.WalkFrame = before;
        actor.WalkFrameCursor = position - before;
    }
}
