using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Original Adventure plate numerals.  GameSelector::DrawOverlay draws the
/// SelectorScreen_LevelNumbers strip (ten 12x17 digit cels) over the "LEVEL"
/// plate baked into SelectorScreen_Adventure_button.  The control is positioned at
/// SelectorScreen_BG_Right's origin (71,41 at rest); the cel offsets below were
/// measured against all four 800x600 original captures (CN 1-3 / 5-1, EN 1-2 /
/// 5-1): stage at (486,125), sub at (504,128), including the original one-pixel
/// stage-1 Y nudge and sub-3 X nudge, and 10 split into "1"+"0" at (+9,+1).
/// These pixels are art, not a font.
/// </summary>
public partial class MenuLevelNumbers : Control
{
    private const int CellWidth = 12;
    private const int CellHeight = 17;

    public Texture2D? Digits;
    public int Stage = 1;
    public int Sub = 1;
    public Color Tint = Colors.White;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public override void _Draw()
    {
        if (Digits == null)
            return;
        var areaOffset = Stage == 1 ? new Vector2(0f, 1f)
            : Stage == 4 ? new Vector2(-1f, 0f)
            : Vector2.Zero;
        var subOffset = Sub == 3 ? new Vector2(-1f, 0f) : Vector2.Zero;
        DrawCel(Stage, new Vector2(486f, 125f) + areaOffset);
        // aTransSub is copied before the stage-1/stage-4 stage-area nudges in the original.
        var subOrigin = new Vector2(504f, 128f) + subOffset;
        if (Sub < 10)
        {
            DrawCel(Sub, subOrigin);
        }
        else if (Sub == 10)
        {
            DrawCel(1, subOrigin);
            DrawCel(0, subOrigin + new Vector2(9f, 1f));
        }
    }

    private void DrawCel(int value, Vector2 topLeft)
    {
        var index = Mathf.Clamp(value, 0, 9);
        var region = new Rect2(index * CellWidth, 0, CellWidth, CellHeight);
        DrawTextureRectRegion(Digits!, new Rect2(topLeft, new Vector2(CellWidth, CellHeight)), region, Tint);
    }
}
