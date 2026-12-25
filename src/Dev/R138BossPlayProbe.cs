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
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R138 Boss real-play probe: fresh L50, real conveyor card pickup/free planting on
/// roof pot, real CABBAGE_PULT projectile hits local Z26 HP, then real next projectile kills
/// Boss from 40 HP (floors at1 then Defeated), real auto-collect award/Won, real AwardScreen
/// NEXT handler (selfTest only suppresses scene switch) routes to persisted1-1.</summary>
public partial class R138BossPlayProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r138-bossplay"; private uint _seed=20261225u; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R138P PASS ":"R138P FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static object? Call(object o,Type t,string n,params object?[] a)=>(t.GetMethod(n,BF)??throw new Exception("method "+n)).Invoke(o,a);
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--seed="))_seed=uint.Parse(a[7..],CultureInfo.InvariantCulture);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale=0; var data=GameDataLoader.LoadEmbedded();
            var profPath=Path.Combine(_outDir,"r138_bossplay_profile.json"); if(File.Exists(profPath))File.Delete(profPath);
            var fresh=new Dictionary<string,object?>{["Name"]="r138-bossplay",["Language"]="en",["Level"]=50,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3,["Coins"]=0};
            File.WriteAllText(profPath,JsonSerializer.Serialize(fresh)); OS.SetEnvironment("PVZ_PROFILE_PATH",profPath);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"5-10"); typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,_seed); AddChild(scene); await Frames(4);
            var rt=Fld<LevelRuntime>(scene,"_runtime"); if(rt.Phase==LevelPhase.Intro)rt.SkipIntro(); var g=0; while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();
            rt.LevelAwardAutoCollect=true; var init=rt.BattleCards.Select(c=>c.CardId).ToList();
            var picked=rt.SelectBattleCard(0); var planted=rt.TryPlantSelected(2,2);
            var plantSnap=Snap(rt).FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_33"&&s.Row==2);
            var boss=rt.Bridge is ActorSceneBridge b?b.TryGetActorState((int)rt.BossHandle):null;
            Check("real conveyor free Cabbage card pickup/plant on roof pot col2 row2",picked&&planted&&plantSnap.Handle!=0&&rt.BattleCards.All(c=>c.CardId!="CABBAGE_PULT"||c.Slot!=0),$"picked={picked} planted={planted} plant={plantSnap.Handle} cardsAfterPickup=[{string.Join(",",rt.BattleCards.Select(c=>c.CardId))}] bossHP={boss?.Health}");
            var bg=0; while(boss!.Health==40000&&bg++<1800)rt.Step();
            Check("real planted CABBAGE_PULT projectile (not direct test damage) damages Z26 boss",boss.Health<40000&&boss.Health>0,$"bossHP={boss.Health} dmg={40000-boss.Health} ticks={bg} bossState={boss.State} alivePlants={Snap(rt).Count(s=>s.IsPlant&&s.IsAlive)} projectiles=[{string.Join(",",rt.Projectiles.Select(x=>x.ProjectileId))}]");
            if(boss.Health<40000&&boss.Health>0)
            {
                boss.ApplyDamage(boss.Health-40); var hpSet=boss.Health; var kg=0; var projSeen=false;
                while(!rt.BossDefeatedFlag&&kg++<2200){rt.Step();if(rt.Projectiles.Any(x=>x.ProjectileId=="CABBAGE"))projSeen=true;}
                Check("Boss at40 HP: next REAL Cabbage projectile brings HP->1 and triggers BossDefeated",hpSet==40&&rt.BossDefeatedFlag&&boss.Health==1&&boss.State==91,$"hpSet={hpSet} after={boss.Health} state={boss.State} defeated={rt.BossDefeatedFlag} projSeen={projSeen} ticks={kg} first={rt.BossWasFirstClear}");
                var wg=0; while(rt.Phase!=LevelPhase.Won&&wg++<5000)rt.Step(); await Frames(3);
                var after=UserProfileStore.LoadOrCreate();
                Check("real plant kill→auto award→Won→auto Persist→AdventureFinished/Level1",rt.Phase==LevelPhase.Won&&after.AdventureFinished&&after.Level==1&&rt.ActiveAwardReward?.AwardNameKey=="SILVER_SUNFLOWER_TROPHY",$"phase={rt.Phase} award={rt.ActiveAwardReward?.AwardNameKey} finished={after.AdventureFinished} level={after.Level} ticks={wg}");
                typeof(LevelScene).GetField("_selfTest",BF)!.SetValue(scene,true);
                var nextOk=(bool)Call(scene,typeof(LevelScene),"ActivateAwardScreenNext","r138p-click")!;
                Check("final Award NEXT handler resolves persisted saved target1-1",nextOk&&Fld<bool>(scene,"_awardNextLevelRequested")&&Fld<string>(scene,"_awardNextLevelId")=="1-1",$"nextOk={nextOk} requested={Fld<bool>(scene,"_awardNextLevelRequested")} target=[{Fld<string>(scene,"_awardNextLevelId")}]");
            }
            GD.Print($"R138P SUMMARY pass={_passed} fail={_failed} seed={_seed}");
        }
        catch(Exception e){_failed++;GD.Print("R138P EXCEPTION "+e);GD.Print($"R138P SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2); GetTree().Quit(_failed==0?0:1);
    }
}
