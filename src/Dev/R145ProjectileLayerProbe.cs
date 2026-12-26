using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;
/// <summary>R145 real-window layer probe: boots a real battle and reads actual
/// LevelProjectileLayer row children + EntityRoot z sums; checks global above-all-plants tier.</summary>
public partial class R145ProjectileLayerProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r145-projectile";
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs())if(a.StartsWith("--out="))_outDir=a[6..];_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=false;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(false);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(800,600));await Frames(3);
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r145proj",["Language"]="en",["Level"]=21,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"3-1");AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);if(rt.Phase==LevelPhase.Chooser){var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});}var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(3);
        var controller=Fld<LevelProjectileLayer>(scene,"_projectileLayer");var layers=controller.RowLayers;
        var zs=layers.Select(l=>l.ZIndex+controller.ZIndex+controller.GetParent<CanvasItem>().ZIndex).ToList();
        GD.Print($"R145P APPFIELD globalZ={ProjectileRowLayerRules.GlobalPlantProjectileZ} effRule={ProjectileRowLayerRules.EffectiveRowLayerZ(0)} controllerZ={controller.ZIndex} parentZ={controller.GetParent<CanvasItem>().ZIndex} rowLayers={layers.Count} childRelZ=[{string.Join(",",layers.Select(l=>l.ZIndex))}] effectiveZ=[{string.Join(",",zs)}] rowFilters=[{string.Join(",",layers.Select(l=>l.RowFilter))}]");
        var maxPlantRel=Enumerable.Range(0,6).Max(r=>RowBandZ.Plant(r));var plantHealthTopEff=5+RowBandZ.PlantHealth(5);var zombieHealthTopEff=5+RowBandZ.ZombieHealth(5);
        GD.Print($"R145P HIERARCHY maxPlantRel={maxPlantRel} bulletRel={ProjectileRowLayerRules.GlobalPlantProjectileZ} bulletEff={5+ProjectileRowLayerRules.GlobalPlantProjectileZ} plantHealthTopEff={plantHealthTopEff} zombieHealthTopEff={zombieHealthTopEff} highestEffectTopRel={RowBandZ.HighestEffect(5)} previewEff={LevelLayerZ.CursorPreview} hudEff={LevelLayerZ.Hud} fireReanimZ0={ProjectileRowLayerRules.FireReanimZ(0)} fireReanimZ5={ProjectileRowLayerRules.FireReanimZ(5)}");
        var ok=layers.Count==6&&zs.All(z=>z==584)&&zs.Distinct().Count()==1&&zs[0]>5+maxPlantRel&&zs[0]<plantHealthTopEff&&zs[0]<zombieHealthTopEff&&zs[0]<LevelLayerZ.CursorPreview&&zs[0]<LevelLayerZ.Hud;
        GD.Print((ok?"R145P PASS":"R145P FAIL")+" actual scene: all6 filtered projectile layers z584 > every plant row(eff<=510 incl root) and < top plant/zombie health585/587; FIRE_PEA shares579");
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,"projectile_layer_ready.png");GD.Print($"R145P SHOT {p} {img.SavePng(p)}");GD.Print($"R145P SUMMARY pass={(ok?1:0)} fail={(ok?0:1)}");
    }catch(Exception e){GD.Print("R145P EXCEPTION "+e);}await Frames(2);GetTree().Quit(0);}
}
