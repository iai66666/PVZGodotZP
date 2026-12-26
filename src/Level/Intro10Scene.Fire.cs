using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

// R158: the R156 Intro10 diorama only mirrored the PEA texture layer and hit particles.
// LevelProjectileLayer intentionally draws nothing for FirePeaProjectile (Projectile.cpp 996-998
// sets aImage=nullptr; the looping REANIM_FIRE_PEA is the body). LevelScene owns those reanim
// nodes separately; Intro10 must mirror them too or Torchwood-converted peas vanish and
// fireball impact effects are missing. This is the same presentation sync as
// LevelScene.World3R118.cs, attached to Intro10Scene's real runtime/entity root.
public partial class Intro10Scene
{
    private sealed class IntroFirePeaVisual
    {
        public ReanimPlayer Player = null!;
        public int LastAge = -1;
        public float LastRate = -1f;
    }

    private sealed class IntroFireImpactVisual
    {
        public ReanimPlayer Player = null!;
        public int LastAge = -1;
    }

    private readonly Dictionary<int, IntroFirePeaVisual> _firePeaNodes = new();
    private readonly Dictionary<int, IntroFireImpactVisual> _fireImpactNodes = new();
    private readonly List<int> _firePeaDeadKeys = new();
    private readonly List<int> _fireImpactDeadKeys = new();

    /// <summary>R158: live FIRE_PEA body reanim, seeked on the real runtime's 100Hz fire clock.
    /// Same placement/rate/mirroring as LevelScene.SyncFirePeaNodes.</summary>
    private void SyncFirePeaNodes()
    {
        if (_runtime is null)
            return;
        HashSet<int>? live = null;
        foreach (var projectile in _runtime.Projectiles)
        {
            if (projectile is not FirePeaProjectile fire)
                continue;
            (live ??= new HashSet<int>()).Add(projectile.Id);
            if (!_firePeaNodes.TryGetValue(projectile.Id, out var node))
            {
                var definition = _assets.Reanim(fire.Definition.Reanim);
                if (definition is null)
                    continue;
                var player = new ReanimPlayer
                {
                    Name = $"FirePeaProjectile_{projectile.Id}",
                    AutoAdvance = false,
                    // Same row band as LevelScene: above that row's actors/hit particles and
                    // directly above the row's projectile cel layer (appended later to root).
                    ZIndex = ProjectileRowLayerRules.FireReanimZ(fire.Row),
                };
                try { player.Configure(definition, definition.FirstAnimation?.Name ?? "anim_all", loop: true, speed: 1f); }
                catch (Exception) { player.QueueFree(); continue; }
                player.AutoAdvance = false;
                node = new IntroFirePeaVisual { Player = player };
                _entityRoot.AddChild(player);
                _firePeaNodes[projectile.Id] = node;
            }
            var body = node.Player;
            body.Position = new Vector2(projectile.X + fire.ReanimOffsetX,
                projectile.Y + fire.Definition.FireReanimOffsetY);
            body.Scale = fire.ReanimMirroredX ? new Vector2(-1f, 1f) : Vector2.One;
            var frames = Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1);
            var rate = fire.FireAnimRate > 0f ? fire.FireAnimRate : fire.Definition.FireReanimRateMin;
            var normalized = fire.FireElapsedTicks * rate * 0.01f / frames;
            normalized -= MathF.Floor(normalized);
            body.SeekFramePosition(normalized * (frames - 1));
            node.LastAge = fire.FireElapsedTicks;
            node.LastRate = rate;
        }
        if (_firePeaNodes.Count != (live?.Count ?? 0))
        {
            _firePeaDeadKeys.Clear();
            foreach (var key in _firePeaNodes.Keys)
                if (live is null || !live.Contains(key)) _firePeaDeadKeys.Add(key);
            foreach (var key in _firePeaDeadKeys)
                if (_firePeaNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
        }
    }

    /// <summary>R158: REANIM_JALAPENO_FIRE fireball impact effect (LevelScene.SyncFireImpactNodes).</summary>
    private void SyncFireImpactNodes()
    {
        if (_runtime is null)
            return;
        var states = _runtime.FireImpacts;
        if (states.Count == 0 && _fireImpactNodes.Count == 0)
            return;
        var live = new HashSet<int>();
        foreach (var state in states)
        {
            live.Add(state.Serial);
            if (!_fireImpactNodes.TryGetValue(state.Serial, out var node))
            {
                var definition = _assets.Reanim(state.Reanim);
                if (definition is null)
                    continue;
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
                node = new IntroFireImpactVisual { Player = player };
                _entityRoot.AddChild(player);
                _fireImpactNodes[state.Serial] = node;
            }
            var body = node.Player;
            body.Position = new Vector2(state.X, state.Y);
            body.Scale = new Vector2(state.ScaleX, state.ScaleY);
            var frames = Math.Max(1, body.Definition?.TimelineFrames ?? state.FrameCount);
            body.SeekFramePosition(Math.Clamp(state.AnimTime, 0f, 1f) * (frames - 1));
            node.LastAge = state.AgeTicks;
        }
        if (_fireImpactNodes.Count != live.Count)
        {
            _fireImpactDeadKeys.Clear();
            foreach (var key in _fireImpactNodes.Keys)
                if (!live.Contains(key)) _fireImpactDeadKeys.Add(key);
            foreach (var key in _fireImpactDeadKeys)
                if (_fireImpactNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
        }
    }
}
