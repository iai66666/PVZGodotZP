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
    private Transform2D _overlayTransform = Transform2D.Identity;
    private ReanimPlayer? _additivePass;
    private float _extraAdditive;
    private TrackBlendState[]? _trackBlends;
    private float _blendTickAccumulator;
    private bool _frozen;

    /// <summary>Per-track StartBlend snapshot: ReanimatorTrackInstance::mBlendTransform/Counter/Time.</summary>
    private sealed class TrackBlendState
    {
        public float X, Y, Kx, Ky, Sx, Sy, Alpha = 1f;
        public int Counter;
        public int Time;
    }

    public ReanimDefinition? Definition => _definition;
    public ReanimAnimation? CurrentAnimation => _animation;
    public bool IsPlaying { get; private set; }
    public bool IsFinished { get; private set; }
    public bool AutoAdvance { get; set; } = true;
    /// <summary>Source scene gate helper (house-entry ZombiesWon freezes non-winners):
    /// while frozen neither Advance() nor _Process changes the cursor, blend counters or
    /// shoot pose. Explicit Seek calls remain available to cutscene-owned players.</summary>
    public bool IsFrozen => _frozen;

    public void SetFrozen(bool frozen)
    {
        if (_frozen == frozen)
            return;
        _frozen = frozen;
        SetProcess(!frozen);
        QueueRedraw();
        SyncAdditivePass();
    }

    /// <summary>Applied in this player's local space before every track matrix (used by the head layer).</summary>
    public Transform2D OverlayTransform
    {
        get => _overlayTransform;
        set
        {
            _overlayTransform = value;
            SyncAdditivePass();
        }
    }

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
        SyncAdditivePass();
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
        SyncAdditivePass();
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
        SyncAdditivePass();
    }

    /// <summary>Advance playback by delta seconds. Loops wrap; one-shots hold the last frame.</summary>
    public void Advance(float delta)
    {
        if (_animation == null)
            return;
        if (_frozen)
            return;
        // Reanimation::Update decrements every track's mBlendCounter once per 100 Hz
        // update. Auto-advanced players receive real time; convert it to source ticks.
        if (!_paused && delta > 0f && HasActiveBlend)
            ConsumeBlendTime(delta * 100f);
        if (!IsPlaying || _paused || IsFinished)
        {
            SyncAdditivePass();
            return;
        }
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
                SyncAdditivePass();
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
        SyncAdditivePass();
    }

    public override void _Process(double delta)
    {
        if (AutoAdvance)
            Advance((float)delta);
        else
            SyncAdditivePass();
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
        SyncAdditivePass();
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
        var x = Mathf.Lerp(start.X, end.X, fraction);
        var y = Mathf.Lerp(start.Y, end.Y, fraction);
        var kx = Mathf.Lerp(start.Kx, end.Kx, fraction);
        var ky = Mathf.Lerp(start.Ky, end.Ky, fraction);
        var sx = Mathf.Lerp(start.Sx, end.Sx, fraction);
        var sy = Mathf.Lerp(start.Sy, end.Sy, fraction);
        if (!basePose && HasActiveBlend)
        {
            // Reanimation::GetCurrentTransform blends the current (new) transform toward
            // the StartBlend snapshot; attach overlays and muzzle sampling must see it.
            var f = start.F;
            if (TruncateDisappearingFrames && start.F >= 0f && end.F < 0f && fraction > 0f)
                f = -1f;
            var alpha = 1f;
            TryApplyBlend(IndexOfTrack(track), Mathf.RoundToInt(f),
                ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha);
        }
        return BuildMatrix(x, y, kx, ky, sx, sy);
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

    /// <summary>
    /// Image centre of the track at the current time: the original GetTrackMatrix() applies
    /// the track's half-cel pivot before the transform, so GetTrackPosition() returns this
    /// point. Used by DropHead/DropArm particle spawning (including the mower overlay pose).
    /// </summary>
    public Vector2 GetTrackCenterLocal(string trackName)
    {
        if (_definition?.FindTrack(trackName) is not { } track)
            throw new ArgumentException($"track '{trackName}' not found in '{_definition?.Name ?? "<none>"}'", nameof(trackName));
        var (before, _, _) = CurrentPair();
        var frame = track.Frames[Mathf.Clamp(before, 0, track.Frames.Length - 1)];
        var info = string.IsNullOrEmpty(frame.Image) ? null : _definition.GetTexture(frame.Image);
        var halfCel = info is null
            ? Vector2.Zero
            : new Vector2(info.CelWidth * 0.5f, info.CelHeight * 0.5f);
        return GetTrackPointLocal(trackName, halfCel);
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

    /// <summary>Normalized gray channel currently used by the extra additive pass (0 = off).</summary>
    public float ExtraAdditiveStrength => _extraAdditive;

    /// <summary>True when this player currently has a visible extra additive child pass.</summary>
    public bool HasExtraAdditivePass => _additivePass is { Visible: true };

    /// <summary>
    /// Original Reanimation::mEnableExtraAdditiveDraw / mExtraAdditiveColor: after the
    /// normal pass, draw every visible track a second time with additive blending and a
    /// grey tint. Plant::UpdateReanimColor (GOTY Plant.cpp:2701-2706) sets the gray to
    /// clamp(mEatenFlashCountdown*3, 0, 255); strength is that value / 255. 0 turns it off.
    /// The secondary pass is a lightweight child ReanimPlayer in additive blend mode that
    /// mirrors animation, cursor, overlay, hidden tracks and image overrides.
    /// </summary>
    public void SetExtraAdditive(float strength)
    {
        _extraAdditive = Mathf.Clamp(strength, 0f, 1f);
        if (_extraAdditive <= 0f)
        {
            if (_additivePass != null)
                _additivePass.Visible = false;
            return;
        }
        if (_definition == null || _animation == null)
            return;
        EnsureAdditivePass();
        _additivePass!.Modulate = new Color(_extraAdditive, _extraAdditive, _extraAdditive, 1f);
        _additivePass.Visible = true;
        SyncAdditivePass();
    }

    private void EnsureAdditivePass()
    {
        if (_additivePass != null)
            return;
        var pass = new ReanimPlayer
        {
            Name = "ExtraAdditivePass",
            AutoAdvance = false,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        pass.Configure(_definition!, _animation!.Name, _loop, _speed);
        AddChild(pass);
        pass.SetProcess(false);
        _additivePass = pass;
    }

    /// <summary>Keep the additive pass at the same pose as this player without advancing it.</summary>
    private void SyncAdditivePass()
    {
        var pass = _additivePass;
        if (pass is null || _extraAdditive <= 0f || !GodotObject.IsInstanceValid(pass))
            return;
        pass._definition = _definition;
        pass._animation = _animation;
        pass._cursor = _cursor;
        pass._speed = _speed;
        pass._loop = _loop;
        pass._paused = _paused;
        pass.IsPlaying = IsPlaying;
        pass.IsFinished = IsFinished;
        pass._overlayTransform = _overlayTransform;
        pass.TruncateDisappearingFrames = TruncateDisappearingFrames;
        pass._trackBlends = _trackBlends; // read-only mirror; the owner advances the blend ticks
        pass._blendTickAccumulator = 0f;
        pass.HiddenTracks.Clear();
        foreach (var track in HiddenTracks)
            pass.HiddenTracks.Add(track);
        pass.TrackImageOverrides.Clear();
        foreach (var pair in TrackImageOverrides)
            pass.TrackImageOverrides[pair.Key] = pair.Value;
        pass.QueueRedraw();
    }

    /// <summary>True while any track has an active StartBlend interpolation.</summary>
    public bool HasActiveBlend
    {
        get
        {
            if (_trackBlends is null)
                return false;
            foreach (var state in _trackBlends)
                if (state.Counter > 0)
                    return true;
            return false;
        }
    }

    /// <summary>Remaining source ticks of the longest active track blend (0 = none).</summary>
    public int MaxBlendCounter
    {
        get
        {
            var max = 0;
            if (_trackBlends is not null)
                foreach (var state in _trackBlends)
                    if (state.Counter > max) max = state.Counter;
            return max;
        }
    }

    /// <summary>Remaining blend ticks of one track (list index), for acceptance probes.</summary>
    public int TrackBlendCounter(int trackIndex) =>
        _trackBlends is not null && trackIndex >= 0 && trackIndex < _trackBlends.Length
            ? _trackBlends[trackIndex].Counter
            : 0;

    /// <summary>
    /// Original Reanimation::StartBlend(blendTicks) (Reanimator.cpp:1083-1100): snapshot
    /// the current transform of every track that is on a visible frame. After the caller
    /// switches animation, drawing blends from the new pose toward this recorded pose
    /// with factor mBlendCounter/mBlendTime; every 100 Hz update decrements the counter.
    /// Plant::FindTargetAndFire calls aHeadReanim-&gt;StartBlend(20) before entering
    /// anim_shooting, and Plant::UpdateShooting calls it again before anim_head_idle.
    /// </summary>
    public bool StartBlend(int blendTicks)
    {
        if (_definition is null || _animation is null || blendTicks <= 0)
            return false;
        var count = _definition.Tracks.Count;
        if (count == 0)
            return false;
        if (_trackBlends is null || _trackBlends.Length != count)
        {
            _trackBlends = new TrackBlendState[count];
            for (var i = 0; i < count; i++)
                _trackBlends[i] = new TrackBlendState();
        }
        var (before, after, fraction) = CurrentPair();
        for (var i = 0; i < count; i++)
        {
            var track = _definition.Tracks[i];
            var frameBefore = track.Frames[Mathf.Clamp(before, 0, track.Frames.Length - 1)];
            var frameAfter = track.Frames[Mathf.Clamp(after, 0, track.Frames.Length - 1)];
            var f = frameBefore.F;
            if (TruncateDisappearingFrames && frameBefore.F >= 0f && frameAfter.F < 0f && fraction > 0f)
                f = -1f;
            var cel = Mathf.RoundToInt(f);
            var state = _trackBlends[i];
            if (cel < 0 || string.IsNullOrEmpty(frameBefore.Image) ||
                _definition.GetTexture(frameBefore.Image) is null)
            {
                state.Counter = 0;
                state.Time = 0;
                continue;
            }
            var x = Mathf.Lerp(frameBefore.X, frameAfter.X, fraction);
            var y = Mathf.Lerp(frameBefore.Y, frameAfter.Y, fraction);
            var kx = Mathf.Lerp(frameBefore.Kx, frameAfter.Kx, fraction);
            var ky = Mathf.Lerp(frameBefore.Ky, frameAfter.Ky, fraction);
            var sx = Mathf.Lerp(frameBefore.Sx, frameAfter.Sx, fraction);
            var sy = Mathf.Lerp(frameBefore.Sy, frameAfter.Sy, fraction);
            var alpha = Mathf.Lerp(frameBefore.A, frameAfter.A, fraction);
            // StartBlend records GetCurrentTransform(), i.e. a blend already in progress
            // is folded into the new snapshot before its counter is restarted.
            if (state.Counter > 0 && state.Time > 0)
            {
                var oldFactor = Mathf.Clamp(state.Counter / (float)state.Time, 0f, 1f);
                BlendTrackValues(ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha, state, oldFactor);
            }
            state.X = x;
            state.Y = y;
            state.Kx = kx;
            state.Ky = ky;
            state.Sx = sx;
            state.Sy = sy;
            state.Alpha = alpha;
            state.Time = blendTicks;
            state.Counter = blendTicks;
        }
        _blendTickAccumulator = 0f;
        QueueRedraw();
        SyncAdditivePass();
        return true;
    }

    /// <summary>
    /// One 100 Hz Reanimation::Update tick for a seek-driven player (head anim_shooting
    /// whose cursor is driven from the simulation's ShotTick rather than Advance(delta)).
    /// </summary>
    public void StepBlendTick()
    {
        if (_paused || !HasActiveBlend)
            return;
        DecrementBlend(1);
        QueueRedraw();
        SyncAdditivePass();
    }

    private void ConsumeBlendTime(float sourceTicks)
    {
        _blendTickAccumulator += sourceTicks;
        var ticks = (int)_blendTickAccumulator;
        if (ticks <= 0)
            return;
        _blendTickAccumulator -= ticks;
        DecrementBlend(ticks);
    }

    private void DecrementBlend(int ticks)
    {
        if (_trackBlends is null || ticks <= 0)
            return;
        foreach (var state in _trackBlends)
            if (state.Counter > 0)
                state.Counter = Math.Max(0, state.Counter - ticks);
    }

    private bool TryApplyBlend(int trackIndex, int cel, ref float x, ref float y, ref float kx,
        ref float ky, ref float sx, ref float sy, ref float alpha)
    {
        if (cel < 0 || _trackBlends is null || trackIndex < 0 || trackIndex >= _trackBlends.Length)
            return false;
        var state = _trackBlends[trackIndex];
        if (state.Counter <= 0 || state.Time <= 0)
            return false;
        var factor = Mathf.Clamp(state.Counter / (float)state.Time, 0f, 1f);
        BlendTrackValues(ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha, state, factor);
        return true;
    }

    /// <summary>Reanimator::BlendTransform: linear lerp of x/y/scale/alpha/skew toward the recorded pose.</summary>
    private static void BlendTrackValues(ref float x, ref float y, ref float kx, ref float ky,
        ref float sx, ref float sy, ref float alpha, TrackBlendState old, float factor)
    {
        x = Mathf.Lerp(x, old.X, factor);
        y = Mathf.Lerp(y, old.Y, factor);
        sx = Mathf.Lerp(sx, old.Sx, factor);
        sy = Mathf.Lerp(sy, old.Sy, factor);
        alpha = Mathf.Lerp(alpha, old.Alpha, factor);
        // When the recorded skew differs by more than 180 degrees from the new one, the
        // original ignores (collapses to the new value) instead of rotating the long way.
        var oldKx = old.Kx;
        while (oldKx > kx + 180f) oldKx = kx;
        while (oldKx < kx - 180f) oldKx = kx;
        var oldKy = old.Ky;
        while (oldKy > ky + 180f) oldKy = ky;
        while (oldKy < ky - 180f) oldKy = ky;
        kx = Mathf.Lerp(kx, oldKx, factor);
        ky = Mathf.Lerp(ky, oldKy, factor);
    }

    private int IndexOfTrack(ReanimTrack track)
    {
        if (_definition is not null)
            for (var i = 0; i < _definition.Tracks.Count; i++)
                if (ReferenceEquals(_definition.Tracks[i], track))
                    return i;
        return -1;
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

        for (var trackIndex = 0; trackIndex < _definition.Tracks.Count; trackIndex++)
        {
            var track = _definition.Tracks[trackIndex];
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

            var alpha = Mathf.Lerp(frameBefore.A, frameAfter.A, fraction);
            var x = Mathf.Lerp(frameBefore.X, frameAfter.X, fraction);
            var y = Mathf.Lerp(frameBefore.Y, frameAfter.Y, fraction);
            var kx = Mathf.Lerp(frameBefore.Kx, frameAfter.Kx, fraction);
            var ky = Mathf.Lerp(frameBefore.Ky, frameAfter.Ky, fraction);
            var sx = Mathf.Lerp(frameBefore.Sx, frameAfter.Sx, fraction);
            var sy = Mathf.Lerp(frameBefore.Sy, frameAfter.Sy, fraction);
            // StartBlend: blend the new clip's pose toward the recorded old transform.
            if (HasActiveBlend)
                TryApplyBlend(trackIndex, cel, ref x, ref y, ref kx, ref ky, ref sx, ref sy, ref alpha);
            alpha *= tint.A;
            if (alpha <= 0.001f)
                continue;

            cel %= info.Columns;
            if (cel < 0)
                cel += info.Columns;

            var rx = -Mathf.DegToRad(kx);
            var ry = -Mathf.DegToRad(ky);
            var xAxis = new Vector2(Mathf.Cos(rx) * sx, -Mathf.Sin(rx) * sx);
            var yAxis = new Vector2(Mathf.Sin(ry) * sy, Mathf.Cos(ry) * sy);
            // Original 0x4723B0 builds Overlay*A*T(halfCel) and 0x512650 draws centred
            // vertices ±halfCel: local q -> A*(q+half) = A*(0..celW,0..celH), so track
            // (x,y) is the image top-left and Rect2(0,0,celW,celH) is the equivalent quad.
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
