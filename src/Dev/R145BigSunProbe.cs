using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
namespace PVZGodotZP.Dev;
/// <summary>R145 real chooser BigSun probe: initial bank text stays raw startingSun50;
/// only a produced sun's EffectiveSunValue doubles (25->50).</summary>
public partial class R145BigSunProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static; private string _outDir="work/r145-bigsun"; private int _pass,_fail;
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R145B PASS ":"R145B FAIL ")+n+" | "+d);}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs())if(a.StartsWith("--out="))_outDir=a[6..];_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.BigSun=true;MenuSettings.Widescreen16x9=false;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(false);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(800,600));await Frames(3);
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r145bigsun",["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"2-1");AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(3);
        GD.Print($"R145B STATE phase={rt.Phase} planSun={rt.Plan.StartingSun} rtSun={rt.Sun} BigSun={MenuSettings.BigSun} effectiveSun25={LevelRuntime.EffectiveSunValue(25)}");
        Check("BigSun enabled with raw startingSun50 in Chooser (not doubled)",MenuSettings.BigSun&&rt.Phase==LevelPhase.Chooser&&rt.Plan.StartingSun==50,$"chooser bank must draw raw plan.StartingSun={rt.Plan.StartingSun} not 100");
        typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});await Frames(4);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,"chooser_big_sun_50.png");GD.Print($"R145B SHOT {p} {img.SavePng(p)}");
        Check("produced sun values still doubled by BigSun (25->50, 15->25, 50->100)",LevelRuntime.EffectiveSunValue(25)==50&&LevelRuntime.EffectiveSunValue(15)==25&&LevelRuntime.EffectiveSunValue(50)==100,$"{LevelRuntime.EffectiveSunValue(25)}/{LevelRuntime.EffectiveSunValue(15)}/{LevelRuntime.EffectiveSunValue(50)}");
        var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(2);GD.Print($"R145B BATTLE phase={rt.Phase} sun={rt.Sun}");Check("Battle starts with same raw50, before any produced sun is added",rt.Phase==LevelPhase.Battle&&rt.Plan.StartingSun==50&&rt.Sun==50,$"sun={rt.Sun} plan={rt.Plan.StartingSun}");GD.Print($"R145B SUMMARY pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R145B EXCEPTION "+e);GD.Print($"R145B SUMMARY pass={_pass} fail={_fail}");}if(File.Exists(Path.Combine(_outDir,"profile.json"))){}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
