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
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>R139 real-window visual acceptance for Z_26 Boss visibility. Boots the real
/// LevelScene5-10, captures Enter/Idle/Idle+health-overlay at 800x600 and1280x720, and
/// objectively counts screenshot pixels changed by toggling only the Boss Actor.Sprite
/// visibility (same frame, Engine.TimeScale=0). Also logs sprite transform/animation.</summary>
public partial class R139BossVisualProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r139-boss-visual"; private int _width=800,_height=600,_passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R139V PASS ":"R139V FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static IEnumerable<Actor> AllActors(LevelScene s){var rt=Fld<LevelRuntime>(s,"_runtime"); var b=(ActorSceneBridge)(typeof(LevelRuntime).GetProperty("Bridge",BF)!.GetValue(rt)??throw new Exception("Bridge prop null"));var d=(IDictionary)typeof(ActorSceneBridge).GetField("_actors",BF)!.GetValue(b)!;foreach(DictionaryEntry e in d)if(e.Value is Actor a)yield return a;}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--width="))_width=int.Parse(a[8..]);else if(a.StartsWith("--height="))_height=int.Parse(a[9..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task<Image> Capture(string name)
    {
        await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("no viewport image");var path=Path.Combine(_outDir,"r139_boss_"+_width+"x"+_height+"_"+name+".png");var err=img.SavePng(path);GD.Print($"R139V SHOT {name} path={path} {img.GetWidth()}x{img.GetHeight()} err={err}");return img;
    }
    private static (int Count,int MinX,int MaxX,int MinY,int MaxY) Diff(Image a,Image b)
    {int c=0,mnx=a.GetWidth(),mxx=-1,mny=a.GetHeight(),mxy=-1;var ab=a.GetData();var bb=b.GetData();for(int i=0;i<ab.Length;i+=4){if(Math.Abs(ab[i]-bb[i])>3||Math.Abs(ab[i+1]-bb[i+1])>3||Math.Abs(ab[i+2]-bb[i+2])>3){c++;int p=i/4;int x=p%a.GetWidth(),y=p/a.GetWidth();if(x<mnx)mnx=x;if(x>mxx)mxx=x;if(y<mny)mny=y;if(y>mxy)mxy=y;}}return(c,mnx,mxx,mny,mxy);}
    private async Task CheckStage(LevelScene scene,Actor boss,LevelRuntime rt,string stage)
    {
        var sp=boss.Sprite!;var body=sp.Body!;var anim=body.CurrentAnimation?.Name??"null";
        var pos=sp.GlobalPosition;var img=await Capture(stage);
        boss.Visible=false;var nob=await Capture(stage+"_noboss");boss.Visible=true;await Frames(1);
        var df=Diff(img,nob);GD.Print($"R139V STAT {stage} phase={rt.Phase} state={boss.State.State} spriteVisible={sp.Visible} modulate={sp.Modulate} root={sp.Position} globalRoot={sp.GlobalPosition} bodyVisible={body.Visible} anim={anim} cursor={body.Cursor:F1} healthOverlay={boss.HealthOverlayVisible}:{boss.HealthOverlayText} diff={df.Count} bbox=({df.MinX},{df.MinY})-({df.MaxX},{df.MaxY})");
        Check($"{_width}x{_height} {stage}: Boss sprite is visible and draws on screen",sp.Visible&&body.Visible&&anim!="null"&&df.Count>1500&&df.MaxX>df.MinX&&df.MaxY>df.MinY,$"anim={anim} diffPixels={df.Count} bbox=({df.MinX},{df.MinY})-({df.MaxX},{df.MaxY}) image={img.GetWidth()}x{img.GetHeight()}");
    }
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;
            if(DisplayServer.GetName()=="headless"){GD.Print("R139V FAIL headless cannot render real window");GetTree().Quit(2);return;}
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);
            DisplayServer.WindowSetSize(new Vector2I(_width,_height));await Frames(3);
            GD.Print($"R139V START window={DisplayServer.WindowGetSize()} requested={_width}x{_height}");
            var data=GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"bossvisual_profile.json");if(File.Exists(prof))File.Delete(prof);
            var payload=new Dictionary<string,object?>{["Name"]="r139visual",["Language"]="en",["Level"]=50,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3};
            File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"5-10");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);
            var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<4000)rt.Step();await Frames(3);
            var boss=AllActors(scene).FirstOrDefault(a=>a.State.Handle==rt.BossHandle)??throw new Exception("boss actor node not found");
            Check("Battle boss Actor/Sprite bound",rt.Phase==LevelPhase.Battle&&boss.State.State==78&&boss.Sprite is not null&&boss.Sprite.Body is not null,$"state={boss.State.State} handle={boss.State.Handle} X={boss.State.X} Y={boss.State.Y}");
            await CheckStage(scene,boss,rt,"enter");
            var ig=0;while(boss.State.State!=79&&ig++<400)rt.Step();await Frames(2);
            Check("Boss reached Idle79",boss.State.State==79,$"state={boss.State.State} guard={ig}");
            await CheckStage(scene,boss,rt,"idle");
            scene.SetZombieHealthDisplayEnabled(true);await Frames(2);
            Check("Zombie health overlay enabled for health-toggle state",boss.HealthOverlayVisible&&boss.HealthOverlayText.Contains("40000"),$"visible={boss.HealthOverlayVisible} text=[{boss.HealthOverlayText}]");
            await CheckStage(scene,boss,rt,"idle_health");
            GD.Print($"R139V SUMMARY pass={_passed} fail={_failed} window={DisplayServer.WindowGetSize()} shots={_width}x{_height}");
        }
        catch(Exception e){_failed++;GD.Print("R139V EXCEPTION "+e);GD.Print($"R139V SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2);GetTree().Quit(_failed==0?0:1);
    }
}
