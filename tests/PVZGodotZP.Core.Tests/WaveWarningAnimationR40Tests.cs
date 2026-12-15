using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r40 HugeWave warning animation: source MessageWidget MESSAGE_STYLE_HUGE_WAVE /
/// REANIM_TEXT_FADE_ON timing decoded from TextFadeOn.json and original 0x4594b0.
/// </summary>
public class WaveWarningAnimationR40Tests
{
    private const int EnLabelBytes = 38;

    [Fact]
    public void SourceConstants_MatchMessageWidgetHugeWaveStyle()
    {
        Assert.Equal("TextFadeOn", WaveWarningAnimation.ReanimName);
        Assert.Equal("anim_enter", WaveWarningAnimation.EnterAnimation);
        Assert.Equal("anim_leave", WaveWarningAnimation.LeaveAnimation);
        Assert.Equal("locator_text", WaveWarningAnimation.LocatorTrack);
        Assert.Equal(0x62, WaveWarningAnimation.ReanimationType);
        Assert.Equal(750, WaveWarningAnimation.DurationTicks);
        Assert.Equal(100, WaveWarningAnimation.SlideOffPaddingTicks);
        Assert.Equal(60f, WaveWarningAnimation.EnterAnimRate);
        Assert.Equal(40f, WaveWarningAnimation.LeaveAnimRateMax);
        Assert.Equal("A HUGE WAVE OF ZOMBIES IS APPROACHING!", WaveWarningAnimation.EnglishText);
        Assert.Equal(38, WaveWarningAnimation.EnglishText.Length);
        Assert.Equal(400f, WaveWarningAnimation.LocatorX);
        Assert.Equal(300f, WaveWarningAnimation.LocatorY);
        Assert.Equal(330f, WaveWarningAnimation.BaselineY);
    }

    [Fact]
    public void EnglishSlideOffTime_IsLenPlus100_AndLeavesAtTick612()
    {
        Assert.Equal(138, WaveWarningAnimation.SlideOffTime(EnLabelBytes));
        Assert.Equal(612, WaveWarningAnimation.LeaveStartTick(EnLabelBytes));
        // Original strlen counts UTF-8 bytes; the CN control glyph U+0001 is one byte.
        Assert.Equal(101, WaveWarningAnimation.SlideOffTime(1));
        Assert.Equal(649, WaveWarningAnimation.LeaveStartTick(1));
    }

    [Fact]
    public void BeforeFirstUpdate_IsTransparentFrameZero_AndStartsFullySpread()
    {
        foreach (var glyph in new[] { 0, 1, 20, 37 })
        {
            var state = WaveWarningAnimation.Evaluate(glyph, 0, EnLabelBytes);
            Assert.True(state.Entering);
            Assert.False(state.Leaving);
            Assert.Equal(0f, state.AnimTime);
            Assert.Equal(0f, state.FramePosition);
            Assert.Equal(2.003f, state.ScaleX, 4);
            Assert.Equal(2.003f, state.ScaleY, 4);
            Assert.Equal(0f, state.Alpha);
            Assert.Equal(1f, state.SlideStretch);
            Assert.False(state.Visible);
        }
    }

    [Fact]
    public void Enter_AdvancesAtRate60Over20Frames_SaturatesAtTick34()
    {
        // Update 1: mAnimTime = .01*60/20 = .03, frame 0 + .03*19 = .57.
        var first = WaveWarningAnimation.Evaluate(0, 1, EnLabelBytes);
        Assert.True(first.Entering);
        Assert.Equal(0.03f, first.AnimTime, 5);
        Assert.Equal(0.57f, first.FramePosition, 4);
        Assert.Equal(1.98248f, first.ScaleX, 4);
        Assert.Equal(0.0285f, first.Alpha, 4);
        Assert.Equal(0.97f, first.SlideStretch, 5);
        Assert.True(first.Visible);

        // Update 33: still interpolating between locator frames 18 and 19.
        var near = WaveWarningAnimation.Evaluate(0, 33, EnLabelBytes);
        Assert.Equal(0.99f, near.AnimTime, 5);
        Assert.Equal(18.81f, near.FramePosition, 4);
        Assert.True(near.Entering);
        Assert.InRange(near.ScaleX, 1.0011f, 1.04f);
        Assert.InRange(near.Alpha, 0.95f, 1f);
        Assert.Equal(0.01f, near.SlideStretch, 4);

        // Exactly 34 ticks = 0.34 s (source nominal ~.333 s of 20 frames at 60fps), held at f19.
        foreach (var tick in new[] { 34, 35, 100, 300, 611 })
        {
            var state = WaveWarningAnimation.Evaluate(0, tick, EnLabelBytes);
            Assert.True(state.Entering);
            Assert.Equal(1f, state.AnimTime);
            Assert.Equal(19f, state.FramePosition, 4);
            Assert.Equal(1.001f, state.ScaleX, 4);
            Assert.Equal(1.001f, state.ScaleY, 4);
            Assert.Equal(1f, state.Alpha);
            Assert.Equal(0f, state.SlideStretch);
            Assert.True(state.Visible);
        }
    }

