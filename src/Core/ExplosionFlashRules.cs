using System;

namespace PVZGodotZP.Core;

/// <summary>r114: the only two explosion flashes (original PARTICLE_FULLSCREEN emitters).</summary>
public enum ExplosionFlashKind
{
    None = 0,
    Doom = 1,
    Ice = 2,
}

/// <summary>Evaluated screen-flash colour for one 100 Hz age (0..1 linear channels).</summary>
public readonly record struct ExplosionFlashSample(float Red, float Green, float Blue, float Alpha);

/// <summary>
/// r114: full-screen explosion flash colours/durations from the original particle definitions
/// (work/pvz_research/asset-pipeline/out/particles):
///   Doom.xml emitter DoomFlash: particleFlags 512 (PARTICLE_FULLSCREEN), particleDuration 50,
///     particleAlpha 1 -> 0, particleRGB (1,1,1) -> (0.6, 0.0, 0.4) — a white-leading flash that
///     fades through pink to purple. The user explicitly asked for a PURPLE Doom flash, and a
///     bright white full-frame peak is the worst option for photosensitivity; this port therefore
///     keeps the original 50-tick linear alpha 1 -> 0 envelope but uses a purple-only ramp
///     (0.78, 0.30, 0.95) -> (0.60, 0.00, 0.40) (brighter violet into the original end purple).
///   IceTrap.xml emitter IceFlash: particleFlags 512, particleDuration 30, particleAlpha
///     0.5 -> 0, particleRGB constant (0.5, 1.0, 1.0): the original cyan-blue ice flash, verbatim.
/// Both are 100 Hz tick counts: 50 ticks = 0.50 s, 30 ticks = 0.30 s.
/// Only Doom and Ice are listed here; no other explosion has a full-screen emitter in the
/// shipped particle data and no other actor asks for ScreenFlashRequest.
/// </summary>
public static class ExplosionFlashRules
{
    public const int TickRateHz = 100;
    public const int DoomDurationTicks = 50;
    public const int IceDurationTicks = 30;

    // Original IceFlash particleRGB is constant (0.5, 1.0, 1.0) with alpha 0.5 -> 0.
    private const float IceRed = 0.5f, IceGreen = 1.0f, IceBlue = 1.0f, IceAlpha = 0.5f;
    // Doom: purple-only ramp (see class summary): start brighter violet, end = original end purple.
    private const float DoomRed0 = 0.78f, DoomGreen0 = 0.30f, DoomBlue0 = 0.95f;
    private const float DoomRed1 = 0.60f, DoomGreen1 = 0.00f, DoomBlue1 = 0.40f;

    public static bool IsKnown(ExplosionFlashKind kind) => kind is ExplosionFlashKind.Doom or ExplosionFlashKind.Ice;

    public static int DurationTicks(ExplosionFlashKind kind) => kind switch
    {
        ExplosionFlashKind.Doom => DoomDurationTicks,
        ExplosionFlashKind.Ice => IceDurationTicks,
        _ => 0,
    };

    /// <summary>"doom"/"purple" and "ice"/"blue" map to the two flashes; anything else is None.</summary>
    public static ExplosionFlashKind Parse(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "doom" or "purple" => ExplosionFlashKind.Doom,
        "ice" or "blue" => ExplosionFlashKind.Ice,
        _ => ExplosionFlashKind.None,
    };

    public static bool IsActive(ExplosionFlashKind kind, int ageTicks) =>
        IsKnown(kind) && ageTicks >= 0 && ageTicks < DurationTicks(kind);

    /// <summary>
    /// Colour/alpha at <paramref name="ageTicks"/> (0 = trigger tick, t = age/(duration-1),
    /// matching PvzpParticle's mParticleTimeValue). Returns alpha 0 outside [0, duration).
    /// </summary>
    public static ExplosionFlashSample Sample(ExplosionFlashKind kind, int ageTicks)
    {
        var duration = DurationTicks(kind);
        if (duration <= 0 || ageTicks < 0 || ageTicks >= duration)
            return new ExplosionFlashSample(0f, 0f, 0f, 0f);
        var t = ageTicks / (float)(duration - 1);
        if (kind == ExplosionFlashKind.Ice)
            return new ExplosionFlashSample(IceRed, IceGreen, IceBlue, IceAlpha * (1f - t));
        return new ExplosionFlashSample(
            DoomRed0 + (DoomRed1 - DoomRed0) * t,
            DoomGreen0 + (DoomGreen1 - DoomGreen0) * t,
            DoomBlue0 + (DoomBlue1 - DoomBlue0) * t,
            1f - t);
    }
}
