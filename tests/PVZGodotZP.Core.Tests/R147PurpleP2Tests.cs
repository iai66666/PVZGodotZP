using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>R147 P2 Cattail/GoldMagnet contracts + pure homing/placement calculations +
/// deterministic GoldMagnet five-slot state machine against IActorHost defaults.</summary>
public class R147PurpleP2Tests
{
    private static readonly ActorCatalog Cat = ActorCatalog.LoadEmbedded();
    private static void Step(NullActorHost host, ActorInstance actor){host.Advance();ActorSimulation.Step(actor,host);}

    [Fact]
    public void P2Data_IsImplemented_CattailLilyPadUpgrade_GoldMagnetFromMagnet_OnlyP3RemainsDataOnly()
    {
        var cat=Cat; var c=cat.Get("P_44"); var g=cat.Get("P_46");
        Assert.Equal(ActorImplementationStatus.Implemented,c.Status);
        Assert.Equal(ActorImplementationStatus.Implemented,g.Status);
        Assert.Equal("CATTAIL",c.LegacyId); Assert.Equal("CATTAIL_SPIKE",c.Projectile);
        Assert.Equal("Cattail",c.Reanim!.Body); Assert.Null(c.Shadow); Assert.Null(c.Attachment);
        Assert.Equal("LILY_PAD",c.Placement!.UpgradeFrom); Assert.True(c.Placement.UpgradesUnderPlant);
        Assert.True(c.Placement.RequiresWater); Assert.False(c.Placement.IsAquaticBase);
        Assert.True(c.Placement.HostsPumpkinWithoutLilypad);
        var sh=c.FindComponent("shooter")!; Assert.Equal(50, c.Shoot!.Counter); Assert.Equal(30f,c.Shoot.Rate);
        Assert.Equal(new[]{19},sh.GetIntList("shotCounters")); Assert.Equal(50,sh.GetInt("extraLaunchCounter",0));
        Assert.Equal(new[]{31},sh.GetIntList("shotCounters").Select(v=>c.Shoot.Counter-v));
        Assert.Equal(20f,c.Shoot.OriginX); Assert.Equal(-3f,c.Shoot.OriginY);
        Assert.Equal("GOLD_MAGNET",g.LegacyId); Assert.False(g.Nocturnal); Assert.Null(g.PlantSleep);
        Assert.Equal("GoldMagnet",g.Reanim!.Body); Assert.NotNull(g.Shadow); Assert.Equal(51f,g.Shadow!.OffsetY);
        Assert.Equal("MAGNET_SHROOM",g.Placement!.UpgradeFrom); Assert.False(g.Placement.InheritSleepOnUpgrade);
        var gc=g.FindComponent("goldMagnet")!; Assert.Equal(5,gc.GetInt("maxItems",0)); Assert.Equal(12,gc.GetInt("suckRateFps",0));
        Assert.Equal(31,gc.GetInt("suckAnimationFrames",0)); Assert.Equal(0.4f,gc.GetFloat("timedEventProgress",0)); Assert.Equal(0.5f,gc.GetFloat("aboutToSuckProgress",0)); Assert.False(gc.TryGet("timedEventTicks",out _));
        Assert.Equal(200,gc.GetInt("chargeMinTicks",0)); Assert.Equal(300,gc.GetInt("chargeMaxTicks",0)); Assert.Equal(14f,gc.GetFloat("idleRateFps",0));
        Assert.True(Cat.Get("P_43").Placement!.InheritSleepOnUpgrade); // Gloom-only sleep inheritance correction
        Assert.Equal(ActorImplementationStatus.Implemented,cat.Get("P_48").Status);
        Assert.Equal(ActorImplementationStatus.Implemented,cat.Get("P_49").Status);
        Assert.Equal(49,cat.Plants.Count(p=>p.Status==ActorImplementationStatus.Implemented));
        Assert.Equal(16,cat.ProjectileDefinitions.Count);
    }

