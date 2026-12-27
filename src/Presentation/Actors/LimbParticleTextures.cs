using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Presentation;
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
        var normalized = relative.Replace('\\', '/').TrimStart('/');
        Texture2D? texture = null;
        string? path = null;
        string? originalPath = null;
        string? assetRoot = null;
        // Reanim bundle symbols (FLAG_ZOMBIE's dropped flag: reanim/Zombie_flag3.png) live
        // under the battle_all imagePathTemplate; resolve those through the same library
        // that loaded the actor's reanims. Limb particles stay in the startup slice.
        // r107: ReanimAssetLibrary.ResolveImagePath() returns the HD mirror path for its
        // snapshot; for standalone textures (no library) consult the live HD setting here.
        if (library is not null)
        {
            path = library.ResolveImagePath(relative);
            originalPath = library.ResolveOriginalImagePath(relative);
            assetRoot = library.AssetRootPath;
        }
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            var root = MenuAssets.ResolveRoot(null);
            assetRoot ??= root;
            path = Path.Combine(root, normalized.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                // Tolerate the alternative bundle layout where images/ is the root prefix.
                var alternative = Path.Combine(root, "images", normalized.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(alternative))
                    path = alternative;
            }
            if (string.IsNullOrEmpty(originalPath) || !File.Exists(originalPath))
                originalPath = path;
            // r107: images/particles, spotlight*, icetrap* are not in ReanimAssetLibrary's
            // reanim index, so ResolveImagePath() returns null above even when a library was
            // passed. Apply the HD lookup here for BOTH cases (snapshot when a library exists,
            // live setting for standalone loads).
            var hdEnabled = library?.HdTexturesEnabled ?? HdTexturePack.Active;
            if (hdEnabled)
            {
                var hd = HdTexturePack.ResolveIfEnabled(true, normalized)
                         ?? HdTexturePack.ResolveIfEnabled(true, "images/" + normalized);
                if (hd != null && File.Exists(hd))
                    path = hd;
            }
        }

        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            GD.PushWarning($"LIMB particle texture missing: {path}");
            return null;
        }
        // r107 cache keyed by the resolved file (HD / original are different paths), so a
        // toggled mode can never be served a stale texture object.
        if (Cache.TryGetValue(path, out var cached))
            return cached;
        // R167: title preloading loads every images/particles PNG into the raw texture cache.
        if (AssetCache.TryGetTexture(path, out var shared))
        {
            Cache[path] = shared;
            return shared;
        }

        try
        {
            var image = Image.LoadFromFile(path);
            if (image == null || image.IsEmpty())
                throw new InvalidDataException("Image.LoadFromFile returned an empty image");
            texture = ImageTexture.CreateFromImage(image);
            AssetCache.StoreTexture(path, texture);
            // r108: same texture object is re-uploaded in place when HD is toggled mid-level.
            HdTexturePack.RegisterHotSwap(texture, image, originalPath, assetRoot);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LIMB particle texture load failed: {path}: {exception.Message}");
        }

        Cache[path] = texture;
        return texture;
    }
}
