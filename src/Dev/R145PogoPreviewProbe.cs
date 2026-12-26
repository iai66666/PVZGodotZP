using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;
/// <summary>R145 real chooser probe for Pogo preview: boots4-9 (street types include Z_19),
/// advances the real chooser preview clock and records phase timer/altitude/anim_pogo cursor.</summary>
public partial class R145PogoPreviewProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r145-pogo"; private int _pass,_fail;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R145PG PASS ":"R145PG FAIL ")+n+" | "+d);}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs())if(a.StartsWith("--out="))_outDir=a[6..];_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=false;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(false);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(800,600));await Frames(3);
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r145pogo",["Language"]="en",["Level"]=39,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"4-9");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(5);
        var am=typeof(LevelScene).GetMethod("ActivePreviewActors",BF)!;var previews=((System.Collections.IEnumerable)am.Invoke(scene,null)!).Cast<Actor>().ToList();var pogos=previews.Where(a=>a.State.ActorId.ToString()=="Z_19").ToList();
        GD.Print($"R145PG PREVIEW phase={rt.Phase} actors={previews.Count} types=[{string.Join(",",previews.Select(a=>a.State.ActorId).Distinct())}] pogoCount={pogos.Count}");
        if(pogos.Count==0){Check("4-9 chooser has Pogo preview actor",false,"none");}
        foreach(var a in pogos){int minAlt=9999,maxAlt=-9999;float minCur=9999,maxCur=-1;var anims=new HashSet<string>();var samples=new List<string>();int lastTick=-1;
            for(var t=0;t<160;t++){rt.Step();await Frames(1);var st=a.State;minAlt=Math.Min(minAlt,(int)st.Altitude);maxAlt=Math.Max(maxAlt,(int)st.Altitude);var b=a.Sprite?.Body;if(b!=null){if(b.CurrentAnimation?.Name is {} n)anims.Add(n);minCur=Math.Min(minCur,b.Cursor);maxCur=Math.Max(maxCur,b.Cursor);}if(t%20==0||t==159)samples.Add($"t{t}:tmr={st.StateTimer},alt={st.Altitude:F1},cur={b?.Cursor:F2},ticks={st.PogoPreviewAnimationTicks}");}
            GD.Print($"R145PG SAMPLES pogo={a.State.Handle} {string.Join(" | ",samples)}");
            Check("Pogo preview bounce altitude moves over chooser ticks",maxAlt-minAlt>=15,$"minAlt={minAlt} maxAlt={maxAlt}");
            Check("Pogo preview plays anim_pogo (not idle) with non-constant tick-driven cursor",anims.Contains("anim_pogo")&&maxCur-minCur>0.5&&minCur>=0,$"anims=[{string.Join(",",anims)}] minCur={minCur:F2} maxCur={maxCur:F2} ticks={a.State.PogoPreviewAnimationTicks}");
            Check("Pogo preview body not AutoAdvance (deterministic source-tick driven)",a.Sprite?.Body?.AutoAdvance==false,$"auto={a.Sprite?.Body?.AutoAdvance}");
        }
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,"chooser_pogo_preview.png");GD.Print($"R145PG SHOT {p} {img.SavePng(p)}");GD.Print($"R145PG SUMMARY pass={_pass} fail={_fail}");
    }catch(Exception e){GD.Print("R145PG EXCEPTION "+e);_fail++;GD.Print($"R145PG SUMMARY pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
}
