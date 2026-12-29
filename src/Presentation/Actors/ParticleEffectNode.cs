using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>One additive child CanvasItem so BlendMode.Add applies only to flag-256 emitter
/// particles, never the normal ground soot of the same system. v1.0.17 A: source
/// PvzpParticle RenderParticle uses Graphics::DRAWMODE_ADDITIVE when ParticleFlags 256 is set.</summary>
internal sealed partial class ParticleAdditivePassNode : Node2D
{
    public Action? OnDraw;
    public override void _Draw() => OnDraw?.Invoke();
}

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
    private readonly List<ParticleRenderItem> _additiveItems = new();
    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private ParticleEffectState? _state;
    private ReanimAssetLibrary? _library;
    private IActorHost? _host;
    private int _spawnHostTick;
    private double _accumulator;
    private bool _tickDriven;
    private ParticleAdditivePassNode? _additivePass;

    public ParticleEffectState? State => _state;
    /// <summary>When true, only explicit <see cref="AdvanceOneTick"/> / <see cref="SyncToHostTick"/> steps the state.</summary>
    public bool ManualStep { get; set; }
    public int DrawnItemCount { get; private set; }
    public int DrawnAdditiveItemCount { get; private set; }
    public int MissingTextureCount { get; private set; }
    public CanvasItem? AdditiveLayer => _additivePass;
    public bool LastWasAdditive { get; private set; }
    // v1.0.17 A diagnostics: actual arguments passed to DrawTextureRectRegion for the last item.
    public Rect2 LastSourceRect { get; private set; }
    public Rect2 LastDestRect { get; private set; }
    public Vector2 LastDrawScale { get; private set; }
    public Vector2 LastTextureSize { get; private set; }
    public int LastColumns { get; private set; }

    public void Configure(ParticleEffectState state, ReanimAssetLibrary? library, IActorHost? host, int spawnHostTick,
        bool tickDriven = true)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _library = library;
        _host = host;
        _spawnHostTick = spawnHostTick;
        _tickDriven = tickDriven && host is not null;
        Position = Vector2.Zero;
        EnsureAdditivePass();
        AddToGroup("pvz_particle_effect");
        QueueAllRedraw();
    }

    private void EnsureAdditivePass()
    {
        if (_additivePass is not null && GodotObject.IsInstanceValid(_additivePass)) return;
        _additivePass = new ParticleAdditivePassNode
        {
            Name = "AdditivePass",
            ZIndex = 0,
            ZAsRelative = true,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            OnDraw = DrawAdditivePass,
        };
        AddChild(_additivePass);
    }

    private void QueueAllRedraw()
    {
        QueueRedraw();
        if (_additivePass is not null && GodotObject.IsInstanceValid(_additivePass))
            _additivePass.QueueRedraw();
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
            QueueAllRedraw();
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
        QueueAllRedraw();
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
            QueueAllRedraw();
    }

    public override void _Draw()
    {
        DrawnItemCount = 0;
        DrawnAdditiveItemCount = 0;
        if (_state is null)
            return;
        _state.FillRenderItems(_items);
        _additiveItems.Clear();
        foreach (var item in _items)
            if (item.Additive) _additiveItems.Add(item);
        DrawItemList(this, _items, additivePass: false);
        // Child additive CanvasItem draws after this normal pass (same Z). Its material is
        // BlendMode.Add; the same quad math/color/scale is shared with normal particles.
        EnsureAdditivePass();
        _additivePass!.QueueRedraw();
    }

    private void DrawAdditivePass()
    {
        if (_state is null || _additivePass is null) return;
        DrawnAdditiveItemCount = 0;
        DrawItemList(_additivePass, _additiveItems, additivePass: true);
    }

    private void DrawItemList(CanvasItem canvas, List<ParticleRenderItem> items, bool additivePass)
    {
        var catalog = ParticleCatalog.Default;
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        foreach (var item in items)
        {
            if (item.Additive != additivePass) continue;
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
            var drawScale = new Vector2(Mathf.Max(0.0001f, item.ScaleX), Mathf.Max(0.0001f, item.ScaleY));
            var destRect = new Rect2(-drawW * 0.5f, -drawH * 0.5f, drawW, drawH);
            var srcRect = new Rect2(frame * celW + trimL, row * celH + trimT, drawW, drawH);
            canvas.DrawSetTransform(new Vector2(item.X + trimL, item.Y + trimT), -item.SpinRadians, drawScale);
            canvas.DrawTextureRectRegion(texture, destRect, srcRect, color);
            LastSourceRect = srcRect; LastDestRect = destRect; LastDrawScale = drawScale;
            LastTextureSize = texture.GetSize(); LastColumns = columns; LastWasAdditive = additivePass;
            DrawnItemCount++;
            if (additivePass) DrawnAdditiveItemCount++;
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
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
