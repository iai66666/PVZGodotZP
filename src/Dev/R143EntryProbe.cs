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

/// <summary>R143 real-window house-entry probe. Boots actual roof5-1 or pool3-1, lets
/// a real winner cross x<=-100, then ticks the frozen WalkIntoHouse cutscene and captures
/// key times. Logs source positions, z, altitude and roof anim_idle vs generic walk.</summary>
public partial class R143EntryProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r143-entry",_case="roof";private int _width=800,_height=600,_pass,_fail;
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R143E PASS ":"R143E FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Capture(string name){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,name+".png");GD.Print($"R143E SHOT {p} {img.SavePng(p)}");}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--case="))_case=a[7..];else if(a.StartsWith("--width="))_width=int.Parse(a[8..]);else if(a.StartsWith("--height="))_height=int.Parse(a[9..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;
            var wide=_width>800;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=wide;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(wide);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_width,_height));await Frames(3);
            var data=GameDataLoader.LoadEmbedded();bool roof=_case=="roof";string lvl=roof?"5-1":"3-1";int ordinal=roof?41:21;
            var prof=Path.Combine(_outDir,$"r143entry_{_case}_{_width}.json");if(File.Exists(prof))File.Delete(prof);
            var payload=new Dictionary<string,object?>{["Name"]="r143entry",["Language"]="en",["Level"]=ordinal,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["StorePurchases"]=new Dictionary<string,int>{{"POOL_CLEANER",1},{"ROOF_CLEANER",1}},["Coins"]=5000};
            File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,lvl);typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261225u);AddChild(scene);await Frames(5);
            var rt=Fld<LevelRuntime>(scene,"_runtime");GD.Print($"R143E START case={_case} level={rt.Definition.Id} terrain={rt.Plan.Terrain} window={_width}x{_height}");
            if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
            if(rt.Phase==LevelPhase.Chooser){var picks=rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});}
            var g=0;while(rt.Phase!=LevelPhase.Battle&&g++<5000)rt.Step();await Frames(2);
            typeof(LevelRuntime).GetField("_waveCountdown",BF)!.SetValue(rt,1000000);typeof(LevelRuntime).GetField("_waveCountdownStart",BF)!.SetValue(rt,1000000);typeof(LevelRuntime).GetField("_zombieHealthToNextWave",BF)!.SetValue(rt,-1);
            Check("real level enters Battle",rt.Phase==LevelPhase.Battle,$"phase={rt.Phase} g={g}");
            if(roof){Check("roof cleaner mower present for shadow verification",rt.MowerIsRoofCleaner(0),"alt="+rt.MowerAltitude(0)+" mowerY="+rt.MowerY(0));}
            else{Check("pool cleaner mower present for shadow verification",rt.MowerIsPoolCleaner(2),"alt="+rt.MowerAltitude(2)+" mowerY="+rt.MowerY(2)+" mowerX="+rt.MowerX(2));}
            Check("spawn real house-entry winner",rt.SpawnHouseEntryZombieForTest(-99f,2));
            var enterGuard=0;while(!rt.HouseEntryActive&&enterGuard++<40)rt.Step();Check("winner triggers HouseEntry",rt.HouseEntryActive,$"guard={enterGuard}");await Frames(2);await Capture($"{_case}_{_width}_t0_hidden");
            var update=typeof(LevelScene).GetMethod("UpdateHouseEntryZombie",BF)!;
            var actor=(Actor?)typeof(LevelScene).GetField("_houseEntryActor",BF)!.GetValue(scene);if(actor==null)throw new Exception("house actor null");
            int[] targets=roof?new[]{1510,4000,4500,5000,6000}:new[]{1510,2000,3500};
            foreach(var target in targets){var guard=0;while(rt.HouseEntryActive&&rt.HouseEntryTicks<target&&guard++<2200){rt.Step();update.Invoke(scene,null);if(!rt.HouseEntryActive)break;}var st=actor.State;var anim=actor.Sprite?.Body?.CurrentAnimation?.Name??"null";var cursor=actor.Sprite?.Body?.Cursor??-1;GD.Print($"R143E STATE case={_case} t={rt.HouseEntryTicks} phase={rt.Phase} X={st.X:F2} Y={st.Y:F2} alt={st.Altitude:F1} row={st.Row} z={actor.ZIndex} vis={actor.Visible} anim={anim} cursor={cursor:F2}");await Capture($"{_case}_{_width}_t{rt.HouseEntryTicks}");if(roof&&target==4000)Check("roof t4000 fixed chimney anchor x=-180 y=210 z=Grave0 alt=200",Math.Abs(st.X+180)<.01f&&Math.Abs(st.Y-210)<.01f&&actor.ZIndex==RowBandZ.Grave(0)&&Math.Abs(st.Altitude-200)<.01f,$"x={st.X} y={st.Y} z={actor.ZIndex} alt={st.Altitude}");if(roof&&target==4500)Check("roof t4500 EASE_IN altitude150",Math.Abs(st.Altitude-150)<.01f,$"alt={st.Altitude}");if(roof&&target==5000)Check("roof t5000 altitude0 after chimney descent",Math.Abs(st.Altitude)<.01f,$"alt={st.Altitude}");if(roof&&target==1510)Check("roof idle loop animation at t1510",anim=="anim_idle"&&cursor>0f,$"anim={anim} cursor={cursor}");if(!roof&&target==1510)Check("pool entry position adjusted -80 and y250 row2",Math.Abs(st.Y-250)<.01f&&st.Row==2&&st.X<-150f,$"x={st.X} y={st.Y} row={st.Row}");}
            GD.Print($"R143E SUMMARY case={_case} width={_width} pass={_pass} fail={_fail}");
        }
        catch(Exception e){_fail++;GD.Print("R143E EXCEPTION "+e);GD.Print($"R143E SUMMARY case={_case} width={_width} pass={_pass} fail={_fail}");}
        await Frames(2);GetTree().Quit(_fail==0?0:1);
    }
}
