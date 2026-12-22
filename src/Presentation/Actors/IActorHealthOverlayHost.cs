namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r139/r141: optional capability implemented by ActorSceneBridge (the LevelScene actor host).
/// Actor checks for it at Bind/Sync; previews and other hosts (dioramas, NullActorHost) never
/// receive a health label. The host owns the level-scoped switches, the shared font style and
/// the per-row plant/zombie HealthOverlay layers that the labels are parented to.
/// </summary>
public interface IActorHealthOverlayHost
{
    bool PlantHealthDisplayEnabled { get; }
    bool ZombieHealthDisplayEnabled { get; }
    HealthOverlayStyle? HealthOverlayStyle { get; }
    /// <summary>Current visible horizontal span in content/world X (wide layout updates these every frame).</summary>
    float HealthOverlayLeftLimit { get; }
    float HealthOverlayRightLimit { get; }
    /// <summary>Create the actor's health label in its row+kind HealthOverlay layer (null for previews / unavailable).</summary>
    HealthOverlayLabel? CreateHealthOverlayLabel(Actor actor);
}
