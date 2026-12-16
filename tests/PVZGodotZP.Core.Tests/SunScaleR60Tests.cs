using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60 sun coin value→size contract. Original Coin::GetSunScale only has three type anchors
/// (GOTY Coin.cpp:1295-1298: SMALLSUN .5 / SUN 1 / LARGESUN 2); the user requirement extends
/// them to a generic strictly increasing curve over every integer sun value while keeping
/// 15/25/50 exact. Pure rules only; the real LevelRuntime / SunSprite window probe
/// (R60SunCardProbe) checks production, growth, collection and rendered sizes.
/// </summary>
public class SunScaleR60Tests
{
    [Fact]
    public void OriginalAnchors_AreExact()
    {
        Assert.Equal(0.5f, SunCoinRules.SunScaleForValue(15));
        Assert.Equal(1.0f, SunCoinRules.SunScaleForValue(25));
        Assert.Equal(2.0f, SunCoinRules.SunScaleForValue(50));
    }

    [Fact]
    public void SmallSun15_IsClearlySmallerThan25()
    {
        var small = SunCoinRules.SunScaleForValue(15);
        var normal = SunCoinRules.SunScaleForValue(25);
        Assert.True(small < normal * 0.55f, $"small={small} normal={normal}");
        Assert.True(SunCoinRules.PlantInitialScaleForValue(15) < SunCoinRules.PlantInitialScaleForValue(25));
    }

    [Fact]
    public void CurveAnchors_AreConfiguredInAscendingOrderWithOriginalPoints()
    {
        var anchors = SunCoinRules.ValueScaleAnchors;
        Assert.True(anchors.Count >= 4);
        for (var i = 0; i < anchors.Count; i++)
        {
            Assert.True(float.IsFinite(anchors[i].Scale) && anchors[i].Scale > 0f);
            Assert.Equal(anchors[i].Scale, SunCoinRules.SunScaleForValue(anchors[i].Value));
            if (i > 0)
            {
                Assert.True(anchors[i].Value > anchors[i - 1].Value);
                Assert.True(anchors[i].Scale > anchors[i - 1].Scale);
            }
        }
        Assert.Contains(anchors, p => p.Value == 15 && p.Scale == 0.5f);
        Assert.Contains(anchors, p => p.Value == 25 && p.Scale == 1.0f);
        Assert.Contains(anchors, p => p.Value == 50 && p.Scale == 2.0f);
    }

    [Theory]
    [InlineData(20, 0.75f)]   // 15..25 linear: .5 + (20-15)*(.5/10)
    [InlineData(40, 1.60f)]   // 25..50 linear: 1 + (40-25)*(1/25)
    [InlineData(51, 2.04f)]   // above the last anchor: last segment slope
    [InlineData(75, 3.00f)]
    [InlineData(100, 4.00f)]
    [InlineData(123, 4.92f)]  // reported r60 value: 2 + (123-50)*.04 = 123/25
    public void PiecewiseCurve_InterpolatesAndExtrapolates(int value, float expected)
    {
        Assert.Equal(expected, SunCoinRules.SunScaleForValue(value), 5);
    }

