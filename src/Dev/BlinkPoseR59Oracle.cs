using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r59 independent probe oracle for attached-blink pose math. Deliberately re-implements the
/// original Reanimator matrix/inverse from raw track frame data in double precision instead of
/// calling production ReanimPlayer.BuildMatrix / GetAttachOverlayTransform / GetTrackTransform.
/// Only the sampled player cursor/animation is read from the real runtime; every matrix below is
/// derived from the loaded asset frame values.
/// </summary>
internal readonly struct BlinkOracleAffine
{
    // Godot/Reanimator column convention: X=(Xx,Xy), Y=(Yx,Yy), origin=(Tx,Ty).
    public readonly double Xx, Xy, Yx, Yy, Tx, Ty;

    public BlinkOracleAffine(double xx, double xy, double yx, double yy, double tx, double ty)
    {
        Xx = xx; Xy = xy; Yx = yx; Yy = yy; Tx = tx; Ty = ty;
    }

    public static BlinkOracleAffine Identity => new(1, 0, 0, 1, 0, 0);

    public static BlinkOracleAffine FromGodot(Transform2D t) =>
        new(t.X.X, t.X.Y, t.Y.X, t.Y.Y, t.Origin.X, t.Origin.Y);

    public Transform2D ToGodot() => new(
        new Vector2((float)Xx, (float)Xy), new Vector2((float)Yx, (float)Yy), new Vector2((float)Tx, (float)Ty));

    public static BlinkOracleAffine operator *(BlinkOracleAffine a, BlinkOracleAffine b) => new(
        a.Xx * b.Xx + a.Yx * b.Xy,
        a.Xy * b.Xx + a.Yy * b.Xy,
        a.Xx * b.Yx + a.Yx * b.Yy,
        a.Xy * b.Yx + a.Yy * b.Yy,
        a.Xx * b.Tx + a.Yx * b.Ty + a.Tx,
        a.Xy * b.Tx + a.Yy * b.Ty + a.Ty);

    public BlinkOracleAffine Inverse()
    {
        var det = Xx * Yy - Yx * Xy;
        if (double.IsNaN(det) || Math.Abs(det) < 1e-12) throw new InvalidOperationException("singular affine");
        var ix = Yy / det;
        var ixy = -Xy / det;
        var iyx = -Yx / det;
        var iyy = Xx / det;
        return new(ix, ixy, iyx, iyy, -(ix * Tx + iyx * Ty), -(ixy * Tx + iyy * Ty));
    }

    public (double X, double Y) Apply(double x, double y) => (Xx * x + Yx * y + Tx, Xy * x + Yy * y + Ty);

    public double MaxAbsDiff(BlinkOracleAffine o) => Math.Max(
        Math.Max(Math.Abs(Xx - o.Xx), Math.Abs(Xy - o.Xy)),
        Math.Max(Math.Max(Math.Abs(Yx - o.Yx), Math.Abs(Yy - o.Yy)),
            Math.Max(Math.Abs(Tx - o.Tx), Math.Abs(Ty - o.Ty))));

    public double OriginDistance(BlinkOracleAffine o) =>
        Math.Sqrt((Tx - o.Tx) * (Tx - o.Tx) + (Ty - o.Ty) * (Ty - o.Ty));

    public double LinearScaleApprox => Math.Sqrt(Math.Abs(Xx * Yy - Yx * Xy));

    /// <summary>Original MatrixFromTransform: rotation=-k degrees, columns (cos*sx,-sin*sx)/(sin*sy,cos*sy), top-left translation.</summary>
    public static BlinkOracleAffine FromPose(double x, double y, double kx, double ky, double sx, double sy)
    {
        var rx = -kx * Math.PI / 180.0;
        var ry = -ky * Math.PI / 180.0;
        return new(Math.Cos(rx) * sx, -Math.Sin(rx) * sx, Math.Sin(ry) * sy, Math.Cos(ry) * sy, x, y);
    }
}

internal static class BlinkPoseOracle
{
    /// <summary>GOTY Plant.cpp:372-376 / EN 0x45db60 switch tail: aBodyReanim->mFrameBasePose = 6 for Sun-shroom only.</summary>
    public const int SunShroomFrameBasePose = 6;

