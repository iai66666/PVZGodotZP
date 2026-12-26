using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R142 real-window HD seed-packet probe. Boots real 2-1 (normal chooser), captures
/// the chooser and the in-battle seed bank at800x600 and1280x720, and checks the renderer's
/// R142 background diagnostic is SeedPacket_Larger's crisp1x mip at scale1.</summary>
public partial class R142HdSeedProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r142-hdseed";private int _width=800,_height=600,_passed,_failed; private bool _purple;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R142S PASS ":"R142S FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private async Task<Image> Capture(string name){await Frames(1);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("no viewport");var p=Path.Combine(_outDir,$"{_width}x{_height}_{name}.png");var er=img.SavePng(p);GD.Print($"R142S SHOT {p} {img.GetWidth()}x{img.GetHeight()} err={er}");return img;}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--width="))_width=int.Parse(a[8..]);else if(a.StartsWith("--height="))_height=int.Parse(a[9..]);else if(a=="--purple=1")_purple=true;}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;if(DisplayServer.GetName()=="headless"){GD.Print("R142S FAIL headless");GetTree().Quit(2);return;}
            var wide=_width>800;MenuSettings.EnsureLoaded();MenuSettings.Widescreen16x9=wide;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(wide);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_width,_height));await Frames(3);
            var data=GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"r142_profile.json");if(File.Exists(prof))File.Delete(prof);
            var payload=new Dictionary<string,object?>{["Name"]="r142hd",["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0};
            File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"2-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);
            var rt=Fld<LevelRuntime>(scene,"_runtime");GD.Print($"R142S START level={rt.Definition.Id} phase={rt.Phase} window={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size}");
            if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
            Check("2-1 reaches chooser",rt.Phase==LevelPhase.Chooser,$"phase={rt.Phase}");
            typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});await Frames(3);await Capture("chooser");
            var renderer=Fld<RuntimeSeedPacketRenderer>(scene,"_packetRenderer");
            Check("chooser packets use SeedPacket_Larger crisp1x mip (last draw)",renderer.LastBackgroundSource=="larger-mip"&&renderer.LastBackgroundTextureWidth==50,$"source={renderer.LastBackgroundSource} texW={renderer.LastBackgroundTextureWidth}");
            if(_purple){var bgm=typeof(RuntimeSeedPacketRenderer).GetMethod("PacketBackgroundForScale",BF);foreach(var cel in new[]{2,1,0}){var t=bgm?.Invoke(renderer,new object[]{1f,cel}) as Texture2D;var ts=bgm?.Invoke(renderer,new object[]{0.5f,cel}) as Texture2D;GD.Print($"R145S HDMIP cel={cel} texture={t?.GetWidth()}x{t?.GetHeight()} half={ts?.GetWidth()}x{ts?.GetHeight()}");}var variants=(System.Collections.IDictionary)(typeof(RuntimeSeedPacketRenderer).GetField("_backgroundVariantMips",BF)?.GetValue(renderer)??new System.Collections.Hashtable());foreach(System.Collections.DictionaryEntry en in variants){if(en.Key is int k&&en.Value is Texture2D[] arr)GD.Print($"R145S HDMIP variantCel={k} widths=[{string.Join(",",arr.Select(x=>x.GetWidth()))}]");}}
            var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();if(_purple){var want=new[]{"GATLING_PEA","TWIN_SUNFLOWER","WINTER_MELON","COB_CANNON","IMITATER","SPLIT_PEA"};var chosen=want.Where(w=>rt.ChooserPoolSeedIds.Contains(w)).Take(rt.ChooserRequiredCount).ToList();foreach(var w in rt.ChooserPoolSeedIds)if(chosen.Count<rt.ChooserRequiredCount&&!chosen.Contains(w))chosen.Add(w);picks=chosen;}var confirm=typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!;confirm.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});
            var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<20000)rt.Step();await Frames(3);
            Check("2-1 reaches Battle after real chooser confirm",rt.Phase==LevelPhase.Battle,$"phase={rt.Phase} guard={g} picks={string.Join(",",picks)}");
            await Capture("battle_seedbank");
            Check("battle seed bank packets use SeedPacket_Larger crisp1x mip (last draw)",renderer.LastBackgroundSource=="larger-mip"&&renderer.LastBackgroundTextureWidth==50,$"source={renderer.LastBackgroundSource} texW={renderer.LastBackgroundTextureWidth}");
            GD.Print($"R142S SUMMARY pass={_passed} fail={_failed} window={_width}x{_height}");
        }
        catch(Exception e){_failed++;GD.Print("R142S EXCEPTION "+e);GD.Print($"R142S SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2);GetTree().Quit(_failed==0?0:1);
    }
}
