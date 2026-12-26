using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>Component with phase-timer / state transitions evaluated before the common walker in each 100 Hz tick (source Zombie::Update mPhaseCounter/decrement then UpdateActions before UpdateZombiePosition).</summary>
public interface IPreTickActorComponent : IActorComponent
{
    void PreTick(ActorInstance actor, ActorContext context);
}

/// <summary>Generic helpers shared by the data-driven dancer / backup components. No actor or level id is read.</summary>
public static class NightZombieRules
{
    /// <summary>
    /// Generic source GetDancerFrame: (mAppCounter % (aFrameLength*aFramesCount))/aFrameLength with
    /// 20 ticks x 23 frames for the normal dance and 10 x 11 during DANCING_IN. Host.Tick is the
    /// board's 100 Hz counter; the absolute phase offset is intentionally not pinned to a level.
    /// </summary>
    public static int DanceFrame(int tick, int frameTicks = 20, int frameCount = 23)
    {
        if (frameTicks <= 0 || frameCount <= 0)
            return 0;
        var period = frameTicks * frameCount;
        var t = tick % period;
        if (t < 0)
            t += period;
        return t / frameTicks;
    }

    /// <summary>Dancing/backup zombies stand still during the arm-raise frames (12..22) and walk in frames 0..11.</summary>
    public static bool DanceBlocksWalk(int tick, int frameTicks, int frameCount, int walkLastFrame) =>
        DanceFrame(tick, frameTicks, frameCount) > walkLastFrame;

    /// <summary>Hypnotized zombies belong to the night plant runtime (Hypno-shroom); Dancer/Backup release relations on it.</summary>
    public static bool IsMindControlled(ActorInstance actor) => actor.MindControlled;

    /// <summary>Zombie::IsImmobilizied (Zombie.cpp 6590-6593): mIceTrapCounter &gt; 0 || mButteredCounter &gt; 0.
    /// Either one skips UpdateActions / phase timers / movement (Step also gates every component on it).</summary>
    public static bool IsImmobilized(ActorInstance actor) => actor.IceTrapTicks > 0 || actor.ButteredCounter > 0;

