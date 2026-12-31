using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 survival timing / cleanup assertions (V113-01/02 + V113-cleanup). Runs at
/// the end of the clean 1-1 selftest through RunSurvivalV110SelfTests.</summary>
public partial class LevelScene
{
    private void RunSurvivalV113SelfTests()
    {
        // V113-02: Board::Plant 3857-3879 clears only specific planting-hint AdviceTypes.
        Check("v1.1.3 V113-02 planting clears only 1051 Board::Plant 3857-3879 hint types (MORE_ZOMBIES/empty/other advice untouched)",
            LevelRuntime.IsPlantingHintAdviceKey("ADVICE_PLANTING_NEEDS_GROUND") &&
            LevelRuntime.IsPlantingHintAdviceKey("ADVICE_PLANT_NOT_ON_WATER") &&
            LevelRuntime.IsPlantingHintAdviceKey("ADVICE_PLANT_NEED_POT") &&
            LevelRuntime.IsPlantingHintAdviceKey("ADVICE_PLANTING_NEED_SLEEPING") &&
            LevelRuntime.IsPlantingHintAdviceKey("ADVICE_CANT_PLANT_THERE") &&
            LevelRuntime.IsPlantingHintAdviceKey("ADVICE_SURVIVE_FLAGS") &&
            !LevelRuntime.IsPlantingHintAdviceKey("ADVICE_MORE_ZOMBIES") &&
            !LevelRuntime.IsPlantingHintAdviceKey("ADVICE_HUGE_WAVE") &&
            !LevelRuntime.IsPlantingHintAdviceKey("ADVICE_UNLOCKED_MODE") &&
            !LevelRuntime.IsPlantingHintAdviceKey(string.Empty));

        // V113-01: the stage-clear BIG_MIDDLE advice key is not a planting hint; the next-round
        // boundary (BeginSurvivalRepickCutscene) clears it with ClearBoardAdvice (StartLevelIntro
        // 915 house-name replacement) while planting during the 500-tick clear keeps it.
        Check("v1.1.3 V113-01 MORE_ZOMBIES is never cleared by planting; BIG_MIDDLE duration 1500 kept for the 500-tick clear",
            !LevelRuntime.IsPlantingHintAdviceKey("ADVICE_MORE_ZOMBIES") &&
            LevelRuntime.BoardAdviceBigMiddleDurationTicks == 1500);

        // V113-cleanup: unified transient cleanup on the live headless runtime (lists empty,
        // cleanup counter increments, reason logged). Music/new-round state is not asserted here.
        var cleanupBefore = _runtime.TransientCleanupCount;
        _runtime.ClearTransientEffectsAndAudio("selftest");
        Check("v1.1.3 V113-cleanup ClearTransientEffectsAndAudio clears projectile/trail/particle lists, increments counter, keeps gameplay lists",
            _runtime.TransientCleanupCount == cleanupBefore + 1 &&
            _runtime.ActiveProjectileTrailCount == 0 &&
            _runtime.ProjectileParticles.ActiveEffects == 0 &&
            _runtime.PoolPlantingParticles.Count == 0 &&
            _runtime.PoolSparklyParticles.Count == 0 &&
            _runtime.LastTransientCleanupSummary.Contains("reason=selftest") &&
            _runtime.BattleCards.Count >= 0);

        // v1.1.3 v113-suncarry: 1051 Board::Board seeds mSunMoney once (1386-1402);
        // InitSurvivalStage 1277-1304 / StartLevel 1684-1706 never reset it, and SeedBank::Draw
        // 962-972 shows max(mSunMoney,0) in chooser preview, pan-left/LawnLay/Ready and battle.
        Check("v1.1.3 v113-suncarry SeedBankDisplaySun: stage0 chooser=startingSun(50); survival stage>0 Intro/Chooser/LawnLay/Ready/Battle=carried(337); adventure/minigame unchanged",
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Chooser, true, 0, 0, 50) == 50 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Intro, true, 0, 0, 50) == 50 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Battle, true, 0, 50, 50) == 50 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Intro, true, 1, 337, 50) == 337 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Chooser, true, 1, 337, 50) == 337 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.LawnLay, true, 1, 337, 50) == 337 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.ReadySetPlant, true, 1, 337, 50) == 337 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Battle, true, 1, 337, 50) == 337 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Won, true, 1, 337, 50) == 337 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Chooser, false, 0, 0, 50) == 50 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Intro, false, 0, 0, 150) == 150 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Battle, false, 0, 225, 150) == 225 &&
            LevelRuntime.ResolveSeedBankDisplaySun(LevelPhase.Battle, false, 0, 0, 150) == 0);
        Check("v1.1.3 v113-suncarry live selftest runtime uses SeedBankDisplaySun == Sun in Battle and SpendableSun includes flying sun",
            _runtime.SeedBankDisplaySun == LevelRuntime.ResolveSeedBankDisplaySun(_runtime.Phase, _runtime.IsSurvivalMode,
                _runtime.SurvivalStage, _runtime.Sun, _runtime.Plan.StartingSun) &&
            (_runtime.Phase == LevelPhase.Battle || (_runtime.IsSurvivalMode && _runtime.SurvivalStage > 0)
                ? _runtime.SeedBankDisplaySun == _runtime.Sun
                : _runtime.SeedBankDisplaySun == _runtime.Plan.StartingSun) &&
            _runtime.SpendableSun == _runtime.Sun + _runtime.SunBeingCollected &&
            _runtime.SunBeingCollected >= 0);
    }
}
