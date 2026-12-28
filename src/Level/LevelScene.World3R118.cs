using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

public sealed class FirePeaVisualNode
{
    public ReanimPlayer Player = null!;
    public int LastAge = -1;
    public float LastRate = -1f;
}

public sealed class FireImpactVisualNode
{
    public ReanimPlayer Player = null!;
    public int LastAge = -1;
}

public sealed partial class LevelScene
{
    private readonly Dictionary<int, FirePeaVisualNode> _firePeaNodes = new();
    private readonly Dictionary<int, FireImpactVisualNode> _fireImpactNodes = new();
    private readonly List<int> _firePeaDeadKeys = new();
    private readonly List<int> _fireImpactDeadKeys = new();

    /// <summary>
    /// r116 3-8 FIRE_PEA rendering. Projectile.cpp 996-998: aImage=nullptr for PROJECTILE_FIREBALL;
    /// ConvertToFireball 1208-1220 attaches REANIM_FIRE_PEA at (-25,-25); MOTION_BACKWARDS
    /// (SPLIT_PEA BACK_PEA after r151 Torchwood conversion) adds +80 to that X and calls
    /// OverrideScale(-1,1) -> position X+55, mirrored local X. mLoopType=LOOP, mAnimRate=RandRangeFloat(50,80).
    /// One ReanimPlayer per live FirePeaProjectile, explicitly seeked on the 100 Hz clock
    /// (FireElapsedTicks * FireAnimRate / 100 frames, wrapped over the full 25-frame timeline).
    /// </summary>
    private void SyncFirePeaNodes()
    {
        if (_runtime is null) return;
        // r128: only allocate the removal-check set when a fireball is actually present;
        // ordinary levels have none but this used to allocate a HashSet every frame.
        HashSet<int>? live = null;
        foreach (var projectile in _runtime.Projectiles)
        {
            if (projectile is not FirePeaProjectile fire) continue;
            (live ??= new HashSet<int>()).Add(projectile.Id);
            if (!_firePeaNodes.TryGetValue(projectile.Id, out var node))
            {
                var definition = _assets.Reanim(fire.Definition.Reanim);
                if (definition is null) continue;
                var player = new ReanimPlayer
                {
                    Name = $"FirePeaProjectile_{projectile.Id}",
                    AutoAdvance = false,
                    // r134: REANIM_FIRE_PEA is the whole FIRE_PEA projectile body. It is a direct
                    // child of EntityRoot, so ZIndex is the EntityRoot-relative row band value
                    // row*10+2 (eff 7..57): above that row's plant/zombie/hit particles, below
                    // the next row's first slot and below the mower/splash by same-z tree order.
                    // It shares the row cel layer's effective z and, appended later to EntityRoot,
                    // paints just above that layer. Row is fixed for the projectile's lifetime.
                    ZIndex = ProjectileRowLayerRules.FireReanimZ(fire.Row),
                };
                try { player.Configure(definition, definition.FirstAnimation?.Name ?? "anim_all", loop: true, speed: 1f); }
                catch (Exception) { player.QueueFree(); continue; }
                player.AutoAdvance = false;
                node = new FirePeaVisualNode { Player = player };
                _entityRoot.AddChild(player);
                _firePeaNodes[projectile.Id] = node;
            }
            var body = node.Player;
            body.Position = new Vector2(projectile.X + fire.ReanimOffsetX,
                projectile.Y + fire.Definition.FireReanimOffsetY);
            body.Scale = fire.ReanimMirroredX ? new Vector2(-1f, 1f) : Vector2.One;
            var frames = Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1);
            var rate = fire.FireAnimRate > 0f ? fire.FireAnimRate : fire.Definition.FireReanimRateMin;
            // r118 residual-b B-06: Reanimation::Update adds 0.01*mAnimRate/mFrameCount per 100 Hz
            // update (FireElapsedTicks counts those updates, including the conversion tick's
            // AttachmentUpdateAndMove->Attachment::Update). REANIM_LOOP wraps mAnimTime at 1.0
            // and GetFrameTime maps it over (mFrameCount-1) intervals, not mFrameCount.
            var normalized = fire.FireElapsedTicks * rate * 0.01f / frames;
            normalized -= MathF.Floor(normalized);
            var wrapped = normalized * (frames - 1);
            body.SeekFramePosition(wrapped);
            node.LastAge = fire.FireElapsedTicks;
            node.LastRate = rate;
        }
        if (_firePeaNodes.Count != (live?.Count ?? 0))
        {
            _firePeaDeadKeys.Clear();
            foreach (var key in _firePeaNodes.Keys)
                if (live is null || !live.Contains(key)) _firePeaDeadKeys.Add(key);
            foreach (var key in _firePeaDeadKeys)
            {
                if (_firePeaNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
            }
        }
    }

