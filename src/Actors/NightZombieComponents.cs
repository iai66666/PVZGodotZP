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

    /// <summary>Frozen by Ice-shroom (IceTrapTicks): the original skips phase timers and movement while immobilized.</summary>
    public static bool IsImmobilized(ActorInstance actor) => actor.IceTrapTicks > 0;

    /// <summary>
    /// Source ZombieNotWalking DANCER/BACKUP branch: the whole troupe stands while the leader
    /// or any live follower is eating or immobilized. Uses the host's board-order zombie list
    /// (bridge: includes pending summoned actors); bare hosts still get the leader/self checks.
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
        var list = host.ZombieInstances;
        if (list is null)
            return false;
        for (var i = 0; i < list.Count; i++)
        {
            var zombie = list[i];
            if (zombie is null || !zombie.IsAlive || !zombie.IsZombie)
                continue;
            if (!ReferenceEquals(zombie, leader) && zombie.RelatedLeaderHandle != leader.Handle)
                continue;
            if (zombie.Phase == ActorPhase.Attacking || IsImmobilized(zombie))
                return true;
        }
        return false;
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

        if (NightZombieRules.IsMindControlled(actor))
        {
            ReleaseFollowers(actor, context);
            _summonCounter = 0;
            var leavingSpecialPhase = actor.State != StateDancingLeft || actor.WalkOverride is not null ||
                (actor.Definition.Walk is { } normalWalk &&
                 !string.Equals(actor.WalkAnimation, normalWalk.Animation, StringComparison.Ordinal));
            actor.State = StateDancingLeft;
            actor.StateTimer = 0;
            actor.WalkBlocked = false;
            actor.WalkOverride = null;
            actor.WalkReverse = false;
            if (leavingSpecialPhase && actor.Definition.Walk is { } walk)
            {
                // Charm during moonwalk/snap: drop the intro gait; StartMindControlled already
                // set Speed=.17 and the Walker's mind-controlled branch drives the reverse walk.
                actor.WalkAnimation = walk.Animation;
                actor.WalkFrame = 0;
                actor.WalkFrameCursor = 0f;
                actor.WalkDeltaX = 0f;
                actor.WalkRateFps = walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
            }
            return;
        }

        if (NightZombieRules.IsImmobilized(actor))
            return;
        // Source UpdateZombieDancer starts with "if (mIsEating) return;": the retry/snap
        // state machine is paused while the dancer is chewing a plant (the walker owns eating).
        if (actor.Phase == ActorPhase.Attacking)
            return;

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
                if (actor.StateTimer > 0)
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
        actor.Speed = _spec.MoveSpeed;
        actor.WalkBlocked = true;
        actor.WalkOverride = null;
        actor.WalkReverse = false;
        _summonCounter = 0;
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
                actor.WalkOverride = _spec.IntroWalk;
                actor.WalkReverse = false;
                break;
            case StateDancingLeft:
                actor.WalkOverride = null;
                actor.WalkReverse = false;
                actor.WalkBlocked = NightZombieRules.DanceBlocksWalk(context.Tick,
                    _spec.DanceFrameTicks, _spec.DanceFrameCount, _spec.DanceWalkLastFrame) ||
                    NightZombieRules.DancerGroupBlocked(context.Host, actor, actor);
                break;
            default:
                actor.WalkBlocked = true;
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
            if (row < 0 || row >= context.Host.RowCount)
                continue;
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
                    context.Host.BackupDancerSummoned(actor, backup);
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
            if (slot.RowOffset != 0 && (row < 0 || row >= host.RowCount))
                continue; // RowCanHaveZombieType false for an off-board neighbouring row
            return true;
        }
        return false;
    }

    private static void ReleaseFollowers(ActorInstance actor, ActorContext context)
    {
        if (actor.FollowerHandles is null)
            return;
        for (var i = 0; i < actor.FollowerHandles.Length; i++)
        {
            var handle = actor.FollowerHandles[i];
            if (handle == 0)
                continue;
            var follower = context.Host.FindActor(handle);
            if (follower is not null && follower.RelatedLeaderHandle == actor.Handle)
            {
                follower.RelatedLeaderHandle = 0;
                follower.SummonSlot = -1;
            }
            actor.FollowerHandles[i] = 0;
        }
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

        if (NightZombieRules.IsMindControlled(actor))
        {
            // StartMindControlled clears mRelatedZombieID on a backup dancer.
            actor.RelatedLeaderHandle = 0;
            actor.SummonSlot = -1;
            if (actor.State == StateRising)
            {
                actor.State = StateDancingLeft;
                actor.StateTimer = 0;
                actor.Altitude = 0f;
                actor.EndGraveRise();
            }
            actor.WalkBlocked = false;
            actor.WalkOverride = null;
            actor.WalkReverse = false;
            return;
        }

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

        var blocked = NightZombieRules.DanceBlocksWalk(context.Tick,
            _spec.DanceFrameTicks, _spec.DanceFrameCount, _spec.DanceWalkLastFrame);
        if (actor.RelatedLeaderHandle != 0)
        {
            var leader = context.Host.FindActor(actor.RelatedLeaderHandle);
            if (leader is null || !leader.IsAlive || NightZombieRules.IsMindControlled(leader))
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
            }
        }
        actor.WalkBlocked = blocked;
        actor.WalkOverride = null;
        actor.WalkReverse = false;
    }
}
