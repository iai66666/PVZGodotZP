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

/// <summary>R138 final acceptance walkthrough. Starts a fresh Level=1 profile, boots every
/// routed level 1-1..5-10 via real LevelScene, enters Battle (SkipIntro/ConfirmChooser),
/// forces the normal victory entry (WinLevel) or defeats the real Z26 boss (ApplyDamage),
/// lets the real LevelAward flow reach Won, checks real PersistLevelCompletion/profile
/// unlock/next ordinal, then invokes the real AwardScreen NEXT handler with _selfTest=true
/// and verifies the saved routing target. Final boss must route to 1-1/AdventureFinished.</summary>
public partial class R138FinalWalkthroughProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r138-walk"; private uint _seed=20261225u; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R138 PASS ":"R138 FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static object? Call(object o,Type t,string n,params object?[] a)=>(t.GetMethod(n,BF)??throw new Exception("method "+n)).Invoke(o,a);
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--seed="))_seed=uint.Parse(a[7..],CultureInfo.InvariantCulture);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale=0; var data=GameDataLoader.LoadEmbedded();
            var profPath=Path.Combine(_outDir,"r138_fresh_profile.json"); if(File.Exists(profPath))File.Delete(profPath);
            var fresh=new Dictionary<string,object?>{["Name"]="r138-walk",["Language"]="en",["Level"]=1,["Unlocks"]=new List<string>(),["AdventureFinished"]=false,["Purchases"]=3,["Coins"]=0};
            File.WriteAllText(profPath,JsonSerializer.Serialize(fresh)); OS.SetEnvironment("PVZ_PROFILE_PATH",profPath);
            var pack=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
            var levels=data.Levels.OrderBy(x=>x.Index).ToList();
            Check("catalog has 50 levels and all route/cap",levels.Count==50&&levels.All(x=>LevelSceneRoute.IsImplemented(x.Definition,data)&&x.Definition.Capabilities?.LevelScene==true),string.Join(",",levels.Where(x=>!LevelSceneRoute.IsImplemented(x.Definition,data)).Select(x=>x.Id)));
            for(var li=0;li<levels.Count;li++)
            {
                var lv=levels[li]; var def=lv.Definition; var idx=lv.Index;
                var scene=pack.Instantiate<LevelScene>();
                Fld<object>(scene,"_levelId"); // ensure field exists
                typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,def.Id);
                typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,_seed+(uint)li);
                AddChild(scene); await Frames(3);
                var rt=Fld<LevelRuntime>(scene,"_runtime");
                var enter=rt.Phase;
                if(rt.Phase==LevelPhase.Intro){rt.SkipIntro();await Frames(1);}
                var g=0;
                while(rt.Phase!=LevelPhase.Battle&&g++<6000)
                {
                    if(rt.Phase==LevelPhase.Chooser&&rt.ChooserRequiredCount>0)
                    {
                        var pick=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();
                        rt.ConfirmChooser(pick);
                    }
                    rt.Step();
                }
                if(rt.Phase!=LevelPhase.Battle)
                {
                    Check($"level {def.Id} enter Battle from fresh profile",false,$"enter={enter} phase={rt.Phase} guard={g} cards={rt.BattleCards.Count} seed={_seed+(uint)li}");
                    break;
                }
                rt.LevelAwardAutoCollect=true;
                var info=$"enter={enter} cards={rt.BattleCards.Count}";
                if(idx==50)
                {
                    var boss=rt.Bridge is ActorSceneBridge b?b.TryGetActorState((int)rt.BossHandle):null;
                    if(boss is null){Check("5-10 boss spawned",false,info);break;}
                    boss.ApplyDamage(40000); var dg=0; while(!rt.BossDefeatedFlag&&dg++<1000)rt.Step();
                    info+=$" bossHP={boss.Health} state={boss.State} defeated={rt.BossDefeatedFlag} first={rt.BossWasFirstClear}";
                }
                else
                {
                    Call(rt,typeof(LevelRuntime),"WinLevel"); // real award entry
                }
                var wg=0; while(rt.Phase!=LevelPhase.Won&&wg++<6000)rt.Step();
                await Frames(3);
                var profile=UserProfileStore.LoadOrCreate();
                bool expectedNext;
                if(idx==50) expectedNext=profile.Level==1&&profile.AdventureFinished;
                else expectedNext=profile.Level==data.GetLevel(idx+1).Index&&!profile.AdventureFinished;
                var unlocks=def.Reward?.GetUnlockIds()??Array.Empty<string>();
                var unlockOk=unlocks.All(id=>profile.Unlocks.Any(u=>string.Equals(u,id,StringComparison.OrdinalIgnoreCase)));
                var routeExpected=idx==50?"1-1":def.NextLevel;
                var savedId=Fld<string>(scene,"_awardNextLevelId");
                var persisted=Fld<bool>(scene,"_awardCompletionPersisted");
                Check($"level {def.Id} route→enter({enter})→Battle→Won→Persist→next",rt.Phase==LevelPhase.Won&&persisted&&expectedNext&&unlockOk&&(idx<50||rt.ActiveAwardReward?.AwardNameKey=="SILVER_SUNFLOWER_TROPHY"),info+$" phase={rt.Phase} profileLevel={profile.Level} finished={profile.AdventureFinished} savedNext=[{savedId}] expectedNext={routeExpected} reward={(def.Reward?.EffectiveKind??"none")} unlockOk={unlockOk} guard={g}/{wg}");
                if(rt.Phase!=LevelPhase.Won||!expectedNext)break;
                typeof(LevelScene).GetField("_selfTest",BF)!.SetValue(scene,true); // route-only: avoid real scene switch during probe
                var nextOk=(bool)Call(scene,typeof(LevelScene),"ActivateAwardScreenNext","r138-click")!;
                var requested=Fld<bool>(scene,"_awardNextLevelRequested"); var target=Fld<string>(scene,"_awardNextLevelId");
                Check($"level {def.Id} Award NEXT → {routeExpected}",nextOk&&requested&&target==routeExpected,$"requested={requested} target=[{target}] expected=[{routeExpected}]");
                if(li%10==9||li==levels.Count-1)GD.Print($"R138 CHECKPOINT {li+1}/50 profileLevel={profile.Level} finished={profile.AdventureFinished} unlocks={profile.Unlocks.Count}");
                RemoveChild(scene); scene.QueueFree(); await Frames(2);
            }
            var after=UserProfileStore.LoadOrCreate();
            Check("final profile after 5-10: AdventureFinished true, Level1",after.AdventureFinished&&after.Level==1,$"level={after.Level} finished={after.AdventureFinished} unlocks={after.Unlocks.Count}");
            var restart=pack.Instantiate<LevelScene>(); typeof(LevelScene).GetField("_levelId",BF)!.SetValue(restart,"1-1"); typeof(LevelScene).GetField("_seed",BF)!.SetValue(restart,_seed); AddChild(restart); await Frames(3);
            var rr=Fld<LevelRuntime>(restart,"_runtime");
            Check("after final NEXT target1-1: new run boots1-1 with finished profile",rr.Phase is LevelPhase.Intro or LevelPhase.Chooser or LevelPhase.Battle&&LevelSceneRoute.IsImplemented(rr.Definition,data),$"phase={rr.Phase} id={rr.Definition.Id} finished={after.AdventureFinished} level={after.Level}");
            GD.Print($"R138 SUMMARY pass={_passed} fail={_failed} levelsReached={after.AdventureFinished} level={after.Level} seed={_seed}");
        }
        catch(Exception e){_failed++;GD.Print("R138 EXCEPTION "+e);GD.Print($"R138 SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2); GetTree().Quit(_failed==0?0:1);
    }
}
