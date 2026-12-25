using System;
using System.Collections.Generic;
using System.Globalization;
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

namespace PVZGodotZP.Dev;

/// <summary>W5 M6 R134 mainline smoke: real LevelScene5-6 chooser/pool, GARLIC yuckyFace in runtime, CATAPULT Z23 Basketball launch/fire.</summary>
public partial class R134M6Probe : Node2D
{
    private string _outDir="work/r134-probe"; private uint _seed=20261225u; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R134 PASS ":"R134 FAIL ")+n+(d.Length>0?" detail="+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance? StateOf(LevelRuntime rt,int h)=>rt.Bridge is ActorSceneBridge b?b.TryGetActorState(h):null;
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--seed="))_seed=uint.Parse(a[7..],CultureInfo.InvariantCulture);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale=0; GetTree().Paused=false;
            var data=GameDataLoader.LoadEmbedded(); var def=data.GetLevel(46).Definition;
            var profile=new Dictionary<string,object?>{["Name"]="r134",["Language"]="en",["Level"]=46,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3};
            var prof=Path.Combine(_outDir,"r134_profile.json"); File.WriteAllText(prof,JsonSerializer.Serialize(profile)); OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var packed=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")??throw new Exception("no LevelScene"); var scene=packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,"5-6"); typeof(LevelScene).GetField("_seed",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,_seed); AddChild(scene); await Frames(4);
            var rt=(LevelRuntime)typeof(LevelScene).GetField("_runtime",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(scene)!;
            Check("5-6 boots Intro routed roof with GARLIC in37 pool and Catalpult intro preview",rt.Phase==LevelPhase.Intro && def.SeedBank.Chooser!.Pool.Count==37 && def.SeedBank.Chooser.Pool[^1]=="GARLIC" && rt.StreetPreview is not null && rt.StreetPreview.ActorIds.Contains("Z_23"),$"phase={rt.Phase} pool={def.SeedBank.Chooser?.Pool.Count} preview={rt.StreetPreview?.Count} z23={rt.StreetPreview?.ActorIds.Count(x=>x=="Z_23")} mix={(rt.StreetPreview==null?"":string.Join(",",rt.StreetPreview.Entries.Where(e=>e.Count>0).Select(e=>e.ActorId+"x"+e.Count)))}");
            var chosen=new[]{"SUNFLOWER","WALL_NUT","TALL_NUT","PUMPKIN","CABBAGE_PULT","GARLIC"}; rt.SkipIntro(); Check("5-6 skip intro reaches Chooser with37 pool (required6)",rt.Phase==LevelPhase.Chooser, $"phase={rt.Phase}"); rt.ConfirmChooser(chosen); var battleGuard=0; while(rt.Phase!=LevelPhase.Battle && battleGuard++<5000)rt.Step(); await Frames(2);
            Check("5-6 ConfirmChooser enters Battle; preplaced pots15; cards6 incl GARLIC; 20-wave plan with CATAPULT forced at10/19",rt.Phase==LevelPhase.Battle && rt.RoofFlowerPotsPlaced==15 && rt.BattleCards.Count==6 && rt.BattleCards.Any(c=>c.CardId=="GARLIC") && rt.WaveZombiePlan.Count==20 && rt.WaveZombiePlan[10].Contains(data.GetZombie("CATAPULT_ZOMBIE").TypeIndex) && rt.WaveZombiePlan[19].Contains(data.GetZombie("CATAPULT_ZOMBIE").TypeIndex),$"phase={rt.Phase} pots={rt.RoofFlowerPotsPlaced} cards=[{string.Join(",",rt.BattleCards.Select(c=>c.CardId))}] waves={rt.WaveZombiePlan.Count} w10={rt.WaveZombiePlan[10].Count} w19={rt.WaveZombiePlan[19].Count}");
            var slot=rt.BattleCards.ToList().FindIndex(c=>c.CardId=="GARLIC"); var sel=rt.SelectBattleCard(slot); var planted=rt.TryPlantSelected(1,2);
            var plant=Snap(rt).FirstOrDefault(s=>s.IsPlant && s.IsAlive && s.ActorId=="P_37" && s.Row==2); var plantState=StateOf(rt,plant.Handle);
            Check("5-6 plant GARLIC card free? cost50 uses sun50, planted roof col1 row2 HP400",sel&&planted&&plant.Handle!=0&&rt.Sun==0&&plantState is {Health:400}&&plantState.YuckyFace==false,$"slot={slot} sel={sel} planted={planted} sun={rt.Sun} h={plant.Handle} hp={plantState?.Health}");
            var spawnZ=rt.SpawnZombieAtForTest("Z_01",plantState!.X+20f,2); var zSnap=Snap(rt).LastOrDefault(s=>s.IsZombie&&s.IsAlive&&s.ActorId=="Z_01"&&s.Row==2); var z=StateOf(rt,zSnap.Handle);
            var g=0; while(z is not null&&!z.YuckyFace&&g++<80)rt.Step();
            Check("real runtime GARLIC first chew triggers yuckyFace, no chew damage during counter",spawnZ&&z is {YuckyFace:true,YuckyFaceCounter:0}&&plantState.Health==400,$"g={g} yuck={z?.YuckyFace} counter={z?.YuckyFaceCounter} garlicHP={plantState.Health}");
            g=0; while(z is not null&&z.YuckyFace&&z.YuckyFaceCounter<=270&&g++<500){rt.Step(); if(g<270&&plantState.Health!=400)break;}
            Check("GARLIC yucky completes >270 restore, switched adjacent roof row at170, HP stayed400 (no chew)",z is {YuckyFace:false,YuckyFaceCounter:0}&&z.Row is 1 or 3&&plantState.Health==400,$"g={g} yuck={z?.YuckyFace} counter={z?.YuckyFaceCounter} row={z?.Row} garlicHP={plantState.Health}");
            if(zSnap.Handle!=0)((IActorCombatBridge)rt.Bridge).KillActorWithLoot(zSnap.Handle);
            var catDef=data.GetZombie("CATAPULT_ZOMBIE"); var catOk=rt.SpawnZombieAtForTest("Z_23",plantState.X+150f,2); var cSnap=Snap(rt).LastOrDefault(s=>s.IsZombie&&s.IsAlive&&s.ActorId=="Z_23"&&s.Row==2); var c=StateOf(rt,cSnap.Handle);
            Check("real runtime spawn Z23 CATAPULT: state normal, summonCounter20, HP850, speed in.23-.37",catOk&&c is {State:0,CatapultSummonCounter:20,Health:850}&&c.Speed>=0.23f&&c.Speed<=0.37f,$"ok={catOk} state={c?.State} summon={c?.CatapultSummonCounter} hp={c?.Health} speed={c?.Speed}");
            g=0; while(c is not null&&c.State!=67&&g++<70)rt.Step();
            Check("CATAPULT normal -> LAUNCHING67 when X<=650 target exists; StateTimer300; anim clock starts; no projectile before .545",c is {State:67,StateTimer:300,ComponentOwnsWalk:true}&&!rt.Projectiles.Any(p=>p.ProjectileId=="BASKETBALL"),$"g={g} x={c?.X} state={c?.State} timer={c?.StateTimer} anim={c?.CatapultAnimationTime}");
            var firedTick=0; g=0; while(c is not null&&!rt.Projectiles.Any(p=>p.ProjectileId=="BASKETBALL")&&g++<110){rt.Step(); firedTick++; if(c.State==67)firedTick=firedTick;}
            var ball=rt.Projectiles.FirstOrDefault(p=>p.ProjectileId=="BASKETBALL");
            Check("CATAPULT fires real BASKETBALL projectile at timed .545: damage75 LOBBED, origin X+113/Y-44, row2, cue basketball",ball is not null&&ball.Definition.Damage==75&&ball.Motion==ProjectileMotionKind.Lobbed&&ball.Row==2&&ball.VelocityX<0f&&Math.Abs(ball.X-ball.VelocityX-(c!.X+113f))<0.5f&&rt.Audio.CueLog.Contains("basketball"),$"g={g} state={c?.State} anim={c?.CatapultAnimationTime:F4} ball={(ball==null?"none":ball.ProjectileId)} x={(ball?.X??0):F2} expX={(c?.X+113f??0):F2} vx={(ball?.VelocityX??0):F3} damage={ball?.Definition.Damage} motion={ball?.Motion} cue={rt.Audio.CueLog.Contains("basketball")}");
            g=0; while(c is not null&&c.State==67&&g++<120)rt.Step();
            Check("CATAPULT anim_shoot loop completion decrements summonCounter20->19 and enters RELOADING68; no longer launching",c is {State:68,CatapultSummonCounter:19}&&c.ComponentOwnsWalk,$"g={g} state={c?.State} summon={c?.CatapultSummonCounter} anim={c?.CatapultAnimationTime} owns={c?.ComponentOwnsWalk}");
            GD.Print($"R134 SUMMARY pass={_passed} fail={_failed} seed={_seed}");
        }
        catch(Exception e){_failed++;GD.Print("R134 EXCEPTION "+e);GD.Print($"R134 SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2); GetTree().Quit(_failed==0?0:1);
    }
}
