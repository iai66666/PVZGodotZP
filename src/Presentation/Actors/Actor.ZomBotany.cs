using System;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>v1.0.21 ZomBotany zombie-pea shot origin on the shared Actor base:
/// Actor.X/Y + raw body reanim track translation (mTransX/mTransY without visual-root overlay or
/// half-cel). Zombie.cpp UpdateZombiePeaHead 2345-2350 / UpdateZombieGatlingHead 2465-2470.</summary>
public abstract partial class Actor
{
    public bool TryGetBodyTrackOriginStageWorld(string track, out Vector2 world)
    {
        world = default;
        if (string.IsNullOrWhiteSpace(track) || Sprite?.Body is not { } body || !body.HasTrack(track))
            return false;
        var raw = body.GetRawTrackOriginLocal(track);
        world = new Vector2(State.X + raw.X, State.Y + raw.Y);
        return true;
    }
}
