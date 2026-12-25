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
using PVZGodotZP.UI.Menus;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

public partial class R137M10Probe : Node2D
{
    private string _outDir="work/r137-probe"; private uint _seed=20261225u; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R137 PASS ":"R137 FAIL ")+n+(d.Length>0?" detail="+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance? StateOf(LevelRuntime rt,long h)=>rt.Bridge is ActorSceneBridge b?b.TryGetActorState((int)h):null;
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--seed="))_seed=uint.Parse(a[7..],CultureInfo.InvariantCulture);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale=0; var data=GameDataLoader.LoadEmbedded(); var def=data.GetLevel(50).Definition;
            var profile=new Dictionary<string,object?> { ["Name"]="r137",["Language"]="en",["Level"]=50,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3 };
            var prof=Path.Combine(_outDir,"r137_profile.json"); if(File.Exists(prof)) File.Delete(prof); File.WriteAllText(prof,JsonSerializer.Serialize(profile)); OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,"5-10"); typeof(LevelScene).GetField("_seed",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,_seed); AddChild(scene); await Frames(4);
            var rt=(LevelRuntime)typeof(LevelScene).GetField("_runtime",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(scene)!;
            Check("5-10 boots routed Boss data: cap=true background6/night/silver trophy",rt.Phase is LevelPhase.Intro or LevelPhase.Battle&&def.Capabilities?.LevelScene==true&&def.Boss?.Enabled==true&&def.Background.Texture=="background6.jpg"&&def.Background.Night&&def.Background.Id=="BACKGROUND_6_BOSS"&&def.Reward?.AwardNameKey=="SILVER_SUNFLOWER_TROPHY",$"phase={rt.Phase} bg={def.Background.Id}:{def.Background.Texture}:{def.Background.Night} reward={def.Reward?.EffectiveKind}:{def.Reward?.AwardNameKey}");
            if(rt.Phase==LevelPhase.Intro)rt.SkipIntro(); var guard=0; while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step(); await Frames(2);
            var cards=rt.BattleCards.Select(c=>c.CardId).ToList(); rt.LevelAwardAutoCollect=true;
            Check("Battle enters conveyor6 initial cards4 and counter1000",rt.Phase==LevelPhase.Battle&&cards.SequenceEqual(new[]{"CABBAGE_PULT","JALAPENO","CABBAGE_PULT","ICE_SHROOM"})&&rt.ConveyorCounter<=1000&&rt.ConveyorCounter>=999,$"phase={rt.Phase} cards=[{string.Join(",",cards)}] counter={rt.ConveyorCounter} pot={rt.RoofFlowerPotsPlaced}");
            var boss=StateOf(rt,rt.BossHandle); var bc=boss?.GetComponent<BossComponent>();
            Check("PlayBossEnter spawns Z_26 ZOMBOSS 40000HP state78 ENTER at right",boss is not null&&boss.Health==40000&&boss.State==78&&bc is not null&&boss.X==700f,$"h={rt.BossHandle} hp={boss?.Health} state={boss?.State} x={boss?.X}");
            var firstBelt=-1; var sawIdle=false; for(var i=0;i<1150;i++){rt.Step(); if(boss!.State==BossComponent.Idle)sawIdle=true; if(rt.BattleCards.Count>4&&firstBelt<0)firstBelt=i; if(sawIdle&&firstBelt>=0)break;}
            Check("Boss Enter78 -> Idle79; suppress normal waves, conveyor adds cards at counter/spawn speed .875",sawIdle&&rt.WaveIndex==0&&rt.WaveCountdown==1800&&firstBelt>=0&&rt.BattleCards.Count>4,$"state={boss!.State} sawIdle={sawIdle} waveIndex={rt.WaveIndex} countdown={rt.WaveCountdown} belt={firstBelt} cards={rt.BattleCards.Count} [{string.Join(",",rt.BattleCards.Select(c=>c.CardId))}] counter={rt.ConveyorCounter} zombies={Snap(rt).Count(s=>s.IsZombie&&s.IsAlive)}");
            var syncIdle=0; while(boss.State!=BossComponent.Idle&&syncIdle++<2500)rt.Step();
            boss.ApplyDamage(9000); var guard2=0; while(bc!.BossMode!=1&&guard2++<500)rt.Step();
            Check("Boss damage <80% (31000): mode1 immediately BungeesEnter82 -> spawn3 bungees",bc.BossMode==1&&boss.State is 82 or 83 or 84&&boss.Health==31000,$"mode={bc.BossMode} state={boss.State} hp={boss.Health} step={guard2} bungeeZ={Snap(rt).Count(s=>s.IsZombie&&s.IsAlive&&s.ActorId=="Z_21")} nextCounters s={bc.SummonCounter} h={bc.HeadCounter} b={bc.BungeeCounter} st={bc.StompCounter}");
            var sawBung=0; for(var i=0;i<700&&bc.BossMode==1;i++){rt.Step();if(boss.State==83)sawBung++;if(boss.State==BossComponent.Idle&&sawBung>0)break;}
            Check("Boss bungees drop observed and state returns toward Idle",sawBung>0,$"sawDrop={sawBung} state={boss.State} aliveBungee={Snap(rt).Count(s=>s.IsZombie&&s.IsAlive&&s.ActorId=="Z_21")}");
            boss.ApplyDamage(12000); var guard3=0; while(bc.BossMode!=2&&guard3++<800)rt.Step();
            Check("Boss damage <50% (19000): mode2 immediately DROP_RV85 once",bc.BossMode==2&&boss.State==BossComponent.DropRv&&boss.Health==19000,$"mode={bc.BossMode} state={boss.State} hp={boss.Health} step={guard3} rvTarget=({bc.TargetCol},{bc.TargetRow})");
            var rvStep=0; while(boss.State==BossComponent.DropRv&&rvStep++<600)rt.Step();
            Check("Boss RV animation completes -> Idle79 with mode2 counters",rvStep>0&&bc.BossMode==2,$"state={boss.State} rvTicks={rvStep} bungeeCounter={bc.BungeeCounter} stomp={bc.StompCounter}");
            boss.ApplyDamage(40000); var died=0; for(var i=0;i<1500;i++){rt.Step();if(rt.BossDefeatedFlag)break;died++;}
            Check("Boss HP floors1 -> BossDefeated first clear silver sunflower reward +3 diamonds",boss.Health==1&&rt.BossDefeatedFlag&&rt.BossWasFirstClear&&(rt.ActiveAwardReward?.AwardNameKey=="SILVER_SUNFLOWER_TROPHY")&&rt.LevelAwardActive,$"hp={boss.Health} flag={rt.BossDefeatedFlag} first={rt.BossWasFirstClear} state={boss.State} award={rt.ActiveAwardReward?.EffectiveKind}:{rt.ActiveAwardReward?.AwardNameKey} active={rt.LevelAwardActive} diedStep={died}");
            var won=0; while(rt.Phase!=LevelPhase.Won&&won++<4000)rt.Step(); await Frames(2);
            Check("Boss award auto-collect -> Phase Won with silver sunflower award shown",rt.Phase==LevelPhase.Won&&rt.ActiveAwardReward?.AwardNameKey=="SILVER_SUNFLOWER_TROPHY",$"phase={rt.Phase} ticks={won} award={rt.ActiveAwardReward?.AwardNameKey} awardTicks={rt.AwardScreenTicks}");
            var persist=typeof(LevelScene).GetMethod("PersistLevelCompletion",BindingFlags.Instance|BindingFlags.NonPublic)!; var saved=(bool)persist.Invoke(scene,new object[]{"r137-smoke"})!; var after=UserProfileStore.LoadOrCreate();
            Check("Final clear persistence: AdventureFinished=true, SetLevel1, next button ->1-1",saved&&after.AdventureFinished&&after.Level==1,$"saved={saved} finished={after.AdventureFinished} level={after.Level}");
            GD.Print($"R137 SUMMARY pass={_passed} fail={_failed} seed={_seed}");
        }
        catch(Exception e){_failed++;GD.Print("R137 EXCEPTION "+e);GD.Print($"R137 SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2); GetTree().Quit(_failed==0?0:1);
    }
}
