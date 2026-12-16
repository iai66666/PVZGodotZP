using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Source plant ground shadow cel: IMAGE_PLANTSHADOW (plantshadow.png) on day boards or
/// IMAGE_PLANTSHADOW2 (plantshadow2.png) when Board::StageIsNight() is true, 86x36.
/// ActorSprite selects the data-declared texture and stage multiplier; this node just draws it.
/// Plant::DrawShadow passes the
/// source offset relative to (mX,mY) to Graphics::DrawImageCel (FUN_005127C0). Its
/// half-cel translation cancels the ±cel/2 raster vertices at scale 1, so the actual
/// image TOP-LEFT is that point, not its centre. This node draws at local (0,0); the
/// actor-local top-left (including the Godot plant origin rowY-3) and relative z live
/// in actors.json (ShadowDefinition).
/// </summary>
public partial class ActorShadow : Node2D
{
    private static readonly Dictionary<string, Texture2D?> TextureCache = new(StringComparer.OrdinalIgnoreCase);

    public Texture2D? Texture { get; set; }
    public Vector2 ShadowScale { get; set; } = Vector2.One;

    /// <summary>Draw size in this node's local space (texture size after scale compensation).</summary>
    public Vector2 LocalDrawSize => Texture is null
        ? Vector2.Zero
        : new Vector2(Texture.GetWidth(), Texture.GetHeight()) * ShadowScale;

    /// <summary>Top-left anchored rect drawn by _Draw; never centre the baked shadow image.</summary>
    public Rect2 LocalDrawRect => new Rect2(Vector2.Zero, LocalDrawSize);

    public override void _Draw()
    {
        if (Texture is null)
            return;
        // The source image is top-left anchored; its baked ellipse already sits inside
        // the 86x36 cell (alpha bbox x=12..75, y=4..31). Do not centre this rect.
        DrawTextureRect(Texture, LocalDrawRect, false);
    }

    /// <summary>
    /// Resolve images/plantshadow.png from the LevelAssets root. ReanimAssetLibrary's root is
    /// &lt;assetRoot&gt;/reanim, so the sibling images/ folder is one level up; battle bundles
    /// (battle_all, battle_1_1) use the same layout.
    /// </summary>
    public static Texture2D? LoadTexture(string reanimRoot, string texture)
    {
        if (string.IsNullOrWhiteSpace(reanimRoot) || string.IsNullOrWhiteSpace(texture))
            return null;

        var relative = texture.Replace('\\', '/').TrimStart('/');
        if (!relative.StartsWith("images/", StringComparison.OrdinalIgnoreCase) &&
            !relative.StartsWith("reanim/", StringComparison.OrdinalIgnoreCase) &&
            !relative.StartsWith("locale/", StringComparison.OrdinalIgnoreCase))
        {
            relative = "images/" + relative;
        }

        var assetRoot = Path.GetFullPath(Path.Combine(reanimRoot, ".."));
        var candidates = new[]
        {
            Path.Combine(assetRoot, relative.Replace('/', Path.DirectorySeparatorChar)),
            Path.Combine(reanimRoot, relative.Replace('/', Path.DirectorySeparatorChar)),
            Path.GetFullPath(texture),
        };

        foreach (var path in candidates)
        {
            if (TextureCache.TryGetValue(path, out var cached))
            {
                if (cached is not null)
                    return cached;
                continue;
            }

            if (!File.Exists(path))
                continue;
            var image = Image.LoadFromFile(path);
            Texture2D? loaded = image is null ? null : ImageTexture.CreateFromImage(image);
            TextureCache[path] = loaded;
            if (loaded is not null)
            {
                GD.Print($"SHADOW loaded {path} size={loaded.GetWidth()}x{loaded.GetHeight()}");
                return loaded;
            }
        }

        return null;
    }
}
