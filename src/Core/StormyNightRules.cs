using System;

namespace PVZGodotZP.Core;

/// <summary>Original ChallengeState subset used by the Stormy Night weather state machine.</summary>
public enum StormyNightState
{
    Normal = 0,
    Flash1 = 1,
    Flash2 = 2,
    Flash3 = 3,
}

/// <summary>Game scene class seen by Challenge::UpdateStormyNight (mApp->mGameScene).</summary>
public enum StormyNightScene
{
    NonPlaying = 0,
    Playing = 1,
    ZombiesWon = 2,
}

/// <summary>One DrawStormNight dispatch decision (source Challenge.cpp:2836-2861).</summary>
public readonly record struct StormFlashSample(bool IsFlash, int Time, int MaxAmount);

/// <summary>DrawStormFlash fill colours (0..255 alpha) after the seeded noise draw.</summary>
public readonly record struct StormFlashColors(int DarkAlpha, int WhiteAlpha);

/// <summary>One rain image draw (source Challenge::DrawRain 2786-2834).</summary>
public readonly record struct RainTile(float X, float Y, float Scale);

/// <summary>
/// r141 4-10 Stormy Night (Challenge.cpp InitLevel 124-129, StartLevel 200-204,
/// UpdateStormyNight 1712-1762, DrawRain 2786-2834, DrawStormFlash 2766-2775,
/// DrawStormNight 2836-2865; CutScene.cpp 1262-1267). All values/formulas live here so
/// both runtime and probes share them; no level id appears in this class.
/// </summary>
public static class StormyNightRules
{
    public const int FlashTime = 150;
    public const int InitCounter = 100;
    public const int IntroFlashCounter = 310;
    public const int StartCounter = 400;
    public const int ThunderCounterA = 300;
    public const int ThunderCounterB = 150;
    /// <summary>CutScene::TimePanRightEnd - 1000 (3500 - 1000), before mCrazyDaveTime.</summary>
    public const int IntroPanRightEndMinus1000 = 2500;
    /// <summary>CutScene::TimePanLeftEnd.</summary>
    public const int IntroPanLeftEnd = 6000;

    public const int RainColumns = 9;
    public const int RainRows = 7;
    public const float RainNearScale = 1.5f;
    public const int RainFarPeriodX = 100;
    public const int RainFarPeriodY = 20;
    public const int RainNearPeriodX = 161;
    public const int RainNearPeriodY = 33;

    public static int StateNumber(StormyNightState state) => (int)state;
    public static StormyNightState StateFromNumber(int value) =>
        value is >= 1 and <= 3 ? (StormyNightState)value : StormyNightState.Normal;

    /// <summary>RandRangeInt(theMin, theMax) = Rand(theMax - theMin + 1) + theMin (inclusive).</summary>
    public static int RandRangeInclusive(Mt19937 rng, int min, int max)
    {
        if (rng is null) throw new ArgumentNullException(nameof(rng));
        if (min > max) throw new ArgumentOutOfRangeException(nameof(max));
        return rng.NextBelow(max - min + 1) + min;
    }

    /// <summary>
    /// Challenge::InitLevel: FLASH_2 / counter 100 followed by PlayFoley(FOLEY_RAIN).
    /// The rain cue itself is issued by the runtime (shared board RNG, like PlayFoley).
    /// </summary>
    public static void Initialize(ref StormyNightState state, ref int counter)
    {
        state = StormyNightState.Flash2;
        counter = InitCounter;
    }

    /// <summary>CutScene::AnimateBoard 1263: mCutsceneTime == aTimePanRightEnd-1000 or aTimePanLeftEnd.
    /// aTimePanRightEnd = TimePanRightEnd + mCrazyDaveTime; mCrazyDaveTime = 2500 for Dave 1101.
    /// Returns true when the state was overwritten to FLASH_2 / 310.</summary>
    public static bool TryCutsceneFlashReset(int cutsceneTime, int daveShiftTicks,
        ref StormyNightState state, ref int counter)
    {
        if (cutsceneTime != IntroPanRightEndMinus1000 + daveShiftTicks &&
            cutsceneTime != IntroPanLeftEnd + daveShiftTicks)
            return false;
        state = StormyNightState.Flash2;
        counter = IntroFlashCounter;
        return true;
    }

