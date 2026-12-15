using System;

namespace PVZGodotZP.Core;

/// <summary>
/// One glyph's sampled MessageWidget REANIM_TEXT_FADE_ON state at a given 100 Hz warning age.
/// AnimTime is the normalized Reanimation::mAnimTime (0..1); FramePosition is the locator_text
/// frame position in the full 40-frame TextFadeOn timeline (0..39).
/// </summary>
public readonly record struct WaveWarningGlyphState(
    int GlyphIndex,
    float AnimTime,
    float FramePosition,
    float ScaleX,
    float ScaleY,
    float Alpha,
    float SlideStretch,
    bool Entering,
    bool Leaving)
{
    public bool Visible => Alpha > 0f;
}

/// <summary>
/// Generic HugeWave warning animation model: MessageWidget MESSAGE_STYLE_HUGE_WAVE (source
/// REANIM_TEXT_FADE_ON, type 0x62, reanim/TextFadeOn.reanim) as decoded in
/// work/pvz_research/rebuild/r6_en/reanim_all/TextFadeOn.json.
///
/// The style lasts 750 updates at 100 Hz. LayoutReanimText gives every glyph its own copy of
/// the reanim and mSlideOffTime = strlen(label bytes) + 100. While mDuration &gt; mSlideOffTime
/// each glyph plays anim_enter (frames 0..19, 20 frames) at mAnimRate 60: mAnimTime advances
/// by 0.01*60/20 per update, and the locator transform is sampled at start + mAnimTime*19.
/// When mDuration == mSlideOffTime each glyph switches to anim_leave (frames 19..39, 21
/// frames); the next updates use the linear rate curve(0..50, (slideOff-duration)*100 -
/// charIndex, 0..40) and sample at 19 + mAnimTime*20. During the enter window the renderer
/// also slides each glyph by (1-mAnimTime) times its centered pen offset. All values are
/// stateless functions of the runtime warning age, so 30/60 fps and seek agree.
/// </summary>
public static class WaveWarningAnimation
{
    public const string ReanimName = "TextFadeOn";
    public const string EnterAnimation = "anim_enter";
    public const string LeaveAnimation = "anim_leave";
    public const string LocatorTrack = "locator_text";
    public const int ReanimationType = 0x62;
    /// <summary>MessageWidget mDuration for MESSAGE_STYLE_HUGE_WAVE (100 Hz updates).</summary>
    public const int DurationTicks = 750;
    /// <summary>LayoutReanimText: mSlideOffTime = strlen(label) + 100.</summary>
    public const int SlideOffPaddingTicks = 100;
    public const int EnterFirstFrame = 0;
    public const int EnterLastFrame = 19;
    public const int LeaveFirstFrame = 19;
    public const int LeaveLastFrame = 39;
    public const int EnterFrameCount = 20;
    public const int LeaveFrameCount = 21;
    public const float SecondsPerUpdate = 0.01f;
    public const float EnterAnimRate = 60f;
    public const float LeaveAnimRateMax = 40f;
    public const float EnterRateCurveEnd = 50f;
    public const float LocatorX = 400f;
    public const float LocatorY = 300f;
    /// <summary>thePosY (330) combined with locator y 300 and BOARD_HEIGHT/2 300 in DrawReanimatedText.</summary>
    public const float BaselineY = 330f;
    public const string EnglishText = "A HUGE WAVE OF ZOMBIES IS APPROACHING!";

    // TextFadeOn.json / locator_text. Frames 0..19 shrink 2.003 -> 1.001 while fading in;
    // 20..35 hold; 36..39 fade alpha 1 -> .75 -> .5 -> .25 -> 0 at unchanged scale 1.001.
    private static readonly float[] LocatorScale =
    {
        2.003f, 1.967f, 1.933f, 1.899f, 1.866f, 1.834f, 1.802f, 1.770f, 1.735f, 1.700f,
        1.663f, 1.622f, 1.576f, 1.524f, 1.464f, 1.395f, 1.316f, 1.224f, 1.119f, 1.001f,
        1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f,
        1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f, 1.001f,
    };

    private static readonly float[] LocatorAlpha =
    {
        0.00f, 0.05f, 0.11f, 0.16f, 0.21f, 0.26f, 0.32f, 0.37f, 0.42f, 0.47f,
        0.53f, 0.58f, 0.63f, 0.68f, 0.74f, 0.79f, 0.84f, 0.89f, 0.95f, 1.00f,
        1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f,
        1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 0.75f, 0.50f, 0.25f, 0.00f,
    };

    /// <summary>mLabel byte length + 100 (original uses strlen, not the glyph count).</summary>
    public static int SlideOffTime(int labelUtf8ByteLength) =>
        Math.Max(0, labelUtf8ByteLength) + SlideOffPaddingTicks;

