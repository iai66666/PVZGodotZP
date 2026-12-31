using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>v1.0.28 survival audit assertions. Runs at the end of the clean 1-1 selftest;
/// adds only pure/rule checks (plus a fresh headless actor host), never mutates the live runtime.</summary>
public partial class LevelScene
{
    /// <summary>Minimal simulated host for the v1.0.28 award-drop production assertion.</summary>
    private sealed class SurvivalSelfTestHost : IActorHost
    {
        public int Tick { get; private set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public bool HasLevelAwardDropped { get; set; }
        public List<(int Value, float X, float Y)> Suns { get; } = new();
        public SurvivalSelfTestHost(uint seed) { Rng = new Mt19937(seed); }
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) => Suns.Add((value, x, y));
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }

    /// <summary>v1.0.28 S01-S07/S11 regression assertions (pure/headless).</summary>
    private void RunSurvivalSelfTests()
    {
        // S01: MessageWidget::SetLabel BIG_MIDDLE duration 1500 vs BIG_MIDDLE_FAST 500.
        Check("v1.0.28 S01 MessageStyle BIG_MIDDLE=12 (BIG_MIDDLE_FAST=13) and 1500-tick duration",
            (int)BoardAdviceStyle.BigMiddle == 12 && (int)BoardAdviceStyle.BigMiddleFast == 13 &&
            LevelRuntime.BoardAdviceDurationForStyle(BoardAdviceStyle.BigMiddle) == 1500 &&
            LevelRuntime.BoardAdviceDurationForStyle(BoardAdviceStyle.BigMiddleFast) == 500 &&
            LevelRuntime.BoardAdviceDurationForStyle(BoardAdviceStyle.HintFast) == 500);

        // S03: Plant::UpdateProductionPlant 994-1000 HasLevelAwardDropped early return.
        var catalog = ActorCatalog.LoadEmbedded();
        var sunflower = catalog.Get("P_02");
        var twin = catalog.Get("P_42");
        if (sunflower is not null)
        {
            var host = new SurvivalSelfTestHost(20261230u);
            var actor = ActorSimulation.Spawn(catalog, sunflower, 0x5A02, 80f, 180f, 0, 0, aiEnabled: true, host: host);
            actor.StateTimer = 1;
            host.HasLevelAwardDropped = true;
            for (var i = 0; i < 40; i++)
                ActorSimulation.Step(actor, host);
            Check("v1.0.28 S03 sunflower pauses its production counter and emits no sun while HasLevelAwardDropped",
                actor.StateTimer == 1 && host.Suns.Count == 0);
            host.HasLevelAwardDropped = false;
            ActorSimulation.Step(actor, host);
            Check("v1.0.28 S03 sunflower resumes production the tick after HasLevelAwardDropped clears",
                host.Suns.Count == 1 && host.Suns[0].Value == 25 && actor.StateTimer >= 2350);
        }
        else
        {
            Check("v1.0.28 S03 sunflower P_02 exists in the actor catalog", false);
        }
        if (twin is not null)
        {
            var host = new SurvivalSelfTestHost(20261231u);
            var actor = ActorSimulation.Spawn(catalog, twin, 0x5A42, 120f, 180f, 1, 1, aiEnabled: true, host: host);
            actor.StateTimer = 1;
            host.HasLevelAwardDropped = true;
            for (var i = 0; i < 10; i++)
                ActorSimulation.Step(actor, host);
            var blocked = actor.StateTimer == 1 && host.Suns.Count == 0;
            host.HasLevelAwardDropped = false;
            ActorSimulation.Step(actor, host);
            Check("v1.0.28 S03 twin sunflower pauses under award-drop and then emits its two 25-sun coins",
                blocked && host.Suns.Count == 2 && host.Suns[0].Value == 25 && host.Suns[1].Value == 25);
        }
        else
        {
            Check("v1.0.28 S03 twin sunflower P_42 exists in the actor catalog", false);
        }

        // S07: Board::InitSurvivalStage 1300-1303 mWaveRowGotLawnMowered=-100 per stage only.
        var picker = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        picker.RecordMowerTriggered(2, 4);
        var pickRng = new Mt19937(20261230u);
        for (var i = 0; i < 9; i++)
            picker.Pick(pickRng, 6 + i, 20);
        var keepLast = new[] { picker.LastPicked(0), picker.LastPicked(2), picker.LastPicked(4) };
        var keepSecond = new[] { picker.SecondLastPicked(0), picker.SecondLastPicked(2), picker.SecondLastPicked(4) };
        var recentWeight = WaveRowPicker.RawWeightForWave(6, picker.MowerWave(2), false);
        picker.ResetMowerHistory();
        Check("v1.0.28 S07 ResetMowerHistory clears every mower wave to -100 (row weight 0.5 -> 1.0) and keeps last/second",
            recentWeight == 0.5f && picker.MowerWave(0) == -100 && picker.MowerWave(2) == -100 && picker.MowerWave(4) == -100 &&
            WaveRowPicker.RawWeightForWave(6, picker.MowerWave(2), false) == 1f &&
            picker.LastPicked(0) == keepLast[0] && picker.LastPicked(2) == keepLast[1] && picker.LastPicked(4) == keepLast[2] &&
            picker.SecondLastPicked(0) == keepSecond[0] && picker.SecondLastPicked(2) == keepSecond[1] &&
            picker.SecondLastPicked(4) == keepSecond[2]);

        // S06: Board::StartLevel 1690-1695 erases the old mid-level save when the NEXT stage
        // actually starts playing (LawnApp::StartPlaying -> StartLevel), AFTER the repick
        // Intro/Chooser/LawnLay/ReadySetPlant cutscene — not at InitSurvivalStage stage++.
        // v1.1.6 V116-save: the counter==1 TryToSaveGame slot must stay valid through the
        // repick cutscene and is cleared only on the first Battle frame of the next stage;
        // never while the Continue prompt waits or a resume replay is pending.
        Check("v1.1.6 V116-save survival resume slot: kept through repick Intro/Chooser/LawnLay/ReadySetPlant (stage N -> N+1), cleared only at next-stage Battle (1051 Board::StartLevel 1690-1695); prompt/pending suppress",
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.Intro, false, false) &&
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.Chooser, false, false) &&
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.LawnLay, false, false) &&
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.ReadySetPlant, false, false) &&
            SurvivalResumeSlotShouldClear(0, 1, LevelPhase.Battle, false, false) &&
            SurvivalResumeSlotShouldClear(1, 3, LevelPhase.Battle, false, false) &&
            !SurvivalResumeSlotShouldClear(1, 1, LevelPhase.Battle, false, false) &&
            !SurvivalResumeSlotShouldClear(2, 1, LevelPhase.Battle, false, false) &&
            !SurvivalResumeSlotShouldClear(0, 0, LevelPhase.Battle, false, false) &&
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.Battle, true, false) &&
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.Battle, false, true) &&
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.Won, false, false) &&
            !SurvivalResumeSlotShouldClear(0, 1, LevelPhase.Lost, false, false));

        // S05/S11: PARTICLE_GRAVE_STONE_RISE converted source data merged into particles.json.
        var hasGraveStoneRise = ParticleCatalog.TryGet(LevelRuntime.GraveStoneRiseParticleName, out var graveStoneRise);
        Check("v1.0.28 S05/S11 particle grave_stone_rise = source GraveStoneRise (effectId 20, IMAGE_DIRTSMALL 8 cels, 1 box emitter, 120t)",
            hasGraveStoneRise && graveStoneRise.EffectId == 20 && graveStoneRise.SourceName == "GraveStoneRise" &&
            graveStoneRise.Emitters.Count == 1 && graveStoneRise.Emitters[0].Image == "IMAGE_DIRTSMALL" &&
            graveStoneRise.Emitters[0].ImageCol == 0 && graveStoneRise.Emitters[0].ImageRow == 1 &&
            graveStoneRise.Emitters[0].ImageFrames == 8 && graveStoneRise.Emitters[0].EmitterTypeId == 1 &&
            graveStoneRise.Emitters[0].SystemDuration.Nodes.Count == 1 &&
            graveStoneRise.Emitters[0].SystemDuration.Nodes[0].Lo == 120f);

        // S15: SeedPacket::SetPacketType 1099-1137 initial packet refresh charge (all modes).
        // r130-purple P02: 1051's first branch includes `|| GetRefreshTime==5000`, so the
        // 8000 branch is unreachable for all eight shipped upgrades; Survival upgrades are 3500.
        Check("v1.0.28 S15 + v1.1.0 P02 SetPacketType initial refresh: 5000->3500, 3000->2000, survival upgrade 3500 (1051 literal), 750->0",
            LevelRuntime.InitialPacketCooldownTicks(false, "JALAPENO", 5000) == 3500 &&
            LevelRuntime.InitialPacketCooldownTicks(true, "JALAPENO", 5000) == 3500 &&
            LevelRuntime.InitialPacketCooldownTicks(false, "SQUASH", 3000) == 2000 &&
            LevelRuntime.InitialPacketCooldownTicks(true, "SQUASH", 3000) == 2000 &&
            LevelRuntime.InitialPacketCooldownTicks(false, "PEASHOOTER", 750) == 0 &&
            LevelRuntime.InitialPacketCooldownTicks(false, "GATLING_PEA", 5000) == 3500 &&
            LevelRuntime.InitialPacketCooldownTicks(true, "GATLING_PEA", 5000) == 3500 &&
            LevelRuntime.InitialPacketCooldownTicks(true, "PEASHOOTER", 750) == 0);

        // S14: Board::UpdateZombieSpawning 5420-5436 burst starting countdown.
        Check("v1.0.28 S14 huge-wave music burst: scheme1/day at warning-350=400, scheme2/night at warning-50=700",
            LevelRuntime.HugeWaveBurstTriggerCountdown(750, false) == 400 &&
            LevelRuntime.HugeWaveBurstTriggerCountdown(750, true) == 700 &&
            LevelRuntime.HugeWaveBurstTriggerCountdown(100, false) == 0 &&
            LevelRuntime.HugeWaveBurstTriggerCountdown(100, true) == 50);

        // S16: SeedChooserScreen::CheckSeedUpgrade 599-608 returns true immediately in survival.
        var survivalDefinition = new LevelDefinition
        {
            Index = 999,
            Survival = new LevelSurvivalDefinition { Enabled = true },
        };
        var normalDefinition = new LevelDefinition { Index = 999 };
        var survivalStartWarnings = SeedChooserAdvisor.EvaluateStartButtonWarnings(
            survivalDefinition, new[] { "GATLING_PEA" });
        var normalStartWarnings = SeedChooserAdvisor.EvaluateStartButtonWarnings(
            normalDefinition, new[] { "GATLING_PEA" });
        Check("v1.0.28 S16 survival chooser skips SEED_CHOOSER_UPGRADE_WARNING; non-survival still warns",
            !survivalStartWarnings.Any(d => d.Warning == SeedChooserStartWarning.Upgrade) &&
            normalStartWarnings.Any(d => d.Warning == SeedChooserStartWarning.Upgrade));

        // S20: OnStartButton 630-657 skips SUN/POOL warnings on a Survival repick chooser.
        var repSun = SeedChooserAdvisor.EvaluateStartButtonWarnings(survivalDefinition, new[] { "PEASHOOTER" });
        var repSunSkipped = SeedChooserAdvisor.EvaluateStartButtonWarnings(survivalDefinition, new[] { "PEASHOOTER" }, survivalRepick: true);
        Check("v1.0.28 S20 survival repick chooser skips SUN warning; stage-0 chooser keeps it",
            repSun.Any(d => d.Warning == SeedChooserStartWarning.Sun) &&
            !repSunSkipped.Any(d => d.Warning == SeedChooserStartWarning.Sun || d.Warning == SeedChooserStartWarning.Pool));

        // S21: Flyer warning consults living Cattail/Cactus (FlyProtectionCurrentlyPlanted 585-596).
        var flyerNoPlant = SeedChooserAdvisor.EvaluateStartButtonWarnings(survivalDefinition, new[] { "PEASHOOTER", "SUNFLOWER" },
            waveZombieIds: new[] { "BALLOON_ZOMBIE" });
        var flyerProtected = SeedChooserAdvisor.EvaluateStartButtonWarnings(survivalDefinition, new[] { "PEASHOOTER", "SUNFLOWER" },
            waveZombieIds: new[] { "BALLOON_ZOMBIE" }, plantedSeedIds: new[] { "CATTAIL" });
        Check("v1.0.28 S21 flyer warning shows without Cattail/Cactus but is suppressed by a planted one",
            flyerNoPlant.Any(d => d.Warning == SeedChooserStartWarning.Flyer) &&
            !flyerProtected.Any(d => d.Warning == SeedChooserStartWarning.Flyer));

        // S17: original NewOptionsDialog.cpp 349-353 restart dialog strings resolve from cn_shared.
        var s17Header = _loc.Text("RESTART_SURVIVAL_HEADER", string.Empty) ?? string.Empty;
        var s17Body = _loc.Text("RESTART_SURVIVAL_BODY", string.Empty) ?? string.Empty;
        var s17LevelHeader = _loc.Text("RESTART_LEVEL_HEADER", string.Empty) ?? string.Empty;
        Check("v1.0.28 S17 RESTART_SURVIVAL_HEADER/BODY are localized and distinct from RESTART_LEVEL_*",
            s17Header.Length > 0 && s17Body.Length > 0 && s17Header != s17LevelHeader);

        // S18: Board::GetCurrentPlantCost 9791-9799 accelerated pricing rule.
        Check("v1.0.28 S18 Survival Endless upgrade pricing +50 per planted same seed only in Endless upgrades",
            SurvivalEndlessPricing.GetCurrentPlantCost(250, true, true, 2) == 350 &&
            SurvivalEndlessPricing.GetCurrentPlantCost(250, true, true, 0) == 250 &&
            SurvivalEndlessPricing.GetCurrentPlantCost(250, true, false, 2) == 250 &&
            SurvivalEndlessPricing.GetCurrentPlantCost(100, false, true, 5) == 100);

        RunSurvivalV110SelfTests();
    }

    /// <summary>v1.1.0 survival round-2 assertions: S22 award rect centre, S19 sleep Zzz freeze /
    /// StartLevel 6..8 re-roll (pure headless actor states, no live runtime mutation).</summary>
    private void RunSurvivalV110SelfTests()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var zombieDef = catalog.Get("Z_01");
        if (zombieDef is not null)
        {
            var host = new SurvivalSelfTestHost(20261231u);
            var zombie = ActorSimulation.Spawn(catalog, zombieDef, 0x5A22, 300f, 150f, 1, 1, aiEnabled: true, host: host);
            // Source: (int)mX + (int)bodyLeft + (int)bodyWidth/2, (int)mY - (int)mAltitude +
            // (int)BodyTopOffset + (int)BodyHeight/2  ->  (300+36+21, 150+57) = (357,207).
            var plain = ZombieAwardGeometry.RectCenter(zombie);
            var baseX = (int)zombie.X;
            var baseY = (int)zombie.Y;
            // Spawn positions Y from the host row (GetRowY 80+100*row), so use the live state Y.
            var plainOk = plain.X == baseX + 36 + 21 && plain.Y == baseY + 57 &&
                (plain.X != baseX + 40 || plain.Y != baseY + 20);
            zombie.Altitude = 25f;
            zombie.BodyTopOffset = 17f; // PogoBreak mZombieRect.mY
            var lifted = ZombieAwardGeometry.RectCenter(zombie);
            var liftedOk = lifted.X == baseX + 57 && lifted.Y == baseY - 25 + 17 + 57;
            Check("v1.1.0 S22 award centre = GetZombieRect integer centre (mX+57,mY+57); altitude 25/bodyTop 17 -> mY+49",
                plainOk && liftedOk);
        }
        else
        {
            Check("v1.1.0 S22 Z_01 exists in the actor catalog", false);
        }

        var fumeDef = catalog.Get("P_11");
        if (fumeDef is not null)
        {
            var host = new SurvivalSelfTestHost(20261231u); // IsNight=false: day board, nocturnal sleeps
            var fume = ActorSimulation.Spawn(catalog, fumeDef, 0x5A11, 200f, 180f, 0, 0, aiEnabled: true, host: host);
            if (!fume.Sleeping) PlantSleepRules.SetSleeping(fume, true, host);
            var slept = fume.Sleeping && fume.SleepAnimationRateFps >= 6f && fume.SleepAnimationRateFps <= 8f;
            var rateBefore = fume.SleepAnimationRateFps;
            var freezeOk = PlantSleepRules.SetSleepReanimFrozen(fume, true) && fume.SleepReanimFrozen &&
                fume.SleepAnimationRateFps == rateBefore;
            var rng = new Mt19937(987654321u);
            var expected = 6f + (float)new Mt19937(987654321u).NextFloatRange(2.0);
            var unfreezeOk = PlantSleepRules.SetSleepReanimFrozen(fume, false, rng) && !fume.SleepReanimFrozen &&
                MathF.Abs(fume.SleepAnimationRateFps - expected) < 0.0001f &&
                fume.SleepAnimationRateFps >= 6f && fume.SleepAnimationRateFps <= 8f;
            Check("v1.1.0 S19 FreezeEffectsForCutscene REANIM_SLEEPING: freeze keeps rate, Zzz flag set; StartLevel one RandRangeFloat(6,8) draw",
                slept && freezeOk && unfreezeOk);

            var sunDef = catalog.Get("P_02");
            if (sunDef is not null)
            {
                var sun = ActorSimulation.Spawn(catalog, sunDef, 0x5A02, 80f, 180f, 0, 0, aiEnabled: true, host: host);
                var rng2 = new Mt19937(4242u);
                var hashBefore = rng2.StateHash();
                var sunTouched = PlantSleepRules.SetSleepReanimFrozen(sun, false, rng2);
                Check("v1.1.0 S19 non-sleeping plant is not a REANIM_SLEEPING target, consumes no RNG, sets no flag",
                    !sunTouched && rng2.StateHash() == hashBefore && !sun.SleepReanimFrozen);
            }
        }
        else
        {
            Check("v1.1.0 S19 P_11 fume-shroom exists in the actor catalog", false);
        }

        // v1.1.0 V110-81: Board::mOutOfMoneyCounter (1051 Board.cpp 5886-5889 decrements after
        // mAdvice->Update/UpdateTutorial in every non-paused Board::Update; SeedBank::Draw
        // 966-969 red while counter>0 && counter%20<10). SeedPacket::MouseDown 741 and
        // Board::TakeSunMoney 8699 set 70. Pure counter/tick sequence + live setter (no Step).
        {
            var counter = 70;
            var red = new bool[71];
            for (var i = 0; i < red.Length; i++)
            {
                red[i] = LevelRuntime.OutOfMoneyFlashOn(counter);
                counter = LevelRuntime.DecrementOutOfMoneyCounter(counter);
            }
            // c_i = 70 - i: 70 black, 69..60 red, 59..50 black, 49..40 red, 39..30 black,
            // 29..20 red, 19..10 black, 9..1 red, 0 black (counter>0 guard).
            var seqOk = !red[0] && red[1] && red[10] && !red[11] && red[20] == false && red[21] &&
                red[30] && !red[31] && red[40] == false && red[41] && red[50] && !red[51] &&
                red[60] == false && red[61] && red[69] && !red[70] && counter == 0 &&
                LevelRuntime.DecrementOutOfMoneyCounter(0) == 0;
            _runtime.SetOutOfMoneyCounter(70);
            var set70 = _runtime.OutOfMoneyCounter == 70 && !_runtime.OutOfMoneyFlashRed;
            _runtime.SetOutOfMoneyCounter(69);
            var set69 = _runtime.OutOfMoneyCounter == 69 && _runtime.OutOfMoneyFlashRed;
            _runtime.SetOutOfMoneyCounter(0);
            Check("v1.1.0 V110-81 mOutOfMoneyCounter: 70 set, per-Board-Update decrement, red iff >0 && %20<10 (70 black; 69..60 red; 59..50 black; ...; 0 black)",
                seqOk && set70 && set69 && _runtime.OutOfMoneyCounter == 0 && !_runtime.OutOfMoneyFlashRed);
        }

        RunSurvivalV113SelfTests();
    }
}