    /// <summary>
    /// Source ZombieNotWalking DANCER/BACKUP branch (Zombie.cpp 3997-4025): the whole troupe
    /// stands while the leader, self or any live member in the leader's mFollowerZombieID slots
    /// is eating or immobilized (ice trap OR butter). It MUST walk the leader's slots and not
    /// reverse-look up RelatedLeaderHandle: ApplyButter clears the buttered backup's
    /// mRelatedZombieID while the leader's mFollowerZombieID[i] stays populated, so the rest of
    /// the troupe stays paused by its (later thawed) member and the slot is never resummoned.
    /// </summary>
    public static bool DancerGroupBlocked(IActorHost host, ActorInstance leader, ActorInstance self)
    {
        if (leader is not null && leader.IsAlive &&
            (leader.Phase == ActorPhase.Attacking || IsImmobilized(leader)))
            return true;
        if (self.Phase == ActorPhase.Attacking || IsImmobilized(self))
            return true;
        if (leader is null)
            return false;
        var slots = leader.FollowerHandles;
        if (slots is null)
            return false;
        for (var i = 0; i < slots.Length; i++)
        {
            var handle = slots[i];
            if (handle == 0)
                continue;
            var zombie = host.FindActor(handle);
            if (zombie is null || !zombie.IsAlive)
                continue;
            if (zombie.Phase == ActorPhase.Attacking || IsImmobilized(zombie))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Source Zombie::IsMovingAtChilledSpeed (Zombie.cpp 6595-6631). Chilled when the actor's own
    /// mChilledCounter &gt; 0, or when it is a DANCER / BACKUP_DANCER and the troupe leader or any
    /// member in the leader's mFollowerZombieID slots has mChilledCounter &gt; 0.
    ///
    /// The backup's link to the leader is its mRelatedZombieID (RelatedLeaderHandle) ONLY:
    /// ApplyButter nulls it, so a butter-thawed backup has left the troupe and is NOT slowed by
    /// the remaining four being chilled — the original bug, deliberately preserved. The leader's
    /// slot still lists that backup, so chilling the detached backup still slows the leader and
    /// the other slot members (the slot loop is one-way, exactly like the C++ code).
    /// </summary>
    public static bool IsMovingAtChilledSpeed(IActorHost? host, ActorInstance actor)
    {
        if (actor.ChilledTicks > 0)
            return true;
        if (host is null)
            return false;
        if (actor.Definition.Dancer is null && actor.Definition.BackupDancer is null)
            return false;
        ActorInstance? leader = actor;
        if (actor.Definition.Dancer is null)
            leader = actor.RelatedLeaderHandle != 0 ? host.FindActor(actor.RelatedLeaderHandle) : null;
        if (leader is null)
            return false;
        if (leader.ChilledTicks > 0)
            return true;
        var slots = leader.FollowerHandles;
        if (slots is null)
            return false;
        for (var i = 0; i < slots.Length; i++)
        {
            var handle = slots[i];
            if (handle == 0)
                continue;
            var follower = host.FindActor(handle);
            if (follower is not null && follower.ChilledTicks > 0)
                return true;
        }
        return false;
    }

    /// <summary>
    /// R164: Zombie::StartMindControlled 6991-7030 relation branches for the dancer couple.
    ///   DANCER: clears every mFollowerZombieID slot. Old backups keep mRelatedZombieID = this
    ///           leader (C++ only nulls the leader's slots), while the charmed dancer now sees
    ///           NeedsMoreBackupDancers()==true and summons new, charmed backups.
    ///   BACKUP_DANCER: clears its slot in the leader's follower array, then its mRelatedZombieID.
    /// The charmed Dancer keeps its phase, timers and summon counter and keeps running
    /// UpdateZombieDancer (no mMindControlled early return in the C++ function).
    /// </summary>
    /// <summary>
    /// R164: Zombie::UpdateZombieWalking 4147 uses the "walking backwards" branch
    /// (mPosX += aSpeed) both for IsWalkingBackwards() and for PHASE_DANCER_DANCING_IN.
    /// anim_moonwalk's _ground velocity is negative, so a charmed Dancer in DANCING_IN still
    /// moonwalks LEFT like an uncharmed one (anOpposite=false in DrawReanim too: the intro
    /// flag XORs the mind-control flag). The normal anim_walk clip (DANCING_LEFT etc.) DOES
    /// flip to the right for a charmed dancer. Use this gait-direction predicate instead of
    /// IsWalkingBackwards at movement sites.
    /// </summary>
    public static bool GaitIsBackwards(ActorInstance actor) =>
        !(actor.Definition.Dancer is not null && actor.HasComponent("dancer") &&
          actor.State == DancerComponent.StateDancingIn) &&
        ZombieAttackRules.IsWalkingBackwards(actor);

    public static void OnStartMindControlled(ActorInstance actor, IActorHost host)
    {
        if (actor.Definition.Dancer is not null && actor.HasComponent("dancer"))
        {
            if (actor.FollowerHandles is not null)
                for (var i = 0; i < actor.FollowerHandles.Length; i++)
                    actor.FollowerHandles[i] = 0;
            return;
        }
        if (actor.Definition.BackupDancer is not null && actor.HasComponent("backupDancer"))
        {
            var leader = actor.RelatedLeaderHandle != 0 ? host.FindActor(actor.RelatedLeaderHandle) : null;
            var slots = leader?.FollowerHandles;
            if (slots is not null)
                for (var i = 0; i < slots.Length; i++)
                    if (slots[i] == actor.Handle)
                        slots[i] = 0;
            actor.RelatedLeaderHandle = 0;
            actor.SummonSlot = -1;
        }
    }
}

/// <summary>
/// Source Zombie::DropShield NEWSPAPER branch / UpdateZombieNewspaper:
///   READING (walker .23...37, paper attached) --shieldHealth==0--> MADDENING: StopEating,
///   hide paper (armorAppearance.depleted), play anim_gasp PLAY_ONCE_AND_HOLD at 8 fps;
///   MADDENING --gasp clip loopCount>0 (ceil(13/8*100)=163 updates)--> MAD: PickRandomSpeed
///   .89... .91 (shared board RNG; no Rand(2) because the special StartWalkAnim branch
///   returns early), anim_walk_nopaper/anim_eat_nopaper and anim_head1 = MADHEAD.
/// All numbers/cues come from Definition.Newspaper; no actor id or level id is branched on.
/// </summary>
public sealed class NewspaperComponent : IPreTickActorComponent
{
    public const int StateReading = 0;
    public const int StateMaddending = 1;
    public const int StateMad = 2;
    private readonly NewspaperDefinition _spec;

    public NewspaperComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _spec = actor.Newspaper ?? throw new InvalidOperationException($"{actor.Id} newspaper component has no newspaper data block");
    }

    public string Type => "newspaper";
    public NewspaperDefinition Spec => _spec;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateReading;
        actor.StateTimer = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context) { }

