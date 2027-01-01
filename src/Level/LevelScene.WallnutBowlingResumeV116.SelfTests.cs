using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.6 V116-save: headless resume round-trip suite for Wall-nut Bowling
/// (--level=MG-WALLNUT_BOWLING / MG-WALL_NUT_BOWLING_EXTREME --selftest). Uses only cards the
/// real conveyor actually produced (no test grants, so every launch is journaled as the real
/// select+plant pair), captures at two ticks, replays on a rebuilt runtime and compares the
/// WNB summary (nuts / plant actor handles / belt counters / belt packets) plus the counters.
/// It also checks the freshness guard still rejects a progressed runtime and now accepts the
/// construction-time direct-Battle runtime (WNB / WNB Extreme / Whack-a-Zombie).</summary>
public sealed partial class LevelScene
{
    private static readonly string[] WnbV116CardIds = { "WALL_NUT", "EXPLODE_O_NUT", "GIANT_WALLNUT" };

    private static string WnbV116Counters(LevelRuntime rt) =>
        $"tick={rt.Tick} battleTick={rt.BattleTick} timeline={rt.TimelineTick} sun={rt.Sun} " +
        $"plants={rt.PlantsPlaced} wave={rt.WaveIndex} phase={rt.Phase} selected={rt.SelectedCard} actions={rt.ResumeActionCount}";

    /// <summary>Canonical WNB digest for the resume comparison: everything except the
    /// per-bridge ActorHandle allocation (live handles are verified separately).</summary>
    private static string WnbV116State(LevelRuntime rt)
    {
        var ok = rt.TryCaptureMidlevelSnapshot(out var snap, out var error);
        var w = ok ? snap.WallnutBowling : null;
        if (w == null) return "capture-failed:" + error + "|" + WnbV116Counters(rt);
        var sb = new System.Text.StringBuilder();
        sb.Append($"belt counter={w.ConveyorCounter} clock={w.ConveyorBeltCounter} last={w.LastCardId} stripe={w.StripeVisible} nextId={w.NextNutId}");
        foreach (var n in w.Nuts)
            sb.Append($"|nut id={n.Id} card={n.CardId} exp={n.Explosive} giant={n.Giant} x={n.X:R} y={n.Y:R} row={n.Row} dir={n.Direction} launch={n.LaunchCounter} rate={n.RateFps:R} anim={n.AnimTime:R} ro={n.RenderOrder} rr={n.RenderRow}");
        foreach (var c in w.Cards)
            sb.Append($"|card slot={c.Slot} id={c.CardId} seed={c.SeedId} actor={c.ActorId} idx={c.SeedIndex} belt={c.FromConveyor} off={c.OffsetX:R} cd={c.CooldownTicks} cost={c.Cost} rech={c.RechargeTicks}");
        sb.Append("|" + WnbV116Counters(rt));
        return sb.ToString();
    }

