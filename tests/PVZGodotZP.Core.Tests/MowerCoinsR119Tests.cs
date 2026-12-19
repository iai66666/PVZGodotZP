using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r119 controlled regressions for Board::UpdateLevelEndSequence mower -> gold coin
/// (PvZ-Portable Lawn/Board.cpp:1757-1799, 1836-1944; Coin.cpp:363-368; Coin::GetCoinValue;
/// SDLSoundInstance::AdjustPitch). Pure layer only; the real-window probe drives the runtime.
/// </summary>
public class MowerCoinsR119Tests
{
    [Fact]
    public void Schedule_SixMowers_FirstAtTick200_ThenEvery40_NoMoreAfterLast()
    {
        var schedule = new MowerCoinSchedule();
        schedule.Arm(true);
        Assert.True(schedule.Armed);
        Assert.Equal(200, schedule.Counter);
        var spawnTicks = new List<int>();
        var remaining = 6;
        for (var tick = 1; tick <= 1000; tick++)
        {
            var spawned = schedule.Tick(true, remaining > 0);
            if (spawned)
            {
                spawnTicks.Add(tick);
                remaining--;
            }
        }
        // Board.cpp:1920 mScoreNextMowerCounter=200; 1785 set 40; 1786 GetBottomLawnMower().
        Assert.Equal(new[] { 200, 240, 280, 320, 360, 400 }, spawnTicks);
        Assert.Equal(0, remaining);
        // After the last mower the source keeps reloading 40 with a nullptr mower: no coin, no sound.
        Assert.Equal(40, schedule.Counter);
    }

    [Fact]
    public void Schedule_TwoMowers_Only200And240_ThenNullAttemptsEvery40()
    {
        var schedule = new MowerCoinSchedule();
        schedule.Arm(true);
        var spawnTicks = new List<int>();
        var remaining = 2;
        for (var tick = 1; tick <= 800; tick++)
        {
            if (schedule.Tick(true, remaining > 0))
            {
                spawnTicks.Add(tick);
                remaining--;
            }
        }
        Assert.Equal(new[] { 200, 240 }, spawnTicks);
        Assert.Equal(0, remaining);
        Assert.Equal(40, schedule.Counter);
    }

    [Fact]
    public void Schedule_OneMower_At200_CounterReloads40EvenWhenNoMowerExists()
    {
        var schedule = new MowerCoinSchedule();
        schedule.Arm(true);
        Assert.False(schedule.Tick(true, false));
        for (var i = 1; i < 199; i++)
            Assert.False(schedule.Tick(true, false));
        // 200th tick: counter goes 1 -> 0, reloads 40, nullptr mower => no spawn.
        Assert.False(schedule.Tick(true, false));
        Assert.Equal(40, schedule.Counter);
        // The next attempt is 40 ticks later and succeeds when a mower exists.
        for (var i = 1; i < 40; i++)
            Assert.False(schedule.Tick(true, false));
        Assert.Equal(1, schedule.Counter);
        Assert.True(schedule.Tick(true, true));
        Assert.Equal(40, schedule.Counter);
    }

    [Fact]
    public void Schedule_CanDropLootFalse_NeverSpawns_AndNeverConsumesCounter()
    {
        var schedule = new MowerCoinSchedule();
        schedule.Arm(false);
        Assert.False(schedule.Armed);
        Assert.Equal(0, schedule.Counter);
        for (var tick = 1; tick <= 800; tick++)
            Assert.False(schedule.Tick(false, true));
        Assert.Equal(0, schedule.Counter);
        // No late start if the gate flips true after the fade was armed: the original returned
        // at FadeOutLevel without ever setting mScoreNextMowerCounter.
        schedule.Arm(true);
        Assert.Equal(200, schedule.Counter);
    }

    [Fact]
    public void Schedule_ArmResetsTo200_OneShotPerArm()
    {
        var schedule = new MowerCoinSchedule();
        schedule.Arm(true);
        for (var i = 0; i < 199; i++) schedule.Tick(true, true);
        Assert.Equal(1, schedule.Counter);
        Assert.True(schedule.Tick(true, true));
        Assert.Equal(40, schedule.Counter);
        // CollectLevelAward's _levelAwardCollecting guard is the only Arm() call site; even a
        // repeated Arm(true) starts a fresh 200-tick schedule and can never double-spawn.
        schedule.Arm(true);
        Assert.Equal(200, schedule.Counter);
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(5, 1)]
    [InlineData(4, 2)]
    [InlineData(3, 3)]
    [InlineData(2, 4)]
    [InlineData(1, 5)]
    [InlineData(0, 6)]
    [InlineData(7, 0)]
    [InlineData(99, 0)]
    public void PitchSteps_AreClampSixMinusUntriggeredCount(int untriggered, int expected)
    {
        Assert.Equal(expected, MowerCoinRules.PitchSteps(untriggered));
    }

    [Fact]
    public void PitchScale_IsSemitonePower_FromSoundInstanceAdjustPitch()
    {
        Assert.Equal(1f, MowerCoinRules.PitchScale(0), 6);
        Assert.Equal(1.3348399f, MowerCoinRules.PitchScale(5), 5);
        Assert.Equal(2f, MowerCoinRules.PitchScale(12), 5);
        for (var steps = 0; steps <= 6; steps++)
        {
            var expected = MathF.Pow(1.0594630943592953f, steps);
            Assert.True(MathF.Abs(expected - MowerCoinRules.PitchScale(steps)) < 1e-5f,
                $"steps={steps} expected={expected} actual={MowerCoinRules.PitchScale(steps)}");
        }
        // Six untriggered land mowers: 0,1,2,3,4,5 semitones as each one is consumed.
        var sixSteps = new[] { 1d, 1.0594631, 1.122462, 1.1892071, 1.2599211, 1.3348399 };
        for (var steps = 0; steps <= 5; steps++)
            Assert.True(Math.Abs(sixSteps[steps] - MowerCoinRules.PitchScale(steps)) < 1e-5,
                $"steps={steps} expected={sixSteps[steps]} actual={MowerCoinRules.PitchScale(steps)}");
    }

    [Fact]
    public void GoldCoin_ValueFive_Offsets40_AndDistinctMotion()
    {
        // Coin::GetCoinValue: COIN_GOLD = 5 internal (HUD shows $50).
        Assert.Equal(5, CoinRules.GetCoinValue(CoinKind.Gold));
        Assert.Equal(40, MowerCoinRules.CoinOffsetX);
        Assert.Equal(40, MowerCoinRules.CoinOffsetY);
        Assert.Equal(0, (int)CoinSpawnMotion.Coin);
        Assert.Equal(1, (int)CoinSpawnMotion.FromPresent);
        Assert.Equal(2, (int)CoinSpawnMotion.LawnmowerCoin);
        Assert.NotEqual(CoinSpawnMotion.FromPresent, CoinSpawnMotion.LawnmowerCoin);
    }

    [Fact]
    public void ShippedData_GateIsTheExistingCoinDropSwitch_NoNewLevelRule()
    {
        var data = GameDataLoader.LoadEmbedded();
        foreach (var level in data.Levels)
        {
            var isFirstArea = level.Definition.Id.StartsWith("1-", StringComparison.Ordinal);
            // Same gate as r66/r77 zombie coin drops: the mower payout is armed only when
            // LevelDefinition.CoinDropEnabled (the port's Board::CanDropLoot proxy) is true.
            Assert.Equal(!isFirstArea, level.Definition.CoinDropEnabled);
        }
    }
}
