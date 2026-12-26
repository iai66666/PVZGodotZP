using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Original REANIM_ZOMBIE_CHARRED replacement from Zombie::ApplyBurn (local 1.0.0.1051
/// FUN_00532b70 regular branch): AddReanimation(mPosX+22, mPosY-10, mRenderOrder,
/// REANIM_ZOMBIE_CHARRED) followed by mAnimRate *= RandRangeFloat(0.9, 1.1). The reanim is
/// independent of the zombie (which DieWithLoot removes on the same tick) and runs its full
/// 43-frame timeline once at the definition fps (15) * AshRateFactor. Each 100 Hz board tick
/// is one Reanimation::Update: mAnimTime += 0.01f * mAnimRate / mFrameCount (float32); once
/// mAnimTime reaches 1.0 the PLAY_ONCE reanim is dead and removed (EffectSystem clears it).
/// Tick-driven, so 30/60/144 render FPS show identical frames. A sibling of the dead actor
/// (parented to the entity layer) so QueueFree() of the zombie never frees this corpse.
/// </summary>
public partial class AshCorpseNode : Node2D
{
    private ReanimPlayer? _player;
    private ReanimDefinition? _definition;
    private float _animTime;
    private float _stepPerTick;
    private float _rateFps;
    private float _rateFactor = 1f;
    private int _startTick;
    private int _updatesApplied;
    private int _totalTicks;
    private int _lastSyncedTick = int.MinValue;
    private bool _finished;
    private string _reanimName = string.Empty;
    private string _animationName = string.Empty;
    // r122: the corpse timeline length is the SELECTED ANIMATION's frame count, not the whole
    // reanim file timeline. Zombie_charred_zamboni has 54 timeline frames but anim_crumble is
    // frames 22..53 = 32 frames; SetFramesForLayer('anim_crumble') sets mFrameCount=32 so the
    // source corpse lives 32/(15*rateFactor) seconds and its displayed pose is mAnimTime*(32-1).
    private int _animationFrameCount = 1;

    public ReanimPlayer? Player => _player;
    public ReanimDefinition? Definition => _definition;
    public string ReanimName => _reanimName;
    public string AnimationName => _animationName;
    public float RateFps => _rateFps;
    public float RateFactor => _rateFactor;
    /// <summary>r132 LittleTrouble: original charred reanim OverrideScale(mScaleZombie).</summary>
    public float CorpseScale { get; private set; } = 1f;
    public float AnimTime => _animTime;
    public float StepPerTick => _stepPerTick;
    public int FrameCount => _definition?.TimelineFrames ?? 0;
    /// <summary>Selected animation's frame count (original Reanimation::mFrameCount).</summary>
    public int AnimationFrameCount => _animationFrameCount;
    public int StartTick => _startTick;
    public int UpdatesApplied => _updatesApplied;
    /// <summary>Number of 100 Hz Reanimation::Update calls needed to reach mAnimTime &gt;= 1.0.</summary>
    public int TotalTicks => _totalTicks;
    public bool Finished => _finished;

    /// <summary>
    /// Configures the one-shot charred timeline from BurnDefinition. Returns false when the
    /// reanim JSON or animation cannot be loaded (caller then leaves the actor harmlessly hidden).
    /// </summary>
    public bool Configure(ReanimAssetLibrary? library, BurnDefinition burn, float rateFactor, int startTick,
        float zombieScale = 1f, string? animationOverride = null, IReadOnlyList<string>? hiddenTracks = null)
    {
        if (library is null || burn is null)
            return false;
        _rateFactor = Math.Clamp(rateFactor, 0.0001f, 100f);
        _startTick = startTick;
        ReanimDefinition definition;
        try
        {
            definition = library.LoadDefinition(burn.Reanim);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"ASH corpse: reanim '{burn.Reanim}' load failed: {ex.Message}");
            return false;
        }
        var wanted = string.IsNullOrWhiteSpace(animationOverride) ? burn.Animation : animationOverride!;
        var animation = definition.FindAnimation(wanted) ?? definition.FirstAnimation;
        if (animation is null)
            return false;
        _definition = definition;
        _reanimName = burn.Reanim;
        _animationName = animation.Name;
        _rateFps = definition.Fps * _rateFactor;
        var frameCount = Math.Max(1, animation.FrameCount);
        _animationFrameCount = frameCount;
        _stepPerTick = 0.01f * _rateFps / frameCount;
        // Pre-compute the exact float32 tick count (Reanimation::Update clamps at >= 1.0).
        var time = 0f;
        var ticks = 0;
        while (time < 1f && ticks < 1000000)
        {
            time += _stepPerTick;
            ticks++;
        }
        _totalTicks = ticks;
        _animTime = 0f;
        _updatesApplied = 0;
        _finished = false;
        CorpseScale = float.IsFinite(zombieScale) && zombieScale > 0f ? zombieScale : 1f;
        _player = new ReanimPlayer { Name = "CharredReanim", AutoAdvance = false };
        _player.Configure(definition, animation.Name, loop: false, speed: 1f);
        _player.Scale = new Vector2(CorpseScale, CorpseScale);
        AddChild(_player);
        if (hiddenTracks is not null)
            foreach (var track in hiddenTracks)
                if (!string.IsNullOrWhiteSpace(track)) _player.HiddenTracks.Add(track);
        _player.SeekNormalized(0f);
        QueueRedraw();
        return true;
    }

    /// <summary>
    /// Advances the tick-driven corpse timeline to the given 100 Hz host tick. Idempotent for
    /// the same tick; the spawn tick (tick == StartTick) renders mAnimTime 0, the next tick
    /// performs the first Reanimation::Update. At mAnimTime &gt;= 1.0 the node removes itself.
    /// </summary>
    public void SyncToHostTick(int tick)
    {
        if (_finished || _player is null || tick == _lastSyncedTick || tick < _startTick)
            return;
        _lastSyncedTick = tick;
        var targetUpdates = tick - _startTick;
        while (_updatesApplied < targetUpdates && !_finished)
        {
            _updatesApplied++;
            _animTime += _stepPerTick;
            if (_animTime >= 1f)
            {
                _animTime = 1f;
                _finished = true;
                break;
            }
        }
        if (_finished)
        {
            QueueFree();
            return;
        }
        // r122: Reanimation::GetFrameTime for REANIM_PLAY_ONCE uses aFrameCount=mFrameCount-1.
        // The old SeekNormalized(mAnimTime) sampled mAnimTime*frameCount (one cel ahead and, for
        // sub-range animations such as charred zamboni, over the wrong total frame count).
        _player.SeekFramePosition(Mathf.Clamp(_animTime, 0f, 1f) * Math.Max(0, _animationFrameCount - 1));
        QueueRedraw();
    }

    /// <summary>Normalized source frame cursor (mAnimTime * mFrameCount), for probes.</summary>
    public float NormalizedCursor => _player is null ? 0f : _player.Cursor / Math.Max(1f, _player.CurrentAnimation?.FrameCount ?? 1f);
}