    public void PreTick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled)
            return;
        if (NightZombieRules.IsImmobilized(actor))
            return;

        switch (actor.State)
        {
            case StateReading:
                if (actor.ShieldMaxHealth > 0 && actor.ShieldHealth <= 0)
                    EnterMaddending(actor);
                break;
            case StateMaddending:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer <= 0)
                    EnterMad(actor, context);
                break;
            case StateMad:
                break;
        }
    }

    private void EnterMaddending(ActorInstance actor)
    {
        actor.State = StateMaddending;
        actor.StateTimer = _spec.GaspTicks;
        actor.WalkBlocked = true;
        // DropShield calls StopEating before switching to MADDENING. A projectile can break
        // the shield while the zombie is chewing; cancel the eat pose (no bite can land while
        // the gasp clip holds it still).
        if (actor.Phase == ActorPhase.Attacking)
        {
            actor.Phase = ActorPhase.Walking;
            actor.AttackCooldown = 0;
            actor.EatAnimTime = 0f;
            actor.EatAnimLastTime = -1f;
            actor.WalkDeltaX = 0f;
        }
    }

    private void EnterMad(ActorInstance actor, ActorContext context)
    {
        actor.State = StateMad;
        actor.StateTimer = 0;
        actor.WalkBlocked = false;
        actor.WalkVariantRollDisabled = true;
        actor.WalkSpeedMinOverride = _spec.MadSpeedMin;
        actor.WalkSpeedMaxOverride = _spec.MadSpeedMax;
        // Source order: UpdateZombieNewspaper plays FOLEY_NEWSPAPER_RARRGH (when on-screen
        // zombies <= 10 and mHasHead) BEFORE StartWalkAnim(20)'s PickRandomSpeed roll.
        if (!actor.HeadDropped && context.Host.ZombiesOnScreenCount <= _spec.RarrghMaxOnScreen)
            context.Cue(_spec.RarrghCue);
        var walker = actor.GetComponent<WalkerComponent>();
        if (walker is not null)
            walker.RerollSpeed(actor, context.Host);
        else
            actor.Speed = _spec.MadSpeedMax > _spec.MadSpeedMin
                ? _spec.MadSpeedMin + (float)context.Rng.NextFloatRange(_spec.MadSpeedMax - _spec.MadSpeedMin)
                : _spec.MadSpeedMin;
        if (actor.Definition.Walk is { } walk)
        {
            // StartWalkAnim PHASE_NEWSPAPER_MAD plays anim_walk_nopaper and returns before
            // the generic Rand(2) walk-variant roll. The physical gait comes from Walk.
            actor.WalkAnimation = walk.Animation;
            actor.WalkRateFps = walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
        }
    }
}

/// <summary>
/// Source Zombie::UpdateZombieDancer / SummonBackupDancers:
///   DANCING_IN: Play anim_moonwalk (fixed 24 fps ground velocity), mPhaseCounter =
///     DelayMinTicks + Rand(DelayJitterTicks) (300+Rand(12)); at zero → SNAPPING:
///     Play anim_point PLAY_ONCE_AND_HOLD 24 fps blend 20, PickRandomSpeed (.45).
///   SNAPPING completes (ceil(10/24*100)=42 updates): optional FOLEY_DANCER when
///     on-screen zombies <=15, summon missing followers (row-1/x, row+1/x, row/x−100, row/x+100),
///     HOLD 200 ticks → DANCING_LEFT.
///   DANCING_LEFT alternates with the global 23x20-tick dance frames: 0..11 walks at .45,
///     frames 12..22 stand and play anim_armraise at 18 fps. Missing followers retry every
///     100 ticks at global dance frame 12 when X<700.
/// </summary>
public sealed class DancerComponent : IPreTickActorComponent
{
    public const int StateDancingIn = 0;
    public const int StateSnapping = 1;
    public const int StateHold = 2;
    public const int StateDancingLeft = 3;
    public const int StateSnappingRetry = 4;
    private readonly DancerDefinition _spec;
    private int _summonCounter;

