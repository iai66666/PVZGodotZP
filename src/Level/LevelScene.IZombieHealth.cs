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
/// would both blur the BMFont glyphs and let the flash wash the digits out.
///
/// v1.2.1 v1111-brain-residual: the layer now drives its own per-frame repaint from the scene
/// tree's process_frame signal (OnIZombieBrainHealthProcessFrame calls QueueRedraw every frame
/// outside any draw; QueueRedraw inside a draw/Draw signal is discarded by the engine).
/// Before this, redraws were only requested by the DrawIZombieBrainHealth hook, which fires only
/// for a live normal brain in DrawIZombieBrainRow; once the last live brain was eaten or squished
/// no hook fired any more and the layer kept painting its last "1/70" forever. The hook is kept
/// for compatibility but correctness no longer depends on any live brain.
/// Hidden for a preview/chooser phase, a switched-off display, missing style fonts, and for an
/// eaten (Alive=false, Counter=0) or squished (Squished=true, Counter=500) brain - mirroring how
/// the actor labels disappear once their actor is dead. Every gate reads the live runtime fields
/// at draw time (no cached text or visibility).</summary>
public sealed partial class LevelScene
{
    internal const float IZombieBrainSpriteWidth = 32f;
    internal const float IZombieBrainSpriteHeight = 31f;

    private LevelDrawLayer? _izombieBrainHealthLayer;
    private Callable? _izombieBrainHealthFrameCallable;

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
        // v1.2.1 v1111-brain-residual: self-driving repaint. QueueRedraw() called *inside* a
        // CanvasItem draw (or inside its Draw signal handler) is discarded by the engine, so the
        // readout layer instead listens to the scene tree's process_frame signal: every frame,
        // with or without any live brain / row hook, it requests a fresh redraw. The frame the
        // last brain is eaten or squished therefore repaints from the live gate
        // (Alive/!Squished/Counter>0) and the stale last block is removed at once.
        // Connect once per level instance (idempotent through the stored Callable). The target is
        // this LevelScene, so Godot drops the connection when the scene is freed.
        if (_izombieBrainHealthFrameCallable is not { } existing ||
            !GetTree().IsConnected(SceneTree.SignalName.ProcessFrame, existing))
        {
            var callable = Callable.From(OnIZombieBrainHealthProcessFrame);
            GetTree().Connect(SceneTree.SignalName.ProcessFrame, callable);
            _izombieBrainHealthFrameCallable = callable;
        }
    }

    /// <summary>v1.2.1 v1111-brain-residual: scene-tree frame callback that keeps the IZ brain health
    /// layer repainting every frame, independent of DrawIZombieBrainRow / live brains. Runs outside
    /// any draw, so QueueRedraw() is honoured. The draw action always re-reads _runtime.IZombieBrains
    /// and the live gate, so a stale last block ("1/70") cannot survive the tick that eats or
    /// squishes the last brain.</summary>
    private void OnIZombieBrainHealthProcessFrame()
    {
        if (_izombieBrainHealthLayer != null && GodotObject.IsInstanceValid(_izombieBrainHealthLayer))
            _izombieBrainHealthLayer.QueueRedraw();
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

    /// <summary>v1.2.1 v1111-brain-residual selftest helper: the exact texts the production draw
    /// loop above would paint right now, using the same live gate (Alive / !Squished / Counter>0 /
    /// switch / IZ / Battle / style fonts). Empty means the layer paints no brain health block.</summary>
    internal string[] CollectIZombieBrainHealthLinesForTest()
    {
        if (_runtime is null || !_runtime.IZombieActive || _healthOverlayStyle is null)
            return Array.Empty<string>();
        var brains = _runtime.IZombieBrains;
        var count = 0;
        for (var i = 0; i < brains.Count; i++)
            if (IsIZombieBrainHealthVisible(brains[i])) count++;
        if (count == 0) return Array.Empty<string>();
        var lines = new string[count];
        var at = 0;
        for (var i = 0; i < brains.Count; i++)
            if (IsIZombieBrainHealthVisible(brains[i]))
                lines[at++] = string.Join(",", BuildIZombieBrainHealthLines(brains[i].Counter));
        return lines;
    }

    /// <summary>v1.2.1 selftest helper: the readout layer is in the tree and its per-frame
    /// process_frame connection (self-repaint driver) is actually connected to this level instance.
    /// It keeps the layer redrawing every frame without any live brain or row-hook call.</summary>
    internal bool IZombieBrainHealthLayerSelfRepaintsForTest()
    {
        var layer = _izombieBrainHealthLayer;
        if (layer is null || !GodotObject.IsInstanceValid(layer) || !layer.IsInsideTree()) return false;
        return _izombieBrainHealthFrameCallable is { } callable &&
               GetTree().IsConnected(SceneTree.SignalName.ProcessFrame, callable);
    }

    /// <summary>v1.2.1 evidence-probe helper (bug repro only): disconnect the per-frame self-repaint
    /// driver so the layer behaves like the pre-fix build (redraws only from the live-brain hook).
    /// Returns true when a connection was removed. Not called by production code or selftests.</summary>
    internal bool DisconnectIZombieBrainHealthSelfRepaintForTest()
    {
        if (_izombieBrainHealthFrameCallable is not { } callable ||
            !GetTree().IsConnected(SceneTree.SignalName.ProcessFrame, callable)) return false;
        GetTree().Disconnect(SceneTree.SignalName.ProcessFrame, callable);
        return true;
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
