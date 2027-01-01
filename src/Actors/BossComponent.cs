using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>W5 M10 Z_26 Zomboss mainline state machine (Zombie.cpp 9712-10496).
/// Phases 78 enter,79 idle,80 spawning,81 stomping,82 bungees enter,83 bungees drop,
/// 84 bungees leave,85 drop RV,86 head enter,87 head idle before spit,88 head idle after spit,
/// 89 head spit,90 head leave,91 defeated. Damage index: health &lt; 80% ->1, &lt;50% ->2.
/// On entering mode1 immediately bungees; mode2 immediately RV. Idle rotates
/// stomp/bungees-or-RV/head spit/summon attacks with source cooldowns. Head spit creates a
/// fire or ice ball moving left and squishing plants in its row (drive-over).
/// Boss death kills nothing itself; host.BossDefeated handles other zombies/awards.</summary>
public sealed class BossComponent : IActorComponent, IPreTickActorComponent
{
    public const int Enter=78, Idle=79, Spawning=80, Stomping=81, BungeesEnter=82, BungeesDrop=83,
        BungeesLeave=84, DropRv=85, HeadEnter=86, HeadIdleBefore=87, HeadIdleAfter=88, HeadSpit=89,
        HeadLeave=90, Defeated=91;
    private bool _fired; private bool _reported; private int _phaseTicks; private int _idleWait;
    // v1.0.14 original timed-event / intro / damage presentation bookkeeping.
    private bool _introThump1, _introThump2, _headEnterCuePlayed, _spitEffectFired;
    private bool _headLeaveSlowCleared, _headLeaveThumpMid, _headLeaveThumpLate;
    private int _observedHealth;
    private bool _bossDeathStarted;
    private readonly bool[] _deathEventFired = new bool[13];
    private bool _deathFlagStarted;
    private int _deathFlagStartTick;
    public int DamageVisualIndex { get; private set; }
    /// <summary>1051 Zombie::CanBeFrozen 8066-8084: boss is freezable ONLY in HEAD_IDLE_BEFORE,
    /// HEAD_IDLE_AFTER and HEAD_SPIT; HEAD_ENTER/HEAD_LEAVE and all other phases return false.
    /// (Their old animTime checks both fall through to the phase whitelist.)</summary>
    public static bool CanBeFrozen(ActorInstance zombie) => zombie.IsBossZombie && zombie.State is HeadIdleBefore or HeadIdleAfter or HeadSpit;

