namespace PVZGodotZP.Actors;

/// <summary>
/// Coin/Sun motion constants from the original Coin.cpp (GOTY) and the local 1.0.0.1051
/// coin constructor. X/Y in <see cref="SunToken"/> are the rendered Sun-reanim centre
/// (Coin mPos + 30,30); velocities/gravity/targets are in the same board-pixel tick space.
/// </summary>
public static class SunCoinRules
{
    public const int CoinSize = 60;
    public const float SunCenterOffset = 30f;
    public const int SunDisappearTicks = 750;
    public const int SunFadeTicks = 15;
    public const float PlantInitialScale = 0.4f;
    /// <summary>Legacy 25-sun anchor (GetSunScale for COIN_SUN). Runtime growth now uses
    /// <see cref="SunScaleForValue"/> per token; kept so old 25-value call sites stay readable.</summary>
    public const float PlantFinalScale = 1f;
    public const float PlantScaleStep = 0.02f;
    public const float PlantGravity = 0.09f;
    public const float PlantBounceMin = 0.4f;
    public const float PlantBounceRange = 0.4f;
    public const float SkyVelocityY = 0.67f;
    public const float CollectStepDivisor = 21f;
    public const float CollectArriveDistance = 8f;
    /// <summary>R75 REVIEW13-VIS-03: original 4:3 gameplay collection target (source seed-bank sun
    /// icon content position). Runtime credit/flight timing always approaches this, on every
    /// window; widescreen offsets are presentation-only.</summary>
    public const float GameplaySunCollectTargetX = 45f;
    public const float GameplaySunCollectTargetY = 30f;

    /// <summary>R78 REVIEW14-VIS-01: normalized wide-HUD presentation progress from the runtime
    /// distance to the original gameplay target. Reaches 1 exactly when the runtime enters the
    /// arrival band (sun &lt;8 / money &lt;12), where the presentation offset equals the full HUD
    /// shift so the actually displayed distance to the shifted HUD target equals the original
    /// runtime distance. Thus the last-flight-frame scale/alpha curves are identical to 4:3.</summary>
    public static float CollectedPresentationProgress(float startDistance, float currentDistance, float arriveDistance)
    {
        var span = startDistance - arriveDistance;
        if (span <= 0.001f) return 1f;
        return Math.Clamp((startDistance - currentDistance) / span, 0f, 1f);
    }
    public const float CollectScaleFactor = 0.05f;
    public const float CollectScaleMin = 0.5f;
    public const float CollectAlphaFactor = 0.035f;
    public const float CollectAlphaMin = 0.35f;
    public const float SunReanimFps = 6f;
    /// <summary>v1.0.12 user adjustment: the large-sun anchor is 1.5 instead of original
    /// COIN_LARGESUN's 2.0. Value 50 and everything above it use 1.5 (Big Sun 50→100, 75/123 etc.);
    /// 25 and below keep the old anchors/curve (15→0.5, 25→1), and 25..50 is linear 1.0→1.5.</summary>
    public const float LargeSunMaxScale = 1.5f;
    /// <summary>Existing project hit baseline at scale 1 (radius 34 px around the Sun centre).</summary>
    public const float SunBaseHitRadius = 34f;

    /// <summary>One positive-integer sun value anchor: full (GetSunScale-equivalent) scale at that value.</summary>
    public readonly record struct SunScalePoint(int Value, float Scale);

    // r60 product extension: original Coin::GetSunScale only knows type anchors 15->0.5, 25->1, 50->2
    // (GOTY Coin.cpp:1295-1298, local 1.0.0.1051 same). v1.0.10 capped values above 50; v1.0.12
    // lowers the large-sun anchor/cap to the user-selected 1.5 while preserving every value
    // <=25 unchanged and linearly interpolating 25..50 to 1.5. No per-level or -plant branching.
    private static readonly SunScalePoint[] s_valueScaleAnchors =
    {
        new(1, 0.10f),   // smallest positive value: tiny but still visible (about 14 px at base 141 px)
        new(15, 0.50f),  // COIN_SMALLSUN exact original anchor
        new(25, 1.00f),  // COIN_SUN exact original anchor
        new(50, 1.50f),  // v1.0.12 large-sun anchor (original COIN_LARGESUN was 2.0)
    };

    /// <summary>Configured value→scale anchors in ascending value order (read-only view).</summary>
    public static IReadOnlyList<SunScalePoint> ValueScaleAnchors => s_valueScaleAnchors;

    /// <summary>
    /// Full-scale equivalent of Coin::GetSunScale for any integer sun value. Anchors are exact:
    /// v1.0.12 curve: 15 → 0.5, 25 → 1, 50 → 1.5; 25..50 is linear (e.g. 40→1.3), and 50+ is
    /// clamped to LargeSunMaxScale 1.5 (e.g. 75/100/123/150→1.5). Every value <=25 (including
    /// the small-sun curve) is unchanged from r60/original anchors. Non-positive values are
    /// invalid sun values and defensively return the smallest anchor scale.
    /// </summary>
    public static float SunScaleForValue(int value)
    {
        var v = value < 1 ? 1 : value;
        var points = s_valueScaleAnchors;
        if (v <= points[0].Value)
            return points[0].Scale;
        for (var i = 1; i < points.Length; i++)
        {
            if (v > points[i].Value)
                continue;
            if (v == points[i].Value)
                return points[i].Scale;
            var a = points[i - 1];
            var b = points[i];
            var t = (double)(v - a.Value) / (b.Value - a.Value);
            return (float)(a.Scale + (b.Scale - a.Scale) * t);
        }
        // v1.0.12: values beyond 50 stay at the user-selected large-sun scale 1.5.
        return points[^1].Scale;
    }

