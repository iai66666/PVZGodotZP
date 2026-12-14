using System;

namespace PVZGodotZP.Actors;

public readonly record struct ActorPoint(float X, float Y);

/// <summary>
/// A visual layer's local track space. Godot wraps ReanimPlayer here; tests use a
/// fake moving track. The solver itself is pure and frame-rate independent.
/// </summary>
public interface IMuzzleSpace
{
    bool HasTrack(string track);
    ActorPoint GetTrackPointLocal(string track, float offsetX, float offsetY);

    /// <summary>
    /// Track translation only (no track-space offset). Used by the original
    /// Plant::GetPeaHeadOffset contract, where Plant::Fire adds raw board-pixel offsets
    /// after mTransX/mTransY instead of scaling them through the track matrix.
    /// </summary>
    ActorPoint GetTrackOriginLocal(string track);
}

/// <summary>
/// Resolves the muzzle from the real animated track every frame:
/// head space includes the head layer's attachment overlay (body anim_stem), so the
/// muzzle moves with the head animation instead of using a fixed screen offset.
/// </summary>
public static class MuzzleSolver
{
    public static bool TryResolve(
        MuzzleDefinition? muzzle,
        IMuzzleSpace? head,
        IMuzzleSpace? body,
        out ActorPoint point)
    {
        point = default;
        if (muzzle is null)
            return false;

        var followHead = !string.Equals(muzzle.Follow, "body", StringComparison.OrdinalIgnoreCase);
        var space = followHead ? head : body;
        if (space is null || string.IsNullOrWhiteSpace(muzzle.Track) || !space.HasTrack(muzzle.Track))
        {
            point = new ActorPoint(muzzle.FallbackX, muzzle.FallbackY);
            return false;
        }

        // Plant::GetPeaHeadOffset returns only the current track translation; Plant::Fire
        // then adds (24,-33) in board pixels (P_01/P_06/P_08). Applying those through the
        // stem matrix would scale them by 0.555 and put the pea below the mouth.
        point = muzzle.OffsetInPixels
            ? OriginPlusPixels(space.GetTrackOriginLocal(muzzle.Track), muzzle.OffsetX, muzzle.OffsetY)
            : space.GetTrackPointLocal(muzzle.Track, muzzle.OffsetX, muzzle.OffsetY);
        return true;
    }

    private static ActorPoint OriginPlusPixels(ActorPoint origin, float offsetX, float offsetY) =>
        new(origin.X + offsetX, origin.Y + offsetY);
}
