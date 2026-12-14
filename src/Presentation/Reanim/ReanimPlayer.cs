using System;
using System.Collections.Generic;
using Godot;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// Draws one reanim instance (body or head) as a custom CanvasItem.
///
/// Each track is a textured quad transformed by the PvZ matrix
///   m00 = cos(-kx)*sx, m10 = -sin(-kx)*sx
///   m01 = sin(-ky)*sy, m11 = cos(-ky)*sy
/// with the image top-left at (x, y).  Because Node2D cannot represent kx != ky
/// shear, the quads are submitted through DrawSetTransformMatrix (UV-correct
/// parallelogram) and the image origin is the matrix translation.
/// Draw order is track index ascending.
/// </summary>
public partial class ReanimPlayer : Node2D
{
    private ReanimDefinition? _definition;
    private ReanimAnimation? _animation;
    private float _cursor;
    private float _speed = 1f;
    private bool _loop = true;
    private bool _paused;

    public ReanimDefinition? Definition => _definition;
    public ReanimAnimation? CurrentAnimation => _animation;
    public bool IsPlaying { get; private set; }
    public bool IsFinished { get; private set; }
    public bool AutoAdvance { get; set; } = true;

    /// <summary>Applied in this player's local space before every track matrix (used by the head layer).</summary>
    public Transform2D OverlayTransform { get; set; } = Transform2D.Identity;

    /// <summary>Multiplied into every track's alpha/RGB.</summary>
    public Color Tint { get; set; } = Colors.White;

    /// <summary>Extra global opacity in [0,1].</summary>
    public float Opacity { get; set; } = 1f;

