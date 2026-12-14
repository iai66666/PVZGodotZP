using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Per-actor, per-tick view of the scene contract.</summary>
public sealed class ActorContext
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
}