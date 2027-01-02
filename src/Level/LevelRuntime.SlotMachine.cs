using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>One slot-machine reel (original SeedPacket fields mPacketType, mSlotMachiningNextSeed, mSlotMachineCountDown, mSlotMachiningPosition).</summary>
public sealed class SlotReelState
{
    public string CurrentSeed { get; set; } = string.Empty;
    public string NextSeed { get; set; } = string.Empty;
    public int Countdown { get; set; }
    public float Position { get; set; }
}

/// <summary>
/// v1.0.21 SLOT_MACHINE runtime (Challenge::UpdateSlotMachine / SeedPacket slot branch /
/// SeedBank slot draw preparation). Game rules live only here and in the mode class; the
/// definition is built by MiniGameCatalog.BuildSlotMachine from the original 1051 values.
/// </summary>
public sealed partial class LevelRuntime
{
    /// <summary>v1.3.0 v130-numeric-display: single source for the Slot Machine winning
    /// threshold — runtime win/almost-there/progress width AND the HUD progress label all read
    /// this constant (no display-side copy).</summary>
    public const int SlotMachineWinningScore = 2000;
    private const int SlotMachinePullCost = 25;
    private const int SlotMachineRollTicks = 300;

    private static readonly string[] SlotMachineCandidates =
    {
        "SUNFLOWER", "PEASHOOTER", "SNOW_PEA", "WALL_NUT", "SLOT_SUN", "SLOT_DIAMOND",
    };

    private readonly SlotReelState[] _slotReels =
    {
        new() { CurrentSeed = "SUNFLOWER" },
        new() { CurrentSeed = "PEASHOOTER" },
        new() { CurrentSeed = "SNOW_PEA" },
    };

    private bool _slotMachineRolling;
    private bool _slotMachineHasPulled;
    private int _slotMachineRollCount;
    private bool _slotPullAdviceShown;
    private bool _slotCollectSunAdviceShown;
    private bool _slotAlmostThereShown;
    private int _slotMachineOutOfMoneyCounter;
    private string _slotHandleAnimation = "anim_pull";
    private int _slotHandleAnimRateFps;
    private int _slotHandleAnimStartTick;

    public bool SlotMachineActive => Plan.MinigameMode == "slot_machine";
    public bool SlotMachineRolling => _slotMachineRolling;
    public bool SlotMachineHasPulled => _slotMachineHasPulled;
    public int SlotMachineRollCount => _slotMachineRollCount;
    public IReadOnlyList<SlotReelState> SlotReels => _slotReels;
    /// <summary>Original mReanimChallenge anim_pull / anim_return name currently displayed.</summary>
    public string SlotMachineHandleAnimation => _slotHandleAnimation;
    public int SlotMachineHandleAnimationAge => Math.Max(0, BattleTick - _slotHandleAnimStartTick);
    public int SlotMachineHandleAnimationRateFps => _slotHandleAnimRateFps;
    public bool SlotMachineOutOfMoneyFlashOn =>
        _slotMachineOutOfMoneyCounter > 0 && _slotMachineOutOfMoneyCounter % 20 < 10;
    /// <summary>Board::HasLevelAwardDropped for the slot winner (award falling/collecting or Won).</summary>
    public bool SlotMachineLevelAwardDropped => _levelAwardActive || _levelAwardCollecting || Phase == LevelPhase.Won;
    public Rect2 SlotMachineHandleRect => new(SeedBankOffsetX + 473f, SeedBankSlideOffsetY, 55f, 80f);
    public Rect2 SlotMachinePacketRect(int index) =>
        new(SeedBankOffsetX + 247f + index * 59f, SeedBankSlideOffsetY + 8f, 50f, 70f);
    /// <summary>Original Board::mAdvice->IsBeingDisplayed(): key present with remaining duration.</summary>
    public bool HasDisplayedBoardAdvice => BoardAdviceKey.Length > 0 && BoardAdviceTicksRemaining > 0;

