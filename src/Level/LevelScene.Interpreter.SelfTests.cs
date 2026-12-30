using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.1.0 G01-G03 interpreter selftests: non-Battle actor/AI gating (1051 Plant::Update
/// 2880-2902 / Zombie::Update 4198-4215) and MessageWidget/advice lifetime during the seed
/// chooser (1051 Board::Update 5879, MessageWidget::Update 174-192). Pure fake-host checks plus
/// one live-runtime Chooser-phase clock check that restores every saved value.</summary>
public partial class LevelScene
{
    private sealed class InterpreterSelfTestHost : IActorHost
    {
        public int Tick { get; private set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public bool BattlePhaseActive { get; set; } = true;
        public bool IsWallnutBowlingLevel { get; set; }
        public InterpreterSelfTestHost(uint seed) { Rng = new Mt19937(seed); }
        public float GetRowY(int row) => 50f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }

    private static object? InterpreterGetProperty(object target, string name) =>
        target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(target);

    private static void InterpreterSetBacking(object target, string propertyName, object? value)
    {
        var field = target.GetType().GetField("<" + propertyName + ">k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (field is not null)
            field.SetValue(target, value);
    }

    /// <summary>v1.1.0 G01: pure ActorSimulation.Step phase-gate checks.</summary>
    private void RunInterpreterActorPhaseSelfTests()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var sunflowerDef = catalog.Plants.FirstOrDefault(d => d.HasComponent("sunProducer"));
        var shooterDef = catalog.Plants.FirstOrDefault(d => d.LegacyIndex == 0 || d.LegacyId == "PEASHOOTER");
        var cattailDef = catalog.Plants.FirstOrDefault(d => d.LegacyId == "CATTAIL");
        var zombieDef = catalog.Zombies.FirstOrDefault(d => d.LegacyId == "ZOMBIE" &&
            d.LegacyIndex != 0x19);
        var bossDef = catalog.Zombies.FirstOrDefault(d => d.LegacyIndex == 0x19 || d.LegacyId == "BOSS");

        // 1) non-Battle: sunflower production counter and age freeze; Battle control resumes.
        if (sunflowerDef is not null)
        {
            var host = new InterpreterSelfTestHost(0x1301u) { BattlePhaseActive = false };
            var sunflower = ActorSimulation.Spawn(catalog, sunflowerDef, 0x130101, 80f, 150f, 1, 0,
                aiEnabled: true, host: host);
            var timer0 = sunflower.StateTimer;
            for (var i = 0; i < 8; i++)
                ActorSimulation.Step(sunflower, host);
            var frozen = sunflower.StateTimer == timer0 && sunflower.AgeTicks == 0;
            host.BattlePhaseActive = true;
            ActorSimulation.Step(sunflower, host);
            Check("v1.1.0 G01 1051 Plant::Update 2880-2902: on-board sunflower does not tick its production/AI outside SCENE_PLAYING (BattlePhaseActive=false); Battle control advances it",
                frozen && sunflower.StateTimer == timer0 - 1 && sunflower.AgeTicks == 1);
            GD.Print($"V130 G01 sunflower frozenTimer={timer0}->{timer0} frozenAge=0 controlTimer={sunflower.StateTimer} controlAge={sunflower.AgeTicks}");
        }
        else
        {
            Check("v1.1.0 G01 sunflower definition exists", false);
        }

        // 2) non-Battle: shooter (and Cattail) launch counters freeze; Battle control resumes.
        if (shooterDef is not null)
        {
            var host = new InterpreterSelfTestHost(0x1302u) { BattlePhaseActive = false };
            var shooter = ActorSimulation.Spawn(catalog, shooterDef, 0x130201, 80f, 250f, 2, 0,
                aiEnabled: true, host: host);
            var cd0 = shooter.AttackCooldown;
            for (var i = 0; i < 10; i++)
                ActorSimulation.Step(shooter, host);
            var frozen = shooter.AttackCooldown == cd0 && shooter.AgeTicks == 0;
            host.BattlePhaseActive = true;
            ActorSimulation.Step(shooter, host);
            Check("v1.1.0 G01 1051 Plant::Update 2880-2902: shooter/peashooter launch counter does not decrement in the intro/chooser preview; Battle control decrements it",
                frozen && shooter.AttackCooldown == cd0 - 1 && shooter.AgeTicks == 1);
            GD.Print($"V130 G01 peashooter frozenCooldown={cd0}->{cd0} controlCooldown={shooter.AttackCooldown}");
        }
        else
        {
            Check("v1.1.0 G01 shooter definition exists", false);
        }
        if (cattailDef is not null)
        {
            var host = new InterpreterSelfTestHost(0x1303u) { BattlePhaseActive = false };
            var cattail = ActorSimulation.Spawn(catalog, cattailDef, 0x130301, 120f, 320f, 3, 0,
                aiEnabled: true, host: host);
            var cd0 = cattail.AttackCooldown;
            for (var i = 0; i < 10; i++)
                ActorSimulation.Step(cattail, host);
            Check("v1.1.0 G01 Cattail launch/shoot counter and age stay frozen while BattlePhaseActive=false (no firing in preview)",
                cattail.AttackCooldown == cd0 && cattail.AgeTicks == 0 && !cattail.ShotActive);
            GD.Print($"V130 G01 cattail frozenCooldown={cd0}->{cattail.AttackCooldown} age={cattail.AgeTicks} shotActive={cattail.ShotActive}");
        }
        else
        {
            Check("v1.1.0 G01 CATTAIL actor definition exists", false);
        }

        // 3) non-Battle: on-board non-boss zombie freezes; Battle control resumes.
        if (zombieDef is not null)
        {
            var host = new InterpreterSelfTestHost(0x1304u) { BattlePhaseActive = false };
            var zombie = ActorSimulation.Spawn(catalog, zombieDef, 0x130401, 500f, 250f, 2, 0,
                aiEnabled: true, host: host);
            for (var i = 0; i < 8; i++)
                ActorSimulation.Step(zombie, host);
            var frozen = zombie.AgeTicks == 0;
            host.BattlePhaseActive = true;
            ActorSimulation.Step(zombie, host);
            Check("v1.1.0 G01 1051 Zombie::Update 4198-4215: on-board non-boss zombie does not tick (walk/eat/counters) outside SCENE_PLAYING; Battle control advances Age",
                frozen && zombie.AgeTicks == 1);
            GD.Print($"V130 G01 zombie frozenAge=0 controlAge={zombie.AgeTicks}");
        }
        else
        {
            Check("v1.1.0 G01 zombie definition exists", false);
        }

        // 4) 1051 exceptions: intro Boss zombie still updates; Wall-nut Bowling on-board plants
        // still update in the LEVEL_INTRO scene.
        if (bossDef is not null)
        {
            var host = new InterpreterSelfTestHost(0x1305u) { BattlePhaseActive = false };
            var boss = ActorSimulation.Spawn(catalog, bossDef, 0x130501, 500f, 250f, 2, 0,
                aiEnabled: true, host: host);
            ActorSimulation.Step(boss, host);
            Check("v1.1.0 G01 1051 Zombie::Update 4204-4207 intro Boss exception: Boss still ticks with BattlePhaseActive=false",
                boss.AgeTicks == 1);
        }
        else
        {
            Check("v1.1.0 G01 Boss zombie definition exists", false);
        }
        if (sunflowerDef is not null)
        {
            var host = new InterpreterSelfTestHost(0x1306u)
            {
                BattlePhaseActive = false,
                IsWallnutBowlingLevel = true,
            };
            var sunflower = ActorSimulation.Spawn(catalog, sunflowerDef, 0x130601, 80f, 150f, 1, 0,
                aiEnabled: true, host: host);
            var timer0 = sunflower.StateTimer;
            ActorSimulation.Step(sunflower, host);
            Check("v1.1.0 G01 1051 Plant::Update 2883-2884 Wall-nut Bowling intro exception: on-board plants still tick when the host reports that level",
                sunflower.AgeTicks == 1 && sunflower.StateTimer == timer0 - 1);
        }
    }

    /// <summary>v1.1.0 G02/G03: MessageWidget/advice lifetime while the seed chooser is open and
    /// proof that the same Step does not advance gameplay (no sun/coin/projectile/cooldown/Tick).
    /// Saves and restores the live runtime's phase and board-advice fields.</summary>
    private void RunInterpreterAdviceSelfTests()
    {
        if (_runtime is null)
        {
            Check("v1.1.0 G02 live runtime available for chooser advice test", false);
            return;
        }
        var originalPhase = _runtime.Phase;
        var saved = new (string Name, object? Value)[]
        {
            ("BoardAdviceKey", _runtime.BoardAdviceKey),
            ("BoardAdviceText", _runtime.BoardAdviceText),
            ("BoardAdviceTicksRemaining", _runtime.BoardAdviceTicksRemaining),
            ("BoardAdviceSticky", _runtime.BoardAdviceSticky),
            ("BoardAdviceTallUnlock", _runtime.BoardAdviceTallUnlock),
            ("BoardAdviceSlotMachine", _runtime.BoardAdviceSlotMachine),
            ("BoardAdviceBigMiddleFast", _runtime.BoardAdviceBigMiddleFast),
            ("BoardAdviceBigMiddle", _runtime.BoardAdviceBigMiddle),
            ("BoardAdviceShownCount", _runtime.BoardAdviceShownCount),
        };
        var styleField = typeof(LevelRuntime).GetField("_boardAdviceStyle", BindingFlags.Instance | BindingFlags.NonPublic);
        var originalStyle = styleField?.GetValue(_runtime);
        try
        {
            var tick0 = _runtime.Tick;
            var timeline0 = _runtime.TimelineTick;
            var battleTick0 = _runtime.BattleTick;
            var suns0 = _runtime.Suns.Count;
            var coins0 = _runtime.Coins.Count;
            var projectiles0 = _runtime.Projectiles.Count;
            var cooldowns0 = _runtime.BattleCards.Select(c => c.CooldownTicks).ToArray();
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Chooser);
            _runtime.ShowBoardAdvice("ADVICE_TEST_HINT_FAST");
            var shown500 = _runtime.BoardAdviceTicksRemaining;
            for (var i = 0; i < 499; i++)
                _runtime.Step();
            var at499 = _runtime.BoardAdviceTicksRemaining == 1 &&
                        _runtime.BoardAdviceKey == "ADVICE_TEST_HINT_FAST";
            _runtime.Step();
            var expired500 = _runtime.BoardAdviceTicksRemaining == 0 &&
                             _runtime.BoardAdviceKey.Length == 0 &&
                             _runtime.BoardAdviceText.Length == 0 &&
                             !_runtime.BoardAdviceBigMiddle && !_runtime.BoardAdviceTallUnlock &&
                             !_runtime.BoardAdviceSlotMachine;
            Check("v1.1.0 G02 1051 Board::Update 5879 / MessageWidget::Update 174-192: HINT_FAST advice ticks once per 100 Hz Step while Phase==Chooser and expires at exactly 500 ticks (remaining 1 after 499, cleared on 500)",
                shown500 == 500 && at499 && expired500);
            GD.Print($"V130 G02 chooser HINT_FAST start={shown500} after499={1} after500={_runtime.BoardAdviceTicksRemaining} keyEmpty={_runtime.BoardAdviceKey.Length == 0}");

            var chooserGameplayFrozen = _runtime.Tick == tick0 && _runtime.TimelineTick == timeline0 &&
                _runtime.BattleTick == battleTick0 && _runtime.Suns.Count == suns0 &&
                _runtime.Coins.Count == coins0 && _runtime.Projectiles.Count == projectiles0 &&
                _runtime.BattleCards.Select(c => c.CooldownTicks).SequenceEqual(cooldowns0) &&
                _runtime.Phase == LevelPhase.Chooser;
            Check("v1.1.0 G02/G03 Phase==Chooser Step ticks only advice/preview/presentation: Tick, TimelineTick, BattleTick, suns, coins, projectiles and card cooldowns stay identical across 500 Steps",
                chooserGameplayFrozen);
            GD.Print($"V130 G03 chooserNoGameplay tick {tick0}->{_runtime.Tick} timeline {timeline0}->{_runtime.TimelineTick} battle {battleTick0}->{_runtime.BattleTick} suns {suns0}->{_runtime.Suns.Count} coins {coins0}->{_runtime.Coins.Count} projectiles {projectiles0}->{_runtime.Projectiles.Count} phase={_runtime.Phase}");

            // 1051 MessageWidget::SetLabel durations: BIG_MIDDLE=1500, SLOT_MACHINE=750, HINT_TALL_FAST=500.
            _runtime.ShowBoardAdviceBigMiddle("ADVICE_TEST_BIG_MIDDLE", "test 1500");
            _runtime.Step();
            var bigAfter1 = _runtime.BoardAdviceTicksRemaining;
            for (var i = 0; i < 1498; i++)
                _runtime.Step();
            var bigAt1499 = _runtime.BoardAdviceTicksRemaining == 1 && _runtime.BoardAdviceBigMiddle;
            _runtime.Step();
            Check("v1.1.0 G02 BIG_MIDDLE advice (1500 ticks) expires during the Chooser and clears at tick 1500",
                bigAfter1 == 1499 && bigAt1499 && _runtime.BoardAdviceTicksRemaining == 0 &&
                _runtime.BoardAdviceKey.Length == 0 && !_runtime.BoardAdviceBigMiddle);
            _runtime.ShowSlotMachineAdvice("ADVICE_TEST_SLOT");
            _runtime.Step();
            var slotAfter1 = _runtime.BoardAdviceTicksRemaining;
            for (var i = 0; i < 748; i++)
                _runtime.Step();
            var slotAt749 = _runtime.BoardAdviceTicksRemaining == 1 && _runtime.BoardAdviceSlotMachine;
            _runtime.Step();
            Check("v1.1.0 G02 SLOT_MACHINE advice (750 ticks) expires during the Chooser and clears at tick 750",
                slotAfter1 == 749 && slotAt749 && _runtime.BoardAdviceTicksRemaining == 0 &&
                !_runtime.BoardAdviceSlotMachine);
            _runtime.ShowBoardAdviceTallFast("ADVICE_TEST_TALL_FAST");
            _runtime.Step();
            var tallAfter1 = _runtime.BoardAdviceTicksRemaining;
            Check("v1.1.0 G02 HINT_TALL_FAST advice (500 ticks) decrements during the Chooser",
                tallAfter1 == 499);
            _runtime.ClearBoardAdvice();

            // STAY styles: 1051 mDuration=10000 never decrements (MessageWidget::Update 180).
            _runtime.ShowBoardAdvice("ADVICE_TEST_STAY", sticky: true);
            for (var i = 0; i < 5; i++)
                _runtime.Step();
            Check("v1.1.0 G02 STAY advice (1051 mDuration==10000) never decrements and remains displayed during the Chooser",
                _runtime.BoardAdviceSticky && _runtime.BoardAdviceTicksRemaining > 5 &&
                _runtime.BoardAdviceKey == "ADVICE_TEST_STAY");
            GD.Print($"V130 G02 stays sticky remaining={_runtime.BoardAdviceTicksRemaining} key={_runtime.BoardAdviceKey}");
        }
        finally
        {
            InterpreterSetBacking(_runtime, "Phase", originalPhase);
            foreach (var (name, value) in saved)
                InterpreterSetBacking(_runtime, name, value);
            styleField?.SetValue(_runtime, originalStyle);
        }
    }

    /// <summary>v1.1.0 G04: 1051 Board::Update 5858-5864 paused branch (only mChallenge->Update
    /// runs; mAdvice/EffectSystem/UpdateGame are skipped). LevelScene.AdvanceRuntime must route
    /// a paused frame to AdvancePaused only, leaving the board clock and advice untouched.</summary>
    private void RunInterpreterPauseSelfTests()
    {
        if (_runtime is null)
        {
            Check("v1.1.0 G04 live runtime available for pause test", false);
            return;
        }
        var pausedField = typeof(LevelScene).GetField("_paused", BindingFlags.Instance | BindingFlags.NonPublic);
        var advanceRuntime = typeof(LevelScene).GetMethod("AdvanceRuntime", BindingFlags.Instance | BindingFlags.NonPublic);
        if (pausedField is null || advanceRuntime is null)
        {
            Check("v1.1.0 G04 pause hooks found", false);
            return;
        }
        var originalPaused = (bool)(pausedField.GetValue(this) ?? false);
        var saved = new (string Name, object? Value)[]
        {
            ("BoardAdviceKey", _runtime.BoardAdviceKey),
            ("BoardAdviceText", _runtime.BoardAdviceText),
            ("BoardAdviceTicksRemaining", _runtime.BoardAdviceTicksRemaining),
            ("BoardAdviceSticky", _runtime.BoardAdviceSticky),
            ("BoardAdviceTallUnlock", _runtime.BoardAdviceTallUnlock),
            ("BoardAdviceSlotMachine", _runtime.BoardAdviceSlotMachine),
            ("BoardAdviceBigMiddleFast", _runtime.BoardAdviceBigMiddleFast),
            ("BoardAdviceBigMiddle", _runtime.BoardAdviceBigMiddle),
            ("BoardAdviceShownCount", _runtime.BoardAdviceShownCount),
        };
        var styleField = typeof(LevelRuntime).GetField("_boardAdviceStyle", BindingFlags.Instance | BindingFlags.NonPublic);
        var originalStyle = styleField?.GetValue(_runtime);
        try
        {
            _runtime.ShowBoardAdvice("ADVICE_TEST_PAUSED");
            var remaining0 = _runtime.BoardAdviceTicksRemaining;
            var tick0 = _runtime.Tick; var battle0 = _runtime.BattleTick; var sim0 = _runtime.SimulationClockTick;
            var phase0 = _runtime.Phase;
            var suns0 = _runtime.Suns.Count; var coins0 = _runtime.Coins.Count; var projectiles0 = _runtime.Projectiles.Count;
            var cooldowns0 = _runtime.BattleCards.Select(c => c.CooldownTicks).ToArray();
            pausedField.SetValue(this, true);
            for (var i = 0; i < 10; i++)
                advanceRuntime.Invoke(this, new object[] { 0.2 });
            var held = _runtime.BoardAdviceTicksRemaining == remaining0 &&
                        _runtime.BoardAdviceKey == "ADVICE_TEST_PAUSED" &&
                        _runtime.Tick == tick0 && _runtime.BattleTick == battle0 &&
                        _runtime.SimulationClockTick == sim0 && _runtime.Phase == phase0 &&
                        _runtime.Suns.Count == suns0 && _runtime.Coins.Count == coins0 &&
                        _runtime.Projectiles.Count == projectiles0 &&
                        _runtime.BattleCards.Select(c => c.CooldownTicks).SequenceEqual(cooldowns0);
            Check("v1.1.0 G04 1051 Board::Update 5858-5864 paused branch: while paused AdvanceRuntime runs only AdvancePaused (stormy); advice, Tick/Timeline/BattleTick/SimClock, suns, coins, projectiles and card cooldowns do not advance",
                held);
            GD.Print($"V130 G04 paused adviceRemaining={_runtime.BoardAdviceTicksRemaining} tick {tick0}->{_runtime.Tick} battleTick {battle0}->{_runtime.BattleTick} simClock {sim0}->{_runtime.SimulationClockTick} suns {suns0}->{_runtime.Suns.Count} coins {coins0}->{_runtime.Coins.Count} projectiles {projectiles0}->{_runtime.Projectiles.Count}");
        }
        finally
        {
            pausedField.SetValue(this, originalPaused);
            foreach (var (name, value) in saved)
                InterpreterSetBacking(_runtime, name, value);
            styleField?.SetValue(_runtime, originalStyle);
        }
    }

    /// <summary>v1.1.0 G06/G07: 1051 Board::Update outer UpdateGameObjects progress in the
    /// non-Battle scenes — Projectile::Update 930-936 pre-gate mProjectileAge++ (age only, no
    /// motion), LawnMower::Update 161-171 MOWER_SQUISHED in Chooser/Intro and SCENE_AWARD, and
    /// UpdateTutorial (Board::Update 5880) in SCENE_AWARD (Phase.Won). Uses the live 1-1 runtime
    /// with a spawned real projectile and saves/restores every mutated value and list.</summary>
    private void RunInterpreterAwardPhaseSelfTests()
    {
        if (_runtime is null)
        {
            Check("v1.1.0 G06/G07 live runtime available", false);
            return;
        }
        var rtType = typeof(LevelRuntime);
        var phase0 = _runtime.Phase;
        var awardTicks0 = _runtime.AwardScreenTicks;
        var saved = new (string Name, object? Value)[]
        {
            ("BoardAdviceKey", _runtime.BoardAdviceKey),
            ("BoardAdviceText", _runtime.BoardAdviceText),
            ("BoardAdviceTicksRemaining", _runtime.BoardAdviceTicksRemaining),
            ("BoardAdviceSticky", _runtime.BoardAdviceSticky),
            ("BoardAdviceTallUnlock", _runtime.BoardAdviceTallUnlock),
            ("BoardAdviceSlotMachine", _runtime.BoardAdviceSlotMachine),
            ("BoardAdviceBigMiddleFast", _runtime.BoardAdviceBigMiddleFast),
            ("BoardAdviceBigMiddle", _runtime.BoardAdviceBigMiddle),
            ("BoardAdviceShownCount", _runtime.BoardAdviceShownCount),
        };
        var styleField = rtType.GetField("_boardAdviceStyle", BindingFlags.Instance | BindingFlags.NonPublic);
        var originalStyle = styleField?.GetValue(_runtime);
        object? Field(string name) => rtType.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_runtime);
        void SetField(string name, object? value) => rtType.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_runtime, value);
        var tutorialStarted0 = Field("_tutorialStarted");
        var tutorialTimer0 = Field("_tutorialTimer");
        var tutorialState0 = Field("_tutorialState");
        var coins = rtType.GetField("_coins", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_runtime) as System.Collections.IList;
        var savedCoins = new List<object>();
        if (coins is not null)
            foreach (var coin in coins) savedCoins.Add(coin);
        var projectiles = rtType.GetField("_projectiles", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_runtime) as System.Collections.IList;
        var projectileRequests = rtType.GetField("_projectileRequests", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_runtime) as System.Collections.IList;
        var proyectoCount0 = projectiles?.Count ?? 0;
        var requestCount0 = projectileRequests?.Count ?? 0;
        var mowers = rtType.GetField("_mowers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_runtime) as System.Collections.IDictionary;
        MowerRuntime? mower = null;
        if (mowers is not null)
            foreach (var value in mowers.Values) { mower = value as MowerRuntime; break; }
        var mowerPhase0 = mower?.Phase ?? MowerPhase.Hidden;
        var mowerTicks0 = mower?.SquishedTicks ?? 0;
        try
        {
            // Make the Award test side-effect free: no live coins may be scored in Won.
            coins?.Clear();
            SetField("_tutorialStarted", false);

            // A) MOWER_SQUISHED in a non-Battle phase (Chooser): one decrement per Step.
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Chooser);
            if (mower is not null)
            {
                mower.Phase = MowerPhase.Squished;
                mower.SquishedTicks = 2;
                _runtime.Step();
                var afterOne = mower.Phase == MowerPhase.Squished && mower.SquishedTicks == 1;
                _runtime.Step();
                var afterTwo = mower.Phase == MowerPhase.Finished && mower.SquishedTicks <= 0;
                Check("v1.1.0 G06 1051 LawnMower::Update 161-171: MOWER_SQUISHED decrements once per 100 Hz Step while Phase==Chooser (non-Battle) and reaches Die/Finished at 0",
                    afterOne && afterTwo);
                GD.Print($"V130 G06 mower chooser squish after1 left={1} phase1=Squished after2 phase={mower.Phase} ticks={mower.SquishedTicks}");
                // ... and in Phase.Won (SCENE_AWARD) with the same one-per-Step cadence.
                mower.Phase = MowerPhase.Squished;
                mower.SquishedTicks = 2;
                InterpreterSetBacking(_runtime, "Phase", LevelPhase.Won);
                _runtime.Step();
                var wonAfterOne = mower.Phase == MowerPhase.Squished && mower.SquishedTicks == 1;
                _runtime.Step();
                Check("v1.1.0 G06 1051 LawnMower::Update 161-171: MOWER_SQUISHED also ticks in Phase.Won (SCENE_AWARD Board::Update) and finishes at 0",
                    wonAfterOne && mower.Phase == MowerPhase.Finished);
                InterpreterSetBacking(_runtime, "Phase", LevelPhase.Chooser);
            }
            else
            {
                Check("v1.1.0 G06 live 1-1 runtime has mowers for squish test", false);
            }

            // B) Projectile::Update 930-936 age++ before the scene gate (Chooser + Won), X frozen.
            var defs = ActorCatalog.LoadEmbedded().ProjectileDefinitions;
            var def = defs.FirstOrDefault(p => p.Motion != ProjectileMotionKind.Lobbed) ?? defs.FirstOrDefault();
            if (def is not null && projectiles is not null)
            {
                _runtime.SpawnProjectile(new ActorProjectileRequest(0, def.Id, 120f, 200f, 2, 0.25f, 20, Definition: def));
                var projectile = projectiles.Count > proyectoCount0 ? projectiles[projectiles.Count - 1] as BattleProjectile : null;
                if (projectile is not null)
                {
                    var age0 = projectile.AgeTicks;
                    var x0 = projectile.X;
                    for (var i = 0; i < 5; i++) _runtime.Step();
                    var chooserDelta = projectile.AgeTicks - age0;
                    var xUnchangedChooser = Math.Abs(projectile.X - x0) < 1e-6f;
                    InterpreterSetBacking(_runtime, "Phase", LevelPhase.Won);
                    var age1 = projectile.AgeTicks;
                    for (var i = 0; i < 3; i++) _runtime.Step();
                    var wonDelta = projectile.AgeTicks - age1;
                    var xUnchangedWon = Math.Abs(projectile.X - x0) < 1e-6f;
                    Check("v1.1.0 G06 1051 Projectile::Update 930-936: mProjectileAge advances once per Step in Chooser (+5) and Phase.Won (+3) while X stays frozen (no motion/collision)",
                        chooserDelta == 5 && wonDelta == 3 && xUnchangedChooser && xUnchangedWon);
                    GD.Print($"V130 G06 projectile age chooser +{chooserDelta} won +{wonDelta} xUnchanged={xUnchangedChooser && xUnchangedWon} ageNow={projectile.AgeTicks}");
                }
                else
                {
                    Check("v1.1.0 G06 spawned real projectile visible in _projectiles", false);
                }
            }
            else
            {
                Check("v1.1.0 G06 projectile definition available", false);
            }

            // C) UpdateTutorial (Board::Update 5880) in SCENE_AWARD: timer continues, nothing starts.
            var tutorialEnabled = _runtime.TutorialEnabled;
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Won);
            SetField("_tutorialStarted", true);
            SetField("_tutorialTimer", 3);
            SetField("_tutorialState", 0);
            for (var i = 0; i < 3; i++) _runtime.Step();
            Check("v1.1.0 G07 1051 Board::Update 5880 UpdateTutorial in SCENE_AWARD: started level-1 tutorial timer 3 -> 0 over 3 Phase.Won Steps (state 0 / no new advice)",
                tutorialEnabled && _runtime.TutorialTimer == 0 && _runtime.Phase == LevelPhase.Won && _runtime.TutorialStarted);
            GD.Print($"V130 G07 tutorial in Won enabled={tutorialEnabled} timer3->{_runtime.TutorialTimer} started={_runtime.TutorialStarted} phase={_runtime.Phase} awardTicks={_runtime.AwardScreenTicks}");
        }
        finally
        {
            InterpreterSetBacking(_runtime, "Phase", phase0);
            InterpreterSetBacking(_runtime, "AwardScreenTicks", awardTicks0);
            foreach (var (name, value) in saved)
                InterpreterSetBacking(_runtime, name, value);
            styleField?.SetValue(_runtime, originalStyle);
            SetField("_tutorialStarted", tutorialStarted0);
            SetField("_tutorialTimer", tutorialTimer0);
            SetField("_tutorialState", tutorialState0);
            if (mower is not null)
            {
                mower.Phase = mowerPhase0;
                mower.SquishedTicks = mowerTicks0;
            }
            if (projectiles is not null)
                while (projectiles.Count > proyectoCount0) projectiles.RemoveAt(projectiles.Count - 1);
            if (projectileRequests is not null)
                while (projectileRequests.Count > requestCount0) projectileRequests.RemoveAt(projectileRequests.Count - 1);
            if (coins is not null)
            {
                coins.Clear();
                foreach (var coin in savedCoins) coins.Add(coin);
            }
        }
    }

    /// <summary>Entry point called once at the end of the clean 1-1 selftest.</summary>
    private void RunInterpreterSelfTests()
    {
        RunInterpreterActorPhaseSelfTests();
        RunInterpreterAdviceSelfTests();
        RunInterpreterPauseSelfTests();
        RunInterpreterAwardPhaseSelfTests();
    }
}
