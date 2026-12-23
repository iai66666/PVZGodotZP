using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// r141 4-5 actor-host hooks. Kept in a new partial file so other agents' edits to
/// ActorSceneBridge.cs are untouched. The default IActorHost members remain no-ops for every
/// level whose plan has no scaryPotter block.
/// </summary>
public sealed partial class ActorSceneBridge
{
    /// <summary>LawnApp::IsScaryPotterLevel: only the data-selected scary_potter mode.
    /// Z_16 Jack's Initialize forces mPhaseCounter=10 when this is true (Zombie.cpp 512-515).</summary>
    bool IActorHost.IsScaryPotterLevel => _host is LevelRuntime runtime && runtime.ScaryPotterActive;

    /// <summary>Zombie.cpp 2077-2080: Challenge::ScaryPotterJackExplode chain.</summary>
    void IActorHost.ScaryPotterJackExplodeRequest(ActorInstance source, float centerX, float centerY)
    {
        if (_host is LevelRuntime runtime)
            runtime.ScaryPotterJackExplode(centerX, centerY);
    }
}