    [Fact]
    public void All38GlyphsShareEnterSample_OnlyPenOffsetsDifferInRenderer()
    {
        for (var glyph = 1; glyph < EnLabelBytes; glyph++)
        {
            foreach (var tick in new[] { 0, 1, 12, 24, 34, 611 })
            {
                var reference = WaveWarningAnimation.Evaluate(0, tick, EnLabelBytes);
                var other = WaveWarningAnimation.Evaluate(glyph, tick, EnLabelBytes);
                Assert.Equal(reference.AnimTime, other.AnimTime);
                Assert.Equal(reference.FramePosition, other.FramePosition);
                Assert.Equal(reference.ScaleX, other.ScaleX);
                Assert.Equal(reference.Alpha, other.Alpha);
                Assert.Equal(reference.SlideStretch, other.SlideStretch);
            }
        }
    }

    [Fact]
    public void Leave_StartsAt612_ThenRate40FadesOnlyInFinalFourFrames()
    {
        var boundary = WaveWarningAnimation.Evaluate(0, 612, EnLabelBytes);
        Assert.True(boundary.Leaving);
        Assert.False(boundary.Entering);
        Assert.Equal(0f, boundary.AnimTime);
        Assert.Equal(19f, boundary.FramePosition, 4);
        Assert.Equal(1.001f, boundary.ScaleX, 4);
        Assert.Equal(1f, boundary.Alpha);
        Assert.Equal(0f, boundary.SlideStretch);

        var next = WaveWarningAnimation.Evaluate(0, 613, EnLabelBytes);
        Assert.True(next.Leaving);
        Assert.Equal(0.4f / 21f, next.AnimTime, 5);
        Assert.Equal(19f + 20f * 0.4f / 21f, next.FramePosition, 4);
        Assert.Equal(1.001f, next.ScaleX, 4);
        Assert.Equal(1f, next.Alpha);

        // f19..f35 hold alpha 1 at constant scale; f36..f39 are 1/.75/.5/.25/0.
        var hold = WaveWarningAnimation.Evaluate(0, 648, EnLabelBytes);
        Assert.InRange(hold.FramePosition, 32f, 33f);
        Assert.Equal(1f, hold.Alpha);

        WaveWarningAnimation.SampleLocator(38f, out var qScale, out _, out var qAlpha);
        Assert.Equal(1.001f, qScale, 4);
        Assert.Equal(0.25f, qAlpha, 4);

        var fade = WaveWarningAnimation.Evaluate(0, 657, EnLabelBytes);
        Assert.Equal(36.142857f, fade.FramePosition, 3);
        Assert.Equal(0.75f - 0.25f * (36.142857f - 36f), fade.Alpha, 4);
        Assert.Equal(1.001f, fade.ScaleX, 4);

        var almostGone = WaveWarningAnimation.Evaluate(0, 664, EnLabelBytes);
        Assert.Equal(38.809523f, almostGone.FramePosition, 3);
        Assert.Equal(0.25f * (1f - 0.809523f), almostGone.Alpha, 4);
        Assert.True(almostGone.Visible);

        // 53 updates after tick 612 -> mAnimTime 53*.4/21 > 1 -> clamped at locator frame 39 (alpha 0).
        foreach (var tick in new[] { 665, 666, 700, 749, 750 })
        {
            var gone = WaveWarningAnimation.Evaluate(0, tick, EnLabelBytes);
            Assert.True(gone.Leaving);
            Assert.Equal(1f, gone.AnimTime);
            Assert.Equal(39f, gone.FramePosition, 4);
            Assert.Equal(0f, gone.Alpha);
            Assert.Equal(1.001f, gone.ScaleX, 4);
            Assert.False(gone.Visible);
        }
    }