    /// <summary>Board::InitLevel 1403-1420 for the slot bank: fixed packet types, countdown 0, pos 0.</summary>
    private void InitializeSlotMachineBattle()
    {
        if (!SlotMachineActive)
            return;
        _slotMachineRolling = false;
        _slotMachineHasPulled = false;
        _slotMachineRollCount = 0;
        _slotPullAdviceShown = false;
        _slotCollectSunAdviceShown = false;
        _slotAlmostThereShown = false;
        _slotMachineOutOfMoneyCounter = 0;
        _slotHandleAnimation = "anim_pull";
        _slotHandleAnimRateFps = 0;
        _slotHandleAnimStartTick = BattleTick;
        for (var i = 0; i < _slotReels.Length; i++)
        {
            _slotReels[i].CurrentSeed = i switch
            {
                0 => "SUNFLOWER",
                1 => "PEASHOOTER",
                _ => "SNOW_PEA",
            };
            _slotReels[i].NextSeed = string.Empty;
            _slotReels[i].Countdown = 0;
            _slotReels[i].Position = 0f;
        }
        // Board::UpdateGameObjects ticks Coin::Update; slot payouts are usable-seed coins, so
        // keep their state list clean at the start of this battle (no leftover from a previous run).
        _usableSeedPackets.Clear();
        _scaryPotterUsableInHandId = -1;
        // SpawnLevelAward's PARTICLE_SCREEN_FLASH shares the one-shot list with Scary Potter.
        _scaryPotterShatterParticles.Clear();
    }

    /// <summary>Board::UpdateGameObjects -> SeedPacket::Update slot rolling for all three reels.
    /// Called before UpdateWaves (mode Tick) like the source's GameObjects pass.</summary>
    private void TickSlotMachineMode()
    {
        if (!SlotMachineActive)
            return;
        if (_slotMachineOutOfMoneyCounter > 0)
            _slotMachineOutOfMoneyCounter--;
        // EffectSystem::Update for the one-shot SpawnLevelAward PARTICLE_SCREEN_FLASH.
        AdvanceScaryPotterShatterParticles();
        AdvancePuzzleScreenFlashes();
        // COIN_USABLE_SEED_PACKET falls/moves in Coin::Update, before wave ticking.
        UpdateUsableSeedPackets();
        for (var i = 0; i < _slotReels.Length; i++)
        {
            var reel = _slotReels[i];
            if (reel.Countdown <= 0)
                continue;
            reel.Countdown--;
            // PvzpAnimateCurveFloat(SLOT_MACHINE_TIME=400, 0, countdown, 6.0f, 2.0f, LINEAR).
            var flipsPerSecond = FogRules.Curve(400f, 0f, reel.Countdown, 6f, 2f, easeOut: false);
            reel.Position += flipsPerSecond * 0.01f;
            if (reel.Position >= 1f)
            {
                reel.CurrentSeed = reel.NextSeed;
                if (reel.Countdown == 0)
                {
                    // SeedPacket::Activate() (slot packets have no recharge); land on the face.
                    reel.Position = 0f;
                }
                else
                {
                    reel.Position -= 1f;
                    PickNextSlotMachineSeed(i);
                }
            }
            else if (reel.Countdown == 0)
            {
                // Source's 1-tick guard keeps the last symbol visible while position catches up.
                reel.Countdown = 1;
            }
        }
    }

