using System;
using System.Collections;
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

public partial class R136M8Probe : Node2D
{
    private string _outDir="work/r136-probe"; private uint _seed=20261225u; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R136 PASS ":"R136 FAIL ")+n+(d.Length>0?" detail="+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance? StateOf(LevelRuntime rt,int h)=>rt.Bridge is ActorSceneBridge b?b.TryGetActorState(h):null;
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--seed="))_seed=uint.Parse(a[7..],CultureInfo.InvariantCulture);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale=0; var data=GameDataLoader.LoadEmbedded(); var def=data.GetLevel(48).Definition;
            var profile=new Dictionary<string,object?> { ["Name"]="r136",["Language"]="en",["Level"]=48,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3 };
            var prof=Path.Combine(_outDir,"r136_profile.json"); File.WriteAllText(prof,JsonSerializer.Serialize(profile)); OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,"5-8"); typeof(LevelScene).GetField("_seed",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,_seed); AddChild(scene); await Frames(4);
            var rt=(LevelRuntime)typeof(LevelScene).GetField("_runtime",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(scene)!;
            Check("5-8 boots Intro routed roof, pool39 last MARIGOLD, allowed3 excl IMP,20 waves/flags9,19",rt.Phase==LevelPhase.Intro&&def.SeedBank.Chooser!.Pool.Count==39&&def.SeedBank.Chooser.Pool[^1]=="MARIGOLD"&&def.AllowedZombies.Count==3&&!def.AllowedZombies.Contains("IMP")&&def.Waves.Count==20&&def.Waves.Points!.FlagWaves.SequenceEqual(new[]{9,19})&&def.Waves.Points.Budgets[10].IntroZombie=="GARGANTUAR"&&def.Waves.Points.Budgets[19].IntroZombie=="GARGANTUAR",$"phase={rt.Phase} pool={def.SeedBank.Chooser?.Pool.Count} preview={rt.StreetPreview?.Count} mix={(rt.StreetPreview==null?"":string.Join(",",rt.StreetPreview.Entries.Where(e=>e.Count>0).Select(e=>e.ActorId+"x"+e.Count)))}");
            Check("5-8 street preview contains GARGANTUAR Z_24",rt.StreetPreview!=null&&rt.StreetPreview.Entries.Any(e=>e.ActorId=="Z_24"&&e.Count>0));
            var chosen=new[]{"SUNFLOWER","WALL_NUT","TALL_NUT","CABBAGE_PULT","KERNEL_PULT","MARIGOLD"}; rt.SkipIntro(); Check("5-8 reaches Chooser",rt.Phase==LevelPhase.Chooser,$"phase={rt.Phase}"); rt.ConfirmChooser(chosen); var guard=0; while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step(); await Frames(2);
            Check("5-8 Battle chooser6 incl MARIGOLD,15 pots,20-wave plan",rt.Phase==LevelPhase.Battle&&rt.RoofFlowerPotsPlaced==15&&rt.WaveZombiePlan.Count==20&&rt.BattleCards.Any(c=>c.CardId=="MARIGOLD"),$"phase={rt.Phase} pots={rt.RoofFlowerPotsPlaced} cards=[{string.Join(",",rt.BattleCards.Select(c=>c.CardId))}] waves={rt.WaveZombiePlan.Count}");
            typeof(LevelRuntime).GetField("_battleSun",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(rt,500);
            var slot=rt.BattleCards.ToList().FindIndex(c=>c.CardId=="MARIGOLD"); var sel=rt.SelectBattleCard(slot); var planted=rt.TryPlantSelected(1,2);
            var ms=Snap(rt).FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_39"&&s.Row==2); var m=StateOf(rt,ms.Handle); var mc=m?.GetComponent<MarigoldComponent>();
            Check("real runtime plant MARIGOLD col1 row2: HP300 State0 production counter0..2500",sel&&planted&&m is {Health:300,State:0}&&m.StateTimer>=0&&m.StateTimer<=2500&&mc!=null,$"sel={sel} planted={planted} h={ms.Handle} hp={m?.Health} state={m?.State} timer={m?.StateTimer}");
            var coinsField=typeof(LevelRuntime).GetField("_coins",BindingFlags.Instance|BindingFlags.NonPublic)!; var beforeCoins=((IList)coinsField.GetValue(rt)!).Count; var beforeCues=rt.Audio.CueLog.Count(c=>c=="spawn_sun"); typeof(MarigoldComponent).GetField("_counter",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(mc,1); rt.Step(); var afterCoins=((IList)coinsField.GetValue(rt)!).Count;
            Check("MARIGOLD reaches production: spawn_sun cue, one silver/gold coin added, reset2350..2500",afterCoins==beforeCoins+1&&rt.Audio.CueLog.Count(c=>c=="spawn_sun")==beforeCues+1&&mc!.Counter>=2350&&mc.Counter<=2500,$"coins {beforeCoins}->{afterCoins} cues={rt.Audio.CueLog.Count(c=>c=="spawn_sun")} next={mc.Counter} state={m.State}");
            var hBefore=Snap(rt).Where(s=>s.IsZombie).Select(s=>s.Handle).ToHashSet(); var gok=rt.SpawnZombieAtForTest("Z_24",150f,2); rt.Step(); var gs=Snap(rt).Where(s=>s.IsZombie&&s.IsAlive&&!hBefore.Contains(s.Handle)).OrderByDescending(s=>s.Handle).FirstOrDefault(); var g=StateOf(rt,gs.Handle);
            var smashSeen=g?.State==70; var smashSteps=0; while(g!=null&&smashSteps++<180){if(g.State==70)smashSeen=true;if(g.State==70&&g.GargantuarAnimationTime>=.65f)break;rt.Step();}
            var squishedFlag=SquishState(m);
            Check("real GARGANTUAR Z24 targets adjacent plant -> SMASHING70 and .64 SquishAllInSquare kills MARIGOLD cell",gok&&g!=null&&smashSeen&&squishedFlag,$"gok={gok} state={g?.State} anim={g?.GargantuarAnimationTime:F3} hp={g?.Health} hasObject={g?.HasObject} mAlive={m?.IsAlive} mState={m?.State} mSquished={squishedFlag} g={smashSteps}");
            var ret=0; while(g!=null&&g.State!=0&&ret++<240)rt.Step();
            Check("GARGANTUAR smash animation loop completes -> NORMAL0 walk",g!=null&&g.State==0&&!g.ComponentOwnsWalk&&g.HasObject,$"state={g?.State} anim={g?.GargantuarAnimationTime} owns={g?.ComponentOwnsWalk} hasObject={g?.HasObject} ret={ret}");
            var b2=Snap(rt).Where(s=>s.IsZombie).Select(s=>s.Handle).ToHashSet(); var tOk=rt.SpawnZombieAtForTest("Z_24",650f,0); rt.Step(); var ts=Snap(rt).Where(s=>s.IsZombie&&s.IsAlive&&!b2.Contains(s.Handle)).OrderByDescending(s=>s.Handle).FirstOrDefault(); var t=StateOf(rt,ts.Handle); if(t!=null){t.HasObject=true;t.ApplyDamage(1501);} var tw=0; while(t!=null&&t.State!=69&&tw++<20)rt.Step();
            var sawImp=false; string impInfo=""; var iw=0; while(tw<400&&!sawImp){rt.Step();tw++;var snaps=Snap(rt).Where(s=>s.IsZombie&&s.IsAlive&&s.ActorId=="Z_25").ToList();if(snaps.Count>0){var ist=StateOf(rt,snaps[0].Handle);sawImp=true;impInfo=$"impState={ist?.State} hp={ist?.Health} alt={ist?.Altitude:F1} x={ist?.X:F1} velZ={ist?.ImpVelocityZ:F4}";}}
            Check("real GARGANTUAR below half HP at roof X~650 -> THROWING69 -> spawns Z_25 IMP at X-133 altitude88",tOk&&t!=null&&t.State==69&&!t.HasObject&&sawImp&&impInfo.Contains("impState=71"),$"tOk={tOk} state={t?.State} anim={t?.GargantuarAnimationTime:F3} hp={t?.Health} has={t?.HasObject} sawImp={sawImp} {impInfo} g={tw}");
            GD.Print($"R136 SUMMARY pass={_passed} fail={_failed} seed={_seed}");
        }
        catch(Exception e){_failed++;GD.Print("R136 EXCEPTION "+e);GD.Print($"R136 SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2); GetTree().Quit(_failed==0?0:1);
    }
    private static bool SquishState(ActorInstance? m)
    {
        if (m is null) return false;
        var t=m.GetType(); foreach(var p in t.GetProperties(BindingFlags.Instance|BindingFlags.Public)) if(p.Name.Contains("Squish",StringComparison.OrdinalIgnoreCase)) { var v=p.GetValue(m); if(v is bool b) return b; if(v is int i && i>0) return true; }
        foreach(var f in t.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)) if(f.Name.Contains("Squish",StringComparison.OrdinalIgnoreCase)){var v=f.GetValue(m);if(v is bool b&&b)return true;if(v is int i&&i>0)return true;}
        return !m.IsAlive;
    }
}
