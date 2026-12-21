using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>r137: additive-blend draw layer for the StoreScreen hover highlight. The original
/// StoreScreen::DrawItemIcon(highlight=true) switches Graphics to DRAW_MODE_ADDITIVE with
/// colour (255,255,255,96) and ColorizeImages; Godot's CanvasItem only exposes a blend mode
/// per CanvasItemMaterial, so the highlight pass gets its own Control above the normal screen.</summary>
public partial class StoreAdditiveLayer : Control
{
    public Action<CanvasItem>? DrawAction;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
    }

    public override bool _HasPoint(Vector2 point) => false;

    public override void _Draw() => DrawAction?.Invoke(this);
}