    public DancerComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _spec = actor.Dancer ?? throw new InvalidOperationException($"{actor.Id} dancer component has no dancer data block");
    }

    public string Type => "dancer";
    public DancerDefinition Spec => _spec;
    public int SnapTicks => _spec.SnapTicks;
    public int SummonCounter => _summonCounter;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _summonCounter = 0;
        // Original Dancer/Backup branches set mVariant=false after AddZombieInRow's Rand(5).
        actor.Variant = false;
        if (actor.IsPreview || !actor.AiEnabled)
            return;

        actor.FollowerHandles = new long[_spec.FollowerSlots.Count];
        actor.State = StateDancingIn;
        var jitter = Math.Max(1, _spec.DelayJitterTicks);
        actor.StateTimer = _spec.DelayMinTicks + (int)context.Rng.NextBelow(jitter);
        actor.Speed = _spec.IntroVelocity;
        actor.WalkSpeedMinOverride = _spec.MoveSpeed;
        actor.WalkSpeedMaxOverride = _spec.MoveSpeed;
        ApplyIntroGait(actor);
        // PlayZombieReanim("anim_moonwalk", LOOP, 0, 24.0f) records mOriginalAnimRate=24.
        actor.DancerOriginalAnimRateFps = actor.WalkRateFps;
    }

    private void ApplyIntroGait(ActorInstance actor)
    {
        if (_spec.IntroWalk is not { } intro)
            return;
        actor.WalkOverride = intro;
        actor.WalkReverse = false;
        actor.WalkBlocked = false;
        actor.WalkAnimation = intro.Animation;
        actor.WalkRateFps = intro.AnimRateFps(actor.Speed, actor.WalkAnimation);
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
    }

    public void Tick(ActorInstance actor, ActorContext context) { }

    public void PreTick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled)
            return;

        if (NightZombieRules.IsImmobilized(actor))
            return;
        // Source UpdateZombieDancer starts with "if (mIsEating) return;": the retry/snap
        // state machine is paused while the dancer is chewing a plant or a charmed zombie.
        // The top-level Zombie::Update mPhaseCounter-- (4347-4350) is NOT under that guard,
        // so the DANCING_IN intro timer still runs down while eating: once eating ends the
        // same tick's UpdateZombieDancer sees mPhaseCounter==0 -> SNAPPING (the dancer
        // summons its backups right after the mutual chewing; R164).
        // The charmed Dancer is NOT reset here: StartMindControlled only clears the follower
        // slots (OnStartMindControlled) and the C++ UpdateZombieDancer keeps running.
        if (actor.Phase == ActorPhase.Attacking)
        {
            if (actor.State == StateDancingIn && actor.StateTimer > 0)
                actor.StateTimer--;
            return;
        }

        // Top of Zombie::UpdateZombieDancer: retry counter runs before the phase switch.
        var retrySnapStartedThisTick = false;
        if (actor.State == StateDancingLeft && _summonCounter > 0)
        {
            _summonCounter--;
            if (_summonCounter == 0)
            {
                var frame = NightZombieRules.DanceFrame(context.Tick, _spec.DanceFrameTicks, _spec.DanceFrameCount);
                if (!actor.HeadDropped && actor.X < _spec.RetryMaxX && frame == _spec.RetryFrame)
                {
                    EnterSnapping(actor, retry: true);
                    retrySnapStartedThisTick = true;
                }
                else
                    _summonCounter = 1;
            }
        }

        switch (actor.State)
        {
            case StateDancingIn:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer <= 0 && !actor.HeadDropped)
                    EnterSnapping(actor, retry: false);
                break;
            case StateSnapping:
            case StateSnappingRetry:
                // The retry snap starts in the pre-switch block above; its first animation
                // update is this tick's end-of-tick UpdateReanim, so do not also decrement here.
                if (retrySnapStartedThisTick)
                    break;
                // SNAPPING/SNAPPING_RETRY completes when anim_point's mLoopCount>0 (42 updates at
                // 24 fps). ApplyAnimRate halves the rate while IsMovingAtChilledSpeed() (24 -> 12
                // fps), so the same clip takes 84 ticks: spend the warm-rate tick budget only
                // every other tick while any troupe member is chilled.
                if (actor.StateTimer > 0 &&
                    (!NightZombieRules.IsMovingAtChilledSpeed(context.Host, actor) || (context.Tick & 1) == 0))
                    actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    if (actor.State == StateSnapping && !actor.HeadDropped &&
                        context.Host.ZombiesOnScreenCount <= _spec.DancerCueMaxOnScreen)
                        context.Cue(_spec.SummonCue);
                    if (!actor.HeadDropped)
                        SummonBackups(actor, context);
                    actor.State = StateHold;
                    actor.StateTimer = _spec.HoldTicks;
                }
                break;
            case StateHold:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    actor.State = StateDancingLeft;
                    actor.StateTimer = 0;
                }
                break;
        }

        UpdateWalkGate(actor, context);

        if (actor.State == StateDancingLeft && _summonCounter == 0 && !actor.HeadDropped &&
            NeedsMoreBackups(actor, context.Host))
            _summonCounter = Math.Max(1, _spec.RetryTicks);
    }

    private void EnterSnapping(ActorInstance actor, bool retry)
    {
        actor.State = retry ? StateSnappingRetry : StateSnapping;
        actor.StateTimer = _spec.SnapTicks;
        // Zombie::UpdateZombieDancer only calls PickRandomSpeed on the DANCING_IN -> SNAPPING
        // transition (2985), NOT on the retry WITH_LIGHT path (2967-2972). A charmed dancer's
        // mVelX=.17 (StartMindControlled) therefore remains until a StopEating reroll; do not
        // overwrite it with MoveSpeed=.45 when a retry snap starts.
        if (!retry) actor.Speed = _spec.MoveSpeed;
        actor.WalkBlocked = true;
        actor.WalkOverride = null;
        actor.WalkReverse = false;
        _summonCounter = 0;
        // PlayZombieReanim("anim_point", PLAY_ONCE_AND_HOLD, 20, 24.0f).
        actor.DancerOriginalAnimRateFps = _spec.SnapRateFps;
        if (actor.Definition.Walk is { } walk)
        {
            actor.WalkAnimation = walk.Animation;
            actor.WalkRateFps = walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
            actor.WalkFrame = 0;
            actor.WalkFrameCursor = 0f;
            actor.WalkDeltaX = 0f;
        }
    }

    private void UpdateWalkGate(ActorInstance actor, ActorContext context)
    {
        switch (actor.State)
        {
            case StateDancingIn:
                actor.WalkBlocked = false;
                actor.DancerGroupPaused = false;
                actor.WalkOverride = _spec.IntroWalk;
                actor.WalkReverse = false;
                break;
            case StateDancingLeft:
                actor.WalkOverride = null;
                actor.WalkReverse = false;
                var rhythmBlocked = NightZombieRules.DanceBlocksWalk(context.Tick,
                    _spec.DanceFrameTicks, _spec.DanceFrameCount, _spec.DanceWalkLastFrame);
                var groupBlocked = NightZombieRules.DancerGroupBlocked(context.Host, actor, actor);
                actor.WalkBlocked = rhythmBlocked || groupBlocked;
                // WalkBlocked from the troupe pause (not the arm-raise rhythm pause): the source
                // UpdateZombieWalking returns early but UpdateAnimSpeed still applies
                // mOriginalAnimRate, so anim_walk keeps looping on the spot (handled in Walker).
                actor.DancerGroupPaused = groupBlocked && !rhythmBlocked;
                // PlayZombieReanim("anim_armraise", LOOP, 10, 18.0f) records mOriginalAnimRate=18
                // at the WALK_TO_RAISE / RAISE_LEFT_* transitions on the global dance frames.
                if (rhythmBlocked)
                    actor.DancerOriginalAnimRateFps = _spec.RaiseRateFps;
                break;
            default:
                actor.WalkBlocked = true;
                actor.DancerGroupPaused = false;
                break;
        }
    }

    private void SummonBackups(ActorInstance actor, ActorContext context)
    {
        for (var i = 0; i < _spec.FollowerSlots.Count; i++)
        {
            var slot = _spec.FollowerSlots[i];
            if (slot is null)
                continue;
            if (i < actor.FollowerHandles.Length && actor.FollowerHandles[i] != 0)
            {
                var existing = context.Host.FindActor(actor.FollowerHandles[i]);
                if (existing is not null && existing.IsAlive)
                    continue;
                if (i < actor.FollowerHandles.Length)
                    actor.FollowerHandles[i] = 0;
            }
            var row = actor.Row + slot.RowOffset;
            // Board::RowCanHaveZombieType(theRow, ZOMBIE_BACKUP_DANCER) at the top of
            // SummonBackupDancer (Zombie.cpp 2815-2818): false on unsodded rows (1-1 has
            // PlayableRows=[2], so slots row-1 / row+1 fail), on pool rows (a backup cannot
            // go in the pool), etc. It returns NULL before AddZombie: no Initialize RNG
            // draws, no DancerRise particle, no GRAVESTONE_RUMBLE, the slot stays 0.
            if (!context.Host.RowCanHaveZombieType(_spec.SummonActorId, row))
            {
                if (i < actor.FollowerHandles.Length)
                    actor.FollowerHandles[i] = 0;
                continue;
            }
            // Source SummonBackupDancer(int theRow, int thePosX) truncates the float mPosX
            // arguments. Offsets are integral so only the fractional part of X is dropped.
            var x = (float)MathF.Truncate(actor.X + slot.XOffset);
            var handle = context.Host.SpawnSummonedZombie(actor, _spec.SummonActorId, row, x, slot.Slot);
            // SummonBackupDancer tail (PvZ-Portable Zombie.cpp:2838-2846): only a successful
            // AddZombie gets the DancerRise particle and GRAVESTONE_RUMBLE foley. The host
            // callback receives the new backup's real state (including its row/X).
            if (handle != 0)
            {
                if (context.Host.FindActor(handle) is { } backup)
                {
                    // SummonBackupDancer 2836: aZombie->mMindControlled = mMindControlled before
                    // the rise particle. A charmed Dancer therefore summons charmed backups.
                    backup.MindControlled = actor.MindControlled;
                    context.Host.BackupDancerSummoned(actor, backup);
                }
                context.Cue("gravestone_rumble");
            }
            if (i < actor.FollowerHandles.Length)
                actor.FollowerHandles[i] = handle;
        }
    }

    private bool NeedsMoreBackups(ActorInstance actor, IActorHost host)
    {
        for (var i = 0; i < _spec.FollowerSlots.Count; i++)
        {
            var slot = _spec.FollowerSlots[i];
            if (slot is null)
                continue;
            var handle = i < actor.FollowerHandles.Length ? actor.FollowerHandles[i] : 0;
            if (handle != 0)
            {
                var follower = host.FindActor(handle);
                if (follower is not null && follower.IsAlive)
                    continue;
            }
            var row = actor.Row + slot.RowOffset;
            // Source NeedsMoreBackupDancers (2875-2896) consults RowCanHaveZombieType only
            // for slots 0 and 1 (row-1 / row+1). An unsodded / pool neighbouring row can
            // never receive that backup, so it is skipped instead of arming the endless
            // retry snap (mSummonCounter=100 -> frame 12 -> SNAPPING_FINGERS_WITH_LIGHT).
            if (i == 0 && !host.RowCanHaveZombieType(_spec.SummonActorId, row))
                continue;
            if (i == 1 && !host.RowCanHaveZombieType(_spec.SummonActorId, row))
                continue;
            if (i != 0 && i != 1 && (row < 0 || row >= host.RowCount))
                continue;
            return true;
        }
        return false;
    }

}