    [Fact]
    public void EveryPositiveInteger_HasItsOwnStrictlyIncreasingSize()
    {
        var previous = 0f;
        for (var value = 1; value <= 200_000; value++)
        {
            var scale = SunCoinRules.SunScaleForValue(value);
            Assert.True(float.IsFinite(scale) && scale > previous,
                $"value={value} scale={scale:R} previous={previous:R}");
            previous = scale;
        }
        // Beyond the linear extrapolation range the float output stays finite and increasing.
        Assert.True(float.IsFinite(SunCoinRules.SunScaleForValue(int.MaxValue)));
        Assert.True(SunCoinRules.SunScaleForValue(int.MaxValue) > SunCoinRules.SunScaleForValue(1_000_000));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public void NonPositiveValues_DefensivelyUseSmallestAnchor(int value)
    {
        Assert.Equal(SunCoinRules.SunScaleForValue(1), SunCoinRules.SunScaleForValue(value));
        Assert.True(SunCoinRules.SunScaleForValue(value) > 0f);
    }

    [Theory]
    [InlineData(1, 0.04f)]
    [InlineData(15, 0.20f)]
    [InlineData(25, 0.40f)]
    [InlineData(50, 0.80f)]
    [InlineData(123, 1.968f)]
    public void ProducedInitialScale_IsPointFourTimesValueScale(int value, float expected)
    {
        Assert.Equal(expected, SunCoinRules.PlantInitialScaleForValue(value), 5);
        Assert.Equal(0.4f * SunCoinRules.SunScaleForValue(value), SunCoinRules.PlantInitialScaleForValue(value), 6);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(123)]
    [InlineData(100)]
    public void ProducedGrowth_AddsPoint02PerTickUntilValueTarget_AndSnapsLegacyOversized(int value)
    {
        var target = SunCoinRules.SunScaleForValue(value);
        var start = SunCoinRules.PlantInitialScaleForValue(value);
        var expectedSteps = (int)Math.Ceiling((target - (double)start) / SunCoinRules.PlantScaleStep - 1e-6);
        var scale = start;
        var steps = 0;
        while (scale < target && steps < 100000)
        {
            var next = SunCoinRules.GrowProducedScale(scale, value);
            Assert.True(next >= scale, $"grow must not shrink value={value} at step {steps}: {scale} -> {next}");
            Assert.True(next <= target + 1e-6f, $"grow must not overshoot value={value} at step {steps}: {next} > {target}");
            Assert.True(next - scale <= SunCoinRules.PlantScaleStep + 1e-5f);
            scale = next;
            steps++;
        }
        Assert.Equal(target, scale);
        // Float32 accumulation of +0.02f can leave the running sum a hair below the target,
        // so the exact target is reached on the next tick at the latest (same as original C++).
        Assert.InRange(steps, expectedSteps, expectedSteps + 1);
        Assert.Equal(target, SunCoinRules.GrowProducedScale(target, value));
        Assert.Equal(target, SunCoinRules.GrowProducedScale(target + 0.5f, value)); // pre-r60 saved sun snaps to its value's cap
    }

    [Fact]
    public void ProducedGrowth_SmallSunStopsAtHalf_NotOne()
    {
        var scale = SunCoinRules.PlantInitialScaleForValue(15);
        Assert.Equal(0.2f, scale);
        for (var i = 0; i < 100; i++)
            scale = SunCoinRules.GrowProducedScale(scale, 15);
        Assert.Equal(0.5f, scale);
        Assert.True(scale < SunCoinRules.PlantFinalScale);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(123)]
    public void CollectedScale_IsDistanceClampTimesValueScale(int value)
    {
        var full = SunCoinRules.SunScaleForValue(value);
        // dist*0.05 clamped to [0.5, 1] then multiplied by GetSunScale(value).
        foreach (var distance in new[] { 0f, 5f, 9.99f })
            Assert.Equal(0.5f * full, SunCoinRules.CollectedScaleForValue(value, distance), 5);
        Assert.Equal(0.75f * full, SunCoinRules.CollectedScaleForValue(value, 15f), 5);
        Assert.Equal(full, SunCoinRules.CollectedScaleForValue(value, 20f), 5);
        Assert.Equal(full, SunCoinRules.CollectedScaleForValue(value, 500f), 5);
    }

    [Fact]
    public void CollectedScale_PreservesValueOrdering_AndReports123()
    {
        int[] values = { 15, 25, 50, 123 };
        foreach (var distance in new[] { 0f, 7f, 15f, 25f })
        {
            var scales = values.Select(v => SunCoinRules.CollectedScaleForValue(v, distance)).ToArray();
            for (var i = 1; i < scales.Length; i++)
                Assert.True(scales[i] > scales[i - 1], $"distance={distance} scales=[{string.Join(",", scales)}]");
        }
        Assert.Equal(0.25f, SunCoinRules.CollectedScaleForValue(15, 10f), 5);
        Assert.Equal(0.50f, SunCoinRules.CollectedScaleForValue(25, 10f), 5);
        Assert.Equal(1.00f, SunCoinRules.CollectedScaleForValue(50, 10f), 5);
        Assert.Equal(2.46f, SunCoinRules.CollectedScaleForValue(123, 10f), 5);
        Assert.Equal(4.92f, SunCoinRules.CollectedScaleForValue(123, 20f), 5);
    }
}

/// <summary>
/// r60 card-face data: every original SeedPacket::DrawSeedPacket cached-plant layout branch
/// (GOTY SeedPacket.cpp:327-454 + the unconditional +1 y at :546-547) must be present as
/// data for the corresponding plants.json card. Frame geometry uses the renderer's documented
/// formula: 60x60 default cached frame at (-5,-1), relative scale and anchor deltas on top.
/// </summary>
public class CardArtLayoutR60Tests
{
    private static CardIdentity Card(string id) => CardCatalog.Default.Get(id);