    [Fact]
    public void CattailPlacement_AcceptsOnlyMatchingWaterUnderPlant_AndRejectsOtherCases()
    {
        // signature end: upgradeFrom, normalLegacy, upgradesUnder, underLegacy
        Assert.True(PlantPlacementRules.CanPlant(true,true,false,false,false,true,false,false,false,false,
            "LILY_PAD","",true,"LILY_PAD"));
        Assert.False(PlantPlacementRules.CanPlant(true,true,false,false,false,true,false,false,false,false,
            "LILY_PAD","",true,"SUNFLOWER"));
        Assert.False(PlantPlacementRules.CanPlant(false,true,false,false,false,true,false,false,false,false,
            "LILY_PAD","",true,"LILY_PAD"));
        Assert.False(PlantPlacementRules.CanPlant(true,true,false,false,false,false,false,false,false,false,
            "LILY_PAD","",true,""));
        Assert.False(PlantPlacementRules.CanPlant(true,true,false,false,false,true,false,true,false,false,
            "LILY_PAD","LILY_PAD",true,"LILY_PAD"));
        // ordinary R146 normal-slot upgrade remains unchanged
        Assert.True(PlantPlacementRules.CanPlant(false,false,false,false,false,false,false,true,false,false,
            "REPEATER","REPEATER"));
    }

    [Fact]
    public void CattailSpike_Data_IsHomingRange11Damage20Speed2_AndSharedCactusImageRect()
    {
        var p=Cat.GetProjectile("CATTAIL_SPIKE");
        Assert.Equal(ProjectileMotionKind.Homing,p.Motion); Assert.Equal(ProjectileFamily.Spike,p.Family);
        Assert.Equal(20,p.Damage); Assert.Equal(2f,p.Speed); Assert.Equal(11,(int)p.RangeFlags);
        Assert.Equal("images/ProjectileCactus.png",p.Image); Assert.Equal(new[]{"throw"},p.FireCues);
        var cactus=Cat.GetProjectile("SPIKE"); Assert.Equal(ProjectileMotionKind.Straight,cactus.Motion);
        Assert.Equal(3.33f,cactus.Speed); Assert.Equal(1,(int)cactus.RangeFlags); // Cactus untouched
        var d=new ProjectileDefinition{Id="T",Motion=ProjectileMotionKind.Homing,Family=ProjectileFamily.Spike,Damage=20,Speed=2,RangeFlags=(DamageRangeFlags)11};
        var h=new HomingSpikeProjectile(1,d,100,200,2,2f,20,250,false,(DamageRangeFlags)11,77,new TerrainKind[1]{TerrainKind.Day}[0],5){};
        Assert.Same(typeof(HomingSpikeProjectile),BattleProjectile.Create(2,d,100,200,2,2f,20,250,false,p.RangeFlags,targetHandle:77).GetType());
        h.SetTargetCenter(300,100);h.AdvanceMotion();
        Assert.True(h.Y<200f && h.X>100f); Assert.Equal(2f,MathF.Sqrt(h.VelocityX*h.VelocityX+h.VelocityY*h.VelocityY),3);
        Assert.Equal(-MathF.Atan2(h.VelocityY,h.VelocityX),h.RotationRadians,4); // source stored value
        Assert.Equal(MathF.Atan2(h.VelocityY,h.VelocityX),h.DrawRotationRadians,4); // R156 screen draw: right texture + y-down clockwise positive
        var vx=h.VelocityX;var vy=h.VelocityY;h.ClearTarget();h.AdvanceMotion();
        Assert.Equal(vx,h.VelocityX,3);Assert.Equal(vy,h.VelocityY,3); // dead target: no steering/retarget
        // vertical target-only rect is strict: top<Y<top+115; horizontal uses SPIKE [-25,+40].
        var hy=h.Y;
        Assert.False(h.OverlapsLockedTarget(100,hy,0,0,ZombieBodySpan.Default)); // Y == top => no
        Assert.False(h.OverlapsLockedTarget(100,hy-115f,0,0,ZombieBodySpan.Default)); // Y == bottom => no
        Assert.True(h.OverlapsLockedTarget(100,hy-1f,0,0,ZombieBodySpan.Default));
        Assert.False(h.OverlapsLockedTarget(400,hy-1f,0,0,ZombieBodySpan.Default)); // not horizontally overlapping
    }

