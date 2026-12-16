using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

/// <summary>
/// r45 / critic-r44-a2 interim + r46 / critic-r45-a R45A-03:
/// REAL LevelRuntime preview RNG parity for 1-1..1-10 over 7 seeds (607 previews).
/// Constructs the actual LevelRuntime (ActorSceneBridge + shared Mt19937) and checks:
///   - StreetSlots and every preview ActorInstance match an explicit original-order oracle;
///   - per preview: 0x4394a0 cell pick -> variant Rand(5) -> x Rand(40) -> groan Rand(101)
///     -> speed1 -> idle Rand(4) (always, even Z_05 empty idle.variantAnimation) -> rate float
///     -> start float -> [Z_05 branch Rand(10)] -> jitterY Rand(15) -> jitterX Rand(15);
///   - every preview Actor node's ZIndex and presentation position use the FINAL jittered Y:
///     State.Y, Actor.Position, returned handle, recorded SpawnRequest and ZIndex
///     (5 + finalY/20 bucket, never the pre-jitter baseY bucket r45 passed to the bridge);
///   - Z_05 previews are anim_idle, primary rate range 12..18, variant cleared, position pinned;
///   - the next raw shared-RNG token after construction equals the oracle (no preview stream
///     drift left for the intro / battle).
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path . res://src/Dev/PreviewRngR45Probe.tscn
/// </summary>
public partial class PreviewRngR45Probe : Node2D
{
    // Same seven seeds as critic-r45-a R45A-03's 607-preview rngprobe.
    private static readonly uint[] Seeds = { 1u, 42u, 12345u, 20261213u, 20261216u, 0xDEADBEEFu, 0x7FFFFFFFu };
    private int _checks;
    private int _failures;
    private int _allPreviews;
    private int _zIndexChecked;
    private int _zIndexMismatches;
    private int _staleZIndexDiffs;
    private int _staleZIndexLogged;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "PREVIEWRNG45 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static float RollSpeed(Mt19937 rng, float min, float max) =>
        max > min ? min + (float)rng.NextFloatRange(max - min) : min;

