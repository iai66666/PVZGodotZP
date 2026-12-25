using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>R140 real-window regression for the two attached Zamboni smoke nodes.
/// Runs the real LevelScene, spawns Z_13, enters low-health attached smoke, then drives
/// actual lethal damage/dying/removal; separately enters the spike-death smoke path and
/// ticks to removal. Captures before/after-death screenshots and checks the node is
/// detached/freed and no named smoke node remains in the tree after owner removal.</summary>
public partial class R140ZamboniSmokeProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r140-bugfix"; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R140Z PASS ":"R140Z FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static object? Call(object o,Type t,string n,params object?[] a)=>(t.GetMethod(n,BF)??throw new Exception("method "+n)).Invoke(o,a);
    private static Actor? ActorNode(LevelScene scene,int h){var rt=Fld<LevelRuntime>(scene,"_runtime");var b=(ActorSceneBridge)rt.Bridge;var d=(IDictionary)typeof(ActorSceneBridge).GetField("_actors",BF)!.GetValue(b)!;foreach(DictionaryEntry e in d)if(e.Value is Actor a&&a.Handle==h)return a;return null;}
    private static ActorInstance? StateOf(LevelScene scene,int h)=>((ActorSceneBridge)Fld<LevelRuntime>(scene,"_runtime").Bridge).TryGetActorState(h);
    private async Task<Image> Capture(string name){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("no viewport");var path=Path.Combine(_outDir,name+".png");var err=img.SavePng(path);GD.Print($"R140Z SHOT {name} {img.GetWidth()}x{img.GetHeight()} err={err} path={path}");return img;}
    private static int NamedSmokeCount(Node root,string name){int c=0;foreach(var n in root.FindChildren(name,"ParticleEffectNode",true,false)){if(n is CanvasItem ci&&ci.IsInsideTree())c++;}return c;}
    private static int SmokePixelsDiff(Image a,Image b){int c=0;var ab=a.GetData();var bb=b.GetData();for(int i=0;i<ab.Length;i+=4)if(Math.Abs(ab[i]-bb[i])>2||Math.Abs(ab[i+1]-bb[i+1])>2||Math.Abs(ab[i+2]-bb[i+2])>2)c++;return c;}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;
            if(DisplayServer.GetName()=="headless"){GD.Print("R140Z FAIL headless");GetTree().Quit(2);return;}
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(800,600));await Frames(3);
            var data=GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"r140z_profile.json");if(File.Exists(prof))File.Delete(prof);
            var payload=new Dictionary<string,object?>{["Name"]="r140smoke",["Language"]="en",["Level"]=50,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3};
            File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"5-10");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(4);
            var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<4000)rt.Step();await Frames(2);
            // ---------- A: low-health attached smoke, normal dying/removal path ----------
            Check("spawn Z_13 Zamboni via real LevelScene runtime",rt.SpawnZombieAtForTest("Z_13",560f,1));var zg=0;rt.Step();zg=1;
            var zs=scene.GetParent()!=null?StateOf(scene,FindZamboniHandle(scene)):null;var zb=FindZamboniHandle(scene);var zs1=StateOf(scene,zb);var znode=ActorNode(scene,zb) as ZombieActor;
            if(zs1 is null||znode is null){Check("Zamboni actor state/node found",false);return;}zs1.Speed=0;zs1.ApplyDamage(1000);
            var low=znode;for(var i=0;i<20;i++){Call(znode,typeof(Actor), "SyncVisualFrame");if(low==null)break;try{low=Fld<ZombieActor>(znode,"_zamboniLowHealthSmokeNode");}catch{} if(low!=null)break;}
            // use private field via GetField because low smoke has no public property yet
            var lf=typeof(ZombieActor).GetField("_zamboniLowHealthSmokeNode",BF);var lowNode=(ParticleEffectNode?)lf?.GetValue(znode);
            if(lowNode is null){ // drive one tick to run visual
                rt.Step();rt.Step();lowNode=(ParticleEffectNode?)lf?.GetValue(znode);
            }
            Check("low-health smoke attached before death (node inside tree, zamboni_smoke)",lowNode!=null&&GodotObject.IsInstanceValid(lowNode)&&lowNode.IsInsideTree()&&lowNode.State?.Name=="zamboni_smoke",$"node={(lowNode!=null)} live={lowNode?.State?.LiveParticleCount} stage={zs1.ZamboniDamageStage} hp={zs1.Health}");
            var before=await Capture("01_low_health_smoke_before_death");
            ActorSimulation.ApplyDamage(zs1,100000,DamageKind.Normal,(IActorHost)rt.Bridge);var dg=0;while(StateOf(scene,zb) is not null&&dg++<700)rt.Step();await Frames(2);
            var lowStillValid=lowNode!=null&&GodotObject.IsInstanceValid(lowNode);
            var lowInTree=lowStillValid&&lowNode!.IsInsideTree();
            var lowLive=lowStillValid?lowNode!.State?.LiveParticleCount??0:0;var lowNamed=NamedSmokeCount(scene,"ParticleEffect_zamboni_smoke_damage2");
            var after=await Capture("02_low_health_after_death");
            Check("low-health smoke released after Zamboni removal: node not in tree, ref cleared, no named node left",StateOf(scene,zb) is null&&!lowInTree&&lowNamed==0&&lf?.GetValue(znode)==null,$"ownerRemoved={StateOf(scene,zb) is null} nodeValid={lowStillValid} inTree={lowInTree} live={lowLive} namedInTree={lowNamed} guard={dg}");
            // ---------- B: spike death attached smoke, 280t dying then removal ----------
            rt.SpawnZombieAtForTest("Z_13",560f,3);rt.Step();var sh=FindZamboniHandle(scene); // any newest Z13
            // Find the not-yet-configured Z13 by excluding previous handles via different row/status
            var zs2=StateOf(scene,sh);var znode2=ActorNode(scene,sh) as ZombieActor;
            if(zs2 is null||znode2 is null||zs2.ZamboniSpikeDeathActive){ // search all states by bridge snapshot alias via actors dictionary
                var actorsField=typeof(ActorSceneBridge).GetField("_actors",BF)!;foreach(DictionaryEntry e in (IDictionary)actorsField.GetValue((ActorSceneBridge)rt.Bridge)!){if(e.Value is ZombieActor za&&za.State.IsZombie&&za.State.ActorId.Value=="Z_13"&&!za.State.ZamboniSpikeDeathActive&&za.State!=zs1){znode2=za;zs2=za.State;sh=(int)za.Handle;break;}}
            }
            if(zs2 is null||znode2 is null){Check("second Zamboni for spike path found",false);return;}
            zs2.Speed=0;zs2.ZamboniFlatTires=true;zs2.ZamboniDamageStage=2;zs2.ZamboniSpikeDeathActive=true;zs2.ZamboniSpikeDeathTicks=280;zs2.ZamboniSpikeDeathElapsed=0;zs2.ZamboniWheelieKind=1;zs2.Phase=ActorPhase.Dying;
            Call(znode2,typeof(Actor),"SyncVisualFrame");var spike=znode2.ZamboniSmokeNode;
            if(spike is null){rt.Step();Call(znode2,typeof(Actor),"SyncVisualFrame");spike=znode2.ZamboniSmokeNode;}
            Check("spike-death anim_wheelie1 smoke attached before death",spike!=null&&GodotObject.IsInstanceValid(spike)&&spike.IsInsideTree()&&spike.State?.Name=="zamboni_smoke",$"node={(spike!=null)} live={spike?.State?.LiveParticleCount} state={zs2.ZamboniSpikeDeathActive} elapsed={zs2.ZamboniSpikeDeathElapsed}");
            await Capture("03_spike_death_smoke_before_death");
            var sd=0;while(StateOf(scene,sh) is not null&&sd++<500)rt.Step();await Frames(2);
            var spikeValid=spike!=null&&GodotObject.IsInstanceValid(spike);var spikeInTree=spikeValid&&spike!.IsInsideTree();var spikeLive=spikeValid?spike!.State?.LiveParticleCount??0:0;var spikeNamed=NamedSmokeCount(scene,"ParticleEffect_zamboni_smoke_attached");
            await Capture("04_spike_death_after_removal");
            Check("spike-death smoke released after removal: node not in tree, getter null, no named node left",StateOf(scene,sh) is null&&!spikeInTree&&znode2.ZamboniSmokeNode==null&&spikeNamed==0,$"ownerRemoved={StateOf(scene,sh) is null} nodeValid={spikeValid} inTree={spikeInTree} live={spikeLive} namedInTree={spikeNamed} guard={sd} getterNull={znode2.ZamboniSmokeNode==null}");
            GD.Print($"R140Z SUMMARY pass={_passed} fail={_failed}");
        }
        catch(Exception e){_failed++;GD.Print("R140Z EXCEPTION "+e);GD.Print($"R140Z SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2);GetTree().Quit(_failed==0?0:1);
    }
    private static int FindZamboniHandle(LevelScene scene)
    {
        var rt=Fld<LevelRuntime>(scene,"_runtime");var b=(ActorSceneBridge)rt.Bridge;var d=(IDictionary)typeof(ActorSceneBridge).GetField("_actors",BF)!.GetValue(b)!;int best=0;foreach(DictionaryEntry e in d)if(e.Value is ZombieActor za&&za.State.IsZombie&&za.State.ActorId.Value=="Z_13")best=Math.Max(best,(int)za.Handle);return best;
    }
}
