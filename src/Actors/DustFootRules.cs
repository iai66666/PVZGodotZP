using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// v1.0.16 — 1051 Zombie::UpdateZombieWalking (Zombie.cpp 4041-4061) walk-clip dust events.
/// FOOTBALL's anim_walk triggers at normalized 0.03/0.61; POLE VAULTER's PRE_VAULT anim_run at
/// 0.16/0.67. Each event adds original PARTICLE_DUST_FOOT ('dust_foot' in particles.json,
/// decoded verbatim from compiled/particles/Dust_Foot.xml.compiled) at (mX+81,mY+106) then
/// (mX+87,mY+110), render order mRenderOrder-1 (ordinary zombie body slot 10 -> row band slot 9).
///
/// Reanimation::ShouldTriggerTimedEvent (Reanimator.cpp 1313-1323) tests the already-completed
/// normalized [mLastFrameTime, mAnimTime) interval; Animate runs before UpdateReanim. In this port
/// WalkLocalFrame = mAnimTime*(FrameCount-1), so thresholds convert to frame-local positions.
/// WalkerComponent stores the last completed interval on ActorInstance after every walking tick
/// and calls this helper BEFORE the tick's AdvanceGait (same order as CheckEatTimedEvents), so a
/// paused/frozen/eating walking clock never replays a stale interval; the particles are reported
/// after AdvanceGait, using the post-move mX/mY exactly like the source's UpdateZombieWalking.
///
/// The source excludes FOOTBALL when mFromWave == ZOMBIE_WAVE_WINNER (WalkIntoHouse sets it).
/// This port freezes the actor bridge while the house-entry cutscene owns the winner's walker,
/// so the ordinary walking hook cannot fire there; PRE_VAULT is also cleared at that handoff.
/// The rule is keyed on the actor definition / pre-vault phase, never on a level or wave index,
/// hence it covers both zombies on every voyage/survival/minigame wave where they can appear.
/// </summary>
public static class DustFootRules
{
    public const string ParticleSystem = "dust_foot";

    // 1051 4043/4047 (FOOTBALL anim_walk), 4054/4058 (POLEVAULTER PRE_VAULT anim_run).
    public const float FootballFirstEvent = 0.03f;
    public const float FootballSecondEvent = 0.61f;
    public const float PreVaultFirstEvent = 0.16f;
    public const float PreVaultSecondEvent = 0.67f;

    public static bool IsFootballZombie(ActorInstance actor) =>
        actor.Definition.LegacyId == "FOOTBALL_ZOMBIE";

    /// <summary>1051 PHASE_POLEVAULTER_PRE_VAULT: the vault is entered with InPreVaultPhase and
    /// becomes POST_VAULT (Vaulted=true) in CompleteVault; the two gates never overlap.</summary>
    public static bool IsPoleVaulterPreVault(ActorInstance actor) =>
        actor.InPreVaultPhase && !actor.Vaulted;

    /// <summary>Reanimation::ShouldTriggerTimedEvent 1313-1323 in frame-local units:
    /// normal interval [last,current), loop-wrap interval [last,span) U [0,current); the
    /// mLastFrameTime &lt;= 0 guard is evaluated on the frame-local value (same zero point).</summary>
    public static bool ShouldTriggerTimedEvent(float eventTime, float lastLocalFrame,
        float currentLocalFrame, int frameCount)
    {
        if (frameCount <= 1 || lastLocalFrame <= 0f) return false;
        var threshold = eventTime * (frameCount - 1);
        if (currentLocalFrame >= lastLocalFrame)
            return threshold >= lastLocalFrame && threshold < currentLocalFrame;
        return threshold >= lastLocalFrame || threshold < currentLocalFrame;
    }

    public static void EmitWalkTimedEvents(ActorInstance actor, ActorContext context, WalkDefinition walk,
        float lastLocalFrame, float currentLocalFrame)
    {
        if (walk.FrameCount <= 1 || lastLocalFrame <= 0f) return;
        var z = RowBandZ.At(actor.Row, RowBandZ.ZombieBodySlot - 1);
        if (IsFootballZombie(actor))
        {
            EmitIfDue(actor, context, walk, FootballFirstEvent, 81f, 106f, z, lastLocalFrame, currentLocalFrame);
            EmitIfDue(actor, context, walk, FootballSecondEvent, 87f, 110f, z, lastLocalFrame, currentLocalFrame);
        }
        if (IsPoleVaulterPreVault(actor))
        {
            EmitIfDue(actor, context, walk, PreVaultFirstEvent, 81f, 106f, z, lastLocalFrame, currentLocalFrame);
            EmitIfDue(actor, context, walk, PreVaultSecondEvent, 87f, 110f, z, lastLocalFrame, currentLocalFrame);
        }
    }

    private static void EmitIfDue(ActorInstance actor, ActorContext context, WalkDefinition walk,
        float eventTime, float offsetX, float offsetY, int z, float lastLocalFrame, float currentLocalFrame)
    {
        if (!ShouldTriggerTimedEvent(eventTime, lastLocalFrame, currentLocalFrame, walk.FrameCount)) return;
        context.ReportParticle(ParticleSystem, actor.X + offsetX, actor.Y + offsetY, z);
    }
}