    private static (float Min, float Max) PreviewSpeedRange(ActorDefinition definition)
    {
        if (definition.Vault is { EnterPreVaultOnSpawn: true } vault)
            return (vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        var walker = definition.FindComponent("walker")!;
        return (walker.GetFloat("speedMin", 0.23f), walker.GetFloat("speedMax", 0.37f));
    }

    private sealed record PreviewOracle(
        int Column, int Row, float X, float Y, bool Variant, int GroanCounter, float Speed,
        string IdleAnimation, float IdleRateFps, float IdleStartNormalized,
        int IdleVariantRoll, int BranchRoll);

    /// <summary>Original draw order replayed by hand from the local 1.0.0.1051 disassembly.</summary>
    private static PreviewOracle StepOriginalOracle(Mt19937 rng, List<(int X, int Y)> available,
        ActorDefinition definition, LevelStreetZombiesDefinition street)
    {
        var pick = rng.NextBelow(available.Count);
        var (column, row) = available[pick];
        available.RemoveAt(pick);

        var variant = definition.Kind == ActorKind.Zombie &&
                      definition.Appearance is { VariantChance: > 0f } && rng.NextBelow(5) == 0;
        _ = rng.NextBelow(40); // generic Initialize x; off-board preview discards it
        var groan = 400 + rng.NextBelow(101);
        var (speedMin, speedMax) = PreviewSpeedRange(definition);
        var speed = RollSpeed(rng, speedMin, speedMax);

        // LoadReanim 0x5244db..0x5244f5: Rand(4) is unconditional before anim_idle2 lookup.
        var idle = definition.Idle!;
        var idleRoll = rng.NextBelow(4);
        var useVariant = !string.IsNullOrWhiteSpace(idle.VariantAnimation) && idleRoll > 0;
        var rateMin = useVariant ? idle.VariantRateMin : idle.AnimationRateMin;
        var rateMax = useVariant ? idle.VariantRateMax : idle.AnimationRateMax;
        var rate = rateMin + (float)rng.NextFloatRange(Math.Max(0f, rateMax - rateMin));
        var start = (float)rng.NextFloatRange(idle.StartTimeMax);

        var branchRoll = -1;
        if (ZombieSpawnRules.HasInitializeBranch(definition, definition.Vault))
        {
            branchRoll = rng.NextBelow(10);
            if (definition.ForceNoVariant) variant = false;
        }

        // 0x439140: after AddZombieInRow/Zombie::Initialize -> Y jitter then X jitter.
        var jitterY = rng.NextBelow(street.JitterY);
        var jitterX = rng.NextBelow(street.JitterX);
        var x = street.OriginX + column * street.StepX + jitterX;
        var y = street.OriginY + row * street.StepY + (column % 2 == 1 ? street.OddColumnYOffset : 0) + jitterY;
        return new PreviewOracle(column, row, x, y, variant, groan, speed,
            useVariant ? idle.VariantAnimation : idle.Animation, rate, start, idleRoll, branchRoll);
    }

    private static Actor? FindActor(Node2D layer, long handleId)
    {
        foreach (var child in layer.GetChildren())
        {
            if (child is Actor actor && actor.State.Handle == handleId)
                return actor;
        }
        return null;
    }

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            var levels = Enumerable.Range(1, 10).Select(index => data.GetLevel(index)).ToList();
            Check("1-1..1-10 embedded levels", levels.Count == 10 && levels[0].Id == "1-1" && levels[9].Id == "1-10",
                string.Join(",", levels.Select(l => l.Id)));
            foreach (var seed in Seeds)
                RunSeed(assets, data, catalog, levels, seed);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("PREVIEWRNG45 EXCEPTION " + ex);
        }
        Check("607 real previews: Actor.ZIndex equals the final State.Y bucket on all 607 previews",
            _allPreviews == 607 && _zIndexChecked == 607 && _zIndexMismatches == 0,
            $"previews={_allPreviews} zIndexChecked={_zIndexChecked} zIndexMismatches={_zIndexMismatches}");
        Check("R45A-03 sensitivity: the pre-jitter baseY ZIndex bucket differs on the critic's 113 previews",
            _staleZIndexDiffs == 113,
            $"baseY-vs-finalY ZIndex bucket differences={_staleZIndexDiffs}");
        GD.Print($"PREVIEWRNG45 DONE checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunSeed(LevelAssets assets, GameData data, ActorCatalog catalog, List<LevelDef> levels, uint seed)
    {
        var totalPreview = 0;
        var totalZ05 = 0;
        var perLevel = new List<string>();
        foreach (var levelDef in levels)
        {
            Node2D? layer = null;
            try
            {
                var level = levelDef.Definition;
                var plan = LevelInterpreter.Interpret(level, data);
                var street = level.Intro!.StreetZombies!;
                var preview = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, seed);

                // Build the oracle first: runtime's very first shared-RNG consumer is the
                // pregenerated wave schedule (r41/B17), then the cutscene preview loop.
                var oracleRng = new Mt19937(seed);
                _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, oracleRng);
                var oracle = new List<PreviewOracle>();
                var available = LevelSceneMath.CreateStreetZombieCells(street.GridColumns, street.GridRows);
                foreach (var actorId in preview.ActorIds)
                    oracle.Add(StepOriginalOracle(oracleRng, available, catalog.Get(actorId), street));
                var expectedNextRaw = oracleRng.Clone().NextUInt32();
                var expectedHash = oracleRng.StateHash();

                layer = new Node2D { Name = "PreviewRngR45_" + level.Id.Replace("-", "_") + "_" + seed };
                AddChild(layer);
                var bridge = new ActorSceneBridge(assets);
                var audio = new LevelAudioBridge(this);
                var runtime = new LevelRuntime(data, level, plan, assets, audio, bridge, layer,
                    seed: seed, playerName: "PreviewRngR45", deferStartupAudio: true);

                var levelOk = true;
                var detail = string.Empty;
                if (!bridge.RendersVisuals)
                {
                    levelOk = false; detail = "bridge.RendersVisuals=false (real actors not simulated)";
                }
                var countMatch = runtime.StreetPreview is not null && runtime.StreetSlots.Count == preview.Count &&
                                 preview.ActorIds.Count == preview.Count && runtime.PreviewHandles.Count == preview.Count &&
                                 bridge.SpawnRequests.Count(r => r.IsPreview) == preview.Count;
                if (!countMatch)
                {
                    levelOk = false;
                    detail += $"count mismatch slots={runtime.StreetSlots.Count} handles={runtime.PreviewHandles.Count} req={bridge.SpawnRequests.Count(r => r.IsPreview)} oracle={preview.Count}; ";
                }
                var z05 = 0;
                var previewRequests = bridge.SpawnRequests.Where(r => r.IsPreview).ToList();
                for (var i = 0; i < Math.Min(preview.ActorIds.Count, Math.Min(oracle.Count, previewRequests.Count)); i++)
                {
                    var actorId = preview.ActorIds[i];
                    var exp = oracle[i];
                    var slot = i < runtime.StreetSlots.Count ? runtime.StreetSlots[i] : default;
                    var request = previewRequests[i];
                    var handle = i < runtime.PreviewHandles.Count ? runtime.PreviewHandles[i] : default;
                    var state = handle.Id != 0 ? bridge.TryGetActorState(handle.Id) : null;
                    var actorNode = handle.Id != 0 ? FindActor(layer, handle.Id) : null;
                    var expectedZIndex = state is not null
                        ? 5 + (int)Math.Clamp(state.Y / 20f, 0f, 40f)
                        : int.MinValue;
                    var preJitterY = street.OriginY + exp.Row * street.StepY +
                                     (exp.Column % 2 == 1 ? street.OddColumnYOffset : 0);
                    var staleBaseZIndex = 5 + (int)Math.Clamp(preJitterY / 20f, 0f, 40f);
                    var zOk = state is not null && actorNode is not null &&
                              actorNode.ZIndex == expectedZIndex &&
                              actorNode.Position == new Vector2(state.X, state.Y) &&
                              actorNode.WorldX == state.X && actorNode.WorldY == state.Y;
                    _allPreviews++;
                    _zIndexChecked++;
                    if (!zOk) _zIndexMismatches++;
                    if (expectedZIndex != staleBaseZIndex)
                    {
                        _staleZIndexDiffs++;
                        if (_staleZIndexLogged < 6)
                        {
                            _staleZIndexLogged++;
                            GD.Print($"PREVIEWRNG45 ZINDEX seed={seed} level={level.Id} i={i} id={actorId} " +
                                     $"baseY={preJitterY} finalY={state?.Y} staleZ={staleBaseZIndex} actualZ={actorNode?.ZIndex} expectedZ={expectedZIndex}");
                        }
                    }
                    var ok = slot.Column == exp.Column && slot.Row == exp.Row && slot.X == exp.X && slot.Y == exp.Y &&
                             request.WorldX == exp.X && request.WorldY == exp.Y && request.ActorId == actorId &&
                             handle.WorldX == exp.X && handle.WorldY == exp.Y && state is not null &&
                             state.X == exp.X && state.Y == exp.Y && state.Variant == exp.Variant &&
                             state.GroanCounter == exp.GroanCounter && state.Speed == exp.Speed &&
                             state.IdleAnimation == exp.IdleAnimation && state.IdleRateFps == exp.IdleRateFps &&
                             state.IdleStartNormalized == exp.IdleStartNormalized &&
                             state.InPreVaultPhase == false && state.Vaulted == false && state.IdleChosen &&
                             state.SpawnXIsPinned && zOk;
                    if (actorId == "Z_05")
                    {
                        z05++;
                        ok = ok && state is not null && !state.Variant && state.IdleAnimation == "anim_idle" &&
                             state.IdleRateFps >= 12f && state.IdleRateFps <= 18f && exp.BranchRoll >= 0;
                    }
                    if (!ok)
                    {
                        levelOk = false;
                        detail += $"mismatch i={i} id={actorId} slot=({slot.Column},{slot.Row})@{slot.X},{slot.Y} oracle=({exp.Column},{exp.Row})@{exp.X},{exp.Y} " +
                                  $"req=({request.WorldX},{request.WorldY}) state=({state?.X},{state?.Y}) variant={state?.Variant}/{exp.Variant} groan={state?.GroanCounter}/{exp.GroanCounter} " +
                                  $"speed={state?.Speed}/{exp.Speed} idle={state?.IdleAnimation}/{exp.IdleAnimation} rate={state?.IdleRateFps}/{exp.IdleRateFps} start={state?.IdleStartNormalized}/{exp.IdleStartNormalized} " +
                                  $"z={actorNode?.ZIndex}/{expectedZIndex} staleZ={staleBaseZIndex} posY={actorNode?.Position.Y}/{state?.Y}; ";
                    }
                    if (i == 0 || i == preview.ActorIds.Count - 1 || actorId == "Z_05")
                    {
                        GD.Print($"PREVIEWRNG45 SAMPLE seed={seed} level={level.Id} i={i} id={actorId} " +
                                 $"cell=({slot.Column},{slot.Row}) pos=({slot.X:F0},{slot.Y:F0}) z={actorNode?.ZIndex} variant={state?.Variant} groan={state?.GroanCounter} " +
                                 $"speed={state?.Speed:F6} idle={state?.IdleAnimation} rate={state?.IdleRateFps:F6} start={state?.IdleStartNormalized:F6} " +
                                 $"idleRand4={exp.IdleVariantRoll} branchRand10={exp.BranchRoll}");
                    }
                }
                var actualNextRaw = runtime.Rng.Clone().NextUInt32();
                var actualHash = runtime.Rng.StateHash();
                var nextOk = actualNextRaw == expectedNextRaw && actualHash == expectedHash;
                if (!nextOk)
                {
                    levelOk = false;
                    detail += $"nextRaw actual={actualNextRaw} oracle={expectedNextRaw} hashEqual={actualHash == expectedHash}; ";
                }
                totalPreview += preview.ActorIds.Count;
                totalZ05 += z05;
                perLevel.Add($"{level.Id}:n={preview.ActorIds.Count},z05={z05},next={actualNextRaw}");
                Check($"seed {seed} {level.Id}: real LevelRuntime preview slots+states+stream match original oracle",
                    levelOk,
                    $"count={preview.ActorIds.Count} z05={z05} nextRaw={actualNextRaw} expectedNextRaw={expectedNextRaw} slots=[{string.Join(";", runtime.StreetSlots.Select(s => $"({s.Column},{s.Row})@{s.X},{s.Y}"))}]" +
                    (detail.Length > 0 ? " " + detail : ""));
            }
            catch (Exception ex)
            {
                _failures++;
                Check($"seed {seed} {levelDef.Id}: real LevelRuntime preview drive", false, ex.GetType().Name + ": " + ex.Message + " " + ex.StackTrace);
            }
            finally
            {
                layer?.QueueFree();
            }
        }
        Check($"seed {seed} summary: real previews checked={totalPreview} Z05 previews={totalZ05}",
            totalPreview > 0 && totalZ05 > 0,
            string.Join(" ", perLevel));
    }
}
