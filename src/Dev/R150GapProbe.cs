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
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;
/// <summary>R150 gap-close probe: all nine purple plant chooser cards + bank target card and
/// hand-placement ghosts (Imitater uses its target Peashooter); Cob READY pulse + cob_launch
/// real Foley cue; GloomCloud/WinterImpact checked by existing P1 probe; Cob particles by Cob probe.</summary>
public partial class R150GapProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r150"; private int _pass,_fail; private int _w=800;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R150G PASS ":"R150G FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static void SetF(object o,string n,object? v)=>o.GetType().GetField(n,BF)?.SetValue(o,v);
    private static object Call(object o,string n,params object?[] a)=>o.GetType().GetMethod(n,BF)!.Invoke(o,a)!;
    private static object? Prop(object o,string n)=>o.GetType().GetProperty(n,BF)?.GetValue(o);
    private async Task Capture(string file){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("vp");GD.Print($"R150G SHOT {Path.Combine(_outDir,file)} {img.SavePng(Path.Combine(_outDir,file))}");}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];if(a.StartsWith("--width="))_w=int.Parse(a[8..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task<(LevelScene,LevelRuntime)> Boot(string tag,string[] picks,string imitaterTarget)
    {
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_"+tag+"_"+_w+".json");if(File.Exists(prof))File.Delete(prof);File.WriteAllText(prof,JsonSerializer.Serialize(new Dictionary<string,object?>{["Name"]="r150"+tag,["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000}));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"3-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261250u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(3);Call(scene,"EnsureChooserState");Call(scene,"SettleChooserForTest");await Frames(2);
        var sel=(List<string>)Fld<object>(scene,"_chooserSelection");foreach(var id in picks){var seed=Call(scene,"ChooserFindSeedById",id);if(id=="IMITATER")SetF(seed,"ImitaterTargetId",imitaterTarget);Call(scene,"ChooserPickSeed",seed);}Call(scene,"LandAllChooserFlights");
        Call(scene,"ConfirmChooser",sel.ToList());Call(scene,"AdvanceChooserForTest",200);var guard=0;while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step();await Frames(3);SetF(rt,"_battleSun",100000);SetF(rt,"_waveCountdown",1_000_000);SetF(rt,"_skySunCountdown",1_000_000);return (scene,rt);
    }
    private void SpawnBase(LevelRuntime rt,string actorId,int col,int row)=>rt.Bridge.Spawn(new ActorSpawnRequest(actorId,BoardGeometry.GridToPixelX(col),BoardGeometry.GridToPixelY(col,row,rt.Plan.Terrain),row,true,false,string.Empty,Array.Empty<string>()));
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=_w>1000;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(_w>1000);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_w,_w>1000?720:600));await Frames(4);
        var cat=ActorCatalog.LoadEmbedded();string BodyOf(string actorId)=>cat.Get(actorId).Reanim!.Body;
        // Scene A: six premium chooser cards (plus Imitater/other purple still in chooser pool).
        var picksA=new[]{"GATLING_PEA","TWIN_SUNFLOWER","GLOOM_SHROOM","CATTAIL","WINTER_MELON","GOLD_MAGNET"};
        var tag="A";var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_"+tag+"_"+_w+".json");if(File.Exists(prof))File.Delete(prof);File.WriteAllText(prof,JsonSerializer.Serialize(new Dictionary<string,object?>{["Name"]="r150a",["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000}));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var sa=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(sa,"3-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(sa,20261250u);AddChild(sa);await Frames(5);var ra=Fld<LevelRuntime>(sa,"_runtime");if(ra.Phase==LevelPhase.Intro)ra.SkipIntro();await Frames(3);Call(sa,"EnsureChooserState");Call(sa,"SettleChooserForTest");await Frames(2);
        var allNine=new[]{"GATLING_PEA","TWIN_SUNFLOWER","GLOOM_SHROOM","CATTAIL","WINTER_MELON","GOLD_MAGNET","SPIKEROCK","COB_CANNON"};var chooserHasAll=Fld<bool>(sa,"_chooserHasImitater")&&allNine.All(id=>Call(sa,"ChooserFindSeedById",id)!=null);
        Check("chooser shows all 8 premium grid cards + Imitater button (9 purple)",chooserHasAll,$"imitater={Fld<bool>(sa,"_chooserHasImitater")} missing=[{string.Join(",",allNine.Where(id=>Call(sa,"ChooserFindSeedById",id)==null))}]");await Capture("chooser_all9.png");
        // R152-V1: measure actual reanim-frame opaque bbox at the authored wide-cache-derived
        // relative geometry; pin against original packet_plants 1x cel alpha bounds.
        var packetRenderer=Fld<RuntimeSeedPacketRenderer>(sa,"_packetRenderer");
        var bboxExpected=new Dictionary<string,(float left,float top,float w,float h)>{
            ["MELON_PULT"]=(6f,14f,37f,33f),["WINTER_MELON"]=(6f,12f,37f,35f),["COB_CANNON"]=(3f,19f,44f,26f)};
        var bboxOk=true;var bboxDetail=new List<string>();
        foreach(var id in new[]{"MELON_PULT","WINTER_MELON","COB_CANNON"}){if(!packetRenderer.CachedArt.TryGetValue(id,out var cArt)||!packetRenderer.CardCatalog.TryGet(id,out var cIdent)){bboxOk=false;bboxDetail.Add(id+":cache-missing");continue;}var lay=RuntimeSeedPacketRenderer.ResolveActorArtLayout(cIdent,cArt);var fsx=lay.Width/cArt.NativeWidth;var fsy=lay.Height/cArt.NativeHeight;var bx=lay.Left+cArt.ContentLeft*fsx;var by=lay.Top+cArt.ContentTop*fsy;var bw=(cArt.ContentRight-cArt.ContentLeft)*fsx;var bh=(cArt.ContentBottom-cArt.ContentTop)*fsy;var ex=bboxExpected[id];var good=MathF.Abs(bx-ex.left)<=1f&&MathF.Abs(by-ex.top)<=1f&&MathF.Abs(bw-ex.w)<=1f&&MathF.Abs(bh-ex.h)<=2.25f;bboxOk&=good;var msg=$"{id}:layout=({lay.Left:F2},{lay.Top:F2},{lay.Width:F2},{lay.Height:F2}) native={cArt.NativeWidth}x{cArt.NativeHeight} opaqueBBox=({bx:F2},{by:F2},{bw:F2},{bh:F2}) expected=({ex.left},{ex.top},{ex.w},{ex.h}) ok={good}";bboxDetail.Add(msg);GD.Print("R152CARD "+msg);}
        Check("R152-V1 card reanim WIDE cache opaque bbox pinned to original 1x packet alpha bounds: Melon 37x33, Winter37x35, Cob44x26 (pos/width±1px, height±2.25px for pose difference)",bboxOk,string.Join(" | ",bboxDetail));
        var sel=(List<string>)Fld<object>(sa,"_chooserSelection");foreach(var id in picksA)Call(sa,"ChooserPickSeed",Call(sa,"ChooserFindSeedById",id));Call(sa,"LandAllChooserFlights");Call(sa,"ConfirmChooser",sel.ToList());Call(sa,"AdvanceChooserForTest",200);var g=0;while(ra.Phase!=LevelPhase.Battle&&g++<5000)ra.Step();await Frames(3);SetF(ra,"_battleSun",100000);SetF(ra,"_waveCountdown",1_000_000);SetF(ra,"_skySunCountdown",1_000_000);
        Check("SceneA battle bank shows the six chosen purple target cards with dynamic costs",ra.BattleCards.Count==6&&ra.BattleCards.Select(c=>c.SeedId).SequenceEqual(picksA),$"bank=[{string.Join(",",ra.BattleCards.Select(c=>c.SeedId+":"+c.Cost))}]");await Capture("bank_purple_A.png");
        SpawnBase(ra,"P_08",1,1);SpawnBase(ra,"P_02",2,1);SpawnBase(ra,"P_11",3,1);SpawnBase(ra,"P_40",4,1);SpawnBase(ra,"P_32",5,1);SpawnBase(ra,"P_17",2,2);
        var casesA=new (string Card,string Body,int Col,int Row)[]{("GATLING_PEA",BodyOf("P_41"),1,1),("TWIN_SUNFLOWER",BodyOf("P_42"),2,1),("GLOOM_SHROOM",BodyOf("P_43"),3,1),("CATTAIL",BodyOf("P_44"),2,2),("WINTER_MELON",BodyOf("P_45"),4,1),("GOLD_MAGNET",BodyOf("P_46"),5,1)};
        var allOk=true;var details=new List<string>();
        foreach(var c in casesA){var slot=ra.BattleCards.ToList().FindIndex(x=>x.SeedId==c.Card);ra.SelectBattleCard(slot);var px=BoardGeometry.GridToPixelX(c.Col);var py=BoardGeometry.GridToPixelY(c.Col,c.Row,ra.Plan.Terrain);var mouse=new Vector2(px+15,py+20);SetF(sa,"_demoPointer",(Vector2?)mouse);typeof(LevelScene).GetMethod("UpdatePlantCursorPreview",BF)!.Invoke(sa,new object?[]{(Vector2?)mouse});var ghost=Fld<object>(sa,"_plantCursorGhost");var prev=Fld<object>(sa,"_plantGridPreview");var ghostBody=Prop(ghost,"Body") as ReanimPlayer;var prevBody=Prop(prev,"Body") as ReanimPlayer;var gv=ghostBody?.Definition?.Name??"";var pv=prevBody?.Definition?.Name??"";var ok=(bool)Prop(ghost,"Visible")!&&(bool)Prop(prev,"Visible")!&&(bool)Prop(ghost,"IsConfigured")!&&(bool)Prop(prev,"IsConfigured")!&&gv==c.Body&&pv==c.Body;allOk&=ok;details.Add($"{c.Card}:{gv}/{pv} vis={(bool)Prop(ghost,"Visible")!}/{(bool)Prop(prev,"Visible")!}");ra.CancelBattleSelection();}
        Check("SceneA six purple cards: hand ghost + valid-cell translucent preview configured with own reanim",allOk,string.Join(";",details));
        ra.SelectBattleCard(ra.BattleCards.ToList().FindIndex(x=>x.SeedId=="CATTAIL"));var catMouse=new Vector2(BoardGeometry.GridToPixelX(2)+15,BoardGeometry.GridToPixelY(2,2,ra.Plan.Terrain)+20);SetF(sa,"_demoPointer",(Vector2?)catMouse);typeof(LevelScene).GetMethod("UpdatePlantCursorPreview",BF)!.Invoke(sa,new object?[]{(Vector2?)catMouse});await Capture("ghost_Cattail_valid.png");ra.CancelBattleSelection();sa.QueueFree();await Frames(4);
        // Scene B: Spikerock + Cob + Imitater(target Peashooter).
        var picksB=new[]{"SPIKEROCK","COB_CANNON","IMITATER","KERNEL_PULT","LILY_PAD","PEASHOOTER"};var (sb,rb)=await Boot("B",picksB,"PEASHOOTER");
        Check("SceneB bank includes Imitater(target Peashooter dynamic cost/art), Spikerock, Cob",rb.BattleCards.Any(c=>c.SeedId=="IMITATER"&&c.ImitaterTargetId=="PEASHOOTER"&&c.Cost==100)&&rb.BattleCards.Any(c=>c.SeedId=="SPIKEROCK")&&rb.BattleCards.Any(c=>c.SeedId=="COB_CANNON"));await Capture("bank_purple_B.png");
        SpawnBase(rb,"P_22",1,1);SpawnBase(rb,"P_35",2,4);SpawnBase(rb,"P_35",3,4);
        var casesB=new (string Card,string Body,int Col,int Row)[]{("SPIKEROCK",BodyOf("P_47"),1,1),("COB_CANNON",BodyOf("P_48"),2,4),("IMITATER",BodyOf("P_01"),5,1)};
        var okB=true;details.Clear();foreach(var c in casesB){var slot=rb.BattleCards.ToList().FindIndex(x=>x.SeedId==c.Card);rb.SelectBattleCard(slot);var px=BoardGeometry.GridToPixelX(c.Col);var py=BoardGeometry.GridToPixelY(c.Col,c.Row,rb.Plan.Terrain);var mouse=new Vector2(px+15,py+20);SetF(sb,"_demoPointer",(Vector2?)mouse);typeof(LevelScene).GetMethod("UpdatePlantCursorPreview",BF)!.Invoke(sb,new object?[]{(Vector2?)mouse});var ghost=Fld<object>(sb,"_plantCursorGhost");var prev=Fld<object>(sb,"_plantGridPreview");var gv=((Prop(ghost,"Body") as ReanimPlayer)?.Definition?.Name)??"";var pv=((Prop(prev,"Body") as ReanimPlayer)?.Definition?.Name)??"";var ok=(bool)Prop(ghost,"Visible")!&&(bool)Prop(prev,"Visible")!&&(bool)Prop(ghost,"IsConfigured")!&&gv==c.Body&&pv==c.Body;okB&=ok;details.Add($"{c.Card}:{gv}/{pv} vis={(bool)Prop(ghost,"Visible")!}/{(bool)Prop(prev,"Visible")!}");if(c.Card=="COB_CANNON")await Capture("ghost_Cob_Cannon.png");if(c.Card=="IMITATER")await Capture("ghost_Imitater_Peashooter.png");rb.CancelBattleSelection();}
        Check("SceneB Spikerock/Cob/Imitater: ghosts valid; Imitater ghost uses target Peashooter reanim",okB,string.Join(";",details));
        // R151 V2: invalid-cell check with the demo pointer held stable across rendered frames.
        rb.SelectBattleCard(rb.BattleCards.ToList().FindIndex(x=>x.SeedId=="IMITATER"));
        var invalidMouse=new Vector2(BoardGeometry.GridToPixelX(6)+15,BoardGeometry.GridToPixelY(6,2,rb.Plan.Terrain)+20);
        SetF(sb,"_demoPointer",(Vector2?)invalidMouse);typeof(LevelScene).GetMethod("UpdatePlantCursorPreview",BF)!.Invoke(sb,new object?[]{(Vector2?)invalidMouse});
        var ig=Fld<object>(sb,"_plantCursorGhost");var ip=Fld<object>(sb,"_plantGridPreview");
        Check("Imitater target ghost stays visible on invalid empty pool cell; valid-cell grid preview hidden",(bool)Prop(ig,"Visible")! && !(bool)Prop(ip,"Visible")!, $"ghostVisible={(bool)Prop(ig,"Visible")!} gridVisible={(bool)Prop(ip,"Visible")!}");
        await Capture("ghost_Imitater_invalid_pool.png");rb.CancelBattleSelection();
        // R152 N-01: selecting ordinary Peashooter after Imitater(target Peashooter) reuses the
        // identical target pose key; its ghost/preview materials must be cleared (no bleaching).
        rb.SelectBattleCard(rb.BattleCards.ToList().FindIndex(x=>x.SeedId=="PEASHOOTER"));
        var peaMouse=new Vector2(BoardGeometry.GridToPixelX(6)+15,BoardGeometry.GridToPixelY(6,1,rb.Plan.Terrain)+20);
        SetF(sb,"_demoPointer",(Vector2?)peaMouse);typeof(LevelScene).GetMethod("UpdatePlantCursorPreview",BF)!.Invoke(sb,new object?[]{(Vector2?)peaMouse});
        var pg=Fld<object>(sb,"_plantCursorGhost");var pp=Fld<object>(sb,"_plantGridPreview");var pgBody=Prop(pg,"Body") as ReanimPlayer;var ppBody=Prop(pp,"Body") as ReanimPlayer;
        Check("R152 N-01 ordinary Peashooter ghost/preview after Imitater target ghost: washed Material cleared, no tint leakage",pgBody!=null&&ppBody!=null&&pgBody.Material==null&&ppBody.Material==null&&(bool)Prop(pg,"Visible")!&&(bool)Prop(pp,"Visible")!, $"ghostMat={(pgBody?.Material==null?"null":pgBody!.Material.GetType().Name)} previewMat={(ppBody?.Material==null?"null":ppBody!.Material.GetType().Name)}");
        await Capture("ghost_ordinary_peashooter_after_imitater.png");rb.CancelBattleSelection();
        // Cob READY pulse + cob_launch Foley real cue.
        var cobSlot=rb.BattleCards.ToList().FindIndex(x=>x.SeedId=="COB_CANNON");var planted=rb.TryPlant(cobSlot,2,4);var cobSnap=((IActorCombatBridge)rb.Bridge).SnapshotActors().FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_48");var cob=((ActorSceneBridge)rb.Bridge).TryGetActorState(cobSnap.Handle);for(var i=0;i<625;i++)rb.Step();var cobNode=Fld<Dictionary<long,Actor>>((ActorSceneBridge)rb.Bridge,"_actors")[cob.Handle];var cobBody=cobNode.Sprite!.Body!;var pulseChecked=0;var pulseOk=true;var pulseDetail="";var minGray=1f;var maxGray=0f;
        for(var i=0;i<75;i++){cobNode.SyncVisualFrame();var age=cobNode.HostTick%75;var expected=Math.Clamp(200f*MathF.Abs(37f-age)/37f+55f,55f,255f)/255f;var shown=cobBody.EffectiveTintForTrack("CobCannon_cob");minGray=MathF.Min(minGray,shown.R);maxGray=MathF.Max(maxGray,shown.R);var ok=MathF.Abs(shown.R-expected)<0.003f&&MathF.Abs(shown.G-expected)<0.003f&&MathF.Abs(shown.B-expected)<0.003f&&MathF.Abs(cobBody.Tint.R-1f)<0.001f;foreach(var tn in cobBody.Definition.Tracks.Select(t=>t.Name).Where(n=>n!="CobCannon_cob"&&!string.IsNullOrEmpty(n)).Distinct()){var tc=cobBody.EffectiveTintForTrack(tn);if(MathF.Abs(tc.R-1f)>0.001f||MathF.Abs(tc.G-1f)>0.001f||MathF.Abs(tc.B-1f)>0.001f)ok=false;}if(ok)pulseChecked++;else if(pulseDetail.Length==0)pulseDetail=$"mismatch age={age} exp={expected} got={shown.R} bodyTint={cobBody.Tint.R}";rb.Step();}
        Check("COB READY only CobCannon_cob flashes source GetFlashingColor: gray=clamp(200*abs(37-age)/37+55)/255 (0->1,37->55/255,74->1); other tracks/body stay white",planted&&cob.State==62&&pulseChecked==75&&minGray<0.22f&&maxGray>0.994f,$"state={cob.State} matched={pulseChecked}/75 min={minGray:F4} max={maxGray:F4} {pulseDetail}");
        await Capture("cob_ready_single_track.png");
        var beforeLaunch=rb.Audio.CueLog.Count(x=>x=="cob_launch");var picked=rb.TryPickCobCannonAt(new Vector2(cob.X+30,cob.Y+30));var fired=rb.TryFireCobCannonTargetAt(new Vector2(620,300));
        for(var i=0;i<168;i++)rb.Step();var earlyCues=rb.Audio.CueLog.Count(x=>x=="cob_launch")-beforeLaunch;
        Check("cob_launch NOT fired early at normalized progress<0.48 (first168 firing ticks)",earlyCues==0,$"earlyCues={earlyCues}");
        rb.Step();var cues=rb.Audio.CueLog.Count(x=>x=="cob_launch")-beforeLaunch;
        Check("cob_launch registered Foley row76 source normalized timedEvent0.48 on anim_shooting42f@12 -> tick169",picked&&fired&&cues==1,$"picked={picked} fired={fired} newCues={cues}");
        GD.Print($"R150G SUMMARY width={_w} pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R150G EXCEPTION "+e);GD.Print($"R150G SUMMARY width={_w} pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
