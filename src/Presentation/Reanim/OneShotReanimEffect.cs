using System;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// W4 Z_18: one-shot source reanimation added by AddReanimation (Digger_rising_dirt /
/// Zombie_surprise). Lifetime is driven by the host's 100 Hz tick so 30/60/144 render FPS
/// sample the same frame. The node is a sibling of the actor and frees itself when finished.
/// </summary>
public partial class OneShotReanimEffect : Node2D
{
    private ReanimPlayer? _player;
    private Func<int>? _tick;
    private int _startTick;
    private int _totalUpdates;
    private int _frameCount;
    private float _rateFps;
    private bool _loop;
    private Node2D? _followSource;
    private Vector2 _followOffset;

    /// <summary>R19: true only for AddAttachedReanim-style one-shots (normal Newspaper
    /// DropShield Zombie_surprise). Ordinary AddReanimation one-shots are not attached.</summary>
    public bool IsFollowAttached => _followSource is not null;

    /// <summary>R20: source reanimation type key (e.g. "Zombie_surprise") for type-selective
    /// AttachmentReanimTypeDie. Set by Configure from the event spec.</summary>
    public string ReanimName { get; private set; } = "";

    public bool Configure(ReanimAssetLibrary assets, string reanim, string animation, float rateFps, bool loop)
    {
        ReanimDefinition def;
        try { def = assets.LoadDefinition(reanim); }
        catch (Exception ex) { GD.PushWarning($"OneShotReanim '{reanim}': {ex.Message}"); return false; }
        var player = new ReanimPlayer { Name = "OneShot", AutoAdvance = false };
        ReanimName = reanim;
        _rateFps = rateFps;
        _loop = loop;
        _frameCount = Math.Max(1, def.TimelineFrames);
        if (string.IsNullOrWhiteSpace(animation))
        {
            // R6-V1: ReanimPlayer.PlayFrameRange requires _definition bound first. Use
            // ConfigureFrameRange so both the definition and the full global timeline are set.
            if (!player.ConfigureFrameRange(def, "full", 0, _frameCount - 1, loop, 1f))
                return false;
        }
        else
        {
            var anim = def.FindAnimation(animation);
            if (anim is null)
            {
                GD.PushWarning($"OneShotReanim '{reanim}': animation '{animation}' not found");
                return false;
            }
            // R6-V1: bind the loaded definition before TryPlay/Play (the old new ReanimPlayer
            // never got Configure, so _definition stayed null and every one-shot was dropped).
            player.Configure(def, anim.Name, loop, 1f);
            _frameCount = Math.Max(1, anim.FrameCount);
        }
        AddChild(player);
        _player = player;
        _totalUpdates = OneShotReanimRules.TotalUpdates(_frameCount, rateFps);
        return true;
    }

    public void Begin(Func<int> tickProvider, int tick)
    {
        _tick = tickProvider;
        _startTick = tick;
    }

    /// <summary>R19: follow (not copy) the actor raw position at a fixed raw-mPos offset.
    /// The owner calls SyncFollowNow after its Position update each 100 Hz step so the node is
    /// already at actor.X-11,actor.Y between ticks; _Process also syncs for render frames.
    /// If the source disappears/queues deletion the attachment dies (source AttachmentDie).</summary>
    public void Follow(Node2D source, Vector2 offset)
    {
        _followSource = source;
        _followOffset = offset;
        SyncFollowNow();
    }

    public void SyncFollowNow()
    {
        if (_followSource is null) return;
        if (!GodotObject.IsInstanceValid(_followSource) || _followSource.IsQueuedForDeletion())
        {
            ReanimationDie();
            return;
        }
        Position = GetParent() == _followSource ? _followOffset : _followSource.Position + _followOffset;
    }

    /// <summary>R20: Reanimation::ReanimationDie — immediately stop drawing and detach/free.
    /// Detaching immediately makes the death-start kill observable as zero nodes in the scene
    /// tree (not merely queued until frame end); Visible=false guarantees no draw even before
    /// the queued free is processed. Used by death PlayDeathAnim 8956 AttachmentReanimTypeDie.</summary>
    public void ReanimationDie()
    {
        if (IsQueuedForDeletion()) return;
        Visible = false;
        GetParent()?.RemoveChild(this);
        QueueFree();
    }

    public override void _Process(double delta)
    {
        _ = delta;
        if (_player is null || _tick is null) return;
        SyncFollowNow();
        if (IsQueuedForDeletion() || !IsInsideTree()) return;
        var elapsed = _tick() - _startTick;
        if (elapsed < 0) elapsed = 0;
        // R7-V1: source Reanimation::Update/GetFrameTime PLAY_ONCE mapping is
        // mAnimTime = elapsed*rate/(frameCount*100), framePos = mAnimTime*(frameCount-1).
        // The old elapsed*rate/100 skipped the (N-1)/N factor and was N/(N-1) too fast
        // (Puff +12.5%, reached its invisible last frame ~8 ticks early). Keep totalUpdates=
        // ceil(N*100/rate) unchanged.
        var cursor = OneShotReanimRules.FramePosition(elapsed, _frameCount, _rateFps, _loop);
        _player.AutoAdvance = false;
        _player.SeekFramePosition(cursor);
        if (!_loop && elapsed >= _totalUpdates)
            QueueFree();
    }
}
