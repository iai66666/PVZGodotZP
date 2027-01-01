using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.10 v1110-brain: optional health readout for I,Zombie brains (GridItem runtime, not an Actor).
/// Reuses the existing "plant health display" switch, HealthOverlayStyle (same faces/colours/0.8
/// glyph scale/1px outline as plant+zombie labels) and HealthOverlayRules placement/clamp. The
/// numbers are Counter/70 from IZombieBrains, so they follow every bite (70 -> 69 -> ...).
///
/// The readout is drawn in its own top band LevelDrawLayer (same z band as the actor plant health
/// labels, Linear texture filter) instead of on the brain row canvas: the row canvas is Nearest
/// and the additive white hit-flash layer sits above the normal brain layer, so drawing there
/// would both blur the BMFont glyphs and let the flash wash the digits out. The single hook call
/// in DrawIZombieBrainRow only keeps this layer repainting every frame the brain rows repaint.
/// Hidden for a preview/chooser phase, a switched-off display, missing style fonts, and for an
/// eaten (Alive=false, Counter=0) or squished (Squished=true, Counter=500) brain - mirroring how
/// the actor labels disappear once their actor is dead.</summary>
public sealed partial class LevelScene
{
    internal const float IZombieBrainSpriteWidth = 32f;
    internal const float IZombieBrainSpriteHeight = 31f;

    private LevelDrawLayer? _izombieBrainHealthLayer;

    /// <summary>Brain.X/Y is the top-left of Brain.png (32x31); the label block centres on the sprite centre.</summary>
    internal static Vector2 IZombieBrainHealthAnchor(float x, float y) =>
        new(x + IZombieBrainSpriteWidth * 0.5f, y + IZombieBrainSpriteHeight * 0.5f);

    /// <summary>Pure gate shared by the draw path, the runtime checks and the headless selftests.
    /// No Actor is involved: I,Zombie brains are GridItem runtimes and must draw with zero actors.</summary>
    internal static bool ShouldShowIZombieBrainHealth(bool plantDisplayEnabled, bool izombieActive,
        LevelPhase phase, bool alive, bool squished, int counter, bool styleReady)
    {
        if (!plantDisplayEnabled || !styleReady || !izombieActive) return false;
        if (phase != LevelPhase.Battle) return false;
        return alive && !squished && counter > 0;
    }

    /// <summary>Same single-line cur/max text contract as plant health labels, max = BrainHealth (70).</summary>
    internal static string[] BuildIZombieBrainHealthLines(int counter) =>
        HealthOverlayRules.BuildPlantLines(counter, IZombieRules.BrainHealth);

    /// <summary>Create the dedicated readout layer once for an I,Zombie level (idempotent). Called next to
    /// EnsureIZombieLayers during level construction, before any draw call can happen.</summary>
    private void EnsureIZombieBrainHealthLayer()
    {
        if (_plan.MinigameMode != "izombie" || _entityLayer == null) return;
        if (_izombieBrainHealthLayer != null && GodotObject.IsInstanceValid(_izombieBrainHealthLayer)) return;
        var layer = new LevelDrawLayer
        {
            Name = "IZombieBrainHealthLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            // Same global band as the actor plant health labels (relative to EntityLayer, eff 588).
            ZIndex = HealthOverlayRules.PlantHealthLayerZ(0),
            // The actor labels use HealthOverlayLabel (Linear); keep the BMFont glyphs equally crisp.
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            DrawAction = DrawIZombieBrainHealthLayer,
        };
        _entityLayer.AddChild(layer);
        _izombieBrainHealthLayer = layer;
    }

    /// <summary>Whether one live brain would draw its readout right now (used by draw + runtime checks).</summary>
    private bool IsIZombieBrainHealthVisible(IZombieBrainRuntime brain)
    {
        var style = _healthOverlayStyle;
        if (style is null || _runtime is null) return false;
        return ShouldShowIZombieBrainHealth(_plantHealthDisplayEnabled, _runtime.IZombieActive, _runtime.Phase,
            brain.Alive, brain.Squished, brain.Counter, style.FontsReady);
    }

    /// <summary>Hook from DrawIZombieBrainRow (normal brain path) after the brain texture. The readout
    /// lives in its own layer (see class summary) so this only schedules that layer's per-frame redraw;
    /// if the layer is somehow absent it falls back to drawing directly on the given row canvas.</summary>
    private void DrawIZombieBrainHealth(CanvasItem canvas, IZombieBrainRuntime brain)
    {
        if (_izombieBrainHealthLayer != null && GodotObject.IsInstanceValid(_izombieBrainHealthLayer))
        {
            _izombieBrainHealthLayer.QueueRedraw();
            return;
        }
        DrawIZombieBrainHealthText(canvas, brain);
    }

    private void DrawIZombieBrainHealthLayer(CanvasItem canvas)
    {
        if (_runtime is null || !_runtime.IZombieActive || _healthOverlayStyle is null) return;
        var brains = _runtime.IZombieBrains;
        for (var i = 0; i < brains.Count; i++)
            DrawIZombieBrainHealthText(canvas, brains[i]);
        // Identity transform restored after every block; nothing else is drawn on this layer.
    }

    private void DrawIZombieBrainHealthText(CanvasItem canvas, IZombieBrainRuntime brain)
    {
        if (!IsIZombieBrainHealthVisible(brain)) return;
        var style = _healthOverlayStyle!;
        var lines = BuildIZombieBrainHealthLines(brain.Counter);
        var (width, height) = style.MeasureBlock(lines, false);
        if (!(width > 0f) || !(height > 0f)) return;
        var leftLimit = HealthOverlayRules.DefaultLeftLimit;
        var rightLimit = HealthOverlayRules.DefaultRightLimit;
        if (_bridge is ActorSceneBridge host)
        {
            leftLimit = host.HealthOverlayLeftLimit;
            rightLimit = host.HealthOverlayRightLimit;
        }
        var anchor = IZombieBrainHealthAnchor(brain.X, brain.Y);
        var halfWidth = width * 0.5f;
        var halfHeight = height * 0.5f;
        // Same anti-offscreen clamp as the actor health labels (host live visible span).
        var placement = HealthOverlayRules.PlaceHealthLabel(anchor.X, anchor.Y, halfWidth, halfHeight,
            leftLimit, rightLimit, false);
        if (!placement.Visible) return;
        // HealthOverlayLabel.LocalInkRect = (-w/2, -outline, w, h) -> InkCenterLocal = (0, h/2 - outline).
        // PlaceCentered(center) sets node position = center - InkCenterLocal; DrawBlock uses the node's
        // local space (first ink top at local y=0, centred x=0). Reproduce that with a draw transform.
        var origin = new Vector2(placement.CenterX,
            placement.CenterY - (halfHeight - HealthOverlayRules.OutlinePixelsLogical));
        canvas.DrawSetTransform(origin, 0f, Vector2.One);
        style.DrawBlock(canvas, lines, false);
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
