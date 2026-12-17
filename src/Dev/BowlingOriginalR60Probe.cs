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
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r60-bowling independent probe: boots the REAL src/Scenes/LevelScene.tscn as shipped 1-5
/// (real embedded level/cards/reanim/audio, real ActorSceneBridge zombie actors and real
/// runtime.Step 100 Hz), launches WALL_NUT through the real conveyor card selection and
/// records the actual bowl/actor state. No production code from this probe is shared with
/// the pure BowlingRules helpers: the alignment/row oracle is re-derived here from original
/// Plant::UpdateBowling (local 0x462CE0; GOTY Plant.cpp:2362-2512) and TakeShieldDamage
/// (GOTY Zombie.cpp:7607-7631).
/// Scenarios: (1) same-row pair Z_01 x390/450 -> front dies at aligned tick, rear stays
/// 270/alive through the entire roll, no off-alignment Direction/Row transition, captures a
/// mid-transit window screenshot with rear alive; (2) real Z_06 newspaper -> one 400 shield
/// hit strips 150 paper, body270 survives and state reaches MADDENING then MAD; (3) real
/// Z_07 door straight NOTREADY nut -> shield1100->700, body270 alive (state!=0 bounced
/// full-1800 is covered by BowlingReboundR52Probe); (4) real Z_02 cone -> helmet370->0,
/// body270 alive, later fresh nut full-1800 kills.
/// Run: Godot...console.exe --headless --path . res://src/Dev/BowlingOriginalR60Probe.tscn -- --out=&lt;dir&gt;
/// Visual: same without --headless and with --shots=1.
/// </summary>
public partial class BowlingOriginalR60Probe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r60-bowling-probe";
    private bool _shots;
    private int _checks;
    private int _failures;
    private GameData _data = null!;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "BOWLING60 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); if (!ok) GD.PrintErr(line);
    }
    private void Log(string s) => GD.Print("BOWLING60 INFO " + s);

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=")) _out = a[6..];
            if (a == "--shots=1") _shots = true;
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _data = GameDataLoader.LoadEmbedded();
        _ = RunAsync();
    }

    private static T? Field<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static void SetField(object o, string n, object? v) => (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);
    private async Task Frames(int n = 1) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    private string Profile(string name, int level)
    {
        var unlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?> { ["Name"] = "BowlingR60Probe", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0 };
        var dir = Path.Combine(_out, "profiles"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json"); File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private sealed class RealRig
    {
        public LevelScene Level = null!; public LevelRuntime Runtime = null!; public ActorSceneBridge Bridge = null!;
        public IActorCombatBridge Combat => Bridge;
    }

    private async Task<RealRig> Boot15(string name)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name, 5));
        Engine.TimeScale = 0; GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene.tscn");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, "1-5");
        AddChild(level); await Frames(3);
        var rt = Field<LevelRuntime>(level, "_runtime") ?? throw new Exception("LevelRuntime missing");
        // r67: first-adventure 1-5 is the Dave shovel tutorial. SeekTo is the documented
        // probe fast-forward; it consumes the tutorial dialogue/tutorial through Dave helpers
        // and leaves the real runtime at the original post-tutorial battle start (9050).
        if (rt.Phase == LevelPhase.Intro) rt.SeekTo(rt.BattleStartTick);
        var confirmed = false; var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                var pool = rt.ChooserPoolSeedIds.ToList(); var picks = pool.Take(6).ToArray();
                Log($"chooser name={name} pool=[{string.Join(",", pool)}] picks=[{string.Join(",", picks)}]");
                rt.ConfirmChooser(picks); confirmed = true;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new Exception($"1-5 {name} did not reach Battle phase={rt.Phase}");
        if (rt.BattleStartTick != 9050 || rt.DaveShiftTicks != 2500 || rt.DaveTutorialState != 18)
            throw new Exception($"1-5 {name} did not complete the Dave tutorial timeline: battleStart={rt.BattleStartTick} shift={rt.DaveShiftTicks} tutorial={rt.DaveTutorialState}");
        if (!rt.WallnutBowlingActive || rt.BattleCards.All(c => c.CardId != "WALL_NUT")) throw new Exception("not real 1-5 wallnut bowling battle");
        SetField(rt, "_waveCountdown", 10_000_000); SetField(rt, "_zombieHealthToNextWave", -1); SetField(rt, "_hugeWaveCountdown", 0); SetField(rt, "_battleSun", 5000);
        Log($"real15 name={name} level={rt.Definition.Id} terrain={rt.Layout.Terrain} rows={rt.Plan.Rows} active={rt.WallnutBowlingActive} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}]");
        return new RealRig { Level = level, Runtime = rt, Bridge = (ActorSceneBridge)rt.Bridge };
    }

    private static float GridY(int row) => BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
    private static ActorSnapshot? Snap(RealRig rig, int handle) =>
        rig.Combat.SnapshotActors().Where(s => s.Handle == handle).Cast<ActorSnapshot?>().FirstOrDefault();
    private static bool Aligned(int row, float y) => MathF.Abs(GridY(row) - y) <= 2f;

    private int SpawnReal(RealRig rig, string id, float x, int row)
    {
        if (!rig.Runtime.SpawnZombieAtForTest(id, x, row)) throw new Exception("SpawnZombieAtForTest failed " + id);
        var matches = rig.Combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive && s.ActorId == id && s.Row == row && MathF.Abs(s.X - x) < 0.01f).OrderByDescending(s => s.Handle).ToList();
        if (matches.Count == 0) throw new Exception($"spawned {id} not visible in snapshot");
        var h = matches[0].Handle;
        if (matches.Count > 1) { var ids = rig.Combat.SnapshotActors().Where(s => s.IsZombie && s.ActorId == id).Select(s => s.Handle).OrderBy(hh => hh).ToList(); h = ids[^1]; }
        Log($"spawn {id} x={x:F1} row={row} handle={h} y={(Snap(rig, h)?.Y ?? float.NaN):F1} ai={(rig.Bridge.TryGetActorState(h)?.AiEnabled)}");
        return h;
    }

    private BowlingNutState LaunchReal(RealRig rig, int col, int row)
    {
        var rt = rig.Runtime; var slot = -1;
        for (var i = 0; i < rt.BattleCards.Count; i++) if (string.Equals(rt.BattleCards[i].CardId, "WALL_NUT", StringComparison.OrdinalIgnoreCase)) { slot = i; break; }
        if (slot < 0) throw new Exception("no WALL_NUT conveyor card");
        var selected = rt.SelectBattleCard(slot); var ok = selected && rt.TryPlantSelected(col, row);
        if (!ok || rt.BowlingNuts.Count == 0) throw new Exception($"real launch failed selected={selected} ok={ok} nuts={rt.BowlingNuts.Count}");
        var nut = rt.BowlingNuts[^1];
        Log($"launch col={col} row={row} slot={slot} x={nut.X:F1} y={nut.Y:F1} row={nut.Row} rate={nut.RateFps:F2} dir={nut.Direction}");
        return nut;
    }

    private async Task Capture(string file, string note)
    {
        if (!_shots) return;
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase)) { Log("SHOT_SKIPPED_HEADLESS " + file); return; }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im == null) { Check("capture " + file, false, "GetImage returned null"); return; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_out, file); var err = im.SavePng(path);
        Log($"SHOT {file} err={err} {im.GetWidth()}x{im.GetHeight()} note={note} path={path}");
    }

    private async Task RunAsync()
    {
        try
        {
            await ScenarioPairReal15();
            await ScenarioNewspaperReal15();
            await ScenarioDoorReal15();
            await ScenarioConeReal15();
            Log($"SUMMARY checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Log("EXCEPTION " + ex);
            GetTree().Quit(2);
        }
    }

    private async Task ScenarioPairReal15()
    {
        var rig = await Boot15("pair");
        try
        {
            var rt = rig.Runtime; var nutStart = rt.BowlingNuts.Count;
            var front = SpawnReal(rig, "Z_01", 390f, 2);
            var back = SpawnReal(rig, "Z_01", 450f, 2);
            await Frames(2);
            await Capture("01_real15_pair_before_launch_front390_back450.png", "real 1-5 before launch: two Z_01 row2 x390(front)/x450(rear)");
            var nut = LaunchReal(rig, 0, 2);
            if (rt.BowlingNuts.Count != nutStart + 1) throw new Exception("real launch did not add exactly one nut");
            var firstHit = -1; var firstY = 0f; var firstX = 0f; var firstPostRow = -1; var firstPostDir = 0;
            var backDamaged = -1; var backDied = -1; var backMin = 270; var stateChanges = 0; var offAligned = 0; var rowBad = 0; var transitions = new List<string>();
            var capturedMid = false; var midairTick = -1;
            for (var t = 1; t <= 500 && rt.BowlingNuts.Contains(nut); t++)
            {
                var pr = nut.Row; var pd = nut.Direction;
                rt.Step();
                var fs = Snap(rig, front); var bs = Snap(rig, back);
                if (firstHit < 0 && (fs is null || !fs.Value.IsAlive))
                {
                    firstHit = t; firstY = nut.Y; firstX = nut.X; firstPostRow = nut.Row; firstPostDir = nut.Direction;
                    transitions.Add($"t{t}:HIT front x={nut.X:F2} y={nut.Y:F2} row={pr}->{nut.Row} dir={pd}->{nut.Direction}");
                }
                if (bs is { } b)
                {
                    if (b.IsAlive) backMin = Math.Min(backMin, b.Health); else if (backDied < 0) backDied = t;
                    if (b.Health < 270 || !b.IsAlive) { if (backDamaged < 0) backDamaged = t; }
                }
                if (nut.Row != pr || nut.Direction != pd)
                {
                    stateChanges++;
                    var aligned = Aligned(pr, nut.Y);
                    if (!aligned) offAligned++;
                    if (nut.Row != pr + nut.Direction) rowBad++;
                    if (transitions.Count < 24) transitions.Add($"t{t}:state ({pr},{pd})->({nut.Row},{nut.Direction}) y={nut.Y:F1} rowY={GridY(pr):F0} aligned={aligned}");
                }
                var inTransit = nut.Direction != 0 && MathF.Abs(GridY(nut.Row) - nut.Y) > 2f;
                if (firstHit > 0 && inTransit && bs is { IsAlive: true } && MathF.Abs(nut.Y - GridY(2)) > 20f && !capturedMid)
                {
                    capturedMid = true; midairTick = t;
                    transitions.Add($"t{t}:MIDAIR x={nut.X:F2} y={nut.Y:F2} row={nut.Row} dir={nut.Direction} row2Y={GridY(2):F0} rearAlive=True rearHealth={bs.Value.Health}");
                    await Frames(2);
                    await Capture("02_real15_pair_midair_rear_still_alive.png", $"real 1-5 tick {t}: front Z_01 dead, nut between rows x={nut.X:F1} y={nut.Y:F1} row={nut.Row}; rear Z_01 alive at x={bs.Value.X:F1}");
                }
            }
            var end = Snap(rig, back); var endFront = Snap(rig, front);
            var preRowAtHit = firstPostRow - firstPostDir;
            Log($"PAIRRESULT firstHitTick={firstHit} firstX={firstX:F2} firstY={firstY:F2} firstDir={firstPostDir} firstPostRow={firstPostRow} preRowAligned={preRowAtHit == 2 && Aligned(2, firstY)} rearDamagedTick={backDamaged} rearDiedTick={backDied} rearMinHealth={backMin} rearEnd={(end is null ? "removed" : $"alive={end.Value.IsAlive} health={end.Value.Health}")} frontEnd={(endFront is null ? "removed" : $"alive={endFront.Value.IsAlive} health={endFront.Value.Health}")} stateChanges={stateChanges} offAligned={offAligned} rowBad={rowBad} midairTick={midairTick} captured={capturedMid}");
            Log("PAIRTRACE " + string.Join(" | ", transitions));
            Check("REAL 1-5 pair: front Z_01 x390 dies; hit occurs on aligned Row2 tick (|row2Y-nutY|<=2)",
                firstHit > 0 && preRowAtHit == 2 && Aligned(2, firstY) && (endFront is null || !endFront.Value.IsAlive), $"firstHit={firstHit} x={firstX:F2} y={firstY:F2} preRow={preRowAtHit} frontAlive={(endFront?.IsAlive.ToString() ?? "removed")}");
            Check("REAL 1-5 pair: hit sets Direction +/-1 and Row=2+Direction on the same tick",
                firstHit > 0 && Math.Abs(firstPostDir) == 1 && firstPostRow == 2 + firstPostDir, $"dir={firstPostDir} postRow={firstPostRow}");
            Check("REAL 1-5 pair: rear Z_01 x450 is never damaged or killed during the whole roll (old midair double kill gone)",
                firstHit > 0 && backDamaged < 0 && backDied < 0 && end is { IsAlive: true, Health: 270 }, $"damagedTick={backDamaged} diedTick={backDied} minHealth={backMin} end={(end is null ? "removed" : $"alive={end.Value.IsAlive} health={end.Value.Health}")}");
            Check("REAL 1-5 pair: every Direction/Row transition happened on an aligned tick using pre-tick Row (no air bounce)",
                stateChanges > 0 && offAligned == 0 && rowBad == 0, $"changes={stateChanges} offAligned={offAligned} rowBad={rowBad}");
            Check("REAL 1-5 pair: rear alive on a mid-transit tick with |nutY-row2Y|>20 and Row=3/1 (no inTransit hit)",
                capturedMid && Math.Abs(firstPostDir) == 1, $"midairTick={midairTick} firstDir={firstPostDir} rearMinHealth={backMin}");
            Check("REAL 1-5: nut eventually exits at X>800", !rt.BowlingNuts.Contains(nut), $"endX={nut.X:F1}");
        }
        finally { rig.Level.QueueFree(); await Frames(3); }
    }

    private async Task ScenarioNewspaperReal15()
    {
        var rig = await Boot15("newspaper");
        try
        {
            var rt = rig.Runtime;
            var paper = SpawnReal(rig, "Z_06", 390f, 2);
            var before = Snap(rig, paper)!.Value;
            Log($"newspaper before shield={before.ShieldHealth} shieldType={before.ShieldType} body={before.Health} helmet={before.HelmetHealth} ai={rig.Bridge.TryGetActorState(paper)?.AiEnabled}");
            await Frames(2);
            var nut = LaunchReal(rig, 0, 2);
            var shieldDropTick = -1; var bodyDropTick = -1; var state1Tick = -1; var state2Tick = -1; var shieldAtHit = -1; var bodyAtHit = -1; var stateAtHit = -1; var stateReadingTicks = 0;
            var captured = false; var minBody = 270; var minShield = 150;
            for (var t = 1; t <= 520 && rt.BowlingNuts.Contains(nut); t++)
            {
                rt.Step();
                var s = Snap(rig, paper); var actor = rig.Bridge.TryGetActorState(paper);
                if (s is { } sp)
                {
                    minBody = Math.Min(minBody, sp.Health); minShield = Math.Min(minShield, sp.ShieldHealth);
                    if (shieldDropTick < 0 && sp.ShieldHealth == 0)
                    { shieldDropTick = t; shieldAtHit = sp.ShieldHealth; bodyAtHit = sp.Health; stateAtHit = actor?.State ?? -1; }
                    if (shieldDropTick >= 0 && sp.Health < 270 && bodyDropTick < 0) bodyDropTick = t;
                }
                if (actor is not null && shieldDropTick >= 0)
                {
                    if (actor.State == NewspaperComponent.StateReading) stateReadingTicks++;
                    if (actor.State == NewspaperComponent.StateMaddending && state1Tick < 0) state1Tick = t;
                    if (actor.State == NewspaperComponent.StateMad && state2Tick < 0) { state2Tick = t; }
                    if (actor.State == NewspaperComponent.StateMad && !captured)
                    {
                        captured = true;
                        await Frames(2);
                        await Capture("03_real15_newspaper_shield_broken_angry_body270.png", $"real 1-5 tick {t}: Z_06 paper shield 0, body270 alive, state MAD; nut x={nut.X:F1}");
                    }
                }
            }
            // Continue past nut exit if the gasp has not completed yet (actors still tick with real runtime).
            for (var t = 0; t < 400 && (state1Tick < 0 || state2Tick < 0) && Snap(rig, paper) is { IsAlive: true }; t++)
            {
                rt.Step();
                var actor = rig.Bridge.TryGetActorState(paper);
                if (actor is null) break;
                if (actor.State == NewspaperComponent.StateMaddending && state1Tick < 0) state1Tick = 100000 + t + 1;
                if (actor.State == NewspaperComponent.StateMad && state2Tick < 0)
                {
                    state2Tick = 100000 + t + 1;
                    if (!captured) { captured = true; await Frames(2); await Capture("03_real15_newspaper_shield_broken_angry_body270.png", $"real 1-5 tick after exit {t + 1}: Z_06 paper shield 0, body270 alive, state MAD"); }
                }
            }
            var end = Snap(rig, paper); var endActor = rig.Bridge.TryGetActorState(paper);
            Log($"NEWSPAPERRESULT shieldDropTick={shieldDropTick} shieldAtHit={shieldAtHit} bodyAtHit={bodyAtHit} stateAtHit={stateAtHit} readingTicksAfterHit={stateReadingTicks} maddendingTick={state1Tick} madTick={state2Tick} bodyDropTick={bodyDropTick} minShield={minShield} minBody={minBody} end={(end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} shieldType={end.Value.ShieldType} helmet={end.Value.HelmetHealth}")} endState={endActor?.State} endPhase={endActor?.Phase}");
            Check("REAL 1-5 Z_06: single bowling hit takes only shield 150->0 (TakeShieldDamage(400), 250 overflow discarded), body stays 270",
                shieldDropTick > 0 && shieldAtHit == 0 && bodyAtHit == 270 && bodyDropTick < 0 && minBody == 270 && minShield == 0, $"tick={shieldDropTick} bodyDropTick={bodyDropTick} minBody={minBody} minShield={minShield}");
            Check("REAL 1-5 Z_06: stays alive with body 270 / shield 0 / shieldType 0 after the roll",
                end is { IsAlive: true, Health: 270, ShieldHealth: 0, ShieldType: 0 }, end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} type={end.Value.ShieldType}");
            Check("REAL 1-5 Z_06: paperless newspaper enters MADDENING (state1) then MAD (state2), never Dying",
                endActor is not null && state1Tick > 0 && (state2Tick > 0 || endActor.State == NewspaperComponent.StateMad) && endActor.State != 0 && end is { IsAlive: true }, $"state1Tick={state1Tick} state2Tick={state2Tick} endState={endActor?.State} phase={endActor?.Phase}");
            Check("REAL 1-5 Z_06: newspaper MAD screenshot captured when --shots=1", !_shots || captured, $"captured={captured} shots={_shots}");
        }
        finally { rig.Level.QueueFree(); await Frames(3); }
    }

    private async Task ScenarioDoorReal15()
    {
        var rig = await Boot15("door");
        try
        {
            var rt = rig.Runtime;
            var door = SpawnReal(rig, "Z_07", 390f, 2);
            var before = Snap(rig, door)!.Value;
            Log($"door before shield={before.ShieldHealth} shieldType={before.ShieldType} body={before.Health} helmet={before.HelmetHealth}");
            var nut = LaunchReal(rig, 0, 2);
            var hitTick = -1; var shieldAfter = -1; var bodyAfter = -1; var preDirAtHit = 0; var hitAligned = false; var minShield = 1100; var minBody = 270; var captured = false;
            for (var t = 1; t <= 500 && rt.BowlingNuts.Contains(nut); t++)
            {
                var pd = nut.Direction;
                rt.Step();
                var s = Snap(rig, door); if (s is null) break;
                minShield = Math.Min(minShield, s.Value.ShieldHealth); minBody = Math.Min(minBody, s.Value.Health);
                if (hitTick < 0 && s.Value.ShieldHealth < 1100)
                {
                    hitTick = t; shieldAfter = s.Value.ShieldHealth; bodyAfter = s.Value.Health; preDirAtHit = pd; hitAligned = Aligned(2, nut.Y);
                }
                if (hitTick > 0 && !captured && MathF.Abs(nut.Y - GridY(2)) > 30f)
                {
                    captured = true; await Frames(2);
                    await Capture("04_real15_screendoor_straight_hit_shield_only.png", $"real 1-5 tick {t}: straight WALL_NUT hit Z_07 in NOTREADY -> shield1100->{s.Value.ShieldHealth}, body{s.Value.Health} alive; nut leaving row2 y={nut.Y:F1}");
                }
            }
            var end = Snap(rig, door);
            Log($"DOORRESULT hitTick={hitTick} preDir={preDirAtHit} aligned={hitAligned} shieldAfter={shieldAfter} bodyAfter={bodyAfter} minShield={minShield} minBody={minBody} end={(end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} shieldType={end.Value.ShieldType} helmet={end.Value.HelmetHealth} helmetType={end.Value.HelmetType}")}");
            Check("REAL 1-5 Z_07 with straight NOTREADY nut: original DOOR branch requires state!=NOTREADY, so first hit is TakeShieldDamage(400): shield 1100->700 body270",
                hitTick > 0 && preDirAtHit == 0 && hitAligned && shieldAfter == 700 && bodyAfter == 270 && minShield == 700 && minBody == 270, $"tick={hitTick} preDir={preDirAtHit} aligned={hitAligned} shieldAfter={shieldAfter} bodyAfter={bodyAfter} minShield={minShield} minBody={minBody}");
            Check("REAL 1-5 Z_07: stays alive body270/shield700/shieldType1 after the straight nut rolls away",
                end is { IsAlive: true, Health: 270, ShieldHealth: 700, ShieldType: 1 }, end is null ? "removed" : $"alive={end.Value.IsAlive} body={end.Value.Health} shield={end.Value.ShieldHealth} type={end.Value.ShieldType}");
            Check("REAL 1-5 Z_07: shield-only screenshot captured when --shots=1", !_shots || captured, $"captured={captured} shots={_shots}");
        }
        finally { rig.Level.QueueFree(); await Frames(3); }
    }

    private async Task ScenarioConeReal15()
    {
        var rig = await Boot15("cone");
        try
        {
            var rt = rig.Runtime;
            var cone = SpawnReal(rig, "Z_02", 390f, 2);
            var nut = LaunchReal(rig, 0, 2);
            var hitTick = -1; var helmetAfter = -1; var bodyAfter = -1; var preDirAtHit = 0; var minBody = 270; var minHelmet = 370; var hitAligned = false;
            for (var t = 1; t <= 500 && rt.BowlingNuts.Contains(nut); t++)
            {
                var pd = nut.Direction;
                rt.Step();
                var s = Snap(rig, cone); if (s is null) break;
                minBody = Math.Min(minBody, s.Value.Health); minHelmet = Math.Min(minHelmet, s.Value.HelmetHealth);
                if (hitTick < 0 && s.Value.HelmetHealth < 370)
                { hitTick = t; helmetAfter = s.Value.HelmetHealth; bodyAfter = s.Value.Health; preDirAtHit = pd; hitAligned = Aligned(2, nut.Y); }
            }
            var afterFirst = Snap(rig, cone);
            Check("REAL 1-5 Z_02: straight nut takes TakeHelmDamage(900) -> helmet 370->0, body 270 alive after roll",
                hitTick > 0 && preDirAtHit == 0 && hitAligned && helmetAfter == 0 && bodyAfter == 270 && minHelmet == 0 && minBody == 270 &&
                afterFirst is { IsAlive: true, Health: 270, HelmetHealth: 0, HelmetType: 0 },
                $"tick={hitTick} preDir={preDirAtHit} aligned={hitAligned} helmetAfter={helmetAfter} bodyAfter={bodyAfter} minHelmet={minHelmet} minBody={minBody} end={(afterFirst is null ? "removed" : $"alive={afterFirst.Value.IsAlive} helm={afterFirst.Value.HelmetHealth} body={afterFirst.Value.Health}")}");
            Log($"CONERESULT firstHitTick={hitTick} preDir={preDirAtHit} helmetAfter={helmetAfter} bodyAfter={bodyAfter} end={(afterFirst is null ? "removed" : $"alive={afterFirst.Value.IsAlive} helm={afterFirst.Value.HelmetHealth} body={afterFirst.Value.Health} helmetType={afterFirst.Value.HelmetType}")}");
            // Real 1-5 conveyor initially holds only one WALL_NUT; wait for the next belt card (conveyor timer).
            var waitedForCard = 0;
            while (afterFirst is { IsAlive: true } && rt.BattleCards.All(c => c.CardId != "WALL_NUT") && waitedForCard++ < 800) rt.Step();
            Log($"cone after first roll waitedForNextWallnutTicks={waitedForCard} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}] alive={(afterFirst?.IsAlive)} health={(afterFirst?.Health)}");
            if (afterFirst is { IsAlive: true } && rt.BattleCards.Any(c => c.CardId == "WALL_NUT"))
            {
                var nut2 = LaunchReal(rig, 0, 2);
                var deathTick = -1;
                for (var t = 1; t <= 500 && rt.BowlingNuts.Contains(nut2); t++)
                {
                    rt.Step(); var s = Snap(rig, cone);
                    if (s is null || !s.Value.IsAlive) { deathTick = t; break; }
                }
                Check("REAL 1-5 Z_02: second fresh WALL_NUT after helmet is gone takes full 1800 body branch and kills it", deathTick > 0, $"deathTickAfterSecondLaunch={deathTick}");
                Log($"CONERESULT secondNutDeathTick={deathTick} nuts={rt.BowlingNuts.Count} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}]");
            }
            else Check("REAL 1-5 Z_02: second WALL_NUT available for body kill", false, "no card or cone not alive");
        }
        finally { rig.Level.QueueFree(); await Frames(3); }
    }
}