    /// <summary>Challenge::StartLevel 200-204.</summary>
    public static void StartLevel(ref StormyNightState state, ref int counter)
    {
        state = StormyNightState.Flash1;
        counter = StartCounter;
    }

    /// <summary>
    /// Challenge::UpdateStormyNight 1712-1762 exactly, including the pause early-returns.
    /// All random draws happen only after the counter reaches zero and the scene is PLAYING;
    /// order: (hasYeti? RandRangeInt(200,300): Rand(2) then RandRangeInt(300,aMaxDur)), then
    /// RandRangeInt(1,3). RandRangeInt endpoints are inclusive.
    /// </summary>
    public static void Step(
        ref StormyNightState state,
        ref int counter,
        bool paused,
        StormyNightScene scene,
        bool hasYeti,
        Mt19937 rng,
        out bool thunder)
    {
        if (rng is null) throw new ArgumentNullException(nameof(rng));
        thunder = false;
        if (paused)
        {
            if (counter == 1)
                return;
            if (counter == 150 && state == StormyNightState.Flash1)
            {
                counter = 1;
                return;
            }
        }

        counter--;
        if ((counter == ThunderCounterA && (state == StormyNightState.Flash1 || state == StormyNightState.Flash2)) ||
            (counter == ThunderCounterB && (state == StormyNightState.Flash1 || state == StormyNightState.Flash3)))
            thunder = true;
        if (counter > 0)
            return;

        if (scene == StormyNightScene.ZombiesWon)
        {
            counter = FlashTime + RandRangeInclusive(rng, -50, 50);
            state = StormyNightState.Flash3;
            return;
        }
        if (scene != StormyNightScene.Playing)
        {
            state = StormyNightState.Normal;
            counter = 0;
            return;
        }

        if (hasYeti)
        {
            counter = FlashTime + RandRangeInclusive(rng, 200, 300);
        }
        else
        {
            var maxDuration = rng.NextBelow(2) != 0 ? 400 : 750;
            counter = FlashTime + RandRangeInclusive(rng, 300, maxDuration);
        }
        state = (StormyNightState)RandRangeInclusive(rng, 1, 3);
    }

    /// <summary>DrawStormNight's dispatch branch (counter thresholds are strict as in source).</summary>
    public static StormFlashSample FlashFor(StormyNightState state, int counter)
    {
        if (state == StormyNightState.Flash1 && counter < 300)
        {
            return counter > FlashTime
                ? new StormFlashSample(true, counter - FlashTime, 255)
                : new StormFlashSample(true, counter, 92);
        }
        if (state == StormyNightState.Flash2 && counter < 300)
            return new StormFlashSample(true, counter / 2, 255);
        if (state == StormyNightState.Flash3 && counter < 150)
            return new StormFlashSample(true, counter, 255);
        return new StormFlashSample(false, 0, 0);
    }

    /// <summary>PvzpAnimateCurve integer wrapper (FloatRoundToInt, LINEAR).</summary>
    public static int AnimateCurveInt(int start, int end, int age, int startPos, int endPos)
    {
        var warped = (age - start) / (float)(end - start);
        if (warped <= 0f) return startPos;
        if (warped >= 1f) return endPos;
        var value = (endPos - startPos) * warped + startPos;
        return value > 0f ? (int)(value + 0.5f) : (int)(value - 0.5f);
    }

