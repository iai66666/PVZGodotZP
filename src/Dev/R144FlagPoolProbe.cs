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
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Demo;

/// <summary>R144 real-window pool verification: spawn ordinary Z_01 and flag Z_04 on
/// actual water row and dump PoolWaterAppearanceActive / current track visibility / groups /
/// companion order. Also saves the actual LevelScene view.</summary>
public partial class R144FlagPoolProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r144-flag"; private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task Capture(string name){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,name+".png");GD.Print($"R144F SHOT {p} {img.SavePng(p)}");}
    private static IEnumerable<Actor> Actors(LevelScene s){var rt=Fld<LevelRuntime>(s,"_runtime");var b=(ActorSceneBridge)rt.Bridge;var d=(System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors",BF)!.GetValue(b)!;foreach(System.Collections.DictionaryEntry e in d)if(e.Value is Actor a)yield return a;}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=false;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(false);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(800,600));await Frames(3);
            var data=GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"r144flag_profile.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r144flag",["Language"]="en",["Level"]=21,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"3-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");
            if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);if(rt.Phase==LevelPhase.Chooser){var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});}var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(2);
            typeof(LevelRuntime).GetField("_waveCountdown",BF)!.SetValue(rt,1000000);typeof(LevelRuntime).GetField("_waveCountdownStart",BF)!.SetValue(rt,1000000);typeof(LevelRuntime).GetField("_zombieHealthToNextWave",BF)!.SetValue(rt,-1);
            rt.SpawnZombieAtForTest("Z_01",360f,2);rt.SpawnZombieAtForTest("Z_04",540f,2);for(var i=0;i<120;i++)rt.Step();await Frames(3);
            foreach(var a in Actors(scene).OfType<ZombieActor>().Where(x=>x.State.IsZombie)){var st=a.State;var body=a.Sprite?.Body;if(body==null)continue;var hits=new[]{ "Zombie_duckytube","Zombie_whitewater","Zombie_whitewater2"};var vals=string.Join("; ",hits.Select(t=>$"{t}:visNow={body.IsTrackVisibleNow(t)} hidden={body.HiddenTracks.Contains(t)} inList={body.GetVisibleTrackNames().Contains(t)} ignoreColor={body.IgnoreColorOverrideTracks.Contains(t)} ignoreClip={body.IgnoreClipRectTracks.Contains(t)}"));var comp=a.Sprite?.Companion;GD.Print($"R144F ACTOR id={st.ActorId} handle={st.Handle} row={st.Row} x={st.X:F1} active={a.PoolWaterAppearanceActive} anim={body.CurrentAnimation?.Name} bodyChildIdx={body.GetIndex()} companion={(comp!=null?comp.Visible.ToString():"null")} compIdx={comp?.GetIndex()} compZ={comp?.ZIndex} compHiddenCount={comp?.HiddenTracks.Count} bodyZ={body.ZIndex} spriteZ={a.Sprite?.ZIndex} children=[{string.Join(",",a.Sprite?.GetChildren().Select(c=>c.Name+"#"+c.GetType().Name+":"+((c as CanvasItem)?.ZIndex))??Array.Empty<string>())}] | {vals}");}
            await Capture("pool_flag_after_swim");
        }
        catch(Exception e){GD.Print("R144F EXCEPTION "+e);}
        await Frames(2);GetTree().Quit(0);
    }
}
