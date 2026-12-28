using System;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>Lightweight child CanvasItem whose _Draw is supplied by the owning ZenGardenScene.
/// MouseFilter stays Ignore so all pointer hits are handled by ZenGardenScene._GuiInput.
/// (Also used as the additive overlay layer: CanvasItemMaterial BlendMode = Add.)</summary>
public partial class ZenSceneLayer : Control
{
    public Action<CanvasItem>? DrawAction { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetProcess(false);
    }

    public override void _Draw()
    {
        DrawAction?.Invoke(this);
    }
}