    private void WnbV116Check(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        if (detail.Length > 0) GD.Print($"WNBRESUME {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void FinishWnbResumeV116SelfTest()
    {
        GD.Print($"LEVEL WNB RESUME V116 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    private void RunWallnutBowlingResumeV116SelfTest()
    {
        var runtime = _runtime!;
        var scene = _bridge as ActorSceneBridge;
        runtime.AutoDemo = false;
        if (scene == null)
        {
            WnbV116Check("wnb-resume: actor bridge present", false);
            FinishWnbResumeV116SelfTest();
            return;
        }
        // ---- construction-time direct Battle: Tick=0 / BattleTick=0, StartBattle() already ran.
        WnbV116Check("wnb-resume: direct-battle constructor leaves a pristine Battle runtime (Tick=0, BattleTick=0, battle music already started)",
            runtime.WallnutBowlingActive && runtime.Phase == LevelPhase.Battle && runtime.Tick == 0 &&
            runtime.BattleTick == 0 && runtime.BattleMusicStarted,
            $"wallnut={runtime.WallnutBowlingActive} phase={runtime.Phase} tick={runtime.Tick} battleTick={runtime.BattleTick} music={runtime.BattleMusicStarted}");
        WnbV116Check("wnb-resume: initial belt is the real conveyor state (WALL_NUT, free packets)",
            Wnb113FindCard("WALL_NUT") >= 0 && runtime.BattleCards.All(c => c.FromConveyor),
            $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}]");

        // ---- let the real conveyor produce three packets; never use the test grant hook here
        // (a grant is not a player input and could not be replayed).
        // WNB Extreme's pool also contains GIANT_WALLNUT: wait for it so the snapshot proves the
        // P_51 card path (the plain WNB pool has only WALL_NUT / EXPLODE_O_NUT).
        var extreme = string.Equals(_definition.Id, MiniGameCatalog.WallnutBowling2LevelId, StringComparison.OrdinalIgnoreCase);
        var wait = 0;
        while (runtime.Phase == LevelPhase.Battle &&
               (WnbV116CardIds.Sum(id => runtime.BattleCards.Count(c => c.CardId == id)) < 3 ||
                WnbV116CardIds.Count(id => Wnb113FindCard(id) >= 0) < 2 ||
                (extreme && Wnb113FindCard("GIANT_WALLNUT") < 0)) && wait++ < 4000)
            runtime.Step();
        var beltCardsBefore = runtime.BattleCards.Where(c => WnbV116CardIds.Contains(c.CardId)).Select(c => c.CardId).ToList();
        WnbV116Check("wnb-resume: real conveyor produced at least three WNB packets before any input",
            runtime.Phase == LevelPhase.Battle && beltCardsBefore.Count >= 3,
            $"belt=[{string.Join(",", beltCardsBefore)}] tick={runtime.Tick} counter={runtime.ConveyorCounter} clock={runtime.ConveyorBeltCounter}");

        // ---- play real clicks: select + TryPlantSelected on three consecutive ticks.
        var launched = new List<string>();
        var launchTicks = new List<int>();
        for (var step = 0; step < 6 && launched.Count < 3 && runtime.Phase == LevelPhase.Battle; step++)
        {
            runtime.Step();
            var slot = -1;
            // Prefer a card type not launched yet so the snapshot covers more than one actor id.
            for (var i = 0; i < runtime.BattleCards.Count; i++)
                if (WnbV116CardIds.Contains(runtime.BattleCards[i].CardId) && !launched.Contains(runtime.BattleCards[i].CardId) && runtime.BattleCards[i].CooldownTicks <= 0) { slot = i; break; }
            if (slot < 0)
                for (var i = 0; i < runtime.BattleCards.Count; i++)
                    if (WnbV116CardIds.Contains(runtime.BattleCards[i].CardId) && runtime.BattleCards[i].CooldownTicks <= 0) { slot = i; break; }
            if (slot < 0) continue;
            var cardId = runtime.BattleCards[slot].CardId;
            var row = 1 + (launched.Count % Math.Max(1, runtime.Plan.Rows - 2));
            var selected = runtime.SelectBattleCard(slot);
            var planted = selected && runtime.TryPlantSelected(2, row);
            if (!planted) { runtime.CancelBattleSelection(); continue; }
            launched.Add(cardId);
            launchTicks.Add(runtime.Tick);
            GD.Print($"WNBRESUME launch card={cardId} slot={slot} grid=(2,{row}) tick={runtime.Tick} nuts={runtime.BowlingNuts.Count}");
        }
        WnbV116Check("wnb-resume: three production card clicks launch three rolling nuts through the real board mode",
            launched.Count == 3 && runtime.BowlingNuts.Count == 3 && runtime.SelectedCard < 0 &&
            runtime.BowlingNuts.All(n => n.ActorHandle > 0 && scene.TryGetActorState(n.ActorHandle) is { IsAlive: true, IsPlant: true }),
            $"launched=[{string.Join(",", launched)}] ticks=[{string.Join(",", launchTicks)}] nuts={runtime.BowlingNuts.Count} " + WnbV116Counters(runtime));

        WnbV116Check("wnb-resume: WNB Extreme's natural belt supplied GIANT_WALLNUT (P_51) among the launched cards",
            !extreme || launched.Contains("GIANT_WALLNUT"), $"extreme={extreme} launched=[{string.Join(",", launched)}]");

        // ---- capture A while all three nuts are rolling.
        for (var i = 0; i < 22 && runtime.Phase == LevelPhase.Battle; i++) runtime.Step();
        var captureA = runtime.TryCaptureMidlevelSnapshot(out var snapA, out var captureErrorA);
        var payloadA = captureA ? LevelRuntime.SerializeMidlevelSnapshot(snapA) : string.Empty;
        var parsedA = LevelRuntime.TryParseMidlevelSnapshot(payloadA, out var roundA, out var parseErrorA);
        var stateA = WnbV116State(runtime);
        var plantsInAction = roundA?.Actions.Count(a => a.Kind == "plant") ?? 0;
        var selectsInAction = roundA?.Actions.Count(a => a.Kind == "select") ?? 0;
        WnbV116Check("wnb-resume: snapshot carries the WNB summary (3 nuts, actor handles, belt counters/cards) and journal has 3 select+plant pairs",
            captureA && parsedA && roundA!.WallnutBowling != null && roundA.WallnutBowling!.Nuts.Count == 3 &&
            roundA.WallnutBowling.Nuts.All(n => n.ActorHandle > 0) && plantsInAction == 3 && selectsInAction == 3 &&
            string.IsNullOrEmpty(captureErrorA) && string.IsNullOrEmpty(parseErrorA),
            $"capture={captureA} parse={parsedA} nuts={(roundA?.WallnutBowling?.Nuts.Count ?? -1)} plants={plantsInAction} selects={selectsInAction} " + (captureA ? "" : captureErrorA));
        WnbV116Check("wnb-resume: payload round-trips through JSON with the WNB summary intact",
            parsedA && roundA!.WallnutBowling != null &&
            JsonSerializer.Serialize(roundA.WallnutBowling) == JsonSerializer.Serialize(snapA.WallnutBowling));

        // ---- the old guard must still reject a progressed runtime before rebuilding.
        var progressedReplay = runtime.ReplayMidlevelSnapshot(roundA!, out var progressedError);
        WnbV116Check("wnb-resume: freshness guard still rejects a progressed runtime (Tick != 0)",
            !progressedReplay && progressedError.Contains("freshly constructed runtime", StringComparison.Ordinal),
            progressedError);

        // ---- evolve the ORIGINAL run 120 more ticks; this is the expected continuation.
        for (var i = 0; i < 120 && runtime.Phase == LevelPhase.Battle; i++) runtime.Step();
        var stateB = WnbV116State(runtime);
        var tickB = runtime.Tick;

        // ---- replay on a pristine reconstructed runtime.
        RebuildActorsAndRuntime();
        _runtime!.AutoDemo = false;
        var replayed = _runtime.ReplayMidlevelSnapshot(roundA!, out var replayError);
        WnbV116Check("wnb-resume: pristine rebuild replays the WNB snapshot to the captured tick",
            replayed && string.IsNullOrEmpty(replayError) && _runtime.Tick == snapA.TargetTick &&
            _runtime.Phase == LevelPhase.Battle && !_runtime.IsReplayingResume &&
            _runtime.ResumeActionCount == roundA.Actions.Count && _runtime.WallnutBowlingActive,
            $"replayed={replayed} err={replayError} tick={_runtime.Tick}/{snapA.TargetTick} actions={_runtime.ResumeActionCount}/{roundA.Actions.Count}");
        var stateAAfter = WnbV116State(_runtime);
        WnbV116Check("wnb-resume: replayed WNB summary + counters equal the captured moment (nuts X/Y/rate/anim, actor handles, belt clock/counters/cards, Tick/BattleTick/Sun/PlantsPlaced/Wave/Selected)",
            replayed && stateAAfter == stateA,
            replayed ? $"same={stateAAfter == stateA} expected={stateA} actual={stateAAfter}" : replayError);
        var postScene = _bridge as ActorSceneBridge;
        WnbV116Check("wnb-resume: replayed rolling nuts own live real plant actors with synced geometry (P_04/P_50/P_51)",
            replayed && _runtime.BowlingNuts.Count == 3 && _runtime.BowlingNuts.All(n =>
                n.ActorHandle > 0 && postScene?.TryGetActorState(n.ActorHandle) is { IsAlive: true, IsPlant: true } st &&
                Math.Abs(st.X - n.X) < 0.001f && Math.Abs(st.Y - n.Y) < 0.001f && st.Row == n.Row));

        // ---- continuation determinism: 120 more ticks on the replayed runtime vs original.
        for (var i = 0; i < 120 && _runtime.Phase == LevelPhase.Battle; i++) _runtime.Step();
        var stateBAfter = WnbV116State(_runtime);
        WnbV116Check("wnb-resume: 120-tick continuation of the replayed runtime is bit-identical to the original (RNG stream/Nut hits/belt spawns)",
            replayed && _runtime.Tick == tickB && stateBAfter == stateB,
            replayed ? $"tick={_runtime.Tick}/{tickB} same={stateBAfter == stateB} expected={stateB} actual={stateBAfter}" : replayError);

        FinishWnbResumeV116SelfTest();
    }
}
