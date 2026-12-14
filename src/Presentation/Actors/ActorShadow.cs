using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Source plant/zombie ground shadow (IMAGE_PLANTSHADOW, 86x36). Plant::DrawShadow and
/// Zombie::DrawShadow both draw the image centered on an anchor, so this node draws the
/// texture centered at its local Position. The actor-local anchor and relative z live in
/// actors.json (ShadowDefinition) because the LevelScene spawn origin differs by kind.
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
        DrawTextureRect(Texture, new Rect2(-size * 0.5f, size), false);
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