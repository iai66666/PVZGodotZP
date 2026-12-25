using System;
using System.Collections;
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

/// <summary>R140 real-window Chinese/English store dialog probe. Loads the actual zh/en
/// store_strings.json through StartupAssets and drives StoreScreenOverlay's real dialog
/// builders: Chinese purchase confirm, not-enough-money, MORE_SLOTS; English confirm.
/// Captures each modal and checks title/body/buttons + font selection.</summary>
public partial class R140StoreZhProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r140-bugfix"; private int _passed,_failed; private int _width=800,_height=600;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R140S PASS ":"R140S FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static object? Call(object o,string n,params object?[] a)=>(o.GetType().GetMethod(n,BF)??throw new Exception("method "+n)).Invoke(o,a);
    private async Task<Image> Capture(string name){await Frames(1);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("no viewport");var p=Path.Combine(_outDir,name+".png");var e=img.SavePng(p);GD.Print($"R140S SHOT {name} {img.GetWidth()}x{img.GetHeight()} err={e}");return img;}
    private (StoreScreenOverlay Store, Control Root, UserProfile Profile) MakeStore(string tag,string lang,int coins,int purchases,Vector2 pos)
    {
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var path=Path.Combine(_outDir,"r140s_"+tag+".json");if(File.Exists(path))File.Delete(path);
        var payload=new Dictionary<string,object?>{["Name"]=tag,["Language"]=lang,["Level"]=1,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=purchases,["Coins"]=coins,["CoinsEarnedTotal"]=coins};
        File.WriteAllText(path,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",path);var profile=UserProfileStore.LoadOrCreate();profile.Language=lang;profile.Coins=coins;profile.Purchases=purchases;profile.StorePurchases=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        var assets=new StartupAssets();assets.Validate();assets.LoadLocalization(profile.Language);
        var root=new Control{Name="R140StoreRoot_"+tag,Position=pos,Size=new Vector2(800,600)};AddChild(root);
        var store=new StoreScreenOverlay{Name="R140ZhStore_"+tag,Assets=assets,Localization=assets.Localization,Profile=profile};root.AddChild(store);return(store,root,profile);
    }
    private async Task WaitInteractive(StoreScreenOverlay s){var g=0;while(!s.IsInteractive&&g++<500)s.DevAdvanceTicks(1);await Frames(2);}
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--width="))_width=int.Parse(a[8..]);else if(a.StartsWith("--height="))_height=int.Parse(a[9..]);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;if(DisplayServer.GetName()=="headless"){GD.Print("R140S FAIL headless");GetTree().Quit(2);return;}
            var wide=_width>800;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=wide;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(wide);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(_width,_height));await Frames(3);var storePos=WidescreenLayout.ContentOffset(WidescreenLayout.VisibleSize());
            var zh=JsonDocument.Parse(File.ReadAllText(Path.Combine("D:/all/项目/PVZGodotZP/assets_local/generated/startup_slice/text/store_strings.json"))).RootElement.GetProperty("zh");
            string Z(string k)=>zh.GetProperty(k).GetString()??"";
            var (s,root,p)=MakeStore("zhbuy","zh-Hans",5000,0,storePos);await WaitInteractive(s);await Capture("store_zh_page");
            Check("store HD mirror loaded unconditionally while global HdTextures=false",!MenuSettings.HdTextures&&s.StoreHdTextureCount>0&&s.StoreHdFailedTextureCount==0,$"globalHd={MenuSettings.HdTextures} hdTextures={s.StoreHdTextureCount} originalFallback={s.StoreOriginalTextureCount} failed={s.StoreHdFailedTextureCount}");
            var slot=Enumerable.Range(0,9).First(i=>s.GetItemAtSlot(i)?.Id=="PACKET_UPGRADE");var it=s.GetItemAtSlot(slot)!;GD.Print($"R140S ZH item={it.Id} cost={s.GetCost(it)} coins={s.State.Coins}");
            Call(s,"OnItemClicked",slot);await Frames(2);
            Check("zh purchase confirm title/body are loaded Chinese",s.HasDialog&&s.DialogTitle==Z("BUY_ITEM_HEADER")&&s.DialogBody==Z("BUY_ITEM"),$"title=[{s.DialogTitle}] body=[{s.DialogBody}]");
            Check("zh purchase confirm YES/NO buttons remain original localized buttons",s.DialogButtons.SequenceEqual(new[]{Z("DIALOG_BUTTON_YES"),Z("DIALOG_BUTTON_NO")})&&s.StoreDialogFonts.StartsWith("title=cn19 body=cn15"),$"buttons=[{string.Join(",",s.DialogButtons)}] fonts={s.StoreDialogFonts}");
            await Capture("store_zh_buy_confirm");Call(s,"ResolveDialog",1);await Frames(2);
            Call(s,"ConfirmPurchase",it);await Frames(2);
            var expectMore=Z("NOW_YOU_CAN_CHOOSE_X_SEEDS").Replace("%d","7");
            Check("zh MORE_SLOTS title/body localized and %d formatted with7",s.HasDialog&&s.DialogTitle==Z("MORE_SLOTS")&&s.DialogBody==expectMore,$"title=[{s.DialogTitle}] body=[{s.DialogBody}]");
            Check("zh MORE_SLOTS OK button remains localized 确定",s.DialogButtons.SequenceEqual(new[]{Z("DIALOG_BUTTON_OK")}),$"buttons=[{string.Join(",",s.DialogButtons)}]");
            await Capture("store_zh_more_slots");root.QueueFree();await Frames(3);
            var (s2,root2,p2)=MakeStore("zhpoor","zh-Hans",10,0,storePos);await WaitInteractive(s2);var rslot=Enumerable.Range(0,9).First(i=>s2.GetItemAtSlot(i)?.Id=="RAKE");Call(s2,"OnItemClicked",rslot);await Frames(2);
            Check("zh balance-insufficient title/body localized",s2.HasDialog&&s2.DialogTitle==Z("NOT_ENOUGH_MONEY")&&s2.DialogBody==Z("CANNOT_AFFORD_ITEM"),$"title=[{s2.DialogTitle}] body=[{s2.DialogBody}]");
            Check("zh balance-insufficient OK button remains localized 确定",s2.DialogButtons.SequenceEqual(new[]{Z("DIALOG_BUTTON_OK")}),$"buttons=[{string.Join(",",s2.DialogButtons)}]");
            await Capture("store_zh_not_enough");root2.QueueFree();await Frames(3);
            var (s3,root3,p3)=MakeStore("enbuy","en",5000,0,storePos);await WaitInteractive(s3);Call(s3,"OnItemClicked",slot);await Frames(2);
            Check("EN purchase confirm still English and YES/NO",s3.HasDialog&&s3.DialogTitle=="Buy this item?"&&s3.DialogBody=="Are you sure you want to buy this item?"&&s3.DialogButtons.SequenceEqual(new[]{"YES","NO"}),$"title=[{s3.DialogTitle}] body=[{s3.DialogBody}] buttons=[{string.Join(",",s3.DialogButtons)}]");
            await Capture("store_en_buy_confirm");
            GD.Print($"R140S SUMMARY pass={_passed} fail={_failed}");
        }
        catch(Exception e){_failed++;GD.Print("R140S EXCEPTION "+e);GD.Print($"R140S SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2);GetTree().Quit(_failed==0?0:1);
    }
}
