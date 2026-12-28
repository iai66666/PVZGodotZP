namespace PVZGodotZP.Actors;

/// <summary>v1.0.10 Doom-shroom: per-tick Reanimation::Update ShakeOverride offsets read by the
/// presentation body player. The values are rolled by ReanimShakeRules on the shared board RNG
/// inside ActorSimulation.Step (same place as the source Plant::UpdateReanim -> Reanimation::Update);
/// presentation only mirrors them into the track draw offset.</summary>
public sealed partial class ActorInstance
{
    public float ReanimShake0X { get; set; }
    public float ReanimShake0Y { get; set; }
    public float ReanimShake1X { get; set; }
    public float ReanimShake1Y { get; set; }
    public float ReanimShake2X { get; set; }
    public float ReanimShake2Y { get; set; }
}
