using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>R143 store status-font probe (real window). Makes actual SOLD_OUT (all4
/// packet upgrades/rake owned) and COMING_SOON (Level45, page2 POTTED_MARIGOLD needs
/// finished) states and captures EN HouseofTerror16 / zh cn19 outined red labels.</summary>
public partial class R143StoreStatusProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r143-store-status";private int _width=800,_height=600,_pass,_fail;
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static object? Fld(object o,string n)=>o.GetType().GetField(n,BF)?.GetValue(o);
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R143F PASS ":"R143F FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task<Image> Capture(string name){await Frames(1);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");var p=Path.Combine(_outDir,name+".png");GD.Print($"R143F SHOT {p} {img.SavePng(p)}");return img;}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--width="))_width=int.Parse(a[8..]);else if(a.StartsWith("--height="))_height=int.Parse(a[9..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task<(StoreScreenOverlay S,Control Root)> Make(string tag,string lang,int level,int purchases,string storePurchases)
    {
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var path=Path.Combine(_outDir,"r143f_"+tag+".json");if(File.Exists(path))File.Delete(path);
        var payload=new Dictionary<string,object?>{["Name"]=tag,["Language"]=lang,["Level"]=level,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=purchases,["StorePurchases"]=JsonSerializer.Deserialize<Dictionary<string,int>>(storePurchases),["Coins"]=5000,["CoinsEarnedTotal"]=5000};
        File.WriteAllText(path,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",path);var profile=UserProfileStore.LoadOrCreate();profile.Language=lang;
        var assets=new StartupAssets();assets.Validate();assets.LoadLocalization(profile.Language);var root=new Control{Name="R143StoreRoot_"+tag,Position=WidescreenLayout.ContentOffset(WidescreenLayout.VisibleSize()),Size=new Vector2(800,600)};AddChild(root);
        var store=new StoreScreenOverlay{Name="R143StatusStore_"+tag,Assets=assets,Localization=assets.Localization,Profile=profile};root.AddChild(store);return(store,root);
    }
    private async Task WaitInteractive(StoreScreenOverlay s){var g=0;while(!s.IsInteractive&&g++<500)s.DevAdvanceTicks(1);await Frames(2);}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;var wide=_width>800;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=wide;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(wide);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_width,_height));await Frames(3);
            foreach(var lang in new[]{"en","zh-Hans"}){
                var (s,root)=await Make(lang+"_sold",lang,45,4,"{\"RAKE\":1,\"GATLING_PEA\":1}");await WaitInteractive(s);var f=(MenuFont?)Fld(s,"_fontStatus");GD.Print($"R143F FONT lang={lang} state=sold name={f?.Name}");Check(lang+" status font "+ (lang=="en"?"HouseofTerror16":"cn19"),f?.Name==(lang=="en"?"HouseofTerror16":"cn19"),$"name={f?.Name}");await Capture($"store_{lang}_soldout");root.QueueFree();await Frames(3);
                var (s2,root2)=await Make(lang+"_soon",lang,45,0,"{}");await WaitInteractive(s2);typeof(StoreScreenOverlay).GetField("_page",BF)!.SetValue(s2,2);await Frames(3);var f2=(MenuFont?)Fld(s2,"_fontStatus");GD.Print($"R143F FONT lang={lang} state=soon name={f2?.Name} page={s2.Page}");await Capture($"store_{lang}_comingsoon");root2.QueueFree();await Frames(3);
            }
            GD.Print($"R143F SUMMARY pass={_pass} fail={_fail}");
        }
        catch(Exception e){_fail++;GD.Print("R143F EXCEPTION "+e);GD.Print($"R143F SUMMARY pass={_pass} fail={_fail}");}
        await Frames(2);GetTree().Quit(_fail==0?0:1);
    }
}
