using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Presentation.Reanim;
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

    public static Texture2D? Load(string relative, ReanimAssetLibrary? library = null)
    {
        if (string.IsNullOrWhiteSpace(relative))
            return null;
        if (Cache.TryGetValue(relative, out var cached))
            return cached;

        Texture2D? texture = null;
        string? path = null;
        // Reanim bundle symbols (FLAG_ZOMBIE's dropped flag: reanim/Zombie_flag3.png) live
        // under the battle_all imagePathTemplate; resolve those through the same library
        // that loaded the actor's reanims. Limb particles stay in the startup slice.
        if (library is not null)
            path = library.ResolveImagePath(relative);
        if (string.IsNullOrEmpty(path))
        {
            var root = MenuAssets.ResolveRoot(null);
            var normalized = relative.Replace('\\', '/').TrimStart('/');
            path = Path.Combine(root, normalized.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                // Tolerate the alternative bundle layout where images/ is the root prefix.
                var alternative = Path.Combine(root, "images", normalized.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(alternative))
                    path = alternative;
            }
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