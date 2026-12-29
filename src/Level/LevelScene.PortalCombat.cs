using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>v1.0.21 Portal Combat presentation. Runtime owns exact 12 fps cursors and
/// particle simulation; this file mirrors portal grid-item reanims (decoded EN 1.0.0.1051
/// Portal_Circle/Portal_Square) and per-row portal particle layers at source z
/// MakeRenderOrder(RENDER_LAYER_PARTICLE, row, 0) → RowBandZ.Particle(row).</summary>
public sealed partial class LevelScene
{
    private sealed class PortalView
    {
        public ReanimPlayer Player = null!;
        public string AnimName = string.Empty;
    }

    private readonly Dictionary<int, PortalView> _portalViews = new();
    private readonly List<int> _portalDeadKeys = new();
    private readonly ParticleStateLayer?[] _portalParticleLayers = new ParticleStateLayer?[BoardGeometry.MaxRows];
    private bool _portalParticleLayersEnsured;

    private void EnsurePortalParticleLayers()
    {
        if (_portalParticleLayersEnsured || _runtime is null || _assets is null)
            return;
        _portalParticleLayersEnsured = true;
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var layerRow = row;
            var layer = new ParticleStateLayer
            {
                Name = $"PortalParticleLayer_{row}",
                ZIndex = RowBandZ.Particle(row),
                TextureResolver = _assets.Texture,
                Source = () => _runtime.PortalParticlesForRow(layerRow),
            };
            _entityLayer.AddChild(layer);
            _portalParticleLayers[row] = layer;
        }
    }

    /// <summary>Called every render frame from LevelScene._Process (after rain sync).
    /// Creates/removes portal ReanimPlayers and drives them by the runtime cursor
    /// (AutoAdvance=false, SeekFramePosition = absoluteFrame - animation.StartFrame).</summary>
    private void SyncPortalCombatNodes()
    {
        if (_runtime is null || _assets is null)
            return;
        var portals = _runtime.PortalCombatPortals;
        if (portals.Count == 0 && _portalViews.Count == 0)
            return;
        var live = new HashSet<int>();
        var added = false;
        foreach (var portal in portals)
        {
            live.Add(portal.Serial);
            if (!_portalViews.TryGetValue(portal.Serial, out var view))
            {
                var definition = _assets.Reanim(PortalCombatRules.ReanimName(portal.Kind));
                if (definition is null)
                {
                    GD.PushWarning($"LEVEL portal reanim missing '{PortalCombatRules.ReanimName(portal.Kind)}'");
                    continue;
                }
                var player = new ReanimPlayer
                {
                    Name = $"Portal_{portal.Serial}",
                    AutoAdvance = false,
                    Position = Vector2.Zero,
                };
                _entityLayer.AddChild(player);
                view = new PortalView { Player = player };
                _portalViews[portal.Serial] = view;
                added = true;
            }
            if (view.AnimName != portal.AnimName)
            {
                var definition = _assets.Reanim(PortalCombatRules.ReanimName(portal.Kind));
                var animation = definition?.FindAnimation(portal.AnimName);
                if (definition is null || animation is null)
                    continue;
                if (!view.Player.ConfigureFrameRange(definition, portal.AnimName,
                        animation.StartFrame, animation.EndFrame, portal.Looping, PortalCombatRules.PortalRate))
                    continue;
                view.AnimName = portal.AnimName;
                view.Player.AutoAdvance = false;
                GD.Print($"LEVEL portal reanim serial={portal.Serial} kind={portal.Kind} " +
                         $"anim={portal.AnimName} frames={animation.StartFrame}..{animation.EndFrame} " +
                         $"loop={portal.Looping} fps=12");
            }
            var rowZeroY = BoardGeometry.GridToPixelY(0, portal.Row, _plan.Terrain);
            var (x, y) = PortalCombatRules.OpenPosition(portal.Kind, portal.Column, portal.Row, rowZeroY);
            view.Player.Position = new Vector2(x, y);
            view.Player.ZIndex = RowBandZ.Particle(portal.Row);
            var animStart = PortalCombatRules.AnimationStartFrame(portal.Kind, portal.AnimName);
            view.Player.SeekFramePosition(Mathf.Max(0f, portal.AbsoluteFrame() - animStart));
        }
        if (added || !_portalParticleLayersEnsured)
        {
            EnsurePortalParticleLayers();
            // Same source z as the portal grid item: draw the attached particle after the
            // reanim (tree order among equal ZIndex children).
            foreach (var layer in _portalParticleLayers)
                if (layer is not null && GodotObject.IsInstanceValid(layer))
                    _entityLayer.MoveChild(layer, -1);
        }
        if (_portalViews.Count > live.Count)
        {
            _portalDeadKeys.Clear();
            foreach (var key in _portalViews.Keys)
                if (!live.Contains(key)) _portalDeadKeys.Add(key);
            foreach (var key in _portalDeadKeys)
                if (_portalViews.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
        }
    }
}
