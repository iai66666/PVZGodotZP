using System;
using System.Collections.Generic;
using System.Globalization;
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

/// <summary>R141 real-window16:9 fog transition probe. Boots fog level4-1 on a1280x720 wide
/// window, enters chooser, confirms, then samples every rendered frame through chooser→battle
/// including DrawFog's right-copy instrumentation, layer position/StageCamera/raw camera,
/// covered content-right vs WsSpan right. Saves first gap frame(s) + settled battle shot.</summary>
public partial class R141FogWideProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r141-fog-wide"; private int _passed,_failed; private bool _sw; private bool _natural; private int _levelIndex=31;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R141F PASS ":"R141F FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static object? Prop(object o,string n)=>o.GetType().GetProperty(n,BF)?.GetValue(o);
    private async Task<Image> Capture(string name){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("no viewport");var p=Path.Combine(_outDir,name+".png");var e=img.SavePng(p);GD.Print($"R141F SHOT {name} {img.GetWidth()}x{img.GetHeight()} err={e}");return img;}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a=="--sw=1")_sw=true;else if(a=="--natural=1")_natural=true;else if(a.StartsWith("--lvl="))_levelIndex=int.Parse(a[6..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            if(DisplayServer.GetName()=="headless"){GD.Print("R141F FAIL headless cannot render");GetTree().Quit(2);return;}
            MenuSettings.EnsureLoaded();MenuSettings.Widescreen16x9=true;MenuSettings.Acceleration3D=!_sw;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(true);GD.Print($"R141F SETTINGS wide={MenuSettings.Widescreen16x9} accel3d={MenuSettings.Acceleration3D}");
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(1280,720));await Frames(3);
            var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var def=data.GetLevel(_levelIndex).Definition;var prof=Path.Combine(_outDir,"r141fog_profile.json");if(File.Exists(prof))File.Delete(prof);
            var payload=new Dictionary<string,object?>{["Name"]="r141fog",["Language"]="en",["Level"]=31,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0};
            File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,_levelIndex==32?"4-2":def.Id);typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);
            var rt=Fld<LevelRuntime>(scene,"_runtime");GD.Print($"R141F START requested={typeof(LevelScene).GetField("_levelId",BF)!.GetValue(scene)} level={def.Id} rtDef={rt.Definition.Id} fog={def.Fog?.Enabled} rtHasFog={rt.StageHasFog} rtLeft={rt.FogLeftColumn} terrain={rt.Layout.Terrain} window={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size} phase={rt.Phase} accel3d={MenuSettings.Acceleration3D}");
            if(_natural){var wait=0;rt.SeekTo(rt.ChooserEntryTick);GD.Print($"R141F NATURAL SeekTo chooserEntry phase={rt.Phase} fogOffset={rt.FogOffset} countdown={Fld<int>(rt,"_fogBlownCountDown")} tick={rt.TimelineTick}");}else if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
            Check("4-1 reaches interactive Chooser",rt.Phase==LevelPhase.Chooser&&rt.ChooserRequiredCount>0,$"phase={rt.Phase} req={rt.ChooserRequiredCount} pool={rt.ChooserPoolSeedIds.Count} fogOffset={rt.FogOffset} countdown={Fld<int>(rt,"_fogBlownCountDown")}");
            await Capture("01_chooser");
            var pick=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();var confirmScene=typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)??throw new Exception("ConfirmChooser scene overload missing");confirmScene.Invoke(scene,new object[]{pick});
            var gapFrames=0;var minMargin=999f;var maxMargin=-999f;var maxGap=0f;var firstGap=-1;string gapLogged="";string log="";
            for(var f=0;f<480;f++)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var span=(Rect2)typeof(LevelScene).GetMethod("WsSpan",BF)!.Invoke(scene,null)!;
                var fog=Fld<Control?>(scene,"_fogLayer");if(fog==null)continue;
                var copies=Fld<int>(scene,"_lastFogRightCopyCount");var coveredLocal=Fld<float>(scene,"_lastFogCoveredRightX");
                var coveredContent=coveredLocal+fog.Position.X;var margin=span.End.X-coveredContent;if(margin<minMargin)minMargin=margin;if(margin>maxMargin)maxMargin=margin;var gap=Math.Max(0f,margin);
                var cam=(float)typeof(LevelScene).GetProperty("StageCameraX",BF)!.GetValue(scene)!;
                var fogOffset=rt.FogOffset;
                if(gap>0.25f){gapFrames++;if(firstGap<0){firstGap=f;gapLogged=$"f={f} phase={rt.Phase} cam={cam:F2} rawCam={rt.CameraX:F2} fogPos={fog.Position.X:F2} fogOffset={fogOffset:F2} copies={copies} coveredLocal={coveredLocal:F1} coveredContent={coveredContent:F2} spanEnd={span.End.X:F2} gap={gap:F2}";GD.Print("R141F GAPFIRST "+gapLogged);await Capture("02_gap_first");}if(gap>maxGap)maxGap=gap;}
                if(copies!=2||f%40==0)log+=$"f={f} phase={rt.Phase} chooser={rt.ChooserEnabled} cam={cam:F2} raw={rt.CameraX:F2} fogPos={fog.Position.X:F2} fogOffset={fogOffset:F2} copies={copies} coveredContent={coveredContent:F2} spanEnd={span.End.X:F2} margin={margin:F2}\n";
                if(gap>0.25f&&gapFrames<=3)await Capture($"03_gap_frame_{f}");if(f==20||f==35||(f>=189&&f<=196))await Capture($"02_mid_f{f}");
                if(rt.Phase==LevelPhase.Battle&&f>120&&gap<=0.25f&&f>firstGap+10)break;
            }
            File.WriteAllText(Path.Combine(_outDir,"transition_trace.txt"),log);
            Check("no right fog gap on any chooser→battle frame at1280x720, with ≥1px safety beyond visible edge",gapFrames==0&&maxGap<=0.25f&&maxMargin<=-0.9f,$"gapFrames={gapFrames} maxGap={maxGap:F2} maxMargin={maxMargin:F2} minMargin={minMargin:F2} first={firstGap} details={gapLogged}");
            var sf=Fld<Control?>(scene,"_fogLayer");var finalCopies=Fld<int>(scene,"_lastFogRightCopyCount");var finalCovered=Fld<float>(scene,"_lastFogCoveredRightX")+(sf?.Position.X??0f);var finalSpan=(Rect2)typeof(LevelScene).GetMethod("WsSpan",BF)!.Invoke(scene,null)!;
            await Capture("04_battle_settled");
            Check("settled Battle wide fog covers visible right",rt.Phase==LevelPhase.Battle&&finalCovered>=finalSpan.End.X-0.25f,$"phase={rt.Phase} copies={finalCopies} coveredContent={finalCovered:F2} spanEnd={finalSpan.End.X:F2} visible={GetViewport().GetVisibleRect().Size}");
            GD.Print($"R141F SUMMARY pass={_passed} fail={_failed} gapFrames={gapFrames} maxGap={maxGap:F2}");
        }
        catch(Exception e){_failed++;GD.Print("R141F EXCEPTION "+e);GD.Print($"R141F SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2);GetTree().Quit(_failed==0?0:1);
    }
}
