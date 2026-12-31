using System.Collections.Generic;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>v1.1.1: shared RGBA edge-bleed for textures that keep white RGB under alpha=0
/// (Imitater AddOn left column, chooser panel/button edges, SeedBank corner texels). The
/// 800x600 UI is an integer 1:1 blit, so linear sampling lands on texel centres and never
/// reaches the transparent texels. At 1280x720 / 1920x1080 the viewport linearly upscales
/// the 800-wide UI and blends that white into the visible border as a pale line. Above
/// 1.05 physical scale only the RGB of alpha=0 texels is filled from opaque neighbours;
/// alpha and every visible texel stay byte-for-byte identical. At <= 1.05 the caller's
/// original texture object is returned untouched (800x600 unchanged). One process-wide
/// cache keyed by the image name is shared by the chooser, battle HUD, Beghouled,
/// I,Zombie and Zombiquarium.</summary>
internal static class TransparentEdgeBleed
{
    private const float MinimumPhysicalScale = 1.05f;
    private static readonly Dictionary<string, Texture2D> Cache = new();

    internal static bool IsEnabled(float physicalY) => physicalY > MinimumPhysicalScale;

    /// <summary>Physical vertical scale of the main window against the logical viewport.
    /// Same contract as the v1.1.0 I05 Imitater button HD derivation: 800x600 window -> 1.0,
    /// 1280x720 -> 1.2 (viewport 1066x600), 1920x1080 -> 1.8.</summary>
    internal static float PhysicalY(Node owner)
    {
        var viewport = owner.GetViewport();
        if (viewport == null) return 1f;
        var visible = viewport.GetVisibleRect().Size;
        var window = DisplayServer.WindowGetSize();
        return visible.Y > 0f && window.Y > 0 ? window.Y / visible.Y : 1f;
    }

    /// <summary>Load-through helper: callers keep using their own asset loader, then hand
    /// the texture here. Returns the original object at <= 1.05 physical scale.</summary>
    internal static Texture2D? Load(Texture2D? source, string imageName, Node owner) =>
        Apply(source, imageName, PhysicalY(owner));

    /// <summary>Explicit-scale variant (selftests and callers that already know the scale).</summary>
    internal static Texture2D? Apply(Texture2D? source, string cacheKey, float physicalY)
    {
        if (source == null || !IsEnabled(physicalY)) return source;
        if (Cache.TryGetValue(cacheKey, out var cached) && GodotObject.IsInstanceValid(cached))
            return cached;
        var image = source.GetImage();
        if (image == null) return source;
        if (image.IsCompressed()) image.Decompress();
        var width = image.GetWidth();
        var height = image.GetHeight();
        if (width <= 0 || height <= 0) return source;
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var pixels = image.GetData();
        if (pixels.Length != width * height * 4) return source;
        BleedTransparentRgb(pixels, width, height);
        var bledImage = Image.CreateFromData(width, height, false, Image.Format.Rgba8, pixels);
        var bled = ImageTexture.CreateFromImage(bledImage);
        Cache[cacheKey] = bled;
        return bled;
    }

    /// <summary>Fill the RGB of alpha=0 texels from their nearest opaque/bleed neighbours
    /// (8-neighbour dilation, alpha-weighted, snapshot per pass so the result is independent
    /// of scan order). Alpha bytes are never modified and opaque texels are never written,
    /// so every visible pixel is preserved exactly. Internal for the v1.1.1 self-tests.</summary>
    internal static void BleedTransparentRgb(byte[] pixels, int width, int height)
    {
        var count = width * height;
        if (count <= 0 || pixels.Length != count * 4) return;
        var curR = new int[count];
        var curG = new int[count];
        var curB = new int[count];
        var filled = new bool[count];
        for (var i = 0; i < count; i++)
        {
            var o = i * 4;
            curR[i] = pixels[o];
            curG[i] = pixels[o + 1];
            curB[i] = pixels[o + 2];
            filled[i] = pixels[o + 3] != 0;
        }
        var nextR = new int[count];
        var nextG = new int[count];
        var nextB = new int[count];
        var nextFilled = new bool[count];
        int[] dx = { -1, 0, 1, -1, 1, -1, 0, 1 };
        int[] dy = { -1, -1, -1, 0, 0, 1, 1, 1 };
        // 64 rings cover every chooser/SeedBank texture (<= 513 px tall; transparent bands
        // are a few pixels thick). The loop also stops as soon as nothing is filled.
        for (var pass = 0; pass < 64; pass++)
        {
            var any = false;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = y * width + x;
                    nextR[i] = curR[i];
                    nextG[i] = curG[i];
                    nextB[i] = curB[i];
                    nextFilled[i] = filled[i];
                    if (filled[i]) continue;
                    long sumR = 0, sumG = 0, sumB = 0, weight = 0;
                    for (var k = 0; k < 8; k++)
                    {
                        var nx = x + dx[k];
                        var ny = y + dy[k];
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                        var j = ny * width + nx;
                        if (!filled[j]) continue;
                        long w = pixels[j * 4 + 3];
                        if (w == 0) w = 1;
                        sumR += curR[j] * w;
                        sumG += curG[j] * w;
                        sumB += curB[j] * w;
                        weight += w;
                    }
                    if (weight == 0) continue;
                    nextR[i] = (int)((sumR + weight / 2) / weight);
                    nextG[i] = (int)((sumG + weight / 2) / weight);
                    nextB[i] = (int)((sumB + weight / 2) / weight);
                    nextFilled[i] = true;
                    any = true;
                }
            }
            var swapR = curR; curR = nextR; nextR = swapR;
            var swapG = curG; curG = nextG; nextG = swapG;
            var swapB = curB; curB = nextB; nextB = swapB;
            var swapFilled = filled; filled = nextFilled; nextFilled = swapFilled;
            if (!any) break;
        }
        for (var i = 0; i < count; i++)
        {
            if (pixels[i * 4 + 3] != 0) continue;
            pixels[i * 4] = (byte)System.Math.Clamp(curR[i], 0, 255);
            pixels[i * 4 + 1] = (byte)System.Math.Clamp(curG[i], 0, 255);
            pixels[i * 4 + 2] = (byte)System.Math.Clamp(curB[i], 0, 255);
        }
    }
}
