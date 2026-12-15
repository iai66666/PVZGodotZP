using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r44 / critic R43A-01 + R43A-02(1): real-wave spawn verification.
/// Drives the actual LevelRuntime (real ActorSceneBridge + ActorSimulation + shared Mt19937)
/// for 1-1..1-10 to Won, killing each newly spawned zombie so the battle is deterministic
/// and fast, and records every wave-spawned Z_05:
///   - its SpawnRequest.WorldX (the actual rolled position stored by the bridge) must be 870..879
///   - the live ActorInstance.Variant must be false (forceNoVariant) even on seeds where Rand(5)==0
///   - its initial speed must be in the kept PRE_VAULT range .66...68 and anim_run / InPreVaultPhase
/// It also checks ordinary wave zombies stay in 780..819 (non-flag) and 820..859 (flag wave).
/// Run: Godot_console.exe --headless --path . res://src/Dev/SpawnRngR44Probe.tscn
/// </summary>
public partial class SpawnRngR44Probe : Node2D
{
    private static readonly uint[] Seeds = { 20261213u, 20261216u };
    private int _checks;
    private int _failures;

    private sealed class Rig
    {
        public required LevelRuntime Runtime;
        public required ActorSceneBridge Bridge;
        public required LevelAudioBridge Audio;
        public required Node2D Layer;
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "SPAWNRNG44 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static void Note(string text) => GD.Print("SPAWNRNG44 INFO " + text);

