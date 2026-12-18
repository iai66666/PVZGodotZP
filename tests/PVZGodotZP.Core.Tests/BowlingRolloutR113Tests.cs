using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r113: right-edge despawn of Wall-nut Bowling rolling nuts. 4:3 keeps the original hard 800;
/// 16:9 (real visible content right 933 at the measured 1066x600 logical viewport) moves the cull
/// to the visible world right + the measured rolling Wall-nut radius. No data/RNG/hit rule here.
/// </summary>
public class BowlingRolloutR113Tests
{
    // Continuous interpolated anim_face frames 43..55 of the shipped Wallnut.reanim, opaque
    // Wallnut_body.png (100x100, alpha bbox x=8..93,y=0..99) scaled ~0.70x0.718 and rotated
    // 0..360 deg: root-relative horizontal envelope [-4.91, +93.21] = 98.12 px wide.
    private const float MeasuredLeft = -4.91f;
    private const float MeasuredRight = 93.21f;

    // Real 16:9 Expand windows (1280x720 and 1920x1080) measure the 1066x600 logical viewport
    // (Godot rounds the fractional visible width to 1066); the centered 800x600 content root
    // sits at O=133 so the visible span is [-133, 933], exactly the real logical screen width.
    private const float WideVisibleWorldRight = 933f;

    [Fact]
    public void FourThree_KeepsTheOriginalHard800Boundary()
    {
        Assert.Equal(800f, BowlingRules.LegacyDespawnRight);
        Assert.Equal(800f, BowlingRules.DespawnRight(800f));
        Assert.Equal(800f, BowlingRules.DespawnRight(0f));
        Assert.Equal(800f, BowlingRules.DespawnRight(799.99f));
        Assert.Equal(800f, BowlingRules.DespawnRight(-133f));
    }

    [Fact]
    public void Widescreen_AddsTheMeasuredNutRadiusToTheRealVisibleRightEdge()
    {
        Assert.Equal(50f, BowlingRules.NutRadius);
        var boundary = BowlingRules.DespawnRight(WideVisibleWorldRight);
        Assert.Equal(WideVisibleWorldRight + 50f, boundary, 3);
        Assert.Equal(983f, boundary, 3);
        // 16:9 extension is +183 world px over the legacy 800 cull.
        Assert.Equal(183f, boundary - 800f, 3);
    }

    [Fact]
    public void Radius_CoversTheWholeInterpolatedRollEnvelope()
    {
        var measuredRadius = (MeasuredRight - MeasuredLeft) * 0.5f;
        Assert.InRange(measuredRadius, 49.05f, 49.07f);
        Assert.True(BowlingRules.NutRadius >= measuredRadius,
            $"radius {BowlingRules.NutRadius} must cover measured {measuredRadius}");
    }

    [Fact]
    public void AtTheWideBoundary_TheBodyHasAlreadyLeftTheVisibleRightEdge()
    {
        // When nut.X first exceeds the boundary (<= 1 tick of overshoot), the leftmost visible
        // body pixel is still MeasuredLeft relative to the nut root: it must already be right
        // of the visible edge. At the legacy 800 cull the same body was still fully on screen:
        var wideBoundary = BowlingRules.DespawnRight(WideVisibleWorldRight);
        Assert.True(wideBoundary + MeasuredLeft > WideVisibleWorldRight,
            $"leftmost body x {wideBoundary + MeasuredLeft} must be > visible right {WideVisibleWorldRight}");
        const float legacyLastAliveRoot = 800f;
        Assert.True(legacyLastAliveRoot + MeasuredRight < WideVisibleWorldRight,
            "the old 800 cull removed the nut while its whole body was inside the 16:9 screen");
    }

    [Fact]
    public void Boundary_IgnoresNonPositiveOrLegacyOnlyValues()
    {
        Assert.Equal(800f, BowlingRules.DespawnRight(float.NaN));
        Assert.Equal(800f, BowlingRules.DespawnRight(float.NegativeInfinity));
        Assert.Equal(950f, BowlingRules.DespawnRight(900f));
    }
}
