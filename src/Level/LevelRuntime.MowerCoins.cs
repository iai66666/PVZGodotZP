using Godot;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// r119: Board::UpdateLevelEndSequence's untriggered-mower -> gold-coin payout.
/// Source: PvZ-Portable src/Lawn/Board.cpp:1757-1799 (UpdateLevelEndSequence) and
/// 1836-1944 (FadeOutLevel), Coin.cpp:363-368 (COIN_MOTION_LAWNMOWER_COIN),
/// Coin.cpp:436-465 (ScoreCoin), SDLSoundInstance.cpp:84-90 (AdjustPitch).
///
/// In this port Board::FadeOutLevel is the award packet's collect flight: CollectLevelAward()
/// sets _levelAwardCollecting, _levelAwardCollectTicks=0 and _levelAwardFadeTotal (600, or
/// 500 for a paper-note black fade - the source's mLevel 9/19/29/39/49 rule is expressed by
/// Reward.IsBlackFade data). UpdateLevelAward() advances the same 100 Hz tick count and calls
/// CompleteLevel() at the end, exactly like mBoardFadeOutCounter reaching 0. This partial
/// hangs the mower block off that same fade: 200 ticks after the award click, then every 40.
/// Gate = Definition.CoinDropEnabled, this port's data representation of Board::CanDropLoot()
/// (r66/r77: 1-1..1-10 false, 2-1 onward true; no level id/ordinal is consulted here).
/// </summary>
public sealed partial class LevelRuntime
{
    private readonly MowerCoinSchedule _mowerCoinSchedule = new();
    private int _mowerCoinsSpawned;
    private int _lastMowerCoinRow = -1;
    private int _lastMowerCoinPitchSteps = -1;
    private float _lastMowerCoinPitchScale = 1f;

    /// <summary>Diagnostics (probe/REPORT): number of mower coins spawned this level.</summary>
    public int MowerCoinsSpawned => _mowerCoinsSpawned;
    public int MowerCoinScheduleCounter => _mowerCoinSchedule.Counter;
    public bool MowerCoinsArmed => _mowerCoinSchedule.Armed;
    /// <summary>Board::mBoardFadeOutCounter equivalent: ticks elapsed since FadeOutLevel.</summary>
    public int LevelAwardCollectTicks => _levelAwardCollectTicks;
    public int LastMowerCoinTick { get; private set; } = -1;
    public int LastMowerCoinRow => _lastMowerCoinRow;
    public int LastMowerCoinPitchSteps => _lastMowerCoinPitchSteps;
    public float LastMowerCoinPitchScale => _lastMowerCoinPitchScale;

    /// <summary>Board::CanDropLoot() (Board.cpp:9234-9237; r122): the r66/r77 data gate
    /// (CoinDropEnabled, false for first-time 1-1..1-10) OR the profile has finished the
    /// adventure once (AdventureFinished = HasFinishedAdventure, IsFirstTimeAdventureMode
    /// false → 1-x replays drop coins again). Single gate for zombie loot + mower coins.</summary>
    public bool CanDropLoot => CoinLootRules.CanDropLoot(Definition.CoinDropEnabled, _daveAdventureFinished);

    /// <summary>Board::CountUntriggerLawnMowers: !mDead && state != MOWER_TRIGGERED &&
    /// state != MOWER_SQUISHED. MowerPhase.Running is MOWER_TRIGGERED and Finished is the
    /// removed mower (ran off / fell into the pool / just paid out); Squished is the R163
    /// boss-fireball MOWER_SQUISHED (also excluded). Hidden, Intro and Idle
    /// are the untriggered live mower, the source's MOWER_ROLLING_IN / MOWER_READY.</summary>
    private int CountUntriggeredMowers()
    {
        var count = 0;
        foreach (var mower in _mowers.Values)
            if (mower.Phase is not (MowerPhase.Running or MowerPhase.Finished or MowerPhase.Squished))
                count++;
        return count;
    }

