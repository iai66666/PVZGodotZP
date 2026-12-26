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
    /// <summary>R163 last reason the active spit ball left play (left/jalapeno/iceshroom/bossdeath).</summary>
    public string FireballDestructionReason { get; private set; } = string.Empty;
    public int PhaseTicks => _phaseTicks;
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
        BossMode=0; SummonCounter=500; HeadCounter=5000; StompCounter=0; BungeeCounter=0; _phaseTicks=0; _fired=false; _reported=false;
        _bungees.Clear(); FireballActive=false; FireballX=-999f; FireRow=-1; FireballDestructionReason=string.Empty;
    }
    public void PreTick(ActorInstance actor, ActorContext context) { _=context; actor.ComponentOwnsWalk=true; }
    private void GoIdle(ActorInstance actor, ActorContext context)
    { actor.State=Idle; _phaseTicks=0; _fired=false; _idleWait=context.Rng.NextRange(100,201); }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.State==Defeated || _reported) return;
        // Zombie.cpp 10263-10439: only Idle, HEAD_IDLE_BEFORE_SPIT and HEAD_IDLE_AFTER_SPIT
        // check mBodyHealth==1 and start death. HEAD_SPIT does NOT: a lethal hit there floors
        // HP at 1 and waits for the clip to finish. IceTrap stops this component (including
        // _phaseTicks) before the switch, so freezing keeps the boss locked at 1 HP in the
        // spit clip; on thawing it completes -> HEAD_IDLE_AFTER_SPIT -> Die() next tick.
        if (actor.Health<=1 && actor.State is Idle or HeadIdleBefore or HeadIdleAfter)
        { Die(actor,context); return; }
        UpdateFireball(actor,context);
        if (actor.Immobilized) return;
        if (SummonCounter>0) SummonCounter--; if (HeadCounter>0) HeadCounter--; if (StompCounter>0) StompCounter--; if (BungeeCounter>0) BungeeCounter--;
        _phaseTicks++;
        switch (actor.State)
        {
            case Enter:
                if (_phaseTicks>=160) GoIdle(actor,context);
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
                if (StompCounter==0 && AnyStompRow(actor,context)) { StompAttack(actor,context); return; }
                if (BungeeCounter==0) { if (context.Rng.NextBelow(4)==0) RvAttack(actor,context); else BungeeAttack(actor,context); return; }
                if (HeadCounter==0) { actor.State=HeadEnter; _phaseTicks=0; _fired=false; return; }
                if (SummonCounter==0) { SpawnAttack(actor,context); return; }
                _idleWait=context.Rng.NextRange(100,201); return;
            case Spawning:
                if (!_fired && _phaseTicks>=105) { _fired=true; SpawnContact(actor,context); }
                if (_phaseTicks>=175) GoIdle(actor,context);
                return;
            case Stomping:
                var trigger=TargetRow>=2?143:130;
                if (!_fired && _phaseTicks>=trigger) { _fired=true; StompContact(actor,context); }
                if (_phaseTicks>=260) GoIdle(actor,context);
                return;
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
                if (anyRising || remaining==0) { actor.State=BungeesLeave; _phaseTicks=0; _fired=false; }
                return;
            case BungeesLeave:
                if (_phaseTicks>=150) GoIdle(actor,context);
                return;
            case DropRv:
                if (!_fired && _phaseTicks>=208) { _fired=true; RvLanding(actor,context); }
                if (_phaseTicks>=320) GoIdle(actor,context);
                return;
            case HeadEnter:
                if (_phaseTicks>=475) { actor.State=HeadIdleBefore; _phaseTicks=0; _fired=false; }
                return;
            case HeadIdleBefore:
                if (actor.Health<=1) { Die(actor,context); return; }
                // R163: Tick increments _phaseTicks at the top. The old `_phaseTicks--<=0`
                // after that ++ kept the counter at 500 forever (501<=0 false -> post-- 500),
                // so HeadSpit (and therefore the boss fireball) was unreachable. Original
                // Zombie.cpp 4347-4350 decrements mPhaseCounter every tick and UpdateBoss
                // 10394-10405 spits when the 500-tick counter reaches 0.
                if (_phaseTicks>=500) { FireRow=context.Rng.NextBelow(5); IsFireBall=context.Rng.NextBelow(2)==0; actor.State=HeadSpit; _phaseTicks=0; _fired=false; }
                return;
            case HeadSpit:
                if (!_fired && _phaseTicks>=142) { _fired=true; FireballX=455f; FireballActive=true; FireballDestructionReason=string.Empty; }
                if (_phaseTicks>=338) { actor.State=HeadIdleAfter; _phaseTicks=0; }
                return;
            case HeadIdleAfter:
                if (actor.Health<=1) { Die(actor,context); return; }
                // R163: same ++ / post-- deadlock as HeadIdleBefore; original 300-tick wait (10424-10438).
                if (_phaseTicks>=300) { actor.State=HeadLeave; _phaseTicks=0; _fired=false; }
                return;
            case HeadLeave:
                if (_phaseTicks>=375) GoIdle(actor,context);
                return;
        }
    }
    private void Die(ActorInstance actor, ActorContext context)
    {
        if (_reported) return; _reported=true; actor.State=Defeated;
        if(FireballActive) FireballDestructionReason="bossdeath";
        FireballActive=false; actor.ComponentOwnsWalk=false;
        // Zombie::PlayDeathAnim 8929-8933 clears IceTrap before anim_death; doing it here
        // also lets the death clip play instead of remaining in the frozen hold branch.
        actor.RemoveColdEffects();
        context.Host.BossDefeated(actor);
    }
    public bool AnyStompRow(ActorInstance actor, ActorContext context)
    {
        for (var r=0;r<=3;r++) foreach(var p in context.Host.PlantInstances)
            if (p.IsPlant && p.IsAlive && !PlantStackRules.IsNotOnGround(p) && p.Row>=r && p.Row<=r+1 && PlantStackRules.CellColumn(p)>=5) return true;
        return false;
    }
    private void StompAttack(ActorInstance actor, ActorContext context)
    {
        actor.State=Stomping; _phaseTicks=0; _fired=false; StompCounter=context.Rng.NextRange(5500,6501);
        var rows=new List<int>(); for(var r=0;r<=3;r++){foreach(var p in context.Host.PlantInstances) if(p.IsPlant&&p.IsAlive&&!PlantStackRules.IsNotOnGround(p)&&p.Row>=r&&p.Row<=r+1&&PlantStackRules.CellColumn(p)>=5){rows.Add(r);break;}}
        if(rows.Count==0) return; TargetRow=rows[context.Rng.NextBelow(rows.Count)];
    }
    private void StompContact(ActorInstance actor, ActorContext context)
    {
        foreach(var p in context.Host.PlantInstances) if(p.IsPlant&&p.IsAlive&&!PlantStackRules.IsNotOnGround(p)&&p.Row>=TargetRow&&p.Row<=TargetRow+1&&PlantStackRules.CellColumn(p)>=5) context.Host.SquishPlantsInCellRequest(actor,PlantStackRules.CellColumn(p),p.Row);
        context.Cue("thump"); context.ScreenShake(1,4,8);
    }
    private void RvAttack(ActorInstance actor, ActorContext context)
    {
        actor.State=DropRv; _phaseTicks=0; _fired=false; TargetRow=context.Rng.NextRange(0,4); TargetCol=context.Rng.NextRange(0,3);
    }
    private void RvLanding(ActorInstance actor, ActorContext context)
    {
        for(var r=TargetRow;r<=TargetRow+1;r++) for(var c=TargetCol;c<=TargetCol+2;c++) context.Host.SquishPlantsInCellRequest(actor,c,r);
        context.ScreenShake(1,2,6); SummonCounter=500; HeadCounter=5000; if(BossMode>=1) StompCounter=4000; if(BossMode>=2) BungeeCounter=6500;
    }
    private void SpawnAttack(ActorInstance actor, ActorContext context)
    {
        actor.State=Spawning; _phaseTicks=0; _fired=false;
        SummonCounter = context.Rng.NextRange(150,251) + (BossMode==0?300:BossMode==1?200:0);
        // R163 Zombie.cpp 9813: mTargetRow = mBoard->PickRowForNewZombie(ZOMBIE_NORMAL).
        // The shared WaveRowPicker applies the mower-loss weights (0.01 on a lost row while
        // the boss level's mCurrentWave stays 0) and the smooth last/second counters; it
        // consumes one 31-bit RandFloat instead of RandRangeInt's modulo draw.
        TargetRow=context.Host.PickRowForNewZombie("Z_01");
    }
    private void SpawnContact(ActorInstance actor, ActorContext context)
    {
        var age=context.Host.Tick;
        var id=age<3500?"Z_01":age<8000?"Z_02":age<12500?"Z_03":context.Rng.NextBelow(2)==0?"Z_24":"Z_02";
        if(TargetRow==0&&id=="Z_24") id="Z_03";
        var h=context.Host.SpawnSummonedZombie(actor,id,TargetRow,600f,0);
        var z=context.Host.FindActor(h); if(z is not null){z.X=600f; z.Y=context.Host.GetZombieRowY(600f,TargetRow);}
    }
    private void BungeeAttack(ActorInstance actor, ActorContext context)
    {
        actor.State=BungeesEnter; _phaseTicks=0; _fired=false; BungeeCounter=context.Rng.NextRange(4000,5001); TargetCol=context.Rng.NextRange(0,3); _bungees.Clear();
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
        context.Cue("boing");
    }
    private void UpdateFireball(ActorInstance actor, ActorContext context)
    {
        if(!FireballActive) return;
        FireballX-=4f; var col=BoardGeometry.PixelToGridX((int)MathF.Floor(FireballX+75f));
        // Zombie.cpp 10150 SquishAllInSquare(ATTACKTYPE_DRIVE_OVER): ordinary plants squish;
        // live Spikeweed/Spikerock survive; awake ashes and armed mines run DoSpecial.
        if(col>=0&&col<BoardGeometry.Columns) context.Host.SquishPlantsInCellRequest(actor,col,FireRow,0,driveOver:true);
        // R163 Zombie.cpp 10152-10161: mower sweep after SquishAllInSquare. Gate inside the
        // host: !dead, not already MOWER_SQUISHED, same mFireballRow, aPosX < mPosX < aPosX+50.
        // LawnMower::SquishMower does NOT write mWaveRowGotLawnMowered (only StartMower does).
        context.Host.BossFireballMowerRequest(actor, FireRow, FireballX);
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
