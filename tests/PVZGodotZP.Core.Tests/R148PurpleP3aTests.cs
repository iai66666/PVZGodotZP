using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>R148 P3a COB_CANNON data/dual placement/COBBIG trajectory and deterministic state
/// machine timing; real800/1280 acceptance lives in src/Dev/R148CobProbe.</summary>
public class R148PurpleP3aTests
{
    private static readonly ActorCatalog Cat=ActorCatalog.LoadEmbedded();
    private static void Step(NullActorHost host,ActorInstance actor){host.Advance();ActorSimulation.Step(actor,host);}
    private sealed class CobHost:NullActorHost,IActorHost
    {
        public readonly List<(float x,float y,float tx,float ty)> Shots=new();
        public CobHost(uint seed):base(seed){}
        public void SpawnCobProjectileRequest(ActorInstance owner,ProjectileDefinition p,float x,float y,float clickX,float clickY)=>Shots.Add((x,y,clickX,clickY));
    }
    [Fact]
    public void CobData_AndCobBigDefinition_AndBungeeExclusion_AreImplementedDataDriven()
    {
        var c=Cat.Get("P_48");var p=Cat.GetProjectile("COBBIG");
        Assert.Equal(ActorImplementationStatus.Implemented,c.Status); Assert.Equal("COBBIG",c.Projectile);
        Assert.Equal("CobCannon",c.Reanim!.Body); Assert.Null(c.Shadow);
        Assert.Equal(140f,c.PlantRect!.Width); Assert.Equal(80f,c.PlantRect.Height); Assert.Equal(0f,c.PlantRect.Left);
        Assert.Equal("KERNEL_PULT",c.Placement!.UpgradeFrom); Assert.Equal(1,c.Placement.UpgradePartnerOffsetX); Assert.True(c.Placement.BlocksPumpkin);
        var cc=c.FindComponent("cobCannon")!; Assert.Equal(500,cc.GetInt("armingTicks",0)); Assert.Equal(3000,cc.GetInt("reloadTicks",0)); Assert.Equal(206,cc.GetInt("fireCounter",0));
        Assert.Equal(15,cc.GetInt("chargeFrames",0)); Assert.Equal(42,cc.GetInt("fireFrames",0)); Assert.Equal(-44f,cc.GetFloat("originX",0)); Assert.Equal(-184f,cc.GetFloat("originY",0));
        Assert.Equal(ProjectileFamily.CobBig,p.Family); Assert.Equal(ProjectileMotionKind.Lobbed,p.Motion); Assert.Equal(300,p.Damage);
        Assert.Equal(-40f,p.LobbedGroundZ); Assert.Equal(-60f,p.LobbedMinCollisionZ); Assert.Equal(MathF.PI/2f,p.LobbedRotationStart,4); Assert.Equal(0f,p.LobbedAccelerationZ); Assert.Equal(-8f,p.LobbedVelocityZBase);
        Assert.Equal(127,(int)p.RangeFlags); Assert.EndsWith("CobCannon_cob.png",p.Image);
        Assert.Equal(16,Cat.ProjectileDefinitions.Count); Assert.Equal(48,Cat.Plants.Count(x=>x.Status==ActorImplementationStatus.Implemented));
        Assert.Equal(ActorImplementationStatus.DataOnly,Cat.Get("P_49").Status); // Imitater remains untouched P3b
        var bhost=new CobHost(0x14801u); var cob=ActorSimulation.Spawn(Cat,c,81,400,300,2,3,true,bhost);
        var excl=typeof(BungeeComponent).GetMethod("BungeeTargetExcluded",BindingFlags.NonPublic|BindingFlags.Static)!;
        Assert.True((bool)excl.Invoke(null,new object[]{cob})!); // legacy COB_CANNON spelling now excluded via cobCannon component
        var grave=ActorSimulation.Spawn(Cat,Cat.Get("P_12"),82,400,300,2,3,true,bhost);
        Assert.True((bool)excl.Invoke(null,new object[]{grave})!);
    }

    [Fact]
    public void CobDoublePlacementRule_RequiresBothKernels_NoPumpkins_AndPotParity()
    {
        Assert.True(CobCannonRules.CanUpgrade(true,true,false,false,false,false));
        Assert.True(CobCannonRules.CanUpgrade(true,true,false,false,true,true));
        Assert.False(CobCannonRules.CanUpgrade(false,true,false,false,false,false));
        Assert.False(CobCannonRules.CanUpgrade(true,false,false,false,false,false));
        Assert.False(CobCannonRules.CanUpgrade(true,true,true,false,false,false));
        Assert.False(CobCannonRules.CanUpgrade(true,true,false,true,false,false));
        Assert.False(CobCannonRules.CanUpgrade(true,true,false,false,true,false));
        Assert.False(CobCannonRules.CanUpgrade(true,true,false,false,false,true));
    }