    private Rig CreateRig(LevelAssets assets, GameData data, LevelDefinition definition, LevelPlan plan, uint seed)
    {
        var layer = new Node2D { Name = "SpawnRngR44_" + definition.Id.Replace("-", "_") + "_" + seed };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: seed, playerName: "SpawnRngR44", deferStartupAudio: true);
        return new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer };
    }

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var levels = data.Levels.Where(level => level.Area == 1 && level.Sub >= 1 && level.Sub <= 10)
                .OrderBy(level => level.Sub).ToList();
            Check("1-1..1-10 embedded levels found", levels.Count == 10,
                "count=" + levels.Count + " ids=[" + string.Join(",", levels.Select(l => l.Id)) + "]");
            foreach (var seed in Seeds)
                RunSeed(assets, data, levels, seed);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("SPAWNRNG44 EXCEPTION " + ex);
        }
        GD.Print($"SPAWNRNG44 DONE checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunSeed(LevelAssets assets, GameData data, List<LevelDef> levels, uint seed)
    {
        var totalZ05 = 0;
        var totalOrdinary = 0;
        var totalFlag = 0;
        var perLevel = new List<string>();
        var allOk = true;
        foreach (var level in levels)
        {
            var plan = LevelInterpreter.Interpret(level, data);
            Rig? rig = null;
            try
            {
                rig = CreateRig(assets, data, level.Definition, plan, seed);
                var runtime = rig.Runtime;
                var bridge = rig.Bridge;
                runtime.AutoDemo = true;
                var approach = 0;
                while (runtime.Phase != LevelPhase.Battle && approach++ < 1_000_000)
                {
                    if (runtime.Phase == LevelPhase.Chooser)
                    {
                        var pick = Math.Max(1, runtime.ChooserRequiredCount);
                        runtime.ConfirmChooser(runtime.ChooserPoolSeedIds.Take(pick).ToArray());
                        continue;
                    }
                    runtime.Step();
                }
                if (runtime.Phase != LevelPhase.Battle)
                {
                    Check($"seed {seed} {level.Id}: reaches Battle", false,
                        $"phase={runtime.Phase} approach={approach}");
                    allOk = false;
                    rig.Layer.QueueFree();
                    continue;
                }

                var z05 = 0; var levelOk = true; var z05Bad = 0; var ordinaryBad = 0;
                var minX = float.MaxValue; var maxX = float.MinValue;
                var ticks = 0;
                while (runtime.Phase == LevelPhase.Battle && ticks < 400000)
                {
                    var reqStart = bridge.SpawnRequests.Count;
                    var evStart = runtime.ActorEvents.Count;
                    runtime.Step();
                    ticks++;
                    // Collect wave-spawned Z_05 from this Step: exact rolled X from the recorded
                    // SpawnRequest + the live ActorInstance state via the Spawned event handle.
                    var newRequests = new List<ActorSpawnRequest>();
                    for (var i = reqStart; i < bridge.SpawnRequests.Count; i++)
                        if (!bridge.SpawnRequests[i].IsPreview && bridge.SpawnRequests[i].ActorId.StartsWith("Z_", StringComparison.Ordinal))
                            newRequests.Add(bridge.SpawnRequests[i]);
                    var newZ05Events = new List<ActorSceneEvent>();
                    for (var i = evStart; i < runtime.ActorEvents.Count; i++)
                    {
                        var ev = runtime.ActorEvents[i];
                        if (ev.Kind == nameof(ActorEventType.Spawned) && ev.Text == "Z_05")
                            newZ05Events.Add(ev);
                    }
                    var newZ05Requests = newRequests.Where(r => r.ActorId == "Z_05").ToList();
                    if (newZ05Requests.Count != newZ05Events.Count)
                    {
                        levelOk = false; z05Bad++;
                        Note($"seed {seed} {level.Id}: Z05 request/event count mismatch req={newZ05Requests.Count} ev={newZ05Events.Count}");
                    }
                    for (var i = 0; i < newZ05Requests.Count && i < newZ05Events.Count; i++)
                    {
                        var req = newZ05Requests[i];
                        var state = bridge.TryGetActorState(newZ05Events[i].ActorId);
                        z05++; totalZ05++;
                        minX = MathF.Min(minX, req.WorldX); maxX = MathF.Max(maxX, req.WorldX);
                        var ok = state is not null && req.WorldX >= 870f && req.WorldX <= 879f &&
                                 !state.Variant && state.InPreVaultPhase && state.WalkAnimation == "anim_run" &&
                                 state.Speed >= 0.66f && state.Speed <= 0.68f;
                        if (!ok)
                        {
                            levelOk = false; z05Bad++;
                            Note($"seed {seed} {level.Id}: BAD Z05 x={req.WorldX:F3} variant={state?.Variant} " +
                                 $"preVault={state?.InPreVaultPhase} anim={state?.WalkAnimation} speed={state?.Speed:F5}");
                        }
                        else
                        {
                            GD.Print($"SPAWNRNG44 Z05 seed={seed} level={level.Id} handle={newZ05Events[i].ActorId} " +
                                     $"x={req.WorldX:F1} variant=False speed={state!.Speed:F6} anim={state.WalkAnimation} preVault={state.InPreVaultPhase} row={req.Row}");
                        }
                    }
                    // Also sanity-check ordinary wave zombies' rolled X bands for this seed/level.
                    foreach (var req in newRequests.Where(r => r.ActorId != "Z_05"))
                    {
                        if (req.RollInitializeSpawnX && !req.IsFlagWave)
                        {
                            totalOrdinary++;
                            if (req.WorldX < 780f || req.WorldX > 819f) { ordinaryBad++; levelOk = false; }
                        }
                        else if (req.RollInitializeSpawnX && req.IsFlagWave)
                        {
                            totalFlag++;
                            if (req.WorldX < 820f || req.WorldX > 859f) { ordinaryBad++; levelOk = false; }
                        }
                    }
                    // Kill every live zombie so the battle needs no plants/defense and is deterministic.
                    if (runtime.Phase == LevelPhase.Battle)
                    {
                        foreach (var snap in bridge.SnapshotActors())
                        {
                            if (snap.IsZombie && snap.IsAlive)
                                bridge.ApplyDamageToActor(snap.Handle, 1_000_000, DamageKind.Normal);
                        }
                        if (runtime.LevelAwardActive) runtime.CollectLevelAward();
                    }
                }
                var won = runtime.Phase == LevelPhase.Won && runtime.WaveIndex == runtime.WaveCount;
                if (!won || !levelOk) allOk = false;
                perLevel.Add($"{level.Id}:z05={z05}" + (z05 > 0 ? $"/x[{minX:F0}..{maxX:F0}]" : ""));
                Check($"seed {seed} {level.Id}: real battle Won; Z05 spawned={z05} all x∈[870,879] & variant=false & PRE_VAULT speed",
                    won && levelOk,
                    $"phase={runtime.Phase} wave={runtime.WaveIndex}/{runtime.WaveCount} ticks={ticks} z05={z05} bad={z05Bad} ordinaryBad={ordinaryBad}" +
                    (z05 > 0 ? $" xRange=[{minX:F1},{maxX:F1}]" : ""));
                rig.Layer.QueueFree();
            }
            catch (Exception ex)
            {
                allOk = false;
                _failures++;
                Check($"seed {seed} {level.Id}: real wave drive", false, ex.GetType().Name + ": " + ex.Message);
                if (rig != null) rig.Layer.QueueFree();
            }
        }
        Check($"seed {seed} 1-1..1-10: every real wave-spawned Z05 (total={totalZ05}) is x∈[870,879] with no variant",
            allOk && totalZ05 > 0,
            $"totalZ05={totalZ05} ordinaryChecked={totalOrdinary} flagChecked={totalFlag} perLevel=[{string.Join(" ", perLevel)}]");
    }
}
