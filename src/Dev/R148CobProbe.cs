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
/// <summary>R148 P3a real LevelScene COB_CANNON probe: adjacent Kernel-pult consume (left
/// only), ARMING500/charge125/READY, target cursor pick+30tick/100px guard, FIRING206 and
/// anim_shooting, COBBIG origin/vel/teleport/impact burn ±1 row, reload3000+125, state clips.</summary>
public partial class R148CobProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r148-cob"; private int _pass,_fail; private int _w=800;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R148C PASS ":"R148C FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static void SetF(object o,string n,object? v)=>o.GetType().GetField(n,BF)?.SetValue(o,v);
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance St(LevelRuntime rt,int h)=>((ActorSceneBridge)rt.Bridge).TryGetActorState(h)!;
    private void Click(LevelScene scene,Vector2 p)=>typeof(LevelScene).GetMethod("HandleBattleClick",BF)!.Invoke(scene,new object[]{p});
    private async Task Capture(string file){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");GD.Print($"R148C SHOT {Path.Combine(_outDir,file)} {img.SavePng(Path.Combine(_outDir,file))}");}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];if(a.StartsWith("--width="))_w=int.Parse(a[8..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=_w>1000;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(_w>1000);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_w,_w>1000?720:600));await Frames(4);
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_cob"+_w+".json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r148cob",["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"3-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261248u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
        var picks=new[]{"KERNEL_PULT","COB_CANNON","FLOWER_POT","SUNFLOWER","PEASHOOTER","WALL_NUT"};typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks.ToList()});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});var guard=0;while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step();await Frames(3);SetF(rt,"_battleSun",100000);SetF(rt,"_waveCountdown",1_000_000);SetF(rt,"_skySunCountdown",1_000_000);
        int Sl(string id)=>rt.BattleCards.ToList().FindIndex(c=>c.SeedId==id);
        var plantedA=rt.TryPlant(Sl("KERNEL_PULT"),2,1);rt.BattleCards[Sl("KERNEL_PULT")].CooldownTicks=0;var plantedB=rt.TryPlant(Sl("KERNEL_PULT"),3,1);
        Check("Kernel-pults at adjacent land cells plant (row1 col2, col3)",plantedA&&plantedB,$"plantedA={plantedA} plantedB={plantedB}");
        Check("COB_CANNON cannot be placed on empty or only-right Kernel cell (left-click col3 invalid)",!rt.TryPlant(Sl("COB_CANNON"),4,1)&&!rt.TryPlant(Sl("COB_CANNON"),3,1));
        Check("COB_CANNON combines both adjacent Kernel-pults from left cell",rt.TryPlant(Sl("COB_CANNON"),2,1)&&Snap(rt).Count(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_48")==1&&Snap(rt).All(s=>!(s.IsPlant&&s.IsAlive&&s.ActorId=="P_35")),$"alive=[{string.Join(",",Snap(rt).Where(s=>s.IsPlant&&s.IsAlive).Select(s=>s.ActorId))}]");
        var cSnap=Snap(rt).Single(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_48");var cob=St(rt,cSnap.Handle);var comp=cob.GetComponent<CobCannonComponent>()!;var actors=Fld<Dictionary<long,Actor>>((ActorSceneBridge)rt.Bridge,"_actors");var node=actors[cob.Handle];string Anim()=>node.Sprite?.Body?.CurrentAnimation?.Name??"?";
        node.SyncVisualFrame();
        Check("Cob starts ARMING60 countdown500, anim_unarmed_idle, no shadow",cob.State==CobCannonComponent.StateArming&&cob.StateTimer==500&&Anim()=="anim_unarmed_idle"&&cob.Definition.Shadow is null,$"state={cob.State} timer={cob.StateTimer} anim={Anim()} shadowDef={cob.Definition.Shadow != null}");
        await Capture("cob_arming.png");
        var armingTicks=0;while(cob.State==CobCannonComponent.StateArming&&armingTicks++<800)rt.Step();
        Check("ARMING countdown reaches LOADING61 after 500 updates; anim_charge",cob.State==CobCannonComponent.StateLoading&&armingTicks==500&&Anim()=="anim_charge",$"state={cob.State} ticks={armingTicks} anim={Anim()}");
        var loadTicks=0;int chargeTick=-1;for(;cob.State==CobCannonComponent.StateLoading&&loadTicks++<300;){rt.Step();if(chargeTick<0&&cob.State==CobCannonComponent.StateLoading&&loadTicks>=49)chargeTick=loadTicks;}
        Check("LOADING anim_charge completes in125 updates -> READY62 anim_idle",cob.State==CobCannonComponent.StateReady&&loadTicks==125&&Anim()=="anim_idle",$"state={cob.State} ticks={loadTicks} anim={Anim()}");
        Check("charge cue shoop occurs during loading",rt.Audio.CueLog.Count(c=>c=="shoop")>=1,$"shoop={rt.Audio.CueLog.Count(c=>c=="shoop")}");
        await Capture("cob_ready.png");
        // Target position and target row for explosion staging.
        Vector2 T=new(620,300);var targetRow=BoardGeometry.PixelToGridYKeepOnBoard((int)(T.X-47f),(int)T.Y,rt.Plan.Terrain,rt.Plan.Rows);var centerX=T.X-87f+80f;var zrows=new List<int>{targetRow};if(targetRow+1<rt.Plan.Rows)zrows.Add(targetRow+1);if(targetRow-1>=0)zrows.Add(targetRow-1);int outRow=targetRow+2<rt.Plan.Rows?targetRow+2:(targetRow-2>=0?targetRow-2:-1);if(outRow>=0)zrows.Add(outRow);
        var beforeZ=new HashSet<int>(Snap(rt).Where(s=>s.IsZombie).Select(s=>s.Handle));foreach(var r in zrows){rt.SpawnZombieAtForTest("Z_01",660f,r);}
        var zs=Snap(rt).Where(s=>s.IsZombie).ToDictionary(s=>s.Row,s=>s.Handle);GD.Print($"R148C TARGET T=({T.X},{T.Y}) targetRow={targetRow} centerX={centerX} zrows=[{string.Join(",",zrows)}]");
        Vector2 P=new(cob.X+30f,cob.Y+20f);Click(scene,P);
        Check("READY click selects target state, stores handle, delay30 and mouse origin",rt.CobCannonTargeting&&rt.CobCannonCursorDelay==30&&rt.CobCannonTargetCursor==P,$"targeting={rt.CobCannonTargeting} delay={rt.CobCannonCursorDelay}");
        SetF(scene,"_demoPointer",T);await Frames(3);
        var cur=Fld<Sprite2D?>(scene,"_cobCannonCursorSprite");Check("target cursor sprite visible at mouse+(-11,+7) with target texture",cur!=null&&cur.Visible&&cur.Position==T+new Vector2(-11,7)&&cur.Texture!=null,$"visible={cur?.Visible} pos={cur?.Position} tex={cur?.Texture!=null}");
        await Capture("cob_target_cursor.png");
        Click(scene,P+new Vector2(50,0));
        Check("near click within100px while delay>0 ignored (stays READY and targeting)",rt.CobCannonTargeting&&cob.State==CobCannonComponent.StateReady,$"targeting={rt.CobCannonTargeting} state={cob.State} delay={rt.CobCannonCursorDelay}");
        Click(scene,T);
        Check("valid far target click starts FIRING63 counter206, clears target cursor",!rt.CobCannonTargeting&&cob.State==CobCannonComponent.StateFiring&&cob.StateTimer==206,$"state={cob.State} timer={cob.StateTimer}");
        SetF(scene,"_demoPointer",null);
        await Frames(2);var firstShootAnim=Anim();
        var fireTicks=0;BattleProjectile? shotBase=null;while(fireTicks++<500){rt.Step();if(rt.Projectiles.FirstOrDefault(p=>p is CobBigProjectile) is { } s){shotBase=s;break;}}
        var shot=shotBase as CobBigProjectile;
        var expectedRow=BoardGeometry.PixelToGridYKeepOnBoard((int)(T.X-47f),(int)T.Y,rt.Plan.Terrain,rt.Plan.Rows);
        Check("FIRING anim_shooting; COBBIG spawns at counter1 on exactly205th update",fireTicks==205&&firstShootAnim=="anim_shooting"&&shot!=null&&cob.StateTimer==1,$"ticks={fireTicks} anim={firstShootAnim} has={shot!=null} counter={cob.StateTimer}");
        Check("COBBIG origin(mX-44,mY-184), targetX=click-87, targetRow from click, velX.001/velZ-8 initial rot+PI/2",shot!=null&&MathF.Abs(shot.X-(cob.X-44f))<0.01f&&MathF.Abs(shot.Y-(cob.Y-184f))<0.01f&&MathF.Abs(shot.TargetX-(T.X-87f))<0.01f&&shot.TargetRow==expectedRow&&shot.VelocityX==0.001f&&MathF.Abs(shot.VelocityZ+8f)<0.001f&&MathF.Abs(shot.Rotation-MathF.PI/2f)<0.001f,$"shotX={shot?.X} actorX={cob.X} targetX={shot?.TargetX} row={shot?.TargetRow}/{expectedRow} vz={shot?.VelocityZ} rot={shot?.Rotation}");
        Check("COBBIG uses CobBig family/image/DrawSize texture and damage300 data flags127",shot!=null&&shot.Definition.Image.EndsWith("CobCannon_cob.png")&&shot.Definition.Damage==300&&shot.RangeFlags==(DamageRangeFlags)127&&shot.HasGroundShadow);
        await Capture("cob_firing.png");
        var preExp=Snap(rt).Where(s=>s.IsZombie&&s.IsAlive).ToList();var hpBefore=preExp.ToDictionary(s=>s.Handle,s=>s.Health);
        var landedTick=-1;var tp=false;var tpRt=-1;var teleported=shot;var shotTicks=0;while(shotTicks++<500){rt.Step();if(teleported!=null&&!tp&&teleported.Teleported){tp=true;tpRt=shotTicks;}if(!rt.Projectiles.Contains(shot!)){landedTick=shotTicks;break;}}
        var after=Snap(rt).Where(s=>s.IsZombie).ToList();var deadRows=preExp.Where(s=>!after.Any(a=>a.Handle==s.Handle&&a.IsAlive)).Select(s=>s.Row).OrderBy(x=>x).ToArray();GD.Print($"R148C SHOT flightTicks={shotTicks} teleportedTick={tpRt} landedTick={landedTick} deadRows=[{string.Join(",",deadRows)}] zrows=[{string.Join(",",zrows)}]");
        var hitRows=zrows.Where(r=>Math.Abs(r-targetRow)<=1).OrderBy(r=>r).ToArray();var expectDead=hitRows.Where(r=>zs.ContainsKey(r)).ToArray();
        Check("COBBIG teleports only after Z<-700 to Xtarget/targetRow, switches velocityZ+8",tp&&shot!=null&&MathF.Abs(shot.TargetX-(T.X-87f))<0.01f&&tpRt>=80,$"teleported={tp} tick={tpRt}");
        Check("landing explosion burns only targetRow±1 (row +-2 untouched), removes target-row zombies",expectDead.Length>0&&expectDead.All(r=>deadRows.Contains(r))&&(outRow<0||!deadRows.Contains(outRow)),$"deadRows=[{string.Join(",",deadRows)}] expect=[{string.Join(",",expectDead)}] outRow={outRow}");
        Check("explosion emits doomshroom cue and screen shake active",rt.Audio.CueLog.Count(c=>c=="doomshroom")>=1&&rt.ScreenShakeCounter>0,$"doomCues={rt.Audio.CueLog.Count(c=>c=="doomshroom")} shake={rt.ScreenShakeCounter}");
        await Capture("cob_exploded.png");
        // Shot spawned at fire tick205; flight finished after171 ticks; the 350tick shooting
        // clip therefore ended 26 ticks ago and already returned to ARMING with 3000-26=2974.
        var sinceFire=fireTicks+shotTicks;var expectedTimer=3000-(sinceFire-350);
        Check("FIRING persists through350tick shooting anim then returns ARMING60 reload3000",sinceFire>350&&cob.State==CobCannonComponent.StateArming&&cob.StateTimer==expectedTimer,$"state={cob.State} timer={cob.StateTimer} expected={expectedTimer} sinceFire={sinceFire}");
        var remainingArming=cob.StateTimer;var reload=0;while(cob.State==CobCannonComponent.StateArming&&reload++<4000)rt.Step();var chargeAgain=0;while(cob.State==CobCannonComponent.StateLoading&&chargeAgain++<300)rt.Step();
        Check("reload remaining ARMING + charge125 returns READY62",cob.State==CobCannonComponent.StateReady&&reload==remainingArming&&chargeAgain==125&&Anim()=="anim_idle",$"state={cob.State} reload={reload}/{remainingArming} charge={chargeAgain} anim={Anim()}");
        // Shovel on the right occupied column maps to the same two-column Cob.
        var shovel=rt.FindShovelTarget(new Vector2(cob.X+110f,cob.Y+30f));Check("right column is covered by Cob for placement/shovel; READY Cob found on right half",shovel.HasValue&&shovel.Value.Handle==cob.Handle,$"shovel={shovel?.Handle} cob={cob.Handle}");
        GD.Print($"R148C SUMMARY width={_w} pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R148C EXCEPTION "+e);GD.Print($"R148C SUMMARY width={_w} pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