    [Fact]
    public void LocatorKeyframes_MatchDecodedTextFadeOnCurve()
    {
        WaveWarningAnimation.SampleLocator(0f, out var s0, out _, out var a0);
        Assert.Equal(2.003f, s0, 4);
        Assert.Equal(0f, a0, 4);
        WaveWarningAnimation.SampleLocator(1f, out var s1, out _, out var a1);
        Assert.Equal(1.967f, s1, 4);
        Assert.Equal(0.05f, a1, 4);
        WaveWarningAnimation.SampleLocator(12f, out var s12, out _, out var a12);
        Assert.Equal(1.576f, s12, 4);
        Assert.Equal(0.63f, a12, 4);
        WaveWarningAnimation.SampleLocator(19f, out var s19, out var sy19, out var a19);
        Assert.Equal(1.001f, s19, 4);
        Assert.Equal(s19, sy19);
        Assert.Equal(1f, a19, 4);
        foreach (var f in new[] { 20f, 27.5f, 35f, 36f, 37f, 38f })
        {
            WaveWarningAnimation.SampleLocator(f, out var sf, out _, out _);
            Assert.Equal(1.001f, sf, 4);
        }
        WaveWarningAnimation.SampleLocator(35f, out _, out _, out var beforeFade);
        Assert.Equal(1f, beforeFade, 4);
        WaveWarningAnimation.SampleLocator(36f, out _, out _, out var at36);
        Assert.Equal(0.75f, at36, 4);
        WaveWarningAnimation.SampleLocator(37f, out _, out _, out var at37);
        Assert.Equal(0.5f, at37, 4);
        WaveWarningAnimation.SampleLocator(38f, out _, out _, out var at38);
        Assert.Equal(0.25f, at38, 4);
        WaveWarningAnimation.SampleLocator(39f, out _, out _, out var at39);
        Assert.Equal(0f, at39, 4);
    }

    [Fact]
    public void GenericLeaveRate_KeepsOriginalCharIndexLagBeyond50Glyphs()
    {
        Assert.Equal(0f, WaveWarningAnimation.LeaveAnimRate(0, 0));
        for (var glyph = 0; glyph < EnLabelBytes; glyph++)
            Assert.Equal(40f, WaveWarningAnimation.LeaveAnimRate(1, glyph));
        Assert.Equal(32f, WaveWarningAnimation.LeaveAnimRate(1, 60), 4);
        Assert.Equal(40f, WaveWarningAnimation.LeaveAnimRate(2, 60), 4);
        Assert.Equal(0f, WaveWarningAnimation.LeaveAnimRate(1, 100));
        // A 120-byte label slides off 220 ticks early (leave at 530); compare its first leave update.
        var slower = WaveWarningAnimation.Evaluate(60, 531, 120);
        var normal = WaveWarningAnimation.Evaluate(0, 531, 120);
        Assert.True(slower.AnimTime < normal.AnimTime);
        Assert.Equal(0.01f * 32f / 21f, slower.AnimTime, 6);
    }

    [Fact]
    public void ChineseBakedControlGlyph_OneByteLabel_LeavesAt649()
    {
        var holdAt648 = WaveWarningAnimation.Evaluate(0, 648, 1);
        Assert.True(holdAt648.Entering);
        Assert.Equal(1f, holdAt648.Alpha);
        var boundary = WaveWarningAnimation.Evaluate(0, 649, 1);
        Assert.True(boundary.Leaving);
        Assert.Equal(0f, boundary.AnimTime);
        Assert.Equal(19f, boundary.FramePosition, 4);
        Assert.Equal(1f, boundary.Alpha);
        var next = WaveWarningAnimation.Evaluate(0, 650, 1);
        Assert.Equal(19f + 20f * 0.4f / 21f, next.FramePosition, 4);
        var stillVisible = WaveWarningAnimation.Evaluate(0, 701, 1);
        Assert.Equal(38.809523f, stillVisible.FramePosition, 3);
        Assert.InRange(stillVisible.Alpha, 0.04f, 0.05f);
        var gone = WaveWarningAnimation.Evaluate(0, 702, 1);
        Assert.Equal(1f, gone.AnimTime);
        Assert.Equal(0f, gone.Alpha);
    }
}