    /// <summary>Track names that are never drawn (e.g. zombie cone/bucket/screendoor parts).</summary>
    public HashSet<string> HiddenTracks { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Optional original SetImageOverride: track name -&gt; reanim image symbol. Used by
    /// Zombie::SetupReanimForLostArm (Zombie_outerarm_upper -&gt; IMAGE_..._UPPER2).
    /// </summary>
    public Dictionary<string, string> TrackImageOverrides { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Engine flag for skipping the blend into a disappearing cel.</summary>
    public bool TruncateDisappearingFrames { get; set; }

    /// <summary>Number of image quads submitted by the last _Draw (useful for validation).</summary>
    public int LastDrawnPartCount { get; private set; }

    public float Cursor => _cursor;

    /// <summary>
    /// Bumped whenever <see cref="Play"/> (re)starts a clip. State-driven sprites use it
    /// to notice an external forced replay (the preview spawn path forces PlayBody once)
    /// and restore their chosen variant, rate and random start instead of losing them.
    /// </summary>
    public long PlaySerial { get; private set; }

    /// <summary>Playback rate multiplier (definition FPS * Speed). Used by actor idle/walk variants.</summary>
    public float Speed
    {
        get => _speed;
        set => _speed = value;
    }

    public void Configure(ReanimDefinition definition, string initialAnimation, bool loop = true, float speed = 1f)
    {
        _definition = definition;
        TextureFilter = TextureFilterEnum.Linear;
        Play(initialAnimation, loop, speed);
    }

    public bool TryPlay(string animationName, bool loop = true, float speed = 1f)
    {
        if (_definition?.FindAnimation(animationName) == null)
        {
            GD.PushWarning($"ReanimPlayer: animation '{animationName}' not found in '{_definition?.Name ?? "<none>"}'");
            return false;
        }
        Play(animationName, loop, speed);
        return true;
    }

    public void Play(string animationName, bool loop = true, float speed = 1f)
    {
        if (_definition == null)
            throw new InvalidOperationException("ReanimPlayer.Configure() must be called before Play()");
        var animation = _definition.FindAnimation(animationName)
                        ?? throw new ArgumentException(
                            $"animation '{animationName}' not found in '{_definition.Name}'", nameof(animationName));
        _animation = animation;
        _loop = loop;
        _speed = speed;
        _cursor = 0f;
        PlaySerial++;
        _paused = false;
        IsFinished = false;
        IsPlaying = true;
        QueueRedraw();
    }

    public void Pause()
    {
        _paused = true;
        IsPlaying = false;
    }

    public void Resume()
    {
        if (_animation == null || IsFinished)
            return;
        _paused = false;
        IsPlaying = true;
    }

    /// <summary>Set normalized time in [0,1] of the current animation.</summary>
    public void SeekNormalized(float normalized)
    {
        if (_animation == null)
            return;
        _cursor = Mathf.Clamp(normalized, 0f, 0.999999f) * Mathf.Max(1f, _animation.FrameCount - 0.0001f);
        QueueRedraw();
    }

    /// <summary>
    /// Seek to an animation-local frame position (0..FrameCount-1). For REANIM_LOOP the
    /// source frame position is mAnimTime * (FrameCount - 1) (Reanimation::GetFrameTime).
    /// This differs from <see cref="SeekNormalized"/>, whose cursor-over-FrameCount mapping is
    /// kept for existing level/UI callers.
    /// </summary>
    public void SeekFramePosition(float framePosition)
    {
        if (_animation == null)
            return;
        var limit = _loop ? Mathf.Max(0f, _animation.FrameCount - 1f) : _animation.FrameCount;
        _cursor = Mathf.Clamp(framePosition, 0f, Mathf.Max(0f, limit - 0.0001f));
        QueueRedraw();
    }

    /// <summary>Advance playback by delta seconds. Loops wrap; one-shots hold the last frame.</summary>
    public void Advance(float delta)
    {
        if (_animation == null || !IsPlaying || _paused || IsFinished)
            return;
        var count = _animation.FrameCount;
        if (count <= 0)
            return;
        var rate = delta * (_definition?.Fps ?? 12f) * _speed;
        if (_loop)
        {
            // Original Reanimation::Update adds rate / mFrameCount per second to the
            // normalized mAnimTime, and GetFrameTime maps mAnimTime over mFrameCount-1
            // intervals for REANIM_LOOP (only *_FULL_LAST_FRAME uses mFrameCount). The
            // last frame is therefore the interpolation target of the final interval and
            // playback wraps straight back to frame 0. Advancing a FrameCount-long cursor
            // and clamping the target to EndFrame instead held the last frame for one
            // extra interval and produced the visible loop-end hitch.
            if (count <= 1)
            {
                _cursor = 0f;
                return;
            }
            var span = count - 1f;
            _cursor += rate * (span / count);
            _cursor %= span;
            if (_cursor < 0f)
                _cursor += span;
        }
        else
        {
            _cursor += rate;
            if (_cursor >= count)
            {
                _cursor = Mathf.Max(0f, count - 0.0001f);
                IsPlaying = false;
                IsFinished = true;
            }
            else if (_cursor < 0f)
            {
                _cursor = 0f;
                IsPlaying = false;
                IsFinished = true;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (AutoAdvance)
            Advance((float)delta);
        QueueRedraw();
    }

    public int CurrentGlobalFrame
    {
        get
        {
            if (_animation == null)
                return 0;
            return _animation.StartFrame +
                   Mathf.Min((int)Mathf.Floor(_cursor), _animation.FrameCount - 1);
        }
    }

    public bool HasTrack(string trackName) => _definition?.FindTrack(trackName) != null;

    public bool SetTrackImageOverride(string trackName, string imageSymbol)
    {
        if (_definition?.FindTrack(trackName) is null || _definition.GetTexture(imageSymbol) is null)
            return false;
        TrackImageOverrides[trackName] = imageSymbol;
        QueueRedraw();
        return true;
    }

    /// <summary>True when the track would currently submit a visible quad (respects hidden-track rules).</summary>
    public bool IsTrackVisibleNow(string trackName)
    {
        if (_definition?.FindTrack(trackName) is not { } track || HiddenTracks.Contains(track.Name))
            return false;
        var (before, after, fraction) = CurrentPair();
        var frame = track.Frames[before];
        var f = frame.F;
        if (TruncateDisappearingFrames && frame.F >= 0f && track.Frames[after].F < 0f && fraction > 0f)
            f = -1f;
        return Mathf.RoundToInt(f) >= 0 &&
               !string.IsNullOrEmpty(frame.Image) &&
               _definition.GetTexture(frame.Image) != null;
    }

    /// <summary>Pure reanim-space matrix for a track at the current playback time (or its base pose).</summary>
    public Transform2D GetTrackTransform(string trackName, bool basePose = false)
    {
        if (_definition?.FindTrack(trackName) is not { } track)
            throw new ArgumentException($"track '{trackName}' not found in '{_definition?.Name ?? "<none>"}'", nameof(trackName));

        int before;
        int after;
        float fraction;
        if (basePose)
        {
            before = _animation?.StartFrame ?? 0;
            after = Mathf.Min(before + 1, _definition.TimelineFrames - 1);
            fraction = 0f;
        }
        else
        {
            (before, after, fraction) = CurrentPair();
        }

        var start = track.Frames[Mathf.Clamp(before, 0, track.Frames.Length - 1)];
        var end = track.Frames[Mathf.Clamp(after, 0, track.Frames.Length - 1)];
        return BuildMatrix(
            Mathf.Lerp(start.X, end.X, fraction),
            Mathf.Lerp(start.Y, end.Y, fraction),
            Mathf.Lerp(start.Kx, end.Kx, fraction),
            Mathf.Lerp(start.Ky, end.Ky, fraction),
            Mathf.Lerp(start.Sx, end.Sx, fraction),
            Mathf.Lerp(start.Sy, end.Sy, fraction));
    }

    /// <summary>
    /// Overlay matrix used by AttachToAnotherReanimation: current attach-track
    /// transform * inverse(base-pose transform at the current animation start).
    /// </summary>
    public Transform2D GetAttachOverlayTransform(string attachTrackName)
    {
        var current = GetTrackTransform(attachTrackName, basePose: false);
        var basePose = GetTrackTransform(attachTrackName, basePose: true);
        return current * basePose.AffineInverse();
    }

    /// <summary>Attach delta relative to an explicit frame; the head layer must use
    /// the head animation's start frame, not the body animation's start frame.</summary>
    public Transform2D GetAttachOverlayTransform(string attachTrackName, int baseFrame)
    {
        if (_definition?.FindTrack(attachTrackName) is not { } track)
            throw new ArgumentException($"track '{attachTrackName}' not found in '{_definition?.Name ?? "<none>"}'", nameof(attachTrackName));

        var current = GetTrackTransform(attachTrackName, basePose: false);
        var before = track.Frames[Mathf.Clamp(baseFrame, 0, track.Frames.Length - 1)];
        var after = track.Frames[Mathf.Clamp(baseFrame + 1, 0, track.Frames.Length - 1)];
        var basePose = BuildMatrix(before.X, before.Y, before.Kx, before.Ky, before.Sx, before.Sy);
        return current * basePose.AffineInverse();
    }

    /// <summary>Track origin in this node's local draw space (overlay applied unless base pose is requested).</summary>
    public Vector2 GetTrackPointLocal(string trackName, Vector2 localOffset = default, bool basePose = false)
    {
        var matrix = GetTrackTransform(trackName, basePose);
        var point = matrix.BasisXform(localOffset) + matrix.Origin;
        return basePose ? point : OverlayTransform.BasisXform(point) + OverlayTransform.Origin;
    }

    /// <summary>Track origin in world space (node transform included).</summary>
    public Vector2 GetTrackPointGlobal(string trackName, Vector2 localOffset = default, bool basePose = false) =>
        ToGlobal(GetTrackPointLocal(trackName, localOffset, basePose));

    public List<string> GetVisibleTrackNames()
    {
        var names = new List<string>();
        if (_definition == null)
            return names;
        var (before, after, fraction) = CurrentPair();
        foreach (var track in _definition.Tracks)
        {
            if (HiddenTracks.Contains(track.Name))
                continue;
            var frame = track.Frames[before];
            var f = frame.F;
            if (TruncateDisappearingFrames && frame.F >= 0f && track.Frames[after].F < 0f && fraction > 0f)
                f = -1f;
            if (Mathf.RoundToInt(f) >= 0 && !string.IsNullOrEmpty(frame.Image) &&
                _definition.GetTexture(frame.Image) != null)
                names.Add(track.Name);
        }
        return names;
    }

    public override void _Draw()
    {
        LastDrawnPartCount = 0;
        if (_definition == null || _animation == null)
            return;

        TextureFilter = TextureFilterEnum.Linear;
        var (before, after, fraction) = CurrentPair();
        var tint = Tint;
        tint.A *= Mathf.Clamp(Opacity, 0f, 1f);
        var drawn = 0;

        foreach (var track in _definition.Tracks)
        {
            if (HiddenTracks.Contains(track.Name))
                continue;

            var frameBefore = track.Frames[before];
            var frameAfter = track.Frames[after];
            var f = frameBefore.F;
            if (TruncateDisappearingFrames && frameBefore.F >= 0f && frameAfter.F < 0f && fraction > 0f)
                f = -1f;
            var cel = Mathf.RoundToInt(f);
            if (cel < 0 || string.IsNullOrEmpty(frameBefore.Image))
                continue;

            var info = _definition.GetTexture(frameBefore.Image);
            if (TrackImageOverrides.TryGetValue(track.Name, out var overrideSymbol) &&
                _definition.GetTexture(overrideSymbol) is { } overrideInfo)
                info = overrideInfo;
            if (info == null)
                continue;

            var alpha = Mathf.Lerp(frameBefore.A, frameAfter.A, fraction) * tint.A;
            if (alpha <= 0.001f)
                continue;

            cel %= info.Columns;
            if (cel < 0)
                cel += info.Columns;

            var x = Mathf.Lerp(frameBefore.X, frameAfter.X, fraction);
            var y = Mathf.Lerp(frameBefore.Y, frameAfter.Y, fraction);
            var kx = Mathf.Lerp(frameBefore.Kx, frameAfter.Kx, fraction);
            var ky = Mathf.Lerp(frameBefore.Ky, frameAfter.Ky, fraction);
            var sx = Mathf.Lerp(frameBefore.Sx, frameAfter.Sx, fraction);
            var sy = Mathf.Lerp(frameBefore.Sy, frameAfter.Sy, fraction);

            var rx = -Mathf.DegToRad(kx);
            var ry = -Mathf.DegToRad(ky);
            var xAxis = new Vector2(Mathf.Cos(rx) * sx, -Mathf.Sin(rx) * sx);
            var yAxis = new Vector2(Mathf.Sin(ry) * sy, Mathf.Cos(ry) * sy);
            // PVZ reanim images use the top-left corner as the anchor.
            var quad = new Transform2D(xAxis, yAxis, new Vector2(x, y));

            var destination = new Rect2(Vector2.Zero, new Vector2(info.CelWidth, info.CelHeight));
            var source = new Rect2(cel * info.CelWidth, 0f, info.CelWidth, info.CelHeight);
            DrawSetTransformMatrix(OverlayTransform * quad);
            DrawTextureRectRegion(info.Texture, destination, source,
                new Color(tint.R, tint.G, tint.B, alpha));
            drawn++;
        }

        DrawSetTransformMatrix(Transform2D.Identity);
        LastDrawnPartCount = drawn;
    }

    private (int Before, int After, float Fraction) CurrentPair()
    {
        if (_animation == null)
            return (0, 0, 0f);
        var count = _animation.FrameCount;
        var local = Mathf.Clamp(_cursor, 0f, count - 0.0001f);
        var offset = Mathf.Min((int)Mathf.Floor(local), count - 1);
        var fraction = Mathf.Clamp(local - offset, 0f, 1f);
        var before = _animation.StartFrame + offset;
        var after = Mathf.Min(before + 1, _animation.EndFrame);
        return (before, after, fraction);
    }

    /// <summary>Build the PvZ transform matrix. Public so attach-point users can share it.</summary>
    public static Transform2D BuildMatrix(float x, float y, float kx, float ky, float sx, float sy)
    {
        var rx = -Mathf.DegToRad(kx);
        var ry = -Mathf.DegToRad(ky);
        var xAxis = new Vector2(Mathf.Cos(rx) * sx, -Mathf.Sin(rx) * sx);
        var yAxis = new Vector2(Mathf.Sin(ry) * sy, Mathf.Cos(ry) * sy);
        return new Transform2D(xAxis, yAxis, new Vector2(x, y));
    }
}
