using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// r123 One particle system attached to one reanimation track (PvZ-Portable
/// Reanimation::AttachParticleToTrack, PvzpLib/Reanimator.cpp:1015-1023).
///</summary>
/// <remarks>
/// The source keeps the attachment in the track instance: the attach offset is stored in
/// track space and every Reanimation::Update maps the system centre through
///     current track transform * mOverlayMatrix * inverse(base pose) * (base pose * offset)
/// which is simply current track transform * overlay * offset for the plain zombies here.
/// The centre kept in <see cref="State"/> is in this player's LOCAL draw space (after
/// OverlayTransform), because the particle is drawn on the same ReanimPlayer canvas as its
/// host track (so the CanvasItem transform supplies the world position, scale and mirror).
/// The particle is drawn inline after its host track (see ReanimPlayer draw paths).
/// </remarks>
public sealed class ReanimTrackParticleAttachment
{
    public string TrackName { get; init; } = string.Empty;
    public int TrackIndex { get; init; }
    public Vector2 Offset { get; init; }
    public ParticleEffectState State { get; init; } = null!;
}
