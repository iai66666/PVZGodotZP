using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

// v1.0.24 persistent assertion scene: real LevelScene + real runtime spawn paths without letting
// the scene's _Process present the freshly spawned nodes first. After the single triggering Step,
// every newly spawned zombie's visual root Position must already equal its final State.X/Y (e.g.
// graveX, potPixelX, pool cell, roof drop cell) rather than the rolled right-edge X or pre-target
// stance. Run headless:
//   Godot --headless --path . --audio-driver Dummy -- --scene=res://src/Dev/RiseSpawnFlashSelfTest.tscn
public partial class RiseSpawnFlashSelfTest : Node
{
    private const BindingFlags NF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static object? GetF(object o, string n) => o.GetType().GetField(n, NF)?.GetValue(o);
    private static void SetF(object o, string n, object? v) => (o.GetType().GetField(n, NF) ?? throw new Exception("no field " + n)).SetValue(o, v);
    private int _pass, _fail;
    public override void _Ready()
    {
        GD.Print("V124 SELFTEST _Ready");
        CallDeferred(nameof(RunAll));
    }
    private LevelScene? _scene;
    private LevelRuntime _rt = null!;
    private ActorSceneBridge _bridge = null!;

    private void Check(string name, bool ok, string detail)
    {
        if (ok) _pass++; else _fail++;
        GD.Print((ok ? "PASS " : "FAIL ") + "V124 " + name + " " + detail);
    }
    private static string F(float v) => v.ToString("0.###", Inv);
    private static bool Near(float a, float b, float eps = 0.001f) => MathF.Abs(a - b) <= eps;

    private Dictionary<long, Actor> AllActors()
    {
        var result = new Dictionary<long, Actor>();
        if (GetF(_bridge, "_actors") is IDictionary dict)
            foreach (DictionaryEntry e in dict)
                if (e.Value is Actor a) result[Convert.ToInt64(e.Key)] = a;
        return result;
    }