    /// <summary>PvzpAnimateCurveFloat (clamped LINEAR).</summary>
    public static float AnimateCurveFloat(int start, int end, int age, float startPos, float endPos)
    {
        var warped = (age - start) / (float)(end - start);
        if (warped <= 0f) return startPos;
        if (warped >= 1f) return endPos;
        return (endPos - startPos) * warped + startPos;
    }

    /// <summary>
    /// DrawStormFlash: temp MTRand seeded with mMainCounter/6; MTRand::SRand(0) uses 4357
    /// (MTRand.cpp:115-118) and NextNoAssert(64) returns a 31-bit tempered output mod 64.
    /// </summary>
    public static int FlashNoise(int mainCounter)
    {
        var seed = (uint)(mainCounter / 6);
        if (seed == 0u) seed = 4357u;
        return new Mt19937(seed).NextBelow(64);
    }

    public static int FlashDarkAlpha(int time, int maxAmount, int noise)
    {
        var darkness = AnimateCurveInt(150, 0, time, 255 - maxAmount, 255) + noise - 32;
        return Math.Clamp(darkness, 0, 255);
    }

    public static int FlashWhiteAlpha(int time, int maxAmount) =>
        AnimateCurveInt(150, 75, time, maxAmount, 0);

    public static StormFlashColors FlashColors(int time, int maxAmount, int mainCounter) =>
        new(FlashDarkAlpha(time, maxAmount, FlashNoise(mainCounter)), FlashWhiteAlpha(time, maxAmount));

    /// <summary>mBoard->mX / 100 * -100 (mX integer; our BoardShiftX is the same logical offset).</summary>
    public static int BoardOffsetX(float boardShiftX) => ((int)boardShiftX / 100) * -100;

    public static int RainFarOffsetX(int effectCounter) =>
        AnimateCurveInt(0, 100, ((effectCounter % 100) + 100) % 100, 0, -100);

    public static int RainFarOffsetY(int effectCounter) =>
        AnimateCurveInt(0, 20, ((effectCounter % 20) + 20) % 20, -100, 0);

    public static float RainNearOffsetX(int effectCounter) =>
        AnimateCurveFloat(0, 161, ((effectCounter % 161) + 161) % 161, 0f, -100f);

    public static float RainNearOffsetY(int effectCounter) =>
        AnimateCurveFloat(0, 33, ((effectCounter % 33) + 33) % 33, -100f, 0f);

    /// <summary>
    /// DrawRain images in source order: distant rain 9x7 (hor 9..1, ver 7..1, 100px, scale 1)
    /// then nearby rain 9x7 (hor 0..8, ver 0..6, scaled 1.5); aTime = mEffectCounter.
    /// </summary>
    public static RainTile[] EnumerateRainTiles(int effectCounter, int boardOffsetX = 0)
    {
        var tiles = new RainTile[RainColumns * RainRows * 2];
        var index = 0;
        var farX = RainFarOffsetX(effectCounter);
        var farY = RainFarOffsetY(effectCounter);
        for (var hor = 9; hor > 0; hor--)
            for (var ver = 7; ver > 0; ver--)
                tiles[index++] = new RainTile(farX + 100 * hor + boardOffsetX, farY + 100 * ver, 1f);
        var nearX = RainNearOffsetX(effectCounter);
        var nearY = RainNearOffsetY(effectCounter);
        for (var hor = 0; hor < 9; hor++)
            for (var ver = 0; ver < 7; ver++)
                tiles[index++] = new RainTile(
                    (hor * 100 + nearX) * RainNearScale + boardOffsetX,
                    (ver * 100 + nearY) * RainNearScale,
                    RainNearScale);
        return tiles;
    }

    /// <summary>LawnApp::CanSpawnYetis (2423-2427) reduced to the single bool profile flag this port keeps:
    /// HasFinishedAdventure && (mFinishedAdventure &gt;= 2 || mLevel &gt;= 40).</summary>
    public static bool CanSpawnYetis(bool adventureFinished, int profileLevel) =>
        adventureFinished && profileLevel >= 40;
}