    /// <summary>SeedPacket::PickNextSlotMachineSeed 60-103. One shared board RNG draw per pick,
    /// candidates in source order; reel index 2 boosts non-diamond candidates that match the
    /// next-seed of reel 0 or reel 1 by +weight/2 (integer).</summary>
    private void PickNextSlotMachineSeed(int index)
    {
        var peas = DaveCountPlants("PEASHOOTER");
        var weights = new int[SlotMachineCandidates.Length];
        for (var i = 0; i < weights.Length; i++)
            weights[i] = 100;
        // PvzpAnimateCurve(0, 5, peaCount, 200, 100, LINEAR) with FloatRoundToInt.
        var peaWeight = PeashooterSlotWeight(peas);
        weights[1] = peaWeight;
        weights[5] = 30; // SLOT_DIAMOND
        if (index == 2)
        {
            var next0 = _slotReels[0].NextSeed;
            var next1 = _slotReels[1].NextSeed;
            for (var i = 0; i < SlotMachineCandidates.Length - 1; i++)
            {
                var candidate = SlotMachineCandidates[i];
                if (candidate == next0 || candidate == next1)
                    weights[i] += weights[i] / 2;
            }
        }
        var pick = WhackAZombieRules.PickWeightedIndex(weights, _rng);
        _slotReels[index].NextSeed = pick >= 0 ? SlotMachineCandidates[pick] : SlotMachineCandidates[0];
    }

    /// <summary>PvzpAnimateCurve(0,5,count,200,100,CURVE_LINEAR) as int (FloatRoundToInt).</summary>
    internal static int PeashooterSlotWeight(int peaCount)
    {
        var t = Math.Clamp(peaCount / 5f, 0f, 1f);
        var value = 200f + (100f - 200f) * t;
        return (int)(value + 0.5f);
    }

    /// <summary>SeedPacket::SlotMachineStart 105-110.</summary>
    private void SlotMachineStartReel(int index)
    {
        var reel = _slotReels[index];
        reel.Countdown = SlotMachineRollTicks;
        reel.Position = 0f;
        PickNextSlotMachineSeed(index);
    }

    /// <summary>Challenge::MouseDown 1051-1071: normal-state handle click. Returns true when the
    /// click was on an eligible handle (even if TakeSunMoney failed). Failed pull plays the
    /// original buzzer and arms the 70-tick red counter; it never starts the reels.</summary>
    public bool TryPullSlotMachineHandle(Vector2 hudPosition)
    {
        if (!SlotMachineActive || Phase != LevelPhase.Battle || _houseEntryActive)
            return false;
        if (_slotMachineRolling || SlotMachineLevelAwardDropped)
            return false;
        if (!SlotMachineHandleRect.HasPoint(hudPosition))
            return false;
        if (SpendableSun < SlotMachinePullCost)
        {
            // Board::TakeSunMoney 8551-8561: SOUND_BUZZER + mOutOfMoneyCounter=70.
            _slotMachineOutOfMoneyCounter = 70;
            if (!ResumeAudioSilent)
                Audio.PlaySfx("buzzer.ogg", -8f);
            GD.Print($"LEVEL slot pull DENIED spendable={SpendableSun} banked={_battleSun} tick={BattleTick}");
            return true;
        }
        _battleSun -= SlotMachinePullCost; // Board::TakeSunMoney: banked sun only after check
        for (var i = 0; i < _slotReels.Length; i++)
            SlotMachineStartReel(i);
        _slotMachineRolling = true;
        _slotMachineHasPulled = true;
        // CHALLENGE DrawSlotMachine flash counter: SeedPacket::MouseDown clamps it to 2 while
        // clicking packets, and Challenge::MouseDown increments it on each successful pull.
        _slotMachineRollCount++;
        _slotHandleAnimation = "anim_pull";
        _slotHandleAnimRateFps = 36; // PlayReanim("anim_pull", ONCE_AND_HOLD, 0, 36.0f)
        _slotHandleAnimStartTick = BattleTick;
        ClearBoardAdvice(); // SetTutorialState(TUTORIAL_SLOT_MACHINE_COMPLETED) -> ClearAdvice(NONE)
        if (!ResumeAudioSilent)
            Audio.PlaySfx("slotmachine.ogg", 0f);
        GD.Print($"LEVEL slot pull spendable->{SpendableSun} banked={_battleSun} roll={_slotMachineRollCount} " +
                 $"next=[{_slotReels[0].NextSeed},{_slotReels[1].NextSeed},{_slotReels[2].NextSeed}] tick={BattleTick}");
        // v1.1.4 V114-save: one successful paid pull starts three deterministic reels; the
        // journal replays this exact accepted click (sun spend, RNG draws, settle timing).
        LogResumeAction("slotpull");
        return true;
    }

