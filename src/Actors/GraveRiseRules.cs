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
}