    /// <summary>CoinInitialize FROM_PLANT start: mScale is first set to 0.4, then multiplied by
    /// GetSunScale. The value curve plays the GetSunScale role: 15 → 0.2, 25 → 0.4, 50 → 0.6;
    /// values above 50 start at the capped large-sun scale 0.6 too (v1.0.12).</summary>
    public static float PlantInitialScaleForValue(int value) =>
        PlantInitialScale * SunScaleForValue(value);

    /// <summary>Coin::UpdateFall FROM_PLANT growth (GOTY Coin.cpp:594-605): while mScale is below
    /// the value's full scale add 0.02 per 100 Hz tick, capped at the target; a stored scale at or
    /// above the target (e.g. a pre-r60 save) snaps to the target like the original else-branch.</summary>
    public static float GrowProducedScale(float scale, int value)
    {
        var target = SunScaleForValue(value);
        // Repeated float +0.02 can land a few ULPs below an exact anchor (0.4 + 30 steps
        // gave 0.99999994 instead of 1.0). Snap the final step so the grown sprite AND its
        // size-scaled hit radius use the exact anchor (25 -> radius 34, 50 -> 51).
        if (scale >= target - 0.0001f)
            return target;
        var next = scale + PlantScaleStep;
        return next >= target - 0.0001f ? target : next;
    }

    /// <summary>Coin::UpdateCollected scale (GOTY Coin.cpp:715-730): clamp(distance*0.05, 0.5, 1)
    /// multiplied by GetSunScale. The value curve gives every integer its relative collected size
    /// (e.g. value 15 at distance ≥ 20 → 0.5, value 50..100+ at distance ≥ 20 → 1.5).</summary>
    public static float CollectedScaleForValue(int value, float distance) =>
        Math.Clamp(distance * CollectScaleFactor, CollectScaleMin, 1f) * SunScaleForValue(value);

    /// <summary>
    /// v1.0.10 size-following click collection radius. The project's existing 25-value baseline
    /// is a 34 px circle around the rendered Sun centre; a growing FROM_PLANT sun passes its
    /// CURRENT visual mScale (0.4..target) so the hit disc grows/shrinks with the sprite. At
    /// full scale this gives 15→17px, 25→34px, 50/75/100+ (capped 1.5) →51px.
    /// </summary>
    public static float SunHitRadius(float visualScale) =>
        SunBaseHitRadius * MathF.Max(0f, visualScale);

    /// <summary>True when (x,y) lies in the size-scaled sun hit disc centred on the token.</summary>
    public static bool SunHitContains(float centerX, float centerY, float visualScale, float x, float y)
    {
        var dx = x - centerX;
        var dy = y - centerY;
        var radius = SunHitRadius(visualScale);
        return dx * dx + dy * dy <= radius * radius;
    }
}

/// <summary>
/// One board sun coin (sky drop, sunflower production or the test/static SpawnSun helper).
/// Field meanings follow Coin: Age is mDisappearCounter (only while grounded), FadeTicks
/// is mFadeCount (15..0 after 750 grounded ticks), Scale is mScale and the two velocities
/// are mVelX/mVelY. FromPlant selects COIN_MOTION_FROM_PLANT: upward pop, horizontal drift,
/// 0.09 gravity, ground target and 0.4*SunScaleForValue(value) -> SunScaleForValue(value) growth.
/// Falling is COIN_MOTION_FROM_SKY.
/// </summary>
public readonly record struct SunToken(
    int Id,
    float X,
    float Y,
    float TargetY,
    float VelocityY,
    int Value,
    int Age,
    bool Falling,
    bool Collected,
    float VelocityX = 0f,
    float Scale = 1f,
    bool FromPlant = false,
    bool Grounded = false,
    int FadeTicks = 0,
    // r66: original whack-a-zombie sun window creates COIN_SUN with COIN_MOTION_COIN (pop from
    // rest, 0.15 gravity, bounce, 750-tick disappear) instead of FROM_PLANT's 0.09 pop/grow.
    bool FromCoinMotion = false,
    // r72: shared creation-order key with CoinToken.DrawOrder. Original Board keeps suns and
    // money in the one mCoins list; normal sun/silver/gold/diamond all initialize the same
    // render order (COIN_BANK, 0, 1), so the later-created entry is the topmost click winner.
    // 0 = ad-hoc/default token not created by LevelRuntime.
    long DrawOrder = 0,
    // R79 REVIEW15-MECH-01 / Coin.cpp 670-689: mCollectionDistance captured from the
    // PRE-move aDelta on the collected update tick that produced this post-move token.
    // 0 until the first collected update; presentation scale/alpha reads this scalar only
    // when HasCollectionDistance is true (R81). Until then source keeps the pre-collect mScale
    // and GetColor alpha .35 (mCollectionDistance defaults 0), rather than treating 0 as a
    // real collected distance and shrinking to .5*valueScale on zero-tick/auto-collect frames.
    float CollectionDistance = 0f,
    bool HasCollectionDistance = false);
