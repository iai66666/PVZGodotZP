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
    private static (double S,double V,double Luma) HsvStats(Image img,Rect2I r){double s=0,v=0,l=0;int n=0;for(int y=r.Position.Y;y<r.End.Y;y++)for(int x=r.Position.X;x<r.End.X;x++){if(x<0||y<0||x>=img.GetWidth()||y>=img.GetHeight())continue;var c=img.GetPixel(x,y);float mx=MathF.Max(c.R,MathF.Max(c.G,c.B)),mn=MathF.Min(c.R,MathF.Min(c.G,c.B));s+=mx<=0?0:(mx-mn)/mx;v+=mx;l+=0.299*c.R+0.587*c.G+0.114*c.B;n++;}return(s/n,v/n,l/n);}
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
        // R151 V-F1 blocker: prove the FilterEffect actually reaches the on-screen single-pass
        // draw. Spawn a normal Peashooter beside the copy, wait for morph clouds to clear, then
        // compare screenshot pixels/HSV (not just a material object/uniform).
        rt.Bridge.Spawn(new ActorSpawnRequest("P_01",BoardGeometry.GridToPixelX(4),BoardGeometry.GridToPixelY(4,1,rt.Plan.Terrain),1,true,false,string.Empty,Array.Empty<string>()));
        for(var settle=0;settle<320;settle++)rt.Step();
        targetNode?.SyncVisualFrame();var normalSnap=Snap(rt).First(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_01"&&s.Handle!=targetSnap.Handle);var normalNode=actors[normalSnap.Handle];normalNode.SyncVisualFrame();await Frames(2);
        var rootBody=targetNode?.Sprite?.Body;var rootMaterial=rootBody?.Material;var actualPass=ReferenceEquals(rootMaterial,bodyMat);
        Check("V-F1 filter material is the actual single-pass ReanimPlayer.Material used on screen",actualPass,$"bodyMat={bodyMat!=null} rootMaterial={(rootMaterial==null?"null":rootMaterial.GetType().Name)} same={actualPass} tintR={rootBody?.Tint.R}");
        await Capture("imitater_wash_compare.png");var pimg=GetViewport().GetTexture()!.GetImage();
        // Viewport canvas transform maps logical world coords to screenshot pixels (800 identity;
        // 1280 widescreen may scale/offset). Sampling untransformed logical coords at1280
        // previously compared two background rectangles (less/full stats identical false red).
        // Use the actual CanvasItem screen transforms of both Actor nodes: at1280 widescreen
        // the logical world is camera/letterbox transformed, so state.X is not screenshot X.
        var tScreen=targetNode!.GetScreenTransform();var nScreen=normalNode.GetScreenTransform();var vis=GetViewport().GetVisibleRect().Size;var fx=pimg.GetWidth()/vis.X;var fy=pimg.GetHeight()/vis.Y;GD.Print($"R149I SAMPLE2 viewport={vis} image={pimg.GetWidth()}x{pimg.GetHeight()} tScreen={tScreen.Origin} nScreen={nScreen.Origin} tCanvas={targetNode.GlobalPosition} nCanvas={normalNode.GlobalPosition}");
        // Actor root local origin maps to the visible plant body around +40,+40 logical; scale
        // window stretch fx/fy only if GetScreenTransform is still logical viewport space.
        var tOrigin=tScreen.Origin;var nOrigin=nScreen.Origin;var sx=tScreen.Scale.X;var sy=tScreen.Scale.Y;
        // If screen transform origin is in logical space (< image width/1.1 at wide), apply stretch.
        if(pimg.GetWidth()>900 && tOrigin.X<600){tOrigin*=fx;nOrigin*=fy;tOrigin.Y*=fy;nOrigin.Y*=fy;sx*=fx;sy*=fy;}
        var vx=MathF.Max(1f,MathF.Abs(sx));var vy=MathF.Max(1f,MathF.Abs(sy));var cp=tOrigin+new Vector2(40*vx,40*vy);var np=nOrigin+new Vector2(40*vx,40*vy);
        var copyRect=new Rect2I((int)(cp.X-40*vx),(int)(cp.Y-45*vy),(int)(75*vx),(int)(90*vy));var normalRect=new Rect2I((int)(np.X-40*vx),(int)(np.Y-45*vy),(int)(75*vx),(int)(90*vy));
        var cs=HsvStats(pimg,copyRect);var ns=HsvStats(pimg,normalRect);GD.Print($"R149I SAMPLE viewport={GetViewport().GetVisibleRect().Size} scale=({vx:F2},{vy:F2}) copyRect={copyRect} normalRect={normalRect}");
        Check("V-F1 on-screen copy is washed-out hsl(l*1.8,s*.2): screenshot region substantially less saturated/brighter than normal Peashooter",cs.S<ns.S-0.05&&cs.Luma>ns.Luma+0.03,$"copyXY=({tar.X:F1},{tar.Y:F1}) normalXY=({normalSnap.X:F1},{normalSnap.Y:F1}) copyHSV S={cs.S:F3} V={cs.V:F3} L={cs.Luma:F3}; normal S={ns.S:F3} V={ns.V:F3} L={ns.Luma:F3}");
        // Functional target: spawn zombie in same row and observe real PEA projectile.
        rt.SpawnZombieAtForTest("Z_01",620f,1);var sawPea=false;for(var i=0;i<500&&!sawPea;i++){rt.Step();sawPea=rt.Projectiles.Any(p=>p.ProjectileId=="PEA");}
        Check("morphed Imitater behaves as functional Peashooter (fires PEA at real Z01)",sawPea,$"sawPea={sawPea}");
        // R151 less-washed branch on the real display material: switch only the copy's target
        // discriminator to a source LESS target and let the normal per-frame Actor sync apply it.
        tar!.ImitaterTargetId="SQUASH";targetNode?.SyncVisualFrame();await Frames(2);targetNode?.SyncVisualFrame();
        var lessMat=targetNode?.Sprite?.Body?.ImitaterFilterMaterial;var lessOnScreen=ReferenceEquals(targetNode?.Sprite?.Body?.Material,lessMat);
        await Capture("imitater_less_wash_on_screen.png");var limg=GetViewport().GetTexture()!.GetImage();var ls=HsvStats(limg,copyRect);
        Check("less-washed source branch hsl(l*1.2,s*.3) reaches screen: uniform1.2/.3, root material active, region less washed than normal but different from full washed",lessOnScreen&&MathF.Abs((float)lessMat!.GetShaderParameter("lum_mul")-1.2f)<.001f&&MathF.Abs((float)lessMat.GetShaderParameter("sat_mul")-.3f)<.001f&&ls.S<ns.S&&ls.S>cs.S&&ls.Luma>ns.Luma&&ls.Luma<cs.Luma,$"onScreen={lessOnScreen} lum={lessMat.GetShaderParameter("lum_mul")} sat={lessMat.GetShaderParameter("sat_mul")} lessHSV S={ls.S:F3} V={ls.V:F3} L={ls.Luma:F3}; full S={cs.S:F3} L={cs.Luma:F3}; normal S={ns.S:F3} L={ns.Luma:F3}");
        // R151 D3/F-04 real reselect history: confirm above wrote LastImitaterTargetId; open a
        // brand-new LevelScene on same profile and drive ordinary BeginChooserReselect/flights.
        var savedProfile=UserProfileStore.LoadOrCreate();var diskPicks=UserProfileStore.LoadLastSeedChoice(savedProfile);var diskTarget=UserProfileStore.LoadLastSeedChoiceTarget(savedProfile);
        Check("last-pick history persists IMITATER target on disk with ordered seed ids",diskPicks.Contains("IMITATER")&&diskTarget=="PEASHOOTER",$"picks=[{string.Join(",",diskPicks)}] target={diskTarget}");
        scene.QueueFree();await Frames(5);
        var scene2=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene2,"2-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene2,20261250u);AddChild(scene2);await Frames(5);var rt2=Fld<LevelRuntime>(scene2,"_runtime");if(rt2.Phase==LevelPhase.Intro)rt2.SkipIntro();await Frames(3);Call(scene2,"EnsureChooserState");Call(scene2,"SettleChooserForTest");await Frames(2);
        Check("new chooser loaded saved target for reselect",Fld<string>(scene2,"_chooserLastPicksImitaterTarget")=="PEASHOOTER");
        Call(scene2,"BeginChooserReselect");var rrTicks=0;while(rrTicks++<300&&(Fld<bool>(scene2,"_chooserReselectActive")||Fld<int>(scene2,"_chooserSeedsInFlight")>0||Fld<int>(scene2,"_chooserSeedsInBank")<6))Call(scene2,"AdvanceChooserForTest",1);
        var sel2=(List<string>)Fld<object>(scene2,"_chooserSelection");var seed2=Call(scene2,"ChooserFindSeedById","IMITATER");var tgt2=Fld<string>(seed2,"ImitaterTargetId");
        Check("real Reselect launches all saved cards including Imitater with restored target (no silent launch++/drop)",rrTicks<300&&sel2.Contains("IMITATER")&&tgt2=="PEASHOOTER"&&Fld<int>(scene2,"_chooserSeedsInBank")==6&&!Fld<bool>(scene2,"_chooserReselectActive"),$"ticks={rrTicks} bank={Fld<int>(scene2,"_chooserSeedsInBank")} selection=[{string.Join(",",sel2)}] target={tgt2} launched={Fld<int>(scene2,"_chooserReselectLaunched")}/{Fld<int>(scene2,"_chooserReselectPlanned")}");
        await Capture("imitater_reselect_complete.png");
        Call(scene2,"ConfirmChooser",sel2.ToList());Call(scene2,"AdvanceChooserForTest",200);var guard2=0;while(rt2.Phase!=LevelPhase.Battle&&guard2++<5000)rt2.Step();var ic2=rt2.BattleCards.FirstOrDefault(c=>c.SeedId=="IMITATER");
        Check("reselect -> Let's Rock -> Battle keeps Imitater target Peashooter dynamic cost100",rt2.Phase==LevelPhase.Battle&&ic2!=null&&ic2.ImitaterTargetId=="PEASHOOTER"&&ic2.Cost==100&&rt2.BattleCards.Count==6,$"card={ic2?.SeedId}/{ic2?.ImitaterTargetId}/{ic2?.Cost} cards={rt2.BattleCards.Count}");
        GD.Print($"R149I SUMMARY width={_w} pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R149I EXCEPTION "+e);GD.Print($"R149I SUMMARY width={_w} pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
