using Godot;

namespace PVZGodotZP.Level;

/// <summary>
/// 16:9 backdrop for the three 800x600 Zen Garden backgrounds and the greenhouse/aquarium
/// additive overlay.  The center 800x600 is drawn 1:1 at the original content coordinates;
/// the two side wings are the original edge columns mirrored (no scaling, no stretching).
/// At 4:3 (half &lt;= 0) the wing code is not entered and the original image is drawn exactly
/// as in the 4:3 branch.
/// </summary>
public static class ZenBackdropDraw
{
    public const float RefWidth = 800f;
    public const float RefHeight = 600f;

    public static int WingWidth(float half) => half <= 0.01f ? 0 : Mathf.CeilToInt(half);

    /// <summary>Draws src stretched to the 800x600 content rect, with mirrored edge wings when wide.</summary>
    public static void Draw(CanvasItem canvas, Texture2D src, float half)
    {
        if (src == null)
            return;
        var sw = (float)src.GetWidth();
        var sh = (float)src.GetHeight();
        // Center is always the original 800x600 rect at content (0,0), never scaled by O.
        canvas.DrawTextureRect(src, new Rect2(0f, 0f, RefWidth, RefHeight), false);
        var wing = WingWidth(half);
        if (wing <= 0 || sw <= 0f || sh <= 0f)
            return;
        var srcWing = wing * sw / RefWidth;
        if (srcWing > sw) srcWing = sw;
        // Left wing: destination [-wing,0) = mirrored source [0,srcWing).
        canvas.DrawSetTransform(Vector2.Zero, 0f, new Vector2(-1f, 1f));
        canvas.DrawTextureRectRegion(src, new Rect2(0f, 0f, wing, RefHeight), new Rect2(0f, 0f, srcWing, sh));
        // Right wing: destination [800,800+wing) = mirrored source [sw-srcWing,sw).
        canvas.DrawSetTransform(new Vector2(RefWidth * 2f, 0f), 0f, new Vector2(-1f, 1f));
        canvas.DrawTextureRectRegion(src, new Rect2(RefWidth - wing, 0f, wing, RefHeight), new Rect2(sw - srcWing, 0f, srcWing, sh));
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
