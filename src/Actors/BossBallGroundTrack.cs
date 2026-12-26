using System;

namespace PVZGodotZP.Actors;

/// <summary>R164 original boss-ball horizontal motion. Zombie::UpdateBossFireball does not use
/// a fixed px/tick: aSpeed = Reanimation::GetTrackVelocity("_ground") = x[afterFrame]-x[beforeFrame]
/// * SECONDS_PER_UPDATE(0.01) * mAnimRate. The exported _ground track has x=0 during anim_form
/// (16f@16fps), then from anim_role (2fps) its per-frame deltas produce about 0.37px/tick, not
/// the R163 hard-coded -4px/tick (20x too fast, which made the ball fly off before it could grow).
/// These arrays are the exact source JSON keyframe x values for Zombie_boss_fireball frames
/// 16..72 and Zombie_boss_iceball frames 17..75; no tuning or runtime asset dependency.</summary>
public static class BossBallGroundTrack
{
    private static readonly float[] FireX =
    {
            -156.800f, -138.300f, -119.800f, -101.300f, -82.800f, -64.200f, -45.700f, -27.200f,
            -8.700f, 9.700f, 28.300f, 46.800f, 65.300f, 83.800f, 102.300f, 120.800f,
            139.400f, 157.900f, 176.400f, 194.900f, 213.500f, 232.000f, 250.500f, 269.000f,
            287.500f, 306.000f, 324.600f, 343.100f, 361.600f, 380.100f, 398.600f, 417.200f,
            435.700f, 454.200f, 472.700f, 491.200f, 509.700f, 528.300f, 546.800f, 565.300f,
            583.800f, 602.300f, 620.900f, 639.400f, 657.900f, 676.400f, 694.900f, 713.500f,
            732.000f, 750.500f, 769.000f, 787.500f, 806.000f, 824.500f, 843.000f, 861.600f,
            880.100f,
    };
    private static readonly float[] IceX =
    {
            -156.800f, -138.900f, -121.000f, -103.200f, -85.300f, -67.400f, -49.500f, -31.600f,
            -13.800f, 4.000f, 21.900f, 39.700f, 57.600f, 75.500f, 93.300f, 111.300f,
            129.200f, 147.000f, 164.900f, 182.800f, 200.700f, 218.600f, 236.400f, 254.300f,
            272.200f, 290.100f, 308.000f, 325.800f, 343.700f, 361.600f, 379.500f, 397.400f,
            415.200f, 433.100f, 451.000f, 468.900f, 486.800f, 504.600f, 522.500f, 540.400f,
            558.300f, 576.100f, 594.000f, 611.900f, 629.800f, 647.600f, 665.500f, 683.400f,
            701.300f, 719.200f, 737.000f, 755.000f, 772.800f, 790.700f, 808.600f, 826.500f,
            844.400f, 862.200f, 880.100f,
    };

    public const int FormTicks = 100; // 16 frames @16fps; play-once-and-hold until Update reaches 1

    /// <summary>aSpeed for the UpdateBossFireball tick whose FireballAgeTicks was just
    /// incremented to age. Form ticks and the first role tick (101) have zero speed; ticks
    /// 102+ read _ground frames [before]→[after] at the current 2fps anim time.</summary>
    public static float TickSpeed(bool isFireBall, int ageTicks)
    {
        if (ageTicks <= FormTicks + 1) return 0f;
        var x = isFireBall ? FireX : IceX;
        var frameCount = x.Length;
        var steps = ageTicks - (FormTicks + 1); // mAnimTime increments before this tick from role start
        var rate = 2f;
        var t = steps * rate / (100f * frameCount);
        t -= MathF.Floor(t);
        var local = t * (frameCount - 1);
        var before = (int)MathF.Floor(local);
        if (before >= frameCount - 1) return 0f;
        var delta = x[before + 1] - x[before];
        return delta * 0.01f * rate;
    }
}