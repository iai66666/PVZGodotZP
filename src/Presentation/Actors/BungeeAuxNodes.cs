using Godot;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>R52 White-5 BungeeCord aux (Zombie.cpp 5866-5899). Drawn before the body: an 8x64
/// cord column at theOffsetX+61-4 (=35) tiled upward from the Zombie_bungi_body track anchor
/// to above the screen top. Actor-root local coordinates; no interaction with simulation.</summary>
public partial class BungeeCordNode : Node2D
{
    public Texture2D? CordTexture { get; set; }
    public float AnchorY { get; set; }
    public float AnchorX { get; set; } = 35f;
    public float OwnerWorldY { get; set; }

    /// <summary>v1.0.16: 1051 Zombie::DrawBungeeCord 5777-5793 final-boss top clip. World/design Y
    /// where the cord is cut (0 = top of screen); NaN = no extra clip (all ordinary levels and
    /// the Almanac live preview keep the old draw path).</summary>
    public float ClipTopWorldY { get; set; } = float.NaN;

    public override void _Draw()
    {
        if (CordTexture is null) return;
        var celHeight = (float)CordTexture.GetHeight(); // source 64 * mScaleZombie(1)
        var celWidth = (float)CordTexture.GetWidth();   // source 8
        // Source loop: for (y = aPosY - celHeight; y > -celHeight; y -= celHeight). Its y is
        // board coordinate and the DrawImage y argument is y - mPosY; in Actor-root local
        // space that is yLocal = y - OwnerWorldY, so the stop is -celHeight - OwnerWorldY.
        var stop = -celHeight - OwnerWorldY;
        var y = AnchorY - celHeight;
        var guard = 0;
        var clipped = !float.IsNaN(ClipTopWorldY);
        var clipLocalY = clipped ? ClipTopWorldY - OwnerWorldY : 0f;
        while (y > stop && guard++ < 64)
        {
            if (!clipped)
            {
                DrawTexture(CordTexture, new Vector2(AnchorX, y));
            }
            else
            {
                // v1.0.16 DrawBungeeCord 5777-5793: g->SetClipRect(top=aClipAmount). Our node
                // is not a Control, so cut the first tile that straddles the clip line with
                // DrawTextureRectRegion; tiles fully above it disappear, lower tiles stay intact.
                var tileBottom = y + celHeight;
                if (tileBottom <= clipLocalY) break;
                if (y < clipLocalY)
                {
                    var cropTop = Mathf.Clamp(clipLocalY - y, 0f, celHeight);
                    var visibleHeight = celHeight - cropTop;
                    if (visibleHeight > 0f)
                        DrawTextureRectRegion(CordTexture,
                            new Rect2(AnchorX, clipLocalY, celWidth, visibleHeight),
                            new Rect2(0f, cropTop, celWidth, visibleHeight));
                }
                else
                {
                    DrawTexture(CordTexture, new Vector2(AnchorX, y));
                }
            }
            y -= celHeight;
        }
    }

    public void Refresh(float anchorY, float ownerWorldY)
    {
        AnchorY = anchorY;
        OwnerWorldY = ownerWorldY;
        QueueRedraw();
    }
}
