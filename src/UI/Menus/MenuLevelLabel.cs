using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// The small LEVEL x-y number plate on the Adventure stone. The original game
/// uses SelectorScreen_LevelNumbers (a 10-cell 12x17 digit strip); when that
/// texture is missing the label falls back to DwarvenTodcraft12 text.
/// </summary>
public partial class MenuLevelLabel : Control
{
    public Texture2D? Digits;
    public MenuFont? FallbackFont;
    public string Text = "1-1";
    public float TextScale = 1f;
    public Color Fill = Colors.White;
    public Color Outline = Colors.Black;
    public int OutlinePixels = 1;

    private const int CellWidth = 12;
    private const int CellHeight = 17;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public override void _Draw()
    {
        if (string.IsNullOrEmpty(Text))
            return;

        if (Digits == null)
        {
            if (FallbackFont != null)
                FallbackFont.DrawWithOutline(this, Text, Vector2.Zero, TextScale, Fill, Outline, OutlinePixels);
            return;
        }

        var pen = 0f;
        foreach (var character in Text)
        {
            if (character >= '0' && character <= '9')
            {
                var digit = character - '0';
                var source = new Rect2(digit * CellWidth, 0, CellWidth, CellHeight);
                var destination = new Rect2(pen, 0, CellWidth * TextScale, CellHeight * TextScale);
                for (var dx = -OutlinePixels; dx <= OutlinePixels; dx++)
                {
                    for (var dy = -OutlinePixels; dy <= OutlinePixels; dy++)
                    {
                        if (dx == 0 && dy == 0)
                            continue;
                        var outlineDestination = new Rect2(destination.Position + new Vector2(dx, dy), destination.Size);
                        DrawTextureRectRegion(Digits, outlineDestination, source, Outline);
                    }
                }
                DrawTextureRectRegion(Digits, destination, source, Fill);
                pen += CellWidth * TextScale;
            }
            else if (character == '-')
            {
                var dash = new Rect2(pen + 1f, 7f * TextScale, 6f * TextScale, 2f * TextScale);
                DrawRect(dash, Outline);
                DrawRect(dash.Grow(-OutlinePixels), Fill);
                pen += 8f * TextScale;
            }
        }
    }
}