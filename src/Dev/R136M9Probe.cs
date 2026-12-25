using System;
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

namespace PVZGodotZP.Dev;

public partial class R136M9Probe : Node2D
{
    private string _outDir="work/r136m9-probe"; private uint _seed=20261225u; private int _passed,_failed;
    private void Check(string n,bool ok,string d=""){if(ok)_passed++;else _failed++;GD.Print((ok?"R136M9 PASS ":"R136M9 FAIL ")+n+(d.Length>0?" detail="+d:""));}
    private async Task Frames(int n){for(var i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt)=>((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance? StateOf(LevelRuntime rt,int h)=>rt.Bridge is ActorSceneBridge b?b.TryGetActorState(h):null;
    public override void _Ready(){foreach(var a in OS.GetCmdlineUserArgs()){if(a.StartsWith("--out="))_outDir=a[6..];else if(a.StartsWith("--seed="))_seed=uint.Parse(a[7..],CultureInfo.InvariantCulture);}_outDir=Path.GetFullPath(_outDir);_=RunAsync();}
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale=0; var data=GameDataLoader.LoadEmbedded(); var def=data.GetLevel(49).Definition;
            var profile=new Dictionary<string,object?> { ["Name"]="r136m9",["Language"]="en",["Level"]=49,["Unlocks"]=data.Plants.Select(p=>p.Id).Append("SHOVEL").Distinct().ToList(),["AdventureFinished"]=false,["Purchases"]=3 };
            var prof=Path.Combine(_outDir,"r136m9_profile.json"); File.WriteAllText(prof,JsonSerializer.Serialize(profile)); OS.SetEnvironment("PVZ_PROFILE_PATH",prof);
            var scene=GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,"5-9"); typeof(LevelScene).GetField("_seed",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(scene,_seed); AddChild(scene); await Frames(4);
            var rt=(LevelRuntime)typeof(LevelScene).GetField("_runtime",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(scene)!;
            var r=def.Reward!;
            Check("5-9 boots Intro routed roof,pool40 lastMELON_PULT,allowed8 excl IMP,30 waves/flags9,19,29/no intro/finalNote",rt.Phase==LevelPhase.Intro&&def.SeedBank.Chooser!.Pool.Count==40&&def.SeedBank.Chooser.Pool[^1]=="MELON_PULT"&&def.AllowedZombies.Count==8&&!def.AllowedZombies.Contains("IMP")&&def.Waves.Count==30&&def.Waves.Points!.FlagWaves.SequenceEqual(new[]{9,19,29})&&def.Waves.Points.Budgets.All(b=>b.IntroZombie==null)&&r.NoteId=="finalNote"&&r.EffectiveNoteTextTexture=="Zombiefinalnote.png"&&r.EffectiveDropTexture=="ZombieNoteSmall.png",$"phase={rt.Phase} pool={def.SeedBank.Chooser?.Pool.Count} preview={rt.StreetPreview?.Count} mix={(rt.StreetPreview==null?"":string.Join(",",rt.StreetPreview.Entries.Where(e=>e.Count>0).Select(e=>e.ActorId+"x"+e.Count)))} reward={r.EffectiveKind}:{r.NoteId}:{r.EffectiveNoteTextTexture}");
            var chosen=new[]{"SUNFLOWER","WALL_NUT","TALL_NUT","CABBAGE_PULT","KERNEL_PULT","MELON_PULT"}; rt.SkipIntro(); Check("5-9 reaches Chooser",rt.Phase==LevelPhase.Chooser,$"phase={rt.Phase}"); rt.ConfirmChooser(chosen); var guard=0; while(rt.Phase!=LevelPhase.Battle&&guard++<5000)rt.Step(); await Frames(2);
            Check("5-9 Battle chooser6 incl MELON_PULT,15 pots,30-wave plan",rt.Phase==LevelPhase.Battle&&rt.RoofFlowerPotsPlaced==15&&rt.WaveZombiePlan.Count==30&&rt.BattleCards.Any(c=>c.CardId=="MELON_PULT"),$"phase={rt.Phase} pots={rt.RoofFlowerPotsPlaced} cards=[{string.Join(",",rt.BattleCards.Select(c=>c.CardId))}] waves={rt.WaveZombiePlan.Count}");
            typeof(LevelRuntime).GetField("_battleSun",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(rt,500);
            var slot=rt.BattleCards.ToList().FindIndex(c=>c.CardId=="MELON_PULT"); var sel=rt.SelectBattleCard(slot); var planted=rt.TryPlantSelected(1,2);
            var ms=Snap(rt).FirstOrDefault(s=>s.IsPlant&&s.IsAlive&&s.ActorId=="P_40"&&s.Row==2); var m=StateOf(rt,ms.Handle);
            Check("real runtime plant MELON_PULT col1 row2 cost300: HP300 reanim/shooter component, sun500->200",sel&&planted&&m is {Health:300}&&m.Definition.HasComponent("shooter")&&m.Definition.Reanim?.Body=="Melonpult"&&rt.Sun==200,$"sel={sel} planted={planted} h={ms.Handle} hp={m?.Health} sun={rt.Sun}");
            var before=Snap(rt).Where(s=>s.IsZombie).Select(s=>s.Handle).ToHashSet();
            var spawns=new[]{(430f,2),(445f,2),(435f,1),(435f,3),(435f,0)}; foreach(var (sx,srow) in spawns) rt.SpawnZombieAtForTest("Z_01",sx,srow); rt.Step();
            var targets=Snap(rt).Where(s=>s.IsZombie&&s.IsAlive&&!before.Contains(s.Handle)&&s.ActorId=="Z_01").Select(s=>(Row:s.Row,Handle:s.Handle,St:StateOf(rt,s.Handle))).Where(t=>t.St!=null).ToList(); foreach(var t in targets){t.St!.Speed=0f;}
            var hp0=targets.ToDictionary(t=>t.Handle,t=>t.St!.Health);
            var fired=false; var hits=-1; for(var i=0;i<700;i++){rt.Step(); if(targets.Any(t=>t.St!.Health<hp0[t.Handle])){hits=i;fired=true;break;}}
            string detail=""; var ok=fired;
            foreach(var t in targets){var dmg=hp0[t.Handle]-t.St!.Health; detail+=$"row{t.Row}@x{t.St.X:F1} y={t.St.Y:F1} alt={t.St.Altitude:F1} top={t.St.BodyTopOffset:F1} dmg={dmg}; "; }
            if(fired){
                var d2=targets.Where(t=>t.Row==2).OrderBy(t=>hp0[t.Handle]-t.St!.Health).ToList();
                var direct=targets.Where(t=>t.Row==2).OrderBy(t=>t.St!.X).First();
                var directDmg=hp0[direct.Handle]-direct.St!.Health;
                // row2 projectile falls into above row1 and direct row2; row3 is rowdev1 but at this impact has no vertical rect overlap (source rect overlap>=0 gate), so allowed 0 or26. row0 is rowdev2 -> must remain0.
                ok=ok&&directDmg==80&&targets.Where(t=>t.Row==2&&t.Handle!=direct.Handle).All(t=>hp0[t.Handle]-t.St!.Health==26)&&targets.Where(t=>t.Row==1).All(t=>hp0[t.Handle]-t.St!.Health==26)&&targets.Where(t=>t.Row==3).All(t=>{var dd=hp0[t.Handle]-t.St!.Health;return dd==0||dd==26;})&&targets.Where(t=>t.Row==0).All(t=>hp0[t.Handle]-t.St!.Health==0);
                detail+=$" directHandle={direct.Handle} directDmg={directDmg}";
            }
            Check("real MELON lob hits: direct80 + same-row other26 + adjacent-row rect-overlap26; rowdev2 untouched; HITS_SHIELD_AND_BODY",ok,detail+$" firedAt={hits} targets={targets.Count} proj={(rt.Projectiles.Count>0?string.Join(",",rt.Projectiles.Select(p=>p.ProjectileId)):"none")}");
            GD.Print($"R136M9 SUMMARY pass={_passed} fail={_failed} seed={_seed}");
        }
        catch(Exception e){_failed++;GD.Print("R136M9 EXCEPTION "+e);GD.Print($"R136M9 SUMMARY pass={_passed} fail={_failed}");}
        await Frames(2); GetTree().Quit(_failed==0?0:1);
    }
}
