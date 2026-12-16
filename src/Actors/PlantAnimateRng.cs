using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r58: the two remaining shared board-RNG draws of Plant::PlantInitialize / Plant::Animate
/// that r57 still missed. Both are driven only by actor data (ActorDefinition.PlantInitializeJitter
/// and .PlantAnimateShake); no plant, legacy or level id is consulted. The values are consumed by
/// the simulation (spawn / awake 100 Hz tick), stored on ActorInstance, and only read by PlantActor,
/// so headless runs, replays, snapshots and presentation stay in lockstep.
///
/// 1) PlantInitialize switch tail 0x45db60 (local EN ghidra_r21_plantall.txt:1032-1062;
///    GOTY Plant.cpp:372-400):
///      SEED_SUNSHROOM (local type 9): mX += Rand(10) - 5; mY += Rand(10) - 5;  (in play only)
///      SEED_PUFFSHROOM / SEED_SEASHROOM (local type 8 / 0x18):
///                                     mX += Rand(10) - 5; mY += Rand(6) - 3;   (in play only)
///    The switch runs after the generic body-rate / blink draws and after the component
///    OnSpawn counter rolls (launch counter / MakesSun first counter). Previews are seed
///    packets, not in-play Plant objects and never consume or apply these tokens.
///    Data per axis: offset = xOffset + Rand(xRandomRange), X draw first then Y.
///
/// 2) Plant::Animate top 0x464db0 (local EN ghidra_r21_plantall.txt:5347-5352;
///    GOTY Plant.cpp:3420-3426): for CHERRYBOMB / JALAPENO, on every update where
///    Plant::Update 0x463e40 reaches Animate (after UpdateAbilities, before the eaten
///    countdowns / AnimateNuts / UpdateBlink / body reanim advance):
///      mShakeOffsetX = RandRangeFloat(-1.0f, 1.0f);
///      mShakeOffsetY = RandRangeFloat(-1.0f, 1.0f);
///    Plant::Update calls Animate unconditionally for every non-dead in-play plant, including
///    asleep plants (UpdateAbilities returns early on mIsAsleep, Animate still runs) and the
///    detonation tick (DoSpecial -> Die inside UpdateAbilities, Animate still runs; Board drops
///    the plant on the following tick). Paused boards do not tick (LevelScene.AdvanceRuntime is
///    gated by _paused / _resumePrompt); vanilla plants have no chilled / ice-trap / hypnotized
///    gate (those apply to zombies only), so none is added here. The offsets only move the body
///    draw position (Plant::Draw GOTY 4025-4026); logical mX/mY and targeting stay unchanged.
/// </summary>
public static class PlantAnimateRng
{
    /// <summary>PlantInitialize switch tail: X then Y integer jitter, applied to the logical position.</summary>
    public static void ApplyInitializeJitter(ActorInstance actor, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(rng);
        if (!actor.IsPlant || actor.Definition.PlantInitializeJitter is not { } jitter)
            return;
        if (jitter.XRandomRange > 0)
            actor.X += jitter.XOffset + rng.NextBelow(jitter.XRandomRange);
        if (jitter.YRandomRange > 0)
            actor.Y += jitter.YOffset + rng.NextBelow(jitter.YRandomRange);
    }

    /// <summary>Plant::Animate top: two RandRangeFloat draws stored for the body draw offset.</summary>
    public static void TickAnimate(ActorInstance actor, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(rng);
        if (!actor.IsPlant || actor.Definition.PlantAnimateShake is not { } shake)
            return;
        actor.PlantShakeOffsetX = Roll(shake.MinX, shake.MaxX, rng);
        actor.PlantShakeOffsetY = Roll(shake.MinY, shake.MaxY, rng);
    }

    private static float Roll(float min, float max, Mt19937 rng)
    {
        if (!(max > min))
            return min;
        // GOTY RandRangeFloat(min,max) = min + Rand(max-min); Rand(float) is one 31-bit draw.
        return min + (float)rng.NextFloatRange(max - min);
    }
}
