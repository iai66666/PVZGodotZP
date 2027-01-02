using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Source plant ground shadow cel: IMAGE_PLANTSHADOW (plantshadow.png) on day boards or
/// IMAGE_PLANTSHADOW2 (plantshadow2.png) when Board::StageIsNight() is true, 86x36.
/// ActorSprite selects the data-declared texture and stage multiplier; this node draws it.
/// Plant::DrawShadow passes its source parameter (mX+offsetX, mY+heightOffset+offsetY) to
/// PvzpDrawImageCenterScaledF/FUN_00512880. At scale 1 that helper is the old top-left
/// DrawImageCel path. For every other scale PvzpDrawImageCelCenterScaledF keeps the
/// unscaled cel centre fixed at parameter+(43,18), so the drawn top-left is
/// parameter+(43,18)*(1-scale) and the rect is 86*scale x 36*scale. ActorSprite applies
/// that formula in actor-root space via CenterScaledTopLeft before mapping the top-left
/// into this sprite's possibly scaled local space; this node only draws LocalDrawRect.
/// Actor-local parameters (relative to original mY=rowY for plants) and relative z live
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

    /// <summary>
    /// Draw rect in this node's local space. The node origin is the source draw parameter
    /// arranged by ActorSprite; the centre-scaled top-left translation has already been
    /// applied there in actor-root pixels, so this rect starts at (0,0).
    /// May have a negative width/height when the parent sprite is scaled negatively (zombie
    /// mind-control / runtime scale flips) or mirrored (v1.2.6 LEFTPEATER): ShadowScale is the
    /// inverse-parent compensation, so the intended local coverage is [min(0,size), max(0,size)].
    /// Kept for diagnostics/compatibility; _Draw uses the normalized positive rect below.
    /// </summary>
    public Rect2 LocalDrawRect => new Rect2(Vector2.Zero, LocalDrawSize);

    /// <summary>v1.2.8 v1128-leftpeater-shadow: non-negative local coverage rect actually drawn.
    /// Godot 4.8's DrawTextureRect drops/misplaces a negative-width destination rect (observed:
    /// only a 17px strip ~68px left of the correct LEFTPEATER shadow centre). _Draw draws this
    /// positive rect with a local flip (DrawSetTransform) for each negative axis so the
    /// parent's negative scale is cancelled in world space and the source shadow keeps its
    /// 86x36 world size and orientation.</summary>
    public Rect2 LocalDrawRectPositive
    {
        get
        {
            var s = LocalDrawSize;
            return new Rect2(MathF.Min(0f, s.X), MathF.Min(0f, s.Y), MathF.Abs(s.X), MathF.Abs(s.Y));
        }
    }

    /// <summary>True when _Draw must use the local flip path (negative ShadowScale component).</summary>
    public bool UsesLocalFlipPath => LocalDrawSize.X < 0f || LocalDrawSize.Y < 0f;

    /// <summary>
    /// PvzpDrawImageCelCenterScaledF (PvzpCommon.cpp:710-739): the unscaled cel centre stays
    /// at param + cel/2 for every scale (scale 1 early path: top-left = param). Returns the
    /// drawn top-left in actor-root pixels: param + c*(1-scale).
    /// </summary>
    public static Vector2 CenterScaledTopLeft(Vector2 param, Vector2 celSize, Vector2 scale)
    {
        var topLeft = ShadowGeometry.CenterScaledTopLeft(param.X, param.Y, celSize.X, celSize.Y, scale.X, scale.Y);
        return new Vector2(topLeft.X, topLeft.Y);
    }

    public override void _Draw()
    {
        if (Texture is null)
            return;
        // plantshadow.png already bakes the ellipse inside the 86x36 cell
        // (alpha bbox x=12..75, y=4..31). ActorSprite has already applied the source
        // centre-scaled top-left translation; draw the scaled cel from local (0,0).
        var size = LocalDrawSize;
        if (size.X >= 0f && size.Y >= 0f)
        {
            DrawTextureRect(Texture, new Rect2(0f, 0f, size.X, size.Y), false);
            return;
        }
        // v1.2.8 v1128-leftpeater-shadow: negative ShadowScale components are the inverse-parent
        // compensation for a negatively scaled parent Sprite (LEFTPEATER mirror parent Scale.X=-1,
        // or zombie runtime/mind-control negative visual scales). Passing a negative-size rect to
        // DrawTextureRect made Godot 4.8 draw only a misplaced sliver of the shadow. Draw the
        // normalized positive coverage rect [min(0,size), max(0,size)] instead and apply a local
        // flip per negative axis via DrawSetTransform, so the world-space shadow is the full
        // source 86x36 cel at the ActorSprite-computed top-left with the source orientation.
        var w = MathF.Abs(size.X);
        var h = MathF.Abs(size.Y);
        var center = new Vector2(size.X * 0.5f, size.Y * 0.5f);
        DrawSetTransform(center, 0f, new Vector2(size.X < 0f ? -1f : 1f, size.Y < 0f ? -1f : 1f));
        DrawTextureRect(Texture, new Rect2(-w * 0.5f, -h * 0.5f, w, h), false);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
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
        // r107: HD mirror candidate keyed by the original asset-root-relative path
        // (images/plantshadow.png etc.). Off/missing -> exactly the original candidates.
        var hdPath = HdTexturePack.Resolve(relative);
        var candidates = new List<string>(4);
        if (hdPath != null)
            candidates.Add(hdPath);
        var originalCandidates = new List<string>(3)
        {
            Path.Combine(assetRoot, relative.Replace('/', Path.DirectorySeparatorChar)),
            Path.Combine(reanimRoot, relative.Replace('/', Path.DirectorySeparatorChar)),
            Path.GetFullPath(texture),
        };
        candidates.AddRange(originalCandidates);

        foreach (var path in candidates)
        {
            if (TextureCache.TryGetValue(path, out var cached))
            {
                if (cached is not null)
                    return cached;
                continue;
            }
            // R167: preloaded raw image (same absolute path key as MenuAssets.TextureAbsolute).
            if (AssetCache.TryGetTexture(path, out var shared))
            {
                TextureCache[path] = shared;
                return shared;
            }

            if (!File.Exists(path))
                continue;
            var image = Image.LoadFromFile(path);
            Texture2D? loaded = image is null ? null : ImageTexture.CreateFromImage(image);
            TextureCache[path] = loaded;
            if (loaded is not null)
            {
                AssetCache.StoreTexture(path, loaded);
                // r108: a live HD toggle re-uploads this same object in place (also for already
                // existing ActorShadow nodes that hold the Texture2D reference).
                string? originalPath = null;
                foreach (var candidate in originalCandidates)
                {
                    if (File.Exists(candidate))
                    {
                        originalPath = candidate;
                        break;
                    }
                }
                HdTexturePack.RegisterHotSwap(loaded, image, originalPath ?? originalCandidates[0], assetRoot);
                GD.Print($"SHADOW loaded {path} size={loaded.GetWidth()}x{loaded.GetHeight()}");
                return loaded;
            }
        }

        return null;
    }
}