    [Fact]
    public void CattailSpike_DrawRotation_PointsAlongVelocity_RightUpDown_AndBalloonTarget()
    {
        var d=Cat.GetProjectile("CATTAIL_SPIKE");
        // Right: initial velX=2,velY=0 -> DrawRotation 0 (texture ProjectileCactus.png points right).
        var right=new HomingSpikeProjectile(1,d,100,200,2,2f,20,250f,false,(DamageRangeFlags)11,77,TerrainKind.Day,5);
        right.AdvanceMotion();
        Assert.Equal(0f,right.DrawRotationRadians,4);
        Assert.Equal(2f,right.VelocityX,3); Assert.Equal(0f,right.VelocityY,3);
        // Up toward a flying Balloon target above the spike: velocity converges upward, screen angle -> -PI/2.
        var up=new HomingSpikeProjectile(2,d,100,220,2,2f,20,250f,false,(DamageRangeFlags)11,77,TerrainKind.Day,5);
        up.SetTargetCenter(100f,40f);
        var upTicks=0; while (up.VelocityY > -1.9f && upTicks++ < 120) up.AdvanceMotion();
        Assert.True(up.VelocityY < -1.9f, $"vy={up.VelocityY} vx={up.VelocityX} ticks={upTicks}");
        Assert.True(up.DrawRotationRadians < -1.0f && up.DrawRotationRadians >= -1.6f, $"up draw={up.DrawRotationRadians}");
        Assert.Equal(MathF.Atan2(up.VelocityY,up.VelocityX),up.DrawRotationRadians,4);
        // Down: target below -> screen angle -> +PI/2 (old sign drew it upward = reversed).
        var down=new HomingSpikeProjectile(3,d,100,200,2,2f,20,250f,false,(DamageRangeFlags)11,77,TerrainKind.Day,5);
        down.SetTargetCenter(100f,400f);
        var downTicks=0; while (down.VelocityY < 1.9f && downTicks++ < 120) down.AdvanceMotion();
        Assert.True(down.VelocityY > 1.9f, $"vy={down.VelocityY} vx={down.VelocityX} ticks={downTicks}");
        Assert.True(down.DrawRotationRadians > 1.0f && down.DrawRotationRadians <= 1.6f, $"down draw={down.DrawRotationRadians}");
        Assert.Equal(MathF.Atan2(down.VelocityY,down.VelocityX),down.DrawRotationRadians,4);
        // Up -> right capture: screen angle must sweep monotonically through 0, never mirror around the vel angle.
        var turn=new HomingSpikeProjectile(4,d,100,200,2,2f,20,250f,false,(DamageRangeFlags)11,77,TerrainKind.Day,5);
        turn.SetTargetCenter(400f,40f);
        var turnTicks=0; while (turn.DrawRotationRadians > -0.2f && turnTicks++ < 160) turn.AdvanceMotion();
        Assert.Equal(MathF.Atan2(turn.VelocityY,turn.VelocityX),turn.DrawRotationRadians,4);
        Assert.True(turn.DrawRotationRadians < -0.2f, $"target up-right must draw counter-clockwise (angle={turn.DrawRotationRadians} ticks={turnTicks})");
    }

