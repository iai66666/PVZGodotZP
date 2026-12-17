using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Draws one original 100 Hz particle system (Powie, WallnutEatLarge, WallnutEatSmall).
/// The pure <see cref="ParticleEffectState"/> owns positions/colors/cels; this node only
/// resolves the particle textures and paints <see cref="ParticleEffectState.FillRenderItems"/>.
/// It is parented beside the actor (entity layer), never under it, so the effect survives
/// the CherryBomb plant being removed on the detonation tick and the Wall-nut eventually dying.
/// Tick-driven (Host.Tick) like LimbParticleNode: the same cursor at 30/60/144 FPS.
/// </summary>
public sealed partial class ParticleEffectNode : Node2D
{
    private readonly List<ParticleRenderItem> _items = new();
    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private ParticleEffectState? _state;
    private ReanimAssetLibrary? _library;
    private IActorHost? _host;
    private int _spawnHostTick;
    private double _accumulator;
    private bool _tickDriven;

    public ParticleEffectState? State => _state;
    /// <summary>When true, only explicit <see cref="AdvanceOneTick"/> / <see cref="SyncToHostTick"/> steps the state.</summary>
    public bool ManualStep { get; set; }
    public int DrawnItemCount { get; private set; }
    public int MissingTextureCount { get; private set; }

    public void Configure(ParticleEffectState state, ReanimAssetLibrary? library, IActorHost? host, int spawnHostTick,
        bool tickDriven = true)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _library = library;
        _host = host;
        _spawnHostTick = spawnHostTick;
        _tickDriven = tickDriven && host is not null;
        Position = Vector2.Zero;
        AddToGroup("pvz_particle_effect");
        QueueRedraw();
    }

    /// <summary>Bring the state to host tick nowHostTick: target Updates = nowHostTick - spawn tick.</summary>
    public void SyncToHostTick(int nowHostTick)
    {
        if (_state is null || _state.Finished)
            return;
        var target = Math.Max(0, nowHostTick - _spawnHostTick);
        while (!_state.Finished && _state.Updates < target)
            StepOnce();
        if (_state.Finished)
            QueueFree();
        else
            QueueRedraw();
    }

    /// <summary>Advance the pure simulation exactly one 100 Hz update (tests / fixed-step hosts).</summary>
    public void AdvanceOneTick()
    {
        if (_state is null || _state.Finished)
            return;
        StepOnce();
    }

    private void StepOnce()
    {
        _state!.Step();
        QueueRedraw();
        if (_state.Finished)
            QueueFree();
    }

    public override void _Process(double delta)
    {
        if (_state is null || _state.Finished)
            return;
        if (ManualStep)
            return;
        if (_tickDriven && _host is not null)
        {
            SyncToHostTick(_host.Tick);
            return;
        }
        _accumulator += delta * 100d;
        var steps = (int)Math.Floor(_accumulator);
        _accumulator -= steps;
        for (var i = 0; i < steps && !_state.Finished; i++)
            StepOnce();
        if (!_state.Finished)
            QueueRedraw();
    }

    public override void _Draw()
    {
        DrawnItemCount = 0;
        if (_state is null)
            return;
        _state.FillRenderItems(_items);
        var catalog = ParticleCatalog.Default;
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        foreach (var item in _items)
        {
            if (!catalog.Images.TryGetValue(item.ImageSymbol, out var image))
                continue;
            var texture = Resolve(item.ImageSymbol, image.File);
            if (texture is null)
                continue;
            var columns = Math.Max(1, image.Columns);
            var rows = Math.Max(1, image.Rows);
            var celW = texture.GetWidth() / (float)columns;
            var celH = texture.GetHeight() / (float)rows;
            var frame = Math.Clamp(item.Frame + item.ImageCol, 0, columns - 1);
            var row = Math.Clamp(item.ImageRow, 0, rows - 1);
            var color = new Color(Mathf.Clamp(item.Red, 0f, 1f), Mathf.Clamp(item.Green, 0f, 1f),
                Mathf.Clamp(item.Blue, 0f, 1f), Mathf.Clamp(item.Alpha, 0f, 1f));
            if (color.A <= 0.001f)
                continue;
            // PvzpScaleRotateTransformMatrix rotates by +spin in y-down coordinates; Godot's
            // Node2D/CanvasItem rotation is the opposite sign (same convention as LimbParticleNode).
            var clipL = Mathf.Clamp(item.ClipLeft, 0f, 1f);
            var clipT = Mathf.Clamp(item.ClipTop, 0f, 1f);
            var trimL = Mathf.RoundToInt(celW * clipL);
            var trimT = Mathf.RoundToInt(celH * clipT);
            var drawW = celW - Mathf.RoundToInt(celW * Mathf.Clamp(clipL + Mathf.Clamp(item.ClipRight, 0f, 1f), 0f, 1f));
            var drawH = celH - Mathf.RoundToInt(celH * Mathf.Clamp(clipT + Mathf.Clamp(item.ClipBottom, 0f, 1f), 0f, 1f));
            if (drawW <= 0f || drawH <= 0f)
                continue;
            DrawSetTransform(new Vector2(item.X + trimL, item.Y + trimT), -item.SpinRadians,
                new Vector2(Mathf.Max(0.0001f, item.ScaleX), Mathf.Max(0.0001f, item.ScaleY)));
            DrawTextureRectRegion(texture,
                new Rect2(-drawW * 0.5f, -drawH * 0.5f, drawW, drawH),
                new Rect2(frame * celW + trimL, row * celH + trimT, drawW, drawH),
                color);
            DrawnItemCount++;
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private Texture2D? Resolve(string symbol, string relative)
    {
        if (_textures.TryGetValue(symbol, out var cached))
            return cached;
        var texture = LimbParticleTextures.Load(relative, _library);
        if (texture is null)
        {
            MissingTextureCount++;
            GD.PushWarning($"PARTICLE texture missing for {symbol}: {relative}");
        }
        _textures[symbol] = texture;
        return texture;
    }
}
