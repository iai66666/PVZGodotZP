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
/// <summary>R149 P49 real LevelScene probe: chooser ImitaterDialog modal grid -> target pick ->
/// bank target-cost card -> confirm target carried -> TryPlant creates Imitater template with
/// target rules/cost ->200t countdown -> anim_explode ->120t -> real target actor with washed
/// filter -> functional Peashooter. Also verifies target save field at runtime snapshot level.</summary>
public partial class R149ImitaterProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r149-imitater"; private int _pass,_fail; private int _w=800;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R149I PASS ":"R149I FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static void SetF(object o,string n,object? v)=>o.GetType().GetField(n,BF)?.SetValue(o,v);
    private static T Prop<T>(object o,string n)=>((T?)o.GetType().GetProperty(n,BF)?.GetValue(o))??throw new Exception("prop "+n);
    private static object Call(object o,string n,params object?[] args)=>o.GetType().GetMethod(n,BF)!.Invoke(o,args)!;
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance St(LevelRuntime rt,int h)=>((ActorSceneBridge)rt.Bridge).TryGetActorState(h)!;
    private async Task Capture(string file){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");GD.Print($"R149I SHOT {Path.Combine(_outDir,file)} {img.SavePng(Path.Combine(_outDir,file))}");}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];if(a.StartsWith("--width="))_w=int.Parse(a[8..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=_w>1000;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(_w>1000);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_w,_w>1000?720:600));await Frames(4);
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_imitater"+_w+".json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r149",["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"2-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261249u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(3);
        Call(scene,"EnsureChooserState");Call(scene,"SettleChooserForTest");await Frames(2);
        Check("real chooser interactive contains Imitater button after all unlocked",rt.Phase==LevelPhase.Chooser&&Fld<bool>(scene,"_chooserHasImitater")&&Fld<object>(scene,"_chooserUiPhase").ToString()=="Interactive",$"phase={rt.Phase} has={Fld<bool>(scene,"_chooserHasImitater")} ui={Fld<object>(scene,"_chooserUiPhase")}");
        var button=(Rect2)Call(scene,"ChooserImitaterRect");
        Call(scene,"HandleChooserPointerDown",button.GetCenter());Call(scene,"HandleChooserPointerUp",button.GetCenter());
        Check("Imitater button opens modal dialog (not plain pick)",Fld<bool>(scene,"_chooserImitaterDialogOpen")&&((System.Collections.IList)Fld<object>(scene,"_chooserSelection")).Count==0,$"open={Fld<bool>(scene,"_chooserImitaterDialogOpen")} sel={string.Join(",",(IEnumerable<string>)Fld<object>(scene,"_chooserSelection"))}");
        await Capture("imitater_dialog.png");
        // Target seed index0 = PEASHOOTER in the dialog grid; real pointer click selects it.
        var dpos=(Vector2)Call(scene,"ChooserImitaterDialogSeedPosition",0);Call(scene,"HandleChooserPointerDown",dpos+new Vector2(25,35));Call(scene,"HandleChooserPointerUp",dpos+new Vector2(25,35));
        var sel=(List<string>)Fld<object>(scene,"_chooserSelection");var targetNow=Prop<string>(scene,"ChooserImitaterTargetId");
        Check("dialog target click PEASHOOTER sets mImitaterType, closes dialog and banks Imitater",!Fld<bool>(scene,"_chooserImitaterDialogOpen")&&targetNow=="PEASHOOTER"&&sel.Contains("IMITATER"),$"target={targetNow} sel=[{string.Join(",",sel)}]");
        await Capture("imitater_bank_target.png");
        // Add five other ordinary cards via the same ChooserPickSeed flow, then land all flights.
        foreach(var id in new[]{"SUNFLOWER","WALL_NUT","POTATO_MINE","SNOW_PEA","REPEATER"}){var seed=Call(scene,"ChooserFindSeedById",id);if(seed!=null)Call(scene,"ChooserPickSeed",seed);}Call(scene,"LandAllChooserFlights");
        Check("five more cards fill required six; Imitater kept target",sel.Count>=6&&sel.Contains("IMITATER")&&Prop<string>(scene,"ChooserImitaterTargetId")=="PEASHOOTER",$"sel=[{string.Join(",",sel)}]");
        // Runtime chooser snapshot field while still in chooser carries target for resume.
        var snapOk=rt.TryCaptureMidlevelSnapshot(out var chooserSnap,out var capErr,sel,Prop<string>(scene,"ChooserImitaterTargetId"));
        var snapJson=chooserSnap==null?"":LevelRuntime.SerializeMidlevelSnapshot(chooserSnap);
        Check("chooser-phase midlevel snapshot carries Imitater target",snapOk&&chooserSnap!=null&&chooserSnap.ChooserImitaterTargetId=="PEASHOOTER"&&snapJson.Contains("PEASHOOTER"),$"ok={snapOk} err={capErr} field={chooserSnap?.ChooserImitaterTargetId}");
        Call(scene,"ConfirmChooser",sel.ToList());Call(scene,"AdvanceChooserForTest",200);var guard=0;while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step();await Frames(3);SetF(rt,"_battleSun",100000);SetF(rt,"_waveCountdown",1_000_000);SetF(rt,"_skySunCountdown",1_000_000);
        var ic=rt.BattleCards.FirstOrDefault(c=>c.SeedId=="IMITATER");var pea=data.GetPlant("PEASHOOTER");
        Check("confirm carries target to BattleCardState: Cost/Recharge from target, actor remains P_49",rt.Phase==LevelPhase.Battle&&ic!=null&&ic.ImitaterTargetId=="PEASHOOTER"&&ic.Cost==pea.Cost&&ic.RechargeTicks==pea.RechargeTicks&&ic.ActorId=="P_49",$"card={ic?.SeedId}/{ic?.ActorId}/{ic?.ImitaterTargetId} cost={ic?.Cost}/{pea.Cost} rec={ic?.RechargeTicks}/{pea.RechargeTicks}");
        var slot=rt.BattleCards.ToList().FindIndex(c=>c.SeedId=="IMITATER");var sun0=rt.Sun;var planted=rt.TryPlant(slot,2,1);
        var initial=Snap(rt).Where(s=>s.IsPlant&&s.IsAlive).ToList();var orig=initial.FirstOrDefault(s=>s.ActorId=="P_49");var st=orig.Handle==0?null:St(rt,orig.Handle);
        Check("Imitater plants using target(Peashooter) rules: spawns P49 template with target marker, target cost/recharge charged once",planted&&orig.Handle!=0&&st!=null&&st.ActorId.Value=="P_49"&&st.ImitaterTargetId=="PEASHOOTER"&&!st.IsImitaterCopy&&sun0-rt.Sun==pea.Cost&&ic!.CooldownTicks>0&&st.BodyAnimationRateFps>=25f&&st.BodyAnimationRateFps<=30f,$"planted={planted} actor={orig.ActorId} target={st?.ImitaterTargetId} cost={sun0-rt.Sun} cooldown={ic?.CooldownTicks} fps={st?.BodyAnimationRateFps}");
        Check("initial Imitater countdown200, not target behaviour yet (no shooter component)",st!=null&&st.StateTimer==200&&st.State==0&&!st.HasComponent("shooter"),$"state={st?.State} timer={st?.StateTimer}");
        var arming=0;while(st!=null&&st.State!=ImitaterComponent.StateMorphing&&arming++<400)rt.Step();
        Check("Imitater reaches STATE_IMITATER_MORPHING after200 updates",st!=null&&st.State==ImitaterComponent.StateMorphing&&arming==200,$"arming={arming} state={st?.State}");
        for(var i=0;i<60;i++)rt.Step();var actors=Fld<Dictionary<long,Actor>>((ActorSceneBridge)rt.Bridge,"_actors");var morphNode=orig.Handle==0?null:actors.GetValueOrDefault(orig.Handle);
        Check("morphing plays anim_explode tick-driven; at60ticks still Imitater",st!=null&&st.State==ImitaterComponent.StateMorphing&&morphNode?.Sprite?.Body?.CurrentAnimation?.Name=="anim_explode",$"state={st?.State} anim={morphNode?.Sprite?.Body?.CurrentAnimation?.Name} rem={st?.GetComponent<ImitaterComponent>()?.MorphAnimTicksRemaining}");
        await Capture("imitater_morphing.png");
        var morphTicks=60;while(orig.Handle!=0&&Snap(rt).Any(s=>s.Handle==orig.Handle&&s.IsAlive)&&morphTicks++<400)rt.Step();
        var after=Snap(rt).Where(s=>s.IsPlant&&s.IsAlive).ToList();var targetSnap=after.FirstOrDefault(s=>s.ActorId=="P_01");var tar=targetSnap.Handle==0?null:St(rt,targetSnap.Handle);
        Check("ImitaterMorph removes P49 and spawns target P01 Peashooter at same cell after120 morph ticks",after.Count(s=>s.ActorId=="P_49")==0&&targetSnap.Handle!=0&&tar!=null&&MathF.Abs(tar.X-orig.X)<0.1f&&tar.Row==orig.Row&&morphTicks<=122,$"morphTicks={morphTicks} alive=[{string.Join(",",after.Select(s=>s.ActorId))}] target={tar?.ActorId}");
        Check("morphed target is marked IsImitaterCopy with target id; target default HP/behaviour active, no double charge",tar!=null&&tar.IsImitaterCopy&&tar.ImitaterTargetId=="PEASHOOTER"&&tar.Health==300&&tar.HasComponent("shooter")&&sun0-rt.Sun==pea.Cost,$"copy={tar?.IsImitaterCopy} target={tar?.ImitaterTargetId} hp={tar?.Health} shooter={tar?.HasComponent("shooter")} sunSpent={sun0-rt.Sun}");
        var targetNode=targetSnap.Handle==0?null:actors.GetValueOrDefault(targetSnap.Handle);targetNode?.SyncVisualFrame();var bodyMat=targetNode?.Sprite?.Body?.ImitaterFilterMaterial;
        Check("washed-out filter material applied to target body after morph (lum1.8/sat0.2)",bodyMat!=null&&MathF.Abs((float)bodyMat.GetShaderParameter("lum_mul")-1.8f)<0.001f&&MathF.Abs((float)bodyMat.GetShaderParameter("sat_mul")-0.2f)<0.001f,$"mat={bodyMat!=null} lum={bodyMat?.GetShaderParameter("lum_mul")} sat={bodyMat?.GetShaderParameter("sat_mul")}");
        await Capture("imitater_morphed_peashooter.png");
        // Functional target: spawn zombie in same row and observe real PEA projectile.
        rt.SpawnZombieAtForTest("Z_01",620f,1);var sawPea=false;for(var i=0;i<500&&!sawPea;i++){rt.Step();sawPea=rt.Projectiles.Any(p=>p.ProjectileId=="PEA");}
        Check("morphed Imitater behaves as functional Peashooter (fires PEA at real Z01)",sawPea,$"sawPea={sawPea}");
        GD.Print($"R149I SUMMARY width={_w} pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R149I EXCEPTION "+e);GD.Print($"R149I SUMMARY width={_w} pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