    /// <summary>SeedPacket::MouseDown 736-744: clicking a fixed slot packet never lifts it. If no
    /// advice is displayed it shows the tall HINT_TALL_FAST pull hint; the roll-count clamp is
    /// the original anti-spam guard for the handle flash. Returns true when a packet was hit.
    /// Rolling packets fail SeedPacket::MouseHitTest (mSlotMachineCountDown>0).</summary>
    public bool TryClickSlotMachinePacket(Vector2 hudPosition, out bool consumed)
    {
        consumed = false;
        if (!SlotMachineActive || Phase != LevelPhase.Battle || _houseEntryActive)
            return false;
        if (_slotMachineRolling || SlotMachineLevelAwardDropped)
            return false;
        for (var i = 0; i < _slotReels.Length; i++)
        {
            if (!SlotMachinePacketRect(i).HasPoint(hudPosition))
                continue;
            consumed = true;
            if (!HasDisplayedBoardAdvice)
                ShowBoardAdviceTallFast("ADVICE_SLOT_MACHINE_PULL");
            if (_slotMachineRollCount > 2)
                _slotMachineRollCount = 2;
            LogResumeAction("slotpacket", a: i);
            return true;
        }
        return false;
    }

    /// <summary>One slot click entry point for LevelsScene: handle first (only normal state is
    /// eligible), then the fixed packets. Unrelated board clicks return false.</summary>
    public bool HandleSlotMachineClick(Vector2 hudPosition)
    {
        if (!SlotMachineActive)
            return false;
        if (TryPullSlotMachineHandle(hudPosition))
            return true;
        if (TryClickSlotMachinePacket(hudPosition, out var consumed))
            return consumed;
        return false;
    }

    /// <summary>Challenge::UpdateSlotMachine 1764-1854, called after UpdateWaves/Fog like
    /// Challenge::Update. Sun uses banked mSunMoney clamped 0..2000, never pending sun coins.
    /// </summary>
    private void TickSlotMachineAfterWaves()
    {
        if (!SlotMachineActive || Phase != LevelPhase.Battle || _houseEntryActive)
            return;
        if (!_slotMachineHasPulled && !_slotPullAdviceShown)
        {
            // Board tutorial state TUTORIAL_SLOT_MACHINE_PULL, DisplayAdvice with help index:
            // the slot-style pull label is shown once (and blocks sky sun / zombie waves).
            _slotPullAdviceShown = true;
            ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_PULL");
        }
        var aSunMoney = Math.Clamp(_battleSun, 0, SlotMachineWinningScore);
        if (aSunMoney >= SlotMachineWinningScore - 100 && !_slotAlmostThereShown)
        {
            _slotAlmostThereShown = true;
            ShowBoardAdvice("ADVICE_ALMOST_THERE"); // HINT_FAST, one-time help index
        }
        if (aSunMoney >= SlotMachineWinningScore)
        {
            SpawnSlotMachineLevelAward();
            ClearBoardAdvice(); // ClearAdvice(ADVICE_NONE)
        }
        UpdateSlotMachineProgressMeter();
        if (!HasDisplayedBoardAdvice)
        {
            if (!_slotCollectSunAdviceShown)
            {
                _slotCollectSunAdviceShown = true;
                var text = Assets.Localization.Text("ADVICE_SLOT_MACHINE_COLLECT_SUN",
                        "Get {SCORE} sun to pass the level")
                    .Replace("{SCORE}", SlotMachineWinningScore.ToString(), StringComparison.Ordinal);
                ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_COLLECT_SUN", text);
            }
            else if (!_slotMachineRolling && !SlotMachineLevelAwardDropped)
            {
                // DisplayAdviceAgain resets the help index each time the 750-tick message ends.
                ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_SPIN_AGAIN");
            }
        }
        if (_slotMachineRolling && _slotReels[0].Countdown <= 0)
            SettleSlotMachine();
    }

