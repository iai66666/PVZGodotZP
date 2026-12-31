using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.6 V116-save: survival end-to-end resume/replay selftest (--level=survival-day --selftest).
/// One real runtime is driven from stage 0 through the 500-tick FadeOutLevel countdown
/// (mNextSurvivalStageCounter==1 TryToSaveGame checkpoint), the repick Intro/Chooser
/// (mSurvivalStage 0 -> N, carried seed-bank cooldowns, pending chooser selection), stage>0
/// Battle and the final stage; a snapshot is captured at each stop (chooser + survivalfade
/// journal, generic summary fields). Each snapshot is then replayed on a freshly rebuilt
/// runtime (RebuildActorsAndRuntime) and compared with the captured state (stage/counter,
/// cards + carried cooldowns, chooser selection, tick/timeline/battleTick, action count, RNG
/// state hash) and its recorded continuation. The existing replay guard must reject a wrong
/// SurvivalStage / SurvivalNextStageCounter.
/// </summary>
public sealed partial class LevelScene
{
    private void SurvivalResumeV116Check(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        GD.Print($"SURVRESUME {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void FinishSurvivalResumeV116SelfTest()
    {
        GD.Print($"LEVEL SURVIVAL RESUME V116 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    /// <summary>Canonical digest of the survival state a resume must reproduce.</summary>
    private static string SurvivalResumeV116Digest(LevelRuntime rt)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append($"stage={rt.SurvivalStage} counter={rt.SurvivalNextStageCounter} phase={rt.Phase} tick={rt.Tick} ");
        sb.Append($"timeline={rt.TimelineTick} battle={rt.BattleTick} sun={rt.Sun} plants={rt.PlantsPlaced} ");
        sb.Append($"wave={rt.WaveIndex}/{rt.WaveCount} selected={rt.SelectedCard} actions={rt.ResumeActionCount} ");
        sb.Append($"repick={rt.SurvivalRepickPending} fade={rt.SurvivalFadeOutStarted} final={rt.IsFinalSurvivalStage} ");
        sb.Append($"flags={rt.SurvivalFlagsCompleted} rng={rt.Rng.StateHash():X16} carryCount={rt.SurvivalCarryCooldownCount}");
        sb.Append("|carry=");
        foreach (var pair in rt.SurvivalCarryCooldowns.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            sb.Append(pair.Key).Append(':').Append(pair.Value).Append(',');
        sb.Append("|cards=");
        foreach (var card in rt.BattleCards)
            sb.Append(card.SeedId).Append(':').Append(card.CooldownTicks).Append(',');
        return sb.ToString();
    }

    /// <summary>1051 Board::FadeOutLevel survival repick branch. The private port helper is invoked
    /// between 100 Hz Steps (the capture-side twin of the journaled "survivalfade" action) so a
    /// replay applies the same action after the same Step and the 500-tick countdown is aligned
    /// to the captured tick.</summary>
    private static void SurvivalResumeV116BeginStageClear(LevelRuntime rt)
    {
        var method = typeof(LevelRuntime).GetMethod("SurvivalBeginStageFadeOut",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(typeof(LevelRuntime).FullName, "SurvivalBeginStageFadeOut");
        method.Invoke(rt, null);
    }

    /// <summary>Chooser pick list: survival pool, preferring the carried seed so the rebuilt
    /// stage bank proves the carried cooldown reaches the card.</summary>
    private static List<string> SurvivalResumeV116Pick(LevelRuntime rt, string preferSeedId = "")
    {
        var required = rt.ChooserRequiredCount;
        var pool = rt.ChooserPoolSeedIds;
        var picked = new List<string>();
        if (required <= 0) return picked;
        if (!string.IsNullOrEmpty(preferSeedId))
        {
            var hit = pool.FirstOrDefault(s => string.Equals(s, preferSeedId, StringComparison.OrdinalIgnoreCase));
            if (hit != null) picked.Add(hit);
        }
        foreach (var seedId in pool)
        {
            if (picked.Count >= required) break;
            if (string.Equals(seedId, "IMITATER", StringComparison.OrdinalIgnoreCase)) continue;
            if (!picked.Contains(seedId, StringComparer.OrdinalIgnoreCase)) picked.Add(seedId);
        }
        foreach (var seedId in pool)
        {
            if (picked.Count >= required) break;
            if (!picked.Contains(seedId, StringComparer.OrdinalIgnoreCase)) picked.Add(seedId);
        }
        return picked;
    }

    private static void SurvivalResumeV116StepToChooser(LevelRuntime rt, int maxSteps = 2000)
    {
        var guard = 0;
        while (rt.Phase == LevelPhase.Intro && guard++ < maxSteps) rt.Step();
    }

    private static bool SurvivalResumeV116SeekBattle(LevelRuntime rt)
    {
        var guard = 0;
        while ((rt.Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant) && guard++ < 4)
            rt.SeekTo(rt.BattleStartTick - 1);
        return rt.Phase == LevelPhase.Battle;
    }


    private void RunSurvivalResumeV116SelfTest()
    {
        GD.Print("LEVEL SURVIVAL RESUME V116 SELFTEST begin level=" + _definition.Id);
        var rt = _runtime;
        if (rt == null || !rt.IsSurvivalMode)
        {
            SurvivalResumeV116Check("survival-resume: survival runtime present", false);
            FinishSurvivalResumeV116SelfTest();
            return;
        }
        rt.AutoDemo = false;
        var id = _definition.Id;
        var endless = rt.SurvivalIsEndless;

        SurvivalResumeV116Check("survival-resume: fresh " + id + " runtime is stage 0, Tick 0, survival chooser enabled",
            rt.SurvivalStage == 0 && rt.SurvivalNextStageCounter == 0 && rt.Tick == 0 &&
            rt.ChooserEnabled && rt.ChooserRequiredCount > 0 && rt.ChooserPoolSeedIds.Count > 0,
            $"phase={rt.Phase} stage={rt.SurvivalStage} tick={rt.Tick} chooser={rt.ChooserEnabled} required={rt.ChooserRequiredCount} pool=[{string.Join(",", rt.ChooserPoolSeedIds)}]");

        // ---------- stage 0: Intro -> 4250 ms chooser freeze -> confirmed -> Battle
        if (rt.Phase == LevelPhase.Intro) rt.SeekTo(rt.BattleStartTick - 1);
        var chooser0Ok = rt.Phase == LevelPhase.Chooser && rt.SurvivalStage == 0 &&
            rt.TimelineTick == 4250 && rt.ResumeActionCount == 0;
        SurvivalResumeV116Check("survival-resume: stage 0 Intro stops at the 4250 ms chooser freeze (no Battle yet, empty journal)",
            chooser0Ok, $"phase={rt.Phase} stage={rt.SurvivalStage} timeline={rt.TimelineTick} tick={rt.Tick} actions={rt.ResumeActionCount}");
        if (rt.Phase != LevelPhase.Chooser) { FinishSurvivalResumeV116SelfTest(); return; }
        var pick0 = SurvivalResumeV116Pick(rt);
        rt.ConfirmChooser(pick0);
        var confirmLeftChooser = rt.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant or LevelPhase.Battle;
        var reachedBattle0 = SurvivalResumeV116SeekBattle(rt);
        for (var i = 0; i < 10 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
        var battle0Ok = confirmLeftChooser && reachedBattle0 && rt.Phase == LevelPhase.Battle && rt.SurvivalStage == 0 &&
            rt.BattleCards.Count == pick0.Count && rt.BattleCards.Count > 0 &&
            rt.BattleCards.Select(c => c.SeedId).SequenceEqual(pick0, StringComparer.OrdinalIgnoreCase) &&
            rt.ResumeActionCount == 1;
        SurvivalResumeV116Check("survival-resume: stage 0 chooser confirm + pan-left/Ready reaches Battle with the picked bank and one journaled chooser action",
            battle0Ok, $"leftChooser={confirmLeftChooser} battle={reachedBattle0} phase={rt.Phase} stage={rt.SurvivalStage} tick={rt.Tick} battleTick={rt.BattleTick} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}] pick=[{string.Join(",", pick0)}] actions={rt.ResumeActionCount}");
        if (!battle0Ok) { FinishSurvivalResumeV116SelfTest(); return; }

        // ---------- real gameplay inputs, all journaled: collect sky suns ("sun"), select the
        // bank card ("select") and plant it ("plant"). The plant action sets the real 750-tick
        // recharge (SeedPacket::WasPlanted -> mRefreshCounter) that the survival repick bank
        // carries into the next stage; nothing is injected outside the input journal.
        var carrySeed = rt.BattleCards[0].SeedId;
        var sunsCollected = 0;
        var playGuard = 0;
        while (rt.Phase == LevelPhase.Battle && rt.SpendableSun < rt.BattleCards[0].Cost && playGuard++ < 6000)
        {
            rt.Step();
            foreach (var sun in rt.Suns)
            {
                if (sun.Collected || !sun.Grounded) continue;
                if (rt.CollectSunAt(new Vector2(sun.X, sun.Y))) { sunsCollected++; break; }
            }
        }
        var pickedCard = rt.SelectBattleCard(0);
        // Row 0 is land on every survival terrain (day/night/pool/fog/roof, endless pool).
        var planted = pickedCard && rt.TryPlantSelected(1, 0);
        var actionsBeforeFade = 1 + sunsCollected + (pickedCard ? 1 : 0) + (planted ? 1 : 0);
        var playOk = playGuard < 6000 && rt.Phase == LevelPhase.Battle && pickedCard && planted &&
            rt.PlantsPlaced == 1 && rt.SelectedCard == -1 && rt.ResumeActionCount == actionsBeforeFade &&
            rt.BattleCards[0].CooldownTicks == rt.BattleCards[0].RechargeTicks && rt.BattleCards[0].CooldownTicks > 0;
        SurvivalResumeV116Check("survival-resume: stage 0 real inputs (journaled sun/select/plant) collect sky suns with CollectSunAt and plant PEASHOOTER, opening its real recharge",
            playOk, $"phase={rt.Phase} tick={rt.Tick} battleTick={rt.BattleTick} sun={rt.Sun} spendable={rt.SpendableSun} plants={rt.PlantsPlaced} selected={rt.SelectedCard} skySuns={rt.SkySunsFallen} collected={sunsCollected} cooldown={rt.BattleCards[0].CooldownTicks}/{rt.BattleCards[0].RechargeTicks} actions={rt.ResumeActionCount}/{actionsBeforeFade} guard={playGuard}");
        if (!playOk) { FinishSurvivalResumeV116SelfTest(); return; }

        // ---------- stage 0 FadeOutLevel 500-tick countdown -> counter==1 checkpoint
        SurvivalResumeV116BeginStageClear(rt);
        var fadeOk = rt.Phase == LevelPhase.Battle && rt.SurvivalFadeOutStarted &&
            rt.SurvivalNextStageCounter == SurvivalWaveComposer.StageClearCounterTicks && rt.ResumeActionCount == actionsBeforeFade + 1;
        var fadeTick = rt.Tick;
        var fadeGuard = 0;
        while (rt.SurvivalNextStageCounter > 1 && fadeGuard++ < 1500) rt.Step();
        SurvivalResumeV116Check("survival-resume: stage 0 FadeOutLevel starts the 500-tick countdown (journaled survivalfade) and reaches counter==1 in Battle",
            fadeOk && rt.Phase == LevelPhase.Battle && rt.SurvivalStage == 0 && rt.SurvivalNextStageCounter == 1 &&
            rt.SurvivalFadeOutStarted && rt.Tick == fadeTick + SurvivalWaveComposer.StageClearCounterTicks - 1 && fadeGuard < 1500,
            $"fadeOk={fadeOk} counter={rt.SurvivalNextStageCounter} stage={rt.SurvivalStage} phase={rt.Phase} tick={rt.Tick} fadeTick={fadeTick} actions={rt.ResumeActionCount}");
        if (rt.Phase != LevelPhase.Battle || rt.SurvivalNextStageCounter != 1) { FinishSurvivalResumeV116SelfTest(); return; }

        var digestCp = SurvivalResumeV116Digest(rt);
        var capCp = rt.TryCaptureMidlevelSnapshot(out var snapCp, out var capCpErr);
        var payloadCp = capCp ? LevelRuntime.SerializeMidlevelSnapshot(snapCp) : string.Empty;
        var parseCp = LevelRuntime.TryParseMidlevelSnapshot(payloadCp, out var roundCp, out var parseCpErr);
        var snapCpOk = capCp && parseCp && string.IsNullOrEmpty(capCpErr) && string.IsNullOrEmpty(parseCpErr) &&
            snapCp.Phase == nameof(LevelPhase.Battle) && snapCp.TargetTick == rt.Tick &&
            snapCp.SurvivalStage == 0 && snapCp.SurvivalNextStageCounter == 1 &&
            snapCp.BattleTick == rt.BattleTick && snapCp.Sun == rt.Sun && snapCp.PlantsPlaced == rt.PlantsPlaced &&
            snapCp.Actions.Count(a => a.Kind == "chooser") == 1 &&
            snapCp.Actions.Count(a => a.Kind == "survivalfade") == 1 &&
            roundCp.SurvivalStage == 0 && roundCp.SurvivalNextStageCounter == 1 &&
            roundCp.Actions.Count == snapCp.Actions.Count && roundCp.TargetTick == snapCp.TargetTick &&
            roundCp.Phase == snapCp.Phase;
        SurvivalResumeV116Check("survival-resume: counter==1 checkpoint snapshot is a Battle snapshot (stage 0 / counter 1) with chooser + survivalfade journal; JSON round-trip preserves it",
            snapCpOk, $"capture={capCp} parse={parseCp} phase={snapCp.Phase} tick={snapCp.TargetTick} stage={snapCp.SurvivalStage} counter={snapCp.SurvivalNextStageCounter} battle={snapCp.BattleTick} actions={snapCp.Actions.Count} kinds=[{string.Join(",", snapCp.Actions.Select(a => a.Kind))}] bytes={payloadCp.Length} err={capCpErr}/{parseCpErr}");
        if (!snapCpOk) { FinishSurvivalResumeV116SelfTest(); return; }
        // ---------- expected continuation from the checkpoint (single live pass; no rebuild yet)
        rt.Step(); // counter 1 -> 0 -> AdvanceSurvivalStage: stage 1 repick Intro
        var digestStage1Intro = SurvivalResumeV116Digest(rt);
        var carry1 = rt.SurvivalCarryCooldownFor(carrySeed);
        var stage1IntroOk = rt.SurvivalStage == 1 && rt.Phase == LevelPhase.Intro && rt.SurvivalRepickPending &&
            rt.SurvivalNextStageCounter == 0 && !rt.SurvivalFadeOutStarted &&
            rt.SurvivalCarryCooldownCount > 0 && carry1 > 0 && rt.BattleCards.Count == 0;
        SurvivalResumeV116Check("survival-resume: the tick after counter==1 advances to stage 1 repick Intro with a non-zero carried cooldown for the bank seed",
            stage1IntroOk, $"stage={rt.SurvivalStage} phase={rt.Phase} repick={rt.SurvivalRepickPending} carry={carrySeed}:{carry1} carryCount={rt.SurvivalCarryCooldownCount} activeCarry=[{string.Join(",", rt.SurvivalCarryCooldowns.Select(p => p.Key + "=" + p.Value))}] cards={rt.BattleCards.Count}");
        if (!stage1IntroOk) { FinishSurvivalResumeV116SelfTest(); return; }

        SurvivalResumeV116StepToChooser(rt);
        var digestCho = SurvivalResumeV116Digest(rt);
        var pendingPick = new List<string> { carrySeed };
        var repickChooserOk = rt.Phase == LevelPhase.Chooser && rt.SurvivalStage == 1 &&
            rt.TimelineTick == 4250 && rt.SurvivalRepickPending && rt.SurvivalNextStageCounter == 0 &&
            rt.BattleCards.Count == 0 && rt.ResumeActionCount == actionsBeforeFade + 1 &&
            rt.ChooserPoolSeedIds.Contains(carrySeed, StringComparer.OrdinalIgnoreCase) &&
            pendingPick.Count <= rt.ChooserRequiredCount;
        SurvivalResumeV116Check("survival-resume: repick Intro runs the 4250 ms cutscene into the frozen Chooser (stage 1, bank emptied, repick pending, carry kept, carry seed still in the pool)",
            repickChooserOk, $"phase={rt.Phase} stage={rt.SurvivalStage} timeline={rt.TimelineTick} tick={rt.Tick} repick={rt.SurvivalRepickPending} cards={rt.BattleCards.Count} actions={rt.ResumeActionCount} carry={rt.SurvivalCarryCooldownFor(carrySeed)} pool=[{string.Join(",", rt.ChooserPoolSeedIds)}] required={rt.ChooserRequiredCount}");
        if (!repickChooserOk) { FinishSurvivalResumeV116SelfTest(); return; }

        var capCho = rt.TryCaptureMidlevelSnapshot(out var snapCho, out var capChoErr, pendingPick, string.Empty);
        var payloadCho = capCho ? LevelRuntime.SerializeMidlevelSnapshot(snapCho) : string.Empty;
        var parseCho = LevelRuntime.TryParseMidlevelSnapshot(payloadCho, out var roundCho, out var parseChoErr);
        var snapChoOk = capCho && parseCho && string.IsNullOrEmpty(capChoErr) && string.IsNullOrEmpty(parseChoErr) &&
            snapCho.Phase == nameof(LevelPhase.Chooser) && snapCho.TargetTick == rt.Tick &&
            snapCho.TimelineTick == 4250 && snapCho.SurvivalStage == 1 && snapCho.SurvivalNextStageCounter == 0 &&
            snapCho.ChooserSelection.SequenceEqual(pendingPick) && string.IsNullOrEmpty(snapCho.ChooserImitaterTargetId) &&
            snapCho.Actions.Count(a => a.Kind == "chooser") == 1 &&
            snapCho.Actions.Count(a => a.Kind == "survivalfade") == 1 &&
            roundCho.ChooserSelection.SequenceEqual(pendingPick) && roundCho.SurvivalStage == 1 &&
            roundCho.SurvivalNextStageCounter == 0 && roundCho.Actions.Count == snapCho.Actions.Count &&
            snapCho.Actions.Count == actionsBeforeFade + 1;
        SurvivalResumeV116Check("survival-resume: repick Chooser snapshot carries stage 1 / counter 0 plus the pending ChooserSelection and chooser+survivalfade journal; JSON round-trip preserves them",
            snapChoOk, $"capture={capCho} parse={parseCho} phase={snapCho.Phase} tick={snapCho.TargetTick} stage={snapCho.SurvivalStage} counter={snapCho.SurvivalNextStageCounter} selection=[{string.Join(",", snapCho.ChooserSelection)}] expected=[{string.Join(",", pendingPick)}] actions={snapCho.Actions.Count} err={capChoErr}/{parseChoErr}");
        if (!snapChoOk) { FinishSurvivalResumeV116SelfTest(); return; }

        var pick1 = SurvivalResumeV116Pick(rt, carrySeed);
        rt.ConfirmChooser(pick1);
        var cardCarryLive = rt.BattleCards.FirstOrDefault(c => string.Equals(c.SeedId, carrySeed, StringComparison.OrdinalIgnoreCase))?.CooldownTicks ?? -1;
        var confirmOk = rt.Phase == LevelPhase.LawnLay && !rt.SurvivalRepickPending &&
            rt.BattleCards.Count == pick1.Count &&
            rt.BattleCards.Select(c => c.SeedId).SequenceEqual(pick1, StringComparer.OrdinalIgnoreCase) &&
            pick1.Contains(carrySeed, StringComparer.OrdinalIgnoreCase) && cardCarryLive == carry1 &&
            rt.ResumeActionCount == actionsBeforeFade + 2;
        SurvivalResumeV116Check("survival-resume: confirming the repick chooser rebuilds the bank from the selection and applies the carried cooldown to the carried seed card",
            confirmOk, $"phase={rt.Phase} repick={rt.SurvivalRepickPending} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId + ":" + c.CooldownTicks))}] expectedCarry={carrySeed}:{carry1} pick=[{string.Join(",", pick1)}] actions={rt.ResumeActionCount}");
        if (!confirmOk) { FinishSurvivalResumeV116SelfTest(); return; }

        var reachedBattle1 = SurvivalResumeV116SeekBattle(rt);
        for (var i = 0; i < 20 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
        var digestB = SurvivalResumeV116Digest(rt);
        var stage1BattleOk = reachedBattle1 && rt.Phase == LevelPhase.Battle && rt.SurvivalStage == 1 && !rt.SurvivalRepickPending &&
            rt.BattleCards.Count == pick1.Count && rt.SurvivalCarryCooldownFor(carrySeed) == carry1 &&
            (endless || !rt.IsFinalSurvivalStage);
        SurvivalResumeV116Check("survival-resume: repick LawnLay/Ready reaches stage 1 Battle with the rebuilt bank and the carry table intact",
            stage1BattleOk, $"battle={reachedBattle1} phase={rt.Phase} stage={rt.SurvivalStage} tick={rt.Tick} battleTick={rt.BattleTick} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId + ":" + c.CooldownTicks))}] carry={rt.SurvivalCarryCooldownFor(carrySeed)} final={rt.IsFinalSurvivalStage}");
        if (!stage1BattleOk) { FinishSurvivalResumeV116SelfTest(); return; }

        var capB = rt.TryCaptureMidlevelSnapshot(out var snapB, out var capBErr);
        var payloadB = capB ? LevelRuntime.SerializeMidlevelSnapshot(snapB) : string.Empty;
        var parseB = LevelRuntime.TryParseMidlevelSnapshot(payloadB, out var roundB, out var parseBErr);
        var snapBOk = capB && parseB && string.IsNullOrEmpty(capBErr) && string.IsNullOrEmpty(parseBErr) &&
            snapB.Phase == nameof(LevelPhase.Battle) && snapB.SurvivalStage == 1 && snapB.SurvivalNextStageCounter == 0 &&
            snapB.TargetTick == rt.Tick && snapB.BattleTick == rt.BattleTick &&
            snapB.Actions.Count(a => a.Kind == "chooser") == 2 &&
            snapB.Actions.Count(a => a.Kind == "survivalfade") == 1 &&
            snapB.Actions.Count == actionsBeforeFade + 2 &&
            roundB.Actions.Count == snapB.Actions.Count && roundB.SurvivalStage == 1;
        SurvivalResumeV116Check("survival-resume: stage>0 Battle snapshot carries stage 1 / counter 0 and the two chooser + one survivalfade journal entries; JSON round-trip preserves them",
            snapBOk, $"capture={capB} parse={parseB} phase={snapB.Phase} stage={snapB.SurvivalStage} tick={snapB.TargetTick} battle={snapB.BattleTick} actions={snapB.Actions.Count} kinds=[{string.Join(",", snapB.Actions.Select(a => a.Kind))}] err={capBErr}/{parseBErr}");
        if (!snapBOk) { FinishSurvivalResumeV116SelfTest(); return; }

        // expected 20-tick continuation of the stage 1 Battle snapshot.
        for (var i = 0; i < 20 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
        var digestB20 = SurvivalResumeV116Digest(rt);
        var tickB20 = rt.Tick;

        // ---------- remaining stages up to the final stage (normal/hard), using the same fade + repick.
        var stageAdvances = 0;
        var stageLoopGuard = 0;
        var maxStageLoops = endless ? 1 : 20;
        while (!rt.IsFinalSurvivalStage && rt.Phase == LevelPhase.Battle && stageLoopGuard++ < maxStageLoops)
        {
            var stageBefore = rt.SurvivalStage;
            SurvivalResumeV116BeginStageClear(rt);
            var clearGuard = 0;
            while (rt.SurvivalStage == stageBefore && clearGuard++ < 1500) rt.Step();
            if (rt.SurvivalStage == stageBefore) break;
            stageAdvances++;
            SurvivalResumeV116StepToChooser(rt);
            if (rt.Phase == LevelPhase.Chooser)
            {
                var pickN = SurvivalResumeV116Pick(rt, carrySeed);
                rt.ConfirmChooser(pickN);
                if (rt.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant) rt.SeekTo(rt.BattleStartTick - 1);
                if (rt.Phase == LevelPhase.Battle) rt.Step();
            }
        }
        var finalOk = endless
            ? rt.Phase == LevelPhase.Battle && !rt.IsFinalSurvivalStage && stageAdvances == 1
            : rt.Phase == LevelPhase.Battle && rt.IsFinalSurvivalStage && stageAdvances >= 1 &&
              rt.SurvivalStage == (rt.SurvivalDefinition?.StagesToWin ?? 5) - 1;
        SurvivalResumeV116Check("survival-resume: repeated 500-tick clears + repick choosers walk the real stage counter to the " + (endless ? "endless stage (no final stage)" : "final stage"),
            finalOk, $"phase={rt.Phase} stage={rt.SurvivalStage} final={rt.IsFinalSurvivalStage} advances={stageAdvances} loops={stageLoopGuard} flags={rt.SurvivalFlagsCompleted} actions={rt.ResumeActionCount}");
        if (rt.Phase != LevelPhase.Battle) { FinishSurvivalResumeV116SelfTest(); return; }
        rt.Step();
        var digestF = SurvivalResumeV116Digest(rt);
        var capF = rt.TryCaptureMidlevelSnapshot(out var snapF, out var capFErr);
        var payloadF = capF ? LevelRuntime.SerializeMidlevelSnapshot(snapF) : string.Empty;
        var parseF = LevelRuntime.TryParseMidlevelSnapshot(payloadF, out var roundF, out var parseFErr);
        var expectedFades = 1 + stageAdvances;
        var expectedChoosers = 2 + stageAdvances;
        var snapFOk = capF && parseF && string.IsNullOrEmpty(capFErr) && string.IsNullOrEmpty(parseFErr) &&
            snapF.Phase == nameof(LevelPhase.Battle) && snapF.SurvivalStage == rt.SurvivalStage &&
            snapF.SurvivalNextStageCounter == 0 && snapF.TargetTick == rt.Tick &&
            snapF.Actions.Count(a => a.Kind == "survivalfade") == expectedFades &&
            snapF.Actions.Count(a => a.Kind == "chooser") == expectedChoosers &&
            roundF.Actions.Count == snapF.Actions.Count && roundF.SurvivalStage == snapF.SurvivalStage &&
            roundF.SurvivalNextStageCounter == 0;
        SurvivalResumeV116Check("survival-resume: " + (endless ? "endless stage 1" : "final stage " + rt.SurvivalStage) + " Battle snapshot carries stage / counter 0 and the full chooser+survivalfade journal (" + expectedChoosers + " chooser / " + expectedFades + " survivalfade entries)",
            snapFOk, $"capture={capF} parse={parseF} phase={snapF.Phase} stage={snapF.SurvivalStage} final={rt.IsFinalSurvivalStage} tick={snapF.TargetTick} actions={snapF.Actions.Count} kinds=[{string.Join(",", snapF.Actions.Select(a => a.Kind))}] err={capFErr}/{parseFErr}");
        if (!snapFOk) { FinishSurvivalResumeV116SelfTest(); return; }

        // ================= replays on freshly rebuilt runtimes =================
        // ---- replay 1: counter==1 checkpoint, then the full recorded continuation.
        RebuildActorsAndRuntime();
        var rtCp = _runtime!;
        rtCp.AutoDemo = false;
        var replayCp = rtCp.ReplayMidlevelSnapshot(roundCp, out var replayCpErr);
        var digestCpReplay = SurvivalResumeV116Digest(rtCp);
        SurvivalResumeV116Check("survival-resume: counter==1 checkpoint replays on a freshly rebuilt runtime to the same Battle tick/stage/counter/journal/RNG",
            replayCp && string.IsNullOrEmpty(replayCpErr) && rtCp.Phase == LevelPhase.Battle &&
            rtCp.SurvivalStage == 0 && rtCp.SurvivalNextStageCounter == 1 &&
            rtCp.Tick == snapCp.TargetTick && rtCp.BattleTick == snapCp.BattleTick &&
            rtCp.TimelineTick == snapCp.TimelineTick && rtCp.ResumeActionCount == roundCp.Actions.Count &&
            !rtCp.IsReplayingResume && digestCpReplay == digestCp,
            $"replayed={replayCp} err={replayCpErr} tick={rtCp.Tick}/{snapCp.TargetTick} stage={rtCp.SurvivalStage} counter={rtCp.SurvivalNextStageCounter} actions={rtCp.ResumeActionCount}/{roundCp.Actions.Count}\nexpected={digestCp}\nactual={digestCpReplay}");
        if (replayCp)
        {
            rtCp.Step();
            SurvivalResumeV116Check("survival-resume: one more tick on the replayed counter==1 runtime advances to stage 1 repick Intro identically to the original (carry table + RNG state)",
                SurvivalResumeV116Digest(rtCp) == digestStage1Intro,
                $"expected={digestStage1Intro}\nactual={SurvivalResumeV116Digest(rtCp)}");
            SurvivalResumeV116StepToChooser(rtCp);
            SurvivalResumeV116Check("survival-resume: the replayed runtime\u0027s repick Intro reaches the frozen Chooser identically (Tick/Timeline/stage/carry/RNG)",
                SurvivalResumeV116Digest(rtCp) == digestCho,
                $"phase={rtCp.Phase} stage={rtCp.SurvivalStage} timeline={rtCp.TimelineTick} tick={rtCp.Tick}\nexpected={digestCho}\nactual={SurvivalResumeV116Digest(rtCp)}");
            rtCp.ConfirmChooser(pick1);
            var cardCarryReplay = rtCp.BattleCards.FirstOrDefault(c => string.Equals(c.SeedId, carrySeed, StringComparison.OrdinalIgnoreCase))?.CooldownTicks ?? -1;
            SurvivalResumeV116Check("survival-resume: confirming after the counter==1 replay applies the same carried cooldown to the carried seed card",
                rtCp.Phase == LevelPhase.LawnLay && cardCarryReplay == carry1 &&
                rtCp.BattleCards.Select(c => c.SeedId).SequenceEqual(pick1, StringComparer.OrdinalIgnoreCase),
                $"phase={rtCp.Phase} cardCarry={cardCarryReplay}/{carry1} cards=[{string.Join(",", rtCp.BattleCards.Select(c => c.SeedId + ":" + c.CooldownTicks))}]");
            SurvivalResumeV116SeekBattle(rtCp);
            for (var i = 0; i < 20 && rtCp.Phase == LevelPhase.Battle; i++) rtCp.Step();
            SurvivalResumeV116Check("survival-resume: the counter==1 replay continued through the repick chooser reproduces the stage 1 Battle state (20 ticks) exactly",
                SurvivalResumeV116Digest(rtCp) == digestB,
                $"phase={rtCp.Phase} stage={rtCp.SurvivalStage} expected={digestB}\nactual={SurvivalResumeV116Digest(rtCp)}");
        }

        // ---- replay 2: repick Chooser snapshot (stage 1, carry + pending ChooserSelection).
        RebuildActorsAndRuntime();
        var rtCho = _runtime!;
        rtCho.AutoDemo = false;
        var replayCho = rtCho.ReplayMidlevelSnapshot(roundCho, out var replayChoErr);
        var digestChoReplay = SurvivalResumeV116Digest(rtCho);
        SurvivalResumeV116Check("survival-resume: repick Chooser snapshot replays to the same frozen Chooser (stage 1, timeline 4250, repick pending, carry table, Tick, journal, RNG) and restores ChooserSelection",
            replayCho && string.IsNullOrEmpty(replayChoErr) && rtCho.Phase == LevelPhase.Chooser &&
            rtCho.SurvivalStage == 1 && rtCho.SurvivalNextStageCounter == 0 && rtCho.SurvivalRepickPending &&
            rtCho.TimelineTick == 4250 && rtCho.Tick == snapCho.TargetTick &&
            rtCho.RestoredChooserSelection.SequenceEqual(pendingPick) &&
            string.IsNullOrEmpty(rtCho.RestoredChooserImitaterTargetId) &&
            rtCho.ResumeActionCount == roundCho.Actions.Count && !rtCho.IsReplayingResume &&
            rtCho.SurvivalCarryCooldownFor(carrySeed) == carry1 && digestChoReplay == digestCho,
            $"replayed={replayCho} err={replayChoErr} phase={rtCho.Phase} stage={rtCho.SurvivalStage} tick={rtCho.Tick}/{snapCho.TargetTick} timeline={rtCho.TimelineTick} selection=[{string.Join(",", rtCho.RestoredChooserSelection)}] expected=[{string.Join(",", pendingPick)}] carry={rtCho.SurvivalCarryCooldownFor(carrySeed)}/{carry1} actions={rtCho.ResumeActionCount}/{roundCho.Actions.Count}\nexpected={digestCho}\nactual={digestChoReplay}");
        if (replayCho)
        {
            rtCho.ConfirmChooser(pick1);
            var cardCarryCho = rtCho.BattleCards.FirstOrDefault(c => string.Equals(c.SeedId, carrySeed, StringComparison.OrdinalIgnoreCase))?.CooldownTicks ?? -1;
            SurvivalResumeV116Check("survival-resume: restored repick Chooser confirmed with the pick list rebuilds the bank and applies the carried cooldown (carry seed card == carry)",
                rtCho.Phase == LevelPhase.LawnLay && !rtCho.SurvivalRepickPending &&
                rtCho.BattleCards.Count == pick1.Count &&
                rtCho.BattleCards.Select(c => c.SeedId).SequenceEqual(pick1, StringComparer.OrdinalIgnoreCase) &&
                cardCarryCho == carry1 && rtCho.ResumeActionCount == roundCho.Actions.Count + 1,
                $"phase={rtCho.Phase} cards=[{string.Join(",", rtCho.BattleCards.Select(c => c.SeedId + ":" + c.CooldownTicks))}] cardCarry={cardCarryCho}/{carry1} actions={rtCho.ResumeActionCount}/{roundCho.Actions.Count + 1}");
            SurvivalResumeV116SeekBattle(rtCho);
            for (var i = 0; i < 20 && rtCho.Phase == LevelPhase.Battle; i++) rtCho.Step();
            SurvivalResumeV116Check("survival-resume: the restored repick Chooser continued to stage 1 Battle reproduces the captured stage 1 Battle state exactly",
                SurvivalResumeV116Digest(rtCho) == digestB,
                $"phase={rtCho.Phase} stage={rtCho.SurvivalStage} expected={digestB}\nactual={SurvivalResumeV116Digest(rtCho)}");
        }

        // ---- replay 3: stage>0 Battle snapshot + 20-tick continuation.
        RebuildActorsAndRuntime();
        var rtB = _runtime!;
        rtB.AutoDemo = false;
        var replayB = rtB.ReplayMidlevelSnapshot(roundB, out var replayBErr);
        var digestBReplay = SurvivalResumeV116Digest(rtB);
        SurvivalResumeV116Check("survival-resume: stage>0 Battle snapshot replays to the same stage 1 Battle tick (bank cards/cooldowns, carry table, journal, RNG)",
            replayB && string.IsNullOrEmpty(replayBErr) && rtB.Phase == LevelPhase.Battle &&
            rtB.SurvivalStage == 1 && rtB.SurvivalNextStageCounter == 0 &&
            rtB.Tick == snapB.TargetTick && rtB.BattleTick == snapB.BattleTick &&
            rtB.TimelineTick == snapB.TimelineTick && rtB.ResumeActionCount == roundB.Actions.Count &&
            !rtB.IsReplayingResume && digestBReplay == digestB,
            $"replayed={replayB} err={replayBErr} tick={rtB.Tick}/{snapB.TargetTick} stage={rtB.SurvivalStage} actions={rtB.ResumeActionCount}/{roundB.Actions.Count}\nexpected={digestB}\nactual={digestBReplay}");
        if (replayB)
        {
            for (var i = 0; i < 20 && rtB.Phase == LevelPhase.Battle; i++) rtB.Step();
            SurvivalResumeV116Check("survival-resume: 20-tick continuation of the replayed stage>0 Battle snapshot is bit-identical to the original (RNG/cards/carry)",
                rtB.Tick == tickB20 && SurvivalResumeV116Digest(rtB) == digestB20,
                $"tick={rtB.Tick}/{tickB20} expected={digestB20}\nactual={SurvivalResumeV116Digest(rtB)}");
        }

        // ---- replay 4: final-stage (or endless stage 1) Battle snapshot.
        RebuildActorsAndRuntime();
        var rtF = _runtime!;
        rtF.AutoDemo = false;
        var replayF = rtF.ReplayMidlevelSnapshot(roundF, out var replayFErr);
        var digestFReplay = SurvivalResumeV116Digest(rtF);
        SurvivalResumeV116Check("survival-resume: " + (endless ? "endless stage 1" : "final stage") + " snapshot replays to the same Battle state (stage " + snapF.SurvivalStage + ", final=" + rt.IsFinalSurvivalStage + ")",
            replayF && string.IsNullOrEmpty(replayFErr) && rtF.Phase == LevelPhase.Battle &&
            rtF.SurvivalStage == snapF.SurvivalStage && rtF.IsFinalSurvivalStage == rt.IsFinalSurvivalStage &&
            rtF.Tick == snapF.TargetTick && rtF.BattleTick == snapF.BattleTick &&
            rtF.ResumeActionCount == roundF.Actions.Count && !rtF.IsReplayingResume &&
            digestFReplay == digestF,
            $"replayed={replayF} err={replayFErr} tick={rtF.Tick}/{snapF.TargetTick} stage={rtF.SurvivalStage}/{snapF.SurvivalStage} final={rtF.IsFinalSurvivalStage} actions={rtF.ResumeActionCount}/{roundF.Actions.Count}\nexpected={digestF}\nactual={digestFReplay}");

        // ---- the replay guard rejects a captured-tick mismatch of SurvivalStage / counter.
        RebuildActorsAndRuntime();
        var rtBadStage = _runtime!;
        rtBadStage.AutoDemo = false;
        LevelRuntime.TryParseMidlevelSnapshot(payloadCp, out var badStageSnap, out _);
        badStageSnap.SurvivalStage = 3;
        var badStageReplayed = rtBadStage.ReplayMidlevelSnapshot(badStageSnap, out var badStageErr);
        SurvivalResumeV116Check("survival-resume: replay guard rejects a counter==1 snapshot whose SurvivalStage does not match the replayed stage (0/3)",
            !badStageReplayed && badStageErr.Contains("survival state mismatch", StringComparison.Ordinal),
            $"replayed={badStageReplayed} err={badStageErr}");

        RebuildActorsAndRuntime();
        var rtBadCounter = _runtime!;
        rtBadCounter.AutoDemo = false;
        LevelRuntime.TryParseMidlevelSnapshot(payloadCp, out var badCounterSnap, out _);
        badCounterSnap.SurvivalNextStageCounter = 2;
        var badCounterReplayed = rtBadCounter.ReplayMidlevelSnapshot(badCounterSnap, out var badCounterErr);
        SurvivalResumeV116Check("survival-resume: replay guard rejects a counter==1 snapshot whose SurvivalNextStageCounter does not match (1/2)",
            !badCounterReplayed && badCounterErr.Contains("survival state mismatch", StringComparison.Ordinal),
            $"replayed={badCounterReplayed} err={badCounterErr}");

        FinishSurvivalResumeV116SelfTest();
    }
}