    [Fact]
    public void GoldMagnet_StateMachine_AbsorbsOnlyEligibleMoney_FillsSlots_CreditsDirectly_ThenChargesToReady()
    {
        var host=new GoldHost(0x14746u);
        var actor=ActorSimulation.Spawn(Cat,Cat.Get("P_46"),701,400,300,2,3,true,host);
        var comp=actor.GetComponent<GoldMagnetComponent>()!;
        Assert.Equal(GoldMagnetComponent.StateReady,actor.State); Assert.Equal(5,comp.Items.Count); Assert.False(actor.Sleeping);
        host.Coins.Add(new GoldMagnetCoinInfo(1,CoinKind.Silver,1,520,250,50,false,false));
        host.Coins.Add(new GoldMagnetCoinInfo(2,CoinKind.Gold,5,540,270,60,false,false));
        host.Coins.Add(new GoldMagnetCoinInfo(3,CoinKind.Diamond,100,500,290,70,false,false));
        host.Coins.Add(new GoldMagnetCoinInfo(4,CoinKind.Gold,5,500,250,90,true,false)); // FromPresent excluded
        host.Coins.Add(new GoldMagnetCoinInfo(5,CoinKind.Silver,1,500,260,90,false,true)); // Collected excluded
        host.Coins.Add(new GoldMagnetCoinInfo(6,CoinKind.Silver,1,500,260,49,false,false)); // age<50 excluded
        var tries=0;while(actor.State!=GoldMagnetComponent.StateSucking&&tries++<1000)Step(host,actor);
        Assert.Equal(GoldMagnetComponent.StateSucking,actor.State); Assert.Equal(1,host.BankShown);
        Assert.Empty(host.Credits); Assert.All(comp.Items,i=>Assert.Equal(MagnetItemType.None,i.ItemType));
        Assert.Equal(0,host.Cues.Count(x=>x=="magnetshroom"));
        // R151 F-01: normalized mAnimTime0.4 on anim_attract31f@12fps reaches at104 tick.
        Assert.Equal(104,comp.TimedEventTick);
        for(var t=1;t<104;t++)Step(host,actor); Assert.False(comp.TimedEventFired); Assert.Equal(0,host.Cues.Count(x=>x=="magnetshroom"));
        Step(host,actor); Assert.True(comp.TimedEventFired); Assert.Equal(1,host.Cues.Count(x=>x=="magnetshroom"));
        Assert.Equal(new[]{MagnetItemType.SilverCoin,MagnetItemType.GoldCoin,MagnetItemType.Diamond}.OrderBy(x=>x),
            comp.Items.Where(i=>i.ItemType!=MagnetItemType.None).Select(i=>i.ItemType).OrderBy(x=>x));
        Assert.Equal(new[]{4,5,6},host.Coins.Select(c=>c.Id).OrderBy(x=>x)); // Die without scoring removed only 1..3
        Assert.Empty(host.Credits); // credit happens only at item arrival
        // R151 F-01: AboutToSuck is mAnimTime<.5; after130 updates animTime is .5032 (>0.5),
        // while elapsed129 (.49935) still suppresses other magnet rng.
        Assert.Equal(129,comp.AboutToSuckLastTick);
        for(var t=104;t<129;t++)Step(host,actor); Assert.Equal(129,comp.SuckTicksElapsed); Assert.True(comp.AboutToSuck);
        Step(host,actor); Assert.Equal(130,comp.SuckTicksElapsed); Assert.False(comp.AboutToSuck);
        var steps=0;while(actor.State!=GoldMagnetComponent.StateCharging&&steps++<900)Step(host,actor);
        Assert.Equal(GoldMagnetComponent.StateCharging,actor.State);
        Assert.Equal(new[]{1,5,100},host.Credits.OrderBy(x=>x)); Assert.Equal(106,host.Credits.Sum());
        Assert.All(comp.Items,i=>Assert.Equal(MagnetItemType.None,i.ItemType));
        Assert.Equal(3,host.Cues.Count(x=>x=="coin_collected")); Assert.InRange(actor.StateTimer,200,300);
        Assert.Equal(14f,actor.BodyAnimationRateFps);
        var walletBefore=host.Credits.Sum();var charge=actor.StateTimer;
        for(var i=0;i<charge;i++)Step(host,actor);
        Assert.Equal(GoldMagnetComponent.StateReady,actor.State); Assert.Equal(walletBefore,host.Credits.Sum());
    }

    private sealed class GoldHost : NullActorHost, IActorHost
    {
        public readonly List<GoldMagnetCoinInfo> Coins=new();
        public int BankShown; public readonly List<int> Credits=new();
        public GoldHost(uint seed):base(seed){}
        public IReadOnlyList<GoldMagnetCoinInfo> GoldMagnetCoins()=>Coins;
        public bool GoldMagnetTakeCoin(int id){for(var i=0;i<Coins.Count;i++)if(Coins[i].Id==id){Coins.RemoveAt(i);return true;}return false;}
        public void GoldMagnetCreditRequest(int value)=>Credits.Add(value);
        public void GoldMagnetShowBankRequest()=>BankShown++;
    }
}
