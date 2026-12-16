using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Combat;

/// <summary>
/// r60 draws pure ParticleEffectState systems owned by LevelRuntime (the Puff projectile trail).
/// The runtime steps those states on the 100 Hz battle clock; this layer only resolves the
/// particle textures from particles.json (same math as ParticleEffectNode._Draw) and paints
/// the RenderItems every frame. No per-level/per-actor state lives here.
/// </summary>
public sealed partial class ParticleStateLayer : Node2D
{
    public Func<IReadOnlyList<ParticleEffectState>>? Source { get; set; }
    public Func<string, Texture2D?>? TextureResolver { get; set; }
    public int LastDrawnCount { get; private set; }
    public int MissingTextureCount { get; private set; }

    private readonly List<ParticleRenderItem> _items = new();
    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);

    public override void _Process(double delta)
    {
        _ = delta;
        if (Source is not null)
            QueueRedraw();
    }

    public override void _Draw()
    {
        LastDrawnCount = 0;
        if (Source is null)
            return;
        var catalog = ParticleCatalog.Default;
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        foreach (var state in Source())
        {
            state.FillRenderItems(_items);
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
                DrawSetTransform(new Vector2(item.X, item.Y), -item.SpinRadians,
                    new Vector2(Mathf.Max(0.0001f, item.ScaleX), Mathf.Max(0.0001f, item.ScaleY)));
                DrawTextureRectRegion(texture,
                    new Rect2(-celW * 0.5f, -celH * 0.5f, celW, celH),
                    new Rect2(frame * celW, row * celH, celW, celH), color);
                LastDrawnCount++;
            }
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private Texture2D? Resolve(string symbol, string relative)
    {
        if (_textures.TryGetValue(symbol, out var cached))
            return cached;
        var texture = TextureResolver?.Invoke(relative);
        if (texture is null)
            MissingTextureCount++;
        _textures[symbol] = texture;
        return texture;
    }
}