/// <summary>
/// Source Zombie::UpdateZombieBackupDancer: a summoned backup starts at altitude -200 and
/// phaseCounter 150, frozen (anim rate 0); each tick mPhaseCounter decrements and altitude
/// interpolates linearly −200→0. At zero it joins the global dance rhythm (frames 0..11 walk
/// at .45, frames 12..22 arm-raise at 18 fps, no walking). No wave weight is declared here;
/// the wave allowed list / pickWeight keeps Z_10 summon-only and this component only spawns
/// through IActorHost.SpawnSummonedZombie from the dancer's data-defined slots.
/// </summary>
public sealed class BackupDancerComponent : IPreTickActorComponent
{
    public const int StateDancingLeft = 0;
    public const int StateRising = 1;
    private readonly BackupDancerDefinition _spec;

    public BackupDancerComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _spec = actor.BackupDancer ?? throw new InvalidOperationException($"{actor.Id} backupDancer component has no backupDancer data block");
    }

    public string Type => "backupDancer";
    public BackupDancerDefinition Spec => _spec;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.Variant = false;
        if (actor.IsPreview || !actor.AiEnabled)
            return;

        actor.FollowerHandles = Array.Empty<long>();
        actor.WalkOverride = null;
        actor.WalkReverse = false;
        actor.DancerOriginalAnimRateFps = 0f; // SummonBackupDancer calls SetAnimRate(0.0f)
        actor.Speed = _spec.MoveSpeed;
        actor.WalkSpeedMinOverride = _spec.MoveSpeed;
        actor.WalkSpeedMaxOverride = _spec.MoveSpeed;
        if (actor.RelatedLeaderHandle != 0)
        {
            actor.State = StateRising;
            // r90: PHASE_DANCER_RISING is a rising state with its own clip (Zombie.cpp:6125-6128).
            // Reuse the generic rising flag/clip plumbing, then apply the dancer data curve below
            // (linear -200..0 over 150 ticks; BackupDancerComponent.PreTick owns the timer).
            actor.BeginGraveRise(_spec.RiseTicks);
            actor.Altitude = _spec.RiseStartAltitude;
            actor.WalkBlocked = true;
        }
        else
        {
            actor.State = StateDancingLeft;
            actor.StateTimer = 0;
            actor.Altitude = 0f;
            actor.EndGraveRise();
        }
    }

    public void Tick(ActorInstance actor, ActorContext context) { }

    public void PreTick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled)
            return;

        // R164: no mIsMindControlled early return. StartMindControlled did the relation cleanup
        // (OnStartMindControlled) and the C++ UpdateZombieBackupDancer keeps running for a
        // charmed backup: rise timer, rhythm gate and the global dance frames are unchanged.
        if (NightZombieRules.IsImmobilized(actor))
            return;

        if (actor.State == StateRising)
        {
            if (actor.StateTimer > 0)
                actor.StateTimer--;
            var total = Math.Max(1, _spec.RiseTicks);
            var fraction = Math.Clamp(actor.StateTimer / (float)total, 0f, 1f);
            actor.Altitude = _spec.RiseStartAltitude * fraction;
            actor.WalkBlocked = true;
            if (actor.StateTimer > 0)
                return;
            actor.Altitude = 0f;
            actor.State = StateDancingLeft;
            actor.StateTimer = 0;
            actor.EndGraveRise();
            actor.Speed = _spec.MoveSpeed;
        }

        var rhythmBlocked = NightZombieRules.DanceBlocksWalk(context.Tick,
            _spec.DanceFrameTicks, _spec.DanceFrameCount, _spec.DanceWalkLastFrame);
        var blocked = rhythmBlocked;
        var groupBlocked = false;
        if (actor.RelatedLeaderHandle != 0)
        {
            var leader = context.Host.FindActor(actor.RelatedLeaderHandle);
            // R164: a mind-controlled leader is still the mRelatedZombieID leader of its old
            // backups (StartMindControlled only cleared the leader's slots); ZombieNotWalking
            // keeps consulting the leader. Do NOT orphan on the leader's charm state.
            if (leader is null || !leader.IsAlive)
            {
                // An orphaned backup keeps dancing on the global rhythm (ZombieNotWalking
                // only couples while its leader exists).
                actor.RelatedLeaderHandle = 0;
                actor.SummonSlot = -1;
            }
            else if (NightZombieRules.DancerGroupBlocked(context.Host, leader, actor))
            {
                // All dancers freeze while any member of the troupe is eating/immobilized.
                blocked = true;
                groupBlocked = true;
            }
        }
        actor.WalkBlocked = blocked;
        // Group pause (not the arm-raise rhythm pause): Walker keeps the anim_walk clock
        // looping at mOriginalAnimRate while world X is pinned.
        actor.DancerGroupPaused = groupBlocked && !rhythmBlocked;
        if (rhythmBlocked)
            actor.DancerOriginalAnimRateFps = _spec.RaiseRateFps;
        actor.WalkOverride = null;
        actor.WalkReverse = false;
    }
}
