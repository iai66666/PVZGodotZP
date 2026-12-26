using System;
using System.Collections;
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

/// <summary>R145 real-window pool cleaner idle visual anchor probe. Offsets only the
/// presentation-test mower X so the whole cleaner fits inside the screenshot; all draw
/// code uses the normal Runtime MowerX/Y/altitude and real LevelScene DrawMowerShadows.</summary>
public partial class R145MowerPoolProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r145-mower";
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs())if(a.StartsWith("--out="))_outDir=a[6..];_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=false;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(false);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(800,600));await Frames(3);
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r145mower",["Language"]="en",["Level"]=21,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["StorePurchases"]=new Dictionary<string,int>{{"POOL_CLEANER",1}},["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"3-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);if(rt.Phase==LevelPhase.Chooser){var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});}var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(2);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var bimg=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var bp=Path.Combine(_outDir,"pool_cleaner_baseline.png");GD.Print($"R145M BASE {bp} {bimg.SavePng(bp)}");
        var mowers=(IDictionary)typeof(LevelRuntime).GetField("_mowers",BF)!.GetValue(rt)!;var m=mowers[2]!;var xf=m.GetType().GetField("X",BF)!;var old=(float)xf.GetValue(m)!;xf.SetValue(m,old+250f);GD.Print($"R145M BEFORE x={old} Y={rt.MowerY(2)} alt={rt.MowerAltitude(2)} pool={rt.MowerIsPoolCleaner(2)} phase={rt.MowerPhaseFor(2)}");
        await Frames(3);GD.Print($"R145M AFTER x={rt.MowerX(2)} Y={rt.MowerY(2)} alt={rt.MowerAltitude(2)}");await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,"pool_cleaner_idle_full.png");GD.Print($"R145M SHOT {p} {img.SavePng(p)}");
    }catch(Exception e){GD.Print("R145M EXCEPTION "+e);}await Frames(2);GetTree().Quit(0);}
}
