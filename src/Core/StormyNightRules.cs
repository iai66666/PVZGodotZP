using System;
using System.Collections.Generic;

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

/// <summary>One REANIM_RAIN_SPLASH / REANIM_RAIN_CIRCLE added by Challenge::UpdateRain 4826-4854.</summary>
/// <remarks>ColorAlpha is the source mColorOverride alpha (white RGB); the circle row leaves the
/// default color override untouched (255 opaque, scale 1). ScaleX==ScaleY.</remarks>
public readonly record struct StormRainReanim(bool IsCircle, float X, float Y, int ColorAlpha, float Scale);

/// <summary>Result of one UpdateRain spawn cycle: 3 reanims in source AddReanimation order and the next mRainCounter.</summary>
public sealed class StormRainRoll
{
    public StormRainRoll(IReadOnlyList<StormRainReanim> reanims, int nextCounter)
    {
        Reanims = reanims;
        NextCounter = nextCounter;
    }
    public IReadOnlyList<StormRainReanim> Reanims { get; }
    public int NextCounter { get; }
}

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
    // main.pak compiled/reanim/Rain_splash|Rain_circle: 8 / 19 timeline frames at 12 fps.
    public const int RainSplashFrames = 8;
    public const int RainCircleFrames = 19;
    public const float RainFps = 12f;
    // Challenge::UpdateRain AddReanimation(..., RENDER_LAYER_GROUND, ...) stores render order
    // 200000 (row 0, offset 0) -> RowBandZ.Ground(0, 0).
    public const int RainReanimRenderOrder = 200000;
    public static int RainReanimLocalZ => RowBandZ.Ground(0, 0);
    // v1.1.5 V115-03 empirical correction: 1051 TodBltMatrix's 3D aOffsetX/Y -= 0.5 is the
    // D3D7 pixel-centre compensation inside TodDrawImageScaledF. It is NOT an extra visible
    // half-pixel on the original screen: fitting the 61 CN_V2 Raining Seeds reference
    // keyframes (docs/evidence/v1.1.5/reference/rain) against the rain.png alpha lattice puts
    // the near-layer origin at 1.5*nearX (shift 1.5k, no -0.5) in 59/61 frames (mean z 17.79
    // vs 12.94 for pos-0.5), advancing by 20 ticks of the 161/33 curves per 200 ms frame, and
    // the 13 integer-second frames put the far layer at diagonal shift s=8. Godot's canvas
    // texel centres (+0.5) with linear sampling match the original when the 150x150 near quad
    // starts at posX/posY. Do not reintroduce the D3D7-only -0.5 offset here.
    public const float RainNearD3DOffset = 0f;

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

    /// <summary>1051 Challenge.cpp 3064-3072. The decompiled source reads an uninitialized local
    /// in `if (aBoardOffsetX > 0)`; the 1.0.0.1051 DrawRain binary (CN_V2 PlantsVsZombies.exe
    /// 0x426B90) compares mBoard->mX at 0x426BD1 and branches 0x426BDD..0x426BFC: mX > 0 ->
    /// (mX + 100) / 100 * -100, else mX / 100 * -100 (C++ truncation). The argument is the
    /// complete board translation: cutscene -cameraX, widescreen remapped stage shift,
    /// ZombiesWon shift and screen shake (the port's ApplyBoardShift entityOffset / storm layer
    /// Position.X).</summary>
    public static int BoardOffsetX(float boardMx)
    {
        var mxi = (int)boardMx; // C++ truncation of the port's float (remapped) translation.
        return mxi > 0 ? ((mxi + 100) / 100) * -100 : (mxi / 100) * -100;
    }

    /// <summary>1051 DrawRain 3061: draw only when 3D acceleration is on and the intro preload
    /// has finished (CutScene::IsBeforePreloading: SCENE_LEVEL_INTRO &amp;&amp; !mPreloaded).</summary>
    public static bool RainDrawEnabled(bool accelerated, bool beforePreloading) =>
        accelerated && !beforePreloading;

    /// <summary>
    /// The original mBoard-&gt;mX during the adventure cutscene: CutScene mBoard-&gt;Move sets
    /// mX=-cameraX (4-10: +220 at t=0 -&gt; -380 at t=3500, +220 boardOffset=-200 / +300).
    /// In this port the drawn stage offset is -StageCameraX (widescreen-remapped) plus the
    /// house-entry BoardShiftX; DrawRain uses that same complete board mX instead of only
    /// BoardShiftX (visual review R141 F2).
    /// </summary>
    public static float BoardMx(float stageCameraX, float boardShiftX) => boardShiftX - stageCameraX;

    public static int RainFarOffsetX(int effectCounter) =>
        AnimateCurveInt(0, 100, ((effectCounter % 100) + 100) % 100, 0, -100);

    /// <summary>v1.1.6 V116: CN_V2 1.0.0.1051 PlantsVsZombies.exe DrawRain (0x426B90) computes
    /// far Y as curve_int(0,20, EC%20, -100, 0) (0x426C26..0x426C42: mov eax,esi; mov ecx,0x14;
    /// idiv -> edx=EC%20; the result is stored [esp+0x1c], loaded into esi as Y at 0x426C53 and
    /// pushed to DrawImage with edi=X). Far X is curve_int(0,100, EC%100, 0, -100)
    /// (0x426C07..0x426C24 -> ebx, edi=boardOffset+farX). The decompiled-source line
    /// `aImageY = aTimeOffsetXEst` does NOT match the shipped binary: 120 contiguous 60 fps
    /// CN_V2 frames fit far Y=curve(0,20,EC%20,-100,0) with mean z 23.68 vs 1.43 for
    /// farY=farX (and 4.72 for the EC%100-clamped source variant); model-free far folded
    /// shifts are (-2,+10)/(-1,+5) px per 60fps frame = left 100 px/s + down 500 px/s.
    /// Far Y moves +5 px/tick and wraps every 20 ticks (0.2 s) by -100 px, invisible over the
    /// 100 px tile lattice; 200 ms keyframe sampling (20 ticks) keeps EC%20 unchanged, so far Y
    /// looks static there (the v1.1.5 61-frame blind spot).</summary>
    public static int RainFarOffsetY(int effectCounter) =>
        AnimateCurveInt(0, 20, ((effectCounter % 20) + 20) % 20, -100, 0);

    // r141 review F-06: Challenge.cpp:2821-2822 calls the int-returning PvzpAnimateCurve overload
    // (FloatRoundToInt), not the float one: t=1 gives -1 and -97, not -0.6211/-96.9697.
    public static int RainNearOffsetX(int effectCounter) =>
        AnimateCurveInt(0, 161, ((effectCounter % 161) + 161) % 161, 0, -100);

    public static int RainNearOffsetY(int effectCounter) =>
        AnimateCurveInt(0, 33, ((effectCounter % 33) + 33) % 33, -100, 0);

    /// <summary>
    /// CN_V2 DrawRain images in source order: distant rain 9x7 (hor 9..1, ver 7..1, 100px,
    /// scale 1) at X = farX + 100*hor + boardOffsetX and Y = farY + 100*ver (farX =
    /// RainFarOffsetX, farY = RainFarOffsetY; binary 0x426C49..0x426C81, Y in esi / X in edi);
    /// then nearby rain 9x7 (hor 0..8, ver 0..6, X/Y scaled 1.5 with nearX/nearY; binary
    /// 0x426C83..0x426E7F).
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

    /// <summary>Final 1x draw position. Distant 1:1 tiles and nearby 1.5x tiles both draw at
    /// their source lattice position. The source TodBltMatrix 3D -0.5 is D3D7 pixel-centre
    /// compensation: the original CN_V2 reference frames empirically show the near pattern
    /// origin at 1.5*nearX (not 1.5*nearX-0.5) on screen, matching Godot linear sampling at
    /// pos (v1.1.5 V115-03 correction; see RainNearD3DOffset).</summary>
    public static (float X, float Y) RainTileDrawPosition(RainTile tile) => (tile.X, tile.Y);

    /// <summary>Wide-screen-only extension (original 4:3 has O=0 and keeps exactly the 126
    /// source tiles in source order). The same lattice/phase continues into the extra visible
    /// columns: far hor 0,-1,+10 and near hor -1,+9 (lead-approved v1.1.5). Extras are drawn
    /// behind the original 126 so the 4:3 draw order/geometry is untouched.</summary>
    public static RainTile[] EnumerateRainWideExtraTiles(int effectCounter, int boardOffsetX)
    {
        var extras = new List<RainTile>(7 * 5);
        var farX = RainFarOffsetX(effectCounter);
        var farY = RainFarOffsetY(effectCounter);
        foreach (var hor in new[] { 0, -1, 10 })
            for (var ver = 7; ver > 0; ver--)
                extras.Add(new RainTile(farX + 100 * hor + boardOffsetX, farY + 100 * ver, 1f));
        var nearX = RainNearOffsetX(effectCounter);
        var nearY = RainNearOffsetY(effectCounter);
        foreach (var hor in new[] { -1, 9 })
            for (var ver = 0; ver < 7; ver++)
                extras.Add(new RainTile(
                    (hor * 100 + nearX) * RainNearScale + boardOffsetX,
                    (ver * 100 + nearY) * RainNearScale,
                    RainNearScale));
        return extras.ToArray();
    }

    /// <summary>Sexy::Rand(float range) = (float)(NextNoAssert()/0x7FFFFFFF * range).</summary>
    public static float RandRangeFloat(Mt19937 rng, float min, float max)
    {
        if (rng is null) throw new ArgumentNullException(nameof(rng));
        if (min > max) throw new ArgumentOutOfRangeException(nameof(max));
        var draw = (float)(rng.NextUInt31() / 2147483647.0 * (max - min));
        return draw + min;
    }

    /// <summary>
    /// Challenge::UpdateRain 4826-4854 spawn cycle, faithful to the PvZ-Portable source order
    /// including its aSplashReanim overwrite:
    ///   RandRangeFloat x1, y1; alpha1 RandRangeInt(100,200); scale1 RandRangeFloat(.7,1.2);
    ///   x2, y2; alpha2 RandRangeInt(50,150); scale2 RandRangeFloat(.7,1.1);
    ///   x3, y3; alpha3 RandRangeInt(100,200); scale3 RandRangeFloat(.7,1.2);
    ///   mRainCounter = RandRangeInt(10,20).
    /// [S] assigns groups 2 and 3 alphas/scales through the same aSplashReanim (group 1):
    /// group1 ENDS WITH group3 alpha3/scale3; circle and the third splash keep defaults (255,1).
    /// All 13 shared board draws are consumed in this exact order regardless.
    /// </summary>
    public static StormRainRoll RollRainSpawn(Mt19937 rng)
    {
        var x1 = RandRangeFloat(rng, 40f, 740f);
        var y1 = RandRangeFloat(rng, 90f, 240f);
        var alpha1 = RandRangeInclusive(rng, 100, 200);
        var scale1 = RandRangeFloat(rng, 0.7f, 1.2f);
        var x2 = RandRangeFloat(rng, 40f, 740f);
        var y2 = RandRangeFloat(rng, 290f, 410f);
        var alpha2 = RandRangeInclusive(rng, 50, 150);
        var scale2 = RandRangeFloat(rng, 0.7f, 1.1f);
        var x3 = RandRangeFloat(rng, 40f, 740f);
        var y3 = RandRangeFloat(rng, 450f, 580f);
        var alpha3 = RandRangeInclusive(rng, 100, 200);
        var scale3 = RandRangeFloat(rng, 0.7f, 1.2f);
        var nextCounter = RandRangeInclusive(rng, 10, 20);
        // r2 N-01: source keeps returning the FIRST aSplashReanim pointer for all three
        // overrides. Group1 is overwritten twice (alpha1->alpha2->alpha3, scale1->scale2->scale3);
        // circle and the third splash are never assigned and keep Reanimator defaults (255, 1).
        _ = alpha1; _ = scale1; _ = alpha2; _ = scale2;
        return new StormRainRoll(new[]
        {
            new StormRainReanim(false, x1, y1, alpha3, scale3),
            new StormRainReanim(true, x2, y2, 255, 1f),
            new StormRainReanim(false, x3, y3, 255, 1f),
        }, nextCounter);
    }

    /// <summary>LawnApp::CanSpawnYetis (2423-2427) reduced to the single bool profile flag this port keeps:
    /// HasFinishedAdventure && (mFinishedAdventure &gt;= 2 || mLevel &gt;= 40).</summary>
    public static bool CanSpawnYetis(bool adventureFinished, int profileLevel) =>
        adventureFinished && profileLevel >= 40;
}