    private void UpdateSlotMachineProgressMeter()
    {
        var sun = Math.Clamp(_battleSun, 0, SlotMachineWinningScore);
        _progressMeterWidth = (int)(150f * sun / SlotMachineWinningScore + 0.5f);
    }

    /// <summary>Challenge::UpdateSlotMachine 1791-1853: stop the reels, play art_challenge on
    /// any pair/triple, pay the exact original coin kinds/positions, and show the payout advice.
    /// </summary>
    private void SettleSlotMachine()
    {
        _slotMachineRolling = false;
        _slotHandleAnimation = "anim_return";
        _slotHandleAnimRateFps = 24; // PlayReanim("anim_return", ONCE_AND_HOLD, 0, 24.0f)
        _slotHandleAnimStartTick = BattleTick;
        var p1 = _slotReels[0].CurrentSeed;
        var p2 = _slotReels[1].CurrentSeed;
        var p3 = _slotReels[2].CurrentSeed;
        if (p1 != p2 || p2 != p3)
        {
            if (p1 == p2 || p2 == p3 || p1 == p3)
            {
                if (!ResumeAudioSilent)
                    Audio.PlayCue("art_challenge"); // FOLEY_ART_CHALLENGE
                var seed = (p1 == p2 || p1 == p3) ? p1 : p2;
                if (seed == "SLOT_DIAMOND")
                {
                    ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_2_DIAMONDS");
                    _ = AddCoin(CoinKind.Diamond, 360, 85, CoinSpawnMotion.Coin);
                }
                else if (seed == "SLOT_SUN")
                {
                    ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_2_SUNS");
                    for (var i = 0; i < 4; i++)
                        SpawnWhackSunCoinMotion(320 + i * 15, 85);
                }
                else
                {
                    ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_2_OF_A_KIND");
                    SpawnSlotUsableSeedPacket(360, 85, seed);
                }
            }
        }
        else
        {
            if (!ResumeAudioSilent)
                Audio.PlayCue("art_challenge");
            if (p1 == "SLOT_DIAMOND")
            {
                ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_DIAMOND_JACKPOT");
                for (var i = 0; i < 5; i++)
                    _ = AddCoin(CoinKind.Diamond, 320 + i * 12, 85, CoinSpawnMotion.Coin);
            }
            else if (p1 == "SLOT_SUN")
            {
                ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_SUN_JACKPOT");
                for (var i = 0; i < 20; i++)
                    SpawnWhackSunCoinMotion(320 + i * 3, 85);
            }
            else
            {
                ShowSlotMachineAdvice("ADVICE_SLOT_MACHINE_3_OF_A_KIND");
                for (var i = 0; i < 3; i++)
                    SpawnSlotUsableSeedPacket(320 + i * 20, 85, p1);
            }
        }
        GD.Print($"LEVEL slot settle reels=[{p1},{p2},{p3}] rolling=false returnRate=24 tick={BattleTick}");
    }

    /// <summary>CoinInitialize COIN_USABLE_SEED_PACKET + COIN_MOTION_COIN for slot payouts.
    /// Three shared-RNG motion draws in source order; scale stays 1.0 (unlike FROM_PLANT).</summary>
    private void SpawnSlotUsableSeedPacket(int topLeftX, int topLeftY, string seedId)
    {
        var plant = Data.Plants.FirstOrDefault(p =>
            string.Equals(p.Id, seedId, StringComparison.OrdinalIgnoreCase));
        if (plant is null)
            return;
        var velocityY = -3.0f - (float)_rng.NextFloatRange(2.0);
        var velocityX = -0.5f + (float)_rng.NextFloatRange(1.0);
        var groundY = Math.Clamp(topLeftY + 45f + _rng.NextBelow(20), 80f, 521f) - 30f;
        var packet = new UsableSeedPacketState
        {
            Id = _nextUsableSeedPacketId++,
            SeedIndex = plant.SeedIndex,
            SeedId = plant.Id,
            X = topLeftX,
            Y = topLeftY,
            VelocityX = velocityX,
            VelocityY = velocityY,
            GroundY = groundY,
            Age = 0,
            DisappearCounter = 0,
            TimesDropped = 0,
            Scale = 1f,
            HitGround = false,
            CoinMotion = true,
            Collected = false,
            FadeTicks = 0,
            IsAlive = true,
        };
        _usableSeedPackets.Add(packet);
        GD.Print($"LEVEL slot usable seed spawn id={packet.Id} seed={seedId} pos=({topLeftX},{topLeftY}) " +
                 $"vel=({velocityX:F4},{velocityY:F4}) ground={groundY:F1}");
    }

