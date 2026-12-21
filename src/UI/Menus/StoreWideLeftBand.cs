using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>r137: transparent input band covering the left 16:9 side band of the wide store.
/// A Godot Control only receives mouse input inside its own rect, so the store root (kept at
/// Position 0 to preserve every original coordinate and the r107 probe contract) cannot cover
/// local x &lt; 0. This child sits at -offsetX and forwards pointer events translated into the
/// store's logical 800-stage coordinates (point + offsetX).</summary>
public partial class StoreWideLeftBand : Control
{
    public StoreScreenOverlay? OwnerStore;

    public override void _GuiInput(InputEvent @event)
    {
        var owner = OwnerStore;
        if (owner == null || !GodotObject.IsInstanceValid(owner))
            return;
        var delta = new Vector2(owner.WideOffsetX, 0f);
        if (@event is InputEventMouseMotion motion)
        {
            owner.HandleStorePointer(@event, motion.Position + delta);
            return;
        }
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            owner.HandleStorePointer(@event, mouse.Position + delta);
            AcceptEvent();
        }
    }
}