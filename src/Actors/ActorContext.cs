using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Per-actor, per-tick view of the scene contract.</summary>
public readonly struct ActorContext
{
    public ActorContext(ActorInstance actor, IActorHost host)
    {
        Actor = actor;
        Host = host;
    }

    public ActorInstance Actor { get; }
    public IActorHost Host { get; }
    public int Tick => Host.Tick;
    public bool IsNight => Host.IsNight;
    public Mt19937 Rng => Host.Rng;

    public void Report(ActorEventType type, long targetHandle = 0, int a = 0, int b = 0, int c = 0, float x = 0f, float y = 0f) =>
        Host.ReportActorEvent(new ActorEvent(type, Actor.Handle, Actor.ActorId, targetHandle, a, b, c, x, y));

    public void Cue(string cue) => Host.PlayCue(cue);
    public void PlaySample(string id, float volumeDb = 0f) => Host.PlaySampleSfx(id, volumeDb);

    /// <summary>r114 original Board::ShakeBoard(amountX, amountY) — presentation-only, 100 Hz ticks.</summary>
    public void ScreenShake(int amountX, int amountY, int ticks) => Host.ScreenShakeRequest(amountX, amountY, ticks);

    /// <summary>r114 original PARTICLE_FULLSCREEN explosion flash (Doom purple / Ice blue only).</summary>
    public void ScreenFlash(ExplosionFlashKind kind) => Host.ScreenFlashRequest(kind);

    /// <summary>r118 residual-b B-01: original AddReanimation(..., REANIM_SPLASH) (+OverrideScale).</summary>
    public void Splash(float worldX, float worldY, int zIndex, float scaleX, float scaleY) =>
        Host.SplashRequest(worldX, worldY, zIndex, scaleX, scaleY);

    /// <summary>r54: request one original particle system from the presentation layer.
    /// A = absolute ZIndex (same space as actor.ZIndex / renderOrder), X/Y world position.</summary>
    public void ReportParticle(string particle, float worldX, float worldY, int zIndex) =>
        Host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, Actor.Handle, Actor.ActorId, 0,
            zIndex, 0, 0, worldX, worldY, 0, particle ?? string.Empty));
}
