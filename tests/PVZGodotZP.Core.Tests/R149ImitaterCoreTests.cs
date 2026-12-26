using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;
using PVZGodotZP.Level;

namespace PVZGodotZP.Core.Tests;

/// <summary>R149 P49 Imitater core: all-implemented template data25..30,200t->42->120t morph
/// callback; optional chooser target serialization/backward compatibility.</summary>
public class R149ImitaterCoreTests
{
    private static readonly ActorCatalog Cat=ActorCatalog.LoadEmbedded();
    private static void Step(NullActorHost host,ActorInstance actor){host.Advance();ActorSimulation.Step(actor,host);}
    private sealed class MorphHost:NullActorHost,IActorHost
    {
        public int Replacements;
        public MorphHost(uint seed):base(seed){}
        public void ReplaceImitaterRequest(ActorInstance actor){Replacements++;}
    }
    [Fact]
    public void ImitaterData_IsImplementedTemplate_All49Plants_BodyRate25to30_AndTargetIdMarker()
    {
        var p=Cat.Get("P_49");
        Assert.Equal(ActorImplementationStatus.Implemented,p.Status); Assert.Equal("IMITATER",p.LegacyId);
        Assert.Equal("Imitater",p.Reanim!.Body);var pd=PVZGodotZP.Data.GameDataLoader.LoadEmbedded().GetPlant("IMITATER");Assert.Equal(0,pd.Cost);Assert.Equal(750,pd.RechargeTicks);
        Assert.Equal(25f,p.BodyRate!.OverrideMinFps); Assert.Equal(30f,p.BodyRate.OverrideMaxFps);
        Assert.NotNull(p.Shadow); Assert.Equal(3,p.Blink!.Clips[0].Frames);
        var c=p.FindComponent("imitater")!; Assert.Equal(200,c.GetInt("morphCountdownTicks",0)); Assert.Equal("anim_explode",c.GetString("explodeAnimation","")); Assert.Equal(31,c.GetInt("explodeFrames",0)); Assert.Equal(26f,c.GetFloat("explodeRateFps",0));
        Assert.Equal(49,Cat.Plants.Count(x=>x.Status==ActorImplementationStatus.Implemented)); Assert.All(Cat.Plants,p0=>Assert.Equal(ActorImplementationStatus.Implemented,p0.Status));
        Assert.Equal(53, ActorCatalog.KnownComponentTypes.Count); Assert.Contains("imitater",ActorCatalog.KnownComponentTypes);
        var host=new MorphHost(0x14901u);var a=ActorSimulation.Spawn(Cat,p,149,400,300,2,3,true,host);
        Assert.InRange(a.BodyAnimationRateFps,25f,30f); a.ImitaterTargetId="PEASHOOTER"; Assert.False(a.ImitaterLessWashed);
        a.ImitaterTargetId="HYPNOSHROOM"; Assert.True(a.ImitaterLessWashed); a.ImitaterTargetId="SQUASH"; Assert.True(a.ImitaterLessWashed); a.ImitaterTargetId="PEASHOOTER"; Assert.False(a.ImitaterLessWashed);
    }
    [Fact]
    public void Imitater_MorphTiming_Countdown200_State42_Explode120_ThenReplaceExactlyOnce()
    {
        var host=new MorphHost(0x14902u);var a=ActorSimulation.Spawn(Cat,Cat.Get("P_49"),149,400,300,2,3,true,host);
        var comp=a.GetComponent<ImitaterComponent>()!;
        Assert.Equal(0,a.State);Assert.Equal(200,a.StateTimer);Assert.Equal(120,comp.ExplodeAnimTicks);Assert.Equal(96,comp.ParticleTick);
        for(var i=0;i<199;i++)Step(host,a);Assert.Equal(0,a.State);Assert.Equal(1,a.StateTimer);Assert.Equal(0,host.Replacements);
        Step(host,a);Assert.Equal(ImitaterComponent.StateMorphing,a.State);Assert.Equal(0,host.Replacements);
        // R151 F-01: ShouldTriggerTimedEvent(.8) normalized anim_explode31f@26fps -> tick96.
        for(var i=0;i<95;i++)Step(host,a);Assert.False(comp.ParticleReported);Step(host,a);Assert.True(comp.ParticleReported);Assert.Equal(0,host.Replacements);
        for(var i=0;i<23;i++)Step(host,a);Assert.Equal(0,host.Replacements);Step(host,a);Assert.Equal(1,host.Replacements);
        Step(host,a); // host default doesn't actually replace in this mock; ensure callback isn't repeated by this component once removed? Component still ticks while alive, guard Replacements? assert only exactly once in 120 boundary
        Assert.Equal(1,host.Replacements);
    }
    [Fact]
    public void ChooserSnapshot_AndResumeAction_ImitaterTarget_RoundTrip_ButOmittedWhenUnused()
    {
        var snap=new LevelMidlevelSnapshot{ChooserSelection=new List<string>{"IMITATER","SUNFLOWER"},ChooserImitaterTargetId="PEASHOOTER"};
        var json=JsonSerializer.Serialize(snap);
        Assert.Contains("ChooserImitaterTargetId",json); Assert.Contains("PEASHOOTER",json);
        var back=JsonSerializer.Deserialize<LevelMidlevelSnapshot>(json)!; Assert.Equal("PEASHOOTER",back.ChooserImitaterTargetId);
        var legacy=new LevelMidlevelSnapshot(); var sj=JsonSerializer.Serialize(legacy); Assert.DoesNotContain("ChooserImitaterTargetId",sj);
        var act=new LevelResumeAction{Kind="chooser",Items=new List<string>{"IMITATER"},ImitaterTargetId="SUNFLOWER"};
        var aj=JsonSerializer.Serialize(act); Assert.Contains("SUNFLOWER",aj); var cl=act.Clone(); Assert.Equal("SUNFLOWER",cl.ImitaterTargetId);
        var oldAct=new LevelResumeAction{Kind="plant"}; Assert.DoesNotContain("ImitaterTargetId",JsonSerializer.Serialize(oldAct)); Assert.Null(oldAct.Clone().ImitaterTargetId);
    }
}
