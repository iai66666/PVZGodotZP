using Godot;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r94: one source-colourised Dancer spotlight image (PvzpDrawImageScaledF with 4x scale).
/// It is a sibling of the actor's Sprite at the same Actor ZIndex, not a Sprite child:
/// Zombie::BeginDraw translates Graphics to (mX, mY), then DrawDancerReanim draws the
/// unscaled/unmirrored images directly against that actor-root frame. The body's overlay
/// scale (source .8; r94 product override .9) / opposite mirror do not apply to these images. The texture is a white-alpha
/// mask; ordinary CanvasItem Modulate multiplies it by the exact source RGB bytes.
/// </summary>
public sealed partial class DancerSpotlightNode : Node2D
{
    public Texture2D? Texture { get; set; }
    public Vector2 TopLeft { get; set; }
    public float ImageScale { get; set; } = 4f;
    public Rect2 DrawnRect => Texture is null
        ? new Rect2(TopLeft, Vector2.Zero)
        : new Rect2(TopLeft, Texture.GetSize() * ImageScale);
    public int DrawCount { get; private set; }

    public override void _Draw()
    {
        DrawCount = 0;
        if (Texture is null || ImageScale <= 0f)
            return;
        DrawTextureRect(Texture, DrawnRect, tile: false, modulate: Colors.White);
        DrawCount = 1;
    }
}