    /// <summary>Challenge::SpawnLevelAward(4,2) 2004-2037 (EN 1051): GridToPixel(4,2)+40=(400,320).
    /// Challenge::SpawnLevelAward has NO gold-sunflower-at-48 branch (that conversion belongs
    /// only to Zombie::TrySpawnLevelAward): first clear = COIN_TROPHY even when it is the 48th,
    /// replay = COIN_AWARD_MONEY_BAG. Also adds the unconditional PARTICLE_SCREEN_FLASH at
    /// board centre (400,300) and kills every live zombie with TakeDamage(1800,0).</summary>
    private void SpawnSlotMachineLevelAward()
    {
        if (SlotMachineLevelAwardDropped)
            return;
        var kind = SlotAwardKind(_miniGamePreviouslyBeatenAtStart, _miniGameTotalTrophiesBefore);
var reward = BuildMiniGameAwardReward(kind);
        BeginLevelAward(reward, 400f, 320f);
        // Challenge.cpp SpawnLevelAward: AddTodParticle(400,300,TOP,PARTICLE_SCREEN_FLASH)
        // is unconditional, independent of the award kind and collected state.
        SpawnScaryPotterScreenFlash();
        GD.Print($"LEVEL slot award kind={reward.EffectiveKind} mode={Plan.ChallengeModeId} " +
                 $"sun={_battleSun} tick={BattleTick} screenFlash=1");
        if (Bridge is IActorCombatBridge combat)
        {
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (!snapshot.IsZombie || !snapshot.IsAlive)
                    continue;
                combat.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Normal);
            }
        }
    }

    /// <summary>Challenge::SpawnLevelAward 1051 kind rule shared by Slot's fixed award path:
    /// only COIN_TROPHY (first clear) / COIN_AWARD_MONEY_BAG (already beaten). Unlike
    /// Zombie::TrySpawnLevelAward / MiniGameChallengeRules.SelectAwardKind, the 48th trophy is
    /// still an ordinary trophy coin here; the AwardScreen alone converts the total to gold.</summary>
    internal static string SlotAwardKind(bool previouslyBeaten, int totalTrophiesBefore)
    {
        return MiniGameChallengeRules.SelectChallengeSpawnAwardKind(previouslyBeaten, totalTrophiesBefore);
    }

    /// <summary>SLOT_MACHINE board mode (minigameMode=slot_machine). The three reels are not
    /// real cards; all fixed-bank clicks/tooltips flow through LevelRuntime.SlotMachine.cs.
    /// </summary>
    private sealed class SlotMachineMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public SlotMachineMode(LevelRuntime host) => _host = host;
        public string Id => "slot_machine";
        public bool UsesStandardSeedBankHud => false;
        public bool UsesSunCounter => false;
        // Board::UpdateSunSpawning 5205-5222 returns while TUTORIAL_SLOT_MACHINE_PULL, so the
        // initial sky-sun countdown only starts after the first paid pull completes it.
        public bool UsesSkySun => _host.SlotMachineHasPulled && !_host.SlotMachineLevelAwardDropped;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => false;
        public void InitializeBattle() => _host.InitializeSlotMachineBattle();
        public void Tick() => _host.TickSlotMachineMode();
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => false;
        public bool TryUseCard(int slot, int gridX, int gridY) => false;
    }
}