    /// <summary>Board::GetBottomLawnMower: highest row index among not-triggered, not-dead
    /// mowers. The source returns nullptr when none remain.</summary>
    private MowerRuntime? GetBottomUntriggeredMower()
    {
        MowerRuntime? bottom = null;
        foreach (var mower in _mowers.Values)
        {
            if (mower.Phase is MowerPhase.Running or MowerPhase.Finished or MowerPhase.Squished)
                continue;
            if (bottom == null || bottom.Row < mower.Row)
                bottom = mower;
        }
        return bottom;
    }

    /// <summary>FadeOutLevel (Board.cpp:1918-1921): mScoreNextMowerCounter = 200 only when
    /// CanDropLoot(); otherwise the counter stays 0 and no mower is ever paid.</summary>
    private void ArmMowerCoinsForLevelFadeOut() => _mowerCoinSchedule.Arm(CanDropLoot);

    /// <summary>
    /// Board::UpdateLevelEndSequence mower block (Board.cpp:1757-1799), called once per 100 Hz
    /// battle tick after the normal board work (the source calls it after UpdateGame()).
    /// The tick cadence / eligibility / sound are all read from the original order:
    ///   counter--; at 0 reload 40; pick bottom mower (null -> no coin/sound); AddCoin(
    ///   mower.X+40, mower.Y+40, GOLD, LAWNMOWER_COIN); SOUND_POINTS with
    ///   AdjustPitch(clamp(6 - CountUntriggerLawnMowers(), 0, 6)); mower.Die().
    /// </summary>
    private void AdvanceLevelEndSequenceMowerCoins()
    {
        if (!_levelAwardCollecting)
            return;
        var mower = GetBottomUntriggeredMower();
        if (!_mowerCoinSchedule.Tick(CanDropLoot, mower != null) || mower is null)
            return;
        // Board.cpp 1780 AddCoin(aLawnMower->mPosX + 40, aLawnMower->mPosY + 40): use the
        // mower's live mPosY, never a reconstructed row-top. A roof cleaner initializes
        // mPosY at the intro X (-160) and keeps it while ROLLING_IN/READY; that value is
        // 40 px below the column-0 row baseline on the roof. Recomputing from GridToPixelY(0)
        // raised the roof mower payout coin 40 px above its source anchor.
        var mowerY = mower.Y;
        // C++ AddCoin(int,int): float-to-int truncation of mPosX+40 / mPosY+40.
        var coinX = (int)(mower.X + MowerCoinRules.CoinOffsetX);
        var coinY = (int)(mowerY + MowerCoinRules.CoinOffsetY);
        var id = AddCoin(CoinKind.Gold, coinX, coinY, CoinSpawnMotion.LawnmowerCoin);
        // The pitch count is read after AddCoin and BEFORE Die(): it still includes this mower.
        var pitchSteps = MowerCoinRules.PitchSteps(CountUntriggeredMowers());
        var pitchScale = MowerCoinRules.PitchScale(pitchSteps);
        // SOUND_POINTS is a plain SoundInstance (not a Foley): Play(false,true) + AdjustPitch.
        // PlaySfx is the direct-sample path (no shared board RNG draw, muted during replay).
        Audio.PlaySfx("points.ogg", 0f, pitchScale);
        mower.Phase = MowerPhase.Finished;
        _mowerCoinsSpawned++;
        _lastMowerCoinRow = mower.Row;
        _lastMowerCoinPitchSteps = pitchSteps;
        _lastMowerCoinPitchScale = pitchScale;
        LastMowerCoinTick = BattleTick;
        GD.Print($"LEVEL mower coin id={id} row={mower.Row} value=5 pos=({coinX},{coinY}) " +
                 $"mowerX={mower.X:F1} mowerY={mowerY:F1} pitchSteps={pitchSteps} pitch={pitchScale:F6} " +
                 $"untouched={CountUntriggeredMowers()} tick={BattleTick} collected=fadeOut");
    }
}
