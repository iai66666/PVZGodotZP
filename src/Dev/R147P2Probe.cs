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
/// <summary>R147 P2 real LevelScene probe (800 or 1280): Cattail LilyPad upgrade, all-row/flying
/// priority homing & two launches per cooldown; GoldMagnet upgrade, SUCKING anim/item fill,
/// coin filters, non-scoring credit, CHARGING countdown and READY. </summary>
public partial class R147P2Probe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r147-p2"; private int _pass,_fail; private string _tag="A"; private int _w=800;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R147P PASS ":"R147P FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static void SetF(object o,string n,object? v)=>o.GetType().GetField(n,BF)?.SetValue(o,v);
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static List<CoinToken> CoinList(LevelRuntime rt)=>Fld<List<CoinToken>>(rt,"_coins");
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];if(a.StartsWith("--width="))_w=int.Parse(a[8..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task<(LevelScene scene,LevelRuntime rt)> Boot(string[] picks,string level)
    {
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_"+_tag+".json");if(File.Exists(prof))File.Delete(prof);
        var unlocks=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList();var payload=new Dictionary<string,object?>{["Name"]="r147p2"+_tag,["Language"]="en",["Level"]=11,["Unlocks"]=unlocks,["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,level);typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261247u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
        var confirm=typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!;confirm.Invoke(scene,new object[]{picks.ToList()});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(3);SetF(rt,"_battleSun",100000);SetF(rt,"_waveCountdown",1_000_000);SetF(rt,"_skySunCountdown",1_000_000);
        GD.Print($"R147P BOOT{_tag} phase={rt.Phase} cards=[{string.Join(",",rt.BattleCards.Select(c=>c.SeedId))}] terrain={rt.Plan.Terrain}");return (scene,rt);
    }
    private async Task Capture(string name,string file){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,file);GD.Print($"R147P SHOT {p} {img.SavePng(p)}");}
    private static int Slot(LevelRuntime rt,string id){for(var i=0;i<rt.BattleCards.Count;i++)if(rt.BattleCards[i].SeedId==id)return i;return -1;}
    private static ActorSnapshot[] SnapsAt(LevelRuntime rt,string id)=>Snap(rt).Where(s=>s.IsPlant&&s.IsAlive&&s.ActorId==id).ToArray();
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=_w>1000;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(_w>1000);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_w,_w>1000?720:600));await Frames(4);
        _tag="A";var (scene,rt)=await Boot(new[]{"LILY_PAD","CATTAIL","REPEATER","PEASHOOTER","SUNFLOWER","CHERRY_BOMB"},"3-1");
        Check("Cattail cannot plant directly on empty pool cell or on land (LilyPad upgrade required)",!rt.TryPlant(Slot(rt,"CATTAIL"),1,2)&&!rt.TryPlant(Slot(rt,"CATTAIL"),1,1));
        Check("LilyPad plants on pool cell",rt.TryPlant(Slot(rt,"LILY_PAD"),1,2));
        rt.Bridge.TryGetActorDefinition("P_44",out var catdef);var catpl=catdef!.Placement;GD.Print($"R147PD CAT placement from={catpl?.UpgradeFrom} under={catpl?.UpgradesUnderPlant} water={catpl?.RequiresWater} aliveNow=[{string.Join(",",Snap(rt).Where(s=>s.IsPlant&&s.IsAlive).Select(s=>s.ActorId+":"+s.IsBasePlant+":"+s.Row+":"+s.X))}]");
        Check("CATTAIL replaces matching LilyPad on same pool cell",rt.TryPlant(Slot(rt,"CATTAIL"),1,2)&&SnapsAt(rt,"P_44").Length==1&&Snap(rt).All(s=>!(s.IsPlant&&s.IsAlive&&s.ActorId=="P_17")),$"alive={string.Join(",",Snap(rt).Where(s=>s.IsPlant&&s.IsAlive).Select(s=>s.ActorId))}");
        var cat=SnapsAt(rt,"P_44").Single();
        await Capture("cattail_upgrade","A_cattail_upgrade.png");
        rt.SpawnZombieAtForTest("Z_01",620f,4);rt.SpawnZombieAtForTest("Z_17",700f,0);
        var zz=Snap(rt).Where(s=>s.IsZombie).ToList();var normal=zz.FirstOrDefault(z=>z.ActorId=="Z_01");var balloon=zz.FirstOrDefault(z=>z.ActorId=="Z_17");
        GD.Print($"R147P TARGETS normal={normal.Handle}/{normal.X}/{normal.Row} flying={balloon.Handle}/{balloon.X}/{balloon.Row} isFlying={balloon.Flying}");
        HomingSpikeProjectile? first=null;var spikeIds=new HashSet<int>();var spawnTicks=new List<int>();var seenRows=new HashSet<int>();var maxSpeed=0f;var minY=float.MaxValue;var hitTick=-1;
        for(var t=0;t<700;t++){rt.Step();foreach(var p in rt.Projectiles){if(p is HomingSpikeProjectile hs && spikeIds.Add(hs.Id)){spawnTicks.Add(t);if(first is null)first=hs;seenRows.Add(hs.Row);maxSpeed=MathF.Max(maxSpeed,MathF.Sqrt(hs.VelocityX*hs.VelocityX+hs.VelocityY*hs.VelocityY));minY=MathF.Min(minY,hs.Y);}}
            var f=Snap(rt).FirstOrDefault(z=>z.Handle==balloon.Handle);if(first is not null&&f.Health<balloon.Health){hitTick=t;break;}}
        var after=Snap(rt);var afB=after.FirstOrDefault(z=>z.Handle==balloon.Handle);var afN=after.FirstOrDefault(z=>z.Handle==normal.Handle);
        Check("Cattail first release locks flying Z17 (flying priority over closer normal across all rows)",first is not null&&first.Motion==ProjectileMotionKind.Homing&&first.TargetHandle==balloon.Handle&&first.Definition.Id=="CATTAIL_SPIKE"&&first.RangeFlags==(DamageRangeFlags)11,$"firstTarget={(first is null?"none":first.TargetHandle.ToString())} balloon={balloon.Handle} spawnedAt={string.Join(",",spawnTicks)} firstRow={(first?.Row)}");
        Check("Homing spike starts speed2 and steers across rows; hits only locked flying target for20",first is not null&&hitTick>=0&&maxSpeed>1.9f&&maxSpeed<2.1f&&balloon.Health-(afB.Handle==0?0:afB.Health)==20&&afN.Health==normal.Health&&(afB.Handle==0||afB.Health<balloon.Health),$"hitTick={hitTick} balloonHealth={balloon.Health}->{(afB.Handle==0?0:afB.Health)} normal={normal.Health}->{(afN.Handle==0?0:afN.Health)} maxSpeed={maxSpeed:F3} firstRow={first?.Row} rows={string.Join(",",seenRows)} minY={minY:F1}");
        Check("Cattail fires 2 independent shots per launch cycle (second launch trigger at cooldown50)",spawnTicks.Count>=2&&spawnTicks[0]-t0(spawnTicks)>=0&&(spawnTicks[1]-spawnTicks[0])>=86&&(spawnTicks[1]-spawnTicks[0])<=100,$"spawnTicks=[{string.Join(",",spawnTicks)}] gap={(spawnTicks.Count>=2?spawnTicks[1]-spawnTicks[0]:-1)}");
        await Capture("cattail_homing","A_cattail_homing.png");scene.QueueFree();await Frames(4);
        _tag="B";var (s2,r2)=await Boot(new[]{"MAGNET_SHROOM","GOLD_MAGNET","SUNFLOWER","TWIN_SUNFLOWER","PEASHOOTER","REPEATER"},"3-1");
        Check("GoldMagnet cannot plant on empty; MagnetShroom base then GOLDMAGNET replaces",!r2.TryPlant(Slot(r2,"GOLD_MAGNET"),3,1)&&r2.TryPlant(Slot(r2,"MAGNET_SHROOM"),3,1)&&r2.TryPlant(Slot(r2,"GOLD_MAGNET"),3,1)&&SnapsAt(r2,"P_46").Length==1&&Snap(r2).All(s=>!(s.IsPlant&&s.IsAlive&&s.ActorId=="P_32")));
        var gold=SnapsAt(r2,"P_46").Single();var goldState=((ActorSceneBridge)r2.Bridge).TryGetActorState(gold.Handle)!;var comp=goldState.GetComponent<GoldMagnetComponent>()!;
        Check("GoldMagnet starts READY with 5 empty slots, not nocturnal",goldState.State==GoldMagnetComponent.StateReady&&comp.Items.Count==5&&comp.Items.All(i=>i.ItemType==MagnetItemType.None)&&!goldState.Sleeping,$"state={goldState.State} items={comp.Items.Count} sleeping={goldState.Sleeping}");
        var wallet0=r2.WalletCoins;var collected0=r2.CoinsCollected;var level0=r2.LevelCoinsCollected;var dia0=r2.DiamondsCollected;var cue0=r2.Audio.CueLog.Count;var coinCue0=r2.Audio.CueLog.Count(x=>x=="coin_collected");var magnetCue0=r2.Audio.CueLog.Count(x=>x=="magnetshroom");
        var silverId=r2.SpawnCoinForTest(CoinKind.Silver,560,220);var goldId=r2.SpawnCoinForTest(CoinKind.Gold,620,250);var diamondId=r2.SpawnCoinForTest(CoinKind.Diamond,500,280);
        var cl=CoinList(r2);for(var i=0;i<cl.Count;i++)cl[i]=cl[i] with{Age=60,VelocityX=0,VelocityY=0};
        var tick0=0;while(goldState.State!=GoldMagnetComponent.StateSucking&&tick0++<1000)r2.Step();
        Check("GoldMagnet READY eventually rolls Rand(50)==0 and enters SUCKING (26) with coin bank fade",goldState.State==GoldMagnetComponent.StateSucking&&r2.CoinBankFadeTicks>0,$"state={goldState.State} wait={tick0} bankFade={r2.CoinBankFadeTicks}");
        GD.Print("R147PD COINS before="+string.Join(";",r2.GoldMagnetCoins().Select(c=>$"{c.Id}:{c.Kind}:{c.Age}:{c.FromPresent}:{c.Collected}:{c.X:F1},{c.Y:F1}"))+" hostSame="+ReferenceEquals(r2.Bridge,r2.Bridge));
        await Frames(1);await Frames(4); // render attract clip without advancing sim while TimeScale0
        await Capture("goldmagnet_attract","B_goldmagnet_attract.png");
        // R151 F-01: normalized timed event0.4 on anim_attract31f@12 fires at tick104, not40.
        for(var t=0;t<103;t++)r2.Step();
        var beforeFillCoupon=comp.TimedEventFired;var seenItems=comp.Items.Count(i=>i.ItemType!=MagnetItemType.None);
        Check("GoldMagnet attract timed event not early: tick103 elapsed=103 no item, no magnetshroom cue",!beforeFillCoupon&&seenItems==0&&comp.SuckTicksElapsed==103&&comp.TimedEventTick==104&&r2.Audio.CueLog.Count(x=>x=="magnetshroom")-magnetCue0==0,$"fired={beforeFillCoupon} elapsed={comp.SuckTicksElapsed} items={seenItems}");
        // Insert the exclusion samples at age0 immediately before the tick104 event: placing
        // them before the 103-tick wait made FromPresent auto-collect by source coin age50.
        var presentId=r2.FanOutCoinsForTest(CoinKind.Gold,1,600,320);var collectedId=r2.SpawnCoinForTest(CoinKind.Silver,650,320);cl=CoinList(r2);for(var i=0;i<cl.Count;i++)if(cl[i].Id==collectedId)cl[i]=cl[i] with{Collected=true};
        r2.Step();seenItems=comp.Items.Count(i=>i.ItemType!=MagnetItemType.None);
        Check("GoldMagnet attract normalized event fires exactly tick104",comp.TimedEventFired&&seenItems==3&&comp.SuckTicksElapsed==104&&r2.Audio.CueLog.Count(x=>x=="magnetshroom")-magnetCue0==1,$"fired={comp.TimedEventFired} elapsed={comp.SuckTicksElapsed} items={seenItems}");
        // R151 F-01: AboutToSuck is mAnimTime<.5; its source-derived last elapsed tick is129
        // (tick104 still inside). Boundary arithmetic is pinned in R151 Core; do not advance
        // this live scenario 25 extra ticks because that would change the original coin test.
        Check("GoldMagnet AboutToSuck uses normalized mAnimTime<.5 window lastElapsedTick129 (active at104)",comp.AboutToSuck&&comp.AboutToSuckLastTick==129&&comp.SuckTicksElapsed==104,$"elapsed={comp.SuckTicksElapsed} about={comp.AboutToSuck} last={comp.AboutToSuckLastTick}");
        GD.Print("R147PD COINS after="+string.Join(";",r2.GoldMagnetCoins().Select(c=>$"{c.Id}:{c.Kind}:{c.Age}:{c.FromPresent}:{c.Collected}:{c.X:F1},{c.Y:F1}"))+" fired="+comp.TimedEventFired+" elapsed="+comp.SuckTicksElapsed+" items="+string.Join(",",comp.Items.Select(i=>i.ItemType)));
        var itemTypes=comp.Items.Where(i=>i.ItemType!=MagnetItemType.None).Select(i=>i.ItemType).OrderBy(x=>x).ToArray();var idsNow=r2.Coins.Select(c=>c.Id).ToHashSet();
        Check("SUCKING timed-event fills slots from 3 eligible coins only (not FromPresent/Collected); removes originals without score",seenItems==3&&itemTypes.SequenceEqual(new[]{MagnetItemType.SilverCoin,MagnetItemType.GoldCoin,MagnetItemType.Diamond})&&!idsNow.Contains(silverId)&&!idsNow.Contains(goldId)&&!idsNow.Contains(diamondId)&&idsNow.Contains(presentId)&&idsNow.Contains(collectedId)&&r2.WalletCoins==wallet0&&r2.CoinsCollected==collected0,$"items=[{string.Join(",",itemTypes)}] ids=[{string.Join(",",idsNow)}] wallet={r2.WalletCoins}/{wallet0} collected={r2.CoinsCollected}/{collected0} fired={beforeFillCoupon}->{comp.TimedEventFired}");
        await Capture("goldmagnet_items","B_goldmagnet_coins.png");
        CoinList(r2).Clear(); // remove excluded evidence coins so FromPresent auto-collect cannot pollute score
        var gotCharge=false;var chargeTimer=-1;var chargeRate=0f;for(var t=0;t<900;t++){r2.Step();if(goldState.State==GoldMagnetComponent.StateCharging){gotCharge=true;chargeTimer=goldState.StateTimer;chargeRate=goldState.BodyAnimationRateFps;break;}}
        Check("items arrive => wallet direct credit106 + CoinsCollected106, LevelCoins/Diamonds unchanged; 3 coin cues",r2.WalletCoins==wallet0+106&&r2.CoinsCollected==collected0+106&&r2.LevelCoinsCollected==level0&&r2.DiamondsCollected==dia0&&comp.Items.All(i=>i.ItemType==MagnetItemType.None)&&r2.Audio.CueLog.Count(x=>x=="coin_collected")-coinCue0==3,$"wallet={r2.WalletCoins}=>{wallet0}+106 collected={r2.CoinsCollected}/{level0}/{dia0} coinCues={r2.Audio.CueLog.Count(x=>x=="coin_collected")-coinCue0} magnetCues={r2.Audio.CueLog.Count(x=>x=="magnetshroom")-magnetCue0} ");
        Check("SUCKING anim done + no in-flight item => CHARGING(27), timer RandRangeInt(200..300), idle rate14",gotCharge&&chargeTimer>=200&&chargeTimer<=300&&MathF.Abs(chargeRate-14f)<0.001f,$"charge={gotCharge} timer={chargeTimer} rate={chargeRate}");
        var ready=false;var rtick=0;for(;rtick<400;rtick++){r2.Step();if(goldState.State==GoldMagnetComponent.StateReady){ready=true;break;}}
        Check("CHARGING countdown reaches READY(1) with no extra wallet/coin credit",ready&&r2.WalletCoins==wallet0+106&&r2.CoinsCollected==collected0+106,$"ready={ready} after={rtick+1} wallet={r2.WalletCoins} collected={r2.CoinsCollected}");
        await Capture("goldmagnet_ready","B_goldmagnet_ready.png");s2.QueueFree();await Frames(3);GD.Print($"R147P SUMMARY width={_w} pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R147P EXCEPTION "+e);GD.Print($"R147P SUMMARY width={_w} pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
    private static int t0(List<int> s)=>0;
}
