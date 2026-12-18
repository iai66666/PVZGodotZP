using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// r94: original Zombie::DrawDancerReanim spotlight (PvZ-Portable Zombie.cpp:5612-5656,
/// called only for ZOMBIE_DANCER at 5746-5748). Pure rules shared by presentation and tests.
/// All thresholds/colour bytes are literal source values; no actor id or level id is involved.
/// </summary>
public static class DancerSpotlightRules
{
    public const int ColorCycleStartAge = 700;
    public const int ColorCycleStepTicks = 100;
    public const int ColorCycleMultiplier = 7;
    public const int ColorCycleSize = 5;

    /// <summary>
    /// Source switch expression: mZombieAge &gt;= 700 ? mZombieAge / 100 * 7 % 5 : 0.
    /// Integer division and modulo bind as written. Before age 700 this is always case 0.
    /// </summary>
    public static int ColorIndexForAge(int zombieAge)
    {
        if (zombieAge < ColorCycleStartAge)
            return 0;
        return zombieAge / ColorCycleStepTicks * ColorCycleMultiplier % ColorCycleSize;
    }

    /// <summary>Source Color(r, g, b) bytes for the five spotlight colours (case 0..4).</summary>
    public static (byte R, byte G, byte B) RgbForAge(int zombieAge) => ColorIndexForAge(zombieAge) switch
    {
        1 => (114, 234, 170),
        2 => (216, 126, 202),
        3 => (90, 110, 140),
        4 => (240, 90, 130),
        _ => (250, 250, 160),
    };

    /// <summary>
    /// Original DrawDancerReanim / DrawReanim gate. Dancer data + component is the
    /// ZOMBIE_DANCER predicate. mZombiePhase is modelled by DancerComponent.State while the
    /// zombie is dancing: DANCING_IN(0) and SNAPPING_FINGERS(1) suppress the light;
    /// SNAPPING_FINGERS_WITH_LIGHT(4), SNAPPING_FINGERS_HOLD(2) and DANCING_LEFT/raise(3)
    /// draw it. Other source phases are ZOMBIE_NORMAL (off-board preview, DYING, or MOWERED).
    /// The source excludes PHASE_ZOMBIE_DYING and SCENE_ZOMBIES_WON, but does NOT exclude
    /// PHASE_ZOMBIE_MOWERED; the port represents that phase as Dying + MowerSquashStarted.
    /// Ash death removes the body reanim (our AshDeathStarted), so it cannot draw either.
    /// Mind control, chill, altitude and opposite/mirroring do not suppress the light. The body
    /// display scale is the source .8 raised to .9 by the r94 product override; the spotlights
    /// remain actor-root 1x in either case.
    /// </summary>
    public static bool ShouldDraw(ActorInstance actor, bool zombiesWonScene)
    {
        if (actor is null || zombiesWonScene)
            return false;
        if (actor.Definition.Dancer is null || !actor.HasComponent("dancer"))
            return false;
        if (actor.RemoveRequested || actor.ImmediateBodyRemoval || actor.AshDeathStarted)
            return false;
        if (actor.Phase == ActorPhase.Dead)
            return false;
        if (actor.Phase == ActorPhase.Dying && !actor.MowerSquashStarted)
            return false;
        return actor.State switch
        {
            DancerComponent.StateDancingIn => false, // PHASE_DANCER_DANCING_IN
            DancerComponent.StateSnapping => false,  // PHASE_DANCER_SNAPPING_FINGERS (not the _WITH_LIGHT retry)
            _ => true,
        };
    }
}
