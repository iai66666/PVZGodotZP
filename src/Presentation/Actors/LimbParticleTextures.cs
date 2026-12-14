using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Loads the two original zombie limb-particle textures from the local asset root
/// (startup_slice/images/particles). Kept out of ReanimAssetLibrary because these are
/// particle images, not reanim symbols; cached so repeated Z_01 deaths do not re-decode.
/// </summary>
internal static class LimbParticleTextures
{
    private static readonly Dictionary<string, Texture2D?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Texture2D? Load(string relative)
    {
        if (string.IsNullOrWhiteSpace(relative))
            return null;
        if (Cache.TryGetValue(relative, out var cached))
            return cached;

        Texture2D? texture = null;
        var root = MenuAssets.ResolveRoot(null);
        var normalized = relative.Replace('\\', '/').TrimStart('/');
        var path = Path.Combine(root, normalized.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            // Tolerate the alternative bundle layout where images/ is the root prefix.
            var alternative = Path.Combine(root, "images", normalized.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(alternative))
                path = alternative;
        }

        if (!File.Exists(path))
        {
            GD.PushWarning($"LIMB particle texture missing: {path}");
            Cache[relative] = null;
            return null;
        }

        try
        {
            var image = Image.LoadFromFile(path);
            if (image == null || image.IsEmpty())
                throw new InvalidDataException("Image.LoadFromFile returned an empty image");
            texture = ImageTexture.CreateFromImage(image);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LIMB particle texture load failed: {path}: {exception.Message}");
        }

        Cache[relative] = texture;
        return texture;
    }
}