    /// <summary>
    /// r116 3-8 fireball impact REANIM_JALAPENO_FIRE (Projectile.cpp 874-884): added at
    /// (mPosX+38, mPosY-20), mAnimTime=0.25, mAnimRate=24, OverrideScale(0.7,0.4).
    /// r118 residual-b B-06: exact Reanimation::Update lifetime (PLAY_ONCE, mFrameCount=13,
    /// death at mAnimTime>=1 after 41 updates) and GetFrameTime position mAnimTime*(mFrameCount-1).
    /// </summary>
    private void SyncFireImpactNodes()
    {
        if (_runtime is null) return;
        var states = _runtime.FireImpacts;
        if (states.Count == 0 && _fireImpactNodes.Count == 0) return;
        var live = new HashSet<int>();
        foreach (var state in states)
        {
            live.Add(state.Serial);
            if (!_fireImpactNodes.TryGetValue(state.Serial, out var node))
            {
                var definition = _assets.Reanim(state.Reanim);
                if (definition is null) continue;
                var player = new ReanimPlayer
                {
                    Name = $"FireballImpact_{state.Serial}",
                    AutoAdvance = false,
                    ZIndex = state.ZIndex,
                };
                try { player.Configure(definition, definition.FirstAnimation?.Name ?? "anim_all", loop: false, speed: 1f); }
                catch (Exception) { player.QueueFree(); continue; }
                var fps = Math.Max(0.001f, definition.Fps);
                player.PlayFrameRange("fireball_impact", 0, Math.Max(0, definition.TimelineFrames - 1),
                    loop: false, speed: state.RateFps / fps);
                player.AutoAdvance = false;
                node = new FireImpactVisualNode { Player = player };
                _entityRoot.AddChild(player);
                _fireImpactNodes[state.Serial] = node;
            }
            var body = node.Player;
            body.Position = new Vector2(state.X, state.Y);
            body.Scale = new Vector2(state.ScaleX, state.ScaleY);
            var frames = Math.Max(1, body.Definition?.TimelineFrames ?? state.FrameCount);
            // r118 residual-b B-06: REANIM_PLAY_ONCE GetFrameTime = mAnimTime * (mFrameCount - 1).
            // state.AnimTime is the source mAnimTime after this tick's EffectSystem update.
            var frameSpan = state.FullLastFrame ? frames : Math.Max(1, frames - 1);
            body.SeekFramePosition(Math.Clamp(Math.Clamp(state.AnimTime, 0f, 1f) * frameSpan, 0f, frames - 1));
            node.LastAge = state.AgeTicks;
        }
        if (_fireImpactNodes.Count != live.Count)
        {
            _fireImpactDeadKeys.Clear();
            foreach (var key in _fireImpactNodes.Keys)
                if (!live.Contains(key)) _fireImpactDeadKeys.Add(key);
            foreach (var key in _fireImpactDeadKeys)
            {
                if (_fireImpactNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
            }
        }
    }
}
