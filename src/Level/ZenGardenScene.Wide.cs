using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.UI;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.8 16:9 Zen Garden layout (COVERAGE §6.2 A + optional B).
///   * center 800x600 stays at content (0,0) 1:1; visible span is [-O,800+O] and only the
///     background/overlay draw outside the center (no extra planting slots, no table change);
///   * the left HUD group (tools + next garden + tutorial arrow) is shifted by -O;
///   * the right HUD group (menu, store) is shifted by +O;
///   * centred UI (advice, sell dialog, Dave bubble, cursors, collection target 442) unchanged.
/// At 4:3 O=0 so every formula collapses to the original coordinates.
/// </summary>
public partial class ZenGardenScene
{
    internal float WsOffsetX => WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;

    /// <summary>Converts a root-local pointer to the LEFT-anchored HUD's content-local space.</summary>
    internal Vector2 WsLeftHud(Vector2 contentPoint) => contentPoint + new Vector2(WsOffsetX, 0f);

    /// <summary>Converts a root-local pointer to the RIGHT-anchored HUD's content-local space.</summary>
    internal Vector2 WsRightHud(Vector2 contentPoint) => contentPoint - new Vector2(WsOffsetX, 0f);

    /// <summary>Full visible span in content-root local coordinates: (-O,0,800+2O,600).</summary>
    internal Rect2 WsSpan() => WidescreenLayout.VisibleSpanInContent(GetViewport().GetVisibleRect().Size);

    public override bool _HasPoint(Vector2 point)
    {
        var half = WsOffsetX;
        if (half <= 0.01f)
            return point.X >= 0f && point.Y >= 0f && point.X < RefWidth && point.Y < RefHeight;
        return point.X >= -half - 0.01f && point.X <= RefWidth + half + 0.01f &&
               point.Y >= -0.01f && point.Y <= RefHeight + 0.01f;
    }

    // ---- optional B: 1066x600 derived wide art under assets_local/generated/widescreen_16x9/zen.
    private static readonly Dictionary<string, Texture2D?> ZenWideArtCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ZenWideArtWarned = new(StringComparer.OrdinalIgnoreCase);

    internal Texture2D? TryZenWideArt(GardenKind kind, bool overlay)
    {
        if (!WidescreenArt.IsActive(this)) return null;
        var file = overlay
            ? "zen_greenhouse_overlay_1066x600.png"
            : kind switch
            {
                GardenKind.Main => "zen_greenhouse_1066x600.png",
                GardenKind.Mushroom => "zen_mushroom_1066x600.png",
                GardenKind.Aquarium => "zen_aquarium_1066x600.png",
                _ => null,
            };
        if (file == null) return null;
        if (ZenWideArtCache.TryGetValue(file, out var cached)) return cached;
        var path = Path.Combine(WidescreenArt.RootPath, "zen", file);
        if (!File.Exists(path))
        {
            ZenWideArtCache[file] = null;
            return null;
        }
        try
        {
            var image = Image.LoadFromFile(path);
            if (image == null || image.GetWidth() != (int)WidescreenArt.WideWidth ||
                image.GetHeight() != (int)WidescreenArt.WideHeight)
            {
                if (ZenWideArtWarned.Add(file))
                    GD.PushWarning($"ZEN wide art ignored (expected 1066x600): {file}");
                ZenWideArtCache[file] = null;
                return null;
            }
            var texture = ImageTexture.CreateFromImage(image);
            ZenWideArtCache[file] = texture;
            GD.Print($"ZEN wide art loaded: {file}");
            return texture;
        }
        catch (Exception exception)
        {
            if (ZenWideArtWarned.Add(file))
                GD.PushWarning($"ZEN wide art failed: {file}: {exception.Message}");
            ZenWideArtCache[file] = null;
            return null;
        }
    }
}
