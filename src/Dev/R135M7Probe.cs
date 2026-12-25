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

/// <summary>W5 M7 R135 real LevelScene smoke:5-7 route/pool/plant UMBRELLA_LEAF, Basketball trigger+reflecting block, Bungee bounce.</summary>
public partial class R135M7Probe : Node2D
{
    private string _outDir="work/r135-probe"; private uint _seed=20261225u; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R135 PASS ":"R135 FAIL ")+n+(d.Length>0?" detail="+d:"") );}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance? StateOf(LevelRuntime rt,int h)=>rt.Bridge is ActorSceneBridge b?b.TryGetActorState(h):null;
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--seed="))_seed=uint.Parse(a[7..],CultureInfo.InvariantCulture);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale=0; GetTree().Paused=false; var data=GameDataLoader.LoadEmbedded(); var def=data.GetLevel(47).Definition;
            var profile=new Dictionary<string,object?>{["Name"]="r135",["Language"]="en",["Level"]=47,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3};
            var prof=Path.Combine(_outDir,"r135_profile.json"); File.WriteAllText(prof,JsonSerializer.Serialize(profile)); OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var packed=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")??throw new Exception("no LevelScene"); var scene=packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,"5-7"); typeof(LevelScene).GetField("_seed",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,_seed); AddChild(scene); await Frames(4);
            var rt=(LevelRuntime)typeof(LevelScene).GetField("_runtime",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(scene)!;
            Check("5-7 boots Intro routed roof, pool38 last UMBRELLA_LEAF, no CATAPULT intro",rt.Phase==LevelPhase.Intro&&def.SeedBank.Chooser!.Pool.Count==38&&def.SeedBank.Chooser.Pool[^1]=="UMBRELLA_LEAF"&&def.Waves.Count==30&&def.Waves.FirstCountdown==1800&&def.Waves.Points!.FlagWaves.SequenceEqual(new[]{9,19,29})&&def.Waves.Points.Budgets.All(b=>b.IntroZombie==null),$"phase={rt.Phase} pool={def.SeedBank.Chooser?.Pool.Count} waves={def.Waves.Count} preview={rt.StreetPreview?.Count} mix={(rt.StreetPreview==null?"":string.Join(",",rt.StreetPreview.Entries.Where(e=>e.Count>0).Select(e=>e.ActorId+"x"+e.Count)))}");
            var chosen=new[]{"SUNFLOWER","WALL_NUT","TALL_NUT","CABBAGE_PULT","KERNEL_PULT","UMBRELLA_LEAF"}; rt.SkipIntro(); Check("5-7 reaches Chooser pool38",rt.Phase==LevelPhase.Chooser,$"phase={rt.Phase}"); rt.ConfirmChooser(chosen); var guard=0; while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step(); await Frames(2);
            Check("5-7 Battle chooser6 incl UMBRELLA_LEAF,15 pots,30-wave plan routed",rt.Phase==LevelPhase.Battle&&rt.RoofFlowerPotsPlaced==15&&rt.WaveZombiePlan.Count==30&&rt.BattleCards.Any(c=>c.CardId=="UMBRELLA_LEAF"),$"phase={rt.Phase} pots={rt.RoofFlowerPotsPlaced} cards=[{string.Join(",",rt.BattleCards.Select(c=>c.CardId))}] waves={rt.WaveZombiePlan.Count}");
            typeof(LevelRuntime).GetField("_battleSun",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(rt,500);
            var slot=rt.BattleCards.ToList().FindIndex(c=>c.CardId=="UMBRELLA_LEAF"); var sel=rt.SelectBattleCard(slot); var planted=rt.TryPlantSelected(1,2);
            var us=Snap(rt).FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_38"&&s.Row==2); var u=StateOf(rt,us.Handle);
            Check("real runtime plant UMBRELLA_LEAF cost100 on roof col1 row2: HP300 State0 animBlock clock0 normal layer",sel&&planted&&u is {Health:300,State:0,UmbrellaProjectileLayer:false}&&u.UmbrellaAnimationTime==0&&u.Definition.HasComponent("umbrella")&&rt.Sun==400,$"sel={sel} planted={planted} h={us.Handle} hp={u?.Health} state={u?.State} sun={rt.Sun} z={ActorRenderOrderRules.BattleZIndex(u!)}");
            var cOk=rt.SpawnZombieAtForTest("Z_23",u!.X+150f,2); var cs=Snap(rt).LastOrDefault(s=>s.IsZombie&&s.IsAlive&&s.ActorId=="Z_23"&&s.Row==2); var c=StateOf(rt,cs.Handle);
            var firstBallAt=-1; var ballGuard=0; while(ballGuard++<400){rt.Step(); if(rt.Projectiles.Any(p=>p.ProjectileId=="BASKETBALL")&&firstBallAt<0)firstBallAt=rt.BattleTick; if(u.State!=0||rt.Audio.CueLog.Contains("boing"))break;}
            Check("CATAPULT Basketball reaches UMBRELLA_LEAF: umbrella triggered State40, boing cue, ball removed, plant HP300 intact",cOk&&u.State==40&&u.StateTimer<=5&&!rt.Projectiles.Any(p=>p.ProjectileId=="BASKETBALL")&&rt.Audio.CueLog.Contains("boing")&&u.Health==300,$"state={u.State} timer={u.StateTimer} anim={u.UmbrellaAnimationTime:F3} hp={u.Health} cState={c?.State} boing={rt.Audio.CueLog.Contains("boing")} g={ballGuard}");
            var g1=0; while(u.State!=0&&g1++<100)rt.Step(); Check("UMBRELLA trigger->reflecting41 (projectile layer) -> anim_block completes -> NOTREADY0 normal layer",u.State==0&&!u.UmbrellaProjectileLayer&&u.UmbrellaAnimationTime==0f,$"g={g1} state={u.State} layer={u.UmbrellaProjectileLayer} anim={u.UmbrellaAnimationTime}");
            // second Basketball: wait for spawn, trigger umbrella manually so 5t countdown completes while ball is still in flight -> REFLECTING block.
            var g2=0; while(!rt.Projectiles.Any(p=>p.ProjectileId=="BASKETBALL")&&g2++<500)rt.Step(); var ballp=rt.Projectiles.FirstOrDefault(p=>p.ProjectileId=="BASKETBALL"); var g2b=0; while(ballp!=null&&ballp.X>u.X+30f&&g2b++<250){rt.Step(); ballp=rt.Projectiles.FirstOrDefault(p=>p.ProjectileId=="BASKETBALL");} var ball2=ballp!=null; var uc=u.GetComponent<UmbrellaComponent>()!; var trig2=uc.TryTrigger(u); var g3=0; while(u.State!=UmbrellaComponent.StateReflecting&&g3++<20)rt.Step();
            var reflectingAtBlock=u.State==41&&u.UmbrellaProjectileLayer&&Math.Abs(ActorRenderOrderRules.BattleZIndex(u)-RowBandZ.Projectile(u.Row))==0; var g4=0; while(rt.Projectiles.Any(p=>p.ProjectileId=="BASKETBALL")&&g4++<150)rt.Step();
            Check("second real BASKETBALL blocked in REFLECTING41: projectile layer, splat reflect, ball removed, plant HP300 unchanged",ball2&&trig2&&reflectingAtBlock&&!rt.Projectiles.Any(p=>p.ProjectileId=="BASKETBALL")&&u.Health==300&&rt.Audio.CueLog.Contains("splat"),$"ball2={ball2} trig={trig2} reflecting={reflectingAtBlock} state={u.State} hp={u.Health} uX={u.X} ballX={ballp?.X} g3={g3} g4={g4} g2={g2} g2b={g2b} splat={rt.Audio.CueLog.Contains("splat")}");
            var g5=0; while(u.State!=0&&g5++<100)rt.Step();
            var beforeB=Snap(rt).Where(s=>s.IsZombie).Select(s=>s.Handle).ToHashSet(); var bOk=rt.SpawnZombieAtForTest("Z_21",u.X+30f,2); rt.Step(); var bs=Snap(rt).Where(s=>s.IsZombie&&s.IsAlive&&!beforeB.Contains(s.Handle)).OrderByDescending(s=>s.Handle).FirstOrDefault(); var b=StateOf(rt,bs.Handle); if(b is not null){b.AiEnabled=true;b.BungeePhase=BungeeComponent.Diving;b.Altitude=45f;b.BungeeTargetCol=1;b.Row=2;b.BungeeRelatedHandle=0;} var g6=0; while(b is not null&&!b.BungeeHitUmbrella&&g6++<20)rt.Step();
            Check("real Bungee landing altitude<=40 near UMBRELLA: HitUmbrella true, phase RISING, umbrella Triggered, boing cue",bOk&&b is not null&&b.BungeeHitUmbrella&&b.BungeePhase==BungeeComponent.Rising&&b.Altitude>0&&u.State==40&&rt.Audio.CueLog.Count(c=>c=="boing")>=2,$"bOk={bOk} phase={b?.BungeePhase} hit={b?.BungeeHitUmbrella} alt={b?.Altitude} ustate={u.State} boing={rt.Audio.CueLog.Count(c=>c=="boing")} g={g6}");
            GD.Print($"R135 SUMMARY pass={_passed} fail={_failed} seed={_seed}");
        }
        catch(Exception e){_failed++;GD.Print("R135 EXCEPTION "+e);GD.Print($"R135 SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2); GetTree().Quit(_failed==0?0:1);
    }
}