    public static BlinkOracleAffine FrameAt(ReanimDefinition def, string trackName, int frame)
    {
        var track = def.FindTrack(trackName) ?? throw new InvalidOperationException($"track '{trackName}' missing in {def.Name}");
        var f = track.Frames[Math.Clamp(frame, 0, track.Frames.Length - 1)];
        return BlinkOracleAffine.FromPose(f.X, f.Y, f.Kx, f.Ky, f.Sx, f.Sy);
    }

    /// <summary>Linear interpolation between the two authored keyed frames around a local cursor, built independently.</summary>
    public static BlinkOracleAffine At(ReanimDefinition def, string trackName, ReanimAnimation anim, float cursor)
    {
        var track = def.FindTrack(trackName) ?? throw new InvalidOperationException($"track '{trackName}' missing in {def.Name}");
        var count = anim.FrameCount;
        var local = Mathf.Clamp(cursor, 0f, Math.Max(0f, count - 0.0001f));
        var offset = Math.Min((int)Mathf.Floor(local), Math.Max(0, count - 1));
        var t = (double)Mathf.Clamp(local - offset, 0f, 1f);
        var before = anim.StartFrame + offset;
        var after = Math.Min(before + 1, anim.EndFrame);
        var a = track.Frames[Math.Clamp(before, 0, track.Frames.Length - 1)];
        var b = track.Frames[Math.Clamp(after, 0, track.Frames.Length - 1)];
        static double L(double x, double y, double t) => x + (y - x) * t;
        return BlinkOracleAffine.FromPose(
            L(a.X, b.X, t), L(a.Y, b.Y, t), L(a.Kx, b.Kx, t), L(a.Ky, b.Ky, t), L(a.Sx, b.Sx, t), L(a.Sy, b.Sy, t));
    }

    /// <summary>
    /// Original Reanimation::GetTrackBasePoseMatrix + GetAttachmentOverlayMatrix:
    /// current attach-track matrix * inverse(matrix at mFrameBasePose); -1 means the host's
    /// current animation start. A head-host child is then composed under the head layer's own
    /// already-attached body overlay (parent attachment matrix * child local delta).
    /// </summary>
    public static BlinkOracleAffine OverlayForBaseFrame(PlantActor actor, BlinkDefinition blink, int baseFrame)
    {
        var sprite = actor.Sprite ?? throw new InvalidOperationException("actor has no sprite");
        var toHead = string.Equals(blink.AttachTo, "head", StringComparison.OrdinalIgnoreCase) && sprite.Head is not null;
        var host = toHead ? sprite.Head : sprite.Body;
        if (host?.Definition is not { } def || host.CurrentAnimation is not { } anim || !host.HasTrack(blink.AttachTrack))
            return BlinkOracleAffine.Identity;
        var current = At(def, blink.AttachTrack, anim, host.Cursor);
        var basePose = FrameAt(def, blink.AttachTrack, baseFrame);
        var overlay = current * basePose.Inverse();
        if (toHead)
            overlay = BlinkOracleAffine.FromGodot(host.OverlayTransform) * overlay;
        return overlay;
    }

    /// <summary>Original rule (no production BasePoseFrame read): Sun-shroom body = fixed 6, everyone else -1 -> current animation start.</summary>
    public static int OriginalBaseFrame(string legacyId, bool attachToHead, ReanimAnimation hostAnimation) =>
        !attachToHead && string.Equals(legacyId, "SUN_SHROOM", StringComparison.OrdinalIgnoreCase)
            ? SunShroomFrameBasePose
            : hostAnimation.StartFrame;

    public static BlinkOracleAffine ExpectedOverlay(PlantActor actor, BlinkDefinition blink)
    {
        var sprite = actor.Sprite ?? throw new InvalidOperationException("actor has no sprite");
        var toHead = string.Equals(blink.AttachTo, "head", StringComparison.OrdinalIgnoreCase) && sprite.Head is not null;
        var host = toHead ? sprite.Head : sprite.Body;
        if (host?.CurrentAnimation is not { } anim)
            return BlinkOracleAffine.Identity;
        var baseFrame = OriginalBaseFrame(actor.State.Definition.LegacyId, toHead, anim);
        return OverlayForBaseFrame(actor, blink, baseFrame);
    }
}