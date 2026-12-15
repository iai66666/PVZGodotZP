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
    public const float PlantFinalScale = 1f;
    public const float PlantScaleStep = 0.02f;
    public const float PlantGravity = 0.09f;
    public const float PlantBounceMin = 0.4f;
    public const float PlantBounceRange = 0.4f;
    public const float SkyVelocityY = 0.67f;
    public const float CollectStepDivisor = 21f;
    public const float CollectArriveDistance = 8f;
    public const float CollectScaleFactor = 0.05f;
    public const float CollectScaleMin = 0.5f;
    public const float CollectAlphaFactor = 0.035f;
    public const float CollectAlphaMin = 0.35f;
    public const float SunReanimFps = 6f;
}

/// <summary>
/// One board sun coin (sky drop, sunflower production or the test/static SpawnSun helper).
/// Field meanings follow Coin: Age is mDisappearCounter (only while grounded), FadeTicks
/// is mFadeCount (15..0 after 750 grounded ticks), Scale is mScale and the two velocities
/// are mVelX/mVelY. FromPlant selects COIN_MOTION_FROM_PLANT: upward pop, horizontal drift,
/// 0.09 gravity, ground target and 0.4 -> 1.0 scale growth. Falling is COIN_MOTION_FROM_SKY.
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
    int FadeTicks = 0);
