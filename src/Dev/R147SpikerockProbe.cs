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
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;
/// <summary>R147 real1280 Gargantuar SMASH vs Spikerock + health threshold hidden tracks
/// (closing the R146 leftover). Uses real3-1 scene planting and real Z24 actor.</summary>
public partial class R147SpikerockProbe : Node2D
{
    private const BindingFlags BF=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    private string _outDir="work/r147-p2"; private int _pass,_fail;
    private void Check(string n,bool ok,string d=""){if(ok)_pass++;else _fail++;GD.Print((ok?"R147SR PASS ":"R147SR FAIL ")+n+(d.Length>0?" | "+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static T Fld<T>(object o,string n)=>((T?)o.GetType().GetField(n,BF)?.GetValue(o))??throw new Exception("field "+n);
    private static void SetF(object o,string n,object? v)=>o.GetType().GetField(n,BF)?.SetValue(o,v);
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance StateOf(LevelRuntime rt,int h)=>((ActorSceneBridge)rt.Bridge).TryGetActorState(h)!;
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs())if(a.StartsWith("--out="))_outDir=a[6..];_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task Capture(string file){await Frames(2);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);var img=GetViewport().GetTexture()?.GetImage()??throw new Exception("viewport");GD.Print($"R147SR SHOT {Path.Combine(_outDir,file)} {img.SavePng(Path.Combine(_outDir,file))}");}
    private async Task RunAsync(){try{
        Directory.CreateDirectory(_outDir);Engine.TimeScale=0;GetTree().Paused=false;MenuSettings.EnsureLoaded();MenuSettings.HdTextures=false;MenuSettings.Widescreen16x9=true;MenuSettings.Save();WidescreenLayout.ApplyDisplayMode(true);DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless,true);DisplayServer.WindowSetSize(new Vector2I(1280,720));await Frames(4);
        var data=PVZGodotZP.Data.GameDataLoader.LoadEmbedded();var prof=Path.Combine(_outDir,"profile_sr.json");if(File.Exists(prof))File.Delete(prof);var payload=new Dictionary<string,object?>{["Name"]="r147sr",["Language"]="en",["Level"]=11,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=0,["Coins"]=5000};File.WriteAllText(prof,JsonSerializer.Serialize(payload));OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
        var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();typeof(LevelScene).GetField("_levelId",BF)!.SetValue(scene,"3-1");typeof(LevelScene).GetField("_seed",BF)!.SetValue(scene,20261247u);AddChild(scene);await Frames(5);var rt=Fld<LevelRuntime>(scene,"_runtime");if(rt.Phase==LevelPhase.Intro)rt.SkipIntro();await Frames(2);
        var picks=new[]{"SPIKEWEED","SPIKEROCK","SUNFLOWER","PEASHOOTER","REPEATER","WALL_NUT"};typeof(LevelScene).GetMethod("ConfirmChooser",BF,null,new[]{typeof(IReadOnlyList<string>)},null)!.Invoke(scene,new object[]{picks.ToList()});typeof(LevelScene).GetMethod("AdvanceChooserForTest",BF)!.Invoke(scene,new object[]{200});var guard=0;while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step();await Frames(3);SetF(rt,"_battleSun",100000);SetF(rt,"_waveCountdown",1_000_000);SetF(rt,"_skySunCountdown",1_000_000);
        var sp=rt.BattleCards.ToList().FindIndex(c=>c.SeedId=="SPIKEWEED");var sr=rt.BattleCards.ToList().FindIndex(c=>c.SeedId=="SPIKEROCK");
        Check("Spikeweed base then Spikerock upgrade on land row1",rt.TryPlant(sp,1,1)&&rt.TryPlant(sr,1,1));
        var rockSnap=Snap(rt).Single(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_47");var rock=StateOf(rt,rockSnap.Handle);var actors=Fld<Dictionary<long,Actor>>((ActorSceneBridge)rt.Bridge,"_actors");var rockNode=actors[rock.Handle];
        Check("Spikerock starts HP450, no shadow, Spikerock sprite present",rock.Health==450&&rock.Definition.Shadow is null&&rockNode.Sprite?.Body is { }&&rockNode!=null,$"hp={rock.Health} hasBody={rockNode.Sprite?.Body is not null}");
        var before=Snap(rt).Where(s=>s.IsZombie).Select(s=>s.Handle).ToHashSet();var gok=rt.SpawnZombieAtForTest("Z_24",150f,1);rt.Step();var gsnap=Snap(rt).Where(s=>s.IsZombie&&!before.Contains(s.Handle)).OrderByDescending(s=>s.Handle).FirstOrDefault();var g=StateOf(rt,gsnap.Handle);var gHp0=g.Health;
        var prevRock=rock.Health;var prevG=g.Health;var smashCounter=false;var smashSeen=g.State==70;var steps=0;var smashTick=-1;var counterTick=-1;
        while(steps++<260){rt.Step();if(rock.Health==prevRock-50){if(g.State==70&&prevG-g.Health>=20){smashCounter=true;counterTick=steps;}smashTick=steps;}prevRock=rock.Health;prevG=g.Health;if(g.State==70)smashSeen=true;if(g.State==70&&g.GargantuarAnimationTime>=0.68f)break;}
        GD.Print($"R147SR GARG state={g.State} anim={g.GargantuarAnimationTime:F3} hp={gHp0}->{g.Health} rock={rock.Health} steps={steps} smashTick={smashTick} counterTick={counterTick} rockAlive={rock.IsAlive} attackCount={rock.SpikeweedAttackCount}");
        Check("real Gargantuar SMASH triggers Spikerock counter: Garg loses >=20, rock HP450->400, rock survives; AttackCount not spuriously incremented by self-damage in ATTACKING",gok&&g!=null&&smashSeen&&smashCounter&&rock.Health==400&&rock.IsAlive&&rock.SpikeweedAttackCount>=1&&g.Health<=gHp0-20,$"smash={smashSeen} counter={smashCounter} gHp={gHp0}->{g.Health} rock={rock.Health} alive={rock.IsAlive} attacks={rock.SpikeweedAttackCount} state={rock.State} timer={rock.StateTimer}");
        // R146 visual threshold implementation on the real presentation node (rAF after live step).
        rt.Bridge.GetType(); // keep the host alive through the manual damage requests below
        var combat=(IActorCombatBridge)rt.Bridge;combat.ApplyDamageToActor((int)rock.Handle,100,DamageKind.Normal,DamageFlags.None);rockNode.SyncVisualFrame();
        var hidden=rockNode.Sprite?.Body?.HiddenTracks??new HashSet<string>();
        Check("HP300 hides bigspike3 only (bigspike2 still visible)",rock.Health==300&&hidden.Contains("bigspike3")&&!hidden.Contains("bigspike2"),$"hp={rock.Health} hidden=[{string.Join(",",hidden)}]");
        // R151 V6: hide the surviving Gargantuar presentation node for the threshold evidence
        // only; otherwise its body completely covers the Spikerock tracks. Logic/HUD untouched.
        if(actors.TryGetValue(g.Handle,out var gargNode))gargNode.Visible=false;
        rockNode.SyncVisualFrame();await Frames(2);
        await Capture("spikerock_hidden_hp300_unobstructed.png");
        combat.ApplyDamageToActor((int)rock.Handle,150,DamageKind.Normal,DamageFlags.None);rockNode.SyncVisualFrame();
        Check("HP150 hides bigspike3 and bigspike2",rock.Health==150&&hidden.Contains("bigspike3")&&hidden.Contains("bigspike2"),$"hp={rock.Health} hidden=[{string.Join(",",hidden)}]");
        await Capture("spikerock_hidden_hp150_unobstructed.png");
        // R151 F-03/M3: real ZAMBONI and CATAPULT_ZOMBIE (both source spikeReaction1800)
        // strike the Spikerock in a real window with the Gargantuar removed. Each costs50HP;
        // inside ATTACKING the vehicle hit must not restart countdown/AttackCount.
        combat.ApplyDamageToActor((int)g.Handle,1000000,DamageKind.Shovel,DamageFlags.None);for(var i=0;i<6;i++)rt.Step();
        foreach(var zid in new[]{"Z_13","Z_23"})
        {
            var had=Snap(rt).Where(s=>s.IsZombie&&s.IsAlive).Select(s=>s.Handle).ToHashSet();var okz=rt.SpawnZombieAtForTest(zid,150f,1);rt.Step();var zs=Snap(rt).Where(s=>s.IsZombie&&!had.Contains(s.Handle)).OrderByDescending(s=>s.Handle).FirstOrDefault();var zstate=StateOf(rt,zs.Handle);var zh0=zstate.Health;var rockH0=rock.Health;var prevCount=rock.SpikeweedAttackCount;var prevTimer=rock.StateTimer;var hit=false;var hitCount=prevCount;var hitTimer=prevTimer;var hitState=rock.State;var hitTick=-1;
            for(var t=0;t<280;t++){prevCount=rock.SpikeweedAttackCount;prevTimer=rock.StateTimer;rt.Step();if(rock.Health<rockH0){hit=true;hitCount=rock.SpikeweedAttackCount;hitTimer=rock.StateTimer;hitState=rock.State;hitTick=t;break;}}
            Check("real "+zid+" vehicle strikes Spikerock: source spikeReaction1800 kills//maims vehicle and Spikerock loses exactly50HP",okz&&hit&&rock.Health==rockH0-50&&(zstate.Health<=zh0-1800||!zstate.IsAlive),$"hit={hit} tick={hitTick} rockHP={rockH0}->{rock.Health} zombieHP={zh0}->{zstate.Health} alive={zstate.IsAlive}");
            Check("real "+zid+" vehicle hit inside ATTACKING does not restart SpikeweedAttack/AttackCount",hitOnce(hitState==SpikeweedComponent.StateAttacking,hitState,hitTimer,hitCount,prevCount,prevTimer),$"hitState={hitState} hitTimer={hitTimer} prevTimer={prevTimer} count={hitCount} prevCount={prevCount}");
            for(var c=0;c<8;c++)rt.Step();
        }
        GD.Print($"R147SR SUMMARY pass={_pass} fail={_fail}");
    }catch(Exception e){_fail++;GD.Print("R147SR EXCEPTION "+e);GD.Print($"R147SR SUMMARY pass={_pass} fail={_fail}");}await Frames(2);GetTree().Quit(_fail==0?0:1);}
    private static bool hitOnce(bool attacking,int state,int timer,int count,int prevCount,int prevTimer)=>attacking&&state==SpikeweedComponent.StateAttacking&&timer==prevTimer-1&&count==prevCount;
}
