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

    public override void _Draw()
    {
        if (CordTexture is null) return;
        var celHeight = (float)CordTexture.GetHeight(); // source 64 * mScaleZombie(1)
        // Source loop: for (y = aPosY - celHeight; y > -celHeight; y -= celHeight). Its y is
        // board coordinate and the DrawImage y argument is y - mPosY; in Actor-root local
        // space that is yLocal = y - OwnerWorldY, so the stop is -celHeight - OwnerWorldY.
        var stop = -celHeight - OwnerWorldY;
        var y = AnchorY - celHeight;
        var guard = 0;
        while (y > stop && guard++ < 64)
        {
            DrawTexture(CordTexture, new Vector2(AnchorX, y));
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