    private static (float X, float Y, float W, float H) BaseFrame(CardIdentity c)
    {
        var sx = c.ArtScaleX * c.ActorArtScaleX;
        var sy = c.ArtScaleY * c.ActorArtScaleY;
        var ox = c.ArtOffsetX + c.ActorArtOffsetX;
        var oy = c.ArtOffsetY + c.ActorArtOffsetY;
        return (SeedPacketLayout.PlantOffsetX + ox - SeedPacketLayout.CachedFramePadding * SeedPacketLayout.PlantScale * sx,
            SeedPacketLayout.PlantOffsetY + oy - SeedPacketLayout.CachedFramePadding * SeedPacketLayout.PlantScale * sy,
            SeedPacketLayout.PlantFrameScreenWidth * sx,
            SeedPacketLayout.PlantFrameScreenHeight * sy);
    }

    [Theory]
    [InlineData("FUME_SHROOM")]
    [InlineData("DOOM_SHROOM")]
    [InlineData("SQUASH")]
    [InlineData("TANGLE_KELP")]
    [InlineData("PLANTERN")]
    public void OriginalSharedNightGroup_IsPointEightAtDelta3Comma4_48x48At0Comma5(string id)
    {
        var c = Card(id);
        Assert.True(c.HasActorArtOverride);
        Assert.Equal(0.8f, c.ActorArtScaleX, 4);
        Assert.Equal(0.8f, c.ActorArtScaleY, 4);
        Assert.Equal(3.0f, c.ActorArtOffsetX, 4);
        Assert.Equal(4.0f, c.ActorArtOffsetY, 4);
        Assert.Equal((0f, 5f, 48f, 48f), BaseFrame(c));
    }

    [Fact]
    public void GraveBuster_OriginalScalePoint4Offset10Comma15Plus1_IsPoint8AtDelta5Comma7_48x48At2Comma8()
    {
        var c = Card("GRAVE_BUSTER");
        Assert.True(c.HasActorArtOverride);
        Assert.Equal(0.8f, c.ActorArtScaleX, 4);
        Assert.Equal(0.8f, c.ActorArtScaleY, 4);
        Assert.Equal(5.0f, c.ActorArtOffsetX, 4);
        Assert.Equal(7.0f, c.ActorArtOffsetY, 4);
        Assert.Equal((2f, 8f, 48f, 48f), BaseFrame(c));
    }

    [Theory]
    [InlineData("GLOOM_SHROOM", 0.9f, 2f, 6f)]
    [InlineData("MAGNET_SHROOM", 1.0f, 0f, 4f)]
    [InlineData("CACTUS", 1.0f, 4f, 5f)]
    [InlineData("COFFEE_BEAN", 1.1f, -5f, 1f)]
    [InlineData("CATTAIL", 0.9f, 3f, 5f)]
    [InlineData("UMBRELLA_LEAF", 1.0f, 0f, 2f)]
    [InlineData("SPLIT_PEA", 0.9f, 7f, 4f)]
    [InlineData("STARFRUIT", 1.0f, 1f, 0f)]
    [InlineData("GATLING_PEA", 1.0f, -3f, 0f)]
    public void RemainingOriginalLayoutBranches_ArePresentAsData(string id, float scale, float dx, float dy)
    {
        var c = Card(id);
        Assert.True(c.HasActorArtOverride);
        Assert.Equal(scale, c.ActorArtScaleX, 4);
        Assert.Equal(scale, c.ActorArtScaleY, 4);
        Assert.Equal(dx, c.ActorArtOffsetX, 4);
        Assert.Equal(dy, c.ActorArtOffsetY, 4);
    }

    [Theory]
    [InlineData("PUFF_SHROOM")]
    [InlineData("SUN_SHROOM")]
    [InlineData("SCAREDY_SHROOM")]
    [InlineData("ICE_SHROOM")]
    public void NightPlantsWithOriginalDefaultLayout_StayDefault(string id)
    {
        var c = Card(id);
        Assert.False(c.HasActorArtOverride);
        Assert.Equal(( -5f, -1f, 60f, 60f), BaseFrame(c));
    }

    [Fact]
    public void HypnoShroom_OriginalOverrideStays()
    {
        var c = Card("HYPNO_SHROOM");
        Assert.Equal((0f, 5f, 48f, 48f), BaseFrame(c));
    }
}