    /// <summary>Elapsed ticks at which mDuration == mSlideOffTime (EN 38 bytes: 750-138 = 612).</summary>
    public static int LeaveStartTick(int labelUtf8ByteLength) =>
        DurationTicks - SlideOffTime(labelUtf8ByteLength);

    /// <summary>Enter mAnimTime after <paramref name="elapsedTicks"/> updates at mAnimRate 60.</summary>
    public static float EnterAnimTime(int elapsedTicks) =>
        Math.Clamp(elapsedTicks * SecondsPerUpdate * EnterAnimRate / EnterFrameCount, 0f, 1f);

    /// <summary>
    /// Leave-rate AnimateCurve(0, 50, (slideOffTime-duration)*100 - charIndex, 0, 40).
    /// updateAfterLeaveStart is the number of updates since the mDuration == mSlideOffTime update;
    /// at updateAfterLeaveStart 0 the rate is 0. For the 38-character EN warning every glyph
    /// saturates at 40 from updateAfterLeaveStart 1; taller/generic labels keep the char-index lag.
    /// </summary>
    public static float LeaveAnimRate(int updateAfterLeaveStart, int glyphIndex)
    {
        if (updateAfterLeaveStart <= 0)
            return 0f;
        var age = updateAfterLeaveStart * 100f - glyphIndex;
        if (age <= 0f)
            return 0f;
        if (age >= EnterRateCurveEnd)
            return LeaveAnimRateMax;
        return age * LeaveAnimRateMax / EnterRateCurveEnd;
    }

    /// <summary>Sample locator_text at a continuous frame position (linear between keyframes).</summary>
    public static void SampleLocator(float framePosition, out float scaleX, out float scaleY, out float alpha)
    {
        var frame = Math.Clamp(framePosition, EnterFirstFrame, LeaveLastFrame);
        var before = (int)MathF.Floor(frame);
        if (before >= LeaveLastFrame)
        {
            scaleX = LocatorScale[LeaveLastFrame];
            scaleY = scaleX;
            alpha = LocatorAlpha[LeaveLastFrame];
            return;
        }
        var fraction = frame - before;
        scaleX = LocatorScale[before] + (LocatorScale[before + 1] - LocatorScale[before]) * fraction;
        scaleY = scaleX;
        alpha = LocatorAlpha[before] + (LocatorAlpha[before + 1] - LocatorAlpha[before]) * fraction;
    }

    /// <summary>
    /// Sample one glyph's TextFadeOn controller at warning age <paramref name="elapsedTicks"/>
    /// (0 = immediately after SetLabel, before its first Update). Every glyph shares alpha/scale;
    /// only the leave update rate depends on the glyph index.
    /// </summary>
    public static WaveWarningGlyphState Evaluate(int glyphIndex, int elapsedTicks, int labelUtf8ByteLength)
    {
        if (glyphIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(glyphIndex));
        if (elapsedTicks <= 0)
        {
            SampleLocator(EnterFirstFrame, out var startScale, out _, out var startAlpha);
            return new WaveWarningGlyphState(glyphIndex, 0f, EnterFirstFrame, startScale, startScale,
                startAlpha, 1f, Entering: true, Leaving: false);
        }

        var leaveStart = LeaveStartTick(labelUtf8ByteLength);
        // A label longer than the style duration never reaches mDuration == mSlideOffTime.
        if (leaveStart <= 0 || elapsedTicks < leaveStart)
        {
            var enterTime = EnterAnimTime(elapsedTicks);
            var enterFrame = EnterFirstFrame + enterTime * (EnterFrameCount - 1);
            SampleLocator(enterFrame, out var enterScale, out _, out var enterAlpha);
            return new WaveWarningGlyphState(glyphIndex, enterTime, enterFrame, enterScale, enterScale,
                enterAlpha, 1f - enterTime, Entering: true, Leaving: false);
        }

        var leaveSteps = elapsedTicks - leaveStart;
        if (leaveSteps == 0)
        {
            SampleLocator(LeaveFirstFrame, out var leaveScale, out _, out var leaveAlpha);
            return new WaveWarningGlyphState(glyphIndex, 0f, LeaveFirstFrame, leaveScale, leaveScale,
                leaveAlpha, 0f, Entering: false, Leaving: true);
        }

        var leaveTime = 0f;
        for (var step = 1; step <= leaveSteps; step++)
        {
            leaveTime += SecondsPerUpdate * LeaveAnimRate(step, glyphIndex) / LeaveFrameCount;
            if (leaveTime >= 1f)
            {
                leaveTime = 1f;
                break;
            }
        }
        var leaveFrame = LeaveFirstFrame + leaveTime * (LeaveFrameCount - 1);
        SampleLocator(leaveFrame, out var endScale, out _, out var endAlpha);
        return new WaveWarningGlyphState(glyphIndex, leaveTime, leaveFrame, endScale, endScale,
            endAlpha, 0f, Entering: false, Leaving: true);
    }
}