    private async Task Frame(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<bool> LoadBattle(string levelId)
    {
        if (_scene != null && GodotObject.IsInstanceValid(_scene))
        {
            RemoveChild(_scene);
            _scene.QueueFree();
            _scene = null;
            await Frame(2);
        }
        GD.Print("V124 SELFTEST load begin " + levelId);
        var s = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
        SetF(s, "_levelId", levelId); SetF(s, "_levelFromArgs", true); SetF(s, "_mute", true);
        SetF(s, "_playerName", "V124SpawnSelfTest"); SetF(s, "_playerNameExplicit", true);
        AddChild(s);
        await Frame(2);
        _scene = s; _rt = (LevelRuntime)GetF(s, "_runtime")!; _bridge = (ActorSceneBridge)GetF(s, "_bridge")!;
        s.SetProcess(false);
        var rt = _rt;
        GD.Print("V124 SELFTEST after add phase=" + rt.Phase + " level=" + levelId);
        for (var i = 0; i < 400000 && rt.Phase is LevelPhase.Intro or LevelPhase.Chooser or LevelPhase.ReadySetPlant or LevelPhase.LawnLay; i++)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var pool = rt.ChooserPoolSeedIds; var need = rt.ChooserRequiredCount;
                rt.ConfirmChooser(pool.Take(Math.Min(need, pool.Count)).ToList());
                continue;
            }
            rt.DevSkipDaveToIdle(); rt.Step();
        }
        GD.Print("V124 SELFTEST phase end=" + rt.Phase + " level=" + levelId);
        if (rt.Phase != LevelPhase.Battle) return false;
        rt.DevSkipDaveToIdle();
        SetF(rt, "_battleSun", 1000000);
        SetF(rt, "_waveCountdown", 1000000000); SetF(rt, "_waveCountdownStart", 1000000000);
        SetF(rt, "_hugeWaveCountdown", 1000000000); SetF(rt, "_skySunCountdown", 1000000000);
        SetF(rt, "_zombieHealthToNextWave", -1);
        SetF(rt, "_selectedCard", -1);
        SetF(rt, "_riseFromGraveCounter", 0);
        SetF(rt, "_finalWaveCueCountdown", 0);
        if (rt.Plan.Terrain is TerrainKind.Night or TerrainKind.Fog)
            foreach (var g in rt.Graves) if (g.IsAlive) g.Counter = 100;
        if (GetF(rt, "_mowers") is IDictionary md) foreach (MowerRuntime m in md.Values) m.Phase = MowerPhase.Finished;
        _scene.SetPlantHealthDisplayEnabled(false);
        _scene.SetZombieHealthDisplayEnabled(true);
        return true;
    }

    private bool AllPositionsMatch(string label, int guard = 0)
    {
        var actors = AllActors().Values.Where(a => a.State != null && a.State.IsZombie && !a.State.IsPreview).ToList();
        var bad = new List<string>();
        foreach (var a in actors)
        {
            if (!Near(a.Position.X, a.State.X) || !Near(a.Position.Y, a.State.Y))
                bad.Add($"h{a.Handle}:{a.State.ActorId.Value} draw=({F(a.Position.X)},{F(a.Position.Y)}) state=({F(a.State.X)},{F(a.State.Y)})");
        }
        Check(label + "-POSITION-MATCH", actors.Count >= guard && actors.Count > 0 && bad.Count == 0,
            $"zombies={actors.Count} minExpected={guard} mismatches=[{string.Join(";", bad.Take(6))}]");
        return actors.Count >= guard && bad.Count == 0;
    }

    private void CheckNoRightFlash(string label)
    {
        var actors = AllActors().Values.Where(a => a.State != null && a.State.IsZombie && !a.State.IsPreview).ToList();
        // Only override-path actors are expected below the 760 px right spawn band. Blitz/direct
        // Bungee waves may legitimately roll inside/near it, so callers pass their own filter.
        var right = actors.Where(a => a.Position.X >= 760f).Select(a => $"h{a.Handle}@{F(a.Position.X)}").ToList();
        Check(label + "-NO-POST-SPAWN-FLASH", right.Count == 0, $"rightEdgeDraws=[{string.Join(",", right.Take(8))}]");
    }

    private async void RunAll()
    {
        try
        {
            GD.Print("V124 SELFTEST RunAll start");
            Engine.TimeScale = 0.0;
            MenuSettings.Widescreen16x9 = true;
            WidescreenLayout.ApplyDisplayMode(true);

            if (!await LoadBattle("2-1")) throw new Exception("2-1 not Battle");
            // Case 1: normal final-wave grave pass (SpawnZombiesFromGraves -> BeginFinalWaveGraveRise).
            SetF(_rt, "_riseFromGraveCounter", 1);
            _rt.Step();
            Check("grave21-spawned", _rt.FinalWaveGraveSpawnedTotal == 4 && _rt.FinalWaveRisingCount == 4,
                $"spawned={_rt.FinalWaveGraveSpawnedTotal} rising={_rt.FinalWaveRisingCount}");
            AllPositionsMatch("grave21", 4); CheckNoRightFlash("grave21");

            // Case 2: ordinary wave must keep presenting its rolled X (no override, no pinning).
            if (!await LoadBattle("2-1")) throw new Exception("2-1 normal wave not Battle");
            SetF(_rt, "_waveIndex", 0); SetF(_rt, "_waveCountdown", 1); SetF(_rt, "_waveCountdownStart", 1); SetF(_rt, "_hugeWaveCountdown", 0);
            _rt.Step();
            var waveActors = AllActors().Values.Where(a => a.State != null && a.State.IsZombie && !a.State.IsPreview).ToList();
            Check("ordinary-wave-spawned", waveActors.Count > 0, $"zombies={waveActors.Count}");
            Check("ordinary-wave-rolled-x-kept", waveActors.Count > 0 && waveActors.All(a => a.State.X >= 780f && a.State.X <= 859f),
                $"xs=[{string.Join(",", waveActors.Select(a => F(a.State.X)))}]");
            AllPositionsMatch("ordinary-wave", waveActors.Count);

            if (!await LoadBattle("2-5")) throw new Exception("2-5 not Battle");
            Check("level25-is-whack", _rt.WhackAZombieActive && _rt.GraveCount == 9, $"whack={_rt.WhackAZombieActive} graves={_rt.GraveCount}");
            SetF(_rt, "_whackStateCounter", 1);
            _rt.Step();
            Check("whack25-spawned", _rt.WhackSpawnedTotal >= 1 && _rt.WhackRisingCount >= 1, $"total={_rt.WhackSpawnedTotal} rising={_rt.WhackRisingCount}");
            AllPositionsMatch("whack25", 1); CheckNoRightFlash("whack25");

            if (!await LoadBattle("3-1")) throw new Exception("3-1 not Battle");
            SetF(_rt, "_boardIceTrapCounter", 0); SetF(_rt, "_riseFromGraveCounter", 1);
            _rt.Step();
            Check("pool31-spawned", _rt.PoolRiseSpawnedTotal == 2 && _rt.FinalWaveRisingCount == 2, $"spawned={_rt.PoolRiseSpawnedTotal} rising={_rt.FinalWaveRisingCount}");
            AllPositionsMatch("pool31", 2); CheckNoRightFlash("pool31");

            if (!await LoadBattle("5-1")) throw new Exception("5-1 not Battle");
            SetF(_rt, "_riseFromGraveCounter", 1);
            _rt.Step();
            Check("roof51-sky-spawned", _rt.SkyDropSpawnedCount >= 1 && _rt.SkyDropCarrierHandles.Count >= 1,
                $"dropped={_rt.SkyDropSpawnedCount} carriers={_rt.SkyDropCarrierHandles.Count}");
            AllPositionsMatch("roof51", 2); CheckNoRightFlash("roof51");

            if (!await LoadBattle("4-5")) throw new Exception("4-5 not Battle");
            var pot = _rt.ScaryPots.FirstOrDefault(p => p.IsAlive && !p.IsSeed && !p.IsSun && p.ZombieTypeIndex >= 0);
            if (pot is null) throw new Exception("4-5 no zombie pot");
            SetF(_rt, "_scaryPotterMalletState", 1); SetF(_rt, "_scaryPotterMalletAge", 100000);
            SetF(_rt, "_scaryPotterMalletGridX", pot.Column); SetF(_rt, "_scaryPotterMalletGridY", pot.Row);
            _rt.Step();
            AllPositionsMatch("scary45", 1); CheckNoRightFlash("scary45");

            if (!await LoadBattle("5-5")) throw new Exception("5-5 not Battle");
            Check("level55-is-blitz", _rt.BungeeBlitzActive, "bungeeBlitz=True");
            SetF(_rt, "_waveIndex", Math.Max(0, _rt.WaveCount - 1)); SetF(_rt, "_waveCountdown", 1);
            SetF(_rt, "_waveCountdownStart", 1); SetF(_rt, "_hugeWaveCountdown", 0);
            _rt.Step();
            Check("blitz55-drops-spawned", _rt.BungeeDropSpawnedCount >= 1, $"dropped={_rt.BungeeDropSpawnedCount}");
            AllPositionsMatch("blitz55", 2);

            // Case 8: pending summon promotion re-presents after component overrides (Boss SpawnBungees
            // picks final target/row/Altitude after SpawnSummonedZombie). Simulate that exact order:
            // create pending actor, change its state while still pending, then run Bridge.Tick's flush.
            if (!await LoadBattle("5-10")) throw new Exception("5-10 not Battle");
            var bossState = _bridge.TryGetActorState((int)_rt.BossHandle);
            Check("boss510-present", bossState != null, $"handle={_rt.BossHandle}");
            if (bossState != null)
            {
                var h = _bridge.SpawnSummonedZombie(bossState, "Z_21", 0, 680f, 0);
                var pending = GetF(_bridge, "_pendingSummons") as IList;
                Actor? summoned = null;
                if (pending != null)
                    foreach (var item in pending)
                        if (item is Actor a && a.Handle == h) summoned = a;
                var targetX = 600f; var targetY = bossState.Y; var targetAlt = targetY - 30f;
                if (summoned != null)
                {
                    summoned.State.X = targetX; summoned.State.Y = targetY; summoned.State.Row = 0; summoned.State.Altitude = targetAlt;
                }
                _rt.Step();
                var after = AllActors().TryGetValue(h, out var actorNow) ? actorNow : null;
                Check("boss-summon-pending-final-sync", summoned != null && after != null &&
                    Near(after.Position.X, after.State.X) && Near(after.Position.Y, after.State.Y),
                    summoned == null || after == null ? "summoned or after missing" :
                    $"draw=({F(after.Position.X)},{F(after.Position.Y)}) state=({F(after.State.X)},{F(after.State.Y)}) target=({F(targetX)},{F(targetY)}) alt={F(after.State.Altitude)}");
            }
        }
        catch (Exception e)
        {
            _fail++;
            GD.PrintErr("V124 FATAL " + e);
        }
        GD.Print($"V124 SPAWN SELFTEST done passes={_pass} failures={_fail}");
        try
        {
            if (_scene != null && GodotObject.IsInstanceValid(_scene)) _scene.QueueFree();
        }
        catch { }
        await Frame(1);
        GetTree().Quit(_fail == 0 ? 0 : 1);
    }
}
