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

/// <summary>R144 real-window16:9 Blover→fog return probe. Boots real4-2, reaches Battle,
/// calls LevelRuntime.BlowFogWithBlover() countdown4000, then steps each100Hz tick and
/// samples fog state after FramePostDraw through the offset return; saves gaps.</summary>
public partial class R144FogBloverProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r144-fog"; private int _pass,_fail,_gapFrames; private float _maxMargin=-999,_minMargin=999,_maxGap=0; private int _firstGap=-1;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R144G PASS ":"R144G FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private async Task Capture(string name){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,name+".png");GD.Print($"R144G SHOT {p} {img.SavePng(p)}");}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=true;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(true);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(1280,720));await Frames(3);
            var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"r144fog_profile.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r144fog",["Language"]="en",["Level"]=31,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"4-2");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");
            if(rt.Phase==LevelPhase.Intro)rt.SeekTo(rt.ChooserEntryTick);await Frames(2);
            if(rt.Phase==LevelPhase.Chooser){var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});}
            var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000){rt.Step();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
            for(var k=0;k<500;k++){rt.Step();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
            var span=(Rect2)typeof(LevelScene).GetMethod("WsSpan",BF)!.Invoke(scene,null)!;var fog=Fld<Control>(scene,"_fogLayer");
            GD.Print($"R144G PREBATTLE phase={rt.Phase} offset={rt.FogOffset:F2} countdown={rt.FogBlownCountDown} copies={Fld<int>(scene,"_lastFogRightCopyCount")} covered={Fld<float>(scene,"_lastFogCoveredRightX")+fog.Position.X:F2} span={span.End.X:F2}");
            rt.BlowFogWithBlover();GD.Print($"R144G AFTER_BLOW countdown={rt.FogBlownCountDown} offset={rt.FogOffset:F2}");await Frames(2);
            string log="";await Capture("blover_start");
            int lastBucket=-999;
            for(var tick=0;tick<4200;tick++){
                rt.Step();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var copies=Fld<int>(scene,"_lastFogRightCopyCount");var coveredLocal=Fld<float>(scene,"_lastFogCoveredRightX");var covered=coveredLocal+fog.Position.X;var margin=span.End.X-covered;var gap=Math.Max(0f,margin);if(margin>_maxMargin)_maxMargin=margin;if(margin<_minMargin)_minMargin=margin;if(gap>_maxGap)_maxGap=gap;
                var bucket=(int)(rt.FogOffset/25f);if(gap>0.25f){_gapFrames++;if(_firstGap<0){_firstGap=tick;GD.Print($"R144G GAPFIRST tick={tick} offset={rt.FogOffset:F2} countdown={rt.FogBlownCountDown} copies={copies} coveredLocal={coveredLocal:F2} fogPos={fog.Position.X:F2} covered={covered:F2} span={span.End.X:F2} gap={gap:F2} alpha8={rt.FogOpacityAt(8,2)}/{rt.FogOpacityAt(8,5)}");await Capture("gap_first");}if(_gapFrames<=3)await Capture($"gap_frame_{tick}");}
                if(bucket!=lastBucket||gap>0.25f||tick%300==0){log+=$"tick={tick} cd={rt.FogBlownCountDown} off={rt.FogOffset:F2} copies={copies} coveredLocal={coveredLocal:F2} pos={fog.Position.X:F2} covered={covered:F2} span={span.End.X:F2} margin={margin:F2} gap={gap:F2}\n";lastBucket=bucket;}
                if(tick==0||tick==2||tick==4||tick==20||tick==200||tick==1000||tick==2000||tick==3000||tick==3300||tick==3500||tick==3600||tick==3650||tick==3700||tick==3800)await Capture($"blover_t{tick}");
                if(rt.FogBlownCountDown==0&&margin<=0.25f&&tick>100)break;
            }
            File.WriteAllText(Path.Combine(_outDir,"blover_trace.txt"),log);
            Check("no right fog gap through Blover fog-return at1280x720",_gapFrames==0&&_maxGap<=0.25f,$"gapFrames={_gapFrames} first={_firstGap} maxGap={_maxGap:F2} maxMargin={_maxMargin:F2} minMargin={_minMargin:F2}");
            await Capture("blover_final");GD.Print($"R144G SUMMARY pass={_pass} fail={_fail} gapFrames={_gapFrames} maxMargin={_maxMargin:F2} maxGap={_maxGap:F2}");
        }
        catch(Exception e){_fail++;GD.Print("R144G EXCEPTION "+e);GD.Print($"R144G SUMMARY pass={_pass} fail={_fail}");}
        await Frames(2);GetTree().Quit(_fail==0?0:1);
    }
}
