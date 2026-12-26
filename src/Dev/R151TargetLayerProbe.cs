using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;
/// <summary>R151 M4/F-05 real LevelScene probe: target-based under/pumpkin slot classification
/// for the 200-tick Imitater template; under-Imitater planting rejection; morph returns real
/// LilyPad less-washed. Also real target PUMPKIN template occupies pumpkin slot.</summary>
public partial class R151TargetLayerProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r151-layer"; private int _pass,_fail; private int _w=800;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R151L PASS ":"R151L FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static void SetF(object o,string n,object? v)=>o.GetType().GetField(n,BF)?.SetValue(o,v);
    private static object Call(object o,string n,params object?[] a)=>o.GetType().GetMethod(n,BF)!.Invoke(o,a)!;
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private async Task Capture(string f){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("vp");GD.Print($"R151L SHOT {Path.Combine(_outDir,f)} {img.SavePng(Path.Combine(_outDir,f))}");}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];if(a.StartsWith("--width="))_w=int.Parse(a[8..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task<(LevelScene,LevelRuntime)> Boot(string tag,string target)
    {
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_"+tag+".json");if(File.Exists(prof))File.Delete(prof);File.WriteAllText(prof,JsonSerializer.Serialize(new Dictionary<string,object?>{["Name"]="r151l"+tag,["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000}));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"3-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261251u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(3);Call(scene,"EnsureChooserState");Call(scene,"SettleChooserForTest");await Frames(2);
        var sel=(List<string>)Fld<object>(scene,"_chooserSelection");foreach(var id in new[]{"IMITATER","SUNFLOWER","PEASHOOTER","WALL_NUT","SNOW_PEA","REPEATER"}){var seed=Call(scene,"ChooserFindSeedById",id);if(id=="IMITATER")SetF(seed,"ImitaterTargetId",target);Call(scene,"ChooserPickSeed",seed);}Call(scene,"LandAllChooserFlights");Call(scene,"ConfirmChooser",sel.ToList());Call(scene,"AdvanceChooserForTest",200);var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(3);SetF(rt,"_battleSun",100000);SetF(rt,"_waveCountdown",1_000_000);SetF(rt,"_skySunCountdown",1_000_000);return(scene,rt);
    }
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=_w>1000;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(_w>1000);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_w,_w>1000?720:600));await Frames(4);
        // A: target LilyPad on water.
        var (sa,ra)=await Boot("lily","LILY_PAD");var slotI=ra.BattleCards.ToList().FindIndex(c=>c.SeedId=="IMITATER");var slotP=ra.BattleCards.ToList().FindIndex(c=>c.SeedId=="PEASHOOTER");
        var plantedA=ra.TryPlant(slotI,2,2);var sA=Snap(ra).FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_49");var stA=sA.Handle==0?null:((ActorSceneBridge)ra.Bridge).TryGetActorState(sA.Handle);
        Check("Imitater target LILY_PAD plants on empty pool and template snapshot is classified under/IsBasePlant (source GetPlantsOnLawn target substitution)",ra.BattleCards[slotI].ImitaterTargetId=="LILY_PAD"&&plantedA&&sA.Handle!=0&&sA.IsBasePlant&&!sA.IsPumpkinPlant,$"planted={plantedA} snapBase={sA.IsBasePlant} snapPumpkin={sA.IsPumpkinPlant} stateBaseFlag={stA?.ImitaterTargetIsBasePlant}");
        var blockedBefore=!ra.TryPlant(slotP,2,2);
        Check("under-slot Imitater template rejects planting on top (Board.cpp2882-2885): Peashooter on template LilyPad before morph is rejected",blockedBefore);
        var guard=0;while(guard++<500&&Snap(ra).Any(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_49"))ra.Step();var lily=Snap(ra).FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_17");var lilyState=lily.Handle==0?null:((ActorSceneBridge)ra.Bridge).TryGetActorState(lily.Handle);var lilyNode=lily.Handle==0?null:Fld<Dictionary<long,Actor>>((ActorSceneBridge)ra.Bridge,"_actors")[lily.Handle];lilyNode?.SyncVisualFrame();var lm=lilyNode?.Sprite?.Body?.ImitaterFilterMaterial as ShaderMaterial;
        Check("LILY_PAD is a source LES_WASHED_OUT target: canonical id makes live copy lessWashed, real material lum1.2/sat0.3",lilyState!=null&&lilyState.IsImitaterCopy&&lilyState.ImitaterLessWashed&&lm!=null&&MathF.Abs((float)lm.GetShaderParameter("lum_mul")-1.2f)<.001f&&MathF.Abs((float)lm.GetShaderParameter("sat_mul")-.3f)<.001f,$"copy={lilyState?.IsImitaterCopy} less={lilyState?.ImitaterLessWashed} lum={lm?.GetShaderParameter("lum_mul")} sat={lm?.GetShaderParameter("sat_mul")}");
        await Capture("imitater_target_lilypad_morphed_less_wash.png");
        var afterMorphPlant=ra.TryPlant(slotP,2,2);
        Check("after morph the real LilyPad occupies under slot and normal Peashooter can be planted on it",afterMorphPlant);
        await Capture("lilypad_real_pea_on_top.png");sa.QueueFree();await Frames(5);
        // B: target Pumpkin around a normal Sunflower.
        var (sb,rb)=await Boot("pumpkin","PUMPKIN");var slotIb=rb.BattleCards.ToList().FindIndex(c=>c.SeedId=="IMITATER");var slotS=rb.BattleCards.ToList().FindIndex(c=>c.SeedId=="SUNFLOWER");
        var sunflower=rb.TryPlant(slotS,4,1);var plantedB=rb.TryPlant(slotIb,4,1);var all=Snap(rb).Where(s=>s.IsPlant&&s.IsAlive).ToList();var tb=all.FirstOrDefault(s=>s.ActorId=="P_49");var sbSnap=all.FirstOrDefault(s=>s.ActorId=="P_02");
        Check("Imitater target PUMPKIN on Sunflower: template snapshot occupies pumpkin slot, Sunflower stays normal (not classified as pumpkin)",sunflower&&plantedB&&tb.Handle!=0&&tb.IsPumpkinPlant&&!tb.IsBasePlant&&sbSnap.ActorId=="P_02"&&!sbSnap.IsPumpkinPlant,$"planted={plantedB} templatePumpkin={tb.IsPumpkinPlant} templateBase={tb.IsBasePlant} sunflowerPumpkin={sbSnap.IsPumpkinPlant}");
        await Capture("imitater_target_pumpkin_template_slot.png");
        // R152 F-05: real zombie must choose EatingOrder top = Imitater-target-Pumpkin shell,
        // NOT the normal-slot Sunflower that appears earlier in mPlants insertion order.
        var zOk=rb.SpawnZombieAtForTest("Z_01",tb.X,1);var zSnap=Snap(rb).Where(z=>z.IsZombie&&z.IsAlive).OrderByDescending(z=>z.Handle).FirstOrDefault();var zState=zSnap.Handle==0?null:((ActorSceneBridge)rb.Bridge).TryGetActorState(zSnap.Handle);var bridgeC=(ActorSceneBridge)rb.Bridge;var shellState=bridgeC.TryGetActorState(tb.Handle);ActorTarget targetNow=default;var queried=zState!=null&&bridgeC.TryGetPlantTarget(zState,out targetNow);var orderOk=queried&&targetNow.Handle==tb.Handle&&targetNow.Handle!=sbSnap.Handle;
        Check("real Z01 FindPlantTarget on (Sunflower normal first, Imitater-PUMPKIN template second) selects the Imitater pumpkin shell",zOk&&orderOk,$"planted={sunflower&&plantedB} queried={queried} target={targetNow.Handle} template={tb.Handle} sunflower={sbSnap.Handle}");
        Check("R152 F-09 OnHighGround is assigned live from source board predicates (spawn counters >0; retail cells false)",shellState!=null&&zState!=null&&shellState.OnHighGroundUpdates>0&&zState.OnHighGroundUpdates>0&&!shellState.OnHighGround&&!zState.OnHighGround,$"plantUpdates={shellState?.OnHighGroundUpdates} zombieUpdates={zState?.OnHighGroundUpdates} plantHigh={shellState?.OnHighGround} zombieHigh={zState?.OnHighGround}");
        var initShell=tb.Health;var initSun=sbSnap.Health;var first=-1;var firstTick=-1;for(var t=0;t<80;t++){rb.Step();var now=Snap(rb);var sh=now.FirstOrDefault(s=>s.Handle==tb.Handle);var su=now.FirstOrDefault(s=>s.Handle==sbSnap.Handle);if(sh.Health<initShell||su.Health<initSun){first=sh.Health<initShell?tb.Handle:sbSnap.Handle;firstTick=t;break;}}
        Check("real chewing first damages Imitater-target-Pumpkin shell; Sunflower stays untouched",first==tb.Handle&&firstTick>=0,$"firstTick={firstTick} firstHandle={first} template={tb.Handle} sunflower={sbSnap.Handle} hp0={initShell}/{initSun}");
        await Capture("imitater_pumpkin_first_chew.png");
        // The first-chew ordering assertion is complete; remove the injected zombie so the
        // same template can reach its 200-tick morph and verify the resulting real Pumpkin.
        ((IActorCombatBridge)rb.Bridge).ApplyDamageToActor((int)zSnap.Handle,1000000,DamageKind.Shovel,DamageFlags.None);
        var g2=0;while(g2++<500&&Snap(rb).Any(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_49"))rb.Step();var pum=Snap(rb).FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_31");
        Check("after morph real PUMPKIN P31 occupies pumpkin slot beside unchanged Sunflower",pum.Handle!=0&&pum.IsPumpkinPlant&&Snap(rb).Any(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_02"));
        await Capture("imitater_target_pumpkin_morphed.png");
        GD.Print($"R151L SUMMARY width={_w} pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R151L EXCEPTION "+e);GD.Print($"R151L SUMMARY width={_w} pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
