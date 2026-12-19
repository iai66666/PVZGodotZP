using System;

namespace PVZGodotZP.Core;

/// <summary>
/// r119: original Board::UpdateLevelEndSequence mower -> gold coin payout
/// (PvZ-Portable src/Lawn/Board.cpp:1757-1799 and FadeOutLevel 1836-1944):
///   FadeOutLevel(): mScoreNextMowerCounter = 200 when Board::CanDropLoot();
///   UpdateLevelEndSequence(): each 100 Hz tick decrements it; when it reaches 0 it is
///   reloaded with 40, GetBottomLawnMower() (highest row among not-triggered, not-dead
///   mowers) gets AddCoin(mPosX + 40, mPosY + 40, COIN_GOLD, COIN_MOTION_LAWNMOWER_COIN),
///   the SOUND_POINTS pitch step is clamp(6 - CountUntriggerLawnMowers(), 0, 6) (the count
///   is read before Die), and then the mower is removed with Die(). After the last mower
///   the counter keeps reloading 40 with no eligible mower: no coin, no sound. The first
///   coin appears on the 200th fade tick (mBoardFadeOutCounter 400 for a 600-tick fade).
/// Pure schedule so the cadence is locked by Core tests without the engine runtime.
/// </summary>
public sealed class MowerCoinSchedule
{
    /// <summary>mScoreNextMowerCounter written by FadeOutLevel when CanDropLoot().</summary>
    public const int FirstDelayTicks = 200;
    /// <summary>mScoreNextMowerCounter reloaded after every attempt (coin or not).</summary>
    public const int IntervalTicks = 40;

    /// <summary>mScoreNextMowerCounter (0 when not armed / when CanDropLoot() was false).</summary>
    public int Counter { get; private set; }
    public bool Armed { get; private set; }

    /// <summary>FadeOutLevel: arms only when Board::CanDropLoot() is true (the port's data
    /// proxy is LevelDefinition.CoinDropEnabled, same gate as zombie coin loot r66/r77).</summary>
    public void Arm(bool canDropLoot)
    {
        Armed = canDropLoot;
        Counter = canDropLoot ? FirstDelayTicks : 0;
    }

    /// <summary>One Board::UpdateLevelEndSequence tick while the fade-out is active.
    /// Returns true only on a tick where the original spawns a mower coin (the caller passes
    /// whether GetBottomLawnMower() found an eligible mower after the counter hit zero).</summary>
    public bool Tick(bool canDropLoot, bool hasEligibleMower)
    {
        if (!canDropLoot)
            return false;
        if (Counter > 0)
        {
            Counter--;
            if (Counter > 0)
                return false;
        }
        Counter = IntervalTicks;
        return hasEligibleMower;
    }
}

/// <summary>r119 pure values of the mower coin: Coin::GetCoinValue(COIN_GOLD) = 5 and
/// SDLSoundInstance::AdjustPitch (mPitch = 1.0594630943592953^steps, equal temperament).</summary>
public static class MowerCoinRules
{
    /// <summary>Board.cpp:1789 AddCoin(mPosX + 40, mPosY + 40, ...).</summary>
    public const int CoinOffsetX = 40;
    public const int CoinOffsetY = 40;
    /// <summary>2^(1/12): the ratio SDLSoundInstance::AdjustPitch applies per step.</summary>
    public const float SemitoneRatio = 1.0594630943592953f;
    public const int MaxPitchSteps = 6;

    /// <summary>Board.cpp:1794 clamp(6 - CountUntriggerLawnMowers(), 0, 6); count is read
    /// before aLawnMower->Die(). 6 untriggered mowers -> 0, 1 mower -> 5.</summary>
    public static int PitchSteps(int untriggeredMowersBefore) =>
        Math.Clamp(MaxPitchSteps - untriggeredMowersBefore, 0, MaxPitchSteps);

    /// <summary>SDLSoundInstance::AdjustPitch(theNumSteps) = powf(1.0594630943592953, steps).</summary>
    public static float PitchScale(int semitoneSteps) => MathF.Pow(SemitoneRatio, semitoneSteps);
}
