using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>Back layer of the store overlay: background, car, sign and optional Crazy Dave reanim.
/// Draws at root ZIndex-1 so the store items/chrome/dialog in the root control stay on top.</summary>
public partial class StoreBackdropLayer : Control
{
    public Action<CanvasItem>? DrawAction;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = -1;
    }

    public override void _Draw() => DrawAction?.Invoke(this);
}
