using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure rules for Zombie::RiseFromGrave / Zombie::UpdateZombieRiseFromGrave / the grave part of
/// Zombie::GetDrawPos (PvZ-Portable, cross-checked against local EN 1.0.0.1051 assets).
/// There is no dedicated gravestone or rise clip in the original zombie reanimation: the
/// ordinary anim_walk/anim_walk2 keeps animating while altitude rises linearly and DrawReanim
/// masks the lower body at the grave line. These are generic zombie constants, not level or
/// actor ids; every grave-rise (normal final wave and Whack-a-Zombie) shares them.
/// </summary>
public static class GraveRiseRules
{
    /// <summary>UpdateZombieRiseFromGrave PvzpAnimateCurve(50,0,phaseCounter,-200,0,LINEAR).</summary>
    public const int RiseTicks = 50;
    public const float StartAltitude = -200f;

    /// <summary>Zombie::RiseFromGrave sets mPhaseCounter=150 for the normal (non-Whack) path.</summary>
    public const int NormalPhaseTicks = 150;

    /// <summary>Board::UpdateZombieSpawning / SpawnZombieWave: last wave sets mRiseFromGraveCounter=200.</summary>
    public const int FinalWaveDelayTicks = 200;

    /// <summary>r118 Zombie::RiseFromGrave pool branch: mAltitude=-150, mPhaseCounter=50.</summary>
    public const int PoolRiseTicks = 50;
    public const float PoolRiseStartAltitude = -150f;
    /// <summary>UpdateZombiePool HEIGHT_IN_TO_POOL depth = -40 * mScaleZombie; the pool curve's end.</summary>
    public const float PoolDepthAltitude = -40f;

    /// <summary>v1.0.23: altitude at which a rising zombie's live ink settles once GraveRising clears.
    /// Ordinary graves emerge at altitude 0; pool risers stay at the mInPool depth -40 * total scale
    /// (the same scale AdvanceGraveRise passes to PoolAltitudeForCounter: reanimScaleY * ZombieScale).</summary>
    public static float FinalRiseAltitude(bool poolGraveRise, float zombieScale = 1f, float reanimScaleY = 1f) =>
        poolGraveRise ? PoolDepthAltitude * Math.Max(0.0001f, zombieScale * reanimScaleY) : 0f;

    /// <summary>v1.0.23: vertical offset to add to the current live ink centre during GraveRising to get
    /// the fixed final-emergence anchor. The current Sprite has -Altitude applied, so
    /// centre + (currentAltitude - finalAltitude) = the un-shifted body centre at final draw altitude.
    /// The plain ink query is un-clipped; callers must never use the clipped visible slice here.</summary>
    public static float HealthAnchorOffsetFromLiveInkY(float currentAltitude, bool poolGraveRise, float zombieScale = 1f, float reanimScaleY = 1f) =>
        currentAltitude - FinalRiseAltitude(poolGraveRise, zombieScale, reanimScaleY);

    /// <summary>UpdateZombieRiseFromGrave pool branch: PvzpAnimateCurve(50,0,counter,-150,-40,LINEAR) * scale.</summary>
    public static float PoolAltitudeForCounter(int phaseCounter, float scale = 1f)
    {
        var t = Math.Clamp(phaseCounter / (float)PoolRiseTicks, 0f, 1f);
        return (PoolDepthAltitude + (PoolRiseStartAltitude - PoolDepthAltitude) * t) * Math.Max(0.0001f, scale);
    }

    /// <summary>GetDrawPos PHASE_RISING_FROM_GRAVE + mInPool: clipHeight = bodyY = -mAltitude
    /// (no min(phaseCounter,40) cap). At scale 1 bottom local = 121 + altitude. r132: with an
    /// original mScaleZombie s != 1 the reanim is scaled around the (30,120) pivot, so the
    /// Body-local bottom that puts the world line at the source waterline is
    /// (121 - 120*(1-s) + altitude) / s (derivation identical to DancerClipBottomLocal).</summary>
    public static float PoolRiseClipBottomLocal(float altitude, float scale = 1f)
    {
        var s = MathF.Abs(scale) > 0.0001f ? MathF.Abs(scale) : 1f;
        return MathF.Abs(s - 1f) < 1e-6f ? ClipBottomLocalBase + altitude
            : (ClipBottomLocalBase - 120f * (1f - s) + altitude) / s;
    }

