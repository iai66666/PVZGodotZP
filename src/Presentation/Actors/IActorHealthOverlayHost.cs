namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r139: optional capability implemented by ActorSceneBridge (the LevelScene actor host).
/// Actor checks for it at Bind/Sync; previews and other hosts (dioramas, NullActorHost) never
/// receive a health label. The host owns the level-scoped switches and the shared font style.
/// </summary>
public interface IActorHealthOverlayHost
{
    bool PlantHealthDisplayEnabled { get; }
    bool ZombieHealthDisplayEnabled { get; }
    HealthOverlayStyle? HealthOverlayStyle { get; }
    /// <summary>Current visible horizontal span in content/world X (wide layout updates these every frame).</summary>
    float HealthOverlayLeftLimit { get; }
    float HealthOverlayRightLimit { get; }
}
