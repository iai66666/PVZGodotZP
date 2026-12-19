using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>r118 residual-b B-01: one live REANIM_SPLASH node (Splash.json, overlay).</summary>
public sealed class SplashVisualNode
{
    public ReanimPlayer Player = null!;
    public int LastAge = -1;
}

public sealed partial class LevelScene
{
    private readonly Dictionary<int, SplashVisualNode> _splashNodes = new();
    private readonly List<int> _splashDeadKeys = new();
    private string _splashReanimName = "Splash";

    /// <summary>
    /// r118 residual-b B-01: ReanimationType::REANIM_SPLASH (splash.json, 14 frames @18 fps).
    /// Source AddReanimation leaves mLoopType=REANIM_PLAY_ONCE and mAnimTime=0; the runtime
    /// mirrors Reanimation::Update (LevelRuntime.AdvanceSplashEffects). GetFrameTime for
    /// REANIM_PLAY_ONCE maps mAnimTime over mFrameCount-1 intervals, so the seek position is
    /// AnimTime * (TimelineFrames - 1) on a 0..TimelineFrames-1 PLAY_ONCE range.
    /// </summary>
    private void SyncSplashNodes()
    {
        if (_runtime is null) return;
        var states = _runtime.SplashEffects;
        if (states.Count == 0 && _splashNodes.Count == 0) return;
        var live = new HashSet<int>();
        foreach (var state in states)
        {
            live.Add(state.Serial);
            if (!_splashNodes.TryGetValue(state.Serial, out var node))
            {
                var definition = _assets.Reanim(_splashReanimName);
                if (definition is null) continue;
                var player = new ReanimPlayer
                {
                    Name = $"Splash_{state.Serial}",
                    AutoAdvance = false,
                    ZIndex = state.ZIndex,
                };
                try { player.Configure(definition, definition.FirstAnimation?.Name ?? "anim_all", loop: false, speed: 1f); }
                catch (Exception) { player.QueueFree(); continue; }
                // REANIM_PLAY_ONCE over the full definition timeline (mFrameStart=0, mFrameCount=14).
                player.PlayFrameRange("splash", 0, Math.Max(0, definition.TimelineFrames - 1), loop: false, speed: 1f);
                player.AutoAdvance = false;
                node = new SplashVisualNode { Player = player };
                _entityRoot.AddChild(player);
                _splashNodes[state.Serial] = node;
            }
            var body = node.Player;
            body.Position = new Vector2(state.X, state.Y);
            body.Scale = new Vector2(state.ScaleX, state.ScaleY);
            var frames = Math.Max(1, body.Definition?.TimelineFrames ?? LevelRuntime.SplashTimelineFrames);
            body.SeekFramePosition(Math.Clamp(state.AnimTime, 0f, 0.999999f) * (frames - 1));
            node.LastAge = state.AgeTicks;
        }
        if (_splashNodes.Count != live.Count)
        {
            _splashDeadKeys.Clear();
            foreach (var key in _splashNodes.Keys)
                if (!live.Contains(key)) _splashDeadKeys.Add(key);
            foreach (var key in _splashDeadKeys)
            {
                if (_splashNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
            }
        }
    }
}