    /// <summary>r132 LittleTrouble ordinary PHASE_RISING_FROM_GRAVE clip at runtime scale s.
    /// clipHeight = -altitude + min(phaseCounter,40); the screen-space source clip is scaled
    /// around the zombie pivot, so local = (121 - 120*(1-s) + altitude - min(counter,40)) / s.</summary>
    public static float RisingClipBottomLocal(float altitude, int phaseCounter, float scale = 1f)
    {
        var s = MathF.Abs(scale) > 0.0001f ? MathF.Abs(scale) : 1f;
        if (MathF.Abs(s - 1f) < 1e-6f)
            return ClipBottomLocal(altitude, phaseCounter);
        var cap = Math.Min(phaseCounter, ClipCounterCap);
        return (ClipBottomLocalBase - 120f * (1f - s) + altitude - cap) / s;
    }

    /// <summary>GetDrawPos rising branch: min(mPhaseCounter, 40) is added to the clip height.</summary>
    public const int ClipCounterCap = 40;

    /// <summary>
    /// Local bottom of the original DrawReanim clip in the 120px body reanimation's coordinates.
    /// DrawReanim sets clip at imageOffset+bodyY-78 with height 120-clipHeight+71, so its bottom
    /// relative to the body overlay origin is 120 + 71 - (bodyY - 78) - clipHeight = 121 - clipHeight.
    /// clipHeight = bodyY + min(phaseCounter,40) = -altitude + min(phaseCounter,40).
    /// </summary>
    public const float ClipBottomLocalBase = 121f;

    public static float AltitudeForCounter(int phaseCounter) =>
        StartAltitude * Math.Clamp(phaseCounter / (float)RiseTicks, 0f, 1f);

    public static float ClipHeight(float altitude, int phaseCounter) =>
        -altitude + Math.Min(phaseCounter, ClipCounterCap);

    public static float ClipBottomLocal(float altitude, int phaseCounter) =>
        ClipBottomLocalBase - ClipHeight(altitude, phaseCounter);

    /// <summary>
    /// r90/r92 original PHASE_DANCER_RISING (PvZ-Portable Zombie.cpp:6125-6128): mBodyY = -mAltitude
    /// and mClipHeight = -mAltitude; unlike PHASE_RISING_FROM_GRAVE there is no +min(phaseCounter,40)
    /// cap. The original DrawReanim clip rect is in screen coordinates while the dancer reanim is
    /// drawn with OverrideScale(mScaleZombie). This project's shader maps the local clip line with
    /// the same GlobalTransform as the vertices, so the local bottom that reproduces the original
    /// unscaled screen line is (121 - clipHeight - pivotY) / parentScaleY, where r92's
    /// ActorSprite zoom-pivot correction for zombies adds pivotY = 120*(1-scale) to the body
    /// origin (Zombie::UpdateReanim SetPosition). scaleY=1: simply 121+altitude.
    /// Original Z_10 scale .8: (97+altitude)/.8, world line state.Y + 16 - altitude + .8*local.
    /// r94 product override displays Z_10 at .9: local=(109+altitude)/.9, world line
    /// state.Y + 4 - altitude + .9*local = state.Y + 113 for every rising altitude.
    /// </summary>
    public static float DancerClipHeight(float altitude) => -altitude;

    public static float DancerClipBottomLocal(float altitude, float scaleY = 1f)
    {
        var scale = MathF.Abs(scaleY) > 0.0001f ? MathF.Abs(scaleY) : 1f;
        var pivotY = 120f * (1f - scale);
        return (ClipBottomLocalBase - pivotY - DancerClipHeight(altitude)) / scale;
    }
}