    public bool DeathFlagStarted => _deathFlagStarted;
    /// <summary>increment per HeadSpit .37 effect event; presentation spawns the jaw fire/ice puff.</summary>
    /// <summary>v1.0.17 D/E: normalized body Reanimation mAnimTime as actually presented;
    /// BungeeCord top-clip fade reads the boss body mAnimTime like source 5785, not raw ticks.</summary>
    public float BodyAnimTime { get; set; }
    public int SpitEffectSerial { get; private set; }
    // v1.0.17 B: source 1051 HeadSpit events use the body Reanimation mAnimTime
    // (ShouldTriggerTimedEvent .37/.42, mLoopCount>0), whose mAnimRate is halved by
    // UpdateAnimSpeed while ChilledCounter>0 (PlayZombieReanim→ApplyAnimRate). Normalized
    // 0..1+ clock; -1 lazily takes the entry tick update (see Tick HeadSpit).
    private double _headSpitAnimTime = -1.0;
    /// <summary>v1.0.14 ApplyBossSmokeParticles state: true after damage idx2 / 1-10 threshold /
    /// HeadEnter .37 while idx2; false at normal HeadLeave end/death-retract end.</summary>
    public bool BossSmokeEnabled { get; private set; }
    public int DeathFlagElapsedTicks => _deathFlagStarted ? _phaseTicks - _deathFlagStartTick : 0;
    private readonly List<long> _bungees=new();
    public int BossMode { get; private set; }
    public int SummonCounter { get; private set; }
    public int HeadCounter { get; private set; }
    public int StompCounter { get; private set; }
    public int BungeeCounter { get; private set; }
    public int TargetRow { get; private set; }
    public int TargetCol { get; private set; }
    public int FireRow { get; private set; }
    public bool IsFireBall { get; private set; }
    public bool FireballActive { get; private set; }
    public float FireballX { get; private set; }
    /// <summary>R164: ticks since BossHeadSpitContact created the ball (0 on creation). Drives
    /// anim_form 16f@16fps for 100 ticks, then anim_role loop 2fps; freezes never pause it.
    /// Original UpdateBossFireball runs before the mIceTrapCounter gate.</summary>
    public int FireballAgeTicks { get; private set; }
    /// <summary>R163 last reason the active spit ball left play (left/jalapeno/iceshroom/bossdeath).</summary>
    public string FireballDestructionReason { get; private set; } = string.Empty;
    public int PhaseTicks => _phaseTicks;
    // 1051 anim_head_attack_1..4 = 40 frames, attack_5 = 43 frames, all at 12fps. Contact fires
    // at normalized time 0.42 (ShouldTriggerTimedEvent), finish at mLoopCount>0 (animTime>=1).
    public static int HeadSpitFrameCountForRow(int row) => row >= 4 ? 43 : 40;
    public static int HeadSpitContactTicksForRow(int row) =>
        (int)MathF.Ceiling(0.42f * HeadSpitFrameCountForRow(row) * 100f / 12f);
    public static int HeadSpitFinishTicksForRow(int row) =>
        (int)MathF.Ceiling(HeadSpitFrameCountForRow(row) * 100f / 12f);
    public int HeadSpitContactTicks => HeadSpitContactTicksForRow(FireRow);
    private static int ClipTriggerTicks(float eventTime, int frames, float rate) =>
        (int)MathF.Ceiling(eventTime * frames * 100f / rate);
    private static int ClipFinishTicks(int frames, float rate) =>
        (int)MathF.Ceiling(frames * 100f / rate);
    public BossComponent(ComponentDefinition definition, ActorDefinition actor) { _=definition; _=actor; }
    public string Type => "boss";
    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _=context; actor.X=700f; actor.State=Enter; actor.Phase=ActorPhase.Walking; actor.HasObject=false; actor.ComponentOwnsWalk=true;
        // R162 B: Zombie.cpp 691-695 puts the boss at mPosX=0 with mZombieRect=(700,80,90,430).
        // This port keeps its hit coordinate as State.X=700 (the reanim -700 offset restores the
        // source draw origin), so the same world-space body is [700,790] = [0,90] local here.
        // Without the override ZombieBodySpan.From added bodyLeft 700 once more -> [1400,1490],
        // where no projectile/target query could ever reach the boss.
        if (actor.Definition.Melee is { } melee)
        {
            actor.SetBodySpanOverride(melee.BodyLeft - actor.X, melee.BodyWidth);
            // R162 B follow-up (lead audit P1): the original boss body rect is the absolute
            // mZombieRect y=80..510 (mPosY=0; Zombie.cpp:691-694). This port's State.Y is the
            // row baseline (50/150/250 or roof 210), so GetZombieRect's Y+mBodyTop would put
            // the top 210+ px too low for Gloom/AreaDamage/star angle. Make this INSTANCE's
            // BodyTopOffset = 80 - State.Y => Y + offset = 80, height stays 430; never alter
            // the shared definitions of ordinary zombies.
            actor.BodyTopOffset = melee.BodyTop - actor.Y;
        }
        // Zombie.cpp 145-147/612-625: constructor counters -1 for stomp/bungee; BossInitialize
        // sets ONLY SummonCounter=500, HeadCounter=5000. Setting the first two to 0 was R163
        // causing immediate RV/bungee rolls on Idle/at StartPlaying; original first action is
        // a summon after 500 battle ticks (unless a damage-index transition changes mode).
        BossMode=0; SummonCounter=500; HeadCounter=5000; StompCounter=-1; BungeeCounter=-1; _phaseTicks=0; _fired=false; _reported=false;
        _introThump1=false; _introThump2=false; _headEnterCuePlayed=false; _spitEffectFired=false;
        _headLeaveSlowCleared=false; _headLeaveThumpMid=false; _headLeaveThumpLate=false;
        _observedHealth=actor.Health; DamageVisualIndex=0;
        _bossDeathStarted=false; Array.Clear(_deathEventFired,0,_deathEventFired.Length); _deathFlagStarted=false; _deathFlagStartTick=0; SpitEffectSerial=0; BossSmokeEnabled=false; _headSpitAnimTime=-1.0;
        _bungees.Clear(); FireballActive=false; FireballX=-999f; FireRow=-1; FireballAgeTicks=0; FireballDestructionReason=string.Empty;
    }
    public void PreTick(ActorInstance actor, ActorContext context) { _=context; actor.ComponentOwnsWalk=true; }
    private void GoIdle(ActorInstance actor, ActorContext context)
    { actor.State=Idle; _phaseTicks=0; _fired=false; _idleWait=context.Rng.NextRange(100,201); }
    /// <summary>1051 Zombie::UpdateBoss 10224-10232: in SCENE_LEVEL_INTRO the boss stays in
    /// PHASE_BOSS_ENTER for the whole cutscene. Only anim_enter timed events .24/.79 play
    /// FOLEY_THUMP + ShakeBoard(1,4); NO cooldown decrement, NO phase transition, NO attacks.
    /// PlayBossEnter fires at tick 13050 and StartPlaying at 18880 (5.83s later).</summary>
    private void TickBossIntro(ActorInstance actor, ActorContext context)
    {
        if (actor.State != Enter) return;
        _phaseTicks++;
        if (!_introThump1 && _phaseTicks >= 80)
        {
            _introThump1 = true;
            context.Cue("thump");
            context.ScreenShake(1, 4, 12);
        }
        if (!_introThump2 && _phaseTicks >= 264)
        {
            _introThump2 = true;
            context.Cue("thump");
            context.ScreenShake(1, 4, 12);
        }
    }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.State==Defeated) { TickBossDeath(actor,context); return; }
        if (_reported) return;
        if (!context.Host.BattlePhaseActive) { TickBossIntro(actor,context); return; }
        UpdateDamageState(actor,context);
        // Zombie.cpp 10263-10439: Idle HP=1 plays anim_death directly. HEAD_IDLE_BEFORE/AFTER
        // call BossStartDeath instead: anim_head_leave at 24fps (45f -> 188 ticks), then
        // BossPlayIdle -> Idle HP=1 -> PlayDeathAnim/anim_death. HEAD_SPIT does NOT die: it
        // holds at1 HP until the clip completes. IceTrap stops this component (including
        // _phaseTicks) before the switch, so freezing locks the boss in the spit clip.
        if (actor.Health<=1 && actor.State==Idle)
        { Die(actor,context); return; }
        UpdateFireball(actor,context);
        if (actor.Immobilized)
        {
            // 1051 UpdateBoss 10236-10469 still reaches the phase switch while frozen. The
            // timed/loop events cannot fire (body mAnimTime stopped, mPhaseCounter not
            // decremented), except BossStartDeath from the two HEAD_IDLE phases on HP==1
            // (10409-10412 / 10441-10444). Do that while frozen, matching the source.
            if (actor.Health<=1 && actor.State is HeadIdleBefore or HeadIdleAfter) BeginDeathRetract(actor,context);
            return;
        }
        if (SummonCounter>0) SummonCounter--; if (HeadCounter>0) HeadCounter--; if (StompCounter>0) StompCounter--; if (BungeeCounter>0) BungeeCounter--;
        if (actor.State==Enter) { GoIdle(actor,context); return; }
        _phaseTicks++;
        switch (actor.State)
        {
            case Enter:
                return;
            case Idle:
                if (actor.Health<=1) { Die(actor,context); return; }
                if (_idleWait>0) { _idleWait--; return; }
                var idx = actor.Health < actor.MaxHealth/2 ? 2 : actor.Health < actor.MaxHealth*4/5 ? 1 : 0;
                if (idx!=BossMode)
                {
                    BossMode=idx;
                    if (BossMode==1) BungeeAttack(actor,context); else if (BossMode==2) RvAttack(actor,context);
                    return;
                }
                if (StompCounter==0) { StompAttack(actor,context); return; }
                if (BungeeCounter==0)
                {
                    if (context.Rng.NextBelow(4)==0)
                    {
                        // Zombie.cpp 10301-10306: rare branch refreshes bungee cooldown BEFORE RV.
                        BungeeCounter=context.Rng.NextRange(4000,5001);
                        RvAttack(actor,context);
                    }
                    else BungeeAttack(actor,context);
                    return;
                }
                if (HeadCounter==0)
                {
                    HeadCounter=context.Rng.NextRange(4000,5001);
                    actor.State=HeadEnter; _phaseTicks=0; _fired=false; _headEnterCuePlayed=false;
                    context.Cue("hydraulic_short");
                    return;
                }
                if (SummonCounter==0) { SpawnAttack(actor,context); return; }
                _idleWait=context.Rng.NextRange(100,201); return;
            case Spawning:
            {
                // BossSpawnAttack: anim_spawn_1(row0)=22f, spawn_2..5(rows1..4)=21f @12fps.
                var sf = TargetRow == 0 ? 22 : 21;
                if (!_fired && _phaseTicks >= ClipTriggerTicks(0.6f, sf, 12f)) { _fired=true; SpawnContact(actor,context); }
                if (_phaseTicks >= ClipFinishTicks(sf, 12f)) GoIdle(actor,context);
                return;
            }
            case Stomping:
            {
                // anim_stomp_1/2=31f (rows0/1), anim_stomp_3/4=29f (rows2/3) @12fps.
                // Trigger .5 for targetRow<2 else .55; finish at mLoopCount>0.
                var stf = TargetRow >= 2 ? 29 : 31;
                var trigger = ClipTriggerTicks(TargetRow >= 2 ? 0.55f : 0.5f, stf, 12f);
                if (!_fired && _phaseTicks>=trigger) { _fired=true; StompContact(actor,context); }
                if (_phaseTicks>=ClipFinishTicks(stf, 12f)) GoIdle(actor,context);
                return;
            }
            case BungeesEnter:
                if (!_fired && _phaseTicks>=84) { _fired=true; SpawnBungees(actor,context); actor.State=BungeesDrop; _phaseTicks=0; }
                return;
            case BungeesDrop:
                var anyRising=false; var remaining=0;
                foreach (var h in _bungees)
                {
                    var z=context.Host.FindActor(h);
                    if (z is null || !z.IsAlive || z.Phase is ActorPhase.Dying or ActorPhase.Dead) continue;
                    if (z.BungeePhase==BungeeComponent.Rising) { anyRising=true; break; }
                    remaining++;
                }
                if (anyRising || remaining==0)
                {
                    // 1051 BossBungeeLeave 9947-9954: buttered followers DieWithLoot as the arm leaves.
                    foreach (var h in _bungees)
                    {
                        var z=context.Host.FindActor(h);
                        if (z is not null && z.IsAlive && z.ButteredCounter>0) z.DieWithLoot();
                    }
                    actor.State=BungeesLeave; _phaseTicks=0; _fired=false;
                }
                return;
            case BungeesLeave:
                // anim_bungee_1_leave 18f @18fps = 100 ticks.
                if (_phaseTicks>=ClipFinishTicks(18, 18f)) GoIdle(actor,context);
                return;
            case DropRv:
            {
                // anim_RV_1 38f @16fps; landing event 0.65, finish mLoopCount>0.
                if (!_fired && _phaseTicks>=ClipTriggerTicks(0.65f, 38, 16f)) { _fired=true; RvLanding(actor,context); }
                if (_phaseTicks>=ClipFinishTicks(38, 16f)) GoIdle(actor,context);
                return;
            }
            case HeadEnter:
                if (DamageVisualIndex==2 && _phaseTicks>=ClipTriggerTicks(0.37f,57,12f)) BossSmokeEnabled=true;
                if (!_headEnterCuePlayed && _phaseTicks>=ClipTriggerTicks(0.55f,57,12f))
                { _headEnterCuePlayed=true; context.Cue("hydraulic"); }
                if (_phaseTicks>=475) { actor.State=HeadIdleBefore; _phaseTicks=0; _fired=false; }
                return;
            case HeadIdleBefore:
                if (actor.Health<=1) { BeginDeathRetract(actor,context); return; }
                // R163: Tick increments _phaseTicks at the top. The old `_phaseTicks--<=0`
                // after that ++ kept the counter at 500 forever (501<=0 false -> post-- 500),
                // so HeadSpit (and therefore the boss fireball) was unreachable. Original
                // Zombie.cpp 4347-4350 decrements mPhaseCounter every tick and UpdateBoss
                // 10394-10405 spits when the 500-tick counter reaches 0.
                if (_phaseTicks>=500)
                {
                    FireRow=context.Rng.NextBelow(5); IsFireBall=context.Rng.NextBelow(2)==0; actor.State=HeadSpit; _phaseTicks=0; _fired=false; _spitEffectFired=false;
                    // PlayZombieReanim(anim_head_attack_N,12) resets mAnimTime then UpdateAnimSpeed;
                    // UpdateReanim at end of this same tick performs the first update at the
                    // chilled rate (12*.5=6 when ChilledCounter>0).
                    _headSpitAnimTime=0.01 * (actor.ChilledTicks>0 ? 6.0 : 12.0) / HeadSpitFrameCountForRow(FireRow);
                }
                return;
            case HeadSpit:
            {
                // v1.0.17 B: 1051 UpdateBoss 10418-10437 checks the BODY Reanimation mAnimTime
                // through ShouldTriggerTimedEvent(.37/.42) and mLoopCount>0. PlayZombieReanim
                // 2864-2876 calls UpdateAnimSpeed 6563-6616 / ApplyAnimRate 6553-6559: while
                // ChilledCounter>0 the body mAnimRate is multiplied by .5 (12→6 fps), so the
                // mouth animation and BOTH spit events/finish take twice as many ticks. Old code
                // compared raw ticks to unchilled thresholds -> ball released before jaw contact.
                // Advance this normalized clock exactly like Reanimation::Update 407-438:
                // mAnimTime += .01*mAnimRate/mFrameCount; chilled uses effective 6 fps. If
                // ChilledCounter clears mid-clip next ticks use 12 again from accumulated value.
                var hsFrames=HeadSpitFrameCountForRow(FireRow);
                var hsRate=actor.ChilledTicks>0?6.0:12.0;
                if(_headSpitAnimTime<0.0) _headSpitAnimTime=0.01*hsRate/hsFrames * Math.Max(1, _phaseTicks); // direct-state probe seed: PhaseTicks already top-incremented
                if (!_spitEffectFired && _headSpitAnimTime>=0.37)
                { _spitEffectFired=true; SpitEffectSerial++; context.Cue("boss_boulder_attack"); }
                if (!_fired && _headSpitAnimTime>=0.42)
                {
                    _fired=true; FireballX=455f; FireballActive=true; FireballAgeTicks=0;
                    FireballDestructionReason=string.Empty;
                    context.Cue("hydraulic_short");
                }
                if (_headSpitAnimTime>=1.0)
                {
                    actor.State=HeadIdleAfter; _phaseTicks=0; _headSpitAnimTime=-1.0;
                    return;
                }
                _headSpitAnimTime += 0.01*hsRate/hsFrames;
                return;
            }
            case HeadIdleAfter:
                if (actor.Health<=1) { BeginDeathRetract(actor,context); return; }
                if (_phaseTicks>=300) { EnterHeadLeave(actor); }
                return;
            case HeadLeave:
                RunHeadLeaveEvents(actor,context);
                if (actor.Health<=1)
                {
                    if (_phaseTicks>=ClipFinishTicks(45, 24f)) { BossSmokeEnabled=false; Die(actor,context); }
                    return;
                }
                if (_phaseTicks>=375) { BossSmokeEnabled=false; GoIdle(actor,context); }
                return;
        }
    }
    /// <summary>Zombie.cpp 10208-10218 BossStartDeath: phase HEAD_LEAVE at 24fps and BossDie
    /// (ball destroyed, cold cleared). While retracting the boss is not yet Defeated; the
    /// actual death animation starts after this clip, matching the source Idle HP=1 path.</summary>
    private void EnterHeadLeave(ActorInstance actor)
    {
        actor.State=HeadLeave; _phaseTicks=0; _fired=false; _spitEffectFired=false;
        _headLeaveSlowCleared=false; _headLeaveThumpMid=false; _headLeaveThumpLate=false;
    }
    /// <summary>1051 HeadLeave timed events 10451-10468: .23 clears chill (normal leave), .48/.80
    /// FOLEY_THUMP. Rate is 24fps for BossStartDeath retract, 12fps for normal head leave.</summary>
    private void RunHeadLeaveEvents(ActorInstance actor, ActorContext context)
    {
        var rate=actor.Health<=1?24f:12f;
        if(!_headLeaveSlowCleared && _phaseTicks>=ClipTriggerTicks(0.23f,45,rate))
        { _headLeaveSlowCleared=true; actor.ChilledTicks=0; }
        if(!_headLeaveThumpMid && _phaseTicks>=ClipTriggerTicks(0.48f,45,rate))
        { _headLeaveThumpMid=true; context.Cue("thump"); }
        if(!_headLeaveThumpLate && _phaseTicks>=ClipTriggerTicks(0.80f,45,rate))
        { _headLeaveThumpLate=true; context.Cue("thump"); }
    }
    /// <summary>1051 BossStartDeath 10208-10218: 24fps head-leave retract, BossExplosion sample,
    /// FOLEY_GARGANTUDEATH and BossDie. Actual anim_death runs after the retract finishes.</summary>
    private void BeginDeathRetract(ActorInstance actor, ActorContext context)
    {
        EnterHeadLeave(actor);
        if(FireballActive) FireballDestructionReason="bossdeath";
        FireballActive=false; actor.RemoveColdEffects();
        context.ReportParticle("boss_explosion",700f,150f,400000);
        context.PlaySample("bossexplosion.ogg");
        context.Cue("gargantuadeath");
        EnsureBossDeathStarted(actor,context); // 1051 BossDie at BossStartDeath (wipe/fade NOW)
    }
    private void EnsureBossDeathStarted(ActorInstance actor, ActorContext context)
    {
        if(_bossDeathStarted) return;
        _bossDeathStarted=true;
        context.Host.BossDeathStarted(actor);
    }
    /// <summary>1051 PlayDeathAnim 8973-8980: boss aDeathAnimRate=18 and BossDie. State=Defeated
    /// now means DYING anim_death plays (PhaseTicks clock); reward/OnBossDefeated is deferred to
    /// mLoopCount>0/DropLoot after 107f@18fps (~594 ticks), not granted at the start.</summary>
    private void Die(ActorInstance actor, ActorContext context)
    {
        if (actor.State==Defeated) return;
        actor.State=Defeated; _phaseTicks=0; _fired=false; _spitEffectFired=false;
        if(FireballActive) FireballDestructionReason="bossdeath";
        FireballActive=false; actor.ComponentOwnsWalk=false;
        // Zombie::PlayDeathAnim 8929-8933 clears IceTrap before anim_death; doing it here
        // also lets the death clip play instead of remaining in the frozen hold branch.
        actor.RemoveColdEffects();
        EnsureBossDeathStarted(actor,context); // Idle HP1: PlayDeathAnim calls BossDie directly
    }
    /// <summary>1051 UpdateDeath 9184-9228 boss-specific anim_death timeline (107f@18fps):
    /// 13 explosions at .10/.12/.15/.19/.20/.26/.30/.40/.42/.50/.58/.61/.71 consume two
    /// RandRangeFloat draws and play FOLEY_BOSS_EXPLOSION_SMALL; .93 Shake(1,2)+explosion+thump;
    /// .99 driver anim_flag@30 then loop; loopCount>0=DropLoot→host award (after 595 ticks).</summary>
    private void TickBossDeath(ActorInstance actor, ActorContext context)
    {
        if(_phaseTicks<int.MaxValue-1) _phaseTicks++;
        if(_reported) return;
        const int frames=107; const float rate=18f;
        double[] times={0.10,0.12,0.15,0.19,0.20,0.26,0.30,0.40,0.42,0.50,0.58,0.61,0.71};
        for(var i=0;i<times.Length;i++)
        {
            if(_deathEventFired[i] || _phaseTicks<ClipTriggerTicks((float)times[i],frames,rate)) continue;
            _deathEventFired[i]=true;
            var ex=600f+(float)context.Rng.NextFloatRange(150f);
            var ey=50f+(float)context.Rng.NextFloatRange(250f);
            context.ReportParticle("boss_explosion",ex,ey,400000);
            context.Cue("boss_explosion_small");
        }
        var t93=ClipTriggerTicks(0.93f,frames,rate);
        var t99=ClipTriggerTicks(0.99f,frames,rate);
        if(_phaseTicks==t93) { context.ScreenShake(1,2,12); context.Cue("boss_explosion_small"); context.Cue("thump"); }
        if(!_deathFlagStarted && _phaseTicks>=t99) { _deathFlagStarted=true; _deathFlagStartTick=_phaseTicks; }
        if(_phaseTicks>=ClipFinishTicks(frames,rate))
        {
            // anim_death loopCount>0 → DropLoot (award begins now, not on PlayDeathAnim entry).
            _reported=true; context.Host.BossDefeated(actor);
        }
    }
    /// <summary>1051 TakeBodyDamage 7866-7900 boss damage visuals. Image override selection is
    /// exposed by DamageVisualIndex and applied in presentation; threshold 1/10 crossing plays
    /// FOLEY_BOSS_EXPLOSION_SMALL (explosion.ogg pitch2). All other hits also play shield_hit
    /// in source; hit-by-hit dispatch lives in ActorInstance damage, not in this tick poll.</summary>
    private void UpdateDamageState(ActorInstance actor, ActorContext context)
    {
        while(actor.PendingBossShieldHitCues>0)
        {
            actor.PendingBossShieldHitCues--;
            context.Cue("shield_hit");
        }
        var max=Math.Max(1,actor.MaxHealth); var hp=actor.Health;
        var prevIndex=DamageVisualIndex;
        DamageVisualIndex = hp < max/2 ? 2 : hp < max*4/5 ? 1 : 0;
        if(DamageVisualIndex<2) BossSmokeEnabled=false; // only synthetic/test heal; boss never heals in source
        if(prevIndex!=2 && DamageVisualIndex==2) BossSmokeEnabled=true; // TakeBodyDamage 7891
        var threshold=max/10;
        if(_observedHealth>=threshold && hp<threshold)
        {
            context.ReportParticle("boss_explosion",770f,260f,400000);
            context.Cue("boss_explosion_small");
            BossSmokeEnabled=true; // TakeBodyDamage 7899
        }
        _observedHealth=hp;
    }
    public bool AnyStompRow(ActorInstance actor, ActorContext context)
    {
        for (var r=0;r<=3;r++) foreach(var p in context.Host.PlantInstances)
            if (p.IsPlant && p.IsAlive && !PlantStackRules.IsNotOnGround(p) && p.Row>=r && p.Row<=r+1 && PlantStackRules.CellColumn(p)>=5) return true;
        return false;
    }
    private void StompAttack(ActorInstance actor, ActorContext context)
    {
        actor.RemoveColdEffects();
        actor.State=Stomping; _phaseTicks=0; _fired=false; StompCounter=context.Rng.NextRange(5500,6501);
        var rows=new List<int>(); for(var r=0;r<=3;r++){foreach(var p in context.Host.PlantInstances) if(p.IsPlant&&p.IsAlive&&!PlantStackRules.IsNotOnGround(p)&&p.Row>=r&&p.Row<=r+1&&PlantStackRules.CellColumn(p)>=5){rows.Add(r);break;}}
        if(rows.Count==0) return; TargetRow=rows[context.Rng.NextBelow(rows.Count)];
        context.Cue("hydraulic_short");
    }
    private void StompContact(ActorInstance actor, ActorContext context)
    {
        foreach(var p in context.Host.PlantInstances) if(p.IsPlant&&p.IsAlive&&p.Row>=TargetRow&&p.Row<=TargetRow+1&&PlantStackRules.CellColumn(p)>=5) context.Host.SquishPlantsInCellRequest(actor,PlantStackRules.CellColumn(p),p.Row);
        context.Cue("thump"); context.ScreenShake(1,4,12);
    }
    private void RvAttack(ActorInstance actor, ActorContext context)
    {
        actor.RemoveColdEffects();
        actor.State=DropRv; _phaseTicks=0; _fired=false; TargetRow=context.Rng.NextRange(0,4); TargetCol=context.Rng.NextRange(0,3);
        context.Cue("hydraulic_short");
    }
    private void RvLanding(ActorInstance actor, ActorContext context)
    {
        for(var r=TargetRow;r<=TargetRow+1;r++) for(var c=TargetCol;c<=TargetCol+2;c++) context.Host.SquishPlantsInCellRequest(actor,c,r);
        context.ScreenShake(1,2,12); context.PlaySample("RVthrow.ogg"); SummonCounter=500; HeadCounter=5000; if(BossMode>=1) StompCounter=4000; if(BossMode>=2) BungeeCounter=6500;
    }
    private void SpawnAttack(ActorInstance actor, ActorContext context)
    {
        actor.RemoveColdEffects();
        actor.State=Spawning; _phaseTicks=0; _fired=false;
        SummonCounter = context.Rng.NextRange(150,251) + (BossMode==0?300:BossMode==1?200:0);
        // R163 Zombie.cpp 9813: mTargetRow = mBoard->PickRowForNewZombie(ZOMBIE_NORMAL).
        // The shared WaveRowPicker applies the mower-loss weights (0.01 on a lost row while
        // the boss level's mCurrentWave stays 0) and the smooth last/second counters; it
        // consumes one 31-bit RandFloat instead of RandRangeInt's modulo draw.
        TargetRow=context.Host.PickRowForNewZombie("Z_01");
        context.Cue("hydraulic_short");
    }
    private void SpawnContact(ActorInstance actor, ActorContext context)
    {
        // 1051 BossSpawnContact 9821-9843: mZombieAge is time since THIS Zombie spawned
        // (includes the intro; ActorSimulation.AgeTicks increments like Zombie::Update 4202).
        // R163 used global Host.Tick here, producing late-game types on the first summon.
        var age=actor.AgeTicks;
        string id;
        if(age<3500) id="Z_01";
        else if(age<8000) id="Z_02";
        else if(age<12500) id="Z_03";
        else
        {
            // gBossZombieList 56-68 in order. TargetRow0 excludes the trailing Gargantuar.
            var list=new[]{"Z_02","Z_03","Z_08","Z_05","Z_16","Z_22","Z_13","Z_23","Z_19","Z_06","Z_07","Z_24"};
            var count=list.Length-(TargetRow==0?1:0);
            id=list[context.Rng.NextBelow(count)];
        }
        var h=context.Host.SpawnSummonedZombie(actor,id,TargetRow,600f,0);
        // v1.2.2: 1051 BossSpawnContact 9821-9846 keeps the summoned zombie's Initialize Y
        // (GetPosYBasedOnRow with its type offset: gBossZombieList includes Pogo Z_19 = -16).
        // Overwriting Y here must re-apply the summoned actor's RowYOffset.
        var z=context.Host.FindActor(h); if(z is not null){z.X=600f; z.Y=context.Host.GetZombieRowY(600f,TargetRow)+z.RowYOffset;}
    }
    private void BungeeAttack(ActorInstance actor, ActorContext context)
    {
        actor.RemoveColdEffects();
        actor.State=BungeesEnter; _phaseTicks=0; _fired=false; BungeeCounter=context.Rng.NextRange(4000,5001); TargetCol=context.Rng.NextRange(0,3); _bungees.Clear();
        context.Cue("hydraulic_short");
        context.Cue("bungee_scream");
    }
    private void SpawnBungees(ActorInstance actor, ActorContext context)
    {
        for(var i=0;i<3;i++)
        {
            var col=Math.Min(8,TargetCol+i);
            var h=context.Host.SpawnSummonedZombie(actor,"Z_21",0,680f+i*15f,i); _bungees.Add(h);
            if(h==0) continue;
            var z=context.Host.FindActor(h); if(z is not null)
            {
                // Zombie.cpp 9937-9947 BossBungeeSpawn: after the normal Bungee Initialize pick,
                // pick again restricted to mTargetCol+i so targetCol/row/X/Y stay one cell; then
                // mAltitude = mPosY - 30. (Prior code overwrote only BungeeTargetCol, leaving the
                // all-column pick row and the 680+i*15/row-0 X/Y from SpawnSummonedZombie.)
                BungeeComponent.PickBungeeZombieTarget(z, context, col); z.Altitude=z.Y-30f;
            }
        }
    }
    private void UpdateFireball(ActorInstance actor, ActorContext context)
    {
        if(!FireballActive) return;
        FireballAgeTicks++;
        // R164 1051 Zombie.cpp 10147-10151: mOverlayMatrix.m02 -= GetTrackVelocity("_ground")
        // (deltaX * 0.01 * mAnimRate). Form @16fps is stationary (the authored _ground x
        // keys are blank there); role @2fps moves ~0.37px/tick. R163 used fixed -4px/tick.
        FireballX -= BossBallGroundTrack.TickSpeed(IsFireBall, FireballAgeTicks);
        var col=BoardGeometry.PixelToGridX((int)MathF.Floor(FireballX+75f));
        // Zombie.cpp 10150 SquishAllInSquare(ATTACKTYPE_DRIVE_OVER): ordinary plants squish;
        // live Spikeweed/Spikerock survive; awake ashes and armed mines run DoSpecial.
        if(col>=0&&col<BoardGeometry.Columns) context.Host.SquishPlantsInCellRequest(actor,col,FireRow,0,driveOver:true);
        // R163 Zombie.cpp 10152-10161: mower sweep after SquishAllInSquare. Gate inside the
        // host: !dead, not already MOWER_SQUISHED, same mFireballRow, aPosX < mPosX < aPosX+50.
        // LawnMower::SquishMower does NOT write mWaveRowGotLawnMowered (only StartMower does).
        context.Host.BossFireballMowerRequest(actor, FireRow, FireballX);
        // 1051 UpdateBossFireball 10179-10200: only after anim_role became LOOP (age>=102)
        // every tick draws Rand(10); on 0: two RandRangeFloat draws place a trail system.
        if(FireballActive && FireballAgeTicks>=102 && context.Rng.NextBelow(10)==0)
        {
            var tx=FireballX+100f+(float)context.Rng.NextFloatRange(20f);
            var ty=context.Host.GetBoardPosYBasedOnRow(tx-40f,FireRow)+90f-50f+(float)context.Rng.NextFloatRange(50f);
            var tz=RowBandZ.At(FireRow,RowBandZ.GraveOffset+6);
            context.ReportParticle(IsFireBall?"fireball_trail":"iceball_trail",tx,ty,tz);
        }
        if(FireballX<-180f) { FireballActive=false; FireballDestructionReason="left"; }
    }

    /// <summary>R163 Zombie.cpp 10466-10494: when another boss death clears the board, every
    /// live zombie calls DieWithLoot; a second ZOMBIE_BOSS runs BossDie and destroys its own
    /// in-flight ball. The host calls this just before DieNoLoot so the second component
    /// cannot keep reporting an active ball or re-enter BossDefeated.</summary>
    public void ClearOnBossBoardWipe()
    {
        if(FireballActive) FireballDestructionReason="bossclear";
        FireballActive=false; _reported=true; _fired=true;
    }

    /// <summary>R163 Zombie.cpp 10035-10051 BossDestroyIceballInRow: only an active ICE ball
    /// in the burning row is destroyed. CherryBomb/Doom never call BurnRow, so they cannot
    /// remove either ball.</summary>
    public bool DestroyIceballByJalapeno(int row)
    {
        if(!FireballActive || IsFireBall || FireRow!=row) return false;
        FireballActive=false; FireballDestructionReason="jalapeno"; return true;
    }

    /// <summary>R163 Zombie.cpp 10053-10073 BossDestroyFireball: Plant::IceZombies calls this
    /// after HitIceTrap on every zombie. Only the active FIRE ball is destroyed, not row-gated.
    /// Jalapeno and other ashes do not destroy the fire ball.</summary>
    public bool DestroyFireballByIceShroom()
    {
        if(!FireballActive || !IsFireBall) return false;
        FireballActive=false; FireballDestructionReason="iceshroom"; return true;
    }
}
