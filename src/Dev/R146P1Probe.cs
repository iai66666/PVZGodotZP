using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;
/// <summary>R146 P0/P1 real LevelScene probe: real chooser picks, real TryPlant upgrades,
/// TWIN double sun, GATLING four-shot salvo, WINTER_MELON splash chill, GLOOM 3-row bursts,
/// SPIKEROCK replacement. Driven by the real runtime 100Hz Step (Engine.TimeScale0).</summary>
public partial class R146P1Probe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r146-p1"; private int _pass,_fail; private string _tag="A"; private int _w=800;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R146P PASS ":"R146P FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static void SetF(object o,string n,object? v)=>o.GetType().GetField(n,BF)?.SetValue(o,v);
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static int Chill(LevelRuntime rt,int h)=>((ActorSceneBridge)rt.Bridge).TryGetActorState(h)?.ChilledTicks??0;
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];if(a.StartsWith("--width="))_w=int.Parse(a[8..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task<(LevelScene scene,LevelRuntime rt)> Boot(string[] picks)
    {
        var repo=ProjectSettings.GlobalizePath("res://");var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_"+_tag+".json");if(File.Exists(prof))File.Delete(prof);
        var unlocks=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList();var payload=new Dictionary<string,object?>{["Name"]="r146p1"+_tag,["Language"]="en",["Level"]=11,["Unlocks"]=unlocks,["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"2-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
        var confirm=typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!;confirm.Invoke(scene,new object[]{picks.ToList()});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(3);SetF(rt,"_battleSun",100000);
        GD.Print($"R146P BOOT{_tag} phase={rt.Phase} cards=[{string.Join(",",rt.BattleCards.Select(c=>c.SeedId))}]");return (scene,rt);
    }
    private async Task Capture(string name,string file){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,file);GD.Print($"R146P SHOT {p} {img.SavePng(p)}");}
    private static int Slot(LevelRuntime rt,string id){for(var i=0;i<rt.BattleCards.Count;i++)if(rt.BattleCards[i].SeedId==id)return i;return -1;}
    private static ActorSnapshot[] SnapsAt(LevelRuntime rt,string id)=>Snap(rt).Where(s=>s.IsPlant&&s.IsAlive&&s.ActorId==id).ToArray();
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=_w>1000;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(_w>1000);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_w,_w>1000?720:600));await Frames(4);var shotProbe=GetViewport().GetTexture()?.GetImage();GD.Print($"R146P VIEWPORT logical={GetViewport().GetVisibleRect().Size} render={shotProbe?.GetWidth()}x{shotProbe?.GetHeight()} requested={_w}");
        _tag="A";var (scene,rt)=await Boot(new[]{"SUNFLOWER","TWIN_SUNFLOWER","REPEATER","GATLING_PEA","MELON_PULT","WINTER_MELON"});
        Check("chooser provides premium P1 upgrades in real battle cards",Slot(rt,"TWIN_SUNFLOWER")>=0&&Slot(rt,"GATLING_PEA")>=0&&Slot(rt,"WINTER_MELON")>=0,string.Join(",",rt.BattleCards.Select(c=>c.SeedId)));
        Check("upgrade seed cannot be planted on empty cell",!rt.TryPlant(Slot(rt,"TWIN_SUNFLOWER"),6,0));
        Check("SUNFLOWER + REPEATER + MELON_PULT base cards plant",rt.TryPlant(Slot(rt,"SUNFLOWER"),1,0)&&rt.TryPlant(Slot(rt,"REPEATER"),2,1)&&rt.TryPlant(Slot(rt,"MELON_PULT"),3,2));
        Check("TWIN/GATLING/WINTER replace their matching bases (upgrade plant uses same cell)",rt.TryPlant(Slot(rt,"TWIN_SUNFLOWER"),1,0)&&rt.TryPlant(Slot(rt,"GATLING_PEA"),2,1)&&rt.TryPlant(Slot(rt,"WINTER_MELON"),3,2));
        Check("bases removed and premiums alive",Snap(rt).All(s=>!(s.IsPlant&&s.IsAlive&&s.ActorId is "P_02" or "P_08" or "P_40"))&&SnapsAt(rt,"P_42").Length==1&&SnapsAt(rt,"P_41").Length==1&&SnapsAt(rt,"P_45").Length==1,$"alivePlants={Snap(rt).Count(s=>s.IsPlant&&s.IsAlive)}");
        await Capture("upgrades","A_upgrades_planted.png");
        // TwinSunflower production: first expiry must add exactly two independent sun tokens (25 each).
        int seen=-1,twinsAtExpiry=-1,twinStep=-1;for(var i=0;i<1400;i++){var before=rt.Suns.Count;rt.Step();if(rt.Suns.Count>before){twinsAtExpiry=rt.Suns.Count-before;seen=rt.Suns.Count;twinStep=i;break;}}
        Check("TwinSunflower produces two sun tokens in one production tick",twinsAtExpiry==2&&seen==2&&rt.Suns.Count(s=>s.Value==25)==2,$"delta={twinsAtExpiry} count={seen} step={twinStep} values=[{string.Join(",",rt.Suns.Select(s=>s.Value))}]");
        await Capture("twin_two_suns","A_twin_two_suns.png");
        // Spawn targets on distinct rows. Row1 tests Gatling, row2 tests Winter Melon.
        rt.SpawnZombieAtForTest("Z_01",600f,1);rt.SpawnZombieAtForTest("Z_01",560f,2);var beforeZ=Snap(rt).Where(s=>s.IsZombie).Select(s=>s.Handle).ToHashSet();var gat=new HashSet<int>();var winSeen=false;var chilled=false;var winterSpawnTick=-1;var winterHitTick=-1;var gatTicks=new List<int>();var startAudio=rt.Audio.CueLog.Count;
        for(var t=0;t<1500;t++){rt.Step();foreach(var p in rt.Projectiles){if(p.ProjectileId=="PEA"&&gat.Add(p.Id))gatTicks.Add(t);if(p.ProjectileId=="WINTER_MELON")winSeen=true;}if(Snap(rt).Any(z=>z.IsZombie&&Chill(rt,z.Handle)>0)&&!chilled){chilled=true;winterHitTick=t;}if(gat.Count>=4&&chilled&&winSeen)break;}
        var first=gatTicks.Take(4).ToArray();var perCycleOk=gat.Count>=4&&gat.Count%4==0&&first.Length==4&&first[1]-first[0]==17&&first[2]-first[1]==16&&first[3]-first[2]==17;
        Check("Gatling each attack animation fires four PEA at +17/+16/+17 ticks (no fifth)",perCycleOk,$"totalPeas={gat.Count} firstCycleTicks=[{string.Join(",",first)}] allSpawnTicks=[{string.Join(",",gatTicks)}] shootCuesNew={rt.Audio.CueLog.Count(x=>x=="shoot")-startAudio}");
        Check("WinterMelon fired and chilled a damaged zombie",winSeen&&chilled,winterSpawnTick>=0?"":" winterSeen="+winSeen+" chilled="+chilled+" hitTick="+winterHitTick);
        await Capture("gatling_winter","A_gatling_winter.png");
        scene.QueueFree();await Frames(4);
        _tag="B";var (s2,r2)=await Boot(new[]{"FUME_SHROOM","GLOOM_SHROOM","SPIKEWEED","SPIKEROCK","SUNFLOWER","PEASHOOTER"});
        Check("FUME_SHROOM + SPIKEWEED bases plant",r2.TryPlant(Slot(r2,"FUME_SHROOM"),1,1)&&r2.TryPlant(Slot(r2,"SPIKEWEED"),4,3));
        Check("GLOOM replaces FUME, SPIKEROCK replaces SPIKEWEED",r2.TryPlant(Slot(r2,"GLOOM_SHROOM"),1,1)&&r2.TryPlant(Slot(r2,"SPIKEROCK"),4,3));
        Check("Gloom/Spikerock alive; old bases gone",SnapsAt(r2,"P_43").Length==1&&SnapsAt(r2,"P_47").Length==1&&Snap(r2).All(s=>!(s.IsPlant&&s.IsAlive&&s.ActorId is "P_11" or "P_22")),$"alive={string.Join(",",Snap(r2).Where(s=>s.IsPlant&&s.IsAlive).Select(s=>s.ActorId))}");
        foreach(var row in new[]{0,1,2,4}){r2.SpawnZombieAtForTest("Z_01",180f,row);}var afterZ=Snap(r2).Where(s=>s.IsZombie).ToList();var beforeHp=afterZ.GroupBy(z=>z.Handle).ToDictionary(g=>g.Key,g=>g.First().Health);var prevHp=new Dictionary<int,int>(beforeHp);var drops=beforeHp.Keys.ToDictionary(h=>h,h=>new List<int>());var hp=beforeHp.Keys.ToDictionary(h=>h,h=>beforeHp[h]);
        var gloomShot=false;for(var t=0;t<650;t++){r2.Step();foreach(var s in Snap(r2).Where(s=>s.IsZombie&&beforeHp.ContainsKey(s.Handle))){if(prevHp[s.Handle]>s.Health){drops[s.Handle].Add(prevHp[s.Handle]-s.Health);if(!gloomShot&&beforeHp[s.Handle]-s.Health==20){gloomShot=true;GD.Print("R146P GLOOM SHOT tick="+t);await Capture("gloom_spikerock","B_gloom_cloud_burst.png");}}prevHp[s.Handle]=s.Health;hp[s.Handle]=s.Health;}}
        GD.Print("R146P GLOOM HP "+string.Join(" ",hp.Select(kv=>$"{kv.Key}:{beforeHp[kv.Key]}->{kv.Value} drops=[{string.Join(",",drops[kv.Key])}]")));
        var inRect=drops.Values.Where(d=>d.Count>0).ToList();var outRect=drops.Values.Where(d=>d.Count==0).ToList();
        Check("Gloom 3-row rect hits exactly row0/1/2: 4 bursts x20 per attack cycle, row4 untouched",inRect.Count==3&&outRect.Count==1&&inRect.All(d=>d.Count>=4&&d.Count%4==0&&d.All(x=>x==20))&&inRect.All(d=>d.Count==inRect[0].Count),$"dropCounts=[{string.Join(",",drops.Values.Select(d=>d.Count))}]");
        await Capture("gloom_spikerock","B_gloom_spikerock_planted.png");
        s2.QueueFree();await Frames(3);GD.Print($"R146P SUMMARY pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R146P EXCEPTION "+e);GD.Print($"R146P SUMMARY pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