    [Fact]
    public void CobCannon_Timing_Arm500_Charge125_Ready_Fire206_SpawnAtCounter1_AndAnim350_Reload3000()
    {
        var host=new CobHost(0x14802u);var c=Cat.Get("P_48");var a=ActorSimulation.Spawn(Cat,c,811,200,165,1,2,true,host);
        var comp=a.GetComponent<CobCannonComponent>()!;
        Assert.Equal(CobCannonComponent.StateArming,a.State);Assert.Equal(500,a.StateTimer);Assert.Equal("anim_unarmed_idle",comp.AnimationForState(a.State));
        for(var i=0;i<499;i++)Step(host,a);Assert.Equal(60,a.State);Assert.Equal(1,a.StateTimer);Step(host,a);Assert.Equal(61,a.State);Assert.Equal("anim_charge",comp.AnimationForState(a.State));
        for(var i=0;i<124;i++)Step(host,a);Assert.Equal(61,a.State);Step(host,a);Assert.Equal(62,a.State);Assert.Equal("anim_idle",comp.AnimationForState(a.State));
        Assert.Single(host.Cues,x=>x=="shoop"); Assert.False(comp.BeginFire(a,620,300)==false);
        Assert.Equal(63,a.State);Assert.Equal(206,a.StateTimer);Assert.Equal("anim_shooting",comp.AnimationForState(a.State));
        for(var i=0;i<204;i++)Step(host,a);Assert.Empty(host.Shots);Step(host,a);
        var shot=Assert.Single(host.Shots);Assert.Equal(200-44f,shot.x);Assert.Equal(165-184f,shot.y);Assert.Equal(620,shot.tx);Assert.Equal(300,shot.ty);Assert.Equal(1,a.StateTimer);
        for(var i=0;i<144;i++)Step(host,a);Assert.Equal(63,a.State);Step(host,a); // total350 since BeginFire
        Assert.Equal(CobCannonComponent.StateArming,a.State);Assert.Equal(3000,a.StateTimer);Assert.Equal(1,host.Shots.Count);
        Assert.Equal("anim_unarmed_idle",comp.AnimationForState(a.State));
        Assert.False(comp.BeginFire(a,300,300)); // ARMING cannot fire
    }

    [Fact]
    public void CobBig_FreefallTeleportsAtZBelowMinus700_ThenFallsFromTargetWithVelocity8()
    {
        var d=Cat.GetProjectile("COBBIG");var p=new CobBigProjectile(1,d,156,-19,1,0.001f,300,250,false,(DamageRangeFlags)127,-8f,d.LobbedRotationStart,533,2,TerrainKind.Pool,6);
        Assert.Equal(ProjectileFamily.CobBig,d.Family); Assert.Equal(ProjectileCreation.CobBigClass(p),true);
        Assert.False(p.Teleported); for(var i=0;i<87;i++)p.AdvanceCobMotion(); Assert.False(p.Teleported); Assert.Equal(-696f,p.Z,2);
        p.AdvanceCobMotion(); Assert.True(p.Teleported); Assert.Equal(88,p.AgeTicks); Assert.Equal(-704f,p.Z,2); Assert.Equal(8f,p.VelocityZ); Assert.Equal(533f,p.TargetX); Assert.Equal(2,p.TargetRow); Assert.Equal(2,p.Row); Assert.Equal(533f,p.X,2);
        Assert.Equal(BoardGeometry.GridToPixelY(533,2,TerrainKind.Pool),p.Y,2); Assert.Equal(p.Y+67f,p.ShadowY,2); Assert.Equal(-MathF.PI/2f,p.Rotation,3);
        var z0=p.Z;for(var i=0;i<83;i++)p.AdvanceCobMotion();Assert.Equal(z0+83*8f,p.Z,2);Assert.Equal(-40f,p.Z,1); // exact ground: not strictly > yet
        p.AdvanceCobMotion();Assert.True(p.Z>-40f);Assert.Equal(172,p.AgeTicks); // next tick is landing
    }
    private static class ProjectileCreation { public static bool CobBigClass(CobBigProjectile p)=>p is BattleProjectile&&p.Motion==ProjectileMotionKind.Lobbed; }
}
