using System;
using System.Collections;
using System.Collections.Generic;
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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R143 real-window roof zombie foot-baseline probe: boots real5-1 roof,
/// spawns ordinary zombies at several columns/rows, records State.Y vs source
/// GetZombiePosYBasedOnRow and the draw-root, and captures the battle view for visual
/// measuring of feet against roof row cells.</summary>
public partial class R143RoofProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r143-roof"; private int _width=800,_height=600;
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private async Task Capture(string name){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,name+".png");GD.Print($"R143R SHOT {p} {img.SavePng(p)}");}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--width="))_width=int.Parse(a[8..]);else if(a.StartsWith("--height="))_height=int.Parse(a[9..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private static IEnumerable<Actor> Actors(LevelScene s){var rt=Fld<LevelRuntime>(s,"_runtime");var b=(ActorSceneBridge)rt.Bridge;var d=(IDictionary)typeof(ActorSceneBridge).GetField("_actors",BF)!.GetValue(b)!;foreach(System.Collections.DictionaryEntry e in d)if(e.Value is Actor a)yield return a;}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;
            var wide=_width>800;MenuSettings.EnsureLoaded();MenuSettings.Widescreen16x9=wide;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(wide);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_width,_height));await Frames(3);
            var data=GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"r143roof_profile.json");if(File.Exists(prof))File.Delete(prof);
            var payload=new Dictionary<string,object?>{["Name"]="r143roof",["Language"]="en",["Level"]=41,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};
            File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"5-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);
            var rt=Fld<LevelRuntime>(scene,"_runtime");GD.Print($"R143R START level={rt.Definition.Id} terrain={rt.Definition.Terrain.Kind} phase={rt.Phase} visible={GetViewport().GetVisibleRect().Size}");
            if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
            if(rt.Phase==LevelPhase.Chooser){var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});}
            var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(2);GD.Print($"R143R battle={rt.Phase} g={g}");
            // freeze spawns/waves so only our roof test zombies matter
            typeof(LevelRuntime).GetField("_waveCountdown",BF)!.SetValue(rt,1000000);typeof(LevelRuntime).GetField("_waveCountdownStart",BF)!.SetValue(rt,1000000);typeof(LevelRuntime).GetField("_zombieHealthToNextWave",BF)!.SetValue(rt,-1);
            var spots=new[]{("Z_01",600f,1),("Z_01",520f,2),("Z_01",300f,2),("Z_01",200f,3),("Z_02",600f,4)};
            await Capture("roof_empty");
            foreach(var (id,x,row) in spots){rt.SpawnZombieAtForTest(id,x,row);}
            for(var k=0;k<30;k++)rt.Step();await Frames(2);
            foreach(var a in Actors(scene).Where(a=>a.State.IsZombie)){var st=a.State;var expected=BoardGeometry.GetZombiePosYBasedOnRow(st.X,st.Row,TerrainKind.Roof);GD.Print($"R143R Z id={st.ActorId} h={a.Handle} row={st.Row} X={st.X:F2} Y={st.Y:F2} srcExpectedY={expected:F2} rowTop={BoardGeometry.GridToPixelY(0,st.Row,TerrainKind.Roof)} actorPos={a.Position} spritePos={a.Sprite?.Position} rootGlobal={a.Sprite?.GlobalPosition} bodyBottomGuess={(a.Sprite?.GlobalPosition.Y??0)+130:F2}");}
            await Capture("roof_zombies");
        }
        catch(Exception e){GD.Print("R143R EXCEPTION "+e);}
        await Frames(2);GetTree().Quit(0);
    }
}
