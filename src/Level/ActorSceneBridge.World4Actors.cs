using System.Collections.Generic;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// W4 4-1 actor-host hooks kept in a new partial file so the fog/level agent's files stay untouched.
/// Provides the plant-side list for Z_16's Board::KillAllPlantsInRadius port and routes
/// StopZombieSound (FOLEY_JACKINTHEBOX) to AudioDirector.StopFoleyCue on the runtime bank.
/// </summary>
public sealed partial class ActorSceneBridge
{
    /// <summary>W4 4-1: board-order plant instances for IActorHost.KillAllPlantsInRadiusRequest.</summary>
    public IReadOnlyList<ActorInstance> PlantInstances => EnsurePlantInstances();

    /// <summary>W4 4-1 StopZombieSound: stop the looping Jack song on this runtime's foley bank.
    /// No RNG, no save state. Future 4-5 ScaryPotter host may add its pot-chain override separately.</summary>
    public void StopCue(string cue)
    {
        if (_host is LevelRuntime runtime)
            runtime.Audio.StopFoleyCue(cue);
    }
}
