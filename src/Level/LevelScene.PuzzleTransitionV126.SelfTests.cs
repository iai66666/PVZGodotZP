using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.2.6 v1126-puzzle-transitions: I,Zombie Endless + Scary Potter Endless (and
/// adventure 4-5 Dave-flow) PuzzleNextStageClear round transitions. Runs from the clean 1-1
/// selftest with real LevelRuntime fixtures. Pins: all zombies (alive + dying/corpse) removed
/// by DieNoLoot (no death animation/actor), plants removed, actor + transient FX nodes gone,
/// hugewave.ogg played exactly once, money auto-collect but award bags left, grid items/cards
/// cleared and repopulated, stage/counter/progress/advice/award flags, the RENDER_LAYER_TOP
/// screen_flash list/scene layer (not the ground VaseShatter list), FullState JSON captures
/// the new list, and SP 1-9 / IZ 1-9 (final non-endless) do NOT invoke the transition.</summary>
public sealed partial class LevelScene
{
    private const BindingFlags V126Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static object? V126Get(object target, string name)
    {
        for (var t = target.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, V126Flags);
            if (f != null) return f.GetValue(target);
        }
        return null;
    }
    private static void V126Set(object target, string name, object? value)
    {
        for (var t = target.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, V126Flags);
            if (f != null) { f.SetValue(target, value); return; }
        }
        throw new MissingFieldException(target.GetType().FullName, name);
    }
    private void V126Check(string name, bool ok, string detail)
    {
        Check(name, ok);
        GD.Print($"V1126 {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void V126LoadLevel(string levelId)
    {
        var level = ResolveLevel(levelId);
        _definition = level.Definition; _levelId = level.Id;
        _plan = LevelInterpreter.Interpret(_definition, _data);
        _pendingResume = null; _chooserSelection.Clear(); _chooserPolicyOverride = string.Empty;
        RebuildActorsAndRuntime();
        var rt = _runtime!; rt.AutoDemo = false;
        if (rt.Phase != LevelPhase.Battle) rt.SeekTo(rt.BattleStartTick + 5);
    }

    private int V126TransientFxNodes()
    {
        var n = 0;
        if (_entityLayer is null) return 0;
        foreach (var child in _entityLayer.GetChildren())
        {
            var tn = child.GetType().Name;
            if (tn is "OneShotReanimEffect" or "ParticleEffectNode" or "LimbParticleNode" or "AshCorpseNode") n++;
        }
        return n;
    }

    private bool V126TopFlashLayerOk(LevelRuntime rt, out string detail)
    {
        var layer = GetChildren().OfType<ParticleStateLayer>().FirstOrDefault(l => l.Name == "PuzzleScreenFlashParticles");
        var srcOk = layer?.Source is not null && layer.Source().Count == rt.PuzzleScreenFlashes.Count;
        detail = $"layer={(layer is null ? "null" : layer.Name.ToString())} fullscreen={layer?.IncludeFullscreenParticles} z={layer?.ZIndex}/top={LevelLayerZ.TopParticle} srcOk={srcOk} flashes={rt.PuzzleScreenFlashes.Count}";
        return layer is not null && layer.IncludeFullscreenParticles && layer.ZIndex == LevelLayerZ.TopParticle && srcOk;
    }

    private void V126RunIzEndlessTest()
    {
        V126LoadLevel("izombie-endless");
        var rt = _runtime!; var bridge = _bridge as ActorSceneBridge;
        if (bridge is null || rt.Phase != LevelPhase.Battle) { V126Check("v1126 IZ endless fixture Battle", false, $"phase={rt.Phase}"); return; }
        var baseStage = rt.IZombieStage;
        var spawnedA = rt.SpawnZombieAtForTest("Z_01", 520f, 2);
        var spawnedB = rt.SpawnZombieAtForTest("Z_03", 560f, 1);
        rt.Step();
        ActorInstance? zombieA = null;
        foreach (var snap in bridge.SnapshotActors())
            if (snap.IsZombie && snap.ActorId == "Z_01") { zombieA = rt.Bridge is ActorSceneBridge b ? b.TryGetActorState(snap.Handle) : null; if (zombieA is not null) break; }
        if (zombieA is not null && _bridge is IActorCombatBridge combat) combat.ApplyDamageToActor((int)zombieA.Handle, 1_000_000, DamageKind.Normal);
        var beforeActors = bridge.SnapshotActors().Count;
        var beforeZombies = bridge.SnapshotActors().Count(s => s.IsZombie);
        var beforeCorpses = bridge.SnapshotActors().Count(s => s.IsZombie && !s.IsAlive);
        var silver = rt.SpawnCoinForTest(CoinKind.Silver, 300, 250);
        var award = rt.SpawnCoinForTest(CoinKind.AwardMoneyBag, 310, 250);
        var cueBefore = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        var flashBefore = rt.PuzzleScreenFlashSpawnCount;
        var groundBefore = rt.ScaryPotterShatterParticles.Count;
        V126Set(rt, "_izombieNextStageCounter", 1);
        rt.Step();
        var actorsAfter = bridge.SnapshotActors();
        var zombieActorsAfter = actorsAfter.Count(s => s.IsZombie);
        var oldZombieGone = !actorsAfter.Any(s => s.IsZombie);
        var silverCollected = rt.Coins.FirstOrDefault(c => c.Id == silver);
        var awardCoin = rt.Coins.FirstOrDefault(c => c.Id == award);
        var cueAfter = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        var flashOk = V126TopFlashLayerOk(rt, out var flashDetail);
        var fullStateHasList = false;
        try { fullStateHasList = rt.CaptureFullStateJson().Contains("_puzzleScreenFlashes", StringComparison.Ordinal); } catch (Exception ex) { flashDetail += " captureErr=" + ex.Message; }
        V126Check("v1126 IZ endless PuzzleNextStageClear: dying/corpse + alive zombies all gone (0 zombie actors, old handles removed), plants/brains repopulated",
            spawnedA && spawnedB && beforeZombies > 0 && beforeCorpses > 0 && zombieActorsAfter == 0 && oldZombieGone && rt.IZombieStage == baseStage + 1 && rt.IZombieNextStageCounter == 0 && rt.IZombieBrains.Count == 5 && actorsAfter.Any(s => s.IsPlant),
            $"beforeActors={beforeActors} beforeZombies={beforeZombies} beforeCorpses={beforeCorpses} afterActors={actorsAfter.Count} afterZombies={zombieActorsAfter} stage={rt.IZombieStage}/{baseStage + 1} brains={rt.IZombieBrains.Count}");
        V126Check("v1126 IZ endless clear: actor + transient FX sibling nodes removed (0 Limb/Ash/OneShot/ParticleEffectNode under entity layer) and bridge dying queue empty",
            V126TransientFxNodes() == 0 && ((IDictionary?)V126Get(bridge, "_dyingTicks"))!.Count == 0,
            $"fxNodes={V126TransientFxNodes()} dyingTicks={((IDictionary?)V126Get(bridge, "_dyingTicks"))!.Count}");
        V126Check("v1126 IZ endless clear: hugewave.ogg (SOUND_HUGE_WAVE) played exactly once",
            cueAfter - cueBefore == 1, $"sfx:hugewave.ogg {cueBefore}->{cueAfter}");
        V126Check("v1126 IZ endless clear: money coin auto-collected, award money bag NOT swallowed",
            silverCollected.Collected && awardCoin.Id == award && !awardCoin.Collected,
            $"silver collected={silverCollected.Collected} award collected={awardCoin.Collected}");
        V126Check("v1126 IZ endless clear: PARTICLE_SCREEN_FLASH spawned into the dedicated RENDER_LAYER_TOP list/scene layer (IncludeFullscreenParticles=true, ZIndex=TopParticle), not the ground VaseShatter list",
            rt.PuzzleScreenFlashes.Count == 1 && rt.PuzzleScreenFlashSpawnCount == flashBefore + 1 && flashOk && rt.ScaryPotterShatterParticles.Count == groundBefore,
            $"spawn={rt.PuzzleScreenFlashSpawnCount - flashBefore} shatter={rt.ScaryPotterShatterParticles.Count}/{groundBefore} {flashDetail}");
        V126Check("v1126 IZ endless clear: counters/flags reset (nextStageCounter=0, progressMeterWidth=0, awardSpawned=false, selectedSlot=-1, advice not the old streak message) and FullState JSON captures _puzzleScreenFlashes",
            (int)(V126Get(rt, "_progressMeterWidth") ?? -1) == 0 && !(bool)(V126Get(rt, "_izombieAwardSpawned") ?? true) && (int)(V126Get(rt, "_izombieSelectedSlot") ?? -2) == -1 && rt.BoardAdviceKey != "ADVICE_MORE_IZOMBIE" && fullStateHasList,
            $"progress={(V126Get(rt, "_progressMeterWidth") ?? "?")} award={V126Get(rt, "_izombieAwardSpawned")} slot={V126Get(rt, "_izombieSelectedSlot")} advice={rt.BoardAdviceKey} fullStateList={fullStateHasList}");
    }

    private void V126RunSpEndlessTest()
    {
        V126LoadLevel("P-SP-ENDLESS");
        var rt = _runtime!; var bridge = _bridge as ActorSceneBridge;
        if (bridge is null || rt.Phase != LevelPhase.Battle) { V126Check("v1126 SP endless fixture Battle", false, $"phase={rt.Phase}"); return; }
        var baseStage = rt.ScaryPotterStage;
        var potsBefore = rt.ScaryPotterPotCount;
        var spawnedA = rt.SpawnZombieAtForTest("Z_01", 520f, 2);
        var spawnedB = rt.SpawnZombieAtForTest("Z_03", 560f, 1);
        rt.Step();
        ActorInstance? zombieA = null;
        foreach (var snap in bridge.SnapshotActors())
            if (snap.IsZombie && snap.ActorId == "Z_01") { zombieA = bridge.TryGetActorState(snap.Handle); if (zombieA is not null) break; }
        if (zombieA is not null && _bridge is IActorCombatBridge combat) combat.ApplyDamageToActor((int)zombieA.Handle, 1_000_000, DamageKind.Normal);
        var beforeZombies = bridge.SnapshotActors().Count(s => s.IsZombie);
        var beforeCorpses = bridge.SnapshotActors().Count(s => s.IsZombie && !s.IsAlive);
        var silver = rt.SpawnCoinForTest(CoinKind.Silver, 300, 250);
        var award = rt.SpawnCoinForTest(CoinKind.AwardMoneyBag, 310, 250);
        var cueBefore = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        var flashBefore = rt.PuzzleScreenFlashSpawnCount;
        V126Set(rt, "_scaryPotterNextStageCounter", 1);
        rt.Step();
        var actorsAfter = bridge.SnapshotActors();
        var zombiesAfter = actorsAfter.Count(s => s.IsZombie);
        var silverCollected = rt.Coins.FirstOrDefault(c => c.Id == silver);
        var awardCoin = rt.Coins.FirstOrDefault(c => c.Id == award);
        var cueAfter = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        var flashOk = V126TopFlashLayerOk(rt, out var flashDetail);
        V126Check("v1126 SP endless PuzzleNextStageClear: all spawned zombies incl. dying/corpse removed, plants/actors cleared, new pots populated, stage++",
            spawnedA && spawnedB && beforeZombies > 0 && beforeCorpses > 0 && zombiesAfter == 0 && actorsAfter.Count == 0 && rt.ScaryPotterStage == baseStage + 1 && rt.ScaryPotterPotCount > 0 && potsBefore > 0,
            $"spawnA={spawnedA} spawnB={spawnedB} beforeZombies={beforeZombies} beforeCorpses={beforeCorpses} afterActors={actorsAfter.Count} afterZombies={zombiesAfter} stage={rt.ScaryPotterStage}/{baseStage + 1} pots={rt.ScaryPotterPotCount}/{potsBefore}");
        V126Check("v1126 SP endless clear: transient FX nodes=0, dying queue empty, usable seed packets cleared, hugewave.ogg exactly once, top-layer screen flash spawned (not ground shatter)",
            V126TransientFxNodes() == 0 && ((IDictionary?)V126Get(bridge, "_dyingTicks"))!.Count == 0 && rt.UsableSeedPackets.Count == 0 && rt.ScaryPotterShatterParticles.Count == 0 && cueAfter - cueBefore == 1 && rt.PuzzleScreenFlashes.Count == 1 && rt.PuzzleScreenFlashSpawnCount == flashBefore + 1 && flashOk,
            $"fx={V126TransientFxNodes()} dying={((IDictionary?)V126Get(bridge, "_dyingTicks"))!.Count} usable={rt.UsableSeedPackets.Count} shatter={rt.ScaryPotterShatterParticles.Count} hugewave={cueAfter - cueBefore} {flashDetail}");
        V126Check("v1126 SP endless clear: money auto-collected, award bag kept, counters/pending flags reset",
            silverCollected.Collected && awardCoin.Id == award && !awardCoin.Collected && (int)(V126Get(rt, "_scaryPotterNextStageCounter") ?? -1) == 0 && (int)(V126Get(rt, "_progressMeterWidth") ?? -1) == 0 && !(bool)(V126Get(rt, "_scaryPotterEndlessAwardPending") ?? true) && (int)(V126Get(rt, "_scaryPotterEndlessAwardCoinId") ?? -2) == -1,
            $"silver={silverCollected.Collected} award={awardCoin.Collected} counter={V126Get(rt, "_scaryPotterNextStageCounter")} progress={V126Get(rt, "_progressMeterWidth")}");
        // v1.2.6 fix-usable-packet-scale: the runtime fall Scale field still grows (0.4 -> 1.0)
        // but the drawn packet must stay the full 1x card from the first frame (1051 Coin::Draw
        // 965-985 does not read mScale for COIN_USABLE_SEED_PACKET).
        try
        {
            rt.GetType().GetMethod("SpawnUsableSeedPacket", V126Flags)!.Invoke(rt, new object[] { 360, 150, 0, "PEASHOOTER" });
            var packet = rt.UsableSeedPackets.LastOrDefault();
            var scale0 = packet?.Scale ?? -1f;
            for (var step = 0; step < 5; step++) rt.Step();
            packet = rt.UsableSeedPackets.LastOrDefault();
            var scale1 = packet?.Scale ?? -1f;
            V126Check("v1126 usable seed packet: runtime fall Scale still grows (COIN_MOTION_FROM_PLANT 0.4->1.0 simulation/FullState field intact) while the drawn scale is constant 1.0f (1051 Coin::Draw ignores mScale)",
                packet is not null && scale0 > 0f && scale0 < 1f && scale1 > scale0 && UsableSeedPacketRenderScale(scale0) == 1f && UsableSeedPacketRenderScale(scale1) == 1f && UsableSeedPacketRenderScale(0f) == 1f && UsableSeedPacketRenderScale(1f) == 1f && UsableSeedPacketDrawScale == 1f,
                $"simScale={scale0:F3}->{scale1:F3} drawScale={UsableSeedPacketRenderScale(scale0):F3}/{UsableSeedPacketRenderScale(scale1):F3}");
        }
        catch (Exception packetEx)
        {
            V126Check("v1126 usable seed packet scale check did not throw", false, packetEx.GetType().Name + ": " + packetEx.Message);
        }
    }

    private void V126RunAdventure45DaveTransitionTest()
    {
        V126LoadLevel("4-5");
        var rt = _runtime!; var bridge = _bridge as ActorSceneBridge;
        if (bridge is null || rt.Phase != LevelPhase.Battle || !rt.ScaryPotterActive) { V126Check("v1126 adventure 4-5 Dave-flow fixture Battle", false, $"phase={rt.Phase} sp={rt?.ScaryPotterActive}"); return; }
        var baseStage = rt.ScaryPotterStage;
        var cueBefore = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        var flashBefore = rt.PuzzleScreenFlashSpawnCount;
        // Board::UpdateLevelEndSequence: at counter==300 (ScaryPotterDaveTalkAtCounter) the
        // adventure ScaryPotter path runs CrazyDaveEnter + PuzzleNextStageClear, counter=100.
        V126Set(rt, "_scaryPotterNextStageCounter", 301);
        rt.Step();
        var cueAfter = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        var flashOk = V126TopFlashLayerOk(rt, out var flashDetail);
        V126Check("v1126 adventure 4-5 Dave flow at counter 300: PuzzleNextStageClear runs once (stage++, hugewave.ogg once, top-layer screen flash, counter reset to 100, actors cleared)",
            rt.ScaryPotterStage == baseStage + 1 && (int)(V126Get(rt, "_scaryPotterNextStageCounter") ?? -1) == 100 && cueAfter - cueBefore == 1 && rt.PuzzleScreenFlashes.Count == 1 && rt.PuzzleScreenFlashSpawnCount == flashBefore + 1 && flashOk && bridge.SnapshotActors().Count == 0 && V126TransientFxNodes() == 0,
            $"stage={rt.ScaryPotterStage}/{baseStage + 1} counter={V126Get(rt, "_scaryPotterNextStageCounter")} hugewave={cueAfter - cueBefore} actors={bridge.SnapshotActors().Count} fx={V126TransientFxNodes()} {flashDetail}");
    }

    private void V126RunNonEndlessNoTrigger(string levelId, bool scaryPotter)
    {
        V126LoadLevel(levelId);
        var rt = _runtime!;
        if (rt.Phase != LevelPhase.Battle) { V126Check($"v1126 non-endless {levelId} fixture Battle", false, $"phase={rt.Phase}"); return; }
        var baseStage = scaryPotter ? rt.ScaryPotterStage : rt.IZombieStage;
        var cueBefore = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        var flashBefore = rt.PuzzleScreenFlashSpawnCount;
        if (scaryPotter) V126Set(rt, "_scaryPotterNextStageCounter", 1); else V126Set(rt, "_izombieNextStageCounter", 1);
        rt.Step();
        var stageAfter = scaryPotter ? rt.ScaryPotterStage : rt.IZombieStage;
        var cueAfter = _audio.CueLog.Count(c => c == "sfx:hugewave.ogg");
        V126Check($"v1126 non-endless {levelId} does NOT run PuzzleNextStageClear (stage unchanged, no hugewave, no screen flash, no clear)",
            stageAfter == baseStage && cueAfter == cueBefore && rt.PuzzleScreenFlashes.Count == 0 && rt.PuzzleScreenFlashSpawnCount == flashBefore,
            $"stage={stageAfter}/{baseStage} hugewave={cueAfter - cueBefore} flashes={rt.PuzzleScreenFlashes.Count} spawned={rt.PuzzleScreenFlashSpawnCount - flashBefore}");
    }

    private void RunPuzzleTransitionV126SelfTests()
    {
        GD.Print("LEVEL PUZZLE TRANSITION V126 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        try
        {
            V126RunIzEndlessTest();
            V126RunSpEndlessTest();
            V126RunAdventure45DaveTransitionTest();
            V126RunNonEndlessNoTrigger("P-SP-9", scaryPotter: true);
            V126RunNonEndlessNoTrigger("izombie-9", scaryPotter: false);
        }
        catch (Exception exception)
        {
            V126Check("v1126 puzzle transition selftest did not throw", false, exception.GetType().Name + ": " + exception.Message + " @" + exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim());
        }
        finally
        {
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection);
            _chooserPolicyOverride = prevChooserPolicy;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL PUZZLE TRANSITION V126 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }
}
