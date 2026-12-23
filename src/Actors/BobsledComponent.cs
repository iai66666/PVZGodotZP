using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-6 Z_14 ZOMBIE_BOBSLED_TEAM. Source: PvZ-Portable Zombie.cpp 524-582 (Initialize:
/// 4-member team; leader mPosX=880, sled helm 300, mZombieRect (-50,0,275,115), altitude -10;
/// followers parent+50/100/150, altitude 9/-7/9), 2617-2698 (BobsledCrash/UpdateZombieBobsled:
/// 500-tick slide -> anim_jump boarding altitude curve; Run max(500, iceTimer); past-ice-end
/// TakeDamage(6, 8); crash 150 ticks), 4111-4255 walking, 6824-6902 (a sled team never eats),
/// 7673-7743 + 8137-8152 (helm->crash; only the lead hittable while the sled exists).
/// The generic walker is suspended while this component owns the team; it takes over again
/// as four independent ordinary walkers after the crash countdown.
/// </summary>
public sealed class BobsledComponent : IActorComponent
{
    private readonly float _slideSpeed;
    private readonly int _slideTicks;
    private readonly int _crashTicks;
    private readonly float _boardingRateFps;
    private readonly int _boardingFrames;
    private readonly int _followerCount;
    private readonly float _crashSpeedMin;
    private readonly float _crashSpeedMax;
    private readonly float _leaderBodyLeft;
    private readonly float _leaderBodyWidth;
    private bool _teamSpawned;

    public BobsledComponent(ComponentDefinition definition)
    {
        _slideSpeed = definition.GetFloat("slideSpeed", 0.6f);
        _slideTicks = Math.Max(0, definition.GetInt("slideTicks", 500));
        _crashTicks = Math.Max(0, definition.GetInt("crashTicks", 150));
        _boardingRateFps = definition.GetFloat("boardingRateFps", 20f);
        _boardingFrames = Math.Max(1, definition.GetInt("boardingFrames", 24));
        _followerCount = Math.Clamp(definition.GetInt("followers", 3), 0, 3);
        _crashSpeedMin = definition.GetFloat("crashSpeedMin", 0.23f);
        _crashSpeedMax = definition.GetFloat("crashSpeedMax", 0.37f);
        _leaderBodyLeft = definition.GetFloat("leaderBodyLeft", -50f);
        _leaderBodyWidth = definition.GetFloat("leaderBodyWidth", 275f);
    }

    public string Type => "bobsled";
    public bool TeamSpawned => _teamSpawned;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        var follower = actor.RelatedLeaderHandle != 0;
        actor.BobsledSlot = follower ? actor.SummonSlot + 1 : 0;
        actor.BobsledLeaderHandle = follower ? actor.RelatedLeaderHandle : 0;
        actor.BobsledState = (int)BobsledPhase.Sliding;
        actor.BobsledPhaseCounter = _slideTicks;
        actor.BobsledAnimTicks = 0;
        actor.BobsledCrashAnimTime = 0f;
        actor.BobsledReleaseWalkPending = false;
        actor.BobsledFollower0 = 0;
        actor.BobsledFollower1 = 0;
        actor.BobsledFollower2 = 0;
        actor.ComponentOwnsWalk = true;
        actor.Speed = _slideSpeed;
        actor.WalkAnimation = string.Empty;
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
        if (follower)
        {
            // Only the lead zombie owns the sled helm (mHelmType=HELM_BOBSLED, mHelmHealth=300);
            // followers keep mHelmHealth 0 (ZombieInitialize 528-563). The data-declared armor
            // block applies to every instance, so clear it for followers here.
            actor.HelmetHealth = 0;
            actor.HelmetMaxHealth = 0;
            actor.HelmetType = 0;
            actor.Phase = ActorPhase.SledRiding;
            // Zombie.cpp 539-554: slot 1 -> +9, slot 2 -> -7, slot 3 -> +9.
            actor.Altitude = actor.BobsledSlot switch { 1 => 9f, 2 => -7f, _ => 9f };
        }
        else
        {
            actor.Phase = ActorPhase.Walking;
            actor.Altitude = -10f;
            // Effective GetZombieRect while the sled exists is the wide lead rect.
            actor.SetBodySpanOverride(_leaderBodyLeft, _leaderBodyWidth);
        }
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive) return;
        // r118 GOTY Zombie::UpdatePlaying 4649: IsImmobilizied() skips UpdateActions, so the
        // whole bobsled state machine (phase counter, boarding curve, crash countdown, ice
        // refresh and past-ice-end damage) is skipped while an ice trap is active. (A sled team
        // with its sled cannot be chilled by CanBeChilled; this is the frozen-phase guard for
        // the post-crash / defensive states.)
        if (actor.IceTrapTicks > 0) return;
        // TakeHelmDamage -> DropHelm(BOBSLED) -> BobsledCrash: HelmetHealth just reached 0.
        if (actor.BobsledSlot == 0 && actor.BobsledOnSled && actor.HelmetHealth <= 0)
        {
            CrashTeam(actor, context);
        }
        switch ((BobsledPhase)actor.BobsledState)
        {
            case BobsledPhase.Sliding: TickSliding(actor, context); break;
            case BobsledPhase.Boarding: TickBoarding(actor, context); break;
            case BobsledPhase.Crashing: TickCrashing(actor, context); break;
        }
    }

    private void TickSliding(ActorInstance actor, ActorContext context)
    {
        if (actor.BobsledSlot == 0) EnsureTeam(actor, context);
        if (actor.BobsledPhaseCounter > 0) actor.BobsledPhaseCounter--;
        if (actor.BobsledPhaseCounter == 0)
        {
            // UpdateZombieBobsled 2667-2674: PHASE_BOBSLED_BOARDING + anim_jump 20fps.
            actor.BobsledState = (int)BobsledPhase.Boarding;
            actor.BobsledAnimTicks = 0;
        }
        MoveAndIce(actor, context);
    }

    private void TickBoarding(ActorInstance actor, ActorContext context)
    {
        // UpdateZombieBobsled 2680-2691: aCounter = mAnimTime*50; altitude curves over 0..50.
        actor.BobsledAnimTicks++;
        var animTime = actor.BobsledAnimTicks * _boardingRateFps * 0.01f / _boardingFrames;
        var aCounter = Math.Clamp(animTime * 50f, 0f, 50f);
        var startAltitude = actor.BobsledSlot is 1 or 3 ? 8f : -9f;
        actor.Altitude = startAltitude + (18f - startAltitude) * (aCounter / 50f);
        MoveAndIce(actor, context);
    }

    private void MoveAndIce(ActorInstance actor, ActorContext context)
    {
        // UpdateZombieWalking 4119-4133: IsBobsledTeamWithSled() uses aSpeed=mVelX, no chill;
        // 4147-4154: IsWalkingBackwards (mind control first line) -> mPosX += aSpeed else -=.
        var direction = ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f;
        actor.X -= actor.Speed * direction;
        actor.WalkDeltaX = -actor.Speed * direction;
        // UpdateZombieBobsled 2693: mIceTimer[row] = max(500, mIceTimer[row]).
        context.Host.EnsureIceTimerAtLeast(actor.Row, 500);
        // 2694-2697: the lead takes TakeDamage(6, 8U) once past the ice start. 8 is
        // DAMAGE_DOESNT_CAUSE_FLASH (bit 3), NOT the Spikeweed DAMAGE_SPIKE bit (32). r116 3-6
        // passed Spike here; corrected in 3-7 so Spike flags exist only on Spikeweed hits.
        if (actor.BobsledSlot == 0 && actor.X + 10f < context.Host.IceMinXAtRow(actor.Row))
        {
            ActorSimulation.ApplyDamage(actor, 6, DamageKind.Normal, context.Host, DamageFlags.DoesntCauseFlash);
        }
    }

    private void EnsureTeam(ActorInstance leader, ActorContext context)
    {
        if (_teamSpawned) return;
        _teamSpawned = true;
        var handles = new long[3];
        for (var i = 0; i < _followerCount; i++)
        {
            var x = leader.X + (i + 1) * 50f;
            handles[i] = context.Host.SpawnSummonedZombie(leader, leader.ActorId.Value, leader.Row, x, i);
        }
        leader.BobsledFollower0 = handles[0];
        leader.BobsledFollower1 = handles[1];
        leader.BobsledFollower2 = handles[2];
        leader.BobsledLeaderHandle = 0;
    }

    /// <summary>Zombie::BobsledCrash (Zombie.cpp 2617-2643): every member becomes
    /// PHASE_BOBSLED_CRASHING for 150 ticks, altitude 0, Y at the row baseline; StartWalkAnim(0)
    /// rolls PickRandomSpeed + Rand(2) for the leader, then each follower in slot order.</summary>
    private void CrashTeam(ActorInstance leader, ActorContext context)
    {
        leader.BobsledState = (int)BobsledPhase.Crashing;
        // The same Tick falls through to TickCrashing and decrements once, so start at +1 to
        // give the source 150 updates after the crash tick (Zombie.cpp 2622, 2647-2664).
        leader.BobsledPhaseCounter = _crashTicks + 1;
        leader.Altitude = 0f;
        leader.Phase = ActorPhase.SledCrashing;
        leader.Speed = RollSpeed(context.Host.Rng);
        _ = context.Host.Rng.NextBelow(2);
        leader.WalkAnimation = leader.Definition.CrashWalk?.Animation ?? "anim_walk";
        leader.WalkFrame = 0;
        leader.WalkFrameCursor = 0f;
        leader.WalkDeltaX = 0f;
        // r122 BobsledCrash 2621-2642: StartWalkAnim(0) gives the leader anim_walk with the
        // current speed's _ground rate; each follower copies that mAnimRate and replaces its
        // mAnimTime with RandRangeFloat(0,1) AT CRASH START (not after the crash countdown).
        leader.WalkRateFps = leader.Definition.CrashWalk?.AnimRateFps(leader.Speed, leader.WalkAnimation) ?? 0f;
        var handles = new[] { leader.BobsledFollower0, leader.BobsledFollower1, leader.BobsledFollower2 };
        foreach (var handle in handles)
        {
            if (handle == 0) continue;
            var follower = context.Host.FindActor(handle);
            if (follower is null) continue;
            follower.BobsledState = (int)BobsledPhase.Crashing;
            follower.BobsledPhaseCounter = _crashTicks + 1;
            follower.Altitude = 0f;
            // Zombie.cpp:2631: follower mPosY = follower->GetPosYBasedOnRow(mRow), using its own X.
            follower.Y = context.Host.GetZombieRowY(follower.X, follower.Row);
            follower.Phase = ActorPhase.SledCrashing;
            // StartWalkAnim(0): PickRandomSpeed then Rand(2) for every follower, then
            // mVelX = leader.mVelX (the drawn follower speed is overwritten),
            // mAnimTime = RandRangeFloat(0,1), mAnimRate = leader mAnimRate.
            _ = RollSpeed(context.Host.Rng);
            _ = context.Host.Rng.NextBelow(2);
            follower.Speed = leader.Speed;
            follower.BobsledCrashAnimTime = (float)context.Host.Rng.NextFloatRange(1f);
            follower.WalkAnimation = follower.Definition.CrashWalk?.Animation ?? "anim_walk";
            SeedCrashCursor(follower, follower.BobsledCrashAnimTime);
            follower.WalkDeltaX = 0f;
            follower.WalkRateFps = leader.WalkRateFps;
        }
        leader.ClearBodySpanOverride();
    }

    /// <summary>r122 BobsledCrash follower mAnimTime=RandRangeFloat(0,1): REANIM_LOOP frame time
    /// position = mAnimTime*(FrameCount-1), stored as WalkFrame/WalkFrameCursor.</summary>
    private static void SeedCrashCursor(ActorInstance actor, float animTime)
    {
        if (actor.Definition.CrashWalk is not { } walk)
            return;
        var span = Math.Max(1, walk.FrameCount - 1);
        var position = Math.Clamp(animTime, 0f, 0.999999f) * span;
        var frame = Math.Clamp((int)MathF.Floor(position), 0, Math.Max(0, walk.FrameCount - 2));
        actor.WalkFrame = frame;
        actor.WalkFrameCursor = position - frame;
    }

    /// <summary>r122 Reanimation::Update for the crashing member: mAnimTime += rate*.01/frameCount,
    /// loop over (frameCount-1) intervals. World X movement stays the IsBobsledTeamWithSled
    /// mVelX branch (TickCrashing), so only the reanim cursor is advanced here.</summary>
    private static void AdvanceCrashCursor(ActorInstance actor)
    {
        if (actor.Definition.CrashWalk is not { } walk || actor.WalkRateFps <= 0f)
            return;
        var span = Math.Max(1, walk.FrameCount - 1);
        var position = actor.WalkLocalFrame + actor.WalkRateFps / 100f * (span / (float)walk.FrameCount);
        while (position >= span) position -= span;
        while (position < 0f) position += span;
        var before = Math.Clamp((int)MathF.Floor(position), 0, walk.FrameCount - 2);
        actor.WalkFrame = before;
        actor.WalkFrameCursor = position - before;
    }

    private void TickCrashing(ActorInstance actor, ActorContext context)
    {
        if (actor.BobsledPhaseCounter > 0) actor.BobsledPhaseCounter--;
        if (actor.BobsledPhaseCounter > 0)
        {
            // UpdateZombieWalking runs later in the same source tick while the sled still
            // exists: IsBobsledTeamWithSled() selects mVelX (leader speed shared by the team);
            // IsWalkingBackwards (mind control) uses mPosX += aSpeed, else -= (4147-4154).
            var direction = ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f;
            actor.X -= actor.Speed * direction;
            actor.WalkDeltaX = -actor.Speed * direction;
            // r122: end-of-tick UpdateReanim for anim_walk (crash tick and every crashing tick).
            AdvanceCrashCursor(actor);
            return;
        }
        // UpdateZombieBobsled 2647-2664: counter 0 -> PHASE_ZOMBIE_NORMAL. Only the leader
        // clears the relations; each follower then PickRandomSpeed() (the leader last).
        if (actor.BobsledSlot == 0)
        {
            var handles = new[] { actor.BobsledFollower0, actor.BobsledFollower1, actor.BobsledFollower2 };
            foreach (var handle in handles)
            {
                if (handle == 0) continue;
                var follower = context.Host.FindActor(handle);
                if (follower is null) continue;
                follower.BobsledLeaderHandle = 0;
                follower.BobsledSlot = -1;
                follower.BobsledState = (int)BobsledPhase.Walkers;
                follower.Phase = ActorPhase.Walking;
                follower.ComponentOwnsWalk = false;
                follower.Speed = RollSpeed(context.Host.Rng);
                InstallCrashWalk(follower, context);
            }
            actor.BobsledFollower0 = 0;
            actor.BobsledFollower1 = 0;
            actor.BobsledFollower2 = 0;
            actor.BobsledSlot = -1;
            actor.BobsledState = (int)BobsledPhase.Walkers;
            actor.Phase = ActorPhase.Walking;
            actor.ComponentOwnsWalk = false;
            actor.Speed = RollSpeed(context.Host.Rng);
            InstallCrashWalk(actor, context);
            actor.BobsledReleaseWalkPending = true;
        }
    }

    /// <summary>r122 A-10: after the crash countdown the Walker continues the SAME anim_walk
    /// cursor that already ran during the 150 crashing ticks (seeded at crash start). Only
    /// the data-declared CrashWalk override, GaitDriven and the new speed's rate are installed;</summary>
    private static void InstallCrashWalk(ActorInstance actor, ActorContext context)
    {
        if (actor.Definition.CrashWalk is not { } walk)
            return;
        actor.WalkOverride = walk;
        actor.GaitDriven = true;
        actor.WalkAnimation = walk.Animation;
        actor.WalkRateFps = walk.AnimRateFps(actor.Speed, walk.Animation);
        _ = context;
    }

    private float RollSpeed(Mt19937 rng) =>
        _crashSpeedMin + (float)rng.NextFloatRange(Math.Max(0f, _crashSpeedMax - _crashSpeedMin));
}
