using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Source plant ground shadow (IMAGE_PLANTSHADOW, 86x36). Plant::DrawShadow draws the
/// image top-left at (mX-3, mY+51) (FUN_005127C0 builds a scale matrix whose translation
/// is that point), so this node treats its local Position as the texture top-left and
/// scales from there. The actor-local anchor and relative z live in actors.json
/// (ShadowDefinition).
/// </summary>
public partial class ActorShadow : Node2D
{
    private static readonly Dictionary<string, Texture2D?> TextureCache = new(StringComparer.OrdinalIgnoreCase);

    public Texture2D? Texture { get; set; }
    public Vector2 ShadowScale { get; set; } = Vector2.One;

    public override void _Draw()
    {
        if (Texture is null)
            return;
        var size = new Vector2(Texture.GetWidth(), Texture.GetHeight()) * ShadowScale;
        // Source draws the 86x36 image from its top-left; its baked ellipse is already
        // offset inside the image (alpha bbox x=12..75), so centering here would move the
        // shadow 43 px left / 18 px up.
        DrawTextureRect(Texture, new Rect2(Vector2.Zero, size), false);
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
