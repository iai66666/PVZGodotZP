using System;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Drives zombie walking from the real Zombie.json _ground track.
/// UpdateWalking @0x52AA40: with reanim use _ground velocity; mFrame lands in
/// 0..2/6..8 only on the no-reanim path. This class is the reanim path; the
/// planted/platform windows 61..66 and 84..90 keep mX still. The visual X is
/// advanced by the _ground delta, never by a fixed per-frame pixel.
/// Scale is the reanim runtime scale (1 for this bundle); evidence boundary:
/// reanim units -> pixels final scale still needs runtime measurement.
/// </summary>
public sealed class ZombieGaitAnimator
{
    public const int StartFrame = 44;
    public const int EndFrame = 90;
    public const int FrameCount = EndFrame - StartFrame + 1;
    public const float StartX = -9.8f;
    public const float EndX = 40.0f;
    public const float Distance = EndX - StartX;

    private readonly ReanimDefinition _definition;
    private readonly float[] _groundX = new float[FrameCount];
    private float _cursor = StartFrame;
    private float _frameAccumulator;

    public ZombieGaitAnimator(ReanimDefinition definition)
    {
        _definition = definition;
        var track = definition.FindTrack("_ground")
                    ?? throw new ArgumentException("Zombie definition has no _ground track", nameof(definition));
        var animation = definition.FindAnimation("anim_walk")
                        ?? throw new ArgumentException("Zombie definition has no anim_walk", nameof(definition));
        var first = Math.Max(StartFrame, animation.StartFrame);
        var last = Math.Min(EndFrame, animation.EndFrame);
        if (last < first)
            throw new ArgumentException("anim_walk and _ground do not overlap", nameof(definition));
        for (var frame = StartFrame; frame <= EndFrame; frame++)
        {
            var x = track.Frames[Math.Clamp(frame, 0, track.Frames.Length - 1)].X;
            _groundX[frame - StartFrame] = x;
        }
    }

    public float Speed { get; set; } = 0.3f;
    public bool Backwards { get; set; }
    public float VisualX { get; private set; }
    public float Cursor => _cursor;
    public float Normalized => (_cursor - StartFrame) / (float)FrameCount;
    public float NetDistance => _groundX[EndFrame - StartFrame] - _groundX[0];

    public void ResetVisual(float x)
    {
        VisualX = x;
        _cursor = StartFrame;
        _frameAccumulator = 0f;
    }

    public void SeekFrame(int frame)
    {
        _cursor = Math.Clamp(frame, StartFrame, EndFrame);
        _frameAccumulator = 0f;
    }

    public static bool IsPlanted(int frame) => frame is >= 61 and <= 66 or >= 84 and <= 90;

    public float StepFrame()
    {
        var frame = (int)MathF.Round(_cursor);
        var next = frame + 1;
        if (next > EndFrame)
        {
            _cursor = StartFrame;
            return 0f;
        }
        var delta = IsPlanted(frame) || IsPlanted(next)
            ? 0f
            : -(_groundX[next - StartFrame] - _groundX[frame - StartFrame]);
        _cursor = next;
        return delta;
    }

    /// <summary>Advance the reanim cursor by speed; returns the visual mX delta.</summary>
    public float Advance(bool chilled = false)
    {
        var framesPerTick = Speed * FrameCount / Distance * (chilled ? 0.5f : 1f);
        _frameAccumulator += framesPerTick;
        var delta = 0f;
        while (_frameAccumulator >= 1f)
        {
            _frameAccumulator -= 1f;
            delta += StepFrame();
        }
        if (Backwards)
            delta = -delta;
        VisualX += delta;
        return delta;
    }

    public float SampleGroundX(float cursor)
    {
        var frame = Math.Clamp((int)MathF.Round(cursor), StartFrame, EndFrame);
        return _groundX[frame - StartFrame];
    }

    public static ZombieGaitAnimator? TryCreate(ReanimDefinition? definition)
    {
        if (definition?.FindTrack("_ground") == null || definition.FindAnimation("anim_walk") == null)
            return null;
        try
        {
            return new ZombieGaitAnimator(definition);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public ReanimDefinition Definition => _definition;
}
