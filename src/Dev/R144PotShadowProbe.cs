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

/// <summary>R144 real-window4-5 Scary Potter vase/shadow screenshot probe at800/1280.</summary>
public partial class R144PotShadowProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r144-pot";private int _width=800,_height=600;
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--width="))_width=int.Parse(a[8..]);else if(a.StartsWith("--height="))_height=int.Parse(a[9..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;var wide=_width>800;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=wide;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(wide);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_width,_height));await Frames(3);
            var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,$"r144pot_{_width}.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r144pot",["Language"]="en",["Level"]=35,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"4-5");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);if(rt.Phase==LevelPhase.Chooser){var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});}var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(5);
            GD.Print($"R144P STATE level={rt.Definition.Id} terrain={rt.Plan.Terrain} phase={rt.Phase} scary={rt.ScaryPotterActive} pots={rt.ScaryPots.Count}");
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,$"pots_{_width}.png");GD.Print($"R144P SHOT {p} {img.SavePng(p)}");
        }
        catch(Exception e){GD.Print("R144P EXCEPTION "+e);}
        await Frames(2);GetTree().Quit(0);
    }
}
