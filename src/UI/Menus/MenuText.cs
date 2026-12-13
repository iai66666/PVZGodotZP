using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>One line of bitmap-font text with optional outline and alignment.</summary>
public partial class MenuText : Control
{
    public MenuFont? Font;
    public string Text = string.Empty;
    public float TextScale = 1f;
    public Color Fill = Colors.White;
    public Color Outline = Colors.Black;
    public int OutlinePixels;
    public HorizontalAlignment Alignment = HorizontalAlignment.Left;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
    }

    public override void _Draw()
    {
        if (Font == null || string.IsNullOrEmpty(Text))
            return;
        var target = Alignment switch
        {
            HorizontalAlignment.Right => new Vector2(Size.X, 0f),
            HorizontalAlignment.Center => new Vector2(Size.X * 0.5f, 0f),
            _ => Vector2.Zero,
        };
        if (Alignment == HorizontalAlignment.Center)
        {
            if (OutlinePixels > 0)
                Font.DrawCenteredWithOutline(this, Text, new Vector2(Size.X * 0.5f, (Size.Y) * 0.5f),
                    TextScale, Fill, Outline, OutlinePixels);
            else
                Font.DrawCentered(this, Text, new Vector2(Size.X * 0.5f, Size.Y * 0.5f), TextScale, Fill);
            return;
        }
        if (Alignment == HorizontalAlignment.Right)
        {
            if (OutlinePixels > 0)
                Font.DrawRightTopWithOutline(this, Text, target, TextScale, Fill, Outline, OutlinePixels);
            else
                Font.DrawRightTop(this, Text, target, TextScale, Fill);
            return;
        }
        if (OutlinePixels > 0)
            Font.DrawWithOutline(this, Text, Vector2.Zero, TextScale, Fill, Outline, OutlinePixels);
        else
            Font.Draw(this, Text, Vector2.Zero, TextScale, Fill);
    }
}